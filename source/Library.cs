// The folder view: places, sorting, filtering, search and thumbnails.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace AioPlayer
{
    public partial class Shell
    {
        string folder = ""; List<Tile> all = new List<Tile>(); int folderId; public List<Tile> ShownTiles = new List<Tile>(); public string Folder { get { return folder; } }

        static string Known(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
        static string Downloads { get { return Path.Combine(Known(Environment.SpecialFolder.UserProfile), "Downloads"); } }
        string StartFolder() { if (S.LastFolder != "" && Directory.Exists(S.LastFolder)) return S.LastFolder; return Known(Environment.SpecialFolder.MyPictures); }

        void BuildLibrary()
        {
            var p = F<StackPanel>("Places"); Action<string, string, Action> add = (g, t, a) => p.Children.Add(NavButton(g, t, a)); Action<string> head = s => { var t = Words(s, "Muted", 12); t.Margin = new Thickness(10, p.Children.Count == 0 ? 6 : 16, 0, 6); p.Children.Add(t); };
            head("Your folders"); add("\uE81C", "Recently played", ShowRecent); add("\uEB9F", "Pictures", () => GoFolder(Known(Environment.SpecialFolder.MyPictures))); add("\uE714", "Videos", () => GoFolder(Known(Environment.SpecialFolder.MyVideos))); add("\uE8D6", "Music", () => GoFolder(Known(Environment.SpecialFolder.MyMusic))); add("\uE896", "Downloads", () => GoFolder(Downloads)); add("\uE8FC", "Desktop", () => GoFolder(Known(Environment.SpecialFolder.DesktopDirectory)));
            head("Drives"); foreach (var d in Environment.GetLogicalDrives()) { var x = d; add("\uEDA2", d.TrimEnd('\\'), () => GoFolder(x)); }   // names only: no drive is read until it is clicked
            var sort = F<ComboBox>("SortBox"); foreach (var s in new[] { "Name", "Newest first", "Oldest first", "Largest first", "Type" }) sort.Items.Add(s); var ids = new[] { "name", "new", "old", "size", "type" }; sort.SelectedIndex = Math.Max(0, Array.IndexOf(ids, S.Sort)); sort.SelectionChanged += (s, e) => { S.Sort = ids[sort.SelectedIndex]; SaveSoon(); ShowTiles(); };
            foreach (RadioButton r in F<StackPanel>("Filters").Children) { var x = r; r.GroupName = "filter"; r.IsChecked = (string)r.Tag == S.Filter; r.Checked += (s, e) => { S.Filter = (string)x.Tag; SaveSoon(); ShowTiles(); }; }
            var q = F<TextBox>("SearchBox"); q.TextChanged += (s, e) => { F<TextBlock>("SearchHint").Visibility = Vis(q.Text == ""); fold.Stop(); fold.Start(); }; var pb = F<TextBox>("PathBox"); pb.KeyDown += (s, e) => { if (e.Key == Key.Enter) { var t = pb.Text.Trim().Trim('"'); if (File.Exists(t)) Open(new[] { t }); else GoFolder(t); e.Handled = true; } };
            Click("BtnUp", () => { if (folder == "") return; var d = Directory.GetParent(folder); if (d != null) GoFolder(d.FullName); }); Click("BtnPickFolder", PickFolder); Click("BtnPlayAll", () => { var l = ShownTiles.Where(t => t.Kind != Kind.Folder).Select(t => t.Path).ToList(); if (l.Count > 0) SetList(l, 0); });
            var sz = F<Slider>("SizeSlider"); sz.Value = S.ThumbSize; sz.ValueChanged += (s, e) => { S.ThumbSize = Math.Round(e.NewValue); TileSize(); SaveSoon(); }; TileSize();
            var l1 = F<ListBox>("Tiles"); l1.MouseDoubleClick += (s, e) => { if (e.ChangedButton == MouseButton.Left && ItemsControl.ContainerFromElement(l1, e.OriginalSource as DependencyObject) != null) OpenTile(); };
            l1.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { OpenTile(); e.Handled = true; return; } if (e.Key == Key.Back) { F<Button>("BtnUp").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); e.Handled = true; return; }
                int n = l1.Items.Count, i = l1.SelectedIndex, c = Math.Max(1, (int)((l1.ActualWidth - 12) / (double)Application.Current.Resources["TileW"])), j = e.Key == Key.Left ? i - 1 : e.Key == Key.Right ? i + 1 : e.Key == Key.Up ? i - c : e.Key == Key.Down ? i + c : e.Key == Key.Home ? 0 : e.Key == Key.End ? n - 1 : -99;
                if (j == -99 || n == 0 || Keyboard.Modifiers != ModifierKeys.None) return; if (i < 0) j = 0; if (j >= 0 && j < n) { l1.SelectedIndex = j; l1.ScrollIntoView(l1.Items[j]); l1.UpdateLayout(); var it = l1.ItemContainerGenerator.ContainerFromIndex(j) as ListBoxItem; if (it != null) it.Focus(); } e.Handled = true;
            };
        }
        public Button NavButton(string glyph, string text, Action a)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; var g = Words(glyph, "AccentText", 15); g.FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["Icons"]; g.Width = 28; g.VerticalAlignment = VerticalAlignment.Center; sp.Children.Add(g); sp.Children.Add(new TextBlock { Text = text });
            var b = new Button { Content = sp, Style = (Style)Application.Current.Resources["Nav"] }; System.Windows.Automation.AutomationProperties.SetName(b, text); b.Click += (s, e) => a(); return b;
        }
        void TileSize() { var r = Application.Current.Resources; if ((r["TileW"] as double?) == S.ThumbSize) return; r["TileW"] = S.ThumbSize; r["TileH"] = Math.Round(S.ThumbSize * 0.78 + 30); F<Slider>("SizeSlider").Value = S.ThumbSize; }

        void OpenTile()
        {
            var t = F<ListBox>("Tiles").SelectedItem as Tile; if (t == null) return; if (t.Kind == Kind.Folder) { GoFolder(t.Path); return; }
            var sel = F<ListBox>("Tiles").SelectedItems.Cast<Tile>().Where(x => x.Kind != Kind.Folder).ToList(); if (sel.Count > 1) { var picked = new HashSet<Tile>(sel); SetList(ShownTiles.Where(x => picked.Contains(x)).Select(x => x.Path).ToList(), 0); return; }
            var l = ShownTiles.Where(x => x.Kind != Kind.Folder).ToList(); if (S.FolderPlaylist) SetList(l.Select(x => x.Path).ToList(), l.IndexOf(t)); else SetList(new[] { t.Path }, 0);
        }

        static Tile FromFile(FileInfo f) { return new Tile { Path = f.FullName, Name = f.Name, Kind = Media.Of(f.Name), Size = f.Length, Date = f.LastWriteTimeUtc, Note = f.Name + "\n" + Media.Size(f.Length) + ", " + f.LastWriteTime.ToString("d MMM yyyy") }; }
        public void GoFolder(string dir)
        {
            int id = ++folderId; F<TextBox>("PathBox").Text = dir; F<TextBox>("SearchBox").Text = ""; Task.Run(() =>
            {
                var l = new List<Tile>(); string err = null;
                try
                {
                    var d = new DirectoryInfo(dir); var hide = FileAttributes.Hidden | FileAttributes.System;
                    foreach (var x in d.EnumerateDirectories()) if ((x.Attributes & hide) == 0) l.Add(new Tile { Path = x.FullName, Name = x.Name, Kind = Kind.Folder, Date = x.LastWriteTimeUtc, Note = x.Name });
                    foreach (var f in d.EnumerateFiles()) if (Media.Playable(f.Name) && (f.Attributes & FileAttributes.Hidden) == 0) l.Add(FromFile(f));
                }
                catch (DirectoryNotFoundException) { err = "This folder was not found. Check the address or choose another folder."; } catch (UnauthorizedAccessException) { err = "Windows does not allow this folder to be read."; } catch (Exception ex) { err = "This folder could not be read. " + ex.Message; }
                Ui(() => { if (id != folderId || closing) return; folder = dir; all = l; if (err == null) { S.LastFolder = dir; SaveSoon(); } ShowTiles(); if (err != null) { F<TextBlock>("LibEmpty").Text = err; F<TextBlock>("LibEmpty").Visibility = Visibility.Visible; } });
            });
        }
        public void ShowRecent()
        {
            int id = ++folderId; var h = Store.History.OrderByDescending(x => x.Value.When).Take(200).Select(x => x.Key).ToList();
            Task.Run(() => { var l = new List<Tile>(); int n = 0; foreach (var p in h) try { var f = new FileInfo(p); if (f.Exists) { var t = FromFile(f); t.Order = n++; l.Add(t); } } catch { } Ui(() => { if (id != folderId || closing) return; folder = ""; F<TextBox>("PathBox").Text = "Recently played"; all = l; ShowTiles(); }); });
        }
        void ShowTiles()
        {
            var q = F<TextBox>("SearchBox").Text.Trim(); IEnumerable<Tile> l = all; var kinds = new Dictionary<string, Kind> { {"photo", Kind.Photo}, {"video", Kind.Video}, {"audio", Kind.Audio} };
            Kind k; if (kinds.TryGetValue(S.Filter, out k)) l = l.Where(t => t.Kind == k || t.Kind == Kind.Folder); if (q != "") l = l.Where(t => t.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0);
            var r = l.ToList(); Comparison<Tile> name = (a, b) => Media.Natural(a.Name, b.Name);
            // This way of sorting cannot fail, whatever order Windows gives for odd names.
            r = r.OrderBy(x => x, Comparer<Tile>.Create((a, b) =>
            {
                if (folder == "") return a.Order.CompareTo(b.Order); int f = (a.Kind == Kind.Folder ? 0 : 1).CompareTo(b.Kind == Kind.Folder ? 0 : 1); if (f != 0) return f;
                int c = S.Sort == "new" ? b.Date.CompareTo(a.Date) : S.Sort == "old" ? a.Date.CompareTo(b.Date) : S.Sort == "size" ? b.Size.CompareTo(a.Size) : S.Sort == "type" ? string.Compare(Path.GetExtension(a.Name), Path.GetExtension(b.Name), StringComparison.OrdinalIgnoreCase) : 0; return c != 0 ? c : name(a, b);
            })).ToList();
            foreach (var t in ShownTiles) Thumbs.Drop(t); ShownTiles = r; F<ListBox>("Tiles").ItemsSource = r;
            var e = F<TextBlock>("LibEmpty"); e.Visibility = Vis(r.Count == 0); e.Text = q != "" ? "No file or folder here has “" + q + "” in its name." : folder == "" ? "Files you open will be listed here." : S.Filter != "all" && all.Count > 0 ? "Nothing of this type in this folder. Choose All to see everything." : "No photos, videos or audio in this folder. Choose another folder, or drop files on this window.";
        }
    }
}
