using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// One item on the ship's shop rack. Hold E to buy it. Its price tag updates live.
    /// </summary>
    public class ShopItem : Interactable
    {
        public ShopKind Kind;
        public TextMesh PriceTag;

        private float nextLabelUpdate;

        public override string TaskName => "Buy";

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            ShopOffer offer = Shop.Get(Kind, gm, player.Inventory);
            bool can = Shop.CanBuy(Kind, gm, player.Inventory, out string reason);
            return new InteractionInfo
            {
                Title = $"{offer.Name}  ·  {offer.Price} cr",
                Details = offer.Description,
                Action = $"Hold E: Buy for {offer.Price} cr",
                HoldSeconds = 0.6f,
                Allowed = can,
                Reason = reason
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            bool ok = Shop.TryBuy(Kind, GameManager.Instance, player.Inventory, out string message);
            Sfx.Play2D(ok ? Sfx.Sell : Sfx.Deny, ok ? 0.6f : 1f);
            Hud.Toast(message, 2.5f);
            UpdateLabel();
            return ok;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextLabelUpdate) return;
            nextLabelUpdate = Time.unscaledTime + 0.5f;
            UpdateLabel();
        }

        private void UpdateLabel()
        {
            GameManager gm = GameManager.Instance;
            if (PriceTag == null || gm == null || gm.Player == null) return;
            ShopOffer offer = Shop.Get(Kind, gm, gm.Player.Inventory);
            string name = offer.Name.ToUpper();
            if (offer.Blocked != null)
            {
                PriceTag.text = $"{name}\n{offer.Blocked.ToUpper()}";
                PriceTag.color = new Color(0.55f, 0.55f, 0.55f);
            }
            else
            {
                PriceTag.text = $"{name}\n{offer.Price} cr";
                PriceTag.color = gm.Credits >= offer.Price ? new Color(0.35f, 1f, 0.55f) : new Color(1f, 0.55f, 0.35f);
            }
        }
    }
}
