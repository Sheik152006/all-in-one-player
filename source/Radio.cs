// Internet radio from the open Radio Browser directory, and TV channels from the user's own IPTV playlists.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace AioPlayer
{
    public class Station : INotifyPropertyChanged
    {
        public string Name { get; set; } public string Url { get; set; } public string Note { get; set; } public string Right { get; set; } public string Id, Group = "", Agent, Referer, Go, TvgId, TvgName, Logo, Catch, CatchSource; public int Number, CatchDays; public bool Tv, Loved, Past; bool now; string prog; [ScriptIgnore] public Plan Plan;
        [ScriptIgnore] public string Prog { get { return prog; } set { if (prog == value) return; prog = value; Raise("Line"); } } [ScriptIgnore] public string Line { get { return prog ?? Note; } } [ScriptIgnore] public string No { get { return Number > 0 && Tv ? Number.ToString() : ""; } }
        [ScriptIgnore] public System.Windows.Media.ImageSource Pic { get { return Logos.Get(Logo, () => Raise("Pic")); } } [ScriptIgnore] public Visibility PicShown { get { return Tv && Url != null && Plan == null && (Number > 0 || Logo != null) ? Visibility.Visible : Visibility.Collapsed; } }
        [ScriptIgnore] public bool Now { get { return now; } set { if (now == value) return; now = value; Raise("Mark"); } } [ScriptIgnore] public string Mark { get { return now ? "\uE768" : ""; } } [ScriptIgnore] public string Heart { get { return Loved ? "\uEB52" : "\uEB51"; } } [ScriptIgnore] public Visibility HeartShown { get { return Url == null ? Visibility.Collapsed : Visibility.Visible; } }
        public event PropertyChangedEventHandler PropertyChanged; public void Raise(string n) { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(n)); }
    }
    public class TvList { public string Name, Source, Guide, Sort; public double Shift; }
    public class RadioData { public List<Station> Loved = new List<Station>(), Recent = new List<Station>(); public List<TvList> Lists = new List<TvList>(); public List<Plan> Plans = new List<Plan>(); public List<string> Hidden = new List<string>();
        // A damaged file may lack parts.
        public RadioData Repair()
        {
            Func<List<Station>, List<Station>> st = l => (l ?? new List<Station>()).Where(x => x != null && !string.IsNullOrEmpty(x.Url)).ToList(); Loved = st(Loved); Recent = st(Recent); Lists = (Lists ?? new List<TvList>()).Where(x => x != null && !string.IsNullOrEmpty(x.Name) && x.Source != null).ToList();
            foreach (var x in Loved.Concat(Recent)) if (x.Name == null) x.Name = x.Url; foreach (var x in Lists) if (double.IsNaN(x.Shift) || Math.Abs(x.Shift) > 48) x.Shift = 0; Plans = (Plans ?? new List<Plan>()).Where(x => x != null && !string.IsNullOrEmpty(x.Url)).ToList(); foreach (var x in Plans) { if (x.Name == null) x.Name = x.Url; if (x.Title == null) x.Title = x.Name; } Hidden = (Hidden ?? new List<string>()).Where(x => x != null).ToList(); return this;
        }
    }

    public static class Web
    {
        static readonly string[] Hosts = { "all.api.radio-browser.info", "de1.api.radio-browser.info", "fi1.api.radio-browser.info" }; static int host;
        public static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        public static bool IsStream(string s) { Uri u; return s != null && s.Length < 4000 && s.IndexOfAny(new[] { '\r', '\n', '\0' }) < 0 && Uri.TryCreate(s, UriKind.Absolute, out u) && new[] { "http", "https", "rtmp", "rtmps", "rtsp", "rtsps", "rtp", "udp", "srt", "mms", "mmsh" }.Contains(u.Scheme) && u.Host != ""; }
        public static string Get(string url, int max = 60 << 20)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "All-in-One-Player/1.0"; r.Timeout = r.ReadWriteTimeout = 12000; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream()) { var b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > max) throw new Exception("the list is too large"); } return Encoding.UTF8.GetString(m.GetBuffer(), 0, (int)m.Length).TrimStart('\uFEFF'); }
        }
        public static byte[] Bytes(string url, int max, int wait)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "All-in-One-Player/1.0"; r.Timeout = r.ReadWriteTimeout = wait; using (var a = r.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream()) { var b = new byte[16384]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > max) throw new Exception("too large"); } return m.ToArray(); }
        }
        // Asks the directory; another of its servers takes over when one does not answer.
        public static List<Dictionary<string, object>> Ask(string what) { Exception last = null; for (int i = 0; i < Hosts.Length; i++) { int h = (host + i) % Hosts.Length; try { var t = Get("https://" + Hosts[h] + "/json/" + what); host = h; return Js.Deserialize<List<Dictionary<string, object>>>(t); } catch (Exception ex) { last = ex; } } throw last; }
        static string S(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o != null ? o.ToString().Trim() : ""; } static int N(Dictionary<string, object> d, string k) { int n; return int.TryParse(S(d, k), out n) ? n : 0; }
        public static Station From(Dictionary<string, object> d)
        {
            var u = S(d, "url_resolved"); if (u == "") u = S(d, "url"); if (!IsStream(u)) return null; var tags = string.Join(", ", S(d, "tags").Split(',').Select(x => x.Trim()).Where(x => x != "").Take(4)); int br = N(d, "bitrate"); var c = S(d, "codec"); if (c == "UNKNOWN") c = "";
            return new Station { Id = S(d, "stationuuid"), Name = Regex.Replace(S(d, "name"), @"\s+", " "), Url = u, Note = string.Join(" · ", new[] { S(d, "country"), tags }.Where(x => x != "")), Right = (c + (br > 0 ? " " + br + " kbps" : "")).Trim() };
        }
        public static string Count(Dictionary<string, object> d) { return N(d, "stationcount").ToString("N0"); } public static string NameOf(Dictionary<string, object> d, string k = "name") { return S(d, k); }

        static readonly Regex attr = new Regex("([a-zA-Z0-9-]+)=\"([^\"]*)\"", RegexOptions.Compiled);
        public static List<Station> Channels(string text) { List<string> g; return Channels(text, out g); }
        // The channels, and the programme guides that the list names.
        public static List<Station> Channels(string text, out List<string> guides)
        {
            guides = new List<string>(); string hc = null, hs = null; int hd = 0; var pool = new Dictionary<string, string>(); Func<string, string> one = v => { string o; if (pool.TryGetValue(v, out o)) return o; pool[v] = v; return v; };
            var l = new List<Station>(); Station s = null; string group = null; using (var r = new StringReader(text))
            {
                string x; while ((x = r.ReadLine()) != null)
                {
                    x = x.Trim(); if (x == "") continue;
                    if (x.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase)) { foreach (Match m in attr.Matches(x)) { var k = m.Groups[1].Value.ToLowerInvariant(); var v = m.Groups[2].Value.Trim(); if (v == "") continue; if (k == "url-tvg" || k == "x-tvg-url" || k == "tvg-url") foreach (var gu in v.Split(',')) { if (IsStream(gu.Trim()) && !guides.Contains(gu.Trim())) guides.Add(gu.Trim()); } else if (k == "catchup" || k == "catchup-type") hc = v; else if (k == "catchup-source") hs = v; else if (k == "catchup-days") int.TryParse(v, out hd); } continue; }
                    if (x.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase)) { s = new Station { Tv = true, Note = "", Catch = hc, CatchSource = hs, CatchDays = hd }; string radio = ""; int end = 0; foreach (Match m in attr.Matches(x)) { end = m.Index + m.Length; var k = m.Groups[1].Value.ToLowerInvariant(); var v = m.Groups[2].Value; if (k == "group-title") s.Group = one(v.Trim()); else if (k == "tvg-id") s.TvgId = v.Trim() == "" ? null : v.Trim(); else if (k == "tvg-logo") s.Logo = v.Trim() == "" ? null : v.Trim(); else if (k == "tvg-chno" || k == "channel-number" || k == "ch-number") int.TryParse(v.Trim(), out s.Number); else if (k == "catchup" || k == "catchup-type") s.Catch = v.Trim() == "" || v.Trim() == "0" ? null : one(v.Trim()); else if (k == "catchup-source") s.CatchSource = one(v.Trim()); else if (k == "catchup-days" || k == "tvg-rec" || k == "timeshift") { int d; if (int.TryParse(v.Trim(), out d) && d > 0) { s.CatchDays = d; if (s.Catch == null && k != "catchup-days") s.Catch = "shift"; } } else if (k == "radio") radio = v; else if (k == "tvg-name") { s.TvgName = v == "" ? null : v; if (string.IsNullOrEmpty(s.Name)) s.Name = v; } else if (k == "user-agent" || k == "http-user-agent") s.Agent = v; else if (k == "referrer" || k == "http-referrer") s.Referer = v; } int c = x.IndexOf(',', end); if (c >= 0 && x.Substring(c + 1).Trim() != "") s.Name = x.Substring(c + 1).Trim(); if (s.TvgName == s.Name) s.TvgName = null; s.Tv = radio != "true" && radio != "1"; continue; }
                    if (x.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase)) { group = x.Substring(8).Trim(); if (s != null && s.Group == "") s.Group = group; continue; }
                    if (x.StartsWith("#EXTVLCOPT:", StringComparison.OrdinalIgnoreCase)) { var o = x.Substring(11); int e = o.IndexOf('='); if (s != null && e > 0) { var k = o.Substring(0, e).Trim().ToLowerInvariant(); if (k == "http-user-agent") s.Agent = o.Substring(e + 1); if (k == "http-referrer") s.Referer = o.Substring(e + 1); } continue; }
                    if (x[0] == '#') continue; int bar = x.IndexOf('|'); var u = bar > 0 ? x.Substring(0, bar) : x; if (IsStream(u)) { s = s ?? new Station { Tv = true, Note = "" }; s.Url = u; if (string.IsNullOrEmpty(s.Name)) s.Name = u; s.Note = s.Group; if (s.Catch != null && s.CatchDays == 0) s.CatchDays = 3; l.Add(s); if (s.Number <= 0) s.Number = 0; } s = null;
                }
            }
            if (!l.Any(q => q.Number > 0)) for (int i = 0; i < l.Count; i++) l[i].Number = i + 1; return l;
        }
        // An HLS address is one stream, not a list of channels.
        public static bool IsHls(string t) { return t.Contains("#EXT-X-"); }
    }

    public partial class Shell
    {
        RadioData radio; string station = "top"; int radioAsk, radioShown; bool radioReady; System.Windows.Threading.DispatcherTimer radioWait; List<Station> stations = new List<Station>(), tvAll = new List<Station>(); public string RadioPlace { get { return station; } } public List<Station> StationsShown { get { return stations; } }
        const int StationPage = 150; public RadioData Radio { get { return radio; } }
        string RadioFile { get { return Path.Combine(Store.Dir, "radio.json"); } }
        void LoadRadio() { if (radio != null) return; radio = new RadioData(); try { if (File.Exists(RadioFile)) radio = (Web.Js.Deserialize<RadioData>(File.ReadAllText(RadioFile)) ?? radio).Repair(); } catch (Exception ex) { Store.Log("radio.json: " + ex.Message); try { File.Copy(RadioFile, RadioFile + ".bad", true); } catch { } } }
        // Always the newest state is written, never an older one after it, and nothing waits when the player closes.
        string radioText; readonly object radioDisk = new object();
        void SaveRadio() { var t = Web.Js.Serialize(radio); System.Threading.Interlocked.Exchange(ref radioText, t); Task.Run(() => WriteRadio()); }
        void WriteRadio() { lock (radioDisk) { var t = System.Threading.Interlocked.Exchange(ref radioText, null); if (t == null) return; try { File.WriteAllText(RadioFile + ".tmp", t); if (File.Exists(RadioFile)) File.Replace(RadioFile + ".tmp", RadioFile, null); else File.Move(RadioFile + ".tmp", RadioFile); } catch (Exception ex) { Store.Log("radio.json: " + ex.Message); } } }

        void EnterRadio() { if (radioReady) return; radioReady = true; Page("Radio.xaml", "RadioView"); LoadRadio(); WireRadio(); WireDial(); WireTv(); GoRadio("top"); }
        void WireRadio()
        {
            var l = F<ListBox>("Stations"); var q = F<TextBox>("RadioSearch"); radioWait = Timer(350, () => { radioWait.Stop(); FillRadio(); }); q.TextChanged += (s, e) => { F<TextBlock>("RadioHint").Visibility = Vis(q.Text == ""); radioWait.Stop(); radioWait.Start(); };
            Action open = () => { var s = l.SelectedItem as Station; if (s == null) return; if (s.Go != null) GoRadio(s.Go); else PlayStations(stations, stations.IndexOf(s)); }; l.MouseLeftButtonUp += (s, e) => { var it = ItemsControl.ContainerFromElement(l, e.OriginalSource as DependencyObject) as ListBoxItem; if (it != null && ((Station)it.DataContext).Go != null) open(); }; l.MouseDoubleClick += (s, e) => { var x = l.SelectedItem as Station; if (x != null && x.Go == null && ItemsControl.ContainerFromElement(l, e.OriginalSource as DependencyObject) != null) open(); }; l.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { open(); e.Handled = true; } };
            l.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) => { var b = e.OriginalSource as FrameworkElement; var x = b == null ? null : b.DataContext as Station; if (x != null) { LoveStation(x); e.Handled = true; } }));
            l.PreviewMouseRightButtonUp += (s, e) => { var it = ItemsControl.ContainerFromElement(l, e.OriginalSource as DependencyObject) as ListBoxItem; var x = it == null ? null : it.DataContext as Station; if (x == null || x.Url == null) return; e.Handled = true; it.IsSelected = true; if (x.Plan != null) { var pm = new ContextMenu(); Item(pm, "Watch the channel", false, open); Item(pm, x.Plan.Record ? "Do not record" : "Forget the reminder", false, () => DropPlan(x.Plan)); Pop(pm, null); return; } Pop(ChannelMenu(x, TvGuide != null && x.Tv && station.StartsWith("tv|") ? TvGuide.At(x, Show.Now) : null), null); };
            Click("BtnRadioBack", () => GoRadio(station.Split('|')[0])); Click("BtnRadioRetry", () => FillRadio()); Click("BtnRadioMore", () => FillRadio(true)); var g = F<ComboBox>("TvGroup"); g.SelectionChanged += (s, e) => { if (!settingGroup) FillRadio(); }; AutomationProperties.SetName(q, "Search stations"); AutomationProperties.SetName(l, "Stations and channels"); AutomationProperties.SetName(g, "Channel group");
        }
        bool settingGroup;
        void RadioNavFill()
        {
            var n = F<StackPanel>("RadioNav"); n.Children.Clear(); Action<string, string, string> add = (id, g, t) => { var b = NavButton(g, t, () => GoRadio(id)); if (station == id || station.StartsWith(id + "|") && !(id == "city" && station == "city|" + S.RadioCity) && !(id == "in" && Nets.Beside.Contains(station.Substring(3)))) b.SetResourceReference(Control.BackgroundProperty, "Soft"); n.Children.Add(b); }; Action<string> head = s => { var t = Words(s, "Muted", 12); t.Margin = new Thickness(10, n.Children.Count == 0 ? 6 : 16, 0, 6); n.Children.Add(t); };
            head("World radio"); add("top", "\uE774", "Popular"); add("city", "\uE707", "Cities"); if (S.RadioCity != "") add("city|" + S.RadioCity, "\uE819", S.RadioCity.Split('|')[0].Split(',')[0]); add("country", "\uE909", "Countries"); add("language", "\uE8C1", "Languages"); add("tag", "\uE8EC", "Styles"); add("net", "\uE909", "Networks"); head("Yours"); add("loved", "\uEB51", "Favourites"); add("recent", "\uE81C", "Recently played"); if (radio.Plans.Count > 0 || station == "plans") add("plans", "\uE823", "Reminders");
            head("Indian radio"); foreach (var k in Nets.Beside) add("in|" + k, k == "Akashvani" ? "\uE774" : "\uE8D6", k); add("in", "\uE712", "More from India");
            head("TV playlists"); foreach (var x in radio.Lists) { var t = x; var b = NavButton("\uE7F4", t.Name, () => GoRadio("tv|" + t.Name)); if (station == "tv|" + t.Name) b.SetResourceReference(Control.BackgroundProperty, "Soft"); b.PreviewMouseRightButtonUp += (s, e) => { e.Handled = true; Pop(TvMenu(t), null); }; n.Children.Add(b); }
            n.Children.Add(NavButton("\uE71B", "Add playlist link", () => { var u = AskText("IPTV playlist link (M3U)", ""); if (u != null) AddTv(u); })); n.Children.Add(NavButton("\uE8E5", "Add playlist file", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "IPTV playlists|*.m3u;*.m3u8|All files|*.*" }; if (d.ShowDialog(Win) == true) AddTv(d.FileName); })); n.Children.Add(NavButton("\uE77B", "Add TV account", AddAccount)); n.Children.Add(NavButton("\uE768", "Open a stream link", OpenLink)); n.Children.Add(NavButton("\uE7C8", "Recordings", OpenRecordings));
        }
        public void GoRadio(string to) { bool other = station != to; station = to; if (other && F<TextBox>("RadioSearch").Text != "") F<TextBox>("RadioSearch").Text = ""; radioWait.Stop(); if (other) { settingGroup = true; F<ComboBox>("TvGroup").Items.Clear(); settingGroup = false; } RadioNavFill(); FillRadio(); }

        void ShowStations(List<Station> l, string title, string note, bool more, bool keep)
        {
            var loved = new HashSet<string>(radio.Loved.Select(x => x.Url)); foreach (var s in l) if (s.Url != null) s.Loved = loved.Contains(s.Url); stations = l; var b = F<ListBox>("Stations"); double at = 0; var sc = keep ? Scroller(b) : null; if (sc != null) at = sc.VerticalOffset; b.ItemsSource = l; if (keep && Scroller(b) != null) Scroller(b).ScrollToVerticalOffset(at); else if (l.Count > 0) b.ScrollIntoView(l[0]);
            F<TextBlock>("RadioTitle").Text = title; F<TextBlock>("RadioNote").Text = note; F<Button>("BtnRadioMore").Visibility = Vis(more); F<FrameworkElement>("RadioEmpty").Visibility = Vis(l.Count == 0); F<Button>("BtnRadioRetry").Visibility = Visibility.Collapsed; if (l.Count == 0) F<TextBlock>("RadioText").Text = station == "loved" ? "Press the heart beside a station to keep it here" : station == "recent" ? "Stations you play will appear here" : "Nothing matches your search"; FillDial(l); MarkStation(); F<ToggleButton>("TglGuide").Visibility = F<Button>("BtnTvMore").Visibility = Vis(station.StartsWith("tv|")); if (station.StartsWith("tv|")) Programmes(); GuideFill();
        }
        void RadioTrouble(string s) { F<Grid>("GuidePane").Visibility = Visibility.Collapsed; F<ListBox>("Stations").Visibility = Visibility.Visible; F<ListBox>("Stations").ItemsSource = null; stations = new List<Station>(); F<Button>("BtnRadioMore").Visibility = Visibility.Collapsed; F<FrameworkElement>("RadioEmpty").Visibility = Visibility.Visible; F<TextBlock>("RadioText").Text = s; F<Button>("BtnRadioRetry").Visibility = Visibility.Visible; F<TextBlock>("RadioNote").Text = ""; F<FrameworkElement>("DialRow").Visibility = Visibility.Collapsed; }
        void RadioBusy(string title) { F<TextBlock>("RadioTitle").Text = title; F<TextBlock>("RadioNote").Text = "Loading…"; }

        void FillRadio(bool more = false)
        {
            int id = ++radioAsk; var text = F<TextBox>("RadioSearch").Text.Trim(); var p = station.Split(new[] { '|' }, 2); string kind = p[0], key = p.Length > 1 ? p[1] : null; bool tv = kind == "tv"; F<Button>("BtnRadioBack").Visibility = Vis(key != null && !tv); F<ComboBox>("TvGroup").Visibility = Vis(tv); F<TextBlock>("RadioHint").Text = tv ? "Search channels" : kind == "loved" || kind == "recent" ? "Search this list" : key == null && kind != "top" ? "Search " + (kind == "tag" ? "styles" : kind == "country" ? "countries" : kind == "city" ? "towns" : kind == "in" || kind == "net" ? "this list" : "languages") : "Search all stations"; if (key != null && !tv) F<TextBlock>("RadioHint").Text = "Search in " + key.Split('|')[0].Split(',')[0]; if (!more) radioShown = 0;
            Func<string, bool> hit = s => text == "" || (s ?? "").IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0;
            if (tv) { FillTv(id, key, text); return; } if (kind == "plans") { PlansPage(); return; } if (kind == "loved" || kind == "recent") { var l = (kind == "loved" ? radio.Loved : radio.Recent).Where(s => hit(s.Name) || hit(s.Note)).ToList(); ShowStations(l, kind == "loved" ? "Favourites" : "Recently played", l.Count + (l.Count == 1 ? " station" : " stations"), false, false); return; }
            if (kind == "city") { FillCities(id, key, text); return; } if (kind == "in" || kind == "net") { FillNet(id, kind == "in", key, text); return; }
            if (key == null && kind != "top")
            {
                string title = kind == "country" ? "Countries" : kind == "language" ? "Languages" : "Styles"; RadioBusy(title); string ask = (kind == "country" ? "countries" : kind == "language" ? "languages" : "tags") + "?order=stationcount&reverse=true&hidebroken=true&limit=" + (kind == "country" ? 300 : 400);
                Task.Run(() => RadioCached(ask)).ContinueWith(t => Ui(() => { if (id != radioAsk || closing) return; if (t.IsFaulted) { RadioTrouble("The radio directory could not be reached. Check the internet connection, then try again."); return; } var l = new List<Station>(); foreach (var d in t.Result) { var n = Web.NameOf(d); if (n == "" || !hit(n)) continue; l.Add(new Station { Name = kind == "country" ? n : char.ToUpper(n[0]) + n.Substring(1), Note = "", Right = Web.Count(d) + " stations", Go = kind + "|" + n }); } ShowStations(l, title, l.Count + " listed", false, false); })); return;
            }
            string head = key == null ? text == "" ? "Popular stations" : "Search results" : kind == "country" ? key : char.ToUpper(key[0]) + key.Substring(1); if (!more) RadioBusy(head); int from = more ? radioShown : 0; string q = "stations/search?hidebroken=true&order=clickcount&reverse=true&limit=" + StationPage + "&offset=" + from + (text == "" ? "" : "&name=" + Uri.EscapeDataString(text)) + (key == null ? "" : kind == "country" ? "&countryExact=true&country=" + Uri.EscapeDataString(key) : kind == "language" ? "&languageExact=true&language=" + Uri.EscapeDataString(key) : "&tagExact=true&tag=" + Uri.EscapeDataString(key));
            var old = more ? stations : new List<Station>(); Task.Run(() => { var raw = Web.Ask(q); return new KeyValuePair<int, List<Station>>(raw.Count, raw.Select(Web.From).Where(s => s != null).ToList()); }).ContinueWith(t => Ui(() => { if (id != radioAsk || closing) return; if (t.IsFaulted) { if (more) Say("The radio directory could not be reached"); else RadioTrouble("The radio directory could not be reached. Check the internet connection, then try again."); return; } radioShown = from + t.Result.Key; var have = new HashSet<string>(old.Select(s => s.Url)); var l = old.Concat(t.Result.Value.Where(s => have.Add(s.Url))).ToList(); ShowStations(l, head, l.Count + (l.Count == 1 ? " station" : " stations") + (t.Result.Key == StationPage ? " shown, most played first" : ""), t.Result.Key == StationPage, more); }));
        }
        readonly Dictionary<string, List<Dictionary<string, object>>> radioMemo = new Dictionary<string, List<Dictionary<string, object>>>(); List<Dictionary<string, object>> RadioCached(string ask) { lock (radioMemo) { List<Dictionary<string, object>> r; if (radioMemo.TryGetValue(ask, out r)) return r; } var x = Web.Ask(ask); lock (radioMemo) radioMemo[ask] = x; return x; }

        // ---------- TV ----------
        const string FavGroup = "\u2665 Favourites"; string tvFor; string TvCache(TvList t) { using (var h = SHA1.Create()) return Path.Combine(Store.Dir, "tv", BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(t.Source))).Replace("-", "") + ".m3u"); }
        public void AddTv(string source, string guide = null)
        {
            source = source.Trim().Trim('"'); if (source == "") return; bool web = Web.IsStream(source) && source.StartsWith("http", StringComparison.OrdinalIgnoreCase); if (!web && !File.Exists(source)) { Say("Use a link that starts with http, or a playlist file"); return; } Say("Reading the playlist…");
            Task.Run(() => { var t = web ? Web.Get(source) : File.ReadAllText(source); return new KeyValuePair<string, int>(t, Web.IsHls(t) ? -1 : Web.Channels(t).Count); }).ContinueWith(r => Ui(() =>
            {
                if (closing) return; if (r.IsFaulted) { Say("The playlist could not be read: " + r.Exception.InnerException.Message); return; } if (r.Result.Value < 0) { PlayStations(new List<Station> { new Station { Name = Path.GetFileNameWithoutExtension(source), Url = source, Tv = true, Note = "" } }, 0); return; } if (r.Result.Value == 0) { Say("There are no channels in that playlist"); return; }
                LoadRadio(); tvFor = null; var had = radio.Lists.FirstOrDefault(x => Eq(x.Source, source)); if (had != null) { try { File.WriteAllText(TvCache(had), r.Result.Key); } catch (Exception ex) { Store.Log("TV list: " + ex.Message); } if (View != "radio") ShowView("radio"); station = ""; if (guide != null) had.Guide = guide; GoRadio("tv|" + had.Name); Say(r.Result.Value.ToString("N0") + " channels"); return; } string n; try { n = web ? new Uri(source).Host : Path.GetFileNameWithoutExtension(source); } catch { n = "TV"; } var name = n; for (int i = 2; radio.Lists.Any(x => Eq(x.Name, name)); i++) name = n + " " + i; var tl = new TvList { Name = name, Source = source, Guide = guide }; radio.Lists.Add(tl); try { Directory.CreateDirectory(Path.Combine(Store.Dir, "tv")); File.WriteAllText(TvCache(tl), r.Result.Key); } catch (Exception ex) { Store.Log("TV list: " + ex.Message); } SaveRadio(); if (View != "radio") ShowView("radio"); GoRadio("tv|" + name); Say(r.Result.Value.ToString("N0") + " channels added");
            }));
        }
        void FillTv(int id, string name, string text)
        {
            var t = radio.Lists.FirstOrDefault(x => x.Name == name); if (t == null) { GoRadio("top"); return; } Action show = () =>
            {
                var loved = new HashSet<string>(radio.Loved.Select(x => x.Url)); foreach (var s in tvAll) s.Loved = loved.Contains(s.Url);
                var g = F<ComboBox>("TvGroup"); if (g.Items.Count == 0) { settingGroup = true; g.Items.Add("All groups"); if (tvAll.Any(s => s.Loved)) g.Items.Add(FavGroup); foreach (var x in tvAll.Select(s => s.Group).Where(x => x != "").Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)) g.Items.Add(x); g.SelectedIndex = 0; settingGroup = false; } string pick = g.SelectedIndex > 0 ? (string)g.SelectedItem : null; var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var hide = new HashSet<string>(radio.Hidden); var l = tvAll.Where(s => (pick == null || pick == FavGroup && s.Loved || Eq(s.Group, pick)) && (hide.Count == 0 || showHidden || !hide.Contains(s.Url)) && words.All(w => s.Name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList(); ShowStations(l, name, l.Count.ToString("N0") + (l.Count == 1 ? " channel" : " channels"), false, false);
            }; if (tvFor == t.Source) { show(); return; }
            RadioBusy(name); Task.Run(() => { var c = TvCache(t); string s; bool fresh = File.Exists(c) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(c)).TotalHours < 24; if (fresh) s = File.ReadAllText(c); else try { s = File.Exists(t.Source) ? File.ReadAllText(t.Source) : Web.Get(t.Source); Directory.CreateDirectory(Path.GetDirectoryName(c)); File.WriteAllText(c, s); } catch { if (!File.Exists(c)) throw; s = File.ReadAllText(c); } List<string> gs; var ch = Web.Channels(s, out gs); if (t.Sort == "number") ch = ch.OrderBy(x => x.Number).ToList(); else if (t.Sort == "name") ch = ch.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); return new KeyValuePair<List<Station>, List<string>>(ch, gs); }).ContinueWith(r => Ui(() => { if (id != radioAsk || closing) return; if (r.IsFaulted) { RadioTrouble("This playlist could not be loaded: " + r.Exception.InnerException.Message); return; } tvAll = r.Result.Key; tvHead = r.Result.Value; tvFor = t.Source; show(); LoadGuide(t); }));
        }

        // ---------- playing ----------
        public void OpenLink() { var u = AskText("Open a stream link", ""); if (u == null) return; if (Site.Link(u) != null) OpenTube(Site.Link(u)); else if (Web.IsStream(u)) OpenStream(u); else Say("That is not a link the player can open"); }
        public void OpenStream(string u) { var path = u.Split('?')[0]; if (path.EndsWith(".m3u", StringComparison.OrdinalIgnoreCase)) { AddTv(u); return; } PlayStations(new List<Station> { new Station { Name = u, Url = u, Tv = true, Note = "" } }, 0); }
        public void PlayStations(List<Station> l, int at)
        {
            if (Edit != null) { Edit.Leave(() => { Edit.Close(); PlayStations(l, at); }); return; } if (at < 0 || at >= l.Count || l[at].Url == null) return; LoadRadio(); int a = Math.Max(0, at - 250), b = Math.Min(l.Count, at + 250); stay = View == "radio" && !l[at].Tv;
            try { SavePosition(); Index = -1; List.Clear(); for (int i = a; i < b; i++) List.Add(new Tile { Path = l[i].Url, Name = l[i].Name, Kind = l[i].Tv ? Kind.Video : Kind.Audio, Live = l[i] }); history.Clear(); PlayAt(at - a, false); } finally { stay = false; }
        }
        void LoveStation(Station s) { int i = radio.Loved.FindIndex(x => x.Url == s.Url); if (i >= 0) radio.Loved.RemoveAt(i); else radio.Loved.Add(Copy(s)); s.Loved = i < 0; s.Raise("Heart"); SaveRadio(); if (station == "loved") FillRadio(); }
        static Station Copy(Station s) { return new Station { Name = s.Name, Url = s.Url, Note = s.Note, Right = s.Right, Id = s.Id, Group = s.Group, Agent = s.Agent, Referer = s.Referer, Tv = s.Tv, Loved = true, TvgId = s.TvgId, TvgName = s.TvgName, Logo = s.Logo, Number = s.Number, Catch = s.Catch, CatchSource = s.CatchSource, CatchDays = s.CatchDays }; }
        void StationStarted(Station s) { LoadRadio(); TvStarted(s); if (s.Past) return; radio.Recent.RemoveAll(x => x.Url == s.Url); radio.Recent.Insert(0, Copy(s)); if (radio.Recent.Count > 50) radio.Recent.RemoveRange(50, radio.Recent.Count - 50); SaveRadio(); MarkStation(); }
        void MarkStation() { var p = PathNow; if (Index < 0 || List[Index].Live == null) p = null; DialMark(p); if (Grid1 != null && Grid1.Playing != p) { Grid1.Playing = p; Grid1.InvalidateVisual(); } foreach (var s in stations) if (s.Now || s.Url == p) s.Now = p != null && s.Url == p; }
    }
}
