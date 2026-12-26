using System;
using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HazardPay.Creatures
{
    /// <summary>
    /// A long body as one tapering, eight-sided tube that is bent anew every frame, along the way it came or along any curve.
    /// Used by the eels of Glass Dunes, and for the ridge of sand they push up. Fins, a head and soft spots ride on it.
    /// </summary>
    public class EelBody : MonoBehaviour
    {
        public const int Sides = 8;

        private struct Rider { public Transform T; public float At, Angle, Out; }
        private struct Section { public CapsuleCollider Col; public float From, To; }

        private Mesh mesh;
        private float[] radius;
        private float flat;
        private Vector3[] centre, ahead, right, vertices, normals;
        private readonly List<Rider> riders = new List<Rider>();
        private readonly List<Section> sections = new List<Section>();

        public MeshRenderer Skin { get; private set; }
        public int Rings => centre.Length;

        /// <summary>
        /// <paramref name="thick"/>: the radius at 0 (head) to 1 (tail). <paramref name="flatness"/>: height over width.
        /// <paramref name="paint"/>: which material a face gets, from its side (0 to 7, 0 to 3 are the back) and place along the body.
        /// </summary>
        public static EelBody Make(Transform parent, string name, int rings, Func<float, float> thick, float flatness, Func<int, float, int> paint, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<EelBody>();
            b.flat = flatness;
            b.radius = new float[rings];
            for (int i = 0; i < rings; i++) b.radius[i] = thick(i / (rings - 1f));
            b.centre = new Vector3[rings];
            b.ahead = new Vector3[rings];
            b.right = new Vector3[rings];
            int faces = (rings - 1) * Sides;
            b.vertices = new Vector3[faces * 4];
            b.normals = new Vector3[faces * 4];

            var order = new List<int>[materials.Length];
            for (int m = 0; m < order.Length; m++) order[m] = new List<int>();
            for (int i = 0; i < rings - 1; i++)
                for (int s = 0; s < Sides; s++)
                {
                    int v = (i * Sides + s) * 4;
                    order[paint(s, (i + 0.5f) / (rings - 1f))].AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
                }
            b.mesh = new Mesh { name = name };
            b.mesh.MarkDynamic();
            b.mesh.SetVertices(b.vertices);
            b.mesh.subMeshCount = materials.Length;
            for (int m = 0; m < materials.Length; m++) b.mesh.SetTriangles(order[m], m);
            go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
            b.Skin = go.AddComponent<MeshRenderer>();
            b.Skin.sharedMaterials = materials;
            return b;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        /// <summary>Hangs something on the body: <paramref name="angle"/> 0 is the back, 90 its right side; <paramref name="out_"/> 1 is on the skin.</summary>
        public void Ride(Transform t, float at, float angle, float out_)
        {
            t.SetParent(transform, false);
            riders.Add(new Rider { T = t, At = at, Angle = angle, Out = out_ });
        }

        /// <summary>Colliders for shots along the body. They stay on under the sand, where nothing reaches them: a collider that is switched
        /// off forgets what it was told to ignore.</summary>
        public void AddColliders(int count, Transform parent)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("BodyPart");
                go.transform.SetParent(parent, false);
                var c = go.AddComponent<CapsuleCollider>();
                c.direction = 2;
                c.radius = 0.1f;
                c.height = 0.2f;
                go.transform.position = parent.position + Vector3.down * 6f;
                sections.Add(new Section { Col = c, From = i / (float)count, To = (i + 1f) / count });
            }
        }

        public void Show(bool on)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
        }

        public Vector3 Middle(float at) => Vector3.Lerp(centre[Floor(at, out float f)], centre[Mathf.Min(Rings - 1, Floor(at, out _) + 1)], f);

        private int Floor(float at, out float rest)
        {
            float x = Mathf.Clamp01(at) * (Rings - 1);
            int i = Mathf.Min(Rings - 2, Mathf.FloorToInt(x));
            rest = x - i;
            return i;
        }

        /// <summary>Bends the body: <paramref name="at"/> gives the world position of its middle line from 0 (head) to 1 (tail); <paramref name="side"/> is roughly its right.</summary>
        public void Bend(Func<float, Vector3> at, Vector3 side)
        {
            int n = Rings;
            for (int i = 0; i < n; i++) centre[i] = at(i / (n - 1f));
            for (int i = 0; i < n; i++)
            {
                Vector3 d = centre[Mathf.Max(0, i - 1)] - centre[Mathf.Min(n - 1, i + 1)];
                ahead[i] = d.sqrMagnitude > 1e-8f ? d.normalized : i > 0 ? ahead[i - 1] : transform.forward;
                // Its right side is carried on from ring to ring, so the body never twists, whichever way it points.
                Vector3 r = Vector3.ProjectOnPlane(i == 0 ? side : right[i - 1], ahead[i]);
                if (r.sqrMagnitude < 1e-5f) r = Vector3.ProjectOnPlane(Mathf.Abs(ahead[i].x) < 0.9f ? Vector3.right : Vector3.forward, ahead[i]);
                right[i] = r.normalized;
            }

            Matrix4x4 toLocal = transform.worldToLocalMatrix;
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < Sides; s++)
                {
                    int v = (i * Sides + s) * 4;
                    Vector3 a = toLocal.MultiplyPoint3x4(Skinned(i, s)), b = toLocal.MultiplyPoint3x4(Skinned(i + 1, s));
                    Vector3 c = toLocal.MultiplyPoint3x4(Skinned(i + 1, s + 1)), d = toLocal.MultiplyPoint3x4(Skinned(i, s + 1));
                    vertices[v] = a; vertices[v + 1] = b; vertices[v + 2] = c; vertices[v + 3] = d;
                    Vector3 face = Vector3.Cross(c - a, d - b).normalized;
                    normals[v] = normals[v + 1] = normals[v + 2] = normals[v + 3] = face;
                }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();

            foreach (Rider r in riders)
            {
                if (r.T == null) continue;
                int i = Floor(r.At, out float f);
                Vector3 forward = Vector3.Slerp(ahead[i], ahead[i + 1], f), across = Vector3.Slerp(right[i], right[i + 1], f);
                Vector3 up = Vector3.Cross(forward, across), outward = Quaternion.AngleAxis(-r.Angle, forward) * up;
                float thick = Mathf.Lerp(radius[i], radius[i + 1], f) * Mathf.Lerp(flat, 1f, Mathf.Abs(Mathf.Sin(r.Angle * Mathf.Deg2Rad)));
                r.T.SetPositionAndRotation(Vector3.Lerp(centre[i], centre[i + 1], f) + outward * (thick * r.Out), Quaternion.LookRotation(forward, outward));
            }

            foreach (Section s in sections)
            {
                if (s.Col == null) continue;
                Vector3 a = Middle(s.From), b = Middle(s.To), m = Middle((s.From + s.To) * 0.5f);
                float r = radius[Floor((s.From + s.To) * 0.5f, out _)];
                if ((a - b).sqrMagnitude < 0.0001f) continue;
                s.Col.transform.SetPositionAndRotation(Vector3.Lerp((a + b) * 0.5f, m, 0.5f), Quaternion.LookRotation(a - b));
                s.Col.radius = r;
                s.Col.height = (a - b).magnitude + r;
            }
        }

        private Vector3 Skinned(int ring, int side)
        {
            float a = side / (float)Sides * Mathf.PI * 2f;
            return centre[ring] + (right[ring] * Mathf.Cos(a) + Vector3.Cross(ahead[ring], right[ring]) * (Mathf.Sin(a) * flat)) * radius[ring];
        }

        /// <summary>Dead: every colour but the first goes as dull as the creature makes that one.</summary>
        public void Dull(bool gilded)
        {
            Material[] all = Skin.sharedMaterials;
            for (int i = 1; i < all.Length; i++)
            {
                Color c = all[i].HasProperty("_BaseColor") ? all[i].GetColor("_BaseColor") : all[i].color;
                all[i] = WorldPalette.Instance.Get(c * (gilded ? 0.85f : 0.6f), Surface.Organic);
            }
            Skin.sharedMaterials = all;
        }
    }

    /// <summary>The way something came, as points a little apart, so a long body can follow its head.</summary>
    public sealed class EelPath
    {
        private const float Step = 0.2f;
        private readonly float keep;
        private readonly List<Vector3> points = new List<Vector3>(); // oldest first
        private Vector3 head;

        public EelPath(float length) => keep = length + 1f;

        /// <summary>Starts again with a straight body behind this point.</summary>
        public void Reset(Vector3 at, Vector3 forward)
        {
            points.Clear();
            for (float d = keep; d > 0f; d -= Step * 2f) points.Add(at - forward * d);
            head = at;
        }

        public void Add(Vector3 at, Vector3 forward)
        {
            if (points.Count == 0 || (at - head).sqrMagnitude > 16f) { Reset(at, forward); return; } // it was put somewhere else
            head = at;
            Vector3 last = points[points.Count - 1];
            if ((at - last).sqrMagnitude < Step * Step) return;
            points.Add(at);
            int most = Mathf.CeilToInt(keep / Step) + 4;
            if (points.Count > most) points.RemoveRange(0, points.Count - most);
        }

        /// <summary>The point this far behind the head.</summary>
        public Vector3 At(float metres)
        {
            Vector3 from = head;
            for (int i = points.Count - 1; i >= 0; i--)
            {
                Vector3 to = points[i];
                float d = Vector3.Distance(from, to);
                if (d >= metres && d > 0.0001f) return Vector3.Lerp(from, to, metres / d);
                metres -= d;
                from = to;
            }
            return from;
        }
    }

    /// <summary>
    /// The ridge of raised sand over something that swims below, with a few fins that glint. Not part of the creature's object;
    /// whoever makes one removes it (<see cref="Remove"/>).
    /// </summary>
    public sealed class SandRidge
    {
        private static readonly Color Sand = new Color(0.72f, 0.85f, 0.91f), Dust = new Color(0.86f, 0.93f, 0.96f, 0.55f);

        private readonly EelBody body;
        private readonly Transform[] fins;
        private readonly EelPath path;
        private readonly float length, height, finHeight;
        private float raised, nextDust;

        public SandRidge(string name, float length, float width, float height, float finHeight, params Color[] finColours)
        {
            this.length = length;
            this.height = height;
            this.finHeight = finHeight;
            path = new EelPath(length);
            Material sand = WorldPalette.Instance.Get(Sand, Surface.Ground);
            body = EelBody.Make(null, name, 12, t => width * Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(t * 7f, (1f - t) * 1.25f) + 0.002f)), height / width, (s, t) => 0, sand);
            body.Skin.shadowCastingMode = ShadowCastingMode.On;
            Mesh blade = LowPoly.Plate("eelfin", new[] { new Vector2(0.35f, -0.4f), new Vector2(-0.55f, -0.4f), new Vector2(-0.5f, 0.85f), new Vector2(-0.2f, 0.7f) });
            fins = new Transform[finColours.Length];
            for (int i = 0; i < fins.Length; i++)
            {
                GameObject fin = World.PropKit.Piece(null, blade, Vector3.zero, new Vector3(0.05f, 1f, 1f) * finHeight, finColours[i], default, true);
                fin.name = "RidgeFin";
                fins[i] = new GameObject("Fin").transform;
                fin.transform.SetParent(fins[i], false);
                body.Ride(fins[i], 0.16f + i * 0.17f, 0f, 1f);
            }
            body.Show(false);
        }

        /// <summary><paramref name="want"/>: 0 nothing to see, 1 its full height. Call it every frame.</summary>
        public void Tick(Vector3 at, Vector3 forward, float want, bool dusty, float dt)
        {
            path.Add(at, forward);
            raised = Mathf.MoveTowards(raised, want, dt * 2.5f);
            bool on = raised > 0.02f;
            body.Show(on);
            if (!on) return;
            float sunk = height * (1f - raised) + 0.06f;
            body.Bend(t =>
            {
                Vector3 p = path.At(t * length);
                return new Vector3(p.x, Land.Height(p.x, p.z) - sunk, p.z);
            }, Vector3.Cross(Vector3.up, forward));
            for (int i = 0; i < fins.Length; i++)
                fins[i].GetChild(0).localPosition = Vector3.up * ((0.35f * raised - 0.75f * (1f - raised) + Mathf.Sin(Time.time * 5f - i * 1.3f) * 0.12f) * finHeight);
            if (!dusty || Time.time < nextDust) return;
            nextDust = Time.time + 0.12f;
            Vector3 puff = body.Middle(0.1f + UnityEngine.Random.value * 0.4f);
            Particles.Burst(Puff.Dust, new Vector3(puff.x, Land.Height(puff.x, puff.z) + height * raised, puff.z), Vector3.up, 2, Dust, 0.8f);
        }

        /// <summary>It came up or was put somewhere else: the ridge starts again.</summary>
        public void Restart(Vector3 at, Vector3 forward)
        {
            path.Reset(at, forward);
            raised = 0f;
        }

        public void Remove()
        {
            if (body != null) Object.Destroy(body.gameObject);
        }
    }

    /// <summary>The glowing disc and the swelling ground where something is about to come up. Whoever makes one removes it.</summary>
    public sealed class SandMark
    {
        private readonly GameObject root;
        private readonly Transform disc, swell;
        private readonly float radius, bulge;

        public SandMark(Vector3 at, float radius, float bulge, Color colour)
        {
            this.radius = radius;
            this.bulge = bulge;
            float y = Land.Height(at.x, at.z);
            const float e = 0.6f;
            Vector3 up = new Vector3(Land.Height(at.x - e, at.z) - Land.Height(at.x + e, at.z), 2f * e, Land.Height(at.x, at.z - e) - Land.Height(at.x, at.z + e)).normalized;
            root = new GameObject("SandMark");
            root.transform.SetPositionAndRotation(new Vector3(at.x, y, at.z), Quaternion.FromToRotation(Vector3.up, up));
            disc = World.PropKit.Piece(root.transform, LowPoly.Prism(20), Vector3.up * 0.06f, Vector3.one, colour, default, true).transform;
            disc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            swell = World.PropKit.Piece(root.transform, LowPoly.Dome(12, 4), Vector3.up * -0.02f, Vector3.one, new Color(0.8f, 0.9f, 0.94f)).transform;
            Tick(0f);
        }

        /// <summary><paramref name="share"/>: how much of the warning is over.</summary>
        public void Tick(float share)
        {
            if (root == null) return;
            float r = radius * (0.55f + 0.45f * Mathf.Clamp01(share * 3f)) * (1f + Mathf.Sin(Time.time * 16f) * 0.03f);
            disc.localScale = new Vector3(r * 2f, 0.03f, r * 2f);
            float b = Mathf.Clamp01(share);
            swell.localScale = new Vector3(radius * (0.5f + b * 0.7f), Mathf.Max(0.02f, bulge * 2f * b * (1f + Mathf.Sin(Time.time * 30f) * 0.06f)), radius * (0.5f + b * 0.7f));
            swell.gameObject.SetActive(bulge > 0f);
        }

        public void Remove()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
