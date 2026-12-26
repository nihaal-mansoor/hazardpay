using HazardPay.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The store terminal's open/close logic (Requisitions). E opens it; walking away (W/A/S/D), E, Tab or Esc closes
    /// it. The screen itself is <see cref="StoreScreen"/>.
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
            if (Keys.Down(GameKey.Bag) || Keys.Down(GameKey.Interact) ||
                kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ||
                kb.sKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                Close();
        }

        /// <summary>Test hook (bridge exec): buys an offer by name, e.g. "Tablet".</summary>
        public static string TestBuy(string kind)
        {
            if (!System.Enum.TryParse(kind, true, out ShopKind k)) return "error: unknown offer " + kind;
            GameManager gm = GameManager.Instance;
            bool ok = Shop.TryBuy(k, gm, gm.Player.Inventory, out string message);
            return (ok ? "ok: " : "no: ") + message;
        }

        /// <summary>Buys an offer (the store screen calls this).</summary>
        public static void Buy(ShopKind kind)
        {
            GameManager gm = GameManager.Instance;
            bool ok = Shop.TryBuy(kind, gm, gm.Player.Inventory, out string message);
            Sfx.Play2D(ok ? Sfx.Sell : Sfx.Deny, ok ? 0.6f : 1f);
            Hud.Toast(message, 2.5f);
            if (ok) InputTracker.CompleteTask("Buy");
        }
    }
}
