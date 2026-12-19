using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Generates flat-shaded low-poly meshes in code (no modelling tool needed): prisms (barrels, pipes,
    /// tires, poles) and rocks. Every face gets its own vertices, so lighting is faceted and the toon
    /// shader and ink outlines pick up each edge.
    /// </summary>
    public static class LowPoly
    {
        private static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        /// <summary>An upright prism: radius 0.5, height 1, centred on the origin. sides = 6 to 12 for low-poly.</summary>
        public static Mesh Prism(int sides)
        {
            string key = "prism" + sides;
            if (cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var b = new Builder();
            float half = 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                Vector3 up = Vector3.up * half, down = Vector3.down * half;
                b.Quad(p0 + down, p0 + up, p1 + up, p1 + down);   // side
                b.Tri(up, p1 + up, p0 + up);                        // top cap
                b.Tri(down, p0 + down, p1 + down);                  // bottom cap
            }
            return cache[key] = b.Build(key);
        }

        /// <summary>A lumpy rock about 1 unit across, with a flat bottom. Same seed = same rock.</summary>
        public static Mesh Rock(int seed)
        {
            string key = "rock" + seed;
            if (cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var rng = new System.Random(seed);
            // Start from an octahedron-ish ring shape: a top, a bottom ring and a middle ring.
            int ring = 7;
            var top = new Vector3(0f, 0.5f + (float)rng.NextDouble() * 0.15f, 0f);
            var mid = new Vector3[ring];
            var low = new Vector3[ring];
            for (int i = 0; i < ring; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.4f) / ring * Mathf.PI * 2f;
                float r = 0.45f + (float)rng.NextDouble() * 0.15f;
                mid[i] = new Vector3(Mathf.Cos(a) * r, 0.05f + (float)rng.NextDouble() * 0.2f, Mathf.Sin(a) * r);
                float a2 = a + 0.3f;
                float r2 = 0.5f + (float)rng.NextDouble() * 0.12f;
                low[i] = new Vector3(Mathf.Cos(a2) * r2, -0.5f, Mathf.Sin(a2) * r2); // flat bottom, widest at the base
            }

            var b = new Builder();
            var bottom = new Vector3(0f, -0.5f, 0f);
            for (int i = 0; i < ring; i++)
            {
                int j = (i + 1) % ring;
                b.Tri(top, mid[j], mid[i]);
                b.Quad(low[i], mid[i], mid[j], low[j]);
                b.Tri(bottom, low[i], low[j]);
            }
            return cache[key] = b.Build(key);
        }

        /// <summary>
        /// A faceted ball, radius 0.5, centred. Scale it into ellipsoids for bodies, heads, sacs.
        /// jitter > 0 pushes vertices in and out (same seed = same shape) for organic lumps.
        /// </summary>
        public static Mesh Blob(int sides = 8, int rings = 5, float jitter = 0f, int seed = 0)
        {
            string key = $"blob{sides}_{rings}_{jitter}_{seed}";
            if (cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var rng = new System.Random(seed);
            var grid = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings * Mathf.PI;
                for (int s = 0; s < sides; s++)
                {
                    float u = (s + (r % 2) * 0.5f) / sides * Mathf.PI * 2f;
                    float k = 0.5f * (1f + (r == 0 || r == rings ? 0f : ((float)rng.NextDouble() - 0.5f) * 2f * jitter));
                    grid[r, s] = new Vector3(Mathf.Sin(v) * Mathf.Cos(u) * k, Mathf.Cos(v) * 0.5f, Mathf.Sin(v) * Mathf.Sin(u) * k);
                }
            }
            var b = new Builder();
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                Vector3 a = grid[r, s], c = grid[r, s1], d = grid[r + 1, s], e = grid[r + 1, s1];
                if (r == 0) b.Tri(a, e, d);
                else if (r == rings - 1) b.Tri(a, c, d);
                else b.Quad(a, c, e, d);
            }
            return cache[key] = b.Build(key);
        }

        /// <summary>A half ball with a flat bottom: radius 0.5, from y = 0 up to y = 0.5. Shells, mounds, helmets.</summary>
        public static Mesh Dome(int sides = 8, int rings = 3)
        {
            string key = $"dome{sides}_{rings}";
            if (cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var b = new Builder();
            Vector3 P(int r, int s)
            {
                float v = r / (float)rings * Mathf.PI * 0.5f;
                float u = (s + (r % 2) * 0.5f) / sides * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(v) * Mathf.Cos(u) * 0.5f, Mathf.Sin(v) * 0.5f, Mathf.Cos(v) * Mathf.Sin(u) * 0.5f);
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int s1 = (s + 1) % sides;
                if (r == rings - 1) b.Tri(P(r, s), P(r + 1, s), P(r, s1));
                else b.Quad(P(r, s), P(r + 1, s), P(r + 1, s1), P(r, s1));
            }
            for (int s = 0; s < sides; s++) b.Tri(Vector3.zero, P(0, s), P(0, (s + 1) % sides)); // bottom
            return cache[key] = b.Build(key);
        }

        /// <summary>
        /// A tapered prism from y = 0 (radius 0.5) to y = 1 (radius 0.5 * topRatio). Pivot at the base,
        /// so it can be pointed at a target and stretched: legs, claws, horns, tails. topRatio 0 = a cone.
        /// </summary>
        public static Mesh Limb(int sides = 6, float topRatio = 0.6f)
        {
            string key = $"limb{sides}_{topRatio}";
            if (cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var b = new Builder();
            Vector3 top = Vector3.up, bottom = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 0.5f;
                var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 0.5f;
                Vector3 t0 = top + d0 * topRatio, t1 = top + d1 * topRatio;
                if (topRatio > 0.001f)
                {
                    b.Quad(d0, t0, t1, d1);
                    b.Tri(top, t1, t0);
                }
                else b.Tri(d0, top, d1);
                b.Tri(bottom, d0, d1);
            }
            return cache[key] = b.Build(key);
        }

        /// <summary>
        /// A flat plate from a convex outline drawn in the side view (x = forward/z, y = up), listed clockwise,
        /// extruded 1 unit across (x from -0.5 to 0.5; scale x for thickness). Knife blades, fins, signs.
        /// </summary>
        public static Mesh Plate(string name, Vector2[] outline)
        {
            string key = "plate_" + name;
            if (cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            Vector2 c = Vector2.zero;
            foreach (Vector2 p in outline) c += p;
            c /= outline.Length;
            Vector3 F(Vector2 p, float x) => new Vector3(x, p.y, p.x);
            var b = new Builder();
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 p0 = outline[i], p1 = outline[(i + 1) % outline.Length];
                b.Tri(F(c, 0.5f), F(p0, 0.5f), F(p1, 0.5f));      // right face
                b.Tri(F(c, -0.5f), F(p1, -0.5f), F(p0, -0.5f));   // left face
                b.Quad(F(p0, 0.5f), F(p0, -0.5f), F(p1, -0.5f), F(p1, 0.5f)); // edge
            }
            return cache[key] = b.Build(key);
        }

        /// <summary>Collects triangles with their own vertices and face normals.</summary>
        private class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
