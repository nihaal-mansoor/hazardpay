namespace HazardPay.Core
{
    /// <summary>
    /// Off-theme content of the old design (scrap, the Rendering Plant, the horror layer, the rust-belt sites) is switched
    /// off behind these flags instead of being deleted (docs/HUNTING.md: hunting is the only income). Everything is off.
    /// Mr. Wick, the ship, its stations and the creatures are not behind a flag.
    /// </summary>
    public static class Features
    {
        public static bool Scrap = false;
        public static bool RenderingPlant = false;
        public static bool HorrorProps = false;
        public static bool Siphon = false;
        public static bool OldDrossSites = false;
        public static bool Lockers = false;
        public static bool LoreNotes = false;
        /// <summary>The old summon: a bought Brood Lure placed on the lure pad. Replaced by the vat's lures (T9).</summary>
        public static bool LurePad = false;
    }
}
