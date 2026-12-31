// Picture in picture, gapless songs, taskbar and media keys, sleep timer, and saving power while minimized.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace AioPlayer
{
    public partial class Shell
    {
        // ---------- pages that are built when first opened ----------
        readonly List<FrameworkElement> pages = new List<FrameworkElement>();
        void Page(string file, string slot) { var p = (FrameworkElement)XamlReader.Parse(Resource(file)); pages.Add(p); F<Grid>(slot).Children.Add(p); }

        // ---------- live streams ----------
        public Station LiveNow { get { return Index >= 0 && Index < List.Count ? List[Index].Live : null; } }
        int tries;
        // Options with commas or other signs are given with their length, as the engine asks.
        static string Exact(string s) { return "%" + System.Text.Encoding.UTF8.GetByteCount(s) + "%" + s; }
        public static void LiveOptions(Station s, List<string> o)
        { if (OnlySound(s)) o.Add("vid=no");
            o.RemoveAll(x => x.StartsWith("speed=")); o.Add("speed=1"); o.Add("cache=yes"); o.Add("network-timeout=15"); o.Add("demuxer-max-bytes=24MiB"); o.Add("demuxer-max-back-bytes=4MiB"); if (s.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) o.Add("stream-lavf-o=" + Exact("reconnect=1,reconnect_streamed=1,reconnect_delay_max=4"));
            if (!string.IsNullOrEmpty(s.Agent)) o.Add("user-agent=" + Exact(s.Agent)); if (!string.IsNullOrEmpty(s.Referer)) o.Add("referrer=" + Exact(s.Referer));
        }
        // A dropped stream is opened again twice before the player gives up.
        DateTime triedAt; bool Retry() { if ((DateTime.UtcNow - triedAt).TotalMinutes > 3) tries = 0; if (tries >= 2) return false; triedAt = DateTime.UtcNow; tries++; int n = tries; Later(1200 * n, loadId, () => { if (LiveNow == null) return; LastError = ""; joined = true; stay = true; try { PlayAt(Index, true); } finally { joined = false; stay = false; } joined = false; Reopen(); }); return true; }
        void Reopen()
        {
            bool rec = RecFile != null; if (rec) RecStop(false); LiveFrom = LiveTo = 0; var o = new List<string> { "start=none", "vid=auto", "aid=auto" }; LiveOptions(LiveNow, o); if (LiveNow.Tv && !LiveNow.Past && Rewind) o.Add("cache-on-disk=yes"); if (rec) ToggleRecord(); Engine.Cmd("loadfile", PathNow, "replace", "-1", string.Join(",", o)); Engine.Set("pause", false);
        }
        // A station of the radio directory is heard only; some send a still picture along.
        static bool OnlySound(Station s) { return !s.Tv && !string.IsNullOrEmpty(s.Id); }
        // Only the stream itself tells whether it has a picture.
        void LiveKind()
        {
            if (LiveNow == null || Tracks.Count == 0 || OnlySound(LiveNow)) return; var k = OfType("video").Count > 0 ? Kind.Video : Kind.Audio; if (k == Kind) return; bool shown = View == "player"; Kind = List[Index].Kind = k; if (k == Kind.Audio) { F<System.Windows.Controls.Image>("Cover").Source = null; F<TextBlock>("CoverGlyph").Visibility = Visibility.Visible; AudioLabels(); SongStarted(PathNow); } else if (!shown) ShowView("player"); StageColour(); Layout(); if (Pip) PipShape();
        }
        void DjQuiet() { if (Dj == null) return; if (Dj.Auto) StopAuto(); Dj.A.Playing = Dj.B.Playing = Dj.Box.On = false; }

        // ---------- picture in picture ----------
        public bool Pip; Rect pipBack; WindowState pipState; Window pipBar; Button pipPlay; Slider pipSeek; TextBlock pipName; double pipShape = 16 / 9.0; bool pipDrag; double minW, minH;
        public void TogglePip() { if (View == "youtube") { Cur.TogglePip(); return; } if (!M) { Say("Play a video or song first"); return; } SetPip(!Pip); }
        public void SetPip(bool on)
        {
            if (on == Pip) return;
            if (on)
            {
                if (!M) return; if (View != "player") ShowView("player"); if (Full) SetFull(false); if (Panel != "") TogglePanel(Panel); pipState = Win.WindowState == WindowState.Minimized ? WindowState.Normal : Win.WindowState; RememberWindow(); var r = Win.RestoreBounds; pipBack = r.IsEmpty ? new Rect(Win.Left, Win.Top, Win.Width, Win.Height) : r; Win.WindowState = WindowState.Normal; Pip = true;
                minW = Win.MinWidth; minH = Win.MinHeight; Win.MinWidth = 160; Win.MinHeight = 90; Win.WindowStyle = WindowStyle.None; Win.ResizeMode = ResizeMode.NoResize; Win.Topmost = true; BuildPipBar(); PipSize(S.PipWidth, true); Layout(); PipShape(); moved = DateTime.UtcNow;
            }
            else
            {
                Pip = false; pipBar.Close(); pipBar = null; S.PipAt = new[] { Win.Left, Win.Top }; PipAudio(); Win.WindowStyle = WindowStyle.SingleBorderWindow; Win.ResizeMode = ResizeMode.CanResize; Win.MinWidth = minW; Win.MinHeight = minH; Win.Left = pipBack.Left; Win.Top = pipBack.Top; Win.Width = pipBack.Width; Win.Height = pipBack.Height; Win.WindowState = pipState; Win.Topmost = S.OnTop; Layout(); SaveSoon(); if (!closing) { Win.Activate(); FocusContent(); }
            }
        }
        void PipSize(double w, bool place)
        {
            var a = SystemParameters.WorkArea; double shape = Kind == Kind.Audio ? 1 : pipShape; if (Kind == Kind.Audio) w = Math.Min(w, 420); w = Math.Max(170, Math.Min(a.Width * 0.7, w)); double h = w / shape; if (h > a.Height * 0.8) { h = a.Height * 0.8; w = h * shape; } double right = Win.Left + Win.Width, bottom = Win.Top + Win.Height; Win.Width = Math.Round(w); Win.Height = Math.Round(h);
            if (place) { var p = S.PipAt; double vx = SystemParameters.VirtualScreenLeft, vy = SystemParameters.VirtualScreenTop; if (p != null && p.Length == 2 && p[0] >= vx && p[1] >= vy && p[0] + w <= vx + SystemParameters.VirtualScreenWidth + 4 && p[1] + h <= vy + SystemParameters.VirtualScreenHeight + 4) { Win.Left = p[0]; Win.Top = p[1]; } else { Win.Left = a.Right - Win.Width - 20; Win.Top = a.Bottom - Win.Height - 20; } } else { Win.Left = right - Win.Width; Win.Top = bottom - Win.Height; } PipAudio(); PlacePip();
        }
        void PipShape() { if (!Pip || Kind != Kind.Video) { if (Pip) PipSize(S.PipWidth, false); return; } var e = Engine; Task.Run(() => { double v, r; double.TryParse(e.Get("video-out-params/aspect"), NumberStyles.Any, CultureInfo.InvariantCulture, out v); double.TryParse(e.Get("video-out-params/rotate"), NumberStyles.Any, CultureInfo.InvariantCulture, out r); return v > 0 && r % 180 == 90 ? 1 / v : v; }).ContinueWith(t => Ui(() => { if (!Pip || t.IsFaulted || t.Result <= 0.1 || Math.Abs(t.Result - pipShape) < 0.005) return; pipShape = t.Result; PipSize(S.PipWidth, false); })); }
        void BuildPipBar()
        {
            Func<string, string, Action, Button> b = (g, n, a) => { var x = new Button { Content = g, Style = (Style)Application.Current.Resources["Icon"], ToolTip = n, Foreground = Brushes.White, Focusable = false }; AutomationProperties.SetName(x, n); x.Click += (s, e) => a(); return x; };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; row.Children.Add(b("\uE892", "Previous", () => Go(-1))); row.Children.Add(pipPlay = b("\uE768", "Play or pause", PlayPause)); row.Children.Add(b("\uE893", "Next", () => Go(1))); row.Children.Add(b("\uE767", "Mute", () => Engine.Set("mute", !S.Muted)));
            pipSeek = new Slider { Focusable = false, Margin = new Thickness(6, 0, 6, 2) }; AutomationProperties.SetName(pipSeek, "Position"); pipSeek.ValueChanged += (s, e) => { if (!settingSeek) SeekTo(e.NewValue, false); }; pipName = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            var top = new DockPanel { Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) }; var back = b("\uE73F", "Back to the full window", () => SetPip(false)); DockPanel.SetDock(back, Dock.Right); top.Children.Add(back); top.Children.Add(pipName); var low = new StackPanel { Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)) }; low.Children.Add(pipSeek); low.Children.Add(row);
            var g1 = new Grid { Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) }; top.VerticalAlignment = VerticalAlignment.Top; low.VerticalAlignment = VerticalAlignment.Bottom; g1.Children.Add(top); g1.Children.Add(low);
            pipBar = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Owner = Win, Content = g1, FontFamily = Win.FontFamily, FontSize = 12, Title = "Picture in picture controls" }; pipBar.PreviewKeyDown += OnKey; g1.MouseWheel += (s, e) => { S.PipWidth = Math.Round(Win.Width * (e.Delta > 0 ? 1.1 : 1 / 1.1)); PipSize(S.PipWidth, false); S.PipWidth = Win.Width; SaveSoon(); };
            g1.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { SetPip(false); return; } pipDrag = true; try { pipBar.DragMove(); } catch (InvalidOperationException) { } pipDrag = false; S.PipAt = new[] { Win.Left, Win.Top }; SaveSoon(); }; g1.MouseRightButtonUp += (s, e) => Pop(MoreMenu(), null); var me = pipBar; me.LocationChanged += (s, e) => { if (pipDrag && pipBar == me) { Win.Left = me.Left; Win.Top = me.Top; } }; pipBar.Show(); PlacePip(); PipLabels();
        }
        void PipAudio()
        {
            var b = F<Border>("CoverBox"); var m = F<FrameworkElement>("AudioMain"); bool on = Pip && Kind == Kind.Audio; F<FrameworkElement>("AudioTexts").Visibility = Vis(!on); m.Margin = new Thickness(on ? 0 : 24); m.MaxWidth = on ? double.PositiveInfinity : 560; b.CornerRadius = new CornerRadius(on ? 0 : 12); double room = Math.Max(96, Math.Min(260, F<Grid>("AudioPane").ActualHeight - 210)); if (F<Grid>("AudioPane").ActualHeight < 1) room = 260; b.Width = on ? Win.Width : room; b.Height = on ? Win.Height : room; F<FrameworkElement>("LyricPane").Visibility = Vis(!Pip && lyric != null && lyric.Count > 0);
        }
        void PlacePip() { if (pipBar == null || pipDrag) return; pipBar.Left = Win.Left; pipBar.Top = Win.Top; pipBar.Width = Win.Width; pipBar.Height = Win.Height; }
        void PipLabels() { if (pipBar == null) return; pipPlay.Content = Paused ? "\uE768" : "\uE769"; pipName.Text = Kind == Kind.Audio ? F<TextBlock>("AudioTitle").Text : PathNow == null ? "" : List[Index].Name; }
        void PipTick()
        {
            Win.POINT p; AioPlayer.Win.GetCursorPos(out p); Point q; try { q = Win.PointFromScreen(new Point(p.X, p.Y)); } catch { return; } bool over = q.X >= 0 && q.Y >= 0 && q.X < Win.ActualWidth && q.Y < Win.ActualHeight; if (over && Math.Abs(p.X - lastPt.X) + Math.Abs(p.Y - lastPt.Y) > 3) { moved = DateTime.UtcNow; lastPt = p; }
            bool show = pipDrag || MenuNow != null || (DateTime.UtcNow - moved).TotalSeconds < 2 || over && !Paused && (DateTime.UtcNow - moved).TotalSeconds < 3 || over && Paused; if (show && !pipBar.IsVisible) { pipBar.Show(); PlacePip(); } if (!show && pipBar.IsVisible) pipBar.Hide(); if (show) { PipLabels(); if (!pipSeek.IsMouseCaptured) { settingSeek = true; pipSeek.Maximum = Math.Max(0.1, Dur); pipSeek.Value = Pos; settingSeek = false; } }
        }

        // ---------- songs without a gap ----------
        // Shortly before a song ends the next one is given to the engine, which joins them without silence.
        int lined = -1; string linedPath;
        void LineUp()
        {
            if (Kind != Kind.Audio || Index < 0 || Dur <= 0 || List[Index].Live != null) return; double left = (Dur - Pos) / Math.Max(0.25, Speed);
            if (lined >= 0) { if (left > 12 || Ended || lined >= List.Count || List[lined].Path != linedPath || !S.Gapless || S.OnEnd == "one" || S.OnEnd == "stop" || sleepEnd) Unline(); return; }
            if (!S.Gapless || Paused || left > 8 || left < 0.4 || Dur < 3 || Slideshow || sleepEnd || S.OnEnd != "next" && S.OnEnd != "all") return; int n = Step(1, true, S.OnEnd == "all"); if (n < 0 || n == Index || List[n].Kind != Kind.Audio || List[n].Live != null || !File.Exists(List[n].Path)) return;
            lined = n; linedPath = List[n].Path; Engine.Cmd("loadfile", linedPath, "append", "-1", "start=none,speed=" + Mpv.N(chosen));
        }
        void Unline() { if (lined < 0) return; lined = -1; linedPath = null; Engine.Cmd("playlist-clear"); }
        bool TookOver() { if (lined < 0 || lined >= List.Count || List[lined].Path != linedPath) return false; int n = lined; lined = -1; linedPath = null; if (Index >= 0 && PathNow != null) Store.History[PathNow] = new Seen { Pos = 0, Dur = Dur, When = DateTime.UtcNow }; joined = true; barStep = true; try { PlayAt(n, true); } finally { joined = false; } return true; }
        bool joined;

        // ---------- media keys, taskbar ----------
        DateTime keyAt; string keyLast; void MediaKey(string k) { if (k == keyLast && (DateTime.UtcNow - keyAt).TotalMilliseconds < 200) return; keyLast = k; keyAt = DateTime.UtcNow; if (Dj != null && View == "dj") { if (k == "play") DeckPlay(Dj.Auto ? Dj.Main : Dj.A); return; } if (!M || Index < 0) return; switch (k) { case "play": PlayPause(); break; case "on": Engine.Set("pause", false); break; case "off": case "stop": Engine.Set("pause", true); break; case "next": Go(1); break; case "prev": Go(-1); break; case "fwd": SeekBy(S.SeekSmall); break; case "back": SeekBy(-S.SeekSmall); break; } }
        void BindKeys() { foreach (var x in new[] { "PLAYPAUSE play", "PLAY on", "PLAYONLY on", "PAUSEONLY off", "STOP stop", "NEXT next", "PREV prev", "FORWARD fwd", "REWIND back" }) { var p = x.Split(' '); Engine.Cmd("keybind", p[0], "script-message mediakey " + p[1]); } Engine.Message += a => { if (a.Length == 2 && a[0] == "mediakey") Ui(() => { if (!closing) MediaKey(a[1]); }); }; }
        ThumbButtonInfo tbPrev, tbPlay, tbNext; ImageSource icPlay, icPause; double tbShown = -1;
        static ImageSource Glyph(string g) { var t = new FormattedText(g, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface((FontFamily)Application.Current.Resources["Icons"], FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 16, Brushes.White, 1); var d = new DrawingImage(new GeometryDrawing(Brushes.White, null, t.BuildGeometry(new Point()))); d.Freeze(); return d; }
        void TaskbarShow()
        {
            if (closing) return; if (!M || !S.TaskbarControls) { if (Win.TaskbarItemInfo != null && tbPlay != null) { Win.TaskbarItemInfo.ProgressState = TaskbarItemProgressState.None; foreach (var b in new[] { tbPrev, tbPlay, tbNext }) b.Visibility = Visibility.Collapsed; tbShown = -1; } return; }
            if (tbPlay == null) { icPlay = Glyph("\uE768"); icPause = Glyph("\uE769"); Func<string, string, Action, ThumbButtonInfo> n = (g, d, a) => { var b = new ThumbButtonInfo { ImageSource = Glyph(g), Description = d }; b.Click += (s, e) => a(); return b; }; var i = new TaskbarItemInfo(); i.ThumbButtonInfos.Add(tbPrev = n("\uE892", "Previous", () => Go(-1))); i.ThumbButtonInfos.Add(tbPlay = n("\uE769", "Play or pause", PlayPause)); i.ThumbButtonInfos.Add(tbNext = n("\uE893", "Next", () => Go(1))); Win.TaskbarItemInfo = i; }
            if (tbPlay.Visibility != Visibility.Visible) foreach (var b in new[] { tbPrev, tbPlay, tbNext }) b.Visibility = Visibility.Visible; var ic = Paused ? icPlay : icPause; if (tbPlay.ImageSource != ic) tbPlay.ImageSource = ic; double v = Dur > 0 ? Pos / Dur : 0; var st = Dur <= 0 ? TaskbarItemProgressState.None : Paused ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.Normal; if (Win.TaskbarItemInfo.ProgressState != st) Win.TaskbarItemInfo.ProgressState = st; if (Math.Abs(v - tbShown) > 0.01) { tbShown = v; Win.TaskbarItemInfo.ProgressValue = v; }
        }

        // ---------- sleep timer ----------
        public DateTime SleepAt = DateTime.MaxValue; bool sleepEnd; public bool SleepAtEnd { get { return sleepEnd; } }
        public void Sleep(double minutes) { sleepEnd = minutes < 0; SleepAt = minutes > 0 ? DateTime.UtcNow.AddMinutes(minutes) : DateTime.MaxValue; if (sleepEnd) Unline(); Say(minutes > 0 ? "Playback stops in " + minutes + " minutes" : sleepEnd ? "Playback stops at the end of this file" : "Sleep timer off"); }
        void SleepTick() { if (DateTime.UtcNow < SleepAt) return; SleepAt = DateTime.MaxValue; if (M) Engine.Set("pause", true); if (Dj != null) { if (Dj.Auto) StopAuto(); Dj.A.Playing = Dj.B.Playing = Dj.Box.On = false; } foreach (var t in tubes.Values) t.Hush(); if (Cur != null) Cur.Leave(); Say("The sleep timer stopped playback"); }
        void FillSleep(ItemsControl m) { bool on = SleepAt != DateTime.MaxValue; foreach (var v in new[] { 15, 30, 45, 60, 90 }) { int x = v; Item(m, v + " minutes", false, () => Sleep(x)); } Item(m, "End of this file", sleepEnd, () => Sleep(-1)); Item(m, on ? "Off (" + Math.Max(1, Math.Round((SleepAt - DateTime.UtcNow).TotalMinutes)) + " min left)" : "Off", !on && !sleepEnd, () => Sleep(0)); }

        // ---------- minimized ----------
        // The picture is not worked out while nobody can see it; the sound goes on.
        string hiddenVid; DispatcherTimer hide;
        void Hidden(bool on)
        {
            if (hide == null) hide = Timer(2500, () => { hide.Stop(); if (Win.WindowState != WindowState.Minimized || Kind != Kind.Video || Paused || Index < 0 || hiddenVid != null) return; var t = OfType("video").FirstOrDefault(Sel); if (t == null || OfType("audio").Count == 0) return; hiddenVid = t["id"].ToString(); Engine.Set("vid", "no"); });
            hide.Stop(); if (on) hide.Start(); else if (hiddenVid != null) { Engine.Set("vid", hiddenVid); hiddenVid = null; }
        }
    }
}
