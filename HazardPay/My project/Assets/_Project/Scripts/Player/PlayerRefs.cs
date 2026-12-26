using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>One place to reach all of the player's parts. Also what creatures hunt (the local player).</summary>
    public class PlayerRefs : MonoBehaviour, ICreatureTarget
    {
        private PlayerMovement movement;
        private PlayerLook look;
        private PlayerHealth health;
        private PlayerInventory inventory;
        private PlayerInteractor interactor;
        private WeaponController weapons;
        private PlayerFlashlight flashlight;
        private Camera cam;
        private CharacterController body;
        private int mashCount;

        public PlayerMovement Movement => movement != null ? movement : (movement = GetComponent<PlayerMovement>());
        public PlayerLook Look => look != null ? look : (look = GetComponent<PlayerLook>());
        public PlayerHealth Health => health != null ? health : (health = GetComponent<PlayerHealth>());
        public PlayerInventory Inventory => inventory != null ? inventory : (inventory = GetComponent<PlayerInventory>());
        public PlayerInteractor Interactor => interactor != null ? interactor : (interactor = GetComponent<PlayerInteractor>());
        public WeaponController Weapons => weapons != null ? weapons : (weapons = GetComponent<WeaponController>());
        public PlayerFlashlight Flashlight => flashlight != null ? flashlight : (flashlight = GetComponent<PlayerFlashlight>());
        public Camera Camera => cam != null ? cam : (cam = GetComponentInChildren<Camera>());

        private void OnEnable() => Targets.Add(this);
        private void OnDisable() => Targets.Remove(this);

        private void Update()
        {
            // Mashing E while pinned (counted here so the creature, local or on the host, can read it).
            Keyboard kb = Keyboard.current;
            if (Movement.Pinned && Keys.Down(GameKey.Interact)) mashCount++;
        }

        public void RespawnAt(Transform point)
        {
            var cc = GetComponent<CharacterController>();
            cc.enabled = false;
            transform.SetPositionAndRotation(point.position, point.rotation);
            cc.enabled = true;
            Movement.ResetVelocity();
            Look.ResetPitch();
            Health.RestoreFull();
        }

        // ---------- ICreatureTarget ----------

        public Transform Transform => transform;
        public bool Alive => Health.IsAlive;
        public Vector3 EyePosition => Camera.transform.position;
        public bool LampOn => Flashlight.IsOn;
        public bool Crouching => Movement.IsCrouching;
        public bool Sprinting => Movement.IsSprinting;
        public float Speed => Movement.HorizontalSpeed;
        public int LootValue => Inventory.SellableValue;
        public bool HandsFull => Inventory.HandsFull;
        public int MashCount => mashCount;
        public Collider Body => body != null ? body : (body = GetComponent<CharacterController>());
        public ulong ClientId => Networking.Net.LocalId;
        public bool QuietSteps => GameManager.Instance != null && GameManager.Instance.Wears(WornGear.QuietBoots);

        public bool Pinned
        {
            get => Movement.Pinned;
            set => Movement.Pinned = value;
        }

        public void Hurt(float damage, Vector3 impulse, float shake)
        {
            Health.TakeDamage(damage);
            PostFx.Instance?.Hurt(Mathf.Clamp01(damage / 30f));
            if (impulse.sqrMagnitude > 0.01f) Hud.DamageFrom(-impulse); // where it came from (the red arc around the crosshair)
            if (impulse.sqrMagnitude > 0f) Movement.AddImpulse(impulse);
            if (shake > 0f) Look.Shake(shake);
        }

        public void Shake(float amount) => Look.Shake(amount);

        public void Grabbed(bool on)
        {
            Movement.Pinned = on;
            if (!on) return;
            Look.Shake(0.6f);
            Sfx.Play2D(Sfx.Grab);
            Hud.Toast("PINNED! Mash E to break free, or kick it (V).", 3f);
        }

        public Vector3 ViewForward => Camera.transform.forward;

        public CrewTask Task
        {
            get
            {
                if (Vehicles.Buggy.LocalSeated) return CrewTask.Riding;
                World.Interactable target = Interactor.Target;
                bool pumping = Vehicles.FuelPump.Instance != null && Vehicles.FuelPump.Instance.Filling;
                bool working = Interactor.HoldProgress > 0f;
                if (pumping || (working && (target is Vehicles.FuelPump || target is Vehicles.BuggyService))) return CrewTask.Refuelling;
                if (working) return CrewTask.Loading;
                if (!PlayerCarry.LocalActive) return HandsFull ? CrewTask.Carrying : CrewTask.None;
                Vehicles.Buggy b = Vehicles.Buggy.Instance;
                return b != null && Vector3.Distance(b.transform.position, transform.position) < 4.5f ? CrewTask.Loading : CrewTask.Carrying;
            }
        }

        public void StalkerPin(bool on, float window)
        {
            if (on) StalkerVictim.Instance.Begin(window);
            else StalkerVictim.Instance.Release();
        }

        public void SpendFlare() => Inventory.TakeFromQuickSlot(ItemKind.Flare);

        public void Steal(Creature thief)
        {
            if (!Inventory.StealOne(out ItemData item, out int value)) return;
            thief.AddStolen(item, 1, value, true);
            Look.Shake(0.25f);
            Hud.Toast($"A Siphon snatched your <color=#FFC640>{item.displayName}</color>! Kill it to get it back.", 4f);
        }
    }
}
