using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Everything you see of a Chameleon that the rig doesn't move: its skin takes the colour of the ground when it is
    /// still, flickers when it moves and flashes when a flare is near; the eyes turn on their own and swivel to you; the
    /// flanks breathe; the tail curls. Purely local (worked out from how it moves), so co-op copies look the same.
    /// </summary>
    public class ChameleonBody : MonoBehaviour
    {
        /// <summary>A burning flare this close shows it up.</summary>
        public const float FlareReveals = 8f;
        /// <summary>Its eyes swivel to a contractor this close.</summary>
        public const float EyesNotice = 10f;

        public CreatureRig Rig;
        public Transform Body;
        public readonly List<Transform> Eyes = new List<Transform>();
        public readonly List<Renderer> Pupils = new List<Renderer>();
        public readonly List<Transform> Tail = new List<Transform>();
        /// <summary>Set by the behaviour while it winds up on prey (contractors use the rig's tell pose).</summary>
        public bool Coil;

        /// <summary>0 its own colours .. 1 the ground's.</summary>
        public float Blend { get; private set; }
        public bool Revealed { get; private set; }
        /// <summary>The eyes are on someone.</summary>
        public bool Watching { get; private set; }
        public Color GroundColour { get; private set; }
        public Color SkinColour { get; private set; }
        /// <summary>How far the main skin is from the ground colour (RGB distance).</summary>
        public float ColourDistance => new Vector3(SkinColour.r - GroundColour.r, SkinColour.g - GroundColour.g, SkinColour.b - GroundColour.b).magnitude;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private Renderer[] skin;
        private Material[] originals;
        private Color[] own;
        private MaterialPropertyBlock block;
        private Vector3 lastPosition;
        private float speed, curl, flicker;
        private readonly Quaternion[] idleLook = { Quaternion.identity, Quaternion.identity };
        private readonly float[] nextLook = new float[2];
        private bool dead;

        private void Start()
        {
            var list = new List<Renderer>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
                if (r.GetComponent<WeakPoint>() == null && !Pupils.Contains(r)) list.Add(r);
            skin = list.ToArray();
            originals = System.Array.ConvertAll(skin, r => r.sharedMaterial);
            own = System.Array.ConvertAll(originals, m => m.GetColor(BaseColor));
            block = new MaterialPropertyBlock();
            lastPosition = transform.position;
        }

        /// <summary>The ground's colour under a point: the region palette, with the roads painted over it.</summary>
        public static Color GroundColourAt(Vector3 p) =>
            Color.Lerp(Regions.GroundAt(p.x, p.z), GroundMask.RoadColour, GroundMask.Road(p.x, p.z));

        private void LateUpdate()
        {
            if (skin == null || dead) return;
            if (Rig != null && Rig.Pose == RigPose.Dead)
            {
                Die();
                return;
            }
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 moved = transform.position - lastPosition;
            lastPosition = transform.position;
            moved.y = 0f;
            speed = Mathf.Lerp(speed, moved.magnitude / dt, Mathf.Min(1f, dt * 8f));
            bool moving = speed > 0.25f;

            Revealed = false;
            foreach (LitMarker m in LitMarker.All)
                if (m != null && m.IsFlare && (m.transform.position - transform.position).sqrMagnitude < FlareReveals * FlareReveals) Revealed = true;

            float want = Revealed ? 0.1f : moving ? 0.65f : 1f;
            Blend = Mathf.MoveTowards(Blend, want, dt * (want < Blend ? 2.5f : 0.7f));
            flicker += dt;
            GroundColour = GroundColourAt(transform.position);

            for (int i = 0; i < skin.Length; i++)
            {
                Renderer r = skin[i];
                if (r == null) continue;
                // A hit flash (or anything else swapping the material) shows as it is.
                if (r.sharedMaterial != originals[i])
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                float shade = 0.97f + 0.06f * ((i * 0.618f) % 1f); // faint patches even when blended
                Color c = Color.Lerp(own[i], GroundColour * shade, Blend);
                if (Revealed)
                {
                    Color flash = Mathf.Repeat(flicker * 5f + i * 0.37f, 1f) < 0.5f ? new Color(0.95f, 0.35f, 0.75f) : new Color(0.25f, 0.9f, 0.85f);
                    c = Color.Lerp(c, flash, 0.75f);
                }
                else if (moving) c *= 1f + (Mathf.PerlinNoise(flicker * 9f, i * 1.7f) - 0.5f) * 0.45f;
                c.a = 1f;
                if (i == 0) SkinColour = c;
                block.SetColor(BaseColor, c);
                r.SetPropertyBlock(block);
                r.shadowCastingMode = Blend > 0.85f ? ShadowCastingMode.Off : ShadowCastingMode.On; // no shadow to give it away
            }

            // Breathing when still (you see it if you look closely), a shiver when it moves.
            float scale = moving ? 1f + Mathf.Sin(Time.time * 37f) * 0.012f : 1f + Mathf.Sin(Time.time * 2.4f) * 0.02f;
            if (Body != null) Body.localScale = new Vector3(scale, scale, 1f);

            TurnEyes(dt);

            bool hiss = Coil || (Rig != null && Rig.Pose == RigPose.Tell);
            curl = Mathf.MoveTowards(curl, hiss ? 1f : 0f, dt * 5f);
            for (int i = 1; i < Tail.Count; i++)
                Tail[i].localRotation = Quaternion.Euler(Mathf.Lerp(-6f - i * 6f, 34f, curl), 0f, 0f);
        }

        private void TurnEyes(float dt)
        {
            Transform watched = null;
            float best = EyesNotice;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null) continue;
                float d = Vector3.Distance(t.Transform.position, transform.position);
                if (d < best) { best = d; watched = t.Transform; }
            }
            if (watched == null)
            {
                GameManager gm = GameManager.Instance;
                if (gm != null && gm.Player != null && Vector3.Distance(gm.Player.transform.position, transform.position) < EyesNotice) watched = gm.Player.transform;
            }
            Watching = watched != null;
            for (int i = 0; i < Eyes.Count && i < 2; i++)
            {
                Transform eye = Eyes[i];
                if (Time.time >= nextLook[i])
                {
                    nextLook[i] = Time.time + Random.Range(0.6f, 2.2f);
                    idleLook[i] = Quaternion.Euler(Random.Range(-35f, 25f), (i == 0 ? -1f : 1f) * Random.Range(10f, 120f), 0f);
                }
                Quaternion want = watched != null
                    ? Quaternion.LookRotation(watched.position + Vector3.up * 1.4f - eye.position)
                    : eye.parent.rotation * idleLook[i];
                eye.rotation = Quaternion.RotateTowards(eye.rotation, want, 260f * dt);
            }
        }

        /// <summary>Dead: its own colours come back (dulled by the carcass), and it lies still.</summary>
        private void Die()
        {
            dead = true;
            Blend = 0f;
            foreach (Renderer r in skin)
            {
                if (r == null) continue;
                r.SetPropertyBlock(null);
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            if (Body != null) Body.localScale = Vector3.one;
            enabled = false;
        }
    }
}
