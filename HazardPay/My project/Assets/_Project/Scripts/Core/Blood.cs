using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Blood on creature hits: a directional spray, droplets that arc, land and leave fading stains on whatever they hit
    /// (ground and walls), a short burst on kills, and a small pool under carcasses. Kept sparse on purpose: a mark, not gore.
    /// Each species has its own colour. With Settings.Blood off, hits throw dust puffs instead.
    /// Stains are one pooled particle system (capped, fading over ~25 s); every stain sits at its own tiny height so
    /// two never z-fight. Unlit like all particles, so they dim with the night (Particle.shader).
    /// </summary>
    public static class Blood
    {
        private const int MaxStains = 40;
        private const float StainLife = 25f;

        private static ParticleSystem stains;
        private static Material stainMat;
        private static Texture2D blobTex;
        private static Runner runner;

        private struct Pending { public float at; public Vector3 pos, normal; public Color colour; public float size; }
        private static readonly List<Pending> pending = new List<Pending>();

        // ---------- Species colours ----------

        /// <summary>Main blood colour and an occasional second colour (Lurker: a green tinge).</summary>
        public static Color Tint(string creature, out Color alt)
        {
            string n = creature == null ? "" : creature.ToLowerInvariant();
            alt = Color.clear;
            if (n.Contains("scuttler")) return new Color(0.557f, 0.106f, 0.078f); // #8E1B14
            if (n.Contains("rustback")) return new Color(0.62f, 0.20f, 0.07f);
            if (n.Contains("lurker")) { alt = new Color(0.22f, 0.50f, 0.16f); return new Color(0.52f, 0.07f, 0.10f); }
            if (n.Contains("siphon")) return new Color(0.62f, 0.08f, 0.36f);
            if (n.Contains("mother") || n.Contains("burrow")) return new Color(0.42f, 0.05f, 0.07f);
            return new Color(0.56f, 0.10f, 0.07f);
        }

        /// <summary>Unlit particles dim with the night: lift the blood so it still reads.</summary>
        private static Color Bright(Color c) => new Color(Mathf.Min(1f, c.r * 1.4f + 0.04f), Mathf.Min(1f, c.g * 1.25f + 0.02f), Mathf.Min(1f, c.b * 1.25f + 0.02f), 1f); // toward #C8321F for the scuttler

        private static Color Pick(Color main, Color alt) => alt.a > 0f && Random.value < 0.3f ? alt : Color.Lerp(main, main * 0.65f, Random.value);

        // ---------- Hits ----------

        /// <summary>A flesh or weak-point hit (armour hits throw sparks elsewhere).</summary>
        public static void Hit(HitInfo hit, HitZone zone)
        {
            Creature c = hit.Collider != null ? hit.Collider.GetComponentInParent<Creature>() : null;
            Vector3 back = -hit.Direction;
            if (!Settings.Blood)
            {
                Particles.Burst(Puff.Dust, hit.Point, back, 4, new Color(0.6f, 0.5f, 0.4f, 0.5f), 0.6f);
                return;
            }
            Color main = Tint(c != null ? c.Data.displayName : null, out Color alt);
            bool weak = zone == HitZone.Weak;
            float k = (hit.Melee ? 1f : 0.75f) * (weak ? 1.6f : 1f);

            // Spray: a fan back at the attacker, a tighter exit spray the other way.
            Color spray = Bright(main);
            Particles.Burst(Puff.BloodRust, hit.Point, back, Mathf.RoundToInt(6 * k), spray, 0.7f);
            Particles.Burst(Puff.BloodRust, hit.Point, hit.Direction, Mathf.RoundToInt(2 * k), spray, 0.5f);
            if (alt.a > 0f) Particles.Burst(Puff.BloodRust, hit.Point, back, 2, Bright(alt), 0.6f);

            // Droplets that fly, land and stain.
            int drops = Mathf.RoundToInt(1.4f * k);
            for (int i = 0; i < drops; i++)
            {
                Vector3 dir = (back * 0.8f + hit.Direction * (Random.value < 0.3f ? 1.4f : 0f) + Random.insideUnitSphere * 0.7f + Vector3.up * 0.25f).normalized;
                Throw(hit.Point, dir * Random.Range(1.8f, 4.6f), Pick(main, alt), Random.Range(0.08f, 0.16f));
            }
        }

        /// <summary>The killing blow: a short burst and a couple of drops.</summary>
        public static void Kill(Creature c)
        {
            Vector3 p = c.transform.position + Vector3.up * 0.5f;
            if (!Settings.Blood)
            {
                Particles.Burst(Puff.Dust, p, Vector3.up, 6, new Color(0.6f, 0.5f, 0.4f, 0.5f), 0.7f);
                return;
            }
            Color main = Tint(c.Data.displayName, out Color alt);
            float size = c.Data.role == CreatureRole.Boss ? 2f : 1f;
            Particles.Burst(Puff.BloodRust, p, Vector3.up, Mathf.RoundToInt(10 * size), Bright(main), 0.8f);
            for (int i = 0; i < Mathf.RoundToInt(2 * size); i++)
            {
                Vector3 dir = (Random.onUnitSphere + Vector3.up * 0.6f).normalized;
                Throw(p, dir * Random.Range(2f, 5.5f), Pick(main, alt), Random.Range(0.14f, 0.26f) * size);
            }
        }

        /// <summary>One drop off a wounded animal, straight down: a trail to follow (a puff of dust with blood switched off).</summary>
        public static void Drip(Vector3 from, string creature, float size)
        {
            if (!Settings.Blood)
            {
                Particles.Burst(Puff.Dust, from, Vector3.up, 2, new Color(0.6f, 0.5f, 0.4f, 0.5f), 0.4f);
                return;
            }
            Color main = Tint(creature, out Color alt);
            float ground = Land.Height(from.x, from.z);
            Queue(new Vector3(from.x + Random.Range(-0.25f, 0.25f), ground, from.z + Random.Range(-0.25f, 0.25f)), Vector3.up, Pick(main, alt), size, Time.time + 0.15f);
        }

        // ---------- Droplets and stains ----------

        /// <summary>Flies one droplet along an arc (stepped, a ray per segment) and queues a stain where it lands.</summary>
        private static void Throw(Vector3 from, Vector3 velocity, Color colour, float size)
        {
            Vector3 p = from, v = velocity;
            const float dt = 0.05f;
            for (int i = 0; i < 24; i++)
            {
                Vector3 next = p + v * dt;
                if (Physics.Linecast(p, next, out RaycastHit h, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<Creature>() != null) return; // lands on the creature: no stain
                    Queue(h.point, h.normal, colour, size, Time.time + i * dt);
                    return;
                }
                p = next;
                v += Physics.gravity * dt;
            }
        }

        private static void Queue(Vector3 pos, Vector3 normal, Color colour, float size, float at)
        {
            EnsureRunner();
            pending.Add(new Pending { at = at, pos = pos, normal = normal, colour = colour, size = size });
        }

        private static int counter;

        private static void Stain(Pending d)
        {
            EnsureStains();
            // Each stain hugs the surface at its own height (3 to 5 cm, cycling), so overlapping ones never z-fight.
            float lift = 0.03f + (counter++ % 24) * 0.0009f;
            Quaternion rot = Quaternion.LookRotation(d.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            var e = new ParticleSystem.EmitParams
            {
                position = d.pos + d.normal * lift,
                rotation3D = rot.eulerAngles,
                startSize = d.size * Random.Range(0.9f, 1.3f),
                startColor = new Color(d.colour.r, d.colour.g, d.colour.b, 1f),
                startLifetime = StainLife,
                velocity = Vector3.zero
            };
            stains.Emit(e, 1);
        }

        private static void EnsureStains()
        {
            if (stains != null) return;
            stains = Particles.Make("BloodStains", false, null, MaxStains);
            var main = stains.main;
            main.startRotation3D = true;
            main.startSpeed = 0f;
            var col = stains.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.9f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = stains.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = StainMaterial;
            stains.Play();
        }

        private static Material StainMaterial
        {
            get
            {
                if (stainMat != null) return stainMat;
                stainMat = new Material(Particles.Mat(false)) { name = "FX_BloodStain", mainTexture = BlobTexture };
                return stainMat;
            }
        }

        /// <summary>A ragged splat: a hard-edged blob with lobes and a few satellite spots (chunky, toon).</summary>
        private static Texture2D BlobTexture
        {
            get
            {
                if (blobTex != null) return blobTex;
                const int n = 64;
                blobTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "BloodBlob", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var rng = new System.Random(7);
                float[] lobe = new float[7], phase = new float[7];
                for (int i = 0; i < 7; i++) { lobe[i] = (float)rng.NextDouble() * 0.12f; phase[i] = (float)rng.NextDouble() * 6.28f; }
                var spots = new Vector3[5];
                for (int i = 0; i < 5; i++)
                {
                    float a = (float)rng.NextDouble() * 6.28f, d = 0.62f + (float)rng.NextDouble() * 0.18f;
                    spots[i] = new Vector3(Mathf.Cos(a) * d, Mathf.Sin(a) * d, 0.05f + (float)rng.NextDouble() * 0.07f);
                }
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Vector2 q = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                    float ang = Mathf.Atan2(q.y, q.x), d = q.magnitude;
                    float r = 0.42f;
                    for (int i = 0; i < 7; i++) r += lobe[i] * Mathf.Sin(ang * (i + 2) + phase[i]);
                    float a = Mathf.Clamp01((r - d) * 14f + 0.5f);
                    foreach (Vector3 s in spots) a = Mathf.Max(a, Mathf.Clamp01((s.z - Vector2.Distance(q, s)) * 30f + 0.5f));
                    float depth = Mathf.Clamp01((r - d) / 0.28f); float shade = Mathf.Lerp(0.5f, 1.15f, depth); // dark ragged rim, lighter wet centre
                    px[y * n + x] = new Color(Mathf.Min(1f, shade), Mathf.Min(1f, shade * 0.97f), Mathf.Min(1f, shade * 0.97f), a);
                }
                blobTex.SetPixels(px);
                blobTex.Apply();
                return blobTex;
            }
        }

        // ---------- Pool under a carcass ----------

        /// <summary>A pool that spreads under a fresh carcass over a few seconds, then fades before the body goes.</summary>
        public static void Pool(GameObject body, string creature)
        {
            if (!Settings.Blood || body == null) return;
            Color main = Tint(creature, out _);
            var go = new GameObject("BloodPool");
            go.AddComponent<BloodPool>().Begin(body, main);
        }

        private class BloodPool : MonoBehaviour
        {
            private Mesh mesh;
            private Color colour;
            private float size, born;
            private Color32[] cols = new Color32[4];

            public void Begin(GameObject body, Color c)
            {
                colour = c;
                born = Time.time;
                Bounds b = new Bounds(body.transform.position, Vector3.zero);
                foreach (Renderer r in body.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                size = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.5f, 0.4f, 1.6f);
                Vector3 from = new Vector3(b.center.x, body.transform.position.y + 1.2f, b.center.z);
                Vector3 pos = new Vector3(from.x, body.transform.position.y, from.z);
                Vector3 n = Vector3.up;
                if (Physics.Raycast(from, Vector3.down, out RaycastHit h, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && h.collider.GetComponentInParent<Creature>() == null) { pos = h.point; n = h.normal; }
                transform.position = pos + n * (0.02f + Random.value * 0.005f); // below the droplet stains (they start at 3 cm)
                transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

                mesh = new Mesh { name = "BloodPool" };
                mesh.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
                mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = StainMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                transform.localScale = Vector3.one * 0.1f;
                Apply(0f);
            }

            private void Apply(float alpha)
            {
                var c = (Color32)new Color(Mathf.Min(1f, colour.r * 1.0f), Mathf.Min(1f, colour.g * 1.0f), Mathf.Min(1f, colour.b * 1.0f), alpha);
                for (int i = 0; i < 4; i++) cols[i] = c;
                mesh.colors32 = cols;
            }

            private void Update()
            {
                float t = Time.time - born;
                float grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 7f), 2f);   // spreads fast, then slows
                transform.localScale = Vector3.one * Mathf.Lerp(0.15f, size, grow);
                float alpha = Mathf.Clamp01(t / 0.5f) * 1f * (1f - Mathf.Clamp01((t - 90f) / 25f));
                if (Time.frameCount % 4 == 0) Apply(alpha);
                if (t > 116f) Destroy(gameObject);
            }

            private void OnDestroy()
            {
                if (mesh != null) Destroy(mesh);
            }
        }

        // ---------- Runner (delays stains until the droplet lands) ----------

        private static void EnsureRunner()
        {
            if (runner != null) return;
            runner = new GameObject("BloodRunner").AddComponent<Runner>();
            Object.DontDestroyOnLoad(runner.gameObject);
        }

        private class Runner : MonoBehaviour
        {
            private void Update()
            {
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    if (Time.time < pending[i].at) continue;
                    Stain(pending[i]);
                    pending.RemoveAt(i);
                }
            }
        }
    }
}
