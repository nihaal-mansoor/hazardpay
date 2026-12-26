using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>The animals of Regions 2 to 5. New ones go at the end: their place in the list goes over the network.</summary>
    public static class SpeciesKits
    {
        public static readonly SpeciesKit[] All = Make();

        private static SpeciesKit[] Make()
        {
            var all = new List<SpeciesKit>
            {
                new Bellows(), new Stilt(), new OldIsland(),
                new Shellback(), new EchoHound(), new Landslide(),
                new PrismEel(), new MirageStag(), new SunEel(),
                new Mocker(), new Dropper(), new WalkingTree()
            };
            if (FightTest.On || Application.isEditor) all.Add(new GreatChameleon()); // not in the game itself yet
            return all.ToArray();
        }

        public static SpeciesKit For(CreatureData data)
        {
            if (data != null)
                foreach (SpeciesKit k in All)
                    if (k.Data == data) return k;
            return null;
        }

        public static SpeciesKit For(string name)
        {
            foreach (SpeciesKit k in All)
                if (k.Name == name) return k;
            return null;
        }

        public static SpeciesKit BossOf(int region)
        {
            foreach (SpeciesKit k in All)
                if (k.Boss && k.Region == region) return k;
            return null;
        }

        /// <summary>The animal that comes after a lure carrier in this region (null: the Scuttler does).</summary>
        public static SpeciesKit HunterOf(int region)
        {
            foreach (SpeciesKit k in All)
                if (k.Hunter && k.Region == region) return k;
            return null;
        }

        /// <summary>Called by Content.Load: makes the data, and a hide per animal (what its body counts as).</summary>
        internal static void Load(List<ItemData> items, List<CreatureData> creatures)
        {
            foreach (SpeciesKit k in All)
            {
                k.Data = k.MakeData();
                float tier = Regions.Get(k.Region).ValueTier;
                k.Data.loot = Hide(k.Name + " Hide", 20f * tier, k.Data.colour, false);
                items.Add(k.Data.loot);
                if (!k.Boss)
                {
                    k.Data.rareLoot = Hide("Gilded " + k.Name + " Hide", 200f * tier, new Color(1f, 0.78f, 0.2f), true);
                    items.Add(k.Data.rareLoot);
                }
                creatures.Add(k.Data);
                BrainProfile p = k.Brain();
                if (p != null) SpeciesBrains.Register(p);
            }
        }

        private static ItemData Hide(string name, float value, Color colour, bool gilded)
        {
            var i = ScriptableObject.CreateInstance<ItemData>();
            i.displayName = name;
            i.sellValue = Mathf.RoundToInt(value);
            i.weight = 2f;
            i.size = 2;
            i.maxStack = 1;
            i.kind = ItemKind.Loot;
            i.colour = colour;
            i.glows = gilded;
            return i;
        }
    }
}
