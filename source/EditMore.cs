// More filters for the photo editor: colour tools, blurs, distortions, art effects and light effects.
// They work like the first ones: each is a layer that can be changed or removed later.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace AioPlayer
{
    public static unsafe class More
    {
        static Adjust.Param P(string k, string l, double a, double b, double s, double d) { return new Adjust.Param(k, l, a, b, s, d); }
        static Adjust.Param Of(string k, string l, int d, params string[] names) { return new Adjust.Param(k, l, 0, names.Length - 1, 1, d) { Of = names }; }
        public class Info { public string Id, Name, Group; public Adjust.Param[] Set; public bool Whole; }
        static Info I(string g, string id, string name, bool whole, params Adjust.Param[] p) { return new Info { Id = id, Name = name, Group = g, Set = p, Whole = whole }; }
        public static readonly string[] Groups = { "Colour", "Blur and sharpen", "Bend and shape", "Art", "Light and texture", "Repair" };
        static readonly string[] Ranges = { "Reds", "Yellows", "Greens", "Cyans", "Blues", "Magentas", "Whites", "Greys", "Blacks" };
        public static readonly Info[] All = {
            I("Colour","levels","Levels",false, Of("channel","Colours",0,"All","Red","Green","Blue"), P("black","Black point",0,250,1,0), P("gamma","Middle",0.1,5,0.05,1), P("white","White point",5,255,1,255), P("outblack","Darkest result",0,255,1,0), P("outwhite","Brightest result",0,255,1,255)),
            I("Colour","huesat","Hue and saturation",false, P("hue","Hue",-180,180,1,0), P("sat","Saturation",-100,100,1,0), P("light","Lightness",-100,100,1,0), P("tint","One colour only",0,1,1,0)),
            I("Colour","balance","Colour balance",false, P("shadowRed","Shadows: cyan to red",-100,100,1,0), P("shadowGreen","Shadows: magenta to green",-100,100,1,0), P("shadowBlue","Shadows: yellow to blue",-100,100,1,0), P("midRed","Middle: cyan to red",-100,100,1,0), P("midGreen","Middle: magenta to green",-100,100,1,0), P("midBlue","Middle: yellow to blue",-100,100,1,0), P("highRed","Highlights: cyan to red",-100,100,1,0), P("highGreen","Highlights: magenta to green",-100,100,1,0), P("highBlue","Highlights: yellow to blue",-100,100,1,0), P("keep","Keep brightness",0,1,1,1)),
            I("Colour","selective","Selective colour",false, Of("range","Change",0,Ranges), P("cyan","Cyan",-100,100,1,0), P("magenta","Magenta",-100,100,1,0), P("yellow","Yellow",-100,100,1,0), P("black","Black",-100,100,1,0)),
            I("Colour","channels","Channel mixer",false, P("rr","Red from red",-200,200,1,100), P("rg","Red from green",-200,200,1,0), P("rb","Red from blue",-200,200,1,0), P("gr","Green from red",-200,200,1,0), P("gg","Green from green",-200,200,1,100), P("gb","Green from blue",-200,200,1,0), P("br","Blue from red",-200,200,1,0), P("bg","Blue from green",-200,200,1,0), P("bb","Blue from blue",-200,200,1,100), P("mono","Grey, using the red row",0,1,1,0)),
            I("Colour","photofilter","Photo filter",false, Of("kind","Filter",0,"Warming 85","Warming 81","Cooling 80","Cooling 82","Sepia","Red","Orange","Yellow","Green","Cyan","Blue","Violet","Underwater"), P("amount","Strength",1,100,1,25), P("keep","Keep brightness",0,1,1,1)),
            I("Colour","gradmap","Gradient map",false, Of("kind","Colours",0,"Black and white","Sunset","Ocean","Forest","Fire","Violet and gold","Heat camera","Rainbow","Old print","Neon"), P("reverse","Other way round",0,1,1,0), P("amount","Strength",0,100,1,100)),
            I("Colour","bwmix","Black and white mixer",false, P("red","Reds",-200,300,1,40), P("yellow","Yellows",-200,300,1,60), P("green","Greens",-200,300,1,40), P("cyan","Cyans",-200,300,1,60), P("blue","Blues",-200,300,1,20), P("magenta","Magentas",-200,300,1,80)),
            I("Colour","keepcolour","Keep one colour",false, P("hue","Colour",0,360,1,0), P("width","Range",5,180,1,35), P("soft","Softness",0,90,1,20)),
            I("Colour","swapcolour","Replace a colour",false, P("hue","From",0,360,1,0), P("to","To",0,360,1,200), P("width","Range",5,180,1,30), P("sat","Saturation",-100,100,1,0), P("light","Lightness",-100,100,1,0)),
            I("Colour","clearcolour","Make a colour see-through",false, P("hue","Colour",0,360,1,120), P("width","Range",5,120,1,40), P("grey","Take greys too",0,100,1,0), P("soft","Softness",0,60,1,15), P("spill","Remove the colour cast",0,1,1,1)),
            I("Colour","solarize","Solarize",false, P("level","Level",0,100,1,50)),
            I("Colour","warmcool","Bleach bypass",false, P("amount","Strength",0,100,1,60)),
            I("Blur and sharpen","unsharp","Unsharp mask",false, P("amount","Amount",0,500,1,100), P("radius","Radius",0.3,60,0.1,2), P("threshold","Leave small changes",0,100,1,2)),
            I("Blur and sharpen","highpass","High pass",false, P("radius","Radius",0.5,150,0.5,10)),
            I("Blur and sharpen","lensblur","Lens blur",false, P("size","Size",0,60,1,14), P("shine","Bright spots",0,100,1,40), Of("shape","Opening",0,"Round","Six sides","Five sides")),
            I("Blur and sharpen","surface","Surface blur",false, P("size","Size",1,60,1,12), P("edges","Keep edges over",1,100,1,15)),
            I("Blur and sharpen","zoomblur","Zoom blur",true, P("amount","Strength",0,100,1,30), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50), P("clear","Sharp middle",0,100,1,15)),
            I("Blur and sharpen","spin","Spin blur",true, P("amount","Turn",0,60,0.5,8), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50), P("clear","Sharp middle",0,100,1,10)),
            I("Blur and sharpen","iris","Iris blur",false, P("size","Blur",0,120,1,25), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50), P("width","Sharp width",2,150,1,45), P("height","Sharp height",2,150,1,45), P("soft","Softness",5,100,1,50)),
            I("Bend and shape","lens","Lens correction",true, P("bend","Remove distortion",-100,100,1,0), P("fringe","Remove colour edges",-100,100,1,0), P("vignette","Corner brightness",-100,100,1,0), P("turnx","Vertical lines",-100,100,1,0), P("turny","Horizontal lines",-100,100,1,0), P("zoom","Scale",50,200,1,100)),
            I("Bend and shape","swirl","Swirl",true, P("angle","Turn",-720,720,1,120), P("size","Reach",5,150,1,60), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50)),
            I("Bend and shape","bulge","Bulge or pinch",true, P("amount","Strength",-100,100,1,50), P("size","Reach",5,150,1,60), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50)),
            I("Bend and shape","sphere","Glass ball",true, P("amount","Strength",0,100,1,100), P("size","Size",5,150,1,60), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50)),
            I("Bend and shape","wave","Waves",false, P("height","Height",0,200,1,15), P("length","Length",4,1000,1,120), Of("way","Direction",0,"Sideways","Up and down","Both"), P("shift","Move along",0,360,1,0)),
            I("Bend and shape","ripple","Water rings",true, P("amount","Height",0,100,1,30), P("rings","Rings",1,60,1,12), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50)),
            I("Bend and shape","glass","Frosted glass",false, P("size","Roughness",1,100,1,8), P("grain","Grain size",1,60,1,4)),
            I("Bend and shape","polar","Little planet",true, Of("way","Turn into",0,"A circle","A strip"), P("turn","Turn",0,360,1,0), P("flip","Inside out",0,1,1,0)),
            I("Bend and shape","kaleido","Kaleidoscope",true, P("parts","Mirrors",2,24,1,6), P("turn","Turn",0,360,1,0), P("x","Centre across",0,100,1,50), P("y","Centre down",0,100,1,50)),
            I("Bend and shape","mirrorhalf","Mirror halves",true, Of("way","Copy",0,"Left to right","Right to left","Top to bottom","Bottom to top")),
            I("Bend and shape","offset","Move round the edges",true, P("x","Across",-100,100,1,50), P("y","Down",-100,100,1,50)),
            I("Bend and shape","tiles","Small tiles",true, P("across","Across",1,20,1,3), P("mirror","Mirror each second one",0,1,1,0)),
            I("Art","oil","Oil paint",false, P("size","Brush size",1,20,1,5), P("levels","Smoothness",4,40,1,16), P("shine","Shine",0,100,1,25)),
            I("Art","pencil","Pencil drawing",false, P("size","Line width",1,40,1,8), P("dark","Darkness",10,200,1,100), P("colour","Keep colours",0,100,1,0)),
            I("Art","cartoon","Cartoon",false, P("levels","Colour steps",2,16,1,6), P("lines","Lines",0,100,1,60), P("smooth","Smoothness",1,30,1,8)),
            I("Art","watercolour","Watercolour",false, P("size","Wash size",2,40,1,12), P("paper","Paper",0,100,1,30)),
            I("Art","halftone","Print dots",false, P("size","Dot size",3,60,1,10), P("angle","Angle",0,90,1,45), Of("kind","Ink",0,"Black","Colour print")),
            I("Art","crystal","Crystals",false, P("size","Size",4,200,1,30), P("lines","Dark joins",0,100,1,0)),
            I("Art","points","Painted dots",false, P("size","Dot size",4,80,1,14), Of("back","Behind",0,"White","Black","The photo")),
            I("Art","hatch","Pen lines",false, P("size","Spacing",3,40,1,8), P("dark","Darkness",10,100,1,60)),
            I("Art","neon","Glowing edges",false, P("width","Width",1,20,1,3), P("amount","Brightness",10,300,1,120), P("back","Keep the photo",0,100,1,10)),
            I("Art","stamp","Stamp",false, P("level","Balance",1,99,1,50), P("smooth","Smoothness",0,40,1,6), P("hue","Ink colour",0,360,1,0), P("sat","Ink strength",0,100,1,0)),
            I("Art","glitch","Glitch",false, P("shift","Colour shift",0,100,1,14), P("tears","Torn lines",0,100,1,30), P("seed","Another version",0,50,1,1)),
            I("Art","screen","Old screen",false, P("lines","Lines",2,20,1,4), P("amount","Strength",0,100,1,45), P("shift","Colour shift",0,20,1,2)),
            I("Light and texture","flare","Lens flare",false, P("x","Across",0,100,1,25), P("y","Down",0,100,1,22), P("size","Size",10,200,1,80), P("amount","Brightness",0,200,1,90), P("hue","Colour",0,360,1,38)),
            I("Light and texture","rays","Sun rays",true, P("x","Across",-20,120,1,20), P("y","Down",-20,120,1,0), P("length","Length",5,100,1,60), P("level","From brighter than",0,100,1,65), P("amount","Strength",0,200,1,80)),
            I("Light and texture","spot","Spotlight",false, P("x","Across",0,100,1,50), P("y","Down",0,100,1,45), P("width","Width",5,150,1,55), P("height","Height",5,150,1,65), P("amount","Brightness",0,100,1,20), P("dark","Darken around",0,100,1,60), P("soft","Softness",5,100,1,70)),
            I("Light and texture","leak","Light leak",false, Of("side","From",0,"Left","Right","Top","Bottom","Corner"), P("hue","Colour",0,360,1,22), P("amount","Strength",0,100,1,60), P("seed","Another version",0,50,1,1)),
            I("Light and texture","fog","Fog or clouds",false, P("size","Size",20,2000,10,500), P("amount","Strength",0,100,1,60), P("bottom","More at the bottom",0,100,1,0), P("seed","Another version",0,50,1,1)),
            I("Light and texture","clouds","Cloud pattern",false, P("size","Size",20,2000,10,400), P("hue","Colour",0,360,1,212), P("sat","Colour strength",0,100,1,55), P("seed","Another version",0,50,1,1)),
            I("Light and texture","rain","Rain or snow",false, Of("kind","Kind",0,"Rain","Snow"), P("amount","Amount",1,100,1,40), P("size","Size",1,100,1,30), P("angle","Slant",-60,60,1,12), P("seed","Another version",0,50,1,1)),
            I("Light and texture","texture","Surface",false, Of("kind","Kind",0,"Canvas","Paper","Brushed metal","Linen"), P("size","Size",1,30,1,4), P("depth","Depth",0,100,1,35)),
            I("Light and texture","edge","Coloured edges",false, P("amount","Strength",-100,100,1,-60), P("round","Roundness",0,100,1,60), P("size","Clear middle",0,100,1,45), P("soft","Softness",1,100,1,60), P("hue","Colour",0,360,1,0), P("sat","Colour strength",0,100,1,0)),
            I("Light and texture","frame","Frame",false, P("size","Width",0,40,0.5,4), P("light","Brightness",0,100,1,100), P("hue","Colour",0,360,1,40), P("sat","Colour strength",0,100,1,0), P("round","Round corners",0,50,1,0), P("line","Inner line",0,100,1,0)),
            I("Light and texture","pattern","Pattern",false, Of("kind","Kind",0,"Squares","Stripes","Dots","Bricks","Grid","Diagonal"), P("size","Size",4,400,1,60), P("light","Brightness",0,100,1,100), P("hue","Colour",0,360,1,40), P("sat","Colour strength",0,100,1,0), P("amount","Strength",0,100,1,50)),
            I("Repair","median","Remove dust and scratches",false, P("size","Size",1,12,1,2), P("threshold","Leave small changes",0,100,1,0)),
            I("Repair","skin","Smooth skin",false, P("amount","Strength",0,100,1,60), P("size","Size",1,40,1,12), P("all","All colours, not only skin",0,1,1,0)),
            I("Repair","redeye","Remove red eyes",false, P("amount","Strength",0,100,1,90)),
            I("Repair","deband","Smooth the sky",false, P("size","Size",2,60,1,20), P("amount","Strength",0,100,1,60)),
            I("Repair","defringe","Remove purple edges",false, P("amount","Strength",0,100,1,80), P("size","Reach",1,20,1,5)),
            I("Repair","salt","Dust and scratches",false, P("amount","Amount",0,100,1,15), P("lines","Scratches",0,100,1,20), P("seed","Another version",0,50,1,1)) };
        static readonly Dictionary<string, Info> by = All.ToDictionary(x => x.Id);
        public static void Fill(Dictionary<string, Adjust.Param[]> d) { foreach (var x in All) d[x.Id] = x.Set; }
        public static void Fill(Dictionary<string, string> d) { foreach (var x in All) d[x.Id] = x.Name; }
        public static string GroupOf(string id) { Info x; return by.TryGetValue(id, out x) ? x.Group : id == "blur" || id == "motion" || id == "tilt" ? Groups[1] : id == "glow" || id == "noise" ? Groups[4] : id == "pixelate" || id == "edges" || id == "emboss" ? Groups[3] : Groups[0]; }
        // These look at the whole picture for every pixel, so they are never drawn in small tiles.
        public static bool Whole(string id) { Info x; return by.TryGetValue(id, out x) && x.Whole; }

        public static double Pad(State d, Adjust a)
        {
            if (Whole(a.Type)) return Math.Max(d.W, d.H); switch (a.Type)
            {
                case "unsharp": case "highpass": return a["radius"] * 3 + 2; case "lensblur": return a["size"] + 2; case "surface": return a["size"] * 2 + 2; case "iris": return a["size"] * 1.6 + 2; case "wave": return a["height"] + 2; case "glass": return a["size"] + 2; case "oil": return a["size"] + 2; case "pencil": return a["size"] * 1.6 + 2;
                case "cartoon": return a["smooth"] * 2 + 6; case "watercolour": return a["size"] * 2 + 6; case "crystal": return a["size"] * 2 + 2; case "points": return a["size"] * 2 + 2; case "neon": return a["width"] * 4 + 4; case "stamp": return a["smooth"] * 1.6 + 2; case "glitch": return a["shift"] * 6 + 2; case "screen": return a["shift"] + 2; case "median": return a["size"] + 1;
                case "skin": return a["size"] * 2 + 2; case "deband": return a["size"] * 2 + 2; case "defringe": return a["size"] * 2 + 2; case "halftone": return a["size"] * 1.5; default: return 0;
            }
        }

        // ---------- small helpers ----------
        static float C(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static float Sm(float v) { v = C(v); return v * v * (3 - 2 * v); }
        static float Lum(float r, float g, float b) { return 0.2126f * r + 0.7152f * g + 0.0722f * b; }
        static float Hash(int x, int y, int k) { unchecked { uint n = (uint)(x * 374761393 + y * 668265263 + k * 1274126177); n = (n ^ (n >> 13)) * 1274126177; n ^= n >> 16; return (n & 0xffffff) / 16777216f; } }
        static float Soft(double x, double y, int k) { int a = (int)Math.Floor(x), b = (int)Math.Floor(y); float u = (float)(x - a), v = (float)(y - b); u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); float p = Hash(a, b, k), q = Hash(a + 1, b, k), r = Hash(a, b + 1, k), s = Hash(a + 1, b + 1, k); return p + (q - p) * u + (r - p) * v + (p - q - r + s) * u * v; }
        static float Cloud(double x, double y, int k, double finest) { float s = 0, m = 0.5f, all = 0; for (int i = 0; i < 7; i++) { if (i > 0 && finest < 1.2) break; s += Soft(x, y, k + i) * m; all += m; m *= 0.5f; x *= 2.03; y *= 2.03; finest /= 2.03; } return s / all; }
        static float HueGap(float a, float b) { float d = Math.Abs(a - b) % 360; return d > 180 ? 360 - d : d; }
        static void Each(float[] t, int w, int h, Func<int, int, float, float, float, float[], bool> f) { Par.Rows(0, h, (y0, y1) => { var v = new float[3]; for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { long i = ((long)y * w + x) * 4; float al = t[i + 3]; if (al <= 0) continue; if (f(x, y, t[i] / al, t[i + 1] / al, t[i + 2] / al, v)) { t[i] = C(v[0]) * al; t[i + 1] = C(v[1]) * al; t[i + 2] = C(v[2]) * al; } } }); }
        // One colour from between four pixels. Outside the picture the edge goes on, unless clear is set.
        static void Get(float* s, int w, int h, double x, double y, float* q, bool clear = false)
        {
            if (clear && (x < -1 || y < -1 || x > w || y > h)) { q[0] = q[1] = q[2] = q[3] = 0; return; } if (!(x > 0)) x = 0; else if (x > w - 1) x = w - 1; if (!(y > 0)) y = 0; else if (y > h - 1) y = h - 1; int a = (int)x, b = (int)y, e = a + 1 < w ? 4 : 0; long n = b + 1 < h ? (long)w * 4 : 0; float u = (float)(x - a), v = (float)(y - b); float* p = s + ((long)b * w + a) * 4;
            for (int c = 0; c < 4; c++) { float i = p[c] + (p[e + c] - p[c]) * u, j = p[n + c] + (p[n + e + c] - p[n + c]) * u; q[c] = i + (j - i) * v; }
        }
        delegate bool Move(double x, double y, ref double u, ref double v);
        // Fetches every pixel from another place. Places are in full-size pixels.
        static void Bend(float[] c, float[] t, int w, int h, Int32Rect o, int step, Move f, bool clear = false)
        {
            Par.Rows(0, h, (y0, y1) => { fixed (float* s = c, d = t) for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { double u = (x + o.X + 0.5) * step, v = (y + o.Y + 0.5) * step; double a = u, b = v; float* q = d + ((long)y * w + x) * 4; if (!f(a, b, ref u, ref v)) { if (clear) q[0] = q[1] = q[2] = q[3] = 0; continue; } Get(s, w, h, u / step - o.X - 0.5, v / step - o.Y - 0.5, q, clear); } });
        }
        static float[] Grey(float[] c, int w, int h) { var g = Pool.Get((long)w * h); Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w; i < (long)y1 * w; i++) { long j = i * 4; g[i] = Lum(c[j], c[j + 1], c[j + 2]); } }); return g; }
        // Smooths but keeps edges stronger than eps; works on interleaved colours, guided by their brightness.
        static void Smooth(float[] t, int w, int h, int r, float eps)
        {
            long n = (long)w * h; if (r < 1) return; var g = Grey(t, w, h); var m = Pool.Get(n); var v = Pool.Get(n); Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) { m[i] = g[i]; v[i] = g[i] * g[i]; } }); Render.Box(m, w, h, 1, r); Render.Box(v, w, h, 1, r);
            var x = Pool.Get(n * 4); var y = Pool.Get(n * 4); Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) for (int c = 0; c < 4; c++) { x[i * 4 + c] = t[i * 4 + c] * g[i]; y[i * 4 + c] = t[i * 4 + c]; } }); Render.Box(x, w, h, 4, r); Render.Box(y, w, h, 4, r);
            Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) { float q = 1 / (Math.Max(0, v[i] - m[i] * m[i]) + eps); for (int c = 0; c < 4; c++) { long j = i * 4 + c; float k = (x[j] - m[i] * y[j]) * q; y[j] -= k * m[i]; x[j] = k; } } }); Render.Box(x, w, h, 4, r); Render.Box(y, w, h, 4, r);
            Par.Rows(0, h, (a, b) => { for (long i = (long)a * w; i < (long)b * w; i++) for (int c = 0; c < 4; c++) { long j = i * 4 + c; t[j] = C(x[j] * g[i] + y[j]); } }); Pool.Put(g, m, v, x, y);
        }
        static float[][] Map(int kind)
        {
            string s = new[] { "000000 FFFFFF", "2B1055 D53369 FF9A44 FFF1C9", "03045E 0077B6 48CAE4 F0FBFF", "0B2B1A 2D6A4F 95D5B2 FBFFF1", "0A0000 A00000 FF6A00 FFE808 FFFFFF", "1A0933 6A1B9A F9A825 FFF8E1", "000033 5B00A0 E0004F FF9A00 FFFF66 FFFFFF", "7A00FF 0060FF 00D0C0 40D000 FFE000 FF4000", "2A1A10 8A6A4A E8D8B8 FFF8E8", "0B0033 FF00A0 00F0FF FFFFFF" }[Math.Max(0, Math.Min(9, kind))];
            var p = s.Split(' ').Select(x => new[] { Convert.ToInt32(x.Substring(0, 2), 16) / 255f, Convert.ToInt32(x.Substring(2, 2), 16) / 255f, Convert.ToInt32(x.Substring(4, 2), 16) / 255f }).ToArray(); var t = new float[257][]; for (int i = 0; i <= 256; i++) { float z = i / 256f * (p.Length - 1); int a = Math.Min(p.Length - 2, (int)z); float f = z - a; t[i] = new[] { p[a][0] + (p[a + 1][0] - p[a][0]) * f, p[a][1] + (p[a + 1][1] - p[a][1]) * f, p[a][2] + (p[a + 1][2] - p[a][2]) * f }; } return t;
        }

        // c is the picture so far and stays as it is; t starts as a copy of it and becomes the result.
        public static bool Draw(State d, Adjust a, float[] c, float[] t, int l, Int32Rect o)
        {
            int w = o.Width, h = o.Height, step = 1 << l; double scale = 1.0 / step; float W = d.W, H = d.H; float amt = by.ContainsKey(a.Type) && by[a.Type].Set.Any(p => p.Key == "amount") ? (float)a["amount"] / 100 : 1; Func<string, float> V = k => (float)a[k]; Func<string, double> cx = k => a[k] / 100 * (k == "x" ? d.W : d.H); int seed = by.ContainsKey(a.Type) && by[a.Type].Set.Any(p => p.Key == "seed") ? (int)a["seed"] * 31 + 7 : 7;
            switch (a.Type)
            {
                // ---------- colour ----------
                case "levels":
                    {
                        float lo = V("black") / 255, hi = Math.Max(lo + 0.004f, V("white") / 255), g0 = 1 / Math.Max(0.05f, V("gamma")), ol = V("outblack") / 255, oh = V("outwhite") / 255; int ch = (int)a["channel"]; var m = new float[4097]; for (int i = 0; i <= 4096; i++) m[i] = ol + (oh - ol) * (float)Math.Pow(C((i / 4096f - lo) / (hi - lo)), g0);
                        Each(t, w, h, (x, y, r, g, b, v) => { v[0] = ch == 0 || ch == 1 ? m[(int)(C(r) * 4096 + 0.5f)] : r; v[1] = ch == 0 || ch == 2 ? m[(int)(C(g) * 4096 + 0.5f)] : g; v[2] = ch == 0 || ch == 3 ? m[(int)(C(b) * 4096 + 0.5f)] : b; return true; }); break;
                    }
                case "huesat": { float hu = V("hue"), sa = V("sat") / 100, li = V("light") / 100; bool one = a["tint"] >= 0.5; Each(t, w, h, (x, y, r, g, b, v) => { float q, s, z; Render.Hsl(r, g, b, out q, out s, out z); if (one) { q = (hu + 360) % 360; s = C(0.5f + sa * 0.5f); } else { q = (q + hu + 720) % 360; s = C(sa > 0 ? s * (1 + sa * 2) : s * (1 + sa)); } z = li > 0 ? z + (1 - z) * li : z * (1 + li); Render.Rgb(q, s, C(z), out v[0], out v[1], out v[2]); return true; }); break; }
                case "balance":
                    {
                        float[] s = { V("shadowRed"), V("shadowGreen"), V("shadowBlue") }, m = { V("midRed"), V("midGreen"), V("midBlue") }, z = { V("highRed"), V("highGreen"), V("highBlue") }; bool keep = a["keep"] >= 0.5;
                        Each(t, w, h, (x, y, r, g, b, v) => { float q = Lum(r, g, b), ks = Sm(1 - q * 2.2f), kh = Sm(q * 2.2f - 1.2f), km = 1 - Math.Abs(q * 2 - 1) * 0.8f; v[0] = r; v[1] = g; v[2] = b; for (int i = 0; i < 3; i++) v[i] = C(v[i] + (s[i] * ks + m[i] * km + z[i] * kh) * 0.0035f); if (keep) { float e = q - Lum(v[0], v[1], v[2]); v[0] += e; v[1] += e; v[2] += e; } return true; }); break;
                    }
                case "selective":
                    {
                        int k = (int)a["range"]; float cy = V("cyan") / 100, ma = V("magenta") / 100, ye = V("yellow") / 100, bl = V("black") / 100;
                        Each(t, w, h, (x, y, r, g, b, v) =>
                        {
                            float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), md = r + g + b - mx - mn, e = 0; switch (k) { case 0: e = r == mx ? mx - md : 0; break; case 1: e = b == mn ? md - mn : 0; break; case 2: e = g == mx ? mx - md : 0; break; case 3: e = r == mn ? md - mn : 0; break; case 4: e = b == mx ? mx - md : 0; break; case 5: e = g == mn ? md - mn : 0; break; case 6: e = C((mn - 0.5f) * 2); break; case 7: e = 1 - (Math.Abs(mx - 0.5f) + Math.Abs(mn - 0.5f)); break; default: e = C((0.5f - mx) * 2); break; }
                            if (e <= 0) return false; v[0] = r - ((cy + bl * (1 + cy)) * (1 - r) + (cy > 0 ? cy * 0.5f : 0) * r + (bl > 0 ? bl * 0.5f * r : 0)) * e; v[1] = g - ((ma + bl * (1 + ma)) * (1 - g) + (ma > 0 ? ma * 0.5f : 0) * g + (bl > 0 ? bl * 0.5f * g : 0)) * e; v[2] = b - ((ye + bl * (1 + ye)) * (1 - b) + (ye > 0 ? ye * 0.5f : 0) * b + (bl > 0 ? bl * 0.5f * b : 0)) * e; return true;
                        }); break;
                    }
                case "channels": { var m = new[] { "rr", "rg", "rb", "gr", "gg", "gb", "br", "bg", "bb" }.Select(k => V(k) / 100).ToArray(); bool mono = a["mono"] >= 0.5; Each(t, w, h, (x, y, r, g, b, v) => { v[0] = r * m[0] + g * m[1] + b * m[2]; if (mono) v[1] = v[2] = v[0]; else { v[1] = r * m[3] + g * m[4] + b * m[5]; v[2] = r * m[6] + g * m[7] + b * m[8]; } return true; }); break; }
                case "photofilter":
                    {
                        var f = new[] { 0xEC8A00, 0xEBB113, 0x006DFF, 0x00B5FF, 0xAC7A33, 0xEA1A1A, 0xF38417, 0xF9E31C, 0x19C919, 0x1DCBEA, 0x1D35EA, 0x9B1DEA, 0x00C2B1 }[(int)Math.Max(0, Math.Min(12, a["kind"]))]; float fr = (f >> 16) / 255f, fg = ((f >> 8) & 255) / 255f, fb = (f & 255) / 255f; bool keep = a["keep"] >= 0.5;
                        Each(t, w, h, (x, y, r, g, b, v) => { v[0] = r + (r * fr - r) * amt; v[1] = g + (g * fg - g) * amt; v[2] = b + (b * fb - b) * amt; if (keep) { float q = Lum(v[0], v[1], v[2]), e = q > 0.001f ? Lum(r, g, b) / q : 1; v[0] *= e; v[1] *= e; v[2] *= e; } return true; }); break;
                    }
                case "gradmap": { var m = Map((int)a["kind"]); bool back = a["reverse"] >= 0.5; Each(t, w, h, (x, y, r, g, b, v) => { int q = (int)(C(Lum(r, g, b)) * 256); var z = m[back ? 256 - q : q]; v[0] = r + (z[0] - r) * amt; v[1] = g + (z[1] - g) * amt; v[2] = b + (z[2] - b) * amt; return true; }); break; }
                case "bwmix":
                    {
                        float[] m = { V("red"), V("yellow"), V("green"), V("cyan"), V("blue"), V("magenta") }; for (int i = 0; i < 6; i++) m[i] /= 100;
                        Each(t, w, h, (x, y, r, g, b, v) => { float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), md = r + g + b - mx - mn; int p = r == mx ? 0 : g == mx ? 2 : 4, s = b == mn ? 1 : r == mn ? 3 : 5; v[0] = v[1] = v[2] = C(mn + (mx - md) * m[p] + (md - mn) * m[s]); return true; }); break;
                    }
                case "keepcolour": { float hu = V("hue"), wd = V("width"), so = Math.Max(1, V("soft")); Each(t, w, h, (x, y, r, g, b, v) => { float q, s, z; Render.Hsl(r, g, b, out q, out s, out z); float k = s < 0.02f ? 0 : 1 - Sm((HueGap(q, hu) - wd) / so), m = Lum(r, g, b); v[0] = m + (r - m) * k; v[1] = m + (g - m) * k; v[2] = m + (b - m) * k; return true; }); break; }
                case "swapcolour": { float hu = V("hue"), to = V("to"), wd = V("width"), sa = V("sat") / 100, li = V("light") / 100; Each(t, w, h, (x, y, r, g, b, v) => { float q, s, z; Render.Hsl(r, g, b, out q, out s, out z); float k = Math.Min(1, s * 6) * (1 - Sm((HueGap(q, hu) - wd * 0.7f) / (wd * 0.6f + 1))); if (k <= 0) return false; Render.Rgb((q + to - hu + 720) % 360, C(s * (1 + sa)), C(li > 0 ? z + (1 - z) * li : z * (1 + li)), out v[0], out v[1], out v[2]); v[0] = r + (v[0] - r) * k; v[1] = g + (v[1] - g) * k; v[2] = b + (v[2] - b) * k; return true; }); break; }
                case "clearcolour":
                    {
                        float hu = V("hue"), wd = V("width"), so = Math.Max(1, V("soft")), gr = V("grey") / 100; bool spill = a["spill"] >= 0.5;
                        Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4; i < (long)y1 * w * 4; i += 4) { float al = t[i + 3]; if (al <= 0) continue; float r = t[i] / al, g = t[i + 1] / al, b = t[i + 2] / al, q, s, z; Render.Hsl(r, g, b, out q, out s, out z); float mx = Math.Max(r, Math.Max(g, b)), ch = mx - Math.Min(r, Math.Min(g, b)); float k = (1 - Sm((HueGap(q, hu) - wd) / so)) * C((ch - 0.06f) * (3 + 9 * gr) + gr * 0.2f); if (gr > 0 && ch < 0.06f) k = Math.Max(k, gr); if (k <= 0) continue; if (spill) { float m = Lum(r, g, b); r += (m - r) * k; g += (m - g) * k; b += (m - b) * k; } al *= 1 - k; t[i] = C(r) * al; t[i + 1] = C(g) * al; t[i + 2] = C(b) * al; t[i + 3] = al; } }); break;
                    }
                case "solarize": { float k = V("level") / 100; Each(t, w, h, (x, y, r, g, b, v) => { v[0] = r > k ? 1 - r : r; v[1] = g > k ? 1 - g : g; v[2] = b > k ? 1 - b : b; return true; }); break; }
                case "warmcool": Each(t, w, h, (x, y, r, g, b, v) => { float m = Lum(r, g, b); v[0] = r + (Blends.One(8, r, m) - r) * amt; v[1] = g + (Blends.One(8, g, m) - g) * amt; v[2] = b + (Blends.One(8, b, m) - b) * amt; return true; }); break;

                // ---------- blur and sharpen ----------
                case "unsharp": { Render.Gauss(t, w, h, 4, Math.Max(0.3, a["radius"] * Math.Max(scale, 0.35))); float th = V("threshold") / 255; Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4; i < (long)y1 * w * 4; i++) { if ((i & 3) == 3) { t[i] = c[i]; continue; } float e = c[i] - t[i]; t[i] = Math.Abs(e) < th ? c[i] : Math.Max(0, Math.Min(c[i | 3], c[i] + e * amt)); } }); break; }
                case "highpass": { Render.Gauss(t, w, h, 4, Math.Max(0.3, a["radius"] * scale)); Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4; i < (long)y1 * w * 4; i++) { if ((i & 3) == 3) t[i] = c[i]; else t[i] = Math.Max(0, Math.Min(c[i | 3], 0.5f * c[i | 3] + c[i] - t[i])); } }); break; }
                case "surface": { int r = Math.Max(1, (int)Math.Round(a["size"] * scale)); float e = V("edges") / 200; Smooth(t, w, h, r, e * e); break; }
                case "lensblur":
                    {
                        double rad = a["size"] * scale; if (rad < 0.6) break; int side = (int)a["shape"] == 1 ? 6 : (int)a["shape"] == 2 ? 5 : 0; float shine = V("shine") / 100 * 12; var sx = new List<int>(); var sy = new List<int>(); int R = (int)Math.Ceiling(rad), gap = Math.Max(1, (int)Math.Ceiling(rad / 9)); for (int y = -R; y <= R; y += gap) for (int x = -R; x <= R; x += gap) { double q = Math.Sqrt(x * x + y * y), lim = rad; if (side > 0) { double an = Math.Atan2(y, x) + Math.PI, sec = 2 * Math.PI / side; an = an % sec - sec / 2; lim = rad * Math.Cos(sec / 2) / Math.Cos(an); } if (q <= lim + 0.2) { sx.Add(x); sy.Add(y); } } int n = sx.Count; var ax = sx.ToArray(); var ay = sy.ToArray();
                        var we = Pool.Get((long)w * h); Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w; i < (long)y1 * w; i++) { float m = Lum(c[i * 4], c[i * 4 + 1], c[i * 4 + 2]); m = C((m - 0.6f) * 2.5f); we[i] = 1 + shine * m * m; } });
                        Par.Rows(0, h, (y0, y1) => { fixed (float* s0 = c, d0 = t, k0 = we) for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float r = 0, g = 0, b = 0, al = 0, su = 0; for (int i = 0; i < n; i++) { int xx = x + ax[i], yy = y + ay[i]; xx = xx < 0 ? 0 : xx >= w ? w - 1 : xx; yy = yy < 0 ? 0 : yy >= h ? h - 1 : yy; long j = (long)yy * w + xx; float k = k0[j]; float* s = s0 + j * 4; r += s[0] * k; g += s[1] * k; b += s[2] * k; al += s[3]; su += k; } float* q = d0 + ((long)y * w + x) * 4; float na = al / n; su = 1 / su; q[0] = Math.Min(na, r * su); q[1] = Math.Min(na, g * su); q[2] = Math.Min(na, b * su); q[3] = na; } }); Pool.Put(we); break;
                    }
                case "zoomblur":
                case "spin":
                    {
                        bool spin = a.Type == "spin"; double x0 = cx("x") * scale - o.X, y0c = cx("y") * scale - o.Y, clear = a["clear"] / 100 * Math.Min(W, H) / 2 * scale, far = Math.Sqrt(W * W + H * H) / 2 * scale, str = spin ? a["amount"] * Math.PI / 180 : a["amount"] / 100 * 0.5;
                        Par.Rows(0, h, (ya, yb) => { float* q = stackalloc float[4]; fixed (float* s0 = c, d0 = t) for (int y = ya; y < yb; y++) for (int x = 0; x < w; x++) { double dx = x - x0, dy = y - y0c, dist = Math.Sqrt(dx * dx + dy * dy), k = Sm((float)((dist - clear) / (clear * 0.6 + far * 0.1 + 1))), len = dist * str * k; int n = (int)Math.Max(1, Math.Min(64, len / 1.2)); float r = 0, g = 0, b = 0, al = 0; for (int i = 0; i <= n; i++) { double z = ((double)i / n - 0.5) * str * k, u, v; if (spin) { double cs = Math.Cos(z), sn = Math.Sin(z); u = x0 + dx * cs - dy * sn; v = y0c + dx * sn + dy * cs; } else { u = x0 + dx * (1 + z); v = y0c + dy * (1 + z); } Get(s0, w, h, u, v, q); r += q[0]; g += q[1]; b += q[2]; al += q[3]; } float m = 1f / (n + 1); float* p = d0 + ((long)y * w + x) * 4; p[0] = r * m; p[1] = g * m; p[2] = b * m; p[3] = al * m; } }); break;
                    }
                case "iris":
                    {
                        Render.Gauss(t, w, h, 4, a["size"] * scale / 2); double x0 = cx("x"), y0c = cx("y"), rx = Math.Max(1, a["width"] / 200 * W), ry = Math.Max(1, a["height"] / 200 * H), so = Math.Max(0.05, a["soft"] / 100);
                        Par.Rows(0, h, (ya, yb) => { for (int y = ya; y < yb; y++) for (int x = 0; x < w; x++) { double dx = ((x + o.X + 0.5) * step - x0) / rx, dy = ((y + o.Y + 0.5) * step - y0c) / ry; float k = Sm((float)((Math.Sqrt(dx * dx + dy * dy) - 1) / so)); long i = ((long)y * w + x) * 4; for (int z = 0; z < 4; z++) t[i + z] = c[i + z] + (t[i + z] - c[i + z]) * k; } }); break;
                    }

                // ---------- bend and shape ----------
                case "lens":
                    {
                        double k1 = a["bend"] / 100 * 0.35, zm = 100 / a["zoom"], tx = a["turny"] / 100 * 0.4, ty = a["turnx"] / 100 * 0.4, fr = a["fringe"] / 100 * 0.006, hx = W / 2, hy = H / 2, rr = 1 / (hx * hx + hy * hy), vg = a["vignette"] / 100;
                        Func<double, Move> way = extra => (double x, double y, ref double u, ref double v) => { double dx = (x - hx) * zm, dy = (y - hy) * zm, z = 1 + tx * dx / hx + ty * dy / hy; if (z < 0.05) z = 0.05; dx /= z; dy /= z; double r2 = (dx * dx + dy * dy) * rr, f = (1 + k1 * r2) * (1 + extra * r2); u = hx + dx * f; v = hy + dy * f; return true; };
                        Bend(c, t, w, h, o, step, way(0), true); if (fr != 0) { var e = Pool.Get((long)w * h * 4); for (int ch = 0; ch < 3; ch += 2) { Bend(c, e, w, h, o, step, way(ch == 0 ? fr : -fr), true); int z = ch; Par.Rows(0, h, (ya, yb) => { for (long i = (long)ya * w; i < (long)yb * w; i++) t[i * 4 + z] = Math.Min(t[i * 4 + 3], e[i * 4 + z]); }); } Pool.Put(e); }
                        if (vg != 0) Par.Rows(0, h, (ya, yb) => { for (int y = ya; y < yb; y++) for (int x = 0; x < w; x++) { double dx = (x + o.X + 0.5) * step - hx, dy = (y + o.Y + 0.5) * step - hy, r2 = (dx * dx + dy * dy) * rr; float k = (float)(1 + vg * r2 * (0.4 + r2 * 0.6)); long i = ((long)y * w + x) * 4; for (int z = 0; z < 3; z++) t[i + z] = Math.Max(0, Math.Min(t[i + 3], t[i + z] * k)); } }); break;
                    }
                case "swirl": { double x0 = cx("x"), y0 = cx("y"), R = a["size"] / 200 * Math.Max(W, H), an = a["angle"] * Math.PI / 180; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { double dx = x - x0, dy = y - y0, q = Math.Sqrt(dx * dx + dy * dy); if (q >= R) return false; double k = 1 - q / R, z = -an * k * k, cs = Math.Cos(z), sn = Math.Sin(z); u = x0 + dx * cs - dy * sn; v = y0 + dx * sn + dy * cs; return true; }); break; }
                case "bulge": { double x0 = cx("x"), y0 = cx("y"), R = a["size"] / 200 * Math.Max(W, H), am = a["amount"] / 100; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { double dx = x - x0, dy = y - y0, q = Math.Sqrt(dx * dx + dy * dy) / R; if (q >= 1) return false; double k = 1 - q * q, f = am > 0 ? 1 - am * 0.75 * k * k : 1 - am * 1.6 * k * k * (1 - q * 0.4); u = x0 + dx * f; v = y0 + dy * f; return true; }); break; }
                case "sphere": { double x0 = cx("x"), y0 = cx("y"), R = a["size"] / 200 * Math.Min(W, H) * 1.2, am = a["amount"] / 100; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { double dx = x - x0, dy = y - y0, q = Math.Sqrt(dx * dx + dy * dy) / R; if (q >= 1 || q < 1e-6) return q < 1; double f = Math.Asin(q) / (Math.PI / 2) / q; f = 1 + (f - 1) * am; u = x0 + dx * f; v = y0 + dy * f; return true; }); Par.Rows(0, h, (ya, yb) => { for (int y = ya; y < yb; y++) for (int x = 0; x < w; x++) { double dx = ((x + o.X + 0.5) * step - x0) / R, dy = ((y + o.Y + 0.5) * step - y0) / R, q = dx * dx + dy * dy; if (q >= 1) continue; double z = Math.Sqrt(1 - q), li = Math.Max(0, -dx * 0.45 - dy * 0.55 + z * 0.7), sh = Math.Pow(li, 40) * 0.7 * am; float k = (float)(1 - am * 0.35 * q * q); long i = ((long)y * w + x) * 4; for (int j = 0; j < 3; j++) t[i + j] = Math.Min(t[i + 3], t[i + j] * k + (float)sh * t[i + 3]); } }); break; }
                case "wave": { double hi = a["height"], le = a["length"], ph = a["shift"] * Math.PI / 180; int way = (int)a["way"]; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { if (way != 1) u = x + hi * Math.Sin(y * 2 * Math.PI / le + ph); if (way != 0) v = y + hi * Math.Sin(x * 2 * Math.PI / le + ph); return true; }); break; }
                case "ripple": { double x0 = cx("x"), y0 = cx("y"), R = Math.Max(W, H) / 2, n = a["rings"], am = a["amount"] / 100 * R / Math.Max(2, n) * 0.7; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { double dx = x - x0, dy = y - y0, q = Math.Sqrt(dx * dx + dy * dy); if (q < 0.01) return false; double e = am * Math.Sin(q / R * n * 2 * Math.PI) * Math.Max(0, 1 - q / (R * 1.5)); u = x + dx / q * e; v = y + dy / q * e; return true; }); break; }
                case "glass": { double am = a["size"], gz = Math.Max(1, a["grain"]); Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { u = x + (Soft(x / gz, y / gz, 3) - 0.5) * 2 * am; v = y + (Soft(x / gz, y / gz, 4) - 0.5) * 2 * am; return true; }); break; }
                case "polar":
                    {
                        double tn = a["turn"] * Math.PI / 180, R = Math.Min(W, H) / 2; bool inv = a["flip"] >= 0.5, ring = (int)a["way"] == 0, clear = true;
                        Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { if (ring) { double dx = x - W / 2, dy = y - H / 2, q = Math.Sqrt(dx * dx + dy * dy) / R, an = (Math.Atan2(dx, -dy) + tn + 4 * Math.PI) % (2 * Math.PI); q = Math.Min(1.45, q); u = an / (2 * Math.PI) * W; v = inv ? q * H : (1 - q) * H; if (v < 0) v = 0; if (v > H - 1) v = H - 1; return true; } double z = x / W * 2 * Math.PI + tn, p = (inv ? y / H : 1 - y / H) * R; u = W / 2 + Math.Sin(z) * p; v = H / 2 - Math.Cos(z) * p; return true; }, clear); break;
                    }
                case "kaleido": { double x0 = cx("x"), y0 = cx("y"), sec = Math.PI / Math.Max(1, Math.Round(a["parts"])), tn = a["turn"] * Math.PI / 180; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { double dx = x - x0, dy = y - y0, q = Math.Sqrt(dx * dx + dy * dy), an = Math.Atan2(dy, dx) + 4 * Math.PI; an %= 2 * sec; if (an > sec) an = 2 * sec - an; an += tn; u = x0 + Math.Cos(an) * q; v = y0 + Math.Sin(an) * q; u = Fold(u, W); v = Fold(v, H); return true; }); break; }
                case "mirrorhalf": { int k = (int)a["way"]; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { if (k == 0 && x > W / 2 || k == 1 && x < W / 2) u = W - x; else if (k == 2 && y > H / 2 || k == 3 && y < H / 2) v = H - y; else return false; return true; }); break; }
                case "offset": { double dx = a["x"] / 100 * W, dy = a["y"] / 100 * H; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { u = ((x - dx) % W + W) % W; v = ((y - dy) % H + H) % H; return true; }); break; }
                case "tiles": { double n = Math.Max(1, Math.Round(a["across"])); bool mi = a["mirror"] >= 0.5; Bend(c, t, w, h, o, step, (double x, double y, ref double u, ref double v) => { double p = x * n, q = y * n; int i = (int)(p / W), j = (int)(q / H); u = p - i * W; v = q - j * H; if (mi) { if ((i & 1) == 1) u = W - u; if ((j & 1) == 1) v = H - v; } return true; }); break; }

                // ---------- art ----------
                case "oil":
                    {
                        int r = Math.Max(1, (int)Math.Round(a["size"] * scale)), n = Math.Max(3, (int)a["levels"]); int gap = r > 6 ? 2 : 1; var g = Grey(c, w, h);
                        Par.Rows(0, h, (y0, y1) => { var cnt = new int[n + 1]; var su = new float[(n + 1) * 4]; fixed (float* s0 = c, d0 = t, g0 = g, u = su) for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { Array.Clear(cnt, 0, n + 1); Array.Clear(su, 0, su.Length); for (int dy = -r; dy <= r; dy += gap) { int yy = y + dy; if (yy < 0 || yy >= h) continue; int lim = r * r - dy * dy; for (int dx = -r; dx <= r; dx += gap) { if (dx * dx > lim) continue; int xx = x + dx; if (xx < 0 || xx >= w) continue; long i = (long)yy * w + xx; int b = (int)(C(g0[i]) * n); cnt[b]++; float* s = s0 + i * 4; float* q = u + b * 4; q[0] += s[0]; q[1] += s[1]; q[2] += s[2]; q[3] += s[3]; } } int best = 0; for (int b = 1; b <= n; b++) if (cnt[b] > cnt[best]) best = b; float k = 1f / Math.Max(1, cnt[best]); float* z = d0 + ((long)y * w + x) * 4; for (int j = 0; j < 4; j++) z[j] = su[best * 4 + j] * k; } });
                        float sh = V("shine") / 100; if (sh > 0) { Pool.Put(g); g = Grey(t, w, h); Render.Gauss(g, w, h, 1, 0.8); var gg = g; Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float e = (gg[Math.Min(h - 1, y + 1) * w + Math.Min(w - 1, x + 1)] - gg[Math.Max(0, y - 1) * w + Math.Max(0, x - 1)]) * -1.6f * sh; long i = ((long)y * w + x) * 4; for (int j = 0; j < 3; j++) t[i + j] = Math.Max(0, Math.Min(t[i + 3], t[i + j] + e * t[i + 3])); } }); } Pool.Put(g); break;
                    }
                case "pencil": { var g = Grey(c, w, h); var b = Pool.Get((long)w * h); Par.Rows(0, h, (y0, y1) => { for (int i = y0 * w; i < y1 * w; i++) b[i] = 1 - g[i]; }); Render.Gauss(b, w, h, 1, Math.Max(0.4, a["size"] * scale / 2)); float dk = V("dark") / 100, co = V("colour") / 100; Each(t, w, h, (x, y, r, gr, bl, v) => { int i = y * w + x; float m = 1 - b[i] < 0.002f ? 1 : C(g[i] / (1 - b[i])); m = (float)Math.Pow(m, dk * 2.2); v[0] = m * (1 - co + co * r) + 0; v[1] = m * (1 - co + co * gr); v[2] = m * (1 - co + co * bl); return true; }); Pool.Put(g, b); break; }
                case "cartoon":
                    {
                        int r = Math.Max(1, (int)Math.Round(a["smooth"] * scale)); Smooth(t, w, h, r, 0.004f); Smooth(t, w, h, r, 0.004f); var g = Grey(t, w, h); Render.Gauss(g, w, h, 1, 0.8); float n = (float)Math.Round(a["levels"]), li = V("lines") / 100;
                        Each(t, w, h, (x, y, q, gr, b, v) => { float hu, s, z; Render.Hsl(q, gr, b, out hu, out s, out z); float zz = z * n, fl = (float)Math.Floor(zz), fr = zz - fl; z = (fl + Sm((fr - 0.35f) / 0.3f)) / n; Render.Rgb(hu, C(s * 1.25f), C(z), out v[0], out v[1], out v[2]); if (li > 0) { int xa = Math.Max(0, x - 1), xb = Math.Min(w - 1, x + 1), ya = Math.Max(0, y - 1), yb = Math.Min(h - 1, y + 1); float gx = g[y * w + xb] - g[y * w + xa], gy = g[yb * w + x] - g[ya * w + x], e = 1 - li * Sm((float)Math.Sqrt(gx * gx + gy * gy) * 9 - 0.35f); v[0] *= e; v[1] *= e; v[2] *= e; } return true; }); Pool.Put(g); break;
                    }
                case "watercolour":
                    {
                        int r = Math.Max(1, (int)Math.Round(a["size"] * scale)); Smooth(t, w, h, r, 0.006f); Smooth(t, w, h, Math.Max(1, r / 2), 0.006f); var g = Grey(t, w, h); Render.Gauss(g, w, h, 1, 1); float pp = V("paper") / 100;
                        Each(t, w, h, (x, y, q, gr, b, v) => { int xa = Math.Max(0, x - 1), xb = Math.Min(w - 1, x + 1), ya = Math.Max(0, y - 1), yb = Math.Min(h - 1, y + 1); float gx = g[y * w + xb] - g[y * w + xa], gy = g[yb * w + x] - g[ya * w + x], e = C((float)Math.Sqrt(gx * gx + gy * gy) * 4) * 0.35f; double X = (x + o.X) * step, Y = (y + o.Y) * step; float wash = (Cloud(X / 160, Y / 160, 5, 160 * scale) - 0.5f) * 0.22f, pa = (Soft(X / 3, Y / 3, 9) - 0.5f) * 0.18f * pp * (float)Math.Min(1, scale * 1.5); float li = 0.1f; v[0] = q + (1 - q) * li - e * q + wash + pa; v[1] = gr + (1 - gr) * li - e * gr + wash + pa; v[2] = b + (1 - b) * li - e * b + wash + pa; return true; }); Pool.Put(g); break;
                    }
                case "halftone":
                    {
                        double z = Math.Max(2, a["size"]), base0 = a["angle"] * Math.PI / 180; bool colour = (int)a["kind"] == 1; float soft = (float)Math.Max(0.08, 1.2 / (z * scale)); Func<double, double, double, float, float> dot = (X, Y, an, ink) => { double u = (X * Math.Cos(an) + Y * Math.Sin(an)) / z, v = (-X * Math.Sin(an) + Y * Math.Cos(an)) / z; u -= Math.Floor(u) + 0.5; v -= Math.Floor(v) + 0.5; float q = (float)Math.Sqrt(u * u + v * v), r = (float)Math.Sqrt(ink) * 0.72f; return C((r - q) / soft + 0.5f) * (ink > 0.01f ? 1 : 0); };
                        Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X + 0.5) * step, Y = (y + o.Y + 0.5) * step; if (!colour) { v[0] = v[1] = v[2] = 1 - dot(X, Y, base0, 1 - Lum(r, g, b)); return true; } float k = 1 - Math.Max(r, Math.Max(g, b)), dk = 1 - dot(X, Y, base0, k); v[0] = (1 - dot(X, Y, base0 + 0.52, 1 - r - k)) * dk; v[1] = (1 - dot(X, Y, base0 + 1.05, 1 - g - k)) * dk; v[2] = (1 - dot(X, Y, base0 + 1.57, 1 - b - k)) * dk; return true; }); break;
                    }
                case "crystal":
                case "points":
                    {
                        double z = Math.Max(2, a["size"]); bool pt = a.Type == "points"; int back = pt ? (int)a["back"] : 0; float li = pt ? 0 : V("lines") / 100;
                        Par.Rows(0, h, (y0, y1) => { float* q = stackalloc float[4]; fixed (float* s0 = c, d0 = t) for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { double X = (x + o.X + 0.5) * step, Y = (y + o.Y + 0.5) * step; int gx = (int)Math.Floor(X / z), gy = (int)Math.Floor(Y / z); double d1 = 1e18, d2 = 1e18, px = 0, py = 0; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { double u = (gx + i + 0.12 + 0.76 * Hash(gx + i, gy + j, 1)) * z, v = (gy + j + 0.12 + 0.76 * Hash(gx + i, gy + j, 2)) * z, e = (u - X) * (u - X) + (v - Y) * (v - Y); if (e < d1) { d2 = d1; d1 = e; px = u; py = v; } else if (e < d2) d2 = e; } float* p = d0 + ((long)y * w + x) * 4; double sx = px * scale - o.X - 0.5, sy = py * scale - o.Y - 0.5; Get(s0, w, h, sx, sy, q); if (pt) { double rr = z * 0.62; float k = C((float)((rr - Math.Sqrt(d1)) * scale + 0.5)); float al = p[3]; float bk = back == 0 ? al : 0; for (int j = 0; j < 3; j++) { float b0 = back == 2 ? p[j] : bk; p[j] = b0 + (q[j] - b0) * k; } } else { float k = li == 0 ? 1 : 1 - li * C((float)(1.6 - (Math.Sqrt(d2) - Math.Sqrt(d1)) * scale)); p[0] = q[0] * k; p[1] = q[1] * k; p[2] = q[2] * k; p[3] = q[3]; } } }); break;
                    }
                case "hatch": { double z = Math.Max(2, a["size"]); float dk = V("dark") / 100, so = (float)Math.Max(0.12, 1.0 / (z * scale)); Func<double, float> ln = q => { q -= Math.Floor(q); return C((float)(0.2 - Math.Abs(q - 0.5)) / so + 0.5f); }; Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X) * step, Y = (y + o.Y) * step, wob = (Soft(X / 40, Y / 40, 3) - 0.5) * 0.7; float m = Lum(r, g, b), e = 0; if (m < 0.78f) e = Math.Max(e, ln((X + Y) / z / 1.414 + wob)); if (m < 0.55f) e = Math.Max(e, ln((X - Y) / z / 1.414 + wob)); if (m < 0.35f) e = Math.Max(e, ln(Y / z + wob)); if (m < 0.18f) e = Math.Max(e, ln(X / z + wob)); v[0] = v[1] = v[2] = 1 - e * (0.35f + 0.65f * dk); return true; }); break; }
                case "neon": { var g = Grey(c, w, h); Render.Gauss(g, w, h, 1, Math.Max(0.6, a["width"] * scale / 2)); float bk = V("back") / 100; double wd = Math.Max(1, a["width"] * scale); Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { int xa = Math.Max(0, x - 1), xb = Math.Min(w - 1, x + 1), ya = Math.Max(0, y - 1), yb = Math.Min(h - 1, y + 1); float gx = g[y * w + xb] - g[y * w + xa], gy = g[yb * w + x] - g[ya * w + x], e = (float)(Math.Sqrt(gx * gx + gy * gy) * 6 * wd * 0.6); long i = ((long)y * w + x) * 4; float al = c[i + 3]; if (al <= 0) continue; float mx = Math.Max(0.02f, Math.Max(c[i], Math.Max(c[i + 1], c[i + 2]))); for (int j = 0; j < 3; j++) t[i + j] = Math.Min(al, c[i + j] / mx * e * al * amt); } }); var gl = Pool.Get((long)w * h * 4); Array.Copy(t, gl, w * h * 4); Render.Gauss(gl, w, h, 4, a["width"] * scale); Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4; i < (long)y1 * w * 4; i++) if ((i & 3) != 3) t[i] = Math.Min(c[i | 3], t[i] + gl[i] * 0.8f + c[i] * bk); }); Pool.Put(g, gl); break; }
                case "stamp": { var g = Grey(c, w, h); Render.Gauss(g, w, h, 1, a["smooth"] * scale / 2); float k = V("level") / 100, r1, g1, b1; Render.Rgb(V("hue") % 360, V("sat") / 100, V("sat") > 0 ? 0.35f : 0.04f, out r1, out g1, out b1); Each(t, w, h, (x, y, r, gr, b, v) => { float m = C((g[y * w + x] - k) * 24 + 0.5f); v[0] = r1 + (1 - r1) * m; v[1] = g1 + (1 - g1) * m; v[2] = b1 + (1 - b1) * m; return true; }); Pool.Put(g); break; }
                case "glitch":
                case "screen":
                    {
                        bool gl = a.Type == "glitch"; double sh = a["shift"]; float te = gl ? V("tears") / 100 : 0; double lh = gl ? Math.Max(4, H / 60) : 1; float li = gl ? 0 : amt; double per = gl ? 1 : a["lines"];
                        Par.Rows(0, h, (y0, y1) => { float* q = stackalloc float[4]; fixed (float* s0 = c, d0 = t) for (int y = y0; y < y1; y++) { double Y = (y + o.Y + 0.5) * step; int band = (int)(Y / lh), big = band / 3; double mv = gl && Hash(band, big, seed) < te * 0.6 ? (Hash(band, 5, seed + 1) - 0.5) * sh * 9 : 0; float dark = li == 0 ? 1 : 1 - li * (0.5f + 0.5f * (float)Math.Cos(Y / per * 2 * Math.PI)) * (float)Math.Min(1, per * scale / 2); for (int x = 0; x < w; x++) { float* p = d0 + ((long)y * w + x) * 4; double e = sh * scale, m = mv * scale; Get(s0, w, h, x + m, y, q); float g = q[1], al = q[3]; Get(s0, w, h, x + m - e, y, q); float r = q[0]; Get(s0, w, h, x + m + e, y, q); p[0] = Math.Min(al, r) * dark; p[1] = g * dark; p[2] = Math.Min(al, q[2]) * dark; p[3] = al; } } }); break;
                    }

                // ---------- light and texture ----------
                case "flare":
                    {
                        double x0 = cx("x"), y0 = cx("y"), z = a["size"] / 100 * Math.Min(W, H) * 0.5; float hr, hg, hb; Render.Rgb(V("hue") % 360, 1, 0.62f, out hr, out hg, out hb); double vx = W / 2 - x0, vy = H / 2 - y0; double[] at = { 0.45, 0.75, 1.25, 1.55, 1.95 }, sz = { 0.10, 0.22, 0.13, 0.34, 0.2 }; float[] col = { 0.4f, 0.9f, 0.6f, 0.3f, 0.6f, 1f, 0.5f, 1f, 0.6f, 1f, 0.6f, 0.4f, 0.6f, 0.5f, 1f };
                        Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X + 0.5) * step, Y = (y + o.Y + 0.5) * step, dx = X - x0, dy = Y - y0, q = Math.Sqrt(dx * dx + dy * dy) / z, an = Math.Atan2(dy, dx); double core = Math.Exp(-q * q * 28) * 1.6, halo = Math.Exp(-q * 3.2) * 0.75, star = Math.Pow(Math.Abs(Math.Cos(an * 3 + 0.4)), 60) * Math.Exp(-q * 2.2) * 0.7 + Math.Pow(Math.Abs(Math.Cos(an * 4 + 1.1)), 90) * Math.Exp(-q * 3) * 0.4, ring = Math.Exp(-Math.Pow((q - 0.95) * 16, 2)) * 0.12, streak = Math.Exp(-Math.Pow(dy / z * 26, 2)) * Math.Exp(-Math.Abs(dx) / z * 1.1) * 0.35; float cr = (float)(core + (halo + star + ring) * hr + streak * 0.7), cg = (float)(core + (halo + star + ring) * hg + streak * 0.8), cb = (float)(core + (halo + star + ring) * hb + streak); for (int i = 0; i < 5; i++) { double ex = X - (x0 + vx * at[i]), ey = Y - (y0 + vy * at[i]), e = Math.Sqrt(ex * ex + ey * ey) / (z * sz[i]); if (e < 1.2) { float k = C((float)((1.05 - e) * 8)) * (0.05f + 0.07f * (float)(e * e)); cr += k * col[i * 3]; cg += k * col[i * 3 + 1]; cb += k * col[i * 3 + 2]; } } v[0] = 1 - (1 - r) * (1 - C(cr * amt)); v[1] = 1 - (1 - g) * (1 - C(cg * amt)); v[2] = 1 - (1 - b) * (1 - C(cb * amt)); return true; }); break;
                    }
                case "rays":
                    {
                        double x0 = cx("x") * scale - o.X, y0 = cx("y") * scale - o.Y, len = a["length"] / 100; float lv = V("level") / 100; var g = Pool.Get((long)w * h); Par.Rows(0, h, (ya, yb) => { for (int i = ya * w; i < yb * w; i++) { long j = (long)i * 4; g[i] = Math.Max(0, Lum(c[j], c[j + 1], c[j + 2]) - lv) / Math.Max(0.05f, 1 - lv); } }); Render.Gauss(g, w, h, 1, Math.Max(1, Math.Min(W, H) / 300 * scale));
                        const int n = 48; var ray = Pool.Get((long)w * h); Par.Rows(0, h, (ya, yb) => { for (int y = ya; y < yb; y++) for (int x = 0; x < w; x++) { float s = 0, m = 1, all = 0; double jit = Hash(x, y, 3); for (int i = 0; i < n; i++) { double k = 1 - (i + jit) / n * len; int xx = (int)(x0 + (x - x0) * k), yy = (int)(y0 + (y - y0) * k); if (xx >= 0 && yy >= 0 && xx < w && yy < h) s += g[yy * w + xx] * m; all += m; m *= 0.965f; } ray[y * w + x] = s / all; } }); Render.Gauss(ray, w, h, 1, 1.2);
                        Each(t, w, h, (x, y, r, gr, b, v) => { float k = C(ray[y * w + x] * amt * 1.6f); v[0] = 1 - (1 - r) * (1 - k); v[1] = 1 - (1 - gr) * (1 - k * 0.94f); v[2] = 1 - (1 - b) * (1 - k * 0.8f); return true; }); Pool.Put(g, ray); break;
                    }
                case "spot": { double x0 = cx("x"), y0 = cx("y"), rx = Math.Max(1, a["width"] / 200 * W), ry = Math.Max(1, a["height"] / 200 * H), so = a["soft"] / 100; float dk = V("dark") / 100; Each(t, w, h, (x, y, r, g, b, v) => { double dx = ((x + o.X + 0.5) * step - x0) / rx, dy = ((y + o.Y + 0.5) * step - y0) / ry; float k = 1 - Sm((float)((Math.Sqrt(dx * dx + dy * dy) - (1 - so)) / Math.Max(0.05, so * 1.4))), m = (1 - dk) + (dk + amt) * k; v[0] = r * m; v[1] = g * m; v[2] = b * m; return true; }); break; }
                case "leak": { int side = (int)a["side"]; float r1, g1, b1, r2, g2, b2; Render.Rgb(V("hue") % 360, 1, 0.55f, out r1, out g1, out b1); Render.Rgb((V("hue") + 28) % 360, 1, 0.66f, out r2, out g2, out b2); double big = Math.Max(W, H); Each(t, w, h, (x, y, r, g, b, v) => { double u = (x + o.X + 0.5) * step / W, q = (y + o.Y + 0.5) * step / H, e = side == 0 ? u : side == 1 ? 1 - u : side == 2 ? q : side == 3 ? 1 - q : (u + q) * 0.75; double n = Cloud((x + o.X) * step / big * 2.2, (y + o.Y) * step / big * 2.2, seed, big * scale / 2.2); float k = Sm((float)(1.05 - e * 2.1 + (n - 0.5) * 1.5)) * amt, f = Sm((float)(1 - e * 3)); float lr = r1 + (r2 - r1) * f, lg = g1 + (g2 - g1) * f, lb = b1 + (b2 - b1) * f; v[0] = 1 - (1 - r) * (1 - lr * k); v[1] = 1 - (1 - g) * (1 - lg * k); v[2] = 1 - (1 - b) * (1 - lb * k); return true; }); break; }
                case "fog": { double z = a["size"]; float bt = V("bottom") / 100; Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X + 0.5) * step, Y = (y + o.Y + 0.5) * step; float n = Sm(Cloud(X / z, Y / z * 1.7, seed, z * scale) * 1.9f - 0.45f), k = n * amt * (1 - bt + bt * Sm((float)(Y / H) * 1.5f - 0.35f)); v[0] = r + (0.93f - r) * k; v[1] = g + (0.94f - g) * k; v[2] = b + (0.96f - b) * k; return true; }); break; }
                case "clouds": { double z = a["size"]; float r1, g1, b1; Render.Rgb(V("hue") % 360, V("sat") / 100, 0.5f, out r1, out g1, out b1); Each(t, w, h, (x, y, r, g, b, v) => { float n = Sm(Cloud((x + o.X + 0.5) * step / z, (y + o.Y + 0.5) * step / z * 1.5, seed, z * scale) * 2f - 0.5f); v[0] = r1 + (1 - r1) * n; v[1] = g1 + (1 - g1) * n; v[2] = b1 + (1 - b1) * n; return true; }); break; }
                case "rain":
                    {
                        bool snow = (int)a["kind"] == 1; double an = a["angle"] * Math.PI / 180, cs = Math.Cos(an), sn = Math.Sin(an), sz = a["size"] / 100, u0 = Math.Max(3, Math.Min(W, H) / 420 * (0.6 + sz * 3)); double am = a["amount"] / 100;
                        Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X + 0.5) * step, Y = (y + o.Y + 0.5) * step, u = X * cs + Y * sn, q = -X * sn + Y * cs; float e = 0; for (int lay = 0; lay < 3; lay++) { double k = 1 + lay * 0.8, zx = u0 * k * (snow ? 9 : 7), zy = u0 * k * (snow ? 9 : 60), gx = Math.Floor(u / zx), of = Hash((int)gx, lay, seed) * zy, gy = Math.Floor((q + of) / zy); if (Hash((int)gx, (int)gy, seed + lay + 1) > am) continue; double fx = u - (gx + 0.2 + 0.6 * Hash((int)gx, (int)gy, 9)) * zx, fy = q + of - (gy + 0.5) * zy; if (snow) { double z = Math.Sqrt(fx * fx + fy * fy); e = Math.Max(e, C((float)((u0 * k * 1.3 - z) / (u0 * k * 0.8 + step))) * 0.9f); } else { float p = C((float)(1.2 - Math.Abs(fx) / (u0 * k * 0.28 + step * 0.5))) * Sm((float)(1 - Math.Abs(fy) / (zy * 0.42))); e = Math.Max(e, p * 0.42f); } } v[0] = r + (1 - r) * e; v[1] = g + (1 - g) * e; v[2] = b + (1 - b) * e; return true; }); break;
                    }
                case "texture": { int k = (int)a["kind"]; double z = Math.Max(1, a["size"]); float dp = V("depth") / 100 * 0.5f * (float)Math.Min(1, z * scale / 1.2); Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X) * step / z, Y = (y + o.Y) * step / z; float e; if (k == 0) { double p = Math.Sin(X * Math.PI), q = Math.Sin(Y * Math.PI); e = (float)((((int)Math.Floor(X) + (int)Math.Floor(Y)) & 1) == 0 ? Math.Abs(p) - 0.6 : Math.Abs(q) - 0.6); } else if (k == 1) e = Soft(X, Y, 1) + Soft(X / 3, Y / 3, 2) * 0.8f - 0.9f; else if (k == 2) e = Soft(X / 40, Y, 3) + Soft(X / 90, Y * 2, 4) - 1f; else e = Soft(X / 14, Y, 5) + Soft(X, Y / 14, 6) - 1f; e *= dp; v[0] = r + e; v[1] = g + e; v[2] = b + e; return true; }); break; }
                case "edge": { double hx = W / 2, hy = H / 2; float rd = V("round") / 100, sz = V("size") / 100, so = V("soft") / 100, r1, g1, b1; bool up = amt > 0; Render.Rgb(V("hue") % 360, V("sat") / 100, up ? 1 - V("sat") / 200 : V("sat") / 250, out r1, out g1, out b1); float am = Math.Abs(amt); Each(t, w, h, (x, y, r, g, b, v) => { double dx = Math.Abs(((x + o.X + 0.5) * step - hx) / hx), dy = Math.Abs(((y + o.Y + 0.5) * step - hy) / hy), el = Math.Sqrt(dx * dx + dy * dy) / 1.2, bx = Math.Max(dx, dy), q = bx + (el - bx) * rd; float k = Sm((float)((q - sz) / Math.Max(0.02, so))) * am; v[0] = r + (r1 - r) * k; v[1] = g + (g1 - g) * k; v[2] = b + (b1 - b) * k; return true; }); break; }
                case "frame":
                    {
                        double z = a["size"] / 100 * Math.Min(W, H), rd = a["round"] / 100 * (Math.Min(W, H) - 2 * z), ln = a["line"] / 100 * z * 0.4, gp = z * 0.25; float r1, g1, b1, li = V("light") / 100; Render.Rgb(V("hue") % 360, V("sat") / 100, li * (1 - V("sat") / 200), out r1, out g1, out b1); float inv = li > 0.5f ? 0.12f : 0.92f;
                        Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { double X = (x + o.X + 0.5) * step - W / 2, Y = (y + o.Y + 0.5) * step - H / 2, qx = Math.Abs(X) - (W / 2 - z - rd), qy = Math.Abs(Y) - (H / 2 - z - rd), e = Math.Sqrt(Math.Max(0, qx) * Math.Max(0, qx) + Math.Max(0, qy) * Math.Max(0, qy)) + Math.Min(0, Math.Max(qx, qy)) - rd; float k = C((float)(e / step + 0.5)); if (k <= 0) continue; long i = ((long)y * w + x) * 4; float r2 = r1, g2 = g1, b2 = b1; if (ln > 0) { float m = C((float)((ln / 2 - Math.Abs(e - gp - ln / 2)) / step + 0.5)); r2 += (inv - r2) * m; g2 += (inv - g2) * m; b2 += (inv - b2) * m; } t[i] += (r2 - t[i]) * k; t[i + 1] += (g2 - t[i + 1]) * k; t[i + 2] += (b2 - t[i + 2]) * k; t[i + 3] += (1 - t[i + 3]) * k; } }); break;
                    }
                case "pattern": { int k = (int)a["kind"]; double z = Math.Max(2, a["size"]); float r1, g1, b1; Render.Rgb(V("hue") % 360, V("sat") / 100, V("light") / 100 * (1 - V("sat") / 200), out r1, out g1, out b1); Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X + 0.5) * step, Y = (y + o.Y + 0.5) * step; float e = Tile(k, X, Y, z, scale) * amt; if (e <= 0) return false; v[0] = r + (r1 - r) * e; v[1] = g + (g1 - g) * e; v[2] = b + (b1 - b) * e; return true; }); break; }

                // ---------- repair ----------
                case "median":
                    {
                        int r = Math.Max(1, (int)Math.Round(a["size"] * scale)); if (a["size"] * scale < 0.4) break; float th = V("threshold") / 255; 
                        Par.Rows(0, h, (y0, y1) => { var hs = new int[3 * 256]; var qx = new byte[(2 * r + 1) * 3 * (w + 0)]; fixed (float* s0 = c, d0 = t) for (int y = y0; y < y1; y++) { int n = 0; Array.Clear(hs, 0, 768); int ya = Math.Max(0, y - r), yb = Math.Min(h - 1, y + r); Action<int, int> col = (x, sg) => { if (x < 0 || x >= w) return; for (int yy = ya; yy <= yb; yy++) { long j = ((long)yy * w + x) * 4; for (int k = 0; k < 3; k++) hs[k * 256 + (int)(C(c[j + k]) * 255 + 0.5f)] += sg; } n += sg * (yb - ya + 1); }; for (int x = -r; x < r; x++) col(x, 1); for (int x = 0; x < w; x++) { col(x + r, 1); long i = ((long)y * w + x) * 4; int half = n / 2; for (int k = 0; k < 3; k++) { int su = 0, q = 0; for (; q < 255; q++) { su += hs[k * 256 + q]; if (su > half) break; } float m = q / 255f; if (Math.Abs(m - c[i + k]) >= th) t[i + k] = Math.Min(c[i + 3], m); } col(x - r, -1); } } }); break;
                    }
                case "skin":
                case "deband":
                    {
                        bool sk = a.Type == "skin", every = sk && a["all"] >= 0.5; int r = Math.Max(1, (int)Math.Round(a["size"] * scale)); Smooth(t, w, h, r, sk ? 0.0035f : 0.0009f);
                        Par.Rows(0, h, (y0, y1) => { for (long i = (long)y0 * w * 4; i < (long)y1 * w * 4; i += 4) { float al = c[i + 3]; if (al <= 0) continue; float k = amt; if (sk) { if (!every) { float hu, s, z; Render.Hsl(c[i] / al, c[i + 1] / al, c[i + 2] / al, out hu, out s, out z); float g = hu > 180 ? hu - 360 : hu; k *= C((g + 18) / 14) * C((58 - g) / 16) * C((s - 0.06f) * 12) * C((z - 0.08f) * 8) * C((0.97f - z) * 12); } k *= 0.92f; } for (int j = 0; j < 3; j++) t[i + j] = c[i + j] + (t[i + j] - c[i + j]) * k; t[i + 3] = al; } }); break;
                    }
                case "redeye": Each(t, w, h, (x, y, r, g, b, v) => { float m = (g + b) / 2, k = C((r - 0.2f) * 6) * C((r / Math.Max(0.02f, m) - 1.55f) * 2.2f) * amt; if (k <= 0) return false; v[0] = r + (m * 0.9f - r) * k; v[1] = g + (m * 0.9f - g) * k * 0.5f; v[2] = b + (m * 0.9f - b) * k * 0.5f; return true; }); break;
                case "defringe": { var g = Grey(c, w, h); var e = Pool.Get((long)w * h); Par.Rows(0, h, (y0, y1) => { for (int y = y0; y < y1; y++) for (int x = 0; x < w; x++) { float gx = g[y * w + Math.Min(w - 1, x + 1)] - g[y * w + Math.Max(0, x - 1)], gy = g[Math.Min(h - 1, y + 1) * w + x] - g[Math.Max(0, y - 1) * w + x]; e[y * w + x] = C((float)Math.Sqrt(gx * gx + gy * gy) * 3); } }); Render.Box(e, w, h, 1, Math.Max(1, (int)Math.Round(a["size"] * scale))); Each(t, w, h, (x, y, r, gr, b, v) => { float hu, s, z; Render.Hsl(r, gr, b, out hu, out s, out z); float k = C(e[y * w + x] * 6) * (1 - Sm((HueGap(hu, 285) - 40) / 25)) * C(s * 5) * amt; if (k <= 0) return false; float m = Math.Min(Lum(r, gr, b), gr + 0.02f); v[0] = r + (m - r) * k; v[1] = gr + (m - gr) * k; v[2] = b + (m - b) * k; return true; }); Pool.Put(g, e); break; }
                case "salt": { float li = V("lines") / 100; double z = Math.Max(1, Math.Min(W, H) / 700); Each(t, w, h, (x, y, r, g, b, v) => { double X = (x + o.X) * step / z, Y = (y + o.Y) * step / z; float e = 0, n = Hash((int)X / 2, (int)Y / 2, seed); if (n < amt * 0.02f) e = Hash((int)X / 2, (int)Y / 2, seed + 1) < 0.6f ? 0.75f : -0.6f; if (li > 0) { double sx = X + (Soft(Y / 60, 1, seed) - 0.5) * 14; int cl = (int)Math.Floor(sx / 1.6); if (Hash(cl, (int)(Y / 420), seed + 2) < li * 0.012f) e = Math.Max(e, 0.35f + 0.3f * Soft(Y / 30, cl, seed)); } if (e == 0) return false; v[0] = r + (e > 0 ? (1 - r) * e : r * e); v[1] = g + (e > 0 ? (1 - g) * e : g * e); v[2] = b + (e > 0 ? (1 - b) * e : b * e); return true; }); break; }
                default: return false;
            }
            return true;
        }
        static double Fold(double v, double n) { v = Math.Abs(v) % (2 * n); return v > n ? 2 * n - v : v; }
        public static readonly string[] Patterns = { "Squares", "Stripes", "Dots", "Bricks", "Grid", "Diagonal" };
        // How much ink a pattern has at one place, 0 to 1.
        public static float Tile(int k, double X, double Y, double z, double scale)
        {
            double s = Math.Max(1e-6, scale); Func<double, double> edge = q => { q = q / z; q -= Math.Floor(q); return (0.25 - Math.Abs(q - 0.5)) * z; };
            switch (k)
            {
                case 0: { double a = edge(X), b = edge(Y); return C((float)(Math.Min(Math.Abs(a), Math.Abs(b)) * (a * b > 0 ? 1 : -1) * s + 0.5)); }
                case 1: return C((float)(edge(X) * s + 0.5)); case 5: return C((float)(edge((X + Y) * 0.70710678) * s + 0.5));
                case 2: { double u = X / z, v = Y / z; u -= Math.Floor(u) + 0.5; v -= Math.Floor(v) + 0.5; return C((float)((0.3 - Math.Sqrt(u * u + v * v)) * z * s + 0.5)); }
                case 4: { double u = X / z, v = Y / z; u -= Math.Round(u); v -= Math.Round(v); double q = Math.Min(Math.Abs(u), Math.Abs(v)) * z, wd = Math.Max(0.5, z * 0.03); return C((float)((wd - q) * s + 0.5)); }
                default: { double hh = z / 2, row = Math.Floor(Y / hh), u = X / z + (((long)row & 1) == 0 ? 0 : 0.5), v = Y / hh; u -= Math.Round(u); v -= Math.Round(v); double q = Math.Min(Math.Abs(u) * z, Math.Abs(v) * hh), wd = Math.Max(0.5, z * 0.03); return C((float)((wd - q) * s + 0.5)); }
            }
        }
    }
}
