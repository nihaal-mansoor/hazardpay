using System.Collections.Generic;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A lit glow stick or burning flare lying on the ground (docs/DESIGN-V2.md 12.3). Added by WorldItem.Build on
    /// every machine for ItemKind.LitMarker items: a small point light (green and steady for a glow stick, red and
    /// flickering for a flare). A flare burns out after its time (the host removes it); a glow stick lasts until launch.
    /// Creature AI asks <see cref="InFlareLight"/>: lone Scuttlers keep out of a burning flare's light.
    /// </summary>
    public class LitMarker : MonoBehaviour
    {
        public static readonly List<LitMarker> All = new List<LitMarker>();

        private ItemData item;
        private Light glow;
        private float bornAt;
        private float seed;

        public bool IsFlare => item != null && item.markerSeconds > 0f;
        public float Radius => item != null ? item.markerRange : 0f;

        /// <summary>True if a burning flare lights this point (within ~80% of its light range).</summary>
        public static bool InFlareLight(Vector3 p)
        {
            foreach (LitMarker m in All)
                if (m != null && m.IsFlare && (m.transform.position - p).sqrMagnitude < m.Radius * m.Radius * 0.64f) return true;
            return false;
        }

        public void Init(ItemData data)
        {
            item = data;
            bornAt = Time.time;
            seed = Random.value * 10f;
            var go = new GameObject("MarkerLight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.5f;
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = data.colour;
            glow.range = data.markerRange;
            glow.intensity = IsFlare ? 6f : 1.6f;
            glow.shadows = LightShadows.None;
        }

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void Update()
        {
            if (item == null || glow == null) return;
            if (!IsFlare) return;
            float age = Time.time - bornAt;
            float left = item.markerSeconds - age;
            // A flare sputters, and dies down over its last few seconds.
            float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 9f, seed);
            glow.intensity = 6f * flicker * Mathf.Clamp01(left / 4f);
            if (left <= 0f && (Networking.Net.IsServer || !Networking.Net.IsOnline)) Destroy(gameObject);
        }
    }
}
