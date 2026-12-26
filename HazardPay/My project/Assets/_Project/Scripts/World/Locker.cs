using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A staff locker: tap E to swing the door open. Some still hold what the last shift left behind (salvage, a patch
    /// kit, rounds); the host puts it inside the first time the door opens. On = open.
    /// </summary>
    public class Locker : Switchable
    {
        private Transform door;
        private float angle;
        private bool searched;
        private float lootChance;
        private int lootSeed;
        private Vector3 floorLocal;

        public override string TaskName => "Locker";

        /// <summary>A locker whose front faces local +Z; feet at localPos. Hollow, so loot can sit inside.</summary>
        public static Locker Build(Transform parent, Vector3 localPos, float yaw, Color paint, float lootChance, int seed)
        {
            const float w = 0.84f, d = 0.56f, h = 1.96f, t = 0.025f;
            var root = new GameObject("Locker").transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            using (PropKit.Use(Surface.Painted))
            {
                // Shell: back, sides, top and bottom. Sides run full height; top/bottom/back fit between them (no flush faces).
                Solid(root, new Vector3(0f, h / 2f, -d / 2f + t / 2f), new Vector3(w - 2f * t - 0.004f, h - 2f * t - 0.004f, t), paint * 0.8f);
                Solid(root, new Vector3(-w / 2f + t / 2f, h / 2f, 0f), new Vector3(t, h, d), paint);
                Solid(root, new Vector3(w / 2f - t / 2f, h / 2f, 0f), new Vector3(t, h, d), paint);
                Solid(root, new Vector3(0f, h - t / 2f, 0f), new Vector3(w - 2f * t - 0.004f, t, d - 0.008f), paint * 0.9f);
                Solid(root, new Vector3(0f, 0.06f + t / 2f, 0f), new Vector3(w - 2f * t - 0.004f, t, d - 0.008f), paint * 0.6f);
                PropKit.Block(root, new Vector3(0f, 0.03f, 0.01f), new Vector3(w - 0.06f, 0.06f, d - 0.06f), PropKit.DarkSteel); // plinth
                PropKit.Block(root, new Vector3(0f, h * 0.72f, 0f), new Vector3(w - 2f * t - 0.006f, 0.02f, d - 0.08f), paint * 0.7f); // shelf
            }

            // The door hinges on the left edge.
            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(-w / 2f, 0f, d / 2f + 0.012f);
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Block(hinge, new Vector3(w / 2f, h / 2f, 0f), new Vector3(w - 0.006f, h - 0.006f, 0.022f), paint * 1.05f);
                for (int i = 0; i < 4; i++) // vent slots near the top
                    PropKit.Block(hinge, new Vector3(w / 2f, h - 0.22f - i * 0.06f, 0.013f), new Vector3(w * 0.5f, 0.022f, 0.006f), paint * 0.45f);
                PropKit.Block(hinge, new Vector3(w - 0.1f, h * 0.52f, 0.025f), new Vector3(0.03f, 0.16f, 0.03f), PropKit.DarkSteel);
            }
            var doorCol = hinge.gameObject.AddComponent<BoxCollider>();
            doorCol.center = new Vector3(w / 2f, h / 2f, 0f);
            doorCol.size = new Vector3(w, h, 0.03f);

            var locker = root.gameObject.AddComponent<Locker>();
            locker.door = hinge;
            locker.lootChance = lootChance;
            locker.lootSeed = seed;
            locker.floorLocal = new Vector3(0f, 0.34f, -0.02f); // clear of the floor panel, so WorldItem.FreeSpot keeps it inside
            return locker;
        }

        private static void Solid(Transform root, Vector3 pos, Vector3 size, Color colour)
        {
            GameObject go = PropKit.Block(root, pos, size, colour);
            go.AddComponent<BoxCollider>();
        }

        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = "Staff locker",
            Details = On ? "Open" : "Shut. Someone's name is scratched off the tag.",
            Action = On ? "E: Close" : "E: Open",
            Allowed = true
        };

        protected override void Apply(bool on, bool instant)
        {
            if (instant)
            {
                angle = on ? -105f : 0f;
                door.localRotation = Quaternion.Euler(0f, angle, 0f);
                return;
            }
            Sfx.PlayAtLocal(on ? Sfx.Door : Sfx.KickHit, transform.position + Vector3.up, on ? 0.35f : 0.4f);
            if (on && !searched)
            {
                searched = true;
                if (Net.IsServer) StockLoot();
            }
        }

        /// <summary>Host: what the last shift left behind (if anything).</summary>
        private void StockLoot()
        {
            var rng = new System.Random(lootSeed);
            if (rng.NextDouble() > lootChance) return;
            ItemData[] options = { Content.CopperCoil, Content.GaugeCluster, Content.TallowBrick, Content.Medkit, Content.PistolRounds };
            ItemData item = options[rng.Next(options.Length)];
            int count = item == Content.PistolRounds ? 6 : 1;
            int value = Mathf.RoundToInt(item.sellValue * Net.LootScale);
            WorldItem.Spawn(item, count, value, transform.TransformPoint(floorLocal));
        }

        private void Update()
        {
            float target = On ? -105f : 0f;
            if (Mathf.Approximately(angle, target)) return;
            // Opens with a swing that slows at the end; closes with a slam.
            float speed = On ? Mathf.Max(60f, Mathf.Abs(target - angle) * 6f) : 520f;
            angle = Mathf.MoveTowards(angle, target, speed * Time.deltaTime);
            door.localRotation = Quaternion.Euler(0f, angle, 0f);
        }
    }
}
