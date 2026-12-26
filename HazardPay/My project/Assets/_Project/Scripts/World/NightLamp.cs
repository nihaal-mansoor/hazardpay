using HazardPay.Core;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A sodium work light that comes on at dusk (docs/art/DROSS-THEME.md, the dread layer). Some are failing:
    /// they buzz and stutter, now and then dropping out for a moment.
    /// </summary>
    public class NightLamp : MonoBehaviour
    {
        public Light Light;
        public bool Failing;
        public float Intensity = 55f; // the lamp head is 5 m up: light falls off with distance squared

        private float seed;
        private float dropUntil, nextDrop;

        public static readonly System.Collections.Generic.List<NightLamp> All = new System.Collections.Generic.List<NightLamp>();
        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Start() => seed = Random.value * 100f;

        private void Update()
        {
            if (Light == null) return;
            GameManager gm = GameManager.Instance;
            bool on = gm != null && gm.DayCycle != null && gm.DayCycle.Running &&
                      (gm.DayCycle.Phase == DayPhase.Dusk || gm.DayCycle.IsNight || gm.DayCycle.Phase == DayPhase.Dawn);
            Light.enabled = on;
            if (!on) return;

            float k = 1f;
            if (Failing)
            {
                // A buzzing stutter, and every so often the lamp dies for a moment.
                k = 0.75f + Mathf.PerlinNoise(seed, Time.time * 9f) * 0.35f;
                if (Time.time > nextDrop)
                {
                    nextDrop = Time.time + Random.Range(2.5f, 9f);
                    dropUntil = Time.time + Random.Range(0.06f, 0.35f);
                }
                if (Time.time < dropUntil) k = 0.05f;
            }
            Light.intensity = Intensity * k;
        }
    }
}
