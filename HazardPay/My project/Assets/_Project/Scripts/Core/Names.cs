namespace HazardPay.Core
{
    /// <summary>
    /// Every proper name in the game, in one place (see docs/NAMES.md for the reasoning and alternatives).
    /// Rename something here and it changes everywhere: UI, signs, messages.
    /// Rule: things get names; game terms (health, quota, load) stay plain so players never have to guess.
    /// </summary>
    public static class Names
    {
        // The employer: a 200-year-old rendering firm that turned into a megacorp.
        public const string Corp = "Tallow & Sons";
        public const string CorpUpper = "TALLOW & SONS";
        public const string CorpShort = "TALLOW";
        public const string Slogan = "Rendering the frontier useful.";

        // Money: credits (the common game term; was "scrip" until 2026-12-20).
        public const string Currency = "credits";
        public const string CurrencyUpper = "CREDITS";

        // The crew's ship and its stations.
        public const string Ship = "Due Diligence";
        public const string Store = "Requisitions";
        public const string StoreUpper = "REQUISITIONS";
        public const string Chute = "Intake Chute";
        public const string Lever = "Launch Lever";
        public const string NavTable = "Nav Table";
        public const string QuotaBoard = "Quota Board";
        public const string NoticeBoard = "Notice Board";

        // Planets (the ladder).
        public const string Planet1 = "Dross";
        public const string Planet2 = "Sallow Mire";
        public const string Planet3 = "The Comb";
        public const string Planet4 = "Glassreach";
        public const string Planet5 = "Head Office";

        /// <summary>The night bonus, and the game's title.</summary>
        public const string NightBonus = "HAZARD PAY";

        // The company mascot and voice (docs/WORLD-BIBLE.md section 6).
        public const string Mascot = "Mr. Wick";

        /// <summary>The ship pet (the crocheted doll). Placeholder until the user names it; shown capitalised in prompts.</summary>
        public const string Pet = "the pet";

        public static string Scrip(int amount) => $"{amount} {Currency}";
    }
}
