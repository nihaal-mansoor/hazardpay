using System;
using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>Things the crew has done that open up the store (and later the map). New ids go at the end: the set is sent over the network as a bit mask.</summary>
    public enum Deed
    {
        FirstKill,
        FirstNightSurvived,
        FirstQuota,
        RegionBoss1,
        RegionBoss2,
        RegionBoss3,
        RegionBoss4,
        RegionBoss5,
        FirstLegendaryOrgan,
        StalkerDrivenOff,
        StalkerKilled,
        FirstCleanCut
    }

    /// <summary>
    /// The crew's deeds for this run. Everything in the store is opened by one of them, so a player can always say what they did
    /// to earn it. The host decides when a deed is earned (kills, quota, cuts and launches all happen there) and the mask is
    /// mirrored to crewmates by NetGame; every machine plays Mr. Wick's line for a new deed and tags the newly opened store items.
    /// </summary>
    public static class Deeds
    {
        /// <summary>The earned deeds as a bit mask (bit = <see cref="Deed"/> value).</summary>
        public static int Mask { get; private set; }

        /// <summary>A deed was just earned (host: when it happens; crewmate: when the host's mask arrives).</summary>
        public static event Action<Deed> OnEarned;

        private static readonly List<Deed> order = new List<Deed>();
        private static readonly HashSet<ShopKind> seen = new HashSet<ShopKind>();
        private static bool mirroredOnce;

        /// <summary>The deeds in the order they were earned this run (for the run summary).</summary>
        public static IReadOnlyList<Deed> EarnedOrder => order;

        public static bool Has(Deed d) => (Mask & (1 << (int)d)) != 0;

        /// <summary>Earns a deed. Safe to call again: only the first call does anything. Crewmates never earn on their own; the host's mask arrives.</summary>
        public static bool Earn(Deed d)
        {
            if (Networking.Net.IsClientOnly || Has(d)) return false;
            Mask |= 1 << (int)d;
            order.Add(d);
            EconomyLog.Write("note", "deed " + d, 0);
            Announce(d);
            OnEarned?.Invoke(d);
            return true;
        }

        /// <summary>Crewmate: copy the host's mask. Deeds that are new to this machine are announced, except the first sync after joining.</summary>
        public static void Mirror(int mask)
        {
            if (mask == Mask) { mirroredOnce = true; return; }
            int added = mask & ~Mask;
            bool quiet = !mirroredOnce;
            mirroredOnce = true;
            if (mask == 0) { order.Clear(); seen.Clear(); Mask = 0; return; } // a new run
            Mask = mask;
            for (int i = 0; i < 32; i++)
            {
                if ((added & (1 << i)) == 0) continue;
                var d = (Deed)i;
                order.Add(d);
                if (!quiet) Announce(d);
                OnEarned?.Invoke(d);
            }
        }

        /// <summary>Tests only: replaces the earned set without announcing anything.</summary>
        public static void SetForTest(int mask)
        {
            Mask = mask;
            order.Clear();
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) order.Add((Deed)i);
        }

        /// <summary>Loading a save: the earned deeds come back in their order, silently (no lines, no events); open store items count as seen.</summary>
        public static void Restore(int mask, IEnumerable<int> earnedOrder)
        {
            Reset();
            Mask = mask;
            if (earnedOrder != null)
                foreach (int i in earnedOrder)
                    if (i >= 0 && i < 32 && (mask & (1 << i)) != 0 && !order.Contains((Deed)i)) order.Add((Deed)i);
            for (int i = 0; i < 32; i++)
                if ((mask & (1 << i)) != 0 && !order.Contains((Deed)i)) order.Add((Deed)i);
            foreach (ShopKind kind in Enum.GetValues(typeof(ShopKind)))
            {
                Deed? d = For(kind);
                if (d != null && Has(d.Value)) seen.Add(kind);
            }
        }

        /// <summary>A new run starts: nothing is earned yet.</summary>
        public static void Reset()
        {
            Mask = 0;
            order.Clear();
            seen.Clear();
            mirroredOnce = false;
            ShipPA.ClearQueue();
        }

        private static void Announce(Deed d)
        {
            string line = Line(d);
            if (!string.IsNullOrEmpty(line)) ShipPA.Say(line);
        }

        // ---------- The store ----------

        /// <summary>The deed that opens a store item, or null if it needs none (or opens some other way).</summary>
        public static Deed? For(ShopKind kind)
        {
            switch (kind)
            {
                case ShopKind.Crossbow:
                case ShopKind.Bolts:
                    return Deed.FirstKill;
                case ShopKind.Flares:
                case ShopKind.GlowSticks:
                    return Deed.FirstNightSurvived;
                case ShopKind.Floodlights:
                case ShopKind.Tablet:
                case ShopKind.Bag:
                case ShopKind.BedRails:
                    return Deed.FirstQuota;
                case ShopKind.Pistol:
                case ShopKind.Rounds:
                case ShopKind.Waders:
                case ShopKind.BearTrap:
                    return Deed.RegionBoss1;
                case ShopKind.Winch:
                case ShopKind.Smg:
                case ShopKind.Suppressor:
                    return Deed.RegionBoss2;
                case ShopKind.Sniper:
                case ShopKind.RifleRounds:
                case ShopKind.QuietBoots:
                    return Deed.RegionBoss3;
                case ShopKind.Rifle:
                case ShopKind.GasMask:
                    return Deed.RegionBoss4;
                default:
                    return null;
            }
        }

        /// <summary>The weapon each region boss opens, for the weapons that are not in the store yet.</summary>
        public static Deed WeaponDeed(int region) => (Deed)((int)Deed.RegionBoss1 + Mathf.Clamp(region, 1, 5) - 1);

        /// <summary>True while an opened item hasn't been looked at in the store yet (it carries the "New" tag).</summary>
        public static bool IsNew(ShopKind kind)
        {
            Deed? d = For(kind);
            return d != null && Has(d.Value) && !seen.Contains(kind);
        }

        public static void MarkSeen(ShopKind kind) => seen.Add(kind);

        /// <summary>"New · unlocked by your first kill".</summary>
        public static string NewTag(ShopKind kind)
        {
            Deed? d = For(kind);
            return d == null ? "New" : "New · unlocked by " + Label(d.Value);
        }

        // ---------- Words ----------

        private static string BossLabel(int region) =>
            "bringing down the " + (region == 1 ? Content.BullKiter?.displayName ?? "Bull Kiter" : Creatures.SpeciesKits.BossOf(region)?.Name ?? "boss");

        public static string Label(Deed d)
        {
            switch (d)
            {
                case Deed.FirstKill: return "your first kill";
                case Deed.FirstNightSurvived: return "surviving your first night";
                case Deed.FirstQuota: return "paying your first quota";
                case Deed.RegionBoss1: return BossLabel(1);
                case Deed.RegionBoss2: return BossLabel(2);
                case Deed.RegionBoss3: return BossLabel(3);
                case Deed.RegionBoss4: return BossLabel(4);
                case Deed.RegionBoss5: return BossLabel(5);
                case Deed.FirstLegendaryOrgan: return "finding a Legendary organ";
                case Deed.StalkerDrivenOff: return "driving off the Stalker";
                case Deed.StalkerKilled: return "killing the Stalker";
                case Deed.FirstCleanCut: return "your first clean cut";
                default: return d.ToString();
            }
        }

        /// <summary>Mr. Wick's line for a deed, short and cheerful.</summary>
        public static string Line(Deed d)
        {
            switch (d)
            {
                case Deed.FirstKill: return "Your first kill! The company is so proud. Requisitions has opened a shelf of quiet hardware, just for you!";
                case Deed.FirstNightSurvived: return "You survived a night shift! Requisitions now stocks flares and glow sticks. Let there be light!";
                case Deed.FirstQuota: return "Quota paid! Floodlights, survey tablets, a bigger bag and bed rails are now on the shelves. You've earned them!";
                case Deed.RegionBoss1: return "A boss, brought down! Requisitions is now stocking the Service Pistol. Please use it responsibly!";
                case Deed.RegionBoss2: return "Another boss down! Requisitions has unpacked the SMG, a Suppressor and a Winch. Pace yourself!";
                case Deed.RegionBoss3: return "A third boss! The Sniper Rifle, rounds to feed it and Quiet Boots are on the shelves. Aim for the quarterly numbers!";
                case Deed.RegionBoss4: return "A fourth boss! The Assault Rifle and the Gas Mask are in stock. Head Office sends its regards!";
                case Deed.RegionBoss5: return "The last boss! Head Office is thrilled. Coordinates for the next planet are on their way!";
                case Deed.FirstLegendaryOrgan: return "A Legendary organ! Head Office has been notified, and is thrilled for you!";
                case Deed.StalkerDrivenOff: return "You drove off the thing in the grass! Management calls that initiative!";
                case Deed.StalkerKilled: return "You killed the Stalker! Nobody has ever done that. The company will be taking credit!";
                case Deed.FirstCleanCut: return "A clean cut, not a nick on it! The company salutes your steady hands.";
                default: return null;
            }
        }

        // ---------- Hooks (host / solo only: the events behind them only fire there) ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            ShipStock.OnOrganRevealed -= OnOrganRevealed;
            ShipStock.OnOrganRevealed += OnOrganRevealed;
            ShipStock.OnCarcassCut -= OnCarcassCut;
            ShipStock.OnCarcassCut += OnCarcassCut;
        }

        private static void OnOrganRevealed(OrganInstance o)
        {
            if (o != null && o.Def != null && o.Def.Rarity == Rarity.Legendary) Earn(Deed.FirstLegendaryOrgan);
        }

        /// <summary>A clean cut: the carcass gave up organs and none of them is nicked or burst.</summary>
        private static void OnCarcassCut(string species, List<OrganInstance> organs)
        {
            if (organs != null && Organs.IsCleanCut(organs)) Earn(Deed.FirstCleanCut);
        }
    }
}
