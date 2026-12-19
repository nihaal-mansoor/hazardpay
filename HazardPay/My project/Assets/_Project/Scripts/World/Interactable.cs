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
        public float HoldSeconds; // 0 = press E; more = hold E this long
    }

    /// <summary>
    /// Anything the player can look at and press (or hold) E on. Highlights itself while targeted.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();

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
                renderers[i].sharedMaterial = on ? palette.Highlight(originals[i]) : originals[i];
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

        private void CacheRenderers()
        {
            renderers = GetComponentsInChildren<Renderer>()
                .Where(r => r.GetComponent<TextMesh>() == null)
                .ToArray();
            originals = renderers.Select(r => r.sharedMaterial).ToArray();
        }
    }
}
