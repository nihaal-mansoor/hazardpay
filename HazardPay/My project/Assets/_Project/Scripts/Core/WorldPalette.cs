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
        private readonly Dictionary<(Color, bool), Material> cache = new Dictionary<(Color, bool), Material>();

        public static WorldPalette Instance
        {
            get
            {
                if (instance == null) instance = FindAnyObjectByType<WorldPalette>();
                return instance;
            }
        }

        private void Awake() => instance = this;

        public Material Get(Color colour, bool emissive = false)
        {
            if (cache.TryGetValue((colour, emissive), out Material cached) && cached != null) return cached;

            Material source = emissive && glow != null ? glow : baseLit;
            Material m = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.15f);
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", colour * 2.2f);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }

            cache[(colour, emissive)] = m;
            return m;
        }
    }
}
