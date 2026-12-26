using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// Opens and closes the inventory (Tab or I) and keeps the "offer tray": an item you tried to pick up with no room
    /// waits beside the grid so you can make space and drag it in. The screen itself is <see cref="InventoryScreen"/>.
    /// </summary>
    public class BagUI : MonoBehaviour
    {
        public static BagUI Instance { get; private set; }

        /// <summary>The item waiting beside the grid (no room for it when you tried to pick it up), or null.</summary>
        public static WorldItem Offered { get; private set; }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            Keyboard kb = Keyboard.current;
            if (gm == null || kb == null) return;

            bool canOpen = (gm.State == RunState.Orbit || gm.State == RunState.Landed) && !UIState.AnyMenuOpen &&
                           gm.Player.Health.IsAlive && TerminalUI.ClosedFrame != Time.frameCount && !DaySummary.Showing;
            if (!canOpen)
            {
                UIState.BagOpen = false;
                Offered = null;
                return;
            }

            if ((Keys.Down(GameKey.Bag) || kb.iKey.wasPressedThisFrame) && !InventoryScreen.CapturingKeys)
            {
                UIState.BagOpen = !UIState.BagOpen;
                Sfx.Play2D(Sfx.UiTick, 0.5f);
            }
            if (!UIState.BagOpen)
            {
                Offered = null;
                return;
            }

            // The offered item walked away from (or was taken): forget it.
            if (Offered != null && (Offered.Claimed || Vector3.Distance(Offered.transform.position, gm.Player.transform.position) > 4f))
                Offered = null;
        }

        /// <summary>Opens the bag with this item waiting beside the grid: make room and drag it in.</summary>
        public static void Offer(WorldItem item)
        {
            Offered = item;
            UIState.BagOpen = true;
            Hud.Toast("No room in the bag. Make space and move the new item in.", 3f);
        }

        public static void ClearOffer() => Offered = null;
    }
}
