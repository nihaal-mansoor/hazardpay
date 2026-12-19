using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;

namespace HazardPay.World
{
    /// <summary>
    /// One press of E sells everything you carry AND everything lying in the cargo hold.
    /// </summary>
    public class DepositChute : Interactable
    {
        public override string TaskName => "Sell";

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            int carried = player.Inventory.SellableValue;
            int cargo = WorldItem.SellableInside(gm.Ship).Sum(w => w.Value);
            int total = carried + cargo;

            return new InteractionInfo
            {
                Title = Names.Chute,
                Details = total > 0 ? $"Carried {carried} + cargo hold {cargo} {Names.Currency}" : "Bring loot here to sell it",
                Action = $"E: Sell everything (+{Names.Scrip(total)})",
                Allowed = total > 0,
                Reason = "Nothing to sell yet: harvest carcasses and bring the loot back"
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            List<WorldItem> cargo = WorldItem.SellableInside(gm.Ship);
            int total = player.Inventory.SellCarried() + cargo.Sum(w => w.Value);
            foreach (WorldItem w in cargo) Destroy(w.gameObject);
            if (total <= 0) return false;

            gm.AddEarnings(total);
            Sfx.Play2D(Sfx.Sell);
            Hud.Toast($"Sold for <color=#F2EB78>{Names.Scrip(total)}</color>.  Quota {gm.QuotaPaid} / {gm.Quota}", 3f);
            return true;
        }
    }
}
