using UnityEngine;

namespace HazardPay.Core
{
    public enum DayCondition
    {
        Clear,
        DustStorm,  // thick dust: you see less, so do they; loot +20%
        Calm,       // fewer creatures, loot -15%
        Eclipse     // night all day (night residents, HAZARD PAY on everything)
    }

    /// <summary>
    /// One condition per landing (docs/LEVEL-DESIGN.md, 3.6). The forecast is rolled when you reach orbit and shown on
    /// the Quota Board and the launch lever, so you know what you're landing into. Day 1 of a run is always clear.
    /// </summary>
    public static class Conditions
    {
        public static DayCondition Forecast { get; private set; } = DayCondition.Clear;
        public static DayCondition Current { get; private set; } = DayCondition.Clear;

        public static void RollForecast(int dayIndex)
        {
            if (dayIndex <= 1)
            {
                Forecast = DayCondition.Clear;
                return;
            }
            float r = Random.value;
            Forecast = r < 0.5f ? DayCondition.Clear : r < 0.7f ? DayCondition.DustStorm : r < 0.9f ? DayCondition.Calm : DayCondition.Eclipse;
        }

        /// <summary>The same roll, but fixed by a seed (resuming a save: quitting can't re-roll tomorrow's weather).</summary>
        public static void RollForecast(int dayIndex, int seed)
        {
            if (dayIndex <= 1)
            {
                Forecast = DayCondition.Clear;
                return;
            }
            float r = (float)new System.Random(seed * 7919 + dayIndex).NextDouble();
            Forecast = r < 0.5f ? DayCondition.Clear : r < 0.7f ? DayCondition.DustStorm : r < 0.9f ? DayCondition.Calm : DayCondition.Eclipse;
        }

        public static void Arrive() => Current = Forecast;
        public static void Leave() => Current = DayCondition.Clear;

        /// <summary>Crewmates copy the host's forecast and current condition.</summary>
        public static void Mirror(DayCondition forecast, DayCondition current)
        {
            Forecast = forecast;
            Current = current;
        }

        public static void Reset()
        {
            Forecast = DayCondition.Clear;
            Current = DayCondition.Clear;
        }

        public static string Name(DayCondition c) => c switch
        {
            DayCondition.DustStorm => "Dust storm",
            DayCondition.Calm => "Calm",
            DayCondition.Eclipse => "Eclipse",
            _ => "Clear"
        };

        public static string Describe(DayCondition c) => c switch
        {
            DayCondition.DustStorm => "Thick dust: short sight lines for you and them. Loot +20%.",
            DayCondition.Calm => "Few creatures about. Loot -15%.",
            DayCondition.Eclipse => "The moon blots out the sun: night all day. HAZARD PAY on everything.",
            _ => "Clear skies."
        };

        /// <summary>Loot value multiplier (on top of night's HAZARD PAY).</summary>
        public static float LootMultiplier => Current == DayCondition.DustStorm ? 1.2f : Current == DayCondition.Calm ? 0.85f : 1f;

        /// <summary>How many of each site's residents show up.</summary>
        public static float Population => Current == DayCondition.Calm ? 0.55f : 1f;

        /// <summary>How far creatures can see.</summary>
        public static float SightMultiplier => Current == DayCondition.DustStorm ? 0.55f : 1f;
    }
}
