using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Prism Eel: swims under the sand of Glass Dunes and feels every step. It comes up right where it felt you last, then lies on
    /// the sand for a few seconds. Walk softly, or let the buggy's engine call it.
    /// </summary>
    public class PrismEel : SpeciesKit
    {
        private const float NominalHeight = 0.8f;

        public override string Name => "Prism Eel";
        public override int Region => 4;
        public override float MassKg => 120f;
        public override Vector3 CarcassBox => new Vector3(1.05f, 0.62f, 2.7f);
        public override Resident[] Residents(bool night) => new[] { new Resident(Data, night ? 6 : 5) };

        public override string[] OrganNames => new[] { "Sand Bladder", "Glass Gristle", "Tremor Coil", "Prism Lens", "Rainbow Gland", "Dune Heart" };
        // One long wave down the whole body.
        public override CutPattern Cut => Organs.Pattern(0.7f, 1f, Organs.Line(-1f, 0.04f, -0.7f, 0.16f, -0.3f, -0.12f, 0.1f, 0.14f, 0.5f, -0.12f, 1f, 0.02f));
        public override string FieldNote => "It feels steps through the sand. Crouch to slip past, or let the buggy's engine call it. After it jumps, it lies open for a few seconds.";

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(190f, 26f, 5f, new Vector3(0.9f, NominalHeight, 3.2f), new Color(0.24f, 0.45f, 0.66f), 65);
            c.attackRange = 2f;
            c.tellDuration = PrismEelRules.TellSeconds;
            c.staggerDamage = 100f;
            c.silhouette = "A moving ridge of sand with three glinting fins. Out of the sand: a long blue and white eel, thick in the middle.";
            c.dayBehaviour = "Swims slow rounds between the dunes and stops to listen.";
            c.nightBehaviour = "The same rounds. There are a few more of them.";
            c.attackTell = "The ridge races up, circles you once, and the sand under you swells and glows";
            return c;
        }

        // Only the ground speaks to it. What it does about it is PrismEelRules' job: it lives under the sand, calm or not.
        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            Senses = new SenseProfile
            {
                Sight = 0f, Hearing = 0f, Smell = 0f, Vibration = 1f,
                SightRange = 0f, Fov = 1f, HearingRange = 0f, SmellRange = 0f, VibrationRange = 40f
            },
            Response = AlertResponse.Ambush,
            Gain = 0.9f, Decay = 0.2f, Herd = false, GrazeShare = 0.2f, TellSeconds = 1f
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Main = new Color(0.22f, 0.44f, 0.66f);
            look.Second = new Color(0.93f, 0.96f, 0.97f);
            look.Dark = new Color(0.56f, 0.80f, 0.90f);
            look.Limb = new Color(0.98f, 0.60f, 0.62f);
            look.Bone = new Color(0.99f, 0.86f, 0.50f);
            look.Eye = new Color(1f, 0.92f, 0.65f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / NominalHeight;
            // Thickest a third of the way back, then one long taper.
            float Thick(float t) => k * (t < 0.3f ? Mathf.Lerp(0.17f, 0.34f, Mathf.Sin(t / 0.3f * Mathf.PI * 0.5f)) : Mathf.Lerp(0.34f, 0.03f, Mathf.Pow((t - 0.3f) / 0.7f, 1.5f)));
            // Blue back, pale flanks, white belly.
            int Paint(int side, float t) => side == 1 || side == 2 ? 0 : side == 0 || side == 3 ? 1 : 2;
            EelBody eel = EelBody.Make(body, "Body", 18, Thick, 0.92f, Paint, PropKit.Mat(look.Main, look.Gold), PropKit.Mat(look.Dark, false), PropKit.Mat(look.Second, false));

            // The head: a blunt wedge that shovels through sand, with a light brow plate.
            Transform head = Joint(body, "Snout", Vector3.zero);
            Piece(head, LowPoly.Blob(8, 5), new Vector3(0f, 0f, 0.02f) * k, new Vector3(0.44f, 0.32f, 0.62f) * k, look.Main);
            Piece(head, LowPoly.Blob(7, 4), new Vector3(0f, -0.07f, 0.06f) * k, new Vector3(0.36f, 0.24f, 0.56f) * k, look.Second);
            Eyes(head, new Vector3(0.18f, 0.06f, 0.08f) * k, 0.1f * k, look.Eye);
            eel.Ride(head, 0.02f, 0f, 0f);
            model.Rig.Head = Joint(head, "HeadZone", Vector3.zero); // where head hits count; it stays part of the stiff body when dead

            // Glass fins down the back, each in another colour of the prism.
            Mesh blade = LowPoly.Plate("prismfin", new[] { new Vector2(0.3f, -0.1f), new Vector2(-0.45f, -0.1f), new Vector2(-0.6f, 0.75f), new Vector2(-0.3f, 0.7f) });
            Color[] prism = { look.Limb, look.Bone, new Color(0.55f, 0.92f, 0.80f), new Color(0.72f, 0.62f, 0.95f) };
            for (int i = 0; i < prism.Length; i++)
            {
                Transform fin = Joint(body, "Fin", Vector3.zero);
                float s = (0.62f - i * 0.09f) * k;
                Piece(fin, blade, Vector3.zero, new Vector3(0.05f * k, s, s), prism[i]);
                eel.Ride(fin, 0.22f + i * 0.17f, 0f, 0.92f);
            }
            Transform tail = Joint(body, "Fluke", Vector3.zero);
            Piece(tail, blade, new Vector3(0f, -0.04f, 0f) * k, new Vector3(0.04f, 0.42f, 0.62f) * k, look.Limb);
            eel.Ride(tail, 0.985f, 0f, 0f);

            Weak(model, Vector3.zero, 0.44f * k, new Color(1f, 0.52f, 0.72f));
            var rules = root.gameObject.AddComponent<PrismEelRules>();
            rules.Eel = eel;
            rules.Scale = k;
        }
    }
}
