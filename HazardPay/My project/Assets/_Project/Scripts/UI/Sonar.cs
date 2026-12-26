using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// The Survey Tablet's sonar (docs/DESIGN-V2.md 12.3): a pulse marks sellable loot within 25 m, through walls,
    /// for 4 seconds: a small diamond over each item that fades. No values and no creatures (you learn values by
    /// selling). The map screen comes with the UI overhaul. Local to each player.
    /// </summary>
    public class Sonar : MonoBehaviour
    {
        public const float Range = 25f, Seconds = 4f, Cooldown = 3f;

        private static readonly List<(Transform target, Vector3 at, bool gilded)> marks = new List<(Transform, Vector3, bool)>();
        private static float pulsedAt = -99f;

        /// <summary>Tests: how many gilded creatures the last pulse marked.</summary>
        public static int GildedMarks { get { int n = 0; foreach (var m in marks) if (m.gilded) n++; return n; } }
        private static Vector3 origin;

        public static void Pulse(Vector3 from)
        {
            marks.Clear();
            pulsedAt = Time.time;
            origin = from;
            foreach (WorldItem w in WorldItem.All)
                if (w != null && w.Item != null && w.Item.IsSellable && Vector3.Distance(w.transform.position, from) <= Range)
                    marks.Add((w.transform, w.transform.position, false));
            // Scavenger's Nose: the pulse also finds gilded creatures a little farther out.
            if (Benefits.Has(BenefitId.ScavengersNose))
                foreach (Creatures.Creature c in Creatures.Creature.Alive)
                    if (c != null && c.IsRare && !c.IsDead && Vector3.Distance(c.transform.position, from) <= Benefits.NoseRange)
                        marks.Add((c.transform, c.transform.position, true));
        }

        private void OnGUI()
        {
            if (UiRoot.ScreenUp) return; // a full UI Toolkit screen is up (IMGUI would draw over it)
            float age = Time.time - pulsedAt;
            if (age > Seconds || marks.Count == 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            UiKit.Begin();
            float scale = UiKit.Width / Screen.width;
            Color c = new Color(0.55f, 1f, 0.85f, Mathf.Clamp01((Seconds - age) / 1f));

            foreach (var (target, at, gilded) in marks)
            {
                // Each mark appears as the ring passes it (the pulse travels outward at ~40 m/s).
                Vector3 p = target != null ? target.position : at;
                if (age < Vector3.Distance(p, origin) / 40f) continue;
                Vector3 s = cam.WorldToScreenPoint(p + Vector3.up * 0.4f);
                if (s.z <= 0f) continue;
                float x = s.x * scale, y = (Screen.height - s.y) * scale;
                float size = Mathf.Lerp(18f, 10f, Mathf.InverseLerp(2f, Range, s.z));
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(x, y));
                UiKit.Border(new Rect(x - size / 2f, y - size / 2f, size, size), gilded ? new Color(1f, 0.82f, 0.3f, c.a) : c, gilded ? 3f : 2f);
                GUI.matrix = m;
            }
        }
    }
}
