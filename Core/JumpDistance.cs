using System;

namespace AutoMapper.Core
{
    /// <summary>
    /// Note jump speed / offset / jump distance (Beat Saber formula) and BSMG recommendations per difficulty.
    /// Pure code, no Unity calls.
    /// </summary>
    internal static class JumpDistance
    {
        // BSMG Basic Mapping: typical NJS and JD per difficulty (Easy, Normal, Hard, Expert, Expert+).
        internal static readonly float[] NjsLo = { 10f, 10f, 10f, 12f, 15f };
        internal static readonly float[] NjsHi = { 12f, 12f, 15f, 18f, 23f };
        internal static readonly float[] JdLo = { 25f, 25f, 23f, 21f, 19f };
        internal static readonly float[] JdHi = { 30f, 30f, 30f, 27f, 27f };
        private static readonly float[] DefaultNjs = { 10f, 10f, 12f, 15f, 18f };

        /// <summary>Half jump duration in beats (as the game computes it).</summary>
        internal static float HalfJumpBeats(float njs, float bpm, float offset)
        {
            if (njs <= 0f || bpm <= 0f) return 0f;
            var beat = 60f / bpm;
            var hjd = 4f;
            while (njs * beat * hjd > 17.999f) hjd /= 2f;
            return Math.Max(hjd + offset, 0.25f);
        }

        internal static float Distance(float njs, float bpm, float offset) =>
            njs * (60f / Math.Max(1f, bpm)) * HalfJumpBeats(njs, bpm, offset) * 2f;

        internal static float ReactionMs(float njs, float bpm, float offset) =>
            HalfJumpBeats(njs, bpm, offset) * 60000f / Math.Max(1f, bpm);

        /// <summary>
        /// NJS from the BSMG range (a little higher for dense maps) and the offset that puts the JD at 40 % of the
        /// BSMG JD range of the difficulty.
        /// </summary>
        internal static (float njs, float offset, float jd) Recommend(int difficulty, float bpm, double nps)
        {
            var d = Math.Max(0, Math.Min(4, difficulty));
            var njs = DefaultNjs[d];
            // Denser maps read better with a bit more speed (stays inside the BSMG range).
            var mid = (FlowNpsMid(d));
            if (nps > mid * 1.25) njs += 1f;
            if (nps > mid * 1.6) njs += 1f;
            njs = Math.Max(NjsLo[d], Math.Min(NjsHi[d], njs));

            var targetJd = JdLo[d] + 0.4f * (JdHi[d] - JdLo[d]);
            var beat = 60f / Math.Max(1f, bpm);
            var baseHjd = HalfJumpBeats(njs, bpm, 0f);
            var targetHjd = targetJd / (2f * njs * beat);
            var offset = (float)Math.Round(targetHjd - baseHjd, 3);
            // keep the game's minimum of 0.25 beats
            if (baseHjd + offset < 0.25f) offset = 0.25f - baseHjd;
            return (njs, offset, Distance(njs, bpm, offset));
        }

        private static float FlowNpsMid(int d)
        {
            float[] lo = { 0.82f, 1.05f, 1.73f, 2.42f, 3.21f };
            float[] hi = { 2.29f, 3.41f, 5.22f, 7.81f, 10.66f };
            return (lo[d] + hi[d]) / 2f;
        }

        /// <summary>0 Easy .. 4 Expert+, -1 unknown.</summary>
        internal static int DifficultyIndex(string name)
        {
            switch ((name ?? "").Replace(" ", "").ToLowerInvariant())
            {
                case "easy": return 0;
                case "normal": return 1;
                case "hard": return 2;
                case "expert": return 3;
                case "expertplus":
                case "expert+": return 4;
                default: return -1;
            }
        }
    }
}
