// Built-in lists of Indian radio and of free radio networks. All of them come from the open Radio Browser directory and play in the player itself.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AioPlayer
{
    public class Net { public string Name, Note; public bool India; public string[] Ask; }
    public static class Nets
    {
        public static readonly string[] Beside = { "Tamil", "Malayalam", "Hindi", "Akashvani" };
        public static readonly Net[] All = {
            new Net { Name = "Tamil", Note = "Language", India = true, Ask = new[] { "language=tamil", "name=tamil", "tag=tamil" } },
            new Net { Name = "Malayalam", Note = "Language", India = true, Ask = new[] { "language=malayalam", "name=malayalam", "tag=malayalam" } },
            new Net { Name = "Hindi", Note = "Language", India = true, Ask = new[] { "language=hindi", "name=hindi", "tag=hindi" } },
            new Net { Name = "Telugu", Note = "Language", India = true, Ask = new[] { "language=telugu", "name=telugu", "tag=telugu" } },
            new Net { Name = "Kannada", Note = "Language", India = true, Ask = new[] { "language=kannada", "name=kannada", "tag=kannada" } },
            new Net { Name = "Punjabi", Note = "Language", India = true, Ask = new[] { "language=punjabi", "name=punjabi", "tag=punjabi" } },
            new Net { Name = "Marathi", Note = "Language", India = true, Ask = new[] { "language=marathi", "name=marathi", "tag=marathi" } },
            new Net { Name = "Bengali", Note = "Language", India = true, Ask = new[] { "language=bengali", "language=bangla", "name=bangla&countryExact=true&country=India" } },
            new Net { Name = "Gujarati", Note = "Language", India = true, Ask = new[] { "language=gujarati", "name=gujarati", "tag=gujarati" } },
            new Net { Name = "Urdu", Note = "Language", India = true, Ask = new[] { "language=urdu", "name=urdu", "tag=urdu" } },
            new Net { Name = "Sanskrit", Note = "Language", India = true, Ask = new[] { "language=sanskrit", "name=sanskrit", "tag=sanskrit" } },
            new Net { Name = "Akashvani", Note = "All India Radio, the public broadcaster", India = true, Ask = new[] { "name=akashvani", "name=vividh%20bh&countryExact=true&country=India", "name=rainbow&countryExact=true&country=India", "name=fm%20gold&countryExact=true&country=India", "name=all%20india%20radio" } },
            new Net { Name = "Radio Mirchi", Note = "Film music", India = true, Ask = new[] { "name=mirchi" } },
            new Net { Name = "Red FM", Note = "Film music", India = true, Ask = new[] { "name=red%20fm&countryExact=true&country=India" } },
            new Net { Name = "Big FM", Note = "Film music", India = true, Ask = new[] { "name=big%20fm&countryExact=true&country=India", "name=big%2092.7" } },
            new Net { Name = "Radio City", Note = "Film music", India = true, Ask = new[] { "name=radio%20city&countryExact=true&country=India" } },
            new Net { Name = "Suryan FM", Note = "Tamil film music", India = true, Ask = new[] { "name=suryan" } },
            new Net { Name = "Radio Mango", Note = "Malayalam film music", India = true, Ask = new[] { "name=radio%20mango" } },
            new Net { Name = "Bollywood", Note = "Style", India = true, Ask = new[] { "tag=bollywood", "name=bollywood" } },
            new Net { Name = "Devotional", Note = "Style", India = true, Ask = new[] { "tag=devotional&countryExact=true&country=India", "tag=bhakti", "name=bhakti" } },
            new Net { Name = "Every Indian station", Note = "Most played first", India = true, Ask = new[] { "countryExact=true&country=India&limit=1500" } },
            new Net { Name = "SomaFM", Note = "Listener-supported, without adverts", India = false, Ask = new[] { "name=somafm" } },
            new Net { Name = "Radio Paradise", Note = "Listener-supported, without adverts", India = false, Ask = new[] { "name=radio%20paradise" } },
            new Net { Name = "KEXP", Note = "Seattle, new music", India = false, Ask = new[] { "name=kexp" } },
            new Net { Name = "NPR", Note = "United States, news and talk", India = false, Ask = new[] { "name=npr" } },
            new Net { Name = "BBC", Note = "United Kingdom, public broadcaster", India = false, Ask = new[] { "name=bbc&countryExact=true&country=The%20United%20Kingdom%20Of%20Great%20Britain%20And%20Northern%20Ireland" } },
            new Net { Name = "Absolute Radio", Note = "United Kingdom, rock", India = false, Ask = new[] { "name=absolute&countryExact=true&country=The%20United%20Kingdom%20Of%20Great%20Britain%20And%20Northern%20Ireland" } },
            new Net { Name = "Capital", Note = "United Kingdom, hits", India = false, Ask = new[] { "name=capital&countryExact=true&country=The%20United%20Kingdom%20Of%20Great%20Britain%20And%20Northern%20Ireland" } },
            new Net { Name = "Heart", Note = "United Kingdom, pop", India = false, Ask = new[] { "name=heart&countryExact=true&country=The%20United%20Kingdom%20Of%20Great%20Britain%20And%20Northern%20Ireland" } },
            new Net { Name = "Classic FM", Note = "United Kingdom, classical", India = false, Ask = new[] { "name=classic%20fm&countryExact=true&country=The%20United%20Kingdom%20Of%20Great%20Britain%20And%20Northern%20Ireland" } },
            new Net { Name = "CBC", Note = "Canada, public broadcaster", India = false, Ask = new[] { "name=cbc&countryExact=true&country=Canada" } },
            new Net { Name = "ABC Australia", Note = "Australia, public broadcaster", India = false, Ask = new[] { "name=abc&countryExact=true&country=Australia" } },
            new Net { Name = "Triple J", Note = "Australia, new music", India = false, Ask = new[] { "name=triple%20j" } },
            new Net { Name = "FIP", Note = "France, eclectic", India = false, Ask = new[] { "name=fip&countryExact=true&country=France" } },
            new Net { Name = "NRJ", Note = "France, hits", India = false, Ask = new[] { "name=nrj" } },
            new Net { Name = "Radio Swiss", Note = "Switzerland, jazz, classical and pop", India = false, Ask = new[] { "name=radio%20swiss" } },
            new Net { Name = "Antenne Bayern", Note = "Germany, hits", India = false, Ask = new[] { "name=antenne%20bayern" } },
            new Net { Name = "I Love Radio", Note = "Germany, many styles", India = false, Ask = new[] { "name=i%20love&countryExact=true&country=Germany" } },
            new Net { Name = "Virgin Radio", Note = "Pop and rock", India = false, Ask = new[] { "name=virgin%20radio" } },
            new Net { Name = "181.FM", Note = "Many styles", India = false, Ask = new[] { "name=181.fm" } },
            new Net { Name = "Nightride FM", Note = "Synthwave", India = false, Ask = new[] { "name=nightride" } } };
        // The answers to all questions of one network, the most played first and each stream once.
        public static List<Station> Find(Net n, Func<string, List<Dictionary<string, object>>> ask)
        {
            var jobs = n.Ask.Select(q => Task.Run(() => ask("stations/search?hidebroken=true&order=clickcount&reverse=true" + (q.Contains("limit=") ? "" : "&limit=500") + "&" + q))).ToArray(); try { Task.WaitAll(jobs); } catch (AggregateException ex) { if (jobs.All(j => j.IsFaulted)) throw ex.InnerException; }
            var url = new HashSet<string>(); return jobs.Where(j => !j.IsFaulted).SelectMany(j => j.Result).Select(d => { int c; int.TryParse(Web.NameOf(d, "clickcount"), out c); return new { c, s = Web.From(d) }; }).Where(x => x.s != null && x.s.Name != "" && url.Add(x.s.Url)).OrderByDescending(x => x.c).Select(x => x.s).ToList();
        }
    }

    public partial class Shell
    {
        string netFor; List<Station> netList;
        void FillNet(int id, bool india, string key, string text)
        {
            Func<string, bool> hit = s => text == "" || (s ?? "").IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0; string kind = india ? "in" : "net";
            if (key == null) { var l = Nets.All.Where(n => n.India == india && hit(n.Name)).Select(n => new Station { Name = n.Name, Note = n.Note, Right = "", Go = kind + "|" + n.Name }).ToList(); ShowStations(l, india ? "Indian radio" : "Networks", india ? "By language, broadcaster and style" : "Free radio from around the world", false, false); return; }
            var net = Nets.All.FirstOrDefault(n => n.India == india && n.Name == key); if (net == null) { GoRadio(kind); return; }
            Action show = () => { var l = netList.Where(s => hit(s.Name) || hit(s.Note)).ToList(); ShowStations(l, key, l.Count + (l.Count == 1 ? " station" : " stations"), false, false); }; if (netFor == key) { show(); return; }
            RadioBusy(key); Task.Run(() => Nets.Find(net, Web.Ask)).ContinueWith(t => Ui(() => { if (id != radioAsk || closing) return; if (t.IsFaulted) { RadioTrouble("The radio directory could not be reached. Check the internet connection, then try again."); return; } netList = t.Result; netFor = key; show(); }));
        }
    }
}
