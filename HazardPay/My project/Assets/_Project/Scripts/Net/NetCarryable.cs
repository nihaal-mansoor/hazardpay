using System.Linq;
using HazardPay.Player;
using HazardPay.World;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// The co-op side of a physical thing you carry (BUILD-PLAN S1): the ownership pattern every networked physics object
    /// follows (bodies, the sled; later the buggy's cargo, the lure, the Stalker's stolen gun).
    /// <list type="bullet">
    /// <item>The host owns it at rest and runs its physics; every other copy is kinematic and follows the NetworkTransform
    /// (owner-authoritative, so whoever owns the object moves it).</item>
    /// <item>A carrier asks the host (<see cref="RequestPickup"/>). The host records the carrier (<see cref="Lead"/>), hands
    /// the network object to that client (their machine now runs the physics: smooth hands, no lag) and answers.</item>
    /// <item>Letting go or throwing (<see cref="LocalRelease"/>) sends the pose and velocity to the host, which takes the object back
    /// and carries on from there.</item>
    /// <item>A second carrier (<see cref="Helper"/>) can join a heavy one (two-carrier lift); the lead's machine moves it,
    /// either one letting go drops it.</item>
    /// <item>Things riding on it (a sled's bodies, <see cref="Carryable.ServerRiders"/>) go to the same owner and come back with it.</item>
    /// </list>
    /// Offline nothing here runs: <see cref="Carryable.HasAuthority"/> is true and the old single-player code path is unchanged.
    /// </summary>
    public class NetCarryable : NetworkBehaviour
    {
        public const ulong Nobody = ulong.MaxValue;

        /// <summary>Host-written: who holds it (their machine owns the physics), and the second lifter.</summary>
        public readonly NetworkVariable<ulong> Lead = new NetworkVariable<ulong>(Nobody);
        public readonly NetworkVariable<ulong> Helper = new NetworkVariable<ulong>(Nobody);

        /// <summary>Host-written: thieves pulling at it right now (they slow whoever carries it).</summary>
        public readonly NetworkVariable<int> Tug = new NetworkVariable<int>();

        /// <summary>
        /// Host-written (S2): the vehicle (network object id) this rides fixed in, and where in its frame. While a crewmate drives the
        /// buggy, bodies in its bed ride like this on every machine (kinematic, placed in the bed each frame), so the copy that only
        /// follows the network can't make them jitter or slide.
        /// </summary>
        public readonly NetworkVariable<ulong> RideOn = new NetworkVariable<ulong>(Nobody);
        /// <summary>Host-written: the ride is a strapped bundle in a railed bed (see <see cref="World.Carcass.SetStowed"/>).</summary>
        public readonly NetworkVariable<bool> Strapped = new NetworkVariable<bool>();
        public readonly NetworkVariable<Vector3> RidePos = new NetworkVariable<Vector3>();
        public readonly NetworkVariable<Quaternion> RideRot = new NetworkVariable<Quaternion>(Quaternion.identity);

        /// <summary>Rides fixed in a vehicle right now.</summary>
        public bool Riding => IsSpawned && RideOn.Value != Nobody;

        private Carryable item;
        private bool rideApplied;
        private Vehicles.Buggy rideBuggy;
        private readonly System.Collections.Generic.List<Collider> rideIgnored = new System.Collections.Generic.List<Collider>();
        private readonly System.Collections.Generic.List<Collider> rideOwn = new System.Collections.Generic.List<Collider>();
        private float nextPoseStream;
        private string lastStreamed = "";
        private NetworkTransform netTransform;
        private bool applied, appliedAuthority;
        private Vector3 lastPosition, estimatedVelocity;
        private float strayedSince = -1f;
        private bool restPoseSent;

        /// <summary>Handed out with every host decision, for tests: "granted 3", "released 3", "took back"...</summary>
        public string LastEvent { get; private set; } = "";

        public Carryable Item
        {
            get
            {
                if (item == null) item = GetComponent<Carryable>();
                return item;
            }
        }

        public bool AnyCarrier => Lead.Value != Nobody;
        public bool IsCarrier(ulong clientId) => clientId != Nobody && (Lead.Value == clientId || Helper.Value == clientId);
        /// <summary>The host's guess at how fast a client-owned copy is moving (used when it takes one back without a release).</summary>
        public Vector3 EstimatedVelocity => estimatedVelocity;

        private void Awake()
        {
            // Owner-authoritative movement: while the host owns it, this is exactly the old server-authoritative transform.
            netTransform = GetComponent<NetworkTransform>();
            if (netTransform != null) netTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            var obj = GetComponent<NetworkObject>();
            if (obj != null) obj.DontDestroyWithOwner = true; // a carrier who disconnects must not take the body with them
        }

        /// <summary>Bodies tumble: sync every rotation axis (creatures alive only sync their heading). Call on every machine.</summary>
        public void SyncFullRotation()
        {
            if (netTransform == null) netTransform = GetComponent<NetworkTransform>();
            if (netTransform == null) return;
            netTransform.SyncRotAngleX = netTransform.SyncRotAngleY = netTransform.SyncRotAngleZ = true;
        }

        public override void OnNetworkSpawn()
        {
            lastPosition = transform.position;
            applied = false;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            Carryable it = Item;
            if (it != null)
            {
                bool authority = IsOwner && !Riding; // riding: kinematic everywhere, placed in the vehicle's frame
                if (!applied || authority != appliedAuthority)
                {
                    applied = true;
                    appliedAuthority = authority;
                    it.SetPhysicsAuthority(authority);
                }
                StreamPose(it);
            }
            if (IsServer) ServerTick(it);
        }

        // ---------- riding fixed in a vehicle (S2) ----------

        /// <summary>Host: from now on it rides fixed where it lies in the vehicle (kinematic on every machine).</summary>
        public void ServerBeginRide(NetworkObject vehicle)
        {
            if (!IsServer || vehicle == null || Riding) return;
            Transform v = vehicle.transform;
            RidePos.Value = v.InverseTransformPoint(transform.position);
            RideRot.Value = Quaternion.Inverse(v.rotation) * transform.rotation;
            RideOn.Value = vehicle.NetworkObjectId; // last, so the frame values arrive with (or before) it
            LastEvent = "ride " + vehicle.NetworkObjectId;
            ApplyRide(true);
        }

        /// <summary>Host: it rides as a strapped bundle at this place in the vehicle.</summary>
        public void ServerBeginRide(NetworkObject vehicle, Vector3 position, Quaternion rotation)
        {
            if (!IsServer || vehicle == null || Riding) return;
            Strapped.Value = true;
            RidePos.Value = position;
            RideRot.Value = rotation;
            RideOn.Value = vehicle.NetworkObjectId;
            LastEvent = "strapped " + vehicle.NetworkObjectId;
            ApplyRide(true);
        }

        /// <summary>Host: plain physics again (the host drives again, nobody drives, it was picked up or the buggy tipped).</summary>
        public void ServerEndRide(Vector3 velocity)
        {
            if (!IsServer || !Riding) return;
            RideOn.Value = Nobody;
            Strapped.Value = false;
            LastEvent = "ride ended";
            ApplyRide(false);
            Carryable it = Item;
            if (it == null) return;
            applied = true;
            appliedAuthority = IsOwner;
            it.SetPhysicsAuthority(IsOwner);
            if (IsOwner && it.Root != null && !it.Root.isKinematic)
            {
                foreach (Rigidbody rb in it.GetComponentsInChildren<Rigidbody>()) if (rb != null && !rb.isKinematic) rb.linearVelocity = velocity;
            }
        }

        private Vehicles.Buggy RideVehicle()
        {
            ulong id = RideOn.Value;
            if (rideBuggy != null && rideBuggy.Link != null && rideBuggy.Link.IsSpawned && rideBuggy.Link.NetworkObjectId == id) return rideBuggy;
            rideBuggy = null;
            if (NetworkManager != null && NetworkManager.SpawnManager != null && NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject obj) && obj != null)
                rideBuggy = obj.GetComponent<Vehicles.Buggy>();
            return rideBuggy;
        }

        /// <summary>The body and the vehicle stop touching while it rides (they move as one), and touch again after.</summary>
        private void ApplyRide(bool on)
        {
            if (on == rideApplied) return;
            if (on)
            {
                Vehicles.Buggy b = RideVehicle();
                if (b == null || b.Body == null) return;
                rideApplied = true;
                rideOwn.Clear();
                rideIgnored.Clear();
                if (Item != null) foreach (Collider c in Item.GetComponentsInChildren<Collider>()) if (c != null && c.enabled) rideOwn.Add(c);
                foreach (Collider c in b.GetComponentsInChildren<Collider>())
                    if (c != null && c.attachedRigidbody == b.Body) rideIgnored.Add(c); // not the seated players' capsules
                foreach (Collider a in rideOwn) foreach (Collider c in rideIgnored) Physics.IgnoreCollision(a, c, true);
                return;
            }
            rideApplied = false;
            foreach (Collider a in rideOwn) foreach (Collider c in rideIgnored) if (a != null && c != null) Physics.IgnoreCollision(a, c, false);
            rideOwn.Clear();
            rideIgnored.Clear();
            rideBuggy = null;
        }

        private void LateUpdate()
        {
            if (!IsSpawned) return;
            bool ride = Riding;
            if (ride != rideApplied) ApplyRide(ride);
            if (!IsServer && Item is World.Carcass body) body.SetStowed(ride && Strapped.Value, ride ? RideVehicle() : null);
            if (!ride) return;
            Vehicles.Buggy b = RideVehicle();
            Carryable it = Item;
            if (b == null || it == null) return;
            if (it.Root != null && !it.Root.isKinematic) it.SetPhysicsAuthority(false);
            Transform v = b.transform;
            Vector3 p = v.TransformPoint(RidePos.Value);
            Quaternion r = v.rotation * RideRot.Value;
            transform.SetPositionAndRotation(p, r);
            if (it.Root != null && it.Root.transform == transform) { it.Root.position = p; it.Root.rotation = r; }
        }

        public override void OnNetworkDespawn() => ApplyRide(false);

        // ---------- limb poses while it moves (S2) ----------

        /// <summary>
        /// The machine that runs the physics sends the limb pose 8 times a second while it is carried or tumbling (only the root is in
        /// the network transform); the other copies ease towards it. At rest the host sends one exact pose (ServerTick).
        /// </summary>
        private void StreamPose(Carryable it)
        {
            if (!IsOwner || Riding || it.Root == null || it.Root.isKinematic) return;
            if (Time.unscaledTime < nextPoseStream) return;
            bool moving = AnyCarrier || it.Carriers.Count > 0 || !it.Root.IsSleeping() && it.Root.linearVelocity.sqrMagnitude > 0.04f;
            if (!moving) return;
            nextPoseStream = Time.unscaledTime + 0.125f;
            string pose = it.CapturePoseLite();
            if (string.IsNullOrEmpty(pose) || pose == lastStreamed) return;
            lastStreamed = pose;
            PosesSent++;
            if (IsServer) PoseStreamRpc(pose);
            else PoseUpRpc(pose);
        }

        /// <summary>Poses this machine has streamed (tests).</summary>
        public int PosesSent { get; private set; }
        /// <summary>Streamed poses this machine received (tests).</summary>
        public int PosesReceived { get; private set; }

        [Rpc(SendTo.Server)]
        private void PoseUpRpc(string pose, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            PosesReceived++;
            Item?.ApplyPoseSmooth(pose);
            PoseStreamRpc(pose);
        }

        [Rpc(SendTo.NotServer)]
        private void PoseStreamRpc(string pose)
        {
            if (IsOwner) return; // the owner's own simulation wins
            PosesReceived++;
            Item?.ApplyPoseSmooth(pose);
        }

        private void ServerTick(Carryable it)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            if (!IsOwner) estimatedVelocity = Vector3.Lerp(estimatedVelocity, (transform.position - lastPosition) / dt, 0.3f);
            else estimatedVelocity = Vector3.zero;
            lastPosition = transform.position;
            if (it == null) return;

            // A carrier who left the session lets go.
            var connected = NetworkManager.ConnectedClientsIds;
            if (Lead.Value != Nobody && !connected.Contains(Lead.Value)) ServerRelease(Lead.Value, false, transform.position, transform.rotation, estimatedVelocity, Vector3.zero, "");
            else if (Helper.Value != Nobody && !connected.Contains(Helper.Value)) ServerRelease(Helper.Value, false, transform.position, transform.rotation, estimatedVelocity, Vector3.zero, "");

            // Nobody holds it but a client still runs its physics: fine while it rides on something that client pulls, else it comes home.
            if (!AnyCarrier && OwnerClientId != NetworkManager.ServerClientId && !it.ServerRidesWith(OwnerClientId))
            {
                if (strayedSince < 0f) strayedSince = Time.time;
                if (Time.time - strayedSince > 0.5f) ServerTakeBack(null);
            }
            else strayedSince = -1f;

            // Once our copy comes to rest, the crewmates' copies take its limb pose (only the root is in the network transform).
            if (IsOwner && it.Root != null && !it.Root.isKinematic)
            {
                bool asleep = it.Root.IsSleeping();
                if (asleep && !restPoseSent) { restPoseSent = true; ServerSendPose(); }
                else if (!asleep) restPoseSent = false;
            }
        }

        /// <summary>Host: every crewmate's copy takes the host's limb pose (before one of them takes over, or at rest).</summary>
        public void ServerSendPose()
        {
            if (!IsServer || Item == null) return;
            string pose = Item.CapturePose();
            if (!string.IsNullOrEmpty(pose)) PoseRpc(pose);
        }

        [Rpc(SendTo.NotServer)]
        private void PoseRpc(string pose)
        {
            if (!IsOwner) Item?.ApplyPose(pose); // the owner's own simulation wins
        }

        // ---------- picking up ----------

        /// <summary>The local player wants it: ask the host (the host answers at once when it is us).</summary>
        public void RequestPickup()
        {
            if (IsServer) ServerPickup(NetworkManager.LocalClientId);
            else PickupRpc();
        }

        [Rpc(SendTo.Server)]
        private void PickupRpc(RpcParams rpcParams = default) => ServerPickup(rpcParams.Receive.SenderClientId);

        private void ServerPickup(ulong who)
        {
            Carryable it = Item;
            bool ok = false, helper = false;
            if (it != null && !IsCarrier(who) && it.ServerMayCarry(who))
            {
                if (Riding)
                {
                    Vehicles.Buggy b = RideVehicle();
                    ServerEndRide(b != null ? b.PointVelocity(transform.position) : Vector3.zero); // lifted out of the bed
                }
                if (Lead.Value == Nobody)
                {
                    Lead.Value = who;
                    ServerGive(who, true);
                    ok = true;
                }
                else if (it.LiftTogether && Helper.Value == Nobody)
                {
                    Helper.Value = who;
                    ok = true;
                    helper = true;
                }
            }
            LastEvent = ok ? (helper ? "helper " : "granted ") + who : "denied " + who;
            if (ok) it.ServerOnPickedUp(who);
            if (who == NetworkManager.LocalClientId) Answer(ok, helper);
            else AnswerRpc(ok, helper, RpcTarget.Single(who, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void AnswerRpc(bool ok, bool helper, RpcParams rpcParams) => Answer(ok, helper);

        private void Answer(bool ok, bool helper)
        {
            PlayerRefs me = Core.GameManager.Instance != null ? Core.GameManager.Instance.Player : null;
            if (me != null) PlayerCarry.Of(me).Granted(Item, ok, helper);
        }

        // ---------- letting go ----------

        /// <summary>The local player let go (velocity = the throw, zero for a drop). The host takes it back from here.</summary>
        public void LocalRelease(Vector3 velocity, Vector3 angular)
        {
            if (!IsSpawned) return;
            bool owner = IsOwner;
            if (IsServer) ServerRelease(NetworkManager.LocalClientId, owner, transform.position, transform.rotation, velocity, angular, "");
            else ReleaseRpc(owner, transform.position, transform.rotation, velocity, angular, owner && Item != null ? Item.CapturePose() : "");
        }

        [Rpc(SendTo.Server)]
        private void ReleaseRpc(bool fromOwner, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular, string pose, RpcParams rpcParams = default) =>
            ServerRelease(rpcParams.Receive.SenderClientId, fromOwner, position, rotation, velocity, angular, pose);

        private void ServerRelease(ulong who, bool fromOwner, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular, string pose)
        {
            if (!IsCarrier(who)) return;
            // Either lifter letting go drops it: both are cleared.
            Lead.Value = Nobody;
            Helper.Value = Nobody;
            bool clientHad = OwnerClientId != NetworkManager.ServerClientId;
            if (!fromOwner)
            {
                // The helper's machine never ran the physics: keep the motion the owner gave it.
                Rigidbody root = Item != null ? Item.Root : null;
                velocity = clientHad ? estimatedVelocity : root != null ? root.linearVelocity : Vector3.zero;
                angular = !clientHad && root != null ? root.angularVelocity : Vector3.zero;
            }
            if (fromOwner && clientHad && !string.IsNullOrEmpty(pose)) Item?.ApplyPose(pose); // the limbs as the carrier's machine had them
            ServerTakeBack(velocity, fromOwner && clientHad, position, rotation, angular);
            LastEvent = "released " + who;
            Item?.ServerOnReleased(who);
        }

        /// <summary>A crewmate just let go of it at the table, the buggy or the chute: the host puts it there.</summary>
        [Rpc(SendTo.Server)]
        public void PlaceRpc(byte where)
        {
            if (Item is Carcass c) PlayerCarry.ServerPlace(c, (CarryPlace)where);
        }

        /// <summary>Host: torn out of the carriers' hands, whoever they are.</summary>
        public void ServerTear()
        {
            if (!IsServer || !AnyCarrier) return;
            ServerRelease(Lead.Value != Nobody ? Lead.Value : Helper.Value, false, transform.position, transform.rotation, estimatedVelocity, Vector3.zero, "");
        }

        // ---------- the host moving ownership ----------

        /// <summary>Host: hand the physics to a client (or keep it, for the host). Riders go along.</summary>
        public void ServerGive(ulong who, bool withRiders)
        {
            if (!IsServer) return;
            if (OwnerClientId != who)
            {
                if (who != NetworkManager.ServerClientId) ServerSendPose(); // their copy's limbs match ours before it starts simulating
                NetworkObject.ChangeOwnership(who);
                bool mine = who == NetworkManager.LocalClientId;
                applied = true;
                appliedAuthority = mine;
                Item?.SetPhysicsAuthority(mine);
            }
            if (withRiders && Item != null)
                foreach (NetCarryable rider in Item.ServerRiders())
                    if (rider != null && rider != this && !rider.AnyCarrier) rider.ServerGive(who, false);
        }

        /// <summary>Host: take the physics back from a client. With a pose (a release) it is put there first; the velocity is applied.</summary>
        public void ServerTakeBack(Vector3? velocity, bool usePose = false, Vector3 position = default, Quaternion rotation = default, Vector3 angular = default)
        {
            if (!IsServer) return;
            bool wasClient = OwnerClientId != NetworkManager.ServerClientId;
            Vector3 v = velocity ?? estimatedVelocity;
            if (wasClient) NetworkObject.ChangeOwnership(NetworkManager.ServerClientId);
            Carryable it = Item;
            if (it == null) return;
            applied = true;
            appliedAuthority = true;
            if (wasClient || it.Root == null || it.Root.isKinematic) it.SetPhysicsAuthority(true);
            if (usePose) MoveTo(it, position, rotation);
            if (it.Root != null && !it.Root.isKinematic)
            {
                it.Root.linearVelocity = v;
                it.Root.angularVelocity = angular;
            }
            if (wasClient)
            {
                LastEvent = "took back";
                foreach (NetCarryable rider in it.ServerRiders())
                    if (rider != null && rider != this && !rider.AnyCarrier) rider.ServerTakeBack(null);
            }
            estimatedVelocity = Vector3.zero;
        }

        /// <summary>Moves the whole object (root and every limb) so the root lands on the given pose.</summary>
        private static void MoveTo(Carryable it, Vector3 position, Quaternion rotation)
        {
            Transform t = it.transform;
            if ((t.position - position).sqrMagnitude < 1e-6f && Quaternion.Angle(t.rotation, rotation) < 0.1f) return;
            Quaternion delta = rotation * Quaternion.Inverse(t.rotation);
            Vector3 pivot = t.position;
            foreach (Rigidbody rb in it.GetComponentsInChildren<Rigidbody>())
            {
                if (rb == null || rb.transform == t) continue;
                rb.position = position + delta * (rb.position - pivot);
                rb.rotation = delta * rb.rotation;
            }
            t.SetPositionAndRotation(position, rotation);
            if (it.Root != null) { it.Root.position = position; it.Root.rotation = rotation; }
            Physics.SyncTransforms();
        }
    }
}
