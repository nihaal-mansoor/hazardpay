using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The contractor: a chunky low-poly hazard suit built in code on a simple joint skeleton
    /// (hips, spine, head, shoulders, elbows, thighs, knees). Poses are just joint rotations, so the
    /// same model can be animated procedurally for co-op crewmates later.
    /// In single player it shows up as previous crews who missed the launch (see docs/art/CREATURES.md).
    /// </summary>
    public class CrewModel : MonoBehaviour
    {
        public enum Pose
        {
            Standing,
            Sitting,   // slumped against something
            Lying,     // on its back
            FaceDown
        }

        public Transform Hips, Spine, Head, ShoulderL, ShoulderR, ElbowL, ElbowR, ThighL, ThighR, KneeL, KneeR;

        /// <summary>Company mustard (#C8962E): the solo crew colour and the first co-op slot.</summary>
        public static readonly Color Suit = new Color(0.784f, 0.588f, 0.18f);
        /// <summary>The four co-op coveralls: mustard, burnt orange, teal, cream (docs/art/COMPANY-STYLE.md).</summary>
        public static readonly Color[] SlotSuits = { Suit, new Color(0.769f, 0.384f, 0.176f), new Color(0.231f, 0.518f, 0.494f), new Color(0.863f, 0.796f, 0.643f) };
        public static readonly Color Rig = new Color(0.2f, 0.21f, 0.22f);
        public static readonly Color Visor = new Color(0.05f, 0.07f, 0.09f);

        /// <summary>Builds a contractor with its feet at <paramref name="position"/>.</summary>
        public static CrewModel Build(Transform parent, Vector3 position, float yaw, Pose pose, Color? suit = null, int seed = 0)
        {
            using var fabric = PropKit.Use(Surface.Fabric);
            Color s = suit ?? Suit;
            var root = new GameObject("Contractor").transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var crew = root.gameObject.AddComponent<CrewModel>();

            // The company contractor (tools/blender/company/crew_company.py, visor helmet, no face): rigid segments on the same joint names and
            // positions, so every pose and the walk cycle below drive it unchanged.
            if (Models.Has("crew_Hips"))
            {
                crew.Hips = Joint(root, "Hips", new Vector3(0f, 0.92f, 0f));
                crew.Spine = Joint(crew.Hips, "Spine", new Vector3(0f, 0.1f, 0f));
                crew.Head = Joint(crew.Spine, "Head", new Vector3(0f, 0.6f, 0f));
                crew.ThighL = Joint(crew.Hips, "ThighL", new Vector3(-0.11f, -0.02f, 0f));
                crew.ThighR = Joint(crew.Hips, "ThighR", new Vector3(0.11f, -0.02f, 0f));
                crew.KneeL = Joint(crew.ThighL, "KneeL", new Vector3(0f, -0.44f, 0f));
                crew.KneeR = Joint(crew.ThighR, "KneeR", new Vector3(0f, -0.44f, 0f));
                crew.ShoulderL = Joint(crew.Spine, "ShoulderL", new Vector3(-0.28f, 0.5f, 0f));
                crew.ShoulderR = Joint(crew.Spine, "ShoulderR", new Vector3(0.28f, 0.5f, 0f));
                crew.ElbowL = Joint(crew.ShoulderL, "ElbowL", new Vector3(0f, -0.32f, 0f));
                crew.ElbowR = Joint(crew.ShoulderR, "ElbowR", new Vector3(0f, -0.32f, 0f));
                Color tint = (suit ?? SlotSuits[Mathf.Abs(seed) % 4]) * 1.25f; // the _suit meshes are neutral grey (0.8): x1.25 puts the colour back
                tint.a = 1f;
                Material suitMat = SuitMaterial(tint);
                foreach (Transform joint in new[] { crew.Hips, crew.Spine, crew.Head, crew.ThighL, crew.ThighR, crew.KneeL, crew.KneeR,
                                                    crew.ShoulderL, crew.ShoulderR, crew.ElbowL, crew.ElbowR })
                {
                    Transform seg = Models.Attach("crew_" + joint.name, joint, Vector3.zero, Vector3.zero);
                    if (seg == null) continue;
                    foreach (Renderer r in seg.GetComponentsInChildren<Renderer>(true))
                        if (r.name.EndsWith("_suit")) r.sharedMaterial = suitMat;
                }
                crew.SetPose(pose, seed);
                return crew;
            }

            Mesh limb = LowPoly.Limb(6, 0.85f);
            Mesh blob = LowPoly.Blob(8, 4);
            Mesh box = LowPoly.Prism(4);
            Color orange = PropKit.CompanyOrange;
            Color dark = s * 0.6f;

            crew.Hips = Joint(root, "Hips", new Vector3(0f, 0.92f, 0f));
            PropKit.Piece(crew.Hips, blob, new Vector3(0f, 0.02f, 0f), new Vector3(0.4f, 0.24f, 0.26f), s);
            PropKit.Piece(crew.Hips, box, new Vector3(0f, 0.08f, 0f), new Vector3(0.44f, 0.06f, 0.3f), Rig, new Vector3(0f, 45f, 0f)); // belt

            // Legs: thighs and shins point down; big boots.
            for (int side = -1; side <= 1; side += 2)
            {
                Transform thigh = Joint(crew.Hips, "Thigh", new Vector3(side * 0.11f, -0.02f, 0f));
                PropKit.Piece(thigh, limb, Vector3.zero, new Vector3(0.19f, 0.44f, 0.2f), s, new Vector3(180f, 0f, 0f));
                PropKit.Piece(thigh, box, new Vector3(side * 0.08f, -0.22f, 0.02f), new Vector3(0.1f, 0.14f, 0.12f), dark, new Vector3(0f, 45f, 0f)); // pocket
                Transform knee = Joint(thigh, "Knee", new Vector3(0f, -0.44f, 0f));
                PropKit.Piece(knee, limb, Vector3.zero, new Vector3(0.16f, 0.4f, 0.17f), s, new Vector3(180f, 0f, 0f));
                PropKit.Piece(knee, LowPoly.Blob(6, 3), new Vector3(0f, 0.01f, 0.06f), new Vector3(0.13f, 0.12f, 0.08f), Rig); // knee pad
                PropKit.Piece(knee, box, new Vector3(0f, -0.43f, 0.05f), new Vector3(0.2f, 0.13f, 0.32f), Rig, new Vector3(0f, 45f, 0f)); // boot
                if (side < 0) { crew.ThighL = thigh; crew.KneeL = knee; }
                else { crew.ThighR = thigh; crew.KneeR = knee; }
            }

            // Torso, chest rig, backpack with a canister.
            crew.Spine = Joint(crew.Hips, "Spine", new Vector3(0f, 0.1f, 0f));
            PropKit.Piece(crew.Spine, blob, new Vector3(0f, 0.28f, 0f), new Vector3(0.46f, 0.58f, 0.3f), s);
            PropKit.Piece(crew.Spine, box, new Vector3(0f, 0.3f, 0.12f), new Vector3(0.42f, 0.3f, 0.1f), Rig, new Vector3(0f, 45f, 0f));
            PropKit.Piece(crew.Spine, box, new Vector3(-0.1f, 0.24f, 0.18f), new Vector3(0.1f, 0.1f, 0.06f), dark, new Vector3(0f, 45f, 0f));
            PropKit.Piece(crew.Spine, box, new Vector3(0.1f, 0.24f, 0.18f), new Vector3(0.1f, 0.1f, 0.06f), dark, new Vector3(0f, 45f, 0f));
            PropKit.Piece(crew.Spine, box, new Vector3(0f, 0.32f, -0.22f), new Vector3(0.38f, 0.46f, 0.18f), Rig, new Vector3(0f, 45f, 0f));
            PropKit.Piece(crew.Spine, LowPoly.Prism(8), new Vector3(0.14f, 0.34f, -0.32f), new Vector3(0.12f, 0.36f, 0.12f), orange);
            PropKit.Piece(crew.Spine, LowPoly.Prism(8), new Vector3(-0.08f, 0.5f, -0.3f), new Vector3(0.05f, 0.08f, 0.05f), Rig);

            // Head: rounded helmet, dark visor, a small lamp.
            crew.Head = Joint(crew.Spine, "Head", new Vector3(0f, 0.6f, 0f));
            PropKit.Piece(crew.Head, LowPoly.Blob(9, 5), new Vector3(0f, 0.15f, 0f), new Vector3(0.32f, 0.33f, 0.34f), s * 1.15f);
            PropKit.Piece(crew.Head, LowPoly.Blob(8, 4), new Vector3(0f, 0.14f, 0.09f), new Vector3(0.25f, 0.16f, 0.2f), Visor);
            PropKit.Piece(crew.Head, LowPoly.Prism(6), new Vector3(0.15f, 0.24f, 0.05f), new Vector3(0.06f, 0.07f, 0.06f), Rig, new Vector3(90f, 0f, 0f));
            PropKit.Piece(crew.Head, LowPoly.Blob(5, 3), new Vector3(0.15f, 0.24f, 0.09f), Vector3.one * 0.04f, new Color(1f, 0.9f, 0.6f));

            // Arms with orange Tallow & Sons shoulder patches.
            for (int side = -1; side <= 1; side += 2)
            {
                Transform shoulder = Joint(crew.Spine, "Shoulder", new Vector3(side * 0.28f, 0.5f, 0f));
                PropKit.Piece(shoulder, LowPoly.Blob(6, 3), new Vector3(side * 0.02f, 0f, 0f), new Vector3(0.17f, 0.16f, 0.18f), orange);
                PropKit.Piece(shoulder, limb, Vector3.zero, new Vector3(0.14f, 0.32f, 0.14f), s, new Vector3(180f, 0f, 0f));
                Transform elbow = Joint(shoulder, "Elbow", new Vector3(0f, -0.32f, 0f));
                PropKit.Piece(elbow, limb, Vector3.zero, new Vector3(0.12f, 0.29f, 0.12f), s, new Vector3(180f, 0f, 0f));
                PropKit.Piece(elbow, LowPoly.Blob(6, 3), new Vector3(0f, -0.33f, 0.01f), new Vector3(0.11f, 0.13f, 0.1f), Rig); // glove
                if (side < 0) { crew.ShoulderL = shoulder; crew.ElbowL = elbow; }
                else { crew.ShoulderR = shoulder; crew.ElbowR = elbow; }
            }

            crew.SetPose(pose, seed);
            return crew;
        }

        private static readonly System.Collections.Generic.Dictionary<Color, Material> suitMaterials = new System.Collections.Generic.Dictionary<Color, Material>();

        /// <summary>The model's vertex-colour toon material with a crew member's suit colour (the _suit meshes are neutral grey).</summary>
        internal static Material SuitMaterial(Color tint)
        {
            if (suitMaterials.TryGetValue(tint, out Material m) && m != null) return m;
            m = new Material(Models.VertexMaterial) { name = "HP_Suit" };
            m.SetColor("_BaseColor", tint);
            suitMaterials[tint] = m;
            return m;
        }

        private float walkPhase;

        /// <summary>
        /// Procedural walk/run/crouch cycle (crewmates over the network, and your own shadow body).
        /// speed in m/s; headPitch in degrees (looking down positive).
        /// </summary>
        public void Walk(float speed, float dt, bool crouch, bool sprint, bool hands, float headPitch, bool pinned)
        {
            float stride = Mathf.Clamp01(speed / 4f);
            walkPhase += dt * (3f + speed * 1.6f) * (speed > 0.2f ? 1f : 0f);

            float s = Mathf.Sin(walkPhase);
            float swing = s * 32f * stride;
            float thighBase = crouch ? -55f : 0f, kneeBase = crouch ? 85f : 0f;

            Hips.localPosition = new Vector3(0f, (crouch ? 0.6f : 0.92f) + Mathf.Abs(s) * 0.035f * stride, 0f);
            ThighL.localRotation = Quaternion.Euler(thighBase - swing, 0f, 0f);
            ThighR.localRotation = Quaternion.Euler(thighBase + swing, 0f, 0f);
            KneeL.localRotation = Quaternion.Euler(kneeBase + Mathf.Max(0f, Mathf.Sin(walkPhase + 1.3f)) * 50f * stride, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(kneeBase + Mathf.Max(0f, Mathf.Sin(walkPhase + 1.3f + Mathf.PI)) * 50f * stride, 0f, 0f);

            ShoulderL.localRotation = hands ? Quaternion.Euler(-70f, 0f, -10f) : Quaternion.Euler(swing * 0.8f, 0f, -6f);
            ShoulderR.localRotation = hands ? Quaternion.Euler(-70f, 0f, 10f) : Quaternion.Euler(-swing * 0.8f, 0f, 6f);
            ElbowL.localRotation = Quaternion.Euler(hands ? -40f : -12f, 0f, 0f);
            ElbowR.localRotation = Quaternion.Euler(hands ? -40f : -12f, 0f, 0f);

            float lean = (sprint ? 14f : 4f * stride) + (crouch ? 18f : 0f);
            Spine.localRotation = Quaternion.Euler(lean, 0f, pinned ? Mathf.Sin(Time.time * 30f) * 8f : 0f);
            Head.localRotation = Quaternion.Euler(Mathf.Clamp(headPitch - lean, -50f, 50f), 0f, 0f);
        }

        /// <summary>Height of the hips above the model's root while standing (seated crewmates put their hips on the seat's hip point).</summary>
        public const float HipHeight = 0.92f;

        /// <summary>
        /// Sitting in a vehicle (crewmates over the network, S2): thighs forward, shins down, hands on the wheel for the driver.
        /// The root goes <see cref="HipHeight"/> below the seat's hip point.
        /// </summary>
        public void Seated(bool driver, float steer, float headPitch)
        {
            Hips.localPosition = new Vector3(0f, HipHeight, 0f);
            Hips.localRotation = Quaternion.identity;
            ThighL.localRotation = Quaternion.Euler(-84f, -6f, 0f);
            ThighR.localRotation = Quaternion.Euler(-84f, 6f, 0f);
            KneeL.localRotation = Quaternion.Euler(78f, 0f, 0f);
            KneeR.localRotation = Quaternion.Euler(78f, 0f, 0f);
            Spine.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            float turn = Mathf.Clamp(steer / 30f, -1f, 1f) * 12f;
            if (driver)
            {
                ShoulderL.localRotation = Quaternion.Euler(-58f + turn, 0f, -8f);
                ShoulderR.localRotation = Quaternion.Euler(-58f - turn, 0f, 8f);
                ElbowL.localRotation = Quaternion.Euler(-34f, 0f, 0f);
                ElbowR.localRotation = Quaternion.Euler(-34f, 0f, 0f);
            }
            else
            {
                ShoulderL.localRotation = Quaternion.Euler(-24f, 0f, -10f);
                ShoulderR.localRotation = Quaternion.Euler(-24f, 0f, 10f);
                ElbowL.localRotation = Quaternion.Euler(-50f, 0f, 0f);
                ElbowR.localRotation = Quaternion.Euler(-50f, 0f, 0f);
            }
            Head.localRotation = Quaternion.Euler(Mathf.Clamp(headPitch + 6f, -50f, 50f), 0f, 0f);
        }

        private static Transform Joint(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        public void SetPose(Pose pose, int seed = 0)
        {
            var rng = new System.Random(seed);
            float Jit(float amount) => ((float)rng.NextDouble() * 2f - 1f) * amount;
            Transform root = transform;
            Vector3 hipsRest = new Vector3(0f, 0.92f, 0f);

            switch (pose)
            {
                case Pose.Sitting:
                    // Slumped against a wall: legs out in front, head lolled to one side.
                    Hips.localPosition = new Vector3(0f, 0.16f, 0f);
                    Hips.localRotation = Quaternion.identity;
                    ThighL.localRotation = Quaternion.Euler(-85f, -8f + Jit(6f), 0f);
                    ThighR.localRotation = Quaternion.Euler(-70f, 12f + Jit(6f), 0f);
                    KneeL.localRotation = Quaternion.Euler(15f, 0f, 0f);
                    KneeR.localRotation = Quaternion.Euler(45f + Jit(10f), 0f, 0f);
                    Spine.localRotation = Quaternion.Euler(-18f, 0f, Jit(6f));
                    Head.localRotation = Quaternion.Euler(28f, 0f, 22f + Jit(10f));
                    ShoulderL.localRotation = Quaternion.Euler(-10f, 0f, -14f);
                    ShoulderR.localRotation = Quaternion.Euler(-30f + Jit(10f), 0f, 12f);
                    ElbowL.localRotation = Quaternion.Euler(-20f, 0f, 0f);
                    ElbowR.localRotation = Quaternion.Euler(-35f, 0f, 0f);
                    break;
                case Pose.Lying:
                case Pose.FaceDown:
                    // Flat on the ground: the root tips over, limbs splayed.
                    bool back = pose == Pose.Lying;
                    Hips.localPosition = hipsRest;
                    root.localRotation *= Quaternion.Euler(back ? -90f : 90f, 0f, 0f);
                    root.localPosition += Vector3.up * 0.2f; // the backpack / chest rig rests on the ground
                    ThighL.localRotation = Quaternion.Euler(0f, 0f, -12f + Jit(5f));
                    ThighR.localRotation = Quaternion.Euler(Jit(15f), 0f, 16f);
                    KneeR.localRotation = Quaternion.Euler(back ? -25f : 25f, 0f, 0f);
                    ShoulderL.localRotation = Quaternion.Euler(0f, 0f, -70f + Jit(15f));
                    ShoulderR.localRotation = Quaternion.Euler(back ? -40f : 40f, 0f, 30f);
                    ElbowR.localRotation = Quaternion.Euler(-30f, 0f, 0f);
                    Head.localRotation = Quaternion.Euler(0f, 30f + Jit(20f), 0f);
                    break;
                default:
                    Hips.localPosition = hipsRest;
                    break;
            }
        }
    }
}
