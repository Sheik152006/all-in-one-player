// Seek bar previews and scenes: a second, windowless engine reads small pictures from the video that is playing.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AioPlayer
{
    public class Scene
    {
        public double Start; public int Index = -1; public string Name = ""; public byte[] Jpg; ImageSource pic;
        public ImageSource Thumb { get { if (pic == null && Jpg != null) pic = Previews.Decode(Jpg); return pic; } }
        public string Label { get { return Name == "" ? Media.Time(Start) : Media.Time(Start) + "  " + Name; } }
    }

    public class Previews
    {
        class Shot { public double At; public byte[] Jpg, Look; }
        const int High = 180, Version = 1;
        readonly object gate = new object(); readonly string dir; readonly Action<Action> ui; readonly Action<string> log;
        string path; double dur, step, from; int gen; Shot[] shots; bool scanning, looked, complete, closed, broken; Dictionary<int, double> starts = new Dictionary<int, double>(); List<KeyValuePair<double, string>> chapters = new List<KeyValuePair<double, string>>();
        double want = -1, fine = -1, rate = 0.05; DateTime fineAt; int first = -1; Thread worker;
        public event Action Changed; public event Action<double, BitmapSource> Got;   // both raised on the window's thread
        public int Grabs;

        public Previews(string dir, Action<Action> ui, Action<string> log) { this.dir = dir; this.ui = ui; this.log = log; }

        // ---------- asked by the window ----------
        public void Open(string file, double length)
        {
            lock (gate)
            {
                if (file == path && (file == null || Math.Abs(length - dur) < 0.5)) return;
                gen++; path = length > 0.5 ? file : null; dur = length; shots = null; starts = new Dictionary<int, double>(); chapters = new List<KeyValuePair<double, string>>(); scanning = looked = complete = broken = false; want = fine = first = -1;
                if (path != null) { step = Brief ? Math.Max(1, dur / 45) : Math.Max(3, dur / 360); shots = new Shot[Math.Max(1, (int)Math.Ceiling(dur / step - 0.01))]; }
                Monitor.PulseAll(gate);
            }
        }
        public void SetChapters(List<KeyValuePair<double, string>> c) { lock (gate) chapters = c; }
        public bool Ready { get { lock (gate) return path != null && !broken; } }
        public bool Complete { get { lock (gate) return complete; } }
        public double Progress { get { lock (gate) return shots == null ? 0 : (double)shots.Count(x => x != null) / shots.Length; } }
        public bool Working { get { lock (gate) return worker != null; } }

        void Wake() { if (closed || path == null || broken) return; if (worker == null) { worker = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "previews" }; worker.Start(); } else Monitor.PulseAll(gate); }
        public void Scan(double at) { lock (gate) { if (path == null || complete) return; if (!scanning) from = at; scanning = true; Wake(); } }
        // The nearest picture already known is returned at once; a closer one follows through Got.
        public BitmapSource Want(double t)
        {
            Shot near = null;
            lock (gate)
            {
                if (path == null) return null; want = Math.Max(0, Math.Min(dur - 0.1, t)); fine = -1; int i = (int)(t / step + 0.5); double best = Math.Max(step * 1.5, 2);
                for (int k = Math.Max(0, i - 2); k <= i + 2 && k < shots.Length; k++) if (shots[k] != null && shots[k].Jpg != null && Math.Abs(shots[k].At - t) < best) { near = shots[k]; best = Math.Abs(near.At - t); }
                Wake();
            }
            return near == null ? null : Decode(near.Jpg);
        }
        public void Leave() { lock (gate) want = fine = -1; }
        public void Close() { lock (gate) { closed = true; gen++; path = null; Monitor.PulseAll(gate); } }

        // ---------- scenes ----------
        static double Apart(byte[] a, byte[] b)
        {
            double h = 0, m = 0; for (int i = 0; i < 64; i++) h += Math.Abs(a[i] - b[i]); for (int i = 64; i < 112; i++) m += Math.Abs(a[i] - b[i]);
            return 0.5 * Math.Min(1, h / 400) + 0.5 * Math.Min(1, m / 48 / 60);
        }
        static byte[] Mix(Shot a, Shot b) { if (b == null || b.Look == null) return a.Look; var r = new byte[112]; for (int i = 0; i < 112; i++) r[i] = (byte)((a.Look[i] + b.Look[i] + 1) / 2); return r; }
        bool Brief { get { return dur < 180; } }   // short enough to look at exact places instead of the nearest stored whole pictures
        double MinGap { get { return Math.Max(1.5, Math.Min(45, dur / 150)); } }
        double MaxGap { get { return Math.Max(5, Math.Min(240, dur / 8)); } }
        double StartOf(int i) { double s; return starts.TryGetValue(i, out s) ? s : shots[i].At; }

        public List<Scene> Scenes()
        {
            lock (gate)
            {
                var r = new List<Scene>(); if (shots == null) return r; int n = shots.Length; var score = new double[n];
                for (int i = 1; i < n; i++) { var a = shots[i - 1]; var b = shots[i]; if (a == null || b == null || a.Look == null || b.Look == null) continue; double d = Apart(a.Look, b.Look); score[i] = d < 0.15 ? d / 2 : 0.5 * d + 0.5 * Apart(Mix(a, i > 1 ? shots[i - 2] : null), Mix(b, i + 1 < n ? shots[i + 1] : null)); }
                var all = new List<Scene> { new Scene { Start = 0 } }; foreach (var c in chapters) { if (c.Key < 0.5) all[0].Name = c.Value; else if (c.Key < dur) all.Add(new Scene { Start = c.Key, Name = c.Value }); }
                Func<double, double> room = t => all.Min(x => Math.Abs(x.Start - t));
                foreach (int i in Enumerable.Range(1, n - 1).Where(i => score[i] > 0.2).OrderByDescending(i => score[i])) { double t = StartOf(i); if (room(t) >= MinGap && t < dur - 0.5) all.Add(new Scene { Start = t, Index = i }); }
                // A long stretch without a change still gets places to jump to.
                bool more = true; while (more)
                {
                    more = false; all.Sort((x, y) => x.Start.CompareTo(y.Start));
                    for (int k = 0; k < all.Count; k++)
                    {
                        double a = all[k].Start, b = k + 1 < all.Count ? all[k + 1].Start : dur; if (b - a <= MaxGap * 1.5) continue; int parts = (int)Math.Ceiling((b - a) / MaxGap); double mid = a + (b - a) / parts;
                        int lo = Math.Max(1, (int)Math.Ceiling((mid - MaxGap / 4) / step)), hi = Math.Min(n - 1, (int)((mid + MaxGap / 4) / step)), pick = -1; bool known = lo <= hi; for (int i = lo; i <= hi; i++) { if (shots[i] == null) { known = false; break; } if (shots[i].Look != null && shots[i].At > a + MinGap && shots[i].At < b - MinGap && (pick < 0 || score[i] > score[pick] + 0.02)) pick = i; }
                        if (known && pick > 0) { all.Insert(k + 1, new Scene { Start = shots[pick].At, Index = -2 }); more = true; break; }
                    }
                }
                foreach (var s in all) { int i = s.Index > 0 ? s.Index : Math.Min(n - 1, (int)Math.Ceiling(s.Start / step - 0.01)); while (i < n - 1 && (shots[i] == null || shots[i].Jpg == null || s.Start == 0 && Dark(shots[i])) && (i + 1) * step < s.Start + MinGap + 3) i++; if (shots[i] != null) s.Jpg = shots[i].Jpg; r.Add(s); }
                return r;
            }
        }
        static bool Dark(Shot s) { return s.Look != null && s.Look.Skip(64).All(b => b < 24); }

        // False while the answer is not known yet; at is -1 when there is no such scene.
        public bool Find(double pos, int dirn, out double at)
        {
            at = -1; var l = Scenes(); if (l.Count == 0) return true; Scene s = dirn > 0 ? l.FirstOrDefault(x => x.Start > pos + 0.3) : l.LastOrDefault(x => x.Start < pos - (pos > 6 ? 2 : 0.5));
            lock (gate)
            {
                if (shots == null || broken) return true; int n = shots.Length; double a = dirn > 0 ? pos : s == null ? 0 : s.Start, b = dirn > 0 ? (s == null ? dur : s.Start + MinGap) : pos;
                int i0 = Math.Max(0, (int)(a / step) - 2), i1 = Math.Min(n - 1, (int)(b / step) + 2);
                for (int i = i0; i <= i1; i++) if (shots[i] == null) { from = dirn > 0 ? pos - 2 * step : Math.Max(0, pos - 60 * step); if (dirn < 0 && i1 - i0 > 0) from = Math.Max(0, Math.Min(from, (i1 - Math.Min(i1, 60)) * step)); scanning = true; Wake(); return false; }
                if (s == null) return true; if (s.Index > 0 && !starts.ContainsKey(s.Index)) { first = s.Index; Wake(); return false; }
                at = s.Start; return true;
            }
        }

        // ---------- the worker ----------
        void Work()
        {
            Mpv m = null; int g = -1; string file = null; double length = 0; bool exact = false; DateTime told = DateTime.MinValue, idle = DateTime.UtcNow;
            try
            {
                while (true)
                {
                    int kind = 0, index = -1; double t = -1; bool fresh = false, look = false;
                    lock (gate)
                    {
                        if (g != gen) { g = gen; file = path; length = dur; fresh = true; idle = DateTime.UtcNow; }
                        if (closed || path == null || broken) { worker = null; return; }   // a video that could not be read is not tried over and over
                        if (!fresh)
                        {
                            if (!looked) { looked = look = true; }
                            else if (want >= 0) { kind = 1; t = want; want = -1; }
                            else if (first > 0) { kind = 4; index = first; first = -1; }
                            else if (fine >= 0 && DateTime.UtcNow >= fineAt) { kind = 2; t = fine; fine = -1; }
                            else if (scanning && !complete)
                            {
                                int n = shots.Length, s = Math.Max(0, Math.Min(n - 1, (int)(from / step))); for (int i = 0; i < n; i++) { int k = (s + i) % n; if (shots[k] == null) { index = k; break; } }
                                if (index >= 0) { kind = 3; t = Math.Min(index * step, dur - 0.1); }
                            }
                        }
                    }
                    if (fresh) { if (m != null) { m.Dispose(); m = null; } continue; }
                    if (look) { if (Load(file, g)) Tell(g); continue; }
                    if (kind == 0)
                    {
                        bool scan; lock (gate) scan = scanning && !complete;
                        if (scan) { var c = Scenes().FirstOrDefault(x => { lock (gate) return g == gen && x.Index > 0 && !starts.ContainsKey(x.Index); }); if (c != null) { kind = 4; index = c.Index; } else { lock (gate) if (g == gen) complete = true; Save(file, g); Tell(g); continue; } }
                        else
                        {
                            lock (gate) { if (g != gen || want >= 0 || first > 0) continue; if (fine >= 0) Monitor.Wait(gate, 60); else { if ((DateTime.UtcNow - idle).TotalSeconds > 5) { worker = null; return; } Monitor.Wait(gate, 1000); } }
                            continue;
                        }
                    }
                    idle = DateTime.UtcNow;
                    if (m == null) { m = Begin(file, out exact, length); if (m == null) { lock (gate) if (g == gen) { broken = true; complete = false; } Tell(g); log("Previews: the video could not be read a second time"); continue; } }
                    double at; BitmapSource b;
                    if (kind == 1)
                    {
                        b = Grab(m, t, false, out at); if (b != null) { Send(g, t, b); lock (gate) if (g == gen && want < 0 && (exact || rate < 0.12) && (t - at) * rate < 0.6 && t - at > 0.4) { fine = t; fineAt = DateTime.UtcNow.AddMilliseconds(180); } }
                    }
                    else if (kind == 2)
                    {
                        lock (gate) if (want >= 0 || g != gen) continue; var w = System.Diagnostics.Stopwatch.StartNew(); double k; Grab(m, t, false, out k); w.Restart(); b = Grab(m, t, true, out at); if (b != null) { Send(g, t, b); if (t - k > 0.5) rate = rate * 0.5 + 0.5 * w.Elapsed.TotalSeconds / (t - k); }
                    }
                    else if (kind == 3)
                    {
                        b = Grab(m, t, false, out at); if (b != null && exact && length < 180 && t - at > 1) b = Grab(m, t, true, out at); var s = new Shot { At = b == null ? t : at }; if (b != null) { s.Look = Feel(b); s.Jpg = Pack(b); } lock (gate) if (g == gen) shots[index] = s;
                        if ((DateTime.UtcNow - told).TotalMilliseconds > 350) { told = DateTime.UtcNow; Tell(g); } Thread.Sleep(Rest());
                    }
                    else { Sharpen(m, g, index, exact); Tell(g); }
                }
            }
            catch (Exception e) { log("Previews: " + e.Message); lock (gate) { if (g == gen || g == -1) broken = true; worker = null; } }
            finally { try { if (m != null) { m.Dispose(); Memory.Trim(); } } catch { } }
        }
        // Looking through a whole video can wait: on battery, or with little free memory, it takes longer pauses.
        static DateTime asked; static int pause = 4;
        static int Rest()
        {
            if ((DateTime.UtcNow - asked).TotalSeconds > 10) { asked = DateTime.UtcNow; try { pause = System.Windows.SystemParameters.PowerLineStatus == System.Windows.PowerLineStatus.Offline ? 250 : Memory.Free < 700L << 20 ? 150 : 4; } catch { pause = 4; } } return pause;
        }
        void Tell(int g) { ui(() => { lock (gate) if (g != gen || closed) return; var c = Changed; if (c != null) c(); }); }
        void Send(int g, double t, BitmapSource b) { ui(() => { lock (gate) if (g != gen || closed) return; var c = Got; if (c != null) c(t, b); }); }

        Mpv Begin(string file, out bool exact, double length)
        {
            exact = false; bool large = Settings.Large;   // above Full HD only whole pictures are looked at, one at a time, so no others are decoded beside it
            var m = new Mpv(new Dictionary<string, string> {
                {"config","no"},{"terminal","no"},{"load-scripts","no"},{"ytdl","no"},{"vo","null"},{"ao","null"},{"aid","no"},{"sid","no"},{"sub-auto","no"},{"audio-file-auto","no"},{"cover-art-auto","no"},{"hwdec","no"},{"vd-lavc-threads",large ? "4" : "3"},{"vd-lavc-o",large ? "thread_type=slice" : ""},
                {"vd-lavc-skiploopfilter","all"},{"vd-lavc-fast","yes"},{"hr-seek","no"},{"pause","yes"},{"idle","yes"},{"keep-open","always"},{"cache","no"},{"demuxer-readahead-secs","0"},{"demuxer-max-bytes","8MiB"},{"demuxer-max-back-bytes","0"},{"autocreate-playlist","no"},
                {"vf","lavfi=[scale=w=-2:h=" + High + ":flags=bilinear]"}});
            int reason; if (m.CmdWait("loadfile", file) >= 0) { var until = DateTime.UtcNow.AddSeconds(12); while (DateTime.UtcNow < until) { int id = m.Wait(0.5, out reason); if (id == Mpv.EndFile) break; if (id == Mpv.PlaybackRestart) { double h; double.TryParse(m.Get("video-params/h"), NumberStyles.Any, CultureInfo.InvariantCulture, out h); exact = !large && h > 0 && h <= 1100; return m; } } }
            m.Dispose(); return null;
        }
        BitmapSource Grab(Mpv m, double t, bool exact, out double at)
        {
            at = t; int reason; while (m.Wait(0, out reason) != 0) { }
            Interlocked.Increment(ref Grabs); if (m.CmdWait("seek", Mpv.N(Math.Max(0, t)), exact ? "absolute+exact" : "absolute+keyframes") < 0) return null;
            var until = DateTime.UtcNow.AddSeconds(4); bool got = false; while (DateTime.UtcNow < until) { int id = m.Wait(0.2, out reason); if (id == Mpv.PlaybackRestart) { got = true; break; } if (id == Mpv.EndFile) return null; } if (!got) return null;
            double p; if (double.TryParse(m.Get("time-pos"), NumberStyles.Any, CultureInfo.InvariantCulture, out p)) at = p;
            var b = m.Frame(); if (b == null) return null; double asp; if (double.TryParse(m.Get("video-out-params/aspect"), NumberStyles.Any, CultureInfo.InvariantCulture, out asp) && asp > 0.1 && asp < 10)
            {
                double now = (double)b.PixelWidth / b.PixelHeight; var tf = new TransformGroup(); string rot = m.Get("video-out-params/rotate"); bool side = rot == "90" || rot == "270"; if (side && now > 1 == asp > 1 && Math.Abs(now - asp) < 0.05) { tf.Children.Add(new RotateTransform(int.Parse(rot))); now = 1 / now; asp = 1 / asp; }
                if (Math.Abs(now / asp - 1) > 0.02) tf.Children.Add(new ScaleTransform(asp / now, 1)); if (tf.Children.Count > 0) { var x = new TransformedBitmap(b, tf); x.Freeze(); b = x; }
            }
            return b;
        }
        // Finds where the new scene begins: halves the distance between two pictures, one from each side.
        void Sharpen(Mpv m, int g, int i, bool exact)
        {
            Shot a, b; lock (gate) { if (g != gen || shots[i] == null || shots[i - 1] == null) return; a = shots[i - 1]; b = shots[i]; } double lo = a.At, hi = b.At; bool e = exact && Brief;
            // Most videos store a whole picture right where a scene begins; one look at it and one just before it is then enough.
            if (e && a.Look != null && b.Look != null) { double at; var p = Grab(m, hi, false, out at); if (p != null && at > lo + 0.01 && at <= hi) { var f = Feel(p); if (Apart(f, b.Look) < Apart(f, a.Look)) { hi = at; double q; var before = Grab(m, hi - 0.06, true, out q); if (before != null && q < hi) { f = Feel(before); if (Apart(f, a.Look) <= Apart(f, b.Look)) lo = hi; else hi = q; } } else lo = at; } }
            if (a.Look != null && b.Look != null) for (int k = 0; k < 8 && hi - lo > (e ? 0.045 : 0.4); k++) {
                double at, mid = (lo + hi) / 2; lock (gate) if (g != gen) return;
                if (!e) { var prev = Grab(m, hi - 0.1, false, out at); if (prev == null || at <= lo + 0.01) break; var z = Feel(prev); if (Apart(z, a.Look) <= Apart(z, b.Look)) break; if (at < hi) hi = at; mid = (lo + hi) / 2; }
                var p = Grab(m, mid, e, out at); if (p == null) break; if (at <= lo + 0.01) { lo = mid; continue; } if (at >= hi) { if (!e) break; lo = mid; continue; } var f = Feel(p); if (Apart(f, b.Look) < Apart(f, a.Look)) hi = at; else lo = Math.Max(at, e ? 0 : mid); }
            lock (gate) if (g == gen) starts[i] = hi;
        }

        // ---------- small pictures ----------
        // What a picture looks like, in 112 bytes: how much of each of 64 colours, and the average colour of 16 areas.
        static byte[] Feel(BitmapSource b)
        {
            var c = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0); int w = c.PixelWidth, h = c.PixelHeight; var p = new byte[w * h * 4]; c.CopyPixels(p, w * 4, 0); var hist = new double[64]; var sum = new double[48]; var num = new int[16]; int all = 0;
            for (int y = 1; y < h; y += 3) for (int x = 1; x < w; x += 3) { int o = (y * w + x) * 4, cell = y * 4 / h * 4 + x * 4 / w; hist[(p[o + 2] >> 6) * 16 + (p[o + 1] >> 6) * 4 + (p[o] >> 6)]++; all++; num[cell]++; for (int k = 0; k < 3; k++) sum[cell * 3 + k] += p[o + k]; }
            var r = new byte[112]; for (int i = 0; i < 64; i++) r[i] = (byte)Math.Round(255 * hist[i] / Math.Max(1, all)); for (int i = 0; i < 48; i++) r[64 + i] = (byte)(sum[i] / Math.Max(1, num[i / 3])); return r;
        }
        static byte[] Pack(BitmapSource b) { var e = new JpegBitmapEncoder { QualityLevel = 78 }; e.Frames.Add(BitmapFrame.Create(b)); using (var s = new MemoryStream()) { e.Save(s); return s.ToArray(); } }
        public static BitmapSource Decode(byte[] j) { try { var c = new BitmapImage(); using (var s = new MemoryStream(j)) { c.BeginInit(); c.CacheOption = BitmapCacheOption.OnLoad; c.StreamSource = s; c.EndInit(); } c.Freeze(); return c; } catch { return null; } }

        // ---------- kept between runs, with the thumbnails ----------
        string FileFor(string p) { var f = new FileInfo(p); using (var h = SHA1.Create()) return Path.Combine(dir, BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(p.ToLowerInvariant() + "|" + f.Length + "|" + f.LastWriteTime.Ticks))).Replace("-", "") + ".scenes"); }
        void Save(string p, int g)
        {
            try
            {
                Shot[] l; Dictionary<int, double> st; double d; lock (gate) { if (g != gen || !complete) return; l = shots.ToArray(); st = new Dictionary<int, double>(starts); d = dur; } var f = FileFor(p); var tmp = f + ".part";
                using (var w = new BinaryWriter(File.Create(tmp))) { w.Write(Version); w.Write(d); w.Write(l.Length); foreach (var s in l) { w.Write(s.At); w.Write(s.Jpg == null ? 0 : s.Jpg.Length); if (s.Jpg != null) { w.Write(s.Jpg); w.Write(s.Look); } } w.Write(st.Count); foreach (var x in st) { w.Write(x.Key); w.Write(x.Value); } }
                File.Delete(f); File.Move(tmp, f);
            }
            catch (Exception e) { log("Scenes not saved: " + e.Message); }
        }
        bool Load(string p, int g)
        {
            try
            {
                var f = FileFor(p); if (!File.Exists(f)) return false; var st = new Dictionary<int, double>(); Shot[] l; int n; lock (gate) { if (g != gen) return false; n = shots.Length; }
                using (var r = new BinaryReader(File.OpenRead(f)))
                {
                    if (r.ReadInt32() != Version) return false; double d = r.ReadDouble(); if (Math.Abs(d - dur) > 0.5 || r.ReadInt32() != n) return false; l = new Shot[n];
                    for (int i = 0; i < n; i++) { var s = l[i] = new Shot { At = r.ReadDouble() }; int k = r.ReadInt32(); if (k < 0 || k > 1 << 20) return false; if (k > 0) { s.Jpg = r.ReadBytes(k); s.Look = r.ReadBytes(112); if (s.Look.Length != 112) return false; } } int c = r.ReadInt32(); for (int i = 0; i < c; i++) { int k = r.ReadInt32(); st[k] = r.ReadDouble(); }
                }
                lock (gate) { if (g != gen) return false; shots = l; starts = st; complete = true; } try { File.SetLastWriteTimeUtc(f, DateTime.UtcNow); } catch { } return true;
            }
            catch { return false; }
        }
    }

    public partial class Shell
    {
        public Previews Look; Popup peek; Image peekPic; TextBlock peekTime; Border peekBox; double peekAt = -1; int jumpWay, wheelLeft; double jumpFrom = -1, jumpedTo = -1; DateTime jumped, jumpAsked; public readonly ObservableCollection<Scene> SceneList = new ObservableCollection<Scene>(); public bool ScenesShown;
        public bool PeekShown { get { return peek != null && peek.IsOpen; } } public ImageSource PeekPicture { get { return peekPic.Source; } } public string PeekText { get { return peekTime.Text; } } public FrameworkElement PeekBox { get { return peekBox; } } public double PeekLeft { get { return peek.HorizontalOffset; } }
        bool CanPeek { get { return Kind == Kind.Video && Dur > 0.5 && Look.Ready; } }

        void WirePreviews()
        {
            Look = new Previews(Path.Combine(Store.Dir, "thumbs"), a => Win.Dispatcher.BeginInvoke(a), s => Store.Log(s));
            peekPic = new Image { Stretch = Stretch.Fill, Height = 124, Width = 220 }; RenderOptions.SetBitmapScalingMode(peekPic, BitmapScalingMode.HighQuality); peekTime = Words("", "Text", 13); peekTime.TextAlignment = TextAlignment.Center; peekTime.Margin = new Thickness(6, 3, 6, 4); peekTime.TextTrimming = TextTrimming.CharacterEllipsis;
            var st = new StackPanel(); st.Children.Add(peekPic); st.Children.Add(peekTime); peekBox = new Border { Child = st, Padding = new Thickness(3), CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1), IsHitTestVisible = false }; peekBox.SetResourceReference(Border.BackgroundProperty, "Panel"); peekBox.SetResourceReference(Border.BorderBrushProperty, "Line");
            var seek = F<Slider>("Seek"); peek = new Popup { Child = peekBox, PlacementTarget = seek, Placement = PlacementMode.Relative, AllowsTransparency = true, IsHitTestVisible = false, Focusable = false };
            seek.MouseMove += (s, e) => Peek(ValueAt(seek, e)); seek.MouseLeave += (s, e) => { if (!seek.IsMouseCaptured) HidePeek(); }; seek.LostMouseCapture += (s, e) => { if (!seek.IsMouseOver) HidePeek(); };
            seek.MouseWheel += (s, e) => { e.Handled = true; if (Kind != Kind.Video) return; wheelLeft += e.Delta; if (Math.Abs(wheelLeft) < 120) return; int d = wheelLeft > 0 ? -1 : 1; wheelLeft = 0; JumpScene(d); };
            Look.Got += (t, b) => { if (PeekShown && Math.Abs(t - peekAt) < Math.Max(0.5, Dur / 400)) ShowPeek(b); }; Look.Changed += () => { FillScenes(); TryJump(); };
            var l = F<ListBox>("Scenes"); l.ItemsSource = SceneList; l.PreviewMouseLeftButtonDown += (s, e) => { var o = e.OriginalSource as DependencyObject; while (o != null && !(o is ListBoxItem)) { if (o is ScrollBar) return; o = VisualTreeHelper.GetParent(o); } var it = o as ListBoxItem; if (it == null) return; e.Handled = true; GoScene((Scene)it.DataContext); };
            l.PreviewMouseWheel += (s, e) => { e.Handled = true; var v = ScrollOf(l); if (v != null) v.ScrollToHorizontalOffset(v.HorizontalOffset - e.Delta); };
        }
        static ScrollViewer ScrollOf(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); var v = c as ScrollViewer ?? ScrollOf(c); if (v != null) return v; } return null; }

        // ---------- the picture above the seek bar ----------
        public void Peek(double t)
        {
            var seek = F<Slider>("Seek"); if (!CanPeek || !S.SeekPreview) { HidePeek(); seek.ToolTip = Media.Time(t); return; } seek.ToolTip = null; bool open = peek.IsOpen;
            if (!open || Math.Abs(t - peekAt) > 1e-6) { peekAt = t; var name = SceneList.Count > 0 ? SceneList.Where(x => x.Start <= t).Select(x => x.Name).LastOrDefault() ?? "" : ""; peekTime.Text = Media.Time(t) + (name == "" ? "" : "  " + name); if (!open) peekPic.Source = null; var b = Look.Want(t); if (b != null) ShowPeek(b); Place(seek); if (!open) { peek.IsOpen = true; Look.Scan(t); } }
        }
        void ShowPeek(BitmapSource b) { double a = (double)b.PixelWidth / b.PixelHeight; double h = Math.Min(132, 250 / a); peekPic.Height = h; peekPic.Width = Math.Max(60, h * a); peekPic.Source = b; if (peek.IsOpen) Place(F<Slider>("Seek")); }
        void Place(Slider seek)
        {
            peekTime.MaxWidth = Math.Max(110, peekPic.Width); peekBox.Measure(new Size(400, 400)); double w = peekBox.DesiredSize.Width, h = peekBox.DesiredSize.Height, x = 7 + (seek.ActualWidth - 14) * peekAt / Math.Max(0.1, seek.Maximum);
            var top = Window.GetWindow(seek); double left = top == null ? 0 : seek.TranslatePoint(new Point(0, 0), top).X, wide = top == null ? seek.ActualWidth : top.ActualWidth; x = Math.Max(8 - left, Math.Min(wide - left - w - 24, x - w / 2)); peek.HorizontalOffset = x; peek.VerticalOffset = -h - 6;
        }
        public void HidePeek() { if (peek == null || !peek.IsOpen) return; peek.IsOpen = false; peekPic.Source = null; peekAt = -1; Look.Leave(); }

        // ---------- scene by scene ----------
        public void ToggleScenes() { ScenesShown = !ScenesShown; SceneLayout(); if (ScenesShown) { Look.Scan(Pos); FillScenes(); Win.Dispatcher.BeginInvoke(new Action(() => { shownScene = -1; MarkScene(); }), DispatcherPriority.ContextIdle); } }
        void SceneLayout() { bool on = ScenesShown && Kind == Kind.Video; F<FrameworkElement>("SceneRow").Visibility = Vis(on); F<ToggleButton>("TglScenes").IsChecked = ScenesShown; F<ToggleButton>("TglScenes").Visibility = Vis(Kind == Kind.Video); if (Kind != Kind.Video || View != "player" && View != "library") HidePeek(); }
        void NewVideo() { HidePeek(); jumpWay = 0; jumpedTo = -1; shownScene = -1; SceneList.Clear(); Look.Open(null, 0); SceneNote(); }
        void VideoLength()
        {
            var p = PathNow; if (Kind != Kind.Video || p == null || LiveNow != null || Media.Photo.Contains(Path.GetExtension(p).ToLowerInvariant())) { Look.Open(null, 0); return; }
            Look.Open(p, Dur); Look.SetChapters(chapterList); if (ScenesShown) Look.Scan(Pos);
        }
        List<KeyValuePair<double, string>> chapterList = new List<KeyValuePair<double, string>>();
        void Chapters(object v)
        {
            var r = new List<KeyValuePair<double, string>>(); var l = v as List<object>; if (l != null) foreach (var o in l) { var d = o as Dictionary<string, object>; object t, n; if (d == null || !d.TryGetValue("time", out t) || !(t is double)) continue; d.TryGetValue("title", out n); r.Add(new KeyValuePair<double, string>((double)t, n as string ?? "")); }
            chapterList = r; Look.SetChapters(r); FillScenes();
        }
        void SceneNote() { var t = F<TextBlock>("SceneNote"); bool done = Look.Complete; t.Text = !Look.Ready ? (Dur > 0.5 ? "No scenes can be read from this file" : "") : done ? SceneList.Count + (SceneList.Count == 1 ? " scene" : " scenes") : "Finding scenes: " + (int)(Look.Progress * 100) + "%"; }
        void FillScenes()
        {
            if (Kind != Kind.Video) return; var l = Look.Scenes().Where(x => x.Jpg != null || Look.Complete).ToList(); int i = 0;
            // Only what changed is replaced, so the row does not jump while scenes are still being found.
            foreach (var s in l) { while (i < SceneList.Count && SceneList[i].Start < s.Start - 0.001) SceneList.RemoveAt(i); if (i < SceneList.Count && Math.Abs(SceneList[i].Start - s.Start) <= 0.001) { if (SceneList[i].Jpg != s.Jpg || SceneList[i].Name != s.Name) SceneList[i] = s; } else SceneList.Insert(i, s); i++; }
            while (SceneList.Count > i) SceneList.RemoveAt(i); SceneNote(); shownScene = -1; MarkScene();
        }
        int shownScene = -1;
        void MarkScene()
        {
            if (!ScenesShown || SceneList.Count == 0) return; int n = -1; for (int i = 0; i < SceneList.Count && SceneList[i].Start <= Pos + 0.05; i++) n = i; if (n < 0) n = 0; if (n == shownScene) return; shownScene = n; var l = F<ListBox>("Scenes"); l.SelectedIndex = n; if (l.IsMouseOver && jumpWay == 0) return;
            var v = ScrollOf(l); if (v == null) return; double w = v.ExtentWidth / Math.Max(1, SceneList.Count); v.ScrollToHorizontalOffset(Math.Max(0, (n + 0.5) * w - v.ViewportWidth / 2));
        }
        public void GoScene(Scene s) { jumpWay = 0; jumpedTo = s.Start; jumped = DateTime.UtcNow; SeekTo(s.Start, true); }
        public void JumpScene(int d)
        {
            if (Kind != Kind.Video) { Say("Scenes are for videos"); return; } if (!CanPeek) { Say("No scenes can be read from this file"); return; }
            jumpFrom = jumpedTo >= 0 && (DateTime.UtcNow - jumped).TotalSeconds < 1.2 ? jumpedTo : Pos; jumpWay = d; jumpAsked = DateTime.UtcNow; Look.Scan(Pos); TryJump(); if (jumpWay != 0) Say("Finding the scene\u2026");
        }
        void TryJump()
        {
            if (jumpWay == 0) return; if ((DateTime.UtcNow - jumpAsked).TotalSeconds > 60) { jumpWay = 0; return; } double at; int d = jumpWay; if (!Look.Find(jumpFrom, d, out at)) return; jumpWay = 0;
            if (at < 0) { if (d > 0) { Say("This is the last scene"); return; } at = 0; } jumpedTo = at; jumped = DateTime.UtcNow; SeekTo(at, true); FillScenes(); int n = SceneList.Count(x => x.Start <= at + 0.05); var name = n > 0 ? SceneList[n - 1].Name : "";
            Say((Look.Complete ? "Scene " + n + " of " + SceneList.Count : "Scene") + "    " + Media.Time(at) + (name == "" ? "" : "    " + name));
        }
    }
}
