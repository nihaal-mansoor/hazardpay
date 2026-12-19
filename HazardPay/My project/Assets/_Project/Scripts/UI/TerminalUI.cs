using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The store (Requisitions), on the ship's terminal. One page: the list on the left, details and stats on the right.
    /// E opens it; one click (or the item's number key) buys; walking, E, Tab or Esc closes it.
    /// Weapons from later planets are listed but locked, so the ladder is visible from day one.
    /// </summary>
    public class TerminalUI : MonoBehaviour
    {
        public static TerminalUI Instance { get; private set; }

        /// <summary>Frame the terminal was closed on, so the same key press doesn't also do something else.</summary>
        public static int ClosedFrame { get; private set; } = -1;

        private int openedFrame;
        private int focus;          // hovered row: 0..offers-1 = offers, then the locked previews

        private static WeaponData[] Previews => new[] { Content.Smg, Content.Sniper, Content.Rifle };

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
            focus = 0;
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
                if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                {
                    focus = i;
                    Buy(Shop.RackOrder[i]);
                }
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

            float w = UiKit.Width;
            const float total = 1560f;
            float x0 = (w - total) / 2f, y0 = 70f;
            UiKit.Darken(0.55f);

            // Header band: store name, scrip, quota.
            var band = new Rect(x0, y0, total, 70f);
            UiKit.Rect(band, new Color(0.1f, 0.12f, 0.16f, 0.92f));
            UiKit.Stripes(new Rect(band.x, band.yMax - 6f, band.width, 6f), 0.9f);
            UiKit.Shadow(new Rect(band.x + 24f, band.y, 600f, band.height - 6f), Names.Store, BandTitle, Color.white);
            UiKit.Shadow(new Rect(band.x + 300f, band.y + 4f, 600f, band.height - 10f), $"{Names.CorpUpper}  ·  {Names.Ship.ToUpper()}", BandSub, UiKit.Dim);
            UiKit.Coin(new Rect(band.xMax - 330f, band.y + 20f, 26f, 26f));
            UiKit.Shadow(new Rect(band.xMax - 296f, band.y + 2f, 130f, band.height - 6f), gm.Credits.ToString("N0"), BandValue, UiKit.Yellow);
            UiKit.Shadow(new Rect(band.xMax - 160f, band.y + 6f, 140f, 26f), "QUOTA", UiKit.TinyRight, UiKit.Dim);
            UiKit.Shadow(new Rect(band.xMax - 160f, band.y + 28f, 140f, 28f), $"{gm.QuotaPaid} / {gm.Quota}", UiKit.RightBold,
                gm.QuotaPaid >= gm.Quota ? UiKit.GreenText : Color.white);

            // Left: the list.
            var left = new Rect(x0, band.yMax + 16f, 860f, 800f);
            UiKit.Panel(left);
            UiKit.Header(new Rect(left.x + 8f, left.y + 8f, left.width - 16f, 52f), "For sale");
            float ry = left.y + 72f;
            for (int i = 0; i < Shop.RackOrder.Length; i++)
            {
                ShopKind kind = Shop.RackOrder[i];
                ShopOffer offer = Shop.Get(kind, gm, inv);
                bool can = Shop.CanBuy(kind, gm, inv, out _);
                var row = new Rect(left.x + 12f, ry, left.width - 24f, 64f);
                if (UiKit.Hover(row)) focus = i;

                UiKit.Bevel(row, focus == i);
                UiKit.KeyChip(new Rect(row.x + 14f, row.y + 18f, 28f, 28f), (i + 1).ToString(), Color.white);
                Color nameColour = offer.Blocked != null ? UiKit.Dim : Color.white;
                UiKit.Shadow(new Rect(row.x + 58f, row.y + 6f, 480f, 30f), offer.Name, UiKit.LabelBold, nameColour);
                UiKit.Shadow(new Rect(row.x + 58f, row.y + 34f, 480f, 24f), offer.Type, UiKit.Small, UiKit.Dim);

                if (offer.Blocked != null)
                    UiKit.Shadow(new Rect(row.x, row.y, row.width - 18f, row.height), offer.Blocked.ToUpper(), PriceStyle, UiKit.Dim);
                else
                {
                    UiKit.Shadow(new Rect(row.x, row.y, row.width - 18f, row.height), offer.Price.ToString("N0"), PriceStyle,
                        can ? UiKit.Yellow : UiKit.Red);
                    float pw = PriceStyle.CalcSize(new GUIContent(offer.Price.ToString("N0"))).x;
                    UiKit.Coin(new Rect(row.xMax - 18f - pw - 30f, row.y + 20f, 22f, 22f));
                }

                if (can && GUI.Button(row, GUIContent.none, GUIStyle.none)) Buy(kind);
                ry += 70f;
            }

            // Locked weapons from later planets.
            ry += 8f;
            UiKit.Shadow(new Rect(left.x + 24f, ry, 600f, 26f), "LATER CONTRACTS", UiKit.Tiny, UiKit.Dim);
            ry += 28f;
            WeaponData[] previews = Previews;
            for (int i = 0; i < previews.Length; i++)
            {
                WeaponData wd = previews[i];
                var row = new Rect(left.x + 12f, ry, left.width - 24f, 44f);
                int index = Shop.RackOrder.Length + i;
                if (UiKit.Hover(row)) focus = index;
                UiKit.Rect(row, focus == index ? new Color(1f, 1f, 1f, 0.12f) : new Color(0f, 0f, 0f, 0.35f));
                UiKit.Border(row, new Color(1f, 1f, 1f, focus == index ? 0.6f : 0.12f), 1f);
                UiKit.Shadow(new Rect(row.x + 58f, row.y, 300f, row.height), wd.displayName, RowStyle, UiKit.Dim);
                UiKit.Shadow(new Rect(row.x + 230f, row.y, 300f, row.height), wd.typeName, RowSmall, new Color(1f, 1f, 1f, 0.4f));
                UiKit.Shadow(new Rect(row.x, row.y, row.width - 18f, row.height), $"LOCKED  ·  {PlanetName(wd.planet).ToUpper()}", PriceSmall, UiKit.Dim);
                ry += 50f;
            }

            // Right: details of the focused row.
            var right = new Rect(left.xMax + 20f, left.y, total - left.width - 20f, left.height);
            UiKit.Panel(right);
            UiKit.Header(new Rect(right.x + 8f, right.y + 8f, right.width - 16f, 52f), "Info");
            if (focus < Shop.RackOrder.Length) DrawOfferInfo(right, Shop.RackOrder[focus], gm, inv);
            else DrawPreviewInfo(right, previews[Mathf.Clamp(focus - Shop.RackOrder.Length, 0, previews.Length - 1)]);

            UiKit.Shadow(new Rect(x0, left.yMax + 10f, total, 26f),
                "Click or press the number to buy  ·  walk away, E, Tab or Esc to close", UiKit.SmallCenter, UiKit.Dim);
        }

        private static void DrawOfferInfo(Rect r, ShopKind kind, GameManager gm, PlayerInventory inv)
        {
            ShopOffer offer = Shop.Get(kind, gm, inv);
            bool can = Shop.CanBuy(kind, gm, inv, out string reason);
            float x = r.x + 30f, y = r.y + 84f, w = r.width - 60f;

            UiKit.Shadow(new Rect(x, y, w, 44f), offer.Name, UiKit.Big, UiKit.Blue);
            y += 42f;
            UiKit.Shadow(new Rect(x, y, w, 26f), offer.Type, UiKit.Small, UiKit.Dim);
            y += 40f;
            float dh = UiKit.Label.CalcHeight(new GUIContent(offer.Description), w);
            UiKit.Shadow(new Rect(x, y, w, dh + 4f), offer.Description, UiKit.Label, Color.white);
            y += dh + 30f;

            if (offer.Weapon != null) y = DrawStats(offer.Weapon, x, y, w);

            // Price and status, at the bottom.
            var foot = new Rect(r.x + 16f, r.yMax - 92f, r.width - 32f, 76f);
            UiKit.Rect(foot, new Color(1f, 1f, 1f, 0.05f));
            if (offer.Blocked != null)
                UiKit.Shadow(new Rect(foot.x + 16f, foot.y, foot.width - 32f, foot.height), offer.Blocked, RowStyle, UiKit.Dim);
            else
            {
                UiKit.Coin(new Rect(foot.x + 16f, foot.y + 24f, 28f, 28f));
                UiKit.Shadow(new Rect(foot.x + 54f, foot.y, 300f, foot.height), offer.Price.ToString("N0"), BandValueLeft, can ? UiKit.Yellow : UiKit.Red);
                UiKit.Shadow(new Rect(foot.x, foot.y, foot.width - 16f, foot.height), can ? "Click to buy" : reason, PriceSmall,
                    can ? UiKit.GreenText : UiKit.Red);
            }
        }

        private static void DrawPreviewInfo(Rect r, WeaponData wd)
        {
            float x = r.x + 30f, y = r.y + 84f, w = r.width - 60f;
            UiKit.Shadow(new Rect(x, y, w, 44f), wd.displayName, UiKit.Big, UiKit.Dim);
            y += 42f;
            UiKit.Shadow(new Rect(x, y, w, 26f), wd.typeName, UiKit.Small, UiKit.Dim);
            y += 40f;
            float dh = UiKit.Label.CalcHeight(new GUIContent(wd.blurb), w);
            UiKit.Shadow(new Rect(x, y, w, dh + 4f), wd.blurb, UiKit.Label, Color.white);
            y += dh + 30f;
            DrawStats(wd, x, y, w);

            var foot = new Rect(r.x + 16f, r.yMax - 92f, r.width - 32f, 76f);
            UiKit.Rect(foot, new Color(1f, 1f, 1f, 0.05f));
            UiKit.Shadow(new Rect(foot.x + 16f, foot.y, foot.width - 32f, foot.height),
                $"Sold on {PlanetName(wd.planet)}  ·  about {Names.Scrip(wd.price)}", RowStyle, UiKit.Dim);
        }

        /// <summary>Stat bars, scaled against the strongest weapon on the ladder.</summary>
        private static float DrawStats(WeaponData wd, float x, float y, float w)
        {
            UiKit.Shadow(new Rect(x, y, w, 24f), "STATS", UiKit.Tiny, UiKit.Dim);
            y += 30f;
            UiKit.StatBar(new Rect(x, y, w, 30f), "Damage", wd.damage / 90f, wd.damage.ToString("0"));
            y += 36f;
            UiKit.StatBar(new Rect(x, y, w, 30f), wd.isMelee ? "Swing rate" : "Fire rate", wd.fireRate / 900f, $"{wd.fireRate:0}/min");
            y += 36f;
            UiKit.StatBar(new Rect(x, y, w, 30f), "Range", Mathf.Sqrt(wd.range / 300f), $"{wd.range:0} m");
            y += 36f;
            if (!wd.isMelee)
            {
                UiKit.StatBar(new Rect(x, y, w, 30f), "Magazine", wd.magazineSize / 30f, wd.magazineSize.ToString());
                y += 36f;
            }
            UiKit.StatBar(new Rect(x, y, w, 30f), "Weak point", (wd.weakPointMultiplier - 1f) / 2f, $"x{wd.weakPointMultiplier:0.0}");
            y += 36f;
            if (wd.isMelee)
            {
                UiKit.StatBar(new Rect(x, y, w, 30f), "Backstab", (wd.backstabMultiplier - 1f) / 2f, $"x{wd.backstabMultiplier:0.0}");
                y += 36f;
            }
            return y;
        }

        private static string PlanetName(int planet)
        {
            switch (planet)
            {
                case 1: return Names.Planet1;
                case 2: return Names.Planet2;
                case 3: return Names.Planet3;
                case 4: return Names.Planet4;
                default: return Names.Planet5;
            }
        }

        // ---------- Styles ----------

        private static GUIStyle bandTitle, bandSub, bandValue, bandValueLeft, price, priceSmall, rowStyle, rowSmall;

        private static GUIStyle Derive(ref GUIStyle cache, GUIStyle from, int size, TextAnchor anchor)
        {
            if (cache == null || cache.font != from.font)
                cache = new GUIStyle(from) { fontSize = size, alignment = anchor, wordWrap = false };
            return cache;
        }

        private static GUIStyle BandTitle => Derive(ref bandTitle, UiKit.Big, 40, TextAnchor.MiddleLeft);
        private static GUIStyle BandSub => Derive(ref bandSub, UiKit.SmallBold, 18, TextAnchor.MiddleLeft);
        private static GUIStyle BandValue => Derive(ref bandValue, UiKit.Big, 36, TextAnchor.MiddleLeft);
        private static GUIStyle BandValueLeft => Derive(ref bandValueLeft, UiKit.Big, 36, TextAnchor.MiddleLeft);
        private static GUIStyle PriceStyle => Derive(ref price, UiKit.Big, 28, TextAnchor.MiddleRight);
        private static GUIStyle PriceSmall => Derive(ref priceSmall, UiKit.SmallBold, 17, TextAnchor.MiddleRight);
        private static GUIStyle RowStyle => Derive(ref rowStyle, UiKit.LabelBold, 22, TextAnchor.MiddleLeft);
        private static GUIStyle RowSmall => Derive(ref rowSmall, UiKit.Small, 17, TextAnchor.MiddleLeft);
    }
}
