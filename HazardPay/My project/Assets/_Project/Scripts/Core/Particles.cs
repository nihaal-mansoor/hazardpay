using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>What a burst looks like (see <see cref="Particles.Burst"/>).</summary>
    public enum Puff
    {
        Sparks,    // metal on metal: armour hits, bullet impacts on hard things (additive streaks that fall)
        BloodRust, // flesh hits: dark red-brown droplets that arc and fall (the dread layer, not gore)
        Goo,       // weak point hits: glowing droplets in the creature's colour
        Dust,      // puffs of dust: footfalls of big things, landings, impacts on the ground
        Flash,     // a muzzle flash: one bright blink
        Smoke,     // gun smoke and engine smoke: soft grey, rising
        Embers     // hot specks drifting up (smelter, engines)
    }

    /// <summary>
    /// All the game's particles, built in code with one shader (HazardPay/Particle). Bursts come from one pooled
    /// system per kind (cheap: no objects per hit); loops (ambient dust, embers, steam, exhaust) are their own systems.
    /// </summary>
    public static class Particles
    {
        private static readonly Dictionary<Puff, ParticleSystem> pools = new Dictionary<Puff, ParticleSystem>();
        private static Material alphaMat, addMat;
        private static Texture2D dot;
        private static Transform root;

        // ---------- Materials ----------

        private static Texture2D Dot
        {
            get
            {
                if (dot != null) return dot;
                const int n = 64;
                dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    px[y * n + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
                dot.SetPixels(px);
                dot.Apply();
                return dot;
            }
        }

        private static Material bloodDropMat;

        /// <summary>Blood spray: alpha-blended like the rest, but a hard-edged drop with a lighter wet core and a darker rim.</summary>
        private static Material BloodDropMat
        {
            get
            {
                if (bloodDropMat != null) return bloodDropMat;
                const int n = 32;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "BloodDrop", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                    float a = Mathf.Clamp01((0.92f - d) * 9f);
                    float shade = Mathf.Lerp(0.62f, 1.2f, Mathf.Clamp01(1f - d / 0.7f));
                    px[y * n + x] = new Color(Mathf.Min(1f, shade), Mathf.Min(1f, shade * 0.95f), Mathf.Min(1f, shade * 0.95f), a);
                }
                t.SetPixels(px);
                t.Apply();
                bloodDropMat = new Material(Mat(false)) { name = "FX_BloodDrop", mainTexture = t };
                return bloodDropMat;
            }
        }

        public static Material Mat(bool additive)
        {
            ref Material m = ref additive ? ref addMat : ref alphaMat;
            if (m != null) return m;
            WorldPalette pal = WorldPalette.Instance;
            Shader shader = pal != null && pal.particleShader != null ? pal.particleShader : Shader.Find("HazardPay/Particle");
            m = new Material(shader) { name = additive ? "FX_Additive" : "FX_Alpha", mainTexture = Dot, renderQueue = 3000 };
            m.SetFloat("_SrcBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_Additive", additive ? 1f : 0f);
            return m;
        }

        // ---------- Systems ----------

        private static Transform Root
        {
            get
            {
                if (root == null) root = new GameObject("FX").transform;
                return root;
            }
        }

        /// <summary>A particle system with sensible defaults (world space, not playing). Configure, then Play.</summary>
        public static ParticleSystem Make(string name, bool additive, Transform parent = null, int max = 500)
        {
            var go = new GameObject("FX_" + name);
            go.transform.SetParent(parent != null ? parent : Root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 0.2f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mat(additive);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            return ps;
        }

        private static void Fade(ParticleSystem ps, float growTo = 1f, Color? endTint = null)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            Color end = endTint ?? Color.white;
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, growTo));
        }

        private static ParticleSystem Pool(Puff kind)
        {
            if (pools.TryGetValue(kind, out ParticleSystem ps) && ps != null) return ps;
            switch (kind)
            {
                case Puff.Sparks:
                    ps = Make("Sparks", true, null, 400);
                    var r = ps.GetComponent<ParticleSystemRenderer>();
                    r.renderMode = ParticleSystemRenderMode.Stretch;
                    r.velocityScale = 0.06f;
                    r.lengthScale = 1.5f;
                    var main = ps.main;
                    main.gravityModifier = 1.4f;
                    Fade(ps, 0.6f, new Color(1f, 0.45f, 0.15f));
                    break;
                case Puff.BloodRust:
                    ps = Make(kind.ToString(), false, null, 600);
                    var mb = ps.main;
                    mb.gravityModifier = 1.8f;
                    ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = BloodDropMat; // hard-edged drops with a bright core
                    Fade(ps, 0.7f);
                    break;
                case Puff.Goo:
                    ps = Make(kind.ToString(), false, null, 400);
                    var m2 = ps.main;
                    m2.gravityModifier = 1.6f;
                    Fade(ps, 0.4f);
                    break;
                case Puff.Dust:
                    ps = Make("Dust", false, null, 300);
                    var m3 = ps.main;
                    m3.gravityModifier = -0.02f;
                    var drag = ps.limitVelocityOverLifetime;
                    drag.enabled = true;
                    drag.drag = 3f;
                    Fade(ps, 2.6f);
                    break;
                case Puff.Flash:
                    ps = Make("Flash", true, null, 50);
                    Fade(ps, 1.6f, new Color(1f, 0.6f, 0.2f));
                    break;
                case Puff.Smoke:
                    ps = Make("Smoke", false, null, 300);
                    var m4 = ps.main;
                    m4.gravityModifier = -0.06f;
                    Fade(ps, 3f);
                    break;
                default: // Embers
                    ps = Make("Embers", true, null, 300);
                    var m5 = ps.main;
                    m5.gravityModifier = -0.15f;
                    var noise = ps.noise;
                    noise.enabled = true;
                    noise.strength = 0.8f;
                    noise.frequency = 0.6f;
                    Fade(ps, 0.5f, new Color(1f, 0.3f, 0.1f));
                    break;
            }
            ps.Play();
            pools[kind] = ps;
            return ps;
        }

        // ---------- Bursts ----------

        /// <summary>A burst at a point, thrown out around <paramref name="normal"/> (or upwards).</summary>
        public static void Burst(Puff kind, Vector3 point, Vector3 normal, int count, Color? tint = null, float speedScale = 1f)
        {
            ParticleSystem ps = Pool(kind);
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            normal.Normalize();
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (normal + Random.insideUnitSphere * 0.8f).normalized;
                switch (kind)
                {
                    case Puff.Sparks:
                        p.velocity = dir * Random.Range(3f, 8f) * speedScale;
                        p.startSize = Random.Range(0.02f, 0.045f);
                        p.startLifetime = Random.Range(0.2f, 0.45f);
                        p.startColor = tint ?? new Color(1f, 0.9f, 0.6f);
                        break;
                    case Puff.BloodRust:
                        p.velocity = (dir + Vector3.up * 0.6f) * Random.Range(1.5f, 4f) * speedScale;
                        p.startSize = Random.Range(0.12f, 0.30f);
                        p.startLifetime = Random.Range(0.5f, 0.95f);
                        Color blood = tint ?? new Color(0.36f, 0.08f, 0.05f);
                        p.startColor = Color.Lerp(blood, blood * 0.6f, Random.value);
                        break;
                    case Puff.Goo:
                        p.velocity = (dir + Vector3.up * 0.5f) * Random.Range(1.5f, 3.5f) * speedScale;
                        p.startSize = Random.Range(0.05f, 0.1f);
                        p.startLifetime = Random.Range(0.4f, 0.7f);
                        p.startColor = tint ?? new Color(0.3f, 1f, 0.85f);
                        break;
                    case Puff.Dust:
                        p.velocity = (dir * 0.6f + Random.insideUnitSphere * 0.6f) * Random.Range(0.6f, 2f) * speedScale;
                        p.startSize = Random.Range(0.3f, 0.7f);
                        p.startLifetime = Random.Range(0.7f, 1.3f);
                        Color d = tint ?? new Color(0.62f, 0.47f, 0.34f, 0.55f);
                        p.startColor = new Color(d.r, d.g, d.b, d.a * Random.Range(0.6f, 1f));
                        break;
                    case Puff.Flash:
                        p.velocity = normal * 0.4f;
                        p.startSize = Random.Range(0.18f, 0.3f);
                        p.startLifetime = 0.06f;
                        p.startColor = tint ?? new Color(1f, 0.85f, 0.5f);
                        p.rotation = Random.Range(0f, 360f);
                        break;
                    case Puff.Smoke:
                        p.velocity = (normal * 0.6f + Random.insideUnitSphere * 0.2f) * speedScale;
                        p.startSize = Random.Range(0.08f, 0.16f);
                        p.startLifetime = Random.Range(0.6f, 1.1f);
                        Color s = tint ?? new Color(0.55f, 0.52f, 0.5f, 0.35f);
                        p.startColor = s;
                        break;
                    default:
                        p.velocity = (dir + Vector3.up) * Random.Range(0.4f, 1.2f) * speedScale;
                        p.startSize = Random.Range(0.03f, 0.07f);
                        p.startLifetime = Random.Range(1.5f, 3f);
                        p.startColor = tint ?? new Color(1f, 0.6f, 0.2f);
                        break;
                }
                p.position = point + Random.insideUnitSphere * (kind == Puff.Dust ? 0.15f : 0.03f);
                ps.Emit(p, 1);
            }
        }

        // ---------- Loops ----------

        /// <summary>Hot embers drifting up from an area (smelter mouth, chimney tops).</summary>
        public static ParticleSystem EmbersLoop(Transform parent, Vector3 localPos, Vector3 area, float rate)
        {
            ParticleSystem ps = Make("EmbersLoop", true, parent, 400);
            ps.transform.localPosition = localPos;
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f), new Color(1f, 0.35f, 0.08f));
            main.gravityModifier = -0.12f;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;
            shape.rotation = new Vector3(-90f, 0f, 0f); // emit upwards
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.5f;
            Fade(ps, 0.4f, new Color(1f, 0.25f, 0.05f));
            ps.Play();
            return ps;
        }

        /// <summary>A steam vent: a white column that billows up (bursts are driven by <see cref="SteamVent"/>).</summary>
        public static ParticleSystem SteamLoop(Transform parent, Vector3 localPos, Vector3 direction, float rate)
        {
            ParticleSystem ps = Make("Steam", false, parent, 400);
            ps.transform.localPosition = localPos;
            ps.transform.localRotation = Quaternion.LookRotation(direction);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startColor = new Color(0.85f, 0.85f, 0.82f, 0.35f);
            main.gravityModifier = -0.05f;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.12f;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.2f;
            Fade(ps, 4f);
            ps.Play();
            return ps;
        }

        // ---------- Shell casings ----------

        private static ParticleSystem casings;

        /// <summary>A brass casing flicked out of the ejection port: tumbles, bounces off the ground and lies there a while.</summary>
        public static void Casing(Vector3 position, Vector3 velocity)
        {
            if (casings == null)
            {
                casings = Make("Casings", false, null, 60);
                var r = casings.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = LowPoly.Prism(6);
                r.alignment = ParticleSystemRenderSpace.World;
                r.sharedMaterial = WorldPalette.Instance.Get(new Color(0.85f, 0.62f, 0.25f), Surface.Clean);
                r.sortMode = ParticleSystemSortMode.None;
                var main = casings.main;
                main.gravityModifier = 1f;
                main.startRotation3D = true;
                var spin = casings.rotationOverLifetime;
                spin.enabled = true;
                spin.separateAxes = true;
                spin.x = new ParticleSystem.MinMaxCurve(-25f, 25f);
                spin.y = new ParticleSystem.MinMaxCurve(-8f, 8f);
                spin.z = new ParticleSystem.MinMaxCurve(-25f, 25f);
                var hit = casings.collision;
                hit.enabled = true;
                hit.type = ParticleSystemCollisionType.World;
                hit.mode = ParticleSystemCollisionMode.Collision3D;
                hit.bounce = 0.3f;
                hit.dampen = 0.45f;
                hit.lifetimeLoss = 0f;
                hit.radiusScale = 0.5f;
                hit.collidesWith = ~(1 << 2); // not the player
                hit.quality = ParticleSystemCollisionQuality.Medium;
                var col = casings.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.9f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                casings.Play();
            }
            var p = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize3D = new Vector3(0.011f, 0.024f, 0.011f),
                startLifetime = 6f,
                startColor = Color.white,
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), 90f)
            };
            casings.Emit(p, 1);
        }

        // ---------- Atmosphere ----------

        /// <summary>
        /// Dust blowing across the wasteland around a point that follows the camera: big faint sheets carried by the
        /// wind plus fine motes. Colour follows the fog so it sits in the haze.
        /// </summary>
        public static ParticleSystem[] AmbientDust(Transform parent)
        {
            ParticleSystem sheets = Make("DustSheets", false, parent, 220);
            var m = sheets.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var e = sheets.emission;
            e.rateOverTime = 22f;
            var s = sheets.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Box;
            s.scale = new Vector3(46f, 3f, 46f);
            s.position = new Vector3(0f, 0.8f, 0f);
            var v = sheets.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);   // the wind blows east-north-east across Dross
            v.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.15f);
            v.z = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            var spin = sheets.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            FadeInOut(sheets, 0.09f);

            ParticleSystem motes = Make("DustMotes", false, parent, 300);
            var mm = motes.main;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            mm.startSpeed = 0f;
            mm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            var me = motes.emission;
            me.rateOverTime = 45f;
            var ms = motes.shape;
            ms.enabled = true;
            ms.shapeType = ParticleSystemShapeType.Box;
            ms.scale = new Vector3(14f, 4f, 14f);
            ms.position = new Vector3(0f, 1.5f, 0f);
            var mv = motes.velocityOverLifetime;
            mv.enabled = true;
            mv.space = ParticleSystemSimulationSpace.World;
            mv.x = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            mv.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            mv.z = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            var noise = motes.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 0.4f;
            FadeInOut(motes, 0.8f);

            sheets.Play();
            motes.Play();
            return new[] { sheets, motes };
        }

        /// <summary>Fades in, holds, fades out (no size change): for ambient loops that shouldn't pop.</summary>
        private static void FadeInOut(ParticleSystem ps, float alpha)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.25f), new GradientAlphaKey(alpha, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        /// <summary>Specks of dust drifting inside a lamp's beam, catching the light (local to the lamp, so they stay in it).</summary>
        public static ParticleSystem BeamMotes(Transform lamp, float length, float angle)
        {
            ParticleSystem ps = Make("BeamMotes", true, lamp, 160);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.startColor = new Color(1f, 0.95f, 0.85f, 0.32f);
            var e = ps.emission;
            e.rateOverTime = 26f;
            var s = ps.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.ConeVolume;
            s.angle = angle * 0.4f;
            s.position = new Vector3(0f, 0f, 1.2f); // start a step out: specks right at the lens read as snow
            s.radius = 0.5f;
            s.length = length;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.5f;
            FadeInOut(ps, 0.9f);
            return ps;
        }

        /// <summary>
        /// A visible shaft of light for a lamp seen from outside (crewmates' helmet lamps, floodlights): three crossed
        /// soft-edged planes, bright at the lamp and fading out along the beam. Additive; points down the lamp's +Z.
        /// </summary>
        public static GameObject Beam(Transform lamp, float length, float angle, Color colour, float strength = 0.18f)
        {
            float radius = Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad) * length;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            const int planes = 3, steps = 6;
            for (int p = 0; p < planes; p++)
            {
                Quaternion q = Quaternion.AngleAxis(p * 180f / planes, Vector3.forward);
                int baseIndex = verts.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float r = Mathf.Lerp(0.04f, radius, t);
                    float a = Mathf.Pow(1f - t, 1.6f) * Mathf.Clamp01(t * 8f);
                    Color c = new Color(colour.r, colour.g, colour.b, a * strength);
                    verts.Add(q * new Vector3(-r, 0f, t * length));
                    verts.Add(q * new Vector3(r, 0f, t * length));
                    uvs.Add(new Vector2(0f, 0.5f));
                    uvs.Add(new Vector2(1f, 0.5f));
                    cols.Add(c);
                    cols.Add(c);
                    if (i == 0) continue;
                    int k = baseIndex + i * 2;
                    tris.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 });
                }
            }
            var mesh = new Mesh { name = "LampBeam" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("Beam");
            go.transform.SetParent(lamp, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat(true);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        /// <summary>Rocket exhaust under the ship (landing / launch): flame and smoke, pointing down.</summary>
        public static ParticleSystem ExhaustLoop(Transform parent, Vector3 localPos)
        {
            ParticleSystem flame = Make("Exhaust", true, parent, 300);
            flame.transform.localPosition = localPos;
            flame.transform.localRotation = Quaternion.LookRotation(Vector3.down);
            var main = flame.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; // a jet that stays on the nozzle as the ship moves
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 15f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.7f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.55f), new Color(1f, 0.5f, 0.15f));
            main.maxParticles = 600;
            var emission = flame.emission;
            emission.rateOverTime = 220f;
            var shape = flame.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = 0.45f;
            Fade(flame, 0.25f, new Color(1f, 0.25f, 0.05f));

            // A trail of dirty smoke left behind in the air (world space).
            ParticleSystem smoke = Make("ExhaustSmoke", false, flame.transform, 300);
            var sm = smoke.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.6f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
            sm.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3f);
            sm.startColor = new Color(0.32f, 0.27f, 0.24f, 0.45f);
            var se = smoke.emission;
            se.rateOverTime = 40f;
            var ss = smoke.shape;
            ss.enabled = true;
            ss.shapeType = ParticleSystemShapeType.Cone;
            ss.angle = 14f;
            ss.radius = 0.6f;
            ss.position = new Vector3(0f, 0f, 2.5f);
            var drag = smoke.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.5f;
            Fade(smoke, 3f);
            return flame;
        }
    }
}
