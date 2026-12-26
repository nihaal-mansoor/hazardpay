using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// A creature's death, animated on its body: the legs buckle (a short sag), the body tips over with gravity and
    /// thumps into the dirt (dust, a small bounce), then lies still apart from one or two last twitches.
    /// Added by <c>Creature.BecomeCarcass</c> on every machine; removes itself when done.
    /// </summary>
    public class DeathFall : MonoBehaviour
    {
        private Transform body;
        private Quaternion fromRot, toRot;
        private Vector3 fromPos, toPos;
        private float start, sag, fall;
        private float landedAt = -1f;
        private Vector3 size;
        private bool heavy;
        private float[] twitchAt;
        private Vector3[] twitchAxis;

        public static void Play(Transform body, Quaternion toRot, Vector3 toPos, Vector3 size, bool heavy)
        {
            if (body == null) return;
            DeathFall old = body.GetComponent<DeathFall>();
            if (old != null) Destroy(old);
            DeathFall d = body.gameObject.AddComponent<DeathFall>();
            d.body = body;
            d.fromRot = body.localRotation;
            d.fromPos = body.localPosition;
            d.toRot = toRot;
            d.toPos = toPos;
            d.size = size;
            d.heavy = heavy;
            d.start = Time.time;
            d.sag = heavy ? 0.35f : 0.12f;                          // legs give way
            d.fall = heavy ? 0.75f : 0.32f + size.y * 0.15f;       // then it goes over
            int n = heavy ? 1 : Random.Range(1, 3);
            d.twitchAt = new float[n];
            d.twitchAxis = new Vector3[n];
            float t = d.sag + d.fall + Random.Range(0.45f, 0.8f);
            for (int i = 0; i < n; i++)
            {
                d.twitchAt[i] = t;
                d.twitchAxis[i] = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
                t += Random.Range(0.6f, 1.3f);
            }
        }

        private void Update()
        {
            if (body == null)
            {
                Destroy(this);
                return;
            }
            float t = Time.time - start;

            Quaternion rot;
            Vector3 pos;
            if (t < sag)
            {
                // Knees go: a quick drop with a slight nose-dip.
                float e = t / sag;
                e = e * e;
                rot = fromRot * Quaternion.Euler(8f * e, 0f, 0f);
                pos = Vector3.Lerp(fromPos, Vector3.Lerp(fromPos, toPos, 0.5f), e);
            }
            else if (t < sag + fall)
            {
                // Over it goes, faster and faster (gravity), from the sagged pose to the final one.
                float e = (t - sag) / fall;
                e = e * e * e;
                Quaternion sagRot = fromRot * Quaternion.Euler(8f, 0f, 0f);
                rot = Quaternion.Slerp(sagRot, toRot, e);
                pos = Vector3.Lerp(Vector3.Lerp(fromPos, toPos, 0.5f), toPos, e);
            }
            else
            {
                if (landedAt < 0f) Land();
                float since = Time.time - landedAt;
                // A small bounce off the ground, dying out fast.
                float bounce = Mathf.Sin(since * 22f) * Mathf.Exp(-since * 9f) * (heavy ? 3f : 7f);
                rot = toRot * Quaternion.Euler(0f, 0f, -bounce);
                pos = toPos + Vector3.up * Mathf.Abs(bounce) * 0.004f;

                // The last twitches: a sharp jerk that eases back.
                for (int i = 0; i < twitchAt.Length; i++)
                {
                    float u = (t - twitchAt[i]) / 0.16f;
                    if (u < 0f || u > 1f) continue;
                    float k = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.4f);
                    rot *= Quaternion.AngleAxis(k * 9f, twitchAxis[i]);
                }

                float end = twitchAt[twitchAt.Length - 1] + 0.3f;
                if (t > end && since > 0.6f)
                {
                    body.localRotation = toRot;
                    body.localPosition = toPos;
                    Destroy(this);
                    return;
                }
            }
            body.localRotation = rot;
            body.localPosition = pos;
        }

        private void Land()
        {
            landedAt = Time.time;
            Vector3 ground = body.position;
            ground.y = transform.root.position.y + 0.05f;
            int count = heavy ? 26 : Mathf.Clamp(Mathf.RoundToInt(size.x * size.z * 18f), 6, 16);
            Particles.Burst(Puff.Dust, ground, Vector3.up, count, null, heavy ? 1.6f : 0.8f);
            Sfx.PlayAt(Sfx.HeavyStep, ground, heavy ? 1f : 0.55f);
        }
    }
}
