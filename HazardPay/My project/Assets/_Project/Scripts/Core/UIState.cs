namespace HazardPay.Core
{
    /// <summary>
    /// Which menus are open. While any menu is open the player can't move, look or shoot.
    /// The bag screen is lighter: you can still walk, but not look around or shoot.
    /// </summary>
    public static class UIState
    {
        public static bool TerminalOpen;
        public static bool Paused;
        /// <summary>The vat's mix panel (T9).</summary>
        public static bool VatOpen;
        /// <summary>Full-screen overlays: briefing, death, game over, victory.</summary>
        public static bool OverlayOpen;
        /// <summary>The bag screen (Tab). The game keeps running and you can still walk.</summary>
        public static bool BagOpen;
        /// <summary>The F9 test menu (editor or -dev only).</summary>
        public static bool DevOpen;

        public static bool AnyMenuOpen => TerminalOpen || VatOpen || Paused || OverlayOpen || DevOpen;

        /// <summary>True when the mouse is needed for a menu (no looking, no shooting).</summary>
        public static bool CursorNeeded => AnyMenuOpen || BagOpen;

        public static void Reset()
        {
            TerminalOpen = false;
            VatOpen = false;
            Paused = false;
            OverlayOpen = false;
            BagOpen = false;
            DevOpen = false;
        }
    }
}
