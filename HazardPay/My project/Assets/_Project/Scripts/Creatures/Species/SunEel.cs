using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Sun Eel, boss of Glass Dunes: circles its prey under the sand and melts it to glass behind it. It can't swim through its own
    /// glass. Keep it turning until it has shut itself in, and it lies stranded with its soft spots open.
    /// </summary>
    public class SunEel : SpeciesKit
    {
        private const float NominalHeight = 1.4f;

        public override string Name => "Sun Eel";
        public override int Region => 4;
        public override bool Boss => true;
        public override float BodyDamage => 0.45f;

        public override string[] OrganNames => new[] { "Molten Tallow", "Amber Coil", "Furnace Lung", "Glass Stomach", "Dawn Gland", "Heart of the Sun" };
        // A closed bend, like the loop that catches it, then the long way down.
        public override CutPattern Cut => Organs.Pattern(0.22f, 1f, Organs.Line(-1f, -0.14f, -0.66f, 0.18f, -0.36f, 0.12f, -0.2f, -0.14f), Organs.Line(0f, -0.1f, 0.35f, 0.16f, 0.7f, -0.02f, 1f, 0.14f));
        public override string FieldNote => "It can't cross the glass it leaves behind. Keep moving, or steer it with the buggy, until it shuts itself in. Then hit the soft spots.";
        public override string SummonLine => "The sand is starting to glow. The Sun Eel has found you.";
        public override string EnrageLine => "The Sun Eel burns white! It is faster now, and swims in loops.";
        public override string LeaveSound => "[a long hiss under the sand]";
        public override string GoneSound => "[the glass ticks as it cools]";

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(2200f, 30f, 6f, new Vector3(1.5f, NominalHeight, 3.6f), new Color(0.98f, 0.66f, 0.20f), 600);
            c.staggerDamage = 100000f; // only its own glass stops it
            c.attackRange = 3f;
            c.silhouette = "A huge amber and white eel. Its back rises out of the sand in arcs, and a road of glass runs behind it.";
            c.dayBehaviour = "Sleeps deep under the dunes until a lure calls it.";
            c.nightBehaviour = c.dayBehaviour;
            c.attackTell = "The sand glows and swells where it will come up. Head raised: it spits, and the hot spots are marked first";
            return c;
        }

        public override void Colours(ref CreatureLook look)
        {
            look.Main = new Color(0.98f, 0.64f, 0.18f);
            look.Second = new Color(1f, 0.95f, 0.84f);
            look.Dark = new Color(0.82f, 0.36f, 0.12f);
            look.Limb = new Color(1f, 0.80f, 0.40f);
            look.Bone = new Color(1f, 0.97f, 0.88f);
            look.Eye = new Color(0.45f, 0.95f, 1f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / NominalHeight;
            float Thick(float t) => k * (t < 0.22f ? Mathf.Lerp(0.34f, 0.62f, Mathf.Sin(t / 0.22f * Mathf.PI * 0.5f)) : Mathf.Lerp(0.62f, 0.05f, Mathf.Pow((t - 0.22f) / 0.78f, 1.7f)));
            // Amber back with a glowing stripe down each flank, a white belly, and dark rings every so often.
            int Paint(int side, float t) => side == 0 || side == 3 ? 1 : side >= 4 ? 2 : Mathf.Repeat(t * 7f, 1f) < 0.2f ? 3 : 0;
            WorldPalette pal = WorldPalette.Instance;
            EelBody eel = EelBody.Make(body, "Body", 34, Thick, 0.95f, Paint,
                PropKit.Mat(look.Main, look.Gold), pal.Get(look.Limb, true, 1.3f), PropKit.Mat(look.Second, false), PropKit.Mat(look.Dark, false));
            eel.AddColliders(8, body);

            // The head: a long flat wedge with a jaw, and a crown of white rays like a rising sun.
            Transform head = Joint(body, "Crown", Vector3.zero);
            Piece(head, LowPoly.Blob(9, 6), new Vector3(0f, 0.06f, 0.18f) * k, new Vector3(0.95f, 0.6f, 1.5f) * k, look.Main);
            Transform jaw = Joint(head, "Jaw", new Vector3(0f, -0.1f, -0.1f) * k);
            Piece(jaw, LowPoly.Blob(8, 4), new Vector3(0f, -0.08f, 0.32f) * k, new Vector3(0.78f, 0.32f, 1.2f) * k, look.Second);
            Piece(jaw, LowPoly.Blob(7, 4), new Vector3(0f, 0f, 0.36f) * k, new Vector3(0.5f, 0.24f, 0.9f) * k, look.Limb, default, true);
            model.Rig.AddJaw(jaw, new Vector3(34f, 0f, 0f));
            Eyes(head, new Vector3(0.37f, 0.17f, 0.42f) * k, 0.18f * k, look.Eye);
            Mesh ray = LowPoly.Plate("sunray", new[] { new Vector2(0.16f, 0f), new Vector2(-0.16f, 0f), new Vector2(-0.12f, 1f) });
            for (int i = -2; i <= 2; i++)
                Piece(head, ray, new Vector3(i * 0.15f, 0.26f - Mathf.Abs(i) * 0.05f, -0.22f) * k, new Vector3(0.09f, 0.95f - Mathf.Abs(i) * 0.17f, 0.95f) * k, look.Bone, new Vector3(-38f, 0f, i * -24f));
            eel.Ride(head, 0.015f, 0f, 0f);
            model.Rig.Head = Joint(head, "HeadZone", Vector3.zero);

            Mesh fin = LowPoly.Plate("sunfin", new[] { new Vector2(0.4f, -0.12f), new Vector2(-0.5f, -0.12f), new Vector2(-0.75f, 0.6f) });
            for (int i = 0; i < 5; i++)
            {
                Transform f = Joint(body, "Fin", Vector3.zero);
                float s = (0.95f - i * 0.13f) * k;
                Piece(f, fin, Vector3.zero, new Vector3(0.08f * k, s, s), i % 2 == 0 ? look.Bone : look.Dark);
                eel.Ride(f, 0.26f + i * 0.14f, 0f, 0.9f);
            }

            var soft = new Color(0.35f, 0.92f, 1f);
            for (int i = 0; i < 3; i++) Weak(model, Vector3.zero, (0.95f - i * 0.14f) * k, soft);
            var rules = root.gameObject.AddComponent<SunEelRules>();
            rules.Eel = eel;
            rules.Scale = k;
        }
    }
}
