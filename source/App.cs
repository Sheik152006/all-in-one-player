// All-in-One Player: start-up, the main window, playback, photos, the library and shortcuts.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("All-in-One Player")]
[assembly: AssemblyProduct("All-in-One Player")]
[assembly: AssemblyDescription("Plays videos and music and shows photos")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace AioPlayer
{
    public static class Program
    {
        public static string DataDir { get { return Environment.GetEnvironmentVariable("AIOPLAYER_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Installer.AppName); } }
        static string PipeName(string dir) { using (var h = SHA1.Create()) return "AioPlayer-" + BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(dir.ToLowerInvariant()))).Replace("-", "").Substring(0, 16); }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr LoadLibrary(string p);
        // Start-up times, written only when AIOPLAYER_TIMING names a file.
        static readonly string timing = Environment.GetEnvironmentVariable("AIOPLAYER_TIMING");
        public static void Mark(string what) { if (timing != null) lock (typeof(Program)) File.AppendAllText(timing, (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0") + "\t" + what + "\r\n"); }

        [STAThread]
        public static int Main(string[] args)
        {
            Mark("main");
            if (args.Contains("--install")) return Installer.Run(true, args.Contains("--quiet"));
            if (args.Contains("--uninstall")) return Installer.Run(false, args.Contains("--quiet"));
            var files = args.Where(a => !a.StartsWith("--")).Select(a => { try { return Site.Link(a) ?? (Web.IsStream(a) ? a : Path.GetFullPath(a)); } catch { return a; } }).ToList();
            // Slow parts of starting run side by side: settings, the playback engine's file, the first photo and the window's design.
            var dir = DataDir; try { Directory.CreateDirectory(dir); System.Runtime.ProfileOptimization.SetProfileRoot(dir); System.Runtime.ProfileOptimization.StartProfile("startup.jit"); } catch { }
            var reading = Task.Run(() => new Store(dir)); bool first; var pipe = PipeName(dir); var one = new Mutex(true, pipe, out first); Application app = null;
            if (first)
            {
                Task.Run(() => LoadLibrary(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "libmpv-2.dll")));
                if (files.Count == 1 && Media.Of(files[0]) == Kind.Photo && File.Exists(files[0])) Shell.Early = new KeyValuePair<string, Task<PhotoData>>(files[0], Task.Run(() => Shell.Decode(files[0])));
                app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.Resources = Shell.LoadTheme(); Mark("design read");
            }
            Store store;
            try { store = reading.Result; } catch (AggregateException ex) { MessageBox.Show("The settings folder could not be opened.\n\n" + ex.InnerException.Message, Installer.AppName); return 1; }
            if (!first && store.S.SingleInstance)
                try
                {
                    Win.AllowSetForegroundWindow(-1);
                    using (var p = new NamedPipeClientStream(".", pipe, PipeDirection.Out)) { p.Connect(3000); using (var w = new StreamWriter(p, new UTF8Encoding(false))) foreach (var f in files) w.WriteLine(f); }
                    return 0;
                }
                catch { }
            app = app ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            // An error in one action is written down and shown, and the player goes on. The same error many times a second is shown only now and then.
            var shownAt = DateTime.MinValue; app.DispatcherUnhandledException += (s, e) => { e.Handled = true; try { store.Log("Error: " + e.Exception); if (e.Exception is OutOfMemoryException) GC.Collect(); if (Shell.Current != null && (DateTime.UtcNow - shownAt).TotalSeconds > 5) { shownAt = DateTime.UtcNow; Shell.Current.Say("Something went wrong: " + e.Exception.Message); } } catch { } };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => store.Log("Stopped by an error: " + e.ExceptionObject); TaskScheduler.UnobservedTaskException += (s, e) => e.SetObserved();
            Shell shell;
            Mark("settings read"); try
            {
                shell = new Shell(store); Mark("window built"); shell.Win.ContentRendered += (s, e) => Mark("window drawn");
                shell.Win.Closed += (s, e) => app.Shutdown(); shell.Win.Show(); Mark("window shown"); shell.Started(files); Mark("engine started");
            }
            catch (Exception ex)
            {
                store.Log("Start failed: " + ex);
                MessageBox.Show("All-in-One Player could not start.\n\n" + (ex is DllNotFoundException ? "Its engine file, libmpv-2.dll, is missing or was blocked by Windows." : ex.Message), Installer.AppName, MessageBoxButton.OK, MessageBoxImage.Error); return 1;
            }
            if (first) new Thread(() => Listen(pipe, shell)) { IsBackground = true }.Start();
            int code = app.Run(); GC.KeepAlive(one); return code;
        }

        static void Listen(string pipe, Shell shell)
        {
            while (true)
                try
                {
                    using (var p = new NamedPipeServerStream(pipe, PipeDirection.In, 1))
                    {
                        p.WaitForConnection(); var l = new List<string>(); string s; using (var r = new StreamReader(p, Encoding.UTF8)) while ((s = r.ReadLine()) != null) l.Add(s);
                        shell.Ui(() => { shell.BringForward(); if (l.Count > 0) shell.Open(l); });
                    }
                }
                catch { Thread.Sleep(500); }
        }
    }

    public class Command { public string Id, Name, Scope, Keys; public Action Run; }   // Scope: any, player, media, photo

    public partial class Shell
    {
        public static Shell Current;
        public readonly Window Win; public readonly Store Store; public Settings S { get { return Store.S; } }
        public Mpv Engine; public readonly VideoHost Host = new VideoHost(); public PhotoView Photo; public ThumbQueue Thumbs;
        public readonly ObservableCollection<Tile> List = new ObservableCollection<Tile>(); public int Index = -1; public Kind Kind = Kind.None;
        public string View = "library"; public bool Full, Slideshow, Paused, Ended; public string Panel = "";
        public volatile object PosBox = 0.0; public double Dur, Speed = 1; public string HwNow = "", LastError = "";
        public List<Dictionary<string, object>> Tracks = new List<Dictionary<string, object>>(); public PhotoData PhotoInfo;
        public readonly List<Command> Commands = new List<Command>();
        readonly Dictionary<string, string> sent = new Dictionary<string, string>();
        readonly DispatcherTimer tick, slide, toast, saver, fold, trim; readonly Random rnd = new Random();
        Window overlay; bool cursorHidden, settingSeek, closing; DateTime moved = DateTime.UtcNow, saved = DateTime.UtcNow, lastSeek; Win.POINT lastPt; WindowState before; int loadId; DispatcherTimer clickWait;

        public T F<T>(string n) where T : class { var o = Win.FindName(n); for (int i = 0; o == null && i < pages.Count; i++) o = pages[i].FindName(n); return o as T; }
        public void Ui(Action a) { Win.Dispatcher.BeginInvoke(a); }
        public double Pos { get { return (double)PosBox; } }
        public string PathNow { get { return Index >= 0 && Index < List.Count ? List[Index].Path : null; } }

        static string Resource(string name) { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (var r = new StreamReader(s)) return r.ReadToEnd().Replace("@ASM@", Assembly.GetExecutingAssembly().GetName().Name); }

        public static ResourceDictionary LoadTheme() { return (ResourceDictionary)XamlReader.Parse(Resource("Theme.xaml")); }

        public Shell(Store store)
        {
            Current = this; Store = store; Lut.Data = store.Dir;
            if (Application.Current != null && !Application.Current.Resources.Contains("Icons")) Application.Current.Resources = LoadTheme();
            ApplyTheme();
            Win = (Window)XamlReader.Parse(Resource("MainWindow.xaml"));
            using (var ic = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")) if (ic != null) Win.Icon = BitmapFrame.Create(ic, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Photo = F<PhotoView>("Photo"); F<Grid>("HostBox").Children.Add(Host);
            Thumbs = new ThumbQueue(store, a => Win.Dispatcher.BeginInvoke(a, DispatcherPriority.Background));
            TilePanel.Shown += o => { var t = o as Tile; if (t != null) Thumbs.Want(t); }; TilePanel.Hidden += o => { var t = o as Tile; if (t != null) Thumbs.Drop(t); };

            tick = Timer(200, Tick); slide = Timer(5000, SlideNext); toast = Timer(1800, () => { toast.Stop(); F<Border>("Toast").Visibility = Visibility.Collapsed; });
            saver = Timer(600, () => { saver.Stop(); Store.SaveSettings(); }); trim = Timer(1500, () => { trim.Stop(); Task.Run(() => Thumbs.Trim()); }); relax = Timer(1500, () => { relax.Stop(); shownSince = 0; Task.Run(() => Memory.Trim()); }); fold = Timer(250, () => { fold.Stop(); ShowTiles(); });
            MakeCommands(); Wire(); BuildLibrary(); BuildSettingsNav();
            RestoreWindow();
            Win.SourceInitialized += (s, e) => { TitleColours(); ((HwndSource)PresentationSource.FromVisual(Win)).AddHook(SystemHook); };
            Win.Closing += (s, e) => { if (Edit != null && (Edit.D.Unsaved || Edit.Saving)) { e.Cancel = true; Edit.Leave(() => { Edit.Close(); Win.Close(); }); return; } Shut(); };
            Win.StateChanged += (s, e) => { if (Win.WindowState == WindowState.Minimized) { relax.Stop(); relax.Start(); } if (Win.WindowState == WindowState.Minimized && S.PauseOnMinimize && Kind == Kind.Video) Engine.Set("pause", true); Hidden(Win.WindowState == WindowState.Minimized); };
        }

        static DispatcherTimer Timer(int ms, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => a(); return t; }
        IntPtr SystemHook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) { if (m == 0x1A && S.Theme == "system") Ui(() => ApplyTheme()); return IntPtr.Zero; }

        public void Started(IList<string> files)
        {
            StartEngine(); tick.Start(); PlansAwake();
            if (files.Count > 0) try { Open(files); } catch (Exception ex) { Store.Log("Opening at start: " + ex); Say("That could not be opened: " + ex.Message); } else { ShowView("library"); GoFolder(StartFolder()); }
            Task.Delay(15000).ContinueWith(_ => { Thumbs.Trim(); Logos.Trim(); });
        }

        void StartEngine()
        {
            var o = new Dictionary<string, string> { {"config","no"},{"terminal","no"},{"load-scripts","no"},{"ytdl","no"},{"osc","no"},{"input-default-bindings","no"},{"input-vo-keyboard","no"},{"input-cursor","no"},{"cursor-autohide","no"},
                {"idle","yes"},{"keep-open","yes"},{"prefetch-playlist","yes"},{"gapless-audio","weak"},{"media-controls","yes"},{"force-window","no"},{"osd-bar","no"},{"osd-font-size","30"},{"osd-duration","1500"},{"audio-display","no"},{"autocreate-playlist","no"},{"wid", Host.Hwnd.ToInt64().ToString()},
                {"image-display-duration","inf"},{"gpu-context","auto"},{"volume", Mpv.N(S.Volume)},{"mute", S.Muted ? "yes" : "no"},{"audio-client-name", Installer.AppName},{"sub-font-provider","auto"},{"subs-fallback","yes"},{"screenshot-png-compression","6"},{"demuxer-max-bytes","32MiB"},{"demuxer-max-back-bytes","8MiB"} };
            var e = S.Engine(); foreach (var x in e) { if (x.Key == "volume-max") continue; o[x.Key] = x.Value; sent[x.Key] = x.Value; }
            o["volume-max"] = e["volume-max"]; sent["volume-max"] = e["volume-max"];
            Engine = new Mpv(o); Speed = chosen = S.Speed;
            foreach (var p in new[] { "time-pos", "duration", "speed", "volume" }) Engine.Observe(p, 5);
            foreach (var p in new[] { "pause", "mute", "eof-reached" }) Engine.Observe(p, 3);
            Engine.Observe("track-list", 6); Engine.Observe("chapter-list", 6); Engine.Observe("hwdec-current", 1); Engine.Observe("width", 5); Engine.Observe("container-fps", 5); Engine.Observe("osd-width", 5); Engine.Observe("media-title", 1); Engine.Observe("metadata", 6);
            Engine.Changed += (n, v) => { if (n == "time-pos") { if (v != null) PosBox = v; } else Ui(() => PropertyChanged(n, v)); };
            Engine.Got += (id, reason, err) => Ui(() => EngineEvent(id, reason, err)); BindKeys(); Engine.StartLoop();
        }

        // Large videos: which filters are worth their time. Shrinking to half the size in one step already averages every four points.
        double wide, across, rate; void Fit() { bool l = wide > 2100, q = rate > 45 || across > 0 && wide > across * 1.9 && wide < across * 2.05; if (l == Settings.Large && q == Settings.Quick) return; Settings.Large = l; Settings.Quick = q; Push(); }
        // Sends only settings that differ from what the engine already has.
        public void Push()
        {
            if (Engine == null) return;
            foreach (var x in S.Engine()) { string old; if (sent.TryGetValue(x.Key, out old) && old == x.Value) continue; sent[x.Key] = x.Value; Engine.Set(x.Key, x.Value); }
        }
        public void SettingChanged()
        {
            Push(); Win.Topmost = S.OnTop; F<Slider>("Vol").Maximum = S.VolumeMax; Photo.EnlargeSmall = S.EnlargeSmall; Photo.WheelMode = S.Wheel; slide.Interval = TimeSpan.FromSeconds(Math.Max(1, S.SlideSeconds));
            if (Photo.FitMode && Kind == Kind.Photo) Photo.Fit(); StageColour(); TileSize(); RepeatLabel(); SaveSoon(); ShowTips();
        }
        public void SaveSoon() { saver.Stop(); saver.Start(); }

        void Shut()
        {
            if (closing) return; closing = true;
            // Each step on its own, so that one that fails cannot keep the settings from being saved or the engine from being closed.
            Action<Action> step = a => { try { a(); } catch (Exception ex) { Store.Log("Closing: " + ex); } };
            step(() => { tick.Stop(); slide.Stop(); saver.Stop(); KeepAwake(false); }); step(TvClose); step(() => { if (Pip) SetPip(false); }); step(() => { if (Full) SetFull(false); }); step(SavePosition); step(RememberWindow); step(Store.SaveSettings); step(Store.SaveHistory); step(WriteRadio);
            Task.Run(() => { Thumbs.Close(); Photos.Close(); Look.Close(); }); step(() => Host.Visibility = Visibility.Hidden); foreach (var tb in tubes.Values.ToList()) step(tb.Dispose); step(() => { if (Noise != null) Noise.Stop(); }); step(() => { if (Dj != null) { WriteMarks(); Dj.Dispose(); } }); step(Music.Close); var e = Engine; Engine = null; if (e == null) return;
            // The engine's video window belongs to this window, so messages must keep flowing while it closes.
            var frame = new DispatcherFrame(); var t = new Thread(() => { try { e.Dispose(); } catch { } frame.Continue = false; }) { IsBackground = true }; t.Start();
            var limit = Timer(4000, () => frame.Continue = false); limit.Start(); Dispatcher.PushFrame(frame); limit.Stop();
        }

        void RestoreWindow()
        {
            var w = S.Window; if (S.RememberWindow && w != null && w.Length == 4 && w[2] >= 400 && w[3] >= 300)
            {
                double vx = SystemParameters.VirtualScreenLeft, vy = SystemParameters.VirtualScreenTop;
                if (w[0] + 100 > vx && w[0] + 200 < vx + SystemParameters.VirtualScreenWidth && w[1] >= vy && w[1] + 100 < vy + SystemParameters.VirtualScreenHeight) { Win.WindowStartupLocation = WindowStartupLocation.Manual; Win.Left = w[0]; Win.Top = w[1]; }
                Win.Width = w[2]; Win.Height = w[3]; if (S.Maximized) Win.WindowState = WindowState.Maximized;
            }
            Win.Topmost = S.OnTop;
        }
        void RememberWindow() { if (Pip) return; var r = Win.RestoreBounds; if (!r.IsEmpty) S.Window = new[] { r.Left, r.Top, r.Width, r.Height }; S.Maximized = Win.WindowState == WindowState.Maximized; }
        public void BringForward() { if (Win.WindowState == WindowState.Minimized) Win.WindowState = WindowState.Normal; Win.Activate(); AioPlayer.Win.SetForegroundWindow(new WindowInteropHelper(Win).Handle); }

        // ---------- theme ----------
        public static readonly Dictionary<string, string[]> Accents = new Dictionary<string, string[]> {   // fill, text on dark, text on light
            {"Amber", new[]{"#F2A93B","#F6BC63","#8A5600"}}, {"Coral", new[]{"#F47C64","#F89A87","#A8371F"}}, {"Teal", new[]{"#35BFA9","#5CD3C0","#0B6B5D"}}, {"Sky", new[]{"#58AEEF","#83C4F5","#175F96"}}, {"Rose", new[]{"#EC7FA9","#F29CBE","#A02E60"}}, {"Lime", new[]{"#A6CC4B","#BBDB73","#516E0C"}} };
        public bool Dark { get { if (S.Theme != "system") return S.Theme == "dark"; try { return (int)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) == 0; } catch { return true; } } }
        public static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        public void ApplyTheme()
        {
            var r = Application.Current.Resources; Action<string, string> set = (k, v) => { var b = new SolidColorBrush(C(v)); b.Freeze(); r[k] = b; };
            string[] a; if (!Accents.TryGetValue(S.Accent, out a)) a = Accents["Amber"];
            string[] keys = { "Bg", "Panel", "Raised", "Field", "Hover", "Line", "Track", "Text", "Muted" };
            string[] v1 = Dark ? new[] { "#17191C", "#1E2125", "#292D32", "#15171A", "#343940", "#343940", "#4A515A", "#ECEEF0", "#A3ABB4" } : new[] { "#F4F5F7", "#FFFFFF", "#FFFFFF", "#FFFFFF", "#E7E9ED", "#D7DBE0", "#B9C0C8", "#1B1E22", "#5A636E" };
            for (int i = 0; i < keys.Length; i++) set(keys[i], v1[i]);
            set("Accent", a[0]); set("OnAccent", "#17191C"); set("AccentText", Dark ? a[1] : a[2]); set("Soft", (Dark ? "#33" : "#40") + a[0].Substring(1));
            r["TileW"] = r["TileW"] ?? 180.0; r["TileH"] = r["TileH"] ?? 170.0; StageColour(); if (Win != null) TitleColours(); foreach (var tb in tubes.Values) tb.Theme(); if (Tuner != null) Tuner.InvalidateVisual();
        }
        void StageColour()
        {
            var r = Application.Current.Resources; string c = Dark ? "#0F1012" : "#E9EBEE"; if (Kind == Kind.Photo && S.PhotoBack == "black" || Kind == Kind.Video) c = "#000000"; if (Kind == Kind.Photo && S.PhotoBack == "white") c = "#FFFFFF";
            r["Stage"] = new SolidColorBrush(C(c));
        }
        void TitleColours()
        {
            var h = new WindowInteropHelper(Win).Handle; if (h == IntPtr.Zero) return; int d = Dark ? 1 : 0; AioPlayer.Win.DwmSetWindowAttribute(h, 20, ref d, 4);
            var c = C(Dark ? "#1E2125" : "#FFFFFF"); int cr = c.R | c.G << 8 | c.B << 16; AioPlayer.Win.DwmSetWindowAttribute(h, 35, ref cr, 4);
        }

        // ---------- engine events ----------
        void PropertyChanged(string n, object v)
        {
            if (closing) return;
            switch (n)
            {
                case "duration": Dur = v == null ? 0 : (double)v; if (v != null) VideoLength(); break;
                case "chapter-list": Chapters(v); break;
                case "speed": if (v != null) { Speed = (double)v; F<Button>("BtnSpeed").Content = Speed.ToString("0.##") + "x"; } break;
                case "volume": if (v != null) { S.Volume = (double)v; settingSeek = true; try { F<Slider>("Vol").Value = S.Volume; } finally { settingSeek = false; } VolLabel(); } break;
                case "mute": if (v != null) { S.Muted = (bool)v; VolLabel(); } break;
                case "pause": Paused = v != null && (bool)v; if (!Paused && Kind != Kind.Photo && M) { SitesQuiet(); DjQuiet(); } PlayGlyph(); TaskbarShow(); PipLabels(); break;
                case "eof-reached": if (v != null && (bool)v && (Kind == Kind.Video || Kind == Kind.Audio)) MediaEnded(); break;
                case "width": case "osd-width": case "container-fps": if (v is double) { if (n == "width") wide = (double)v; else if (n == "osd-width") across = (double)v; else rate = (double)v; Fit(); } break;
                case "hwdec-current": HwNow = v as string ?? ""; break;
                case "track-list": Tracks = v == null ? new List<Dictionary<string, object>>() : ((List<object>)v).Cast<Dictionary<string, object>>().ToList(); LiveKind(); break;
                case "media-title": case "metadata": if (n == "metadata") meta = v as Dictionary<string, object>; if (Kind == Kind.Audio) AudioLabels(); if (n == "metadata") SongTags(); break;
            }
        }
        Dictionary<string, object> meta;
        string Tag(string k) { if (meta != null) foreach (var x in meta) if (string.Equals(x.Key, k, StringComparison.OrdinalIgnoreCase)) return x.Value as string; return null; }
        void AudioLabels()
        {
            if (PathNow == null) return; if (LiveNow != null) { F<TextBlock>("AudioTitle").Text = LiveNow.Name; var on = Tag("icy-title"); F<TextBlock>("AudioArtist").Text = string.IsNullOrWhiteSpace(on) || on.Trim() == "-" ? LiveNow.Note ?? "" : on.Trim(); NowStrip(); PipLabels(); return; }
            F<TextBlock>("AudioTitle").Text = Tag("title") ?? Path.GetFileNameWithoutExtension(PathNow);
            F<TextBlock>("AudioArtist").Text = string.Join("  ·  ", new[] { Tag("artist"), Tag("album") }.Where(x => !string.IsNullOrEmpty(x))); NowStrip(); PipLabels();
        }
        void EngineEvent(int id, int reason, int err)
        {
            if (closing) return;
            if (id == Mpv.EndFile && reason == 4 && lined >= 0) { int bad = lined; lined = -1; barStep = true; PlayAt(bad, true); return; }   // the song lined up next cannot be played: show why
            if (id == Mpv.EndFile && reason == 4 && LiveNow != null) { LastError = Mpv.ErrorText(err); if (NextOnAir() || Retry()) return; Trouble(LiveNow.Tv ? "This channel is not available" : "This station is not available", "It did not answer, or it uses a kind of stream the player does not know. It may be off the air, or closed to other countries."); return; }
            if (id == Mpv.VideoReconfig && Pip) PipShape();
            if (id == Mpv.EndFile && reason == 4 && (Kind == Kind.Video || Kind == Kind.Audio)) { LastError = Mpv.ErrorText(err); Trouble("This file could not be played", "The engine reported: " + LastError + ". The file may be damaged, still copying, or in a format it does not know."); }
            if (id == Mpv.FileLoaded) { TookOver(); if (LiveNow != null) { StationStarted(LiveNow); LiveKind(); } if (Panel == "info") ShowInfo(); if (Panel == "adjust") Later(200, loadId, BuildAdjust); }
            if (id == Mpv.PlaybackRestart) Ended = false;
        }
        void Trouble(string t, string d) { Host.Visibility = Visibility.Hidden; F<Grid>("AudioPane").Visibility = Visibility.Collapsed; F<TextBlock>("ProblemTitle").Text = t; F<TextBlock>("ProblemText").Text = d; F<Border>("Problem").Visibility = Visibility.Visible; Paused = true; PlayGlyph(); if (Slideshow) { slide.Stop(); slide.Start(); } }

        void MediaEnded()
        {
            barStep = true; try { AfterEnd(); } finally { barStep = false; }
        }
        bool barStep;   // the next file was reached by itself or from the bar, not chosen by opening it
        void AfterEnd()
        {
            Ended = true; SavePosition(); if (LiveNow != null) { if (!Retry()) Trouble("The stream ended", "The station stopped sending. Try it again later."); return; } if (sleepEnd) { sleepEnd = false; Say("The sleep timer stopped playback"); return; } if (S.OnEnd == "one") return;
            int n = Slideshow ? Step(1, false, S.SlideLoop) : S.OnEnd == "stop" ? -1 : Step(1, true, S.OnEnd == "all");
            if (n >= 0 && View != "player" && List[n].Kind != Kind.Audio) return;   // do not pull the user out of the library or settings
            if (n >= 0 && (n != Index || S.OnEnd == "all")) PlayAt(n, true); else if (Slideshow) StopSlides();
        }

        // ---------- opening ----------
        // ---------- photo editor ----------
        public Editor Edit;
        public void EditPhoto()
        {
            if (Edit != null || Kind != Kind.Photo || PhotoInfo == null || PhotoInfo.Image == null) return; StopSlides(); if (Full) SetFull(false); Mouse.OverrideCursor = Cursors.Wait;
            try { bool psd = PathNow != null && PathNow.EndsWith(".psd", StringComparison.OrdinalIgnoreCase); var d = psd || PhotoInfo.Reduced ? Doc.Open(PathNow) : Doc.From(PhotoInfo.Image, PathNow); if (Photo.Flip) d.Flip(true); if (Photo.Angle != 0) d.Turn(Photo.Angle); ShowEditor(d, PhotoInfo.Image); if (d.Note != null) Edit.Note(d.Note); } catch (Exception ex) { Store.Log("Editor: " + ex); Say("The photo could not be opened for editing: " + ex.Message); } finally { Mouse.OverrideCursor = null; }
        }
        void ShowEditor(Doc d, BitmapSource original) { Engine.Set("pause", true); var slot = F<Grid>("EditSlot"); slot.Children.Clear(); Edit = new Editor(this, d, original); slot.Children.Add(Edit); slot.Visibility = Visibility.Visible; near.Clear(); }
        // Goes back to the viewer, at the saved copy if there is one.
        public void EditorClosed(string saved)
        {
            var slot = F<Grid>("EditSlot"); slot.Children.Clear(); slot.Visibility = Visibility.Collapsed; Edit = null; ShowView(View); Task.Run(() => Memory.Trim());
            if (saved == null || closing || !File.Exists(saved) || Media.Of(saved) != Kind.Photo || Kind != Kind.Photo && Kind != Kind.None) return; int at = -1; near.Clear(); for (int i = 0; i < List.Count; i++) if (string.Equals(List[i].Path, saved, StringComparison.OrdinalIgnoreCase)) at = i; if (at < 0) { at = Math.Min(List.Count, Index + 1); List.Insert(at, new Tile { Path = saved, Name = Path.GetFileName(saved), Kind = Kind.Photo }); } PlayAt(at, false); Say("Showing the saved copy");
        }
        public void Open(IList<string> paths)
        {
            // Names that Windows does not allow would stop every question about the file with an error.
            var good = paths.Where(p => !string.IsNullOrEmpty(p) && (p.IndexOfAny(Path.GetInvalidPathChars()) < 0 || Web.IsStream(p) || Site.Link(p) != null)).ToList(); if (good.Count == 0 && paths.Count > 0) { Say("That file was not found"); return; } paths = good;
            if (Edit != null) { if (paths.Count > 0) Edit.Leave(() => { Edit.Close(); Open(paths); }); return; }
            if (paths.Count == 1 && Site.Link(paths[0]) != null) { OpenTube(Site.Link(paths[0])); return; } if (paths.Count == 1 && Web.IsStream(paths[0])) { OpenStream(paths[0]); return; }
            if (paths.Count == 1 && Media.Lists.Contains(Path.GetExtension(paths[0])) && File.Exists(paths[0]) && Media.ReadList(paths[0]).Count == 0) { AddTv(paths[0]); return; }   // a list of channels
            if (paths.Count == 1 && paths[0].EndsWith(".aioedit", StringComparison.OrdinalIgnoreCase)) { try { ShowEditor(Doc.Open(paths[0]), null); } catch (Exception ex) { Store.Log("Project: " + ex); Say("This project could not be opened: " + ex.Message); } return; }
            if (paths.Count == 1 && Directory.Exists(paths[0])) { ShowView("library"); GoFolder(paths[0]); return; }
            if (paths.Count == 1 && Media.Of(paths[0]) == Kind.Subtitle) { if (Kind == Kind.Video) { Engine.Cmd("sub-add", paths[0], "select"); S.SubShow = true; SettingChanged(); Say("Subtitles added: " + Path.GetFileName(paths[0])); } else Say("Open a video first, then add subtitles"); return; }
            var l = new List<string>(); int missing = 0;
            foreach (var p in paths)
                try
                {
                    if (Directory.Exists(p)) l.AddRange(Media.InFolder(p)); else if (!File.Exists(p)) missing++; else if (Media.Lists.Contains(Path.GetExtension(p))) l.AddRange(Media.ReadList(p));
                    else l.Add(p);
                }
                catch { missing++; }
            if (l.Count == 0) { Say(missing > 0 ? "That file was not found" : "Nothing playable there"); return; }
            if (l.Count == 1 && S.FolderPlaylist)
            {
                var sib = Media.InFolder(Path.GetDirectoryName(l[0])); int at = sib.FindIndex(x => string.Equals(x, l[0], StringComparison.OrdinalIgnoreCase)); if (at >= 0) { SetList(sib, at); return; }
            }
            SetList(l, 0);
        }
        public void SetList(IList<string> l, int at)
        {
            SavePosition(); Index = -1; List.Clear(); foreach (var p in l) { var k = Media.Of(p); List.Add(new Tile { Path = p, Name = NameOf(p, k) ?? Path.GetFileName(p), Kind = k == Kind.None ? Kind.Video : k }); }
            history.Clear(); PlayAt(at, false);
        }
        readonly List<int> history = new List<int>();

        // The next index, or -1 at the end. mediaOnly skips photos, for moving on by itself after a video or song.
        int Step(int dir, bool mediaOnly, bool wrap)
        {
            if (List.Count == 0) return -1; Func<int, bool> ok = i => !mediaOnly || List[i].Kind != Kind.Photo;
            if (S.Shuffle && dir > 0) { var been = new HashSet<int>(history); var c = Enumerable.Range(0, List.Count).Where(i => ok(i) && i != Index && !been.Contains(i)).ToList(); if (c.Count == 0 && wrap) { history.Clear(); c = Enumerable.Range(0, List.Count).Where(i => ok(i) && i != Index).ToList(); } return c.Count == 0 ? (wrap ? Index : -1) : c[rnd.Next(c.Count)]; }
            if (S.Shuffle && dir < 0 && history.Count > 1) { history.RemoveAt(history.Count - 1); int p = history[history.Count - 1]; history.RemoveAt(history.Count - 1); if (p < List.Count) return p; }
            for (int n = 1; n <= List.Count; n++) { int i = Index + dir * n; if (i < 0 || i >= List.Count) { if (!wrap) return -1; i = ((i % List.Count) + List.Count) % List.Count; } if (ok(i)) return i; }
            return -1;
        }
        public void Go(int dir) { int n = Step(dir, false, Kind == Kind.Photo && S.SlideLoop || S.OnEnd == "all"); if (n < 0) Say(dir > 0 ? "This is the last file" : "This is the first file"); else { barStep = true; PlayAt(n, Slideshow); } }

        public void PlayAt(int i, bool keepSlides)
        {
            if (i < 0 || i >= List.Count) return; if (!joined) { SavePosition(); lined = -1; } if (!keepSlides) StopSlides();
            Index = i; history.Add(i); if (history.Count > 5000) history.RemoveAt(0); var t = List[i]; int id = ++loadId; Ended = false; LastError = ""; if (!joined) { PosBox = 0.0; Dur = 0; meta = null; tries = 0; } hiddenVid = null; PhotoInfo = null; NewVideo();
            bool wasAudio = Kind == Kind.Audio && barStep; barStep = false; Kind = t.Kind; F<Border>("Problem").Visibility = Visibility.Collapsed; if (View == "player" || Kind != Kind.Audio || !wasAudio && !stay) ShowView("player"); Win.Title = t.Name + " - " + Installer.AppName; if (View == "player") F<TextBlock>("TitleText").Text = t.Name;
            var pl = F<ListBox>("Playlist"); pl.SelectedIndex = i; pl.ScrollIntoView(t); StageColour(); Seen h; Store.History.TryGetValue(t.Path, out h);
            if (Kind == Kind.Photo) LoadPhoto(t, id);
            else LoadMedia(t, h, id, false);
            Layout(); if (Panel == "info") ShowInfo(); if (Panel == "adjust") BuildAdjust(); if (Kind != Kind.Audio) { lyric = null; MarkSong(); NowStrip(); } if (t.Live == null) MarkStation(); if (Pip) { if (Kind == Kind.Photo) SetPip(false); else { PipLabels(); PipShape(); } } if (Win.WindowState == WindowState.Minimized) Hidden(true);
        }

        void LoadMedia(Tile t, Seen h, int id, bool animation)
        {
            slide.Stop(); Photo.Show(null, false); near.Clear(); Finished(); var o = new List<string>(); double at = 0;
            if (!animation && S.Resume && h != null && h.Pos > 5 && h.Dur > 0 && h.Pos < h.Dur * 0.95 && (Kind != Kind.Audio || h.Dur >= 1200)) at = h.Pos;   // songs start at the beginning; long recordings go on
            o.Add("start=" + (at > 0 ? Mpv.N(at) : "none"));   // "0" would still seek, which some recordings cannot do
            if (animation) o.Add("loop-file=inf"); o.Add("speed=" + Mpv.N(animation ? 1 : chosen)); o.Add("vid=auto"); o.Add("sid=auto"); o.Add("aid=auto");   // choices such as "Off" belong to one file
            if (RecFile != null && !joined) RecStop(false); LiveFrom = LiveTo = 0; if (t.Live != null) { LiveOptions(t.Live, o); if (t.Live.Tv && !t.Live.Past && Rewind) o.Add("cache-on-disk=yes"); } if (!joined) { Engine.Cmd("loadfile", t.Path, "replace", "-1", string.Join(",", o)); Engine.Set("pause", false); }
            if (t.Live == null) Store.History[t.Path] = new Seen { Pos = at, Dur = h == null ? 0 : h.Dur, When = DateTime.UtcNow };
            if (at > 0) { var m = "Resuming at " + Media.Time(at) + ". Press " + KeyText("restart") + " to start over"; Later(500, id, () => Say(m)); }
            if (Kind == Kind.Audio)
            {
                F<Image>("Cover").Source = null; F<TextBlock>("CoverGlyph").Visibility = Visibility.Visible; AudioLabels(); SongStarted(t.Path); if (t.Live != null) return;
                Task.Run(() => Photos.Cover(t.Path)).ContinueWith(x => { if (x.Result != null) Ui(() => { if (id == loadId) { F<Image>("Cover").Source = x.Result; F<TextBlock>("CoverGlyph").Visibility = Visibility.Collapsed; NowStrip(); } }); });
            }
        }
        void Later(int ms, int id, Action a) { DispatcherTimer t = null; t = Timer(ms, () => { t.Stop(); if (id == loadId && !closing) a(); }); t.Start(); }

        // The photos on both sides stay ready, so moving either way is immediate. With little free memory only the shown photo is kept.
        public static KeyValuePair<string, Task<PhotoData>> Early; readonly Dictionary<string, Task<PhotoData>> near = new Dictionary<string, Task<PhotoData>>(StringComparer.OrdinalIgnoreCase);
        void Neighbours(int id)
        {
            var want = new List<string>(); if (PathNow != null) want.Add(PathNow); if (Kind == Kind.Photo && Memory.Free > 1200L << 20) foreach (int i in S.Shuffle ? new[] { Index - 1 } : new[] { Index + 1, Index - 1 }) if (i >= 0 && i < List.Count && List[i].Kind == Kind.Photo) want.Add(List[i].Path);
            foreach (var k in near.Keys.Where(k => !want.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList()) near.Remove(k);
            var next = want.FirstOrDefault(k => !near.ContainsKey(k)); if (next != null) (near[next] = Task.Run(() => Decode(next))).ContinueWith(t => { var x = t.Exception; Ui(() => { if (id == loadId && !closing) Neighbours(id); }); });
        }
        // Photos live outside .NET's own memory, so .NET has to be told when they are finished with.
        readonly DispatcherTimer relax; int shownSince;
        void Finished() { if (++shownSince >= 6) { shownSince = 0; Task.Run(() => GC.Collect(2, GCCollectionMode.Forced, false)); } relax.Stop(); relax.Start(); }
        void LoadPhoto(Tile t, int id)
        {
            slide.Stop(); Engine.Cmd("stop"); Paused = false; Store.History[t.Path] = new Seen { When = DateTime.UtcNow };
            if (Early.Key == t.Path) near[t.Path] = Early.Value; Early = new KeyValuePair<string, Task<PhotoData>>(); Task<PhotoData> job; if (!near.TryGetValue(t.Path, out job) || job.IsFaulted) near[t.Path] = job = Task.Run(() => Decode(t.Path));
            job.ContinueWith(j => Ui(() =>
            {
                if (id != loadId || closing) return;
                if (j.IsFaulted) { near.Remove(t.Path); Photo.Show(null, false); LastError = j.Exception.InnerException.Message; Store.Log("Photo " + Path.GetExtension(t.Path) + ": " + LastError); Trouble("This photo could not be opened", LastError); return; }
                PhotoInfo = j.Result; if (PhotoInfo.Image == null) { Kind = Kind.Video; StageColour(); LoadMedia(t, null, id, true); Layout(); return; }   // animated picture
                Photo.Show(PhotoInfo.Image, S.PhotoStart == "actual"); Program.Mark("photo shown"); Layout(); if (Panel == "info") ShowInfo(); if (Slideshow) { slide.Stop(); slide.Start(); }
                Neighbours(id); Finished();
            }));
        }
        public static PhotoData Decode(string p)
        {
            var e = Path.GetExtension(p).ToLowerInvariant();
            if ((e == ".gif" || e == ".webp" || e == ".png" || e == ".apng" || e == ".avif") && Animated(p, e)) return new PhotoData();
            return Photos.Load(p, false);
        }
        static bool Animated(string p, string e)
        {
            if (e == ".gif") return Photos.FrameCount(p) > 1;
            var b = new byte[4096]; int n; using (var s = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) n = s.Read(b, 0, b.Length); var x = Encoding.ASCII.GetString(b, 0, n);
            return e == ".webp" ? x.Contains("ANIM") : e == ".avif" ? x.Length > 12 && x.Substring(8, Math.Min(n - 8, 24)).Contains("avis") : x.Contains("acTL");
        }

        public void SavePosition()
        {
            if (Index < 0 || Engine == null || Kind != Kind.Video && Kind != Kind.Audio || PathNow == null || Dur <= 0 || LiveNow != null) return;
            Store.History[PathNow] = new Seen { Pos = Ended ? 0 : Pos, Dur = Dur, When = DateTime.UtcNow };
        }

        // ---------- views ----------
        public void ShowView(string v)
        {
            if (v != "player" && Pip) SetPip(false); if (v != "player" && Full) SetFull(false); if (View == "dj" && v != "dj") LeaveDj(); if (v != "youtube" && View == "youtube" && Cur != null) { Cur.Leave(); TubeFullScreen(false); } if (v != "player" && v != "settings" && View == "player" && Kind == Kind.Video && !Paused) Engine.Set("pause", true); if (v != "player") { StopSlides(); relax.Stop(); relax.Start(); }
            View = v; F<Grid>("Player").Visibility = v == "player" ? Visibility.Visible : Visibility.Hidden; F<Grid>("Library").Visibility = v == "library" ? Visibility.Visible : Visibility.Collapsed; F<Grid>("SettingsView").Visibility = v == "settings" ? Visibility.Visible : Visibility.Collapsed;
            F<Grid>("TubeView").Visibility = v == "youtube" ? Visibility.Visible : Visibility.Hidden; if (v == "youtube") { F<TextBlock>("TitleText").Text = Site.Named(TubeSite).Name; EnterTube(); } if (v == "settings") ShowSettings(section); if (v == "library") F<TextBlock>("TitleText").Text = "Library"; if (v == "settings") F<TextBlock>("TitleText").Text = "Settings"; if (v == "player" && PathNow != null) F<TextBlock>("TitleText").Text = List[Index].Name;
            F<Grid>("MusicView").Visibility = Vis(v == "music"); F<Grid>("RadioView").Visibility = Vis(v == "radio"); F<Grid>("DjView").Visibility = Vis(v == "dj"); if (v == "music") { F<TextBlock>("TitleText").Text = "Music"; EnterMusic(); } if (v == "radio") { F<TextBlock>("TitleText").Text = "Radio and TV"; EnterRadio(); } if (v == "dj") { F<TextBlock>("TitleText").Text = "DJ"; EnterDj(); }
            Layout(); FocusContent();
        }
        bool Browsing { get { return View == "music" || View == "radio"; } }   // pages where music goes on below
        void FocusContent() { if (Edit != null) { if (!Edit.CardOpen) Edit.View.Focus(); return; } if (View == "youtube") { if (Cur != null) Cur.Focus(); return; } if (View == "library") { var l = F<ListBox>("Tiles"); if (!l.IsKeyboardFocusWithin) l.Focus(); } else if (Browsing) { if (!F<Grid>(View == "music" ? "MusicView" : "RadioView").IsKeyboardFocusWithin) F<Grid>("Root").Focus(); } else F<Grid>("Root").Focus(); }

        static Visibility Vis(bool b) { return b ? Visibility.Visible : Visibility.Collapsed; }
        public void Layout()
        {
            bool p = View == "player", photo = Kind == Kind.Photo, any = Kind != Kind.None, bad = F<Border>("Problem").Visibility == Visibility.Visible;
            Host.Visibility = p && Kind == Kind.Video && !bad ? Visibility.Visible : Visibility.Hidden; Photo.Visibility = Vis(photo && !bad); F<Grid>("AudioPane").Visibility = Vis(Kind == Kind.Audio && !bad);
            F<Border>("TopBar").Visibility = Vis(!Full && !TubeFull && !Pip); F<FrameworkElement>("TubeTools").Visibility = Vis(!TubeFull); F<Border>("Side").Visibility = Vis((p || Browsing && M) && Panel != "" && !Full && !Pip); F<Border>("BarSlot").Visibility = Vis(!Full && !Pip && any && (p || Kind != Kind.Photo && (View == "library" || Browsing))); PipAudio(); NowStrip();
            F<Button>("BtnBackToMedia").Visibility = Vis(!p && any); foreach (var n in new[] { "TglPlaylist", "TglAdjust", "TglInfo" }) F<ToggleButton>(n).Visibility = Vis(p || Browsing && M); F<FrameworkElement>("BtnQueueSave").Visibility = Vis(Kind == Kind.Audio && LiveNow == null); F<Button>("BtnPip").Visibility = Vis(p); F<Button>("BtnRec").Visibility = Vis(LiveNow != null); F<Slider>("Seek").IsEnabled = LiveNow == null || Dur > 0 || CanWind;
            foreach (var n in new[] { "VolRow", "MediaMid", "MediaRight", "SeekRow" }) F<FrameworkElement>(n).Visibility = Vis(!photo); foreach (var n in new[] { "PhotoMid", "PhotoRight", "PhotoCount" }) F<FrameworkElement>(n).Visibility = Vis(photo);
            foreach (var n in new[] { "BtnFrameBack", "BtnFrameFwd", "BtnSubs", "BtnShot" }) F<Button>(n).Visibility = Vis(Kind == Kind.Video);
            F<TextBlock>("PhotoCount").Text = Index >= 0 ? (Index + 1) + " of " + List.Count : ""; SceneLayout(); PlayGlyph();
        }
        void PlayGlyph() { F<Button>("BtnPlay").Content = Paused || Kind == Kind.None ? "\uE768" : "\uE769"; F<Button>("BtnSlide").Content = Slideshow ? "\uE769" : "\uE768"; KeepAwake(Slideshow); }
        void KeepAwake(bool on) { AioPlayer.Win.SetThreadExecutionState(on ? 0x80000003 : 0x80000000); }

        public void Say(string s)
        {
            if (closing) return;
            if (View == "player" && Kind == Kind.Video && Host.Visibility == Visibility.Visible) { Engine.Cmd("show-text", s.Replace("$", "$$"), "1800"); return; }
            F<TextBlock>("ToastText").Text = s; F<Border>("Toast").Visibility = Visibility.Visible; toast.Stop(); toast.Start();
        }

        int ticks;
        void Tick()
        {
            SleepTick(); LineUp(); if (++ticks % 5 == 0) TaskbarShow(); if (ticks % 50 == 0) LiveGuard(); if (Win.WindowState == WindowState.Minimized) { if (M && (DateTime.UtcNow - saved).TotalSeconds > 60 && !Paused) { saved = DateTime.UtcNow; SavePosition(); Store.SaveHistory(); } return; }
            if (Pip) { PipTick(); return; }
            if (Kind == Kind.Video || Kind == Kind.Audio)
            {
                var s = F<Slider>("Seek"); if (!s.IsMouseCaptured) { bool wind = CanWind; if (LiveNow != null && !LiveNow.Past) LiveTick(); settingSeek = true; try { if (s.Minimum != (wind ? LiveFrom : 0)) s.Minimum = wind ? LiveFrom : 0; s.Maximum = wind ? Math.Max(LiveFrom + 0.1, Math.Max(LiveTo, Pos)) : Math.Max(0.1, Dur); s.Value = Pos; } finally { settingSeek = false; } if (LiveNow != null) s.IsEnabled = Dur > 0 || wind; F<TextBlock>("TimeNow").Text = wind && Behind > 12 ? "\u2212" + Media.Time(Behind) : Media.Time(Pos); } F<TextBlock>("TimeAll").Text = LiveNow != null && !(LiveNow.Past && Dur > 0) ? "Live" : Media.Time(Dur); FollowLyrics();
                if ((DateTime.UtcNow - saved).TotalSeconds > 15 && !Paused) { saved = DateTime.UtcNow; SavePosition(); Store.SaveHistory(); }
                MarkScene();
            }
            if (!Full) return;
            Win.POINT p; AioPlayer.Win.GetCursorPos(out p); if (Math.Abs(p.X - lastPt.X) + Math.Abs(p.Y - lastPt.Y) > 3) { moved = DateTime.UtcNow; lastPt = p; }
            bool show = (DateTime.UtcNow - moved).TotalSeconds < 2.5 || MenuNow != null || overlay != null && overlay.IsMouseOver; ShowOverlay(show);
        }
        void ShowOverlay(bool show)
        {
            if (overlay == null) return; if (show && !overlay.IsVisible) overlay.Show(); if (!show && overlay.IsVisible) { HidePeek(); overlay.Hide(); }
            if (show == cursorHidden) { cursorHidden = !show; AioPlayer.Win.ShowCursor(show); }
        }
        public bool OverlayShown { get { return overlay != null && overlay.IsVisible; } }

        public void SetFull(bool on)
        {
            if (on == Full || on && View != "player") return; if (on && Pip) SetPip(false); Full = on; var bar = F<Border>("Bar"); var slot = F<Border>("BarSlot");
            if (on)
            {
                before = Win.WindowState; RememberWindow(); if (Win.WindowState == WindowState.Maximized) Win.WindowState = WindowState.Normal;
                Win.WindowStyle = WindowStyle.None; Win.ResizeMode = ResizeMode.NoResize; Win.WindowState = WindowState.Maximized; slot.Child = null;
                overlay = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Owner = Win, SizeToContent = SizeToContent.Height, Content = bar, FontFamily = Win.FontFamily, FontSize = Win.FontSize, Title = "Playback controls" };
                overlay.SetResourceReference(Control.BackgroundProperty, "Panel"); overlay.PreviewKeyDown += OnKey; overlay.Width = Win.ActualWidth; Layout(); Win.UpdateLayout(); overlay.Show(); PlaceOverlay(); overlay.SizeChanged += (s, e) => PlaceOverlay(); moved = DateTime.UtcNow; AioPlayer.Win.GetCursorPos(out lastPt);
            }
            else
            {
                ShowOverlay(true); overlay.Content = null; overlay.Close(); overlay = null; slot.Child = bar; Win.WindowState = WindowState.Normal; Win.ResizeMode = ResizeMode.CanResize; Win.WindowStyle = WindowStyle.SingleBorderWindow; Win.WindowState = before; Layout();
            }
            F<Button>("BtnFull").Content = F<Button>("BtnPFull").Content = on ? "\uE73F" : "\uE740"; if (!closing) { Win.Activate(); FocusContent(); }
        }
        void PlaceOverlay()
        {
            if (overlay == null) return; var src = PresentationSource.FromVisual(Win); if (src == null) return; var tl = src.CompositionTarget.TransformFromDevice.Transform(Win.PointToScreen(new Point(0, 0)));
            overlay.Left = tl.X; overlay.Width = Win.ActualWidth; overlay.Top = tl.Y + ((FrameworkElement)Win.Content).ActualHeight - overlay.ActualHeight;
        }

        // ---------- slideshow ----------
        public void ToggleSlides() { if (Slideshow) { StopSlides(); Say("Slideshow stopped"); } else { Slideshow = true; slide.Interval = TimeSpan.FromSeconds(Math.Max(1, S.SlideSeconds)); slide.Start(); PlayGlyph(); Say("Slideshow: " + S.SlideSeconds.ToString("0.#") + " seconds per photo"); } }
        void StopSlides() { if (!Slideshow) return; Slideshow = false; slide.Stop(); PlayGlyph(); }
        void SlideNext() { slide.Stop(); int n = Step(1, false, S.SlideLoop); if (n < 0) { StopSlides(); Say("End of slideshow"); } else PlayAt(n, true); }

        // ---------- side panel ----------
        public void TogglePanel(string p)
        {
            if (Pip) SetPip(false); Panel = Panel == p ? "" : p; F<ToggleButton>("TglPlaylist").IsChecked = Panel == "playlist"; F<ToggleButton>("TglAdjust").IsChecked = Panel == "adjust"; F<ToggleButton>("TglInfo").IsChecked = Panel == "info";
            F<DockPanel>("PlaylistPane").Visibility = Vis(Panel == "playlist"); F<ScrollViewer>("AdjustScroll").Visibility = Vis(Panel == "adjust"); F<ScrollViewer>("InfoScroll").Visibility = Vis(Panel == "info");
            F<TextBlock>("SideTitle").Text = Panel == "playlist" ? "Playlist" : Panel == "adjust" ? "Playback, picture and sound" : "File details"; if (Panel == "info") ShowInfo(); if (Panel == "adjust") BuildAdjust(); Layout();
        }
        public void ShowInfo()
        {
            var box = F<StackPanel>("InfoPane"); box.Children.Clear(); var path = PathNow; if (path == null) return; int id = loadId; var kind = Kind; var ph = PhotoInfo; var e = Engine;
            Task.Run(() =>
            {
                var l = new List<KeyValuePair<string, string>>(); Action<string, string> add = (k, v) => { if (!string.IsNullOrEmpty(v)) l.Add(new KeyValuePair<string, string>(k, v)); };
                try
                {
                    if (LiveNow != null) { add("Name", LiveNow.Name); add("Details", LiveNow.Note); add("Address", path); } else {
                    var f = new FileInfo(path); add("Name", f.Name); add("Folder", f.DirectoryName); add("Size", Media.Size(f.Length)); add("Changed", f.LastWriteTime.ToString("d MMM yyyy, HH:mm")); }
                    if (kind == Kind.Photo && ph != null && ph.Image != null) { double mp = (double)ph.Image.PixelWidth * ph.Image.PixelHeight / 1e6; add("Dimensions", ph.Image.PixelWidth + " × " + ph.Image.PixelHeight + (mp >= 0.1 ? " (" + mp.ToString("0.0") + " MP)" : "")); foreach (var x in ph.Info) add(x.Key, x.Value); add("Decoded by", ph.Decoder); }
                    if (kind == Kind.Video || kind == Kind.Audio)
                    {
                        if (kind == Kind.Audio) { add("Title", Tag("title")); add("Artist", Tag("artist")); add("Album", Tag("album")); add("Year", Tag("date")); add("Genre", Tag("genre")); }
                        add("Length", Dur > 0 ? Media.Time(Dur) : null); add("Container", e.Get("file-format"));
                        if (kind == Kind.Video)
                        {
                            add("Video", e.Get("video-codec")); var w = e.Get("video-params/w"); if (w != null) add("Dimensions", w + " × " + e.Get("video-params/h")); double fps; if (double.TryParse(e.Get("container-fps"), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out fps)) add("Frame rate", fps.ToString("0.##") + " fps");
                            add("Pixel format", e.Get("video-params/hw-pixelformat") ?? e.Get("video-params/pixelformat")); add("Colour", string.Join(", ", new[] { e.Get("video-params/primaries"), e.Get("video-params/gamma") }.Where(x => x != null))); var hw = e.Get("hwdec-current"); add("Decoding", string.IsNullOrEmpty(hw) || hw == "no" ? "Processor" : "Graphics chip (" + hw + ")"); add("Dropped frames", e.Get("frame-drop-count"));
                        }
                        add("Audio", e.Get("audio-codec")); var sr = e.Get("audio-params/samplerate"); if (sr != null) add("Sound", sr + " Hz, " + e.Get("audio-params/channel-count") + " channels");
                        double br; if (double.TryParse(e.Get("video-bitrate") ?? e.Get("audio-bitrate"), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out br) && br > 0) add(kind == Kind.Video ? "Video bitrate" : "Bitrate", (br / 1000).ToString("0") + " kbps");
                    }
                }
                catch (Exception ex) { add("Problem", ex.Message); }
                Ui(() => { if (id != loadId || closing) return; box.Children.Clear(); foreach (var x in l) { box.Children.Add(Words(x.Key, "Muted", 12)); var t = Words(x.Value, "Text", 13); t.Margin = new Thickness(0, 1, 0, 10); t.TextWrapping = TextWrapping.Wrap; box.Children.Add(t); } });
            });
        }
        public static TextBlock Words(string s, string brush, double size) { var t = new TextBlock { Text = s, FontSize = size }; t.SetResourceReference(TextBlock.ForegroundProperty, brush); return t; }

        // ---------- playback actions ----------
        bool M { get { return Kind == Kind.Video || Kind == Kind.Audio; } }
        public void PlayPause() { if (!M) return; if (LiveNow != null && LastError != "") { PlayAt(Index, true); return; } if (Ended) { Ended = false; Engine.Cmd("seek", "0", "absolute"); Engine.Set("pause", false); return; } Engine.Set("pause", !Paused); }
        public void SeekBy(double s) { if (LiveNow != null && !LiveNow.Past && (LiveNow.Tv || CanWind)) { LiveSeek(s); return; } if (LiveNow != null && Dur <= 0) { Say("Live streams cannot be skipped through"); return; } if (M) { Unline(); Ended = false; Engine.Cmd("seek", Mpv.N(s), "relative"); Say((s > 0 ? "+" : "\u2212") + Math.Abs(s).ToString("0.#") + " s    " + Media.Time(Math.Max(0, Math.Min(Dur, Pos + s)))); } }
        public void SeekTo(double s, bool exact) { if (CanWind) { if (s > LiveTo - 2) GoLive(); else Engine.Cmd("seek", Mpv.N(Math.Max(LiveFrom + 0.3, s)), "absolute+keyframes"); return; } if (M && (LiveNow == null || Dur > 0)) { Unline(); Ended = false; Engine.Cmd("seek", Mpv.N(s), exact ? "absolute+exact" : "absolute+keyframes"); } }
        double chosen = 1;   // stays for the next files until the app closes
        void UseSpeed(double v) { chosen = v; if (M) Engine.Set("speed", v); }
        public void SetSpeed(double v) { v = Math.Max(0.25, Math.Min(4, Math.Round(v, 2))); UseSpeed(v); Say("Speed " + v.ToString("0.##") + "x"); if (Panel == "adjust") Later(150, loadId, BuildAdjust); }

        // ---------- subtitles ----------
        bool SubsOn { get { return S.SubShow && OfType("sub").Any(Sel); } }
        public void ShowSubs(bool on)
        {
            S.SubShow = on; var l = OfType("sub"); if (on && l.Count > 0 && !l.Any(Sel)) Engine.Set("sid", (Preferred(l, S.SubLang) ?? l[0])["id"].ToString()); SettingChanged();
        }
        static string Lang(string c)
        {
            c = c.Trim().ToLowerInvariant(); int d = c.IndexOf('-'); if (d > 0) c = c.Substring(0, d);
            var ci = Culture(c); return ci == null ? c : ci.ThreeLetterISOLanguageName;
        }
        // Windows knows several hundred languages, so what was looked up once is kept.
        static readonly Dictionary<string, System.Globalization.CultureInfo> cultures = new Dictionary<string, System.Globalization.CultureInfo>(); static System.Globalization.CultureInfo[] allCultures;
        static System.Globalization.CultureInfo Culture(string c)
        {
            lock (cultures) { System.Globalization.CultureInfo r; if (cultures.TryGetValue(c, out r)) return r; if (allCultures == null) allCultures = System.Globalization.CultureInfo.GetCultures(System.Globalization.CultureTypes.NeutralCultures); return cultures[c] = allCultures.FirstOrDefault(x => x.ThreeLetterISOLanguageName == c || x.TwoLetterISOLanguageName == c); }
        }
        static Dictionary<string, object> Preferred(List<Dictionary<string, object>> l, string codes)
        {
            foreach (var c in codes.Split(',').Where(x => x.Trim() != "").Select(Lang)) { var t = l.FirstOrDefault(x => x.ContainsKey("lang") && Lang((string)x["lang"]) == c); if (t != null) return t; } return null;
        }
        void UseLanguage(string type, string codes) { var l = OfType(type); if (!l.Any(Sel)) return; var t = Preferred(l, codes); if (t != null && !Sel(t)) Engine.Set(type == "sub" ? "sid" : "aid", t["id"].ToString()); }
        string SubCodec { get { var t = OfType("sub").FirstOrDefault(Sel); object c; return t != null && t.TryGetValue("codec", out c) ? (string)c : ""; } }
        public void SetVolume(double v) { v = Math.Max(0, Math.Min(S.VolumeMax, v)); if (S.Muted && v > 0) Engine.Set("mute", false); Engine.Set("volume", v); Say("Volume " + v.ToString("0") + "%"); }
        void VolLabel() { F<TextBlock>("VolText").Text = S.Muted ? "Off" : S.Volume.ToString("0") + "%"; F<Button>("BtnMute").Content = S.Muted || S.Volume == 0 ? "\uE74F" : "\uE767"; SaveSoon(); }
        public string Screenshot()
        {
            if (Kind != Kind.Video) return null;
            try
            {
                Directory.CreateDirectory(S.ShotDir); var baseName = Path.GetFileNameWithoutExtension(PathNow) + " " + Media.Time(Pos).Replace(":", "-"); var f = Path.Combine(S.ShotDir, baseName + "." + S.ShotFormat); for (int i = 2; File.Exists(f); i++) f = Path.Combine(S.ShotDir, baseName + " (" + i + ")." + S.ShotFormat);
                Engine.Cmd("screenshot-to-file", f, S.ShotSubs ? "subtitles" : "video"); Later(700, loadId, () => Say(File.Exists(f) ? "Saved " + f : "The screenshot could not be saved in " + S.ShotDir)); return f;
            }
            catch (Exception ex) { Say("The screenshot could not be saved: " + ex.Message); return null; }
        }
        static readonly string[] Loops = { "next", "all", "one", "stop" }; public static readonly string[] LoopNames = { "Play the next file", "Repeat the playlist", "Repeat this file", "Stop" };
        void RepeatLabel() { F<Button>("BtnRepeat").Content = "At the end: " + LoopNames[Math.Max(0, Array.IndexOf(Loops, S.OnEnd))].ToLower(); F<ToggleButton>("TglShuffle").IsChecked = S.Shuffle; }

        void MakeCommands()
        {
            Action<string, string, string, string, Action> c = (id, scope, keys, name, a) => Commands.Add(new Command { Id = id, Scope = scope, Keys = keys, Name = name, Run = a });
            c("play", "media", "Space", "Play or pause", PlayPause); c("back", "media", "Left", "Skip back", () => SeekBy(-S.SeekSmall)); c("fwd", "media", "Right", "Skip forward", () => SeekBy(S.SeekSmall));
            c("backL", "media", "Shift+Left", "Long skip back", () => SeekBy(-S.SeekLarge)); c("fwdL", "media", "Shift+Right", "Long skip forward", () => SeekBy(S.SeekLarge)); c("restart", "media", "Home", "Start from the beginning", () => { SeekTo(0, true); Engine.Set("pause", false); });
            c("frameFwd", "media", "OemPeriod", "Forward one frame", () => Engine.Cmd("frame-step")); c("frameBack", "media", "OemComma", "Back one frame", () => Engine.Cmd("frame-back-step"));
            c("faster", "media", "OemCloseBrackets", "Faster", () => SetSpeed(Speed + 0.1)); c("slower", "media", "OemOpenBrackets", "Slower", () => SetSpeed(Speed - 0.1)); c("normal", "media", "Back", "Normal speed", () => SetSpeed(1));
            c("volUp", "media", "Up", "Volume up", () => SetVolume(S.Volume + 5)); c("volDown", "media", "Down", "Volume down", () => SetVolume(S.Volume - 5)); c("mute", "media", "M", "Mute", () => { Engine.Set("mute", !S.Muted); Say(S.Muted ? "Sound on" : "Muted"); });
            c("audio", "media", "A", "Next audio track", () => Cycle("audio")); c("sub", "media", "S", "Next subtitle track", () => Cycle("sub")); c("subShow", "media", "V", "Show or hide subtitles", () => { ShowSubs(!SubsOn); Say(OfType("sub").Count == 0 ? "This file has no subtitles" : S.SubShow ? "Subtitles shown" : "Subtitles hidden"); if (Panel == "adjust") BuildAdjust(); });
            c("subEarly", "media", "Z", "Subtitles earlier", () => SubShift(-0.1)); c("subLate", "media", "X", "Subtitles later", () => SubShift(0.1));
            c("shot", "media", "Ctrl+S", "Save screenshot", () => Screenshot()); c("ab", "media", "L", "Set loop start, then end, then clear", () => { Engine.Cmd("ab-loop"); Task.Run(() => { Thread.Sleep(120); var e = Engine; if (e == null) return; var x = e.Get("ab-loop-a"); var y = e.Get("ab-loop-b"); Ui(() => Say(x == "no" ? "Loop cleared" : y == "no" ? "Loop starts here. Press again to set the end" : "Looping this part")); }); });
            c("chapNext", "media", "Ctrl+Right", "Next chapter", () => Engine.Cmd("add", "chapter", "1")); c("chapPrev", "media", "Ctrl+Left", "Previous chapter", () => Engine.Cmd("add", "chapter", "-1"));
            c("sceneNext", "media", "N", "Next scene", () => JumpScene(1)); c("scenePrev", "media", "B", "Previous scene", () => JumpScene(-1)); c("scenes", "media", "C", "Show the scenes", () => { if (Kind == Kind.Video) ToggleScenes(); else Say("Scenes are for videos"); });
            c("next", "player", "PageDown", "Next file", () => Go(1)); c("prev", "player", "PageUp", "Previous file", () => Go(-1));
            c("pNext", "photo", "Right", "Next photo", () => Go(1)); c("pPrev", "photo", "Left", "Previous photo", () => Go(-1)); c("slides", "photo", "Space", "Start or stop the slideshow", ToggleSlides);
            c("zoomIn", "photo", "OemPlus", "Zoom in", () => Photo.ZoomBy(1.25)); c("zoomOut", "photo", "OemMinus", "Zoom out", () => Photo.ZoomBy(0.8)); c("fit", "photo", "D0", "Fit to window", () => Photo.Fit()); c("actual", "photo", "D1", "Actual size", () => Photo.Actual());
            c("rotR", "player", "R", "Rotate view right", () => RotateView(90)); c("rotL", "player", "Shift+R", "Rotate view left", () => RotateView(-90)); c("flip", "photo", "H", "Mirror view", () => Photo.Mirror());
            c("edit", "photo", "Ctrl+E", "Edit this photo", EditPhoto); c("full", "player", "F", "Full screen", () => SetFull(!Full)); c("playlist", "player", "P", "Show the playlist", () => TogglePanel("playlist")); c("adjust", "player", "E", "Show speed, picture, subtitles and sound", () => TogglePanel("adjust")); c("tvNow", "player", "G", "What is on this channel", TvBanner); c("tvGuide", "any", "Ctrl+G", "TV programme guide", OpenGuide); c("goLive", "media", "Shift+End", "Back to live", GoLive); c("record", "media", "Ctrl+Shift+R", "Record radio or TV", ToggleRecord); c("info", "player", "I", "Show file details", () => TogglePanel("info"));
            c("top", "any", "Ctrl+T", "Keep the window on top", () => { S.OnTop = !S.OnTop; SettingChanged(); Say(S.OnTop ? "The window stays on top" : "The window no longer stays on top"); }); c("open", "any", "Ctrl+O", "Open files", PickFiles); c("openFolder", "any", "Ctrl+Shift+O", "Open a folder", PickFolder);
            c("library", "any", "Ctrl+L", "Library", () => ShowView("library")); c("youtube", "any", "Ctrl+Y", "YouTube", () => GoSite("youtube")); c("music", "any", "Ctrl+M", "Music", () => ShowView("music")); c("radio", "any", "Ctrl+R", "Radio and TV", () => ShowView("radio")); c("dj", "any", "Ctrl+D", "DJ mixer", () => ShowView("dj")); c("link", "any", "Ctrl+U", "Open a stream link", OpenLink); c("pip", "player", "W", "Picture in picture", TogglePip); c("settings", "any", "Ctrl+OemComma", "Settings", () => ShowView("settings"));
        }
        int viewAngle; void RotateView(int d) { if (Kind == Kind.Photo) Photo.Rotate(d); else if (Kind == Kind.Video) { viewAngle = ((viewAngle + d) % 360 + 360) % 360; Engine.Set("video-rotate", viewAngle); } }
        void SubShift(double d) { S.SubDelay = Math.Round(S.SubDelay + d, 2); SettingChanged(); Say("Subtitle delay " + S.SubDelay.ToString("0.0") + " s"); if (Panel == "adjust") BuildAdjust(); }
        public List<Dictionary<string, object>> OfType(string type) { return Tracks.Where(t => (string)t["type"] == type && !(t.ContainsKey("albumart") && (bool)t["albumart"])).ToList(); }
        static bool Sel(Dictionary<string, object> t) { return t.ContainsKey("selected") && (bool)t["selected"]; }
        public static string TrackName(Dictionary<string, object> t)
        {
            var p = new List<string>(); object o; if (t.TryGetValue("title", out o)) p.Add((string)o); if (t.TryGetValue("lang", out o)) { var l = (string)o; try { var ci = Culture(l); if (ci != null) l = ci.EnglishName; } catch { } p.Add(l); }
            if (t.TryGetValue("codec", out o)) p.Add(((string)o).ToUpper()); if (t.TryGetValue("demux-channel-count", out o)) p.Add(o + " ch"); if (t.ContainsKey("external") && (bool)t["external"]) p.Add("external"); return t["id"] + ". " + string.Join(", ", p.ToArray());
        }
        void Cycle(string type)
        {
            var l = OfType(type); string what = type == "sub" ? "Subtitles" : "Audio"; if (l.Count == 0) { Say("This file has no " + (type == "sub" ? "subtitles" : "sound")); return; } int i = type == "sub" && !S.SubShow ? 0 : l.FindIndex(Sel) + 1; if (i >= l.Count && type == "sub") { ShowSubs(false); Say("Subtitles off"); return; } i %= l.Count; if (type == "sub" && !S.SubShow) { S.SubShow = true; SettingChanged(); }
            Engine.Set(type == "sub" ? "sid" : "aid", l[i]["id"].ToString()); Say(what + ": " + TrackName(l[i]));
        }

        // ---------- keyboard ----------
        public string KeysFor(Command c) { string k; return S.Keys.TryGetValue(c.Id, out k) ? k : c.Keys; }
        public static string Pretty(string k)
        {
            if (string.IsNullOrEmpty(k)) return "None"; var p = k.Split('+').ToList(); var m = new Dictionary<string, string> { {"OemPeriod","."},{"OemComma",","},{"OemCloseBrackets","]"},{"OemOpenBrackets","["},{"OemPlus","="},{"OemMinus","-"},{"Back","Backspace"},{"Next","Page Down"},{"PageDown","Page Down"},{"PageUp","Page Up"},{"OemQuestion","/"},{"OemSemicolon",";"},{"OemQuotes","'"},{"OemPipe","\\"},{"OemTilde","`"},{"Return","Enter"} };
            string l = p[p.Count - 1], v; if (m.TryGetValue(l, out v)) l = v; else if (l.Length == 2 && l[0] == 'D' && char.IsDigit(l[1])) l = l.Substring(1); p[p.Count - 1] = l; return string.Join("+", p.ToArray());
        }
        public string KeyText(string id) { return Pretty(KeysFor(Commands.First(c => c.Id == id))); }
        public static string Gesture(KeyEventArgs e)
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key; if (k == Key.ImeProcessed) k = e.ImeProcessedKey; if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftShift || k == Key.RightShift || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LWin || k == Key.RWin || k == Key.None) return null;
            var m = Keyboard.Modifiers; string n = k.ToString(); if (k == Key.PageDown) n = "PageDown"; if (k == Key.PageUp) n = "PageUp"; if (k == Key.Add) n = "OemPlus"; if (k == Key.Subtract) n = "OemMinus"; if (k == Key.Oem4) n = "OemOpenBrackets"; if (k == Key.Oem6) n = "OemCloseBrackets"; if (k >= Key.NumPad0 && k <= Key.NumPad9) n = "D" + (k - Key.NumPad0); if (k == Key.OemPlus) m &= ~ModifierKeys.Shift;
            return ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "") + ((m & ModifierKeys.Shift) != 0 ? "Shift+" : "") + n;
        }
        public bool InScope(string scope) { return scope == "any" || View == "player" && Kind != Kind.None && (scope == "player" || scope == "photo" && Kind == Kind.Photo || scope == "media" && M) || Browsing && Kind == Kind.Audio && (scope == "player" || scope == "media"); }
        public bool Press(string g) { var c = Commands.FirstOrDefault(x => InScope(x.Scope) && KeysFor(x) == g); if (c == null) return false; c.Run(); return true; }
        void OnKey(object sender, KeyEventArgs e)
        {
            if (capture != null) { capture(e); e.Handled = true; return; }
            if (MenuNow != null) { if (e.Key == Key.Escape) { MenuNow.IsOpen = false; e.Handled = true; } return; }   // keys belong to the open menu
            if (Edit != null) { Edit.Key(e); return; }
            var typing = Keyboard.FocusedElement is TextBoxBase;
            if (!typing && e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control) { var link = ClipLink(); if (link != null && (View != "youtube" || Cur == null || Cur.Core == null)) { e.Handled = true; OpenTube(link); return; } }
            if (View == "youtube") { var yg = Gesture(e); if (yg != null && yg.StartsWith("Ctrl+") && Commands.Any(x => (x.Id == "open" || x.Id == "openFolder" || x.Id == "library" || x.Id == "settings" || x.Id == "youtube" || x.Id == "music" || x.Id == "radio" || x.Id == "dj" || x.Id == "link") && KeysFor(x) == yg) && Press(yg)) e.Handled = true; return; }   // other keys belong to the page
            var k = e.Key; if (M && (k == Key.MediaPlayPause || k == Key.MediaNextTrack || k == Key.MediaPreviousTrack || k == Key.MediaStop)) { MediaKey(k == Key.MediaPlayPause ? "play" : k == Key.MediaStop ? "stop" : k == Key.MediaNextTrack ? "next" : "prev"); e.Handled = true; return; }
            var f = Keyboard.FocusedElement as DependencyObject; bool ctl = f is ButtonBase || f is ComboBox || f is ComboBoxItem || f is Slider || f is ListBoxItem || f is MenuItem;
            if (k == Key.Escape && !(f is ComboBoxItem) && !(f is MenuItem)) { if (Pip) SetPip(false); else if (Full) SetFull(false); else if (Slideshow) StopSlides(); else if (View != "player" && Kind != Kind.None) ShowView("player"); else if (View != "library") ShowView("library"); e.Handled = true; return; }
            var g = Gesture(e); if (g == null) return; if (f is TextBoxBase && !(g.StartsWith("Ctrl+O") || g == "Ctrl+Shift+O" || g == "Ctrl+L" || g == "Ctrl+M" || g == "Ctrl+R" || g == "Ctrl+D" || g == "Ctrl+U")) return; if (Browsing && f is ListBoxItem && g == "Space" && M) { PlayPause(); e.Handled = true; return; } if (Browsing && (k == Key.Up || k == Key.Down || k == Key.Home || k == Key.End || k == Key.PageDown || k == Key.PageUp)) return;
            if (TvKey(g)) { e.Handled = true; return; }
            if (ctl && (k == Key.Space || k == Key.Enter || k == Key.Up || k == Key.Down || k == Key.Left || k == Key.Right || k == Key.Home || k == Key.End || k == Key.PageDown || k == Key.PageUp)) return;
            if (Press(g)) e.Handled = true;
        }
        Action<KeyEventArgs> capture;

        // ---------- menus ----------
        public MenuItem Item(ItemsControl m, string text, bool on, Action a, string cmd = null) { var i = new MenuItem { Header = new TextBlock { Text = text }, IsChecked = on, InputGestureText = cmd == null ? "" : KeyText(cmd) }; if (a != null) i.Click += (s, e) => a(); else if (cmd != null) i.Click += (s, e) => Commands.First(c => c.Id == cmd).Run(); m.Items.Add(i); return i; }
        public ContextMenu MenuNow;   // the menu that is open; taking the keyboard away from it would close it
        public void Pop(ContextMenu m, UIElement at, PlacementMode place = PlacementMode.Top) { MenuNow = m; m.Closed += (s, e) => { if (MenuNow == m) { MenuNow = null; FocusContent(); } }; m.PlacementTarget = at ?? Win; m.Placement = at == null ? PlacementMode.MousePoint : place; m.IsOpen = true; Ui(() => { if (MenuNow == m && !m.IsKeyboardFocusWithin) m.Focus(); }); }
        public ContextMenu SpeedMenu() { var m = new ContextMenu(); foreach (var v in new[] { 0.25, 0.5, 0.75, 1, 1.25, 1.5, 1.75, 2, 3, 4 }) { var x = v; Item(m, v + "x", Math.Abs(Speed - v) < 0.01, () => SetSpeed(x)); } return m; }
        public ContextMenu AudioMenu() { var m = new ContextMenu(); FillAudio(m); return m; }
        void FillAudio(ItemsControl m) { foreach (var t in OfType("audio")) { var id = t["id"].ToString(); Item(m, TrackName(t), Sel(t), () => Engine.Set("aid", id)); } if (OfType("audio").Count == 0) Item(m, "No sound in this file", false, null).IsEnabled = false; else Item(m, "Off", !OfType("audio").Any(Sel), () => Engine.Set("aid", "no")); }
        public ContextMenu SubMenu() { var m = new ContextMenu(); FillSubs(m); return m; }
        void FillSubs(ItemsControl m)
        {
            foreach (var t in OfType("sub")) { var id = t["id"].ToString(); Item(m, TrackName(t), Sel(t) && S.SubShow, () => { Engine.Set("sid", id); if (!S.SubShow) { S.SubShow = true; SettingChanged(); } }); } Item(m, "Off", !SubsOn, () => ShowSubs(false)); m.Items.Add(new Separator());
            Item(m, "Add subtitle file…", false, () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Subtitles|" + string.Join(";", Media.Subs.Select(x => "*" + x)) + "|All files|*.*", InitialDirectory = Path.GetDirectoryName(PathNow) }; if (d.ShowDialog(Win) == true) Open(new[] { d.FileName }); }); Item(m, "Earlier by 0.1 s", false, null, "subEarly"); Item(m, "Later by 0.1 s", false, null, "subLate"); Item(m, "Size, colour and place…", false, () => { if (Panel != "adjust") TogglePanel("adjust"); }); Item(m, "All subtitle settings…", false, () => { section = "Subtitles"; ShowView("settings"); });
        }
        public ContextMenu MoreMenu()
        {
            var m = new ContextMenu(); bool ph = Kind == Kind.Photo;
            if (ph) { Item(m, "Edit this photo", false, null, "edit"); Item(m, "Slideshow", Slideshow, null, "slides"); Item(m, "Mirror view", Photo.Flip, null, "flip"); }
            else
            {
                Item(m, Paused ? "Play" : "Pause", false, null, "play"); FillAudio(Item(m, "Audio track", false, null));
                if (Kind == Kind.Video) { FillSubs(Item(m, "Subtitles", false, null)); var a = Item(m, "Shape", false, null); for (int i = 0; i < Aspects.Length; i++) { var v = AspectValues[i]; Item(a, Aspects[i], S.Aspect == v, () => { S.Aspect = v; SettingChanged(); }); } }
                var sp = Item(m, "Speed", false, null); foreach (var v in new[] { 0.5, 0.75, 1, 1.25, 1.5, 2 }) { var x = v; Item(sp, v + "x", Math.Abs(Speed - v) < 0.01, () => SetSpeed(x)); } var c = Item(m, Kind == Kind.Video ? "Scenes and chapters" : "Chapters", false, null); if (Kind == Kind.Video) { Item(c, "Next scene", false, null, "sceneNext"); Item(c, "Previous scene", false, null, "scenePrev"); Item(c, "Show the scenes", ScenesShown, null, "scenes"); } Item(c, "Next chapter", false, null, "chapNext"); Item(c, "Previous chapter", false, null, "chapPrev"); Item(m, "Loop a part", false, null, "ab"); FillSleep(Item(m, "Sleep timer", SleepAt != DateTime.MaxValue || sleepEnd, null));
            }
            if (Kind != Kind.Audio) { Item(m, "Rotate view right", false, null, "rotR"); Item(m, "Rotate view left", false, null, "rotL"); } m.Items.Add(new Separator()); if (Kind == Kind.Video) Item(m, "Save screenshot", false, null, "shot");
            if (LiveNow != null) { Item(m, RecFile != null ? "Stop recording" : "Record", false, null, "record"); if (LiveNow.Tv && !LiveNow.Past) { Item(m, "Back to live", false, null, "goLive"); Item(m, "What is on", false, null, "tvNow"); Item(m, "Last channel", false, LastChannel); Item(m, "Programme guide", false, null, "tvGuide"); } } if (!ph) Item(m, "Picture in picture", Pip, null, "pip"); Item(m, "Full screen", Full, null, "full"); Item(m, "Keep the window on top", S.OnTop, null, "top"); Item(m, "File details", Panel == "info", null, "info"); if (LiveNow == null) Item(m, "Show in File Explorer", false, () => { if (PathNow != null) Process.Start("explorer.exe", "/select,\"" + PathNow + "\""); }); Item(m, "Settings", false, null, "settings"); return m;
        }
        public static readonly string[] Aspects = { "As in the file", "16:9", "4:3", "21:9", "1:1", "9:16" }, AspectValues = { "no", "16:9", "4:3", "21:9", "1:1", "9:16" };

        // ---------- pickers ----------
        void PickFiles()
        {
            Func<HashSet<string>, string> f = s => string.Join(";", s.Select(x => "*" + x)); var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = "Photos, videos and audio|" + f(Media.Photo) + ";" + f(Media.Video) + ";" + f(Media.Audio) + ";" + f(Media.Lists) + "|Photos|" + f(Media.Photo) + "|Videos|" + f(Media.Video) + "|Audio|" + f(Media.Audio) + "|Editor projects|*.aioedit|All files|*.*" };
            if (Directory.Exists(S.LastFolder)) d.InitialDirectory = S.LastFolder; if (d.ShowDialog(Win) == true) Open(d.FileNames);
        }
        public string AskFolder(string start)
        {
            // The normal Windows folder window, reached by asking the file dialog to pick folders.
            var d = new Microsoft.Win32.OpenFileDialog { CheckFileExists = false, CheckPathExists = true, ValidateNames = false, FileName = "Choose this folder", Filter = "Folders|\n", Title = "Open the folder you want, then press Open" };
            if (Directory.Exists(start)) d.InitialDirectory = start; return d.ShowDialog(Win) == true ? Path.GetDirectoryName(d.FileName) : null;
        }
        void PickFolder() { var p = AskFolder(folder); if (p != null) { ShowView("library"); GoFolder(p); } }

        // ---------- wiring ----------
        void Click(string n, Action a) { F<ButtonBase>(n).Click += (s, e) => { a(); if (View == "player" && MenuNow == null) FocusContent(); }; }
        void Wire()
        {
            foreach (var x in new Dictionary<string, string> { {"BtnPlay","play"},{"BtnBack","back"},{"BtnFwd","fwd"},{"BtnFrameBack","frameBack"},{"BtnFrameFwd","frameFwd"},{"BtnPrev","prev"},{"BtnNext","next"},{"BtnMute","mute"},{"BtnShot","shot"},{"BtnRec","record"},{"BtnFull","full"},{"BtnPFull","full"},{"BtnPPrev","pPrev"},{"BtnPNext","pNext"},{"BtnSlide","slides"},{"BtnEdit","edit"},{"BtnRotL","rotL"},{"BtnRotR","rotR"},{"BtnZoomIn","zoomIn"},{"BtnZoomOut","zoomOut"},{"BtnFit","fit"},{"BtnActual","actual"},{"TglPlaylist","playlist"},{"TglAdjust","adjust"},{"TglInfo","info"},{"TglScenes","scenes"},{"BtnSceneNext","sceneNext"},{"BtnScenePrev","scenePrev"},{"BtnSettings","settings"},{"BtnLibrary","library"},{"BtnOpen","open"},{"BtnPip","pip"},{"BtnMusic","music"},{"BtnRadio","radio"},{"BtnDj","dj"} })
            { var c = Commands.First(y => y.Id == x.Value); tips[x.Key] = c; Click(x.Key, () => c.Run()); }
            Click("BtnBackToMedia", () => ShowView("player")); Click("BtnSpeed", () => Pop(SpeedMenu(), F<Button>("BtnSpeed"))); Click("BtnAudio", () => Pop(AudioMenu(), F<Button>("BtnAudio"))); Click("BtnSubs", () => Pop(SubMenu(), F<Button>("BtnSubs"))); Click("BtnMore", () => Pop(MoreMenu(), F<Button>("BtnMore"))); Click("BtnPMore", () => Pop(MoreMenu(), F<Button>("BtnPMore"))); F<Grid>("AudioPane").SizeChanged += (s, e) => { if (!Pip && e.HeightChanged) PipAudio(); }; WirePreviews(); WireTube(); WireMusic();
            Click("TglShuffle", () => { S.Shuffle = !S.Shuffle; history.Clear(); if (Index >= 0) history.Add(Index); SettingChanged(); }); Click("BtnRepeat", () => { S.OnEnd = Loops[(Math.Max(0, Array.IndexOf(Loops, S.OnEnd)) + 1) % 4]; SettingChanged(); });
            foreach (var n in new[] { "BtnUp", "BtnSpeed", "BtnAudio", "BtnSubs", "BtnMore", "BtnPMore", "TglShuffle", "BtnRepeat", "SizeSlider", "SortBox", "PathBox", "SearchBox", "Vol" }) { var e = F<FrameworkElement>(n); AutomationProperties.SetName(e, e.ToolTip as string); } AutomationProperties.SetName(F<Slider>("Seek"), "Position");
            Win.PreviewKeyDown += OnKey; Win.Drop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) { e.Handled = true; Ui(() => { BringForward(); if (View == "music" && f.All(Directory.Exists)) ImportMusic(f); else Open(f); }); } else { var link = Site.Link(e.Data.GetData(DataFormats.UnicodeText) as string); if (link != null) { e.Handled = true; Ui(() => { BringForward(); OpenTube(link); }); } } }; Win.DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || TubeLink.Of(e.Data.GetData(DataFormats.UnicodeText) as string) != null ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            // Drag anywhere on a slider, not only on its handle.
            EventManager.RegisterClassHandler(typeof(Slider), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((s, e) => { var x = (Slider)s; x.CaptureMouse(); Slide(x, e); e.Handled = true; if (x.Focusable) x.Focus(); }));
            EventManager.RegisterClassHandler(typeof(Slider), UIElement.MouseMoveEvent, new MouseEventHandler((s, e) => { var x = (Slider)s; if (x.IsMouseCaptured) Slide(x, e); })); EventManager.RegisterClassHandler(typeof(Slider), UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((s, e) => { var x = (Slider)s; if (!x.IsMouseCaptured) return; x.ReleaseMouseCapture(); if (x == F<Slider>("Seek")) SeekTo(x.Value, true); e.Handled = true; }));
            var seek = F<Slider>("Seek"); seek.ValueChanged += (s, e) => { if (settingSeek) return; F<TextBlock>("TimeNow").Text = Media.Time(e.NewValue); if ((DateTime.UtcNow - lastSeek).TotalMilliseconds > 90) { lastSeek = DateTime.UtcNow; SeekTo(e.NewValue, false); } };
            F<Slider>("Vol").ValueChanged += (s, e) => { if (!settingSeek) { if (S.Muted) Engine.Set("mute", false); Engine.Set("volume", Math.Round(e.NewValue)); } };
            Host.Mouse += (e, v) => { if (Pip) { if (e == "double") SetPip(false); else if (e == "menu") Pop(MoreMenu(), null); return; } if (e == "down") { F<Grid>("Root").Focus(); if (clickWait != null) clickWait.Stop(); clickWait = Timer((int)AioPlayer.Win.GetDoubleClickTime(), () => { clickWait.Stop(); PlayPause(); }); clickWait.Start(); } else if (e == "double") { if (clickWait != null) clickWait.Stop(); SetFull(!Full); } else if (e == "menu") Pop(MoreMenu(), null); else if (e == "wheel") SetVolume(S.Volume + (v > 0 ? 5 : -5)); else if (e == "x") Go(v == 1 ? -1 : 1); };
            Photo.MouseLeftButtonDown += (s, e) => { F<Grid>("Root").Focus(); if (e.ClickCount == 2) SetFull(!Full); }; Photo.MouseRightButtonUp += (s, e) => Pop(MoreMenu(), null); Photo.WheelNav += Go; Photo.Changed += () => F<TextBlock>("ZoomText").Text = (Photo.Zoom * 100).ToString("0") + "%";
            var ap = F<Grid>("AudioPane"); ap.MouseRightButtonUp += (s, e) => Pop(MoreMenu(), null); ap.MouseWheel += (s, e) => SetVolume(S.Volume + (e.Delta > 0 ? 5 : -5));
            var pl = F<ListBox>("Playlist"); pl.ItemsSource = List; pl.MouseDoubleClick += (s, e) => { if (pl.SelectedIndex >= 0 && e.ChangedButton == MouseButton.Left) PlayAt(pl.SelectedIndex, false); }; pl.KeyDown += (s, e) => { if (e.Key == Key.Enter && pl.SelectedIndex >= 0) { PlayAt(pl.SelectedIndex, false); e.Handled = true; } };
            foreach (var n in new[] { "PlaylistPane", "AdjustScroll", "InfoScroll" }) F<FrameworkElement>(n).Visibility = Visibility.Collapsed; Win.Loaded += (s, e) => SettingChanged();
        }
        readonly Dictionary<string, Command> tips = new Dictionary<string, Command>();
        void ShowTips() { foreach (var x in tips) { var b = F<FrameworkElement>(x.Key); if (b == null) continue; var k = KeysFor(x.Value); b.ToolTip = x.Value.Name + (k == "" ? "" : " (" + Pretty(k) + ")"); AutomationProperties.SetName(b, x.Value.Name); } }
        static double ValueAt(Slider x, MouseEventArgs e) { double t = Math.Max(0, Math.Min(1, (e.GetPosition(x).X - 7) / Math.Max(1, x.ActualWidth - 14))); return x.Minimum + t * (x.Maximum - x.Minimum); }
        static void Slide(Slider x, MouseEventArgs e) { double v = ValueAt(x, e); if (x.TickFrequency != 1 || x.Tag as string == "step") v = Math.Round(v / x.TickFrequency) * x.TickFrequency; x.Value = v; }
    }
}
