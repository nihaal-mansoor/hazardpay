using System;

namespace HazardPay.Core
{
    /// <summary>Upgrades bought once for the crew. Sent over the network and saved as bits: new ones go at the end.</summary>
    [Flags]
    public enum CrewUpgrade
    {
        None = 0,
        SkinningKnife = 1,
        BedRails = 2,
        Winch = 4
    }

    /// <summary>Gear each contractor buys and wears: no slot, kept after death. Saved as bits: new ones go at the end.</summary>
    [Flags]
    public enum WornGear
    {
        None = 0,
        Vest = 1,
        Waders = 2,
        Suppressor = 4,
        QuietBoots = 8,
        GasMask = 16
    }

    public partial class GameManager
    {
        /// <summary>The crew's upgrades (co-op: the host's, mirrored by NetGame).</summary>
        public CrewUpgrade Upgrades { get; set; }

        public bool Has(CrewUpgrade u) => (Upgrades & u) != 0;

        /// <summary>What this machine's contractor wears.</summary>
        public WornGear Worn { get; set; }

        public bool Wears(WornGear g) => (Worn & g) != 0;

        public bool HasArmor
        {
            get => Wears(WornGear.Vest);
            set => Worn = value ? Worn | WornGear.Vest : Worn & ~WornGear.Vest;
        }

        /// <summary>The "this mud is slowing you" line has been said this run.</summary>
        public bool MudWarned { get; set; }

        /// <summary>A new run: nothing bought, nothing said.</summary>
        private void ResetGear()
        {
            Upgrades = CrewUpgrade.None;
            Worn = WornGear.None;
            MudWarned = false;
            Creatures.AnimalCall.ResetCooldown();
        }
    }
}
