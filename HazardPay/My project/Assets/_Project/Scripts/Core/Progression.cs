using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Persistent XP from kills. Survives between runs (stored on this PC with PlayerPrefs).
    /// </summary>
    public static class Progression
    {
        private static readonly string XpKey = Profile.Key("HazardPay.TotalXP");

        public static int TotalXp => PlayerPrefs.GetInt(XpKey, 0);

        public static void AddXp(int amount) => PlayerPrefs.SetInt(XpKey, TotalXp + Mathf.Max(0, amount));

        /// <summary>Rendered by the crew: the XP earned this run is taken back (never below zero).</summary>
        public static void RemoveXp(int amount) => PlayerPrefs.SetInt(XpKey, Mathf.Max(0, TotalXp - Mathf.Max(0, amount)));

        public static void Save() => PlayerPrefs.Save();

        public static int Level(GameBalance balance)
        {
            GetLevel(balance, out int level, out _, out _);
            return level;
        }

        public static void GetLevel(GameBalance balance, out int level, out int xpIntoLevel, out int xpForNext)
        {
            level = 1;
            int xp = TotalXp;
            while (xp >= balance.XpToNextLevel(level) && level < 99)
            {
                xp -= balance.XpToNextLevel(level);
                level++;
            }
            xpIntoLevel = xp;
            xpForNext = balance.XpToNextLevel(level);
        }

        public static string Rank(int level)
        {
            // The corporate ladder: the joke is that the titles get grander while the job stays the same.
            if (level >= 20) return "Regional Asset";
            if (level >= 12) return "Hazard Partner";
            if (level >= 8) return "Senior Associate";
            if (level >= 5) return "Associate";
            if (level >= 3) return "Contractor";
            return "Temp";
        }
    }
}
