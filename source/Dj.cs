// The DJ page: two decks, a mixer and Auto DJ. The sound itself is made in DjEngine.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AioPlayer
{
    public class DjWave : FrameworkElement
    {
        public bool Zoom { get; set; } public DjDeck Deck; public event Action<double> Asked; public event Action<bool> Held; double grab, start; long drawn = -1; object song; double looped;
        const double Wide = 8;   // seconds shown in the moving view
        static System.Windows.Media.Brush Key(string k) { return (System.Windows.Media.Brush)Application.Current.Resources[k]; }
        public void Refresh() { if (Deck == null || !IsVisible) return; long k = Deck.Song == null ? -2 : (long)(Deck.Pos / DjSong.Hz * (Zoom ? ActualWidth / Wide : ActualWidth / Deck.Song.Length)); double l = (Deck.Looping ? 1 : 0) + Deck.LoopA + Deck.LoopB * 3 + Deck.Hot.Sum() + Deck.Cue * 7; if (k == drawn && song == Deck.Song && l == looped) return; drawn = k; song = Deck.Song; looped = l; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; d.DrawRoundedRectangle(Key("Field"), null, new Rect(0, 0, w, h), 4, 4); var s = Deck == null ? null : Deck.Song; if (s == null || w < 10) return; double now = Deck.Pos / DjSong.Hz, from = Zoom ? now - Wide / 2 : 0, span = Zoom ? Wide : s.Length; Func<double, double> X = t => (t - from) / span * w; d.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            if (Deck.LoopB > Deck.LoopA && Deck.LoopA >= 0) { double a = X(Deck.LoopA / DjSong.Hz), b = X(Deck.LoopB / DjSong.Hz); if (b > 0 && a < w) d.DrawRectangle(Key(Deck.Looping ? "Soft" : "Hover"), null, new Rect(new Point(Math.Max(0, a), 0), new Point(Math.Min(w, b), h))); }
            // Each stretch of the wave is drawn once into a small picture; after that it only slides along.
            string need = w + "x" + h + "|" + s.Bpm + "|" + s.Beat0 + "|" + Key("Accent") + Key("Track") + Key("Text") + Key("Muted"); if (tileSong != s || need != tileFor) { tiles.Clear(); tileSong = s; tileFor = need; }
            double part = Zoom ? Wide / 2 : s.Length; for (int k = Math.Max(0, (int)Math.Floor(from / part)); k * part < Math.Min(from + span, s.Length); k++)
            {
                BitmapSource t; if (!tiles.TryGetValue(k, out t)) { foreach (var old in tiles.Keys.Where(o => Math.Abs(o - k) > 3).ToList()) tiles.Remove(old); tiles[k] = t = Tile(s, k * part, part, part / span * w, h); }
                if (t != null) d.DrawImage(t, new Rect(X(k * part), 0, part / span * w, h));
            }
            for (int i = -1; i < 8; i++) { double f = i < 0 ? Deck.Cue : Deck.Hot[i]; if (f < 0) continue; double x = X(f / DjSong.Hz); if (x < -2 || x > w + 2) continue; d.DrawRectangle(Key(i < 0 ? "Text" : "AccentText"), null, new Rect(x - 1, 0, 2, h)); if (i >= 0) d.DrawText(new FormattedText((i + 1).ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, Key("AccentText"), 1), new Point(x + 3, h - 14)); }
            double n = X(now); d.DrawRectangle(Key("Text"), null, new Rect(n - 1, 0, 2, h)); d.Pop();
        }
        readonly Dictionary<int, BitmapSource> tiles = new Dictionary<int, BitmapSource>(); object tileSong; string tileFor;
        static int Ink(string k) { var b = Key(k) as SolidColorBrush; var c = b == null ? Colors.Gray : b.Color; return c.A << 24 | (c.R * c.A / 255) << 16 | (c.G * c.A / 255) << 8 | c.B * c.A / 255; }
        BitmapSource Tile(DjSong s, double from, double span, double w, double h)
        {
            var src = PresentationSource.FromVisual(this); double sc = src == null ? 1 : src.CompositionTarget.TransformToDevice.M11; int W = Math.Max(1, (int)Math.Round(w * sc)), H = Math.Max(1, (int)Math.Round(h * sc)); var px = new int[W * H]; double per = span * DjSong.PerSec / W, mid = (H - 1) / 2.0; int gap = Math.Max(2, (int)Math.Round(2 * sc)), thick = Math.Max(1, gap * 2 / 3);
            for (int layer = 0; layer < 2; layer++)
            {
                var v = layer == 0 ? s.Peak : s.Low; int ink = Ink(layer == 0 ? "Track" : "Accent"); double full = layer == 0 ? 128 : 255, part = layer == 0 ? 0.94 : 0.8;
                for (int x = 0; x < W; x += gap) { int a = (int)(from * DjSong.PerSec + x * per), e = Math.Max(a + 1, (int)(from * DjSong.PerSec + (x + gap) * per)), m = 0; if (a >= v.Length) break; for (int i = Math.Max(0, a); i < e && i < v.Length; i++) if (v[i] > m) m = v[i]; int y = (int)(Math.Min(1, m / full) * mid * part), c = (int)mid; for (int r = c - y; r <= c + y; r++) for (int q = x; q < x + thick && q < W; q++) px[r * W + q] = ink; }
            }
            if (Zoom && s.Bpm > 0) { double beat = 60 / s.Bpm; for (double k = Math.Ceiling((from - s.Beat0) / beat); s.Beat0 + k * beat < Math.Min(from + span, s.Length); k++) { if (k < 0) continue; bool bar = ((long)k & 3) == 0; int x = (int)((s.Beat0 + k * beat - from) / span * W), ink = Ink(bar ? "Text" : "Muted"); for (int r = 0; r < Math.Min(H, (bar ? 9 : 5) * sc); r++) for (int q = x; q < x + (bar ? 2 : 1) && q < W; q++) px[r * W + q] = ink; } }
            var b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Pbgra32, null, px, W * 4); b.Freeze(); return b;
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (Deck == null || Deck.Song == null) return; grab = e.GetPosition(this).X; start = Deck.Pos; CaptureMouse(); if (Zoom) { if (Held != null) Held(true); } else Ask(grab / ActualWidth * Deck.Song.Frames); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (!IsMouseCaptured || Deck.Song == null) return; double x = e.GetPosition(this).X; Ask(Zoom ? start - (x - grab) / ActualWidth * Wide * DjSong.Hz : x / ActualWidth * Deck.Song.Frames); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!IsMouseCaptured) return; ReleaseMouseCapture(); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { if (Zoom && Held != null) Held(false); }
        void Ask(double f) { if (Asked != null) Asked(f); }
    }
    public class DjMark { public double Bpm, Energy, Beat0 = -1; public string Key; public double[] Hot; public string Path; }

    public partial class Shell
    {
        public DjMixer Dj; FrameworkElement deckA, deckB; DispatcherTimer djTick, djRest; bool settingDj; List<Song> djFiles = new List<Song>(); Dictionary<string, DjMark> marks; readonly int[] djLoad = new int[2]; public string DjProblem = ""; List<Song> queueAuto; int queueAt; bool loadingNext;
        string DjTemp { get { return Path.Combine(Store.Dir, "djtemp"); } }
        FrameworkElement Root(DjDeck d) { return d == Dj.A ? deckA : deckB; } T P<T>(DjDeck d, string n) where T : class { return Root(d).FindName(n) as T; }
        public DjDeck Deck(bool b) { return b ? Dj.B : Dj.A; }

        void EnterDj()
        {
            if (M && !Paused) Engine.Set("pause", true); if (Dj == null) BuildDj(); djRest.Stop(); djTick.Start(); FillDj(); if (!musicOpen) Task.Run(() => { Music.Load(); Ui(() => { if (View == "dj") FillDj(); }); });
        }
        void LeaveDj() { if (Dj == null) return; if (!Dj.A.Playing && !Dj.B.Playing && !Dj.Auto && !Dj.Box.On) { djTick.Stop(); djRest.Stop(); djRest.Start(); } }
        void BuildDj()
        {
            Page("Dj.xaml", "DjView"); if (!S.AutoNew) { S.AutoNew = true; if (S.AutoStyle == "Smooth") S.AutoStyle = "Live DJ"; if (S.AutoOrder == 0) S.AutoOrder = 4; SaveSoon(); } Dj = new DjMixer { Master = S.DjMaster, Curve = S.DjCurve, Device = S.DjOut, Ear = S.DjPhones }; Dj.Style = AutoStyle.All.FirstOrDefault(x => x.Name == S.AutoStyle) ?? AutoStyle.All[0]; Dj.MaxStretch = S.DjStretch / 100; try { if (Directory.Exists(DjTemp)) foreach (var f in Directory.GetFiles(DjTemp, "*.pcm")) try { File.Delete(f); } catch { } } catch { }
            marks = new Dictionary<string, DjMark>(StringComparer.OrdinalIgnoreCase); try { var p = Path.Combine(Store.Dir, "dj.json"); if (File.Exists(p)) foreach (var x in new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<DjMark>>(File.ReadAllText(p)) ?? new List<DjMark>()) if (x != null && x.Path != null) marks[x.Path] = x; } catch (Exception ex) { Store.Log("dj.json: " + ex.Message); }
            deckA = (FrameworkElement)XamlReader.Parse(Resource("Deck.xaml").Replace("@D@", "A")); deckB = (FrameworkElement)XamlReader.Parse(Resource("Deck.xaml").Replace("@D@", "B")); F<Border>("SlotA").Child = deckA; F<Border>("SlotB").Child = deckB; WireDeck(Dj.A, "A"); WireDeck(Dj.B, "B");
            djTick = Timer(33, () => { try { DjShow(); } finally { settingDj = false; } }); djRest = Timer(60000, () => { djRest.Stop(); if (View != "dj" && !Dj.A.Playing && !Dj.B.Playing && !Dj.Box.On) Dj.Stop(); });
            var x1 = F<Slider>("DjCross"); x1.ValueChanged += (s, e) => { if (!settingDj) Dj.Cross = Math.Abs(e.NewValue) < 0.03 ? 0 : e.NewValue; }; x1.MouseDoubleClick += (s, e) => { x1.ReleaseMouseCapture(); x1.Value = 0; }; var ms = F<Slider>("DjMaster"); ms.Value = S.DjMaster; ms.ValueChanged += (s, e) => { Dj.Master = S.DjMaster = e.NewValue; SaveSoon(); };
            var cv = F<ComboBox>("DjCurve"); foreach (var c in new[] { "Smooth", "Straight", "Sharp" }) cv.Items.Add(c); cv.SelectedItem = S.DjCurve; cv.SelectionChanged += (s, e) => { Dj.Curve = S.DjCurve = (string)cv.SelectedItem; SaveSoon(); };
            var st = F<ComboBox>("AutoStyle"); foreach (var c in AutoStyle.All) st.Items.Add(c.Name); st.SelectedItem = Dj.Style.Name; F<TextBlock>("AutoNote").Text = Dj.Style.Note; st.SelectionChanged += (s, e) => { Dj.Style = AutoStyle.All[st.SelectedIndex]; S.AutoStyle = Dj.Style.Name; F<TextBlock>("AutoNote").Text = Dj.Style.Note; SaveSoon(); };
            var or = F<ComboBox>("AutoOrder"); foreach (var c in new[] { "As in the list", "Shuffled", "Closest tempo next", "Matching key next", "Best fit next" }) or.Items.Add(c); or.SelectedIndex = Math.Max(0, Math.Min(4, S.AutoOrder)); or.SelectionChanged += (s, e) => { S.AutoOrder = or.SelectedIndex; SaveSoon(); };
            Click("AutoGo", () => { if (Dj.Auto) StopAuto(); else { var l = F<ListBox>("DjSongs"); var sel = l.SelectedItems.Cast<Song>().ToList(); var all = l.Items.Cast<Song>().ToList(); StartAuto(sel.Count > 1 ? all.Where(sel.Contains).ToList() : sel.Count == 1 ? all.Skip(all.IndexOf(sel[0])).Concat(all.Take(all.IndexOf(sel[0]))).ToList() : all); } }); Click("AutoNext", () => { if (Dj.Other(Dj.Main).Song == null || loadingNext) Say("The next song is still being prepared"); else Dj.MixNow(); });
            Click("AutoMove", () => { var n = DjMixer.MoveNames.Where(x => x != Dj.Move).ToList(); if (!Dj.Try(n[rnd.Next(n.Count)])) Say(Dj.Mixing ? "It is joining two songs now" : "Wait for this move to end"); }); WireAuto(); WireSet(); Click("DjTape", Tape); Click("DjSound", () => Pop(DjOutputs(), F<Button>("DjSound")));
            var fr = F<ComboBox>("DjFrom"); fr.Items.Add("All songs"); fr.Items.Add("Favourites"); fr.Items.Add("Opened files"); foreach (var n in Music.Lists()) fr.Items.Add(n); fr.SelectedIndex = 0; fr.SelectionChanged += (s, e) => FillDj(); fr.DropDownOpened += (s, e) => { foreach (var n in Music.Lists()) if (!fr.Items.Contains(n)) fr.Items.Add(n); };
            var q = F<TextBox>("DjSearch"); q.TextChanged += (s, e) => { F<TextBlock>("DjHint").Visibility = Vis(q.Text == ""); FillDj(); }; Click("DjFiles", () => { var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = "Audio|" + string.Join(";", Media.Audio.Select(x => "*" + x)) }; if (d.ShowDialog(Win) == true) AddDjFiles(d.FileNames); });
            Click("DjLoadA", () => LoadPicked(false)); Click("DjLoadB", () => LoadPicked(true)); var ls = F<ListBox>("DjSongs"); ls.MouseDoubleClick += (s, e) => { if (ItemsControl.ContainerFromElement(ls, e.OriginalSource as DependencyObject) != null) LoadPicked(Dj.A.Song != null && (Dj.A.Playing || Dj.B.Song == null)); };
            Dj.Finished += () => Ui(() => { if (Dj.Auto) { NotePlayed(); MarkPlan(); Prepare(); } }); foreach (var n in new[] { "DjCross", "DjMaster", "DjCurve", "AutoStyle", "AutoOrder", "DjFrom", "DjSearch", "DjSongs" }) AutomationProperties.SetName(F<FrameworkElement>(n), new Dictionary<string, string> { {"DjCross","Crossfader"},{"DjMaster","Master volume"},{"DjCurve","Crossfader curve"},{"AutoStyle","Auto DJ style"},{"AutoOrder","Auto DJ order"},{"DjFrom","Songs from"},{"DjSearch","Search songs"},{"DjSongs","Songs to mix"} }[n]);
        }
        void Need() { if (!Dj.Running) Dj.Start(); }
        ContextMenu DjOutputs()
        {
            var m = new ContextMenu(); var names = WaveOut.Names(); Action set = () => { SaveSoon(); Dj.Devices(S.DjOut, S.DjPhones); }; var a = Item(m, "Speakers", false, null); Item(a, "Same as Windows", S.DjOut == "", () => { S.DjOut = ""; set(); }); foreach (var x in names) { var n = x; Item(a, n, S.DjOut == n, () => { S.DjOut = n; set(); }); }
            var b = Item(m, "Headphones for listening first", false, null); Item(b, "None", S.DjPhones == "", () => { S.DjPhones = ""; set(); }); foreach (var x in names) { var n = x; Item(b, n, S.DjPhones == n, () => { S.DjPhones = n; set(); }); }
            var v = Item(m, "Headphone volume", false, null); foreach (var p in new[] { 25, 50, 80, 100 }) { var n = p; Item(v, n + "%", Math.Abs(Dj.Phones * 100 - n) < 1, () => Dj.Phones = n / 100.0); } var t = Item(m, "Auto DJ may change tempo by up to", false, null); foreach (var p in new[] { 4, 8, 12, 20 }) { var n = p; Item(t, n + "%", S.DjStretch == n, () => { S.DjStretch = n; Dj.MaxStretch = n / 100.0; SaveSoon(); }); } return m;
        }

        // ---------- decks ----------
        void WireDeck(DjDeck d, string name)
        {
            Func<string, ButtonBase> b = n => P<ButtonBase>(d, n); foreach (var n in new[] { "Near", "Whole" }) { var w = P<DjWave>(d, n); w.Deck = d; w.Asked += f => { lock (Dj.Gate) d.Seek(f); }; } bool was = false; P<DjWave>(d, "Near").Held += held => { if (held) { was = d.Playing; d.Playing = false; } else if (was) { was = false; d.Playing = true; } };
            b("Play").Click += (s, e) => DeckPlay(d); b("Cue").Click += (s, e) => DeckCue(d); b("Sync").Click += (s, e) => { if (!Dj.Sync(d)) Say("Load a song with a steady beat on both decks first"); ShowRate(d); };
            foreach (var x in new[] { "NudgeB", "NudgeF" }) { double k = x == "NudgeF" ? 0.03 : -0.03; var n = b(x); n.PreviewMouseLeftButtonDown += (s, e) => d.Bend = k; n.PreviewMouseLeftButtonUp += (s, e) => d.Bend = 0; n.LostMouseCapture += (s, e) => d.Bend = 0; AutomationProperties.SetName(n, (k > 0 ? "Speed up deck " : "Slow down deck ") + name); }
            var li = P<ToggleButton>(d, "Listen"); li.Click += (s, e) => { d.Listen = li.IsChecked == true; if (d.Listen && S.DjPhones == "") Say("Choose your headphones under “Sound outputs”"); }; b("More").Click += (s, e) => Pop(DeckMenu(d), b("More"));
            var r = P<Slider>(d, "Rate"); r.Minimum = -S.DjRange; r.Maximum = S.DjRange; r.ValueChanged += (s, e) => { if (settingDj) return; lock (Dj.Gate) d.Rate = 1 + e.NewValue / 100; ShowRate(d); }; r.MouseDoubleClick += (s, e) => { r.ReleaseMouseCapture(); r.Value = 0; }; ShowRate(d);
            var h = P<Panel>(d, "Hots"); for (int i = 0; i < 8; i++) { int k = i; var x = Small((i + 1).ToString(), "Hot cue " + (i + 1) + ". Click to set, click again to jump there, right-click to clear"); x.Click += (s, e) => HotCue(d, k); x.PreviewMouseRightButtonUp += (s, e) => { d.Hot[k] = -1; KeepMarks(d); e.Handled = true; }; h.Children.Add(x); }
            var l = P<Panel>(d, "Loops"); foreach (var v in new[] { 0.5, 1, 2, 4, 8, 16 }) { double n = v; var x = Small(n == 0.5 ? "½" : n.ToString(), "Loop " + n + " beats"); x.Tag = n; x.Click += (s, e) => { if (d.Beat == 0) { Say("This song has no steady beat. Use In and Out"); return; } lock (Dj.Gate) if (d.Looping && Math.Abs(d.LoopB - d.LoopA - n * d.Beat) < 2) d.Looping = false; else d.LoopBeats(n); }; l.Children.Add(x); }
            Action<string, string, Action> add = (t, tip, a) => { var x = Small(t, tip); x.Click += (s, e) => { if (d.Song != null) lock (Dj.Gate) a(); }; l.Children.Add(x); }; add("In", "Loop starts here", () => { d.LoopA = d.Pos; d.LoopB = -1; d.Looping = false; }); add("Out", "Loop ends here", () => { if (d.LoopA >= 0 && d.Pos > d.LoopA + 480) { d.LoopB = d.Pos; d.Looping = true; } }); add("−16", "Back 16 beats", () => d.Seek(d.Pos - 16 * (d.Beat > 0 ? d.Beat : 24000))); add("+16", "Forward 16 beats", () => d.Seek(d.Pos + 16 * (d.Beat > 0 ? d.Beat : 24000))); add("−4", "Back 4 beats", () => d.Seek(d.Pos - 4 * (d.Beat > 0 ? d.Beat : 24000))); add("+4", "Forward 4 beats", () => d.Seek(d.Pos + 4 * (d.Beat > 0 ? d.Beat : 24000)));
            var eq = P<Panel>(d, "Eq"); Band(eq, name, "Volume", 0, 1, 1, v => d.Volume = v, v => (v * 100).ToString("0") + "%"); Band(eq, name, "Gain", -12, 12, 0, v => d.Trim = v, Db, () => d.Trim); Band(eq, name, "High", -30, 12, 0, v => d.High = Gain(v), Db, () => Decibel(d.High)); Band(eq, name, "Mid", -30, 12, 0, v => d.Mid = Gain(v), Db, () => Decibel(d.Mid)); Band(eq, name, "Low", -30, 12, 0, v => d.Low = Gain(v), Db, () => Decibel(d.Low));
            var fx = P<Panel>(d, "Fx"); Band(fx, name, "Filter", -1, 1, 0, v => d.Filter = Math.Abs(v) < 0.04 ? 0 : v, v => Math.Abs(v) < 0.04 ? "Off" : v < 0 ? "Low" : "High", () => d.Filter); var c = new ComboBox { Margin = new Thickness(0, 6, 0, 0) }; foreach (var x in new[] { "No effect", "Echo", "Ping-pong", "Reverb", "Flanger", "Phaser", "Drive", "Telephone", "Crush", "Gate" }) c.Items.Add(x); c.SelectedIndex = 0; c.SelectionChanged += (s, e) => { if (!settingDj) d.Fx = c.SelectedIndex == 0 ? "" : (string)c.SelectedItem; }; c.Name = "FxPick"; AutomationProperties.SetName(c, "Effect on deck " + name); fx.Children.Add(c); followers.Add(() => { var n = d.Fx == "" ? "No effect" : d.Fx; if ((string)c.SelectedItem != n) c.SelectedItem = n; }); Band(fx, name, "Amount", 0, 1, 0.5, v => d.FxAmount = v, v => (v * 100).ToString("0") + "%", () => d.FxAmount);
            var kl = new CheckBox { IsChecked = true }; kl.Click += (s, e) => d.KeyLock = kl.IsChecked == true; var br = new CheckBox(); br.Click += (s, e) => d.Brake = br.IsChecked == true; var sl = new CheckBox { ToolTip = "After a loop or scratch the song goes on where it would have been" }; sl.Click += (s, e) => d.Slip = sl.IsChecked == true; foreach (var x in new[] { new KeyValuePair<string, CheckBox>("Keep the pitch", kl), new KeyValuePair<string, CheckBox>("Vinyl stop", br), new KeyValuePair<string, CheckBox>("Slip mode", sl) }) { var p = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; DockPanel.SetDock(x.Value, Dock.Right); p.Children.Add(x.Value); p.Children.Add(new TextBlock { Text = x.Key, VerticalAlignment = VerticalAlignment.Center }); fx.Children.Add(p); AutomationProperties.SetName(x.Value, x.Key + ", deck " + name); }
            Root(d).PreviewDragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }; Root(d).PreviewDrop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; e.Handled = true; if (f != null) { AddDjFiles(f); var x = f.FirstOrDefault(y => Media.Of(y) == Kind.Audio || Media.Of(y) == Kind.Video); if (x != null) LoadDeck(d, x); else Say("Drop a music file here"); } };
        }
        readonly List<Action> followers = new List<Action>(); bool followed; static double Decibel(double g) { return g < 0.034 ? -30 : 20 * Math.Log10(g); } static double Gain(double db) { return db <= -29.5 ? 0 : db == 0 ? 1 : Math.Pow(10, db / 20); } static string Db(double v) { return v <= -29.5 ? "Off" : v.ToString("+0.0;−0.0;0") + " dB"; }
        Button Small(string t, string tip) { var b = new Button { Content = t, MinWidth = 30, Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 4, 4), ToolTip = tip }; AutomationProperties.SetName(b, tip); return b; }
        void Band(Panel into, string deck, string label, double min, double max, double v, Action<double> set, Func<double, string> say, Func<double> get = null)
        {
            var p = new DockPanel { Margin = new Thickness(0, 2, 0, 0) }; var t = Words(say(v), "Muted", 11.5); t.Width = 52; t.TextAlignment = TextAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center; var n = new TextBlock { Text = label, Width = 52, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(t, Dock.Right); p.Children.Add(n); p.Children.Add(t);
            var s = new Slider { Minimum = min, Maximum = max, Value = v, Tag = "step", TickFrequency = max - min > 5 ? 0.5 : 0.01, ToolTip = "Double-click for the normal value" }; if (get != null) followers.Add(() => { double g = Math.Max(min, Math.Min(max, get())); if (!s.IsMouseCaptured && Math.Abs(s.Value - g) > (max - min) / 300) s.Value = g; }); s.ValueChanged += (o, e) => { if (!settingDj) set(e.NewValue); t.Text = say(e.NewValue); }; s.MouseDoubleClick += (o, e) => { s.ReleaseMouseCapture(); s.Value = v; }; AutomationProperties.SetName(s, label + ", deck " + deck); p.Children.Add(s); into.Children.Add(p);
        }
        ContextMenu DeckMenu(DjDeck d)
        {
            var m = new ContextMenu(); Item(m, "Tempo is double (×2)", false, () => Tempo(d, 2)); Item(m, "Tempo is half (÷2)", false, () => Tempo(d, 0.5)); Item(m, "A beat is exactly here", false, () => { if (d.Song != null && d.Song.Bpm > 0) { double x = 60 / d.Song.Bpm, t = d.Pos / DjSong.Hz; d.Song.Beat0 = t - Math.Floor(t / x) * x; KeepMarks(d); } }); var tap = Item(m, "Set the tempo…", false, () => { if (d.Song == null) return; var t = AskText("Beats per minute", d.Song.Bpm > 0 ? d.Song.Bpm.ToString("0.##") : "120"); double v; if (t != null && double.TryParse(t, out v) && v >= 40 && v <= 250) { d.Song.Bpm = v; KeepMarks(d); } else if (t != null) Say("Use a number from 40 to 250"); });
            var r = Item(m, "Tempo slider range", false, null); foreach (var x in new[] { 6, 8, 16, 50 }) { var n = x; Item(r, "±" + n + "%", S.DjRange == n, () => { S.DjRange = n; SaveSoon(); settingDj = true; foreach (var k in new[] { Dj.A, Dj.B }) { var s = P<Slider>(k, "Rate"); s.Minimum = -n; s.Maximum = n; } settingDj = false; ShowRate(Dj.A); ShowRate(Dj.B); }); } Item(m, "Clear hot cues", false, () => { for (int i = 0; i < 8; i++) d.Hot[i] = -1; KeepMarks(d); }); Item(m, "Remove the song", false, () => Eject(d)).IsEnabled = !d.Playing; return m;
        }
        void Tempo(DjDeck d, double k) { if (d.Song != null && d.Song.Bpm * k >= 40 && d.Song.Bpm * k <= 250) { d.Song.Bpm *= k; DjAnalysis.Map(d.Song); KeepMarks(d); } }
        void Eject(DjDeck d) { DjSong s; lock (Dj.Gate) { s = d.Song; d.Put(null); } if (s != null) s.Dispose(); P<TextBlock>(d, "Title").Text = "Drop a song here"; P<TextBlock>(d, "Artist").Text = P<TextBlock>(d, "Key").Text = ""; }
        void ShowRate(DjDeck d) { bool o = settingDj; settingDj = true; double v = (d.Rate - 1) * 100; P<Slider>(d, "Rate").Value = v; P<TextBlock>(d, "RateText").Text = v.ToString("+0.0;−0.0;0.0") + "%"; settingDj = o; }
        public void DeckPlay(DjDeck d) { if (d.Song == null) { Say("Load a song on this deck first"); return; } Need(); if (!d.Playing && d.Pos >= d.Song.Frames - 2) lock (Dj.Gate) d.Seek(d.Cue); d.Playing = !d.Playing; if (d.Playing && M && !Paused) Engine.Set("pause", true); djTick.Start(); }
        public void DeckCue(DjDeck d) { if (d.Song == null) return; if (d.Playing) { d.Playing = false; lock (Dj.Gate) d.Seek(d.Cue); } else d.Cue = d.Pos; }
        public void HotCue(DjDeck d, int k) { if (d.Song == null) return; if (d.Hot[k] < 0) { d.Hot[k] = d.Pos; KeepMarks(d); } else lock (Dj.Gate) d.Jump(d.Hot[k]); }
        void KeepMarks(DjDeck d)
        {
            if (d.Song == null || d.Song.Path == null) return; marks[d.Song.Path] = new DjMark { Path = d.Song.Path, Bpm = d.Song.Bpm, Beat0 = d.Song.Beat0, Key = d.Song.Key, Energy = d.Song.Energy, Hot = (double[])d.Hot.Clone() }; var s = Music.Find(d.Song.Path); if (s != null) { s.Bpm = d.Song.Bpm; s.Raise("Tempo"); } SaveMarks(); }
        bool marksDue; readonly object marksDisk = new object();
        // Written once for several changes, and when the player closes.
        void SaveMarks() { if (marksDue) return; marksDue = true; Task.Delay(2000).ContinueWith(_ => Ui(() => { if (!marksDue || closing) return; marksDue = false; var l = marks.Values.ToList(); Task.Run(() => WriteMarks(l)); })); }
        void WriteMarks() { if (marksDue) { marksDue = false; WriteMarks(marks.Values.ToList()); } }
        void WriteMarks(List<DjMark> l) { lock (marksDisk) try { var p = Path.Combine(Store.Dir, "dj.json"); File.WriteAllText(p + ".tmp", new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(l)); if (File.Exists(p)) File.Replace(p + ".tmp", p, null); else File.Move(p + ".tmp", p); } catch (Exception ex) { Store.Log("dj.json: " + ex.Message); } }
        void LoadPicked(bool b) { var s = F<ListBox>("DjSongs").SelectedItem as Song; if (s == null) { Say("Choose a song in the list first"); return; } LoadDeck(Deck(b), s.Path); }
        public Task<bool> LoadDeck(DjDeck d, string path, Func<bool> still = null)
        {
            if (Dj.Auto && still == null) { Say("Stop Auto DJ to load songs yourself"); return Task.FromResult(false); } if (d.Playing) { Say("This deck is playing. Pause it first, or use the other deck"); return Task.FromResult(false); }
            int w = d == Dj.A ? 0 : 1, id = ++djLoad[w]; DjProblem = ""; P<TextBlock>(d, "Title").Text = "Preparing " + Path.GetFileNameWithoutExtension(path) + "…"; P<TextBlock>(d, "Artist").Text = ""; var done = new TaskCompletionSource<bool>();
            Task.Run(() => DjSong.Load(path, DjTemp, () => closing || djLoad[w] != id)).ContinueWith(t => Ui(() =>
            {
                try {   // whatever happens here, whoever waits for the song gets an answer
                if (t.IsFaulted) { var x = t.Exception.InnerException; if (djLoad[w] == id && !closing) { DjProblem = x.Message; if (!(x is OperationCanceledException)) { Store.Log("DJ " + Path.GetExtension(path) + ": " + x.Message); Say("“" + Path.GetFileName(path) + "” could not be loaded: " + x.Message); } ShowSong(d); } done.SetResult(false); return; }
                if (closing || djLoad[w] != id || d.Playing || still != null && !still()) { t.Result.Dispose(); done.SetResult(false); return; } DjSong old; lock (Dj.Gate) { old = d.Song; d.Put(t.Result); d.Rate = 1; DjMark k; if (marks.TryGetValue(path, out k)) { if (k.Bpm > 0) d.Song.Bpm = k.Bpm; if (k.Beat0 >= 0) d.Song.Beat0 = k.Beat0; if (k.Hot != null && k.Hot.Length == 8) d.Hot = (double[])k.Hot.Clone(); } } if (old != null) old.Dispose();
                DjAnalysis.Map(d.Song); if (still != null && S.AutoCues && d.Hot.All(x => x < 0)) SetCues(d); Learn(path, d.Song); var s = Music.Find(path) ?? djFiles.FirstOrDefault(x => x.Path == path); if (s != null && s.Bpm != d.Song.Bpm) { s.Bpm = d.Song.Bpm; s.Raise("Tempo"); Music.SaveSoon(); } if (s != null) s.Key = d.Song.Key; ShowSong(d); ShowRate(d); done.SetResult(true);
                } finally { done.TrySetResult(false); }
            })); return done.Task;
        }
        void ShowSong(DjDeck d) { var s = d.Song; P<TextBlock>(d, "Title").Text = s == null ? "Drop a song here" : s.Title; P<TextBlock>(d, "Artist").Text = s == null ? "" : s.Artist; P<TextBlock>(d, "Key").Text = s == null ? "" : s.Key; }
        static void Put(TextBlock t, string s) { if (t.Text != s) t.Text = s; }
        void DjShow()
        {
            if (closing) return; if (View != "dj" || Win.WindowState == WindowState.Minimized) { if (!Dj.A.Playing && !Dj.B.Playing && !Dj.Auto && !Dj.Box.On) { djTick.Stop(); djRest.Start(); } return; } settingDj = true;
            foreach (var d in new[] { Dj.A, Dj.B })
            {
                P<DjWave>(d, "Near").Refresh(); P<DjWave>(d, "Whole").Refresh(); var s = d.Song; Put(P<TextBlock>(d, "Bpm"), s == null || s.Bpm <= 0 ? "–" : (s.Bpm * d.Rate).ToString("0.0")); Put(P<TextBlock>(d, "Now"), Media.Time(s == null ? 0 : d.Pos / DjSong.Hz)); Put(P<TextBlock>(d, "Left"), s == null ? "" : "−" + Media.Time((s.Frames - d.Pos) / DjSong.Hz / d.Rate)); var pb = P<Button>(d, "Play"); var w = d.Playing ? "Pause" : "Play"; if ((string)pb.Content != w) pb.Content = w; if (Dj.Auto) ShowRate(d); if (s != null) Put(P<TextBlock>(d, "Key"), s.Key + (d.Shift == 0 ? "" : d.Shift > 0 ? "  (raised to fit)" : "  (lowered to fit)"));
                var hs = P<Panel>(d, "Hots"); for (int i = 0; i < 8; i++) Lit((Control)hs.Children[i], d.Hot[i] >= 0); foreach (Control c in P<Panel>(d, "Loops").Children) Lit(c, d.Looping && c.Tag is double && d.Beat > 0 && Math.Abs(d.LoopB - d.LoopA - (double)c.Tag * d.Beat) < 2);
            }
            var x = F<Slider>("DjCross"); if (!x.IsMouseCaptured && Math.Abs(x.Value - Dj.Cross) > 0.004) x.Value = Dj.Cross; if (Dj.Auto || followed) { followed = Dj.Auto; foreach (var a in followers) a(); } settingDj = false; var mt = F<Border>("DjMeter"); double full = ((FrameworkElement)mt.Parent).ActualWidth; double mw = Dj.Running ? Math.Round(Math.Min(1, Dj.Meter) * full) : 0; if (Math.Abs(mt.Width - mw) >= 1) mt.Width = mw;
            var bg = Dj.Box.On ? "Stop the beat" : "Play a beat"; if ((string)F<Button>("BeatGo").Content != bg) F<Button>("BeatGo").Content = bg; Put(F<TextBlock>("BeatText"), Dj.Running && (Dj.Box.On || Dj.Box.Layer > 0) ? Dj.Box.Style.Name + ", " + Dj.Box.FreeBpm.ToString("0") + " BPM" : ""); var sm = making ? "Stop" : "Make and play a set"; if ((string)F<Button>("SetMake").Content != sm) F<Button>("SetMake").Content = sm; var tb = F<Button>("DjTape"); var tw = Dj.Recording != null ? "Stop recording " + Media.Time(Dj.Recorded) : "Record the mix"; if ((string)tb.Content != tw) tb.Content = tw; Put(F<TextBlock>("DjNote"), Dj.Trouble == "" ? "" : "Sound problem: " + Dj.Trouble);
            F<Button>("AutoNext").IsEnabled = F<Button>("AutoMove").IsEnabled = Dj.Auto && !Dj.Mixing; var ag = Dj.Auto ? "Stop Auto DJ" : "Start Auto DJ"; if ((string)F<Button>("AutoGo").Content != ag) F<Button>("AutoGo").Content = ag; if (Dj.Auto) { var o = Dj.Other(Dj.Main).Song; Put(F<TextBlock>("AutoText"), Dj.Mixing ? "Mixing into " + (o == null ? "" : o.Title) + "  ·  " + Dj.Now.Name : (loadingNext || o == null ? !Coming ? "This is the last song" : autoWhat : "Next: " + o.Title + " in " + Media.Time(Dj.ToMix) + (Dj.Style.Decide ? "  ·  " + Dj.Now.Name : "")) + (Dj.Doing == "" ? "" : "\nNow: " + Dj.Doing)); if (!Dj.Main.Playing && !Dj.Opening && !Dj.Mixing && !loadingNext && Dj.Other(Dj.Main).Song == null && !Coming) { StopAuto(); Say("Auto DJ has finished"); } } else Put(F<TextBlock>("AutoText"), "");
        }
        void Lit(Control c, bool on) { if (on == (c.FontWeight == FontWeights.Bold)) return; c.FontWeight = on ? FontWeights.Bold : FontWeights.Normal; if (on) c.SetResourceReference(Control.BackgroundProperty, "Soft"); else c.ClearValue(Control.BackgroundProperty); }

        // ---------- songs and Auto DJ ----------
        public void AddDjFiles(IEnumerable<string> f) { foreach (var p in f) if ((Media.Of(p) == Kind.Audio || Media.Of(p) == Kind.Video) && !djFiles.Any(x => Eq(x.Path, p))) djFiles.Add(Music.Find(p) ?? new Song { Path = p, Title = Path.GetFileNameWithoutExtension(p), Artist = Path.GetFileName(Path.GetDirectoryName(p)) }); var fr = F<ComboBox>("DjFrom"); if (djFiles.Count > 0 && fr.SelectedIndex != 2) fr.SelectedIndex = 2; else FillDj(); }
        void FillDj()
        {
            if (Dj == null) return; int i = F<ComboBox>("DjFrom").SelectedIndex; IEnumerable<Song> l = i == 2 ? djFiles : i > 2 ? InList((string)F<ComboBox>("DjFrom").SelectedItem) : Music.All().Where(s => i == 0 || s.Loved); var w = F<TextBox>("DjSearch").Text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var r = l.Where(s => w.All(x => (s.Title + "\n" + s.Artist + "\n" + s.Album).IndexOf(x, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList(); if (i < 2) SortSongs(r); foreach (var s in r) Know(s); F<ListBox>("DjSongs").ItemsSource = r; F<TextBlock>("DjEmpty").Visibility = Vis(r.Count == 0);
        }
        public void StartAuto(List<Song> l) { StartAuto(l, false); }
        async void StartAuto(List<Song> l, bool set)
        {
            try {
            plannedOn = set; autoSet(); l = l.Where(s => File.Exists(s.Path)).ToList(); if (l.Count < 2) { Say("Auto DJ needs at least two songs in the list"); return; } if (S.AutoOrder == 1 && !set) { var f = l[0]; l = l.Skip(1).OrderBy(_ => rnd.Next()).ToList(); l.Insert(0, f); } queueAuto = l; queueAt = 0; autoStep = 0; Dj.More = true; Dj.A.Playing = Dj.B.Playing = false; if (M && !Paused) Engine.Set("pause", true); foreach (var d in new[] { Dj.A, Dj.B }) { d.Listen = false; P<ToggleButton>(d, "Listen").IsChecked = false; }
            loadingNext = true; bool ok = false; int run = ++autoRun; while (!ok && queueAt < queueAuto.Count && run == autoRun) ok = await LoadDeck(Dj.A, queueAuto[queueAt++].Path, () => run == autoRun); loadingNext = false; if (!ok || run != autoRun) return; Eject(Dj.B); Need(); Dj.StartAuto(Dj.A); if (Dj.Recording == null) played.Clear(); NotePlayed(); MarkPlan(); djTick.Start(); Prepare();
            } catch (Exception ex) { loadingNext = false; Store.Log("Auto DJ: " + ex); Say("Auto DJ could not start: " + ex.Message); }
        }
        int autoRun;
        public void StopAuto() { bool set = plannedOn; autoRun++; Dj.More = false; loadingNext = false; Dj.StopAuto(); if (set && S.SetTape && Dj.Recording != null) Tape(); plannedOn = false; }
        int autoStep; string autoWhat = ""; readonly HashSet<string> unread = new HashSet<string>(StringComparer.OrdinalIgnoreCase); readonly System.Threading.SemaphoreSlim scanOne = new System.Threading.SemaphoreSlim(1);
        bool Coming { get { return queueAuto != null && (queueAt < queueAuto.Count || (plannedOn ? S.SetMinutes == 0 : S.AutoAgain) && queueAuto.Count(x => !unread.Contains(x.Path)) > 1); } }
        // Loads the next song on the free deck.
        async void Prepare()
        {
            if (!Dj.Auto || loadingNext) return; loadingNext = true; int run = autoRun; Func<bool> on = () => run == autoRun && Dj.Auto && !closing; var free = Dj.Other(Dj.Main); Eject(free); bool ok = false; autoStep++;
            try
            {
                while (!ok && on() && Coming)
                {
                    if (queueAt >= queueAuto.Count) { var now = Dj.Main.Song == null ? null : Dj.Main.Song.Path; queueAt = 0; if (S.AutoOrder > 0 && !plannedOn) queueAuto = queueAuto.OrderBy(_ => rnd.Next()).ToList(); if (!plannedOn) queueAuto = queueAuto.OrderBy(x => Eq(x.Path, now)).ToList(); }
                    if (S.AutoOrder >= 2 && !plannedOn) { autoWhat = "Listening to the next songs to choose one…"; await Scan(6, on, 40); if (!on()) break; Choose(); }
                    autoWhat = "Preparing the next song…"; var p = queueAuto[queueAt++].Path; if (unread.Contains(p)) continue; ok = await LoadDeck(free, p, on); if (!ok && on()) unread.Add(p);
                }
                if (run == autoRun) { Dj.More = Coming; loadingNext = false; } if (ok && on() && S.AutoOrder >= 2 && !plannedOn) await Scan(12, on, 0);
            }
            catch (Exception ex) { Store.Log("Auto DJ: " + ex.Message); if (run == autoRun) loadingNext = false; }
        }
        // Tempo, key and energy of a song that was read before.
        void Know(Song s) { DjMark k; if (marks.TryGetValue(s.Path, out k)) { if (s.Bpm == 0) s.Bpm = k.Bpm; if (s.Energy == 0) s.Energy = k.Energy; if (string.IsNullOrEmpty(s.Key)) s.Key = k.Key; } }
        void Learn(string path, DjSong d) { DjMark k; if (!marks.TryGetValue(path, out k)) marks[path] = k = new DjMark { Path = path }; bool same = k.Energy == d.Energy && k.Key == d.Key; k.Bpm = d.Bpm; k.Energy = d.Energy; k.Key = d.Key; foreach (var s in new[] { Music.Find(path), djFiles.FirstOrDefault(x => x.Path == path), queueAuto == null ? null : queueAuto.FirstOrDefault(x => x.Path == path) }) if (s != null) { s.Bpm = d.Bpm; s.Energy = d.Energy; s.Key = d.Key; s.Raise("Tempo"); } if (!same) SaveMarks(); }
        // Reads coming songs ahead of time, one at a time and quietly, while there is time left.
        async Task Scan(int count, Func<bool> on, double spare)
        {
            foreach (var s in queueAuto.Skip(queueAt).Take(count).ToList())
            {
                if (!on() || Dj.ToMix < spare) return; Know(s); if (s.Energy > 0 || s.Dur > 1200 || unread.Contains(s.Path)) continue; await scanOne.WaitAsync();
                try { if (!on() || s.Energy > 0) continue; var r = await Task.Factory.StartNew(() => { var t = System.Threading.Thread.CurrentThread; t.Priority = System.Threading.ThreadPriority.BelowNormal; try { return DjSong.Load(s.Path, DjTemp, () => !on()); } catch { return null; } }, System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); if (r == null) { if (on()) unread.Add(s.Path); } else { if (!closing) Learn(s.Path, r); r.Dispose(); } }
                finally { scanOne.Release(); }
            }
        }
        // Marks the start, the drops, the first break and the outro.
        void SetCues(DjDeck d)
        {
            var s = d.Song; if (s.Bpm <= 0) return; var l = new List<double> { s.Beat0 + s.Phrase * 60 / s.Bpm }; l.AddRange(s.Drops.Take(3)); l.AddRange(s.Breaks.Take(2)); if (s.Outro > 0) l.Add(s.Outro); int i = 0; foreach (var t in l.OrderBy(x => x)) if (i == 0 || t * DjSong.Hz - d.Hot[i - 1] > DjSong.Hz) d.Hot[i++] = t * DjSong.Hz;
        }
        // Among the next songs already read, takes the one that fits best.
        void Choose()
        {
            var m = Dj.Main.Song; if (m == null) return; var known = queueAuto.Where(x => x.Energy > 0).Select(x => x.Energy).OrderBy(x => x).ToList(); double lo = known.Count == 0 ? 0 : known[known.Count / 10], hi = known.Count == 0 ? 10 : known[known.Count - 1 - known.Count / 10], step = autoStep / Math.Max(6.0, queueAuto.Count - 1.0), want = S.AutoShape == 1 ? lo + (hi - lo) * Math.Min(1, step) : S.AutoShape == 3 ? hi - (hi - lo) * Math.Min(1, step) : S.AutoShape == 2 ? (lo + hi) / 2 + (hi - lo) / 2 * Math.Sin(autoStep * Math.PI / 4) : m.Energy;
            var by = (Music.Find(m.Path) ?? new Song()).Artist; string key = DjMixer.Shifted(m.Key, Dj.Main.Shift); int best = -1; double low = double.MaxValue;
            for (int i = queueAt; i < Math.Min(queueAuto.Count, queueAt + 40); i++)
            {
                var s = queueAuto[i]; if (s.Energy <= 0 && s.Bpm <= 0) continue; double t = s.Bpm <= 0 || m.Bpm <= 0 ? 0.3 : Math.Abs(DjMixer.Match(s.Bpm, Dj.BpmOf(Dj.Main)) - 1), v; double w = Wheel(key, s.Key); if (S.AutoKey) w = Math.Min(w, 0.15 + Math.Min(Wheel(key, DjMixer.Shifted(s.Key, 1)), Wheel(key, DjMixer.Shifted(s.Key, -1)))); if (S.AutoOrder == 2) v = t; else if (S.AutoOrder == 3) v = t * 0.3 + Wheel(key, s.Key); else v = Math.Min(1, t * 8) + w + Math.Abs(s.Energy - want) / 10 * (S.AutoShape == 0 ? 1 : 3) + (!string.IsNullOrEmpty(by) && Eq(by, s.Artist) ? 0.4 : 0) + (i - queueAt) * 0.002; if (v < low) { low = v; best = i; }
            }
            if (best > queueAt) { var s = queueAuto[best]; queueAuto.RemoveAt(best); queueAuto.Insert(queueAt, s); }
        }
        // The settings of what Auto DJ does by itself.
        Action autoSet;
        void WireAuto()
        {
            var into = F<StackPanel>("AutoMore"); Action set = () => { Dj.Beats = S.AutoBeats; Dj.Sounds = S.AutoSounds; Dj.Open = S.AutoOpen; lock (Dj.Gate) { Dj.Moves = S.AutoMoves; Dj.Level = S.AutoLevel; Dj.KeyFit = S.AutoKey; Dj.Play = new double[] { 0, -1, -2, 60, 120, 180 }[Math.Max(0, Math.Min(5, S.AutoPlay))]; if (plannedOn && plannedEach > 0) Dj.Play = plannedEach; if (Dj.Auto) Dj.Style = Dj.Style; if (queueAuto != null) Dj.More = Dj.Auto && (loadingNext || Coming); } }; set(); autoSet = set;
            Action<string, string, FrameworkElement> row = (t, tip, c) => { var p = new DockPanel { Margin = new Thickness(0, 6, 0, 0), ToolTip = tip }; DockPanel.SetDock(c, Dock.Right); p.Children.Add(c); p.Children.Add(new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center }); AutomationProperties.SetName(c, t); into.Children.Add(p); };
            Action<string, string, string[], int, Action<int>> pick = (t, tip, l, v, a) => { var c = new ComboBox { Width = 190, Name = "Auto" + t.Split(' ')[0] }; foreach (var x in l) c.Items.Add(x); c.SelectedIndex = Math.Max(0, Math.Min(l.Length - 1, v)); c.SelectionChanged += (s, e) => { a(c.SelectedIndex); set(); SaveSoon(); }; row(t, tip, c); };
            Action<string, string, bool, Action<bool>> sw = (t, tip, v, a) => { var c = new CheckBox { IsChecked = v }; c.Click += (s, e) => { a(c.IsChecked == true); set(); SaveSoon(); }; row(t, tip, c); };
            pick("Moves during songs", "Filter builds, loop rolls, bass cuts, echoes and more, placed before drops and new parts", new[] { "None", "A few", "Some", "Many" }, S.AutoMoves, v => S.AutoMoves = v); pick("Play each song", "The best part is the time around its first drop or chorus", new[] { "As the style says", "Whole", "Only the best part", "About 1 minute", "About 2 minutes", "About 3 minutes" }, S.AutoPlay, v => S.AutoPlay = v); pick("Energy of the set", "Used by the order “Best fit next”", new[] { "Keep it steady", "Build it up", "Up and down in waves", "Calm it down" }, S.AutoShape, v => S.AutoShape = v);
            pick("Its own beats", "Drums that Auto DJ plays itself, in time with the music", new[] { "None", "In blends", "In blends and breaks", "Often" }, S.AutoBeats, v => S.AutoBeats = v); sw("Risers and hits", "Sounds that build up to a drop or a new song", S.AutoSounds, v => S.AutoSounds = v); sw("Open with its own beat", "Four bars of drums and bass before the first song", S.AutoOpen, v => S.AutoOpen = v);
            sw("Same loudness for every song", null, S.AutoLevel, v => S.AutoLevel = v); sw("Shift the key slightly when songs clash", "By one semitone at most", S.AutoKey, v => S.AutoKey = v); sw("Set cue points by itself", "At the start, drops, breaks and outro. Cues you set are kept", S.AutoCues, v => S.AutoCues = v); sw("Start the list again at the end", null, S.AutoAgain, v => S.AutoAgain = v);
        }
        public static double Wheel(string a, string b) { if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return 0.5; a = a.Split(' ')[0]; b = b.Split(' ')[0]; int x = int.Parse(a.TrimEnd('A', 'B')), y = int.Parse(b.TrimEnd('A', 'B')), d = Math.Abs(x - y); d = Math.Min(d, 12 - d); return (d + (a[a.Length - 1] == b[b.Length - 1] ? 0 : 1)) / 7.0; }
    }
}
