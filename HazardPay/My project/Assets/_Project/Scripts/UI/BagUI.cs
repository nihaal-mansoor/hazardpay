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
            const float pw = 720f, ph = 730f;
            float x = w - pw - 40f, y = 150f;
            var panel = new Rect(x, y, pw, ph);
            UiKit.Panel(panel);
            UiKit.Header(new Rect(x + 8f, y + 8f, pw - 16f, 52f), inv.Bag.Name);

            // Summary: slots used and what it's all worth.
            float sy = y + 74f;
            UiKit.Shadow(new Rect(x + 24f, sy, 300f, 30f), $"{inv.UsedSlots} / {inv.Bag.Slots} slots", UiKit.LabelBold,
                inv.UsedSlots >= inv.Bag.Slots ? UiKit.Amber : Color.white);
            float vw = UiKit.RightBold.CalcSize(new GUIContent(inv.SellableValue.ToString("N0"))).x;
            UiKit.Shadow(new Rect(x, sy, pw - 24f, 30f), inv.SellableValue.ToString("N0"), UiKit.RightBold, UiKit.Yellow);
            UiKit.Coin(new Rect(x + pw - 24f - vw - 30f, sy + 3f, 22f, 22f));

            // Slot strip: one cell per slot, coloured by what fills it.
            const float cellGap = 4f;
            float cell = Mathf.Min(40f, (pw - 48f - (inv.Bag.Slots - 1) * cellGap) / inv.Bag.Slots);
            float cx = x + 24f, cy = sy + 40f;
            int used = 0;
            foreach (InventoryEntry e in inv.BagItems)
            {
                for (int s = 0; s < e.Size; s++)
                {
                    var r = new Rect(cx + used * (cell + cellGap), cy, cell, cell);
                    UiKit.Rect(r, Color.Lerp(e.Item.colour, Color.black, 0.15f));
                    UiKit.Border(r, e == selected ? Color.white : new Color(0f, 0f, 0f, 0.4f), e == selected ? 3f : 1f);
                    used++;
                }
            }
            for (; used < inv.Bag.Slots; used++)
            {
                var r = new Rect(cx + used * (cell + cellGap), cy, cell, cell);
                UiKit.Rect(r, new Color(0f, 0f, 0f, 0.3f));
                UiKit.Border(r, new Color(1f, 1f, 1f, 0.2f), 1f);
            }

            Hud.DrawLoadBar(inv, new Rect(x + 24f, cy + cell + 14f, pw - 48f, 30f));

            // Item list.
            float ly = cy + cell + 62f;
            UiKit.Shadow(new Rect(x + 30f, ly, 300f, 22f), "ITEM", UiKit.Tiny, UiKit.Dim);
            UiKit.Shadow(new Rect(x + 360f, ly, 80f, 22f), "SLOTS", UiKit.Tiny, UiKit.Dim);
            UiKit.Shadow(new Rect(x + 430f, ly, 90f, 22f), "KG", UiKit.Tiny, UiKit.Dim);
            UiKit.Shadow(new Rect(x + 500f, ly, 80f, 22f), "VALUE", UiKit.Tiny, UiKit.Dim);
            ly += 26f;

            if (inv.BagItems.Count == 0)
                UiKit.Shadow(new Rect(x + 30f, ly + 10f, pw - 60f, 30f), "Empty. Hold E on a carcass to harvest it.", UiKit.Label, UiKit.Dim);

            var entries = new List<InventoryEntry>(inv.BagItems);
            foreach (InventoryEntry e in entries)
            {
                var row = new Rect(x + 16f, ly, pw - 32f, 46f);
                bool isSelected = e == selected;
                UiKit.Bevel(row, isSelected || UiKit.Hover(new Rect(row.x, row.y, row.width - 100f, row.height)));
                if (GUI.Button(new Rect(row.x, row.y, row.width - 100f, row.height), GUIContent.none, GUIStyle.none)) selected = isSelected ? null : e;

                UiKit.Rect(new Rect(row.x + 14f, row.y + 14f, 18f, 18f), e.Item.colour);
                Color nameColour = e.Item.IsSellable ? (e.Item.sellValue >= 100 ? UiKit.Gold : UiKit.Blue) : Color.white;
                UiKit.Shadow(new Rect(row.x + 42f, row.y, 300f, row.height), e.Count > 1 ? $"{e.Item.displayName} x{e.Count}" : e.Item.displayName, RowStyle, nameColour);
                UiKit.Shadow(new Rect(x + 360f, row.y, 60f, row.height), e.Size.ToString(), RowStyle, Color.white);
                UiKit.Shadow(new Rect(x + 430f, row.y, 70f, row.height), $"{e.Weight:0.0}", RowStyle, Color.white);
                UiKit.Shadow(new Rect(x + 500f, row.y, 80f, row.height), e.Item.IsSellable ? e.Value.ToString() : "-", RowStyle, UiKit.Yellow);
                if (UiKit.Button(new Rect(row.xMax - 92f, row.y + 6f, 84f, 34f), "Drop", false, UiKit.SmallCenter))
                {
                    inv.DropBagEntry(e);
                    if (selected == e) selected = null;
                }
                ly += 52f;
            }

            if (inv.HandsFull)
            {
                ly += 8f;
                UiKit.Shadow(new Rect(x + 30f, ly, pw - 60f, 30f),
                    $"Both hands: <color={UiKit.Tag(UiKit.Gold)}>{inv.Hands.Item.displayName}</color>  ·  {inv.Hands.Weight:0.0} kg  ·  {Names.Scrip(inv.Hands.Value)}",
                    UiKit.LabelBold, Color.white);
            }

            float by = y + ph - 66f;
            if (UiKit.Button(new Rect(x + 16f, by, 180f, 48f), "Sort")) inv.SortBag();
            if (UiKit.Button(new Rect(x + 208f, by, 260f, 48f), "Drop All Loot")) inv.DropAllLoot();
            if (UiKit.Button(new Rect(x + 480f, by, pw - 496f, 48f), "Close  (Tab)")) UIState.BagOpen = false;

            UiKit.Shadow(new Rect(x + 24f, by - 30f, pw - 48f, 24f),
                "Click an item, then G to drop it. You can walk while this is open, but not look or shoot.", UiKit.Tiny, UiKit.Dim);
        }

        private static GUIStyle rowStyle;

        private static GUIStyle RowStyle => rowStyle != null && rowStyle.font == UiKit.LabelBold.font
            ? rowStyle
            : rowStyle = new GUIStyle(UiKit.LabelBold) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
    }
}
