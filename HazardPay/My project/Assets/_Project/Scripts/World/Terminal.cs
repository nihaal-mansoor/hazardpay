using HazardPay.Player;
using HazardPay.UI;

namespace HazardPay.World
{
    /// <summary>The ship's Company terminal: selling, shop, contract and navigation.</summary>
    public class Terminal : Interactable
    {
        public override string GetPrompt(PlayerRefs player) => "E: Use the Company terminal";

        public override void Interact(PlayerRefs player)
        {
            if (TerminalUI.Instance != null) TerminalUI.Instance.Open();
        }
    }
}
