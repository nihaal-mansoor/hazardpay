using HazardPay.Player;

namespace HazardPay.Core
{
    public enum ShopKind
    {
        Pistol,
        Rounds,
        Medkit,
        Lure,
        Bag,
        Flashlight,
        Armor
    }

    /// <summary>One thing for sale: what it is, what it costs, and why it can't be bought (if it can't).</summary>
    public struct ShopOffer
    {
        public string Name;
        public string Description;
        public int Price;
        /// <summary>Permanently unavailable for now ("Owned", "Maxed"...), or null.</summary>
        public string Blocked;
    }

    /// <summary>
    /// The Company shop: every offer and the buying rules, in one place. Used by the shop rack in the ship
    /// (hold E on an item) and by the terminal.
    /// </summary>
    public static class Shop
    {
        public static readonly ShopKind[] RackOrder =
        {
            ShopKind.Pistol, ShopKind.Rounds, ShopKind.Medkit, ShopKind.Flashlight,
            ShopKind.Armor, ShopKind.Bag, ShopKind.Lure
        };

        public static ShopOffer Get(ShopKind kind, GameManager gm, PlayerInventory inv)
        {
            switch (kind)
            {
                case ShopKind.Pistol:
                    return new ShopOffer
                    {
                        Name = "Pistol", Price = Content.PistolPrice,
                        Description = "12 rounds, goes on the hotbar. Loud: creatures hear it.",
                        Blocked = inv.HasWeapon(Content.Pistol) ? "Owned" : null
                    };
                case ShopKind.Rounds:
                    return new ShopOffer
                    {
                        Name = $"Pistol rounds x{Content.RoundsPerPack}", Price = Content.RoundsPrice,
                        Description = $"You have {inv.CountItem(Content.PistolRounds)} spare. Reload with R."
                    };
                case ShopKind.Medkit:
                    return new ShopOffer
                    {
                        Name = "Medkit", Price = Content.MedkitPrice,
                        Description = $"+50 health. Press Q to use. You have {inv.CountItem(Content.Medkit)}."
                    };
                case ShopKind.Lure:
                    return new ShopOffer
                    {
                        Name = "Boss Lure", Price = Content.LurePrice,
                        Description = "Hold E at the summoning site (north) at night.",
                        Blocked = gm.BossDefeated ? "Not needed" : null
                    };
                case ShopKind.Flashlight:
                    return new ShopOffer
                    {
                        Name = "Flashlight", Price = Content.FlashlightPrice,
                        Description = "F to toggle. Creatures see you from further away when it's on.",
                        Blocked = gm.HasFlashlight ? "Owned" : null
                    };
                case ShopKind.Armor:
                    return new ShopOffer
                    {
                        Name = "Armour plating", Price = Content.ArmorPrice,
                        Description = "Take 25% less damage.",
                        Blocked = gm.HasArmor ? "Owned" : null
                    };
                default: // Bag
                {
                    int next = inv.BagTierIndex + 1;
                    if (next >= Content.Bags.Length)
                        return new ShopOffer { Name = "Bag upgrade", Description = $"You have the biggest bag ({inv.Bag.Name}).", Blocked = "Maxed" };
                    BagTier b = Content.Bags[next];
                    return new ShopOffer
                    {
                        Name = b.Name, Price = b.Price,
                        Description = $"{b.Slots} slots, comfortable up to {b.ComfortableWeight:0} kg (yours: {inv.Bag.Slots} slots, {inv.Bag.ComfortableWeight:0} kg)."
                    };
                }
            }
        }

        /// <summary>True if it can be bought right now; otherwise a short reason for the player.</summary>
        public static bool CanBuy(ShopKind kind, GameManager gm, PlayerInventory inv, out string reason)
        {
            ShopOffer offer = Get(kind, gm, inv);
            if (offer.Blocked != null)
            {
                reason = offer.Blocked;
                return false;
            }
            if (gm.Credits < offer.Price)
            {
                reason = $"Not enough credits ({gm.Credits} / {offer.Price})";
                return false;
            }

            switch (kind)
            {
                case ShopKind.Pistol:
                    reason = HasFreeHotbarSlot(inv) ? null : "Your hotbar is full";
                    return reason == null;
                case ShopKind.Rounds:
                    return inv.CanFit(Content.PistolRounds, Content.RoundsPerPack, out reason);
                case ShopKind.Medkit:
                    return inv.CanFit(Content.Medkit, 1, out reason);
                case ShopKind.Lure:
                    return inv.CanFit(Content.BossLure, 1, out reason);
                default:
                    reason = null;
                    return true;
            }
        }

        public static bool TryBuy(ShopKind kind, GameManager gm, PlayerInventory inv, out string message)
        {
            if (!CanBuy(kind, gm, inv, out message)) return false;
            ShopOffer offer = Get(kind, gm, inv);

            bool ok;
            string reason = null;
            switch (kind)
            {
                case ShopKind.Pistol: ok = inv.TryAddWeapon(Content.Pistol); break;
                case ShopKind.Rounds: ok = inv.TryAddToBag(Content.PistolRounds, Content.RoundsPerPack, 0, out reason); break;
                case ShopKind.Medkit: ok = inv.TryAddToBag(Content.Medkit, 1, 0, out reason); break;
                case ShopKind.Lure: ok = inv.TryAddToBag(Content.BossLure, 1, 0, out reason); break;
                case ShopKind.Flashlight: gm.HasFlashlight = true; ok = true; break;
                case ShopKind.Armor: gm.HasArmor = true; ok = true; break;
                default: ok = inv.UpgradeBag(inv.BagTierIndex + 1); break;
            }

            if (!ok)
            {
                message = reason ?? "Can't buy that right now";
                return false;
            }
            gm.TrySpend(offer.Price);
            message = $"Bought {offer.Name} (-{offer.Price} cr)";
            return true;
        }

        private static bool HasFreeHotbarSlot(PlayerInventory inv)
        {
            foreach (InventoryEntry e in inv.Hotbar)
                if (e == null) return true;
            return false;
        }
    }
}
