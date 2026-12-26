using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Canopy's boss: a giant whose four legs are the trunks you walk between. It sleeps among the mushrooms and gets up when a
    /// lure is full. The animal itself (body, hit box, what is carried home) is the seed hanging under the cap; legs and cap belong
    /// to <see cref="WalkingTreeRules"/>.
    /// </summary>
    public class WalkingTree : SpeciesKit
    {
        public const float KneeHealth = 600f;
        private static readonly Color KneeGlow = new Color(1f, 0.68f, 0.28f), HeartGlow = new Color(1f, 0.45f, 0.5f);

        public override string Name => "Walking Tree";
        public override int Region => 5;
        public override bool Boss => true;

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(3000f, 26f, 2.4f, new Vector3(2.2f, 1.8f, 3.6f), new Color(0.46f, 0.30f, 0.64f), 700);
            c.staggerDamage = 100000f; // only a broken knee makes it stumble
            c.silhouette = "Four trunks under one wide cap. Look twice at the big ones";
            c.attackTell = "A foot rises and marks the ground under it, then stamps; its hanging roots light up before they sweep";
            return c;
        }

        public override float BodyDamage => WalkingTreeRules.StandingBodyDamage;
        public override string[] OrganNames => new[] { "Heartwood Sap", "Root Knot", "Amber Gill", "Lantern Kernel", "Walking Seed", "Forest Heart" };
        public override CutPattern Cut => Organs.Pattern(0.7f, 1f, Organs.Line(-1f, -0.14f, -0.5f, 0.12f, -0.1f, -0.02f), Organs.Line(0.1f, 0.02f, 0.5f, -0.12f, 1f, 0.14f));
        public override string FieldNote => "Step away when a foot rises. If it hits nothing, that leg kneels: go for the glowing knee. Light and gunfire draw it, so throw a flare to turn it.";

        public override string SummonLine => "The ground shakes. One of the trees is getting up!";
        public override string EnrageLine => "The Walking Tree is furious! It stamps twice now.";
        public override string LeaveLine => "The Walking Tree is taking root again! It'll be gone at 02:30.";
        public override string LeaveSound => "[a deep groan, then roots digging in]";
        public override string GoneSound => "[the forest goes quiet]";

        public override bool SummonSpot(ICreatureTarget who, out Vector3 at)
        {
            at = default;
            return CanopyForest.Instance != null && who != null && who.Transform != null && CanopyForest.Instance.NearestSleeper(who.Transform.position, out at);
        }

        public override void Colours(ref CreatureLook look)
        {
            look.Second = new Color(0.79f, 0.71f, 0.94f);
            look.Dark = new Color(0.27f, 0.17f, 0.40f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / 1.8f;
            // A seed with a pale collar and a crown of short roots.
            Piece(body, LowPoly.Blob(10, 6), Vector3.zero, new Vector3(1.9f, 1.55f, 3.1f) * k, look.Main).name = "Body";
            Piece(body, LowPoly.Limb(10, 0.7f), new Vector3(0f, 0f, -0.35f) * k, new Vector3(1.95f, 0.5f, 1.65f) * k, look.Second, new Vector3(-90f, 0f, 0f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                Piece(body, LowPoly.Limb(5, 0.2f), new Vector3(Mathf.Cos(a) * 0.4f, Mathf.Sin(a) * 0.32f, -1.2f) * k, new Vector3(0.36f, 0.65f, 0.36f) * k, look.Dark,
                    new Vector3(-90f + Mathf.Sin(a) * -30f, 0f, Mathf.Cos(a) * -30f));
            }
            // Knees first (the rules hang them on the legs), the heart last.
            for (int i = 0; i < WalkingTreeShape.Legs; i++) Weak(model, Vector3.zero, WalkingTreeShape.KneeSize * k, KneeGlow, true, KneeHealth);
            Weak(model, new Vector3(0f, 0.1f, 1.25f) * k, 0.95f * k, HeartGlow);
            root.gameObject.AddComponent<WalkingTreeRules>();
        }
    }

    /// <summary>The Walking Tree's proportions and parts, shared by the sleeping scenery and the boss (metres, at normal size).</summary>
    public static class WalkingTreeShape
    {
        public const int Legs = 4;
        public const float LegRadius = 0.85f, SegmentLength = 8.3f, KneeSize = 1.8f;
        /// <summary>Height of the crown's floor: asleep (legs straight) and on its feet.</summary>
        public const float AsleepLift = 14.6f, StandLift = 11.2f;
        private const float FootOut = 5.1f, HipOut = 3f, HipUp = 1.2f;

        /// <summary>Front right, front left, back right, back left.</summary>
        private static Vector3 Corner(int leg) => new Vector3((leg & 1) == 0 ? 1f : -1f, 0f, leg < 2 ? 1f : -1f);
        public static Vector3 Foot(int leg) => Corner(leg) * FootOut;
        /// <summary>From the middle of the crown's floor.</summary>
        public static Vector3 Hip(int leg) => Corner(leg) * HipOut + Vector3.up * HipUp;

        private static Mesh crown;

        /// <summary>The cap with its gills, spots and the four sockets the legs hang in.</summary>
        public static Transform BuildCrown(Transform parent, float k)
        {
            if (crown == null)
            {
                const float wide = 17f, high = 10f, floor = 2.2f;
                var sockets = new List<CombineInstance>();
                for (int i = 0; i < Legs; i++) sockets.Add(WorldBuilder.Part(LowPoly.Blob(8, 5), Hip(i), Vector3.one * 2f));
                var spots = new List<CombineInstance>();
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.698f, r = i % 3 == 0 ? 3f : 6f, share = r / (wide * 0.5f), up = Mathf.Sqrt(1f - share * share) * high * 0.5f;
                    var normal = new Vector3(Mathf.Cos(a) * share / wide, up / (high * high * 0.5f), Mathf.Sin(a) * share / wide);
                    spots.Add(WorldBuilder.Part(LowPoly.Blob(7, 4), new Vector3(Mathf.Cos(a) * r, floor + up, Mathf.Sin(a) * r), new Vector3(2.1f, 0.7f, 2.1f),
                        Quaternion.FromToRotation(Vector3.up, normal).eulerAngles));
                }
                crown = WorldBuilder.Merge("walking_tree_crown", sockets,
                    new List<CombineInstance> { WorldBuilder.Part(LowPoly.Dome(14, 4), new Vector3(0f, floor, 0f), new Vector3(wide, high, wide)) },
                    new List<CombineInstance> { WorldBuilder.Part(LowPoly.Limb(14, 0.24f), new Vector3(0f, floor + 0.15f, 0f), new Vector3(wide * 0.9f, 3.1f, wide * 0.9f), new Vector3(180f, 0f, 0f)) },
                    spots);
            }
            var go = new GameObject("Cap");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * k;
            go.AddComponent<MeshFilter>().sharedMesh = crown;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { WorldBuilder.CanopyTrunkMat, WorldBuilder.CanopyCapMat, WorldBuilder.CanopyGillMat, WorldBuilder.CanopySpotMat };
            return go.transform;
        }

        /// <summary>One leg: a trunk in two halves that stretch between foot, knee and hip.</summary>
        public class Leg
        {
            public Transform Root, Foot, Knee;
            internal Transform Shin, Thigh;
            internal float Thick;
            private CapsuleCollider shinHit, thighHit;

            /// <summary>Colliders for shots along both halves (every one belongs to the creature it hangs under).</summary>
            public IEnumerable<Collider> AddColliders()
            {
                shinHit = Capsule("ShinHit", LegRadius * Thick);
                thighHit = Capsule("ThighHit", LegRadius * 0.85f * Thick);
                return new Collider[] { shinHit, thighHit };
            }

            private CapsuleCollider Capsule(string name, float radius)
            {
                var go = new GameObject(name);
                go.transform.SetParent(Root, false);
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = radius;
                return c;
            }

            /// <summary>World points.</summary>
            public void Place(Vector3 foot, Vector3 knee, Vector3 hip)
            {
                Foot.SetPositionAndRotation(foot, Quaternion.identity);
                Knee.position = knee;
                Stretch(Shin, shinHit, foot, knee, 1.75f);
                Stretch(Thigh, thighHit, knee, hip, 1.45f);
            }

            private void Stretch(Transform half, CapsuleCollider hit, Vector3 from, Vector3 to, float thick)
            {
                Vector3 along = to - from;
                float length = Mathf.Max(0.1f, along.magnitude);
                Quaternion turn = Quaternion.FromToRotation(Vector3.up, along);
                half.SetPositionAndRotation(from, turn);
                half.localScale = new Vector3(thick * Thick, length, thick * Thick);
                if (hit == null) return;
                hit.transform.SetPositionAndRotation(from + along * 0.5f, turn);
                hit.height = length;
            }
        }

        public static Leg BuildLeg(Transform parent, float k)
        {
            var root = new GameObject("TrunkLeg").transform;
            root.SetParent(parent, false);
            Material trunk = WorldBuilder.CanopyTrunkMat;
            var leg = new Leg
            {
                Root = root, Thick = k,
                Shin = Part(root, "Shin", LowPoly.Limb(8, 0.84f), Vector3.one, trunk),
                Thigh = Part(root, "Thigh", LowPoly.Limb(8, 0.82f), Vector3.one, trunk),
                Foot = Part(root, "Foot", LowPoly.Dome(8, 2), new Vector3(3.2f, 2.4f, 3.2f) * k, trunk),
                Knee = new GameObject("Knee").transform
            };
            leg.Knee.SetParent(root, false);
            Part(leg.Knee, "Joint", LowPoly.Blob(8, 5), Vector3.one * 1.55f * k, trunk);
            return leg;
        }

        internal static Transform Part(Transform parent, string name, Mesh mesh, Vector3 scale, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }
    }
}
