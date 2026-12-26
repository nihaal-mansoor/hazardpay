using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>What the HUD shows for the object you're looking at.</summary>
    public struct InteractionInfo
    {
        public string Title;     // "Scuttler carcass"
        public string Details;   // "Scuttler Carapace · 12 cr · 1.0 kg · 1 slot"
        public string Action;    // "Hold E: Harvest"
        public bool Allowed;     // false = shown in red with Reason
        public string Reason;    // "Bag full (6/6 slots)"
        public string Hint;      // a second line on screen, only where the player can't do without: what a tap does, or what it costs
        public float HoldSeconds; // 0 = press E; more = hold E this long
    }

    /// <summary>
    /// Anything the player can look at and press (or hold) E on. Highlights itself while targeted.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();
        /// <summary>Trigger colliders the interactor should also consider (things that must never block movement, like the ship pet).</summary>
        public static readonly List<Collider> ExtraColliders = new List<Collider>();

        private Renderer[] renderers;
        private Material[] originals;
        private bool highlighted;

        public abstract InteractionInfo Describe(PlayerRefs player);

        /// <summary>Does the thing. Returns true if it succeeded (used to measure inputs per task).</summary>
        public abstract bool Interact(PlayerRefs player);

        /// <summary>Name of the task this completes, for the input tracker. Null = not a task by itself.</summary>
        public virtual string TaskName => GetType().Name;

        protected virtual void OnEnable() => All.Add(this);

        protected virtual void OnDisable()
        {
            All.Remove(this);
            SetHighlighted(false);
        }

        /// <summary>How brightly it glows while you look at it. Something as big as the buggy would light up like a lamp at the usual strength.</summary>
        protected virtual float HighlightGlow => 0.55f;

        public void SetHighlighted(bool on)
        {
            if (on == highlighted) return;
            highlighted = on;
            WorldPalette palette = WorldPalette.Instance;
            if (palette == null) return;

            if (renderers == null) CacheRenderers();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || originals[i] == null) continue;
                renderers[i].sharedMaterial = on ? HighlightOf(palette, originals[i], HighlightGlow) : originals[i];
            }
        }

        /// <summary>Call after changing this object's materials, so highlighting restores the new ones.</summary>
        public void RefreshHighlightCache()
        {
            bool was = highlighted;
            SetHighlighted(false);
            renderers = null;
            if (was) SetHighlighted(true);
        }

        private static readonly System.Collections.Generic.Dictionary<Material, Material> vertexHighlights = new System.Collections.Generic.Dictionary<Material, Material>();

        /// <summary>The highlighted version of a material. Blender models (vertex-colour toon material) keep their colours and only warm up and glow a little;
        /// the palette's flat glow material would turn them into one plain colour.</summary>
        private static Material HighlightOf(WorldPalette palette, Material original, float glow)
        {
            if (original.HasProperty("_VertexColour") && original.GetFloat("_VertexColour") > 0.5f)
            {
                if (!vertexHighlights.TryGetValue(original, out Material m) || m == null)
                {
                    m = new Material(original) { name = original.name + "_Highlight" };
                    m.SetColor("_BaseColor", Color.Lerp(original.GetColor("_BaseColor"), new Color(1f, 0.85f, 0.5f), 0.25f));
                    m.SetColor("_EmissionColor", new Color(0.3f, 0.2f, 0.08f));
                    vertexHighlights[original] = m;
                }
                return m;
            }
            return palette.Highlight(original, glow);
        }

        private void CacheRenderers()
        {
            renderers = GetComponentsInChildren<Renderer>()
                .Where(r => r.GetComponent<TextMesh>() == null)
                .ToArray();
            originals = renderers.Select(r => r.sharedMaterial).ToArray();
        }
    }
}
