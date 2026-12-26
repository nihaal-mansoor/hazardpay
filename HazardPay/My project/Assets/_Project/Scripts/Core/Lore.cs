namespace HazardPay.Core
{
    /// <summary>
    /// Readable notes left around Dross: company memos, previous crews' scrawls. Each one hints at how something
    /// works (creature rules, the breaker, the launch) without being a tutorial. Read with E (World/Note).
    /// </summary>
    public static class Lore
    {
        [System.Serializable]
        public struct Page
        {
            public string Title;
            public string Body;
            public string Signed;
        }

        /// <summary>Memos found inside Rendering Plant 3 (offices, lobby).</summary>
        public static readonly Page[] Plant =
        {
            new Page
            {
                Title = "MEMO: POWER CONSERVATION",
                Body = "Effective immediately, plant lighting is to remain on EMERGENCY ONLY.\n\n" +
                       "Staff restoring main power do so at their own risk. The breaker is loud. The tenants are not deaf.\n\n" +
                       "Light is a benefit, not a right.",
                Signed = "Facilities, Tallow & Sons"
            },
            new Page
            {
                Title = "shift log, day 41",
                Body = "the little ones nest in the back rooms. kill the big one first and the rest scatter like roaches. " +
                       "kill a little one first and they ALL come.\n\n" +
                       "Dorrit says the doors keep them out. Dorrit is wrong. I heard one open the door to B-hall by itself.",
                Signed = "- M."
            },
            new Page
            {
                Title = "INCIDENT REPORT #0091",
                Body = "Employee scalded in pipe hall when steam line discharged. Employee did not close the valve " +
                       "before entering, as instructed in the induction video he also did not watch.\n\n" +
                       "Cost of treatment deducted from estate.",
                Signed = "Occupational Health (Acting)"
            },
            new Page
            {
                Title = "locker 6",
                Body = "if you are reading this I'm not coming back for my stuff. take the patch kits. " +
                       "leave the photo. the ledger is in the red room at the very back. " +
                       "do not go in there alone and do not go in there loud.",
                Signed = "- Tamsin"
            },
            new Page
            {
                Title = "TALLOW & SONS - A FAMILY COMPANY",
                Body = "Every gram rendered here keeps a family fed. Possibly yours.\n\n" +
                       "Remember: quotas are not targets. Targets are optional.",
                Signed = "Internal Communications"
            }
        };

        /// <summary>Scraps found outside, near the dead crews and the wrecks.</summary>
        public static readonly Page[] Outside =
        {
            new Page
            {
                Title = "torn page",
                Body = "the hunched ones with the rust on their backs stamp and huff before they charge. " +
                       "that's your warning. back off and they let you go. we didn't back off.",
                Signed = ""
            },
            new Page
            {
                Title = "note in a glove",
                Body = "something in the heaps lies flat and LISTENS. crouch walk past it and it doesn't wake. " +
                       "Pell ran. Pell is in two pieces now.",
                Signed = ""
            },
            new Page
            {
                Title = "TALLOW & SONS - LAUNCH POLICY",
                Body = "The Due Diligence departs at 04:00. It does not wait. It has never waited.\n\n" +
                       "Contractors not aboard at departure are reclassified as local assets.",
                Signed = "Fleet Operations"
            },
            new Page
            {
                Title = "scrawl on a crate lid",
                Body = "the thin ones STEAL. leave a carcass and turn your back and it's gone, and so is the loot. " +
                       "kill the thief and you get it all back. harvest fast.",
                Signed = ""
            },
            new Page
            {
                Title = "last entry",
                Body = "missed quota by 40. they opened the airlock over the Comb. " +
                       "I watched from the window. it looked so cold.\n\nwe meet it this time. we have to.",
                Signed = "- crew 7 (what's left)"
            }
        };
    }
}
