using System;
using UnityEngine;

namespace HazardPay.Data
{
    [Serializable]
    public class SpawnEntry
    {
        public CreatureData creature;
        [Tooltip("Relative chance during dawn and day. 0 = never.")]
        [Min(0f)] public float dayWeight = 1f;
        [Tooltip("Relative chance during dusk and night. 0 = never.")]
        [Min(0f)] public float nightWeight = 1f;
    }

    /// <summary>
    /// One planet on the star map. Create via: Assets > Create > Hazard Pay > Planet.
    /// </summary>
    [CreateAssetMenu(fileName = "Planet_", menuName = "Hazard Pay/Planet", order = 3)]
    public class PlanetData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "New Planet";
        [Tooltip("Order on the ladder: 1 = starting planet.")]
        [Min(1)] public int ladderIndex = 1;
        [Tooltip("Name of the scene loaded when the ship lands here.")]
        public string sceneName;
        [TextArea] public string terminalDescription;

        [Header("Look")]
        public Color primaryColour = Color.gray;
        public Color secondaryColour = Color.black;

        [Header("Travel and unlocks")]
        [Min(0)] public int travelCost;
        [Tooltip("Appears in the terminal shop the first time the crew lands here.")]
        public WeaponData weaponUnlockedHere;

        [Header("Creatures")]
        public SpawnEntry[] spawnTable = Array.Empty<SpawnEntry>();
        [Tooltip("Max creatures alive at once, per player in the crew.")]
        [Min(1)] public int maxAlivePerPlayer = 6;

        [Header("Boss")]
        public CreatureData boss;
        public ItemData bossLure;
        [Min(0)] public int bossLurePrice = 150;
        [Tooltip("The planet whose coordinates the boss kill unlocks. Empty on the final planet.")]
        public PlanetData unlocksPlanet;
    }
}
