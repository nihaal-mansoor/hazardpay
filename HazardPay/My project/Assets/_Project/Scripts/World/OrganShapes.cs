using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// What organs look like, in the body, on the tray and in a crewmate's hands: one clear shape per rarity, like stones in a
    /// fruit. Commons are flat coloured; rarer ones glow in their rarity colour. Finds are small company goods.
    /// </summary>
    public static class OrganShapes
    {
        private const int Around = 30, Rings = 18;
        private const float Blend = 9f;           // how softly the balls of one shape run together
        private const float DamagedShade = 0.72f;

        private static readonly Color Ruined = new Color(0.34f, 0.29f, 0.27f);
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        private struct Ball { public Vector3 At; public float R; }
        private struct Spike { public Vector3 Dir; public float Long, Sharp; }
        private struct Shape { public Ball[] Balls; public Spike[] Spikes; public Vector3 Stretch; public Color Deep, Light; public float Glow; }

        /// <summary>The colour an organ is drawn in.</summary>
        public static Color Tone(OrganDef def) => def.IsFind || def.Rarity != Rarity.Common ? def.Colour : Slot(def) == 0 ? new Color(0.78f, 0.36f, 0.24f) : new Color(0.88f, 0.55f, 0.56f);

        private static int Slot(OrganDef def) => def.Id != null && def.Id.EndsWith("/1") ? 1 : 0;

        /// <summary>
        /// Builds one, about <paramref name="radius"/> from its middle to its edge, lying flat with its best side up (+y). The caller
        /// may move, turn and scale what it gets back.
        /// </summary>
        public static Transform Build(OrganInstance o, Transform parent, Vector3 at, float radius)
        {
            var root = new GameObject("Organ_" + o.Def.DisplayName).transform;
            root.SetParent(parent, false);
            root.localPosition = at;
            root.localScale = Vector3.one * radius;
            if (o.Def.IsFind) Find(o.Def.Id, root);
            else
            {
                var body = new GameObject("Shape");
                body.transform.SetParent(root, false);
                body.AddComponent<MeshFilter>().sharedMesh = MeshFor(o.Def);
                body.AddComponent<MeshRenderer>();
            }
            Dress(root, o);
            return root;
        }

        /// <summary>Shows its condition: a damaged one is duller, a ruined one is grey and flat.</summary>
        public static void Dress(Transform organ, OrganInstance o)
        {
            if (organ == null || o.Def.IsFind || organ.childCount == 0) return;
            Transform body = organ.GetChild(0);
            bool ruined = o.Condition == OrganCondition.Burst;
            Color tint = ruined ? Ruined : o.Condition == OrganCondition.Nicked ? Color.white * DamagedShade : Color.white;
            tint.a = 1f;
            body.GetComponent<Renderer>().sharedMaterial = MaterialFor(tint, !ruined);
            body.localScale = ruined ? new Vector3(1.08f, 0.55f, 1f) : Vector3.one;
        }

        /// <summary>Clean vertex-coloured material without surface grain, for the organs and the inside of a body.</summary>
        public static Material MaterialFor(Color tint, bool glows = true)
        {
            Color key = tint;
            key.a = glows ? 1f : 0f;
            if (materials.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(Models.VertexMaterial) { name = "OrganClean" };
            m.SetFloat("_DetailStrength", 0f);
            m.SetFloat("_VertexGlow", glows ? 2.2f : 0f);
            m.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, 1f));
            materials[key] = m;
            return m;
        }

        // ---------- the six shapes ----------

        private static Shape ShapeOf(OrganDef def)
        {
            Color c = def.Colour;
            Color light = Color.Lerp(c, Color.white, 0.45f), deep = Color.Lerp(c, Color.black, 0.12f);
            switch (def.Rarity)
            {
                case Rarity.Uncommon: // a clover of small round glands
                    return new Shape
                    {
                        Balls = Circle(5, 0.5f, 0.42f, new Ball { R = 0.46f, At = new Vector3(0f, 0.1f, 0f) }), Stretch = new Vector3(1f, 0.8f, 1f),
                        Deep = deep, Light = light, Glow = 0.1f
                    };
                case Rarity.Rare: // a ringed pearl
                    return new Shape
                    {
                        Balls = Circle(12, 0.72f, 0.24f, new Ball { R = 0.6f, At = new Vector3(0f, 0.12f, 0f) }), Stretch = Vector3.one,
                        Deep = deep, Light = light, Glow = 0.16f
                    };
                case Rarity.Epic: // a star-shaped bulb
                {
                    var spikes = new Spike[5];
                    for (int i = 0; i < 5; i++) spikes[i] = new Spike { Dir = Flat(i / 5f + 0.25f), Long = 0.62f, Sharp = 14f };
                    return new Shape { Balls = new[] { new Ball { R = 0.56f } }, Spikes = spikes, Stretch = new Vector3(1f, 0.85f, 1f), Deep = deep, Light = light, Glow = 0.2f };
                }
                case Rarity.Legendary: // a heart with a small crown
                    return new Shape
                    {
                        Balls = new[] { new Ball { R = 0.52f, At = new Vector3(-0.36f, 0f, 0.24f) }, new Ball { R = 0.52f, At = new Vector3(0.36f, 0f, 0.24f) }, new Ball { R = 0.52f, At = new Vector3(0f, 0f, -0.14f) }, new Ball { R = 0.3f, At = new Vector3(0f, 0f, -0.56f) } },
                        Spikes = new[]
                        {
                            new Spike { Dir = Vector3.back, Long = 0.25f, Sharp = 9f }, new Spike { Dir = Vector3.forward, Long = 0.7f, Sharp = 45f },
                            new Spike { Dir = new Vector3(-0.5f, 0f, 1f).normalized, Long = 0.3f, Sharp = 70f }, new Spike { Dir = new Vector3(0.5f, 0f, 1f).normalized, Long = 0.3f, Sharp = 70f }
                        },
                        Stretch = new Vector3(1.05f, 0.85f, 1.05f), Deep = deep, Light = light, Glow = 0.26f
                    };
                default:
                    if (Slot(def) == 0) // a fat bean
                        return new Shape
                        {
                            Balls = new[] { new Ball { R = 0.62f, At = new Vector3(-0.34f, 0f, 0.05f) }, new Ball { R = 0.46f, At = new Vector3(0.5f, 0f, -0.12f) }, new Ball { R = 0.42f, At = new Vector3(0.12f, 0f, 0.12f) } },
                            Stretch = new Vector3(1.05f, 0.8f, 1f), Deep = Tone(def), Light = new Color(0.95f, 0.62f, 0.4f)
                        };
                    return new Shape // two long lobes
                    {
                        Balls = new[]
                        {
                            new Ball { R = 0.4f, At = new Vector3(-0.38f, 0f, 0.3f) }, new Ball { R = 0.46f, At = new Vector3(-0.46f, 0f, -0.02f) }, new Ball { R = 0.44f, At = new Vector3(-0.42f, 0f, -0.34f) },
                            new Ball { R = 0.4f, At = new Vector3(0.38f, 0f, 0.3f) }, new Ball { R = 0.46f, At = new Vector3(0.46f, 0f, -0.02f) }, new Ball { R = 0.44f, At = new Vector3(0.42f, 0f, -0.34f) }
                        },
                        Stretch = new Vector3(1f, 0.85f, 1.1f), Deep = Tone(def), Light = new Color(0.98f, 0.79f, 0.75f)
                    };
            }
        }

        private static Vector3 Flat(float turn) => new Vector3(Mathf.Cos(turn * Mathf.PI * 2f), 0f, Mathf.Sin(turn * Mathf.PI * 2f));

        private static Ball[] Circle(int n, float wide, float r, Ball middle)
        {
            var all = new Ball[n + 1];
            for (int i = 0; i < n; i++) all[i] = new Ball { At = Flat(i / (float)n + 0.05f) * wide, R = r };
            all[n] = middle;
            return all;
        }

        private static Mesh MeshFor(OrganDef def)
        {
            string key = $"{def.Rarity}{(def.Rarity == Rarity.Common ? Slot(def) : 0)}";
            if (meshes.TryGetValue(key, out Mesh m) && m != null) return m;
            Shape shape = ShapeOf(def);
            var points = new List<Vector3>();
            var colours = new List<Color>();
            var tris = new List<int>();
            for (int k = 0; k <= Rings; k++)
            for (int i = 0; i < Around; i++)
            {
                float a = k / (float)Rings * Mathf.PI, b = i / (float)Around * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                Vector3 p = Vector3.Scale(d * Reach(shape, d), shape.Stretch);
                points.Add(p);
                // Two clear tones: the top catches the light.
                Color c = Color.Lerp(shape.Deep, shape.Light, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.44f, p.y + p.z * 0.12f)));
                c.a = 1f - shape.Glow;
                colours.Add(c);
            }
            for (int k = 0; k < Rings; k++)
            for (int i = 0; i < Around; i++)
            {
                int j = (i + 1) % Around, u = k * Around, v = (k + 1) * Around;
                if (k > 0) { tris.Add(u + i); tris.Add(u + j); tris.Add(v + i); }
                if (k < Rings - 1) { tris.Add(u + j); tris.Add(v + j); tris.Add(v + i); }
            }
            m = new Mesh { name = "Organ" + key };
            m.SetVertices(points);
            m.SetColors(colours);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            // Every point of a pole is the same point: one normal, or it shows as a pinch.
            Vector3[] n = m.normals;
            for (int i = 0; i < Around; i++) { n[i] = Vector3.up; n[Rings * Around + i] = Vector3.down; }
            m.normals = n;
            m.RecalculateBounds();
            meshes[key] = m;
            return m;
        }

        /// <summary>How far the shape reaches from its middle in one direction: its balls run together softly, spikes come on top.</summary>
        private static float Reach(Shape s, Vector3 d)
        {
            float sum = 0f;
            foreach (Ball b in s.Balls)
            {
                float along = Vector3.Dot(d, b.At), under = along * along - b.At.sqrMagnitude + b.R * b.R;
                float r = under > 0f ? along + Mathf.Sqrt(under) : 0.12f;
                sum += Mathf.Exp(Blend * Mathf.Max(0.12f, r));
            }
            float reach = Mathf.Log(sum) / Blend;
            if (s.Spikes != null) foreach (Spike p in s.Spikes) reach += p.Long * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, p.Dir)), p.Sharp);
            return reach;
        }

        // ---------- finds ----------

        private static void Find(string id, Transform t)
        {
            using var clean = PropKit.Use(Surface.Clean);
            Color cream = new Color(0.89f, 0.83f, 0.69f), orange = new Color(0.77f, 0.38f, 0.18f), brass = new Color(0.85f, 0.65f, 0.25f), dark = new Color(0.2f, 0.19f, 0.2f);
            var lying = new Vector3(0f, 0f, 90f);
            switch (id)
            {
                case "find/spare ammo":
                    PropKit.Block(t, Vector3.zero, new Vector3(1.5f, 0.7f, 1f), orange);
                    PropKit.Block(t, new Vector3(0f, 0.36f, 0f), new Vector3(1.3f, 0.06f, 0.4f), cream);
                    for (int i = -1; i <= 1; i++) PropKit.Piece(t, LowPoly.Prism(8), new Vector3(i * 0.4f, 0.4f, 0.55f), new Vector3(0.24f, 0.7f, 0.24f), brass, new Vector3(90f, 0f, 0f));
                    break;
                case "find/flare":
                    PropKit.Piece(t, LowPoly.Prism(10), Vector3.zero, new Vector3(0.5f, 1.9f, 0.5f), new Color(0.75f, 0.2f, 0.15f), lying);
                    PropKit.Piece(t, LowPoly.Prism(10), new Vector3(1.05f, 0f, 0f), new Vector3(0.56f, 0.34f, 0.56f), cream, lying);
                    PropKit.Piece(t, LowPoly.Prism(10), new Vector3(-0.3f, 0f, 0f), new Vector3(0.53f, 0.3f, 0.53f), brass, lying);
                    break;
                case "find/battery":
                    PropKit.Piece(t, LowPoly.Prism(12), Vector3.zero, new Vector3(0.8f, 1.5f, 0.8f), new Color(0.18f, 0.43f, 0.42f), lying);
                    PropKit.Piece(t, LowPoly.Prism(12), new Vector3(0.6f, 0f, 0f), new Vector3(0.84f, 0.34f, 0.84f), brass, lying);
                    PropKit.Piece(t, LowPoly.Prism(8), new Vector3(0.86f, 0f, 0f), new Vector3(0.3f, 0.2f, 0.3f), cream, lying);
                    break;
                case "find/credit chip":
                    PropKit.Piece(t, LowPoly.Prism(12), Vector3.zero, new Vector3(1.6f, 0.26f, 1.6f), brass);
                    PropKit.Piece(t, LowPoly.Prism(12), new Vector3(0f, 0.15f, 0f), new Vector3(1.1f, 0.06f, 1.1f), cream);
                    PropKit.Block(t, new Vector3(0f, 0.2f, 0f), new Vector3(0.55f, 0.06f, 0.16f), orange);
                    break;
                default: // a weapon mod
                    PropKit.Piece(t, LowPoly.Prism(10), Vector3.zero, new Vector3(0.75f, 1.6f, 0.75f), dark, lying);
                    PropKit.Block(t, new Vector3(0f, 0.36f, 0f), new Vector3(1.2f, 0.14f, 0.24f), Organs.RarityColour(Rarity.Epic), default, true);
                    PropKit.Piece(t, LowPoly.Prism(10), new Vector3(0.75f, 0f, 0f), new Vector3(0.84f, 0.2f, 0.84f), brass, lying);
                    break;
            }
        }
    }
}
