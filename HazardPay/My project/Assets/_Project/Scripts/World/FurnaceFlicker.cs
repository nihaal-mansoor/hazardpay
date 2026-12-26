using UnityEngine;

namespace HazardPay.World
{
    /// <summary>Firelight: the furnace glow breathes and gutters (two layers of noise, never fully dark).</summary>
    [RequireComponent(typeof(Light))]
    public class FurnaceFlicker : MonoBehaviour
    {
        private Light lamp;
        private float baseIntensity, seed;

        private void Start()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            float t = Time.time;
            float slow = Mathf.PerlinNoise(seed, t * 0.6f);
            float fast = Mathf.PerlinNoise(seed + 7f, t * 6f);
            lamp.intensity = baseIntensity * (0.75f + slow * 0.35f + (fast - 0.5f) * 0.18f);
        }
    }
}
