using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Core
{
    public enum ArtStyleKind
    {
        ToonOutlines,
        PlainLowPoly,
        ToonNoOutlines
    }

    /// <summary>
    /// Style test (v0.3 step 2): F10 cycles the art style live, so styles can be compared in the real
    /// level by day and night. The choice is remembered.
    /// </summary>
    public class ArtStyle : MonoBehaviour
    {
        private const string Key = "HazardPay.ArtStyle";

        private static readonly string[] Names =
        {
            "A: Toon + ink outlines",
            "B: Plain low-poly (v0.2 look)",
            "C: Toon, no outlines"
        };

        public static ArtStyleKind Current { get; private set; }

        private void Start() => Apply((ArtStyleKind)PlayerPrefs.GetInt(Key, 0), false);

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame)
                Apply((ArtStyleKind)(((int)Current + 1) % Names.Length), true);
        }

        /// <summary>For tests: 0 = A, 1 = B, 2 = C.</summary>
        public static void Set(int index) => FindAnyObjectByType<ArtStyle>()?.Apply((ArtStyleKind)index, true);

        public void Apply(ArtStyleKind style, bool announce)
        {
            Current = style;
            PlayerPrefs.SetInt(Key, (int)style);
            WorldPalette palette = WorldPalette.Instance;
            if (palette != null)
            {
                palette.UseToon = style != ArtStyleKind.PlainLowPoly;
                palette.SetOutlines(style == ArtStyleKind.ToonOutlines);
            }
            if (announce) Hud.Toast($"Art style {Names[(int)style]}   (F10: next style)", 3f);
        }
    }
}
