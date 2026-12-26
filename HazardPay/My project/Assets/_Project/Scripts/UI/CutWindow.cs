using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// The opening the knife makes, fitted to whatever body lies there. It looks down on the trunk, keeps a height map of the skin,
    /// lays an almond-shaped seam on it, and on opening takes the skin away inside the almond (on a copy of the meshes) and puts a
    /// clean stylised hollow and two flaps of the animal's own hide there.
    /// Places are given in the map's own frame: x along the body, y across it toward the belly, height in world metres.
    /// </summary>
    public class CutWindow
    {
        /// <summary>The seam length the sizes below were drawn for; everything grows with <see cref="Unit"/>.</summary>
        private const float DrawnHalf = 0.36f;
        private const float LongShare = 0.33f, WideShare = 0.32f, LeastHalf = 0.16f, MostHalf = 1.1f;
        private const float MostDrop = 0.95f;                 // the skin may fall away this much of the half width at the rim
        private const float RimOut = 0.024f, RimIn = 0.009f, RimHigh = 0.009f, FlapThick = 0.012f;
        private const float FlapTurn = 102f, FlapCurl = 72f;  // degrees: how far a flap folds at its hinge, and how much more at its tip
        private const float FlapShrink = 0.66f, Hem = 0.7f;   // folded back it draws together; its edge shows the hide, or it would look like a lip
        private const int Across = 128, Down = 72, Stations = 40, FlapSteps = 10, BowlSteps = 14;

        private static readonly Color Fat = Rgb(0xD8B285), Flesh = Rgb(0xE2776C), Deep = Rgb(0x8E3148), Rib = Rgb(0xEBD9BA);

        public readonly Vector3 Centre, Axis, Belly;
        public float HalfLong { get; private set; }
        public float HalfWide { get; private set; }
        public float Unit => HalfLong / DrawnHalf;
        /// <summary>The whole trunk, for the camera.</summary>
        public readonly float Length, Width;

        private readonly float top, bottom;
        private float midX, midY, dip, deep, lift;
        private readonly float[] height = new float[Across * Down];
        private readonly Color[] tone = new Color[Across * Down];
        private readonly float[] rimA = new float[Stations + 1], rimB = new float[Stations + 1]; // skin height along the two rims
        private readonly Transform holder;
        private readonly List<MeshRenderer> skin = new List<MeshRenderer>();
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<(MeshFilter filter, Mesh whole, Mesh opened)> cut = new List<(MeshFilter, Mesh, Mesh)>();
        private readonly List<Mesh> made = new List<Mesh>();
        private readonly Mesh[] flaps = new Mesh[2];
        private GameObject inside;
        private bool readable = true;

        private static Color Rgb(int hex) => new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f);

        public CutWindow(Carcass body, Transform holder)
        {
            this.holder = holder;
            KiterParts kiter = body.GetComponent<KiterParts>();
            if (kiter != null && kiter.Beads != null) Hide(kiter.Beads); // the cut draws its own, brighter ones
            bool upright = Mathf.Abs(body.transform.up.y) > 0.6f;
            if (upright) foreach (SlackBag bag in body.GetComponentsInChildren<SlackBag>()) Hide(bag.transform); // it would lie over the seam

            Renderer trunk = body.Trunk;
            Bounds b = trunk != null ? trunk.bounds : new Bounds(body.transform.position, Vector3.one * 0.6f);
            Centre = b.center;
            top = b.max.y;
            bottom = b.min.y;

            // Head to tail as it lies; a body that hangs head down has its longest side across instead.
            Vector3 spine = Flat(body.transform.forward);
            Axis = spine.magnitude > 0.5f ? spine.normalized : b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
            // On its side the back is at the top of the picture.
            Vector3 back = Flat(body.transform.up);
            if (back.magnitude > 0.3f && Vector3.Dot(Vector3.Cross(Axis, Vector3.up), back) < 0f) Axis = -Axis;
            Belly = Vector3.Cross(Vector3.up, Axis);

            foreach (Renderer r in body.TrunkParts())
                if (r is MeshRenderer mr && r.GetComponentInParent<SlackBag>() == null) skin.Add(mr);
            Measure(trunk, b, out Length, out Width);
            Chart();

            if (kiter != null && !upright) FitKiter(kiter); else Fit();
            deep = Mathf.Min(HalfWide * 1.1f, Mathf.Max(0.04f, (Skin(midX, midY) - bottom) * 0.62f));
            if (!readable) lift = deep; // a mesh that can't be opened: the hollow stands on the skin like a dish
            ChartRims();
            ClearLimbs(body);
        }

        // ---------- legs in the way ----------

        private const float LimbRoom = 1.22f;                 // the opening with its folded flaps, against the almond
        private readonly List<(Transform limb, Vector3 at, Quaternion turn)> swung = new List<(Transform, Vector3, Quaternion)>();
        private readonly List<MeshRenderer> across = new List<MeshRenderer>();

        /// <summary>
        /// A limb that lies over the opening is swung aside on its own joint, as little as it takes. Where no turn clears it, the
        /// part over the opening is taken away with the skin.
        /// </summary>
        private void ClearLimbs(Carcass body)
        {
            foreach ((Transform limb, Vector3 pivot) in body.LooseLimbs())
            {
                List<Vector3> points = Points(limb);
                int least = Over(points, pivot, 0f);
                if (least == 0) continue;
                float best = 0f;
                for (int step = 1; step <= 16 && least > 0; step++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int over = Over(points, pivot, side * step * 10f);
                    if (over >= least) continue;
                    least = over;
                    best = side * step * 10f;
                }
                if (best != 0f)
                {
                    swung.Add((limb, limb.localPosition, limb.localRotation));
                    Quaternion turn = Quaternion.AngleAxis(best, Vector3.up);
                    Carcass.PutLimb(limb, pivot + turn * (limb.position - pivot), turn * limb.rotation);
                }
                if (least > 0)
                    foreach (MeshRenderer r in limb.GetComponentsInChildren<MeshRenderer>())
                        if (r.enabled) across.Add(r);
            }
        }

        /// <summary>Points all over a limb: a low-poly leg has corners at its ends only.</summary>
        private static List<Vector3> Points(Transform limb)
        {
            var points = new List<Vector3>();
            foreach (MeshRenderer r in limb.GetComponentsInChildren<MeshRenderer>())
            {
                Mesh mesh = r.enabled && r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                if (mesh == null || !mesh.isReadable) continue;
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                for (int i = 0; i < v.Length; i++) v[i] = r.transform.TransformPoint(v[i]);
                int skip = 3 * Mathf.Max(1, t.Length / 3 / 500);
                for (int i = 0; i + 2 < t.Length; i += skip)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    points.Add((a + b + c) / 3f);
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3 from = e == 0 ? a : e == 1 ? b : c, to = e == 0 ? b : e == 1 ? c : a;
                        int n = Mathf.Clamp(Mathf.CeilToInt((to - from).magnitude / 0.06f), 1, 24);
                        for (int k = 0; k < n; k++) points.Add(Vector3.Lerp(from, to, k / (float)n));
                    }
                }
            }
            return points;
        }

        /// <summary>How many of these points would be over the opening with the limb turned this far.</summary>
        private int Over(List<Vector3> points, Vector3 pivot, float degrees)
        {
            Quaternion turn = Quaternion.AngleAxis(degrees, Vector3.up);
            int n = 0;
            foreach (Vector3 point in points)
            {
                Vector3 p = ToMap(pivot + turn * (point - pivot));
                float u = (p.x - midX) / (HalfLong * 1.06f);
                if (Mathf.Abs(u) >= 1f) continue;
                float t = (p.y - Seam(u)) / Mathf.Max(0.001f, HalfAt(u) * LimbRoom);
                if (Mathf.Abs(t) < 1f && p.z > FloorHeight(u, t)) n++;
            }
            return n;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private void Hide(Transform t)
        {
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; hidden.Add(r); }
        }

        // ---------- the map of the skin ----------

        private void Measure(Renderer trunk, Bounds b, out float length, out float width)
        {
            float along = 0f, across = 0f;
            var filter = trunk != null ? trunk.GetComponent<MeshFilter>() : null;
            if (filter != null && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    Vector3 p = trunk.transform.TransformPoint(v) - Centre;
                    along = Mathf.Max(along, Mathf.Abs(Vector3.Dot(p, Axis)));
                    across = Mathf.Max(across, Mathf.Abs(Vector3.Dot(p, Belly)));
                }
            length = along > 0.05f ? along * 2f : Mathf.Max(b.size.x, b.size.z);
            width = across > 0.03f ? across * 2f : Mathf.Min(b.size.x, b.size.z);
        }

        private Vector3 ToMap(Vector3 world)
        {
            Vector3 p = world - Centre;
            return new Vector3(Vector3.Dot(p, Axis), Vector3.Dot(p, Belly), world.y);
        }

        public Vector3 World(float x, float y, float h)
        {
            Vector3 p = Centre + Axis * x + Belly * y;
            p.y = h;
            return p;
        }

        private float CellX(float x) => (x / Length + 0.5f) * (Across - 1);
        private float CellY(float y) => (y / Width + 0.5f) * (Down - 1);

        /// <summary>The highest skin over every cell, and its colour.</summary>
        private void Chart()
        {
            for (int i = 0; i < height.Length; i++) height[i] = float.NaN;
            foreach (MeshRenderer r in skin)
            {
                Mesh mesh = r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                if (mesh == null) continue;
                if (!mesh.isReadable) { readable = false; continue; }
                Vector3[] v = mesh.vertices;
                Color[] painted = mesh.colors;
                for (int i = 0; i < v.Length; i++) v[i] = ToMap(r.transform.TransformPoint(v[i]));
                Material[] mats = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Material m = mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null;
                    Color flat = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.grey;
                    bool own = ModelHide.Is(m) && painted.Length == v.Length;
                    int[] t = mesh.GetTriangles(s);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                        Lay(v[t[i]], v[t[i + 1]], v[t[i + 2]], own ? painted[t[i]] * flat : flat, own ? painted[t[i + 1]] * flat : flat, own ? painted[t[i + 2]] * flat : flat);
                }
            }
        }

        private void Lay(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
        {
            float ax = CellX(a.x), ay = CellY(a.y), bx = CellX(b.x), by = CellY(b.y), cx = CellX(c.x), cy = CellY(c.y);
            float d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
            if (Mathf.Abs(d) < 1e-7f) return;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx)))), x1 = Mathf.Min(Across - 1, Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy)))), y1 = Mathf.Min(Down - 1, Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy))));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float u = ((by - cy) * (x - cx) + (cx - bx) * (y - cy)) / d, v = ((cy - ay) * (x - cx) + (ax - cx) * (y - cy)) / d, w = 1f - u - v;
                if (u < -0.001f || v < -0.001f || w < -0.001f) continue;
                float h = u * a.z + v * b.z + w * c.z;
                int i = y * Across + x;
                if (height[i] >= h) continue; // (never true for an empty cell: NaN)
                height[i] = h;
                tone[i] = ca * u + cb * v + cc * w;
            }
        }

        private bool Read(float x, float y, out float h)
        {
            float fx = CellX(x), fy = CellY(y);
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float sum = 0f, weight = 0f;
            for (int j = 0; j < 2; j++)
            for (int i = 0; i < 2; i++)
            {
                int cx = x0 + i, cy = y0 + j;
                if (cx < 0 || cy < 0 || cx >= Across || cy >= Down) continue;
                float at = height[cy * Across + cx];
                if (float.IsNaN(at)) continue;
                float w = Mathf.Max(0.001f, (1f - Mathf.Abs(fx - cx)) * (1f - Mathf.Abs(fy - cy)));
                sum += at * w;
                weight += w;
            }
            h = weight > 0f ? sum / weight : top;
            return weight > 0f;
        }

        /// <summary>Height of the skin; off the edge of the body, that of the nearest skin toward the middle of the seam.</summary>
        public float Skin(float x, float y)
        {
            for (int i = 0; i <= 12; i++)
                if (Read(Mathf.Lerp(x, midX, i / 12f), Mathf.Lerp(y, midY, i / 12f), out float h)) return h;
            return top;
        }

        private Color Tone(float x, float y)
        {
            for (int i = 0; i <= 12; i++)
            {
                int cx = Mathf.RoundToInt(CellX(Mathf.Lerp(x, midX, i / 12f))), cy = Mathf.RoundToInt(CellY(Mathf.Lerp(y, midY, i / 12f)));
                if (cx < 0 || cy < 0 || cx >= Across || cy >= Down || float.IsNaN(height[cy * Across + cx])) continue;
                Color c = tone[cy * Across + cx];
                c.a = 1f;
                return c;
            }
            return new Color(0.5f, 0.45f, 0.4f);
        }

        // ---------- the almond ----------

        /// <summary>The modelled Kiter has its seam painted on: the cut goes exactly there.</summary>
        private void FitKiter(KiterParts kiter)
        {
            Vector3 mid = ToMap(kiter.Body.position);
            midX = mid.x;
            midY = mid.y;
            HalfLong = KiterModel.SeamHalf * kiter.Scale;
            HalfWide = 0.15f * kiter.Scale;
            dip = KiterModel.SeamDip * kiter.Scale;
        }

        /// <summary>The biggest almond near the middle of the trunk that lies on skin without hanging over an edge or running into a hump.</summary>
        private void Fit()
        {
            float full = Mathf.Clamp(Length * LongShare, LeastHalf, MostHalf);
            for (float size = 1f; size > 0.35f; size *= 0.88f)
            {
                HalfLong = Mathf.Max(LeastHalf, full * size);
                HalfWide = Mathf.Min(Width * WideShare * size, HalfLong * 0.46f);
                dip = HalfWide * 0.18f;
                foreach (float oy in new[] { 0f, 0.08f, -0.08f, 0.16f, -0.16f })
                foreach (float ox in new[] { 0f, 0.08f, -0.08f, 0.16f, -0.16f })
                {
                    midX = ox * Length;
                    midY = oy * Width;
                    if (Lies()) return;
                }
            }
            midX = midY = 0f;
        }

        private bool Lies()
        {
            float middle = 0f, least = float.MaxValue, most = float.MinValue;
            for (int i = 0; i <= 8; i++)
            {
                if (!Read(X(i / 4f - 1f), Y(i / 4f - 1f, 0f), out float h)) return false;
                middle += h / 9f;
            }
            for (int i = 0; i <= 12; i++)
            for (int side = -1; side <= 1; side += 2)
            {
                float u = i / 6f - 1f;
                if (!Read(X(u), Y(u, side), out float h)) return false;
                least = Mathf.Min(least, h);
                most = Mathf.Max(most, h);
            }
            return middle - least < HalfWide * MostDrop && most - middle < HalfWide * 0.5f;
        }

        private float X(float u) => midX + u * HalfLong;
        private float HalfAt(float u) => HalfWide * Mathf.Pow(Mathf.Max(0f, 1f - u * u), 0.55f);
        private float Seam(float u) => midY + dip * Mathf.Cos(Mathf.Clamp(u, -1f, 1f) * Mathf.PI * 0.5f);
        /// <summary>y at share <paramref name="t"/> of the almond's half width: -1 the back's rim, 0 the seam, 1 the belly's rim.</summary>
        private float Y(float u, float t) => Seam(u) + t * HalfAt(u);

        /// <summary>A point of the seam on the skin: 0 is where the knife starts, 1 where it ends.</summary>
        public Vector3 SeamPoint(float share)
        {
            float u = Mathf.Clamp01(share) * 2f - 1f;
            return World(X(u), Seam(u), Skin(X(u), Seam(u)));
        }

        /// <summary>The middle of the opening, on the skin.</summary>
        public Vector3 Middle => World(midX, midY, Skin(midX, midY));

        private void ChartRims()
        {
            for (int i = 0; i <= Stations; i++)
            {
                float u = i * 2f / Stations - 1f;
                rimA[i] = Skin(X(u), Y(u, -1f)) + lift;
                rimB[i] = Skin(X(u), Y(u, 1f)) + lift;
            }
            for (int pass = 0; pass < 3; pass++) { Soften(rimA); Soften(rimB); }
        }

        private static void Soften(float[] line)
        {
            float before = line[0];
            for (int i = 1; i < line.Length - 1; i++)
            {
                float here = line[i];
                line[i] = (before + here * 2f + line[i + 1]) * 0.25f;
                before = here;
            }
        }

        private static float Along(float[] line, float u)
        {
            float f = Mathf.Clamp01((u + 1f) * 0.5f) * Stations;
            int i = Mathf.Min(Stations - 1, (int)f);
            return Mathf.Lerp(line[i], line[i + 1], f - i);
        }

        private float RimHeight(float u, float t) => Mathf.Lerp(Along(rimA, u), Along(rimB, u), (t + 1f) * 0.5f);

        /// <summary>The floor of the hollow at a place in the almond (both -1 to 1).</summary>
        public Vector3 Floor(float u, float t) => World(X(u), Y(u, t), FloorHeight(u, t));

        private float FloorHeight(float u, float t) =>
            RimHeight(u, t) - deep * Mathf.Sqrt(HalfAt(u) / HalfWide) * Mathf.Pow(Mathf.Max(0f, 1f - t * t), 0.36f);

        // ---------- opening ----------

        /// <summary>Takes the skin away and puts the hollow and the closed flaps there.</summary>
        public void Open()
        {
            if (inside != null) return;
            if (readable)
                foreach (MeshRenderer r in skin)
                    if (r != null && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null) CutAway(f);
            foreach (MeshRenderer r in across)
                if (r != null && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && f.sharedMesh.isReadable) CutAway(f);
            inside = new GameObject("CutInside");
            inside.transform.SetParent(holder, false);
            Put("Hollow", Hollow());
            Put("Rim", Rim());
            for (int s = 0; s < 2; s++) Put("Flap", flaps[s] = new Mesh { name = "CutFlap" });
            Fold(0f);
        }

        /// <summary>Gives the body its whole skin back and clears away what was put in.</summary>
        public void CloseUp()
        {
            foreach ((MeshFilter filter, Mesh whole, Mesh opened) in cut)
            {
                if (filter != null) filter.sharedMesh = whole;
                Object.Destroy(opened);
            }
            cut.Clear();
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
            hidden.Clear();
            foreach ((Transform limb, Vector3 at, Quaternion turn) in swung)
                if (limb != null && limb.parent != null) Carcass.PutLimb(limb, limb.parent.TransformPoint(at), limb.parent.rotation * turn);
            swung.Clear();
            across.Clear();
            foreach (Mesh m in made) Object.Destroy(m);
            made.Clear();
            if (inside != null) Object.Destroy(inside);
            inside = null;
        }

        private GameObject Put(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(inside.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = OrganShapes.MaterialFor(Color.white);
            made.Add(mesh);
            return go;
        }

        private class Sheet
        {
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<Color> colours = new List<Color>();
            private readonly List<int> tris = new List<int>();

            public int Add(Vector3 p, Color c) { points.Add(p); colours.Add(c); return points.Count - 1; }

            /// <summary>Joins a grid of <paramref name="rows"/> by <paramref name="cols"/> points starting at <paramref name="first"/>.</summary>
            public void Grid(int first, int rows, int cols, bool flip)
            {
                for (int i = 0; i < rows - 1; i++)
                for (int k = 0; k < cols - 1; k++)
                {
                    int a = first + i * cols + k, b = a + cols, c = a + 1, d = b + 1;
                    if (flip) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(c); tris.Add(d); tris.Add(b); }
                    else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(c); tris.Add(b); tris.Add(d); }
                }
            }

            public Mesh Into(Mesh m)
            {
                m.Clear();
                m.SetVertices(points);
                m.SetColors(colours);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        private static Color Lit(Color c, float glow) { c.a = 1f - glow; return c; }

        /// <summary>A bowl lined in flat colours, cream at the rim and plum at the bottom, with three pale ribs.</summary>
        private Mesh Hollow()
        {
            var s = new Sheet();
            for (int i = 0; i <= Stations; i++)
            for (int k = 0; k <= BowlSteps; k++)
            {
                float u = i * 2f / Stations - 1f, t = -Mathf.Cos(k * Mathf.PI / BowlSteps), h = FloorHeight(u, t);
                float under = (RimHeight(u, t) - h) / Mathf.Max(0.001f, deep);
                Color c = under < 0.16f ? Fat : Color.Lerp(Flesh, Deep, Mathf.InverseLerp(0.3f, 0.85f, under));
                s.Add(World(X(u), Y(u, t), h), Lit(c, 0.12f)); // a little light of its own, or the lamp's shadow hides the organs
            }
            s.Grid(0, Stations + 1, BowlSteps + 1, false);

            const int steps = 9, sides = 6;
            for (int n = 0; n < 3; n++)
            {
                float u = -0.72f + n * 0.25f;
                int first = 0;
                for (int i = 0; i <= steps; i++)
                {
                    float t = Mathf.Lerp(0.93f, -0.86f, i / (float)steps), r = Mathf.Lerp(0.0125f, 0.006f, i / (float)steps) * Unit;
                    float bend = u + 0.05f * Mathf.Sin(i / (float)steps * Mathf.PI);
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = k * Mathf.PI * 2f / sides;
                        int id = s.Add(World(X(bend) + Mathf.Cos(a) * r, Y(bend, t), FloorHeight(bend, t) + r * 0.4f + Mathf.Sin(a) * r), Lit(Rib, 0.12f));
                        if (i == 0 && k == 0) first = id;
                    }
                }
                s.Grid(first, steps + 1, sides + 1, true);
            }
            return s.Into(new Mesh { name = "CutHollow" });
        }

        /// <summary>A soft cream lip round the opening; it also covers the ragged edge the cutting away leaves.</summary>
        private Mesh Rim()
        {
            var s = new Sheet();
            const int around = Stations * 2, wide = 5;
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                Vector2 p = Loop(a), way = (Loop(a + 0.02f) - Loop(a - 0.02f)).normalized;
                var outward = new Vector2(way.y, -way.x);
                if (Vector2.Dot(outward, p - new Vector2(midX, midY)) < 0f) outward = -outward;
                float u = Mathf.Cos(a), rim = Mathf.Sin(a) < 0f ? Along(rimA, u) : Along(rimB, u);
                for (int k = 0; k < wide; k++)
                {
                    float o = k == 0 ? RimOut : k == 1 ? RimOut * 0.7f : k == 2 ? RimOut * 0.2f : k == 3 ? -RimIn * 0.5f : -RimIn;
                    float h = k == 0 ? -0.006f : k == 1 ? RimHigh * 0.75f : k == 2 ? RimHigh : k == 3 ? RimHigh * 0.3f : -0.014f;
                    Vector2 q = p + outward * (o * Unit);
                    float ground = k == 0 ? Skin(q.x, q.y) : k == 1 ? Mathf.Max(rim, Skin(q.x, q.y) + lift) : rim;
                    s.Add(World(q.x, q.y, ground + h * Unit), Lit(Fat, 0.05f));
                }
            }
            s.Grid(0, around + 1, wide, false);
            return s.Into(new Mesh { name = "CutRim" });
        }

        private Vector2 Loop(float a)
        {
            float u = Mathf.Cos(a);
            return new Vector2(X(u), Y(u, Mathf.Sin(a) < 0f ? -1f : 1f));
        }

        /// <summary>Folds the two flaps: 0 closed over the hollow, 1 rolled back on both sides.</summary>
        public void Fold(float open)
        {
            for (int s = 0; s < 2; s++) if (flaps[s] != null) Flap(s == 0 ? -1 : 1, open).Into(flaps[s]);
        }

        private Sheet Flap(int side, float open)
        {
            var s = new Sheet();
            const int rows = Stations + 1, cols = FlapSteps + 1;
            var at = new Vector3[rows * cols];
            var up = new Vector3[rows * cols];
            float thick = FlapThick * Unit * 0.5f;
            for (int i = 0; i < rows; i++)
            {
                float u = i * 2f / Stations - 1f, w = HalfAt(u), rim = Along(side < 0 ? rimA : rimB, u);
                float x = X(u), y = Y(u, side), h = rim + thick, step = w * 0.985f / FlapSteps * Mathf.Lerp(1f, FlapShrink * (1f + 0.1f * Mathf.Sin(u * 7f + side)), open);
                float slope = Mathf.Atan2(Skin(X(u), Seam(u)) + lift - rim, Mathf.Max(0.001f, w)) * Mathf.Rad2Deg;
                for (int k = 0; k < cols; k++)
                {
                    float q = k / (float)FlapSteps, turn = Mathf.Lerp(slope, FlapTurn + FlapCurl * q, open) * Mathf.Deg2Rad;
                    if (k > 0) { y -= side * Mathf.Cos(turn) * step; h += Mathf.Sin(turn) * step; }
                    at[i * cols + k] = new Vector3(x + u * 0.05f * HalfLong * q * open, y, h);
                    up[i * cols + k] = new Vector3(0f, side * Mathf.Sin(turn), Mathf.Cos(turn));
                }
            }
            Vector3 At(int i, float off) { Vector3 p = at[i] + up[i] * off; return World(p.x, p.y, p.z); }
            Color Hide(int i) { float u = (i / cols) * 2f / Stations - 1f; return Tone(X(u), Y(u, side * (1f - (i % cols) / (float)FlapSteps))); }
            for (int i = 0; i < at.Length; i++) s.Add(At(i, thick), Hide(i));
            for (int i = 0; i < at.Length; i++) s.Add(At(i, -thick), (i % cols) >= FlapSteps * Hem ? Hide(i) : Lit(Color.Lerp(Flesh, Fat, (i % cols) < 2 ? 0.45f : 0.85f), 0.06f));
            int edge = at.Length * 2;
            for (int i = 0; i < rows; i++)
            {
                int tip = i * cols + cols - 1;
                Color c = Hide(tip) * 0.8f;
                c.a = 1f;
                s.Add(At(tip, thick), c);
                s.Add(At(tip, -thick), c);
            }
            s.Grid(0, rows, cols, side > 0);
            s.Grid(at.Length, rows, cols, side < 0);
            s.Grid(edge, rows, 2, side > 0);
            return s;
        }

        // ---------- taking the skin away ----------

        private struct Corner
        {
            public Vector3 Place, Map, Normal;
            public Color Colour;

            public static Corner Between(Corner a, Corner b) => new Corner
            {
                Place = (a.Place + b.Place) * 0.5f, Map = (a.Map + b.Map) * 0.5f, Normal = (a.Normal + b.Normal).normalized, Colour = (a.Colour + b.Colour) * 0.5f
            };
        }

        private const int MostSplits = 18;
        private float grain, lowest;
        private List<Vector3> newPlaces, newNormals;
        private List<Color> newColours;
        private List<int> newTris;
        private bool coloured;

        private void CutAway(MeshFilter filter)
        {
            Mesh whole = filter.sharedMesh;
            Vector3[] place = whole.vertices, normal = whole.normals;
            Color[] colour = whole.colors;
            coloured = colour.Length == place.Length;
            grain = HalfLong * 0.032f;
            lowest = Mathf.Min(Mathf.Min(rimA), Mathf.Min(rimB)) - deep;
            newPlaces = new List<Vector3>(place);
            newNormals = new List<Vector3>(normal.Length == place.Length ? normal : new Vector3[place.Length]);
            newColours = new List<Color>(coloured ? colour : new Color[0]);

            var corners = new Corner[place.Length];
            for (int i = 0; i < place.Length; i++)
                corners[i] = new Corner { Place = place[i], Map = ToMap(filter.transform.TransformPoint(place[i])), Normal = newNormals[i], Colour = coloured ? colour[i] : Color.white };

            var parts = new List<List<int>>();
            bool changed = false;
            for (int m = 0; m < whole.subMeshCount; m++)
            {
                int[] t = whole.GetTriangles(m);
                newTris = new List<int>(t.Length);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Corner a = corners[t[i]], b = corners[t[i + 1]], c = corners[t[i + 2]];
                    if (Clear(a.Map, b.Map, c.Map)) { newTris.Add(t[i]); newTris.Add(t[i + 1]); newTris.Add(t[i + 2]); continue; }
                    changed = true;
                    Split(a, b, c, 0);
                }
                parts.Add(newTris);
            }
            if (!changed) return;

            var opened = new Mesh { name = whole.name + "_open" };
            if (newPlaces.Count > 65000) opened.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            opened.SetVertices(newPlaces);
            opened.SetNormals(newNormals);
            if (coloured) opened.SetColors(newColours);
            opened.subMeshCount = parts.Count;
            for (int m = 0; m < parts.Count; m++) opened.SetTriangles(parts[m], m);
            opened.bounds = whole.bounds; // the table and the clean-up go by the size of the whole body
            cut.Add((filter, whole, opened));
            filter.sharedMesh = opened;
        }

        /// <summary>This triangle can't touch the opening.</summary>
        private bool Clear(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < lowest) return true;
            float reachX = HalfLong + grain, reachY = HalfWide + dip + grain;
            return Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > midX + reachX || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < midX - reachX
                || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > midY + reachY || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < midY - reachY;
        }

        private bool Within(Vector3 p)
        {
            float u = (p.x - midX) / HalfLong;
            if (Mathf.Abs(u) >= 1f) return false;
            float half = HalfAt(u) + grain * 0.6f, t = (p.y - Seam(u)) / half;
            return Mathf.Abs(t) < 1f && p.z > FloorHeight(u, t) - grain * 0.25f;
        }

        /// <summary>Halves a triangle until its pieces are small, and leaves out those inside the opening.</summary>
        private void Split(Corner a, Corner b, Corner c, int depth)
        {
            if (Clear(a.Map, b.Map, c.Map)) { Keep(a, b, c); return; }
            float ab = (a.Map - b.Map).sqrMagnitude, bc = (b.Map - c.Map).sqrMagnitude, ca = (c.Map - a.Map).sqrMagnitude, longest = Mathf.Max(ab, Mathf.Max(bc, ca));
            if (longest < grain * grain || depth >= MostSplits)
            {
                if (!Within((a.Map + b.Map + c.Map) / 3f)) Keep(a, b, c);
                return;
            }
            if (longest < grain * grain * 16f && Within(a.Map) && Within(b.Map) && Within(c.Map)) return;
            if (longest == ab) { Corner m = Corner.Between(a, b); Split(a, m, c, depth + 1); Split(m, b, c, depth + 1); }
            else if (longest == bc) { Corner m = Corner.Between(b, c); Split(a, b, m, depth + 1); Split(a, m, c, depth + 1); }
            else { Corner m = Corner.Between(c, a); Split(a, b, m, depth + 1); Split(m, b, c, depth + 1); }
        }

        private void Keep(Corner a, Corner b, Corner c)
        {
            Keep(a);
            Keep(b);
            Keep(c);
        }

        private void Keep(Corner k)
        {
            newTris.Add(newPlaces.Count);
            newPlaces.Add(k.Place);
            newNormals.Add(k.Normal);
            if (coloured) newColours.Add(k.Colour);
        }

        // ---------- the slit behind the knife ----------

        /// <summary>The cut so far, from the start of the seam to <paramref name="share"/> of it: a dark line between two pale lips.</summary>
        public Mesh Slit(Mesh mesh, float share)
        {
            var s = new Sheet();
            int n = Mathf.Max(2, Mathf.CeilToInt(Stations * share) + 1);
            for (int layer = 0; layer < 2; layer++)
            {
                int first = 0;
                for (int i = 0; i < n; i++)
                {
                    float at = share * i / (n - 1), u = at * 2f - 1f;
                    float w = (layer == 0 ? 0.0105f : 0.0055f) * Unit * Mathf.Clamp01(Mathf.Min(at, share - at) * 14f + 0.15f);
                    for (int k = 0; k < 2; k++)
                    {
                        float x = X(u), y = Seam(u) + (k == 0 ? -w : w);
                        int id = s.Add(World(x, y, Skin(x, y) + (layer == 0 ? 0.004f : 0.007f) * Unit), layer == 0 ? Fat : Lit(Deep * 0.7f, 0f));
                        if (i == 0 && k == 0) first = id;
                    }
                }
                s.Grid(first, n, 2, false);
            }
            return s.Into(mesh);
        }
    }
}
