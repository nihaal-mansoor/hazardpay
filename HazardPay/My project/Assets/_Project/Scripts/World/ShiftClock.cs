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
        /// <summary>The four nixie tubes of the company clock (hours, minutes); each shows one digit. Used instead of Face when set.</summary>
        public TextMesh[] Tubes;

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
            gm.SkipToNight(); // the host moves the clock; everyone sees the night fall
            Hud.FadeFromBlack(1.2f);
            Sfx.Play2D(Sfx.Siren, 0.5f);
            return true;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            string time = gm.State == RunState.Landed ? gm.DayCycle.ClockText : "--:--";
            if (Tubes != null && Tubes.Length == 4)
            {
                string digits = time.Replace(":", "");
                for (int i = 0; i < 4; i++)
                    Tubes[i].text = i < digits.Length ? digits[i].ToString() : "-";
                return;
            }
            if (Face == null) return;
            Face.text = time;
        }
    }
}
