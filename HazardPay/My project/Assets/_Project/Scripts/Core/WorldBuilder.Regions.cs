using System.Collections.Generic;
using HazardPay.World;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Core
{
    /// <summary>
    /// The regions of a planet (Core/Regions.cs): one NavMeshSurface each, the pass gates, and each region's flora
    /// (code-built Moebius-style placeholders, docs/BUILD-PLAN.md T7).
    /// </summary>
    public static partial class WorldBuilder
    {
        public static float NavBuildMs;
        public static float FloraMs;
        public static int FloraCount;
        private static readonly Dictionary<int, NavMeshSurface> regionSurfaces = new Dictionary<int, NavMeshSurface>();

        /// <summary>Bakes the NavMesh of one region (its disc + 10 m). Chunk colliders are all on while it runs.</summary>
        public static void BuildRegionNavMesh(int id)
        {
            Region r = Regions.Get(id);
            if (r == null || !r.Built || regionSurfaces.ContainsKey(id)) return;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Land.Streamer?.HoldAllForBake(id);
            var go = new GameObject("NavMesh_Region" + id);
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3(r.Centre.x, 15f, r.Centre.y);
            var surface = go.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.size = new Vector3((r.Radius + 10f) * 2f, 60f, (r.Radius + 10f) * 2f);
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.3f;     // the default (agent radius / 3) takes too long over 440 m
            surface.overrideTileSize = true;
            surface.tileSize = 256;
            surface.BuildNavMesh();
            regionSurfaces[id] = surface;
            if (id > 1) LinkRegion(r);
            Land.Streamer?.ReleaseBake();
            if (id > 1) Debug.Log($"[NavMesh] Region {id} baked in {(System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency:0} ms");
        }

        private static readonly Dictionary<int, NavMeshLink> regionLinks = new Dictionary<int, NavMeshLink>();

        /// <summary>
        /// Each region has its own mesh, so a wide link through its pass joins it to The Flats (the meshes only overlap,
        /// they do not touch). The link is on only while the pass is open: <see cref="RefreshRegionLinks"/>.
        /// </summary>
        private static void LinkRegion(Region into)
        {
            if (regionLinks.ContainsKey(into.Id)) return;
            Vector2 p = into.EntryPoint, d = into.EntryDir;
            var go = new GameObject("NavMeshLink_1_" + into.Id);
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3(p.x - d.x * 10f, 0f, p.y - d.y * 10f);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
            var link = go.AddComponent<NavMeshLink>();
            link.startPoint = Vector3.zero;
            link.endPoint = new Vector3(0f, 0f, 35f); // 10 m before the barrier to 25 m past it
            link.width = Regions.PassWidth - 3f;
            link.bidirectional = true;
            link.area = 0;
            link.UpdateLink();
            regionLinks[into.Id] = link;
            link.enabled = Regions.IsUnlocked(into.Id);
        }

        /// <summary>Links stay on only for unlocked regions (a new run closes the passes again).</summary>
        public static void RefreshRegionLinks()
        {
            foreach (KeyValuePair<int, NavMeshLink> kv in regionLinks)
                if (kv.Value != null) kv.Value.enabled = Regions.IsUnlocked(kv.Key);
        }

        /// <summary>Has this region been baked (so creatures can walk it)? Regions other than the first wait until they are unlocked.</summary>
        public static bool RegionNavReady(int id) => regionSurfaces.ContainsKey(id);

        /// <summary>At each landing (host): bakes the NavMesh of every unlocked region that does not have one yet.</summary>
        public static void BuildUnlockedNavMeshes()
        {
            foreach (Region r in Regions.All)
                if (r.Built && Regions.IsUnlocked(r.Id)) BuildRegionNavMesh(r.Id);
        }

        // ---------- gates ----------

        private static void BuildRegionGates(Transform parent)
        {
            RegionGate.All.Clear();
            foreach (Region r in Regions.All)
            {
                if (!r.Built || r.Id == 1) continue;
                RegionGate.Build(parent, r);
                Vector2 p = r.EntryPoint;
                Reserve(new Vector3(p.x, 0f, p.y), 16f, 16f);
            }
        }

        // ---------- flora ----------

        private struct FloraKit
        {
            public int Fins, Bulbs, Tufts;
        }

        private static Mesh tuftMesh;

        private static Mesh TuftMesh()
        {
            if (tuftMesh != null) return tuftMesh;
            var parts = new List<CombineInstance>();
            Mesh blade = LowPoly.Limb(4, 0.05f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f + (i % 2) * 17f, lean = 8f + (i % 3) * 7f, h = 0.5f + (i % 3) * 0.18f;
                parts.Add(new CombineInstance
                {
                    mesh = blade,
                    transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.09f, 0f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.09f),
                        Quaternion.Euler(lean * Mathf.Sin(a * Mathf.Deg2Rad), 0f, -lean * Mathf.Cos(a * Mathf.Deg2Rad)),
                        new Vector3(0.07f, h, 0.07f))
                });
            }
            tuftMesh = new Mesh { name = "FlatsTuft" };
            tuftMesh.CombineMeshes(parts.ToArray(), true, true);
            return tuftMesh;
        }

        private static GameObject FloraPiece(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 scale, Material m, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        private static void BuildFlora(Transform parent)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            BuildRegionGates(Group("Gates", parent));
            FloraCount = 0;
            foreach (Region r in Regions.All)
            {
                if (!r.Built) continue;
                Transform root = Group("Flora_" + r.Name, parent);
                switch (r.Id)
                {
                    case 1: BuildFlatsFlora(root, r, new FloraKit { Fins = 34, Bulbs = 110, Tufts = 230 }); break;
                    case 2: BuildBloomfenFlora(root, r, new FloraKit { Fins = 70, Bulbs = 130, Tufts = 260 }); break; // Fins = flower stalks, Bulbs = bell flowers
                    case 3: BuildRibsFlora(root, r); break;
                    case 4: BuildDunesFlora(root, r); break;
                    case 5: BuildCanopyFlora(root, r); break;
                }
            }
            FloraMs = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            Debug.Log($"[Flora] {FloraCount} instances in {FloraMs:0} ms");
        }

        /// <summary>The Flats: tall smooth stone fins, bulb plants and grass tufts.</summary>
        private static void BuildFlatsFlora(Transform root, Region region, FloraKit kit)
        {
            var rng = new System.Random(4000 + region.Id);
            Material stone, stoneDark, stalk, bulbA, bulbB, grassA, grassB;
            using (PropKit.Use(Surface.Rock)) { stone = pal.Get(new Color(0.80f, 0.77f, 0.66f), Surface.Rock); stoneDark = pal.Get(new Color(0.66f, 0.66f, 0.58f), Surface.Rock); }
            using (PropKit.Use(Surface.Organic))
            {
                stalk = pal.Get(new Color(0.45f, 0.62f, 0.36f), Surface.Organic);
                bulbA = pal.Get(new Color(0.62f, 0.83f, 0.79f), Surface.Organic);   // #9fd3c9
                bulbB = pal.Get(new Color(0.95f, 0.62f, 0.48f), Surface.Organic);
            }
            grassA = pal.Get(new Color(0.60f, 0.62f, 0.26f), Surface.Clean);
            grassB = pal.Get(new Color(0.95f, 0.88f, 0.55f), Surface.Clean);   // #F2E3A0
            foreach (Material m in new[] { stone, stoneDark, stalk, bulbA, bulbB, grassA, grassB }) m.enableInstancing = true;

            Mesh ball = LowPoly.Blob(7, 4, 0.12f, 3);
            Mesh fin = LowPoly.Blob(8, 5, 0.06f, 11);
            Mesh stem = LowPoly.Limb(6, 0.6f);
            var placed = new List<Vector2>();
            bool Spaced(float x, float z, float spacing)
            {
                foreach (Vector2 q in placed) if ((q - new Vector2(x, z)).sqrMagnitude < spacing * spacing) return false;
                return true;
            }
            Vector2 RandomIn(float margin)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * (region.CrestRadius - margin);
                return region.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            }

            // Fins: smooth stone blades 4-9 m tall. One upright box collider each, flush on flat ground.
            int fins = 0;
            for (int attempt = 0; attempt < 600 && fins < kit.Fins; attempt++)
            {
                Vector2 p = RandomIn(12f);
                float height = 4f + (float)rng.NextDouble() * 5f, thick = 1.2f + (float)rng.NextDouble() * 1.0f, wide = 2.6f + (float)rng.NextDouble() * 2.6f;
                if (NearReservedArea(p.x, p.y, 4f) || !Spaced(p.x, p.y, 14f)) continue;
                placed.Add(p);
                var go = new GameObject("Fin");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                FloraPiece(go.transform, "Body", fin, new Vector3(0f, height * 0.4f, 0f), new Vector3(thick, height, wide), rng.NextDouble() < 0.5 ? stone : stoneDark, new Vector3(0f, 0f, ((float)rng.NextDouble() - 0.5f) * 6f));
                if (rng.NextDouble() < 0.5) FloraPiece(go.transform, "Cap", ball, new Vector3(0f, height * 0.88f, 0f), new Vector3(thick * 0.8f, height * 0.18f, wide * 0.7f), stoneDark);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(thick * 0.6f, height * 0.8f, wide * 0.6f);
                box.center = new Vector3(0f, height * 0.4f, 0f);
                FloraCount++; fins++;
            }

            // Bulb plants: a stalk with a round pod on top. Upright capsule collider (1.4-2.3 m).
            int bulbs = 0;
            for (int attempt = 0; attempt < 900 && bulbs < kit.Bulbs; attempt++)
            {
                Vector2 p = RandomIn(10f);
                float height = 1.4f + (float)rng.NextDouble() * 0.9f;
                if (NearReservedArea(p.x, p.y, 1.5f) || !Spaced(p.x, p.y, 6f)) continue;
                placed.Add(p);
                var go = new GameObject("BulbPlant");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                float pod = 0.7f + (float)rng.NextDouble() * 0.5f;
                Transform sway = Group("Sway", go.transform);
                FloraPiece(sway, "Stalk", stem, Vector3.zero, new Vector3(0.28f, height, 0.28f), stalk, new Vector3(((float)rng.NextDouble() - 0.5f) * 8f, 0f, 0f));
                FloraPiece(sway, "Pod", ball, new Vector3(0f, height + pod * 0.15f, 0f), new Vector3(pod, pod * 1.1f, pod), rng.NextDouble() < 0.7 ? bulbA : bulbB);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.radius = 0.38f;
                cap.height = height + pod * 0.5f;
                cap.center = new Vector3(0f, cap.height / 2f, 0f);
                SoftPlant.Make(go, sway, cap);
                bulbs++; FloraCount++;
            }

            // Grass tufts: visual only (no collider), anywhere on the ground that is not a path or the ship's pad.
            Transform tufts = Group("Tufts", root);
            int made = 0;
            for (int attempt = 0; attempt < 1500 && made < kit.Tufts; attempt++)
            {
                Vector2 p = RandomIn(6f);
                if (Vector2.Distance(p, new Vector2(ShipCenter.x, ShipCenter.z)) < 22f) continue;
                if (Vector2.Distance(p, new Vector2(PadCenter.x, PadCenter.z)) < 14f) continue;
                if (NearRoad(p.x, p.y, 0.6f)) continue;
                float y = Land.Height(p.x, p.y);
                if (y > 6f) continue;
                float s = 0.8f + (float)rng.NextDouble() * 0.9f;
                var go = FloraPiece(tufts, "Tuft", TuftMesh(), new Vector3(p.x, y - 0.03f, p.y), new Vector3(s, s, s), rng.NextDouble() < 0.6 ? grassA : grassB,
                    new Vector3(0f, (float)rng.NextDouble() * 360f, 0f));
                made++; FloraCount++;
            }
            if (made > 1) StaticBatchingUtility.Combine(tufts.gameObject);
        }
    }
}
