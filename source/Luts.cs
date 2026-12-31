// Colour LUTs: 120 built-in ones made from short recipes, and .cube files from anywhere else.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AioPlayer
{
    public class Lut
    {
        public const int Size = 33; public string Name, Group, File; string recipe; int n; float[] table; readonly object gate = new object();

        // Recipe words, in hundredths: ex brightness, tp warm or cool, tn magenta or green, ct contrast, c3 contrast of red/green/blue, sat, vib, dn deeper strong colours, bb silver retained,
        // s m h tint of shadows, middle and highlights as hue:strength, fd lifted black, wh lowered white, bw grey from red/green/blue, ir swapped colours, duo two colours, R O Y G A B P M hue/saturation/brightness of one colour.
        static readonly string[] Text = {
            "#Cinema",
            "Blockbuster|ct=38 s=195:26 h=34:24 O=0/14/4 A=-6/8/-8 B=-16/0/-10 vib=8", "Desert Epic|tp=26 ct=30 s=28:10 h=44:22 B=-14/-34/-8 Y=-10/8/0 O=0/12/0 fd=2", "Steel Thriller|tp=-22 ct=42 sat=-28 s=212:22 h=195:8 bb=18", "Neon Noir|ct=46 s=265:26 m=320:7 h=185:16 vib=22 R=8/20/0 fd=2", "Silver Screen|bb=55 sat=-34 ct=16 h=48:6 s=210:8",
            "Space Opera|ct=34 s=225:30 h=32:18 B=0/18/-10 vib=10", "Quiet Drama|ct=-8 sat=-20 s=150:9 h=46:12 fd=5 wh=96 G=10/-20/-4", "Heist|ct=36 tn=-9 s=165:18 h=50:18 sat=-10 G=14/-14/-6", "Western Dusk|tp=32 ct=26 s=350:12 h=36:26 G=-26/-30/-6 B=-10/-26/-10", "Submarine|tp=-34 tn=-14 ct=28 s=188:30 h=172:12 R=0/-18/-6",
            "#Film",
            "Negative 160|ct=10 sat=-6 s=205:7 h=42:9 fd=3 wh=98 O=2/-4/5 G=8/-12/2", "Negative 400|ct=16 tn=3 s=190:10 h=38:11 fd=5 wh=97 G=12/-8/-2 B=-8/-6/3", "Negative 800|ct=20 tp=8 s=176:13 h=30:12 fd=7 wh=96 G=14/-16/-6 R=3/6/0", "Slide Classic|ct=40 sat=16 dn=22 s=235:9 h=48:5 B=2/14/-10 R=-2/10/-3", "Slide Vivid|ct=34 sat=34 dn=30 G=-4/18/-8 B=3/20/-12 tn=5",
            "Motion Print|ct=32 c3=6/0/-8 s=192:13 h=44:12 dn=18 wh=97", "Tungsten Stock|tp=-20 ct=18 s=222:17 h=28:17 fd=3 O=0/10/3", "Consumer Gold|tp=20 ct=22 sat=12 s=20:7 h=48:14 G=-12/4/0 R=-2/12/0 fd=2", "Chrome Muted|ct=24 sat=-24 dn=20 s=205:9 B=-10/-14/-12 G=6/-22/-4 h=45:5", "Quiet Stock|ct=-16 sat=-16 fd=6 wh=95 tn=5 s=330:12 h=200:9 G=14/-10/0",
            "#Vintage",
            "Seventies|tp=24 ct=-10 fd=12 wh=94 s=12:12 h=46:18 sat=-10 B=-22/-30/0 G=-18/-10/0", "Instant Print|ct=-6 fd=14 wh=93 s=205:15 h=52:14 tn=4 sat=-14", "Sun Bleached|ct=-24 ex=20 fd=14 sat=-32 h=44:10 tp=12", "Old Postcard|tp=18 ct=-4 sat=-22 fd=10 wh=92 s=185:12 h=42:20 B=-20/-10/6", "Cross Process|c3=52/30/-38 sat=16 h=58:12 s=215:14", "Expired Roll|tn=16 ct=8 c3=0/-10/-30 fd=11 s=295:14 h=60:12 sat=-12", "Eighties Tape|ct=10 fd=9 s=300:18 h=190:12 vib=14 wh=95", "Super Eight|tp=28 ct=24 fd=8 wh=93 s=8:15 h=44:20 R=4/16/0 sat=-6", "Attic Album|bb=12 tp=14 sat=-44 fd=13 wh=90 s=26:12 h=44:16", "Dye Transfer|ct=44 sat=18 dn=42 Y=-14/18/0 R=3/16/-6 B=8/20/-10 s=14:9 h=30:12",
            "#Portrait",
            "Soft Skin|ct=-6 ex=9 O=1/-8/10 R=4/-14/4 h=36:6 fd=2", "Warm Studio|tp=14 ct=12 O=0/4/6 s=24:7 h=38:9 G=0/-22/0 B=0/-16/0", "Clean Beauty|ex=12 ct=10 tn=4 O=-2/-10/10 R=0/-10/6 Y=-6/-18/6", "Bronze|tp=18 ct=24 O=-3/20/-6 R=6/10/-4 s=22:12 h=40:10 A=0/-20/0", "Porcelain|ex=16 ct=6 sat=-20 tp=-6 O=0/-12/14 h=215:5", "Wedding Ivory|ex=14 ct=-4 fd=4 h=42:9 G=8/-34/6 B=0/-24/6 O=0/-4/6", "Editorial|ct=32 sat=-14 s=212:11 h=34:7 O=0/2/4 dn=12", "Rose Glow|tn=11 ex=8 s=338:9 h=18:11 O=-4/2/8 G=6/-24/0", "Golden Skin|tp=20 vib=12 O=2/8/6 s=18:8 h=44:15 B=-8/-20/0", "Matte Headshot|ct=-12 fd=10 wh=97 sat=-10 s=220:8 h=34:6 O=0/-2/6",
            "#Travel",
            "Tropical Water|vib=22 ct=16 A=-6/28/6 B=-14/18/4 O=0/6/4 tp=5", "Island Noon|ex=10 vib=26 ct=12 A=0/24/8 G=-6/14/2 h=48:7", "Backwater Green|ct=14 G=6/20/-6 Y=14/8/-4 s=165:11 h=48:10 A=4/8/-4", "Red Cliffs|ct=26 dn=14 O=-6/22/-4 R=2/16/-4 B=-6/12/-10 h=36:9", "Old Town|tp=16 ct=20 s=20:9 h=42:14 G=-10/-26/-4 B=-6/-18/-4", "Spice Market|tp=14 sat=14 ct=22 R=-3/18/0 O=-4/16/0 Y=-6/14/0 s=345:10", "Alpine Clear|tp=-9 ct=26 vib=16 B=2/12/-14 G=6/-4/-6 h=205:4", "Mediterranean|ex=8 ct=16 B=-6/22/2 Y=-4/6/8 h=46:9 s=215:9", "Monsoon|tp=-10 ct=8 sat=-8 G=8/12/-6 s=190:16 h=178:6 fd=4", "Safari|tp=22 ct=20 Y=-8/6/2 G=-22/-24/-4 B=-4/-30/2 h=42:12 s=30:8",
            "#Nature",
            "Deep Forest|ct=24 G=14/-6/-14 Y=18/-10/-8 s=170:15 h=52:8 sat=-6", "Emerald|ct=18 G=16/20/-6 Y=24/6/-2 A=-8/10/0 s=160:12", "Autumn Fire|G=-46/-4/0 Y=-20/20/0 O=-6/22/0 ct=18 tp=12 s=15:8", "Spring Bloom|ex=12 vib=22 M=0/18/8 G=-6/8/8 ct=4 h=330:5", "Winter Hush|tp=-18 ex=10 sat=-30 ct=8 s=215:14 h=205:7", "Meadow Light|tp=10 ex=9 G=-14/4/8 Y=-4/6/6 h=52:14 fd=3", "Storm Front|ct=34 sat=-26 B=0/-10/-16 s=210:18 bb=20", "Misty Morning|ct=-26 fd=9 wh=96 tp=-8 sat=-22 s=205:11 h=40:7", "Wild Coast|ct=22 A=6/14/-6 B=-12/6/-10 s=195:16 h=38:10", "Flower Macro|sat=16 M=-4/18/2 R=0/14/0 G=12/-22/-16 ct=14",
            "#City",
            "Concrete|sat=-38 ct=26 s=210:12 bb=16", "Tokyo Rain|ct=28 s=200:24 m=285:6 h=335:12 A=0/20/0 M=0/22/0", "Subway|tn=-15 ct=24 s=150:18 h=66:12 sat=-14", "Glass Tower|tp=-24 ct=22 B=-8/8/0 s=205:18 h=195:9 O=0/-14/0", "Street Orange|sat=-26 O=-2/52/4 R=6/36/0 ct=26 s=205:14", "Rooftop Sunset|tp=16 ct=20 s=275:18 h=26:22 O=0/14/0", "Brooklyn Brick|tp=10 ct=16 fd=6 R=6/10/-4 G=0/-32/0 B=-14/-28/0 h=40:10", "Late Diner|ct=26 s=178:22 h=14:16 R=0/22/0 Y=-8/10/0", "Harbour Fog|ct=-14 ex=8 fd=8 sat=-30 tn=-7 s=172:22 h=164:12 wh=94", "Chrome City|ct=48 sat=-32 bb=26 B=0/20/0 s=218:10",
            "#Night",
            "Moonlight|tp=-36 ex=-14 sat=-24 s=222:30 h=210:12", "Neon Pink|s=250:24 h=320:20 M=0/28/6 ct=28 vib=16", "Sodium Lamps|tp=30 tn=-4 ct=26 s=200:12 h=38:24 B=0/-24/-6", "Cyber Teal|ct=32 s=182:32 h=305:14 A=0/26/4 M=6/24/0", "Candlelit|tp=36 ex=-6 ct=14 s=8:16 h=34:22 B=0/-40/0", "Midnight Blue|s=230:40 ct=22 ex=-8 B=0/18/-6 O=0/8/0", "Club Lights|sat=30 ct=30 s=278:26 h=200:12 M=0/20/0", "Clean Night|ex=18 ct=14 tp=-10 O=0/-22/0 Y=0/-28/0 s=215:8", "Blue Hour|tp=-26 ex=-7 ct=16 s=246:30 h=18:26 O=0/22/4", "Stargazer|ct=30 s=245:24 h=212:9 P=0/20/4 dn=10",
            "#Moody",
            "Dark Academia|tp=16 ex=-10 ct=22 sat=-20 s=30:15 h=40:14 G=-18/-26/-10 fd=3", "Brooding|ex=-14 ct=36 sat=-30 s=205:13 bb=14", "Faded Teal|ct=-10 fd=11 sat=-14 s=185:24 h=34:9", "Burnt Orange|tp=18 ct=24 O=-8/26/-6 Y=-22/6/-6 G=-30/-30/-12 s=16:14", "Olive Matte|fd=9 wh=95 ct=8 G=-20/-24/-6 s=72:16 h=48:9 B=-10/-30/0", "Crimson|ct=30 R=-2/36/-4 G=0/-44/-8 B=0/-36/-8 s=352:17", "Ash|sat=-58 ct=18 fd=7 wh=95 s=230:7", "Velvet|ct=22 fd=4 s=282:20 h=34:11 R=0/16/-4 P=0/14/0", "Smoke and Amber|sat=-22 ct=20 s=208:16 h=38:25 fd=5", "Cold Case|tp=-26 tn=-8 ct=26 sat=-34 s=190:20 fd=3",
            "#Bright",
            "Airy White|ex=26 ct=-8 fd=4 sat=-14 h=210:3", "Light and Airy|ex=22 ct=-10 G=10/-26/12 O=0/-4/8 h=30:7 fd=5", "Pastel|ex=20 ct=-24 sat=-22 fd=9 s=300:9 h=45:7", "Peach|ex=16 tp=12 s=345:9 h=22:15 O=-4/4/8 ct=-4", "Mint|ex=16 s=168:14 h=160:7 G=14/-6/8 ct=-4 sat=-6", "Cotton Candy|ex=16 s=230:13 m=325:7 h=335:11 ct=-8 vib=8", "Lemonade|ex=18 h=54:16 Y=2/14/8 vib=14 ct=4", "Fresh Cafe|ex=14 ct=12 O=0/-6/6 Y=-6/-22/6 G=6/-20/4 B=0/-10/4", "Sunlit Linen|ex=17 tp=16 ct=-6 sat=-20 h=42:12 fd=5", "Crisp Morning|ex=14 tp=-10 ct=20 vib=14 h=200:5",
            "#Black and white",
            "Classic Mono|bw=30/59/11 ct=14", "Red Filter|bw=85/20/-5 ct=30", "Orange Filter|bw=62/36/2 ct=22", "Green Filter|bw=12/82/6 ct=14", "Blue Plate|bw=5/25/70 ct=8 fd=3", "High Contrast Mono|bw=40/50/10 ct=78", "Matte Mono|bw=34/52/14 ct=-6 fd=13 wh=93", "Selenium|bw=32/56/12 ct=42 s=292:34 m=282:12 h=30:8", "Sepia Print|bw=36/54/10 ct=8 s=26:22 m=32:12 h=44:16 fd=4", "Cyanotype|bw=28/56/16 ct=16 s=212:52 m=206:26 h=190:7",
            "#Creative",
            "Infrared|ir=100 ct=18 sat=-24 R=0/-20/16 ex=6", "Infrared Gold|ir=100 tp=20 ct=22 s=205:14 h=44:16", "Two Tone Blue and Coral|duo=232:14:78", "Two Tone Violet and Gold|duo=276:46:78", "Two Tone Teal and Cream|duo=186:42:62", "Vaporwave|s=262:32 m=312:12 h=182:22 vib=20 ct=10 fd=5", "Aurora|s=268:20 m=160:12 h=150:15 G=10/24/4 ct=18", "Lava|bw=40/48/12 ct=30 s=356:52 m=14:44 h=46:46", "Acid|c3=30/60/-52 sat=38 tn=-14", "Dreamscape|ex=12 ct=-14 s=246:21 h=342:16 B=16/12/6 G=22/-14/6 fd=7"
        };
        public static readonly List<Lut> Built = Make(); static List<Lut> mine; public static readonly string[] Groups = Built.Select(x => x.Group).Distinct().ToArray();
        static List<Lut> Make() { var l = new List<Lut>(); string g = ""; foreach (var t in Text) { if (t[0] == '#') { g = t.Substring(1); continue; } var p = t.Split('|'); l.Add(new Lut { Name = p[0], Group = g, recipe = p[1] }); } return l; }

        // ---------- the user's own .cube files ----------
        static string data; public static string Data { get { return data ?? (data = Environment.GetEnvironmentVariable("AIOPLAYER_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "All-in-One Player")); } set { data = value; mine = null; } }
        static string Folder { get { return Path.Combine(Data, "luts"); } }
        public const string MineName = "My LUTs";
        public static List<Lut> Mine { get { var l = mine; if (l == null) { l = new List<Lut>(); try { if (Directory.Exists(Folder)) foreach (var f in Directory.GetFiles(Folder, "*.cube").OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)) l.Add(new Lut { Name = Path.GetFileNameWithoutExtension(f), Group = MineName, File = f }); } catch (IOException) { } catch (UnauthorizedAccessException) { } mine = l; } return l; } }
        public static IEnumerable<Lut> All { get { return Built.Concat(Mine); } }
        // Checks the file first, then keeps a copy, so the LUT stays available when the original is moved.
        public static Lut Import(string file)
        {
            var x = Read(file); Directory.CreateDirectory(Folder); var name = Path.GetFileNameWithoutExtension(file); var to = Path.Combine(Folder, name + ".cube"); int i = 2;
            while (System.IO.File.Exists(to) && !System.IO.File.ReadAllBytes(to).SequenceEqual(System.IO.File.ReadAllBytes(file)) || Built.Any(b => Same(b.Name, Path.GetFileNameWithoutExtension(to)))) to = Path.Combine(Folder, name + " " + i++ + ".cube");
            if (!System.IO.File.Exists(to)) System.IO.File.Copy(file, to); System.IO.File.SetAttributes(to, FileAttributes.Normal); mine = null; return Find(Path.GetFileNameWithoutExtension(to));
        }
        public static void Delete(Lut l) { if (l.File == null) return; System.IO.File.Delete(l.File); mine = null; }
        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        public static Lut Find(string name) { return All.FirstOrDefault(x => Same(x.Name, name)); }
        // A name, or the path of a .cube file.
        public static Lut Get(string name)
        {
            var l = Find(name); if (l != null) return l; if (name.EndsWith(".cube", StringComparison.OrdinalIgnoreCase)) { if (!System.IO.File.Exists(name)) throw new ArgumentException("There is no LUT file at '" + name + "'"); return Read(name); }
            throw new ArgumentException("There is no LUT called '" + name + "'. Get-PhotoLut lists them all");
        }

        // ---------- .cube files ----------
        public static Lut Read(string file) { if (new FileInfo(file).Length > 60 << 20) throw new ArgumentException("This LUT file is too large"); using (var r = new StreamReader(file)) return Parse(r, Path.GetFileNameWithoutExtension(file)); }
        public static Lut Parse(TextReader r, string name)
        {
            int size = 0; bool one = false; float[] lo = { 0, 0, 0 }, hi = { 1, 1, 1 }; var v = new List<float>(); string s; Exception bad = new ArgumentException("“" + name + "” is not a LUT file this app can read (.cube)");
            while ((s = r.ReadLine()) != null)
            {
                s = s.Trim(); if (s == "" || s[0] == '#') continue; var p = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); char c = s[0];
                if (c == '-' || c == '+' || c == '.' || char.IsDigit(c)) { if (p.Length < 3 || size == 0) throw bad; for (int i = 0; i < 3; i++) { float f; if (!float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out f) || float.IsNaN(f) || float.IsInfinity(f)) throw bad; v.Add(f); } if (v.Count > 3L * 129 * 129 * 129) throw bad; continue; }
                Func<int, float> num = i => { float f; if (i >= p.Length || !float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out f)) throw bad; return f; };
                switch (p[0].ToUpperInvariant())
                {
                    case "LUT_3D_SIZE": size = (int)num(1); if (size < 2 || size > 129) throw bad; break; case "LUT_1D_SIZE": size = (int)num(1); one = true; if (size < 2 || size > 65536) throw bad; break;
                    case "DOMAIN_MIN": for (int i = 0; i < 3; i++) lo[i] = num(i + 1); break; case "DOMAIN_MAX": for (int i = 0; i < 3; i++) hi[i] = num(i + 1); break; case "LUT_3D_INPUT_RANGE": case "LUT_1D_INPUT_RANGE": for (int i = 0; i < 3; i++) { lo[i] = num(1); hi[i] = num(2); } break;
                }
            }
            if (size == 0 || v.Count != (one ? (long)size : (long)size * size * size) * 3 || hi.Where((x, i) => x <= lo[i]).Any()) throw bad; var t = v.ToArray(); bool plain = lo.All(x => x == 0) && hi.All(x => x == 1);
            if (!one && plain) return new Lut { Name = name, Group = MineName, n = size, table = t };
            // Other input ranges and one-dimensional files become an ordinary table.
            int m = one ? Size : Math.Max(Size, size); var q = new float[m * m * m * 3]; var src = one ? null : new Lut { n = size, table = t };
            for (int b = 0, k = 0; b < m; b++) for (int g = 0; g < m; g++) for (int a = 0; a < m; a++, k += 3) { float x = (a / (m - 1f) - lo[0]) / (hi[0] - lo[0]), y = (g / (m - 1f) - lo[1]) / (hi[1] - lo[1]), z = (b / (m - 1f) - lo[2]) / (hi[2] - lo[2]); if (one) { q[k] = Line(t, size, 0, x); q[k + 1] = Line(t, size, 1, y); q[k + 2] = Line(t, size, 2, z); } else { Look(t, size, ref x, ref y, ref z); q[k] = x; q[k + 1] = y; q[k + 2] = z; } }
            return new Lut { Name = name, Group = MineName, n = m, table = q };
        }
        static float Line(float[] t, int n, int c, float x) { x = Clamp(x) * (n - 1); int i = Math.Min(n - 2, (int)x); x -= i; return t[i * 3 + c] + (t[i * 3 + 3 + c] - t[i * 3 + c]) * x; }
        public void Write(string file, double strength = 1)
        {
            int n; var table = Table(out n); float s = (float)strength; var b = new StringBuilder(n * n * n * 27); b.Append("TITLE \"" + Name.Replace("\"", "") + "\"\nLUT_3D_SIZE " + n + "\n"); int k = 0;
            for (int z = 0; z < n; z++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) for (int c = 0; c < 3; c++, k++) { float p = (c == 0 ? x : c == 1 ? y : z) / (n - 1f), v = p + (table[k] - p) * s; b.Append(v.ToString("0.#####", CultureInfo.InvariantCulture)).Append(c == 2 ? '\n' : ' '); }
            var tmp = file + ".part"; System.IO.File.WriteAllText(tmp, b.ToString(), new UTF8Encoding(false)); if (System.IO.File.Exists(file)) System.IO.File.Delete(file); System.IO.File.Move(tmp, file);
        }
        // The file the playback engine reads for this LUT at this strength. Older ones are cleared away.
        public static string ForVideo(string name, double strength)
        {
            if (string.IsNullOrEmpty(name) || strength <= 0) return ""; var l = Find(name); if (l == null) return ""; var dir = Path.Combine(Data, "lutcache");
            try
            {
                Directory.CreateDirectory(dir); var f = Path.Combine(dir, string.Join("_", l.Name.Split(Path.GetInvalidFileNameChars())) + (l.File == null ? "" : " " + new FileInfo(l.File).Length + "-" + System.IO.File.GetLastWriteTimeUtc(l.File).Ticks % 1000000007) + " " + strength.ToString("0") + ".cube");
                if (!System.IO.File.Exists(f)) { foreach (var o in new DirectoryInfo(dir).GetFiles().OrderByDescending(x => x.LastWriteTimeUtc).Skip(12)) try { o.Delete(); } catch { } l.Write(f, strength / 100); } return f;
            }
            catch (Exception) { return ""; }   // a colour table that cannot be used leaves the video as it is
        }

        // ---------- making a table ----------
        static readonly List<Lut> used = new List<Lut>();
        void Load()
        {
            lock (gate) if (table == null) { if (File != null) { var x = Read(File); n = x.n; table = x.table; } else { var r = new Recipe(recipe); var t = new float[Size * Size * Size * 3]; Parallel.For(0, Size, b => { int k = b * Size * Size * 3; for (int g = 0; g < Size; g++) for (int a = 0; a < Size; a++, k += 3) r.Run(a / (Size - 1f), g / (Size - 1f), b / (Size - 1f), out t[k], out t[k + 1], out t[k + 2]); }); n = Size; table = t; } }
            // Only a few tables stay in memory.
            if (File != null || recipe != null) lock (used) { used.Remove(this); used.Add(this); if (used.Count > 5) used.RemoveAt(0); foreach (var o in Built) if (o.table != null && !used.Contains(o) && o != this) o.table = null; var own = mine; if (own != null) foreach (var o in own) if (o.table != null && !used.Contains(o) && o != this) o.table = null; }
        }
        public float[] Table(out int size) { float[] t; do { Load(); t = table; } while (t == null); size = n; return t; }
        public static Lut Of(string name, int size, float[] t) { return new Lut { Name = name, Group = MineName, n = size, table = t }; }
        // Reads the table between its points through the four nearest corners, which keeps greys clean.
        public static void Look(float[] t, int n, ref float r, ref float g, ref float b)
        {
            float x = Clamp(r) * (n - 1), y = Clamp(g) * (n - 1), z = Clamp(b) * (n - 1); int i = Math.Min(n - 2, (int)x), j = Math.Min(n - 2, (int)y), k = Math.Min(n - 2, (int)z); x -= i; y -= j; z -= k; int dx = 3, dy = n * 3, dz = n * n * 3, o = i * dx + j * dy + k * dz, p, q; float w0, w1, w2, w3;
            if (x >= y) { if (y >= z) { p = dx; q = dx + dy; w0 = 1 - x; w1 = x - y; w2 = y - z; w3 = z; } else if (x >= z) { p = dx; q = dx + dz; w0 = 1 - x; w1 = x - z; w2 = z - y; w3 = y; } else { p = dz; q = dx + dz; w0 = 1 - z; w1 = z - x; w2 = x - y; w3 = y; } }
            else { if (z >= y) { p = dz; q = dy + dz; w0 = 1 - z; w1 = z - y; w2 = y - x; w3 = x; } else if (z >= x) { p = dy; q = dy + dz; w0 = 1 - y; w1 = y - z; w2 = z - x; w3 = x; } else { p = dy; q = dx + dy; w0 = 1 - y; w1 = y - x; w2 = x - z; w3 = z; } }
            p += o; q += o; int e = o + dx + dy + dz; r = t[o] * w0 + t[p] * w1 + t[q] * w2 + t[e] * w3; g = t[o + 1] * w0 + t[p + 1] * w1 + t[q + 1] * w2 + t[e + 1] * w3; b = t[o + 2] * w0 + t[p + 2] * w1 + t[q + 2] * w2 + t[e + 2] * w3;
        }
        // A small picture (blue, green, red, alpha bytes) with this LUT, worked out without building the table.
        public byte[] Small(byte[] px)
        {
            var o = new byte[px.Length]; Recipe rc = recipe == null ? null : new Recipe(recipe); int m = 0; float[] t = rc == null ? Table(out m) : null;
            for (int i = 0; i < px.Length; i += 4) { float a = px[i + 3]; if (a == 0) continue; float r = Math.Min(1, px[i + 2] / a), g = Math.Min(1, px[i + 1] / a), b = Math.Min(1, px[i] / a); if (rc != null) rc.Run(r, g, b, out r, out g, out b); else Look(t, m, ref r, ref g, ref b); o[i] = (byte)(Clamp(b) * a + 0.5f); o[i + 1] = (byte)(Clamp(g) * a + 0.5f); o[i + 2] = (byte)(Clamp(r) * a + 0.5f); o[i + 3] = px[i + 3]; } return o;
        }
        static float Clamp(float x) { return x < 0 ? 0 : x > 1 ? 1 : x; }

        class Recipe
        {
            static readonly string Bands = "ROYGABPM"; static readonly float[] At = { 0, 30, 60, 120, 180, 240, 280, 325, 360 };
            readonly float ex = 1, tr = 1, tg = 1, tb = 1, ct, c0, c1, c2, sat = 1, vib, dn, bb, fd, wh = 1, ir, duo; readonly float[] sh, md, hi, bw, d1, d2; readonly float[,] band = new float[9, 3]; readonly bool bands;
            public Recipe(string s)
            {
                float tp = 0, tn = 0;
                foreach (var w in s.Split(' '))
                {
                    var p = w.Split('='); var v = p[1].Split('/', ':').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray(); float a = v[0] / 100;
                    switch (p[0])
                    {
                        case "ex": ex = (float)Math.Pow(2, -a * 1.5); break; case "tp": tp = a; break; case "tn": tn = a; break; case "ct": ct = a; break; case "c3": c0 = a; c1 = v[1] / 100; c2 = v[2] / 100; break; case "sat": sat = 1 + a; break; case "vib": vib = a; break; case "dn": dn = a; break; case "bb": bb = a; break; case "fd": fd = a; break; case "wh": wh = a; break; case "ir": ir = a; break;
                        case "s": sh = Tint(v[0], v[1] / 100 * 0.42f); break; case "m": md = Tint(v[0], v[1] / 100 * 0.42f); break; case "h": hi = Tint(v[0], v[1] / 100 * 0.42f); break; case "bw": bw = v.Select(x => x / 100).ToArray(); break;
                        case "duo": duo = v[2] / 100; d1 = Hsl(v[0], 0.75f, 0.17f); d2 = Hsl(v[1], 0.85f, 0.84f); break;
                        default: { int i = Bands.IndexOf(p[0]); if (i < 0 || p[0].Length != 1) throw new ArgumentException(w); for (int k = 0; k < 3; k++) band[i, k] = v[k] / 100; bands = true; break; }
                    }
                }
                for (int k = 0; k < 3; k++) band[8, k] = band[0, k]; tr = 1 + tp * 0.30f + tn * 0.12f; tg = 1 + tp * 0.03f - tn * 0.20f; tb = 1 - tp * 0.38f + tn * 0.12f; float top = Math.Max(tr, Math.Max(tg, tb)); tr /= top; tg /= top; tb /= top;
            }
            static float Lum(float r, float g, float b) { return 0.2126f * r + 0.7152f * g + 0.0722f * b; }
            static float[] Hsl(float h, float s, float l) { float c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2; int i = (int)(h / 60) % 6; float[] q = i == 0 ? new[] { c, x, 0f } : i == 1 ? new[] { x, c, 0f } : i == 2 ? new[] { 0f, c, x } : i == 3 ? new[] { 0f, x, c } : i == 4 ? new[] { x, 0f, c } : new[] { c, 0f, x }; return q.Select(y => y + m).ToArray(); }
            // A colour with its own brightness taken out, so tinting does not lighten or darken.
            static float[] Tint(float h, float k) { var c = Hsl(h % 360, 1, 0.5f); float m = c[0] * 0.35f + c[1] * 0.5f + c[2] * 0.15f; return new[] { (c[0] - m) * k, (c[1] - m) * k, (c[2] - m) * k }; }
            static float S(float x, float c) { if (c == 0) return x; x = Clamp(x); float s = x * x * (3 - 2 * x); return x + (s - x) * c; }
            public void Run(float r, float g, float b, out float or, out float og, out float ob)
            {
                if (ir > 0) { float r0 = r, b0 = b, leaf = Clamp((g - b0) * 3) * Clamp((g - r0 * 0.85f) * 5); r = r0 + (b0 * 0.65f + g * 0.35f - r0) * ir; b = b0 + (r0 * 0.75f + g * 0.25f - b0) * ir; r += (1 - r) * leaf * 0.85f; g += (1 - g) * leaf * 0.55f; b += (1 - b) * leaf * 0.6f; }
                if (ex != 1) { r = (float)Math.Pow(r, ex); g = (float)Math.Pow(g, ex); b = (float)Math.Pow(b, ex); }
                { float l0 = Lum(r, g, b); r *= tr; g *= tg; b *= tb; float l1 = Lum(r, g, b); if (l1 > 1e-4f) { float k = 1 + (l0 / l1 - 1) * (1 - l0); r = Math.Min(1, r * k); g = Math.Min(1, g * k); b = Math.Min(1, b * k); } }
                if (bw != null) r = g = b = Clamp(bw[0] * r + bw[1] * g + bw[2] * b);
                r = S(S(r, ct), c0); g = S(S(g, ct), c1); b = S(S(b, ct), c2);
                float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), ch = mx - mn, l = Lum(r, g, b), k2 = sat, li = 1;
                if (ch > 1e-5f)
                {
                    float hue = mx == r ? 60 * ((g - b) / ch) : mx == g ? 120 + 60 * ((b - r) / ch) : 240 + 60 * ((r - g) / ch); if (hue < 0) hue += 360; float cs = ch / Math.Max(1e-4f, mx);
                    if (bands)
                    {
                        int i = 0; while (i < 7 && hue >= At[i + 1]) i++; float u = (hue - At[i]) / (At[i + 1] - At[i]); u = u * u * (3 - 2 * u); float dh = band[i, 0] + (band[i + 1, 0] - band[i, 0]) * u, ds = band[i, 1] + (band[i + 1, 1] - band[i, 1]) * u, dl = band[i, 2] + (band[i + 1, 2] - band[i, 2]) * u, w = Math.Min(1, cs * 2.2f);
                        if (dh != 0) { hue = (hue + dh * 60 * w + 720) % 360; float h6 = hue / 60, x = ch * (1 - Math.Abs(h6 % 2 - 1)); switch ((int)h6 % 6) { case 0: r = ch; g = x; b = 0; break; case 1: r = x; g = ch; b = 0; break; case 2: r = 0; g = ch; b = x; break; case 3: r = 0; g = x; b = ch; break; case 4: r = x; g = 0; b = ch; break; default: r = ch; g = 0; b = x; break; } r += mn; g += mn; b += mn; float nl = Lum(r, g, b), e = (l - nl) * 0.6f; r += e; g += e; b += e; l = Lum(r, g, b); }
                        k2 *= 1 + ds * w; li = 1 + dl * w;
                    }
                    k2 *= 1 + vib * (1 - cs); if (dn != 0) li *= 1 - dn * 0.45f * cs * (0.35f + 0.65f * ch); if (k2 > 1) k2 = 1 + (k2 - 1) * (1 - 0.55f * cs * cs);
                    r = (l + (r - l) * k2) * li; g = (l + (g - l) * k2) * li; b = (l + (b - l) * k2) * li;
                }
                l = Clamp(Lum(r, g, b));
                if (bb > 0) { Func<float, float> ov = x => l < 0.5f ? 2 * x * l : 1 - 2 * (1 - x) * (1 - l); r += (ov(r) - r) * bb; g += (ov(g) - g) * bb; b += (ov(b) - b) * bb; l = Clamp(Lum(r, g, b)); }
                float ws = (1 - l) * (1 - l) * Math.Min(1, 0.3f + l * 3), wm = 4 * l * (1 - l) * 0.8f, wt = l * l * (1 - 0.45f * l * l);
                if (sh != null) { r += sh[0] * ws; g += sh[1] * ws; b += sh[2] * ws; } if (md != null) { r += md[0] * wm; g += md[1] * wm; b += md[2] * wm; } if (hi != null) { r += hi[0] * wt; g += hi[1] * wt; b += hi[2] * wt; }
                if (duo > 0) { float u = S(l, 0.3f); r += (d1[0] + (d2[0] - d1[0]) * u - r) * duo; g += (d1[1] + (d2[1] - d1[1]) * u - g) * duo; b += (d1[2] + (d2[2] - d1[2]) * u - b) * duo; }
                or = Clamp(fd + r * (wh - fd)); og = Clamp(fd + g * (wh - fd)); ob = Clamp(fd + b * (wh - fd));
            }
        }
    }
}
