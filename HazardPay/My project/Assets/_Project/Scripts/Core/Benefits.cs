using System.Collections.Generic;
using HazardPay.Networking;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Core
{
    public enum BenefitId
    {
        OvertimeCulture,
        FamilyDiscount,
        ThickSkin,
        ScavengersNose,
        LightSleeper,
        BulkHauler,
        CompanyLoyalty,
        HazardBonus,
        NightManager
    }

    public enum BenefitRarity { Common, Uncommon, Executive }

    /// <summary>One employee benefit: what it's called, what Mr. Wick says, and what it does in plain words.</summary>
    public class Benefit
    {
        public BenefitId Id;
        public string Name, Quip, Effect;
        public BenefitRarity Rarity;
        /// <summary>Draw weight in an offer (docs/MECHANICS-PROPOSALS.md 2).</summary>
        public int Weight;

        public string RarityLabel => Rarity == BenefitRarity.Executive ? "EXECUTIVE" : Rarity == BenefitRarity.Uncommon ? "UNCOMMON" : "STANDARD";
    }

    /// <summary>
    /// The Benefits Package (docs/MECHANICS-PROPOSALS.md 2): each time a quota is met, Mr. Wick offers three benefits, the
    /// crew votes for one, and the benefits stack for the run. The host owns the state (the owned mask is mirrored by
    /// NetGame); every machine applies the effects it needs locally. The effect numbers live here as data.
    /// </summary>
    public static class Benefits
    {
        public static readonly Benefit[] All =
        {
            new Benefit { Id = BenefitId.OvertimeCulture, Name = "Overtime Culture", Rarity = BenefitRarity.Common, Weight = 8,
                Quip = "Nights are the new days, team! Isn't that wonderful?",
                Effect = "Night pay starts 0.3 higher, all night long." },
            new Benefit { Id = BenefitId.FamilyDiscount, Name = "Family Discount", Rarity = BenefitRarity.Common, Weight = 10,
                Quip = "We take care of our own. Mostly with coupons!",
                Effect = "Requisitions prices are 20% lower." },
            new Benefit { Id = BenefitId.ThickSkin, Name = "Thick Skin", Rarity = BenefitRarity.Common, Weight = 8,
                Quip = "Pain is just feedback, and feedback is a gift!",
                Effect = "You take 15% less damage." },
            new Benefit { Id = BenefitId.ScavengersNose, Name = "Scavenger's Nose", Rarity = BenefitRarity.Uncommon, Weight = 6,
                Quip = "Sniff out opportunity, one gilded creature at a time!",
                Effect = "The Survey Tablet's sonar also marks gilded creatures nearby." },
            new Benefit { Id = BenefitId.LightSleeper, Name = "Light Sleeper", Rarity = BenefitRarity.Common, Weight = 8,
                Quip = "A well-rested creature is a considerate creature!",
                Effect = "Creatures notice the crew 20% more slowly." },
            new Benefit { Id = BenefitId.BulkHauler, Name = "Bulk Hauler", Rarity = BenefitRarity.Uncommon, Weight = 7,
                Quip = "More room for ambition!",
                Effect = "Every bag gets one extra row." },
            new Benefit { Id = BenefitId.CompanyLoyalty, Name = "Company Loyalty", Rarity = BenefitRarity.Uncommon, Weight = 6,
                Quip = "Loyalty is its own reward, and also a waiver!",
                Effect = "The first re-issue fee of each pay period is waived." },
            new Benefit { Id = BenefitId.HazardBonus, Name = "Hazard Bonus", Rarity = BenefitRarity.Common, Weight = 9,
                Quip = "A little extra, because we noticed you!",
                Effect = "All loot is worth 10% more." },
            new Benefit { Id = BenefitId.NightManager, Name = "Night Manager", Rarity = BenefitRarity.Executive, Weight = 2,
                Quip = "Management has noticed your enthusiasm. The ship will wait.",
                Effect = "Once this run, the ship waits ten extra minutes at the end of the night." },
        };

        // ---------- Numbers ----------
        public const float OvertimeBonus = 0.3f, DiscountFactor = 0.8f, DamageFactor = 0.85f, SenseFactor = 0.8f, LootBonus = 1.1f;
        public const float NoseRange = 40f;

        public static Benefit Get(BenefitId id) => All[(int)id];

        // ---------- What the crew owns (a bit mask: no benefit is stackable) ----------

        /// <summary>The crew's benefits for this run. The host sets it; crewmates copy it from NetGame.</summary>
        public static int Owned { get; set; }
        /// <summary>Host state mirrored to the crew: Company Loyalty's waiver used this pay period; Night Manager used this run.</summary>
        public static bool LoyaltyUsed { get; set; }
        public static bool NightManagerUsed { get; set; }

        public static bool Has(BenefitId id) => (Owned & (1 << (int)id)) != 0;

        public static void Reset()
        {
            Owned = 0;
            LoyaltyUsed = false;
            NightManagerUsed = false;
            CloseLocal();
            pending = false;
        }

        public static List<Benefit> OwnedList()
        {
            var list = new List<Benefit>();
            foreach (Benefit b in All) if (Has(b.Id)) list.Add(b);
            return list;
        }

        // ---------- Effects ----------

        /// <summary>The night kill multiplier at a clock hour: the hourly Hazard Pay table, plus Overtime Culture.</summary>
        public static float NightMultiplier(float hour)
        {
            return Content.Balance.HazardPayAt(hour) + (Has(BenefitId.OvertimeCulture) ? OvertimeBonus : 0f);
        }

        /// <summary>The loot value multiplier for a kill at this clock hour (night or day), Hazard Bonus included.</summary>
        public static float KillValueMultiplier(bool night, float hour)
        {
            return (night ? NightMultiplier(hour) : 1f) * (Has(BenefitId.HazardBonus) ? LootBonus : 1f);
        }

        public static int DiscountedPrice(int price) => Has(BenefitId.FamilyDiscount) ? Mathf.RoundToInt(price * DiscountFactor) : price;

        public static float DamageTaken(float amount) => Has(BenefitId.ThickSkin) ? amount * DamageFactor : amount;

        public static float SenseScale => Has(BenefitId.LightSleeper) ? SenseFactor : 1f;

        // ---------- The offer (host picks and tallies; everyone sees the screen) ----------

        /// <summary>A quota was met and the offer is waiting for the launch shot and the report to finish (host).</summary>
        private static bool pending;
        private static float pendingAt;

        /// <summary>An offer is queued or open and not chosen yet (saved, so quitting doesn't lose it).</summary>
        public static bool OfferWaiting => pending || OfferActive;

        public static bool OfferActive { get; private set; }
        public static BenefitId[] Choices { get; private set; } = new BenefitId[0];
        public static int MyVote { get; private set; } = -1;
        public static float ShownAt { get; private set; }
        public static float Seconds => Content.Balance.benefitVoteSeconds;
        /// <summary>Co-op only: how many crewmates have voted so far (host side; mirrored text is enough for the screen).</summary>
        public static int VotesIn => votes.Count;
        public static int Voters => Net.IsOnline && Net.Manager != null ? Net.Manager.ConnectedClientsIds.Count : 1;

        private static readonly Dictionary<ulong, int> votes = new Dictionary<ulong, int>();
        private static float hostEnds;

        /// <summary>Host: the quota was met; the offer opens once the launch is over.</summary>
        public static void QueueOffer()
        {
            pending = true;
            pendingAt = Time.unscaledTime;
        }

        /// <summary>Host, every frame: opens the queued offer, tallies votes, closes it on time.</summary>
        public static void HostTick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            if (pending && gm.State == RunState.Orbit && Time.unscaledTime - pendingAt > 1.2f && !ShipCinematic.Playing && !DaySummary.Showing && !OfferActive)
            {
                pending = false;
                HostBegin();
            }
            if (OfferActive && Net.IsOnline)
            {
                if (Time.unscaledTime >= hostEnds || AllVoted()) HostResolve();
            }
        }

        private static bool AllVoted()
        {
            if (Net.Manager == null) return false;
            foreach (ulong id in Net.Manager.ConnectedClientsIds)
                if (!votes.ContainsKey(id)) return false;
            return true;
        }

        /// <summary>Three random benefits, weighted by rarity, never one the crew already owns. Fewer if the pool is short.</summary>
        public static BenefitId[] Draw(int owned, System.Random rng, int count = 3, int level = int.MaxValue)
        {
            var pool = new List<Benefit>();
            int open = PoolSize(level);
            for (int i = 0; i < All.Length && i < open; i++)
                if ((owned & (1 << (int)All[i].Id)) == 0) pool.Add(All[i]);
            var picked = new List<BenefitId>();
            while (picked.Count < count && pool.Count > 0)
            {
                int total = 0;
                foreach (Benefit b in pool) total += b.Weight;
                int roll = rng.Next(total);
                for (int i = 0; i < pool.Count; i++)
                {
                    roll -= pool[i].Weight;
                    if (roll < 0)
                    {
                        picked.Add(pool[i].Id);
                        pool.RemoveAt(i);
                        break;
                    }
                }
            }
            return picked.ToArray();
        }

        /// <summary>Meta rank adds options, never power: a new contractor draws from the first <see cref="StartingPool"/> benefits and each level adds one more.</summary>
        public const int StartingPool = 6;

        public static int PoolSize(int level) => level >= int.MaxValue / 2 ? All.Length : Mathf.Clamp(StartingPool + Mathf.Max(0, level - 1), StartingPool, All.Length);

        private static void HostBegin()
        {
            BenefitId[] draw = Draw(Owned, new System.Random(), 3, Progression.Level(Content.Balance));
            if (draw.Length == 0) return; // everything owned
            votes.Clear();
            hostEnds = Time.unscaledTime + Seconds;
            if (Net.IsOnline && NetGame.Instance != null)
            {
                int a = (int)draw[0], b = draw.Length > 1 ? (int)draw[1] : -1, c = draw.Length > 2 ? (int)draw[2] : -1;
                NetGame.Instance.BenefitOfferRpc(a, b, c);
            }
            else OpenLocal(draw);
        }

        /// <summary>Every machine: the screen opens with these choices.</summary>
        public static void OpenLocal(BenefitId[] choices)
        {
            Choices = choices;
            MyVote = -1;
            OfferActive = true;
            ShownAt = Time.unscaledTime;
            UIState.OverlayOpen = true;
            Sfx.Play2D(Sfx.PaChime, 0.8f);
            Subtitles.Say($"{Names.Mascot}: The quota is met! The family has chosen to reward you. Choose a benefit!", 6f);
        }

        /// <summary>Local player votes for card <paramref name="index"/> (0 to 2). Alone, that settles it.</summary>
        public static void Vote(int index)
        {
            if (!OfferActive || index < 0 || index >= Choices.Length) return;
            MyVote = index;
            if (Net.IsClientOnly) NetGame.Instance?.BenefitVoteRpc(index);
            else
            {
                HostVote(Net.LocalId, index);
                if (!Net.IsOnline) HostResolve();
            }
        }

        public static void HostVote(ulong clientId, int index)
        {
            if (!OfferActive || index < 0 || index >= Choices.Length) return;
            votes[clientId] = index;
        }

        /// <summary>Host: majority wins; a tie goes to the host's pick if it is among the tied, else at random.</summary>
        public static int Tally(Dictionary<ulong, int> v, int choiceCount, ulong hostId, System.Random rng)
        {
            var counts = new int[Mathf.Max(1, choiceCount)];
            foreach (var kv in v) if (kv.Value >= 0 && kv.Value < counts.Length) counts[kv.Value]++;
            int best = 0;
            foreach (int c in counts) best = Mathf.Max(best, c);
            var tied = new List<int>();
            for (int i = 0; i < counts.Length; i++) if (counts[i] == best) tied.Add(i);
            if (best > 0 && v.TryGetValue(hostId, out int hostPick) && tied.Contains(hostPick)) return hostPick;
            return tied[rng.Next(tied.Count)];
        }

        private static void HostResolve()
        {
            if (!OfferActive) return;
            int pick = Tally(votes, Choices.Length, Net.LocalId, new System.Random());
            BenefitId chosen = Choices[pick];
            HostGrant(chosen);
            if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.BenefitChosenRpc((int)chosen);
            else CloseLocal(chosen);
        }

        /// <summary>Host: the crew owns it now (NetGame publishes the mask).</summary>
        public static void HostGrant(BenefitId id)
        {
            Owned |= 1 << (int)id;
        }

        /// <summary>Every machine: the vote is over; the screen closes and Mr. Wick approves.</summary>
        public static void CloseLocal(BenefitId? chosen = null)
        {
            bool was = OfferActive;
            OfferActive = false;
            votes.Clear();
            Choices = new BenefitId[0];
            if (was) UIState.OverlayOpen = false;
            if (chosen.HasValue)
            {
                Benefit b = Get(chosen.Value);
                Hud.Toast($"{Names.Mascot}: Benefit approved: <color=#F2EB78>{b.Name}</color>. {b.Effect}", 6f);
                Sfx.Play2D(Sfx.Sell, 0.8f);
            }
        }
    }
}
