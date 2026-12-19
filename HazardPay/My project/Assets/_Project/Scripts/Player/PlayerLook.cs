using HazardPay.Core;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>
    /// Mouse look: turning left/right rotates the whole player body,
    /// looking up/down tilts only the camera. [ and ] change sensitivity.
    /// </summary>
    public class PlayerLook : MonoBehaviour
    {
        [Header("Feel")]
        [Tooltip("Degrees turned per pixel of mouse movement.")]
        [SerializeField] private float sensitivity = 0.15f;
        [SerializeField] private bool invertY;
        [SerializeField] private float maxLookAngle = 89f;

        [Header("References")]
        [Tooltip("The camera (or an object holding it). Found automatically if left empty.")]
        [SerializeField] private Transform cameraPivot;

        private const string SensitivityKey = "HazardPay.MouseSensitivity";

        private InputAction lookAction;
        private float pitch;

        private void Awake()
        {
            if (cameraPivot == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }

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
            sensitivity = PlayerPrefs.GetFloat(SensitivityKey, sensitivity);
        }

        private void Update()
        {
            // Scenes without the game HUD (e.g. TestRange) manage the cursor here.
            if (Hud.Instance == null) HandleCursorLockWithoutHud();

            if (UIState.AnyMenuOpen || Cursor.lockState != CursorLockMode.Locked) return;

            HandleSensitivityKeys();

            // Mouse delta is already "pixels moved this frame", so no Time.deltaTime here.
            Vector2 delta = lookAction.ReadValue<Vector2>() * sensitivity;
            transform.Rotate(0f, delta.x, 0f, Space.Self);
            pitch += invertY ? delta.y : -delta.y;
            ApplyPitch();
        }

        /// <summary>Weapon recoil: x = sideways kick, y = upward kick, in degrees.</summary>
        public void AddRecoil(Vector2 kick)
        {
            pitch -= kick.y;
            transform.Rotate(0f, kick.x, 0f, Space.Self);
            ApplyPitch();
        }

        public void ResetPitch()
        {
            pitch = 0f;
            ApplyPitch();
        }

        private void ApplyPitch()
        {
            pitch = Mathf.Clamp(pitch, -maxLookAngle, maxLookAngle);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void HandleSensitivityKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            float before = sensitivity;
            if (keyboard.leftBracketKey.wasPressedThisFrame) sensitivity = Mathf.Max(0.01f, sensitivity * 0.9f);
            if (keyboard.rightBracketKey.wasPressedThisFrame) sensitivity *= 1.1f;
            if (Mathf.Approximately(before, sensitivity)) return;

            PlayerPrefs.SetFloat(SensitivityKey, sensitivity);
            Hud.Toast($"Mouse sensitivity: {sensitivity:0.000}", 1.5f);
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
