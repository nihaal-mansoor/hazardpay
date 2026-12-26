using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Mirage Stag: a slender deer with glass antlers. You see a whole herd; one of them is real, the rest is light
    /// (<see cref="MirageImage"/>). Only the real one has a shadow.
    /// </summary>
    public class MirageStag : SpeciesKit
    {
        internal const float NominalHeight = 1.9f;

        public override string Name => "Mirage Stag";
        public override int Region => 4;
        public override float MassKg => 100f;
        public override Resident[] Residents(bool night) => new[] { new Resident(Data, 2) };

        public override string[] OrganNames => new[] { "Pale Tallow", "Long Sinew", "Mirror Lung", "Light Gland", "Antler Prism", "True Shadow" };
        // Two short strokes behind the ribs.
        public override CutPattern Cut => Organs.Pattern(0.34f, -1f, Organs.Line(-1f, 0.12f, -0.6f, -0.06f, -0.15f, -0.1f), Organs.Line(0.15f, 0.1f, 0.6f, 0.06f, 1f, -0.12f));
        public override string FieldNote => "Only one of the herd is real: the one with a shadow. They see you from very far, so stay low behind a dune. A calm one falls to a single good rifle shot.";

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(140f, 0f, 6.4f, new Vector3(0.8f, NominalHeight, 1.9f), new Color(0.63f, 0.66f, 0.84f), 80);
            c.attackRange = 1f;
            c.rareVariantChance = 0.05f;
            c.silhouette = "Six to eight slim deer with tall glass antlers. One of them casts a shadow.";
            c.dayBehaviour = "Grazes on the flat pans, always looking around. Runs from anything it sees.";
            c.nightBehaviour = "The same, but it sees less far.";
            c.attackTell = "It never attacks. Cornered, its antlers light up and it blinds you with a flash";
            return c;
        }

        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            Senses = new SenseProfile
            {
                Sight = 1f, Hearing = 0.35f, Smell = 0.1f, Vibration = 0.1f,
                SightRange = 92f, Fov = 300f, HearingRange = 0.6f, SmellRange = 8f, VibrationRange = 6f
            },
            Response = AlertResponse.Flee,
            Gain = 0.85f, Decay = 0.14f, Herd = false, GrazeShare = 0.6f, TellSeconds = 1f, DownwindBias = 0.1f
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Main = new Color(0.63f, 0.66f, 0.84f);
            look.Second = new Color(0.95f, 0.95f, 0.98f);
            look.Dark = new Color(0.36f, 0.40f, 0.60f);
            look.Limb = new Color(0.30f, 0.33f, 0.52f);
            look.Bone = new Color(0.62f, 0.93f, 0.97f);
            look.Eye = new Color(0.12f, 0.12f, 0.22f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / NominalHeight;
            Transform neck = Shape(model.Rig, body, k, look);
            var rules = root.gameObject.AddComponent<MirageStagRules>();
            rules.Neck = neck;
            rules.Scale = k;
            rules.Colours = look;
        }

        /// <summary>The body, the same for the real one and its images. Returns the neck.</summary>
        internal static Transform Shape(CreatureRig rig, Transform body, float k, CreatureLook look)
        {
            // A slim barrel, a deep chest, a white belly.
            PropKit.Piece(body, LowPoly.Blob(9, 6), new Vector3(0f, 0.2f, -0.06f) * k, new Vector3(0.44f, 0.5f, 1.3f) * k, look.Main, default, look.Gold).name = "Body";
            Piece(body, LowPoly.Blob(8, 5), new Vector3(0f, 0.23f, 0.36f) * k, new Vector3(0.42f, 0.56f, 0.5f) * k, look.Main);
            Piece(body, LowPoly.Blob(8, 4), new Vector3(0f, 0.08f, -0.04f) * k, new Vector3(0.36f, 0.36f, 1.06f) * k, look.Second);
            Piece(body, LowPoly.Limb(5, 0f), new Vector3(0f, 0.3f, -0.62f) * k, new Vector3(0.14f, 0.34f, 0.1f) * k, look.Second, new Vector3(-125f, 0f, 0f));

            Transform neck = Joint(body, "Neck", new Vector3(0f, 0.34f, 0.5f) * k, new Vector3(28f, 0f, 0f));
            Piece(neck, LowPoly.Limb(7, 0.55f), new Vector3(0f, -0.08f, 0f) * k, new Vector3(0.28f, 0.8f, 0.32f) * k, look.Main);
            Transform head = Joint(neck, "Head", new Vector3(0f, 0.7f, 0.02f) * k, new Vector3(-22f, 0f, 0f));
            Piece(head, LowPoly.Blob(7, 5), new Vector3(0f, 0.02f, 0.08f) * k, new Vector3(0.2f, 0.2f, 0.32f) * k, look.Main);
            Piece(head, LowPoly.Limb(6, 0.6f), new Vector3(0f, 0f, 0.14f) * k, new Vector3(0.15f, 0.26f, 0.13f) * k, look.Second, new Vector3(97f, 0f, 0f));
            Eyes(head, new Vector3(0.09f, 0.045f, 0.13f) * k, 0.05f * k, look.Eye);

            // The antlers: two tall fans of glass.
            Mesh glass = LowPoly.Limb(5, 0.25f);
            for (int s = -1; s <= 1; s += 2)
            {
                Piece(head, LowPoly.Limb(4, 0f), new Vector3(0.09f * s, 0.08f, -0.02f) * k, new Vector3(0.06f, 0.2f, 0.04f) * k, look.Dark, new Vector3(-25f, 0f, s * -70f));
                Transform beam = Joint(head, "Antler", new Vector3(0.05f * s, 0.1f, 0.02f) * k, new Vector3(-14f, 0f, s * -34f));
                Piece(beam, glass, Vector3.zero, new Vector3(0.085f, 0.95f, 0.06f) * k, look.Bone);
                for (int i = 0; i < 4; i++)
                    Piece(beam, glass, new Vector3(0f, 0.18f + i * 0.2f, 0f) * k, new Vector3(0.06f, 0.56f - i * 0.07f, 0.045f) * k, i % 2 == 0 ? look.Bone : look.Second, new Vector3(12f - i * 9f, 0f, s * (46f - i * 12f)));
            }
            rig.Head = head;

            // Four long thin legs, a light trot.
            for (int s = -1; s <= 1; s += 2)
                for (int f = -1; f <= 1; f += 2)
                {
                    Transform hip = Joint(body, "Hip", new Vector3(s * 0.13f, 0.08f, f * 0.4f - 0.04f) * k);
                    Piece(hip, LowPoly.Blob(6, 4), new Vector3(0f, -0.03f, 0f) * k, new Vector3(0.17f, 0.38f, 0.26f) * k, look.Main);
                    rig.AddLeg(hip, 0.55f * k, 0.57f * k, 0.075f * k, look.Limb, new Vector3(s * 0.15f, 0f, f * 0.42f - 0.04f) * k, new Vector3(0f, 0.1f, f > 0 ? 1f : -1f),
                        s * f > 0 ? 0 : 1, false, LowPoly.Blob(5, 3), new Vector3(0.07f, 0.06f, 0.11f) * k);
                }
            rig.StepHeight = 0.24f * k;
            rig.StepDuration = 0.17f;
            rig.StepThreshold = 0.34f * k;
            rig.SwayAmount = 3f;
            rig.OnSlopes = true;
            return neck;
        }
    }
}
