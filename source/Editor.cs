// The photo editor's screen: tools, side panel, saving and shortcuts.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Sys = System.Windows.Media.Brush;

namespace AioPlayer
{
    public partial class Editor : Grid
    {
        public class ToolInfo { public string Id, Name, Key, Icon, Hint; public bool Dash; public ToolInfo(string id, string name, string key, string hint, string icon, bool dash = false) { Id = id; Name = name; Key = key; Hint = hint; Icon = icon; Dash = dash; } }
        public static readonly ToolInfo[] ToolList = {
            new ToolInfo("move","Move","V","Drag a layer to move it. Drag a corner to resize it, or the top knob to turn it","M10,2 L10,18 M2,10 L18,10 M7.5,4.5 L10,2 L12.5,4.5 M7.5,15.5 L10,18 L12.5,15.5 M4.5,7.5 L2,10 L4.5,12.5 M15.5,7.5 L18,10 L15.5,12.5"),
            new ToolInfo("hand","Hand","H","Drag to move around the picture","M5,12 L5,6 M8,10 L8,3 M11,10 L11,3 M14,11 L14,5 M5,12 C2,9 1,11 3,14 C5,18 7,18 10,18 C14,18 14,15 14,11"),
            new ToolInfo("crop","Crop and straighten","C","Drag the corners, then press Enter","M5,1 L5,15 L19,15 M1,5 L15,5 L15,19"),
            new ToolInfo("perspective","Correct perspective","P","Drag the four corners onto something that should be a rectangle, then press Enter","M6,4 L14,4 L18,16 L2,16 Z M10,4 L10,16 M4.4,9 L15.6,9"),
            new ToolInfo("rect","Select a rectangle","M","Drag over the part you want to change","M2.5,4 L17.5,4 L17.5,16 L2.5,16 Z",true),
            new ToolInfo("ellipse","Select an ellipse","","Drag over the part you want to change","M2.5,10 A7.5,6 0 1 1 17.5,10 A7.5,6 0 1 1 2.5,10",true),
            new ToolInfo("lasso","Lasso","L","Draw around the part you want to change","M6,14 C1,12 2,4 10,4 C18,4 19,12 11,13 C8,13.4 5,13 5.5,15 C6,17 8,16 7.5,18"),
            new ToolInfo("poly","Straight-line lasso","","Click from corner to corner. Double-click or press Enter to close it, Esc to give up","M3,15 L6,4 L14,2 L18,9 L12,17 Z",true),
            new ToolInfo("wand","Magic wand","W","Click a colour to select everything like it","M3,17 L11,9 M13,2 L13,5 M13,10 L13,13 M7.5,7.5 L10,7.5 M16,7.5 L18.5,7.5 M17,3.5 L15,5.5 M9.5,4 L11,5.5 M16.8,11.8 L15,9.8"),
            new ToolInfo("heal","Healing brush","J","Paint over a spot or an object to remove it","M3,11 L11,3 A3.7,3.7 0 0 1 17,9 L9,17 A3.7,3.7 0 0 1 3,11 Z M7,7 L13,13 M9,10 L9.1,10 M11,10 L11.1,10"),
            new ToolInfo("clone","Clone stamp","S","Hold Alt and click where to copy from, then paint","M3,17.5 L17,17.5 M4,14.5 L16,14.5 L16,11 L12,11 C11,8 13,7 13,5 A3,3 0 1 0 7,5 C7,7 9,8 8,11 L4,11 Z"),
            new ToolInfo("paint","Brush","B","Paint with the colour on the left","M17.5,2 L9,10 L11,12 L18.5,3.5 Z M9,11 C6,10 4,12 4,14 C4,16 3,17 2,17 C5,19 10,18 11,13"),
            new ToolInfo("erase","Eraser","E","Rub out parts of the layer","M11,3 L17,9 L9,17 L5,17 L2,13.5 Z M6.5,7.8 L12.5,13.8 M9,17 L18,17"),
            new ToolInfo("bucket","Fill","G","Click to fill an area with the colour on the left","M9,2 L16,9 L9,16 L2.5,9.5 Z M2.5,9.5 L15.5,9.5 M18,12 C19.5,14.5 19.5,17 18,17 C16.5,17 16.5,14.5 18,12"),
            new ToolInfo("gradient","Gradient","","Drag from the first colour to the second","M2,4 L18,4 L18,16 L2,16 Z M5,4 L5,16 M7.5,4 L7.5,16 M9.5,4 L9.5,16 M11,4 L11,16 M12.2,4 L12.2,16"),
            new ToolInfo("blur","Blur brush","","Paint to soften","M10,2 C14,8 16,10 16,13 A6,5.5 0 0 1 4,13 C4,10 6,8 10,2 Z"),
            new ToolInfo("sharpen","Sharpen brush","","Paint to sharpen","M10,3 L17.5,17 L2.5,17 Z"),
            new ToolInfo("lighten","Lighten brush","O","Paint to make parts brighter","M6.5,10 A3.5,3.5 0 1 1 13.5,10 A3.5,3.5 0 1 1 6.5,10 M10,1.5 L10,4 M10,16 L10,18.5 M1.5,10 L4,10 M16,10 L18.5,10 M4,4 L5.7,5.7 M14.3,14.3 L16,16 M16,4 L14.3,5.7 M5.7,14.3 L4,16"),
            new ToolInfo("darken","Darken brush","","Paint to make parts darker","M15.5,12.5 A7,7 0 1 1 8,3 A6,6 0 0 0 15.5,12.5 Z"),
            new ToolInfo("colour","Colour brush","","Paint to make colours stronger, or grey","M2,7.5 A5.5,5.5 0 1 1 13,7.5 A5.5,5.5 0 1 1 2,7.5 M7,12.5 A5.5,5.5 0 1 1 18,12.5 A5.5,5.5 0 1 1 7,12.5"),
            new ToolInfo("smudge","Smudge brush","","Paint to smear colours like wet paint","M4,17 C4,12 7,11 9,8 L13,3 C14.5,1.5 17,3.5 15.8,5.2 L12,11 C10,14 9,17 4,17 Z"),
            new ToolInfo("liquify","Push and warp","","Paint to push, swell, shrink or twirl parts of the picture","M2,5 C6,2 8,8 12,5 C15,3 17,4 18,5 M2,10 C6,7 8,13 12,10 C15,8 17,9 18,10 M2,15 C6,12 8,18 12,15 C15,13 17,14 18,15"),
            new ToolInfo("restore","Paint the original back","Y","Paint to bring back the photo as it was when you opened it","M4,10 A6.5,6.5 0 1 1 6,14.6 M4,10 L1.8,7.4 M4,10 L6.8,8 M10.5,6.5 L10.5,10.5 L13.5,12"),
            new ToolInfo("distort","Stretch a layer","","Drag the four corners of the chosen layer, then press Enter","M3,5 L17,2 L15,16 L5,18 Z M1.5,3.5 L4.5,3.5 L4.5,6.5 L1.5,6.5 Z M15.5,0.8 L18.5,0.8 L18.5,3.8 L15.5,3.8 Z"),
            new ToolInfo("text","Text","T","Click where the text should go","M3,6 L3,3 L17,3 L17,6 M10,3 L10,17 M7,17 L13,17"),
            new ToolInfo("shape","Shape","U","Drag to draw a shape","M2,2 L12,2 L12,12 L2,12 Z M18,13 A5,5 0 1 1 8,13 A5,5 0 1 1 18,13"),
            new ToolInfo("pick","Pick a colour","I","Click a colour in the picture to use it","M12,5 L15,8 M10,7 L13,10 L5,18 L2,18 L2,15 Z M12,5 L14.5,2.5 A2,2 0 0 1 17.5,5.5 L15,8") };
        static readonly string[] Brushes_ = { "heal", "clone", "paint", "erase", "blur", "sharpen", "lighten", "darken", "colour", "smudge", "liquify", "restore" };

        readonly Shell sh; public Doc D; public readonly EditView View; public bool Closed; public string Tool = "move", LastSaved, Tab = "adjust"; public double Size = 60, Hard = 0.6, Strength = 1, Tolerance = 18; public Color Fore = Doc.C("#F2A93B"), Back = Colors.White; public bool Joined = true, Round, Grey; public int SelMode; public string ShapeKind = "rect"; public double ShapeLine = 6; public bool ShapeFill = true; TextInfo nextText = new TextInfo();
        public Rect Box, CropBox; public Point From, To, CloneNow; public Point? CloneFrom, Mouse; Vector? cloneShift; public List<Point> Trail; public Point[] Quad = new Point[4]; public bool Dragging; Stroke stroke; string grab; double cropRatio = 0; Point last; Layer start; bool panning, space;
        readonly StackPanel options = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 10, 0) }, page = new StackPanel { Margin = new Thickness(14, 4, 14, 16) }; readonly TextBlock status = Shell.Words("", "Muted", 12), size = Shell.Words("", "Muted", 12), zoom = Shell.Words("", "Text", 12), title = Shell.Words("", "Text", 14); readonly Dictionary<string, ToggleButton> toolBtns = new Dictionary<string, ToggleButton>(); readonly Dictionary<string, RadioButton> tabs = new Dictionary<string, RadioButton>();
        Button undo, redo; public readonly ColourButton ForeBtn = new ColourButton { ToolTip = "First colour" }, BackBtn = new ColourButton { ToolTip = "Second colour" }; readonly Grid cover = new Grid { Visibility = Visibility.Collapsed }; readonly DispatcherTimer idle; readonly HistBox hist = new HistBox(); int[][] histData; CurveBox curve; string channel = "rgb", band = "Red"; readonly List<Action> sync = new List<Action>(); bool syncing; readonly HashSet<string> open = new HashSet<string> { "Light", "Colour" };
        public Sys Accent { get { return (Sys)FindResource("Accent"); } } public Sys Stage { get { return (Sys)FindResource("Stage"); } }
        public bool IsBrush { get { return Brushes_.Contains(Tool); } }

        public Editor(Shell s, Doc d, BitmapSource original)
        {
            sh = s; D = d; D.Limit = Memory.UndoLimit(); D.Disk = new Scratch(System.IO.Path.Combine(s.Store.Dir, "undo-" + Process.GetCurrentProcess().Id + "-" + DateTime.Now.Ticks + ".tmp")); D.CanPark = () => !Saving; View = new EditView(this) { Original = original }; SetResourceReference(BackgroundProperty, "Bg"); idle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) }; idle.Tick += (o, e) => { idle.Stop(); Histogram(); Tidy(); rest.Stop(); rest.Start(); }; rest.Tick += (o, e) => { if (Dragging || Saving || View.Busy) return; rest.Stop(); Task.Run(() => Memory.Rest()); };
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition()); RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Put(Bar(TopRow(), "0,0,0,1", new Thickness(8, 5, 8, 5)), 0); Put(Bar(new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Height = 44, Content = options }, "0,0,0,1", new Thickness(0)), 1);
            var mid = new Grid(); mid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); mid.ColumnDefinitions.Add(new ColumnDefinition()); mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(312) }); var left = Bar(ToolStrip(), "0,0,1,0", new Thickness(6, 8, 6, 8)); mid.Children.Add(left); SetColumn(View, 1); mid.Children.Add(View);
            var right = new DockPanel(); var tb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 10, 12, 6) }; foreach (var x in new[] { new[] { "adjust", "Adjust" }, new[] { "looks", "Looks" }, new[] { "luts", "LUTs" }, new[] { "layers", "Layers" } }) { var id = x[0]; var r = new RadioButton { Content = x[1], GroupName = "edtab", IsChecked = id == Tab }; r.SetResourceReference(StyleProperty, "Seg"); r.Checked += (o, e) => ShowTab(id); tabs[id] = r; tb.Children.Add(r); } DockPanel.SetDock(tb, Dock.Top); right.Children.Add(tb); right.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = page });
            var rb = Bar(right, "1,0,0,0", new Thickness(0)); SetColumn(rb, 2); mid.Children.Add(rb); Put(mid, 2); Put(Bar(Foot(), "0,1,0,0", new Thickness(12, 4, 8, 4)), 3); SetRowSpan(cover, 4); cover.Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)); Children.Add(cover);
            ForeBtn.Colour = Fore; BackBtn.Colour = Back; ForeBtn.Picked += c => { Fore = c; Recolour(c); }; BackBtn.Picked += c => Back = c; WireMouse(); SetTool("move"); ShowTab("adjust"); Loaded += (o, e) => { View.Fit(); View.Focus(); }; Refresh(); title.Text = D.Path == "" ? "New picture" : Path.GetFileName(D.Path); Note("Your original photo is never changed. Saving makes a new file.");
        }
        void Put(UIElement e, int row) { SetRow(e, row); Children.Add(e); }
        static Border Bar(UIElement c, string t, Thickness pad) { var b = new Border { Child = c, Padding = pad, BorderThickness = (Thickness)new ThicknessConverter().ConvertFromString(t) }; b.SetResourceReference(Border.BackgroundProperty, "Panel"); b.SetResourceReference(Border.BorderBrushProperty, "Line"); return b; }
        Button Icon(string glyph, string tip, Action a) { var b = new Button { Content = glyph, ToolTip = tip }; b.SetResourceReference(StyleProperty, "Icon"); AutomationProperties.SetName(b, tip); b.Click += (s, e) => Try(a); return b; }
        Button Btn(string text, Action a, string tip = null) { var b = new Button { Content = text, ToolTip = tip, Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(b, text); b.Click += (s, e) => Try(a); return b; }
        // Runs something the user asked for. A problem is shown in words, never as a crash.
        public bool Try(Action a) { try { a(); if (!Closed && cover.Visibility != Visibility.Visible && !(Keyboard.FocusedElement is TextBox) && sh.MenuNow == null) View.Focus(); return true; } catch (OutOfMemoryException) { Pool.Clear(); GC.Collect(); Note("There was not enough memory for that. Close some other programs, or make the picture smaller"); } catch (Exception ex) { Note(ex is ArgumentException || ex is InvalidOperationException ? ex.Message : "That did not work: " + ex.Message); if (!(ex is ArgumentException || ex is InvalidOperationException)) sh.Store.Log("Editor: " + ex); } if (!Closed) Refresh(); return false; }
        public string NoteText { get { return status.Text; } } public void Note(string s) { status.Text = s; }

        // ---------- the bars ----------
        UIElement TopRow()
        {
            var d = new DockPanel(); var l = new StackPanel { Orientation = Orientation.Horizontal }; l.Children.Add(Icon("\uE72B", "Close the editor", () => Leave(Close))); undo = Icon("\uE7A7", "Undo", Undo); redo = Icon("\uE7A6", "Redo", Redo); l.Children.Add(undo); l.Children.Add(redo); l.Children.Add(Icon("\uE81C", "Steps so far", History)); title.FontWeight = FontWeights.SemiBold; title.VerticalAlignment = VerticalAlignment.Center; title.Margin = new Thickness(10, 0, 10, 0); DockPanel.SetDock(l, Dock.Left); d.Children.Add(l);
            var r = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(r, Dock.Right); var before = Btn("Before", () => { }, "Hold to see the original"); before.PreviewMouseLeftButtonDown += (s, e) => ShowBefore(true); before.PreviewMouseLeftButtonUp += (s, e) => ShowBefore(false); before.MouseLeave += (s, e) => ShowBefore(false); r.Children.Add(before);
            r.Children.Add(Btn("Rotate", () => Edit("Rotate", () => D.Turn(90), true), "Turn right by 90 degrees")); r.Children.Add(Btn("Mirror", () => Edit("Mirror", () => D.Flip(true), true), "Swap left and right")); Button more = null; more = Btn("More", () => sh.Pop(MoreMenu(), more, PlacementMode.Bottom)); r.Children.Add(more); var save = Btn("Save a copy", SaveCard, "Save as a new file (Ctrl+S)"); save.SetResourceReference(Control.BackgroundProperty, "Accent"); save.Content = Shell.Words("Save a copy", "OnAccent", 13); AutomationProperties.SetName(save, "Save a copy"); save.FontWeight = FontWeights.SemiBold; save.Margin = new Thickness(0); r.Children.Add(save); d.Children.Add(r); d.Children.Add(title); return d;
        }
        public void ShowBefore(bool on) { if (View.Before == on) return; View.Before = on; View.InvalidateVisual(); }
        UIElement ToolStrip()
        {
            var g = new UniformGrid { Columns = 2, VerticalAlignment = VerticalAlignment.Top }; foreach (var t in ToolList)
            {
                var x = t; var p = new System.Windows.Shapes.Path { Data = Geometry.Parse(t.Icon), Width = 20, Height = 20, StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeDashCap = PenLineCap.Flat }; if (t.Dash) p.StrokeDashArray = new DoubleCollection { 2, 1.6 };
                var b = new ToggleButton { Content = p, Width = 36, Height = 34, ToolTip = t.Name + (t.Key == "" ? "" : " (" + t.Key + ")") }; b.SetResourceReference(StyleProperty, "IconToggle"); b.Width = 36; b.Height = 34; p.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = b }); AutomationProperties.SetName(b, t.Name); b.Click += (s, e) => Try(() => SetTool(x.Id)); toolBtns[t.Id] = b; g.Children.Add(b);
            }
            var st = new StackPanel(); st.Children.Add(g); var c = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) }; ForeBtn.Margin = new Thickness(0, 0, 2, 0); c.Children.Add(ForeBtn); c.Children.Add(BackBtn); st.Children.Add(c); return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = st };
        }
        UIElement Foot()
        {
            var d = new DockPanel(); var r = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(r, Dock.Right); size.VerticalAlignment = zoom.VerticalAlignment = status.VerticalAlignment = VerticalAlignment.Center; size.Margin = new Thickness(0, 0, 16, 0); zoom.Width = 46; zoom.TextAlignment = TextAlignment.Center; r.Children.Add(size); foreach (var b in new[] { Icon("\uE71F", "Zoom out", () => View.ZoomBy(0.8)), null, Icon("\uE8A3", "Zoom in", () => View.ZoomBy(1.25)), Icon("\uE9A6", "Fit to window", () => View.Fit()) }) { if (b == null) { r.Children.Add(zoom); continue; } b.Width = b.Height = 28; b.FontSize = 13; r.Children.Add(b); } var one = Btn("1:1", () => View.Actual(), "Actual size"); one.Padding = new Thickness(8, 3, 8, 3); one.BorderThickness = new Thickness(0); one.Background = Brushes.Transparent; one.Margin = new Thickness(0); r.Children.Add(one); d.Children.Add(r); d.Children.Add(status); return d;
        }
        public void ZoomChanged() { zoom.Text = (View.Z * View.Dpi * 100).ToString("0") + "%"; }

        // ---------- changes ----------
        public void Edit(string name, Action a, bool refit = false, string key = null) { D.Change(name, a, key); if (refit) { CropReset(); View.Fit(); } Refresh(); }
        public void Undo() { DropDrag(); int w = D.S.W, h = D.S.H; var n = D.UndoName; if (!D.Undo()) { Note("There is nothing to undo"); return; } if (w != D.S.W || h != D.S.H) { CropReset(); View.Fit(); } Note("Undone: " + n); Refresh(); }
        public void Redo() { DropDrag(); int w = D.S.W, h = D.S.H; var n = D.RedoName; if (!D.Redo()) { Note("There is nothing to redo"); return; } if (w != D.S.W || h != D.S.H) { CropReset(); View.Fit(); } Note("Done again: " + n); Refresh(); }
        void History() { var m = new ContextMenu(); var l = D.Names; int n = l.Count; if (n == 0) sh.Item(m, "No changes yet", false, null).IsEnabled = false; for (int i = n - 1; i >= Math.Max(0, n - 25); i--) { int back = n - 1 - i; sh.Item(m, l[i], back == 0, () => Try(() => { for (int k = 0; k < back; k++) D.Undo(); CropReset(); View.Fit(); Refresh(); })); } if (n > 0) { m.Items.Add(new Separator()); sh.Item(m, "Back to the start", false, () => Try(() => { while (D.Undo()) { } CropReset(); View.Fit(); Refresh(); })); } sh.Pop(m, undo, PlacementMode.Bottom); }
        void Refresh()
        {
            if (Closed) return; View.Request(); View.InvalidateVisual(); undo.IsEnabled = D.UndoName != null; redo.IsEnabled = D.RedoName != null; undo.ToolTip = D.UndoName == null ? "Undo (Ctrl+Z)" : "Undo " + D.UndoName.ToLower() + " (Ctrl+Z)"; redo.ToolTip = D.RedoName == null ? "Redo (Ctrl+Y)" : "Redo " + D.RedoName.ToLower() + " (Ctrl+Y)"; size.Text = D.S.W + " \u00D7 " + D.S.H; idle.Stop(); idle.Start(); syncing = true; try { foreach (var a in sync) a(); } finally { syncing = false; } if (Tab == "layers") LayerList(); if (Tab == "looks") FilterBox();
        }
        // Moves old undo pixels to disk while nothing else is going on.
        bool parking; int cleaned;
        readonly DispatcherTimer rest = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        void Tidy()
        {
            if (Closed || Dragging || Saving) return; if (Tool != "wand" && Tool != "bucket") D.Forget(); if (parking) return; var l = D.ToPark(); if (l.Count == 0) { if (cleaned != D.Version) { cleaned = D.Version; Task.Run(() => GC.Collect(2, GCCollectionMode.Forced, false)); } return; } parking = true; int v = D.Version; var disk = D.Disk;
            Task.Run(() => l.Select(p => disk.Write(p.D)).ToArray()).ContinueWith(t => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Parked(l, t, v))));
        }
        void Parked(List<Pix> l, Task<long[]> t, int v)
        {
            if (!Closed && !t.IsFaulted && v == D.Version && View.Busy) { Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Parked(l, t, v))); return; }
            parking = false; if (Closed || t.IsFaulted || v != D.Version || Dragging) return; for (int i = 0; i < l.Count; i++) if (t.Result[i] >= 0 && !l[i].Away && !D.InUse(l[i])) l[i].Leave(t.Result[i]); Task.Run(() => GC.Collect(2, GCCollectionMode.Forced, false));
        }
        void Histogram()
        {
            if (Closed || Tab != "adjust" || Dragging) return; var st = D.S.Copy(); Task.Run(() => { int k = 0; while ((st.W >> k) * (long)(st.H >> k) > 120000) k++; var b = Render.Bytes(st, k, new Int32Rect(0, 0, Render.Size(st.W, k), Render.Size(st.H, k))); var h = new[] { new int[256], new int[256], new int[256] }; for (int i = 0; i < b.Length; i += 4) { h[0][b[i + 2]]++; h[1][b[i + 1]]++; h[2][b[i]]++; } return h; }).ContinueWith(t => { if (!t.IsFaulted) Dispatcher.BeginInvoke(new Action(() => { if (Closed) return; histData = t.Result; hist.H = histData; hist.InvalidateVisual(); if (curve != null) { curve.Hist = channel == "rgb" ? histData[1] : histData["rgb".IndexOf(channel)]; curve.InvalidateVisual(); } if (!View.Busy) Pool.Clear(); })); });
        }

        // ---------- tools ----------
        public void SetTool(string id)
        {
            DropDrag(); var was = Tool; Tool = id; foreach (var t in toolBtns) t.Value.IsChecked = t.Key == id; Trail = null; View.Turn = 0; if (id == "crop" || Four(id)) { CropReset(); View.Fit(); } else if (was == "crop" || Four(was)) View.Fit(); View.Cursor = id == "hand" ? Cursors.SizeAll : id == "move" ? Cursors.Arrow : id == "text" ? Cursors.IBeam : Cursors.Cross; Options(); Note(ToolList.First(t => t.Id == id).Hint); View.InvalidateVisual();
        }
        void CropReset() { View.Turn = 0; CropBox = D.Inside(0, cropRatio); if (cropRatio == 0) CropBox = new Rect(0, 0, D.S.W, D.S.H); double x = D.S.W * 0.1, y = D.S.H * 0.1; Quad = new[] { new Point(x, y), new Point(D.S.W - x, y), new Point(D.S.W - x, D.S.H - y), new Point(x, D.S.H - y) }; if (Tool == "distort" && D.S.Now != null && D.S.Now.P != null) { var r = D.Placed(D.S.Now); if (r.Width > 0) Quad = new[] { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft }; } }
        FrameworkElement Slide(string label, double min, double max, Func<double> get, Action<double> set, string unit = "", double width = 96, double step = 1)
        {
            var s = new Slider { Minimum = min, Maximum = max, Width = width, TickFrequency = step, Tag = "step", Value = get() }; var v = Shell.Words(get().ToString("0.#") + unit, "Text", 12); v.Width = 40; v.VerticalAlignment = VerticalAlignment.Center; v.Margin = new Thickness(6, 0, 8, 0); var n = Shell.Words(label, "Muted", 12); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(0, 0, 6, 0); AutomationProperties.SetName(s, label); s.ValueChanged += (o, e) => { v.Text = e.NewValue.ToString("0.#") + unit; set(e.NewValue); View.InvalidateVisual(); }; var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(n); p.Children.Add(s); p.Children.Add(v); return p;
        }
        ComboBox Pick(string label, string[] items, int now, Action<int> set, double width) { var c = new ComboBox { Width = width, Height = 30, ItemsSource = items, SelectedIndex = now, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = label }; AutomationProperties.SetName(c, label); c.SelectionChanged += (s, e) => { if (c.SelectedIndex >= 0) Try(() => set(c.SelectedIndex)); }; return c; }
        FrameworkElement Check(string label, bool on, Action<bool> set) { var c = new CheckBox { IsChecked = on, VerticalAlignment = VerticalAlignment.Center, LayoutTransform = new ScaleTransform(0.85, 0.85) }; AutomationProperties.SetName(c, label); c.Checked += (s, e) => Try(() => set(true)); c.Unchecked += (s, e) => Try(() => set(false)); var n = Shell.Words(label, "Muted", 12); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(6, 0, 12, 0); var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(c); p.Children.Add(n); return p; }
        static readonly string[] ratioNames = { "Any shape", "As it is", "1:1", "4:3", "3:2", "16:9", "3:4", "2:3", "9:16", "4:5" };
        double RatioOf(int i) { if (i == 0) return 0; if (i == 1) return (double)D.S.W / D.S.H; var p = ratioNames[i].Split(':'); return double.Parse(p[0]) / double.Parse(p[1]); }
        public void Straighten(double a) { View.Turn = a; CropBox = a == 0 && cropRatio == 0 ? new Rect(0, 0, D.S.W, D.S.H) : D.Inside(a, cropRatio); View.Request(); View.InvalidateVisual(); }
        public void Apply() { if (Tool == "crop") { double a = View.Turn; var r = CropBox; if (a == 0 && Math.Round(r.Width) == D.S.W && Math.Round(r.Height) == D.S.H) { SetTool("move"); return; } Edit(a == 0 ? "Crop" : "Crop and straighten", () => D.Crop(r, a), true); SetTool("move"); } else if (Tool == "perspective") { var q = Quad; Edit("Correct perspective", () => D.Perspective(q), true); SetTool("move"); } else if (Tool == "distort") { var q = Quad; Edit("Stretch layer", () => D.Distort(q)); SetTool("move"); } else if (Tool == "poly") ClosePoly(); }
        void Options()
        {
            options.Children.Clear(); Action<FrameworkElement> add = e => { e.VerticalAlignment = VerticalAlignment.Center; options.Children.Add(e); }; string t = Tool; var l = D.S.Now;
            if (t == "crop") { add(Pick("Shape", ratioNames, 0, i => { cropRatio = RatioOf(i); Straighten(View.Turn); }, 110)); add(Slide("Straighten", -45, 45, () => 0, Straighten, "\u00B0", 200, 0.5)); add(Btn("Crop", Apply, "Enter")); add(Btn("Cancel", () => SetTool("move"), "Esc")); }
            else if (t == "perspective") { add(Btn("Correct", Apply, "Enter")); add(Btn("Start again", () => { CropReset(); View.InvalidateVisual(); })); add(Btn("Cancel", () => SetTool("move"), "Esc")); }
            else if (t == "distort") { add(Btn("Stretch", Apply, "Enter")); add(Btn("Start again", () => { CropReset(); View.InvalidateVisual(); })); add(Btn("Cancel", () => SetTool("move"), "Esc")); }
            else if (t == "rect" || t == "ellipse" || t == "lasso" || t == "poly" || t == "wand")
            {
                add(Pick("Selection", new[] { "New selection", "Add to it", "Take away", "Keep overlap" }, SelMode, i => SelMode = i, 128)); if (t == "wand") { add(Slide("Closeness", 0, 100, () => Tolerance, v => Tolerance = v)); add(Check("Joined only", Joined, v => Joined = v)); }
                add(Btn("Soften edge", () => { NeedSel(); Edit("Soften edge", () => D.Feather(Math.Max(4, Math.Max(D.S.W, D.S.H) / 150.0))); })); add(Btn("Find the subject", () => { View.Cursor = Cursors.Wait; try { Edit("Find the subject", () => D.Subject(D.S.Sel == null ? 0 : SelMode)); } finally { View.Cursor = Cursors.Cross; } Note("This looks at colours and place. Correct it with the lasso: Shift adds, Alt takes away"); }, "Select what stands out. Draw a rectangle around it first for a better result")); add(Btn("Invert", () => Edit("Invert selection", D.Invert))); add(Btn("Clear", Deselect, "Ctrl+D")); add(Btn("Remove object", RemoveObject, "Fill the selected part from its surroundings")); add(Btn("Copy to layer", () => { NeedSel(); Edit("Copy to layer", () => { D.Below(); D.CopyToLayer(false, false); }); }, "Ctrl+J")); add(Btn("Erase", () => { NeedSel(); Edit("Erase", () => { D.Below(); D.Clear(); }); }, "Delete")); add(Btn("Crop to it", () => { NeedSel(); Edit("Crop", () => { var b = Doc.Bounds(D.S.Sel); D.Crop(new Rect(b.X, b.Y, b.Width, b.Height), 0); }, true); }));
            }
            else if (IsBrush)
            {
                add(Slide("Size", 1, Math.Max(200, Math.Max(D.S.W, D.S.H) / 5), () => Size, v => Size = v, "", 140)); if (t == "liquify") add(Pick("What it does", new[] { "Push", "Swell", "Shrink", "Twirl" }, Array.IndexOf(Warps, Warp), i => Warp = Warps[i], 100)); if (t != "heal" && t != "liquify") { add(Slide("Hardness", 0, 100, () => Hard * 100, v => Hard = v / 100, "%")); } if (t != "heal") add(Slide("Strength", 1, 100, () => Strength * 100, v => Strength = v / 100, "%"));
                if (t == "paint" || t == "erase") { add(Pick("Brush tip", TipNames, Array.IndexOf(Brush.Tips, Tip), i => Tip = Brush.Tips[i], 112)); add(Check("Mirror left and right", MirrorX, v => MirrorX = v)); add(Check("Mirror top and bottom", MirrorY, v => MirrorY = v)); } if (t == "paint") add(Pick("Paint mode", Blends.Names.Take(Blends.Dissolve).ToArray(), PaintBlend, i => PaintBlend = i, 112));
                if (t == "colour") add(Check("Make grey", Grey, v => Grey = v)); if (t == "paint" || t == "erase") add(Check("Work on the mask", Stroke.OnMask, v => Stroke.OnMask = v)); if (t == "clone") add(Btn("Choose the source again", () => { CloneFrom = null; cloneShift = null; Note("Click where to copy from"); }));
            }
            else if (t == "bucket") { add(Slide("Closeness", 0, 100, () => Tolerance, v => Tolerance = v)); add(Check("Joined only", Joined, v => Joined = v)); add(Slide("Strength", 1, 100, () => Strength * 100, v => Strength = v / 100, "%")); }
            else if (t == "gradient") { add(Check("Round", Round, v => Round = v)); add(Slide("Strength", 1, 100, () => Strength * 100, v => Strength = v / 100, "%")); add(Btn("Swap colours", Swap, "X")); }
            else if (t == "shape") { var k = Doc.Shapes; add(Pick("Shape", Doc.ShapeNames, Array.IndexOf(k, ShapeKind), i => { ShapeKind = k[i]; Dispatcher.BeginInvoke(new Action(Options)); }, 128)); if (ShapeKind == "star" || ShapeKind == "polygon" || ShapeKind == "burst") add(Slide("Points", 3, 24, () => ShapePoints, v => ShapePoints = (int)v)); if (ShapeKind == "star" || ShapeKind == "ring") add(Slide("Inside", 10, 95, () => ShapeDeep * 100, v => ShapeDeep = v / 100, "%")); if (ShapeKind == "rect" || ShapeKind == "bubble") add(Slide("Round corners", 0, 300, () => ShapeRound, v => ShapeRound = v)); add(Check("Filled", ShapeFill, v => ShapeFill = v)); add(Slide("Line", 0, 80, () => ShapeLine, v => ShapeLine = v)); var n = Shell.Words("The first colour fills, the second draws the line", "Muted", 12); add(n); }
            else if (t == "text")
            {
                var x = l != null && l.T != null ? l.T : nextText; Action<string, Action<TextInfo>> set = (name, f) => { var c = D.S.Now; f(nextText); if (c != null && c.T != null) Edit(name, () => { f(D.S.Now.T); D.Raster(D.S.Now); }, false, "text" + c.Id); }; var tb = new TextBox { Text = x.Text, Width = 200, AcceptsReturn = true, MaxHeight = 40, Margin = new Thickness(0, 0, 8, 0), ToolTip = "The text. Enter starts a new line", IsEnabled = l != null && l.T != null, Tag = "words" }; AutomationProperties.SetName(tb, "Text"); tb.TextChanged += (s, e) => { var c = D.S.Now; if (c != null && c.T != null) set("Edit text", q => { if (q != nextText) q.Text = tb.Text; }); }; add(tb);
                var fonts = Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(f => f).ToArray(); add(Pick("Font", fonts, Math.Max(0, Array.IndexOf(fonts, x.Font)), i => set("Font", q => q.Font = fonts[i]), 150)); add(Slide("Size", 8, Math.Max(200, D.S.H / 2), () => x.Size, v => set("Text size", q => q.Size = v), "", 110)); add(Check("Bold", x.Bold, v => set("Bold", q => q.Bold = v))); add(Check("Italic", x.Italic, v => set("Italic", q => q.Italic = v))); add(Slide("Outline", 0, Math.Max(20, D.S.H / 60), () => x.Line, v => set("Outline", q => { q.Line = v; q.LineColor = Back.ToString(); }), "", 70)); add(Slide("Bend", -100, 100, () => x.Bend, v => set("Bend text", q => q.Bend = v), "", 80)); add(Pick("Lines", new[] { "Left", "Centre", "Right" }, Math.Max(0, Array.IndexOf(new[] { "left", "center", "right" }, x.Align)), i => set("Align text", q => q.Align = new[] { "left", "center", "right" }[i]), 84)); add(Check("Shadow", x.Shadow, v => set("Shadow", q => q.Shadow = v)));
            }
            else if (t == "move") { add(Btn("Add a picture", AddPicture)); add(Btn("Centre", () => { var c = Movable(); Edit("Centre", () => { D.ToPlaced(c); c = D.S.Now; c.CX = D.S.W / 2.0; c.CY = D.S.H / 2.0; D.Raster(c); }); })); add(Btn("Fill the page", () => { var c = Movable(); Edit("Fill the page", () => { c = D.S.Now; D.ToPlaced(c); var n = D.Natural(c); c.Angle = 0; c.SX = c.SY = Math.Max(D.S.W / n.Width, D.S.H / n.Height); c.CX = D.S.W / 2.0; c.CY = D.S.H / 2.0; D.Raster(c); }); })); add(Btn("Stretch the corners", () => { Movable(); SetTool("distort"); })); add(Pick("Line up", new[] { "Line up\u2026", "Left", "Centre", "Right", "Top", "Middle", "Bottom" }, 0, i => { if (i > 0) { Movable(); Edit("Line up", () => D.Align(new[] { "", "left", "centre", "right", "top", "middle", "bottom" }[i])); Dispatcher.BeginInvoke(new Action(Options)); } }, 100)); }
            else if (t == "pick") add(Btn("Swap colours", Swap, "X"));
        }
        public void Swap() { var c = Fore; Fore = Back; Back = c; ForeBtn.Colour = Fore; BackBtn.Colour = Back; }
        void Recolour(Color c) { var l = D.S.Now; if (l == null) return; if (Tool == "text" && l.T != null) Edit("Text colour", () => { D.S.Now.T.Color = c.ToString(); D.Raster(D.S.Now); }, false, "textc" + l.Id); else if (Tool == "shape" && l.Sh != null) Edit("Shape colour", () => { D.S.Now.Sh.Fill = c.ToString(); D.Raster(D.S.Now); }, false, "shapec" + l.Id); }
        void NeedSel() { if (D.S.Sel == null) throw new InvalidOperationException("Select a part of the picture first"); }
        public void Deselect() { if (D.S.Sel != null) Edit("Clear selection", () => D.S.Sel = null); }
        public void RemoveObject() { NeedSel(); View.Cursor = Cursors.Wait; try { Edit("Remove object", () => { D.Grow(Math.Max(2, Math.Max(D.S.W, D.S.H) / 700.0)); D.RemoveObject(); D.S.Sel = null; }); Note("Removed. If something is left, select it and remove it again"); } finally { View.Cursor = Cursors.Cross; } }
        Layer Movable() { var l = D.S.Now; if (l == null || l.A != null) throw new InvalidOperationException("Choose a picture, text or shape layer first"); if (l.Locked) throw new InvalidOperationException("The photo layer is locked. Unlock it under Layers to move it"); return l; }

        // ---------- the mouse ----------
        void WireMouse()
        {
            View.MouseLeftButtonDown += (s, e) => { View.Focus(); View.CaptureMouse(); var v = e.GetPosition(View); if (space || Tool == "hand") { panning = true; last = v; return; } if (e.ClickCount == 2 && (Tool == "crop" || Four(Tool) || Tool == "poly")) { Try(Apply); return; } Try(() => Down(View.ToImage(v))); e.Handled = true; };
            View.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle) { View.CaptureMouse(); panning = true; last = e.GetPosition(View); } };
            View.MouseMove += (s, e) => { var v = e.GetPosition(View); if (panning) { View.Pan(v - last); last = v; return; } Try2(() => Move(View.ToImage(v))); };
            View.MouseUp += (s, e) => { if (panning) { panning = false; View.ReleaseMouseCapture(); return; } if (e.ChangedButton != MouseButton.Left) return; var v = e.GetPosition(View); if (View.IsMouseCaptured) View.ReleaseMouseCapture(); Try(() => Up(View.ToImage(v))); };
            View.MouseLeave += (s, e) => { Mouse = null; View.InvalidateVisual(); };
            View.MouseWheel += (s, e) => { View.Coarse = true; View.ZoomTo(View.Z * (e.Delta > 0 ? 1.2 : 1 / 1.2), e.GetPosition(View)); e.Handled = true; };
        }
        void Try2(Action a) { try { a(); } catch (Exception ex) { DropDrag(); Note(ex.Message); Refresh(); } }
        void DropDrag() { if (stroke != null) { var s = stroke; stroke = null; D.Finish(s); } else if (Dragging && grab != null && Tool != "crop" && !Four(Tool)) D.EndStep(); Dragging = false; grab = null; Trail = null; Box = new Rect(); }
        public static Point[] Knobs(Rect r) { double x = r.X + r.Width / 2, y = r.Y + r.Height / 2; return new[] { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft, new Point(x, r.Y), new Point(r.Right, y), new Point(x, r.Bottom), new Point(r.X, y) }; }
        int boxId, boxV = -1; Int32Rect boxOf;
        // The chosen layer's corners, then its turning knob.
        public Point[] Corners()
        {
            var l = D.S.Now; if (l == null || l.A != null || l.Locked || !l.Visible) return null; Matrix m = Matrix.Identity; Size n; if (l.Placed) { n = D.Natural(l); m.Scale(l.SX, l.SY); m.Rotate(l.Angle); m.Translate(l.CX, l.CY); } else { if (boxId != l.Id || boxV != D.Version) { if (Dragging) return null; boxOf = Doc.Bounds(l.P); boxId = l.Id; boxV = D.Version; } if (boxOf.Width == 0) return null; n = new Size(boxOf.Width, boxOf.Height); m.Translate(l.X + boxOf.X + n.Width / 2, l.Y + boxOf.Y + n.Height / 2); }
            double w = n.Width / 2, h = n.Height / 2; var q = new[] { new Point(-w, -h), new Point(w, -h), new Point(w, h), new Point(-w, h), new Point(0, 0) }; m.Transform(q); var up = q[0] + (q[1] - q[0]) / 2 - q[4]; if (up.Length < 1) up = new Vector(0, -1); double len = up.Length; up.Normalize(); q[4] = q[4] + up * (len + 28 / View.Z); return q;
        }
        Brush MakeBrush() { string m = Tool == "colour" && Grey ? "grey" : Tool == "liquify" ? Warp : Tool; bool tips = Tool == "paint" || Tool == "erase"; return new Brush { Mode = m, Tip = tips ? Tip : "round", MirrorX = tips && MirrorX, MirrorY = tips && MirrorY, Blend = Tool == "paint" ? PaintBlend : 0, Size = Size, Hard = Tool == "heal" ? 0.8 : Hard, Opacity = Strength, Color = Fore }; }
        bool Near(Point a, Point b) { return (View.ToView(a) - View.ToView(b)).Length < 13; }
        public void Down(Point p)
        {
            From = To = p; Mouse = p; Box = new Rect(p, p);
            switch (Tool)
            {
                case "crop": { var k = Knobs(CropBox); int i = Array.FindIndex(k, x => Near(x, p)); grab = i >= 0 ? "k" + i : CropBox.Contains(p) ? "all" : null; Dragging = grab != null; break; }
                case "poly": if (Trail == null) Trail = new List<Point>(); Trail.Add(p); break;
                case "perspective": case "distort": { int i = Array.FindIndex(Quad, x => Near(x, p)); if (i < 0) i = Enumerable.Range(0, 4).OrderBy(x => (Quad[x] - p).Length).First(); if ((View.ToView(Quad[i]) - View.ToView(p)).Length < 40) { grab = "q" + i; Dragging = true; } break; }
                case "rect": case "ellipse": case "gradient": case "shape": Dragging = true; break;
                case "lasso": Dragging = true; Trail = new List<Point> { p }; break;
                case "wand": Edit("Magic wand", () => { D.Combine(D.Similar((int)Math.Floor(p.X), (int)Math.Floor(p.Y), Tolerance, Joined), Mod()); OffAdjust(); }); if (D.S.Sel == null) Note("Nothing is selected"); break;
                case "bucket": Edit("Fill", () => { D.Below(); D.Bucket((int)Math.Floor(p.X), (int)Math.Floor(p.Y), Tolerance, Joined, new Brush { Color = Fore, Opacity = Strength }); }); break;
                case "pick": { if (p.X < 0 || p.Y < 0 || p.X >= D.S.W || p.Y >= D.S.H) break; var b = Render.Bytes(D.S, 0, new Int32Rect((int)p.X, (int)p.Y, 1, 1)); if (b[3] == 0) break; Fore = Color.FromRgb((byte)Math.Min(255, b[2] * 255 / b[3]), (byte)Math.Min(255, b[1] * 255 / b[3]), (byte)Math.Min(255, b[0] * 255 / b[3])); ForeBtn.Colour = Fore; Note("Colour " + "#" + Fore.ToString().Substring(3)); break; }
                case "move": case "text": MoveDown(p); break;
                default:
                    if (!IsBrush) break;
                    if (Tool == "clone") { if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0 || CloneFrom == null) { CloneFrom = CloneNow = p; cloneShift = null; Note("Copying from here. Now paint where the copy should go"); View.InvalidateVisual(); break; } if (cloneShift == null) cloneShift = p - CloneFrom.Value; }
                    var br = MakeBrush(); if (Tool == "clone") br.From = p - cloneShift.Value; var n = D.S.Now; bool mask = Stroke.OnMask && (Tool == "paint" || Tool == "erase"); bool made = n != null && (n.T != null || n.Sh != null); if (!mask && Tool == "paint" && (made || n != null && n.A != null)) { if (n.A != null) D.Below(); if (D.S.Now.T != null || D.S.Now.Sh != null) Edit("New layer", () => D.NewLayer()); } else if (!mask && (Tool != "erase" && Tool != "clone" || Tool == "clone" && made)) D.Aim(new Int32Rect((int)(p.X - br.Size / 2), (int)(p.Y - br.Size / 2), (int)br.Size + 1, (int)br.Size + 1)); else if (!mask && n != null && n.A != null) D.Below(); if (mask && n != null && n.Mask == null && n.A == null) Edit("Add mask", () => D.AddMask()); if (D.S.Now != null && !D.S.Now.Visible) throw new InvalidOperationException("This layer is hidden. Show it under Layers first");
                    var on = Stroke.OnMask; Stroke.OnMask = mask; try { stroke = D.Begin(br, ToolList.First(x => x.Id == Tool).Name); } finally { Stroke.OnMask = on; } Dragging = true; stroke.To(p); View.Coarse = true; View.Request(); break;
            }
            View.InvalidateVisual();
        }
        int Mod() { var k = Keyboard.Modifiers; return (k & ModifierKeys.Shift) != 0 ? 1 : (k & ModifierKeys.Alt) != 0 ? 2 : SelMode; }
        // A new selection starts a new adjustment, so the sliders do not change the earlier one.
        void OffAdjust() { if (D.S.Now != null && D.S.Now.A != null) D.Below(); }
        void MoveDown(Point p)
        {
            var c = Corners(); if (c != null) for (int i = 0; i < 5; i++) if (Near(c[i], p)) { Movable(); D.StartStep(i == 4 ? "Turn layer" : "Resize layer"); D.ToPlaced(D.S.Now); start = D.S.Now.Copy(); grab = i == 4 ? "turn" : "s" + i; Dragging = true; return; }
            for (int i = D.S.Layers.Count - 1; i >= 0; i--)
            {
                var l = D.S.Layers[i]; if (!l.Visible || l.P == null || l.Locked || Tool == "text" && l.T == null) continue; int x = (int)Math.Floor(p.X) - l.X, y = (int)Math.Floor(p.Y) - l.Y; bool hit = x >= 0 && y >= 0 && x < l.P.W && y < l.P.H && (l.T != null || l.P.D[((long)y * l.P.W + x) * 4 + 3] > 20); if (!hit) continue;
                bool other = D.S.Active != i; D.S.Active = i; D.StartStep("Move layer"); start = D.S.Now.Copy(); grab = "move"; Dragging = true; if (other || Tool == "text") { Options(); if (Tab == "layers") LayerList(); } return;
            }
            if (Tool == "text") { var t = nextText.Copy(); t.Text = "Text"; t.Size = Math.Max(12, nextText.Size == 100 ? D.S.H / 12.0 : nextText.Size); t.Color = Fore.ToString(); t.LineColor = Back.ToString(); Edit("Add text", () => { D.Top(); var l = D.AddText(t, 0, 0); l.CX = p.X; l.CY = p.Y; D.Raster(l); }); Options(); var tb = Words(); if (tb != null) { tb.Focus(); tb.SelectAll(); } }
            else if (D.S.Now != null && D.S.Now.Locked) Note("The photo layer is locked. Unlock it under Layers to move it, or add text, a shape or a picture");
        }
        public TextBox Words() { return options.Children.OfType<TextBox>().FirstOrDefault(); }
        public void Move(Point p)
        {
            Mouse = p; if (Tool == "clone" && CloneFrom.HasValue) CloneNow = cloneShift.HasValue ? p - cloneShift.Value : CloneFrom.Value; if (!Dragging) { if (IsBrush || Tool == "poly" && Trail != null) View.InvalidateVisual(); return; } var d = p - From; bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (stroke != null) { stroke.To(p); View.Coarse = true; View.Request(); View.InvalidateVisual(); return; }
            if (Tool == "lasso") { if ((View.ToView(p) - View.ToView(Trail[Trail.Count - 1])).Length > 2) Trail.Add(p); }
            else if (Tool == "crop") CropMove(p);
            else if (Four(Tool)) { int i = grab[1] - '0'; Quad[i] = Tool == "distort" ? p : new Point(Math.Max(0, Math.Min(D.S.W, p.X)), Math.Max(0, Math.Min(D.S.H, p.Y))); }
            else if (grab != null)
            {
                var l = D.S.Now; if (grab == "move") { if (l.Placed) { l.CX = start.CX + Math.Round(d.X); l.CY = start.CY + Math.Round(d.Y); } l.X = start.X + (int)Math.Round(d.X); l.Y = start.Y + (int)Math.Round(d.Y); }
                else if (grab == "turn") { double a = Math.Atan2(p.X - start.CX, start.CY - p.Y) * 180 / Math.PI; if (shift) a = Math.Round(a / 15) * 15; else if (Math.Abs(a / 90 - Math.Round(a / 90)) < 0.02) a = Math.Round(a / 90) * 90; l.Angle = a; D.Raster(l); }
                else { var c = new Point(start.CX, start.CY); double k = Math.Max(0.01, (p - c).Length / Math.Max(1, (From - c).Length)); var n = D.Natural(start); if (n.Width * start.SX * k < 4 || n.Width * start.SX * k > D.S.W * 6) return; l.SX = start.SX * k; l.SY = start.SY * k; D.Raster(l); }
                View.Coarse = true; View.Request();
            }
            else { To = p; if (shift && Tool != "gradient") { double s = Math.Max(Math.Abs(d.X), Math.Abs(d.Y)); To = From + new Vector(Math.Sign(d.X) * s, Math.Sign(d.Y) * s); } Box = new Rect(From, To); }
            View.InvalidateVisual();
        }
        bool InsideTurned(Rect r) { double a = View.Turn; if (a == 0) return r.X >= -0.5 && r.Y >= -0.5 && r.Right <= D.S.W + 0.5 && r.Bottom <= D.S.H + 0.5; var m = Matrix.Identity; m.RotateAt(-a, D.S.W / 2.0, D.S.H / 2.0); foreach (var q in new[] { r.TopLeft, r.TopRight, r.BottomLeft, r.BottomRight }) { var p = m.Transform(q); if (p.X < -1 || p.Y < -1 || p.X > D.S.W + 1 || p.Y > D.S.H + 1) return false; } return true; }
        void CropMove(Point p)
        {
            if (View.Turn == 0) p = new Point(Math.Max(0, Math.Min(D.S.W, p.X)), Math.Max(0, Math.Min(D.S.H, p.Y))); var r = CropBox; if (grab == "all") { var v = p - From; if (View.Turn == 0) { v.X = Math.Max(-r.X, Math.Min(D.S.W - r.Right, v.X)); v.Y = Math.Max(-r.Y, Math.Min(D.S.H - r.Bottom, v.Y)); } r.Offset(v); if (InsideTurned(r)) { CropBox = r; From = p; } return; }
            int i = grab[1] - '0'; double x0 = r.X, y0 = r.Y, x1 = r.Right, y1 = r.Bottom; if (i == 0 || i == 3 || i == 7) x0 = Math.Min(p.X, x1 - 8); if (i == 1 || i == 2 || i == 5) x1 = Math.Max(p.X, x0 + 8); if (i == 0 || i == 1 || i == 4) y0 = Math.Min(p.Y, y1 - 8); if (i == 2 || i == 3 || i == 6) y1 = Math.Max(p.Y, y0 + 8);
            if (cropRatio > 0) { if (i == 4 || i == 6) { double w = (y1 - y0) * cropRatio, c = (x0 + x1) / 2; x0 = c - w / 2; x1 = c + w / 2; } else { double h = (x1 - x0) / cropRatio; if (i == 0 || i == 1) y0 = y1 - h; else if (i == 2 || i == 3) y1 = y0 + h; else { double c = (y0 + y1) / 2; y0 = c - h / 2; y1 = c + h / 2; } } } var n = new Rect(x0, y0, x1 - x0, y1 - y0); if (InsideTurned(n)) CropBox = n;
        }
        public void Up(Point p)
        {
            if (!Dragging) return; Move(p); var b = Box; var trail = Trail; var a = From; var z = To; if (stroke != null) { var s = stroke; stroke = null; Dragging = false; View.Coarse = false; if (Tool == "heal") View.Cursor = Cursors.Wait; try { D.Finish(s); } finally { if (Tool == "heal") View.Cursor = Cursors.Cross; } Refresh(); return; }
            if (grab != null && Tool != "crop" && !Four(Tool)) { Dragging = false; grab = null; View.Coarse = false; var l = D.S.Now; if ((p - From).Length * View.Z < 2) D.DropStep(); else D.EndStep(); Refresh(); if (Tool == "text") Options(); return; }
            Dragging = false; grab = null; Trail = null; Box = new Rect(); bool tiny = b.Width * View.Z < 3 && b.Height * View.Z < 3;
            if (Tool == "rect" || Tool == "ellipse") { if (tiny) { if (SelMode == 0) Deselect(); } else Edit("Select", () => { D.Combine(D.Polygon(Tool == "rect" ? Doc.RectPoints(b) : Doc.OvalPoints(b)), Mod()); OffAdjust(); }); }
            else if (Tool == "lasso") { if (trail.Count > 3) Edit("Lasso", () => { D.Combine(D.Polygon(trail), Mod()); OffAdjust(); }); else if (SelMode == 0) Deselect(); }
            else if (Tool == "gradient" && (z - a).Length > 1) Edit("Gradient", () => { D.Below(); D.Gradient(a, z, Fore, Back, Round, Strength); });
            else if (Tool == "shape" && !tiny) { bool open = ShapeKind == "line" || ShapeKind == "arrow", back = ShapeKind == "arrow" && z.X < a.X; var sh2 = new ShapeInfo { Kind = ShapeKind, W = Math.Max(1, b.Width), H = Math.Max(open ? 0 : 1, b.Height), Fill = ShapeFill && !open ? Fore.ToString() : "none", Color = (open ? Fore : Back).ToString(), Points = ShapePoints, Deep = ShapeDeep, Round = ShapeKind == "rect" || ShapeKind == "bubble" ? ShapeRound : 0, Line = open ? Math.Max(1, ShapeLine) : ShapeLine, FlipY = z.X < a.X != z.Y < a.Y }; Edit("Shape", () => { D.Top(); var l = D.AddShape(sh2, b.X, b.Y); if (ShapeKind == "arrow" && back) { l.Angle = 180; D.Raster(l); } }); }
            View.InvalidateVisual();
        }

        // ---------- keyboard ----------
        public void Key(KeyEventArgs e)
        {
            var f = Keyboard.FocusedElement; var k = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key; bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0, shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            if (cover.Visibility == Visibility.Visible) { if (k == System.Windows.Input.Key.Escape) { Hide(); e.Handled = true; } return; } if (f is TextBox) { if (k == System.Windows.Input.Key.Escape || ctrl && k == System.Windows.Input.Key.S) { View.Focus(); if (ctrl) SaveCard(); e.Handled = true; } return; } if (f is ComboBoxItem || f is ComboBox && !ctrl) return;
            if (k == System.Windows.Input.Key.Space && f is EditView) { if (!space) { space = true; View.Cursor = Cursors.SizeAll; KeyEventHandler up = null; up = (s, a) => { if (a.Key != System.Windows.Input.Key.Space) return; space = false; sh.Win.PreviewKeyUp -= up; if (!Closed) View.Cursor = Tool == "hand" ? Cursors.SizeAll : Tool == "move" ? Cursors.Arrow : Cursors.Cross; }; sh.Win.PreviewKeyUp += up; } e.Handled = true; return; }
            if ((f is ButtonBase || f is Slider) && (k == System.Windows.Input.Key.Space || k == System.Windows.Input.Key.Enter || k == System.Windows.Input.Key.Left || k == System.Windows.Input.Key.Right || k == System.Windows.Input.Key.Up || k == System.Windows.Input.Key.Down)) return; if (Press(k, ctrl, shift)) e.Handled = true;
        }
        public bool Press(Key k, bool ctrl, bool shift)
        {
            Action a = null; string n = k.ToString();
            if (ctrl) switch (k)
                {
                    case System.Windows.Input.Key.Z: a = shift ? (Action)Redo : Undo; break; case System.Windows.Input.Key.Y: a = Redo; break; case System.Windows.Input.Key.S: a = SaveCard; break; case System.Windows.Input.Key.A: a = () => Edit("Select all", D.SelectAll); break; case System.Windows.Input.Key.D: a = Deselect; break; case System.Windows.Input.Key.I: if (shift) a = () => Edit("Invert selection", D.Invert); break; case System.Windows.Input.Key.J: a = () => Edit("Copy to layer", () => { if (D.S.Sel != null) { D.Below(); D.CopyToLayer(false, false); } else D.Duplicate(); }); break; case System.Windows.Input.Key.E: a = () => Edit("Merge down", D.MergeDown); break;
                    case System.Windows.Input.Key.C: a = Copy; break; case System.Windows.Input.Key.V: a = Paste; break; case System.Windows.Input.Key.D0: case System.Windows.Input.Key.NumPad0: a = View.Fit; break; case System.Windows.Input.Key.D1: case System.Windows.Input.Key.NumPad1: a = View.Actual; break; case System.Windows.Input.Key.OemPlus: case System.Windows.Input.Key.Add: a = () => View.ZoomBy(1.25); break; case System.Windows.Input.Key.OemMinus: case System.Windows.Input.Key.Subtract: a = () => View.ZoomBy(0.8); break; case System.Windows.Input.Key.OemOpenBrackets: a = () => Edit("Move layer down", () => D.MoveLayer(-1)); break; case System.Windows.Input.Key.Oem6: a = () => Edit("Move layer up", () => D.MoveLayer(1)); break;
                }
            else switch (k)
                {
                    case System.Windows.Input.Key.Escape: a = () => { if (Dragging && stroke == null) { if (grab != null && Tool != "crop" && !Four(Tool)) D.DropStep(); Dragging = false; grab = null; Trail = null; Refresh(); } else if (Tool == "poly" && Trail != null) { Trail = null; View.InvalidateVisual(); } else if (Tool == "crop" || Four(Tool)) SetTool("move"); else if (D.S.Sel != null) Deselect(); else Leave(Close); }; break;
                    case System.Windows.Input.Key.Enter: if (Tool == "crop" || Four(Tool) || Tool == "poly" && Trail != null) a = Apply; break; case System.Windows.Input.Key.X: a = Swap; break; case System.Windows.Input.Key.OemOpenBrackets: a = () => { Size = Math.Max(1, Math.Round(Size / 1.2)); Options(); View.InvalidateVisual(); }; break; case System.Windows.Input.Key.Oem6: a = () => { Size = Math.Min(Math.Max(D.S.W, D.S.H) / 2.0, Math.Round(Size * 1.2) + 1); Options(); View.InvalidateVisual(); }; break;
                    case System.Windows.Input.Key.Delete: a = () => { if (D.S.Sel != null) Edit("Erase", () => { D.Below(); D.Clear(); }); else Edit("Delete layer", D.Remove); }; break;
                    case System.Windows.Input.Key.Left: case System.Windows.Input.Key.Right: case System.Windows.Input.Key.Up: case System.Windows.Input.Key.Down: if (Tool == "move" && D.S.Now != null && D.S.Now.A == null && !D.S.Now.Locked) { int s = shift ? 10 : 1, x = k == System.Windows.Input.Key.Left ? -s : k == System.Windows.Input.Key.Right ? s : 0, y = k == System.Windows.Input.Key.Up ? -s : k == System.Windows.Input.Key.Down ? s : 0; a = () => Edit("Move layer", () => { var l = D.S.Now; l.X += x; l.Y += y; l.CX += x; l.CY += y; }, false, "nudge"); } break;
                    default: var t = ToolList.FirstOrDefault(z => z.Key == n); if (t != null) a = () => SetTool(t.Id); break;
                }
            if (a == null) return false; Try(a); return true;
        }

        // ---------- side panel ----------
        public void ShowTab(string id) { Tab = id; if (tabs[id].IsChecked != true) tabs[id].IsChecked = true; page.Children.Clear(); sync.Clear(); curve = null; layerBox = null; filterBox = null; styleBox = null; if (id == "adjust") AdjustTab(); else if (id == "looks") LooksTab(); else if (id == "luts") LutsTab(); else LayersTab(); Refresh(); }
        static T Gap<T>(T e, double top, double bottom = 0) where T : FrameworkElement { e.Margin = new Thickness(e.Margin.Left, top, e.Margin.Right, bottom); return e; }
        // The adjustment that the sliders show. New ones are made when a slider first moves.
        Layer Light()
        {
            var s = D.S; var n = s.Now; if (n != null && n.A != null && n.A.Type == "light") return n; if (s.Sel != null) return null; for (int i = Math.Max(0, s.Active); i < s.Layers.Count; i++) if (s.Layers[i].A != null && s.Layers[i].A.Type == "light" && s.Layers[i].Mask == null) return s.Layers[i]; return null;
        }
        Adjust LightNow() { var l = Light(); if (l == null) { if (D.S.Sel == null && (D.S.Now == null || D.S.Now.A == null)) D.Top(); l = D.NewAdjust("light"); } else D.S.Active = D.S.Layers.IndexOf(l); return l.A; }
        public void SetLight(string k, double v) { var p = Adjust.Find("light", k); View.Coarse = true; Edit(p.Label, () => LightNow()[k] = v, false, "light" + k); }
        double Val(string k) { var l = Light(); return l == null ? Adjust.Find("light", k).Def : l.A[k]; }
        FrameworkElement Row(Adjust.Param p, Func<double> get, Action<double> set)
        {
            if (p.Of != null) { var cb = new ComboBox { ItemsSource = p.Of, SelectedIndex = (int)get(), Height = 30, ToolTip = p.Label }; AutomationProperties.SetName(cb, p.Label); cb.SelectionChanged += (s, e) => { if (!syncing && cb.SelectedIndex >= 0) Try(() => set(cb.SelectedIndex)); }; sync.Add(() => cb.SelectedIndex = (int)get()); var sp = new StackPanel { Margin = new Thickness(0, 4, 0, 4) }; sp.Children.Add(Gap(Shell.Words(p.Label, "Text", 12.5), 0, 4)); sp.Children.Add(cb); return sp; }
            if (p.Max == 1 && p.Min == 0 && p.Step == 1) { var c = new CheckBox { VerticalAlignment = VerticalAlignment.Center, IsChecked = get() >= 0.5 }; AutomationProperties.SetName(c, p.Label); c.Checked += (s, e) => { if (!syncing) Try(() => set(1)); }; c.Unchecked += (s, e) => { if (!syncing) Try(() => set(0)); }; sync.Add(() => c.IsChecked = get() >= 0.5); var d = new DockPanel { Margin = new Thickness(0, 5, 0, 5), LastChildFill = false }; DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); d.Children.Add(Shell.Words(p.Label, "Text", 13)); return d; }
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) }; g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition()); var n = Shell.Words(p.Label, "Text", 12.5); var v = Shell.Words("", "Muted", 12); v.HorizontalAlignment = HorizontalAlignment.Right; var sl = new Slider { Minimum = p.Min, Maximum = p.Max, TickFrequency = p.Step, Tag = "step", SmallChange = p.Step, LargeChange = p.Step * 10, ToolTip = "Double-click the name to reset" }; AutomationProperties.SetName(sl, p.Label); SetRow(sl, 1); g.Children.Add(n); g.Children.Add(v); g.Children.Add(sl);
            Action show = () => v.Text = (p.Min < 0 && sl.Value > 0 ? "+" : "") + sl.Value.ToString(p.Step < 1 ? "0.##" : "0"); sl.Value = get(); show(); sl.ValueChanged += (s, e) => { show(); if (!syncing) Try(() => set(Math.Round(sl.Value, 3))); }; n.Background = Brushes.Transparent; n.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) sl.Value = p.Def; }; sync.Add(() => { if (Math.Abs(sl.Value - get()) > 1e-6) sl.Value = get(); show(); }); return g;
        }
        FrameworkElement LightRow(string k) { return Row(Adjust.Find("light", k), () => Val(k), v => SetLight(k, v)); }
        void Section(string name, Func<IEnumerable<FrameworkElement>> make)
        {
            var body = new StackPanel(); var arrow = Shell.Words("", "Muted", 10); arrow.SetResourceReference(TextBlock.FontFamilyProperty, "Icons"); arrow.VerticalAlignment = VerticalAlignment.Center; var hd = new DockPanel(); DockPanel.SetDock(arrow, Dock.Right); hd.Children.Add(arrow); var t = Shell.Words(name, "Text", 14); t.FontWeight = FontWeights.SemiBold; hd.Children.Add(t); var b = new Button { Content = hd, Margin = new Thickness(-8, 8, -8, 2), Tag = name }; b.SetResourceReference(StyleProperty, "Nav"); AutomationProperties.SetName(b, name); bool made = false;
            Action<bool> set = on => { if (on && !made) { made = true; foreach (var e in make()) body.Children.Add(e); } body.Visibility = on ? Visibility.Visible : Visibility.Collapsed; arrow.Text = on ? "\uE70E" : "\uE70D"; if (on) open.Add(name); else open.Remove(name); }; b.Click += (s, e) => { set(body.Visibility != Visibility.Visible); idle.Stop(); idle.Start(); }; set(open.Contains(name)); page.Children.Add(b); page.Children.Add(body);
        }
        void AdjustTab()
        {
            page.Children.Add(hist); var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) }; r.Children.Add(Btn("Auto", Auto, "Correct light and colour automatically")); r.Children.Add(Btn("Reset", () => { if (Light() != null) Edit("Reset adjustments", () => { var a = LightNow(); a.V.Clear(); a.Curves.Clear(); }); })); page.Children.Add(r); var hint = Shell.Words("", "Muted", 12); hint.TextWrapping = TextWrapping.Wrap; page.Children.Add(Gap(hint, 8)); sync.Add(() => { var l = Light(); hint.Text = D.S.Sel != null && l == null ? "Changes only the selected part" : l != null && l.Mask != null ? "Changes \u201C" + l.Name + "\u201D, which covers part of the picture" : "Changes the whole picture"; });
            Section("Light", () => new[] { "exposure", "contrast", "highlights", "shadows", "whites", "blacks" }.Select(LightRow)); Section("Colour", () => new[] { "temp", "tint", "vibrance", "saturation", "bw" }.Select(LightRow));
            Section("Curves", () =>
            {
                curve = new CurveBox { Get = () => { var l = Light(); List<Point> p; return l != null && l.A.Curves.TryGetValue(channel, out p) ? p : null; }, Set = p => Try(() => Edit("Curve", () => LightNow().Curves[channel] = p, false, "curve" + channel)) }; var c = curve; var ch = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 6) }; var ink = new Dictionary<string, Color> { { "rgb", Colors.White }, { "r", Doc.C("#F06060") }, { "g", Doc.C("#60C878") }, { "b", Doc.C("#6090F5") } }; if (!sh.Dark) ink["rgb"] = Colors.Black; c.Ink = ink[channel];
                foreach (var x in new[] { new[] { "rgb", "All" }, new[] { "r", "Red" }, new[] { "g", "Green" }, new[] { "b", "Blue" } }) { var id = x[0]; var q = new RadioButton { Content = x[1], GroupName = "edcurve", IsChecked = id == channel }; q.SetResourceReference(StyleProperty, "Seg"); q.Checked += (s, e) => { channel = id; c.Ink = ink[id]; if (histData != null) c.Hist = id == "rgb" ? histData[1] : histData["rgb".IndexOf(id)]; c.InvalidateVisual(); }; ch.Children.Add(q); } sync.Add(c.InvalidateVisual); var n = Shell.Words("Click to add a point and drag it. Right-click removes it.", "Muted", 12); n.TextWrapping = TextWrapping.Wrap; return new FrameworkElement[] { ch, c, Gap(n, 6) };
            });
            Section("Colour mixer", () =>
            {
                var w = new UniformGrid { Columns = 8, Margin = new Thickness(-2, 4, -2, 6) }; var rows = new StackPanel(); Action mark = () => { }; for (int i = 0; i < 8; i++) { var id = Adjust.Bands[i]; float rr, gg, bb; Render.Rgb(Adjust.Hues[i], 0.75f, 0.55f, out rr, out gg, out bb); var b = new Button { Height = 26, Margin = new Thickness(2), Padding = new Thickness(0), ToolTip = id, Background = new SolidColorBrush(Color.FromRgb((byte)(rr * 255), (byte)(gg * 255), (byte)(bb * 255))) }; AutomationProperties.SetName(b, id); b.Click += (s, e) => { band = id; name.Text = id; int c0 = sync.IndexOf(mark); sync.RemoveRange(c0 + 1, 3); var tail = sync.Skip(c0 + 1).ToList(); sync.RemoveRange(c0 + 1, tail.Count); rows.Children.Clear(); syncing = true; foreach (var k in new[] { "hue", "sat", "lum" }) rows.Children.Add(LightRow(k + band)); syncing = false; sync.AddRange(tail); }; w.Children.Add(b); }
                sync.Add(mark); foreach (var k in new[] { "hue", "sat", "lum" }) rows.Children.Add(LightRow(k + band)); name.Text = band; return new FrameworkElement[] { w, name, rows };
            });
            Section("Split tone", () => new[] { "shadowHue", "shadowSat", "highHue", "highSat" }.Select(LightRow)); Section("Detail", () => new[] { "clarity", "dehaze", "sharpen", "radius", "denoise" }.Select(LightRow)); Section("Effects", () => new[] { "vignette", "grain" }.Select(LightRow));
        }
        readonly TextBlock name = Shell.Words("", "Muted", 12);
        public void Auto() { Edit("Automatic correction", () => D.Auto(LightNow())); }

        StackPanel filterBox; int filterShown = -1;
        void LooksTab()
        {
            filterBox = new StackPanel(); filterShown = -1; page.Children.Add(filterBox); var t = Shell.Words("Looks", "Text", 14); t.FontWeight = FontWeights.SemiBold; page.Children.Add(Gap(t, 4, 6)); var g = new UniformGrid { Columns = 3, Margin = new Thickness(-4, 0, -4, 0) }; page.Children.Add(g); var pics = new Dictionary<string, Image>();
            foreach (var x in new[] { "None" }.Concat(Adjust.Looks.Keys)) { var id = x; var im = new Image { Height = 62, Stretch = Stretch.UniformToFill }; pics[id] = im; var s = new StackPanel(); s.Children.Add(new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = im, Height = 62 }); var c = Shell.Words(id, "Text", 11); c.TextAlignment = TextAlignment.Center; s.Children.Add(Gap(c, 4)); var b = new Button { Content = s, Padding = new Thickness(4), Margin = new Thickness(3), ToolTip = id, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(b, id); b.Click += (o, e) => Try(() => Look(id)); g.Children.Add(b); }
            var st = D.S.Copy(); Task.Run(() => { int k = 0; while (Math.Max(st.W >> k, st.H >> k) > 220) k++; var plain = Render.Bytes(st, k, new Int32Rect(0, 0, Render.Size(st.W, k), Render.Size(st.H, k)), false, l => l.A == null); int w = Render.Size(st.W, k), h = Render.Size(st.H, k); foreach (var id in pics.Keys.ToList()) { if (Closed) return; var m = new State { W = w, H = h }; m.Layers.Add(new Layer { P = new Pix(w, h, 4, plain) }); if (id != "None") { var a = new Adjust(); a.Look(id); m.Layers.Add(new Layer { Kind = "adjust", A = a }); } var px = Render.Bytes(m, 0, new Int32Rect(0, 0, w, h)); var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); b.Freeze(); var n = id; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => pics[n].Source = b)); } });
            t = Shell.Words("Add a filter", "Text", 14); t.FontWeight = FontWeights.SemiBold; page.Children.Add(Gap(t, 16, 6)); FilterGrid(); var note = Shell.Words("A filter covers the selected part, or the whole picture. It stays a layer, so you can change or remove it later.", "Muted", 12); note.TextWrapping = TextWrapping.Wrap; page.Children.Add(Gap(note, 10));
        }
        string lutGroup = Lut.Groups[0];
        void LutsTab()
        {
            lutMarks.Clear(); var groups = new[] { "All" }.Concat(Lut.Groups).Concat(Lut.Mine.Count > 0 ? new[] { Lut.MineName } : new string[0]).ToList(); if (!groups.Contains(lutGroup)) lutGroup = "All"; var cb = new ComboBox { ItemsSource = groups, SelectedItem = lutGroup, Width = double.NaN }; AutomationProperties.SetName(cb, "LUT group"); cb.SelectionChanged += (o, e) => { lutGroup = (string)cb.SelectedItem; Dispatcher.BeginInvoke(new Action(() => { if (Tab == "luts" && !Closed) ShowTab("luts"); })); }; page.Children.Add(Gap(cb, 4, 6));
            var amount = Row(Adjust.Defs["lut"][0], () => { var l = D.LutLayer; return l == null ? 100 : l.A["amount"]; }, v => { var l = D.LutLayer; if (l == null) return; View.Coarse = true; int id = l.Id; Edit("LUT strength", () => D.Find(id).A["amount"] = v, false, "lut" + id); }); page.Children.Add(amount); Action live = () => { var l = D.LutLayer; amount.IsEnabled = l != null; amount.Opacity = l != null ? 1 : 0.5; var now = l == null || l.A.L == null ? "None" : l.A.L.Name; foreach (var m in lutMarks) m.Value.SetResourceReference(Control.BorderBrushProperty, m.Key == now ? "Accent" : "Line"); }; sync.Add(live);
            var list = Lut.All.Where(x => lutGroup == "All" || x.Group == lutGroup).ToList(); var g = new UniformGrid { Columns = 3, Margin = new Thickness(-4, 0, -4, 0) }; page.Children.Add(Gap(g, 8)); var pics = new Dictionary<string, Image>();
            foreach (var x in new Lut[] { null }.Concat(list)) { var u = x; var id = u == null ? "None" : u.Name; var im = new Image { Height = 62, Stretch = Stretch.UniformToFill }; pics[id] = im; var s = new StackPanel(); s.Children.Add(new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = im, Height = 62 }); var c = Shell.Words(id, "Text", 11); c.TextAlignment = TextAlignment.Center; c.TextTrimming = TextTrimming.CharacterEllipsis; s.Children.Add(Gap(c, 4)); var b = new Button { Content = s, Padding = new Thickness(4), Margin = new Thickness(3), ToolTip = id, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(b, id); b.Click += (o, e) => Try(() => SetLut(u)); lutMarks[id] = b; g.Children.Add(b); }
            var bs = new WrapPanel(); bs.Children.Add(Btn("Import LUTs\u2026", () => { var l = sh.ImportLuts(Window.GetWindow(this)); if (l != null) { lutGroup = Lut.MineName; SetLut(l); ShowTab("luts"); } }, "Add .cube files from other programs")); bs.Children.Add(Btn("Export\u2026", ExportLut, "Save this LUT as a .cube file for other programs")); if (lutGroup == Lut.MineName) bs.Children.Add(Btn("Remove from My LUTs", () => { var l = D.LutLayer; var m = l == null || l.A.L == null ? null : Lut.Mine.FirstOrDefault(q => q.Name == l.A.L.Name); if (m == null) { Note("Choose one of your LUTs first"); return; } Lut.Delete(m); Note("Removed \u201C" + m.Name + "\u201D from the list"); ShowTab("luts"); })); page.Children.Add(Gap(bs, 10)); live();
            var st = D.S.Copy(); if (st.Sel == null) { var cur = D.LutLayer; if (cur != null) st.Layers.RemoveAt(st.Layers.FindIndex(l => l.Id == cur.Id)); } int turn = ++lutTurn;
            Task.Run(() => { int k = 0; while (Math.Max(st.W >> k, st.H >> k) > 200) k++; int w = Render.Size(st.W, k), h = Render.Size(st.H, k); var plain = Render.Bytes(st, k, new Int32Rect(0, 0, w, h)); foreach (var x in new Lut[] { null }.Concat(list)) { if (Closed || turn != lutTurn) return; byte[] px; try { px = x == null ? plain : x.Small(plain); } catch { continue; } var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); b.Freeze(); var n = x == null ? "None" : x.Name; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => pics[n].Source = b)); } });
        }
        readonly Dictionary<string, Button> lutMarks = new Dictionary<string, Button>(); int lutTurn;
        public void SetLut(Lut u) { if (u == null && D.LutLayer == null) return; Edit(u == null ? "Remove LUT" : "LUT: " + u.Name, () => D.SetLut(u)); }
        void ExportLut()
        {
            var l = D.LutLayer; if (l == null || l.A.L == null) { Note("Choose a LUT first"); return; } var d = new Microsoft.Win32.SaveFileDialog { FileName = l.A.L.Name + ".cube", Filter = "LUT file (*.cube)|*.cube", Title = "Export this LUT" };
            if (d.ShowDialog(Window.GetWindow(this)) == true) { l.A.L.Write(d.FileName, l.A["amount"] / 100); Note("Saved " + d.FileName); }
        }
        public void Look(string id) { Edit("Look: " + id, () => { var a = LightNow(); if (id == "None") { a.V.Clear(); a.Curves.Clear(); } else a.Look(id); }); }
        public void AddFilter(string id) { Edit(Adjust.Names[id], () => { if (D.S.Sel == null) D.Top(); D.NewAdjust(id); }); }
        void FilterBox()
        {
            if (filterBox == null) return; var l = D.S.Now; int id = l != null && l.A != null && l.A.Type != "light" ? l.Id : 0; if (id == filterShown) return; filterShown = id; filterBox.Children.Clear(); sync.Clear(); if (id == 0) return; var t = Shell.Words(l.Name, "Text", 14); t.FontWeight = FontWeights.SemiBold; filterBox.Children.Add(Gap(t, 4, 4));
            foreach (var x in Adjust.Defs[l.A.Type]) { var p = x; filterBox.Children.Add(Row(p, () => { var q = D.Find(id); return q == null || q.A == null ? p.Def : q.A[p.Key]; }, v => { View.Coarse = true; Edit(p.Label, () => D.Find(id).A[p.Key] = v, false, "f" + id + p.Key); })); } var b = Btn("Remove this filter", () => Edit("Remove filter", () => { D.S.Active = D.S.Layers.FindIndex(q => q.Id == id); D.Remove(); })); b.HorizontalAlignment = HorizontalAlignment.Left; filterBox.Children.Add(Gap(b, 8, 14));
        }

        StackPanel layerBox;
        void LayersTab()
        {
            var bl = Pick("Blend", Blends.Names, 0, i => { if (!syncing && D.S.Now != null && D.S.Now.Blend != i) Edit("Blend: " + Blends.Names[i], () => D.S.Now.Blend = i); }, 100); bl.Width = double.NaN; bl.Margin = new Thickness(0, 6, 0, 4); sync.Add(() => { if (D.S.Now != null) bl.SelectedIndex = D.S.Now.Blend; }); page.Children.Add(bl); page.Children.Add(Row(new Adjust.Param("o", "Opacity", 0, 100, 1, 100), () => D.S.Now == null ? 100 : Math.Round(D.S.Now.Opacity * 100), v => { View.Coarse = true; Edit("Opacity", () => D.S.Now.Opacity = v / 100, false, "op" + D.S.Now.Id); }));
            var w = new WrapPanel { Margin = new Thickness(-4, 4, 0, 6) }; Action<string, string, Action> add = (g, n, a) => { var b = Icon(g, n, a); b.Width = b.Height = 34; w.Children.Add(b); }; add("\uE710", "New empty layer", () => Edit("New layer", () => D.NewLayer())); add("\uE8B9", "Add a picture", AddPicture); add("\uE8C8", "Duplicate", () => Edit("Duplicate layer", D.Duplicate)); add("\uE74A", "Move up", () => Edit("Move layer up", () => D.MoveLayer(1))); add("\uE74B", "Move down", () => Edit("Move layer down", () => D.MoveLayer(-1))); add("\uE896", "Merge down", () => Edit("Merge down", D.MergeDown)); add("\uE74D", "Delete layer", () => Edit("Delete layer", D.Remove)); page.Children.Add(w); layerBox = new StackPanel(); page.Children.Add(layerBox);
            var m = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; Action<string, Action> mb = (n, a) => { var b = Btn(n, a); b.Margin = new Thickness(0, 0, 6, 6); m.Children.Add(b); }; mb("Add mask", () => Edit("Add mask", () => D.AddMask())); mb("Mask on or off", () => { if (D.S.Now == null || D.S.Now.Mask == null) throw new InvalidOperationException("This layer has no mask"); Edit("Mask on or off", () => D.S.Now.MaskOn = !D.S.Now.MaskOn); }); mb("Invert mask", () => Edit("Invert mask", D.InvertMask)); mb("Remove mask", () => Edit("Remove mask", () => D.S.Now.Mask = null)); mb("Clip to the layer below", () => Edit(D.S.Now != null && D.S.Now.Clip ? "Release clipping" : "Clip to the layer below", D.Clip)); mb("New group", () => Edit("New group", () => D.NewGroup())); page.Children.Add(m); var note = Shell.Words("A mask hides part of a layer without deleting it. To paint it, take the brush or eraser and turn on \u201CWork on the mask\u201D.", "Muted", 12); note.TextWrapping = TextWrapping.Wrap; page.Children.Add(Gap(note, 6)); styleBox = new StackPanel(); styleShown = -1; styleAt = sync.Count; page.Children.Add(styleBox);
        }
        static BitmapSource Thumb(Pix p) { int k = 0; while (k + 1 < p.L.Count && Math.Max(p.LW[k], p.LH[k]) > 80) k++; var b = BitmapSource.Create(p.LW[k], p.LH[k], 96, 96, p.Ch == 4 ? PixelFormats.Pbgra32 : PixelFormats.Gray8, null, p.L[k], p.LW[k] * p.Ch); b.Freeze(); return b; }
        void LayerList()
        {
            if (layerBox == null || Dragging) return; StyleBox(); layerBox.Children.Clear(); string group = null; for (int i = D.S.Layers.Count - 1; i >= 0; i--)
            {
                var l = D.S.Layers[i]; GroupInfo gi = null; if (l.Group != null && D.S.Groups.TryGetValue(l.Group, out gi) && l.Group != group) layerBox.Children.Add(GroupRow(l.Group, gi)); group = l.Group; if (gi != null && !gi.Open) continue; int id = l.Id, at = i; var d = new DockPanel(); Func<string, string, Action, Button> small = (g, n, a) => { var b = Icon(g, n, a); b.Width = 28; b.Height = 30; b.FontSize = 13; return b; }; var eye = small(l.Visible ? "\uE7B3" : "\uED1A", l.Visible ? "Hide " + l.Name : "Show " + l.Name, () => Edit(l.Visible ? "Hide layer" : "Show layer", () => { var x = D.Find(id); x.Visible = !x.Visible; })); d.Children.Add(eye);
                if (l.A == null) { var lk = small(l.Locked ? "\uE72E" : "\uE785", l.Locked ? "Unlock " + l.Name : "Lock " + l.Name, () => Edit(l.Locked ? "Unlock layer" : "Lock layer", () => { var x = D.Find(id); x.Locked = !x.Locked; })); lk.Opacity = l.Locked ? 1 : 0.45; DockPanel.SetDock(lk, Dock.Right); d.Children.Add(lk); } if (l.Mask != null) { var mi = new Border { Width = 30, Height = 24, Margin = new Thickness(4, 0, 4, 0), Opacity = l.MaskOn ? 1 : 0.3, ToolTip = "Mask", Child = new Image { Source = Thumb(l.Mask) } }; DockPanel.SetDock(mi, Dock.Right); d.Children.Add(mi); }
                var pic = new Border { Width = 40, Height = 30, Margin = new Thickness(4, 0, 8, 0), CornerRadius = new CornerRadius(3) }; pic.SetResourceReference(Border.BackgroundProperty, "Field"); if (l.P != null) pic.Child = new Image { Source = Thumb(l.P) }; else { var g = Shell.Words(l.A.Type == "light" ? "\uE9E9" : "\uE790", "AccentText", 15); g.SetResourceReference(TextBlock.FontFamilyProperty, "Icons"); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; pic.Child = g; } d.Children.Add(pic); var t = Shell.Words(l.T != null && l.T.Text.Trim() != "" ? l.T.Text.Replace("\n", " ") : l.Name, "Text", 13); t.VerticalAlignment = VerticalAlignment.Center; if (l.Fx != null && l.Fx.Any) { var fx = Shell.Words("fx", "AccentText", 11); fx.VerticalAlignment = VerticalAlignment.Center; fx.Margin = new Thickness(4, 0, 4, 0); fx.ToolTip = "Has a layer style"; DockPanel.SetDock(fx, Dock.Right); d.Children.Add(fx); } if (l.Clip) { var ar = Shell.Words("\u21B3", "Muted", 13); ar.VerticalAlignment = VerticalAlignment.Center; ar.ToolTip = "Clipped to the layer below"; d.Children.Insert(0, ar); } d.Children.Add(t);
                var r = new Border { Child = d, CornerRadius = new CornerRadius(6), Padding = new Thickness(2, 4, 2, 4), Margin = new Thickness(-4 + (gi != null ? 14 : 0) + (l.Clip ? 14 : 0), 0, -4, 2), Background = Brushes.Transparent, Tag = l.Name, Cursor = Cursors.Hand }; if (i == D.S.Active) r.SetResourceReference(Border.BackgroundProperty, "Soft"); r.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { Rename(id); return; } ChooseLayer(at); }; layerBox.Children.Add(r);
            }
        }
        public void ChooseLayer(int i) { D.S.Active = i; Options(); Refresh(); }
        void Rename(int id) { var l = D.Find(id); Card("Name this layer", c => { var t = new TextBox { Text = l.Name }; AutomationProperties.SetName(t, "Name"); c.Children.Add(t); t.SelectAll(); return t; }, new Choice("Rename", () => { var v = ((TextBox)cardFocus).Text.Trim(); Hide(); if (v != "") Edit("Rename layer", () => D.Find(id).Name = v); }), new Choice("Cancel", Hide)); }

        // ---------- menu, clipboard and sizes ----------
        ContextMenu MoreMenu()
        {
            var m = new ContextMenu(); Action<string, string, Action> i = (n, k, a) => { sh.Item(m, n, false, () => Try(a)).InputGestureText = k; }; i("Image size\u2026", "", SizeCard); i("Canvas size\u2026", "", CanvasCard); i("Rotate left", "", () => Edit("Rotate", () => D.Turn(270), true)); i("Turn upside down", "", () => Edit("Rotate", () => D.Turn(180), true)); i("Mirror top to bottom", "", () => Edit("Mirror", () => D.Flip(false), true)); m.Items.Add(new Separator());
            i("Select all", "Ctrl+A", () => Edit("Select all", D.SelectAll)); i("Invert selection", "Ctrl+Shift+I", () => Edit("Invert selection", D.Invert)); i("Make the selection larger", "", () => { NeedSel(); Edit("Larger selection", () => D.Grow(Math.Max(2, D.S.W / 300.0))); }); i("Make the selection smaller", "", () => { NeedSel(); Edit("Smaller selection", () => D.Grow(-Math.Max(2, D.S.W / 300.0))); }); i("Fill with the first colour", "", () => Edit("Fill", () => { D.Below(); D.FillSel(new Brush { Color = Fore }); })); m.Items.Add(new Separator()); PlusMenu(m); m.Items.Add(new Separator());
            i("Copy", "Ctrl+C", Copy); i("Paste as a layer", "Ctrl+V", Paste); i("Add a picture as a layer\u2026", "", AddPicture); i("Merge all layers", "", () => Edit("Merge all", D.Flatten)); m.Items.Add(new Separator()); i("Save the project with its layers\u2026", "", () => PickSave(".aioedit")); i("Save for Photoshop (PSD)\u2026", "", () => PickSave(".psd")); if (LastSaved != null) i("Show the saved file in File Explorer", "", () => Process.Start("explorer.exe", "/select,\"" + LastSaved + "\"")); return m;
        }
        public void Copy() { var b = Render.Flat(D.S); int x = 0, y = 0, w = D.S.W, h = D.S.H; if (D.S.Sel != null) { var r = Doc.Bounds(D.S.Sel); x = r.X; y = r.Y; w = r.Width; h = r.Height; } var s = BitmapSource.Create(D.S.W, D.S.H, 96, 96, PixelFormats.Pbgra32, null, b, D.S.W * 4); var c = new FormatConvertedBitmap(new CroppedBitmap(s, new Int32Rect(x, y, w, h)), PixelFormats.Bgr32, null, 0); Clipboard.SetImage(c); Note("Copied"); }
        public void Paste() { var b = Clipboard.ContainsImage() ? Clipboard.GetImage() : null; if (b == null) throw new InvalidOperationException("There is no picture on the clipboard"); Edit("Paste", () => { D.Top(); D.AddImage(new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0), "Pasted picture"); }); SetTool("move"); }
        void AddPicture() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Photos|" + string.Join(";", Media.Photo.Select(x => "*" + x)) + "|All files|*.*" }; if (D.Path != "") d.InitialDirectory = Path.GetDirectoryName(D.Path); if (d.ShowDialog(sh.Win) == true) AddFile(d.FileName); }
        public void AddFile(string f) { var b = Photos.Load(f).Image; Edit("Add picture", () => { D.Top(); var l = D.AddImage(b, Path.GetFileNameWithoutExtension(f)); if (l.SX < 1 || l.Src.W > D.S.W * 0.6) { l.SX *= 0.6; l.SY *= 0.6; D.Raster(l); } }); SetTool("move"); }

        // ---------- cards: small windows inside the editor ----------
        public class Choice { public string Text; public Action Run; public Choice(string t, Action r) { Text = t; Run = r; } }
        FrameworkElement cardFocus; public bool CardOpen { get { return cover.Visibility == Visibility.Visible; } }
        void Card(string head, Func<StackPanel, FrameworkElement> fill, params Choice[] choices)
        {
            var s = new StackPanel { Width = 380 }; var t = Shell.Words(head, "Text", 18); t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; s.Children.Add(Gap(t, 0, 12)); cardFocus = fill == null ? null : fill(s); var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) }; bool first = true; foreach (var x in choices) { var c = x; var b = new Button { Content = c.Text, Margin = new Thickness(8, 0, 0, 0), IsDefault = first }; if (first) { b.SetResourceReference(Control.BackgroundProperty, "Accent"); b.Content = Shell.Words(c.Text, "OnAccent", 13); AutomationProperties.SetName(b, c.Text); } first = false; b.Click += (o, e) => Try(c.Run); r.Children.Add(b); } s.Children.Add(r);
            var bd = new Border { Child = s, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(22, 18, 22, 18), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; bd.SetResourceReference(Border.BackgroundProperty, "Panel"); bd.SetResourceReference(Border.BorderBrushProperty, "Line"); cover.Children.Clear(); cover.Children.Add(bd); cover.Visibility = Visibility.Visible; var fo = cardFocus ?? (FrameworkElement)r.Children[0]; Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => fo.Focus()));
        }
        public void Hide() { cover.Visibility = Visibility.Collapsed; cover.Children.Clear(); if (!Closed) View.Focus(); }
        static FrameworkElement Field(StackPanel c, string label, FrameworkElement e) { var n = Shell.Words(label, "Muted", 12); c.Children.Add(Gap(n, 6, 4)); AutomationProperties.SetName(e, label); c.Children.Add(e); return e; }
        static int Num(TextBox t) { int v; if (!int.TryParse(t.Text.Trim(), out v) || v < 1 || v > 30000) throw new ArgumentException("Type a whole number from 1 to 30000"); return v; }
        public void SizeCard()
        {
            TextBox w = null, h = null; bool busy = false; double r = (double)D.S.W / D.S.H; Card("Image size", c => { w = (TextBox)Field(c, "Width in pixels", new TextBox { Text = D.S.W.ToString() }); h = (TextBox)Field(c, "Height in pixels", new TextBox { Text = D.S.H.ToString() }); Action<TextBox, TextBox, double> link = (a, b, k) => a.TextChanged += (s, e) => { int v; if (busy || !int.TryParse(a.Text, out v)) return; busy = true; b.Text = Math.Max(1, Math.Round(v * k)).ToString(); busy = false; }; link(w, h, 1 / r); link(h, w, r); return w; }, new Choice("Resize", () => { int a = Num(w), b = Num(h); Hide(); Edit("Image size", () => D.Resize(a, b), true); }), new Choice("Cancel", Hide));
        }
        public void CanvasCard()
        {
            TextBox w = null, h = null; ColourButton k = null; Card("Canvas size", c => { w = (TextBox)Field(c, "Width in pixels", new TextBox { Text = D.S.W.ToString() }); h = (TextBox)Field(c, "Height in pixels", new TextBox { Text = D.S.H.ToString() }); k = (ColourButton)Field(c, "Colour of the new area", new ColourButton { Colour = Back, HorizontalAlignment = HorizontalAlignment.Left }); return w; }, new Choice("Change", () => { int a = Num(w), b = Num(h); var col = k.Colour; Hide(); Edit("Canvas size", () => D.Canvas(a, b, col), true); }), new Choice("Cancel", Hide));
        }

        // ---------- saving and leaving ----------
        static int quality = 92; static string format = ".jpg"; static bool details = true; static int longest; static readonly int[] longs = { 0, 4000, 2560, 1920, 1280, 1080 }; public bool Saving; Action after;
        public void SaveCard()
        {
            DropDrag(); Card("Save a copy", c =>
            {
                string[] ex = { ".jpg", ".png", ".tif", ".bmp", ".gif", ".pdf", ".psd" }; var f = Pick("Type", new[] { "JPG, small and works everywhere", "PNG, exact and keeps see-through parts", "TIFF, exact", "BMP", "GIF, 256 colours", "PDF page", "PSD for Photoshop, keeps layers" }, Math.Max(0, Array.IndexOf(ex, format)), i => { }, 336); var q = Slide("Quality", 40, 100, () => quality, v => quality = (int)v, "", 200); f.SelectionChanged += (s, e) => { format = ex[f.SelectedIndex]; q.Visibility = format == ".jpg" || format == ".pdf" ? Visibility.Visible : Visibility.Collapsed; }; q.Visibility = format == ".jpg" || format == ".pdf" ? Visibility.Visible : Visibility.Collapsed; Field(c, "File type", f); f.Width = double.NaN; f.Margin = new Thickness(0); c.Children.Add(Gap(q, 12)); var z = Pick("Size", longs.Select(n => n == 0 ? "Full size, " + D.S.W + " \u00D7 " + D.S.H : "Longest side " + n + " pixels").ToArray(), Array.IndexOf(longs, longest), i => longest = longs[i], 336); Field(c, "Picture size", z); z.Width = double.NaN; z.Margin = new Thickness(0);
                c.Children.Add(Gap(Check("Keep the date, place and camera details", details, v => details = v), 14)); var n2 = Shell.Words(D.Path == "" ? "" : "The copy goes beside the original as \u201C" + Path.GetFileName(D.FreeName(format)) + "\u201D. The original stays as it is.", "Muted", 12); n2.TextWrapping = TextWrapping.Wrap; f.SelectionChanged += (s, e) => { if (D.Path != "") n2.Text = "The copy goes beside the original as \u201C" + Path.GetFileName(D.FreeName(format)) + "\u201D. The original stays as it is."; }; c.Children.Add(Gap(n2, 14)); return null;
            }, new Choice("Save", () => { Hide(); if (D.Path == "") PickSave(format); else SaveTo(D.FreeName(format)); }), new Choice("Choose a place\u2026", () => { Hide(); PickSave(format); }), new Choice("Cancel", () => { after = null; Hide(); }));
        }
        void PickSave(string ext) { var d = new Microsoft.Win32.SaveFileDialog { Filter = ext == ".aioedit" ? "Editor project|*.aioedit" : "Picture|*" + ext, DefaultExt = ext, FileName = D.Path == "" ? "Picture" : Path.GetFileNameWithoutExtension(D.FreeName(ext)) }; if (D.Path != "") d.InitialDirectory = Path.GetDirectoryName(D.Path); if (d.ShowDialog(sh.Win) == true) SaveTo(d.FileName); else after = null; }
        public void SaveTo(string f)
        {
            if (Saving) return; Saving = true; IsEnabled = false; Note("Saving\u2026"); var d = D; int q = quality, l = longest; bool k = details; Task.Run(() => d.Save(f, q, k, l)).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { Saving = false; IsEnabled = true; Pool.Clear(); if (t.IsFaulted) { var x = t.Exception.InnerException; after = null; sh.Store.Log("Save: " + x); Note(x is UnauthorizedAccessException ? "Windows does not allow saving in that folder. Choose another place" : "It could not be saved: " + x.Message); return; } LastSaved = f; Note("Saved " + f); View.Focus(); var a = after; after = null; if (a != null) a(); })));
        }
        // Asks about unsaved changes before going on.
        public void Leave(Action go)
        {
            if (Saving) { after = go; return; } DropDrag(); if (!D.Unsaved) { go(); return; } Card("Save your changes?", c => { var t = Shell.Words("Your original photo is unchanged either way.", "Muted", 13); t.TextWrapping = TextWrapping.Wrap; c.Children.Add(t); return null; }, new Choice("Save a copy", () => { after = go; Hide(); SaveCard(); }), new Choice("Don\u2019t save", () => { Hide(); D.SavedVersion = D.Version; go(); }), new Choice("Cancel", Hide));
        }
        public void Close() { if (Closed) return; Closed = true; idle.Stop(); rest.Stop(); Stroke.OnMask = false; View.Original = null; D.Release(); sh.EditorClosed(LastSaved); }
    }

    // Keeps memory use in proportion to what the PC has free.
    public static class Memory
    {
        [StructLayout(LayoutKind.Sequential)] class Status { public uint Length = 64, Load; public ulong Total, Free, PageTotal, PageFree, VTotal, VFree, X; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] Status s); [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr p);
        public static long Free { get { var s = new Status(); return GlobalMemoryStatusEx(s) ? (long)s.Free : 1L << 30; } }
        public static long UndoLimit() { return Math.Max(120L << 20, Math.Min(320L << 20, Free / 8)); }
        // While nothing is being edited: hands memory back when much more is held than is in use.
        public static void Rest() { long held; using (var p = Process.GetCurrentProcess()) held = p.PrivateMemorySize64; if (held - GC.GetTotalMemory(false) > 350L << 20 || held > 900L << 20) Trim(); }
        // Hands unused memory back to Windows.
        public static void Trim() { Pool.Clear(); System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); }
    }
}
