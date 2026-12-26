using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The buggy's hood (its own small collider, so looking at it is different from looking at a seat): hold E with a jerry can in your
    /// arms to pour 40% of a tank (2 s), or with a Repair Kit in your bag to patch it up (4 s, +50%).
    /// </summary>
    public class BuggyService : Interactable
    {
        private Buggy buggy;

        public override string TaskName => "BuggyService";

        private void Awake() => buggy = GetComponentInParent<Buggy>();

        private static bool CarryingCan(out JerryCan can)
        {
            can = PlayerCarry.LocalActive ? PlayerCarry.Local.Item as JerryCan : null;
            return can != null;
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            if (CarryingCan(out _))
            {
                bool room = buggy.Fuel < 0.999f;
                return new InteractionInfo
                {
                    Title = "Buggy fuel tank", Details = room ? "" : "The tank is full.", Action = "Hold E: Pour fuel", HoldSeconds = 2f,
                    Allowed = room, Reason = "The tank is full."
                };
            }
            bool hasKit = player.Inventory.CountItem(Content.RepairKit) > 0;
            if (buggy.Health >= 0.999f)
                return new InteractionInfo { Title = "Buggy", Details = hasKit ? "No dents." : "", Action = "", Allowed = false };
            return new InteractionInfo
            {
                Title = "Buggy", Details = buggy.Wrecked ? "It's wrecked." : "It's banged up.",
                Action = "Hold E: Repair", HoldSeconds = 4f,
                Allowed = hasKit, Reason = "You need a Repair Kit."
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            if (CarryingCan(out JerryCan can))
            {
                if (buggy.Fuel >= 0.999f) return false;
                can.Pour(buggy, player);
                Hud.Toast("Fuel poured.", 2f);
                return true;
            }
            if (buggy.Health >= 0.999f || !player.Inventory.RemoveItem(Content.RepairKit, 1)) return false;
            buggy.Repair(0.5f);
            Hud.Toast("The buggy is patched up.", 2.5f);
            return true;
        }
    }
}
