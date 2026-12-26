using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Vehicles
{
    /// <summary>
    /// The company buggy: one heavy Rigidbody on four spring-loaded wheels (sphere-cast suspension, friction-circle tyres).
    /// Everything here is about weight: low centre of mass, stiff-but-damped springs, anti-roll bars, extra gravity in the air,
    /// so it feels planted and never floaty. Tunables are serialized with the spec defaults (docs/BUILD-PLAN.md, T1).
    /// Local frame: origin at the chassis underside, +z forward, +y up. At rest the wheels sit 0.45 m below the origin.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public partial class Buggy : MonoBehaviour
    {
        public static Buggy Instance { get; private set; }

        /// <summary>Tests set this and call PhysicsStep + Physics.Simulate themselves; FixedUpdate then does nothing.</summary>
        public static bool ManualStepping;

        /// <summary>Tests: scripted input wins even with a local driver (so a screenshot can show the buggy moving).</summary>
        public static bool ScriptedWins;

        /// <summary>One place to sit (or stand).</summary>
        public sealed class Seat
        {
            public string Name;
            public Transform Point;      // where the player's origin goes
            public bool Driver, Gunner;
            public float EyeAbove;       // camera height above Point
            public PlayerRefs Occupant;
            public Transform PrevParent;
        }

        // ---------- Tunables ----------
        [Header("Body")]
        [SerializeField] private float mass = 1400f;
        [SerializeField] private Vector3 centreOfMass = new Vector3(0f, 0.35f, 0.1f);
        [Header("Suspension")]
        [SerializeField] private float wheelRadius = 0.38f;
        [SerializeField] private float suspensionLength = 0.55f;
        [SerializeField] private float springK = 38000f;
        [SerializeField] private float damper = 4200f;
        [SerializeField] private float antiRoll = 9000f;
        [SerializeField] private float maxRiseSpeed = 5f;   // a wheel can't pop up faster than this (steps feel like a ramp, not a spike)
        [Header("Tyres")]
        [SerializeField] private float grip = 1.1f;
        [SerializeField] private float lateralStiffness = 0.5f;
        [SerializeField] private float handbrakeGrip = 0.35f;
        [SerializeField] private float rollingResistance = 0.015f;
        [Header("Engine and brakes")]
        [SerializeField] private float topSpeed = 18f;
        [SerializeField] private float engineForce = 6500f;
        [SerializeField] private float reverseSpeed = 6f;
        [SerializeField] private float brakeDecel = 9f;
        [SerializeField] private float airDrag = 0.4f;
        [Header("Steering")]
        [SerializeField] private float steerAtStandstill = 32f;
        [SerializeField] private float steerAtTopSpeed = 9f;
        [SerializeField] private float steerRate = 5f;
        [Header("Air")]
        [SerializeField] private float airExtraGravity = 1.5f;
        [SerializeField] private float airPitchDamp = 2.5f;
        [Header("Winch")]
        [SerializeField] private float winchTilt = 70f;
        [SerializeField] private float winchWait = 3f;
        [SerializeField] private float winchSeconds = 2f;

        // ---------- State ----------
        private sealed class Wheel
        {
            public Vector3 Anchor;
            public bool Front;
            public Transform Pivot, Spin;
            public float Compression, CompVel, SpinAngle;
            public bool Grounded;
            public Vector3 Normal = Vector3.up, Centre;
            public float Load;
        }

        private Rigidbody rb;
        private readonly Wheel[] wheels = new Wheel[4];
        private readonly List<Seat> seats = new List<Seat>();
        private readonly RaycastHit[] hitBuffer = new RaycastHit[12];
        private readonly Collider[] overlapBuffer = new Collider[12];
        private float steerSmoothed, steerAngle;
        private float inThrottle, inSteer, inBrake;
        private bool inHand, scripted;
        private float tiltTimer;
        private bool winching;
        private float winchT;
        private Quaternion winchFrom, winchTo;
        private Vector3 winchPosFrom;
        private float forwardSpeed;

        public BuggyBed Bed { get; private set; }
        public BuggyWinch Winch { get; private set; }
        public IReadOnlyList<Seat> Seats => seats;
        public Rigidbody Body => rb;
        public float Mass => mass;
        public float TopSpeed => topSpeed;
        public float ForwardSpeed => forwardSpeed;
        /// <summary>The throttle being applied right now (-1..1), from the driver or a test.</summary>
        public float Throttle => inThrottle;
        public float SteerAngle => steerAngle;
        /// <summary>Mean wheel compression in metres (0 = fully extended).</summary>
        public float AverageCompression { get { float s = 0f; foreach (Wheel w in wheels) s += w.Compression; return s / 4f; } }
        /// <summary>Average speed the springs are compressing at (m/s, negative while extending); drives the camera dip.</summary>
        public float SuspensionSpeed { get { float s = 0f; foreach (Wheel w in wheels) s += w.CompVel; return s / 4f; } }
        public int WheelsOnGround { get { int n = 0; foreach (Wheel w in wheels) if (w.Grounded) n++; return n; } }
        public float Tilt => Vector3.Angle(transform.up, Vector3.up);
        public bool NeedsWinch => tiltTimer >= winchWait && !winching;
        public bool Winching => winching;

        // ---------- Local player's seat ----------
        public static Seat LocalSeat { get; private set; }
        public static Buggy LocalBuggy { get; private set; }
        public static bool LocalSeated => LocalSeat != null;
        public static bool LocalIsDriver => LocalSeat != null && LocalSeat.Driver;
        /// <summary>Frame the player last left the buggy (so the same E press can't board again).</summary>
        public static int LastExitFrame { get; private set; } = -1;
        /// <summary>The press that got you in must not get you straight out again.</summary>
        private static int boardedFrame = -1;

        /// <summary>The driver has both hands on the wheel; everyone else may shoot.</summary>
        public static bool CanUseWeapons(PlayerRefs p)
        {
            if (Instance == null) return true;
            foreach (Seat s in Instance.seats) if (s.Occupant == p && s.Driver) return false;
            return true;
        }

        // ---------- Shots from inside the buggy ----------

        private static readonly System.Comparison<RaycastHit> ByDistance = (a, b) => a.distance.CompareTo(b.distance);

        private static bool IsOwnPart(Collider c) => c != null && LocalBuggy != null && c.transform.IsChildOf(LocalBuggy.transform);

        /// <summary>A weapon ray (radius 0 = a thin ray, else a sphere cast) that skips the colliders of the buggy the local player is riding,
        /// so aiming down at the bed does not shoot the floor. Everything else is as <see cref="Physics.Raycast(Vector3, Vector3, out RaycastHit, float, int, QueryTriggerInteraction)"/>.</summary>
        public static bool WeaponCast(Vector3 origin, Vector3 direction, out RaycastHit hit, float range, float radius = 0f)
        {
            if (!LocalSeated || LocalBuggy == null)
                return radius > 0f
                    ? Physics.SphereCast(origin, radius, direction, out hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    : Physics.Raycast(origin, direction, out hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            RaycastHit[] all = radius > 0f
                ? Physics.SphereCastAll(origin, radius, direction, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastAll(origin, direction, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(all, ByDistance);
            foreach (RaycastHit h in all)
            {
                if (IsOwnPart(h.collider)) continue;
                hit = h;
                return true;
            }
            hit = default;
            return false;
        }

        // ---------- Creation ----------

        /// <summary>Builds a buggy at a position (origin = chassis underside, resting height is 0.45 above the ground).
        /// The co-op host builds it on a network object and spawns it for the crew (S2); <paramref name="local"/> keeps it off the network (test arenas).</summary>
        public static Buggy SpawnAt(Vector3 position, float yaw, bool local = false)
        {
            WorldPalette palette = WorldPalette.Instance;
            bool networked = !local && Networking.Net.IsOnline && Networking.Net.IsServer && palette != null && palette.netBuggy != null;
            GameObject go = networked ? Instantiate(palette.netBuggy) : new GameObject();
            go.name = "Buggy";
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Buggy b = go.AddComponent<Buggy>();
            if (networked) go.GetComponent<Networking.NetBuggy>().ServerSpawn();
            return b;
        }

        /// <summary>Parks a fresh buggy beside the ship's ramp on flat ground, facing away from the ship (co-op: the host spawns it for everyone).</summary>
        public static Buggy SpawnAtShip()
        {
            Despawn();
            Vector3 chosen = BuggyPad.Centre; // the painted parking pad beside the ramp (BuggyPad); the ship carries a buggy parked on it
            chosen.y = Land.Height(chosen.x, chosen.z) + 0.6f;
            return SpawnAt(chosen, 0f);
        }

        /// <summary>Removes the buggy (the ship is leaving); anyone in it steps out first.</summary>
        public static void Despawn()
        {
            if (Instance == null) return;
            Buggy b = Instance;
            if (b.Networked && !b.IsHostSide) { b.ExitLocalSeat(true); return; } // a network object: only the host removes it
            foreach (Seat s in b.seats.ToArray()) if (s.Occupant != null) b.Exit(s);
            Instance = null;
            if (b.Networked) { b.Link.NetworkObject.Despawn(true); return; } // everyone's copy goes (crewmates get out first, NetBuggy)
            if (ManualStepping) DestroyImmediate(b.gameObject); else Destroy(b.gameObject); // tests step by hand, so it must go now
        }

        private void Awake()
        {
            Instance = this;
            FindLink();
            rb = GetComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.linearDamping = 0f;
            rb.angularDamping = 0.8f;

            BuggyPlaceholderModel.Build(transform, out Vector3[] anchors, out Transform[] pivots, out Transform[] spins, seats);
            for (int i = 0; i < 4; i++)
                wheels[i] = new Wheel { Anchor = anchors[i], Front = anchors[i].z > 0f, Pivot = pivots[i], Spin = spins[i], Compression = 0.09f };
            rb.centerOfMass = centreOfMass;

            Bed = gameObject.AddComponent<BuggyBed>();
            Bed.FitRails();
            Winch = gameObject.AddComponent<BuggyWinch>();
            Winch.Fit();
            gameObject.AddComponent<BuggySeat>();
            gameObject.AddComponent<BuggyHud>();
            gameObject.AddComponent<BuggyHeadlights>();

            // The hood: a small box that sticks out above it, so aiming at it gives the service prompt (pour fuel, repair) instead of a seat.
            var hatch = new GameObject("ServiceHatch");
            hatch.transform.SetParent(transform, false);
            var hatchBox = hatch.AddComponent<BoxCollider>();
            hatchBox.center = new Vector3(0f, 0.8f, 2.45f);
            hatchBox.size = new Vector3(1.2f, 0.3f, 0.8f);
            hatch.AddComponent<BuggyService>();

            // The tow hook at the tail (N4).
            Tow = new BuggyTow(this);
            var hook = new GameObject("TowHook");
            hook.transform.SetParent(transform, false);
            var hookBox = hook.AddComponent<BoxCollider>();
            hookBox.center = BuggyTow.HookLocal + new Vector3(0f, 0f, 0.1f);
            hookBox.size = new Vector3(0.5f, 0.3f, 0.3f);
            hook.AddComponent<BuggyHook>();
        }

        /// <summary>The tow rope (N4).</summary>
        public BuggyTow Tow { get; private set; }

        private void OnDestroy()
        {
            Tow?.Release("buggy gone");
            if (Instance == this) Instance = null;
        }

        // ---------- Input ----------

        /// <summary>Scripted input (tests): throttle -1..1 (negative = reverse or brake), steer -1..1, brake 0..1, handbrake.</summary>
        public void SetInput(float throttle, float steer, float brake, bool handbrake)
        {
            scripted = true;
            inThrottle = Mathf.Clamp(throttle, -1f, 1f);
            inSteer = Mathf.Clamp(steer, -1f, 1f);
            inBrake = Mathf.Clamp01(brake);
            inHand = handbrake;
        }

        public void ClearInput()
        {
            scripted = false;
            inThrottle = inSteer = inBrake = 0f;
            inHand = false;
        }

        private void Update()
        {
            EstimateVelocity();
            // The local player seated in the driver's seat steers with WASD and Space.
            if (LocalBuggy == this && LocalSeat != null && LocalSeat.Driver && !UIState.CursorNeeded && !ScriptedWins)
            {
                scripted = false;
                Vector2 move = InputSystem.actions.FindAction("Player/Move").ReadValue<Vector2>();
                inThrottle = move.y;
                inSteer = move.x;
                inBrake = 0f;
                inHand = InputSystem.actions.FindAction("Player/Jump").IsPressed();
            }
            else if (!scripted)
            {
                inThrottle = inSteer = inBrake = 0f;
                inHand = false;
            }

            // Get out (E, a tap). The seat interactor is switched off while seated, so this is the only handler.
            if (LocalBuggy == this && LocalSeat != null)
            {
                PlayerRefs p = GameManager.Instance != null ? GameManager.Instance.Player : null;
                if (p != null && !p.Health.IsAlive) Exit(LocalSeat);
                else if (!UIState.CursorNeeded && Time.frameCount != boardedFrame && Keys.Down(GameKey.Interact)) Exit(LocalSeat);
            }
        }

        // ---------- Physics ----------

        private void FixedUpdate()
        {
            if (!ManualStepping) PhysicsStep(Time.fixedDeltaTime);
            Bed.PollEvery(0.2f);
        }

        private float EngineCurve(float v)
        {
            float x = Mathf.Clamp01(Mathf.Abs(v) / (EffectiveTop + 1f));
            return 1f - x * x; // strong when slow, fading to nothing at top speed
        }

        /// <summary>
        /// Something the wheels roll on: not the buggy, and not a loose object. On a crewmate's machine the host's bodies are kinematic
        /// copies: the wheels used to climb over them while the chassis passed through.
        /// </summary>
        private bool IsGround(Collider c)
        {
            if (c is CharacterController) return false;
            Rigidbody other = c.attachedRigidbody;
            if (other == null) return true;
            return other != rb && other.isKinematic && c.GetComponentInParent<World.Carryable>() == null && c.GetComponentInParent<Creatures.Creature>() == null;
        }

        private bool Cast(Vector3 origin, Vector3 dir, out float distance, out Vector3 normal)
        {
            distance = float.MaxValue;
            normal = -dir;
            int n = Physics.SphereCastNonAlloc(origin, wheelRadius, dir, hitBuffer, suspensionLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hitBuffer[i];
                if (!IsGround(h.collider)) continue;
                if (h.distance <= 0.0001f) { distance = 0f; normal = -dir; found = true; continue; } // started embedded
                if (h.distance < distance) { distance = h.distance; normal = h.normal; found = true; }
            }
            if (!found)
            {
                // A sphere that starts inside the ground reports nothing: count it as fully compressed.
                int m = Physics.OverlapSphereNonAlloc(origin, wheelRadius * 0.9f, overlapBuffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < m; i++)
                {
                    if (!IsGround(overlapBuffer[i])) continue;
                    distance = 0f; normal = -dir; found = true;
                    break;
                }
            }
            return found;
        }

        private static float BrakeForce(float v, float maxForce, float mCorner, float dt) => -Mathf.Clamp(v * mCorner / dt, -maxForce, maxForce);

        /// <summary>One physics tick of suspension, tyres, engine and air handling. FixedUpdate calls this; tests call it before Physics.Simulate.</summary>
        public void PhysicsStep(float dt)
        {
            if (dt <= 0f) return;
            if (!HasAuthority) { RemoteStep(dt); return; } // co-op: another machine drives it; this copy follows the network
            if (winching) { WinchStep(dt); return; }

            Transform t = transform;
            Vector3 up = t.up;
            Vector3 vel = rb.linearVelocity;
            float vBody = Vector3.Dot(vel, t.forward);
            forwardSpeed = vBody;
            SystemsStep(dt); // fuel, noise, stalls, smoke, creature bites (Buggy.Systems.cs)

            // Steering: smoothed input, big angle when slow and small when fast.
            steerSmoothed = Mathf.MoveTowards(steerSmoothed, inSteer, steerRate * dt);
            steerAngle = steerSmoothed * SteerAuthority * Mathf.Lerp(steerAtStandstill, steerAtTopSpeed, Mathf.Clamp01(Mathf.Abs(vBody) / topSpeed));

            // Pass 1: where is the ground under each wheel?
            int grounded = 0;
            for (int i = 0; i < 4; i++)
            {
                Wheel w = wheels[i];
                Vector3 anchor = t.TransformPoint(w.Anchor);
                bool hit = Cast(anchor, -up, out float dist, out Vector3 normal);
                float c = hit ? Mathf.Clamp(suspensionLength - dist, 0f, suspensionLength) : 0f;
                if (c > w.Compression) c = Mathf.Min(c, w.Compression + maxRiseSpeed * dt);
                w.CompVel = hit ? (c - w.Compression) / dt : 0f;
                w.Compression = c;
                w.Grounded = hit;
                w.Normal = hit ? normal : up;
                w.Centre = anchor - up * (suspensionLength - c);
                w.Load = 0f;
                if (hit) grounded++;
            }

            // Springs.
            const float stop = 0.07f;
            foreach (Wheel w in wheels)
            {
                if (!w.Grounded) continue;
                float f = springK * w.Compression + damper * w.CompVel;
                if (w.Compression > suspensionLength - stop) f += 150000f * (w.Compression - (suspensionLength - stop)); // bump stop
                w.Load = Mathf.Max(0f, f);
                rb.AddForceAtPosition(up * w.Load, w.Centre);
            }
            PressRiders(); // co-op: bodies riding fixed in the bed still weigh on the springs

            // Anti-roll bars (front pair 0/1, rear pair 2/3): the more compressed side is pushed up, the other down.
            for (int axle = 0; axle < 2; axle++)
            {
                Wheel l = wheels[axle * 2], r = wheels[axle * 2 + 1];
                float af = antiRoll * (l.Compression - r.Compression);
                if (l.Grounded) rb.AddForceAtPosition(up * af, l.Centre);
                if (r.Grounded) rb.AddForceAtPosition(-up * af, r.Centre);
            }

            // Driver intent.
            float brake = inBrake, drive = 0f;
            bool hold = false;
            if (inThrottle > 0.01f)
            {
                if (vBody < -1f) brake = Mathf.Max(brake, inThrottle);
                else drive = inThrottle * engineForce * EngineCurve(vBody) * EnginePower;
            }
            else if (inThrottle < -0.01f)
            {
                if (vBody > 1f) brake = Mathf.Max(brake, -inThrottle);
                else drive = inThrottle * engineForce * 0.5f * Mathf.Clamp01(1f - Mathf.Pow(-vBody / reverseSpeed, 2f)) * EnginePower;
            }
            else if (brake < 0.01f)
            {
                if (Mathf.Abs(vBody) < 1.5f) hold = true; // parked: stays put on a slope
                else if (!HasDriver && !scripted) brake = 1f; // left rolling: it pulls up by itself instead of driving off without you
            }

            // Tyres.
            float mCorner = mass / 4f;
            foreach (Wheel w in wheels)
            {
                if (!w.Grounded || w.Load <= 0f) continue;
                Vector3 fwd = Quaternion.AngleAxis(w.Front ? steerAngle : 0f, up) * t.forward;
                Vector3 f = Vector3.ProjectOnPlane(fwd, w.Normal).normalized;
                Vector3 r = Vector3.Cross(w.Normal, f);
                Vector3 contact = w.Centre - w.Normal * wheelRadius;
                Vector3 vp = rb.GetPointVelocity(contact);
                float vLong = Vector3.Dot(vp, f), vLat = Vector3.Dot(vp, r);

                bool rearLocked = !w.Front && inHand;
                float maxF = grip * (rearLocked ? handbrakeGrip : 1f) * w.Load;

                float fx = drive / 4f;
                if (brake > 0f) fx += BrakeForce(vLong, brake * mass * brakeDecel / 4f, mCorner, dt);
                if (hold) fx += BrakeForce(vLong, maxF * 0.6f, mCorner, dt);
                if (rearLocked) fx += BrakeForce(vLong, maxF, mCorner, dt);
                fx += BrakeForce(vLong, rollingResistance * w.Load, mCorner, dt);

                float fy = -vLat * mCorner / dt * lateralStiffness;

                float mag = Mathf.Sqrt(fx * fx + fy * fy);
                if (mag > maxF) { float k = maxF / mag; fx *= k; fy *= k; } // friction circle: past the limit it slides
                rb.AddForceAtPosition(f * fx + r * fy, w.Centre);
            }

            // Air drag.
            float sp = vel.magnitude;
            if (sp > 0.01f) rb.AddForce(-vel / sp * (airDrag * sp * sp));

            // In the air: pulled down harder and kept from tumbling so it lands flat.
            if (grounded < 2)
            {
                rb.AddForce(Physics.gravity * (airExtraGravity * mass));
                Vector3 right = t.right;
                rb.AddTorque(-right * (Vector3.Dot(rb.angularVelocity, right) * airPitchDamp), ForceMode.Acceleration);
            }

            // Stuck on its side or roof?
            if (Tilt > winchTilt && sp < 0.6f) tiltTimer += dt;
            else if (Tilt <= winchTilt) tiltTimer = 0f;
        }

        // ---------- Winch ----------

        /// <summary>Rights a flipped buggy over two seconds.</summary>
        public bool StartWinch()
        {
            if (winching) return false;
            if (Networked && !HasAuthority) { Link.RequestWinch(); return true; } // the machine that runs the physics winches it
            winching = true;
            winchT = 0f;
            winchFrom = rb.rotation;
            winchPosFrom = rb.position;
            Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flat.sqrMagnitude < 0.05f) flat = Vector3.ProjectOnPlane(transform.right, Vector3.up);
            winchTo = Quaternion.LookRotation(flat.normalized, Vector3.up);
            rb.isKinematic = true;
            return true;
        }

        private void WinchStep(float dt)
        {
            winchT += dt / winchSeconds;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(winchT));
            Vector3 pos = winchPosFrom + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.9f + k * 0.35f);
            rb.MovePosition(pos);
            rb.MoveRotation(Quaternion.Slerp(winchFrom, winchTo, k));
            if (winchT >= 1f)
            {
                winching = false;
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                tiltTimer = 0f;
            }
        }

        // ---------- Visuals ----------

        private void LateUpdate()
        {
            Tow.UpdateVisual();
            float dt = Time.deltaTime;
            foreach (Wheel w in wheels)
            {
                if (w.Pivot == null) continue;
                // The wheel hangs from its anchor; the model's wheel is slightly bigger than the cast sphere, so it sits a touch lower.
                w.Pivot.localPosition = w.Anchor + Vector3.down * (suspensionLength - w.Compression) + Vector3.up * (0.45f - wheelRadius);
                w.Pivot.localRotation = Quaternion.Euler(0f, w.Front ? steerAngle : 0f, 0f);
                w.SpinAngle += forwardSpeed / 0.45f * Mathf.Rad2Deg * dt;
                w.Spin.localRotation = Quaternion.Euler(w.SpinAngle, 0f, 0f);
            }
        }

        // ---------- Seats ----------

        /// <summary>The free seat nearest to a position (the driver's seat is favoured).</summary>
        public Seat NearestFreeSeat(Vector3 from)
        {
            Seat best = null;
            float bestCost = float.MaxValue;
            foreach (Seat s in seats)
            {
                if (!IsFree(s)) continue;
                float cost = Vector3.Distance(from, s.Point.position) - (s.Driver ? 1.5f : 0f) + (s.Gunner ? 0.8f : 0f);
                if (cost < bestCost) { bestCost = cost; best = s; }
            }
            return best;
        }

        public bool Board(PlayerRefs p, Seat s)
        {
            if (p == null || s == null || s.Occupant != null || LocalSeat != null || winching) return false;
            if (Networked && !Link.Granting && Link.SeatHolder(seats.IndexOf(s)) != Networking.Net.LocalId) return false; // co-op: the host gives the seat first (RequestBoard)
            var cc = p.GetComponent<CharacterController>();
            cc.enabled = false;
            p.Movement.ResetVelocity();
            p.Movement.enabled = false;
            s.Occupant = p;
            s.PrevParent = p.transform.parent;
            p.transform.SetParent(s.Point, false);
            p.transform.localPosition = Vector3.zero;
            LocalSeat = s;
            LocalBuggy = this;
            boardedFrame = Time.frameCount;
            if (p.Weapons != null) p.Weapons.OnSelectionChanged(); // both hands on the wheel
            p.Look.EnterVehicle(this, s);
            if (s.Driver && Wrecked) Hud.Toast("The engine won't start. It is wrecked.", 3.5f);
            else if (s.Driver && OutOfFuel) Hud.Toast("Out of fuel. Fill up at the pump by the ramp.", 3.5f);
            else Hud.Toast(s.Driver ? "W A S D to drive, Space is the handbrake. E to get out." : "E to get out.", 3f);
            return true;
        }

        public bool BoardNearest(PlayerRefs p) => RequestBoard(p, NearestFreeSeat(p.transform.position));

        public void Exit(Seat s) => Exit(s, true);

        /// <summary>Gets out. <paramref name="tellHost"/> is false when the buggy itself is going away (nothing to free).</summary>
        public void Exit(Seat s, bool tellHost)
        {
            PlayerRefs p = s.Occupant;
            if (p == null) return;
            if (tellHost && LocalSeat == s) NotifyLeft(s, s.Driver);
            var cc = p.GetComponent<CharacterController>();
            Vector3 spot = FindExit(s, cc);
            float yaw = p.transform.eulerAngles.y;
            p.Look.ExitVehicle();
            p.transform.SetParent(s.PrevParent, true);
            p.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
            p.Movement.enabled = true;
            p.Movement.ResetVelocity();
            Physics.SyncTransforms();
            s.Occupant = null;
            bool drove = LocalSeat == s && s.Driver;
            if (LocalSeat == s) { LocalSeat = null; LocalBuggy = null; }
            if (drove && tellHost) BuggyFleet.OnDriverOut(this);
            LastExitFrame = Time.frameCount;
            if (p.Interactor != null) p.Interactor.WaitForRelease();
            if (p.Weapons != null) p.Weapons.OnSelectionChanged();
        }

        /// <summary>Clear ground beside the buggy: the seat's own side first, then the other side, rear, front.</summary>
        private Vector3 FindExit(Seat s, CharacterController cc)
        {
            Transform t = transform;
            Vector3 right = Vector3.ProjectOnPlane(t.right, Vector3.up).normalized;
            Vector3 fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            fwd = fwd.sqrMagnitude < 0.01f ? Vector3.ProjectOnPlane(t.up, Vector3.up).normalized : fwd.normalized;
            Vector3 c = t.TransformPoint(new Vector3(0f, 0f, s.Point.localPosition.z));
            float sideSign = s.Point.localPosition.x >= 0f ? 1f : -1f;
            if (s.Gunner) sideSign = -1f;
            Vector3[] offsets =
            {
                right * (-1f * 2.0f), right * 2.0f, -fwd * 3.9f + t.TransformDirection(Vector3.zero), fwd * 3.8f,
                right * -3.0f, right * 3.0f, -fwd * 5f, fwd * 5f
            };
            // Driver's side (left) first for the driver, otherwise the seat's own side.
            if (sideSign > 0f) { Vector3 tmp = offsets[0]; offsets[0] = offsets[1]; offsets[1] = tmp; }

            float height = Mathf.Max(1.6f, cc.height), radius = cc.radius;
            Vector3 fallback = c + offsets[0] + Vector3.up;
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 from = new Vector3(c.x + offsets[i].x, c.y + 3f, c.z + offsets[i].z);
                if (i == 2 || i == 6) from = new Vector3(t.position.x + offsets[i].x, c.y + 3f, t.position.z + offsets[i].z);
                if (!GroundBelow(from, out Vector3 ground, out Vector3 gn) || gn.y < 0.6f) continue;
                Vector3 p = ground + Vector3.up * 0.06f;
                if (i == 0) fallback = p;
                if (!Physics.CheckCapsule(p + Vector3.up * (radius + 0.04f), p + Vector3.up * (height - radius), radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    return p;
            }
            return fallback;
        }

        private bool GroundBelow(Vector3 from, out Vector3 point, out Vector3 normal)
        {
            point = from; normal = Vector3.up;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hitBuffer, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hitBuffer[i];
                if (h.collider.attachedRigidbody == rb) continue;
                if (h.distance < best) { best = h.distance; point = h.point; normal = h.normal; found = true; }
            }
            return found;
        }
    }
}
