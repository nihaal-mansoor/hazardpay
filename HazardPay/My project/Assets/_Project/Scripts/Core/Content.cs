using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// All prototype content (items, weapons, creatures, balance), created in code from the GDD numbers.
    /// Later these move into ScriptableObject assets edited in the Inspector.
    /// </summary>
    public static class Content
    {
        public static GameBalance Balance;

        public static ItemData Carapace, GildedCarapace, RustbackShell, GildedShell, LurkerGland, GildedGland;
        public static ItemData BossTrophy, PistolRounds, Medkit, BossLure;
        public static WeaponData Knife, Pistol;
        public static CreatureData Scuttler, Rustback, PipeLurker, BurrowMother;

        // Shop prices (credits)
        public const int PistolPrice = 150;
        public const int RoundsPrice = 10;
        public const int RoundsPerPack = 12;
        public const int MedkitPrice = 30;
        public const int LurePrice = 150;
        public const int SlotPrice = 100;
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

            Carapace = Item("Scuttler Carapace", 12, 1f, false, 3, ItemKind.Loot, rust);
            GildedCarapace = Item("Gilded Carapace", 120, 1f, false, 3, ItemKind.Loot, gold, true);
            RustbackShell = Item("Rustback Shell", 40, 6f, true, 1, ItemKind.Loot, new Color(0.45f, 0.32f, 0.24f));
            GildedShell = Item("Gilded Rustback Shell", 400, 6f, true, 1, ItemKind.Loot, gold, true);
            LurkerGland = Item("Lurker Gland", 35, 0.5f, false, 3, ItemKind.Loot, new Color(0.3f, 0.8f, 0.4f), true);
            GildedGland = Item("Gilded Lurker Gland", 350, 0.5f, false, 3, ItemKind.Loot, gold, true);
            BossTrophy = Item("Burrow Mother Trophy", 200, 12f, true, 1, ItemKind.Loot, new Color(0.85f, 0.25f, 0.15f), true);
            PistolRounds = Item("Pistol Rounds", 0, 0.02f, false, 48, ItemKind.Ammo, new Color(0.8f, 0.7f, 0.3f));
            Medkit = Item("Medkit", 0, 0.5f, false, 2, ItemKind.Medkit, new Color(0.95f, 0.95f, 0.95f));
            BossLure = Item("Boss Lure", 0, 1f, false, 1, ItemKind.Lure, new Color(1f, 0.15f, 0.1f), true);

            Knife = ScriptableObject.CreateInstance<WeaponData>();
            Knife.displayName = "Knife";
            Knife.isMelee = true;
            Knife.damage = 25f;
            Knife.weakPointMultiplier = 2f;
            Knife.backstabMultiplier = 2f;
            Knife.range = 2.3f;
            Knife.fireRate = 100f; // one swing every 0.6 s
            Knife.weight = 0.5f;

            Pistol = ScriptableObject.CreateInstance<WeaponData>();
            Pistol.displayName = "Pistol";
            Pistol.price = PistolPrice;
            Pistol.damage = 20f;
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

            Scuttler = Creature("Scuttler", CreatureRole.Fodder, 30f, 8f, 3.4f, new Color(0.55f, 0.3f, 0.15f),
                new Vector3(0.9f, 0.45f, 1.1f), Carapace, GildedCarapace, 10);
            Scuttler.attackRange = 1.2f;
            Scuttler.tellDuration = 0.35f;
            Scuttler.nightAggressionRange = 22f;
            Scuttler.silhouette = "Low and wide, six legs";
            Scuttler.attackTell = "Clicking, then rears up";

            Rustback = Creature("Rustback", CreatureRole.Tank, 150f, 22f, 1.9f, new Color(0.35f, 0.26f, 0.2f),
                new Vector3(1.8f, 1.2f, 2.4f), RustbackShell, GildedShell, 30);
            Rustback.attackRange = 1.8f;
            Rustback.attackCooldown = 2f;
            Rustback.tellDuration = 0.7f;
            Rustback.nightAggressionRange = 10f;

            PipeLurker = Creature("Pipe Lurker", CreatureRole.Ambusher, 45f, 18f, 6.5f, new Color(0.14f, 0.17f, 0.14f),
                new Vector3(0.7f, 0.5f, 1.6f), LurkerGland, GildedGland, 25);
            PipeLurker.nightOnly = true;
            PipeLurker.attackRange = 1.3f;
            PipeLurker.tellDuration = 0.25f;
            PipeLurker.nightSpeedMultiplier = 1f;

            BurrowMother = Creature("Burrow Mother", CreatureRole.Boss, 700f, 30f, 3.2f, new Color(0.5f, 0.18f, 0.1f),
                new Vector3(4f, 2.5f, 5f), BossTrophy, null, 300);
            BurrowMother.attackRange = 2.5f;
            BurrowMother.attackCooldown = 1.6f;
            BurrowMother.tellDuration = 0.8f;
            BurrowMother.rareVariantChance = 0f;
            BurrowMother.nightSpeedMultiplier = 1f;
        }

        private static ItemData Item(string name, int value, float weight, bool twoHanded, int stack, ItemKind kind,
            Color colour, bool glows = false)
        {
            var item = ScriptableObject.CreateInstance<ItemData>();
            item.displayName = name;
            item.sellValue = value;
            item.weight = weight;
            item.twoHanded = twoHanded;
            item.requiresTwoCarriers = false; // Solo prototype: one player can carry everything.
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
}
