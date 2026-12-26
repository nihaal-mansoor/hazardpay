using System.Collections.Generic;
using HazardPay.Networking;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// A physical thing you carry in your arms (not in the bag): a carcass, a sled, later a jerry can or a lure.
    /// Hold E to pick it up (or drag it, if it is too heavy to lift alone); tap E or G to put it down; hold G and let go to throw it.
    /// The carrying itself lives in <see cref="PlayerCarry"/>.
    /// Co-op (S1): put a <see cref="NetCarryable"/> on the same network object and the host decides who carries it; the
    /// machine that owns it moves the physics (<see cref="HasAuthority"/>), every other copy is kinematic and follows.
    /// </summary>
    public abstract class Carryable : Interactable
    {
        /// <summary>Up to this mass one player can lift it. Heavier things can only be dragged (or lifted by two).</summary>
        public const float MaxLiftKg = 150f;

        public static readonly List<Carryable> Everything = new List<Carryable>();

        /// <summary>Total mass in kilograms.</summary>
        public float Mass { get; protected set; } = 20f;
        /// <summary>The body the player pulls on.</summary>
        public Rigidbody Root { get; protected set; }
        /// <summary>Who is holding it on this machine (the local player, or a test bot). Remote carriers live in <see cref="Net"/>.</summary>
        public readonly List<PlayerRefs> Carriers = new List<PlayerRefs>();
        /// <summary>When it was last let go (Time.time); selling waits a moment so a thrown body doesn't count mid-air.</summary>
        public float ReleasedAt { get; private set; } = -99f;

        /// <summary>Offline tests: a stand-in for the second lifter (any transform at a player's feet).</summary>
        [System.NonSerialized] public Transform TestPartner;
        /// <summary>Offline tests: the stand-in's own speed multiplier (1 = unloaded).</summary>
        [System.NonSerialized] public float TestPartnerSpeed = 1f;

        private NetCarryable net;
        private bool netLooked;

        /// <summary>The middle of what you see. (A body's own position is where its feet were: up to 1.5 m away, even under the floor.)</summary>
        public virtual Vector3 Centre => transform.position;

        /// <summary>The network side, if this object has one (null offline or for local-only things).</summary>
        public NetCarryable Net
        {
            get
            {
                if (!netLooked) { netLooked = true; net = GetComponent<NetCarryable>(); }
                return net;
            }
        }

        /// <summary>Spawned on the network right now (co-op).</summary>
        public bool Networked => Net != null && Net.IsSpawned;

        /// <summary>This machine moves the physics: offline, or it owns the network object.</summary>
        public bool HasAuthority => !Networked || Net.IsOwner;

        public bool IsCarried => Carriers.Count > 0 || (Networked && Net.AnyCarrier);
        public virtual bool DragOnly => Mass > MaxLiftKg;

        /// <summary>Two players can lift it together (bodies over 150 kg).</summary>
        public virtual bool LiftTogether => DragOnly;

        /// <summary>Walking speed factor while dragging this (1 = normal). Bodies crawl at 1.6 m/s; a sled is much faster.</summary>
        public virtual float DragSpeedFactor => PlayerCarry.DragSpeed / 5.5f;

        /// <summary>Extra walking-speed factor on the carrier (1 = none); a body that thieves tug at slows you.</summary>
        public virtual float CarrySlow => 1f;

        /// <summary>Items that pull themselves (a sled on a rope) take over the drag from <see cref="PlayerCarry"/>: return true once handled.</summary>
        public virtual bool DragStep(PlayerRefs player) => false;

        /// <summary>It is being dragged and has stopped following: let go of whatever is hooked on something (a body's legs).</summary>
        public virtual void Unhook() { }

        /// <summary>The buggy's tow hook accepts it (bodies and the sled).</summary>
        public virtual bool Towable => false;

        /// <summary>The name shown when you look at it.</summary>
        public abstract string Label { get; }

        /// <summary>Half the longest side, to keep it clear of the camera while held.</summary>
        public virtual float HoldRadius => 0.5f;

        protected override void OnEnable()
        {
            base.OnEnable();
            Everything.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Everything.Remove(this);
            Settled();
        }

        public virtual bool CanCarry(PlayerRefs player, out string reason)
        {
            reason = null;
            if (PlayerCarry.LocalActive || player.Inventory.HandsFull) { reason = "Your hands are full"; return false; }
            if (IsCarried && !Carriers.Contains(player) && !CanJoinLift) { reason = "Someone is already carrying it"; return false; }
            return true;
        }

        /// <summary>A crewmate holds it alone and it is heavy enough to share: you can take the other end.</summary>
        public bool CanJoinLift => LiftTogether && Networked && Net.AnyCarrier && Net.Helper.Value == NetCarryable.Nobody && !Net.IsCarrier(Networking.Net.LocalId);

        /// <summary>The rigid body to grab when dragging: the one nearest to the player.</summary>
        public virtual Rigidbody Grip(Vector3 from)
        {
            Rigidbody best = Root;
            float bestDistance = float.MaxValue;
            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
            {
                float d = (rb.worldCenterOfMass - from).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = rb; }
            }
            return best;
        }

        /// <summary>True while E should NOT drop it (the item has its own use for a held E, e.g. pouring a jerry can at the buggy).</summary>
        public virtual bool WantsHeldE(PlayerRefs player)
        {
            // E is for hooking it to the buggy while you look at the tow hook.
            var interactor = player.GetComponent<PlayerInteractor>();
            return interactor != null && interactor.Target is Vehicles.BuggyHook;
        }

        public virtual void OnPickedUp(PlayerRefs player) { }

        public virtual void OnPutDown(PlayerRefs player) => ReleasedAt = Time.time;

        // ---------- host-side hooks (offline they run too, on the same machine) ----------

        /// <summary>Host: may this client pick it up now?</summary>
        public virtual bool ServerMayCarry(ulong clientId) => true;

        /// <summary>Host: a carrier took hold of it (client id).</summary>
        public virtual void ServerOnPickedUp(ulong clientId) { }

        /// <summary>Host: it was let go (the release is final: the host has the physics again). Selling waits from here.</summary>
        public virtual void ServerOnReleased(ulong clientId) => ReleasedAt = Time.time;

        /// <summary>Host: things that ride on this one and move with it (a sled's bodies): they go to whoever pulls it.</summary>
        public virtual IEnumerable<NetCarryable> ServerRiders() { yield break; }

        /// <summary>Host: true while a client may keep the physics of this uncarried thing (it rides on something that client pulls).</summary>
        public virtual bool ServerRidesWith(ulong owner)
        {
            // On the buggy's tow rope: it goes with whoever drives (S2).
            Vehicles.Buggy b = Vehicles.Buggy.Instance;
            return b != null && b.Networked && b.Tow != null && b.Tow.Towed == this && b.Link.OwnerClientId == owner;
        }

        /// <summary>
        /// The pose of the pieces hanging off the root (a body's limbs) as text, "" when there is nothing to sync. Only the root
        /// travels with the network transform, so a copy that never ran the physics gets this before it takes over (or comes to rest).
        /// </summary>
        public virtual string CapturePose() => "";

        public virtual void ApplyPose(string pose) { }

        /// <summary>A shorter pose for the stream that runs while it is carried or tumbling (S2).</summary>
        public virtual string CapturePoseLite() => CapturePose();

        /// <summary>A streamed pose: copies that don't run the physics ease towards it (default: snap).</summary>
        public virtual void ApplyPoseSmooth(string pose) => ApplyPose(pose);

        /// <summary>
        /// This machine starts or stops moving the physics. With authority every rigid body is dynamic and interpolated;
        /// without it they are kinematic and follow the network transform (no interpolation, which would fight it).
        /// </summary>
        public virtual void SetPhysicsAuthority(bool on)
        {
            if (on && Networked && Root != null && Root.isKinematic) Settle();
            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
            {
                if (rb == null) continue;
                if (!on && !rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                rb.isKinematic = !on;
                rb.interpolation = on ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
                if (on) rb.WakeUp();
            }
        }

        private const float SettleSeconds = 0.5f, SettleSpeed = 0.15f;
        private readonly List<(Rigidbody body, float was)> settling = new List<(Rigidbody, float)>();
        private float settledAt;

        /// <summary>
        /// The copies on two machines lie a centimetre or so differently, so a body on a sled can overlap the deck when its physics
        /// wake up here. Pushed apart at full speed it is thrown off; for the first moment it only eases out.
        /// </summary>
        private void Settle()
        {
            settledAt = Time.time + SettleSeconds;
            if (settling.Count > 0 || !isActiveAndEnabled) return;
            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>())
            {
                settling.Add((rb, rb.maxDepenetrationVelocity));
                rb.maxDepenetrationVelocity = SettleSpeed;
            }
            StartCoroutine(SettleDown());
        }

        private System.Collections.IEnumerator SettleDown()
        {
            while (Time.time < settledAt) yield return null;
            Settled();
        }

        private void Settled()
        {
            foreach ((Rigidbody body, float was) in settling) if (body != null) body.maxDepenetrationVelocity = was;
            settling.Clear();
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            bool allowed = CanCarry(player, out string reason);
            bool join = CanJoinLift;
            return new InteractionInfo
            {
                Title = Label,
                Details = join ? "Take the other end" : DragOnly ? "Too heavy to lift alone" : "",
                Action = join ? "Hold E: Lift together" : DragOnly ? "Hold E: Drag" : "Hold E: Pick up",
                HoldSeconds = 0.4f,
                Allowed = allowed,
                Reason = reason
            };
        }

        public override bool Interact(PlayerRefs player)
        {
            if (!CanCarry(player, out _)) return false;
            return PlayerCarry.Of(player).Begin(this);
        }

        public override string TaskName => "Carry";
    }
}
