using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// Shared drawing helpers for the prototype's on-screen UI (Unity's immediate-mode GUI).
    /// Everything is laid out on a virtual 1080-pixel-tall screen and scaled to the real one.
    /// </summary>
    public static class UiKit
    {
        public const float RefHeight = 1080f;

        private static Font mono;
        public static GUIStyle Label, Center, Small, SmallCenter, SmallRight, Title, BigTitle, Button, Right;

        public static float Scale => Screen.height / RefHeight;
        public static float Width => Screen.width / Scale;
        public static float Height => RefHeight;

        public static readonly Color Green = new Color(0.35f, 1f, 0.55f);
        public static readonly Color Amber = new Color(1f, 0.75f, 0.2f);
        public static readonly Color Red = new Color(1f, 0.3f, 0.25f);
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);

        /// <summary>Call at the start of every OnGUI.</summary>
        public static void Begin()
        {
            EnsureStyles();
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        }

        private static void EnsureStyles()
        {
            if (mono != null && Label != null) return;
            mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New", "Arial" }, 20);

            Label = new GUIStyle(GUI.skin.label) { font = mono, fontSize = 20, richText = true, wordWrap = true };
            Label.normal.textColor = Color.white;
            Center = new GUIStyle(Label) { alignment = TextAnchor.MiddleCenter };
            Right = new GUIStyle(Label) { alignment = TextAnchor.UpperRight };
            Small = new GUIStyle(Label) { fontSize = 16 };
            SmallCenter = new GUIStyle(Small) { alignment = TextAnchor.MiddleCenter };
            SmallRight = new GUIStyle(Small) { alignment = TextAnchor.UpperRight };
            Title = new GUIStyle(Center) { fontSize = 34, fontStyle = FontStyle.Bold };
            BigTitle = new GUIStyle(Center) { fontSize = 80, fontStyle = FontStyle.Bold };
            Button = new GUIStyle(GUI.skin.button) { font = mono, fontSize = 20, richText = true };
        }

        public static void Rect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Border(Rect r, Color c, float thickness = 2f)
        {
            Rect(new Rect(r.x, r.y, r.width, thickness), c);
            Rect(new Rect(r.x, r.yMax - thickness, r.width, thickness), c);
            Rect(new Rect(r.x, r.y, thickness, r.height), c);
            Rect(new Rect(r.xMax - thickness, r.y, thickness, r.height), c);
        }

        public static void Bar(Rect r, float fraction, Color fill, Color background)
        {
            Rect(r, background);
            Rect(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), fill);
        }

        public static void Text(Rect r, string text, GUIStyle style, Color colour)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = colour;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        /// <summary>Text with a drop shadow, readable over bright scenes.</summary>
        public static void Shadow(Rect r, string text, GUIStyle style, Color colour)
        {
            Text(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style, new Color(0f, 0f, 0f, 0.85f));
            Text(r, text, style, colour);
        }
    }
}
