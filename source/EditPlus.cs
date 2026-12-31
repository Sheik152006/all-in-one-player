// More of the photo editor's document: selections, patterns, stretching a layer, groups, joining several photos, and doing the same to many.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AioPlayer
{
    public partial class Doc
    {
        // ---------- selections ----------
        void NeedSel() { if (S.Sel == null) throw new InvalidOperationException("Select a part first"); }
        // Keeps only a band of px pixels along the selection's edge.
        public void Border(double px) { NeedSel(); var was = S.Sel; Grow(Math.Max(1, px / 2)); var big = S.Sel == null ? null : S.Sel.D; S.Sel = was; Grow(-Math.Max(1, px / 2)); var small = S.Sel == null ? null : S.Sel.D; var m = new byte[(long)S.W * S.H]; for (long i = 0; i < m.Length; i++) m[i] = (byte)Math.Max(0, (big == null ? 0 : big[i]) - (small == null ? 0 : small[i])); Combine(m, 0); }
        // Rounds corners and removes specks.
        public void Smoothen(double px) { NeedSel(); var m = Soften(S.Sel.D, S.W, S.H, Math.Max(0.5, px)); Par.Rows(0, S.H, (a, b) => { for (long i = (long)a * S.W; i < (long)b * S.W; i++) { double v = (m[i] - 127.5) * 6 + 127.5; m[i] = (byte)Math.Max(0, Math.Min(255, v)); } }); Combine(m, 0); }
        // Selects by brightness: shadows, middle or highlights.
        public void Tones(string which, int mode)
        {
            int k = Array.IndexOf(new[] { "shadows", "middle", "highlights" }, which); if (k < 0) throw new ArgumentException("Choose shadows, middle or highlights"); var f = FlatNow(); var m = new byte[(long)S.W * S.H];
            Par.Rows(0, S.H, (a, b) => { for (long i = (long)a * S.W; i < (long)b * S.W; i++) { if (f[i * 4 + 3] == 0) continue; double v = (f[i * 4] * 0.0722 + f[i * 4 + 1] * 0.7152 + f[i * 4 + 2] * 0.2126) / f[i * 4 + 3], e = k == 0 ? (0.42 - v) / 0.22 : k == 2 ? (v - 0.58) / 0.22 : 1 - (Math.Abs(v - 0.5) - 0.14) / 0.2; m[i] = (byte)(255 * Math.Max(0, Math.Min(1, e))); } }); Combine(m, mode);
        }
        // Selects one family of colours all over the picture.
        public void Hue(double hue, double width, int mode)
        {
            var f = FlatNow(); var m = new byte[(long)S.W * S.H]; Par.Rows(0, S.H, (a, b) => { for (long i = (long)a * S.W; i < (long)b * S.W; i++) { float al = f[i * 4 + 3], h, s, l; if (al == 0) continue; Render.Hsl(f[i * 4 + 2] / al, f[i * 4 + 1] / al, f[i * 4] / al, out h, out s, out l); double d = Math.Abs(h - hue) % 360; if (d > 180) d = 360 - d; double e = Math.Min(1, (width - d) / 10 + 1) * Math.Min(1, (s - 0.08) * 8) * Math.Min(1, Math.Min(l, 1 - l) * 12); m[i] = (byte)(255 * Math.Max(0, Math.Min(1, e))); } }); Combine(m, mode);
        }
        public void FromLayer() { var n = S.Now; if (n == null || n.P == null) { if (n != null && n.Mask != null) { S.Sel = n.Mask.Copy(); return; } throw new InvalidOperationException("Choose a picture layer"); } var m = new byte[(long)S.W * S.H]; for (int y = Math.Max(0, n.Y); y < Math.Min(S.H, n.Y + n.P.H); y++) for (int x = Math.Max(0, n.X); x < Math.Min(S.W, n.X + n.P.W); x++) m[(long)y * S.W + x] = n.P.D[((long)(y - n.Y) * n.P.W + x - n.X) * 4 + 3]; Combine(m, 0); if (S.Sel == null) throw new InvalidOperationException("This layer is empty"); }
        public void KeepSel(string name) { NeedSel(); if (string.IsNullOrWhiteSpace(name)) { int i = 1; while (S.Sels.ContainsKey("Selection " + i)) i++; name = "Selection " + i; } S.Sels[name] = S.Sel; }
        public void LoadSel(string name) { Pix p; if (!S.Sels.TryGetValue(name, out p)) throw new ArgumentException("There is no saved selection called '" + name + "'"); if (p.W != S.W || p.H != S.H) throw new InvalidOperationException("The picture's size has changed since that selection was saved"); S.Sel = p; }
        // Finds what stands out from the edges of the picture (or from outside the selection) by its colours and place.
        public void Subject(int mode)
        {
            int k = 0; while (Math.Max(S.W, S.H) >> k > 420) k++; int w = Render.Size(S.W, k), h = Render.Size(S.H, k), n = w * h; var px = Render.Bytes(S, k, new Int32Rect(0, 0, w, h)); byte[] box = null; if (S.Sel != null) { box = new byte[n]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) box[y * w + x] = S.Sel.D[(long)Math.Min(S.H - 1, y << k) * S.W + Math.Min(S.W - 1, x << k)]; }
            Rect r = box != null ? RectOf(Bounds(S.Sel), 1.0 / (1 << k)) : new Rect(w * 0.12, h * 0.1, w * 0.76, h * 0.84); var place = new float[n]; var p = new float[n]; double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; double dx = (x - cx) / (r.Width / 2), dy = (y - cy) / (r.Height / 2), q = Math.Sqrt(dx * dx + dy * dy); place[i] = box != null ? (box[i] > 127 ? 0.62f : 0.02f) : (float)Math.Max(0.06, Math.Min(0.75, 0.95 - q * 0.6)); p[i] = box != null ? (box[i] > 127 ? 1 : 0) : q < 0.62 ? 1 : x < w * 0.06 || y < h * 0.06 || x > w * 0.94 ? 0 : 0.35f; }
            var bin = new int[n]; for (int i = 0; i < n; i++) bin[i] = (px[i * 4 + 2] >> 4) << 8 | (px[i * 4 + 1] >> 4) << 4 | px[i * 4] >> 4;
            for (int round = 0; round < 8; round++)
            {
                var f = new float[4096]; var b = new float[4096]; double sf = 1, sb = 1; for (int i = 0; i < n; i++) { f[bin[i]] += p[i]; b[bin[i]] += 1 - p[i]; sf += p[i]; sb += 1 - p[i]; } f = Blur3(f); b = Blur3(b); for (int i = 0; i < n; i++) { double pf = (f[bin[i]] + 0.02) / sf, pb = (b[bin[i]] + 0.02) / sb, a = pf / (pf + pb), z = place[i]; p[i] = (float)(a * z / (a * z + (1 - a) * (1 - z))); }
                Render.Gauss(p, w, h, 1, Math.Max(1, 3 - round * 0.3)); for (int i = 0; i < n; i++) { float v = (p[i] - 0.5f) * 2.2f + 0.5f; p[i] = v < 0 ? 0 : v > 1 ? 1 : v; }
            }
            var on = new bool[n]; for (int i = 0; i < n; i++) on[i] = p[i] > 0.5f; Tidy(on, w, h, true); Tidy(on, w, h, false); if (!on.Any(v => v)) throw new InvalidOperationException("No clear subject was found. Draw a rectangle around it first, then try again");
            // finer edges: follow the picture's own edges at a larger size
            int k2 = Math.Max(0, k - 2), w2 = Render.Size(S.W, k2), h2 = Render.Size(S.H, k2), up = 1 << (k - k2); var big = Render.Bytes(S, k2, new Int32Rect(0, 0, w2, h2)); var g = new float[w2 * h2]; var m2 = new float[w2 * h2]; for (int i = 0; i < g.Length; i++) { g[i] = (big[i * 4] * 0.0722f + big[i * 4 + 1] * 0.7152f + big[i * 4 + 2] * 0.2126f) / 255; m2[i] = on[Math.Min(h - 1, i / w2 / up) * w + Math.Min(w - 1, i % w2 / up)] ? 1 : 0; } Follow(m2, g, w2, h2, 3 * up, 0.0004f);
            var m = new byte[(long)S.W * S.H]; double inv = 1.0 / (1 << k2); Par.Rows(0, S.H, (a, b) => { for (int y = a; y < b; y++) for (int x = 0; x < S.W; x++) { double u = Math.Max(0, (x + 0.5) * inv - 0.5), v = Math.Max(0, (y + 0.5) * inv - 0.5); int iu = Math.Min(w2 - 1, (int)u), iv = Math.Min(h2 - 1, (int)v), ju = Math.Min(w2 - 1, iu + 1), jv = Math.Min(h2 - 1, iv + 1); double fu = u - iu, fv = v - iv, q = (m2[iv * w2 + iu] * (1 - fu) + m2[iv * w2 + ju] * fu) * (1 - fv) + (m2[jv * w2 + iu] * (1 - fu) + m2[jv * w2 + ju] * fu) * fv; q = (q - 0.5) * 2.2 + 0.5; m[(long)y * S.W + x] = (byte)(255 * Math.Max(0, Math.Min(1, q))); } }); Combine(m, mode);
        }
        static Rect RectOf(Int32Rect r, double k) { return new Rect(r.X * k, r.Y * k, Math.Max(1, r.Width * k), Math.Max(1, r.Height * k)); }
        static float[] Blur3(float[] a) { foreach (int st in new[] { 1, 16, 256 }) { var o = new float[4096]; for (int i = 0; i < 4096; i++) { int c = i / st & 15; o[i] = a[i] * 0.5f + (c > 0 ? a[i - st] * 0.25f : 0) + (c < 15 ? a[i + st] * 0.25f : 0); } a = o; } return a; }
        // Removes small islands (of selected or, for holes, of unselected places).
        static void Tidy(bool[] on, int w, int h, bool want)
        {
            var id = new int[on.Length]; var size = new List<int> { 0 }; var st = new Stack<int>(); for (int s = 0; s < on.Length; s++) { if (on[s] != want || id[s] != 0) continue; int me = size.Count, c = 0; st.Push(s); id[s] = me; while (st.Count > 0) { int i = st.Pop(), x = i % w, y = i / w; c++; if (x > 0 && on[i - 1] == want && id[i - 1] == 0) { id[i - 1] = me; st.Push(i - 1); } if (x < w - 1 && on[i + 1] == want && id[i + 1] == 0) { id[i + 1] = me; st.Push(i + 1); } if (y > 0 && on[i - w] == want && id[i - w] == 0) { id[i - w] = me; st.Push(i - w); } if (y < h - 1 && on[i + w] == want && id[i + w] == 0) { id[i + w] = me; st.Push(i + w); } } size.Add(c); }
            int most = size.Max(); for (int i = 0; i < on.Length; i++) if (id[i] != 0 && size[id[i]] < most * (want ? 0.2 : 0.06)) on[i] = !want;
        }
        // Makes a mask follow the edges of a grey picture.
        static void Follow(float[] m, float[] g, int w, int h, int r, float eps)
        {
            int n = w * h; Func<Func<int, float>, float[]> mean = q => { var a = new float[n]; Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) a[i] = q(i); }); Render.Box(a, w, h, 1, r); return a; }; var mg = mean(i => g[i]); var mm = mean(i => m[i]); var gg = mean(i => g[i] * g[i]); var gm = mean(i => g[i] * m[i]); for (int i = 0; i < n; i++) { float a = (gm[i] - mg[i] * mm[i]) / (gg[i] - mg[i] * mg[i] + eps); mm[i] -= a * mg[i]; gm[i] = a; } Render.Box(gm, w, h, 1, r); Render.Box(mm, w, h, 1, r); for (int i = 0; i < n; i++) m[i] = Math.Max(0, Math.Min(1, gm[i] * g[i] + mm[i]));
        }
        // Cuts the background away with a mask, so that it can be brought back.
        public void CutOut() { if (S.Sel == null) Subject(0); Aim(Bounds(S.Sel), S.Sel.D); var n = S.Now; n.Mask = S.Sel.Copy(); n.MaskOn = true; n.Locked = false; S.Sel = null; }

        // ---------- filling ----------
        public void Pattern(int kind, double size, Color c, double opacity) { var s = new Stroke(this, new Brush { Mode = "paint", Opacity = opacity }); s.Shade = (x, y) => Color.FromArgb((byte)(c.A * More.Tile(kind, x + 0.5, y + 0.5, Math.Max(2, size), 1)), c.R, c.G, c.B); s.Cover(null); s.End(); }
        // Draws a line along the selection's edge on a new layer.
        public void Outline(double px, Color c) { NeedSel(); var was = S.Sel; Border(px); if (S.Sel == null) { S.Sel = was; return; } Top(); NewLayer("Outline"); FillSel(new Brush { Color = c }); S.Sel = was; }
        public Layer Fill(Color c) { var l = AddShape(new ShapeInfo { Kind = "rect", W = S.W, H = S.H, Fill = c.ToString(), Line = 0 }, 0, 0); l.Name = Free("Colour"); return l; }

        // ---------- light from the histogram ----------
        double[] Shares() { int k = 0; while ((long)(S.W >> k) * (S.H >> k) > 400000) k++; var b = Render.Bytes(S, k, new Int32Rect(0, 0, Render.Size(S.W, k), Render.Size(S.H, k))); var h = new double[256]; double n = 0; for (int i = 0; i < b.Length; i += 4) if (b[i + 3] > 200) { h[(int)(b[i] * 0.0722 + b[i + 1] * 0.7152 + b[i + 2] * 0.2126)]++; n++; } double s = 0; for (int i = 0; i < 256; i++) { s += h[i]; h[i] = n > 0 ? s / n : (i + 1) / 256.0; } return h; }
        // Spreads the tones evenly, with a curve that can be changed afterwards.
        public void Equalize(double amount = 60) { var h = Shares(); if (S.Sel == null) Top(); var l = NewAdjust("light"); l.Name = Free("Even tones"); var p = new List<Point>(); for (int i = 0; i <= 8; i++) { double x = i / 8.0, y = h[Math.Min(255, i * 32)]; p.Add(new Point(x, i == 0 ? 0 : i == 8 ? 1 : x + (y - x) * amount / 100)); } l.A.Curves["rgb"] = p; }
        public void AutoLevels() { var h = Shares(); int lo = 0, hi = 255; while (lo < 250 && h[lo] < 0.004) lo++; while (hi > lo + 5 && h[hi - 1] > 0.996) hi--; double mid = 0; for (int i = 0; i < 256; i++) mid += 1 - h[i]; mid /= 256; double m = Math.Max(0.05, Math.Min(0.95, (mid * 255 - lo) / Math.Max(1, hi - lo))); if (S.Sel == null) Top(); var l = NewAdjust("levels"); l.A["black"] = lo; l.A["white"] = hi; l.A["gamma"] = Math.Round(Math.Max(0.6, Math.Min(1.8, Math.Log(m) / Math.Log(0.46))), 2); }

        // ---------- layers ----------
        void Solid(Layer n) { if (n == null || n.P == null) throw new InvalidOperationException("Choose a picture layer"); }
        public void FlipLayer(bool across)
        {
            var n = S.Now; Solid(n); if (n.Mask != null) { var r = Placed(n); var m = across ? new Matrix(-1, 0, 0, 1, r.X * 2 + r.Width, 0) : new Matrix(1, 0, 0, -1, 0, r.Y * 2 + r.Height); m.Invert(); n.Mask = new Pix(S.W, S.H, 1, Resample(n.Mask, S.W, S.H, m)); }
            n.T = null; n.Sh = null; n.Src = null; n.Kind = "pixels"; var b = n.Box(); int w = n.P.W, h = n.P.H; var s = n.P.D; var o = new byte[s.Length]; int sx = 2 * b.X + b.Width - 1, sy = 2 * b.Y + b.Height - 1; Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { int u = across ? sx - x : x, v = across ? y : sy - y; if (u < 0 || v < 0 || u >= w || v >= h) continue; long i = ((long)y * w + x) * 4, j = ((long)v * w + u) * 4; for (int c = 0; c < 4; c++) o[i + c] = s[j + c]; } }); n.P = new Pix(w, h, 4, o);
        }
        // Where the layer's picture lies on the page.
        public Rect Placed(Layer n) { var b = n.Box(); return new Rect(n.X + b.X, n.Y + b.Y, b.Width, b.Height); }
        public void Align(string how)
        {
            var n = S.Now; Solid(n); if (n.Locked) throw new InvalidOperationException("This layer is locked"); var r = Placed(n); if (r.Width == 0) return; var a = S.Sel != null ? RectOf(Bounds(S.Sel), 1) : new Rect(0, 0, S.W, S.H); double dx = 0, dy = 0;
            switch (how) { case "left": dx = a.X - r.X; break; case "right": dx = a.Right - r.Right; break; case "centre": dx = a.X + a.Width / 2 - r.X - r.Width / 2; break; case "top": dy = a.Y - r.Y; break; case "bottom": dy = a.Bottom - r.Bottom; break; case "middle": dy = a.Y + a.Height / 2 - r.Y - r.Height / 2; break; default: throw new ArgumentException("Align left, centre, right, top, middle or bottom"); }
            int ix = (int)Math.Round(dx), iy = (int)Math.Round(dy); n.X += ix; n.Y += iy; n.CX += ix; n.CY += iy;
        }
        // Pulls the corners of the layer to four places: top left, top right, bottom right, bottom left.
        public void Distort(Point[] q)
        {
            var n = S.Now; Solid(n); for (int i = 0; i < 4; i++) if (Vector.CrossProduct(q[(i + 1) % 4] - q[i], q[(i + 2) % 4] - q[(i + 1) % 4]) <= 0) throw new ArgumentException("The corners must go round in order and must not cross"); var b = n.Box(); if (b.Width == 0) throw new InvalidOperationException("This layer is empty"); if (n.Locked) n.Locked = false;
            var m = Homo(q); var inv = Inv(m); double x0 = Math.Max(-S.W, Math.Floor(q.Min(p => p.X))), y0 = Math.Max(-S.H, Math.Floor(q.Min(p => p.Y))), x1 = Math.Min(S.W * 2, Math.Ceiling(q.Max(p => p.X))), y1 = Math.Min(S.H * 2, Math.Ceiling(q.Max(p => p.Y))); int w = (int)Math.Max(1, x1 - x0), h = (int)Math.Max(1, y1 - y0); var o = new byte[(long)w * h * 4]; var s = n.P; int bx = b.X, by = b.Y;
            double area = Math.Abs(Vector.CrossProduct(q[2] - q[0], q[3] - q[1])) / 2, sc = Math.Sqrt((double)b.Width * b.Height / Math.Max(1, area)); int k = 0; while (k + 1 < s.L.Count && sc > 1.6 * (1 << k)) k++; double f0 = 1.0 / (1 << k); int sw = s.LW[k], sh = s.LH[k]; var d = s.L[k];
            Par.Rows(0, h, (ya, yb) => { for (int y = ya; y < yb; y++) for (int x = 0; x < w; x++) { double X = x + x0 + 0.5, Y = y + y0 + 0.5, z = inv[6] * X + inv[7] * Y + inv[8], u = (inv[0] * X + inv[1] * Y + inv[2]) / z, v = (inv[3] * X + inv[4] * Y + inv[5]) / z; if (!(u > -0.01) || !(v > -0.01) || u > 1.01 || v > 1.01) continue; double px = (bx + u * b.Width) * f0 - 0.5, py = (by + v * b.Height) * f0 - 0.5; if (px < bx * f0 - 1.5 || py < by * f0 - 1.5 || px > (bx + b.Width) * f0 + 0.5 || py > (by + b.Height) * f0 + 0.5) continue; int ix = (int)Math.Floor(px), iy = (int)Math.Floor(py); double fx = px - ix, fy = py - iy; long j = ((long)y * w + x) * 4; for (int c = 0; c < 4; c++) { double t = 0; for (int e = 0; e < 2; e++) for (int g = 0; g < 2; g++) { int xx = ix + g, yy = iy + e; if (xx < 0 || yy < 0 || xx >= sw || yy >= sh) continue; t += d[((long)yy * sw + xx) * 4 + c] * (g == 0 ? 1 - fx : fx) * (e == 0 ? 1 - fy : fy); } o[j + c] = (byte)(t + 0.5); } } });
            n.T = null; n.Sh = null; n.Src = null; n.Kind = "pixels"; n.P = new Pix(w, h, 4, o); n.X = (int)x0; n.Y = (int)y0;
        }
        // From the unit square to four corners, as a 3 by 3 table.
        public static double[] Homo(Point[] q) { double sx = q[0].X - q[1].X + q[2].X - q[3].X, sy = q[0].Y - q[1].Y + q[2].Y - q[3].Y, dx1 = q[1].X - q[2].X, dx2 = q[3].X - q[2].X, dy1 = q[1].Y - q[2].Y, dy2 = q[3].Y - q[2].Y, dt = dx1 * dy2 - dx2 * dy1, g = (sx * dy2 - dx2 * sy) / dt, k = (dx1 * sy - sx * dy1) / dt; return new[] { q[1].X - q[0].X + g * q[1].X, q[3].X - q[0].X + k * q[3].X, q[0].X, q[1].Y - q[0].Y + g * q[1].Y, q[3].Y - q[0].Y + k * q[3].Y, q[0].Y, g, k, 1 }; }
        static double[] Inv(double[] m) { double a = m[0], b = m[1], c = m[2], d = m[3], e = m[4], f = m[5], g = m[6], h = m[7], i = m[8], t = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g); return new[] { (e * i - f * h) / t, (c * h - b * i) / t, (b * f - c * e) / t, (f * g - d * i) / t, (a * i - c * g) / t, (c * d - a * f) / t, (d * h - e * g) / t, (b * g - a * h) / t, (a * e - b * d) / t }; }

        // ---------- groups and clipping ----------
        public void Clip() { var n = S.Now; int i = S.Active; if (n == null) return; if (!n.Clip) { int j = i - 1; while (j >= 0 && S.Layers[j].Clip) j--; if (j < 0 || S.Layers[j].A != null) throw new InvalidOperationException("There must be a picture layer below this one"); } n.Clip = !n.Clip; }
        public string NewGroup(string name = null) { var n = S.Now; if (n == null) return null; if (n.Group != null) throw new InvalidOperationException("This layer is already in a group"); if (string.IsNullOrWhiteSpace(name)) { int i = 1; while (S.Groups.ContainsKey("Group " + i)) i++; name = "Group " + i; } if (S.Groups.ContainsKey(name)) throw new ArgumentException("There is already a group called '" + name + "'"); S.Groups[name] = new GroupInfo(); n.Group = name; int k = S.Active; while (k + 1 < S.Layers.Count && S.Layers[k + 1].Clip) S.Layers[++k].Group = name; return name; }
        public void Ungroup(string name) { foreach (var l in S.Layers) if (l.Group == name) l.Group = null; S.Groups.Remove(name); }
        public void RenameGroup(string a, string b) { if (a == b || string.IsNullOrWhiteSpace(b)) return; if (S.Groups.ContainsKey(b)) throw new ArgumentException("There is already a group called '" + b + "'"); S.Groups[b] = S.Groups[a]; S.Groups.Remove(a); foreach (var l in S.Layers) if (l.Group == a) l.Group = b; }
        public void MergeGroup(string name) { int i = S.Layers.FindIndex(l => l.Group == name); if (i < 0) return; var g = S.Groups[name]; bool v = g.Visible; g.Visible = true; double op = g.Opacity; int bl = g.Blend; g.Opacity = 1; g.Blend = 0; var p = new Pix(S.W, S.H, 4, Render.Flat(S, l => l.Group == name)); S.Layers.RemoveAll(l => l.Group == name); S.Groups.Remove(name); var made = new Layer { Name = name, P = p, Opacity = op, Blend = bl, Visible = v }; Tight(made); S.Layers.Insert(Math.Min(i, S.Layers.Count), made); S.Active = S.Layers.IndexOf(made); }
        void TidyGroups() { foreach (var k in S.Groups.Keys.ToList()) if (S.Layers.All(l => l.Group != k)) S.Groups.Remove(k); }
        // Draws a layer's style into its pixels.
        public void BakeStyle() { var n = S.Now; Solid(n); if (n.Fx == null || !n.Fx.Any) throw new InvalidOperationException("This layer has no style"); double op = n.Opacity; int bl = n.Blend; bool clip = n.Clip; var mask = n.Mask; string gr = n.Group; var one = new State { W = S.W, H = S.H }; var c = n.Copy(); c.Opacity = 1; c.Blend = 0; c.Clip = false; c.Group = null; c.Visible = true; one.Layers.Add(c); n.P = new Pix(S.W, S.H, 4, Render.Flat(one)); n.X = n.Y = 0; n.T = null; n.Sh = null; n.Src = null; n.Kind = "pixels"; n.Fx = null; n.Mask = null; Tight(n); }

        // ---------- the picture as it was opened ----------
        Pix first; public Pix First { get { if (first == null) { if (Path == "" || !File.Exists(Path) || Path.EndsWith(".aioedit", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("The original photo is not there to paint from"); int w, h; var p = Read(Photos.Load(Path).Image, out w, out h); if (w != S.W || h != S.H) throw new InvalidOperationException("The original can be painted back only while the picture has its first size"); first = new Pix(w, h, 4, p); } if (first.W != S.W || first.H != S.H) throw new InvalidOperationException("The original can be painted back only while the picture has its first size"); return first; } }

        // ---------- shapes ----------
        public static readonly string[] Shapes = { "rect", "ellipse", "line", "arrow", "triangle", "polygon", "star", "heart", "bubble", "diamond", "cross", "ring", "burst", "drop" }, ShapeNames = { "Rectangle", "Ellipse", "Line", "Arrow", "Triangle", "Polygon", "Star", "Heart", "Speech bubble", "Diamond", "Cross", "Ring", "Burst", "Drop" };
        public static Geometry Outline(ShapeInfo s)
        {
            double w = Math.Max(1, s.W) / 2, h = Math.Max(1, s.H) / 2; Func<IEnumerable<Point>, Geometry> poly = p => { var g = new StreamGeometry(); using (var c = g.Open()) { var a = p.ToArray(); c.BeginFigure(a[0], true, true); c.PolyLineTo(a.Skip(1).ToList(), true, true); } return g; }; int n = Math.Max(3, Math.Min(60, s.Points)); Func<int, double, double, Point> at = (i, of, k) => { double a = 2 * Math.PI * i / of - Math.PI / 2; return new Point(Math.Cos(a) * w * k, Math.Sin(a) * h * k); };
            switch (s.Kind)
            {
                case "triangle": return poly(new[] { new Point(0, -h), new Point(w, h), new Point(-w, h) }); case "diamond": return poly(new[] { new Point(0, -h), new Point(w, 0), new Point(0, h), new Point(-w, 0) }); case "polygon": return poly(Enumerable.Range(0, n).Select(i => at(i, n, 1))); case "star": return poly(Enumerable.Range(0, n * 2).Select(i => at(i, n * 2, i % 2 == 0 ? 1 : s.Deep))); case "burst": { int z = Math.Max(12, n * 3); return poly(Enumerable.Range(0, z * 2).Select(i => at(i, z * 2, i % 2 == 0 ? 1 : 0.8))); }
                case "cross": { double a = w / 3, b = h / 3; return poly(new[] { new Point(-a, -h), new Point(a, -h), new Point(a, -b), new Point(w, -b), new Point(w, b), new Point(a, b), new Point(a, h), new Point(-a, h), new Point(-a, b), new Point(-w, b), new Point(-w, -b), new Point(-a, -b) }); }
                case "ring": return new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(), w, h), new EllipseGeometry(new Point(), w * s.Deep, h * s.Deep));
                case "heart": { var g = Geometry.Parse("M0,0.95 C-0.35,0.62 -1,0.18 -1,-0.36 C-1,-0.76 -0.72,-0.95 -0.48,-0.95 C-0.25,-0.95 -0.08,-0.8 0,-0.58 C0.08,-0.8 0.25,-0.95 0.48,-0.95 C0.72,-0.95 1,-0.76 1,-0.36 C1,0.18 0.35,0.62 0,0.95 Z").Clone(); g.Transform = new ScaleTransform(w, h / 0.95); return g; }
                case "drop": { var g = Geometry.Parse("M0,-1 C0.25,-0.45 0.75,0 0.75,0.42 A0.75,0.58 0 0 1 -0.75,0.42 C-0.75,0 -0.25,-0.45 0,-1 Z").Clone(); g.Transform = new ScaleTransform(w / 0.75, h); return g; }
                case "bubble": { double r = Math.Min(Math.Min(w, h) * 0.6, s.Round > 0 ? s.Round : Math.Min(w, h) * 0.35), b = h * 0.62; return new CombinedGeometry(GeometryCombineMode.Union, new RectangleGeometry(new Rect(-w, -h, w * 2, h + b), r, r), poly(new[] { new Point(-w * 0.55, b - 2), new Point(-w * 0.12, b - 2), new Point(-w * 0.62, h) })); }
            } return null;
        }
        // Bends drawn text into an arch. bend is -100 to 100.
        public static Geometry Arch(Geometry g, double bend)
        {
            var r = g.Bounds; if (r.IsEmpty || Math.Abs(bend) < 0.5) return g; double an = Math.Abs(bend) / 100 * Math.PI * 1.6, R = r.Width / an, cx = r.X + r.Width / 2, mid = r.Y + r.Height / 2; int sg = bend > 0 ? 1 : -1; Func<Point, Point> f = p => { double a = (p.X - cx) / R, q = R - sg * (p.Y - mid); return new Point(cx + Math.Sin(a) * q, mid + sg * (R - Math.Cos(a) * q)); };
            var flat = g.GetFlattenedPathGeometry(Math.Max(0.05, r.Height / 400), ToleranceType.Absolute); var o = new StreamGeometry { FillRule = flat.FillRule }; using (var c = o.Open()) foreach (var fg in flat.Figures) { var a = fg.StartPoint; c.BeginFigure(f(a), true, true); foreach (var s in fg.Segments) { var pts = s is PolyLineSegment ? ((PolyLineSegment)s).Points.ToArray() : s is LineSegment ? new[] { ((LineSegment)s).Point } : new Point[0]; foreach (var p in pts) { int n = (int)Math.Max(1, Math.Min(40, (p - a).Length / (r.Height / 12 + 0.01))); for (int i = 1; i <= n; i++) c.LineTo(f(a + (p - a) * i / n), true, true); a = p; } } } return o;
        }

        // ---------- several photos into one ----------
        public static readonly string[] Joins = { "light", "focus", "clean", "average", "trails" };
        // light: the best lit parts of a bracket. focus: the sharpest parts. clean: removes what moves. average: less noise. trails: the brightest of all.
        public static Doc Join(IList<string> files, string how, bool align = true, Action<double> done = null)
        {
            if (!Joins.Contains(how)) throw new ArgumentException("Joining works as: " + string.Join(", ", Joins)); if (files.Count < 2) throw new ArgumentException("Choose two photos or more"); if (files.Count > 20) throw new ArgumentException("Choose up to 20 photos"); if (how == "clean" && files.Count < 3) throw new ArgumentException("Removing what moves needs three photos or more"); int w, h; var p0 = Read(Photos.Load(files[0]).Image, out w, out h); double most = how == "clean" ? Math.Min(16e6, 700e6 / 3 / files.Count) : 20e6; most = Math.Min(most, Math.Max(2e6, Photos.FreeMemory() * 0.5 / 55)); double k = Math.Min(1, Math.Sqrt(most / ((double)w * h))); int nw = Math.Max(1, (int)(w * k)), nh = Math.Max(1, (int)(h * k));   // smaller when little memory is free
            Func<byte[], int, int, byte[]> fit = (d, dw, dh) => { if (dw == nw && dh == nh) return d; if (Math.Abs((double)dw / dh - (double)w / h) > 0.02) throw new InvalidOperationException("The photos must have the same shape"); return Resample(new Pix(dw, dh, 4, d), nw, nh, new Matrix((double)dw / nw, 0, 0, (double)dh / nh, 0, 0)); };
            var one = fit(p0, w, h); p0 = null; var guide = align ? Marks(one, nw, nh) : null; long n = (long)nw * nh; byte[] all = null; float[] sum = null; byte[] top = null; Fuse fuse = null; if (how == "clean") all = new byte[n * 3 * files.Count]; else if (how == "average") sum = new float[n * 3]; else if (how == "trails") top = new byte[n * 4]; else fuse = new Fuse(nw, nh, how == "focus"); int cnt = files.Count;
            for (int i = 0; i < cnt; i++)
            {
                byte[] d; if (i == 0) d = one; else { int dw, dh; var raw = Read(Photos.Load(files[i]).Image, out dw, out dh); d = fit(raw, dw, dh); raw = null; if (align) { var mv = Shift(guide, Marks(d, nw, nh)); if (mv.Item1 != 0 || mv.Item2 != 0) d = Moved(d, nw, nh, mv.Item1, mv.Item2); } } one = null; int at = i;
                if (how == "clean") Par.Rows(0, nh, (a, b) => { for (long x = (long)a * nw; x < (long)b * nw; x++) for (int c = 0; c < 3; c++) all[(x * 3 + c) * cnt + at] = d[x * 4 + c]; }); else if (how == "average") Par.Rows(0, nh, (a, b) => { for (long x = (long)a * nw; x < (long)b * nw; x++) for (int c = 0; c < 3; c++) sum[x * 3 + c] += d[x * 4 + c]; }); else if (how == "trails") Par.Rows(0, nh, (a, b) => { for (long x = (long)a * nw * 4; x < (long)b * nw * 4; x++) if (d[x] > top[x]) top[x] = d[x]; }); else fuse.Add(d); if (done != null) done((i + 1.0) / (cnt + 0.3));
            }
            var o = new byte[n * 4]; if (how == "clean") Par.Rows(0, nh, (a, b) => { var v = new byte[cnt]; for (long x = (long)a * nw; x < (long)b * nw; x++) { for (int c = 0; c < 3; c++) { Buffer.BlockCopy(all, (int)((x * 3 + c) * cnt), v, 0, cnt); Array.Sort(v); o[x * 4 + c] = cnt % 2 == 1 ? v[cnt / 2] : (byte)((v[cnt / 2 - 1] + v[cnt / 2] + 1) / 2); } o[x * 4 + 3] = 255; } }); else if (how == "average") Par.Rows(0, nh, (a, b) => { for (long x = (long)a * nw; x < (long)b * nw; x++) { for (int c = 0; c < 3; c++) o[x * 4 + c] = (byte)(sum[x * 3 + c] / cnt + 0.5f); o[x * 4 + 3] = 255; } }); else if (how == "trails") { o = top; for (long x = 3; x < o.Length; x += 4) o[x] = 255; } else o = fuse.Result();
            var r = new Doc { Path = "" }; r.Start(new Pix(nw, nh, 4, o)); r.S.Layers[0].Name = "Joined photos"; return r;
        }
        // Outlines at several sizes, for lining photos up even when their brightness differs.
        static List<Tuple<float[], int, int>> Marks(byte[] d, int w, int h)
        {
            var p = new Pix(w, h, 4, d); var l = new List<Tuple<float[], int, int>>(); for (int k = p.L.Count - 1; k >= 0; k--) { int a = p.LW[k], b = p.LH[k]; if (Math.Max(a, b) < 40) continue; if (Math.Max(a, b) > 1700) break; var s = p.L[k]; var g = new float[a * b]; for (int i = 0; i < g.Length; i++) g[i] = (float)Math.Log(1 + s[i * 4] * 0.07 + s[i * 4 + 1] * 0.72 + s[i * 4 + 2] * 0.21); var e = new float[a * b]; for (int y = 1; y < b - 1; y++) for (int x = 1; x < a - 1; x++) { float gx = g[y * a + x + 1] - g[y * a + x - 1], gy = g[(y + 1) * a + x] - g[(y - 1) * a + x]; e[y * a + x] = Math.Min(0.6f, (float)Math.Sqrt(gx * gx + gy * gy)); } l.Add(Tuple.Create(e, a, b)); } l.Add(Tuple.Create((float[])null, w, h)); return l;
        }
        static Tuple<int, int> Shift(List<Tuple<float[], int, int>> a, List<Tuple<float[], int, int>> b)
        {
            int mx = 0, my = 0; double lastW = 0; for (int i = 0; i < a.Count - 1; i++) { var A = a[i].Item1; var B = b[i].Item1; int w = a[i].Item2, h = a[i].Item3; if (lastW > 0) { double k = w / lastW; mx = (int)Math.Round(mx * k); my = (int)Math.Round(my * k); } lastW = w; int r = i == 0 ? Math.Max(3, w / 10) : 2, cx = mx, cy = my, st = w > 700 ? 2 : 1; double best = -1; for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) { int ox = cx + dx, oy = cy + dy; double s = 0, qa = 1e-6, qb = 1e-6; for (int y = Math.Max(0, -oy); y < Math.Min(h, h - oy); y += st) for (int x = Math.Max(0, -ox); x < Math.Min(w, w - ox); x += st) { float u = A[y * w + x], v = B[(y + oy) * w + x + ox]; s += u * v; qa += u * u; qb += v * v; } s /= Math.Sqrt(qa * qb); if (s > best) { best = s; mx = ox; my = oy; } } }
            double f = a[a.Count - 1].Item2 / Math.Max(1, lastW); return Tuple.Create((int)Math.Round(mx * f), (int)Math.Round(my * f));
        }
        static byte[] Moved(byte[] d, int w, int h, int mx, int my) { var o = new byte[d.Length]; Par.Rows(0, h, (a, b) => { for (int y = a; y < b; y++) { int v = Math.Max(0, Math.Min(h - 1, y + my)); for (int x = 0; x < w; x++) { int u = Math.Max(0, Math.Min(w - 1, x + mx)); long i = ((long)y * w + x) * 4, j = ((long)v * w + u) * 4; o[i] = d[j]; o[i + 1] = d[j + 1]; o[i + 2] = d[j + 2]; o[i + 3] = 255; } } }); return o; }
        // Blends photos size by size, so that no joins show.
        class Fuse
        {
            readonly int[] W, H; readonly float[][] sum, wt; readonly bool sharp; public Fuse(int w, int h, bool focus) { sharp = focus; var a = new List<int> { w }; var b = new List<int> { h }; while (Math.Min(w, h) > 12) { w = (w + 1) / 2; h = (h + 1) / 2; a.Add(w); b.Add(h); } W = a.ToArray(); H = b.ToArray(); sum = W.Select((x, i) => new float[(long)x * H[i] * 3]).ToArray(); wt = W.Select((x, i) => new float[(long)x * H[i]]).ToArray(); }
            static float[] Half(float[] s, int w, int h, int ch) { int a = (w + 1) / 2, b = (h + 1) / 2; var o = new float[(long)a * b * ch]; Par.Rows(0, b, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < a; x++) for (int c = 0; c < ch; c++) { float v = 0, q = 0; for (int e = -1; e <= 2; e++) { int yy = Math.Max(0, Math.Min(h - 1, y * 2 + e)); float ky = e == 0 || e == 1 ? 3 : 1; for (int f = -1; f <= 2; f++) { int xx = Math.Max(0, Math.Min(w - 1, x * 2 + f)); float k = ky * (f == 0 || f == 1 ? 3 : 1); v += s[((long)yy * w + xx) * ch + c] * k; q += k; } } o[((long)y * a + x) * ch + c] = v / q; } }); return o; }
            static float Up(float[] s, int w, int h, int x, int y, int c) { float u = (x - 0.5f) / 2, v = (y - 0.5f) / 2; if (u < 0) u = 0; if (v < 0) v = 0; int a = (int)u, b = (int)v, a1 = Math.Min(w - 1, a + 1), b1 = Math.Min(h - 1, b + 1); a = Math.Min(w - 1, a); b = Math.Min(h - 1, b); float fu = u - (int)u, fv = v - (int)v; return (s[((long)b * w + a) * 3 + c] * (1 - fu) + s[((long)b * w + a1) * 3 + c] * fu) * (1 - fv) + (s[((long)b1 * w + a) * 3 + c] * (1 - fu) + s[((long)b1 * w + a1) * 3 + c] * fu) * fv; }
            public void Add(byte[] d)
            {
                int w = W[0], h = H[0]; var p = new float[(long)w * h * 3]; var k = new float[(long)w * h]; Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w; i < (long)y1 * w; i++) for (int c = 0; c < 3; c++) p[i * 3 + c] = d[i * 4 + c] / 255f; });
                Func<long, float> lum = i => p[i * 3] * 0.0722f + p[i * 3 + 1] * 0.7152f + p[i * 3 + 2] * 0.2126f; Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { long i = (long)y * w + x; float m = lum(i), e = Math.Abs(4 * m - lum(y > 0 ? i - w : i) - lum(y < h - 1 ? i + w : i) - lum(x > 0 ? i - 1 : i) - lum(x < w - 1 ? i + 1 : i)); if (sharp) k[i] = e; else { float g = 1, mx = 0, mn = 1; for (int c = 0; c < 3; c++) { float v = p[i * 3 + c]; g *= (float)Math.Exp(-(v - 0.5f) * (v - 0.5f) / 0.08f); mx = Math.Max(mx, v); mn = Math.Min(mn, v); } k[i] = g * (0.2f + mx - mn) * (0.05f + Math.Min(0.4f, e)) + 1e-6f; } } }); if (sharp) { Render.Gauss(k, w, h, 1, Math.Max(2, Math.Max(w, h) / 500.0)); Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w; i < (long)y1 * w; i++) { float v = k[i] * 60; k[i] = v * v * v * v + 1e-7f; } }); }
                for (int l = 0; l < W.Length; l++) { int lw = W[l], lh = H[l]; var np = l + 1 < W.Length ? Half(p, lw, lh, 3) : null; var nk = l + 1 < W.Length ? Half(k, lw, lh, 1) : null; int nw = l + 1 < W.Length ? W[l + 1] : 0, nh = l + 1 < W.Length ? H[l + 1] : 0; var s = sum[l]; var t = wt[l]; var pp = p; var kk = k; Par.Rows(0, lh, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < lw; x++) { long i = (long)y * lw + x; float z = kk[i]; t[i] += z; for (int c = 0; c < 3; c++) s[i * 3 + c] += z * (pp[i * 3 + c] - (np == null ? 0 : Up(np, nw, nh, x, y, c))); } }); p = np; k = nk; }
            }
            public byte[] Result() { float[] r = null; for (int l = W.Length - 1; l >= 0; l--) { int w = W[l], h = H[l]; var o = sum[l]; var t = wt[l]; var up = r; int nw = l + 1 < W.Length ? W[l + 1] : 0, nh = l + 1 < W.Length ? H[l + 1] : 0; Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { long i = (long)y * w + x; float z = 1 / Math.Max(1e-20f, t[i]); for (int c = 0; c < 3; c++) o[i * 3 + c] = o[i * 3 + c] * z + (up == null ? 0 : Up(up, nw, nh, x, y, c)); } }); r = o; } long n = (long)W[0] * H[0]; var b = new byte[n * 4]; for (long i = 0; i < n; i++) { for (int c = 0; c < 3; c++) { float v = r[i * 3 + c] * 255 + 0.5f; b[i * 4 + c] = v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)v; } b[i * 4 + 3] = 255; } return b; }
        }

        // ---------- the same changes for many photos ----------
        // The adjustments and filters over the whole picture, which also suit other photos.
        public List<Layer> Recipe() { return S.Layers.Where(l => l.Visible && l.A != null && l.Mask == null && !l.A.Plain && !l.Clip).Select(l => { var c = l.Copy(); c.Group = null; return c; }).ToList(); }
        // Saves changed copies in a folder and returns how many. Originals are only read.
        public static int Batch(IList<Layer> recipe, IList<string> files, string folder, string ext, int quality, int longest, Func<int, bool> next = null, Action<string, Exception> failed = null)
        {
            Directory.CreateDirectory(folder); int ok = 0; for (int i = 0; i < files.Count; i++)
            {
                if (next != null && !next(i)) break; try
                {
                    var d = Open(files[i]); foreach (var l in recipe) d.S.Layers.Add(l.Copy()); string b = System.IO.Path.GetFileNameWithoutExtension(files[i]), to = System.IO.Path.Combine(folder, b + " edited" + ext); for (int k = 2; File.Exists(to); k++) to = System.IO.Path.Combine(folder, b + " edited " + k + ext); d.Save(to, quality, true, longest); ok++;
                }
                catch (Exception ex) { if (failed != null) failed(files[i], ex); }
            } Pool.Clear(); return ok;
        }

        // ---------- PDF ----------
        // One page that holds the picture as a JPG.
        static void SavePdf(string to, BitmapSource b, int quality)
        {
            byte[] jpg; using (var m = new MemoryStream()) { var e = new JpegBitmapEncoder { QualityLevel = quality }; e.Frames.Add(BitmapFrame.Create(b)); e.Save(m); jpg = m.ToArray(); } double k = Math.Min(14000.0 / Math.Max(b.PixelWidth, b.PixelHeight), 72.0 / 200), w = b.PixelWidth * k, h = b.PixelHeight * k; var inv = System.Globalization.CultureInfo.InvariantCulture; var at = new List<long>();
            using (var f = File.Create(to)) { Action<string> put = s => { var x = System.Text.Encoding.ASCII.GetBytes(s); f.Write(x, 0, x.Length); }; Action<string> obj = s => { at.Add(f.Position); put(at.Count + " 0 obj\n" + s + "\nendobj\n"); }; put("%PDF-1.4\n"); string page = "q " + w.ToString("0.##", inv) + " 0 0 " + h.ToString("0.##", inv) + " 0 0 cm /P Do Q"; obj("<< /Type /Catalog /Pages 2 0 R >>"); obj("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"); obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + w.ToString("0.##", inv) + " " + h.ToString("0.##", inv) + "] /Resources << /XObject << /P 5 0 R >> >> /Contents 4 0 R >>"); obj("<< /Length " + page.Length + " >>\nstream\n" + page + "\nendstream"); at.Add(f.Position); put("5 0 obj\n<< /Type /XObject /Subtype /Image /Width " + b.PixelWidth + " /Height " + b.PixelHeight + " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + jpg.Length + " >>\nstream\n"); f.Write(jpg, 0, jpg.Length); put("\nendstream\nendobj\n"); long x0 = f.Position; put("xref\n0 6\n0000000000 65535 f \n" + string.Concat(at.Select(p => p.ToString("0000000000") + " 00000 n \n")) + "trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n" + x0 + "\n%%EOF\n"); }
        }
    }

    // Brushes that push pixels about: smudge, push, grow, shrink and twirl.
    public class Warper
    {
        const int G = 4; public static readonly string[] Modes = { "smudge", "push", "bloat", "pinch", "twirl" }; readonly Pix P; readonly Patch keep; readonly Brush b; readonly byte[] sel; readonly int w, h, gw, gh; float[] fx, fy; float[] buf; Point? held;
        public Warper(Pix p, Patch k, Brush br, Pix s) { P = p; keep = k; b = br; sel = s == null ? null : s.D; w = p.W; h = p.H; gw = w / G + 2; gh = h / G + 2; if (b.Mode != "smudge") { fx = new float[gw * gh]; fy = new float[gw * gh]; } }
        public Int32Rect Go(Point a, Point p)
        {
            double r = Math.Max(2, b.Size / 2), gap = Math.Max(1, r / (b.Mode == "smudge" ? 6 : 4)), len = (p - a).Length; int n = b.Mode == "smudge" || b.Mode == "push" ? (int)Math.Max(len > 0.01 ? 1 : 0, Math.Ceiling(len / gap)) : (int)Math.Max(1, Math.Ceiling(len / gap)); if (b.Mode == "smudge" && held == null) { Smudge(a, r); }
            for (int i = 1; i <= n; i++) { var at = a + (p - a) * i / n; if (b.Mode == "smudge") Smudge(at, r); else Dab(at, r, (p - a) / n); } int x0 = (int)Math.Max(0, Math.Min(a.X, p.X) - r - G * 2), y0 = (int)Math.Max(0, Math.Min(a.Y, p.Y) - r - G * 2), x1 = (int)Math.Min(w, Math.Max(a.X, p.X) + r + G * 2 + 1), y1 = (int)Math.Min(h, Math.Max(a.Y, p.Y) + r + G * 2 + 1); if (x1 <= x0 || y1 <= y0) return new Int32Rect(); if (b.Mode != "smudge") Draw(x0, y0, x1, y1); var z = new Int32Rect(x0, y0, x1 - x0, y1 - y0); P.Mips(z); return z;
        }
        void Smudge(Point c, double r)
        {
            int d = (int)Math.Ceiling(r * 2) + 2, ox = (int)Math.Round(c.X - d / 2.0), oy = (int)Math.Round(c.Y - d / 2.0); int x0 = Math.Max(0, ox), y0 = Math.Max(0, oy), x1 = Math.Min(w, ox + d), y1 = Math.Min(h, oy + d); if (x1 > x0 && y1 > y0) keep.Keep(x0, y0, x1, y1); bool first = buf == null || buf.Length != d * d * 4; if (first) buf = new float[d * d * 4]; float st = (float)Math.Max(0, Math.Min(0.99, b.Opacity * 0.98));
            Par.Rows(0, d, (a0, a1) => { for (int y = a0; y < a1; y++) for (int x = 0; x < d; x++) { int X = Math.Max(0, Math.Min(w - 1, ox + x)), Y = Math.Max(0, Math.Min(h - 1, oy + y)); long i = ((long)Y * w + X) * 4; int j = (y * d + x) * 4; bool real = X == ox + x && Y == oy + y; if (first) { for (int q = 0; q < 4; q++) buf[j + q] = P.D[i + q]; continue; } double dx = X + 0.5 - c.X, dy = Y + 0.5 - c.Y, e = Math.Sqrt(dx * dx + dy * dy) / r; float k = e >= 1 ? 0 : (float)(e <= b.Hard ? 1 : 1 - (e - b.Hard) / (1 - Math.Min(0.99, b.Hard))); if (sel != null && real) k *= sel[(long)Y * w + X] / 255f; for (int q = 0; q < 4; q++) { float cur = P.D[i + q], v = cur + (buf[j + q] - cur) * k * st; buf[j + q] = k > 0 ? v : cur; if (real && k > 0) P.D[i + q] = (byte)(v + 0.5f); } } }); held = c;
        }
        static float Get(float[] f, int gw, int gh, float x, float y) { if (x < 0) x = 0; if (y < 0) y = 0; if (x > gw - 1.001f) x = gw - 1.001f; if (y > gh - 1.001f) y = gh - 1.001f; int a = (int)x, b = (int)y; float u = x - a, v = y - b; int i = b * gw + a; return (f[i] * (1 - u) + f[i + 1] * u) * (1 - v) + (f[i + gw] * (1 - u) + f[i + gw + 1] * u) * v; }
        void Dab(Point c, double r, Vector mv)
        {
            int x0 = (int)Math.Max(0, (c.X - r) / G), y0 = (int)Math.Max(0, (c.Y - r) / G), x1 = (int)Math.Min(gw - 1, (c.X + r) / G + 1), y1 = (int)Math.Min(gh - 1, (c.Y + r) / G + 1); if (x1 < x0 || y1 < y0) return; int nw = x1 - x0 + 1, nh = y1 - y0 + 1; var tx = new float[nw * nh]; var ty = new float[nw * nh]; float s = (float)b.Opacity;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float X = x * G, Y = y * G, dx = X - (float)c.X, dy = Y - (float)c.Y, e = (dx * dx + dy * dy) / (float)(r * r), k = e >= 1 ? 0 : (1 - e) * (1 - e) * s, mx = 0, my = 0; if (b.Mode == "push") { mx = -(float)mv.X * k; my = -(float)mv.Y * k; } else if (b.Mode == "bloat") { mx = -dx * 0.05f * k; my = -dy * 0.05f * k; } else if (b.Mode == "pinch") { mx = dx * 0.05f * k; my = dy * 0.05f * k; } else { float an = -0.06f * k; mx = -dy * an; my = dx * an; } int i = (y - y0) * nw + x - x0; tx[i] = mx + Get(fx, gw, gh, (X + mx) / G, (Y + my) / G); ty[i] = my + Get(fy, gw, gh, (X + mx) / G, (Y + my) / G); }
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int i = (y - y0) * nw + x - x0; fx[y * gw + x] = tx[i]; fy[y * gw + x] = ty[i]; }
        }
        void Draw(int x0, int y0, int x1, int y1)
        {
            keep.Keep(x0, y0, x1, y1); Par.Rows(y0, y1, (a, z) => { for (int y = a; y < z; y++) for (int x = x0; x < x1; x++) { float gx = x / (float)G, gy = y / (float)G, dx = Get(fx, gw, gh, gx, gy), dy = Get(fy, gw, gh, gx, gy); long i = ((long)y * w + x) * 4; if (sel != null) { float k = sel[(long)y * w + x] / 255f; dx *= k; dy *= k; } if (dx == 0 && dy == 0) { for (int c = 0; c < 4; c++) P.D[i + c] = (byte)keep.Old(x, y, c); continue; } float u = Math.Max(0, Math.Min(w - 1.001f, x + dx)), v = Math.Max(0, Math.Min(h - 1.001f, y + dy)); int iu = (int)u, iv = (int)v; float fu = u - iu, fv = v - iv; int ju = Math.Min(w - 1, iu + 1), jv = Math.Min(h - 1, iv + 1); for (int c = 0; c < 4; c++) P.D[i + c] = (byte)((keep.Old(iu, iv, c) * (1 - fu) + keep.Old(ju, iv, c) * fu) * (1 - fv) + (keep.Old(iu, jv, c) * (1 - fu) + keep.Old(ju, jv, c) * fu) * fv + 0.5f); } });
        }
    }
}
