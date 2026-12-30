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
            var l = Enumerable.Range(0, 60).Select(i => new Station { Name = i % 3 == 0 ? "S" + (char)(65 + i / 3) + " " + (90 + i / 6 * 0.7).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "Net " + (char)(65 + i % 26), Url = "http://x/" + i }).ToList(); var p = Dial.Place(l); Check("every station has its own place", p.Count == 60 && p.Select(m => m.At).Distinct().Count() == 60 && p.All(m => m.At >= 87.5 && m.At <= 108)); Check("real frequencies are kept", p.Where(m => m.Real).All(m => Math.Abs(Dial.Frequency(m.S.Name) - m.At) < 0.051) && p.Count(m => m.Real) >= 10, p.Count(m => m.Real)); Check("a hundred fit", Dial.Place(Enumerable.Range(0, 150).Select(i => new Station { Name = "N", Url = "u" + i })).Count == 100);
            var h = new Hiss(() => 0.01); h.Set(1); Pump(300); h.Stop(); Pump(300); Check("the hiss ends", !h.On);
        }
        static void CityLive()
        {
            sh.ShowView("radio"); Until(() => sh.StationsShown.Count > 0, 25); sh.GoRadio("city"); Check("cities are listed", sh.StationsShown.Count == 173); Shot("c1-cities"); sh.F<TextBox>("RadioSearch").Text = "Thodupuzha"; Check("another town is found", Until(() => sh.StationsShown.Any(s => s.Name.StartsWith("Thodup")), 15), sh.StationsShown.Count); sh.GoRadio(City.All.First(c => c.Name.StartsWith("Kochi")).Go); Check("stations of Kochi", Until(() => sh.StationsShown.Count > 3 && sh.StationsShown[0].Url != null, 40), sh.StationsShown.Count + ": " + string.Join(", ", sh.StationsShown.Take(8).Select(s => s.Name + " [" + s.Note + "]"))); Check("the dial shows", sh.F<Border>("DialRow").IsVisible && sh.Tuner.Marks.Count == Math.Min(100, sh.StationsShown.Count)); Pump(300); Shot("c2-kochi");
            var d = sh.Tuner; var m = d.Marks[d.Marks.Count / 2]; d.Grab(d.PlaceOf(m.At + 0.04)); Pump(150); d.Let(); Check("letting go plays the nearest station", Until(() => sh.PathNow == m.S.Url, 5) && sh.View == "radio", sh.PathNow); Check("the needle sits on it", Until(() => Math.Abs(d.Needle - m.At) < 0.03, 3), d.Needle); Check("the name is shown", sh.F<TextBlock>("DialName").Text == m.S.Name); Press("BtnDialUp"); var n = d.Marks[(d.Marks.IndexOf(m) + 1) % d.Marks.Count]; Check("the next station up", Until(() => sh.PathNow == n.S.Url, 5)); Press("BtnDialDown"); Check("and down", Until(() => sh.PathNow == m.S.Url, 5)); Press("BtnDialScan"); Check("scan runs", sh.Scanning); Press("BtnDialScan"); Check("scan stops", !sh.Scanning); bool heard = Until(() => sh.Pos > 0.5, 12); Console.WriteLine("INFO " + m.S.Name + (heard ? " plays" : " did not answer")); Shot("c3-tuned"); sh.GoRadio("loved"); Check("no dial for an empty list", !sh.F<Border>("DialRow").IsVisible); Check("the city stays in the side list", All<Button>(sh.F<StackPanel>("RadioNav")).Any(b => NameOf(b) == "Kochi" || All<TextBlock>(b).Any(x => x.Text.StartsWith("Kochi"))));
        }

        static void Folders()
        {
            var root = Path.Combine(outDir, "import " + Process.GetCurrentProcess().Id); var src = Directory.GetFiles(media).Where(f => Media.Of(f) == Kind.Audio).Take(4).ToArray(); int i = 0; foreach (var d in new[] { "Mal", "Mal\\Album 1", "Mal\\Album 2", "Tam" }) { Directory.CreateDirectory(Path.Combine(root, d)); File.Copy(src[i % src.Length], Path.Combine(root, d, "Song " + ++i + Path.GetExtension(src[(i - 1) % src.Length])), true); }
            S.MusicFolders = new List<string> { Path.Combine(root, "Mal\\Album 1") }; sh.ShowView("music"); Until(() => sh.SongsShown.Count == 1 && !sh.Music.Scanning, 15); Check("one folder to begin with", sh.SongsShown.Count == 1); sh.ImportMusic(new[] { Path.Combine(root, "Mal") }); Check("a whole folder comes in", Until(() => sh.SongsShown.Count == 3, 15), sh.SongsShown.Count); Check("the folder inside it is not kept twice", sh.MusicFolders.Count == 1 && sh.MusicPlace.StartsWith("folders|") && sh.F<TextBlock>("MusicTitle").Text == "Mal", sh.F<TextBlock>("MusicTitle").Text); Until(() => !sh.Music.Scanning, 10);
            sh.ImportMusic(new[] { Path.Combine(root, "Mal\\Album 2") }); Until(() => !sh.Music.Scanning, 10); Check("a folder already inside", sh.MusicFolders.Count == 1 && sh.SongsShown.Count == 1); sh.ImportMusic(new[] { Path.Combine(root, "Tam"), Path.Combine(root, "Mal") }); Until(() => !sh.Music.Scanning, 10); Pump(300); var g = sh.F<ListBox>("Groups"); Check("folders view", sh.MusicPlace == "folders" && g.Items.Count == 4, g.Items.Count); Shot("f1-folders"); g.SelectedIndex = 0; Check("originals stay", Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length == 4);
        }
    }
}
