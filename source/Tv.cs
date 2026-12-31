// TV: the programme guide (XMLTV), catch-up, channel logos, recording and reminders.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;

namespace AioPlayer
{
    public class Show
    {
        public int From, To; public string Title, More; static readonly DateTime Zero = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static int Sec(DateTime utc) { return (int)(utc - Zero).TotalSeconds; } public static DateTime Utc(int s) { return Zero.AddSeconds(s); } public static DateTime Here(int s) { return Utc(s).ToLocalTime(); } public static int Now { get { return Sec(DateTime.UtcNow); } }
        public string Hours { get { return Here(From).ToString("t") + " \u2013 " + Here(To).ToString("t"); } }
        public string Day { get { var d = Here(From).Date; int n = (int)(d - DateTime.Now.Date).TotalDays; return n == 0 ? "Today" : n == 1 ? "Tomorrow" : n == -1 ? "Yesterday" : d.ToString("dddd d MMMM"); } }
    }

    // What is on, for the channels of one playlist only.
    public class Guide
    {
        static readonly Show[] None = new Show[0]; public Dictionary<string, Show[]> By = new Dictionary<string, Show[]>(StringComparer.OrdinalIgnoreCase); public Dictionary<string, string> Names = new Dictionary<string, string>(); public int Zone, Count;
        // Names are compared without case, signs and the words that only tell the picture size.
        public static string Plain(string s) { if (string.IsNullOrEmpty(s)) return ""; s = Regex.Replace(s.ToLowerInvariant(), @"\b(uhd|fhd|hd|sd|4k|hevc|h\.?265|1080p?|720p?|raw)\b|\[[^\]]*\]|\([^)]*\)", ""); var b = new StringBuilder(s.Length); foreach (var c in s) if (char.IsLetterOrDigit(c) || c == '+') b.Append(c); return b.ToString(); }
        public static int Time(string s, out int zone)
        {
            zone = 0; if (s == null) return 0; s = s.Trim(); int n = 0; while (n < s.Length && char.IsDigit(s[n])) n++; if (n < 8) return 0; var d = s.Substring(0, Math.Min(14, n)).PadRight(14, '0'); DateTime t; if (!DateTime.TryParseExact(d, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out t)) return 0;
            var z = s.Substring(n).Trim().Replace(":", ""); if (z.Length >= 5 && (z[0] == '+' || z[0] == '-')) { int v; if (int.TryParse(z.Substring(1, 4), out v)) zone = (v / 100 * 60 + v % 100) * (z[0] == '-' ? -1 : 1); } return Show.Sec(t) - zone * 60;
        }
        static string Cut(string s, int n) { s = s == null ? "" : Regex.Replace(s, @"\s+", " ").Trim(); return s.Length > n ? s.Substring(0, n - 1) + "\u2026" : s; }
        class Capped : Stream
        {
            readonly Stream s; long left; public Capped(Stream s, long max) { this.s = s; left = max; } public override int Read(byte[] b, int o, int c) { int n = s.Read(b, o, c); left -= n; if (left < 0) throw new InvalidDataException("the guide is too large"); return n; }
            public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } } public override long Length { get { throw new NotSupportedException(); } } public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } } public override void Flush() { } public override long Seek(long a, SeekOrigin b) { throw new NotSupportedException(); } public override void SetLength(long v) { } public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
        }
        // Reads an XMLTV file piece by piece, keeping only what the playlist can show.
        public void Add(Stream raw, List<Station> channels, int now)
        {
            var bs = new BufferedStream(raw, 1 << 16); int a = bs.ReadByte(), b = bs.ReadByte(); Stream s = new Joined(new[] { a, b }.Where(x => x >= 0).Select(x => (byte)x).ToArray(), bs); if (a == 0x1f && b == 0x8b) s = new GZipStream(s, CompressionMode.Decompress); s = new Capped(s, 1L << 30);
            var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); var names = new Dictionary<string, int>(); Action<Dictionary<string, int>, string, int> put = (d, k, back) => { if (string.IsNullOrEmpty(k)) return; int o; d.TryGetValue(k, out o); d[k] = Math.Max(o, back); };
            foreach (var c in channels) { int back = Math.Max(3, Math.Min(14 * 24, c.CatchDays * 24)); put(ids, c.TvgId, back); put(names, Plain(c.TvgName), back); put(names, Plain(c.Name), back); }
            var keep = new Dictionary<string, List<Show>>(StringComparer.OrdinalIgnoreCase); var from = new Dictionary<string, int>(ids, StringComparer.OrdinalIgnoreCase); bool zoned = false; var same = new Dictionary<string, string>();
            Func<string, string> one = t => { string o; if (same.TryGetValue(t, out o)) return o; if (same.Count < 200000) same[t] = t; return t; };
            using (var r = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = true, IgnoreProcessingInstructions = true, CheckCharacters = false, MaxCharactersInDocument = 0 }))
            {
                try
                {
                    r.MoveToContent(); r.Read(); while (!r.EOF)
                    {
                        if (r.NodeType != XmlNodeType.Element) { r.Read(); continue; }
                        if (r.Name == "channel")
                        {
                            var id = (r.GetAttribute("id") ?? "").Trim(); if (id == "") { r.Skip(); continue; } using (var q = r.ReadSubtree()) { q.Read(); q.Read(); while (!q.EOF) if (q.NodeType == XmlNodeType.Element && q.Name == "display-name") { var n = Plain(q.ReadElementContentAsString()); int back; if (n != "" && names.TryGetValue(n, out back)) { if (!Names.ContainsKey(n)) Names[n] = id; put(from, id, back); } } else q.Read(); } r.Read(); continue;
                        }
                        if (r.Name == "programme")
                        {
                            var id = (r.GetAttribute("channel") ?? "").Trim(); int back, z, z2; if (!from.TryGetValue(id, out back)) { r.Skip(); continue; } int f = Time(r.GetAttribute("start"), out z), t = Time(r.GetAttribute("stop"), out z2); if (f == 0 || f > now + 8 * 86400 || (t > 0 ? t : f + 3600) < now - back * 3600) { r.Skip(); continue; }
                            if (!zoned) { Zone = z; zoned = true; } string title = null, desc = null, sub = null, cat = null, ep = null; using (var q = r.ReadSubtree()) { q.Read(); q.Read(); while (!q.EOF) { if (q.NodeType != XmlNodeType.Element) { q.Read(); continue; } if (q.Name == "title" && title == null) title = q.ReadElementContentAsString(); else if (q.Name == "desc" && desc == null) desc = q.ReadElementContentAsString(); else if (q.Name == "sub-title" && sub == null) sub = q.ReadElementContentAsString(); else if (q.Name == "category" && cat == null) cat = q.ReadElementContentAsString(); else if (q.Name == "episode-num" && q.GetAttribute("system") == "onscreen") ep = q.ReadElementContentAsString(); else q.Skip(); } } r.Read();
                            List<Show> l; if (!keep.TryGetValue(id, out l)) keep[id] = l = new List<Show>(); l.Add(new Show { From = f, To = t > f ? t : 0, Title = one(Cut(title, 160)), More = one(string.Join(" \u00B7 ", new[] { Cut(sub, 120), Cut(ep, 30), Cut(cat, 40), Cut(desc, 420) }.Where(x => x != ""))) }); continue;
                        }
                        r.Skip();
                    }
                }
                catch (XmlException) { if (keep.Count == 0) throw; }   // a file that was cut off still gives what came before
            }
            foreach (var k in keep)
            {
                var l = k.Value.OrderBy(x => x.From).ToList(); var o = new List<Show>(l.Count); foreach (var x in l) { var p = o.Count == 0 ? null : o[o.Count - 1]; if (p != null && p.From == x.From) continue; if (p != null && (p.To == 0 || p.To > x.From)) p.To = x.From; o.Add(x); } if (o.Count > 0 && o[o.Count - 1].To == 0) o[o.Count - 1].To = o[o.Count - 1].From + 3600; if (!By.ContainsKey(k.Key)) { By[k.Key] = o.ToArray(); Count += o.Count; }
            }
        }
        class Joined : Stream
        {
            readonly byte[] h; int at; readonly Stream s; public Joined(byte[] h, Stream s) { this.h = h; this.s = s; } public override int Read(byte[] b, int o, int c) { if (at >= h.Length) return s.Read(b, o, c); int n = Math.Min(c, h.Length - at); Buffer.BlockCopy(h, at, b, o, n); at += n; return n; }
            public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } } public override long Length { get { throw new NotSupportedException(); } } public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } } public override void Flush() { } public override long Seek(long a, SeekOrigin b) { throw new NotSupportedException(); } public override void SetLength(long v) { } public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
        }
        public Show[] Of(Station s)
        {
            if (s == null) return None; Show[] l; if (!string.IsNullOrEmpty(s.TvgId) && By.TryGetValue(s.TvgId, out l)) return l; string id; if (Names.Count > 0 && (Names.TryGetValue(Plain(s.TvgName), out id) || Names.TryGetValue(Plain(s.Name), out id)) && By.TryGetValue(id, out l)) return l; return None;
        }
        public static int Find(Show[] l, int t) { int a = 0, b = l.Length - 1, r = -1; while (a <= b) { int m = (a + b) / 2; if (l[m].From <= t) { r = m; a = m + 1; } else b = m - 1; } return r; }
        public Show At(Station s, int t) { var l = Of(s); int i = Find(l, t); return i >= 0 && l[i].To > t ? l[i] : null; }
        public Show After(Station s, int t) { var l = Of(s); int i = Find(l, t) + 1; return i < l.Length ? l[i] : null; }

        // A small copy on disk, so the guide is there at once next time.
        public void Write(string f)
        {
            using (var w = new BinaryWriter(new BufferedStream(File.Create(f + ".tmp"), 1 << 16))) { w.Write(0x31475641); w.Write(Zone); w.Write(Names.Count); foreach (var n in Names) { w.Write(n.Key); w.Write(n.Value); } w.Write(By.Count); foreach (var k in By) { w.Write(k.Key); w.Write(k.Value.Length); foreach (var s in k.Value) { w.Write(s.From); w.Write(s.To); w.Write(s.Title); w.Write(s.More); } } } if (File.Exists(f)) File.Delete(f); File.Move(f + ".tmp", f);
        }
        public static Guide Read(string f)
        {
            long most = new FileInfo(f).Length;   // a damaged file must not ask for more than it can hold
            using (var r = new BinaryReader(new BufferedStream(File.OpenRead(f), 1 << 16))) { if (r.ReadInt32() != 0x31475641) return null; var g = new Guide { Zone = r.ReadInt32() }; int n = r.ReadInt32(); for (int i = 0; i < n; i++) { var k = r.ReadString(); g.Names[k] = r.ReadString(); } n = r.ReadInt32(); for (int i = 0; i < n; i++) { var k = r.ReadString(); int many = r.ReadInt32(); if (many < 0 || many > most / 10) throw new InvalidDataException("The saved guide is damaged"); var l = new Show[many]; for (int j = 0; j < l.Length; j++) l[j] = new Show { From = r.ReadInt32(), To = r.ReadInt32(), Title = r.ReadString(), More = r.ReadString() }; g.By[k] = l; g.Count += l.Length; } return g; }
        }
        public void Move(double hours) { int d = (int)(hours * 3600); if (d != 0) foreach (var l in By.Values) foreach (var s in l) { s.From += d; s.To += d; } }
        public static Stream Open(string from)
        {
            if (!Web.IsStream(from)) return File.OpenRead(from); ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(from); r.UserAgent = "All-in-One-Player/1.0"; r.Timeout = r.ReadWriteTimeout = 30000; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; return r.GetResponse().GetResponseStream();
        }
    }

    // Links to programmes that are over, in the forms that playlists use.
    public static class CatchUp
    {
        public static bool Has(Station s, Show p) { return s != null && p != null && s.Tv && s.Catch != null && p.From < Show.Now && p.From > Show.Now - Math.Max(1, Math.Min(400, s.CatchDays)) * 86400; }
        public static string Fill(string t, int from, int to, int now, int zone)
        {
            var u = Show.Utc(from).AddMinutes(zone); var e = Show.Utc(to).AddMinutes(zone); return Regex.Replace(t, @"\$?\{([a-zA-Z-]+)(?::([^}]*))?\}", m =>
            {
                string k = m.Groups[1].Value, f = m.Groups[2].Value; Func<DateTime, string> date = d => { var b = new StringBuilder(); foreach (var c in f) b.Append(c == 'Y' ? d.ToString("yyyy") : c == 'm' ? d.ToString("MM") : c == 'd' ? d.ToString("dd") : c == 'H' ? d.ToString("HH") : c == 'M' ? d.ToString("mm") : c == 'S' ? d.ToString("ss") : c.ToString()); return b.ToString(); }; Func<int, string> num = v => { int q; return (int.TryParse(f, out q) && q > 1 ? v / q : v).ToString(); };
                switch (k) { case "utc": case "start": case "catchup-start": return f == "" ? from.ToString() : date(u); case "utcend": case "end": return f == "" ? to.ToString() : date(e); case "lutc": case "now": case "timestamp": return f == "" ? now.ToString() : date(Show.Utc(now).AddMinutes(zone)); case "duration": return num(to - from); case "offset": return num(now - from); case "Y": return u.ToString("yyyy"); case "m": return u.ToString("MM"); case "d": return u.ToString("dd"); case "H": return u.ToString("HH"); case "M": return u.ToString("mm"); case "S": return u.ToString("ss"); } return m.Value;
            });
        }
        public static string Link(Station s, Show p, int zone)
        {
            int now = Show.Now, to = Math.Min(p.To, now), z = zone; string kind = s.Catch.ToLowerInvariant(), src = s.CatchSource ?? ""; var u = s.Url;
            if (kind == "xc" || src == "" && kind == "default") { var m = Regex.Match(u, @"^(https?://[^/]+)/(?:live/)?([^/]+)/([^/]+)/([^/.?]+)(\.m3u8|\.ts)?$"); if (m.Success) return m.Groups[1].Value + "/timeshift/" + m.Groups[2].Value + "/" + m.Groups[3].Value + "/" + Math.Max(1, (p.To - p.From + 59) / 60) + "/" + Fill("{Y}-{m}-{d}:{H}-{M}", p.From, p.To, now, z) + "/" + m.Groups[4].Value + (m.Groups[5].Success ? m.Groups[5].Value : ".ts"); }
            if (kind == "flussonic" || kind == "flussonic-hls" || kind == "flussonic-ts" || kind == "fs") { var m = Regex.Match(u, @"^(https?://[^/]+/.*)/([^/?]*)(\?.*)?$"); if (m.Success) return m.Groups[1].Value + "/archive-" + p.From + "-" + (p.To - p.From) + (m.Groups[2].Value.EndsWith(".m3u8") ? ".m3u8" : ".ts") + m.Groups[3].Value; }
            if (kind == "append") return u + Fill(src, p.From, to, now, z); if (src != "" && (kind == "default" || src.StartsWith("http", StringComparison.OrdinalIgnoreCase))) return Fill(src, p.From, to, now, z); return u + (u.Contains("?") ? "&" : "?") + "utc=" + p.From + "&lutc=" + now;
        }
    }

    // Channel pictures: fetched when a row is first seen, kept small, the oldest let go.
    public static class Logos
    {
        public static bool On = true; public static string Dir; static readonly Dictionary<string, LinkedListNode<KeyValuePair<string, ImageSource>>> have = new Dictionary<string, LinkedListNode<KeyValuePair<string, ImageSource>>>(); static readonly LinkedList<KeyValuePair<string, ImageSource>> order = new LinkedList<KeyValuePair<string, ImageSource>>(); static readonly HashSet<string> asked = new HashSet<string>(); static readonly Stack<KeyValuePair<string, Action>> wait = new Stack<KeyValuePair<string, Action>>(); static int busy; public const int Most = 240; public static int Held { get { lock (have) return have.Count; } }
        public static ImageSource Get(string url, Action ready)
        {
            if (!On || string.IsNullOrEmpty(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null; lock (have)
            {
                LinkedListNode<KeyValuePair<string, ImageSource>> n; if (have.TryGetValue(url, out n)) { order.Remove(n); order.AddFirst(n); return n.Value.Value; } if (!asked.Add(url)) return null; wait.Push(new KeyValuePair<string, Action>(url, ready)); if (busy < 4) { busy++; ThreadPool.QueueUserWorkItem(_ => Work()); } return null;
            }
        }
        public static void Clear() { lock (have) { have.Clear(); order.Clear(); asked.Clear(); wait.Clear(); } }
        static void Work()
        {
            while (true)
            {
                KeyValuePair<string, Action> x; lock (have) { if (wait.Count == 0) { busy--; return; } x = wait.Pop(); if (wait.Count > 120) { foreach (var w in wait) asked.Remove(w.Key); wait.Clear(); } } ImageSource b = null; try { b = Load(x.Key); } catch { }
                lock (have) { if (!asked.Contains(x.Key)) continue; if (b == null) continue; have[x.Key] = order.AddFirst(new KeyValuePair<string, ImageSource>(x.Key, b)); while (order.Count > Most) { var l = order.Last; order.RemoveLast(); have.Remove(l.Value.Key); asked.Remove(l.Value.Key); } } var d = Application.Current == null ? null : Application.Current.Dispatcher; if (d != null) d.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, x.Value);
            }
        }
        static ImageSource Load(string url)
        {
            string f = null; if (Dir != null) using (var h = SHA1.Create()) f = Path.Combine(Dir, BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-", "") + ".png"); byte[] d; if (f != null && File.Exists(f)) { try { return Decode(File.ReadAllBytes(f)); } catch { try { File.Delete(f); } catch { } } }
            {
                d = Web.Bytes(url, 3 << 20, 8000); var big = Decode(d); var s = Math.Min(1.0, Math.Min(96.0 / big.PixelWidth, 60.0 / big.PixelHeight)); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(s < 1 ? new TransformedBitmap(big, new ScaleTransform(s, s)) : (BitmapSource)big)); using (var m = new MemoryStream()) { e.Save(m); d = m.ToArray(); } if (f != null) try { Directory.CreateDirectory(Dir); File.WriteAllBytes(f, d); } catch { }
            }
            return Decode(d);
        }
        // Many channels leave many small files; the oldest go when there are more than 6000 or 60 MB.
        public static void Trim() { try { if (Dir == null || !Directory.Exists(Dir)) return; var l = new DirectoryInfo(Dir).GetFiles().OrderByDescending(x => x.LastWriteTimeUtc).ToList(); long sum = 0; for (int i = 0; i < l.Count; i++) { sum += l[i].Length; if (i >= 6000 || sum > 60L << 20) try { l[i].Delete(); } catch { } } } catch { } }
        static BitmapImage Decode(byte[] d)
        {
            // A small download can hold a huge picture, so its size is read first and it is decoded no larger than needed.
            var head = BitmapDecoder.Create(new MemoryStream(d), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0]; int w = head.PixelWidth, h = head.PixelHeight;
            var b = new BitmapImage(); b.BeginInit(); if (Math.Max(w, h) > 400) { if (w >= h) b.DecodePixelWidth = 400; else b.DecodePixelHeight = 400; } b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.StreamSource = new MemoryStream(d); b.EndInit(); b.Freeze(); return b;
        }
    }

    public class Plan { public string Name, Url, Agent, Referer, Title; public int From, To; public bool Record, Told; }

    // Records a channel without showing it.
    public sealed class Tape : IDisposable
    {
        Mpv m; public readonly string File_; public readonly Station S; public readonly int Until; public string Failed; public bool Done; public object Tag;
        public Tape(Station s, string file, int until)
        {
            S = s; File_ = file; Until = until; m = new Mpv(new Dictionary<string, string> { {"config","no"},{"terminal","no"},{"load-scripts","no"},{"ytdl","no"},{"vo","null"},{"ao","null"},{"hwdec","no"},{"vd-lavc-threads","1"},{"vd-lavc-skipframe","all"},{"vd-lavc-skiploopfilter","all"},{"idle","yes"},{"cache","yes"},{"demuxer-max-bytes","16MiB"},{"demuxer-max-back-bytes","0"},{"network-timeout","20"},{"autocreate-playlist","no"},{"stream-record",file} });
            var o = new List<string>(); Shell.LiveOptions(s, o); m.Got += (id, why, err) => { if (id == Mpv.EndFile) { if (err < 0) Failed = Mpv.ErrorText(err); Done = true; } }; m.StartLoop(); m.Cmd("loadfile", s.Url, "replace", "-1", string.Join(",", o.Where(x => !x.StartsWith("demuxer-max")))); m.Set("pause", false);
        }
        public void Dispose() { if (m == null) return; var x = m; m = null; try { x.Cmd("stop"); Thread.Sleep(150); x.Dispose(); } catch { } }
    }

    // The guide as a table: channels down, hours across. Only what is on screen is drawn.
    public class GuideView : FrameworkElement
    {
        public const double Row = 54, Head = 30; public double Side = 190, Px = 4.2; public List<Station> Rows = new List<Station>(); public Guide G; public int Left; double top; public Station Chosen; public Show Picked; public Action<Station, Show> Pick, Open; public Action<Station, Show> Menu; public Action Moved; public HashSet<string> Planned = new HashSet<string>(); public string Playing; public int Drawn; Point down; int downLeft; double downTop; bool drag, moved;
        public GuideView() { Focusable = true; ClipToBounds = true; FocusVisualStyle = null; AutomationProperties.SetName(this, "Programme guide"); SizeChanged += (s, e) => { Side = ActualWidth < 620 ? 130 : 190; Clamp(); }; }
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this); }
        public double Top { get { return top; } set { top = value; Clamp(); InvalidateVisual(); if (Moved != null) Moved(); } } public double Tall { get { return Math.Max(0, Rows.Count * Row - (ActualHeight - Head)); } } void Clamp() { top = Math.Max(0, Math.Min(Tall, top)); }
        public void Go(int left) { int now = Show.Now; Left = Math.Max(now - 14 * 86400, Math.Min(now + 8 * 86400, left)) / 60 * 60; InvalidateVisual(); if (Moved != null) Moved(); }
        public void Now() { Go((Show.Now - 1500) / 1800 * 1800); }
        double X(int t) { return Side + (t - Left) / 60.0 * Px; } int T(double x) { return Left + (int)((x - Side) / Px * 60); }
        public Station RowAt(double y) { int i = (int)((y - Head + top) / Row); return y < Head || i < 0 || i >= Rows.Count ? null : Rows[i]; }
        public Show ShowAt(Point p) { var s = RowAt(p.Y); return s == null || G == null || p.X < Side ? null : G.At(s, T(p.X)); }
        public void Choose(Station s, Show p, bool see = true)
        {
            Chosen = s; Picked = p; if (see && s != null && ActualHeight > Head + Row) { int i = Rows.IndexOf(s); if (i * Row < top) top = i * Row; else if ((i + 1) * Row > top + ActualHeight - Head) top = (i + 1) * Row - (ActualHeight - Head); Clamp(); if (p != null) { int wide = (int)((ActualWidth - Side) / Px * 60); if (p.From >= Left + wide - 900) Go(p.From - 1800); else if (p.To <= Left + 600) Go(p.From - 900); } } InvalidateVisual(); if (Moved != null) Moved(); if (Pick != null) Pick(s, p);
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); down = e.GetPosition(this); downLeft = Left; downTop = top; moved = false; drag = true; CaptureMouse(); e.Handled = true; if (e.ClickCount == 2) { var s = RowAt(down.Y); if (s != null && Open != null) { drag = false; ReleaseMouseCapture(); Open(s, ShowAt(down)); } } }
        protected override void OnMouseMove(MouseEventArgs e) { if (!drag) return; var p = e.GetPosition(this); if (!moved && (p - down).Length < 6) return; moved = true; Go(downLeft - (int)((p.X - down.X) / Px * 60)); Top = downTop - (p.Y - down.Y); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!drag) return; drag = false; ReleaseMouseCapture(); if (moved) return; var s = RowAt(down.Y); if (s != null) Choose(s, ShowAt(down) ?? (down.X < Side && G != null ? G.At(s, Show.Now) : null), false); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { drag = false; }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { var p = e.GetPosition(this); var s = RowAt(p.Y); if (s == null) return; e.Handled = true; var w = ShowAt(p); Choose(s, w, false); if (Menu != null) Menu(s, w); }
        protected override void OnMouseWheel(MouseWheelEventArgs e) { e.Handled = true; if (Keyboard.Modifiers == ModifierKeys.Shift) Go(Left - e.Delta * 15); else Top = top - e.Delta * 0.9; }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Rows.Count == 0) return; int i = Math.Max(0, Chosen == null ? 0 : Rows.IndexOf(Chosen)); int now = Show.Now; Action<int> row = n => { n = Math.Max(0, Math.Min(Rows.Count - 1, n)); int t = Picked != null ? Math.Max(Picked.From, Math.Min(Picked.To - 1, Math.Max(now, Picked.From))) : now; Choose(Rows[n], G == null ? null : G.At(Rows[n], t)); }; int page = Math.Max(1, (int)((ActualHeight - Head) / Row) - 1); var k = e.Key; e.Handled = true;
            if (k == Key.Up) row(i - (Chosen == null ? 0 : 1)); else if (k == Key.Down) row(i + (Chosen == null ? 0 : 1)); else if (k == Key.PageUp) row(i - page); else if (k == Key.PageDown) row(i + page); else if (k == Key.Home) { Now(); row(0); } else if (k == Key.End) row(Rows.Count - 1); else if (k == Key.Enter) { if (Chosen != null && Open != null) Open(Chosen, Picked); }
            else if (k == Key.Left || k == Key.Right) { if (Chosen == null) { row(0); return; } if (G == null) return; var l = G.Of(Chosen); int j = Picked == null ? Guide.Find(l, now) : Array.IndexOf(l, Picked); j += k == Key.Left ? -1 : 1; if (j >= 0 && j < l.Length) Choose(Chosen, l[j]); } else e.Handled = false;
        }
        protected override void OnRender(DrawingContext g)
        {
            Func<string, System.Windows.Media.Brush> b = k => (System.Windows.Media.Brush)FindResource(k); double w = ActualWidth, h = ActualHeight, dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; System.Windows.Media.Brush bg = b("Bg"), text = b("Text"), muted = b("Muted"), raised = b("Raised"), soft = b("Soft"), accent = b("Accent"); var line = new Pen(b("Line"), 1); g.DrawRectangle(bg, null, new Rect(0, 0, w, h)); if (w < 200 || h < 60) return; int now = Show.Now; Drawn = 0;
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); Func<string, double, System.Windows.Media.Brush, double, FormattedText> t = (s, z, c, m) => new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, z, c, dpi) { MaxTextWidth = Math.Max(1, m), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            int a = (int)(top / Row), z1 = Math.Min(Rows.Count - 1, (int)((top + h - Head) / Row)); g.PushClip(new RectangleGeometry(new Rect(0, Head, w, h - Head)));
            for (int i = a; i <= z1; i++)
            {
                var s = Rows[i]; double y = Math.Round(Head + i * Row - top); var l = G == null ? new Show[0] : G.Of(s); g.PushClip(new RectangleGeometry(new Rect(Side, y, w - Side, Row))); int j = Math.Max(0, Guide.Find(l, Left)); bool any = false;
                for (; j < l.Length && X(l[j].From) < w; j++)
                {
                    var p = l[j]; double x0 = Math.Max(Side, X(p.From)), x1 = X(p.To); if (x1 <= Side) continue; any = true; Drawn++; bool on = p.From <= now && p.To > now, past = p.To <= now, sel = p == Picked && s == Chosen; var r = new Rect(x0 + 1, y + 2, Math.Max(1, x1 - x0 - 2), Row - 4); g.DrawRoundedRectangle(on ? soft : raised, sel ? new Pen(accent, 2) : null, r, 5, 5); double wide = r.Width - 16; if (wide < 14) continue; bool replay = past && CatchUp.Has(s, p), plan = Planned.Contains(s.Url + "|" + p.From); double less = replay || plan ? 18 : 0;
                    g.DrawText(t(p.Title, 13, past && !replay ? muted : text, wide - less), new Point(r.X + 8, y + 8)); g.DrawText(t(Show.Here(p.From).ToString("t"), 11.5, muted, wide), new Point(r.X + 8, y + 29)); if (less > 0 && wide > 40) g.DrawText(new FormattedText(plan ? "\uE7C8" : "\uE81C", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe MDL2 Assets"), 12, plan ? b("AccentText") : muted, dpi), new Point(r.Right - 20, y + 10));
                }
                if (!any) g.DrawText(t("No programme information", 12, muted, w - Side - 30), new Point(Side + 10, y + 18)); g.Pop();
                bool play = Playing != null && s.Url == Playing; if (s == Chosen) g.DrawRoundedRectangle(soft, null, new Rect(2, y + 2, Side - 6, Row - 4), 5, 5); if (play) g.DrawRectangle(accent, null, new Rect(2, y + 8, 3, Row - 16)); double tx = 12; if (Side > 150) { var pic = s.Pic; if (pic != null) { double k = Math.Min(40 / pic.Width, 30 / pic.Height); g.DrawImage(pic, new Rect(12 + (40 - pic.Width * k) / 2, y + (Row - pic.Height * k) / 2, pic.Width * k, pic.Height * k)); } else if (s.Number > 0) { var n = t(s.Number.ToString(), 13, muted, 40); g.DrawText(n, new Point(12 + (40 - n.Width) / 2, y + 17)); } tx = 60; } var nm = t(s.Name, 13, text, Side - tx - 10); nm.MaxLineCount = 2; g.DrawText(nm, new Point(tx, y + Math.Max(4, (Row - nm.Height) / 2))); g.DrawLine(line, new Point(0, y + Row - 0.5), new Point(w, y + Row - 0.5));
            }
            if (X(now) > Side && X(now) < w) g.DrawRectangle(accent, null, new Rect(X(now) - 1, Head, 2, h)); g.Pop(); g.DrawRectangle(b("Panel"), null, new Rect(0, 0, w, Head)); g.DrawText(t(new Show { From = Left + 900 }.Day, 12.5, text, Side - 20), new Point(12, 6)); int half = 1800; g.PushClip(new RectangleGeometry(new Rect(Side, 0, w - Side, Head)));
            int first = Show.Sec(DateTime.SpecifyKind(Show.Here(Left).Date, DateTimeKind.Local).ToUniversalTime()); for (int q = first + (Left - first) / half * half; X(q) < w; q += half) { double x = Math.Round(X(q)) + 0.5; g.DrawLine(line, new Point(x, 20), new Point(x, Head)); g.DrawText(t(Show.Here(q).ToString("t"), 12, muted, half / 60 * Px - 8), new Point(x + 5, 6)); } g.Pop(); g.DrawLine(line, new Point(0, Head - 0.5), new Point(w, Head - 0.5));
        }
    }
}
