using HazardPay.Core;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// The objective line for a new crew: one step at a time from the first animal to the first credits. Silent once the crew has
    /// sold something in this run.
    /// </summary>
    public static class FirstHunt
    {
        private const float AtTheShip = 38f, BuggyNear = 40f;

        /// <summary>The step this contractor is at, or null when there is nothing left to teach.</summary>
        public static string Step(GameManager gm, PlayerRefs p, bool aboard)
        {
            if (!Teaching(gm)) return null;
            CutView cut = CutView.Current;
            if (cut != null) return cut.SeamDone ? "Pull the organs out, slowly" : "Draw the knife along the beads";
            if (ShipStock.TotalValue > 0) return $"Sell the organs at the {Names.Chute}";

            Vector3 me = p.transform.position;
            bool home = aboard || Near(me, WorldBuilder.ShipCenter, AtTheShip);
            Buggy buggy = Buggy.Instance;
            bool parked = BuggyPad.Contains(buggy);
            PlayerCarry carry = PlayerCarry.Of(p);
            if (carry != null && carry.Item is Carcass)
            {
                if (aboard) return "Put it on the cutting table";
                if (home) return "Carry it up the ramp to the cutting table";
                return buggy != null && !parked && Near(me, buggy.transform.position, BuggyNear) ? "Load it onto the buggy" : "Carry it to the ship";
            }

            if (CutTable.Instance != null && CutTable.Instance.Occupant != null) return "Cut it open on the cutting table";

            Carcass body = Closest(me);
            if (body == null)
            {
                string crouch = ActionBindings.Label(new ActionBindings.Entry("Crouch", "Player/Crouch"));
                return $"Sneak up on an animal ({crouch}) and stab it";
            }
            bool bodyHome = Near(body.transform.position, WorldBuilder.ShipCenter, AtTheShip);
            if (body.Stowed) return bodyHome ? "Take it from the buggy to the cutting table" : "Drive the body home";
            if (bodyHome) return "Put the body on the cutting table";
            if (buggy == null) return "Carry the body to the ship";
            if (parked) return "Get the body home: a buggy waits by the ramp";
            if (Near(body.transform.position, buggy.transform.position, BuggyNear)) return "Load the body onto the buggy";
            return Buggy.LocalSeated ? "Drive to the body" : "Get the body home: fetch the buggy";
        }

        /// <summary>This crew hasn't earned a credit yet.</summary>
        public static bool Teaching(GameManager gm) => gm != null && gm.State == RunState.Landed && gm.TotalEarned == 0;

        private static Carcass Closest(Vector3 me)
        {
            Carcass best = null;
            float nearest = float.MaxValue;
            foreach (Carcass c in Carcass.All)
            {
                if (c == null || c.Cut || c.IsCarried) continue;
                float d = (c.transform.position - me).sqrMagnitude;
                if (d >= nearest) continue;
                nearest = d;
                best = c;
            }
            return best;
        }

        private static bool Near(Vector3 a, Vector3 b, float within) => new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < within * within;
    }
}
