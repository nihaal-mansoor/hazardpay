using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>One place to reach all of the player's parts.</summary>
    public class PlayerRefs : MonoBehaviour
    {
        private PlayerMovement movement;
        private PlayerLook look;
        private PlayerHealth health;
        private PlayerInventory inventory;
        private PlayerInteractor interactor;
        private WeaponController weapons;
        private PlayerFlashlight flashlight;
        private Camera cam;

        public PlayerMovement Movement => movement != null ? movement : (movement = GetComponent<PlayerMovement>());
        public PlayerLook Look => look != null ? look : (look = GetComponent<PlayerLook>());
        public PlayerHealth Health => health != null ? health : (health = GetComponent<PlayerHealth>());
        public PlayerInventory Inventory => inventory != null ? inventory : (inventory = GetComponent<PlayerInventory>());
        public PlayerInteractor Interactor => interactor != null ? interactor : (interactor = GetComponent<PlayerInteractor>());
        public WeaponController Weapons => weapons != null ? weapons : (weapons = GetComponent<WeaponController>());
        public PlayerFlashlight Flashlight => flashlight != null ? flashlight : (flashlight = GetComponent<PlayerFlashlight>());
        public Camera Camera => cam != null ? cam : (cam = GetComponentInChildren<Camera>());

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
    }
}
