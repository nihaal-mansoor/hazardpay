using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// On-screen HUD and full-screen overlays (briefing, pause, death, game over, victory).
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
        private bool hitKill, hitWeak;

        private void Awake()
        {
            Instance = this;
            toasts.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void Toast(string text, float seconds = 3f)
        {
            toasts.Add(new ToastMessage { Text = text, Until = Time.unscaledTime + seconds });
            if (toasts.Count > 5) toasts.RemoveAt(0);
        }

        public static void Hitmarker(bool kill, bool weak)
        {
            if (Instance == null) return;
            Instance.hitUntil = Time.unscaledTime + (kill ? 0.3f : 0.15f);
            Instance.hitKill = kill;
            Instance.hitWeak = weak;
            if (kill) Sfx.Play2D(Sfx.Kill, 0.7f);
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
                else if (gm.State == RunState.Orbit || gm.State == RunState.Landed) TogglePause();
            }

            if (kb != null && kb.enterKey.wasPressedThisFrame)
            {
                if (gm.State == RunState.Briefing) gm.BeginRun();
                else if (gm.State == RunState.GameOver) gm.Restart();
            }

            bool lockCursor = !UIState.AnyMenuOpen;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;

            toasts.RemoveAll(t => Time.unscaledTime > t.Until);
        }

        private static void TogglePause()
        {
            UIState.Paused = !UIState.Paused;
            Time.timeScale = UIState.Paused ? 0f : 1f;
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            UiKit.Begin();
            GUI.depth = 1;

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
            if (UIState.Paused) DrawPause(gm);
        }

        private void DrawHud(GameManager gm, PlayerRefs p)
        {
            float w = UiKit.Width, h = UiKit.Height;
            float cx = w / 2f, cy = h / 2f;

            // Crosshair.
            Color cross = new Color(1f, 1f, 1f, 0.9f);
            UiKit.Rect(new Rect(cx - 11f, cy - 1f, 7f, 2f), cross);
            UiKit.Rect(new Rect(cx + 4f, cy - 1f, 7f, 2f), cross);
            UiKit.Rect(new Rect(cx - 1f, cy - 11f, 2f, 7f), cross);
            UiKit.Rect(new Rect(cx - 1f, cy + 4f, 2f, 7f), cross);

            if (Time.unscaledTime < hitUntil)
            {
                Color hc = hitKill ? UiKit.Red : hitWeak ? UiKit.Amber : Color.white;
                Matrix4x4 saved = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(cx * UiKit.Scale, cy * UiKit.Scale));
                float len = hitKill ? 12f : 9f;
                UiKit.Rect(new Rect(cx - 8f - len, cy - 1.5f, len, 3f), hc);
                UiKit.Rect(new Rect(cx + 8f, cy - 1.5f, len, 3f), hc);
                UiKit.Rect(new Rect(cx - 1.5f, cy - 8f - len, 3f, len), hc);
                UiKit.Rect(new Rect(cx - 1.5f, cy + 8f, 3f, len), hc);
                GUI.matrix = saved;
            }

            // Interaction prompt.
            string prompt = p.Interactor.CurrentPrompt;
            if (!string.IsNullOrEmpty(prompt))
                UiKit.Shadow(new Rect(cx - 400f, cy + 40f, 800f, 30f), prompt, UiKit.Center, Color.white);

            // Health, stamina, load (top left).
            UiKit.Shadow(new Rect(30f, 24f, 300f, 26f), $"HEALTH  {p.Health.Current:0}", UiKit.Small, Color.white);
            UiKit.Bar(new Rect(30f, 48f, 260f, 12f), p.Health.Current / p.Health.Max, UiKit.Red, new Color(0f, 0f, 0f, 0.5f));
            UiKit.Shadow(new Rect(30f, 66f, 300f, 26f), "STAMINA", UiKit.Small, Color.white);
            UiKit.Bar(new Rect(30f, 90f, 260f, 8f), p.Movement.Stamina / 100f, UiKit.Amber, new Color(0f, 0f, 0f, 0.5f));
            float speed = p.Inventory.SpeedMultiplier;
            UiKit.Shadow(new Rect(30f, 106f, 400f, 26f), $"LOAD {p.Inventory.TotalWeight:0.0} kg   SPEED {speed * 100f:0}%",
                UiKit.Small, speed < 0.8f ? UiKit.Amber : UiKit.Dim);
            if (gm.GodMode) UiKit.Shadow(new Rect(30f, 130f, 300f, 26f), "[TEST] GOD MODE", UiKit.Small, UiKit.Amber);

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
                clock = $"IN ORBIT    DAY {gm.Day}/{gm.DaysPerCycle}    Use the terminal to land";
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

            // Backpack slots (bottom centre).
            PlayerInventory inv = p.Inventory;
            int n = inv.Slots.Count;
            const float slotW = 120f, slotH = 64f, gap = 8f;
            float total = n * slotW + (n - 1) * gap;
            float x0 = cx - total / 2f, y0 = h - slotH - 30f;
            for (int i = 0; i < n; i++)
            {
                var r = new Rect(x0 + i * (slotW + gap), y0, slotW, slotH);
                InventoryEntry e = inv.Slots[i];
                bool selected = i == inv.SelectedIndex && !inv.HandsFull;
                UiKit.Rect(r, new Color(0f, 0f, 0f, selected ? 0.7f : 0.45f));
                UiKit.Border(r, selected ? UiKit.Amber : new Color(1f, 1f, 1f, 0.25f), selected ? 3f : 1f);
                UiKit.Text(new Rect(r.x + 6f, r.y + 3f, 20f, 20f), (i + 1).ToString(), UiKit.Small, UiKit.Dim);
                if (e == null) continue;
                string name = e.IsWeapon ? e.Weapon.displayName : e.Item.displayName;
                UiKit.Text(new Rect(r.x + 6f, r.y + 20f, slotW - 10f, 44f), name, UiKit.Small, e.IsWeapon ? UiKit.Green : Color.white);
                if (!e.IsWeapon && e.Count > 1)
                    UiKit.Text(new Rect(r.x, r.y + 3f, slotW - 8f, 20f), "x" + e.Count, new GUIStyle(UiKit.Small) { alignment = TextAnchor.UpperRight }, Color.white);
            }

            if (inv.HandsFull)
            {
                string carry = $"BOTH HANDS: {inv.Hands.Item.displayName} ({inv.Hands.Value} cr)   G to drop";
                var r = new Rect(cx - 330f, y0 - 50f, 660f, 38f);
                UiKit.Rect(r, new Color(0f, 0f, 0f, 0.6f));
                UiKit.Border(r, UiKit.Amber, 2f);
                UiKit.Text(r, carry, UiKit.Center, UiKit.Amber);
            }

            // Selected weapon or item (bottom right).
            UiKit.Shadow(new Rect(w - 630f, h - 60f, 600f, 30f), p.Weapons.StatusText, UiKit.Right, Color.white);
            if (gm.HasFlashlight)
                UiKit.Shadow(new Rect(w - 630f, h - 88f, 600f, 26f), p.Flashlight.IsOn ? "FLASHLIGHT ON (F)" : "FLASHLIGHT OFF (F)", UiKit.Right, UiKit.Dim);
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

        private static void Panel(out float x, out float y, out float pw, float width = 1100f, float height = 860f)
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
            "WASD move · Mouse look · Space jump · C crouch · Shift sprint\n" +
            "Left click attack / use · R reload · E interact · G drop\n" +
            "1-4 or mouse wheel: select slot · F flashlight · Esc pause · [ ] mouse sensitivity";

        private const string TestKeys =
            "TEST KEYS:  F5 skip to next time of day · F6 +100 credits · F7 god mode\n" +
            "            F8 spawn a rare creature · F9 free Boss Lure";

        private static void DrawBriefing(GameManager gm)
        {
            Panel(out float x, out float y, out float pw);
            UiKit.Text(new Rect(x, y + 30f, pw, 90f), "HAZARD PAY", UiKit.BigTitle, UiKit.Green);
            UiKit.Text(new Rect(x, y + 115f, pw, 30f), "Playable prototype · single player · Scrapyard Moon", UiKit.Center, UiKit.Dim);

            string body =
                $"The Company has parked you in orbit above Scrapyard Moon with a knife and 0 credits.\n" +
                $"Your contract: pay <b>{gm.Quota} credits</b> within <b>{gm.DaysPerCycle} days</b>, or be ejected into space.\n\n" +
                "<b>HOW TO PLAY</b>\n" +
                "1. Use the terminal at the back of the ship to land. The door opens.\n" +
                "2. Hunt creatures and pick up what they drop (E). Aim for the glowing weak points.\n" +
                "3. Your backpack has 4 slots. Big items need both hands: you can't fight while carrying them.\n" +
                "4. Bring loot back to the ship. Sell it at the terminal, or leave it in the cargo hold.\n" +
                "5. Spend credits on a pistol, ammo, medkits, more slots, a flashlight, armour.\n" +
                "6. Night is dangerous, but loot is worth 50% more. Be inside the ship when it launches\n" +
                "   at 04:00, or you lose everything you carry.\n" +
                "7. Buy a Boss Lure, take it to the summoning site (north) at night, and kill the\n" +
                "   Burrow Mother to unlock the next planet.";
            UiKit.Text(new Rect(x + 60f, y + 170f, pw - 120f, 440f), body, UiKit.Label, Color.white);
            UiKit.Text(new Rect(x + 60f, y + 615f, pw - 120f, 80f), Controls, UiKit.Small, UiKit.Green);
            UiKit.Text(new Rect(x + 60f, y + 690f, pw - 120f, 50f), TestKeys, UiKit.Small, UiKit.Amber);

            if (GUI.Button(new Rect(x + pw / 2f - 160f, y + 770f, 320f, 56f), "START  (Enter)", UiKit.Button)) gm.BeginRun();
        }

        private static void DrawPause(GameManager gm)
        {
            Panel(out float x, out float y, out float pw, 900f, 620f);
            UiKit.Text(new Rect(x, y + 30f, pw, 60f), "PAUSED", UiKit.Title, UiKit.Green);
            UiKit.Text(new Rect(x + 50f, y + 110f, pw - 100f, 90f), Controls, UiKit.Small, Color.white);
            UiKit.Text(new Rect(x + 50f, y + 200f, pw - 100f, 60f), TestKeys, UiKit.Small, UiKit.Amber);

            if (GUI.Button(new Rect(x + pw / 2f - 160f, y + 300f, 320f, 56f), "RESUME  (Esc)", UiKit.Button)) TogglePause();
            if (GUI.Button(new Rect(x + pw / 2f - 160f, y + 370f, 320f, 56f), "RESTART RUN", UiKit.Button)) gm.Restart();
            if (GUI.Button(new Rect(x + pw / 2f - 160f, y + 440f, 320f, 56f), "QUIT", UiKit.Button)) Quit();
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
