using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>A weak point to create on a model, in body-pivot space.</summary>
    public struct WeakSpec
    {
        public Vector3 Position;
        public float Diameter;
        public bool Always;
        public float Health;
        public Color Colour;
        /// <summary>The Kiter's gas bladder (see WeakPoint.Bladder).</summary>
        public bool Bladder;
    }

    /// <summary>What a model builder hands back to Creature.Build.</summary>
    public class CreatureModel
    {
        public CreatureRig Rig;
        public readonly List<WeakSpec> Weak = new List<WeakSpec>();
        /// <summary>Invisible armour colliders: centre and size in body-pivot space.</summary>
        public readonly List<(Vector3 centre, Vector3 size)> Armor = new List<(Vector3, Vector3)>();
    }

    /// <summary>Colours for one creature (already adjusted for variants and gilded).</summary>
    public struct CreatureLook
    {
        public Color Main, Second, Dark, Limb, Bone, Eye;
        public bool Gold, Leader;
    }

    /// <summary>
    /// Builds the low-poly creature bodies in code (see docs/art/CREATURES.md for the design sheets).
    /// Every model is built at its nominal size and scaled by k to the creature's actual size.
    /// Coordinates are in the body pivot's space (the pivot sits at half the hitbox height).
    /// </summary>
    public static class CreatureModels
    {
        private static float k = 1f;
        private static bool gold;

        private static readonly Color Cyan = new Color(0.3f, 1f, 0.85f);
        private static readonly Color SacOrange = new Color(1f, 0.45f, 0.2f);

        public static CreatureLook LookFor(CreatureData data, CreatureVariant variant, bool rare, bool leader)
        {
            Color main = data.colour;
            var look = new CreatureLook { Leader = leader, Gold = rare, Eye = new Color(1f, 0.8f, 0.3f), Bone = new Color(0.78f, 0.72f, 0.6f) };
            switch (data.role)
            {
                case CreatureRole.Tank:
                    look.Main = new Color(0.5f, 0.32f, 0.2f);
                    look.Second = new Color(0.31f, 0.48f, 0.43f);   // verdigris
                    look.Dark = new Color(0.22f, 0.18f, 0.16f);
                    look.Limb = new Color(0.25f, 0.2f, 0.17f);
                    break;
                case CreatureRole.Ambusher:
                    look.Main = new Color(0.16f, 0.2f, 0.16f);
                    look.Second = new Color(0.5f, 0.48f, 0.4f);     // pale belly
                    look.Dark = new Color(0.06f, 0.05f, 0.05f);
                    look.Limb = new Color(0.35f, 0.33f, 0.28f);
                    look.Eye = new Color(0.55f, 1f, 0.45f);
                    break;
                case CreatureRole.Thief:
                    look.Main = new Color(0.44f, 0.38f, 0.48f);   // dusty violet-grey
                    look.Second = new Color(0.72f, 0.67f, 0.6f);  // pale belly
                    look.Dark = new Color(0.16f, 0.13f, 0.17f);
                    look.Limb = new Color(0.22f, 0.19f, 0.23f);
                    look.Eye = new Color(0.6f, 0.85f, 1f);
                    break;
                case CreatureRole.Grazer:
                    look.Main = KiterModel.Teal;
                    look.Second = new Color(0.92f, 0.85f, 0.69f);   // cream belly
                    look.Dark = new Color(0.18f, 0.35f, 0.37f);
                    look.Limb = new Color(0.29f, 0.23f, 0.35f);     // plum legs
                    look.Eye = new Color(0.4f, 0.22f, 0.45f);        // soft violet: gentle, not glowing
                    break;
                case CreatureRole.Camouflage:
                    look.Main = new Color(0.42f, 0.55f, 0.28f);
                    look.Second = new Color(0.62f, 0.6f, 0.32f);
                    look.Dark = new Color(0.27f, 0.36f, 0.2f);
                    look.Limb = new Color(0.34f, 0.44f, 0.24f);
                    look.Eye = new Color(0.08f, 0.06f, 0.05f);
                    break;
                case CreatureRole.Stalker:
                    look.Main = new Color(0.11f, 0.08f, 0.15f);      // dark violet-black
                    look.Second = new Color(0.17f, 0.12f, 0.21f);
                    look.Dark = new Color(0.07f, 0.05f, 0.1f);
                    look.Limb = new Color(0.09f, 0.065f, 0.125f);
                    look.Eye = new Color(1f, 0.42f, 0.34f);          // coral
                    break;
                case CreatureRole.Boss when data == Content.BullKiter:
                    look.Main = KiterModel.BullTeal;                 // an old bull: a deeper teal than the herd, more gold
                    look.Second = new Color(0.9f, 0.76f, 0.49f);
                    look.Dark = new Color(0.12f, 0.27f, 0.31f);
                    look.Limb = new Color(0.2f, 0.145f, 0.29f);
                    look.Bone = new Color(0.93f, 0.69f, 0.23f);      // the crest
                    look.Eye = new Color(1f, 0.45f, 0.2f);
                    break;
                case CreatureRole.Boss:
                    look.Main = new Color(0.45f, 0.17f, 0.1f);
                    look.Second = new Color(0.36f, 0.13f, 0.09f);
                    look.Dark = new Color(0.22f, 0.09f, 0.07f);
                    look.Limb = new Color(0.3f, 0.12f, 0.08f);
                    look.Bone = new Color(0.86f, 0.8f, 0.68f);
                    look.Eye = new Color(1f, 0.15f, 0.1f);
                    break;
                default: // Scuttler
                    look.Main = Color.Lerp(main, new Color(0.75f, 0.42f, 0.2f), 0.6f);
                    look.Second = Color.Lerp(main, new Color(0.62f, 0.33f, 0.16f), 0.6f);
                    look.Dark = new Color(0.22f, 0.14f, 0.1f);
                    look.Limb = new Color(0.14f, 0.11f, 0.1f);
                    break;
            }

            SpeciesKits.For(data)?.Colours(ref look);

            if (variant == CreatureVariant.Armored)
            {
                look.Main = Color.Lerp(look.Main, new Color(0.5f, 0.52f, 0.56f), 0.5f);
                look.Second = Color.Lerp(look.Second, new Color(0.45f, 0.47f, 0.5f), 0.5f);
            }
            if (variant == CreatureVariant.Frenzied)
            {
                look.Main = Color.Lerp(look.Main, new Color(0.6f, 0.1f, 0.08f), 0.4f);
                look.Eye = new Color(1f, 0.15f, 0.1f);
            }
            if (rare)
            {
                look.Main = new Color(1f, 0.78f, 0.2f);
                look.Second = new Color(0.9f, 0.65f, 0.15f);
            }
            return look;
        }

        public static CreatureModel Build(CreatureData data, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            using var hide = PropKit.Use(Surface.Organic);
            var rig = root.gameObject.AddComponent<CreatureRig>();
            rig.Body = body;
            var model = new CreatureModel { Rig = rig };
            gold = look.Gold;
            SpeciesKit species = SpeciesKits.For(data);
            if (species != null) species.BuildBody(model, root, body, size, look);
            else switch (data.role)
            {
                case CreatureRole.Tank: Rustback(model, root, body, size, look); break;
                case CreatureRole.Ambusher: Lurker(model, root, body, size, look); break;
                case CreatureRole.Boss when data == Content.BullKiter: BullKiter(model, root, body, size, look); break;
                case CreatureRole.Boss: BurrowMother(model, root, body, size, look); break;
                case CreatureRole.Thief: Siphon(model, root, body, size, look); break;
                case CreatureRole.Grazer: Kiter(model, root, body, size, look); break;
                case CreatureRole.Stalker: StalkerBody.Build(model, root, body, size, look); break;
                case CreatureRole.Camouflage: Chameleon(model, root, body, size, look); break;
                default: Scuttler(model, root, body, size, look); break;
            }
            rig.Finish();
            return model;
        }

        // ---------- Helpers (all positions and sizes scaled by k) ----------

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * k;

        private static GameObject P(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Color colour, Vector3 euler = default, bool glow = false)
            => PropKit.Piece(parent, mesh, pos, scale, colour, euler, glow);

        /// <summary>A piece in the creature's main colour (glows when gilded).</summary>
        private static GameObject Shell(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Color colour, Vector3 euler = default)
            => PropKit.Piece(parent, mesh, pos, scale, colour, euler, gold);

        private static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            return t;
        }

        private static void Eyes(Transform head, Vector3 pos, float size, CreatureLook look)
        {
            // A softer glow, so amber still reads as amber instead of blowing out to white.
            Mesh m = LowPoly.Blob(6, 3);
            Material eye = EyeMaterial(look.Eye);
            P(head, m, new Vector3(-pos.x, pos.y, pos.z), Vector3.one * size, look.Eye).GetComponent<Renderer>().sharedMaterial = eye;
            P(head, m, pos, Vector3.one * size, look.Eye).GetComponent<Renderer>().sharedMaterial = eye;
        }

        private static readonly System.Collections.Generic.Dictionary<Color, Material> eyeMaterials =
            new System.Collections.Generic.Dictionary<Color, Material>();

        /// <summary>
        /// Eyes shine through the fog (Toon _FogResist): at night you see pairs of points out in the haze long before
        /// you can make out the body. The glow stays soft so amber still reads as amber.
        /// </summary>
        public static Material EyeMaterial(Color colour)
        {
            if (eyeMaterials.TryGetValue(colour, out Material m) && m != null) return m;
            m = new Material(WorldPalette.Instance.Get(colour, true, 0.45f)) { name = "CreatureEye" };
            m.SetColor("_EmissionColor", colour * 0.95f);
            m.SetFloat("_FogResist", 0.8f);
            eyeMaterials[colour] = m;
            return m;
        }

        private static void Weak(CreatureModel model, Vector3 pos, float diameter, Color colour, bool always = false, float health = 0f)
            => model.Weak.Add(new WeakSpec { Position = pos, Diameter = diameter, Colour = colour, Always = always, Health = health });

        // =====================================================================
        // Scuttler: a rust tick the size of a dog
        // =====================================================================
        private static void Scuttler(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            k = size.z / 1.1f;
            CreatureRig rig = model.Rig;

            P(body, LowPoly.Blob(8, 4), V(0f, -0.02f, 0f), V(0.78f, 0.26f, 0.95f), look.Dark);
            Mesh dome = LowPoly.Dome(8, 2);
            Shell(body, dome, V(0f, 0f, -0.3f), V(0.78f, 0.34f, 0.52f), look.Main);
            Shell(body, dome, V(0f, 0.02f, 0f), V(0.92f, 0.44f, 0.56f), look.Second);
            Shell(body, dome, V(0f, 0f, 0.27f), V(0.76f, 0.34f, 0.46f), look.Main);
            Mesh spike = LowPoly.Limb(4, 0f);
            P(body, spike, V(0.2f, 0.15f, -0.05f), V(0.06f, 0.12f, 0.06f), look.Dark, new Vector3(-20f, 0f, -15f));
            P(body, spike, V(-0.2f, 0.15f, -0.05f), V(0.06f, 0.12f, 0.06f), look.Dark, new Vector3(-20f, 0f, 15f));

            Transform head = Pivot(body, "Head", V(0f, -0.02f, 0.5f));
            P(head, LowPoly.Blob(7, 4), V(0f, 0f, 0.03f), V(0.36f, 0.2f, 0.26f), look.Dark * 1.5f);
            Eyes(head, V(0.09f, 0.06f, 0.13f), 0.07f * k, look);
            rig.Head = head;

            // Mandibles: hooked, pointing forward and in; they spread wide for the tell.
            for (int s = -1; s <= 1; s += 2)
            {
                Transform jaw = Pivot(head, "Mandible", V(s * 0.1f, -0.04f, 0.12f), new Vector3(0f, -s * 14f, 0f));
                P(jaw, spike, Vector3.zero, V(0.06f, 0.24f, 0.06f), look.Bone * 0.8f, new Vector3(90f, 0f, 0f));
                rig.AddJaw(jaw, new Vector3(0f, s * 50f, 0f));
            }

            if (look.Leader)
                P(body, LowPoly.Blob(5, 3), V(0f, 0.24f, 0.02f), V(0.07f, 0.24f, 0.4f), new Color(1f, 0.5f, 0.1f), default, true);

            // Six legs, splayed like a spider's, knees high. Tripod gait: L-front, R-middle, L-back step together.
            float[] hipZ = { 0.28f, 0f, -0.28f };
            float[] footZ = { 0.6f, 0.03f, -0.52f };
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 3; i++)
            {
                Transform hip = Pivot(body, "Hip", V(s * 0.33f, -0.04f, hipZ[i]));
                int group = ((s < 0 ? 0 : 1) + i) % 2;
                rig.AddLeg(hip, 0.38f * k, 0.48f * k, 0.065f * k, look.Limb, V(s * 0.74f, 0f, footZ[i]),
                    new Vector3(s * 0.6f, 1f, 0f), group, i == 0);
            }

            Weak(model, V(0f, -0.1f, 0.46f), 0.28f * k, Cyan);
            rig.StepHeight = 0.12f * k;
            rig.StepDuration = 0.1f;
            rig.StepThreshold = 0.2f * k;
            rig.SwayAmount = 8f;
        }

        // =====================================================================
        // Rustback: it eats scrap metal, and it wears what it eats
        // =====================================================================
        private static void Rustback(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            k = size.z / 2.4f;
            CreatureRig rig = model.Rig;
            Color plate = new Color(0.34f, 0.3f, 0.29f);

            P(body, LowPoly.Blob(10, 5), V(0f, -0.08f, 0f), V(1.45f, 0.8f, 2.0f), look.Dark);
            Mesh dome = LowPoly.Dome(9, 3);
            Shell(body, dome, V(0f, 0.02f, 0.58f), V(1.6f, 1.0f, 1.0f), look.Main);
            Shell(body, dome, V(0f, 0.08f, 0f), V(1.85f, 1.15f, 1.25f), Color.Lerp(look.Main, look.Second, 0.55f));
            Shell(body, dome, V(0f, 0.02f, -0.62f), V(1.6f, 0.95f, 1.0f), look.Main);
            // The middle plate is oxidised teal (verdigris); a ridge of rivet spikes runs along the top.
            Mesh spike = LowPoly.Limb(5, 0f);
            foreach (float z in new[] { -0.62f, -0.2f, 0.22f, 0.6f })
                P(body, spike, V(0f, z == -0.2f || z == 0.22f ? 0.6f : 0.48f, z), V(0.16f, 0.28f, 0.16f), look.Dark);

            Transform head = Pivot(body, "Head", V(0f, -0.12f, 1.0f));
            P(head, LowPoly.Blob(8, 4), V(0f, 0f, 0.15f), V(0.75f, 0.6f, 0.62f), look.Dark * 1.2f);
            // The ram plate (armour) and two short horns.
            P(head, LowPoly.Blob(7, 3, 0.1f, 9), V(0f, 0.14f, 0.42f), V(1.25f, 0.78f, 0.3f), plate);
            P(head, spike, V(-0.32f, 0.3f, 0.5f), V(0.15f, 0.38f, 0.15f), look.Bone, new Vector3(55f, 0f, 10f));
            P(head, spike, V(0.32f, 0.3f, 0.5f), V(0.15f, 0.38f, 0.15f), look.Bone, new Vector3(55f, 0f, -10f));
            Eyes(head, V(0.48f, 0.02f, 0.38f), 0.1f * k, look);
            // Lower jaw: hangs open for the roar.
            Transform jaw = Pivot(head, "Jaw", V(0f, -0.22f, 0.18f));
            P(jaw, LowPoly.Blob(6, 3), V(0f, -0.05f, 0.18f), V(0.6f, 0.2f, 0.42f), look.Dark);
            rig.AddJaw(jaw, new Vector3(28f, 0f, 0f));
            rig.Head = head;

            if (look.Leader)
                P(head, spike, V(0f, 0.55f, 0.35f), V(0.2f, 0.5f, 0.2f), new Color(1f, 0.5f, 0.1f), new Vector3(-20f, 0f, 0f), true);

            // Four short, thick legs; diagonal pairs move together. The front-left paws the ground in the tell.
            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Pivot(body, "Hip", V(s * 0.58f, -0.2f, f * 0.65f));
                int group = (s * f) > 0 ? 0 : 1;
                rig.AddLeg(hip, 0.34f * k, 0.36f * k, 0.28f * k, look.Limb, V(s * 0.82f, 0f, f * 0.78f),
                    new Vector3(s * 0.4f, 0.2f, 0.8f), group, s < 0 && f > 0, LowPoly.Blob(6, 3), V(0.32f, 0.16f, 0.36f));
            }

            Weak(model, V(0f, -0.38f, 1.18f), 0.5f * k, Cyan);
            model.Armor.Add((V(0f, 0.04f, 1.42f), V(1.25f, 0.72f, 0.3f)));
            model.Armor.Add((V(0f, 0.6f, -0.05f), V(1.75f, 0.3f, 2.0f)));
            rig.StepHeight = 0.18f * k;
            rig.StepDuration = 0.26f;
            rig.StepThreshold = 0.32f * k;
            rig.SwayAmount = 5f;
        }

        // =====================================================================
        // Pipe Lurker: a lamprey-mouthed eel
        // =====================================================================
        private static void Lurker(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            k = size.z / 1.6f;
            CreatureRig rig = model.Rig;

            P(body, LowPoly.Blob(8, 4), V(0f, 0f, -0.1f), V(0.5f, 0.42f, 0.78f), look.Main);
            P(body, LowPoly.Blob(6, 3), V(0f, -0.12f, -0.1f), V(0.36f, 0.18f, 0.6f), look.Second);
            Mesh gland = LowPoly.Blob(6, 3);
            P(body, gland, V(0.24f, 0.05f, -0.12f), V(0.08f, 0.12f, 0.16f), new Color(0.3f, 0.9f, 0.4f), default, true);
            P(body, gland, V(-0.24f, 0.05f, -0.12f), V(0.08f, 0.12f, 0.16f), new Color(0.3f, 0.9f, 0.4f), default, true);

            Transform head = Pivot(body, "Head", V(0f, 0.02f, 0.28f));
            Shell(head, LowPoly.Blob(8, 4), V(0f, 0f, 0.12f), V(0.56f, 0.46f, 0.56f), look.Main);
            P(head, LowPoly.Blob(6, 3), V(0f, -0.12f, 0.1f), V(0.42f, 0.2f, 0.42f), look.Second);
            // The round lamprey mouth: a pale ring, a black throat, four rows of hooked teeth.
            P(head, LowPoly.Limb(10, 1f), V(0f, 0f, 0.34f), V(0.44f, 0.1f, 0.44f), look.Second * 0.8f, new Vector3(90f, 0f, 0f));
            P(head, LowPoly.Blob(8, 3), V(0f, 0f, 0.43f), V(0.32f, 0.32f, 0.05f), new Color(0.03f, 0.02f, 0.02f));
            Mesh tooth = LowPoly.Limb(4, 0f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                Vector3 radial = Quaternion.Euler(0f, 0f, a) * Vector3.right;
                Transform jaw = Pivot(head, "Teeth", V(0f, 0f, 0.44f) + radial * 0.17f * k, new Vector3(0f, 0f, a));
                for (int t = -1; t <= 1; t += 2)
                    P(jaw, tooth, new Vector3(0f, t * 0.05f * k, 0f), V(0.045f, 0.13f, 0.045f), look.Bone, new Vector3(0f, 45f, 90f));
                rig.AddJaw(jaw, new Vector3(0f, 65f, 0f));
            }
            Eyes(head, V(0.2f, 0.15f, 0.26f), 0.055f * k, look);
            rig.Head = head;

            // Small hooked claws behind the head.
            for (int s = -1; s <= 1; s += 2)
            {
                P(body, tooth, V(s * 0.24f, -0.1f, 0.22f), V(0.05f, 0.24f, 0.05f), look.Limb, new Vector3(150f, 0f, s * 15f));
                P(body, tooth, V(s * 0.22f, -0.12f, -0.28f), V(0.05f, 0.2f, 0.05f), look.Limb, new Vector3(150f, 0f, s * 15f));
            }

            // The tail: five segments that follow the head (built on the root, placed by the rig every frame).
            float[] widths = { 0.46f, 0.4f, 0.33f, 0.26f, 0.18f };
            for (int i = 0; i < widths.Length; i++)
            {
                Transform seg = Pivot(root, "Tail" + i, Vector3.zero);
                Shell(seg, LowPoly.Blob(8, 3), Vector3.zero, V(widths[i], widths[i] * 0.8f, 0.46f), look.Main);
                P(seg, LowPoly.Blob(6, 3), V(0f, -widths[i] * 0.25f, 0f), V(widths[i] * 0.7f, widths[i] * 0.35f, 0.4f), look.Second);
                rig.Chain.Add(seg);
            }
            rig.ChainSpacing = 0.34f * k;

            Weak(model, V(0f, 0.02f, 0.72f), 0.28f * k, Cyan);
            rig.SwayAmount = 12f;
        }

        // =====================================================================
        // Siphon: a lanky thief with big ears and a throat pouch (glows gold when it's carrying your loot)
        // =====================================================================
        private static void Siphon(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            k = size.z / 0.9f;
            CreatureRig rig = model.Rig;

            Shell(body, LowPoly.Blob(8, 4), V(0f, 0.05f, 0f), V(0.36f, 0.3f, 0.62f), look.Main);
            P(body, LowPoly.Blob(7, 3), V(0f, -0.05f, 0.03f), V(0.28f, 0.17f, 0.5f), look.Second);
            Mesh fin = LowPoly.Limb(4, 0f);
            for (int i = 0; i < 3; i++) // a crest of bristles along the back
                P(body, fin, V(0f, 0.17f, 0.12f - i * 0.14f), V(0.04f, 0.14f - i * 0.02f, 0.08f), look.Dark, new Vector3(-30f, 0f, 0f));

            Transform head = Pivot(body, "Head", V(0f, 0.12f, 0.36f));
            Shell(head, LowPoly.Blob(7, 4), V(0f, 0f, 0.06f), V(0.22f, 0.19f, 0.24f), look.Main);
            P(head, LowPoly.Limb(5, 0.25f), V(0f, -0.03f, 0.14f), V(0.11f, 0.24f, 0.09f), look.Dark, new Vector3(95f, 0f, 0f)); // long snout
            for (int s = -1; s <= 1; s += 2)
                P(head, fin, V(s * 0.08f, 0.08f, 0.0f), V(0.07f, 0.24f, 0.03f), look.Main * 0.9f, new Vector3(-25f, 0f, s * -28f)); // big ears
            Eyes(head, V(0.07f, 0.04f, 0.13f), 0.045f * k, look);
            rig.Head = head;

            // Four long, thin legs; diagonal pairs.
            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Pivot(body, "Hip", V(s * 0.14f, -0.04f, f * 0.2f));
                rig.AddLeg(hip, 0.3f * k, 0.36f * k, 0.045f * k, look.Limb, V(s * 0.27f, 0f, f * 0.34f),
                    new Vector3(s * 0.3f, 1f, f * 0.5f), (s * f) > 0 ? 0 : 1, false);
            }

            // A bushy tail that follows.
            foreach (float w in new[] { 0.14f, 0.11f, 0.07f })
            {
                Transform seg = Pivot(root, "Tail", Vector3.zero);
                Shell(seg, LowPoly.Blob(6, 3), Vector3.zero, V(w, w, 0.2f), look.Main * 0.85f);
                rig.Chain.Add(seg);
            }
            rig.ChainSpacing = 0.17f * k;

            // The throat pouch: where stolen loot goes. It's the weak point, lit while it's full.
            Weak(model, V(0f, -0.07f, 0.32f), 0.2f * k, new Color(1f, 0.78f, 0.25f));
            rig.StepHeight = 0.1f * k;
            rig.StepDuration = 0.08f;
            rig.StepThreshold = 0.15f * k;
            rig.SwayAmount = 14f;
        }

        // =====================================================================
        // Kiter: a gentle grazer on stilt legs, a golden balloon floating above (Region 1). KiterModel has the real body; this
        // one stands in when the models aren't in the library.
        // =====================================================================
        private static void Kiter(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            if (KiterModel.Ready(false)) { KiterModel.Build(model, root, body, size, look, false); return; }
            k = size.y / 2.2f;
            CreatureRig rig = model.Rig;
            Color bladderColour = KiterModel.BagGold;

            // A small round body, cream underneath.
            Shell(body, LowPoly.Blob(8, 4), V(0f, 0f, 0f), V(0.46f, 0.36f, 0.78f), look.Main);
            P(body, LowPoly.Blob(7, 3), V(0f, -0.1f, 0.02f), V(0.36f, 0.2f, 0.62f), look.Second);
            P(body, LowPoly.Blob(6, 3), V(0f, 0.02f, -0.42f), V(0.12f, 0.1f, 0.2f), look.Dark); // a short tail stub

            // The tether: a thin stalk from the back up to the bladder (the bladder itself is the weak point, below).
            Mesh stalk = LowPoly.Limb(5, 0.5f);
            P(body, stalk, V(0f, 0.14f, -0.1f), V(0.07f, 0.34f, 0.07f), look.Dark);
            P(body, LowPoly.Blob(6, 3), V(0f, 0.16f, -0.1f), V(0.2f, 0.07f, 0.2f), look.Dark);

            // A long neck that tilts up and forward; the head sits level at its tip. The lookout raises the neck (KiterBody).
            Transform neck = Pivot(body, "Neck", V(0f, 0.1f, 0.34f), new Vector3(39f, 0f, 0f));
            P(neck, LowPoly.Limb(5, 0.6f), Vector3.zero, V(0.11f, 0.6f, 0.11f), look.Main);
            Transform head = Pivot(neck, "Head", V(0f, 0.6f, 0f), new Vector3(-27f, 0f, 0f));
            Shell(head, LowPoly.Blob(7, 4), V(0f, 0f, 0.1f), V(0.2f, 0.18f, 0.3f), look.Main);
            P(head, LowPoly.Blob(6, 3), V(0f, -0.04f, 0.26f), V(0.12f, 0.1f, 0.14f), look.Second); // a soft, blunt muzzle
            Eyes(head, V(0.085f, 0.04f, 0.14f), 0.06f * k, look);
            Mesh ear = LowPoly.Limb(4, 0f);
            for (int s = -1; s <= 1; s += 2)
                P(head, ear, V(s * 0.08f, 0.1f, 0.02f), V(0.05f, 0.16f, 0.025f), look.Dark, new Vector3(-10f, 0f, s * -35f)); // small leaf ears
            rig.Head = head;

            // Four very long, thin legs; a slow, high-stepping gait (diagonal pairs).
            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Pivot(body, "Hip", V(s * 0.17f, -0.12f, f * 0.28f));
                rig.AddLeg(hip, 0.56f * k, 0.6f * k, 0.04f * k, look.Limb, V(s * 0.4f, 0f, f * 0.46f),
                    new Vector3(s * 0.2f, 0.6f, f * 0.8f), (s * f) > 0 ? 0 : 1, false, LowPoly.Blob(5, 3), V(0.1f, 0.04f, 0.13f));
            }
            rig.StepHeight = 0.34f * k;
            rig.StepDuration = 0.34f;
            rig.StepThreshold = 0.46f * k;
            rig.SwayAmount = 3f;

            // The bladder: a round golden glow above the back. A hit pops it (and drops the animal).
            model.Weak.Add(new WeakSpec { Position = V(0f, 0.68f, -0.1f), Diameter = 0.85f * k, Colour = bladderColour, Always = true, Bladder = true });

            var kiter = root.gameObject.AddComponent<KiterBody>();
            kiter.Neck = neck;
            kiter.Rig = rig;
        }

        // =====================================================================
        // Bull Kiter: a 6 m Kiter with two bladders, thick legs and a crest (Region 1's boss; BullKiterBody)
        // =====================================================================
        private static void BullKiter(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            if (KiterModel.Ready(true)) { KiterModel.Build(model, root, body, size, look, true); return; }
            k = size.y / 2.2f;
            CreatureRig rig = model.Rig;
            Color bladderColour = KiterModel.BagGold;

            Shell(body, LowPoly.Blob(9, 5), V(0f, 0f, 0f), V(0.6f, 0.46f, 0.86f), look.Main);
            P(body, LowPoly.Blob(8, 3), V(0f, -0.13f, 0.02f), V(0.48f, 0.24f, 0.68f), look.Second);
            P(body, LowPoly.Blob(7, 4), V(0f, 0.08f, 0.28f), V(0.5f, 0.4f, 0.36f), look.Main); // heavy shoulders
            P(body, LowPoly.Blob(6, 3), V(0f, 0.02f, -0.48f), V(0.16f, 0.13f, 0.26f), look.Dark);

            // Two tethers for two bladders.
            Mesh stalk = LowPoly.Limb(5, 0.5f);
            for (int s = -1; s <= 1; s += 2)
                P(body, stalk, V(s * 0.1f, 0.18f, -0.14f), V(0.08f, 0.36f, 0.08f), look.Dark, new Vector3(0f, 0f, s * -28f));

            Transform neck = Pivot(body, "Neck", V(0f, 0.12f, 0.38f), new Vector3(46f, 0f, 0f));
            P(neck, LowPoly.Limb(6, 0.6f), Vector3.zero, V(0.2f, 0.6f, 0.2f), look.Main);
            Transform head = Pivot(neck, "Head", V(0f, 0.6f, 0f), new Vector3(-32f, 0f, 0f));
            Shell(head, LowPoly.Blob(7, 4), V(0f, 0f, 0.1f), V(0.28f, 0.24f, 0.36f), look.Main);
            P(head, LowPoly.Blob(6, 3), V(0f, -0.06f, 0.29f), V(0.18f, 0.14f, 0.18f), look.Second);
            Eyes(head, V(0.12f, 0.04f, 0.17f), 0.055f * k, look);

            // The crest: a row of amber blades over the head and down the neck.
            Mesh blade = LowPoly.Limb(4, 0f);
            for (int i = 0; i < 4; i++)
                P(head, blade, V(0f, 0.09f, 0.16f - i * 0.09f), V(0.04f, 0.16f + i * 0.035f, 0.09f), look.Bone, new Vector3(-20f - i * 12f, 0f, 0f));
            for (int i = 0; i < 3; i++)
                P(neck, blade, V(0f, 0.42f - i * 0.14f, -0.07f), V(0.035f, 0.17f - i * 0.02f, 0.08f), look.Bone, new Vector3(-65f, 0f, 0f));
            rig.Head = head;

            // Thick legs, the same slow high step.
            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Pivot(body, "Hip", V(s * 0.23f, -0.12f, f * 0.3f));
                P(hip, LowPoly.Blob(6, 3), Vector3.zero, V(0.2f, 0.2f, 0.2f), look.Main);
                rig.AddLeg(hip, 0.56f * k, 0.6f * k, 0.11f * k, look.Limb, V(s * 0.48f, 0f, f * 0.5f),
                    new Vector3(s * 0.2f, 0.6f, f * 0.8f), (s * f) > 0 ? 0 : 1, false, LowPoly.Blob(6, 3), V(0.19f, 0.07f, 0.23f));
            }
            rig.StepHeight = 0.26f * k;
            rig.StepDuration = 0.3f;
            rig.StepThreshold = 0.36f * k;
            rig.SwayAmount = 3f;

            // The double bladder: always open to a weak-point hit, but too thick to pop.
            for (int s = -1; s <= 1; s += 2)
                model.Weak.Add(new WeakSpec { Position = V(s * 0.3f, 0.67f, -0.16f), Diameter = 0.64f * k, Colour = bladderColour, Always = true });

            var bull = root.gameObject.AddComponent<BullKiterBody>();
            bull.Neck = neck;
        }

        // =====================================================================
        // Chameleon: long, flat and low, turret eyes, a curled tail; it takes the ground's colour (ChameleonBody)
        // =====================================================================
        internal static void Chameleon(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            k = size.z / 2.5f;
            CreatureRig rig = model.Rig;
            var camo = root.gameObject.AddComponent<ChameleonBody>();
            camo.Rig = rig;
            camo.Body = body;

            Shell(body, LowPoly.Blob(9, 5), V(0f, -0.02f, 0.12f), V(0.6f, 0.42f, 1.2f), look.Main);
            P(body, LowPoly.Blob(7, 3), V(0f, -0.15f, 0.12f), V(0.46f, 0.18f, 1f), look.Second);
            // Flat patches of slightly different skin along the back and flanks, and a low crest.
            Mesh patch = LowPoly.Blob(6, 3);
            P(body, patch, V(0.24f, 0.06f, 0.35f), V(0.14f, 0.2f, 0.34f), look.Second);
            P(body, patch, V(-0.24f, 0.05f, -0.05f), V(0.14f, 0.2f, 0.4f), look.Dark);
            P(body, patch, V(0.23f, 0.04f, -0.22f), V(0.12f, 0.18f, 0.28f), look.Dark);
            P(body, patch, V(-0.23f, 0.07f, 0.42f), V(0.12f, 0.16f, 0.26f), look.Second);
            Mesh spike = LowPoly.Limb(4, 0f);
            for (int i = 0; i < 6; i++)
                P(body, spike, V(0f, 0.15f, 0.55f - i * 0.18f), V(0.05f, 0.12f, 0.09f), look.Dark);

            Transform head = Pivot(body, "Head", V(0f, 0.02f, 0.76f));
            Shell(head, LowPoly.Blob(8, 4), V(0f, 0f, 0.08f), V(0.4f, 0.3f, 0.46f), look.Main);
            P(head, spike, V(0f, 0.08f, -0.02f), V(0.2f, 0.26f, 0.3f), look.Dark, new Vector3(-30f, 0f, 0f)); // casque
            Transform jaw = Pivot(head, "Jaw", V(0f, -0.1f, 0f));
            P(jaw, LowPoly.Blob(7, 3), V(0f, -0.01f, 0.17f), V(0.28f, 0.08f, 0.34f), look.Second);
            rig.AddJaw(jaw, new Vector3(34f, 0f, 0f));
            rig.Head = head;

            // Turret eyes: each turns on its own.
            for (int s = -1; s <= 1; s += 2)
            {
                Transform eye = Pivot(head, "TurretEye", V(s * 0.19f, 0.09f, 0.08f));
                P(eye, LowPoly.Blob(7, 4), Vector3.zero, Vector3.one * 0.17f * k, look.Second);
                GameObject pupil = P(eye, LowPoly.Blob(5, 3), V(0f, 0f, 0.085f), V(0.07f, 0.07f, 0.04f), look.Eye);
                camo.Eyes.Add(eye);
                camo.Pupils.Add(pupil.GetComponent<Renderer>());
            }

            // A tail in six joints that curls down at rest and up over its back to hiss.
            Transform joint = Pivot(body, "Tail", V(0f, -0.02f, -0.45f));
            for (int i = 0; i < 6; i++)
            {
                float thick = Mathf.Lerp(0.22f, 0.06f, i / 5f);
                P(joint, LowPoly.Limb(5, 0.75f), Vector3.zero, V(thick, 0.2f, thick), i % 2 == 0 ? look.Main : look.Dark, new Vector3(-90f, 0f, 0f));
                camo.Tail.Add(joint);
                if (i < 5) joint = Pivot(joint, "Tail", V(0f, 0f, -0.18f));
            }

            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Pivot(body, "Hip", V(s * 0.24f, -0.08f, f * 0.34f + 0.1f));
                rig.AddLeg(hip, 0.3f * k, 0.34f * k, 0.09f * k, look.Limb, V(s * 0.6f, 0f, f * 0.5f + 0.1f),
                    new Vector3(s * 0.7f, 1f, 0f), (s * f) > 0 ? 0 : 1, false, LowPoly.Blob(5, 3), V(0.13f, 0.05f, 0.14f));
            }
            rig.StepHeight = 0.14f * k;
            rig.StepDuration = 0.24f;
            rig.StepThreshold = 0.3f * k;
            rig.SwayAmount = 4f;

            Weak(model, V(0f, -0.14f, 0.82f), 0.22f * k, Cyan); // the throat, exposed when it hisses
        }

        // =====================================================================
        // Burrow Mother: the ground is her back
        // =====================================================================
        private static void BurrowMother(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            k = size.z / 5f;
            CreatureRig rig = model.Rig;

            P(body, LowPoly.Blob(12, 6, 0.1f, 7), V(0f, -0.15f, -0.2f), V(3.9f, 2.5f, 4.4f), look.Dark);
            Mesh dome = LowPoly.Dome(9, 3);
            Shell(body, dome, V(-0.9f, -0.35f, 0.5f), V(2.2f, 2.6f, 2.0f), look.Main);
            Shell(body, dome, V(0.9f, -0.35f, 0.3f), V(2.1f, 2.5f, 2.0f), look.Second);
            Shell(body, dome, V(0f, -0.25f, -1.1f), V(2.6f, 2.7f, 2.2f), look.Main);
            Shell(body, dome, V(0f, -0.7f, -2.1f), V(2.4f, 1.7f, 1.4f), look.Second);
            // Membranes under the egg sacs, and spikes along the rim.
            Vector3[] sacs = { V(-1f, 1.25f, -0.6f), V(1f, 1.25f, -0.6f), V(0f, 1.125f, -1.9f) };
            foreach (Vector3 s in sacs) P(body, dome, s + V(0f, -0.45f, 0f), V(1.6f, 0.7f, 1.6f), new Color(0.3f, 0.08f, 0.06f));
            Mesh spike = LowPoly.Limb(5, 0f);
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-150f, 150f, i / 6f) * Mathf.Deg2Rad;
                Vector3 p = V(Mathf.Sin(a) * 1.75f, 0.1f, Mathf.Cos(a) * 2.0f - 0.4f);
                P(body, spike, p, V(0.28f, 0.8f, 0.28f), look.Bone * 0.85f, new Vector3(Mathf.Cos(a) * 35f, 0f, -Mathf.Sin(a) * 35f));
            }

            Transform head = Pivot(body, "Head", V(0f, -0.4f, 2.0f));
            P(head, LowPoly.Blob(10, 5), V(0f, 0f, 0.3f), V(1.8f, 1.1f, 1.3f), look.Dark * 1.2f);
            Shell(head, dome, V(0f, 0.15f, 0.25f), V(1.95f, 1.0f, 1.25f), look.Main);
            Mesh pit = LowPoly.Blob(6, 3);
            foreach (Vector3 e in new[] { V(-0.35f, 0.12f, 0.88f), V(0.35f, 0.12f, 0.88f), V(-0.62f, 0.02f, 0.74f), V(0.62f, 0.02f, 0.74f) })
                P(head, pit, e, Vector3.one * 0.13f * k, look.Eye, default, true);
            Transform jaw = Pivot(head, "Jaw", V(0f, -0.35f, 0.15f));
            P(jaw, LowPoly.Blob(8, 3), V(0f, -0.05f, 0.45f), V(1.5f, 0.35f, 1.0f), look.Dark);
            foreach (float x in new[] { -0.5f, -0.18f, 0.18f, 0.5f })
                P(jaw, spike, V(x, 0.05f, 0.85f), V(0.1f, 0.28f, 0.1f), look.Bone);
            rig.AddJaw(jaw, new Vector3(28f, 0f, 0f));
            rig.Head = head;

            // Two huge shovel claws. They dig while she walks and rise for the slam.
            for (int s = -1; s <= 1; s += 2)
            {
                Transform shoulder = Pivot(body, "Shoulder", V(s * 1.55f, -0.35f, 1.5f));
                P(shoulder, LowPoly.Limb(6, 0.7f), Vector3.zero, V(0.5f, 1.4f, 0.5f), look.Limb, new Vector3(110f, s * -8f, 0f));
                Transform hand = Pivot(shoulder, "Claw", V(0f, -0.48f, 1.32f));
                Shell(hand, LowPoly.Blob(7, 3), Vector3.zero, V(0.65f, 0.42f, 0.55f), look.Main);
                foreach (float x in new[] { -0.2f, 0f, 0.2f })
                    P(hand, spike, V(x, -0.05f, 0.2f), V(0.15f, 0.75f, 0.15f), look.Bone, new Vector3(105f, 0f, 0f));
                rig.AddArm(shoulder, s > 0 ? 0f : Mathf.PI);
            }

            // A fringe of stubby legs.
            float[] zs = { 0.6f, -0.5f, -1.6f };
            for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < zs.Length; i++)
            {
                Transform hip = Pivot(body, "Hip", V(s * 1.7f, -0.75f, zs[i]));
                rig.AddLeg(hip, 0.42f * k, 0.48f * k, 0.32f * k, look.Limb, V(s * 2.15f, 0f, zs[i]),
                    new Vector3(s, 0.5f, 0f), ((s < 0 ? 0 : 1) + i) % 2, false);
            }

            foreach (Vector3 s in sacs) Weak(model, s, 1.3f, SacOrange, true, 90f);
            rig.StepHeight = 0.25f * k;
            rig.StepDuration = 0.3f;
            rig.StepThreshold = 0.5f * k;
            rig.SwayAmount = 3f;
        }
    }
}
