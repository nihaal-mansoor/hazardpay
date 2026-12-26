using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The plant's fire exit, on the Rendering floor (docs/DESIGN-V2.md 5.5 step 4): barred from the inside. Hold E to
    /// lift the bar (everyone sees it open); after that, tap E to go out into the plant's back yard. Once open it stays
    /// open, and works from outside too (see <see cref="FireExitOutside"/>): a shortcut down to the Rendering floor.
    /// On = unbarred.
    /// </summary>
    public class FireExit : Switchable
    {
        public Vector3 ArrivePosition;
        public Vector3 ArriveForward = Vector3.right;
        private Transform leftLeaf, rightLeaf, bar;
        private float t;

        public override string TaskName => "FireExit";

        /// <summary>Builds the door in a doorway: localPos = the middle of the wall at floor level, facing into the room.</summary>
        public static FireExit Build(Transform parent, Vector3 localPos, Vector3 localFacing, float width, float height)
        {
            var root = new GameObject("FireExit").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.LookRotation(localFacing); // +Z into the room

            Color door = new Color(0.22f, 0.36f, 0.3f);
            float leaf = width / 2f - 0.01f;
            var exit = root.gameObject.AddComponent<FireExit>();
            using (PropKit.Use(Surface.Painted))
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var hinge = new GameObject(side < 0 ? "LeafL" : "LeafR").transform;
                    hinge.SetParent(root, false);
                    hinge.localPosition = new Vector3(side * width / 2f, 0f, 0.14f); // hinged at the room side, so an open leaf lies back against the wall
                    PropKit.Block(hinge, new Vector3(-side * leaf / 2f, height / 2f - 0.01f, -0.04f), new Vector3(leaf - 0.01f, height - 0.03f, 0.06f), door);
                    PropKit.Block(hinge, new Vector3(-side * (leaf - 0.25f), 1.05f, 0.0f), new Vector3(0.06f, 0.18f, 0.03f), PropKit.DarkSteel); // pull handle
                    if (side < 0) exit.leftLeaf = hinge;
                    else exit.rightLeaf = hinge;
                }
                // The bar: a hazard-striped beam across both leaves, in brackets.
                exit.bar = new GameObject("Bar").transform;
                exit.bar.SetParent(root, false);
                exit.bar.localPosition = new Vector3(-width / 2f + 0.2f, 1.2f, 0.21f);
                for (int i = 0; i < 6; i++)
                    PropKit.Block(exit.bar, new Vector3(0.2f + i * 0.47f, 0f, 0f), new Vector3(0.47f, 0.14f, 0.1f), i % 2 == 0 ? PropKit.HazardYellow : PropKit.Oil);
            }
            using (PropKit.Use(Surface.Metal))
                for (int side = -1; side <= 1; side += 2)
                    PropKit.Block(root, new Vector3(side * (width / 2f - 0.12f), 1.2f, 0.145f), new Vector3(0.12f, 0.26f, 0.05f), PropKit.DarkSteel);
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, height / 2f, 0f);
            col.size = new Vector3(width, height, 0.2f);
            return exit;
        }

        public override InteractionInfo Describe(PlayerRefs player) => On
            ? new InteractionInfo { Title = "Fire exit", Details = "Out to the plant's back yard", Action = "E: Go outside", Allowed = Landed }
            : new InteractionInfo
            {
                Title = "Fire exit", Details = "Barred from the inside. Once open, it stays open.", Action = "Hold E: Lift the bar",
                HoldSeconds = 1.2f, Allowed = true
            };

        private static bool Landed => GameManager.Instance != null && GameManager.Instance.State == RunState.Landed;

        public override bool Interact(PlayerRefs player)
        {
            if (!On)
            {
                Request(true);
                return true;
            }
            if (!Landed) return false;
            PlantDoor.Teleport(player, ArrivePosition, ArriveForward);
            Sfx.Play2D(Sfx.Door, 0.8f);
            Hud.FadeFromBlack(0.6f);
            return true;
        }

        protected override void Apply(bool on, bool instant)
        {
            if (instant)
            {
                t = on ? 1f : 0f;
                Pose();
                return;
            }
            Sfx.PlayAtLocal(Sfx.KickHit, transform.position + Vector3.up * 1.2f, 0.9f);
            Sfx.PlayAtLocal(Sfx.Door, transform.position + Vector3.up * 1.5f, 0.8f);
        }

        private void Update()
        {
            float target = On ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.deltaTime / 0.8f);
            Pose();
        }

        private void Pose()
        {
            // The bar swings up against the left jamb first, then the leaves swing into the room, flat to the wall.
            float barT = Mathf.Clamp01(t * 2f), leafT = Mathf.Clamp01(t * 2f - 1f);
            float e = leafT * leafT * (3f - 2f * leafT);
            if (bar != null) bar.localRotation = Quaternion.Euler(0f, 0f, 90f * barT);
            if (leftLeaf != null) leftLeaf.localRotation = Quaternion.Euler(0f, -178f * e, 0f);
            if (rightLeaf != null) rightLeaf.localRotation = Quaternion.Euler(0f, 178f * e, 0f);
        }
    }

    /// <summary>The fire exit seen from the back yard: a steel door that only opens once someone has unbarred it inside.</summary>
    public class FireExitOutside : Interactable
    {
        public FireExit Inside;
        public Vector3 ArrivePosition;
        public Vector3 ArriveForward = Vector3.forward;

        public override string TaskName => "FireExit";

        /// <summary>Builds the outer door against a wall: worldPos on the wall face at ground level, facing out of it.</summary>
        public static FireExitOutside Build(Transform parent, Vector3 worldPos, Vector3 worldFacing)
        {
            var root = new GameObject("FireExitOutside").transform;
            root.SetParent(parent, true);
            root.position = worldPos;
            root.rotation = Quaternion.LookRotation(worldFacing);
            Color door = new Color(0.22f, 0.36f, 0.3f);
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Block(root, new Vector3(0f, 1.5f, 0.07f), new Vector3(2.4f, 3f, 0.1f), door);
                PropKit.Block(root, new Vector3(0f, 1.5f, 0.125f), new Vector3(0.02f, 2.9f, 0.01f), PropKit.Oil); // the gap between the leaves
                for (int side = -1; side <= 1; side += 2)
                    PropKit.Block(root, new Vector3(side * 1.27f, 1.55f, 0.08f), new Vector3(0.14f, 3.1f, 0.12f), PropKit.HazardYellow * 0.8f);
                PropKit.Block(root, new Vector3(0f, 3.17f, 0.08f), new Vector3(2.68f, 0.14f, 0.12f), PropKit.HazardYellow * 0.8f);
            }
            PropKit.Block(root, new Vector3(0f, 3.4f, 0.06f), new Vector3(0.5f, 0.16f, 0.08f), new Color(0.2f, 1f, 0.4f), default, true);
            WorldBuilder.WorldText(root, "FIRE EXIT", new Vector3(0f, 2.55f, 0.125f + 0.004f), new Vector3(0f, 180f, 0f), 1.6f, 0.36f, new Color(0.9f, 0.9f, 0.85f));
            var col = root.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.5f, 0.15f);
            col.size = new Vector3(2.7f, 3f, 0.3f);
            return root.gameObject.AddComponent<FireExitOutside>();
        }

        private bool Open => Inside != null && Inside.On;

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = "Fire exit",
            Details = Open ? "Into the Rendering floor of Plant 3" : "Barred from the inside.",
            Action = "E: Go inside",
            Allowed = Open && GameManager.Instance != null && GameManager.Instance.State == RunState.Landed,
            Reason = Open ? "Land first" : "Barred from the inside"
        };

        public override bool Interact(PlayerRefs player)
        {
            if (!Open || GameManager.Instance.State != RunState.Landed) return false;
            PlantDoor.Teleport(player, ArrivePosition, ArriveForward);
            Sfx.Play2D(Sfx.Door, 0.8f);
            Hud.FadeFromBlack(0.6f);
            return true;
        }
    }
}
