using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The hand sled (store item, 20 credits; BUILD-PLAN N2): before the buggy, a crew can move two small bodies at once.
    /// A 25 kg Rigidbody on low-friction runners, a 1.6 x 0.8 m deck with 0.25 m rails (the rear lip is lower, to slide a body on),
    /// and a cargo sensor like the buggy's bed. Hold E on it to pull: both hands are on the handle (no weapon), it follows on a 1.2 m
    /// rope, you walk at 0.8 of your speed (0.65 when it carries a load). Tap E or G lets go.
    /// On slopes above 25 degrees a loaded sled slides back when released, and bodies can tip off.
    /// One per crew: it rides the ship out if it is in the hold or on the parking pad at launch, otherwise it is lost and must be bought again.
    /// Co-op (S1): a NetProp network object (host-spawned, built in code on every machine). Whoever pulls it owns its physics,
    /// and the bodies lying on its deck go with it (<see cref="ServerRiders"/>), so they ride smoothly on the puller's machine.
    /// The host decides buying, landing and losing it.
    /// </summary>
    public class Sled : Carryable
    {
        public const float RopeLength = 1.2f;
        public const float EmptySpeed = 0.8f, LoadedSpeed = 0.65f;
        public const float DeckLength = 1.6f, DeckWidth = 0.8f, RailHeight = 0.25f, SledMass = 25f;
        /// <summary>Load above this many kilograms counts as loaded (slower, slides on slopes).</summary>
        public const float LoadedKg = 5f;
        private static readonly Vector3 HandleLocal = new Vector3(0f, 0.45f, 0.98f);
        /// <summary>Where the pull acts: at the runners, not at the handle. Pulled 0.45 m up, a hard start tips the sled onto its nose,
        /// and the nose then digs into every crease of the ground.</summary>
        private static readonly Vector3 TowLocal = new Vector3(0f, 0.1f, 0.98f);

        // ---------- the run's one sled ----------

        public static Sled Instance { get; private set; }
        /// <summary>The crew owns a sled (bought, and it has not been lost). It appears beside the ramp at each landing.</summary>
        public static bool Owned { get; private set; }

        public static void ResetRun()
        {
            Owned = false;
            Despawn();
        }

        /// <summary>Crewmates: the host's word on whether the crew owns one (for the store).</summary>
        public static void MirrorOwned(bool owned) => Owned = owned;

        /// <summary>Bought at Requisitions: it appears beside the ramp (at the next landing if the ship is in orbit).</summary>
        public static void Buy(GameManager gm)
        {
            Owned = true;
            if (gm != null && gm.State == RunState.Landed) SpawnBesideRamp(gm);
        }

        /// <summary>Landing: a sled that rode up with the ship waits beside the ramp.</summary>
        public static void OnLand(GameManager gm)
        {
            if (Owned && Instance == null) SpawnBesideRamp(gm);
        }

        /// <summary>Launch: a sled in the hold or on the parking pad rides along; one left outside is lost.</summary>
        public static void OnLaunch(GameManager gm)
        {
            Sled s = Instance;
            if (s == null || Networking.Net.IsClientOnly) return; // the host decides (and removes it for everyone)
            Vector3 p = s.transform.position;
            bool aboard = (gm != null && gm.Ship != null && gm.Ship.Contains(p)) || BuggyPad.Contains(p);
            if (!aboard)
            {
                Owned = false;
                const string lost = "The hand sled was left behind. Requisitions has one in stock.";
                Hud.Toast(lost, 4f);
                if (Networking.Net.IsOnline) Networking.NetGame.Instance?.AnnounceRpc(lost, 4f);
            }
            Despawn();
        }

        public static void Despawn()
        {
            if (Instance == null) return;
            foreach (PlayerRefs c in Instance.Carriers.ToArray()) if (c != null) PlayerCarry.Of(c).Drop();
            if (Networking.Net.IsClientOnly) return; // a network object: only the host removes it
            GameObject go = Instance.gameObject;
            Instance = null;
            if (Buggy.ManualStepping) DestroyImmediate(go); else Destroy(go);
        }

        /// <summary>Beside the cargo ramp, away from the buggy pad (first clear spot on flat ground).</summary>
        public static Sled SpawnBesideRamp(GameManager gm)
        {
            Despawn();
            Vector3 at = RampSpot(gm);
            return SpawnAt(at, gm != null && gm.Ship != null ? gm.Ship.transform.eulerAngles.y + 90f : 0f);
        }

        private static Vector3 RampSpot(GameManager gm)
        {
            Transform ship = gm != null && gm.Ship != null ? gm.Ship.transform : null;
            Vector3[] candidates = ship != null
                ? new[] { ship.TransformPoint(new Vector3(4.2f, 0f, -12.6f)), ship.TransformPoint(new Vector3(-4.2f, 0f, -12.6f)),
                          ship.TransformPoint(new Vector3(5.5f, 0f, -14.5f)), ship.TransformPoint(new Vector3(0f, 0f, -16f)) }
                : new[] { new Vector3(-4f, 0f, -37f) };
            foreach (Vector3 c in candidates)
            {
                Vector3 p = new Vector3(c.x, Land.Height(c.x, c.z) + 0.25f, c.z);
                if (!Physics.CheckBox(p + Vector3.up * 0.3f, new Vector3(1.0f, 0.3f, 0.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) return p;
            }
            Vector3 f = candidates[0];
            return new Vector3(f.x, Land.Height(f.x, f.z) + 0.25f, f.z);
        }

        // ---------- building ----------

        public static Sled SpawnAt(Vector3 position, float yaw)
        {
            WorldPalette palette = WorldPalette.Instance;
            bool networked = Networking.Net.IsOnline && Networking.Net.IsServer && palette != null && palette.netProp != null;
            GameObject go = networked ? Instantiate(palette.netProp) : new GameObject();
            go.name = "Sled";
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Sled sled = BuildOn(go);
            if (networked) go.GetComponent<Networking.NetProp>().ServerSpawn(Networking.NetProp.Kind.Sled);
            return sled;
        }

        /// <summary>Builds the sled on an object (the host's new one, or a crewmate's network copy as it arrives).</summary>
        public static Sled BuildOn(GameObject go)
        {
            go.name = "Sled";
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = SledMass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping = 0.4f;
            rb.angularDamping = 1.5f;
            rb.maxDepenetrationVelocity = 1.5f; // a terrain seam must nudge the sled, never fling it
            rb.maxAngularVelocity = 4f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.sleepThreshold = 0.005f; // a body creeping down a slope must not fall asleep
            rb.maxDepenetrationVelocity = 2f;

            var mat = new PhysicsMaterial("SledDeck") { dynamicFriction = 0.5f, staticFriction = 0.5f, frictionCombine = PhysicsMaterialCombine.Average, bounciness = 0f };
            var empty = new PhysicsMaterial("SledRunnersEmpty") { dynamicFriction = 0.9f, staticFriction = 0.9f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f };
            var loaded = new PhysicsMaterial("SledRunnersLoaded") { dynamicFriction = 0.25f, staticFriction = 0.25f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f };
            Color walnut = new Color(0.35f, 0.23f, 0.14f), mustard = new Color(0.78f, 0.59f, 0.18f);
            float hl = DeckLength * 0.5f, hw = DeckWidth * 0.5f;

            // Deck (one collider, 8 cm thick, its top at 0.20 m), two runners under it.
            Box(go, "Deck", new Vector3(0f, 0.16f, 0f), new Vector3(DeckWidth, 0.08f, DeckLength), walnut, mat);
            foreach (float s in new[] { -1f, 1f })
            {
                using (PropKit.Use(Surface.Painted)) PropKit.Block(go.transform, new Vector3(s * (hw - 0.07f), 0.06f, 0f), new Vector3(0.07f, 0.1f, DeckLength + 0.1f), mustard).name = "Runner";
                var cap = go.AddComponent<CapsuleCollider>(); // round, so a terrain seam can never catch an edge
                cap.direction = 2; cap.radius = 0.035f; cap.height = DeckLength + 0.1f; cap.center = new Vector3(s * (hw - 0.07f), 0.045f, 0f); cap.sharedMaterial = empty;
                Box(go, "SideRail", new Vector3(s * (hw - 0.02f), 0.2f + RailHeight * 0.5f, 0f), new Vector3(0.04f, RailHeight, DeckLength - 0.08f), mustard, mat);
            }
            Box(go, "FrontRail", new Vector3(0f, 0.2f + RailHeight * 0.5f, hl - 0.02f), new Vector3(DeckWidth - 0.08f, RailHeight, 0.04f), mustard, mat);
            Box(go, "RearLip", new Vector3(0f, 0.2f + 0.06f, -hl + 0.02f), new Vector3(DeckWidth - 0.08f, 0.12f, 0.04f), mustard, mat);

            // The pull handle: two posts and a bar at the front (visual; the rope hangs from its middle).
            using (PropKit.Use(Surface.Metal))
            {
                foreach (float s in new[] { -1f, 1f })
                    PropKit.Block(go.transform, new Vector3(s * 0.28f, 0.45f, hl + 0.05f), new Vector3(0.03f, 0.5f, 0.03f), PropKit.DarkSteel, new Vector3(-25f, 0f, 0f));
                PropKit.Block(go.transform, new Vector3(0f, 0.62f, hl + 0.16f), new Vector3(0.6f, 0.04f, 0.04f), PropKit.DarkSteel);
            }

            rb.centerOfMass = new Vector3(0f, 0.12f, 0f);
            var sled = go.AddComponent<Sled>();
            sled.Mass = SledMass;
            sled.Root = rb;
            foreach (Collider c in go.GetComponents<Collider>())
                if (c.sharedMaterial == empty) sled.runnerColliders.Add(c);
            sled.emptyRunners = empty;
            sled.loadedRunners = loaded;
            Instance = sled;

            PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player != null && player.Body != null)
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(c, player.Body, true);
            if (sled.Networked && !sled.HasAuthority) sled.SetPhysicsAuthority(false); // a crewmate's copy follows the network
            return sled;
        }

        private static void Box(GameObject root, string name, Vector3 centre, Vector3 size, Color colour, PhysicsMaterial mat)
        {
            using (PropKit.Use(Surface.Painted))
                PropKit.Block(root.transform, centre, size, colour).name = name;
            var box = root.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            box.sharedMaterial = mat;
        }

        // ---------- behaviour ----------

        private PhysicsMaterial emptyRunners, loadedRunners;
        private bool wasLoaded;
        private readonly List<Collider> runnerColliders = new List<Collider>();
        private readonly Collider[] buffer = new Collider[48];
        private readonly List<Rigidbody> cargo = new List<Rigidbody>();
        private float nextPoll;

        public IReadOnlyList<Rigidbody> Cargo => cargo;
        public float CargoMass { get; private set; }
        public bool Loaded => CargoMass > LoadedKg;

        public override string Label => "Hand sled";
        public override bool Towable => true;
        public override float HoldRadius => 1f;
        public override bool DragOnly => true;
        public override bool LiftTogether => false; // one puller on the rope
        public override float DragSpeedFactor => Loaded ? LoadedSpeed : EmptySpeed;

        // ---------- co-op (S1): the bodies on the deck go with the puller ----------

        /// <summary>The body lies on the deck (any machine; a generous box, as a body can overhang the rails).</summary>
        public bool OnDeck(Carryable body)
        {
            if (body == null || body == this || body.Root == null) return false;
            Vector3 p = transform.InverseTransformPoint(body.Root.worldCenterOfMass);
            return Mathf.Abs(p.x) < DeckWidth * 0.5f + 0.35f && Mathf.Abs(p.z) < DeckLength * 0.5f + 0.3f && p.y > -0.1f && p.y < 1.4f;
        }

        public override IEnumerable<Networking.NetCarryable> ServerRiders()
        {
            foreach (Carcass c in Carcass.All)
                if (c != null && !c.IsCarried && c.Networked && OnDeck(c)) yield return c.Net;
        }

        private float nextRiderCheck;

        /// <summary>Host: a body put on a sled someone else is pulling joins it on their machine; one that fell off comes home (NetCarryable).</summary>
        private void Update()
        {
            if (!Networked || !Networking.Net.IsServer || Time.time < nextRiderCheck) return;
            nextRiderCheck = Time.time + 0.25f;
            ulong owner = Net.OwnerClientId;
            if (owner == Unity.Netcode.NetworkManager.ServerClientId) return;
            foreach (Networking.NetCarryable rider in ServerRiders())
                if (rider.OwnerClientId != owner) rider.ServerGive(owner, false);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Instance == this) Instance = null;
            if (gripBody != null) Destroy(gripBody.gameObject);
        }

        private void FixedUpdate()
        {
            if (Time.time >= nextPoll) { nextPoll = Time.time + 0.25f; Poll(); }
        }

        /// <summary>Which loose bodies rest on the deck, and what they weigh.</summary>
        public void Poll()
        {
            cargo.Clear();
            CargoMass = 0f;
            Rigidbody self = Root;
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(new Vector3(0f, 0.33f, 0f)), new Vector3(DeckWidth * 0.5f - 0.02f, 0.2f, DeckLength * 0.5f - 0.02f),
                buffer, transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Rigidbody other = buffer[i].attachedRigidbody;
                if (other == null || other == self || other.isKinematic || cargo.Contains(other)) continue;
                if ((other.linearVelocity - self.GetPointVelocity(other.worldCenterOfMass)).magnitude > 2.5f) continue; // flying through, not resting
                // A limb belongs to its body: count the body's root once.
                Carryable owner = other.GetComponentInParent<Carryable>();
                Rigidbody counted = owner != null && owner.Root != null ? owner.Root : other;
                if (cargo.Contains(counted)) continue;
                cargo.Add(counted);
                CargoMass += counted.mass;
            }
            // Loaded: friction low enough that a slope over 25 degrees wins (tan 25 = 0.466). Empty: it stays where it is put.
            // (A material has to be handed to the colliders again for the physics engine to notice the change.)
            if (Loaded != wasLoaded && emptyRunners != null)
            {
                wasLoaded = Loaded;
                foreach (Collider c in runnerColliders) c.sharedMaterial = wasLoaded ? loadedRunners : emptyRunners;
                Root.WakeUp(); // a sleeping body would never notice the new friction
            }
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
            InteractionInfo info = base.Describe(player);
            info.Details = Loaded ? "Loaded" : "";
            info.Action = "Hold E: Pull";
            return info;
        }

        // ---------- the rope ----------

        private Rigidbody gripBody;
        private ConfigurableJoint rope;
        private LineRenderer line;

        private Vector3 HandleWorld => transform.TransformPoint(HandleLocal);
        private Vector3 TowWorld => transform.TransformPoint(TowLocal);

        /// <summary>The rope: a joint from the sled's runners to a kinematic grip that follows the puller (1.2 m limit, no bounce).
        /// The sled trails behind like a trailer, swings round on turns, and only the limit pulls it, so it never jerks.</summary>
        private void EnsureRope(PlayerRefs player)
        {
            if (rope != null) return;
            var g = new GameObject("SledGrip");
            g.hideFlags = HideFlags.DontSave;
            gripBody = g.AddComponent<Rigidbody>();
            gripBody.isKinematic = true;
            Vector3 h = TowWorld;
            g.transform.position = new Vector3(player.transform.position.x, h.y, player.transform.position.z);

            rope = gameObject.AddComponent<ConfigurableJoint>();
            rope.autoConfigureConnectedAnchor = false;
            rope.connectedBody = gripBody;
            rope.anchor = TowLocal;
            rope.connectedAnchor = Vector3.zero;
            rope.xMotion = rope.yMotion = rope.zMotion = ConfigurableJointMotion.Limited;
            rope.angularXMotion = rope.angularYMotion = rope.angularZMotion = ConfigurableJointMotion.Free;
            rope.linearLimit = new SoftJointLimit { limit = RopeLength, bounciness = 0f, contactDistance = 0.02f };
            rope.linearLimitSpring = new SoftJointLimitSpring { spring = 900f, damper = 120f }; // a stuck sled gets a bounded tug, never a fling
            rope.enableCollision = false;

            var lg = new GameObject("SledRope");
            lg.transform.SetParent(g.transform, false);
            line = lg.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.startWidth = line.endWidth = 0.025f;
            line.material = WorldPalette.Instance != null ? WorldPalette.Instance.Get(new Color(0.12f, 0.1f, 0.08f)) : line.material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Unrope()
        {
            if (rope != null) Destroy(rope);
            if (gripBody != null) Destroy(gripBody.gameObject);
            rope = null;
            gripBody = null;
            line = null;
        }

        public override void OnPutDown(PlayerRefs player)
        {
            base.OnPutDown(player);
            Unrope();
        }

        private void LateUpdate()
        {
            if (line != null && gripBody != null)
            {
                line.SetPosition(0, gripBody.position + (HandleWorld - TowWorld)); // drawn from the hand to the handle
                line.SetPosition(1, HandleWorld);
            }
        }

        /// <summary>Called every physics step while someone pulls: the grip follows them (at the handle's height); the joint does the rest.</summary>
        public override bool DragStep(PlayerRefs player)
        {
            if (Root == null) return true;
            EnsureRope(player);
            Vector3 h = TowWorld;
            Vector3 hold = new Vector3(player.transform.position.x, h.y, player.transform.position.z);
            if ((hold - h).magnitude > 3.5f) { PlayerCarry.Of(player).Drop(); return true; } // snagged or outran

            // Move the grip smoothly: at the puller's velocity every step (frames and physics steps don't line up, so following the
            // position alone would make it jump and yank the sled), with a gentle pull toward where they really are.
            Vector3 v = player.Movement.Velocity;
            v.y = 0f;
            Vector3 next = gripBody.position + v * Time.fixedDeltaTime;
            next.y = hold.y;
            next += (hold - next) * 0.2f;
            gripBody.MovePosition(next);
            return true;
        }
    }
}
