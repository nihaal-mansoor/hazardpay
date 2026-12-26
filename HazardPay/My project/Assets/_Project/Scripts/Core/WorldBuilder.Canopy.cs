using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The Canopy (Region 5): a dim forest of giant mushrooms. Trunks are the only solid part (upright capsules); caps are too high
    /// to touch. Landmarks: the two caps that close over the track behind the gate, the Old King, the fallen giant and the clearing.
    /// </summary>
    public static partial class WorldBuilder
    {
        private const int CanopyGiants = 235, CanopySaplings = 46, CanopyClusters = 70;
        private const float CanopySpacing = 12.5f, CanopyEdge = 20f;
        /// <summary>Round the clearing and the sleeping trees the forest stays low, so the Walking Tree's cap passes over it.</summary>
        private const float CanopyLowRange = 42f;
        private const float CanopySteepest = 0.9f; // metres the ground may differ across a trunk's foot

        private static readonly Color CanopyTrunkPale = new Color(0.80f, 0.74f, 0.88f), CanopyTrunkDark = new Color(0.60f, 0.52f, 0.74f);
        private static readonly Color CanopyCapViolet = new Color(0.40f, 0.27f, 0.62f), CanopyCapPlum = new Color(0.58f, 0.31f, 0.58f), CanopyCapTeal = new Color(0.24f, 0.44f, 0.56f);
        private static readonly Color CanopySpot = new Color(0.79f, 0.71f, 0.94f);
        private static readonly Color CanopyGlowAqua = new Color(0.50f, 0.88f, 0.86f), CanopyGlowPink = new Color(0.95f, 0.62f, 0.86f), CanopyGlowYellow = new Color(0.95f, 0.85f, 0.42f);

        /// <summary>One giant's shape: its merged mesh (trunk, cap, gills, spots) and what the animals need to know about it.</summary>
        private struct GiantShape
        {
            public Mesh Mesh;
            public float Trunk, Height, CapY, CapRadius;
        }

        private static void BuildCanopyFlora(Transform root, Region region)
        {
            var rng = new System.Random(4000 + region.Id);
            float Next(float from, float to) => from + (float)rng.NextDouble() * (to - from);
            var forest = root.gameObject.AddComponent<CanopyForest>();
            root.gameObject.AddComponent<Spores>();

            Material trunkA = CanopyMat(CanopyTrunkPale), trunkB = CanopyMat(CanopyTrunkDark), spot = CanopyMat(CanopySpot);
            Material aqua = CanopyGlow(CanopyGlowAqua), pink = CanopyGlow(CanopyGlowPink), yellow = CanopyGlow(CanopyGlowYellow);
            Material[] caps = { CanopyMat(CanopyCapViolet), CanopyMat(CanopyCapPlum), CanopyMat(CanopyCapTeal) };
            GiantShape[] shapes = CanopyShapes();

            var trunks = new GameObject("Trunks"); // every trunk's collider sits on this one object
            trunks.transform.SetParent(root, false);
            var placed = new List<Vector2>();

            void Giant(GiantShape shape, Vector2 p, float width, float height, Material trunk, Material cap, Material gills)
            {
                float y = CanopyBase(p.x, p.y, shape.Trunk * width);
                GameObject go = FloraPiece(root, "Giant", shape.Mesh, new Vector3(p.x, y, p.y), new Vector3(width, height, width), trunk, new Vector3(0f, Next(0f, 360f), 0f));
                go.GetComponent<MeshRenderer>().sharedMaterials = new[] { trunk, cap, gills, spot };
                CanopyTrunk(trunks, new Vector3(p.x, y, p.y), shape.Trunk * width * 0.88f, shape.Height * height);
                forest.Add(go.transform, shape.Trunk * width, y + shape.CapY * height, shape.CapRadius * width);
                placed.Add(p);
                FloraCount++;
            }

            // Landmarks first: the forest grows round them.
            Vector2[] gate = CanopyMap.GateCaps;
            Giant(shapes[2], gate[0], 1.55f, 1.62f, trunkA, caps[1], pink);
            Giant(shapes[0], gate[1], 1.6f, 1.7f, trunkA, caps[0], aqua);
            BuildOldKing(root, trunks, forest, trunkA, caps[0], spot);
            placed.Add(CanopyMap.King);
            BuildFallenGiant(root, trunkB, caps[1], spot, aqua);
            foreach (Vector2 s in CanopyMap.Sleepers) forest.AddSleeper(BuildSleeper(root, CanopyMap.World(s)));

            for (int attempt = 0; attempt < 5000 && placed.Count < CanopyGiants; attempt++)
            {
                float a = Next(0f, Mathf.PI * 2f), d = Mathf.Sqrt((float)rng.NextDouble()) * (region.CrestRadius - CanopyEdge);
                Vector2 p = region.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                int kind = rng.Next(shapes.Length);
                float size = Next(0.85f, 1.12f);
                bool low = CanopyKeepLow(p);
                if (!low && rng.NextDouble() < 0.28) size *= 1.3f;
                if (low && shapes[kind].Height * size > 13.5f) size = 13.5f / shapes[kind].Height;
                if (!CanopyFree(region, p, shapes[kind].Trunk * size + 0.4f) || !CanopySpaced(placed, p, CanopySpacing)) continue;
                double tint = rng.NextDouble();
                Giant(shapes[kind], p, size, size * Next(0.95f, 1.08f), rng.NextDouble() < 0.7 ? trunkA : trunkB,
                    caps[tint < 0.5 ? 0 : tint < 0.8 ? 1 : 2], kind == 2 || tint >= 0.8 ? pink : aqua);
            }

            // Saplings as tall as a contractor: solid on foot, the buggy bends them.
            Mesh young = CanopyYoungMesh();
            int saplings = 0;
            for (int attempt = 0; attempt < 1200 && saplings < CanopySaplings; attempt++)
            {
                float a = Next(0f, Mathf.PI * 2f), d = Mathf.Sqrt((float)rng.NextDouble()) * (region.CrestRadius - CanopyEdge);
                Vector2 p = region.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (!CanopyFree(region, p, 1f) || !CanopySpaced(placed, p, 5.5f)) continue;
                placed.Add(p);
                float s = Next(0.8f, 1.4f);
                var go = new GameObject("Sapling");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(new Vector3(p.x, CanopyBase(p.x, p.y, 0.5f), p.y), Quaternion.Euler(0f, Next(0f, 360f), 0f));
                Transform sway = Group("Sway", go.transform);
                GameObject body = FloraPiece(sway, "Mushroom", young, Vector3.zero, Vector3.one * s, trunkA);
                body.GetComponent<MeshRenderer>().sharedMaterials = new[] { trunkA, caps[rng.Next(caps.Length)], rng.NextDouble() < 0.5 ? aqua : pink };
                var solid = go.AddComponent<CapsuleCollider>();
                solid.radius = 0.3f * s;
                solid.height = 2f * s;
                solid.center = Vector3.up * s;
                SoftPlant.Make(go, sway, solid);
                saplings++; FloraCount++;
            }

            // Small glowing mushrooms, only to look at: pairs along the lanes to steer by, a ring round the clearing, loose clusters.
            Mesh cluster = CanopyClusterMesh();
            Transform small = Group("Small", root);
            void Cluster(Vector2 p, float s, Material glow)
            {
                GameObject go = FloraPiece(small, "Cluster", cluster, new Vector3(p.x, Land.Height(p.x, p.y) - 0.04f, p.y), Vector3.one * s, trunkA, new Vector3(0f, Next(0f, 360f), 0f));
                go.GetComponent<MeshRenderer>().sharedMaterials = new[] { trunkA, glow };
                FloraCount++;
            }
            foreach (Vector2[] lane in CanopyMap.Lanes)
                for (int i = 0; i + 1 < lane.Length; i++)
                {
                    Vector2 along = lane[i + 1] - lane[i];
                    var side = new Vector2(-along.y, along.x).normalized;
                    int steps = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / 15f));
                    for (int s = 0; s < steps; s++)
                    {
                        Vector2 p = lane[i] + along * ((s + 0.5f) / steps) + side * ((s & 1) == 0 ? CanopyMap.LaneHalf + 0.5f : -CanopyMap.LaneHalf - 0.5f);
                        if (!NearRoad(p.x, p.y, 1.5f)) Cluster(p, Next(0.8f, 1.2f), aqua);
                    }
                }
            const int ring = 26;
            for (int i = 0; i < ring; i++)
            {
                float a = i * Mathf.PI * 2f / ring;
                Vector2 p = CanopyMap.Arena + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (CanopyMap.ArenaRadius - 4f);
                if (CanopyMap.ToLane(p) > CanopyMap.LaneHalf && !CanopyByTrunk(forest, p, 1f)) Cluster(p, Next(1f, 1.5f), pink);
            }
            for (int i = 0; i < CanopyClusters; i++)
            {
                float a = Next(0f, Mathf.PI * 2f), d = Mathf.Sqrt((float)rng.NextDouble()) * (region.CrestRadius - CanopyEdge);
                Vector2 p = region.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                if (NearRoad(p.x, p.y, 2f) || CanopyMap.ToLane(p) < CanopyMap.LaneHalf || CanopyByTrunk(forest, p, 1f)) continue;
                Cluster(p, Next(0.8f, 1.6f), rng.NextDouble() < 0.6 ? aqua : pink);
            }
            // Yellow puffballs mean thick air.
            foreach (Vector3 drift in CanopyMap.Drifts)
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 1.257f + Next(-0.3f, 0.3f), d = drift.z * Next(0.25f, 0.8f);
                    Vector2 p = new Vector2(drift.x, drift.y) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    if (CanopyMap.ToLane(p) > CanopyMap.LaneHalf && !CanopyByTrunk(forest, p, 1f)) Cluster(p, Next(1.3f, 2f), yellow);
                }
            StaticBatchingUtility.Combine(small.gameObject);
        }

        // ---------- where things may stand ----------

        private static bool CanopyFree(Region region, Vector2 p, float radius)
        {
            if (NearRoad(p.x, p.y, radius + 2.4f) || InReservedBox(p.x, p.y, radius) || CanopyMap.ToLane(p) < CanopyMap.LaneHalf + radius) return false;
            if (Vector2.Distance(p, CanopyMap.Arena) < CanopyMap.ArenaRadius + radius) return false;
            if (Vector2.Distance(p, CanopyMap.East) < CanopyMap.GladeRadius + radius || Vector2.Distance(p, CanopyMap.West) < CanopyMap.GladeRadius + radius) return false;
            if (Vector2.Distance(p, CanopyMap.King) < 11f + radius || Vector2.Distance(p, CanopyMap.Fallen) < 19f + radius) return false;
            foreach (Vector2 s in CanopyMap.Sleepers) if (Vector2.Distance(p, s) < 12f + radius) return false;
            Land.PassSegment(region, out Vector2 a, out Vector2 b); // the way in stays open
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            if ((a + ab * t - p).magnitude < Regions.PassWidth / 2f + radius) return false;
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int i = 0; i < 6; i++)
            {
                float h = Land.Height(p.x + Mathf.Cos(i * 1.047f) * radius, p.y + Mathf.Sin(i * 1.047f) * radius);
                lowest = Mathf.Min(lowest, h);
                highest = Mathf.Max(highest, h);
            }
            return highest - lowest < CanopySteepest && highest < 3.6f; // not on the ridge
        }

        private static bool CanopySpaced(List<Vector2> placed, Vector2 p, float spacing)
        {
            foreach (Vector2 q in placed) if ((q - p).sqrMagnitude < spacing * spacing) return false;
            return true;
        }

        private static bool CanopyByTrunk(CanopyForest forest, Vector2 p, float margin)
        {
            foreach (CanopyForest.Giant g in forest.Giants)
                if (new Vector2(g.Foot.x - p.x, g.Foot.z - p.y).magnitude < g.Radius + margin) return true;
            foreach (Vector2 s in CanopyMap.Sleepers) if (Vector2.Distance(p, s) < 9f) return true;
            return false;
        }

        private static bool CanopyKeepLow(Vector2 p)
        {
            if (Vector2.Distance(p, CanopyMap.Arena) < CanopyMap.ArenaRadius + CanopyLowRange) return true;
            foreach (Vector2 s in CanopyMap.Sleepers) if (Vector2.Distance(p, s) < CanopyLowRange) return true;
            return false;
        }

        /// <summary>The lowest ground under a trunk's foot, a little deeper, so no edge ever shows.</summary>
        private static float CanopyBase(float x, float z, float radius)
        {
            float y = Land.Height(x, z);
            for (int i = 0; i < 6; i++) y = Mathf.Min(y, Land.Height(x + Mathf.Cos(i * 1.047f) * radius, z + Mathf.Sin(i * 1.047f) * radius));
            return y - 0.06f;
        }

        private static void CanopyTrunk(GameObject on, Vector3 foot, float radius, float height)
        {
            var c = on.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = height + radius * 2f; // its round ends are under the ground and up in the cap
            c.center = foot + Vector3.up * (height * 0.5f);
        }

        // ---------- landmarks ----------

        /// <summary>The oldest mushroom of the forest, twice as tall as the rest, its gills bright enough to steer by.</summary>
        private static void BuildOldKing(Transform root, GameObject trunks, CanopyForest forest, Material trunk, Material cap, Material spot)
        {
            const float height = 29f, thick = 2.7f;
            Vector3 at = CanopyMap.World(CanopyMap.King);
            Transform king = Group("OldKing", root);
            king.position = at + Vector3.down * 0.05f;
            FloraPiece(king, "Trunk", LowPoly.Limb(10, 0.6f), Vector3.zero, new Vector3(thick * 2f, height, thick * 2f), trunk);
            FloraPiece(king, "Foot", LowPoly.Dome(10, 3), Vector3.zero, new Vector3(9f, 5f, 9f), trunk);
            Material gills = EyeGlow(CanopyGlowAqua);
            for (int i = 0; i < 3; i++) // shelves up the trunk
                FloraPiece(king, "Shelf", LowPoly.Dome(9, 2), Quaternion.Euler(0f, 60f + i * 130f, 0f) * new Vector3(2f, 8.5f + i * 5.5f, 0f), new Vector3(6f - i * 0.8f, 2.6f, 6f - i * 0.8f), i == 1 ? spot : cap);
            FloraPiece(king, "Gills", LowPoly.Limb(14, 0.16f), new Vector3(0f, height + 0.6f, 0f), new Vector3(27f, 5f, 27f), gills, new Vector3(180f, 0f, 0f));
            FloraPiece(king, "Cap", LowPoly.Dome(14, 4), new Vector3(0f, height, 0f), new Vector3(30f, 17f, 30f), cap);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.898f, r = i % 2 == 0 ? 10f : 6f;
                float up = Mathf.Sqrt(Mathf.Max(0f, 1f - r * r / 225f)) * 8.5f;
                FloraPiece(king, "Spot", LowPoly.Blob(8, 4), new Vector3(Mathf.Cos(a) * r, height + up - 0.2f, Mathf.Sin(a) * r), new Vector3(4f, 1.3f, 4f), spot,
                    Quaternion.FromToRotation(Vector3.up, new Vector3(Mathf.Cos(a) * r / 15f, up / 8.5f * 1.7f, Mathf.Sin(a) * r / 15f)).eulerAngles);
            }
            Light glow = PointLight(king, new Vector3(0f, height - 7f, 0f), CanopyGlowAqua, 42f, 5f);
            glow.shadows = LightShadows.None;
            CanopyTrunk(trunks, at, thick, height);
            forest.Add(null, thick, height - 4f, 13f, at);
            FloraCount += 14;
        }

        /// <summary>A giant that fell long ago: a log to walk round, its cap on edge like a wall, young ones growing on its back.</summary>
        private static void BuildFallenGiant(Transform root, Material trunk, Material cap, Material spot, Material glow)
        {
            Region r = Regions.Get(5);
            Transform log = Group("FallenGiant", root);
            log.SetPositionAndRotation(CanopyMap.World(CanopyMap.Fallen), Quaternion.LookRotation(new Vector3(r.EntryDir.x, 0f, r.EntryDir.y)));
            FloraPiece(log, "Trunk", LowPoly.Limb(9, 0.7f), new Vector3(0f, 1.3f, 11f), new Vector3(3.6f, 22f, 3.6f), trunk, new Vector3(-90f, 0f, 0f));
            FloraPiece(log, "Gills", LowPoly.Limb(12, 0.3f), new Vector3(0f, 2.4f, -10.9f), new Vector3(10f, 2.4f, 10f), glow, new Vector3(82f, 0f, 0f));
            FloraPiece(log, "Cap", LowPoly.Dome(12, 3), new Vector3(0f, 2.4f, -10.6f), new Vector3(11.5f, 8f, 11.5f), cap, new Vector3(-98f, 0f, 0f));
            for (int i = 0; i < 4; i++)
            {
                GameObject go = FloraPiece(log, "Young", CanopyYoungMesh(), new Vector3(i % 2 == 0 ? 0.4f : -0.4f, 2.55f, -5.5f + i * 4.2f), Vector3.one * (0.7f + 0.25f * (i % 3)), trunk, new Vector3(0f, i * 70f, i % 2 == 0 ? -10f : 10f));
                go.GetComponent<MeshRenderer>().sharedMaterials = new[] { trunk, spot, glow };
            }
            var side = log.gameObject.AddComponent<BoxCollider>();
            side.center = new Vector3(0f, 1.45f, 0.2f);
            side.size = new Vector3(2.9f, 2.9f, 21.4f);
            var wall = log.gameObject.AddComponent<BoxCollider>();
            wall.center = new Vector3(0f, 3.8f, -12.4f);
            wall.size = new Vector3(10f, 7.6f, 3.8f);
            FloraCount += 7;
        }

        /// <summary>A Walking Tree asleep: four trunks under one cap. The boss is built from the same parts.</summary>
        private static GameObject BuildSleeper(Transform root, Vector3 at)
        {
            Transform tree = Group("Sleeper", root);
            tree.position = at;
            Transform crown = Group("Crown", tree);
            crown.localPosition = Vector3.up * WalkingTreeShape.AsleepLift;
            WalkingTreeShape.BuildCrown(crown, 1f);
            for (int i = 0; i < WalkingTreeShape.Legs; i++)
            {
                Vector3 foot = WalkingTreeShape.Foot(i), hip = WalkingTreeShape.Hip(i) + Vector3.up * WalkingTreeShape.AsleepLift;
                WalkingTreeShape.Leg leg = WalkingTreeShape.BuildLeg(tree, 1f);
                leg.Place(at + foot, at + Vector3.Lerp(foot, hip, 0.5f), at + hip);
                var c = tree.gameObject.AddComponent<CapsuleCollider>();
                c.radius = WalkingTreeShape.LegRadius;
                c.height = 9f;
                c.center = Vector3.Lerp(foot, hip, 0.12f) + Vector3.up * 2.5f;
            }
            FloraCount += 24;
            return tree.gameObject;
        }

        // ---------- shapes and colours ----------

        internal static Material CanopyMat(Color colour)
        {
            Material m = WorldPalette.Instance.Get(colour, Surface.Organic);
            m.enableInstancing = true;
            return m;
        }

        /// <summary>A soft glow that stays coloured (the gills light nothing by themselves).</summary>
        internal static Material CanopyGlow(Color colour)
        {
            Material m = WorldPalette.Instance.Get(colour, true, 0.55f);
            m.enableInstancing = true;
            return m;
        }

        private static Material EyeGlow(Color colour) => CreatureModels.EyeMaterial(colour); // shows through the haze from the gate

        internal static Material CanopyTrunkMat => CanopyMat(CanopyTrunkPale);
        internal static Material CanopyCapMat => CanopyMat(CanopyCapViolet);
        internal static Material CanopySpotMat => CanopyMat(CanopySpot);
        internal static Material CanopyGillMat => CanopyGlow(CanopyGlowAqua);

        private static GiantShape[] canopyShapes;

        private static GiantShape[] CanopyShapes()
        {
            if (canopyShapes != null && canopyShapes[0].Mesh != null) return canopyShapes;
            return canopyShapes = new[]
            {
                CanopyGiant("parasol", 14f, 1.05f, 0.62f, 11.5f, 7.5f, 2.2f, false),
                CanopyGiant("bell", 16.5f, 0.9f, 0.6f, 8.6f, 13f, 1.6f, false),
                CanopyGiant("plate", 12f, 1.2f, 0.68f, 14f, 3.2f, 1.7f, false),
                CanopyGiant("double", 16f, 1.0f, 0.6f, 9.5f, 6.5f, 1.8f, true),
                CanopyGiant("young", 10.5f, 0.72f, 0.7f, 7f, 5f, 1.4f, false)
            };
        }

        /// <summary>A giant in metres: trunk with a flared foot and a skirt, cap (width, height of the full ball), gills under it, pale spots on it.</summary>
        private static GiantShape CanopyGiant(string name, float height, float radius, float taper, float capWide, float capHigh, float gillDepth, bool second)
        {
            float top = radius * taper;
            var trunk = new List<CombineInstance>
            {
                Part(LowPoly.Limb(8, taper), Vector3.zero, new Vector3(radius * 2f, height + 0.6f, radius * 2f)),
                Part(LowPoly.Dome(8, 2), Vector3.zero, new Vector3(radius * 3.4f, radius * 2.6f, radius * 3.4f))
            };
            var cap = new List<CombineInstance> { Part(LowPoly.Dome(12, 4), new Vector3(0f, height, 0f), new Vector3(capWide, capHigh, capWide)) };
            var gills = new List<CombineInstance> { Part(LowPoly.Limb(12, 0.2f), new Vector3(0f, height + 0.12f, 0f), new Vector3(capWide * 0.9f, gillDepth, capWide * 0.9f), new Vector3(180f, 0f, 0f)) };
            var spots = new List<CombineInstance>
            {
                Part(LowPoly.Limb(8, 0.45f), new Vector3(0f, height * 0.62f, 0f), new Vector3(top * 4.4f, top * 1.5f, top * 4.4f)) // the skirt
            };
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f + 0.4f, r = (i % 2 == 0 ? 0.33f : 0.2f) * capWide;
                float share = r / (capWide * 0.5f), up = Mathf.Sqrt(1f - share * share) * capHigh * 0.5f;
                var normal = new Vector3(Mathf.Cos(a) * share / capWide, up / (capHigh * capHigh * 0.5f), Mathf.Sin(a) * share / capWide);
                float s = capWide * (i % 2 == 0 ? 0.13f : 0.1f);
                spots.Add(Part(LowPoly.Blob(7, 4), new Vector3(Mathf.Cos(a) * r, height + up, Mathf.Sin(a) * r), new Vector3(s, s * 0.35f, s), Quaternion.FromToRotation(Vector3.up, normal).eulerAngles));
            }
            if (second)
            {
                cap.Add(Part(LowPoly.Dome(10, 3), new Vector3(0f, height * 0.72f, 0f), new Vector3(capWide * 0.72f, capHigh * 0.55f, capWide * 0.72f)));
                gills.Add(Part(LowPoly.Limb(10, 0.25f), new Vector3(0f, height * 0.72f + 0.1f, 0f), new Vector3(capWide * 0.64f, gillDepth * 0.7f, capWide * 0.64f), new Vector3(180f, 0f, 0f)));
            }
            return new GiantShape
            {
                Mesh = Merge("canopy_" + name, trunk, cap, gills, spots),
                Trunk = radius, Height = height, CapY = (second ? height * 0.72f : height) - gillDepth, CapRadius = capWide * (second ? 0.36f : 0.5f)
            };
        }

        private static Mesh canopyYoung, canopyCluster;

        /// <summary>A mushroom 2 m tall: stalk, cap, gills.</summary>
        private static Mesh CanopyYoungMesh()
        {
            if (canopyYoung != null) return canopyYoung;
            return canopyYoung = Merge("canopy_sapling",
                new List<CombineInstance> { Part(LowPoly.Limb(6, 0.6f), Vector3.zero, new Vector3(0.42f, 1.7f, 0.42f)) },
                new List<CombineInstance> { Part(LowPoly.Dome(9, 3), new Vector3(0f, 1.5f, 0f), new Vector3(1.5f, 1.1f, 1.5f)) },
                new List<CombineInstance> { Part(LowPoly.Limb(9, 0.25f), new Vector3(0f, 1.53f, 0f), new Vector3(1.32f, 0.34f, 1.32f), new Vector3(180f, 0f, 0f)) });
        }

        /// <summary>Five small mushrooms: stalks, glowing caps.</summary>
        private static Mesh CanopyClusterMesh()
        {
            if (canopyCluster != null) return canopyCluster;
            var stalks = new List<CombineInstance>();
            var heads = new List<CombineInstance>();
            float[] tall = { 0.55f, 0.36f, 0.42f, 0.24f, 0.3f };
            for (int i = 0; i < tall.Length; i++)
            {
                float a = i * 1.4f, r = i == 0 ? 0f : 0.3f + 0.05f * i;
                var at = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                stalks.Add(Part(LowPoly.Limb(5, 0.6f), at, new Vector3(0.09f, tall[i], 0.09f)));
                heads.Add(Part(LowPoly.Dome(7, 2), at + Vector3.up * (tall[i] * 0.92f), new Vector3(tall[i] * 0.75f, tall[i] * 0.6f, tall[i] * 0.75f)));
            }
            return canopyCluster = Merge("canopy_cluster", stalks, heads);
        }

        internal static CombineInstance Part(Mesh mesh, Vector3 at, Vector3 scale, Vector3 euler = default) =>
            new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(at, Quaternion.Euler(euler), scale) };

        /// <summary>One mesh from many pieces, one sub-mesh (material) per list.</summary>
        internal static Mesh Merge(string name, params List<CombineInstance>[] materials)
        {
            var parts = new CombineInstance[materials.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                var one = new Mesh();
                one.CombineMeshes(materials[i].ToArray(), true, true);
                parts[i] = new CombineInstance { mesh = one, transform = Matrix4x4.identity };
            }
            var all = new Mesh { name = name };
            all.CombineMeshes(parts, false, false);
            all.RecalculateBounds();
            foreach (CombineInstance p in parts) Object.DestroyImmediate(p.mesh);
            return all;
        }
    }

    /// <summary>
    /// The living forest on every machine: where the giants stand (for the animals), the giants that lean out of the Walking Tree's
    /// way, and the sleeping trees, one of which gets up when a lure is full.
    /// </summary>
    public class CanopyForest : MonoBehaviour
    {
        private const float LeanDegrees = 17f, LeanSpeed = 9f, WakeReach = 14f;

        public class Giant
        {
            public Vector3 Foot;
            public float Radius, CapY, CapRadius;
            internal Transform Shape;
            internal Quaternion Upright;
            internal Vector3 Away;
            internal float Lean, LeanUntil;
        }

        public static CanopyForest Instance { get; private set; }
        public readonly List<Giant> Giants = new List<Giant>();
        private readonly List<Giant> leaning = new List<Giant>();
        private readonly List<GameObject> sleepers = new List<GameObject>();
        private RunState last;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        internal void Add(Transform shape, float radius, float capY, float capRadius, Vector3 at = default) =>
            Giants.Add(new Giant { Shape = shape, Foot = shape != null ? shape.position : at, Upright = shape != null ? shape.rotation : Quaternion.identity, Radius = radius, CapY = capY, CapRadius = capRadius });

        internal void AddSleeper(GameObject tree) => sleepers.Add(tree);

        /// <summary>The giant whose trunk is closest to a point, or null.</summary>
        public Giant Nearest(Vector3 p, float within = 999f)
        {
            Giant best = null;
            foreach (Giant g in Giants)
            {
                float d = Flat(g.Foot - p);
                if (d < within) { within = d; best = g; }
            }
            return best;
        }

        /// <summary>The spot itself, or the nearest one beside a trunk that is in the way.</summary>
        public Vector3 BesideTrunks(Vector3 p, float clearance)
        {
            foreach (Giant g in Giants)
            {
                Vector3 away = p - g.Foot;
                away.y = 0f;
                float need = g.Radius + clearance;
                if (away.sqrMagnitude >= need * need) continue;
                p = g.Foot + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * need;
            }
            p.y = Land.Height(p.x, p.z);
            return p;
        }

        /// <summary>Said every frame by the Walking Tree: caps this close to it bend out of its way.</summary>
        public void MakeWay(Vector3 middle, float reach)
        {
            foreach (Giant g in Giants)
            {
                if (g.Shape == null || Flat(g.Foot - middle) > reach + g.CapRadius) continue;
                g.Away = g.Foot - middle;
                g.Away.y = 0f;
                g.Away.Normalize();
                g.LeanUntil = Time.time + 0.5f;
                if (!leaning.Contains(g)) leaning.Add(g);
            }
        }

        /// <summary>Host: the sleeping tree nearest to a point.</summary>
        public bool NearestSleeper(Vector3 to, out Vector3 at)
        {
            at = default;
            float best = float.MaxValue;
            foreach (GameObject s in sleepers)
            {
                if (s == null || !s.activeSelf) continue;
                float d = Flat(s.transform.position - to);
                if (d < best) { best = d; at = s.transform.position; }
            }
            return best < float.MaxValue;
        }

        /// <summary>The boss stands where this tree stood: the scenery makes room until the next landing.</summary>
        public void Wake(Vector3 at)
        {
            foreach (GameObject s in sleepers)
                if (s != null && Flat(s.transform.position - at) < WakeReach) s.SetActive(false);
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != last)
            {
                last = gm.State;
                if (last == RunState.Landed && !Creature.Alive.Exists(c => c != null && c.Rules is WalkingTreeRules))
                    foreach (GameObject s in sleepers) if (s != null) s.SetActive(true);
            }
            for (int i = leaning.Count - 1; i >= 0; i--)
            {
                Giant g = leaning[i];
                g.Lean = Mathf.MoveTowards(g.Lean, Time.time < g.LeanUntil ? LeanDegrees : 0f, LeanSpeed * Time.deltaTime);
                g.Shape.rotation = Quaternion.AngleAxis(g.Lean, Vector3.Cross(Vector3.up, g.Away)) * g.Upright;
                if (g.Lean <= 0f) leaning.RemoveAt(i);
            }
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
