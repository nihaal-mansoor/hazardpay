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
    }

    /// <summary>A pack of creatures: only one attacks at a time, the rest circle. Killing the leader scatters them.</summary>
    public class CreaturePack
    {
        public readonly List<Creature> Members = new List<Creature>();
        public Creature Leader;
        private Creature attacker;

        public bool TryTakeAttackToken(Creature c)
        {
            if (attacker == null || attacker == c || attacker.IsDead || !attacker.isActiveAndEnabled)
            {
                attacker = c;
                return true;
            }
            return false;
        }

        public void ReleaseToken(Creature c)
        {
            if (attacker == c) attacker = null;
        }
    }

    /// <summary>
    /// Creature behaviour. Senses (sight cone, hearing), tactics (packs circle and take turns, wounded ones
    /// retreat and heal), and attacks with clear wind-ups ("tells") that aim where you WERE, so good movement
    /// dodges them. Weak points open during tells and staggers.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Creature : MonoBehaviour
    {
        public static readonly List<Creature> Alive = new List<Creature>();
        /// <summary>The creature currently pinning the player, if any.</summary>
        public static Creature Grabbing { get; private set; }

        private enum State { Wander, Investigate, Flee, Retreat, Chase, Circle, Tell, Attack, Recover, Stagger, Ambush, Grab, Burrowed }
        private enum AttackType { Lunge, Charge, TailSwipe, Grab, Slam }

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
        private PlayerRefs player;

        // State.
        private State state;
        private AttackType attack;
        private float stateUntil, stateStart;
        private float nextWander, nextAttack, nextPath, flashUntil, nextRareCall, flinch, angryUntil;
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

        private float Radius => Mathf.Max(Data.bodySize.x, Data.bodySize.z) * 0.5f;
        private static GameManager GM => GameManager.Instance;

        // =====================================================================
        // Creation
        // =====================================================================

        public static Creature Build(CreatureData data, Vector3 position, bool rare, bool aggressive, bool ambush,
            CreatureVariant variant, PlayerRefs player, bool isLeader = false)
        {
            WorldPalette palette = WorldPalette.Instance;
            Vector3 size = data.bodySize * (variant == CreatureVariant.Armored ? 1.1f : 1f) * (isLeader ? 1.15f : 1f);

            var root = new GameObject(data.displayName + (rare ? " (Gilded)" : "") + (variant != CreatureVariant.Normal ? $" ({variant})" : ""));
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var hitbox = root.AddComponent<BoxCollider>();
            hitbox.size = size;
            hitbox.center = new Vector3(0f, size.y / 2f, 0f);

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
            CreatureModel model = CreatureModels.Build(data, root.transform, pivot, size, look);
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>();

            foreach (WeakSpec w in model.Weak)
                creature.weakPoints.Add(MakeWeakPoint(pivot, w.Position, w.Diameter, w.Always, w.Health, w.Colour));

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

        private void Init(CreatureData data, bool rare, bool isAggressive, bool ambush, CreatureVariant variant, PlayerRefs target,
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
            home = transform.position;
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
                bodyDamageMul = 0.35f;
                nextBurrow = Time.time + 14f;
                nextMinion = Time.time + 10f;
            }

            if (aggressive && player != null)
            {
                aware = true;
                lastSensed = Time.time;
                lastKnown = player.transform.position;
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
            Pack?.ReleaseToken(this);
            if (warningRing != null) Destroy(warningRing);
        }

        // =====================================================================
        // Main loop
        // =====================================================================

        private void Update()
        {
            if (IsDead || GM == null) return;
            if (GM.State != RunState.Landed)
            {
                if (Grabbing == this) ReleaseGrab(false);
                return;
            }
            if (agent.enabled && !agent.isOnNavMesh) return;

            float dt = Time.deltaTime;
            bool night = GM.DayCycle.IsNight;
            bool playerOk = player != null && player.Health.IsAlive && !GM.Ship.Contains(player.transform.position);
            float distance = playerOk ? FlatDistance(player.transform.position) : 999f;

            UpdateSenses(playerOk, distance, night);
            staggerMeter = Mathf.Max(0f, staggerMeter - Data.staggerDamage * 0.5f * dt);
            ApplyKnockback(dt);
            UpdateVisuals(dt);

            if (IsRare && Time.time >= nextRareCall)
            {
                nextRareCall = Time.time + 3.5f;
                Sfx.PlayAt(Sfx.Rare, transform.position, 1f);
            }

            if (IsBoss) BossTick(playerOk);
            if (Data.role == CreatureRole.Thief)
            {
                ThiefTick(Data.moveSpeed * speedMul, playerOk, distance);
                return;
            }

            float baseSpeed = Data.moveSpeed * speedMul * (night ? Data.nightSpeedMultiplier : 1f);
            if (!IsBoss && Health < MaxHealth * 0.35f) baseSpeed *= 0.75f; // limping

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
            if (IsDead || Data.role != CreatureRole.Fodder || GM == null || GM.State != RunState.Landed) return;
            if (state != State.Wander && state != State.Investigate && state != State.Flee) return;
            if (FlatDistance(position) > Noise.ScentRadius) return;
            lastKnown = position;
            angryUntil = Time.time + 20f;
            SetState(State.Investigate, 15f);
        }

        /// <summary>
        /// Rustback rule: territorial grazer. By day it ignores you at a distance; come close and it rears up and
        /// paws the ground (a warning). Back off and it calms down; stay and it charges. True while warning.
        /// </summary>
        private bool TerritorialWarning(bool playerOk, bool night)
        {
            if (Data.role != CreatureRole.Tank || night || Time.time < angryUntil)
            {
                warnStart = -1f;
                return false;
            }
            float distance = playerOk ? FlatDistance(player.transform.position) : 999f;
            if (warnStart < 0f)
            {
                if (distance > 9f || !HasLineOfSight()) return false;
                warnStart = Time.time;
                Sfx.PlayAt(Sfx.Roar, transform.position, 0.7f);
            }

            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            if (playerOk) Face(player.transform.position - transform.position);

            if (distance > 12f)
            {
                warnStart = -1f; // you backed off
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;
                return false;
            }
            if (Time.time - warnStart > 2.2f && distance < 8.5f)
            {
                warnStart = -1f;
                angryUntil = Time.time + 20f;
                aware = true;
                lastSensed = Time.time;
                lastKnown = player.transform.position;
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
                bool playerHasLoot = playerOk && distance < 22f && player.Inventory.SellableValue > 0 && !player.Inventory.HandsFull;
                if (playerHasLoot) stealTarget = player;
                else
                {
                    float best = 22f;
                    foreach (Corpse c in Corpse.All)
                        if (c != null && c.HasLoot && FlatDistance(c.transform.position) < best) { best = FlatDistance(c.transform.position); stealTarget = c; }
                    foreach (WorldItem w in WorldItem.All)
                        if (w != null && w.Item.IsSellable && !w.Item.twoHanded && !GM.Ship.Contains(w.transform.position) && FlatDistance(w.transform.position) < best)
                        { best = FlatDistance(w.transform.position); stealTarget = w; }
                }
                // Without loot to take, it keeps its distance from you.
                if (stealTarget == null && playerOk && distance < 5f) RunFrom(player.transform.position, 3f);
            }

            if (stealTarget == null)
            {
                agent.speed = speed * 0.45f;
                if (Time.time >= nextWander || (!agent.pathPending && agent.remainingDistance < 0.5f)) PickWander();
                return;
            }

            agent.speed = speed;
            Vector3 at = stealTarget.transform.position;
            MoveTo(at);
            if (FlatDistance(at) > (stealTarget == player ? 1.4f : 1.3f)) return;

            if (stealTarget is PlayerRefs p && p.Inventory.StealOne(out ItemData item, out int value))
            {
                stolen.Add((item, 1, value));
                stoleFromPlayer = true;
                p.Look.Shake(0.25f);
                Hud.Toast($"A Siphon snatched your <color=#FFC640>{item.displayName}</color>! Kill it to get it back.", 4f);
            }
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
            RunFrom(playerOk ? player.transform.position : transform.position - transform.forward, 22f);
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
            if (stoleFromPlayer) Hud.Toast("The Siphon got away with your loot.", 3f);
            stolen.Clear();
            Destroy(gameObject);
        }

        private void DropStolen()
        {
            if (stolen.Count == 0) return;
            foreach ((ItemData item, int count, int value) in stolen)
                WorldItem.Spawn(item, count, value, transform.position + Vector3.up * 0.6f + Random.insideUnitSphere * 0.3f);
            if (stoleFromPlayer) Hud.Toast("Got it back: the Siphon dropped what it stole.", 3f);
            stolen.Clear();
        }

        // =====================================================================
        // Senses
        // =====================================================================

        private void UpdateSenses(bool playerOk, float distance, bool night)
        {
            if (!playerOk)
            {
                if (Time.time - lastSensed > 3f) aware = false;
                return;
            }

            float sight = IsBoss ? 999f : night ? (player.Flashlight.IsOn ? 30f : 14f) : 26f;
            if (state == State.Ambush) sight = 7f;
            sight *= Conditions.SightMultiplier;

            if (distance < sight)
            {
                Vector3 to = player.transform.position - transform.position;
                bool inCone = distance < 3f || Data.role == CreatureRole.Ambusher || Vector3.Angle(transform.forward, to) < 65f;
                if (inCone && HasLineOfSight())
                {
                    aware = true;
                    lastSensed = Time.time;
                    lastKnown = player.transform.position;
                }
            }

            if (aware && Time.time - lastSensed > 8f) aware = false;
        }

        private bool HasLineOfSight()
        {
            if (Time.time < nextSightCheck) return sightCache;
            nextSightCheck = Time.time + 0.2f;

            Vector3 eye = transform.position + Vector3.up * Mathf.Max(0.5f, Data.bodySize.y * 0.8f);
            Vector3 target = player.Camera.transform.position;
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
            if (Data.role == CreatureRole.Tank && radius >= Noise.Gunshot && FlatDistance(position) < 18f)
            {
                // Rustback rule: territorial. Gunfire near its heap sets it off.
                angryUntil = Time.time + 20f;
                warnStart = -1f;
            }

            lastKnown = position;
            bool night = GM.DayCycle.IsNight;

            if (Data.role == CreatureRole.Fodder && !night && !aggressive)
            {
                if (state == State.Wander || state == State.Investigate) Flee(4f);
                return;
            }
            if (state == State.Wander || state == State.Investigate) SetState(State.Investigate, 10f);
        }

        private bool WantsToFight(bool night) =>
            IsBoss || Data.role == CreatureRole.Ambusher || aggressive || Time.time < angryUntil ||
            (night && (Data.role == CreatureRole.Fodder || Data.role == CreatureRole.Tank));

        // =====================================================================
        // States
        // =====================================================================

        private void WanderTick(float speed, bool playerOk, bool night)
        {
            agent.speed = speed * 0.5f;
            if (TerritorialWarning(playerOk, night)) return;
            if (playerOk && aware && WantsToFight(night))
            {
                SetState(State.Chase);
                return;
            }
            if (Time.time >= nextWander || (!agent.pathPending && agent.remainingDistance < 0.5f)) PickWander();
        }

        private void InvestigateTick(float speed, bool playerOk, bool night)
        {
            agent.speed = speed * 0.8f;
            if (playerOk && aware && Time.time - lastSensed < 0.5f && WantsToFight(night))
            {
                SetState(State.Chase);
                return;
            }
            MoveTo(lastKnown);
            if (Time.time >= stateUntil || (!agent.pathPending && agent.remainingDistance < 1f && FlatDistance(lastKnown) < 2f))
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
            Vector3 threat = player != null ? player.transform.position : lastKnown;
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
                Vector3 away = transform.position - player.transform.position;
                away.y = 0f;
                SetDestinationNear(transform.position + away.normalized * 15f, 6f);
            }
        }

        private void ChaseTick(float speed, bool playerOk, float distance, bool night)
        {
            if (!playerOk)
            {
                SetState(State.Wander);
                return;
            }
            if (!aware && Time.time - lastSensed > 8f)
            {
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
            Vector3 playerPos = player.transform.position;

            switch (Data.role)
            {
                case CreatureRole.Fodder:
                    if (Pack != null && distance < 8f && !Pack.TryTakeAttackToken(this))
                    {
                        SetState(State.Circle);
                        return;
                    }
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

                case CreatureRole.Boss:
                    if (Time.time >= nextBurrow && distance > 4f) StartBurrow();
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

        private void CircleTick(float speed, bool playerOk, float distance)
        {
            if (!playerOk)
            {
                SetState(State.Wander);
                return;
            }
            agent.speed = speed;
            circleAngle += Time.deltaTime * 55f * (zig > 0.5f ? 1f : -1f);
            Vector3 around = player.transform.position + Quaternion.Euler(0f, circleAngle, 0f) * Vector3.forward * 4.5f;
            MoveTo(around);

            if (Time.time >= nextAttack && (Pack == null || Pack.TryTakeAttackToken(this))) SetState(State.Chase);
            else if (distance > 10f) SetState(State.Chase);
        }

        private void AmbushTick(bool playerOk, float distance)
        {
            // Pipe Lurker rule: it listens for footsteps. Crouch-walking past keeps it asleep; sprinting wakes it from afar.
            if (!playerOk) return;
            var mv = player.Movement;
            float hearing = mv.IsCrouching ? 2.2f : mv.IsSprinting ? 12f : mv.HorizontalSpeed > 0.5f ? 7f : 3f;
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
            attack = type;
            attackTarget = player.transform.position; // Locked now: move and it misses.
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
            }
            SetState(State.Tell, duration);
        }

        private void TellTick()
        {
            // Charges and lunges commit to a direction; tail swipes and slams track you.
            if (attack == AttackType.TailSwipe || attack == AttackType.Slam) Face(player.transform.position - transform.position);
            else Face(attackDir);

            if (Time.time < stateUntil) return;

            SetState(State.Attack);
            stateStart = Time.time;
            attackLanded = false;
            lungeDistance = Mathf.Clamp(FlatDistance(attackTarget) + 0.6f, 1.5f, attack == AttackType.Grab ? 5f : 4.5f);

            if (attack == AttackType.Slam) DoSlam();
            if (attack == AttackType.TailSwipe) DoTailSwipe();
        }

        private void AttackTick(bool playerOk, float distance, float dt)
        {
            float t = Time.time - stateStart;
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

                default: // Slam, TailSwipe resolve instantly in TellTick.
                    if (t >= 0.1f) Recover(attack == AttackType.Slam ? 1.2f : 0.6f);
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
            if (player != null && FlatDistance(player.transform.position) < 12f) player.Look.Shake(0.5f);
            Stagger(2.5f);
        }

        private void DoTailSwipe()
        {
            if (player == null || !player.Health.IsAlive || FlatDistance(player.transform.position) > 3.6f) return;
            Vector3 away = player.transform.position - transform.position;
            away.y = 0f;
            HitPlayer(Data.attackDamage * 0.6f, away.normalized * 6f + Vector3.up * 2f, 0.4f);
        }

        private void DoSlam()
        {
            Sfx.PlayAt(Sfx.KickHit, transform.position, 1f);
            Fx.Burst(transform.position + Vector3.up * 0.2f, new Color(0.6f, 0.5f, 0.4f), 20, 6f, 0.15f);
            if (player == null || !player.Health.IsAlive) return;
            float d = FlatDistance(player.transform.position);
            if (d < 15f) player.Look.Shake(0.6f);
            if (d > Radius + 3f) return;
            Vector3 away = player.transform.position - transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            HitPlayer(Data.attackDamage, away.normalized * 10f + Vector3.up * 5f, 0.7f);
        }

        private void HitPlayer(float damage, Vector3 impulse, float shake)
        {
            player.Health.TakeDamage(damage * damageMul);
            player.Movement.AddImpulse(impulse);
            player.Look.Shake(shake);
        }

        private void Recover(float seconds)
        {
            nextAttack = Time.time + seconds + Data.attackCooldown * cooldownMul;
            SetState(State.Recover, seconds);
        }

        private void EndRecover()
        {
            Pack?.ReleaseToken(this);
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
            player.Movement.Pinned = true;
            player.Look.Shake(0.6f);
            Sfx.Play2D(Sfx.Grab);
            Hud.Toast("PINNED! Mash E to break free, or kick it (V).", 3f);
            SetState(State.Grab, 5f);
        }

        private void GrabTick(float dt)
        {
            if (player == null || !player.Health.IsAlive)
            {
                ReleaseGrab(false);
                return;
            }

            Transform p = player.transform;
            transform.position = p.position + p.forward * 0.9f;
            transform.rotation = Quaternion.LookRotation(-new Vector3(p.forward.x, 0f, p.forward.z));

            if (Time.time >= nextGrabTick)
            {
                nextGrabTick = Time.time + 0.5f;
                player.Health.TakeDamage(Data.attackDamage * 0.5f * damageMul);
                player.Look.Shake(0.25f);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) mashCount++;
            if (mashCount >= MashToEscape)
            {
                Hud.Toast("You broke free!", 1.5f);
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
            if (player != null) player.Movement.Pinned = false;

            // Move off the player first, then collide again (otherwise the player gets shoved).
            if (!IsDead && !agent.enabled)
            {
                Vector3 away = player != null ? player.transform.position + player.transform.forward * 2.2f : transform.position;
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
            if (player == null) return;
            var playerCollider = player.GetComponent<CharacterController>();
            if (playerCollider == null) return;
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(c, playerCollider, !collide);
        }

        // ---------- Boss ----------

        private void BossTick(bool playerOk)
        {
            if (!enraged && Health < MaxHealth * 0.5f)
            {
                enraged = true;
                Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
                Hud.Toast("The Burrow Mother is enraged and calls her brood!", 4f);
            }
            if (enraged && playerOk && Time.time >= nextMinion && state != State.Burrowed)
            {
                nextMinion = Time.time + 12f;
                for (int i = 0; i < 2; i++)
                    GM.Spawner.SpawnNear(transform.position, Content.Scuttler, false, true, 3f, 7f);
            }
        }

        private void StartBurrow()
        {
            burrowPhase = 0;
            hitbox.enabled = false;
            foreach (WeakPoint wp in weakPoints) wp.SetExposed(false, true);
            Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
            Hud.Toast("She burrowed! Watch the ground...", 2.5f);
            SetState(State.Burrowed, 2.5f);
        }

        private void BurrowTick(bool playerOk)
        {
            if (burrowPhase == 0)
            {
                agent.speed = 9f;
                if (playerOk) MoveTo(player.transform.position);
                if (Time.time < stateUntil) return;

                // Warning: a glowing ring where she'll come up (where you are now).
                emergeAt = playerOk ? player.transform.position : transform.position;
                warningRing = Fx.GroundRing(emergeAt, 3.2f, new Color(1f, 0.35f, 0.1f));
                Sfx.PlayAt(Sfx.Tremor, emergeAt, 1f);
                if (playerOk) player.Look.Shake(0.3f);
                burrowPhase = 1;
                stateUntil = Time.time + 1.3f;
                return;
            }

            if (Time.time < stateUntil) return;
            if (warningRing != null) Destroy(warningRing);
            if (NavMesh.SamplePosition(emergeAt, out NavMeshHit hit, 4f, NavMesh.AllAreas)) agent.Warp(hit.position);
            hitbox.enabled = true;
            foreach (WeakPoint wp in weakPoints) wp.SetExposed(true, true);
            Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
            Fx.Burst(transform.position + Vector3.up * 0.5f, new Color(0.5f, 0.4f, 0.3f), 25, 7f, 0.18f);

            if (playerOk && FlatDistance(player.transform.position) < 3.5f)
            {
                // Thrown clear of her body, so you're never stuck inside her.
                Vector3 away = player.transform.position - transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -transform.forward;
                HitPlayer(35f, away.normalized * 12f + Vector3.up * 6f, 0.9f);
            }

            nextBurrow = Time.time + (enraged ? 12f : 16f);
            Recover(1.5f);
        }

        // =====================================================================
        // Taking damage
        // =====================================================================

        public HitResult TakeHit(HitInfo hit)
        {
            var result = new HitResult { Landed = true, Zone = HitZone.Body };
            if (IsDead) return new HitResult();
            if (state == State.Burrowed)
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
            bool backstab = hit.Melee && result.Zone != HitZone.Armor && Vector3.Angle(transform.forward, hit.Direction) < 60f;
            if (backstab) multiplier *= Content.Knife.backstabMultiplier;
            float damage = hit.Damage * multiplier;

            if (result.Zone == HitZone.Weak && wp.Health > 0f && wp.Damage(damage)) OnSacDestroyed();

            Health -= damage;
            flashUntil = Time.time + 0.08f;
            flinch = 1f;
            lastDamaged = Time.time;
            aware = true;
            lastSensed = Time.time;
            if (player != null) lastKnown = player.transform.position;

            Color goo = result.Zone == HitZone.Weak ? new Color(0.3f, 1f, 0.85f)
                : result.Zone == HitZone.Armor ? new Color(1f, 0.85f, 0.4f) : baseColour;
            Fx.Burst(hit.Point, goo, result.Zone == HitZone.Armor ? 4 : 7, result.Zone == HitZone.Armor ? 5f : 3f);

            if (Grabbing == this && damage >= 15f) ReleaseGrab(true);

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
            if (IsDead || state == State.Burrowed) return new HitResult();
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
                RunFrom(player.transform.position, stolen.Count > 0 ? 22f : 5f);
                return;
            }
            warnStart = -1f;
            if (Data.role == CreatureRole.Tank) angryUntil = Time.time + 20f;
            switch (Data.role)
            {
                case CreatureRole.Fodder:
                    if (!aggressive && !night && state == State.Wander) Flee(4f);
                    else if (state == State.Wander || state == State.Investigate) SetState(State.Chase);
                    break;
                case CreatureRole.Tank:
                    angryUntil = Time.time + 20f;
                    if (state == State.Wander || state == State.Investigate) SetState(State.Chase);
                    break;
                case CreatureRole.Ambusher:
                    if (state == State.Ambush || state == State.Wander || state == State.Investigate) SetState(State.Chase);
                    break;
            }
        }

        private void OnSacDestroyed()
        {
            Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
            int left = weakPoints.FindAll(w => !w.Destroyed).Count;
            if (left == 0)
            {
                bodyDamageMul = 1f;
                Hud.Toast("All sacs destroyed: her armour cracks! Full damage everywhere.", 4f);
            }
            else
            {
                Hud.Toast($"Sac destroyed! {left} left.", 2.5f);
            }
            Stagger(2.5f);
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
                    Hud.Toast("Pack leader down: the pack scatters!", 2.5f);
                }
            }

            // Loot value is fixed at the moment of death (night kills are worth more).
            ItemData item = IsRare && Data.rareLoot != null ? Data.rareLoot : Data.loot;
            int value = item != null ? Mathf.RoundToInt(item.sellValue * Data.lootCount * (night ? GM.Balance.nightValueMultiplier : 1f) * Conditions.LootMultiplier) : 0;

            // Turn into a carcass you can harvest.
            foreach (WeakPoint w in weakPoints)
                if (w != null) Destroy(w.gameObject);
            agent.enabled = false;
            Vector3 size = Data.bodySize;
            hitbox.enabled = true;
            hitbox.size = new Vector3(size.x * 1.1f, size.y * 0.6f, size.z);
            hitbox.center = new Vector3(0f, size.y * 0.3f, 0f);
            // Scuttlers flip onto their backs; everything else rolls onto its side. The rig curls the legs.
            bool flips = Data.role == CreatureRole.Fodder;
            body.localRotation = Quaternion.Euler(0f, 0f, flips ? 165f : 75f);
            body.localPosition = bodyRest + Vector3.down * size.y * (flips ? 0.05f : 0.15f);
            if (rig != null) rig.Pose = RigPose.Dead;
            // Dead flesh goes dull (gilded stays gold).
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Material m = originalMaterials[i];
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
                renderers[i].sharedMaterial = WorldPalette.Instance.Get(c * (IsRare ? 0.85f : 0.6f), IsRare, 2.2f, Surface.Organic);
            }

            string name = (IsRare ? "Gilded " : "") + Data.displayName;
            Corpse.Make(gameObject, name, item, Data.lootCount, value, IsBoss);
            SetPlayerCollision(false); // Carcasses never block your movement (you can still target and harvest them).

            GM.RegisterKill(Data, IsRare, night);
            if (IsBoss) GM.OnBossKilled();
            Sfx.PlayAt(Sfx.Kill, transform.position, 0.8f);
            enabled = false;
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private void SetState(State next, float duration = 0f)
        {
            state = next;
            stateStart = Time.time;
            stateUntil = Time.time + duration;
            if (next == State.Wander) nextWander = 0f;
            nextPath = 0f;

            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                bool still = next == State.Tell || next == State.Attack || next == State.Recover ||
                             next == State.Stagger || next == State.Ambush;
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

        private void PickWander()
        {
            nextWander = Time.time + Random.Range(3f, 7f);
            // Scuttler rule: scavengers. Idle ones drift to fresh carcasses nearby.
            if (Data.role == CreatureRole.Fodder && Random.value < 0.35f)
                foreach (Corpse c in Corpse.All)
                    if (c != null && c.HasLoot && FlatDistance(c.transform.position) < 20f)
                    {
                        SetDestinationNear(c.transform.position + Random.insideUnitSphere * 1.5f, 3f);
                        return;
                    }
            if (leash > 0f)
            {
                // Site residents wander around their home site, and drift back if they've strayed.
                Vector2 o = Random.insideUnitCircle * leash * 0.75f;
                SetDestinationNear(home + new Vector3(o.x, 0f, o.y), 4f);
                return;
            }
            Vector2 offset = Random.insideUnitCircle * 15f;
            Vector3 centre = Data.role == CreatureRole.Ambusher ? home : transform.position;
            SetDestinationNear(centre + new Vector3(offset.x, 0f, offset.y), 4f);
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
                State.Ambush or State.Burrowed => RigPose.Hidden,
                _ => warnStart >= 0f ? RigPose.Tell : rig.Speed > 0.3f ? RigPose.Move : RigPose.Idle
            };
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 6f);

            float pitch = 0f, roll = 0f;
            switch (state)
            {
                case State.Tell:
                    pitch = attack == AttackType.TailSwipe ? 0f : attack == AttackType.Charge ? -15f : -30f;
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
            }
            if (!IsBoss && Health < MaxHealth * 0.35f && state != State.Stagger) roll += Mathf.Sin(Time.time * 8f) * 6f; // limp
            if (warnStart >= 0f)
            {
                pitch = -14f;                                   // head up, pawing: back off
                roll = Mathf.Sin(Time.time * 30f) * 3f;
            }

            body.localRotation = Quaternion.RotateTowards(body.localRotation, Quaternion.Euler(pitch, 0f, roll), 300f * dt);

            Vector3 target = bodyRest;
            if (state == State.Ambush) target += Vector3.down * Data.bodySize.y * 0.8f;
            if (state == State.Burrowed) target += Vector3.down * Data.bodySize.y * 1.3f;
            target += Vector3.back * 0.15f * flinch;
            body.localPosition = Vector3.MoveTowards(body.localPosition, target, (state == State.Burrowed ? 3f : 6f) * dt);
        }
    }
}
