using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// The compass strip at the top of the HUD: headings, the ship (always, with its distance), crewmates, pings,
    /// and every site you've found (a place is remembered the first time you walk into it). Turns yellow-red for the
    /// ship near launch, so finding your way back in the fog at night is never the hard part.
    /// </summary>
    public class Compass : MonoBehaviour
    {
        private static readonly HashSet<SiteInfo> discovered = new HashSet<SiteInfo>();
        private const float Width = 640f, Span = 180f; // degrees shown across the strip

        /// <summary>Forget discovered sites (a new run).</summary>
        public static void Reset() => discovered.Clear();

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.State != RunState.Landed) return;
            SiteInfo here = Sites.At(gm.Player.transform.position);
            if (here != null && !here.Hidden) discovered.Add(here);
        }

        private void OnGUI()
        {
            if (UiRoot.ScreenUp) return; // a full UI Toolkit screen is up (IMGUI would draw over it)
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.State != RunState.Landed || UIState.AnyMenuOpen || ShipCinematic.Playing) return;
            if (!gm.Player.Inventory.HasTool(Data.ItemKind.Tablet)) return; // the compass comes with the Survey Tablet (DESIGN-V2 12.1)
            Camera cam = Camera.main;
            if (cam == null) return;
            bool indoors = cam.transform.position.x > WorldBuilder.InteriorOrigin.x - 20f;
            UiKit.Begin();
            GUI.depth = 2;

            float w = UiKit.Width;
            // Faint, under the clock (docs/DESIGN-V2.md 13.3): no box, a hairline and the headings.
            var strip = new Rect(w / 2f - Width / 2f, 86f, Width, 34f);
            UiKit.Rect(new Rect(strip.x + 40f, strip.yMax - 1f, strip.width - 80f, 1f), new Color(0.9f, 0.886f, 0.847f, 0.18f));
            float yaw = cam.transform.eulerAngles.y;

            // Headings: ticks every 15 degrees, letters at the cardinals.
            for (int d = 0; d < 360; d += 15)
            {
                float x = X(strip, yaw, d);
                if (x < 0f) continue;
                bool cardinal = d % 90 == 0, half = d % 45 == 0;
                if (cardinal || half)
                {
                    string label = d switch { 0 => "N", 45 => "NE", 90 => "E", 135 => "SE", 180 => "S", 225 => "SW", 270 => "W", _ => "NW" };
                    UiKit.Shadow(new Rect(x - 20f, strip.y + 4f, 40f, 24f), label, cardinal ? UiKit.CenterBold : UiKit.SmallCenter, cardinal ? new Color(0.9f, 0.886f, 0.847f, 0.8f) : new Color(0.6f, 0.62f, 0.61f, 0.7f));
                }
                else UiKit.Rect(new Rect(x - 1f, strip.y + 20f, 2f, 8f), new Color(1f, 1f, 1f, 0.2f));
            }
            UiKit.Rect(new Rect(w / 2f - 1f, strip.y - 2f, 2f, 7f), new Color(0.9f, 0.886f, 0.847f, 0.8f)); // where you face

            Vector3 me = gm.Player.transform.position;
            // Discovered sites: small names below the strip.
            if (!indoors)
                foreach (SiteInfo s in discovered)
                {
                    float x = X(strip, yaw, Bearing(me, s.Centre));
                    if (x < 0f) continue;
                    UiKit.Rect(new Rect(x - 1f, strip.yMax - 8f, 2f, 8f), UiKit.Dim);
                    UiKit.Shadow(new Rect(x - 80f, strip.yMax + 2f, 160f, 20f), s.Name, CenterTiny, UiKit.Dim);
                }

            // Crewmates.
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.IsOwner || !p.IsSpawned) continue;
                float x = X(strip, yaw, Bearing(me, p.transform.position));
                if (x < 0f) continue;
                Color c = p.IsAlive.Value ? p.SuitColour * 1.5f : UiKit.Red;
                c.a = 1f;
                UiKit.Circle(new Rect(x - 6f, strip.y + 22f, 12f, 12f), c);
            }

            // Pings.
            foreach (Pings.Ping p in Pings.Active)
            {
                float x = X(strip, yaw, Bearing(me, p.Where));
                if (x < 0f) continue;
                UiKit.Diamond(new Vector2(x, strip.y + 30f), 7f, Pings.KindColour(p.Kind), Color.black);
            }

            // The ship: always shown (clamped to the edge when behind you), with its distance.
            if (gm.Ship != null && !indoors)
            {
                Vector3 ship = gm.Ship.transform.position;
                float bearing = Bearing(me, ship);
                float x = X(strip, yaw, bearing);
                bool off = x < 0f;
                if (off) x = Mathf.DeltaAngle(yaw, bearing) < 0f ? strip.x + 14f : strip.xMax - 14f;
                float dist = Vector3.Distance(me, ship);
                bool late = gm.DayCycle != null && gm.DayCycle.Hour % 24f >= 3f && gm.DayCycle.Hour % 24f < 5f;
                Color c = late ? (Mathf.Repeat(Time.time, 0.8f) < 0.5f ? UiKit.Red : UiKit.Amber) : UiKit.Brand;
                var icon = new Rect(x - 9f, strip.y + 7f, 18f, 18f);
                UiKit.Rect(icon, c);
                UiKit.Border(icon, Color.black, 2f);
                if (gm.Ship.Contains(me)) return;
                string label = off ? (x < w / 2f ? $"< SHIP {dist:0}m" : $"SHIP {dist:0}m >") : $"SHIP {dist:0}m";
                UiKit.Shadow(new Rect(x - 80f, strip.yMax + 18f, 160f, 20f), label, CenterTiny, c);
            }
        }

        private static GUIStyle centerTiny;
        private static GUIStyle CenterTiny => centerTiny != null && centerTiny.font == UiKit.Tiny.font
            ? centerTiny : centerTiny = new GUIStyle(UiKit.Tiny) { alignment = TextAnchor.MiddleCenter, wordWrap = false };

        private static float Bearing(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 360f) % 360f;
        }

        /// <summary>Screen x for a bearing, or -1 if it's outside the strip.</summary>
        private static float X(Rect strip, float yaw, float bearing)
        {
            float delta = Mathf.DeltaAngle(yaw, bearing);
            if (Mathf.Abs(delta) > Span / 2f) return -1f;
            return strip.center.x + delta / (Span / 2f) * (strip.width / 2f - 10f);
        }
    }
}
