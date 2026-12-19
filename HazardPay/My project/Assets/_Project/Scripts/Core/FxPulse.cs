using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>Makes a warning ring pulse so it catches the eye.</summary>
    public class FxPulse : MonoBehaviour
    {
        private Vector3 baseScale;

        private void Start() => baseScale = transform.localScale;

        private void Update()
        {
            float k = 1f + Mathf.Sin(Time.time * 14f) * 0.06f;
            transform.localScale = new Vector3(baseScale.x * k, baseScale.y, baseScale.z * k);
        }
    }
}
