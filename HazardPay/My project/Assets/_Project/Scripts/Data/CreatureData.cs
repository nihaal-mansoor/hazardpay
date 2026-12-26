using UnityEngine;

namespace HazardPay.Data
{
    public enum CreatureRole
    {
        Fodder,
        Runner,
        Ranged,
        Tank,
        Ambusher,
        Swarm,
        Caller,
        Giant,
        Boss,
        Thief,     // steals loot and runs (the Siphon)
        Grazer,    // herd prey that floats away when panicked (the Kiter)
        Camouflage, // ambush predator that takes the ground's colour (the Chameleon)
        Stalker,   // the one that hunts the crew at night (Creatures/Stalker)
        Wild       // an animal of Regions 2 to 5: its SpeciesKit says what it does (Creatures/Species); new roles go at the end
    }

    /// <summary>
    /// One creature's design card in data form (see docs/GDD.md, section 6).
    /// Create via: Assets > Create > Hazard Pay > Creature.
    /// </summary>
    [CreateAssetMenu(fileName = "Creature_", menuName = "Hazard Pay/Creature", order = 2)]
    public class CreatureData : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "New Creature";
        public CreatureRole role;
        public GameObject prefab;

        [Header("Design notes")]
        [TextArea] public string silhouette;
        [TextArea] public string dayBehaviour;
        [TextArea] public string nightBehaviour;
        [Tooltip("The sound or animation that warns players before an attack. The most important field.")]
        [TextArea] public string attackTell;

        [Header("Body (grey-box)")]
        public Color colour = Color.gray;
        public Vector3 bodySize = Vector3.one;

        [Header("Attack")]
        [Min(0.1f)] public float attackRange = 1.5f;
        [Min(0.1f)] public float attackCooldown = 1.2f;
        [Tooltip("Seconds the creature visibly winds up before the hit lands.")]
        [Min(0f)] public float tellDuration = 0.4f;

        [Header("Combat")]
        [Tooltip("Damage taken within 2 seconds that staggers it (stops it and exposes its weak point).")]
        [Min(1f)] public float staggerDamage = 30f;
        [Min(1f)] public float maxHealth = 30f;
        [Min(0f)] public float attackDamage = 10f;
        [Min(0f)] public float moveSpeed = 3.5f;
        [Min(0f)] public float nightSpeedMultiplier = 1.3f;
        [Min(0f)] public float nightAggressionRange = 20f;

        [Header("Spawning")]
        [Tooltip("Only appears at night.")]
        public bool nightOnly;
        [Tooltip("Spawns in groups of this size.")]
        [Min(1)] public int groupSize = 1;

        [Header("Rewards")]
        public ItemData loot;
        [Min(0)] public int lootCount = 1;
        [Min(0)] public int xpReward = 10;

        [Header("Rare variant")]
        [Range(0f, 1f)] public float rareVariantChance = 0.05f;
        public ItemData rareLoot;
        public AudioClip rareVariantCall;
    }
}
