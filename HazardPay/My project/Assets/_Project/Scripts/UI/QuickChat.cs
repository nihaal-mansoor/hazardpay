using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// Quick-chat wheel: hold the QuickChat key (Z), flick the mouse toward a line, release to say it. Crewmates get a
    /// radio blip, a speech bubble over your head and a subtitle line. "Over here" and "Loot here" also drop a ping.
    /// Works without voice chat.
    /// </summary>
    public class QuickChat : MonoBehaviour
    {
        public static readonly string[] Lines = { "Help!", "Over here!", "Loot here", "Run!", "Back to the ship", "Thanks!" };

        private bool open;
        private Vector2 aim;
        private int choice = -1;

        private struct Bubble
        {
            public Transform Who;
            public string Text;
            public Color Colour;
            public float Until;
        }

        private static readonly List<Bubble> bubbles = new List<Bubble>();

        /// <summary>Everyone: a crewmate (or you) said a line.</summary>
        public static void Receive(int line, string who, ulong owner, Transform speaker, Color colour)
        {
            if (line < 0 || line >= Lines.Length) return;
            string text = Lines[line];
            Sfx.Play2D(Sfx.ChatBlip, 0.5f);
            bool me = owner == Net.LocalId;
            if (!me)
            {
                bubbles.RemoveAll(b => b.Who == speaker);
                bubbles.Add(new Bubble { Who = speaker, Text = text, Colour = colour, Until = Time.time + 4f });
            }
            Subtitles.Say($"{(me ? "You" : who)}: {text}", 3.5f, me ? (Vector3?)null : speaker.position);
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            bool can = gm != null && gm.Player != null && (gm.State == RunState.Landed || gm.State == RunState.Orbit)
                       && !UIState.AnyMenuOpen && !UIState.BagOpen && gm.Player.Health.IsAlive && !ShipCinematic.Playing;
            if (!can)
            {
                if (open) Close(gm, false);
                return;
            }
            if (!open && Keys.Down(GameKey.QuickChat))
            {
                open = true;
                aim = Vector2.zero;
                choice = -1;
                gm.Player.Look.enabled = false; // the mouse picks a line instead of turning you
            }
            if (!open) return;

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                aim += mouse.delta.ReadValue();
                if (aim.magnitude > 120f) aim = aim.normalized * 120f;
                if (aim.magnitude > 30f)
                {
                    float a = Mathf.Atan2(-aim.y, aim.x) * Mathf.Rad2Deg; // screen-down is +y in GUI space
                    a = (a + 90f + 360f + 30f) % 360f;                   // slice 0 at the top, clockwise
                    choice = Mathf.FloorToInt(a / 60f) % Lines.Length;
                }
            }
            if (Keys.Up(GameKey.QuickChat)) Close(gm, true);
        }

        private void Close(GameManager gm, bool send)
        {
            open = false;
            if (gm != null && gm.Player != null && !Player.Spectator.Active) gm.Player.Look.enabled = true;
            if (!send || choice < 0) return;
            if (Net.IsOnline) NetPlayer.LocalChat(choice);
            else Receive(choice, "You", Net.LocalId, gm.Player.transform, UiKit.Yellow);
            // "Over here" and "Loot here" also mark the spot.
            if (choice == 1 || choice == 2)
            {
                Transform cam = gm.Player.Camera.transform;
                Vector3 at = choice == 1 ? gm.Player.transform.position + Vector3.up * 0.2f
                    : Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, 60f) ? hit.point : gm.Player.transform.position;
                PingKind kind = choice == 1 ? PingKind.Here : PingKind.Loot;
                if (Net.IsOnline) NetPlayer.LocalPing(at, (int)kind);
                else Pings.Add(at, kind, "You", Net.LocalId, UiKit.Yellow);
            }
        }

        private void OnGUI()
        {
            if (UiRoot.ScreenUp) return; // a full UI Toolkit screen is up (IMGUI would draw over it)
            UiKit.Begin();
            GUI.depth = 2;
            float w = UiKit.Width, h = UiKit.Height;

            // Speech bubbles over crewmates' heads.
            bubbles.RemoveAll(b => Time.time > b.Until || b.Who == null);
            Camera cam = Camera.main;
            if (cam != null)
                foreach (Bubble b in bubbles)
                {
                    Vector3 sp = cam.WorldToScreenPoint(b.Who.position + Vector3.up * 2.5f);
                    if (sp.z <= 0f) continue;
                    float x = sp.x / UiKit.Scale, y = (Screen.height - sp.y) / UiKit.Scale;
                    float a = Mathf.Clamp01((b.Until - Time.time) / 0.5f);
                    Vector2 size = UiKit.SmallCenter.CalcSize(new GUIContent(b.Text));
                    var r = new Rect(x - size.x / 2f - 12f, y - 40f, size.x + 24f, 30f);
                    UiKit.Rect(r, new Color(0.05f, 0.06f, 0.09f, 0.85f * a));
                    UiKit.Rect(new Rect(r.x, r.yMax - 3f, r.width, 3f), new Color(b.Colour.r, b.Colour.g, b.Colour.b, a));
                    UiKit.Shadow(r, b.Text, UiKit.SmallCenter, new Color(1f, 1f, 1f, a));
                }

            if (!open) return;
            // The wheel: six slices around the crosshair, the chosen one lit.
            var c = new Vector2(w / 2f, h / 2f);
            UiKit.Circle(new Rect(c.x - 190f, c.y - 190f, 380f, 380f), new Color(0.03f, 0.04f, 0.07f, 0.55f));
            for (int i = 0; i < Lines.Length; i++)
            {
                float ang = (i * 60f - 90f) * Mathf.Deg2Rad;
                Vector2 p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 135f;
                bool hot = i == choice;
                var r = new Rect(p.x - 95f, p.y - 22f, 190f, 44f);
                UiKit.Bevel(r, hot ? 1f : 0f);
                UiKit.Shadow(r, Lines[i], UiKit.CenterBold, hot ? UiKit.Yellow : Color.white);
            }
            UiKit.Shadow(new Rect(c.x - 150f, c.y - 14f, 300f, 28f), choice < 0 ? "flick the mouse" : "release to say it", UiKit.SmallCenter, UiKit.Dim);
        }
    }
}
