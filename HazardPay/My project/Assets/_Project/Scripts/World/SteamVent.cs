using HazardPay.Core;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Steam: a lazy wisp most of the time and a hissing jet every few seconds. A scalding vent (in the plant's pipe
    /// rooms) hurts and shoves anyone standing in the jet, until its valve is shut. Ground vents outside are scenery.
    /// </summary>
    public class SteamVent : MonoBehaviour
    {
        public bool Scalding;
        public float Reach = 3.2f;
        public bool Active { get; private set; } = true;

        private ParticleSystem steam;
        private float idleRate, nextBurst, burstUntil, nextScald;

        public static SteamVent Build(Transform parent, Vector3 localPos, Vector3 localDirection, bool scalding, float idleRate = 6f)
        {
            var go = new GameObject(scalding ? "ScaldVent" : "SteamVent");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation(localDirection);
            var vent = go.AddComponent<SteamVent>();
            vent.Scalding = scalding;
            vent.idleRate = idleRate;
            vent.steam = Particles.SteamLoop(go.transform, Vector3.zero, Vector3.forward, idleRate);
            vent.nextBurst = Time.time + Random.Range(1f, 6f);
            return vent;
        }

        public void SetActive(bool on)
        {
            Active = on;
            var e = steam.emission;
            e.rateOverTime = on ? idleRate : 0f;
            if (!on) burstUntil = 0f;
        }

        private void Update()
        {
            if (!Active || steam == null) return;
            var main = steam.main;
            var e = steam.emission;
            if (Time.time >= nextBurst)
            {
                burstUntil = Time.time + Random.Range(1.2f, 2.2f);
                nextBurst = burstUntil + Random.Range(3.5f, 8f);
                Sfx.PlayAtLocal(Sfx.Hiss, transform.position, Scalding ? 0.9f : 0.5f);
            }
            bool bursting = Time.time < burstUntil;
            e.rateOverTime = bursting ? idleRate * 10f : idleRate;
            // Unlit particles glow in the dark; steam takes its brightness from the light around it instead.
            float light = Mathf.Clamp01(RenderSettings.ambientLight.grayscale * 3.2f + 0.12f);
            main.startColor = new Color(0.85f * light, 0.85f * light, 0.82f * light, 0.35f);
            main.startSpeedMultiplier = bursting ? 2.4f : 1f;

            if (!bursting || !Scalding || Time.time < nextScald) return;
            GameManager gm = GameManager.Instance;
            PlayerRefs p = gm != null ? gm.Player : null;
            if (p == null || !p.Health.IsAlive) return;
            Vector3 to = p.transform.position + Vector3.up * 1f - transform.position;
            float along = Vector3.Dot(to, transform.forward);
            if (along < 0f || along > Reach) return;
            float off = (to - transform.forward * along).magnitude;
            if (off > 0.5f + along * 0.18f) return;
            nextScald = Time.time + 0.6f;
            Vector3 push = transform.forward;
            push.y = 0f;
            p.Hurt(6f, push.normalized * 4f, 0.2f);
        }
    }
}
