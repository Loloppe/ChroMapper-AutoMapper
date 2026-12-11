using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AutoMapper.Core
{
    /// <summary>
    /// Read-only quality check of a difficulty (same rules as Tools\check-map.py):
    /// crossovers, double share, parity, vision blocks, overlapping notes, horizontals, rhythm, NPS and JD
    /// against the BSMG ranges. Pure code: the caller passes plain note data.
    /// </summary>
    internal static class MapCheck
    {
        internal struct N
        {
            public double Beat;    // song-BPM beats
            public double Seconds;
            public int X, Y, Color, Dir;
        }

        internal sealed class Report
        {
            public int Notes, Doubles, SeqCross, DoubleCross, ParityErrors, ParityResets, VisionBlocks, Overlaps, Dots;
            public double DoubleSharePct, HorizontalPct, NpsSong, NpsMapped, PeakNps2, PeakNps8, Jd, Njs, Offset;
            public readonly List<double> ParityErrorBeats = new List<double>();
            public readonly Dictionary<string, double> Rhythm = new Dictionary<string, double>();
            public int Difficulty = -1;
        }

        private static readonly int[] Dx = { 0, 0, -1, 1, -1, 1, -1, 1, 0 };
        private static readonly int[][] Fore = { new[] { 1, 6, 7, 3 }, new[] { 1, 6, 7, 2 } };
        private static readonly int[][] Back = { new[] { 0, 4, 5, 2 }, new[] { 0, 4, 5, 3 } };
        private const double Eps = 0.02;

        internal static Report Run(IList<N> input, double songSeconds, float njs, float offset, float bpm, int difficulty)
        {
            var r = new Report { Difficulty = difficulty, Njs = njs, Offset = offset };
            var notes = input.OrderBy(n => n.Beat).ThenBy(n => n.Color).ToList();
            r.Notes = notes.Count;
            r.Jd = JumpDistance.Distance(njs, bpm, offset);
            if (notes.Count == 0) return r;

            // groups (same beat) -> doubles
            var groups = new List<List<N>>();
            foreach (var n in notes)
            {
                if (groups.Count > 0 && Math.Abs(n.Beat - groups[groups.Count - 1][0].Beat) <= Eps) groups[groups.Count - 1].Add(n);
                else groups.Add(new List<N> { n });
            }

            var inDouble = 0;
            foreach (var g in groups)
            {
                var reds = g.Where(n => n.Color == 0).ToList();
                var blues = g.Where(n => n.Color == 1).ToList();
                if (reds.Count == 0 || blues.Count == 0) continue;
                r.Doubles++;
                inDouble += g.Count;
                foreach (var a in reds)
                foreach (var b in blues)
                    if (a.X >= b.X || a.X + Dx[Dir(a.Dir)] >= b.X + Dx[Dir(b.Dir)]) r.DoubleCross++;
            }

            r.DoubleSharePct = 100.0 * inDouble / notes.Count;

            // sequential crossovers: every red/blue pair 0 < dt <= 0.5 beats with red right of blue
            var redList = notes.Where(n => n.Color == 0).ToList();
            var blueList = notes.Where(n => n.Color == 1).ToList();
            var j0 = 0;
            foreach (var a in redList)
            {
                while (j0 < blueList.Count && blueList[j0].Beat < a.Beat - 0.5 - 1e-6) j0++;
                for (var j = j0; j < blueList.Count && blueList[j].Beat <= a.Beat + 0.5 + 1e-6; j++)
                    if (Math.Abs(blueList[j].Beat - a.Beat) > Eps && a.X > blueList[j].X) r.SeqCross++;
            }

            // parity
            for (var c = 0; c < 2; c++)
            {
                char state = ' ';
                double prevT = double.NaN;
                foreach (var n in notes.Where(n => n.Color == c))
                {
                    char cur = Fore[c].Contains(n.Dir) ? 'F' : (Back[c].Contains(n.Dir) ? 'B' : ' ');
                    if (cur == ' ') cur = state == 'F' ? 'B' : 'F'; // dot continues the alternation
                    else if (state != ' ' && cur == state)
                    {
                        if (!double.IsNaN(prevT) && n.Seconds - prevT >= 2.0) r.ParityResets++;
                        else
                        {
                            r.ParityErrors++;
                            if (r.ParityErrorBeats.Count < 5) r.ParityErrorBeats.Add(Math.Round(n.Beat, 3));
                        }
                    }

                    state = cur;
                    prevT = n.Seconds;
                }
            }

            // overlaps
            var seen = new HashSet<(long, int, int)>();
            foreach (var n in notes)
                if (!seen.Add(((long)Math.Round(n.Beat / Eps), n.X, n.Y))) r.Overlaps++;

            // vision blocks: middle-row centre note, followed within 0.5 s by a note on that half (or centre)
            var beatEps = Eps * 60.0 / Math.Max(1f, bpm);
            for (var i = 0; i < notes.Count; i++)
            {
                var n = notes[i];
                if (n.Y != 1 || (n.X != 1 && n.X != 2)) continue;
                var left = n.X == 1;
                for (var j = i + 1; j < notes.Count; j++)
                {
                    var dt = notes[j].Seconds - n.Seconds;
                    if (dt <= beatEps) continue;
                    if (dt > 0.5) break;
                    if ((left && notes[j].X <= 1) || (!left && notes[j].X >= 2)) { r.VisionBlocks++; break; }
                }
            }

            r.HorizontalPct = 100.0 * notes.Count(n => n.Dir == 2 || n.Dir == 3) / notes.Count;
            r.Dots = notes.Count(n => n.Dir == 8);

            // rhythm
            var gaps = new List<double>();
            for (var i = 0; i + 1 < groups.Count; i++) gaps.Add(groups[i + 1][0].Beat - groups[i][0].Beat);
            double Share(double lo, double hi) => gaps.Count == 0 ? 0 : 100.0 * gaps.Count(g => g >= lo && g < hi) / gaps.Count;
            r.Rhythm["1/8"] = Share(0, 0.2);
            r.Rhythm["1/4"] = Share(0.2, 0.3);
            r.Rhythm["1/3"] = Share(0.3, 0.4);
            r.Rhythm["1/2"] = Share(0.4, 0.6);
            r.Rhythm["3/4"] = Share(0.6, 0.9);
            r.Rhythm["1"] = Share(0.9, 1.1);
            r.Rhythm[">1"] = Share(1.1, 1e9);

            // NPS
            var times = notes.Select(n => n.Seconds).ToList();
            var span = Math.Max(1e-6, times[times.Count - 1] - times[0]);
            r.NpsSong = songSeconds > 0 ? notes.Count / songSeconds : 0;
            r.NpsMapped = notes.Count / span;
            r.PeakNps2 = Peak(times, 2.0);
            r.PeakNps8 = Peak(times, 8.0);
            return r;
        }

        private static int Dir(int d) => d >= 0 && d <= 8 ? d : 8;

        private static double Peak(List<double> times, double window)
        {
            var best = 0.0;
            var j = 0;
            for (var i = 0; i < times.Count; i++)
            {
                while (times[i] - times[j] > window) j++;
                best = Math.Max(best, (i - j + 1) / window);
            }
            return best;
        }

        internal static string Format(Report r, Func<string, string> translate = null)
        {
            string T(string key) => translate == null ? key : translate(key);
            var ci = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            string Flag(bool ok) => ok ? "<color=#7fd67f>OK</color>  " : "<color=#ffb347>WARN</color>";
            sb.AppendLine($"{Flag(r.SeqCross == 0)} {T("Crossovers (≤0.5 beat)")}: {r.SeqCross}");
            sb.AppendLine($"{Flag(r.DoubleCross == 0)} {T("Crossing/converging doubles")}: {r.DoubleCross}");
            sb.AppendLine($"{Flag(r.DoubleSharePct <= 30)} {T("Notes in doubles")}: {r.DoubleSharePct.ToString("0.0", ci)} % ({r.Doubles} {T("doubles")})");
            sb.AppendLine($"{Flag(r.ParityErrors == 0)} {T("Parity errors")}: {r.ParityErrors}"
                + (r.ParityErrorBeats.Count > 0 ? " (" + T("beats") + " " + string.Join(", ", r.ParityErrorBeats.Select(b => b.ToString("0.###", ci))) + ")" : "")
                + $", {T("resets after ≥2 s pause")}: {r.ParityResets}");
            sb.AppendLine($"{Flag(r.VisionBlocks == 0)} {T("Vision blocks")}: {r.VisionBlocks}");
            sb.AppendLine($"{Flag(r.Overlaps == 0)} {T("Overlapping notes")}: {r.Overlaps}");
            sb.AppendLine($"{Flag(r.HorizontalPct <= 12)} {T("Horizontal swings")}: {r.HorizontalPct.ToString("0.0", ci)} %");
            if (r.Difficulty >= 0)
            {
                var d = r.Difficulty;
                double lo = Methods.FlowEngine.NpsMin(d), hi = Methods.FlowEngine.NpsMax(d);
                var nps = r.NpsSong > 0 ? r.NpsSong : r.NpsMapped;
                sb.AppendLine($"{Flag(nps >= lo && nps <= hi)} NPS: {r.NpsSong.ToString("0.00", ci)} ({T("song")}), {r.NpsMapped.ToString("0.00", ci)} ({T("mapped")}), {T("peak")} {r.PeakNps2.ToString("0.0", ci)} (2 s) / {r.PeakNps8.ToString("0.0", ci)} (8 s)  BSMG {lo.ToString("0.##", ci)}–{hi.ToString("0.##", ci)}");
                var jlo = JumpDistance.JdLo[d];
                var jhi = JumpDistance.JdHi[d];
                sb.AppendLine($"{Flag(r.Jd >= jlo && r.Jd <= jhi)} JD: {r.Jd.ToString("0.00", ci)} m (NJS {r.Njs.ToString("0.##", ci)}, {T("offset")} {r.Offset.ToString("0.###", ci)})  BSMG {jlo:0}–{jhi:0} m");
            }
            else
            {
                sb.AppendLine($"NPS: {r.NpsSong.ToString("0.00", ci)} ({T("song")}), {T("peak")} {r.PeakNps2.ToString("0.0", ci)} (2 s);  JD {r.Jd.ToString("0.00", ci)} m");
            }

            sb.AppendLine($"{T("Dot notes")}: {r.Dots}");
            sb.Append(T("Rhythm") + ": " + string.Join("  ", r.Rhythm.Where(kv => kv.Value >= 0.5).Select(kv => $"{kv.Key} {kv.Value.ToString("0", ci)}%")));
            return sb.ToString();
        }
    }
}
