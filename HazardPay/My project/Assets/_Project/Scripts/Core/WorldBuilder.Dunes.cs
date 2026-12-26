using System.Collections.Generic;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// What stands in Glass Dunes (Region 4): a huge glass ring the track runs through, a glass wave frozen as it breaks, clusters
    /// of tall spires, and thin glass reeds. Everything solid is on flat sand, with upright boxes.
    /// </summary>
    public static partial class WorldBuilder
    {
        private const float RingRadius = 22f, RingThick = 1.9f, RingCentre = 2.5f, RingBoxTop = 8f;
        private const float RingGapFrom = 52f, RingGapTo = 66f; // degrees up from the right leg: the piece that fell out
        private const int DuneNeedles = 20, DuneReeds = 240, DuneShards = 50;

        private static void BuildDunesFlora(Transform root, Region region)
        {
            var rng = new System.Random(4000 + region.Id);
            Material deep = GlassMat(new Color(0.30f, 0.58f, 0.74f)), sky = GlassMat(new Color(0.52f, 0.78f, 0.89f)), pale = GlassMat(new Color(0.80f, 0.93f, 0.96f));
            Material tip = pal.Get(new Color(0.86f, 0.97f, 1f), true, 0.5f), reedA = GlassMat(new Color(0.42f, 0.70f, 0.78f)), reedB = GlassMat(new Color(0.86f, 0.95f, 0.94f));
            tip.enableInstancing = true;

            BuildDunesRing(root, deep, pale);
            BuildDunesWave(root, sky, pale);

            Mesh spire = SpireMesh(), point = LowPoly.Limb(6, 0f);
            foreach (Vector2 at in Land.DunesSpires)
            {
                BuildSpireCluster(root, Land.DunesPoint(at.x, at.y), rng, spire, point, deep, sky, tip);
                Reserve(Land.DunesPoint(at.x, at.y), 7f, 7f);
            }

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
            Vector3 arena = Land.DunesPoint(Land.DunesArenaU, Land.DunesArenaV);
            bool InArena(Vector2 p, float margin) => (p - new Vector2(arena.x, arena.z)).magnitude < Land.DunesArena + margin;

            // Lone needles: something to steer by, and to step behind.
            Transform needles = Group("Needles", root);
            int made = 0;
            for (int attempt = 0; attempt < 900 && made < DuneNeedles; attempt++)
            {
                Vector2 p = RandomIn(24f);
                float radius = R(rng, 0.55f, 0.95f), height = R(rng, 4f, 10f);
                if (InArena(p, 4f) || NearReservedArea(p.x, p.y, radius + 3f) || !Spaced(p.x, p.y, 20f)) continue;
                placed.Add(p);
                Spire(needles, new Vector3(p.x, 0f, p.y), R(rng, 0f, 360f), R(rng, -5f, 5f), radius, height, spire, point, rng.NextDouble() < 0.5 ? deep : sky, tip);
                made++;
            }

            // Reeds: visual only, in loose beds on the flats and up the backs of the dunes, never on the arena.
            Transform reeds = Group("Reeds", root);
            Mesh reed = ReedMesh();
            made = 0;
            for (int bed = 0; bed < 160 && made < DuneReeds; bed++)
            {
                Vector2 middle = RandomIn(18f);
                if (InArena(middle, 8f)) continue;
                int count = 4 + rng.Next(6);
                for (int i = 0; i < count && made < DuneReeds; i++)
                {
                    Vector2 p = middle + new Vector2(R(rng, -4f, 4f), R(rng, -4f, 4f));
                    float y = Land.Height(p.x, p.y);
                    if (y > 3f || NearRoad(p.x, p.y, 0.6f)) continue;
                    float s = R(rng, 0.8f, 1.5f);
                    FloraPiece(reeds, "Reed", reed, new Vector3(p.x, y - 0.12f, p.y), new Vector3(s, s * R(rng, 0.9f, 1.4f), s), rng.NextDouble() < 0.6 ? reedA : reedB,
                        new Vector3(0f, R(rng, 0f, 360f), 0f));
                    made++; FloraCount++;
                }
            }

            // Splinters half in the sand: low enough to step over.
            made = 0;
            for (int attempt = 0; attempt < 400 && made < DuneShards; attempt++)
            {
                Vector2 p = RandomIn(16f);
                float y = Land.Height(p.x, p.y), s = R(rng, 0.12f, 0.26f);
                if (y > 4f || InArena(p, 0f) || NearRoad(p.x, p.y, 0.6f)) continue;
                FloraPiece(reeds, "Splinter", point, new Vector3(p.x, y - 0.06f, p.y), new Vector3(s, s * 1.5f, s * 0.7f), rng.NextDouble() < 0.5 ? sky : pale,
                    new Vector3(R(rng, -40f, 40f), R(rng, 0f, 360f), R(rng, -40f, 40f)));
                made++; FloraCount++;
            }
            StaticBatchingUtility.Combine(reeds.gameObject);
        }

        private static Material GlassMat(Color colour)
        {
            Material m = pal.Get(colour, Surface.Clean);
            m.enableInstancing = true;
            return m;
        }

        // ---------- spires ----------

        private static void BuildSpireCluster(Transform root, Vector3 at, System.Random rng, Mesh spire, Mesh point, Material deep, Material sky, Material tip)
        {
            Transform cluster = Group("Spires", root);
            float turn = R(rng, 0f, 360f);
            Spire(cluster, at, turn, R(rng, -2f, 2f), R(rng, 1.9f, 2.3f), R(rng, 19f, 28f), spire, point, deep, tip);
            // The small ones lean against the tall one, so there is no gap to get stuck in.
            int around = 5 + rng.Next(2);
            for (int i = 0; i < around; i++)
            {
                float a = turn + 360f / around * i + R(rng, -8f, 8f), radius = R(rng, 1f, 1.5f), out_ = 2.1f + radius * 0.35f;
                Vector3 foot = at + Quaternion.Euler(0f, a, 0f) * Vector3.forward * out_;
                Spire(cluster, foot, a, R(rng, 3f, 6.5f), radius, R(rng, 6f, 15f), spire, point, i % 2 == 0 ? sky : deep, tip);
            }
        }

        /// <summary>One spire, leaning <paramref name="lean"/> degrees the way it is turned, with an upright box round its foot.</summary>
        private static void Spire(Transform parent, Vector3 at, float yaw, float lean, float radius, float height, Mesh spire, Mesh point, Material body, Material tip)
        {
            var go = new GameObject("Spire");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Transform glass = Group("Glass", go.transform);
            glass.localRotation = Quaternion.Euler(lean, 0f, 0f);
            float shaft = height * 0.8f;
            FloraPiece(glass, "Shaft", spire, new Vector3(0f, -0.6f, 0f), new Vector3(radius, shaft + 0.6f, radius), body);
            FloraPiece(glass, "Tip", point, new Vector3(0f, shaft - 0.02f, 0f), new Vector3(radius * 1.24f, height - shaft, radius * 1.24f), tip);
            var box = go.AddComponent<BoxCollider>();
            float top = Mathf.Max(1.5f, Mathf.Min(shaft, 7f));
            box.size = new Vector3(radius * 1.7f, top, radius * 1.7f);
            box.center = new Vector3(0f, top * 0.5f, 0f);
            FloraCount++;
        }

        /// <summary>A six-sided shaft from y 0 to 1, radius about 1: narrow foot, a belly low down, tapering to 0.62.</summary>
        private static Mesh SpireMesh()
        {
            float[] ys = { 0f, 0.16f, 0.45f, 1f }, rs = { 0.82f, 1f, 0.9f, 0.62f };
            var t = new List<Vector3>();
            for (int r = 0; r + 1 < ys.Length; r++)
                for (int i = 0; i < 6; i++)
                    GlassQuad(t, GlassRim(i, 6, rs[r], ys[r]), GlassRim(i, 6, rs[r + 1], ys[r + 1]), GlassRim(i + 1, 6, rs[r + 1], ys[r + 1]), GlassRim(i + 1, 6, rs[r], ys[r]));
            for (int i = 0; i < 6; i++) GlassTri(t, Vector3.up, GlassRim(i + 1, 6, rs[3], 1f), GlassRim(i, 6, rs[3], 1f));
            return GlassMesh("GlassSpire", t);
        }

        /// <summary>A tuft of seven thin glass blades, a metre or so tall.</summary>
        private static Mesh ReedMesh()
        {
            var parts = new List<CombineInstance>();
            Mesh blade = LowPoly.Limb(3, 0.1f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51.4f + (i % 2) * 20f, lean = 3f + (i % 3) * 5f, h = 0.9f + (i * 5 % 7) * 0.13f, away = i == 0 ? 0f : 0.14f + (i % 3) * 0.07f;
                parts.Add(new CombineInstance
                {
                    mesh = blade,
                    transform = Matrix4x4.TRS(Quaternion.Euler(0f, a, 0f) * Vector3.forward * away, Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(lean, 0f, 0f), new Vector3(0.055f, h, 0.055f))
                });
            }
            var mesh = new Mesh { name = "GlassReed" };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            return mesh;
        }

        // ---------- the Ring ----------

        /// <summary>A glass ring 44 m across, half in the sand, with the track running through it and one piece fallen out.</summary>
        private static void BuildDunesRing(Transform root, Material body, Material band)
        {
            Transform ring = Group("Ring", root);
            ring.SetPositionAndRotation(Land.DunesPoint(0f, 0f), Quaternion.LookRotation(Land.DunesDir(1f, 0f)));
            FloraPiece(ring, "Glass", GlassArc("DunesRing", RingRadius, RingThick, RingGapTo, 360f + RingGapFrom, 44), new Vector3(0f, RingCentre, 0f), Vector3.one, body);
            // A pale edge along the inside, a little narrower and further in.
            FloraPiece(ring, "Edge", GlassArc("DunesRingEdge", RingRadius - RingThick * 0.72f, RingThick * 0.52f, RingGapTo + 1.5f, 360f + RingGapFrom - 1.5f, 44), new Vector3(0f, RingCentre, 0f), Vector3.one, band);
            for (int s = -1; s <= 1; s += 2)
            {
                var foot = new GameObject("Foot");
                foot.transform.SetParent(ring, false);
                foot.transform.localPosition = new Vector3(s * (RingRadius - 0.3f), 0f, 0f);
                var box = foot.AddComponent<BoxCollider>();
                box.size = new Vector3(RingThick * 2f, RingBoxTop, RingThick * 1.7f);
                box.center = new Vector3(0f, RingBoxTop * 0.5f, 0f);
            }
            Reserve(ring.TransformPoint(new Vector3(RingRadius, 0f, 0f)), 4f, 4f);
            Reserve(ring.TransformPoint(new Vector3(-RingRadius, 0f, 0f)), 4f, 4f);

            // The piece that fell out lies under the gap.
            var fallen = new GameObject("FallenPiece");
            fallen.transform.SetParent(ring, false);
            fallen.transform.localPosition = new Vector3(13f, 0f, 9f);
            fallen.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);
            // Its arc is centred on straight up; sunk so that a low hump of glass is left above the sand.
            FloraPiece(fallen.transform, "Glass", GlassArc("DunesRingPiece", RingRadius, RingThick * 0.98f, 83.5f, 96.5f, 4), new Vector3(0f, 0.35f - RingRadius, 0f), Vector3.one, body);
            var lump = fallen.AddComponent<BoxCollider>();
            lump.size = new Vector3(4.8f, 1.9f, RingThick * 1.6f);
            lump.center = new Vector3(0f, 0.95f, 0f);
            Reserve(fallen.transform.position, 4f, 4f);
            FloraCount += 2;
        }

        /// <summary>Part of a ring standing in the x-y plane, six-sided, from one angle to another (degrees from +x, up over +y). Closed at both ends.</summary>
        private static Mesh GlassArc(string name, float radius, float thick, float from, float to, int steps)
        {
            Vector3 At(int step, int side)
            {
                float a = Mathf.Lerp(from, to, step / (float)steps) * Mathf.Deg2Rad, b = (side + 0.5f) / 6f * Mathf.PI * 2f;
                float r = radius + Mathf.Cos(b) * thick;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Sin(b) * thick);
            }
            var t = new List<Vector3>();
            for (int i = 0; i < steps; i++)
                for (int s = 0; s < 6; s++) GlassQuad(t, At(i, s), At(i + 1, s), At(i + 1, s + 1), At(i, s + 1));
            for (int s = 1; s < 5; s++)
            {
                GlassTri(t, At(0, 0), At(0, s), At(0, s + 1));
                GlassTri(t, At(steps, 0), At(steps, s + 1), At(steps, s));
            }
            return GlassMesh(name, t);
        }

        // ---------- the Wave ----------

        // The wave from the side: z towards the way it breaks, y up. Up the back, over the lip, down the hollow front.
        private static readonly Vector2[] duneWave =
        {
            new Vector2(-3.3f, -0.6f), new Vector2(-2.9f, 1.6f), new Vector2(-1.9f, 4.4f), new Vector2(-0.3f, 7.2f), new Vector2(2f, 9.2f), new Vector2(4.6f, 9.9f),
            new Vector2(7f, 9f), new Vector2(8f, 7.4f), new Vector2(6.2f, 8.1f), new Vector2(4.2f, 7.8f), new Vector2(2.5f, 6.2f), new Vector2(1.5f, 3.8f), new Vector2(1.6f, 1.4f), new Vector2(2.3f, -0.6f)
        };
        private const int WaveSteps = 14, WaveLip = 7; // the last profile point that belongs to the back
        private const float WaveLength = 28f;

        /// <summary>A breaking wave of glass, 28 m long.</summary>
        private static void BuildDunesWave(Transform root, Material body, Material foam)
        {
            Transform w = Group("Wave", root);
            Vector3 a = Land.DunesPoint(-36f, -37f), b = Land.DunesPoint(-10f, -40f);
            w.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(Land.DunesDir(0.115f, 1f)));

            float Size(float t) => 0.32f + 0.68f * Mathf.Sin(Mathf.Clamp01(0.08f + t * 0.86f) * Mathf.PI); // highest in the middle, low at both ends
            Vector3 At(int step, int i)
            {
                float t = step / (float)WaveSteps, s = Size(t);
                return new Vector3((t - 0.5f) * WaveLength, duneWave[i].y > 0f ? duneWave[i].y * s : duneWave[i].y, duneWave[i].x * s + Mathf.Sin(t * 5f) * 0.7f);
            }
            var back = new List<Vector3>();
            var front = new List<Vector3>();
            for (int k = 0; k < WaveSteps; k++)
                for (int i = 0; i + 1 < duneWave.Length; i++)
                    GlassQuad(i < WaveLip ? back : front, At(k, i), At(k, i + 1), At(k + 1, i + 1), At(k + 1, i));
            // The ends, cut across from the back to the hollow.
            for (int i = 0; i < WaveLip - 1; i++)
            {
                int j = duneWave.Length - 1 - i;
                GlassQuad(back, At(0, i), At(0, j), At(0, j - 1), At(0, i + 1));
                GlassQuad(back, At(WaveSteps, i), At(WaveSteps, i + 1), At(WaveSteps, j - 1), At(WaveSteps, j));
            }
            FloraPiece(w, "Back", GlassMesh("DunesWaveBack", back), Vector3.zero, Vector3.one, body);
            FloraPiece(w, "Hollow", GlassMesh("DunesWaveHollow", front), Vector3.zero, Vector3.one, foam);

            // Upright boxes along its foot, one against the next. The lip hangs over them without one.
            for (int k = 0; k < WaveSteps; k += 2)
            {
                float t = (k + 1) / (float)WaveSteps, s = Size(t);
                var part = new GameObject("Foot");
                part.transform.SetParent(w, false);
                part.transform.localPosition = new Vector3((t - 0.5f) * WaveLength, 0f, Mathf.Sin(t * 5f) * 0.7f);
                var box = part.AddComponent<BoxCollider>();
                float top = Mathf.Max(1.2f, 4.8f * s);
                box.size = new Vector3(WaveLength / WaveSteps * 2f, top, 4.4f * s);
                box.center = new Vector3(0f, top * 0.5f, -0.6f * s);
                Reserve(part.transform.position, 6f, 6f);
            }
            FloraCount++;
        }

        // ---------- flat-shaded meshes ----------

        private static Vector3 GlassRim(int i, int sides, float radius, float y)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
        }

        private static void GlassTri(List<Vector3> t, Vector3 a, Vector3 b, Vector3 c) { t.Add(a); t.Add(b); t.Add(c); }
        private static void GlassQuad(List<Vector3> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d) { GlassTri(t, a, b, c); GlassTri(t, a, c, d); }

        /// <summary>A mesh from loose triangles, every face with its own normal.</summary>
        private static Mesh GlassMesh(string name, List<Vector3> corners)
        {
            var normals = new Vector3[corners.Count];
            var order = new int[corners.Count];
            for (int i = 0; i < corners.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).normalized;
                normals[i] = normals[i + 1] = normals[i + 2] = n;
                order[i] = i; order[i + 1] = i + 1; order[i + 2] = i + 2;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetTriangles(order, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
