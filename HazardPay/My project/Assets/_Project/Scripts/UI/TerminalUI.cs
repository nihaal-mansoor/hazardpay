using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The Company terminal screen: contract status, selling, shop and navigation.
    /// </summary>
    public class TerminalUI : MonoBehaviour
    {
        public static TerminalUI Instance { get; private set; }

        private enum Tab { Contract, Sell, Shop, Navigation }

        private Tab tab = Tab.Contract;

        private static readonly string[] CompanyLines =
        {
            "Remember: your safety is our third priority.",
            "Loot remains Company property until sold to the Company.",
            "Night shifts are voluntary. Quotas are not.",
            "Ejection is a standard contract termination procedure.",
            "Hazard pay is included in your hazard.",
            "Smile. Your vital signs are being monitored for quality purposes.",
        };

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            if (UIState.AnyMenuOpen) return;
            GameManager gm = GameManager.Instance;
            UIState.BagOpen = false;
            UIState.TerminalOpen = true;
            tab = gm.State == RunState.Orbit && gm.Credits == 0 && gm.Day == 1 && gm.Cycle == 1 ? Tab.Navigation
                : gm.Player.Inventory.SellableValue > 0 ? Tab.Sell : Tab.Contract;
            Sfx.Play2D(Sfx.Pickup);
        }

        /// <summary>Frame the terminal was closed on, so the same Tab press doesn't also open the bag.</summary>
        public static int ClosedFrame { get; private set; } = -1;

        public void Close()
        {
            if (UIState.TerminalOpen) ClosedFrame = Time.frameCount;
            UIState.TerminalOpen = false;
        }

        private void Update()
        {
            if (!UIState.TerminalOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.tabKey.wasPressedThisFrame) Close();
            if (kb.digit1Key.wasPressedThisFrame) tab = Tab.Contract;
            if (kb.digit2Key.wasPressedThisFrame) tab = Tab.Sell;
            if (kb.digit3Key.wasPressedThisFrame) tab = Tab.Shop;
            if (kb.digit4Key.wasPressedThisFrame) tab = Tab.Navigation;
        }

        private void OnGUI()
        {
            if (!UIState.TerminalOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            UiKit.Begin();
            GUI.depth = 0;

            float w = UiKit.Width, h = UiKit.Height;
            const float pw = 1100f, ph = 760f;
            float x = (w - pw) / 2f, y = (h - ph) / 2f;

            UiKit.Rect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.5f));
            UiKit.Rect(new Rect(x, y, pw, ph), new Color(0.01f, 0.04f, 0.02f, 0.97f));
            UiKit.Border(new Rect(x, y, pw, ph), UiKit.Green, 2f);

            UiKit.Text(new Rect(x + 30f, y + 18f, pw - 60f, 30f), "COMPANY TERMINAL v0.1   //   CONTRACT VESSEL 7", UiKit.Label, UiKit.Green);
            UiKit.Text(new Rect(x + 30f, y + 18f, pw - 60f, 30f), $"CREDITS: {gm.Credits}", UiKit.Right, UiKit.Green);

            string[] names = { "1 CONTRACT", "2 SELL", "3 SHOP", "4 NAVIGATION" };
            for (int i = 0; i < names.Length; i++)
            {
                var r = new Rect(x + 30f + i * 260f, y + 60f, 250f, 44f);
                bool active = (int)tab == i;
                if (GUI.Button(r, active ? $"<color=#5CFF8C><b>[ {names[i]} ]</b></color>" : names[i], UiKit.Button)) tab = (Tab)i;
            }

            var content = new Rect(x + 30f, y + 125f, pw - 60f, ph - 200f);
            switch (tab)
            {
                case Tab.Contract: DrawContract(gm, content); break;
                case Tab.Sell: DrawSell(gm, content); break;
                case Tab.Shop: DrawShop(gm, content); break;
                case Tab.Navigation: DrawNavigation(gm, content); break;
            }

            UiKit.Text(new Rect(x + 30f, y + ph - 50f, pw - 60f, 30f), "[Esc] or [Tab] close    [1-4] switch tab", UiKit.Small, UiKit.Dim);
        }

        // ---------- Tabs ----------

        private static void DrawContract(GameManager gm, Rect r)
        {
            string status = gm.State == RunState.Landed
                ? $"LANDED on Scrapyard Moon   {gm.DayCycle.ClockText}   {gm.DayCycle.Phase.ToString().ToUpper()}"
                : "IN ORBIT above Scrapyard Moon";
            string line = CompanyLines[(gm.Day + gm.Cycle * 3) % CompanyLines.Length];

            string text =
                $"CONTRACT CYCLE   {gm.Cycle}\n" +
                $"QUOTA            {gm.QuotaPaid} / {gm.Quota} credits\n" +
                $"DAY              {gm.Day} of {gm.DaysPerCycle}   ({gm.DaysLeft} left, including today)\n" +
                $"CREDITS          {gm.Credits} (to spend)\n" +
                $"STATUS           {status}\n\n" +
                "Credits from every sale count toward the quota AND stay yours to spend.\n" +
                "The quota is checked when the last day ends. Miss it and you are ejected.\n\n" +
                $"MESSAGE FROM THE COMPANY:\n\"{line}\"";
            UiKit.Text(r, text, UiKit.Label, UiKit.Green);
            UiKit.Bar(new Rect(r.x + 460f, r.y + 32f, 400f, 14f), gm.QuotaPaid / (float)gm.Quota, UiKit.Green, new Color(0.1f, 0.2f, 0.12f));
        }

        private static void DrawSell(GameManager gm, Rect r)
        {
            PlayerInventory inv = gm.Player.Inventory;
            List<InventoryEntry> carried = inv.SellableEntries.ToList();
            List<WorldItem> cargo = WorldItem.SellableInside(gm.Ship);
            int carriedValue = inv.SellableValue;
            int cargoValue = cargo.Sum(c => c.Value);

            var lines = new System.Text.StringBuilder();
            lines.AppendLine("<b>CARRIED</b>");
            if (carried.Count == 0) lines.AppendLine("  (nothing to sell)");
            foreach (InventoryEntry e in carried)
                lines.AppendLine($"  {e.Item.displayName}{(e.Count > 1 ? " x" + e.Count : "")}   {e.Value} cr");
            lines.AppendLine();
            lines.AppendLine("<b>CARGO HOLD</b> (items lying inside the ship)");
            if (cargo.Count == 0) lines.AppendLine("  (empty)");
            foreach (WorldItem c in cargo.Take(8))
                lines.AppendLine($"  {c.Item.displayName}{(c.Count > 1 ? " x" + c.Count : "")}   {c.Value} cr");
            if (cargo.Count > 8) lines.AppendLine($"  ...and {cargo.Count - 8} more");

            UiKit.Text(new Rect(r.x, r.y, r.width * 0.62f, r.height), lines.ToString(), UiKit.Label, UiKit.Green);

            float bx = r.x + r.width * 0.65f, bw = r.width * 0.35f;
            GUI.enabled = carriedValue > 0;
            if (GUI.Button(new Rect(bx, r.y, bw, 56f), $"SELL CARRIED  (+{carriedValue})", UiKit.Button))
                Sell(gm, inv.SellCarried());
            GUI.enabled = cargoValue > 0;
            if (GUI.Button(new Rect(bx, r.y + 70f, bw, 56f), $"SELL CARGO HOLD  (+{cargoValue})", UiKit.Button))
            {
                foreach (WorldItem c in cargo) Destroy(c.gameObject);
                Sell(gm, cargoValue);
            }
            GUI.enabled = carriedValue + cargoValue > 0;
            if (GUI.Button(new Rect(bx, r.y + 140f, bw, 56f), $"SELL EVERYTHING  (+{carriedValue + cargoValue})", UiKit.Button))
            {
                int total = inv.SellCarried() + cargoValue;
                foreach (WorldItem c in cargo) Destroy(c.gameObject);
                Sell(gm, total);
            }
            GUI.enabled = true;

            UiKit.Text(new Rect(bx, r.y + 220f, bw, 200f),
                "Night kills are worth 50% more.\n\nTip: anything you drop inside the ship (G, or hold G for all loot) is safe in the cargo hold and can be sold from here.",
                UiKit.Small, UiKit.Dim);
        }

        private static void Sell(GameManager gm, int amount)
        {
            if (amount <= 0) return;
            gm.AddEarnings(amount);
            Sfx.Play2D(Sfx.Sell);
            Hud.Toast($"+{amount} credits. Quota {gm.QuotaPaid} / {gm.Quota}.", 3f);
        }

        private static void DrawShop(GameManager gm, Rect r)
        {
            PlayerInventory inv = gm.Player.Inventory;
            float y = r.y;

            ShopRow(gm, r, ref y, "Pistol", "Semi-automatic, 12 rounds, goes on the hotbar. Loud: creatures hear it.",
                Content.PistolPrice, inv.HasWeapon(Content.Pistol) ? "OWNED" : null,
                () => inv.TryAddWeapon(Content.Pistol), "Your hotbar is full.");
            ShopRow(gm, r, ref y, $"Pistol rounds x{Content.RoundsPerPack}", $"You have {inv.CountItem(Content.PistolRounds)} spare (in your bag, 1 slot per 48).",
                Content.RoundsPrice, null,
                () => inv.TryAddToBag(Content.PistolRounds, Content.RoundsPerPack, 0, out _), "No room in your bag.");
            ShopRow(gm, r, ref y, "Medkit", "Goes on the hotbar: select it and left click for +50 health.",
                Content.MedkitPrice, null,
                () => inv.TryAddHotbarItem(Content.Medkit, 1), "Your hotbar is full (or that medkit stack is).");
            ShopRow(gm, r, ref y, "Boss Lure", "Place at the summoning site at night to summon the Burrow Mother.",
                Content.LurePrice, gm.BossDefeated ? "NOT NEEDED" : null,
                () => inv.TryAddToBag(Content.BossLure, 1, 0, out _), "No room in your bag.");

            int nextBag = inv.BagTierIndex + 1;
            if (nextBag < Content.Bags.Length)
            {
                BagTier b = Content.Bags[nextBag];
                ShopRow(gm, r, ref y, $"Bag: {b.Name}", $"{b.Slots} slots, comfortable up to {b.ComfortableWeight:0} kg (you have {inv.Bag.Slots} / {inv.Bag.ComfortableWeight:0} kg).",
                    b.Price, null, () => inv.UpgradeBag(nextBag), "");
            }
            else
            {
                ShopRow(gm, r, ref y, "Bag upgrades", $"You have the biggest bag: {inv.Bag.Name}.", 0, "MAXED", () => false, "");
            }
            ShopRow(gm, r, ref y, "Flashlight", "Press F to toggle. Essential at night.",
                Content.FlashlightPrice, gm.HasFlashlight ? "OWNED" : null,
                () => { gm.HasFlashlight = true; return true; }, "");
            ShopRow(gm, r, ref y, "Armour plating", "Take 25% less damage.",
                Content.ArmorPrice, gm.HasArmor ? "OWNED" : null,
                () => { gm.HasArmor = true; return true; }, "");
        }

        private static void ShopRow(GameManager gm, Rect r, ref float y, string name, string description, int price,
            string blockedLabel, System.Func<bool> buy, string failMessage)
        {
            UiKit.Text(new Rect(r.x, y, 620f, 28f), $"<b>{name}</b>", UiKit.Label, UiKit.Green);
            UiKit.Text(new Rect(r.x, y + 26f, 700f, 26f), description, UiKit.Small, UiKit.Dim);

            var button = new Rect(r.x + r.width - 280f, y + 4f, 280f, 46f);
            if (blockedLabel != null)
            {
                GUI.enabled = false;
                GUI.Button(button, blockedLabel, UiKit.Button);
                GUI.enabled = true;
            }
            else
            {
                bool affordable = gm.Credits >= price;
                if (GUI.Button(button, affordable ? $"BUY  {price} cr" : $"<color=#888888>BUY  {price} cr</color>", UiKit.Button))
                {
                    if (!affordable)
                    {
                        Sfx.Play2D(Sfx.Deny);
                        Hud.Toast($"Not enough credits: {name} costs {price}.", 2.5f);
                    }
                    else if (buy())
                    {
                        gm.TrySpend(price);
                        Sfx.Play2D(Sfx.Sell, 0.6f);
                        Hud.Toast($"Bought {name}.", 2f);
                    }
                    else
                    {
                        Sfx.Play2D(Sfx.Deny);
                        Hud.Toast(failMessage, 2.5f);
                    }
                }
            }
            y += 66f;
        }

        private void DrawNavigation(GameManager gm, Rect r)
        {
            float y = r.y;
            UiKit.Text(new Rect(r.x, y, 700f, 30f), "<b>1. SCRAPYARD MOON</b>   travel: free", UiKit.Label, UiKit.Green);
            UiKit.Text(new Rect(r.x, y + 30f, 700f, 50f), "Rusting junk fields. Scuttlers, Rustbacks; Pipe Lurkers at night.\nWeapon on sale: knife (you have it). Pistol available early for this prototype.", UiKit.Small, UiKit.Dim);
            if (gm.State == RunState.Orbit)
            {
                if (GUI.Button(new Rect(r.x + r.width - 280f, y, 280f, 56f), "LAND", UiKit.Button))
                {
                    Close();
                    gm.Land();
                }
            }
            else
            {
                if (GUI.Button(new Rect(r.x + r.width - 280f, y, 280f, 56f), "LAUNCH NOW", UiKit.Button))
                {
                    Close();
                    gm.LaunchNow();
                }
                UiKit.Text(new Rect(r.x + r.width - 280f, y + 60f, 280f, 50f), "Ends the day. Anyone outside is left behind.", UiKit.Small, UiKit.Amber);
            }

            y += 130f;
            UiKit.Text(new Rect(r.x, y, 700f, 30f), $"<b>2. FUNGAL SWAMP</b>   travel: {Content.Planet2TravelCost} cr", UiKit.Label,
                gm.BossDefeated ? UiKit.Green : UiKit.Dim);
            UiKit.Text(new Rect(r.x, y + 30f, 700f, 50f),
                gm.BossDefeated ? "Coordinates received. Weapon on sale there: pistol." : "LOCKED: kill the Burrow Mother to receive the coordinates.",
                UiKit.Small, UiKit.Dim);
            GUI.enabled = gm.BossDefeated && gm.State == RunState.Orbit;
            if (GUI.Button(new Rect(r.x + r.width - 280f, y, 280f, 56f), $"TRAVEL  {Content.Planet2TravelCost} cr", UiKit.Button))
            {
                if (!gm.TravelToPlanet2())
                {
                    Sfx.Play2D(Sfx.Deny);
                    Hud.Toast($"Travel costs {Content.Planet2TravelCost} credits.", 2.5f);
                }
            }
            GUI.enabled = true;
            if (gm.BossDefeated && gm.State != RunState.Orbit)
                UiKit.Text(new Rect(r.x + r.width - 280f, y + 60f, 280f, 50f), "Launch first, then travel from orbit.", UiKit.Small, UiKit.Amber);

            y += 130f;
            UiKit.Text(new Rect(r.x, y, 900f, 90f), "<b>3. HIVE WORLD   4. GLASS CANYONS   5. COMPANY CORE</b>\nCoordinates unknown.", UiKit.Label, UiKit.Dim);
        }
    }
}
