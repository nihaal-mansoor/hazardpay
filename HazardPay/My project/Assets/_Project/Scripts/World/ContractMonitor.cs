using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>The big wall screen in the ship: quota, days, credits and what to do next. Zero inputs needed.</summary>
    public class ContractMonitor : MonoBehaviour
    {
        public TextMesh Screen;

        private float nextUpdate;

        private static readonly string[] CompanyLines =
        {
            "Remember: your safety is our third priority.",
            "Loot remains Company property until sold to the Company.",
            "Night shifts are voluntary. Quotas are not.",
            "Ejection is a standard contract termination procedure.",
            "Hazard pay is included in your hazard.",
            "Smile. Your vital signs are monitored for quality purposes.",
        };

        private void Update()
        {
            if (Time.unscaledTime < nextUpdate || Screen == null) return;
            nextUpdate = Time.unscaledTime + 0.5f;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            string status = gm.State == RunState.Landed
                ? $"LANDED  {gm.DayCycle.ClockText} {gm.DayCycle.Phase.ToString().ToUpper()}  ·  LAUNCH AT 04:00"
                : gm.BossDefeated ? "IN ORBIT  ·  STAR MAP: FUNGAL SWAMP UNLOCKED" : "IN ORBIT  ·  HOLD E ON THE LEVER TO LAND";

            Screen.text =
                $"QUOTA  {gm.QuotaPaid} / {gm.Quota} CR\n" +
                $"DAY {gm.Day}/{gm.DaysPerCycle}   ·   CREDITS {gm.Credits}\n" +
                $"{status}\n" +
                $"\"{CompanyLines[(gm.Day + gm.Cycle * 3) % CompanyLines.Length]}\"";
            Screen.color = gm.QuotaPaid >= gm.Quota ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.8f, 0.35f);
        }
    }
}
