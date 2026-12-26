using System.Collections.Generic;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Footpaths: narrow, wandering trails of trodden dust from the ship's door to every site, with sodium lamps
    /// along them (so the lamps light something, and you can follow them home at night). Visual only, no collision.
    /// Roads are reserved space: heaps and rocks never land on them. Where a branch joins another road it sits a few
    /// millimetres higher, so the two surfaces never share a plane (no flicker).
    /// </summary>
    public static partial class WorldBuilder
    {
        private const float RoadWidth = 1.6f; // a footpath, not a road
        private static readonly List<Vector3[]> roads = new List<Vector3[]>();

        private static void BuildRoads()
        {
            roads.Clear();
            Transform root = Group("Roads");
            foreach (RoadSpine spine in RoadSpines) AddRoad(root, spine.Layer, spine.Points);
        }

        internal struct RoadSpine
        {
            public int Layer;
            public Vector3[] Points;
            public RoadSpine(int layer, params Vector3[] points) { Layer = layer; Points = points; }
        }

        /// <summary>The nominal road lines (the terrain keeps a flat corridor along each; AddRoad makes them wander a little).</summary>
        internal static RoadSpine[] RoadSpines => spines ?? (spines = MakeSpines());
        private static RoadSpine[] spines;

        /// <summary>The main road to the crater, and a haul track from it through the pass of every region to its middle (data: Regions).</summary>
        private static RoadSpine[] MakeSpines()
        {
            var list = new List<RoadSpine>();
            list.Add(OldSpines[0]);
            if (Features.OldDrossSites) for (int i = 1; i < OldSpines.Length; i++) list.Add(OldSpines[i]);
            Vector3 hub = new Vector3(3.5f, 0f, -30f); // on the main road, beside the ship
            foreach (Region r in Regions.All)
            {
                if (!r.Built || r.Id == 1) continue;
                Vector3 gate = new Vector3(r.EntryPoint.x, 0f, r.EntryPoint.y), middle = new Vector3(r.Centre.x, 0f, r.Centre.y);
                Vector3 aside = new Vector3(-r.EntryDir.y, 0f, r.EntryDir.x);
                // The tracks to the north leave the main road further up, so they don't all run side by side in front of the ship.
                Vector3 from = Mathf.Abs(r.EntryDir.x) > 0.9f ? hub : new Vector3(3.5f, 0f, r.Id == 4 ? -5f : 12f);
                float bend = r.Id == 4 ? 22f : 9f; // the one to Glass Dunes goes round the crater
                list.Add(new RoadSpine(1, from, Vector3.Lerp(from, gate, 0.33f) + aside * bend, Vector3.Lerp(from, gate, 0.66f) - aside * 7f, gate));
                list.Add(new RoadSpine(1, gate, Vector3.Lerp(gate, middle, 0.33f), Vector3.Lerp(gate, middle, 0.66f) - aside * 8f, middle));
            }
            return list.ToArray();
        }

        /// <summary>Forget the cached spines (a region was added).</summary>
        internal static void ResetSpines() => spines = null;

        private static readonly RoadSpine[] OldSpines =
        {
            // The main road: from the foot of the ship's ramp, north to the Burrow Crater (the lamps' old line).
            new RoadSpine(0, new Vector3(0f, 0f, -37.4f), new Vector3(3.5f, 0f, -32f), new Vector3(3.5f, 0f, 47f)),
            // Branches (each starts on the main road).
            new RoadSpine(1, new Vector3(3.5f, 0f, -14f), new Vector3(-20f, 0f, -16f), new Vector3(-28f, 0f, -25f)),   // Container Yard
            new RoadSpine(2, new Vector3(-20f, 0f, -16f), new Vector3(-29f, 0f, -38f), new Vector3(-39f, 0f, -51f)),   // The Wreck
            new RoadSpine(3, new Vector3(3.5f, 0f, -12f), new Vector3(16f, 0f, -16f), new Vector3(27f, 0f, -19f)),      // Rust Quarry (its start overlaps the Yard branch: own layer)
            new RoadSpine(1, new Vector3(3.5f, 0f, 27f), new Vector3(15f, 0f, 30f), new Vector3(25f, 0f, 30f)),         // Pipe Field
            new RoadSpine(3, new Vector3(3.5f, 0f, 25f), new Vector3(-20f, 0f, 26f), new Vector3(-35f, 0f, 25f)),       // Rendering Plant 3 (overlaps the Pipe Field branch: own layer)
        };

        /// <summary>Is (x, z) on or near a road? (Filler placement keeps clear.)</summary>
        private static bool NearRoad(float x, float z, float margin)
        {
            var p = new Vector2(x, z);
            foreach (Vector3[] road in roads)
                for (int i = 0; i < road.Length - 1; i++)
                {
                    Vector2 a = new Vector2(road[i].x, road[i].z), b = new Vector2(road[i + 1].x, road[i + 1].z);
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                    if ((a + ab * t - p).magnitude < RoadWidth / 2f + 1f + margin) return true;
                }
            return false;
        }

        /// <summary>A road along the points (layer: 0 main, 1 branch, 2 branch of a branch; each a few mm higher).</summary>
        private static void AddRoad(Transform parent, int layer, params Vector3[] points)
        {
            // Resample to ~2 m steps so the colour gradients and tracks stay smooth through bends.
            // Resample to ~1.5 m steps, then let the path wander a little (people don't walk in straight lines).
            var straight = new List<Vector3>();
            for (int i = 0; i < points.Length - 1; i++)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(points[i], points[i + 1]) / 1.5f));
                for (int s = 0; s < steps; s++) straight.Add(Vector3.Lerp(points[i], points[i + 1], s / (float)steps));
            }
            straight.Add(points[points.Length - 1]);
            float seed = roads.Count * 13.7f;
            var pts = new List<Vector3>();
            for (int i = 0; i < straight.Count; i++)
            {
                Vector3 prev = straight[Mathf.Max(0, i - 1)], next = straight[Mathf.Min(straight.Count - 1, i + 1)];
                Vector3 t = (next - prev).normalized;
                var side = new Vector3(-t.z, 0f, t.x);
                float settle = layer > 0 ? Mathf.Clamp01(i / 4f) : 1f; // a branch leaves its parent path cleanly
                pts.Add(straight[i] + side * ((Mathf.PerlinNoise(i * 0.07f, seed) - 0.5f) * 1.6f * settle));
            }
            roads.Add(pts.ToArray());

            // Painted into the ground mask (one texture for every road), not laid as a strip of geometry: roads that
            // meet merge into one surface, with a rounded disc at each junction.
            var rng = new System.Random(roads.Count * 7919);
            var go = new GameObject("Path");
            go.transform.SetParent(parent, false);
            for (int i = 0; i < pts.Count; i++)
            {
                // The far end fades out (the path peters out into the dust); a branch starts solid, out of the path it joins.
                float fade = Mathf.Clamp01((layer == 0 ? Mathf.Min(i, pts.Count - 1 - i) : pts.Count - 1 - i) / 3f);
                float width = RoadWidth * (0.8f + Mathf.PerlinNoise(i * 0.18f, seed + 5f) * 0.45f);           // 1.3 .. 2.0 m
                float half = width / 2f + 0.15f;
                if (i == 0 && layer > 0) GroundMask.Disc(pts[0].x, pts[0].z, width * 0.8f, 0.5f, 0); // the junction fillet
                if (i == 0) continue;
                // Chain of discs along the segment (every ~0.25 m): width and fade blend between the two points.
                Vector3 a = pts[i - 1], b = pts[i];
                float halfA = RoadWidth * (0.8f + Mathf.PerlinNoise((i - 1) * 0.18f, seed + 5f) * 0.45f) / 2f + 0.15f;
                float fadeA = Mathf.Clamp01((layer == 0 ? Mathf.Min(i - 1, pts.Count - i) : pts.Count - i) / 3f);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.25f));
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    GroundMask.Disc(p.x, p.z, Mathf.Lerp(halfA, half, t), 0.5f, 0, Mathf.Lerp(fadeA, fade, t));
                }
            }

            // A few loose stones kicked to the edges (visual only, too small to trip on).
            for (int i = 2; i < pts.Count - 2; i += 2)
            {
                if (rng.NextDouble() > 0.45) continue;
                Vector3 tangent = (pts[i + 1] - pts[i - 1]).normalized;
                var side = new Vector3(-tangent.z, 0f, tangent.x) * (rng.NextDouble() < 0.5 ? -1f : 1f);
                float s = 0.12f + (float)rng.NextDouble() * 0.16f;
                PropKit.Boulder(go.transform, pts[i] + side * (RoadWidth * 0.6f + (float)rng.NextDouble() * 0.5f), new Vector3(s, s * 0.6f, s),
                    rng.Next(1000), false);
            }
        }

        // The yard in front of the ramp and the buggy pad: nobody should drive off, or come home, straight into a lamp post.
        private const float YardLeft = -9.5f, YardRight = 17f, YardDepth = 24f;

        private static bool InYard(Vector3 p) =>
            p.x > YardLeft && p.x < YardRight && p.z > ShipCenter.z && p.z < ShipCenter.z + 16f + YardDepth;

        /// <summary>Sodium lamps along the roads: every ~22 m, alternating sides, the arm reaching over the road.</summary>
        private static void PlaceRoadLamps(Transform parent)
        {
            int count = 0;
            foreach (Vector3[] road in roads)
            {
                float travelled = 8f; // first lamp a little way in
                int sideSign = 1;
                for (int i = 1; i < road.Length; i++)
                {
                    float seg = Vector3.Distance(road[i - 1], road[i]);
                    travelled += seg;
                    if (travelled < 22f) continue;
                    travelled = 0f;
                    Vector3 tangent = (road[i] - road[i - 1]).normalized;
                    var side = new Vector3(-tangent.z, 0f, tangent.x) * sideSign;
                    Vector3 spot = road[i] + side * (RoadWidth / 2f + 3.4f); // wide of the track, so a buggy keeping to it never clips a lamp
                    sideSign = -sideSign;
                    if (InYard(spot)) spot.x = spot.x < (YardLeft + YardRight) * 0.5f ? YardLeft : YardRight;
                    // Not inside anything (a site prop, the ship, another lamp).
                    if (Physics.CheckBox(spot + Vector3.up * 2f, new Vector3(1.6f, 1.5f, 1.6f))) continue;
                    Vector3 toRoad = -side;
                    float yaw = Mathf.Atan2(-toRoad.z, toRoad.x) * Mathf.Rad2Deg; // the arm (local +x) reaches over the road
                    ModelLamp(parent, spot, yaw, count % 3 == 2);
                    count++;
                    Physics.SyncTransforms();
                }
            }
        }
    }
}
