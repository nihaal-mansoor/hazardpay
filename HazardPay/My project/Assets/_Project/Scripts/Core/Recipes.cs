using System;
using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    public enum Recipe { FuelCan, TallowBrick, RefinedOil, PrimeExtract, RegionLure, PrimeLure, Sludge }

    /// <summary>What one mix of organs makes.</summary>
    public struct MixResult
    {
        public Recipe Recipe;
        /// <summary>Products: what the product sells for.</summary>
        public int Value;
        /// <summary>Lures: the region it calls in.</summary>
        public int Region;
    }

    /// <summary>
    /// The vat's recipes (T9). Pure logic, plus which recipes this run has discovered (shown in the vat panel; saved with the
    /// run, and the Recipe Book of M4.3 reads them through <see cref="OnDiscovered"/> and <see cref="Mask"/>).
    /// </summary>
    public static class Recipes
    {
        public const float BrickShare = 1.6f, OilShare = 2.2f, ExtractShare = 3f, NickedShare = 0.75f;
        public const int SludgeValue = 5;
        public const string ProductPrefix = "product/";

        public static int Mask { get; private set; }
        public static event Action<Recipe> OnDiscovered;

        public static bool Known(Recipe r) => (Mask & (1 << (int)r)) != 0;

        /// <summary>Records a recipe; true the first time.</summary>
        public static bool Discover(Recipe r)
        {
            if (Known(r)) return false;
            Mask |= 1 << (int)r;
            OnDiscovered?.Invoke(r);
            return true;
        }

        /// <summary>A new run still knows what you have discovered before (the Recipe Book).</summary>
        public static void Reset() => Mask = HuntRecords.RecipeMask;
        /// <summary>A save being loaded.</summary>
        public static void Restore(int mask) => Mask = mask | HuntRecords.RecipeMask;

        private static int hostMask = -1;

        /// <summary>A crewmate joined a session: the first mask it copies is what the host knew already.</summary>
        public static void BeginMirror() => hostMask = -1;

        /// <summary>A crewmate copies the host. Recipes the crew finds while it is there go into its own book too.</summary>
        public static void Mirror(int mask)
        {
            int added = hostMask < 0 ? 0 : mask & ~hostMask;
            hostMask = mask;
            Restore(mask);
            for (int i = 0; added != 0 && i < 31; i++)
                if ((added & (1 << i)) != 0) OnDiscovered?.Invoke((Recipe)i);
        }

        public static string Name(Recipe r) => r switch
        {
            Recipe.FuelCan => "Fuel can",
            Recipe.TallowBrick => "Tallow brick",
            Recipe.RefinedOil => "Refined oil",
            Recipe.PrimeExtract => "Prime extract",
            Recipe.RegionLure => "Lure",
            Recipe.PrimeLure => "Prime lure",
            _ => "Sludge"
        };

        public static string Note(Recipe r) => r switch
        {
            Recipe.FuelCan => "Any three ruined organs.",
            Recipe.TallowBrick => "A common and an uncommon.",
            Recipe.RefinedOil => "An uncommon and a rare.",
            Recipe.PrimeExtract => "A rare and an epic.",
            Recipe.RegionLure => "Three organs from one region's animals, one of them uncommon.",
            Recipe.PrimeLure => "A lure's makings and a legendary.",
            _ => "Whatever else you put in."
        };

        /// <summary>An organ (not a stomach find, not a vat product) can go in the vat.</summary>
        public static bool Mixable(OrganInstance o) => o != null && !o.Def.IsFind;
        public static bool IsProduct(OrganInstance o) => o.Def.Id.StartsWith(ProductPrefix, StringComparison.Ordinal);
        public static bool IsRuined(OrganInstance o) => !o.Def.IsFind && o.Condition != OrganCondition.Intact;

        /// <summary>The species an organ came from, from its id ("kiter/common/0").</summary>
        public static string SpeciesOf(OrganInstance o)
        {
            int slash = o.Def.Id.IndexOf('/');
            return slash > 0 ? o.Def.Id.Substring(0, slash) : o.Def.Id;
        }

        /// <summary>The first built region whose animals all these organs come from (0 = none).</summary>
        public static int RegionOf(IList<OrganInstance> picks)
        {
            foreach (Region r in Regions.All)
            {
                if (!r.Built) continue;
                bool all = true;
                foreach (OrganInstance o in picks)
                    if (!Array.Exists(r.Species, s => string.Equals(s, SpeciesOf(o), StringComparison.OrdinalIgnoreCase))) { all = false; break; }
                if (all) return r.Id;
            }
            return 0;
        }

        /// <summary>The panel may mix this many of these: 2 or 3, or 4 when one of them is a legendary.</summary>
        public static bool CountAllowed(IList<OrganInstance> picks)
        {
            if (picks == null) return false;
            foreach (OrganInstance o in picks) if (!Mixable(o)) return false;
            if (picks.Count == 2 || picks.Count == 3) return true;
            if (picks.Count != 4) return false;
            foreach (OrganInstance o in picks) if (o.Def.Rarity == Rarity.Legendary) return true;
            return false;
        }

        public static MixResult Resolve(IList<OrganInstance> picks)
        {
            var sludge = new MixResult { Recipe = Recipe.Sludge, Value = SludgeValue };
            if (!CountAllowed(picks)) return sludge;

            int ruined = 0, sum = 0;
            bool burst = false, nicked = false;
            var count = new int[5];
            foreach (OrganInstance o in picks)
            {
                if (IsRuined(o)) ruined++;
                if (o.Condition == OrganCondition.Burst) burst = true;
                if (o.Condition == OrganCondition.Nicked) nicked = true;
                sum += o.Value;
                count[(int)o.Def.Rarity]++;
            }
            if (picks.Count == 3 && ruined == 3) return new MixResult { Recipe = Recipe.FuelCan };
            if (burst) return sludge; // a burst organ is only good for fuel

            if (picks.Count == 2)
            {
                int c = count[(int)Rarity.Common], u = count[(int)Rarity.Uncommon], r = count[(int)Rarity.Rare], e = count[(int)Rarity.Epic];
                Recipe recipe;
                float share;
                if (c == 1 && u == 1) { recipe = Recipe.TallowBrick; share = BrickShare; }
                else if (u == 1 && r == 1) { recipe = Recipe.RefinedOil; share = OilShare; }
                else if (r == 1 && e == 1) { recipe = Recipe.PrimeExtract; share = ExtractShare; }
                else return sludge;
                return new MixResult { Recipe = recipe, Value = Mathf.RoundToInt(sum * share * (nicked ? NickedShare : 1f)) };
            }

            int region = RegionOf(picks);
            if (region == 0 || count[(int)Rarity.Uncommon] == 0) return sludge;
            int legendary = count[(int)Rarity.Legendary];
            if (picks.Count == 4 && legendary != 1) return sludge;
            return new MixResult { Recipe = legendary > 0 ? Recipe.PrimeLure : Recipe.RegionLure, Region = region };
        }

        /// <summary>A vat product as a stock entry: it sells at the Intake Chute with the organs, and saves and syncs with them.</summary>
        public static OrganInstance Product(Recipe r, int value)
        {
            Rarity rarity = r == Recipe.TallowBrick ? Rarity.Uncommon : r == Recipe.RefinedOil ? Rarity.Rare : r == Recipe.PrimeExtract ? Rarity.Epic : Rarity.Common;
            return new OrganInstance
            {
                Def = new OrganDef { Id = ProductPrefix + r.ToString().ToLowerInvariant(), DisplayName = Name(r), Rarity = rarity, BaseValue = value, IsFind = true },
                Value = value
            };
        }
    }
}
