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

        public static readonly Color Suit = new Color(0.55f, 0.47f, 0.32f);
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
