using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// The ship's launch lever by the door. Hold E: land (in orbit) or launch early (on the planet).
    /// </summary>
    public class LaunchLever : Interactable
    {
        public Transform Handle;
        public Renderer HandleRenderer;

        public override string TaskName => GameManager.Instance != null && GameManager.Instance.State == RunState.Orbit ? "Land" : "Launch";

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            if (gm.State == RunState.Orbit)
                return new InteractionInfo
                {
                    Title = "Launch lever",
                    Details = $"Destination: {Names.Planet1}  ·  Day {gm.Day} of {gm.DaysPerCycle}  ·  Forecast: {Conditions.Name(Conditions.Forecast)}",
                    Action = "Hold E: Land",
                    HoldSeconds = 0.8f,
                    Allowed = true
                };

            if (gm.State == RunState.Landed)
                return new InteractionInfo
                {
                    Title = "Launch lever",
                    Details = $"Ends the day early. Anyone outside is left behind.  ({gm.DayCycle.ClockText})",
                    Hint = gm.PayDayShort > 0 ? $"Pay day: you are {gm.PayDayShort} credits short. Launching ends the contract"
                        : Vehicles.BuggyFleet.OffPad ? "The buggy isn't on its pad: it stays behind" : null,
                    Action = "Hold E: Launch now",
                    HoldSeconds = 1.5f,
                    Allowed = !gm.PlayerDeadThisDay
                };

            return new InteractionInfo { Title = "Launch lever", Allowed = false, Reason = "Not now" };
        }

        public override bool Interact(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            if (gm.State == RunState.Orbit)
            {
                gm.Land();
                return true;
            }
            if (gm.State == RunState.Landed)
            {
                gm.LaunchNow();
                return true;
            }
            return false;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (Handle == null || gm == null) return;
            // Handle up in orbit (ready to land), down while landed.
            float target = gm.State == RunState.Landed ? 40f : -40f;
            Handle.localRotation = Quaternion.RotateTowards(Handle.localRotation, Quaternion.Euler(target, 0f, 0f), 180f * Time.deltaTime);
        }
    }
}
