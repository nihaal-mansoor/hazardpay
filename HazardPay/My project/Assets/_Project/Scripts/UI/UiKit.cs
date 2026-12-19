using HazardPay.Core;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// The UI theme and drawing helpers (Unity's immediate-mode GUI).
    /// Everything is laid out on a virtual 1080-pixel-tall screen and scaled to the real one.
    /// Look: dark translucent cards with a Company-orange accent, Rajdhani for the HUD,
    /// Share Tech Mono for Company screens. Colours keep their fixed meanings (see the style guide).
    /// </summary>
    public static class UiKit
    {
        public const float RefHeight = 1080f;

        public static GUIStyle Label, Center, Right, Small, SmallCenter, SmallRight, Title, BigTitle, Big, BigRight,
            Mono, MonoSmall, MonoSmallRight, MonoRight, Chip, Button;

        private static Font hud, hudBold, mono;
        private static Texture2D buttonNormal, buttonHover, buttonActive;

        public static float Scale => Screen.height / RefHeight;
        public static float Width => Screen.width / Scale;
        public static float Height => RefHeight;

        // Colours with fixed meanings.
        public static readonly Color Green = new Color(0.35f, 1f, 0.55f);       // Company screens, OK
        public static readonly Color Amber = new Color(1f, 0.75f, 0.2f);        // attention
        public static readonly Color Red = new Color(1f, 0.3f, 0.25f);          // danger
        public static readonly Color Cyan = new Color(0.35f, 1f, 0.9f);         // weak point
        public static readonly Color Gold = new Color(1f, 0.8f, 0.25f);         // valuable
        public static readonly Color Orange = new Color(0.95f, 0.45f, 0.1f);    // Company brand
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
        public static readonly Color CardBg = new Color(0.03f, 0.03f, 0.04f, 0.62f);
        public static readonly Color PanelBg = new Color(0.03f, 0.035f, 0.04f, 0.99f);

        /// <summary>Call at the start of every OnGUI.</summary>
        public static void Begin()
        {
            EnsureStyles();
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        }

        private static void EnsureStyles()
        {
            if (Label != null && hud != null && buttonNormal != null) return;

            WorldPalette palette = WorldPalette.Instance;
            hud = palette != null && palette.hudFont != null ? palette.hudFont : Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Arial" }, 22);
            hudBold = palette != null && palette.hudFontBold != null ? palette.hudFontBold : hud;
            mono = palette != null && palette.monoFont != null ? palette.monoFont : Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 20);

            Label = Make(hud, 24, TextAnchor.UpperLeft);
            Center = Make(hud, 24, TextAnchor.MiddleCenter);
            Right = Make(hud, 24, TextAnchor.UpperRight);
            Small = Make(hud, 19, TextAnchor.UpperLeft);
            SmallCenter = Make(hud, 19, TextAnchor.MiddleCenter);
            SmallRight = Make(hud, 19, TextAnchor.UpperRight);
            Big = Make(hudBold, 36, TextAnchor.UpperLeft);
            BigRight = Make(hudBold, 36, TextAnchor.UpperRight);
            Title = Make(hudBold, 40, TextAnchor.MiddleCenter);
            BigTitle = Make(hudBold, 92, TextAnchor.MiddleCenter);
            Mono = Make(mono, 21, TextAnchor.UpperLeft);
            MonoSmall = Make(mono, 17, TextAnchor.UpperLeft);
            MonoSmallRight = Make(mono, 15, TextAnchor.UpperRight);
            MonoRight = Make(mono, 21, TextAnchor.UpperRight);
            Chip = Make(hudBold, 20, TextAnchor.MiddleCenter);

            buttonNormal = Solid(new Color(0.1f, 0.12f, 0.11f, 0.95f));
            buttonHover = Solid(new Color(0.18f, 0.22f, 0.19f, 1f));
            buttonActive = Solid(new Color(0.95f, 0.45f, 0.1f, 1f));
            Button = new GUIStyle(GUI.skin.button) { font = hudBold, fontSize = 24, richText = true, alignment = TextAnchor.MiddleCenter };
            Button.normal.background = buttonNormal;
            Button.hover.background = buttonHover;
            Button.active.background = buttonActive;
            Button.focused.background = buttonNormal;
            Button.normal.textColor = Color.white;
            Button.hover.textColor = Orange;
            Button.active.textColor = Color.black;
            Button.border = new RectOffset(0, 0, 0, 0);
        }

        private static GUIStyle Make(Font font, int size, TextAnchor anchor)
        {
            var s = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, richText = true, wordWrap = true, alignment = anchor };
            s.normal.textColor = Color.white;
            return s;
        }

        private static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        // ---------- Shapes ----------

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

        /// <summary>A HUD card: dark translucent background with a coloured accent strip on the left.</summary>
        public static void Card(Rect r, Color accent)
        {
            Rect(r, CardBg);
            Rect(new Rect(r.x, r.y, 4f, r.height), accent);
        }

        /// <summary>A full panel (menus, store): dark, with an orange Company header strip.</summary>
        public static void Panel(Rect r, string title)
        {
            Rect(r, PanelBg);
            Rect(new Rect(r.x, r.y, r.width, 56f), Orange);
            Text(new Rect(r.x + 22f, r.y + 8f, 300f, 40f), "<b>THE COMPANY</b>", Big, new Color(0.1f, 0.05f, 0.02f));
            Text(new Rect(r.x, r.y + 8f, r.width - 22f, 40f), title, BigRight, new Color(0.1f, 0.05f, 0.02f));
            Border(r, new Color(0.95f, 0.45f, 0.1f, 0.6f), 1f);
        }

        /// <summary>A keyboard key, e.g. [E].</summary>
        public static void KeyChip(Rect r, string key, Color colour)
        {
            Rect(r, new Color(0f, 0f, 0f, 0.6f));
            Border(r, colour, 2f);
            Text(r, key, Chip, colour);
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
            Text(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style, new Color(0f, 0f, 0f, 0.85f * colour.a));
            Text(r, text, style, colour);
        }
    }
}
