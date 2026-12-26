using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>The Quota Board, the big wall screen in the ship: quota, days, scrip and what to do next. Zero inputs needed.</summary>
    public class ContractMonitor : MonoBehaviour
    {
        public TextMesh Screen;
        /// <summary>The slogan line under the main text (smaller, its own box).</summary>
        public TextMesh Footer;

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
                ? $"{Names.Planet1.ToUpper()}  {gm.DayCycle.ClockText}  ·  LAUNCH 04:00"
                : gm.BossDefeated ? $"IN ORBIT  ·  {Names.Planet2.ToUpper()} UNLOCKED" : "IN ORBIT  ·  LEVER TO LAND";
            status += gm.State == RunState.Landed
                ? $"  ·  {Conditions.Name(Conditions.Current).ToUpper()}"
                : $"  ·  FORECAST: {Conditions.Name(Conditions.Forecast).ToUpper()}";

            Screen.text =
                $"CREDITS  {gm.Credits} / {gm.Quota} DUE\n" +
                $"DAY {gm.Day}/{gm.DaysPerCycle}  ·  IN THE HOLD {gm.HoldValue}\n" +
                status;
            Screen.color = gm.Credits >= gm.Quota ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.8f, 0.35f);
            TextFit.Refit(Screen);
            if (Footer != null)
            {
                Footer.text = $"\"{Slogans[(gm.Day + gm.Cycle * 3) % Slogans.Length]}\"";
                TextFit.Refit(Footer);
            }
        }
    }
}
