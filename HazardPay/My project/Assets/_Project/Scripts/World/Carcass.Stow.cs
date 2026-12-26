using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.Vehicles;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>A body wrapped and strapped in the buggy bed: it looks and collides like a small bundle until lifted out.</summary>
    public partial class Carcass
    {
        public static readonly Vector3 BundleSize = new Vector3(0.7f, 0.44f, 0.55f);

        /// <summary>Strapped into a buggy bed: the cutting table leaves it alone; thieves have to tear it loose first.</summary>
        public bool Stowed { get; private set; }

        private GameObject bundle;
        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<Collider> disabled = new List<Collider>();
        private readonly List<Collider> ignored = new List<Collider>();
        private Vector3 boxCentre, boxSize;
        private Vector3? looseCentreOfMass;

        /// <summary>The look and the colliders, on every machine. Physics authority and position are the caller's business.</summary>
        public void SetStowed(bool on, Buggy buggy)
        {
            if (on == Stowed) return;
            var box = GetComponent<BoxCollider>();
            if (on)
            {
                Stowed = true;
                // Thieves and the bed go by the centre of mass, and a kinematic body ignores a new one: set it before it is one.
                if (!Root.isKinematic)
                {
                    looseCentreOfMass = Root.centerOfMass;
                    Root.centerOfMass = Vector3.zero;
                }
                SetPhysicsAuthority(false);
                hidden.Clear();
                foreach (Renderer r in GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                disabled.Clear();
                foreach (Collider c in GetComponentsInChildren<Collider>()) if (c != box && c.enabled) { c.enabled = false; disabled.Add(c); }
                boxCentre = box.center;
                boxSize = box.size;
                box.center = Vector3.zero;
                box.size = BundleSize;
                ignored.Clear();
                if (buggy != null)
                    foreach (Collider c in buggy.GetComponentsInChildren<Collider>())
                        if (c != null && c.attachedRigidbody == buggy.Body) { ignored.Add(c); Physics.IgnoreCollision(box, c, true); }
                bundle = BuildBundle(transform);
                return;
            }
            Stowed = false;
            DestroyImmediate(bundle);
            box.center = boxCentre;
            box.size = boxSize;
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
            foreach (Collider c in disabled) if (c != null) c.enabled = true;
            foreach (Collider c in ignored) if (c != null) Physics.IgnoreCollision(box, c, false);
        }

        /// <summary>This bundle doesn't collide with that body (a large one it is strapped on top of).</summary>
        public void IgnoreWhileStowed(Carcass other)
        {
            var box = GetComponent<BoxCollider>();
            foreach (Collider c in other.GetComponentsInChildren<Collider>())
                if (c != null && c.enabled) { ignored.Add(c); Physics.IgnoreCollision(box, c, true); }
        }

        /// <summary>Something is pulling at the straps: the bundle jerks about.</summary>
        public void ShakeStraps()
        {
            if (bundle != null) bundle.transform.localPosition = Random.insideUnitSphere * 0.06f;
        }

        /// <summary>Host or solo: unwraps it above where it lay and gives it back to physics.</summary>
        public void Unstow()
        {
            if (!Stowed) return;
            // The full body is far bigger than the bundle: don't open it inside the buggy. (On long legs the trunk is high above its feet.)
            transform.position += Vector3.up * 0.8f - (stilted ? transform.rotation * new Vector3(0f, boxCentre.y - 0.4f, 0f) : Vector3.zero);
            if (Root != null) Root.position = transform.position;
            SetStowed(false, null);
            if (Networked && Net.Riding) Net.ServerEndRide(Vector3.zero);
            else SetPhysicsAuthority(HasAuthority);
        }

        public override void OnPickedUp(PlayerRefs player)
        {
            if (!Networking.Net.IsClientOnly) Unstow();
            base.OnPickedUp(player);
        }

        private static GameObject BuildBundle(Transform body)
        {
            using var surface = PropKit.Use(Surface.Painted);
            var go = new GameObject("Bundle");
            go.transform.SetParent(body, false);
            var canvas = new Color(0.72f, 0.64f, 0.48f);
            var strap = new Color(0.35f, 0.22f, 0.14f);
            PropKit.Block(go.transform, Vector3.zero, BundleSize, canvas);
            for (int side = -1; side <= 1; side += 2)
                PropKit.Block(go.transform, new Vector3(side * 0.2f, 0f, 0f), new Vector3(0.06f, BundleSize.y + 0.02f, BundleSize.z + 0.02f), strap);
            return go;
        }
    }
}
