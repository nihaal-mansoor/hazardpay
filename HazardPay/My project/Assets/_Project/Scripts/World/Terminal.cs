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
            Details = "Sell · Shop · Contract · Navigation",
            Action = "E: Use",
            Allowed = true
        };

        public override void Interact(PlayerRefs player)
        {
            if (TerminalUI.Instance != null) TerminalUI.Instance.Open();
        }
    }
}
