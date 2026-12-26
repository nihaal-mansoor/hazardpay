using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Mirage Stag's herd. The brain walks and flees the real one like any grazer; this draws the images round it on every machine.
    /// Their places come from one number the host sends (in <see cref="SpeciesRules.Mode"/>, with what the herd is doing), so nothing
    /// else has to cross the network. A machine that hits or nears an image tells the host, which tells everyone.
    /// </summary>
    public class MirageStagRules : SpeciesRules
    {
        // Mode = seed * 4 + one of these.
        private const int Grazing = 0, Wary = 1, Scattered = 2, Flashing = 3;
        private const int CastFlash = 0, CastBurst = 100; // + the image's number

        private const int FewestImages = 5, Spreads = 3;    // 5 to 7 images and the real one
        private const float ScatterSeconds = 7f, LongestScatter = 16f, RunsFor = 6f, SafeDistance = 45f;
        private const float BurstNear = 3.5f, BurstNearPerSpeed = 0.28f;
        private const float CorneredAt = 2.4f, FlashWarning = 0.55f, FlashReach = 4.5f, FlashPush = 6.5f, FlashPause = 9f;
        private const float CalmShot = 1.6f;                // unnoticed pays: one good rifle shot
        private const float KeepsInside = 148f;

        internal Transform Neck;
        internal float Scale = 1f;
        internal CreatureLook Colours;

        private readonly List<MirageImage> images = new List<MirageImage>();
        private Quaternion neckRest;
        private Transform shade;
        private float nextDust, nextFlash;
        private static Mesh shadeMesh;

        private int Seed => Mode / 4;
        private int Phase => Mode % 4;
        private int Images => FewestImages + Seed % Spreads;

        public override void OnBuilt()
        {
            neckRest = Neck.localRotation;
            if (IsHost && !Creature.SilentDeaths) Mode = Random.Range(1000, 9000) * 4;
        }

        private void OnDisable() => Clear();

        private void Clear()
        {
            foreach (MirageImage i in images) if (i != null) Destroy(i.gameObject);
            images.Clear();
            if (shade != null) Destroy(shade.gameObject);
            shade = null;
        }

        // ---------- every machine: the herd ----------

        /// <summary>A place in the herd: a loose spiral, turned another way each time the herd forms.</summary>
        private static Vector3 Place(int slot, int seed)
        {
            float a = (slot * 137.5f + seed % 360) * Mathf.Deg2Rad, r = slot == 0 ? 0.6f : 1.6f + 2.1f * Mathf.Sqrt(slot);
            return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        private int RealSlot => Seed / Spreads % (Images + 1);

        private Vector3 PlaceOf(int image)
        {
            int real = RealSlot;
            Vector3 p = transform.position;
            // They drift a little as the herd moves, so they don't march in step.
            var drift = new Vector3(Mathf.Sin(p.x * 0.31f + image * 2.1f), 0f, Mathf.Cos(p.z * 0.27f + image * 1.3f)) * 0.9f;
            return p + (Place(image < real ? image : image + 1, Seed) - Place(real, Seed)) * Scale + drift;
        }

        public override void OnMode(int from, int to)
        {
            if (from / 4 == to / 4) return;
            foreach (MirageImage i in images) // the herd forms again: the burst ones are back
            {
                if (i == null || !i.Gone) continue;
                i.PutAt(PlaceOf(i.Index));
                i.Appear();
            }
        }

        public override void Look(float dt)
        {
            if (Seed == 0) return;
            if (images.Count == 0)
                for (int i = 0; i < Images; i++) images.Add(MirageImage.Make(this, i, Scale, Colours, PlaceOf(i), transform.eulerAngles.y + i * 40f));

            bool wary = Phase != Grazing;
            Vector2 middle = Regions.Get(4).Centre;
            foreach (MirageImage i in images)
            {
                if (i == null || i.Gone) continue;
                if (Phase == Scattered)
                {
                    Vector3 way = Quaternion.Euler(0f, 360f / Images * i.Index + Seed % 97, 0f) * Vector3.forward;
                    Vector3 inward = new Vector3(middle.x, 0f, middle.y) - i.transform.position;
                    inward.y = 0f;
                    if (inward.magnitude > KeepsInside) way = (way + inward.normalized * 2f).normalized; // not up the border ridge
                    i.Run(way, ModeTime > RunsFor + i.Index * 0.2f, dt);
                }
                else if (Phase == Flashing) i.Run(Vector3.zero, true, dt);
                else i.Follow(PlaceOf(i.Index), transform.eulerAngles.y, dt);
                i.Shimmer(wary);
            }
            NearImages();

            HoldNeck(Neck, neckRest, Owner.Rig.Speed, wary, 0);
            Shade();
            if (Owner.Rig.Speed > 4f && Time.time >= nextDust)
            {
                nextDust = Time.time + 0.16f; // only the real one stirs up sand
                Particles.Burst(Puff.Dust, transform.position + Vector3.up * 0.1f, Vector3.up, 2, new Color(0.86f, 0.93f, 0.96f, 0.6f), 0.7f);
            }
        }

        /// <summary>Head down to graze now and then, up when it is wary or on the move.</summary>
        internal static void HoldNeck(Transform neck, Quaternion rest, float speed, bool wary, int who)
        {
            bool grazes = !wary && speed < 0.4f && Mathf.Sin(Time.time * 0.35f + who * 1.7f) > -0.25f;
            Quaternion to = rest * Quaternion.Euler(grazes ? 118f : wary ? -16f : 0f, wary && speed < 0.4f ? Mathf.Sin(Time.time * 1.1f + who) * 24f : 0f, 0f);
            neck.localRotation = Quaternion.RotateTowards(neck.localRotation, to, (wary ? 260f : 70f) * Time.deltaTime);
        }

        /// <summary>The dark spot under the real one: the light's own shadows end 50 m away, and this one shows from anywhere.</summary>
        private void Shade()
        {
            if (shade == null)
            {
                if (shadeMesh == null)
                {
                    var dark = new Color(0.03f, 0.07f, 0.16f, 0.85f);
                    shadeMesh = new Mesh { name = "StagShade" };
                    shadeMesh.vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) };
                    shadeMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                    shadeMesh.colors = new[] { dark, dark, dark, dark };
                    shadeMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                }
                var go = new GameObject("StagShade");
                go.AddComponent<MeshFilter>().sharedMesh = shadeMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Particles.Mat(false);
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                shade = go.transform;
                shade.localScale = new Vector3(1.15f, 1f, 1.9f) * Scale;
            }
            Vector3 p = transform.position;
            const float e = 0.7f;
            Vector3 up = new Vector3(Land.Height(p.x - e, p.z) - Land.Height(p.x + e, p.z), 2f * e, Land.Height(p.x, p.z - e) - Land.Height(p.x, p.z + e)).normalized;
            shade.SetPositionAndRotation(new Vector3(p.x, Land.Height(p.x, p.z), p.z) + up * 0.07f, Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, up), up));
        }

        // ---------- every machine: bursting ----------

        /// <summary>This machine's own player came close to an image.</summary>
        private void NearImages()
        {
            var me = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (me == null) return;
            Vector3 at = me.transform.position;
            float near = BurstNear;
            if (Buggy.LocalSeated && Buggy.Instance != null) near += Buggy.Instance.Velocity.magnitude * BurstNearPerSpeed;
            foreach (MirageImage i in images)
                if (i != null && !i.Gone && (i.transform.position - at).sqrMagnitude < near * near) { Burst(i); return; }
        }

        /// <summary>An image was hit or came too close: gone here at once, then for everyone, and the herd runs.</summary>
        internal void Burst(MirageImage image)
        {
            if (image.Gone) return;
            image.Vanish();
            Tell(CastBurst + image.Index, image.transform.position);
        }

        public override void OnTold(int what, Vector3 at)
        {
            if (what < CastBurst) return;
            Cast(what, at);
            Startle(at);
        }

        public override void OnCast(int what, Vector3 at)
        {
            if (what >= CastBurst)
            {
                foreach (MirageImage i in images) if (i != null && i.Index == what - CastBurst) i.Vanish();
                return;
            }
            // The flash.
            Fx.Burst(at, Color.white, 34, 7f, 0.1f);
            Particles.Burst(Puff.Flash, at, Vector3.up, 6, Color.white, 1.5f);
            Sfx.PlayAtLocal(Sfx.Crack, at, 1f);
            var flash = new GameObject("StagFlash").AddComponent<Light>();
            flash.transform.position = at + Vector3.up * 0.5f;
            flash.color = new Color(0.85f, 0.97f, 1f);
            flash.range = 16f;
            flash.intensity = 40f;
            Destroy(flash.gameObject, 0.16f);
        }

        public override void OnDied()
        {
            foreach (MirageImage i in images) if (i != null) i.Vanish(); // without the real one there is nothing to mirror
            Clear();
        }

        // ---------- the host ----------

        private void Startle(Vector3 at)
        {
            if (Owner.Brain == null) return;
            Awareness mind = Owner.Brain.Awareness;
            mind.MarkExempt("an image burst");
            ICreatureTarget who = Owner.NearestContractor(120f);
            mind.Raise(who != null ? mind.Get(who) : mind.Anonymous(at), 1f, at);
        }

        private void Set(int phase) => Mode = Seed * 4 + phase;

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (Seed == 0) return false;
            if (Phase == Flashing)
            {
                Owner.RulesStand();
                if (ModeTime < FlashWarning) return true;
                Flash();
                return true;
            }
            if (Time.time >= nextFlash && Owner.NearestContractor(CorneredAt) != null)
            {
                nextFlash = Time.time + FlashPause;
                Set(Flashing);
                Sfx.PlayAt(Sfx.Tell, transform.position, 1f);
                return true;
            }

            AwareStage stage = Owner.Brain != null ? Owner.Brain.Awareness.Stage : AwareStage.Unaware;
            bool flees = stage == AwareStage.Alert || Owner.Disposition == Disposition.Fleeing;
            if (Phase == Scattered)
            {
                bool safe = ModeTime > ScatterSeconds && !flees && Owner.NearestContractor(SafeDistance) == null;
                // A new number: the herd forms again round the real one, which now stands in another place among them.
                if (safe || ModeTime > LongestScatter) Mode = (Seed + Spreads * Random.Range(1, 400)) * 4 + (flees ? Wary : Grazing);
            }
            else if (flees && ModeTime > 0.3f) Set(Scattered);
            else Set(stage == AwareStage.Unaware ? Grazing : Wary);
            return false;
        }

        private void Flash()
        {
            Vector3 at = transform.position + (transform.forward * 0.8f + Vector3.up * 1.7f) * Scale;
            Cast(CastFlash, at);
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null || Owner.EcoDistance(t.Transform.position) > FlashReach) continue;
                Vector3 away = t.Transform.position - transform.position;
                away.y = 0f;
                Owner.RulesHit(t, 0f, away.normalized * FlashPush + Vector3.up * 2.5f, 0.8f);
            }
            Startle(at);
            Set(Scattered);
        }

        /// <summary>A calm one that never saw you is hit where it counts.</summary>
        public override float DamageFactor(HitInfo hit, HitZone zone) => Phase == Grazing ? CalmShot : 1f;

        public override RigPose? Rig => Phase == Flashing ? RigPose.Tell : (RigPose?)null;

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            if (Phase == Flashing) pitch = -14f;
            else pitch = Mathf.Clamp(pitch, -4f, 4f); // it is no carnivore: no lunging, no crouching
        }
    }
}
