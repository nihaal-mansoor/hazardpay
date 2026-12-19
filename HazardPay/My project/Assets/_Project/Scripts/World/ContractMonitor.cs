using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>The Quota Board, the big wall screen in the ship: quota, days, scrip and what to do next. Zero inputs needed.</summary>
    public class ContractMonitor : MonoBehaviour
    {
        public TextMesh Screen;

        private float nextUpdate;

        private static readonly string[] Slogans =
        {
            "Your safety is our third priority.",
            "Loot remains Tallow & Sons property until sold to Tallow & Sons.",
            "Night shifts are voluntary. Quotas are not.",
            "Ejection is a standard contract termination procedure.",
            "Hazard pay is included in your hazard.",
            "Smile. Your vital signs are monitored for quality purposes.",
            "Rendering the frontier useful.",
        };

        private void Update()
        {
            if (Time.unscaledTime < nextUpdate || Screen == null) return;
            nextUpdate = Time.unscaledTime + 0.5f;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            string status = gm.State == RunState.Landed
                ? $"ON {Names.Planet1.ToUpper()}  {gm.DayCycle.ClockText}  ·  LAUNCH AT 04:00"
                : gm.BossDefeated ? $"IN ORBIT  ·  NAV TABLE: {Names.Planet2.ToUpper()} UNLOCKED" : "IN ORBIT  ·  HOLD E ON THE LEVER TO LAND";
            status += gm.State == RunState.Landed
                ? $"  ·  {Conditions.Name(Conditions.Current).ToUpper()}"
                : $"  ·  FORECAST: {Conditions.Name(Conditions.Forecast).ToUpper()}";

            Screen.text =
                $"QUOTA  {gm.QuotaPaid} / {gm.Quota} {Names.CurrencyUpper}\n" +
                $"DAY {gm.Day}/{gm.DaysPerCycle}   ·   {gm.Credits} {Names.CurrencyUpper} ON HAND\n" +
                $"{status}\n" +
                $"\"{Slogans[(gm.Day + gm.Cycle * 3) % Slogans.Length]}\"";
            Screen.color = gm.QuotaPaid >= gm.Quota ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.8f, 0.35f);
        }
    }
}
