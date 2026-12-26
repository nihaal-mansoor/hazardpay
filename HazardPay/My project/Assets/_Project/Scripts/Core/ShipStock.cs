using System;
using System.Collections.Generic;

namespace HazardPay.Core
{
    /// <summary>
    /// The organs and finds held aboard the ship (T3). Persists across days, lost when the run ends. Sold with Hold E at the
    /// Intake Chute. Ship-only: they can't be carried outside.
    /// Co-op (S1): the host owns the list; crewmates hold a mirror (<see cref="Mirror"/>, sent by NetGame whenever
    /// <see cref="Version"/> changes) so the tray and the chute show the same stock. Only the host adds, sells or clears.
    /// </summary>
    public static class ShipStock
    {
        public static readonly List<OrganInstance> Items = new List<OrganInstance>();
        /// <summary>Bumped whenever the list changes, so the tray can redraw.</summary>
        public static int Version { get; private set; }

        /// <summary>Hooks for the deeds and records (T8): an organ was revealed; a carcass (species name, its organs) was cut open. Host / solo only.</summary>
        public static event Action<OrganInstance> OnOrganRevealed;
        public static event Action<string, List<OrganInstance>> OnCarcassCut;

        public static int Count => Items.Count;

        public static int TotalValue
        {
            get { int v = 0; foreach (OrganInstance o in Items) v += o.Value; return v; }
        }

        /// <summary>Burst organs sell for nothing but make fuel at the vat; this many are kept at most (the oldest go).</summary>
        public const int MaxWorthless = 40;

        /// <summary>An organ was revealed. Ruined ones are kept too (T9: any three make a fuel can).</summary>
        public static void Add(OrganInstance organ)
        {
            if (organ.Value > 0 || !organ.Def.IsFind)
            {
                Items.Add(organ);
                if (organ.Value <= 0)
                {
                    int worthless = 0;
                    foreach (OrganInstance o in Items) if (o.Value <= 0) worthless++;
                    if (worthless > MaxWorthless) Items.RemoveAt(Items.FindIndex(o => o.Value <= 0));
                }
                Version++;
            }
            OnOrganRevealed?.Invoke(organ);
        }

        /// <summary>A vat product goes on the tray (no reveal hooks: nothing was cut).</summary>
        public static void AddProduct(OrganInstance product)
        {
            Items.Add(product);
            Version++;
        }

        public static void Remove(List<OrganInstance> used)
        {
            foreach (OrganInstance o in used) Items.Remove(o);
            Version++;
        }

        /// <summary>A carcass was cut open: the crew's deeds count every cut, this PC's Field Guide only the cuts made here
        /// (<paramref name="mine"/>; a crewmate's machine records its own).</summary>
        public static void NoteCut(string species, List<OrganInstance> organs, bool mine = true)
        {
            OnCarcassCut?.Invoke(species, organs);
            if (mine) HuntRecords.NoteCut(species, organs);
        }

        /// <summary>Sells everything that is worth something and returns the total. Burst organs stay for the vat.</summary>
        public static int TakeAll()
        {
            int v = TotalValue;
            Items.RemoveAll(o => o.Value > 0);
            Version++;
            return v;
        }

        public static void Clear()
        {
            Items.Clear();
            Version++;
        }

        /// <summary>Crewmates: replace the list with the host's (no hooks fire; the host already counted them).</summary>
        public static void Mirror(List<OrganInstance> hostItems)
        {
            Items.Clear();
            if (hostItems != null) Items.AddRange(hostItems);
            Version++;
        }
    }
}
