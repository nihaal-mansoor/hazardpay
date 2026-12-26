using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The body of an animal that can roll itself up (the Shellback and the Landslide): five broad plates over a soft body. It has
    /// a walking form and a ball; this swaps them, turns the ball by the distance it has moved, and fits the colliders to the form.
    /// It only draws, so every machine runs its own.
    /// </summary>
    public class RollingShell
    {
        public enum Form { Walking, Ball, OnBack, OnSide }

        public const int Plates = 5;
        private const float CurlSeconds = 0.32f, WarpMetres = 4f;

        public readonly Transform Open, Ball, Head, Tail;
        public readonly GameObject[] Bands = new GameObject[Plates], BallPlates = new GameObject[Plates];
        /// <summary>Glowing seams under each plate, shown once it is gone (null: this kind never cracks).</summary>
        public readonly GameObject[] Seams = new GameObject[Plates], BallSeams = new GameObject[Plates];
        public readonly float Scale, Radius;
        public Form Now { get; private set; }
        /// <summary>Degrees added to the ball's turn (rocking before it sets off).</summary>
        public float Rock;
        /// <summary>Lying on its side: where the belly points (1 right, -1 left).</summary>
        public float Side = 1f;
        /// <summary>Metres rolled or walked last frame.</summary>
        public float Moved { get; private set; }

        private Creature owner;
        private BoxCollider hitbox, armour;
        private CapsuleCollider solid;
        private Vector3 boxSize, boxCentre, solidCentre, last;
        private float solidHeight, solidRadius, curl, spin;
        private bool showsBall;
        private Renderer[] openParts;
        private readonly List<Renderer> legParts = new List<Renderer>();

        // ---------- building ----------

        /// <summary>Sizes are those of a Shellback (1.6 m tall, 2.6 m long) times <paramref name="k"/>.</summary>
        public RollingShell(CreatureModel model, Transform body, float k, CreatureLook look, bool cracks)
        {
            Scale = k;
            Radius = 0.85f * k;
            bool gold = look.Gold;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * k;
            GameObject P(Transform parent, Mesh mesh, Vector3 at, Vector3 size, Color c, Vector3 euler = default, bool glow = false) =>
                PropKit.Piece(parent, mesh, at, size, c, euler, glow);

            Open = Child(body, "Open", Vector3.zero);
            GameObject trunk = P(Open, LowPoly.Blob(10, 6), V(0f, -0.02f, 0f), V(1.15f, 1f, 1.9f), look.Second);
            trunk.name = "Body";

            // Five plates like roof tiles, from the shoulders to the rump.
            Mesh dome = LowPoly.Dome(10, 4);
            float[] z = { 0.72f, 0.37f, 0f, -0.38f, -0.74f }, wide = { 1.2f, 1.44f, 1.55f, 1.4f, 1.08f }, high = { 1.24f, 1.5f, 1.62f, 1.46f, 1.14f };
            for (int i = 0; i < Plates; i++)
                Bands[i] = P(Open, dome, V(0f, -0.16f - i * 0.004f, z[i]), V(wide[i], high[i], 0.8f), i % 2 == 0 ? look.Main : look.Dark, default, gold && i % 2 == 0);

            Head = Child(Open, "Head", V(0f, -0.2f, 0.98f));
            P(Head, LowPoly.Blob(8, 5), V(0f, 0f, 0.1f), V(0.46f, 0.42f, 0.56f), look.Limb);
            P(Head, LowPoly.Limb(7, 0.45f), V(0f, -0.05f, 0.24f), V(0.27f, 0.36f, 0.23f), look.Limb, new Vector3(98f, 0f, 0f)); // a blunt snout
            P(Head, dome, V(0f, 0.05f, 0.05f), V(0.6f, 0.44f, 0.6f), look.Main, new Vector3(12f, 0f, 0f));
            Material eye = CreatureModels.EyeMaterial(look.Eye);
            for (int s = -1; s <= 1; s += 2)
                P(Head, LowPoly.Blob(6, 3), V(s * 0.2f, 0.02f, 0.27f), Vector3.one * 0.1f * k, look.Eye).GetComponent<Renderer>().sharedMaterial = eye;
            model.Rig.Head = Head;

            // A broad flat tail in three plates.
            Tail = Child(Open, "Tail", V(0f, -0.22f, -0.9f));
            Transform joint = Tail;
            for (int i = 0; i < 3; i++)
            {
                float w = 0.78f - i * 0.2f;
                P(joint, LowPoly.Blob(8, 4), V(0f, 0f, -0.2f), V(w, 0.3f - i * 0.06f, 0.62f), i % 2 == 0 ? look.Dark : look.Main);
                if (i < 2) joint = Child(joint, "TailTip", V(0f, -0.05f, -0.36f));
            }

            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Child(Open, "Hip", V(s * 0.4f, -0.34f, f * 0.52f));
                CreatureRig.Leg leg = model.Rig.AddLeg(hip, 0.3f * k, 0.32f * k, 0.27f * k, look.Limb, V(s * 0.56f, 0f, f * 0.6f), new Vector3(s * 0.5f, 0.3f, 0.7f),
                    s * f > 0 ? 0 : 1, false, LowPoly.Blob(6, 3), V(0.32f, 0.16f, 0.38f));
                foreach (Transform t in new[] { leg.Upper, leg.Lower, leg.Foot })
                    if (t != null) legParts.AddRange(t.GetComponentsInChildren<Renderer>());
            }
            model.Rig.StepHeight = 0.16f * k;
            model.Rig.StepDuration = 0.24f * Mathf.Sqrt(k);
            model.Rig.StepThreshold = 0.3f * k;
            model.Rig.SwayAmount = 4f;

            // The ball: the same five plates closed round a dark core.
            Ball = Child(body, "Ball", V(0f, 0.05f, 0f));
            float r = Radius;
            P(Ball, LowPoly.Blob(10, 7), Vector3.zero, Vector3.one * r * 1.84f, look.Second);
            for (int i = 0; i < Plates; i++)
            {
                float a = i * 360f / Plates;
                Vector3 outward = Quaternion.Euler(a, 0f, 0f) * Vector3.up;
                BallPlates[i] = P(Ball, dome, outward * r * 0.4f, new Vector3(1.8f + i % 2 * 0.05f, 1.2f, 1.5f) * r, i % 2 == 0 ? look.Main : look.Dark, new Vector3(a, 0f, 0f), gold && i % 2 == 0);
            }
            for (int s = -1; s <= 1; s += 2)
                P(Ball, LowPoly.Blob(9, 4), new Vector3(s * r * 0.72f, 0f, 0f), new Vector3(0.62f, 1.15f, 1.15f) * r, look.Main);

            if (cracks)
            {
                var glow = new Color(1f, 0.62f, 0.2f);
                Mesh seam = LowPoly.Limb(4, 0.4f);
                for (int i = 0; i < Plates; i++)
                {
                    Transform open = Child(Open, "Seam", V(0f, 0f, z[i] * 0.86f));
                    float lift = 0.47f * Mathf.Sqrt(Mathf.Max(0.1f, 1f - Mathf.Pow(z[i] * 0.86f / 0.95f, 2f)));
                    Transform ball = Child(Ball, "Seam", Vector3.zero);
                    ball.localRotation = Quaternion.Euler(i * 360f / Plates, 0f, 0f);
                    for (int n = -1; n <= 1; n++)
                    {
                        P(open, seam, V(n * 0.22f, lift - Mathf.Abs(n) * 0.06f, -0.1f), V(0.06f, 0.3f, 0.05f), glow, new Vector3(90f, n * 34f + 12f, 0f), true);
                        P(ball, seam, new Vector3(n * 0.3f, 0.9f - Mathf.Abs(n) * 0.05f, -0.2f) * r, new Vector3(0.07f, 0.45f, 0.06f) * r, glow, new Vector3(90f, n * 34f + 12f, 0f), true);
                    }
                    Seams[i] = open.gameObject;
                    BallSeams[i] = ball.gameObject;
                    Seams[i].SetActive(false);
                    BallSeams[i].SetActive(false);
                }
            }

            // Armour over the back: the face, the legs and the belly are soft.
            model.Armor.Add((OpenArmourCentre, OpenArmourSize));
        }

        private Vector3 OpenArmourCentre => new Vector3(0f, 0.24f, -0.14f) * Scale;
        private Vector3 OpenArmourSize => new Vector3(1.64f, 1.18f, 2.3f) * Scale;

        private static Transform Child(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        /// <summary>The creature is complete: take hold of its colliders.</summary>
        public void Attach(Creature c)
        {
            owner = c;
            hitbox = c.GetComponent<BoxCollider>();
            boxSize = hitbox.size;
            boxCentre = hitbox.center;
            Transform s = c.transform.Find("Solid");
            solid = s != null ? s.GetComponent<CapsuleCollider>() : null;
            if (solid != null) { solidCentre = solid.center; solidHeight = solid.height; solidRadius = solid.radius; }
            ArmorPlate plate = c.GetComponentInChildren<ArmorPlate>();
            armour = plate != null ? plate.GetComponent<BoxCollider>() : null;
            // An armoured one wears an extra plate: it goes away with the walking form.
            var extra = new List<Transform>();
            foreach (Transform t in c.BodyPivot)
                if (t != Open && t != Ball && t.GetComponent<Renderer>() != null && t.GetComponent<WeakPoint>() == null) extra.Add(t);
            foreach (Transform t in extra) t.SetParent(Open, true);
            openParts = Open.GetComponentsInChildren<Renderer>(true);
            last = c.transform.position;
            Ball.gameObject.SetActive(false);
        }

        // ---------- every frame ----------

        public void Step(float dt, Form form)
        {
            if (form != Now)
            {
                Now = form;
                FitColliders();
            }
            Vector3 step = owner.transform.position - last;
            last = owner.transform.position;
            Moved = step.magnitude > WarpMetres ? 0f : step.magnitude;
            curl = Mathf.MoveTowards(curl, form == Form.Ball ? 1f : 0f, dt / CurlSeconds);
            if (curl >= 0.5f != showsBall) Swap(curl >= 0.5f);
            Open.localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, curl * 2f);
            Ball.localScale = Vector3.one * Mathf.Lerp(0.72f, 1f, curl * 2f - 1f);
            if (!showsBall) return;
            float ahead = Vector3.Dot(step, owner.transform.forward) >= 0f ? 1f : -1f;
            spin = Mathf.Repeat(spin + ahead * Moved / Radius * Mathf.Rad2Deg, 360f);
            Ball.localRotation = Quaternion.Euler(spin + Rock, 0f, 0f);
        }

        private void Swap(bool ball)
        {
            showsBall = ball;
            Ball.gameObject.SetActive(ball);
            foreach (Renderer r in openParts) if (r != null) r.enabled = !ball;
            foreach (Renderer r in legParts) if (r != null) r.enabled = !ball;
            Particles.Burst(Puff.Dust, owner.transform.position + Vector3.up * 0.3f * Scale, Vector3.up, Mathf.RoundToInt(5 * Scale), null, Scale);
        }

        private void FitColliders()
        {
            float d = Radius * 2f;
            switch (Now)
            {
                case Form.Ball:
                    Box(new Vector3(d, d, d) * 0.96f, new Vector3(0f, Radius, 0f));
                    Capsule(d, new Vector3(0f, Radius, 0f));
                    Armour(new Vector3(0f, 0.05f * Scale, 0f), Vector3.one * d * 1.02f);
                    break;
                case Form.OnBack: // the shell is a bowl on the ground, the belly sticks out of it
                    Box(new Vector3(boxSize.x * 0.85f, boxSize.y * 0.62f, boxSize.z * 0.9f), new Vector3(0f, boxSize.y * 0.31f, 0f));
                    Capsule(solidHeight, solidCentre);
                    Armour(Vector3.zero, Vector3.one * 0.05f);
                    break;
                case Form.OnSide: // the armour turns with the body and covers the back; the belly bulges out of the box
                    Box(new Vector3(1.07f * Scale, 1.55f * Scale, boxSize.z * 0.9f), new Vector3(-0.115f * Side * Scale, 0.78f * Scale, 0f));
                    Capsule(solidHeight, solidCentre);
                    Armour(OpenArmourCentre, OpenArmourSize);
                    break;
                default:
                    Box(boxSize, boxCentre);
                    Capsule(solidHeight, solidCentre);
                    Armour(OpenArmourCentre, OpenArmourSize);
                    break;
            }
        }

        private void Box(Vector3 size, Vector3 centre) { hitbox.size = size; hitbox.center = centre; }

        private void Capsule(float height, Vector3 centre)
        {
            if (solid == null) return;
            solid.radius = Mathf.Min(solidRadius, height * 0.5f);
            solid.height = height;
            solid.center = centre;
        }

        private void Armour(Vector3 centre, Vector3 size)
        {
            if (armour == null) return;
            if (armour.transform.localPosition != centre) armour.transform.localPosition = centre;
            armour.size = size;
        }

        // ---------- plates that break off (the Landslide) ----------

        public bool Lost(int plate) => !Bands[plate].activeSelf;

        /// <summary>This plate is gone; with <paramref name="fall"/> it drops off for everybody to see.</summary>
        public void Lose(int plate, bool fall)
        {
            if (Lost(plate)) return;
            if (fall)
            {
                Transform from = showsBall ? BallPlates[plate].transform : Bands[plate].transform;
                Material m = from.GetComponent<Renderer>().sharedMaterial;
                for (int i = -1; i <= 1; i += 2)
                    ShellDebris.Throw(LowPoly.Dome(7, 2), m, from.position + owner.transform.right * i * 0.4f * Scale, new Vector3(0.75f, 0.45f, 0.7f) * Scale,
                        owner.transform.right * i * 3f + Vector3.up * (4f + i) - owner.transform.forward * 2f, 9f);
            }
            Bands[plate].SetActive(false);
            BallPlates[plate].SetActive(false);
            if (Seams[plate] != null) { Seams[plate].SetActive(true); BallSeams[plate].SetActive(true); }
        }

        // ---------- dead ----------

        /// <summary>Uncurled, on its belly, legs to the sides. <paramref name="shrink"/> under 1 leaves a smaller body (one that fits up the ramp).</summary>
        public void Die(float shrink = 1f)
        {
            curl = 0f;
            if (showsBall)
            {
                foreach (Renderer r in openParts) if (r != null) r.enabled = true;
                foreach (Renderer r in legParts) if (r != null) r.enabled = true;
                showsBall = false;
            }
            Ball.gameObject.SetActive(false);
            Object.Destroy(Ball.gameObject);
            foreach (GameObject seam in Seams) if (seam != null) seam.SetActive(false); // the glow goes out with it
            Open.localScale = Vector3.one * shrink;
            Open.localRotation = Quaternion.identity;
            Tail.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            Transform pivot = owner.BodyPivot;
            pivot.localRotation = Quaternion.identity;
            pivot.localPosition = new Vector3(0f, 0.55f * Scale * shrink, 0f);

            SplayLegs(owner, shrink);
        }

        /// <summary>Lays the legs of a dead animal flat on the ground, out to both sides (the body must be down already).</summary>
        public static void SplayLegs(Creature dead, float shrink)
        {
            Transform root = dead.transform;
            foreach (CreatureRig.Leg leg in dead.GetComponent<CreatureRig>().Legs)
            {
                leg.Hold = null;
                float side = Mathf.Sign(leg.RestLocal.x), fore = Mathf.Sign(leg.RestLocal.z);
                Vector3 hip = leg.Hip.position;
                Vector3 knee = hip + root.TransformDirection(new Vector3(side * 0.9f, -0.15f, fore * 0.4f).normalized) * leg.UpperLength * shrink;
                Vector3 end = knee + root.TransformDirection(new Vector3(side * 0.35f, -0.3f, fore * 0.9f).normalized) * leg.LowerLength * shrink;
                Lay(leg.Upper, hip, knee, shrink, root.up);
                Lay(leg.Lower, knee, end, shrink, root.up);
                if (leg.Foot == null) continue;
                leg.Foot.SetPositionAndRotation(end, root.rotation);
                leg.Foot.localScale = Vector3.one * shrink;
            }
        }

        private static void Lay(Transform part, Vector3 from, Vector3 to, float thick, Vector3 up)
        {
            part.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, up) * Quaternion.Euler(90f, 0f, 0f));
            part.localScale = new Vector3(thick, (to - from).magnitude, thick);
        }
    }

    /// <summary>A loose piece of shell or rock: it flies, lands on the ground, lies there for a while and shrinks away. Drawn only.</summary>
    public class ShellDebris : MonoBehaviour
    {
        private Vector3 velocity, spin;
        private float goneAt, rest;
        private bool landed;

        public static ShellDebris Throw(Mesh mesh, Material material, Vector3 at, Vector3 size, Vector3 velocity, float seconds)
        {
            var go = new GameObject("Debris");
            go.transform.SetPositionAndRotation(at, Random.rotation);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            var d = go.AddComponent<ShellDebris>();
            d.velocity = velocity;
            d.spin = Random.onUnitSphere * 260f;
            d.goneAt = Time.time + seconds;
            d.rest = Mathf.Min(size.x, size.y) * 0.25f;
            return d;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!landed)
            {
                velocity += Physics.gravity * dt;
                Vector3 p = transform.position + velocity * dt;
                float ground = Land.Height(p.x, p.z) + rest;
                if (p.y <= ground && velocity.y < 0f)
                {
                    p.y = ground;
                    if (velocity.y < -5f) { velocity = new Vector3(velocity.x * 0.4f, -velocity.y * 0.25f, velocity.z * 0.4f); spin *= 0.4f; }
                    else landed = true;
                    Particles.Burst(Puff.Dust, p, Vector3.up, 4);
                }
                transform.position = p;
                transform.Rotate(spin * dt, Space.World);
            }
            if (Time.time < goneAt) return;
            transform.localScale *= Mathf.Clamp01(1f - 2.5f * dt);
            if (Time.time > goneAt + 1.5f) Destroy(gameObject);
        }
    }

    /// <summary>What a rolling animal needs to know about the ground and what stands on it.</summary>
    public static class Slopes
    {
        private const float SampleStep = 1.25f;
        private static readonly RaycastHit[] hits = new RaycastHit[24];

        /// <summary>Metres the ground falls per metre in this direction (below 0: it rises).</summary>
        public static float Fall(Vector3 at, Vector3 dir) => (Land.Height(at.x, at.z) - Land.Height(at.x + dir.x * 1.5f, at.z + dir.z * 1.5f)) / 1.5f;

        /// <summary>From here to there the ground only goes down: at least <paramref name="drop"/> metres, without a cliff or a bump on the way.</summary>
        public static bool CleanRun(Vector3 from, Vector3 to, float drop)
        {
            Vector3 way = to - from;
            way.y = 0f;
            float length = way.magnitude, start = Land.Height(from.x, from.z), before = start, lowest = start;
            if (length < 1f || start - Land.Height(to.x, to.z) < drop) return false;
            way /= length;
            for (float d = SampleStep; d < length; d += SampleStep)
            {
                float h = Land.Height(from.x + way.x * d, from.z + way.z * d);
                if (before - h > SampleStep || h - lowest > 0.6f) return false;
                before = h;
                lowest = Mathf.Min(lowest, h);
            }
            return true;
        }

        /// <summary>The way down from here (any way on flat ground).</summary>
        public static Vector3 Downhill(Vector3 at)
        {
            Vector3 best = Vector3.forward;
            float most = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                float fall = Land.Height(at.x, at.z) - Land.Height(at.x + d.x * 8f, at.z + d.z * 8f);
                if (fall > most) { most = fall; best = d; }
            }
            return best;
        }

        /// <summary>Moves over the walkable ground this frame. True: it hardly got anywhere (the ground ends here).</summary>
        public static bool Move(Creature c, Vector3 dir, float speed, float dt)
        {
            NavMeshAgent agent = c.Agent;
            if (!agent.enabled || !agent.isOnNavMesh) return true;
            Vector3 before = c.transform.position;
            agent.Move(dir * speed * dt);
            return speed * dt > 0.02f && Senses.Flat(c.transform.position - before) < speed * dt * 0.25f;
        }

        /// <summary>A living contractor within reach of it, on the ground beside it.</summary>
        public static bool Touches(Creature c, ICreatureTarget t, float reach, float height)
        {
            if (t == null || !t.Alive || t.Transform == null) return false;
            Vector3 d = t.Transform.position - c.transform.position;
            return Senses.Flat(d) < reach && d.y < height && d.y > -1.5f;
        }

        /// <summary>The side of its path a contractor stands on: that's where they are knocked, never along with it.</summary>
        public static Vector3 Aside(Vector3 from, Vector3 dir, ICreatureTarget t)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            return Vector3.Dot(t.Transform.position - from, right) >= 0f ? right : -right;
        }

        /// <summary>Everybody's machine: shakes the view of the player here by how close it is.</summary>
        public static void Shake(Vector3 at, float reach, float amount)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;
            float near = 1f - Senses.Flat(gm.Player.transform.position - at) / reach;
            if (near > 0f) gm.Player.Shake(amount * near);
        }

        /// <summary>A high place to stand between <paramref name="min"/> and <paramref name="max"/> metres away; with <paramref name="prey"/>, one with a clean run down to it.</summary>
        public static bool Perch(Vector3 near, float min, float max, Vector3? prey, out Vector3 spot)
        {
            spot = default;
            float best = 0f;
            int region = Regions.At(near);
            for (int i = 0; i < 26; i++)
            {
                float a = Random.value * Mathf.PI * 2f, d = Random.Range(min, max);
                var p = new Vector3(near.x + Mathf.Cos(a) * d, 0f, near.z + Mathf.Sin(a) * d);
                p.y = Land.Height(p.x, p.z);
                if (p.y < 3f || Regions.At(p) != region) continue;
                float score = Mathf.Min(p.y, 9f) - d * 0.06f;
                if (prey.HasValue)
                {
                    float far = Senses.Flat(prey.Value - p);
                    if (far < 10f || far > 42f || !CleanRun(p, prey.Value, 2f)) continue;
                }
                if (score <= best || !NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
                best = score;
                spot = hit.position;
            }
            return best > 0f;
        }

        /// <summary>
        /// Something big and upright (rock, an arch leg, a cliff) stands in the way within <paramref name="reach"/>. Lamp posts, plants,
        /// contractors, animals and the buggy don't count.
        /// </summary>
        public static bool Blocked(Creature c, Vector3 dir, float reach, float radius, float height, out Vector3 point)
        {
            Vector3 from = c.transform.position + Vector3.up * height;
            point = from + dir * reach;
            int n = Physics.SphereCastNonAlloc(from, radius, dir, hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                if (h.distance >= nearest || !IsRock(h.collider)) continue;
                if (h.distance <= 0f) // it touches already: only what lies ahead counts
                {
                    if (h.collider is MeshCollider || Vector3.Dot(h.collider.bounds.center - from, dir) <= 0f) continue;
                    h.point = h.collider.ClosestPoint(from);
                }
                else if (h.normal.y > 0.55f) continue; // a slope to roll up
                nearest = h.distance;
                point = h.point;
            }
            return nearest < float.MaxValue;
        }

        /// <summary>Stone that stands still: the ground, or a solid upright thing at least 2 m tall and nearly a metre thick.</summary>
        public static bool IsRock(Collider c)
        {
            if (c == null || c.isTrigger || c.attachedRigidbody != null || c is CharacterController) return false;
            if (c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<SoftPlant>() != null) return false;
            if (c is MeshCollider) return true;
            Vector3 s = c.bounds.size;
            return s.y >= 2f && Mathf.Min(s.x, s.z) >= 0.9f;
        }

        /// <summary>Everybody's machine: plants in the way of a rolling ball bend.</summary>
        public static void Flatten(Vector3 at, float radius, Vector3 dir)
        {
            foreach (SoftPlant p in SoftPlant.All)
            {
                Vector3 d = p.transform.position - at;
                if (d.x * d.x + d.z * d.z < radius * radius) p.Push(dir, 1f);
            }
        }
    }
}
