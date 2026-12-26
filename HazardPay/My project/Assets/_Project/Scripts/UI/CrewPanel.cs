using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// Hold the CrewPanel key (Left Alt): everyone's health, load, distance and state (down, carrying, aboard).
    /// Solo it shows just you. Read-only, the game keeps running.
    /// </summary>
    public class CrewPanel : MonoBehaviour
    {
        private void OnGUI()
        {
            if (UiRoot.ScreenUp) return; // a full UI Toolkit screen is up (IMGUI would draw over it)
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || (gm.State != RunState.Landed && gm.State != RunState.Orbit)) return;
            if (!Keys.Held(GameKey.CrewPanel) || UIState.AnyMenuOpen || ShipCinematic.Playing) return;
            UiKit.Begin();
            GUI.depth = 1;

            int rows = 1;
            foreach (NetPlayer p in NetPlayer.All) if (p != null && !p.IsOwner && p.IsSpawned) rows++;
            const float w = 560f;
            float h = 70f + rows * 58f;
            var panel = new Rect(UiKit.Width / 2f - w / 2f, 150f, w, h);
            UiKit.Panel(panel);
            UiKit.Header(new Rect(panel.x + 8f, panel.y + 8f, w - 16f, 44f), "Crew");
            float y = panel.y + 60f;

            // You.
            var me = gm.Player;
            Row(panel, ref y, Net.IsOnline ? "You" : "You", UiKit.Yellow, me.Health.IsAlive, me.Health.Current / me.Health.Max,
                me.Inventory.LoadRatio, 0f, gm.Ship != null && gm.Ship.Contains(me.transform.position),
                me.Inventory.HandsFull && me.Inventory.Hands.Item == Content.CrewBody);

            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.IsOwner || !p.IsSpawned) continue;
                float dist = Vector3.Distance(me.transform.position, p.transform.position);
                bool carrying = false;
                foreach (NetPlayer q in NetPlayer.All)
                    if (q != null && q.CarriedBy.Value == p.OwnerClientId && !q.IsAlive.Value) carrying = true;
                Row(panel, ref y, p.DisplayName, p.SuitColour * 1.5f, p.IsAlive.Value, p.HealthPct.Value / 100f, p.LoadPct.Value / 100f, dist,
                    gm.Ship != null && gm.Ship.Contains(p.transform.position), carrying);
            }
        }

        private static void Row(Rect panel, ref float y, string name, Color colour, bool alive, float health, float load, float dist, bool aboard, bool carrying)
        {
            var r = new Rect(panel.x + 16f, y, panel.width - 32f, 50f);
            UiKit.Box(r);
            colour.a = 1f;
            UiKit.Rect(new Rect(r.x, r.y, 5f, r.height), colour);
            UiKit.Shadow(new Rect(r.x + 16f, r.y + 4f, 200f, 24f), name, UiKit.LabelBold, Color.white);
            string state = !alive ? "<color=#E8524A>DOWN</color>" : carrying ? "<color=#F2EB78>CARRYING A BODY</color>" : aboard ? "aboard" : dist > 0f ? $"{dist:0} m away" : "";
            UiKit.Shadow(new Rect(r.x + 16f, r.y + 27f, 220f, 20f), state, UiKit.Tiny, UiKit.Dim);
            if (!alive) return;
            UiKit.Shadow(new Rect(r.x + 230f, r.y + 6f, 60f, 18f), "HEALTH", UiKit.Tiny, UiKit.Dim);
            UiKit.Bar(new Rect(r.x + 300f, r.y + 11f, 180f, 8f), health, health < 0.35f ? UiKit.Red : UiKit.Green, new Color(0f, 0f, 0f, 0.4f));
            UiKit.Shadow(new Rect(r.x + 230f, r.y + 27f, 60f, 18f), "LOAD", UiKit.Tiny, UiKit.Dim);
            UiKit.Bar(new Rect(r.x + 300f, r.y + 32f, 180f, 8f), Mathf.Clamp01(load / 1.5f), load > 1f ? UiKit.Amber : UiKit.Teal, new Color(0f, 0f, 0f, 0.4f));
        }
    }
}
