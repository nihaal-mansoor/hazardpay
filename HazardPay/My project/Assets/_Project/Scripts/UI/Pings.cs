using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    public enum PingKind { Go, Enemy, Loot, Here }

    /// <summary>
    /// Pings: middle mouse (or the Ping key, B) marks what you're looking at for the whole crew: an enemy (red, follows
    /// it), loot (gold), something to use (white), or just a spot to go to. Each crewmate has one ping at a time; pings
    /// last 12 s, show a marker with the distance on screen (pinned to the edge when off screen) and on the compass.
    /// </summary>
    public class Pings : MonoBehaviour
    {
        public class Ping
        {
            public Vector3 Position;
            public Transform Follow;
            public PingKind Kind;
            public string Who;
            public ulong Owner;
            public Color Colour;
            public float Born, Until;
            public Vector3 Where => Follow != null ? Follow.position + Vector3.up * 1.2f : Position;
        }

        public static readonly List<Ping> Active = new List<Ping>();
        private const float Life = 12f;
        private float nextAllowed;

        public static Color KindColour(PingKind k) => k switch
        {
            PingKind.Enemy => UiKit.Red,
            PingKind.Loot => UiKit.Gold,
            PingKind.Here => Color.white,
            _ => UiKit.Yellow
        };

        public static string KindLabel(PingKind k) => k switch
        {
            PingKind.Enemy => "ENEMY",
            PingKind.Loot => "LOOT",
            PingKind.Here => "HERE",
            _ => "GO"
        };

        /// <summary>Adds (or replaces) a crewmate's ping. Enemies are followed while they live.</summary>
        public static void Add(Vector3 at, PingKind kind, string who, ulong owner, Color colour)
        {
            Active.RemoveAll(p => p.Owner == owner);
            Transform follow = null;
            if (kind == PingKind.Enemy)
            {
                float best = 3f;
                foreach (Creature c in Creature.Alive)
                {
                    if (c == null || c.IsDead) continue;
                    float d = Vector3.Distance(c.transform.position, at);
                    if (d < best) { best = d; follow = c.transform; }
                }
            }
            Active.Add(new Ping { Position = at, Follow = follow, Kind = kind, Who = who, Owner = owner, Colour = colour, Born = Time.time, Until = Time.time + Life });
            Sfx.Play2D(Sfx.Ping, 0.5f);
            if (Net.IsOnline && owner != Net.LocalId) Hud.Toast($"{who} pinged <color={UiKit.Tag(KindColour(kind))}>{KindLabel(kind).ToLower()}</color>", 2f);
        }

        private void Update()
        {
            Active.RemoveAll(p => Time.time > p.Until);
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.State != RunState.Landed && gm.State != RunState.Orbit) return;
            if (UIState.AnyMenuOpen || UIState.BagOpen || !gm.Player.Health.IsAlive) return;
            Mouse mouse = Mouse.current;
            bool pressed = (mouse != null && mouse.middleButton.wasPressedThisFrame) || Keys.Down(GameKey.Ping);
            if (!pressed || Time.time < nextAllowed) return;
            nextAllowed = Time.time + 0.35f;

            Transform cam = gm.Player.Camera.transform;
            PingKind kind = PingKind.Go;
            Vector3 at;
            if (Physics.SphereCast(cam.position, 0.15f, cam.forward, out RaycastHit hit, 250f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                at = hit.point;
                if (hit.collider.GetComponentInParent<Creature>() is Creature c && !c.IsDead) kind = PingKind.Enemy;
                else if (hit.collider.GetComponentInParent<WorldItem>() != null || hit.collider.GetComponentInParent<Corpse>() != null) kind = PingKind.Loot;
                else if (hit.collider.GetComponentInParent<Interactable>() != null) kind = PingKind.Here;
            }
            else at = cam.position + cam.forward * 60f;

            if (Net.IsOnline) NetPlayer.LocalPing(at, (int)kind);
            else Add(at, kind, "You", Net.LocalId, UiKit.Yellow);
        }

        private void OnGUI()
        {
            if (UiRoot.ScreenUp) return; // a full UI Toolkit screen is up (IMGUI would draw over it)
            if (Active.Count == 0 || ShipCinematic.Playing) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            UiKit.Begin();
            GUI.depth = 3;
            float w = UiKit.Width, h = UiKit.Height;
            foreach (Ping p in Active)
            {
                Vector3 world = p.Where;
                Vector3 sp = cam.WorldToScreenPoint(world);
                bool behind = sp.z < 0f;
                float x = sp.x / UiKit.Scale, y = (Screen.height - sp.y) / UiKit.Scale;
                if (behind) { x = w - x; y = h - 60f; }
                bool edge = behind || x < 40f || x > w - 40f || y < 40f || y > h - 40f;
                x = Mathf.Clamp(x, 40f, w - 40f);
                y = Mathf.Clamp(y, 40f, h - 40f);

                float age = Time.time - p.Born;
                float pop = 1f + Mathf.Max(0f, 0.6f - age) * 1.2f;                      // a little pop when it appears
                float fade = Mathf.Clamp01((p.Until - Time.time) / 1.5f);
                Color kc = KindColour(p.Kind);
                kc.a = fade;
                float s = 13f * pop;
                UiKit.Diamond(new Vector2(x, y), s, kc, new Color(0f, 0f, 0f, 0.8f * fade));
                if (!edge || behind)
                {
                    float dist = Vector3.Distance(cam.transform.position, world);
                    string label = $"{KindLabel(p.Kind)}  {dist:0}m";
                    if (Net.IsOnline) label = $"{p.Who}: {label}";
                    UiKit.Shadow(new Rect(x - 150f, y + 16f, 300f, 22f), label, UiKit.SmallCenter, new Color(1f, 1f, 1f, fade));
                }
            }
        }
    }
}
