using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace HazardPay.Creatures
{
    /// <summary>
    /// One false stag: a picture of the real one, made on every machine by <see cref="MirageStagRules"/>. It is no creature and hangs
    /// under none, so a shot at it hurts nobody: it bursts into glitter. No shadow, no dust, and it shimmers a little.
    /// </summary>
    public class MirageImage : MonoBehaviour
    {
        private const float WalkSpeed = 3.2f, RunSpeed = 9.2f, FadeIn = 0.8f;
        private static readonly Color Glitter = new Color(0.75f, 0.96f, 1f), Pink = new Color(1f, 0.82f, 0.9f);

        public int Index { get; private set; }
        public bool Gone { get; private set; }

        private MirageStagRules herd;
        private CreatureRig rig;
        private Transform body, neck;
        private Quaternion neckRest;
        private Vector3 bodyRest;
        private Renderer[] renderers;
        private BoxCollider box;
        private float since, scale, slack, speed, faceBy;
        private bool walking, shown = true;

        /// <summary>A shot, a blade, a boot or a bolt met this collider. True: it was only an image (and it is gone now).</summary>
        public static bool Struck(RaycastHit hit)
        {
            if (hit.collider == null || !hit.collider.TryGetComponent(out MirageImage image) || image.herd == null) return false;
            image.herd.Burst(image);
            return true;
        }

        internal static MirageImage Make(MirageStagRules herd, int index, float k, CreatureLook look, Vector3 at, float yaw)
        {
            using var hide = PropKit.Use(Surface.Organic);
            var go = new GameObject("MirageImage");
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var image = go.AddComponent<MirageImage>();
            image.herd = herd;
            image.Index = index;
            image.scale = k;
            image.slack = 0.7f + index * 0.23f;
            image.faceBy = Mathf.Sin(index * 2.4f) * 70f;
            image.body = new GameObject("Shape").transform;
            image.body.SetParent(go.transform, false);
            image.body.localPosition = image.bodyRest = Vector3.up * (MirageStag.NominalHeight * 0.5f * k);
            image.rig = go.AddComponent<CreatureRig>();
            image.rig.Body = image.body;
            image.neck = MirageStag.Shape(image.rig, image.body, k, look);
            image.neckRest = image.neck.localRotation;
            image.rig.Finish();
            image.renderers = go.GetComponentsInChildren<Renderer>();
            foreach (Renderer r in image.renderers) r.shadowCastingMode = ShadowCastingMode.Off;
            image.box = go.AddComponent<BoxCollider>();
            image.box.size = new Vector3(0.6f, 1.6f, 1.7f) * k;
            image.box.center = new Vector3(0f, 1.15f, 0.1f) * k;
            image.Appear();
            return image;
        }

        /// <summary>It shimmers into view where it stands.</summary>
        internal void Appear()
        {
            since = Time.time;
            Gone = false;
            box.enabled = true;
        }

        internal void PutAt(Vector3 at) => transform.position = OnGround(at);

        internal void Vanish()
        {
            if (Gone) return;
            Gone = true;
            box.enabled = false;
            Show(false);
            Vector3 middle = transform.position + Vector3.up * 1.2f * scale;
            Fx.Burst(middle, Glitter, 16, 3.2f, 0.06f);
            Fx.Burst(middle + transform.forward * 0.4f, Pink, 8, 2.4f, 0.05f);
            Particles.Burst(Puff.Sparks, middle, Vector3.up, 12, Glitter, 0.7f);
            Sfx.PlayAtLocal(Sfx.Crack, middle, 0.8f);
        }

        private void Show(bool on)
        {
            if (shown == on) return;
            shown = on;
            foreach (Renderer r in renderers) if (r != null) r.enabled = on;
        }

        /// <summary>Goes to its place in the herd, at its own pace.</summary>
        internal void Follow(Vector3 place, float herdYaw, float dt)
        {
            Vector3 to = place - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            walking = walking ? d > 0.2f : d > slack;
            float want = !walking ? 0f : d > 9f ? RunSpeed : Mathf.Clamp(d * 1.5f, 0.7f, WalkSpeed);
            Step(to, want, walking ? (float?)null : herdYaw + faceBy, dt);
        }

        /// <summary>Runs this way.</summary>
        internal void Run(Vector3 way, bool still, float dt) => Step(way, still ? 0f : RunSpeed, null, dt);

        private void Step(Vector3 way, float want, float? face, float dt)
        {
            if (dt <= 0f) return;
            speed = Mathf.MoveTowards(speed, want, dt * 14f);
            Vector3 ahead = way.sqrMagnitude > 0.0001f ? way.normalized : transform.forward;
            Vector3 step = ahead * (speed * dt);
            if (want > 0f && way.magnitude < step.magnitude && face == null && walking) step = way;
            transform.position = OnGround(transform.position + step);
            Quaternion turn = face.HasValue ? Quaternion.Euler(0f, face.Value, 0f) : Quaternion.LookRotation(ahead);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, turn, (face.HasValue ? 60f : 420f) * dt);
            rig.Velocity = Vector3.Lerp(rig.Velocity, step / dt, dt * 10f);
            rig.Speed = rig.Velocity.magnitude;
            rig.Pose = rig.Speed > 0.3f ? RigPose.Move : RigPose.Idle;
        }

        /// <summary>Its neck, the shimmer, and flickering into view.</summary>
        internal void Shimmer(bool wary)
        {
            if (Gone) return;
            float age = Time.time - since;
            Show(age >= FadeIn || Mathf.PerlinNoise(Time.time * 24f, Index * 3.7f) < age / FadeIn);
            MirageStagRules.HoldNeck(neck, neckRest, rig.Speed, wary, Index + 1);
            float t = Time.time * 7f + Index * 1.9f;
            body.localScale = new Vector3(1f + Mathf.Sin(t) * 0.035f, 1f + Mathf.Sin(t * 1.3f) * 0.012f, 1f);
            body.localPosition = bodyRest + new Vector3(Mathf.Sin(t * 2.1f) * 0.012f, 0f, 0f);
        }

        private static Vector3 OnGround(Vector3 p) => new Vector3(p.x, Land.Height(p.x, p.z), p.z);
    }
}
