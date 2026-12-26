using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The driver's two gauges (no numbers): a fuel bar that goes amber then red and blinks when nearly dry, and a damage light that
    /// comes on below half health and flashes when it is bad. Drawn only while the local player drives.
    /// </summary>
    public class BuggyHud : MonoBehaviour
    {
        private Buggy buggy;

        private void Awake() => buggy = GetComponent<Buggy>();

        private static void Rect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void OnGUI()
        {
            if (Buggy.LocalBuggy != buggy || !Buggy.LocalIsDriver || UIState.CursorNeeded) return;
            if (Event.current.type != EventType.Repaint) return;

            float s = Screen.height / 1080f;
            float w = 190f * s, h = 12f * s, pad = 6f * s;
            float x = Screen.width - w - 60f * s, y = Screen.height - 120f * s;

            // Panel.
            Rect(new Rect(x - pad, y - pad, w + pad * 2f + 34f * s, h + pad * 2f), new Color(0.07f, 0.09f, 0.11f, 0.78f));
            Rect(new Rect(x - pad, y - pad, 3f * s, h + pad * 2f), new Color(0.95f, 0.66f, 0.23f));

            // Fuel: a bar, amber to red, blinking under a tenth.
            float f = Mathf.Clamp01(buggy.Fuel);
            Color fc = f > 0.3f ? new Color(0.95f, 0.66f, 0.23f) : f > 0.12f ? new Color(0.95f, 0.45f, 0.15f) : new Color(0.85f, 0.18f, 0.12f);
            Rect(new Rect(x, y, w, h), new Color(0.2f, 0.2f, 0.22f));
            bool blink = f < 0.12f && Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f;
            if (!blink) Rect(new Rect(x, y, w * f, h), fc);
            Rect(new Rect(x + w * 0.5f - s, y - 2f * s, 2f * s, h + 4f * s), new Color(1f, 1f, 1f, 0.35f)); // half-tank tick

            // Damage light.
            float hp = buggy.Health;
            Color lamp = new Color(0.2f, 0.2f, 0.22f);
            if (hp < 0.5f) lamp = new Color(0.95f, 0.66f, 0.23f);
            if (hp < 0.3f) lamp = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f ? new Color(0.9f, 0.15f, 0.1f) : new Color(0.35f, 0.08f, 0.06f);
            Rect(new Rect(x + w + 12f * s, y - 2f * s, h + 4f * s, h + 4f * s), lamp);
        }
    }
}
