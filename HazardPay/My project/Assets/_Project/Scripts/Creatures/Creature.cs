using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// A creature's behaviour. Simple states: wander, flee, chase, wind up an attack (the "tell"),
    /// recover, and hide in ambush. Day and night change how aggressive each role is.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class Creature : MonoBehaviour
    {
        public static readonly List<Creature> Alive = new List<Creature>();

        private enum State { Wander, Flee, Chase, Tell, Recover, Ambush }

        public CreatureData Data { get; private set; }
        public bool IsRare { get; private set; }
        public bool IsDead { get; private set; }
        public float Health { get; private set; }

        private State state;
        private float stateUntil, nextWanderTime, nextAttackTime, flashUntil, angryUntil, nextRareCall, nextMinionTime;
        private bool aggressive, bossEnraged;
        private NavMeshAgent agent;
        private Transform body;
        private Vector3 bodyRestLocal;
        private Renderer bodyRenderer;
        private Material normalMaterial, flashMaterial;
        private PlayerRefs player;

        private float Radius => Mathf.Max(Data.bodySize.x, Data.bodySize.z) * 0.5f;

        private void OnEnable() => Alive.Add(this);
        private void OnDisable() => Alive.Remove(this);

        // ---------- Creation ----------

        public static Creature Build(CreatureData data, Vector3 position, bool rare, bool aggressive, bool ambush, PlayerRefs player)
        {
            WorldPalette palette = WorldPalette.Instance;
            Vector3 size = data.bodySize;

            var root = new GameObject(data.displayName + (rare ? " (Gilded)" : ""));
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));

            var hitbox = root.AddComponent<BoxCollider>();
            hitbox.size = size;
            hitbox.center = new Vector3(0f, size.y / 2f, 0f);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = Mathf.Max(size.x, size.z) * 0.45f;
            agent.height = Mathf.Max(0.5f, size.y);
            agent.speed = data.moveSpeed;
            agent.angularSpeed = 400f;
            agent.acceleration = 30f;
            agent.autoBraking = true;
            agent.stoppingDistance = data.attackRange * 0.7f;

            // Visual body (moves for the attack tell and the ambush), with eyes and a weak point.
            var pivot = new GameObject("Body").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, size.y / 2f, 0f);

            Color colour = rare ? new Color(1f, 0.78f, 0.2f) : data.colour;
            GameObject mesh = Visual(pivot, Vector3.zero, size, palette.Get(colour, rare));
            Color eyeColour = data.role == CreatureRole.Boss ? new Color(1f, 0.2f, 0.1f) : new Color(1f, 0.85f, 0.3f);
            float eye = Mathf.Max(0.07f, size.x * 0.08f);
            Visual(pivot, new Vector3(-size.x * 0.22f, size.y * 0.2f, size.z * 0.5f), Vector3.one * eye, palette.Get(eyeColour, true));
            Visual(pivot, new Vector3(size.x * 0.22f, size.y * 0.2f, size.z * 0.5f), Vector3.one * eye, palette.Get(eyeColour, true));

            GameObject weak = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            weak.name = "WeakPoint";
            weak.transform.SetParent(pivot, false);
            float weakSize = Mathf.Min(size.x, size.y) * 0.55f;
            weak.transform.localPosition = new Vector3(0f, size.y * 0.5f, -size.z * 0.15f);
            weak.transform.localScale = Vector3.one * weakSize;
            weak.GetComponent<Renderer>().sharedMaterial = palette.Get(new Color(0.3f, 1f, 0.85f), true);
            weak.AddComponent<WeakPoint>();

            var creature = root.AddComponent<Creature>();
            creature.Init(data, rare, aggressive, ambush, player, pivot, mesh.GetComponent<Renderer>(),
                palette.Get(colour, rare), palette.Get(Color.white, true));
            return creature;
        }

        private static GameObject Visual(Transform parent, Vector3 localPos, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private void Init(CreatureData data, bool rare, bool isAggressive, bool ambush, PlayerRefs target,
            Transform bodyPivot, Renderer renderer, Material normal, Material flash)
        {
            Data = data;
            IsRare = rare;
            Health = data.maxHealth;
            aggressive = isAggressive;
            player = target;
            body = bodyPivot;
            bodyRestLocal = bodyPivot.localPosition;
            bodyRenderer = renderer;
            normalMaterial = normal;
            flashMaterial = flash;
            agent = GetComponent<NavMeshAgent>();
            nextMinionTime = Time.time + 8f;
            SetState(ambush ? State.Ambush : State.Wander);
            if (ambush) body.localPosition = bodyRestLocal + Vector3.down * data.bodySize.y * 0.8f;
        }

        // ---------- Behaviour ----------

        private void Update()
        {
            if (IsDead) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != RunState.Landed || !agent.isOnNavMesh) return;

            UpdateVisuals();

            bool playerOk = player != null && player.Health.IsAlive;
            bool playerInShip = playerOk && gm.Ship.Contains(player.transform.position);
            float distance = playerOk ? Vector3.Distance(transform.position, player.transform.position) : 999f;
            bool night = gm.DayCycle.IsNight;
            float speedMultiplier = night ? Data.nightSpeedMultiplier : 1f;

            if (IsRare && Time.time >= nextRareCall)
            {
                nextRareCall = Time.time + 3.5f;
                Sfx.PlayAt(Sfx.Rare, transform.position, 1f);
            }

            if (Data.role == CreatureRole.Boss) BossUpdate(gm);

            switch (state)
            {
                case State.Ambush:
                    if (playerOk && !playerInShip && distance < 7f)
                    {
                        Sfx.PlayAt(Sfx.Tell, transform.position, 1f);
                        SetState(State.Chase);
                    }
                    break;

                case State.Tell:
                    FacePlayer();
                    if (Time.time >= stateUntil)
                    {
                        TryHitPlayer();
                        SetState(State.Recover, 0.5f);
                    }
                    break;

                case State.Recover:
                    if (Time.time >= stateUntil) SetState(State.Chase);
                    break;

                case State.Flee:
                    agent.speed = Data.moveSpeed * 1.4f * speedMultiplier;
                    if (Time.time >= stateUntil || !playerOk) SetState(State.Wander);
                    else if (Time.time >= nextWanderTime) FleeFrom(player.transform.position);
                    break;

                case State.Chase:
                    if (!playerOk || playerInShip || (!WantsToChase(night) && distance > 8f))
                    {
                        SetState(State.Wander);
                        break;
                    }
                    agent.speed = Data.moveSpeed * speedMultiplier * (bossEnraged ? 1.35f : 1f) * (Data.role == CreatureRole.Ambusher ? 1f : 1.15f);
                    agent.SetDestination(player.transform.position);
                    if (distance <= Data.attackRange + Radius && Time.time >= nextAttackTime)
                    {
                        Sfx.PlayAt(Sfx.Tell, transform.position, 1f);
                        SetState(State.Tell, Data.tellDuration);
                    }
                    break;

                default: // Wander
                    agent.speed = Data.moveSpeed * 0.5f * speedMultiplier;
                    if (playerOk && !playerInShip && WantsToChase(night) && distance < AggroRange(night))
                    {
                        SetState(State.Chase);
                        break;
                    }
                    if (Time.time >= nextWanderTime || (!agent.pathPending && agent.remainingDistance < 0.5f))
                        PickWanderTarget();
                    break;
            }
        }

        private bool WantsToChase(bool night) =>
            Data.role == CreatureRole.Boss || Data.role == CreatureRole.Ambusher || aggressive ||
            Time.time < angryUntil || (night && Data.role == CreatureRole.Fodder);

        private float AggroRange(bool night)
        {
            if (Data.role == CreatureRole.Boss) return 999f;
            if (aggressive || Time.time < angryUntil) return 30f;
            return night ? Data.nightAggressionRange : 12f;
        }

        private void TryHitPlayer()
        {
            nextAttackTime = Time.time + Data.attackCooldown;
            if (player == null || !player.Health.IsAlive) return;
            float distance = Vector3.Distance(transform.position, player.transform.position);
            if (distance <= Data.attackRange + Radius + 0.7f) player.Health.TakeDamage(Data.attackDamage);
        }

        private void BossUpdate(GameManager gm)
        {
            if (!bossEnraged && Health < Data.maxHealth * 0.5f)
            {
                bossEnraged = true;
                Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
                Hud.Toast("The Burrow Mother is enraged and calls her brood!", 4f);
            }
            if (bossEnraged && Time.time >= nextMinionTime)
            {
                nextMinionTime = Time.time + 12f;
                for (int i = 0; i < 2; i++)
                    gm.Spawner.SpawnNear(transform.position, Content.Scuttler, false, true, 3f, 7f);
            }
        }

        // ---------- Taking damage ----------

        /// <summary>Returns true if this hit killed the creature.</summary>
        public bool TakeDamage(float amount)
        {
            if (IsDead) return false;
            Health -= amount;
            flashUntil = Time.time + 0.08f;

            bool night = GameManager.Instance != null && GameManager.Instance.DayCycle.IsNight;
            switch (Data.role)
            {
                case CreatureRole.Fodder:
                    if (!aggressive && !night) SetState(State.Flee, 4f);
                    else if (state == State.Wander) SetState(State.Chase);
                    break;
                case CreatureRole.Tank:
                    angryUntil = Time.time + 15f;
                    if (state == State.Wander) SetState(State.Chase);
                    break;
                case CreatureRole.Ambusher:
                    if (state == State.Ambush || state == State.Wander) SetState(State.Chase);
                    break;
            }

            if (Health > 0f) return false;
            Die(night);
            return true;
        }

        private void Die(bool night)
        {
            IsDead = true;
            GameManager gm = GameManager.Instance;

            ItemData item = IsRare && Data.rareLoot != null ? Data.rareLoot : Data.loot;
            if (item != null && Data.lootCount > 0)
            {
                float multiplier = night ? gm.Balance.nightValueMultiplier : 1f;
                int value = Mathf.RoundToInt(item.sellValue * Data.lootCount * multiplier);
                WorldItem.Spawn(item, Data.lootCount, value, transform.position + Vector3.up * (Data.bodySize.y * 0.5f + 0.3f));
            }

            gm.RegisterKill(Data, IsRare, night);
            if (Data.role == CreatureRole.Boss) gm.OnBossKilled();
            Destroy(gameObject);
        }

        // ---------- Movement helpers ----------

        private void SetState(State next, float duration = 0f)
        {
            state = next;
            stateUntil = Time.time + duration;
            if (next == State.Wander || next == State.Flee) nextWanderTime = 0f;
            if (agent != null && agent.isOnNavMesh)
                agent.isStopped = next == State.Tell || next == State.Recover || next == State.Ambush;
            if (next == State.Chase && body != null) body.localPosition = bodyRestLocal;
        }

        private void PickWanderTarget()
        {
            nextWanderTime = Time.time + Random.Range(3f, 7f);
            Vector2 offset = Random.insideUnitCircle * 15f;
            Vector3 target = transform.position + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 4f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        private void FleeFrom(Vector3 threat)
        {
            nextWanderTime = Time.time + 1f;
            Vector3 away = transform.position - threat;
            away.y = 0f;
            Vector3 target = transform.position + away.normalized * 10f;
            if (NavMesh.SamplePosition(target, out NavMeshHit hit, 5f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        private void FacePlayer()
        {
            if (player == null) return;
            Vector3 to = player.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);
        }

        private void UpdateVisuals()
        {
            bodyRenderer.sharedMaterial = Time.time < flashUntil ? flashMaterial : normalMaterial;

            // The tell: the creature rears up before it strikes.
            float pitch = state == State.Tell ? -28f : 0f;
            body.localRotation = Quaternion.RotateTowards(body.localRotation, Quaternion.Euler(pitch, 0f, 0f), 220f * Time.deltaTime);

            Vector3 target = state == State.Ambush ? bodyRestLocal + Vector3.down * Data.bodySize.y * 0.8f : bodyRestLocal;
            body.localPosition = Vector3.MoveTowards(body.localPosition, target, 5f * Time.deltaTime);
        }
    }
}
