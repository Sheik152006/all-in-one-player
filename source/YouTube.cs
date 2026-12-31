// The YouTube page: the real youtube.com, shown by Microsoft's WebView2 (the engine of Edge, part of Windows 11).
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AioPlayer
{
    public static class TubeLink
    {
        public const string Home = "https://www.youtube.com/";
        static bool Under(string host, string d) { return host == d || host.EndsWith("." + d); }
        static bool Site(string h) { return Under(h, "youtube.com") || h == "youtu.be" || Under(h, "youtube-nocookie.com"); }
        static Uri Web(string s) { Uri u; return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") && u.UserInfo == "" ? u : null; }
        // A link to YouTube as an https address, or null for anything else.
        public static string Of(string s)
        {
            if (s == null) return null; s = s.Trim(); if (s.Length < 8 || s.Length > 2000 || s.Any(c => char.IsWhiteSpace(c) || c == '\\')) return null;
            if (Regex.IsMatch(s, @"^([a-z0-9-]+\.)*(youtube\.com|youtu\.be|youtube-nocookie\.com)([/?#]|$)", RegexOptions.IgnoreCase)) s = "https://" + s;
            var u = Web(s); if (u == null || !Site(u.Host.ToLowerInvariant()) || !u.IsDefaultPort) return null; return "https://" + u.Host + u.PathAndQuery + u.Fragment;
        }
        // Words become a search.
        public static string For(string s) { s = (s ?? "").Trim(); return s == "" ? Home : Of(s) ?? Home + "results?search_query=" + Uri.EscapeDataString(s); }
        // What may open inside the player: YouTube, and Google's own pages for signing in and consent. Everything else belongs in the browser.
        public static bool Inside(string s)
        {
            if (s == "about:blank") return true; var u = Web(s); if (u == null || u.Scheme != "https") return false; var h = u.Host.ToLowerInvariant(); if (Site(h)) return !(Under(h, "youtube.com") && u.AbsolutePath == "/redirect");
            return h == "accounts.google.com" || h == "consent.google.com" || h == "myaccount.google.com" || h == "accounts.youtube.com" || h == "gds.google.com" || Regex.IsMatch(h, @"^accounts\.google\.(co\.|com\.)?[a-z]{2,3}$");
        }
        public static bool Outside(string s) { return Web(s) != null; }
    }

    public class Tube : IDisposable
    {
        readonly Shell shell; readonly Grid slot; readonly string dir; WebView2 web; CoreWebView2 core; bool loading, gone; string wanted; ulong newest; readonly DispatcherTimer rest;
        public event Action Changed; public string Problem = ""; public bool Loaded; public string LastOutside; public Action<string> Browser = u => Process.Start(new ProcessStartInfo(u) { UseShellExecute = true });
        public readonly Site Site; public Tube(Shell shell, Grid slot, string dir, Site site = null) { Site = site ?? Site.All[0]; this.shell = shell; this.slot = slot; this.dir = dir; rest = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) }; rest.Tick += (s, e) => Away(); }
        public CoreWebView2 Core { get { return core; } } public bool Busy { get { return loading; } }
        // After the web engine has stopped, everything it is asked for fails, until the page is opened again.
        T Ask<T>(Func<CoreWebView2, T> f, T no) { var c = core; if (c == null) return no; try { return f(c); } catch { return no; } }
        public bool CanBack { get { return Ask(c => c.CanGoBack, false); } } public bool CanForward { get { return Ask(c => c.CanGoForward, false); } }
        public string Address { get { return Ask(c => c.Source, wanted); } } int fell; DateTime fellAt;
        bool Here { get { return shell.View == "youtube" && (shell.Cur == this || shell.Cur == null); } } public bool Sounding { get { try { return core != null && core.IsDocumentPlayingAudio; } catch { return false; } } }
        public void Show(bool on) { if (web != null) web.Visibility = on && Problem == "" ? Visibility.Visible : Visibility.Collapsed; }
        public async void Hush() { try { if (core != null) await core.ExecuteScriptAsync(Quiet); } catch { } }
        // Some players keep their sound outside the page, so every sound that starts is noted and can be paused later.
        const string Watch = "(function(){var p=HTMLMediaElement.prototype.play,l=[];Object.defineProperty(window,'__aioMedia',{value:l});HTMLMediaElement.prototype.play=function(){if(l.indexOf(this)<0)l.push(this);return p.apply(this,arguments)}})()";
        void Tell() { var c = Changed; if (c != null) c(); }
        void Trouble(string s) { Problem = s; if (web != null) web.Visibility = s == "" && (shell.Cur == null || shell.Cur == this) ? Visibility.Visible : Visibility.Collapsed; Tell(); }

        public void Go(string address) { wanted = address; Problem = ""; if (core != null) try { web.Visibility = Visibility.Visible; core.Navigate(address); Tell(); return; } catch (Exception ex) { shell.Store.Log("YouTube: " + ex.Message); Drop(); wanted = address; } Start(); }
        async void Start()
        {
            if (loading || gone) return; loading = true; Tell();
            try
            {
                await Dispatcher.Yield(DispatcherPriority.Background); if (gone) return;   // the web view refuses to start before the app's message loop runs, as when the app is opened with a link
                Directory.CreateDirectory(dir); var env = await CoreWebView2Environment.CreateAsync(null, dir); if (gone) return;
                web = new WebView2(); web.DefaultBackgroundColor = shell.Dark ? System.Drawing.Color.FromArgb(15, 15, 15) : System.Drawing.Color.White; slot.Children.Insert(0, web); await web.EnsureCoreWebView2Async(env); if (gone) return; core = web.CoreWebView2;
                var s = core.Settings; s.AreDevToolsEnabled = false; s.IsStatusBarEnabled = false; s.AreHostObjectsAllowed = false; s.IsWebMessageEnabled = false; Theme();
                core.NavigationStarting += (o, e) => { if (Site.Inside(e.Uri)) { newest = e.NavigationId; return; } e.Cancel = true; Out(e.Uri); };
                core.NewWindowRequested += (o, e) => { if (Site.Music && e.IsUserInitiated && Site.Signs(e.Uri)) return; e.Handled = true; if (Site.Inside(e.Uri)) core.Navigate(e.Uri); else Out(e.Uri); };
                core.NavigationCompleted += async (o, e) =>
                {
                    loading = false; Loaded = e.IsSuccess || Loaded; if (e.IsSuccess) { if (Problem != "") Trouble(""); else Tell(); return; }
                    // YouTube reloads itself on a first visit, which ends the page before it. Only a page that nothing replaced has failed.
                    var x = e.WebErrorStatus; ulong id = e.NavigationId; if (x == CoreWebView2WebErrorStatus.ConnectionAborted) await Task.Delay(1500); if (gone || core == null || id != newest) return;
                    if (x == CoreWebView2WebErrorStatus.OperationCanceled || x == CoreWebView2WebErrorStatus.Unknown && e.HttpStatusCode == 0 && Loaded) { Tell(); return; }
                    if (e.HttpStatusCode >= 400) { Tell(); return; }   // YouTube shows its own page for these
                    Trouble(x == CoreWebView2WebErrorStatus.HostNameNotResolved || x == CoreWebView2WebErrorStatus.Disconnected || x == CoreWebView2WebErrorStatus.CannotConnect || x == CoreWebView2WebErrorStatus.ConnectionAborted || x == CoreWebView2WebErrorStatus.ConnectionReset || x == CoreWebView2WebErrorStatus.ServerUnreachable || x == CoreWebView2WebErrorStatus.Timeout ? Site.Name + " could not be reached. Check the internet connection, then try again." : Site.Name + " could not be opened (" + x + ").");
                };
                core.HistoryChanged += (o, e) => Tell(); core.ContainsFullScreenElementChanged += (o, e) => shell.TubeFullScreen(Ask(c => c.ContainsFullScreenElement, false));
                core.ProcessFailed += (o, e) => { if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) { shell.Store.Log("YouTube: the web engine stopped"); shell.Ui(() => { Drop(); Trouble("The web engine stopped."); }); } else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) shell.Ui(() =>
                {
                    // A page that falls over again and again is not opened for ever.
                    if (core == null) return; if ((DateTime.UtcNow - fellAt).TotalMinutes > 2) fell = 0; fellAt = DateTime.UtcNow; if (++fell > 3) { shell.Store.Log("YouTube: the page stopped several times"); Drop(); Trouble("The page stopped several times. Try again in a moment."); return; } try { core.Reload(); } catch { Drop(); Trouble("The web engine stopped."); }
                }); };
                if (Site.Music) { await core.AddScriptToExecuteOnDocumentCreatedAsync(Watch); if (gone || core == null) return; core.IsDocumentPlayingAudioChanged += (o, e) => { if (Sounding) shell.Ui(shell.SiteSounds); }; }
                core.Navigate(wanted); Show(shell.Cur == null || shell.Cur == this); if (Here) web.Focus();
            }
            catch (Exception ex)
            {
                loading = false; if (gone) return; shell.Store.Log("YouTube: " + ex); Drop();
                Trouble(ex is WebView2RuntimeNotFoundException ? "Microsoft Edge WebView2, a part of Windows this page needs, is missing on this PC." : "The " + Site.Name + " page could not start: " + ex.Message);
            }
        }
        void Drop() { shell.TubeFullScreen(false); core = null; if (web != null) { slot.Children.Remove(web); try { web.Dispose(); } catch { } web = null; } loading = false; Loaded = false; }
        void Out(string u) { LastOutside = u; if (!TubeLink.Outside(u)) return; try { Browser(u); } catch (Exception ex) { shell.Store.Log("YouTube link: " + ex.Message); } }
        public void Theme() { Ask(c => { c.Profile.PreferredColorScheme = shell.Dark ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light; return true; }, false); }
        public void Back() { if (CanBack) core.GoBack(); } public void Forward() { if (CanForward) core.GoForward(); }
        public void Reload() { fell = 0; if (core == null || Problem != "") Go(Address ?? Site.Home); else try { core.Reload(); } catch { var a = Address; Drop(); Go(a ?? Site.Home); } }
        public void Focus() { if (web != null && web.IsVisible) web.Focus(); }

        // Leaving the page pauses its video; a little later the page sleeps and gives its memory back.
        // A video in its own small window goes on, and is paused when that window is closed. After five minutes the web engine itself is let go.
        DateTime left; bool asleep; string stay;
        const string Quiet = "if(document.fullscreenElement)document.exitFullscreen();document.querySelectorAll('video').forEach(function(v){v.pause()});(window.__aioMedia||[]).forEach(function(v){v.pause()})", Where = "(function(){var v=document.querySelector('video.html5-main-video');return location.pathname=='/watch'&&v&&v.currentTime>5&&!v.ended?Math.floor(v.currentTime):0})()";
        public async Task<bool> InPip() { if (core == null) return false; try { return await core.ExecuteScriptAsync("!!document.pictureInPictureElement") == "true"; } catch { return false; } }
        public async void Leave() { if (core == null) return; left = DateTime.UtcNow; asleep = false; rest.Stop(); rest.Start(); if (Site.Music && Sounding || await InPip()) return; try { if (core != null && !Here) await core.ExecuteScriptAsync(Quiet); } catch { } }
        async void Away()
        {
            if (core == null || Here) { rest.Stop(); return; } if (asleep) { if ((DateTime.UtcNow - left).TotalMinutes >= RestAfter) { rest.Stop(); wanted = stay ?? wanted; Drop(); } return; }
            if (Site.Music && Sounding || await InPip()) { left = DateTime.UtcNow; return; }
            try { if (core == null || Here) return; await core.ExecuteScriptAsync(Quiet); int at; int.TryParse(await core.ExecuteScriptAsync(Where), out at); if (core == null || Here) return; stay = Site.Link(core.Source); if (stay != null && at > 0 && !Site.Music) stay = Regex.Replace(stay, "[&]t=[^&#]*", "") + "&t=" + at + "s"; core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; asleep = true; await core.TrySuspendAsync(); } catch { asleep = true; }
        }
        public double RestAfter = 5;
        // Asked through the page's own tools, because a page may open the small window only when somebody clicks.
        public async void TogglePip()
        {
            if (core == null) return; string r = ""; try { r = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", "{\"userGesture\":true,\"awaitPromise\":true,\"returnByValue\":true,\"expression\":\"(function(){if(document.pictureInPictureElement){return document.exitPictureInPicture().then(function(){return 'off'})}var v=Array.prototype.filter.call(document.querySelectorAll('video'),function(v){return v.videoWidth>0&&v.offsetWidth>0})[0];if(!v)return 'none';v.disablePictureInPicture=false;return v.requestPictureInPicture().then(function(){return 'on'},function(e){return 'no '+e.message})})()\"}"); } catch (Exception ex) { r = ex.Message; }
            PipAnswer = r; if (r.Contains("\"none\"")) shell.Say("Open a video first"); else if (!r.Contains("\"on\"") && !r.Contains("\"off\"")) { shell.Store.Log("YouTube small window: " + r); shell.Say("This video cannot be shown in a small window"); }
        }
        public string PipAnswer = "";
        public void Enter() { rest.Stop(); asleep = false; if (core == null) return; try { if (core.IsSuspended) core.Resume(); core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; } catch { } }
        public async Task<bool> Forget()
        {
            if (core != null) { await core.Profile.ClearBrowsingDataAsync(); core.Navigate(Site.Home); return true; }
            return await Task.Run(() => { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); return true; } catch { return false; } });
        }
        public void Dispose() { gone = true; rest.Stop(); Drop(); }
    }

    public partial class Shell
    {
        public Tube YouTube; public bool TubeFull; WindowState tubeBefore; string TubeDir { get { return Path.Combine(Store.Dir, "youtube"); } }
        void WireTube()
        {
            WireSites(); Click("BtnYouTube", () => GoSite("youtube")); Click("BtnTubeBack", () => Cur.Back()); Click("BtnTubeFwd", () => Cur.Forward()); Click("BtnTubeReload", () => Cur.Reload()); Click("BtnTubeHome", () => Cur.Go(Cur.Site.Home)); Click("BtnTubeRetry", () => Cur.Reload());
            Click("BtnTubePip", () => Cur.TogglePip()); Click("BtnTubeOut", () => { var a = Cur.Address; if (a != null && TubeLink.Outside(a)) { Cur.Leave(); try { Cur.Browser(a); } catch { } } });
            var box = F<TextBox>("TubeBox"); AutomationProperties.SetName(box, "Link or search"); box.TextChanged += (s, e) => F<TextBlock>("TubeHint").Visibility = Vis(box.Text == ""); box.KeyDown += (s, e) => { if (e.Key != Key.Enter) return; e.Handled = true; var t = box.Text; box.Text = ""; OpenTube(Site.Named(TubeSite).For(t)); };
        }
        public void OpenTube(string address) { if (Edit != null) { Edit.Leave(() => { Edit.Close(); OpenTube(address); }); return; } tubeNext = address; var to = Site.Of(address); if (to != null) PickSite(to.Id); if (View != "youtube") ShowView("youtube"); else EnterTube(); }
        string tubeNext;
        void EnterTube()
        {
            StopSlides(); var site = Site.Named(TubeSite); if (!site.Music) { DjQuiet(); SitesQuiet(); } if (!site.Music && (Kind == Kind.Video || Kind == Kind.Audio) && !Paused) Engine.Set("pause", true);
            var w = MakeTube(TubeSite); foreach (var x in tubes) x.Value.Show(x.Value == w); ShowSite(); w.Enter(); var a = tubeNext; tubeNext = null; if (a != null) w.Go(a); else if (w.Core == null && !w.Busy) w.Go(w.Address ?? site.Home); TubeBar();
        }
        void TubeBar()
        {
            if (closing || Cur == null) return; F<Button>("BtnTubeBack").IsEnabled = Cur.CanBack; F<Button>("BtnTubeFwd").IsEnabled = Cur.CanForward; bool bad = Cur.Problem != "";
            F<FrameworkElement>("TubeProblem").Visibility = Vis(bad || !Cur.Loaded); F<TextBlock>("TubeText").Text = bad ? Cur.Problem : "Opening " + Cur.Site.Name + "\u2026"; F<Button>("BtnTubeRetry").Visibility = Vis(bad);
        }
        public void TubeFullScreen(bool on)
        {
            if (on == TubeFull || on && View != "youtube") return; TubeFull = on;
            if (on) { tubeBefore = Win.WindowState; RememberWindow(); if (Win.WindowState == WindowState.Maximized) Win.WindowState = WindowState.Normal; Win.WindowStyle = WindowStyle.None; Win.ResizeMode = ResizeMode.NoResize; Win.WindowState = WindowState.Maximized; }
            else { Win.WindowState = WindowState.Normal; Win.ResizeMode = ResizeMode.CanResize; Win.WindowStyle = WindowStyle.SingleBorderWindow; Win.WindowState = tubeBefore; }
            Layout();
        }
        public async void ForgetTube() { var t = tubes.Values.FirstOrDefault(x => x.Core != null) ?? MakeTube("youtube"); t.Enter(); bool ok; try { ok = await t.Forget(); foreach (var x in tubes.Values) if (x != t && x.Core != null) x.Reload(); } catch (Exception ex) { Store.Log("YouTube data: " + ex.Message); ok = false; } Say(ok ? "Site data cleared" : "Some YouTube data is still in use. Close the app, open it and try again"); }
        static string ClipLink() { try { return Clipboard.ContainsText() ? Site.Link(Clipboard.GetText()) : null; } catch { return null; } }
    }
}
