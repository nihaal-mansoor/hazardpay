using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// Requisitions, the store terminal (docs/DESIGN-V2.md 13.8): categories on the left (Weapons / Tools / Bags / Ship),
    /// rows with name and price on the right, Mr. Wick's one-line description at the bottom, Enter buys. No stat bars:
    /// you learn a gun by firing it. New items get a NEW tag the first time.
    /// Arrow keys and the mouse choose (W/A/S/D walks away, which closes it, as before).
    /// </summary>
    public class StoreScreen : UiScreen
    {
        public override bool DimsGame => true;

        private static readonly string[] CatNames = { "Weapons", "Tools", "Bags", "Ship" };

        private static int CategoryOf(ShopKind k) => k switch
        {
            ShopKind.Pistol or ShopKind.Rounds or ShopKind.Crossbow or ShopKind.Bolts or ShopKind.Smg or ShopKind.Suppressor or ShopKind.Sniper or ShopKind.Rifle or ShopKind.RifleRounds => 0,
            ShopKind.Bag or ShopKind.Armor or ShopKind.Waders or ShopKind.QuietBoots or ShopKind.GasMask => 2,
            ShopKind.Floodlights or ShopKind.Licence or ShopKind.BedRails or ShopKind.Winch => 3,
            _ => 1
        };

        private MenuList cats;
        private VisualElement table, prompts;
        private Label desc, money, note;
        private readonly List<ShopKind> shown = new List<ShopKind>();
        private readonly List<VisualElement> rowEls = new List<VisualElement>();
        private readonly HashSet<ShopKind> fresh = new HashSet<ShopKind>();
        private int row;
        private bool inRows;
        private string sig;
        /// <summary>Room for the rows, above the messages and the note line. A long list gets tighter rows, not a longer page.</summary>
        private const float RowsHeight = 574f, RowHeight = 56f;

        /// <summary>Screenshots: turn to this category (of those shown).</summary>
        public void Test(int category) { cats.Index = category; row = 0; sig = null; }

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, true);
            Ui.PageHeader(root, Names.Store.ToUpper(), () => TerminalUI.Instance?.Close());
            Ui.Text(root, $"{Names.Mascot} says: Every credit you spend is a credit you didn't send home!", "store-greet");
            money = Ui.Text(root, "", "store-money");
            cats = new MenuList(root);
            cats.Root.style.top = 250f;
            cats.OnChanged = () => { inRows = false; row = 0; };
            VisualElement body = Ui.El(root, "page-body");
            body.style.top = 250f;
            VisualElement th = Ui.El(body, "th");
            Cell(th, "ITEM", 0f, "th-cell").style.flexGrow = 1f;
            Cell(th, "TYPE", 230f, "th-cell");
            var priceHead = Cell(th, "PRICE", 130f, "th-cell");
            priceHead.style.unityTextAlign = TextAnchor.LowerRight;
            table = Ui.El(body);
            note = Ui.Text(root, "", "grey");
            note.style.position = Position.Absolute;
            note.style.left = 650f;
            note.style.bottom = 140f;
            note.style.fontSize = 21f;
            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        private static Label Cell(VisualElement r, string text, float width, params string[] cls)
        {
            Label l = Ui.Text(r, text, cls);
            l.style.width = width;
            if (width > 0f) l.style.flexShrink = 0f;
            else l.style.width = StyleKeyword.Auto;
            return l;
        }

        protected override void OnShow()
        {
            sig = null;
            inRows = true;
            cats.Focused = false;
            row = 0;
            // Items a deed opened since the last visit get a "New · unlocked by ..." tag (once).
            fresh.Clear();
            foreach (ShopKind k in Shop.RackOrder)
                if (Deeds.IsNew(k)) fresh.Add(k);
        }

        protected override void OnHide()
        {
            foreach (ShopKind k in fresh) Deeds.MarkSeen(k);
        }

        public override void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;
            PlayerInventory inv = gm.Player.Inventory;
            ShopKind[] rack = Shop.RackOrder;

            // Categories that have something open.
            string catSig = "";
            var open = new List<int>();
            for (int c = 0; c < CatNames.Length; c++)
                foreach (ShopKind k in rack)
                    if (CategoryOf(k) == c) { open.Add(c); catSig += c; break; }
            if (cats.Root.userData as string != catSig)
            {
                cats.Root.userData = catSig;
                var entries = new List<MenuList.Entry>();
                foreach (int c in open) entries.Add(new MenuList.Entry(CatNames[c], "", () => { inRows = true; cats.Focused = false; }));
                cats.Set(entries.ToArray());
            }
            int cat = open.Count > 0 ? open[Mathf.Clamp(cats.Index, 0, open.Count - 1)] : 0;

            shown.Clear();
            foreach (ShopKind k in rack) if (CategoryOf(k) == cat) shown.Add(k);
            row = Mathf.Clamp(row, 0, Mathf.Max(0, shown.Count - 1));

            // Rows (rebuilt when anything shown changes: price, owned...).
            string s = cat + "|";
            foreach (ShopKind k in shown)
            {
                ShopOffer o = Shop.Get(k, gm, inv);
                s += $"{k}:{o.Name}:{o.Price}:{o.Blocked}:{Shop.CanBuy(k, gm, inv, out _)};";
            }
            if (s != sig)
            {
                sig = s;
                table.Clear();
                rowEls.Clear();
                for (int i = 0; i < shown.Count; i++)
                {
                    int k = i;
                    ShopKind kind = shown[i];
                    ShopOffer o = Shop.Get(kind, gm, inv);
                    bool can = Shop.CanBuy(kind, gm, inv, out _);
                    VisualElement tr = Ui.El(table, "tr", "short");
                    tr.style.height = Mathf.Min(RowHeight, RowsHeight / shown.Count);
                    VisualElement nameCell = Ui.El(tr, "row-dir");
                    nameCell.style.flexGrow = 1f;
                    nameCell.style.flexShrink = 1f;
                    nameCell.style.overflow = Overflow.Hidden;
                    nameCell.style.alignItems = Align.Center;
                    Ui.Text(nameCell, o.Name, "td", o.Blocked != null ? "off" : "");
                    if (fresh.Contains(kind)) Ui.Text(nameCell, "NEW", "tag-new");
                    Cell(tr, o.Type, 230f, "td");
                    Label price = Cell(tr, o.Blocked ?? o.Price.ToString("N0"), 130f, "price");
                    price.Set("cant", !can);
                    tr.Clickable(() => { if (row != k || !inRows) { row = k; inRows = true; cats.Focused = false; Ui.Tick(); } }, () => { row = k; Buy(); });
                    rowEls.Add(tr);
                }
            }
            for (int i = 0; i < rowEls.Count; i++) rowEls[i].Set("sel", inRows && i == row);

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (inRows)
                {
                    if (kb.upArrowKey.wasPressedThisFrame && shown.Count > 0) { row = (row - 1 + shown.Count) % shown.Count; Ui.Tick(); }
                    if (kb.downArrowKey.wasPressedThisFrame && shown.Count > 0) { row = (row + 1) % shown.Count; Ui.Tick(); }
                    if (kb.leftArrowKey.wasPressedThisFrame) { inRows = false; cats.Focused = true; Ui.Tick(); }
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Buy();
                }
                else
                {
                    if (kb.upArrowKey.wasPressedThisFrame && cats.Count > 0) { cats.Index = (cats.Index - 1 + cats.Count) % cats.Count; row = 0; sig = null; Ui.Tick(); }
                    if (kb.downArrowKey.wasPressedThisFrame && cats.Count > 0) { cats.Index = (cats.Index + 1) % cats.Count; row = 0; sig = null; Ui.Tick(); }
                    if (kb.rightArrowKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) { inRows = true; cats.Focused = false; Ui.Tick(); }
                }
            }
            cats.Refresh();

            money.SetText($"{gm.Credits:N0} {Names.Currency}   ·   {gm.Quota:N0} due on pay day");
            if (shown.Count > 0 && inRows)
            {
                ShopOffer o = Shop.Get(shown[row], gm, inv);
                bool can = Shop.CanBuy(shown[row], gm, inv, out string reason);
                desc.SetText(o.Description);
                note.SetText(fresh.Contains(shown[row]) ? Deeds.NewTag(shown[row]) : o.Blocked != null ? o.Blocked : can ? "Pay day takes the quota out of what you have left." : reason);
                note.Set("amber", !can && o.Blocked == null);
            }
            else
            {
                desc.SetText($"{Names.Mascot} says: Every credit you spend is a credit you didn't send home!");
                note.SetText("");
            }
            Ui.SetPrompts(prompts, ("↑/↓", "Select"), ("Enter", "Buy"), ("Esc", "Close"));
        }

        private void Buy()
        {
            if (row < 0 || row >= shown.Count) return;
            TerminalUI.Buy(shown[row]);
            sig = null;
        }
    }

    /// <summary>The shift report after each launch: a header and rows, ticking in, with Mr. Wick's sign-off.</summary>
    public class ReportScreen : UiScreen
    {
        public override bool DimsGame => true;
        private Label header, day, desc;
        private VisualElement table, prompts;
        private readonly List<VisualElement> rowEls = new List<VisualElement>();
        private float builtAt = -1f;

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, true);
            header = Ui.PageHeader(root, "SHIFT REPORT", DaySummary.Dismiss);
            day = Ui.Text(root, "", "li", "sel");
            day.style.position = Position.Absolute;
            day.style.left = 200f;
            day.style.top = 207f;
            VisualElement body = Ui.El(root, "page-body");
            table = Ui.El(body);
            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        protected override void OnShow()
        {
            table.Clear();
            rowEls.Clear();
            header.SetText(DaySummary.Title);
            day.SetText($"Day {DaySummary.Day}");
            foreach (DaySummary.Line l in DaySummary.Lines)
            {
                VisualElement tr = Ui.El(table, "tr", "short");
                Label a = Ui.Text(tr, l.Label, "td");
                a.style.width = 360f;
                Label b = Ui.Text(tr, l.Value, "td", "hi");
                b.style.flexGrow = 1f;
                if (!string.IsNullOrEmpty(l.Tone)) b.AddToClassList(l.Tone);
                tr.style.opacity = 0f;
                rowEls.Add(tr);
            }
            builtAt = Time.unscaledTime;
            desc.SetText(DaySummary.SignOff);
        }

        public override void Tick()
        {
            if (header.text != DaySummary.Title) OnShow(); // it became the planet's report while on screen
            float age = Time.unscaledTime - builtAt;
            for (int i = 0; i < rowEls.Count; i++) rowEls[i].style.opacity = Mathf.Clamp01((age - 0.25f - i * 0.14f) / 0.2f); // rows tick in
            Ui.SetPrompts(prompts, ("Space", "Continue"));
        }
    }

    /// <summary>Game over and contract complete: the same table language, with Mr. Wick's last word.</summary>
    public class EndScreen : UiScreen
    {
        public override bool DimsGame => true;
        private Label title, desc, cause;
        private MenuList list;
        private VisualElement table, prompts;
        private bool victory;
        private float shownAt;

        protected override void Build(VisualElement root)
        {
            Ui.Scrim(root, true);
            title = Ui.PageHeader(root, "", null);
            list = new MenuList(root);
            cause = Ui.Text(root, "", "grey");
            cause.style.position = Position.Absolute;
            cause.style.left = 200f;
            cause.style.top = 430f;
            cause.style.width = 380f;
            cause.style.whiteSpace = WhiteSpace.Normal;
            cause.style.fontSize = 22f;
            VisualElement body = Ui.El(root, "page-body");
            table = Ui.El(body);
            desc = Ui.DescBand(root);
            prompts = Ui.Prompts(root);
        }

        protected override void OnShow()
        {
            GameManager gm = GameManager.Instance;
            victory = gm.State == RunState.Victory;
            shownAt = Time.unscaledTime;
            title.SetText(victory ? "CONTRACT COMPLETE" : "TERMINATED");
            var entries = new List<MenuList.Entry>();
            if (victory) entries.Add(new MenuList.Entry("Keep Playing", "Stay on Dross: farm XP, or just enjoy the view.", () => gm.ContinueAfterVictory()));
            entries.Add(new MenuList.Entry("New Contract", "Start over: a new contract, back to day 1.", () => gm.Restart(true)));
            if (!Networking.Net.IsOnline) entries.Add(new MenuList.Entry("Main Menu", "Back to the title screen.", () => gm.Restart()));
            entries.Add(new MenuList.Entry("Quit to Desktop", "See you next shift.", MainMenuScreen.Quit));
            list.Index = 0;
            list.Set(entries.ToArray());
            cause.SetText(victory ? $"Every boss on {Names.Planet1} is down. {Names.Planet2} isn't open for hunting yet: keep playing here, or start over." : gm.GameOverReason);

            table.Clear();
            Progression.GetLevel(gm.Balance, out int level, out int into, out int next);
            (string, string)[] rows =
            {
                ("Planet", Names.Planet1),
                ("Days survived", gm.DaysSurvived.ToString()),
                ("Pay periods met", (gm.Cycle - 1).ToString()),
                ("Creatures killed", gm.Kills.ToString()),
                ("Credits earned", gm.TotalEarned.ToString("N0")),
                ("XP earned", gm.XpThisRun.ToString("N0")),
                ("Rank", $"{Progression.Rank(level)}  ·  Lv {level}  ({into} / {next} XP)"),
            };
            foreach ((string a, string b) in rows)
            {
                VisualElement tr = Ui.El(table, "tr", "short");
                Ui.Text(tr, a, "td").style.width = 360f;
                Ui.Text(tr, b, "td", "hi");
            }
            desc.SetText(victory
                ? $"{Names.Mascot}: Coordinates received! Head Office looks forward to your continued growth."
                : $"{Names.Mascot}: Your contract has been concluded. Please leave your badge at the door. Thank you for your service!");
        }

        public override void Tick()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && Time.unscaledTime - shownAt > 0.6f) list.HandleKeys(kb);
            list.Refresh();
            Ui.SetPrompts(prompts, ("Enter", "Confirm"));
        }
    }
}
