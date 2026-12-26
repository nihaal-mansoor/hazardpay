using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Core
{
    public enum ArtStyleKind
    {
        RustBeltDusk,   // A: toon bands + ink lines, done properly (sky, height fog, SSAO, rim, grade)
        CompanyPrint,   // B: A printed like the company's posters: halftone shadow band, paper grain, misregistered ink, limited palette
        TallowNoir      // C: chiaroscuro: near-black shadows, warm wax and lamp pools, heavy vignette
    }

    /// <summary>
    /// The look pass's style switch (docs/POLISH-PLAN.md, Pass 1): F10 cycles A / B / C live, so they can be compared in the
    /// real level by day and night. The choice is remembered. Every style keeps the toon shading and the ink lines; the
    /// differences live in the shaders (HPLook.hlsl _HP_Look), Core/Look.cs (fog, sky, ink colours) and Core/PostFx.cs (grade).
    /// </summary>
    public class ArtStyle : MonoBehaviour
    {
        private const string Key = "HazardPay.ArtStyle2";

        public static readonly string[] Names =
        {
            "A: Rust Belt Dusk",
            "B: Company Print",
            "C: Tallow Noir"
        };

        public static ArtStyleKind Current { get; private set; }

        private void Start() => Apply((ArtStyleKind)Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, Names.Length - 1), false);

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (DevMode.Enabled && kb != null && kb.f10Key.wasPressedThisFrame)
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
                palette.UseToon = true;
                palette.SetOutlines(true);
                palette.SetInkStyle(style);
            }
            // Re-apply the light at once (fog, sky and ink colours depend on the style), then the grade.
            GameManager.Instance?.DayCycle?.ApplyNow();
            PostFx.Instance?.Snap();
            if (announce) Hud.Toast($"Art style {Names[(int)style]}" + (DevMode.Enabled ? "   (F10: next style)" : ""), 3f);
        }
    }
}
