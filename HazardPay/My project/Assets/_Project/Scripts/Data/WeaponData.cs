using UnityEngine;

namespace HazardPay.Data
{
    /// <summary>
    /// Stats for one weapon. Create via: Assets > Create > Hazard Pay > Weapon.
    /// </summary>
    [CreateAssetMenu(fileName = "Weapon_", menuName = "Hazard Pay/Weapon", order = 1)]
    public class WeaponData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "New Weapon";
        [Tooltip("What kind of weapon it is, e.g. \"Sidearm\".")]
        public string typeName = "Weapon";
        [Tooltip("One short line for the store and the bag.")]
        public string blurb = "";
        [Tooltip("Which planet's store first sells it (1 = the first planet).")]
        [Min(1)] public int planet = 1;
        public Sprite icon;
        public GameObject viewModelPrefab;

        [Header("Shop")]
        [Min(0)] public int price;

        [Header("Damage")]
        public bool isMelee;
        [Min(0f)] public float damage = 10f;
        [Min(1f)] public float weakPointMultiplier = 2f;
        [Tooltip("Melee only: multiplier when hitting a creature from behind.")]
        [Min(1f)] public float backstabMultiplier = 2f;
        [Min(0.5f)] public float range = 100f;

        [Header("Firing")]
        [Tooltip("Rounds per minute (or swings per minute for melee).")]
        [Min(1f)] public float fireRate = 400f;
        public bool automatic;
        [Min(0)] public int magazineSize = 12;
        [Min(0f)] public float reloadSeconds = 1.5f;
        [Min(0)] public int ammoCostPerRound = 1;

        [Header("Projectiles, noise and organs (BUILD-PLAN N1)")]
        [Tooltip("Ammunition item; empty = .38 rounds.")]
        public ItemData ammoItem;
        [Tooltip("Fires a real projectile with drop instead of a hitscan ray.")]
        public bool projectile;
        [Min(1f)] public float projectileSpeed = 70f;
        [Tooltip("How far a shot carries to creatures' ears; 0 = a gunshot (40 m).")]
        [Min(0f)] public float noiseRadius;
        [Tooltip("No muzzle flash, smoke or casing when fired.")]
        public bool quiet;
        [Tooltip("Chance that a torso or head hit bursts an organ.")]
        [Range(0f, 1f)] public float organBurstChance = 0.25f;

        [Header("Melee swing timing (seconds)")]
        [Tooltip("Anticipation: pulling the blade back.")]
        [Min(0.02f)] public float swingWindUp = 0.13f;
        [Tooltip("The fast arc across the view. The hit lands mid-way.")]
        [Min(0.02f)] public float swingStrike = 0.09f;
        [Tooltip("Follow-through and settle back to the guard.")]
        [Min(0.05f)] public float swingRecover = 0.3f;

        [Header("Accuracy (Counter-Strike-like)")]
        [Tooltip("Spread in degrees while standing still. 0 = first shot perfectly accurate.")]
        [Min(0f)] public float baseSpread;
        [Tooltip("Extra spread in degrees at full running speed.")]
        [Min(0f)] public float movingSpread = 4f;
        [Tooltip("Learnable recoil: camera kick per consecutive shot (x = yaw, y = pitch), in degrees.")]
        public Vector2[] recoilPattern = new Vector2[0];
        [Min(0f)] public float recoilResetSeconds = 0.4f;

        [Header("Scope and bolt")]
        [Tooltip("Zoom when the scope is up; 0 = no scope.")]
        [Min(0f)] public float scopeZoom;
        [Tooltip("The scope's second zoom, on the mouse wheel; 0 = none.")]
        [Min(0f)] public float scopeZoomFar;
        [Tooltip("The bolt is worked by hand after every shot.")]
        public bool boltAction;

        [Header("Carrying")]
        [Min(0f)] public float weight = 1f;

        /// <summary>Seconds between shots, derived from fireRate.</summary>
        public float SecondsPerShot => 60f / fireRate;
    }
}
