using HazardPay.Core;
using UnityEngine;

namespace HazardPay.UI
{
    /// <summary>
    /// The UI theme and drawing helpers (Unity's immediate-mode GUI).
    /// Everything is laid out on a virtual 1080-pixel-tall screen and scaled to the real one.
    ///
    /// Look (docs/art/STYLE-GUIDE.md, section 7): slate-blue bevelled buttons and rows, olive-yellow selection with a
    /// white outline, dark navy translucent panels with thin light frames, white text with a dark shadow,
    /// yellow for numbers that matter, one font family (Chakra Petch).
    /// </summary>
    public static class UiKit
    {
        public const float RefHeight = 1080f;

        public static GUIStyle Label, LabelBold, Center, CenterBold, Right, RightBold, Small, SmallBold, SmallCenter, SmallRight,
            Tiny, TinyRight, Big, BigRight, BigCenter, Title, Huge, Logo, Chip;

        private static Font regular, semiBold, bold;
        private static Texture2D circle, stripes;

        public static float Scale => Screen.height / RefHeight;
        public static float Width => Screen.width / Scale;
        public static float Height => RefHeight;

        // ---------- Palette ----------
        // Surfaces (sampled from the reference screenshots).
        public static readonly Color Slate = Hex(0x425261);
        public static readonly Color SlateLight = Hex(0x55687A);
        public static readonly Color SlateDark = Hex(0x323E4B);
        public static readonly Color SlateEdge = Hex(0x6E7A86);
        public static readonly Color Olive = Hex(0xB3B67D);
        public static readonly Color OliveLight = Hex(0xC9CB95);
        public static readonly Color Navy = new Color(0.04f, 0.05f, 0.09f, 0.95f);
        public static readonly Color NavyBox = new Color(0.07f, 0.14f, 0.2f, 0.9f);
        public static readonly Color Frame = new Color(0.78f, 0.8f, 0.84f, 0.55f);
        public static readonly Color Shade = new Color(0f, 0f, 0f, 0.55f);

        // Text and meaning.
        public static readonly Color White = Color.white;
        public static readonly Color Dim = new Color(0.78f, 0.8f, 0.84f, 0.75f);
        public static readonly Color Yellow = Hex(0xF2EB78);       // numbers that matter, highlights
        public static readonly Color Green = Hex(0x62B032);        // health, OK
        public static readonly Color GreenText = Hex(0x8EDB5E);
        public static readonly Color Teal = Hex(0x8BC2BD);         // XP
        public static readonly Color TealDark = Hex(0x294F58);
        public static readonly Color Blue = Hex(0x74A9EC);         // item and equipment names
        public static readonly Color Red = Hex(0xE8524A);          // danger
        public static readonly Color Amber = Hex(0xF0A030);        // attention
        public static readonly Color Cyan = new Color(0.35f, 1f, 0.9f);   // weak point
        public static readonly Color Gold = Hex(0xFFC640);         // valuable (gilded loot)
        public static readonly Color Brand = Hex(0xE8742A);        // Tallow & Sons orange (world only, used sparingly here)

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        public static string Tag(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Call at the start of every OnGUI.</summary>
        public static void Begin()
        {
            EnsureStyles();
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        }

        private static void EnsureStyles()
        {
            if (Label != null && regular != null && circle != null) return;

            WorldPalette palette = WorldPalette.Instance;
            regular = palette != null && palette.hudFont != null ? palette.hudFont : Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Arial" }, 22);
            semiBold = palette != null && palette.hudFontSemiBold != null ? palette.hudFontSemiBold : regular;
            bold = palette != null && palette.hudFontBold != null ? palette.hudFontBold : semiBold;

            Label = Make(regular, 22, TextAnchor.UpperLeft);
            LabelBold = Make(semiBold, 22, TextAnchor.UpperLeft);
            Center = Make(regular, 22, TextAnchor.MiddleCenter);
            CenterBold = Make(semiBold, 22, TextAnchor.MiddleCenter);
            Right = Make(regular, 22, TextAnchor.UpperRight);
            RightBold = Make(semiBold, 22, TextAnchor.UpperRight);
            Small = Make(regular, 18, TextAnchor.UpperLeft);
            SmallBold = Make(semiBold, 18, TextAnchor.UpperLeft);
            SmallCenter = Make(semiBold, 18, TextAnchor.MiddleCenter);
            SmallRight = Make(regular, 18, TextAnchor.UpperRight);
            Tiny = Make(semiBold, 15, TextAnchor.UpperLeft);
            TinyRight = Make(semiBold, 15, TextAnchor.UpperRight);
            Big = Make(bold, 32, TextAnchor.UpperLeft);
            BigRight = Make(bold, 32, TextAnchor.UpperRight);
            BigCenter = Make(bold, 32, TextAnchor.MiddleCenter);
            Title = Make(bold, 40, TextAnchor.MiddleCenter);
            Huge = Make(bold, 64, TextAnchor.MiddleCenter);
            Logo = Make(bold, 128, TextAnchor.MiddleCenter);
            Chip = Make(bold, 17, TextAnchor.MiddleCenter);

            circle = MakeCircle(64);
            stripes = MakeStripes();
        }

        private static GUIStyle Make(Font font, int size, TextAnchor anchor)
        {
            var s = new GUIStyle(GUI.skin.label)
            {
                font = font, fontSize = size, richText = true, wordWrap = true, alignment = anchor,
                padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0)
            };
            s.normal.textColor = Color.white;
            return s;
        }

        private static Texture2D MakeCircle(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
            }
            t.Apply();
            return t;
        }

        private static Texture2D MakeStripes()
        {
            const int s = 32;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat };
            Color a = Hex(0xF2C230), b = Hex(0x1A1A1E);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
                t.SetPixel(x, y, ((x + y) % s) < s / 2 ? a : b);
            t.Apply();
            return t;
        }

        public static bool Hover(Rect r) => r.Contains(Event.current.mousePosition);

        // ---------- Shapes ----------

        public static void Rect(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Border(Rect r, Color c, float t = 2f)
        {
            Rect(new Rect(r.x, r.y, r.width, t), c);
            Rect(new Rect(r.x, r.yMax - t, r.width, t), c);
            Rect(new Rect(r.x, r.y + t, t, r.height - 2f * t), c);
            Rect(new Rect(r.xMax - t, r.y + t, t, r.height - 2f * t), c);
        }

        public static void Circle(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, circle);
            GUI.color = old;
        }

        /// <summary>Yellow-and-black hazard stripes filling a rect.</summary>
        public static void Stripes(Rect r, float alpha = 1f)
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(r, stripes, new Rect(0f, 0f, r.width / 32f, r.height / 32f));
            GUI.color = old;
        }

        /// <summary>A square turned 45 degrees (header badges).</summary>
        public static void Diamond(Vector2 centre, float size, Color fill, Color edge)
        {
            Matrix4x4 saved = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, centre * Scale);
            var r = new Rect(centre.x - size / 2f, centre.y - size / 2f, size, size);
            Rect(r, edge);
            Rect(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f), fill);
            GUI.matrix = saved;
        }

        /// <summary>The currency icon: a yellow coin.</summary>
        public static void Coin(Rect r)
        {
            Circle(r, Hex(0x8A6A10));
            Circle(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), Yellow);
            Circle(new Rect(r.x + r.width * 0.3f, r.y + r.height * 0.3f, r.width * 0.4f, r.height * 0.4f), Hex(0xC9B640));
        }

        // ---------- Surfaces ----------

        /// <summary>A dark translucent panel with a thin light frame (the big containers).</summary>
        public static void Panel(Rect r)
        {
            Rect(r, Navy);
            Border(r, Frame, 2f);
        }

        /// <summary>A small HUD box (scrip, clock, objective): darker navy, thin frame.</summary>
        public static void Box(Rect r, Color? fill = null)
        {
            Rect(r, fill ?? NavyBox);
            Border(r, new Color(0.55f, 0.6f, 0.68f, 0.5f), 1f);
        }

        /// <summary>A slate bar with a bevel: buttons, list rows, section headers.</summary>
        public static void Bevel(Rect r, bool hot)
        {
            if (hot)
            {
                Rect(r, Color.white);
                var inner = new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f);
                Rect(inner, Olive);
                Rect(new Rect(inner.x, inner.y, inner.width, 2f), OliveLight);
                return;
            }
            Rect(r, SlateEdge);
            var body = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f);
            Rect(body, SlateLight);
            Rect(new Rect(body.x, body.y + 2f, body.width, body.height - 4f), Slate);
            Rect(new Rect(body.x, body.yMax - 3f, body.width, 3f), SlateDark);
        }

        /// <summary>A section header: a slate bar with a centred title.</summary>
        public static void Header(Rect r, string title)
        {
            Bevel(r, false);
            Shadow(r, title, HeaderStyle(r.height), White);
        }

        private static GUIStyle HeaderStyle(float height) => height >= 56f ? BigCenter : CenterBold;

        /// <summary>A bevelled button. Hovering or <paramref name="selected"/> turns it olive with a white outline.</summary>
        public static bool Button(Rect r, string label, bool selected = false, GUIStyle style = null, bool enabled = true)
        {
            bool hot = enabled && (selected || Hover(r));
            Bevel(r, hot);
            GUIStyle s = style ?? CenterBold;
            var textRect = s.alignment == TextAnchor.MiddleLeft || s.alignment == TextAnchor.UpperLeft
                ? new Rect(r.x + 14f, r.y, r.width - 28f, r.height) : r;
            Shadow(textRect, label, s, enabled ? White : Dim);
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>A keyboard key label, e.g. [E].</summary>
        public static void KeyChip(Rect r, string key, Color? colour = null)
        {
            Color c = colour ?? White;
            Rect(r, new Color(0.08f, 0.1f, 0.14f, 0.9f));
            Border(r, c, 2f);
            Text(r, key, Chip, c);
        }

        /// <summary>An empty or ticked checkbox (objective list).</summary>
        public static void Checkbox(Rect r, bool done)
        {
            Border(r, White, 2f);
            if (done) Rect(new Rect(r.x + 5f, r.y + 5f, r.width - 10f, r.height - 10f), GreenText);
        }

        public static void Bar(Rect r, float fraction, Color fill, Color background)
        {
            Rect(r, background);
            Rect(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fraction), r.height), fill);
        }

        /// <summary>A framed bar with a highlight stripe and optional centred text (health).</summary>
        public static void BigBar(Rect r, float fraction, Color fill, string text)
        {
            Rect(r, new Color(0.1f, 0.1f, 0.12f, 0.85f));
            var inner = new Rect(r.x + 3f, r.y + 3f, (r.width - 6f) * Mathf.Clamp01(fraction), r.height - 6f);
            Rect(inner, fill);
            Rect(new Rect(inner.x, inner.y, inner.width, 3f), Color.Lerp(fill, Color.white, 0.35f));
            Border(r, new Color(0.62f, 0.66f, 0.72f, 0.8f), 2f);
            if (!string.IsNullOrEmpty(text)) Shadow(r, text, CenterBold, White);
        }

        /// <summary>A stat bar for the store: label, segmented bar, value.</summary>
        public static void StatBar(Rect r, string label, float fraction, string value)
        {
            Text(new Rect(r.x, r.y, 150f, r.height), label, Small, Dim);
            Text(new Rect(r.x, r.y, r.width, r.height), value, SmallRight, Yellow);
            var bar = new Rect(r.x + 150f, r.y + r.height / 2f - 5f, r.width - 240f, 10f);
            const int segments = 10;
            float seg = (bar.width - (segments - 1) * 3f) / segments;
            for (int i = 0; i < segments; i++)
            {
                bool on = fraction * segments > i + 0.25f;
                Rect(new Rect(bar.x + i * (seg + 3f), bar.y, seg, bar.height), on ? Yellow : new Color(1f, 1f, 1f, 0.12f));
            }
        }

        public static void Text(Rect r, string text, GUIStyle style, Color colour)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = colour;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        /// <summary>Text with a dark drop shadow, readable over anything.</summary>
        public static void Shadow(Rect r, string text, GUIStyle style, Color colour)
        {
            string plain = StripColours(text);
            Text(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), plain, style, new Color(0f, 0f, 0f, 0.8f * colour.a));
            Text(r, text, style, colour);
        }

        /// <summary>Removes &lt;color&gt; tags so the shadow pass is all black.</summary>
        private static string StripColours(string s)
        {
            if (s.IndexOf("<color", System.StringComparison.Ordinal) < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                if (s[i] == '<' && (string.CompareOrdinal(s, i, "<color", 0, 6) == 0 || string.CompareOrdinal(s, i, "</color>", 0, 8) == 0))
                {
                    int end = s.IndexOf('>', i);
                    if (end < 0) break;
                    i = end + 1;
                    continue;
                }
                sb.Append(s[i]);
                i++;
            }
            return sb.ToString();
        }

        /// <summary>Darkens the whole screen behind a menu.</summary>
        public static void Darken(float alpha = 0.6f) => Rect(new Rect(0, 0, Width, Height), new Color(0.02f, 0.02f, 0.05f, alpha));
    }
}
