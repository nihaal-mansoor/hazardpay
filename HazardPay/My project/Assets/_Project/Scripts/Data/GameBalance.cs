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
        [Min(1)] public int baseQuota = 200;
        [Tooltip("Each new quota = previous x this.")]
        [Min(1f)] public float quotaGrowth = 1.9f;
        [Min(1)] public int daysPerCycle = 3;
        [Tooltip("Quota multiplier by crew size. Index 0 = 1 player.")]
        public float[] crewQuotaMultiplier = { 1f, 1.5f, 1.9f, 2.3f };

        [Header("Day phases (seconds)")]
        [Min(0f)] public float dawnSeconds = 120f;
        [Min(0f)] public float daySeconds = 420f;
        [Min(0f)] public float duskSeconds = 90f;
        [Min(0f)] public float nightSeconds = 270f;

        [Header("Night")]
        [Tooltip("Multiplier on loot value for kills made at night.")]
        [Min(1f)] public float nightValueMultiplier = 1.5f;
        [Min(1f)] public float nightXpMultiplier = 1.5f;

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

        public float DayLengthSeconds => dawnSeconds + daySeconds + duskSeconds + nightSeconds;

        /// <summary>Quota for a cycle (1 = first) and crew size (1 to 4).</summary>
        public int GetQuota(int cycle, int crewSize)
        {
            cycle = Mathf.Max(1, cycle);
            int index = Mathf.Clamp(crewSize, 1, crewQuotaMultiplier.Length) - 1;
            float quota = baseQuota * Mathf.Pow(quotaGrowth, cycle - 1) * crewQuotaMultiplier[index];
            return Mathf.RoundToInt(quota);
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
