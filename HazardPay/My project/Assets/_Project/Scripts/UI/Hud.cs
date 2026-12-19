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
    /// On-screen HUD and full-screen overlays (briefing, pause + settings, death, game over, victory).
    /// Also owns the mouse cursor lock and the Escape key.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        private class ToastMessage
        {
            public string Text;
            public float Until;
        }

        private static readonly List<ToastMessage> toasts = new List<ToastMessage>();

        private float hitUntil, damageFlashUntil;
        private HitResult lastHit;
        private bool showSettings;

        private void Awake()
        {
            Instance = this;
            toasts.Clear();
            Settings.Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void Toast(string text, float seconds = 3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (toasts.Count > 0 && toasts[toasts.Count - 1].Text == text)
            {
                toasts[toasts.Count - 1].Until = Time.unscaledTime + seconds;
                return;
            }
            toasts.Add(new ToastMessage { Text = text, Until = Time.unscaledTime + seconds });
            if (toasts.Count > 4) toasts.RemoveAt(0);
        }

        public static void Hitmarker(HitResult result)
        {
            if (Instance == null) return;
            Instance.lastHit = result;
            Instance.hitUntil = Time.unscaledTime + (result.Killed ? 0.3f : 0.15f);
            if (result.Killed) Sfx.Play2D(Sfx.Kill, 0.7f);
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
                else if (showSettings) CloseSettings();
                else if (gm.State == RunState.Orbit || gm.State == RunState.Landed) TogglePause();
            }

            if (kb != null && kb.enterKey.wasPressedThisFrame)
            {
                if (gm.State == RunState.Briefing) gm.BeginRun();
                else if (gm.State == RunState.GameOver) gm.Restart();
            }

            bool lockCursor = !UIState.CursorNeeded;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;

            toasts.RemoveAll(t => Time.unscaledTime > t.Until);
        }

        private void TogglePause()
        {
            UIState.Paused = !UIState.Paused;
            Time.timeScale = UIState.Paused ? 0f : 1f;
            if (!UIState.Paused) CloseSettings();
        }

        private void CloseSettings()
        {
            showSettings = false;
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
            if (Time.unscaledTime < damageFlashUntil) UiKit.Rect(new Rect(0, 0, w, h), new Color(0.8f, 0f, 0f, 0.25f));

            switch (gm.State)
            {
                case RunState.Briefing: DrawBriefing(gm); return;
                case RunState.GameOver: DrawGameOver(gm); return;
                case RunState.Victory: DrawVictory(gm); return;
            }

            if (!UIState.TerminalOpen) DrawHud(gm, gm.Player);
            if (gm.PlayerDeadThisDay)
            {
                UiKit.Rect(new Rect(0, 0, w, h), new Color(0.25f, 0f, 0f, 0.6f));
                UiKit.Shadow(new Rect(0, h / 2f - 130f, w, 110f), "YOU DIED", UiKit.BigTitle, UiKit.Red);
                UiKit.Shadow(new Rect(0, h / 2f, w, 40f), "Your cargo is lost. The ship is launching without you.", UiKit.Center, Color.white);
            }
            DrawToasts(w);
            if (UIState.Paused)
            {
                if (showSettings) DrawSettings();
                else DrawPause(gm);
            }
        }

        private void DrawHud(GameManager gm, PlayerRefs p)
        {
            float w = UiKit.Width, h = UiKit.Height;
            float cx = w / 2f, cy = h / 2f;
            PlayerInventory inv = p.Inventory;

            // Crosshair: a dot and four short ticks.
            if (!UIState.BagOpen)
            {
                Color c = new Color(1f, 1f, 1f, 0.85f);
                UiKit.Rect(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), c);
                UiKit.Rect(new Rect(cx - 13f, cy - 1f, 6f, 2f), c);
                UiKit.Rect(new Rect(cx + 7f, cy - 1f, 6f, 2f), c);
                UiKit.Rect(new Rect(cx - 1f, cy - 13f, 2f, 6f), c);
                UiKit.Rect(new Rect(cx - 1f, cy + 7f, 2f, 6f), c);
            }
            DrawHitmarker(cx, cy);

            // Pinned by a Lurker.
            if (p.Movement.Pinned && Creature.Grabbing != null)
            {
                var r = new Rect(cx - 300f, cy - 170f, 600f, 96f);
                UiKit.Card(r, UiKit.Red);
                UiKit.Text(new Rect(r.x, r.y + 6f, r.width, 46f), "<b>PINNED!</b>", UiKit.Title, UiKit.Red);
                UiKit.Text(new Rect(r.x, r.y + 54f, r.width, 30f), $"Mash  E  to break free ({Creature.Grabbing.MashesLeft})   ·   or kick  V",
                    UiKit.Center, Color.white);
            }

            DrawInteraction(p, cx, cy);

            // ---- Top left: vitals ----
            var vit = new Rect(24f, 20f, 380f, 152f);
            UiKit.Card(vit, UiKit.Orange);
            float vx = vit.x + 18f, vw = vit.width - 36f;
            UiKit.Text(new Rect(vx, vit.y + 8f, 200f, 28f), "HEALTH", UiKit.Small, UiKit.Dim);
            UiKit.Text(new Rect(vx, vit.y + 4f, vw, 32f), $"<b>{p.Health.Current:0}</b>", UiKit.Right,
                p.Health.Current < 35f ? UiKit.Red : Color.white);
            UiKit.Bar(new Rect(vx, vit.y + 38f, vw, 12f), p.Health.Current / p.Health.Max, UiKit.Red, new Color(1f, 1f, 1f, 0.08f));
            UiKit.Text(new Rect(vx, vit.y + 52f, 200f, 24f), "STAMINA", UiKit.Small, UiKit.Dim);
            UiKit.Bar(new Rect(vx, vit.y + 74f, vw, 6f), p.Movement.Stamina / 100f, UiKit.Amber, new Color(1f, 1f, 1f, 0.08f));
            DrawLoadBar(inv, new Rect(vx, vit.y + 112f, vw, 8f));

            // ---- Top centre: clock ----
            string clock;
            Color clockColour = Color.white;
            bool launchSoon = false;
            if (gm.State == RunState.Landed)
            {
                DayCycle dc = gm.DayCycle;
                clock = $"DAY {gm.Day}/{gm.DaysPerCycle}   ·   {dc.ClockText}   ·   {dc.Phase.ToString().ToUpper()}";
                if (dc.Phase == DayPhase.Night) clockColour = new Color(0.65f, 0.75f, 1f);
                if (dc.Phase == DayPhase.Dusk) clockColour = UiKit.Amber;
                launchSoon = dc.TimeUntilLaunch < 60f;
            }
            else
            {
                clock = $"IN ORBIT   ·   DAY {gm.Day}/{gm.DaysPerCycle}";
            }
            var pill = new Rect(cx - 250f, 18f, 500f, 42f);
            UiKit.Rect(pill, UiKit.CardBg);
            UiKit.Text(pill, $"<b>{clock}</b>", UiKit.Center, clockColour);
            if (launchSoon)
            {
                var warn = new Rect(cx - 160f, 64f, 320f, 34f);
                UiKit.Rect(warn, new Color(0.6f, 0.05f, 0.05f, 0.85f));
                UiKit.Text(warn, $"<b>LAUNCH IN {gm.DayCycle.TimeUntilLaunch:0}s</b>", UiKit.Center, Color.white);
            }
            else if (gm.State == RunState.Orbit)
            {
                UiKit.Shadow(new Rect(cx - 300f, 64f, 600f, 28f), "Hold E on the launch lever to land", UiKit.SmallCenter, UiKit.Dim);
            }

            // ---- Top right: contract ----
            var con = new Rect(w - 404f, 20f, 380f, 152f);
            UiKit.Card(con, UiKit.Green);
            float kx = con.x + 18f, kw = con.width - 36f;
            UiKit.Text(new Rect(kx, con.y + 8f, 200f, 28f), "CREDITS", UiKit.Small, UiKit.Dim);
            UiKit.Text(new Rect(kx, con.y + 2f, kw, 42f), $"{gm.Credits}", UiKit.BigRight, UiKit.Green);
            bool met = gm.QuotaPaid >= gm.Quota;
            UiKit.Text(new Rect(kx, con.y + 50f, kw, 28f), $"QUOTA  {gm.QuotaPaid} / {gm.Quota}", UiKit.Small, met ? UiKit.Green : Color.white);
            UiKit.Text(new Rect(kx, con.y + 50f, kw, 28f), $"{gm.DaysLeft} day{(gm.DaysLeft == 1 ? "" : "s")} left", UiKit.SmallRight,
                gm.DaysLeft <= 1 && !met ? UiKit.Red : UiKit.Dim);
            UiKit.Bar(new Rect(kx, con.y + 80f, kw, 10f), gm.QuotaPaid / (float)gm.Quota, UiKit.Green, new Color(1f, 1f, 1f, 0.08f));
            Progression.GetLevel(gm.Balance, out int level, out int into, out int next);
            UiKit.Text(new Rect(kx, con.y + 100f, kw, 26f), $"LV {level}  {Progression.Rank(level).ToUpper()}", UiKit.Small, UiKit.Dim);
            UiKit.Text(new Rect(kx, con.y + 100f, kw, 26f), $"{into}/{next} XP", UiKit.SmallRight, UiKit.Dim);
            UiKit.Bar(new Rect(kx, con.y + 128f, kw, 3f), into / (float)next, UiKit.Dim, new Color(1f, 1f, 1f, 0.05f));

            // ---- Bottom centre: hotbar ----
            const float slotW = 120f, slotH = 74f, gap = 8f;
            int n = inv.Hotbar.Count;
            float total = n * slotW + (n - 1) * gap;
            float x0 = cx - total / 2f, y0 = h - slotH - 26f;
            for (int i = 0; i < n; i++)
            {
                InventoryEntry e = inv.Hotbar[i];
                bool selected = i == inv.SelectedIndex && !inv.HandsFull;
                var r = new Rect(x0 + i * (slotW + gap), y0 - (selected ? 6f : 0f), slotW, slotH);
                UiKit.Rect(r, new Color(0.03f, 0.03f, 0.04f, selected ? 0.8f : 0.5f));
                UiKit.Border(r, selected ? UiKit.Orange : new Color(1f, 1f, 1f, 0.18f), selected ? 3f : 1f);
                UiKit.KeyChip(new Rect(r.x + 6f, r.y + 6f, 24f, 24f), (i + 1).ToString(), selected ? UiKit.Orange : UiKit.Dim);
                if (e == null) continue;
                UiKit.Text(new Rect(r.x + 8f, r.y + 36f, slotW - 12f, 34f), $"<b>{e.Name.ToUpper()}</b>", UiKit.Small, e.IsWeapon ? Color.white : UiKit.Dim);
                if (!e.IsWeapon && e.Count > 1) UiKit.Text(new Rect(r.x, r.y + 6f, slotW - 8f, 24f), "x" + e.Count, UiKit.SmallRight, Color.white);
            }

            // Bag summary, left of the hotbar.
            var bag = new Rect(x0 - 230f, y0 + 10f, 210f, 54f);
            UiKit.Card(bag, UiKit.Gold);
            UiKit.Text(new Rect(bag.x + 14f, bag.y + 4f, 190f, 26f), $"<b>BAG</b>  {inv.UsedSlots}/{inv.Bag.Slots} slots", UiKit.Small, Color.white);
            UiKit.Text(new Rect(bag.x + 14f, bag.y + 26f, 190f, 26f), $"{inv.SellableValue} cr   ·   Tab", UiKit.Small, UiKit.Gold);

            if (inv.HandsFull)
            {
                var r = new Rect(cx - 330f, y0 - 60f, 660f, 42f);
                UiKit.Card(r, UiKit.Amber);
                UiKit.Text(r, $"<b>BOTH HANDS:</b> {inv.Hands.Item.displayName}  ({inv.Hands.Value} cr)   ·   G to drop", UiKit.Center, UiKit.Amber);
            }

            // ---- Bottom right: weapon ----
            var wpn = new Rect(w - 404f, h - 106f, 380f, 80f);
            UiKit.Card(wpn, Color.white);
            InventoryEntry sel = inv.HandsFull ? null : inv.Selected;
            if (sel != null && sel.IsWeapon && !sel.Weapon.isMelee)
            {
                UiKit.Text(new Rect(wpn.x + 18f, wpn.y + 8f, 200f, 30f), $"<b>{sel.Weapon.displayName.ToUpper()}</b>", UiKit.Label, Color.white);
                Color ammoColour = sel.LoadedAmmo == 0 ? UiKit.Red : Color.white;
                UiKit.Text(new Rect(wpn.x, wpn.y + 2f, wpn.width - 18f, 44f),
                    $"{sel.LoadedAmmo}<size=22> / {inv.CountItem(Content.PistolRounds)}</size>", UiKit.BigRight, ammoColour);
                if (p.Weapons.IsReloading) UiKit.Text(new Rect(wpn.x + 18f, wpn.y + 38f, 200f, 26f), "RELOADING", UiKit.Small, UiKit.Amber);
            }
            else
            {
                UiKit.Text(new Rect(wpn.x + 18f, wpn.y + 8f, wpn.width - 36f, 30f), $"<b>{p.Weapons.StatusText.ToUpper()}</b>", UiKit.Label, Color.white);
            }
            string extras = $"Q heal ({inv.CountItem(Content.Medkit)})   ·   V kick";
            if (gm.HasFlashlight) extras += p.Flashlight.IsOn ? "   ·   F light ON" : "   ·   F light";
            UiKit.Text(new Rect(wpn.x + 18f, wpn.y + 48f, wpn.width - 36f, 26f), extras, UiKit.Small, UiKit.Dim);

            if (gm.GodMode) UiKit.Shadow(new Rect(24f, 180f, 300f, 26f), "[TEST] GOD MODE", UiKit.Small, UiKit.Amber);
        }

        /// <summary>Weight bar with markers at 40% (starts slowing) and 100% (overloaded); the bar ends at 150%.</summary>
        public static void DrawLoadBar(PlayerInventory inv, Rect r)
        {
            float ratio = inv.LoadRatio;
            Color colour = ratio > PlayerInventory.FullLoad ? UiKit.Red : ratio > PlayerInventory.LightLoad ? UiKit.Amber : UiKit.Green;
            UiKit.Text(new Rect(r.x, r.y - 22f, 200f, 22f), "LOAD", UiKit.Small, UiKit.Dim);
            UiKit.Text(new Rect(r.x, r.y - 22f, r.width, 22f),
                $"{inv.TotalWeight:0.0}/{inv.Bag.ComfortableWeight:0} kg  ·  speed {inv.SpeedMultiplier * 100f:0}%", UiKit.SmallRight, colour);
            UiKit.Bar(r, ratio / PlayerInventory.MaxLoad, colour, new Color(1f, 1f, 1f, 0.08f));
            float m1 = r.x + r.width * (PlayerInventory.LightLoad / PlayerInventory.MaxLoad);
            float m2 = r.x + r.width * (PlayerInventory.FullLoad / PlayerInventory.MaxLoad);
            UiKit.Rect(new Rect(m1 - 1f, r.y - 3f, 2f, r.height + 6f), new Color(1f, 1f, 1f, 0.7f));
            UiKit.Rect(new Rect(m2 - 1f, r.y - 3f, 2f, r.height + 6f), UiKit.Red);
            if (ratio > PlayerInventory.FullLoad)
                UiKit.Text(new Rect(r.x, r.y + r.height + 4f, r.width, 22f), "OVERLOADED: no sprint, loud steps", UiKit.Small, UiKit.Red);
        }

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
            if (label != null) UiKit.Shadow(new Rect(cx + 22f, cy - 38f, 220f, 24f), $"<b>{label}</b>", UiKit.Small, hc);
        }

        /// <summary>What you're looking at, and what E will do, as a card under the crosshair.</summary>
        private static void DrawInteraction(PlayerRefs p, float cx, float cy)
        {
            Interactable target = p.Interactor.Target;
            if (target == null || UIState.BagOpen) return;

            InteractionInfo info = p.Interactor.Info;
            bool hasDetails = !string.IsNullOrEmpty(info.Details);
            var r = new Rect(cx - 300f, cy + 40f, 600f, hasDetails ? 104f : 78f);
            UiKit.Card(r, info.Allowed ? UiKit.Amber : UiKit.Red);

            float y = r.y + 6f;
            UiKit.Text(new Rect(r.x + 18f, y, r.width - 36f, 30f), $"<b>{info.Title}</b>", UiKit.Label, Color.white);
            y += 30f;
            if (hasDetails)
            {
                UiKit.Text(new Rect(r.x + 18f, y, r.width - 36f, 26f), info.Details, UiKit.Small, UiKit.Dim);
                y += 26f;
            }

            if (info.Allowed)
            {
                bool hold = info.HoldSeconds > 0f;
                UiKit.KeyChip(new Rect(r.x + 18f, y + 2f, hold ? 82f : 30f, 28f), hold ? "HOLD E" : "E", UiKit.Amber);
                string action = info.Action;
                int colon = action.IndexOf(':');
                if (colon >= 0) action = action.Substring(colon + 1).Trim();
                UiKit.Text(new Rect(r.x + (hold ? 112f : 60f), y + 2f, r.width - 130f, 30f), action, UiKit.Label, UiKit.Amber);
            }
            else
            {
                UiKit.Text(new Rect(r.x + 18f, y + 2f, r.width - 36f, 30f), info.Reason ?? "Can't use this now", UiKit.Label, UiKit.Red);
            }

            float progress = p.Interactor.HoldProgress;
            if (progress > 0f) UiKit.Bar(new Rect(r.x + 4f, r.yMax - 5f, (r.width - 4f), 5f), progress, UiKit.Amber, new Color(0f, 0f, 0f, 0.4f));
        }

        private static void DrawToasts(float w)
        {
            float y = 110f;
            foreach (ToastMessage t in toasts)
            {
                float alpha = Mathf.Clamp01((t.Until - Time.unscaledTime) * 2f);
                var size = UiKit.Center.CalcSize(new GUIContent(t.Text));
                float tw = Mathf.Min(1100f, size.x + 48f);
                var r = new Rect(w / 2f - tw / 2f, y, tw, 38f);
                UiKit.Rect(r, new Color(0.03f, 0.03f, 0.04f, 0.7f * alpha));
                UiKit.Rect(new Rect(r.x, r.y, 4f, r.height), new Color(UiKit.Orange.r, UiKit.Orange.g, UiKit.Orange.b, alpha));
                UiKit.Text(r, t.Text, UiKit.Center, new Color(1f, 0.92f, 0.75f, alpha));
                y += 44f;
            }
        }

        // ---------- Overlays ----------

        private static Rect CentredPanel(float width, float height, string title)
        {
            float w = UiKit.Width, h = UiKit.Height;
            UiKit.Rect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.8f));
            var r = new Rect((w - width) / 2f, (h - height) / 2f, width, height);
            UiKit.Panel(r, title);
            return r;
        }

        private const string Controls =
            "<b>E</b> everything in the world  (tap: use, pick up, sell  ·  hold: harvest, land, launch)\n" +
            "<b>WASD</b> move  ·  <b>Mouse</b> look  ·  <b>Space</b> jump  ·  <b>C</b> crouch  ·  <b>Shift</b> sprint  ·  <b>Click</b> attack  ·  <b>R</b> reload\n" +
            "<b>V</b> kick  ·  <b>Q</b> heal  ·  <b>Tab</b> bag  ·  <b>G</b> drop (hold: drop all loot)  ·  <b>1-4</b> hotbar  ·  <b>F</b> flashlight  ·  <b>Esc</b> pause";

        private const string TestKeys =
            "TEST KEYS:  F5 next time of day  ·  F6 +100 credits  ·  F7 god mode  ·  F8 rare creature  ·  F9 free Boss Lure  ·  F10 art style";

        private static void DrawBriefing(GameManager gm)
        {
            Rect p = CentredPanel(1180f, 900f, "CONTRACT BRIEFING");
            UiKit.Text(new Rect(p.x, p.y + 76f, p.width, 100f), "HAZARD PAY", UiKit.BigTitle, Color.white);
            UiKit.Text(new Rect(p.x, p.y + 170f, p.width, 30f), "Prototype v0.3  ·  single player  ·  Scrapyard Moon", UiKit.Center, UiKit.Dim);

            string body =
                $"You are in orbit above Scrapyard Moon with a knife and 0 credits.\n" +
                $"Your contract: pay <color=#5CFF8C><b>{gm.Quota} credits</b></color> within <b>{gm.DaysPerCycle} days</b>, or be ejected into space.\n\n" +
                "<b>1.</b> Hold <b>E</b> on the launch lever by the door to land.\n" +
                "<b>2.</b> Kill creatures. Their <color=#59FFE6>glowing weak points</color> open when they rear up to attack: sidestep, then hit the glow.\n" +
                "<b>3.</b> Hold <b>E</b> on a carcass to harvest it. Your bag has slots and weight: heavy means slow.\n" +
                "<b>4.</b> Back in the ship: <b>E</b> on the deposit chute sells everything. <b>E</b> on the store terminal buys gear.\n" +
                "<b>5.</b> Night pays 50% more, but packs hunt you. Be aboard when the ship launches at 04:00.\n" +
                "<b>6.</b> Buy a Boss Lure, hold <b>E</b> at the summoning site (north) at night, and kill the Burrow Mother.";
            UiKit.Text(new Rect(p.x + 60f, p.y + 220f, p.width - 120f, 420f), body, UiKit.Label, Color.white);
            UiKit.Text(new Rect(p.x + 60f, p.y + 620f, p.width - 120f, 100f), Controls, UiKit.Small, UiKit.Green);
            UiKit.Text(new Rect(p.x + 60f, p.y + 730f, p.width - 120f, 30f), TestKeys, UiKit.Small, UiKit.Amber);

            if (GUI.Button(new Rect(p.x + p.width / 2f - 170f, p.y + 800f, 340f, 64f), "START CONTRACT  (Enter)", UiKit.Button)) gm.BeginRun();
        }

        private void DrawPause(GameManager gm)
        {
            Rect p = CentredPanel(1100f, 720f, "PAUSED");
            UiKit.Text(new Rect(p.x + 50f, p.y + 90f, p.width - 100f, 100f), Controls, UiKit.Small, Color.white);
            UiKit.Text(new Rect(p.x + 50f, p.y + 200f, p.width - 100f, 30f), TestKeys, UiKit.Small, UiKit.Amber);

            float bx = p.x + p.width / 2f - 170f;
            if (GUI.Button(new Rect(bx, p.y + 270f, 340f, 58f), "RESUME  (Esc)", UiKit.Button)) TogglePause();
            if (GUI.Button(new Rect(bx, p.y + 340f, 340f, 58f), "SETTINGS", UiKit.Button)) showSettings = true;
            if (GUI.Button(new Rect(bx, p.y + 410f, 340f, 58f), "UNSTUCK", UiKit.Button))
            {
                gm.Unstuck();
                TogglePause();
            }
            if (GUI.Button(new Rect(bx, p.y + 480f, 340f, 58f), "RESTART RUN", UiKit.Button)) gm.Restart();
            if (GUI.Button(new Rect(bx, p.y + 550f, 340f, 58f), "QUIT", UiKit.Button)) Quit();
        }

        private void DrawSettings()
        {
            Rect p = CentredPanel(940f, 800f, "SETTINGS");
            float lx = p.x + 60f, sx = p.x + 400f, sw = 340f, row = p.y + 100f;
            Settings.MouseSensitivity = Slider(lx, sx, sw, ref row, "Mouse sensitivity", Settings.MouseSensitivity, 0.02f, 0.6f, "0.000");
            Settings.FieldOfView = Slider(lx, sx, sw, ref row, "Field of view", Settings.FieldOfView, 60f, 110f, "0");
            Settings.MasterVolume = Slider(lx, sx, sw, ref row, "Master volume", Settings.MasterVolume, 0f, 1f, "0%");
            Settings.EffectsVolume = Slider(lx, sx, sw, ref row, "Effects volume", Settings.EffectsVolume, 0f, 1f, "0%");
            Settings.InvertY = Toggle(lx, sx, ref row, "Invert mouse Y", Settings.InvertY);
            Settings.ScreenShake = Toggle(lx, sx, ref row, "Screen shake", Settings.ScreenShake);
            Settings.Fullscreen = Toggle(lx, sx, ref row, "Fullscreen", Settings.Fullscreen);

            UiKit.Text(new Rect(lx, row, 300f, 32f), "Graphics quality", UiKit.Label, Color.white);
            string[] names = QualitySettings.names;
            int q = QualitySettings.GetQualityLevel();
            if (GUI.Button(new Rect(sx, row - 4f, 50f, 42f), "<", UiKit.Button)) Settings.Quality = q - 1;
            UiKit.Text(new Rect(sx + 56f, row, 228f, 34f), names.Length > 0 ? names[Mathf.Clamp(q, 0, names.Length - 1)] : "-", UiKit.Center, UiKit.Green);
            if (GUI.Button(new Rect(sx + 290f, row - 4f, 50f, 42f), ">", UiKit.Button)) Settings.Quality = q + 1;
            row += 76f;

            if (GUI.Button(new Rect(p.x + p.width / 2f - 170f, row, 340f, 58f), "BACK  (Esc)", UiKit.Button)) CloseSettings();
        }

        private static float Slider(float lx, float sx, float sw, ref float row, string label, float value, float min, float max, string format)
        {
            UiKit.Text(new Rect(lx, row, 320f, 32f), label, UiKit.Label, Color.white);
            UiKit.Rect(new Rect(sx, row + 16f, sw, 3f), new Color(1f, 1f, 1f, 0.15f));
            float result = GUI.HorizontalSlider(new Rect(sx, row + 10f, sw, 20f), value, min, max);
            string shown = format.EndsWith("%") ? (result * 100f).ToString("0") + "%" : result.ToString(format);
            UiKit.Text(new Rect(sx + sw + 20f, row, 120f, 32f), shown, UiKit.Label, UiKit.Green);
            row += 58f;
            return result;
        }

        private static bool Toggle(float lx, float sx, ref float row, string label, bool value)
        {
            UiKit.Text(new Rect(lx, row, 320f, 32f), label, UiKit.Label, Color.white);
            bool result = value;
            if (GUI.Button(new Rect(sx, row - 4f, 170f, 42f), value ? "<color=#5CFF8C>ON</color>" : "OFF", UiKit.Button)) result = !value;
            row += 58f;
            return result;
        }

        private static void DrawGameOver(GameManager gm)
        {
            Rect p = CentredPanel(1040f, 680f, "CONTRACT TERMINATED");
            UiKit.Text(new Rect(p.x, p.y + 80f, p.width, 110f), "EJECTED", UiKit.BigTitle, UiKit.Red);
            UiKit.Text(new Rect(p.x, p.y + 190f, p.width, 34f), gm.GameOverReason, UiKit.Center, Color.white);
            UiKit.Text(new Rect(p.x, p.y + 226f, p.width, 30f), "\"The Company thanks you for your service.\"", UiKit.Center, UiKit.Dim);
            DrawStats(gm, p.x, p.y + 290f, p.width);
            if (GUI.Button(new Rect(p.x + p.width / 2f - 170f, p.y + 590f, 340f, 58f), "NEW CONTRACT  (Enter)", UiKit.Button)) gm.Restart();
        }

        private static void DrawVictory(GameManager gm)
        {
            Rect p = CentredPanel(1040f, 700f, "CONTRACT COMPLETE");
            UiKit.Text(new Rect(p.x, p.y + 80f, p.width, 70f), "PROTOTYPE COMPLETE", UiKit.Title, UiKit.Green);
            UiKit.Text(new Rect(p.x + 60f, p.y + 150f, p.width - 120f, 70f),
                "You killed the Burrow Mother and paid for passage to Fungal Swamp.\nPlanet 2 isn't built yet: this is where the prototype ends.",
                UiKit.Center, Color.white);
            DrawStats(gm, p.x, p.y + 260f, p.width);
            if (GUI.Button(new Rect(p.x + p.width / 2f - 360f, p.y + 600f, 340f, 58f), "KEEP PLAYING", UiKit.Button)) gm.ContinueAfterVictory();
            if (GUI.Button(new Rect(p.x + p.width / 2f + 20f, p.y + 600f, 340f, 58f), "NEW CONTRACT", UiKit.Button)) gm.Restart();
        }

        private static void DrawStats(GameManager gm, float x, float y, float pw)
        {
            Progression.GetLevel(gm.Balance, out int level, out _, out _);
            string[] labels = { "Days survived", "Quota cycles met", "Creatures killed", "Credits earned", "XP this run", "Rank" };
            string[] values =
            {
                gm.DaysSurvived.ToString(), (gm.Cycle - 1).ToString(), gm.Kills.ToString(), gm.TotalEarned.ToString(),
                gm.XpThisRun.ToString(), $"Level {level}, {Progression.Rank(level)}"
            };
            for (int i = 0; i < labels.Length; i++)
            {
                UiKit.Text(new Rect(x + pw / 2f - 260f, y + i * 42f, 260f, 34f), labels[i], UiKit.Mono, UiKit.Dim);
                UiKit.Text(new Rect(x + pw / 2f, y + i * 42f, 260f, 34f), values[i], UiKit.MonoRight, UiKit.Green);
            }
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
