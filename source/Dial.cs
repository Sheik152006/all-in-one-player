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
using System.Windows.Controls.Primitives;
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
            Func<int, List<Dictionary<string, object>>> near = m => Web.Ask(q + "&geo_lat=" + p[1] + "&geo_long=" + p[2] + "&geo_distance=" + m + name); var a = near(45000); if (a.Count < 8) a = near(120000); got.AddRange(a); var c = "&countryExact=true&country=" + Uri.EscapeDataString(OnAir.Land(land));
            foreach (var more in new[] { "&name=", "&tag=", "&state=" }) try { if (text != "" && more == "&name=") continue; got.AddRange(Web.Ask(q + c + more + Uri.EscapeDataString(town) + (more == "&name=" ? "" : name))); } catch { }
            var url = new HashSet<string>(); var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase); var l = new List<KeyValuePair<bool, Station>>();
            foreach (var d in got) { var s = Web.From(d); if (s == null || !url.Add(s.Url) || !names.Add(Regex.Replace(s.Name, @"[\W_]+", ""))) continue; object g; double far = 0; if (d.TryGetValue("geo_distance", out g) && g != null && double.TryParse(Convert.ToString(g, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out far)) s.Note = (far < 1000 ? "In the centre" : (far / 1000).ToString("0") + " km away") + (s.Note == "" ? "" : " · " + s.Note); l.Add(new KeyValuePair<bool, Station>(far > 45000, s)); } return l.OrderBy(x => x.Key).Select(x => x.Value).ToList();
        }
    }

    // A tuning scale from 87.5 to 108 with the stations of the list on it.
    public class Dial : FrameworkElement
    {
        public const double Lo = 87.5, Hi = 108; public class Mark { public double At; public Station S; }
        public List<Mark> Marks = new List<Mark>(); double needle = 98, aim = 98; bool drag; public Action<double> Tune, Moving; public Action Dropped; public double Needle { get { return needle; } } public double Aim { get { return aim; } }
        public Dial() { Height = 86; Focusable = true; Cursor = Cursors.SizeWE; ClipToBounds = true; AutomationProperties.SetName(this, "Tuning dial"); }
        static readonly Regex freq = new Regex(@"(?<![\d.,])(8[7-9]|9\d|10[0-8])([.,]\d{1,2})?(?![\d])(\s*(fm|mhz))?", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        // The FM frequency written in a station's name, or 0.
        public static double Frequency(string name) { foreach (Match m in freq.Matches(name ?? "")) { if (!m.Groups[2].Success && !m.Groups[4].Success && !Regex.IsMatch(name.Substring(0, m.Index), @"\bfm\s*$", RegexOptions.IgnoreCase)) continue; double f; if (double.TryParse(m.Groups[1].Value + m.Groups[2].Value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out f) && f >= Lo && f <= Hi) return f; } return 0; }
        // Only stations whose name tells their frequency have a place; the first one on a frequency keeps it.
        public static List<Mark> Place(IEnumerable<Station> l)
        {
            var r = new Dictionary<int, Mark>(); foreach (var s in l) { if (s.Url == null || s.Tv) continue; double f = Frequency(s.Name); int k = (int)Math.Round(f * 20); if (f > 0 && !r.ContainsKey(k)) r[k] = new Mark { S = s, At = f }; } return r.Values.OrderBy(m => m.At).ToList();
        }
        // True when the name tells this frequency, also as one of several.
        public static bool Tells(string name, double f) { if (Math.Abs(Frequency(name) - f) < 0.001) return true; foreach (Match m in freq.Matches(name ?? "")) { double v; if (m.Groups[2].Success && double.TryParse(m.Groups[1].Value + m.Groups[2].Value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out v) && Math.Abs(v - f) < 0.001) return true; } return false; }
        public void Fill(IEnumerable<Station> l) { Marks = Place(l); InvalidateVisual(); }
        public Mark Near(double f) { return Marks.Count == 0 ? null : Marks.OrderBy(m => Math.Abs(m.At - f)).First(); }
        public Mark At(string url) { return url == null ? null : Marks.FirstOrDefault(m => m.S.Url == url); }
        public Mark Next(int d) { if (Marks.Count == 0) return null; return d > 0 ? Marks.FirstOrDefault(m => m.At > aim + 0.01) ?? Marks[0] : Marks.LastOrDefault(m => m.At < aim - 0.01) ?? Marks[Marks.Count - 1]; }
        // The needle glides to its new place.
        public void Set(double f, bool now = false) { if (drag) return; aim = f; if (now || !IsVisible) { needle = f; InvalidateVisual(); return; } CompositionTarget.Rendering -= Glide; CompositionTarget.Rendering += Glide; }
        void Glide(object s, EventArgs e) { needle += (aim - needle) * 0.22; if (Math.Abs(aim - needle) < 0.02 || !IsVisible || drag) { if (!drag) needle = aim; CompositionTarget.Rendering -= Glide; } InvalidateVisual(); }
        const double Pad = 22; double X(double f) { return Pad + (f - Lo) / (Hi - Lo) * Math.Max(1, ActualWidth - 2 * Pad); } double Freq(double x) { return Math.Max(Lo, Math.Min(Hi, Lo + (x - Pad) / Math.Max(1, ActualWidth - 2 * Pad) * (Hi - Lo))); }
        public void Grab(double x) { drag = true; aim = needle = Math.Round(Freq(x), 1); InvalidateVisual(); if (Moving != null) Moving(needle); }
        public void Let() { if (!drag) return; drag = false; if (Dropped != null) Dropped(); if (Tune != null) Tune(needle); }
        public double PlaceOf(double f) { return X(f); }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Grab(e.GetPosition(this).X); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) Grab(e.GetPosition(this).X); else { var f = Freq(e.GetPosition(this).X); var m = Near(f); ToolTip = m != null && Math.Abs(m.At - f) < 0.25 ? m.At.ToString("0.0#", CultureInfo.InvariantCulture) + "  " + m.S.Name : f.ToString("0.0", CultureInfo.InvariantCulture); } }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); Let(); } protected override void OnLostMouseCapture(MouseEventArgs e) { Let(); }
        protected override void OnKeyDown(KeyEventArgs e) { int d = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0; if (d == 0) return; e.Handled = true; double f = Math.Round(Math.Max(Lo, Math.Min(Hi, aim + d * 0.1)), 1); Set(f, true); if (Tune != null) Tune(f); }
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this); }
        protected override void OnRender(DrawingContext g)
        {
            Func<string, System.Windows.Media.Brush> b = k => (System.Windows.Media.Brush)FindResource(k); double w = ActualWidth, h = ActualHeight; g.DrawRoundedRectangle(b("Raised"), new Pen(b("Line"), 1), new Rect(0.5, 0.5, Math.Max(0, w - 1), h - 1), 8, 8); if (w < 120) return; var thin = new Pen(b("Muted"), 1); var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            for (int k = 176; k <= 216; k++) { double f = k / 2.0, x = Math.Round(X(f)) + 0.5; bool big = k % 4 == 0; g.DrawLine(thin, new Point(x, 30), new Point(x, big ? 44 : k % 2 == 0 ? 39 : 35)); if (big) { var t = new FormattedText(f.ToString("0"), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 12, b("Text"), dpi); g.DrawText(t, new Point(x - t.Width / 2, 10)); } }
            foreach (var m in Marks) g.DrawRoundedRectangle(b("Text"), null, new Rect(X(m.At) - 1.5, 56, 3, 16), 1.5, 1.5); double n = X(needle); g.DrawRectangle(b("Accent"), null, new Rect(n - 1.25, 6, 2.5, h - 12)); g.DrawEllipse(b("Accent"), null, new Point(n, 50), 5, 5);
        }
    }

    // Finds the stations that broadcast on a frequency and can also be heard on the internet.
    public static class OnAir
    {
        static readonly Dictionary<double, List<Station>> known = new Dictionary<double, List<Station>>(); static string knownFor; const string Ask = "stations/search?hidebroken=true&order=clickcount&reverse=true";
        public static string Land(string s) { return s == "United States" ? "The United States Of America" : s == "United Kingdom" ? "The United Kingdom Of Great Britain And Northern Ireland" : s; }
        // The country of the chosen city, or else the one Windows is set to.
        public static string Home(string city) { if (!string.IsNullOrEmpty(city)) return Land(city.Split('|')[0].Split(',').Last().Trim()); try { return Land(RegionInfo.CurrentRegion.EnglishName); } catch { return ""; } }
        public static bool IsAm(double f) { return f >= 530; }
        public static string Text(double f) { return f.ToString(IsAm(f) ? "0" : "0.0#", CultureInfo.InvariantCulture); }
        // Reads "93.5", "93,5 FM", "101.55 MHz", "AM 1010" or "720 kHz"; 0 when it is no radio frequency.
        public static double Read(string s) { var m = Regex.Match(s ?? "", @"^\s*(?:fm|am)?\s*(\d{2,4}(?:[.,]\d{1,2})?)\s*(?:fm|am|mhz|khz)?\s*$", RegexOptions.IgnoreCase); double f; if (!m.Success || !double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out f)) return 0; return f >= Dial.Lo && f <= Dial.Hi ? Math.Round(f * 20) / 20 : f >= 530 && f <= 1710 ? Math.Round(f) : 0; }
        public static bool Fits(string name, double f) { return IsAm(f) ? Regex.IsMatch(name ?? "", @"(?<![\d.,])" + Text(f) + @"\s*(am|khz)\b|\b(am|mw)\s*" + Text(f) + @"(?![\d.,]\d|\d)", RegexOptions.IgnoreCase) : Dial.Tells(name, f); }
        // The nearest first: around the city, then the country, then the rest of the world by popularity.
        public static List<Station> Find(double f, string city)
        {
            lock (known) { List<Station> had; if (knownFor != city) { known.Clear(); knownFor = city; } if (known.TryGetValue(f, out had)) return had; }
            var t = Text(f); var names = IsAm(f) ? new[] { t + " AM", "AM " + t, t + "AM", t + " kHz" } : f == Math.Floor(f) ? new[] { t, t.Split('.')[0] + " FM", "FM " + t.Split('.')[0], t.Replace('.', ',') } : new[] { t, t.Replace('.', ',') };
            var jobs = names.Select(n => Task.Run(() => Web.Ask(Ask + "&limit=150&name=" + Uri.EscapeDataString(n)))).ToArray(); try { Task.WaitAll(jobs); } catch (AggregateException ex) { if (jobs.All(j => j.IsFaulted)) throw ex.InnerException; }
            double lat = 0, lon = 0; bool at = false; if (!string.IsNullOrEmpty(city)) { var p = city.Split('|'); at = p.Length > 2 && double.TryParse(p[1], NumberStyles.Any, CultureInfo.InvariantCulture, out lat) && double.TryParse(p[2], NumberStyles.Any, CultureInfo.InvariantCulture, out lon); } var home = Home(city);
            var url = new HashSet<string>(); var l = new List<KeyValuePair<double, Station>>(); foreach (var d in jobs.Where(j => !j.IsFaulted).SelectMany(j => j.Result))
            {
                var s = Web.From(d); if (s == null || !Fits(s.Name, f) || !url.Add(s.Url)) continue; double a, b, far = 1e9; if (at && Num(d, "geo_lat", out a) && Num(d, "geo_long", out b)) far = Km(lat, lon, a, b); bool same = string.Equals(Web.NameOf(d, "country"), home, StringComparison.OrdinalIgnoreCase); l.Add(new KeyValuePair<double, Station>(far < 150 ? far : same ? 1000 : 2000, s));
            }
            var r = l.OrderBy(x => x.Key).Select(x => x.Value).ToList(); if (jobs.All(j => !j.IsFaulted)) lock (known) if (knownFor == city) known[f] = r; return r;
        }
        // Every station of the country whose name tells its frequency.
        public static List<Station> Band(string city) { return Web.Ask(Ask + "&limit=3000&countryExact=true&country=" + Uri.EscapeDataString(Home(city))).Select(Web.From).Where(s => s != null && Dial.Frequency(s.Name) > 0).ToList(); }
        static bool Num(Dictionary<string, object> d, string k, out double v) { object o; v = 0; return d.TryGetValue(k, out o) && o != null && double.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out v); }
        static double Km(double a, double b, double c, double d) { double r = Math.PI / 180, x = Math.Sin((c - a) * r / 2), y = Math.Sin((d - b) * r / 2); return 12742 * Math.Asin(Math.Min(1, Math.Sqrt(x * x + Math.Cos(a * r) * Math.Cos(c * r) * y * y))); }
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
            Tuner = new Dial(); F<Border>("DialSlot").Child = Tuner; Noise = new Hiss(() => S.Muted ? 0 : Math.Min(1, S.Volume / 100.0)); scanTimer = Timer(9000, () => TuneNext(1)); Tuner.Tune = f => { ScanStop(); TuneTo(f); }; deadTimer = Timer(10000, () => { deadTimer.Stop(); if (tuned > 0 && LiveNow != null && !Paused && Pos < 0.1) NextOnAir(); });
            var box = F<TextBox>("DialGo"); AutomationProperties.SetName(box, "Frequency to tune to"); box.TextChanged += (s, e) => F<TextBlock>("DialGoHint").Visibility = Vis(box.Text == ""); box.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; TuneTyped(); } }; Click("BtnDialGo", TuneTyped); Click("BtnDialOther", OtherOnAir);
            Tuner.Moving = f => { ScanStop(); var m = Tuner.Near(f); double d = m == null ? 9 : Math.Abs(m.At - f); tuneAsk++; deadTimer.Stop(); DialSay(OnAir.Text(f), d < 0.03 ? m.S.Name : "…", "FM, MHz", 0); if (S.RadioHiss) { if (LiveNow != null && !Paused) Engine.Set("pause", true); Noise.Set(d < 0.03 ? 0.05 : Math.Min(1, 0.35 + d * 2)); } }; Tuner.Dropped = () => { System.Windows.Threading.DispatcherTimer stop = null; stop = Timer(700, () => { stop.Stop(); Noise.Stop(); }); stop.Start(); };
            Click("BtnDialDown", () => { ScanStop(); TuneNext(-1); }); Click("BtnDialUp", () => { ScanStop(); TuneNext(1); }); Click("BtnDialScan", () => { if (Scanning) ScanStop(); else { TuneNext(1); scanTimer.Start(); F<Button>("BtnDialScan").Content = "Stop scan"; } }); var h = F<CheckBox>("DialHiss"); h.IsChecked = S.RadioHiss; AutomationProperties.SetName(h, "Static between stations"); h.Click += (s, e) => { S.RadioHiss = h.IsChecked == true; if (!S.RadioHiss) Noise.Stop(); SaveSoon(); };
        }
        void ScanStop() { if (scanTimer == null) return; scanTimer.Stop(); F<Button>("BtnDialScan").Content = "Scan"; }
        System.Windows.Threading.DispatcherTimer deadTimer; double tuned; int tuneAsk; List<Station> onAir = new List<Station>(), band; string bandFor; public double Tuned { get { return tuned; } } public List<Station> OnThisFrequency { get { return onAir; } }
        // To the next frequency that has a station of the list or the country; one step of 0.1 when none is known.
        void TuneNext(int d) { Action go = () => { var m = Tuner.Next(d); double f = m != null ? m.At : Math.Round(Tuner.Aim + d * 0.1, 1); if (f > Dial.Hi) f = Dial.Lo; if (f < Dial.Lo) f = Dial.Hi; Tuner.Set(f); TuneTo(f); }; if (bandFor == S.RadioCity) { go(); return; } LoadBand(go); }
        void LoadBand(Action then) { var city = S.RadioCity; if (bandFor == city) return; bandFor = city; Task.Run(() => OnAir.Band(city)).ContinueWith(t => Ui(() => { if (closing) return; if (t.IsFaulted) bandFor = null; else band = t.Result; Tuner.Fill(stations.Concat(band ?? new List<Station>())); if (then != null) then(); })); }
        public void TuneTyped() { var b = F<TextBox>("DialGo"); double f = OnAir.Read(b.Text); if (f == 0) { Say("Type an FM frequency from 87.5 to 108, or an AM one from 530 to 1710"); return; } ScanStop(); b.Text = ""; if (!OnAir.IsAm(f)) Tuner.Set(f); TuneTo(f); }
        // Plays what is on a frequency: the station of the list first, then the nearest one of the directory.
        public void TuneTo(double f)
        {
            int ask = ++tuneAsk; deadTimer.Stop(); var here = OnAir.IsAm(f) ? new List<Station>() : stations.Concat(band ?? new List<Station>()).Where(s => s.Url != null && !s.Tv && Dial.Tells(s.Name, f)).ToList(); DialSay(OnAir.Text(f), "Looking for a station…", Unit(f), 0); var city = S.RadioCity; LoadBand(null);
            Task.Run(() => OnAir.Find(f, city)).ContinueWith(t => Ui(() =>
            {
                if (ask != tuneAsk || closing) return; var l = here.Concat(t.IsFaulted ? new List<Station>() : t.Result).GroupBy(s => s.Url).Select(g => g.First()).ToList(); onAir = l; tuned = f; if (l.Count > 0) { PlayOnAir(0); return; }
                if (LiveNow != null && !Paused) Engine.Set("pause", true); DialSay(OnAir.Text(f), t.IsFaulted ? "The radio directory could not be reached" : "Nothing found here", t.IsFaulted ? "Check the internet connection, then tune again" : "No internet station names this frequency", 0);
            }));
        }
        static string Unit(double f) { return OnAir.IsAm(f) ? "AM, kHz" : "FM, MHz"; }
        void PlayOnAir(int i) { if (i < 0 || i >= onAir.Count) return; double f = tuned; Noise.Stop(); PlayStations(onAir, i); tuned = f; DialMark(onAir[i].Url); deadTimer.Stop(); deadTimer.Start(); }
        // A silent station makes way for the next one on the same frequency.
        bool NextOnAir() { if (tuned == 0 || LiveNow == null || View != "radio") return false; int i = onAir.FindIndex(s => s.Url == LiveNow.Url); if (i < 0 || i + 1 >= onAir.Count || i >= 7) return false; PlayOnAir(i + 1); return true; }
        void OtherOnAir() { var m = new ContextMenu(); var now = LiveNow == null ? null : LiveNow.Url; for (int k = 0; k < Math.Min(40, onAir.Count); k++) { int i = k; var s = onAir[k]; Item(m, s.Name + (s.Note == "" ? "" : "  ·  " + s.Note.Split('·')[0].Trim()), s.Url == now, () => { ScanStop(); PlayOnAir(i); }); } Pop(m, F<Button>("BtnDialOther"), PlacementMode.Top); }
        void DialSay(string f, string name, string note, int others) { F<TextBlock>("DialFreq").Text = f; F<TextBlock>("DialName").Text = name; F<TextBlock>("DialNote").Text = note; var b = F<Button>("BtnDialOther"); b.Visibility = Vis(others > 1); b.Content = others + " stations"; }
        // The dial belongs to the radio pages.
        void FillDial(List<Station> l) { bool on = !station.StartsWith("tv|"); F<FrameworkElement>("DialRow").Visibility = Vis(on); if (!on) { ScanStop(); return; } Tuner.Fill(l.Concat(band ?? new List<Station>())); if (F<TextBlock>("DialName").Text == "") DialSay("FM", "Drag the needle or type a frequency", "Internet stations on that frequency, the nearest first", 0); DialMark(LiveNow == null ? null : LiveNow.Url); }
        void DialMark(string url)
        {
            if (Tuner == null || url == null || LiveNow == null || LiveNow.Tv) return; if (tuned > 0 && onAir.Any(s => s.Url == url)) { var s = onAir.First(x => x.Url == url); if (!OnAir.IsAm(tuned)) Tuner.Set(tuned); DialSay(OnAir.Text(tuned), s.Name, Unit(tuned) + (s.Note == "" ? "" : " · " + s.Note.Split('·')[0].Trim()), onAir.Count); return; }
            tuned = 0; double f = Dial.Frequency(LiveNow.Name); if (f > 0) Tuner.Set(f); DialSay(f > 0 ? OnAir.Text(f) : "FM", LiveNow.Name, f > 0 ? "FM, MHz" : "This station does not name its frequency", 0);
        }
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
