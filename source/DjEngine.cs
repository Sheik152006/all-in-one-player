// The DJ mixer. Both decks are mixed here, sample by sample, on one clock, so matched beats stay matched and loops have no gap.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace AioPlayer
{
    // One song, decoded to a temporary file that Windows maps into memory, so it costs little real memory.
    public sealed unsafe class DjSong : IDisposable
    {
        public const int Hz = 48000; public string Path, Title = "", Artist = ""; public long Frames; public short* P; string file; MemoryMappedFile map; MemoryMappedViewAccessor view;
        public double Bpm, Beat0, First, Last; public string Key = ""; public byte[] Peak, Low; public double Loud = -99, Energy, Outro; public int Phrase; public double[] Drops = new double[0], Breaks = new double[0]; public const int PerSec = 100; public double Length { get { return (double)Frames / Hz; } }
        DjSong() { }
        public static DjSong Load(string path, string dir, Func<bool> stop)
        {
            Directory.CreateDirectory(dir); var f = System.IO.Path.Combine(dir, Guid.NewGuid().ToString("N") + ".pcm"); var s = new DjSong { Path = path, file = f }; bool ok = false;
            try
            {
                using (var m = new Mpv(new Dictionary<string, string> { {"config","no"},{"terminal","no"},{"load-scripts","no"},{"ytdl","no"},{"idle","yes"},{"vo","null"},{"vid","no"},{"sub-auto","no"},{"cover-art-auto","no"},{"ao","pcm"},{"ao-pcm-file",f},{"ao-pcm-waveheader","no"},{"audio-format","s16"},{"audio-samplerate","48000"},{"audio-channels","stereo"},{"demuxer-max-bytes","8MiB"},{"autocreate-playlist","no"},{"replaygain","no"} }))
                {
                    int r; if (Disk.Free(dir) < Disk.Keep) throw new Exception("there is too little free space on the disk to open songs for mixing"); m.CmdWait("loadfile", path); bool loaded = false; int looks = 0;
                    while (true)
                    {
                        if (stop != null && stop()) throw new OperationCanceledException(); int id = m.Wait(0.2, out r);
                        // The length a file claims can be wrong, so what is really written counts too.
                        if (loaded && ++looks % 5 == 0 && File.Exists(f)) { long n = 0; try { n = new FileInfo(f).Length; } catch { } if (n > 3700L * Hz * 4) throw new Exception("songs for mixing can be up to one hour long"); if (Disk.Free(dir) < Disk.Keep / 2) throw new Exception("there is too little free space on the disk to open songs for mixing"); }
                        if (id == Mpv.Shutdown) throw new Exception("this file could not be read");
                        if (id == Mpv.FileLoaded) { loaded = true; double d; double.TryParse(m.Get("duration"), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d); if (d > 3600) throw new Exception("songs for mixing can be up to one hour long"); s.Title = m.Get("metadata/by-key/title") ?? ""; s.Artist = m.Get("metadata/by-key/artist") ?? ""; }
                        if (id == Mpv.EndFile) { if (r == 4 || !loaded) throw new Exception("this file has no sound the player can read"); break; }
                    }
                }
                if (!File.Exists(f) || new FileInfo(f).Length < 4 * Hz / 10) throw new Exception("this file has no sound the player can read");
                if (s.Title == "") s.Title = System.IO.Path.GetFileNameWithoutExtension(path); s.Open(f); DjAnalysis.Run(s, stop); ok = true; return s;
            }
            finally { if (!ok) { s.Dispose(); try { File.Delete(f); } catch { } } }
        }
        public static DjSong From(short[] pcm, string dir) { Directory.CreateDirectory(dir); var f = System.IO.Path.Combine(dir, Guid.NewGuid().ToString("N") + ".pcm"); var b = new byte[pcm.Length * 2]; Buffer.BlockCopy(pcm, 0, b, 0, b.Length); File.WriteAllBytes(f, b); var s = new DjSong { file = f, Title = "test" }; s.Open(f); DjAnalysis.Run(s, null); return s; }
        void Open(string f) { long n = new FileInfo(f).Length; Frames = n / 4; map = MemoryMappedFile.CreateFromFile(new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, FileOptions.DeleteOnClose), null, 0, MemoryMappedFileAccess.Read, null, HandleInheritability.None, false); view = map.CreateViewAccessor(0, Frames * 4, MemoryMappedFileAccess.Read); byte* p = null; view.SafeMemoryMappedViewHandle.AcquirePointer(ref p); P = (short*)(p + view.PointerOffset); }
        public void Dispose() { if (view != null) { P = null; view.SafeMemoryMappedViewHandle.ReleasePointer(); view.Dispose(); view = null; } if (map != null) { map.Dispose(); map = null; } }
    }

    // Finds tempo, the first beat, musical key, and where the sound begins and ends.
    public static unsafe partial class DjAnalysis
    {
        public static void Run(DjSong s, Func<bool> stop)
        {
            const int hop = DjSong.Hz / DjSong.PerSec; int n = (int)(s.Frames / hop); s.Peak = new byte[n]; s.Low = new byte[n]; var on = new float[n]; var power = new float[n]; double pf = 0, pl = 0, lp = 0, lp2 = 0; short* p = s.P;
            for (int i = 0; i < n; i++)
            {
                if ((i & 1023) == 0 && stop != null && stop()) throw new OperationCanceledException(); double ef = 0, el = 0; int top = 0; short* q = p + (long)i * hop * 2; double last = 0, sq = 0;
                for (int j = 0; j < hop; j++) { int v = (q[j * 2] + q[j * 2 + 1]) / 2; int a = v < 0 ? -v : v; if (a > top) top = a; sq += (double)v * v; lp += (v - lp) * 0.02; lp2 += (lp - lp2) * 0.02; el += lp2 * lp2; double hi = v - last; last = v; ef += hi * hi; }
                power[i] = (float)(sq / hop); s.Peak[i] = (byte)(top >> 7); s.Low[i] = (byte)Math.Min(255, Math.Sqrt(el / hop) / 90); double lf = Math.Log(1 + ef / hop / 400), ll = Math.Log(1 + el / hop / 400); if (i > 0) on[i] = (float)(Math.Max(0, ll - pl) + 0.6 * Math.Max(0, lf - pf)); pf = lf; pl = ll;
            }
            int a0 = 0, b0 = n - 1; while (a0 < n && s.Peak[a0] < 2) a0++; while (b0 > a0 && s.Peak[b0] < 2) b0--; if (a0 >= n) { a0 = 0; b0 = n - 1; } s.First = (double)a0 / DjSong.PerSec; s.Last = Math.Min(s.Length, (b0 + 1.0) / DjSong.PerSec); Tempo(s, on, a0, b0); s.Key = KeyOf(s, stop); Mood(s, power, on); Map(s);
        }
        static void Tempo(DjSong s, float[] on, int a, int b)
        {
            int n = b - a; if (n < 400) return; double mean = 0; for (int i = a; i < b; i++) mean += on[i]; mean /= n; if (mean < 1e-4) return; var x = new double[n]; for (int i = 0; i < n; i++) x[i] = on[a + i] - mean;
            double zero = 0; for (int i = 0; i < n; i++) zero += x[i] * x[i]; if (zero <= 0) return; int maxLag = Math.Min(n / 2, 420); var ac = new double[maxLag + 2]; int use = Math.Min(n, 30000); for (int l = 20; l <= maxLag; l++) { double t = 0; for (int i = 0; i + l < use; i++) t += x[i] * x[i + l]; ac[l] = t / zero * n / Math.Max(1, use - l) * use / n; }
            Func<double, double> at = l => { int i = (int)l; if (i + 1 > maxLag) return 0; double f = l - i; return ac[i] * (1 - f) + ac[i + 1] * f; }; double best = 0, bpm = 0;
            for (double t = 60; t <= 200; t += 0.25) { double l = 6000 / t; double v = at(l) + 0.5 * at(l * 2) + 0.25 * at(l * 4); double lg = Math.Log(t / 122, 2); v *= Math.Exp(-0.5 * lg * lg / 0.36); if (v > best) { best = v; bpm = t; } }
            if (best < 0.08) return;   // speech, or music without a steady beat
            // The strength of the pulse at one frequency gives the exact tempo and where the beats lie.
            double re = 0, im = 0; Func<double, double> pulse = t => { re = im = 0; double w = 2 * Math.PI * t / 6000, c = Math.Cos(w), d = Math.Sin(w), cr = 1, ci = 0; for (int i = 0; i < n; i++) { re += x[i] * cr; im += x[i] * ci; double k = cr * c - ci * d; ci = cr * d + ci * c; cr = k; } return re * re + im * im; };
            // A beat felt at half its speed has no pulse of its own there: take the real one.
            Func<double, double> near = t => { double m = 0; for (double q = t * 0.985; q <= t * 1.015; q += Math.Max(0.01, 6000.0 / n / 4)) m = Math.Max(m, pulse(q)); return m; }; if (bpm < 100 && near(bpm * 2) > 6 * near(bpm)) { double two = at(6000 / (bpm * 2)); if (two > 0.5 * at(6000 / bpm)) bpm *= 2; }
            double span = 0.03 * bpm, step = Math.Max(0.004, 6000.0 / n / 8), mid = bpm, top = -1; for (double t = bpm - span; t <= bpm + span; t += step) { double v = pulse(t); if (v > top) { top = v; mid = t; } } for (double st = step / 2; st > 0.0005; st /= 2) { double u = pulse(mid + st), l = pulse(mid - st); if (u > top) { top = u; mid += st; } else if (l > top) { top = l; mid -= st; } }
            if (Math.Abs(mid - Math.Round(mid)) < 0.04) mid = Math.Round(mid); pulse(mid);
            // Beats are the comb positions with the most onsets; the phase of the pulse gives the start of the search.
            double beat = 6000 / mid, ph = Math.Atan2(im, re) / (2 * Math.PI) * beat, bs = double.MinValue, bo = 0; for (double o = -beat / 2; o < beat / 2; o += 0.25) { double sum = 0; for (double k = ph + o; k < n - 1; k += beat) if (k >= 0) { int i = (int)k; double f = k - i; sum += on[a + i] * (1 - f) + on[a + i + 1] * f; } if (sum > bs) { bs = sum; bo = ph + o; } }
            s.Bpm = Math.Round(mid, 3); double z = (a + bo) / 100 - 0.005; double sec = 60 / mid; z -= Math.Floor(z / sec) * sec; while (z < s.First - 0.03) z += sec; s.Beat0 = Math.Max(0, z);
        }
        static readonly string[] Names = { "C", "D♭", "D", "E♭", "E", "F", "G♭", "G", "A♭", "A", "B♭", "B" }; static readonly int[] CamMajor = { 8, 3, 10, 5, 12, 7, 2, 9, 4, 11, 6, 1 }, CamMinor = { 5, 12, 7, 2, 9, 4, 11, 6, 1, 8, 3, 10 };
        static string KeyOf(DjSong s, Func<bool> stop)
        {
            const int N = 8192, dec = 6; var chroma = new double[12]; long len = s.Frames / dec; int windows = (int)Math.Min(160, len / N); if (windows < 3) return ""; double gap = (double)(len - N) / windows; var re = new double[N]; var im = new double[N];
            for (int w = 0; w < windows; w++)
            {
                if (stop != null && stop()) throw new OperationCanceledException(); long z = (long)(w * gap) * dec; for (int i = 0; i < N; i++) { double v = 0; short* q = s.P + (z + (long)i * dec) * 2; for (int k = 0; k < dec; k++) v += q[k * 2] + q[k * 2 + 1]; re[i] = v * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / N)); im[i] = 0; } Fft(re, im); var c = new double[12]; double sum = 0;
                for (int b = 28; b < 1100; b++) { double f = b * 8000.0 / N; double m = Math.Sqrt(re[b] * re[b] + im[b] * im[b]); if (m < re.Length * 2) continue; double note = 12 * Math.Log(f / 440, 2) + 69; int nn = (int)Math.Round(note); double off = Math.Abs(note - nn); if (off > 0.35) continue; int pc = ((nn % 12) + 12) % 12; c[pc] += m; sum += m; } if (sum > 0) for (int i = 0; i < 12; i++) chroma[i] += c[i] / sum;
            }
            double[] maj = { 6.35, 2.23, 3.48, 2.33, 4.38, 4.09, 2.52, 5.19, 2.39, 3.66, 2.29, 2.88 }, min = { 6.33, 2.68, 3.52, 5.38, 2.60, 3.53, 2.54, 4.75, 3.98, 2.69, 3.34, 3.17 }; double best = 0.25; string key = "";
            for (int k = 0; k < 12; k++) { double x = Corr(chroma, maj, k), y = Corr(chroma, min, k); if (x > best) { best = x; key = CamMajor[k] + "B  " + Names[k] + " major"; } if (y > best) { best = y; key = CamMinor[k] + "A  " + Names[k] + " minor"; } } return key;
        }
        static double Corr(double[] c, double[] p, int k) { double mc = c.Average(), mp = p.Average(), a = 0, b = 0, d = 0; for (int i = 0; i < 12; i++) { double x = c[(i + k) % 12] - mc, y = p[i] - mp; a += x * y; b += x * x; d += y * y; } return b == 0 ? 0 : a / Math.Sqrt(b * d); }
        public static void Fft(double[] re, double[] im)
        {
            int n = re.Length; for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j ^= b; if (i < j) { var t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
            for (int len = 2; len <= n; len <<= 1) { double a = -2 * Math.PI / len, wr = Math.Cos(a), wi = Math.Sin(a); for (int i = 0; i < n; i += len) { double cr = 1, ci = 0; for (int j = 0; j < len / 2; j++) { int u = i + j, v = u + len / 2; double xr = re[v] * cr - im[v] * ci, xi = re[v] * ci + im[v] * cr; re[v] = re[u] - xr; im[v] = im[u] - xi; re[u] += xr; im[u] += xi; double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t; } } }
        }
    }

    public struct Biquad
    {
        float b0, b1, b2, a1, a2, x1, x2, y1, y2;
        public float Go(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2 + 1e-20f; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
        public void Pass(bool low, double hz, double q) { double w = 2 * Math.PI * hz / DjSong.Hz, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), a0 = 1 + al; double k = low ? (1 - c) / 2 : (1 + c) / 2; b0 = b2 = (float)(k / a0); b1 = (float)((low ? 2 * k : -2 * k) / a0); a1 = (float)(-2 * c / a0); a2 = (float)((1 - al) / a0); }
        public void Clear() { x1 = x2 = y1 = y2 = 0; }
    }

    public unsafe class DjDeck
    {
        public DjSong Song; public volatile bool Playing; public double Pos, Rate = 1, Cue; public bool KeyLock = true, Listen, Brake; public int Shift; public double[] Hot = Enumerable.Repeat(-1.0, 8).ToArray(); public double LoopA = -1, LoopB = -1; public bool Looping;   // times in frames
        public double Trim = 0, Low = 1, Mid = 1, High = 1, Filter = 0, Volume = 1, FxAmount = 0.5; public string Fx = ""; public volatile float Meter; public double Bend = 0, Warp = 1; public bool Slip;   // Warp: how fast the record turns, for scratches and spins
        double rd, old, vel = 1; int fade, fadeLen, grain; float g = 0, eq = 0, lo = 1, mi = 1, hi = 1, flt = 0; bool jump, moving; Biquad[] f = new Biquad[16], pass = new Biquad[4]; double passNow = 99; float[] line; int lineAt, crush; float cl, cr; double lfo; string fxNow = ""; double wp = 1, ghost = -1; Biquad[] tone = new Biquad[4]; float[] ap = new float[12];
        public double Beat { get { return Song == null || Song.Bpm <= 0 ? 0 : 60 * DjSong.Hz / Song.Bpm; } }
        public double Beats { get { return Beat == 0 ? 0 : (Pos - Song.Beat0 * DjSong.Hz) / Beat; } }
        public DjDeck() { for (int c = 0; c < 2; c++) { for (int k = 0; k < 2; k++) { f[c * 8 + k].Pass(true, 250, .7071); f[c * 8 + 2 + k].Pass(false, 250, .7071); f[c * 8 + 4 + k].Pass(true, 2500, .7071); f[c * 8 + 6 + k].Pass(false, 2500, .7071); } } }
        public void Put(DjSong s) { Song = s; Playing = false; Pos = rd = Cue = s == null ? 0 : s.First * DjSong.Hz; fade = grain = 0; Looping = false; LoopA = LoopB = -1; vel = wp = Warp = 1; Bend = 0; Shift = 0; ghost = -1; for (int i = 0; i < 8; i++) Hot[i] = -1; }
        public void Seek(double p) { wp = Warp; if (Song == null) return; Pos = Math.Max(0, Math.Min(Song.Frames - 1, p)); jump = true; if (Looping && (Pos < LoopA || Pos >= LoopB)) Looping = false; }
        // Jumps without losing the beat.
        public void Jump(double p) { if (Song != null && Playing && Beat > 0) { double ph = Beats - Math.Floor(Beats); double b = Math.Round((p - Song.Beat0 * DjSong.Hz) / Beat); double t = Song.Beat0 * DjSong.Hz + (b + ph) * Beat; if (Math.Abs(t - p) < Beat) p = t; } Seek(p); }
        public void LoopBeats(double n) { if (Beat == 0) return; double a = Song.Beat0 * DjSong.Hz + Math.Floor(Beats * Math.Max(1, 1 / n) + 0.0001) / Math.Max(1, 1 / n) * Beat; if (Looping && LoopA >= 0) a = LoopA; LoopA = Math.Max(0, a); LoopB = LoopA + n * Beat; Looping = true; if (Pos >= LoopB) { double l = LoopB - LoopA; Pos = LoopA + (Pos - LoopA) % l; jump = true; } }
        void Read(double x, out float l, out float r)
        {
            long i = (long)Math.Floor(x); if (i < 1 || i + 2 >= Song.Frames) { l = r = 0; return; } float t = (float)(x - i); short* p = Song.P + (i - 1) * 2;
            if (t == 0) { l = p[2]; r = p[3]; return; } l = Cubic(p[0], p[2], p[4], p[6], t); r = Cubic(p[1], p[3], p[5], p[7], t);
        }
        static float Cubic(float a, float b, float c, float d, float t) { return b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a))); }
        // Where a new piece fits best onto the one now playing, so the pitch stays while the speed changes.
        double Fit(double from, double want)
        {
            long a = (long)from, w = (long)want; if (a < 0 || a + 520 >= Song.Frames || w < 520 || w + 1040 >= Song.Frames) return want; short* p = Song.P; double best = double.MinValue; long at = w;
            for (int pass = 0; pass < 2; pass++) { long c = at; int span = pass == 0 ? 480 : 7, st = pass == 0 ? 8 : 1, sk = pass == 0 ? 8 : 2; best = double.MinValue; for (long k = c - span; k <= c + span; k += st) { double dot = 0, en = 1; for (int j = 0; j < 480; j += sk) { double u = p[(a + j) * 2] + p[(a + j) * 2 + 1], v = p[(k + j) * 2] + p[(k + j) * 2 + 1]; dot += u * v; en += v * v; } double q = dot / Math.Sqrt(en); if (q > best) { best = q; at = k; } } } return at;
        }
        public void Render(float[] l, float[] r, int n, double bpmNow)
        {
            float peak = 0; if (Song == null) { Array.Clear(l, 0, n); Array.Clear(r, 0, n); Meter = 0; g = 0; return; }
            var fxWant = Fx ?? ""; if (fxNow != fxWant) { fxNow = fxWant; if (line == null && fxWant != "") line = new float[DjSong.Hz * 2 * 2]; if (line != null) Array.Clear(line, 0, line.Length); lineAt = 0; }
            if (Math.Abs(flt - Filter) > 0.0005f || passNow != flt) { flt += (float)(Filter - flt) * 0.35f; if (Math.Abs(flt - Filter) < 0.001) flt = (float)Filter; passNow = flt; if (flt != 0) for (int c = 0; c < 4; c++) pass[c].Pass(flt < 0, flt < 0 ? 18000 * Math.Pow(150.0 / 18000, -flt) : 25 * Math.Pow(7000.0 / 25, flt), 0.85); else for (int c = 0; c < 4; c++) pass[c].Clear(); }
            float want = (float)(Math.Pow(10, Trim / 20) * Volume); bool flat = Low == 1 && Mid == 1 && High == 1; double turn = Shift == 0 ? 1 : Math.Pow(2, Shift / 12.0), beat = bpmNow > 0 ? 60 * DjSong.Hz / bpmNow : DjSong.Hz / 2;
            for (int i = 0; i < n; i++)
            {
                float a = 0, b = 0;
                if (Playing || moving)
                {
                    if (Playing) { moving = true; vel = Brake && vel < 1 ? Math.Min(1, vel + 1.0 / (DjSong.Hz * 0.15)) : 1; } else { vel = Brake ? vel - 1.0 / (DjSong.Hz * 0.7) : vel - 1.0 / 240; if (vel <= 0) { vel = Brake ? 0.02 : 1; moving = false; if (!Brake) { rd = Pos; } goto quiet; } }
                    wp += (Warp - wp) * 0.004; if (Math.Abs(Warp - wp) < 0.0005) wp = Warp; double step = Rate * (1 + Bend) * (Brake ? vel : 1); if (Slip && (Looping || wp != 1)) ghost = (ghost < 0 ? Pos : ghost) + step; else if (ghost >= 0) { if (Slip && ghost < Song.Frames) { Pos = ghost; jump = true; } ghost = -1; } step *= wp; bool lockNow = KeyLock && (Shift != 0 || Math.Abs(step - 1) > 0.0004) && (!Brake || vel >= 1) && wp == 1;
                    if (jump) { jump = false; old = rd; rd = Pos; fade = fadeLen = 240; grain = 1440; }
                    if (Looping && LoopB > LoopA + 32 && Pos >= LoopB && Pos < LoopB + DjSong.Hz) { double len = LoopB - LoopA; Pos -= len; old = rd; rd -= len; fade = fadeLen = 96; }
                    if (--grain <= 0) { grain = 1440; if (lockNow) { double t = Fit(rd, Pos); if (Math.Abs(t - rd) >= 1) { old = rd; rd = t; fade = fadeLen = 480; } } else if (Math.Abs(rd - Pos) > 0.01) { old = rd; rd = Pos; fade = fadeLen = 480; } }
                    Read(rd, out a, out b); double rs = lockNow ? turn : step; if (fade > 0) { float c, d; Read(old, out c, out d); float w = (float)fade / fadeLen; a += (c - a) * w; b += (d - b) * w; old += rs; fade--; } rd += rs; Pos += step; if (Pos < 0) { Pos = 0; rd = Math.Max(0, rd); } if (!Brake && !Playing) { a *= (float)vel; b *= (float)vel; }
                    if (Pos >= Song.Frames) { Playing = moving = false; Pos = Song.Frames - 1; }
                }
                quiet: a /= 32768f; b /= 32768f;
                lo += ((float)Low - lo) * 0.002f; mi += ((float)Mid - mi) * 0.002f; hi += ((float)High - hi) * 0.002f; bool want3 = !flat || Math.Abs(lo - 1) > 0.002f || Math.Abs(mi - 1) > 0.002f || Math.Abs(hi - 1) > 0.002f; eq += ((want3 ? 1 : 0) - eq) * 0.002f; if (eq > 0.001f) { float x = Bands(0, a), y = Bands(8, b); a += (x - a) * eq; b += (y - b) * eq; }
                if (flt != 0) { a = pass[1].Go(pass[0].Go(a)); b = pass[3].Go(pass[2].Go(b)); }
                if (fxNow != "") Effect(ref a, ref b, beat); g += (want - g) * 0.002f; a *= g; b *= g; l[i] = a; r[i] = b; float m = Math.Max(Math.Abs(a), Math.Abs(b)); if (m > peak) peak = m;
            }
            Meter = Math.Max(peak, Meter * 0.9f);
        }
        float Bands(int o, float x) { float l = f[o + 1].Go(f[o].Go(x)), h = f[o + 3].Go(f[o + 2].Go(x)); float m = f[o + 5].Go(f[o + 4].Go(h)), t = f[o + 7].Go(f[o + 6].Go(h)); return l * lo + m * mi + t * hi; }
        void Effect(ref float a, ref float b, double beat)
        {
            float w = (float)FxAmount; int N = line.Length / 2;
            switch (fxNow)
            {
                case "Echo": { int d = (int)Math.Min(N - 1, beat * 0.75), i = lineAt * 2, j = ((lineAt - d + N) % N) * 2; float x = line[j], y = line[j + 1]; line[i] = a + y * 0.6f * (0.4f + w * 0.6f); line[i + 1] = b + x * 0.6f * (0.4f + w * 0.6f); a += x * w; b += y * w; lineAt = (lineAt + 1) % N; break; }
                case "Reverb": { float x = 0, y = 0; for (int k = 0; k < 4; k++) { int d = Room[k], i = k * 4000 + lineAt % d, j = 48000 * 2 + k * 4000 + lineAt % (d + 23); float u = line[i], v = line[j]; x += u; y += v; line[i] = a * 0.35f + u * (0.7f + w * 0.22f); line[j] = b * 0.35f + v * (0.7f + w * 0.22f); } a = a * (1 - w * 0.4f) + x * 0.45f * w; b = b * (1 - w * 0.4f) + y * 0.45f * w; lineAt++; if (lineAt > 1 << 30) lineAt = 0; break; }
                case "Flanger": { lfo += 2 * Math.PI / (beat * 8); double d = 60 + 180 * (1 + Math.Sin(lfo)); int k = (int)d; float t = (float)(d - k); int i = lineAt * 2, j = ((lineAt - k + N) % N) * 2, q = ((lineAt - k - 1 + N) % N) * 2; float x = line[j] * (1 - t) + line[q] * t, y = line[j + 1] * (1 - t) + line[q + 1] * t; line[i] = a + x * 0.5f * w; line[i + 1] = b + y * 0.5f * w; a = (a + x * w) * (1 - 0.25f * w); b = (b + y * w) * (1 - 0.25f * w); lineAt = (lineAt + 1) % N; break; }
                case "Crush": { if (--crush <= 0) { crush = 1 + (int)(w * 14); float q = (float)Math.Pow(2, 12 - w * 8); cl = (float)Math.Round(a * q) / q; cr = (float)Math.Round(b * q) / q; } a = cl; b = cr; break; }
                case "Ping-pong": { int d = (int)Math.Min(N - 1, beat * 0.5), i = lineAt * 2, j = ((lineAt - d + N) % N) * 2; float x = line[j], y = line[j + 1]; line[i] = (a + b) * 0.5f + y * (0.35f + w * 0.35f); line[i + 1] = x * 0.9f; a += x * w; b += y * w; lineAt = (lineAt + 1) % N; break; }
                case "Phaser": { lfo += 2 * Math.PI / (beat * 8); double hz = 350 * Math.Pow(8, 0.5 + 0.5 * Math.Sin(lfo)); float k = (float)((1 - Math.PI * hz / DjSong.Hz) / (1 + Math.PI * hz / DjSong.Hz)), x = a, y = b; for (int q = 0; q < 6; q++) { float u = -k * x + ap[q]; ap[q] = x + k * u; x = u; u = -k * y + ap[6 + q]; ap[6 + q] = y + k * u; y = u; } a = (a + x * w) * (1 - 0.35f * w); b = (b + y * w) * (1 - 0.35f * w); break; }
                case "Drive": { float k = 1 + w * 9, z = 1 / (float)Math.Tanh(k * 0.6); a = a * (1 - w) + (float)Math.Tanh(a * k) * z * 0.6f * w; b = b * (1 - w) + (float)Math.Tanh(b * k) * z * 0.6f * w; break; }
                case "Telephone": { if (lineAt == 0) { lineAt = 1; for (int c = 0; c < 2; c++) { tone[c * 2].Pass(false, 500, 0.8); tone[c * 2 + 1].Pass(true, 2600, 0.8); } } float x = tone[1].Go(tone[0].Go(a)) * 1.5f, y = tone[3].Go(tone[2].Go(b)) * 1.5f; a += (x - a) * w; b += (y - b) * w; break; }
                case "Gate": { double ph = Beat > 0 ? Beats * 2 : 0; ph -= Math.Floor(ph); float k = ph < 0.5 ? 1 : 1 - w; cl += (k - cl) * 0.01f; a *= cl; b *= cl; break; }
            }
        }
        static readonly int[] Room = { 1557, 1617, 1491, 1422 };
    }

    // How Auto DJ joins two songs.
    public class AutoStyle
    {
        public string Name, Note, Fx = ""; public double Seconds = 10, Beats = 0, MaxPlay = 0; public bool Match = true, Bass, Sweep, Cut, Decide, Slam, Bridge; public string End = "";   // Slam: the new song's drop comes as the old one ends; Bridge: drums lead from one tempo to the other
         public static AutoStyle Named(string n) { return All.FirstOrDefault(x => x.Name == n) ?? All[0]; }
        public static readonly AutoStyle[] All = {
            new AutoStyle { Name = "Smooth", Note = "A 12-second blend with matched beats. Suits most music.", Seconds = 12 }, new AutoStyle { Name = "Club", Note = "32 beats, matched, with the bass handed over halfway.", Beats = 32, Seconds = 16, Bass = true }, new AutoStyle { Name = "Long blend", Note = "64 beats for house, techno and trance.", Beats = 64, Seconds = 28, Bass = true },
            new AutoStyle { Name = "Party", Note = "16 beats with a filter sweep. Moves on after 2½ minutes.", Beats = 16, Seconds = 8, Bass = true, Sweep = true, MaxPlay = 150 }, new AutoStyle { Name = "Quick cuts", Note = "Hip-hop style: changes on the beat after 75 seconds.", Beats = 4, Seconds = 2, Cut = true, MaxPlay = 75 }, new AutoStyle { Name = "Echo out", Note = "The old song fades away in echoes.", Beats = 8, Seconds = 5, Fx = "Echo" },
            new AutoStyle { Name = "Filter fade", Note = "The old song thins out while the new one opens up.", Beats = 16, Seconds = 9, Sweep = true }, new AutoStyle { Name = "Workout", Note = "Keeps one steady tempo. Moves on after 2 minutes.", Beats = 16, Seconds = 7, Bass = true, MaxPlay = 120 }, new AutoStyle { Name = "Chill", Note = "A slow 18-second fade. Tempos stay as they are.", Seconds = 18, Match = false },
            new AutoStyle { Name = "Radio", Note = "A short 4-second fade, like a radio station.", Seconds = 4, Match = false }, new AutoStyle { Name = "Back to back", Note = "No blending. The silence between songs is removed.", Seconds = 0.05, Match = false, Cut = true },
            new AutoStyle { Name = "Drop swap", Note = "Builds tension for 32 beats, then the new song's drop takes over.", Beats = 32, Seconds = 14, Slam = true }, new AutoStyle { Name = "Backspin", Note = "Spins the record back and slams into the new song.", Beats = 8, Seconds = 4, Slam = true, Cut = true, End = "Spin" },
            new AutoStyle { Name = "Vinyl stop", Note = "The record slows to a stop and the new song starts.", Beats = 4, Seconds = 2.5, Cut = true, End = "Stop" }, new AutoStyle { Name = "Loop out", Note = "The old song is caught in a loop that gets shorter while the new one comes in.", Beats = 16, Seconds = 8, Bass = true, End = "Roll" },
            new AutoStyle { Name = "Drum bridge", Note = "Its own drums carry the crowd from one tempo to another.", Beats = 24, Seconds = 11, Bridge = true },
            new AutoStyle { Name = "Live DJ", Note = "Chooses a fitting way to join each pair of songs, from tempo, key and energy.", Beats = 32, Seconds = 12, Decide = true } };
    }

    public partial class DjMixer : IDisposable
    {
        public readonly DjDeck A = new DjDeck(), B = new DjDeck(); public double Cross = 0, Master = 0.8, Phones = 0.8; public string Curve = "Smooth"; public volatile float Meter; public readonly object Gate = new object();
        public bool Auto; public double MaxStretch = 0.08; public DjDeck Main; public bool Mixing; double mixAt, mixLen; double limit = 1; public readonly BeatBox Box = new BeatBox(); float[] al = new float[Block], ar = new float[Block], bl = new float[Block], br = new float[Block]; public const int Block = 480;
        public event Action Finished; float ga = 1, gb = 1;
        public DjDeck Other(DjDeck d) { return d == A ? B : A; }
        public double BpmOf(DjDeck d) { return d.Song == null ? 0 : d.Song.Bpm * d.Rate; }
        public static double Match(double bpm, double to) { if (bpm <= 0 || to <= 0) return 0; double r = to / bpm; while (r > 1.42) r /= 2; while (r < 0.7) r *= 2; return r; }
        // Gives a deck the other one's tempo and puts their beats together.
        public bool Sync(DjDeck d) { lock (Gate) { var o = Other(d); if (d.Song == null || o.Song == null) return false; double r = Match(d.Song.Bpm, BpmOf(o)); if (r == 0) return false; d.Rate = r; Align(d); return true; } }
        void Align(DjDeck d) { var o = Other(d); if (!d.Playing || !o.Playing || d.Beat == 0 || o.Beat == 0) return; double x = (o.Beats - Math.Floor(o.Beats)) - (d.Beats - Math.Floor(d.Beats)); if (x > 0.5) x--; if (x < -0.5) x++; if (Math.Abs(x * d.Beat) > 24) d.Seek(d.Pos + x * d.Beat); }
        public double Apart { get { if (A.Beat == 0 || B.Beat == 0) return 0; double x = (A.Beats - Math.Floor(A.Beats)) - (B.Beats - Math.Floor(B.Beats)); if (x > .5) x--; if (x < -.5) x++; return x; } }
        void Gains(out double a, out double b) { double x = (Cross + 1) / 2; if (Curve == "Sharp") { a = Math.Min(1, (1 - x) * 8); b = Math.Min(1, x * 8); } else if (Curve == "Straight") { a = 1 - x; b = x; } else { a = Math.Cos(x * Math.PI / 2); b = Math.Sin(x * Math.PI / 2); } if (x >= 1) a = 0; }

        readonly float[] xl = new float[Block], xr = new float[Block];
        // The beat the drums follow: the deck in charge, or the drums' own time when none plays.
        void Clock(out double at, out double per)
        {
            var d = Auto ? Main : A.Playing && (!B.Playing || Cross <= 0) ? A : B.Playing ? B : null; if (d != null && d.Playing && d.Beat > 0 && !leading && d.Warp == 1) { at = d.Beats - d.Song.Phrase; per = d.Rate * (1 + d.Bend) / d.Beat; Box.Free = at + Block * per; Box.FreeBpm = BpmOf(d); return; }
            at = Box.Free; per = Box.FreeBpm / 60 / DjSong.Hz; if (Box.Busy) Box.Free += Block * per;
        }
        // Mixes the next block: master, and the headphones' mix of the decks marked for listening.
        public void Render(float[] outp, float[] phones)
        {
            lock (Gate)
            {
                Steer(Block); double at, per; Clock(out at, out per); A.Render(al, ar, Block, BpmOf(A)); B.Render(bl, br, Block, BpmOf(B)); double a, b; Gains(out a, out b); float top = 0; bool drums = Box.Busy || Box.Roll; if (drums) { Array.Clear(xl, 0, Block); Array.Clear(xr, 0, Block); Box.Render(xl, xr, Block, at, per); }
                for (int i = 0; i < Block; i++)
                {
                    ga += ((float)a - ga) * 0.004f; gb += ((float)b - gb) * 0.004f; float l = (al[i] * ga + bl[i] * gb + (drums ? xl[i] : 0)) * (float)Master, r = (ar[i] * ga + br[i] * gb + (drums ? xr[i] : 0)) * (float)Master; float m = Math.Max(Math.Abs(l), Math.Abs(r)); if (m * limit > 0.98) limit = 0.98 / m; else limit += (1 - limit) * 0.0001; outp[i * 2] = l * (float)limit; outp[i * 2 + 1] = r * (float)limit; if (m * limit > top) top = (float)(m * limit);
                    if (phones != null) { float pl = 0, pr = 0; if (A.Listen) { pl += al[i]; pr += ar[i]; } if (B.Listen) { pl += bl[i]; pr += br[i]; } if (!A.Listen && !B.Listen) { pl = l; pr = r; } phones[i * 2] = Math.Max(-1, Math.Min(1, pl * (float)Phones)); phones[i * 2 + 1] = Math.Max(-1, Math.Min(1, pr * (float)Phones)); }
                }
                Meter = Math.Max(top, Meter * 0.9f);
            }
        }

        // ---------- sound output and recording ----------
        Thread loop; volatile bool run; WaveOut main, ear; public string Device = "", Ear = "", Trouble = ""; BlockingCollection<short[]> tape; Thread writer; public string Recording; public double Recorded; public int Late;
        public bool Running { get { return run; } }
        public void Start() { if (run) return; Trouble = ""; run = true; loop = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "dj mixer" }; loop.Start(); }
        public void Stop() { run = false; var t = loop; if (t != null) t.Join(2000); loop = null; StopTape(); }
        public void Devices(string d, string e) { Device = d; Ear = e; if (run) { run = false; loop.Join(2000); Start(); } }
        void Loop()
        {
            var o = new float[Block * 2]; var p = new float[Block * 2]; var s = new short[Block * 2]; var q = new short[Block * 2];
            try
            {
                main = new WaveOut(Device); if (Ear != "" && Ear != Device) try { ear = new WaveOut(Ear); } catch (Exception ex) { Trouble = "Headphones: " + ex.Message; }
                int bad = 0; while (run)
                {
                    try { Render(o, ear == null ? null : p); bad = 0; } catch (Exception ex) { if (++bad > 20) throw; Trouble = ex.Message; Array.Clear(o, 0, o.Length); Array.Clear(p, 0, p.Length); }   // one bad block is silent; the music goes on
                    for (int i = 0; i < s.Length; i++) s[i] = (short)Math.Round(Math.Max(-1f, Math.Min(1f, o[i])) * 32767); var t = tape; if (t != null) { try { t.TryAdd((short[])s.Clone()); Recorded += (double)Block / DjSong.Hz; } catch (InvalidOperationException) { } }
                    if (ear != null) { for (int i = 0; i < q.Length; i++) q[i] = (short)(p[i] * 32767); try { ear.Write(q, false); } catch (Exception ex) { Trouble = "Headphones: " + ex.Message; var gone = ear; ear = null; gone.Dispose(); } } if (!main.Write(s, true)) Late++;
                }
            }
            catch (Exception ex) { Trouble = ex.Message; run = false; }
            finally { if (main != null) main.Dispose(); if (ear != null) ear.Dispose(); main = ear = null; }
        }
        public void StartTape(string file)
        {
            var c = new BlockingCollection<short[]>(3000); Recording = file; Recorded = 0; if (Disk.Low(file)) { Recording = null; throw new IOException("there is too little free space on the disk"); }
            writer = new Thread(() => { try { using (var f = new FileStream(file, FileMode.CreateNew)) using (var w = new BinaryWriter(f)) { Action<long> head = n => { f.Position = 0; w.Write(0x46464952); w.Write((uint)Math.Min(uint.MaxValue, 36 + n)); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(48000); w.Write(192000); w.Write((short)4); w.Write((short)16); w.Write(0x61746164); w.Write((uint)Math.Min(uint.MaxValue - 36, n)); }; head(0); long len = 0; int blocks = 0; var b = new byte[Block * 4]; foreach (var x in c.GetConsumingEnumerable()) { Buffer.BlockCopy(x, 0, b, 0, b.Length); w.Write(b); len += b.Length; if (len > 4200000000L) break; if ((++blocks & 1023) == 0 && Disk.Low(file)) { Trouble = "Recording stopped: the disk is almost full"; break; } } head(len); } } catch (Exception ex) { Trouble = "Recording stopped: " + ex.Message; } finally { try { c.CompleteAdding(); } catch { } if (tape == c) { tape = null; Recording = null; } } }) { IsBackground = true, Name = "dj recording" }; tape = c; writer.Start();
        }
        public void StopTape() { var t = tape; tape = null; if (t == null) return; t.CompleteAdding(); if (writer != null) writer.Join(5000); Recording = null; }
        public void Dispose() { Stop(); lock (Gate) { foreach (var d in new[] { A, B }) { var s = d.Song; d.Put(null); if (s != null) s.Dispose(); } } }
    }

    // Plain Windows sound output with short buffers.
    public sealed class WaveOut : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Fmt { public short Tag, Ch; public int Hz, Bytes; public short Align, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)] struct Hdr { public IntPtr Data; public int Len, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Res; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Caps { public short Mid, Pid; public int Ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public int Formats; public short Ch, Res; public int Support; }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, IntPtr id, ref Fmt f, IntPtr cb, IntPtr inst, int flags); [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size); [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size); [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size); [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h); [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h); [DllImport("winmm.dll")] static extern int waveOutGetNumDevs(); [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveOutGetDevCapsW(IntPtr id, out Caps c, int size);
        const int Count = 6; IntPtr h; readonly IntPtr[] hd = new IntPtr[Count]; readonly AutoResetEvent ev = new AutoResetEvent(false); int next; readonly int size = Marshal.SizeOf(typeof(Hdr)); static readonly int flagsAt = (int)Marshal.OffsetOf(typeof(Hdr), "Flags");
        public static List<string> Names() { var l = new List<string>(); int n = waveOutGetNumDevs(); for (int i = 0; i < n; i++) { Caps c; if (waveOutGetDevCapsW(new IntPtr(i), out c, Marshal.SizeOf(typeof(Caps))) == 0) l.Add(c.Name); } return l; }
        public WaveOut(string name)
        {
            int id = -1; if (!string.IsNullOrEmpty(name)) { id = Names().IndexOf(name); if (id < 0) throw new Exception("“" + name + "” is not connected"); }
            var f = new Fmt { Tag = 1, Ch = 2, Hz = 48000, Bytes = 192000, Align = 4, Bits = 16 }; int e = waveOutOpen(out h, new IntPtr(id), ref f, ev.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000); if (e != 0) throw new Exception("the sound output could not be opened (" + e + ")");
            for (int i = 0; i < Count; i++) { var x = new Hdr { Data = Marshal.AllocHGlobal(DjMixer.Block * 4), Len = DjMixer.Block * 4 }; hd[i] = Marshal.AllocHGlobal(size); Marshal.StructureToPtr(x, hd[i], false); waveOutPrepareHeader(h, hd[i], size); }
        }
        // False when every buffer had run out before this one came.
        public bool Write(short[] s, bool wait)
        {
            var p = hd[next]; int guard = 0; while ((Marshal.ReadInt32(p, flagsAt) & 16) != 0) { if (!wait) return false; if (!ev.WaitOne(200) && ++guard > 10) throw new Exception("the sound output stopped"); }
            bool fed = false; for (int i = 0; i < Count; i++) if ((Marshal.ReadInt32(hd[i], flagsAt) & 16) != 0) fed = true; Marshal.Copy(s, 0, Marshal.ReadIntPtr(p), s.Length); int e = waveOutWrite(h, p, size); if (e != 0) throw new Exception("the sound output was disconnected"); next = (next + 1) % Count; return fed;
        }
        public void Dispose() { if (h == IntPtr.Zero) return; waveOutReset(h); for (int i = 0; i < Count; i++) { waveOutUnprepareHeader(h, hd[i], size); Marshal.FreeHGlobal(Marshal.ReadIntPtr(hd[i])); Marshal.FreeHGlobal(hd[i]); } waveOutClose(h); h = IntPtr.Zero; ev.Dispose(); }
    }
}
