using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// All prototype content (items, weapons, creatures, bags, balance), created in code from the GDD numbers.
    /// Later these move into ScriptableObject assets edited in the Inspector.
    /// </summary>
    public static class Content
    {
        public static GameBalance Balance;

        public static ItemData Carapace, GildedCarapace, RustbackShell, GildedShell, LurkerGland, GildedGland;
        public static ItemData BossTrophy, PistolRounds, Medkit, BossLure;
        /// <summary>Salvage: loot that isn't a carcass, lying around the sites (and stolen back from Siphons).</summary>
        public static ItemData CopperCoil, BatteryPack, GaugeCluster, BlackBox, TallowBrick, SiphonPouch, PlantLedger;
        /// <summary>A fallen crewmate, carried in both hands back to the ship to revive them (World/DeadBody).</summary>
        public static ItemData CrewBody;
        /// <summary>Walkie-talkie: hold push-to-talk to reach every crewmate who carries one, anywhere (Net/NetVoice).</summary>
        public static ItemData Walkie;
        /// <summary>Burst from one of the Burrow Mother's three back sacs (docs/DESIGN-V2.md section 4): a failed boss attempt still pays.</summary>
        public static ItemData BroodSac;
        /// <summary>Equipment bought from Requisitions (docs/DESIGN-V2.md section 12) and the lit markers they leave.</summary>
        public static ItemData Flashlight, Tablet, GlowSticks, Flares, LitGlowStick, LitFlare;
        /// <summary>A weapon lying on the ground (dropped on death), picked up back onto the hotbar.</summary>
        public static ItemData PistolPickup, CrossbowPickup, SmgPickup, SniperPickup, RiflePickup;
        /// <summary>Ammunition for the Sniper Rifle and the Assault Rifle.</summary>
        public static ItemData RifleRounds;
        /// <summary>Crossbow bolts (N1): shot ones are picked back up from the world or from the carcass they killed.</summary>
        public static ItemData Bolts;
        /// <summary>Calls a calm herd over (Creatures/AnimalCall).</summary>
        public static ItemData AnimalCall;
        /// <summary>The Bear Trap as carried, and as it lies set (World/BearTrap).</summary>
        public static ItemData BearTrap, BearTrapSet;
        /// <summary>Rendering Plant 3 v2 loot (docs/DESIGN-V2.md 5.4).</summary>
        public static ItemData VatValve, NightShiftTags, ReserveDrum;
        /// <summary>The ground pickup for a weapon (null for the knife, which is always re-issued).</summary>
        public static ItemData PickupFor(WeaponData w) => w == Pistol ? PistolPickup : w == Smg ? SmgPickup : w == Crossbow ? CrossbowPickup : w == Sniper ? SniperPickup : w == Rifle ? RiflePickup : null;
        /// <summary>The ammunition item a weapon uses.</summary>
        public static ItemData AmmoFor(WeaponData w) => w != null && w.ammoItem != null ? w.ammoItem : PistolRounds;
        /// <summary>Re-issuing a dead contractor aboard the ship (instead of waiting to be carried back).</summary>
        public const int RespawnFee = 40;
        /// <summary>Starting credits: enough for everything in the store and every licence in the test game (-dev), nothing in the real one.</summary>
        public static int PlaytestStartCredits => DevMode.Flag ? 20000 : 0;
        public static WeaponData Knife, Pistol, Smg, Sniper, Rifle, Crossbow;

        /// <summary>The weapon ladder, cheapest first (saves find weapons by their name in it).</summary>
        public static WeaponData[] Ladder;
        public static CreatureData Scuttler, Rustback, PipeLurker, BurrowMother, Siphon;

        /// <summary>Bags: index 0 is the starting bag.</summary>
        public static readonly BagTier[] Bags =
        {
            new BagTier("Tallow Satchel", 3, 2, 10f, 0),
            new BagTier("Field Pack", 5, 2, 20f, 60),
            new BagTier("Hauler Frame", 4, 4, 35f, 300),
        };

        /// <summary>The store sells bags up to this tier (kills are hauled, not bagged, so the Hauler Frame is off the shelf).</summary>
        public const int TopBagForSale = 1;

        /// <summary>The Survey Licence into each region, by region number (the first is free). Beating the boss before it puts it on sale.</summary>
        public static readonly int[] LicencePrices = { 0, 0, 400, 1000, 2200, 4000 };

        public const int HotbarSlots = 4;

        // Store prices in credits (docs/DESIGN-V2.md 3.2 and 12.3, approved 2026-12-20)
        public const int PistolPrice = 350;
        public const int HandSledPrice = 60;
        public const int CrossbowPrice = 90;
        public const int BoltsPrice = 10;
        public const int BoltsPerPack = 6;
        /// <summary>The Crossbow comes with six bolts: one in the stock, the rest in your bag.</summary>
        public const int CrossbowBolts = 6;
        public const int RoundsPrice = 20;
        public const int RoundsPerPack = 12;
        public const int MedkitPrice = 25;
        public const int LurePrice = 300;
        public const int FlashlightPrice = 40;
        public const int ArmorPrice = 120;
        public const int WalkiePrice = 40;
        public const int TabletPrice = 180;
        public const int GlowStickPrice = 10;
        public const int GlowSticksPerPack = 5;
        public const int FlarePrice = 30;
        public const int FlaresPerPack = 3;
        public const int FloodlightsPrice = 150;
        public const int AnimalCallPrice = 80;
        public const int SkinningKnifePrice = 120;
        public const int BedRailsPrice = 220;
        public const int WadersPrice = 200;
        public const int WinchPrice = 600;
        public const int BearTrapPrice = 180;
        public const int SmgPrice = 500;
        public const int SuppressorPrice = 300;
        public const int SniperPrice = 1400;
        public const int RiflePrice = 2600;
        public const int RifleRoundsPrice = 80;
        public const int RifleRoundsPerPack = 30;
        public const int QuietBootsPrice = 700;
        public const int GasMaskPrice = 1400;
        /// <summary>How far a suppressed shot carries to creatures' ears (a bare gunshot is <see cref="Noise.Gunshot"/>).</summary>
        public const float SuppressedNoise = 14f;
        // Buggy (docs/BUILD-PLAN.md T4)
        public const int FuelPricePerTank = 40;
        public const int JerryCanPrice = 25;
        public const int RepairKitPrice = 60;
        public const int RepairPumpPrice = 60;
        public const int BuggyReplaceFee = 150;
        /// <summary>The first tank is on the company.</summary>
        public const float BuggyStartFuel = 1f;
        public static ItemData RepairKit;
        /// <summary>Region 1's herd grazer (docs/BUILD-PLAN.md T10, M1.3) and the loot item behind its carcass value.</summary>
        public static CreatureData Kiter, Chameleon, Stalker, BullKiter;
        public static ItemData ChameleonHide, GildedChameleonHide;
        public static ItemData KiterHide, GildedKiterHide;
        /// <summary>The lure (and other night gear) opens in the store from this cycle on.</summary>
        public const int LateGearCycle = 2;
        public const int Planet2TravelCost = 180;

        /// <summary>Every item and creature has a number, so they can be named in network messages.</summary>
        public static ItemData[] Items;
        public static CreatureData[] Creatures;

        public static ItemData ItemById(int id) => Items != null && id >= 0 && id < Items.Length ? Items[id] : null;
        public static int IdOf(ItemData item) => item == null ? -1 : System.Array.IndexOf(Items, item);
        public static CreatureData CreatureById(int id) => Creatures != null && id >= 0 && id < Creatures.Length ? Creatures[id] : null;
        public static int IdOf(CreatureData data) => data == null ? -1 : System.Array.IndexOf(Creatures, data);

        public static void Load()
        {
            Balance = ScriptableObject.CreateInstance<GameBalance>();
            // 12-minute day (docs/DESIGN-V2.md 1.2): dawn 45 s, day 330 s, dusk 60 s, night 285 s (about 36 s per clock hour at night).
            Balance.dawnSeconds = 45f;
            Balance.daySeconds = 330f;
            Balance.duskSeconds = 60f;
            Balance.nightSeconds = 285f;
            // The climb across Planet 1 (docs/ECONOMY-PLAN.html): a gentle first quota, then steep.
            Balance.quotaByCycle = new[] { 250, 700, 1600, 3500, 7000 };
            Balance.crewQuotaMultiplier = new[] { 1f, 1.6f, 2.1f, 2.5f };

            Color rust = new Color(0.72f, 0.42f, 0.2f);
            Color gold = new Color(1f, 0.78f, 0.2f);

            //                       name                    value  kg     size stack kind            colour
            Carapace = Item("Scuttler Carapace", 12, 1f, 1, 3, ItemKind.Loot, rust);
            GildedCarapace = Item("Gilded Carapace", 120, 1f, 1, 3, ItemKind.Loot, gold, true);
            RustbackShell = Item("Rustback Shell", 70, 5f, 4, 1, ItemKind.Loot, new Color(0.45f, 0.32f, 0.24f));
            GildedShell = Item("Gilded Rustback Shell", 700, 5f, 4, 1, ItemKind.Loot, gold, true);
            LurkerGland = Item("Lurker Gland", 35, 0.5f, 1, 3, ItemKind.Loot, new Color(0.3f, 0.8f, 0.4f), true);
            GildedGland = Item("Gilded Lurker Gland", 350, 0.5f, 1, 3, ItemKind.Loot, gold, true);
            PistolRounds = Item(".38 Rounds", 0, 0.02f, 1, 48, ItemKind.Ammo, new Color(0.8f, 0.7f, 0.3f));
            Medkit = Item("Patch Kit", 0, 0.5f, 1, 3, ItemKind.Medkit, new Color(0.95f, 0.95f, 0.95f));
            BossLure = Item("Brood Lure", 0, 1f, 1, 1, ItemKind.Lure, new Color(1f, 0.15f, 0.1f), true);

            // Too big for any bag: carried in both hands (a two-person carry once co-op exists).
            BossTrophy = Item("Burrow Mother Trophy", 300, 12f, 4, 1, ItemKind.Loot, new Color(0.85f, 0.25f, 0.15f), true);
            BossTrophy.twoHanded = true;

            Carapace.shape = GildedCarapace.shape = ItemShape.Dome;
            RustbackShell.shape = GildedShell.shape = ItemShape.Dome;
            LurkerGland.shape = GildedGland.shape = BossTrophy.shape = BossLure.shape = ItemShape.Blob;

            //                          name               value  kg    size stack kind           colour
            CopperCoil = Item("Copper Coil", 12, 1.5f, 1, 3, ItemKind.Loot, new Color(0.78f, 0.45f, 0.25f));
            BatteryPack = Item("Battery Pack", 24, 3f, 2, 1, ItemKind.Loot, new Color(0.25f, 0.55f, 0.5f));
            GaugeCluster = Item("Gauge Cluster", 16, 1f, 1, 2, ItemKind.Loot, new Color(0.5f, 0.5f, 0.52f));
            BlackBox = Item("Flight Recorder", 70, 4f, 2, 1, ItemKind.Loot, new Color(0.95f, 0.45f, 0.1f), true);
            TallowBrick = Item("Tallow Brick", 18, 2f, 1, 2, ItemKind.Loot, new Color(0.86f, 0.8f, 0.58f));
            SiphonPouch = Item("Siphon Pouch", 22, 0.5f, 1, 3, ItemKind.Loot, new Color(0.62f, 0.5f, 0.62f));
            CopperCoil.shape = ItemShape.Coil;
            BatteryPack.shape = ItemShape.Cylinder;
            BlackBox.shape = TallowBrick.shape = ItemShape.Brick;
            SiphonPouch.shape = ItemShape.Blob;
            PlantLedger = Item("Rendering Ledger", 120, 1f, 1, 1, ItemKind.Loot, new Color(0.6f, 0.16f, 0.1f), true);
            PlantLedger.shape = ItemShape.Brick;
            CrewBody = Item("Fallen Contractor", 0, 30f, 4, 1, ItemKind.Body, new Color(0.55f, 0.47f, 0.32f));
            CrewBody.twoHanded = true;
            Walkie = Item("Walkie-Talkie", 0, 0.3f, 1, 1, ItemKind.Radio, new Color(0.95f, 0.72f, 0.12f));
            Walkie.description = "Hold push-to-talk to reach every crewmate carrying one, at any distance.";
            Walkie.shape = ItemShape.Brick;
            BroodSac = Item("Brood Sac", 40, 1f, 1, 3, ItemKind.Loot, new Color(0.9f, 0.3f, 0.2f), true);
            BroodSac.shape = ItemShape.Blob;

            // Equipment: no sell value, takes a quick slot or bag space (docs/DESIGN-V2.md 12.2).
            Flashlight = Item("Flashlight", 0, 0.4f, 1, 1, ItemKind.Light, new Color(0.85f, 0.7f, 0.2f));
            Flashlight.description = "Works from a quick slot, clipped to your chest. Hold it for the full beam. F toggles. Recharges aboard.";
            Flashlight.shape = ItemShape.Cylinder;
            Tablet = Item("Survey Tablet", 0, 0.6f, 1, 1, ItemKind.Tablet, new Color(0.25f, 0.45f, 0.5f), true);
            Tablet.description = "Carry it for the compass. Hold it and click to ping nearby loot.";
            Tablet.shape = ItemShape.Brick;
            GlowSticks = Item("Glow Sticks", 0, 0.1f, 1, GlowSticksPerPack, ItemKind.GlowStick, new Color(0.45f, 1f, 0.45f), true);
            GlowSticks.description = "Hold and click to drop one. Lasts until the ship leaves.";
            GlowSticks.shape = ItemShape.Cylinder;
            Flares = Item("Signal Flares", 0, 0.3f, 1, FlaresPerPack, ItemKind.Flare, new Color(0.95f, 0.25f, 0.2f));
            Flares.description = "Hold and click to throw one. Burns for a minute; lone Scuttlers keep out of the light.";
            Flares.shape = ItemShape.Cylinder;
            LitGlowStick = Item("Glow Stick", 0, 0.1f, 1, 1, ItemKind.LitMarker, new Color(0.45f, 1f, 0.45f), true);
            LitGlowStick.colour = new Color(0.45f, 1f, 0.45f);
            LitGlowStick.markerRange = 4f;
            LitGlowStick.shape = ItemShape.Cylinder;
            LitFlare = Item("Burning Flare", 0, 0.3f, 1, 1, ItemKind.LitMarker, new Color(1f, 0.3f, 0.2f), true);
            LitFlare.markerRange = 14f;
            LitFlare.markerSeconds = 60f;
            LitFlare.shape = ItemShape.Cylinder;

            Knife = ScriptableObject.CreateInstance<WeaponData>();
            Knife.displayName = "Combat Knife";
            Knife.typeName = "Melee";
            Knife.blurb = "Standard issue. Quiet. Deadly from behind, or on anything that hasn't noticed you.";
            Knife.isMelee = true;
            Knife.damage = 25f;
            Knife.weakPointMultiplier = 2f;
            Knife.backstabMultiplier = 2.5f;
            Knife.range = 2.3f;
            Knife.fireRate = 110f; // one swing every 0.55 s
            Knife.weight = 0.5f;
            Knife.swingWindUp = 0.13f;
            Knife.swingStrike = 0.09f;
            Knife.swingRecover = 0.3f;
            Knife.organBurstChance = 0.10f;

            Bolts = Item("Crossbow Bolts", 0, 0.05f, 1, 12, ItemKind.Ammo, new Color(0.45f, 0.3f, 0.18f));
            Bolts.description = "Bolts for the Crossbow. The ones that find a body come back when you pick it up or cut it.";
            Bolts.shape = ItemShape.Cylinder;
            Crossbow = ScriptableObject.CreateInstance<WeaponData>();
            Crossbow.displayName = "Crossbow";
            Crossbow.typeName = "Hunting crossbow";
            Crossbow.blurb = "Silent. One bolt, a slow reload, and the cleanest kill there is.";
            Crossbow.price = CrossbowPrice;
            Crossbow.damage = 34f;                 // a Kiter (60 hp): one head or neck hit, or two body hits
            Crossbow.weakPointMultiplier = 2f;
            Crossbow.range = 200f;                 // how far a bolt flies before it is gone
            Crossbow.fireRate = 60f;
            Crossbow.automatic = false;
            Crossbow.magazineSize = 1;
            Crossbow.reloadSeconds = 2.2f;
            Crossbow.baseSpread = 0f;
            Crossbow.movingSpread = 2f;
            Crossbow.recoilResetSeconds = 0.5f;
            Crossbow.weight = 2.5f;
            Crossbow.projectile = true;
            Crossbow.projectileSpeed = 70f;
            Crossbow.noiseRadius = 6f;
            Crossbow.quiet = true;
            Crossbow.organBurstChance = 0.10f;
            Crossbow.ammoItem = Bolts;
            CrossbowPickup = Item(Crossbow.displayName, 0, Crossbow.weight, 2, 1, ItemKind.Weapon, new Color(0.35f, 0.24f, 0.15f));
            CrossbowPickup.weapon = Crossbow;
            CrossbowPickup.description = Crossbow.blurb;
            CrossbowPickup.shape = ItemShape.Brick;

            Pistol = ScriptableObject.CreateInstance<WeaponData>();
            Pistol.displayName = "Service Pistol";
            Pistol.typeName = ".38 sidearm";
            Pistol.blurb = "Semi-automatic. Accurate standing still. Loud: creatures hear it.";
            Pistol.price = PistolPrice;
            Pistol.damage = 18f;
            Pistol.weakPointMultiplier = 2.5f;
            Pistol.range = 120f;
            Pistol.fireRate = 400f;
            Pistol.automatic = false;
            Pistol.magazineSize = 12;
            Pistol.reloadSeconds = 1.4f;
            Pistol.baseSpread = 0f;
            Pistol.movingSpread = 3f;
            Pistol.recoilPattern = new[]
            {
                new Vector2(0f, 1.6f), new Vector2(0.3f, 1.4f), new Vector2(-0.4f, 1.5f),
                new Vector2(0.5f, 1.3f), new Vector2(-0.2f, 1.6f)
            };
            Pistol.recoilResetSeconds = 0.45f;
            Pistol.weight = 1f;
            Pistol.organBurstChance = 0.25f;
            PistolPickup = Item(Pistol.displayName, 0, Pistol.weight, 2, 1, ItemKind.Weapon, new Color(0.3f, 0.3f, 0.32f));
            PistolPickup.weapon = Pistol;
            PistolPickup.description = Pistol.blurb;
            PistolPickup.shape = ItemShape.Brick;

            // Rendering Plant 3, version 2 (docs/DESIGN-V2.md 5.4): the deep loot that makes bags and a second crewmate matter.
            VatValve = Item("Vat Valve", 90, 14f, 4, 1, ItemKind.Loot, new Color(0.62f, 0.2f, 0.14f));
            VatValve.twoHanded = true;
            VatValve.shape = ItemShape.Coil;
            VatValve.description = "A brass pressure valve off a rendering vat. Heavy: both hands.";
            NightShiftTags = Item("Night Shift Tags", 35, 0.1f, 1, 3, ItemKind.Loot, new Color(0.75f, 0.75f, 0.72f));
            NightShiftTags.shape = ItemShape.Brick;
            NightShiftTags.description = "Steel ID tags on a ring. The night shift went down and didn't come back.";
            ReserveDrum = Item("Tallow Reserve Drum", 160, 25f, 4, 1, ItemKind.Loot, new Color(0.86f, 0.78f, 0.5f));
            ReserveDrum.twoHanded = true;
            ReserveDrum.shape = ItemShape.Cylinder;
            ReserveDrum.description = "Company reserve stock, sealed. 25 kg: both hands, and slow.";

            // Fragile haul (docs/MECHANICS-PROPOSALS.md): bumps and drops cost value. 0 sturdy .. 1 very fragile.
            GaugeCluster.fragility = 0.8f; BlackBox.fragility = 0.6f; PlantLedger.fragility = 0.5f; VatValve.fragility = 0.5f;
            ReserveDrum.fragility = 0.6f; BatteryPack.fragility = 0.5f; BossTrophy.fragility = 0.7f;
            GildedCarapace.fragility = 0.6f; GildedShell.fragility = 0.5f; GildedGland.fragility = 0.7f;
            LurkerGland.fragility = 0.3f; BroodSac.fragility = 0.4f; SiphonPouch.fragility = 0.2f; RustbackShell.fragility = 0.05f;
            // Carapaces, bricks, coils and tags stay at 0: sturdy.

            // The rest of the ladder: each goes on sale with a region boss (Deeds).
            Smg = Preview("SMG", "Submachine gun", "Sprays 30 rounds fast. Burns ammo, weak at range.", 3, 500, 11f, 850f, true, 30, 60f, 1.5f);
            Sniper = Preview("Sniper Rifle", "Bolt-action", "Five heavy rounds. Finds weak points from very far away.", 4, 1400, 90f, 45f, false, 5, 300f, 3f);
            Rifle = Preview("Assault Rifle", "Fully automatic", "Strong at every range, once you learn its recoil.", 5, 2600, 24f, 600f, true, 30, 150f, 2f);
            Smg.organBurstChance = 0.35f;
            Smg.planet = 1; // on sale on the first planet, once the Bloomfen boss is down (Deeds)
            Smg.weight = 2.2f;
            Smg.reloadSeconds = 2f;
            Smg.baseSpread = 0.6f;
            Smg.movingSpread = 4f;
            Smg.recoilPattern = SmgRecoil();
            Smg.recoilResetSeconds = 0.3f;
            SmgPickup = Item(Smg.displayName, 0, Smg.weight, 2, 1, ItemKind.Weapon, new Color(0.2f, 0.21f, 0.23f));
            SmgPickup.weapon = Smg;
            SmgPickup.description = Smg.blurb;
            SmgPickup.shape = ItemShape.Brick;
            RifleRounds = Item("Rifle Rounds", 0, 0.03f, 1, 60, ItemKind.Ammo, new Color(0.72f, 0.52f, 0.2f));
            RifleRounds.description = "Long rounds for the Sniper Rifle and the Assault Rifle.";
            RifleRounds.shape = ItemShape.Brick;

            Sniper.organBurstChance = 0.20f;
            Sniper.planet = 1;
            Sniper.weight = 4f;
            Sniper.reloadSeconds = 2.8f;
            Sniper.ammoItem = RifleRounds;
            Sniper.noiseRadius = Noise.Gunshot * 1.5f;
            Sniper.scopeZoom = 4f;
            Sniper.scopeZoomFar = 8f;
            Sniper.boltAction = true;
            Sniper.baseSpread = 5f; // from the hip; through the scope it is perfect (WeaponController.Scope)
            Sniper.movingSpread = 6f;
            Sniper.recoilPattern = new[] { new Vector2(0.25f, 2.6f) };
            SniperPickup = Item(Sniper.displayName, 0, Sniper.weight, 2, 1, ItemKind.Weapon, new Color(0.35f, 0.23f, 0.14f));
            SniperPickup.weapon = Sniper;
            SniperPickup.description = Sniper.blurb;
            SniperPickup.shape = ItemShape.Brick;

            Rifle.organBurstChance = 0.35f;
            Rifle.planet = 1;
            Rifle.weight = 3.4f;
            Rifle.reloadSeconds = 2.2f;
            Rifle.ammoItem = RifleRounds;
            Rifle.baseSpread = 0.3f;
            Rifle.movingSpread = 4f;
            Rifle.recoilPattern = RifleRecoil();
            Rifle.recoilResetSeconds = 0.35f;
            RiflePickup = Item(Rifle.displayName, 0, Rifle.weight, 2, 1, ItemKind.Weapon, new Color(0.2f, 0.21f, 0.23f));
            RiflePickup.weapon = Rifle;
            RiflePickup.description = Rifle.blurb;
            RiflePickup.shape = ItemShape.Brick;
            Ladder = new[] { Knife, Pistol, Smg, Sniper, Rifle };

            Scuttler = Creature("Scuttler", CreatureRole.Fodder, 40f, 9f, 3.6f, new Color(0.55f, 0.3f, 0.15f),
                new Vector3(0.9f, 0.45f, 1.1f), Carapace, GildedCarapace, 12);
            Scuttler.staggerDamage = 30f;
            Scuttler.attackRange = 1.2f;
            Scuttler.attackCooldown = 1.6f;
            Scuttler.tellDuration = 0.45f;
            Scuttler.nightAggressionRange = 22f;
            Scuttler.silhouette = "Low and wide, six legs";
            Scuttler.attackTell = "Clicks and rears up, then lunges where you stood";

            Rustback = Creature("Rustback", CreatureRole.Tank, 170f, 25f, 2f, new Color(0.35f, 0.26f, 0.2f),
                new Vector3(1.8f, 1.2f, 2.4f), RustbackShell, GildedShell, 35);
            Rustback.staggerDamage = 70f;
            Rustback.attackRange = 2f;
            Rustback.attackCooldown = 3f;
            Rustback.tellDuration = 1f;
            Rustback.nightAggressionRange = 12f;
            Rustback.attackTell = "Paws the ground and roars, then charges in a straight line";

            PipeLurker = Creature("Pipe Lurker", CreatureRole.Ambusher, 55f, 8f, 6.5f, new Color(0.14f, 0.17f, 0.14f),
                new Vector3(0.7f, 0.5f, 1.6f), LurkerGland, GildedGland, 28);
            PipeLurker.nightOnly = true;
            PipeLurker.staggerDamage = 35f;
            PipeLurker.attackRange = 1.4f;
            PipeLurker.tellDuration = 0.35f;
            PipeLurker.nightSpeedMultiplier = 1f;
            PipeLurker.attackTell = "Hisses, then leaps to grab and pin you";

            BurrowMother = Creature("Burrow Mother", CreatureRole.Boss, 900f, 30f, 3.4f, new Color(0.5f, 0.18f, 0.1f),
                new Vector3(4f, 2.5f, 5f), BossTrophy, null, 300);
            BurrowMother.staggerDamage = 160f;
            BurrowMother.attackRange = 2.8f;
            BurrowMother.attackCooldown = 2.2f;
            BurrowMother.tellDuration = 0.9f;
            BurrowMother.rareVariantChance = 0f;
            BurrowMother.nightSpeedMultiplier = 1f;

            // Region 1's boss (M4.2): a 6 m Kiter, called by the region's lure.
            BullKiter = Creature("Bull Kiter", CreatureRole.Boss, 900f, 30f, 3.6f, new Color(0.23f, 0.43f, 0.45f),
                new Vector3(2.4f, 6f, 3.6f), KiterHide, null, 300);
            BullKiter.staggerDamage = 160f;
            BullKiter.attackRange = 2.8f;
            BullKiter.attackCooldown = 1.6f;
            BullKiter.tellDuration = 1f;
            BullKiter.rareVariantChance = 0f;
            BullKiter.nightSpeedMultiplier = 1f;
            BullKiter.silhouette = "Six metres of stilt legs under two golden bladders, a gold crest down its neck";
            BullKiter.attackTell = "Bladders swell before it stomps; its neck draws back before it slams; it paws before it charges";

            // The Siphon: a fast, harmless-looking thief. It snatches loot and runs; kill it and it drops everything.
            Siphon = Creature("Siphon", CreatureRole.Thief, 30f, 0f, 7.2f, new Color(0.42f, 0.36f, 0.46f),
                new Vector3(0.6f, 0.45f, 0.9f), SiphonPouch, null, 10);
            Siphon.staggerDamage = 15f;
            Siphon.rareVariantChance = 0f;
            Siphon.nightSpeedMultiplier = 1f;
            Siphon.attackTell = "Sniffs at your bag, then darts in and snatches something";

            RepairKit = Item("Repair Kit", 0, 3f, 2, 1, ItemKind.RepairKit, new Color(0.78f, 0.59f, 0.18f));
            RepairKit.description = "Hold E at the buggy hood to patch it up (half its health).";
            RepairKit.shape = ItemShape.Brick;

            KiterHide = Item("Kiter Hide", 18, 2f, 2, 1, ItemKind.Loot, new Color(0.31f, 0.52f, 0.5f));
            GildedKiterHide = Item("Gilded Kiter Hide", 180, 2f, 2, 1, ItemKind.Loot, gold, true);
            Kiter = Creature("Kiter", CreatureRole.Grazer, 60f, 0f, 3.2f, new Color(0.31f, 0.52f, 0.5f),
                new Vector3(1.1f, 2.2f, 1.5f), KiterHide, GildedKiterHide, 18);
            Kiter.staggerDamage = 40f;
            Kiter.rareVariantChance = 0.03f;
            Kiter.nightSpeedMultiplier = 1f;
            Kiter.silhouette = "Tall and teal on stilt legs, a golden bladder floating above";
            Kiter.attackTell = "Never attacks: it bolts, or floats away";

            ChameleonHide = Item("Chameleon Hide", 30, 3f, 2, 1, ItemKind.Loot, new Color(0.45f, 0.55f, 0.3f));
            GildedChameleonHide = Item("Gilded Chameleon Hide", 300, 3f, 2, 1, ItemKind.Loot, gold, true);
            Chameleon = Creature("Chameleon", CreatureRole.Camouflage, 90f, 20f, 3.6f, new Color(0.42f, 0.55f, 0.28f),
                new Vector3(0.9f, 0.8f, 2.5f), ChameleonHide, GildedChameleonHide, 30);
            Chameleon.staggerDamage = 45f;
            Chameleon.rareVariantChance = 0.02f;
            Chameleon.nightSpeedMultiplier = 1.15f;
            Chameleon.attackRange = 1.6f;
            Chameleon.tellDuration = 0.4f;
            Chameleon.silhouette = "Long and low, a curled tail, eyes on turrets; the colour of the ground";
            Chameleon.attackTell = "Curls its tail and hisses, then lunges";

            // The Stalker (T6): one per run, from day 2, only after dusk. Its rules are in Creatures/Stalker.
            Stalker = Creature("Stalker", CreatureRole.Stalker, 3000f, 40f, 4f, new Color(0.11f, 0.08f, 0.15f),
                new Vector3(0.8f, 2.6f, 0.8f), null, null, 250);
            Stalker.staggerDamage = 1e9f; // nothing staggers it
            Stalker.rareVariantChance = 0f;
            Stalker.nightSpeedMultiplier = 1f;
            Stalker.attackRange = 0.5f;
            Stalker.silhouette = "Tall and thin, arms to the ground; two small coral eyes at the edge of your sight";
            Stalker.attackTell = "Fast steps behind you";

            AnimalCall = Item("Animal Call", 0, 0.3f, 1, 1, ItemKind.Call, new Color(0.76f, 0.38f, 0.18f));
            AnimalCall.description = "Hold it and click, out on foot: a calm herd nearby comes over to graze. Hunters hear it too.";
            AnimalCall.shape = ItemShape.Cylinder;

            BearTrap = Item("Bear Trap", 0, 3f, 2, 1, ItemKind.Trap, new Color(0.56f, 0.23f, 0.15f));
            BearTrap.description = "Hold it and click to set it. The first animal to step in is held. Hold E to take it back.";
            BearTrapSet = Item("Set Bear Trap", 0, 3f, 2, 1, ItemKind.Trap, new Color(0.56f, 0.23f, 0.15f));

            var items = new List<ItemData>
            {
                Carapace, GildedCarapace, RustbackShell, GildedShell, LurkerGland, GildedGland, BossTrophy, PistolRounds, Medkit, BossLure,
                CopperCoil, BatteryPack, GaugeCluster, BlackBox, TallowBrick, SiphonPouch, PlantLedger, CrewBody,
                Walkie, BroodSac, Flashlight, Tablet, GlowSticks, Flares, LitGlowStick, LitFlare, PistolPickup,
                VatValve, NightShiftTags, ReserveDrum, RepairKit, KiterHide, GildedKiterHide, Bolts, CrossbowPickup, ChameleonHide, GildedChameleonHide, AnimalCall, BearTrap, BearTrapSet, SmgPickup, SniperPickup, RiflePickup, RifleRounds // the index is an item's network id
            };
            var creatures = new List<CreatureData> { Scuttler, Rustback, PipeLurker, BurrowMother, Siphon, Kiter, Chameleon, Stalker, BullKiter };
            SpeciesKits.Load(items, creatures); // the animals of Regions 2 to 5 (Creatures/Species)
            Items = items.ToArray();
            Creatures = creatures.ToArray();
        }

        /// <summary>The SMG's kick, the same every burst so it can be learned: straight up, then off to the right, then back left.</summary>
        private static Vector2[] SmgRecoil()
        {
            var p = new Vector2[30];
            for (int i = 0; i < p.Length; i++)
                p[i] = i < 7 ? new Vector2(0f, 0.85f) : i < 17 ? new Vector2(0.45f, 0.3f) : new Vector2(-0.5f, 0.2f);
            return p;
        }

        /// <summary>The Assault Rifle's kick: a hard climb, then a long swing left and back right (the SMG goes the other way).</summary>
        private static Vector2[] RifleRecoil()
        {
            var p = new Vector2[30];
            for (int i = 0; i < p.Length; i++)
                p[i] = i < 8 ? new Vector2(0f, 0.95f) : i < 18 ? new Vector2(-0.5f, 0.3f) : new Vector2(0.55f, 0.2f);
            return p;
        }

        private static WeaponData Preview(string name, string type, string blurb, int planet, int price, float damage,
            float rate, bool auto, int mag, float range, float weakMultiplier)
        {
            var w = ScriptableObject.CreateInstance<WeaponData>();
            w.displayName = name;
            w.typeName = type;
            w.blurb = blurb;
            w.planet = planet;
            w.price = price;
            w.damage = damage;
            w.fireRate = rate;
            w.automatic = auto;
            w.magazineSize = mag;
            w.range = range;
            w.weakPointMultiplier = weakMultiplier;
            return w;
        }

        private static ItemData Item(string name, int value, float weight, int size, int stack, ItemKind kind,
            Color colour, bool glows = false)
        {
            var item = ScriptableObject.CreateInstance<ItemData>();
            item.displayName = name;
            item.sellValue = value;
            item.weight = weight;
            item.size = size;
            item.maxStack = stack;
            item.kind = kind;
            item.colour = colour;
            item.glows = glows;
            return item;
        }

        private static CreatureData Creature(string name, CreatureRole role, float health, float damage, float speed,
            Color colour, Vector3 size, ItemData loot, ItemData rareLoot, int xp)
        {
            var c = ScriptableObject.CreateInstance<CreatureData>();
            c.displayName = name;
            c.role = role;
            c.maxHealth = health;
            c.attackDamage = damage;
            c.moveSpeed = speed;
            c.colour = colour;
            c.bodySize = size;
            c.loot = loot;
            c.lootCount = 1;
            c.rareLoot = rareLoot;
            c.rareVariantChance = rareLoot != null ? 0.05f : 0f;
            c.xpReward = xp;
            return c;
        }
    }

    /// <summary>
    /// A bag the player can carry: a grid of blocks (Resident Evil style: items take up a shape and you arrange
    /// them), and how much weight before it slows you.
    /// </summary>
    public readonly struct BagTier
    {
        public readonly string Name;
        public readonly int Width, Height;
        public readonly float ComfortableWeight;
        public readonly int Price;

        public int Slots => Width * Height;

        public BagTier(string name, int width, int height, float comfortableWeight, int price)
        {
            Name = name;
            Width = width;
            Height = height;
            ComfortableWeight = comfortableWeight;
            Price = price;
        }
    }
}
