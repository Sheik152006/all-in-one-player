// What Auto DJ does by itself: it knows the parts of each song, plans how to join two songs, and plays small moves in between.
using System;
using System.Collections.Generic;
using System.Linq;

namespace AioPlayer
{
    public static unsafe partial class DjAnalysis
    {
        // Finds the phrases of 16 beats and, from their strength, the drops, the breaks and the outro. Needs only the drawn waves, so it can run again when the beat is corrected.
        public static void Map(DjSong s)
        {
            s.Phrase = 0; s.Outro = 0; s.Drops = new double[0]; s.Breaks = new double[0]; if (s.Bpm <= 0 || s.Peak == null) return; double beat = 60 / s.Bpm; int n = (int)((s.Last - s.Beat0) / beat); if (n < 48) return; var e = new double[n + 1];
            for (int k = 0; k < n; k++) { int a = (int)((s.Beat0 + k * beat) * DjSong.PerSec), b = Math.Min(s.Peak.Length, (int)((s.Beat0 + (k + 1) * beat) * DjSong.PerSec)); double v = 0; for (int i = a; i < b; i++) v += s.Low[i] / 255.0 + s.Peak[i] / 180.0; e[k + 1] = e[k] + v / Math.Max(1, b - a); }
            Func<int, int, double> mean = (a, b) => { a = Math.Max(0, a); b = Math.Min(n, b); return b <= a ? 0 : (e[b] - e[a]) / (b - a); };
            var sc = new double[16]; for (int k = 8; k <= n - 8; k++) sc[k & 15] += Math.Pow(Math.Abs(mean(k, k + 8) - mean(k - 8, k)), 2); sc[0] *= 1.15; int p = Array.IndexOf(sc, sc.Max()); if (sc[p] < sc.Average() * 1.5) p = 0; s.Phrase = p;
            int m = (n - p) / 16; if (m < 3) return; var l = Enumerable.Range(0, m).Select(j => mean(p + j * 16, p + j * 16 + 16)).ToArray(); var o = l.OrderBy(x => x).ToArray(); double lo = o[(int)(m * 0.12)], hi = o[Math.Min(m - 1, (int)(m * 0.85))]; if (hi - lo < 0.15 * hi) return; double th = lo + (hi - lo) * 0.55; int last = Array.FindLastIndex(l, x => x > th);
            Func<int, double> at = j => s.Beat0 + (p + j * 16) * beat; var up = new List<double>(); var dn = new List<double>(); if (p >= 8 && l[0] > th && mean(0, p) <= th) up.Add(at(0)); for (int j = 1; j < m; j++) { if (l[j] > th && l[j - 1] <= th) up.Add(at(j)); if (l[j] <= th && l[j - 1] > th && j < last) dn.Add(at(j)); }
            s.Drops = up.ToArray(); s.Breaks = dn.ToArray(); if (last >= 0 && last < m - 1) s.Outro = at(last + 1);
        }
        // Loudness, and a feeling of energy from 0 to 10 made of tempo, loudness and how busy the music is.
        static void Mood(DjSong s, float[] power, float[] on)
        {
            double all = 0; foreach (var x in power) all += x; double gate = all / Math.Max(1, power.Length) * 0.1, sum = 0, busy = 0; int c = 0; for (int i = 0; i < power.Length; i++) if (power[i] > gate) { sum += power[i]; busy += on[i]; c++; } if (c == 0 || sum <= 0) { s.Loud = -99; return; }
            s.Loud = 10 * Math.Log10(sum / c / (32768.0 * 32768)); Func<double, double> u = x => Math.Max(0, Math.Min(1, x)); double low = 0; foreach (var x in s.Low) low += x; low /= 255.0 * Math.Max(1, s.Low.Length); s.Energy = Math.Round(0.2 + 9.8 * (0.35 * u((s.Bpm - 65) / 95) + 0.25 * u((s.Loud + 26) / 18) + 0.2 * u(busy / c / 0.5) + 0.2 * u(low / 0.5)), 1);
        }
    }

    public partial class DjMixer
    {
        AutoStyle style = AutoStyle.All[0], plan; DjSong planFor, spent; string lastStyle = "", lastMove = "", move; readonly Random dice = new Random(); double started, mvAt, mvLen, mvTail, mvEnd, asked = -1, sLow, sFilter, sAmount; string sFx; bool hold, force; long returnFrom; double returnRate;
        public AutoStyle Style { get { return style; } set { style = value; planFor = null; plan = null; } }
        public AutoStyle Now { get { return plan ?? (style.Decide ? AutoStyle.Named("Club") : style); } }
        public bool Level = true, KeyFit = true, More; public int Moves = 2; public double Play = 0; public string Doing = ""; public int Done, Beats; public bool Sounds, Open; public List<string> Log;   // Beats: 0 no drums of its own, 1 in blends, 2 also in breaks, 3 often. Sounds: risers and hits. Open: a set begins with drums
        bool leading, teasing; double sMid = 1, sHigh = 1; string lastTwo = "";
        public bool Opening { get { return leading && !Mixing; } } // Play: 0 as the style says, -1 whole song, -2 best part, or seconds
        double Limit { get { return Play == -1 ? 0 : Play == -2 ? 100 : Play > 0 ? Play : style.MaxPlay; } }
        static double PhraseAt(DjDeck d) { return (d.Song.Beat0 * DjSong.Hz) + d.Song.Phrase * d.Beat; }

        // Where the playing song hands over: at its outro or when its time is up, and always on a phrase.
        double HandOver(DjDeck d)
        {
            var s = d.Song; double hz = DjSong.Hz, end = s.Last * hz, len = Length(d) * d.Rate, at = end - len; if (Limit > 0) at = Math.Min(at, started + Limit * hz - len); if (!Now.Match || d.Beat <= 0) return at; if (s.Outro > 0 && s.Outro * hz < at && s.Outro > s.Last * 0.65 && s.Outro * hz > started + 32 * d.Beat) at = s.Outro * hz;
            foreach (var u in new[] { 16, 4 }) { double q = PhraseAt(d) + Math.Floor((at - PhraseAt(d)) / (u * d.Beat) + 1e-6) * u * d.Beat; if (q > started + 4 * d.Beat) return q; } return at;
        }
        double Length(DjDeck d) { var s = Now; double l = s.Beats > 0 && s.Match && BpmOf(d) > 0 ? s.Beats * 60 / BpmOf(d) : s.Seconds; return Math.Min(l, Math.Max(0.05, d.Song.Length / 3)) * DjSong.Hz; }
        public double ToMix { get { var m = Main; var s = m == null ? null : m.Song; return s == null ? 0 : Math.Max(0, (HandOver(m) - m.Pos) / m.Rate / DjSong.Hz); } }
        public void MixNow() { lock (Gate) if (Auto && Main != null && !Mixing) force = true; }
        public void StartAuto(DjDeck first) { lock (Gate) { Auto = true; Main = first; Mixing = false; force = hold = false; started = first.Pos; move = null; asked = -1; planFor = null; plan = null; spent = null; Doing = ""; Done = 0; Tidy(first); if (Level) first.Trim = Even(first.Song); Cross = first == A ? -1 : 1; Box.Clear(); teasing = false; leading = Open && Beats > 0 && first.Beat > 0; if (leading) { Box.Free = 0; Box.FreeBpm = BpmOf(first); Box.Layer = 2; Box.Root = BeatBox.RootOf(first.Song.Key); Box.Bass = Box.Root > 0; Doing = "Opening the set with its own beat"; lastBeat = -1; if (Log != null) Log.Add("open"); } else first.Playing = true; } }
        public void StopAuto() { lock (Gate) { EndMove(); if (leading && Main != null) (Mixing ? Other(Main) : Main).Playing = true; leading = false; Box.Clear(); if (hold) { Main.Looping = false; hold = false; } if (Mixing) { var o = Main; var n = Other(o); o.Playing = false; o.Looping = false; Tidy(o); Tidy(n); Cross = n == A ? -1 : 1; Main = n; Mixing = false; } Auto = false; returnFrom = 0; Doing = ""; } }
        static void Tidy(DjDeck d) { d.Low = d.Mid = d.High = 1; d.Filter = 0; d.Fx = ""; d.FxAmount = 0.5; d.Warp = 1; }
        // Every song at about the same loudness.
        static double Even(DjSong s) { return s.Loud < -60 ? 0 : Math.Round(Math.Max(-10, Math.Min(6, -14 - s.Loud)), 1); }
        // The key on the wheel after moving it by semitones.
        public static string Shifted(string key, int by) { if (by == 0 || string.IsNullOrEmpty(key)) return key; var k = key.Split(' ')[0]; int n = int.Parse(k.TrimEnd('A', 'B')); return ((((n - 1 + 7 * by) % 12) + 12) % 12 + 1) + k.Substring(k.Length - 1); }

        // How the next song will come in. Made as soon as it is ready.
        void Plan(DjDeck o, DjDeck x)
        {
            planFor = x.Song; if (Level) x.Trim = Even(x.Song); double r = Match(x.Song.Bpm, BpmOf(o)); bool can = r > 0 && Math.Abs(r - 1) <= MaxStretch; string from = Shifted(o.Song.Key, o.Shift); x.Shift = 0; double near = 1 / 7.0 + 0.001;
            if (KeyFit && x.KeyLock && can && from != "" && x.Song.Key != "" && Shell.Wheel(from, x.Song.Key) > near) foreach (var k in new[] { 1, -1 }) if (Shell.Wheel(from, Shifted(x.Song.Key, k)) <= near) { x.Shift = k; break; }
            if (!style.Decide) { plan = style.Bridge && can ? AutoStyle.Named("Club") : style.Bridge && (o.Beat <= 0 || x.Beat <= 0) ? AutoStyle.Named("Radio") : style; return; } bool fits = from == "" || x.Song.Key == "" || Shell.Wheel(from, Shifted(x.Song.Key, x.Shift)) <= near; double lift = x.Song.Energy - o.Song.Energy;
            bool drop = x.Song.Drops.Length > 0 && x.Song.Drops[0] < x.Song.Length * 0.5; var l = new List<string>();
            if (!can) { if (o.Beat > 0 && x.Beat > 0 && Beats > 0) { l.Add("Drum bridge"); l.Add("Drum bridge"); } if (o.Beat > 0) { l.Add("Echo out"); l.Add("Vinyl stop"); } else l.Add("Radio"); }
            else if (!fits) { l.Add("Echo out"); l.Add("Quick cuts"); l.Add("Backspin"); l.Add("Vinyl stop"); }
            else if (lift > 1.5) { l.Add("Party"); l.Add("Club"); l.Add("Loop out"); if (drop) { l.Add("Drop swap"); l.Add("Drop swap"); l.Add("Backspin"); } }
            else if (lift < -1.5) { l.Add("Filter fade"); l.Add("Long blend"); l.Add("Echo out"); }
            else { l.Add("Club"); l.Add("Long blend"); l.Add("Filter fade"); l.Add("Party"); l.Add("Loop out"); if (drop) { l.Add("Drop swap"); l.Add("Drop swap"); } }
            var c = l.Where(y => y != lastStyle && y != lastTwo).ToList(); if (c.Count == 0) c = l.Where(y => y != lastStyle).ToList(); if (c.Count == 0) c = l; plan = AutoStyle.Named(c[dice.Next(c.Count)]); lastTwo = lastStyle; lastStyle = plan.Name;
        }
        // Where the next song begins, in frames.
        double Enter(DjDeck o, DjDeck x, bool match)
        {
            var s = x.Song; double first = s.First * DjSong.Hz; bool best = (Play == -2 || Now.Slam && s.Drops.Length > 0 && s.Drops[0] < s.Length * 0.6) && s.Drops.Length > 0; if (!match) return best ? Math.Max(first, s.Drops[0] * DjSong.Hz - Length(o)) : first; double b = x.Beat, p = PhraseAt(x); while (p - 16 * b >= first - 0.05 * DjSong.Hz) p -= 16 * b; if (p - first > 8 * b) p -= Math.Floor((p - first) / (4 * b) + 0.02) * 4 * b;
            if (best) { double full = Length(o) / o.Rate * x.Rate / b, lead = Now.Slam ? Math.Round(full) : Math.Max(16, Math.Ceiling(Length(o) / x.Rate / b / 16 - 0.01) * 16), q = s.Drops[0] * DjSong.Hz - lead * b; if (q > p) p = q; } double ph = o.Beats - o.Song.Phrase; ph -= Math.Floor(ph / 4) * 4; if (ph > 3.98) ph -= 4; return p + ph * b;
        }
        static bool LoopTail(DjDeck d) { if (d.Beat <= 0) return false; double left = (d.Song.Last * DjSong.Hz - d.Pos) / d.Beat, part = d.Beats - Math.Floor(d.Beats); foreach (var k in new[] { 8, 4, 2, 1 }) if (k - part <= left) { d.LoopBeats(k); return true; } return false; }

        void Steer(int n)
        {
            if (!Auto || Main == null || Main.Song == null) return; var o = Main; var x = Other(o); if (leading && !Mixing) { Lead(o); return; } if (leading) { Cross_(o, x); return; }
            if (!Mixing)
            {
                var ready = x.Song == spent ? null : x.Song;   // a song just played is about to leave its deck
                if (returnFrom > 0) { returnFrom -= n; o.Rate = returnFrom <= 0 ? 1 : 1 + (returnRate - 1) * returnFrom / (DjSong.Hz * 20.0); }
                if (ready == null) { planFor = null; plan = null; } else if (planFor != ready) Plan(o, x);
                if (Beats > 1) Backing(o); double at = HandOver(o); bool due = force || hold && ready != null || o.Pos >= at && !o.Looping || !o.Playing && !o.Looping; if (move != null) { if (force || !o.Playing) EndMove(); else { RunMove(o, n); return; } }
                if (!due || ready == null)
                {
                    if (!o.Playing) return; double left = o.Beat > 0 ? (o.Song.Last * DjSong.Hz - o.Pos) / o.Beat : 99;
                    if (ready == null && More && !o.Looping && left < 9 && LoopTail(o)) { hold = true; Doing = "Holding a loop until the next song is ready"; } else if (hold && !More && ready == null) { hold = false; o.Looping = false; Doing = ""; } else if (!o.Looping) Think(o, at); return;
                }
                force = false; Tidy(x); Box.Roll = false; var s = Now; if (s.Bridge && o.Playing && !o.Looping) { Mixing = leading = true; hold = false; mixAt = 0; Box.Free = o.Beats - o.Song.Phrase; Box.Free -= Math.Floor(Box.Free / 4) * 4; if (Box.Free > 3.98) Box.Free -= 4; Box.FreeBpm = BpmOf(o); bridgeFrom = BpmOf(o); bridgeTo = x.Song.Bpm; if (!(bridgeTo > 0)) bridgeTo = bridgeFrom; while (bridgeTo > bridgeFrom * 1.42) bridgeTo /= 2; while (bridgeTo > 0 && bridgeTo < bridgeFrom * 0.7) bridgeTo *= 2; x.Rate = 1; Box.Layer = 2; lastBeat = -1; Doing = s.Name; if (Log != null) Log.Add("mix " + s.Name); return; } double r = s.Match ? Match(x.Song.Bpm, BpmOf(o)) : 0; bool match = r > 0 && Math.Abs(r - 1) <= MaxStretch; x.Rate = match ? r : 1; double a = Enter(o, x, match); x.Seek(Math.Max(0, a)); double begin = x.Pos; x.Playing = true; Mixing = true; mixAt = 0; double full = Math.Max(480, Length(o)), rest = Math.Max(480, (o.Song.Last * DjSong.Hz - o.Pos) / o.Rate); mixLen = full; bool tail = o.Looping && hold;
                if (!o.Playing) mixLen = 480; else if (rest < full && !tail && !(match && LoopTail(o))) mixLen = rest; hold = false; next = begin; Doing = s.Name; if (Log != null) Log.Add("mix " + s.Name); if (s.Fx != "") { o.Fx = s.Fx; o.FxAmount = 0; } if ((s.Bass || s.Slam && !s.Cut) && match) x.Low = 0; matched = match; ramped = false; rollNow = 0; if (Beats > 0 && match && mixLen > 14 * 60.0 / BpmOf(o) * DjSong.Hz) Box.Layer = 1;
            }
            else
            {
                var s = Now; mixAt += n; double t = Math.Min(1, mixAt / mixLen), one = BpmOf(o) > 0 ? 60 * DjSong.Hz / BpmOf(o) : DjSong.Hz / 2.0, left = (mixLen - mixAt) / one, c = s.Cut ? (t < 1 ? 0 : 1) : s.Slam ? Math.Min(0.46, t * 0.7) : s.Bass ? (t < 0.3 ? t / 0.6 : t < 0.7 ? 0.5 : 0.5 + (t - 0.7) / 0.6) : t; Cross = (o == A ? -1 : 1) * (1 - 2 * Math.Min(1, c));
                // Low, middle and high notes change hands one after another, so two songs never fight for the same place.
                if (s.Bass) { if (matched) { x.High = 0.55 + 0.45 * Ease(t / 0.3); x.Mid = 0.45 + 0.55 * Ease((t - 0.15) / 0.4); o.Mid = 1 - 0.55 * Ease((t - 0.5) / 0.4); o.High = 1 - 0.5 * Ease((t - 0.6) / 0.4); } if (t >= 0.5) { x.Low = 1; o.Low = 0; } }
                if (s.Slam && !s.Cut) { x.Mid = 0.35 + 0.5 * Ease(t / 0.7); o.Filter = Math.Max(0, 0.5 * (1 - left / 8)); if (left < 4) o.Low = 0; if (left < 1) { o.Mid = o.High = 0; x.Mid = x.High = 0.25; } }
                if (Sounds && !ramped && left <= 8 && (s.Slam || s.Bass && mixLen > 24 * one)) { ramped = true; Box.Shot("Riser", left * one / DjSong.Hz); if (s.Slam && Beats > 0 && !s.Cut) Box.Roll = true; }
                if (s.Sweep) { o.Filter = t * 0.85; x.Filter = -Math.Max(0, 0.7 - t * 1.2); } if (s.Fx != "") o.FxAmount = Math.Min(1, t * 2);
                if (s.End == "Spin" && left < 2) { double u = 1 - left / 2; o.Warp = u < 0.12 ? 1 : -7 * Math.Pow(1 - u, 1.4); } else if (s.End == "Stop" && left < 3) o.Warp = Math.Pow(Math.Max(0, left / 3), 1.3);
                else if (s.End == "Roll" && o.Beat > 0) { double want = left > 8 ? 4 : left > 4 ? 2 : left > 2 ? 1 : left > 1 ? 0.5 : 0.25; if (want != rollNow) { rollNow = want; o.LoopBeats(want); } o.Filter = 0.55 * t; }
                if (t >= 1) { Box.Layer = 0; Box.Roll = false; if (Sounds && (s.Slam || s.End != "" || s.Bass && ramped)) Box.Shot("Impact"); Land(o, x); if (Math.Abs(x.Rate - 1) > 0.0004 && style.Name != "Workout") { returnRate = x.Rate; returnFrom = DjSong.Hz * 20; } else returnFrom = 0; Tell(); }
            }
        }
        double next, lastBeat, bridgeFrom, bridgeTo, rollNow; bool matched, ramped; static double Ease(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }
        void Land(DjDeck o, DjDeck x) { Cross = x == A ? -1 : 1; o.Playing = false; o.Looping = false; Tidy(o); Tidy(x); Mixing = false; spent = o.Song; Main = x; started = next; asked = -1; Doing = ""; planFor = null; plan = null; }
        void Tell() { var f = Finished; if (f != null) f(); }
        // The start of a phrase nearest to where the song begins.
        static double Start(DjDeck d) { double first = d.Song.First * DjSong.Hz; if (d.Beat <= 0) return first; double p = PhraseAt(d); while (p - 16 * d.Beat >= first - 0.05 * DjSong.Hz) p -= 16 * d.Beat; if (p - first > 8 * d.Beat) p -= Math.Floor((p - first) / (4 * d.Beat) + 0.02) * 4 * d.Beat; return Math.Max(0, p); }
        // A set opens with 16 beats of its own drums and a bass line in the key of the first song.
        void Lead(DjDeck o)
        {
            double b = Box.Free; if (lastBeat < 8 && b >= 8) { Box.Roll = true; if (Sounds) Box.Shot("Riser", 8 * 60 / Box.FreeBpm); } lastBeat = b; if (b < 16 && !force) return; force = false; leading = false; Box.Roll = Box.Bass = false; Box.Layer = Beats > 1 ? 1 : 0; o.Seek(Start(o)); started = o.Pos; o.Playing = true; Doing = ""; if (Sounds) Box.Shot("Impact");
        }
        // Between songs of different tempo the drums take over, change speed, and hand over to the new song on the one.
        void Cross_(DjDeck o, DjDeck x)
        {
            double b = Box.Free, u = Math.Min(1, b / 8); mixAt += Block; o.Filter = 0.75 * u; if (b > 4) o.Low = 0; Cross = (o == A ? -1 : 1) * (1 - 2 * Ease(u)); if (b > 8) o.Playing = false; Box.FreeBpm = bridgeFrom + (bridgeTo - bridgeFrom) * Ease((b - 6) / 14); if (lastBeat < 16 && b >= 16) { Box.Roll = true; if (Sounds) Box.Shot("Riser", 8 * 60 / Box.FreeBpm); } lastBeat = b; if (b < 24) return;
            leading = false; Box.Layer = Box.Layer = 0; Box.Roll = false; x.Seek(Start(x)); next = x.Pos; x.Playing = true; Cross = x == A ? -1 : 1; returnFrom = 0; if (Sounds) Box.Shot("Impact"); Land(o, x); Tell();
        }
        // Light drums under the quiet parts of a song, with a roll into the drop.
        void Backing(DjDeck o)
        {
            if (o.Beat <= 0 || !o.Playing) { Box.Layer = 0; Box.Roll = false; return; } double t = o.Pos / DjSong.Hz, brk = -1, drop = double.MaxValue; foreach (var d in o.Song.Breaks) if (d <= t + 0.02 && d > brk) brk = d; foreach (var d in o.Song.Drops) if (d > t && d < drop) drop = d; bool quiet = (brk >= 0 || o.Song.Drops.Length > 0 && t < o.Song.Drops[0]) && !o.Song.Drops.Any(d => d > brk && d <= t) && drop < t + 60; double beats = (drop - t) * DjSong.Hz / o.Beat, b = o.Beats - o.Song.Phrase; bool often = Beats > 2 && ((int)Math.Floor(b / 32) & 1) == 1;
            Box.Layer = quiet && beats > 1 || often ? 1 : 0; Box.Roll = quiet && beats <= 8 && beats > 0.5 && Sounds; if (move != null && move == "Silence") Box.Layer = 0;
        }

        // ---------- moves while a song plays ----------
        static readonly Dictionary<string, double[]> All = new Dictionary<string, double[]> { {"Filter build",new[]{8.0,0}},{"Filter sweep",new[]{8.0,0}},{"Loop roll",new[]{4.0,0}},{"Bass cut",new[]{4.0,0}},{"Echo throw",new[]{2.0,4}},{"Reverb wash",new[]{4.0,4}},{"Beat gate",new[]{4.0,0}},{"Flanger",new[]{8.0,2}},{"Bit crush",new[]{2.0,0}},{"Riser",new[]{8.0,0}},{"Silence",new[]{4.0,0}},{"Scratch",new[]{4.0,0}},{"Drum fill",new[]{4.0,0}},{"Tease",new[]{8.0,0}},{"Telephone",new[]{8.0,0}} };
        public static IEnumerable<string> MoveNames { get { return All.Keys; } }
        // Eight beats before each new phrase: is this a good moment, and for what?
        void Think(DjDeck o, double handOver)
        {
            if (Moves <= 0 || !style.Match || o.Beat <= 0 || o.Song.Bpm <= 0) return; double b = o.Beats - o.Song.Phrase, at = Math.Ceiling(b / 16 + 1e-9) * 16; if (at - b > 8 || asked == at) return; double pos = PhraseAt(o) + at * o.Beat; bool drop = o.Song.Drops.Any(d => Math.Abs(d * DjSong.Hz - pos) < o.Beat);
            asked = at; if (pos < started + (drop ? 16 : 32) * o.Beat - 1 || pos > handOver - 8 * o.Beat) return; int every = Moves == 1 ? 4 : Moves == 2 ? 2 : 1; if (!drop && ((int)Math.Round(at / 16) % every) != 0) return;
            var l = drop ? new List<string> { "Filter build", "Bass cut", "Echo throw" } : new List<string> { "Filter sweep", "Bass cut", "Echo throw", "Reverb wash" }; if (Moves > 1) { l.Add("Loop roll"); if (!drop) { l.Add("Flanger"); l.Add("Beat gate"); } } if (Moves > 2) { l.Add("Bit crush"); if (drop) l.Add("Loop roll"); } if (drop) { l.Add("Silence"); if (Sounds) { l.Add("Riser"); l.Add("Riser"); } } if (Beats > 0) l.Add("Drum fill"); if (Moves > 1 && !drop) { l.Add("Scratch"); l.Add("Telephone"); if (CanTease) { l.Add("Tease"); l.Add("Tease"); } } if (o.Fx != "" || o.Filter != 0) return; l.RemoveAll(y => y == lastMove); Begin(o, l[dice.Next(l.Count)], at);
        }
        // Prepares a move that ends exactly on a beat; it waits until its first beat comes.
        void Begin(DjDeck o, string name, double end) { var a = All[name]; move = name; mvLen = a[0]; mvTail = a[1]; mvEnd = end; mvAt = o.Beats - o.Song.Phrase - (end - mvLen); lastMove = name; sLow = o.Low; sMid = o.Mid; sHigh = o.High; sFilter = o.Filter; sFx = o.Fx; sAmount = o.FxAmount; }
        public bool Try(string name) { lock (Gate) { if (!Auto || Mixing || leading || move != null || Main.Beat <= 0 || name == "Tease" && !CanTease) return false; double b = Main.Beats - Main.Song.Phrase, len = All[name][0]; Begin(Main, name, Math.Ceiling((b + len) / 4) * 4); mvAt -= Block * Main.Rate / Main.Beat; return true; } }
        public string Move { get { return move; } }
        // The next song can be heard for a moment when it is ready and close in tempo.
        bool CanTease { get { var x = Main == null ? null : Other(Main); if (x == null || x.Song == null || x.Song == spent || x.Playing || planFor != x.Song || x.Beat <= 0) return false; double r = Match(x.Song.Bpm, BpmOf(Main)); return r > 0 && Math.Abs(r - 1) <= MaxStretch; } }
        void RunMove(DjDeck o, int n)
        {
            double was = mvAt; mvAt += n * o.Rate / o.Beat; if (mvAt < 0) return; double real = o.Beats - o.Song.Phrase - (mvEnd - mvLen); if (move != "Loop roll" && move != "Scratch" && Math.Abs(real - mvAt) > 1) { EndMove(); return; } bool first = was < 0 || Doing != move; if (Doing != move) { Doing = move; Done++; if (Log != null) Log.Add(move); } double t = Math.Min(1, mvAt / mvLen), tail = mvTail > 0 && mvAt > mvLen ? 1 - (mvAt - mvLen) / mvTail : 1;
            switch (move)
            {
                case "Filter build": o.Filter = 0.6 * t; break;
                case "Filter sweep": o.Filter = -0.7 * Math.Sin(Math.PI * t); break;
                case "Bass cut": o.Low = 0; break;
                case "Echo throw": o.Fx = "Echo"; o.FxAmount = 0.75 * t * tail; break;
                case "Reverb wash": o.Fx = "Reverb"; o.FxAmount = 0.8 * t * tail; break;
                case "Flanger": o.Fx = "Flanger"; o.FxAmount = 0.8 * Math.Min(1, t * 3) * tail; break;
                case "Beat gate": o.Fx = "Gate"; o.FxAmount = 0.9; break;
                case "Bit crush": o.Fx = "Crush"; o.FxAmount = 0.45 * t; break;
                case "Riser": if (first) Box.Shot("Riser", mvLen * o.Beat / o.Rate / DjSong.Hz); o.Filter = 0.35 * t; break;
                case "Silence": o.Low = 0; if (mvAt > 3) o.Mid = o.High = 0; break;
                case "Scratch": o.Warp = mvAt >= mvLen ? 1 : (mvAt < 2 ? 2.4 : 3) * Math.Cos(2 * Math.PI * mvAt * (mvAt < 2 ? 1 : 2)); break;
                case "Drum fill": if (first) Box.Shot("Drum roll"); o.Low = 0; break;
                case "Telephone": o.Fx = "Telephone"; o.FxAmount = Math.Min(1, t * 4); break;
                case "Tease": { var x = Other(o); if (first && !teasing && CanTease) { teasing = true; x.Rate = Match(x.Song.Bpm, BpmOf(o)); double p = x.Song.Drops.Length > 0 ? x.Song.Drops[0] * DjSong.Hz : PhraseAt(x), f = o.Beats - Math.Floor(o.Beats); x.Low = 0; x.Seek(p + (f > 0.98 ? f - 1 : f) * x.Beat); x.Playing = true; } if (teasing) { double k = Math.Min(1, Math.Min(mvAt, mvLen - mvAt) / 1.5); Cross = (o == A ? -1 : 1) * (1 - 0.85 * Math.Max(0, k)); } break; }
                case "Loop roll": { double want = mvAt < 2 ? 1 : mvAt < 3 ? 0.5 : 0.25; if (was < 0 || !rolling) { o.Looping = false; o.LoopBeats(1); rolling = true; } else if (!o.Looping) { EndMove(); return; } if (Math.Abs(o.LoopB - o.LoopA - want * o.Beat) > 2) o.LoopBeats(want); break; }
            }
            if (mvAt >= mvLen + mvTail) { bool roll = move == "Loop roll" || move == "Scratch", hit = move == "Riser" || move == "Silence" && Sounds; double go = PhraseAt(o) + (mvEnd + mvAt - mvLen) * o.Beat; EndMove(); if (roll) o.Seek(go); if (hit) Box.Shot("Impact"); }
        }
        bool rolling;
        void EndMove() { if (move == null) return; var o = Main; o.Warp = 1; if (teasing) { teasing = false; var x = Other(o); x.Playing = false; Tidy(x); Cross = o == A ? -1 : 1; } o.Low = sLow; o.Mid = sMid; o.High = sHigh; o.Filter = sFilter; o.Fx = sFx; o.FxAmount = sAmount; if (rolling) o.Looping = false; rolling = false; move = null; Doing = ""; }
    }
}
