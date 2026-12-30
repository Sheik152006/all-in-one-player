// Auto DJ's own drums and effect sounds. Everything here is computed; no recordings are used.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AioPlayer
{
    public class BeatStyle
    {
        public string Name; public double Lo, Hi, Swing; public string[] Full;   // sound:pattern of 16 steps. X loud, x softer
        public static readonly BeatStyle[] All = {
            new BeatStyle { Name = "House", Lo = 112, Hi = 131, Full = new[] { "kick:X---X---X---X---", "clap:----X-------X---", "open:--x---x---x---x-", "shaker:x-xxx-xxx-xxx-xx" } },
            new BeatStyle { Name = "Techno", Lo = 131, Hi = 150, Full = new[] { "kick:X---X---X---X---", "hat:--X---X---X---X-", "rim:---x--x----x--x-", "shaker:xxxxxxxxxxxxxxxx" } },
            new BeatStyle { Name = "Hip-hop", Lo = 72, Hi = 98, Swing = 0.22, Full = new[] { "kick:X--x--X---x-----", "snare:----X-------X---", "hat:x-x-x-x-x-x-x-xx" } },
            new BeatStyle { Name = "Trap", Lo = 150, Hi = 158, Full = new[] { "kick:X------x--X-----", "snare:--------X-------", "hat:x-x-x-xxx-x-xxxx" } },
            new BeatStyle { Name = "Drum and bass", Lo = 158, Hi = 200, Full = new[] { "kick:X---------X-----", "snare:----X-------X---", "hat:x-x-x-x-x-x-x-x-", "shaker:-x-x-x-x-x-x-x-x" } },
            new BeatStyle { Name = "Reggaeton", Lo = 98, Hi = 106, Full = new[] { "kick:X---X---X---X---", "snare:---X--X----X--X-", "hat:x-x-x-x-x-x-x-x-" } },
            new BeatStyle { Name = "Bhangra", Lo = 60, Hi = 72, Swing = 0.3, Full = new[] { "kick:X--x--X-X--x--X-", "tom:--x--x-X--x--x-X", "rim:x-xx-xx-x-xx-xx-", "shaker:x-x-x-x-x-x-x-x-" } },
            new BeatStyle { Name = "Disco", Lo = 106, Hi = 112, Full = new[] { "kick:X---X---X---X---", "snare:----X-------X---", "open:--X---X---X---X-", "hat:x-x-x-x-x-x-x-x-", "cowbell:------x---x-----" } },
            new BeatStyle { Name = "Breakbeat", Full = new[] { "kick:X-X-------XX----", "snare:----X--x-x--X---", "hat:x-x-x-x-x-x-x-x-", "rim:------x-------x-" } },
            new BeatStyle { Name = "Afro", Full = new[] { "kick:X---X---X---X---", "rim:X--X--X---X-X---", "tom:------x--x----xX", "shaker:x-xxx-xxx-xxx-xx" } } };
        // The style that suits a tempo.
        public static BeatStyle For(double bpm) { while (bpm >= 200) bpm /= 2; while (bpm > 0 && bpm < 60) bpm *= 2; return All.FirstOrDefault(s => s.Hi > 0 && bpm >= s.Lo && bpm < s.Hi) ?? All[0]; }
        public static BeatStyle Named(string n) { return All.FirstOrDefault(s => s.Name == n); }
    }

    // Drums that stay on the beat of the music, or keep their own time when nothing plays.
    public sealed class BeatBox
    {
        const int Hz = DjSong.Hz; static readonly Dictionary<string, float[]> kit = new Dictionary<string, float[]>();
        public static readonly string[] Pads = { "Air horn", "Siren", "Laser", "Scratch", "Impact", "Riser", "Drum roll", "Rewind" };
        class Voice { public float[] D; public double At, Rate; public float L, R; public int Wait; }
        readonly List<Voice> voices = new List<Voice>(); double seen = double.NaN; float light, deep; int roll; readonly Random dice = new Random(5);
        public string Pick = "Auto"; public bool On, Roll, Bass; public int Layer; public double Volume = 0.7, Sfx = 0.7, Free, FreeBpm = 120, Root; public int Hits; public BeatStyle Style = BeatStyle.All[0];
        public bool Busy { get { return voices.Count > 0 || On || Layer > 0 || light > 0.001f || deep > 0.001f; } }

        // ---------- the sounds ----------
        static float[] Make(double sec, Func<double, int, double> f, double level = 1) { var d = new float[(int)(sec * Hz)]; double top = 1e-6; for (int i = 0; i < d.Length; i++) { d[i] = (float)f((double)i / Hz, i); top = Math.Max(top, Math.Abs(d[i])); } int fade = Math.Min(d.Length / 4, 480); for (int i = 0; i < d.Length; i++) d[i] *= (float)(level / top * Math.Min(1, (d.Length - 1.0 - i) / fade)); return d; }
        public static float[] Sound(string n) { lock (kit) { float[] d; if (!kit.TryGetValue(n, out d)) kit[n] = d = Draw(n); return d; } }
        public static void Warm() { foreach (var n in new[] { "kick", "snare", "clap", "hat", "open", "rim", "tom", "shaker", "cowbell", "crash", "Impact", "Riser" }) Sound(n); }
        static float[] Draw(string n)
        {
            var r = new Random(n.Length * 77 + n[0]); Func<double> noise = () => r.NextDouble() * 2 - 1; double p = 0, a = 0, b = 0, c = 0; Func<double, double> sin = x => Math.Sin(2 * Math.PI * x); Func<double, double> saw = x => 2 * (x - Math.Floor(x + 0.5)); Func<double, double, double> high = (x, k) => { a += (x - a) * k; return x - a; }; Func<double, double, double> low = (x, k) => { b += (x - b) * k; c += (b - c) * k; return c; };
            switch (n)
            {
                case "kick": return Make(0.34, (t, i) => { p += (48 + 150 * Math.Exp(-t * 38)) / Hz; return Math.Tanh(1.6 * sin(p) * Math.Exp(-t * 9)) + 0.25 * noise() * Math.Exp(-t * 400); }, 0.95);
                case "snare": return Make(0.26, (t, i) => { p += (185 + 60 * Math.Exp(-t * 60)) / Hz; return 0.6 * sin(p) * Math.Exp(-t * 26) + 0.7 * high(noise(), 0.25) * Math.Exp(-t * 17); }, 0.75);
                case "clap": return Make(0.25, (t, i) => { double e = t < 0.03 ? Math.Exp(-(t % 0.01) * 260) : Math.Exp(-(t - 0.03) * 20); return low(high(noise(), 0.12), 0.45) * e; }, 0.7);
                case "hat": return Make(0.06, (t, i) => high(noise(), 0.65) * Math.Exp(-t * 85), 0.32);
                case "open": return Make(0.28, (t, i) => high(noise(), 0.6) * Math.Exp(-t * 13), 0.34);
                case "shaker": return Make(0.08, (t, i) => high(noise(), 0.5) * Math.Min(1, t * 90) * Math.Exp(-t * 48), 0.16);
                case "rim": return Make(0.05, (t, i) => sin(t * 1720) * Math.Exp(-t * 95) + 0.5 * sin(t * 830) * Math.Exp(-t * 80), 0.38);
                case "tom": return Make(0.36, (t, i) => { p += (108 + 70 * Math.Exp(-t * 22)) / Hz; return sin(p) * Math.Exp(-t * 10) + 0.08 * noise() * Math.Exp(-t * 90); }, 0.65);
                case "cowbell": return Make(0.22, (t, i) => (Math.Sign(sin(t * 562)) + Math.Sign(sin(t * 845))) * Math.Exp(-t * 19), 0.22);
                case "crash": return Make(1.9, (t, i) => high(noise(), 0.45) * Math.Exp(-t * 2.6) * Math.Min(1, t * 400), 0.42);
                case "bass": return Make(0.42, (t, i) => Math.Tanh(1.8 * (sin(t * 55) + 0.22 * sin(t * 110))) * Math.Min(1, t * 200) * Math.Exp(-t * 4.5), 0.5);
                case "Impact": return Make(2.6, (t, i) => { p += (34 + 62 * Math.Exp(-t * 7)) / Hz; return 1.1 * sin(p) * Math.Exp(-t * 1.9) + 0.5 * low(noise(), 0.12) * Math.Exp(-t * 3.2); }, 0.85);
                case "Riser": return Make(4, (t, i) => { double u = t / 4; p += (180 + 900 * u * u) / Hz; double x = noise(); a += (x - a) * (0.02 + 0.5 * u); return ((x - a) * (0.1 + 0.9 * u) + 0.22 * saw(p) * u + 0.16 * saw(p * 1.007) * u) * (0.05 + 0.95 * u * u); }, 0.5);
                case "Air horn": return Make(1.5, (t, i) => { double e = t < 0.16 ? 1 : t < 0.21 ? 0 : t < 0.37 ? 1 : t < 0.42 ? 0 : Math.Min(1, (1.5 - t) * 5), f = 466 * (1 + 0.02 * Math.Exp(-(t % 0.21) * 60)); p += f / Hz; b += (e - b) * 0.01; return Math.Tanh(1.5 * (saw(p) + 0.8 * saw(p * 1.26) + 0.7 * saw(p * 1.498))) * b; }, 0.5);
                case "Siren": return Make(2.4, (t, i) => { p += (880 + 330 * sin(t * 1.7)) / Hz; return (sin(p) + 0.3 * sin(p * 2)) * Math.Min(1, t * 30); }, 0.38);
                case "Laser": return Make(0.5, (t, i) => { p += (160 + 3600 * Math.Exp(-t * 11)) / Hz; return Math.Tanh(2 * sin(p)) * Math.Exp(-t * 5); }, 0.42);
                case "Scratch": return Make(0.62, (t, i) => { double v = Math.Abs(sin(t * 4.1)) * (t < 0.24 ? 1 : 1.5); p += (120 + 900 * v) / Hz; return (saw(p) * 0.6 + sin(p * 2.7) * 0.3 + low(noise(), 0.35)) * Math.Pow(v / 1.5, 0.7); }, 0.55);
                case "Rewind": return Make(1.3, (t, i) => { double u = t / 1.3; p += (260 + 1500 * u * u) / Hz; double q = 1 + 0.6 * sin(t * (9 + 26 * u)); return (saw(p) * 0.35 * q + low(noise(), 0.1 + 0.5 * u) * q) * Math.Min(1, t * 20) * (1 - 0.5 * u); }, 0.5);
                default: throw new ArgumentException("There is no sound called " + n);
            }
        }

        // ---------- playing ----------
        void Add(string n, double gain, int wait = 0, double rate = 1, double pan = 0) { if (voices.Count > 40) voices.RemoveAt(0); voices.Add(new Voice { D = Sound(n), Rate = rate, L = (float)(gain * Math.Min(1, 1 - pan)), R = (float)(gain * Math.Min(1, 1 + pan)), Wait = wait }); }
        // One effect. A riser is stretched to last the given time.
        public void Shot(string n, double seconds = 0) { Hits++; if (n == "Drum roll") { roll = 16; return; } Add(n, Sfx, 0, n == "Riser" ? 4 / Math.Max(1, seconds > 0 ? seconds : 4) : 1); if (n == "Impact") Add("crash", Sfx * 0.7); }
        public void Clear() { voices.Clear(); Layer = 0; Roll = Bass = false; roll = 0; light = deep = 0; seen = double.NaN; }

        // Adds the next block. at: beats since the start of a phrase; per: beats per sample.
        public void Render(float[] l, float[] r, int n, double at, double per)
        {
            if (!Busy && roll == 0) { seen = double.NaN; return; } if (per > 0 && (On || Layer > 0 || Roll || roll > 0 || light > 0.001f)) Steps(n, at, per); else seen = double.NaN;
            for (int k = voices.Count - 1; k >= 0; k--)
            {
                var v = voices[k]; int i = 0; if (v.Wait > 0) { i = Math.Min(n, v.Wait); v.Wait -= i; } var d = v.D; double p = v.At, q = v.Rate; int end = d.Length - 2;
                if (q == 1) { int j = (int)p; for (; i < n && j <= end; i++, j++) { l[i] += d[j] * v.L; r[i] += d[j] * v.R; } p = j; } else for (; i < n && p < end; i++, p += q) { int j = (int)p; float f = (float)(p - j), x = d[j] + (d[j + 1] - d[j]) * f; l[i] += x * v.L; r[i] += x * v.R; } v.At = p; if (p >= end) voices.RemoveAt(k);
            }
        }
        void Steps(int n, double at, double per)
        {
            double end = at + n * per, from = !double.IsNaN(seen) && Math.Abs(seen - at) < 0.04 ? seen : at; seen = end; var s = Pick == "Auto" ? BeatStyle.For(per * Hz * 60) : BeatStyle.Named(Pick) ?? BeatStyle.All[0]; Style = s; int want = On ? 2 : Layer; light += ((want > 0 ? 1 : 0) - light) * 0.12f; deep += ((want > 1 ? 1 : 0) - deep) * 0.25f; if (light < 0.002f) light = 0;
            for (int k = (int)Math.Floor(from * 4) - 1; k <= (int)Math.Floor(end * 4) + 1; k++)
            {
                double t = (k + ((k & 1) != 0 ? s.Swing : 0)) / 4.0; if (t < from || t >= end) continue; int wait = Math.Max(0, (int)((t - at) / per)), step = k & 15, bar = (k >> 4) & 3; double v = Volume;
                bool fill = bar == 3 && step >= 12 && want > 0; double human = 0.92 + 0.08 * dice.NextDouble();
                if (roll > 0) { Add("snare", v * (0.35 + 0.04 * (16 - roll)), wait, 1 + (16 - roll) * 0.01); roll--; }
                else if (Roll) { double b16 = (k & 31) / 4.0; if (b16 >= 6 || (k & 1) == 0 && b16 >= 4 || (k & 3) == 0) { Add("snare", v * (0.25 + 0.07 * b16), wait, 1 + b16 * 0.02); Hits++; } }
                if (light == 0 && want == 0) continue; Hits++;
                foreach (var line in s.Full)
                {
                    int c = line.IndexOf(':'); char h = line[c + 1 + step]; if (h == '-') continue; string snd = line.Substring(0, c); bool heavy = snd == "kick" || snd == "snare" || snd == "clap" && deep > 0.5f; if (snd == "clap" && deep < 0.5f && step == 4) continue; if (fill && snd != "kick") continue; double g = v * (h == 'X' ? 1 : 0.62) * human * (heavy ? deep : light); if (g < 0.01) continue;
                    Add(snd, g, wait, 1, snd == "hat" ? 0.2 : snd == "shaker" ? -0.35 : snd == "rim" ? 0.3 : snd == "tom" ? -0.15 : 0);
                }
                if (fill) Add(step < 14 ? "snare" : "tom", v * light * (0.4 + 0.1 * (step - 12)), wait, step == 15 ? 0.8 : 1);
                if (Bass && Root > 0 && deep > 0.5f && (step == 2 || step == 6 || step == 10 || step == 13 || step == 14)) Add("bass", v * 0.9, wait, Root / 55 * (step == 13 ? 1.5 : 1));
            }
        }
        static readonly string[] Notes = { "C", "D♭", "D", "E♭", "E", "F", "G♭", "G", "A♭", "A", "B♭", "B" };
        // The low note a key is built on, or 0.
        public static double RootOf(string key) { if (string.IsNullOrEmpty(key)) return 0; var w = key.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); int i = w.Length > 1 ? Array.IndexOf(Notes, w[1]) : -1; if (i < 0) return 0; double f = 32.703 * Math.Pow(2, i / 12.0); return f < 41 ? f * 2 : f; }
    }
}
