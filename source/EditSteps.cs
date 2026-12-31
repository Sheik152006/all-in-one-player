// The editor's commands in words, one per line, such as:  crop 16:9   look Vivid   select ellipse 10% 10% 50% 50%
// The PowerShell command and the tests use these; they call the same functions as the editor window.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace AioPlayer
{
    public static class EditSteps
    {
        public static readonly string[][] Help = {
            new[]{"auto","auto","Correct light and colour automatically"}, new[]{"look","look \"Golden hour\"","Apply a ready-made look: " + string.Join(", ", Adjust.Looks.Keys)}, new[]{"set","set exposure=0.4 shadows=30 temp=12","Change light and colour: " + string.Join(", ", Adjust.Defs["light"].Take(22).Select(p => p.Key)) + ", and hue/sat/lum followed by a colour, such as satBlue"},
            new[]{"curve","curve rgb 0,0 0.25,0.18 0.75,0.82 1,1","Tone curve for rgb, r, g or b"}, new[]{"filter","filter blur size=20","Add a filter: " + string.Join(", ", Adjust.Filters.Select(d => d + (Adjust.Defs[d].Length == 0 ? "" : " (" + string.Join(" ", Adjust.Defs[d].Select(p => p.Key)) + ")")))}, new[]{"lut","lut \"Blockbuster\" strength=70","Apply a colour LUT by name, or the path of a .cube file. Get-PhotoLut lists the names. 'lut none' takes it off"},
            new[]{"crop","crop 16:9   or   crop 100 50 1200 800   or   crop selection","Cut to a shape, or to left, top, width and height"}, new[]{"straighten","straighten 2.5","Turn by up to 45 degrees and cut the empty corners"}, new[]{"rotate","rotate 90","Turn by 90, 180 or 270 degrees"}, new[]{"flip","flip horizontal","Mirror: horizontal or vertical"}, new[]{"resize","resize 1920   or   resize 1920x1080   or   resize 50%","One number is the longest side"}, new[]{"canvas","canvas 1200 1200 White","Change the page around the picture without scaling it"}, new[]{"perspective","perspective 120,80 1500,60 1600,1100 90,1050","Straighten a slanted rectangle: top left, top right, bottom right, bottom left"},
            new[]{"select","select ellipse 20% 20% 60% 60% mode=add","all, none, invert, rect, ellipse (left top width height), polygon (x,y points), colour (x y tolerance=20 joined=1), hue (hue width), shadows, middle, highlights, subject, layer, border (px), smooth (px), save (name), load (name). mode: replace, add, subtract, intersect"}, new[]{"feather","feather 20","Soften the selection's edge"}, new[]{"grow","grow 5","Make the selection larger, or smaller below zero"},
            new[]{"remove","remove","Remove what is selected and fill it from the surroundings"}, new[]{"erase","erase","Make the selected part transparent"}, new[]{"fill","fill #F2A93B opacity=50","Fill the selection or the layer with a colour"}, new[]{"gradient","gradient 0,0 0,100% Black #00000000 round=0","Colour that changes from one point to another"},
            new[]{"brush","brush heal 300,200 340,210 size=60","A stroke through points. Kinds: paint, erase, clone (from=x,y), heal, blur, sharpen, lighten, darken, colour, grey, restore, smudge, push, bloat, pinch, twirl. size, hard, opacity, color, tip (" + string.Join(", ", Brush.Tips) + "), blend, mirror=x, y or xy"}, new[]{"text","text \"Sunset\" x=50% y=90% size=120 color=White font=\"Segoe UI\" bold=1 outline=4 outlinecolor=Black shadow=1 angle=0 bend=0","Add text. x and y are its middle. bend is -100 to 100"}, new[]{"shape","shape rect 10% 10% 200 100 fill=Orange color=Black line=4 round=12",string.Join(", ", Doc.Shapes) + ". points and deep (0.1 to 0.95) for stars"},
            new[]{"image","image \"D:\\logo.png\" x=90% y=90% width=300 opacity=80 blend=Normal angle=0","Place another picture on top"}, new[]{"layer","layer opacity=60 blend=Multiply","new, copy, cut, duplicate, delete, merge, flatten, up, down, colour (a colour), clip, fliph, flipv, bake, a layer's name to choose it, or opacity, blend, visible, name"}, new[]{"mask","mask add","add (from the selection), hide, remove, invert"},
            new[]{"style","style shadow size=20 colour=Black   or   style \"Gold\"   or   style none","Style of the chosen layer. Ready-made: " + string.Join(", ", Fx.Ready.Keys) + ". Parts: " + string.Join("; ", Fx.Parts.Select(p => p.Id + " (" + string.Join(" ", p.Set.Select(s => s.Key).Concat(p.Colours.Select(c => c[0]))) + ")"))}, new[]{"group","group new \"Title\"","new (from the chosen layer), or a group's name with opacity, blend, visible, or apart=1, merge=1. 'layer up' and 'layer down' move layers in and out"},
            new[]{"cutout","cutout","Hide the background with a mask, around the selection or what stands out"}, new[]{"distort","distort 10%,10% 90%,0 80%,90% 20%,100%","Pull the chosen layer's corners to four places"}, new[]{"align","align centre","left, centre, right, top, middle or bottom of the page or selection"}, new[]{"pattern","pattern Dots size=40 color=White opacity=50","Fill with a pattern: " + string.Join(", ", More.Patterns)}, new[]{"outline","outline 4 Red","Draw a line around the selection"},
            new[]{"levels","levels","Set black, white and middle automatically"}, new[]{"equalize","equalize 60","Spread the tones evenly. The number is the strength"}, new[]{"join","join light \"D:\\b.jpg\" \"D:\\c.jpg\"","Join this photo with others: " + string.Join(", ", Doc.Joins)} };

        static List<string> Split(string s) { var l = new List<string>(); var b = new StringBuilder(); char q = '\0'; bool any = false; foreach (char c in s) { if (q != '\0') { if (c == q) q = '\0'; else b.Append(c); } else if (c == '"' || c == '\'' && (b.Length == 0 || b[b.Length - 1] == '=')) { q = c; any = true; } else if (char.IsWhiteSpace(c)) { if (b.Length > 0 || any) l.Add(b.ToString()); b.Clear(); any = false; } else b.Append(c); } if (q != '\0') throw new ArgumentException("A quotation mark is not closed"); if (b.Length > 0 || any) l.Add(b.ToString()); return l; }
        static double N(string s) { double v; if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) || double.IsNaN(v) || double.IsInfinity(v)) throw new ArgumentException("'" + s + "' is not a number"); return v; }
        // A number, or the name of a choice.
        static double Num(Adjust.Param p, string s) { if (p.Of != null) { int i = Array.FindIndex(p.Of, x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase)); if (i >= 0) return i; double v; if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw new ArgumentException(p.Key + " is one of: " + string.Join(", ", p.Of)); } return Math.Max(p.Min, Math.Min(p.Max, N(s))); }
        static double At(string s, double whole) { return s.EndsWith("%") ? N(s.TrimEnd('%')) / 100 * whole : N(s); }
        static Point Pt(string s, Doc d) { var p = s.Split(','); if (p.Length != 2) throw new ArgumentException("'" + s + "' is not a point. Write it as x,y"); return new Point(At(p[0], d.S.W), At(p[1], d.S.H)); }

        public static void Run(Doc d, string line)
        {
            var all = Split(line); if (all.Count == 0 || all[0].StartsWith("#")) return; string cmd = all[0].ToLowerInvariant(); var o = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var a = new List<string>();
            for (int i = 1; i < all.Count; i++) { int e = all[i].IndexOf('='); if (e > 0 && !(cmd == "text" && i == 1) && !(cmd == "image" && i == 1)) o[all[i].Substring(0, e)] = all[i].Substring(e + 1); else a.Add(all[i]); } var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Func<string, string, string> S = (k, v) => { used.Add(k); return o.ContainsKey(k) ? o[k] : v; }; Func<string, double, double> D = (k, v) => { used.Add(k); return o.ContainsKey(k) ? N(o[k]) : v; }; Func<string, double, double, double> P = (k, whole, v) => { used.Add(k); return o.ContainsKey(k) ? At(o[k], whole) : v; };
            Action<int> need = n => { if (a.Count < n) throw new ArgumentException("'" + cmd + "' needs more values. Example: " + (Help.Where(h => h[0] == cmd).Select(h => h[1]).FirstOrDefault() ?? "")); }; double W = d.S.W, H = d.S.H;
            Func<int, Rect> box = i => { need(i + 4); return new Rect(At(a[i], W), At(a[i + 1], H), Math.Max(0, At(a[i + 2], W)), Math.Max(0, At(a[i + 3], H))); };
            Action<string, Adjust> values = (type, adj) => { foreach (var x in o) { var p = Adjust.Find(type, x.Key); if (p == null) throw new ArgumentException("There is no setting called '" + x.Key + "' in " + type + ". Settings: " + string.Join(", ", Adjust.Defs[type].Select(q => q.Key))); used.Add(x.Key); adj[p.Key] = Num(p, x.Value); } };
            d.Change(cmd, () =>
            {
                switch (cmd)
                {
                    case "auto": d.Auto(d.LightLayer().A); break;
                    case "look": need(1); d.LightLayer().A.Look(string.Join(" ", a)); break;
                    case "lut": need(1); { var nm = string.Join(" ", a); double st = D("strength", 100); if (st < 0 || st > 100) throw new ArgumentException("strength is 0 to 100"); d.SetLut(nm.ToLowerInvariant() == "none" ? null : Lut.Get(nm), st); } break;
                    case "set": values("light", d.LightLayer().A); break;
                    case "curve": { need(3); var k = a[0].ToLowerInvariant(); if (!new[] { "rgb", "r", "g", "b" }.Contains(k)) throw new ArgumentException("A curve is for rgb, r, g or b"); d.LightLayer().A.Curves[k] = a.Skip(1).Select(x => { var p = x.Split(','); if (p.Length != 2) throw new ArgumentException("Write curve points as in,out from 0 to 1"); return new Point(Math.Max(0, Math.Min(1, N(p[0]))), Math.Max(0, Math.Min(1, N(p[1])))); }).ToList(); break; }
                    case "filter": need(1); { var t = a[0].ToLowerInvariant(); if (t == "light" || t == "lut") throw new ArgumentException(t == "lut" ? "Use 'lut' and a name" : "Use 'set' for light and colour"); values(t, d.NewAdjust(t).A); } break;
                    case "crop":
                        need(1); if (a[0] == "selection") { if (d.S.Sel == null) throw new ArgumentException("Nothing is selected"); var b = Doc.Bounds(d.S.Sel); d.Crop(new Rect(b.X, b.Y, b.Width, b.Height), 0); }
                        else if (a[0].Contains(':')) { var p = a[0].Split(':'); double r = N(p[0]) / N(p[1]); if (!(r > 0) || double.IsInfinity(r)) throw new ArgumentException("That shape is not possible"); d.Crop(d.Inside(0, r), 0); }
                        else { var r = Rect.Intersect(box(0), new Rect(0, 0, W, H)); if (r.IsEmpty || r.Width < 1 || r.Height < 1) throw new ArgumentException("That part is outside the picture, which is " + W + " x " + H); d.Crop(r, 0); } break;
                    case "straighten": { need(1); double an = N(a[0]); if (Math.Abs(an) > 45) throw new ArgumentException("Straighten works from -45 to 45 degrees"); d.Crop(d.Inside(an, 0), an); break; }
                    case "rotate": { need(1); double r = N(a[0]); if (r % 90 != 0) throw new ArgumentException("Rotate works in steps of 90 degrees. Use 'straighten' for small angles"); d.Turn((int)r); break; }
                    case "flip": need(1); if (a[0] == "" || !"hv".Contains(char.ToLower(a[0][0]))) throw new ArgumentException("Flip horizontal or vertical"); d.Flip(char.ToLower(a[0][0]) == 'h'); break;
                    case "resize": { need(1); var t = a[0].ToLowerInvariant(); double w, h; if (t.Contains('x')) { var p = t.Split('x'); w = p[0] == "" ? W * N(p[1]) / H : N(p[0]); h = p[1] == "" ? H * w / W : N(p[1]); } else { double k = t.EndsWith("%") ? N(t.TrimEnd('%')) / 100 : N(t) / Math.Max(W, H); w = W * k; h = H * k; } d.Resize((int)Math.Max(1, Math.Round(w)), (int)Math.Max(1, Math.Round(h))); break; }
                    case "canvas": { need(2); d.Canvas((int)At(a[0], W), (int)At(a[1], H), a.Count > 2 ? Doc.C(a[2]) : Colors.Transparent); break; }
                    case "perspective": need(4); d.Perspective(a.Take(4).Select(x => Pt(x, d)).ToArray()); break;
                    case "select":
                        {
                            need(1); int m = Array.IndexOf(new[] { "replace", "add", "subtract", "intersect" }, S("mode", "replace")); if (m < 0) throw new ArgumentException("mode is replace, add, subtract or intersect");
                            switch (a[0].ToLowerInvariant())
                            {
                                case "all": d.SelectAll(); break; case "none": d.S.Sel = null; break; case "invert": d.Invert(); break; case "rect": d.Combine(d.Polygon(Doc.RectPoints(box(1))), m); break; case "ellipse": d.Combine(d.Polygon(Doc.OvalPoints(box(1))), m); break;
                                case "polygon": need(4); d.Combine(d.Polygon(a.Skip(1).Select(x => Pt(x, d)).ToList()), m); break; case "colour": case "color": need(3); d.Combine(d.Similar((int)At(a[1], W), (int)At(a[2], H), D("tolerance", 20), D("joined", 1) != 0), m); break;
                                case "hue": need(2); d.Hue(N(a[1]), a.Count > 2 ? N(a[2]) : 25, m); break; case "shadows": case "middle": case "highlights": d.Tones(a[0].ToLowerInvariant(), m); break; case "subject": d.Subject(m); break; case "layer": d.FromLayer(); break; case "border": need(2); d.Border(N(a[1])); break; case "smooth": need(2); d.Smoothen(N(a[1])); break; case "save": d.KeepSel(a.Count > 1 ? a[1] : null); break; case "load": need(2); d.LoadSel(a[1]); break; default: throw new ArgumentException("There is no selection called '" + a[0] + "'");
                            } break;
                        }
                    case "feather": need(1); d.Feather(N(a[0])); break;
                    case "grow": need(1); d.Grow(N(a[0])); break;
                    case "remove": d.RemoveObject(); break;
                    case "erase": if (d.S.Sel == null) throw new ArgumentException("Select a part first"); d.Below(); d.Clear(); break;
                    case "fill": need(1); d.Below(); d.FillSel(new Brush { Color = Doc.C(a[0]), Opacity = D("opacity", 100) / 100 }); break;
                    case "gradient": need(4); d.Below(); d.Gradient(Pt(a[0], d), Pt(a[1], d), Doc.C(a[2]), Doc.C(a[3]), D("round", 0) != 0, D("opacity", 100) / 100); break;
                    case "brush":
                        {
                            need(2); var b = new Brush { Mode = a[0].ToLowerInvariant() == "color" ? "colour" : a[0].ToLowerInvariant(), Size = P("size", Math.Max(W, H), 60), Hard = D("hard", 70) / 100, Opacity = D("opacity", 100) / 100, Color = Doc.C(S("color", "Black")), Tip = S("tip", "round").ToLowerInvariant(), Blend = Mode(S("blend", "Normal")), MirrorX = S("mirror", "").Contains("x"), MirrorY = S("mirror", "").Contains("y") }; if (!Brush.Tips.Contains(b.Tip)) throw new ArgumentException("tip is one of: " + string.Join(", ", Brush.Tips)); if (!Brush.Modes.Contains(b.Mode)) throw new ArgumentException("There is no brush called '" + a[0] + "'. Brushes: " + string.Join(", ", Brush.Modes)); if (b.Mode == "clone") { var f = S("from", null); if (f == null) throw new ArgumentException("clone needs from=x,y"); b.From = Pt(f, d); }
                            if (d.S.Now != null && d.S.Now.A != null && !Stroke.OnMask) d.Below(); if (b.Mode != "paint" && b.Mode != "erase" && b.Mode != "clone") { var at = Pt(a[1], d); d.Aim(new System.Windows.Int32Rect((int)(at.X - b.Size / 2), (int)(at.Y - b.Size / 2), (int)b.Size + 1, (int)b.Size + 1)); } var s = new Stroke(d, b); foreach (var x in a.Skip(1)) s.To(Pt(x, d)); s.End(); break;
                        }
                    case "text":
                        {
                            need(1); d.Top(); var t = new TextInfo { Text = a[0].Replace("\\n", "\n"), Size = P("size", H, H / 12), Color = S("color", "White"), Font = S("font", "Segoe UI"), Bold = D("bold", 0) != 0, Italic = D("italic", 0) != 0, Line = D("outline", 0), LineColor = S("outlinecolor", "Black"), Shadow = D("shadow", 0) != 0, Align = S("align", "center"), Bend = Math.Max(-100, Math.Min(100, D("bend", 0))) };
                            var l = d.AddText(t, 0, 0); l.CX = P("x", W, W / 2); l.CY = P("y", H, H / 2); l.Angle = D("angle", 0); l.Opacity = Math.Max(0, Math.Min(1, D("opacity", 100) / 100)); d.Raster(l); break;
                        }
                    case "shape": { need(5); var k = a[0].ToLowerInvariant(); if (!Doc.Shapes.Contains(k)) throw new ArgumentException("Shapes: " + string.Join(", ", Doc.Shapes)); double x = At(a[1], W), y = At(a[2], H), w = At(a[3], W), h = At(a[4], H); bool open = k == "line" || k == "arrow"; d.Top(); if (w < 0) { x += w; } if (h < 0) y += h; var l = d.AddShape(new ShapeInfo { Kind = k, W = Math.Abs(w), H = Math.Abs(h), FlipY = w < 0 != h < 0, Fill = S("fill", "#F2A93B"), Color = S("color", "Black"), Line = D("line", open ? 8 : 0), Round = D("round", 0), Points = (int)Math.Max(3, Math.Min(60, D("points", 5))), Deep = Math.Max(0.1, Math.Min(0.95, D("deep", 0.45))) }, x, y); l.Opacity = Math.Max(0, Math.Min(1, D("opacity", 100) / 100)); break; }
                    case "image":
                        {
                            need(1); if (!File.Exists(a[0])) throw new ArgumentException("This picture was not found: " + a[0]); d.Top(); var l = d.AddImage(Photos.Load(a[0]).Image, Path.GetFileNameWithoutExtension(a[0])); if (o.ContainsKey("width")) l.SX = l.SY = P("width", W, W) / l.Src.W; l.CX = P("x", W, W / 2); l.CY = P("y", H, H / 2); l.Angle = D("angle", 0); l.Opacity = Math.Max(0, Math.Min(1, D("opacity", 100) / 100)); l.Blend = Mode(S("blend", "Normal")); d.Raster(l); break;
                        }
                    case "layer":
                        {
                            if (a.Count > 0) switch (a[0].ToLowerInvariant())
                                {
                                    case "new": d.NewLayer(); break; case "copy": d.CopyToLayer(false, false); break; case "cut": d.CopyToLayer(false, true); break; case "duplicate": d.Duplicate(); break; case "delete": d.Remove(); break; case "merge": d.MergeDown(); break; case "flatten": d.Flatten(); break; case "up": d.MoveLayer(1); break; case "down": d.MoveLayer(-1); break; case "colour": case "color": need(2); d.Fill(Doc.C(a[1])); break; case "clip": d.Clip(); break; case "fliph": d.FlipLayer(true); break; case "flipv": d.FlipLayer(false); break; case "bake": d.BakeStyle(); break;
                                    default: int i = d.S.Layers.FindIndex(l => string.Equals(l.Name, string.Join(" ", a), StringComparison.OrdinalIgnoreCase)); if (i < 0) throw new ArgumentException("There is no layer called '" + string.Join(" ", a) + "'. Layers: " + string.Join(", ", d.S.Layers.Select(l => l.Name))); d.S.Active = i; break;
                                }
                            var n = d.S.Now; if (o.ContainsKey("opacity")) n.Opacity = Math.Max(0, Math.Min(1, D("opacity", 100) / 100)); if (o.ContainsKey("blend")) n.Blend = Mode(S("blend", "")); if (o.ContainsKey("visible")) n.Visible = D("visible", 1) != 0; if (o.ContainsKey("name")) n.Name = S("name", ""); break;
                        }
                    case "mask": need(1); switch (a[0].ToLowerInvariant()) { case "add": d.AddMask(); break; case "hide": d.AddMask(true); break; case "remove": d.S.Now.Mask = null; break; case "invert": d.InvertMask(); break; default: throw new ArgumentException("mask add, hide, remove or invert"); } break;
                    case "style":
                        {
                            need(1); var n = d.S.Now; if (n == null || n.A != null) throw new ArgumentException("Choose a picture, text or shape layer first"); var k = string.Join(" ", a); if (k.ToLowerInvariant() == "none") { n.Fx = null; break; } var rd = Fx.Ready.Keys.FirstOrDefault(x => string.Equals(x, k, StringComparison.OrdinalIgnoreCase)); if (rd != null) { n.Fx = Fx.Of(rd); break; } var part = Fx.Find(k.ToLowerInvariant()); if (part == null) throw new ArgumentException("There is no style called '" + k + "'. Styles: " + string.Join(", ", Fx.Ready.Keys) + ". Parts: " + string.Join(", ", Fx.Parts.Select(x => x.Id))); if (n.Fx == null) n.Fx = new Fx(); n.Fx.V[part.Id] = 1;
                            foreach (var x in o) { var key = x.Key.ToLowerInvariant() == "color" ? "colour" : x.Key.ToLowerInvariant(); var pr = part.Set.FirstOrDefault(q => q.Key == key); if (pr != null) n.Fx[part.Id, pr.Key] = Num(pr, x.Value); else if (part.Colours.Any(c => c[0] == key)) n.Fx.C[part.Id + "." + key] = Doc.C(x.Value).ToString(); else throw new ArgumentException("There is no setting called '" + x.Key + "' in " + part.Id + ". Settings: " + string.Join(", ", part.Set.Select(q => q.Key).Concat(part.Colours.Select(c => c[0])))); used.Add(x.Key); } break;
                        }
                    case "group":
                        {
                            need(1); if (a[0].ToLowerInvariant() == "new") { d.NewGroup(a.Count > 1 ? a[1] : null); break; } var k = d.S.Groups.Keys.FirstOrDefault(x => string.Equals(x, string.Join(" ", a), StringComparison.OrdinalIgnoreCase)); if (k == null) throw new ArgumentException("There is no group called '" + string.Join(" ", a) + "'. Groups: " + string.Join(", ", d.S.Groups.Keys)); var g = d.S.Groups[k]; if (o.ContainsKey("opacity")) g.Opacity = Math.Max(0, Math.Min(1, D("opacity", 100) / 100)); if (o.ContainsKey("blend")) g.Blend = Mode(S("blend", "")); if (o.ContainsKey("visible")) g.Visible = D("visible", 1) != 0; if (D("merge", 0) != 0) d.MergeGroup(k); else if (D("apart", 0) != 0) d.Ungroup(k); break;
                        }
                    case "cutout": d.CutOut(); break; case "distort": need(4); d.Distort(a.Take(4).Select(x => Pt(x, d)).ToArray()); break; case "align": need(1); d.Align(a[0].ToLowerInvariant() == "center" ? "centre" : a[0].ToLowerInvariant()); break;
                    case "pattern": { need(1); int k = Array.FindIndex(More.Patterns, x => string.Equals(x, a[0], StringComparison.OrdinalIgnoreCase)); if (k < 0) throw new ArgumentException("Patterns: " + string.Join(", ", More.Patterns)); d.Below(); d.Pattern(k, P("size", W, W / 24), Doc.C(S("color", "White")), D("opacity", 100) / 100); break; }
                    case "outline": need(1); d.Outline(Math.Max(1, N(a[0])), Doc.C(a.Count > 1 ? a[1] : S("color", "White"))); break; case "levels": d.AutoLevels(); break; case "equalize": d.Equalize(a.Count > 0 ? N(a[0]) : 60); break;
                    case "join": { need(2); foreach (var x in a.Skip(1)) if (!File.Exists(x)) throw new ArgumentException("This photo was not found: " + x); if (d.Path == "" || !File.Exists(d.Path)) throw new ArgumentException("join needs a photo that is saved on this PC"); var r = Doc.Join(new[] { d.Path }.Concat(a.Skip(1)).ToList(), a[0].ToLowerInvariant()); var p = r.S.Layers[0].P; d.S.Layers.Clear(); d.S.Groups.Clear(); d.S.Sel = null; d.S.W = p.W; d.S.H = p.H; d.S.Active = -1; d.Add(new Layer { Name = "Joined photos", P = p }); break; }
                    default: throw new ArgumentException("There is no step called '" + cmd + "'. Steps: " + string.Join(", ", Help.Select(h => h[0])));
                }
                var extra = o.Keys.Where(k => !used.Contains(k)).ToList(); if (extra.Count > 0) throw new ArgumentException("'" + cmd + "' has no setting called '" + extra[0] + "'");
            });
        }
        static int Mode(string s) { int i = Array.FindIndex(Blends.Names, x => string.Equals(x, s.Replace("color", "colour").Replace("Color", "Colour"), StringComparison.OrdinalIgnoreCase)); if (i < 0) throw new ArgumentException("There is no blend mode called '" + s + "'. Modes: " + string.Join(", ", Blends.Names)); return i; }
    }
}
