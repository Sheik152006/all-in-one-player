// The music page: a library of songs read from their tags, playlists, favourites and lyrics.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace AioPlayer
{
    public class Song : INotifyPropertyChanged
    {
        public string Path { get; set; } public string Title { get; set; } public string Artist { get; set; } public string AlbumArtist { get; set; } public string Album { get; set; } public string Genre { get; set; } public string Format { get; set; }
        public int Year, Track, Disc, Plays; public double Dur, Bpm, Energy; public string Key; public long Size, Changed, Added; public bool Loved, Bad;
        bool now;
        [ScriptIgnore] public bool Now { get { return now; } set { if (now == value) return; now = value; Raise("Mark"); } }
        [ScriptIgnore] public string Mark { get { return now ? "\uE768" : ""; } }
        [ScriptIgnore] public string Heart { get { return Loved ? "\uEB52" : "\uEB51"; } }
        [ScriptIgnore] public string Length { get { return Dur > 0 ? Media.Time(Dur) : ""; } }
        [ScriptIgnore] public string Tempo { get { return Bpm > 0 ? Bpm.ToString("0.0") : ""; } }
        [ScriptIgnore] public string By { get { return string.IsNullOrEmpty(Artist) ? "Unknown artist" : Artist; } }
        [ScriptIgnore] public string On { get { return string.IsNullOrEmpty(Album) ? "" : Album; } }
        [ScriptIgnore] public string Spoken { get { return Title + ", " + By; } }
        [ScriptIgnore] public string Owner { get { return !string.IsNullOrEmpty(AlbumArtist) ? AlbumArtist : By; } }
        public event PropertyChangedEventHandler PropertyChanged;
        public void Raise(string n) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(n)); }
    }
    public class GroupTile : Tile { public string Key; }
    public class LyricLine { public double At; public string Text { get; set; } }

    public class MusicLib
    {
        readonly Store store; readonly string file, lists; readonly object gate = new object(); readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        Dictionary<string, Song> by = new Dictionary<string, Song>(StringComparer.OrdinalIgnoreCase); bool loaded, again; volatile bool stop; Thread worker;
        public volatile bool Scanning; public int Done, Total; public event Action Changed;
        public MusicLib(Store s) { store = s; file = System.IO.Path.Combine(s.Dir, "music.json"); lists = System.IO.Path.Combine(s.Dir, "playlists"); }
        public bool Used { get { return loaded || File.Exists(quick) || File.Exists(file); } }
        void Tell() { var c = Changed; if (c != null) c(); }
        // One line for each song: many times faster to read and write than JSON. An older music.json is taken over once.
        string quick { get { return System.IO.Path.Combine(store.Dir, "music.db"); } } const string Head = "AIO-MUSIC-1"; readonly object disk = new object(); int due;
        static string Esc(string s) { return s == null ? "" : s.IndexOfAny(bad) < 0 ? s : s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); } static readonly char[] bad = { '\t', '\r', '\n' };
        static void Write(TextWriter w, Song s)
        {
            var c = CultureInfo.InvariantCulture; w.Write(s.Path); foreach (var x in new[] { s.Title, s.Artist, s.AlbumArtist, s.Album, s.Genre, s.Format, s.Key }) { w.Write('\t'); w.Write(Esc(x)); } foreach (var x in new[] { s.Year, s.Track, s.Disc, s.Plays, s.Size, s.Changed, s.Added, (s.Loved ? 1 : 0) + (s.Bad ? 2 : 0) }) { w.Write('\t'); w.Write(x); } foreach (var x in new[] { s.Dur, s.Bpm, s.Energy }) { w.Write('\t'); w.Write(x.ToString("R", c)); } w.Write('\n');
        }
        static Song Line(string l)
        {
            var p = l.Split('\t'); if (p.Length < 19 || p[0] == "") return null; var c = CultureInfo.InvariantCulture; int fl = int.Parse(p[15]); return new Song { Path = p[0], Title = p[1], Artist = p[2], AlbumArtist = p[3], Album = p[4], Genre = p[5], Format = p[6] == "" ? null : p[6], Key = p[7] == "" ? null : p[7], Year = int.Parse(p[8]), Track = int.Parse(p[9]), Disc = int.Parse(p[10]), Plays = int.Parse(p[11]), Size = long.Parse(p[12]), Changed = long.Parse(p[13]), Added = long.Parse(p[14]), Loved = (fl & 1) != 0, Bad = (fl & 2) != 0, Dur = double.Parse(p[16], c), Bpm = double.Parse(p[17], c), Energy = double.Parse(p[18], c) };
        }
        public void Load()
        {
            lock (gate)
            {
                if (loaded) return; loaded = true;
                try { if (File.Exists(quick)) { using (var r = new StreamReader(quick, Encoding.UTF8)) { if (r.ReadLine() != Head) throw new Exception("unknown content"); string l; while ((l = r.ReadLine()) != null) { Song s = null; try { s = Line(l); } catch (FormatException) { } catch (OverflowException) { } if (s != null) by[s.Path] = s; } } return; } }
                catch (Exception ex) { store.Log("Could not read music.db: " + ex.Message); try { File.Copy(quick, quick + ".bad", true); } catch { } }
                try { if (File.Exists(file)) foreach (var s in js.Deserialize<List<Song>>(File.ReadAllText(file))) if (s.Path != null) by[s.Path] = s; }
                catch (Exception ex) { store.Log("Could not read music.json: " + ex.Message); try { File.Copy(file, file + ".bad", true); } catch { } }
            }
        }
        public void Save()
        {
            List<Song> l; lock (gate) { if (!loaded) return; l = by.Values.ToList(); }
            lock (disk) try { Interlocked.Exchange(ref due, 0); using (var w = new StreamWriter(quick + ".tmp", false, new UTF8Encoding(false), 65536)) { w.Write(Head + "\n"); foreach (var s in l) Write(w, s); } if (File.Exists(quick)) File.Replace(quick + ".tmp", quick, null); else File.Move(quick + ".tmp", quick); if (File.Exists(file)) File.Delete(file); } catch (Exception ex) { store.Log("Could not save music.db: " + ex.Message); }
        }
        // Several small changes in a row are written once, in the background.
        public void SaveSoon() { if (Interlocked.Exchange(ref due, 1) == 1) return; System.Threading.Tasks.Task.Delay(1500).ContinueWith(_ => { if (due == 1) Save(); }); }
#if TEST
        public void AddForTest(Song s) { lock (gate) by[s.Path] = s; }
#endif
        public List<Song> All() { lock (gate) return by.Values.Where(s => !s.Bad).ToList(); }
        public Song Find(string path) { lock (gate) { Song s; return path != null && by.TryGetValue(path, out s) ? s : null; } }
        public void Played(string path) { Load(); Song s = Find(path); if (s == null) return; s.Plays++; SaveSoon(); }

        // Looks through the folders in the background. Only new and changed files are opened.
        public void Scan(IEnumerable<string> folders) { var f = folders.ToList(); lock (gate) { if (stop) return; if (Scanning) { again = true; next = f; return; } Scanning = true; worker = new Thread(() => Work(f)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "music" }; worker.Start(); } }
        List<string> next;
        void Work(List<string> folders)
        {
            while (true)
            {
                try { Look(folders); } catch (Exception ex) { store.Log("Music: " + ex); }
                lock (gate) { if (!again || stop) { Scanning = false; break; } again = false; folders = next; }
            }
            if (!stop) Tell();
        }
        List<string> unreadable = new List<string>();
        void Walk(string dir, List<FileInfo> into, int deep)
        {
            if (stop || deep > 24) return;
            try
            {
                foreach (var x in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    if (stop) return; if ((x.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    var f = x as FileInfo; if (f != null) { if (Media.Audio.Contains(f.Extension)) into.Add(f); } else if ((x.Attributes & FileAttributes.ReparsePoint) == 0) Walk(x.FullName, into, deep + 1);
                }
            }
            catch { unreadable.Add(dir); }   // a folder this user may not read, or a drive that went away
        }
        static bool Under(string p, string dir) { return p.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }
        void Look(List<string> folders)
        {
            Load(); unreadable = new List<string>(); var found = new List<FileInfo>(); foreach (var d in folders) if (Directory.Exists(d)) Walk(d, found, 0); if (stop) return;
            var have = new HashSet<string>(found.Select(f => f.FullName), StringComparer.OrdinalIgnoreCase); var work = new List<FileInfo>(); bool changed = false;
            lock (gate)
            {
                // Songs of a folder that is not there now, such as an unplugged drive, are kept.
                foreach (var p in by.Keys.Where(p => !have.Contains(p)).ToList()) { if (unreadable.Any(d => Under(p, d))) continue; var root = folders.FirstOrDefault(d => Under(p, d)); if (root == null || Directory.Exists(root)) { by.Remove(p); changed = true; } }
                foreach (var f in found) { Song s; if (!by.TryGetValue(f.FullName, out s) || s.Size != f.Length || s.Changed != f.LastWriteTimeUtc.Ticks) work.Add(f); }
            }
            Done = 0; Total = work.Count; if (changed) Tell(); if (work.Count == 0) { if (changed) Save(); return; }
            // Three quiet readers when there is much to read.
            var told = DateTime.UtcNow; int at = -1; ThreadStart read = () =>
            {
                Mpv m = null; try
                {
                    int i; while (!stop && (i = Interlocked.Increment(ref at)) < work.Count)
                    {
                        var f = work[i]; if (m == null) m = Reader(); Song s; try { s = Read(m, f); } catch (Exception ex) { store.Log("Music " + f.Extension + ": " + ex.Message); continue; } bool tell = false;
                        lock (gate) { Song old; if (by.TryGetValue(f.FullName, out old)) { s.Loved = old.Loved; s.Plays = old.Plays; s.Added = old.Added; s.Now = old.Now; s.Bpm = old.Bpm; s.Key = old.Key; s.Energy = old.Energy; } by[f.FullName] = s; Done++; if ((DateTime.UtcNow - told).TotalSeconds > (by.Count > 2000 ? 5 : 1.5)) { told = DateTime.UtcNow; tell = true; } } if (tell) Tell();
                    }
                }
                catch (Exception ex) { store.Log("Music: " + ex); }
                finally { if (m != null) m.Dispose(); }
            };
            var more = Enumerable.Range(0, work.Count < 60 ? 0 : Math.Min(2, Environment.ProcessorCount / 4)).Select(_ => new Thread(read) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "music" }).ToList(); foreach (var t in more) t.Start(); read(); foreach (var t in more) t.Join();
            Save();
        }
        static Mpv Reader() { return new Mpv(new Dictionary<string, string> { {"config","no"},{"terminal","no"},{"load-scripts","no"},{"ytdl","no"},{"idle","yes"},{"vo","null"},{"ao","null"},{"vid","no"},{"pause","yes"},{"sub-auto","no"},{"cover-art-auto","no"},{"demuxer-max-bytes","2MiB"},{"demuxer-readahead-secs","0"},{"autocreate-playlist","no"} }); }
        static int Int(string s) { var m = Regex.Match(s ?? "", @"\d+"); int n; return m.Success && int.TryParse(m.Value, out n) ? n : 0; }
        static double Dbl(string s) { double d; return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out d) ? d : 0; }
        static Song Read(Mpv m, FileInfo f)
        {
            var s = new Song { Path = f.FullName, Size = f.Length, Changed = f.LastWriteTimeUtc.Ticks, Added = DateTime.UtcNow.Ticks, Title = System.IO.Path.GetFileNameWithoutExtension(f.Name) };
            int r; while (m.Wait(0, out r) != 0) { }   // events of the file before
            m.CmdWait("loadfile", f.FullName); bool ok = false; var until = DateTime.UtcNow.AddSeconds(10); while (DateTime.UtcNow < until) { int id = m.Wait(0.2, out r); if (id == Mpv.FileLoaded) { ok = true; break; } if (id == Mpv.EndFile && r == 4) break; }
            if (!ok) { s.Bad = true; return s; }
            Func<string, string> tag = k => { var v = m.Get("metadata/by-key/" + k); return string.IsNullOrWhiteSpace(v) ? null : v.Trim(); };
            s.Title = tag("title") ?? s.Title; s.Artist = tag("artist") ?? tag("performer") ?? ""; s.AlbumArtist = tag("album_artist") ?? tag("albumartist") ?? ""; s.Album = tag("album") ?? ""; s.Genre = tag("genre") ?? "";
            s.Track = Int(tag("track") ?? tag("tracknumber")); s.Disc = Int(tag("disc") ?? tag("discnumber")); var y = Regex.Match(tag("date") ?? tag("year") ?? "", @"\d{4}"); s.Year = y.Success ? int.Parse(y.Value) : 0; s.Dur = Dbl(m.Get("duration"));
            int n = Int(m.Get("track-list/count")); for (int i = 0; i < n; i++) if (m.Get("track-list/" + i + "/type") == "audio") { s.Format = Describe(m.Get("track-list/" + i + "/codec"), Dbl(m.Get("track-list/" + i + "/demux-samplerate")), 0, s.Dur > 0 ? s.Size * 8 / s.Dur / 1000 : 0); break; }
            if (s.Format == null) s.Bad = true; return s;
        }
        public static bool Lossless(string codec) { return codec != null && (codec.StartsWith("pcm") || codec.StartsWith("dsd") || new[] { "flac", "alac", "wavpack", "ape", "tta", "wmalossless", "mlp", "truehd", "tak", "shorten" }.Contains(codec)); }
        static readonly Dictionary<string, string> names = new Dictionary<string, string> { {"wmav1","WMA"},{"wmav2","WMA"},{"wmapro","WMA Pro"},{"wmalossless","WMA Lossless"},{"wavpack","WavPack"},{"ape","Monkey's Audio"},{"opus","Opus"},{"vorbis","Vorbis"},{"dts","DTS"},{"musepack7","Musepack"},{"musepack8","Musepack"},{"mpc7","Musepack"},{"mpc8","Musepack"} };
        public static string Describe(string codec, double hz, int bits, double kbps)
        {
            if (string.IsNullOrEmpty(codec)) return ""; string n; if (!names.TryGetValue(codec, out n)) n = codec.StartsWith("pcm") ? "PCM" : codec.StartsWith("dsd") ? "DSD" : codec.ToUpperInvariant();
            var p = new List<string> { n }; if (bits > 0) p.Add(bits + "-bit"); if (hz > 0) p.Add((hz / 1000).ToString("0.#") + " kHz"); if (!Lossless(codec) && kbps > 0) p.Add(kbps.ToString("0") + " kbps"); return string.Join(" · ", p);
        }

        // ---------- playlists: ordinary .m3u8 files ----------
        public static string Clean(string n) { foreach (var c in System.IO.Path.GetInvalidFileNameChars()) n = n.Replace(c, ' '); n = n.Trim(' ', '.'); return n.Length > 80 ? n.Substring(0, 80).Trim() : n; }
        string ListFile(string n) { return System.IO.Path.Combine(lists, n + ".m3u8"); }
        public List<string> Lists() { try { if (!Directory.Exists(lists)) return new List<string>(); var l = Directory.GetFiles(lists, "*.m3u8").Select(System.IO.Path.GetFileNameWithoutExtension).ToList(); return l.OrderBy(x => x, Comparer<string>.Create(Media.Natural)).ToList(); } catch { return new List<string>(); } }
        public List<string> InList(string n) { try { return File.ReadAllLines(ListFile(n)).Where(x => x.Trim() != "" && x[0] != '#').ToList(); } catch { return new List<string>(); } }
        public void SaveList(string n, IEnumerable<string> paths) { Directory.CreateDirectory(lists); var t = ListFile(n) + ".tmp"; File.WriteAllLines(t, new[] { "#EXTM3U" }.Concat(paths), new UTF8Encoding(false)); if (File.Exists(ListFile(n))) File.Replace(t, ListFile(n), null); else File.Move(t, ListFile(n)); }
        public bool HasList(string n) { return File.Exists(ListFile(n)); }
        public void DropList(string n) { File.Delete(ListFile(n)); }
        public void RenameList(string a, string b) { File.Move(ListFile(a), ListFile(b)); }
        public void Close() { stop = true; var w = worker; if (w != null) w.Join(3000); if (due == 1) Save(); }
    }

    public static class Lyrics
    {
        // Timed lines, or plain lines with At = -1.
        public static List<LyricLine> Parse(string s)
        {
            var timed = new List<LyricLine>(); var plain = new List<LyricLine>(); double shift = 0;
            foreach (var raw in (s ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var l = raw.Trim(); var off = Regex.Match(l, @"^\[offset:\s*([+-]?[0-9]{1,9})\s*\]", RegexOptions.IgnoreCase); if (off.Success) { shift = double.Parse(off.Groups[1].Value, CultureInfo.InvariantCulture) / 1000; continue; } if (Regex.IsMatch(l, @"^\[[a-z]+:.*\]$", RegexOptions.IgnoreCase)) continue;
                var t = Regex.Matches(l, @"\[([0-9]{1,5}):([0-9]{1,9}(?:[.:][0-9]{1,9})?)\]"); var words = Regex.Replace(Regex.Replace(l, @"\[\d+:\d+(?:[.:]\d+)?\]", ""), @"<\d+:\d+(?:\.\d+)?>", "").Trim();
                foreach (Match m in t) timed.Add(new LyricLine { At = Math.Max(0, int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture) - shift), Text = words }); if (t.Count == 0) plain.Add(new LyricLine { At = -1, Text = words });
            }
            if (timed.Count > 0) return timed.OrderBy(x => x.At).ToList(); while (plain.Count > 0 && plain[0].Text == "") plain.RemoveAt(0); while (plain.Count > 0 && plain[plain.Count - 1].Text == "") plain.RemoveAt(plain.Count - 1); return plain;
        }
        public static string Beside(string song) { try { var f = Path.ChangeExtension(song, ".lrc"); if (!File.Exists(f) || new FileInfo(f).Length > 1000000) return null; var b = File.ReadAllBytes(f); try { return new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); } catch { return Encoding.Default.GetString(b); } } catch { return null; } }
    }

    public partial class Shell
    {
        public MusicLib Music; string where = "songs"; List<Song> shownSongs = new List<Song>(); bool stay; Song nowSong; List<LyricLine> lyric; DispatcherTimerHolder musicWait = new DispatcherTimerHolder();
        class DispatcherTimerHolder { public System.Windows.Threading.DispatcherTimer T; }
        public string MusicPlace { get { return where; } } public List<Song> SongsShown { get { return shownSongs; } }
        public List<string> MusicFolders { get { var l = S.MusicFolders != null && S.MusicFolders.Count > 0 ? S.MusicFolders : new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) }; return l.Where(x => !string.IsNullOrEmpty(x)).ToList(); } }
        static readonly string[][] MusicNavs = { new[] { "songs", "\uE8D6", "Songs" }, new[] { "albums", "\uE93C", "Albums" }, new[] { "artists", "\uE77B", "Artists" }, new[] { "genres", "\uE8EC", "Genres" }, new[] { "folders", "\uE8B7", "Folders" }, new[] { "loved", "\uEB51", "Favourites" }, new[] { "most", "\uE9D9", "Most played" }, new[] { "new", "\uE823", "Recently added" } };
        static readonly string[] SongSorts = { "Title", "Artist", "Album", "Newest first", "Longest first" }, SongSortIds = { "title", "artist", "album", "new", "long" };

        void WireMusic()
        {
            AskText = AskWindow; Music = new MusicLib(Store); Music.Changed += () => Ui(() => { if (!closing && View == "music") FillMusic(true); });
            WireNow(); }
        void WireNow()
        {
            Click("BtnFav", () => { if (LiveNow != null) LoveStation(LiveNow); else Love(PathNow); HeartNow(); }); Click("BtnNowOpen", () => ShowView("player")); Click("BtnQueueSave", () => { var p = List.Where(t => t.Kind == Kind.Audio).Select(t => t.Path).ToList(); if (p.Count == 0) Say("The playlist has no songs"); else NewList(p); });
            var lb = F<ListBox>("LyricBox"); lb.PreviewMouseLeftButtonUp += (s, e) => { var it = ItemsControl.ContainerFromElement(lb, e.OriginalSource as DependencyObject) as ListBoxItem; var x = it == null ? null : it.DataContext as LyricLine; if (x != null && x.At >= 0) SeekTo(x.At, true); };
            var pl = F<ListBox>("Playlist"); pl.PreviewMouseRightButtonUp += (s, e) => { var it = ItemsControl.ContainerFromElement(pl, e.OriginalSource as DependencyObject) as ListBoxItem; if (it == null) return; int i = pl.ItemContainerGenerator.IndexFromContainer(it); e.Handled = true; Pop(QueueMenu(i), null); }; pl.PreviewKeyDown += (s, e) => { if (e.Key == Key.Delete && pl.SelectedIndex >= 0) { Unqueue(pl.SelectedIndex); e.Handled = true; } };
        }
        void BuildMusic()
        {
            Page("Music.xaml", "MusicView"); Click("BtnSongsPlay", () => PlaySongs(shownSongs, 0, false)); Click("BtnSongsMix", () => PlaySongs(shownSongs, -1, true)); Click("BtnMusicBack", () => GoMusic(where.Split('|')[0])); Click("BtnMusicFolder", AddMusicFolder);
            var sort = F<ComboBox>("SongSort"); foreach (var s in SongSorts) sort.Items.Add(s); sort.SelectedIndex = Math.Max(0, Array.IndexOf(SongSortIds, S.SongSort)); sort.SelectionChanged += (s, e) => { S.SongSort = SongSortIds[sort.SelectedIndex]; SaveSoon(); FillMusic(false); };
            var q = F<TextBox>("SongSearch"); musicWait.T = Timer(200, () => { musicWait.T.Stop(); FillMusic(false); }); q.TextChanged += (s, e) => { F<TextBlock>("SongHint").Visibility = Vis(q.Text == ""); musicWait.T.Stop(); musicWait.T.Start(); };
            var l = F<ListBox>("Songs"); l.MouseDoubleClick += (s, e) => { var it = ItemsControl.ContainerFromElement(l, e.OriginalSource as DependencyObject) as ListBoxItem; if (it != null && e.ChangedButton == MouseButton.Left && !(e.OriginalSource is TextBlock && ((TextBlock)e.OriginalSource).Tag as string == "heart")) PlaySongs(shownSongs, shownSongs.IndexOf((Song)it.DataContext), S.Shuffle); };
            l.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) => { var b = e.OriginalSource as FrameworkElement; var x = b == null ? null : b.DataContext as Song; if (x != null) { Love(x.Path); e.Handled = true; } }));
            l.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && l.SelectedItem != null) { var sel = Chosen(); if (sel.Count > 1) PlaySongs(sel, 0, false); else PlaySongs(shownSongs, shownSongs.IndexOf((Song)l.SelectedItem), S.Shuffle); e.Handled = true; } else if (e.Key == Key.Delete && where.StartsWith("list|")) { FromList(Chosen()); e.Handled = true; } };
            l.PreviewMouseRightButtonUp += (s, e) => { var it = ItemsControl.ContainerFromElement(l, e.OriginalSource as DependencyObject) as ListBoxItem; if (it == null) return; if (!it.IsSelected) { l.SelectedItems.Clear(); it.IsSelected = true; } e.Handled = true; Pop(SongMenu(Chosen()), null); };
            var g = F<ListBox>("Groups"); g.MouseLeftButtonUp += (s, e) => { if (ItemsControl.ContainerFromElement(g, e.OriginalSource as DependencyObject) != null) OpenGroup(); }; g.KeyDown += (s, e) => { if (e.Key == Key.Enter) { OpenGroup(); e.Handled = true; } };
            AutomationProperties.SetName(q, "Search your music"); AutomationProperties.SetName(sort, "Sort songs by"); AutomationProperties.SetName(l, "Songs"); AutomationProperties.SetName(g, "Albums, artists or genres");
        }
        List<Song> Chosen() { var l = F<ListBox>("Songs").SelectedItems; if (l.Count < 2) return l.Cast<Song>().ToList(); var at = new Dictionary<Song, int>(); for (int i = shownSongs.Count - 1; i >= 0; i--) at[shownSongs[i]] = i; return l.Cast<Song>().OrderBy(x => { int i; return at.TryGetValue(x, out i) ? i : -1; }).ToList(); }

        // ---------- the page ----------
        bool musicOpen;
        void EnterMusic() { if (!musicOpen) { BuildMusic(); musicOpen = true; MusicNavFill(); Task.Run(() => { Music.Load(); Ui(() => { if (!closing) FillMusic(false); }); Music.Scan(MusicFolders); }); } else FillMusic(true); }
        public void GoMusic(string to) { bool other = where != to; where = to; if (other) { var q = F<TextBox>("SongSearch"); if (q.Text != "") q.Text = ""; musicWait.T.Stop(); } FillMusic(false); MusicNavFill(); var l = F<ListBox>("Songs"); if (l.Items.Count > 0 && other) l.ScrollIntoView(l.Items[0]); }
        void MusicNavFill()
        {
            var n = F<StackPanel>("MusicNav"); n.Children.Clear(); Action<string, Button> add = (id, b) => { b.Tag = id; if (where == id || where.StartsWith(id + "|")) b.SetResourceReference(Control.BackgroundProperty, "Soft"); n.Children.Add(b); };
            foreach (var x in MusicNavs) { var id = x[0]; add(id, NavButton(x[1], x[2], () => GoMusic(id))); }
            n.Children.Add(NavButton("\uE8F4", "Import a folder…", ImportFolder)); var hs = Words("Streaming", "Muted", 12); hs.Margin = new Thickness(10, 16, 0, 6); n.Children.Add(hs); foreach (var x in Site.All.Where(q => q.Music)) { var site = x; n.Children.Add(NavButton(x.Glyph, x.Name, () => GoSite(site.Id))); }
            var h = Words("Playlists", "Muted", 12); h.Margin = new Thickness(10, 16, 0, 6); n.Children.Add(h);
            foreach (var x in Music.Lists()) { var name = x; var b = NavButton("\uE8FD", name, () => GoMusic("list|" + name)); b.PreviewMouseRightButtonUp += (s, e) => { e.Handled = true; var m = new ContextMenu(); Item(m, "Play", false, () => PlaySongs(InList(name), 0, false)); Item(m, "Rename…", false, () => { var t = AskText("Rename playlist", name); if (t == null || t == name) return; t = MusicLib.Clean(t); if (t == "" || Music.HasList(t) && !string.Equals(t, name, StringComparison.OrdinalIgnoreCase)) { Say("That name cannot be used"); return; } try { Music.RenameList(name, t); if (where == "list|" + name) where = "list|" + t; MusicNavFill(); FillMusic(false); } catch (Exception ex) { Say("The playlist could not be renamed: " + ex.Message); } }); Item(m, "Delete playlist…", false, () => { if (!Confirm("Delete the playlist “" + name + "”? The songs themselves stay.")) return; try { Music.DropList(name); } catch (Exception ex) { Say("The playlist could not be deleted: " + ex.Message); return; } if (where == "list|" + name) where = "songs"; MusicNavFill(); FillMusic(false); }); Pop(m, null); }; add("list|" + name, b); }
            n.Children.Add(NavButton("\uE710", "New playlist", () => NewList(new List<string>())));
        }
        List<Song> InList(string name) { return Music.InList(name).Select(p => Music.Find(p) ?? new Song { Path = p, Title = Path.GetFileNameWithoutExtension(p), Artist = "", Album = "", Format = File.Exists(p) ? "" : "File not found" }).ToList(); }

        void FillMusic(bool keep)
        {
            if (!musicOpen) return; var all = Music.All(); var words = F<TextBox>("SongSearch").Text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var p = where.Split(new[] { '|' }, 2); string kind = p[0], key = p.Length > 1 ? p[1] : null;
            Func<Song, bool> hit = s => { foreach (var w in words) if ((s.Title + "\n" + s.Artist + "\n" + s.Album + "\n" + s.Genre).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) < 0) return false; return true; };
            bool groups = key == null && (kind == "albums" || kind == "artists" || kind == "genres" || kind == "folders"); var lg = F<ListBox>("Groups"); var ls = F<ListBox>("Songs"); string title;
            if (groups)
            {
                Func<Song, string> of = kind == "albums" ? (Func<Song, string>)AlbumKey : kind == "artists" ? (Func<Song, string>)(s => s.By) : kind == "folders" ? (Func<Song, string>)(s => Path.GetDirectoryName(s.Path)) : s => string.IsNullOrEmpty(s.Genre) ? "Unknown genre" : s.Genre; var gs = all.Where(hit).GroupBy(of, StringComparer.CurrentCultureIgnoreCase).ToList(); var tiles = new List<GroupTile>();
                foreach (var g in gs) { var f = g.OrderBy(s => s.Disc).ThenBy(s => s.Track).First(); int n = g.Count(), al = g.Select(s => s.On).Distinct(StringComparer.CurrentCultureIgnoreCase).Count(); tiles.Add(new GroupTile { Key = g.Key, Path = f.Path, Size = f.Size, Date = new DateTime(f.Changed), Kind = Kind.Audio, Name = kind == "albums" ? (f.On == "" ? "Unknown album" : f.On) : kind == "folders" ? FolderName(g.Key) : g.Key, Note = kind == "albums" ? f.Owner + (f.Year > 0 ? " · " + f.Year : "") : n + (n == 1 ? " song" : " songs") + (kind == "artists" && al > 1 ? " · " + al + " albums" : "") }); }
                tiles.Sort((a, b) => Media.Natural(a.Name, b.Name)); title = MusicNavs.First(x => x[0] == kind)[2]; if (!keep || lg.Items.Count != tiles.Count) lg.ItemsSource = tiles; shownSongs = all.Where(hit).ToList();
            }
            else
            {
                IEnumerable<Song> l; bool fix = false;
                switch (kind)
                {
                    case "albums": l = all.Where(s => Eq(AlbumKey(s), key)).OrderBy(s => s.Disc).ThenBy(s => s.Track).ThenBy(s => s.Path, StringComparer.CurrentCultureIgnoreCase); fix = true; break;
                    case "artists": l = all.Where(s => Eq(s.By, key)); break; case "folders": var under = key.TrimEnd('\\') + "\\"; l = all.Where(s => s.Path.StartsWith(under, StringComparison.OrdinalIgnoreCase)); break; case "genres": l = all.Where(s => Eq(string.IsNullOrEmpty(s.Genre) ? "Unknown genre" : s.Genre, key)); break;
                    case "loved": l = all.Where(s => s.Loved); break; case "most": l = all.Where(s => s.Plays > 0).OrderByDescending(s => s.Plays).Take(100); fix = true; break; case "new": l = all.OrderByDescending(s => s.Added).ThenBy(s => s.Path).Take(200); fix = true; break;
                    case "list": l = InList(key); fix = true; break; default: l = all; break;
                }
                var r = l.Where(hit).ToList(); if (!fix) SortSongs(r); shownSongs = r; title = key == null ? MusicNavs.First(x => x[0] == kind)[2] : kind == "albums" ? key.Split('\n')[0] : kind == "folders" ? FolderName(key) : key; if (title == "") title = "Unknown album";
                double at = -1; if (keep) { var sv = Scroller(ls); if (sv != null) at = sv.VerticalOffset; } var sel = keep ? new HashSet<string>(ls.SelectedItems.Cast<Song>().Select(s => s.Path)) : null; ls.ItemsSource = r; if (sel != null && sel.Count > 0) foreach (var s in r) if (sel.Contains(s.Path)) ls.SelectedItems.Add(s); if (at >= 0) Scroller(ls).ScrollToVerticalOffset(at);
                F<ComboBox>("SongSort").Visibility = Vis(!fix);
            }
            if (groups) F<ComboBox>("SongSort").Visibility = Visibility.Collapsed; lg.Visibility = Vis(groups); ls.Visibility = Vis(!groups); F<Button>("BtnMusicBack").Visibility = Vis(key != null && kind != "list"); F<TextBlock>("MusicTitle").Text = title;
            double sum = shownSongs.Sum(s => s.Dur); int c = shownSongs.Count; F<TextBlock>("MusicNote").Text = (c == 1 ? "1 song" : c.ToString("N0") + " songs") + (sum > 0 ? " · " + (sum >= 3600 ? (int)(sum / 3600) + " h " + (int)(sum % 3600 / 60) + " min" : Math.Max(1, (int)(sum / 60)) + " min") : "") + (Music.Scanning && Music.Total > 0 ? " · reading " + Music.Done + " of " + Music.Total : "");
            F<Button>("BtnSongsPlay").IsEnabled = F<Button>("BtnSongsMix").IsEnabled = c > 0; var em = F<FrameworkElement>("MusicEmpty"); em.Visibility = Vis(c == 0); if (c == 0) F<TextBlock>("MusicEmptyText").Text = Music.Scanning ? "Looking for songs…" : words.Length > 0 ? "Nothing matches your search" : kind == "loved" ? "Press the heart beside a song to keep it here" : kind == "most" ? "Songs you play will appear here" : kind == "list" ? "This playlist is empty. Right-click a song and choose “Add to playlist”" : "No songs were found in " + string.Join(", ", MusicFolders) + ". Add the folder where your music is."; F<Button>("BtnMusicFolder").Visibility = Vis(c == 0 && !Music.Scanning && words.Length == 0 && kind != "loved" && kind != "most" && kind != "list");
            MarkSong();
        }
        static bool Eq(string a, string b) { return string.Equals(a, b, StringComparison.CurrentCultureIgnoreCase); }
        static string FolderName(string d) { var n = Path.GetFileName(d.TrimEnd('\\')); return n == "" ? d : n; }
        static string AlbumKey(Song s) { return s.On + "\n" + (!string.IsNullOrEmpty(s.AlbumArtist) ? s.AlbumArtist : s.On == "" ? "" : Path.GetDirectoryName(s.Path)); }   // songs of one compilation lie in one folder
        void SortSongs(List<Song> r)
        {
            Comparison<Song> t = (a, b) => Media.Natural(a.Title, b.Title), al = (a, b) => { int c = Media.Natural(a.On, b.On); if (c == 0) c = a.Disc.CompareTo(b.Disc); if (c == 0) c = a.Track.CompareTo(b.Track); return c != 0 ? c : t(a, b); };
            switch (S.SongSort) { case "artist": r.Sort((a, b) => { int c = Media.Natural(a.By, b.By); return c != 0 ? c : al(a, b); }); break; case "album": r.Sort(al); break; case "new": r.Sort((a, b) => { int c = b.Added.CompareTo(a.Added); return c != 0 ? c : t(a, b); }); break; case "long": r.Sort((a, b) => { int c = b.Dur.CompareTo(a.Dur); return c != 0 ? c : t(a, b); }); break; default: r.Sort(t); break; }
        }
        static ScrollViewer Scroller(DependencyObject o) { var s = o as ScrollViewer; if (s != null) return s; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { s = Scroller(VisualTreeHelper.GetChild(o, i)); if (s != null) return s; } return null; }
        void OpenGroup() { var t = F<ListBox>("Groups").SelectedItem as GroupTile; if (t != null) GoMusic(where.Split('|')[0] + "|" + t.Key); }

        // ---------- actions ----------
        public void PlaySongs(IList<Song> l, int at, bool mix)
        {
            var p = l.Where(s => s.Format != "File not found").ToList(); if (p.Count == 0) return; if (at < 0) at = rnd.Next(p.Count); else at = Math.Max(0, p.IndexOf(l[at])); if (S.Shuffle != mix) { S.Shuffle = mix; SettingChanged(); } stay = View == "music"; try { SetList(p.Select(s => s.Path).ToList(), at); } finally { stay = false; }
        }
        string NameOf(string p, Kind k) { if (k != Kind.Audio || !musicOpen) return null; var s = Music.Find(p); return s == null ? null : s.Title + (string.IsNullOrEmpty(s.Artist) ? "" : " – " + s.Artist); }
        public ContextMenu SongMenu(List<Song> sel)
        {
            var m = new ContextMenu(); if (sel.Count == 0) return m; Item(m, "Play", false, () => { if (sel.Count > 1) PlaySongs(sel, 0, false); else PlaySongs(shownSongs, shownSongs.IndexOf(sel[0]), S.Shuffle); }); Item(m, "Play next", false, () => Queue(sel, true)); Item(m, "Add to the end of the playlist", false, () => Queue(sel, false));
            var a = Item(m, "Add to playlist", false, null); foreach (var x in Music.Lists()) { var n = x; Item(a, n, false, () => { try { Music.SaveList(n, Music.InList(n).Concat(sel.Select(s => s.Path))); Say("Added to " + n); if (where == "list|" + n) FillMusic(true); } catch (Exception ex) { Say("The playlist could not be saved: " + ex.Message); } }); } Item(a, "New playlist…", false, () => NewList(sel.Select(s => s.Path).ToList()));
            Item(m, sel.All(s => s.Loved) ? "Remove from favourites" : "Add to favourites", false, () => { bool on = !sel.All(s => s.Loved); foreach (var s in sel) if (s.Loved != on) Love(s.Path); }); m.Items.Add(new Separator());
            if (where.StartsWith("list|")) { Item(m, "Remove from this playlist", false, () => FromList(sel)); Item(m, "Move up", false, () => MoveIn(sel, -1)); Item(m, "Move down", false, () => MoveIn(sel, 1)); m.Items.Add(new Separator()); }
            if (sel.Count == 1) { var s = sel[0]; if (s.On != "") Item(m, "Go to album", false, () => GoMusic("albums|" + AlbumKey(s))); Item(m, "Go to artist", false, () => GoMusic("artists|" + s.By)); Item(m, "Show in File Explorer", false, () => System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + s.Path + "\"")); } return m;
        }
        void Queue(List<Song> sel, bool next)
        {
            var good = sel.Where(s => File.Exists(s.Path)).ToList(); if (List.Count == 0 || Index < 0) { PlaySongs(good, 0, false); return; } int at = next ? Index + 1 : List.Count; foreach (var s in good) List.Insert(at++, new Tile { Path = s.Path, Name = NameOf(s.Path, Kind.Audio) ?? s.Title, Kind = Kind.Audio }); history.Clear(); history.Add(Index); Say(good.Count == 1 ? good[0].Title + (next ? " plays next" : " was added") : good.Count + (next ? " songs play next" : " songs were added"));
        }
        public ContextMenu QueueMenu(int i) { var m = new ContextMenu(); Item(m, "Play", false, () => PlayAt(i, false)); Item(m, "Move up", false, () => Shift(i, -1)).IsEnabled = i > 0; Item(m, "Move down", false, () => Shift(i, 1)).IsEnabled = i < List.Count - 1; Item(m, "Remove from the playlist", false, () => Unqueue(i)).IsEnabled = i != Index; return m; }
        public void Shift(int i, int d) { int j = i + d; if (i < 0 || j < 0 || i >= List.Count || j >= List.Count) return; List.Move(i, j); if (Index == i) Index = j; else if (Index == j) Index = i; history.Clear(); if (Index >= 0) history.Add(Index); F<ListBox>("Playlist").SelectedIndex = j; Layout(); }
        public void Unqueue(int i) { if (i < 0 || i >= List.Count) return; if (i == Index) { Say("This file is playing now"); return; } List.RemoveAt(i); if (i < Index) Index--; history.Clear(); if (Index >= 0) history.Add(Index); Layout(); }
        void FromList(List<Song> sel) { var n = where.Substring(5); var l = Music.InList(n); foreach (var s in sel) { int i = l.FindIndex(x => Eq(x, s.Path)); if (i >= 0) l.RemoveAt(i); } SaveList(n, l); }
        void MoveIn(List<Song> sel, int d) { var n = where.Substring(5); var l = Music.InList(n); var set = new HashSet<string>(sel.Select(s => s.Path), StringComparer.OrdinalIgnoreCase); if (d < 0) { for (int i = 1; i < l.Count; i++) if (set.Contains(l[i]) && !set.Contains(l[i - 1])) { var t = l[i]; l[i] = l[i - 1]; l[i - 1] = t; } } else for (int i = l.Count - 2; i >= 0; i--) if (set.Contains(l[i]) && !set.Contains(l[i + 1])) { var t = l[i]; l[i] = l[i + 1]; l[i + 1] = t; } SaveList(n, l); }
        void SaveList(string n, List<string> l) { try { Music.SaveList(n, l); FillMusic(true); } catch (Exception ex) { Say("The playlist could not be saved: " + ex.Message); } }
        public Func<string, string, string> AskText;   // tests answer for the person
        void NewList(List<string> paths) { var t = AskText("New playlist", ""); if (t == null) return; t = MusicLib.Clean(t); if (t == "" || Music.HasList(t)) { Say(t == "" ? "A playlist needs a name" : "There is already a playlist called " + t); return; } try { Music.SaveList(t, paths); Say("Playlist " + t + " saved"); if (musicOpen) MusicNavFill(); } catch (Exception ex) { Say("The playlist could not be saved: " + ex.Message); } }
        string AskWindow(string title, string text)
        {
            var w = new Window { Title = title, Owner = Win, WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, FontFamily = Win.FontFamily, FontSize = Win.FontSize }; w.SetResourceReference(Control.BackgroundProperty, "Panel"); var b = new TextBox { Text = text, Width = title.Contains("link") ? 460 : 300, MaxLength = title.Contains("link") ? 4000 : 80 }; AutomationProperties.SetName(b, title); b.SelectAll(); bool ok = false;
            var yes = new Button { Content = "OK", IsDefault = true, Margin = new Thickness(0, 0, 8, 0) }; yes.Click += (s, e) => { ok = true; w.Close(); }; var no = new Button { Content = "Cancel", IsCancel = true }; var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) }; r.Children.Add(yes); r.Children.Add(no); var p = new StackPanel { Margin = new Thickness(18) }; p.Children.Add(b); p.Children.Add(r); w.Content = p; w.Loaded += (s, e) => b.Focus(); w.ShowDialog(); return ok ? b.Text.Trim() : null;
        }
        public void AddMusicFolder() { var d = AskFolder(MusicFolders.FirstOrDefault()); if (d != null) UseMusicFolder(d); }
        void ImportFolder() { var d = AskFolder(MusicFolders.FirstOrDefault()); if (d != null) ImportMusic(new[] { d }); }
        // Takes whole folders into the music library, with everything inside them. The files stay where they are.
        public void ImportMusic(IList<string> dirs)
        {
            if (View != "music") ShowView("music"); var l = MusicFolders; int added = 0; foreach (var x in dirs) { var d = Path.GetFullPath(x); if (l.Any(o => (d.TrimEnd('\\') + "\\").StartsWith(o.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))) continue; l.RemoveAll(o => o.StartsWith(d.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)); l.Add(d); added++; }
            if (added > 0) { S.MusicFolders = l; SaveSoon(); Say(added == 1 ? "Reading the songs in " + FolderName(dirs[0]) + "…" : "Reading the songs in " + added + " folders…"); } else Say("Already in your music; looking for new songs"); Music.Scan(MusicFolders); GoMusic(dirs.Count == 1 ? "folders|" + Path.GetFullPath(dirs[0]) : "folders");
        }
        public void UseMusicFolder(string d) { var l = MusicFolders; if (!l.Contains(d, StringComparer.OrdinalIgnoreCase)) l.Add(d); S.MusicFolders = l; SaveSoon(); if (View == "settings") ShowSettings(section); if (musicOpen) { Music.Scan(MusicFolders); FillMusic(true); } }
        public void Love(string path)
        {
            if (path == null) return; var s = Music.Find(path);
            if (s == null) { Task.Run(() => Music.Load()).ContinueWith(_ => Ui(() => { if (Music.Find(path) != null) Love(path); else Say("Only songs in your music folders can be favourites"); })); return; }
            s.Loved = !s.Loved; s.Raise("Heart"); HeartNow(); Music.SaveSoon(); if (where == "loved") FillMusic(true);
        }
        void HeartNow() { if (LiveNow != null) { F<Button>("BtnFav").Content = LiveNow.Loved ? "\uEB52" : "\uEB51"; return; } var s = PathNow == null ? null : Music.Find(PathNow); F<Button>("BtnFav").Content = s != null && s.Loved ? "\uEB52" : "\uEB51"; }
        void MarkSong() { var s = Kind == Kind.Audio ? Music.Find(PathNow) : null; if (s != nowSong && nowSong != null) nowSong.Now = false; nowSong = s; if (s != null) s.Now = true; if (Kind == Kind.Audio) HeartNow(); }

        // ---------- what plays now ----------
        int countFor; void SongStarted(string path)
        {
            int id = loadId; lyric = null; F<FrameworkElement>("LyricPane").Visibility = Visibility.Collapsed; F<ListBox>("LyricBox").ItemsSource = null; F<TextBlock>("AudioFormat").Text = ""; MarkSong(); NowStrip(); bool live = LiveNow != null;
            if (S.ShowLyrics && !live) Task.Run(() => { var t = Lyrics.Beside(path); return t == null ? null : Lyrics.Parse(t); }).ContinueWith(x => { if (x.Result != null && x.Result.Count > 0) Ui(() => { if (id == loadId) ShowLyrics(x.Result); }); });
            Later(700, id, () => { var e = Engine; Task.Run(() => { double hz, kb; double.TryParse(e.Get("audio-params/samplerate"), NumberStyles.Any, CultureInfo.InvariantCulture, out hz); double.TryParse(e.Get("audio-bitrate"), NumberStyles.Any, CultureInfo.InvariantCulture, out kb); var c = e.Get("audio-codec-name"); var f = e.Get("audio-params/format") ?? ""; int bits = !MusicLib.Lossless(c) || f.StartsWith("f") || f.StartsWith("d") ? 0 : f.StartsWith("s16") ? 16 : f.StartsWith("s32") ? c.Contains("32") ? 32 : 24 : 0; var ch = e.Get("audio-params/channel-count"); var s = MusicLib.Describe(c, hz, bits, kb / 1000); return s + (s == "" ? "" : ch == "1" ? " · Mono" : ch == "2" ? " · Stereo" : " · " + ch + " channels"); }).ContinueWith(x => { if (x.Exception == null) Ui(() => { if (id == loadId && !closing) F<TextBlock>("AudioFormat").Text = x.Result; }); }); });
            if (!live) Later(20000, id, () => { if (countFor != id && Music.Used) { countFor = id; Task.Run(() => Music.Played(path)); } });   // a song counts as played after 20 seconds
        }
        void SongTags() { if (lyric != null || !S.ShowLyrics || meta == null || Kind != Kind.Audio) return; foreach (var x in meta) if (x.Key.StartsWith("lyrics", StringComparison.OrdinalIgnoreCase) || x.Key.StartsWith("unsynced", StringComparison.OrdinalIgnoreCase) || x.Key.StartsWith("syncedlyrics", StringComparison.OrdinalIgnoreCase)) { var l = Lyrics.Parse(x.Value as string); if (l.Count > 0) { ShowLyrics(l); return; } } }
        void ShowLyrics(List<LyricLine> l) { lyric = l; var b = F<ListBox>("LyricBox"); b.ItemsSource = l; F<FrameworkElement>("LyricPane").Visibility = Vis(!Pip); if (l.Count > 0) b.ScrollIntoView(l[0]); }
        void FollowLyrics()
        {
            if (lyric == null || lyric.Count == 0 || lyric[0].At < 0 || View != "player") return; int i = lyric.Count - 1; while (i >= 0 && lyric[i].At > Pos + 0.15) i--; var b = F<ListBox>("LyricBox"); if (b.SelectedIndex == i) return; b.SelectedIndex = i; if (i >= 0) { b.ScrollIntoView(lyric[Math.Min(lyric.Count - 1, i + 5)]); b.ScrollIntoView(lyric[Math.Max(0, i - 3)]); b.ScrollIntoView(lyric[i]); }
        }
        void NowStrip() { bool on = Kind == Kind.Audio && Index >= 0 && View != "player"; F<FrameworkElement>("NowStrip").Visibility = Vis(on); if (!on) return; F<TextBlock>("NowTitle").Text = F<TextBlock>("AudioTitle").Text; F<TextBlock>("NowArtist").Text = F<TextBlock>("AudioArtist").Text; F<Image>("NowCover").Source = F<Image>("Cover").Source; }
    }
}
