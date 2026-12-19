using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The Company store, on the ship's terminal. One page, no tabs.
    /// E opens it; one click (or the item's number key) buys; walking, E, Tab or Esc closes it.
    /// Selling is at the deposit chute, landing at the lever, the quota on the wall monitor.
    /// </summary>
    public class TerminalUI : MonoBehaviour
    {
        public static TerminalUI Instance { get; private set; }

        /// <summary>Frame the terminal was closed on, so the same key press doesn't also do something else.</summary>
        public static int ClosedFrame { get; private set; } = -1;

        private int openedFrame;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            // Don't reopen on the same E press that just closed it.
            if (UIState.AnyMenuOpen || ClosedFrame == Time.frameCount) return;
            UIState.BagOpen = false;
            UIState.TerminalOpen = true;
            openedFrame = Time.frameCount;
            Sfx.Play2D(Sfx.Pickup);
        }

        public void Close()
        {
            if (UIState.TerminalOpen) ClosedFrame = Time.frameCount;
            UIState.TerminalOpen = false;
        }

        private void Update()
        {
            if (!UIState.TerminalOpen || Time.frameCount == openedFrame) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // Closing never costs an extra deliberate step: just start walking away.
            if (kb.tabKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame ||
                kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ||
                kb.sKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            // Number keys buy directly: 1 = first item, and so on.
            for (int i = 0; i < Shop.RackOrder.Length && i < 9; i++)
                if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Buy(Shop.RackOrder[i]);
        }

        private static void Buy(ShopKind kind)
        {
            GameManager gm = GameManager.Instance;
            bool ok = Shop.TryBuy(kind, gm, gm.Player.Inventory, out string message);
            Sfx.Play2D(ok ? Sfx.Sell : Sfx.Deny, ok ? 0.6f : 1f);
            Hud.Toast(message, 2.5f);
            if (ok) InputTracker.CompleteTask("Buy");
        }

        private void OnGUI()
        {
            if (!UIState.TerminalOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            PlayerInventory inv = gm.Player.Inventory;

            UiKit.Begin();
            GUI.depth = 0;

            float w = UiKit.Width, h = UiKit.Height;
            const float pw = 1000f;
            float ph = 150f + Shop.RackOrder.Length * 66f + 60f;
            float x = (w - pw) / 2f, y = (h - ph) / 2f;

            UiKit.Rect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.45f));
            UiKit.Rect(new Rect(x, y, pw, ph), new Color(0.01f, 0.04f, 0.02f, 0.97f));
            UiKit.Border(new Rect(x, y, pw, ph), UiKit.Green, 2f);

            UiKit.Text(new Rect(x + 30f, y + 18f, pw - 60f, 34f), "<b>COMPANY STORE</b>", UiKit.Label, UiKit.Green);
            UiKit.Text(new Rect(x + 30f, y + 18f, pw - 60f, 34f), $"CREDITS {gm.Credits}   ·   QUOTA {gm.QuotaPaid}/{gm.Quota}", UiKit.Right, UiKit.Green);
            UiKit.Text(new Rect(x + 30f, y + 56f, pw - 60f, 26f),
                "Click an item or press its number to buy.  Walk away (or E / Tab / Esc) to close.", UiKit.Small, UiKit.Dim);

            float row = y + 100f;
            for (int i = 0; i < Shop.RackOrder.Length; i++)
            {
                ShopKind kind = Shop.RackOrder[i];
                ShopOffer offer = Shop.Get(kind, gm, inv);
                bool can = Shop.CanBuy(kind, gm, inv, out string reason);
                var r = new Rect(x + 20f, row, pw - 40f, 58f);

                UiKit.Rect(r, new Color(1f, 1f, 1f, can ? 0.06f : 0.02f));
                if (can && GUI.Button(r, GUIContent.none, GUIStyle.none)) Buy(kind);

                Color nameColour = can ? UiKit.Green : offer.Blocked != null ? UiKit.Dim : UiKit.Amber;
                UiKit.Text(new Rect(r.x + 12f, r.y + 4f, 40f, 30f), $"{i + 1}", UiKit.Label, UiKit.Dim);
                UiKit.Text(new Rect(r.x + 50f, r.y + 4f, 520f, 30f), $"<b>{offer.Name}</b>", UiKit.Label, nameColour);
                UiKit.Text(new Rect(r.x + 50f, r.y + 30f, 640f, 26f), offer.Description, UiKit.Small, UiKit.Dim);

                string right = offer.Blocked != null ? offer.Blocked.ToUpper()
                    : can ? $"{offer.Price} cr" : $"{offer.Price} cr  ·  {reason}";
                UiKit.Text(new Rect(r.x, r.y + 14f, r.width - 16f, 30f), right, UiKit.Right, can ? UiKit.Green : UiKit.Dim);
                row += 66f;
            }
        }
    }
}
