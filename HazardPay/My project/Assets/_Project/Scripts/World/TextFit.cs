using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Sizes world text (TextMesh) so it always fits the plate, sheet or screen it's printed on, measured with the font
    /// it's actually drawn in. Every world text records its box in a <see cref="TextBox"/>, so text that changes at
    /// runtime (the quota board) can be refitted, and PlaytestCommands.TextScan can check nothing overflows.
    /// </summary>
    public static class TextFit
    {
        public const int FontSize = 64;

        /// <summary>The TextMesh character size that makes <paramref name="text"/> fit width x height (metres).</summary>
        public static float Size(Font font, string text, float width, float height)
        {
            string plain = System.Text.RegularExpressions.Regex.Replace(text ?? "", "<.*?>", "");
            if (font == null || plain.Length == 0) return 0.02f;
            font.RequestCharactersInTexture(plain, FontSize);
            float widest = 1f;
            int lines = 0;
            foreach (string line in plain.Split('\n'))
            {
                lines++;
                float w = 0f;
                foreach (char ch in line)
                    if (font.GetCharacterInfo(ch, out CharacterInfo info, FontSize)) w += info.advance;
                widest = Mathf.Max(widest, w);
            }
            // Line height in pixels at FontSize (dynamic fonts report it at their import size).
            float lineHeight = font.lineHeight > 0 && font.fontSize > 0 ? font.lineHeight * FontSize / (float)font.fontSize : FontSize * 1.2f;
            lineHeight = Mathf.Max(lineHeight, FontSize * 1.05f);
            return Mathf.Min(width / (widest * 0.1f), height / (lines * lineHeight * 0.1f));
        }

        /// <summary>Refits a text to its recorded box (after its text changed).</summary>
        public static void Refit(TextMesh tm)
        {
            var box = tm.GetComponent<TextBox>();
            if (box == null) return;
            tm.characterSize = Mathf.Min(box.MaxCharacterSize, Size(tm.font, tm.text, box.Width, box.Height));
            box.Verify(); // and check the real rendered size over the next frames
        }
    }
}
