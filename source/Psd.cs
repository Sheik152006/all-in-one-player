// Opens and saves Photoshop files (.psd) with their layers. Text, styles and adjustments of other programs arrive as pixels or are left out.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;

namespace AioPlayer
{
    public static class Psd
    {
        static readonly string[] Keys = { "norm", "dark", "mul ", "idiv", "lite", "scrn", "div ", "lddg", "over", "sLit", "hLit", "diff", "fsub", "fdiv", "hue ", "sat ", "colr", "lum ", "lbrn", "vLit", "lLit", "pLit", "hMix", "smud", "norm", "norm", "dkCl", "lgCl", "diss" };
        class In { public byte[] D; public int P; public int U8() { return D[P++]; } public int U16() { int v = D[P] << 8 | D[P + 1]; P += 2; return v; } public int I16() { return (short)U16(); } public int I32() { int v = D[P] << 24 | D[P + 1] << 16 | D[P + 2] << 8 | D[P + 3]; P += 4; return v; } public string S(int n) { var s = Encoding.GetEncoding(28591).GetString(D, P, n); P += n; return s; } }
        class Rec { public int X, Y, R, B, Opacity, Flags, Clip, Kind = -1, MX, MY, MR, MB, MDef; public string Name, Blend; public List<int[]> Ch = new List<int[]>(); public bool Skipped; }

        // Returns nothing when the file has no layers, or is of a kind that only its flat picture can be used from.
        public static Doc Open(string path, out string note)
        {
            note = null; try { if (new FileInfo(path).Length > int.MaxValue - 100) return null; var i = new In { D = File.ReadAllBytes(path) }; if (i.S(4) != "8BPS" || i.U16() != 1) return null; i.P += 6; int chs = i.U16(), H = i.I32(), W = i.I32(), depth = i.U16(), mode = i.U16(); if (W < 1 || H < 1 || W > 30000 || H > 30000 || (long)W * H > 150000000 || depth != 8 && depth != 16 || mode != 3 && mode != 1) return null; int n = i.I32(); i.P += n; n = i.I32(); i.P += n; int all = i.I32(); if (all == 0) return null; int len = i.I32(), from = i.P; if (len == 0) return null; int count = Math.Abs(i.I16()); if (count == 0 || count > 2000) return null; var recs = new List<Rec>();
                for (int k = 0; k < count; k++)
                {
                    var r = new Rec { Y = i.I32(), X = i.I32(), B = i.I32(), R = i.I32() }; int c = i.U16(); if (c > 60) return null; for (int j = 0; j < c; j++) r.Ch.Add(new[] { i.I16(), i.I32() }); if (i.S(4) != "8BIM") return null; r.Blend = i.S(4); r.Opacity = i.U8(); r.Clip = i.U8(); r.Flags = i.U8(); i.P++; int ex = i.I32(), end = i.P + ex; int ml = i.I32(), mp = i.P; if (ml >= 18) { r.MY = i.I32(); r.MX = i.I32(); r.MB = i.I32(); r.MR = i.I32(); r.MDef = i.U8(); if ((i.U8() & 2) != 0) r.MDef = -1; } i.P = mp + ml; int bl = i.I32(); i.P += bl; int nl = i.U8(); r.Name = i.S(nl); i.P += (4 - (nl + 1) % 4) % 4;
                    while (i.P + 12 <= end) { var sg = i.S(4); if (sg != "8BIM" && sg != "8B64") break; var key = i.S(4); int kl = i.I32(), kp = i.P; if (kl < 0 || kp + kl > end) break; if (key == "luni" && kl >= 4) { int cn = i.I32(); if (cn >= 0 && cn * 2 <= kl - 4) r.Name = Encoding.BigEndianUnicode.GetString(i.D, i.P, cn * 2).TrimEnd('\0'); } else if (key == "lsct" || key == "lsdk") r.Kind = i.I32(); else if (key.Length == 4 && new[] { "levl", "curv", "expA", "vibA", "hue2", "blnc", "phfl", "mixr", "clrL", "nvrt", "post", "thrs", "grdm", "selc", "brit", "SoCo", "GdFl", "PtFl", "blwh" }.Contains(key)) r.Skipped = true; i.P = kp + kl + (kl & 1); } i.P = end; recs.Add(r);
                }
                var s = new State { W = W, H = H }; var inside = new Stack<string>(); var names = new HashSet<string>(); int left = 0; var pend = new List<List<Layer>>();
                foreach (var r in recs)
                {
                    int w = r.R - r.X, h = r.B - r.Y; if (w < 0 || h < 0 || w > 60000 || h > 60000 || (long)w * h > 300000000) return null; byte[] px = w > 0 && h > 0 && r.Kind <= 0 ? new byte[(long)w * h * 4] : null; byte[] mask = null; bool alpha = false; if (px != null) for (long q = 3; q < px.Length; q += 4) px[q] = 255;
                    foreach (var c in r.Ch) { int st = i.P, id = c[0]; if (c[1] >= 2 && st + (long)c[1] <= i.D.Length) { if (px != null && id >= -1 && id < (mode == 1 ? 1 : 3)) { var pl = Plane(i, c[1], w, h, depth); if (id == -1) alpha = true; for (long q = 0; q < pl.Length; q++) if (id == -1) px[q * 4 + 3] = pl[q]; else if (mode == 1) px[q * 4] = px[q * 4 + 1] = px[q * 4 + 2] = pl[q]; else px[q * 4 + 2 - id] = pl[q]; } else if (id == -2 && r.MDef >= 0 && r.MR > r.MX && r.MB > r.MY && (long)(r.MR - r.MX) * (r.MB - r.MY) < 300000000) mask = Plane(i, c[1], r.MR - r.MX, r.MB - r.MY, depth); } i.P = st + c[1]; }
                    if (r.Kind == 3) { pend.Add(new List<Layer>()); continue; }
                    if (r.Kind == 1 || r.Kind == 2) { if (pend.Count == 0) continue; var got = pend[pend.Count - 1]; pend.RemoveAt(pend.Count - 1); if (pend.Count > 0) { if ((r.Flags & 2) != 0) foreach (var g in got) g.Visible = false; pend[pend.Count - 1].AddRange(got); continue; } if (got.Count == 0) continue; string nm = string.IsNullOrWhiteSpace(r.Name) ? "Group" : r.Name, f = nm; for (int z = 2; !names.Add(f); z++) f = nm + " " + z; foreach (var g in got) g.Group = f; s.Groups[f] = new GroupInfo { Visible = (r.Flags & 2) == 0, Opacity = r.Opacity / 255.0, Blend = r.Blend == "pass" ? 0 : Mode(r.Blend), Open = r.Kind == 1 }; continue; }
                    if (px == null) { if (r.Skipped || w == 0) left++; continue; } if (alpha) for (long q = 0; q < px.Length; q += 4) { int a = px[q + 3]; if (a == 255) continue; px[q] = (byte)((px[q] * a + 127) / 255); px[q + 1] = (byte)((px[q + 1] * a + 127) / 255); px[q + 2] = (byte)((px[q + 2] * a + 127) / 255); }
                    var l = new Layer { Name = string.IsNullOrWhiteSpace(r.Name) ? "Layer" : r.Name, P = new Pix(w, h, 4, px), X = r.X, Y = r.Y, Opacity = r.Opacity / 255.0, Blend = Mode(r.Blend), Visible = (r.Flags & 2) == 0, Clip = r.Clip == 1 && s.Layers.Count > 0 };
                    if (mask != null) { var m = new byte[(long)W * H]; if (r.MDef > 0) for (long q = 0; q < m.Length; q++) m[q] = (byte)r.MDef; int mw = r.MR - r.MX; for (int y = Math.Max(0, r.MY); y < Math.Min(H, r.MB); y++) for (int x = Math.Max(0, r.MX); x < Math.Min(W, r.MR); x++) m[(long)y * W + x] = mask[(long)(y - r.MY) * mw + x - r.MX]; l.Mask = new Pix(W, H, 1, m); }
                    s.Layers.Add(l); if (pend.Count > 0) pend[pend.Count - 1].Add(l);
                }
                if (s.Layers.Count == 0) return null; foreach (var l in s.Layers) if (l.Clip) { int at = s.Layers.IndexOf(l) - 1; while (at >= 0 && s.Layers[at].Clip) at--; if (at < 0 || s.Layers[at].Group != l.Group) l.Clip = false; } s.Active = s.Layers.Count - 1; if (left > 0) note = left == 1 ? "One adjustment or empty layer of this file is not supported and was left out" : left + " adjustment or empty layers of this file are not supported and were left out"; return new Doc { Path = path, S = s };
            }
            catch (IndexOutOfRangeException) { return null; } catch (ArgumentException) { return null; } catch (InvalidDataException) { return null; } catch (OverflowException) { return null; } catch (OutOfMemoryException) { return null; } catch (IOException) { return null; }
        }
        static int Mode(string k) { int i = Array.IndexOf(Keys, k); return i < 0 ? 0 : i; }
        static byte[] Plane(In i, int len, int w, int h, int depth)
        {
            int end = i.P + len, kind = i.U16(), bp = depth / 8, row = w * bp; var raw = new byte[(long)row * h]; if (kind == 0) Buffer.BlockCopy(i.D, i.P, raw, 0, (int)Math.Min(raw.Length, end - i.P));
            else if (kind == 1) { int p = i.P + h * 2; for (int y = 0; y < h; y++) { int n = i.U16(), q = y * row, stop = q + row, e = p + n; int s = p; while (s < e && q < stop) { int c = (sbyte)i.D[s++]; if (c >= 0) { int m = Math.Min(c + 1, stop - q); Buffer.BlockCopy(i.D, s, raw, q, m); s += c + 1; q += m; } else if (c != -128) { byte v = i.D[s++]; for (int k = 0; k < 1 - c && q < stop; k++) raw[q++] = v; } } p = e; } }
            else if (kind == 2 || kind == 3) { using (var z = new DeflateStream(new MemoryStream(i.D, i.P + 2, end - i.P - 2), CompressionMode.Decompress)) { int g = 0; while (g < raw.Length) { int k = z.Read(raw, g, raw.Length - g); if (k == 0) break; g += k; } } if (kind == 3) for (int y = 0; y < h; y++) { int q = y * row; if (bp == 1) for (int x = 1; x < w; x++) raw[q + x] += raw[q + x - 1]; else for (int x = 1; x < w; x++) { int v = (raw[q + x * 2] << 8 | raw[q + x * 2 + 1]) + (raw[q + x * 2 - 2] << 8 | raw[q + x * 2 - 1]); raw[q + x * 2] = (byte)(v >> 8); raw[q + x * 2 + 1] = (byte)v; } } } else throw new InvalidDataException();
            if (bp == 1) return raw; var o = new byte[(long)w * h]; for (long k = 0; k < o.Length; k++) o[k] = raw[k * 2]; return o;
        }

        class Out { public MemoryStream M = new MemoryStream(); public void U8(int v) { M.WriteByte((byte)v); } public void U16(int v) { U8(v >> 8); U8(v); } public void I32(int v) { U16(v >> 16); U16(v); } public void S(string s) { var b = Encoding.ASCII.GetBytes(s); M.Write(b, 0, b.Length); } public void B(byte[] b) { M.Write(b, 0, b.Length); } }
        static void Pack(byte[] d, int at, int step, int n, MemoryStream o)
        {
            int i = 0; while (i < n) { int r = 1; byte v = d[at + i * step]; while (i + r < n && r < 128 && d[at + (i + r) * step] == v) r++; if (r >= 3) { o.WriteByte((byte)(1 - r)); o.WriteByte(v); i += r; continue; } int s = i; i += r; while (i < n && i - s < 128) { if (i + 2 < n && d[at + i * step] == d[at + (i + 1) * step] && d[at + i * step] == d[at + (i + 2) * step]) break; i++; } if (i - s > 128) i = s + 128; o.WriteByte((byte)(i - s - 1)); for (int k = s; k < i; k++) o.WriteByte(d[at + k * step]); }
        }
        static byte[] Rle(byte[] d, int ch, int c, int w, int h, bool kind) { var body = new MemoryStream(); var o = new Out(); if (kind) o.U16(1); for (int y = 0; y < h; y++) { long a = body.Length; Pack(d, (y * w) * ch + c, ch, w, body); o.U16((int)(body.Length - a)); } body.WriteTo(o.M); return o.M.ToArray(); }
        static byte[] Straight(byte[] p) { var o = (byte[])p.Clone(); for (long i = 0; i < o.Length; i += 4) { int a = o[i + 3]; if (a == 0 || a == 255) continue; for (int c = 0; c < 3; c++) o[i + c] = (byte)Math.Min(255, (o[i + c] * 255 + a / 2) / a); } return o; }

        // Everything up to the last adjustment is joined into one picture, because Photoshop's adjustments work differently. The layers above stay separate.
        public static void Save(Doc doc, string to)
        {
            var S = doc.S; if (S.W > 30000 || S.H > 30000) throw new InvalidOperationException("A PSD can be 30,000 pixels on a side at most"); var list = new List<Layer>(); int cut = S.Layers.FindLastIndex(l => l.A != null && l.Visible && l.Opacity > 0 && !l.A.Plain); if (cut >= 0 && S.Layers[cut].Group != null) { var g = S.Layers[cut].Group; cut = S.Layers.FindLastIndex(l => l.Group == g); } while (cut >= 0 && cut + 1 < S.Layers.Count && S.Layers[cut + 1].Clip) cut++;
            if (cut >= 0) { var under = new HashSet<int>(S.Layers.Take(cut + 1).Select(l => l.Id)); list.Add(new Layer { Name = "Photo", P = new Pix(S.W, S.H, 4, Render.Flat(S, l => under.Contains(l.Id))) }); }
            foreach (var l in S.Layers.Skip(cut + 1)) { if (l.P == null) continue; var c = l.Copy(); GroupInfo g; if (l.Group != null && S.Groups.TryGetValue(l.Group, out g)) { c.Opacity *= g.Opacity; c.Visible &= g.Visible; } if (c.Fx != null && c.Fx.Any) { var one = new Doc { S = new State { W = S.W, H = S.H } }; one.S.Layers.Add(c); one.BakeStyle(); } list.Add(c); }
            var head = new Out(); var data = new Out(); head.U16(list.Count); foreach (var l in list)
            {
                int w = l.P.W, h = l.P.H; var px = Straight(l.P.D); var chans = new List<KeyValuePair<int, byte[]>> { new KeyValuePair<int, byte[]>(-1, Rle(px, 4, 3, w, h, true)), new KeyValuePair<int, byte[]>(0, Rle(px, 4, 2, w, h, true)), new KeyValuePair<int, byte[]>(1, Rle(px, 4, 1, w, h, true)), new KeyValuePair<int, byte[]>(2, Rle(px, 4, 0, w, h, true)) }; if (l.Mask != null && l.MaskOn) chans.Add(new KeyValuePair<int, byte[]>(-2, Rle(l.Mask.D, 1, 0, S.W, S.H, true)));
                head.I32(l.Y); head.I32(l.X); head.I32(l.Y + h); head.I32(l.X + w); head.U16(chans.Count); foreach (var c in chans) { head.U16(c.Key & 0xffff); head.I32(c.Value.Length); data.B(c.Value); } head.S("8BIM"); head.S(Keys[Math.Max(0, Math.Min(Keys.Length - 1, l.Blend))]); head.U8((int)Math.Round(l.Opacity * 255)); head.U8(l.Clip ? 1 : 0); head.U8(l.Visible ? 8 : 10); head.U8(0);
                var ex = new Out(); if (l.Mask != null && l.MaskOn) { ex.I32(20); ex.I32(0); ex.I32(0); ex.I32(S.H); ex.I32(S.W); ex.U8(0); ex.U8(0); ex.U16(0); } else ex.I32(0); ex.I32(0); string nm = l.Name ?? "Layer"; if (nm.Length > 200) nm = nm.Substring(0, 200); var an = Encoding.ASCII.GetBytes(nm); if (an.Length > 31) Array.Resize(ref an, 31); ex.U8(an.Length); ex.B(an); while (ex.M.Length % 4 != ((l.Mask != null && l.MaskOn ? 28 : 8) % 4)) ex.U8(0); var un = Encoding.BigEndianUnicode.GetBytes(nm); int ul = 4 + un.Length; ul += (4 - ul % 4) % 4; ex.S("8BIM"); ex.S("luni"); ex.I32(ul); ex.I32(nm.Length); ex.B(un); for (int k = 4 + un.Length; k < ul; k++) ex.U8(0); head.I32((int)ex.M.Length); ex.M.WriteTo(head.M);
            }
            long info = head.M.Length + data.M.Length; int fill = (int)((4 - info % 4) % 4); var o = new Out(); o.S("8BPS"); o.U16(1); o.I32(0); o.U16(0); o.U16(3); o.I32(S.H); o.I32(S.W); o.U16(8); o.U16(3); o.I32(0); o.I32(0); o.I32((int)(info + fill + 8)); o.I32((int)(info + fill)); head.M.WriteTo(o.M); data.M.WriteTo(o.M); for (int k = 0; k < fill; k++) o.U8(0); o.I32(0);
            var flat = Render.Flat(S); for (long i = 0; i < flat.Length; i += 4) { int a = 255 - flat[i + 3]; if (a > 0) { flat[i] = (byte)(flat[i] + a); flat[i + 1] = (byte)(flat[i + 1] + a); flat[i + 2] = (byte)(flat[i + 2] + a); } } o.U16(1); var rows = new Out(); var bod = new MemoryStream(); for (int c = 2; c >= 0; c--) for (int y = 0; y < S.H; y++) { long a = bod.Length; Pack(flat, (y * S.W) * 4 + c, 4, S.W, bod); rows.U16((int)(bod.Length - a)); } using (var f = File.Create(to)) { o.M.WriteTo(f); rows.M.WriteTo(f); bod.WriteTo(f); }
        }
    }
}
