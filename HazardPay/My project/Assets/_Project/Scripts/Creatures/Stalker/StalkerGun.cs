using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>The Stalker with a dead contractor's gun: finding one, firing it, and what the crew sees of a shot.</summary>
    public static class StalkerGun
    {
        /// <summary>10% for its first shot ever, 8 points better with each one, never better than 70%.</summary>
        public const float FirstAim = 0.1f, AimPerShot = 0.08f, BestAim = 0.7f;
        public static float HitChance(int shotsFired) => Mathf.Min(BestAim, FirstAim + AimPerShot * shotsFired);

        /// <summary>The most one of its shots hurts: a Sniper Rifle in its hands must not end a healthy contractor in one hit.</summary>
        public const float MostDamage = 35f;

        /// <summary>Tests: it leaves guns where they are.</summary>
        public static bool Forbidden;

        public static bool IsGun(WorldItem w) =>
            w != null && !w.Claimed && w.Item != null && w.Item.kind == ItemKind.Weapon && w.Item.weapon != null && Content.PickupFor(w.Item.weapon) != null;

        public static WorldItem Nearest(Vector3 p, float within)
        {
            WorldItem best = null;
            foreach (WorldItem w in WorldItem.All)
            {
                if (!IsGun(w)) continue;
                float d = Vector3.Distance(w.transform.position, p);
                if (d >= within) continue;
                within = d;
                best = w;
            }
            return best;
        }

        public static Vector3 Muzzle(Creature c) => c.transform.position + Vector3.up * 1.75f + c.transform.forward * 1f + c.transform.right * 0.2f;

        /// <summary>
        /// One shot (host). The first of every night is a warning: it goes past them, close enough to hear. A miss always lands
        /// near them, where they can see it.
        /// </summary>
        public static bool Fire(Creature c, ICreatureTarget t)
        {
            StalkerDirector run = StalkerDirector.Instance;
            WeaponData w = run.Gun;
            float chance = HitChance(run.Shots);
            bool warning = run.WarningDue;
            bool hit = !warning && Random.value < chance;
            run.Fired(warning);

            Vector3 from = Muzzle(c), chest = t.EyePosition + Vector3.down * 0.35f, to = chest;
            if (!hit)
            {
                // One to two metres to the side of them, on whatever is behind.
                Vector3 along = (chest - from).normalized, side = Vector3.Cross(Vector3.up, along).normalized;
                Vector3 past = t.Transform.position + side * ((Random.value < 0.5f ? -1f : 1f) * Random.Range(1f, 1.6f)) + along * Random.Range(0.2f, 0.9f);
                to = past;
                if (Physics.Raycast(past + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) to = ground.point;
            }
            LastMiss = hit ? 0f : Senses.Flat(to - t.Transform.position);
            run.Log($"shot {run.Shots} at {Vector3.Distance(from, chest):0} m: {(warning ? "warning" : $"{chance:0%}")} {(hit ? "HIT" : $"miss by {LastMiss:0.0} m")}");
            Noise.Make(from, w.noiseRadius > 0f ? w.noiseRadius : Noise.Gunshot);
            if (!w.quiet) Sfx.PlayAt(Sfx.Shot, from, 0.9f);
            Show(from, to, w.projectile);
            if (Net.IsOnline) NetGame.Instance?.StalkerShotRpc(from, to, w.projectile);
            if (hit) t.Hurt(Mathf.Min(w.damage, MostDamage), (chest - from).normalized * 1.5f, 0.35f);
            return hit;
        }

        /// <summary>How far the last miss landed from its target.</summary>
        public static float LastMiss { get; private set; }

        /// <summary>Shots this machine has shown (tests).</summary>
        public static int Seen { get; private set; }

        /// <summary>Muzzle flash, tracer and impact, on every machine.</summary>
        public static void Show(Vector3 from, Vector3 to, bool bolt)
        {
            Seen++;
            Vector3 dir = (to - from).normalized;
            if (bolt)
            {
                CrossbowBolt.LaunchVisual(from, dir * 70f);
                return;
            }
            Particles.Burst(Puff.Flash, from, dir, 4);
            Particles.Burst(Puff.Smoke, from, dir + Vector3.up * 0.3f, 3, null, 0.8f);
            Particles.Burst(Puff.Dust, to, Vector3.up, 8, new Color(0.6f, 0.5f, 0.4f, 0.8f), 1.2f);
            Particles.Burst(Puff.Sparks, to, Vector3.up, 5);
            var go = PropKit.Block(null, Vector3.zero, Vector3.one, new Color(1f, 0.82f, 0.5f), default, true);
            go.name = "Tracer";
            Object.Destroy(go.GetComponent<Collider>());
            go.AddComponent<StalkerTracer>().Set(from, to);
        }
    }

    /// <summary>A streak that runs from the muzzle to where the round lands, then is gone.</summary>
    public class StalkerTracer : MonoBehaviour
    {
        private Vector3 from, to;
        private float age;
        private const float Speed = 220f, Length = 7f;

        public void Set(Vector3 a, Vector3 b)
        {
            from = a;
            to = b;
            Place();
        }

        private void Update()
        {
            age += Time.deltaTime;
            Place();
        }

        private void Place()
        {
            float full = Vector3.Distance(from, to), head = Mathf.Min(full, age * Speed + 3f), tail = Mathf.Max(0f, head - Length);
            if (age * Speed > full + Length) { Destroy(gameObject); return; }
            Vector3 dir = (to - from) / Mathf.Max(0.01f, full);
            transform.SetPositionAndRotation(from + dir * (head + tail) * 0.5f, Quaternion.LookRotation(dir));
            transform.localScale = new Vector3(0.035f, 0.035f, Mathf.Max(0.05f, head - tail));
        }
    }
}
