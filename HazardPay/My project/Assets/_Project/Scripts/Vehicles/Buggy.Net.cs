using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The buggy in co-op (BUILD-PLAN S2). The buggy is a network object (<see cref="NetBuggy"/>). The driver's machine owns it and runs
    /// its physics; every other copy is kinematic and follows the network transform. The host decides who sits where, and keeps fuel,
    /// damage, the tow hook and the bed cargo. Offline <see cref="Link"/> is null and everything below falls through to the old code.
    /// </summary>
    public partial class Buggy
    {
        /// <summary>The network side (null offline, or for a buggy built in a test arena).</summary>
        public NetBuggy Link { get; private set; }

        /// <summary>Spawned on the network right now.</summary>
        public bool Networked => Link != null && Link.IsSpawned;
        /// <summary>This machine runs the buggy's physics: offline, or it owns the network object (the driver's machine, else the host).</summary>
        public bool HasAuthority => !Networked || Link.IsOwner;
        /// <summary>This machine decides fuel, damage, seats and the tow: offline, or the host.</summary>
        public bool IsHostSide => !Networked || Link.IsServer;

        private Vector3 estimatedVelocity, estimatedFrom;
        private bool estimateReady;

        /// <summary>How fast it moves: the rigid body where this machine runs the physics, else measured from the network copy's motion.</summary>
        public Vector3 Velocity => HasAuthority && rb != null && !rb.isKinematic ? rb.linearVelocity : estimatedVelocity;

        /// <summary>The velocity of a point on the buggy (for cargo let go while it moves).</summary>
        public Vector3 PointVelocity(Vector3 world) => HasAuthority && rb != null && !rb.isKinematic ? rb.GetPointVelocity(world) : estimatedVelocity;

        /// <summary>The throttle the driver is giving (the host reads the driver's machine through the network).</summary>
        public float DriverThrottle => HasAuthority ? inThrottle : Link.Throttle.Value;

        public int SeatIndex(Seat s) => s != null ? seats.IndexOf(s) : -1;

        /// <summary>Nobody sits there, on this machine or (co-op) anywhere in the crew.</summary>
        public bool IsFree(Seat s)
        {
            if (s == null || s.Occupant != null) return false;
            return !Networked || Link.SeatHolder(seats.IndexOf(s)) == NetBuggy.Nobody;
        }

        private void FindLink() => Link = GetComponent<NetBuggy>();

        /// <summary>This machine starts or stops running the physics (the network side calls it when ownership changes).</summary>
        public void SetPhysicsAuthority(bool on)
        {
            if (rb == null) return;
            if (!on && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            rb.collisionDetectionMode = on ? CollisionDetectionMode.Continuous : CollisionDetectionMode.ContinuousSpeculative;
            rb.isKinematic = !on || winching;
            rb.interpolation = on ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            if (on) rb.WakeUp();
            estimateReady = false;
        }

        /// <summary>Host: hand over the motion when ownership moves (the new owner continues from here).</summary>
        public void SetMotion(Vector3 velocity, Vector3 angular)
        {
            if (rb == null || rb.isKinematic) return;
            rb.linearVelocity = velocity;
            rb.angularVelocity = angular;
        }

        /// <summary>Moves the buggy to a pose (taking it back from a driver who got out).</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            if (rb != null) { rb.position = position; rb.rotation = rotation; }
            Physics.SyncTransforms();
        }

        public Vector3 AngularVelocity => rb != null && !rb.isKinematic ? rb.angularVelocity : Vector3.zero;

        /// <summary>A crewmate's copy: the host's fuel, health and engine. Toasts and the darkening body follow the changes.</summary>
        public void MirrorState(float fuel, float health)
        {
            bool wasWrecked = Wrecked;
            Fuel = Mathf.Clamp01(fuel);
            if (Mathf.Abs(Health - health) > 0.0001f)
            {
                Health = Mathf.Clamp01(health);
                if (Wrecked != wasWrecked || Mathf.Abs(lookedAt - Health) > 0.02f) { lookedAt = Health; RefreshLook(); }
            }
        }

        private float lookedAt = 1f;

        /// <summary>A message for whoever rides in it: the local player if seated, and (host) every seated crewmate.</summary>
        public void TellRiders(string text, float seconds)
        {
            if (LocalBuggy == this) Hud.Toast(text, seconds);
            if (Networked && Link.IsServer) Link.RidersToastRpc(text, seconds);
        }

        /// <summary>Measures how a network copy moves (its rigid body is kinematic, so it has no velocity of its own).</summary>
        private void EstimateVelocity()
        {
            if (HasAuthority && !rb.isKinematic) { estimateReady = false; estimatedVelocity = rb.linearVelocity; return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 p = transform.position;
            if (!estimateReady) { estimateReady = true; estimatedFrom = p; estimatedVelocity = Vector3.zero; return; }
            estimatedVelocity = Vector3.Lerp(estimatedVelocity, (p - estimatedFrom) / dt, 0.25f);
            estimatedFrom = p;
        }

        /// <summary>
        /// A copy that doesn't run the physics: the wheels still follow the ground (they are cosmetic here), the front wheels take the
        /// driver's steering, and the host's systems tick (fuel, noise, bites, the tow's wear).
        /// </summary>
        private void RemoteStep(float dt)
        {
            Transform t = transform;
            Vector3 up = t.up;
            forwardSpeed = Vector3.Dot(estimatedVelocity, t.forward);
            steerAngle = Mathf.MoveTowards(steerAngle, Link.SteerAngle.Value, 120f * dt);
            for (int i = 0; i < 4; i++)
            {
                Wheel w = wheels[i];
                bool hit = Cast(t.TransformPoint(w.Anchor), -up, out float dist, out Vector3 normal);
                float c = hit ? Mathf.Clamp(suspensionLength - dist, 0f, suspensionLength) : 0f;
                w.CompVel = (c - w.Compression) / dt;
                w.Compression = Mathf.MoveTowards(w.Compression, c, maxRiseSpeed * dt);
                w.Grounded = hit;
            }
            if (Tilt > winchTilt && estimatedVelocity.magnitude < 0.6f) tiltTimer += dt;
            else if (Tilt <= winchTilt) tiltTimer = 0f;
            SystemsStep(dt);
        }

        /// <summary>The driver's machine feels the weight of bodies that ride fixed in the bed (they are kinematic there, see NetCarryable).</summary>
        private void PressRiders()
        {
            if (!Networked) return;
            ulong me = Link.NetworkObjectId;
            foreach (Carryable c in Carryable.Everything)
            {
                if (c == null || !c.Networked || c.Net.RideOn.Value != me || c.Root == null) continue;
                rb.AddForceAtPosition(Physics.gravity * c.Mass, c.Root.worldCenterOfMass);
            }
        }

        // ---------- requests that go through the host ----------

        /// <summary>Takes a seat: offline at once; in co-op the host says yes (and hands the driver the physics) and then we sit.</summary>
        public bool RequestBoard(PlayerRefs p, Seat s)
        {
            if (!Networked) return Board(p, s);
            if (p == null || s == null || !IsFree(s) || LocalSeat != null || winching || Link.SeatPending) return false;
            Link.RequestSeat(seats.IndexOf(s));
            return true;
        }

        /// <summary>The local player left a seat: the host frees it (and takes the physics back from a driver).</summary>
        private void NotifyLeft(Seat s, bool wasDriver)
        {
            if (!Networked) return;
            Link.LocalLeft(seats.IndexOf(s), wasDriver && HasAuthority, transform.position, transform.rotation, Velocity, AngularVelocity);
        }

        /// <summary>The network object is going away (launch, a new run): get out first, so the player is not destroyed with the seat.</summary>
        public void ExitLocalSeat(bool tellHost)
        {
            if (LocalBuggy != this || LocalSeat == null) return;
            Exit(LocalSeat, tellHost);
        }

        /// <summary>Host: a crewmate's machine reported the buggy ran into a creature (their copy runs the physics).</summary>
        public void ServerRam(Creature creature, float rel, Vector3 point, Vector3 push)
        {
            if (creature == null || creature.IsDead) return;
            Damage(rel * rel * creature.BodyMass / DamageDivisor);
            creature.BuggyRam(rel, null, point, push);
        }
    }
}
