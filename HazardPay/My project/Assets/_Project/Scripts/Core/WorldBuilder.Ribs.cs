using System.Collections.Generic;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// What stands in The Ribs (Region 3): rows of rib arches over the canyon, smooth stone columns, and a few hardy plants.
    /// Everything solid is on the flat floor, with one upright box each.
    /// </summary>
    public static partial class WorldBuilder
    {
        /// <summary>A leg of an arch or a column: what a rolling animal crashes into, and what you can press yourself against.</summary>
        public struct RibPillar
        {
            public Vector3 Foot;
            public float Radius, Height;
            /// <summary>Holds up an arch (loose rock comes down from it when it is hit).</summary>
            public bool Arch;
        }

        /// <summary>Every leg and column of The Ribs (filled while the world is built, the same on every machine).</summary>
        public static readonly List<RibPillar> RibPillars = new List<RibPillar>();

        private const int RibColumns = 34, RibCandles = 30, RibAgaves = 46, RibTufts = 140;
        private const float RibColliderTop = 8f; // up there the rib already leans over the canyon

        private static void BuildRibsFlora(Transform root, Region region)
        {
            RibPillars.Clear();
            var rng = new System.Random(4000 + region.Id);
            Material pale, rose, dusk, stalk, leafA, leafB, bloom, grassA, grassB;
            using (PropKit.Use(Surface.Rock))
            {
                pale = pal.Get(new Color(0.96f, 0.82f, 0.66f), Surface.Rock);
                rose = pal.Get(new Color(0.90f, 0.62f, 0.52f), Surface.Rock);
                dusk = pal.Get(new Color(0.60f, 0.34f, 0.36f), Surface.Rock);
            }
            using (PropKit.Use(Surface.Organic))
            {
                stalk = pal.Get(new Color(0.26f, 0.52f, 0.50f), Surface.Organic);
                leafA = pal.Get(new Color(0.33f, 0.62f, 0.57f), Surface.Organic);
                leafB = pal.Get(new Color(0.55f, 0.74f, 0.62f), Surface.Organic);
                bloom = pal.Get(new Color(0.99f, 0.83f, 0.42f), Surface.Organic);
            }
            grassA = pal.Get(new Color(0.62f, 0.66f, 0.42f), Surface.Clean);
            grassB = pal.Get(new Color(0.97f, 0.80f, 0.58f), Surface.Clean);
            foreach (Material m in new[] { pale, rose, dusk, stalk, leafA, leafB, bloom, grassA, grassB }) m.enableInstancing = true;

            Transform arches = Group("Arches", root);
            for (int i = 0; i < Land.RibsArches.Length; i++) BuildRibArch(arches, Land.RibsArches[i], i % 2 == 0 ? pale : rose, dusk);

            var placed = new List<Vector2>();
            bool Spaced(float x, float z, float spacing)
            {
                foreach (Vector2 q in placed) if ((q - new Vector2(x, z)).sqrMagnitude < spacing * spacing) return false;
                return true;
            }
            bool ClearOfPillars(float x, float z, float gap)
            {
                foreach (RibPillar p in RibPillars) if (new Vector2(p.Foot.x - x, p.Foot.z - z).magnitude < p.Radius + gap) return false;
                return true;
            }
            Vector2 RandomIn(float margin)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)rng.NextDouble()) * (region.CrestRadius - margin);
                return region.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
            }

            // Columns: smooth stone, waisted, with a wide cap. The arena keeps its six legs only, so the Landslide has room to roll.
            Transform columns = Group("Columns", root);
            Mesh[] shapes = new Mesh[4];
            for (int i = 0; i < shapes.Length; i++) shapes[i] = ColumnMesh(i);
            int made = 0;
            for (int attempt = 0; attempt < 900 && made < RibColumns; attempt++)
            {
                Vector2 p = RandomIn(20f);
                float radius = R(rng, 0.95f, 1.6f), height = R(rng, 5f, 11f);
                if (made < 3) { radius = 1.7f + made * 0.15f; height = 17f + made * 2.5f; } // the Needles: three tall ones to steer by
                if ((p - region.Centre).magnitude < Land.RibsArena + 6f || NearReservedArea(p.x, p.y, radius + 3f)) continue;
                if (!Spaced(p.x, p.y, 13f) || !ClearOfPillars(p.x, p.y, 6f + radius)) continue;
                placed.Add(p);
                var go = new GameObject("Column");
                go.transform.SetParent(columns, false);
                go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), Quaternion.Euler(0f, R(rng, 0f, 360f), 0f));
                FloraPiece(go.transform, "Stone", shapes[rng.Next(shapes.Length)], Vector3.zero, new Vector3(radius, height, radius), rng.NextDouble() < 0.5 ? pale : rose);
                FloraPiece(go.transform, "Foot", LowPoly.Blob(9, 4, 0.08f, 5), new Vector3(0f, -0.1f, 0f), new Vector3(radius * 2.9f, 0.7f, radius * 2.9f), dusk);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(radius * 1.7f, height, radius * 1.7f);
                box.center = new Vector3(0f, height * 0.5f, 0f);
                RibPillars.Add(new RibPillar { Foot = go.transform.position, Radius = radius, Height = height });
                made++; FloraCount++;
            }

            // Candles: a tall ribbed stalk with a yellow flower on top.
            Mesh candle = LowPoly.Limb(7, 0.72f), ball = LowPoly.Blob(7, 4, 0.06f, 3);
            made = 0;
            for (int attempt = 0; attempt < 700 && made < RibCandles; attempt++)
            {
                Vector2 p = RandomIn(16f);
                float height = R(rng, 1.8f, 3.2f);
                if (NearReservedArea(p.x, p.y, 1.5f) || !Spaced(p.x, p.y, 7f) || !ClearOfPillars(p.x, p.y, 3.2f)) continue;
                placed.Add(p);
                Transform sway = SoftRibPlant(root, "Candle", p, R(rng, 0f, 360f), 0.36f, height);
                FloraPiece(sway, "Stalk", candle, Vector3.zero, new Vector3(0.62f, height, 0.62f), stalk);
                FloraPiece(sway, "Arm", candle, new Vector3(0.16f, height * 0.42f, 0f), new Vector3(0.3f, height * 0.38f, 0.3f), leafA, new Vector3(0f, 0f, -38f));
                FloraPiece(sway, "Flower", ball, new Vector3(0f, height + 0.08f, 0f), new Vector3(0.62f, 0.4f, 0.62f), bloom);
                made++; FloraCount++;
            }

            // Agaves: a crown of thick blue-green blades.
            Mesh crown = AgaveMesh();
            made = 0;
            for (int attempt = 0; attempt < 900 && made < RibAgaves; attempt++)
            {
                Vector2 p = RandomIn(14f);
                if (NearReservedArea(p.x, p.y, 1.5f) || !Spaced(p.x, p.y, 5f) || !ClearOfPillars(p.x, p.y, 3.2f)) continue;
                placed.Add(p);
                float s = R(rng, 1.15f, 1.7f);
                Transform sway = SoftRibPlant(root, "Agave", p, R(rng, 0f, 360f), 0.42f, s);
                FloraPiece(sway, "Blades", crown, Vector3.zero, Vector3.one * s, rng.NextDouble() < 0.55 ? leafA : leafB);
                made++; FloraCount++;
            }

            // Dry grass: visual only, on the floor and up the slopes.
            Transform tufts = Group("Tufts", root);
            made = 0;
            for (int attempt = 0; attempt < 1200 && made < RibTufts; attempt++)
            {
                Vector2 p = RandomIn(16f);
                if (NearRoad(p.x, p.y, 0.6f) || !ClearOfPillars(p.x, p.y, 1.2f)) continue;
                float y = Land.Height(p.x, p.y);
                if (Mathf.Abs(Land.Height(p.x + 1f, p.y) - y) + Mathf.Abs(Land.Height(p.x, p.y + 1f) - y) > 0.8f) continue; // not on a cliff
                float s = R(rng, 0.8f, 1.7f);
                FloraPiece(tufts, "Tuft", TuftMesh(), new Vector3(p.x, y - 0.06f, p.y), new Vector3(s, s, s), rng.NextDouble() < 0.6 ? grassA : grassB, new Vector3(0f, R(rng, 0f, 360f), 0f));
                made++; FloraCount++;
            }
            StaticBatchingUtility.Combine(arches.gameObject);
            StaticBatchingUtility.Combine(columns.gameObject);
            if (made > 1) StaticBatchingUtility.Combine(tufts.gameObject);
        }

        private static Transform SoftRibPlant(Transform root, string name, Vector2 at, float yaw, float radius, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(new Vector3(at.x, 0f, at.y), Quaternion.Euler(0f, yaw, 0f));
            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = radius;
            cap.height = Mathf.Max(1.2f, height);
            cap.center = new Vector3(0f, cap.height / 2f, 0f);
            Transform sway = Group("Sway", go.transform);
            SoftPlant.Make(go, sway, cap);
            return sway;
        }

        // ---------- arches ----------

        /// <summary>Two ribs that rise from the canyon floor and nearly touch high over it. Only their feet are solid.</summary>
        private static void BuildRibArch(Transform parent, Land.RibArch a, Material stone, Material foot)
        {
            Vector3 along = Land.RibsDir(1f, 0f);
            Quaternion turn = Quaternion.LookRotation(along) * Quaternion.Euler(0f, a.Turn, 0f);
            Vector3 middle = Land.RibsPoint(a.U, a.V);
            for (int side = -1; side <= 1; side += 2)
            {
                if (a.Only != 0 && a.Only != side) continue;
                // Unity's right is the frame's -v.
                Vector3 at = middle + turn * new Vector3(-side * a.HalfSpan, 0f, 0f);
                var go = new GameObject("Rib");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(at, turn);
                FloraPiece(go.transform, "Stone", RibMesh(a, side), Vector3.zero, Vector3.one, stone);
                FloraPiece(go.transform, "Foot", LowPoly.Blob(10, 4, 0.07f, 8), new Vector3(0f, -0.1f, 0f), new Vector3(a.Leg * 3.3f, a.Leg * 0.9f, a.Leg * 3.7f), foot);
                var box = go.AddComponent<BoxCollider>();
                float top = Mathf.Min(RibColliderTop, a.Height * 0.5f);
                box.size = new Vector3(a.Leg * 1.75f, top, a.Leg * 2.1f);
                box.center = new Vector3(0f, top * 0.5f, 0f);
                RibPillars.Add(new RibPillar { Foot = at, Radius = a.Leg, Height = a.Height, Arch = true });
                FloraCount++;
            }
        }

        /// <summary>One rib, its foot at the origin: straight up, then curling in over the canyon, thinner and thinner, swept back a little.</summary>
        private static Mesh RibMesh(Land.RibArch a, int side)
        {
            const int rings = 13;
            const float last = 85f; // degrees: the tips stop just short of each other
            var line = new Vector3[rings + 1];
            var thick = new float[rings + 1];
            line[0] = new Vector3(0f, -1.3f, 0f);
            thick[0] = a.Leg * 1.2f;
            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)(rings - 1), angle = t * last * Mathf.Deg2Rad;
                float across = Mathf.Pow(Mathf.Cos(angle), 0.8f) * (1f + 0.1f * Mathf.Sin(2f * angle)); // bulges out before it curls in
                float up = Mathf.Pow(Mathf.Sin(angle), 0.9f);
                line[i + 1] = new Vector3(side * a.HalfSpan * (1f - across), a.Height * up, -a.Height * 0.12f * up * up);
                thick[i + 1] = a.Leg * Mathf.Lerp(1f, 0.34f, Mathf.Pow(t, 1.3f));
            }
            return Tube("Rib", line, thick, 9, 1.22f);
        }

        private static Mesh ColumnMesh(int shape)
        {
            const int rings = 8;
            var line = new Vector3[rings + 1];
            var thick = new float[rings + 1];
            float waist = 0.62f + shape * 0.06f, at = 0.55f + shape * 0.07f;
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                line[i] = new Vector3(Mathf.Sin(t * 5f + shape) * 0.08f * t, Mathf.Lerp(-0.12f, 1f, t), 0f);
                float narrow = Mathf.Exp(-Mathf.Pow((t - at) / 0.3f, 2f));
                thick[i] = (1f - (1f - waist) * narrow) * (i == rings ? 0.6f : i == rings - 1 ? 1.02f : 1f);
            }
            return Tube("Column" + shape, line, thick, 9, 1f);
        }

        private static Mesh agaveMesh;

        private static Mesh AgaveMesh()
        {
            if (agaveMesh != null) return agaveMesh;
            var parts = new List<CombineInstance>();
            Mesh blade = LowPoly.Limb(4, 0.08f);
            for (int i = 0; i < 11; i++)
            {
                float a = i * 137.5f, lean = i < 4 ? 12f : 42f + (i % 3) * 7f, len = i < 4 ? 1f : 0.85f;
                parts.Add(new CombineInstance
                {
                    mesh = blade,
                    transform = Matrix4x4.TRS(new Vector3(0f, -0.05f, 0f), Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(lean, 0f, 0f), new Vector3(0.3f, len, 0.12f))
                });
            }
            agaveMesh = new Mesh { name = "Agave" };
            agaveMesh.CombineMeshes(parts.ToArray(), true, true);
            return agaveMesh;
        }

        /// <summary>A faceted tube along a line in the XY plane (or upright), closed at the top. <paramref name="deep"/> widens it along z.</summary>
        private static Mesh Tube(string name, Vector3[] line, float[] thick, int sides, float deep)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            var ring = new Vector3[line.Length, sides];
            for (int i = 0; i < line.Length; i++)
            {
                Vector3 along = line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)];
                Vector3 across = Vector3.Cross(along, Vector3.forward).normalized;
                for (int s = 0; s < sides; s++)
                {
                    float a = (s + (i % 2) * 0.5f) / sides * Mathf.PI * 2f;
                    ring[i, s] = line[i] + across * (Mathf.Cos(a) * thick[i]) + Vector3.forward * (Mathf.Sin(a) * thick[i] * deep);
                }
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { (b, c) = (c, b); n = -n; }
                int k = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
            }
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector3 inside = (line[i] + line[i + 1]) * 0.5f;
                for (int s = 0; s < sides; s++)
                {
                    int s1 = (s + 1) % sides;
                    Vector3 a = ring[i, s], b = ring[i, s1], c = ring[i + 1, s], d = ring[i + 1, s1];
                    if (i % 2 == 0) { Tri(a, b, c, inside); Tri(b, d, c, inside); }
                    else { Tri(a, b, d, inside); Tri(a, d, c, inside); }
                }
            }
            int end = line.Length - 1;
            Vector3 tip = line[end] + (line[end] - line[end - 1]).normalized * thick[end] * 0.5f;
            for (int s = 0; s < sides; s++) Tri(ring[end, s], ring[end, (s + 1) % sides], tip, line[end]);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
