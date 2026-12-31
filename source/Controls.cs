// The three custom controls: video surface, photo viewer and the thumbnail grid.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AioPlayer
{
    public static class Win
    {
        public delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASSEX { public int cbSize; public uint style; public IntPtr proc; public int a, b; public IntPtr inst, icon, cursor, brush; public string menu, name; public IntPtr small; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowEx(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr i, IntPtr n);
        [DllImport("gdi32.dll")] public static extern IntPtr GetStockObject(int i);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern int ShowCursor(bool b);
        [DllImport("user32.dll")] public static extern uint GetDoubleClickTime();
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);
    }

    // A plain window the engine draws into.
    public class VideoHost : HwndHost
    {
        static Win.WndProc keep; public IntPtr Hwnd;
        public event Action<string, int> Mouse;
        protected override HandleRef BuildWindowCore(HandleRef parent)
        {
            var inst = Win.GetModuleHandle(null);
            if (keep == null)
            {
                keep = Win.DefWindowProc;
                var c = new Win.WNDCLASSEX { style = 8, proc = Marshal.GetFunctionPointerForDelegate(keep), inst = inst, cursor = Win.LoadCursor(IntPtr.Zero, new IntPtr(32512)), brush = Win.GetStockObject(4), name = "AioPlayerVideo" };
                c.cbSize = Marshal.SizeOf(c); Win.RegisterClassEx(ref c);
            }
            Hwnd = Win.CreateWindowEx(0, "AioPlayerVideo", "", 0x40000000 | 0x10000000 | 0x02000000, 0, 0, 100, 100, parent.Handle, IntPtr.Zero, inst, IntPtr.Zero);
            return new HandleRef(this, Hwnd);
        }
        protected override void DestroyWindowCore(HandleRef h) { Win.DestroyWindow(h.Handle); }
        protected override IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            string e = null; int v = 0;
            switch (msg)
            {
                case 0x201: e = "down"; break;
                case 0x203: e = "double"; break;
                case 0x205: e = "menu"; break;
                case 0x20A: e = "wheel"; v = (short)((long)w >> 16); break;
                case 0x20B: e = "x"; v = (int)((long)w >> 16) & 0xffff; break;
            }
            if (e != null && Mouse != null) { Mouse(e, v); handled = true; }
            return IntPtr.Zero;
        }
    }

    public class PhotoView : Grid
    {
        public readonly Image Img = new Image { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        readonly MatrixTransform mt = new MatrixTransform(); BitmapSource src;
        public double Zoom = 1; public int Angle; public bool Flip, FitMode = true, EnlargeSmall; double ox, oy; Point from; bool drag;
        public event Action Changed; public event Action<int> WheelNav; public string WheelMode = "zoom";

        public PhotoView()
        {
            ClipToBounds = true; Background = Brushes.Transparent; Img.RenderTransform = mt; RenderOptions.SetBitmapScalingMode(Img, BitmapScalingMode.HighQuality); Children.Add(Img);
            SizeChanged += (s, e) => { if (FitMode) Fit(); else Apply(); };
        }
        double Dpi { get { var p = PresentationSource.FromVisual(this); return p == null ? 1 : p.CompositionTarget.TransformToDevice.M11; } }
        public BitmapSource Source { get { return src; } }
        public void Show(BitmapSource b, bool actual)
        {
            src = b; Img.Source = b; Angle = 0; Flip = false; ox = oy = 0;
            if (b == null) return;
            Img.Width = b.PixelWidth / Dpi; Img.Height = b.PixelHeight / Dpi;
            if (actual) { FitMode = false; Zoom = 1; Apply(); } else Fit();
        }
        public double FitZoom
        {
            get
            {
                if (src == null || ActualWidth < 1 || ActualHeight < 1) return 1;
                bool side = Angle % 180 != 0; double w = side ? Img.Height : Img.Width, h = side ? Img.Width : Img.Height;
                double z = Math.Min(ActualWidth / w, ActualHeight / h); return EnlargeSmall ? z : Math.Min(1, z);
            }
        }
        public void Fit() { FitMode = true; Zoom = FitZoom; ox = oy = 0; Apply(); }
        public void Actual() { ZoomTo(1, new Point(ActualWidth / 2, ActualHeight / 2)); }
        public void ZoomTo(double z, Point at)
        {
            if (src == null) return; z = Math.Max(Math.Min(0.05, FitZoom), Math.Min(32, z));
            double px = at.X - ActualWidth / 2, py = at.Y - ActualHeight / 2, k = z / Zoom;
            ox = px - (px - ox) * k; oy = py - (py - oy) * k; Zoom = z; FitMode = Math.Abs(z - FitZoom) < 1e-6; Apply();
        }
        public void ZoomBy(double k) { ZoomTo(Zoom * k, new Point(ActualWidth / 2, ActualHeight / 2)); }
        public void Rotate(int deg) { Angle = ((Angle + deg) % 360 + 360) % 360; if (FitMode) Fit(); else Apply(); }
        public void Mirror() { Flip = !Flip; Apply(); }
        public void Pan(double dx, double dy) { ox += dx; oy += dy; Apply(); }
        public Point Offset { get { return new Point(ox, oy); } }
        void Apply()
        {
            if (src == null) return;
            bool side = Angle % 180 != 0; double w = (side ? Img.Height : Img.Width) * Zoom, h = (side ? Img.Width : Img.Height) * Zoom;
            double mx = Math.Max(0, (w - ActualWidth) / 2), my = Math.Max(0, (h - ActualHeight) / 2);
            ox = Math.Max(-mx, Math.Min(mx, ox)); oy = Math.Max(-my, Math.Min(my, oy));
            var m = Matrix.Identity; m.Translate(-Img.Width / 2, -Img.Height / 2); if (Flip) m.Scale(-1, 1); m.Rotate(Angle); m.Scale(Zoom, Zoom);
            m.Translate(ActualWidth / 2 + ox, ActualHeight / 2 + oy); mt.Matrix = m;
            RenderOptions.SetBitmapScalingMode(Img, Zoom >= 3 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            Cursor = mx > 0 || my > 0 ? Cursors.SizeAll : Cursors.Arrow; if (Changed != null) Changed();
        }
        // The picture is laid out at full size and moved by its transform, so it must not push the layout around.
        protected override Size MeasureOverride(Size a) { Img.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return new Size(0, 0); }
        protected override Size ArrangeOverride(Size a) { Img.Arrange(new Rect(0, 0, Img.Width > 0 ? Img.Width : 0, Img.Height > 0 ? Img.Height : 0)); return a; }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if ((WheelMode == "zoom") != ctrl) ZoomTo(Zoom * (e.Delta > 0 ? 1.2 : 1 / 1.2), e.GetPosition(this)); else if (WheelNav != null) WheelNav(e.Delta > 0 ? -1 : 1);
            e.Handled = true;
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (e.ClickCount == 1) { from = e.GetPosition(this); drag = CaptureMouse(); } base.OnMouseLeftButtonDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) { var p = e.GetPosition(this); Pan(p.X - from.X, p.Y - from.Y); from = p; } base.OnMouseMove(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (drag) { drag = false; ReleaseMouseCapture(); } base.OnMouseLeftButtonUp(e); }
    }

    // Creates only the tiles that are on screen, and reports which ones those are.
    public class TilePanel : VirtualizingPanel, IScrollInfo
    {
        public static readonly DependencyProperty ItemWidthProperty = DependencyProperty.Register("ItemWidth", typeof(double), typeof(TilePanel), new FrameworkPropertyMetadata(180.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
        public static readonly DependencyProperty ItemHeightProperty = DependencyProperty.Register("ItemHeight", typeof(double), typeof(TilePanel), new FrameworkPropertyMetadata(180.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
        static double Real(double v) { return v >= 8 ? v : 8; }   // a size of nothing would ask for endless rows
        public double ItemWidth { get { return Real((double)GetValue(ItemWidthProperty)); } set { SetValue(ItemWidthProperty, value); } }
        public double ItemHeight { get { return Real((double)GetValue(ItemHeightProperty)); } set { SetValue(ItemHeightProperty, value); } }
        public static event Action<object> Shown, Hidden;
        Size extent, view; double top; int cols = 1;

        int Count { get { var c = ItemsControl.GetItemsOwner(this); return c == null ? 0 : c.Items.Count; } }
        void Range(out int a, out int b)
        {
            a = Math.Max(0, (int)Math.Floor(top / ItemHeight) * cols); b = Math.Min(Count - 1, ((int)Math.Ceiling((top + view.Height) / ItemHeight)) * cols - 1);
        }
        protected override Size MeasureOverride(Size s)
        {
            double w = double.IsInfinity(s.Width) ? 800 : s.Width, h = double.IsInfinity(s.Height) ? 600 : s.Height;
            cols = Math.Max(1, (int)(w / ItemWidth)); int rows = (Count + cols - 1) / cols;
            var ne = new Size(w, rows * ItemHeight); var nv = new Size(w, h);
            top = Math.Max(0, Math.Min(top, ne.Height - nv.Height));
            if (ne != extent || nv != view) { extent = ne; view = nv; }
            if (ScrollOwner != null) ScrollOwner.InvalidateScrollInfo();
            var kids = InternalChildren; var gen = ItemContainerGenerator; int a, b; Range(out a, out b);
            if (gen == null) return nv;
            for (int i = kids.Count - 1; i >= 0; i--)
            {
                var gp = new GeneratorPosition(i, 0); int idx = gen.IndexFromGeneratorPosition(gp);
                if (idx < a || idx > b)
                {
                    var fe = kids[i] as FrameworkElement; if (fe != null && fe.DataContext != null && Hidden != null) Hidden(fe.DataContext);
                    gen.Remove(gp, 1); RemoveInternalChildRange(i, 1);
                }
            }
            if (b >= a)
            {
                var start = gen.GeneratorPositionFromIndex(a); int ci = start.Offset == 0 ? start.Index : start.Index + 1;
                using (gen.StartAt(start, GeneratorDirection.Forward, true))
                    for (int i = a; i <= b; i++, ci++)
                    {
                        bool isNew; var c = gen.GenerateNext(out isNew) as UIElement; if (c == null) break;
                        if (isNew)
                        {
                            if (ci >= kids.Count) AddInternalChild(c); else InsertInternalChild(ci, c);
                            gen.PrepareItemContainer(c); var fe = c as FrameworkElement; if (fe != null && Shown != null) Shown(fe.DataContext);
                        }
                        c.Measure(new Size(ItemWidth, ItemHeight));
                    }
            }
            return nv;
        }
        protected override Size ArrangeOverride(Size s)
        {
            var gen = ItemContainerGenerator; double cw = s.Width / cols; if (cw > ItemWidth * 1.6) cw = ItemWidth;
            for (int i = 0; i < InternalChildren.Count; i++)
            {
                int idx = gen.IndexFromGeneratorPosition(new GeneratorPosition(i, 0));
                InternalChildren[i].Arrange(new Rect(idx % cols * cw, idx / cols * ItemHeight - top, cw, ItemHeight));
            }
            return s;
        }
        protected override void OnItemsChanged(object sender, ItemsChangedEventArgs e)
        {
            if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove || e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Replace)
                RemoveInternalChildRange(e.Position.Index, e.ItemUICount);
            else if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset) top = 0;
            InvalidateMeasure();
        }
        protected override void BringIndexIntoView(int i) { if (i >= 0) Reveal(i); }
        void Reveal(int i)
        {
            double y = i / cols * ItemHeight; if (y < top) SetVerticalOffset(y); else if (y + ItemHeight > top + view.Height) SetVerticalOffset(y + ItemHeight - view.Height);
            UpdateLayout();
        }
        public int Columns { get { return cols; } }
        public bool CanHorizontallyScroll { get; set; } public bool CanVerticallyScroll { get; set; }
        public double ExtentWidth { get { return extent.Width; } } public double ExtentHeight { get { return extent.Height; } }
        public double ViewportWidth { get { return view.Width; } } public double ViewportHeight { get { return view.Height; } }
        public double HorizontalOffset { get { return 0; } } public double VerticalOffset { get { return top; } }
        public ScrollViewer ScrollOwner { get; set; }
        public void SetHorizontalOffset(double o) { }
        public void SetVerticalOffset(double o)
        {
            o = Math.Max(0, Math.Min(o, Math.Max(0, extent.Height - view.Height))); if (o == top) return; top = o;
            if (ScrollOwner != null) ScrollOwner.InvalidateScrollInfo(); InvalidateMeasure();
        }
        public void LineUp() { SetVerticalOffset(top - 40); } public void LineDown() { SetVerticalOffset(top + 40); }
        public void PageUp() { SetVerticalOffset(top - view.Height); } public void PageDown() { SetVerticalOffset(top + view.Height); }
        public void MouseWheelUp() { SetVerticalOffset(top - 120); } public void MouseWheelDown() { SetVerticalOffset(top + 120); }
        public void LineLeft() { } public void LineRight() { } public void PageLeft() { } public void PageRight() { } public void MouseWheelLeft() { } public void MouseWheelRight() { }
        public Rect MakeVisible(Visual v, Rect r)
        {
            for (int i = 0; i < InternalChildren.Count; i++)
                if (InternalChildren[i] == v || InternalChildren[i].IsAncestorOf(v)) { Reveal(ItemContainerGenerator.IndexFromGeneratorPosition(new GeneratorPosition(i, 0))); break; }
            return r;
        }
    }
}
