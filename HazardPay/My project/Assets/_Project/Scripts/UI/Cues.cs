using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Creatures;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// Survival cues:
    /// - Something closing in behind you (out of view, within 10 m and getting nearer) puts a soft amber chevron on
    ///   that edge of the screen and a quiet footstep from its direction, so you're never hit by something you had
    ///   no way of knowing about.
    /// - Low health (under 30%): a heartbeat that quickens as it drops, the screen edge pulsing red with each beat,
    ///   and a "Q: patch kit" reminder if you have one.
    /// </summary>
    public class Cues : MonoBehaviour
    {
        private struct Threat
        {
            public float Angle;  // relative to where you look, degrees (0 = ahead)
            public float Close;  // 0..1
        }

        private readonly List<Threat> threats = new List<Threat>();
        private readonly Dictionary<Creature, float> lastDistance = new Dictionary<Creature, float>();
        private float nextStep, nextBeat;

        private void Update()
        {
            threats.Clear();
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.State != RunState.Landed || !gm.Player.Health.IsAlive) return;
            Transform cam = gm.Player.Camera.transform;

            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.IsDead || FightTest.On) continue; // hearing it and looking for it is the fight
                Vector3 to = c.transform.position - cam.position;
                to.y = 0f;
                float d = to.magnitude;
                float prev = lastDistance.TryGetValue(c, out float p) ? p : d;
                lastDistance[c] = d;
                if (d > 10f) continue;
                Vector3 fwd = cam.forward;
                fwd.y = 0f;
                float angle = Vector3.SignedAngle(fwd, to, Vector3.up);
                bool unseen = Mathf.Abs(angle) > 70f;
                bool closing = d < prev - 0.01f || d < 3.5f;
                if (!unseen || !closing) continue;
                float close = Mathf.Clamp01(1f - d / 10f);
                threats.Add(new Threat { Angle = angle, Close = close });
                if (Time.time >= nextStep && close > 0.35f)
                {
                    nextStep = Time.time + Mathf.Lerp(0.9f, 0.4f, close);
                    Sfx.PlayAtLocal(Sfx.HeavyStep, c.transform.position, 0.25f + 0.35f * close);
                }
            }
            if (lastDistance.Count > 200) lastDistance.Clear();

            // Heartbeat.
            float frac = gm.Player.Health.Current / gm.Player.Health.Max;
            if (frac < 0.3f && Time.time >= nextBeat)
            {
                nextBeat = Time.time + Mathf.Lerp(0.55f, 1.1f, frac / 0.3f);
                Sfx.Play2D(Sfx.Heartbeat, Mathf.Lerp(0.9f, 0.45f, frac / 0.3f));
                PostFx.Instance?.Hurt(Mathf.Lerp(0.55f, 0.25f, frac / 0.3f));
            }
        }

        private void OnGUI()
        {
            if (UiRoot.ScreenUp) return; // a full UI Toolkit screen is up (IMGUI would draw over it)
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || gm.State != RunState.Landed || UIState.AnyMenuOpen || ShipCinematic.Playing || !gm.Player.Health.IsAlive) return;
            UiKit.Begin();
            GUI.depth = 3;
            float w = UiKit.Width, h = UiKit.Height;
            var c = new Vector2(w / 2f, h / 2f);

            foreach (Threat t in threats)
            {
                // A chevron on an ellipse around the screen centre, pointing toward the threat.
                float a = t.Angle * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                Vector2 p = c + new Vector2(dir.x * (w * 0.42f), dir.y * (h * 0.4f));
                float pulse = 0.6f + 0.4f * Mathf.Sin(Time.time * 8f);
                Color col = new Color(UiKit.Amber.r, UiKit.Amber.g, UiKit.Amber.b, (0.35f + 0.55f * t.Close) * pulse);
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(t.Angle, p * UiKit.Scale);
                UiKit.Rect(new Rect(p.x - 18f, p.y - 3f, 36f, 6f), col);
                UiKit.Rect(new Rect(p.x - 11f, p.y + 5f, 22f, 5f), col);
                GUI.matrix = m;
            }

            float frac = gm.Player.Health.Current / gm.Player.Health.Max;
            if (frac < 0.3f && gm.Player.Inventory.CountItem(Content.Medkit) > 0 && Mathf.Repeat(Time.time, 1.2f) < 0.8f)
            {
                var r = new Rect(w / 2f - 140f, h - 330f, 280f, 32f);
                UiKit.Rect(r, new Color(0.3f, 0f, 0f, 0.55f));
                UiKit.KeyChip(new Rect(r.x + 10f, r.y + 2f, 30f, 28f), Keys.Label(GameKey.Heal));
                UiKit.Shadow(new Rect(r.x + 48f, r.y, r.width - 56f, r.height), "Use a patch kit", UiKit.LabelBold, Color.white);
            }
        }
    }
}
