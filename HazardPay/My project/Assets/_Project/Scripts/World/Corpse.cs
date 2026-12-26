using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A dead creature. Hold E to harvest it: the loot goes straight into your bag (or hands, for trophies).
    /// Harvesting takes time and makes noise at night. Bodies fade after a while.
    /// In co-op the host owns the carcass: a crewmate's harvest is a request, and the first one wins.
    /// </summary>
    public class Corpse : Interactable
    {
        public static new readonly List<Corpse> All = new List<Corpse>();

        private const float Lifetime = 120f;

        private string creatureName;
        private ItemData loot;
        private int count;
        private int value;
        private bool isBoss;
        private float expiresAt;
        private NetCreature link;

        /// <summary>A crewmate's copy of the host's carcass.</summary>
        private bool IsRemote => link != null && link.IsSpawned && !link.IsServer;

        public static Corpse Make(GameObject body, string creatureName, ItemData loot, int count, int value, bool isBoss)
        {
            var corpse = body.AddComponent<Corpse>();
            corpse.creatureName = creatureName;
            corpse.loot = loot;
            corpse.count = count;
            corpse.value = value;
            corpse.isBoss = isBoss;
            corpse.expiresAt = Time.time + (isBoss ? Lifetime * 5f : Lifetime);
            corpse.link = body.GetComponent<NetCreature>();
            return corpse;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            All.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            All.Remove(this);
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            bool knife = player.Inventory.EquippedWeapon == Content.Knife;
            float hold = isBoss ? 2.5f : knife ? 0.9f : 1.5f;
            var info = new InteractionInfo
            {
                Title = $"{creatureName} carcass",
                Details = loot != null ? $"{loot.displayName}: {WorldItem.ItemDetails(loot, count, value)}" : "Nothing worth taking",
                Action = knife || isBoss ? "Hold E: Harvest" : "Hold E: Harvest (faster with the knife out)",
                HoldSeconds = hold,
                Allowed = loot != null
            };

            if (loot == null) return info;
            string reason;
            info.Allowed = loot.twoHanded ? player.Inventory.CanCarryInHands(out reason) : player.Inventory.CanFit(loot, count, out reason);
            info.Reason = reason;
            return info;
        }

        public override string TaskName => "Harvest";

        /// <summary>A Siphon takes the loot out of the carcass (leaving nothing to harvest). False if there's nothing (or it's the boss).</summary>
        public bool Steal(out ItemData item, out int stolenCount, out int stolenValue)
        {
            item = loot;
            stolenCount = count;
            stolenValue = value;
            if (loot == null || isBoss || loot.twoHanded) return false;
            loot = null;
            Destroy(gameObject, 0.1f);
            return true;
        }

        public bool HasLoot => loot != null && !isBoss;

        /// <summary>Host: hands the loot to whoever asked first (and removes the carcass).</summary>
        public bool ServerTake(out ItemData item, out int takenCount, out int takenValue)
        {
            item = loot;
            takenCount = count;
            takenValue = value;
            if (loot == null) return false;
            loot = null;
            Destroy(gameObject);
            return true;
        }

        public override bool Interact(PlayerRefs player)
        {
            if (loot == null) return false;
            if (IsRemote)
            {
                // Ask the host; the loot arrives with NetGame.GrantRpc (see WorldItem.Receive).
                loot = null;
                link.HarvestRpc();
                return true;
            }

            if (!Give(player, loot, count, value, true)) return false;
            Destroy(gameObject);
            return true;
        }

        /// <summary>Puts harvested loot in the bag (or both hands), with the sound and message. False if it doesn't fit.</summary>
        public static bool Give(PlayerRefs player, ItemData item, int count, int value, bool harvested)
        {
            string reason;
            bool ok = item.twoHanded
                ? player.Inventory.TryCarryInHands(item, value, out reason)
                : player.Inventory.TryAddToBag(item, count, value, out reason);

            if (!ok)
            {
                Sfx.Play2D(Sfx.Deny);
                Hud.Toast(reason, 2.5f);
                return false;
            }

            Sfx.Play2D(Sfx.Pickup);
            Hud.Loot(item, count, value, harvested ? "Harvested" : "Picked up");
            return true;
        }

        private void Update()
        {
            if (IsRemote || Time.time < expiresAt) return; // the host's copy sinks; the network moves ours
            // Sink into the ground, then disappear.
            transform.position += Vector3.down * Time.deltaTime * 0.4f;
            if (Time.time > expiresAt + 4f) Destroy(gameObject);
        }

        public static void DestroyAll()
        {
            foreach (Corpse c in All.ToArray())
                if (c != null) Destroy(c.gameObject);
        }
    }
}
