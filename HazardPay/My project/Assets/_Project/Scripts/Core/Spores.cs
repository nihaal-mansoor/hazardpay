using System.Collections.Generic;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HazardPay.Core
{
    /// <summary>
    /// The air in The Canopy. Spores drift everywhere under the caps and hang thick in a few places (and where the Walking Tree's caps
    /// burst). Without a Gas Mask they eat at your health: thin air only wears you down, thick air can kill. Every machine looks after
    /// its own contractor. Sits on the forest's root, so it needs no place in the scene.
    /// </summary>
    public class Spores : MonoBehaviour
    {
        private const int CanopyId = 5;
        private const float BreathSeconds = 4f, ThinDamage = 2f, ThickDamage = 4f;
        /// <summary>Thin air never takes the last of your health.</summary>
        private const float ThinFloor = 15f;
        private const float FirstBreath = 2f, CoughGap = 0.22f;
        private const float ThinTint = 0.22f, ThickTint = 0.55f, TintSpeed = 0.5f;
        private const float MoteRate = 38f, PuffRate = 5f, DriftRate = 7f, DriftSeenFrom = 95f, DriftTop = 6f;

        private static readonly Color Lilac = new Color(0.80f, 0.70f, 0.95f), Yellow = new Color(0.90f, 0.80f, 0.42f);
        private static readonly Color TintFilter = new Color(0.94f, 0.88f, 0.62f);

        private struct Cloud
        {
            public Vector3 At;
            public float Radius, Until;
        }

        private static readonly List<Cloud> clouds = new List<Cloud>();

        private Transform around;
        private ParticleSystem motes, puffs;
        private readonly List<(Vector3 at, ParticleSystem haze)> drifts = new List<(Vector3, ParticleSystem)>();
        private Volume tint;
        private float breath = FirstBreath, coughAt = -1f;
        private int warnedRun = -1;

        /// <summary>The local contractor is breathing spores without a mask.</summary>
        public static bool Choking { get; private set; }

        /// <summary>A cloud that hangs in the air for a while (every machine makes its own).</summary>
        public static void AddCloud(Vector3 at, float radius, float seconds)
        {
            clouds.RemoveAll(c => Time.time > c.Until);
            clouds.Add(new Cloud { At = at, Radius = radius, Until = Time.time + seconds });
            ParticleSystem haze = Haze("SporeCloud", null, radius, 3f, 26f, 60);
            haze.transform.position = at;
            ParticleSystem.MainModule main = haze.main;
            main.loop = false;
            main.duration = Mathf.Max(0.5f, seconds - 3f);
            main.startColor = Shade(Yellow, 0.5f);
            main.stopAction = ParticleSystemStopAction.Destroy;
            haze.Play();
        }

        /// <summary>0 clean air, 1 thin, 2 thick.</summary>
        public static int Thickness(Vector3 p)
        {
            foreach (Cloud c in clouds)
                if (Time.time < c.Until && Near(c.At, p, c.Radius)) return 2;
            if (Regions.At(p) != CanopyId) return 0;
            if (p.y < Land.Height(p.x, p.z) + DriftTop)
                foreach (Vector3 d in CanopyMap.Drifts)
                    if (new Vector2(p.x - d.x, p.z - d.y).sqrMagnitude < d.z * d.z) return 2;
            return 1;
        }

        private static bool Near(Vector3 a, Vector3 b, float r)
        {
            Vector3 d = a - b;
            return d.x * d.x + d.z * d.z < r * r && Mathf.Abs(d.y) < 5f;
        }

        private void Start()
        {
            around = new GameObject("Spores").transform;
            around.SetParent(transform, false);
            motes = Specks();
            puffs = Haze("SporePuffs", around, 15f, 5f, 0f, 60);
            puffs.Play();
            foreach (Vector3 d in CanopyMap.Drifts)
            {
                var at = new Vector3(d.x, Land.Height(d.x, d.y), d.y);
                ParticleSystem haze = Haze("SporeDrift", transform, d.z, 3.5f, DriftRate, 70);
                haze.transform.position = at;
                drifts.Add((at, haze));
            }

            // Its own layer over the picture (PostFx is priority 10), faded in by weight.
            tint = new GameObject("SporeTint").AddComponent<Volume>();
            tint.transform.SetParent(transform, false);
            tint.isGlobal = true;
            tint.priority = 11f;
            tint.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<ColorAdjustments>(false).colorFilter.Override(TintFilter);
            tint.sharedProfile = profile;
        }

        private void OnDestroy() => clouds.Clear();

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            Camera cam = Camera.main;
            if (gm == null || cam == null) return;
            Breathe(gm);
            ShowAir(gm, cam.transform.position);
        }

        private void Breathe(GameManager gm)
        {
            PlayerRefs me = gm.Player;
            int air = 0;
            if (gm.State == RunState.Landed && me != null && me.Alive && !gm.Ship.Contains(me.transform.position) && !gm.Wears(WornGear.GasMask))
                air = Thickness(me.transform.position);
            Choking = air > 0;
            tint.weight = Mathf.MoveTowards(tint.weight, air == 0 ? 0f : air == 1 ? ThinTint : ThickTint, TintSpeed * Time.deltaTime);
            if (coughAt > 0f && Time.time >= coughAt)
            {
                coughAt = -1f;
                Sfx.Play2D(Sfx.Harvest, 0.4f);
            }
            if (air == 0)
            {
                breath = FirstBreath;
                return;
            }
            breath -= Time.deltaTime;
            if (breath > 0f) return;
            breath = BreathSeconds;
            Sfx.Play2D(Sfx.Harvest, 0.55f); // two short bursts: a cough
            coughAt = Time.time + CoughGap;
            if (warnedRun != gm.RunId)
            {
                warnedRun = gm.RunId;
                Hud.Toast("The spores are eating at your lungs.", 5f);
            }
            if (air == 2) me.Health.TakeDamage(ThickDamage);
            else if (me.Health.Current > ThinFloor) me.Health.TakeDamage(Mathf.Min(ThinDamage, me.Health.Current - ThinFloor));
        }

        // ---------- what you see ----------

        private void ShowAir(GameManager gm, Vector3 eye)
        {
            float share = gm.State == RunState.Landed && !gm.Ship.Contains(eye) ? Regions.Weight(CanopyId, eye.x, eye.z) : 0f;
            around.position = eye;
            Rate(motes, MoteRate * share);
            Rate(puffs, PuffRate * share);
            ParticleSystem.MainModule m = motes.main, p = puffs.main;
            m.startColor = Shade(Lilac, 0.75f);
            p.startColor = Shade(Lilac, 0.35f);
            foreach ((Vector3 at, ParticleSystem haze) in drifts)
            {
                bool seen = share > 0f && (at - eye).sqrMagnitude < DriftSeenFrom * DriftSeenFrom;
                if (seen)
                {
                    ParticleSystem.MainModule h = haze.main;
                    h.startColor = Shade(Yellow, 0.5f);
                    if (!haze.isPlaying) haze.Play();
                }
                else if (haze.isPlaying) haze.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        /// <summary>Particles are unlit: they take their brightness from the light around them, so they don't shine like stars at night.</summary>
        private static Color Shade(Color c, float alpha)
        {
            float light = Mathf.Clamp(RenderSettings.ambientLight.grayscale * 3f, 0.12f, 1f);
            return new Color(c.r * light, c.g * light, c.b * light, alpha * Mathf.Lerp(0.5f, 1f, light));
        }

        private static void Rate(ParticleSystem ps, float rate)
        {
            ParticleSystem.EmissionModule e = ps.emission;
            if (!Mathf.Approximately(e.rateOverTime.constant, rate)) e.rateOverTime = rate;
        }

        private ParticleSystem Specks()
        {
            ParticleSystem ps = Particles.Make("SporeMotes", false, around, 260);
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            Box(ps, new Vector3(18f, 7f, 18f), Vector3.up * 0.5f);
            ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            v.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.08f); // they rain slowly from the caps
            v.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.35f;
            FadeInOut(ps, 1f);
            ps.Play();
            return ps;
        }

        /// <summary>Big soft puffs in a flat box.</summary>
        private static ParticleSystem Haze(string name, Transform parent, float radius, float height, float rate, int max)
        {
            ParticleSystem ps = Particles.Make(name, false, parent, max);
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 4.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            Box(ps, new Vector3(radius * 1.6f, height, radius * 1.6f), Vector3.up * height * 0.45f);
            ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            v.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f);
            v.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            FadeInOut(ps, 0.32f);
            Rate(ps, rate);
            return ps;
        }

        private static void Box(ParticleSystem ps, Vector3 size, Vector3 at)
        {
            ParticleSystem.ShapeModule s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = size;
            s.position = at;
        }

        private static void FadeInOut(ParticleSystem ps, float alpha)
        {
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.25f), new GradientAlphaKey(alpha, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }
    }
}
