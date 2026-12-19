using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The Shift Clock on the ship's wall: hold E to wait out the day aboard and step out into the night shift
    /// (harder creatures, HAZARD PAY on loot). The cost: you give up the daylight hours you could have hunted in.
    /// </summary>
    public class ShiftClock : Interactable
    {
        public TextMesh Face;

        public override string TaskName => "WaitForNight";

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            var info = new InteractionInfo
            {
                Title = "Shift Clock",
                Details = $"Night shift: creatures hunt you, loot pays {Names.NightBonus} (+50%)",
                Action = "Hold E: Wait aboard for the night shift",
                HoldSeconds = 1f,
                Allowed = false
            };
            if (gm.State != RunState.Landed) info.Reason = "Land first";
            else if (gm.DayCycle.IsNight) info.Reason = "The night shift has already started";
            else info.Allowed = true;
            return info;
        }

        public override bool Interact(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            if (gm.State != RunState.Landed || gm.DayCycle.IsNight) return false;
            gm.DayCycle.SkipToNight();
            Hud.FadeFromBlack(1.2f);
            Sfx.Play2D(Sfx.Siren, 0.5f);
            Hud.Toast($"You wait aboard until nightfall. The night shift begins: {Names.NightBonus} is on.", 5f);
            return true;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (Face == null || gm == null) return;
            Face.text = gm.State == RunState.Landed ? gm.DayCycle.ClockText : "--:--";
        }
    }
}
