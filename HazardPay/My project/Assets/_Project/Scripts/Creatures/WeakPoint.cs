using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    public enum HitZone
    {
        Body,
        Armor,
        Weak,
        Immune
    }

    /// <summary>What a hit did, for hitmarkers and sounds.</summary>
    public struct HitResult
    {
        public bool Landed;
        public bool Killed;
        public bool Staggered;
        public HitZone Zone;
    }

    /// <summary>
    /// A glowing spot that takes extra damage. Most weak points only open (pop out and glow) while the
    /// creature winds up an attack or is staggered; the Burrow Mother's sacs are always open and can be destroyed.
    /// </summary>
    public class WeakPoint : MonoBehaviour
    {
        public bool AlwaysExposed;
        /// <summary>Destructible weak points (boss sacs) have health; 0 = not destructible.</summary>
        public float Health;
        /// <summary>The Kiter's gas bladder: a hit pops it and drops the animal (Creature.TakeHit). It breathes slowly instead of pulsing.</summary>
        public bool Bladder;
        /// <summary>Multiplies the open size (the bladder swells when its animal lifts off).</summary>
        public float SizeScale = 1f;

        public bool Exposed { get; private set; }
        public bool Destroyed { get; private set; }

        private Vector3 openScale;
        private Collider col;
        private Renderer rend;
        private Material openMaterial, closedMaterial;
        private Color designedColour;
        private ColourblindMode builtFor;

        public void Setup(Color colour)
        {
            openScale = transform.localScale;
            col = GetComponent<Collider>();
            rend = GetComponent<Renderer>();
            designedColour = colour;
            BuildMaterials();
            SetExposed(AlwaysExposed, true);
        }

        /// <summary>The glow colour follows the colourblind setting (Settings.WeakPointColour).</summary>
        private void BuildMaterials()
        {
            WorldPalette palette = WorldPalette.Instance;
            if (palette == null) return;
            builtFor = Settings.Colourblind;
            Color colour = Settings.WeakPointColour(designedColour);
            openMaterial = palette.Get(colour, true, 0.8f); // bright, but its colour still reads (at full glow it burns out to white)
            closedMaterial = palette.Get(colour * 0.35f);
        }

        public void SetExposed(bool exposed, bool force = false)
        {
            if (Destroyed) exposed = false;
            if (!force && (exposed || AlwaysExposed) == Exposed) return;
            Exposed = exposed || (AlwaysExposed && !Destroyed);
            if (col != null) col.enabled = Exposed;
            if (rend != null) rend.sharedMaterial = Exposed ? openMaterial : closedMaterial;
        }

        private void Update()
        {
            if (Destroyed) return;
            if (builtFor != Settings.Colourblind && openMaterial != null)
            {
                // The colourblind mode was changed in the settings: recolour live.
                BuildMaterials();
                if (rend != null) rend.sharedMaterial = Exposed ? openMaterial : closedMaterial;
            }
            // Closed weak points shrink into the body; open ones pulse.
            float pulse = Exposed ? 1f + Mathf.Sin(Time.time * (Bladder ? 1.7f : 12f)) * (Bladder ? 0.03f : 0.08f) : 0.45f;
            transform.localScale = Vector3.MoveTowards(transform.localScale, openScale * pulse * SizeScale, Time.deltaTime * (Bladder ? 1f : 4f));
        }

        /// <summary>Damages a destructible weak point. Returns true if this hit destroyed it.</summary>
        public bool Damage(float amount)
        {
            if (Health <= 0f || Destroyed) return false;
            Health -= amount;
            if (Health > 0f) return false;
            Destroyed = true;
            Exposed = false;
            if (col != null) col.enabled = false;
            transform.localScale = openScale * 0.3f;
            if (rend != null) rend.sharedMaterial = WorldPalette.Instance.Get(new Color(0.15f, 0.05f, 0.05f));
            return true;
        }
    }
}
