// The TV side of the radio page: guide, channel options, zapping, catch-up, rewinding live TV, recording and reminders.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AioPlayer
{
    public partial class Shell
    {
        public Guide TvGuide; string tvGuideFor, tvGuideNote = ""; int guideAsk; List<string> tvHead = new List<string>(); bool guideOn, showHidden; public GuideView Grid1; TextBlock gTitle, gWhen, gText, gNote; Button gWatch, gBack, gTell, gRec, gAdd; FrameworkElement gMore; DispatcherTimer minute; ComboBox gDay; bool settingDay;
        public bool GuideShown { get { return guideOn && station.StartsWith("tv|"); } } TvList TvNow { get { return station.StartsWith("tv|") ? radio.Lists.FirstOrDefault(x => x.Name == station.Substring(3)) : null; } }

        void WireTv()
        {
            Logos.On = S.TvLogos; Logos.Dir = Path.Combine(Store.Dir, "tv", "logos"); var g = F<ToggleButton>("TglGuide"); AutomationProperties.SetName(g, "Programme guide"); RoutedEventHandler turned = (s, e) => { if (guideOn != (g.IsChecked == true)) ShowGuide(g.IsChecked == true); }; g.Checked += turned; g.Unchecked += turned; Click("BtnTvMore", () => { if (TvNow != null) Pop(TvMenu(TvNow), F<Button>("BtnTvMore"), PlacementMode.Bottom); });
            minute = Timer(20000, () => { if (View != "radio" || !station.StartsWith("tv|") || Win.WindowState == WindowState.Minimized) return; Programmes(); if (guideOn && Grid1 != null) { Grid1.InvalidateVisual(); GuideText(); } }); minute.Start();
        }
        public void ShowGuide(bool on)
        {
            guideOn = on; F<ToggleButton>("TglGuide").IsChecked = on; if (on && Grid1 == null) BuildGuide(); GuideFill(); Action focus = () => { if (GuideShown && !(Keyboard.FocusedElement is TextBox)) Grid1.Focus(); }; if (on) Ui(focus);
        }
        void BuildGuide()
        {
            var pane = F<Grid>("GuidePane"); pane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); pane.RowDefinitions.Add(new RowDefinition()); pane.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Grid1 = new GuideView(); var v = Grid1;
            Func<string, string, Action, Button> b = (t, n, a) => { var x = new Button { Content = t, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = n }; AutomationProperties.SetName(x, n ?? t); x.Click += (s, e) => a(); return x; }; Func<string, string, Action, Button> icon = (gl, n, a) => { var x = b(gl, n, a); x.SetResourceReference(FrameworkElement.StyleProperty, "Icon"); return x; };
            var bar = new DockPanel { Margin = new Thickness(16, 0, 14, 8) }; var l = new StackPanel { Orientation = Orientation.Horizontal }; l.Children.Add(icon("\uE76B", "Earlier", () => v.Go(v.Left - 7200))); l.Children.Add(b("Now", "Go to now", () => v.Now())); l.Children.Add(icon("\uE76C", "Later", () => v.Go(v.Left + 7200)));
            gDay = new ComboBox { Width = 160, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(gDay, "Day"); gDay.SelectionChanged += (s, e) => { var d = gDay.SelectedItem as FrameworkElement; if (settingDay || d == null) return; var at = (DateTime)d.Tag; if (at == DateTime.Now.Date) v.Now(); else v.Go(Show.Sec(at.AddHours(18).ToUniversalTime())); }; l.Children.Add(gDay); DockPanel.SetDock(l, Dock.Left); bar.Children.Add(l);
            gAdd = b("Add a guide", "Give this playlist a programme guide", () => { if (TvNow != null) AskGuide(TvNow); }); DockPanel.SetDock(gAdd, Dock.Right); bar.Children.Add(gAdd); gNote = Words("", "Muted", 12); gNote.VerticalAlignment = VerticalAlignment.Center; gNote.TextTrimming = TextTrimming.CharacterEllipsis; gNote.Margin = new Thickness(10, 0, 10, 0); bar.Children.Add(gNote); pane.Children.Add(bar);
            var mid = new Grid(); mid.ColumnDefinitions.Add(new ColumnDefinition()); mid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var sb = new ScrollBar { Orientation = Orientation.Vertical, SmallChange = GuideView.Row }; bool own = false; v.Moved = () => { own = true; sb.Maximum = v.Tall; sb.ViewportSize = Math.Max(1, v.ActualHeight - GuideView.Head); sb.LargeChange = sb.ViewportSize; sb.Value = v.Top; own = false; sb.Visibility = Vis(v.Tall > 0); DayPick(); }; sb.ValueChanged += (s, e) => { if (!own) v.Top = e.NewValue; }; v.SizeChanged += (s, e) => v.Moved(); System.Windows.Controls.Grid.SetColumn(sb, 1); mid.Children.Add(v); mid.Children.Add(sb); System.Windows.Controls.Grid.SetRow(mid, 1); pane.Children.Add(mid);
            var info = new StackPanel(); gTitle = Words("", "Text", 16); gTitle.FontWeight = FontWeights.SemiBold; gTitle.TextTrimming = TextTrimming.CharacterEllipsis; gWhen = Words("", "Muted", 12.5); gText = Words("", "Text", 13); gText.TextWrapping = TextWrapping.Wrap; gText.TextTrimming = TextTrimming.CharacterEllipsis; gText.MaxHeight = 54; gText.Margin = new Thickness(0, 4, 0, 0); info.Children.Add(gTitle); info.Children.Add(gWhen); info.Children.Add(gText);
            var r = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; gWatch = b("Watch", null, () => PlayFrom(v.Chosen)); gBack = b("From the start", null, () => PlayCatch(v.Chosen, v.Picked)); gTell = b("Remind me", null, () => PlanIt(v.Chosen, v.Picked, false)); gRec = b("Record", null, () => PlanIt(v.Chosen, v.Picked, true)); foreach (var x in new[] { gWatch, gBack, gTell, gRec }) r.Children.Add(x); info.Children.Add(r); var box = new Border { Child = info, Padding = new Thickness(16, 10, 16, 12), BorderThickness = new Thickness(0, 1, 0, 0) }; box.SetResourceReference(Border.BackgroundProperty, "Panel"); box.SetResourceReference(Border.BorderBrushProperty, "Line"); gMore = box; System.Windows.Controls.Grid.SetRow(box, 2); pane.Children.Add(box);
            v.Pick = (s, p) => GuideText(); v.Open = (s, p) => { if (p != null && CatchUp.Has(s, p) && p.To <= Show.Now) PlayCatch(s, p); else if (p != null && p.From > Show.Now) PlanIt(s, p, false); else PlayFrom(s); }; v.Menu = (s, p) => Pop(ChannelMenu(s, p), null); v.Now();
        }
        void DayPick()
        {
            if (gDay == null) return; settingDay = true; var today = DateTime.Now.Date; if (gDay.Items.Count == 0 || (DateTime)((FrameworkElement)gDay.Items[0]).Tag != today.AddDays(-CatchDaysMost())) { gDay.Items.Clear(); for (int d = -CatchDaysMost(); d <= 7; d++) { var t = today.AddDays(d); gDay.Items.Add(new TextBlock { Text = d == 0 ? "Today" : d == 1 ? "Tomorrow" : d == -1 ? "Yesterday" : t.ToString("dddd d MMM"), Tag = t }); } } var at = Show.Here(Grid1.Left + 1800).Date; gDay.SelectedItem = gDay.Items.OfType<TextBlock>().FirstOrDefault(x => (DateTime)x.Tag == at); settingDay = false;
        }
        int CatchDaysMost() { int n = 0; foreach (var s in tvAll) if (s.Catch != null && s.CatchDays > n) n = s.CatchDays; return Math.Min(14, n); }
        void GuideFill()
        {
            bool on = GuideShown; F<Grid>("GuidePane").Visibility = Vis(on); F<ListBox>("Stations").Visibility = Vis(!on); if (!on || Grid1 == null) return; F<FrameworkElement>("RadioEmpty").Visibility = Visibility.Collapsed; Grid1.G = tvGuideFor == tvFor ? TvGuide : null; Grid1.Playing = LiveNow == null ? null : LiveNow.Url; if (!ReferenceEquals(Grid1.Rows, stations)) { Grid1.Rows = stations; if (Grid1.Chosen != null && !stations.Contains(Grid1.Chosen)) { Grid1.Chosen = null; Grid1.Picked = null; } Grid1.Top = 0; }
            if (Grid1.Chosen == null && stations.Count > 0) { var s = stations.FirstOrDefault(x => LiveNow != null && x.Url == LiveNow.Url) ?? stations[0]; Grid1.Choose(s, Grid1.G == null ? null : Grid1.G.At(s, Show.Now)); } else if (Grid1.G != null && Grid1.Picked == null && Grid1.Chosen != null) Grid1.Choose(Grid1.Chosen, Grid1.G.At(Grid1.Chosen, Show.Now)); PlanMarks(); GuideText(); Grid1.Moved(); Grid1.InvalidateVisual();
        }
        void GuideText()
        {
            if (Grid1 == null) return; var s = Grid1.Chosen; var p = Grid1.Picked; int now = Show.Now; gNote.Text = tvGuideNote; gAdd.Visibility = Vis(TvGuide == null || TvGuide.Count == 0); gMore.Visibility = Vis(s != null); if (s == null) return; gTitle.Text = p == null ? s.Name : p.Title; gWhen.Text = p == null ? "" : s.Name + " \u00B7 " + p.Day + " " + p.Hours + (p.From <= now && p.To > now ? " \u00B7 " + Math.Max(1, (p.To - now) / 60) + " min left" : ""); gText.Text = p == null ? "" : p.More; gText.Visibility = Vis(gText.Text != "");
            bool on = p != null && p.From <= now && p.To > now, next = p != null && p.From > now; gWatch.Content = next || p != null && p.To <= now ? "Watch the channel" : "Watch"; gBack.Visibility = Vis(CatchUp.Has(s, p)); gBack.Content = on ? "From the start" : "Watch this"; var plan = p == null ? null : radio.Plans.FirstOrDefault(x => x.Url == s.Url && x.From == p.From); gTell.Visibility = Vis(next); gTell.Content = plan != null && !plan.Record ? "Forget the reminder" : "Remind me"; gRec.Visibility = Vis(next || on); gRec.Content = plan != null && plan.Record ? "Do not record" : "Record";
        }
        // Writes what is on now and next under each channel's name.
        void Programmes()
        {
            var g = tvGuideFor != null && tvGuideFor == tvFor ? TvGuide : null; int now = Show.Now; foreach (var s in stations) if (s.Url != null) { string t = null; if (g != null) { var p = g.At(s, now); var n = g.After(s, now); if (p != null) t = p.Title + " \u00B7 until " + Show.Here(p.To).ToString("t") + (n == null ? "" : "   Next: " + n.Title); else if (n != null) t = Show.Here(n.From).ToString("t") + " " + n.Title; } s.Prog = t; }
        }

        public void OpenGuide()
        {
            if (View != "radio") ShowView("radio"); LoadRadio(); if (radio.Lists.Count == 0) { Say("Add a TV playlist first"); return; } var t = TvNow ?? radio.Lists.FirstOrDefault(x => x.Source == tvFor) ?? radio.Lists[0]; if (TvNow != t) GoRadio("tv|" + t.Name); ShowGuide(true);
        }
        // ---------- getting the guide ----------
        string GuideFile(TvList t) { return Path.ChangeExtension(TvCache(t), ".guide"); }
        static List<string> Sources(TvList t, List<string> head) { return (string.IsNullOrEmpty(t.Guide) ? head : t.Guide.Split('\n').ToList()).Select(x => x.Trim()).Where(x => x != "").ToList(); }
        public void LoadGuide(TvList t, bool again = false)
        {
            int id = ++guideAsk; var all = tvAll; var from = Sources(t, tvHead); string f = GuideFile(t); double shift = t.Shift; TvGuide = null; tvGuideFor = null; if (from.Count == 0) { tvGuideNote = "This playlist names no programme guide"; GuideFill(); return; } tvGuideNote = "Loading the guide\u2026"; GuideFill();
            Task.Run(() =>
            {
                string trouble = null; Guide g = null; bool had = File.Exists(f), fresh = had && !again && (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalHours < 12; if (fresh) try { g = Guide.Read(f); } catch { }
                if (g == null || g.Count == 0) { var n = new Guide(); int now = Show.Now; foreach (var x in from) try { using (var s = Guide.Open(x)) n.Add(s, all, now); } catch (Exception ex) { trouble = ex.Message; } if (n.Count > 0) { g = n; try { Directory.CreateDirectory(Path.GetDirectoryName(f)); n.Write(f); } catch (Exception ex) { Store.Log("Guide: " + ex.Message); } } else if (had) try { g = Guide.Read(f); } catch { } GC.Collect(2, GCCollectionMode.Forced, false); }
                if (g != null) g.Move(shift); return new KeyValuePair<Guide, string>(g, trouble);
            }).ContinueWith(r => Ui(() =>
            {
                if (closing || id != guideAsk) return; var g = r.IsFaulted ? null : r.Result.Key; TvGuide = g; tvGuideFor = t.Source; if (g == null || g.Count == 0) tvGuideNote = r.IsFaulted || r.Result.Value != null ? "The guide could not be loaded: " + (r.IsFaulted ? r.Exception.GetBaseException().Message : r.Result.Value) : "The guide has nothing for these channels"; else { int n = 0; foreach (var s in tvAll) if (g.Of(s).Length > 0) n++; tvGuideNote = n.ToString("N0") + " of " + tvAll.Count.ToString("N0") + " channels have a guide"; } if (tvFor == t.Source && TvNow == t) { Programmes(); GuideFill(); }
            }));
        }
        void AskGuide(TvList t) { var u = AskText("Guide link or file (XMLTV)", t.Guide ?? tvHead.FirstOrDefault() ?? ""); if (u == null) return; u = u.Trim().Trim('"'); if (u != "" && !Web.IsStream(u) && !File.Exists(u)) { Say("Use a link that starts with http, or a guide file"); return; } SetGuide(t, u); }
        public void SetGuide(TvList t, string u) { t.Guide = u == "" ? null : u; try { File.Delete(GuideFile(t)); } catch { } SaveRadio(); if (TvNow == t) LoadGuide(t, true); }

        // ---------- menus ----------
        public ContextMenu TvMenu(TvList t)
        {
            var m = new ContextMenu(); Item(m, "Load it again", false, () => { try { File.Delete(TvCache(t)); File.Delete(GuideFile(t)); } catch { } tvAll = new List<Station>(); tvFor = null; station = ""; GoRadio("tv|" + t.Name); }); Item(m, "Rename\u2026", false, () => { var n = AskText("Name this playlist", t.Name); if (n == null || (n = n.Trim()) == "" || radio.Lists.Any(x => x != t && Eq(x.Name, n))) return; bool on = TvNow == t; t.Name = n; SaveRadio(); if (on) station = "tv|" + n; GoRadio(station); });
            m.Items.Add(new Separator()); Item(m, "Programme guide link\u2026", false, () => AskGuide(t)); Item(m, "Programme guide file\u2026", false, () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Programme guides|*.xml;*.gz;*.xmltv|All files|*.*" }; if (d.ShowDialog(Win) == true) SetGuide(t, d.FileName); }); var sh = Item(m, "Guide times", false, null); foreach (var x in new[] { -5.5, -5, -4, -3, -2, -1, -0.5, 0, 0.5, 1, 2, 3, 4, 5, 5.5 }) { var h = x; Item(sh, h == 0 ? "As they are" : (h > 0 ? h + " hours later" : -h + " hours earlier").Replace("1 hours", "1 hour").Replace("0.5 hours", "half an hour").Replace("-", ""), Math.Abs(t.Shift - h) < 0.01, () => { t.Shift = h; SaveRadio(); if (TvNow == t) LoadGuide(t); }); }
            var so = Item(m, "Order", false, null); string[] sn = { "As in the playlist", "Channel number", "Name" }, sv = { "", "number", "name" }; for (int i = 0; i < 3; i++) { var v = sv[i]; Item(so, sn[i], (t.Sort ?? "") == v, () => { t.Sort = v; SaveRadio(); if (TvNow == t) { tvFor = null; FillRadio(); } }); } Item(m, "Show hidden channels", showHidden, () => { showHidden = !showHidden; FillRadio(); });
            m.Items.Add(new Separator()); Item(m, "Remove this playlist", false, () => { radio.Lists.Remove(t); try { File.Delete(TvCache(t)); File.Delete(GuideFile(t)); } catch { } SaveRadio(); GoRadio("top"); }); return m;
        }
        public ContextMenu ChannelMenu(Station x, Show p)
        {
            var m = new ContextMenu(); Item(m, x.Tv ? "Watch" : "Play", false, () => PlayFrom(x)); if (CatchUp.Has(x, p)) Item(m, "From the start", false, () => PlayCatch(x, p)); bool any = p != null && p.To > Show.Now; if (any && p.From > Show.Now) Item(m, Plan1(x, p, false) != null ? "Forget the reminder" : "Remind me", false, () => PlanIt(x, p, false)); if (any) Item(m, Plan1(x, p, true) != null ? "Do not record" : "Record this programme", false, () => PlanIt(x, p, true)); if (x.Url != null) { var r = Item(m, "Record from now for", false, null); foreach (var n in new[] { 30, 60, 120, 180 }) { int k = n; Item(r, k + " minutes", false, () => AddPlan(x, "Recording", Show.Now, Show.Now + k * 60, true)); } }
            m.Items.Add(new Separator()); Item(m, x.Loved ? "Remove from favourites" : "Add to favourites", false, () => LoveStation(x)); if (station.StartsWith("tv|")) { bool h = radio.Hidden.Contains(x.Url); Item(m, h ? "Show this channel again" : "Hide this channel", false, () => { if (h) radio.Hidden.Remove(x.Url); else radio.Hidden.Add(x.Url); SaveRadio(); FillRadio(); }); } Item(m, "Copy the stream link", false, () => { try { Clipboard.SetText(x.Url); } catch { } }); return m;
        }
        void PlayFrom(Station s) { int i = stations.IndexOf(s); if (i >= 0) PlayStations(stations, i); else if (s != null) PlayStations(new List<Station> { s }, 0); }
        public void PlayCatch(Station s, Show p)
        {
            if (!CatchUp.Has(s, p)) { Say("This channel does not keep past programmes"); return; } int zone = TvGuide == null ? 0 : TvGuide.Zone; PlayStations(new List<Station> { new Station { Name = p.Title, Url = CatchUp.Link(s, p, zone), Note = s.Name + ", " + p.Day + " " + p.Hours, Tv = true, Agent = s.Agent, Referer = s.Referer, Past = true } }, 0);
        }

        // An account of the usual kind: server, name and password give the playlist and the guide.
        void AddAccount()
        {
            var a = AskText("Server address, such as http://tv.example.com:8080", ""); if (a == null || a.Trim() == "") return; var n = AskText("User name", ""); if (n == null || n.Trim() == "") return; var p = AskText("Password (kept on this PC only)", ""); if (p == null) return; AddAccount(a, n, p);
        }
        public static string AccountLink(string server, string name, string pass, string page) { server = server.Trim().TrimEnd('/'); if (!server.Contains("://")) server = "http://" + server; return server + "/" + page + "?username=" + Uri.EscapeDataString(name.Trim()) + "&password=" + Uri.EscapeDataString(pass.Trim()); }
        public void AddAccount(string server, string name, string pass) { AddTv(AccountLink(server, name, pass, "get.php") + "&type=m3u_plus&output=ts", AccountLink(server, name, pass, "xmltv.php")); }

        // ---------- while a channel plays ----------
        string typed = ""; DispatcherTimer typeWait; Station tvLast, tvWas; public string TvTyped { get { return typed; } } public double LiveFrom, LiveTo; int livePolls;
        bool TvOn { get { return LiveNow != null && LiveNow.Tv && View == "player"; } }
        bool TvKey(string g)
        {
            if (g == null || !TvOn || LiveNow.Past) return false; if (g == "Back") { LastChannel(); return true; } if (g.Length != 2 || g[0] != 'D' || !char.IsDigit(g[1])) return false; typed = (typed + g[1]); if (typed.Length > 5) typed = typed.Substring(1); if (typeWait == null) typeWait = Timer(1300, () => { typeWait.Stop(); var t = typed; typed = ""; int n; if (int.TryParse(t, out n)) GoChannel(n); }); typeWait.Stop(); typeWait.Start(); Engine.Cmd("show-text", typed, "1300"); return true;
        }
        public void GoChannel(int n) { var s = tvAll.FirstOrDefault(x => x.Number == n); if (s == null) { Say("There is no channel " + n); return; } int i = stations.IndexOf(s); if (i >= 0) PlayStations(stations, i); else PlayStations(tvAll, tvAll.IndexOf(s)); }
        public void LastChannel() { var s = tvLast; if (s == null) { Say("There is no channel before this one"); return; } int i = stations.FindIndex(x => x.Url == s.Url); if (i >= 0) PlayStations(stations, i); else { i = tvAll.FindIndex(x => x.Url == s.Url); if (i >= 0) PlayStations(tvAll, i); else PlayStations(new List<Station> { s }, 0); } }
        void TvStarted(Station s) { LiveFrom = LiveTo = 0; if (!s.Tv || s.Past) return; if (tvWas == null || tvWas.Url != s.Url) { tvLast = tvWas; tvWas = s; } TvBanner(); }
        public string OnNow(Station s) { if (s == null) return ""; var t = (s.Number > 0 ? s.Number + "   " : "") + s.Name; var g = TvGuide; if (g != null) { int now = Show.Now; var p = g.At(s, now); var n = g.After(s, now); if (p != null) t += "\n" + p.Hours + "   " + p.Title; if (n != null) t += "\nNext: " + Show.Here(n.From).ToString("t") + "   " + n.Title; } return t; }
        public void TvBanner() { var s = LiveNow; if (s == null) { Say("This is not a live channel"); return; } if (View == "player" && Kind == Kind.Video) Engine.Cmd("show-text", OnNow(s).Replace("$", "$$"), "4500"); else Say(OnNow(s).Replace("\n", "  \u00B7  ")); }

        // What has been seen of a live channel stays in a temporary file, so it can be wound back.
        void LiveTick()
        {
            var l = LiveNow; if (l == null || l.Past) return; if (++livePolls % 5 != 0) return; var e = Engine; int id = loadId; Task.Run(() => { var j = e.Get("demuxer-cache-state") ?? ""; double a = 0, b = 0, f = 0; var m = Regex.Match(j, "\"seekable-ranges\":\\[(.*?)\\]"); if (m.Success) foreach (Match x in Regex.Matches(m.Groups[1].Value, "\"start\":([-0-9.e+]+),\"end\":([-0-9.e+]+)|\"end\":([-0-9.e+]+),\"start\":([-0-9.e+]+)")) { bool q = x.Groups[1].Success; double s0 = D(q ? x.Groups[1].Value : x.Groups[4].Value), e0 = D(q ? x.Groups[2].Value : x.Groups[3].Value); if (Pos >= s0 - 1 && Pos <= e0 + 1) { a = s0; b = e0; } } var c = Regex.Match(j, "\"file-cache-bytes\":([0-9]+)"); if (c.Success) f = D(c.Groups[1].Value); return new[] { a, b, f }; }).ContinueWith(t => Ui(() =>
            {
                if (id != loadId || t.IsFaulted || LiveNow != l) return; LiveFrom = t.Result[0]; LiveTo = t.Result[1]; if (t.Result[2] > 4e9 && LiveTo - Pos < 30 && !Paused) { Reopen(); return; }
            }));
        }
        // Every ten seconds, also while the window is small or hidden: neither the rewind file nor a recording may fill the disk.
        bool guarding; bool Rewind { get { return S.TvRewind && !Disk.Low(Path.GetTempPath()); } }
        void LiveGuard()
        {
            if (guarding || LiveNow == null && RecFile == null && Tapes.Count == 0) return; guarding = true; var e = Engine; var l = LiveNow; int id = loadId; string rec = RecFile; var tapes = Tapes.ToList();
            Task.Run(() =>
            {
                bool recLow = rec != null && Disk.Low(rec); var full = tapes.Where(t => Disk.Low(t.File_)).ToList(); double held = 0; if (l != null && l.Tv && !l.Past && e != null) { var c = Regex.Match(e.Get("demuxer-cache-state") ?? "", "\"file-cache-bytes\":([0-9]+)"); if (c.Success) held = D(c.Groups[1].Value); }
                bool drop = held > 8e9 || held > 1e8 && Disk.Low(Path.GetTempPath()); return Tuple.Create(recLow, full, drop);
            }).ContinueWith(t => Ui(() =>
            {
                guarding = false; if (closing || t.IsFaulted) return; var r = t.Result;
                if (r.Item1 && RecFile == rec) { RecStop(false); Say("Recording stopped: the disk is almost full"); }
                foreach (var x in r.Item2) if (Tapes.Contains(x)) { EndTape(x, false); if (radio != null) radio.Plans.Remove((Plan)x.Tag); SaveRadio(); PlansChanged(); Say("Recording stopped: the disk is almost full"); }
                if (r.Item3 && id == loadId && LiveNow == l) { bool p = Paused; Reopen(); if (p) Engine.Set("pause", true); }
            }));
        }
        static double D(string s) { double v; double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out v); return v; }
        public bool CanWind { get { return LiveNow != null && !LiveNow.Past && LiveTo - LiveFrom > 8; } } public double Behind { get { return Math.Max(0, LiveTo - Pos); } }
        void LiveSeek(double s)
        {
            if (!CanWind) { Say(s < 0 ? "Nothing to go back to yet" : "This is live"); return; } double to = Pos + s; if (to >= LiveTo - 2) { GoLive(); return; } to = Math.Max(LiveFrom + 0.5, to); Engine.Cmd("seek", Mpv.N(to), "absolute+keyframes"); Say(Media.Time(Math.Max(0, LiveTo - to)) + " behind live");
        }
        public void GoLive() { if (LiveNow == null || LiveNow.Past) return; if (CanWind) { Engine.Cmd("seek", Mpv.N(Math.Max(LiveFrom, LiveTo - 1.5)), "absolute+keyframes"); Engine.Set("pause", false); Say("Live"); } else Engine.Set("pause", false); }

        // ---------- recording what plays ----------
        public string RecFile; public string RecDir { get { return S.RecordFolder != "" ? S.RecordFolder : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "All-in-One Player"); } }
        string RecName(string channel, string title, bool video) { Directory.CreateDirectory(RecDir); var n = Regex.Replace(string.Join(" - ", new[] { channel, title }.Where(x => !string.IsNullOrEmpty(x))), "[\\\\/:*?\"<>|\\x00-\\x1f]+", " ").Trim().TrimEnd('.'); if (n.Length > 110) n = n.Substring(0, 110).Trim(); if (n == "") n = "Recording"; n += " " + DateTime.Now.ToString("yyyy-MM-dd HH.mm"); string ext = video ? ".mkv" : ".mka", f = Path.Combine(RecDir, n + ext); for (int i = 2; File.Exists(f); i++) f = Path.Combine(RecDir, n + " (" + i + ")" + ext); return f; }
        public void ToggleRecord()
        {
            if (RecFile != null) { RecStop(true); return; } var s = LiveNow; if (s == null) { Say("Only radio and TV can be recorded"); return; } try { Directory.CreateDirectory(RecDir); if (Disk.Low(RecDir)) { Say("There is too little free space on the disk to record"); return; } var p = TvGuide == null || !s.Tv ? null : TvGuide.At(s, Show.Now); RecFile = RecName(s.Name, s.Past || p == null ? "" : p.Title, Kind == Kind.Video); Engine.Set("stream-record", RecFile); Say("Recording"); } catch (Exception ex) { RecFile = null; Say("It could not be recorded: " + ex.Message); } RecLabel();
        }
        void RecStop(bool say)
        {
            if (RecFile == null) return; var f = RecFile; RecFile = null; Engine.Set("stream-record", ""); RecLabel(); if (say) { DispatcherTimer w = null; w = Timer(600, () => { w.Stop(); long n = 0; try { n = new FileInfo(f).Length; } catch { } Say(n > 0 ? "Saved " + f : "Nothing was recorded"); }); w.Start(); }
        }
        void RecLabel() { var b = F<Button>("BtnRec"); bool on = RecFile != null; b.SetResourceReference(Control.ForegroundProperty, on ? "AccentText" : "Text"); b.ToolTip = on ? "Stop recording" : "Record"; AutomationProperties.SetName(b, on ? "Stop recording" : "Record"); }

        // ---------- reminders and planned recordings ----------
        DispatcherTimer planTimer; public readonly List<Tape> Tapes = new List<Tape>(); readonly Dictionary<Plan, int> tapeTries = new Dictionary<Plan, int>(); public Window Card1; Plan Plan1(Station s, Show p, bool rec) { return p == null ? null : radio.Plans.FirstOrDefault(x => x.Url == s.Url && x.From == p.From && x.Record == rec); }
        void PlansAwake() { Later0(4000, () => { try { if (radio == null && File.Exists(RadioFile) && File.ReadAllText(RadioFile).Contains("\"Record\":")) LoadRadio(); if (radio != null) PlanClock(); } catch (Exception ex) { Store.Log("Plans: " + ex.Message); } }); }
        void Later0(int ms, Action a) { DispatcherTimer t = null; t = Timer(ms, () => { t.Stop(); if (!closing) a(); }); t.Start(); }
        void PlanClock() { radio.Plans.RemoveAll(x => x.To < Show.Now - 120); if (planTimer == null) planTimer = Timer(3000, PlanTick); if (radio.Plans.Count > 0 || Tapes.Count > 0) { if (!planTimer.IsEnabled) planTimer.Start(); } else planTimer.Stop(); }
        public void PlanIt(Station s, Show p, bool rec)
        {
            if (s == null || p == null) return; var had = radio.Plans.FirstOrDefault(x => x.Url == s.Url && x.From == p.From); if (had != null) { DropPlan(had); if (had.Record == rec) { Say(rec ? "It will not be recorded" : "Reminder removed"); return; } } AddPlan(s, p.Title, p.From, p.To, rec);
        }
        public void AddPlan(Station s, string title, int from, int to, bool rec)
        {
            LoadRadio(); radio.Plans.Add(new Plan { Name = s.Name, Url = s.Url, Agent = s.Agent, Referer = s.Referer, Title = title, From = from, To = to, Record = rec }); SaveRadio(); PlanClock(); PlansChanged(); Say(rec ? from <= Show.Now ? "Recording " + s.Name : "It will be recorded if the player is open then" : "You will be reminded if the player is open then"); PlanTick();
        }
        public void DropPlan(Plan p) { radio.Plans.Remove(p); foreach (var t in Tapes.Where(x => x.Tag == p).ToList()) EndTape(t, true); SaveRadio(); PlansChanged(); PlanClock(); }
        void PlanMarks() { if (Grid1 != null) Grid1.Planned = new HashSet<string>(radio.Plans.Select(x => x.Url + "|" + x.From)); }
        void PlansChanged() { PlanMarks(); if (Grid1 != null) { Grid1.InvalidateVisual(); GuideText(); } if (radioReady && station == "plans") FillRadio(); if (radioReady) RadioNavFill(); }
        void EndTape(Tape t, bool say) { Tapes.Remove(t); Task.Run(() => { t.Dispose(); long n = 0; try { n = new FileInfo(t.File_).Length; } catch { } return n; }).ContinueWith(r => Ui(() => { if (closing || !say) return; Say(r.Result > 0 ? "Saved " + t.File_ : t.S.Name + " could not be recorded" + (t.Failed == null ? "" : ": " + t.Failed)); })); }
        void PlanTick()
        {
            int now = Show.Now; bool changed = false; if (Tapes.Count > 0) AioPlayer.Win.SetThreadExecutionState(1);
            foreach (var t in Tapes.ToList()) if (now > t.Until) { var p = (Plan)t.Tag; EndTape(t, true); radio.Plans.Remove(p); changed = true; } else if (t.Done) { EndTape(t, false); }
            foreach (var p in radio.Plans.ToList())
            {
                if (p.Record) { if (now >= p.From - 20 && now < p.To && !Tapes.Any(t => t.Tag == p)) { int n; tapeTries.TryGetValue(p, out n); if (n > 5) { radio.Plans.Remove(p); changed = true; Say(p.Name + " could not be recorded"); continue; } tapeTries[p] = n + 1; try { Directory.CreateDirectory(RecDir); if (Disk.Low(RecDir)) { radio.Plans.Remove(p); changed = true; Say(p.Name + " could not be recorded: the disk is almost full"); continue; } Tapes.Add(new Tape(new Station { Name = p.Name, Url = p.Url, Agent = p.Agent, Referer = p.Referer, Tv = true }, RecName(p.Name, p.Title == "Recording" ? "" : p.Title, true), p.To + (p.Title == "Recording" ? 0 : 60)) { Tag = p }); changed = true; } catch (Exception ex) { Store.Log("Record: " + ex.Message); } } }
                else if (!p.Told && now >= p.From - 60) { p.Told = true; changed = true; if (now < p.To) Remind(p); radio.Plans.Remove(p); }
            }
            if (changed) { SaveRadio(); PlansChanged(); } PlanClock();
        }
        void Remind(Plan p)
        {
            if (Card1 != null) Card1.Close(); var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Topmost = true, SizeToContent = SizeToContent.Height, Width = 340, FontFamily = Win.FontFamily, FontSize = Win.FontSize, Title = "Reminder" }; w.SetResourceReference(Control.BackgroundProperty, "Panel"); var c = new StackPanel { Margin = new Thickness(16) }; var t = Words(p.Title, "Text", 15); t.FontWeight = FontWeights.SemiBold; t.TextWrapping = TextWrapping.Wrap; c.Children.Add(t); var q = Words(p.Name + ", " + (p.From <= Show.Now ? "on now" : "starts at " + Show.Here(p.From).ToString("t")), "Muted", 13); q.Margin = new Thickness(0, 2, 0, 12); c.Children.Add(q);
            var r = new StackPanel { Orientation = Orientation.Horizontal }; var yes = new Button { Content = "Watch", Margin = new Thickness(0, 0, 8, 0) }; yes.Click += (s, e) => { w.Close(); BringForward(); int i = stations.FindIndex(x => x.Url == p.Url); if (i >= 0) PlayStations(stations, i); else PlayStations(new List<Station> { new Station { Name = p.Name, Url = p.Url, Agent = p.Agent, Referer = p.Referer, Tv = true, Note = "" } }, 0); }; var no = new Button { Content = "Not now" }; no.Click += (s, e) => w.Close(); r.Children.Add(yes); r.Children.Add(no); c.Children.Add(r); var b = new Border { Child = c, BorderThickness = new Thickness(1) }; b.SetResourceReference(Border.BorderBrushProperty, "Accent"); w.Content = b; var a = SystemParameters.WorkArea; w.Loaded += (s, e) => { w.Left = a.Right - w.ActualWidth - 16; w.Top = a.Bottom - w.ActualHeight - 16; }; w.Closed += (s, e) => { if (Card1 == w) Card1 = null; }; Card1 = w; w.Show(); System.Media.SystemSounds.Asterisk.Play(); Later0(90000, () => { if (Card1 == w) w.Close(); });
        }
        void PlansPage()
        {
            var l = radio.Plans.OrderBy(x => x.From).Select(p => new Station { Name = p.Title == "Recording" ? p.Name : p.Title, Url = p.Url, Agent = p.Agent, Referer = p.Referer, Tv = true, Note = (p.Record ? Tapes.Any(t => t.Tag == p) ? "Recording now" : "Will be recorded" : "Reminder") + " \u00B7 " + p.Name + " \u00B7 " + new Show { From = p.From, To = p.To }.Day + " " + new Show { From = p.From, To = p.To }.Hours, Plan = p }).ToList(); ShowStations(l, "Reminders and recordings", "These work while the player is open. Recordings go to " + RecDir, false, false);
        }
        void OpenRecordings() { try { Directory.CreateDirectory(RecDir); System.Diagnostics.Process.Start("explorer.exe", "\"" + RecDir + "\""); } catch (Exception ex) { Say("The folder for recordings could not be opened: " + ex.Message); } }
        void TvClose() { if (planTimer != null) planTimer.Stop(); if (RecFile != null) RecStop(false); foreach (var t in Tapes.ToList()) t.Dispose(); Tapes.Clear(); if (Card1 != null) Card1.Close(); }
    }
}
