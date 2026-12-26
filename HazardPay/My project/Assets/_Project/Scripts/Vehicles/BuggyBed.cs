using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// Sensor over the buggy's open bed: which loose Rigidbodies are resting in it, and how much they weigh.
    /// Cargo is never frozen or parented: it is real physics, so its weight presses the springs by itself.
    /// </summary>
    public partial class BuggyBed : MonoBehaviour
    {
        // Bed volume in buggy-local space (between the rails, from the floor up to a little above them).
        private const float Floor = 0.6f, Top = 1.5f;

        /// <summary>The Bed Rails are fitted: two more slots, and the volume grows with them.</summary>
        public bool Raised => rails != null;
        private float Height => Top - Floor + (Raised ? BuggyPlaceholderModel.RailRaise : 0f);
        private Vector3 Centre => new Vector3(0f, Floor + Height / 2f, -1.7f);
        private Vector3 Half => new Vector3(0.78f, Height / 2f, 0.98f);
        private GameObject rails;

        private void Update() => FitRails();

        /// <summary>Fits (or, on a new run, removes) the Bed Rails to match what the crew owns.</summary>
        public void FitRails()
        {
            GameManager gm = GameManager.Instance;
            bool want = gm != null && gm.Has(CrewUpgrade.BedRails);
            if (want == Raised) return;
            // The handling was tuned without them: they must not change how the body turns.
            Rigidbody body = GetComponent<Buggy>().Body;
            Vector3 inertia = body.inertiaTensor;
            Quaternion turn = body.inertiaTensorRotation;
            if (want) rails = BuggyPlaceholderModel.BuildBedRails(transform);
            else
            {
                DestroyImmediate(rails);
                rails = null;
            }
            body.inertiaTensor = inertia;
            body.inertiaTensorRotation = turn;
        }
        private const float RestingSpeed = 2.5f;

        private readonly Collider[] buffer = new Collider[48];
        private readonly List<Rigidbody> cargo = new List<Rigidbody>();
        private float nextPoll;

        public IReadOnlyList<Rigidbody> Cargo => cargo;
        public float CargoMass { get; private set; }

        public void PollEvery(float seconds)
        {
            if (Time.time < nextPoll) return;
            nextPoll = Time.time + seconds;
            Poll();
        }

        /// <summary>A point lies in the bed (between the rails, up to a little above them; a body may overhang a bit).</summary>
        public bool Holds(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world) - Centre;
            return Mathf.Abs(p.x) < Half.x + 0.15f && Mathf.Abs(p.z) < Half.z + 0.15f && p.y > -Half.y - 0.2f && p.y < Half.y + 0.25f;
        }

        /// <summary>Re-scans the bed now.</summary>
        public void Poll()
        {
            Buggy buggy = GetComponent<Buggy>();
            Rigidbody self = buggy.Body;
            cargo.Clear();
            CargoMass = 0f;
            // Co-op: bodies riding fixed in the bed while a crewmate drives are kinematic, but still cargo (and still weigh on the fuel).
            if (buggy.Networked)
                foreach (World.Carryable c in World.Carryable.Everything)
                    if (c != null && c.Networked && c.Root != null && c.Net.RideOn.Value == buggy.Link.NetworkObjectId && !cargo.Contains(c.Root))
                    {
                        cargo.Add(c.Root);
                        CargoMass += c.Mass;
                    }
            foreach (World.Carcass c in World.Carcass.All)
                if (c != null && c.Stowed && c.Root != null && !cargo.Contains(c.Root) && Holds(c.transform.position))
                {
                    cargo.Add(c.Root);
                    CargoMass += c.Mass;
                }
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(Centre), Half, buffer, transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody other = buffer[i].attachedRigidbody;
                if (other == null || other == self || other.isKinematic || cargo.Contains(other)) continue;
                if ((other.linearVelocity - self.GetPointVelocity(other.worldCenterOfMass)).magnitude > RestingSpeed) continue; // flying through, not resting
                cargo.Add(other);
                CargoMass += other.mass;
            }
        }
    }
}
