// The streaming sites that open inside the player. Each is the service's own web player, shown as it is; people sign in with their own account.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace AioPlayer
{
    public class Site
    {
        public string Id, Name, Home, Search, Glyph; public bool Music; public string[] Hosts, SignIn;
        static readonly string[] Google = { "accounts.google.com", "consent.google.com", "myaccount.google.com", "accounts.youtube.com", "gds.google.com" };
        public static readonly Site[] All = {
            new Site { Id = "youtube", Name = "YouTube", Home = TubeLink.Home, Search = "https://www.youtube.com/results?search_query=", Hosts = new[] { "youtube.com", "youtu.be", "youtube-nocookie.com" }, SignIn = Google },
            new Site { Id = "ytmusic", Name = "YouTube Music", Glyph = "\uE8D6", Music = true, Home = "https://music.youtube.com/", Search = "https://music.youtube.com/search?q=", Hosts = new[] { "music.youtube.com" }, SignIn = Google },
            new Site { Id = "spotify", Name = "Spotify", Glyph = "\uE93E", Music = true, Home = "https://open.spotify.com/", Search = "https://open.spotify.com/search/", Hosts = new[] { "spotify.com", "spotify.link" }, SignIn = Google.Concat(new[] { "appleid.apple.com", "facebook.com" }).ToArray() },
            new Site { Id = "apple", Name = "Apple Music", Glyph = "\uE90B", Music = true, Home = "https://music.apple.com/", Search = "https://music.apple.com/search?term=", Hosts = new[] { "music.apple.com" }, SignIn = new[] { "apple.com", "icloud.com" } } };
        public static Site Named(string id) { return All.FirstOrDefault(s => s.Id == id) ?? All[0]; }
        static bool Under(string h, string d) { return h == d || h.EndsWith("." + d); }
        static Uri Web(string s) { Uri u; return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") && u.UserInfo == "" ? u : null; }
        // The site a link belongs to; the most exact name wins, so music.youtube.com is YouTube Music.
        public static Site Of(string link) { var u = Web(link); if (u == null) return null; var h = u.Host.ToLowerInvariant(); return All.Where(s => s.Hosts.Any(d => Under(h, d))).OrderByDescending(s => s.Hosts.Where(d => Under(h, d)).Max(d => d.Length)).FirstOrDefault(); }
        // A link to one of the sites as an https address, or null for anything else.
        public static string Link(string s)
        {
            var t = TubeLink.Of(s); if (t != null || s == null) return t; s = s.Trim(); if (s.Length < 8 || s.Length > 2000 || s.Any(c => char.IsWhiteSpace(c) || c == '\\')) return null;
            var m = Regex.Match(s, "^spotify:(track|album|artist|playlist|episode|show):([A-Za-z0-9]{10,40})$"); if (m.Success) return "https://open.spotify.com/" + m.Groups[1].Value + "/" + m.Groups[2].Value;
            if (Regex.IsMatch(s, @"^(open\.spotify\.com|spotify\.link|(geo\.)?music\.apple\.com)([/?#]|$)", RegexOptions.IgnoreCase)) s = "https://" + s; var u = Web(s); if (u == null || !u.IsDefaultPort || Of(s) == null) return null; return "https://" + u.Host + u.PathAndQuery + u.Fragment;
        }
        // Words become a search; a link opens as it is.
        public string For(string s) { s = (s ?? "").Trim(); return s == "" ? Home : Link(s) ?? Search + Uri.EscapeDataString(s); }
        // What may open inside: the site itself and its sign-in pages. Everything else belongs in the browser.
        public bool Inside(string s)
        {
            if (Id == "youtube") return TubeLink.Inside(s); if (s == "about:blank") return true; var u = Web(s); if (u == null || u.Scheme != "https") return false; var h = u.Host.ToLowerInvariant(); if (Hosts.Any(d => Under(h, d))) return u.AbsolutePath != "/redirect"; return Signs(s);
        }
        public bool Signs(string s) { var u = Web(s); if (u == null || u.Scheme != "https") return false; var h = u.Host.ToLowerInvariant(); if (!SignIn.Any(d => Under(h, d))) return SignIn.Contains("accounts.google.com") && Regex.IsMatch(h, @"^accounts\.google\.(co\.|com\.)?[a-z]{2,3}$"); return !Under(h, "facebook.com") || Regex.IsMatch(u.AbsolutePath, "^/(v[0-9.]+/)?(dialog|login|checkpoint|two_step|privacy/consent)"); }
    }

    public partial class Shell
    {
        readonly Dictionary<string, Tube> tubes = new Dictionary<string, Tube>(); public string TubeSite = "youtube"; bool settingSite;
        // The site on the page now.
        public Tube Cur { get { Tube t; return tubes.TryGetValue(TubeSite, out t) ? t : null; } } public IEnumerable<Tube> Tubes { get { return tubes.Values; } }
        Tube MakeTube(string id) { Tube t; if (!tubes.TryGetValue(id, out t)) { t = tubes[id] = new Tube(this, F<Grid>("TubeSlot"), TubeDir, Site.Named(id)); t.Changed += TubeBar; if (id == "youtube") YouTube = t; } return t; }
        public void GoSite(string id) { if (Edit != null) { Edit.Leave(() => { Edit.Close(); GoSite(id); }); return; } PickSite(id); if (View != "youtube") ShowView("youtube"); else { EnterTube(); F<TextBlock>("TitleText").Text = Site.Named(id).Name; } }
        void PickSite(string id) { if (id == TubeSite) return; var old = Cur; TubeSite = id; if (old != null) { TubeFullScreen(false); old.Leave(); } foreach (var t in tubes) t.Value.Show(t.Key == id); }
        void WireSites()
        {
            var c = F<ComboBox>("TubePick"); AutomationProperties.SetName(c, "Site"); foreach (var s in Site.All) c.Items.Add(s.Name); c.SelectedIndex = 0; c.SelectionChanged += (s, e) => { if (!settingSite && c.SelectedIndex >= 0) GoSite(Site.All[c.SelectedIndex].Id); };
        }
        void ShowSite() { var s = Site.Named(TubeSite); settingSite = true; F<ComboBox>("TubePick").SelectedIndex = Array.IndexOf(Site.All, s); settingSite = false; F<TextBlock>("TubeHint").Text = "Search " + s.Name + " or paste a link"; }
        // The player or a deck starts: music from a site stops.
        public void SitesQuiet() { foreach (var t in tubes.Values) if (t.Site.Music) t.Hush(); }
        // Music from a site starts: the player and the decks stop.
        public void SiteSounds() { if ((Kind == Kind.Video || Kind == Kind.Audio) && M && !Paused) Engine.Set("pause", true); DjQuiet(); }
    }
}
