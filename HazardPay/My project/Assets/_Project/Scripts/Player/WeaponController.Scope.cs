using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>
    /// The two long guns: the Sniper Rifle's scope (hold the right mouse button, wheel for the second zoom) and its bolt,
    /// worked by hand after every shot, and the poses of both guns.
    /// </summary>
    public partial class WeaponController
    {
        private const float ScopeRaiseSeconds = 0.16f;
        /// <summary>How long after a shot you still see through the scope before the gun comes down.</summary>
        private const float ShotLinger = 0.25f;
        private const float BoltSeconds = 1.05f;
        private const float BoltOpens = 0.5f, BoltCloses = 0.88f;
        /// <summary>Sway in degrees: just raised, settled after standing still for <see cref="SettleSeconds"/>, and extra while moving.</summary>
        private const float SwayStart = 0.4f, SwaySettled = 0.07f, SwayMoving = 0.8f;
        private const float SettleSeconds = 1f;
        /// <summary>Extra spread through the scope at walking speed; standing still it is perfect.</summary>
        private const float ScopedMovingSpread = 3f;
        /// <summary>The scope cuts through haze: this much of the fog is left.</summary>
        private const float ScopedFog = 0.35f;

        private static readonly Vector3 SniperRestPos = new Vector3(0.19f, -0.17f, 0.48f);
        private static readonly Vector3 SniperEyePos = new Vector3(0f, -0.092f, 0.27f);
        private static readonly Vector3 RifleRestPos = new Vector3(0.18f, -0.165f, 0.48f);
        private static readonly Vector3 GripAt = new Vector3(0.005f, -0.07f, -0.035f);
        private static readonly Vector3 BoltKnob = new Vector3(0.054f, -0.015f, -0.03f);

        private GameObject sniperModel, sniperBody, rifleModel;
        private Light sniperFlash, rifleFlash;
        private Transform sniperEject, rifleEject, sniperBolt, sniperHand;

        private InventoryEntry scopeEntry;
        private bool aimHeld, farZoom, casingDue, boltClosed;
        private float scope, zoomNow = 1f, stillFor, swaySize, boltClock = -1f;

        /// <summary>How much of the scope picture is up, 0 to 1 (drawn by UI/ScopeView).</summary>
        public static float ScopeShown { get; private set; }
        public static float ScopeZoom { get; private set; } = 1f;
        /// <summary>Fog multiplier while looking through the scope (DayCycle).</summary>
        public static float ScopeFog { get; private set; } = 1f;
        /// <summary>The scope is up, or comes back up by itself after the bolt: the mouse wheel is its zoom.</summary>
        public bool Scoping => aimHeld || scope > 0f;
        private bool ThroughScope => scope > 0.85f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetScope() { ScopeShown = 0f; ScopeZoom = 1f; ScopeFog = 1f; }

        private void OnDisable()
        {
            LowerScopeNow();
            ApplyScope();
        }

        private void LowerScopeNow()
        {
            scope = 0f;
            aimHeld = false;
        }

        private void TickScope(float dt)
        {
            PlayerMovement mv = refs.Movement;
            InventoryEntry held = refs.Inventory.HandsFull ? null : refs.Inventory.Selected;
            if (held != scopeEntry)
            {
                scopeEntry = held;
                aimHeld = farZoom = casingDue = false;
                boltClock = -1f;
            }
            TickBolt(dt);

            WeaponData w = held != null && held.IsWeapon && held.Weapon.scopeZoom > 0f ? held.Weapon : null;
            Mouse mouse = Mouse.current;
            bool away = UIState.CursorNeeded || !refs.Health.IsAlive || Spectator.Active || ShipCinematic.Playing;
            if (w == null || mouse == null || away)
            {
                aimHeld = false;
                scope = w == null || away ? 0f : scope;
            }
            else
            {
                if (mouse.rightButton.wasPressedThisFrame) aimHeld = true;
                else if (!mouse.rightButton.isPressed) aimHeld = false;

                bool blocked = mv.IsSprinting || mv.Pinned || StalkerVictim.Active || refs.Interactor.IsBusy || PlayerCarry.LocalActive
                               || !Vehicles.Buggy.CanUseWeapons(refs) || reloading && Time.time > lastShotTime + ShotLinger;
                if (blocked && scope > 0f) aimHeld = false; // press again to raise it
                bool boltWork = boltClock > ShotLinger;     // the bolt only lowers it for a moment
                scope = Mathf.MoveTowards(scope, aimHeld && !blocked && !boltWork ? 1f : 0f, dt / ScopeRaiseSeconds);

                if (Scoping && w.scopeZoomFar > 0f)
                {
                    float wheel = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(wheel) > 0.1f && farZoom != wheel > 0f)
                    {
                        farZoom = wheel > 0f;
                        Sfx.Play2D(Sfx.Empty, 0.25f);
                    }
                }
                float zoom = farZoom ? w.scopeZoomFar : w.scopeZoom;
                zoomNow = scope <= 0f ? zoom : Mathf.MoveTowards(zoomNow, zoom, dt * 30f);
            }
            TickSway(mv, dt);
            ApplyScope();
        }

        private void ApplyScope()
        {
            float through = Mathf.InverseLerp(0.45f, 1f, scope); // the gun reaches the eye first, then the view closes in
            ScopeShown = Mathf.InverseLerp(0.4f, 0.6f, scope);
            ScopeZoom = zoomNow;
            ScopeFog = Mathf.Lerp(1f, ScopedFog, through);
            if (refs == null || refs.Look == null) return;
            refs.Look.Zoom = Mathf.Lerp(1f, zoomNow, through);
            float t = Time.time;
            refs.Look.AimSway = new Vector2(Mathf.Sin(t * 0.83f) + 0.35f * Mathf.Sin(t * 1.9f + 1f), Mathf.Sin(t * 1.42f)) * (swaySize * through);
        }

        /// <summary>The breathing sway: wide when the scope comes up, small once you stand still, smaller still when crouching.</summary>
        private void TickSway(PlayerMovement mv, float dt)
        {
            float speed = Vehicles.Buggy.LocalSeated && Vehicles.Buggy.LocalBuggy != null ? Mathf.Abs(Vehicles.Buggy.LocalBuggy.ForwardSpeed) : mv.HorizontalSpeed;
            bool still = speed < 0.3f && (mv.IsGrounded || Vehicles.Buggy.LocalSeated);
            stillFor = still && scope > 0f ? stillFor + dt : 0f;
            float size = Mathf.Lerp(SwayStart, SwaySettled, Mathf.Clamp01(stillFor / SettleSeconds)) + SwayMoving * Mathf.Clamp01(speed / 5.5f);
            if (mv.IsCrouching) size *= 0.5f;
            size *= Mathf.Lerp(1.8f, 1f, Mathf.Clamp01(mv.Stamina / 60f)); // out of breath
            swaySize = Mathf.Lerp(swaySize, size, 1f - Mathf.Exp(-6f * dt));
        }

        // ---------- The bolt ----------

        private void StartBolt()
        {
            boltClock = 0f;
            casingDue = true;
            boltClosed = false;
        }

        private void TickBolt(float dt)
        {
            if (boltClock < 0f) return;
            boltClock += dt;
            if (casingDue && (boltClock >= BoltOpens || reloading))
            {
                casingDue = false;
                Sfx.Play2D(Sfx.Empty, 0.6f);
                Transform cam = refs.Camera.transform;
                Particles.Casing(sniperEject.position, cam.right * 1.8f + cam.up * 1.5f - cam.forward * 0.3f + refs.Movement.Velocity);
            }
            if (!boltClosed && boltClock >= BoltCloses)
            {
                boltClosed = true;
                Sfx.Play2D(Sfx.Empty, 0.45f);
            }
            if (boltClock > BoltSeconds || reloading) boltClock = -1f;
        }

        /// <summary>A long shot into a hill that is too far away to have a collider.</summary>
        private static bool HitsFarHill(WeaponData w, Vector3 from, Vector3 direction, out Vector3 hill)
        {
            hill = default;
            if (w.range <= LongShot.From) return false;
            float reach = Vehicles.Buggy.WeaponCast(from, direction, out RaycastHit hit, w.range) ? hit.distance - 3f : w.range;
            return LongShot.HitsHill(from, direction, reach, out hill);
        }

        private static float Phase(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        // ---------- Models and poses ----------

        private void BuildLongGuns()
        {
            sniperModel = Group("Sniper", SniperRestPos);
            sniperBody = new GameObject("Body"); // hidden while you look through the scope
            sniperBody.transform.SetParent(sniperModel.transform, false);
            Transform t = sniperBody.transform;
            sniperBolt = GunModels.BuildSniper(t).Find(GunModels.BoltName);
            sniperFlash = FlashLight(Marker(t, "Muzzle", GunModels.SniperMuzzle).gameObject);
            sniperEject = Marker(t, "EjectPort", GunModels.SniperEject);
            sniperHand = Hand(t, GripAt, PistolHandEuler);
            Hand(t, new Vector3(-0.015f, -0.055f, 0.27f), new Vector3(-20f, 10f, 80f), left: true);

            rifleModel = Group("Rifle", RifleRestPos);
            t = rifleModel.transform;
            GunModels.BuildRifle(t);
            rifleFlash = FlashLight(Marker(t, "Muzzle", GunModels.RifleMuzzle).gameObject);
            rifleEject = Marker(t, "EjectPort", GunModels.RifleEject);
            Hand(t, GripAt, PistolHandEuler);
            Hand(t, new Vector3(-0.015f, -0.03f, 0.25f), new Vector3(-20f, 10f, 80f), left: true);
        }

        private static Transform Marker(Transform parent, string name, Vector3 at)
        {
            Transform m = new GameObject(name).transform;
            m.SetParent(parent, false);
            m.localPosition = at;
            return m;
        }

        private void AnimateLongGuns(float kick)
        {
            float down = reloading ? 1f : 0f;
            if (rifleModel.activeSelf)
            {
                rifleModel.transform.localPosition = RifleRestPos + new Vector3(0f, kick * 0.018f - down * 0.07f, -kick * 0.1f);
                rifleModel.transform.localRotation = Quaternion.Euler(-kick * 14f + down * 22f, kick * -2.5f, down * 18f);
            }
            if (!sniperModel.activeSelf) return;

            sniperBody.SetActive(ScopeShown < 0.9f);
            float t = boltClock;
            float lift = Phase(0.25f, 0.4f, t) - Phase(0.88f, 1f, t);
            float back = Phase(0.38f, BoltOpens, t) - Phase(0.72f, BoltCloses, t);
            sniperBolt.localRotation = Quaternion.Euler(0f, 0f, 65f * lift);
            sniperBolt.localPosition = GunModels.SniperBolt + new Vector3(0f, 0f, -0.065f * back);
            if (sniperHand != null)
            {
                Vector3 knob = sniperBody.transform.InverseTransformPoint(sniperBolt.TransformPoint(BoltKnob));
                sniperHand.localPosition = Vector3.Lerp(GripAt, knob + new Vector3(0.012f, -0.01f, 0f), Phase(0.14f, 0.26f, t) - Phase(0.98f, BoltSeconds, t));
            }
            Vector3 rest = SniperRestPos + new Vector3(0f, kick * 0.03f - down * 0.08f, -kick * 0.12f - back * 0.015f);
            Quaternion tilt = Quaternion.Euler(-kick * 13f + down * 20f - lift * 3f, 0f, down * 16f + lift * 12f);
            float toEye = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.55f, scope));
            sniperModel.transform.localPosition = Vector3.Lerp(rest, SniperEyePos, toEye);
            sniperModel.transform.localRotation = Quaternion.Slerp(tilt, Quaternion.identity, toEye);
        }
    }
}
