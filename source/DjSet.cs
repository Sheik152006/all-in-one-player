// Plans a whole DJ set from the user's own songs, and the page's drum pads.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace AioPlayer
{
    public class SetKind
    {
        public string Name, Note; public double Each; public Func<double, double> Curve;   // the wished energy, 0 calm to 1 wild, over the set
        static double Ease(double a, double b, double u) { u = Math.Max(0, Math.Min(1, u)); return a + (b - a) * u * u * (3 - 2 * u); }
        public static readonly SetKind[] All = {
            new SetKind { Name = "Full night", Note = "Warms up, climbs to a peak and calms down at the end.", Each = 165, Curve = u => u < 0.65 ? Ease(0.15, 1, u / 0.65) : u < 0.85 ? 1 : Ease(1, 0.35, (u - 0.85) / 0.15) },
            new SetKind { Name = "Party", Note = "High energy with short rests, quick changes.", Each = 120, Curve = u => 0.78 + 0.2 * Math.Sin(u * 18) },
            new SetKind { Name = "Warm-up", Note = "Starts softly and builds slowly.", Each = 210, Curve = u => Ease(0.05, 0.65, u) },
            new SetKind { Name = "Club peak", Note = "Climbs fast and stays at the top.", Each = 150, Curve = u => Ease(0.6, 1, u * 4) },
            new SetKind { Name = "Workout", Note = "Warm-up, intervals, cool-down.", Each = 135, Curve = u => u < 0.12 ? Ease(0.35, 0.8, u / 0.12) : u > 0.9 ? Ease(0.9, 0.2, (u - 0.9) * 10) : 0.8 + 0.2 * Math.Sign(Math.Sin(u * 30)) },
            new SetKind { Name = "Chill", Note = "Calm songs and long blends.", Each = 230, Curve = u => 0.15 + 0.12 * Math.Sin(u * 9) } };
        public static SetKind Named(string n) { return All.FirstOrDefault(k => k.Name == n) ?? All[0]; }
    }

    public static class SetPlan
    {
        // How well b follows a: tempo, key and artist. 0 is perfect.
        public static double Step(Song a, Song b, double stretch)
        {
            double t = a.Bpm <= 0 || b.Bpm <= 0 ? 0.5 : Math.Abs(DjMixer.Match(b.Bpm, a.Bpm) - 1), v = a.Bpm <= 0 || b.Bpm <= 0 ? 0.6 : t <= stretch ? t / stretch * 0.35 : 0.9 + Math.Min(0.6, t);
            double w = Shell.Wheel(a.Key, b.Key); w = Math.Min(w, 0.12 + Math.Min(Shell.Wheel(a.Key, DjMixer.Shifted(b.Key, 1)), Shell.Wheel(a.Key, DjMixer.Shifted(b.Key, -1)))); return v + 0.8 * w + (!string.IsNullOrEmpty(a.Artist) && string.Equals(a.Artist, b.Artist, StringComparison.CurrentCultureIgnoreCase) ? 0.5 : 0);
        }
        // Picks songs and puts them in order: first the best next song each time, then many small swaps that improve the whole.
        public static List<Song> Make(List<Song> from, int count, SetKind kind, double stretch, int seed)
        {
            var all = from.Where(s => s.Energy > 0).ToList(); if (all.Count == 0) return all; count = Math.Min(count, all.Count); var rnd = new Random(seed); var sorted = all.OrderBy(s => s.Energy).ToList(); var rank = new Dictionary<Song, double>(); for (int i = 0; i < sorted.Count; i++) rank[sorted[i]] = sorted.Count == 1 ? 0.5 : (double)i / (sorted.Count - 1);
            Func<int, double> want = i => Math.Max(0, Math.Min(1, kind.Curve(count == 1 ? 0 : (double)i / (count - 1)))); Func<Song, int, double> place = (s, i) => 2.2 * Math.Abs(rank[s] - want(i)); var left = new List<Song>(all); var l = new List<Song>();
            for (int i = 0; i < count; i++) { Song best = null; double low = double.MaxValue; foreach (var s in left) { double v = place(s, i) + (i > 0 ? Step(l[i - 1], s, stretch) : 0) + rnd.NextDouble() * 0.12; if (v < low) { low = v; best = s; } } l.Add(best); left.Remove(best); }
            Func<int, double> local = i => (i < 0 || i >= l.Count ? 0 : place(l[i], i) + (i > 0 ? Step(l[i - 1], l[i], stretch) : 0)); int tries = Math.Min(20000, 200 * count);
            for (int k = 0; k < tries; k++)
            {
                int a = rnd.Next(l.Count), b = rnd.Next(l.Count + left.Count); if (a == b) continue; if (b >= l.Count) { int q = b - l.Count; double was = local(a) + local(a + 1); var s = l[a]; l[a] = left[q]; if (local(a) + local(a + 1) < was - 1e-9) left[q] = s; else l[a] = s; continue; }
                var at = new HashSet<int> { a, a + 1, b, b + 1 }; double old = at.Sum(local); var x = l[a]; l[a] = l[b]; l[b] = x; if (at.Sum(local) >= old - 1e-9) { l[b] = l[a]; l[a] = x; }
            }
            return l;
        }
        public static double Cost(List<Song> l, double stretch) { double v = 0; for (int i = 1; i < l.Count; i++) v += Step(l[i - 1], l[i], stretch); return v / Math.Max(1, l.Count - 1); }
    }

    public partial class Shell
    {
        static readonly int[] setMinutes = { 30, 60, 90, 120, 180, 0 }; List<Song> planned; double plannedEach; bool plannedOn, making; int makeRun; readonly List<KeyValuePair<double, Song>> played = new List<KeyValuePair<double, Song>>(); DateTime setBegan; public List<Song> Planned { get { return planned; } } public bool MakingSet { get { return making; } }
        void WireSet()
        {
            var k = F<ComboBox>("SetKind"); foreach (var x in SetKind.All) k.Items.Add(x.Name); k.SelectedItem = SetKind.Named(S.SetKind).Name; Action note = () => F<TextBlock>("SetNote").Text = SetKind.Named((string)k.SelectedItem).Note; note(); k.SelectionChanged += (s, e) => { S.SetKind = (string)k.SelectedItem; note(); SaveSoon(); };
            var t = F<ComboBox>("SetLength"); foreach (var x in setMinutes) t.Items.Add(x == 0 ? "Until I stop it" : x < 60 ? x + " minutes" : x == 60 ? "1 hour" : x / 60.0 + " hours"); t.SelectedIndex = Math.Max(0, Array.IndexOf(setMinutes, S.SetMinutes)); t.SelectionChanged += (s, e) => { S.SetMinutes = setMinutes[t.SelectedIndex]; SaveSoon(); };
            var tape = F<CheckBox>("SetTape"); tape.IsChecked = S.SetTape; tape.Click += (s, e) => { S.SetTape = tape.IsChecked == true; SaveSoon(); };
            Click("SetMake", () => { if (making) { makeRun++; making = false; SetText("Stopped"); } else MakeSet(true); }); Click("SetList", SaveTracks); foreach (var x in new Dictionary<string, string> { { "SetKind", "Kind of set" }, { "SetLength", "Length of the set" }, { "SetTape", "Record the set" }, { "SetSongs", "Songs of the set" } }) AutomationProperties.SetName(F<FrameworkElement>(x.Key), x.Value);
            var ls = F<ListBox>("SetSongs"); ls.MouseDoubleClick += (s, e) => { int i = ls.SelectedIndex; if (i < 0 || !plannedOn || queueAuto == null) return; JumpTo(i); };
            // the drum machine
            var b = F<ComboBox>("BeatStyle"); b.Items.Add("Auto"); foreach (var x in BeatStyle.All) b.Items.Add(x.Name); b.SelectedItem = S.BeatStyle; if (b.SelectedIndex < 0) b.SelectedIndex = 0; Dj.Box.Pick = (string)b.SelectedItem; b.SelectionChanged += (s, e) => { Dj.Box.Pick = S.BeatStyle = (string)b.SelectedItem; SaveSoon(); };
            var v = F<Slider>("BeatVolume"); v.Value = Dj.Box.Volume = S.BeatVolume; v.ValueChanged += (s, e) => { Dj.Box.Volume = S.BeatVolume = v.Value; SaveSoon(); }; var f = F<Slider>("PadVolume"); f.Value = Dj.Box.Sfx = S.PadVolume; f.ValueChanged += (s, e) => { Dj.Box.Sfx = S.PadVolume = f.Value; SaveSoon(); };
            Click("BeatGo", () => Beat(!Dj.Box.On)); var p = F<Panel>("Pads"); foreach (var x in BeatBox.Pads) { var n = x; var c = new Button { Content = n, Padding = new Thickness(6, 12, 6, 12), Margin = new Thickness(0, 0, 6, 6) }; AutomationProperties.SetName(c, n); c.PreviewMouseLeftButtonDown += (s, e) => { Pad(n); c.Tag = "hit"; }; c.Click += (s, e) => { if (c.Tag == null) Pad(n); c.Tag = null; }; p.Children.Add(c); }
            foreach (var x in new Dictionary<string, string> { { "BeatStyle", "Drum style" }, { "BeatVolume", "Drum volume" }, { "PadVolume", "Pad volume" } }) AutomationProperties.SetName(F<FrameworkElement>(x.Key), x.Value); Task.Run(() => BeatBox.Warm());
        }
        public void Beat(bool on) { Need(); if (M && !Paused) Engine.Set("pause", true); lock (Dj.Gate) { if (on && !Dj.A.Playing && !Dj.B.Playing) Dj.Box.Free = 0; Dj.Box.On = on; } djTick.Start(); }
        public void Pad(string n) { Need(); BeatBox.Sound(n == "Drum roll" ? "snare" : n); lock (Dj.Gate) Dj.Box.Shot(n); djTick.Start(); }
        void SetText(string s) { F<TextBlock>("SetText").Text = s; }

        List<Song> SetSource() { var l = F<ListBox>("DjSongs"); var sel = l.SelectedItems.Cast<Song>().ToList(); return (sel.Count > 3 ? sel : l.Items.Cast<Song>().ToList()).Where(s => s.Dur == 0 || s.Dur > 45 && s.Dur < 1500).ToList(); }
        // Listens to enough songs, plans the set, and plays it.
        public async void MakeSet(bool play)
        {
            if (making) return; making = true; int run = ++makeRun; Func<bool> on = () => run == makeRun && !closing; var kind = SetKind.Named(S.SetKind); double minutes = S.SetMinutes == 0 ? 180 : S.SetMinutes; int need = Math.Max(2, (int)Math.Ceiling(minutes * 60 / kind.Each)), look = Math.Min(90, Math.Max(12, need * 2));
            try
            {
                await Task.Yield(); var all = SetSource(); foreach (var s in all) Know(s); if (all.Count < 2) { SetText("A set needs at least two songs in the list below"); return; }
                var pool = all.Where(s => s.Energy > 0).OrderBy(_ => rnd.Next()).Take(look).ToList(); var fresh = all.Where(s => s.Energy <= 0 && !unread.Contains(s.Path)).OrderBy(_ => rnd.Next()).Take(Math.Max(0, look - pool.Count)).ToList(); int done = 0, total = fresh.Count; if (total > 0) SetText("Listening to " + total + " songs…");
                var line = new Queue<Song>(fresh); Func<Task> read = async () => { while (line.Count > 0 && on()) { var s = line.Dequeue(); if (File.Exists(s.Path)) { var r = await Task.Factory.StartNew(() => { Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; try { return DjSong.Load(s.Path, DjTemp, () => !on()); } catch { return null; } }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); if (r == null) { if (on()) unread.Add(s.Path); } else { if (!closing) Learn(s.Path, r); if (s.Energy <= 0) { s.Bpm = r.Bpm; s.Energy = r.Energy; s.Key = r.Key; } if (s.Dur == 0) s.Dur = r.Length; r.Dispose(); pool.Add(s); } } done++; if (on()) SetText("Listening to the songs: " + done + " of " + total); } };
                await Task.WhenAll(read(), read()); if (!on()) return; if (pool.Count < 2) { SetText("Too few of these songs could be read"); return; }
                double stretch = Dj.MaxStretch; int seed = rnd.Next(); var plan = await Task.Run(() => SetPlan.Make(pool, need, kind, stretch, seed)); if (!on()) return; planned = plan; plannedEach = S.SetMinutes == 0 ? kind.Each : Math.Max(60, Math.Min(420, minutes * 60 / plan.Count)); ShowPlan(-1); double sum = plan.Sum(s => s.Dur > 0 ? Math.Min(s.Dur, plannedEach) : plannedEach);
                SetText(plan.Count + " songs, about " + Media.Time(sum) + (sum < minutes * 60 * 0.8 && S.SetMinutes > 0 ? ". Add more songs for a longer set" : "")); if (play) StartSet();
            }
            catch (Exception ex) { Store.Log("Set: " + ex); SetText("The set could not be made: " + ex.Message); }
            finally { if (run == makeRun) making = false; }
        }
        public void StartSet() { if (planned == null || planned.Count < 2) return; if (Dj.Auto) StopAuto(); var l = planned.ToList(); if (S.SetTape && Dj.Recording == null) Tape(); StartAuto(l, true); }
        // The planned list with starting times; the song now playing is marked.
        int plannedAt = -2;
        void ShowPlan(int now)
        {
            if (planned == null) return; plannedAt = now; var l = F<ListBox>("SetSongs"); l.Items.Clear(); double t = 0; for (int i = 0; i < planned.Count; i++) { var s = planned[i]; var p = new Grid { Margin = new Thickness(4, 3, 4, 3) }; foreach (var w in new[] { 22.0, 58, -1, 54, 44, 74 }) p.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); Action<int, string, string> put = (c, x, ink) => { var b = Words(x, ink, 12.5); b.TextTrimming = TextTrimming.CharacterEllipsis; Grid.SetColumn(b, c); p.Children.Add(b); if (c == 0) b.SetResourceReference(TextBlock.FontFamilyProperty, "Icons"); }; put(0, i == now ? "\uE768" : "", "AccentText"); put(1, Media.Time(t), "Muted"); put(2, s.Title + (string.IsNullOrEmpty(s.Artist) ? "" : "  ·  " + s.Artist), "Text"); put(3, s.Bpm > 0 ? s.Bpm.ToString("0") + " BPM" : "", "Muted"); put(4, (s.Key ?? "").Split(' ')[0], "Muted"); put(5, "Energy " + s.Energy.ToString("0"), "Muted"); var it = new ListBoxItem { Content = p }; AutomationProperties.SetName(it, s.Title); l.Items.Add(it); t += s.Dur > 0 ? Math.Min(s.Dur, plannedEach) : plannedEach; }
            l.Visibility = Vis(planned.Count > 0); F<Button>("SetList").Visibility = Vis(planned.Count > 0); if (now >= 0 && now < l.Items.Count) l.ScrollIntoView(l.Items[Math.Min(l.Items.Count - 1, now + 2)]);
        }
        void MarkPlan() { if (!plannedOn || planned == null || Dj.Main == null || Dj.Main.Song == null) return; int i = planned.FindIndex(s => Eq(s.Path, Dj.Main.Song.Path)); if (i != plannedAt) ShowPlan(i); }
        // Another song of the set comes next.
        void JumpTo(int i) { if (loadingNext || Dj.Mixing || !Dj.Auto) { Say("Wait until the next song is ready"); return; } var s = planned[i]; if (Dj.Main.Song != null && Eq(s.Path, Dj.Main.Song.Path)) return; int at = queueAuto.FindIndex(x => Eq(x.Path, s.Path)); if (at < 0) return; queueAt = at; Prepare(); Say("Next: " + s.Title); }
        void NotePlayed() { var m = Dj.Main == null ? null : Dj.Main.Song; if (m == null) return; var s = Music.Find(m.Path) ?? new Song { Path = m.Path, Title = m.Title, Artist = m.Artist }; if (played.Count > 0 && Eq(played[played.Count - 1].Value.Path, s.Path)) return; if (played.Count == 0) setBegan = DateTime.UtcNow; played.Add(new KeyValuePair<double, Song>(Dj.Recording != null ? Dj.Recorded : (DateTime.UtcNow - setBegan).TotalSeconds, s)); }
        public string TrackText() { var b = new StringBuilder(); int i = 1; if (played.Count > 0) foreach (var p in played) b.AppendLine(i++ + ". " + Media.Time(p.Key) + "  " + p.Value.Title + (string.IsNullOrEmpty(p.Value.Artist) ? "" : " - " + p.Value.Artist)); else if (planned != null) { double t = 0; foreach (var s in planned) { b.AppendLine(i++ + ". " + Media.Time(t) + "  " + s.Title + (string.IsNullOrEmpty(s.Artist) ? "" : " - " + s.Artist)); t += s.Dur > 0 ? Math.Min(s.Dur, plannedEach) : plannedEach; } } return b.ToString(); }
        void SaveTracks() { try { var f = Path.Combine(MixDir(), "Track list " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".txt"); File.WriteAllText(f, TrackText(), new UTF8Encoding(true)); Say("Saved: " + f); } catch (Exception ex) { Say("The track list could not be saved: " + ex.Message); } }
        public string MixFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "DJ mixes");   // tests use a folder of their own
        string MixDir() { Directory.CreateDirectory(MixFolder); return MixFolder; }
        // Starts or ends a recording. The track list and a cue sheet with every song's start are put beside it.
        public void Tape()
        {
            if (Dj.Recording != null) { var f = Dj.Recording; Dj.StopTape(); try { if (played.Count > 0) { File.WriteAllText(Path.ChangeExtension(f, ".txt"), TrackText(), new UTF8Encoding(true)); File.WriteAllText(Path.ChangeExtension(f, ".cue"), Cue(Path.GetFileName(f), played), new UTF8Encoding(true)); } } catch (Exception ex) { Store.Log("Track list: " + ex.Message); } Say("Mix saved: " + f); return; }
            try { played.Clear(); Need(); Dj.StartTape(Path.Combine(MixDir(), "Mix " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".wav")); if (Dj.Auto && !Dj.Mixing) NotePlayed(); } catch (Exception ex) { Say("Recording could not start: " + ex.Message); }
        }
        public static string Cue(string file, List<KeyValuePair<double, Song>> l) { Func<string, string> q = s => "\"" + (s ?? "").Replace('"', '\'') + "\""; var b = new StringBuilder("TITLE \"DJ mix\"\r\nFILE " + q(file) + " WAVE\r\n"); for (int i = 0; i < Math.Min(99, l.Count); i++) { long f = i == 0 ? 0 : (long)(l[i].Key * 75); b.Append("  TRACK " + (i + 1).ToString("00") + " AUDIO\r\n    TITLE " + q(l[i].Value.Title) + "\r\n    PERFORMER " + q(l[i].Value.Artist) + "\r\n    INDEX 01 " + (f / 4500).ToString("00") + ":" + (f / 75 % 60).ToString("00") + ":" + (f % 75).ToString("00") + "\r\n"); } return b.ToString(); }
    }
}
