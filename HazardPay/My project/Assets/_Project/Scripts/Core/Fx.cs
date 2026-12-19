using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>Cheap grey-box effects: bursts of little glowing bits (goo, sparks, dust).</summary>
    public static class Fx
    {
        public static void Burst(Vector3 point, Color colour, int count, float speed = 3f, float size = 0.07f)
        {
            WorldPalette palette = WorldPalette.Instance;
            if (palette == null) return;
            Material m = palette.Get(colour, true);
            for (int i = 0; i < count; i++)
            {
                GameObject bit = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(bit.GetComponent<Collider>());
                bit.transform.position = point;
                bit.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.4f);
                var r = bit.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var p = bit.AddComponent<FxParticle>();
                p.Velocity = (Random.onUnitSphere + Vector3.up * 0.8f) * speed * Random.Range(0.5f, 1f);
                p.Life = Random.Range(0.25f, 0.5f);
            }
        }

        /// <summary>A flat glowing ring on the ground (boss tremor warning). Returns it so the caller can remove it.</summary>
        public static GameObject GroundRing(Vector3 position, float radius, Color colour)
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(ring.GetComponent<Collider>());
            ring.name = "WarningRing";
            ring.transform.position = position + Vector3.up * 0.05f;
            ring.transform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
            ring.GetComponent<Renderer>().sharedMaterial = WorldPalette.Instance.Get(colour, true);
            ring.AddComponent<FxPulse>();
            return ring;
        }
    }
}
