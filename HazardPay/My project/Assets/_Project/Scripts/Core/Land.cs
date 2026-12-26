using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Core
{
    /// <summary>
    /// The land of the planet: a heightmap in 96 m chunks. The rule that keeps the rest of the game working: everything the
    /// level builder places (the ship, the crater pad, tracks, gates) lives on flat "pads" at exactly y = 0, and the land
    /// rises smoothly around them (height = raw hills x blend, where blend is 0 on a pad and eases to 1 a few metres out).
    /// Valleys between hills are also exactly 0, so the ground is flat wherever the noise is low.
    /// Everything here is a pure function of fixed data (own hash noise + <see cref="Regions"/>), so every machine in a co-op
    /// game builds the same world. A region is added by data (Region.Built = true): the chunk grid, the border ridge, the pass
    /// and its flat track all come from the region records.
    /// </summary>
    public static partial class Land
    {
        public const float ChunkSize = 96f;
        public const float Step0 = 2f, Step1 = 6f;       // LOD0 and LOD1 grid spacing
        public const float Lod0Range = 220f;              // chunks nearer than this to a player use LOD0 (2 m grid)
        public const float ColliderRange = 160f;          // only LOD0 chunks nearer than this get a MeshCollider
        public const float RockSlope = 0.7f;              // faces steeper than this (|normal.y| below it, about 45 degrees) are bare rock
        public const float RidgeHeight = 26f;
        public const float RollingAmplitude = 3f;         // The Flats: gentle rolling
        public const float BasinBankHeight = 1.5f;        // Bloomfen: low banks round flat basins
        public const float WaterLevel = 0f;               // the basin floor; the water surface is drawn later

        private struct Pad { public Vector2 A, B; public float R, W; }
        private static readonly List<Pad> pads = new List<Pad>();
        private static readonly List<Vector4> mounds = new List<Vector4>(); // old sites: x, z, sigma, height
        private static readonly List<Vector2[]> gullies = new List<Vector2[]>();
        private static readonly List<float[]> ridges = new List<float[]>();
        private static bool ready;

        public static int Triangles;
        public static int ChunkCount;
        public static float BuildMs;
        public static float MaxHeight;
        public static LandStreamer Streamer { get; private set; }

        /// <summary>The flat corridor of the pass into a region: from well inside The Flats' ridge to well past the region's own.</summary>
        public static void PassSegment(Region into, out Vector2 a, out Vector2 b)
        {
            a = into.EntryPoint - into.EntryDir * 35f;
            b = into.Centre - into.EntryDir * (into.CrestRadius - 35f);
        }

        /// <summary>Call when region data changes (a region becomes Built), so pads and chunks are rebuilt.</summary>
        public static void Invalidate() => ready = false;

        private static Vector2 V(Vector3 v) => new Vector2(v.x, v.z);
        /// <summary>A round flat pad at y = 0: radius r, easing into the land over w metres.</summary>
        private static void Disc(Vector3 c, float r, float w) => pads.Add(new Pad { A = V(c), B = V(c), R = r, W = w });
        /// <summary>A flat corridor from a to b, r metres to each side.</summary>
        private static void Cap(Vector2 a, Vector2 b, float r, float w) => pads.Add(new Pad { A = a, B = b, R = r, W = w });

        private static void Init()
        {
            pads.Clear(); mounds.Clear(); gullies.Clear(); ridges.Clear();

            Disc(WorldBuilder.ShipCenter, 20f, 11f);                       // the ship's pad (13 x 15 m hull) and its ramp
            Disc(WorldBuilder.PadCenter, 14.5f, 10f);                      // the crater floor with the lure pad
            foreach (WorldBuilder.RoadSpine spine in WorldBuilder.RoadSpines)
                for (int i = 0; i + 1 < spine.Points.Length; i++)
                    Cap(V(spine.Points[i]), V(spine.Points[i + 1]), 4.3f, 7f); // haul tracks stay flat

            // The pass into each region (flat-bottomed, 15 m wide), through both ridges.
            foreach (Region r in Regions.All)
            {
                if (!r.Built || r.Id == 1) continue;
                PassSegment(r, out Vector2 a, out Vector2 b);
                Cap(a, b, Regions.PassWidth / 2f, 8f);
            }
            RibsPads();
            DunesPads();
            CanopyPads();

            if (Features.OldDrossSites)
            {
                Cap(V(WorldBuilder.YardCentre), new Vector2(-41f, 5f), 19f, 10f);
                Disc(WorldBuilder.QuarryCentre, 20f, 10f);
                Disc(WorldBuilder.PipesCentre, 20f, 10f);
                Disc(WorldBuilder.WreckCentre, 16f, 9f);
                Disc(WorldBuilder.PlantCentre, 20f, 10f);
                Cap(new Vector2(-60f, 68f), new Vector2(-62f, 76f), 17f, 9f);
                Vector2 axis = new Vector2(Mathf.Sin(15f * Mathf.Deg2Rad), Mathf.Cos(15f * Mathf.Deg2Rad)) * 13f;
                Vector2 rc = V(WorldBuilder.RibcageCentre);
                Cap(rc - axis, rc + axis, 9f, 8f);

                mounds.Add(new Vector4(22f, -43f, 7f, 5f));
                mounds.Add(new Vector4(-18f, -34f, 6f, 4f));
                mounds.Add(new Vector4(68f, -58f, 8f, 6f));
                mounds.Add(new Vector4(-72f, 12f, 8f, 5.5f));
                mounds.Add(new Vector4(24f, 54f, 6f, 4.5f));
                mounds.Add(new Vector4(-16f, 52f, 7f, 5f));
                mounds.Add(new Vector4(72f, 62f, 7.5f, 5.5f));
                mounds.Add(new Vector4(-26f, -66f, 6f, 4f));
                mounds.Add(new Vector4(14f, 6f, 6f, 3.5f));
                mounds.Add(new Vector4(-62f, 36f, 5f, 3.5f));
                ridges.Add(new[] { 14f, -62f, 32f, -44f, 5f, 6f });
                ridges.Add(new[] { -22f, -72f, -4f, -64f, 5f, 5f });
                ridges.Add(new[] { 22f, -6f, 30f, 14f, 5f, 5.5f });
                ridges.Add(new[] { -30f, 31f, -12f, 46f, 5f, 5.5f });
                ridges.Add(new[] { -72f, -34f, -64f, 0f, 6f, 6.5f });
                ridges.Add(new[] { 46f, 4f, 58f, 8f, 5f, 5f });
                ridges.Add(new[] { 14f, 38f, 26f, 56f, 5f, 5f });
                ridges.Add(new[] { -14f, -36f, -6f, -24f, 4.5f, 4f });
                ridges.Add(new[] { -78f, 40f, -70f, 64f, 6f, 6f });
                ridges.Add(new[] { 62f, -44f, 78f, -30f, 5f, 6f });
                gullies.Add(new[] { new Vector2(62f, 32f), new Vector2(72f, 36f), new Vector2(80f, 34f), new Vector2(85f, 38f) });
                gullies.Add(new[] { new Vector2(62f, 24f), new Vector2(70f, 16f), new Vector2(76f, 8f), new Vector2(84f, 2f) });
                gullies.Add(new[] { new Vector2(60f, 42f), new Vector2(66f, 52f), new Vector2(75f, 56f) });
            }
            ready = true;
        }

        // ---------- noise ----------

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float VNoise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(xi, yi), Hash(xi + 1, yi), fx);
            float b = Mathf.Lerp(Hash(xi, yi + 1), Hash(xi + 1, yi + 1), fx);
            return Mathf.Lerp(a, b, fy);
        }

        private static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++) { sum += VNoise(x, y) * amp; norm += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return sum / norm;
        }

        private static float S01(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        // ---------- the field ----------

        /// <summary>1 far from every pad, 0 on a pad, easing smoothly between (no seams, no cliffs at a pad's edge).</summary>
        public static float Blend(float x, float z)
        {
            if (!ready) Init();
            var p = new Vector2(x, z);
            float b = 1f;
            foreach (Pad pad in pads)
            {
                Vector2 ab = pad.B - pad.A;
                float len2 = ab.sqrMagnitude;
                float t = len2 < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - pad.A, ab) / len2);
                float d = (pad.A + ab * t - p).magnitude - pad.R;
                if (d <= 0f) return 0f;
                b = Mathf.Min(b, S01(d / pad.W));
            }
            return b;
        }

        private static float GullyFactor(float x, float z)
        {
            float f = 1f;
            var p = new Vector2(x, z);
            foreach (Vector2[] line in gullies)
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    Vector2 ab = line[i + 1] - line[i];
                    float t = Mathf.Clamp01(Vector2.Dot(p - line[i], ab) / ab.sqrMagnitude);
                    float d = (line[i] + ab * t - p).magnitude;
                    f = Mathf.Min(f, S01((d - 3f) / 12f));
                }
            return f;
        }

        private static float Ring(float x, float z, Vector3 c, float r0, float sigma, float amp)
        {
            float d = new Vector2(x - c.x, z - c.z).magnitude;
            float k = (d - r0) / sigma;
            float wobble = 0.7f + 0.6f * Fbm(x * 0.06f + 3f, z * 0.06f + 9f, 2);
            return amp * Mathf.Exp(-k * k) * wobble;
        }

        /// <summary>The border ridge of every built region: a steep wall (too steep to climb) of 20-30 m.</summary>
        private static float RegionRidges(float x, float z)
        {
            float h = 0f;
            foreach (Region r in Regions.All)
            {
                if (!r.Built) continue;
                float dist = new Vector2(x - r.Centre.x, z - r.Centre.y).magnitude;
                float crest = r.CrestRadius + (Fbm(x * 0.02f + r.Id * 7f, z * 0.02f, 2) - 0.5f) * 14f;
                float k = (dist - crest) / 10f;
                if (k > 4f || k < -4f) continue;
                h = Mathf.Max(h, RidgeHeight * Mathf.Exp(-k * k) * (0.8f + 0.4f * Fbm(x * 0.05f, z * 0.05f + r.Id * 3f, 2)));
            }
            return h;
        }

        /// <summary>Ground height at (x, z). Exactly 0 on every pad and in the valleys.</summary>
        public static float Height(float x, float z)
        {
            float b = Blend(x, z);
            if (b <= 0f) return 0f;

            float h = 0f;
            float n = Fbm(x * 0.028f + 10f, z * 0.028f + 40f, 3);
            if (Features.OldDrossSites)
            {
                float r = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 5f) + Mathf.Pow(Mathf.Abs(z), 5f), 0.2f);
                h = S01((r - 50f) / 38f) * (9f + 3f * Fbm(x * 0.045f, z * 0.045f, 2)); // the old closing ridges
                h += S01((n - 0.44f) / 0.22f) * (7f + 2f * Fbm(x * 0.07f, z * 0.07f, 2));
                h += Ring(x, z, WorldBuilder.QuarryCentre, 33f, 6f, 6.5f);
                float bx = x + 38f, bz = z - 74f;
                h += 9f * Mathf.Exp(-(bx * bx + bz * bz) / (2f * 14f * 14f));
                foreach (Vector4 m in mounds)
                {
                    float dx = x - m.x, dz = z - m.y;
                    h += m.w * Mathf.Exp(-(dx * dx + dz * dz) / (2f * m.z * m.z));
                }
                foreach (float[] rg in ridges)
                {
                    Vector2 a = new Vector2(rg[0], rg[1]), ab = new Vector2(rg[2], rg[3]) - a, p = new Vector2(x, z);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    float d = (a + ab * t - p).magnitude;
                    h += rg[5] * Mathf.Exp(-(d * d) / (2f * rg[4] * rg[4])) * (0.75f + 0.5f * Fbm(x * 0.09f, z * 0.09f, 2));
                }
                h *= GullyFactor(x, z);
            }
            else
            {
                // Gentle rolling hills (valleys stay flat), and the region border ridges.
                // Bloomfen is mostly flat basin floor with low banks (<= 1.5 m); The Flats roll more (3 m).
                float basin = Regions.Weight(2, x, z);
                float amp = Mathf.Lerp(RollingAmplitude, BasinBankHeight, basin);
                h = S01((n - Mathf.Lerp(0.44f, 0.52f, basin)) / 0.22f) * (amp * 0.8f + amp * 0.2f * Fbm(x * 0.07f, z * 0.07f, 2));
                // Regions 3 to 5 shape their own ground (Land.Ribs.cs, Land.Dunes.cs, Land.Canopy.cs).
                float w3 = Regions.Weight(3, x, z), w4 = Regions.Weight(4, x, z), w5 = Regions.Weight(5, x, z);
                float own = w3 + w4 + w5;
                if (own > 0.001f)
                {
                    float rest = Mathf.Max(0f, 1f - own), all = own + rest;
                    h *= rest / all;
                    if (w3 > 0.001f) h += RibsShape(x, z) * w3 / all;
                    if (w4 > 0.001f) h += DunesShape(x, z) * w4 / all;
                    if (w5 > 0.001f) h += CanopyShape(x, z) * w5 / all;
                }
                h += RegionRidges(x, z);
            }
            h += Ring(x, z, WorldBuilder.PadCenter, 26f, 5.5f, 5.5f); // crater rim

            if (h > 0.5f) h += (Fbm(x * 0.16f, z * 0.16f, 2) - 0.5f) * 0.8f * S01(h / 3f) * (1f - Regions.Weight(4, x, z));    // a little roughness on the heights (wind-blown dunes stay smooth)
            return Mathf.Max(0f, h * b);
        }

        /// <summary>Is the ground exactly flat (y = 0) in a disc of this radius? Filler that is placed at y = 0 asks first.</summary>
        public static bool IsFlat(float x, float z, float radius)
        {
            if (!ready) Init();
            const float eps = 0.004f;
            float rr = radius + Step0;
            if (Height(x, z) > eps) return false;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                if (Height(x + Mathf.Cos(a) * rr, z + Mathf.Sin(a) * rr) > eps) return false;
            }
            return true;
        }

        // ---------- meshes ----------

        private static Vector3 LinearColour(Color c) { Color l = c.linear; return new Vector3(l.r, l.g, l.b); }

        /// <summary>One chunk's mesh at a grid spacing: ground and rock sub-meshes, normals from the height field (so chunks of
        /// different detail shade alike) and a skirt round the edge so a LOD0 chunk next to a LOD1 chunk never shows a crack.</summary>
        public static Mesh MakeChunkMesh(float x0, float z0, float step, string name)
        {
            int cells = Mathf.RoundToInt(ChunkSize / step);
            int n = cells + 1;
            int pn = n + 2;
            var hp = new float[pn * pn]; // heights with a one-vertex border
            for (int j = 0; j < pn; j++)
                for (int i = 0; i < pn; i++)
                    hp[j * pn + i] = Height(x0 + (i - 1) * step, z0 + (j - 1) * step);
            float H(int i, int j) => hp[(j + 1) * pn + (i + 1)];

            int skirtCount = 4 * cells * 2;
            var verts = new List<Vector3>(n * n + skirtCount + 8);
            var normals = new List<Vector3>(n * n + skirtCount + 8);
            var uvs = new List<Vector2>(n * n + skirtCount + 8);
            var tints = new List<Vector4>(n * n + skirtCount + 8); // read by Toon.shader on the ground: colour relative to The Flats, w = mud
            Vector3 flats = LinearColour(Regions.Get(1).GroundA);
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step;
                    verts.Add(new Vector3(x, H(i, j), z));
                    normals.Add(new Vector3(H(i - 1, j) - H(i + 1, j), 2f * step, H(i, j - 1) - H(i, j + 1)).normalized);
                    uvs.Add(new Vector2(x, z) * 0.1f);
                    Vector3 lin = LinearColour(DunesColour(RibsColour(Regions.GroundAt(x, z), x, z, H(i, j), normals[normals.Count - 1].y), x, z, H(i, j), normals[normals.Count - 1].y));
                    tints.Add(new Vector4(lin.x / flats.x, lin.y / flats.y, lin.z / flats.z, Mud.At(x, z, H(i, j)) ? 1f : 0f));
                }

            var soft = new List<int>(cells * cells * 6);
            var steep = new List<int>();
            void Tri(int a, int b, int c)
            {
                Vector3 fn = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]).normalized;
                (Mathf.Abs(fn.y) < RockSlope && !RibsGround(verts[a]) ? steep : soft).Add(a);
                (Mathf.Abs(fn.y) < RockSlope && !RibsGround(verts[a]) ? steep : soft).Add(b);
                (Mathf.Abs(fn.y) < RockSlope && !RibsGround(verts[a]) ? steep : soft).Add(c);
            }
            for (int j = 0; j < cells; j++)
                for (int i = 0; i < cells; i++)
                {
                    int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
                    // Alternate the diagonal so the faceting doesn't all lean one way.
                    if (((i + j) & 1) == 0) { Tri(a, c, d); Tri(a, d, b); }
                    else { Tri(a, c, b); Tri(b, c, d); }
                }

            // Skirt: a strip hanging 3 m below each edge (double sided).
            void Skirt(int from, int to)
            {
                int s0 = verts.Count;
                verts.Add(verts[from] + Vector3.down * 3f); normals.Add(normals[from]); uvs.Add(uvs[from]); tints.Add(tints[from]);
                verts.Add(verts[to] + Vector3.down * 3f); normals.Add(normals[to]); uvs.Add(uvs[to]); tints.Add(tints[to]);
                soft.Add(from); soft.Add(to); soft.Add(s0);
                soft.Add(to); soft.Add(s0 + 1); soft.Add(s0);
                soft.Add(from); soft.Add(s0); soft.Add(to);
                soft.Add(to); soft.Add(s0); soft.Add(s0 + 1);
            }
            for (int i = 0; i < cells; i++)
            {
                Skirt(i, i + 1);                               // south edge
                Skirt(cells * n + i, cells * n + i + 1);       // north edge
                Skirt(i * n, (i + 1) * n);                     // west edge
                Skirt(i * n + cells, (i + 1) * n + cells);     // east edge
            }

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, tints);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(soft, 0);
            mesh.SetTriangles(steep, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The ground without the skirt, for the MeshCollider. A skirt is a buried wall along every chunk border: anything
        /// sunk a millimetre into the ground (a sled's runner, a sliding body) would stop dead against it.</summary>
        public static Mesh MakeColliderMesh(Mesh chunk)
        {
            int n = Mathf.RoundToInt(ChunkSize / Step0) + 1, count = n * n;
            var verts = new List<Vector3>();
            chunk.GetVertices(verts);
            verts.RemoveRange(count, verts.Count - count); // the grid comes first, the skirt after it
            var ground = new List<int>((n - 1) * (n - 1) * 6);
            var part = new List<int>();
            for (int s = 0; s < chunk.subMeshCount; s++)
            {
                chunk.GetTriangles(part, s);
                for (int i = 0; i < part.Count; i += 3)
                    if (part[i] < count && part[i + 1] < count && part[i + 2] < count)
                    { ground.Add(part[i]); ground.Add(part[i + 1]); ground.Add(part[i + 2]); }
            }
            var mesh = new Mesh { name = chunk.name + "_Collider", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(ground, 0);
            return mesh;
        }

        // ---------- build ----------

        /// <summary>The visible and walkable land: one object per 96 m chunk, streamed by <see cref="LandStreamer"/>.</summary>
        public static GameObject Build(Transform parent, Material ground, Material rock)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Init();
            var go = new GameObject("Ground");
            go.transform.SetParent(parent, false);
            Streamer = go.AddComponent<LandStreamer>();
            Streamer.Setup(ground, rock);
            Triangles = Streamer.TriangleCount;
            ChunkCount = Streamer.Chunks.Count;
            BuildMs = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency;
            Debug.Log($"[Land] {ChunkCount} chunks, {Triangles} triangles (LOD1), {BuildMs:0} ms, highest point {MaxHeight:0.0} m");
            return go;
        }
    }

    /// <summary>
    /// Keeps each chunk at the right detail: LOD0 (2 m grid) within 220 m of a player, LOD1 (6 m grid) beyond, and a
    /// MeshCollider only on LOD0 chunks within 160 m of a player, or with something on them that needs the ground: a creature,
    /// a body, an item, the sled (a body left in the next region used to drop out of the world). Swaps every 0.5 s.
    /// </summary>
    public sealed class LandStreamer : MonoBehaviour
    {
        public sealed class Chunk
        {
            public int Ix, Iz;
            public Rect Rect;
            public GameObject Go;
            public MeshFilter Filter;
            public MeshCollider Collider;
            public Mesh Lod0, Lod1;
            public int Lod = 1;
            public bool Collides => Collider != null && Collider.enabled;
        }

        public readonly List<Chunk> Chunks = new List<Chunk>();
        public int TriangleCount;
        public int Lod0Count, ColliderCount;
        private float next;
        private bool holdAll; // while the navmesh bakes, every chunk is LOD0 with a collider

        public void Setup(Material ground, Material rock)
        {
            Rect b = Regions.WorldBounds();
            int ix0 = Mathf.FloorToInt(b.xMin / Land.ChunkSize), ix1 = Mathf.CeilToInt(b.xMax / Land.ChunkSize);
            int iz0 = Mathf.FloorToInt(b.yMin / Land.ChunkSize), iz1 = Mathf.CeilToInt(b.yMax / Land.ChunkSize);
            Land.MaxHeight = 0f;
            for (int iz = iz0; iz < iz1; iz++)
                for (int ix = ix0; ix < ix1; ix++)
                {
                    var c = new Chunk { Ix = ix, Iz = iz, Rect = new Rect(ix * Land.ChunkSize, iz * Land.ChunkSize, Land.ChunkSize, Land.ChunkSize) };
                    c.Lod1 = Land.MakeChunkMesh(c.Rect.xMin, c.Rect.yMin, Land.Step1, $"Land_{ix}_{iz}_LOD1");
                    TriangleCount += c.Lod1.triangles.Length / 3;
                    Land.MaxHeight = Mathf.Max(Land.MaxHeight, c.Lod1.bounds.max.y);
                    c.Go = new GameObject($"Chunk_{ix}_{iz}");
                    c.Go.transform.SetParent(transform, false);
                    c.Filter = c.Go.AddComponent<MeshFilter>();
                    c.Filter.sharedMesh = c.Lod1;
                    c.Go.AddComponent<MeshRenderer>().sharedMaterials = new[] { ground, rock };
                    Chunks.Add(c);
                }
        }

        /// <summary>LOD0 colliders on every chunk (the NavMesh is baked from colliders).</summary>
        public void HoldAllForBake(params int[] onlyRegions)
        {
            holdAll = true;
            foreach (Chunk c in Chunks)
            {
                bool inRegion = false;
                foreach (Region r in Regions.All)
                    if (r.Built && (onlyRegions.Length == 0 || System.Array.IndexOf(onlyRegions, r.Id) >= 0) && DistTo(c.Rect, new Vector3(r.Centre.x, 0f, r.Centre.y)) < r.Radius + 10f) inRegion = true;
                if (inRegion) Apply(c, true, true);
            }
            Physics.SyncTransforms();
        }

        public void ReleaseBake()
        {
            holdAll = false;
            Refresh(true);
        }

        private void Update()
        {
            if (holdAll || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            Refresh(false);
        }

        private static float DistTo(Rect r, Vector3 p)
        {
            float dx = Mathf.Max(r.xMin - p.x, 0f, p.x - r.xMax), dz = Mathf.Max(r.yMin - p.z, 0f, p.z - r.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Re-evaluates every chunk. <paramref name="all"/> builds every needed LOD0 mesh now instead of a few per call.</summary>
        public void Refresh(bool all)
        {
            var viewers = new List<Vector3>();
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Transform != null) viewers.Add(t.Transform.position);
            GameManager gm = GameManager.Instance;
            if (HazardPay.Vehicles.Buggy.Instance != null) viewers.Add(HazardPay.Vehicles.Buggy.Instance.transform.position + HazardPay.Vehicles.Buggy.Instance.transform.forward * 25f); // the buggy needs ground ahead of it
            if (viewers.Count == 0 && gm != null && gm.Player != null) viewers.Add(gm.Player.transform.position);
            if (viewers.Count == 0 && Camera.main != null) viewers.Add(Camera.main.transform.position);

            FindLoose();
            int budget = all ? int.MaxValue : 3;
            Lod0Count = ColliderCount = 0;
            foreach (Chunk c in Chunks)
            {
                float d = float.MaxValue;
                foreach (Vector3 v in viewers) d = Mathf.Min(d, DistTo(c.Rect, v));
                bool lod0 = d < Land.Lod0Range;
                bool col = d < Land.ColliderRange;
                if (!col)
                {
                    var grown = new Rect(c.Rect.xMin - 6f, c.Rect.yMin - 6f, c.Rect.width + 12f, c.Rect.height + 12f);
                    foreach (Vector2 p in loose)
                        if (grown.Contains(p)) { lod0 = true; col = true; break; }
                }
                if ((lod0 && c.Lod0 == null) || (col && c.Collider == null))
                {
                    if (budget <= 0) { lod0 = c.Lod == 0; col = c.Collides; }
                    else budget--;
                }
                Apply(c, lod0, col);
                if (c.Lod == 0) Lod0Count++;
                if (c.Collides) ColliderCount++;
            }
            CatchFallen();
        }

        private readonly List<Vector2> loose = new List<Vector2>();

        private static bool IsLoose(Interactable i) => i is Carryable || i is WorldItem || i is DeadBody;

        /// <summary>Where the things are that need ground under them although nobody is near.</summary>
        private void FindLoose()
        {
            loose.Clear();
            foreach (Interactable i in Interactable.All)
                if (i != null && IsLoose(i)) loose.Add(new Vector2(i.transform.position.x, i.transform.position.z));
            foreach (Creature c in Creature.Alive)
                if (c != null && !c.IsDead) loose.Add(new Vector2(c.transform.position.x, c.transform.position.z));
        }

        private const float FellBelow = -4f; // the land is nowhere lower than 0

        /// <summary>The safety net: whatever this machine moves and finds under the land goes back on top of it, the player too.</summary>
        private static void CatchFallen()
        {
            foreach (Interactable i in Interactable.All.ToArray())
            {
                if (i == null || i.transform.position.y > FellBelow || !IsLoose(i) || !i.TryGetComponent(out Rigidbody rb) || rb.isKinematic) continue;
                i.transform.position = rb.position = OnTop(i.transform.position, 0.6f);
                foreach (Rigidbody part in i.GetComponentsInChildren<Rigidbody>())
                    if (!part.isKinematic) part.linearVelocity = part.angularVelocity = Vector3.zero;
                Debug.LogWarning($"[Land] {i.name} had fallen through the ground");
            }
            GameManager gm = GameManager.Instance;
            HazardPay.Player.PlayerRefs me = gm != null ? gm.Player : null;
            if (me == null || me.transform.position.y > FellBelow || !me.TryGetComponent(out CharacterController feet) || !feet.enabled) return;
            feet.enabled = false;
            me.transform.position = OnTop(me.transform.position, 0.2f);
            feet.enabled = true;
            me.Movement.ResetVelocity();
            Debug.LogWarning("[Land] the player had fallen through the ground");
        }

        private static Vector3 OnTop(Vector3 p, float above) => new Vector3(p.x, Land.Height(p.x, p.z) + above, p.z);

        private static void Apply(Chunk c, bool lod0, bool collide)
        {
            if (lod0 && c.Lod0 == null) c.Lod0 = Land.MakeChunkMesh(c.Rect.xMin, c.Rect.yMin, Land.Step0, $"Land_{c.Ix}_{c.Iz}_LOD0");
            int want = lod0 ? 0 : 1;
            if (c.Lod != want) { c.Filter.sharedMesh = lod0 ? c.Lod0 : c.Lod1; c.Lod = want; }
            collide &= lod0;
            if (collide)
            {
                if (c.Collider == null) { c.Collider = c.Go.AddComponent<MeshCollider>(); c.Collider.sharedMesh = Land.MakeColliderMesh(c.Lod0); }
                c.Collider.enabled = true;
            }
            else if (c.Collider != null) c.Collider.enabled = false;
        }
    }
}
