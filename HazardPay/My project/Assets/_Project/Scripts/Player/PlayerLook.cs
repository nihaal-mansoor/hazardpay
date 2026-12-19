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

        private void Awake()
        {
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
            if (cam != null) cam.fieldOfView = Settings.FieldOfView;

            // Scenes without the game HUD (e.g. TestRange) manage the cursor here.
            if (Hud.Instance == null) HandleCursorLockWithoutHud();

            if (!UIState.CursorNeeded && Cursor.lockState == CursorLockMode.Locked)
            {
                HandleSensitivityKeys();

                // Mouse delta is already "pixels moved this frame", so no Time.deltaTime here.
                Vector2 delta = lookAction.ReadValue<Vector2>() * Settings.MouseSensitivity;
                transform.Rotate(0f, delta.x, 0f, Space.Self);
                pitch += Settings.InvertY ? delta.y : -delta.y;
            }

            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 3f);
            ApplyPitch();
        }

        /// <summary>Weapon recoil: x = sideways kick, y = upward kick, in degrees.</summary>
        public void AddRecoil(Vector2 kick)
        {
            pitch -= kick.y;
            transform.Rotate(0f, kick.x, 0f, Space.Self);
            ApplyPitch();
        }

        /// <summary>Screen shake for big hits (0 to 1). Can be turned off in Settings.</summary>
        public void Shake(float amount)
        {
            if (Settings.ScreenShake) shake = Mathf.Max(shake, Mathf.Clamp01(amount));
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
            cameraPivot.localRotation = Quaternion.Euler(pitch + jitter.x, jitter.y, jitter.z);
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
