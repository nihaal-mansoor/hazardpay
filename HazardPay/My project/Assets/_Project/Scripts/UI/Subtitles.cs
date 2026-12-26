using HazardPay.Core;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// Subtitles for things you hear: PA announcements, distant creature calls, crewmates' quick-chat.
    /// Call <see cref="Say"/> from anywhere; they show as captions at the bottom centre (HudView), one line each.
    /// A sound with a source position gets a direction hint ("[distant wail], north").
    /// Shown when Settings.ShowSubtitles is on (the default).
    /// </summary>
    public class Subtitles : MonoBehaviour
    {
        /// <summary>Adds a subtitle line. With a source position, adds the compass direction it came from.</summary>
        public static void Say(string text, float seconds = 3.5f, Vector3? from = null)
        {
            if (string.IsNullOrEmpty(text) || !Settings.ShowSubtitles) return;
            if (from.HasValue)
            {
                string dir = Direction(from.Value);
                if (dir != null) text = $"{text}, {dir}";
            }
            HudView.AddCaption(text, seconds);
        }

        /// <summary>"north", "south-east"... from the camera to a world point.</summary>
        public static string Direction(Vector3 point)
        {
            Camera cam = Camera.main;
            if (cam == null) return null;
            Vector3 d = point - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 1f) return null;
            float bearing = (Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + 360f) % 360f;
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            return names[Mathf.RoundToInt(bearing / 45f) % 8];
        }
    }
}
