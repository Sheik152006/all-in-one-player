// The photo editor's image engine: pixel buffers, layers, colour adjustments, filters and the renderer.
// Nothing here touches the screen, so the editor window and the PowerShell command share it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace AioPlayer
{
    // Pixels with half-size copies for quick zoomed-out drawing. Ch 4 is premultiplied BGRA, Ch 1 is a mask.
    public unsafe class Pix
    {
        public readonly int W, H, Ch; public readonly List<byte[]> L = new List<byte[]>(); public readonly List<int> LW = new List<int>(), LH = new List<int>();
        public Pix(int w, int h, int ch, byte[] data = null)
        {
            W = Math.Max(1, w); H = Math.Max(1, h); Ch = ch; int a = W, b = H; L.Add(data ?? new byte[(long)W * H * ch]); LW.Add(a); LH.Add(b);
            while (Math.Max(a, b) > 64 && L.Count < 8) { a = (a + 1) / 2; b = (b + 1) / 2; L.Add(new byte[(long)a * b * ch]); LW.Add(a); LH.Add(b); }
            if (data != null) Mips(new Int32Rect(0, 0, W, H));
        }
        public byte[] D { get { return L[0]; } } public int Ver;
        // Old pixels that only undo needs can wait on disk.
        public long At = -1; public bool Away { get { return L[0] == null; } }
        public void Leave(long at) { At = at; for (int i = 0; i < L.Count; i++) L[i] = null; }
        public void Back(Scratch f) { if (!Away) return; L[0] = f.Read(At, (int)((long)W * H * Ch)); for (int i = 1; i < L.Count; i++) L[i] = new byte[(long)LW[i] * LH[i] * Ch]; Mips(new Int32Rect(0, 0, W, H)); At = -1; }
        public long Bytes { get { return (long)W * H * Ch * 4 / 3; } }
        public Pix Copy() { return new Pix(W, H, Ch, (byte[])D.Clone()); }
        public void Mips(Int32Rect r)
        {
            Ver++; int x0 = Math.Max(0, r.X), y0 = Math.Max(0, r.Y), x1 = Math.Min(W, r.X + r.Width), y1 = Math.Min(H, r.Y + r.Height); if (x1 <= x0 || y1 <= y0) return;
            for (int l = 1; l < L.Count; l++)
            {
                x0 >>= 1; y0 >>= 1; x1 = Math.Min(LW[l], (x1 + 1) / 2); y1 = Math.Min(LH[l], (y1 + 1) / 2); int pw = LW[l - 1], ph = LH[l - 1], w = LW[l], ch = Ch, ax = x0, bx = x1; byte[] sa = L[l - 1], da = L[l];
                Par.Rows(y0, y1, (a, b) =>
                {
                    fixed (byte* s0 = sa, d0 = da) for (int y = a; y < b; y++)
                    {
                        byte* s = s0 + (long)(y * 2) * pw * ch, t = s0 + (long)Math.Min(ph - 1, y * 2 + 1) * pw * ch, d = d0 + ((long)y * w + ax) * ch;
                        for (int x = ax; x < bx; x++) { int i = x * 2 * ch, j = Math.Min(pw - 1, x * 2 + 1) * ch; for (int c = 0; c < ch; c++) *d++ = (byte)((s[i + c] + s[j + c] + t[i + c] + t[j + c] + 2) >> 2); }
                    }
                });
            }
        }
    }

    // A temporary file that Windows deletes by itself when it is closed.
    public class Scratch : IDisposable
    {
        readonly string path; System.IO.FileStream f; readonly long max; public long Used; public Scratch(string p) { path = p; try { max = Math.Min(4L << 30, new System.IO.DriveInfo(System.IO.Path.GetPathRoot(p)).AvailableFreeSpace / 4); } catch { max = 1L << 30; } }
        bool shut;   // a full disk, or an editor that is closing, only means that this step stays in memory
        public long Write(byte[] d) { lock (this) { if (shut || Used + d.Length > max) return -1; try { return Put(d); } catch (System.IO.IOException) { return -1; } catch (UnauthorizedAccessException) { return -1; } } }
        long Put(byte[] d) { { if (f == null) f = new System.IO.FileStream(path, System.IO.FileMode.Create, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None, 1 << 16, System.IO.FileOptions.DeleteOnClose); long at = Used; f.Position = at; f.Write(d, 0, d.Length); Used += d.Length; return at; } }
        public byte[] Read(long at, int n) { lock (this) { var d = new byte[n]; f.Position = at; int g = 0; while (g < n) { int k = f.Read(d, g, n - g); if (k == 0) throw new System.IO.EndOfStreamException(); g += k; } return d; } }
        public void Dispose() { lock (this) { shut = true; if (f != null) try { f.Dispose(); } catch (System.IO.IOException) { } f = null; } }
    }

    public static class Par
    {
        // Runs rows in bands on every core but one, so that the rest of the PC stays quick to answer.
        static readonly ParallelOptions room = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };
        public static void Rows(int y0, int y1, Action<int, int> f)
        {
            int n = y1 - y0; if (n <= 0) return; if (n < 24) { f(y0, y1); return; } int k = Math.Min(n / 8, Environment.ProcessorCount * 3);
            Parallel.For(0, k, room, i => f(y0 + (int)((long)n * i / k), y0 + (int)((long)n * (i + 1) / k)));
        }
    }
    // Large work buffers are used again rather than created for every frame.
    public static class Pool
    {
        static readonly List<float[]> free = new List<float[]>();
        public static float[] Get(long n) { lock (free) { int b = -1; for (int i = 0; i < free.Count; i++) if (free[i].Length >= n && free[i].Length < n * 3 + 100000 && (b < 0 || free[i].Length < free[b].Length)) b = i; if (b >= 0) { var r = free[b]; free.RemoveAt(b); return r; } } return new float[n]; }
        public static void Put(params float[][] a) { lock (free) foreach (var x in a) if (x != null) { if (free.Count > 14) free.RemoveAt(0); free.Add(x); } }
        public static void Clear() { lock (free) free.Clear(); }
    }

    public class TextInfo { public string Text = "Text", Font = "Segoe UI", Color = "#FFFFFF", LineColor = "#000000", Align = "left"; public double Size = 100, Line = 0, Bend = 0; public bool Bold, Italic, Shadow; public TextInfo Copy() { return (TextInfo)MemberwiseClone(); } }
    public class ShapeInfo { public string Kind = "rect", Fill = "#F2A93B", Color = "#000000"; public double W = 100, H = 100, Line = 0, Round = 0, Deep = 0.45; public int Points = 5; public bool FlipY; public ShapeInfo Copy() { return (ShapeInfo)MemberwiseClone(); } }

    // One set of adjustments ("light") or one filter. All values live in V; anything missing is at its default.
    public class Adjust
    {
        public string Type = "light"; public Lut L; public Dictionary<string, double> V = new Dictionary<string, double>(); public Dictionary<string, List<Point>> Curves = new Dictionary<string, List<Point>>();
        public double this[string k] { get { double v; return V.TryGetValue(k, out v) ? v : Default(Type, k); } set { V[k] = value; } }
        public Adjust Copy() { var a = new Adjust { Type = Type, L = L, V = new Dictionary<string, double>(V) }; foreach (var c in Curves) a.Curves[c.Key] = c.Value.ToList(); return a; }
        public class Param { public string Key, Label; public string[] Of; public double Min, Max, Step, Def; public Param(string k, string l, double a, double b, double s, double d) { Key = k; Label = l; Min = a; Max = b; Step = s; Def = d; } }
        static Param P(string k, string l, double a, double b, double s, double d) { return new Param(k, l, a, b, s, d); }
        public static readonly string[] Bands = { "Red", "Orange", "Yellow", "Green", "Aqua", "Blue", "Purple", "Pink" }; public static readonly float[] Hues = { 0, 30, 60, 120, 180, 240, 280, 325 };
        public static readonly Dictionary<string, Param[]> Defs = Make();
        public static readonly Dictionary<string, string> Names = new Dictionary<string, string> { {"light","Adjustments"},{"lut","LUT"},{"blur","Blur"},{"motion","Motion blur"},{"tilt","Tilt-shift blur"},{"glow","Soft glow"},{"pixelate","Pixelate"},{"noise","Add noise"},{"posterize","Posterize"},{"threshold","Black or white"},{"invert","Invert colours"},{"duotone","Two colours"},{"edges","Outlines"},{"emboss","Emboss"} };
        static Adjust() { More.Fill(Names); }
        static Dictionary<string, Param[]> Make()
        {
            var light = new List<Param> { P("exposure","Exposure",-4,4,0.05,0), P("contrast","Contrast",-100,100,1,0), P("highlights","Highlights",-100,100,1,0), P("shadows","Shadows",-100,100,1,0), P("whites","Whites",-100,100,1,0), P("blacks","Blacks",-100,100,1,0),
                P("temp","Temperature",-100,100,1,0), P("tint","Tint",-100,100,1,0), P("vibrance","Vibrance",-100,100,1,0), P("saturation","Saturation",-100,100,1,0),
                P("clarity","Clarity",-100,100,1,0), P("dehaze","Remove haze",-100,100,1,0), P("sharpen","Sharpen",0,150,1,0), P("radius","Sharpen radius",0.5,4,0.1,1), P("denoise","Reduce noise",0,100,1,0), P("vignette","Dark or light edges",-100,100,1,0), P("grain","Film grain",0,100,1,0),
                P("bw","Black and white",0,1,1,0), P("shadowHue","Shadow colour",0,360,1,220), P("shadowSat","Shadow strength",0,100,1,0), P("highHue","Highlight colour",0,360,1,45), P("highSat","Highlight strength",0,100,1,0) };
            foreach (var b in Bands) { light.Add(P("hue" + b, "Hue", -100, 100, 1, 0)); light.Add(P("sat" + b, "Saturation", -100, 100, 1, 0)); light.Add(P("lum" + b, "Brightness", -100, 100, 1, 0)); }
            var all = new Dictionary<string, Param[]> { {"light", light.ToArray()}, {"lut", new[]{ P("amount","LUT strength",0,100,1,100) }}, {"blur", new[]{ P("size","Size",0,200,1,12) }}, {"motion", new[]{ P("size","Length",1,300,1,40), P("angle","Angle",-90,90,1,0) }},
                {"tilt", new[]{ P("size","Blur",0,120,1,25), P("pos","Position",0,100,1,55), P("width","Sharp area",2,100,1,25), P("angle","Angle",-90,90,1,0) }}, {"glow", new[]{ P("size","Size",1,200,1,30), P("amount","Strength",0,100,1,50) }},
                {"pixelate", new[]{ P("size","Block size",2,200,1,24) }}, {"noise", new[]{ P("amount","Strength",0,100,1,25), P("mono","Grey only",0,1,1,1) }}, {"posterize", new[]{ P("levels","Colour steps",2,24,1,6) }}, {"threshold", new[]{ P("level","Level",1,99,1,50) }}, {"invert", new Param[0]},
                {"duotone", new[]{ P("hue1","Dark colour",0,360,1,230), P("hue2","Light colour",0,360,1,40), P("sat","Colour strength",0,100,1,70) }}, {"edges", new[]{ P("amount","Strength",1,100,1,50), P("dark","Dark background",0,1,1,0) }}, {"emboss", new[]{ P("amount","Strength",1,100,1,50), P("size","Size",1,20,1,2) }} }; More.Fill(all); return all;
        }
        public static IEnumerable<string> Filters { get { return Defs.Keys.Where(k => k != "light" && k != "lut"); } }
        static double Default(string type, string k) { foreach (var p in Defs[type]) if (p.Key == k) return p.Def; throw new ArgumentException("There is no setting called '" + k + "' in " + type); }
        public static Param Find(string type, string k) { Param[] l; return Defs.TryGetValue(type, out l) ? l.FirstOrDefault(x => string.Equals(x.Key, k, StringComparison.OrdinalIgnoreCase)) : null; }
        public bool Plain { get { return Type == "light" && Curves.Count == 0 && Defs["light"].All(p => this[p.Key] == p.Def || p.Key == "radius" || p.Key.EndsWith("Hue")); } }

        public static readonly Dictionary<string, string> Looks = new Dictionary<string, string> {
            {"Vivid","contrast=15 vibrance=45 saturation=8 clarity=18 shadows=12"}, {"Warm","temp=28 tint=4 vibrance=15 shadows=10 highSat=12 highHue=42"}, {"Cool","temp=-26 contrast=8 vibrance=10 shadowSat=12 shadowHue=215"}, {"Golden hour","temp=34 tint=14 exposure=0.1 highlights=-20 shadows=18 vibrance=25 highSat=22 highHue=38 shadowSat=8 shadowHue=20"},
            {"Portrait","shadows=18 highlights=-12 temp=8 clarity=-14 vibrance=12 satRed=-6 lumOrange=10"}, {"Landscape","clarity=28 dehaze=18 vibrance=30 highlights=-28 shadows=22 satGreen=10 satBlue=14 sharpen=30"}, {"Film","contrast=-8 blacks=30 highlights=-18 saturation=-12 shadowSat=14 shadowHue=190 highSat=12 highHue=48 grain=22"}, {"Faded","contrast=-22 blacks=48 saturation=-22 exposure=0.12"},
            {"Teal and orange","shadowSat=28 shadowHue=195 highSat=24 highHue=32 contrast=14 vibrance=12"}, {"Night","exposure=0.45 shadows=38 blacks=-10 denoise=35 temp=-10 dehaze=10"}, {"Black and white","bw=1 contrast=18 clarity=14"}, {"Dramatic B&W","bw=1 contrast=45 clarity=42 blacks=-22 vignette=-35 grain=14"}, {"Sepia","bw=1 shadowSat=30 shadowHue=32 highSat=26 highHue=42 contrast=6"} };
        public void Look(string name)
        {
            var k = Looks.Keys.FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)); if (k == null) throw new ArgumentException("There is no look called '" + name + "'. Looks: " + string.Join(", ", Looks.Keys)); V.Clear(); Curves.Clear();
            foreach (var p in Looks[k].Split(' ')) { var x = p.Split('='); V[x[0]] = double.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture); }
        }

        // Smooth curve through the points that never overshoots them.
        public static float[] CurveTable(List<Point> pts, int n)
        {
            var t = new float[n + 1]; var p = (pts ?? new List<Point>()).OrderBy(x => x.X).ToList(); if (p.Count < 2) { for (int i = 0; i <= n; i++) t[i] = (float)i / n; return t; }
            int m = p.Count; var d = new double[m]; var s = new double[m]; for (int i = 0; i < m - 1; i++) d[i] = (p[i + 1].Y - p[i].Y) / Math.Max(1e-6, p[i + 1].X - p[i].X);
            s[0] = d[0]; s[m - 1] = d[m - 2]; for (int i = 1; i < m - 1; i++) s[i] = d[i - 1] * d[i] <= 0 ? 0 : 2 / (1 / d[i - 1] + 1 / d[i]);
            for (int i = 0, k = 0; i <= n; i++)
            {
                double x = (double)i / n; if (x <= p[0].X) { t[i] = (float)p[0].Y; continue; } if (x >= p[m - 1].X) { t[i] = (float)p[m - 1].Y; continue; }
                while (k < m - 2 && x > p[k + 1].X) k++; double h = Math.Max(1e-6, p[k + 1].X - p[k].X), u = (x - p[k].X) / h, u2 = u * u, u3 = u2 * u;
                t[i] = (float)Math.Max(0, Math.Min(1, (2 * u3 - 3 * u2 + 1) * p[k].Y + (u3 - 2 * u2 + u) * h * s[k] + (3 * u2 - 2 * u3) * p[k + 1].Y + (u3 - u2) * h * s[k + 1]));
            }
            return t;
        }
    }

    public class Layer
    {
        static int ids; public int Id = ++ids; public string Name = "Layer", Kind = "pixels"; public bool Visible = true, Locked, MaskOn = true; public double Opacity = 1; public int Blend;
        public int X, Y; public Pix P, Mask; public Adjust A; public TextInfo T; public ShapeInfo Sh; public Fx Fx; public bool Clip; public string Group;
        // The part of the pixels that has something in it, remembered until the pixels change.
        Pix boxOf; Int32Rect box; int boxV; public Int32Rect Box() { if (P == null) return new Int32Rect(); if (boxOf != P || boxV != P.Ver) { box = Doc.Bounds(P); boxOf = P; boxV = P.Ver; } return box; }
        public Pix Src; public double CX, CY, SX = 1, SY = 1, Angle;   // a layer that was scaled or turned keeps its first pixels, so quality is not lost step by step
        public bool Placed { get { return T != null || Sh != null || Src != null; } }
        public Layer Copy() { var l = (Layer)MemberwiseClone(); if (A != null) l.A = A.Copy(); if (T != null) l.T = T.Copy(); if (Sh != null) l.Sh = Sh.Copy(); if (Fx != null) l.Fx = Fx.Copy(); return l; }
        public void NewId() { Id = ++ids; }
    }
    public class State
    {
        public int W, H, Active; public List<Layer> Layers = new List<Layer>(); public Pix Sel; public Dictionary<string, GroupInfo> Groups = new Dictionary<string, GroupInfo>(); public Dictionary<string, Pix> Sels = new Dictionary<string, Pix>();
        public State Copy() { return new State { W = W, H = H, Active = Active, Sel = Sel, Layers = Layers.Select(l => l.Copy()).ToList(), Groups = Groups.ToDictionary(g => g.Key, g => g.Value.Copy()), Sels = new Dictionary<string, Pix>(Sels) }; }
        public Layer Now { get { return Active >= 0 && Active < Layers.Count ? Layers[Active] : null; } }
    }

    public static class Blends
    {
        public static readonly string[] Names = { "Normal", "Darken", "Multiply", "Colour burn", "Lighten", "Screen", "Colour dodge", "Add", "Overlay", "Soft light", "Hard light", "Difference", "Subtract", "Divide", "Hue", "Saturation", "Colour", "Luminosity",
            "Linear burn", "Vivid light", "Linear light", "Pin light", "Hard mix", "Exclusion", "Grain extract", "Grain merge", "Darker colour", "Lighter colour", "Dissolve" }; public const int Dissolve = 28;
        public static float One(int m, float b, float s)
        {
            switch (m)
            {
                case 1: return Math.Min(b, s); case 2: return b * s; case 3: return b >= 1 ? 1 : s <= 0 ? 0 : Math.Max(0, 1 - (1 - b) / s); case 4: return Math.Max(b, s); case 5: return b + s - b * s; case 6: return b <= 0 ? 0 : s >= 1 ? 1 : Math.Min(1, b / (1 - s)); case 7: return Math.Min(1, b + s);
                case 8: return b < 0.5f ? 2 * b * s : 1 - 2 * (1 - b) * (1 - s); case 9: if (s <= 0.5f) return b - (1 - 2 * s) * b * (1 - b); return b + (2 * s - 1) * ((b <= 0.25f ? ((16 * b - 12) * b + 4) * b : (float)Math.Sqrt(b)) - b); case 10: return s < 0.5f ? 2 * b * s : 1 - 2 * (1 - b) * (1 - s);
                case 11: return Math.Abs(b - s); case 12: return Math.Max(0, b - s); case 13: return s <= 0 ? 1 : Math.Min(1, b / s);
                case 18: return Math.Max(0, b + s - 1); case 19: return s <= 0.5f ? One(3, b, 2 * s) : One(6, b, 2 * s - 1); case 20: return Math.Max(0, Math.Min(1, b + 2 * s - 1)); case 21: return s < 0.5f ? Math.Min(b, 2 * s) : Math.Max(b, 2 * s - 1); case 22: return b + s >= 1 ? 1 : 0; case 23: return b + s - 2 * b * s; case 24: return Math.Max(0, Math.Min(1, b - s + 0.5f)); case 25: return Math.Max(0, Math.Min(1, b + s - 0.5f)); default: return s;
            }
        }
        static float Lum(float r, float g, float b) { return 0.3f * r + 0.59f * g + 0.11f * b; }
        static void SetLum(ref float r, ref float g, ref float b, float l)
        {
            float d = l - Lum(r, g, b); r += d; g += d; b += d; float n = Math.Min(r, Math.Min(g, b)), x = Math.Max(r, Math.Max(g, b));
            if (n < 0) { float k = l / (l - n); r = l + (r - l) * k; g = l + (g - l) * k; b = l + (b - l) * k; } if (x > 1) { float k = (1 - l) / (x - l); r = l + (r - l) * k; g = l + (g - l) * k; b = l + (b - l) * k; }
        }
        static void SetSat(ref float r, ref float g, ref float b, float s) { float n = Math.Min(r, Math.Min(g, b)), x = Math.Max(r, Math.Max(g, b)), k = x > n ? s / (x - n) : 0; r = (r - n) * k; g = (g - n) * k; b = (b - n) * k; }
        // b: what is below (changed to the result), s: the layer.
        public static void All(int m, ref float br, ref float bg, ref float bb, float sr, float sg, float sb)
        {
            if (m == 26 || m == 27) { if (Lum(sr, sg, sb) < Lum(br, bg, bb) == (m == 26)) { br = sr; bg = sg; bb = sb; } return; } if (m < 14 || m >= 18) { br = One(m, br, sr); bg = One(m, bg, sg); bb = One(m, bb, sb); return; }
            float l = Lum(br, bg, bb), sat = Math.Max(br, Math.Max(bg, bb)) - Math.Min(br, Math.Min(bg, bb)), r = sr, g = sg, b = sb;
            if (m == 14) { SetSat(ref r, ref g, ref b, sat); SetLum(ref r, ref g, ref b, l); } else if (m == 15) { float ss = Math.Max(sr, Math.Max(sg, sb)) - Math.Min(sr, Math.Min(sg, sb)); r = br; g = bg; b = bb; SetSat(ref r, ref g, ref b, ss); SetLum(ref r, ref g, ref b, l); }
            else if (m == 16) SetLum(ref r, ref g, ref b, l); else { l = Lum(sr, sg, sb); r = br; g = bg; b = bb; SetLum(ref r, ref g, ref b, l); }
            br = r; bg = g; bb = b;
        }
    }

    public static unsafe partial class Render
    {
        // ---------- blurs on interleaved float planes ----------
        static void BoxH(float[] s, float[] d, int w, int h, int ch, int r)
        {
            Par.Rows(0, h, (a, b) => { fixed (float* s0 = s, d0 = d) for (int y = a; y < b; y++) for (int c = 0; c < ch; c++)
            {
                float* p = s0 + (long)y * w * ch + c, q = d0 + (long)y * w * ch + c; float k = 1f / (2 * r + 1), sum = p[0] * (r + 1); for (int i = 1; i <= r; i++) sum += p[Math.Min(w - 1, i) * ch];
                for (int x = 0; x < w; x++) { q[x * ch] = sum * k; sum += p[Math.Min(w - 1, x + r + 1) * ch] - p[Math.Max(0, x - r) * ch]; }
            } });
        }
        static void BoxV(float[] s, float[] d, int w, int h, int ch, int r)
        {
            int n = w * ch, parts = Math.Max(1, Math.Min(Environment.ProcessorCount * 2, n / 64));
            Parallel.For(0, parts, i =>
            {
                int a = (int)((long)n * i / parts), b = (int)((long)n * (i + 1) / parts), m = b - a; var sum = new float[m]; float k = 1f / (2 * r + 1);
                fixed (float* s0 = s, d0 = d, t = sum)
                {
                    for (int x = 0; x < m; x++) t[x] = s0[a + x] * (r + 1); for (int j = 1; j <= r; j++) { float* p = s0 + (long)Math.Min(h - 1, j) * n + a; for (int x = 0; x < m; x++) t[x] += p[x]; }
                    for (int y = 0; y < h; y++) { float* q = d0 + (long)y * n + a, u = s0 + (long)Math.Min(h - 1, y + r + 1) * n + a, v = s0 + (long)Math.Max(0, y - r) * n + a; for (int x = 0; x < m; x++) { q[x] = t[x] * k; t[x] += u[x] - v[x]; } }
                }
            });
        }
        public static void Box(float[] a, int w, int h, int ch, int r) { if (r < 1) return; var t = Pool.Get((long)w * h * ch); BoxH(a, t, w, h, ch, r); BoxV(t, a, w, h, ch, r); Pool.Put(t); }
        public static void Gauss(float[] a, int w, int h, int ch, double sigma)
        {
            if (sigma < 0.3) return; if (sigma >= 2.5) { int r = (int)Math.Round((Math.Sqrt(4 * sigma * sigma + 1) - 1) / 2); for (int i = 0; i < 3; i++) Box(a, w, h, ch, Math.Max(1, r)); return; }
            int n = (int)Math.Ceiling(sigma * 3); var k = new float[n + 1]; float sum = 0; for (int i = 0; i <= n; i++) { k[i] = (float)Math.Exp(-i * i / (2 * sigma * sigma)); sum += i == 0 ? k[i] : 2 * k[i]; } for (int i = 0; i <= n; i++) k[i] /= sum;
            var t = Pool.Get((long)w * h * ch); int st = w * ch;
            Par.Rows(0, h, (y0, y1) => { fixed (float* s = a, d = t) for (int y = y0; y < y1; y++) { float* p = s + (long)y * st, q = d + (long)y * st; for (int x = 0; x < w; x++) for (int c = 0; c < ch; c++) { float v = p[x * ch + c] * k[0]; for (int i = 1; i <= n; i++) v += (p[Math.Max(0, x - i) * ch + c] + p[Math.Min(w - 1, x + i) * ch + c]) * k[i]; q[x * ch + c] = v; } } });
            Par.Rows(0, h, (y0, y1) => { fixed (float* s = t, d = a) for (int y = y0; y < y1; y++) { float* q = d + (long)y * st, p = s + (long)y * st; for (int x = 0; x < st; x++) q[x] = p[x] * k[0]; for (int i = 1; i <= n; i++) { float* u = s + (long)Math.Max(0, y - i) * st, v = s + (long)Math.Min(h - 1, y + i) * st; float f = k[i]; for (int x = 0; x < st; x++) q[x] += (u[x] + v[x]) * f; } } });
            Pool.Put(t);
        }
        // Smooths while keeping strong edges, which avoids halos around dark and bright areas.
        static void Guided(float[] a, int w, int h, int r, float eps)
        {
            long n = (long)w * h; var m = Pool.Get(n); var c = Pool.Get(n);
            Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) { m[i] = a[i]; c[i] = a[i] * a[i]; } }); Box(m, w, h, 1, r); Box(c, w, h, 1, r);
            Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) { float v = Math.Max(0, c[i] - m[i] * m[i]), k = v / (v + eps); c[i] = k; m[i] = m[i] * (1 - k); } }); Box(m, w, h, 1, r); Box(c, w, h, 1, r);
            Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) a[i] = c[i] * a[i] + m[i]; }); Pool.Put(m, c);
        }

        // ---------- colour helpers ----------
        const int N = 4096; static readonly float[] lin = Lin(); static float[] Lin() { var t = new float[N + 1]; for (int i = 0; i <= N; i++) { double v = (double)i / N; t[i] = (float)(v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4)); } return t; }
        static double Gam(double v) { return v <= 0 ? 0 : v >= 1 ? 1 : v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; }
        static float Clamp(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static void Hsl(float r, float g, float b, out float h, out float s, out float l)
        {
            float x = Math.Max(r, Math.Max(g, b)), n = Math.Min(r, Math.Min(g, b)), d = x - n; l = (x + n) / 2; h = s = 0; if (d < 1e-6f) return; s = l > 0.5f ? d / (2 - x - n) : d / (x + n);
            h = x == r ? (g - b) / d + (g < b ? 6 : 0) : x == g ? (b - r) / d + 2 : (r - g) / d + 4; h *= 60;
        }
        static float HueC(float p, float q, float t) { if (t < 0) t += 360; if (t >= 360) t -= 360; return t < 60 ? p + (q - p) * t / 60 : t < 180 ? q : t < 240 ? p + (q - p) * (240 - t) / 60 : p; }
        public static void Rgb(float h, float s, float l, out float r, out float g, out float b) { if (s <= 0) { r = g = b = l; return; } float q = l < 0.5f ? l * (1 + s) : l + s - l * s, p = 2 * l - q; r = HueC(p, q, h + 120); g = HueC(p, q, h); b = HueC(p, q, h - 120); }
        static float Hash(int x, int y, int k) { unchecked { uint n = (uint)(x * 374761393 + y * 668265263 + k * 1274126177); n = (n ^ (n >> 13)) * 1274126177; n ^= n >> 16; return (n & 0xffffff) / 16777216f * 2 - 1; } }

        // ---------- how far outside the drawn area an adjustment has to look, in full-size pixels ----------
        static int BaseR(State d) { return Math.Max(6, Math.Min(d.W, d.H) / 60); }
        static double Pad(State d, Adjust a)
        {
            switch (a.Type) { case "light": return (a["shadows"] != 0 || a["highlights"] != 0 || a["clarity"] != 0 || a["dehaze"] != 0 ? BaseR(d) * 2.2 : 0) + (a["sharpen"] > 0 ? 14 : 0) + (a["denoise"] > 0 ? 30 : 0); case "blur": case "tilt": case "glow": return a["size"] * 1.6 + 2; case "motion": return a["size"] / 2 + 2; case "pixelate": return a["size"] + 1; case "edges": return 4; case "emboss": return a["size"] + 2; default: return More.Pad(d, a); }
        }

        // Draws part of the picture at 1/2^l size. r is in that size's pixels. Returns premultiplied BGRA bytes.
        public static byte[] Bytes(State d, int l, Int32Rect r, bool marks = false, Func<Layer, bool> only = null)
        {
            Int32Rect o; var c = Compose(d, l, r, out o, only); var b = new byte[(long)r.Width * r.Height * 4]; int w = r.Width;
            Par.Rows(0, r.Height, (y0, y1) => { fixed (float* s0 = c) fixed (byte* d0 = b) for (int y = y0; y < y1; y++) { float* s = s0 + ((long)(y + r.Y - o.Y) * o.Width + r.X - o.X) * 4; byte* q = d0 + (long)y * w * 4; for (int x = 0; x < w; x++, s += 4, q += 4) { q[2] = B8(s[0]); q[1] = B8(s[1]); q[0] = B8(s[2]); byte a = q[3] = B8(s[3]); if (a < 255) { if (q[0] > a) q[0] = a; if (q[1] > a) q[1] = a; if (q[2] > a) q[2] = a; } } } });   // rounding must not leave a colour stronger than its alpha
            Pool.Put(c); if (marks && d.Sel != null) Marks(d, l, r, b); return b;
        }
        static byte B8(float v) { return v <= 0 ? (byte)0 : v >= 1 ? (byte)255 : (byte)(v * 255 + 0.5f); }
        // A black and white dashed line around the selection.
        static void Marks(State d, int l, Int32Rect r, byte[] b)
        {
            int w = r.Width, h = r.Height; var m = new byte[(long)w * h]; Sample1(d.Sel, l, r, m);
            Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { long i = (long)y * w + x; bool on = m[i] >= 128; if (x + 1 < w && (m[i + 1] >= 128) != on || y + 1 < h && (m[i + w] >= 128) != on || on && (x == 0 && r.X == 0 || y == 0 && r.Y == 0 || x == w - 1 && r.X + w >= Size(d.W, l) || y == h - 1 && r.Y + h >= Size(d.H, l))) { byte v = ((x + r.X + y + r.Y) & 7) < 4 ? (byte)255 : (byte)0; b[i * 4] = b[i * 4 + 1] = b[i * 4 + 2] = v; b[i * 4 + 3] = 255; } } });
        }
        static void Sample1(Pix p, int l, Int32Rect r, byte[] m)
        {
            int k = Math.Min(l, p.L.Count - 1), sh = l - k, pw = p.LW[k], ph = p.LH[k]; var s = p.L[k];
            Par.Rows(0, r.Height, (y0, y1) => { for (int y = y0; y < y1; y++) { long row = (long)Math.Min(ph - 1, (y + r.Y) << sh) * pw, q = (long)y * r.Width; for (int x = 0; x < r.Width; x++) m[q + x] = s[row + Math.Min(pw - 1, (x + r.X) << sh)]; } });
        }
        public static int Size(int n, int l) { return Math.Max(1, (n + (1 << l) - 1) >> l); }

        static float[] Compose(State d, int l, Int32Rect r, out Int32Rect o, Func<Layer, bool> only)
        {
            double pad = 0; foreach (var y in d.Layers) if (y.Visible && y.Opacity > 0 && (only == null || only(y))) { if (y.A != null) pad += Pad(d, y.A); else if (y.Fx != null && y.Fx.Any) pad += y.Fx.Pad; } int p = pad == 0 ? 0 : (int)Math.Ceiling(pad / (1 << l)) + 2;
            int x0 = Math.Max(0, r.X - p), y0 = Math.Max(0, r.Y - p), x1 = Math.Min(Size(d.W, l), r.X + r.Width + p), y1 = Math.Min(Size(d.H, l), r.Y + r.Height + p); x1 = Math.Max(x1, r.X + r.Width); y1 = Math.Max(y1, r.Y + r.Height); o = new Int32Rect(x0, y0, x1 - x0, y1 - y0); var oo = o;
            var c = Pool.Get((long)o.Width * o.Height * 4); Array.Clear(c, 0, o.Width * o.Height * 4);
            Stack(d, 0, d.Layers.Count, l, oo, c, only, false);
            return c;
        }

        static void Over(Layer y, int l, Int32Rect o, float[] c)
        {
            var p = y.P; int k = Math.Min(l, p.L.Count - 1), pw = p.LW[k], ph = p.LH[k]; var data = p.L[k]; var mask = y.MaskOn ? y.Mask : null; double inv = 1.0 / (1 << k), full = 1 << l; int mk = mask == null ? 0 : Math.Min(l, mask.L.Count - 1), msh = l - mk; var md = mask == null ? null : mask.L[mk]; int mw = mask == null ? 0 : mask.LW[mk], mh = mask == null ? 0 : mask.LH[mk];
            float op = (float)y.Opacity; int blend = y.Blend;
            Par.Rows(0, o.Height, (y0, y1) =>
            {
                fixed (float* c0 = c) fixed (byte* s0 = data) for (int j = y0; j < y1; j++)
                {
                    double v = ((j + o.Y + 0.5) * full - y.Y) * inv - 0.5; if (v <= -1 || v >= ph) continue; int v0 = (int)Math.Floor(v + 1e-6); float fv = (float)(v - v0); if (fv < 0.002f) fv = 0; float* q = c0 + (long)j * o.Width * 4;
                    for (int i = 0; i < o.Width; i++, q += 4)
                    {
                        double u = ((i + o.X + 0.5) * full - y.X) * inv - 0.5; if (u <= -1 || u >= pw) continue; int u0 = (int)Math.Floor(u + 1e-6); float fu = (float)(u - u0); if (fu < 0.002f) fu = 0; float b, g, r, a;
                        if (fu == 0 && fv == 0) { byte* t = s0 + ((long)v0 * pw + u0) * 4; b = t[0]; g = t[1]; r = t[2]; a = t[3]; }
                        else { b = g = r = a = 0; for (int e = 0; e < 2; e++) for (int f = 0; f < 2; f++) { int xx = u0 + f, yy = v0 + e; if (xx < 0 || yy < 0 || xx >= pw || yy >= ph) continue; float wt = (f == 0 ? 1 - fu : fu) * (e == 0 ? 1 - fv : fv); if (wt == 0) continue; byte* t = s0 + ((long)yy * pw + xx) * 4; b += t[0] * wt; g += t[1] * wt; r += t[2] * wt; a += t[3] * wt; } }
                        if (a <= 0) continue; float m = op / 255f; if (md != null) m *= md[(long)Math.Min(mh - 1, (j + o.Y) << msh) * mw + Math.Min(mw - 1, (i + o.X) << msh)] / 255f; if (m <= 0) continue; b *= m; g *= m; r *= m; a *= m; if (blend == Blends.Dissolve) { m = Rnd((i + o.X) << l, (j + o.Y) << l) < a ? 1 / a : 0; if (m == 0) continue; b *= m; g *= m; r *= m; a = 1; }
                        if (blend == 0 || blend == Blends.Dissolve) { float n = 1 - a; q[0] = r + q[0] * n; q[1] = g + q[1] * n; q[2] = b + q[2] * n; q[3] = a + q[3] * n; }
                        else
                        {
                            float ab = q[3], br = 0, bg = 0, bb = 0; if (ab > 0) { br = q[0] / ab; bg = q[1] / ab; bb = q[2] / ab; } float cr = br, cg = bg, cb = bb; Blends.All(blend, ref cr, ref cg, ref cb, r / a, g / a, b / a); float n = 1 - a, e = a * ab, f = 1 - ab;
                            q[0] = r * f + cr * e + q[0] * n; q[1] = g * f + cg * e + q[1] * n; q[2] = b * f + cb * e + q[2] * n; q[3] = a + ab * n;
                        }
                    }
                }
            });
        }

        static void Adjusted(State d, Layer y, int l, Int32Rect o, float[] c)
        {
            if (y.A.Plain) return; int w = o.Width, h = o.Height; var t = Pool.Get((long)w * h * 4); if (y.A.Type == "light") Light(d, y.A, c, t, l, o); else Filter(d, y.A, c, t, l, o);
            byte[] m = null; if (y.Mask != null && y.MaskOn) { m = new byte[(long)w * h]; Sample1(y.Mask, l, o, m); } float op = (float)y.Opacity; int blend = y.Blend;
            Par.Rows(0, h, (y0, y1) =>
            {
                fixed (float* a0 = c, b0 = t) for (int i = y0 * w; i < y1 * w; i++)
                {
                    float* q = a0 + (long)i * 4, s = b0 + (long)i * 4; float k = m == null ? op : op * m[i] / 255f; if (k <= 0) continue; float r = s[0], g = s[1], b = s[2], a = s[3];
                    if (blend != 0 && a > 0 && q[3] > 0) { float br = q[0] / q[3], bg = q[1] / q[3], bb = q[2] / q[3]; Blends.All(blend, ref br, ref bg, ref bb, Clamp(r / a), Clamp(g / a), Clamp(b / a)); r = br * a; g = bg * a; b = bb * a; }
                    q[0] += (r - q[0]) * k; q[1] += (g - q[1]) * k; q[2] += (b - q[2]) * k; q[3] += (a - q[3]) * k;
                }
            });
            Pool.Put(t);
        }

        static void Light(State d, Adjust a, float[] c, float[] t, int l, Int32Rect o)
        {
            int w = o.Width, h = o.Height; long n = (long)w * h; double scale = 1.0 / (1 << l);
            float hi = (float)a["highlights"] / 100, sh = (float)a["shadows"] / 100, cl = (float)a["clarity"] / 100, dz = (float)a["dehaze"] / 100, dn = (float)a["denoise"] / 100, sp = (float)a["sharpen"] / 100, sat = (float)a["saturation"] / 100, vib = (float)a["vibrance"] / 100, vig = (float)a["vignette"] / 100, grain = (float)a["grain"] / 100;
            bool bw = a["bw"] >= 0.5, needBase = hi != 0 || sh != 0 || cl != 0; float ss = (float)a["shadowSat"] / 100, hs = (float)a["highSat"] / 100, sr, sg, sb, hr, hg, hb; Rgb((float)a["shadowHue"] % 360, 1, 0.5f, out sr, out sg, out sb); Rgb((float)a["highHue"] % 360, 1, 0.5f, out hr, out hg, out hb);
            var dh = new float[8]; var ds = new float[8]; var dl = new float[8]; bool mix = false; for (int i = 0; i < 8; i++) { var b = Adjust.Bands[i]; dh[i] = (float)a["hue" + b] * 0.3f; ds[i] = (float)a["sat" + b] / 100; dl[i] = (float)a["lum" + b] / 100; mix |= dh[i] != 0 || ds[i] != 0 || dl[i] != 0; }
            // exposure and white balance, worked out in linear light
            double tp = a["temp"] / 100, ti = a["tint"] / 100, ev = Math.Pow(2, a["exposure"]), kr = Math.Pow(2, 0.45 * tp), kg = Math.Pow(2, -0.35 * ti), kb = Math.Pow(2, -0.55 * tp), kn = 0.2126 * kr + 0.7152 * kg + 0.0722 * kb;
            float[][] pre = new float[4][]; double[] mul = { kr / kn * ev, kg / kn * ev, kb / kn * ev, ev }; bool exp = tp != 0 || ti != 0 || a["exposure"] != 0; for (int k = 0; k < 4; k++) { pre[k] = new float[N + 1]; for (int i = 0; i <= N; i++) pre[k][i] = exp ? (float)Gam(lin[i] * mul[k]) : (float)i / N; }
            // whites, blacks, contrast and curves in one table for each colour
            double wh = 1 - a["whites"] / 100 * 0.22, bk = -a["blacks"] / 100 * 0.14, ct = a["contrast"] / 100; List<Point> cp; var all = Adjust.CurveTable(a.Curves.TryGetValue("rgb", out cp) ? cp : null, N); float[][] post = new float[3][]; string[] cn = { "r", "g", "b" };
            for (int k = 0; k < 3; k++)
            {
                var one = Adjust.CurveTable(a.Curves.TryGetValue(cn[k], out cp) ? cp : null, N); post[k] = new float[N + 1];
                for (int i = 0; i <= N; i++)
                {
                    double v = (double)i / N; v = bk < 0 ? (v - bk) / (1 - bk) : Math.Max(0, (v - bk) / (1 - bk)); v = Math.Min(1, v / wh); if (ct > 0) { double z = v < 0.5 ? 2 * v * v * (v * 2) : 1 - 4 * Math.Pow(1 - v, 3); v += (z - v) * ct * 0.75; } else v = 0.5 + (v - 0.5) * (1 + ct * 0.7);
                    post[k][i] = one[(int)(all[(int)(Math.Max(0, Math.Min(1, v)) * N + 0.5)] * N + 0.5)];
                }
            }
            Par.Rows(0, h, (y0, y1) => { fixed (float* s0 = c, d0 = t) for (int i = y0 * w; i < y1 * w; i++) { float* s = s0 + (long)i * 4, q = d0 + (long)i * 4; float al = s[3], k = al > 0.0001f ? 1 / al : 0; q[0] = Clamp(s[0] * k); q[1] = Clamp(s[1] * k); q[2] = Clamp(s[2] * k); q[3] = al; } });
            if (dn > 0 && scale > 0.2) Denoise(t, w, h, dn, scale);
            float[] bas = null, det = null, haze = null;
            if (needBase || sp > 0) { det = Pool.Get(n); Par.Rows(0, h, (y0, y1) => { fixed (float* s0 = t) for (int i = y0 * w; i < y1 * w; i++) { float* s = s0 + (long)i * 4; det[i] = 0.2126f * s[0] + 0.7152f * s[1] + 0.0722f * s[2]; } }); }
            if (needBase) { bas = Pool.Get(n); Array.Copy(det, bas, n); Guided(bas, w, h, Math.Max(1, (int)(BaseR(d) * scale)), 0.012f); }
            if (sp > 0) { var bl = Pool.Get(n); Array.Copy(det, bl, n); Gauss(bl, w, h, 1, Math.Max(0.3, a["radius"] * Math.Max(scale, 0.35))); float f = sp * 1.6f; Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) { float e = det[i] - bl[i], m = Math.Abs(e); bl[i] = m < 0.004f ? 0 : e * f; } }); if (bas != null) { var x = bl; Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) det[i] = cl * 0.9f * (det[i] - bas[i]) + x[i]; }); } else Array.Copy(bl, det, n); Pool.Put(bl); }
            else if (bas != null) Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) det[i] = cl * 0.9f * (det[i] - bas[i]); });
            if (dz != 0) { haze = Pool.Get(n); Par.Rows(0, h, (y0, y1) => { fixed (float* s0 = t) for (int i = y0 * w; i < y1 * w; i++) { float* s = s0 + (long)i * 4; haze[i] = Math.Min(s[0], Math.Min(s[1], s[2])); } }); Guided(haze, w, h, Math.Max(1, (int)(BaseR(d) * scale)), 0.004f); }
            float cx = d.W / 2f, cy = d.H / 2f, vr = 1 / (float)Math.Sqrt(cx * cx + cy * cy), gs = grain * 0.16f * (float)Math.Pow(scale, 0.35); int step = 1 << l;
            Par.Rows(0, h, (y0, y1) =>
            {
                fixed (float* t0 = t, p0 = pre[0], p1 = pre[1], p2 = pre[2], p3 = pre[3], q0 = post[0], q1 = post[1], q2 = post[2]) for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; float* q = t0 + (long)i * 4; float al = q[3]; if (al <= 0) { q[0] = q[1] = q[2] = 0; continue; } float r = q[0], g = q[1], b = q[2];
                    if (haze != null) { if (dz > 0) { float k = 1 / Math.Max(0.15f, 1 - dz * 0.85f * Math.Max(0, haze[i])); r = Clamp((r - 0.95f) * k + 0.95f); g = Clamp((g - 0.95f) * k + 0.95f); b = Clamp((b - 0.95f) * k + 0.95f); } else { float k = -dz * 0.55f; r += (0.92f - r) * k; g += (0.92f - g) * k; b += (0.92f - b) * k; } }
                    r = p0[(int)(r * N + 0.5f)]; g = p1[(int)(g * N + 0.5f)]; b = p2[(int)(b * N + 0.5f)];
                    if (bas != null)
                    {
                        float m = p3[(int)(Clamp(bas[i]) * N + 0.5f)], e = m, f = 1 - m; e += sh * (sh > 0 ? 2f : 0.9f) * m * f * f * f; e += hi * (hi > 0 ? 0.9f : 2f) * m * m * m * f; float k = m > 0.0005f ? e / m : 1 + 2 * Math.Max(0, sh); r *= k; g *= k; b *= k;
                    }
                    if (det != null) { float m = 0.2126f * r + 0.7152f * g + 0.0722f * b, e = det[i] * (1 - Math.Abs(2 * Clamp(m) - 1) * 0.6f); r += e; g += e; b += e; }
                    r = q0[(int)(Clamp(r) * N + 0.5f)]; g = q1[(int)(Clamp(g) * N + 0.5f)]; b = q2[(int)(Clamp(b) * N + 0.5f)];
                    if (mix)
                    {
                        float hu, st, lu; Hsl(r, g, b, out hu, out st, out lu);
                        if (st > 0.01f) { int k = 7; for (int z = 0; z < 7; z++) if (hu < Adjust.Hues[z + 1]) { k = z; break; } float a0 = Adjust.Hues[k], a1 = k == 7 ? 360 : Adjust.Hues[k + 1], f = (hu - a0) / (a1 - a0); f = f * f * (3 - 2 * f); int k1 = (k + 1) & 7; float e = 1 - f, dd = dh[k] * e + dh[k1] * f, sd = ds[k] * e + ds[k1] * f, ld = dl[k] * e + dl[k1] * f, by = Math.Min(1, st * 3) * Math.Min(1, Math.Min(lu, 1 - lu) * 8); hu += dd; if (hu < 0) hu += 360; if (hu >= 360) hu -= 360; st = Clamp(st * (1 + (sd > 0 ? sd * 1.2f : sd))); lu = Clamp(lu + ld * by * 0.35f * (ld > 0 ? 1 - lu * 0.5f : 1)); Rgb(hu, st, lu, out r, out g, out b); }
                    }
                    float lm = 0.2126f * r + 0.7152f * g + 0.0722f * b;
                    if (bw) { r = g = b = lm; } else if (sat != 0 || vib != 0) { float x1 = Math.Max(r, Math.Max(g, b)), n1 = Math.Min(r, Math.Min(g, b)), s1 = x1 > 0 ? (x1 - n1) / x1 : 0, k = (1 + sat) * (1 + vib * (vib > 0 ? (1 - s1) * (1 - s1) * 1.4f * (r > g && g > b ? 0.6f : 1) : 0.8f)); r = lm + (r - lm) * k; g = lm + (g - lm) * k; b = lm + (b - lm) * k; }
                    if (ss > 0) { float k = ss * (1 - lm) * (1 - lm) * 0.45f, z = 0.2126f * sr + 0.7152f * sg + 0.0722f * sb; r += (sr - z) * k; g += (sg - z) * k; b += (sb - z) * k; } if (hs > 0) { float k = hs * lm * lm * 0.45f * (1 - lm * lm * 0.6f), z = 0.2126f * hr + 0.7152f * hg + 0.0722f * hb; r += (hr - z) * k; g += (hg - z) * k; b += (hb - z) * k; }
                    if (vig != 0) { float dx = ((x + o.X + 0.5f) * step - cx) * vr, dy = ((y + o.Y + 0.5f) * step - cy) * vr, e = (float)Math.Sqrt(dx * dx + dy * dy), f = Clamp((e - 0.35f) / 0.65f); f = f * f * (3 - 2 * f); if (vig < 0) { float k = 1 + vig * f * 0.9f; r *= k; g *= k; b *= k; } else { float k = vig * f * 0.9f; r += (1 - r) * k; g += (1 - g) * k; b += (1 - b) * k; } }
                    if (gs > 0) { int gx = (x + o.X) * step, gy = (y + o.Y) * step; float e = (Hash(gx, gy, 1) + Hash(gx / 2, gy / 2, 2)) * 0.5f * gs * (1 - Math.Abs(2 * lm - 1) * 0.5f); r += e; g += e; b += e; }
                    q[0] = Clamp(r) * al; q[1] = Clamp(g) * al; q[2] = Clamp(b) * al;
                }
            });
            Pool.Put(bas, det, haze);
        }

        static void Denoise(float[] t, int w, int h, float s, double scale)
        {
            long n = (long)w * h; var lum = Pool.Get(n); var sm = Pool.Get(n); var co = Pool.Get(n * 3);
            Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) { long j = (long)i * 4, k = (long)i * 3; float y = 0.2126f * t[j] + 0.7152f * t[j + 1] + 0.0722f * t[j + 2]; lum[i] = sm[i] = y; co[k] = t[j] - y; co[k + 1] = t[j + 1] - y; co[k + 2] = t[j + 2] - y; } });
            float e = 0.012f + 0.07f * s; Guided(sm, w, h, Math.Max(1, (int)Math.Round(4 * scale)), e * e); Gauss(co, w, h, 3, 5 * s * scale); float f = Math.Min(1, s * 1.5f);
            Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) { long j = (long)i * 4, k = (long)i * 3; float y = lum[i] + (sm[i] - lum[i]) * f; t[j] = Clamp(y + co[k]); t[j + 1] = Clamp(y + co[k + 1]); t[j + 2] = Clamp(y + co[k + 2]); } }); Pool.Put(lum, sm, co);
        }

        static void Filter(State d, Adjust a, float[] c, float[] t, int l, Int32Rect o)
        {
            int w = o.Width, h = o.Height, step = 1 << l; double scale = 1.0 / step; int n = w * h * 4; Array.Copy(c, t, n);
            Action<Func<int, int, float, float, float, float[], bool>> each = f => Par.Rows(0, h, (y0, y1) => { var v = new float[3]; for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { long i = ((long)y * w + x) * 4; float al = t[i + 3]; if (al <= 0) continue; if (f(x, y, t[i] / al, t[i + 1] / al, t[i + 2] / al, v)) { t[i] = Clamp(v[0]) * al; t[i + 1] = Clamp(v[1]) * al; t[i + 2] = Clamp(v[2]) * al; } } });
            switch (a.Type)
            {
                case "blur": Gauss(t, w, h, 4, a["size"] * scale / 2); break;
                case "glow": { Gauss(t, w, h, 4, a["size"] * scale / 2); float k = (float)a["amount"] / 100; Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4; i < (long)y1 * w * 4; i++) { float b = c[i]; if ((i & 3) == 3) t[i] = b; else t[i] = Math.Min(c[i | 3], b + (b + t[i] - b * t[i] - b) * k); } }); break; }
                case "tilt":
                    {
                        Gauss(t, w, h, 4, a["size"] * scale / 2); double an = a["angle"] * Math.PI / 180, nx = -Math.Sin(an), ny = Math.Cos(an), py = a["pos"] / 100 * d.H, half = a["width"] / 200 * d.H, soft = Math.Max(1, half * 0.8 + d.H * 0.06);
                        Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { double e = Math.Abs(((x + o.X + 0.5) * step - d.W / 2.0) * nx + ((y + o.Y + 0.5) * step - py) * ny); float k = Clamp((float)((e - half) / soft)); k = k * k * (3 - 2 * k); long i = ((long)y * w + x) * 4; for (int z = 0; z < 4; z++) t[i + z] = c[i + z] + (t[i + z] - c[i + z]) * k; } }); break;
                    }
                case "motion":
                    {
                        double an = a["angle"] * Math.PI / 180, len = a["size"] * scale; int m = (int)Math.Max(1, Math.Min(96, Math.Ceiling(len))); double dx = Math.Cos(an) * len / m, dy = -Math.Sin(an) * len / m; float k = 1f / (m + 1);
                        Par.Rows(0, h, (y0, y1) => { fixed (float* s0 = c, d0 = t) for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float r = 0, g = 0, b = 0, al = 0; for (int i = 0; i <= m; i++) { int xx = (int)Math.Round(x + (i - m / 2.0) * dx), yy = (int)Math.Round(y + (i - m / 2.0) * dy); xx = xx < 0 ? 0 : xx >= w ? w - 1 : xx; yy = yy < 0 ? 0 : yy >= h ? h - 1 : yy; float* s = s0 + ((long)yy * w + xx) * 4; r += s[0]; g += s[1]; b += s[2]; al += s[3]; } float* q = d0 + ((long)y * w + x) * 4; q[0] = r * k; q[1] = g * k; q[2] = b * k; q[3] = al * k; } }); break;
                    }
                case "pixelate":
                    {
                        int z = (int)Math.Max(1, a["size"]); double zs = z * scale; if (zs < 1.01) break; int cy0 = (int)(o.Y / zs), cy1 = (int)((o.Y + h) / zs) + 1;
                        Parallel.For(cy0, cy1, cy => { int ya = Math.Max(0, (int)Math.Ceiling(cy * zs) - o.Y), yb = Math.Min(h, (int)Math.Ceiling((cy + 1) * zs) - o.Y); for (int cx = (int)(o.X / zs); cx * zs < o.X + w; cx++) { int xa = Math.Max(0, (int)Math.Ceiling(cx * zs) - o.X), xb = Math.Min(w, (int)Math.Ceiling((cx + 1) * zs) - o.X); if (xb <= xa || yb <= ya) continue; double r = 0, g = 0, b = 0, al = 0; for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) { long i = ((long)y * w + x) * 4; r += c[i]; g += c[i + 1]; b += c[i + 2]; al += c[i + 3]; } double k = 1.0 / ((xb - xa) * (yb - ya)); for (int y = ya; y < yb; y++) for (int x = xa; x < xb; x++) { long i = ((long)y * w + x) * 4; t[i] = (float)(r * k); t[i + 1] = (float)(g * k); t[i + 2] = (float)(b * k); t[i + 3] = (float)(al * k); } } }); break;
                    }
                case "noise": { float k = (float)a["amount"] / 100 * 0.6f * (float)Math.Sqrt(scale); bool mono = a["mono"] >= 0.5; each((x, y, r, g, b, v) => { int gx = (x + o.X) * step, gy = (y + o.Y) * step; float e = Hash(gx, gy, 1) * k; v[0] = r + e; v[1] = g + (mono ? e : Hash(gx, gy, 2) * k); v[2] = b + (mono ? e : Hash(gx, gy, 3) * k); return true; }); break; }
                case "posterize": { float k = (float)Math.Max(2, Math.Round(a["levels"])) - 1; each((x, y, r, g, b, v) => { v[0] = (float)Math.Floor(r * k + 0.5f) / k; v[1] = (float)Math.Floor(g * k + 0.5f) / k; v[2] = (float)Math.Floor(b * k + 0.5f) / k; return true; }); break; }
                case "threshold": { float k = (float)a["level"] / 100; each((x, y, r, g, b, v) => { v[0] = v[1] = v[2] = 0.2126f * r + 0.7152f * g + 0.0722f * b >= k ? 1 : 0; return true; }); break; }
                case "lut":
                    {
                        if (a.L == null) break; int m; var q = a.L.Table(out m); float s = (float)a["amount"] / 100;
                        Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4; i < (long)y1 * w * 4; i += 4) { float al = t[i + 3]; if (al <= 0) continue; float r = t[i] / al, g = t[i + 1] / al, b = t[i + 2] / al; Lut.Look(q, m, ref r, ref g, ref b); t[i] += (Clamp(r) * al - t[i]) * s; t[i + 1] += (Clamp(g) * al - t[i + 1]) * s; t[i + 2] += (Clamp(b) * al - t[i + 2]) * s; } }); break;
                    }
                case "invert": each((x, y, r, g, b, v) => { v[0] = 1 - r; v[1] = 1 - g; v[2] = 1 - b; return true; }); break;
                case "duotone": { float s = (float)a["sat"] / 100, r1, g1, b1, r2, g2, b2; Rgb((float)a["hue1"] % 360, s, 0.16f, out r1, out g1, out b1); Rgb((float)a["hue2"] % 360, s, 0.86f, out r2, out g2, out b2); each((x, y, r, g, b, v) => { float m = 0.2126f * r + 0.7152f * g + 0.0722f * b; v[0] = r1 + (r2 - r1) * m; v[1] = g1 + (g2 - g1) * m; v[2] = b1 + (b2 - b1) * m; return true; }); break; }
                case "edges":
                case "emboss":
                    {
                        var lu = Pool.Get((long)w * h); Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) { long j = (long)i * 4; lu[i] = 0.2126f * c[j] + 0.7152f * c[j + 1] + 0.0722f * c[j + 2]; } }); Gauss(lu, w, h, 1, 0.8); Func<int, int, float> at = (x, y) => lu[(y < 0 ? 0 : y >= h ? h - 1 : y) * w + (x < 0 ? 0 : x >= w ? w - 1 : x)];
                        if (a.Type == "edges") { float k = (float)a["amount"] / 100 * 8; bool dark = a["dark"] >= 0.5; each((x, y, r, g, b, v) => { float gx = at(x + 1, y) - at(x - 1, y), gy = at(x, y + 1) - at(x, y - 1), e = Clamp((float)Math.Sqrt(gx * gx + gy * gy) * k); v[0] = v[1] = v[2] = dark ? e : 1 - e; return true; }); }
                        else { float k = (float)a["amount"] / 100 * 4; int z = Math.Max(1, (int)Math.Round(a["size"] * scale)); each((x, y, r, g, b, v) => { v[0] = v[1] = v[2] = 0.5f + (at(x + z, y + z) - at(x - z, y - z)) * k; return true; }); } Pool.Put(lu); break;
                    }
                default: if (!More.Draw(d, a, c, t, l, o)) break; { int wide = o.Width; Par.Rows(0, o.Height, (y0, y1) => { for (int i = y0 * wide * 4, e = y1 * wide * 4; i < e; i += 4) { float al = t[i + 3]; if (t[i] > al) t[i] = al; if (t[i + 1] > al) t[i + 1] = al; if (t[i + 2] > al) t[i + 2] = al; } }); } break;
            }
        }

        // The whole picture at full size, drawn in tiles so that large photos do not need one huge work buffer.
        public static byte[] Flat(State d, Func<Layer, bool> only = null)
        {
            int z = d.Layers.Any(y => y.Visible && y.A != null && More.Whole(y.A.Type) && (only == null || only(y))) ? Math.Max(d.W, d.H) : 1536; var b = new byte[(long)d.W * d.H * 4]; for (int y = 0; y < d.H; y += z) for (int x = 0; x < d.W; x += z) { int w = Math.Min(z, d.W - x), h = Math.Min(z, d.H - y); var t = Bytes(d, 0, new Int32Rect(x, y, w, h), false, only); for (int j = 0; j < h; j++) Buffer.BlockCopy(t, j * w * 4, b, (int)(((long)(y + j) * d.W + x) * 4), w * 4); } return b;
        }
    }
}
