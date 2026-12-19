using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>One flying bit from Fx.Burst: falls, shrinks, disappears.</summary>
    public class FxParticle : MonoBehaviour
    {
        public Vector3 Velocity;
        public float Life = 0.4f;
        private float age;

        private void Update()
        {
            age += Time.deltaTime;
            Velocity += Physics.gravity * Time.deltaTime;
            transform.position += Velocity * Time.deltaTime;
            transform.localScale *= 1f - Time.deltaTime * 2f;
            if (age >= Life) Destroy(gameObject);
        }
    }
}
