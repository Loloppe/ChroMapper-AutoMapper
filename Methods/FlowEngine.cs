using System;
using System.Collections.Generic;
using System.Linq;

namespace AutoMapper.Methods
{
    /// <summary>
    /// "Improved" generator (AutoMapper 0.4). Pure managed code: no Unity or ChroMapper calls, so it can run on a
    /// worker thread and be tested outside the editor. All times are song-BPM beats.
    ///
    /// Pipeline
    ///  1. Candidates   - every detected onset, snapped to the grid; loudness, sound class and salience per onset.
    ///  2. Density      - a target NPS (BSMG range of the difficulty, or the user's value) shaped by the song's energy
    ///                    curve: loud parts denser, quiet parts thinner. Notes only where an onset exists.
    ///  3. Selection    - per bar, the most salient onsets within the budget, with minimum gaps and a limit for fast runs.
    ///                    The rhythm (1/1, 1/2, 1/4 ...) therefore comes from the song, not from a fixed grid.
    ///  4. Doubles      - only for the loudest / most accented sounds; one score per sound class and loudness, so the same
    ///                    sound gets the same weight every time. Share limited per difficulty.
    ///  5. Hands        - singles alternate, per-hand minimum swing interval; doubles only when both hands are on the
    ///                    same parity.
    ///  6. Directions   - strict forehand / backhand alternation per hand, each swing within 45 degrees of the reverse of
    ///                    the previous one (90 degrees when slow). Forehand diagonals preferably inward, backhand outward.
    ///                    Few horizontals; never palm-out.
    ///  7. Positions    - left hand in lanes 0-1, right hand in lanes 2-3 (no crossovers); no middle-row notes in the two
    ///                    centre lanes (no vision blocks); doubles never converge (end point left &lt; end point right).
    ///  8. Extras       - dots for weak sounds, chains for short fast after-hits, arcs for sustained sounds between two
    ///                    swings of one hand, configurable wall placement in high-energy sections.
    /// </summary>
    internal static class FlowEngine
    {
        // ------------------------------------------------------------------ public types

        internal sealed class OnsetIn
        {
            public double Seconds;
            public float Strength;
            public float Kick = 1f / 3f, Snare = 1f / 3f, Hat = 1f / 3f;
        }

        internal sealed class Config
        {
            public int Difficulty = 3;           // 0 Easy, 1 Normal, 2 Hard, 3 Expert, 4 Expert+
            public float TargetNps = 0f;         // 0 = automatic (BSMG range, shaped by the song)
            public float DoubleAmount = 1f;      // multiplier of the difficulty's double share
            public float HorizontalPercent = 6f; // maximum share of horizontal swings
            public bool Dots = true;
            public bool Arcs = true;
            public bool Chains = true;
            public bool Walls = true;
            public int WallPlacement = 0; // 0 outside, 1 inside, 2 mixed
            public int ChainSlices = 0;          // 0 = automatic (Hard 2, Expert 3, Expert+ 4)
            public int Seed = 0;                 // 0 = derived from the song (same song -> same map)
        }

        internal sealed class Note
        {
            public double Beat;
            public int X, Y, Color, Dir;
            public bool Double;
            public float Strength;
            internal int Index;
        }

        internal sealed class Arc
        {
            public Note Head, Tail;
        }

        internal sealed class Chain
        {
            public Note Head;
            public double TailBeat;
            public int TailX, TailY, Slices;
            public float Squish = 1f;
        }

        internal sealed class Wall
        {
            public double Beat, Duration;
            public int X, Y, Width, Height;
        }

        internal sealed class Result
        {
            public readonly List<Note> Notes = new List<Note>();
            public readonly List<Arc> Arcs = new List<Arc>();
            public readonly List<Chain> Chains = new List<Chain>();
            public readonly List<Wall> Walls = new List<Wall>();
            public double TargetNps;
            public double Candidates;
            public string Summary = "";
            public string Diagnostics = "";
        }

        /// <summary>A timing to remap (Map button): beat and whether it already is a double.</summary>
        internal struct Timing
        {
            public double Beat;
            public bool Double;
            public float Strength;
        }

        // ------------------------------------------------------------------ difficulty tables (BSMG Basic Mapping)

        internal static readonly string[] DifficultyNames = { "Easy", "Normal", "Hard", "Expert", "ExpertPlus" };
        private static readonly double[] NpsLo = { 0.82, 1.05, 1.73, 2.42, 3.21 };
        private static readonly double[] NpsHi = { 2.29, 3.41, 5.22, 7.81, 10.66 };
        private static readonly double[] MinGapBeats = { 1.0, 0.5, 0.25, 0.25, 0.125 };
        private static readonly double[] MinGapSeconds = { 0.45, 0.25, 0.11, 0.085, 0.06 };
        private static readonly double[] HandMinSeconds = { 0.55, 0.32, 0.19, 0.13, 0.10 }; // eBPM caps ~55/95/160/230/300
        private static readonly int[] MaxFastRun = { 0, 1, 4, 8, 16 };          // consecutive gaps < 1/2 beat
        private static readonly double[] DoubleShare = { 0.05, 0.10, 0.18, 0.22, 0.26 }; // share of NOTES in doubles
        private static readonly double[] DoubleGapBeats = { 1.5, 1.0, 0.5, 0.25, 0.25 };
        private static readonly double[] DoubleGapSeconds = { 0.6, 0.4, 0.22, 0.11, 0.08 };
        private static readonly double[] ArcMinGap = { 2.5, 2.0, 1.5, 1.0, 1.0 };
        private static readonly int[] AutoChainSlices = { 0, 0, 2, 3, 4 };

        internal static double NpsMin(int d) => NpsLo[Clamp(d, 0, 4)];
        internal static double NpsMax(int d) => NpsHi[Clamp(d, 0, 4)];

        // ------------------------------------------------------------------ directions

        // Cut directions: 0 Up, 1 Down, 2 Left, 3 Right, 4 UpLeft, 5 UpRight, 6 DownLeft, 7 DownRight, 8 Dot
        internal static readonly int[] DirDx = { 0, 0, -1, 1, -1, 1, -1, 1, 0 };
        internal static readonly int[] DirDy = { 1, -1, 0, 0, 1, 1, -1, -1, 0 };
        private static readonly int[] MirrorDir = { 0, 1, 3, 2, 5, 4, 7, 6, 8 };

        // In the left-hand frame (right hand is mirrored): forehand = palm side = down family and inward (Right).
        private static readonly int[] ForeDirs = { 1, 7, 6, 3 };
        private static readonly double[] ForeWeights = { 0.56, 0.24, 0.15, 0.05 }; // Down, DownRight (in), DownLeft (out), Right
        private static readonly int[] BackDirs = { 0, 4, 5, 2 };
        private static readonly double[] BackWeights = { 0.56, 0.24, 0.15, 0.05 }; // Up, UpLeft (out), UpRight (in), Left

        internal static bool IsForehand(int color, int dir)
        {
            if (dir < 0 || dir > 7) return false;
            var d = color == 1 ? MirrorDir[dir] : dir;
            return Array.IndexOf(ForeDirs, d) >= 0;
        }

        private static double Angle(int dir) => Math.Atan2(DirDy[dir], DirDx[dir]);

        private static double AngleBetween(int a, int b)
        {
            var d = Math.Abs(Angle(a) - Angle(b));
            if (d > Math.PI) d = 2 * Math.PI - d;
            return d * 180.0 / Math.PI;
        }

        private static int Reverse(int dir)
        {
            switch (dir)
            {
                case 0: return 1;
                case 1: return 0;
                case 2: return 3;
                case 3: return 2;
                case 4: return 7;
                case 5: return 6;
                case 6: return 5;
                case 7: return 4;
                default: return 8;
            }
        }

        // ------------------------------------------------------------------ entry points

        /// <summary>Audio path: onsets -> complete map.</summary>
        internal static Result Generate(float[] mono, int sampleRate, IList<OnsetIn> onsets, double bpm,
            Func<double, double> snapBeat, double rangeMin, double rangeMax, Config cfg)
        {
            if (bpm <= 0) throw new ArgumentException("Invalid BPM.");
            cfg = cfg ?? new Config();
            var d = Clamp(cfg.Difficulty, 0, 4);
            var env = new Envelope(mono, sampleRate);
            var rng = new Random(cfg.Seed != 0 ? cfg.Seed : (int)(env.LengthSeconds * 1000) ^ (int)(bpm * 1000));
            var result = new Result();

            // 1) candidates
            var cands = BuildCandidates(env, onsets, bpm, snapBeat, rangeMin, rangeMax);
            result.Candidates = cands.Count;
            if (cands.Count == 0) { result.Summary = "No usable onsets."; return result; }

            // 2) density
            var target = TargetNps(cfg, d, cands, env, bpm, out var diag);
            result.TargetNps = target;
            result.Diagnostics = diag;

            // 3) selection (budget in hits: a double is one hit but two notes)
            var expectedShare = Math.Min(0.6, DoubleShare[d] * Math.Max(0f, cfg.DoubleAmount));
            var selected = Select(cands, env, bpm, d, target / (1.0 + expectedShare / (2.0 - expectedShare)));

            // 4) double scores
            ScoreDoubles(selected);
            var timings = selected.Select(c => new Timing { Beat = c.Beat, Strength = c.Strength, Double = false }).ToList();
            var doubleScores = selected.Select(c => c.DoubleScore).ToList();
            var share = Math.Min(0.6, DoubleShare[d] * Math.Max(0f, cfg.DoubleAmount));
            var seed = rng.Next();
            List<Note> notes = null;
            if (share <= 0)
            {
                notes = Place(timings, doubleScores, double.MaxValue, selected, bpm, d, cfg, new Random(seed), env);
            }
            else
            {
                // Spacing and parity turn some wanted doubles into singles: adjust the score threshold until the
                // share of notes in doubles is close to the target. The decision stays one threshold for all sounds.
                var eventShare = share / (2.0 - share);
                for (var iter = 0; iter < 8; iter++)
                {
                    var threshold = Percentile(doubleScores, 1.0 - Math.Min(0.9, eventShare));
                    notes = Place(timings, doubleScores, threshold, selected, bpm, d, cfg, new Random(seed), env);
                    var got = notes.Count == 0 ? 0 : (double)notes.Count(n => n.Double) / notes.Count;
                    if (got >= share * 0.9 || eventShare >= 0.9) break;
                    eventShare *= Math.Min(1.6, share / Math.Max(0.01, got));
                }
            }

            result.Notes.AddRange(notes);

            // 8) extras
            if (cfg.Chains && d >= 2) AddChains(result, cands, selected, bpm, d, cfg);
            if (cfg.Arcs) AddArcs(result, env, bpm, d);
            if (cfg.Walls) AddWalls(result, env, bpm, d, rangeMin, rangeMax, cfg);

            result.Summary = Summarize(result, env, bpm);
            return result;
        }

        /// <summary>Last note of a hand before the remapped section (keeps parity and flow continuous).</summary>
        internal sealed class HandStart
        {
            public double Beat;
            public int X, Y, Dir; // real grid coordinates and cut direction of that note
        }

        /// <summary>Map path: remap existing timings (keeps the rhythm, regenerates hands, directions and positions).</summary>
        internal static Result Remap(
            IList<Timing> timings, double bpm, Config cfg,
            HandStart left = null, HandStart right = null,
            float[] mono = null, int sampleRate = 0,
            IList<OnsetIn> onsets = null,
            Func<double, double> snapBeat = null,
            bool fullSong = false)
        {
            if (bpm <= 0)
                throw new ArgumentException("Invalid BPM.");

            cfg = cfg ?? new Config();

            var d = Clamp(cfg.Difficulty, 0, 4);

            var rng = new Random(
                cfg.Seed != 0
                    ? cfg.Seed
                    : timings.Count * 7919 + (int)(bpm * 1000));

            var list = timings.OrderBy(t => t.Beat).ToList();
            var scores = list.Select(t => t.Double ? 1.0 : 0.0).ToList();

            var result = new Result();

            if (list.Count == 0)
                return result;

            var start = new[]
            {
                FromStart(left, 0),
                FromStart(right, 1)
            };

            Envelope env = null;
            List<Cand> all = null;
            List<Cand> selected = null;

            if (mono != null && mono.Length > 0 &&
                sampleRate > 0 && onsets != null)
            {
                env = new Envelope(mono, sampleRate);

                var songEnd = env.LengthSeconds * bpm / 60.0;

                all = BuildCandidates(
                    env, onsets, bpm, snapBeat, 0, songEnd);

                selected = new List<Cand>(list.Count);

                // Keep all existing note timings.
                // Audio candidates supply strength and salience only.
                for (var i = 0; i < list.Count; i++)
                {
                    var timing = list[i];

                    var match = all
                        .Where(c => Math.Abs(c.Beat - timing.Beat) <= 0.0625)
                        .OrderBy(c => Math.Abs(c.Beat - timing.Beat))
                        .FirstOrDefault();

                    if (match != null)
                    {
                        match.Selected = true;
                        timing.Strength = match.Strength;

                        selected.Add(new Cand
                        {
                            Beat = timing.Beat,
                            Seconds = timing.Beat * 60.0 / bpm,
                            Strength = match.Strength,
                            Salience = match.Salience,
                            Selected = true
                        });
                    }
                    else
                    {
                        selected.Add(new Cand
                        {
                            Beat = timing.Beat,
                            Seconds = timing.Beat * 60.0 / bpm,
                            Strength = timing.Strength,
                            Salience = double.MaxValue,
                            Selected = true
                        });
                    }

                    list[i] = timing;
                }
            }

            result.Notes.AddRange(
                Place(list, scores, 0.5, selected,
                    bpm, d, cfg, rng, env, start));

            var expected = list.Sum(t => t.Double ? 2 : 1);

            // Do not generate extras when the rhythm could not be kept.
            if (result.Notes.Count != expected)
            {
                result.Summary = "Rhythm preservation failed.";
                return result;
            }

            if (env != null)
            {
                var songEnd = env.LengthSeconds * bpm / 60.0;

                if (cfg.Chains && d >= 2 &&
                    all != null && selected != null)
                {
                    AddChains(result, all, selected, bpm, d, cfg);

                    result.Chains.RemoveAll(
                        c => c.TailBeat > songEnd);
                }

                if (cfg.Arcs)
                    AddArcs(result, env, bpm, d);

                if (fullSong && cfg.Walls)
                    AddWalls(result, env, bpm, d, 0, songEnd, cfg);
            }

            result.Summary = Summarize(result, env, bpm);
            return result;
        }


        private static HandState FromStart(HandStart s, int color)
        {
            var h = new HandState();
            if (s == null || s.Dir < 0 || s.Dir > 8) return h;
            var dir = color == 1 ? MirrorDir[s.Dir] : s.Dir;
            var x = color == 1 ? 3 - s.X : s.X;
            h.Any = true;
            h.LastBeat = s.Beat;
            h.LastX = Clamp(x, 0, 1);
            h.LastY = Clamp(s.Y, 0, 2);
            if (dir == 8)
            {
                h.LastDir = -1; // unknown flow: start with a forehand
                return h;
            }
            h.LastDir = dir;
            h.NextFore = Array.IndexOf(ForeDirs, dir) < 0; // after a forehand comes a backhand
            return h;
        }

        // ------------------------------------------------------------------ 1) candidates

        private sealed class Cand
        {
            public double Beat, Seconds;
            public float Strength, Kick, Snare, Hat;
            public double LoudDb, LoudRel, Rel, Metric, Salience, DoubleScore;
            public int Class; // 0 kick, 1 snare, 2 hat, 3 full
            public bool Selected;
        }

        private static List<Cand> BuildCandidates(Envelope env, IList<OnsetIn> onsets, double bpm,
            Func<double, double> snapBeat, double rangeMin, double rangeMax)
        {
            var merged = new SortedDictionary<long, Cand>();
            foreach (var o in onsets)
            {
                if (o == null || o.Strength <= 0f) continue;
                var raw = o.Seconds * bpm / 60.0;
                var beat = snapBeat != null ? snapBeat(raw) : raw;
                if (beat < rangeMin || beat > rangeMax || beat < 0) continue;
                var key = (long)Math.Round(beat * 10000.0);
                if (merged.TryGetValue(key, out var c))
                {
                    if (o.Strength > c.Strength)
                    {
                        c.Strength = o.Strength;
                        c.Kick = o.Kick; c.Snare = o.Snare; c.Hat = o.Hat;
                    }
                    continue;
                }

                merged[key] = new Cand
                {
                    Beat = beat, Seconds = beat * 60.0 / bpm, Strength = o.Strength,
                    Kick = o.Kick, Snare = o.Snare, Hat = o.Hat
                };
            }

            var list = merged.Values.ToList();
            if (list.Count == 0) return list;

            // Loudness at the attack, relative to the song.
            foreach (var c in list) c.LoudDb = env.PeakDb(c.Seconds - 0.01, c.Seconds + 0.06);
            var floor = Math.Max(-48.0, env.PercentileDb(0.10) - 6.0);
            list = list.Where(c => c.LoudDb > floor).ToList(); // no notes without an audible sound
            if (list.Count == 0) return list;
            var lo = Percentile(list.Select(c => c.LoudDb), 0.10);
            var hi = Percentile(list.Select(c => c.LoudDb), 0.95);
            foreach (var c in list) c.LoudRel = Clamp01((c.LoudDb - lo) / Math.Max(1.0, hi - lo));

            // Strength relative to the neighbourhood (+-3 s): "accented" means louder than what is around it.
            var j0 = 0;
            var j1 = 0;
            var window = new List<float>();
            for (var i = 0; i < list.Count; i++)
            {
                var t = list[i].Seconds;
                while (j0 < list.Count && list[j0].Seconds < t - 3.0) j0++;
                while (j1 < list.Count && list[j1].Seconds <= t + 3.0) j1++;
                window.Clear();
                for (var k = j0; k < j1; k++) window.Add(list[k].Strength);
                var p85 = Math.Max(1e-4, Percentile(window.Select(v => (double)v), 0.85));
                list[i].Rel = Math.Min(1.5, list[i].Strength / p85);
            }

            foreach (var c in list)
            {
                if (c.Hat >= 0.5f) c.Class = 2;
                else if (c.Kick >= 0.45f) c.Class = 0;
                else if (c.Snare >= 0.45f) c.Class = 1;
                else c.Class = 3;

                var frac = c.Beat - Math.Floor(c.Beat);
                if (Near(frac, 0) || Near(frac, 1)) c.Metric = 1.0;
                else if (Near(frac, 0.5)) c.Metric = 0.5;
                else if (Near(frac, 0.25) || Near(frac, 0.75)) c.Metric = 0.25;
                else c.Metric = 0.3;

                c.Salience = 0.45 * Math.Min(1.2, c.Rel) / 1.2 + 0.25 * c.LoudRel + 0.20 * c.Metric + 0.10 * (1.0 - c.Hat);
                // Accented off-grid sounds (syncopation, fills) are what makes a rhythm interesting: keep them competitive.
                if (c.Metric < 0.5 && c.Rel >= 1.0 && c.Hat < 0.5) c.Salience += 0.08;
            }

            return list;
        }

        private static bool Near(double a, double b) => Math.Abs(a - b) < 0.02;

        // ------------------------------------------------------------------ 2) density

        private static double TargetNps(Config cfg, int d, List<Cand> cands, Envelope env, double bpm, out string diag)
        {
            var lo = NpsLo[d];
            var hi = NpsHi[d];
            var mid = lo + (hi - lo) * 0.45;
            var span = Math.Max(1.0, cands[cands.Count - 1].Seconds - cands[0].Seconds);

            // Activity: how many clearly audible sounds the song offers per second.
            var rate = cands.Count(c => c.LoudRel >= 0.25) / span;
            var busy = Clamp(rate / (mid * 0.8), 0.65, 1.0);
            // Drive: share of punchy drum hits (kick / snare, accented). Calm songs have few.
            var drive = (double)cands.Count(c => (c.Class == 0 || c.Class == 1) && c.Rel >= 0.8) / cands.Count;
            var calm = Clamp(0.62 + 1.5 * drive, 0.75, 1.08);
            var tempo = Clamp(Math.Sqrt(bpm / 125.0), 0.88, 1.12);
            var auto = Clamp(mid * busy * calm * tempo, lo * 1.15, hi * 0.85);
            diag = $"rate {rate:0.00}/s busy {busy:0.00} drive {drive:0.00} calm {calm:0.00} tempo {tempo:0.00} auto {auto:0.00}";
            return cfg.TargetNps > 0f ? cfg.TargetNps : auto;
        }

        // ------------------------------------------------------------------ 3) selection

        private static List<Cand> Select(List<Cand> cands, Envelope env, double bpm, int d, double target)
        {
            var spb = 60.0 / bpm;
            var minGap = Math.Max(MinGapBeats[d] * spb, MinGapSeconds[d]) - 1e-6;
            var first = cands[0].Seconds;
            var last = cands[cands.Count - 1].Seconds;

            // Energy weight per bar, normalised to a mean of 1 over the mapped part.
            var barSec = 4 * spb;
            var bars = Math.Max(1, (int)Math.Ceiling((last - first + 1e-6) / barSec));
            var weight = new double[bars];
            var hasCand = new bool[bars];
            foreach (var c in cands) hasCand[Math.Min(bars - 1, (int)((c.Seconds - first) / barSec))] = true;
            double sum = 0;
            int used = 0;
            for (var b = 0; b < bars; b++)
            {
                var e = env.MeanEnergy(first + b * barSec, first + (b + 1) * barSec);
                weight[b] = 0.40 + 1.20 * e;
                if (hasCand[b]) { sum += weight[b]; used++; }
            }

            var norm = used > 0 ? used / sum : 1.0;
            for (var b = 0; b < bars; b++) weight[b] = Clamp(weight[b] * norm, 0.35, 1.55);

            var chosen = new SortedList<double, Cand>();
            var carry = 0.0;
            var ci = 0;
            for (var b = 0; b < bars; b++)
            {
                var start = first + b * barSec - 1e-6;
                var end = start + barSec;
                var inBar = new List<Cand>();
                while (ci < cands.Count && cands[ci].Seconds < end)
                {
                    if (cands[ci].Seconds >= start) inBar.Add(cands[ci]);
                    ci++;
                }

                if (inBar.Count == 0) { carry = 0; continue; }
                var budget = target * weight[b] * barSec + carry;
                var n = (int)Math.Floor(budget + 0.5);
                var picked = 0;
                foreach (var c in inBar.OrderByDescending(c => c.Salience))
                {
                    if (picked >= n) break;
                    if (!Fits(chosen, c, minGap, spb, d)) continue;
                    chosen.Add(c.Beat, c);
                    c.Selected = true;
                    picked++;
                }

                carry = Clamp(budget - picked, -2.0, 2.0);
            }

            return chosen.Values.ToList();
        }

        private static bool Fits(SortedList<double, Cand> chosen, Cand c, double minGap, double spb, int d)
        {
            if (chosen.ContainsKey(c.Beat)) return false;
            var keys = chosen.Keys;
            var idx = LowerBound(keys, c.Beat);
            Cand prev = idx > 0 ? chosen.Values[idx - 1] : null;
            Cand next = idx < keys.Count ? chosen.Values[idx] : null;
            if (prev != null && c.Seconds - prev.Seconds < minGap) return false;
            if (next != null && next.Seconds - c.Seconds < minGap) return false;

            // Limit runs of fast gaps (< 1/2 beat): count the run this note would create.
            var fast = 0.5 - 1e-6;
            var run = 0;
            var times = new List<double>();
            for (var k = Math.Max(0, idx - MaxFastRun[d] - 2); k < idx; k++) times.Add(keys[k]);
            times.Add(c.Beat);
            for (var k = idx; k < Math.Min(keys.Count, idx + MaxFastRun[d] + 2); k++) times.Add(keys[k]);
            var maxRun = 0;
            for (var k = 1; k < times.Count; k++)
            {
                if (times[k] - times[k - 1] < fast) { run++; maxRun = Math.Max(maxRun, run); }
                else run = 0;
            }

            return maxRun <= MaxFastRun[d];
        }

        private static int LowerBound(IList<double> keys, double value)
        {
            int lo = 0, hi = keys.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (keys[mid] < value) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        // ------------------------------------------------------------------ 4) doubles

        private static void ScoreDoubles(List<Cand> selected)
        {
            // Rank by loudness and strength inside each sound class: the same sound at the same loudness gets the same
            // score wherever it occurs.
            foreach (var group in selected.GroupBy(c => c.Class))
            {
                var items = group.ToList();
                var byLoud = items.Select(c => c.LoudDb + 6.0 * c.Strength).OrderBy(v => v).ToList();
                foreach (var c in items)
                {
                    var v = c.LoudDb + 6.0 * c.Strength;
                    var rank = (double)LowerBound(byLoud, v + 1e-9) / Math.Max(1, byLoud.Count);
                    var classFactor = c.Class == 2 ? 0.45 : 1.0; // hats rarely carry a double
                    c.DoubleScore = classFactor * (0.55 * rank + 0.30 * Math.Min(1.2, c.Rel) / 1.2 + 0.15 * c.Metric);
                }
            }
        }

        // ------------------------------------------------------------------ 5-7) hands, directions, positions

        private sealed class HandState
        {
            public bool NextFore = true;
            public double LastBeat = double.NegativeInfinity;
            public int LastDir = -1;       // left-hand frame
            public int LastX = 1, LastY = 0; // left-hand frame
            public bool Any;
        }

        private static List<Note> Place(List<Timing> timings, List<double> doubleScores, double threshold,
            List<Cand> cands, double bpm, int d, Config cfg, Random rng, Envelope env, HandState[] start = null)
        {
            var spb = 60.0 / bpm;
            var notes = new List<Note>();
            var hands = start ?? new[] { new HandState(), new HandState() };
            // The first single goes to the hand that swung less recently (left hand on a fresh map).
            var lastSingle = hands[0].LastBeat >= hands[1].LastBeat && hands[0].Any ? 0 : 1;
            var horizontal = 0;
            var total = 0;
            var handMin = HandMinSeconds[d];
            var dblGap = Math.Max(DoubleGapBeats[d], DoubleGapSeconds[d] / spb);

            // weak-sound threshold for dots
            var dotCut = cfg.Dots && cands != null && cands.Count > 8 ? Percentile(cands.Select(c => c.Salience), 0.12) : -1;

            for (var i = 0; i < timings.Count; i++)
            {
                var t = timings[i];
                var prevGap = i > 0 ? t.Beat - timings[i - 1].Beat : 99;
                var nextGap = i + 1 < timings.Count ? timings[i + 1].Beat - t.Beat : 99;
                var wantsDouble = doubleScores[i] >= threshold && prevGap >= dblGap - 1e-6 && nextGap >= dblGap - 1e-6;
                var canL = (t.Beat - hands[0].LastBeat) * spb >= handMin - 1e-6;
                var canR = (t.Beat - hands[1].LastBeat) * spb >= handMin - 1e-6;

                var aligned = hands[0].NextFore == hands[1].NextFore;
                // Parity-split double (one hand up, one down): fine on Hard and above when both hands had time.
                var rest = d >= 3 ? 0.5 : 0.75;
                var restedL = (t.Beat - hands[0].LastBeat) >= rest - 1e-6;
                var restedR = (t.Beat - hands[1].LastBeat) >= rest - 1e-6;
                if (wantsDouble && canL && canR && (aligned || (d >= 2 && restedL && restedR)))
                {
                    var pair = PlaceDouble(hands, t.Beat, spb, rng);
                    pair[0].Strength = pair[1].Strength = t.Strength;
                    notes.AddRange(pair);
                    total += 2;
                    continue;
                }

                // single
                var hand = 1 - lastSingle;
                // After a long pause both hands are free: start with the hand whose parity was waiting longer.
                if (!(hand == 0 ? canL : canR)) hand = 1 - hand;
                if (!(hand == 0 ? canL : canR)) continue; // both hands too busy: skip this timing

                var slow = (t.Beat - hands[hand].LastBeat) >= 1.5;
                var dot = cfg.Dots && cands != null && cands[i].Salience <= dotCut && prevGap >= 0.5 && nextGap >= 0.5 && !slow;
                var allowHoriz = total > 8 && horizontal < cfg.HorizontalPercent / 100.0 * total && prevGap >= 0.5 && nextGap >= 0.5;
                var note = PlaceSingle(hands[hand], hand, t.Beat, spb, dot, allowHoriz, slow, rng);
                note.Strength = t.Strength;
                if (note.Dir == 2 || note.Dir == 3) horizontal++;
                notes.Add(note);
                total++;
                lastSingle = hand;
            }

            for (var i = 0; i < notes.Count; i++) notes[i].Index = i;
            return notes;
        }

        private static Note PlaceSingle(HandState h, int color, double beat, double spb, bool dot, bool allowHoriz, bool slow, Random rng)
        {
            int dir;
            if (dot)
            {
                dir = 8;
            }
            else
            {
                dir = PickDir(h, allowHoriz, slow, rng, null);
            }

            var flowDir = dir == 8 ? (h.LastDir < 0 ? (h.NextFore ? 1 : 0) : Reverse(h.LastDir)) : dir;
            var (x, y) = PickPosition(h, flowDir, dir == 8, beat, spb, slow, rng);
            Commit(h, beat, flowDir, x, y);
            return ToNote(beat, color, x, y, dir);
        }

        private static Note[] PlaceDouble(HandState[] hands, double beat, double spb, Random rng)
        {
            // Directions are picked per hand (left-hand frame, the right hand is mirrored); a pair is accepted only if the
            // notes do not cross and the swing end points do not run into each other.
            for (var attempt = 0; attempt < 40; attempt++)
            {
                var dl = PickDir(hands[0], false, false, rng, null);
                var dr = PickDir(hands[1], false, false, rng, null);
                var (xl, yl) = PickPosition(hands[0], dl, false, beat, spb, false, rng);
                var (xr, yr) = PickPosition(hands[1], dr, false, beat, spb, false, rng);
                // Doubles look and play best on the same row.
                if (yl != yr)
                {
                    var y = Math.Min(yl, yr);
                    if (y == 1) y = 0;
                    yl = yr = y;
                }

                var gl = ToNote(beat, 0, xl, yl, dl);
                var gr = ToNote(beat, 1, xr, yr, dr);
                if (gl.X >= gr.X) continue;
                if (gl.X + DirDx[gl.Dir] >= gr.X + DirDx[gr.Dir]) continue; // swings must not run into each other
                if (gl.Y == 1 && (gl.X == 1 || gl.X == 2)) continue;
                if (gr.Y == 1 && (gr.X == 1 || gr.X == 2)) continue;
                Commit(hands[0], beat, dl, xl, yl);
                Commit(hands[1], beat, dr, xr, yr);
                gl.Double = gr.Double = true;
                return new[] { gl, gr };
            }

            // Fallback: plain vertical double on the outer lanes (each hand keeps its own parity).
            var vl = hands[0].NextFore ? 1 : 0;
            var vr = hands[1].NextFore ? 1 : 0;
            Commit(hands[0], beat, vl, 0, 0);
            Commit(hands[1], beat, vr, 0, 0);
            var a = ToNote(beat, 0, 0, 0, vl);
            var b = ToNote(beat, 1, 0, 0, vr);
            a.Double = b.Double = true;
            return new[] { a, b };
        }

        /// <summary>Direction in the left-hand frame for the hand's next swing.</summary>
        private static int PickDir(HandState h, bool allowHoriz, bool slow, Random rng, int[] exclude)
        {
            var set = h.NextFore ? ForeDirs : BackDirs;
            var weights = (double[])(h.NextFore ? ForeWeights : BackWeights).Clone();
            var limit = slow ? 90.0 : 45.0;
            for (var k = 0; k < set.Length; k++)
            {
                var dir = set[k];
                if ((dir == 2 || dir == 3) && !allowHoriz) weights[k] = 0;
                if (h.LastDir >= 0 && AngleBetween(dir, Reverse(h.LastDir)) > limit + 1e-6) weights[k] = 0;
                if (exclude != null && Array.IndexOf(exclude, dir) >= 0) weights[k] = 0;
            }

            if (weights.Sum() <= 0) return h.NextFore ? 1 : 0;
            return set[Weighted(weights, rng)];
        }

        /// <summary>Position in the left-hand frame: lanes 0 (outer) and 1 (inner), rows 0-2. No middle row on lane 1.</summary>
        private static (int x, int y) PickPosition(HandState h, int dir, bool dot, double beat, double spb, bool slow, Random rng)
        {
            var options = new List<(int x, int y, double w)>();
            void Add(int x, int y, double w) { if (w > 0 && !(y == 1 && x == 1)) options.Add((x, y, w)); }

            switch (dot ? -1 : dir)
            {
                case 1: // Down
                    Add(0, 0, 0.35); Add(1, 0, 0.45); Add(0, 1, 0.12); Add(0, 2, slow ? 0.08 : 0.02); Add(1, 2, slow ? 0.05 : 0.0);
                    break;
                case 7: // DownRight (inward forehand)
                    Add(0, 0, 0.55); Add(1, 0, 0.20); Add(0, 1, 0.20); Add(0, 2, 0.05);
                    break;
                case 6: // DownLeft (outward forehand)
                    Add(1, 0, 0.60); Add(0, 0, 0.15); Add(1, 2, 0.15); Add(0, 1, 0.10);
                    break;
                case 3: // Right (inward forehand, horizontal)
                    Add(0, 0, 0.6); Add(0, 1, 0.4);
                    break;
                case 0: // Up
                    Add(0, 0, 0.25); Add(1, 0, 0.30); Add(0, 1, 0.15); Add(0, 2, 0.12); Add(1, 2, 0.18);
                    break;
                case 4: // UpLeft (outward backhand)
                    Add(1, 0, 0.45); Add(1, 2, 0.15); Add(0, 1, 0.15); Add(0, 0, 0.10); Add(0, 2, 0.15);
                    break;
                case 5: // UpRight (inward backhand)
                    Add(0, 0, 0.45); Add(0, 1, 0.30); Add(0, 2, 0.25);
                    break;
                case 2: // Left (outward backhand, horizontal)
                    Add(1, 0, 0.7); Add(1, 2, 0.3);
                    break;
                default: // dot
                    Add(h.LastX, 0, 0.6); Add(1 - h.LastX, 0, 0.4);
                    break;
            }

            // Keep the hand's movement small when the swing comes quickly (BSMG: 1 lane = least intense, 2 = standard).
            var quick = h.Any && (beat - h.LastBeat) < 1.0;
            for (var k = 0; k < options.Count; k++)
            {
                var o = options[k];
                var dist = Math.Abs(o.x - h.LastX) + Math.Abs(o.y - h.LastY) * 0.7;
                var w = o.w;
                if (quick && dist > 1.6) w *= 0.25;
                if (h.Any && o.x == h.LastX && o.y == h.LastY) w *= 0.9;
                options[k] = (o.x, o.y, w);
            }

            if (options.Count == 0) return (h.LastX, 0);
            var pick = Weighted(options.Select(o => o.w).ToArray(), rng);
            return (options[pick].x, options[pick].y);
        }

        private static void Commit(HandState h, double beat, int flowDir, int x, int y)
        {
            h.LastBeat = beat;
            h.LastDir = flowDir;
            h.LastX = x;
            h.LastY = y;
            h.NextFore = !h.NextFore;
            h.Any = true;
        }

        /// <summary>Left-hand frame -> real note (mirrors the right hand).</summary>
        private static Note ToNote(double beat, int color, int x, int y, int dir)
        {
            if (color == 1) { x = 3 - x; dir = MirrorDir[dir]; }
            return new Note { Beat = beat, Color = color, X = x, Y = y, Dir = dir };
        }

        // ------------------------------------------------------------------ 8) chains

        private static void AddChains(Result result, List<Cand> all, List<Cand> selected, double bpm, int d, Config cfg)
        {
            var slices = cfg.ChainSlices > 0 ? cfg.ChainSlices : AutoChainSlices[d];
            if (d == 2) slices = Math.Min(slices, 2); // BSMG: Hard - sliders two notes long
            if (slices < 2) return;
            var notes = result.Notes;
            var maxChains = Math.Max(1, (int)(notes.Count * 0.04));
            var unselected = all.Where(c => !c.Selected).ToList();
            var byBeat = notes.GroupBy(n => n.Beat).ToDictionary(g => g.Key, g => g.Count());

            foreach (var n in notes)
            {
                if (result.Chains.Count >= maxChains) break;
                if (n.Double || n.Dir == 8 || n.Dir == 2 || n.Dir == 3) continue;
                // a quick after-hit (unselected onset) 1/16..~1/4 beat after the note
                var after = unselected.FirstOrDefault(c => c.Beat > n.Beat + 0.06 && c.Beat <= n.Beat + 0.30 && c.Strength >= 0.35f * n.Strength);
                if (after == null) continue;
                var nextAny = notes.Where(o => o.Beat > n.Beat + 1e-6).Select(o => o.Beat).DefaultIfEmpty(double.MaxValue).First();
                var nextSame = notes.Where(o => o.Color == n.Color && o.Beat > n.Beat + 1e-6).Select(o => o.Beat).DefaultIfEmpty(double.MaxValue).First();
                if (nextAny - n.Beat < 0.5 || nextSame - n.Beat < 1.0) continue;

                var len = slices >= 3 ? 2 : 1;
                var tx = n.X + DirDx[n.Dir] * len;
                var ty = n.Y + DirDy[n.Dir] * len;
                var laneOk = n.Color == 0 ? tx >= 0 && tx <= 1 : tx >= 2 && tx <= 3;
                if (!laneOk || ty < 0 || ty > 2)
                {
                    // try moving the head to the start of the swing (e.g. a down chain starts higher)
                    var hy = n.Y - DirDy[n.Dir] * len;
                    var hx = n.X - DirDx[n.Dir] * len;
                    var hxOk = n.Color == 0 ? hx >= 0 && hx <= 1 : hx >= 2 && hx <= 3;
                    if (!hxOk || hy < 0 || hy > 2 || (hy == 1 && (hx == 1 || hx == 2))) continue;
                    if (notes.Any(o => o != n && Math.Abs(o.Beat - n.Beat) < 1e-6 && o.X == hx && o.Y == hy)) continue;
                    n.X = hx; n.Y = hy;
                    tx = n.X + DirDx[n.Dir] * len;
                    ty = n.Y + DirDy[n.Dir] * len;
                }

                if (ty == 1 && (tx == 1 || tx == 2)) continue;
                var tailBeat = Math.Round(Math.Max(after.Beat, n.Beat + 0.125) * 8.0) / 8.0;
                if (tailBeat <= n.Beat) tailBeat = n.Beat + 0.125;
                result.Chains.Add(new Chain { Head = n, TailBeat = tailBeat, TailX = tx, TailY = ty, Slices = slices, Squish = 1f });
            }
        }

        // ------------------------------------------------------------------ 8) arcs

        private static void AddArcs(Result result, Envelope env, double bpm, int d)
        {
            var spb = 60.0 / bpm;
            var minGap = ArcMinGap[d];
            var chainHeads = new HashSet<Note>(result.Chains.Select(c => c.Head));
            var maxArcs = Math.Max(1, (int)(result.Notes.Count * 0.05));
            var lastArcEnd = new[] { double.NegativeInfinity, double.NegativeInfinity };
            var quiet = env.PercentileDb(0.35);

            for (var color = 0; color < 2; color++)
            {
                var hand = result.Notes.Where(n => n.Color == color).OrderBy(n => n.Beat).ToList();
                for (var i = 0; i + 1 < hand.Count; i++)
                {
                    if (result.Arcs.Count >= maxArcs) return;
                    var a = hand[i];
                    var b = hand[i + 1];
                    var gap = b.Beat - a.Beat;
                    if (gap < minGap || gap > 8.0) continue;
                    if (a.Dir == 8 || b.Dir == 8 || chainHeads.Contains(a) || chainHeads.Contains(b)) continue;
                    if (a.Beat < lastArcEnd[color] + 2.0) continue;
                    // Sustained sound between the two swings: no drop into silence, no strong new attack in between.
                    var t0 = (a.Beat + 0.25) * spb;
                    var t1 = (b.Beat - 0.1) * spb;
                    if (t1 <= t0) continue;
                    var minDb = env.MinDb(t0, t1);
                    var startDb = env.PeakDb(a.Beat * spb - 0.01, a.Beat * spb + 0.08);
                    if (minDb < quiet || minDb < startDb - 8.0) continue;
                    var others = result.Notes.Count(n => n.Color != color && n.Beat > a.Beat && n.Beat < b.Beat);
                    if (others > Math.Max(1, (int)(gap / 0.5))) continue; // busy other hand: arc would distract
                    result.Arcs.Add(new Arc { Head = a, Tail = b });
                    lastArcEnd[color] = b.Beat;
                }
            }
        }

        // ------------------------------------------------------------------ 8) walls

        private static void AddWalls(
            Result result, Envelope env, double bpm, int d,
            double rangeMin, double rangeMax, Config cfg)
        {
            if (result.Notes.Count < 16 || bpm <= 0)
                return;

            var spb = 60.0 / bpm;
            var songEnd = env.LengthSeconds / spb;
            var endLimit = Math.Min(rangeMax, songEnd);
            var mode = Clamp(cfg.WallPlacement, 0, 2);

            var fullSong =
                rangeMin <= 1e-6 &&
                rangeMax >= songEnd - 1e-6;

            if ((mode == 1 || mode == 2) && fullSong)
            {
                AddInsideWalls(
                    result, env, bpm, d,
                    rangeMin, endLimit, mode == 2);
            }

            if (mode == 0 || mode == 2)
            {
                AddOutsideWalls(
                    result, env, bpm,
                    rangeMin, endLimit, mode == 2);
            }

            result.Walls.Sort(
                (a, b) => a.Beat.CompareTo(b.Beat));
        }

        private static void AddOutsideWalls(
            Result result, Envelope env, double bpm,
            double rangeMin, double endLimit, bool mixed)
        {
            var spb = 60.0 / bpm;
            var first = result.Notes[0].Beat;
            var last = result.Notes[result.Notes.Count - 1].Beat;

            var bars = (int)Math.Ceiling(
                (last - first) / 4.0);

            var high = new bool[Math.Max(1, bars)];
            var energies = new double[high.Length];

            for (var b = 0; b < high.Length; b++)
            {
                energies[b] = env.MeanEnergy(
                    (first + b * 4) * spb,
                    (first + (b + 1) * 4) * spb);
            }

            var cut = Math.Max(
                0.6, Percentile(energies, 0.70));

            for (var b = 0; b < high.Length; b++)
                high[b] = energies[b] >= cut;

            var lastWall = double.NegativeInfinity;
            var side = 0;

            foreach (var n in result.Notes.Where(n => n.Double))
            {
                var bar = (int)((n.Beat - first) / 4.0);

                if (bar < 0 || bar >= high.Length || !high[bar])
                    continue;

                if (n.Beat - lastWall < 4.0)
                    continue;

                var start = n.Beat + 0.25;
                const double duration = 1.5;

                if (start < rangeMin)
                    continue;

                if (start + duration > endLimit)
                    break;

                if (mixed)
                {
                    var padding = 0.5 / spb;

                    var nearby = result.Walls.Any(w =>
                        w.Beat + w.Duration >= start - padding &&
                        w.Beat <= start + duration + padding);

                    if (nearby)
                        continue;
                }

                result.Walls.Add(new Wall
                {
                    Beat = start,
                    Duration = duration,
                    X = side == 0 ? -1 : 4,
                    Y = 0,
                    Width = 1,
                    Height = 5
                });

                if (bar == 0 || !high[Math.Max(0, bar - 1)])
                {
                    result.Walls.Add(new Wall
                    {
                        Beat = start,
                        Duration = duration,
                        X = side == 0 ? 4 : -1,
                        Y = 0,
                        Width = 1,
                        Height = 5
                    });
                }

                side = 1 - side;
                lastWall = n.Beat;
            }
        }

        private static void AddInsideWalls(
            Result result, Envelope env, double bpm, int d,
            double rangeMin, double endLimit, bool mixed)
        {
            var spb = 60.0 / bpm;
            var padding = 0.5 / spb;

            var first = Math.Max(
                rangeMin,
                result.Notes[0].Beat);

            var last = Math.Min(
                endLimit,
                result.Notes[result.Notes.Count - 1].Beat);

            // Search rhythmically aligned quarter-beat positions.
            const double step = 0.25;

            // Shorter walls are allowed when longer ones do not fit.
            // Minimum physical duration remains 0.5 seconds.
            var durations = new[]
            {
                2.0, 1.5, 1.0, 0.75, 0.5
            };

            var minSpacing = Math.Max(
                mixed ? 16.0 : 8.0,
                2.5 / spb);

            var side = 0;
            var nextAllowed = first;

            var startBeat = Math.Ceiling(
                (first + padding) / step) * step;

            for (var beat = startBeat;
                 beat + padding < last;
                 beat += step)
            {
                if (beat < nextAllowed)
                    continue;

                // Prefer audible sections.
                var energy = env.MeanEnergy(
                    beat * spb,
                    (beat + 1.0) * spb);

                if (energy < 0.25)
                    continue;

                var placed = false;

                foreach (var duration in durations)
                {
                    if (duration * spb < 0.5)
                        continue;

                    if (beat + duration + padding > last)
                        continue;

                    for (var attempt = 0; attempt < 2; attempt++)
                    {
                        var chosenSide = (side + attempt) % 2;
                        var x = chosenSide == 0 ? 0 : 3;

                        if (!CanPlaceInsideWall(
                            result, beat, duration,
                            x, bpm, endLimit))
                            continue;

                        result.Walls.Add(new Wall
                        {
                            Beat = beat,
                            Duration = duration,
                            X = x,
                            Y = 0,
                            Width = 1,
                            Height = 5
                        });

                        side = 1 - chosenSide;

                        nextAllowed = beat +
                            duration + minSpacing;

                        placed = true;
                        break;
                    }

                    if (placed)
                        break;
                }
            }
        }


        private static bool CanPlaceInsideWall(
            Result result, double start, double duration,
            int x, double bpm, double endLimit)
        {
            if (x != 0 && x != 3)
                return false;

            var spb = 60.0 / bpm;

            // Conservative clearance heuristic, in seconds.
            const double clearanceSeconds = 0.5;

            if (duration * spb < 0.5)
                return false;

            var padding = clearanceSeconds / spb;
            var from = start - padding;
            var to = start + duration + padding;

            if (from < 0 || to > endLimit)
                return false;

            bool TouchesLane(int a, int b)
            {
                return Math.Min(a, b) <= x &&
                       Math.Max(a, b) >= x;
            }

            // Reject notes occupying the wall lane or whose
            // approximate swing crosses that lane.
            foreach (var note in result.Notes)
            {
                if (note.Beat < from || note.Beat > to)
                    continue;

                var dir = Clamp(note.Dir, 0, 8);
                var dx = DirDx[dir];

                if (TouchesLane(note.X - dx, note.X + dx))
                    return false;
            }

            // Conservative: reject overlapping arcs on the
            // wall's side, including curved trajectories.
            var color = x == 0 ? 0 : 1;

            foreach (var arc in result.Arcs)
            {
                if (arc.Tail.Beat < from || arc.Head.Beat > to)
                    continue;

                if (arc.Head.Color == color ||
                    TouchesLane(arc.Head.X, arc.Tail.X))
                    return false;
            }

            // Reject overlapping chains on the same side.
            foreach (var chain in result.Chains)
            {
                if (chain.TailBeat < from || chain.Head.Beat > to)
                    continue;

                if (chain.Head.Color == color ||
                    TouchesLane(chain.Head.X, chain.TailX))
                    return false;
            }

            // Do not place overlapping or rapidly alternating walls.
            foreach (var wall in result.Walls)
            {
                if (wall.Beat + wall.Duration < from ||
                    wall.Beat > to)
                    continue;

                return false;
            }

            return true;
        }


        // ------------------------------------------------------------------ summary

        private static string Summarize(Result r, Envelope env, double bpm)
        {
            var notes = r.Notes.Count;
            var inDoubles = r.Notes.Count(n => n.Double);
            var span = notes > 1 ? (r.Notes[notes - 1].Beat - r.Notes[0].Beat) * 60.0 / bpm : 0;
            var nps = span > 0 ? notes / span : 0;
            var target = r.TargetNps > 0 ? $" (target {r.TargetNps:0.00})" : "";
            return $"{notes} notes, {(notes > 0 ? 100.0 * inDoubles / notes : 0):0}% in doubles, {nps:0.00} NPS{target}, "
                + $"{r.Notes.Count(n => n.Dir == 8)} dots, {r.Arcs.Count} arcs, {r.Chains.Count} chains, {r.Walls.Count} walls";
        }

        // ------------------------------------------------------------------ helpers

        private static int Weighted(IList<double> weights, Random rng)
        {
            var total = 0.0;
            foreach (var w in weights) total += Math.Max(0, w);
            if (total <= 0) return 0;
            var r = rng.NextDouble() * total;
            for (var i = 0; i < weights.Count; i++)
            {
                r -= Math.Max(0, weights[i]);
                if (r <= 0) return i;
            }
            return weights.Count - 1;
        }

        internal static double Percentile(IEnumerable<double> values, double q)
        {
            var arr = values.ToArray();
            if (arr.Length == 0) return 0;
            Array.Sort(arr);
            var pos = Clamp(q, 0, 1) * (arr.Length - 1);
            var lo = (int)Math.Floor(pos);
            var hi = Math.Min(arr.Length - 1, lo + 1);
            return arr[lo] + (arr[hi] - arr[lo]) * (pos - lo);
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);
        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
        private static double Clamp01(double v) => Clamp(v, 0, 1);

        /// <summary>RMS envelope (25 ms frames) in dBFS plus a normalised 0..1 energy curve.</summary>
        private sealed class Envelope
        {
            private const double Frame = 0.025;
            private readonly double[] db;
            private readonly double[] energy;
            private readonly double[] prefix;
            private readonly double lo, hi;
            internal readonly double LengthSeconds;

            internal Envelope(float[] mono, int rate)
            {
                if (mono == null || rate <= 0 || mono.Length == 0)
                {
                    db = new double[1] { -60 };
                    energy = new double[1] { 0.5 };
                    prefix = new double[2] { 0, 0.5 };
                    LengthSeconds = 0;
                    return;
                }

                LengthSeconds = (double)mono.Length / rate;
                var n = Math.Max(1, (int)(LengthSeconds / Frame));
                var size = Math.Max(1, (int)(rate * Frame));
                db = new double[n];
                for (var f = 0; f < n; f++)
                {
                    double sum = 0;
                    var start = f * size;
                    var end = Math.Min(mono.Length, start + size);
                    for (var k = start; k < end; k++) sum += (double)mono[k] * mono[k];
                    var rms = Math.Sqrt(sum / Math.Max(1, end - start));
                    db[f] = 20.0 * Math.Log10(Math.Max(1e-6, rms));
                }

                var audible = db.Where(v => v > -60).ToArray();
                lo = audible.Length > 0 ? Percentile(audible, 0.10) : -60;
                hi = audible.Length > 0 ? Percentile(audible, 0.95) : 0;

                // Energy: dB normalised to the song and smoothed over +-1 s.
                var raw = db.Select(v => Clamp01((v - lo) / Math.Max(3.0, hi - lo))).ToArray();
                var radius = (int)(1.0 / Frame);
                var pre = new double[n + 1];
                for (var f = 0; f < n; f++) pre[f + 1] = pre[f] + raw[f];
                energy = new double[n];
                for (var f = 0; f < n; f++)
                {
                    var a = Math.Max(0, f - radius);
                    var b = Math.Min(n, f + radius + 1);
                    energy[f] = (pre[b] - pre[a]) / (b - a);
                }

                prefix = new double[n + 1];
                for (var f = 0; f < n; f++) prefix[f + 1] = prefix[f] + energy[f];
            }

            private int Index(double seconds) => (int)Clamp(Math.Floor(seconds / Frame), 0, db.Length - 1);

            internal double PeakDb(double t0, double t1)
            {
                var a = Index(t0);
                var b = Math.Max(a, Index(t1));
                var m = double.MinValue;
                for (var f = a; f <= b; f++) m = Math.Max(m, db[f]);
                return m;
            }

            internal double MinDb(double t0, double t1)
            {
                // smoothed over 100 ms so the gap between two syllables does not count as silence
                var a = Index(t0);
                var b = Math.Max(a, Index(t1));
                var m = double.MaxValue;
                for (var f = a; f <= b; f++)
                {
                    double s = 0;
                    var c = 0;
                    for (var k = Math.Max(0, f - 2); k <= Math.Min(db.Length - 1, f + 2); k++) { s += db[k]; c++; }
                    m = Math.Min(m, s / c);
                }
                return m;
            }

            internal double PercentileDb(double q) => Percentile(db.Where(v => v > -60), q);

            internal double MeanEnergy(double t0, double t1)
            {
                var a = Index(t0);
                var b = Math.Max(a + 1, Math.Min(energy.Length, Index(t1) + 1));
                return (prefix[b] - prefix[a]) / (b - a);
            }
        }
    }
}
