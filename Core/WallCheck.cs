using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Beatmap.Base;

namespace AutoMapper.Core
{
    /// <summary>
    /// Read-only wall checks for standard grid geometry.
    /// Conservative warnings, not a full gameplay simulation.
    /// All timing comparisons are in seconds.
    /// </summary>
    internal static class WallCheck
    {
        private const double ClearanceSeconds = 0.5;
        private const double Eps = 0.0001;

        private static readonly int[] Dx =
            { 0, 0, -1, 1, -1, 1, -1, 1, 0 };

        internal sealed class Report
        {
            public int InsideWalls;
            public int OutsideWalls;
            public int InvalidWalls;
            public int NoteConflicts;
            public int ArcWarnings;
            public int ChainWarnings;
            public int BlockingPairs;
            public int ClearanceWarnings;
        }

        private static bool IsInside(BaseObstacle w)
        {
            return w.PosX < 4 &&
                   w.PosX + w.Width > 0;
        }

        private static bool Valid(BaseObstacle w)
        {
            return w.Width > 0 &&
                   w.Height > 0 &&
                   w.DurationSongBpmTime > 0 &&
                   !float.IsNaN(w.DurationSongBpmTime) &&
                   !float.IsInfinity(w.DurationSongBpmTime) &&
                   !float.IsNaN(w.SongBpmTime) &&
                   !float.IsInfinity(w.SongBpmTime);
        }

        private static bool Overlap(
            double a0, double a1,
            double b0, double b1)
        {
            return a0 <= b1 + Eps &&
                   b0 <= a1 + Eps;
        }

        private static bool Contains(
            BaseObstacle w, int x, int y)
        {
            return x >= w.PosX &&
                   x < w.PosX + w.Width &&
                   y >= w.PosY &&
                   y < w.PosY + w.Height;
        }

        private static bool TouchesLane(
            BaseObstacle w, int x0, int x1)
        {
            return Math.Min(x0, x1) < w.PosX + w.Width &&
                   Math.Max(x0, x1) >= w.PosX;
        }

        private static bool TouchesRow(
            BaseObstacle w, int y0, int y1)
        {
            return Math.Min(y0, y1) < w.PosY + w.Height &&
                   Math.Max(y0, y1) >= w.PosY;
        }

        internal static Report Run(
            IList<BaseNote> notes,
            IList<BaseArc> arcs,
            IList<BaseChain> chains,
            IList<BaseObstacle> walls,
            double bpm)
        {
            var r = new Report();

            if (bpm <= 0)
                return r;

            var spb = 60.0 / bpm;

            var inner = walls
                .Where(w => Valid(w) && IsInside(w))
                .ToList();

            r.InsideWalls = walls.Count(IsInside);
            r.OutsideWalls = walls.Count - r.InsideWalls;
            r.InvalidWalls = walls.Count(w => !Valid(w));

            foreach (var w in inner)
            {
                var start = w.SongBpmTime * spb;
                var end = start + w.DurationSongBpmTime * spb;

                var from = start - ClearanceSeconds;
                var to = end + ClearanceSeconds;

                // Direct note conflicts and nearby swing warnings.
                foreach (var n in notes)
                {
                    var t = n.SongBpmTime * spb;

                    if (t < from - Eps || t > to + Eps)
                        continue;

                    if (Overlap(t, t, start, end) &&
                        Contains(w, n.PosX, n.PosY))
                    {
                        r.NoteConflicts++;
                        continue;
                    }

                    var dir = n.CutDirection;
                    var dx = dir >= 0 && dir <= 8
                        ? Dx[dir] : 0;

                    if (TouchesLane(
                            w, n.PosX - dx, n.PosX + dx))
                    {
                        r.ClearanceWarnings++;
                    }
                }

                // Arc endpoint bounding-box approximation.
                foreach (var a in arcs)
                {
                    var a0 = a.SongBpmTime * spb;
                    var a1 = a.TailSongBpmTime * spb;

                    if (!Overlap(
                        Math.Min(a0, a1),
                        Math.Max(a0, a1),
                        from, to))
                        continue;

                    var sameSide =
                        (a.Color == 0 &&
                         w.PosX < 2) ||
                        (a.Color == 1 &&
                         w.PosX + w.Width > 2);

                    if (sameSide ||
                        (TouchesLane(w, a.PosX, a.TailPosX) &&
                         TouchesRow(w, a.PosY, a.TailPosY)))
                    {
                        r.ArcWarnings++;
                    }
                }

                // Chain endpoint bounding-box approximation.
                foreach (var c in chains)
                {
                    var c0 = c.SongBpmTime * spb;
                    var c1 = c.TailSongBpmTime * spb;

                    if (!Overlap(
                        Math.Min(c0, c1),
                        Math.Max(c0, c1),
                        from, to))
                        continue;

                    var sameSide =
                        (c.Color == 0 &&
                         w.PosX < 2) ||
                        (c.Color == 1 &&
                         w.PosX + w.Width > 2);

                    if (sameSide ||
                        (TouchesLane(w, c.PosX, c.TailPosX) &&
                         TouchesRow(w, c.PosY, c.TailPosY)))
                    {
                        r.ChainWarnings++;
                    }
                }
            }

            // Opposing full-height walls with overlapping times.
            for (var i = 0; i < inner.Count; i++)
            {
                var a = inner[i];

                if (a.PosY > 0 || a.PosY + a.Height < 3)
                    continue;

                var a0 = a.SongBpmTime * spb;
                var a1 = a0 + a.DurationSongBpmTime * spb;

                // One wall occupying both halves.
                if (a.PosX < 2 && a.PosX + a.Width > 2)
                    r.BlockingPairs++;

                for (var j = i + 1; j < inner.Count; j++)
                {
                    var b = inner[j];

                    if (b.PosY > 0 ||
                        b.PosY + b.Height < 3)
                        continue;

                    var b0 = b.SongBpmTime * spb;
                    var b1 = b0 +
                        b.DurationSongBpmTime * spb;

                    if (!Overlap(a0, a1, b0, b1))
                        continue;

                    var aLeft = a.PosX < 2;
                    var aRight = a.PosX + a.Width > 2;
                    var bLeft = b.PosX < 2;
                    var bRight = b.PosX + b.Width > 2;

                    if ((aLeft && bRight) ||
                        (aRight && bLeft))
                    {
                        r.BlockingPairs++;
                    }
                }
            }

            return r;
        }

        internal static string Format(Report r, Func<string, string> translate = null)
        {
            string T(string key) => translate == null ? key : translate(key);
            var sb = new StringBuilder();

            string Flag(int count) =>
                count == 0
                    ? "<color=#7fd67f>OK</color>  "
                    : "<color=#ffb347>WARN</color>";

            sb.AppendLine("<b>" + T("Wall Check") + "</b>");

            sb.AppendLine(
                $"{T("Inside Grid")}: {r.InsideWalls} | " +
                $"{T("Outside Grid")}: {r.OutsideWalls}");

            sb.AppendLine(
                $"{Flag(r.InvalidWalls)} {T("Invalid walls")}: " +
                r.InvalidWalls);

            sb.AppendLine(
                $"{Flag(r.NoteConflicts)} {T("Note / wall conflicts")}: " +
                r.NoteConflicts);

            sb.AppendLine(
                $"{Flag(r.ArcWarnings)} {T("Arc / wall warnings")}: " +
                r.ArcWarnings);

            sb.AppendLine(
                $"{Flag(r.ChainWarnings)} {T("Chain / wall warnings")}: " +
                r.ChainWarnings);

            sb.AppendLine(
                $"{Flag(r.BlockingPairs)} {T("Blocking wall pairs")}: " +
                r.BlockingPairs);

            sb.Append(
                $"{Flag(r.ClearanceWarnings)} {T("Wall clearance warnings")}: " +
                r.ClearanceWarnings);

            return sb.ToString();
        }
    }
}