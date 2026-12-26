using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// The vat's mix panel (T9): the organs in the ship stock on the left (pick two or three), the recipes found so far on
    /// the right, and Mix. Up/Down and Space (or the mouse) pick, Enter mixes, Esc, E or Tab close. No values are shown.
    /// </summary>
    public class VatScreen : UiScreen
    {
        public override bool DimsGame => true;
        private const int Rows = 10;

        private VisualElement list, book, prompts;
        private Label mix, desc;
        private readonly List<OrganInstance> organs = new List<OrganInstance>();
        private readonly List<OrganInstance> picked = new List<OrganInstance>();
        private int cursor, first;
        private string sig;

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, true);
            Ui.PageHeader(root, "THE VAT", Close);
            list = Ui.El(root, "vt-list");
            book = Ui.El(root, "vt-book");
            mix = Ui.Text(root, "MIX", "vt-mix");
            mix.Clickable(() => { }, Mix);
            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        protected override void OnShow()
        {
            sig = null;
            cursor = first = 0;
            picked.Clear();
        }

        private static void Close() => UIState.VatOpen = false;

        private void Toggle(int i)
        {
            if (i < 0 || i >= organs.Count) return;
            cursor = i;
            OrganInstance o = organs[i];
            if (!picked.Remove(o))
            {
                picked.Add(o);
                // Four only fit when one of them is a legendary.
                if (picked.Count > 4 || (picked.Count == 4 && !Recipes.CountAllowed(picked))) { picked.Remove(o); Ui.Deny(); return; }
            }
            Ui.Tick();
            sig = null;
        }

        private void Mix()
        {
            if (Vat.Instance != null && Vat.Instance.TryMix(new List<OrganInstance>(picked)))
            {
                Ui.Confirm();
                picked.Clear();
                Close();
            }
            else Ui.Deny();
        }

        public override void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || !gm.Player.Health.IsAlive) { Close(); return; }
            Keyboard kb = Keyboard.current;
            if (kb != null && Time.frameCount != Vat.OpenedFrame)
            {
                if (Keys.Down(GameKey.Bag) || Keys.Down(GameKey.Interact)) { Close(); return; }
                int n = organs.Count;
                if (n > 0)
                {
                    if (kb.upArrowKey.wasPressedThisFrame) { cursor = (cursor - 1 + n) % n; sig = null; Ui.Tick(); }
                    if (kb.downArrowKey.wasPressedThisFrame) { cursor = (cursor + 1) % n; sig = null; Ui.Tick(); }
                    if (kb.spaceKey.wasPressedThisFrame) Toggle(cursor);
                }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Mix();
            }

            string s = ShipStock.Version + "|" + Recipes.Mask;
            if (s != sig) { sig = s; Rebuild(); }
            bool can = Vat.Instance != null && !Vat.Instance.Busy && Recipes.CountAllowed(picked);
            mix.Set("cant", !can);
        }

        private void Rebuild()
        {
            organs.Clear();
            foreach (OrganInstance o in ShipStock.Items) if (Recipes.Mixable(o)) organs.Add(o);
            picked.RemoveAll(o => !organs.Contains(o));
            cursor = Mathf.Clamp(cursor, 0, Mathf.Max(0, organs.Count - 1));
            first = Mathf.Clamp(first, Mathf.Max(0, cursor - Rows + 1), cursor);

            list.Clear();
            Ui.Text(list, $"SHIP STOCK   ·   {picked.Count} PICKED", "vt-head");
            for (int i = first; i < organs.Count && i < first + Rows; i++)
            {
                int k = i;
                OrganInstance o = organs[i];
                VisualElement row = Ui.El(list, "vt-row");
                row.Set("sel", i == cursor);
                row.Set("picked", picked.Contains(o));
                VisualElement dot = Ui.El(row, "vt-dot");
                dot.style.backgroundColor = o.Def.Colour;
                Ui.Text(row, o.Def.DisplayName, "vt-name");
                if (Recipes.IsRuined(o)) Ui.Text(row, "RUINED", "vt-tag");
                Ui.Text(row, o.Def.Rarity.ToString().ToUpperInvariant(), "vt-tag");
                row.Clickable(() => { }, () => Toggle(k));
            }
            if (organs.Count == 0) Ui.Text(list, "Nothing to mix.", "vt-name");

            book.Clear();
            Ui.Text(book, "RECIPES", "vt-head");
            int hidden = 0;
            foreach (Recipe r in (Recipe[])System.Enum.GetValues(typeof(Recipe)))
            {
                if (!Recipes.Known(r)) { hidden++; continue; }
                Ui.Text(book, Recipes.Name(r), "vt-recipe");
                Ui.Text(book, Recipes.Note(r), "vt-note");
            }
            if (hidden > 0) Ui.Text(book, hidden == 1 ? "One more to find." : $"{hidden} still to find.", "vt-note");

            desc.SetText($"{Names.Mascot} says: Put in two or three and see what the family gets!");
            Ui.SetPrompts(prompts, ("↑/↓", "Select"), ("Space", "Pick"), ("Enter", "Mix"), ("Esc", "Close"));
        }

        /// <summary>Tests and screenshots: picks the first organs.</summary>
        public void TestPick(int count)
        {
            picked.Clear();
            for (int i = 0; i < organs.Count && i < count; i++) Toggle(i);
        }
    }
}
