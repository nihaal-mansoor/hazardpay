using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.UI;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// What the animals of Regions 2 to 5 (<see cref="SpeciesKit"/>, <see cref="SpeciesRules"/>) and their brain modules may do with
    /// a <see cref="Creature"/>. Moving and hurting is for the host only.
    /// </summary>
    public partial class Creature
    {
        private SpeciesKit kit;
        private SpeciesRules rules;

        /// <summary>Set for the animals of Regions 2 to 5.</summary>
        public SpeciesKit Kit => kit;
        public SpeciesRules Rules => rules;

        // ---------- what it knows ----------

        public float MaximumHealth => MaxHealth;
        public bool Enraged => enraged;
        public bool Staggered => state == State.Stagger;
        public bool WindingUp => state == State.Tell;
        public bool Striking => state == State.Attack;
        public bool Recovering => state == State.Recover;
        public bool Leaving => state == State.Leaving;
        public bool Fighting => hostile || hunter;
        /// <summary>The move it is winding up or carrying out (0 to 3), or -1.</summary>
        public int Move => (state == State.Tell || state == State.Attack) && attack >= AttackType.Move0 ? attack - AttackType.Move0 : -1;
        /// <summary>Seconds in the current state, and the share of the wind-up that is over.</summary>
        public float StateTime => Time.time - stateStart;
        public float TellShare => state == State.Tell ? Mathf.Clamp01(StateTime / Mathf.Max(0.05f, stateUntil - stateStart)) : 0f;
        public Transform BodyPivot => body;
        public NavMeshAgent Agent => agent;
        /// <summary>Where the target stood when the wind-up began, and the way there.</summary>
        public Vector3 AimPoint => attackTarget;
        public Vector3 AimDirection { get => attackDir; set => attackDir = value; }
        /// <summary>Damage per attack with its variant's bonus.</summary>
        public float Damage => Data.attackDamage * damageMul;
        /// <summary>What a body shot does (1 = full).</summary>
        public float BodyDamage { get => bodyDamageMul; set => bodyDamageMul = value; }
        public bool SeesTarget => HasLineOfSight();

        private float lift;
        /// <summary>
        /// How far the body is above (or, below 0, under) the ground it stands on, colliders and all: hanging from a tree, under the
        /// sand or water. The host sets it, everyone sees it.
        /// </summary>
        public float Lift
        {
            get => lift;
            set
            {
                float by = value - lift;
                if (Mathf.Abs(by) < 0.0001f || IsDead && value != 0f) return;
                lift = value;
                Vector3 up = Vector3.up * by;
                bodyRest += up;
                body.localPosition += up;
                hitbox.center += up;
                if (solid != null) solid.transform.localPosition += up;
            }
        }

        /// <summary>Its body hangs so high that the buggy, a trap or a boot passes under it, or is so deep in the ground that they pass over it.</summary>
        public bool OverHead => lift > 1.8f || lift < -1f;

        // ---------- moving ----------

        /// <summary>Walks to a point at its chasing speed times <paramref name="pace"/>.</summary>
        public void RulesMove(Vector3 to, float pace = 1f)
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.speed = EcoBaseSpeed * 1.15f * pace;
            MoveTo(to);
        }

        /// <summary>Stops where it is.</summary>
        public void RulesStand()
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            if (agent.hasPath) agent.ResetPath();
            agent.velocity = Vector3.zero;
        }

        public void RulesFace(Vector3 direction, float degreesPerSecond = 400f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), degreesPerSecond * Time.deltaTime);
        }

        /// <summary>Slides over the ground this frame, without a path. True: something solid is in the way (it stops there).</summary>
        public bool RulesSlide(Vector3 direction, float speed, float dt, float probe = 0.5f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return false;
            direction.Normalize();
            Vector3 eye = transform.position + Vector3.up * Mathf.Max(0.6f, Data.bodySize.y * 0.5f);
            if (Physics.SphereCast(eye, probe, direction, out RaycastHit hit, Radius + 0.4f + speed * dt, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && IsObstacle(hit.collider) && hit.normal.y < 0.6f)
                return true;
            if (agent.enabled && agent.isOnNavMesh)
            {
                Vector3 before = transform.position;
                agent.Move(direction * speed * dt);
                Vector3 moved = transform.position - before;
                moved.y = 0f;
                return speed * dt > 0.02f && moved.magnitude < speed * dt * 0.2f; // the end of the walkable ground
            }
            return false;
        }

        /// <summary>Puts it somewhere else on the walkable ground (it came up out of the sand, dropped from a tree).</summary>
        public bool RulesWarp(Vector3 to, float search = 4f)
        {
            if (!NavMesh.SamplePosition(to, out NavMeshHit hit, search, NavMesh.AllAreas)) return false;
            if (agent.enabled) agent.Warp(hit.position); else transform.position = hit.position;
            return true;
        }

        // ---------- fighting ----------

        /// <summary>Starts winding up a move (0 to 3); <see cref="SpeciesRules.Strike"/> follows after <paramref name="seconds"/>.</summary>
        public void RulesTell(int move, float seconds) => StartTell(AttackType.Move0 + move, seconds);

        /// <summary>Turns on this contractor (or whoever it was hunting) and fights.</summary>
        public void RulesFight(ICreatureTarget who)
        {
            if (who == null || who.Transform == null || IsDead) return;
            BecomeHostile(who.Transform.position, who);
            if (state != State.Tell && state != State.Attack && state != State.Stagger && state != State.Recover) SetState(State.Chase);
        }

        /// <summary>Loses interest and goes home, deaf to the crew for a while.</summary>
        public void RulesGiveUp(float calmSeconds = 8f) => GiveUp(calmSeconds);

        /// <summary>Stunned: it stands still with its soft spots open.</summary>
        public void RulesStagger(float seconds) => Stagger(seconds);

        public void RulesHeal(float amount) => Health = Mathf.Min(MaxHealth, Health + amount);

        /// <summary>Ends the attack early and waits.</summary>
        public void RulesRecover(float seconds) => Recover(seconds);

        /// <summary>Hurts one contractor. <paramref name="push"/> throws them (up included).</summary>
        public void RulesHit(ICreatureTarget who, float damage, Vector3 push, float shake = 0.4f)
        {
            if (who == null || !who.Alive || who.Transform == null || GM.Ship.Contains(who.Transform.position)) return;
            who.Hurt(damage * damageMul, push, shake);
        }

        /// <summary>Everyone within <paramref name="radius"/> of a point (flat distance, at most <paramref name="height"/> above it) is hurt and thrown away from it. How many were hit.</summary>
        public int RulesBlast(Vector3 at, float radius, float damage, float push, float up, float shake = 0.6f, float height = 3f)
        {
            int n = 0;
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null) continue;
                Vector3 away = t.Transform.position - at;
                float over = away.y;
                away.y = 0f;
                if (away.magnitude < radius * 2.5f) t.Shake(shake * 0.5f);
                if (away.magnitude > radius || over > height || over < -height) continue;
                away = away.sqrMagnitude < 0.01f ? transform.forward : away.normalized;
                RulesHit(t, damage, away * push + Vector3.up * up, shake);
                n++;
            }
            return n;
        }

        /// <summary>The closest living contractor who is not aboard, or null.</summary>
        public ICreatureTarget NearestContractor(float within = 999f)
        {
            ICreatureTarget best = null;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null || GM.Ship.Contains(t.Transform.position)) continue;
                float d = FlatDistance(t.Transform.position);
                if (d < within) { within = d; best = t; }
            }
            return best;
        }

        /// <summary>This contractor stands on it (or on something of it) rather than beside it.</summary>
        public bool IsRiding(ICreatureTarget t, float reach, float above) =>
            t != null && t.Alive && t.Transform != null && FlatDistance(t.Transform.position) < reach && t.Transform.position.y - transform.position.y > above;

        /// <summary>A line for the whole crew.</summary>
        public static void RulesAnnounce(string line, float seconds = 4f) => Announce(line, seconds);

        // ---------- the plumbing ----------

        internal void SendCast(int what, Vector3 at)
        {
            if (link != null && link.IsSpawned && !replica) link.CastRpc(what, at);
        }

        /// <summary>From a crewmate's copy to the real one on the host (<see cref="SpeciesRules.OnTold"/>).</summary>
        internal void SendTold(int what, Vector3 at)
        {
            if (!replica) ReceiveTold(what, at);
            else if (link != null && link.IsSpawned) link.ToldRpc(what, at);
        }

        internal void ReceiveTold(int what, Vector3 at)
        {
            if (rules != null && !IsDead) rules.OnTold(what, at);
        }

        internal void ReceiveCast(int what, Vector3 at)
        {
            if (rules != null && !IsDead) rules.OnCast(what, at);
        }

        private static bool IsMove(AttackType a) => a >= AttackType.Move0;

        private void SetUpRules()
        {
            rules = GetComponent<SpeciesRules>();
            if (rules == null) return;
            rules.Owner = this;
            rules.WeakPoints = weakPoints;
        }

        private void WildChase(Vector3 playerPos, float distance, bool ready)
        {
            if (ready && distance <= Radius + Data.attackRange + 1f && HasLineOfSight()) StartTell(AttackType.Lunge, Data.tellDuration);
            else MoveTo(playerPos);
        }

        /// <summary>An animal's own weak point was destroyed.</summary>
        private void KitWeakPointGone(WeakPoint w)
        {
            Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
            Particles.Burst(Puff.Goo, w.transform.position, Vector3.up, 20, new Color(1f, 0.6f, 0.25f));
            rules.OnWeakPointGone(w, weakPoints.FindAll(x => x != null && x.Health > 0f && !x.Destroyed).Count);
        }

        private string BossEnrageLine => kit != null ? kit.EnrageLine : IsBullKiter ? "The Bull Kiter is enraged!" : "The Burrow Mother is enraged and calls her brood!";
        private bool LeavesUpward => IsBullKiter || kit != null && kit.LeavesUpward;
    }
}
