using UnityEngine;

namespace HazardPay.World
{
    /// <summary>Blinks a beacon (its light and glowing lamp) so each landmark has its own signal at night.</summary>
    public class Blinker : MonoBehaviour
    {
        public float Period = 1.2f;
        [Range(0f, 1f)] public float OnFraction = 0.35f;
        public Light Lamp;
        public GameObject Bulb;
        private float offset;

        private void Start() => offset = Random.value * Period;

        private void Update()
        {
            bool on = Mathf.Repeat(Time.time + offset, Period) < Period * OnFraction;
            if (Lamp != null) Lamp.enabled = on;
            if (Bulb != null) Bulb.SetActive(on);
        }
    }
}
