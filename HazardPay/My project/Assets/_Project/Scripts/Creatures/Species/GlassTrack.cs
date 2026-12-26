using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The sand the Sun Eel has melted to glass: a flat, winding strip, hot at first. Every machine builds its own from the points the
    /// host sends. Not part of the creature's object: whoever makes one removes it.
    /// </summary>
    public sealed class GlassTrack
    {
        private sealed class Piece
        {
            public Vector3 A, B;
            public float Born, Height;
            public bool Joined, Laid;
            public readonly Vector3[] Wide = new Vector3[8], Thin = new Vector3[8]; // two four-cornered halves each
        }

        private const float HalfWidth = 0.75f, ShineWidth = 0.16f, Above = 0.07f, HotSeconds = 2.4f;
        private const int Most = 240; // the oldest melts back into the sand
        private static readonly Color Cool = new Color(0.50f, 0.82f, 0.88f), Shine = new Color(0.90f, 0.99f, 1f), Hot = new Color(1f, 0.60f, 0.18f);

        private readonly List<Piece> pieces = new List<Piece>();
        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly List<Vector3> corners = new List<Vector3>();
        private readonly List<int> cool = new List<int>(), shine = new List<int>(), hot = new List<int>();
        private float nextCooling;
        private bool cooling;
        private int laid;

        public GlassTrack()
        {
            root = new GameObject("GlassTrack");
            mesh = new Mesh { name = "GlassTrack" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            WorldPalette pal = WorldPalette.Instance;
            r.sharedMaterials = new[] { pal.Get(Cool, true, 0.18f), pal.Get(Shine, true, 0.5f), pal.Get(Hot, true, 1.6f) };
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        public void Add(Vector3 from, Vector3 to)
        {
            bool joined = pieces.Count > 0 && (pieces[pieces.Count - 1].B - from).sqrMagnitude < 0.01f;
            if (joined) pieces[pieces.Count - 1].Laid = false; // its end turns towards the new piece
            // Where it runs over itself the pieces lie at slightly different heights, so they never flicker.
            pieces.Add(new Piece { A = from, B = to, Born = Time.time, Joined = joined, Height = Above + laid % 9 * 0.006f });
            if (pieces.Count > Most) pieces.RemoveAt(0);
            laid++;
            Rebuild();
        }

        /// <summary>Call it every frame: the glow fades out of the new glass.</summary>
        public void Tick()
        {
            if (!cooling || Time.time < nextCooling) return;
            Rebuild();
        }

        /// <summary>Would a swim from a to b meet glass, leaving out the newest pieces (its own tail)?</summary>
        public bool Meets(Vector3 a, Vector3 b, int leaveOut, float near)
        {
            for (int i = 0; i < pieces.Count - leaveOut; i++)
                if (Apart(a, b, pieces[i].A, pieces[i].B) < near) return true;
            return false;
        }

        /// <summary>There is glass within this distance of a point.</summary>
        public bool Near(Vector3 p, float distance) => Meets(p, p + new Vector3(0.01f, 0f, 0f), 0, distance);

        /// <summary>Breaks the glass round a point.</summary>
        public void Shatter(Vector3 at, float radius)
        {
            int shown = 0;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                Vector3 m = (pieces[i].A + pieces[i].B) * 0.5f;
                if (new Vector2(m.x - at.x, m.z - at.z).sqrMagnitude > radius * radius) continue;
                if (shown++ < 14) Fx.Burst(new Vector3(m.x, Land.Height(m.x, m.z) + 0.2f, m.z), Shine, 5, 5f, 0.12f);
                pieces.RemoveAt(i);
                if (i < pieces.Count) pieces[i].Joined = pieces[i].Laid = false;
                if (i > 0) pieces[i - 1].Laid = false;
            }
            if (shown == 0) return;
            Sfx.PlayAtLocal(Sfx.Crack, at, 1f);
            Rebuild();
        }

        public void Remove()
        {
            Object.Destroy(root);
            Object.Destroy(mesh);
        }

        // ---------- the mesh ----------

        private void Rebuild()
        {
            nextCooling = Time.time + 0.3f;
            cooling = false;
            corners.Clear();
            cool.Clear();
            shine.Clear();
            hot.Clear();
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece p = pieces[i];
                bool isHot = Time.time - p.Born < HotSeconds;
                cooling |= isHot;
                if (!p.Laid) LayDown(i);
                Strips(isHot ? hot : cool, p.Wide);
                if (!isHot) Strips(shine, p.Thin);
            }
            mesh.Clear();
            mesh.SetVertices(corners);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(cool, 0);
            mesh.SetTriangles(shine, 1);
            mesh.SetTriangles(hot, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static Vector3 Across(Vector3 a, Vector3 b) => Vector3.Cross(Vector3.up, new Vector3(b.x - a.x, 0f, b.z - a.z)).normalized;

        /// <summary>Works out a piece's corners on the sand. Only when it or its neighbour changes: asking for the height that often is slow.</summary>
        private void LayDown(int i)
        {
            Piece p = pieces[i];
            Vector3 own = Across(p.A, p.B), middle = (p.A + p.B) * 0.5f;
            Vector3 first = p.Joined && i > 0 ? (own + Across(pieces[i - 1].A, pieces[i - 1].B)).normalized : own;
            Vector3 last = i + 1 < pieces.Count && pieces[i + 1].Joined ? (own + Across(pieces[i + 1].A, pieces[i + 1].B)).normalized : own;
            Half(p.Wide, 0, p.A, middle, first, own, HalfWidth, p.Height);
            Half(p.Wide, 4, middle, p.B, own, last, HalfWidth, p.Height);
            Half(p.Thin, 0, p.A, middle, first, own, ShineWidth, p.Height + 0.06f);
            Half(p.Thin, 4, middle, p.B, own, last, ShineWidth, p.Height + 0.06f);
            p.Laid = true;
        }

        private static void Half(Vector3[] into, int at, Vector3 a, Vector3 b, Vector3 acrossA, Vector3 acrossB, float half, float height)
        {
            into[at] = Lay(a - acrossA * half, height);
            into[at + 1] = Lay(b - acrossB * half, height);
            into[at + 2] = Lay(b + acrossB * half, height);
            into[at + 3] = Lay(a + acrossA * half, height);
        }

        private void Strips(List<int> into, Vector3[] from)
        {
            int v = corners.Count;
            corners.AddRange(from);
            for (int q = v; q < v + 8; q += 4)
            {
                into.Add(q); into.Add(q + 1); into.Add(q + 2);
                into.Add(q); into.Add(q + 2); into.Add(q + 3);
            }
        }

        private static Vector3 Lay(Vector3 p, float height) => new Vector3(p.x, Land.Height(p.x, p.z) + height, p.z);

        /// <summary>The shortest flat distance between two short lines.</summary>
        private static float Apart(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float mx = (a.x + b.x - c.x - d.x) * 0.5f, mz = (a.z + b.z - c.z - d.z) * 0.5f;
            if (mx * mx + mz * mz > 144f) return 99f; // most of them, cheaply
            var p = new Vector2(a.x, a.z);
            var q = new Vector2(b.x, b.z);
            var r = new Vector2(c.x, c.z);
            var s = new Vector2(d.x, d.z);
            Vector2 u = q - p, w = s - r, o = r - p;
            float cross = u.x * w.y - u.y * w.x;
            if (Mathf.Abs(cross) > 1e-5f)
            {
                float t = (o.x * w.y - o.y * w.x) / cross, k = (o.x * u.y - o.y * u.x) / cross;
                if (t >= 0f && t <= 1f && k >= 0f && k <= 1f) return 0f;
            }
            return Mathf.Min(Mathf.Min(To(p, r, s), To(q, r, s)), Mathf.Min(To(r, p, q), To(s, p, q)));
        }

        private static float To(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (a + ab * t - p).magnitude;
        }
    }
}
