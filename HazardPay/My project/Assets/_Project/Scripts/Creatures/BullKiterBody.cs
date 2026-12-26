using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Bull Kiter's visible parts that the rig does not move: the two bladders (they swell before the updraft), the long
    /// neck (drawn back, then whipped across for the sideways slam) and the ground ring that warns of the updraft. It only reads
    /// the creature's state, so a crewmate's replica shows the same as the host.
    /// </summary>
    public class BullKiterBody : MonoBehaviour
    {
        public Creature Owner;
        public Transform Neck;
        public WeakPoint[] Bladders;
        /// <summary>How far the neck comes down for the sideways slam.</summary>
        public float SweepPitch = 38f;

        /// <summary>0 normal .. 1 fully swollen.</summary>
        public float Swell { get; private set; }
        /// <summary>The neck's sideways angle: negative is drawn back to its left, positive is the follow-through.</summary>
        public float NeckYaw { get; private set; }
        /// <summary>The warning ring while the updraft is building (null otherwise).</summary>
        public GameObject Ring { get; private set; }

        private Quaternion neckRest;
        private bool ready, wasSweeping;
        private float whipUntil, pitch;

        private void LateUpdate()
        {
            if (Owner == null || Neck == null) return;
            if (!ready)
            {
                neckRest = Neck.localRotation;
                ready = true;
            }
            float dt = Time.deltaTime;

            bool inflating = Owner.UpdraftTelling;
            Swell = Mathf.MoveTowards(Swell, inflating ? 1f : 0f, dt * (inflating ? 1f / Creature.UpdraftTellSeconds : 2.5f));
            if (Bladders != null)
                foreach (WeakPoint b in Bladders)
                    if (b != null) b.SizeScale = 1f + 0.45f * Swell;
            if (inflating && Ring == null) Ring = Fx.GroundRing(Owner.transform.position, Creature.UpdraftRadius, new Color(1f, 0.55f, 0.15f));
            else if (!inflating) ClearRing();

            bool drawn = Owner.SweepTelling;
            if (wasSweeping && !drawn) whipUntil = Time.time + 0.5f;
            wasSweeping = drawn;
            float yaw = drawn ? -75f : Time.time < whipUntil ? 90f : Mathf.Sin(Time.time * 0.7f) * 8f;
            NeckYaw = Mathf.MoveTowards(NeckYaw, yaw, dt * (Time.time < whipUntil ? 700f : 150f));
            pitch = Mathf.MoveTowards(pitch, drawn || Time.time < whipUntil ? SweepPitch : 0f, dt * 160f);
            // Turned about the body's up axis (not the tilted neck's), so it swings flat across the front.
            Neck.localRotation = Quaternion.Euler(0f, NeckYaw, 0f) * neckRest * Quaternion.Euler(pitch, 0f, 0f);
        }

        private void ClearRing()
        {
            if (Ring != null) Destroy(Ring);
            Ring = null;
        }

        public void OnDeath()
        {
            ClearRing();
            if (ready) Neck.localRotation = neckRest;
            if (TryGetComponent(out KiterParts parts)) parts.OnDeath();
            enabled = false;
        }

        private void OnDestroy() => ClearRing();
    }
}
