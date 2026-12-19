using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A dead creature. Hold E to harvest it: the loot goes straight into your bag (or hands, for trophies).
    /// Harvesting takes time and makes noise at night. Bodies fade after a while.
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

        public static Corpse Make(GameObject body, string creatureName, ItemData loot, int count, int value, bool isBoss)
        {
            var corpse = body.AddComponent<Corpse>();
            corpse.creatureName = creatureName;
            corpse.loot = loot;
            corpse.count = count;
            corpse.value = value;
            corpse.isBoss = isBoss;
            corpse.expiresAt = Time.time + (isBoss ? Lifetime * 5f : Lifetime);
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

        public override bool Interact(PlayerRefs player)
        {
            if (loot == null) return false;
            string reason;
            bool ok = loot.twoHanded
                ? player.Inventory.TryCarryInHands(loot, value, out reason)
                : player.Inventory.TryAddToBag(loot, count, value, out reason);

            if (!ok)
            {
                Sfx.Play2D(Sfx.Deny);
                Hud.Toast(reason, 2.5f);
                return false;
            }

            Sfx.Play2D(Sfx.Pickup);
            Hud.Toast($"Harvested <color=#{(loot.glows && loot.sellValue >= 100 ? "FFC640" : "74A9EC")}>{loot.displayName}</color>{(count > 1 ? " x" + count : "")}  <color=#F2EB78>{Names.Scrip(value)}</color>", 3f);
            Destroy(gameObject);
            return true;
        }

        private void Update()
        {
            if (Time.time < expiresAt) return;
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
