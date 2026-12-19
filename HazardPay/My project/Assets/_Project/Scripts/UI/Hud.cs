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
            if (toasts.Count > 5) toasts.RemoveAt(0);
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
            if (Time.unscaledTime < damageFlashUntil) UiKit.Rect(new Rect(0, 0, w, h), new Color(0.8f, 0f, 0f, 0.28f));

            switch (gm.State)
            {
                case RunState.Briefing: DrawBriefing(gm); return;
                case RunState.GameOver: DrawGameOver(gm); return;
                case RunState.Victory: DrawVictory(gm); return;
            }

            if (!UIState.TerminalOpen) DrawHud(gm, gm.Player);
            if (gm.PlayerDeadThisDay)
            {
                UiKit.Rect(new Rect(0, 0, w, h), new Color(0.3f, 0f, 0f, 0.55f));
                UiKit.Shadow(new Rect(0, h / 2f - 120f, w, 100f), "YOU DIED", UiKit.BigTitle, UiKit.Red);
                UiKit.Shadow(new Rect(0, h / 2f, w, 40f), "Your cargo is lost. The ship is launching...", UiKit.Center, Color.white);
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

            // Crosshair.
            if (!UIState.BagOpen)
            {
                Color cross = new Color(1f, 1f, 1f, 0.9f);
                UiKit.Rect(new Rect(cx - 11f, cy - 1f, 7f, 2f), cross);
                UiKit.Rect(new Rect(cx + 4f, cy - 1f, 7f, 2f), cross);
                UiKit.Rect(new Rect(cx - 1f, cy - 11f, 2f, 7f), cross);
                UiKit.Rect(new Rect(cx - 1f, cy + 4f, 2f, 7f), cross);
            }
            DrawHitmarker(cx, cy);

            // Pinned by a Lurker.
            if (p.Movement.Pinned && Creature.Grabbing != null)
            {
                UiKit.Shadow(new Rect(0f, cy - 140f, w, 60f), "PINNED!", UiKit.Title, UiKit.Red);
                UiKit.Shadow(new Rect(0f, cy - 90f, w, 30f), $"Mash E to break free ({Creature.Grabbing.MashesLeft})   or   V to kick", UiKit.Center, Color.white);
            }

            DrawInteraction(p, cx, cy);

            // Health, stamina, load (top left).
            UiKit.Shadow(new Rect(30f, 24f, 300f, 26f), $"HEALTH  {p.Health.Current:0}", UiKit.Small, Color.white);
            UiKit.Bar(new Rect(30f, 48f, 280f, 12f), p.Health.Current / p.Health.Max, UiKit.Red, new Color(0f, 0f, 0f, 0.5f));
            UiKit.Shadow(new Rect(30f, 66f, 300f, 26f), "STAMINA", UiKit.Small, Color.white);
            UiKit.Bar(new Rect(30f, 90f, 280f, 8f), p.Movement.Stamina / 100f, UiKit.Amber, new Color(0f, 0f, 0f, 0.5f));
            DrawLoadBar(inv, new Rect(30f, 110f, 280f, 10f));
            UiKit.Shadow(new Rect(30f, 152f, 400f, 24f),
                $"BAG {inv.UsedSlots}/{inv.Bag.Slots} slots · {inv.SellableValue} cr      Tab: open bag", UiKit.Small, UiKit.Dim);
            if (gm.GodMode) UiKit.Shadow(new Rect(30f, 176f, 300f, 26f), "[TEST] GOD MODE", UiKit.Small, UiKit.Amber);

            // Clock (top centre).
            string clock;
            Color clockColour = Color.white;
            if (gm.State == RunState.Landed)
            {
                DayCycle dc = gm.DayCycle;
                clock = $"DAY {gm.Day}/{gm.DaysPerCycle}    {dc.ClockText}    {dc.Phase.ToString().ToUpper()}";
                if (dc.Phase == DayPhase.Night) clockColour = new Color(0.6f, 0.7f, 1f);
                if (dc.Phase == DayPhase.Dusk) clockColour = UiKit.Amber;
                if (dc.TimeUntilLaunch < 60f)
                {
                    clock += $"    LAUNCH IN {dc.TimeUntilLaunch:0}s";
                    clockColour = UiKit.Red;
                }
            }
            else
            {
                clock = $"IN ORBIT    DAY {gm.Day}/{gm.DaysPerCycle}    Hold E on the launch lever to land";
            }
            UiKit.Shadow(new Rect(0f, 20f, w, 30f), clock, UiKit.Center, clockColour);

            // Credits, quota, rank (top right).
            Progression.GetLevel(gm.Balance, out int level, out int into, out int next);
            float rx = w - 430f;
            UiKit.Shadow(new Rect(rx, 24f, 400f, 26f), $"CREDITS  {gm.Credits}", UiKit.Right, UiKit.Green);
            Color quotaColour = gm.QuotaPaid >= gm.Quota ? UiKit.Green : Color.white;
            UiKit.Shadow(new Rect(rx, 50f, 400f, 26f), $"QUOTA  {gm.QuotaPaid} / {gm.Quota}   ({gm.DaysLeft} days left)", UiKit.Right, quotaColour);
            UiKit.Bar(new Rect(w - 290f, 80f, 260f, 8f), gm.QuotaPaid / (float)gm.Quota, UiKit.Green, new Color(0f, 0f, 0f, 0.5f));
            UiKit.Shadow(new Rect(rx, 94f, 400f, 26f), $"LV {level} {Progression.Rank(level)}  ({into}/{next} XP)", UiKit.Right, UiKit.Dim);

            // Hotbar (bottom centre).
            const float slotW = 130f, slotH = 64f, gap = 8f;
            int n = inv.Hotbar.Count;
            float total = n * slotW + (n - 1) * gap;
            float x0 = cx - total / 2f, y0 = h - slotH - 30f;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x0 + i * (slotW + gap), y0, slotW, slotH);
                InventoryEntry e = inv.Hotbar[i];
                bool selected = i == inv.SelectedIndex && !inv.HandsFull;
                UiKit.Rect(r, new Color(0f, 0f, 0f, selected ? 0.7f : 0.45f));
                UiKit.Border(r, selected ? UiKit.Amber : new Color(1f, 1f, 1f, 0.25f), selected ? 3f : 1f);
                UiKit.Text(new Rect(r.x + 6f, r.y + 3f, 20f, 20f), (i + 1).ToString(), UiKit.Small, UiKit.Dim);
                if (e == null) continue;
                UiKit.Text(new Rect(r.x + 6f, r.y + 22f, slotW - 10f, 40f), e.Name, UiKit.Small, e.IsWeapon ? UiKit.Green : Color.white);
                if (!e.IsWeapon && e.Count > 1) UiKit.Text(new Rect(r.x, r.y + 3f, slotW - 8f, 20f), "x" + e.Count, UiKit.SmallRight, Color.white);
            }

            if (inv.HandsFull)
            {
                var r = new Rect(cx - 330f, y0 - 50f, 660f, 38f);
                UiKit.Rect(r, new Color(0f, 0f, 0f, 0.6f));
                UiKit.Border(r, UiKit.Amber, 2f);
                UiKit.Text(r, $"BOTH HANDS: {inv.Hands.Item.displayName} ({inv.Hands.Value} cr)   G to drop", UiKit.Center, UiKit.Amber);
            }

            // Selected weapon or item (bottom right).
            UiKit.Shadow(new Rect(w - 630f, h - 60f, 600f, 30f), p.Weapons.StatusText, UiKit.Right, Color.white);
            string extras = "V kick";
            if (gm.HasFlashlight) extras = (p.Flashlight.IsOn ? "FLASHLIGHT ON (F)" : "FLASHLIGHT OFF (F)") + "    " + extras;
            UiKit.Shadow(new Rect(w - 630f, h - 88f, 600f, 26f), extras, UiKit.Right, UiKit.Dim);
        }

        /// <summary>Weight bar with markers at 40% (starts slowing) and 100% (overloaded); the bar ends at 150%.</summary>
        public static void DrawLoadBar(PlayerInventory inv, Rect r)
        {
            float ratio = inv.LoadRatio;
            float fill = ratio / PlayerInventory.MaxLoad;
            Color colour = ratio > PlayerInventory.FullLoad ? UiKit.Red : ratio > PlayerInventory.LightLoad ? UiKit.Amber : UiKit.Green;
            UiKit.Bar(r, fill, colour, new Color(0f, 0f, 0f, 0.5f));
            float m1 = r.x + r.width * (PlayerInventory.LightLoad / PlayerInventory.MaxLoad);
            float m2 = r.x + r.width * (PlayerInventory.FullLoad / PlayerInventory.MaxLoad);
            UiKit.Rect(new Rect(m1 - 1f, r.y - 3f, 2f, r.height + 6f), Color.white);
            UiKit.Rect(new Rect(m2 - 1f, r.y - 3f, 2f, r.height + 6f), UiKit.Red);

            string state = ratio > PlayerInventory.FullLoad ? "OVERLOADED: no sprint, loud steps" : ratio > PlayerInventory.LightLoad ? "heavy" : "light";
            UiKit.Shadow(new Rect(r.x, r.y + r.height + 4f, 500f, 24f),
                $"LOAD {inv.TotalWeight:0.0}/{inv.Bag.ComfortableWeight:0} kg · SPEED {inv.SpeedMultiplier * 100f:0}% · {state}",
                UiKit.Small, colour);
        }

        private void DrawHitmarker(float cx, float cy)
        {
            if (Time.unscaledTime >= hitUntil) return;
            Color hc = lastHit.Killed ? UiKit.Red
                : lastHit.Zone == HitZone.Weak ? UiKit.Amber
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
            if (label != null) UiKit.Shadow(new Rect(cx + 20f, cy - 36f, 200f, 22f), label, UiKit.Small, hc);
        }

        private static void DrawInteraction(PlayerRefs p, float cx, float cy)
        {
            Interactable target = p.Interactor.Target;
            if (target == null || UIState.BagOpen) return;

            InteractionInfo info = p.Interactor.Info;
            float y = cy + 36f;
            UiKit.Shadow(new Rect(cx - 450f, y, 900f, 30f), $"<b>{info.Title}</b>", UiKit.Center, Color.white);
            y += 26f;
            if (!string.IsNullOrEmpty(info.Details))
            {
                UiKit.Shadow(new Rect(cx - 450f, y, 900f, 26f), info.Details, UiKit.SmallCenter, UiKit.Dim);
                y += 24f;
            }
            if (info.Allowed) UiKit.Shadow(new Rect(cx - 450f, y, 900f, 28f), info.Action, UiKit.Center, UiKit.Amber);
            else UiKit.Shadow(new Rect(cx - 450f, y, 900f, 28f), info.Reason ?? "Can't use this now", UiKit.Center, UiKit.Red);

            float progress = p.Interactor.HoldProgress;
            if (progress > 0f) UiKit.Bar(new Rect(cx - 120f, y + 32f, 240f, 8f), progress, UiKit.Amber, new Color(0f, 0f, 0f, 0.6f));
        }

        private static void DrawToasts(float w)
        {
            float y = 70f;
            foreach (ToastMessage t in toasts)
            {
                float alpha = Mathf.Clamp01(t.Until - Time.unscaledTime);
                UiKit.Shadow(new Rect(w / 2f - 500f, y, 1000f, 30f), t.Text, UiKit.Center, new Color(1f, 0.92f, 0.6f, alpha));
                y += 32f;
            }
        }

        // ---------- Overlays ----------

        private static void Panel(out float x, out float y, out float pw, float width = 1100f, float height = 880f)
        {
            float w = UiKit.Width, h = UiKit.Height;
            UiKit.Rect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, 0.82f));
            x = (w - width) / 2f;
            y = (h - height) / 2f;
            pw = width;
            UiKit.Rect(new Rect(x, y, width, height), new Color(0.02f, 0.05f, 0.03f, 0.95f));
            UiKit.Border(new Rect(x, y, width, height), UiKit.Green, 2f);
        }

        private const string Controls =
            "E: everything in the world (tap = use/pick up/sell, hold = harvest/buy/land/launch)\n" +
            "WASD move · Mouse look · Space jump · C crouch · Shift sprint · Left click attack · R reload\n" +
            "V kick · Q heal · Tab bag · G drop (hold G: drop all loot) · 1-4 hotbar · F flashlight · Esc pause";

        private const string TestKeys =
            "TEST KEYS:  F5 skip to next time of day · F6 +100 credits · F7 god mode\n" +
            "            F8 spawn a rare creature · F9 free Boss Lure · F10 next art style";

        private static void DrawBriefing(GameManager gm)
        {
            Panel(out float x, out float y, out float pw);
            UiKit.Text(new Rect(x, y + 30f, pw, 90f), "HAZARD PAY", UiKit.BigTitle, UiKit.Green);
            UiKit.Text(new Rect(x, y + 115f, pw, 30f), "Playable prototype v0.2 · single player · Scrapyard Moon", UiKit.Center, UiKit.Dim);

            string body =
                $"The Company has parked you in orbit above Scrapyard Moon with a knife and 0 credits.\n" +
                $"Your contract: pay <b>{gm.Quota} credits</b> within <b>{gm.DaysPerCycle} days</b>, or be ejected into space.\n\n" +
                "<b>HOW TO PLAY</b>  (E does everything in the world)\n" +
                "1. Hold E on the launch lever by the door to land.\n" +
                "2. Kill creatures. Their glowing weak points open when they rear up to attack:\n" +
                "   sidestep the attack, then hit the glow. Armour plates shrug off damage.\n" +
                "3. Hold E on a carcass to harvest it into your bag. Bags have slots AND weight:\n" +
                "   the heavier you are, the slower you move. Overloaded = no sprint, loud steps.\n" +
                "4. Back in the ship: E on the deposit chute sells everything. E on the store terminal\n" +
                "   to buy gear (one click per item). The wall monitor always shows your quota.\n" +
                "5. Night: loot is worth 50% more, but packs hunt you and Lurkers ambush from pipes.\n" +
                "   Be inside when the ship launches at 04:00, or lose everything you carry.\n" +
                "6. Buy a Boss Lure, hold E at the summoning site (north) at night, kill the Burrow Mother.";
            UiKit.Text(new Rect(x + 60f, y + 165f, pw - 120f, 470f), body, UiKit.Label, Color.white);
            UiKit.Text(new Rect(x + 60f, y + 640f, pw - 120f, 80f), Controls, UiKit.Small, UiKit.Green);
            UiKit.Text(new Rect(x + 60f, y + 715f, pw - 120f, 50f), TestKeys, UiKit.Small, UiKit.Amber);

            if (GUI.Button(new Rect(x + pw / 2f - 160f, y + 790f, 320f, 56f), "START  (Enter)", UiKit.Button)) gm.BeginRun();
        }

        private void DrawPause(GameManager gm)
        {
            Panel(out float x, out float y, out float pw, 960f, 700f);
            UiKit.Text(new Rect(x, y + 30f, pw, 60f), "PAUSED", UiKit.Title, UiKit.Green);
            UiKit.Text(new Rect(x + 40f, y + 100f, pw - 80f, 90f), Controls, UiKit.Small, Color.white);
            UiKit.Text(new Rect(x + 40f, y + 190f, pw - 80f, 60f), TestKeys, UiKit.Small, UiKit.Amber);

            float bx = x + pw / 2f - 160f;
            if (GUI.Button(new Rect(bx, y + 280f, 320f, 56f), "RESUME  (Esc)", UiKit.Button)) TogglePause();
            if (GUI.Button(new Rect(bx, y + 344f, 320f, 56f), "SETTINGS", UiKit.Button)) showSettings = true;
            if (GUI.Button(new Rect(bx, y + 408f, 320f, 56f), "UNSTUCK", UiKit.Button))
            {
                gm.Unstuck();
                TogglePause();
            }
            if (GUI.Button(new Rect(bx, y + 472f, 320f, 56f), "RESTART RUN", UiKit.Button)) gm.Restart();
            if (GUI.Button(new Rect(bx, y + 536f, 320f, 56f), "QUIT", UiKit.Button)) Quit();
        }

        private void DrawSettings()
        {
            Panel(out float x, out float y, out float pw, 900f, 760f);
            UiKit.Text(new Rect(x, y + 30f, pw, 60f), "SETTINGS", UiKit.Title, UiKit.Green);

            float lx = x + 60f, sx = x + 380f, sw = 360f, row = y + 120f;
            Settings.MouseSensitivity = Slider(lx, sx, sw, ref row, "Mouse sensitivity", Settings.MouseSensitivity, 0.02f, 0.6f, "0.000");
            Settings.FieldOfView = Slider(lx, sx, sw, ref row, "Field of view", Settings.FieldOfView, 60f, 110f, "0");
            Settings.MasterVolume = Slider(lx, sx, sw, ref row, "Master volume", Settings.MasterVolume, 0f, 1f, "0%");
            Settings.EffectsVolume = Slider(lx, sx, sw, ref row, "Effects volume", Settings.EffectsVolume, 0f, 1f, "0%");
            Settings.InvertY = Toggle(lx, sx, ref row, "Invert mouse Y", Settings.InvertY);
            Settings.ScreenShake = Toggle(lx, sx, ref row, "Screen shake", Settings.ScreenShake);
            Settings.Fullscreen = Toggle(lx, sx, ref row, "Fullscreen", Settings.Fullscreen);

            UiKit.Text(new Rect(lx, row, 300f, 30f), "Graphics quality", UiKit.Label, Color.white);
            string[] names = QualitySettings.names;
            int q = QualitySettings.GetQualityLevel();
            if (GUI.Button(new Rect(sx, row - 4f, 50f, 40f), "<", UiKit.Button)) Settings.Quality = q - 1;
            UiKit.Text(new Rect(sx + 60f, row, 240f, 30f), names.Length > 0 ? names[Mathf.Clamp(q, 0, names.Length - 1)] : "-", UiKit.Center, UiKit.Green);
            if (GUI.Button(new Rect(sx + 310f, row - 4f, 50f, 40f), ">", UiKit.Button)) Settings.Quality = q + 1;
            row += 70f;

            if (GUI.Button(new Rect(x + pw / 2f - 160f, row, 320f, 56f), "BACK  (Esc)", UiKit.Button)) CloseSettings();
        }

        private static float Slider(float lx, float sx, float sw, ref float row, string label, float value, float min, float max, string format)
        {
            UiKit.Text(new Rect(lx, row, 300f, 30f), label, UiKit.Label, Color.white);
            float result = GUI.HorizontalSlider(new Rect(sx, row + 10f, sw, 20f), value, min, max);
            string shown = format.EndsWith("%") ? (result * 100f).ToString("0") + "%" : result.ToString(format);
            UiKit.Text(new Rect(sx + sw + 20f, row, 120f, 30f), shown, UiKit.Label, UiKit.Green);
            row += 56f;
            return result;
        }

        private static bool Toggle(float lx, float sx, ref float row, string label, bool value)
        {
            UiKit.Text(new Rect(lx, row, 300f, 30f), label, UiKit.Label, Color.white);
            bool result = value;
            if (GUI.Button(new Rect(sx, row - 4f, 160f, 40f), value ? "<b>ON</b>" : "OFF", UiKit.Button)) result = !value;
            row += 56f;
            return result;
        }

        private static void DrawGameOver(GameManager gm)
        {
            Panel(out float x, out float y, out float pw, 1000f, 640f);
            UiKit.Text(new Rect(x, y + 40f, pw, 100f), "EJECTED", UiKit.BigTitle, UiKit.Red);
            UiKit.Text(new Rect(x, y + 150f, pw, 40f), gm.GameOverReason, UiKit.Center, Color.white);
            UiKit.Text(new Rect(x, y + 190f, pw, 40f), "The Company thanks you for your service.", UiKit.Center, UiKit.Dim);
            DrawStats(gm, x, y + 260f, pw);
            if (GUI.Button(new Rect(x + pw / 2f - 160f, y + 540f, 320f, 56f), "NEW RUN  (Enter)", UiKit.Button)) gm.Restart();
        }

        private static void DrawVictory(GameManager gm)
        {
            Panel(out float x, out float y, out float pw, 1000f, 660f);
            UiKit.Text(new Rect(x, y + 40f, pw, 100f), "PROTOTYPE COMPLETE", UiKit.Title, UiKit.Green);
            UiKit.Text(new Rect(x + 60f, y + 120f, pw - 120f, 80f),
                "You killed the Burrow Mother and paid for passage to Fungal Swamp.\nPlanet 2 isn't built yet: this is where the prototype ends.",
                UiKit.Center, Color.white);
            DrawStats(gm, x, y + 240f, pw);
            if (GUI.Button(new Rect(x + pw / 2f - 340f, y + 560f, 320f, 56f), "KEEP PLAYING", UiKit.Button)) gm.ContinueAfterVictory();
            if (GUI.Button(new Rect(x + pw / 2f + 20f, y + 560f, 320f, 56f), "NEW RUN", UiKit.Button)) gm.Restart();
        }

        private static void DrawStats(GameManager gm, float x, float y, float pw)
        {
            Progression.GetLevel(gm.Balance, out int level, out _, out _);
            string stats =
                $"Days survived      {gm.DaysSurvived}\n" +
                $"Quota cycles met   {gm.Cycle - 1}\n" +
                $"Creatures killed   {gm.Kills}\n" +
                $"Credits earned     {gm.TotalEarned}\n" +
                $"XP this run        {gm.XpThisRun}\n" +
                $"Rank               Level {level}, {Progression.Rank(level)}";
            UiKit.Text(new Rect(x + pw / 2f - 230f, y, 460f, 240f), stats, UiKit.Label, UiKit.Green);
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
