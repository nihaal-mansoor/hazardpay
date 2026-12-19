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

        /// <summary>Scales jump height (lower when overloaded).</summary>
        public float JumpMultiplier { get; set; } = 1f;

        /// <summary>Scales how fast sprinting drains stamina (higher when carrying a lot).</summary>
        public float StaminaDrainMultiplier { get; set; } = 1f;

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

        /// <summary>No moving, jumping or crouching while a menu is open or the player is dead.</summary>
        private bool InputAllowed
        {
            get
            {
                if (health == null) health = GetComponent<PlayerHealth>();
                return !UIState.AnyMenuOpen && (health == null || health.IsAlive);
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
            targetSpeed *= SpeedMultiplier;
            float wishSpeed = wantsToMove ? targetSpeed * wishDir.magnitude : 0f;
            if (wantsToMove) wishDir.Normalize();

            bool canUseCoyote = Time.time - lastGroundedTime <= coyoteTime;
            bool jumpQueued = Time.time - lastJumpPressedTime <= jumpBufferTime;

            if ((IsGrounded || canUseCoyote) && jumpQueued && velocity.y <= 0.01f)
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
                ApplyFriction(dt);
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

            float horizontalSpeed = actual.magnitude;
            if (horizontalSpeed > PeakHorizontalSpeed) PeakHorizontalSpeed = horizontalSpeed;

            IsGrounded = controller.isGrounded;
            if (IsGrounded) lastGroundedTime = Time.time;
        }

        // ---------- Source-engine style movement maths ----------

        private void ApplyFriction(float dt)
        {
            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            float speed = horizontal.magnitude;
            if (speed < 0.001f)
            {
                velocity.x = 0f;
                velocity.z = 0f;
                return;
            }

            float control = speed < stopSpeed ? stopSpeed : speed;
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
            bool wantsCrouch = InputAllowed && crouchAction.IsPressed();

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

            if (cameraPivot != null)
            {
                Vector3 local = cameraPivot.localPosition;
                local.y = height - eyeOffsetFromTop;
                cameraPivot.localPosition = local;
            }
        }

        // ---------- Sprint and stamina ----------

        private void UpdateSprintAndStamina(float dt, Vector2 moveInput)
        {
            bool movingForward = moveInput.y > 0.1f;
            bool wantsSprint = InputAllowed && !Pinned && CanSprint && sprintAction.IsPressed() && movingForward && !IsCrouching && IsGrounded;

            if (wantsSprint && (IsSprinting ? Stamina > 0f : Stamina >= minStaminaToSprint))
            {
                IsSprinting = true;
                Stamina = Mathf.Max(0f, Stamina - sprintDrainPerSecond * StaminaDrainMultiplier * dt);
                lastSprintTime = Time.time;
            }
            else
            {
                // Keep sprinting through a jump, but stop when the key is released or stamina runs out.
                if (!(IsSprinting && !IsGrounded && sprintAction.IsPressed() && Stamina > 0f))
                    IsSprinting = false;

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
