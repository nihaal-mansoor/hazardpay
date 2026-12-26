using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// What the inventory says about an item: its category ("Loot", "Tool", "Weapon"...), a 2-3 line description, and
    /// what it last sold for. Values are never shown at pickup (docs/DESIGN-V2.md 13.4): you learn them by selling.
    /// </summary>
    public static class ItemText
    {
        // Descriptions for loot that has none in Content (kept here so the UI owns its words).
        private static readonly Dictionary<string, string> Extra = new Dictionary<string, string>
        {
            { "Scuttler Carapace", "A Scuttler's back plate, still warm. The rendering vats take them by the crate." },
            { "Gilded Carapace", "A carapace gone gold. Nobody knows why some of them do. Head Office doesn't ask." },
            { "Rustback Shell", "A slab of Rustback shell. Heavy, and worth the trip back." },
            { "Gilded Rustback Shell", "A Rustback shell gone gold all the way through. Heavy as sin, worth more." },
            { "Lurker Gland", "Glows faintly. Wrap it before you put it next to anything you like." },
            { "Gilded Lurker Gland", "A Lurker gland gone gold. It hums if you hold it to your ear. Don't." },
            { "Burrow Mother Trophy", "Proof of the kill. Too big for any bag: two hands, and slow going." },
            { ".38 Rounds", "Ammunition for the Service Pistol and the SMG. Reloads come straight out of the bag." },
            { "Patch Kit", "Gauze, glue and a stimulant. Use it from anywhere with the heal key." },
            { "Brood Lure", "A sealed sac that smells of the brood. Place it on the lure pad after dark." },
            { "Copper Coil", "Salvage. Strip the coils out of anything that used to hum." },
            { "Battery Pack", "A heavy cell, mostly charged. The company recycles them." },
            { "Gauge Cluster", "Three dials behind cracked glass. Still worth something to someone." },
            { "Flight Recorder", "Orange, battered, sealed. Whatever happened is in here." },
            { "Tallow Brick", "A brick of company tallow, wrapped in wax paper. The product." },
            { "Siphon Pouch", "The thief's pouch. Sometimes there's something of yours in it." },
            { "Rendering Ledger", "The plant's books. Someone wanted these hidden at the very back." },
            { "Brood Sac", "Burst from the Burrow Mother's back. It's still moving a little." },
            { "Fallen Contractor", "A crewmate. Carry them aboard the ship to bring them back." },
        };

        public static string Name(InventoryEntry e) => e == null ? "" : e.IsWeapon ? e.Weapon.displayName : e.Item.displayName;

        public static string Category(InventoryEntry e)
        {
            if (e == null) return "";
            if (e.IsWeapon) return e.Weapon.isMelee ? "Weapon  ·  Melee" : "Weapon  ·  " + e.Weapon.typeName;
            return Category(e.Item);
        }

        public static string Category(ItemData item)
        {
            if (item == null) return "";
            switch (item.kind)
            {
                case ItemKind.Loot: return item.twoHanded ? "Loot  ·  Two-handed" : "Loot";
                case ItemKind.Ammo: return "Ammunition";
                case ItemKind.Medkit: return "Recovery Item";
                case ItemKind.Lure: return "Boss Lure";
                case ItemKind.Body: return "Crew";
                case ItemKind.Weapon: return "Weapon";
                case ItemKind.Radio:
                case ItemKind.Light:
                case ItemKind.Tablet:
                case ItemKind.GlowStick:
                case ItemKind.Flare:
                case ItemKind.Call:
                case ItemKind.Trap: return "Tool";
                default: return "Item";
            }
        }

        public static string Describe(InventoryEntry e)
        {
            if (e == null) return "";
            if (e.IsWeapon) return e.Weapon.blurb;
            return Describe(e.Item);
        }

        public static string Describe(ItemData item)
        {
            if (item == null) return "";
            if (Extra.TryGetValue(item.displayName, out string d)) return d;
            return string.IsNullOrEmpty(item.description) ? "Company property." : item.description;
        }

        // ---------- Learned prices ----------

        private static readonly string SoldPrefix = Profile.Key("HazardPay.LastSold.");

        /// <summary>Records what one unit of each item sold for (the chute calls this just before it sells).</summary>
        public static void NoteSold(ItemData item, int count, int value)
        {
            if (item == null || !item.IsSellable || count <= 0) return;
            PlayerPrefs.SetInt(SoldPrefix + item.displayName, Mathf.Max(1, Mathf.RoundToInt(value / (float)count)));
        }

        /// <summary>What one of these last sold for, or -1 if you've never sold one.</summary>
        public static int LastSold(ItemData item) =>
            item == null ? -1 : PlayerPrefs.GetInt(SoldPrefix + item.displayName, -1);

        /// <summary>The chute's preview: each item's price, one line ("Tallow Brick 18 · Copper Coil x2 24").</summary>
        public static string ChutePreview(PlayerInventory inv, List<World.WorldItem> cargo)
        {
            var parts = new List<string>();
            int total = 0;
            foreach (InventoryEntry e in inv.SellableEntries)
            {
                parts.Add(e.Count > 1 ? $"{e.Item.displayName} x{e.Count} {e.Value}" : $"{e.Item.displayName} {e.Value}");
                total += e.Value;
            }
            int hold = 0, holdCount = 0;
            foreach (World.WorldItem w in cargo)
            {
                hold += w.Value;
                holdCount++;
            }
            if (holdCount > 0) parts.Add($"Cargo hold ({holdCount}) {hold}");
            total += hold;
            if (parts.Count == 0) return null;
            if (parts.Count > 4)
            {
                int more = parts.Count - 3;
                parts.RemoveRange(3, parts.Count - 3);
                parts.Add($"{more} more");
            }
            return string.Join("  ·  ", parts) + $"  ·  Total {total}";
        }
    }

    /// <summary>
    /// What this contractor has found out, saved on this PC: notes read (Files tab) and creatures met (the Field Guide,
    /// docs/DESIGN-V2.md 13.4 and 13.7). An entry unlocks when a creature dies near you.
    /// </summary>
    public static class Journal
    {
        private static readonly string NotePrefix = Profile.Key("HazardPay.Journal.Note."), KillPrefix = Profile.Key("HazardPay.Journal.Met.");

        /// <summary>The notes read this run (in order), as pages.</summary>
        public static readonly List<Lore.Page> Notes = new List<Lore.Page>();

        public static void NoteRead(Lore.Page page)
        {
            if (string.IsNullOrEmpty(page.Title)) return;
            foreach (Lore.Page p in Notes) if (p.Title == page.Title) return;
            Notes.Add(page);
            PlayerPrefs.SetInt(NotePrefix + page.Title, 1);
        }

        /// <summary>Called on every machine when a creature becomes a carcass: within 40 m, you've met it.</summary>
        public static void NoteKill(CreatureData data, Vector3 where)
        {
            if (data == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || Vector3.Distance(gm.Player.transform.position, where) > 40f) return;
            if (Met(data)) return;
            PlayerPrefs.SetInt(KillPrefix + data.displayName, 1);
            Subtitles.Say($"Field Guide: {data.displayName} added", 3f);
        }

        public static bool Met(CreatureData data) => data != null && PlayerPrefs.GetInt(KillPrefix + data.displayName, 0) == 1;

        /// <summary>The Field Guide's records for a species: kills, biggest, main sense, organs found and whether its cut is learned.</summary>
        public static string Record(CreatureData c)
        {
            SpeciesRecord r = HuntRecords.Find(c.displayName);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var profile = Creatures.SpeciesBrains.For(c);
            string text = "Kills: " + (r?.kills ?? 0);
            text += "\nBiggest: " + (r != null && r.biggest > 0f ? "x" + r.biggest.ToString("0.00", inv) + " (" + r.biggestBy + ")" : "-");
            text += "\nMain sense: " + (profile != null ? profile.Senses.MainSense : "unknown");
            var found = new List<string>();
            for (int i = 0; r != null && i < r.organs.Length; i++)
                if (r.organs[i] > 0) found.Add($"{r.organs[i]} {(Rarity)i}");
            text += "\nOrgans found: " + (found.Count == 0 ? "none" : string.Join(", ", found));
            int cuts = r?.cleanCuts ?? 0;
            text += $"\nClean cuts: {cuts}";
            return text;
        }

        /// <summary>Every recipe ever discovered on this PC.</summary>
        public static string RecipeBook()
        {
            var lines = new List<string>();
            foreach (Recipe r in System.Enum.GetValues(typeof(Recipe)))
                if ((HuntRecords.RecipeMask & (1 << (int)r)) != 0) lines.Add(Recipes.Name(r));
            return string.Join("\n", lines);
        }

        /// <summary>Field Guide text for a creature you've met.</summary>
        public static string FieldNotes(CreatureData c)
        {
            if (c == null) return "";
            string role = Creatures.SpeciesKits.For(c)?.FieldNote ?? c.role switch
            {
                CreatureRole.Fodder => "Comes in packs. Kill the big one first and the rest scatter.",
                CreatureRole.Tank => "Slow to anger, hard to stop. Its shell turns rounds: find the soft spots when it winds up.",
                CreatureRole.Ambusher => "Night only. Waits in pipes and dark corners and listens for footsteps.",
                CreatureRole.Boss when c == Content.BullKiter => "Answers a lure from The Flats. Get clear when the bladders swell. It keeps its wounds between nights.",
                CreatureRole.Boss => "Summoned with a Brood Lure on the lure pad. She keeps her wounds between nights.",
                CreatureRole.Stalker => "Only after dusk, always behind you. Stay together, look back, keep a flare in a quick slot.",
                CreatureRole.Camouflage => "Lies still and takes the colour of the ground. Stare at it, or light a flare.",
                CreatureRole.Thief => "Harmless to you, not to your bag. Kill it and it drops everything it took.",
                _ => ""
            };
            string tell = string.IsNullOrEmpty(c.attackTell) ? "" : "\nTell: " + c.attackTell + ".";
            return role + tell;
        }
    }
}
