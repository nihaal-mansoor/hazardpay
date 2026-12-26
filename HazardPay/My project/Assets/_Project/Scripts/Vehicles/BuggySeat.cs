using HazardPay.Core;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// What you look at to use the buggy: tap E to take the nearest free seat (driver first), hold E to winch it upright when it is on its side.
    /// At a loaded bed: hold E to take a body out, tap E to get in.
    /// While you are seated the interactor is switched off and Buggy handles E (get out).
    /// </summary>
    public class BuggySeat : Interactable, IQuickTap
    {
        private Buggy buggy;

        private void Awake() => buggy = GetComponent<Buggy>();

        public override string TaskName => "Buggy";

        protected override float HighlightGlow => 0.1f;

        public override InteractionInfo Describe(PlayerRefs player)
        {
            if (buggy.NeedsWinch)
                return new InteractionInfo { Title = "Buggy", Details = "It's on its side.", Action = "Hold E: Winch upright", HoldSeconds = 1.2f, Allowed = true };
            if (buggy.Winching)
                return new InteractionInfo { Title = "Buggy", Details = "The winch is working.", Action = "", Allowed = false };

            Buggy.Seat seat = buggy.NearestFreeSeat(player.transform.position);
            Carcass body = buggy.Bed.WithinReach(player);
            if (body != null && body.CanCarry(player, out _))
                return new InteractionInfo
                {
                    Title = body.Label, Action = "Hold E: Take out", HoldSeconds = 0.4f, Allowed = Time.frameCount != Buggy.LastExitFrame,
                    Hint = TapHint(buggy, player)
                };
            if (seat == null)
                return new InteractionInfo { Title = "Buggy", Action = "E: Get in", Allowed = false, Reason = "The buggy is full." };
            return new InteractionInfo
            {
                Title = "Buggy",
                Details = seat.Driver ? "" : seat.Gunner ? "Stand on the bed" : seat.Name + " seat",
                Action = seat.Driver ? "E: Drive" : seat.Gunner ? "E: Ride on the bed" : "E: Ride along",
                Allowed = Time.frameCount != Buggy.LastExitFrame
            };
        }

        /// <summary>What a tap does at the loaded bed, where holding E takes a body out (null when every seat is taken).</summary>
        public static string TapHint(Buggy buggy, PlayerRefs player)
        {
            Buggy.Seat seat = buggy.NearestFreeSeat(player.transform.position);
            return seat == null ? null : $"Tap {Keys.Label(GameKey.Interact)}: {(seat.Driver ? "Drive" : seat.Gunner ? "Ride on the bed" : "Ride along")}";
        }

        public override bool Interact(PlayerRefs player)
        {
            if (Time.frameCount == Buggy.LastExitFrame) return false;
            if (buggy.NeedsWinch) return buggy.StartWinch();
            Carcass body = buggy.Winching ? null : buggy.Bed.WithinReach(player);
            if (body != null && body.CanCarry(player, out _)) return PlayerCarry.Of(player).Begin(body);
            return buggy.BoardNearest(player);
        }

        public bool Tap(PlayerRefs player) => !buggy.NeedsWinch && !buggy.Winching && Time.frameCount != Buggy.LastExitFrame && buggy.BoardNearest(player);
    }
}
