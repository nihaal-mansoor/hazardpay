using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>
    /// Finds the best thing to interact with: everything within reach inside a cone in front of the camera,
    /// scored by how close it is to the crosshair and how near it is, with line of sight.
    /// No pixel-perfect aiming needed. Press the Interact key (E by default, Keys.cs), or hold it for things like harvesting.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        private const float Range = 3.5f;
        private const float ConeNear = 40f;  // degrees allowed off-centre when very close
        private const float ConeFar = 14f;   // degrees allowed at full range
        private const float StickyBonus = 0.15f;
        private const float PointedBonus = 0.25f;                 // for what the crosshair is right on
        private const float KeepReach = 0.4f, KeepCone = 8f;      // what you are already looking at stays a little longer

        private const float ReachRound = 1f; // metres: what is narrower doesn't hide a loose thing behind it

        private readonly Collider[] buffer = new Collider[96];
        private readonly RaycastHit[] between = new RaycastHit[16];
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

        /// <summary>The key press in progress has been used: nothing else starts until E is let go.</summary>
        public void WaitForRelease()
        {
            waitForRelease = true;
            HoldProgress = 0f;
        }

        private void Awake() => refs = GetComponent<PlayerRefs>();

        private void Update()
        {
            // Must run before any early return: E released while nothing is targeted (e.g. the carcass you
            // just harvested vanished) still counts, otherwise the next harvest needs a second press.
            if (!Keys.Held(GameKey.Interact)) waitForRelease = false;

            if (UIState.CursorNeeded || !refs.Health.IsAlive || refs.Movement.Pinned)
            {
                SetTarget(null);
                return;
            }

            // Riding the buggy: Vehicles.Buggy handles E (get out), nothing else is within reach.
            if (Vehicles.Buggy.LocalSeated) { SetTarget(null); return; }

            // Carrying the pet: E puts it down (and does nothing else this frame).
            World.ShipPet pet = World.ShipPet.Instance;
            if (pet != null && pet.CarriedByMe)
            {
                SetTarget(null);
                if (Keys.Down(GameKey.Interact)) { pet.PutDownByMe(); waitForRelease = true; }
                return;
            }

            SetTarget(FindBest());
            if (Target == null) return;

            Info = Target.Describe(refs);

            // With your arms full E belongs to what you carry (PlayerCarry): a seat, a screen or a switch must not answer the same press.
            if (PlayerCarry.LocalActive && (PlayerCarry.Local.Place != CarryPlace.None || !PlayerCarry.Local.Item.WantsHeldE(refs)))
            {
                if (Info.Allowed) Info = new InteractionInfo { Title = Info.Title, Action = "", Allowed = false, Reason = "Your hands are full" };
                HoldProgress = 0f;
                return;
            }

            if (Info.HoldSeconds <= 0f)
            {
                if (!Keys.Down(GameKey.Interact) || waitForRelease) return;
                if (Info.Allowed) DoInteract();
                else Deny();
                return;
            }

            // A quick tap on something that also has a hold action (the ship pet: tap = pet it, hold = pick it up).
            if (Keys.Up(GameKey.Interact) && HoldProgress > 0f && HoldProgress < 1f && Info.Allowed && !waitForRelease && Target is IQuickTap quick)
            {
                HoldProgress = 0f;
                string tapTask = Target.TaskName;
                if (quick.Tap(refs) && tapTask != null) InputTracker.CompleteTask(tapTask);
                return;
            }

            // Hold interaction (harvesting).
            if (Keys.Down(GameKey.Interact) && !Info.Allowed && !waitForRelease) Deny();
            if (Keys.Held(GameKey.Interact) && Info.Allowed && !waitForRelease)
            {
                if (HoldProgress == 0f && GameManager.Instance != null && GameManager.Instance.DayCycle.IsNight)
                    Noise.Make(transform.position, Noise.Harvesting);
                // Cutting open a carcass carries on the wind: scavengers come for it (day and night).
                if (Target is Corpse && Time.time >= nextScent)
                {
                    nextScent = Time.time + 1f;
                    Noise.CarcassOpened(Target.transform.position);
                }

                HoldProgress += Time.deltaTime / (Info.HoldSeconds * Settings.HoldTimeScale); // Settings > Accessibility: hold time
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

            Interactable pointed = Pointed(new Ray(origin, forward));

            int n = Physics.OverlapSphereNonAlloc(origin, Range + KeepReach, buffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider extra in Interactable.ExtraColliders)
                if (extra != null && extra.enabled && extra.gameObject.activeInHierarchy && n < buffer.Length) buffer[n++] = extra;
            scores.Clear();

            for (int i = 0; i < n; i++)
            {
                Collider col = buffer[i];
                Interactable it = col.GetComponentInParent<Interactable>();
                if (it == null || !it.isActiveAndEnabled) continue;
                if (it is Carryable carried && carried.IsCarried) continue; // what you hold is not a target

                // The point on this collider closest to where you're aiming.
                Vector3 toCentre = col.bounds.center - origin;
                float reach = it == Target ? Range + KeepReach : Range;
                float along = Mathf.Clamp(Vector3.Dot(toCentre, forward), 0f, reach);
                Vector3 closest = col.ClosestPoint(origin + forward * along);
                Vector3 toPoint = closest - origin;
                float distance = toPoint.magnitude;
                if (distance > reach) continue;

                float angle = distance < 0.05f ? 0f : Vector3.Angle(forward, toPoint);
                float allowed = Mathf.Lerp(ConeNear, ConeFar, distance / Range) + (it == Target ? KeepCone : 0f);
                if (angle > allowed) continue;

                if (distance > 0.1f && Hidden(origin, toPoint / distance, distance - 0.05f, it)) continue;

                float score = angle / allowed + distance / Range * 0.35f;
                if (it == Target) score -= StickyBonus;
                if (it == pointed) score -= PointedBonus;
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

        /// <summary>
        /// What the crosshair is right on: an animal that died against the buggy is the animal, not the buggy, if that is where you look.
        /// The ship's pet and set traps count although they aren't solid.
        /// </summary>
        private static Interactable Pointed(Ray view)
        {
            float nearest = Range;
            Interactable found = null;
            if (Physics.Raycast(view, out RaycastHit hit, Range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                nearest = hit.distance;
                found = hit.collider.GetComponentInParent<Interactable>();
            }
            foreach (Collider extra in Interactable.ExtraColliders)
            {
                if (extra == null || !extra.enabled || !extra.gameObject.activeInHierarchy || !extra.Raycast(view, out hit, nearest)) continue;
                nearest = hit.distance;
                found = extra.GetComponentInParent<Interactable>();
            }
            return found;
        }

        /// <summary>
        /// Something solid stands between the eye and the thing. For what lies loose in the world (bodies, items, the buggy) you reach
        /// round a lamp post or a plant; walls, rocks and the ground hide it. Fixed stations need a clear view.
        /// </summary>
        private bool Hidden(Vector3 eye, Vector3 way, float length, Interactable it)
        {
            if (!Physics.Raycast(eye, way, out RaycastHit first, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (first.collider.GetComponentInParent<Interactable>() == it) return false;
            if (!(it is Carryable || it is WorldItem || it is Vehicles.BuggySeat)) return true;

            int n = Physics.RaycastNonAlloc(eye, way, between, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float own = length;
            for (int i = 0; i < n; i++)
                if (between[i].collider.GetComponentInParent<Interactable>() == it) own = Mathf.Min(own, between[i].distance);
            for (int i = 0; i < n; i++)
            {
                if (between[i].distance >= own) continue;
                Vector3 size = between[i].collider.bounds.size;
                if (size.x > ReachRound || size.z > ReachRound) return true;
            }
            return false;
        }
    }
}
