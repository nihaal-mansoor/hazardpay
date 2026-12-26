using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The look and the walkable form of a small Bloomfen island, shared by the islets that stand there and the Old Island's back.
    /// All heights are the boss's own when it stands (metres above its feet); an islet is the same shape lying down.
    /// </summary>
    public static class OldIslandShape
    {
        public const float Radius = 3.5f;
        /// <summary>How far the shape is lowered so that its edge meets the ground and you can walk up.</summary>
        public const float LieLift = -1.45f;
        public const int Flowers = 4;
        public const float FlowerOut = 1.75f;

        // The walkable side: distance from the middle and height. Never steeper than 39 degrees.
        private static readonly Vector2[] profile =
        {
            new Vector2(3.5f, 1.4f), new Vector2(2.7f, 2.02f), new Vector2(1.75f, 2.5f), new Vector2(0.85f, 2.8f), new Vector2(0f, 2.92f)
        };
        private static readonly Vector2[] below = { new Vector2(0f, 0.95f), new Vector2(2.3f, 1f), new Vector2(3.5f, 1.4f) };
        private const int Sides = 14;

        private static readonly Color Moss = new Color(0.62f, 0.62f, 0.34f), Mud = new Color(0.38f, 0.31f, 0.36f), Reed = new Color(0.34f, 0.56f, 0.44f);
        private static readonly Color Stem = new Color(0.27f, 0.45f, 0.38f), Heart = new Color(0.97f, 0.85f, 0.45f), RootSkin = new Color(0.60f, 0.42f, 0.46f);
        private static readonly Color[] petals = { new Color(0.92f, 0.52f, 0.55f), new Color(0.52f, 0.40f, 0.76f), new Color(0.74f, 0.85f, 0.95f), new Color(0.95f, 0.70f, 0.52f) };

        private static Mesh cap, skirt, solid, crown;

        /// <summary>The height of the surface this far from the middle.</summary>
        public static float Top(float distance)
        {
            for (int i = 0; i < profile.Length - 1; i++)
                if (distance >= profile[i + 1].x)
                    return Mathf.Lerp(profile[i + 1].y, profile[i].y, Mathf.InverseLerp(profile[i + 1].x, profile[i].x, distance));
            return profile[profile.Length - 1].y;
        }

        /// <summary>The foot of flower <paramref name="i"/>, on the surface.</summary>
        public static Vector3 FlowerFoot(int i)
        {
            float a = (38f + i * 90f + (i % 2) * 14f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * FlowerOut, Top(FlowerOut), Mathf.Cos(a) * FlowerOut);
        }

        /// <summary>Builds everything you see. <paramref name="flowers"/> (may be null) gets one joint per flower, to bend it.</summary>
        public static void Build(Transform parent, List<Transform> flowers)
        {
            PropKit.Piece(parent, Cap(), Vector3.zero, Vector3.one, Moss);
            PropKit.Piece(parent, Skirt(), Vector3.zero, Vector3.one, Mud);
            for (int i = 0; i < Flowers; i++)
            {
                Vector3 foot = FlowerFoot(i);
                PropKit.Piece(parent, LowPoly.Blob(7, 4), foot, new Vector3(0.62f, 0.5f, 0.62f), RootSkin, new Vector3(0f, i * 50f, 0f));
                var joint = new GameObject("Flower").transform;
                joint.SetParent(parent, false);
                joint.localPosition = foot;
                joint.localRotation = Quaternion.LookRotation(new Vector3(foot.x, 0f, foot.z)) * Quaternion.Euler(10f, 0f, 0f);
                float height = 1.7f + (i % 3) * 0.35f;
                PropKit.Piece(joint, LowPoly.Limb(6, 0.6f), Vector3.zero, new Vector3(0.24f, height, 0.24f), Stem);
                var tilt = new Vector3(24f, 0f, 0f);
                PropKit.Piece(joint, Crown(), new Vector3(0f, height, 0f), Vector3.one * 1.5f, petals[i], tilt);
                PropKit.Piece(joint, LowPoly.Blob(7, 4), new Vector3(0f, height + 0.16f, 0.07f), Vector3.one * 0.62f, Heart);
                flowers?.Add(joint);
            }
            Mesh reed = WorldBuilder.FenReedMesh();
            for (int i = 0; i < 6; i++)
            {
                float a = (i * 60f + 8f) * Mathf.Deg2Rad, d = 2.5f + (i % 2) * 0.45f;
                PropKit.Piece(parent, reed, new Vector3(Mathf.Sin(a) * d, Top(d) - 0.05f, Mathf.Cos(a) * d), new Vector3(1.8f, 1.7f, 1.8f), Reed, new Vector3(0f, i * 47f, 0f));
            }
        }

        /// <summary>The surface you stand on. Convex, so nobody can catch on it.</summary>
        public static MeshCollider AddCollider(Transform parent)
        {
            var go = new GameObject("IslandGround");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<MeshCollider>();
            c.sharedMesh = Solid();
            c.convex = true;
            return c;
        }

        /// <summary>Five petals in one mesh, 1 m across or so, facing up.</summary>
        public static Mesh Crown()
        {
            if (crown != null) return crown;
            Mesh petal = LowPoly.Blob(6, 3, 0.05f, 9);
            var parts = new CombineInstance[5];
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f;
                parts[i].mesh = petal;
                parts[i].transform = Matrix4x4.TRS(new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0.05f * (i % 2), Mathf.Sin(a * Mathf.Deg2Rad)) * 0.34f,
                    Quaternion.Euler(0f, -a, 0f) * Quaternion.Euler(0f, 0f, 14f), new Vector3(0.62f, 0.15f, 0.42f));
            }
            crown = new Mesh { name = "PetalCrown" };
            crown.CombineMeshes(parts, true, true);
            return crown;
        }

        private static Mesh Cap() => cap != null ? cap : cap = Lathe("IslandCap", profile, false);
        private static Mesh Skirt() => skirt != null ? skirt : skirt = Lathe("IslandSkirt", below, true);

        private static Mesh Solid()
        {
            if (solid != null) return solid;
            var all = new Vector2[profile.Length + 1];
            all[0] = below[0];
            all[1] = below[1];
            for (int i = 0; i < profile.Length - 1; i++) all[i + 2] = profile[i];
            var points = new List<Vector3>();
            foreach (Vector2 p in all)
                for (int s = 0; s < (p.x < 0.01f ? 1 : Sides); s++) points.Add(At(p, s));
            points.Add(At(profile[profile.Length - 1], 0));
            // Any closed set of triangles does: a convex collider is made from the points.
            var tris = new List<int>();
            for (int i = 0; i + 2 < points.Count; i++) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
            solid = new Mesh { name = "IslandGround" };
            solid.SetVertices(points);
            solid.SetTriangles(tris, 0);
            solid.RecalculateBounds();
            return solid;
        }

        private static Vector3 At(Vector2 p, int side)
        {
            float a = side % Sides * Mathf.PI * 2f / Sides;
            return new Vector3(Mathf.Sin(a) * p.x, p.y, Mathf.Cos(a) * p.x);
        }

        /// <summary>Turns an outline (from the edge up to the middle, or from the middle out to the edge) into flat-shaded faces.</summary>
        private static Mesh Lathe(string name, Vector2[] outline, bool fromMiddle)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-8f) return;
                n.Normalize();
                // The faces of the cap look up, those of the skirt down.
                if (n.y > 0f == fromMiddle) { (b, c) = (c, b); n = -n; }
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            for (int r = 0; r < outline.Length - 1; r++)
                for (int s = 0; s < Sides; s++)
                {
                    Vector3 a = At(outline[r], s), b = At(outline[r], s + 1), c = At(outline[r + 1], s), d = At(outline[r + 1], s + 1);
                    Tri(a, b, d);
                    Tri(a, d, c);
                }
            var m = new Mesh { name = name };
            m.SetVertices(points);
            m.SetNormals(normals);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
