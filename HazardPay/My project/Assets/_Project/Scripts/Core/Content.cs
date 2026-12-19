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
        public static WeaponData Knife, Pistol, Smg, Sniper, Rifle;

        /// <summary>The weapon ladder, one per planet. Only the first two are usable so far; the rest show in the store as previews.</summary>
        public static WeaponData[] Ladder;
        public static CreatureData Scuttler, Rustback, PipeLurker, BurrowMother, Siphon;

        /// <summary>Bags: index 0 is the starting bag.</summary>
        public static readonly BagTier[] Bags =
        {
            new BagTier("Tallow Satchel", 6, 12f, 0),
            new BagTier("Field Pack", 10, 20f, 120),
            new BagTier("Hauler Frame", 16, 35f, 400),
        };

        public const int HotbarSlots = 4;

        // Store prices (scrip)
        public const int PistolPrice = 150;
        public const int RoundsPrice = 10;
        public const int RoundsPerPack = 12;
        public const int MedkitPrice = 30;
        public const int LurePrice = 150;
        public const int FlashlightPrice = 40;
        public const int ArmorPrice = 120;
        public const int Planet2TravelCost = 180;

        public static void Load()
        {
            Balance = ScriptableObject.CreateInstance<GameBalance>();
            // Prototype day: about 8 minutes (the GDD target is about 15).
            Balance.dawnSeconds = 45f;
            Balance.daySeconds = 240f;
            Balance.duskSeconds = 45f;
            Balance.nightSeconds = 150f;

            Color rust = new Color(0.72f, 0.42f, 0.2f);
            Color gold = new Color(1f, 0.78f, 0.2f);

            //                       name                    value  kg     size stack kind            colour
            Carapace = Item("Scuttler Carapace", 12, 1f, 1, 3, ItemKind.Loot, rust);
            GildedCarapace = Item("Gilded Carapace", 120, 1f, 1, 3, ItemKind.Loot, gold, true);
            RustbackShell = Item("Rustback Shell", 45, 5f, 4, 1, ItemKind.Loot, new Color(0.45f, 0.32f, 0.24f));
            GildedShell = Item("Gilded Rustback Shell", 450, 5f, 4, 1, ItemKind.Loot, gold, true);
            LurkerGland = Item("Lurker Gland", 35, 0.5f, 1, 3, ItemKind.Loot, new Color(0.3f, 0.8f, 0.4f), true);
            GildedGland = Item("Gilded Lurker Gland", 350, 0.5f, 1, 3, ItemKind.Loot, gold, true);
            PistolRounds = Item(".38 Rounds", 0, 0.02f, 1, 48, ItemKind.Ammo, new Color(0.8f, 0.7f, 0.3f));
            Medkit = Item("Patch Kit", 0, 0.5f, 1, 3, ItemKind.Medkit, new Color(0.95f, 0.95f, 0.95f));
            BossLure = Item("Brood Lure", 0, 1f, 1, 1, ItemKind.Lure, new Color(1f, 0.15f, 0.1f), true);

            // Too big for any bag: carried in both hands (a two-person carry once co-op exists).
            BossTrophy = Item("Burrow Mother Trophy", 250, 12f, 4, 1, ItemKind.Loot, new Color(0.85f, 0.25f, 0.15f), true);
            BossTrophy.twoHanded = true;

            Carapace.shape = GildedCarapace.shape = ItemShape.Dome;
            RustbackShell.shape = GildedShell.shape = ItemShape.Dome;
            LurkerGland.shape = GildedGland.shape = BossTrophy.shape = BossLure.shape = ItemShape.Blob;

            //                          name               value  kg    size stack kind           colour
            CopperCoil = Item("Copper Coil", 18, 1.5f, 1, 3, ItemKind.Loot, new Color(0.78f, 0.45f, 0.25f));
            BatteryPack = Item("Battery Pack", 35, 3f, 2, 1, ItemKind.Loot, new Color(0.25f, 0.55f, 0.5f));
            GaugeCluster = Item("Gauge Cluster", 26, 1f, 1, 2, ItemKind.Loot, new Color(0.5f, 0.5f, 0.52f));
            BlackBox = Item("Flight Recorder", 90, 4f, 2, 1, ItemKind.Loot, new Color(0.95f, 0.45f, 0.1f), true);
            TallowBrick = Item("Tallow Brick", 30, 2f, 1, 2, ItemKind.Loot, new Color(0.86f, 0.8f, 0.58f));
            SiphonPouch = Item("Siphon Pouch", 22, 0.5f, 1, 3, ItemKind.Loot, new Color(0.62f, 0.5f, 0.62f));
            CopperCoil.shape = ItemShape.Coil;
            BatteryPack.shape = ItemShape.Cylinder;
            BlackBox.shape = TallowBrick.shape = ItemShape.Brick;
            SiphonPouch.shape = ItemShape.Blob;
            PlantLedger = Item("Rendering Ledger", 120, 1f, 1, 1, ItemKind.Loot, new Color(0.6f, 0.16f, 0.1f), true);
            PlantLedger.shape = ItemShape.Brick;

            Knife = ScriptableObject.CreateInstance<WeaponData>();
            Knife.displayName = "Severance";
            Knife.typeName = "Flensing knife";
            Knife.blurb = "Standard issue. Quiet, harvests fast, deadly from behind.";
            Knife.isMelee = true;
            Knife.damage = 25f;
            Knife.weakPointMultiplier = 2f;
            Knife.backstabMultiplier = 2.5f;
            Knife.range = 2.3f;
            Knife.fireRate = 110f; // one swing every 0.55 s
            Knife.weight = 0.5f;

            Pistol = ScriptableObject.CreateInstance<WeaponData>();
            Pistol.displayName = "Notary";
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

            // Previews of the rest of the ladder (planned stats; sold once their planets exist).
            Smg = Preview("Overtime", "Submachine gun", "Sprays 30 rounds fast. Burns ammo, weak at range.", 3, 450, 11f, 850f, true, 30, 60f, 1.5f);
            Sniper = Preview("Auditor", "Marksman rifle", "Five heavy rounds. Finds weak points from very far away.", 4, 900, 90f, 45f, false, 5, 300f, 3f);
            Rifle = Preview("Liquidator", "Assault rifle", "Strong at every range, once you learn its recoil.", 5, 1600, 24f, 600f, true, 30, 150f, 2f);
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

            // The Siphon: a fast, harmless-looking thief. It snatches loot and runs; kill it and it drops everything.
            Siphon = Creature("Siphon", CreatureRole.Thief, 30f, 0f, 7.2f, new Color(0.42f, 0.36f, 0.46f),
                new Vector3(0.6f, 0.45f, 0.9f), SiphonPouch, null, 10);
            Siphon.staggerDamage = 15f;
            Siphon.rareVariantChance = 0f;
            Siphon.nightSpeedMultiplier = 1f;
            Siphon.attackTell = "Sniffs at your bag, then darts in and snatches something";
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

    /// <summary>A bag the player can carry: how many slots, and how much weight before it slows you.</summary>
    public readonly struct BagTier
    {
        public readonly string Name;
        public readonly int Slots;
        public readonly float ComfortableWeight;
        public readonly int Price;

        public BagTier(string name, int slots, float comfortableWeight, int price)
        {
            Name = name;
            Slots = slots;
            ComfortableWeight = comfortableWeight;
            Price = price;
        }
    }
}
