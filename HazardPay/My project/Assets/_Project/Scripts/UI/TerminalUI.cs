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
            float ph = 150f + Shop.RackOrder.Length * 66f + 10f;
            float x = (w - pw) / 2f, y = (h - ph) / 2f;

            UiKit.Rect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.45f));
            UiKit.Panel(new Rect(x, y, pw, ph), "STORE");

            UiKit.Text(new Rect(x + 30f, y + 70f, pw - 60f, 30f), $"CREDITS  {gm.Credits}", UiKit.Mono, UiKit.Green);
            UiKit.Text(new Rect(x + 30f, y + 70f, pw - 60f, 30f), $"QUOTA  {gm.QuotaPaid} / {gm.Quota}", UiKit.MonoRight, UiKit.Green);
            UiKit.Text(new Rect(x + 30f, y + 100f, pw - 60f, 26f),
                "> Click an item or press its number to buy. Walk away (or E / Tab / Esc) to close.", UiKit.MonoSmall, UiKit.Dim);

            float row = y + 136f;
            for (int i = 0; i < Shop.RackOrder.Length; i++)
            {
                ShopKind kind = Shop.RackOrder[i];
                ShopOffer offer = Shop.Get(kind, gm, inv);
                bool can = Shop.CanBuy(kind, gm, inv, out string reason);
                var r = new Rect(x + 20f, row, pw - 40f, 58f);

                UiKit.Rect(r, new Color(1f, 1f, 1f, can ? 0.06f : 0.02f));
                if (can && GUI.Button(r, GUIContent.none, GUIStyle.none)) Buy(kind);

                Color nameColour = can ? UiKit.Green : offer.Blocked != null ? UiKit.Dim : UiKit.Amber;
                UiKit.KeyChip(new Rect(r.x + 10f, r.y + 14f, 28f, 28f), $"{i + 1}", can ? UiKit.Green : UiKit.Dim);
                UiKit.Text(new Rect(r.x + 52f, r.y + 4f, 520f, 30f), offer.Name.ToUpper(), UiKit.Mono, nameColour);
                UiKit.Text(new Rect(r.x + 52f, r.y + 32f, 600f, 24f), offer.Description, UiKit.MonoSmall, UiKit.Dim);

                if (offer.Blocked != null)
                {
                    UiKit.Text(new Rect(r.x, r.y + 16f, r.width - 16f, 30f), offer.Blocked.ToUpper(), UiKit.MonoRight, UiKit.Dim);
                }
                else
                {
                    UiKit.Text(new Rect(r.x, r.y + 4f, r.width - 16f, 30f), $"{offer.Price} CR", UiKit.MonoRight, can ? UiKit.Green : UiKit.Amber);
                    if (!can) UiKit.Text(new Rect(r.x + 660f, r.y + 32f, r.width - 676f, 24f), reason, UiKit.MonoSmallRight, UiKit.Dim);
                }
                row += 66f;
            }
        }
    }
}
