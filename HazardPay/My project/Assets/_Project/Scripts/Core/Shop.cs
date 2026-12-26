using System.Collections.Generic;
using HazardPay.Data;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.Core
{
    // New kinds go at the end: the number is sent over the network for crewmates' orders.
    public enum ShopKind
    {
        Pistol,
        Rounds,
        Medkit,
        Lure,
        Bag,
        Flashlight,
        Armor,
        Walkie,
        Tablet,
        GlowSticks,
        Flares,
        Floodlights,
        JerryCan,
        RepairKit,
        Crossbow,
        Bolts,
        HandSled,
        Licence,
        AnimalCall,
        SkinningKnife,
        BedRails,
        Waders,
        Winch,
        BearTrap,
        Smg,
        Suppressor,
        Sniper,
        Rifle,
        RifleRounds,
        QuietBoots,
        GasMask
    }

    /// <summary>One thing for sale: what it is, what it costs, and why it can't be bought (if it can't).</summary>
    public struct ShopOffer
    {
        public string Name;
        /// <summary>Category line, e.g. "Sidearm" or "Equipment".</summary>
        public string Type;
        public string Description;
        public int Price;
        /// <summary>Set for weapons, so the store can show their stats.</summary>
        public WeaponData Weapon;
        /// <summary>Permanently unavailable for now ("Owned", "Maxed"...), or null.</summary>
        public string Blocked;
    }

    /// <summary>
    /// The store (Requisitions, on the ship's terminal): every offer and the buying rules, in one place.
    /// Comfort is bought (docs/DESIGN-V2.md section 12): the flashlight, the Survey Tablet and the rest are items that
    /// take space. The store opens by deeds (<see cref="Deeds.For"/>: a kill, a night survived, the first quota, region bosses);
    /// a region boss also puts the next region's licence on sale. The hand sled is open from the start. Locked offers are not listed at all (no spoilers).
    /// </summary>
    public static class Shop
    {
        /// <summary>Every offer in display order, open or not.</summary>
        private static readonly ShopKind[] AllKinds =
        {
            ShopKind.Licence, ShopKind.Crossbow, ShopKind.Bolts, ShopKind.Pistol, ShopKind.Rounds, ShopKind.Smg, ShopKind.Suppressor, ShopKind.Sniper, ShopKind.Rifle, ShopKind.RifleRounds, ShopKind.HandSled, ShopKind.AnimalCall, ShopKind.BearTrap, ShopKind.SkinningKnife, ShopKind.BedRails, ShopKind.Waders, ShopKind.QuietBoots, ShopKind.GasMask, ShopKind.Winch, ShopKind.Flashlight, ShopKind.Medkit, ShopKind.Tablet, ShopKind.GlowSticks,
            ShopKind.Walkie, ShopKind.Armor, ShopKind.Bag, ShopKind.Flares, ShopKind.Lure, ShopKind.Floodlights, ShopKind.JerryCan, ShopKind.RepairKit
        };

        /// <summary>The offers open right now, in display order.</summary>
        public static ShopKind[] RackOrder
        {
            get
            {
                GameManager gm = GameManager.Instance;
                var open = new List<ShopKind>(AllKinds.Length);
                foreach (ShopKind k in AllKinds)
                    if (IsOpen(k, gm)) open.Add(k);
                return open.ToArray();
            }
        }

        /// <summary>Whether an offer is on sale yet (by cycle now; by planet and rank later).</summary>
        public static bool IsOpen(ShopKind kind, GameManager gm)
        {
            int cycle = gm != null ? gm.Cycle : 1;
            // Earned: every item with a deed (Deeds.For) is hidden until the crew has done it.
            Deed? deed = Deeds.For(kind);
            if (deed != null) return DevMode.Flag || Deeds.Has(deed.Value); // the test game (-dev) has the whole store open
            switch (kind)
            {
                case ShopKind.Licence:
                    return gm != null && gm.LicenceForSale > 0;
                case ShopKind.Lure:
                    return Features.LurePad && cycle >= Content.LateGearCycle; // lures are mixed at the vat now (T9)
                default:
                    return true;
            }
        }

        public static ShopOffer Get(ShopKind kind, GameManager gm, PlayerInventory inv)
        {
            ShopOffer offer = GetBase(kind, gm, inv);
            offer.Price = Benefits.DiscountedPrice(offer.Price); // Family Discount
            return offer;
        }

        private static ShopOffer GetBase(ShopKind kind, GameManager gm, PlayerInventory inv)
        {
            switch (kind)
            {
                case ShopKind.Licence:
                {
                    Region next = Regions.Get(gm.LicenceForSale);
                    if (next == null) return new ShopOffer { Name = "Survey Licence", Type = "Region", Description = "", Blocked = "Owned" };
                    return new ShopOffer
                    {
                        Name = $"Licence: {next.Name}", Type = "Region", Price = Content.LicencePrices[next.Id],
                        Description = $"Bigger opportunities! Organs from {next.Name} pay x{next.ValueTier:0.#}. The gate opens at your next landing."
                    };
                }
                case ShopKind.Pistol:
                    return new ShopOffer
                    {
                        Name = Content.Pistol.displayName, Type = Content.Pistol.typeName, Price = Content.PistolPrice,
                        Description = "A reliable .38 for the night shift! Loud, so the neighbours will hear you. Takes a quick slot.",
                        Weapon = Content.Pistol,
                        Blocked = inv.HasWeapon(Content.Pistol) ? "Owned" : null
                    };
                case ShopKind.Smg:
                    return new ShopOffer
                    {
                        Name = Content.Smg.displayName, Type = Content.Smg.typeName, Price = Content.SmgPrice,
                        Description = $"Thirty rounds and no patience! Takes the same rounds as the {Content.Pistol.displayName}, and a quick slot.",
                        Weapon = Content.Smg,
                        Blocked = inv.HasWeapon(Content.Smg) ? "Owned" : null
                    };
                case ShopKind.Suppressor:
                    return new ShopOffer
                    {
                        Name = "Suppressor", Type = "Weapon part", Price = Content.SuppressorPrice,
                        Description = $"Shh! Your {Content.Pistol.displayName} and {Content.Smg.displayName} shots carry far less. Fits them both, no slot needed.",
                        Blocked = gm.Wears(WornGear.Suppressor) ? "Owned" : null
                    };
                case ShopKind.Sniper:
                    return new ShopOffer
                    {
                        Name = Content.Sniper.displayName, Type = Content.Sniper.typeName, Price = Content.SniperPrice,
                        Description = $"Meet the wildlife from a safe distance! Hold the right mouse button for the scope. Very loud. Takes {Content.RifleRounds.displayName} and a quick slot.",
                        Weapon = Content.Sniper,
                        Blocked = inv.HasWeapon(Content.Sniper) ? "Owned" : null
                    };
                case ShopKind.Rifle:
                    return new ShopOffer
                    {
                        Name = Content.Rifle.displayName, Type = Content.Rifle.typeName, Price = Content.RiflePrice,
                        Description = $"For ambitious days at work! It climbs, then swings, the same way every time. Takes {Content.RifleRounds.displayName} and a quick slot.",
                        Weapon = Content.Rifle,
                        Blocked = inv.HasWeapon(Content.Rifle) ? "Owned" : null
                    };
                case ShopKind.RifleRounds:
                    return new ShopOffer
                    {
                        Name = $"{Content.RifleRounds.displayName} x{Content.RifleRoundsPerPack}", Type = "Ammunition", Price = Content.RifleRoundsPrice,
                        Description = $"Thirty long rounds for the {Content.Sniper.displayName}{(Deeds.Has(Deed.RegionBoss4) ? " and the " + Content.Rifle.displayName : "")}! They cost more, so make them count."
                    };
                case ShopKind.QuietBoots:
                    return new ShopOffer
                    {
                        Name = "Quiet Boots", Type = "Equipment", Price = Content.QuietBootsPrice,
                        Description = "Tiptoe to the top! Soft soles, so your steps hardly carry. Worn, so they never take a slot.",
                        Blocked = gm.Wears(WornGear.QuietBoots) ? "Owned" : null
                    };
                case ShopKind.GasMask:
                    return new ShopOffer
                    {
                        Name = "Gas Mask", Type = "Equipment", Price = Content.GasMaskPrice,
                        Description = "Breathe easy! Two fresh filters keep the spores out of you. Worn, so it never takes a slot.",
                        Blocked = gm.Wears(WornGear.GasMask) ? "Owned" : null
                    };
                case ShopKind.Crossbow:
                    return new ShopOffer
                    {
                        Name = Content.Crossbow.displayName, Type = Content.Crossbow.typeName, Price = Content.CrossbowPrice,
                        Description = $"Quiet work for quiet creatures! One bolt, a slow reload, comes with {Content.CrossbowBolts} bolts. Takes a quick slot.",
                        Weapon = Content.Crossbow,
                        Blocked = inv.HasWeapon(Content.Crossbow) ? "Owned" : null
                    };
                case ShopKind.Bolts:
                    return new ShopOffer
                    {
                        Name = $"{Content.Bolts.displayName} x{Content.BoltsPerPack}", Type = "Ammunition", Price = Content.BoltsPrice,
                        Description = "Pick your bolts back up where they land, and from the bodies they bring down!"
                    };
                case ShopKind.HandSled:
                    return new ShopOffer
                    {
                        Name = "Hand sled", Type = "Equipment", Price = Content.HandSledPrice,
                        Description = "Haul smarter, not harder! Two small bodies on one sled; hold E on it to pull. It appears beside the ramp. One per crew.",
                        Blocked = Vehicles.Sled.Owned ? "Owned" : null
                    };
                case ShopKind.Rounds:
                    return new ShopOffer
                    {
                        Name = $"{Content.PistolRounds.displayName} x{Content.RoundsPerPack}", Type = "Ammunition", Price = Content.RoundsPrice,
                        Description = $"Twelve rounds for the {Content.Pistol.displayName}{(Deeds.Has(Deed.RegionBoss2) ? " and the " + Content.Smg.displayName : "")}! Reload with {Keys.Label(GameKey.Reload)}. Please don't waste them."
                    };
                case ShopKind.Medkit:
                    return new ShopOffer
                    {
                        Name = Content.Medkit.displayName, Type = "Medical", Price = Content.MedkitPrice,
                        Description = $"A little first aid goes a long way! Press {Keys.Label(GameKey.Heal)} anywhere to patch yourself up."
                    };
                case ShopKind.Lure:
                    return new ShopOffer
                    {
                        Name = Content.BossLure.displayName, Type = "Boss summon", Price = Content.LurePrice,
                        Description = "Place it on the lure pad between sundown and midnight, and Mother comes to visit! She leaves at 02:30.",
                        Blocked = gm.BossDefeated ? "Not needed" : null
                    };
                case ShopKind.Flashlight:
                    return new ShopOffer
                    {
                        Name = Content.Flashlight.displayName, Type = "Equipment", Price = Content.FlashlightPrice,
                        Description = $"Light up your day! Clips on from a quick slot, full beam in your hand, {Keys.Label(GameKey.Lamp)} to toggle. Recharges aboard."
                    };
                case ShopKind.Tablet:
                    return new ShopOffer
                    {
                        Name = Content.Tablet.displayName, Type = "Equipment", Price = Content.TabletPrice,
                        Description = "Never get lost again! The map and the compass, and a click pings loot nearby.",
                        Blocked = inv.HasTool(ItemKind.Tablet) ? "Owned" : null
                    };
                case ShopKind.GlowSticks:
                    return new ShopOffer
                    {
                        Name = $"{Content.GlowSticks.displayName} x{Content.GlowSticksPerPack}", Type = "Equipment", Price = Content.GlowStickPrice,
                        Description = "Leave a little light behind you! Hold and click to drop one; they last until the ship leaves."
                    };
                case ShopKind.Flares:
                    return new ShopOffer
                    {
                        Name = $"{Content.Flares.displayName} x{Content.FlaresPerPack}", Type = "Equipment", Price = Content.FlarePrice,
                        Description = "Brighten someone's night! Throw one to light an area for a minute. Small things keep out of it."
                    };
                case ShopKind.Floodlights:
                    return new ShopOffer
                    {
                        Name = "Ship Floodlights", Type = "Ship upgrade", Price = Content.FloodlightsPrice,
                        Description = "A warm welcome home! Lights the ground around the ship after sundown; small things keep their distance.",
                        Blocked = gm.HasFloodlights ? "Installed" : null
                    };
                case ShopKind.Walkie:
                    return new ShopOffer
                    {
                        Name = Content.Walkie.displayName, Type = "Equipment", Price = Content.WalkiePrice,
                        Description = $"Teamwork makes the dream work! Hold {Keys.Label(GameKey.PushToTalk)} to reach every crewmate carrying one, at any distance.",
                        Blocked = inv.CountItem(Content.Walkie) > 0 ? "Owned" : null
                    };
                case ShopKind.JerryCan:
                    return new ShopOffer
                    {
                        Name = "Jerry Can", Type = "Buggy", Price = Content.JerryCanPrice,
                        Description = "Fuel is not included! Carry it in both hands to the buggy's hood and hold E to pour. Heavy."
                    };
                case ShopKind.RepairKit:
                    return new ShopOffer
                    {
                        Name = Content.RepairKit.displayName, Type = "Buggy", Price = Content.RepairKitPrice,
                        Description = "Dents happen! Hold E at the buggy's hood to patch it up. It takes bag space."
                    };
                case ShopKind.Armor:
                    return new ShopOffer
                    {
                        Name = "Plate Vest", Type = "Equipment", Price = Content.ArmorPrice,
                        Description = "Safety first! Takes the edge off whatever hits you. Worn, so it never takes a slot.",
                        Blocked = gm.HasArmor ? "Owned" : null
                    };
                case ShopKind.AnimalCall:
                    return new ShopOffer
                    {
                        Name = Content.AnimalCall.displayName, Type = "Equipment", Price = Content.AnimalCallPrice,
                        Description = "Why walk to work? Blow it outside and a calm herd trots over. Hungry neighbours hear it too!"
                    };
                case ShopKind.BearTrap:
                    return new ShopOffer
                    {
                        Name = Content.BearTrap.displayName, Type = "Equipment", Price = Content.BearTrapPrice,
                        Description = "Nobody leaves early! Set it down and it holds the first animal that steps in. Hold E to take it back."
                    };
                case ShopKind.SkinningKnife:
                    return new ShopOffer
                    {
                        Name = "Skinning Knife", Type = "Crew upgrade", Price = Content.SkinningKnifePrice,
                        Description = "Steady hands, happy shareholders! Your cuts forgive a little wobble. The whole crew gets one.",
                        Blocked = gm.Has(CrewUpgrade.SkinningKnife) ? "Owned" : null
                    };
                case ShopKind.BedRails:
                    return new ShopOffer
                    {
                        Name = "Bed Rails", Type = "Buggy upgrade", Price = Content.BedRailsPrice,
                        Description = "No passenger left behind! Taller rails hold more of the herd in the buggy bed.",
                        Blocked = gm.Has(CrewUpgrade.BedRails) ? "Installed" : null
                    };
                case ShopKind.Winch:
                    return new ShopOffer
                    {
                        Name = "Winch", Type = "Buggy upgrade", Price = Content.WinchPrice,
                        Description = "Heavy lifting is our business! Park near a body and hold E at the tail to haul it aboard.",
                        Blocked = gm.Has(CrewUpgrade.Winch) ? "Installed" : null
                    };
                case ShopKind.Waders:
                    return new ShopOffer
                    {
                        Name = "Waders", Type = "Equipment", Price = Content.WadersPrice,
                        Description = "Mud? What mud! Stride through it quickly and quietly. Worn, so they never take a slot.",
                        Blocked = gm.Wears(WornGear.Waders) ? "Owned" : null
                    };
                default: // Bag
                {
                    int next = inv.BagTierIndex + 1;
                    if (next > Content.TopBagForSale)
                        return new ShopOffer { Name = "Bag upgrade", Type = "Bag", Description = "You have the biggest bag.", Blocked = "Maxed" };
                    BagTier b = Content.Bags[next];
                    return new ShopOffer
                    {
                        Name = b.Name, Type = "Bag upgrade", Price = b.Price,
                        Description = "Room for ambition! More space, and you can carry more before it slows you down."
                    };
                }
            }
        }

        /// <summary>The item an offer hands over (null for upgrades and weapons).</summary>
        private static ItemData ItemFor(ShopKind kind, out int count)
        {
            count = 1;
            switch (kind)
            {
                case ShopKind.Rounds: count = Content.RoundsPerPack; return Content.PistolRounds;
                case ShopKind.Bolts: count = Content.BoltsPerPack; return Content.Bolts;
                case ShopKind.RifleRounds: count = Content.RifleRoundsPerPack; return Content.RifleRounds;
                case ShopKind.Medkit: return Content.Medkit;
                case ShopKind.AnimalCall: return Content.AnimalCall;
                case ShopKind.BearTrap: return Content.BearTrap;
                case ShopKind.Lure: return Content.BossLure;
                case ShopKind.Flashlight: return Content.Flashlight;
                case ShopKind.Tablet: return Content.Tablet;
                case ShopKind.Walkie: return Content.Walkie;
                case ShopKind.RepairKit: return Content.RepairKit;
                case ShopKind.GlowSticks: count = Content.GlowSticksPerPack; return Content.GlowSticks;
                case ShopKind.Flares: count = Content.FlaresPerPack; return Content.Flares;
                default: return null;
            }
        }

        /// <summary>True if it can be bought right now; otherwise a short reason for the player.</summary>
        public static bool CanBuy(ShopKind kind, GameManager gm, PlayerInventory inv, out string reason)
        {
            if (!IsOpen(kind, gm))
            {
                reason = "Not available yet";
                return false;
            }
            ShopOffer offer = Get(kind, gm, inv);
            if (offer.Blocked != null)
            {
                reason = offer.Blocked;
                return false;
            }
            if (gm.Credits < offer.Price)
            {
                reason = $"Need {offer.Price - gm.Credits} more {Names.Currency}";
                return false;
            }

            if (kind == ShopKind.Pistol || kind == ShopKind.Smg || kind == ShopKind.Sniper || kind == ShopKind.Rifle)
            {
                reason = HasFreeHotbarSlot(inv) ? null : "Your quick slots are full";
                return reason == null;
            }
            if (kind == ShopKind.Crossbow)
            {
                if (!HasFreeHotbarSlot(inv)) { reason = "Your quick slots are full"; return false; }
                return inv.CanFit(Content.Bolts, Content.CrossbowBolts - Content.Crossbow.magazineSize, out reason);
            }
            ItemData item = ItemFor(kind, out int count);
            if (item == null)
            {
                reason = null;
                return true;
            }
            // Tools go to a free quick slot (or onto a stack there), otherwise into the bag.
            if (PlayerInventory.IsTool(item) && (HasFreeHotbarSlot(inv) || inv.FindTool(item.kind) != null && item.maxStack > 1))
            {
                reason = null;
                return true;
            }
            return inv.CanFit(item, count, out reason);
        }

        /// <summary>True while a crewmate's order is waiting for the host's answer.</summary>
        public static bool Ordering { get; private set; }

        public static bool TryBuy(ShopKind kind, GameManager gm, PlayerInventory inv, out string message)
        {
            if (Ordering)
            {
                message = "Order in progress...";
                return false;
            }
            if (!CanBuy(kind, gm, inv, out message)) return false;
            ShopOffer offer = Get(kind, gm, inv);

            // Co-op: the credits are shared and the host keeps the books. Ask; the goods arrive with the answer.
            if (Networking.Net.IsClientOnly)
            {
                if (Networking.NetGame.Instance == null) return false;
                Ordering = true;
                Networking.NetGame.Instance.BuyRpc((int)kind, offer.Price);
                message = $"Ordered <color=#F2E86D>{offer.Name}</color>...";
                return true;
            }

            if (!Apply(kind, gm, inv, out message)) return false;
            gm.TrySpend(offer.Price);
            EconomyLog.Write("note", "bought " + offer.Name, -offer.Price);
            message = $"Bought <color=#F2E86D>{offer.Name}</color>  (-{Names.Scrip(offer.Price)})";
            return true;
        }

        /// <summary>Host: things a crewmate buys for the whole ship (applied on the host, then synced).</summary>
        public static void ApplyShipWide(ShopKind kind, GameManager gm, Networking.NetPlayer buyer = null)
        {
            if (kind == ShopKind.Floodlights) gm.HasFloodlights = true;
            if (kind == ShopKind.SkinningKnife) gm.Upgrades |= CrewUpgrade.SkinningKnife;
            if (kind == ShopKind.BedRails) gm.Upgrades |= CrewUpgrade.BedRails;
            if (kind == ShopKind.Winch) gm.Upgrades |= CrewUpgrade.Winch;
            if (kind == ShopKind.Licence) Regions.Unlock(gm.LicenceForSale);
            if (kind == ShopKind.HandSled) Vehicles.Sled.Buy(gm); // the host owns the sled
            if (kind == ShopKind.JerryCan && buyer != null) // a network object: the host puts it in front of whoever paid
                Vehicles.JerryCan.Spawn(buyer.transform.position + buyer.transform.forward * 0.9f + Vector3.up * 0.8f);
        }

        /// <summary>Crewmate: the host answered an order (the credits are already spent if it went through).</summary>
        public static void CompleteRemotePurchase(ShopKind kind, bool ok, int price)
        {
            Ordering = false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;
            if (!ok)
            {
                UI.Hud.Toast($"Not enough {Names.Currency}: a crewmate spent it first.", 3f);
                Sfx.Play2D(Sfx.Deny);
                return;
            }
            string name = Get(kind, gm, gm.Player.Inventory).Name;
            if (!Apply(kind, gm, gm.Player.Inventory, out string reason))
            {
                // It no longer fits: drop it at your feet rather than lose it.
                ItemData item = ItemFor(kind, out int count);
                if (item != null)
                    World.WorldItem.Spawn(item, count, item.kind == ItemKind.Light ? 100 : 0,
                        gm.Player.transform.position + gm.Player.transform.forward + Vector3.up);
                UI.Hud.Toast(reason ?? "No room: dropped at your feet.", 3f);
                return;
            }
            Sfx.Play2D(Sfx.Sell);
            UI.Hud.Toast($"Bought <color=#F2E86D>{name}</color>  (-{Names.Scrip(price)})", 3f);
        }

        /// <summary>Hands over what was bought (into a quick slot, the bag, or your kit).</summary>
        private static bool Apply(ShopKind kind, GameManager gm, PlayerInventory inv, out string message)
        {
            message = null;
            bool ok;
            string reason = null;
            switch (kind)
            {
                case ShopKind.Pistol: ok = inv.TryAddWeapon(Content.Pistol); break;
                case ShopKind.Smg: ok = inv.TryAddWeapon(Content.Smg); break;
                case ShopKind.Sniper: ok = inv.TryAddWeapon(Content.Sniper); break;
                case ShopKind.Rifle: ok = inv.TryAddWeapon(Content.Rifle); break;
                case ShopKind.Suppressor: gm.Worn |= WornGear.Suppressor; ok = true; break;
                case ShopKind.Crossbow:
                    ok = inv.TryAddWeapon(Content.Crossbow);
                    if (ok && !inv.TryAddToBag(Content.Bolts, Content.CrossbowBolts - Content.Crossbow.magazineSize, 0, out reason))
                        World.WorldItem.Spawn(Content.Bolts, Content.CrossbowBolts - Content.Crossbow.magazineSize, 0, inv.transform.position + inv.transform.forward + Vector3.up);
                    break;
                case ShopKind.Armor: gm.HasArmor = true; ok = true; break;
                case ShopKind.Floodlights: gm.HasFloodlights = true; ok = true; break;
                case ShopKind.SkinningKnife: gm.Upgrades |= CrewUpgrade.SkinningKnife; ok = true; break;
                case ShopKind.BedRails: gm.Upgrades |= CrewUpgrade.BedRails; ok = true; break;
                case ShopKind.Winch: gm.Upgrades |= CrewUpgrade.Winch; ok = true; break;
                case ShopKind.Waders: gm.Worn |= WornGear.Waders; ok = true; break;
                case ShopKind.QuietBoots: gm.Worn |= WornGear.QuietBoots; ok = true; break;
                case ShopKind.GasMask: gm.Worn |= WornGear.GasMask; ok = true; break;
                case ShopKind.Licence:
                    if (!Networking.Net.IsClientOnly) Regions.Unlock(gm.LicenceForSale);
                    ok = true;
                    break;
                case ShopKind.HandSled:
                    if (!Networking.Net.IsClientOnly) Vehicles.Sled.Buy(gm); // a crewmate's order is applied on the host (ApplyShipWide)
                    ok = true;
                    break;
                case ShopKind.JerryCan:
                    if (!Networking.Net.IsClientOnly) // a crewmate's can comes from the host (ApplyShipWide)
                        Vehicles.JerryCan.Spawn(inv.transform.position + inv.transform.forward * 0.9f + Vector3.up * 0.8f);
                    ok = true;
                    break;
                case ShopKind.Bag: ok = inv.UpgradeBag(inv.BagTierIndex + 1); break;
                default:
                {
                    ItemData item = ItemFor(kind, out int count);
                    int value = item.kind == ItemKind.Light ? 100 : 0; // a new flashlight comes charged
                    ok = PlayerInventory.IsTool(item) && inv.TryAddHotbarItem(item, count)
                         || inv.TryAddToBag(item, count, value, out reason);
                    if (ok && item.kind == ItemKind.Light)
                    {
                        InventoryEntry e = inv.FindTool(ItemKind.Light);
                        if (e != null && e.Value == 0) { e.Value = 100; e.Charge = 1f; }
                    }
                    break;
                }
            }

            if (!ok) message = reason ?? "Can't buy that right now";
            return ok;
        }

        private static bool HasFreeHotbarSlot(PlayerInventory inv)
        {
            foreach (InventoryEntry e in inv.Hotbar)
                if (e == null) return true;
            return false;
        }
    }
}
