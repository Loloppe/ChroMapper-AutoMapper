using System;
using System.Collections.Generic;
using System.Linq;
using Beatmap.Base;

namespace AutoMapper.Core
{
    /// <summary>
    /// Read-only structural checks for standard note attachments.
    /// Not a complete gameplay or modded-map validator.
    /// </summary>
    internal static class AttachmentCheck
    {
        private const double Eps = 0.0001;

        internal sealed class Report
        {
            public int InvalidArcs;
            public int InvalidChains;
        }

        internal static Report Run(
            IEnumerable<BaseNote> notes,
            IEnumerable<BaseArc> arcs,
            IEnumerable<BaseChain> chains)
        {
            var report = new Report();

            var index = notes
                .Where(n => n.Type == 0 || n.Type == 1)
                .ToLookup(n =>
                    (n.Type, n.PosX, n.PosY, n.CutDirection));

            bool HasNote(
                double beat, int x, int y,
                int color, int direction)
            {
                return index[(color, x, y, direction)]
                    .Any(n =>
                        Math.Abs(n.JsonTime - beat) < Eps);
            }

            foreach (var a in arcs)
            {
                if (!(a.TailJsonTime > a.JsonTime) ||
                    !HasNote(a.JsonTime, a.PosX, a.PosY,
                        a.Color, a.CutDirection) ||
                    !HasNote(a.TailJsonTime,
                        a.TailPosX, a.TailPosY,
                        a.Color, a.TailCutDirection))
                {
                    report.InvalidArcs++;
                }
            }

            foreach (var c in chains)
            {
                if (!(c.TailJsonTime > c.JsonTime) ||
                    c.SliceCount < 2 ||
                    !(c.Squish > 0) ||
                    !HasNote(c.JsonTime, c.PosX, c.PosY,
                        c.Color, c.CutDirection))
                {
                    report.InvalidChains++;
                }
            }

            return report;
        }

        internal static string Format(
            Report r,
            Func<string, string> translate = null)
        {
            string T(string key) =>
                translate == null ? key : translate(key);

            string Flag(int count) =>
                count == 0
                    ? "<color=#7fd67f>OK</color>"
                    : "<color=#ffb347>WARN</color>";

            return
                $"{Flag(r.InvalidArcs)} {T("Arc attachment warnings")}: {r.InvalidArcs}\n" +
                $"{Flag(r.InvalidChains)} {T("Chain attachment warnings")}: {r.InvalidChains}";
        }
    }
}
