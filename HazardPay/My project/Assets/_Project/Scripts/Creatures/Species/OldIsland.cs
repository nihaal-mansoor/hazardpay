using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Bloomfen's boss: an old swimmer with an island on its back. It looks like any other islet until a lure is full. Climb on when
    /// it lies down and cut the roots of its flowers; it feels the weight and dives.
    /// </summary>
    public class OldIsland : SpeciesKit
    {
        public const float RootHealth = 120f, RootSize = 0.85f;
        private static readonly Color RootGlow = new Color(1f, 0.55f, 0.35f);

        public override string Name => "Old Island";
        public override int Region => 2;
        public override bool Boss => true;

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(1100f, 28f, 2.7f, new Vector3(7f, 3f, 7f), new Color(0.80f, 0.55f, 0.48f), 300);
            c.staggerDamage = 100000f; // only a cut root makes it stagger
            c.attackRange = 5f;
            c.silhouette = "A small island with flowers on it. One of them breathes";
            c.attackTell = "It rears up before it slams, lifts a flipper before it sweeps, and puffs its cheeks before it spits mud";
            return c;
        }

        public override float BodyDamage => OldIslandRules.ClosedDamage;
        public override string[] OrganNames => new[] { "Pond Moss", "Mud Bladder", "Driftwood Rib", "Flower Bulb", "Tide Stone", "Island Heart" };
        public override CutPattern Cut => Organs.Pattern(0.68f, 1f, Organs.Line(-1f, 0.12f, -0.6f, -0.08f, -0.15f, 0.1f), Organs.Line(0.15f, -0.1f, 0.6f, 0.08f, 1f, -0.12f));
        public override string FieldNote => "When its slam misses, it lies down to rest. Climb on and cut the roots of its flowers. When it shakes, it's about to dive: jump off!";

        public override string SummonLine => "One of the islands is getting up!";
        public override string EnrageLine => "The Old Island is furious! Jump over the second wave.";
        public override string LeaveLine => "The Old Island is settling into the mud! It'll be gone at 02:30.";
        public override string LeaveSound => "[a long groan, then bubbling mud]";
        public override string GoneSound => "[the last bubbles pop]";

        private const float IsletReach = 130f;

        public override bool SummonSpot(ICreatureTarget who, out Vector3 at)
        {
            at = default;
            if (who == null || who.Transform == null) return false;
            int i = Bloomfen.NearestIslet(who.Transform.position, IsletReach);
            if (i < 0) return false;
            at = Bloomfen.Islets[i].transform.position;
            return true;
        }

        public override void Colours(ref CreatureLook look)
        {
            look.Second = new Color(0.95f, 0.82f, 0.66f);
            look.Dark = new Color(0.42f, 0.27f, 0.36f);
            look.Limb = new Color(0.66f, 0.42f, 0.42f);
            look.Eye = new Color(1f, 0.82f, 0.35f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / 3f;
            Vector3 V(float x, float y, float z) => new Vector3(x, y - 1.5f, z) * k; // heights above its feet

            // What is carried home: a broad soft body, all of it under the island.
            Piece(body, LowPoly.Blob(10, 6), V(0f, 1.02f, -0.1f), new Vector3(2.1f, 1.35f, 3.4f) * k, look.Main).name = "Body";
            Piece(body, LowPoly.Blob(9, 5), V(0f, 0.78f, 0f), new Vector3(1.75f, 1.05f, 2.9f) * k, look.Second);

            var rules = root.gameObject.AddComponent<OldIslandRules>();
            rules.Scale = k;
            rules.Island = Joint(body, "Island", V(0f, 0f, 0f));
            rules.Island.localScale = Vector3.one * k;
            OldIslandShape.Build(rules.Island, rules.Flowers);

            // A long neck and a wide, sleepy head that looks out from under the edge.
            Transform neck = Joint(body, "Neck", V(0f, 0.95f, 1.3f), new Vector3(-7f, 0f, 0f));
            Transform stretch = Joint(neck, "Stretch", Vector3.zero);
            Piece(stretch, LowPoly.Limb(8, 0.75f), Vector3.zero, new Vector3(1.05f, 3.1f, 0.9f) * k, look.Limb, new Vector3(90f, 0f, 0f));
            Transform skull = Joint(neck, "Skull", new Vector3(0f, 0.1f, 3.3f) * k);
            Piece(skull, LowPoly.Blob(9, 6), Vector3.zero, new Vector3(1.55f, 0.95f, 1.75f) * k, look.Main);
            Piece(skull, LowPoly.Dome(8, 3), new Vector3(0f, 0.26f, -0.15f) * k, new Vector3(1.3f, 0.75f, 1.2f) * k, new Color(0.62f, 0.62f, 0.34f)); // a cap of moss
            Transform jaw = Joint(skull, "Jaw", new Vector3(0f, -0.2f, -0.2f) * k);
            Piece(jaw, LowPoly.Blob(8, 4), new Vector3(0f, -0.13f, 0.5f) * k, new Vector3(1.3f, 0.4f, 1.45f) * k, look.Second);
            model.Rig.AddJaw(jaw, new Vector3(20f, 0f, 0f));
            Eyes(skull, new Vector3(0.6f, 0.2f, 0.42f) * k, 0.3f * k, look.Eye);
            var face = skull.gameObject.AddComponent<SphereCollider>(); // it sticks out far in front of the hit box
            face.radius = 0.68f * k;
            rules.Stretch = stretch;
            rules.Skull = skull;
            model.Rig.Head = neck;
            model.Rig.SwayAmount = 4f;

            // Four long flippers that it walks on.
            Mesh paddle = LowPoly.Blob(8, 4);
            for (int s = -1; s <= 1; s += 2)
                for (int f = 1; f >= -1; f -= 2)
                {
                    Transform hip = Joint(body, "Hip", V(s * 1.5f, 1.15f, f * 1.5f));
                    model.Rig.AddLeg(hip, 1.3f * k, 1.35f * k, 0.6f * k, look.Limb, new Vector3(s * 2.75f, 0.1f, f * 2.5f) * k, new Vector3(s, 0.25f, f * 0.5f),
                        s * f > 0 ? 0 : 1, false, paddle, new Vector3(1.05f, 0.32f, 1.5f) * k);
                }
            model.Rig.StepHeight = 0.4f * k;
            model.Rig.StepDuration = 0.4f;
            model.Rig.StepThreshold = 0.8f * k;

            for (int i = 0; i < OldIslandShape.Flowers; i++)
            {
                Vector3 foot = OldIslandShape.FlowerFoot(i);
                Weak(model, V(foot.x, foot.y + 0.16f, foot.z), RootSize * k, RootGlow, true, RootHealth);
            }
        }
    }
}
