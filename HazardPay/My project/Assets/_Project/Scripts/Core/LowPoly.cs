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
