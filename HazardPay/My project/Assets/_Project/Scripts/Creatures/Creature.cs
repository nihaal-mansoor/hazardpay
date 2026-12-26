using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace HazardPay.Creatures
{
    public enum CreatureVariant
    {
        Normal,
        Armored,
        Frenzied
    }

    /// <summary>Everything about one hit on a creature.</summary>
    public struct HitInfo
    {
        public float Damage;
        public float WeakMultiplier;
        public Collider Collider;
        public Vector3 Point;
        public Vector3 Direction;
        public bool Melee;
        public float StaggerBonus;
        /// <summary>The weapon's chance that this hit bursts an organ (0 = the default 25%).</summary>
        public float BurstChance;
        /// <summary>Who dealt it, for the Record Wall (empty: the player at this machine).</summary>
        public string By;
    }

    /// <summary>
    /// A pack of creatures with a crested leader: killing the leader scatters them. Who may attack is decided by the
    /// per-player attack budget (<see cref="AttackTokens"/>), shared by every pack.
    /// </summary>
    public class CreaturePack
    {
        public readonly List<Creature> Members = new List<Creature>();
        public Creature Leader;

        public bool TryTakeAttackToken(Creature c) => c != null && AttackTokens.TryTake(c, c.Target);

        public void ReleaseToken(Creature c) => AttackTokens.Release(c);
    }

    /// <summary>
    /// Creature behaviour. Senses (sight cone, hearing), tactics (packs circle and take turns, wounded ones
    /// retreat and heal), and attacks with clear wind-ups ("tells") that aim where you WERE, so good movement
    /// dodges them. Weak points open during tells and staggers.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public partial class Creature : MonoBehaviour
    {
        public static readonly List<Creature> Alive = new List<Creature>();
        /// <summary>The creature currently pinning the player, if any.</summary>
        public static Creature Grabbing { get; private set; }

        // New states go at the end: the number is sent to crewmates (NetCreature).
        private enum State { Wander, Investigate, Flee, Retreat, Chase, Circle, Tell, Attack, Recover, Stagger, Ambush, Grab, Burrowed, Watch, Leaving }
        private enum AttackType { Lunge, Charge, TailSwipe, Grab, Slam, Updraft, NeckSweep, Move0, Move1, Move2, Move3 } // Move*: a species' own (SpeciesRules)

        private const int MashToEscape = 6;

        public CreatureData Data { get; private set; }
        public bool IsRare { get; private set; }
        public bool IsDead { get; private set; }
        public float Health { get; private set; }
        public CreatureVariant Variant { get; private set; }
        public CreaturePack Pack { get; set; }
        public bool IsBoss => Data.role == CreatureRole.Boss;
        public int MashesLeft => Mathf.Max(0, MashToEscape - mashCount);
        /// <summary>For debugging and tests.</summary>
        /// <summary>Fighting the player right now (for the pacing director).</summary>
        public bool IsEngaged => state == State.Chase || state == State.Circle || state == State.Tell || state == State.Attack || state == State.Grab;

        public string StateName => state + (state == State.Tell || state == State.Attack ? "/" + attack : "");

        // Parts.
        private NavMeshAgent agent;
        private BoxCollider hitbox;
        private Transform body;
        private Vector3 bodyRest;
        private Renderer[] renderers;
        private Material[] originalMaterials;
        private bool flashing;
        private CreatureRig rig;
        private Vector3 lastPosition;
        private Material flashMaterial;
        private Color baseColour;
        private readonly List<WeakPoint> weakPoints = new List<WeakPoint>();
        private ICreatureTarget player;   // whoever it's hunting (the nearest crewmate)
        private float nextRetarget;
        private int mashStart;

        // State.
        private State state;
        private AttackType attack;
        private float stateUntil, stateStart;
        private float nextWander, nextAttack, nextPath, flashUntil, nextRareCall, flinch;
        private Vector3 flinchDir = Vector3.back; // local, flat: the way the last hit pushed the body
        private bool aggressive;
        private bool aware;
        private float lastSensed = -99f, nextSightCheck;
        private bool sightCache;
        private Vector3 lastKnown;
        private float staggerMeter;
        private bool hasRetreated;
        private Vector3 home;
        private float lastDamaged = -99f;
        private Vector3 attackTarget, attackDir, knock;
        private bool attackLanded;
        private float lungeDistance;
        private float circleAngle, zig;
        private float speedMul = 1f, damageMul = 1f, cooldownMul = 1f, bodyDamageMul = 1f;
        private int mashCount;
        private float nextGrabTick;
        private bool enraged;
        private float nextMinion, nextBurrow;
        private int burrowPhase;
        private Vector3 emergeAt;
        private GameObject warningRing;

        /// <summary>Set just before <see cref="Build"/> to make one creature bigger (a prime lure's boss); used once.</summary>
        public static float NextScale = 1f;
        /// <summary>How much bigger than its kind this one is (1 = normal).</summary>
        public float SizeScale { get; private set; } = 1f;

        private float Radius => Mathf.Max(Data.bodySize.x, Data.bodySize.z) * 0.5f * SizeScale;
        private static GameManager GM => GameManager.Instance;

        // =====================================================================
        // Creation
        // =====================================================================

        public static Creature Build(CreatureData data, Vector3 position, bool rare, bool aggressive, bool ambush,
            CreatureVariant variant, ICreatureTarget player, bool isLeader = false, GameObject replicaRoot = null)
        {
            WorldPalette palette = WorldPalette.Instance;
            float scale = NextScale;
            NextScale = 1f;
            Vector3 size = data.bodySize * (variant == CreatureVariant.Armored ? 1.1f : 1f) * (isLeader ? 1.15f : 1f) * scale;

            // Co-op: the host's creatures are network objects; crewmates build a replica on the same object.
            bool networked = replicaRoot == null && Networking.Net.IsOnline && palette.netCreature != null;
            GameObject root = replicaRoot != null ? replicaRoot : networked ? Instantiate(palette.netCreature) : new GameObject();
            root.name = data.displayName + (rare ? " (Gilded)" : "") + (variant != CreatureVariant.Normal ? $" ({variant})" : "");
            if (replicaRoot == null) root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var hitbox = root.AddComponent<BoxCollider>();
            hitbox.size = size;
            hitbox.center = new Vector3(0f, size.y / 2f, 0f);

            // The physical body: a capsule along the torso (smooth, so you slide around it instead of catching on box
            // corners, and its back is where it looks). Only this collides with the player; the hit box, armour plates
            // and weak points are for shots. A kinematic body makes it a proper moving collider.
            var solidGo = new GameObject("Solid");
            solidGo.transform.SetParent(root.transform, false);
            var solid = solidGo.AddComponent<CapsuleCollider>();
            bool upright = size.y > size.z;
            solid.direction = upright ? 1 : 2;
            solid.radius = Mathf.Min(size.x, upright ? size.z : size.y) * 0.45f;
            solid.height = Mathf.Max(upright ? size.y : size.z * 0.95f, solid.radius * 2f);
            solid.center = new Vector3(0f, upright ? size.y / 2f : Mathf.Max(solid.radius, size.y * 0.5f), 0f);
            if (root.GetComponent<Rigidbody>() == null)
            {
                var rb = root.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = Mathf.Max(size.x, size.z) * 0.45f;
            agent.height = Mathf.Max(0.5f, size.y);
            agent.speed = data.moveSpeed;
            agent.angularSpeed = 540f;
            agent.acceleration = 40f;
            agent.autoBraking = true;
            agent.stoppingDistance = data.attackRange * 0.6f;

            var pivot = new GameObject("Body").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, size.y / 2f, 0f);

            // The body: a low-poly model built in code, animated by CreatureRig (see CreatureModels).
            CreatureLook look = CreatureModels.LookFor(data, variant, rare, isLeader);
            var creature = root.AddComponent<Creature>();
            creature.SizeScale = scale;
            creature.kit = SpeciesKits.For(data);
            CreatureModel model = CreatureModels.Build(data, root.transform, pivot, size, look);
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();

            foreach (WeakSpec w in model.Weak)
            {
                WeakPoint made = MakeWeakPoint(pivot, w.Position, w.Diameter, w.Always, w.Health, w.Colour);
                made.Bladder = w.Bladder;
                creature.weakPoints.Add(made);
            }
            KiterBody kiterBody = root.GetComponent<KiterBody>();
            if (kiterBody != null) kiterBody.Bladder = creature.weakPoints.Find(wp => wp.Bladder);
            BullKiterBody bullBody = root.GetComponent<BullKiterBody>();
            if (bullBody != null)
            {
                bullBody.Owner = creature;
                bullBody.Bladders = creature.weakPoints.ToArray();
            }

            creature.SetUpRules();

            // Armour: invisible colliders over the shell and plates (hits there say ARMOUR).
            foreach ((Vector3 centre, Vector3 box) in model.Armor) Armor(pivot, centre, box);
            if (variant == CreatureVariant.Armored && data.role != CreatureRole.Boss && data.role != CreatureRole.Tank)
            {
                Armor(pivot, new Vector3(0f, size.y * 0.5f + 0.05f, 0f), new Vector3(size.x * 0.9f, 0.12f, size.z * 0.8f));
                Mesh dome = LowPoly.Dome(8, 2);
                PropKit.Piece(pivot, dome, new Vector3(0f, size.y * 0.3f, 0f), new Vector3(size.x * 0.85f, size.y * 0.5f, size.z * 0.75f),
                    new Color(0.36f, 0.37f, 0.4f));
                renderers = root.GetComponentsInChildren<Renderer>();
                renderers = System.Array.FindAll(renderers, r => r.GetComponent<WeakPoint>() == null);
            }

            creature.Init(data, rare, aggressive, ambush, variant, player, pivot, model.Rig, renderers, palette.Get(Color.white, true), look.Main);
            if (replicaRoot != null) creature.MakeReplica();
            else if (networked) creature.ServerSpawn(isLeader);
            if (creature.rules != null) creature.rules.OnBuilt();
            if (replicaRoot == null) creature.AttachBrain(); // Brain v2 for species that have a profile (Creature.Brain.cs)
            if (replicaRoot == null) Created?.Invoke(creature);
            return creature;
        }

        private static void Armor(Transform parent, Vector3 localPos, Vector3 size)
        {
            var go = new GameObject("ArmorPlate");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<BoxCollider>().size = size;
            go.AddComponent<ArmorPlate>();
        }

        private static WeakPoint MakeWeakPoint(Transform parent, Vector3 localPos, float diameter, bool always, float health, Color colour)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "WeakPoint";
            go.GetComponent<MeshFilter>().sharedMesh = LowPoly.Blob(8, 5); // faceted, like everything else
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * diameter;
            var wp = go.AddComponent<WeakPoint>();
            wp.AlwaysExposed = always;
            wp.Health = health;
            wp.Setup(colour);
            return wp;
        }

        private void Init(CreatureData data, bool rare, bool isAggressive, bool ambush, CreatureVariant variant, ICreatureTarget target,
            Transform bodyPivot, CreatureRig creatureRig, Renderer[] parts, Material flash, Color colour)
        {
            Data = data;
            IsRare = rare;
            Variant = variant;
            aggressive = isAggressive;
            player = target;
            body = bodyPivot;
            bodyRest = bodyPivot.localPosition;
            rig = creatureRig;
            renderers = parts;
            originalMaterials = System.Array.ConvertAll(parts, r => r.sharedMaterial);
            lastPosition = transform.position;
            flashMaterial = flash;
            baseColour = colour;
            agent = GetComponent<NavMeshAgent>();
            hitbox = GetComponent<BoxCollider>();
            Transform solidT = transform.Find("Solid");
            solid = solidT != null ? solidT.GetComponent<CapsuleCollider>() : null;
            lastFramePos = transform.position;
            home = transform.position;
            // Shot-only colliders never touch the player; the capsule does (see SetPlayerCollision).
            Collider playerCollider = GM != null && GM.Player != null ? GM.Player.Body : null;
            if (playerCollider != null)
                foreach (Collider c in GetComponentsInChildren<Collider>(true))
                    if (c != solid) Physics.IgnoreCollision(c, playerCollider, true);
            zig = Random.value;

            Health = data.maxHealth;
            if (variant == CreatureVariant.Armored) Health *= 1.4f;
            if (variant == CreatureVariant.Frenzied)
            {
                speedMul = 1.25f;
                damageMul = 1.2f;
                cooldownMul = 0.75f;
            }
            if (IsBoss)
            {
                bodyDamageMul = kit != null ? kit.BodyDamage : data == Content.BullKiter ? 0.5f : 0.35f; // no sacs to break on the Bull Kiter
                nextBurrow = Time.time + 14f;
                nextMinion = Time.time + 10f;
            }

            if (aggressive && player != null)
            {
                aware = true;
                hostile = true;
                awareness = 1f;
                lastSensed = Time.time;
                lastKnown = player.Transform.position;
            }

            SetState(ambush ? State.Ambush : aggressive ? State.Chase : State.Wander);
        }

        private void OnEnable()
        {
            Alive.Add(this);
            Noise.Made += OnNoise;
            Noise.Scent += OnScent;
        }

        private void OnDisable()
        {
            Alive.Remove(this);
            Noise.Made -= OnNoise;
            Noise.Scent -= OnScent;
            if (Grabbing == this) ReleaseGrab(false);
            AttackTokens.Release(this);
            if (warningRing != null) Destroy(warningRing);
        }

        // =====================================================================
        // Main loop
        // =====================================================================

        private void Update()
        {
            if (IsDead || GM == null) return;
            if (replica)
            {
                ReplicaTick();
                return;
            }
            if (GM.State != RunState.Landed)
            {
                if (Grabbing == this) ReleaseGrab(false);
                return;
            }
            if (Airborne) { AirborneTick(Time.deltaTime); return; }
            if (agent.enabled && !agent.isOnNavMesh) return;
            if (Trapped) { TrapTick(Time.deltaTime); return; }

            float dt = Time.deltaTime;
            bool night = GM.DayCycle.IsNight;
            if (state != State.Grab && state != State.Tell && state != State.Attack) Retarget();
            bool playerOk = player != null && player.Alive && !GM.Ship.Contains(player.Transform.position);
            float distance = playerOk ? FlatDistance(player.Transform.position) : 999f;

            if (brain != null) BrainSense(playerOk, distance, night, dt);
            else
            {
                UpdateSenses(playerOk, distance, night, dt);
                TemperamentTick(playerOk, night);
            }
            staggerMeter = Mathf.Max(0f, staggerMeter - Data.staggerDamage * 0.5f * dt);
            ApplyKnockback(dt);
            UpdateVisuals(dt);

            if (IsRare && Time.time >= nextRareCall)
            {
                nextRareCall = Time.time + 3.5f;
                Sfx.PlayAt(Sfx.Rare, transform.position, 1f);
            }

            if (IsBoss && BossTick(playerOk)) return;
            if (rules != null && rules.HostTick(dt, playerOk, distance)) return;
            if (Data.role == CreatureRole.Thief)
            {
                ThiefTick(Data.moveSpeed * speedMul, playerOk, distance);
                return;
            }
            if (LeashTick(playerOk)) return;

            float baseSpeed = Data.moveSpeed * speedMul * (night ? Data.nightSpeedMultiplier : 1f);
            if (!IsBoss && Health < MaxHealth * 0.35f) baseSpeed *= 0.75f; // limping
            if (brain != null && BrainTick(baseSpeed, playerOk, distance, night)) return; // calm-time states are the Brain's

            switch (state)
            {
                case State.Wander: WanderTick(baseSpeed, playerOk, night); break;
                case State.Investigate: InvestigateTick(baseSpeed, playerOk, night); break;
                case State.Flee: FleeTick(baseSpeed); break;
                case State.Retreat: RetreatTick(baseSpeed, playerOk, distance); break;
                case State.Chase: ChaseTick(baseSpeed, playerOk, distance, night); break;
                case State.Circle: CircleTick(baseSpeed, playerOk, distance); break;
                case State.Tell: TellTick(); break;
                case State.Attack: AttackTick(playerOk, distance, dt); break;
                case State.Recover:
                    if (Time.time >= stateUntil) EndRecover();
                    break;
                case State.Stagger:
                    if (Time.time >= stateUntil) EndRecover();
                    break;
                case State.Ambush: AmbushTick(playerOk, distance); break;
                case State.Grab: GrabTick(dt); break;
                case State.Burrowed: BurrowTick(playerOk); break;
                case State.Watch: WatchTick(playerOk, night); break;
            }
        }

        private float MaxHealth => Data.maxHealth * (Variant == CreatureVariant.Armored ? 1.4f : 1f);

        // =====================================================================
        // Signature rules (docs/LEVEL-DESIGN.md, 3.3)
        // =====================================================================

        private float warnStart = -1f;

        /// <summary>Scuttler rule: the smell of a carcass being cut open brings scavengers, ready to fight for it.</summary>
        private void OnScent(Vector3 position)
        {
            if (IsDead || GM == null || GM.State != RunState.Landed) return;
            if (brain != null)
            {
                if (FlatDistance(position) <= Noise.ScentRadius) brain.Scent(position);
                return;
            }
            if (Data.role != CreatureRole.Fodder) return;
            if (state != State.Wander && state != State.Investigate && state != State.Flee && state != State.Watch) return;
            if (FlatDistance(position) > Noise.ScentRadius) return;
            lastKnown = position;
            scentUntil = Time.time + 20f;
            SetState(State.Investigate, 15f);
        }

        /// <summary>
        /// Rustback rule: territorial grazer (docs/DESIGN-V2.md 2.2). It ignores you at a distance; step into its personal
        /// space (8 m by day, 11 m at night) and it rears up and paws the ground (a warning). Back off and it calms down;
        /// stay and it charges. Very close, it charges at once. True while warning.
        /// </summary>
        private bool TerritorialWarning(bool playerOk, bool night)
        {
            if (Data.role != CreatureRole.Tank || hostile || !playerOk || Time.time < calmUntil)
            {
                warnStart = -1f;
                return false;
            }
            float space = night ? NightPersonalSpace : DayPersonalSpace;
            float distance = FlatDistance(player.Transform.position);
            if (warnStart < 0f)
            {
                if (distance > space + 1.5f || !HasLineOfSight()) return false;
                warnStart = Time.time;
                Sfx.PlayAt(Sfx.Roar, transform.position, 0.7f);
            }

            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            Face(player.Transform.position - transform.position);

            if (distance > space + 4f)
            {
                warnStart = -1f; // you backed off
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                return false;
            }
            if ((Time.time - warnStart > 2.2f && distance < space + 0.5f) || distance < space * 0.4f)
            {
                warnStart = -1f;
                BecomeHostile(player.Transform.position, player);
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                SetState(State.Chase);
            }
            return true;
        }

        // ---------- Siphon: the thief ----------

        private readonly List<(ItemData item, int count, int value)> stolen = new List<(ItemData, int, int)>();
        private bool stoleFromPlayer, thiefFleeing;
        private float thiefGiveUpAt, nextThiefLook;
        private Vector3 escapeTo;
        private Component stealTarget;

        /// <summary>
        /// Siphon rule: it goes for loot (your bag if you're carrying any, open carcasses, dropped items), snatches one
        /// thing and runs for its burrow. Kill it and it drops everything; let it get away and the loot is gone.
        /// </summary>
        private void ThiefTick(float speed, bool playerOk, float distance)
        {
            bool carrying = stolen.Count > 0;
            foreach (WeakPoint wp in weakPoints) wp.SetExposed(carrying);

            if (carrying || thiefFleeing)
            {
                agent.speed = speed;
                MoveTo(escapeTo);
                if (Time.time > thiefGiveUpAt || FlatDistance(escapeTo) < 2.5f)
                {
                    if (carrying) Escape();
                    else thiefFleeing = false;
                }
                return;
            }

            if (Time.time >= nextThiefLook)
            {
                nextThiefLook = Time.time + 0.5f;
                stealTarget = null;
                bool playerHasLoot = playerOk && distance < 22f && player.LootValue > 0 && !player.HandsFull;
                if (playerHasLoot) stealTarget = player.Transform;
                else
                {
                    float best = 22f;
                    // Carcasses are physical bodies now; the Siphon ignores them (it takes loose items and what you carry).
                    foreach (WorldItem w in WorldItem.All)
                        if (w != null && w.Item.IsSellable && !w.Item.twoHanded && !GM.Ship.Contains(w.transform.position) && FlatDistance(w.transform.position) < best)
                        { best = FlatDistance(w.transform.position); stealTarget = w; }
                }
                // Without loot to take, it keeps its distance from you.
                if (stealTarget == null && playerOk && distance < 5f) RunFrom(player.Transform.position, 3f);
            }

            if (stealTarget == null)
            {
                agent.speed = speed * 0.45f;
                if (Time.time >= nextWander || Arrived(0.5f)) PickWander();
                return;
            }

            agent.speed = speed;
            Vector3 at = stealTarget.transform.position;
            MoveTo(at);
            if (FlatDistance(at) > (player != null && stealTarget == player.Transform ? 1.4f : 1.3f)) return;

            if (player != null && stealTarget == player.Transform) player.Steal(this); // the loot arrives via AddStolen
            else if (stealTarget is Corpse corpse && corpse.Steal(out ItemData loot, out int count, out int lootValue))
                stolen.Add((loot, count, lootValue));
            else if (stealTarget is WorldItem w && w != null)
            {
                stolen.Add((w.Item, w.Count, w.Value));
                Destroy(w.gameObject);
            }
            else return;

            Sfx.PlayAt(Sfx.Pickup, transform.position, 1f);
            Sfx.PlayAt(Sfx.Hiss, transform.position, 0.6f);
            RunFrom(playerOk ? player.Transform.position : transform.position - transform.forward, 22f);
        }

        /// <summary>Heads for a spot ~40 m away from a threat (its burrow), for up to <paramref name="seconds"/>.</summary>
        private void RunFrom(Vector3 threat, float seconds)
        {
            Vector3 away = transform.position - threat;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            Vector3 target = transform.position + away.normalized * 40f;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 12f, NavMesh.AllAreas)) target = hit.position;
            escapeTo = target;
            thiefGiveUpAt = Time.time + seconds;
            thiefFleeing = true;
            nextPath = 0f;
        }

        /// <summary>It made it to its burrow: whatever it stole is gone.</summary>
        private void Escape()
        {
            if (stoleFromPlayer) Hud.Announce("The Siphon got away with your loot.", 3f);
            stolen.Clear();
            Destroy(gameObject);
        }

        /// <summary>Hunts the nearest crewmate who is alive and outside the ship (checked a few times a second).</summary>
        private void Retarget()
        {
            if (Time.time < nextRetarget) return;
            nextRetarget = Time.time + 0.4f;
            // A director hunt sticks to the crewmate it was sent after while they're out there.
            if (hunter && huntTarget != null && huntTarget.Alive && huntTarget.Transform != null && !GM.Ship.Contains(huntTarget.Transform.position))
            {
                if (player != huntTarget) AttackTokens.Release(this);
                player = huntTarget;
                return;
            }
            ICreatureTarget best = null;
            float bestDistance = float.MaxValue;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || GM.Ship.Contains(t.Transform.position)) continue;
                float d = FlatDistance(t.Transform.position);
                if (d < bestDistance) { bestDistance = d; best = t; }
            }
            if (best != null && best != player)
            {
                AttackTokens.Release(this); // tokens are per player
                player = best;
            }
        }

        /// <summary>Stolen loot arrives here (straight away for the local player, a moment later for a remote one).</summary>
        public void AddStolen(ItemData item, int count, int value, bool fromPlayer)
        {
            if (item == null || IsDead) return;
            stolen.Add((item, count, value));
            stoleFromPlayer |= fromPlayer;
        }

        private void DropStolen()
        {
            if (stolen.Count == 0) return;
            foreach ((ItemData item, int count, int value) in stolen)
                WorldItem.Spawn(item, count, value, transform.position + Vector3.up * 0.6f + Random.insideUnitSphere * 0.3f);
            if (stoleFromPlayer) Hud.Announce("Got it back: the Siphon dropped what it stole.", 3f);
            stolen.Clear();
        }

        // =====================================================================
        // Senses
        // =====================================================================

        /// <summary>
        /// The awareness meter (docs/DESIGN-V2.md 2.2): it fills while the creature can sense you (sight in a 120 degree
        /// cone, your lamp beam on it at night, footsteps of a sprint) and drains when it can't. Crouching slows the fill.
        /// Noise events (gunshots, the breaker) add a jolt in <see cref="OnNoise"/>.
        /// </summary>
        private void UpdateSenses(bool playerOk, float distance, bool night, float dt)
        {
            beamOnMe = false;
            if (!playerOk)
            {
                if (Time.time - lastSensed > 3f) aware = false;
                DrainAwareness(night, dt);
                return;
            }

            float sight = IsBoss ? 999f : night ? (player.LampOn ? NightSightLampOn : NightSightLampOff) : DaySight;
            if (state == State.Ambush) sight = 7f;
            sight *= Conditions.SightMultiplier;

            bool seen = false;
            if (distance < sight)
            {
                Vector3 to = player.Transform.position - transform.position;
                bool inCone = distance < 3f || IsBoss || Data.role == CreatureRole.Ambusher || Vector3.Angle(transform.forward, to) < ViewHalfAngle;
                seen = inCone && HasLineOfSight();
            }

            float fill = seen ? (night ? 0.6f : 0.5f) : 0f;
            if (night && !IsBoss && state != State.Ambush && LampBeamOnMe(distance))
            {
                beamOnMe = true; // the lamp is a trade-off: you see, and you're seen
                fill += 0.4f;
            }
            if (player.Sprinting && distance < SprintHearing * Senses.StepCarry(player) && state != State.Ambush) fill += 0.25f * (night ? 1.5f : 1f);

            if (fill > 0f)
            {
                if (player.Crouching) fill *= 0.4f;
                if (Time.time >= calmUntil) awareness = Mathf.Min(1f, awareness + fill * dt * SenseScale);
                aware = true;
                lastSensed = Time.time;
                lastKnown = player.Transform.position;
            }
            else DrainAwareness(night, dt);

            if (aware && Time.time - lastSensed > 8f) aware = false;
        }

        private void DrainAwareness(bool night, float dt) =>
            awareness = Mathf.Max(0f, awareness - (night ? 0.1f : 0.15f) * dt);

        private bool HasLineOfSight()
        {
            if (Time.time < nextSightCheck) return sightCache;
            nextSightCheck = Time.time + 0.2f;

            Vector3 eye = transform.position + Vector3.up * Mathf.Max(0.5f, Data.bodySize.y * 0.8f);
            Vector3 target = player.EyePosition;
            Vector3 dir = target - eye;
            sightCache = !Physics.Raycast(eye, dir.normalized, out RaycastHit hit, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                         || hit.collider.GetComponentInParent<PlayerRefs>() != null
                         || hit.collider.transform.IsChildOf(transform);
            return sightCache;
        }

        private void OnNoise(Vector3 position, float radius)
        {
            if (IsDead || state == State.Burrowed || GM == null || GM.State != RunState.Landed) return;
            if (FlatDistance(position) > radius) return;
            if (state == State.Ambush)
            {
                // Pipe Lurker rule: it listens. Loud noise nearby wakes it up.
                if (FlatDistance(position) > radius * 0.6f) return;
                Sfx.PlayAt(Sfx.Hiss, transform.position, 1f);
                aware = true;
                lastKnown = position;
                SetState(State.Chase);
                return;
            }
            if (brain != null)
            {
                brain.Hear(position, radius);
                return;
            }
            bool night = GM.DayCycle.IsNight;
            float heardAt = FlatDistance(position);
            // Heard: a jolt of awareness, bigger the closer it was (x1.5 at night).
            if (Time.time >= calmUntil && Data.role != CreatureRole.Thief)
                awareness = Mathf.Min(1f, awareness + Mathf.Lerp(0.8f, 0.3f, heardAt / radius) * (night ? 1.5f : 1f) * SenseScale);

            if (Data.role == CreatureRole.Tank && radius >= Noise.Gunshot && heardAt < 18f)
            {
                // Rustback rule: territorial. Gunfire near its heap sets it off.
                BecomeHostile(position, null);
            }

            lastKnown = position;

            if (Data.role == CreatureRole.Fodder && !night && !hostile)
            {
                if (state == State.Wander || state == State.Investigate || state == State.Watch) Flee(4f);
                return;
            }
            if (state == State.Wander || state == State.Investigate || state == State.Watch) SetState(State.Investigate, 10f);
        }

        /// <summary>Hostile right now: hunting, provoked, or a species that always fights (boss, Pipe Lurker).</summary>
        private bool WantsToFight(bool night) =>
            IsBoss || Data.role == CreatureRole.Ambusher || hostile || hunter;

        // =====================================================================
        // States
        // =====================================================================

        private void WanderTick(float speed, bool playerOk, bool night)
        {
            if (Sleeping && !aware)
            {
                // Asleep: no wandering. Waking is the awareness meter filling (slowly) or being provoked.
                agent.speed = 0f;
                return;
            }
            if (Fierce && night && aware && playerOk) BecomeHostile(player.Transform.position, player);
            agent.speed = speed * 0.5f;
            if (TerritorialWarning(playerOk, night)) return;
            if (playerOk && (hunter || (aware && WantsToFight(night))))
            {
                SetState(State.Chase);
                return;
            }
            if (playerOk && AlertReaction(night)) return;
            if (KeepOutOfLight()) return;
            if (Time.time >= nextWander || Arrived(0.5f)) PickWander();
        }

        private void InvestigateTick(float speed, bool playerOk, bool night)
        {
            agent.speed = speed * 0.8f;
            if (playerOk && aware && Time.time - lastSensed < 0.5f && (WantsToFight(night) || Time.time < scentUntil))
            {
                // Scuttler rule: scavengers drawn by the smell of a carcass come ready to fight for it.
                if (Time.time < scentUntil) BecomeHostile(player.Transform.position, player);
                SetState(State.Chase);
                return;
            }
            if (playerOk && Time.time >= scentUntil && AlertReaction(night)) return;
            MoveTo(lastKnown);
            if (Time.time >= stateUntil || (Arrived(1f) && FlatDistance(lastKnown) < 2f))
                SetState(State.Wander);
        }

        private void Flee(float seconds)
        {
            SetState(State.Flee, seconds);
            nextPath = 0f;
        }

        private void FleeTick(float speed)
        {
            agent.speed = speed * 1.4f;
            if (Time.time >= stateUntil)
            {
                SetState(State.Wander);
                return;
            }
            if (Time.time < nextPath) return;
            nextPath = Time.time + 1f;
            Vector3 threat = player != null ? player.Transform.position : lastKnown;
            Vector3 away = transform.position - threat;
            away.y = 0f;
            SetDestinationNear(transform.position + away.normalized * 10f, 5f);
        }

        private void RetreatTick(float speed, bool playerOk, float distance)
        {
            agent.speed = speed * 1.3f;

            // Out of combat for a while: heal.
            if (Time.time - lastDamaged > 3f)
            {
                Health = Mathf.Min(MaxHealth, Health + MaxHealth * 0.12f * Time.deltaTime);
                if (Health >= MaxHealth * 0.8f)
                {
                    if (Data.role == CreatureRole.Ambusher && FlatDistance(home) < 3f) SetState(State.Ambush);
                    else SetState(State.Wander);
                    return;
                }
            }

            // Cornered: fight back.
            if (playerOk && distance < 4f && Time.time - lastDamaged > 1f)
            {
                SetState(State.Chase);
                return;
            }

            if (Time.time < nextPath) return;
            nextPath = Time.time + 1f;
            if (Data.role == CreatureRole.Ambusher) SetDestinationNear(home, 3f);
            else if (player != null)
            {
                Vector3 away = transform.position - player.Transform.position;
                away.y = 0f;
                SetDestinationNear(transform.position + away.normalized * 15f, 6f);
            }
        }

        private void ChaseTick(float speed, bool playerOk, float distance, bool night)
        {
            if (!playerOk)
            {
                // Everyone's aboard (or down): residents lose interest; a hunt waits out there for a while.
                if (hunter) SetState(State.Wander);
                else GiveUp(4f);
                return;
            }
            if (Time.time - lastSensed > (hunter ? HuntPatience : 8f))
            {
                if (hunter)
                {
                    EndHunt();
                    return;
                }
                hostile = false; // lost you: it goes to look where you were, wary
                awareness = Mathf.Min(awareness, 0.6f);
                SetState(State.Investigate, 8f);
                return;
            }
            if (!WantsToFight(night) && distance > 10f)
            {
                SetState(State.Wander);
                return;
            }

            agent.speed = speed * 1.15f * (enraged ? 1.3f : 1f);
            bool ready = Time.time >= nextAttack;
            Vector3 playerPos = player.Transform.position;

            // The attack budget (docs/DESIGN-V2.md 2.3): close in only with a token; the rest stalk at 6-10 m.
            // Lone Scuttlers at night stalk at 8-12 m and only bite if you turn your back or carry meat.
            if (NeedsToken)
            {
                // Lone creatures won't follow you into a flare's light or the ship's floodlit ring: they wait at the edge.
                if (ForbiddenLight(playerPos) && distance < 16f)
                {
                    EnterCircle();
                    return;
                }
                float range = Data.role == CreatureRole.Tank ? 21f : 9f;
                if (distance < range)
                {
                    bool mayBite = !IsStalker(night) || BiteAllowed();
                    if (!mayBite || Time.time < tokenReadyAt || !AttackTokens.TryTake(this, player))
                    {
                        EnterCircle();
                        return;
                    }
                }
                else if (distance > range + 4f) AttackTokens.Release(this);
            }

            if (rules != null && rules.Chase(playerPos, distance, ready)) return;
            switch (Data.role)
            {
                case CreatureRole.Wild: WildChase(playerPos, distance, ready); break;

                case CreatureRole.Fodder:
                    if (ready && distance <= 3.2f && HasLineOfSight()) StartTell(AttackType.Lunge, Data.tellDuration);
                    else MoveTo(distance > 4f ? playerPos + ZigZag(playerPos) : playerPos);
                    break;

                case CreatureRole.Tank:
                {
                    Vector3 to = playerPos - transform.position;
                    bool behind = Vector3.Angle(transform.forward, to) > 110f;
                    if (ready && behind && distance < 3.2f) StartTell(AttackType.TailSwipe, 0.5f);
                    else if (ready && distance >= 4.5f && distance <= 20f && HasLineOfSight()) StartTell(AttackType.Charge, Data.tellDuration);
                    else if (ready && distance < 2.8f) StartTell(AttackType.Lunge, 0.6f);
                    else MoveTo(playerPos);
                    break;
                }

                case CreatureRole.Ambusher:
                    if (ready && distance <= 4.5f && HasLineOfSight()) StartTell(AttackType.Grab, Data.tellDuration);
                    else MoveTo(playerPos);
                    break;

                case CreatureRole.Camouflage:
                    if (ready && distance <= 3.5f && HasLineOfSight()) StartTell(AttackType.Lunge, Data.tellDuration);
                    else MoveTo(playerPos);
                    break;

                case CreatureRole.Boss:
                    if (kit != null) WildChase(playerPos, distance, ready);
                    else if (IsBullKiter) BullKiterChase(playerPos, distance, ready);
                    else if (Time.time >= nextBurrow && distance > 4f) StartBurrow();
                    else if (ready && distance <= 6f) StartTell(AttackType.Slam, Data.tellDuration);
                    else MoveTo(playerPos);
                    break;
            }
        }

        private Vector3 ZigZag(Vector3 target)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, to.normalized);
            return side * Mathf.Sin(Time.time * 3f + zig * 10f) * 2.5f;
        }

        /// <summary>Stalking: circles you without a token, growling, and takes the next free one.</summary>
        private void CircleTick(float speed, bool playerOk, float distance)
        {
            if (!playerOk)
            {
                if (hunter) SetState(State.Wander);
                else GiveUp(4f);
                return;
            }
            bool night = GM.DayCycle.IsNight;
            if (Time.time - lastSensed > (hunter ? HuntPatience : 8f) || !WantsToFight(night))
            {
                SetState(State.Chase); // the chase decides whether it lost you
                return;
            }
            bool stalker = IsStalker(night);
            float ring = (stalker ? 10f : 8f) + Mathf.Sin(Time.time * 0.6f + zig * 6f) * 2f; // 8-12 m or 6-10 m
            agent.speed = speed * (stalker ? 0.7f : 0.85f);
            circleAngle += Time.deltaTime * (stalker ? 16f : 26f) * (zig > 0.5f ? 1f : -1f);
            Vector3 around = player.Transform.position + Quaternion.Euler(0f, circleAngle, 0f) * Vector3.forward * ring;
            bool lit = ForbiddenLight(player.Transform.position);
            if (!KeepOutOfLight())
            {
                if (!ForbiddenLight(around)) MoveTo(around);
                else if (agent.enabled && agent.isOnNavMesh) agent.ResetPath(); // hold at the edge of the light
            }

            if (Time.time >= nextGrowl)
            {
                nextGrowl = Time.time + Random.Range(3f, 5f);
                Sfx.PlayAt(Data.role == CreatureRole.Tank ? Sfx.Charge : Sfx.Tell, transform.position, 0.3f);
            }

            if (distance > ring + 6f && !lit)
            {
                SetState(State.Chase); // fell behind: close in again (the chase re-checks the token)
                return;
            }
            bool mayBite = (!stalker || BiteAllowed()) && !lit;
            if (mayBite && Time.time >= nextAttack && Time.time >= tokenReadyAt && AttackTokens.TryTake(this, player)) SetState(State.Chase);
        }

        private void EnterCircle()
        {
            Vector3 from = transform.position - player.Transform.position;
            circleAngle = Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
            if (state != State.Circle) nextGrowl = Time.time + Random.Range(0.5f, 2f);
            SetState(State.Circle);
        }

        private void AmbushTick(bool playerOk, float distance)
        {
            // Pipe Lurker rule: it listens for footsteps. Crouch-walking past keeps it asleep; sprinting wakes it from afar.
            if (!playerOk) return;
            float hearing = player.Crouching ? 2.2f : Mathf.Max(3f, (player.Sprinting ? 12f : player.Speed > 0.5f ? 7f : 3f) * Senses.StepCarry(player));
            if (distance > hearing) return;
            Sfx.PlayAt(Sfx.Hiss, transform.position, 1f);
            if (distance <= 4.5f) StartTell(AttackType.Grab, Data.tellDuration);
            else SetState(State.Chase);
        }

        // =====================================================================
        // Attacks: tell (wind-up) -> attack -> recover
        // =====================================================================

        private void StartTell(AttackType type, float duration)
        {
            // Fairness rule (Brain v2): no strike without 1 s of visible tell this episode, unless touched or shot.
            if (brain != null && !brain.Awareness.MayStrike)
            {
                BrainDemandTell();
                return;
            }
            attack = type;
            attackTarget = player.Transform.position; // Locked now: move and it misses.
            attackDir = attackTarget - transform.position;
            attackDir.y = 0f;
            attackDir = attackDir.sqrMagnitude > 0.01f ? attackDir.normalized : transform.forward;

            switch (type)
            {
                case AttackType.Lunge: Sfx.PlayAt(Sfx.Tell, transform.position, 1f); break;
                case AttackType.Charge:
                    Sfx.PlayAt(Sfx.Charge, transform.position, 1f);
                    break;
                case AttackType.TailSwipe:
                case AttackType.Grab: Sfx.PlayAt(Sfx.Hiss, transform.position, 1f); break;
                case AttackType.Slam: Sfx.PlayAt(Sfx.Roar, transform.position, 0.8f); break;
                case AttackType.Updraft: Sfx.PlayAt(Sfx.Charge, transform.position, 1f); Sfx.PlayAt(Sfx.Hiss, transform.position, 1f); break;
                case AttackType.NeckSweep: Sfx.PlayAt(Sfx.Hiss, transform.position, 1f); break;
            }
            if (IsMove(type) && rules != null) rules.TellStarted(type - AttackType.Move0);
            SetState(State.Tell, duration);
            AttackStarted?.Invoke(this);
        }

        private void TellTick()
        {
            // Charges and lunges commit to a direction; tail swipes and slams track you.
            if (attack == AttackType.TailSwipe || attack == AttackType.Slam || attack == AttackType.Updraft || attack == AttackType.NeckSweep
                || IsMove(attack) && rules != null && rules.Tracks(attack - AttackType.Move0)) Face(player.Transform.position - transform.position);
            else Face(attackDir);

            if (Time.time < stateUntil) return;

            SetState(State.Attack);
            stateStart = Time.time;
            attackLanded = false;
            lungeDistance = Mathf.Clamp(FlatDistance(attackTarget) + 0.6f, 1.5f, attack == AttackType.Grab ? 5f : 4.5f);

            if (attack == AttackType.Slam) DoSlam();
            if (attack == AttackType.TailSwipe) DoTailSwipe();
            if (attack == AttackType.Updraft) DoUpdraft();
            if (attack == AttackType.NeckSweep) DoNeckSweep();
            if (IsMove(attack) && rules != null) rules.Strike(attack - AttackType.Move0);
        }

        private void AttackTick(bool playerOk, float distance, float dt)
        {
            float t = Time.time - stateStart;
            if (IsMove(attack))
            {
                int move = attack - AttackType.Move0;
                if ((rules == null || !rules.Attacking(move, t, dt)) && state == State.Attack) Recover(rules != null ? rules.RecoverSeconds(move) : 1f);
                return;
            }
            switch (attack)
            {
                case AttackType.Lunge:
                case AttackType.Grab:
                {
                    const float duration = 0.28f;
                    agent.Move(attackDir * (lungeDistance / duration) * dt);
                    if (!attackLanded && playerOk && distance < Radius + 0.8f)
                    {
                        attackLanded = true;
                        if (attack == AttackType.Grab)
                        {
                            StartGrab();
                            return;
                        }
                        HitPlayer(Data.attackDamage, attackDir * 4f + Vector3.up * 1.5f, 0.35f);
                    }
                    if (t >= duration) Recover(0.7f);
                    break;
                }

                case AttackType.Charge:
                {
                    const float speed = 13f;
                    Vector3 step = attackDir * speed * dt;
                    Vector3 eye = transform.position + Vector3.up * Data.bodySize.y * 0.5f;
                    if (Physics.SphereCast(eye, 0.5f, attackDir, out RaycastHit hit, Radius + 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && IsObstacle(hit.collider))
                    {
                        CrashIntoWall(hit.point);
                        return;
                    }
                    agent.Move(step);
                    if (!attackLanded && playerOk && distance < Radius + 1f)
                    {
                        attackLanded = true;
                        HitPlayer(Data.attackDamage, attackDir * 11f + Vector3.up * 4f, 0.8f);
                        Recover(1f);
                        return;
                    }
                    if (t >= 1.4f) Recover(1.2f);
                    break;
                }

                default: // Slam, TailSwipe, Updraft, NeckSweep resolve instantly in TellTick.
                    if (t >= 0.1f) Recover(attack == AttackType.Slam || attack == AttackType.Updraft ? 1.2f : 0.6f);
                    break;
            }
        }

        private bool IsObstacle(Collider c)
        {
            if (c.transform.IsChildOf(transform)) return false;
            if (c.GetComponentInParent<PlayerRefs>() != null) return false;
            if (c.GetComponentInParent<Creature>() != null) return false;
            if (c.attachedRigidbody != null) return false; // loose items
            return true;
        }

        private void CrashIntoWall(Vector3 point)
        {
            Sfx.PlayAt(Sfx.KickHit, point, 1f);
            Sfx.PlayAt(Sfx.Stagger, transform.position, 1f);
            Fx.Burst(point, new Color(0.7f, 0.6f, 0.5f), 10, 4f, 0.12f);
            if (player != null && FlatDistance(player.Transform.position) < 12f) player.Shake(0.5f);
            Stagger(2.5f);
        }

        private void DoTailSwipe()
        {
            if (player == null || !player.Alive || FlatDistance(player.Transform.position) > 3.6f) return;
            Vector3 away = player.Transform.position - transform.position;
            away.y = 0f;
            HitPlayer(Data.attackDamage * 0.6f, away.normalized * 6f + Vector3.up * 2f, 0.4f);
        }

        private void DoSlam()
        {
            Sfx.PlayAt(Sfx.KickHit, transform.position, 1f);
            Fx.Burst(transform.position + Vector3.up * 0.2f, new Color(0.6f, 0.5f, 0.4f), 20, 6f, 0.15f);
            if (player == null || !player.Alive) return;
            float d = FlatDistance(player.Transform.position);
            if (d < 15f) player.Shake(0.6f);
            if (d > Radius + 3f) return;
            Vector3 away = player.Transform.position - transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            HitPlayer(Data.attackDamage, away.normalized * 10f + Vector3.up * 5f, 0.7f);
        }

        private void HitPlayer(float damage, Vector3 impulse, float shake)
        {
            player.Hurt(damage * damageMul, impulse, shake);
        }

        private void Recover(float seconds)
        {
            nextAttack = Time.time + seconds + Data.attackCooldown * cooldownMul;
            SetState(State.Recover, seconds);
        }

        private void EndRecover()
        {
            // Hand the token on after each attack, so a stalker gets its turn.
            if (AttackTokens.Holds(this, player))
            {
                AttackTokens.Release(this);
                tokenReadyAt = Time.time + 0.8f;
            }
            if (!IsBoss && !hasRetreated && Health < MaxHealth * 0.3f && (Data.role == CreatureRole.Ambusher || Random.value < 0.45f))
            {
                hasRetreated = true;
                SetState(State.Retreat);
                return;
            }
            SetState(State.Chase);
        }

        private void Stagger(float seconds)
        {
            if (state == State.Leaving) return; // nothing stops her digging in
            if (Grabbing == this) ReleaseGrab(false);
            staggerMeter = 0f;
            Sfx.PlayAt(Sfx.Stagger, transform.position, 1f);
            nextAttack = Mathf.Max(nextAttack, Time.time + seconds + 0.3f);
            SetState(State.Stagger, seconds);
        }

        // ---------- Grab (Pipe Lurker) ----------

        private void StartGrab()
        {
            if (Grabbing != null)
            {
                Recover(0.5f);
                return;
            }
            Grabbing = this;
            mashCount = 0;
            nextGrabTick = Time.time + 0.5f;
            agent.enabled = false;
            SetPlayerCollision(false); // It sits right on the player: no shoving each other (shots still hit it).
            mashStart = player.MashCount;
            player.Grabbed(true);
            SetState(State.Grab, 5f);
        }

        private void GrabTick(float dt)
        {
            if (player == null || !player.Alive)
            {
                ReleaseGrab(false);
                return;
            }

            Transform p = player.Transform;
            transform.position = p.position + p.forward * 0.9f;
            transform.rotation = Quaternion.LookRotation(-new Vector3(p.forward.x, 0f, p.forward.z));

            if (Time.time >= nextGrabTick)
            {
                nextGrabTick = Time.time + 0.5f;
                player.Hurt(Data.attackDamage * 0.5f * damageMul, Vector3.zero, 0.25f);
            }

            mashCount = player.MashCount - mashStart; // E mashed by whoever is pinned (on their own machine)
            if (mashCount >= MashToEscape)
            {
                ReleaseGrab(true);
            }
            else if (Time.time >= stateUntil)
            {
                ReleaseGrab(true);
            }
        }

        private void ReleaseGrab(bool knockedOff)
        {
            if (Grabbing == this) Grabbing = null;
            if (player != null) player.Grabbed(false);

            // Move off the player first, then collide again (otherwise the player gets shoved).
            if (!IsDead && !agent.enabled)
            {
                Vector3 away = player != null ? player.Transform.position + player.Transform.forward * 2.2f : transform.position;
                if (NavMesh.SamplePosition(away, out NavMeshHit hit, 3f, NavMesh.AllAreas)) transform.position = hit.position;
                agent.enabled = true;
            }
            SetPlayerCollision(true);
            if (IsDead) return;

            nextAttack = Time.time + 4f; // no instant re-grab
            if (knockedOff) Stagger(1.5f);
            else if (state == State.Grab) SetState(State.Wander);
        }

        private void SetPlayerCollision(bool collide)
        {
            // Only this machine's own player has a physics body (crewmates are drawn, not simulated).
            Collider playerCollider = GM != null && GM.Player != null ? GM.Player.Body : null;
            if (playerCollider == null || solid == null) return;
            Physics.IgnoreCollision(solid, playerCollider, !collide);
        }

        // ---------- Physical contact with the player ----------

        private CapsuleCollider solid;
        private Vector3 lastFramePos;

        /// <summary>The capsule the player bumps into and can stand on (null on very old builds).</summary>
        public Collider Solid => solid != null && solid.enabled ? solid : null;

        /// <summary>How far it moved last frame: a player standing on its back moves with it.</summary>
        public Vector3 FrameDelta { get; private set; }

        /// <summary>Big creatures carry you on their backs; small ones (and anything attacking) throw you off.</summary>
        public bool CanBeStoodOn => !IsDead && (Data.role == CreatureRole.Tank || Data.role == CreatureRole.Boss || kit != null && kit.Large);

        private void LateUpdate()
        {
            FrameDelta = transform.position - lastFramePos;
            lastFramePos = transform.position;
        }

        /// <summary>Burrowing or emerging: the hit box and the physical body go together.</summary>
        private void SetBodyEnabled(bool on)
        {
            hitbox.enabled = on;
            if (solid != null) solid.enabled = on;
        }

        // ---------- Boss ----------

        /// <summary>The boss's own rules. True when it has taken over this frame (she's digging in to leave).</summary>
        private bool BossTick(bool playerOk)
        {
            if (state == State.Leaving)
            {
                LeavingTick();
                return true;
            }
            if (GM.DayCycle.Running && GM.DayCycle.Hour >= BossSinkHour)
            {
                StartLeaving();
                return true;
            }
            if (!enraged && Health < MaxHealth * 0.5f)
            {
                enraged = true;
                Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
                Hud.Announce(BossEnrageLine, 4f);
                if (rules != null) rules.OnEnraged();
            }
            if (enraged && !IsBullKiter && kit == null && playerOk && Time.time >= nextMinion && state != State.Burrowed)
            {
                nextMinion = Time.time + 12f;
                for (int i = 0; i < 2; i++)
                    GM.Spawner.SpawnNear(transform.position, Content.Scuttler, false, true, 3f, 7f);
            }
            return false;
        }

        private void StartBurrow()
        {
            burrowPhase = 0;
            SetBodyEnabled(false);
            foreach (WeakPoint wp in weakPoints) wp.SetExposed(false, true);
            Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
            Hud.Announce("She burrowed! Watch the ground...", 2.5f);
            SetState(State.Burrowed, 2.5f);
        }

        private void BurrowTick(bool playerOk)
        {
            if (burrowPhase == 0)
            {
                agent.speed = 9f;
                if (playerOk) MoveTo(player.Transform.position);
                if (Time.time < stateUntil) return;

                // Warning: a glowing ring where she'll come up (where you are now).
                emergeAt = playerOk ? player.Transform.position : transform.position;
                warningRing = Fx.GroundRing(emergeAt, 3.2f, new Color(1f, 0.35f, 0.1f));
                RelayRing(emergeAt);
                Sfx.PlayAt(Sfx.Tremor, emergeAt, 1f);
                if (playerOk) player.Shake(0.3f);
                burrowPhase = 1;
                stateUntil = Time.time + 1.3f;
                return;
            }

            if (Time.time < stateUntil) return;
            if (warningRing != null) Destroy(warningRing);
            if (NavMesh.SamplePosition(emergeAt, out NavMeshHit hit, 4f, NavMesh.AllAreas)) agent.Warp(hit.position);
            SetBodyEnabled(true);
            foreach (WeakPoint wp in weakPoints) wp.SetExposed(true, true);
            Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
            Fx.Burst(transform.position + Vector3.up * 0.5f, new Color(0.5f, 0.4f, 0.3f), 25, 7f, 0.18f);

            if (playerOk && FlatDistance(player.Transform.position) < 3.5f)
            {
                // Thrown clear of her body, so you're never stuck inside her.
                Vector3 away = player.Transform.position - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -transform.forward;
                HitPlayer(35f, away.normalized * 12f + Vector3.up * 6f, 0.9f);
            }

            nextBurrow = Time.time + (enraged ? 12f : 16f);
            Recover(1.5f);
        }


        // =====================================================================
        // Aggro: hit one, and others nearby come for you
        // =====================================================================

        /// <summary>How far the commotion of a fight carries (metres).</summary>
        public const float AggroRadius = 15f;

        private float nextAlert;

        /// <summary>This creature was hit: everything within <see cref="AggroRadius"/> joins in (thieves bolt instead).</summary>
        private void AlertNearby()
        {
            if (Time.time < nextAlert) return;
            nextAlert = Time.time + 1f;
            Vector3 threat = player != null ? player.Transform.position : transform.position;
            foreach (Creature c in Alive.ToArray())
            {
                if (c == null || c == this || c.IsDead || c.IsBoss || c.replica) continue;
                if ((c.transform.position - transform.position).sqrMagnitude > AggroRadius * AggroRadius) continue;
                // Brain creatures that would run answer the herd alarm instead (Herd.Alarm, from Brain.OnHurt).
                if (c.brain != null && !c.hostile && RuleChooser.AlertAction(c.brain) == BrainAction.Flee) continue;
                c.Provoke(threat, player);
            }
        }

        /// <summary>Something nearby is under attack: turn on the attacker (already-fighting creatures carry on).</summary>
        public void Provoke(Vector3 threat, ICreatureTarget attacker)
        {
            if (IsDead || state == State.Burrowed || state == State.Grab || state == State.Tell || state == State.Attack) return;
            if (Data.role == CreatureRole.Stalker) return; // it never brawls
            if (Data.role == CreatureRole.Thief)
            {
                RunFrom(threat, 6f);
                return;
            }
            BecomeHostile(threat, attacker);
            if (state == State.Chase || state == State.Circle || state == State.Leaving) return;
            SetState(State.Chase);
            Sfx.PlayAt(Sfx.Tell, transform.position, 0.5f); // an alarm chirp: you hear them coming
        }
        // =====================================================================
        // Taking damage
        // =====================================================================

        private string lastHitBy;

        /// <summary>The name that goes on the Record Wall for this kill.</summary>
        private string HunterName
        {
            get
            {
                if (!string.IsNullOrEmpty(lastHitBy)) return lastHitBy;
                Networking.NetPlayer me = Networking.Net.IsOnline ? Networking.NetPlayer.For(Networking.Net.LocalId) : null;
                return me != null ? me.DisplayName : "You";
            }
        }

        /// <summary>
        /// It hasn't noticed anybody, or only looks up at someone creeping towards it: a stab from any side goes as deep as one from
        /// behind, so sneaking pays.
        /// </summary>
        private bool Unsuspecting
        {
            get
            {
                if (stalker != null || warnStart >= 0f || Disposition == Disposition.Hostile || Disposition == Disposition.Fleeing) return false;
                if (brain == null) return Disposition == Disposition.Calm;
                return brain.Awareness.Stage == AwareStage.Unaware || brain.Awareness.Stage == AwareStage.Suspicious && player != null && player.Crouching;
            }
        }

        public HitResult TakeHit(HitInfo hit)
        {
            var result = new HitResult { Landed = true, Zone = HitZone.Body };
            if (IsDead) return new HitResult();
            if (replica) return ReplicaHit(hit);
            lastHitBy = hit.By;
            if (state == State.Burrowed || rules != null && rules.Immune)
            {
                result.Zone = HitZone.Immune;
                return result;
            }

            WeakPoint wp = hit.Collider != null ? hit.Collider.GetComponent<WeakPoint>() : null;
            if (wp != null && wp.Exposed) result.Zone = HitZone.Weak;
            else if (hit.Collider != null && hit.Collider.GetComponent<ArmorPlate>() != null) result.Zone = HitZone.Armor;

            float multiplier = result.Zone == HitZone.Weak ? hit.WeakMultiplier
                : result.Zone == HitZone.Armor ? 0.25f
                : bodyDamageMul;
            bool deep = hit.Melee && result.Zone != HitZone.Armor && (Unsuspecting || Vector3.Angle(transform.forward, hit.Direction) < 60f);
            if (deep) multiplier *= Content.Knife.backstabMultiplier;
            float damage = hit.Damage * multiplier;
            if (rules != null) damage *= rules.DamageFactor(hit, result.Zone);
            if (stalker != null) damage = StalkerDamage(hit, damage); // tough skin, and it takes note (Creature.Stalker.cs)
            if (wp != null && wp.Bladder && result.Zone == HitZone.Weak) damage = PopBladder(wp, damage); // a Kiter's bladder: drops it

            if (result.Zone == HitZone.Weak && wp.Health > 0f && wp.Damage(damage)) OnSacDestroyed(wp);

            Health -= damage;
            flashUntil = Time.time + 0.08f;
            flinch = 1f;
            SetFlinch(hit.Direction);
            lastDamaged = Time.time;
            aware = true;
            lastSensed = Time.time;
            if (player != null) lastKnown = player.Transform.position;
            if (brain != null) brain.OnHurt(player, hit.Point); // shot: no tell needed now; the herd hears the alarm
            AlertNearby(); // the commotion draws others in (aggro radius)

            HitSpray(hit, result.Zone);
            int hitZone = ClassifyZone(hit.Point);
            ZoneHits[hitZone]++;
            HitBurstChances[hitZone].Add(hit.BurstChance > 0f ? hit.BurstChance : Core.Organs.TorsoBurstChance);

            if (Grabbing == this && damage >= 15f) ReleaseGrab(true);
            if (rules != null) rules.OnHit(hit, result.Zone, damage);

            if (Health <= 0f)
            {
                Die();
                result.Killed = true;
                return result;
            }

            staggerMeter += damage + hit.StaggerBonus;
            if (staggerMeter >= Data.staggerDamage && state != State.Stagger && state != State.Grab)
            {
                Stagger(1.5f);
                result.Staggered = true;
            }
            else
            {
                ReactToHit();
            }
            return result;
        }

        /// <summary>The player's kick: shoves small creatures back and stuns them; frees you from a grab.</summary>
        public HitResult Kick(Vector3 direction, float damage)
        {
            if (IsDead || state == State.Burrowed || rules != null && rules.Immune) return new HitResult();
            if (replica) return ReplicaKick(direction, damage);
            if (Grabbing == this) ReleaseGrab(true);

            HitResult r = TakeHit(new HitInfo
            {
                Damage = damage, WeakMultiplier = 1f, Collider = hitbox, Point = transform.position + Vector3.up * 0.5f,
                Direction = direction, Melee = false, StaggerBonus = Data.staggerDamage * 0.5f
            });

            if (!IsDead && (Data.role == CreatureRole.Fodder || Data.role == CreatureRole.Ambusher))
            {
                knock = direction * 9f;
                if (state != State.Stagger) Stagger(0.8f);
            }
            return r;
        }

        private void ReactToHit()
        {
            bool night = GM.DayCycle.IsNight;
            if (Data.role == CreatureRole.Thief && player != null)
            {
                RunFrom(player.Transform.position, stolen.Count > 0 ? 22f : 5f);
                return;
            }
            warnStart = -1f;
            Vector3 threat = player != null ? player.Transform.position : transform.position;
            bool idle = state == State.Wander || state == State.Investigate || state == State.Watch;
            switch (Data.role)
            {
                case CreatureRole.Fodder:
                    // A lone Scuttler by day bolts when hit; a pack (or anything at night) turns on you.
                    if (!hostile && !night && (state == State.Wander || state == State.Watch) && PackStrength() < 3) Flee(4f);
                    else
                    {
                        BecomeHostile(threat, player);
                        if (idle) SetState(State.Chase);
                    }
                    break;
                case CreatureRole.Tank:
                    BecomeHostile(threat, player);
                    if (idle) SetState(State.Chase);
                    break;
                case CreatureRole.Ambusher:
                    if (state == State.Ambush || state == State.Wander || state == State.Investigate) SetState(State.Chase);
                    break;
                case CreatureRole.Wild:
                    if (brain != null && brain.Profile.Response == AlertResponse.Flee) break; // the Brain runs away
                    BecomeHostile(threat, player);
                    if (idle) SetState(State.Chase);
                    break;
                case CreatureRole.Camouflage: // found out and hurt: it fights
                    BecomeHostile(threat, player);
                    if (idle) SetState(State.Chase);
                    break;
            }
        }

        private void OnSacDestroyed(WeakPoint sac)
        {
            if (rules != null) { KitWeakPointGone(sac); return; }
            DropBroodSac(sac);
            Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
            int left = weakPoints.FindAll(w => !w.Destroyed).Count;
            if (left == 0)
            {
                bodyDamageMul = 1f;
                Announce("All sacs destroyed: her armour cracks! Full damage everywhere.", 4f);
            }
            else
            {
                Announce($"Sac destroyed! {left} left.", 2.5f);
            }
            Stagger(2.5f);
        }

        /// <summary>A line about the fight for the whole crew.</summary>
        private static void Announce(string line, float seconds)
        {
            Hud.Announce(line, seconds);
            Networking.NetGame.TellCrew(line, seconds);
        }

        private void Die()
        {
            IsDead = true;
            if (Grabbing == this) ReleaseGrab(false);
            DropStolen();
            if (warningRing != null) Destroy(warningRing);

            bool night = GM.DayCycle.IsNight;
            if (Pack != null)
            {
                Pack.ReleaseToken(this);
                if (Pack.Leader == this)
                {
                    foreach (Creature m in Pack.Members)
                        if (m != null && m != this && !m.IsDead) m.Flee(5f);
                    Announce("Pack leader down: the pack scatters!", 2.5f);
                }
            }

            // Loot value is fixed at the moment of death (night kills are worth more; a bigger crew earns less per kill).
            ItemData item = IsRare && Data.rareLoot != null ? Data.rareLoot : Data.loot;
            int value = item != null
                ? Mathf.RoundToInt(item.sellValue * Data.lootCount * GM.KillValueMultiplier(night) * Conditions.LootMultiplier * Networking.Net.LootScale)
                : 0;

            if (stalker != null) stalker.OnDied();
            BecomeCarcass(item, Data.lootCount, value);
            var body = GetComponent<World.Carcass>();
            float bodySize = body != null ? body.Size : 1f;
            bool counts = !SilentDeaths && !KilledByCreature; // a predator's kill counts for nobody
            ServerDied(item, Data.lootCount, value, bodySize, counts ? HunterName : "");

            if (counts)
            {
                GM.RegisterKill(Data, IsRare, night, transform.position);
                HuntRecords.NoteKill(Data.displayName, bodySize, HunterName);
                if (IsBoss) GM.OnBossKilled(Data.displayName);
                Sfx.PlayAt(Sfx.Kill, transform.position, 0.8f);
            }
            enabled = false;
        }

        /// <summary>
        /// Loading a save builds each kept body by killing a stand-in creature (Core/GameManager.Save). While this is set the death
        /// counts nothing (no kill, XP, deed, boss credit, sound, blood or Field Guide entry).
        /// </summary>
        public static bool SilentDeaths;

        /// <summary>Turns the body into a carcass you can harvest (on every machine).</summary>
        private void BecomeCarcass(ItemData item, int count, int value)
        {
            if (Data.role == CreatureRole.Grazer) KiterDied();
            if (IsBullKiter) BullKiterDied();
            if (rules != null)
            {
                Lift = 0f;
                rules.OnDied();
                renderers = System.Array.FindAll(renderers, r => r != null);
                originalMaterials = System.Array.ConvertAll(renderers, r => r.sharedMaterial);
            }
            foreach (WeakPoint w in weakPoints)
                if (w != null) Destroy(w.gameObject);
            agent.enabled = false;
            Vector3 size = Data.bodySize;
            hitbox.enabled = true;
            hitbox.size = new Vector3(size.x * 1.1f, size.y * 0.6f, size.z);
            hitbox.center = new Vector3(0f, size.y * 0.3f, 0f);
            if (IsBullKiter) // long legs folded: a body low and narrow enough to go up the ramp
            {
                hitbox.size = new Vector3(2.2f, 1.8f, 3.6f) * SizeScale;
                hitbox.center = new Vector3(0f, 0.9f * SizeScale, 0f);
            }
            if (kit != null && kit.CarcassBox != Vector3.zero)
            {
                hitbox.size = kit.CarcassBox * SizeScale;
                hitbox.center = new Vector3(0f, hitbox.size.y * 0.5f, 0f);
            }
            // The rig curls the legs.
            // Host / solo: a physical carcass (rigid body with ragdoll-lite limbs) that topples away from the blow.
            // A crewmate's copy is the same body, kinematic: the network transform (now syncing every rotation axis) shows the
            // host's fall, and the copy becomes the physical one while that crewmate carries it (S1, NetCarryable).
            bool physical = !replica;
            if (rig != null) rig.Pose = RigPose.Dead;
            // Dead flesh goes dull (gilded stays gold).
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Material m = originalMaterials[i];
                if (ModelHide.Is(m)) { renderers[i].sharedMaterial = ModelHide.Dead(m); continue; }
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
                renderers[i].sharedMaterial = WorldPalette.Instance.Get(c * (IsRare ? 0.85f : 0.6f), IsRare, 2.2f, Surface.Organic);
            }

            string name = (IsRare ? "Gilded " : "") + Data.displayName;
            if (!SilentDeaths) Blood.Kill(this); // heavy burst (Core/Blood.cs)
            float sizeFactor = (IsRare ? 1.05f : 1f) * (Pack != null && Pack.Leader == this ? 1.15f : 1f) * SizeScale;
            Carcass made = Carcass.Make(gameObject, Data, rig, Data.displayName, IsBoss || Data.role == CreatureRole.Stalker, IsRare, sizeFactor, item, count, value, ZoneHits,
                GM.DayCycle.IsNight, physical, transform.TransformDirection(flinchDir));
            made.BurstChances = HitBurstChances;
            made.Bolts = BoltsStuck;
            if (Time.time - LastBuggyHit < RoadkillWindow) made.Roadkill = true; // the buggy dealt the killing blow (Creature.Buggy.cs)
            if (!SilentDeaths)
            {
                Blood.Pool(gameObject, Data.displayName);
                HazardPay.UI.Journal.NoteKill(Data, transform.position); // the Field Guide (Files tab) unlocks on the first kill near you
            }
            SetPlayerCollision(false); // Carcasses never block your movement (you can still target and harvest them).
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        /// <summary>Remembers which way a hit pushed the body (local, flat), for the recoil and the death fall.</summary>
        /// <summary>Where hits landed (torso, head, limbs: index with Carcass.Torso/Head/Limbs); handed to the carcass.</summary>
        public readonly int[] ZoneHits = new int[4]; // torso, head, limbs, bladder pops (Creature.Kiter.cs)
        /// <summary>The organ-burst chance of each hit, per zone, beside <see cref="ZoneHits"/> (N1: the weapon decides).</summary>
        public readonly List<float>[] HitBurstChances = { new List<float>(), new List<float>(), new List<float>(), new List<float>() };
        /// <summary>Crossbow bolts stuck in this animal: they go to whoever first picks up or cuts the carcass.</summary>
        public int BoltsStuck;

        private int ClassifyZone(Vector3 point)
        {
            if (rig != null && rig.Head != null && Vector3.Distance(point, rig.Head.position) < Mathf.Max(0.35f, Data.bodySize.z * 0.3f)) return Carcass.Head;
            if (point.y - transform.position.y < Data.bodySize.y * 0.3f) return Carcass.Limbs;
            return Carcass.Torso;
        }

        private void SetFlinch(Vector3 worldDirection)
        {
            Vector3 local = transform.InverseTransformDirection(worldDirection);
            local.y = 0f;
            flinchDir = local.sqrMagnitude > 0.01f ? local.normalized : Vector3.back;
        }

        /// <summary>What flies off a hit: sparks off armour, glowing droplets from weak points, dark blood-rust from flesh.</summary>
        private static void HitSpray(HitInfo hit, HitZone zone)
        {
            Vector3 back = -hit.Direction;
            switch (zone)
            {
                case HitZone.Armor:
                case HitZone.Immune:
                    Particles.Burst(Puff.Sparks, hit.Point, back, 14);
                    break;
                case HitZone.Weak:
                    Particles.Burst(Puff.Goo, hit.Point, back, 16, new Color(0.3f, 1f, 0.85f));
                    Blood.Hit(hit, zone); // flesh spray + stains (Core/Blood.cs)
                    break;
                default:
                    Blood.Hit(hit, zone);
                    break;
            }
        }

        private void SetState(State next, float duration = 0f)
        {
            state = next;
            stateStart = Time.time;
            stateUntil = Time.time + duration;
            if (next == State.Wander) nextWander = 0f;
            if (next != State.Wander && next != State.Watch && next != State.Investigate) EndCall();
            nextPath = 0f;
            // Only creatures closing in or attacking hold an attack token.
            if (next != State.Chase && next != State.Tell && next != State.Attack && next != State.Recover &&
                next != State.Stagger && next != State.Grab)
                AttackTokens.Release(this);

            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                bool still = next == State.Tell || next == State.Attack || next == State.Recover ||
                             next == State.Stagger || next == State.Ambush || next == State.Watch || next == State.Leaving;
                agent.isStopped = still;
                if (still) agent.ResetPath();
            }

            bool exposed = next == State.Tell || next == State.Attack || next == State.Stagger || next == State.Grab;
            foreach (WeakPoint wp in weakPoints)
                if (!wp.AlwaysExposed) wp.SetExposed(exposed);
        }

        private void MoveTo(Vector3 target)
        {
            if (!agent.enabled || Time.time < nextPath) return;
            nextPath = Time.time + 0.2f;
            agent.isStopped = false;
            agent.SetDestination(target);
        }

        private void SetDestinationNear(Vector3 target, float radius)
        {
            if (!agent.enabled) return;
            agent.isStopped = false;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, radius, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        /// <summary>The walk is over: within reach of the end of its path (false while it is off the NavMesh or still planning).</summary>
        private bool Arrived(float reach) => agent.enabled && agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance < reach;

        private void PickWander()
        {
            nextWander = Time.time + Random.Range(3f, 7f);
            // Scuttler rule: scavengers. Idle ones drift to fresh carcasses nearby.
            if (brain == null && Data.role == CreatureRole.Fodder && Random.value < 0.35f) // (a Brain's Scavenger module does this now)
                foreach (Carcass c in Carcass.All)
                    if (c != null && c.HasLoot && !c.IsCarried && !c.Stowed && FlatDistance(c.transform.position) < 20f)
                    {
                        SetDestinationNear(c.transform.position + Random.insideUnitSphere * 1.5f, 3f);
                        return;
                    }
            Memory memory = brain != null ? brain.Memory : null; // places where it was hurt today are avoided (a few tries)
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector3 target;
                if (leash > 0f)
                {
                    // Site residents wander around their home site, and drift back if they've strayed.
                    Vector2 o = Random.insideUnitCircle * leash * 0.75f;
                    target = home + new Vector3(o.x, 0f, o.y);
                }
                else
                {
                    Vector2 offset = Random.insideUnitCircle * 15f;
                    Vector3 centre = Data.role == CreatureRole.Ambusher ? home : transform.position;
                    target = centre + new Vector3(offset.x, 0f, offset.y);
                }
                if (memory != null && attempt < 5 && memory.Avoids(target)) continue;
                SetDestinationNear(target, 4f);
                return;
            }
        }

        private float leash;

        /// <summary>Makes this creature a resident of a site: it wanders within the radius around the centre.</summary>
        public void SetHome(Vector3 centre, float radius)
        {
            home = centre;
            leash = radius;
        }

        private void Face(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 400f * Time.deltaTime);
        }

        private float FlatDistance(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private void ApplyKnockback(float dt)
        {
            if (knock.sqrMagnitude < 0.01f || !agent.enabled) return;
            agent.Move(knock * dt);
            knock = Vector3.MoveTowards(knock, Vector3.zero, 35f * dt);
        }

        private void UpdateVisuals(float dt)
        {
            bool flash = Time.time < flashUntil;
            if (flash != flashing)
            {
                flashing = flash;
                for (int i = 0; i < renderers.Length; i++)
                    if (renderers[i] != null) renderers[i].sharedMaterial = flash ? flashMaterial : originalMaterials[i];
            }

            // Body language for the rig.
            Vector3 moved = (transform.position - lastPosition) / Mathf.Max(dt, 0.0001f);
            lastPosition = transform.position;
            moved.y = 0f;
            rig.Velocity = Vector3.Lerp(rig.Velocity, moved, dt * 10f);
            rig.Speed = rig.Velocity.magnitude;
            rig.Pose = state switch
            {
                State.Tell => RigPose.Tell,
                State.Attack => RigPose.Attack,
                State.Stagger => RigPose.Stagger,
                State.Grab => RigPose.Grab,
                State.Leaving => RigPose.Stagger,
                State.Ambush or State.Burrowed => RigPose.Hidden,
                _ => warnStart >= 0f ? RigPose.Tell : rig.Speed > 0.3f ? RigPose.Move : RigPose.Idle
            };
            if (rules != null && rules.Rig.HasValue) rig.Pose = rules.Rig.Value;
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 6f);

            float pitch = 0f, roll = 0f;
            switch (state)
            {
                case State.Tell:
                    pitch = attack == AttackType.TailSwipe || attack == AttackType.Updraft || attack == AttackType.NeckSweep || IsMove(attack) ? 0f : attack == AttackType.Charge ? -15f : -30f;
                    if (attack == AttackType.Charge) roll = Mathf.Sin(Time.time * 40f) * 4f; // pawing, shaking
                    if (attack == AttackType.TailSwipe) roll = Mathf.Sin(Time.time * 25f) * 10f;
                    break;
                case State.Stagger:
                    roll = Mathf.Sin(Time.time * 18f) * 14f;
                    pitch = -12f;
                    break;
                case State.Grab:
                    pitch = -20f;
                    break;
                case State.Watch:
                    // Alert: a Scuttler splays low, a Rustback lifts its head and huffs.
                    pitch = Data.role == CreatureRole.Fodder ? 8f : -10f;
                    roll = Data.role == CreatureRole.Fodder ? Mathf.Sin(Time.time * 22f) * 2f : 0f;
                    break;
                case State.Leaving:
                    pitch = -12f;
                    roll = Mathf.Sin(Time.time * 14f) * 8f; // thrashing as she digs in
                    break;
            }
            if (brain != null) BrainPose(ref pitch);
            if (!IsBoss && Health < MaxHealth * 0.35f && state != State.Stagger) roll += Mathf.Sin(Time.time * 8f) * 6f; // limp
            if (warnStart >= 0f)
            {
                pitch = -14f;                                   // head up, pawing: back off
                roll = Mathf.Sin(Time.time * 30f) * 3f;
            }

            if (Data.role == CreatureRole.Stalker) pitch += StalkerPitch;

            Vector3 own = Vector3.zero;
            if (rules != null) rules.Pose(ref pitch, ref roll, ref own);

            // Recoil away from the hit: the body tips the way it was pushed (snappy, then eases back).
            pitch += flinchDir.z * 16f * flinch;
            roll -= flinchDir.x * 16f * flinch;
            body.localRotation = Quaternion.RotateTowards(body.localRotation, Quaternion.Euler(pitch, 0f, roll), (300f + 1400f * flinch) * dt);

            Vector3 target = bodyRest + own;
            if (state == State.Ambush) target += Vector3.down * Data.bodySize.y * 0.8f;
            if (state == State.Burrowed) target += Vector3.down * Data.bodySize.y * 1.3f;
            if (state == State.Watch && Data.role == CreatureRole.Fodder) target += Vector3.down * Data.bodySize.y * 0.15f;
            if (state == State.Leaving) target += (LeavesUpward ? Vector3.up : Vector3.down) * Data.bodySize.y * 1.7f * LeavingProgress; // the Bull floats off
            if (UpdraftTelling) target += Vector3.up * 0.3f;
            if (Data.role == CreatureRole.Stalker) target += StalkerSink;
            target += flinchDir * 0.15f * flinch;
            body.localPosition = Vector3.MoveTowards(body.localPosition, target, (state == State.Burrowed || state == State.Leaving ? 3f : 6f + 10f * flinch) * dt);
            if (rules != null) rules.Look(dt);
        }
    }
}
