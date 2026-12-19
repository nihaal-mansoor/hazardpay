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

        public bool Exposed { get; private set; }
        public bool Destroyed { get; private set; }

        private Vector3 openScale;
        private Collider col;
        private Renderer rend;
        private Material openMaterial, closedMaterial;

        public void Setup(Color colour)
        {
            openScale = transform.localScale;
            col = GetComponent<Collider>();
            rend = GetComponent<Renderer>();
            WorldPalette palette = WorldPalette.Instance;
            openMaterial = palette.Get(colour, true);
            closedMaterial = palette.Get(colour * 0.35f);
            SetExposed(AlwaysExposed, true);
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
            // Closed weak points shrink into the body; open ones pulse.
            float pulse = Exposed ? 1f + Mathf.Sin(Time.time * 12f) * 0.08f : 0.45f;
            transform.localScale = Vector3.MoveTowards(transform.localScale, openScale * pulse, Time.deltaTime * 4f);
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
