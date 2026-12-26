using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Networking;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A heavy steel door in the plant that slides sideways into the wall. Tap E to open or close it.
    /// Creatures shove doors open when they reach them (you hear it grind open somewhere in the dark), so a
    /// closed door buys you a moment, not safety. On = open.
    /// </summary>
    public class SlidingDoor : Switchable
    {
        private Transform panel;
        private Vector3 closedPos, openPos;
        private float t, nextCheck;

        public override string TaskName => "Door";

        /// <summary>Builds a door in a doorway. slideAxis is the local direction the panel slides to open.</summary>
        public static SlidingDoor Build(Transform parent, Vector3 localCentre, bool alongX, float width, float height, Color colour)
        {
            var root = new GameObject("SlidingDoor").transform;
            root.SetParent(parent, false);
            root.localPosition = localCentre;
            root.localRotation = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);

            var panel = new GameObject("Panel").transform;
            panel.SetParent(root, false);
            float w = width + 0.08f;
            using (PropKit.Use(Surface.Metal))
            {
                PropKit.Block(panel, new Vector3(0f, height / 2f, 0f), new Vector3(w, height, 0.12f), colour);
                // Reinforcing ribs on both faces, a hazard band, and a pull handle.
                for (int side = -1; side <= 1; side += 2)
                {
                    PropKit.Block(panel, new Vector3(0f, height * 0.28f, side * 0.075f), new Vector3(w - 0.3f, 0.1f, 0.03f), colour * 0.75f);
                    PropKit.Block(panel, new Vector3(0f, height * 0.72f, side * 0.075f), new Vector3(w - 0.3f, 0.1f, 0.03f), colour * 0.75f);
                    PropKit.Block(panel, new Vector3(-w / 2f + 0.35f, 1.1f, side * 0.1f), new Vector3(0.06f, 0.5f, 0.06f), PropKit.DarkSteel);
                }
            }
            using (PropKit.Use(Surface.Painted))
                PropKit.Block(panel, new Vector3(0f, 0.32f, 0f), new Vector3(w - 0.02f, 0.3f, 0.135f), PropKit.HazardYellow * 0.8f);
            var col = panel.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, height / 2f, 0f);
            col.size = new Vector3(w, height, 0.14f);

            var door = root.gameObject.AddComponent<SlidingDoor>();
            door.panel = panel;
            door.closedPos = Vector3.zero;
            door.openPos = new Vector3(width - 0.1f, 0f, 0f); // into the wall pocket, leaving a lip
            return door;
        }

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = "Blast door",
            Details = On ? "Open" : "Shut. Things behind it can still open it.",
            Action = On ? "E: Close" : "E: Open",
            Allowed = true
        };

        protected override void Apply(bool on, bool instant)
        {
            if (instant)
            {
                t = on ? 1f : 0f;
                panel.localPosition = on ? openPos : closedPos;
                return;
            }
            Sfx.PlayAtLocal(Sfx.Door, transform.position + Vector3.up * 1.5f, 0.9f);
        }

        private void Update()
        {
            float target = On ? 1f : 0f;
            if (!Mathf.Approximately(t, target))
            {
                t = Mathf.MoveTowards(t, target, Time.deltaTime / 0.55f);
                float e = t * t * (3f - 2f * t); // heavy: slow start, slow stop
                panel.localPosition = Vector3.Lerp(closedPos, openPos, e);
            }

            // Host: a creature at a closed door forces it open.
            if (On || !Net.IsServer || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.2f;
            Vector3 p = transform.position;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.IsDead) continue;
                Vector3 d = c.transform.position - p;
                if (d.y * d.y < 4f && d.x * d.x + d.z * d.z < 3.4f * 3.4f)
                {
                    Request(true);
                    break;
                }
            }
        }
    }
}
