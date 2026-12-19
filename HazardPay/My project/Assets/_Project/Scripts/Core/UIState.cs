namespace HazardPay.Core
{
    /// <summary>
    /// Which menus are open. Player input (moving, looking, shooting) is ignored while any is open.
    /// </summary>
    public static class UIState
    {
        public static bool TerminalOpen;
        public static bool Paused;
        /// <summary>Full-screen overlays: briefing, death, game over, victory.</summary>
        public static bool OverlayOpen;

        public static bool AnyMenuOpen => TerminalOpen || Paused || OverlayOpen;

        public static void Reset()
        {
            TerminalOpen = false;
            Paused = false;
            OverlayOpen = false;
        }
    }
}
