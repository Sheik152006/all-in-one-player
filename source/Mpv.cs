// Thin wrapper around libmpv, the playback engine.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AioPlayer
{
    public static class Native
    {
        const string L = "libmpv-2.dll";
        const CallingConvention C = CallingConvention.Cdecl;
        [DllImport(L, CallingConvention = C)] public static extern IntPtr mpv_create();
        [DllImport(L, CallingConvention = C)] public static extern int mpv_initialize(IntPtr h);
        [DllImport(L, CallingConvention = C)] public static extern void mpv_terminate_destroy(IntPtr h);
        [DllImport(L, CallingConvention = C)] public static extern int mpv_set_option_string(IntPtr h, byte[] n, byte[] v);
        [DllImport(L, CallingConvention = C)] public static extern int mpv_set_property_string(IntPtr h, byte[] n, byte[] v);
        [DllImport(L, CallingConvention = C)] public static extern int mpv_set_property_async(IntPtr h, ulong id, byte[] n, int fmt, ref IntPtr data);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr mpv_get_property_string(IntPtr h, byte[] n);
        [DllImport(L, CallingConvention = C)] public static extern int mpv_observe_property(IntPtr h, ulong id, byte[] n, int fmt);
        [DllImport(L, CallingConvention = C)] public static extern int mpv_command(IntPtr h, IntPtr[] args);
        [DllImport(L, CallingConvention = C)] public static extern int mpv_command_async(IntPtr h, ulong id, IntPtr[] args);
        [DllImport(L, CallingConvention = C)] public static extern int mpv_command_ret(IntPtr h, IntPtr[] args, ref Node result);
        [DllImport(L, CallingConvention = C)] public static extern void mpv_free_node_contents(ref Node n);
        [DllImport(L, CallingConvention = C)] public static extern void mpv_free(IntPtr p);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr mpv_wait_event(IntPtr h, double timeout);
        [DllImport(L, CallingConvention = C)] public static extern IntPtr mpv_error_string(int e);

        [StructLayout(LayoutKind.Sequential)] public struct Node { public long Value; public int Format; int pad; }
        [StructLayout(LayoutKind.Sequential)] public struct Event { public int Id; public int Error; public ulong User; public IntPtr Data; }
        [StructLayout(LayoutKind.Sequential)] public struct Prop { public IntPtr Name; public int Format; public IntPtr Data; }
    }

    public class Mpv : IDisposable
    {
        public const int EndFile = 7, FileLoaded = 8, CommandReply = 5, SetReply = 4, PlaybackRestart = 21, PropertyChange = 22, Shutdown = 1, VideoReconfig = 17;
        IntPtr h;
        Thread loop;
        readonly ReaderWriterLockSlim use = new ReaderWriterLockSlim();   // background readers keep the engine alive while they use it
        public event Action<string, object> Changed;       // raised on the engine thread
        public event Action<string[]> Message; public event Action<int, int, int> Got;            // event id, end reason, error
        public readonly List<string> Errors = new List<string>();
        ulong nextId = 1;
        readonly Dictionary<ulong, string> pending = new Dictionary<ulong, string>();

        public static byte[] U(string s) { return Encoding.UTF8.GetBytes((s ?? "") + "\0"); }
        public static string N(double d) { return d.ToString("0.######", CultureInfo.InvariantCulture); }
        public static string Str(IntPtr p)
        {
            if (p == IntPtr.Zero) return null;
            int n = 0; while (Marshal.ReadByte(p, n) != 0) n++;
            var b = new byte[n]; Marshal.Copy(p, b, 0, n); return Encoding.UTF8.GetString(b);
        }
        public static string ErrorText(int e) { return Str(Native.mpv_error_string(e)); }

        public Mpv(IDictionary<string, string> options)
        {
            h = Native.mpv_create();
            if (h == IntPtr.Zero) throw new Exception("The playback engine did not start.");
            foreach (var o in options)
            {
                int r = Native.mpv_set_option_string(h, U(o.Key), U(o.Value));
                if (r < 0) Note("option " + o.Key + "=" + o.Value + ": " + ErrorText(r));
            }
            int e = Native.mpv_initialize(h);
            if (e < 0) { var x = h; h = IntPtr.Zero; Native.mpv_terminate_destroy(x); throw new Exception("The playback engine did not start: " + ErrorText(e)); }
        }

        void Note(string s) { lock (Errors) { Errors.Add(s); if (Errors.Count > 200) Errors.RemoveAt(0); } }

        public void StartLoop()
        {
            loop = new Thread(Loop) { IsBackground = true, Name = "mpv events" };
            loop.Start();
        }

        void Loop()
        {
            var own = h; int bad = 0;
            while (own != IntPtr.Zero)
            {
                var ev = (Native.Event)Marshal.PtrToStructure(Native.mpv_wait_event(own, -1), typeof(Native.Event));
                if (ev.Id == Shutdown) return;
                // An error that leaves this thread would end the whole program, so it is only noted.
                try { Handle(ev); } catch (Exception ex) { if (bad++ < 20) Note("event " + ev.Id + ": " + ex.Message); }
            }
        }
        void Handle(Native.Event ev)
        {
            if (ev.Id == PropertyChange)
            {
                var p = (Native.Prop)Marshal.PtrToStructure(ev.Data, typeof(Native.Prop));
                object v = p.Format == 0 ? null : Read(p.Format, p.Data);
                var c = Changed; if (c != null) c(Str(p.Name), v);
                return;
            }
            if (ev.Id == CommandReply || ev.Id == SetReply)
            {
                string what; lock (pending) { pending.TryGetValue(ev.User, out what); pending.Remove(ev.User); }
                if (ev.Error < 0) Note(what + ": " + ErrorText(ev.Error));
                return;
            }
            if (ev.Id == 16)
            {
                int n = Marshal.ReadInt32(ev.Data); var p = Marshal.ReadIntPtr(ev.Data, 8); var a = new string[n]; for (int i = 0; i < n; i++) a[i] = Str(Marshal.ReadIntPtr(p, i * 8)); var ms = Message; if (ms != null) ms(a); return;
            }
            int reason = 0, err = 0;
            if (ev.Id == EndFile) { reason = Marshal.ReadInt32(ev.Data, 0); err = Marshal.ReadInt32(ev.Data, 4); }
            var g = Got; if (g != null) g(ev.Id, reason, err);
        }

        static object Read(int fmt, IntPtr data)
        {
            switch (fmt)
            {
                case 1: return Str(Marshal.ReadIntPtr(data));
                case 3: return Marshal.ReadInt32(data) != 0;
                case 4: return (double)Marshal.ReadInt64(data);
                case 5: return BitConverter.Int64BitsToDouble(Marshal.ReadInt64(data));
                case 6: return FromNode((Native.Node)Marshal.PtrToStructure(data, typeof(Native.Node)));
            }
            return null;
        }

        public static object FromNode(Native.Node n)
        {
            switch (n.Format)
            {
                case 1: return Str(new IntPtr(n.Value));
                case 3: return (n.Value & 0xffffffff) != 0;
                case 4: return (double)n.Value;
                case 5: return BitConverter.Int64BitsToDouble(n.Value);
                case 7:
                case 8:
                    var p = new IntPtr(n.Value); int num = Marshal.ReadInt32(p);
                    var vals = Marshal.ReadIntPtr(p, 8); var keys = Marshal.ReadIntPtr(p, 16);
                    var list = new List<object>(); var map = new Dictionary<string, object>();
                    for (int i = 0; i < num; i++)
                    {
                        var v = FromNode((Native.Node)Marshal.PtrToStructure(vals + i * 16, typeof(Native.Node)));
                        if (n.Format == 7) list.Add(v); else map[Str(Marshal.ReadIntPtr(keys, i * 8))] = v;
                    }
                    return n.Format == 7 ? (object)list : map;
                case 9: return new IntPtr(n.Value);
            }
            return null;
        }

        static IntPtr[] Args(string[] a)
        {
            var r = new IntPtr[a.Length + 1];
            for (int i = 0; i < a.Length; i++) { var b = U(a[i]); r[i] = Marshal.AllocHGlobal(b.Length); Marshal.Copy(b, 0, r[i], b.Length); }
            return r;
        }
        static void Free(IntPtr[] a) { foreach (var p in a) if (p != IntPtr.Zero) Marshal.FreeHGlobal(p); }

        ulong Track(string what) { lock (pending) { var id = nextId++; pending[id] = what; return id; } }

        // Keeps the engine alive for the length of one call. While it is being closed, calls do nothing.
        bool Hold(int ms)
        {
            if (h == IntPtr.Zero || use.IsReadLockHeld || use.IsWriteLockHeld || !use.TryEnterReadLock(ms)) return false;
            if (h != IntPtr.Zero) return true; use.ExitReadLock(); return false;
        }
        // The window's thread must never wait for the engine, so it uses these two.
        public void Cmd(params string[] a)
        {
            if (!Hold(100)) return;
            try { var p = Args(a); try { Native.mpv_command_async(h, Track(string.Join(" ", a)), p); } finally { Free(p); } } finally { use.ExitReadLock(); }
        }
        public void Set(string name, string value)
        {
            if (!Hold(100)) return;
            var b = U(value); var s = Marshal.AllocHGlobal(b.Length); Marshal.Copy(b, 0, s, b.Length);
            try { int r = Native.mpv_set_property_async(h, Track(name + "=" + value), U(name), 1, ref s); if (r < 0) Note(name + ": " + ErrorText(r)); }
            finally { Marshal.FreeHGlobal(s); use.ExitReadLock(); }
        }
        public void Set(string name, bool v) { Set(name, v ? "yes" : "no"); }
        public void Set(string name, double v) { Set(name, N(v)); }

        // These wait for the engine: call them from a background thread.
        public int CmdWait(params string[] a) { if (!Hold(2000)) return -1; try { var p = Args(a); try { return Native.mpv_command(h, p); } finally { Free(p); } } finally { use.ExitReadLock(); } }
        public string Get(string name)
        {
            if (!Hold(2000)) return null;
            try
            {
                var p = Native.mpv_get_property_string(h, U(name)); if (p == IntPtr.Zero) return null;
                var s = Str(p); Native.mpv_free(p); return s;
            }
            finally { use.ExitReadLock(); }
        }
        public void SetWait(string n, string v) { if (!Hold(2000)) return; try { Native.mpv_set_property_string(h, U(n), U(v)); } finally { use.ExitReadLock(); } }
        public void Observe(string name, int format) { if (!Hold(2000)) return; try { Native.mpv_observe_property(h, 0, U(name), format); } finally { use.ExitReadLock(); } }

        public int Wait(double seconds, out int reason)
        {
            reason = 0; if (h == IntPtr.Zero) return Shutdown;
            var ev = (Native.Event)Marshal.PtrToStructure(Native.mpv_wait_event(h, seconds), typeof(Native.Event));
            reason = ev.Id == EndFile ? Marshal.ReadInt32(ev.Data, 0) : 0; return ev.Id;
        }

        public BitmapSource Frame()
        {
            if (!Hold(2000)) return null;
            var a = Args(new[] { "screenshot-raw", "video" }); var n = new Native.Node();
            try
            {
                if (Native.mpv_command_ret(h, a, ref n) < 0) return null;
                try
                {
                    var m = FromNode(n) as Dictionary<string, object>; if (m == null || !m.ContainsKey("w") || !m.ContainsKey("h") || !m.ContainsKey("stride") || !m.ContainsKey("data")) return null;
                    int w = (int)(double)m["w"], hh = (int)(double)m["h"], stride = (int)(double)m["stride"];
                    var bytes = (IntPtr)m["data"]; var data = Marshal.ReadIntPtr(bytes);
                    var b = BitmapSource.Create(w, hh, 96, 96, PixelFormats.Bgr32, null, data, stride * hh, stride);
                    b.Freeze(); return b;
                }
                finally { Native.mpv_free_node_contents(ref n); }
            }
            finally { Free(a); use.ExitReadLock(); }
        }

        // Order matters: ask the engine to quit, let the event thread see that and finish, then free it.
        public void Dispose()
        {
            if (h == IntPtr.Zero) return;
            bool ended = true; if (loop != null) { Cmd("quit"); ended = loop.Join(5000); }
            // Something that still uses the engine must not have it freed under it. Windows takes the memory back when the program ends.
            if (!use.TryEnterWriteLock(3000)) { h = IntPtr.Zero; return; }
            try { var x = h; h = IntPtr.Zero; if (ended && x != IntPtr.Zero) Native.mpv_terminate_destroy(x); } finally { use.ExitWriteLock(); }
        }
    }

    // A second, windowless engine that decodes one frame: video thumbnails, cover art and rarer picture formats.
    public class FrameGrabber : IDisposable
    {
        Mpv m; readonly object gate = new object(); Timer rest; bool closed;   // the engine is let go when nothing has been asked for a few seconds
        public bool Awake { get { return m != null; } }
        public BitmapSource Grab(string path, string start)
        {
            lock (gate)
            {
                if (closed) return null; if (rest == null) rest = new Timer(_ => { if (!Monitor.TryEnter(gate)) return; try { Drop(); } catch { } finally { Monitor.Exit(gate); } }); rest.Change(Timeout.Infinite, Timeout.Infinite);
                try { return Take(path, start); }
                finally { rest.Change(5000, Timeout.Infinite); }   // counted from the end, so that the engine is always let go, also after a slow file
            }
        }
        BitmapSource Take(string path, string start)
        {
            {
                if (m == null)
                    m = new Mpv(new Dictionary<string, string> {
                        {"config","no"},{"terminal","no"},{"load-scripts","no"},{"ytdl","no"},{"vo","null"},{"ao","null"},{"aid","no"},{"sid","no"},{"sub-auto","no"},
                        {"audio-file-auto","no"},{"cover-art-auto","no"},{"hwdec","no"},{"vd-lavc-threads","2"},{"vd-lavc-skiploopfilter","all"},{"hr-seek","no"},{"pause","yes"},
                        {"idle","yes"},{"image-display-duration","inf"},{"cache","no"},{"demuxer-max-bytes","8MiB"},{"autocreate-playlist","no"}});
                m.SetWait("start", start);
                if (m.CmdWait("loadfile", path) < 0) return null;
                BitmapSource b = null; int reason; var until = DateTime.UtcNow.AddSeconds(12); bool ended = false;
                while (DateTime.UtcNow < until)
                {
                    int id = m.Wait(0.5, out reason);
                    if (id == Mpv.EndFile) { ended = true; break; }
                    if (id == Mpv.PlaybackRestart) { b = m.Frame(); break; }
                }
                if (!ended)
                {
                    m.CmdWait("stop"); until = DateTime.UtcNow.AddSeconds(3);
                    while (DateTime.UtcNow < until) if (m.Wait(0.2, out reason) == Mpv.EndFile) break;
                }
                return b;
            }
        }
        void Drop() { if (m != null) { m.Dispose(); m = null; } }
        public void Dispose() { lock (gate) { closed = true; if (rest != null) rest.Dispose(); Drop(); } }
    }
}
