using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// One press of E sells everything you carry AND everything lying in the cargo hold.
    /// </summary>
    public class DepositChute : Interactable
    {
        public static DepositChute Instance { get; private set; }

        protected override void OnEnable()
        {
            base.OnEnable();
            Instance = this;
            if (transform.Find("CarcassIntake") == null)
            {
                // Intake volume in front of the hatch (chute-local +z): a carcass dropped or thrown in is sold (see Carcass.Sell).
                var intake = new GameObject("CarcassIntake");
                intake.transform.SetParent(transform, false);
                intake.transform.localPosition = new Vector3(0f, 0.7f, 1.1f);
                var box = intake.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(1.8f, 1.4f, 1.2f);
                intake.AddComponent<CarcassIntake>();
            }
        }

        public override string TaskName => CarryingBody(GameManager.Instance != null ? GameManager.Instance.Player : null) ? "Render" : "Sell";

        /// <summary>Holding a fallen contractor (or a previous crew's body, solo): the chute offers to render them.</summary>
        private static bool CarryingBody(PlayerRefs player) =>
            player != null && player.Inventory.HandsFull && player.Inventory.Hands.Item == Content.CrewBody;

        private static InteractionInfo DescribeRender(GameManager gm)
        {
            bool wreck = !Networking.Net.IsOnline;
            int credits = gm.RenderValue(wreck);
            bool met = gm.Credits < gm.Quota && gm.Credits + credits >= gm.Quota;
            return new InteractionInfo
            {
                Title = Names.Chute,
                Details = $"Credits {gm.Credits} → <color=#F2EB78>{Mathf.Min(gm.Credits + credits, 99999)}</color> / quota {gm.Quota}" +
                          (met ? "  <color=#8EDB5E>QUOTA COVERED</color>" : "") + (wreck ? "" : "  ·  they lose this run's XP") + "  ·  G to put them down instead",
                Action = $"Hold E: Return company property (+{Names.Scrip(credits)})",
                HoldSeconds = 1.6f,
                Allowed = true
            };
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            if (CarryingBody(player)) return DescribeRender(gm);
            int carried = player.Inventory.SellableValue;
            int cargo = WorldItem.SellableInside(gm.Ship).Sum(w => w.Value);
            int stock = ShipStock.TotalValue; // a crewmate sees the host's stock (mirrored by NetGame)
            int total = carried + cargo + stock;

            return new InteractionInfo
            {
                Title = Names.Chute,
                Details = total > 0
                    ? $"Credits {gm.Credits} → <color=#F2EB78>{Mathf.Min(gm.Credits + total, 99999)}</color> / quota {gm.Quota}" +
                      (gm.Credits < gm.Quota && gm.Credits + total >= gm.Quota ? "  <color=#8EDB5E>QUOTA COVERED</color>" : "")
                    : "",
                Action = stock > 0 ? $"Hold E: Sell organs (+{Names.Scrip(total)})" : $"E: Sell everything (+{Names.Scrip(total)})",
                HoldSeconds = stock > 0 ? 0.8f : 0f,
                Allowed = total > 0,
                Reason = "Nothing to sell: cut a body open first"
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            GameManager gm = GameManager.Instance;
            if (CarryingBody(player)) return Render(gm);
            // Prices are learned by selling (docs/DESIGN-V2.md 13.4): remember what each thing went for.
            foreach (InventoryEntry e in player.Inventory.SellableEntries) ItemText.NoteSold(e.Item, e.Count, e.Value);
            foreach (WorldItem w in WorldItem.SellableInside(gm.Ship)) ItemText.NoteSold(w.Item, w.Count, w.Value);
            int carried = player.Inventory.SellCarried();
            bool hasStock = ShipStock.TotalValue > 0;
            int stock = Networking.Net.IsClientOnly ? 0 : ShipStock.TakeAll(); // a crewmate asks the host to sell the stock
            carried += stock; // the cut organs sell through the same path
            if (Networking.Net.IsOnline)
            {
                // The host sells your carried loot plus the cargo hold, and tells the crew.
                if (Networking.Net.IsServer) gm.SellAtChute(carried);
                else Networking.NetGame.Instance?.SellRpc(carried, hasStock);
                Sfx.Play2D(Sfx.Sell);
                return true;
            }

            List<WorldItem> cargo = WorldItem.SellableInside(gm.Ship);
            int total = carried + cargo.Sum(w => w.Value);
            foreach (WorldItem w in cargo) Destroy(w.gameObject);
            if (total <= 0) return false;

            gm.AddEarnings(total);
            Sfx.Play2D(Sfx.Sell);
            Hud.Toast($"Sold for <color=#F2EB78>{Names.Scrip(total)}</color>.  Credits {gm.Credits} / quota {gm.Quota}", 3f);
            return true;
        }

        /// <summary>Hold E with a body in your arms: render it (the host validates and pays, in co-op).</summary>
        private static bool Render(GameManager gm)
        {
            if (Networking.Net.IsClientOnly)
            {
                Networking.NetGame.Instance?.RenderRpc();
                return true;
            }
            return Networking.Net.IsOnline ? gm.ServerRender(Networking.Net.LocalId) : gm.SoloRender();
        }
    }
}
