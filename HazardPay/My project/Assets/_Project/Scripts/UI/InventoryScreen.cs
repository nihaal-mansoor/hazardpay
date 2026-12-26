using System;
using System.Collections.Generic;
using System.Text;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// The inventory (Tab), after the Resident Evil 2 reference (docs/DESIGN-V2.md 13.5): tabs MAP · ITEM · FILES
    /// (Q / E), the objective and the ECG vitals on the left, the quick-slot cross (1-4) in the centre, the bag grid on
    /// the right with its X cells (what a bigger bag would add), the item's name, category and description under it,
    /// and a small item menu (Use / Examine / Equip / Drop).
    ///
    /// Keyboard: arrows or WASD move, Space confirms, Shift picks an item up to move it, R turns it, 1-4 puts a tool in
    /// a quick slot, X sorts, Esc backs out. Mouse: drag and drop (onto a quick slot too), right-click turns, drag out
    /// of the bag to drop it, click opens the item menu. The game keeps running behind it; you stand still.
    /// </summary>
    public class InventoryScreen : UiScreen
    {
        public override bool DimsGame => true;

        private enum Tab { Map, Item, Files }
        private enum Zone { Grid, Quick, Offer }
        private enum Source { None, Bag, Quick, Offer }

        private const float Cell = 80f, Step = 90f;

        private static InventoryScreen active;
        private Tab tab = Tab.Item;

        // Elements
        private VisualElement scrim, itemPage, mapPage, filesPage, gridWrap, cellLayer, itemLayer, details, menu, offer, examine, examineView;
        private Label objText, vitalsWord, overweight, money, handsLine, detName, detCat, detDesc, desc, exName, exNote, offerLabel;
        private VisualElement[] tabEls = new VisualElement[3];
        private VisualElement prompts, vitals;
        private Ecg ecg;
        private QuickCross cross;
        private ItemTile ghost, offerTile;
        private MapView map;
        private FilesView files;

        // State
        private Zone zone = Zone.Grid;
        private int cx, cy, slot = 2;
        private string signature;
        private readonly List<ItemTile> itemTiles = new List<ItemTile>();
        private readonly Dictionary<long, VisualElement> cellEls = new Dictionary<long, VisualElement>();
        private int gridW, gridH, footW, footH;

        // Moving an item (keyboard Shift, or a mouse drag).
        private Source moveFrom = Source.None;
        private InventoryEntry moving;
        private int moveSlot;
        private bool moveRotated, mouseDrag;
        private Vector2 grabCell;
        private int tx, ty;
        private Vector2 pointer;
        private bool pressed;
        private Vector2 pressAt;
        private Source pressSource;
        private InventoryEntry pressEntry;
        private int pressSlot;

        // Item menu and examine.
        private struct MenuItem { public string Label, Desc; public bool Enabled; public Action Act; }
        private readonly List<MenuItem> menuItems = new List<MenuItem>();
        private int menuIndex;
        private bool menuOpen, examining;
        private float exYaw, exPitch;

        public static bool CapturingKeys => active != null && active.Visible && (active.moveFrom != Source.None || active.menuOpen || active.examining);

        /// <summary>Esc: back out of the item menu, a move or Examine first; false = close the inventory.</summary>
        public static bool ConsumeEscape()
        {
            if (active == null || !active.Visible) return false;
            if (active.examining) { active.EndExamine(); return true; }
            if (active.menuOpen) { active.CloseMenu(); return true; }
            if (active.moveFrom != Source.None) { active.CancelMove(); return true; }
            return false;
        }

        protected override void Build(VisualElement root)
        {
            active = this;
            scrim = Ui.Scrim(root, true);
            scrim.pickingMode = PickingMode.Position;
            root.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            root.RegisterCallback<PointerDownEvent>(OnPointerDown);
            root.RegisterCallback<PointerUpEvent>(OnPointerUp);

            // ---- Left: objective, vitals, money ----
            VisualElement obj = Ui.El(root, "objective");
            obj.style.backgroundImage = UiTextures.ObjectiveBand;
            Ui.Text(obj, "›", "obj-mark");
            objText = Ui.Text(obj, "", "obj-text");

            vitals = Ui.El(root, "vitals");
            vitals.style.bottom = 170f;
            ecg = new Ecg();
            vitals.Add(ecg);
            vitalsWord = Ui.Text(vitals, "FIT", "vitals-word", "fit");
            overweight = Ui.Text(root, "OVERWEIGHT", "overweight");
            overweight.style.left = 98f;
            overweight.style.bottom = 130f;
            money = Ui.Text(root, "", "money");
            money.style.bottom = 86f;
            handsLine = Ui.Text(root, "", "money");
            handsLine.style.bottom = 380f;

            // ---- Tabs ----
            VisualElement tabs = Ui.El(root, "inv-tabs");
            Ui.Chip(tabs, "Q").Clickable(null, () => SwitchTab(-1));
            string[] names = { "MAP", "ITEM", "FILES" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                VisualElement t = Ui.El(tabs, "tab");
                Ui.Text(t, names[i], "tab-label");
                Ui.El(t, "tab-dot");
                t.Clickable(null, () => SetTab((Tab)k));
                tabEls[i] = t;
            }
            Ui.Chip(tabs, "E").Clickable(null, () => SwitchTab(1));
            Ui.El(root, "inv-rule");

            // ---- ITEM page ----
            itemPage = Ui.El(root, "fill");
            cross = new QuickCross(itemPage);
            cross.Root.style.left = 810f; // re-centred every frame (TickItems)
            cross.Root.style.top = 228f;
            for (int i = 0; i < 4; i++) cross.Slots[i].Root.pickingMode = PickingMode.Position;

            gridWrap = Ui.El(itemPage, "grid-wrap");
            gridWrap.style.width = 440f;
            gridWrap.style.height = 360f;
            cellLayer = Ui.El(gridWrap, "fill");
            itemLayer = Ui.El(gridWrap, "fill");

            details = Ui.El(itemPage, "details");
            details.style.right = StyleKeyword.Auto;
            Ui.El(details, "det-rule");
            detName = Ui.Text(details, "", "det-name");
            detCat = Ui.Text(details, "", "det-cat");
            Ui.El(details, "det-rule");
            detDesc = Ui.Text(details, "", "det-desc");
            Ui.El(details, "det-rule");

            offer = Ui.El(itemPage, "offer");
            offer.style.left = 880f;
            offer.style.top = 560f;
            offerLabel = Ui.Text(offer, "NEW", "offer-label");
            var tileHolder = Ui.El(offer);
            tileHolder.style.width = 170f;
            tileHolder.style.height = 170f;
            offerTile = new ItemTile(tileHolder, Cell, Cell);
            Ui.Text(offer, "Move it into the bag", "offer-hint");

            ghost = new ItemTile(itemPage, Cell, Cell);
            ghost.Root.AddToClassList("ghost");
            ghost.Root.Show(false);

            menu = Ui.El(itemPage, "item-menu");
            menu.Show(false);

            // ---- MAP and FILES pages ----
            mapPage = Ui.El(root, "fill");
            map = new MapView(mapPage);
            filesPage = Ui.El(root, "fill");
            files = new FilesView(filesPage);

            // ---- Examine overlay ----
            examine = Ui.El(root, "examine");
            examineView = Ui.El(examine, "examine-view");
            exName = Ui.Text(examine, "", "examine-name");
            exNote = Ui.Text(examine, "", "det-note");
            examine.Show(false);

            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        /// <summary>Screenshots (PlaytestCommands.ShowScreen bag:map|files|menu|examine|move).</summary>
        public void Test(string arg)
        {
            tab = arg == "map" ? Tab.Map : arg == "files" ? Tab.Files : Tab.Item;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;
            PlayerInventory inv = gm.Player.Inventory;
            Root.schedule.Execute(() =>
            {
                InventoryEntry first = inv.BagItems.Count > 0 ? inv.BagItems[0] : null;
                if (first != null) { zone = Zone.Grid; cx = first.GridX; cy = first.GridY; }
                else { zone = Zone.Quick; slot = inv.SelectedIndex; }
                if (arg == "menu") OpenMenu(inv);
                if (arg == "examine" && Hovered(inv) != null) BeginExamine(Hovered(inv));
                if (arg == "move" && first != null) StartMove(Source.Bag, first, 0, false, Vector2.zero);
            }).ExecuteLater(100);
        }

        protected override void OnShow()
        {
            active = this;
            signature = null;
            menuOpen = false;
            menu.Show(false);
            moveFrom = Source.None;
            map.FollowPlayer();
            if (BagUI.Offered != null) { zone = Zone.Offer; tab = Tab.Item; }
            else if (zone == Zone.Offer) zone = Zone.Grid;
            Sfx.Play2D(Sfx.UiTick, 0.4f);
        }

        protected override void OnHide()
        {
            EndExamine();
            moveFrom = Source.None;
            menuOpen = false;
        }

        // =====================================================================
        // Every frame
        // =====================================================================

        public override void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;
            PlayerInventory inv = gm.Player.Inventory;

            for (int i = 0; i < 3; i++)
            {
                tabEls[i].Set("sel", (int)tab == i);
                tabEls[i].Set("disabled", i == 0 && !inv.HasTool(ItemKind.Tablet));
            }
            itemPage.Show(tab == Tab.Item);
            mapPage.Show(tab == Tab.Map);
            filesPage.Show(tab == Tab.Files);

            TickLeft(gm, inv);
            HandleKeys(gm, inv);
            if (!Visible) return;

            if (tab == Tab.Item) TickItems(gm, inv);
            else if (tab == Tab.Map) map.Tick(inv.HasTool(ItemKind.Tablet));
            else files.Tick();

            if (examining)
            {
                exYaw += Time.unscaledDeltaTime * 30f;
                ItemIcons.TickExamine(exYaw, exPitch);
            }
            Prompts(inv);
        }

        private void TickLeft(GameManager gm, PlayerInventory inv)
        {
            PlayerRefs p = gm.Player;
            objText.SetText(HudView.Objective(gm, p));
            float hp = p.Health.Current / Mathf.Max(1f, p.Health.Max);
            ecg.Health = hp;
            vitalsWord.SetText(Ecg.WordFor(hp));
            vitalsWord.Set("fit", hp > 0.6f);
            vitalsWord.Set("hurt", hp <= 0.6f && hp > 0.3f);
            vitalsWord.Set("critical", hp <= 0.3f);
            overweight.Show(inv.LoadRatio > PlayerInventory.FullLoad);
            bool aboard = gm.Ship != null && gm.Ship.Contains(p.transform.position);
            money.Show(aboard);
            if (aboard) money.SetText($"{gm.Credits:N0} {Names.Currency}   ·   {gm.Quota:N0} due on pay day");
            handsLine.Show(inv.HandsFull);
            if (inv.HandsFull) handsLine.SetText($"In both hands:  {inv.Hands.Item.displayName}");
        }

        private void SwitchTab(int dir)
        {
            SetTab((Tab)(((int)tab + dir + 3) % 3));
        }

        private void SetTab(Tab t)
        {
            if (t == tab) return;
            CancelMove();
            CloseMenu();
            EndExamine();
            tab = t;
            Ui.Tick();
        }

        // =====================================================================
        // ITEM tab: drawing
        // =====================================================================

        private void TickItems(GameManager gm, PlayerInventory inv)
        {
            string sig = Signature(inv);
            if (sig != signature)
            {
                signature = sig;
                RebuildGrid(inv);
            }
            // The cross sits at the screen centre (as in the reference), or further left if the grid would crowd it.
            {
                Rect page = Root.worldBound, g = gridWrap.worldBound;
                float centre = Mathf.Min(page.width / 2f, g.x - page.x - 284f);
                cross.Root.style.left = centre - 150f;
            }
            cross.Refresh(inv);
            for (int i = 0; i < 4; i++)
                cross.Slots[i].Root.Set("sel", zone == Zone.Quick && slot == i && moveFrom == Source.None);

            // Highlight the cursor.
            InventoryEntry under = zone == Zone.Grid ? inv.At(cx, cy) : null;
            foreach (ItemTile t in itemTiles) t.Root.Set("sel", zone == Zone.Grid && t.Entry == under && under != null);
            foreach (KeyValuePair<long, VisualElement> kv in cellEls)
            {
                int x = (int)(kv.Key >> 16), y = (int)(kv.Key & 0xFFFF);
                kv.Value.Set("sel", zone == Zone.Grid && under == null && x == cx && y == cy);
                kv.Value.RemoveFromClassList("drop-ok");
                kv.Value.RemoveFromClassList("drop-bad");
            }
            foreach (ItemTile t in itemTiles) t.Root.Set("faded", moving != null && t.Entry == moving && moveFrom == Source.Bag);

            // Offer tray.
            WorldItem offered = BagUI.Offered;
            offer.Show(offered != null);
            if (offered != null)
            {
                Vector2Int s = InventoryEntry.Shape(offered.Item);
                offerTile.Size(s.x * Cell + (s.x - 1) * 10f, s.y * Cell + (s.y - 1) * 10f);
                offerTile.Set(new InventoryEntry { Item = offered.Item, Count = offered.Count, Value = offered.Value });
                offerTile.Root.Set("sel", zone == Zone.Offer && moveFrom == Source.None);
                offerTile.Root.Set("faded", moveFrom == Source.Offer);
            }
            else if (zone == Zone.Offer) zone = Zone.Grid;

            TickGhost(inv);
            Details(inv);
            if (menuOpen) RefreshMenu();
        }

        private static string Signature(PlayerInventory inv)
        {
            var sb = new StringBuilder();
            sb.Append(inv.BagTierIndex).Append(inv.Bag.Height).Append('|');
            foreach (InventoryEntry e in inv.BagItems)
                sb.Append(e.Item.displayName).Append(e.Count).Append(',').Append(e.GridX).Append(',').Append(e.GridY).Append(e.Rotated ? 'r' : 'n')
                  .Append(Mathf.RoundToInt(e.Charge * 20f)).Append(';');
            return sb.ToString();
        }

        /// <summary>The grid's footprint: the bag you have, plus X cells for what the next bag adds.</summary>
        private void RebuildGrid(PlayerInventory inv)
        {
            gridW = inv.Bag.Width;
            gridH = inv.Bag.Height;
            int next = inv.BagTierIndex + 1;
            footW = gridW;
            footH = gridH;
            if (next <= Content.TopBagForSale)
            {
                footW = Mathf.Max(gridW, Content.Bags[next].Width);
                footH = Mathf.Max(gridH, Content.Bags[next].Height);
            }
            cellLayer.Clear();
            itemLayer.Clear();
            cellEls.Clear();
            itemTiles.Clear();
            gridWrap.style.width = footW * Step - 10f;
            gridWrap.style.height = footH * Step - 10f;
            details.style.left = StyleKeyword.Null;

            BagTier? nextBag = next < Content.Bags.Length ? Content.Bags[next] : (BagTier?)null;
            for (int y = 0; y < footH; y++)
            for (int x = 0; x < footW; x++)
            {
                bool open = x < gridW && y < gridH;
                bool upgrade = !open && nextBag.HasValue && x < nextBag.Value.Width && y < nextBag.Value.Height;
                if (!open && !upgrade) continue;
                var t = new ItemTile(cellLayer, Cell, Cell);
                t.At(x * Step, y * Step);
                t.Locked(!open);
                if (open) cellEls[((long)x << 16) | (long)y] = t.Root;
            }
            foreach (InventoryEntry e in inv.BagItems)
            {
                var t = new ItemTile(itemLayer, e.W * Cell + (e.W - 1) * 10f, e.H * Cell + (e.H - 1) * 10f);
                t.At(e.GridX * Step, e.GridY * Step);
                t.Set(e, false, e.Rotated);
                t.Root.AddToClassList("item");
                itemTiles.Add(t);
            }
            cx = Mathf.Clamp(cx, 0, gridW - 1);
            cy = Mathf.Clamp(cy, 0, gridH - 1);
        }

        /// <summary>Where the details sit: under the grid, at the reference's height (y ~ 690).</summary>
        private void Details(PlayerInventory inv)
        {
            Rect g = gridWrap.worldBound;
            Rect page = Root.worldBound;
            details.style.left = g.x - page.x - 10f;
            details.style.top = Mathf.Max(690f, g.yMax - page.y + 24f);

            InventoryEntry e = moving ?? Hovered(inv);
            details.Show(e != null);
            if (e == null) return;
            string name = ItemText.Name(e);
            detName.SetText(!e.IsWeapon && e.Count > 1 ? $"{name}  x{e.Count}" : name);
            detCat.SetText(ItemText.Category(e));
            detDesc.SetText(ItemText.Describe(e));
        }

        private InventoryEntry Hovered(PlayerInventory inv)
        {
            switch (zone)
            {
                case Zone.Grid: return inv.At(cx, cy);
                case Zone.Quick: return inv.Hotbar[slot];
                case Zone.Offer:
                    return BagUI.Offered != null ? new InventoryEntry { Item = BagUI.Offered.Item, Count = BagUI.Offered.Count, Value = BagUI.Offered.Value } : null;
            }
            return null;
        }

        // =====================================================================
        // Moving items
        // =====================================================================

        private void StartMove(Source from, InventoryEntry e, int fromSlot, bool byMouse, Vector2 grab)
        {
            if (e == null) return;
            moveFrom = from;
            moving = e;
            moveSlot = fromSlot;
            moveRotated = from == Source.Bag && e.Rotated;
            mouseDrag = byMouse;
            grabCell = grab;
            tx = from == Source.Bag ? e.GridX : cx;
            ty = from == Source.Bag ? e.GridY : cy;
            CloseMenu();
            Sfx.Play2D(Sfx.UiTick, 0.5f);
        }

        private void CancelMove()
        {
            if (moveFrom == Source.None) return;
            moveFrom = Source.None;
            moving = null;
            mouseDrag = false;
            ghost.Root.Show(false);
        }

        private void Turn()
        {
            if (moving == null || moving.IsWeapon) return;
            Vector2Int s = InventoryEntry.Shape(moving.Item);
            if (s.x == s.y) return;
            moveRotated = !moveRotated;
            grabCell = new Vector2(grabCell.y, grabCell.x);
            Sfx.Play2D(Sfx.UiTick, 0.6f);
        }

        private Vector2Int MoveShape()
        {
            if (moving == null || moving.IsWeapon) return Vector2Int.one;
            Vector2Int s = InventoryEntry.Shape(moving.Item);
            return moveRotated ? new Vector2Int(s.y, s.x) : s;
        }

        private bool TargetFits(PlayerInventory inv)
        {
            if (moving == null || moving.IsWeapon) return false;
            switch (moveFrom)
            {
                case Source.Bag: return inv.CanMove(moving, tx, ty, moveRotated);
                default: return inv.CanPlaceNew(moving.Item, tx, ty, moveRotated);
            }
        }

        /// <summary>The ghost: snaps to the grid (green where it fits) or sits on a quick slot.</summary>
        private void TickGhost(PlayerInventory inv)
        {
            if (moveFrom == Source.None || moving == null)
            {
                ghost.Root.Show(false);
                return;
            }
            Vector2Int s = MoveShape();
            ghost.Root.Show(true);
            ghost.Size(s.x * Cell + (s.x - 1) * 10f, s.y * Cell + (s.y - 1) * 10f);
            ghost.Set(moving, false, moveRotated);
            Rect page = Root.worldBound;

            int quickTarget = mouseDrag ? QuickAt(pointer) : zone == Zone.Quick ? slot : -1;
            if (mouseDrag)
            {
                Vector2 local = gridWrap.WorldToLocal(pointer);
                tx = Mathf.FloorToInt(local.x / Step - grabCell.x + 0.0001f);
                ty = Mathf.FloorToInt(local.y / Step - grabCell.y + 0.0001f);
                Vector2 at = pointer - new Vector2(page.x, page.y) - new Vector2(grabCell.x * Step + Cell * 0.5f, grabCell.y * Step + Cell * 0.5f);
                ghost.At(at.x, at.y);
            }
            else if (quickTarget >= 0)
            {
                Rect r = cross.Slots[quickTarget].Root.worldBound;
                ghost.Size(Cell, Cell);
                ghost.At(r.x - page.x, r.y - page.y);
            }
            else
            {
                Rect g = gridWrap.worldBound;
                ghost.At(g.x - page.x + tx * Step, g.y - page.y + ty * Step);
            }

            bool overGrid = quickTarget < 0 && (mouseDrag ? OverGrid(pointer, 0f) : zone == Zone.Grid);
            if (overGrid)
            {
                bool fits = TargetFits(inv);
                for (int i = tx; i < tx + s.x; i++)
                for (int j = ty; j < ty + s.y; j++)
                    if (cellEls.TryGetValue(((long)i << 16) | (long)j, out VisualElement c))
                        c.AddToClassList(fits ? "drop-ok" : "drop-bad");
            }
        }

        /// <summary>Puts the moving item down where the cursor (or pointer) is. Returns true if something happened.</summary>
        private void Place(PlayerInventory inv)
        {
            if (moving == null) { CancelMove(); return; }
            int quickTarget = mouseDrag ? QuickAt(pointer) : zone == Zone.Quick ? slot : -1;
            bool overGrid = quickTarget < 0 && (mouseDrag ? OverGrid(pointer, 0f) : zone == Zone.Grid);
            bool outside = mouseDrag && quickTarget < 0 && !OverGrid(pointer, 40f) && !OverOffer(pointer) && !OverCross(pointer);
            string reason = null;
            bool ok = false;

            if (quickTarget >= 0)
            {
                switch (moveFrom)
                {
                    case Source.Quick: inv.SwapSlots(moveSlot, quickTarget); ok = true; break;
                    case Source.Bag: ok = inv.MoveBagToSlot(moving, quickTarget, out reason); break;
                    case Source.Offer:
                        reason = "Put it in the bag first";
                        break;
                }
            }
            else if (overGrid)
            {
                switch (moveFrom)
                {
                    case Source.Bag: ok = inv.Move(moving, tx, ty, moveRotated); break;
                    case Source.Quick:
                        ok = inv.MoveSlotToBag(moveSlot, tx, ty, moveRotated, out reason);
                        break;
                    case Source.Offer:
                        if (BagUI.Offered != null && inv.CanPlaceNew(moving.Item, tx, ty, moveRotated))
                        {
                            ok = inv.TryPickupAt(BagUI.Offered, tx, ty, moveRotated);
                            if (ok) BagUI.ClearOffer();
                        }
                        break;
                }
                if (ok) { cx = tx; cy = ty; }
            }
            else if (outside)
            {
                // Dragged out of the bag: drop it on the ground.
                if (moveFrom == Source.Bag) { inv.DropBagEntry(moving); ok = true; }
                else if (moveFrom == Source.Quick) { inv.DropHotbarSlot(moveSlot); ok = !moving.IsWeapon; }
            }

            if (ok) Sfx.Play2D(Sfx.UiTick, 0.6f);
            else
            {
                Ui.Deny();
                if (reason != null) Hud.Toast(reason, 2f);
            }
            CancelMove();
            signature = null;
        }

        // =====================================================================
        // Pointer
        // =====================================================================

        private bool OverGrid(Vector2 p, float margin)
        {
            Rect g = gridWrap.worldBound;
            g.xMin -= margin; g.yMin -= margin; g.xMax += margin; g.yMax += margin;
            return g.Contains(p);
        }

        private bool OverCross(Vector2 p) => cross.Root.worldBound.Contains(p);
        private bool OverOffer(Vector2 p) => offer.resolvedStyle.display != DisplayStyle.None && offerTile.Root.worldBound.Contains(p);

        private int QuickAt(Vector2 p)
        {
            for (int i = 0; i < 4; i++)
                if (cross.Slots[i].Root.worldBound.Contains(p)) return i;
            return -1;
        }

        private bool CellAt(Vector2 p, out int x, out int y)
        {
            Vector2 local = gridWrap.WorldToLocal(p);
            x = Mathf.FloorToInt(local.x / Step);
            y = Mathf.FloorToInt(local.y / Step);
            return x >= 0 && y >= 0 && x < gridW && y < gridH && local.x - x * Step < Cell && local.y - y * Step < Cell;
        }

        private void OnPointerMove(PointerMoveEvent ev)
        {
            pointer = ev.position;
            if (tab != Tab.Item || examining) return;
            PlayerInventory inv = GameManager.Instance?.Player?.Inventory;
            if (inv == null) return;

            if (pressed && moveFrom == Source.None && (pointer - pressAt).magnitude > 6f && pressEntry != null)
            {
                Vector2 grab = Vector2.zero;
                if (pressSource == Source.Bag)
                {
                    Vector2 local = gridWrap.WorldToLocal(pressAt);
                    grab = new Vector2(Mathf.Floor(local.x / Step) - pressEntry.GridX, Mathf.Floor(local.y / Step) - pressEntry.GridY);
                }
                StartMove(pressSource, pressEntry, pressSlot, true, grab);
                pressed = false;
            }
            if (moveFrom != Source.None || menuOpen) return;

            // Hover moves the cursor.
            if (CellAt(pointer, out int x, out int y))
            {
                if (zone != Zone.Grid || x != cx || y != cy)
                {
                    InventoryEntry before = zone == Zone.Grid ? inv.At(cx, cy) : null;
                    zone = Zone.Grid; cx = x; cy = y;
                    if (inv.At(cx, cy) != before || before == null) Ui.Tick();
                }
            }
            else
            {
                int q = QuickAt(pointer);
                if (q >= 0 && (zone != Zone.Quick || q != slot)) { zone = Zone.Quick; slot = q; Ui.Tick(); }
                else if (OverOffer(pointer) && zone != Zone.Offer) { zone = Zone.Offer; Ui.Tick(); }
            }
        }

        private void OnPointerDown(PointerDownEvent ev)
        {
            pointer = ev.position;
            if (tab != Tab.Item || examining) return;
            PlayerInventory inv = GameManager.Instance?.Player?.Inventory;
            if (inv == null) return;

            if (ev.button == 1)
            {
                if (moveFrom != Source.None) Turn();
                else if (menuOpen) CloseMenu();
                return;
            }
            if (ev.button != 0) return;
            if (menuOpen)
            {
                if (!menu.worldBound.Contains(pointer)) CloseMenu();
                return; // menu rows handle their own clicks
            }
            if (moveFrom != Source.None && !mouseDrag)
            {
                Place(inv); // a keyboard move confirmed with a click
                return;
            }

            pressed = true;
            pressAt = pointer;
            pressEntry = null;
            if (CellAt(pointer, out int x, out int y))
            {
                pressSource = Source.Bag;
                pressEntry = inv.At(x, y);
                zone = Zone.Grid; cx = x; cy = y;
            }
            else if (QuickAt(pointer) is int q && q >= 0)
            {
                pressSource = Source.Quick;
                pressSlot = q;
                pressEntry = inv.Hotbar[q];
                zone = Zone.Quick; slot = q;
            }
            else if (OverOffer(pointer) && BagUI.Offered != null)
            {
                pressSource = Source.Offer;
                pressEntry = new InventoryEntry { Item = BagUI.Offered.Item, Count = BagUI.Offered.Count, Value = BagUI.Offered.Value };
                zone = Zone.Offer;
            }
            else pressed = false;
        }

        private void OnPointerUp(PointerUpEvent ev)
        {
            pointer = ev.position;
            if (ev.button != 0) return;
            PlayerInventory inv = GameManager.Instance?.Player?.Inventory;
            if (inv == null) return;
            if (moveFrom != Source.None && mouseDrag)
            {
                Place(inv);
                pressed = false;
                return;
            }
            if (pressed && pressEntry != null && (pointer - pressAt).magnitude <= 6f) OpenMenu(inv); // a click
            pressed = false;
        }

        // =====================================================================
        // Keyboard
        // =====================================================================

        private void HandleKeys(GameManager gm, PlayerInventory inv)
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (examining)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) exYaw -= Time.unscaledDeltaTime * 140f;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) exYaw += Time.unscaledDeltaTime * 140f;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) exPitch = Mathf.Clamp(exPitch - Time.unscaledDeltaTime * 90f, -80f, 80f);
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) exPitch = Mathf.Clamp(exPitch + Time.unscaledDeltaTime * 90f, -80f, 80f);
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) EndExamine();
                return;
            }

            if (moveFrom == Source.None && !menuOpen)
            {
                if (kb.qKey.wasPressedThisFrame) { SwitchTab(-1); return; }
                if (kb.eKey.wasPressedThisFrame) { SwitchTab(1); return; }
            }
            if (tab == Tab.Map) { map.HandleKeys(kb); return; }
            if (tab == Tab.Files) { files.HandleKeys(kb); return; }

            Vector2Int dir = Vector2Int.zero;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) dir = Vector2Int.left;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) dir = Vector2Int.right;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) dir = Vector2Int.down;  // screen up
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) dir = Vector2Int.up;  // screen down
            bool confirm = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;

            if (menuOpen)
            {
                if (dir.y != 0)
                {
                    menuIndex = (menuIndex + dir.y + menuItems.Count) % menuItems.Count;
                    Ui.Tick();
                }
                if (confirm) ActivateMenu(menuIndex);
                return;
            }

            if (dir != Vector2Int.zero) Navigate(inv, dir);

            if (moveFrom != Source.None)
            {
                if (Keys.Down(GameKey.Reload)) Turn();
                if (confirm || kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) Place(inv);
                return;
            }

            InventoryEntry here = Hovered(inv);
            if (confirm && here != null) OpenMenu(inv);
            if ((kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) && here != null)
            {
                if (zone == Zone.Grid) StartMove(Source.Bag, here, 0, false, new Vector2(cx - here.GridX, cy - here.GridY));
                else if (zone == Zone.Quick) StartMove(Source.Quick, here, slot, false, Vector2.zero);
                else if (zone == Zone.Offer) StartMove(Source.Offer, here, 0, false, Vector2.zero);
            }
            // 1-4: put the hovered tool in that quick slot.
            for (int i = 0; i < 4; i++)
                if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame && zone == Zone.Grid && here != null)
                {
                    if (inv.MoveBagToSlot(here, i, out string reason)) Ui.Confirm();
                    else { Ui.Deny(); if (reason != null) Hud.Toast(reason, 2f); }
                }
            if (Keys.Down(GameKey.Drop) && here != null) DropHere(inv);
            if (kb.xKey.wasPressedThisFrame)
            {
                if (inv.AutoArrange()) Ui.Confirm();
                else Hud.Toast("It won't all fit any tighter.", 2f);
            }
        }

        private void Navigate(PlayerInventory inv, Vector2Int d)
        {
            Ui.Tick();
            switch (zone)
            {
                case Zone.Grid:
                {
                    int nx = cx + d.x, ny = cy + d.y;
                    // Skip over the rest of a big item.
                    InventoryEntry cur = moveFrom == Source.None ? inv.At(cx, cy) : null;
                    while (cur != null && nx >= 0 && ny >= 0 && nx < gridW && ny < gridH && inv.At(nx, ny) == cur) { nx += d.x; ny += d.y; }
                    if (nx < 0) { zone = Zone.Quick; slot = 2; return; }
                    cx = Mathf.Clamp(nx, 0, gridW - 1);
                    cy = Mathf.Clamp(ny, 0, gridH - 1);
                    if (moveFrom != Source.None) { tx = cx - Mathf.RoundToInt(grabCell.x); ty = cy - Mathf.RoundToInt(grabCell.y); }
                    break;
                }
                case Zone.Quick:
                    if (d.y < 0) slot = 0;
                    else if (d.y > 0) { if (slot == 3 && BagUI.Offered != null) zone = Zone.Offer; else slot = 3; }
                    else if (d.x < 0) slot = 1;
                    else if (d.x > 0)
                    {
                        if (slot == 2) { zone = Zone.Grid; cx = 0; cy = Mathf.Clamp(cy, 0, gridH - 1); if (moveFrom != Source.None) { tx = cx; ty = cy; } }
                        else slot = 2;
                    }
                    break;
                case Zone.Offer:
                    if (d.y < 0) { zone = Zone.Quick; slot = 3; }
                    else if (d.x > 0) { zone = Zone.Grid; cx = 0; }
                    break;
            }
        }

        private void DropHere(PlayerInventory inv)
        {
            if (zone == Zone.Grid) inv.DropBagEntry(inv.At(cx, cy));
            else if (zone == Zone.Quick) inv.DropHotbarSlot(slot);
            signature = null;
        }

        // =====================================================================
        // Item menu: Use / Examine / Equip / Drop
        // =====================================================================

        private void OpenMenu(PlayerInventory inv)
        {
            InventoryEntry e = Hovered(inv);
            if (e == null) return;
            menuItems.Clear();
            PlayerRefs p = GameManager.Instance.Player;
            bool isOffer = zone == Zone.Offer;
            bool usable = !e.IsWeapon && (e.Item.kind == ItemKind.Medkit || e.Item.kind == ItemKind.Tablet);
            if (isOffer)
            {
                menuItems.Add(new MenuItem { Label = "Take", Desc = "Put it in the bag, wherever it fits.", Enabled = true, Act = () =>
                {
                    WorldItem w = BagUI.Offered;
                    if (w != null && inv.TryPickup(w)) BagUI.ClearOffer();
                    signature = null;
                } });
                menuItems.Add(new MenuItem { Label = "Examine", Desc = "Examine item.", Enabled = true, Act = () => BeginExamine(e) });
            }
            else
            {
                menuItems.Add(new MenuItem
                {
                    Label = "Use", Desc = "Use item.", Enabled = usable, Act = () =>
                    {
                        if (e.Item.kind == ItemKind.Medkit) p.Weapons.QuickHeal();
                        else if (e.Item.kind == ItemKind.Tablet) SetTab(Tab.Map);
                    }
                });
                menuItems.Add(new MenuItem { Label = "Examine", Desc = "Examine item.", Enabled = true, Act = () => BeginExamine(e) });
                bool equipable = zone == Zone.Quick || PlayerInventory.IsTool(e.Item);
                int qs = slot;
                menuItems.Add(new MenuItem
                {
                    Label = "Equip", Desc = zone == Zone.Quick ? "Take it in your hands." : "Put it in a free quick slot.", Enabled = equipable && !inv.HandsFull,
                    Act = () =>
                    {
                        if (zone == Zone.Quick) { inv.Select(qs); Ui.Confirm(); return; }
                        int free = -1;
                        for (int i = 0; i < inv.Hotbar.Count; i++) if (inv.Hotbar[i] == null) { free = i; break; }
                        if (free < 0) { Ui.Deny(); Hud.Toast("Your quick slots are full. Move something out first.", 2.5f); return; }
                        if (inv.MoveBagToSlot(e, free, out string reason)) Ui.Confirm();
                        else { Ui.Deny(); if (reason != null) Hud.Toast(reason, 2f); }
                        signature = null;
                    }
                });
                menuItems.Add(new MenuItem { Label = "Drop", Desc = "Discard item.", Enabled = !e.IsWeapon, Act = () => DropHere(inv) });
            }
            menuIndex = 0;
            while (menuIndex < menuItems.Count - 1 && !menuItems[menuIndex].Enabled) menuIndex++;
            menuOpen = true;
            BuildMenu();
            PlaceMenu();
            Ui.Confirm();
        }

        private void BuildMenu()
        {
            menu.Clear();
            for (int i = 0; i < menuItems.Count; i++)
            {
                int k = i;
                VisualElement row = Ui.El(menu, "im-row");
                var icon = new MenuIcon(menuItems[i].Label);
                icon.AddToClassList("im-icon");
                row.Add(icon);
                Ui.Text(row, menuItems[i].Label, "im-label");
                row.Clickable(() => { if (menuIndex != k) { menuIndex = k; Ui.Tick(); } }, () => ActivateMenu(k));
            }
            menu.Show(true);
            RefreshMenu();
        }

        private void RefreshMenu()
        {
            for (int i = 0; i < menu.childCount && i < menuItems.Count; i++)
            {
                menu[i].Set("sel", i == menuIndex);
                menu[i].Set("disabled", !menuItems[i].Enabled);
            }
        }

        private void PlaceMenu()
        {
            Rect page = Root.worldBound;
            Rect anchor;
            if (zone == Zone.Grid)
            {
                Rect g = gridWrap.worldBound;
                PlayerInventory inv = GameManager.Instance.Player.Inventory;
                InventoryEntry e = inv.At(cx, cy);
                int ex = e != null ? e.GridX + e.W : cx + 1, ey = e != null ? e.GridY : cy;
                anchor = new Rect(g.x + ex * Step - 10f, g.y + ey * Step, 0f, 0f);
            }
            else if (zone == Zone.Quick) anchor = cross.Slots[slot].Root.worldBound;
            else anchor = offerTile.Root.worldBound;
            float left = (zone == Zone.Grid ? anchor.x : anchor.xMax) + 6f - page.x;
            float top = anchor.y - page.y;
            if (left + 282f > page.width - 20f) left = page.width - 302f;
            menu.style.left = left;
            menu.style.top = top;
        }

        private void ActivateMenu(int i)
        {
            if (i < 0 || i >= menuItems.Count) return;
            if (!menuItems[i].Enabled) { Ui.Deny(); return; }
            Action act = menuItems[i].Act;
            CloseMenu();
            act?.Invoke();
        }

        private void CloseMenu()
        {
            menuOpen = false;
            menu.Show(false);
        }

        private void BeginExamine(InventoryEntry e)
        {
            RenderTexture rt = ItemIcons.BeginExamine(e);
            examineView.style.backgroundImage = Background.FromRenderTexture(rt);
            exName.SetText(ItemText.Name(e));
            int sold = e.IsWeapon ? -1 : ItemText.LastSold(e.Item);
            exNote.SetText(sold > 0 ? $"Last sold for {sold}" : "");
            exYaw = 20f;
            exPitch = 10f;
            examining = true;
            examine.Show(true);
            Ui.Confirm();
        }

        private void EndExamine()
        {
            if (!examining) return;
            examining = false;
            examine.Show(false);
            ItemIcons.EndExamine();
        }

        // =====================================================================
        // Prompts and the description line
        // =====================================================================

        private void Prompts(PlayerInventory inv)
        {
            string close = "Esc";
            if (examining)
            {
                Ui.SetPrompts(prompts, ("WASD", "Turn"), ("Space", "Back"));
                desc.SetText("Examine item.");
                return;
            }
            if (tab == Tab.Map)
            {
                Ui.SetPrompts(prompts, ("Q/E", "Change Tab"), ("W/S", "Change Floor"), ("A/D", "Change Area"), (close, "Close"));
                desc.SetText(map.Description);
                return;
            }
            if (tab == Tab.Files)
            {
                Ui.SetPrompts(prompts, ("Q/E", "Change Tab"), ("W/S", "Select"), (close, "Close"));
                desc.SetText(files.Description);
                return;
            }
            if (menuOpen)
            {
                Ui.SetPrompts(prompts, ("Space", "Confirm"), (close, "Cancel"));
                desc.SetText(menuIndex < menuItems.Count ? menuItems[menuIndex].Desc : "");
                return;
            }
            if (moveFrom != Source.None)
            {
                Ui.SetPrompts(prompts, ("Space", "Place"), (Keys.Label(GameKey.Reload), "Turn"), (close, "Cancel"));
                desc.SetText(mouseDrag ? "Drop it on a cell or a quick slot. Outside the bag drops it on the ground." : "Choose where to put it.");
                return;
            }
            Ui.SetPrompts(prompts, ("Shift", "Move"), ("Space", "Confirm"), (Keys.Label(GameKey.Reload), "Turn"), ("X", "Sort"), (close, "Close"));
            InventoryEntry e = Hovered(inv);
            if (zone == Zone.Offer) desc.SetText("No room for it. Make space, then move it in.");
            else if (e == null && zone == Zone.Quick) desc.SetText($"Quick slot {slot + 1}. Tools work from here.");
            else if (e == null && inv.BagItems.Count == 0) desc.SetText("Empty. Hold E on a carcass to harvest it.");
            else desc.SetText("");
        }

        /// <summary>Small line icons for the item menu (Use / Examine / Equip / Drop), painted.</summary>
        private class MenuIcon : VisualElement
        {
            private readonly string kind;

            public MenuIcon(string kind)
            {
                this.kind = kind;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext mgc)
            {
                Painter2D p = mgc.painter2D;
                p.strokeColor = new Color(0.9f, 0.886f, 0.847f, 0.8f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                switch (kind)
                {
                    case "Use": // a hand pointing
                        p.MoveTo(new Vector2(4, 16)); p.LineTo(new Vector2(14, 6)); p.LineTo(new Vector2(24, 6)); p.LineTo(new Vector2(24, 12));
                        p.LineTo(new Vector2(16, 12)); p.LineTo(new Vector2(10, 22)); p.ClosePath();
                        break;
                    case "Examine": // a magnifier
                        p.Arc(new Vector2(12, 12), 7f, 0f, 360f);
                        p.MoveTo(new Vector2(17, 17)); p.LineTo(new Vector2(25, 25));
                        break;
                    case "Equip": // a corner "E" tag
                        p.MoveTo(new Vector2(4, 4)); p.LineTo(new Vector2(24, 4)); p.LineTo(new Vector2(4, 24)); p.ClosePath();
                        break;
                    case "Drop": // a bin
                        p.MoveTo(new Vector2(5, 7)); p.LineTo(new Vector2(23, 7));
                        p.MoveTo(new Vector2(8, 7)); p.LineTo(new Vector2(9, 24)); p.LineTo(new Vector2(19, 24)); p.LineTo(new Vector2(20, 7));
                        p.MoveTo(new Vector2(12, 11)); p.LineTo(new Vector2(12, 21)); p.MoveTo(new Vector2(16, 11)); p.LineTo(new Vector2(16, 21));
                        break;
                    default: // take: a box with an arrow in
                        p.MoveTo(new Vector2(4, 12)); p.LineTo(new Vector2(4, 24)); p.LineTo(new Vector2(24, 24)); p.LineTo(new Vector2(24, 12));
                        p.MoveTo(new Vector2(14, 2)); p.LineTo(new Vector2(14, 18)); p.MoveTo(new Vector2(9, 13)); p.LineTo(new Vector2(14, 18)); p.LineTo(new Vector2(19, 13));
                        break;
                }
                p.Stroke();
            }
        }
    }
}
