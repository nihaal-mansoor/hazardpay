using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.World;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Core
{
    /// <summary>
    /// What stands in Bloomfen besides the flowers: three landmarks to find your way by, the glowing pools and the islets.
    /// Built before the flora, which keeps clear of them (<see cref="ClearOfPlaces"/>).
    /// </summary>
    public static partial class WorldBuilder
    {
        private const int PoolCount = 11, IsletCount = 5;
        private const float PoolMin = 4.2f, PoolMax = 6.2f, PoolSpacing = 30f, IsletSpacing = 38f;
        private const float MiddleClear = 26f; // room round the end of the track
        private const float WayWidth = 6f;     // the buggy gets through between two big things

        private static readonly List<(Vector2 at, float radius)> bloomfenPlaces = new List<(Vector2, float)>();

        /// <summary>Nothing built by <see cref="BuildBloomfenPlaces"/> is within this distance.</summary>
        private static bool ClearOfPlaces(float x, float z, float margin)
        {
            foreach ((Vector2 at, float radius) in bloomfenPlaces)
                if ((at - new Vector2(x, z)).sqrMagnitude < (radius + margin) * (radius + margin)) return false;
            return true;
        }

        /// <summary>The reeds of the flora, for the islets (and the one that walks).</summary>
        internal static Mesh FenReedMesh() => TuftMesh();

        private static void BuildBloomfenPlaces(Transform root, Region region)
        {
            var rng = new System.Random(4700 + region.Id);
            bloomfenPlaces.Clear();
            Bloomfen.Pools.Clear();
            Bloomfen.Islets.Clear();
            Transform places = Group("Places", root);
            var glow = places.gameObject.AddComponent<BloomfenGlow>();

            Material Glowing(Color colour, Color light)
            {
                var m = new Material(pal.Get(colour, true, 0.3f)) { enableInstancing = true };
                glow.Materials.Add((m, light));
                return m;
            }

            // ---------- landmarks: one behind the middle, one on either hand (seen from the gate) ----------

            Vector2 ahead = region.EntryDir, right = new Vector2(ahead.y, -ahead.x);
            Material lantern = Glowing(new Color(1f, 0.80f, 0.45f), new Color(1f, 0.62f, 0.25f) * 1.3f);
            if (LandmarkSpot(region.Centre + ahead * 62f + right * 24f, 4f, out Vector3 spot)) GreatBloom(places, spot, ahead);
            if (LandmarkSpot(region.Centre - right * 78f + ahead * 8f, 7f, out spot)) LanternFlowers(places, spot, right, lantern, glow);
            if (LandmarkSpot(region.Centre + right * 80f - ahead * 10f, 4f, out spot)) LilyTower(places, spot);

            // ---------- pools ----------

            Material rim = pal.Get(new Color(0.24f, 0.44f, 0.42f), Surface.Organic);
            Material water = Glowing(new Color(0.30f, 0.78f, 0.80f), new Color(0.12f, 0.62f, 0.66f) * 1.1f);
            Material pad = pal.Get(new Color(0.42f, 0.66f, 0.36f), Surface.Organic), lily = pal.Get(new Color(0.96f, 0.78f, 0.86f), Surface.Organic);
            foreach (Material m in new[] { rim, pad, lily }) m.enableInstancing = true;
            for (int attempt = 0; attempt < 1500 && Bloomfen.Pools.Count < PoolCount; attempt++)
            {
                Vector2 p = Scatter(rng, region, 24f);
                float radius = Mathf.Lerp(PoolMin, PoolMax, (float)rng.NextDouble());
                bool crowded = (p - region.Centre).magnitude < MiddleClear + radius || !ClearOfPlaces(p.x, p.y, radius + WayWidth);
                foreach (Bloomfen.Pool other in Bloomfen.Pools)
                    if (Bloomfen.Flat(other.Centre, new Vector3(p.x, 0f, p.y)) < PoolSpacing) { crowded = true; break; }
                if (crowded || NearReservedArea(p.x, p.y, radius + 2f)) continue;
                bloomfenPlaces.Add((p, radius + 0.8f));
                Bloomfen.Pools.Add(new Bloomfen.Pool { Centre = new Vector3(p.x, 0f, p.y), Radius = radius });
                BuildPool(places, new Vector3(p.x, 0f, p.y), radius, rng, rim, water, pad, lily, glow);
            }

            // ---------- islets ----------

            for (int attempt = 0; attempt < 1500 && Bloomfen.Islets.Count < IsletCount; attempt++)
            {
                Vector2 p = Scatter(rng, region, 30f);
                const float r = OldIslandShape.Radius;
                bool crowded = (p - region.Centre).magnitude < MiddleClear + r || !ClearOfPlaces(p.x, p.y, r + WayWidth);
                foreach (Islet other in Bloomfen.Islets)
                    if (Bloomfen.Flat(other.transform.position, new Vector3(p.x, 0f, p.y)) < IsletSpacing) { crowded = true; break; }
                if (crowded || NearReservedArea(p.x, p.y, r + 3f)) continue;
                bloomfenPlaces.Add((p, r));
                Bloomfen.Islets.Add(BuildIslet(places, new Vector3(p.x, 0f, p.y), (float)rng.NextDouble() * 360f));
            }
            if (Bloomfen.Pools.Count < PoolCount || Bloomfen.Islets.Count < IsletCount)
                Debug.LogWarning($"[Bloomfen] only {Bloomfen.Pools.Count} pools and {Bloomfen.Islets.Count} islets found room");
        }

        private static Vector2 Scatter(System.Random rng, Region region, float margin)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * (region.CrestRadius - margin);
            return region.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
        }

        /// <summary>The nearest free flat ground to where a landmark should stand.</summary>
        private static bool LandmarkSpot(Vector2 wish, float radius, out Vector3 at)
        {
            for (int ring = 0; ring < 9; ring++)
                for (int i = 0; i < (ring == 0 ? 1 : 10); i++)
                {
                    float a = i * 36f * Mathf.Deg2Rad;
                    Vector2 p = wish + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring * 4f;
                    if (NearReservedArea(p.x, p.y, radius) || !ClearOfPlaces(p.x, p.y, radius + WayWidth)) continue;
                    bloomfenPlaces.Add((p, radius));
                    at = new Vector3(p.x, 0f, p.y);
                    return true;
                }
            at = default;
            return false;
        }

        private static void BuildPool(Transform parent, Vector3 at, float radius, System.Random rng, Material rim, Material water, Material pad, Material lily, BloomfenGlow glow)
        {
            Transform pool = Group("Pool", parent);
            pool.position = at;
            Mesh disc = LowPoly.Prism(14);
            float turn = (float)rng.NextDouble() * 360f;
            FloraPiece(pool, "Shore", disc, new Vector3(0f, 0.015f, 0f), new Vector3(radius * 2f + 1.1f, 0.03f, radius * 2f + 1.1f), rim, new Vector3(0f, turn, 0f));
            FloraPiece(pool, "Water", disc, new Vector3(0f, 0.03f, 0f), new Vector3(radius * 2f, 0.06f, radius * 2f), water, new Vector3(0f, turn + 11f, 0f));
            // Lily pads round the edge, each at its own height so that two never share a plane. The middle stays open for whoever lives there.
            int pads = 5 + rng.Next(3);
            for (int i = 0; i < pads; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) * Mathf.PI * 2f / pads, d = radius * (0.62f + (float)rng.NextDouble() * 0.2f);
                float size = 0.9f + (float)rng.NextDouble() * 0.8f, y = 0.075f + i * 0.007f;
                var p = new Vector3(Mathf.Cos(a) * d, y, Mathf.Sin(a) * d);
                FloraPiece(pool, "LilyPad", LowPoly.Prism(9), p, new Vector3(size, 0.05f, size), pad, new Vector3(0f, i * 40f, 0f));
                if (i % 3 == 0) FloraPiece(pool, "Lily", OldIslandShape.Crown(), p + Vector3.up * 0.1f, Vector3.one * size * 0.4f, lily, new Vector3(0f, i * 25f, 0f));
            }
            Light l = PointLight(pool, new Vector3(0f, 1.3f, 0f), new Color(0.35f, 0.95f, 0.95f), radius * 2.4f, 9f);
            l.enabled = false;
            glow.Lights.Add((l, 9f));
            FloraCount++;
        }

        /// <summary>
        /// Walkable by the crew only: animals go round it, and the ground under it stays walkable on the map so that the Old Island
        /// can stand there.
        /// </summary>
        private static Islet BuildIslet(Transform parent, Vector3 at, float yaw)
        {
            Transform t = Group("Islet", parent);
            t.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Transform shape = Group("Shape", t);
            shape.localPosition = Vector3.up * OldIslandShape.LieLift;
            using (PropKit.Use(Surface.Organic)) OldIslandShape.Build(shape, null);
            OldIslandShape.AddCollider(shape);
            t.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var obstacle = t.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Capsule;
            obstacle.radius = OldIslandShape.Radius;
            obstacle.height = 3f;
            obstacle.carving = false;
            FloraCount++;
            return t.gameObject.AddComponent<Islet>();
        }

        // ---------- landmarks ----------

        /// <summary>The tallest flower in the fen: 17 m, with a head as wide as a house, turned to the gate.</summary>
        private static void GreatBloom(Transform parent, Vector3 at, Vector2 ahead)
        {
            const float height = 17f, thick = 2.4f, head = 7.5f;
            Transform t = Group("GreatBloom", parent);
            t.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(-ahead.x, 0f, -ahead.y)));
            Material stem = pal.Get(new Color(0.30f, 0.50f, 0.44f), Surface.Organic), petal = pal.Get(new Color(0.94f, 0.50f, 0.52f), Surface.Organic);
            Material inner = pal.Get(new Color(0.98f, 0.76f, 0.70f), Surface.Organic), heart = pal.Get(new Color(0.98f, 0.84f, 0.42f), Surface.Organic);
            FloraPiece(t, "Stem", LowPoly.Limb(9, 0.45f), Vector3.zero, new Vector3(thick, height, thick), stem);
            for (int i = 0; i < 3; i++)
                FloraPiece(t, "Leaf", LowPoly.Blob(8, 4), Quaternion.Euler(0f, 60f + i * 120f, 0f) * new Vector3(0f, 7f + i * 1.6f, 2.6f), new Vector3(2.2f, 0.4f, 5.4f), stem,
                    new Vector3(-24f, 60f + i * 120f, 0f));
            Transform top = Group("Head", t);
            top.localPosition = new Vector3(0f, height - 0.2f, 0.3f);
            top.localRotation = Quaternion.Euler(48f, 0f, 0f); // it looks down the track
            FloraPiece(top, "Petals", OldIslandShape.Crown(), Vector3.zero, Vector3.one * head, petal);
            FloraPiece(top, "InnerPetals", OldIslandShape.Crown(), new Vector3(0f, 0.75f, 0f), Vector3.one * head * 0.62f, inner, new Vector3(0f, 36f, 0f));
            FloraPiece(top, "Heart", LowPoly.Blob(10, 6), new Vector3(0f, 1.15f, 0f), new Vector3(2.7f, 1.8f, 2.7f), heart);
            Trunk(t, Vector3.zero, thick * 0.45f, 12f);
        }

        /// <summary>Two bent stalks with lanterns that light up at dusk.</summary>
        private static void LanternFlowers(Transform parent, Vector3 at, Vector2 toMiddle, Material lantern, BloomfenGlow glow)
        {
            Transform t = Group("LanternFlowers", parent);
            t.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(toMiddle.x, 0f, toMiddle.y)));
            Material stem = pal.Get(new Color(0.36f, 0.30f, 0.56f), Surface.Organic), cap = pal.Get(new Color(0.52f, 0.42f, 0.76f), Surface.Organic);
            for (int i = 0; i < 2; i++)
            {
                float height = i == 0 ? 13f : 9.5f, side = i == 0 ? -3.2f : 3.2f, lamp = i == 0 ? 3f : 2.4f;
                Transform stalk = Group("Stalk", t);
                stalk.localPosition = new Vector3(side, 0f, 0f);
                FloraPiece(stalk, "Stem", LowPoly.Limb(8, 0.6f), Vector3.zero, new Vector3(1.3f, height, 1.3f), stem);
                FloraPiece(stalk, "Bend", LowPoly.Limb(8, 0.6f), new Vector3(0f, height - 0.25f, -0.1f), new Vector3(0.8f, 3.4f, 0.8f), stem, new Vector3(72f, 0f, 0f));
                var hang = new Vector3(0f, height - 0.9f, 3.1f);
                FloraPiece(stalk, "Lantern", LowPoly.Blob(9, 6), hang, new Vector3(lamp, lamp * 1.25f, lamp), lantern);
                FloraPiece(stalk, "Cap", LowPoly.Dome(9, 3), hang + Vector3.up * lamp * 0.28f, new Vector3(lamp * 1.25f, lamp * 0.95f, lamp * 1.25f), cap);
                Light l = PointLight(stalk, hang + Vector3.down * lamp * 0.9f, new Color(1f, 0.72f, 0.38f), 20f, 40f);
                l.enabled = false;
                glow.Lights.Add((l, 40f));
                Trunk(stalk, Vector3.zero, 0.6f, height);
            }
        }

        /// <summary>Four giant lily pads on one stalk, like a stack of plates.</summary>
        private static void LilyTower(Transform parent, Vector3 at)
        {
            Transform t = Group("LilyTower", parent);
            t.position = at;
            Material stem = pal.Get(new Color(0.26f, 0.46f, 0.42f), Surface.Organic), under = pal.Get(new Color(0.46f, 0.36f, 0.62f), Surface.Organic);
            Material top = pal.Get(new Color(0.74f, 0.84f, 0.56f), Surface.Organic), flower = pal.Get(new Color(0.72f, 0.84f, 0.95f), Surface.Organic);
            FloraPiece(t, "Stem", LowPoly.Limb(8, 0.6f), Vector3.zero, new Vector3(1.8f, 13.4f, 1.8f), stem);
            for (int i = 0; i < 4; i++)
            {
                float wide = 9.5f - i * 1.9f, y = 6.2f + i * 2.35f;
                var tilt = new Vector3(4f - i * 2f, i * 70f, 5f - i * 3f);
                Transform plate = Group("Pad", t);
                plate.localPosition = new Vector3(Mathf.Cos(i * 2.1f) * 0.5f, y, Mathf.Sin(i * 2.1f) * 0.5f);
                plate.localRotation = Quaternion.Euler(tilt);
                FloraPiece(plate, "Under", LowPoly.Limb(12, 0.35f), Vector3.zero, new Vector3(wide * 0.94f, 0.9f, wide * 0.94f), under, new Vector3(180f, 0f, 0f));
                FloraPiece(plate, "Top", LowPoly.Prism(12), new Vector3(0f, 0.13f, 0f), new Vector3(wide, 0.34f, wide), top);
            }
            FloraPiece(t, "Flower", OldIslandShape.Crown(), new Vector3(0f, 13.6f, 0f), Vector3.one * 3.2f, flower);
            FloraPiece(t, "Heart", LowPoly.Blob(8, 5), new Vector3(0f, 13.9f, 0f), new Vector3(1.2f, 1f, 1.2f), pal.Get(new Color(0.98f, 0.84f, 0.42f), Surface.Organic));
            Trunk(t, Vector3.zero, 0.85f, 12f);
        }

        private static void Trunk(Transform parent, Vector3 foot, float radius, float height)
        {
            var cap = parent.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = radius;
            cap.height = height + radius; // the round end is under the ground: straight sides where you stand
            cap.center = foot + new Vector3(0f, (height - radius) * 0.5f, 0f);
        }
    }
}
