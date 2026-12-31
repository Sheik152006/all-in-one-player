// Tests for streaming sites, radio by city with its dial, and importing music folders.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace AioPlayer
{
    public static partial class Tests
    {
        static void SitesMath()
        {
            Action<string, string> own = (u, id) => { var l = Site.Link(u); Check("link " + u, l != null && Site.Of(l).Id == id, l); };
            own("https://www.youtube.com/watch?v=abc", "youtube"); own("youtu.be/abc", "youtube"); own("https://music.youtube.com/watch?v=abc", "ytmusic"); own("https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC?si=1", "spotify"); own("open.spotify.com/album/1", "spotify"); own("spotify:track:4uLU6hMCjMI75M1A2tKUQC", "spotify"); own("https://music.apple.com/in/album/x/123?i=5", "apple"); own("geo.music.apple.com/in/album/1", "apple");
            foreach (var bad in new[] { "https://evil.com/open.spotify.com", "https://open.spotify.com.evil.com/", "https://spotify.com@evil.com/", "javascript:alert(1)", "https://apple.com/", "https://music.apple.com:8080/", "hello world", "C:\\x.mp3", null, "" }) Check("not a site link: " + bad, Site.Link(bad) == null, Site.Link(bad));
            var sp = Site.Named("spotify"); var ap = Site.Named("apple"); var ym = Site.Named("ytmusic"); Check("search", sp.For("a r rahman") == "https://open.spotify.com/search/a%20r%20rahman" && ap.For("x & y").EndsWith("term=x%20%26%20y") && ym.For("") == ym.Home);
            Check("sign-in pages open inside", sp.Inside("https://accounts.spotify.com/en/login") && sp.Inside("https://accounts.google.com/o/oauth2") && sp.Inside("https://www.facebook.com/v18.0/dialog/oauth?x") && ap.Inside("https://idmsa.apple.com/x") && ym.Inside("https://accounts.google.co.in/x")); Check("other pages do not", !sp.Inside("https://www.facebook.com/share") && !sp.Inside("https://evil.com/") && !sp.Inside("http://open.spotify.com/") && !ap.Inside("https://accounts.google.com/") && !ym.Inside("https://notspotify.com/") && !sp.Inside("https://notspotify.com/"));
        }
        // Built-in lists of Indian radio and of free networks.
        // Every page: how long it takes to open, what it costs while shown, and what is given back.
        static void Pages()
        {
            var me = System.Diagnostics.Process.GetCurrentProcess(); Action<string, Action> look = (n, go) => { var w = System.Diagnostics.Stopwatch.StartNew(); go(); sh.Win.UpdateLayout(); System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(new Action(() => { }), System.Windows.Threading.DispatcherPriority.Loaded); double ms = w.Elapsed.TotalMilliseconds; Pump(2500); me.Refresh(); var c = me.TotalProcessorTime; Pump(1500); me.Refresh(); Console.WriteLine(string.Format("INFO {0,-16} opens in {1,4:0} ms, {2,4} MB, .NET {3,3} MB, cpu {4:0.0}%", n, ms, Mb, GC.GetTotalMemory(false) >> 20, (me.TotalProcessorTime - c).TotalMilliseconds / 15)); };
            look("library", () => sh.ShowView("library")); look("pictures folder", () => sh.GoFolder(media)); look("music", () => sh.ShowView("music")); look("radio", () => sh.ShowView("radio")); look("all of India", () => sh.GoRadio("in|Every Indian station")); look("dj", () => sh.ShowView("dj")); look("settings", () => sh.ShowSettings("Video")); look("library again", () => sh.ShowView("library")); look("radio again", () => sh.ShowView("radio")); look("music again", () => sh.ShowView("music")); look("library, last", () => sh.ShowView("library")); Pump(3000); Console.WriteLine("INFO rested " + Mb + " MB");
        }
        // Pictures above the seek bar of a 4K file: time, memory while used, and memory afterwards.
        static void Peek4k()
        {
            S.Resume = false; foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(media.TrimEnd('\\')), "hevc4k")))
            {
                sh.Open(new[] { f }); Until(() => sh.PathNow == f && sh.Pos > 0.3, 8); sh.Engine.Set("pause", true); Pump(2500); long m0 = Mb, top = 0; var l = new List<double>(); for (int i = 0; i < 8; i++) { var before = sh.PeekPicture; l.Add(PeekTime(0.5 + i * 1.1, () => sh.PeekPicture != null && sh.PeekPicture != before)); top = Math.Max(top, Mb); } sh.HidePeek(); int asked = Mb > 0 ? 0 : 1; long end = 0; for (int i = 0; i < 9; i++) { Pump(1000); top = Math.Max(top, Mb); end = Mb; }
                Console.WriteLine("INFO " + System.IO.Path.GetFileName(f) + ": before " + m0 + ", highest " + top + ", 9 s later " + end + " MB; pictures " + string.Join(" ", l.Select(x => x.ToString("0"))) + " ms");
            }
        }
        static double Gpu() { double g = 0; try { var c = new System.Diagnostics.PerformanceCounterCategory("GPU Process Memory"); foreach (var n in c.GetInstanceNames().Where(x => x.StartsWith("pid_" + System.Diagnostics.Process.GetCurrentProcess().Id + "_"))) g += new System.Diagnostics.PerformanceCounter("GPU Process Memory", "Shared Usage", n).RawValue / 1048576.0; } catch { } return g; }
        static void Vmem()
        {
            S.Resume = false; var o = Environment.GetEnvironmentVariable("AIO_OPTS") ?? ""; var f = Environment.GetEnvironmentVariable("AIO_FILE"); sh.Win.Width = 1457; Pump(500); double g0 = Gpu();
            Bg(() => { foreach (var x in o.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { var kv = x.Split('='); sh.Engine.SetWait(kv[0], kv[1]); } return 0; });
            sh.Open(new[] { f }); Until(() => sh.PathNow == f && sh.Pos > 0.3, 8); Pump(3500); double d = Num("frame-drop-count"); Pump(2000); Console.WriteLine("INFO [" + o + "] " + Mb + " MB, graphics " + Gpu().ToString("0") + " (before " + g0.ToString("0") + "), lost " + (Num("frame-drop-count") - d) + " " + Get("hwdec-current") + " " + Get("current-gpu-context") + " cache " + Get("demuxer-cache-duration"));
        }
        // 4K HEVC in the window and in full screen, without lost frames.
        static void Hevc4k()
        {
            S.Resume = false; foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(media.TrimEnd('\\')), "hevc4k")))
            {
                foreach (var full in new[] { false, true })
                {
                    sh.Open(new[] { f }); Until(() => sh.PathNow == f && sh.Pos > 0.3, 8); if (sh.Full != full) sh.SetFull(full); Pump(1300); double d = Num("frame-drop-count") + Num("decoder-frame-drop-count"), p = sh.Pos; Pump(3500); double lost = Num("frame-drop-count") + Num("decoder-frame-drop-count") - d, all = (sh.Pos - p) * Num("container-fps"); var n = System.IO.Path.GetFileName(f) + (full ? ", full screen " : ", window ") + Get("osd-width") + "x" + Get("osd-height");
                    Console.WriteLine("INFO " + n + ": lost " + lost + " of " + all.ToString("0") + ", " + Get("hwdec-current") + ", " + Mb + " MB"); if (Get("hwdec-current") != "no") Check(n + " keeps up", lost <= all * 0.05, lost); Check(n + " colour filter", Get("cscale") == "bilinear" && Get("dscale") == (Num("container-fps") > 45 || Math.Abs(Num("width") / Num("osd-width") - 2) < 0.05 ? "bilinear" : "hermite"));
                }
                sh.SetFull(false);
            }
            OpenWait("clip h264.mp4"); Check("smaller videos keep the fine filter", Until(() => Get("cscale") == "lanczos" && Get("dscale") == "hermite" && Get("correct-downscaling") == "yes", 3)); sh.Open(new[] { M("pic.jpg") }); Pump(6000); Console.WriteLine("INFO memory on a photo afterwards " + Mb + " MB"); Check("memory is given back", Mb < 420, Mb);
        }
        // Every kind of HEVC file: opens, moves, and who decodes it.
        static void Hevc()
        {
            var dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(media.TrimEnd('\\')), "hevc"); var me = System.Diagnostics.Process.GetCurrentProcess(); var bad = new List<string>();
            foreach (var f in System.IO.Directory.GetFiles(dir).OrderBy(x => x))
            {
                var n = System.IO.Path.GetFileName(f); bool known = Media.Of(f) == Kind.Video; sh.Open(new[] { f }); bool ok = Until(() => sh.PathNow == f && sh.Pos > 0.3, 8); if (!ok || !known) { bad.Add(n + (known ? "" : " unknown type")); Console.WriteLine("INFO " + n + " FAILED known " + known); continue; }
                Pump(600); me.Refresh(); var c = me.TotalProcessorTime; var w = System.Diagnostics.Stopwatch.StartNew(); double p = sh.Pos; Pump(2200); me.Refresh(); double cpu = (me.TotalProcessorTime - c).TotalMilliseconds / w.Elapsed.TotalMilliseconds * 100, rate = (sh.Pos - p) / w.Elapsed.TotalSeconds;
                Console.WriteLine(string.Format("INFO {0,-20} {1,-12} {2,-14} cpu {3,4:0}% of a core, dropped {4}+{5}, speed {6:0.00}, {7} MB, {8}", n, Get("hwdec-current"), Get("video-params/pixelformat"), cpu, Get("frame-drop-count"), Get("decoder-frame-drop-count"), rate, me.PrivateMemorySize64 >> 20, Get("video-codec")));
            }
            Check("every HEVC file plays", bad.Count == 0, string.Join(", ", bad));
        }
        static void NetsLive()
        {
            Check("every network has its own name", Nets.All.Select(n => n.Name).Distinct().Count() == Nets.All.Length && Nets.All.All(n => n.Ask.Length > 0)); sh.ShowView("radio"); Until(() => sh.StationsShown.Count > 0, 25);
            sh.GoRadio("in"); Check("page of Indian radio", sh.StationsShown.Count == Nets.All.Count(n => n.India) && sh.StationsShown.All(s => s.Go != null)); Shot("n1-india"); sh.GoRadio("net"); Check("page of networks", sh.StationsShown.Count == Nets.All.Count(n => !n.India)); Shot("n2-nets"); sh.F<TextBox>("RadioSearch").Text = "bbc"; Check("a network is found by name", Until(() => sh.StationsShown.Count == 1, 3));
            Func<string, int, bool> fill = (k, min) => { sh.GoRadio(k); return Until(() => !sh.F<TextBlock>("RadioNote").Text.StartsWith("Loading") && sh.StationsShown.Count >= min && sh.StationsShown[0].Url != null, 30); };
            int few = 0; foreach (var n in Nets.All) { bool ok = fill((n.India ? "in|" : "net|") + n.Name, 1) && sh.StationsShown.All(s => s.Url != null) && sh.StationsShown.Select(s => s.Url).Distinct().Count() == sh.StationsShown.Count; if (!ok) { few++; Console.WriteLine("INFO empty: " + n.Name); } else Console.WriteLine("INFO " + n.Name + " " + sh.StationsShown.Count + ": " + string.Join(", ", sh.StationsShown.Take(4).Select(s => s.Name))); } Check("every list has stations", few == 0, few);
            Check("Tamil", fill("in|Tamil", 100)); Shot("n3-tamil"); foreach (var w in new[] { "Hello FM", "Mirchi", "Suryan", "Big FM", "Radio City" }) Check("Tamil has " + w, sh.StationsShown.Any(s => s.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)); sh.F<TextBox>("RadioSearch").Text = "suryan"; Check("search in the list", Until(() => sh.StationsShown.Count > 0 && sh.StationsShown.Count < 10, 5), sh.StationsShown.Count);
        }
        static void NetsPlay()
        {
            sh.ShowView("radio"); Until(() => sh.StationsShown.Count > 0, 25); int heard = 0, tried = 0; foreach (var k in new[] { "in|Tamil", "in|Malayalam", "in|Akashvani", "net|SomaFM", "net|Radio Paradise" }) { sh.GoRadio(k); Until(() => !sh.F<TextBlock>("RadioNote").Text.StartsWith("Loading") && sh.StationsShown.Count > 1 && sh.StationsShown[0].Url != null, 30); for (int i = 0; i < 2; i++) { tried++; sh.PlayStations(sh.StationsShown.ToList(), i); bool ok = Until(() => sh.Pos > 0.6, 9); if (ok) heard++; Console.WriteLine("INFO " + k + " " + sh.StationsShown[i].Name + (ok ? " plays" : " silent") + " " + sh.View); } } Check("stations play in the player itself", heard >= 7 && sh.View == "radio", heard + " of " + tried);
        }
        static void SitesLive()
        {
            foreach (var id in new[] { "spotify", "ytmusic", "apple" })
            {
                sh.GoSite(id); Tube t = sh.Cur; bool up = Until(() => t.Loaded || t.Problem != "", 40); Check(id + " opens", up && t.Problem == "" && sh.View == "youtube" && Site.Of(t.Address) == t.Site, t.Address + " " + t.Problem); Check(id + " names", sh.F<TextBlock>("TitleText").Text == t.Site.Name && sh.F<ComboBox>("TubePick").SelectedIndex == Array.IndexOf(Site.All, t.Site) && sh.F<TextBlock>("TubeHint").Text.Contains(t.Site.Name)); Pump(4000);
                Console.WriteLine("INFO " + id + " title: " + Js("document.title", t) + ", protected music: " + Js("(async function(){var r=[];for(var k of ['com.widevine.alpha','com.microsoft.playready.recommendation']){try{await navigator.requestMediaKeySystemAccess(k,[{initDataTypes:['cenc'],audioCapabilities:[{contentType:'audio/mp4;codecs=\"mp4a.40.2\"'}]}]);r.push(k)}catch(e){r.push('no '+k)}}return r.join(', ')})()", t)); TubeShot(t, "site-" + id);
                Check(id + " notes sounds", Js("Array.isArray(window.__aioMedia)", t) == "true");
            }
            Check("only one page shows", sh.F<Grid>("TubeSlot").Children.OfType<Microsoft.Web.WebView2.Wpf.WebView2>().Count(w => w.Visibility == Visibility.Visible) == 1); Shot("site-page");
            // a sound made by the page stops the player, and the player stops the page's sound
            OpenPath(Mus("Beta/one.mp3")); Engine0("pause", false); sh.GoSite("spotify"); var c = sh.Cur; Pump(800); Check("opening a music site keeps the song", !sh.Paused);
            Js("(function(){var a=new AudioContext(),o=a.createOscillator(),d=a.createMediaStreamDestination(),g=a.createGain();g.gain.value=0.02;o.connect(g);g.connect(d);o.start();var m=new Audio();m.srcObject=d.stream;window.__t=m;return m.play().then(function(){return 'ok'},function(e){return ''+e})})()", c); Check("the site's sound stops the player", Until(() => sh.Paused && c.Sounding, 6), sh.Paused + " " + c.Sounding);
            sh.ShowView("library"); Pump(1000); Check("music goes on after leaving", c.Sounding); Engine0("pause", false); Check("the player stops the site's sound", Until(() => !c.Sounding, 6)); Check("and plays", !sh.Paused);
        }
        static void Engine0(string p, bool v) { sh.Engine.Set(p, v); Until(() => sh.Paused == v, 3); }
        static string Js(string code, Tube t) { string r = null; t.Core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "expression", code }, { "awaitPromise", true }, { "returnByValue", true }, { "userGesture", true } })).ContinueWith(x => r = x.IsFaulted ? "failed " + x.Exception.InnerException.Message : x.Result); Until(() => r != null, 15); if (r == null || r.StartsWith("failed")) return r; var d = Web.Js.Deserialize<Dictionary<string, object>>(r); object v; var o = (Dictionary<string, object>)d["result"]; return o.TryGetValue("value", out v) ? (v is bool ? v.ToString().ToLower() : v + "") : r; }
        static void TubeShot(Tube t, string n) { using (var f = File.Create(Path.Combine(outDir, n + ".png"))) { var k = t.Core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, f); Until(() => k.IsCompleted, 10); } }

        static void CityMath()
        {
            Check("cities", City.All.Count == 173 && City.All.All(c => Math.Abs(c.Lat) <= 90 && Math.Abs(c.Lon) <= 180 && c.Name != ""), City.All.Count); Check("Kochi is there", City.All.Any(c => c.Name.StartsWith("Kochi")));
            Action<string, double> f = (n, w) => Check("frequency in “" + n + "”", Math.Abs(Dial.Frequency(n) - w) < 0.001, Dial.Frequency(n)); f("Red FM 93.5", 93.5); f("Radio Mango 91.9 FM", 91.9); f("Club FM 94,3", 94.3); f("AIR 107.5MHz", 107.5); f("98 FM", 98); f("FM 104", 104); f("Radio 90", 0); f("Hits 1998", 0); f("90s Pop", 0); f("Radio 192.5", 0); f("Station 109.4", 0); f("", 0); f("Top 100", 0);
            var l = new[] { "A 93.5", "Net B", "C 91.9 FM", "D 93.5", "E 104.8 & 91.9" }.Select((n, i) => new Station { Name = n, Url = "http://x/" + i }).ToList(); var p = Dial.Place(l); Check("only known frequencies are on the dial", p.Count == 3 && p[0].At == 91.9 && p[1].S.Name == "A 93.5" && p[2].At == 104.8, p.Count); Check("a name with two frequencies", Dial.Tells("E 104.8 & 91.9", 91.9) && Dial.Tells("E 104.8 & 91.9", 104.8) && !Dial.Tells("E 104.8", 104.9));
            Action<string, double> rd = (n, w) => Check("typed “" + n + "”", Math.Abs(OnAir.Read(n) - w) < 0.001, OnAir.Read(n)); rd("93.5", 93.5); rd(" 93,5 FM", 93.5); rd("101.55 MHz", 101.55); rd("108", 108); rd("87.5", 87.5); rd("AM 1010", 1010); rd("720 kHz", 720); rd("87.4", 0); rd("108.1", 0); rd("1711", 0); rd("abc", 0); rd("", 0); rd("9", 0); Check("AM names", OnAir.Fits("WINS 1010 AM", 1010) && OnAir.Fits("AM 1010", 1010) && !OnAir.Fits("Hits 1010", 1010) && !OnAir.Fits("AM 10101", 1010)); Check("home country", OnAir.Home("Kochi, India|9.9|76.2") == "India" && OnAir.Home("X, Texas, United States|1|1") == "The United States Of America" && OnAir.Home("") != "", OnAir.Home(""));
            var h = new Hiss(() => 0.01); h.Set(1); Pump(300); h.Stop(); Pump(300); Check("the hiss ends", !h.On);
        }
        static void CityLive()
        {
            sh.ShowView("radio"); Until(() => sh.StationsShown.Count > 0, 25); sh.GoRadio("city"); Check("cities are listed", sh.StationsShown.Count == 173); Shot("c1-cities"); sh.F<TextBox>("RadioSearch").Text = "Thodupuzha"; Check("another town is found", Until(() => sh.StationsShown.Any(s => s.Name.StartsWith("Thodup")), 15), sh.StationsShown.Count); sh.GoRadio(City.All.First(c => c.Name.StartsWith("Kochi")).Go); Check("stations of Kochi", Until(() => sh.StationsShown.Count > 3 && sh.StationsShown[0].Url != null, 40), sh.StationsShown.Count + ": " + string.Join(", ", sh.StationsShown.Take(8).Select(s => s.Name + " [" + s.Note + "]"))); Check("the dial shows", sh.F<Border>("DialRow").IsVisible); Pump(300); Shot("c2-kochi");
            var d = sh.Tuner; Func<double, bool> on = f => Until(() => sh.Tuned == f && sh.PathNow == sh.OnThisFrequency[0].Url || sh.Tuned == f && sh.OnThisFrequency.Any(x => x.Url == sh.PathNow), 20); Func<bool> hears = () => Until(() => sh.Pos > 0.5, 45); int plays = 0;
            foreach (var f in new[] { 93.5, 87.7, 104.1 }) { d.Grab(d.PlaceOf(f)); Pump(120); d.Let(); Check("dragged to " + f, on(f) && sh.View == "radio" && Math.Abs(d.Needle - f) < 0.03 && sh.F<TextBlock>("DialFreq").Text == OnAir.Text(f), sh.F<TextBlock>("DialFreq").Text + " " + sh.F<TextBlock>("DialName").Text + ", " + sh.OnThisFrequency.Count); Check("all of them name " + f, sh.OnThisFrequency.All(x => Dial.Tells(x.Name, f))); bool h = hears(); if (h) plays++; Console.WriteLine("INFO " + f + " " + sh.F<TextBlock>("DialName").Text + (h ? " plays" : " did not answer")); if (f == 93.5) Shot("c3-tuned"); }
            sh.F<TextBox>("DialGo").Text = "98.3"; Press("BtnDialGo"); Check("typed 98.3", on(98.3) && Until(() => Math.Abs(d.Needle - 98.3) < 0.03, 3), sh.F<TextBlock>("DialName").Text); if (hears()) plays++; sh.F<TextBox>("DialGo").Text = "1010"; sh.TuneTyped(); Check("typed AM 1010", on(1010), sh.F<TextBlock>("DialName").Text); if (hears()) plays++; Check("real sound comes", plays >= 4, plays + " of 5"); sh.F<TextBox>("DialGo").Text = "12"; sh.TuneTyped(); Check("a wrong number changes nothing", sh.Tuned == 1010);
            Until(() => d.Marks.Count > 5, 20); double was = d.Aim; Press("BtnDialUp"); Check("next station up", Until(() => d.Aim > was && sh.Tuned == d.Aim, 20), d.Aim); Press("BtnDialDown"); Check("and down", Until(() => d.Aim <= was && sh.Tuned == d.Aim, 20), d.Aim); Press("BtnDialScan"); Check("scan runs", sh.Scanning); Press("BtnDialScan"); Check("scan stops", !sh.Scanning);
            sh.GoRadio("loved"); Check("the dial stays for an empty list", sh.F<Border>("DialRow").IsVisible); Check("the city stays in the side list", All<Button>(sh.F<StackPanel>("RadioNav")).Any(b => NameOf(b) == "Kochi" || All<TextBlock>(b).Any(x => x.Text.StartsWith("Kochi"))));
        }

        static void Folders()
        {
            var root = Path.Combine(outDir, "import " + Process.GetCurrentProcess().Id); var src = Directory.GetFiles(media).Where(f => Media.Of(f) == Kind.Audio).Take(4).ToArray(); int i = 0; foreach (var d in new[] { "Mal", "Mal\\Album 1", "Mal\\Album 2", "Tam" }) { Directory.CreateDirectory(Path.Combine(root, d)); File.Copy(src[i % src.Length], Path.Combine(root, d, "Song " + ++i + Path.GetExtension(src[(i - 1) % src.Length])), true); }
            S.MusicFolders = new List<string> { Path.Combine(root, "Mal\\Album 1") }; sh.ShowView("music"); Until(() => sh.SongsShown.Count == 1 && !sh.Music.Scanning, 15); Check("one folder to begin with", sh.SongsShown.Count == 1); sh.ImportMusic(new[] { Path.Combine(root, "Mal") }); Check("a whole folder comes in", Until(() => sh.SongsShown.Count == 3, 15), sh.SongsShown.Count); Check("the folder inside it is not kept twice", sh.MusicFolders.Count == 1 && sh.MusicPlace.StartsWith("folders|") && sh.F<TextBlock>("MusicTitle").Text == "Mal", sh.F<TextBlock>("MusicTitle").Text); Until(() => !sh.Music.Scanning, 10);
            sh.ImportMusic(new[] { Path.Combine(root, "Mal\\Album 2") }); Until(() => !sh.Music.Scanning, 10); Check("a folder already inside", sh.MusicFolders.Count == 1 && sh.SongsShown.Count == 1); sh.ImportMusic(new[] { Path.Combine(root, "Tam"), Path.Combine(root, "Mal") }); Until(() => !sh.Music.Scanning, 10); Pump(300); var g = sh.F<ListBox>("Groups"); Check("folders view", sh.MusicPlace == "folders" && g.Items.Count == 4, g.Items.Count); Shot("f1-folders"); g.SelectedIndex = 0; Check("originals stay", Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length == 4);
        }
    }
}
