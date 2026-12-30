// More of the photo editor's window: grouped filters, layer styles and groups, and the longer menu.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AioPlayer
{
    public partial class Editor
    {
        public static bool Four(string tool) { return tool == "perspective" || tool == "distort"; }
        public static readonly string[] Warps = { "push", "bloat", "pinch", "twirl" }, TipNames = { "Round tip", "Square tip", "Flat pen", "Chalk", "Spray", "Dotted line" }; public string Warp = "push", Tip = "round"; public bool MirrorX, MirrorY; public int PaintBlend, ShapePoints = 5, Guides; public double ShapeDeep = 0.45, ShapeRound;
        void ClosePoly() { var t = Trail; Trail = null; View.InvalidateVisual(); if (t == null) return; for (int i = t.Count - 1; i > 0; i--) if ((View.ToView(t[i]) - View.ToView(t[i - 1])).Length < 3) t.RemoveAt(i); if (t.Count < 3) { Note("Click three corners or more"); return; } Edit("Straight-line lasso", () => { D.Combine(D.Polygon(t), Mod()); OffAdjust(); }); }

        // ---------- filters, in groups that can be searched ----------
        string filterFind = "";
        void FilterGrid()
        {
            var find = new TextBox { Text = filterFind, ToolTip = "Type part of a filter's name", Margin = new Thickness(0, 0, 0, 6) }; AutomationProperties.SetName(find, "Find a filter"); var hint = Shell.Words("Find a filter", "Muted", 13); hint.IsHitTestVisible = false; hint.Margin = new Thickness(11, 7, 0, 0); var g = new Grid(); g.Children.Add(find); g.Children.Add(hint); page.Children.Add(g); var list = new StackPanel(); page.Children.Add(list);
            Action<IEnumerable<string>, Panel> put = (ids, to) => { var f = new UniformGrid2(); foreach (var x in ids) { var id = x; var b = new Button { Content = new TextBlock { Text = Adjust.Names[id], TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }, Margin = new Thickness(3), Padding = new Thickness(6, 7, 6, 7) }; AutomationProperties.SetName(b, Adjust.Names[id]); b.Click += (o, e) => Try(() => AddFilter(id)); f.Children.Add(b); } to.Children.Add(f); };
            Action draw = () => { list.Children.Clear(); hint.Visibility = find.Text == "" ? Visibility.Visible : Visibility.Collapsed; var q = find.Text.Trim(); if (q != "") { var hit = Adjust.Filters.Where(x => Adjust.Names[x].IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); if (hit.Count == 0) list.Children.Add(Shell.Words("No filter has that name", "Muted", 12)); else put(hit, list); return; } foreach (var gr in More.Groups) { var name = gr; var ex = new StackPanel(); var b = new Button { Tag = name, Margin = new Thickness(-8, 2, -8, 2) }; var ids = Adjust.Filters.Where(x => More.GroupOf(x) == name).ToList(); var d = new DockPanel(); var ar = Shell.Words("", "Muted", 10); ar.SetResourceReference(TextBlock.FontFamilyProperty, "Icons"); ar.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(ar, Dock.Right); d.Children.Add(ar); d.Children.Add(Shell.Words(name + "  " + ids.Count, "Text", 13)); b.Content = d; b.SetResourceReference(StyleProperty, "Nav"); AutomationProperties.SetName(b, name + " filters"); string key = "filters " + name; bool made = false; Action<bool> set = on => { if (on && !made) { made = true; put(ids, ex); } ex.Visibility = on ? Visibility.Visible : Visibility.Collapsed; ar.Text = on ? "\uE70E" : "\uE70D"; if (on) open.Add(key); else open.Remove(key); }; b.Click += (s, e) => set(ex.Visibility != Visibility.Visible); set(open.Contains(key)); list.Children.Add(b); list.Children.Add(ex); } };
            find.TextChanged += (s, e) => { filterFind = find.Text; draw(); }; draw();
        }
        class UniformGrid2 : System.Windows.Controls.Primitives.UniformGrid { public UniformGrid2() { Columns = 2; Margin = new Thickness(-3, 0, -3, 4); } }

        // ---------- groups ----------
        FrameworkElement GroupRow(string name, GroupInfo g)
        {
            var d = new DockPanel(); Func<string, string, Action, Button> small = (gl, n, a) => { var b = Icon(gl, n, a); b.Width = 28; b.Height = 30; b.FontSize = 12; return b; }; d.Children.Add(small(g.Visible ? "\uE7B3" : "\uED1A", (g.Visible ? "Hide " : "Show ") + name, () => Edit(g.Visible ? "Hide group" : "Show group", () => { var x = D.S.Groups[name]; x.Visible = !x.Visible; }))); var more = small("\uE712", "More for " + name, () => { }); more.Click += (s, e) => sh.Pop(GroupMenu(name), more, System.Windows.Controls.Primitives.PlacementMode.Bottom); DockPanel.SetDock(more, Dock.Right); d.Children.Add(more); d.Children.Add(small(g.Open ? "\uE70D" : "\uE76C", g.Open ? "Close " + name : "Open " + name, () => { D.S.Groups[name].Open = !g.Open; LayerList(); }));
            var t = Shell.Words(name + (g.Opacity < 1 ? "  " + (g.Opacity * 100).ToString("0") + "%" : ""), "Text", 13); t.FontWeight = FontWeights.SemiBold; t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(6, 0, 0, 0); d.Children.Add(t); return new Border { Child = d, Padding = new Thickness(2, 2, 2, 2), Margin = new Thickness(-4, 2, -4, 2), Tag = name };
        }
        ContextMenu GroupMenu(string name)
        {
            var m = new ContextMenu(); sh.Item(m, "Rename\u2026", false, () => AskWord("Name this group", name, v => Edit("Rename group", () => D.RenameGroup(name, v)))); var op = sh.Item(m, "Opacity", false, null); foreach (var x in new[] { 100, 75, 50, 25 }) { int v = x; sh.Item(op, v + "%", Math.Abs(D.S.Groups[name].Opacity * 100 - v) < 0.5, () => Edit("Group opacity", () => D.S.Groups[name].Opacity = v / 100.0)); } var bl = sh.Item(m, "Blend", false, null); for (int i = 0; i < Blends.Names.Length; i++) { int k = i; sh.Item(bl, Blends.Names[i], D.S.Groups[name].Blend == k, () => Edit("Group blend", () => D.S.Groups[name].Blend = k)); }
            sh.Item(m, "Merge the group", false, () => Try(() => Edit("Merge group", () => D.MergeGroup(name)))); sh.Item(m, "Take the group apart", false, () => Edit("Ungroup", () => D.Ungroup(name))); return m;
        }
        void AskWord(string head, string now, Action<string> done) { Card(head, c => { var t = new TextBox { Text = now }; AutomationProperties.SetName(t, head); c.Children.Add(t); t.SelectAll(); return t; }, new Choice("OK", () => { var v = ((TextBox)cardFocus).Text.Trim(); Hide(); if (v != "") done(v); }), new Choice("Cancel", Hide)); }

        // ---------- layer style ----------
        StackPanel styleBox; int styleShown = -1, styleAt; readonly HashSet<string> styleOpen = new HashSet<string>();
        void StyleBox()
        {
            if (styleBox == null) return; var l = D.S.Now; int id = l == null || l.A != null ? 0 : l.Id; if (id == styleShown) return; styleShown = id; styleBox.Children.Clear(); if (sync.Count > styleAt) sync.RemoveRange(styleAt, sync.Count - styleAt); if (id == 0) return; bool was = syncing; syncing = true;
            var t = Shell.Words("Layer style", "Text", 14); t.FontWeight = FontWeights.SemiBold; styleBox.Children.Add(Gap(t, 18, 6)); var ready = new[] { "Ready-made styles\u2026" }.Concat(Fx.Ready.Keys).ToArray(); var pk = new ComboBox { ItemsSource = ready, SelectedIndex = 0, Height = 30, ToolTip = "Ready-made styles" }; AutomationProperties.SetName(pk, "Ready-made styles"); pk.SelectionChanged += (s, e) => { if (pk.SelectedIndex > 0) { var n = ready[pk.SelectedIndex]; Try(() => Edit("Style: " + n, () => D.Find(id).Fx = Fx.Of(n))); styleShown = -1; Dispatcher.BeginInvoke(new Action(LayerList)); } }; styleBox.Children.Add(Gap(pk, 0, 6));
            if (l.Name == "Photo" || l.P != null && l.P.W == D.S.W && l.P.H == D.S.H && !l.Placed && D.S.Active == 0) { var n = Shell.Words("Most styles follow the layer\u2019s outline, so they show on text, shapes and cut-out pictures, not on a photo that fills the page.", "Muted", 12); n.TextWrapping = TextWrapping.Wrap; styleBox.Children.Add(Gap(n, 0, 6)); }
            foreach (var p0 in Fx.Parts)
            {
                var p = p0; var body = new StackPanel { Margin = new Thickness(0, 0, 0, 6) }; Func<Fx> now = () => { var q = D.Find(id); return q == null || q.Fx == null ? new Fx() : q.Fx; }; Func<Fx> own = () => { var q = D.Find(id); if (q.Fx == null) q.Fx = new Fx(); return q.Fx; }; var head = Row(new Adjust.Param(p.Id, p.Name, 0, 1, 1, 0), () => now().On(p.Id) ? 1 : 0, v => { Edit(p.Name, () => own().V[p.Id] = v); body.Visibility = v >= 0.5 ? Visibility.Visible : Visibility.Collapsed; }); styleBox.Children.Add(head);
                foreach (var c0 in p.Colours) { var c = c0; var b = new ColourButton { Colour = Doc.C(now().Colour(p.Id, c[0])), HorizontalAlignment = HorizontalAlignment.Right }; AutomationProperties.SetName(b, p.Name + " " + c[1]); b.Picked += v => Edit(p.Name + " colour", () => own().C[p.Id + "." + c[0]] = v.ToString(), false, "fxc" + id + p.Id + c[0]); sync.Add(() => b.Colour = Doc.C(now().Colour(p.Id, c[0]))); var d = new DockPanel { Margin = new Thickness(0, 2, 0, 2), LastChildFill = false }; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); var w = Shell.Words(c[1], "Muted", 12.5); w.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(w); body.Children.Add(d); }
                foreach (var s0 in p.Set) { var s = s0; body.Children.Add(Row(s, () => now()[p.Id, s.Key], v => { View.Coarse = true; Edit(p.Name, () => own()[p.Id, s.Key] = v, false, "fx" + id + p.Id + s.Key); })); } sync.Add(() => body.Visibility = now().On(p.Id) ? Visibility.Visible : Visibility.Collapsed); body.Visibility = now().On(p.Id) ? Visibility.Visible : Visibility.Collapsed; styleBox.Children.Add(body);
            }
            var r = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; Action<string, string, Action> add = (n, tip, a) => { var b = Btn(n, a, tip); b.Margin = new Thickness(0, 0, 6, 6); r.Children.Add(b); }; add("Copy style", "Copy this layer\u2019s style", () => { var q = D.Find(id); if (q.Fx == null || !q.Fx.Any) throw new InvalidOperationException("This layer has no style"); copied = q.Fx.Copy(); Note("Style copied"); }); add("Paste style", "Give this layer the copied style", () => { if (copied == null) throw new InvalidOperationException("Copy a style first"); Edit("Paste style", () => D.Find(id).Fx = copied.Copy()); }); add("Remove style", null, () => Edit("Remove style", () => D.Find(id).Fx = null)); add("Turn into pixels", "Draw the style into the layer", () => Edit("Style to pixels", D.BakeStyle)); styleBox.Children.Add(r); syncing = was;
        }
        static Fx copied;

        // ---------- the longer menu ----------
        void PlusMenu(ContextMenu m)
        {
            Func<string, MenuItem> sub = n => sh.Item(m, n, false, null); Action<MenuItem, string, Action> i = (to, n, a) => sh.Item(to, n, false, () => Try(a)); double px = Math.Max(2, D.S.W / 300.0);
            var s = sub("Select by"); i(s, "Subject", () => Edit("Find the subject", () => D.Subject(0))); i(s, "Shadows", () => Edit("Select shadows", () => D.Tones("shadows", SelMode))); i(s, "Middle tones", () => Edit("Select middle tones", () => D.Tones("middle", SelMode))); i(s, "Highlights", () => Edit("Select highlights", () => D.Tones("highlights", SelMode))); s.Items.Add(new Separator()); for (int k = 0; k < 8; k++) { var b = Adjust.Bands[k]; double h = Adjust.Hues[k]; i(s, b + " parts", () => Edit("Select " + b.ToLower(), () => D.Hue(h, k == 1 || b == "Orange" || b == "Red" ? 18 : 28, SelMode))); } s.Items.Add(new Separator()); i(s, "This layer\u2019s outline", () => Edit("Select layer outline", D.FromLayer));
            var e = sub("Change the selection"); i(e, "Only its border", () => { NeedSel(); Edit("Selection border", () => D.Border(px * 3)); }); i(e, "Smooth its outline", () => { NeedSel(); Edit("Smooth selection", () => D.Smoothen(px * 2)); }); i(e, "Draw a line around it", () => { NeedSel(); Edit("Outline selection", () => D.Outline(Math.Max(2, px * 1.5), Fore)); }); i(e, "Keep it for later", () => { NeedSel(); Edit("Keep selection", () => D.KeepSel(null)); Note("Kept. Bring it back from this menu"); }); foreach (var n in D.S.Sels.Keys.ToList()) { var nm = n; i(e, "Bring back \u201C" + nm + "\u201D", () => Edit("Bring back selection", () => D.LoadSel(nm))); }
            i2(m, "Cut out the subject", () => { View.Cursor = Cursors.Wait; try { Edit("Cut out the subject", D.CutOut); } finally { SetTool("move"); } Note("The background is hidden with a mask. Paint on the mask to correct it"); });
            var p = sub("Fill with a pattern"); for (int k = 0; k < More.Patterns.Length; k++) { int kind = k; i(p, More.Patterns[k], () => Edit("Pattern", () => { D.Below(); D.Pattern(kind, Math.Max(8, D.S.W / 24.0), Fore, Strength); })); } var y = sub("Layer"); i(y, "Colour layer", () => Edit("Colour layer", () => { D.Top(); D.Fill(Fore); })); i(y, "Mirror left to right", () => { Movable(); Edit("Mirror layer", () => D.FlipLayer(true)); }); i(y, "Mirror top to bottom", () => { Movable(); Edit("Mirror layer", () => D.FlipLayer(false)); });
            var a0 = sub("Automatic"); i(a0, "Levels", () => Edit("Automatic levels", D.AutoLevels)); i(a0, "Even tones", () => Edit("Even tones", () => D.Equalize())); i(a0, "Light and colour", Auto);
            var g = sub("Guides"); string[] gn = { "None", "Thirds", "Middle", "Grid" }; for (int k = 0; k < 4; k++) { int v = k; sh.Item(g, gn[k], Guides == k, () => { Guides = v; View.InvalidateVisual(); }); }
            var j = sub("Join several photos"); string[] jn = { "Best light (HDR)\u2026", "Sharpest parts (focus stack)\u2026", "Remove what moves\u2026", "Average, less noise\u2026", "Light trails\u2026" }; for (int k = 0; k < 5; k++) { var how = Doc.Joins[k]; i(j, jn[k], () => JoinPick(how)); } i2(m, "Do the same to other photos\u2026", BatchPick);
        }
        void i2(ItemsControl m, string n, Action a) { sh.Item(m, n, false, () => Try(a)); }
        static readonly string PhotoFilter = "Photos|" + string.Join(";", Media.Photo.Select(x => "*" + x)) + "|All files|*.*";
        void JoinPick(string how) { var d = new Microsoft.Win32.OpenFileDialog { Filter = PhotoFilter, Multiselect = true, Title = "Choose the photos to join" }; if (D.Path != "") d.InitialDirectory = Path.GetDirectoryName(D.Path); if (d.ShowDialog(sh.Win) == true) JoinFiles(d.FileNames, how); }
        public bool Working { get; private set; }
        public void JoinFiles(string[] files, string how)
        {
            if (Working) return; Working = true; IsEnabled = false; Note("Joining " + files.Length + " photos\u2026"); Task.Run(() => Doc.Join(files, how, true, k => Dispatcher.BeginInvoke(new Action(() => Note("Joining photos\u2026 " + (k * 100).ToString("0") + "%"))))).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                Working = false; IsEnabled = true; Pool.Clear(); if (Closed) return; if (t.IsFaulted) { var x = t.Exception.GetBaseException(); Note(x is OutOfMemoryException ? "There was not enough memory for that. Choose fewer photos" : "They could not be joined: " + x.Message); return; } var r = t.Result; Try(() => Edit("Join photos", () => { D.Top(); var p = r.S.Layers[0].P; D.Add(new Layer { Name = "Joined photos", P = p, X = (D.S.W - p.W) / 2, Y = (D.S.H - p.H) / 2 }); if (p.W != D.S.W || p.H != D.S.H) D.Reshape(p.W, p.H, new Matrix(1, 0, 0, 1, (p.W - D.S.W) / 2, (p.H - D.S.H) / 2)); }, true)); Note("Joined " + files.Length + " photos into a new layer");
            })));
        }
        void BatchPick()
        {
            var rec = D.Recipe(); if (rec.Count == 0) throw new InvalidOperationException("Change the light or colour, or add a filter over the whole picture first. The same changes can then go to other photos"); var d = new Microsoft.Win32.OpenFileDialog { Filter = PhotoFilter, Multiselect = true, Title = "Choose the photos to change" }; if (D.Path != "") d.InitialDirectory = Path.GetDirectoryName(D.Path); if (d.ShowDialog(sh.Win) != true) return; var files = d.FileNames; string to = Path.Combine(Path.GetDirectoryName(files[0]), "Edited");
            Card("Change " + files.Length + (files.Length == 1 ? " photo" : " photos"), c => { var t = Shell.Words("Applies " + rec.Count + (rec.Count == 1 ? " change" : " changes") + " to copies in \u201C" + to + "\u201D. The originals stay as they are.", "Muted", 13); t.TextWrapping = TextWrapping.Wrap; c.Children.Add(t); return null; }, new Choice("Make the copies", () => { Hide(); BatchRun(files, to); }), new Choice("Cancel", Hide));
        }
        public void BatchRun(string[] files, string to)
        {
            if (Working) return; Working = true; IsEnabled = false; var rec = D.Recipe(); int bad = 0; string why = null; Task.Run(() => Doc.Batch(rec, files, to, ".jpg", quality, 0, i => { Dispatcher.BeginInvoke(new Action(() => Note("Photo " + (i + 1) + " of " + files.Length + "\u2026"))); return !Closed; }, (f, ex) => { bad++; why = ex.Message; sh.Store.Log("Batch " + f + ": " + ex); })).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { Working = false; IsEnabled = true; if (Closed) return; if (t.IsFaulted) { Note("The copies could not be made: " + t.Exception.GetBaseException().Message); return; } LastSaved = t.Result > 0 ? Directory.GetFiles(to).OrderByDescending(File.GetLastWriteTime).First() : LastSaved; Note(t.Result + " copies saved in " + to + (bad > 0 ? ". " + bad + " did not work: " + why : "")); })));
        }
    }
}
