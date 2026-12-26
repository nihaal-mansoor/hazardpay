using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>The Canopy's ground: gentle mounds between flat lanes, two glades and the big clearing.</summary>
    public static partial class Land
    {
        private const float CanopyMoundHeight = 3f;
        private const float CanopyLaneFlat = 4f, CanopyLaneEase = 7f; // half the lane's width, and how softly a mound starts beside it

        private static void CanopyPads()
        {
            if (!CanopyMap.Ready) return;
            Disc(CanopyMap.World(CanopyMap.Arena), CanopyMap.ArenaRadius, 9f);
            Disc(CanopyMap.World(CanopyMap.East), CanopyMap.GladeRadius, 8f);
            Disc(CanopyMap.World(CanopyMap.West), CanopyMap.GladeRadius, 8f);
            Disc(CanopyMap.World(CanopyMap.King), 9f, 8f);
            Disc(CanopyMap.World(CanopyMap.Fallen), 17f, 8f);
            foreach (Vector2 g in CanopyMap.GateCaps) Disc(CanopyMap.World(g), 5f, 7f);
            foreach (Vector2 s in CanopyMap.Sleepers) Disc(CanopyMap.World(s), 11f, 8f);
            foreach (Vector2[] lane in CanopyMap.Lanes)
                for (int i = 0; i + 1 < lane.Length; i++) Cap(lane[i], lane[i + 1], CanopyLaneFlat, CanopyLaneEase);
        }

        private static float CanopyShape(float x, float z) =>
            S01((Fbm(x * 0.028f + 10f, z * 0.028f + 40f, 3) - 0.44f) / 0.22f) * CanopyMoundHeight;
    }

    /// <summary>
    /// Where things are in The Canopy. Places are given as (metres past the region's middle, metres to the right of it), seen from
    /// the gate, so the plan turns with the region. The land, the forest and the animals all read it from here.
    /// </summary>
    internal static class CanopyMap
    {
        public const float ArenaRadius = 34f, GladeRadius = 19f;
        /// <summary>Half the width that stays free of trunks along a lane (the buggy needs 6 m).</summary>
        public const float LaneHalf = 3.4f;

        public static bool Ready => Regions.Get(5) != null && Regions.Get(5).Built;

        /// <summary>The clearing where the Walking Tree is fought.</summary>
        public static Vector2 Arena => At(82f, 0f);
        public static Vector2 East => At(8f, 98f);
        public static Vector2 West => At(-12f, -96f);
        /// <summary>The oldest mushroom, seen from the gate.</summary>
        public static Vector2 King => At(-38f, -27f);
        /// <summary>The giant that fell over.</summary>
        public static Vector2 Fallen => At(-30f, -114f);
        /// <summary>The two giants whose caps close over the track behind the gate.</summary>
        public static Vector2[] GateCaps => new[] { At(-112f, -8f), At(-109f, 13f) };
        /// <summary>Walking Trees that stand asleep among the others.</summary>
        public static Vector2[] Sleepers => new[] { At(107f, 0f), At(10f, 113f), At(2f, -112f) };

        private static Vector2[][] lanes;

        /// <summary>Buggy ways besides the track: a loop through both glades and the clearing.</summary>
        public static Vector2[][] Lanes => lanes ??= new[]
        {
            new[] { At(0f, 0f), At(25f, 4f), At(50f, 0f) },
            new[] { At(0f, 0f), At(6f, 30f), At(-2f, 62f), At(8f, 98f), At(50f, 92f), At(88f, 66f), At(88f, 30f) },
            new[] { At(0f, 0f), At(-14f, -36f), At(-4f, -66f), At(-12f, -96f), At(34f, -98f), At(76f, -78f), At(84f, -30f) },
            new[] { At(8f, 98f), At(-36f, 92f), At(-72f, 58f), At(-78f, 7f) },
            new[] { At(-12f, -96f), At(-52f, -84f), At(-80f, -48f), At(-84f, 7f) }
        };

        private static Vector3[] drifts;

        /// <summary>Where the air is thick with spores (z = radius).</summary>
        public static Vector3[] Drifts => drifts ??= new[]
        {
            Drift(42f, -46f, 12f), Drift(-52f, 36f, 12f), Drift(34f, 58f, 11f), Drift(-34f, -64f, 11f), Drift(112f, -50f, 13f), Drift(50f, 92f, 10f), Drift(-20f, 128f, 12f)
        };

        private static Vector3 Drift(float ahead, float right, float radius)
        {
            Vector2 p = At(ahead, right);
            return new Vector3(p.x, p.y, radius);
        }

        public static Vector2 At(float ahead, float right)
        {
            Region r = Regions.Get(5);
            return r.Centre + r.EntryDir * ahead + new Vector2(r.EntryDir.y, -r.EntryDir.x) * right;
        }

        public static Vector3 World(Vector2 p) => new Vector3(p.x, 0f, p.y);

        /// <summary>How far a point is from the middle of the nearest lane.</summary>
        public static float ToLane(Vector2 p)
        {
            float best = 999f;
            foreach (Vector2[] lane in Lanes)
                for (int i = 0; i + 1 < lane.Length; i++)
                {
                    Vector2 ab = lane[i + 1] - lane[i];
                    float t = Mathf.Clamp01(Vector2.Dot(p - lane[i], ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, (lane[i] + ab * t - p).magnitude);
                }
            return best;
        }
    }
}
