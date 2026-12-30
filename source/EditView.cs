// The editor's canvas, tone curve and colour picker.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AioPlayer
{
    // Shows the picture. Only the visible part is drawn, at the zoom's own size, on a background thread.
    public class EditView : FrameworkElement
    {
        readonly Editor ed; public double Z = 1; public Vector Off; public bool FitMode = true, Before, Coarse; BitmapSource img, old; Rect at; bool busy, again; public int Draws; public double LastMs; public double Turn; static readonly System.Windows.Media.Brush checks = Checks();
        public EditView(Editor e) { ed = e; ClipToBounds = true; Focusable = true; FocusVisualStyle = null; SizeChanged += (s, a) => { if (FitMode) Fit(); else Moved(); }; }
        static System.Windows.Media.Brush Checks() { var g = new DrawingGroup(); using (var c = g.Open()) { c.DrawRectangle(new SolidColorBrush(Color.FromRgb(120, 120, 120)), null, new Rect(0, 0, 16, 16)); var b = new SolidColorBrush(Color.FromRgb(150, 150, 150)); c.DrawRectangle(b, null, new Rect(0, 0, 8, 8)); c.DrawRectangle(b, null, new Rect(8, 8, 8, 8)); } var t = new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16, 16), ViewportUnits = BrushMappingMode.Absolute }; t.Freeze(); return t; }
        public double Dpi { get { var p = PresentationSource.FromVisual(this); return p == null ? 1 : p.CompositionTarget.TransformToDevice.M11; } }
        State S { get { return ed.D.S; } }
        public Point ToView(Point p) { return new Point(p.X * Z + Off.X, p.Y * Z + Off.Y); }
        public Point ToImage(Point p) { return new Point((p.X - Off.X) / Z, (p.Y - Off.Y) / Z); }
        public void Fit() { FitMode = true; if (ActualWidth < 20 || ActualHeight < 20) return; double m = ed.Tool == "crop" || Editor.Four(ed.Tool) ? 60 : 24; Z = Math.Min(1 / Dpi, Math.Min((ActualWidth - m) / S.W, (ActualHeight - m) / S.H)); if (Z <= 0) Z = 0.01; Off = new Vector((ActualWidth - S.W * Z) / 2, (ActualHeight - S.H * Z) / 2); Moved(); }
        public void ZoomTo(double z, Point c) { z = Math.Max(0.01, Math.Min(32 / Dpi, z)); var p = ToImage(c); Z = z; Off = new Vector(c.X - p.X * z, c.Y - p.Y * z); FitMode = false; Moved(); }
        public void ZoomBy(double k) { ZoomTo(Z * k, new Point(ActualWidth / 2, ActualHeight / 2)); }
        public void Actual() { ZoomTo(1 / Dpi, new Point(ActualWidth / 2, ActualHeight / 2)); }
        public void Pan(Vector d) { Off += d; FitMode = false; Moved(); }
        void Moved()
        {
            double w = S.W * Z, h = S.H * Z; Off.X = Math.Max(60 - w, Math.Min(ActualWidth - 60, Off.X)); Off.Y = Math.Max(60 - h, Math.Min(ActualHeight - 60, Off.Y)); InvalidateVisual(); Request(); ed.ZoomChanged();
        }
        public bool Busy { get { return busy; } }
        // Asks for a fresh picture. While one is being made, later requests become a single one.
        public void Request()
        {
            if (busy) { again = true; return; } if (ActualWidth < 2 || ActualHeight < 2 || ed.Closed) return; double s = Z * Dpi; int l = Math.Max(0, (int)Math.Floor(Math.Log(1 / s, 2) + 0.2)); if (Coarse && LastMs > 28 && s < 3) l++; l = Math.Min(l, 9); int f = 1 << l;
            var a = ToImage(new Point(0, 0)); var b = ToImage(new Point(ActualWidth, ActualHeight)); if (Turn != 0) { a = new Point(0, 0); b = new Point(S.W, S.H); }
            int sw = Render.Size(S.W, l), sh = Render.Size(S.H, l), x0 = Math.Max(0, (int)Math.Floor(a.X / f)), y0 = Math.Max(0, (int)Math.Floor(a.Y / f)), x1 = Math.Min(sw, (int)Math.Ceiling(b.X / f) + 1), y1 = Math.Min(sh, (int)Math.Ceiling(b.Y / f) + 1); if (x1 <= x0 || y1 <= y0) { img = null; InvalidateVisual(); return; }
            var r = new Int32Rect(x0, y0, x1 - x0, y1 - y0); var st = S.Copy(); busy = true; again = false; var w = System.Diagnostics.Stopwatch.StartNew(); bool coarse = Coarse;
            Task.Run(() => { var px = Render.Bytes(st, l, r, true); var i = BitmapSource.Create(r.Width, r.Height, 96, 96, PixelFormats.Pbgra32, null, px, r.Width * 4); i.Freeze(); return i; }).ContinueWith(t => Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
            {
                busy = false; if (ed.Closed) return; if (t.IsFaulted) { if (again) { Request(); return; } ed.Note("The picture could not be drawn: " + t.Exception.InnerException.Message); return; } img = t.Result; at = new Rect((double)r.X * f, (double)r.Y * f, (double)r.Width * f, (double)r.Height * f); LastMs = LastMs * 0.5 + w.Elapsed.TotalMilliseconds * 0.5; Draws++; InvalidateVisual(); if (again) Request(); else if (coarse) { Coarse = false; if (LastMs > 28) Request(); }
            })));
        }
        public BitmapSource Shown { get { return img; } }
        public BitmapSource Original { get { return old; } set { old = value; } }
        static readonly Pen dark = P(Color.FromArgb(170, 0, 0, 0), 3), light = P(Colors.White, 1.3); static Pen P(Color c, double w) { var p = new Pen(new SolidColorBrush(c), w); p.Freeze(); return p; }
        void Line(DrawingContext g, Geometry x) { g.DrawGeometry(null, dark, x); g.DrawGeometry(null, light, x); }
        void Knob(DrawingContext g, Point p) { g.DrawEllipse(Brushes.White, new Pen(ed.Accent, 2), p, 5.5, 5.5); }
        protected override void OnRender(DrawingContext g)
        {
            g.DrawRectangle(ed.Stage, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (ed.D == null || S.W == 0) return; var page = new Rect(ToView(new Point(0, 0)), ToView(new Point(S.W, S.H))); bool turned = Turn != 0;
            if (turned) g.PushTransform(new RotateTransform(Turn, page.X + page.Width / 2, page.Y + page.Height / 2)); g.PushClip(new RectangleGeometry(page)); g.DrawRectangle(checks, null, page); RenderOptions.SetBitmapScalingMode(this, Z * Dpi >= 3 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.Linear);
            if (Before && old != null) { double k = Math.Min(page.Width / old.PixelWidth, page.Height / old.PixelHeight), w = old.PixelWidth * k, h = old.PixelHeight * k; g.DrawRectangle(ed.Stage, null, page); g.DrawImage(old, new Rect(page.X + (page.Width - w) / 2, page.Y + (page.Height - h) / 2, w, h)); } else if (img != null) g.DrawImage(img, new Rect(ToView(at.TopLeft), ToView(at.BottomRight)));
            g.Pop(); if (turned) g.Pop(); if (Before) return; Tools(g, page);
        }
        void Tools(DrawingContext g, Rect page)
        {
            var t = ed.Tool; var box = ed.Box;
            if (t == "crop")
            {
                var r = new Rect(ToView(ed.CropBox.TopLeft), ToView(ed.CropBox.BottomRight)); var shade = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)), new RectangleGeometry(r)); g.DrawGeometry(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), null, shade); Line(g, new RectangleGeometry(r));
                var thin = P(Color.FromArgb(120, 255, 255, 255), 0.8); for (int i = 1; i < 3; i++) { g.DrawLine(thin, new Point(r.X + r.Width * i / 3, r.Y), new Point(r.X + r.Width * i / 3, r.Bottom)); g.DrawLine(thin, new Point(r.X, r.Y + r.Height * i / 3), new Point(r.Right, r.Y + r.Height * i / 3)); } foreach (var k in Editor.Knobs(r)) Knob(g, k); return;
            }
            if (ed.Guides > 0) Guides(g, page); if (Editor.Four(t)) { var q = ed.Quad.Select(ToView).ToArray(); Line(g, Path(q, true)); foreach (var k in q) Knob(g, k); return; }
            if (t == "poly" && ed.Trail != null && ed.Mouse.HasValue) Line(g, Path(ed.Trail.Concat(new[] { ed.Mouse.Value }).Select(ToView).ToArray(), false)); else if (ed.Trail != null && ed.Trail.Count > 1) Line(g, Path(ed.Trail.Select(ToView).ToArray(), false));
            if (ed.Dragging && box.Width + box.Height > 0) { var r = new Rect(ToView(box.TopLeft), ToView(box.BottomRight)); if (t == "ellipse" || t == "shape" && ed.ShapeKind == "ellipse") Line(g, new EllipseGeometry(r)); else if (t == "shape" && Doc.Outline(new ShapeInfo { Kind = ed.ShapeKind, W = r.Width, H = r.Height, Points = ed.ShapePoints, Deep = ed.ShapeDeep, Round = ed.ShapeRound * Z }) != null) { var q = Doc.Outline(new ShapeInfo { Kind = ed.ShapeKind, W = r.Width, H = r.Height, Points = ed.ShapePoints, Deep = ed.ShapeDeep, Round = ed.ShapeRound * Z }).Clone(); g.PushTransform(new TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2)); Line(g, q); g.Pop(); } else if (t == "gradient" || t == "shape" && ed.ShapeKind != "rect") Line(g, new LineGeometry(ToView(ed.From), ToView(ed.To))); else Line(g, new RectangleGeometry(r)); }
            if (t == "move" || t == "text") { var c = ed.Corners(); if (c != null) { var q = c.Select(ToView).ToArray(); Line(g, Path(q.Take(4).ToArray(), true)); g.DrawLine(light, new Point((q[0].X + q[1].X) / 2, (q[0].Y + q[1].Y) / 2), q[4]); foreach (var k in q) Knob(g, k); } }
            if (ed.IsBrush && ed.Mouse.HasValue) { var m = ToView(ed.Mouse.Value); double r = Math.Max(1, ed.Size * Z / 2); Line(g, new EllipseGeometry(m, r, r)); if (t == "clone" && ed.CloneFrom.HasValue) { var f = ToView(ed.CloneNow); Line(g, new LineGeometry(f + new Vector(-7, 0), f + new Vector(7, 0))); Line(g, new LineGeometry(f + new Vector(0, -7), f + new Vector(0, 7))); } }
        }
        // A grid over the picture: thirds, halves, or squares of a chosen size.
        void Guides(DrawingContext g, Rect page)
        {
            var a = new Pen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), 1); var b = new Pen(new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)), 1) { DashStyle = new DashStyle(new double[] { 4, 4 }, 0) }; Action<Point, Point> line = (p, q) => { g.DrawLine(a, p, q); g.DrawLine(b, p, q); }; g.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            int nx = ed.Guides == 1 ? 3 : 2, ny = nx; if (ed.Guides == 3) { double cell = Math.Max(S.W, S.H) / 16.0; nx = (int)Math.Round(S.W / cell); ny = (int)Math.Round(S.H / cell); } for (int i = 1; i < nx; i++) { double x = Math.Round(page.X + page.Width * i / nx) + 0.5; line(new Point(x, page.Y), new Point(x, page.Bottom)); } for (int i = 1; i < ny; i++) { double y = Math.Round(page.Y + page.Height * i / ny) + 0.5; line(new Point(page.X, y), new Point(page.Right, y)); } g.Pop();
        }
        static Geometry Path(Point[] p, bool close) { var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(p[0], false, close); c.PolyLineTo(p.Skip(1).ToList(), true, true); } s.Freeze(); return s; }
        protected override HitTestResult HitTestCore(PointHitTestParameters h) { return new PointHitTestResult(this, h.HitPoint); }
    }

    public class CurveBox : FrameworkElement
    {
        public Func<List<Point>> Get; public Action<List<Point>> Set; public int[] Hist; public Color Ink = Colors.White; int drag = -1; public CurveBox() { Height = 210; Cursor = Cursors.Cross; ClipToBounds = true; }
        List<Point> Pts { get { var p = Get == null ? null : Get(); return p == null || p.Count < 2 ? new List<Point> { new Point(0, 0), new Point(1, 1) } : p.ToList(); } }
        Point At(Point p) { return new Point(p.X * ActualWidth, (1 - p.Y) * ActualHeight); } Point From(Point p) { return new Point(Math.Max(0, Math.Min(1, p.X / ActualWidth)), Math.Max(0, Math.Min(1, 1 - p.Y / ActualHeight))); }
        protected override void OnRender(DrawingContext g)
        {
            var r = new Rect(0, 0, ActualWidth, ActualHeight); g.DrawRectangle((System.Windows.Media.Brush)TryFindResource("Field"), null, r); var line = new Pen((System.Windows.Media.Brush)TryFindResource("Line"), 1); for (int i = 1; i < 4; i++) { g.DrawLine(line, new Point(r.Width * i / 4, 0), new Point(r.Width * i / 4, r.Height)); g.DrawLine(line, new Point(0, r.Height * i / 4), new Point(r.Width, r.Height * i / 4)); }
            if (Hist != null) Bars(g, Hist, r, (System.Windows.Media.Brush)TryFindResource("Hover")); var p = Pts; var t = Adjust.CurveTable(p, 128); var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(At(new Point(0, t[0])), false, false); for (int i = 1; i <= 128; i++) c.LineTo(At(new Point(i / 128.0, t[i])), true, true); } var ink = new SolidColorBrush(Ink); g.DrawGeometry(null, new Pen(ink, 2), s); foreach (var q in p) g.DrawEllipse(ink, new Pen((System.Windows.Media.Brush)TryFindResource("Panel"), 1.5), At(q), 5, 5);
        }
        public static void Bars(DrawingContext g, int[] h, Rect r, System.Windows.Media.Brush b) { double max = h.OrderByDescending(x => x).Skip(3).First() * 1.05 + 1; var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(r.BottomLeft, true, true); for (int i = 0; i < h.Length; i++) c.LineTo(new Point(r.X + r.Width * i / (h.Length - 1), r.Bottom - r.Height * Math.Min(1, h[i] / max)), true, false); c.LineTo(r.BottomRight, true, false); } g.DrawGeometry(b, null, s); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { var m = e.GetPosition(this); var p = Pts; drag = p.FindIndex(q => (At(q) - m).Length < 12); if (drag < 0) { var n = From(m); p.Add(n); p = p.OrderBy(q => q.X).ToList(); drag = p.IndexOf(n); Set(p); } CaptureMouse(); InvalidateVisual(); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag < 0 || !IsMouseCaptured) return; var p = Pts; if (drag >= p.Count) return; var n = From(e.GetPosition(this)); double a = drag == 0 ? 0 : p[drag - 1].X + 0.01, b = drag == p.Count - 1 ? 1 : p[drag + 1].X - 0.01; n.X = Math.Max(a, Math.Min(Math.Max(a, b), n.X)); p[drag] = n; Set(p); InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { drag = -1; ReleaseMouseCapture(); }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { var m = e.GetPosition(this); var p = Pts; int i = p.FindIndex(q => (At(q) - m).Length < 12); if (i > 0 && i < p.Count - 1) { p.RemoveAt(i); Set(p); InvalidateVisual(); } e.Handled = true; }
    }

    public class HistBox : FrameworkElement
    {
        public int[][] H; public HistBox() { Height = 84; }
        protected override void OnRender(DrawingContext g) { var r = new Rect(0, 0, ActualWidth, ActualHeight); g.DrawRoundedRectangle((System.Windows.Media.Brush)TryFindResource("Field"), null, r, 6, 6); if (H == null) return; var c = new[] { Color.FromArgb(150, 230, 80, 80), Color.FromArgb(150, 80, 200, 100), Color.FromArgb(150, 80, 130, 240) }; for (int i = 0; i < 3; i++) CurveBox.Bars(g, H[i], new Rect(2, 4, Math.Max(1, r.Width - 4), Math.Max(1, r.Height - 5)), new SolidColorBrush(c[i])); }
    }

    // A colour button that opens a picker.
    public class ColourButton : Button
    {
        Color c = Colors.Black; public event Action<Color> Picked; readonly Border face = new Border { Width = 26, Height = 22, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1) }; Popup pop; double hue, sat, val; Canvas sv; Border hueDot, svDot; TextBox hex; bool setting; public bool None;
        public ColourButton() { SetResourceReference(StyleProperty, typeof(Button)); Padding = new Thickness(3); Content = face; face.SetResourceReference(Border.BorderBrushProperty, "Muted"); Click += (s, e) => Open(); }
        public Color Colour { get { return c; } set { c = value; face.Background = new SolidColorBrush(value); } }
        static void Hsv(Color c, out double h, out double s, out double v) { double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, x = Math.Max(r, Math.Max(g, b)), n = Math.Min(r, Math.Min(g, b)), d = x - n; v = x; s = x == 0 ? 0 : d / x; h = d == 0 ? 0 : x == r ? ((g - b) / d + 6) % 6 : x == g ? (b - r) / d + 2 : (r - g) / d + 4; h *= 60; }
        static Color Of(double h, double s, double v) { Func<double, byte> f = n => { double k = (n + h / 60) % 6; return (byte)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); }; return Color.FromRgb(f(5), f(3), f(1)); }
        void Choose(Color n) { Colour = n; if (Picked != null) Picked(n); }
        void Show() { ((Border)sv.Children[0]).Background = new LinearGradientBrush(Colors.White, Of(hue, 1, 1), 0); Canvas.SetLeft(svDot, sat * 220 - 6); Canvas.SetTop(svDot, (1 - val) * 140 - 6); Canvas.SetLeft(hueDot, hue / 360 * 220 - 4); setting = true; hex.Text = "#" + c.ToString().Substring(3); setting = false; }
        void Drag(FrameworkElement e, Action<double, double> f) { Action<MouseEventArgs> go = a => { var p = a.GetPosition(e); f(Math.Max(0, Math.Min(1, p.X / e.Width)), Math.Max(0, Math.Min(1, p.Y / e.Height))); Choose(Of(hue, sat, val)); Show(); }; e.MouseLeftButtonDown += (s, a) => { e.CaptureMouse(); go(a); a.Handled = true; }; e.MouseMove += (s, a) => { if (e.IsMouseCaptured) go(a); }; e.MouseLeftButtonUp += (s, a) => e.ReleaseMouseCapture(); }
        public void Open()
        {
            if (pop == null)
            {
                var st = new StackPanel { Margin = new Thickness(12), Width = 220 }; sv = new Canvas { Width = 220, Height = 140, ClipToBounds = true, Cursor = Cursors.Cross }; sv.Children.Add(new Border { Width = 220, Height = 140 }); sv.Children.Add(new Border { Width = 220, Height = 140, Background = new LinearGradientBrush(Colors.Transparent, Colors.Black, 90) }); svDot = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), IsHitTestVisible = false }; sv.Children.Add(svDot); st.Children.Add(sv);
                var hs = new Canvas { Width = 220, Height = 16, Margin = new Thickness(0, 10, 0, 10), Cursor = Cursors.Hand }; var g = new LinearGradientBrush { EndPoint = new Point(1, 0) }; for (int i = 0; i <= 6; i++) g.GradientStops.Add(new GradientStop(Of(i * 60 % 360, 1, 1), i / 6.0)); hs.Background = g; hueDot = new Border { Width = 8, Height = 16, BorderBrush = Brushes.White, BorderThickness = new Thickness(2), IsHitTestVisible = false }; hs.Children.Add(hueDot); st.Children.Add(hs);
                var w = new UniformGrid { Columns = 9, Margin = new Thickness(-2, 0, -2, 8) }; foreach (var x in "#000000 #444444 #888888 #CCCCCC #FFFFFF #E53935 #F2A93B #FDD835 #43A047 #35BFA9 #1E88E5 #3949AB #8E24AA #EC7FA9 #6D4C41 #FFE0C2 #B3E5FC #C8E6C9".Split(' ')) { var k = Doc.C(x); var b = new Border { Height = 20, Margin = new Thickness(2), CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(k), Cursor = Cursors.Hand }; b.MouseLeftButtonDown += (s, e) => { Hsv(k, out hue, out sat, out val); Choose(k); Show(); }; w.Children.Add(b); } st.Children.Add(w);
                hex = new TextBox { ToolTip = "Colour code, such as #F2A93B" }; hex.TextChanged += (s, e) => { if (setting || hex.Text.Length != 7) return; try { var k = Doc.C(hex.Text); Hsv(k, out hue, out sat, out val); Choose(k); } catch { } }; st.Children.Add(hex); Drag(sv, (x, y) => { sat = x; val = 1 - y; }); Drag(hs, (x, y) => hue = x * 359.9);
                var bd = new Border { Child = st, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) }; bd.SetResourceReference(Border.BackgroundProperty, "Raised"); bd.SetResourceReference(Border.BorderBrushProperty, "Line"); pop = new Popup { Child = bd, PlacementTarget = this, StaysOpen = false, AllowsTransparency = true };
            }
            Hsv(c, out hue, out sat, out val); Show(); pop.IsOpen = true;
        }
        public bool IsOpen { get { return pop != null && pop.IsOpen; } } public void Shut() { if (pop != null) pop.IsOpen = false; } public TextBox Hex { get { return hex; } }
    }
}
