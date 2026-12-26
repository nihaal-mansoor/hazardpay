using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.Vehicles;
using HazardPay.World;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// The company buggy in co-op (BUILD-PLAN S2), following the S1 ownership pattern (see NetCarryable).
    /// <list type="bullet">
    /// <item>The host builds the buggy on this network object and spawns it; every other machine builds the same one when it arrives.</item>
    /// <item>Seats are claimed through the host (<see cref="RequestSeat"/>). The driver's machine owns the object: it runs the physics,
    /// so steering is instant; everyone else's copy is kinematic and follows the owner-authoritative network transform. Getting out
    /// hands the physics back to the host with the buggy's pose and speed.</item>
    /// <item>Fuel, damage, the engine, the tow hook and the bed cargo are the host's. The driver's machine reports throttle and steering
    /// (for the fuel books and the wheels others see), collisions (rams, hard landings) and a rope that should snap.</item>
    /// <item>Bodies in the bed stay host-simulated; while a crewmate drives they ride fixed in the bed (<see cref="NetCarryable.ServerBeginRide"/>),
    /// so they can't jitter or slide on a copy that is only following the network.</item>
    /// <item>The towed body (or sled) goes to the driver's machine, like a sled's riders go to its puller, so the rope pulls smoothly.</item>
    /// </list>
    /// </summary>
    public class NetBuggy : NetworkBehaviour
    {
        public const ulong Nobody = ulong.MaxValue;
        public const int SeatCount = 5;

        private static NetworkVariable<T> Owned<T>(T value) =>
            new NetworkVariable<T>(value, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Host-written: who sits in each seat (0 = driver ... 4 = the bed), the tank, the body, the engine, the towed object.
        public readonly NetworkVariable<ulong> Seat0 = new NetworkVariable<ulong>(Nobody);
        public readonly NetworkVariable<ulong> Seat1 = new NetworkVariable<ulong>(Nobody);
        public readonly NetworkVariable<ulong> Seat2 = new NetworkVariable<ulong>(Nobody);
        public readonly NetworkVariable<ulong> Seat3 = new NetworkVariable<ulong>(Nobody);
        public readonly NetworkVariable<ulong> Seat4 = new NetworkVariable<ulong>(Nobody);
        public readonly NetworkVariable<float> Fuel = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<float> Health = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<bool> EngineOn = new NetworkVariable<bool>();
        public readonly NetworkVariable<ulong> Towed = new NetworkVariable<ulong>(Nobody);

        // Owner-written (the driver's machine): what the driver does, for the host's books and the wheels everyone sees.
        public readonly NetworkVariable<float> Throttle = Owned(0f);
        public readonly NetworkVariable<float> SteerAngle = Owned(0f);

        /// <summary>Tests: false leaves bed cargo to plain physics on a client-driven buggy (to measure the jitter it would have).</summary>
        public static bool SoftCargo = true;

        /// <summary>The host's last decision, for tests ("seat 1 -> 3", "driver 3", "took back"...).</summary>
        public string LastEvent { get; private set; } = "";

        public static NetBuggy Instance { get; private set; }

        private Buggy buggy;
        private bool applied, appliedAuthority;
        private bool seatPending;
        private float seatPendingSince;
        private Vector3 handVelocity, handAngular;
        private bool handPending;
        private float nextCargo, nextPublish;
        private ulong pendingHook = Nobody, pendingHookFrom;
        private float pendingHookUntil;
        private bool snapSent;
        private ulong towedSeen = Nobody;

        public Buggy Buggy
        {
            get
            {
                if (buggy == null) buggy = GetComponent<Buggy>();
                return buggy;
            }
        }

        /// <summary>The local player asked for a seat and the host hasn't answered yet.</summary>
        public bool SeatPending => seatPending && Time.time - seatPendingSince < 3f;

        private NetworkVariable<ulong> SeatVar(int i)
        {
            switch (i)
            {
                case 0: return Seat0;
                case 1: return Seat1;
                case 2: return Seat2;
                case 3: return Seat3;
                default: return Seat4;
            }
        }

        /// <summary>Who holds a seat (client id), or <see cref="Nobody"/>.</summary>
        public ulong SeatHolder(int index) => index >= 0 && index < SeatCount && IsSpawned ? SeatVar(index).Value : Nobody;

        /// <summary>The seat a client sits in, or -1.</summary>
        public int SeatOf(ulong clientId)
        {
            for (int i = 0; i < SeatCount; i++) if (SeatVar(i).Value == clientId) return i;
            return -1;
        }

        private void Awake()
        {
            var nt = GetComponent<NetworkTransform>();
            if (nt != null)
            {
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner; // whoever drives moves it
                nt.SyncRotAngleX = nt.SyncRotAngleY = nt.SyncRotAngleZ = true;
            }
            var obj = GetComponent<NetworkObject>();
            if (obj != null) obj.DontDestroyWithOwner = true; // a driver who disconnects must not take the buggy with them
        }

        /// <summary>Host: the buggy is built on this object; publish its state and spawn it for the crew.</summary>
        public void ServerSpawn()
        {
            NetworkObject.Spawn();
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (Buggy == null) gameObject.AddComponent<Buggy>(); // a crewmate builds the same buggy as it arrives
            applied = true;
            appliedAuthority = IsOwner;
            Buggy.SetPhysicsAuthority(IsOwner);
            if (IsServer) Publish(true);
            else Buggy.MirrorState(Fuel.Value, Health.Value);
            Towed.OnValueChanged += (was, now) => { if (!IsServer) MirrorTow(now); };
            if (!IsServer && Towed.Value != Nobody) MirrorTow(Towed.Value);
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            Buggy?.ExitLocalSeat(false); // the player must not go down with the seat they are parented to
            if (Buggy != null && Buggy.Tow != null) Buggy.Tow.ReleaseLocal();
        }

        private void Update()
        {
            if (!IsSpawned || Buggy == null) return;
            bool authority = IsOwner;
            if (!applied || authority != appliedAuthority)
            {
                applied = true;
                appliedAuthority = authority;
                Buggy.SetPhysicsAuthority(authority);
                if (authority && handPending) Buggy.SetMotion(handVelocity, handAngular);
                handPending = false;
                snapSent = false;
            }
            if (IsOwner)
            {
                Set(Throttle, Mathf.Round(Buggy.Throttle * 20f) / 20f);
                Set(SteerAngle, Mathf.Round(Buggy.SteerAngle));
            }
            if (IsServer) ServerTick();
            else Buggy.MirrorState(Fuel.Value, Health.Value);
            if (!IsServer)
            {
                LooseContacts(IsOwner);
                if (IsOwner) ShoveTick();
                // Joined while something was towed: the body may arrive after the buggy.
                if (Towed.Value != Nobody && Buggy.Tow.Towed == null && Time.time >= nextTowRetry) { nextTowRetry = Time.time + 0.5f; MirrorTow(Towed.Value); }
            }
        }

        private float nextTowRetry;

        // ---------- loose bodies on the ground (the driver's machine) ----------

        private readonly System.Collections.Generic.Dictionary<Carryable, Collider[]> passThrough = new System.Collections.Generic.Dictionary<Carryable, Collider[]>();
        private float nextContacts;

        /// <summary>
        /// A crewmate drives: bodies (and the sled) the host simulates are kinematic copies here, and would stop the buggy like a wall.
        /// The driver's buggy passes through them; on the host the buggy's copy shoves the real ones aside, and that comes back over
        /// the network. Bodies riding in the bed are handled by NetCarryable; anything this machine owns (a towed body) collides normally.
        /// </summary>
        private void LooseContacts(bool driving)
        {
            if (driving && Time.time < nextContacts) return;
            nextContacts = Time.time + 0.25f;
            if (!driving && passThrough.Count == 0) return;
            Collider[] own = null;
            var gone = new System.Collections.Generic.List<Carryable>();
            foreach (var kv in passThrough)
            {
                Carryable c = kv.Key;
                bool keep = driving && c != null && c.Networked && !c.Net.IsOwner && !c.Net.Riding;
                if (keep) continue;
                gone.Add(c);
                if (c == null || (c.Networked && c.Net.Riding)) continue; // NetCarryable has its own say while it rides
                if (own == null) own = BuggyColliders();
                Ignore(kv.Value, own, false);
            }
            foreach (Carryable c in gone) passThrough.Remove(c);
            if (!driving) return;
            foreach (Carryable c in Carryable.Everything)
            {
                if (c == null || passThrough.ContainsKey(c) || !c.Networked || c.Net.IsOwner || c.Net.Riding) continue;
                if ((c.transform.position - transform.position).sqrMagnitude > 60f * 60f) continue;
                if (own == null) own = BuggyColliders();
                Collider[] theirs = c.GetComponentsInChildren<Collider>();
                Ignore(theirs, own, true);
                passThrough[c] = theirs;
            }
        }

        private Collider[] BuggyColliders()
        {
            var list = new System.Collections.Generic.List<Collider>();
            foreach (Collider c in GetComponentsInChildren<Collider>()) if (c != null && c.attachedRigidbody == Buggy.Body) list.Add(c);
            return list.ToArray();
        }

        private static void Ignore(Collider[] a, Collider[] b, bool on)
        {
            foreach (Collider x in a) if (x != null) foreach (Collider y in b) if (y != null) Physics.IgnoreCollision(x, y, on);
        }

        /// <summary>Tests: loose bodies the driver's buggy currently passes through.</summary>
        public int PassThroughCount => passThrough.Count;

        private readonly System.Collections.Generic.Dictionary<Carryable, float> shovedAt = new System.Collections.Generic.Dictionary<Carryable, float>();

        /// <summary>The driver's machine: a body the buggy passes through gets shoved aside by the host (once per 0.4 s while inside).</summary>
        private void ShoveTick()
        {
            if (passThrough.Count == 0) return;
            Transform t = transform;
            foreach (var kv in passThrough)
            {
                Carryable c = kv.Key;
                if (c == null || c.Root == null || !c.Networked) continue;
                Vector3 local = t.InverseTransformPoint(c.Root.worldCenterOfMass);
                if (Mathf.Abs(local.x) > 1.35f || Mathf.Abs(local.z) > 3.1f || local.y < -0.8f || local.y > 1.9f) continue;
                if (Buggy.Bed.Holds(c.Root.worldCenterOfMass)) continue; // cargo, not something in the way
                if (shovedAt.TryGetValue(c, out float last) && Time.time - last < 0.4f) continue;
                Vector3 v = Buggy.PointVelocity(c.Root.worldCenterOfMass);
                if (v.magnitude < 1f) continue;
                shovedAt[c] = Time.time;
                ShoveRpc(c.Net.NetworkObjectId, v, Vector3.ProjectOnPlane(c.Root.worldCenterOfMass - t.position, t.up));
            }
        }

        /// <summary>Host: a crewmate's buggy ran into a body lying about: it is knocked along and aside.</summary>
        [Rpc(SendTo.Server)]
        private void ShoveRpc(ulong objectId, Vector3 velocity, Vector3 fromCentre)
        {
            NetCarryable n = Find(objectId);
            Carryable it = n != null ? n.Item : null;
            if (it == null || it.Root == null || it.Root.isKinematic || n.AnyCarrier || n.Riding || !n.IsOwner) return;
            Vector3 aside = Vector3.ProjectOnPlane(fromCentre, Vector3.up);
            aside = aside.sqrMagnitude > 0.01f ? aside.normalized : Vector3.zero;
            float speed = velocity.magnitude;
            // Light bodies fly, heavy ones are pushed (the buggy is 1400 kg).
            float share = Mathf.Clamp01(1400f / (1400f + it.Mass));
            Vector3 push = velocity * share + aside * speed * 0.35f * share + Vector3.up * Mathf.Min(2.5f, speed * 0.2f) * share;
            LetSlip(it);
            foreach (Rigidbody rb in it.GetComponentsInChildren<Rigidbody>()) if (rb != null && !rb.isKinematic) rb.linearVelocity = push;
            Shoves++;
            LastEvent = "shoved " + objectId;
        }

        private const float SlipSeconds = 1f;
        private readonly System.Collections.Generic.Dictionary<Carryable, (float until, Collider[] parts)> slipping = new System.Collections.Generic.Dictionary<Carryable, (float, Collider[])>();

        /// <summary>
        /// Host: the buggy's copy here is moved by the network and can't pass its speed on: it would only sit on the body and pin it.
        /// A body that was just shoved goes through it for a moment, as it does on the driver's machine.
        /// </summary>
        private void LetSlip(Carryable it)
        {
            if (!slipping.TryGetValue(it, out var slip))
            {
                slip.parts = it.GetComponentsInChildren<Collider>();
                Ignore(slip.parts, BuggyColliders(), true);
            }
            slipping[it] = (Time.time + SlipSeconds, slip.parts);
        }

        private void SlipTick()
        {
            if (slipping.Count == 0) return;
            foreach (Carryable it in new System.Collections.Generic.List<Carryable>(slipping.Keys))
            {
                if (it != null && Time.time < slipping[it].until) continue;
                // (a body that has since been put in the bed is NetCarryable's to restore)
                if (it != null && !it.Net.Riding) Ignore(slipping[it].parts, BuggyColliders(), false);
                slipping.Remove(it);
            }
        }

        /// <summary>Tests: bodies knocked aside by a crewmate's buggy (host).</summary>
        public int Shoves { get; private set; }

        private static void Set<T>(NetworkVariable<T> v, T value)
        {
            if (!System.Collections.Generic.EqualityComparer<T>.Default.Equals(v.Value, value)) v.Value = value;
        }

        // ---------- host ----------

        private void Publish(bool force)
        {
            if (!force && Time.unscaledTime < nextPublish) return;
            nextPublish = Time.unscaledTime + 0.1f;
            Set(Fuel, Mathf.Round(Buggy.Fuel * 2000f) / 2000f);
            Set(Health, Mathf.Round(Buggy.Health * 2000f) / 2000f);
            Set(EngineOn, Buggy.EngineRunning);
        }

        private void ServerTick()
        {
            Publish(false);
            SlipTick();

            // Seats of crewmates who left the session are free again; a driver who left hands the physics back.
            var connected = NetworkManager.ConnectedClientsIds;
            for (int i = 0; i < SeatCount; i++)
            {
                ulong who = SeatVar(i).Value;
                if (who != Nobody && !connected.Contains(who)) { SeatVar(i).Value = Nobody; LastEvent = $"seat {i} freed (left)"; }
            }
            if (Seat0.Value == Nobody && OwnerClientId != NetworkManager.ServerClientId) TakeBack(false, default, default, Buggy.Velocity, Vector3.zero);

            ServerTow();
            if (Time.time >= nextCargo)
            {
                nextCargo = Time.time + 0.2f;
                ServerCargo();
            }
        }

        // ---------- seats ----------

        /// <summary>The local player wants a seat (index into Buggy.Seats).</summary>
        public void RequestSeat(int index)
        {
            seatPending = true;
            seatPendingSince = Time.time;
            if (IsServer) ServerSeat(NetworkManager.LocalClientId, index);
            else SeatRpc(index);
        }

        [Rpc(SendTo.Server)]
        private void SeatRpc(int index, RpcParams rpcParams = default) => ServerSeat(rpcParams.Receive.SenderClientId, index);

        private void ServerSeat(ulong who, int index)
        {
            bool ok = index >= 0 && index < SeatCount && index < Buggy.Seats.Count && SeatVar(index).Value == Nobody && SeatOf(who) < 0 && !Buggy.Winching;
            if (ok && who == NetworkManager.ServerClientId && Buggy.Seats[index].Occupant != null) ok = false;
            NetPlayer player = NetPlayer.For(who);
            if (ok && player != null && !player.IsAlive.Value) ok = false;
            Vector3 v = Buggy.Velocity, w = Buggy.AngularVelocity;
            if (ok)
            {
                SeatVar(index).Value = who;
                LastEvent = $"seat {index} -> {who}";
                if (Buggy.Seats[index].Driver) GiveTo(who);
            }
            else LastEvent = $"seat {index} refused {who}";
            if (who == NetworkManager.LocalClientId) Answer(ok, index, v, w);
            else AnswerRpc(ok, index, v, w, RpcTarget.Single(who, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void AnswerRpc(bool ok, int index, Vector3 velocity, Vector3 angular, RpcParams rpcParams) => Answer(ok, index, velocity, angular);

        private void Answer(bool ok, int index, Vector3 velocity, Vector3 angular)
        {
            seatPending = false;
            PlayerRefs me = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (!ok || me == null || index < 0 || index >= Buggy.Seats.Count)
            {
                if (!ok) Hud.Toast("Someone took that seat.", 2f);
                return;
            }
            Buggy.Seat seat = Buggy.Seats[index];
            if (seat.Driver && !IsServer)
            {
                // The physics comes to us with the ownership: carry on at the speed the host had.
                handVelocity = velocity;
                handAngular = angular;
                handPending = true;
                if (IsOwner) { Buggy.SetPhysicsAuthority(true); Buggy.SetMotion(velocity, angular); handPending = false; appliedAuthority = true; }
            }
            Granting = true; // the seat variable may arrive a moment after this answer
            bool sat;
            try { sat = Buggy.Board(me, seat); }
            finally { Granting = false; }
            if (!sat) LocalLeft(index, false, transform.position, transform.rotation, Vector3.zero, Vector3.zero); // couldn't sit after all
        }

        /// <summary>True while the host's yes is being acted on (Buggy.Board skips its own seat check).</summary>
        public bool Granting { get; private set; }

        /// <summary>The local player got out of a seat (the driver's machine sends where the buggy is and how it moves).</summary>
        public void LocalLeft(int index, bool fromOwner, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular)
        {
            if (!IsSpawned) return;
            if (IsServer) ServerLeave(NetworkManager.LocalClientId, index, false, position, rotation, velocity, angular);
            else LeaveRpc(index, fromOwner, position, rotation, velocity, angular);
        }

        [Rpc(SendTo.Server)]
        private void LeaveRpc(int index, bool fromOwner, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular, RpcParams rpcParams = default) =>
            ServerLeave(rpcParams.Receive.SenderClientId, index, fromOwner, position, rotation, velocity, angular);

        private void ServerLeave(ulong who, int index, bool fromOwner, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular)
        {
            if (index < 0 || index >= SeatCount || SeatVar(index).Value != who) return;
            SeatVar(index).Value = Nobody;
            LastEvent = $"seat {index} left by {who}";
            if (index < Buggy.Seats.Count && Buggy.Seats[index].Driver && OwnerClientId == who && who != NetworkManager.ServerClientId)
                TakeBack(fromOwner, position, rotation, velocity, angular);
        }

        /// <summary>Host: the driver's machine runs the physics from now on (riders in the bed are fixed in place first).</summary>
        private void GiveTo(ulong who)
        {
            if (who == NetworkManager.ServerClientId) { if (OwnerClientId != who) TakeBack(false, default, default, Buggy.Velocity, Vector3.zero); return; }
            if (OwnerClientId == who) return;
            NetworkObject.ChangeOwnership(who);
            applied = true;
            appliedAuthority = false;
            Buggy.SetPhysicsAuthority(false);
            LastEvent = "driver " + who;
            nextCargo = 0f;
            ServerCargo(); // the bed's bodies ride fixed while a crewmate drives
        }

        /// <summary>Host: the physics comes home (the driver got out, or left the session).</summary>
        private void TakeBack(bool usePose, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular)
        {
            if (OwnerClientId != NetworkManager.ServerClientId) NetworkObject.ChangeOwnership(NetworkManager.ServerClientId);
            applied = true;
            appliedAuthority = true;
            Buggy.SetPhysicsAuthority(true);
            if (usePose) Buggy.PlaceAt(position, rotation);
            Buggy.SetMotion(velocity, angular);
            LastEvent = "took back";
            ServerCargo(); // the bodies in the bed go back to plain physics
            Carryable towed = Buggy.Tow.Towed;
            if (towed != null && towed.Networked && !towed.Net.AnyCarrier && towed.Net.OwnerClientId != NetworkManager.ServerClientId) towed.Net.ServerTakeBack(null);
        }

        // ---------- cargo in the bed ----------

        /// <summary>
        /// Host: while a crewmate drives, anything lying in the bed (a body, a lure, a jerry can, the sled) rides fixed in it (kinematic on every machine, placed in the buggy's
        /// frame each frame), so nobody sees it jitter or slide on a copy that only follows the network. When the host has the physics
        /// again (no driver, or the host drives), or the buggy tips over, the bodies are plain physics again.
        /// </summary>
        private void ServerCargo()
        {
            bool clientDriven = OwnerClientId != NetworkManager.ServerClientId && SoftCargo;
            bool upright = Buggy.Tilt < 50f;
            ulong me = NetworkObjectId;
            foreach (Carryable c in Carryable.Everything)
            {
                if (c == null || !c.Networked || c.Root == null) continue;
                NetCarryable n = c.Net;
                bool towed = Buggy.Tow.Towed == c;
                if (n.RideOn.Value == me)
                {
                    if (!n.Strapped.Value && (!clientDriven || !upright || n.AnyCarrier || towed))
                    {
                        RideEnds++;
                        LastRideEnd = !clientDriven ? "host has the physics" : !upright ? $"tilt {Buggy.Tilt:0}" : n.AnyCarrier ? "picked up" : "towed";
                        n.ServerEndRide(Buggy.PointVelocity(c.Root.worldCenterOfMass));
                    }
                    continue;
                }
                if (!clientDriven || !upright || n.Riding || n.AnyCarrier || towed || (c is Carcass body && body.CutBy != NetCarryable.Nobody)) continue;
                if (n.OwnerClientId != NetworkManager.ServerClientId) continue;
                if (!Buggy.Bed.Holds(c.Root.worldCenterOfMass)) continue;
                if (!c.Root.isKinematic && (c.Root.linearVelocity - Buggy.Velocity).magnitude > 3f) continue; // flying through, not lying in it
                n.ServerBeginRide(NetworkObject);
            }
        }

        /// <summary>Tests: rides this buggy ended (host), and why the last one did.</summary>
        public int RideEnds { get; private set; }
        public string LastRideEnd { get; private set; } = "-";

        /// <summary>The bodies riding fixed in this buggy's bed right now (any machine).</summary>
        public int RidingCount()
        {
            int n = 0;
            foreach (Carryable c in Carryable.Everything) if (c != null && c.Networked && c.Net.RideOn.Value == NetworkObjectId) n++;
            return n;
        }

        // ---------- the tow hook ----------

        private void ServerTow()
        {
            BuggyTow tow = Buggy.Tow;
            if (pendingHook != Nobody)
            {
                // The release of the body and the hook request travel separately; wait for the release.
                NetCarryable n = Find(pendingHook);
                Carryable item = n != null ? n.Item : null;
                if (item == null || Time.time > pendingHookUntil) { Tell(pendingHookFrom, "Couldn't hook it up."); pendingHook = Nobody; }
                else if (!item.IsCarried && tow.Towed == null && tow.Attach(item))
                {
                    LastEvent = "hooked " + pendingHook;
                    Tell(pendingHookFrom, "Hooked up.");
                    pendingHook = Nobody;
                }
            }

            Carryable towed = tow.Towed;
            ulong id = towed != null && towed.Networked ? towed.Net.NetworkObjectId : Nobody;
            if (id != towedSeen)
            {
                // Let go of: a body the driver's machine was pulling comes home (unless someone holds it).
                NetCarryable was = towedSeen != Nobody ? Find(towedSeen) : null;
                if (was != null && !was.AnyCarrier && was.OwnerClientId != NetworkManager.ServerClientId) was.ServerTakeBack(null);
                towedSeen = id;
                Towed.Value = id;
                snapSent = false;
            }

            // The towed body goes to whoever runs the buggy's physics (and its riders with it, for a sled).
            if (towed != null && towed.Networked && !towed.Net.AnyCarrier && towed.Net.OwnerClientId != OwnerClientId)
            {
                if (OwnerClientId == NetworkManager.ServerClientId) towed.Net.ServerTakeBack(null);
                else towed.Net.ServerGive(OwnerClientId, true);
            }
        }

        /// <summary>Crewmates: the host hooked something up, or let it go.</summary>
        private void MirrorTow(ulong id)
        {
            BuggyTow tow = Buggy.Tow;
            if (id == Nobody) { tow.ReleaseLocal(); return; }
            NetCarryable n = Find(id);
            if (n != null && n.Item != null) tow.AttachLocal(n.Item);
        }

        /// <summary>A crewmate hooks up the body they just let go of.</summary>
        public void RequestHook(ulong objectId)
        {
            if (IsServer) ServerHook(NetworkManager.LocalClientId, objectId);
            else HookRpc(objectId);
        }

        [Rpc(SendTo.Server)]
        private void HookRpc(ulong objectId, RpcParams rpcParams = default) => ServerHook(rpcParams.Receive.SenderClientId, objectId);

        private void ServerHook(ulong who, ulong objectId)
        {
            if (Buggy.Tow.Towed != null) { Tell(who, "The hook is already in use."); return; }
            pendingHook = objectId;
            pendingHookFrom = who;
            pendingHookUntil = Time.time + 1.5f;
            ServerTow();
        }

        public void RequestUnhook()
        {
            if (IsServer) Buggy.Tow.Release("released");
            else UnhookRpc();
        }

        [Rpc(SendTo.Server)]
        private void UnhookRpc(RpcParams rpcParams = default)
        {
            if (Buggy.Tow.Towed == null) return;
            Buggy.Tow.Release("released");
            Tell(rpcParams.Receive.SenderClientId, "Unhooked.");
        }

        /// <summary>The driver's machine saw the rope go (too fast, or caught): the host lets go for everyone.</summary>
        public void RequestSnap(string reason, string toast)
        {
            if (snapSent) return;
            snapSent = true;
            if (IsServer) Buggy.Tow.Release(reason, toast);
            else SnapRpc(reason, toast);
        }

        [Rpc(SendTo.Server)]
        private void SnapRpc(string reason, string toast) => Buggy.Tow.Release(reason, toast);

        // ---------- fuel, damage, rams, the winch ----------

        public void RequestFuel(float amount) => FuelRpc(amount);

        [Rpc(SendTo.Server)]
        private void FuelRpc(float amount) => Buggy.AddFuel(amount);

        public void RequestRepair(float amount) => RepairRpc(amount);

        [Rpc(SendTo.Server)]
        private void RepairRpc(float amount) => Buggy.Repair(amount);

        public void RequestDamage(float amount) => DamageRpc(amount);

        [Rpc(SendTo.Server)]
        private void DamageRpc(float amount) => Buggy.Damage(amount);

        public void RequestRam(ulong creatureId, float rel, Vector3 point, Vector3 push) => RamRpc(creatureId, rel, point, push);

        [Rpc(SendTo.Server)]
        private void RamRpc(ulong creatureId, float rel, Vector3 point, Vector3 push)
        {
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(creatureId, out NetworkObject obj) || obj == null) return;
            Buggy.ServerRam(obj.GetComponent<Creature>(), rel, point, push);
        }

        // The Winch upgrade: a crewmate asks, the host pulls, everyone sees the rope.
        public void RequestHaul(ulong carcassId) => HaulRpc(carcassId);

        [Rpc(SendTo.Server)]
        private void HaulRpc(ulong carcassId, RpcParams rpcParams = default)
        {
            NetCarryable n = Find(carcassId);
            if (n == null || !(n.Item is Carcass body)) return;
            if (!Buggy.Winch.Begin(body, out string why)) Tell(rpcParams.Receive.SenderClientId, why);
        }

        public void WinchRope(Carcass body) => RopeRpc(body != null && body.Networked ? body.Net.NetworkObjectId : Nobody);

        [Rpc(SendTo.NotServer)]
        private void RopeRpc(ulong carcassId)
        {
            NetCarryable n = carcassId == Nobody ? null : Find(carcassId);
            Buggy.Winch.ShowRope(n != null ? n.Item as Carcass : null);
        }

        public void RequestWinch() => WinchRpc();

        [Rpc(SendTo.Server)]
        private void WinchRpc()
        {
            if (Buggy.HasAuthority) { if (Buggy.NeedsWinch) Buggy.StartWinch(); }
            else WinchOwnerRpc(); // a crewmate is still in the driver's seat: their machine has the physics
        }

        [Rpc(SendTo.Owner)]
        private void WinchOwnerRpc() { if (Buggy.HasAuthority && Buggy.NeedsWinch) Buggy.StartWinch(); }

        /// <summary>A crewmate holds E at the pump: the host fills the tank and charges the crew's credits.</summary>
        public void RequestPump(float seconds) => PumpRpc(seconds);

        [Rpc(SendTo.Server)]
        private void PumpRpc(float seconds, RpcParams rpcParams = default)
        {
            FuelPump pump = FuelPump.Instance;
            if (pump != null && !pump.ServerPump(seconds, out string message) && message != null) Tell(rpcParams.Receive.SenderClientId, message);
        }

        public void RequestPumpRepair() => PumpRepairRpc();

        [Rpc(SendTo.Server)]
        private void PumpRepairRpc(RpcParams rpcParams = default)
        {
            FuelPump pump = FuelPump.Instance;
            if (pump == null) return;
            pump.ServerTap(out string message);
            if (message != null) Tell(rpcParams.Receive.SenderClientId, message);
        }

        /// <summary>A line for whoever rides in the buggy (the host has shown it already if it is seated).</summary>
        [Rpc(SendTo.NotServer)]
        public void RidersToastRpc(string text, float seconds)
        {
            if (Buggy.LocalBuggy == Buggy) Hud.Toast(text, seconds);
        }

        // ---------- helpers ----------

        private NetCarryable Find(ulong objectId) =>
            NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(objectId, out NetworkObject obj) && obj != null ? obj.GetComponent<NetCarryable>() : null;

        private void Tell(ulong who, string text)
        {
            if (who == NetworkManager.LocalClientId) { Hud.Toast(text, 2.5f); return; }
            NetGame g = NetGame.Instance;
            if (g != null) g.TellRpc(text, 2.5f, g.RpcTarget.Single(who, RpcTargetUse.Temp));
        }
    }
}
