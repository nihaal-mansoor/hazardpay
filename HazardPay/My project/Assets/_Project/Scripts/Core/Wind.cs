using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// One wind per day (docs/BUILD-PLAN.md T5.1), seeded from the run seed + the day, with slow gusts (+-15 degrees,
    /// a period of 20-40 s). Creatures smell what lies upwind of them (Creatures/Brain/Senses.cs); the dust blows along it
    /// (Atmosphere). Same on every machine (the run seed is the host's).
    /// </summary>
    public static class Wind
    {
        private static int key = int.MinValue;
        private static float baseAngle, baseStrength, period, phase, strengthPeriod;
        private static float? overrideAngle, overrideStrength;
        private static bool gustsOff;

        /// <summary>The direction the wind blows TOWARD (flat, normalised). Smell travels this way.</summary>
        public static Vector3 Dir
        {
            get
            {
                float a = Angle * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            }
        }

        /// <summary>The compass bearing the wind blows toward (degrees, 0 = +z, 90 = +x), gusts included.</summary>
        public static float Angle
        {
            get
            {
                Refresh();
                float a = overrideAngle ?? baseAngle;
                if (!gustsOff) a += 15f * Mathf.Sin(Time.time * Mathf.PI * 2f / period + phase);
                return a;
            }
        }

        /// <summary>0.3 (a breath) to 1 (a gale). Gusts swing it by about 0.15.</summary>
        public static float Strength
        {
            get
            {
                Refresh();
                float s = overrideStrength ?? baseStrength;
                if (!gustsOff) s += 0.15f * Mathf.Sin(Time.time * Mathf.PI * 2f / strengthPeriod + phase * 1.7f);
                return Mathf.Clamp(s, 0.2f, 1f);
            }
        }

        /// <summary>The gust period today (seconds).</summary>
        public static float GustPeriod
        {
            get
            {
                Refresh();
                return period;
            }
        }

        /// <summary>
        /// How far "upwind" <paramref name="source"/> lies of <paramref name="receiver"/>: +1 straight upwind (its smell
        /// blows onto the receiver), -1 straight downwind.
        /// </summary>
        public static float Upwindness(Vector3 source, Vector3 receiver)
        {
            Vector3 d = receiver - source;
            d.y = 0f;
            return d.sqrMagnitude < 0.0001f ? 0f : Vector3.Dot(d.normalized, Dir);
        }

        // ---------- Tests ----------

        /// <summary>Tests: fix the wind (angle in degrees toward which it blows), and optionally switch gusts off. Null clears.</summary>
        public static void Override(float? angle, float? strength = null, bool noGusts = false)
        {
            overrideAngle = angle;
            overrideStrength = strength;
            gustsOff = noGusts;
        }

        public static void ClearOverride() => Override(null, null, false);

        public static string Describe() =>
            $"wind toward {Angle:0} deg (base {baseAngle:0}), strength {Strength:0.00}, gust period {period:0} s{(overrideAngle.HasValue ? " [override]" : "")}{(gustsOff ? " [no gusts]" : "")}";

        private static void Refresh()
        {
            GameManager gm = GameManager.Instance;
            int k = gm != null ? gm.RunSeed * 977 + gm.Cycle * 31 + gm.Day : 0;
            if (k == key) return;
            key = k;
            var rng = new System.Random(k * 7 + 13);
            baseAngle = (float)rng.NextDouble() * 360f;
            // A run's first morning: it blows from the herd in front of the ramp to the ship, so the first animals don't smell the crew coming.
            if (gm != null && gm.Cycle == 1 && gm.Day == 1) baseAngle = 150f + baseAngle / 6f;
            baseStrength = 0.45f + (float)rng.NextDouble() * 0.45f;
            period = 20f + (float)rng.NextDouble() * 20f;
            strengthPeriod = 9f + (float)rng.NextDouble() * 8f;
            phase = (float)rng.NextDouble() * Mathf.PI * 2f;
        }
    }
}
