// The settings screen and the "Picture and sound" side panel. Both edit the same settings.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AioPlayer
{
    public partial class Shell
    {
        string section = "General"; Panel into; bool narrow;
        public static readonly string[][] Sections = { new[]{"General","\uE713"}, new[]{"Playback","\uE768"}, new[]{"Video","\uE714"}, new[]{"Audio","\uE767"}, new[]{"Equalizer","\uE9E9"}, new[]{"Sound effects","\uE9D9"}, new[]{"Music","\uE8D6"}, new[]{"Radio and TV","\uE7F4"}, new[]{"Subtitles","\uED1E"}, new[]{"Picture","\uE706"}, new[]{"Photos","\uEB9F"}, new[]{"Library","\uE8F1"}, new[]{"Shortcuts","\uE765"}, new[]{"Reset","\uE777"} };

        void BuildSettingsNav() { var n = F<StackPanel>("SetNav"); foreach (var s in Sections) { var id = s[0]; var b = NavButton(s[1], id, () => ShowSettings(id)); b.Tag = id; n.Children.Add(b); } }

        // ---------- row builders ----------
        void Row(string label, string hint, FrameworkElement c)
        {
            AutomationProperties.SetName(c, label); var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; text.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap }); if (hint != null && !narrow) { var h = Words(hint, "Muted", 12); h.TextWrapping = TextWrapping.Wrap; h.Margin = new Thickness(0, 2, 0, 0); text.Children.Add(h); }
            var g = new Grid { Margin = new Thickness(0, narrow ? 5 : 9, 0, narrow ? 5 : 9) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = narrow ? GridLength.Auto : new GridLength(300) }); text.Margin = new Thickness(0, 0, 20, 0); Grid.SetColumn(c, 1); c.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(text); g.Children.Add(c); into.Children.Add(g);
        }
        void Head(string s) { var t = Words(s, "Text", narrow ? 14 : 15); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, into.Children.Count == 0 ? 0 : 20, 0, 4); into.Children.Add(t); }
        void Note(string s) { var t = Words(s, "Muted", 12.5); t.TextWrapping = TextWrapping.Wrap; t.Margin = new Thickness(0, 2, 0, 8); into.Children.Add(t); }
        CheckBox Toggle(string label, string hint, bool v, Action<bool> set) { var c = new CheckBox { IsChecked = v, HorizontalAlignment = HorizontalAlignment.Right }; RoutedEventHandler h = (s, e) => { set(c.IsChecked == true); SettingChanged(); }; c.Checked += h; c.Unchecked += h; Row(label, hint, c); return c; }
        ComboBox Choice(string label, string hint, string[] names, string[] values, string now, Action<string> set)
        {
            var c = new ComboBox(); foreach (var n in names) c.Items.Add(n); int i = Array.IndexOf(values, now); if (i < 0) { c.Items.Add(now); values = values.Concat(new[] { now }).ToArray(); i = values.Length - 1; } c.SelectedIndex = i;
            c.SelectionChanged += (s, e) => { if (c.SelectedIndex >= 0 && c.SelectedIndex < values.Length) { set(values[c.SelectedIndex]); SettingChanged(); } }; Row(label, hint, c); return c;
        }
        Slider Range(string label, string hint, double min, double max, double step, string unit, double v, Action<double> set, double normal = double.NaN)
        {
            string fmt = step < 0.1 ? "0.00" : step < 1 ? "0.0" : "0"; var s = new Slider { Minimum = min, Maximum = max, TickFrequency = step, SmallChange = step, LargeChange = step * 5, IsSnapToTickEnabled = true, Tag = "step", Value = v }; var t = Words(v.ToString(fmt) + unit, "Muted", 12.5); t.TextAlignment = TextAlignment.Right; t.VerticalAlignment = VerticalAlignment.Center;
            s.ValueChanged += (o, e) => { double x = Math.Round(e.NewValue / step) * step; x = Math.Round(x, 2); t.Text = x.ToString(fmt) + unit; set(x); SettingChanged(); }; if (!double.IsNaN(normal)) { s.ToolTip = "Double-click for the normal value"; s.MouseDoubleClick += (o, e) => { s.ReleaseMouseCapture(); s.Value = normal; }; }
            if (narrow) { AutomationProperties.SetName(s, label); var d = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); d.Children.Add(new TextBlock { Text = label }); into.Children.Add(d); into.Children.Add(s); return s; }
            var p = new DockPanel(); t.Width = 62; DockPanel.SetDock(t, Dock.Right); p.Children.Add(t); p.Children.Add(s); Row(label, hint, p); AutomationProperties.SetName(s, label); return s;
        }
        TextBox Text(string label, string hint, string v, Func<string, bool> set)
        {
            var b = new TextBox { Text = v }; Action done = () => { if (set(b.Text.Trim())) { b.ClearValue(TextBox.BackgroundProperty); SettingChanged(); } else Say("That value cannot be used"); }; b.LostKeyboardFocus += (s, e) => done(); b.KeyDown += (s, e) => { if (e.Key == Key.Enter) done(); }; Row(label, hint, b); return b;
        }
        void Buttons(params object[] x) { var p = new WrapPanel { Margin = new Thickness(0, 10, 0, 4) }; for (int i = 0; i < x.Length; i += 2) { var a = (Action)x[i + 1]; var b = new Button { Content = x[i], Margin = new Thickness(0, 0, 8, 8) }; b.Click += (s, e) => a(); p.Children.Add(b); } into.Children.Add(p); }
        void Colour(string label, string hint, string v, Action<string> set)
        {
            var p = new DockPanel(); var sw = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0), Background = new SolidColorBrush(C(v)) }; sw.SetResourceReference(Border.BorderBrushProperty, "Line"); p.Children.Add(sw);
            string[] names = { "White", "Yellow", "Light green", "Light blue", "Light grey", "Black" }, vals = { "#FFFFFF", "#FFE45C", "#9BE89B", "#9AD0FF", "#C8C8C8", "#000000" }; var c = new ComboBox(); foreach (var n in names) c.Items.Add(n); int i = Array.IndexOf(vals, v.ToUpperInvariant()); if (i < 0) { c.Items.Add(v); i = 6; } c.SelectedIndex = i; AutomationProperties.SetName(c, label);
            c.SelectionChanged += (s, e) => { var x = c.SelectedIndex < 6 ? vals[c.SelectedIndex] : v; sw.Background = new SolidColorBrush(C(x)); set(x); SettingChanged(); }; p.Children.Add(c); if (narrow) p.Width = 190; Row(label, hint, p); AutomationProperties.SetName(c, label);
        }

        // ---------- pages ----------
        public void ShowSettings(string id)
        {
            section = id; capture = null; into = F<StackPanel>("SetPage"); narrow = false; into.Children.Clear(); F<ScrollViewer>("SetScroll").ScrollToTop();
            foreach (Button b in F<StackPanel>("SetNav").Children) if ((string)b.Tag == id) b.SetResourceReference(Control.BackgroundProperty, "Soft"); else b.Background = Brushes.Transparent;
            var h = Words(id == "Picture" ? "Video picture" : id == "Shortcuts" ? "Keyboard shortcuts" : id == "Reset" ? "Reset and history" : id, "Text", 22); h.FontWeight = FontWeights.SemiBold; h.Margin = new Thickness(0, 0, 0, 10); into.Children.Add(h);
            switch (id)
            {
                case "General":
                    Choice("Theme", null, new[] { "Dark", "Light", "Same as Windows" }, new[] { "dark", "light", "system" }, S.Theme, v => { S.Theme = v; ApplyTheme(); }); var names = Accents.Keys.ToArray(); Choice("Accent colour", null, names, names, S.Accent, v => { S.Accent = v; ApplyTheme(); });
                    Toggle("Open files in the same window", "Files opened from Explorer replace what is playing. Off: each opens its own window.", S.SingleInstance, v => S.SingleInstance = v); Toggle("Keep the window on top", null, S.OnTop, v => S.OnTop = v); Toggle("Remember window size and place", null, S.RememberWindow, v => S.RememberWindow = v);
                    Head("Screenshots"); Text("Save in", "Empty uses Pictures\\All-in-One Player", S.ShotFolder, v => { if (v != "" && !Directory.Exists(v)) return false; S.ShotFolder = v; return true; }); Buttons("Choose folder", (Action)(() => { var p = AskFolder(S.ShotDir); if (p != null) { S.ShotFolder = p; SettingChanged(); ShowSettings(section); } }));
                    Choice("File type", null, new[] { "PNG (exact)", "JPG (smaller)", "WebP (smallest)" }, new[] { "png", "jpg", "webp" }, S.ShotFormat, v => S.ShotFormat = v); Range("JPG and WebP quality", null, 50, 100, 1, "%", S.ShotQuality, v => S.ShotQuality = v); Toggle("Include subtitles", null, S.ShotSubs, v => S.ShotSubs = v); break;
                case "Playback":
                    Toggle("Continue where I stopped", "Remembers the position of videos and audio longer than a few seconds.", S.Resume, v => S.Resume = v); Choice("When a file ends", null, LoopNames, Loops, S.OnEnd, v => S.OnEnd = v); Toggle("Shuffle", null, S.Shuffle, v => S.Shuffle = v); Toggle("Add the whole folder to the playlist", "Opening one file also lets you step to its neighbours.", S.FolderPlaylist, v => S.FolderPlaylist = v);
                    Range("Starting speed", "Used each time a file opens.", 0.5, 2, 0.05, "x", S.Speed, v => { S.Speed = v; UseSpeed(v); }, 1); Toggle("Keep voices natural when speed changes", null, S.PitchCorrect, v => S.PitchCorrect = v); Range("Skip", KeyText("back") + " and " + KeyText("fwd"), 1, 30, 1, " s", S.SeekSmall, v => S.SeekSmall = v, 5); Range("Long skip", KeyText("backL") + " and " + KeyText("fwdL"), 10, 300, 5, " s", S.SeekLarge, v => S.SeekLarge = v, 30);
                    Toggle("Exact skipping", "Lands on the exact moment. Off is quicker but less precise.", S.PreciseSeek, v => S.PreciseSeek = v); Toggle("Pictures above the seek bar", "Shows the place you point at in a video. The first time, the app also looks for its scenes.", S.SeekPreview, v => S.SeekPreview = v); Toggle("Pause video when minimized", null, S.PauseOnMinimize, v => S.PauseOnMinimize = v); break;
                case "Video":
                    Choice("Hardware decoding", "Uses the graphics chip to save battery and processor time.", new[] { "Automatic", "Direct3D 11", "Direct3D 11, copy back", "DXVA2, copy back", "Off (processor only)" }, new[] { "auto-safe", "d3d11va", "d3d11va-copy", "dxva2-copy", "no" }, S.Hwdec, v => { S.Hwdec = v; LaterStatus(); }); status = Words("", "AccentText", 12.5); status.TextWrapping = TextWrapping.Wrap; into.Children.Add(status); Status();
                    Choice("Video output", "Change this only if the picture is wrong or missing.", new[] { "Modern (recommended)", "Classic", "Direct3D 9, very old PCs" }, new[] { "gpu-next", "gpu", "direct3d" }, S.VideoOutput, v => { S.VideoOutput = v; LaterStatus(); }); Choice("Graphics interface", null, new[] { "Automatic", "Direct3D 11", "Vulkan" }, new[] { "auto", "d3d11", "vulkan" }, S.GpuApi, v => { S.GpuApi = v; LaterStatus(); });
                    Choice("Scaling quality", "How small videos are enlarged. Sharper uses more power.", new[] { "Fast", "Balanced", "Sharp", "Sharpest" }, new[] { "bilinear", "lanczos", "spline36", "ewa_lanczossharp" }, S.Scaler, v => S.Scaler = v); Choice("Remove interlacing lines", "For old TV and camcorder recordings.", new[] { "Automatic", "Always", "Never" }, new[] { "auto", "yes", "no" }, S.Deinterlace, v => S.Deinterlace = v);
                    Toggle("Smooth colour bands", "Hides stripes in skies and dark scenes.", S.Deband, v => S.Deband = v); Toggle("Smooth motion", "Matches frames to the screen's refresh rate. Uses more power.", S.Smooth, v => S.Smooth = v); Choice("HDR on this screen", "How HDR video is fitted to a normal screen.", new[] { "Automatic", "Natural (BT.2390)", "Bright (Hable)", "Vivid (Mobius)", "Clip highlights" }, new[] { "auto", "bt.2390", "hable", "mobius", "clip" }, S.ToneMapping, v => S.ToneMapping = v); Choice("Shape", null, Aspects, AspectValues, S.Aspect, v => S.Aspect = v); break;
                case "Audio":
                    AudioDevices(); Toggle("Exclusive access to the device", "Sends sound straight to the device. Other apps go silent while playing.", S.Exclusive, v => S.Exclusive = v); Choice("Speakers", null, new[] { "Automatic", "Stereo", "Mono", "5.1 surround", "7.1 surround" }, new[] { "auto-safe", "stereo", "mono", "5.1", "7.1" }, S.Channels, v => S.Channels = v); Range("Highest volume", "Above 100% makes quiet files louder and may distort.", 100, 200, 10, "%", S.VolumeMax, v => S.VolumeMax = v, 130);
                    Toggle("Even out loudness", "Raises quiet speech and lowers loud scenes.", S.Normalize, v => S.Normalize = v); Range("Audio delay", "Use when lips and voice do not match.", -5, 5, 0.05, " s", S.AudioDelay, v => S.AudioDelay = v, 0); Choice("Sample rate", "Automatic sends the file's own rate.", new[] { "Automatic", "44.1 kHz", "48 kHz", "96 kHz", "192 kHz" }, new[] { "0", "44100", "48000", "96000", "192000" }, S.SampleRate, v => S.SampleRate = v); Text("Preferred languages", "Codes in order, such as ml,hi,en", S.AudioLang, v => { if (!Regex.IsMatch(v, "^[a-zA-Z, -]*$")) return false; S.AudioLang = v.Replace(" ", ""); UseLanguage("audio", S.AudioLang); return true; }); break;
                case "Equalizer": Equalizer(); break;
                case "Sound effects": Note("These change what you hear in videos, music and radio. Your files stay as they are."); SoundRows(); break;
                case "Music":
                    Head("Music folders"); foreach (var x in MusicFolders) { var d = x; var b = new Button { Content = "Remove", HorizontalAlignment = HorizontalAlignment.Right }; b.Click += (s, e) => { S.MusicFolders = MusicFolders.Where(y => y != d).ToList(); SaveSoon(); if (musicOpen) Music.Scan(MusicFolders); ShowSettings("Music"); }; b.IsEnabled = MusicFolders.Count > 1; Row(d, Directory.Exists(d) ? null : "Not found now", b); AutomationProperties.SetName(b, "Remove " + d); } Buttons("Add a folder", (Action)AddMusicFolder, "Look for new songs", (Action)(() => { if (!musicOpen) { Say("The Music page does this when it opens"); return; } Music.Scan(MusicFolders); Say("Looking for new songs"); }));
                    Head("Playing"); Toggle("Join songs without a gap", "For albums and live recordings that run on.", S.Gapless, v => { S.Gapless = v; if (!v) Unline(); }); Choice("Same loudness for all songs", "Uses the ReplayGain values stored in the files, when they have them.", new[] { "Off", "Song by song", "Whole albums" }, new[] { "no", "track", "album" }, S.Gain, v => S.Gain = v); Range("ReplayGain level", null, -12, 12, 0.5, " dB", S.GainPreamp, v => S.GainPreamp = v, 0); Toggle("Show lyrics", "From the song itself or a .lrc file beside it.", S.ShowLyrics, v => S.ShowLyrics = v); Toggle("Buttons and progress on the taskbar", null, S.TaskbarControls, v => { S.TaskbarControls = v; TaskbarShow(); }); break;
                case "Radio and TV":
                    Head("TV"); Toggle("Show channel logos", "Loaded from the addresses in your playlist", S.TvLogos, v => { S.TvLogos = v; Logos.On = v; Logos.Clear(); }); Toggle("Wind back live TV", "Keeps what you have watched on this channel in a temporary file, about 2 GB an hour, until you change channel", S.TvRewind, v => S.TvRewind = v); Head("Radio"); Toggle("Static between stations", "The hiss when you turn the dial", S.RadioHiss, v => S.RadioHiss = v);
                    Head("Recordings"); Text("Save in", "Empty uses Videos\\All-in-One Player", S.RecordFolder, v => { if (v != "" && !Directory.Exists(v)) return false; S.RecordFolder = v; return true; }); Buttons("Choose folder", (Action)(() => { var p = AskFolder(RecDir); if (p != null) { S.RecordFolder = p; SettingChanged(); ShowSettings(section); } }), "Open folder", (Action)OpenRecordings); Note("Record only what you are allowed to keep. Planned recordings and reminders work while the player is open."); break;
                case "Subtitles":
                    SubNote(); Toggle("Show subtitles", null, S.SubShow, ShowSubs); Choice("Find subtitle files by itself", "Looks in the same folder as the video.", new[] { "Similar name", "Exact same name", "Any in the folder", "Never" }, new[] { "fuzzy", "exact", "all", "no" }, S.SubAuto, v => { S.SubAuto = v; if (Kind == Kind.Video && v != "no") { SettingChanged(); Engine.Cmd("rescan-external-files", "keep-selection"); } }); Text("Preferred languages", "Codes in order, such as en,ml", S.SubLang, v => { if (!Regex.IsMatch(v, "^[a-zA-Z, -]*$")) return false; S.SubLang = v.Replace(" ", ""); UseLanguage("sub", S.SubLang); return true; });
                    var fonts = Fonts.SystemFontFamilies.Select(f => f.Source).Where(f => !f.StartsWith("Global ")).Distinct().OrderBy(f => f).ToArray(); Choice("Font", null, fonts, fonts, S.SubFont, v => { S.SubFont = v; Restyle(); }); Range("Size", null, 16, 100, 1, "", S.SubSize, v => { S.SubSize = v; Restyle(); }, 44); Colour("Colour", null, S.SubColor, v => { S.SubColor = v; Restyle(); });
                    Choice("Background", null, new[] { "Outline", "Dark box" }, new[] { "outline", "box" }, S.SubBox, v => { S.SubBox = v; Restyle(); }); Colour("Outline colour", null, S.SubBorderColor, v => { S.SubBorderColor = v; Restyle(); }); Range("Outline width", null, 0, 8, 0.5, "", S.SubBorder, v => { S.SubBorder = v; Restyle(); }, 2.5); Range("Height on screen", "100 is the bottom edge.", 0, 100, 1, "", S.SubPos, v => S.SubPos = v, 100); Range("Delay", null, -10, 10, 0.1, " s", S.SubDelay, v => S.SubDelay = v, 0);
                    force = Toggle("Use my style on styled subtitles too", "Replaces the look built into ASS and SSA subtitles.", S.SubForce, v => S.SubForce = v); Choice("Text encoding", "Change this if letters look garbled. Applies to separate subtitle files.", new[] { "Automatic", "UTF-8", "Western (1252)", "Arabic (1256)", "Cyrillic (1251)", "Chinese (GB18030)", "Japanese (Shift JIS)" }, new[] { "auto", "utf-8", "cp1252", "cp1256", "cp1251", "gb18030", "shift_jis" }, S.SubEncoding, v => { S.SubEncoding = v; SettingChanged(); var t = OfType("sub").FirstOrDefault(Sel); if (t != null && t.ContainsKey("external") && (bool)t["external"]) Engine.Cmd("sub-reload"); }); break;
                case "Picture": Note("These apply to videos, not photos, and never change the file. To see them while a video plays, press " + KeyText("adjust") + " in the player."); PictureRows(); break;
                case "Photos":
                    Range("Slideshow time per photo", null, 1, 60, 1, " s", S.SlideSeconds, v => S.SlideSeconds = v, 5); Toggle("Start again after the last photo", null, S.SlideLoop, v => S.SlideLoop = v); Choice("Open photos at", null, new[] { "Fit to window", "Actual size" }, new[] { "fit", "actual" }, S.PhotoStart, v => S.PhotoStart = v); Toggle("Enlarge small photos to fit", null, S.EnlargeSmall, v => S.EnlargeSmall = v);
                    Choice("Mouse wheel", "Hold Ctrl for the other action.", new[] { "Zoom", "Next and previous photo" }, new[] { "zoom", "next" }, S.Wheel, v => S.Wheel = v); Choice("Background", null, new[] { "Match the theme", "Black", "White" }, new[] { "theme", "black", "white" }, S.PhotoBack, v => S.PhotoBack = v); break;
                case "Library":
                    Range("Thumbnail size", null, 110, 300, 10, "", S.ThumbSize, v => S.ThumbSize = v, 170); Toggle("Make thumbnails for videos", "Off saves the most processor time.", S.VideoThumbs, v => { S.VideoThumbs = v; ShowTiles(); }); Choice("Thumbnails made at once", "One keeps the laptop cool. Two fills folders faster.", new[] { "One", "Two" }, new[] { "1", "2" }, S.ThumbWorkers.ToString("0"), v => S.ThumbWorkers = double.Parse(v)); Range("Space for saved thumbnails", "The oldest are removed first.", 50, 2000, 50, " MB", S.CacheMb, v => { S.CacheMb = v; trim.Stop(); trim.Start(); }, 300);
                    var used = Words("", "Muted", 12.5); into.Children.Add(used); Action count = () => Task.Run(() => Thumbs.CacheSize()).ContinueWith(x => Ui(() => used.Text = "Saved thumbnails use " + Media.Size(x.Result) + ".")); count(); Buttons("Delete saved thumbnails", (Action)(() => { Task.Run(() => Thumbs.Clear()).ContinueWith(_ => { count(); Ui(() => Say("Saved thumbnails deleted. Your files were not touched")); }); })); break;
                case "Shortcuts": ShortcutRows(); break;
                case "Reset":
                    Note("Reset puts every setting and shortcut back to how it was when the app was installed. Your files, playback history, volume, music folders and own equalizer presets stay."); Buttons("Reset all settings", (Action)(() => { if (Confirm("Reset all settings and shortcuts to their defaults?")) { ResetAll(); ShowSettings("Reset"); Say("All settings are back to their defaults"); } }));
                    Head("YouTube, Spotify, Apple Music and YouTube Music"); Note("These are the services' own web players. Your sign-ins, cookies and saved pages stay in this app's own folder on this PC, apart from your browser."); Buttons("Sign out and clear YouTube data", (Action)(() => { if (Confirm("Sign out of YouTube and the music sites in this app and clear their cookies and saved pages?")) ForgetTube(); }));
                    Head("History"); Note("The app remembers which files you opened and where you stopped. This stays on this PC."); Buttons("Clear history", (Action)(() => { if (Confirm("Forget all recently played files and positions?")) { Store.History.Clear(); Store.SaveHistory(); Say("History cleared"); } })); break;
            }
        }
        bool Confirm(string q) { return MessageBox.Show(Win, q, Installer.AppName, MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK; }
        public void ResetAll() { Store.S = S.Defaults(); ApplyTheme(); SettingChanged(); UseSpeed(1); Store.SaveSettings(); }

        TextBlock status; void LaterStatus() { Later(900, loadId, Status); }
        void Status()
        {
            var t = status; var e = Engine; bool v = Kind == Kind.Video; if (t == null || e == null) return;
            Task.Run(() => { var hw = e.Get("hwdec-current"); var codec = e.Get("current-tracks/video/codec") ?? "this video"; var vo = e.Get("current-vo"); var ctx = e.Get("current-gpu-context"); Ui(() => t.Text = !v ? "Open a video to see which decoder is in use." : (string.IsNullOrEmpty(hw) || hw == "no" ? "Now: " + codec + " is decoded by the processor" : "Now: " + codec + " is decoded by the graphics chip (" + hw + ")") + ", shown through " + vo + (ctx == null ? "" : " on " + ctx) + "."); });
        }

        void AudioDevices()
        {
            var c = Choice("Output device", null, new[] { "Same as Windows" }, new[] { "auto" }, S.AudioDevice, v => S.AudioDevice = v); var row = into.Children.IndexOf((UIElement)c.Parent); var e = Engine; int id = row; var page = section;
            Task.Run(() =>
            {
                var names = new List<string> { "Same as Windows" }; var vals = new List<string> { "auto" }; int n; int.TryParse(e.Get("audio-device-list/count"), out n);
                for (int i = 0; i < n; i++) { var k = e.Get("audio-device-list/" + i + "/name"); if (k == null || !k.StartsWith("wasapi/")) continue; vals.Add(k); names.Add(e.Get("audio-device-list/" + i + "/description") ?? k); }
                Ui(() =>
                {
                    if (section != page || c.Parent == null || row >= into.Children.Count) return; var old = into; var tmp = new StackPanel(); into = tmp; Choice("Output device", null, names.ToArray(), vals.ToArray(), S.AudioDevice, v => S.AudioDevice = v); into = old; var fresh = tmp.Children[0]; tmp.Children.Clear(); int at = old.Children.IndexOf((UIElement)c.Parent); if (at < 0) return; old.Children.RemoveAt(at); old.Children.Insert(at, fresh);
                });
            });
        }

        // Subtitles with their own look (ASS) ignore a chosen style unless it is forced, so choosing one forces it.
        CheckBox force; void Restyle() { if (S.SubForce || SubCodec != "ass") return; S.SubForce = true; if (force != null) force.IsChecked = true; }
        void SubNote()
        {
            var c = SubCodec; if (Kind != Kind.Video) return; bool any = OfType("sub").Count > 0;
            Note(!any ? "The video that is open has no subtitles." : c.Contains("pgs") || c.StartsWith("dvd") || c.StartsWith("dvb") ? "This video's subtitles are pictures, so font, size and colour cannot change them. Showing, height and delay still work." : "To see changes while the video plays, press " + KeyText("adjust") + " in the player.");
        }
        void SubRows()
        {
            Head("Subtitles"); if (OfType("sub").Count == 0) { Note("This video has no subtitles. You can drop a subtitle file on the window."); return; } SubNoteNarrow(); Toggle("Show subtitles", null, S.SubShow, ShowSubs);
            Range("Size", null, 16, 100, 1, "", S.SubSize, v => { S.SubSize = v; Restyle(); }, 44); Range("Height on screen", null, 0, 100, 1, "", S.SubPos, v => S.SubPos = v, 100); Colour("Colour", null, S.SubColor, v => { S.SubColor = v; Restyle(); }); Choice("Background", null, new[] { "Outline", "Dark box" }, new[] { "outline", "box" }, S.SubBox, v => { S.SubBox = v; Restyle(); }).Width = 150;
        }
        void SubNoteNarrow() { var c = SubCodec; if (c.Contains("pgs") || c.StartsWith("dvd") || c.StartsWith("dvb")) Note("These subtitles are pictures: size and colour cannot change them."); }

        // Colour LUTs for video. The list shows one group at a time, starting with the group of the LUT in use.
        string lutGroup;
        void LutRows()
        {
            var now = Lut.Find(S.Lut); if (lutGroup == null || lutGroup == Lut.MineName && Lut.Mine.Count == 0) lutGroup = now != null ? now.Group : Lut.Groups[0]; Action<string> use = x => { S.Lut = x; SettingChanged(); Again(); };
            var gs = Lut.Groups.Concat(Lut.Mine.Count > 0 ? new[] { Lut.MineName } : new string[0]).ToArray(); var names = Lut.All.Where(x => x.Group == lutGroup).Select(x => x.Name).ToArray();
            Choice("LUT group", null, gs, gs, lutGroup, v => { lutGroup = v; Later(1, loadId, Again); }); var shown = names.Contains(S.Lut) || now == null ? names : new[] { S.Lut }.Concat(names).ToArray(); Choice("LUT", null, new[] { "None" }.Concat(shown).ToArray(), new[] { "" }.Concat(shown).ToArray(), now == null ? "" : now.Name, v => S.Lut = v);
            Range("LUT strength", null, 0, 100, 5, "%", S.LutStrength, v => S.LutStrength = v, 100); Action<int> step = d => { int i = Array.IndexOf(names, S.Lut); use(names[((i < 0 ? (d > 0 ? 0 : names.Length - 1) : i + d) + names.Length) % names.Length]); };
            Buttons("Previous", (Action)(() => step(-1)), "Next", (Action)(() => step(1)), "No LUT", (Action)(() => use("")), "Import…", (Action)(() => { var l = ImportLuts(Win); if (l != null) { lutGroup = Lut.MineName; use(l.Name); } }));
            if (S.VideoOutput != "gpu-next") Note("LUTs need the Modern video output, under Settings, Video.");
        }
        // Lets the user pick .cube files. Returns the last one added.
        public Lut ImportLuts(Window w)
        {
            var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = "LUT files (*.cube)|*.cube", Title = "Choose LUT files" }; if (d.ShowDialog(w) != true) return null; Lut last = null; int n = 0; string bad = null;
            foreach (var f in d.FileNames) try { last = Lut.Import(f); n++; } catch (Exception ex) { bad = ex.Message; } Say(bad ?? (n == 1 ? "Added “" + last.Name + "”" : n + " LUTs added")); return last;
        }
        void PictureRows()
        {
            Range("Brightness", null, -100, 100, 1, "", S.Brightness, v => S.Brightness = v, 0); Range("Contrast", null, -100, 100, 1, "", S.Contrast, v => S.Contrast = v, 0); Range("Saturation", null, -100, 100, 1, "", S.Saturation, v => S.Saturation = v, 0); Range("Gamma", null, -100, 100, 1, "", S.Gamma, v => S.Gamma = v, 0); Range("Hue", null, -100, 100, 1, "", S.Hue, v => S.Hue = v, 0);
            Buttons("Reset picture", (Action)(() => { S.Brightness = S.Contrast = S.Saturation = S.Gamma = S.Hue = 0; SettingChanged(); Again(); }));
        }
        void Equalizer()
        {
            var on = Toggle("Use the equalizer", null, S.EqOn, v => S.EqOn = v); var names = Settings.EqPresets.Keys.Concat(S.EqMine.Keys).ToList(); if (!names.Contains(S.EqPreset)) names.Add(S.EqPreset); var a = names.ToArray(); var preset = Choice("Preset", null, a, a, S.EqPreset, v => { if (settingEq) return; double[] b; if (Settings.EqPresets.TryGetValue(v, out b)) { S.EqPreset = v; S.EqBands = (double[])b.Clone(); S.EqPreamp = -Math.Max(0, b.Max()) / 2; S.EqOn = true; Ui(Again); } else if (S.EqMine.TryGetValue(v, out b)) { S.EqPreset = v; S.EqBands = b.Take(10).ToArray(); S.EqPreamp = b[10]; S.EqOn = true; Ui(Again); } });
            if (narrow) preset.Width = 150; Range("Overall level", "Lower this if loud parts crackle.", -12, 12, 0.5, " dB", S.EqPreamp, v => S.EqPreamp = v, 0);
            for (int i = 0; i < 10; i++) { int k = i; int hz = Settings.EqHz[i]; Range(hz >= 1000 ? hz / 1000 + " kHz" : hz + " Hz", i == 0 ? "Deep bass" : i == 5 ? "Voices" : i == 9 ? "Sparkle" : null, -12, 12, 0.5, " dB", S.EqBands[i], v => { S.EqBands[k] = v; S.EqPreset = "My own"; if (!S.EqOn) { S.EqOn = true; on.IsChecked = true; } settingEq = true; if (!preset.Items.Contains("My own")) preset.Items.Add("My own"); preset.SelectedItem = "My own"; settingEq = false; }, 0); }
            Buttons("Save as preset\u2026", (Action)SavePreset, "Delete this preset", (Action)(() => { if (!S.EqMine.Remove(S.EqPreset)) { Say("Only presets you saved can be deleted"); return; } S.EqPreset = "My own"; SettingChanged(); Again(); }), "Reset equalizer", (Action)(() => { S.EqOn = false; S.EqPreset = "Flat"; S.EqPreamp = 0; S.EqBands = new double[10]; SettingChanged(); Again(); }));
        }
        bool settingEq;
        void SavePreset() { var t = AskText("Save equalizer preset", ""); if (t == null) return; if (t == "" || t == "My own" || Settings.EqPresets.ContainsKey(t)) { Say("Choose another name"); return; } S.EqMine[t] = S.EqBands.Concat(new[] { S.EqPreamp }).ToArray(); S.EqPreset = t; S.EqOn = true; SettingChanged(); Again(); Say("Preset " + t + " saved"); }
        void SoundRows()
        {
            Range("Bass", null, -12, 12, 0.5, " dB", S.Bass, v => S.Bass = v, 0); Range("Treble", null, -12, 12, 0.5, " dB", S.Treble, v => S.Treble = v, 0); Range("Balance", narrow ? null : "Left is below 0, right is above 0.", -100, 100, 1, "", S.Balance, v => S.Balance = v, 0); Range("Stereo width", narrow ? null : "0 is mono, 100 is as recorded.", 0, 200, 5, "%", S.Width, v => S.Width = v, 100); Range("Pitch", narrow ? null : "In semitones. The speed stays the same.", -12, 12, 0.5, "", S.Pitch, v => S.Pitch = v, 0); Range("Room", narrow ? null : "Adds the echo of a room or a hall.", 0, 100, 5, "%", S.RoomSize, v => S.RoomSize = v, 0);
            Toggle("Headphone comfort", "Mixes a little of each side into the other, like speakers do.", S.Crossfeed, v => S.Crossfeed = v); Toggle("Night mode", "Quiet parts become louder and loud parts softer.", S.Night, v => S.Night = v); Toggle("Prevent crackling", "Holds back peaks that boosted sound would push too far.", S.Limiter, v => S.Limiter = v);
            Buttons("Reset sound effects", (Action)(() => { S.Bass = S.Treble = S.Balance = S.Pitch = S.RoomSize = 0; S.Width = 100; S.Crossfeed = S.Night = S.Limiter = false; SettingChanged(); Again(); }));
        }
        void Again() { if (View == "settings") ShowSettings(section); else if (Panel == "adjust") BuildAdjust(); }

        public void BuildAdjust()
        {
            var old = into; into = F<StackPanel>("AdjustPane"); narrow = true; into.Children.Clear();
            if (Kind == Kind.Photo) Note("These controls are for video and sound. Photos are shown exactly as they are.");
            else { Range("Speed", null, 0.25, 4, 0.05, "x", Speed, UseSpeed, 1); if (Kind == Kind.Video) { Head("Picture"); PictureRows(); Head("Colour LUT"); LutRows(); SubRows(); Head("Timing"); Range("Subtitle delay", null, -10, 10, 0.1, " s", S.SubDelay, v => S.SubDelay = v, 0); Range("Audio delay", null, -5, 5, 0.05, " s", S.AudioDelay, v => S.AudioDelay = v, 0); } Head("Sound"); Toggle("Even out loudness", null, S.Normalize, v => S.Normalize = v); SoundRows(); Head("Equalizer"); Equalizer(); }
            narrow = false; into = old;
        }

        // ---------- shortcuts ----------
        public void Assign(Command c, string keys)
        {
            Func<Command, bool> clash = o => o != c && KeysFor(o) == keys && (o.Scope == c.Scope || o.Scope == "any" || c.Scope == "any" || o.Scope == "player" || c.Scope == "player"); string took = null;
            if (keys != "") foreach (var o in Commands.Where(clash).ToList()) { S.Keys[o.Id] = ""; took = o.Name; } if (keys == c.Keys) S.Keys.Remove(c.Id); else S.Keys[c.Id] = keys; SettingChanged(); if (took != null) Say("“" + took + "” no longer has a shortcut");
        }
        void ShortcutRows()
        {
            Note("Click a shortcut, then press the new keys. Backspace removes it and Esc cancels. Esc always leaves full screen."); var heads = new Dictionary<string, string> { {"any","Anywhere"}, {"player","Player and photos"}, {"media","Video and audio"}, {"photo","Photos"} };
            foreach (var sc in heads)
            {
                Head(sc.Value); foreach (var cmd in Commands.Where(x => x.Scope == sc.Key))
                {
                    var c = cmd; var b = new Button { Content = Pretty(KeysFor(c)), MinWidth = 130, HorizontalAlignment = HorizontalAlignment.Right };
                    b.Click += (s, e) => { b.Content = "Press keys…"; b.Focus(); capture = k => { var g = Gesture(k); if (g == null) return; capture = null; if (g != "Escape") { Assign(c, g == "Back" ? "" : g); double at = F<ScrollViewer>("SetScroll").VerticalOffset; ShowSettings("Shortcuts"); F<ScrollViewer>("SetScroll").UpdateLayout(); F<ScrollViewer>("SetScroll").ScrollToVerticalOffset(at); } else b.Content = Pretty(KeysFor(c)); }; }; b.LostKeyboardFocus += (s, e) => { if (capture != null) { capture = null; b.Content = Pretty(KeysFor(c)); } }; Row(c.Name, null, b); AutomationProperties.SetName(b, c.Name + ", " + Pretty(KeysFor(c)));
                }
            }
            Buttons("Restore default shortcuts", (Action)(() => { S.Keys.Clear(); SettingChanged(); ShowSettings("Shortcuts"); }));
        }
    }
}
