using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The bag screen (Tab). Shows every slot, what's in it, weight and value. Drop items or sort.
    /// The game keeps running and you can still walk while it's open: managing your bag in the field is a risk.
    /// </summary>
    public class BagUI : MonoBehaviour
    {
        public static BagUI Instance { get; private set; }

        private InventoryEntry selected;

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
                           gm.Player.Health.IsAlive && TerminalUI.ClosedFrame != Time.frameCount;
            if (!canOpen)
            {
                UIState.BagOpen = false;
                return;
            }

            if (kb.tabKey.wasPressedThisFrame || (kb.iKey.wasPressedThisFrame))
            {
                UIState.BagOpen = !UIState.BagOpen;
                selected = null;
            }

            if (UIState.BagOpen && selected != null && kb.gKey.wasPressedThisFrame)
            {
                gm.Player.Inventory.DropBagEntry(selected);
                selected = null;
            }
        }

        private void OnGUI()
        {
            if (!UIState.BagOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            PlayerInventory inv = gm.Player.Inventory;

            UiKit.Begin();
            GUI.depth = 1;

            float w = UiKit.Width;
            const float pw = 760f, ph = 820f;
            float x = w - pw - 40f, y = 130f;
            UiKit.Rect(new Rect(x, y, pw, ph), new Color(0.02f, 0.04f, 0.03f, 0.93f));
            UiKit.Border(new Rect(x, y, pw, ph), UiKit.Green, 2f);

            UiKit.Text(new Rect(x + 24f, y + 16f, pw - 48f, 34f), $"<b>{inv.Bag.Name.ToUpper()}</b>", UiKit.Label, UiKit.Green);
            UiKit.Text(new Rect(x + 24f, y + 16f, pw - 48f, 34f), $"{inv.UsedSlots}/{inv.Bag.Slots} slots · {inv.SellableValue} cr", UiKit.Right, UiKit.Green);

            // Slot strip: one cell per slot, coloured by what fills it.
            float cellGap = 4f;
            float cell = Mathf.Min(44f, (pw - 48f - (inv.Bag.Slots - 1) * cellGap) / inv.Bag.Slots);
            float cx = x + 24f, cy = y + 58f;
            int used = 0;
            foreach (InventoryEntry e in inv.BagItems)
            {
                for (int s = 0; s < e.Size; s++)
                {
                    var r = new Rect(cx + used * (cell + cellGap), cy, cell, cell);
                    UiKit.Rect(r, Color.Lerp(e.Item.colour, Color.black, 0.2f));
                    if (e == selected) UiKit.Border(r, UiKit.Amber, 3f);
                    used++;
                }
            }
            for (; used < inv.Bag.Slots; used++)
                UiKit.Border(new Rect(cx + used * (cell + cellGap), cy, cell, cell), new Color(1f, 1f, 1f, 0.25f), 1f);

            Hud.DrawLoadBar(inv, new Rect(x + 24f, cy + cell + 20f, pw - 48f, 12f));

            // Item list.
            float ly = cy + cell + 76f;
            UiKit.Text(new Rect(x + 24f, ly, 300f, 26f), "ITEM", UiKit.Small, UiKit.Dim);
            UiKit.Text(new Rect(x + 360f, ly, 80f, 26f), "SLOTS", UiKit.Small, UiKit.Dim);
            UiKit.Text(new Rect(x + 450f, ly, 90f, 26f), "WEIGHT", UiKit.Small, UiKit.Dim);
            UiKit.Text(new Rect(x + 550f, ly, 80f, 26f), "VALUE", UiKit.Small, UiKit.Dim);
            ly += 28f;

            if (inv.BagItems.Count == 0)
                UiKit.Text(new Rect(x + 24f, ly, pw - 48f, 30f), "Empty. Hold E on a carcass to harvest it.", UiKit.Label, UiKit.Dim);

            var entries = new List<InventoryEntry>(inv.BagItems);
            foreach (InventoryEntry e in entries)
            {
                var row = new Rect(x + 16f, ly - 2f, pw - 32f, 34f);
                bool isSelected = e == selected;
                if (isSelected) UiKit.Rect(row, new Color(1f, 0.75f, 0.2f, 0.15f));
                if (GUI.Button(new Rect(row.x, row.y, row.width - 110f, row.height), GUIContent.none, GUIStyle.none)) selected = isSelected ? null : e;

                UiKit.Rect(new Rect(x + 24f, ly + 6f, 18f, 18f), e.Item.colour);
                UiKit.Text(new Rect(x + 52f, ly + 2f, 300f, 30f), e.Count > 1 ? $"{e.Item.displayName} x{e.Count}" : e.Item.displayName, UiKit.Label, Color.white);
                UiKit.Text(new Rect(x + 360f, ly + 2f, 80f, 30f), e.Size.ToString(), UiKit.Label, Color.white);
                UiKit.Text(new Rect(x + 450f, ly + 2f, 90f, 30f), $"{e.Weight:0.0} kg", UiKit.Label, Color.white);
                UiKit.Text(new Rect(x + 550f, ly + 2f, 80f, 30f), e.Item.IsSellable ? e.Value.ToString() : "-", UiKit.Label, UiKit.Green);
                if (GUI.Button(new Rect(x + pw - 110f, ly - 1f, 86f, 32f), "DROP", UiKit.Button))
                {
                    inv.DropBagEntry(e);
                    if (selected == e) selected = null;
                }
                ly += 38f;
            }

            if (inv.HandsFull)
            {
                ly += 10f;
                UiKit.Text(new Rect(x + 24f, ly, pw - 48f, 30f),
                    $"BOTH HANDS: {inv.Hands.Item.displayName} · {inv.Hands.Weight:0.0} kg · {inv.Hands.Value} cr", UiKit.Label, UiKit.Amber);
            }

            float by = y + ph - 74f;
            if (GUI.Button(new Rect(x + 24f, by, 200f, 50f), "SORT", UiKit.Button)) inv.SortBag();
            if (GUI.Button(new Rect(x + 240f, by, 260f, 50f), "DROP ALL LOOT", UiKit.Button)) inv.DropAllLoot();
            if (GUI.Button(new Rect(x + 516f, by, 220f, 50f), "CLOSE (Tab)", UiKit.Button)) UIState.BagOpen = false;

            UiKit.Text(new Rect(x + 24f, by - 34f, pw - 48f, 28f),
                "Click an item, then G to drop it. You can still walk while this is open, but not look or shoot.",
                UiKit.Small, UiKit.Dim);
        }
    }
}
