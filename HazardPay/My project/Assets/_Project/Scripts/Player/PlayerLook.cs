using HazardPay.Core;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>
    /// Mouse look: turning left/right rotates the whole player body, looking up/down tilts only the camera.
    /// Reads sensitivity, invert Y and field of view from Settings. Also handles recoil and screen shake.
    /// </summary>
    public class PlayerLook : MonoBehaviour
    {
        [SerializeField] private float maxLookAngle = 89f;
        [Tooltip("The camera (or an object holding it). Found automatically if left empty.")]
        [SerializeField] private Transform cameraPivot;

        private InputAction lookAction;
        private Camera cam;
        private float pitch;
        private float shake;

        // Camera feel, layered on top of the aim (never moves where you aim, only how the view sits):
        // a spring "punch" in pitch (hits, shots, landings), a landing dip in height, and walk bob/sway.
        private PlayerMovement movement;
        private float punch, punchVel, dip, dipVel, bobPhase, bobWeight, roll;

        /// <summary>Kicks the view up (positive) or down (negative) by about this many degrees; it springs back.</summary>
        public void Punch(float degrees)
        {
            punchVel -= degrees * 19f * Settings.ShakeIntensity;
        }

        private void OnLanded(float speed)
        {
            float k = Mathf.Clamp01((speed - 3f) / 9f);
            dipVel -= (0.05f + 0.16f * k) * 19f * Mathf.Min(1f, Settings.HeadBob);
            Punch(-(0.6f + 3f * k));
            if (speed > 6f)
            {
                Particles.Burst(Puff.Dust, transform.position + Vector3.up * 0.05f, Vector3.up, Mathf.RoundToInt(4 + 8 * k), null, 0.6f);
                Sfx.Play2D(Sfx.HeavyStep, 0.3f + 0.4f * k);
            }
        }

        private static void Spring(ref float x, ref float v, float dt, float stiffness = 180f, float damping = 17f)
        {
            v += (-stiffness * x - damping * v) * dt;
            x += v * dt;
        }

        // ---------- Vehicle mode (Vehicles/Buggy): the player is parented to a seat and only the view is free ----------

        private Vehicles.Buggy vBuggy;
        private Vehicles.Buggy.Seat vSeat;
        private float vYaw, vFov, vLagY, vLagVel, vDip;
        private bool vLagInit;

        public bool InVehicle => vSeat != null;

        public void EnterVehicle(Vehicles.Buggy buggy, Vehicles.Buggy.Seat seat)
        {
            vBuggy = buggy;
            vSeat = seat;
            vYaw = 0f;
            vFov = 0f;
            vDip = 0f;
            vLagInit = false;
            ApplyVehicleYaw();
        }

        public void ExitVehicle()
        {
            vSeat = null;
            vBuggy = null;
            vFov = 0f;
            if (cam != null) cam.fieldOfView = Settings.FieldOfView;
        }

        /// <summary>Body yaw = the vehicle's heading plus how far you have turned your head (clamped for seats, free on the bed).</summary>
        private void ApplyVehicleYaw()
        {
            if (vSeat == null) return;
            if (!vSeat.Gunner) vYaw = Mathf.Clamp(Mathf.DeltaAngle(0f, vYaw), -120f, 120f);
            Vector3 f = Vector3.ProjectOnPlane(vBuggy.transform.forward, Vector3.up);
            if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(vBuggy.transform.up, Vector3.up);
            float heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, heading + vYaw, 0f);
        }

        private void LateUpdate()
        {
            if (cameraPivot == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Spring(ref punch, ref punchVel, dt);
            Spring(ref dip, ref dipVel, dt, 140f, 15f);

            if (vSeat != null && vBuggy != null)
            {
                ApplyVehicleYaw();
                // The view stays level-ish: it takes a third of the body's roll, and bumps dip it.
                Vector3 f = Vector3.ProjectOnPlane(vBuggy.transform.forward, Vector3.up).normalized;
                float bodyRoll = f.sqrMagnitude > 0.5f ? Vector3.SignedAngle(Vector3.up, vBuggy.transform.up, f) : 0f;
                roll = Mathf.Clamp(bodyRoll, -60f, 60f) * 0.33f;
                cameraPivot.localPosition = new Vector3(0f, vSeat.EyeAbove + dip, 0f);
                ApplyPitch();

                float bump = -Mathf.Clamp(vBuggy.SuspensionSpeed * 0.03f, -0.12f, 0.12f) * Settings.ShakeIntensity;
                vDip = Mathf.Lerp(vDip, bump, 1f - Mathf.Exp(-14f * dt));
                Vector3 wp = cameraPivot.position;
                if (!vLagInit) { vLagY = wp.y; vLagVel = 0f; vLagInit = true; }
                vLagY = Mathf.SmoothDamp(vLagY, wp.y, ref vLagVel, 0.06f); // small lag so bumps reach the head a moment late
                wp.y = vLagY + vDip;
                cameraPivot.position = wp;

                float targetFov = 6f * Mathf.Clamp01(Mathf.Abs(vBuggy.ForwardSpeed) / vBuggy.TopSpeed);
                vFov = Mathf.Lerp(vFov, targetFov, 1f - Mathf.Exp(-3f * dt));
                ApplyFieldOfView();
                return;
            }

            // Walk bob: a dip on each footfall and a sway from foot to foot, bigger when sprinting.
            float speed = movement != null && movement.IsGrounded ? movement.HorizontalSpeed : 0f;
            bobWeight = Mathf.MoveTowards(bobWeight, Mathf.Clamp01(speed / 6f), dt * 5f);
            if (speed > 0.3f) bobPhase += dt * Mathf.Lerp(6.5f, 9.5f, Mathf.Clamp01((speed - 4f) / 3f));
            float strength = Settings.HeadBob * bobWeight; // Settings > Accessibility: 0 = steady camera
            float step = Mathf.Sin(bobPhase);
            Vector3 offset = new Vector3(Mathf.Sin(bobPhase * 0.5f) * 0.022f, -Mathf.Abs(step) * 0.035f, 0f) * strength;
            roll = Mathf.Sin(bobPhase * 0.5f) * 0.45f * strength;

            float eye = movement != null ? movement.EyeHeight : cameraPivot.localPosition.y;
            cameraPivot.localPosition = new Vector3(offset.x, eye + offset.y + dip, 0f);
            ApplyPitch();
        }

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            if (movement != null) movement.Landed += OnLanded;
            cam = GetComponentInChildren<Camera>();
            if (cameraPivot == null && cam != null) cameraPivot = cam.transform;
            if (cameraPivot == null)
            {
                Debug.LogError("PlayerLook: no camera found. Make the camera a child of the Player.", this);
                enabled = false;
                return;
            }

            InputActionAsset actions = InputSystem.actions;
            if (actions == null)
            {
                Debug.LogError("PlayerLook: no project-wide input actions found.", this);
                enabled = false;
                return;
            }

            lookAction = actions.FindAction("Player/Look", throwIfNotFound: true);
            actions.FindActionMap("Player", throwIfNotFound: true).Enable();
        }

        private void Update()
        {
            ApplyFieldOfView();

            // Scenes without the game HUD (e.g. TestRange) manage the cursor here.
            if (Hud.Instance == null) HandleCursorLockWithoutHud();

            if (!UIState.CursorNeeded && Cursor.lockState == CursorLockMode.Locked)
            {
                HandleSensitivityKeys();

                // Mouse delta is already "pixels moved this frame", so no Time.deltaTime here.
                Vector2 delta = lookAction.ReadValue<Vector2>() * (Settings.MouseSensitivity / Zoom);
                if (vSeat != null) vYaw += delta.x;
                else transform.Rotate(0f, delta.x, 0f, Space.Self);
                pitch += Settings.InvertY ? delta.y : -delta.y;
            }
            if (vSeat != null) ApplyVehicleYaw();

            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 3f);
            ApplyPitch();
        }

        /// <summary>Scope magnification, 1 = none: narrows the view and slows the mouse to match (WeaponController.Scope).</summary>
        public float Zoom { get; set; } = 1f;
        /// <summary>The gun's drift while aiming through a scope, in degrees (x = right, y = up). It moves where you aim.</summary>
        public Vector2 AimSway { get; set; }

        private void ApplyFieldOfView()
        {
            if (cam == null) return;
            float fov = Settings.FieldOfView + vFov;
            cam.fieldOfView = Zoom <= 1f ? fov : 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / Zoom) * Mathf.Rad2Deg;
        }

        /// <summary>Weapon recoil: x = sideways kick, y = upward kick, in degrees.</summary>
        public void AddRecoil(Vector2 kick)
        {
            pitch -= kick.y;
            transform.Rotate(0f, kick.x, 0f, Space.Self);
            ApplyPitch();
        }

        /// <summary>Screen shake for big hits (0 to 1), scaled by the shake-intensity setting (0 = off).</summary>
        public void Shake(float amount)
        {
            shake = Mathf.Max(shake, Mathf.Clamp01(amount) * Settings.ShakeIntensity);
        }

        public void ResetPitch() => SetPitch(0f);

        /// <summary>Look up (negative) or down (positive), in degrees.</summary>
        public void SetPitch(float degrees)
        {
            pitch = degrees;
            ApplyPitch();
        }

        private void ApplyPitch()
        {
            pitch = Mathf.Clamp(pitch, -maxLookAngle, maxLookAngle);
            float s = shake * shake * 4f;
            var jitter = new Vector3(Random.Range(-s, s), Random.Range(-s, s), Random.Range(-s, s) * 0.5f);
            cameraPivot.localRotation = Quaternion.Euler(pitch + jitter.x + punch - AimSway.y, jitter.y + AimSway.x, jitter.z + roll);
        }

        private static void HandleSensitivityKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            float before = Settings.MouseSensitivity;
            if (keyboard.leftBracketKey.wasPressedThisFrame) Settings.MouseSensitivity = before * 0.9f;
            if (keyboard.rightBracketKey.wasPressedThisFrame) Settings.MouseSensitivity = before * 1.1f;
            if (!Mathf.Approximately(before, Settings.MouseSensitivity))
                Hud.Toast($"Mouse sensitivity: {Settings.MouseSensitivity:0.000}", 1.5f);
        }

        private static void HandleCursorLockWithoutHud()
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
