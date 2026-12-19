using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>
    /// Finds the best thing to interact with: everything within reach inside a cone in front of the camera,
    /// scored by how close it is to the crosshair and how near it is, with line of sight.
    /// No pixel-perfect aiming needed. Press E, or hold E for things like harvesting.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        private const float Range = 3.5f;
        private const float ConeNear = 40f;  // degrees allowed off-centre when very close
        private const float ConeFar = 14f;   // degrees allowed at full range
        private const float StickyBonus = 0.15f;

        private readonly Collider[] buffer = new Collider[96];
        private readonly Dictionary<Interactable, float> scores = new Dictionary<Interactable, float>();
        private PlayerRefs refs;
        private bool waitForRelease;
        private float nextScent;
        private float nextHarvestSound;

        public Interactable Target { get; private set; }
        public InteractionInfo Info { get; private set; }
        /// <summary>0 to 1 while holding E on a hold interaction.</summary>
        public float HoldProgress { get; private set; }
        /// <summary>True while the player is holding E to harvest (weapons are blocked).</summary>
        public bool IsBusy => HoldProgress > 0f;

        private void Awake() => refs = GetComponent<PlayerRefs>();

        private void Update()
        {
            // Must run before any early return: E released while nothing is targeted (e.g. the carcass you
            // just harvested vanished) still counts, otherwise the next harvest needs a second press.
            Keyboard keys = Keyboard.current;
            if (keys != null && !keys.eKey.isPressed) waitForRelease = false;

            if (UIState.CursorNeeded || !refs.Health.IsAlive || refs.Movement.Pinned)
            {
                SetTarget(null);
                return;
            }

            SetTarget(FindBest());
            if (Target == null) return;

            Info = Target.Describe(refs);
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (Info.HoldSeconds <= 0f)
            {
                if (!kb.eKey.wasPressedThisFrame) return;
                if (Info.Allowed) DoInteract();
                else Deny();
                return;
            }

            // Hold interaction (harvesting).
            if (kb.eKey.wasPressedThisFrame && !Info.Allowed) Deny();
            if (kb.eKey.isPressed && Info.Allowed && !waitForRelease)
            {
                if (HoldProgress == 0f && GameManager.Instance != null && GameManager.Instance.DayCycle.IsNight)
                    Noise.Make(transform.position, Noise.Harvesting);
                // Cutting open a carcass carries on the wind: scavengers come for it (day and night).
                if (Target is Corpse && Time.time >= nextScent)
                {
                    nextScent = Time.time + 1f;
                    Noise.CarcassOpened(Target.transform.position);
                }

                HoldProgress += Time.deltaTime / Info.HoldSeconds;
                if (Time.time >= nextHarvestSound)
                {
                    nextHarvestSound = Time.time + 0.35f;
                    Sfx.Play2D(Sfx.Harvest, 0.5f);
                }

                if (HoldProgress >= 1f)
                {
                    HoldProgress = 0f;
                    waitForRelease = true;
                    DoInteract();
                }
            }
            else
            {
                HoldProgress = 0f;
            }
        }

        private void DoInteract()
        {
            string task = Target.TaskName; // read first: the target may be destroyed by the interaction
            if (Target.Interact(refs) && task != null) InputTracker.CompleteTask(task);
        }

        private void Deny()
        {
            Sfx.Play2D(Sfx.Deny);
            if (!string.IsNullOrEmpty(Info.Reason)) Hud.Toast(Info.Reason, 2.5f);
        }

        private void SetTarget(Interactable next)
        {
            if (next == Target) return;
            if (Target != null) Target.SetHighlighted(false);
            Target = next;
            HoldProgress = 0f;
            if (Target != null)
            {
                Target.SetHighlighted(true);
                InputTracker.BeginTask(); // a task starts when you look at the thing you want to use
            }
        }

        private Interactable FindBest()
        {
            Transform cam = refs.Camera.transform;
            Vector3 origin = cam.position;
            Vector3 forward = cam.forward;

            int n = Physics.OverlapSphereNonAlloc(origin, Range, buffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            scores.Clear();

            for (int i = 0; i < n; i++)
            {
                Collider col = buffer[i];
                Interactable it = col.GetComponentInParent<Interactable>();
                if (it == null || !it.isActiveAndEnabled) continue;

                // The point on this collider closest to where you're aiming.
                Vector3 toCentre = col.bounds.center - origin;
                float along = Mathf.Clamp(Vector3.Dot(toCentre, forward), 0f, Range);
                Vector3 closest = col.ClosestPoint(origin + forward * along);
                Vector3 toPoint = closest - origin;
                float distance = toPoint.magnitude;
                if (distance > Range) continue;

                float angle = distance < 0.05f ? 0f : Vector3.Angle(forward, toPoint);
                float allowed = Mathf.Lerp(ConeNear, ConeFar, distance / Range);
                if (angle > allowed) continue;

                // Line of sight: nothing else between the camera and the object.
                if (distance > 0.1f && Physics.Raycast(origin, toPoint / distance, out RaycastHit hit, distance - 0.05f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Interactable>() != it)
                    continue;

                float score = angle / allowed + distance / Range * 0.35f;
                if (it == Target) score -= StickyBonus;
                if (!scores.TryGetValue(it, out float existing) || score < existing) scores[it] = score;
            }

            Interactable best = null;
            float bestScore = float.MaxValue;
            foreach (KeyValuePair<Interactable, float> pair in scores)
            {
                if (pair.Value >= bestScore) continue;
                bestScore = pair.Value;
                best = pair.Key;
            }
            return best;
        }
    }
}
