using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>Looks for something to interact with in front of the camera; E uses it.</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        private const float Range = 3f;
        private PlayerRefs refs;

        public string CurrentPrompt { get; private set; }

        private void Awake() => refs = GetComponent<PlayerRefs>();

        private void Update()
        {
            CurrentPrompt = null;
            if (UIState.AnyMenuOpen || !refs.Health.IsAlive) return;

            Transform cam = refs.Camera.transform;
            if (!Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, Range,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return;

            Interactable target = hit.collider.GetComponentInParent<Interactable>();
            if (target == null) return;

            CurrentPrompt = target.GetPrompt(refs);
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) target.Interact(refs);
        }
    }
}
