using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Far ground for long shots. The land has colliders only near the players and under creatures (LandStreamer), so a ray
    /// can pass straight through a distant hill. This checks the rest of the way against the height of the land itself.
    /// </summary>
    public static class LongShot
    {
        /// <summary>From here on the ground may have no collider (a little inside the streamer's range).</summary>
        public const float From = 140f;
        private const float Step = 2f;
        /// <summary>The far ground is drawn coarser than it is computed: a shot this much below it still passes.</summary>
        private const float Slack = 0.5f;

        /// <summary>True if the land stands in the way between <see cref="From"/> and <paramref name="distance"/>; gives the spot.</summary>
        public static bool HitsHill(Vector3 origin, Vector3 direction, float distance, out Vector3 point)
        {
            point = default;
            if (Land.Streamer == null) return false;
            for (float d = From; d < distance; d += Step)
            {
                point = origin + direction * d;
                if (point.y > Land.MaxHeight + 1f && direction.y >= 0f) return false; // over everything, and climbing
                if (point.y < Land.Height(point.x, point.z) - Slack) return true;
            }
            return false;
        }

        public static void Dust(Vector3 point) =>
            Particles.Burst(Puff.Dust, point + Vector3.up * 0.3f, Vector3.up, 6, new Color(0.55f, 0.45f, 0.36f, 0.6f), 0.9f);
    }
}
