using HazardPay.Player;
using HazardPay.UI;

namespace HazardPay.World
{
    /// <summary>The ship's Company terminal: selling, shop, contract and navigation.</summary>
    public class Terminal : Interactable
    {
        public override InteractionInfo Describe(PlayerRefs player) => new InteractionInfo
        {
            Title = "Company terminal",
            Details = "Full lists and Company messages (the stations do the routine jobs faster)",
            Action = "E: Use",
            Allowed = true
        };

        // Opening the terminal isn't a task by itself; selling or buying from it is.
        public override string TaskName => null;

        public override bool Interact(PlayerRefs player)
        {
            if (TerminalUI.Instance == null) return false;
            TerminalUI.Instance.Open();
            return true;
        }
    }
}
