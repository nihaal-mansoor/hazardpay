using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>Lying on the cutting table: always on its side, in the same place, legs toward the aisle.</summary>
    public partial class Carcass : IQuickTap
    {
        /// <summary>It lies on the cutting table (any machine).</summary>
        public bool OnTable => CutTable.Instance != null && CutTable.Instance.IsOn(this);

        /// <summary>The hide has been cut open and some organs may be out already: the next cut goes straight to pulling. Not saved.</summary>
        public bool Opened { get; set; }
        /// <summary>The organs pulled out of it so far.</summary>
        public readonly List<Core.OrganInstance> Taken = new List<Core.OrganInstance>();

        /// <summary>An organ leaves the body. Like one that was eaten, it no longer counts in what the whole body pays.</summary>
        public void TakeOut(Core.OrganInstance organ)
        {
            if (slotsAtStart < 0) slotsAtStart = Mathf.Max(1, Organs.Count);
            if (!Organs.Remove(organ)) return;
            ScavengedSlots++;
            Taken.Add(organ);
        }

        /// <summary>The heaviest part of the body: the mesh a cut runs across (never a limb or a weak point).</summary>
        public Renderer Trunk
        {
            get
            {
                Renderer best = null;
                float most = 0f;
                foreach (Renderer r in TrunkParts())
                {
                    Vector3 s = Vector3.Scale(r.localBounds.size, r.transform.lossyScale);
                    float volume = Mathf.Abs(s.x * s.y * s.z);
                    if (volume > most) { most = volume; best = r; }
                }
                return best;
            }
        }

        /// <summary>Every visible mesh that belongs to the trunk.</summary>
        public IEnumerable<Renderer> TrunkParts()
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer) || r.GetComponentInParent<WeakPoint>() != null) continue;
                bool limb = false;
                foreach (Rigidbody rb in limbs) if (rb != null && r.transform.IsChildOf(rb.transform)) { limb = true; break; }
                if (!limb) yield return r;
            }
        }

        /// <summary>
        /// Host or solo: lays the body on its side with the middle of its trunk over <paramref name="spot"/>, head toward
        /// <paramref name="head"/>, back toward <paramref name="back"/>, legs flat. No physics: the caller freezes it.
        /// </summary>
        public void LieDown(Vector3 spot, Vector3 head, Vector3 back)
        {
            Pose(transform, transform.position, Quaternion.LookRotation(head, back));
            foreach (Rigidbody rb in limbs)
            {
                if (rb == null || !rb.TryGetComponent(out CharacterJoint joint)) continue;
                Vector3 pivot = transform.TransformPoint(joint.connectedAnchor);
                Pose(rb.transform, pivot, transform.rotation * jointRest[limbs.IndexOf(rb)]);
                Vector3 along = Middle(rb) - pivot;
                var flat = new Vector3(along.x, 0f, along.z);
                if (flat.magnitude < 0.12f) continue; // a head sits on its own pivot
                Pose(rb.transform, pivot, Quaternion.FromToRotation(along, flat) * rb.transform.rotation);
            }
            Renderer main = Trunk;
            if (main == null) return;
            Vector3 shift = spot - new Vector3(main.bounds.center.x, main.bounds.min.y, main.bounds.center.z);
            Pose(transform, transform.position + shift, transform.rotation);
            foreach (Rigidbody rb in limbs) if (rb != null) { rb.position = rb.transform.position; rb.rotation = rb.transform.rotation; }
            Physics.SyncTransforms();
        }

        /// <summary>The loose limbs, each with the place it turns round. A streamed pose stops easing them: whoever asks is about to move them.</summary>
        public List<(Transform Limb, Vector3 Pivot)> LooseLimbs()
        {
            poseTarget = false;
            var all = new List<(Transform, Vector3)>();
            foreach (Rigidbody rb in limbs)
                if (rb != null) all.Add((rb.transform, rb.TryGetComponent(out CharacterJoint joint) ? transform.TransformPoint(joint.connectedAnchor) : rb.transform.position));
            return all;
        }

        /// <summary>Puts a limb somewhere at once, its physics with it.</summary>
        public static void PutLimb(Transform limb, Vector3 at, Quaternion turn) => Pose(limb, at, turn);

        private static Vector3 Middle(Rigidbody rb) =>
            rb.TryGetComponent(out CapsuleCollider cap) ? rb.transform.TransformPoint(cap.center) : rb.worldCenterOfMass;

        private static void Pose(Transform t, Vector3 at, Quaternion turn)
        {
            t.SetPositionAndRotation(at, turn);
            if (!t.TryGetComponent(out Rigidbody rb)) return;
            rb.position = at;
            rb.rotation = turn;
        }

        /// <summary>Tap E: lifts a body off the table again (holding E cuts it). On one strapped into the buggy it gets in, like a tap on the buggy.</summary>
        public bool Tap(PlayerRefs player)
        {
            if (OnTable) return base.Interact(player);
            return Stowed && Vehicles.Buggy.Instance != null && Vehicles.Buggy.Instance.TryGetComponent(out Vehicles.BuggySeat seat) && seat.Tap(player);
        }

        public override bool Interact(PlayerRefs player) => OnTable ? CutTable.Instance.Interact(player) : base.Interact(player);

        public override string TaskName => OnTable ? "Cut" : base.TaskName;

        protected override float HighlightGlow => 0.2f;
    }
}
