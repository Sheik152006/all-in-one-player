// Settings, watch history and the list of file types.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;

namespace AioPlayer
{
    public enum Kind { None, Video, Audio, Photo, Folder, Subtitle }

    public class Settings
    {
        // General
        public string Theme = "dark", Accent = "Amber";
        public bool SingleInstance = true, OnTop = false, RememberWindow = true;
        // Playback
        public bool Resume = true, Shuffle = false, FolderPlaylist = true, PauseOnMinimize = false, PitchCorrect = true, PreciseSeek = true;
        public string OnEnd = "next";
        public double Speed = 1, SeekSmall = 5, SeekLarge = 30;
        // Video
        public string Hwdec = "auto-safe", VideoOutput = "gpu-next", GpuApi = "auto", Scaler = "lanczos", Deinterlace = "auto", ToneMapping = "auto", Aspect = "no";
        public bool Deband = false, Smooth = false;
        // Audio
        public string AudioDevice = "auto", Channels = "auto-safe", AudioLang = "";
        public bool Exclusive = false, Normalize = false;
        public double AudioDelay = 0, VolumeMax = 130;
        public bool Night = false, Crossfeed = false, Limiter = false; public double Bass = 0, Treble = 0, Balance = 0, Width = 100, Pitch = 0, RoomSize = 0, GainPreamp = 0; public string Gain = "no", SampleRate = "0";
        // Music, DJ and radio
        public bool Gapless = true, ShowLyrics = true, TaskbarControls = true; public string DjCurve = "Smooth", AutoStyle = "Live DJ"; public string RadioCity = "", RecordFolder = ""; public bool TvLogos = true, TvRewind = true; public bool RadioHiss = true; public string SetKind = "Full night", BeatStyle = "Auto"; public int SetMinutes = 60, AutoBeats = 2; public bool SetTape = false, AutoSounds = true, AutoOpen = true; public double BeatVolume = 0.7, PadVolume = 0.7; public bool AutoNew = false, AutoLevel = true, AutoKey = true, AutoCues = true, AutoAgain = true; public int AutoMoves = 2, AutoPlay = 0, AutoShape = 0; public double DjStretch = 8, DjMaster = 0.8, DjRange = 8; public int AutoOrder = 4;
        // Subtitles
        public bool SubShow = true, SubForce = false;
        public string SubAuto = "fuzzy", SubLang = "en,eng", SubFont = "Segoe UI", SubColor = "#FFFFFF", SubBorderColor = "#000000", SubBox = "outline", SubEncoding = "auto";
        public double SubSize = 44, SubBorder = 2.5, SubPos = 100, SubDelay = 0;
        // Picture
        public double Brightness = 0, Contrast = 0, Saturation = 0, Gamma = 0, Hue = 0, LutStrength = 100; public string Lut = "";
        // Equalizer
        public bool EqOn = false; public string EqPreset = "Flat"; public double EqPreamp = 0; public double[] EqBands = new double[10]; public Dictionary<string, double[]> EqMine = new Dictionary<string, double[]>();
        // Photos
        public double SlideSeconds = 5; public bool SlideLoop = true, EnlargeSmall = false;
        public string PhotoStart = "fit", Wheel = "zoom", PhotoBack = "theme";
        // Screenshots
        public string ShotFolder = "", ShotFormat = "png"; public bool ShotSubs = true; public double ShotQuality = 92;
        // Library
        public double ThumbSize = 170, ThumbWorkers = 1, CacheMb = 300; public bool VideoThumbs = true, SeekPreview = true;
        // Changed shortcuts only: command id -> keys
        public Dictionary<string, string> Keys = new Dictionary<string, string>();
        // Remembered state, kept by "Reset to defaults"
        public double Volume = 100; public bool Muted = false;
        public string LastFolder = "", Filter = "all", Sort = "name", SongSort = "title", DjOut = "", DjPhones = ""; public List<string> MusicFolders = new List<string>(); public double PipWidth = 400; public double[] PipAt = null;
        public double[] Window = null; public bool Maximized = false;

        public string ShotDir { get { return ShotFolder != "" ? ShotFolder : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "All-in-One Player"); } }

        public Settings Defaults()
        {
            return new Settings { Volume = Volume, Muted = Muted, LastFolder = LastFolder, Filter = Filter, Sort = Sort, Window = Window, Maximized = Maximized, SongSort = SongSort, DjOut = DjOut, DjPhones = DjPhones, MusicFolders = MusicFolders, PipWidth = PipWidth, PipAt = PipAt, EqMine = EqMine };
        }

        // Every playback setting as engine properties. Changing a setting sends only what differs.
        public Dictionary<string, string> Engine()
        {
            Func<bool, string> yn = b => b ? "yes" : "no"; Func<double, string> n = Mpv.N;
            var d = new Dictionary<string, string>();
            d["hwdec"] = Hwdec; d["vo"] = VideoOutput; d["gpu-api"] = GpuApi; d["scale"] = Scaler; d["cscale"] = Scaler == "bilinear" ? "bilinear" : "lanczos";
            d["dscale"] = Scaler == "bilinear" ? "bilinear" : "hermite";
            d["deband"] = yn(Deband); d["deinterlace"] = Deinterlace; d["tone-mapping"] = ToneMapping; d["video-aspect-override"] = Aspect;
            d["hwdec-extra-frames"] = Smooth ? "6" : "3"; d["video-sync"] = Smooth ? "display-resample" : "audio"; d["interpolation"] = yn(Smooth);
            d["audio-device"] = AudioDevice; d["audio-exclusive"] = yn(Exclusive); d["audio-channels"] = Channels == "mono" ? "auto-safe" : Channels; d["alang"] = AudioLang; d["audio-delay"] = n(AudioDelay);
            d["volume-max"] = n(VolumeMax); d["audio-pitch-correction"] = yn(PitchCorrect); d["hr-seek"] = PreciseSeek ? "yes" : "default";
            d["sub-visibility"] = yn(SubShow); d["sub-ass-override"] = SubForce ? "force" : "scale"; d["sub-auto"] = SubAuto; d["slang"] = SubLang; d["sub-font"] = SubFont;
            d["sub-color"] = SubColor; d["sub-border-color"] = SubBorderColor; d["sub-border-style"] = SubBox == "box" ? "background-box" : "outline-and-shadow";
            d["sub-back-color"] = SubBox == "box" ? "#B0000000" : "#00000000"; d["sub-codepage"] = SubEncoding; d["sub-font-size"] = n(SubSize); d["sub-border-size"] = n(SubBorder);
            d["sub-pos"] = n(SubPos); d["sub-delay"] = n(SubDelay);
            d["brightness"] = n(Brightness); d["contrast"] = n(Contrast); d["saturation"] = n(Saturation); d["gamma"] = n(Gamma); d["hue"] = n(Hue); d["target-lut"] = AioPlayer.Lut.ForVideo(Lut, LutStrength);
            d["screenshot-jpeg-quality"] = n(ShotQuality); d["screenshot-webp-quality"] = n(ShotQuality);
            d["loop-file"] = OnEnd == "one" ? "inf" : "no";
            d["replaygain"] = Gain; d["replaygain-preamp"] = n(GainPreamp); d["audio-samplerate"] = SampleRate;
            d["af"] = AudioFilter();
            return d;
        }

        public static readonly int[] EqHz = { 31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
        public static readonly Dictionary<string, double[]> EqPresets = new Dictionary<string, double[]> {
            {"Flat", new double[10]}, {"Bass boost", new double[]{6,5,4,2,0,0,0,0,0,0}}, {"Treble boost", new double[]{0,0,0,0,0,1,2,4,5,6}},
            {"Rock", new double[]{4,3,2,0,-1,0,2,3,4,4}}, {"Pop", new double[]{-1,1,3,4,3,0,-1,-1,1,2}}, {"Classical", new double[]{3,2,1,0,0,0,-1,-1,1,2}},
            {"Speech", new double[]{-6,-4,-1,1,3,4,4,2,0,-2}}, {"Small speakers", new double[]{5,5,4,2,0,1,2,3,3,2}}, {"Late night", new double[]{-5,-3,0,1,2,2,1,0,-1,-2}},
            {"Dance", new double[]{5,6,4,0,1,3,4,4,3,0}}, {"Electronic", new double[]{5,4,1,0,-2,2,1,1,4,5}}, {"Hip-hop", new double[]{5,4,1,3,-1,-1,1,-1,2,3}}, {"Jazz", new double[]{3,2,1,2,-1,-1,0,1,2,3}}, {"Acoustic", new double[]{4,4,3,1,2,2,3,3,3,2}}, {"Metal", new double[]{4,3,0,-2,-2,0,2,4,4,3}}, {"R&B", new double[]{3,6,5,1,-2,-1,2,2,3,3}}, {"Latin", new double[]{4,3,0,0,-1,-1,-1,0,3,4}},
            {"Lounge", new double[]{-3,-1,0,1,4,2,0,-1,2,1}}, {"Piano", new double[]{3,2,0,2,3,1,3,4,3,3}}, {"Vocals forward", new double[]{-2,-3,-2,1,4,4,3,1,0,-1}}, {"Podcast", new double[]{-8,-5,0,2,3,3,4,3,0,-3}}, {"Headphones", new double[]{4,5,3,-1,-2,1,4,6,7,8}}, {"Laptop speakers", new double[]{0,2,5,4,1,0,1,2,3,2}}, {"Car", new double[]{5,4,2,0,-1,0,1,2,4,4}}, {"Live concert", new double[]{-3,0,2,3,3,3,2,1,1,1}}, {"Loudness", new double[]{6,4,0,0,-1,0,-1,-3,5,2}} };

        string AudioFilter()
        {
            var f = new List<string>(); Func<double, string> n = Mpv.N;
            if (Pitch != 0) f.Add("@pitch:rubberband=pitch-scale=" + n(Math.Pow(2, Pitch / 12)));
            if (EqOn && (EqPreamp != 0 || EqBands.Any(b => b != 0)))
            {
                var parts = new List<string> { "volume=" + Mpv.N(EqPreamp) + "dB" };
                for (int i = 0; i < 10; i++) if (EqBands[i] != 0) parts.Add("equalizer=f=" + EqHz[i] + ":t=o:w=1:g=" + Mpv.N(EqBands[i]));
                f.Add("@eq:lavfi=[" + string.Join(",", parts) + "]");
            }
            if (Bass != 0 || Treble != 0) f.Add("@tone:lavfi=[" + string.Join(",", new[] { Math.Max(Bass, Treble) > 0 ? "volume=" + n(-Math.Max(Bass, Treble) / 2) + "dB" : null, Bass != 0 ? "bass=g=" + n(Bass) + ":f=100" : null, Treble != 0 ? "treble=g=" + n(Treble) + ":f=8000" : null }.Where(x => x != null)) + "]");
            if (Crossfeed) f.Add("@phones:lavfi=[crossfeed=strength=0.4:range=0.5]");
            if (Width != 100 || Balance != 0) f.Add("@stereo:lavfi=[stereotools=slev=" + n(Math.Max(1 / 64.0, Width / 100)) + ":balance_out=" + n(Balance / 100) + "]");
            if (RoomSize > 0) f.Add("@room:lavfi=[aecho=0.85:0.85:" + n(18 + RoomSize * 0.6) + "|" + n(31 + RoomSize * 1.1) + "|" + n(47 + RoomSize * 1.7) + ":" + n(0.1 + RoomSize * 0.0025) + "|" + n(0.08 + RoomSize * 0.002) + "|" + n(0.05 + RoomSize * 0.0018) + "]");
            if (Channels == "mono") f.Add("@mono:lavfi=[aformat=channel_layouts=mono]");   // Windows only offers stereo, so mix it here
            if (Normalize) f.Add("@level:lavfi=[dynaudnorm=f=150:g=9:p=0.9]");
            if (Night) f.Add("@night:lavfi=[acompressor=threshold=0.06:ratio=5:attack=8:release=250:makeup=2.5]");
            if (Limiter) f.Add("@limit:lavfi=[alimiter=limit=0.95:level=0]");
            return string.Join(",", f);
        }
    }

    public class Seen { public double Pos, Dur; public DateTime When; }

    public class Store
    {
        public readonly string Dir;
        public Settings S = new Settings();
        public Dictionary<string, Seen> History = new Dictionary<string, Seen>(StringComparer.OrdinalIgnoreCase);
        readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public Store(string dir)
        {
            Dir = dir; Directory.CreateDirectory(dir);
            var s = Load<Settings>("settings.json"); if (s != null) S = s;
            if (S.EqBands == null || S.EqBands.Length != 10) S.EqBands = new double[10];
            if (S.Keys == null) S.Keys = new Dictionary<string, string>(); if (S.MusicFolders == null) S.MusicFolders = new List<string>(); if (S.EqMine == null) S.EqMine = new Dictionary<string, double[]>(); foreach (var k in S.EqMine.Where(x => x.Value == null || x.Value.Length != 11).Select(x => x.Key).ToList()) S.EqMine.Remove(k);
            var h = Load<Dictionary<string, Seen>>("history.json"); if (h != null) foreach (var x in h) History[x.Key] = x.Value;
        }
        T Load<T>(string name) where T : class
        {
            var p = Path.Combine(Dir, name);
            try { return File.Exists(p) ? js.Deserialize<T>(File.ReadAllText(p)) : null; }
            catch (Exception ex) { Log("Could not read " + name + ": " + ex.Message); try { File.Copy(p, p + ".bad", true); } catch { } return null; }
        }
        void Write(string name, object o)
        {
            try
            {
                var p = Path.Combine(Dir, name); File.WriteAllText(p + ".tmp", js.Serialize(o));
                if (File.Exists(p)) File.Replace(p + ".tmp", p, null); else File.Move(p + ".tmp", p);
            }
            catch (Exception ex) { Log("Could not save " + name + ": " + ex.Message); }
        }
        public void SaveSettings() { Write("settings.json", S); }
        public void SaveHistory()
        {
            if (History.Count > 500) foreach (var k in History.OrderBy(x => x.Value.When).Take(History.Count - 500).Select(x => x.Key).ToList()) History.Remove(k);
            Write("history.json", new Dictionary<string, Seen>(History));
        }
        public void Log(string s)
        {
            try
            {
                var p = Path.Combine(Dir, "log.txt"); if (File.Exists(p) && new FileInfo(p).Length > 500000) File.Delete(p);
                File.AppendAllText(p, DateTime.Now.ToString("s") + " " + s + "\r\n");
            }
            catch { }
        }
    }

    public static class Media
    {
        static HashSet<string> Set(string s) { return new HashSet<string>(s.Split(' ').Select(x => "." + x), StringComparer.OrdinalIgnoreCase); }
        public static readonly HashSet<string>
            Video = Set("mp4 m4v mkv mov avi webm wmv asf flv f4v mpg mpeg mpe m2v ts mts m2ts vob ogv ogm 3gp 3g2 divx rm rmvb mxf dv y4m hevc h265 h264 264 265 ivf amv nut wtv"),
            Audio = Set("mp3 m4a m4b aac flac wav wave ogg oga opus wma aif aiff aifc ac3 eac3 dts mka ape wv tta amr au alac mp2 mpc dsf dff caf spx mod xm it s3m"),
            Raw = Set("dng cr2 cr3 crw nef nrw arw srf sr2 raf orf rw2 pef srw raw rwl 3fr erf kdc dcr mrw x3f iiq mos mef"),
            Photo = Set("jpg jpeg jpe jfif png apng gif bmp dib webp heic heif hif avif tif tiff ico jxr wdp hdp jxl jp2 j2k jpf tga psd exr hdr pic qoi ppm pgm pbm pnm pcx dds dng cr2 cr3 crw nef nrw arw srf sr2 raf orf rw2 pef srw raw rwl 3fr erf kdc dcr mrw x3f iiq mos mef"),
            Subs = Set("srt ass ssa vtt sub sup idx smi lrc"),
            Lists = Set("m3u m3u8");

        public static Kind Of(string path)
        {
            string e; try { e = Path.GetExtension(path); } catch { return Kind.None; }
            if (Photo.Contains(e)) return Kind.Photo; if (Video.Contains(e)) return Kind.Video; if (Audio.Contains(e)) return Kind.Audio;
            return Subs.Contains(e) ? Kind.Subtitle : Kind.None;
        }
        public static bool Playable(string p) { var k = Of(p); return k == Kind.Photo || k == Kind.Video || k == Kind.Audio; }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrCmpLogicalW(string a, string b);
        public static int Natural(string a, string b) { return StrCmpLogicalW(a, b); }

        public static List<string> InFolder(string dir)
        {
            var l = new List<string>();
            try { foreach (var f in new DirectoryInfo(dir).EnumerateFiles()) if (Playable(f.Name) && (f.Attributes & FileAttributes.Hidden) == 0) l.Add(f.FullName); } catch { }
            l.Sort((a, b) => Natural(Path.GetFileName(a), Path.GetFileName(b))); return l;
        }
        public static List<string> ReadList(string path)
        {
            var dir = Path.GetDirectoryName(path); var r = new List<string>();
            foreach (var line in File.ReadAllLines(path))
            {
                var s = line.Trim(); if (s == "" || s[0] == '#') continue;
                try { var p = Path.GetFullPath(Path.Combine(dir, s)); if (File.Exists(p) && Playable(p)) r.Add(p); } catch { }
            }
            return r;
        }
        public static string Time(double s)
        {
            if (double.IsNaN(s) || s < 0) s = 0; var t = TimeSpan.FromSeconds(Math.Floor(s));
            return t.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds) : string.Format("{0}:{1:00}", t.Minutes, t.Seconds);
        }
        public static string Size(double b)
        {
            string[] u = { "bytes", "KB", "MB", "GB", "TB" }; int i = 0; while (b >= 1024 && i < 4) { b /= 1024; i++; }
            return b.ToString(i == 0 ? "0" : "0.0") + " " + u[i];
        }
    }
}
