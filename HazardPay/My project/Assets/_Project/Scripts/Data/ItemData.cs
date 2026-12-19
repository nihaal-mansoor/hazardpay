using UnityEngine;

namespace HazardPay.Data
{
    public enum ItemKind
    {
        Loot,
        Ammo,
        Medkit,
        Lure
    }

    /// <summary>How an item looks lying on the ground (built in code by WorldItem).</summary>
    public enum ItemShape
    {
        Box,
        Dome,      // carapaces, shells
        Blob,      // glands, pouches, trophies
        Cylinder,  // batteries, canisters
        Coil,      // copper coils
        Brick      // tallow bricks, black boxes
    }

    /// <summary>
    /// Anything a player can pick up, carry and sell: creature loot, trophies, consumables.
    /// Create one via: Assets > Create > Hazard Pay > Item.
    /// Web analogy: a typed config object; each .asset file is one record.
    /// </summary>
    [CreateAssetMenu(fileName = "Item_", menuName = "Hazard Pay/Item", order = 0)]
    public class ItemData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "New Item";
        [TextArea] public string description;
        public Sprite icon;

        [Tooltip("The object that appears in the world when this item is dropped.")]
        public GameObject worldPrefab;

        [Header("Economy")]
        [Min(0)] public int sellValue = 10;

        [Header("Carrying")]
        [Tooltip("Weight slows the carrier down. 0 = weightless.")]
        [Min(0f)] public float weight = 1f;

        [Tooltip("Bag slots one stack of this item takes: 1 small, 2 medium, 4 large.")]
        [Range(1, 4)] public int size = 1;

        [Tooltip("Two-handed items fill both hands: the carrier cannot shoot.")]
        public bool twoHanded;

        [Tooltip("Boss trophies: needs two players to lift. Implies two-handed.")]
        public bool requiresTwoCarriers;

        [Tooltip("How many of this item stack in one backpack slot (ammo, drone parts).")]
        [Min(1)] public int maxStack = 1;

        [Header("Use")]
        public ItemKind kind = ItemKind.Loot;

        [Header("Look (grey-box)")]
        public Color colour = Color.white;
        public bool glows;
        public ItemShape shape = ItemShape.Box;

        /// <summary>Only loot with a value can be sold to the Company.</summary>
        public bool IsSellable => kind == ItemKind.Loot && sellValue > 0;

        private void OnValidate()
        {
            if (requiresTwoCarriers) twoHanded = true;
            if (twoHanded) maxStack = 1;
        }
    }
}
