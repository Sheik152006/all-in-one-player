// Radio by city, and the tuning dial.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AioPlayer
{
    public class City
    {
        public string Name, Country; public double Lat, Lon; public string Go { get { return "city|" + Name + ", " + Country + "|" + Lat.ToString("0.####", CultureInfo.InvariantCulture) + "|" + Lon.ToString("0.####", CultureInfo.InvariantCulture); } }
        static List<City> all; const string Data = "Kochi,India,9.94,76.26;Thiruvananthapuram,India,8.486,76.949;Kozhikode,India,11.248,75.78;Alappuzha,India,9.49,76.326;Kollam,India,8.881,76.585;Thrissur,India,10.517,76.217;Kannur,India,11.868,75.358;Kottayam,India,9.587,76.521;Palakkad,India,10.773,76.654;Malappuram,India,11.042,76.082;Mumbai,India,19.073,72.883;Delhi,India,28.652,77.231;Bengaluru,India,12.972,77.594;Chennai,India,13.088,80.278;Hyderabad,India,17.384,78.456;Kolkata,India,22.563,88.363;Pune,India,18.52,73.855;Ahmedabad,India,23.026,72.587;Jaipur,India,26.92,75.788;Lucknow,India,26.839,80.923;Coimbatore,India,11.006,76.966;Madurai,India,9.919,78.12;Mysuru,India,12.298,76.639;Mangaluru,India,12.917,74.856;Visakhapatnam,India,17.68,83.202;Goa,India,15.49,73.83;Chandigarh,India,30.736,76.788;Bhopal,India,23.255,77.403;Patna,India,25.594,85.136;Guwahati,India,26.184,91.746;Surat,India,21.196,72.83;Nagpur,India,21.146,79.085;Indore,India,22.718,75.833;Amritsar,India,31.622,74.875;Srinagar,India,34.086,74.806;Bhubaneswar,India,20.272,85.834;Dubai,United Arab Emirates,25.077,55.309;Abu Dhabi,United Arab Emirates,24.451,54.397;Sharjah,United Arab Emirates,25.334,55.412;Doha,Qatar,25.285,51.531;Riyadh,Saudi Arabia,24.688,46.722;Jeddah,Saudi Arabia,21.49,39.186;Kuwait City,Kuwait,29.367,47.974;Muscat,Oman,23.584,58.408;Manama,Bahrain,26.228,50.586;Colombo,Sri Lanka,6.935,79.849;Kathmandu,Nepal,27.702,85.321;Dhaka,Bangladesh,23.71,90.407;Karachi,Pakistan,24.861,67.01;Lahore,Pakistan,31.558,74.351;Singapore,Singapore,1.367,103.8;Kuala Lumpur,Malaysia,3.141,101.687;Bangkok,Thailand,13.754,100.501;Jakarta,Indonesia,-6.215,106.845;Manila,Philippines,14.604,120.982;Hanoi,Vietnam,21.024,105.841;Ho Chi Minh City,Vietnam,10.823,106.63;Hong Kong,,22.25,114.167;Taipei,Taiwan,25.053,121.526;Tokyo,Japan,35.69,139.692;Osaka,Japan,34.694,135.501;Seoul,South Korea,37.566,126.978;Beijing,China,39.907,116.397;Shanghai,China,31.222,121.458;Sydney,Australia,-33.868,151.207;Melbourne,Australia,-37.814,144.963;Brisbane,Australia,-27.468,153.028;Perth,Australia,-31.952,115.861;Adelaide,Australia,-34.929,138.599;Auckland,New Zealand,-36.849,174.763;Wellington,New Zealand,-41.287,174.776;Istanbul,Republic of Türkiye,41.014,28.95;Ankara,Republic of Türkiye,39.92,32.854;Tel Aviv,Israel,32.081,34.781;Beirut,Lebanon,33.893,35.502;Tehran,Iran,35.694,51.422;Cairo,Egypt,30.063,31.25;Casablanca,Morocco,33.588,-7.611;Lagos,Nigeria,6.454,3.395;Accra,Ghana,5.556,-0.197;Nairobi,Kenya,-1.283,36.817;Addis Ababa,Ethiopia,9.025,38.747;Johannesburg,South Africa,-26.202,28.044;Cape Town,South Africa,-33.926,18.423;London,United Kingdom,51.509,-0.126;Manchester,United Kingdom,53.481,-2.237;Birmingham,United Kingdom,52.481,-1.9;Glasgow,United Kingdom,55.865,-4.258;Edinburgh,United Kingdom,55.952,-3.196;Liverpool,United Kingdom,53.411,-2.978;Leeds,United Kingdom,53.796,-1.548;Bristol,United Kingdom,51.455,-2.597;Cardiff,United Kingdom,51.48,-3.18;Belfast,United Kingdom,54.597,-5.925;Dublin,Ireland,53.333,-6.249;Paris,France,48.853,2.349;Marseille,France,43.297,5.381;Lyon,France,45.749,4.848;Berlin,Germany,52.524,13.411;Munich,Germany,48.137,11.575;Hamburg,Germany,53.551,9.993;Cologne,Germany,50.933,6.95;Frankfurt am Main,Germany,50.116,8.684;Amsterdam,The Netherlands,52.374,4.89;Rotterdam,The Netherlands,51.922,4.479;Brussels,Belgium,50.85,4.349;Zürich,Switzerland,47.367,8.55;Geneva,Switzerland,46.202,6.146;Vienna,Austria,48.208,16.372;Rome,Italy,41.892,12.511;Milan,Italy,45.464,9.19;Naples,Italy,40.852,14.268;Madrid,Spain,40.416,-3.703;Barcelona,Spain,41.389,2.159;Valencia,Spain,39.474,-0.38;Lisbon,Portugal,38.725,-9.15;Porto,Portugal,41.148,-8.611;Athens,Greece,37.984,23.728;Warsaw,Poland,52.23,21.012;Kraków,Poland,50.061,19.937;Prague,Czechia,50.088,14.421;Budapest,Hungary,47.498,19.04;Bucharest,Romania,44.432,26.106;Belgrade,Serbia,44.804,20.465;Zagreb,Croatia,45.814,15.978;Sofia,Bulgaria,42.698,23.324;Kyiv,Ukraine,50.455,30.524;Moscow,Russia,55.752,37.618;Saint Petersburg,Russia,59.939,30.314;Stockholm,Sweden,59.329,18.069;Oslo,Norway,59.913,10.746;Copenhagen,Denmark,55.676,12.566;Helsinki,Finland,60.17,24.935;Reykjavik,Iceland,64.135,-21.895;New York,United States,40.714,-74.006;Los Angeles,United States,34.052,-118.244;Chicago,United States,41.85,-87.65;Houston,United States,29.763,-95.363;Miami,United States,25.774,-80.194;San Francisco,United States,37.775,-122.419;Seattle,United States,47.606,-122.332;Boston,United States,42.358,-71.06;Washington,United States,38.895,-77.036;Atlanta,United States,33.749,-84.388;Dallas,United States,32.783,-96.807;Las Vegas,United States,36.175,-115.137;Nashville,United States,36.166,-86.784;New Orleans,United States,29.955,-90.075;Detroit,United States,42.331,-83.046;Philadelphia,United States,39.952,-75.164;Austin,United States,30.267,-97.743;Denver,United States,39.739,-104.985;Toronto,Canada,43.653,-79.384;Vancouver,Canada,49.651,-125.449;Montréal,Canada,45.509,-73.588;Ottawa,Canada,45.411,-75.698;Calgary,Canada,51.05,-114.085;Mexico City,Mexico,19.428,-99.128;Guadalajara,Mexico,20.677,-103.347;Monterrey,Mexico,25.684,-100.317;Havana,Cuba,23.133,-82.383;Kingston,Jamaica,17.997,-76.794;São Paulo,Brazil,-23.547,-46.636;Rio de Janeiro,Brazil,-22.906,-43.182;Brasília,Brazil,-15.78,-47.93;Salvador,Brazil,-12.976,-38.491;Buenos Aires,Argentina,-34.613,-58.377;Santiago,Chile,-33.457,-70.648;Bogotá,Colombia,4.61,-74.082;Medellín,Colombia,6.245,-75.572;Lima,Peru,-12.043,-77.028;Caracas,Venezuela,10.488,-66.879;Montevideo,Uruguay,-34.903,-56.188";
        public static List<City> All { get { return all ?? (all = Data.Split(';').Select(x => x.Split(',')).Where(p => p.Length == 4).Select(p => new City { Name = p[0], Country = p[1], Lat = double.Parse(p[2], CultureInfo.InvariantCulture), Lon = double.Parse(p[3], CultureInfo.InvariantCulture) }).ToList()); } }
        // Places outside the built-in list, from the open place directory.
        public static List<City> Find(string text)
        {
            var d = Web.Js.Deserialize<Dictionary<string, object>>(Web.Get("https://geocoding-api.open-meteo.com/v1/search?count=12&language=en&format=json&name=" + Uri.EscapeDataString(text), 1 << 20)); object r; var l = new List<City>(); if (!d.TryGetValue("results", out r)) return l;
            foreach (Dictionary<string, object> x in (System.Collections.IEnumerable)r) { object n, c, a; if (!x.TryGetValue("name", out n) || !x.TryGetValue("latitude", out a)) continue; x.TryGetValue("country", out c); object q; x.TryGetValue("admin1", out q); l.Add(new City { Name = n + "", Country = (q == null ? "" : q + ", ") + c, Lat = Convert.ToDouble(a), Lon = Convert.ToDouble(x["longitude"]) }); } return l;
        }
        // Stations within reach of a place, and those named after it, each once.
        public static List<Station> Stations(string key, string text)
        {
            var p = key.Split('|'); string town = p[0].Split(',')[0].Trim(), land = p[0].Split(',').Last().Trim(), name = text == "" ? "" : "&name=" + Uri.EscapeDataString(text); var got = new List<Dictionary<string, object>>(); const string q = "stations/search?hidebroken=true&order=clickcount&reverse=true&limit=200";
            Func<int, List<Dictionary<string, object>>> near = m => Web.Ask(q + "&geo_lat=" + p[1] + "&geo_long=" + p[2] + "&geo_distance=" + m + name); var a = near(45000); if (a.Count < 8) a = near(120000); got.AddRange(a); var c = "&countryExact=true&country=" + Uri.EscapeDataString(land == "United States" ? "The United States Of America" : land == "United Kingdom" ? "The United Kingdom Of Great Britain And Northern Ireland" : land);
            foreach (var more in new[] { "&name=", "&tag=", "&state=" }) try { if (text != "" && more == "&name=") continue; got.AddRange(Web.Ask(q + c + more + Uri.EscapeDataString(town) + (more == "&name=" ? "" : name))); } catch { }
            var url = new HashSet<string>(); var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase); var l = new List<KeyValuePair<bool, Station>>();
            foreach (var d in got) { var s = Web.From(d); if (s == null || !url.Add(s.Url) || !names.Add(Regex.Replace(s.Name, @"[\W_]+", ""))) continue; object g; double far = 0; if (d.TryGetValue("geo_distance", out g) && g != null && double.TryParse(Convert.ToString(g, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out far)) s.Note = (far < 1000 ? "In the centre" : (far / 1000).ToString("0") + " km away") + (s.Note == "" ? "" : " · " + s.Note); l.Add(new KeyValuePair<bool, Station>(far > 45000, s)); } return l.OrderBy(x => x.Key).Select(x => x.Value).ToList();
        }
    }

    // A tuning scale from 87.5 to 108 with the stations of the list on it.
    public class Dial : FrameworkElement
    {
        public const double Lo = 87.5, Hi = 108; public class Mark { public double At; public bool Real; public Station S; }
        public List<Mark> Marks = new List<Mark>(); double needle = 98, aim = 98; bool drag; public Action<Mark> Tune; public Action<double> Moving; public Action Dropped; public double Needle { get { return needle; } }
        public Dial() { Height = 86; Focusable = true; Cursor = Cursors.SizeWE; ClipToBounds = true; AutomationProperties.SetName(this, "Tuning dial"); }
        static readonly Regex freq = new Regex(@"(?<![\d.,])(8[7-9]|9\d|10[0-8])([.,]\d{1,2})?(?![\d])(\s*(fm|mhz))?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        // The FM frequency written in a station's name, or 0.
        public static double Frequency(string name) { foreach (Match m in freq.Matches(name ?? "")) { if (!m.Groups[2].Success && !m.Groups[4].Success && !Regex.IsMatch(name.Substring(0, m.Index), @"\bfm\s*$", RegexOptions.IgnoreCase)) continue; double f; if (double.TryParse(m.Groups[1].Value + m.Groups[2].Value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out f) && f >= Lo && f <= Hi) return f; } return 0; }
        // Real frequencies first; other stations get the free places between them.
        public static List<Mark> Place(IEnumerable<Station> l)
        {
            var r = new List<Mark>(); var used = new HashSet<int>(); Func<int, bool> free = k => k >= 875 && k <= 1080 && !used.Contains(k); var rest = new List<Station>();
            foreach (var s in l.Where(s => s.Url != null).Take(100)) { double f = Frequency(s.Name); if (f == 0) { rest.Add(s); continue; } int k = (int)Math.Round(f * 10), at = k; for (int d = 1; !free(at) && d < 206; d++) at = free(k + d) ? k + d : free(k - d) ? k - d : at; used.Add(at); r.Add(new Mark { S = s, At = at / 10.0, Real = at == k }); }
            var open = Enumerable.Range(875, 206).Where(k => free(k) && k % 2 == 1 && !used.Contains(k - 1) && !used.Contains(k + 1)).ToList(); if (open.Count < rest.Count) open = Enumerable.Range(875, 206).Where(free).ToList(); for (int i = 0; i < rest.Count && open.Count > 0; i++) r.Add(new Mark { S = rest[i], At = open[(int)((i + 0.5) * open.Count / rest.Count)] / 10.0 });
            return r.OrderBy(m => m.At).ToList();
        }
        public void Fill(IEnumerable<Station> l) { Marks = Place(l); InvalidateVisual(); }
        public Mark Near(double f) { return Marks.Count == 0 ? null : Marks.OrderBy(m => Math.Abs(m.At - f)).First(); }
        public Mark At(string url) { return url == null ? null : Marks.FirstOrDefault(m => m.S.Url == url); }
        public Mark Next(int d) { if (Marks.Count == 0) return null; return d > 0 ? Marks.FirstOrDefault(m => m.At > needle + 0.01) ?? Marks[0] : Marks.LastOrDefault(m => m.At < needle - 0.01) ?? Marks[Marks.Count - 1]; }
        // The needle glides to its new place.
        public void Set(double f, bool now = false) { if (drag) return; aim = f; if (now || !IsVisible) { needle = f; InvalidateVisual(); return; } CompositionTarget.Rendering -= Glide; CompositionTarget.Rendering += Glide; }
        void Glide(object s, EventArgs e) { needle += (aim - needle) * 0.22; if (Math.Abs(aim - needle) < 0.02 || !IsVisible || drag) { if (!drag) needle = aim; CompositionTarget.Rendering -= Glide; } InvalidateVisual(); }
        const double Pad = 22; double X(double f) { return Pad + (f - Lo) / (Hi - Lo) * Math.Max(1, ActualWidth - 2 * Pad); } double Freq(double x) { return Math.Max(Lo, Math.Min(Hi, Lo + (x - Pad) / Math.Max(1, ActualWidth - 2 * Pad) * (Hi - Lo))); }
        public void Grab(double x) { drag = true; needle = Freq(x); InvalidateVisual(); if (Moving != null) Moving(needle); }
        public void Let() { if (!drag) return; drag = false; if (Dropped != null) Dropped(); var m = Near(needle); if (m != null) { Set(m.At); if (Tune != null) Tune(m); } }
        public double PlaceOf(double f) { return X(f); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Grab(e.GetPosition(this).X); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) Grab(e.GetPosition(this).X); else { var f = Freq(e.GetPosition(this).X); var m = Near(f); ToolTip = m != null && Math.Abs(m.At - f) < 0.25 ? m.S.Name + (m.Real ? "" : "\nIts frequency is not known; this is only its place here") : null; } }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); Let(); } protected override void OnLostMouseCapture(MouseEventArgs e) { Let(); }
        protected override void OnKeyDown(KeyEventArgs e) { int d = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0; if (d == 0) return; e.Handled = true; var m = Next(d); if (m != null) { Set(m.At); if (Tune != null) Tune(m); } }
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this); }
        protected override void OnRender(DrawingContext g)
        {
            Func<string, System.Windows.Media.Brush> b = k => (System.Windows.Media.Brush)FindResource(k); double w = ActualWidth, h = ActualHeight; g.DrawRoundedRectangle(b("Raised"), new Pen(b("Line"), 1), new Rect(0.5, 0.5, Math.Max(0, w - 1), h - 1), 8, 8); if (w < 120) return; var thin = new Pen(b("Muted"), 1); var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int k = 176; k <= 216; k++) { double f = k / 2.0, x = Math.Round(X(f)) + 0.5; bool big = k % 4 == 0; g.DrawLine(thin, new Point(x, 30), new Point(x, big ? 44 : k % 2 == 0 ? 39 : 35)); if (big) { var t = new FormattedText(f.ToString("0"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 12, b("Text"), dpi); g.DrawText(t, new Point(x - t.Width / 2, 10)); } }
            foreach (var m in Marks) g.DrawRoundedRectangle(m.Real ? b("Text") : b("Muted"), null, new Rect(X(m.At) - 1.5, 56, 3, m.Real ? 16 : 10), 1.5, 1.5); double n = X(needle); g.DrawRectangle(b("Accent"), null, new Rect(n - 1.25, 6, 2.5, h - 12)); g.DrawEllipse(b("Accent"), null, new Point(n, 50), 5, 5);
        }
    }

    // The hiss between stations.
    public sealed class Hiss
    {
        volatile bool on; volatile float level; Thread run; readonly Func<double> volume; public Hiss(Func<double> volume) { this.volume = volume; } public bool On { get { return on; } }
        public void Set(double v) { level = (float)Math.Max(0, Math.Min(1, v)); if (on) return; on = true; if (run != null && run.IsAlive) return; run = new Thread(Go) { IsBackground = true, Name = "Radio hiss" }; run.Start(); }
        public void Stop() { on = false; }
        void Go()
        {
            try { using (var o = new WaveOut("")) { var r = new Random(); var d = new short[960]; double a = 0, g = 0, wob = 0; while (on || g > 0.002) { double want = on ? level * volume() * 0.1 : 0; for (int i = 0; i < 480; i++) { g += (want - g) * 0.002; wob += 0.0004; double x = r.NextDouble() * 2 - 1; a += (x - a) * (0.35 + 0.2 * Math.Sin(wob)); if (r.Next(9000) == 0) a += 2; d[i * 2] = d[i * 2 + 1] = (short)(Math.Max(-1, Math.Min(1, a * g)) * 30000); } if (!o.Write(d, true)) break; } } } catch { }
        }
    }

    public partial class Shell
    {
        public Dial Tuner; public Hiss Noise; System.Windows.Threading.DispatcherTimer scanTimer; public bool Scanning { get { return scanTimer != null && scanTimer.IsEnabled; } }
        void WireDial()
        {
            Tuner = new Dial(); F<Border>("DialSlot").Child = Tuner; Noise = new Hiss(() => S.Muted ? 0 : Math.Min(1, S.Volume / 100.0)); scanTimer = Timer(9000, () => TuneNext(1)); Tuner.Tune = m => { ScanStop(); TuneTo(m); };
            Tuner.Moving = f => { ScanStop(); var m = Tuner.Near(f); double d = m == null ? 9 : Math.Abs(m.At - f); DialText(d < 0.12 ? m : null, f); if (S.RadioHiss) { if (LiveNow != null && !Paused) Engine.Set("pause", true); Noise.Set(d < 0.12 ? 0.05 : Math.Min(1, 0.35 + d * 2)); } }; Tuner.Dropped = () => { System.Windows.Threading.DispatcherTimer stop = null; stop = Timer(700, () => { stop.Stop(); Noise.Stop(); }); stop.Start(); };
            Click("BtnDialDown", () => { ScanStop(); TuneNext(-1); }); Click("BtnDialUp", () => { ScanStop(); TuneNext(1); }); Click("BtnDialScan", () => { if (Scanning) ScanStop(); else { TuneNext(1); scanTimer.Start(); F<Button>("BtnDialScan").Content = "Stop scan"; } }); var h = F<CheckBox>("DialHiss"); h.IsChecked = S.RadioHiss; AutomationProperties.SetName(h, "Static between stations"); h.Click += (s, e) => { S.RadioHiss = h.IsChecked == true; if (!S.RadioHiss) Noise.Stop(); SaveSoon(); };
        }
        void ScanStop() { if (scanTimer == null) return; scanTimer.Stop(); F<Button>("BtnDialScan").Content = "Scan"; }
        void TuneNext(int d) { var m = Tuner.Next(d); if (m == null) { ScanStop(); return; } Tuner.Set(m.At); TuneTo(m); }
        void TuneTo(Dial.Mark m) { var l = Tuner.Marks.Select(x => x.S).ToList(); DialText(m, m.At); PlayStations(l, l.IndexOf(m.S)); }
        void DialText(Dial.Mark m, double f) { F<TextBlock>("DialFreq").Text = m != null && !m.Real ? "– –" : f.ToString("0.0", CultureInfo.InvariantCulture); F<TextBlock>("DialName").Text = m == null ? "…" : m.S.Name; F<TextBlock>("DialNote").Text = m == null ? "" : m.Real ? "FM, MHz" : "Internet station without a known frequency"; }
        // The dial belongs to lists of radio stations.
        void FillDial(List<Station> l) { bool on = l.Any(s => s.Url != null && !s.Tv) && !station.StartsWith("tv|"); F<FrameworkElement>("DialRow").Visibility = Vis(on); if (!on) { ScanStop(); return; } Tuner.Fill(l.Where(s => !s.Tv)); var m = Tuner.At(LiveNow == null ? null : LiveNow.Url); if (m != null) { Tuner.Set(m.At, true); DialText(m, m.At); } else if (F<TextBlock>("DialName").Text == "") { m = Tuner.Near(98); if (m != null) Tuner.Set(m.At, true); F<TextBlock>("DialFreq").Text = "FM"; F<TextBlock>("DialName").Text = "Drag the needle to tune"; } }
        void DialMark(string url) { if (Tuner == null) return; var m = Tuner.At(url); if (m != null) { Tuner.Set(m.At); DialText(m, m.At); } }
        void FillCities(int id, string key, string text)
        {
            if (key == null)
            {
                Action<List<City>, bool> show = (l, busy) => ShowStations(l.Select(c => new Station { Name = c.Name, Note = c.Country, Right = "", Go = c.Go }).ToList(), "Cities", busy ? "Looking for more places…" : text == "" ? l.Count + " cities; type any other town in the search box" : l.Count + (l.Count == 1 ? " place" : " places"), false, false);
                var here = City.All.Where(c => text == "" || c.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0 || c.Country.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); if (text.Length < 3 || here.Count > 5) { show(here, false); return; } show(here, true);
                Task.Run(() => City.Find(text)).ContinueWith(t => Ui(() => { if (id != radioAsk || closing) return; if (!t.IsFaulted) here.AddRange(t.Result.Where(c => !here.Any(h => Math.Abs(h.Lat - c.Lat) < 0.1 && Math.Abs(h.Lon - c.Lon) < 0.1)).ToList()); show(here, false); })); return;
            }
            var name = key.Split('|')[0]; RadioBusy(name); Task.Run(() => City.Stations(key, text)).ContinueWith(t => Ui(() => { if (id != radioAsk || closing) return; if (t.IsFaulted) { RadioTrouble("The radio directory could not be reached. Check the internet connection, then try again."); return; } if (t.Result.Count > 0 && S.RadioCity != key) { S.RadioCity = key; SaveSoon(); } ShowStations(t.Result, name, t.Result.Count + (t.Result.Count == 1 ? " station" : " stations") + " in and around the city", false, false); if (t.Result.Count == 0 && text == "") F<TextBlock>("RadioText").Text = "The directory knows no stations near this place"; }));
        }
    }
}
