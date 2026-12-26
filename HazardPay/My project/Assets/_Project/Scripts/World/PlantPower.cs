using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Tier 1 of Rendering Plant 3 (the Intake) runs on dim sodium light until someone throws the main breaker; then its
    /// work lights come up to full, bank by bank out from the breaker (docs/DESIGN-V2.md 5.3). The lower tiers keep their
    /// own light (red emergency, cold blue) either way. Follows <see cref="BreakerSwitch.On"/>, so it's in step in co-op.
    /// </summary>
    public class PlantPower : MonoBehaviour
    {
        private const float DimFactor = 0.3f;

        private class Fitting
        {
            public Light Lamp;
            public Renderer Panel;
            public Color Colour;
            public float Full, Delay;
        }

        public BreakerSwitch Breaker;
        private readonly List<Fitting> fittings = new List<Fitting>();
        private bool shown, settled = true;
        private float changedAt;

        /// <summary>Registers a Tier 1 lamp at its full brightness; it starts dim.</summary>
        public void Add(Light lamp, Renderer panel, Color colour)
        {
            var f = new Fitting { Lamp = lamp, Panel = panel, Colour = colour, Full = lamp.intensity };
            fittings.Add(f);
            Show(f, false);
        }

        private void Show(Fitting f, bool powered)
        {
            if (f.Lamp != null) f.Lamp.intensity = powered ? f.Full : f.Full * DimFactor;
            if (f.Panel != null && WorldPalette.Instance != null)
                f.Panel.sharedMaterial = WorldPalette.Instance.Get(f.Colour * (powered ? 1f : 0.55f), true, powered ? 2.2f : 0.7f);
        }

        private void Update()
        {
            if (Breaker == null) return;
            bool on = Breaker.On;
            if (on != shown)
            {
                shown = on;
                settled = false;
                changedAt = Time.time;
                foreach (Fitting f in fittings)
                    f.Delay = f.Lamp != null ? Vector3.Distance(f.Lamp.transform.position, Breaker.transform.position) * 0.03f : 0f;
            }
            if (settled) return;
            float since = Time.time - changedAt;
            bool all = true;
            foreach (Fitting f in fittings)
            {
                if (since >= f.Delay) Show(f, on);
                else all = false;
            }
            settled = all;
        }
    }
}
