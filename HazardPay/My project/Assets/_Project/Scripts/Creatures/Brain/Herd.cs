using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Herds (docs/BUILD-PLAN.md T5.6): an alarm call reaches members of the same species within their herd radius (30 m);
    /// other Brain creatures within 15 m hear the commotion too. Each answers after a short, random delay (0.15-0.6 s,
    /// a little more the farther it is) and acts by its temperament: herd animals flee together, mostly downwind and away
    /// from the threat, each with its own spread.
    /// </summary>
    public static class Herd
    {
        public const float CommotionRadius = 15f;
        public const float Spread = 25f; // degrees, either way

        /// <summary>Raises the alarm from <paramref name="caller"/> about a threat at <paramref name="threat"/>.</summary>
        public static int Alarm(Brain caller, Vector3 threat, ICreatureTarget who)
        {
            if (caller == null || caller.Creature == null) return 0;
            Vector3 heading = FleeHeading(caller.transform.position, threat, caller.Profile.DownwindBias);
            caller.Awareness.Note("alarm call");
            int reached = 0;
            foreach (Brain b in Brain.All)
            {
                if (b == null || b == caller || b.Creature == null || b.Creature.IsDead) continue;
                bool sameHerd = b.Profile.Herd && caller.Profile.Herd && b.Profile.Species == caller.Profile.Species;
                float radius = sameHerd ? Mathf.Max(b.Profile.HerdRadius, caller.Profile.HerdRadius) : CommotionRadius;
                float d = Senses.Flat(b.transform.position - caller.transform.position);
                if (d > radius) continue;
                float delay = Random.Range(0.15f, 0.6f) + d / radius * 0.3f;
                b.OnAlarm(threat, who, delay, heading);
                reached++;
            }
            return reached;
        }

        /// <summary>The way a herd runs from a threat: mostly downwind, and away from the threat (never toward it).</summary>
        public static Vector3 FleeHeading(Vector3 from, Vector3 threat, float windShare = 0.45f)
        {
            Vector3 away = from - threat;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            Vector3 down = Wind.Dir;
            // Drop any part of the wind that points back at the threat, then blend (default 45% wind, 55% away; Kiters run 75% downwind).
            float back = Vector3.Dot(down, away);
            if (back < 0f) down -= away * back;
            Vector3 dir = away * (1f - windShare) + down * windShare;
            dir.y = 0f;
            return dir.sqrMagnitude > 0.01f ? dir.normalized : away;
        }

        /// <summary>A member's own heading: the herd's, turned by up to <see cref="Spread"/> degrees.</summary>
        public static Vector3 Scatter(Vector3 heading, System.Random rng)
        {
            float turn = ((float)rng.NextDouble() * 2f - 1f) * Spread;
            return Quaternion.Euler(0f, turn, 0f) * heading;
        }
    }
}
