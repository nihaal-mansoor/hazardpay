using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The HUD's controller: the Escape key, the cursor lock, the static messaging API (Toast/Announce become captions),
    /// and the few things still drawn in IMGUI because they rotate around the crosshair: the dot, hitmarkers and damage
    /// direction arcs. Everything else on screen is UI Toolkit (<see cref="UiRoot"/>, <see cref="HudView"/>).
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        private float hitUntil, damageFlashUntil, fadeUntil, fadeLength = 1f;
        private HitResult lastHit;

        /// <summary>The options screen is open (from the main menu or the pause menu).</summary>
        public bool ShowSettings { get; set; }

        private void Awake()
        {
            Instance = this;
            Settings.Apply();
            if (GetComponent<UiRoot>() == null) gameObject.AddComponent<UiRoot>();
            if (GetComponent<MenuScene>() == null) gameObject.AddComponent<MenuScene>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>A one-line caption at the bottom centre (replaces the old event feed). Colour tags are dropped.</summary>
        public static void Toast(string text, float seconds = 3f) => HudView.AddCaption(text, Mathf.Max(seconds, 3.5f));

        /// <summary>A message for the whole crew: shown here and, when hosting, on every crewmate's screen.</summary>
        public static void Announce(string text, float seconds = 4f)
        {
            Toast(text, seconds);
            if (Networking.Net.IsOnline && Networking.Net.IsServer) Networking.NetGame.Instance?.AnnounceRpc(text, seconds);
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

        /// <summary>Something was picked up or harvested. No loot card (values are learned by selling): the shift
        /// report still remembers the best find.</summary>
        public static void Loot(ItemData item, int count, int value, string verb)
        {
            if (item == null) return;
            DaySummary.NoteFind(item, value);
        }

        /// <summary>On landing: the objective line shows again.</summary>
        public static void Replay() => UiRoot.Instance?.Hud.RemindObjective();

        // ---------- Input: Escape and the cursor ----------

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            Keyboard kb = Keyboard.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame && !EscapeUsedThisFrame)
            {
                if (UIState.DevOpen) UIState.DevOpen = false;
                else if (UIState.VatOpen) UIState.VatOpen = false;
                else if (UIState.TerminalOpen) TerminalUI.Instance.Close();
                else if (ShowSettings) { if (!OptionsScreen.ConsumeEscape()) CloseSettings(); }
                else if (UIState.BagOpen) { if (!InventoryScreen.ConsumeEscape()) UIState.BagOpen = false; }
                else if (DaySummary.Showing) DaySummary.Dismiss();
                else if (gm.State == RunState.Orbit || gm.State == RunState.Landed) TogglePause();
            }

            bool lockCursor = !UIState.CursorNeeded;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        /// <summary>A screen already used this frame's Esc (e.g. backing out of a sub-list).</summary>
        public static bool EscapeUsedThisFrame => escapeFrame == Time.frameCount;
        private static int escapeFrame = -1;
        public static void UseEscape() => escapeFrame = Time.frameCount;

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

        // ---------- IMGUI: fades, the crosshair dot, hitmarkers, damage arcs ----------

        private void OnGUI()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            UiKit.Begin();
            GUI.depth = 2;

            float w = UiKit.Width, h = UiKit.Height;
            if (Time.unscaledTime < damageFlashUntil) UiKit.Rect(new Rect(0, 0, w, h), new Color(0.6f, 0f, 0f, 0.18f));
            if (Time.unscaledTime < fadeUntil) UiKit.Rect(new Rect(0, 0, w, h), new Color(0f, 0f, 0f, Mathf.Clamp01((fadeUntil - Time.unscaledTime) / fadeLength * 1.3f)));
            if (LoadingScreen.IsShowing) return;
            if (ShipCinematic.Playing)
            {
                ShipCinematic.DrawOverlay(w, h);
                return;
            }
            if (ShowSettings || gm.State == RunState.Briefing || gm.State == RunState.GameOver || gm.State == RunState.Victory) return;
            if (UiRoot.Instance != null && UiRoot.Instance.Current != null) return; // a full screen is up
            if (LoadingScreen.IsShowing) return;

            if (Networking.Net.IsOnline) Networking.NetPlayer.DrawNametags(Camera.main != null ? Camera.main : gm.Player.Camera);
            if (gm.PlayerDeadThisDay) return;
            DrawCrosshair(gm.Player, w / 2f, h / 2f);
        }

        private void DrawCrosshair(PlayerRefs p, float cx, float cy)
        {
            // A small dot (docs/DESIGN-V2.md 13.3). A scope has its own cross.
            if (WeaponController.ScopeShown < 0.5f)
            {
                UiKit.Rect(new Rect(cx - 2.5f, cy - 2.5f, 5f, 5f), new Color(0f, 0f, 0f, 0.45f));
                UiKit.Rect(new Rect(cx - 1.5f, cy - 1.5f, 3f, 3f), new Color(0.9f, 0.886f, 0.847f, 0.9f));
            }
            DrawHitmarker(cx, cy);
            DrawDamageArcs(p, cx, cy);
        }

        private void DrawHitmarker(float cx, float cy)
        {
            if (Time.unscaledTime >= hitUntil) return;
            Color hc = lastHit.Killed ? new Color(0.85f, 0.33f, 0.31f)
                : lastHit.Zone == HitZone.Weak ? Settings.WeakColour
                : lastHit.Zone == HitZone.Armor || lastHit.Zone == HitZone.Immune ? new Color(0.6f, 0.62f, 0.62f)
                : new Color(0.9f, 0.886f, 0.847f);
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx * UiKit.Scale, cy * UiKit.Scale));
            float len = lastHit.Killed ? 11f : 8f;
            UiKit.Rect(new Rect(cx - 7f - len, cy - 1f, len, 2f), hc);
            UiKit.Rect(new Rect(cx + 7f, cy - 1f, len, 2f), hc);
            UiKit.Rect(new Rect(cx - 1f, cy - 7f - len, 2f, len), hc);
            UiKit.Rect(new Rect(cx - 1f, cy + 7f, 2f, len), hc);
            GUI.matrix = saved;

            string label = lastHit.Zone == HitZone.Weak ? "WEAK POINT" : lastHit.Zone == HitZone.Armor ? "ARMOUR" :
                lastHit.Zone == HitZone.Immune ? "IMMUNE" : null;
            if (lastHit.Staggered) label = "STAGGERED";
            if (label != null) UiKit.Shadow(new Rect(cx + 22f, cy - 34f, 220f, 24f), label, UiKit.Tiny, hc);
        }

        private struct DamageArc { public Vector3 Dir; public float Time; }
        private static readonly List<DamageArc> damageArcs = new List<DamageArc>();

        /// <summary>The player was hurt from this direction (world space): a red arc around the crosshair points there.</summary>
        public static void DamageFrom(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude < 0.0001f) return;
            damageArcs.Add(new DamageArc { Dir = worldDirection.normalized, Time = Time.unscaledTime });
            if (damageArcs.Count > 6) damageArcs.RemoveAt(0);
        }

        private static void DrawDamageArcs(PlayerRefs p, float cx, float cy)
        {
            Vector3 fwd = p.transform.forward;
            fwd.y = 0f;
            for (int i = damageArcs.Count - 1; i >= 0; i--)
            {
                float age = Time.unscaledTime - damageArcs[i].Time;
                if (age > 1.4f)
                {
                    damageArcs.RemoveAt(i);
                    continue;
                }
                float angle = Vector3.SignedAngle(fwd, damageArcs[i].Dir, Vector3.up);
                float a = Mathf.Clamp01(1.4f - age) * 0.85f;
                Matrix4x4 saved = GUI.matrix;
                GUIUtility.RotateAroundPivot(angle, new Vector2(cx, cy) * UiKit.Scale);
                for (int s = -3; s <= 3; s++)
                {
                    Matrix4x4 inner = GUI.matrix;
                    GUIUtility.RotateAroundPivot(s * 6f, new Vector2(cx, cy) * UiKit.Scale);
                    float fall = 1f - Mathf.Abs(s) / 4f;
                    UiKit.Rect(new Rect(cx - 9f, cy - 168f, 18f, 6f), new Color(0.85f, 0.2f, 0.16f, a * fall));
                    GUI.matrix = inner;
                }
                GUI.matrix = saved;
            }
        }
    }
}
