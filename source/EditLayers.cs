// Layer styles (shadow, glow, outline and so on), clipping to the layer below, and layer groups.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace AioPlayer
{
    // The style of one layer. Values are kept as "shadow.size", colours as "shadow.colour". A part is on when "shadow" is 1.
    public class Fx
    {
        public Dictionary<string, double> V = new Dictionary<string, double>(); public Dictionary<string, string> C = new Dictionary<string, string>();
        public class Part { public string Id, Name; public Adjust.Param[] Set; public string[][] Colours; }
        static Adjust.Param P(string k, string l, double a, double b, double s, double d) { return new Adjust.Param(k, l, a, b, s, d); }
        static Part A(string id, string name, string[] c, params Adjust.Param[] p) { return new Part { Id = id, Name = name, Set = p, Colours = c.Select(x => x.Split('|')).ToArray() }; }
        public static readonly Part[] Parts = {
            A("shadow","Drop shadow",new[]{"colour|Colour|#000000"}, P("strength","Strength",0,100,1,55), P("angle","Light from",-180,180,1,120), P("distance","Distance",0,300,1,12), P("size","Softness",0,250,1,16), P("spread","Spread",0,100,1,0)),
            A("inner","Inner shadow",new[]{"colour|Colour|#000000"}, P("strength","Strength",0,100,1,55), P("angle","Light from",-180,180,1,120), P("distance","Distance",0,300,1,8), P("size","Softness",0,250,1,12)),
            A("glow","Outer glow",new[]{"colour|Colour|#FFE9A8"}, P("strength","Strength",0,100,1,75), P("size","Size",1,250,1,24), P("spread","Spread",0,100,1,10)),
            A("innerglow","Inner glow",new[]{"colour|Colour|#FFE9A8"}, P("strength","Strength",0,100,1,60), P("size","Size",1,250,1,18)),
            A("bevel","Bevel and emboss",new[]{"light|Lit side|#FFFFFF","dark|Dark side|#000000"}, P("strength","Depth",0,100,1,60), P("size","Size",1,100,1,8), P("angle","Light from",-180,180,1,120), P("sunk","Sunk in",0,1,1,0)),
            A("fill","Colour overlay",new[]{"colour|Colour|#F2A93B"}, P("strength","Strength",0,100,1,100)),
            A("gradient","Gradient overlay",new[]{"from|From|#F2A93B","to|To|#B0305C"}, P("strength","Strength",0,100,1,100), P("angle","Angle",-180,180,1,90), P("round","Round",0,1,1,0)),
            A("stroke","Outline",new[]{"colour|Colour|#FFFFFF"}, P("size","Width",1,200,1,4), new Adjust.Param("place","Place",0,2,1,0){ Of = new[]{"Outside","Centre","Inside"} }, P("strength","Strength",0,100,1,100)) };
        public static Part Find(string id) { return Parts.FirstOrDefault(p => p.Id == id); }
        public bool On(string id) { double v; return V.TryGetValue(id, out v) && v >= 0.5; }
        public bool Any { get { return Parts.Any(p => On(p.Id)); } }
        public double this[string id, string k] { get { double v; return V.TryGetValue(id + "." + k, out v) ? v : Find(id).Set.First(p => p.Key == k).Def; } set { V[id + "." + k] = value; } }
        public string Colour(string id, string k) { string v; return C.TryGetValue(id + "." + k, out v) ? v : Find(id).Colours.First(x => x[0] == k)[2]; }
        public Fx Copy() { return new Fx { V = new Dictionary<string, double>(V), C = new Dictionary<string, string>(C) }; }
        public double Pad { get { double p = 0; if (On("shadow")) p = Math.Max(p, this["shadow", "distance"] + this["shadow", "size"] * 1.7); if (On("glow")) p = Math.Max(p, this["glow", "size"] * 1.7); if (On("inner")) p = Math.Max(p, this["inner", "distance"] + this["inner", "size"] * 1.7); if (On("innerglow")) p = Math.Max(p, this["innerglow", "size"] * 1.7); if (On("bevel")) p = Math.Max(p, this["bevel", "size"] * 1.7); if (On("stroke")) p = Math.Max(p, this["stroke", "size"] + 1); return p + 2; } }
        // Ready-made styles.
        public static readonly Dictionary<string, string> Ready = new Dictionary<string, string> {
            {"Soft shadow","shadow=1 shadow.size=26 shadow.distance=14"}, {"Sticker","stroke=1 stroke.size=10 shadow=1 shadow.size=12 shadow.distance=6 shadow.strength=45"}, {"Neon","fill=1 fill.colour=#FFFFFF glow=1 glow.colour=#FF2BD6 glow.size=40 glow.spread=25 glow.strength=100 innerglow=1 innerglow.colour=#FF8BEA innerglow.size=8"}, {"Gold","gradient=1 gradient.from=#8A5A12 gradient.to=#FFE9A3 bevel=1 bevel.strength=80 bevel.size=6 shadow=1"},
            {"Chrome","gradient=1 gradient.from=#4A5560 gradient.to=#F6F9FC bevel=1 bevel.strength=90 bevel.size=5 stroke=1 stroke.size=2 stroke.colour=#1B2229"}, {"Pressed in","inner=1 inner.distance=6 inner.size=10 inner.strength=70 bevel=1 bevel.sunk=1 bevel.size=3 bevel.strength=35"}, {"Outline only","stroke=1 stroke.size=6 stroke.colour=#F2A93B"}, {"Sunset","gradient=1 gradient.from=#FF9A44 gradient.to=#D53369 shadow=1 shadow.strength=35"} };
        public static Fx Of(string name) { var f = new Fx(); foreach (var x in Ready[name].Split(' ')) { var p = x.Split('='); if (p[1][0] == '#') f.C[p[0]] = p[1]; else f.V[p[0]] = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); } return f; }
    }
    public class GroupInfo { public bool Visible = true, Open = true; public double Opacity = 1; public int Blend; public GroupInfo Copy() { return (GroupInfo)MemberwiseClone(); } }

    public static unsafe partial class Render
    {
        static float Rnd(int x, int y) { return (Hash(x, y, 77) + 1) / 2; }
        // Draws layers from first to last (not including last) onto c.
        static void Stack(State d, int first, int last, int l, Int32Rect o, float[] c, Func<Layer, bool> only, bool inside)
        {
            for (int i = first; i < last; i++)
            {
                var y = d.Layers[i]; GroupInfo g; if (!inside && y.Group != null && d.Groups.TryGetValue(y.Group, out g))
                {
                    int e = i; while (e < last && d.Layers[e].Group == y.Group) e++; if (g.Visible && g.Opacity > 0) { if (g.Opacity >= 1 && g.Blend == 0) Stack(d, i, e, l, o, c, only, true); else { var t = Clear(o); Stack(d, i, e, l, o, t, only, true); Lay(t, c, o, l, (float)g.Opacity, g.Blend, false); Pool.Put(t); } } i = e - 1; continue;
                }
                int z = i + 1; if (y.A == null) while (z < last && d.Layers[z].Clip && (inside || d.Layers[z].Group == y.Group)) z++; int end = z - 1; bool show = y.Visible && y.Opacity > 0 && (only == null || only(y)); if (!show) { i = end; continue; }
                if (y.A != null) { Adjusted(d, y, l, o, c); continue; } if (y.P == null) continue; bool clip = false; for (int k = i + 1; k <= end; k++) clip |= d.Layers[k].Visible && d.Layers[k].Opacity > 0 && (only == null || only(d.Layers[k])); bool fx = y.Fx != null && y.Fx.Any;
                if (!clip && !fx) { Over(y, l, o, c); i = end; continue; }
                var b = Clear(o); var bare = (Layer)y.Copy(); bare.Opacity = 1; bare.Blend = 0; Over(bare, l, o, b);
                if (clip) for (int k = i + 1; k <= end; k++)
                {
                    var q = d.Layers[k]; if (!q.Visible || q.Opacity <= 0 || only != null && !only(q)) continue; if (q.A != null) { long m = (long)o.Width * o.Height; var al = Pool.Get(m); Par.Rows(0, o.Height, (a0, a1) => { for (long x = (long)a0 * o.Width; x < (long)a1 * o.Width; x++) al[x] = b[x * 4 + 3]; }); Adjusted(d, q, l, o, b); Par.Rows(0, o.Height, (a0, a1) => { for (long x = (long)a0 * o.Width; x < (long)a1 * o.Width; x++) { float was = b[x * 4 + 3], f = was > 0 ? al[x] / was : 0; if (f != 1) for (int j = 0; j < 4; j++) b[x * 4 + j] *= f; } }); Pool.Put(al); continue; }
                    if (q.P == null) continue; var u = Clear(o); var one = (Layer)q.Copy(); one.Opacity = 1; one.Blend = 0; Over(one, l, o, u); if (q.Fx != null && q.Fx.Any) u = Style(q, u, l, o); Lay(u, b, o, l, (float)q.Opacity, q.Blend, true); Pool.Put(u);
                }
                if (fx) b = Style(y, b, l, o); Lay(b, c, o, l, (float)y.Opacity, y.Blend, false); Pool.Put(b); i = end;
            }
        }
        static float[] Clear(Int32Rect o) { int n = o.Width * o.Height * 4; var c = Pool.Get(n); Array.Clear(c, 0, n); return c; }
        // Puts one drawn picture on another. atop keeps the lower picture's own outline.
        static void Lay(float[] s, float[] c, Int32Rect o, int l, float op, int blend, bool atop)
        {
            int w = o.Width; Par.Rows(0, o.Height, (y0, y1) =>
            {
                fixed (float* s0 = s, c0 = c) for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++)
                {
                    long i = ((long)y * w + x) * 4; float* p = s0 + i, q = c0 + i; float a = p[3] * op; if (a <= 0) continue; float ab = q[3]; if (atop && ab <= 0) continue; float r = p[0] / p[3], g = p[1] / p[3], b = p[2] / p[3]; if (blend == Blends.Dissolve) a = Rnd((x + o.X) << l, (y + o.Y) << l) < a ? 1 : 0;
                    float cr = r, cg = g, cb = b; if (blend != 0 && blend != Blends.Dissolve && ab > 0) { cr = q[0] / ab; cg = q[1] / ab; cb = q[2] / ab; Blends.All(blend, ref cr, ref cg, ref cb, r, g, b); }
                    if (atop) { q[0] += (cr * ab - q[0]) * a; q[1] += (cg * ab - q[1]) * a; q[2] += (cb * ab - q[2]) * a; }
                    else { float n = 1 - a, e = a * ab, f = a * (1 - ab); q[0] = r * f + cr * e + q[0] * n; q[1] = g * f + cg * e + q[1] * n; q[2] = b * f + cb * e + q[2] * n; q[3] = a + ab * n; }
                }
            });
        }
        // Distance in pixels to the nearest solid place.
        static float[] Far(float[] a, int w, int h, bool inside)
        {
            long n = (long)w * h; var d = Pool.Get(n); Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w; i < (long)y1 * w; i++) { float v = inside ? 1 - a[i] : a[i]; d[i] = v >= 0.996f ? 0 : v > 0.004f ? 1 - v : 1e6f; } }); const float D = 1.41421f;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { long i = (long)y * w + x; float v = d[i]; if (v == 0) continue; if (x > 0) v = Math.Min(v, d[i - 1] + 1); if (y > 0) { v = Math.Min(v, d[i - w] + 1); if (x > 0) v = Math.Min(v, d[i - w - 1] + D); if (x < w - 1) v = Math.Min(v, d[i - w + 1] + D); } d[i] = v; }
            for (int y = h - 1; y >= 0; y--) for (int x = w - 1; x >= 0; x--) { long i = (long)y * w + x; float v = d[i]; if (v == 0) continue; if (x < w - 1) v = Math.Min(v, d[i + 1] + 1); if (y < h - 1) { v = Math.Min(v, d[i + w] + 1); if (x > 0) v = Math.Min(v, d[i + w - 1] + D); if (x < w - 1) v = Math.Min(v, d[i + w + 1] + D); } d[i] = v; } return d;
        }
        // Gives a drawn layer its style. b is given back to the pool and the result is a new buffer.
        static float[] Style(Layer y, float[] b, int l, Int32Rect o)
        {
            var f = y.Fx; int w = o.Width, h = o.Height; long n = (long)w * h; double sc = 1.0 / (1 << l); var A = Pool.Get(n); Par.Rows(0, h, (a0, a1) => { for (long i = (long)a0 * w; i < (long)a1 * w; i++) A[i] = b[i * 4 + 3]; }); var R = Clear(o);
            Func<string, string, float[]> col = (id, k) => { var x = Doc.C(f.Colour(id, k)); return new[] { x.R / 255f, x.G / 255f, x.B / 255f, x.A / 255f }; };
            Action<float[], Func<long, float>, float[]> under = (dst, k, x) => Par.Rows(0, h, (a0, a1) => { for (long i = (long)a0 * w; i < (long)a1 * w; i++) { float a = k(i) * x[3]; if (a <= 0) continue; if (a > 1) a = 1; long j = i * 4; for (int z = 0; z < 3; z++) dst[j + z] = x[z] * a + dst[j + z] * (1 - a); dst[j + 3] = a + dst[j + 3] * (1 - a); } });
            Action<Func<long, float>, float[]> atop = (k, x) => Par.Rows(0, h, (a0, a1) => { for (long i = (long)a0 * w; i < (long)a1 * w; i++) { float al = A[i]; if (al <= 0) continue; float a = k(i) * x[3]; if (a <= 0) continue; if (a > 1) a = 1; long j = i * 4; for (int z = 0; z < 3; z++) b[j + z] += (x[z] * al - b[j + z]) * a; } });
            // The outline of the layer, moved away from the light and softened.
            Func<double, double, double, double, bool, float[]> moved = (angle, dist, size, spread, holes) =>
            {
                double an = angle * Math.PI / 180, dx = Math.Cos(an) * dist * sc, dy = -Math.Sin(an) * dist * sc; var m = Pool.Get(n); float outer = holes ? 1 : 0; Par.Rows(0, h, (a0, a1) => { for (int yy = a0; yy < a1; yy++) for (int x = 0; x < w; x++) { double u = x + dx, v = yy + dy; int iu = (int)Math.Floor(u), iv = (int)Math.Floor(v); float fu = (float)(u - iu), fv = (float)(v - iv), s = 0; for (int e = 0; e < 2; e++) for (int g = 0; g < 2; g++) { int xx = iu + g, yv = iv + e; float q = xx < 0 || yv < 0 || xx >= w || yv >= h ? outer : holes ? 1 - A[(long)yv * w + xx] : A[(long)yv * w + xx]; s += q * (g == 0 ? 1 - fu : fu) * (e == 0 ? 1 - fv : fv); } m[(long)yy * w + x] = s; } });
                Gauss(m, w, h, 1, size * sc / 2); if (spread > 0) { float k = 1 / (float)Math.Max(0.02, 1 - spread / 100); Par.Rows(0, h, (a0, a1) => { for (long i = (long)a0 * w; i < (long)a1 * w; i++) m[i] = Math.Min(1, m[i] * k); }); } return m;
            };
            if (f.On("shadow")) { var m = moved(f["shadow", "angle"], f["shadow", "distance"], f["shadow", "size"], f["shadow", "spread"], false); float s = (float)f["shadow", "strength"] / 100; under(R, i => m[i] * s, col("shadow", "colour")); Pool.Put(m); }
            if (f.On("glow")) { var m = moved(0, 0, f["glow", "size"], f["glow", "spread"], false); float s = (float)f["glow", "strength"] / 100 * 1.4f; under(R, i => m[i] * s, col("glow", "colour")); Pool.Put(m); }
            if (f.On("fill")) { float s = (float)f["fill", "strength"] / 100; atop(i => s, col("fill", "colour")); }
            if (f.On("gradient"))
            {
                float s = (float)f["gradient", "strength"] / 100; var c0 = col("gradient", "from"); var c1 = col("gradient", "to"); double an = f["gradient", "angle"] * Math.PI / 180, ux = Math.Cos(an), uy = -Math.Sin(an), bx = y.X, by = y.Y, bw = y.P.W, bh = y.P.H; if (!y.Placed && bw * bh > 4) { var r = y.Box(); if (r.Width > 0) { bx = y.X + r.X; by = y.Y + r.Y; bw = r.Width; bh = r.Height; } } double half = Math.Max(1, Math.Abs(ux) * bw / 2 + Math.Abs(uy) * bh / 2), mx = bx + bw / 2, my = by + bh / 2, rad = Math.Max(1, Math.Sqrt(bw * bw + bh * bh) / 2); bool round = f["gradient", "round"] >= 0.5; int st = 1 << l;
                Par.Rows(0, h, (a0, a1) => { for (int yy = a0; yy < a1; yy++) for (int x = 0; x < w; x++) { long i = (long)yy * w + x; float al = A[i]; if (al <= 0) continue; double X = (x + o.X + 0.5) * st - mx, Y = (yy + o.Y + 0.5) * st - my, t = round ? Math.Sqrt(X * X + Y * Y) / rad : (X * ux + Y * uy) / half / 2 + 0.5; float k = (float)Math.Max(0, Math.Min(1, t)), aa = (c0[3] + (c1[3] - c0[3]) * k) * s; long j = i * 4; for (int z = 0; z < 3; z++) b[j + z] += ((c0[z] + (c1[z] - c0[z]) * k) * al - b[j + z]) * aa; } });
            }
            if (f.On("innerglow")) { var m = moved(0, 0, f["innerglow", "size"], 0, true); float s = (float)f["innerglow", "strength"] / 100 * 1.6f; atop(i => m[i] * s, col("innerglow", "colour")); Pool.Put(m); }
            if (f.On("inner")) { var m = moved(f["inner", "angle"], f["inner", "distance"], f["inner", "size"], 0, true); float s = (float)f["inner", "strength"] / 100; atop(i => m[i] * s, col("inner", "colour")); Pool.Put(m); }
            if (f.On("bevel"))
            {
                var m = moved(0, 0, f["bevel", "size"], 0, false); double an = f["bevel", "angle"] * Math.PI / 180; float ux = (float)Math.Cos(an), uy = -(float)Math.Sin(an), k = (float)(f["bevel", "strength"] / 100 * Math.Max(1, f["bevel", "size"] * sc) * 1.5) * (f["bevel", "sunk"] >= 0.5 ? -1 : 1); var li = col("bevel", "light"); var dk = col("bevel", "dark"); Func<long, float> slope = i => { int x = (int)(i % w), yy = (int)(i / w); float gx = m[(long)yy * w + Math.Min(w - 1, x + 1)] - m[(long)yy * w + Math.Max(0, x - 1)], gy = m[(long)Math.Min(h - 1, yy + 1) * w + x] - m[(long)Math.Max(0, yy - 1) * w + x]; return -(gx * ux + gy * uy) * k; };
                atop(i => Math.Max(0, slope(i)) * 0.9f, li); atop(i => Math.Max(0, -slope(i)) * 0.8f, dk); Pool.Put(m);
            }
            float[] of = null, nf = null; if (f.On("stroke"))
            {
                float r = (float)(f["stroke", "size"] * sc), s = (float)f["stroke", "strength"] / 100; int place = (int)f["stroke", "place"]; float ro = place == 0 ? r : place == 1 ? r / 2 : 0, ri = r - ro; var c0 = col("stroke", "colour");
                if (ro > 0) { of = Far(A, w, h, false); under(R, i => { float v = ro - of[i] + 0.5f; return (v < 0 ? 0 : v > 1 ? 1 : v) * Math.Min(1, ro) * s; }, c0); } if (ri > 0) { nf = Far(A, w, h, true); atop(i => { float v = ri - nf[i] + 0.5f; return (v < 0 ? 0 : v > 1 ? 1 : v) * Math.Min(1, ri) * s; }, c0); }
            }
            Lay(b, R, o, l, 1, 0, false); Pool.Put(A, b, of, nf); return R;
        }
    }
}
