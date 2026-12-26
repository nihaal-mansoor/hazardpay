using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Ragdoll physics for a contractor (CrewModel's joint skeleton): a rigidbody and a collider per body segment,
    /// joined with limited joints, so a fallen contractor crumples and sprawls where they drop. Bodies settle and
    /// then freeze (no endless jitter). Can be switched off (carried) and on again (dropped).
    /// Ragdoll colliders never push the local player around.
    /// </summary>
    public class Ragdoll : MonoBehaviour
    {
        private readonly List<Rigidbody> bodies = new List<Rigidbody>();
        private CrewModel model;
        private float settleCheck;
        private bool active;

        public bool Active => active;
        public Transform Hips => model != null ? model.Hips : transform;

        /// <summary>Adds the physics to a contractor model (once) and lets it fall, pushed by <paramref name="push"/>.</summary>
        public static Ragdoll Make(CrewModel crew, Vector3 push)
        {
            Ragdoll r = crew.GetComponent<Ragdoll>();
            if (r == null)
            {
                r = crew.gameObject.AddComponent<Ragdoll>();
                r.model = crew;
                r.Build();
            }
            r.Go(push);
            return r;
        }

        private void Build()
        {
            CrewModel m = model;
            Rigidbody hips = Segment(m.Hips, null, new Vector3(0f, 0.02f, 0f), 0.15f, 0.42f, 0, 10f, 0f, 0f, 0f);
            Rigidbody spine = Segment(m.Spine, hips, new Vector3(0f, 0.3f, 0f), 0.18f, 0.62f, 1, 12f, -25f, 30f, 25f);
            Segment(m.Head, spine, new Vector3(0f, 0.15f, 0.02f), 0.17f, 0f, -1, 4f, -40f, 40f, 35f);
            foreach (var (shoulder, elbow) in new[] { (m.ShoulderL, m.ElbowL), (m.ShoulderR, m.ElbowR) })
            {
                Rigidbody upper = Segment(shoulder, spine, new Vector3(0f, -0.16f, 0f), 0.075f, 0.38f, 1, 3f, -70f, 80f, 60f);
                Segment(elbow, upper, new Vector3(0f, -0.18f, 0f), 0.065f, 0.4f, 1, 2f, -5f, 120f, 15f);
            }
            foreach (var (thigh, knee) in new[] { (m.ThighL, m.KneeL), (m.ThighR, m.KneeR) })
            {
                Rigidbody upper = Segment(thigh, hips, new Vector3(0f, -0.22f, 0f), 0.095f, 0.5f, 1, 6f, -80f, 40f, 30f);
                Segment(knee, upper, new Vector3(0f, -0.24f, 0.02f), 0.085f, 0.55f, 1, 4f, -120f, 5f, 10f);
            }

            // Never shove the local player (or block them when they walk over a body).
            Collider player = Core.GameManager.Instance != null && Core.GameManager.Instance.Player != null ? Core.GameManager.Instance.Player.Body : null;
            if (player != null)
                foreach (Collider c in GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(c, player, true);
        }

        /// <summary>
        /// One segment: a capsule (or sphere when height is 0) along local Y/X, a rigidbody, and a joint to its parent
        /// with a bend range (low/high, degrees, around the segment's X axis) and a sideways swing.
        /// </summary>
        private Rigidbody Segment(Transform t, Rigidbody parent, Vector3 centre, float radius, float height, int axis, float mass,
            float low, float high, float swing)
        {
            Collider col;
            if (height <= 0f)
            {
                var s = t.gameObject.AddComponent<SphereCollider>();
                s.center = centre;
                s.radius = radius;
                col = s;
            }
            else
            {
                var c = t.gameObject.AddComponent<CapsuleCollider>();
                c.center = centre;
                c.radius = radius;
                c.height = height;
                c.direction = axis < 0 ? 1 : axis; // 0 = X (hips across), 1 = Y (limbs)
                col = c;
            }
            col.enabled = false;

            var rb = t.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.6f;
            rb.solverIterations = 14;
            rb.solverVelocityIterations = 6;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.isKinematic = true;
            bodies.Add(rb);

            if (parent != null)
            {
                var j = t.gameObject.AddComponent<CharacterJoint>();
                j.connectedBody = parent;
                j.anchor = Vector3.zero;
                j.axis = Vector3.right;
                j.swingAxis = Vector3.forward;
                j.lowTwistLimit = new SoftJointLimit { limit = low };
                j.highTwistLimit = new SoftJointLimit { limit = high };
                j.swing1Limit = new SoftJointLimit { limit = swing };
                j.swing2Limit = new SoftJointLimit { limit = swing * 0.6f };
                j.enableProjection = true;
                j.projectionDistance = 0.05f;
                j.enablePreprocessing = false;
            }
            return rb;
        }

        /// <summary>Physics on: the body falls and sprawls.</summary>
        public void Go(Vector3 push)
        {
            active = true;
            settleCheck = Time.time + 2.5f;
            foreach (Rigidbody rb in bodies)
            {
                rb.isKinematic = false;
                rb.GetComponent<Collider>().enabled = true;
                rb.linearVelocity = push * (rb == bodies[0] ? 1f : 0.7f);
                rb.WakeUp();
            }
            if (bodies.Count > 1) bodies[1].AddTorque(Random.insideUnitSphere * 30f, ForceMode.Impulse);
        }

        /// <summary>Physics off (being carried, or settled): the segments hold their current pose.</summary>
        public void Freeze(bool keepColliders = true)
        {
            active = false;
            foreach (Rigidbody rb in bodies)
            {
                rb.isKinematic = true;
                rb.GetComponent<Collider>().enabled = keepColliders;
            }
        }

        private void Update()
        {
            if (!active || Time.time < settleCheck) return;
            settleCheck = Time.time + 0.5f;
            foreach (Rigidbody rb in bodies)
                if (rb.linearVelocity.sqrMagnitude > 0.02f || rb.angularVelocity.sqrMagnitude > 0.2f) return;
            Freeze(); // at rest: lock it so it doesn't twitch forever
        }
    }
}
