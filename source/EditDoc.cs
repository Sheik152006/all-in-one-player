// An open picture in the editor: every change to it, undo, and saving. Originals are only ever read.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AioPlayer
{
    // Old contents of the squares a brush touched.
    public class Patch
    {
        public const int Z = 128; public readonly Pix P; public readonly int TW, TH; public readonly byte[][] T; public long Bytes; public int X0 = int.MaxValue, Y0 = int.MaxValue, X1, Y1;
        public Patch(Pix p) { P = p; TW = (p.W + Z - 1) / Z; TH = (p.H + Z - 1) / Z; T = new byte[TW * TH][]; }
        public void Keep(int x0, int y0, int x1, int y1)
        {
            X0 = Math.Min(X0, x0); Y0 = Math.Min(Y0, y0); X1 = Math.Max(X1, x1); Y1 = Math.Max(Y1, y1); int ch = P.Ch;
            for (int ty = y0 / Z; ty <= (y1 - 1) / Z; ty++) for (int tx = x0 / Z; tx <= (x1 - 1) / Z; tx++)
            {
                int i = ty * TW + tx; if (T[i] != null) continue; var t = new byte[Z * Z * ch]; int w = Math.Min(Z, P.W - tx * Z), h = Math.Min(Z, P.H - ty * Z); for (int y = 0; y < h; y++) Buffer.BlockCopy(P.D, (int)(((long)(ty * Z + y) * P.W + tx * Z) * ch), t, y * Z * ch, w * ch); T[i] = t; Bytes += t.Length;
            }
        }
        public int Old(int x, int y, int c) { var t = T[(y / Z) * TW + x / Z]; return t != null ? t[((y % Z) * Z + x % Z) * P.Ch + c] : P.D[((long)y * P.W + x) * P.Ch + c]; }
        public void Swap()
        {
            int ch = P.Ch; for (int ty = 0; ty < TH; ty++) for (int tx = 0; tx < TW; tx++) { var t = T[ty * TW + tx]; if (t == null) continue; int w = Math.Min(Z, P.W - tx * Z) * ch, h = Math.Min(Z, P.H - ty * Z); var row = new byte[w]; for (int y = 0; y < h; y++) { int o = (int)(((long)(ty * Z + y) * P.W + tx * Z) * ch); Buffer.BlockCopy(P.D, o, row, 0, w); Buffer.BlockCopy(t, y * Z * ch, P.D, o, w); Buffer.BlockCopy(row, 0, t, y * Z * ch, w); } }
            if (X1 > X0) P.Mips(new Int32Rect(X0, Y0, X1 - X0, Y1 - Y0));
        }
    }

    public class Brush { public static readonly string[] Modes = { "paint", "erase", "clone", "heal", "blur", "sharpen", "lighten", "darken", "colour", "grey", "restore", "smudge", "push", "bloat", "pinch", "twirl" }, Tips = { "round", "square", "flat", "chalk", "spray", "dots" }; public string Tip = "round"; public int Blend; public bool MirrorX, MirrorY; public string Mode = "paint"; public double Size = 60, Hard = 0.7, Opacity = 1; public Color Color = Colors.Black; public Point From; }

    public partial class Doc
    {
        class Step { public string Name, Key; public State Before, After; public List<Patch> P = new List<Patch>(); public DateTime When; }
        public State S = new State(); public string Path = ""; public int Version, SavedVersion; readonly List<Step> undo = new List<Step>(), redo = new List<Step>(); public long Limit = 900L << 20;
        public bool Unsaved { get { return Version != SavedVersion; } }
        public string UndoName { get { return undo.Count > 0 ? undo[undo.Count - 1].Name : null; } } public string RedoName { get { return redo.Count > 0 ? redo[redo.Count - 1].Name : null; } } public int Steps { get { return undo.Count; } }

        // ---------- opening ----------
        public static byte[] Read(BitmapSource b, out int w, out int h)
        {
            double mp = (double)b.PixelWidth * b.PixelHeight / 1e6; if (mp > 80) { double k = Math.Sqrt(80 / mp); b = new TransformedBitmap(b, new ScaleTransform(k, k)); }
            var c = b.Format == PixelFormats.Pbgra32 ? b : new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0); w = c.PixelWidth; h = c.PixelHeight; var d = new byte[(long)w * h * 4]; c.CopyPixels(new Int32Rect(0, 0, w, h), d, w * 4, 0); return d;
        }
        public static Doc Open(string path)
        {
            if (path.EndsWith(".aioedit", StringComparison.OrdinalIgnoreCase)) return OpenProject(path); if (path.EndsWith(".psd", StringComparison.OrdinalIgnoreCase)) { string note; var p = Psd.Open(path, out note); if (p != null) { p.Note = note; return p; } } return From(Photos.Load(path).Image, path);
        }
        public static Doc From(BitmapSource img, string path) { int w, h; var d = new Doc { Path = path }; var px = Read(img, out w, out h); d.Start(new Pix(w, h, 4, px)); return d; }
        public static Doc Blank(int w, int h, Color c) { var p = new byte[(long)w * h * 4]; for (long i = 0; i < p.Length; i += 4) { p[i] = (byte)(c.B * c.A / 255); p[i + 1] = (byte)(c.G * c.A / 255); p[i + 2] = (byte)(c.R * c.A / 255); p[i + 3] = c.A; } var d = new Doc(); d.Start(new Pix(w, h, 4, p)); return d; }
        public string Note;
        void Start(Pix p) { S = new State { W = p.W, H = p.H }; S.Layers.Add(new Layer { Name = "Photo", P = p, Locked = true }); }

        // ---------- undo ----------
        public void Release() { undo.Clear(); redo.Clear(); flat = null; S = new State(); if (Disk != null) Disk.Dispose(); }
        public Scratch Disk; public Func<bool> CanPark;
        // Memory used only by undo and redo, in bytes.
        public long UndoBytes { get { return Spare().Sum(p => p.Bytes) + undo.Concat(redo).Sum(u => u.P.Sum(p => p.Bytes)); } }
        IEnumerable<Pix> Spare() { var now = new HashSet<Pix>(Of(S)); if (live != null) now.UnionWith(Of(live.Before)); var seen = new HashSet<Pix>(); foreach (var s in undo.Concat(redo)) foreach (var p in Of(s.Before).Concat(Of(s.After))) if (!p.Away && !now.Contains(p) && seen.Add(p)) yield return p; }
        // Old pixels to move to disk, oldest first, so that the rest fits the limit.
        public List<Pix> ToPark() { var l = new List<Pix>(); if (Disk == null) return l; long n = UndoBytes; foreach (var p in Spare()) { if (n <= Limit / 2) break; if (p.D.Length < 1 << 20) continue; l.Add(p); n -= p.Bytes; } return l; }
        public bool InUse(Pix p) { return Of(S).Contains(p) || live != null && Of(live.Before).Contains(p); }
        void Wake(Step s, State to) { foreach (var p in s.P.Select(x => x.P).Concat(Of(to))) p.Back(Disk); }
        // Runs a change so that it can be undone. Changes with the same key soon after each other count as one.
        public void Change(string name, Action a, string key = null) { var s = new Step { Name = name, Key = key, Before = S.Copy(), When = DateTime.UtcNow }; steps = s; try { a(); } catch { foreach (var p in s.P) p.Swap(); S = s.Before; throw; } finally { steps = null; } Push(s); }
        Step steps;
        void Push(Step s)
        {
            s.After = S.Copy(); redo.Clear(); Version++; var last = undo.Count > 0 ? undo[undo.Count - 1] : null;
            if (s.Key != null && last != null && last.Key == s.Key && s.P.Count == 0 && (DateTime.UtcNow - last.When).TotalSeconds < 1.5) { last.After = s.After; last.When = DateTime.UtcNow; return; }
            undo.Add(s); if (Disk != null && UndoBytes > Limit + Limit / 2 && (CanPark == null || CanPark())) foreach (var p in ToPark()) { long at = Disk.Write(p.D); if (at < 0) break; p.Leave(at); }
            long most = Disk == null ? Limit : Limit * 3; while (undo.Count > 1 && (undo.Count > 200 || UndoBytes > most)) undo.RemoveAt(0);
        }
        static IEnumerable<Pix> Of(State s) { return s.Layers.SelectMany(l => new[] { l.P, l.Mask, l.Src }).Concat(new[] { s.Sel }).Concat(s.Sels.Values).Where(p => p != null).Distinct(); }
        public bool Undo() { if (undo.Count == 0) return false; var s = undo[undo.Count - 1]; Wake(s, s.Before); undo.RemoveAt(undo.Count - 1); foreach (var p in s.P) p.Swap(); S = s.Before.Copy(); redo.Add(s); Version++; return true; }
        public bool Redo() { if (redo.Count == 0) return false; var s = redo[redo.Count - 1]; Wake(s, s.After); redo.RemoveAt(redo.Count - 1); foreach (var p in s.P) p.Swap(); S = s.After.Copy(); undo.Add(s); Version++; return true; }

        // A change made over many mouse moves, such as dragging a layer.
        public void StartStep(string name) { live = new Step { Name = name, Before = S.Copy(), When = DateTime.UtcNow }; }
        public void EndStep() { if (live != null) { Push(live); live = null; } }
        public void DropStep() { if (live != null) { S = live.Before; live = null; Version++; } }
        public List<string> Names { get { return undo.Select(u => u.Name).ToList(); } }

        // ---------- layers ----------
        public void Top() { S.Active = S.Layers.Count - 1; }
        // Moves from an adjustment to the picture layer under it.
        public void Below() { int i = S.Active; while (i >= 0 && S.Layers[i].A != null) i--; if (i < 0) i = S.Layers.FindIndex(l => l.A == null); if (i < 0) throw new InvalidOperationException("There is no picture layer"); S.Active = i; }
        public void InvertMask() { var n = S.Now; if (n == null || n.Mask == null) throw new InvalidOperationException("This layer has no mask"); var m = (byte[])n.Mask.D.Clone(); for (long i = 0; i < m.Length; i++) m[i] = (byte)(255 - m[i]); n.Mask = new Pix(S.W, S.H, 1, m); }
        // Retouching works on what is seen: when the chosen layer has nothing at this place, the next picture layer below that has something there is used.
        public void Aim(Int32Rect r, byte[] sel = null)
        {
            Func<Layer, bool> there = l => { if (l == null || l.A != null || l.P == null || !l.Visible) return false; int x0 = Math.Max(Math.Max(0, r.X), l.X), y0 = Math.Max(Math.Max(0, r.Y), l.Y), x1 = Math.Min(Math.Min(S.W, r.X + r.Width), l.X + l.P.W), y1 = Math.Min(Math.Min(S.H, r.Y + r.Height), l.Y + l.P.H); var p = l.P.D; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (p[((long)(y - l.Y) * l.P.W + x - l.X) * 4 + 3] > 20 && (sel == null || sel[(long)y * S.W + x] > 127)) return true; return false; };
            if (there(S.Now)) return; for (int i = S.Layers.Count - 1; i >= 0; i--) if (there(S.Layers[i])) { S.Active = i; return; } Below();
        }
        public void RemoveObject() { if (S.Sel == null) throw new InvalidOperationException("Select what you want to remove first"); var b = Bounds(S.Sel); Aim(b, S.Sel.D); if ((double)b.Width * b.Height > 0.7 * S.W * S.H) throw new InvalidOperationException("Too much is selected. There must be enough picture left to fill from"); FillSel(new Brush { Mode = "heal" }); }
        public Layer Find(int id) { return S.Layers.FirstOrDefault(l => l.Id == id); }
        public Layer Add(Layer l) { int at = Math.Min(S.Layers.Count, S.Active + 1); if (at > 0 && S.Layers[at - 1].Group != null && l.Group == null) l.Group = S.Layers[at - 1].Group; else if (at > 0 && at < S.Layers.Count && S.Layers[at].Clip && l.A == null) l.Clip = true; if (l.Clip && l.Group == null && at > 0 && S.Layers[at - 1].A != null && !S.Layers[at - 1].Clip) l.Clip = false; S.Layers.Insert(at, l); S.Active = at; return l; }
        string Free(string n) { if (S.Layers.All(l => l.Name != n)) return n; for (int i = 2; ; i++) if (S.Layers.All(l => l.Name != n + " " + i)) return n + " " + i; }
        public Layer NewLayer(string name = "Layer") { return Add(new Layer { Name = Free(name), P = new Pix(S.W, S.H, 4) }); }
        // A new adjustment only reaches the selected part, if there is a selection.
        public Layer NewAdjust(string type) { if (!Adjust.Defs.ContainsKey(type)) throw new ArgumentException("There is no filter called '" + type + "'. Filters: " + string.Join(", ", Adjust.Filters)); return Add(new Layer { Name = Free(Adjust.Names[type]), Kind = "adjust", A = new Adjust { Type = type }, Mask = S.Sel == null ? null : S.Sel.Copy() }); }
        // The adjustment layer that the sliders work on: the chosen one, or the nearest above, or a new one.
        // One LUT at a time: choosing another changes the same layer. A selection keeps it to that part.
        public Layer LutLayer { get { var n = S.Now; if (n != null && n.A != null && n.A.Type == "lut") return n; return S.Sel != null ? null : S.Layers.LastOrDefault(l => l.A != null && l.A.Type == "lut" && l.Mask == null); } }
        public void SetLut(Lut u, double strength = -1)
        {
            var l = LutLayer; if (u == null) { if (l != null) { S.Active = S.Layers.IndexOf(l); Remove(); } return; }
            if (l == null) { if (S.Sel == null) Top(); l = NewAdjust("lut"); } else S.Active = S.Layers.IndexOf(l); int n; var t = u.Table(out n); l.A.L = u.Group != Lut.MineName ? u : Lut.Of(u.Name, n, t); l.Name = "LUT: " + u.Name; if (strength >= 0) l.A["amount"] = Math.Min(100, strength);
        }
        public Layer LightLayer() { var n = S.Now; if (n != null && n.A != null && n.A.Type == "light") return n; for (int i = Math.Max(0, S.Active); i < S.Layers.Count; i++) if (S.Layers[i].A != null && S.Layers[i].A.Type == "light" && S.Layers[i].Mask == null) { S.Active = i; return S.Layers[i]; } if (S.Layers.Count > 0) { S.Active = S.Layers.Count - 1; } return NewAdjust("light"); }
        public void Duplicate() { var n = S.Now; if (n == null) return; var c = n.Copy(); c.NewId(); c.Name = Free(n.Name + " copy"); c.Locked = false; if (n.P != null) c.P = n.P.Copy(); if (n.Mask != null) c.Mask = n.Mask.Copy(); Add(c); }
        public void Remove() { if (S.Now == null) return; if (S.Layers.Count == 1) throw new InvalidOperationException("The last layer cannot be deleted"); S.Layers.RemoveAt(S.Active); S.Active = Math.Max(0, S.Active - 1); TidyGroups(); }
        public void MoveLayer(int d) { int j = S.Active + d; if (S.Active < 0) return; var l = S.Layers[S.Active]; var next = j < 0 || j >= S.Layers.Count ? null : S.Layers[j].Group;
            // At the edge of a group a layer first goes in or out, then moves on.
            if (l.Group != next) { l.Group = l.Group != null ? null : next; TidyGroups(); return; } if (j < 0 || j >= S.Layers.Count) return; S.Layers.RemoveAt(S.Active); S.Layers.Insert(j, l); S.Active = j; }
        public void Flatten() { var p = new Pix(S.W, S.H, 4, Render.Flat(S)); S.Layers.Clear(); S.Groups.Clear(); S.Layers.Add(new Layer { Name = "Photo", P = p, Locked = true }); S.Active = 0; }
        public void MergeDown()
        {
            int i = S.Active; if (i < 1) throw new InvalidOperationException("There is no layer below to merge with"); var up = S.Layers[i]; var low = S.Layers[i - 1]; if (low.A != null) throw new InvalidOperationException("Move this layer above a picture layer first");
            bool v = low.Visible; low.Visible = true; double op = low.Opacity; int bl = low.Blend; low.Opacity = 1; low.Blend = 0; bool cl = low.Clip, uc = up.Clip; string lg = low.Group, ug = up.Group; low.Clip = false; low.Group = up.Group = null; if (cl) up.Clip = false; Pix p; try { p = new Pix(S.W, S.H, 4, Render.Flat(S, l => l == up || l == low)); } finally { low.Clip = cl; low.Group = lg; up.Clip = uc; up.Group = ug; } low.Fx = null; low.Visible = v; low.Opacity = op; low.Blend = bl; low.P = p; low.X = low.Y = 0; low.Mask = null; low.Src = null; low.T = null; low.Sh = null; low.Kind = "pixels"; S.Layers.RemoveAt(i); S.Active = i - 1; TidyGroups();
        }
        public void AddMask(bool hide = false) { var n = S.Now; if (n == null) return; if (S.Sel != null) n.Mask = S.Sel.Copy(); else { var m = new byte[(long)S.W * S.H]; if (!hide) for (long i = 0; i < m.Length; i++) m[i] = 255; n.Mask = new Pix(S.W, S.H, 1, m); } n.MaskOn = true; }
        // Keeps only the part of a layer that has something in it.
        static void Tight(Layer l) { var r = Bounds(l.P); if ((double)r.Width * r.Height > 0.7 * l.P.W * l.P.H) return; if (r.Width == 0) r = new Int32Rect(0, 0, 1, 1); var d = new byte[(long)r.Width * r.Height * 4]; for (int y = 0; y < r.Height; y++) Buffer.BlockCopy(l.P.D, (int)(((long)(y + r.Y) * l.P.W + r.X) * 4), d, y * r.Width * 4, r.Width * 4); l.P = new Pix(r.Width, r.Height, 4, d); l.X += r.X; l.Y += r.Y; }
        // Brushes need plain pixels that cover the whole picture.
        public void ToPixels(Layer l)
        {
            if (l.A != null) return; l.T = null; l.Sh = null; l.Src = null; l.Kind = "pixels"; if (l.X == 0 && l.Y == 0 && l.P.W == S.W && l.P.H == S.H) return;
            var p = new byte[(long)S.W * S.H * 4]; int x0 = Math.Max(0, l.X), x1 = Math.Min(S.W, l.X + l.P.W); if (x1 > x0) for (int y = Math.Max(0, l.Y); y < Math.Min(S.H, l.Y + l.P.H); y++) Buffer.BlockCopy(l.P.D, (int)(((long)(y - l.Y) * l.P.W + x0 - l.X) * 4), p, (int)(((long)y * S.W + x0) * 4), (x1 - x0) * 4); l.P = new Pix(S.W, S.H, 4, p); l.X = l.Y = 0;
        }

        // ---------- text, shapes and placed pictures ----------
        public static Color C(string s) { try { return (Color)ColorConverter.ConvertFromString(s); } catch { throw new ArgumentException("'" + s + "' is not a colour. Use a name such as White, or a code such as #F2A93B"); } }
        public Layer AddText(TextInfo t, double x, double y) { var l = Add(new Layer { Name = Free("Text"), Kind = "text", T = t }); Raster(l); l.CX = x + l.P.W / 2.0; l.CY = y + l.P.H / 2.0; Raster(l); return l; }
        public Layer AddShape(ShapeInfo s, double x, double y) { var l = Add(new Layer { Name = Free(ShapeNames[Math.Max(0, Array.IndexOf(Shapes, s.Kind))]), Kind = "shape", Sh = s, CX = x + s.W / 2, CY = y + s.H / 2 }); Raster(l); return l; }
        public Layer AddImage(BitmapSource b, string name) { int w, h; var d = Read(b, out w, out h); var l = Add(new Layer { Name = Free(name), Kind = "pixels", Src = new Pix(w, h, 4, d), CX = S.W / 2.0, CY = S.H / 2.0 }); double k = Math.Min(1, Math.Min((double)S.W / w, (double)S.H / h)); l.SX = l.SY = k; Raster(l); return l; }
        // Turns a pixel layer into one that can be scaled and turned, using only the part that has something in it.
        public void ToPlaced(Layer l)
        {
            if (l.Placed || l.P == null) return; var r = Bounds(l.P); if (r.Width == 0) return; var d = new byte[(long)r.Width * r.Height * 4]; for (int y = 0; y < r.Height; y++) Buffer.BlockCopy(l.P.D, (int)(((long)(y + r.Y) * l.P.W + r.X) * 4), d, y * r.Width * 4, r.Width * 4);
            l.Src = new Pix(r.Width, r.Height, 4, d); l.CX = l.X + r.X + r.Width / 2.0; l.CY = l.Y + r.Y + r.Height / 2.0; l.SX = l.SY = 1; l.Angle = 0; Raster(l);
        }
        public static Int32Rect Bounds(Pix p)
        {
            int x0 = p.W, y0 = p.H, x1 = -1, y1 = -1, o = p.Ch - 1; for (int y = 0; y < p.H; y++) { long r = (long)y * p.W * p.Ch + o; int a = 0; while (a < p.W && p.D[r + (long)a * p.Ch] == 0) a++; if (a == p.W) continue; int b = p.W - 1; while (p.D[r + (long)b * p.Ch] == 0) b--; x0 = Math.Min(x0, a); x1 = Math.Max(x1, b); y0 = Math.Min(y0, y); y1 = y; } return x1 < 0 ? new Int32Rect(0, 0, 0, 0) : new Int32Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }
        static FormattedText Words(TextInfo t, double size)
        {
            var f = new FormattedText(t.Text.Length == 0 ? " " : t.Text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(t.Font), t.Italic ? FontStyles.Italic : FontStyles.Normal, t.Bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), size, new SolidColorBrush(C(t.Color)));
            f.MaxTextWidth = Math.Max(1, Math.Ceiling(f.WidthIncludingTrailingWhitespace) + 2); f.TextAlignment = t.Align == "center" ? TextAlignment.Center : t.Align == "right" ? TextAlignment.Right : TextAlignment.Left; return f;
        }
        // The layer's size before scaling and turning.
        public Size Natural(Layer l) { if (l.T != null && l.T.Bend != 0) { var b = Arch(Words(l.T, l.T.Size).BuildGeometry(new Point()), l.T.Bend).Bounds; double q = l.T.Line * 2 + l.T.Size * 0.12; return b.IsEmpty ? new Size(1, 1) : new Size(b.Width + 2 * q, b.Height + 2 * q); } if (l.T != null) { var f = Words(l.T, l.T.Size); double p = l.T.Line * 2 + l.T.Size * 0.12; return new Size(f.MaxTextWidth + 2 * p, f.Height + 2 * p); } if (l.Sh != null) return new Size(Math.Max(1, l.Sh.W) + l.Sh.Line, Math.Max(1, l.Sh.H) + l.Sh.Line); return l.Src != null ? new Size(l.Src.W, l.Src.H) : l.P != null ? new Size(l.P.W, l.P.H) : new Size(0, 0); }
        // Draws text, shapes and placed pictures into the layer's own pixels.
        public void Raster(Layer l)
        {
            if (!l.Placed) return; var n = Natural(l); var m = Matrix.Identity; m.Scale(l.SX, l.SY); m.Rotate(l.Angle); m.Translate(l.CX, l.CY); var box = Rect.Transform(new Rect(-n.Width / 2, -n.Height / 2, n.Width, n.Height), m);
            var clip = Rect.Intersect(box, new Rect(-S.W * 0.5, -S.H * 0.5, S.W * 2, S.H * 2)); if (clip.IsEmpty) { l.X = (int)box.X; l.Y = (int)box.Y; l.P = new Pix(1, 1, 4); return; } int x0 = (int)Math.Floor(clip.X), y0 = (int)Math.Floor(clip.Y), w = Math.Max(1, (int)Math.Ceiling(clip.Right) - x0), h = Math.Max(1, (int)Math.Ceiling(clip.Bottom) - y0); l.X = x0; l.Y = y0;
            if (l.Src != null) { var inv = m; inv.Translate(-x0, -y0); inv.Invert(); inv.Translate(l.Src.W / 2.0, l.Src.H / 2.0); l.P = new Pix(w, h, 4, Resample(l.Src, w, h, inv)); return; }
            var v = new DrawingVisual(); using (var g = v.RenderOpen())
            {
                var mt = m; mt.Translate(-x0, -y0); g.PushTransform(new MatrixTransform(mt));
                if (l.T != null)
                {
                    var f = Words(l.T, l.T.Size); var geo = f.BuildGeometry(new Point(-f.MaxTextWidth / 2, -f.Height / 2)); if (l.T.Bend != 0) { geo = Arch(geo, l.T.Bend); var gb = geo.Bounds; if (!gb.IsEmpty) { geo = geo.Clone(); geo.Transform = new TranslateTransform(-gb.X - gb.Width / 2, -gb.Y - gb.Height / 2); } } if (l.T.Shadow) { double o = l.T.Size * 0.045; for (int i = 3; i >= 1; i--) { g.PushTransform(new TranslateTransform(o, o)); var sb = new SolidColorBrush(Color.FromArgb(52, 0, 0, 0)); g.DrawGeometry(sb, new Pen(sb, o * i * 0.7) { LineJoin = PenLineJoin.Round }, geo); g.Pop(); } }
                    if (l.T.Line > 0) g.DrawGeometry(null, new Pen(new SolidColorBrush(C(l.T.LineColor)), l.T.Line * 2) { LineJoin = PenLineJoin.Round }, geo); if (l.T.Bend != 0) g.DrawGeometry(new SolidColorBrush(C(l.T.Color)), null, geo); else g.DrawText(f, new Point(-f.MaxTextWidth / 2, -f.Height / 2));
                }
                else
                {
                    var s = l.Sh; var fill = string.IsNullOrEmpty(s.Fill) || s.Fill == "none" ? null : new SolidColorBrush(C(s.Fill)); var pen = s.Line > 0 ? new Pen(new SolidColorBrush(C(s.Color)), s.Line) : null; var r = new Rect(-s.W / 2, -s.H / 2, Math.Max(1, s.W), Math.Max(1, s.H));
                    if (s.Kind == "ellipse") g.DrawEllipse(fill, pen, new Point(0, 0), s.W / 2, s.H / 2);
                    else if (s.Kind == "line" || s.Kind == "arrow")
                    {
                        Point a = new Point(-s.W / 2, s.FlipY ? s.H / 2 : -s.H / 2), b = new Point(s.W / 2, s.FlipY ? -s.H / 2 : s.H / 2); double t = Math.Max(1, s.Line); var br = new SolidColorBrush(C(s.Color)); var dir = b - a; if (dir.Length < 0.1) dir = new Vector(1, 0); double len = dir.Length; dir.Normalize(); if (s.W < 0) { }
                        var side = new Vector(-dir.Y, dir.X); if (s.Kind == "arrow") { double k = Math.Min(len, t * 4.2); var e = b - dir * k; g.DrawLine(new Pen(br, t) { StartLineCap = PenLineCap.Round }, a, e + dir * (k * 0.2)); var sg = new StreamGeometry(); using (var q = sg.Open()) { q.BeginFigure(b, true, true); q.LineTo(e + side * (k * 0.48), true, false); q.LineTo(e - side * (k * 0.48), true, false); } g.DrawGeometry(br, null, sg); } else g.DrawLine(new Pen(br, t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, a, b);
                    }
                    else { var sg = Outline(s); if (sg != null) { if (pen != null) pen.LineJoin = PenLineJoin.Round; g.DrawGeometry(fill, pen, sg); } else g.DrawRoundedRectangle(fill, pen, r, s.Round, s.Round); }
                }
                g.Pop();
            }
            var rt = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rt.Render(v); var d = new byte[(long)w * h * 4]; rt.CopyPixels(d, w * 4, 0); l.P = new Pix(w, h, 4, d);
        }
        // inv turns a new pixel's place into an old pixel's place.
        public static byte[] Resample(Pix s, int w, int h, Matrix inv)
        {
            int ch = s.Ch; var o = new byte[(long)w * h * ch]; double sc = Math.Sqrt(Math.Abs(inv.Determinant)); int k = 0; while (k + 1 < s.L.Count && sc > 1.6 * (1 << k)) k++; double f = 1.0 / (1 << k); int sw = s.LW[k], sh = s.LH[k]; var src = s.L[k];
            Par.Rows(0, h, (y0, y1) => { var v = new double[4]; for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++)
            {
                double px = (inv.M11 * (x + 0.5) + inv.M21 * (y + 0.5) + inv.OffsetX) * f - 0.5, py = (inv.M12 * (x + 0.5) + inv.M22 * (y + 0.5) + inv.OffsetY) * f - 0.5; if (px <= -1 || py <= -1 || px >= sw || py >= sh) continue; int ix = (int)Math.Floor(px + 1e-7), iy = (int)Math.Floor(py + 1e-7); double fx = Math.Max(0, px - ix), fy = Math.Max(0, py - iy); long q = ((long)y * w + x) * ch; for (int c = 0; c < ch; c++) v[c] = 0;
                for (int e = 0; e < 2; e++) for (int g = 0; g < 2; g++) { double m = (g == 0 ? 1 - fx : fx) * (e == 0 ? 1 - fy : fy); if (m < 1e-6) continue; int xx = ix + g, yy = iy + e; if (xx < 0 || yy < 0 || xx >= sw || yy >= sh) continue; long i = ((long)yy * sw + xx) * ch; for (int c = 0; c < ch; c++) v[c] += src[i + c] * m; } for (int c = 0; c < ch; c++) o[q + c] = (byte)Math.Min(255, v[c] + 0.5);
            } }); return o;
        }

        // ---------- crop, turn, mirror and resize ----------
        // m turns an old place into a new one.
        public void Reshape(int nw, int nh, Matrix m)
        {
            if (nw < 1 || nh < 1 || (long)nw * nh > 150000000) throw new ArgumentException("That size is not possible. The largest is 150 megapixels"); var inv = m; inv.Invert(); double sx = Math.Sqrt(m.M11 * m.M11 + m.M12 * m.M12), sy = Math.Sqrt(m.M21 * m.M21 + m.M22 * m.M22), ang = Math.Atan2(m.M12, m.M11) * 180 / Math.PI; bool flip = m.Determinant < 0, even = Math.Abs(sx - sy) < 1e-6 * sx; S.W = nw; S.H = nh;
            S.Sels.Clear(); first = null; foreach (var l in S.Layers)
            {
                if (l.Fx != null && even && Math.Abs(sx - 1) > 1e-6) foreach (var k in l.Fx.V.Keys.ToList()) if (k.EndsWith(".size") || k.EndsWith(".distance")) l.Fx.V[k] = Math.Max(k.EndsWith(".size") ? 1 : 0, l.Fx.V[k] * sx);
                if (l.Mask != null) l.Mask = new Pix(nw, nh, 1, Resample(l.Mask, nw, nh, inv)); if (l.P == null) continue;
                if (l.Placed && !flip && (even || Math.Abs(l.Angle) < 1e-6 && Math.Abs(ang) < 1e-6)) { var c = m.Transform(new Point(l.CX, l.CY)); l.CX = c.X; l.CY = c.Y; l.SX *= sx; l.SY *= sy; l.Angle += ang; Raster(l); continue; }
                var box = Rect.Transform(new Rect(l.X, l.Y, l.P.W, l.P.H), m); box.Intersect(new Rect(0, 0, nw, nh)); l.T = null; l.Sh = null; l.Src = null; l.Kind = "pixels"; if (box.IsEmpty || box.Width < 0.01) { l.P = new Pix(1, 1, 4); l.X = l.Y = 0; continue; }
                int x0 = (int)Math.Floor(box.X + 1e-6), y0 = (int)Math.Floor(box.Y + 1e-6), w = Math.Max(1, (int)Math.Ceiling(box.Right - 1e-6) - x0), h = Math.Max(1, (int)Math.Ceiling(box.Bottom - 1e-6) - y0); var t = Matrix.Identity; t.Translate(x0, y0); t.Append(inv); t.Translate(-l.X, -l.Y); l.P = new Pix(w, h, 4, Resample(l.P, w, h, t)); l.X = x0; l.Y = y0;
            }
            S.Sel = null;
        }
        // The picture is first turned about its middle by angle, then cut to r.
        public void Crop(Rect r, double angle) { var m = Matrix.Identity; if (angle != 0) m.RotateAt(angle, S.W / 2.0, S.H / 2.0); else r = new Rect(Math.Round(r.X), Math.Round(r.Y), Math.Round(r.Width), Math.Round(r.Height)); m.Translate(-r.X, -r.Y); Reshape(Math.Max(1, (int)Math.Round(r.Width)), Math.Max(1, (int)Math.Round(r.Height)), m); }
        public void Turn(int deg) { deg = ((deg % 360) + 360) % 360; if (deg == 0) return; int w = S.W, h = S.H; var m = deg == 90 ? new Matrix(0, 1, -1, 0, h, 0) : deg == 180 ? new Matrix(-1, 0, 0, -1, w, h) : new Matrix(0, -1, 1, 0, 0, w); Reshape(deg == 180 ? w : h, deg == 180 ? h : w, m); }
        public void Flip(bool across) { Reshape(S.W, S.H, across ? new Matrix(-1, 0, 0, 1, S.W, 0) : new Matrix(1, 0, 0, -1, 0, S.H)); }
        public void Resize(int w, int h) { Reshape(w, h, new Matrix((double)w / S.W, 0, 0, (double)h / S.H, 0, 0)); }
        // Changes the page around the picture. Nothing is scaled.
        public void Canvas(int w, int h, Color back) { double dx = Math.Round((w - S.W) / 2.0), dy = Math.Round((h - S.H) / 2.0); Reshape(w, h, new Matrix(1, 0, 0, 1, dx, dy)); if (back.A > 0) { int was = S.Active; S.Active = -1; var l = NewLayer("Background"); var b = Blank(w, h, back); l.P = b.S.Layers[0].P; S.Active = Math.Min(S.Layers.Count - 1, was + 1); } }
        // Pulls four corners (top left, top right, bottom right, bottom left) into a straight rectangle.
        public void Perspective(Point[] q)
        {
            Func<Point, Point, double> len = (a, b) => (a - b).Length; int w = (int)Math.Round((len(q[0], q[1]) + len(q[3], q[2])) / 2), h = (int)Math.Round((len(q[0], q[3]) + len(q[1], q[2])) / 2); double turn = 0; for (int i = 0; i < 4; i++) { double c = Vector.CrossProduct(q[(i + 1) % 4] - q[i], q[(i + 2) % 4] - q[(i + 1) % 4]); if (c <= 0) turn = 1; } if (w < 4 || h < 4 || turn != 0) throw new ArgumentException("The corners must go round in order: top left, top right, bottom right, bottom left");
            // unit square to the four corners
            double sx = q[0].X - q[1].X + q[2].X - q[3].X, sy = q[0].Y - q[1].Y + q[2].Y - q[3].Y, dx1 = q[1].X - q[2].X, dx2 = q[3].X - q[2].X, dy1 = q[1].Y - q[2].Y, dy2 = q[3].Y - q[2].Y, dt = dx1 * dy2 - dx2 * dy1, g = (sx * dy2 - dx2 * sy) / dt, k = (dx1 * sy - sx * dy1) / dt, m0 = q[1].X - q[0].X + g * q[1].X, m1 = q[3].X - q[0].X + k * q[3].X, m3 = q[1].Y - q[0].Y + g * q[1].Y, m4 = q[3].Y - q[0].Y + k * q[3].Y, x0 = q[0].X, y0 = q[0].Y;
            int ow = S.W, oh = S.H; foreach (var l in S.Layers) if (l.P != null) ToPixels(l); S.W = w; S.H = h; S.Sel = null; S.Sels.Clear(); first = null;
            Func<Pix, Pix> pull = s => { int ch = s.Ch; var o = new byte[(long)w * h * ch]; Par.Rows(0, h, (a, b) => { for (int y = a; y < b; y++) for (int x = 0; x < w; x++) { double u = (x + 0.5) / w, v = (y + 0.5) / h, z = g * u + k * v + 1, px = (m0 * u + m1 * v + x0) / z - 0.5, py = (m3 * u + m4 * v + y0) / z - 0.5; int ix = (int)Math.Floor(px), iy = (int)Math.Floor(py); if (ix < -1 || iy < -1 || ix >= ow || iy >= oh) continue; double fx = px - ix, fy = py - iy; for (int c = 0; c < ch; c++) { double t = 0; for (int e = 0; e < 2; e++) for (int f = 0; f < 2; f++) t += s.D[((long)Math.Max(0, Math.Min(oh - 1, iy + e)) * ow + Math.Max(0, Math.Min(ow - 1, ix + f))) * ch + c] * (f == 0 ? 1 - fx : fx) * (e == 0 ? 1 - fy : fy); o[((long)y * w + x) * ch + c] = (byte)(t + 0.5); } } }); return new Pix(w, h, ch, o); };
            foreach (var l in S.Layers) { if (l.P != null) { l.P = pull(l.P); Tight(l); } if (l.Mask != null) l.Mask = pull(l.Mask); }
        }
        // The largest upright rectangle of the wanted shape (0: the picture's own) that has no empty corners after turning.
        public Rect Inside(double angle, double ratio)
        {
            if (ratio <= 0) ratio = (double)S.W / S.H; double a = Math.Abs(angle) * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); double h = Math.Min(S.W / (ratio * c + s), S.H / (ratio * s + c)); if (a < 1e-9) h = Math.Min(S.W / ratio, S.H); else h = Math.Max(1, h - 4); double w = h * ratio; return new Rect((S.W - w) / 2, (S.H - h) / 2, w, h);
        }

        // ---------- selections ----------
        public void Combine(byte[] m, int mode)   // 0 replace, 1 add, 2 take away, 3 keep where both
        {
            if (mode != 0 && S.Sel != null) { var o = S.Sel.D; Par.Rows(0, S.H, (a, b) => { for (long i = (long)a * S.W; i < (long)b * S.W; i++) m[i] = mode == 1 ? Math.Max(m[i], o[i]) : mode == 2 ? (byte)Math.Min(o[i], 255 - m[i]) : Math.Min(m[i], o[i]); }); } else if (mode == 2) for (long i = 0; i < m.Length; i++) m[i] = (byte)(255 - m[i]);
            bool any = false; for (long i = 0; i < m.Length && !any; i++) any = m[i] > 0; S.Sel = any ? new Pix(S.W, S.H, 1, m) : null;
        }
        // Fills a closed outline with smooth edges.
        public byte[] Polygon(IList<Point> p)
        {
            int w = S.W, h = S.H; var m = new byte[(long)w * h]; if (p.Count < 3) return m; int y0 = Math.Max(0, (int)Math.Floor(p.Min(q => q.Y))), y1 = Math.Min(h, (int)Math.Ceiling(p.Max(q => q.Y)));
            Par.Rows(y0, y1, (a, b) => { var xs = new List<double>(); var cov = new float[w + 1]; for (int y = a; y < b; y++)
            {
                Array.Clear(cov, 0, w + 1); for (int s = 0; s < 4; s++) { double yy = y + (s + 0.5) / 4; xs.Clear(); for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) if ((p[i].Y > yy) != (p[j].Y > yy)) xs.Add(p[i].X + (yy - p[i].Y) / (p[j].Y - p[i].Y) * (p[j].X - p[i].X)); xs.Sort(); for (int i = 0; i + 1 < xs.Count; i += 2) { double x0 = Math.Max(0, xs[i]), x1 = Math.Min(w, xs[i + 1]); if (x1 <= x0) continue; int i0 = (int)x0, i1 = (int)x1; if (i0 == i1) { cov[i0] += (float)(x1 - x0); continue; } cov[i0] += (float)(i0 + 1 - x0); for (int x = i0 + 1; x < i1; x++) cov[x] += 1; if (i1 < w) cov[i1] += (float)(x1 - i1); } }
                long row = (long)y * w; for (int x = 0; x < w; x++) m[row + x] = (byte)Math.Min(255, cov[x] * 63.75f + 0.5f);
            } }); return m;
        }
        public static List<Point> RectPoints(Rect r) { return new List<Point> { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft }; }
        public static List<Point> OvalPoints(Rect r) { var l = new List<Point>(); for (int i = 0; i < 180; i++) { double a = i * Math.PI / 90; l.Add(new Point(r.X + r.Width / 2 * (1 + Math.Cos(a)), r.Y + r.Height / 2 * (1 + Math.Sin(a)))); } return l; }
        byte[] flat; int flatV = -1;
        public byte[] FlatNow() { if (flatV != Version || flat == null) { flat = Render.Flat(S); flatV = Version; } return flat; }
        public void Forget() { flat = null; flatV = -1; }
        // Everything of a similar colour: joined to the clicked place, or anywhere.
        public byte[] Similar(int x, int y, double tolerance, bool joined)
        {
            int w = S.W, h = S.H; var m = new byte[(long)w * h]; if (x < 0 || y < 0 || x >= w || y >= h) return m; var f = FlatNow(); long at = ((long)y * w + x) * 4; int b0 = f[at], g0 = f[at + 1], r0 = f[at + 2], a0 = f[at + 3], t = (int)Math.Round(tolerance * 2.55);
            Func<long, bool> ok = i => { i *= 4; return Math.Abs(f[i] - b0) <= t && Math.Abs(f[i + 1] - g0) <= t && Math.Abs(f[i + 2] - r0) <= t && Math.Abs(f[i + 3] - a0) <= t; };
            if (!joined) Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) if (ok(i)) m[i] = 255; });
            else
            {
                var st = new Stack<int>(); st.Push(y * w + x); while (st.Count > 0) { int i = st.Pop(); if (m[i] != 0) continue; int yy = i / w, a = i % w, b = a; long row = (long)yy * w; while (a > 0 && m[row + a - 1] == 0 && ok(row + a - 1)) a--; while (b < w - 1 && m[row + b + 1] == 0 && ok(row + b + 1)) b++; for (int j = a; j <= b; j++) m[row + j] = 255; for (int d = -1; d <= 1; d += 2) { int ny = yy + d; if (ny < 0 || ny >= h) continue; long nr = (long)ny * w; bool run = false; for (int j = a; j <= b; j++) { bool z = m[nr + j] == 0 && ok(nr + j); if (z && !run) st.Push((int)(nr + j)); run = z; } } }
            }
            return Soften(m, w, h, 0.7);
        }
        static byte[] Soften(byte[] m, int w, int h, double sigma) { var f = Pool.Get((long)w * h); Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) f[i] = m[i]; }); Render.Gauss(f, w, h, 1, sigma); var o = new byte[m.Length]; Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) o[i] = (byte)Math.Max(0, Math.Min(255, f[i] + 0.5f)); }); Pool.Put(f); return o; }
        public void SelectAll() { var m = new byte[(long)S.W * S.H]; for (long i = 0; i < m.Length; i++) m[i] = 255; S.Sel = new Pix(S.W, S.H, 1, m); }
        public void Invert() { if (S.Sel == null) { SelectAll(); return; } var m = (byte[])S.Sel.D.Clone(); for (long i = 0; i < m.Length; i++) m[i] = (byte)(255 - m[i]); Combine(m, 0); }
        public void Feather(double px) { if (S.Sel != null) Combine(Soften(S.Sel.D, S.W, S.H, px / 2), 0); }
        // Makes the selection larger (or smaller, below zero) by px pixels.
        public void Grow(double px)
        {
            if (S.Sel == null || px == 0) return; int w = S.W, h = S.H; bool grow = px > 0; double r = Math.Abs(px); var s = S.Sel.D; var d = new float[(long)w * h]; float far = 1e6f; Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) d[i] = (s[i] >= 128) == grow ? 0 : far; });
            float q = 1.41421f; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { long i = (long)y * w + x; float v = d[i]; if (v == 0) continue; if (x > 0) v = Math.Min(v, d[i - 1] + 1); if (y > 0) { v = Math.Min(v, d[i - w] + 1); if (x > 0) v = Math.Min(v, d[i - w - 1] + q); if (x < w - 1) v = Math.Min(v, d[i - w + 1] + q); } d[i] = v; }
            for (int y = h - 1; y >= 0; y--) for (int x = w - 1; x >= 0; x--) { long i = (long)y * w + x; float v = d[i]; if (v == 0) continue; if (x < w - 1) v = Math.Min(v, d[i + 1] + 1); if (y < h - 1) { v = Math.Min(v, d[i + w] + 1); if (x > 0) v = Math.Min(v, d[i + w - 1] + q); if (x < w - 1) v = Math.Min(v, d[i + w + 1] + q); } d[i] = v; }
            var m = new byte[s.Length]; for (long i = 0; i < m.Length; i++) { double k = Math.Max(0, Math.Min(1, r + 0.5 - d[i])); m[i] = (byte)(255 * (grow ? k : 1 - k)); } Combine(m, 0);
        }

        // ---------- copy and clear ----------
        public Layer CopyToLayer(bool all, bool cut)
        {
            var n = S.Now; byte[] src; if (all || n == null || n.P == null) src = (byte[])Render.Flat(S).Clone(); else { var t = n.Copy(); ToPixels(t); src = (byte[])t.P.D.Clone(); } if (S.Sel != null) { var m = S.Sel.D; Par.Rows(0, S.H, (a, b) => { for (long i = (long)a * S.W; i < (long)b * S.W; i++) { int k = m[i]; if (k == 255) continue; for (int c = 0; c < 4; c++) src[i * 4 + c] = (byte)((src[i * 4 + c] * k + 127) / 255); } }); }
            if (cut && n != null && n.P != null) Clear(); var made = new Layer { Name = Free("Copy"), P = new Pix(S.W, S.H, 4, src) }; Tight(made); return Add(made);
        }
        public void Clear() { var b = new Brush { Mode = "erase" }; FillSel(b); }
        // Paints the whole selection, or the whole layer.
        public void FillSel(Brush b, byte[] cov = null) { var s = new Stroke(this, b); s.Cover(cov); s.End(); }
        public void Bucket(int x, int y, double tolerance, bool joined, Brush b) { FillSel(b, Similar(x, y, tolerance, joined)); }
        public void Gradient(Point a, Point c, Color from, Color to, bool round, double opacity)
        {
            var s = new Stroke(this, new Brush { Mode = "paint", Opacity = opacity }); var d = c - a; double len = Math.Max(1, d.Length); s.Shade = (x, y) => { double t = round ? (new Point(x + 0.5, y + 0.5) - a).Length / len : Vector.Multiply(new Point(x + 0.5, y + 0.5) - a, d) / (len * len); t = Math.Max(0, Math.Min(1, t)); return Color.FromArgb((byte)(from.A + (to.A - from.A) * t), (byte)(from.R + (to.R - from.R) * t), (byte)(from.G + (to.G - from.G) * t), (byte)(from.B + (to.B - from.B) * t)); }; s.Cover(null); s.End();
        }

        // ---------- automatic correction ----------
        public void Auto(Adjust a)
        {
            var keep = S.Copy(); foreach (var l in keep.Layers) if (l.A != null) l.Visible = false; int k = 0; while ((S.W >> k) * (S.H >> k) > 400000) k++; int w = Render.Size(S.W, k), h = Render.Size(S.H, k); var b = Render.Bytes(keep, k, new Int32Rect(0, 0, w, h)); var hist = new int[256]; double sr = 0, sg = 0, sb = 0, sat = 0; int n = 0;
            for (long i = 0; i < b.Length; i += 4) { if (b[i + 3] < 128) continue; int y = (b[i] * 18 + b[i + 1] * 183 + b[i + 2] * 55) >> 8; hist[Math.Min(255, y)]++; n++; if (y > 25 && y < 235) { sr += b[i + 2]; sg += b[i + 1]; sb += b[i]; } sat += Math.Max(b[i], Math.Max(b[i + 1], b[i + 2])) - Math.Min(b[i], Math.Min(b[i + 1], b[i + 2])); } if (n == 0) return;
            Func<double, double> at = q => { double c = 0; for (int i = 0; i < 256; i++) { c += hist[i]; if (c >= q * n) return i / 255.0; } return 1; }; double lo = at(0.004), hi = at(0.996), mid = at(0.5), d10 = at(0.12), d90 = at(0.9); Func<double, double, double, double> lim = (v, x, y) => Math.Round(Math.Max(x, Math.Min(y, v)));
            a["blacks"] = lim(-lo / 0.14 * 70, -70, 0); a["whites"] = lim((1 - hi) / 0.22 * 80, 0, 80); a["exposure"] = Math.Round(Math.Max(-0.8, Math.Min(1.2, Math.Log(0.46 / Math.Max(0.08, mid), 2) * 0.55)) * 20) / 20; a["shadows"] = lim((0.24 - d10) * 160, 0, 45); a["highlights"] = lim((0.84 - d90) * 260, -45, 0); a["vibrance"] = lim(34 - sat / n * 0.35, 0, 26); a["contrast"] = lim((0.55 - (d90 - d10)) * 40, 0, 18);
            if (sg > 0) { a["temp"] = lim(-Math.Log(Math.Max(0.5, sr / Math.Max(1, sb)), 2) * 28, -22, 22); a["tint"] = lim(Math.Log(Math.Max(0.5, 2 * sg / Math.Max(1, sr + sb)), 2) * 40, -12, 12); }
        }

        // ---------- saving ----------
        public BitmapSource Image(int longest = 0) { var flat = Render.Flat(S); var b = BitmapSource.Create(S.W, S.H, 96, 96, PixelFormats.Pbgra32, null, flat, S.W * 4); if (longest > 0 && Math.Max(S.W, S.H) > longest) { double k = (double)longest / Math.Max(S.W, S.H); int w = Math.Max(1, (int)Math.Round(S.W * k)), h = Math.Max(1, (int)Math.Round(S.H * k)); var p = new Pix(S.W, S.H, 4, flat); b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, Resample(p, w, h, new Matrix((double)S.W / w, 0, 0, (double)S.H / h, 0, 0)), w * 4); } b.Freeze(); return b; }
        public static readonly string[] SaveTypes = { ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".bmp", ".gif", ".pdf", ".psd" };
        public string FreeName(string ext) { string dir = System.IO.Path.GetDirectoryName(Path), n = System.IO.Path.GetFileNameWithoutExtension(Path), f = System.IO.Path.Combine(dir, n + " edited" + ext); for (int i = 2; File.Exists(f); i++) f = System.IO.Path.Combine(dir, n + " edited " + i + ext); return f; }
        public void Save(string to, int quality = 92, bool details = true, int longest = 0)
        {
            to = System.IO.Path.GetFullPath(to); if (Path != "" && string.Equals(to, System.IO.Path.GetFullPath(Path), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("That would replace your original photo. Choose another name"); var e = System.IO.Path.GetExtension(to).ToLowerInvariant(); if (e == ".aioedit") { SaveProject(to); return; }
            if (!SaveTypes.Contains(e)) throw new ArgumentException("Pictures can be saved as JPG, PNG, TIFF, BMP, GIF, PDF or PSD, not " + e); if (e == ".psd") { var part = to + ".part"; try { Psd.Save(this, part); } catch { File.Delete(part); throw; } if (File.Exists(to)) File.Replace(part, to, null); else File.Move(part, to); SavedVersion = Version; return; } BitmapSource b = Image(longest); BitmapEncoder enc; string kind = null;
            if (e == ".png") { enc = new PngBitmapEncoder(); b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); }
            else
            {
                if (e != ".tif" && e != ".tiff") { var v = new DrawingVisual(); int w = b.PixelWidth, h = b.PixelHeight; var px = new byte[(long)w * h * 4]; b.CopyPixels(px, w * 4, 0); for (long i = 0; i < px.Length; i += 4) { int k = 255 - px[i + 3]; if (k > 0) { px[i] = (byte)(px[i] + k); px[i + 1] = (byte)(px[i + 1] + k); px[i + 2] = (byte)(px[i + 2] + k); } } b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4); } else b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
                if (e == ".pdf") { var part = to + ".part"; try { SavePdf(part, b, Math.Max(1, Math.Min(100, quality))); } catch { File.Delete(part); throw; } if (File.Exists(to)) File.Replace(part, to, null); else File.Move(part, to); SavedVersion = Version; return; } if (e == ".gif") enc = new GifBitmapEncoder(); else if (e == ".bmp") enc = new BmpBitmapEncoder(); else if (e == ".jpg" || e == ".jpeg") { enc = new JpegBitmapEncoder { QualityLevel = Math.Max(1, Math.Min(100, quality)) }; kind = "jpg"; } else { enc = new TiffBitmapEncoder(); kind = "tiff"; }
            }
            BitmapMetadata meta = details && kind != null && Path != "" && File.Exists(Path) ? CopyDetails(Path, kind) : null; var tmp = to + ".part"; try { enc.Frames.Add(BitmapFrame.Create(b, null, meta, null)); using (var f = File.Create(tmp)) enc.Save(f); }
            catch (Exception) { if (meta == null) { File.Delete(tmp); throw; } var again = kind == "jpg" ? new JpegBitmapEncoder { QualityLevel = Math.Max(1, Math.Min(100, quality)) } : (BitmapEncoder)new TiffBitmapEncoder(); try { again.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(tmp)) again.Save(f); } catch { File.Delete(tmp); throw; } }
            if (File.Exists(to)) File.Replace(tmp, to, null); else File.Move(tmp, to); SavedVersion = Version;
        }
        // Date, camera, lens, exposure and place. The turn mark is left out because the pixels are already upright.
        static BitmapMetadata CopyDetails(string from, string kind)
        {
            try
            {
                using (var s = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var src = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0].Metadata as BitmapMetadata; if (src == null) return null; var d = new BitmapMetadata(kind); bool any = false;
                    foreach (var q in new[] { "System.Photo.DateTaken", "System.Photo.CameraManufacturer", "System.Photo.CameraModel", "System.Photo.LensModel", "System.Photo.LensManufacturer", "System.Photo.ExposureTime", "System.Photo.FNumber", "System.Photo.ISOSpeed", "System.Photo.FocalLength", "System.Photo.FocalLengthInFilm", "System.Photo.Flash", "System.Photo.ExposureBias", "System.Photo.WhiteBalance", "System.Title", "System.Comment", "System.Author", "System.Copyright", "System.Keywords" }) try { var v = src.GetQuery(q); if (v == null) continue; if (q == "System.Photo.DateTaken" && !(v is string)) { d.DateTaken = src.DateTaken; any = true; continue; } d.SetQuery(q, v); any = true; } catch { }
                    string outGps = kind == "jpg" ? "/app1/ifd/gps/" : "/ifd/gps/"; foreach (var root in new[] { "/app1/ifd/gps/", "/ifd/gps/" }) { bool got = false; for (int i = 1; i <= 6; i++) try { var v = src.GetQuery(root + "{ushort=" + i + "}"); if (v != null) { d.SetQuery(outGps + "{ushort=" + i + "}", v); got = any = true; } } catch { } if (got) break; } return any ? d : null;
                }
            }
            catch { return null; }
        }

        // ---------- project files, which keep every layer ----------
        #pragma warning disable 618, 649
        // The change between the two ways of keeping transparency is rounded here, so that a saved project opens with exactly the same pixels. Windows' own way moves some by one.
        static byte[] Plain(byte[] d, int w, int h) { var o = new byte[d.Length]; Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4, e = (long)y1 * w * 4; i < e; i += 4) { int a = d[i + 3]; if (a == 0) continue; o[i + 3] = (byte)a; for (int c = 0; c < 3; c++) o[i + c] = (byte)Math.Min(255, (d[i + c] * 255 + a / 2) / a); } }); return o; }
        static void Multiplied(byte[] d, int w, int h) { Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4, e = (long)y1 * w * 4; i < e; i += 4) { int a = d[i + 3]; if (a < 255) for (int c = 0; c < 3; c++) d[i + c] = (byte)((d[i + c] * a + 127) / 255); } }); }
        static byte[] Png(Pix p) { var f = p.Ch == 4 ? PixelFormats.Bgra32 : PixelFormats.Gray8; var data = p.D; BitmapSource b = p.Ch == 4 ? BitmapSource.Create(p.W, p.H, 96, 96, f, null, Plain(data, p.W, p.H), p.W * 4) : BitmapSource.Create(p.W, p.H, 96, 96, f, null, data, p.W); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); } }
        static Pix UnPng(Stream s, int ch) { var m = new MemoryStream(); s.CopyTo(m); m.Position = 0; BitmapSource b = BitmapDecoder.Create(m, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0]; b = new FormatConvertedBitmap(b, ch == 4 ? PixelFormats.Bgra32 : PixelFormats.Gray8, null, 0); var d = new byte[(long)b.PixelWidth * b.PixelHeight * ch]; b.CopyPixels(d, b.PixelWidth * ch, 0); if (ch == 4) Multiplied(d, b.PixelWidth, b.PixelHeight); return new Pix(b.PixelWidth, b.PixelHeight, ch, d); }
        public void SaveProject(string to)
        {
            var tmp = to + ".part"; var list = new List<object>(); try { using (var f = File.Create(tmp)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                int n = 0; Func<Pix, string> put = p => { if (p == null) return null; var name = "p" + n++ + ".png"; var b = Png(p); using (var s = z.CreateEntry(name, CompressionLevel.NoCompression).Open()) s.Write(b, 0, b.Length); return name; };
                // Imported LUTs go into the project, so it also opens where they are not installed.
                Func<Adjust, string> lut = a => { if (a == null || a.L == null || a.L.Group != Lut.MineName) return null; int k; var t = a.L.Table(out k); var b = new byte[t.Length * 4]; Buffer.BlockCopy(t, 0, b, 0, b.Length); var name = "lut" + n++ + ".bin"; using (var s = z.CreateEntry(name).Open()) s.Write(b, 0, b.Length); return name; };
                foreach (var l in S.Layers) list.Add(new Dictionary<string, object> { {"Name", l.Name}, {"Kind", l.Kind}, {"Visible", l.Visible}, {"Locked", l.Locked}, {"MaskOn", l.MaskOn}, {"Opacity", l.Opacity}, {"Blend", l.Blend}, {"X", l.X}, {"Y", l.Y}, {"CX", l.CX}, {"CY", l.CY}, {"SX", l.SX}, {"SY", l.SY}, {"Angle", l.Angle}, {"P", l.Placed ? null : put(l.P)}, {"Mask", put(l.Mask)}, {"Src", put(l.Src)}, {"T", l.T}, {"Sh", l.Sh}, {"FxV", l.Fx == null ? null : l.Fx.V}, {"FxC", l.Fx == null ? null : l.Fx.C}, {"Clip", l.Clip}, {"Group", l.Group}, {"Type", l.A == null ? null : l.A.Type}, {"Lut", l.A == null || l.A.L == null ? null : l.A.L.Name}, {"LutTable", lut(l.A)}, {"V", l.A == null ? null : l.A.V}, {"Curves", l.A == null ? null : l.A.Curves.ToDictionary(c => c.Key, c => c.Value.SelectMany(p => new[] { p.X, p.Y }).ToArray())} });
                var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(new Dictionary<string, object> { {"App", "All-in-One Player"}, {"Version", 1}, {"Original", Path}, {"W", S.W}, {"H", S.H}, {"Active", S.Active}, {"Layers", list}, {"Groups", S.Groups}, {"Sels", S.Sels.ToDictionary(x => x.Key, x => put(x.Value))} }); using (var w = new StreamWriter(z.CreateEntry("project.json").Open())) w.Write(js);
            } } catch { try { File.Delete(tmp); } catch { } throw; }
            if (File.Exists(to)) File.Replace(tmp, to, null); else File.Move(tmp, to); SavedVersion = Version;
        }
        class LayerFile { public string Name, Kind, P, Mask, Src, Type, Lut, LutTable; public string Group; public Dictionary<string, double> FxV; public Dictionary<string, string> FxC; public bool Visible, Locked, MaskOn, Clip; public double Opacity, CX, CY, SX, SY, Angle; public int Blend, X, Y; public TextInfo T; public ShapeInfo Sh; public Dictionary<string, double> V; public Dictionary<string, double[]> Curves; }
        class ProjectFile { public string Original; public int W, H, Active; public List<LayerFile> Layers; public Dictionary<string, GroupInfo> Groups; public Dictionary<string, string> Sels; }
        static Doc OpenProject(string path)
        {
            try { return ReadProject(path); } catch (IOException) { throw; } catch (InvalidDataException) { throw; } catch (UnauthorizedAccessException) { throw; } catch (OutOfMemoryException) { throw; }
            catch (Exception ex) { throw new InvalidDataException("This project file is damaged", ex); }
        }
        static Doc ReadProject(string path)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) using (var z = new ZipArchive(f, ZipArchiveMode.Read))
            {
                var pj = z.GetEntry("project.json"); if (pj == null) throw new InvalidDataException("This is not an editor project"); string js; using (var r = new StreamReader(pj.Open())) js = r.ReadToEnd(); var o = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<ProjectFile>(js); if (o.W < 1 || o.H < 1 || (long)o.W * o.H > 150000000) throw new InvalidDataException("The project's size is not valid");
                var d = new Doc { Path = path, S = new State { W = o.W, H = o.H, Active = o.Active } }; Func<string, int, Pix> get = (n, ch) => { if (n == null) return null; using (var s = z.GetEntry(n).Open()) return UnPng(s, ch); };
                foreach (var x in o.Layers) { var l = new Layer { Name = x.Name, Kind = x.Kind, Visible = x.Visible, Locked = x.Locked, MaskOn = x.MaskOn, Opacity = x.Opacity, Blend = x.Blend, X = x.X, Y = x.Y, CX = x.CX, CY = x.CY, SX = x.SX, SY = x.SY, Angle = x.Angle, T = x.T, Sh = x.Sh, Clip = x.Clip, Group = x.Group, Fx = x.FxV == null ? null : new Fx { V = x.FxV, C = x.FxC ?? new Dictionary<string, string>() }, P = get(x.P, 4), Mask = get(x.Mask, 1), Src = get(x.Src, 4) }; if (x.Type != null) { l.A = new Adjust { Type = x.Type, V = x.V ?? new Dictionary<string, double>() }; if (x.LutTable != null) { var le = z.GetEntry(x.LutTable); if (le == null || le.Length > 60 << 20) throw new InvalidDataException("A LUT in this project is damaged"); var lm = new MemoryStream(); using (var ls = le.Open()) ls.CopyTo(lm); var by = lm.ToArray(); var ft = new float[by.Length / 4]; Buffer.BlockCopy(by, 0, ft, 0, ft.Length * 4); int nn = (int)Math.Round(Math.Pow(ft.Length / 3, 1 / 3.0)); if (nn < 2 || nn * nn * nn * 3 != ft.Length) throw new InvalidDataException("A LUT in this project is damaged"); l.A.L = Lut.Of(x.Lut, nn, ft); } else if (x.Lut != null) l.A.L = Lut.Built.FirstOrDefault(u => u.Name == x.Lut); if (x.Curves != null) foreach (var c in x.Curves) { var pts = new List<Point>(); for (int i = 0; i + 1 < c.Value.Length; i += 2) pts.Add(new Point(c.Value[i], c.Value[i + 1])); l.A.Curves[c.Key] = pts; } } d.S.Layers.Add(l); d.Raster(l); }
                if (o.Groups != null) d.S.Groups = o.Groups; if (o.Sels != null) foreach (var x in o.Sels) d.S.Sels[x.Key] = get(x.Value, 1); if (d.S.Layers.Count == 0) throw new InvalidDataException("The project has no layers"); d.S.Active = Math.Max(0, Math.Min(d.S.Active, d.S.Layers.Count - 1)); return d;
            }
        }
        internal void Track(Patch p) { if (steps != null) steps.P.Add(p); }
        // A stroke that lasts over many mouse moves.
        public Stroke Begin(Brush b, string name) { live = new Step { Name = name, Before = S.Copy(), When = DateTime.UtcNow }; steps = live; try { return new Stroke(this, b); } catch { S = live.Before; live = null; throw; } finally { steps = null; } }
        Step live;
        public void Finish(Stroke s) { if (live == null) return; steps = live; try { s.End(); } finally { steps = null; } Push(live); live = null; }
    }

    // One brush stroke. The strength never builds up inside a stroke, so overlapping lines stay even.
    public class Stroke
    {
        readonly Doc d; readonly Brush b; public readonly Pix P; readonly Patch keep; readonly byte[] cov; readonly bool mask; readonly int w, h; Point last; bool started; public Func<int, int, Color> Shade; public Int32Rect Dirty; readonly Warper warp; readonly Pix from; Vector shift; int hx0 = int.MaxValue, hy0 = int.MaxValue, hx1, hy1;
        public Stroke(Doc doc, Brush br)
        {
            d = doc; b = br; var l = d.S.Now; if (l == null) throw new InvalidOperationException("Choose a layer first");
            if (l.A != null) { if (b.Mode != "paint" && b.Mode != "erase") throw new InvalidOperationException("Choose a picture layer first. This one only changes colours"); if (l.Mask == null) { var m = new byte[(long)d.S.W * d.S.H]; for (long i = 0; i < m.Length; i++) m[i] = 255; l.Mask = new Pix(d.S.W, d.S.H, 1, m); } l.MaskOn = true; mask = true; }
            else if (OnMask && l.Mask != null) mask = true; else d.ToPixels(l); P = mask ? l.Mask : l.P; w = P.W; h = P.H; keep = new Patch(P); d.Track(keep); cov = new byte[(long)w * h]; if (Warper.Modes.Contains(b.Mode)) { if (mask) throw new InvalidOperationException("This brush works on pictures, not on masks"); warp = new Warper(P, keep, b, d.S.Sel); } else if (b.Mode == "restore" && !mask) from = d.First;
        }
        public static bool OnMask;
        public void Cover(byte[] m) { if (m == null) for (long i = 0; i < cov.Length; i++) cov[i] = 255; else Buffer.BlockCopy(m, 0, cov, 0, cov.Length); if (b.Mode == "heal") { var z = Doc.Bounds(d.S.Sel ?? new Pix(w, h, 1, cov)); hx0 = z.X; hy0 = z.Y; hx1 = z.X + z.Width; hy1 = z.Y + z.Height; keep.Keep(hx0, hy0, Math.Max(hx0 + 1, hx1), Math.Max(hy0 + 1, hy1)); return; } Apply(0, 0, w, h); Dirty = new Int32Rect(0, 0, w, h); }
        public void To(Point p)
        {
            if (warp != null) { if (!started) { started = true; last = p; } var z = warp.Go(last, p); last = p; if (z.Width > 0) Dirty = Dirty.Width == 0 ? z : Union(Dirty, z.X, z.Y, z.X + z.Width, z.Y + z.Height); return; }
            if (!started) { started = true; last = p; shift = p - b.From; } var was = last; last = p; Line(was, p); if (b.Mode == "clone") return; if (b.MirrorX) Line(new Point(w - was.X, was.Y), new Point(w - p.X, p.Y)); if (b.MirrorY) Line(new Point(was.X, h - was.Y), new Point(p.X, h - p.Y)); if (b.MirrorX && b.MirrorY) Line(new Point(w - was.X, h - was.Y), new Point(w - p.X, h - p.Y));
        }
        static double Rough(int x, int y, int k) { unchecked { uint n = (uint)(x * 374761393 + y * 668265263 + k * 1274126177); n = (n ^ (n >> 13)) * 1274126177; n ^= n >> 16; return (n & 0xffffff) / 16777216.0; } }
        void Line(Point a, Point p)
        {
            int tip = Math.Max(0, Array.IndexOf(Brush.Tips, b.Tip)); double grain = Math.Max(1, b.Size / 26); double r = Math.Max(0.5, b.Size / 2), hard = Math.Max(0, Math.Min(0.99, b.Hard)); double edge = Math.Max(r * (1 - hard), 1), inner = Math.Max(0, r - edge); int x0 = Math.Max(0, (int)(Math.Min(a.X, p.X) - r - 2)), y0 = Math.Max(0, (int)(Math.Min(a.Y, p.Y) - r - 2)), x1 = Math.Min(w, (int)(Math.Max(a.X, p.X) + r + 3)), y1 = Math.Min(h, (int)(Math.Max(a.Y, p.Y) + r + 3)); if (x1 <= x0 || y1 <= y0) return;
            double dx = p.X - a.X, dy = p.Y - a.Y, len = dx * dx + dy * dy;
            Par.Rows(y0, y1, (ya, yb) => { for (int y = ya; y < yb; y++) { long row = (long)y * w; for (int x = x0; x < x1; x++) { double px = x + 0.5 - a.X, py = y + 0.5 - a.Y, t = len > 0 ? Math.Max(0, Math.Min(1, (px * dx + py * dy) / len)) : 0; if (tip == 5 && len > 0) { double full = Math.Sqrt(len), gap = Math.Max(1, b.Size * 1.25); t = Math.Round((t * full + walked) / gap) * gap - walked; t = t < 0 ? 0 : t > full ? -1 : t / full; if (t < 0) continue; } px -= t * dx; py -= t * dy; double e = tip == 1 ? Math.Max(Math.Abs(px), Math.Abs(py)) : tip == 2 ? Math.Sqrt(Math.Pow((px + py) * 0.7071, 2) * 0.98 + Math.Pow((px - py) * 0.7071 * 5, 2)) : Math.Sqrt(px * px + py * py); if (e >= r + 0.5) continue; double v = e <= inner ? 1 : Math.Max(0, 1 - (e - inner) / (r + 0.5 - inner)); if (hard < 0.95) v = v * v * (3 - 2 * v); if (tip == 3) { double z = Rough((int)(x / grain), (int)(y / grain), 1) * 0.7 + Rough(x, y, 2) * 0.3; v *= Math.Max(0, Math.Min(1, (z - 0.35 + (1 - e / r) * 0.15) * 4)); } else if (tip == 4) v = Rough((int)(x / Math.Max(1, grain * 0.6)), (int)(y / Math.Max(1, grain * 0.6)), (int)(p.X + p.Y)) < 0.05 * v ? 1 : 0; byte q = (byte)(v * 255 + 0.5); if (q > cov[row + x]) cov[row + x] = q; } } });
            if (b.Mode == "heal") { hx0 = Math.Min(hx0, x0); hy0 = Math.Min(hy0, y0); hx1 = Math.Max(hx1, x1); hy1 = Math.Max(hy1, y1); } walked += Math.Sqrt(len); Apply(x0, y0, x1, y1); Dirty = Dirty.Width == 0 ? new Int32Rect(x0, y0, x1 - x0, y1 - y0) : Union(Dirty, x0, y0, x1, y1);
        }
        double walked;
        static Int32Rect Union(Int32Rect r, int x0, int y0, int x1, int y1) { int a = Math.Min(r.X, x0), b = Math.Min(r.Y, y0); return new Int32Rect(a, b, Math.Max(r.X + r.Width, x1) - a, Math.Max(r.Y + r.Height, y1) - b); }
        void Apply(int x0, int y0, int x1, int y1)
        {
            keep.Keep(x0, y0, x1, y1); var sel = d.S.Sel == null ? null : d.S.Sel.D; var D = P.D; double op = Math.Max(0, Math.Min(1, b.Opacity)); Color c = b.Color; string mode = b.Mode; int ox = (int)Math.Round(shift.X), oy = (int)Math.Round(shift.Y);
            if (mask) { int to = mode == "erase" ? 0 : 255; Par.Rows(y0, y1, (ya, yb) => { for (int y = ya; y < yb; y++) for (int x = x0; x < x1; x++) { long i = (long)y * w + x; double k = cov[i] / 255.0 * op; if (sel != null) k *= sel[i] / 255.0; if (k <= 0) continue; int o = keep.Old(x, y, 0); D[i] = (byte)(o + (to - o) * k + 0.5); } }); P.Mips(new Int32Rect(x0, y0, x1 - x0, y1 - y0)); return; }
            byte[] soft = null; int sx = 0, sy = 0, sw = 0; if (mode == "blur" || mode == "sharpen") { double sg = Math.Max(1.2, b.Size / (mode == "blur" ? 14 : 60)); int pad = (int)(sg * 3) + 2; sx = Math.Max(0, x0 - pad); sy = Math.Max(0, y0 - pad); sw = Math.Min(w, x1 + pad) - sx; int sh = Math.Min(h, y1 + pad) - sy; var f = Pool.Get((long)sw * sh * 4); for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++) for (int q = 0; q < 4; q++) f[(y * sw + x) * 4 + q] = keep.Old(x + sx, y + sy, q); Render.Gauss(f, sw, sh, 4, sg); soft = new byte[sw * sh * 4]; for (int i = 0; i < soft.Length; i++) soft[i] = (byte)Math.Min(255, f[i] + 0.5f); Pool.Put(f); }
            Par.Rows(y0, y1, (ya, yb) =>
            {
                for (int y = ya; y < yb; y++) for (int x = x0; x < x1; x++)
                {
                    long i = (long)y * w + x; double k = cov[i] / 255.0; if (sel != null) k *= sel[i] / 255.0; if (k <= 0) continue; long j = i * 4; double ob = keep.Old(x, y, 0), og = keep.Old(x, y, 1), or = keep.Old(x, y, 2), oa = keep.Old(x, y, 3), nb, ng, nr, na;
                    switch (mode)
                    {
                        case "restore": { long s = ((long)y * w + x) * 4; double a = k * op; nb = ob + (from.D[s] - ob) * a; ng = og + (from.D[s + 1] - og) * a; nr = or + (from.D[s + 2] - or) * a; na = oa + (from.D[s + 3] - oa) * a; break; }
                        case "paint": { var q = Shade != null ? Shade(x, y) : c; double a = k * op * q.A / 255.0; if (b.Blend != 0 && oa > 0) { float br = (float)(or / oa), bg = (float)(og / oa), bb = (float)(ob / oa); Blends.All(b.Blend, ref br, ref bg, ref bb, q.R / 255f, q.G / 255f, q.B / 255f); double m = oa / 255; q = Color.FromArgb(q.A, (byte)(255 * (br * m + q.R / 255.0 * (1 - m)) + 0.5), (byte)(255 * (bg * m + q.G / 255.0 * (1 - m)) + 0.5), (byte)(255 * (bb * m + q.B / 255.0 * (1 - m)) + 0.5)); } nb = q.B * a + ob * (1 - a); ng = q.G * a + og * (1 - a); nr = q.R * a + or * (1 - a); na = 255 * a + oa * (1 - a); break; }
                        case "erase": { double a = 1 - k * op; nb = ob * a; ng = og * a; nr = or * a; na = oa * a; break; }
                        case "clone": { int u = x - ox, v = y - oy; if (u < 0 || v < 0 || u >= w || v >= h) continue; double a = k * op, z = a * keep.Old(u, v, 3) / 255.0; nb = keep.Old(u, v, 0) * a + ob * (1 - z); ng = keep.Old(u, v, 1) * a + og * (1 - z); nr = keep.Old(u, v, 2) * a + or * (1 - z); na = keep.Old(u, v, 3) * a + oa * (1 - z); break; }
                        case "heal": { double a = 0.45 * k; nb = ob * (1 - a) + 60 * a * oa / 255; ng = og * (1 - a) + 60 * a * oa / 255; nr = or * (1 - a) + 235 * a * oa / 255; na = oa; break; }
                        case "blur": { long s = ((long)(y - sy) * sw + x - sx) * 4; double a = k * op; nb = ob + (soft[s] - ob) * a; ng = og + (soft[s + 1] - og) * a; nr = or + (soft[s + 2] - or) * a; na = oa + (soft[s + 3] - oa) * a; break; }
                        case "sharpen": { long s = ((long)(y - sy) * sw + x - sx) * 4; double a = k * op * 1.5; nb = Lim(ob + (ob - soft[s]) * a, oa); ng = Lim(og + (og - soft[s + 1]) * a, oa); nr = Lim(or + (or - soft[s + 2]) * a, oa); na = oa; break; }
                        case "lighten": { double a = k * op * 0.6; nb = Tone(ob, oa, 1 / (1 + a)); ng = Tone(og, oa, 1 / (1 + a)); nr = Tone(or, oa, 1 / (1 + a)); na = oa; break; }
                        case "darken": { double a = k * op * 0.7; nb = Tone(ob, oa, 1 + a); ng = Tone(og, oa, 1 + a); nr = Tone(or, oa, 1 + a); na = oa; break; }
                        case "colour": case "grey": { double m = or * 0.2126 + og * 0.7152 + ob * 0.0722, a = mode == "colour" ? 1 + k * op * 0.7 : 1 - k * op; nb = Lim(m + (ob - m) * a, oa); ng = Lim(m + (og - m) * a, oa); nr = Lim(m + (or - m) * a, oa); na = oa; break; }
                        default: throw new ArgumentException("There is no brush called '" + mode + "'");
                    }
                    D[j] = (byte)(nb + 0.5); D[j + 1] = (byte)(ng + 0.5); D[j + 2] = (byte)(nr + 0.5); D[j + 3] = (byte)(na + 0.5);
                }
            });
            P.Mips(new Int32Rect(x0, y0, x1 - x0, y1 - y0));
        }
        static double Lim(double v, double a) { return v < 0 ? 0 : v > a ? a : v; }
        static double Tone(double v, double a, double g) { return a <= 0 ? 0 : a * Math.Pow(v / a, g); }
        public void End()
        {
            if (b.Mode != "heal" || hx1 <= hx0) return;  int bw = hx1 - hx0, bh = hy1 - hy0; var hole = new byte[bw * bh]; var sel = d.S.Sel == null ? null : d.S.Sel.D;
            for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) { int cx = x + hx0, cy = y + hy0; long i = (long)cy * w + cx; int k = cov[i]; if (sel != null) k = k * sel[i] / 255; hole[y * bw + x] = (byte)k; if (k > 0) for (int q = 0; q < 4; q++) P.D[i * 4 + q] = (byte)keep.Old(cx, cy, q); }
            Heal.Fill(P, keep, new Int32Rect(hx0, hy0, bw, bh), hole); P.Mips(new Int32Rect(hx0, hy0, bw, bh)); Dirty = new Int32Rect(hx0, hy0, bw, bh);
        }
    }

    // Fills a hole with matching pieces of the surroundings, from coarse to fine.
    public static class Heal
    {
        const int R = 3;   // pieces are 7 by 7
        class Lv { public int W, H; public byte[] C; public bool[] Hole, Src; public int[] Nn; public int[] Nd; }
        public static void Fill(Pix p, Patch keep, Int32Rect box, byte[] hole)
        {
            if (keep != null) keep.Keep(box.X, box.Y, box.X + box.Width, box.Y + box.Height); int big = Math.Max(box.Width, box.Height), pad = Math.Max(48, (int)(big * 1.1)), x0 = Math.Max(0, box.X - pad), y0 = Math.Max(0, box.Y - pad), x1 = Math.Min(p.W, box.X + box.Width + pad), y1 = Math.Min(p.H, box.Y + box.Height + pad), w = x1 - x0, h = y1 - y0;
            int k = 0; while (Math.Max(w, h) >> k > 420) k++; x0 = x0 >> k << k; y0 = y0 >> k << k; w = x1 - x0; h = y1 - y0; var src = new byte[(long)w * h * 4]; for (int y = 0; y < h; y++) Buffer.BlockCopy(p.D, (int)(((long)(y + y0) * p.W + x0) * 4), src, y * w * 4, w * 4); var hm = new bool[(long)w * h]; for (int y = 0; y < box.Height; y++) for (int x = 0; x < box.Width; x++) if (hole[y * box.Width + x] > 0) hm[(long)(y + box.Y - y0) * w + x + box.X - x0] = true;
            var full = new Lv { W = w, H = h, C = src, Hole = hm }; var f = full; for (int i = 0; i < k; i++) f = Half(f); var ls = new List<Lv> { f }; while (ls[ls.Count - 1].Hole.Any(z => z) && Math.Min(ls[ls.Count - 1].W, ls[ls.Count - 1].H) > 36 && Depth(ls[ls.Count - 1]) > 2) ls.Add(Half(ls[ls.Count - 1]));
            var rnd = new Random(7); Lv prev = null; for (int i = ls.Count - 1; i >= 0; i--) { var l = ls[i]; if (!Solve(l, prev, rnd, i == 0 ? 4 : i == ls.Count - 1 ? 10 : 5)) { if (prev == null) { Smooth(l); l.Nn = null; } else Smooth(l); } prev = l; }
            byte[] res = new byte[src.Length]; Buffer.BlockCopy(src, 0, res, 0, src.Length); if (k == 0) res = f.C;
            else if (f.Nn == null) { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (hm[(long)y * w + x]) for (int c = 0; c < 4; c++) res[((long)y * w + x) * 4 + c] = f.C[(Math.Min(f.H - 1, y >> k) * f.W + Math.Min(f.W - 1, x >> k)) * 4 + c]; }
            else Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { long i = (long)y * w + x; if (!hm[i]) continue; int qx = Math.Min(f.W - 1, x >> k), qy = Math.Min(f.H - 1, y >> k); double b = 0, g = 0, r = 0, a = 0, sum = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int px = qx + dx, py = qy + dy; if (px < R || py < R || px >= f.W - R || py >= f.H - R) continue; int n = f.Nn[py * f.W + px]; if (n < 0) continue; int sx = ((n % f.W - dx) << k) + (x & ((1 << k) - 1)), sy = ((n / f.W - dy) << k) + (y & ((1 << k) - 1)); if (sx < 0 || sy < 0 || sx >= w || sy >= h || hm[(long)sy * w + sx]) continue; double m = (dx == 0 && dy == 0 ? 6 : 1) / (1.0 + f.Nd[py * f.W + px] / 3000.0); long s = ((long)sy * w + sx) * 4; b += src[s] * m; g += src[s + 1] * m; r += src[s + 2] * m; a += src[s + 3] * m; sum += m; } if (sum > 0) { res[i * 4] = (byte)(b / sum + 0.5); res[i * 4 + 1] = (byte)(g / sum + 0.5); res[i * 4 + 2] = (byte)(r / sum + 0.5); res[i * 4 + 3] = (byte)(a / sum + 0.5); } else { int q = (qy * f.W + qx) * 4; for (int c = 0; c < 4; c++) res[i * 4 + c] = f.C[q + c]; } } });
            for (int y = 0; y < box.Height; y++) for (int x = 0; x < box.Width; x++) { int m = hole[y * box.Width + x]; if (m == 0) continue; m = Math.Min(255, m * 2); long i = ((long)(y + box.Y) * p.W + x + box.X) * 4, j = ((long)(y + box.Y - y0) * w + x + box.X - x0) * 4; for (int c = 0; c < 4; c++) p.D[i + c] = (byte)((p.D[i + c] * (255 - m) + res[j + c] * m + 127) / 255); }
        }
        static Lv Half(Lv s)
        {
            int w = (s.W + 1) / 2, h = (s.H + 1) / 2; var o = new Lv { W = w, H = h, C = new byte[w * h * 4], Hole = new bool[w * h] };
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int n = 0; int[] v = new int[4]; for (int e = 0; e < 2; e++) for (int f = 0; f < 2; f++) { int xx = Math.Min(s.W - 1, x * 2 + f), yy = Math.Min(s.H - 1, y * 2 + e); long i = (long)yy * s.W + xx; if (s.Hole[i]) { o.Hole[y * w + x] = true; continue; } n++; for (int c = 0; c < 4; c++) v[c] += s.C[i * 4 + c]; } if (n > 0) for (int c = 0; c < 4; c++) o.C[(y * w + x) * 4 + c] = (byte)(v[c] / n); } return o;
        }
        static int Depth(Lv l) { int best = 0; var d = new int[l.W * l.H]; for (int y = 0; y < l.H; y++) for (int x = 0; x < l.W; x++) { int i = y * l.W + x; d[i] = !l.Hole[i] ? 0 : 1 + Math.Min(x > 0 ? d[i - 1] : 9999, y > 0 ? d[i - l.W] : 9999); } for (int y = l.H - 1; y >= 0; y--) for (int x = l.W - 1; x >= 0; x--) { int i = y * l.W + x; if (l.Hole[i]) { d[i] = Math.Min(d[i], 1 + Math.Min(x < l.W - 1 ? d[i + 1] : 9999, y < l.H - 1 ? d[i + l.W] : 9999)); best = Math.Max(best, d[i]); } } return best; }
        // A smooth fill from the hole's rim, for a first guess.
        static void Smooth(Lv l)
        {
            int n = l.W * l.H; var v = new float[n * 5]; for (int i = 0; i < n; i++) if (!l.Hole[i]) { for (int c = 0; c < 4; c++) v[i * 5 + c] = l.C[i * 4 + c]; v[i * 5 + 4] = 1; } var ls = new List<Tuple<float[], int, int>> { Tuple.Create(v, l.W, l.H) };
            while (ls[ls.Count - 1].Item2 > 1 || ls[ls.Count - 1].Item3 > 1) { var a = ls[ls.Count - 1]; int w = (a.Item2 + 1) / 2, h = (a.Item3 + 1) / 2; var o = new float[w * h * 5]; for (int y = 0; y < a.Item3; y++) for (int x = 0; x < a.Item2; x++) for (int c = 0; c < 5; c++) o[(y / 2 * w + x / 2) * 5 + c] += a.Item1[(y * a.Item2 + x) * 5 + c]; for (int i = 0; i < w * h; i++) if (o[i * 5 + 4] > 1) { float k = 1 / o[i * 5 + 4]; for (int c = 0; c < 5; c++) o[i * 5 + c] *= k; } ls.Add(Tuple.Create(o, w, h)); }
            for (int z = ls.Count - 2; z >= 0; z--) { var a = ls[z]; var b = ls[z + 1]; for (int y = 0; y < a.Item3; y++) for (int x = 0; x < a.Item2; x++) { int i = (y * a.Item2 + x) * 5; float m = a.Item1[i + 4]; if (m >= 1) continue; float fx = (x - 0.5f) / 2, fy = (y - 0.5f) / 2; int bx = (int)Math.Floor(fx), by = (int)Math.Floor(fy); fx -= bx; fy -= by; for (int c = 0; c < 4; c++) { float s = 0; for (int e = 0; e < 2; e++) for (int f = 0; f < 2; f++) { int j = (Math.Max(0, Math.Min(b.Item3 - 1, by + e)) * b.Item2 + Math.Max(0, Math.Min(b.Item2 - 1, bx + f))) * 5; s += b.Item1[j + c] * (f == 0 ? 1 - fx : fx) * (e == 0 ? 1 - fy : fy); } a.Item1[i + c] += s * (1 - m); } a.Item1[i + 4] = 1; } }
            for (int i = 0; i < n; i++) if (l.Hole[i]) for (int c = 0; c < 4; c++) l.C[i * 4 + c] = (byte)Math.Max(0, Math.Min(255, v[i * 5 + c] + 0.5f));
        }
        static int Dist(Lv l, int p, int q, int stop) { int s = 0, w = l.W; for (int y = -R; y <= R; y++) { int a = (p + y * w - R) * 4, b = (q + y * w - R) * 4; for (int x = 0; x < 2 * R + 1; x++, a += 4, b += 4) { int e = l.C[a] - l.C[b], f = l.C[a + 1] - l.C[b + 1], g = l.C[a + 2] - l.C[b + 2]; s += e * e + f * f + g * g; } if (s >= stop) return s; } return s; }
        static bool Solve(Lv l, Lv prev, Random rnd, int rounds)
        {
            int w = l.W, h = l.H; var bad = new int[(w + 1) * (h + 1)]; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) bad[(y + 1) * (w + 1) + x + 1] = bad[y * (w + 1) + x + 1] + bad[(y + 1) * (w + 1) + x] - bad[y * (w + 1) + x] + (l.Hole[y * w + x] ? 1 : 0); l.Src = new bool[w * h]; var good = new List<int>(); var todo = new List<int>();
            for (int y = R; y < h - R; y++) for (int x = R; x < w - R; x++) { int n = bad[(y + R + 1) * (w + 1) + x + R + 1] - bad[(y - R) * (w + 1) + x + R + 1] - bad[(y + R + 1) * (w + 1) + x - R] + bad[(y - R) * (w + 1) + x - R]; if (n == 0) { l.Src[y * w + x] = true; good.Add(y * w + x); } else todo.Add(y * w + x); }
            if (good.Count < 12) return false; l.Nn = new int[w * h]; l.Nd = new int[w * h]; for (int i = 0; i < l.Nn.Length; i++) l.Nn[i] = -1;
            if (prev == null || prev.Nn == null) Smooth(l);
            else
            {
                foreach (int i in todo) { int x = i % w, y = i / w, u = Math.Min(prev.W - 1, x / 2), v = Math.Min(prev.H - 1, y / 2), n = prev.Nn[v * prev.W + u]; if (n >= 0) { int sx = n % prev.W * 2 + (x & 1), sy = n / prev.W * 2 + (y & 1); if (sx < w && sy < h && l.Src[sy * w + sx]) l.Nn[i] = sy * w + sx; } }
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; if (!l.Hole[i]) continue; int n = l.Nn[i]; int s = n >= 0 ? n * 4 : -1; for (int c = 0; c < 4; c++) l.C[i * 4 + c] = s >= 0 ? l.C[s + c] : prev.C[(Math.Min(prev.H - 1, y / 2) * prev.W + Math.Min(prev.W - 1, x / 2)) * 4 + c]; }
            }
            foreach (int i in todo) if (l.Nn[i] < 0) l.Nn[i] = good[rnd.Next(good.Count)];
            for (int r = 0; r < rounds; r++)
            {
                foreach (int i in todo) l.Nd[i] = Dist(l, i, l.Nn[i], int.MaxValue);
                for (int pass = 0; pass < 3; pass++)
                {
                    int dir = pass % 2 == 0 ? 1 : -1; for (int z = dir > 0 ? 0 : todo.Count - 1; z >= 0 && z < todo.Count; z += dir)
                    {
                        int i = todo[z], best = l.Nn[i], bd = l.Nd[i]; for (int e = 0; e < 2; e++) { int st = e == 0 ? 1 : w, j = i - dir * st, n = l.Nn[j]; if (n < 0) n = -1; else n += dir * st; if (n < 0 || n >= l.Src.Length || !l.Src[n] || n == best) continue; int t = Dist(l, i, n, bd); if (t < bd) { bd = t; best = n; } }
                        for (int rad = Math.Max(w, h) / 2; rad >= 1; rad /= 2) { int sx = best % w + rnd.Next(-rad, rad + 1), sy = best / w + rnd.Next(-rad, rad + 1); if (sx < R || sy < R || sx >= w - R || sy >= h - R) continue; int n = sy * w + sx; if (!l.Src[n]) continue; int t = Dist(l, i, n, bd); if (t < bd) { bd = t; best = n; } } l.Nn[i] = best; l.Nd[i] = bd;
                    }
                }
                double mean = todo.Count == 0 ? 1 : todo.Average(i => (double)l.Nd[i]) + 60; var acc = new double[w * h * 4]; var ws = new double[w * h]; bool lastR = r == rounds - 1; int vr = lastR ? 1 : R;
                foreach (int i in todo) { double m = Math.Exp(-l.Nd[i] / mean); int n = l.Nn[i]; for (int y = -vr; y <= vr; y++) for (int x = -vr; x <= vr; x++) { int t = i + y * w + x; if (!l.Hole[t]) continue; int s = (n + y * w + x) * 4; ws[t] += m; for (int c = 0; c < 4; c++) acc[t * 4 + c] += l.C[s + c] * m; } }
                for (int i = 0; i < ws.Length; i++) if (ws[i] > 0) for (int c = 0; c < 4; c++) l.C[i * 4 + c] = (byte)Math.Min(255, acc[i * 4 + c] / ws[i] + 0.5);
            }
            return true;
        }
    }
}
