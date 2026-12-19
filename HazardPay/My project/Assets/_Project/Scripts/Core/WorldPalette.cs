using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Hands out grey-box materials in any colour, based on two material assets
    /// (so the right shaders are included in builds).
    /// </summary>
    public class WorldPalette : MonoBehaviour
    {
        public Material baseLit;
        public Material glow;
        [Tooltip("Material using the HazardPay/WorldText shader, so signs are hidden behind walls.")]
        public Material worldText;

        private Material textMaterial;

        /// <summary>Material for 3D signs, kept in sync with the font's texture.</summary>
        public Material TextMaterial(Font font)
        {
            if (worldText == null) return font.material;
            if (textMaterial == null)
            {
                textMaterial = new Material(worldText) { mainTexture = font.material.mainTexture };
                Font.textureRebuilt += rebuilt =>
                {
                    if (rebuilt == font && textMaterial != null) textMaterial.mainTexture = font.material.mainTexture;
                };
            }
            return textMaterial;
        }

        private static WorldPalette instance;
        private readonly Dictionary<(Color, float), Material> cache = new Dictionary<(Color, float), Material>();

        public static WorldPalette Instance
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<WorldPalette>();
                return instance;
            }
        }

        private void Awake() => instance = this;

        /// <summary>A glowing, brighter version of a material, used to highlight what you're looking at.</summary>
        public Material Highlight(Material original)
        {
            Color c = original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") : Color.white;
            c = Color.Lerp(c, new Color(1f, 0.85f, 0.5f), 0.25f); // a warm tint, keeps the object's own colour
            c.a = 1f;
            return Get(c, true, 0.55f);
        }

        public Material Get(Color colour, bool emissive = false) => Get(colour, emissive, 2.2f);

        /// <summary>A material in this colour. glowStrength is only used when emissive (0 = no glow).</summary>
        public Material Get(Color colour, bool emissive, float glowStrength)
        {
            float key = emissive ? glowStrength : 0f;
            if (cache.TryGetValue((colour, key), out Material cached) && cached != null) return cached;

            Material source = emissive && glow != null ? glow : baseLit;
            Material m = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.15f);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                Color emission = colour * glowStrength;
                emission.a = 1f;
                m.SetColor("_EmissionColor", emission);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }

            cache[(colour, key)] = m;
            return m;
        }
    }
}
