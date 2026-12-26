using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>The star map table: hold E to travel to the next planet once it's unlocked.</summary>
    public class StarMap : Interactable
    {
        public Transform Hologram;

        public override string TaskName => "Travel";

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            var info = new InteractionInfo
            {
                Title = Names.NavTable,
                Details = gm.BossDefeated
                    ? $"{Names.Planet2}: coordinates received  ·  {Names.Scrip(Content.Planet2TravelCost)}"
                    : $"{Names.Planet2}: locked. Bring home the last boss to get the coordinates.",
                Action = $"Hold E: Travel to {Names.Planet2} ({Names.Scrip(Content.Planet2TravelCost)})",
                HoldSeconds = 1.2f,
                Allowed = false
            };

            if (!gm.BossDefeated) info.Reason = $"Locked: bring home the {LureSac.BossFor(GameManager.FinalBossRegion).displayName} first";
            else if (gm.State != RunState.Orbit) info.Reason = "Launch first: travel only from orbit";
            else if (gm.Credits < Content.Planet2TravelCost) info.Reason = $"Need {Content.Planet2TravelCost - gm.Credits} more {Names.Currency}";
            else info.Allowed = true;
            return info;
        }

        public override bool Interact(PlayerRefs player) => GameManager.Instance.TravelToPlanet2();

        private void Update()
        {
            if (Hologram != null) Hologram.Rotate(0f, 30f * Time.deltaTime, 0f, Space.World);
        }
    }
}
