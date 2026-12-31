// Photo decoding, photo details, and the thumbnail queue with its disk cache.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AioPlayer
{
    public class PhotoData
    {
        public BitmapSource Image; public int Frames = 1, Orientation = 1; public string Decoder = ""; public bool Reduced;   // Reduced: read at a smaller size, to stay within the free memory
        public List<KeyValuePair<string, string>> Info = new List<KeyValuePair<string, string>>();
    }

    public static class Photos
    {
        static readonly FrameGrabber grab = new FrameGrabber();
        public static void Close() { grab.Dispose(); }
        // Read-only and fully shared, so nothing here can lock or change an original.
        static FileStream Open(string p) { return new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16); }

        public static int FrameCount(string path)
        {
            try { using (var s = Open(path)) return BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames.Count; }
            catch { return 1; }
        }

        // For looking at, a picture may be read smaller when this PC has too little free memory for all of it. The editor always asks for the whole one.
        static bool TooBig(int w, int h) { double need = (double)w * h * 4 * 2.2, free = FreeMemory(); return (double)w * h > 220e6 || need > 200e6 && need > free * 0.7; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct MemState { public int Size, Load; public ulong Total, Avail, PageTotal, PageAvail, VirtTotal, VirtAvail, Ext; }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemState m);
        public static double FreeMemory() { var m = new MemState { Size = 64 }; try { return GlobalMemoryStatusEx(ref m) ? Math.Min(m.Avail, m.PageAvail) : 2e9; } catch { return 2e9; } }
        static BitmapSource Smaller(string path, BitmapFrame f)
        {
            double most = Math.Max(4e6, Math.Min(60e6, FreeMemory() * 0.5 / 9)), k = Math.Min(1, Math.Sqrt(most / ((double)f.PixelWidth * f.PixelHeight))); var b = new BitmapImage();
            using (var s = Open(path)) { b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = Math.Max(1, (int)(f.PixelWidth * k)); b.StreamSource = s; b.EndInit(); } b.Freeze(); return b;
        }

        public static PhotoData Load(string path, bool whole = true)
        {
            var d = new PhotoData(); Exception first = null;
            try
            {
                using (var s = Open(path))
                {
                    var dec = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
                    var f = dec.Frames[0]; d.Frames = dec.Frames.Count;
                    if (dec.CodecInfo != null) d.Decoder = "Windows (" + dec.CodecInfo.FriendlyName + ")";
                    d.Orientation = Orientation(f); BitmapSource b; if (!whole && TooBig(f.PixelWidth, f.PixelHeight)) { b = Smaller(path, f); d.Reduced = true; d.Info.Add(new KeyValuePair<string, string>("Shown at", b.PixelWidth + " x " + b.PixelHeight + ", because the free memory is too small for " + f.PixelWidth + " x " + f.PixelHeight)); } else b = ToSrgb(f);
                    b = Turn(b, d.Orientation); if (!(b is CachedBitmap)) b = new CachedBitmap(b, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); b.Freeze();
                    d.Image = b; Details(f, d.Info);
                }
            }
            catch (Exception ex) { first = ex; d.Image = null; d.Reduced = false; }
            if (d.Image == null)
            {
                if (first is OutOfMemoryException) { GC.Collect(); throw new Exception("There is not enough free memory for this picture. Close other programs and try again."); }
                d.Image = grab.Grab(path, "none"); d.Decoder = "mpv / FFmpeg"; d.Frames = 1;
                if (d.Image == null) throw new Exception(first != null ? first.Message : "The picture could not be decoded.");
            }
            return d;
        }

        static BitmapSource ToSrgb(BitmapFrame f)
        {
            try
            {
                var c = f.ColorContexts;
                if (c != null && c.Count > 0)
                {
                    BitmapSource src = f;
                    if (f.Format != PixelFormats.Cmyk32 && f.Format != PixelFormats.Bgra32 && f.Format != PixelFormats.Bgr24 && f.Format != PixelFormats.Bgr32)
                        src = new FormatConvertedBitmap(f, HasAlpha(f) ? PixelFormats.Bgra32 : PixelFormats.Bgr32, null, 0);
                    var o = new ColorConvertedBitmap(src, c[0], new ColorContext(PixelFormats.Bgra32), HasAlpha(f) ? PixelFormats.Bgra32 : PixelFormats.Bgr32);
                    var r = new CachedBitmap(o, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); return r;
                }
            }
            catch { }
            return HasAlpha(f) ? new FormatConvertedBitmap(f, PixelFormats.Pbgra32, null, 0) : new FormatConvertedBitmap(f, PixelFormats.Bgr32, null, 0);
        }
        static bool HasAlpha(BitmapSource f)
        {
            var p = f.Format; if (p.Masks != null && p.Masks.Count == 4 && p != PixelFormats.Cmyk32) return true;
            return f.Palette != null && f.Palette.Colors.Any(c => c.A < 255) || p == PixelFormats.Rgba64 || p == PixelFormats.Prgba64 || p == PixelFormats.Rgba128Float;
        }

        static object Q(BitmapMetadata m, string q) { try { return m.GetQuery(q); } catch { return null; } }
        static int Orientation(BitmapFrame f)
        {
            try { var o = Q(f.Metadata as BitmapMetadata, "System.Photo.Orientation"); return o == null ? 1 : Convert.ToInt32(o); } catch { return 1; }
        }
        public static BitmapSource Turn(BitmapSource b, int o)
        {
            if (o < 2 || o > 8) return b;
            var g = new TransformGroup();
            if (o == 2 || o == 4 || o == 5 || o == 7) g.Children.Add(new ScaleTransform(-1, 1));
            int[] deg = { 0, 0, 0, 180, 180, 270, 90, 90, 270 };
            if (deg[o] != 0) g.Children.Add(new RotateTransform(deg[o]));
            return new TransformedBitmap(b, g);
        }

        static void Details(BitmapFrame f, List<KeyValuePair<string, string>> l)
        {
            BitmapMetadata m; try { m = f.Metadata as BitmapMetadata; } catch { return; }
            if (m == null) return;
            Action<string, string> add = (k, v) => { if (!string.IsNullOrWhiteSpace(v)) l.Add(new KeyValuePair<string, string>(k, v.Trim())); };
            Func<string, double?> num = q => { try { var o = Q(m, q); return o == null ? (double?)null : Convert.ToDouble(o); } catch { return null; } };
            try { DateTime t; if (m.DateTaken != null && DateTime.TryParse(m.DateTaken, out t)) add("Taken", t.ToString("d MMM yyyy, HH:mm")); } catch { }
            var make = Q(m, "System.Photo.CameraManufacturer") as string; var model = Q(m, "System.Photo.CameraModel") as string;
            if (model != null) add("Camera", make != null && !model.StartsWith(make.Split(' ')[0], StringComparison.OrdinalIgnoreCase) ? make + " " + model : model);
            add("Lens", Q(m, "System.Photo.LensModel") as string);
            var ex = num("System.Photo.ExposureTime"); if (ex > 0) add("Shutter", ex < 0.4 ? "1/" + Math.Round(1 / ex.Value) + " s" : ex.Value.ToString("0.#") + " s");
            var fn = num("System.Photo.FNumber"); if (fn > 0) add("Aperture", "f/" + fn.Value.ToString("0.#"));
            var iso = num("System.Photo.ISOSpeed"); if (iso > 0) add("ISO", iso.Value.ToString("0"));
            var fl = num("System.Photo.FocalLength"); if (fl > 0) add("Focal length", fl.Value.ToString("0.#") + " mm");
            try
            {
                var la = num("System.GPS.LatitudeDecimal"); var lo = num("System.GPS.LongitudeDecimal");
                if (la.HasValue && lo.HasValue) add("Location", la.Value.ToString("0.00000") + ", " + lo.Value.ToString("0.00000"));
                else
                {
                    var a = Q(m, "System.GPS.Latitude") as double[]; var b = Q(m, "System.GPS.Longitude") as double[];
                    if (a != null && b != null && a.Length == 3 && b.Length == 3)
                        add("Location", (a[0] + a[1] / 60 + a[2] / 3600).ToString("0.00000") + "° " + Q(m, "System.GPS.LatitudeRef") + ", " + (b[0] + b[1] / 60 + b[2] / 3600).ToString("0.00000") + "° " + Q(m, "System.GPS.LongitudeRef"));
                }
            }
            catch { }
            try { add("Title", m.Title); add("Comment", m.Comment); } catch { }
        }

        // Small picture for the library. Uses the preview stored in the file when there is a usable one.
        public static BitmapSource Small(string path, int size)
        {
            try
            {
                int w, h, o; BitmapSource t = null;
                using (var s = Open(path))
                {
                    var dec = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
                    var f = dec.Frames[0]; w = f.PixelWidth; h = f.PixelHeight; o = Orientation(f);
                    try { t = f.Thumbnail; } catch { }
                    if (t == null && Media.Raw.Contains(Path.GetExtension(path))) try { t = dec.Preview; } catch { }
                    if (t != null && Math.Max(t.PixelWidth, t.PixelHeight) >= size * 0.6 && Math.Abs((double)t.PixelWidth / t.PixelHeight / ((double)w / h) - 1) < 0.03) return Finish(t, size, o);
                }
                using (var s = Open(path))
                {
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                    if (w > h) { if (w > size) b.DecodePixelWidth = size; } else if (h > size) b.DecodePixelHeight = size;
                    b.StreamSource = s; b.EndInit(); return Finish(b, size, o);
                }
            }
            catch { }
            var g = grab.Grab(path, "none"); return g == null ? null : Finish(g, size, 1);
        }
        public static BitmapSource Finish(BitmapSource b, int size, int orientation)
        {
            double k = Math.Min(1, (double)size / Math.Max(b.PixelWidth, b.PixelHeight));
            if (k < 1) b = new TransformedBitmap(b, new ScaleTransform(k, k));
            b = Turn(b, orientation); var r = new CachedBitmap(b, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); r.Freeze(); return r;
        }
        // The picture inside the song, or else the one lying in its folder.
        public static BitmapSource Cover(string path, int size = 720) { BitmapSource b = null; try { b = grab.Grab(path, "none"); } catch { } if (b == null) b = Beside(path, size); return b == null ? null : Finish(b, size, 1); }
        public static BitmapSource Beside(string path, int size)
        {
            try { var d = Path.GetDirectoryName(path); foreach (var n in new[] { "cover", "folder", "front", "album" }) foreach (var e in new[] { ".jpg", ".jpeg", ".png" }) { var f = Path.Combine(d, n + e); if (File.Exists(f)) return Small(f, size); } } catch { } return null;
        }
    }

    public class Tile : INotifyPropertyChanged
    {
        public string Path { get; set; } public string Name { get; set; } public string Note { get; set; } public Kind Kind;
        public long Size; public DateTime Date; public volatile bool Wanted, Queued; public int Order;
#if !MODULE
        public Station Live;
#endif
       
        ImageSource thumb;
        public ImageSource Thumb { get { return thumb; } set { thumb = value; Raise("Thumb"); Raise("GlyphShown"); } }
        public string Glyph { get { return Kind == Kind.Folder ? "\uE8B7" : Kind == Kind.Audio ? "\uE8D6" : Kind == Kind.Video ? "\uE714" : "\uEB9F"; } }
        public System.Windows.Visibility GlyphShown { get { return thumb == null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; } }
        public System.Windows.Visibility VideoShown { get { return Kind == Kind.Video ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; } }
        public event PropertyChangedEventHandler PropertyChanged;
        void Raise(string n) { var p = PropertyChanged; if (p != null) p(this, new PropertyChangedEventArgs(n)); }
        public override string ToString() { return Name; }
    }

    // Only tiles on screen are queued, newest first, on one or two low-priority threads.
    public class ThumbQueue
    {
        public const int Pixels = 320;
        readonly string dir; readonly Store store; readonly Action<Action> ui;
        readonly List<Tile> stack = new List<Tile>(); readonly FrameGrabber grab = new FrameGrabber();
        readonly HashSet<string> failed = new HashSet<string>();
        int running; public int Made, FromCache, Peak; int busy;

        public ThumbQueue(Store s, Action<Action> dispatch) { store = s; ui = dispatch; dir = Path.Combine(s.Dir, "thumbs"); Directory.CreateDirectory(dir); }

        public void Want(Tile t)
        {
            t.Wanted = true; if (t.Kind == Kind.Folder || t.Thumb != null || t.Queued) return;
            if (t.Kind == Kind.Video && !store.S.VideoThumbs) return;
            lock (stack)
            {
                if (closed || t.Queued || failed.Contains(t.Path)) return;
                t.Queued = true; saved.Add(t); if (readers < 3) { readers++; new Thread(ReadSaved) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "saved thumbnails" }.Start(); }
            }
        }
        // Thumbnails made earlier only have to be read, so several are read at once. The others wait for the slower queue.
        readonly List<Tile> saved = new List<Tile>(); int readers, reading;
        void ReadSaved()
        {
            while (true)
            {
                Tile t; lock (stack) { if (saved.Count == 0) { readers--; return; } t = saved[saved.Count - 1]; saved.RemoveAt(saved.Count - 1); if (!t.Wanted) { t.Queued = false; continue; } reading++; }
                try { BitmapSource b = null; try { b = FromFile(FileFor(t)); } catch { } if (b != null) { t.Queued = false; ui(() => { if (t.Wanted) t.Thumb = b; }); } else Make(t); } catch (Exception ex) { store.Log("Thumbnails: " + ex.Message); } finally { lock (stack) reading--; }
            }
        }
        void Make(Tile t)
        {
            lock (stack)
            {
                t.Queued = true; stack.Add(t);
                if (running < Math.Max(1, (int)store.S.ThumbWorkers)) { running++; new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "thumbnails" }.Start(); }
            }
        }
        bool closed; public void Drop(Tile t) { t.Wanted = false; if (t.Thumb != null) t.Thumb = null; }
        public int Waiting { get { lock (stack) return saved.Count + reading + stack.Count + busy; } }

        void Work()
        {
            while (true)
            {
                Tile t;
                lock (stack)
                {
                    if (stack.Count == 0 || running > Math.Max(1, (int)store.S.ThumbWorkers)) { running--; return; }
                    t = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1); t.Queued = false; if (!t.Wanted) continue;
                    busy++; Peak = Math.Max(Peak, busy);
                }
                BitmapSource b = null;
                try { b = Get(t); } catch (Exception ex) { store.Log("Thumbnail " + Path.GetExtension(t.Path) + ": " + ex.Message); }
                lock (stack) { busy--; if (b == null) failed.Add(t.Path); }
                if (b != null) ui(() => { if (t.Wanted) t.Thumb = b; });
            }
        }

        string FileFor(Tile t)
        {
            using (var h = SHA1.Create())
                return Path.Combine(dir, BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(t.Path.ToLowerInvariant() + "|" + t.Size + "|" + t.Date.Ticks))).Replace("-", "") + ".jpg");
        }

        BitmapSource FromFile(string file)
        {
            if (!File.Exists(file)) return null; try { var c = new BitmapImage(); using (var s = File.OpenRead(file)) { c.BeginInit(); c.CacheOption = BitmapCacheOption.OnLoad; c.StreamSource = s; c.EndInit(); } c.Freeze(); Interlocked.Increment(ref FromCache); return c; } catch { return null; }
        }
        BitmapSource Get(Tile t)
        {
            var file = FileFor(t); var old = FromFile(file); if (old != null) return old;
            BitmapSource b;
            if (t.Kind == Kind.Photo) b = Photos.Small(t.Path, Pixels);
            else { b = grab.Grab(t.Path, t.Kind == Kind.Video ? "10%" : "none"); if (b == null && t.Kind == Kind.Video) b = grab.Grab(t.Path, "none"); if (b == null && t.Kind == Kind.Audio) b = Photos.Beside(t.Path, Pixels); if (b != null) b = Photos.Finish(b, Pixels, 1); }
            if (b == null) return null;
            Interlocked.Increment(ref Made);
            try
            {
                var e = new JpegBitmapEncoder { QualityLevel = 82 }; e.Frames.Add(BitmapFrame.Create(b));
                var tmp = file + "." + Thread.CurrentThread.ManagedThreadId; using (var s = File.Create(tmp)) e.Save(s);
                if (File.Exists(file)) File.Delete(tmp); else File.Move(tmp, file);
            }
            catch { }
            return b;
        }

        public long CacheSize() { try { return new DirectoryInfo(dir).GetFiles().Sum(f => f.Length); } catch { return 0; } }
        public void Clear() { try { foreach (var f in Directory.GetFiles(dir)) try { File.Delete(f); } catch { } } catch { } lock (stack) failed.Clear(); }
        public void Trim()
        {
            try
            {
                var fs = new DirectoryInfo(dir).GetFiles().OrderBy(f => f.LastWriteTimeUtc).ToList(); long total = fs.Sum(f => f.Length), max = (long)(store.S.CacheMb * 1048576);
                foreach (var f in fs) { if (total <= max) break; long n = f.Length; try { f.Delete(); total -= n; } catch { } }   // one that is in use does not stop the others
            }
            catch { }
        }
        public void Close() { lock (stack) { closed = true; stack.Clear(); saved.Clear(); } grab.Dispose(); }
    }
}
