using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The in-game HUD, plus the Escape key, the cursor lock and which menu is showing.
    /// Layout: scrip and quota top left; day, clock, time-of-day bar and objectives top right;
    /// level, health, stamina and load bottom left; hotbar bottom right; event feed on the left.
    /// The menus themselves (main menu, pause, settings, end screens) are drawn by <see cref="Menus"/>.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        private class FeedLine
        {
            public string Text;
            public float Until;
        }

        private static readonly List<FeedLine> feed = new List<FeedLine>();

        private float hitUntil, damageFlashUntil, fadeUntil, fadeLength = 1f;

        // Arrival banner: the site's name fades in when you walk into it.
        private SiteInfo currentSite;
        private string bannerTitle, bannerLine;
        private float bannerStart = -99f, nextSiteCheck;
        private const float BannerLength = 3.6f;
        private HitResult lastHit;

        /// <summary>The settings screen is open (from the main menu or the pause menu).</summary>
        public bool ShowSettings { get; set; }

        private void Awake()
        {
            Instance = this;
            feed.Clear();
            Settings.Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Adds a line to the event feed (left side). Rich text colours are allowed.</summary>
        public static void Toast(string text, float seconds = 3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            seconds = Mathf.Max(seconds, 4f);
            if (feed.Count > 0 && feed[feed.Count - 1].Text == text)
            {
                feed[feed.Count - 1].Until = Time.unscaledTime + seconds;
                return;
            }
            feed.Add(new FeedLine { Text = text, Until = Time.unscaledTime + seconds });
            if (feed.Count > 6) feed.RemoveAt(0);
        }

        public static void Hitmarker(HitResult result)
        {
            if (Instance == null) return;
            Instance.lastHit = result;
            Instance.hitUntil = Time.unscaledTime + (result.Killed ? 0.3f : 0.15f);
            if (result.Killed) Sfx.Play2D(Sfx.Kill, 0.7f);
        }

        /// <summary>Cuts to black and fades back in (time skips).</summary>
        public static void FadeFromBlack(float seconds)
        {
            if (Instance == null) return;
            Instance.fadeLength = Mathf.Max(0.1f, seconds);
            Instance.fadeUntil = Time.unscaledTime + seconds;
        }

        public static void DamageFlash()
        {
            if (Instance != null) Instance.damageFlashUntil = Time.unscaledTime + 0.3f;
        }

        // ---------- Input: Escape, Enter, cursor ----------

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            Keyboard kb = Keyboard.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (UIState.TerminalOpen) TerminalUI.Instance.Close();
                else if (UIState.BagOpen) UIState.BagOpen = false;
                else if (ShowSettings) CloseSettings();
                else if (gm.State == RunState.Orbit || gm.State == RunState.Landed) TogglePause();
            }

            if (kb != null && kb.enterKey.wasPressedThisFrame && !ShowSettings)
            {
                if (gm.State == RunState.Briefing) gm.BeginRun();
                else if (gm.State == RunState.GameOver) gm.Restart();
            }

            bool lockCursor = !UIState.CursorNeeded;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;

            feed.RemoveAll(t => Time.unscaledTime > t.Until);
            TrackSite(gm);
        }

        private void TrackSite(GameManager gm)
        {
            if (Time.unscaledTime < nextSiteCheck) return;
            nextSiteCheck = Time.unscaledTime + 0.4f;
            if (gm.State != RunState.Landed || gm.Player == null)
            {
                currentSite = null;
                return;
            }
            SiteInfo here = Sites.At(gm.Player.transform.position);
            if (here == currentSite) return;
            currentSite = here;
            if (here == null) return;
            bannerTitle = here.Name.ToUpper();
            bannerLine = here.Blurb;
            bannerStart = Time.unscaledTime;
        }

        /// <summary>The site name, big, upper middle of the screen; fades in and out.</summary>
        private void DrawBanner()
        {
            float t = Time.unscaledTime - bannerStart;
            if (t < 0f || t > BannerLength || string.IsNullOrEmpty(bannerTitle)) return;
            float a = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((BannerLength - t) / 1f);
            float w = UiKit.Width, y = 250f;
            float lineW = 520f * Mathf.Clamp01(t / 0.8f);
            UiKit.Rect(new Rect(w / 2f - lineW / 2f, y + 78f, lineW, 2f), new Color(1f, 1f, 1f, 0.6f * a));
            UiKit.Shadow(new Rect(0f, y, w, 76f), bannerTitle, BannerStyle, new Color(1f, 1f, 1f, a));
            UiKit.Shadow(new Rect(0f, y + 88f, w, 30f), bannerLine, UiKit.Center, new Color(0.85f, 0.88f, 0.92f, a));
        }

        private static GUIStyle bannerStyle;
        private static GUIStyle BannerStyle
        {
            get
            {
                if (bannerStyle == null || bannerStyle.font != UiKit.Big.font)
                    bannerStyle = new GUIStyle(UiKit.Big) { fontSize = 54, alignment = TextAnchor.MiddleCenter };
                return bannerStyle;
            }
        }

        public void TogglePause()
        {
            UIState.Paused = !UIState.Paused;
            Time.timeScale = UIState.Paused ? 0f : 1f;
            if (!UIState.Paused) CloseSettings();
        }

        public void CloseSettings()
        {
            ShowSettings = false;
            Settings.Save();
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            UiKit.Begin();
            GUI.depth = 2;

            float w = UiKit.Width, h = UiKit.Height;
            if (Time.unscaledTime < damageFlashUntil) UiKit.Rect(new Rect(0, 0, w, h), new Color(0.8f, 0f, 0f, 0.22f));
            if (Time.unscaledTime < fadeUntil) UiKit.Rect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, Mathf.Clamp01((fadeUntil - Time.unscaledTime) / fadeLength * 1.3f)));

            if (ShowSettings)
            {
                Menus.DrawSettings(this);
                return;
            }

            switch (gm.State)
            {
                case RunState.Briefing: Menus.DrawMainMenu(gm, this); return;
                case RunState.GameOver: Menus.DrawEndScreen(gm, false); return;
                case RunState.Victory: Menus.DrawEndScreen(gm, true); return;
            }

            if (!UIState.TerminalOpen) DrawHud(gm, gm.Player);
            if (gm.PlayerDeadThisDay)
            {
                UiKit.Rect(new Rect(0, 0, w, h), new Color(0.25f, 0f, 0f, 0.55f));
                UiKit.Shadow(new Rect(0, h / 2f - 110f, w, 90f), "YOU DIED", UiKit.Huge, UiKit.Red);
                UiKit.Shadow(new Rect(0, h / 2f - 10f, w, 40f), "Your cargo is lost. The ship is launching without you.", UiKit.Center, Color.white);
            }
            if (!UIState.TerminalOpen) DrawFeed();
            if (!UIState.AnyMenuOpen) DrawBanner();
            if (UIState.Paused) Menus.DrawPause(gm, this);
        }

        private void DrawHud(GameManager gm, PlayerRefs p)
        {
            float w = UiKit.Width, h = UiKit.Height;
            float cx = w / 2f, cy = h / 2f;
            PlayerInventory inv = p.Inventory;

            // Crosshair: a dot and four short ticks.
            if (!UIState.BagOpen)
            {
                Color c = new Color(1f, 1f, 1f, 0.9f);
                UiKit.Rect(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), c);
                UiKit.Rect(new Rect(cx - 14f, cy - 1f, 7f, 2f), c);
                UiKit.Rect(new Rect(cx + 7f, cy - 1f, 7f, 2f), c);
                UiKit.Rect(new Rect(cx - 1f, cy - 14f, 2f, 7f), c);
                UiKit.Rect(new Rect(cx - 1f, cy + 7f, 2f, 7f), c);
            }
            DrawHitmarker(cx, cy);

            // Pinned by a Lurker.
            if (p.Movement.Pinned && Creature.Grabbing != null)
            {
                var r = new Rect(cx - 260f, cy - 170f, 520f, 90f);
                UiKit.Box(r, new Color(0.35f, 0.04f, 0.04f, 0.9f));
                UiKit.Shadow(new Rect(r.x, r.y + 6f, r.width, 44f), "PINNED!", UiKit.BigCenter, UiKit.Red);
                UiKit.Shadow(new Rect(r.x, r.y + 50f, r.width, 30f), $"Mash  E  to break free ({Creature.Grabbing.MashesLeft})   ·   or kick  V",
                    UiKit.Center, Color.white);
            }

            DrawInteraction(p, cx, cy);
            DrawMoney(gm);
            if (!UIState.BagOpen) DrawClockAndObjectives(gm, p, w);
            DrawVitals(gm, p, h);
            DrawHotbar(gm, p, w, h);

            // Launch countdown: the one alarm that gets the middle of the screen.
            if (gm.State == RunState.Landed && gm.DayCycle.TimeUntilLaunch < 60f)
            {
                var warn = new Rect(cx - 170f, 40f, 340f, 46f);
                bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f;
                UiKit.Box(warn, new Color(blink ? 0.55f : 0.4f, 0.05f, 0.05f, 0.92f));
                UiKit.Shadow(warn, $"LAUNCH IN {gm.DayCycle.TimeUntilLaunch:0}s", UiKit.CenterBold, Color.white);
            }

            if (inv.HandsFull)
            {
                var r = new Rect(cx - 300f, h - 170f, 600f, 44f);
                UiKit.Box(r);
                UiKit.Shadow(r, $"BOTH HANDS: <color={UiKit.Tag(UiKit.Gold)}>{inv.Hands.Item.displayName}</color>  ·  {Names.Scrip(inv.Hands.Value)}  ·  G to drop",
                    UiKit.CenterBold, Color.white);
            }

            if (gm.GodMode) UiKit.Shadow(new Rect(40f, 130f, 300f, 24f), "[TEST] GOD MODE", UiKit.SmallBold, UiKit.Amber);
        }

        // ---- Top left: scrip and quota ----
        private static void DrawMoney(GameManager gm)
        {
            var box = new Rect(40f, 34f, 300f, 82f);
            UiKit.Box(box, new Color(0.2f, 0.22f, 0.27f, 0.85f));
            UiKit.Coin(new Rect(box.x + 10f, box.y + 8f, 26f, 26f));
            UiKit.Shadow(new Rect(box.x, box.y + 2f, box.width - 14f, 36f), gm.Credits.ToString("N0"), UiKit.BigRight, Color.white);

            bool met = gm.QuotaPaid >= gm.Quota;
            UiKit.Shadow(new Rect(box.x + 12f, box.y + 46f, 120f, 24f), "QUOTA", UiKit.SmallBold, UiKit.Dim);
            UiKit.Shadow(new Rect(box.x, box.y + 44f, box.width - 14f, 26f), $"{gm.QuotaPaid} / {gm.Quota}", UiKit.RightBold, met ? UiKit.GreenText : UiKit.Yellow);
            UiKit.Bar(new Rect(box.x + 2f, box.yMax - 6f, box.width - 4f, 4f), gm.QuotaPaid / (float)gm.Quota,
                met ? UiKit.GreenText : UiKit.Yellow, new Color(1f, 1f, 1f, 0.08f));
        }

        // ---- Top right: day, clock, time-of-day bar, objectives ----
        private static void DrawClockAndObjectives(GameManager gm, PlayerRefs p, float w)
        {
            const float bw = 340f;
            float x = w - bw - 40f, y = 34f;

            var clock = new Rect(x, y, bw, 74f);
            UiKit.Box(clock);
            UiKit.Shadow(new Rect(clock.x + 16f, clock.y + 8f, 120f, 24f), $"Day {gm.Day}", UiKit.LabelBold, Color.white);
            UiKit.Shadow(new Rect(clock.x + 16f, clock.y + 34f, 120f, 24f), $"of {gm.DaysPerCycle}", UiKit.Small, UiKit.Dim);
            string time = gm.State == RunState.Landed ? gm.DayCycle.ClockText : "ORBIT";
            UiKit.Shadow(new Rect(clock.x, clock.y + 10f, clock.width - 16f, 56f), time, ClockStyle, Color.white);

            // Time-of-day bar: dawn, day, dusk, night, with a marker for now (like a difficulty bar).
            var bar = new Rect(x, clock.yMax + 6f, bw, 26f);
            DrawPhaseBar(gm, bar);

            // Objectives: what to do next, so nobody needs a wall of instructions.
            var obj = new Rect(x, bar.yMax + 28f, bw, 0f); // room for the HAZARD PAY / condition line under the bar
            List<(string text, bool done)> list = Objectives(gm, p);
            obj.height = 44f + list.Count * 52f;
            UiKit.Box(obj, new Color(0.02f, 0.09f, 0.16f, 0.85f));
            UiKit.Shadow(new Rect(obj.x, obj.y + 8f, obj.width, 28f), "Objective:", UiKit.CenterBold, Color.white);
            float oy = obj.y + 42f;
            foreach ((string text, bool done) in list)
            {
                UiKit.Checkbox(new Rect(obj.x + 16f, oy + 10f, 22f, 22f), done);
                UiKit.Shadow(new Rect(obj.x + 52f, oy, obj.width - 64f, 48f), text, UiKit.Small, done ? UiKit.Dim : Color.white);
                oy += 52f;
            }
        }

        private static GUIStyle clockStyle;
        private static GUIStyle ClockStyle
        {
            get
            {
                if (clockStyle == null || clockStyle.font != UiKit.Big.font)
                    clockStyle = new GUIStyle(UiKit.BigRight) { fontSize = 46, alignment = TextAnchor.MiddleRight };
                return clockStyle;
            }
        }

        private static void DrawPhaseBar(GameManager gm, Rect r)
        {
            Data.GameBalance b = gm.Balance;
            float total = b.DayLengthSeconds;
            (string label, float seconds, Color colour)[] phases =
            {
                ("DAWN", b.dawnSeconds, UiKit.Hex(0x8A6A3A)),
                ("DAY", b.daySeconds, UiKit.Hex(0x3C9A2A)),
                ("DUSK", b.duskSeconds, UiKit.Hex(0xB0562A)),
                ("NIGHT", b.nightSeconds, UiKit.Hex(0x2A3A78)),
            };

            UiKit.Rect(r, new Color(0.05f, 0.05f, 0.08f, 0.9f));
            float px = r.x + 2f, inner = r.width - 4f;
            bool landed = gm.State == RunState.Landed;
            DayPhase current = landed ? gm.DayCycle.Phase : DayPhase.Dawn;
            for (int i = 0; i < phases.Length; i++)
            {
                float pw = inner * phases[i].seconds / total;
                var seg = new Rect(px, r.y + 2f, pw - (i < phases.Length - 1 ? 2f : 0f), r.height - 4f);
                bool active = landed && (int)current == i;
                UiKit.Rect(seg, active ? phases[i].colour : Color.Lerp(phases[i].colour, Color.black, 0.45f));
                if (seg.width > 40f)
                    UiKit.Text(seg, phases[i].label, PhaseLabel,
                        active ? Color.white : new Color(1f, 1f, 1f, 0.45f));
                px += pw;
            }

            if (landed)
            {
                float mx = r.x + 2f + inner * Mathf.Clamp01(gm.DayCycle.Elapsed / total);
                UiKit.Rect(new Rect(mx - 1.5f, r.y - 5f, 3f, r.height + 10f), Color.white);
                UiKit.Rect(new Rect(mx - 5f, r.y - 7f, 10f, 4f), Color.white);
                if (gm.DayCycle.IsNight)
                    UiKit.Shadow(new Rect(r.x, r.yMax + 2f, r.width, 22f), $"{Names.NightBonus}  +50%", UiKit.TinyRight, UiKit.Yellow);
            }
            // Today's condition (or the forecast, in orbit), under the bar on the left.
            DayCondition shown = landed ? Conditions.Current : Conditions.Forecast;
            if (shown != DayCondition.Clear)
                UiKit.Shadow(new Rect(r.x + 2f, r.yMax + 2f, r.width, 22f), (landed ? "" : "FORECAST: ") + Conditions.Name(shown).ToUpper(), UiKit.Tiny, UiKit.Amber);
        }

        private static GUIStyle phaseLabel;
        private static GUIStyle PhaseLabel
        {
            get
            {
                if (phaseLabel == null || phaseLabel.font != UiKit.Tiny.font)
                    phaseLabel = new GUIStyle(UiKit.Tiny) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
                return phaseLabel;
            }
        }

        /// <summary>The current objectives, in order. Ticked ones stay briefly so progress feels earned.</summary>
        private static List<(string, bool)> Objectives(GameManager gm, PlayerRefs p)
        {
            var list = new List<(string, bool)>();
            bool met = gm.QuotaPaid >= gm.Quota;
            string due = gm.DaysLeft <= 1 ? "today" : $"in {gm.DaysLeft} days";

            if (gm.State == RunState.Orbit)
            {
                if (gm.BossDefeated) list.Add(($"Travel to <color={UiKit.Tag(UiKit.Yellow)}>{Names.Planet2}</color> at the nav table", false));
                list.Add(($"Land on <color={UiKit.Tag(UiKit.Yellow)}>{Names.Planet1}</color>: hold E on the launch lever", false));
                list.Add(($"Pay the quota {due}", met));
                return list;
            }

            if (Sites.At(p.transform.position) == WorldBuilder.InteriorSite)
                list.Add(("Find your way back to the <color=#62B032>EXIT</color> in the lobby", false));
            int carried = p.Inventory.SellableValue;
            if (carried > 0) list.Add(($"Sell your loot at the <color={UiKit.Tag(UiKit.Yellow)}>Intake Chute</color> ({Names.Scrip(carried)})", false));
            else list.Add(("Hunt creatures and harvest them", false));
            list.Add(($"Pay the quota {due}", met));
            if (gm.DayCycle.IsNight && p.Inventory.CountItem(Content.BossLure) > 0 && gm.ActiveBoss == null && !gm.BossDefeated)
                list.Add(("Place the Brood Lure at the standing stones (north)", false));
            if (gm.ActiveBoss != null) list.Add(("Kill the <color=#E8524A>Burrow Mother</color>", false));
            list.Add(("Be aboard by 04:00", false));
            return list;
        }

        // ---- Bottom left: level, health, stamina, load ----
        private static void DrawVitals(GameManager gm, PlayerRefs p, float h)
        {
            const float x = 40f, bw = 440f;
            PlayerInventory inv = p.Inventory;

            // Load (weight).
            var load = new Rect(x, h - 184f, bw, 30f);
            DrawLoadBar(inv, load);

            // Level + XP.
            Progression.GetLevel(gm.Balance, out int level, out int into, out int next);
            var lv = new Rect(x, h - 146f, bw, 28f);
            UiKit.Rect(lv, new Color(UiKit.TealDark.r, UiKit.TealDark.g, UiKit.TealDark.b, 0.85f));
            UiKit.Shadow(new Rect(lv.x + 12f, lv.y + 2f, 120f, 24f), $"Lv:  {level}", UiKit.SmallBold, Color.white);
            UiKit.Bar(new Rect(lv.x + 110f, lv.y + 9f, 220f, 10f), into / (float)next, UiKit.Teal, new Color(0f, 0f, 0f, 0.35f));
            UiKit.Shadow(new Rect(lv.x, lv.y + 3f, lv.width - 12f, 24f), Progression.Rank(level), UiKit.TinyRight, UiKit.Dim);

            // Health.
            var hp = new Rect(x, h - 114f, bw, 44f);
            float frac = p.Health.Current / p.Health.Max;
            UiKit.BigBar(hp, frac, frac < 0.35f ? UiKit.Red : UiKit.Green, $"{p.Health.Current:0} / {p.Health.Max:0}");

            // Stamina.
            UiKit.Bar(new Rect(x + 3f, h - 64f, bw - 6f, 6f), p.Movement.Stamina / 100f, UiKit.Hex(0xE8C84A), new Color(0f, 0f, 0f, 0.45f));
        }

        /// <summary>Weight bar with markers at 40% (starts slowing) and 100% (overloaded); the bar ends at 150%.</summary>
        public static void DrawLoadBar(PlayerInventory inv, Rect r)
        {
            float ratio = inv.LoadRatio;
            Color colour = ratio > PlayerInventory.FullLoad ? UiKit.Red : ratio > PlayerInventory.LightLoad ? UiKit.Amber : UiKit.Teal;
            UiKit.Rect(r, new Color(0.05f, 0.06f, 0.09f, 0.75f));
            UiKit.Shadow(new Rect(r.x + 12f, r.y + 4f, 80f, 22f), "LOAD", UiKit.Tiny, UiKit.Dim);
            var bar = new Rect(r.x + 64f, r.y + r.height / 2f - 4f, r.width - 250f, 8f);
            UiKit.Bar(bar, ratio / PlayerInventory.MaxLoad, colour, new Color(1f, 1f, 1f, 0.1f));
            float m1 = bar.x + bar.width * (PlayerInventory.LightLoad / PlayerInventory.MaxLoad);
            float m2 = bar.x + bar.width * (PlayerInventory.FullLoad / PlayerInventory.MaxLoad);
            UiKit.Rect(new Rect(m1 - 1f, bar.y - 3f, 2f, bar.height + 6f), new Color(1f, 1f, 1f, 0.7f));
            UiKit.Rect(new Rect(m2 - 1f, bar.y - 3f, 2f, bar.height + 6f), UiKit.Red);
            string text = ratio > PlayerInventory.FullLoad
                ? "OVERLOADED"
                : $"{inv.TotalWeight:0.0}/{inv.Bag.ComfortableWeight:0} kg  ·  {inv.SpeedMultiplier * 100f:0}%";
            UiKit.Shadow(new Rect(r.x, r.y + 4f, r.width - 12f, 22f), text, UiKit.TinyRight, colour);
        }

        // ---- Bottom right: hotbar and utility keys ----
        private static void DrawHotbar(GameManager gm, PlayerRefs p, float w, float h)
        {
            PlayerInventory inv = p.Inventory;
            const float slot = 92f, gap = 8f;
            int n = inv.Hotbar.Count;
            float right = w - 40f;
            float y = h - 40f - 24f - slot;
            float x0 = right - n * slot - (n - 1) * gap;

            for (int i = 0; i < n; i++)
            {
                InventoryEntry e = inv.Hotbar[i];
                bool selected = i == inv.SelectedIndex && !inv.HandsFull;
                var r = new Rect(x0 + i * (slot + gap), y, slot, slot);
                Slot(r, selected);
                if (e != null)
                {
                    UiKit.Rect(new Rect(r.x + 8f, r.y + 8f, r.width - 16f, 4f), e.IsWeapon ? UiKit.Yellow : e.Item.colour);
                    UiKit.Shadow(new Rect(r.x + 4f, r.y + 14f, r.width - 8f, r.height - 18f), e.Name.ToUpper(), ItemNameStyle, Color.white);
                    if (!e.IsWeapon && e.Count > 1)
                        UiKit.Shadow(new Rect(r.x, r.yMax - 22f, r.width - 6f, 20f), "x" + e.Count, UiKit.TinyRight, Color.white);
                }
                UiKit.Shadow(new Rect(r.x, r.yMax + 4f, r.width, 22f), (i + 1).ToString(), UiKit.SmallCenter, Color.white);
            }

            // Utility keys, left of the hotbar: bag, heal, kick, lamp.
            float ux = x0 - 24f;
            UtilityKey(ref ux, y, "Tab", "BAG", $"{inv.UsedSlots}/{inv.Bag.Slots}", inv.UsedSlots >= inv.Bag.Slots ? UiKit.Amber : Color.white);
            int kits = inv.CountItem(Content.Medkit);
            UtilityKey(ref ux, y, "Q", "HEAL", kits.ToString(), kits > 0 ? UiKit.GreenText : UiKit.Dim);
            UtilityKey(ref ux, y, "V", "KICK", "", Color.white);
            if (gm.HasFlashlight) UtilityKey(ref ux, y, "F", "LAMP", p.Flashlight.IsOn ? "ON" : "", p.Flashlight.IsOn ? UiKit.Yellow : Color.white);

            // Weapon and ammo, above the hotbar.
            InventoryEntry sel = inv.HandsFull ? null : inv.Selected;
            if (sel != null && sel.IsWeapon && !UIState.BagOpen)
            {
                var label = new Rect(x0, y - 62f, right - x0, 30f);
                UiKit.Shadow(label, sel.Weapon.displayName.ToUpper(), UiKit.RightBold, Color.white);
                if (!sel.Weapon.isMelee)
                {
                    Color ammo = sel.LoadedAmmo == 0 ? UiKit.Red : UiKit.Yellow;
                    string reserve = $"<size=20><color=#C7CCD6> / {inv.CountItem(Content.PistolRounds)}</color></size>";
                    UiKit.Shadow(new Rect(x0, y - 96f, right - x0 - 0f, 40f), $"{sel.LoadedAmmo}{reserve}", UiKit.BigRight, ammo);
                    if (p.Weapons.IsReloading) UiKit.Shadow(new Rect(x0, y - 30f, right - x0, 24f), "RELOADING", UiKit.TinyRight, UiKit.Amber);
                }
                else UiKit.Shadow(new Rect(x0, y - 32f, right - x0, 24f), sel.Weapon.typeName, UiKit.TinyRight, UiKit.Dim);
            }
        }

        private static void Slot(Rect r, bool selected)
        {
            if (selected)
            {
                UiKit.Rect(r, Color.white);
                UiKit.Rect(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), new Color(0.25f, 0.3f, 0.36f, 0.95f));
            }
            else
            {
                UiKit.Rect(r, new Color(0.1f, 0.12f, 0.16f, 0.8f));
                UiKit.Border(r, new Color(0.55f, 0.6f, 0.68f, 0.6f), 2f);
            }
        }

        private static void UtilityKey(ref float right, float y, string key, string name, string value, Color colour)
        {
            const float size = 56f;
            var r = new Rect(right - size, y + 92f - size, size, size);
            UiKit.Rect(r, new Color(0.1f, 0.12f, 0.16f, 0.65f));
            UiKit.Border(r, new Color(0.55f, 0.6f, 0.68f, 0.4f), 1f);
            UiKit.Shadow(new Rect(r.x, r.y + 6f, r.width, 20f), name, TinyCenter, UiKit.Dim);
            if (!string.IsNullOrEmpty(value)) UiKit.Shadow(new Rect(r.x, r.y + 24f, r.width, 26f), value, UiKit.CenterBold, colour);
            UiKit.Shadow(new Rect(r.x, r.yMax + 4f, r.width, 22f), key, UiKit.SmallCenter, Color.white);
            right -= size + 10f;
        }

        private static GUIStyle itemName, tinyCenter;
        private static GUIStyle ItemNameStyle
        {
            get
            {
                if (itemName == null || itemName.font != UiKit.Tiny.font)
                    itemName = new GUIStyle(UiKit.Tiny) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
                return itemName;
            }
        }

        private static GUIStyle TinyCenter
        {
            get
            {
                if (tinyCenter == null || tinyCenter.font != UiKit.Tiny.font)
                    tinyCenter = new GUIStyle(UiKit.Tiny) { alignment = TextAnchor.UpperCenter, fontSize = 13 };
                return tinyCenter;
            }
        }

        // ---- Centre ----
        private void DrawHitmarker(float cx, float cy)
        {
            if (Time.unscaledTime >= hitUntil) return;
            Color hc = lastHit.Killed ? UiKit.Red
                : lastHit.Zone == HitZone.Weak ? UiKit.Cyan
                : lastHit.Zone == HitZone.Armor || lastHit.Zone == HitZone.Immune ? new Color(0.6f, 0.65f, 0.7f)
                : Color.white;
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx * UiKit.Scale, cy * UiKit.Scale));
            float len = lastHit.Killed ? 12f : 9f;
            UiKit.Rect(new Rect(cx - 8f - len, cy - 1.5f, len, 3f), hc);
            UiKit.Rect(new Rect(cx + 8f, cy - 1.5f, len, 3f), hc);
            UiKit.Rect(new Rect(cx - 1.5f, cy - 8f - len, 3f, len), hc);
            UiKit.Rect(new Rect(cx - 1.5f, cy + 8f, 3f, len), hc);
            GUI.matrix = saved;

            string label = lastHit.Zone == HitZone.Weak ? "WEAK POINT" : lastHit.Zone == HitZone.Armor ? "ARMOUR" :
                lastHit.Zone == HitZone.Immune ? "IMMUNE" : null;
            if (lastHit.Staggered) label = "STAGGERED";
            if (label != null) UiKit.Shadow(new Rect(cx + 22f, cy - 38f, 220f, 24f), label, UiKit.SmallBold, hc);
        }

        /// <summary>What you're looking at, and what E will do, under the crosshair.</summary>
        private static void DrawInteraction(PlayerRefs p, float cx, float cy)
        {
            Interactable target = p.Interactor.Target;
            if (target == null || UIState.BagOpen) return;

            InteractionInfo info = p.Interactor.Info;
            bool hasDetails = !string.IsNullOrEmpty(info.Details);
            var r = new Rect(cx - 270f, cy + 44f, 540f, hasDetails ? 100f : 74f);
            UiKit.Box(r, new Color(0.04f, 0.06f, 0.1f, 0.8f));

            float y = r.y + 8f;
            UiKit.Shadow(new Rect(r.x + 16f, y, r.width - 32f, 28f), info.Title, UiKit.LabelBold, Color.white);
            y += 30f;
            if (hasDetails)
            {
                UiKit.Shadow(new Rect(r.x + 16f, y, r.width - 32f, 24f), info.Details, UiKit.Small, UiKit.Dim);
                y += 26f;
            }

            if (info.Allowed)
            {
                bool hold = info.HoldSeconds > 0f;
                float chipW = hold ? 78f : 30f;
                UiKit.KeyChip(new Rect(r.x + 16f, y + 1f, chipW, 26f), hold ? "HOLD E" : "E", UiKit.Yellow);
                string action = info.Action;
                int colon = action.IndexOf(':');
                if (colon >= 0) action = action.Substring(colon + 1).Trim();
                UiKit.Shadow(new Rect(r.x + 28f + chipW, y + 1f, r.width - 60f - chipW, 28f), action, UiKit.LabelBold, UiKit.Yellow);
            }
            else
            {
                UiKit.Shadow(new Rect(r.x + 16f, y + 1f, r.width - 32f, 28f), info.Reason ?? "Can't use this now", UiKit.LabelBold, UiKit.Red);
            }

            float progress = p.Interactor.HoldProgress;
            if (progress > 0f) UiKit.Bar(new Rect(r.x + 1f, r.yMax - 5f, r.width - 2f, 4f), progress, UiKit.Yellow, new Color(0f, 0f, 0f, 0.4f));
        }

        // ---- Left: event feed ----
        private static void DrawFeed()
        {
            const float width = 720f;
            float y = UiKit.Height - 196f;
            foreach (FeedLine line in feed) y -= UiKit.Label.CalcHeight(new GUIContent(line.Text), width) + 4f;
            foreach (FeedLine line in feed)
            {
                float lh = UiKit.Label.CalcHeight(new GUIContent(line.Text), width);
                float alpha = Mathf.Clamp01((line.Until - Time.unscaledTime) * 1.5f);
                UiKit.Shadow(new Rect(40f, y, width, lh + 2f), line.Text, UiKit.Label, new Color(0.88f, 0.9f, 0.94f, alpha));
                y += lh + 4f;
            }
        }
    }
}
