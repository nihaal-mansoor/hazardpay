using HazardPay.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>
    /// First-person movement with a Counter-Strike / Source-engine feel:
    /// quick acceleration, friction that stops you crisply, and air strafing.
    /// Also handles jumping, crouching and sprinting with stamina.
    ///
    /// Web analogy: this is a component attached to the Player object. Unity calls Update()
    /// every frame (like requestAnimationFrame), and we move the player a little each time.
    ///
    /// Later (Milestone 1, networking step) this becomes a NetworkBehaviour that only runs
    /// for the player who owns it. The movement maths stays the same.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Speeds (metres per second)")]
        [SerializeField] private float walkSpeed = 5.5f;
        [SerializeField] private float sprintSpeed = 7.5f;
        [SerializeField] private float crouchSpeed = 2.75f;

        [Header("Ground feel")]
        [Tooltip("How quickly you reach full speed. Higher = snappier.")]
        [SerializeField] private float groundAcceleration = 14f;
        [Tooltip("How quickly you slow down when you let go. Higher = stops faster.")]
        [SerializeField] private float friction = 12f;
        [Tooltip("Below this speed, friction acts as if you were going this fast, so you stop cleanly.")]
        [SerializeField] private float stopSpeed = 3.5f;

        [Header("Air feel")]
        [Tooltip("How much you can steer in the air. Counter-Strike-like air strafing needs a high value.")]
        [SerializeField] private float airAcceleration = 12f;
        [Tooltip("Speed cap used when steering in the air. Small values = classic air strafing.")]
        [SerializeField] private float airSpeedCap = 0.8f;

        [Header("Jumping and gravity")]
        [SerializeField] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = 20f;
        [Tooltip("Grace period after walking off a ledge where you can still jump.")]
        [SerializeField] private float coyoteTime = 0.1f;
        [Tooltip("A jump pressed slightly before landing still counts.")]
        [SerializeField] private float jumpBufferTime = 0.1f;

        [Header("Crouching")]
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchingHeight = 1.2f;
        [SerializeField] private float crouchTransitionSpeed = 10f;
        [Tooltip("Distance from the top of the head down to the eyes.")]
        [SerializeField] private float eyeOffsetFromTop = 0.15f;

        [Header("Stamina")]
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float sprintDrainPerSecond = 20f;
        [SerializeField] private float regenPerSecond = 15f;
        [Tooltip("Seconds after sprinting stops before stamina starts to come back.")]
        [SerializeField] private float regenDelay = 1f;
        [Tooltip("Stamina needed before you can start sprinting again.")]
        [SerializeField] private float minStaminaToSprint = 15f;

        [Header("References")]
        [Tooltip("The camera (or an object holding it). Found automatically if left empty.")]
        [SerializeField] private Transform cameraPivot;

        [Header("Debug")]
        [SerializeField] private bool showDebugReadout;

        /// <summary>
        /// Set by other systems, e.g. the inventory slows you down when carrying weight.
        /// 1 = normal speed.
        /// </summary>
        public float SpeedMultiplier { get; set; } = 1f;

        /// <summary>Overloaded players can't sprint.</summary>
        public bool CanSprint { get; set; } = true;

        /// <summary>True while a slow reload (the Crossbow) takes both hands: no sprinting until it is done.</summary>
        public bool SprintBlocked { get; set; }

        /// <summary>Scales jump height (lower when overloaded).</summary>
        public float JumpMultiplier { get; set; } = 1f;

        /// <summary>Scales how fast sprinting drains stamina (higher when carrying a lot).</summary>
        public float StaminaDrainMultiplier { get; set; } = 1f;

        /// <summary>Standing in Bloomfen's mud (Core/Mud); kept through a jump until the feet land somewhere else.</summary>
        public bool InMud { get; private set; }
        private float nextMudStep;

        /// <summary>Something drags the player along at this speed (they can still walk against it).</summary>
        public Vector3 Pull { get; set; }

        /// <summary>The jump key with a step to the side or back is a dodge: a quick, flat hop.</summary>
        public static bool DodgeOn;
        public static int Dodges;
        private const float DodgeSpeed = 11f, DodgeHop = 2.3f, DodgeStamina = 20f, DodgePause = 0.5f;
        private float nextDodge;

        /// <summary>Pinned by a creature: can't move or jump until freed.</summary>
        public bool Pinned { get; set; }

        // ---- Test hooks (used by automated playtests, never by normal play) ----
        /// <summary>Overrides keyboard movement when set.</summary>
        public Vector2? TestMoveInput { get; set; }
        /// <summary>Set to true to press jump once.</summary>
        public bool TestJump { get; set; }
        /// <summary>Highest horizontal speed reached since last reset.</summary>
        public float PeakHorizontalSpeed { get; set; }
        /// <summary>The fix for being launched off edges. Only turned off to compare in tests.</summary>
        public static bool CapCollisionSpeed = true;

        public bool IsGrounded { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public float Stamina { get; private set; }
        public Vector3 Velocity => velocity;
        public float HorizontalSpeed => new Vector3(velocity.x, 0f, velocity.z).magnitude;

        private CharacterController controller;
        private Vector3 velocity;
        private float currentHeight;
        private float lastGroundedTime = float.NegativeInfinity;
        private float lastJumpPressedTime = float.NegativeInfinity;
        private float lastSprintTime = float.NegativeInfinity;

        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction crouchAction;
        private InputAction sprintAction;
        private PlayerHealth health;

        // Toggle modes (Settings > Gameplay): the latched state of a toggled crouch / sprint.
        private bool crouchLatched, sprintLatched, wasMovingForward;

        /// <summary>Stops all momentum, e.g. after respawning.</summary>
        public void ResetVelocity() => velocity = Vector3.zero;

        /// <summary>Knockback, e.g. from a Rustback charge.</summary>
        public void AddImpulse(Vector3 impulse)
        {
            velocity += impulse;
            if (impulse.y > 0f)
            {
                IsGrounded = false;
                lastGroundedTime = float.NegativeInfinity;
            }
        }

        /// <summary>Spends stamina for an action (e.g. a kick). Returns false if there isn't enough.</summary>
        public bool TrySpendStamina(float amount)
        {
            if (Stamina < amount) return false;
            Stamina -= amount;
            lastSprintTime = Time.time;
            return true;
        }

        /// <summary>No moving, jumping or crouching while a menu or the inventory is open (its keys are Shift / Space / WASD,
        /// docs/DESIGN-V2.md 13.5; the world keeps running), or the player is dead.</summary>
        private bool InputAllowed
        {
            get
            {
                if (health == null) health = GetComponent<PlayerHealth>();
                return !UIState.AnyMenuOpen && !UIState.BagOpen && (health == null || health.IsAlive);
            }
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            currentHeight = standingHeight;
            ApplyHeight(currentHeight);
            Stamina = maxStamina;

            if (cameraPivot == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }

            // Unity 6 "project-wide actions": the controls defined in Assets/InputSystem_Actions.
            // The player's rebinds (Settings > Controls) are applied on top as overrides.
            ActionBindings.Load();
            InputActionAsset actions = InputSystem.actions;
            if (actions == null)
            {
                Debug.LogError("PlayerMovement: no project-wide input actions found. " +
                               "Check Edit > Project Settings > Input System Package.", this);
                enabled = false;
                return;
            }

            moveAction = actions.FindAction("Player/Move", throwIfNotFound: true);
            jumpAction = actions.FindAction("Player/Jump", throwIfNotFound: true);
            crouchAction = actions.FindAction("Player/Crouch", throwIfNotFound: true);
            sprintAction = actions.FindAction("Player/Sprint", throwIfNotFound: true);
            actions.FindActionMap("Player", throwIfNotFound: true).Enable();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool inputAllowed = InputAllowed && !Pinned;
            if (Pinned)
            {
                velocity.x = 0f;
                velocity.z = 0f;
            }
            Vector2 moveInput = TestMoveInput ?? (inputAllowed ? moveAction.ReadValue<Vector2>() : Vector2.zero);
            if ((inputAllowed && jumpAction.WasPressedThisFrame()) || TestJump) lastJumpPressedTime = Time.time;
            TestJump = false;

            UpdateCrouch(dt);

            // Direction the player wants to go, relative to where they are facing.
            Vector3 wishDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();
            bool wantsToMove = wishDir.sqrMagnitude > 0.01f;

            UpdateSprintAndStamina(dt, moveInput);

            float targetSpeed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;
            targetSpeed *= SpeedMultiplier * UpdateMud();
            float wishSpeed = wantsToMove ? targetSpeed * wishDir.magnitude : 0f;
            if (wantsToMove) wishDir.Normalize();

            bool canUseCoyote = Time.time - lastGroundedTime <= coyoteTime;
            bool jumpQueued = Time.time - lastJumpPressedTime <= jumpBufferTime;

            // The mud holds your feet: no sprint-jumping (or hopping with speed carried in) without waders.
            if (jumpQueued && InMud && !HasWaders && (IsSprinting || HorizontalSpeed > targetSpeed + 0.5f)) jumpQueued = false;

            if (DodgeOn && jumpQueued && (IsGrounded || canUseCoyote) && wantsToMove && moveInput.y < 0.9f && Time.time >= nextDodge
                && TrySpendStamina(DodgeStamina))
            {
                velocity = wishDir * DodgeSpeed + Vector3.up * DodgeHop;
                lastJumpPressedTime = lastGroundedTime = float.NegativeInfinity;
                IsGrounded = false;
                nextDodge = Time.time + DodgePause;
                Dodges++;
                Sfx.Play2D(Sfx.Swing, 0.45f);
            }
            else if ((IsGrounded || canUseCoyote) && jumpQueued && velocity.y <= 0.01f)
            {
                // Jumping skips friction for this frame, which keeps momentum when chaining jumps.
                velocity.y = Mathf.Sqrt(2f * gravity * jumpHeight * JumpMultiplier);
                lastJumpPressedTime = float.NegativeInfinity;
                lastGroundedTime = float.NegativeInfinity;
                IsGrounded = false;
                AirAccelerate(wishDir, wishSpeed, dt);
            }
            else if (IsGrounded)
            {
                ApplyFriction(dt, wantsToMove ? Mathf.Min(stopSpeed, wishSpeed) : stopSpeed);
                Accelerate(wishDir, wishSpeed, groundAcceleration, dt);
            }
            else
            {
                AirAccelerate(wishDir, wishSpeed, dt);
            }

            velocity.y -= gravity * dt;

            // Keep the controller pressed onto the ground so it stays "grounded" on slopes.
            if (IsGrounded && velocity.y < 0f) velocity.y = -2f;

            var intended = new Vector3(velocity.x, 0f, velocity.z);
            if (Pull != Vector3.zero) controller.Move(Pull * dt);
            CollisionFlags flags = controller.Move(velocity * dt);

            // Let walls and ceilings stop us, instead of keeping speed we can't use.
            // Unity's measured velocity also includes the push it gives the player to get out of a box
            // (e.g. landing on an edge). Feeding that back as momentum used to launch the player, so
            // collisions may only slow us down or turn us, never speed us up.
            Vector3 actual = controller.velocity;
            actual.y = 0f;
            if (CapCollisionSpeed && actual.sqrMagnitude > intended.sqrMagnitude)
                actual = intended.sqrMagnitude > 0.0001f ? actual.normalized * intended.magnitude : Vector3.zero;
            velocity.x = actual.x;
            velocity.z = actual.z;
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;

            // A hard stop against a wall or doorframe: carried fragile loot feels it (Core/Breakage).
            float lostSpeed = intended.magnitude - actual.magnitude;
            if ((flags & CollisionFlags.Sides) != 0 && lostSpeed > 3f && Time.time >= nextBump)
            {
                nextBump = Time.time + 0.4f;
                Bumped?.Invoke(lostSpeed);
            }

            float horizontalSpeed = actual.magnitude;
            if (horizontalSpeed > PeakHorizontalSpeed) PeakHorizontalSpeed = horizontalSpeed;

            bool wasGrounded = IsGrounded;
            IsGrounded = controller.isGrounded;
            if (IsGrounded) lastGroundedTime = Time.time;
            if (IsGrounded && !wasGrounded && velocity.y < -3f) Landed?.Invoke(-velocity.y);

            CreatureContact(dt);
        }

        // ---------- Creatures as solid bodies ----------

        private readonly Collider[] contactBuffer = new Collider[16];

        /// <summary>
        /// Monsters are solid (Creature.Solid capsules): one that walks into you shoves you aside instead of
        /// overlapping you. Standing on a big one's back (Rustback, boss), you ride along with it; small ones
        /// (Scuttlers, Siphons, Lurkers) won't hold your weight and you slide off.
        /// </summary>
        private void CreatureContact(float dt)
        {
            if (!controller.enabled) return;
            Vector3 pos = transform.position;
            float r = controller.radius + 0.05f;

            // Riding: what's under the feet?
            if (Physics.SphereCast(pos + Vector3.up * (r + 0.1f), r * 0.9f, Vector3.down, out RaycastHit under, 0.35f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var mount = under.collider.GetComponentInParent<Creatures.Creature>();
                if (mount != null && mount.Solid == under.collider)
                {
                    if (mount.CanBeStoodOn)
                    {
                        Vector3 carry = mount.FrameDelta;
                        if (carry.sqrMagnitude < 1f) controller.Move(carry); // ride along (ignore teleports)
                    }
                    else
                    {
                        // Too small to stand on: slip off the side it's on.
                        Vector3 off = pos - mount.transform.position;
                        off.y = 0f;
                        if (off.sqrMagnitude < 0.01f) off = transform.forward;
                        velocity += off.normalized * 9f * dt;
                        IsGrounded = false;
                    }
                }
            }

            // Shoved: push out of any creature body overlapping us (only sideways, so it never launches you).
            Vector3 centre = controller.transform.TransformPoint(controller.center);
            float half = Mathf.Max(0f, controller.height / 2f - controller.radius);
            int n = Physics.OverlapCapsuleNonAlloc(centre + Vector3.up * half, centre - Vector3.up * half, r, contactBuffer,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = contactBuffer[i];
                var creature = c.GetComponentInParent<Creatures.Creature>();
                if (creature == null || creature.Solid != c) continue;
                if (!Physics.ComputePenetration(controller, transform.position, transform.rotation, c, c.transform.position, c.transform.rotation,
                        out Vector3 dir, out float dist))
                    continue;
                Vector3 push = dir * dist;
                if (push.y > 0f && dir.y > 0.7f) continue; // we're on top of it: that's standing, not shoving
                push.y = 0f;
                if (push.sqrMagnitude > 0.0001f) controller.Move(push);
                if (push.magnitude / Mathf.Max(0.0001f, dt) > 6f && Time.time >= nextBump) { nextBump = Time.time + 0.4f; Bumped?.Invoke(push.magnitude / dt); }
            }
        }

        /// <summary>Camera height above the feet (standing or crouched); the look script adds bob and dips on top.</summary>
        public float EyeHeight { get; private set; } = 1.65f;

        private float nextBump;
        /// <summary>Ran into something hard (a wall, a doorframe, a creature); the argument is the speed lost (m/s).</summary>
        public event System.Action<float> Bumped;

        /// <summary>Touched down after a fall; the argument is the downward speed (m/s) at impact.</summary>
        public event System.Action<float> Landed;

        // ---------- Source-engine style movement maths ----------

        /// <summary>
        /// Slows the player down; below <paramref name="floor"/> it brakes as if at that speed. While walking the floor is never above
        /// the speed asked for: at a slow walk (dragging, lifting, crouching) it used to brake harder than the legs could push.
        /// </summary>
        private void ApplyFriction(float dt, float floor)
        {
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            float speed = horizontal.magnitude;
            if (speed < 0.001f)
            {
                velocity.x = 0f;
                velocity.z = 0f;
                return;
            }

            float control = speed < floor ? floor : speed;
            float newSpeed = Mathf.Max(speed - control * friction * dt, 0f);
            float scale = newSpeed / speed;
            velocity.x *= scale;
            velocity.z *= scale;
        }

        private void Accelerate(Vector3 wishDir, float wishSpeed, float acceleration, float dt)
        {
            float currentSpeed = Vector3.Dot(velocity, wishDir);
            float addSpeed = wishSpeed - currentSpeed;
            if (addSpeed <= 0f) return;

            float accelSpeed = Mathf.Min(acceleration * wishSpeed * dt, addSpeed);
            velocity.x += accelSpeed * wishDir.x;
            velocity.z += accelSpeed * wishDir.z;
        }

        private void AirAccelerate(Vector3 wishDir, float wishSpeed, float dt)
        {
            float cappedWishSpeed = Mathf.Min(wishSpeed, airSpeedCap);
            float currentSpeed = Vector3.Dot(velocity, wishDir);
            float addSpeed = cappedWishSpeed - currentSpeed;
            if (addSpeed <= 0f) return;

            float accelSpeed = Mathf.Min(airAcceleration * wishSpeed * dt, addSpeed);
            velocity.x += accelSpeed * wishDir.x;
            velocity.z += accelSpeed * wishDir.z;
        }

        // ---------- Crouching ----------

        private void UpdateCrouch(float dt)
        {
            bool allowed = InputAllowed;
            bool wantsCrouch;
            if (Settings.ToggleCrouch)
            {
                // Press to crouch, press again to stand. Sprinting also stands you up.
                if (allowed && crouchAction.WasPressedThisFrame()) crouchLatched = !crouchLatched;
                if (allowed && crouchLatched && sprintAction.WasPressedThisFrame()) crouchLatched = false;
                wantsCrouch = crouchLatched;
            }
            else
            {
                crouchLatched = false;
                wantsCrouch = allowed && crouchAction.IsPressed();
            }

            if (!wantsCrouch && IsCrouching && !HasHeadroomToStand())
            {
                wantsCrouch = true; // Something is above us: stay crouched.
            }

            IsCrouching = wantsCrouch;
            float targetHeight = IsCrouching ? crouchingHeight : standingHeight;
            currentHeight = Mathf.MoveTowards(currentHeight, targetHeight,
                crouchTransitionSpeed * (standingHeight - crouchingHeight) * dt);
            ApplyHeight(currentHeight);
        }

        private bool HasHeadroomToStand()
        {
            float radius = controller.radius * 0.95f;
            Vector3 origin = transform.position + Vector3.up * (currentHeight - radius);
            float distance = standingHeight - currentHeight;
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void ApplyHeight(float height)
        {
            controller.height = height;
            controller.center = new Vector3(0f, height / 2f, 0f);

            EyeHeight = height - eyeOffsetFromTop;
            if (cameraPivot != null)
            {
                Vector3 local = cameraPivot.localPosition;
                local.y = EyeHeight;
                cameraPivot.localPosition = local;
            }
        }

        // ---------- Mud ----------

        private static bool HasWaders => GameManager.Instance != null && GameManager.Instance.Wears(WornGear.Waders);

        /// <summary>Whether the feet are in mud, its noise and first warning. Returns the speed factor.</summary>
        private float UpdateMud()
        {
            if (Vehicles.Buggy.LocalSeated) InMud = false;
            else if (IsGrounded) InMud = Mud.Under(transform.position);
            if (!InMud) return 1f;
            if (HasWaders) return Mud.WaderSpeedFactor;

            GameManager gm = GameManager.Instance;
            if (gm != null && !gm.MudWarned && gm.State == RunState.Landed)
            {
                gm.MudWarned = true;
                UI.Hud.Toast($"{Names.Mascot}: Sticky going! That mud slows you right down, and it splashes loudly when you run.", 5f);
            }
            if (IsSprinting && IsGrounded && HorizontalSpeed > 1f && Time.time >= nextMudStep)
            {
                nextMudStep = Time.time + Mud.StepSeconds;
                Sfx.Play2D(Sfx.HeavyStep, 0.35f);
                Noise.Make(transform.position, Mud.StepNoise);
            }
            return Mud.SpeedFactor;
        }

        // ---------- Sprint and stamina ----------

        private void UpdateSprintAndStamina(float dt, Vector2 moveInput)
        {
            bool movingForward = moveInput.y > 0.1f;
            bool sprintInput;
            if (Settings.ToggleSprint)
            {
                // Press once to run; it stays on until you stop going forward, crouch, run dry, or press again.
                if (InputAllowed && !Pinned && sprintAction.WasPressedThisFrame()) sprintLatched = !sprintLatched;
                if ((wasMovingForward && !movingForward) || IsCrouching) sprintLatched = false;
                sprintInput = sprintLatched;
            }
            else
            {
                sprintLatched = false;
                sprintInput = sprintAction.IsPressed();
            }
            wasMovingForward = movingForward;

            bool wantsSprint = InputAllowed && !Pinned && CanSprint && !SprintBlocked && sprintInput && movingForward && !IsCrouching && IsGrounded;

            if (wantsSprint && (IsSprinting ? Stamina > 0f : Stamina >= minStaminaToSprint))
            {
                IsSprinting = true;
                Stamina = Mathf.Max(0f, Stamina - sprintDrainPerSecond * StaminaDrainMultiplier * dt);
                lastSprintTime = Time.time;
            }
            else
            {
                // Keep sprinting through a jump, but stop when the key is released or stamina runs out.
                if (!(IsSprinting && !IsGrounded && sprintInput && Stamina > 0f))
                    IsSprinting = false;
                if (Stamina <= 0f) sprintLatched = false; // ran dry: a toggled sprint ends

                if (Time.time - lastSprintTime >= regenDelay)
                    Stamina = Mathf.Min(maxStamina, Stamina + regenPerSecond * dt);
            }
        }

        // ---------- Debug readout (top-left of the Game view) ----------

        private void OnGUI()
        {
            if (!showDebugReadout) return;
            GUI.Label(new Rect(10, 10, 400, 22), $"Speed: {HorizontalSpeed:0.00} m/s");
            GUI.Label(new Rect(10, 30, 400, 22), $"Stamina: {Stamina:0}");
            GUI.Label(new Rect(10, 50, 400, 22),
                $"Grounded: {IsGrounded}   Crouching: {IsCrouching}   Sprinting: {IsSprinting}");
        }
    }
}
