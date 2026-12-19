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
                Title = "Star map",
                Details = gm.BossDefeated
                    ? $"Fungal Swamp: coordinates received  ·  {Content.Planet2TravelCost} cr"
                    : "Fungal Swamp: locked. Kill the Burrow Mother to get the coordinates.",
                Action = $"Hold E: Travel to Fungal Swamp ({Content.Planet2TravelCost} cr)",
                HoldSeconds = 1.2f,
                Allowed = false
            };

            if (!gm.BossDefeated) info.Reason = "Locked: kill the Burrow Mother first";
            else if (gm.State != RunState.Orbit) info.Reason = "Launch first: travel only from orbit";
            else if (gm.Credits < Content.Planet2TravelCost) info.Reason = $"Not enough credits ({gm.Credits} / {Content.Planet2TravelCost})";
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
