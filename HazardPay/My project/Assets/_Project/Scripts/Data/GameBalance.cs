using UnityEngine;

namespace HazardPay.Data
{
    /// <summary>
    /// Global tuning numbers in one place (see docs/GDD.md, sections 8 to 12).
    /// Create exactly one via: Assets > Create > Hazard Pay > Game Balance.
    /// </summary>
    [CreateAssetMenu(fileName = "GameBalance", menuName = "Hazard Pay/Game Balance", order = 10)]
    public class GameBalance : ScriptableObject
    {
        [Header("Quota")]
        public int[] quotaByCycle = { 250, 700, 1600, 3500, 7000 };
        [Tooltip("Each new quota = previous x this.")]
        [Min(1f)] public float quotaGrowth = 1.6f;
        [Min(1)] public int daysPerCycle = 3;
        [Tooltip("Quota multiplier by crew size. Index 0 = 1 player.")]
        public float[] crewQuotaMultiplier = { 1f, 1.5f, 1.9f, 2.3f };

        [Header("Day phases (seconds)")]
        [Min(0f)] public float dawnSeconds = 120f;
        [Min(0f)] public float daySeconds = 420f;
        [Min(0f)] public float duskSeconds = 90f;
        [Min(0f)] public float nightSeconds = 270f;

        [Header("Night")]
        [Tooltip("Legacy flat night multiplier. Replaced by the hourly Hazard Pay table below (GameBalance.HazardPayAt).")]
        [Min(1f)] public float nightValueMultiplier = 1.5f;
        [Tooltip("Hazard Pay: the night kill value climbs by the hour (clock hours 20..28). Matching arrays: hour -> multiplier, linear between keys, flat after the last.")]
        public float[] hazardPayHours = { 20f, 22f, 24f, 26f, 27f };
        public float[] hazardPayRates = { 1.2f, 1.5f, 1.8f, 2.2f, 3.0f };
        [Min(1f)] public float nightXpMultiplier = 1.5f;
        [Tooltip("Gilded (rare) chance multiplier for creatures that spawn at night (docs/ECONOMY.md P4).")]
        [Min(1f)] public float nightRareMultiplier = 2f;

        [Header("Inventory")]
        [Min(1)] public int startingBackpackSlots = 4;
        [Min(1)] public int maxBackpackSlots = 8;
        [Min(1)] public int maxWeaponsCarried = 2;
        [Tooltip("Carried weight at which movement speed is at its minimum.")]
        [Min(0.1f)] public float maxCarryWeight = 20f;
        [Tooltip("Movement speed multiplier at max carry weight.")]
        [Range(0.1f, 1f)] public float minSpeedMultiplier = 0.55f;

        [Header("Death and revival")]
        [Min(0f)] public float downedSeconds = 30f;
        [Min(0f)] public float reviveSeconds = 4f;

        [Header("XP")]
        [Min(1f)] public float xpCurveBase = 100f;
        [Min(1f)] public float xpCurveExponent = 1.5f;
        [Min(0f)] public float xpShareRadius = 30f;
        [Min(1f)] public float rareXpMultiplier = 5f;

        [Header("Rendering (docs/MECHANICS-PROPOSALS.md 3)")]
        [Tooltip("Credits for rendering a fallen crewmate: this fraction of the cycle's solo quota.")]
        [Range(0f, 1f)] public float renderCrewFraction = 0.15f;
        [Tooltip("Credits for rendering a previous crew's body found in the world (solo).")]
        [Range(0f, 1f)] public float renderWreckFraction = 0.08f;
        [Min(0f)] public float renderReviveDelay = 3f;

        [Header("Benefits (docs/MECHANICS-PROPOSALS.md 2)")]
        [Min(5f)] public float benefitVoteSeconds = 20f;
        [Tooltip("Night Manager: real seconds added to the night, shown as ten clock minutes.")]
        [Min(1f)] public float nightManagerSeconds = 45f;

        public float DayLengthSeconds => dawnSeconds + daySeconds + duskSeconds + nightSeconds;

        /// <summary>The night kill multiplier at a clock hour (Hazard Pay climbs through the night).</summary>
        public float HazardPayAt(float hour)
        {
            int n = Mathf.Min(hazardPayHours.Length, hazardPayRates.Length);
            if (n == 0) return 1.5f;
            if (hour <= hazardPayHours[0]) return hazardPayRates[0];
            for (int i = 1; i < n; i++)
                if (hour <= hazardPayHours[i])
                    return Mathf.Lerp(hazardPayRates[i - 1], hazardPayRates[i], Mathf.InverseLerp(hazardPayHours[i - 1], hazardPayHours[i], hour));
            return hazardPayRates[n - 1];
        }

        /// <summary>Quota for a cycle (1 = first) and crew size (1 to 4).</summary>
        public int GetQuota(int cycle, int crewSize)
        {
            cycle = Mathf.Max(1, cycle);
            int index = Mathf.Clamp(crewSize, 1, crewQuotaMultiplier.Length) - 1;
            int last = quotaByCycle.Length;
            float solo = cycle <= last ? quotaByCycle[cycle - 1] : quotaByCycle[last - 1] * Mathf.Pow(quotaGrowth, cycle - last);
            return Mathf.RoundToInt(solo * crewQuotaMultiplier[index]);
        }

        /// <summary>XP needed to go from this level to the next.</summary>
        public int XpToNextLevel(int level)
        {
            return Mathf.RoundToInt(xpCurveBase * Mathf.Pow(Mathf.Max(1, level), xpCurveExponent));
        }

        /// <summary>Movement multiplier for a carried weight: 1 when empty, down to minSpeedMultiplier.</summary>
        public float SpeedMultiplierForWeight(float carriedWeight)
        {
            float t = Mathf.Clamp01(carriedWeight / maxCarryWeight);
            return Mathf.Lerp(1f, minSpeedMultiplier, t);
        }
    }
}
