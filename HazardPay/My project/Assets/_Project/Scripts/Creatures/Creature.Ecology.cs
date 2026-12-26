using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// What the ecosystem modules (docs/BUILD-PLAN.md T5 part b: <see cref="FoodChain"/>, <see cref="Scavenger"/>) need from a
    /// <see cref="Creature"/>: moving and posing it while a module is in charge, and being bitten by another creature.
    /// Nothing here runs for a creature without a Brain.
    /// </summary>
    public partial class Creature
    {
        /// <summary>It is stalking or chasing prey right now (a Kiter lifts off when one is close).</summary>
        public bool IsPredating => brain != null && (brain.Driver is FoodChain || (stalker != null && stalker.Phase == StalkerPhase.Prey));

        /// <summary>The state is one of the calm ones the Brain runs (Wander, Investigate, Watch, Flee).</summary>
        internal bool BrainInCalmState => state == State.Wander || state == State.Investigate || state == State.Watch || state == State.Flee;

        /// <summary>Killed by another creature (no kill credit, XP or deeds for the crew).</summary>
        public bool KilledByCreature { get; private set; }

        /// <summary>Its walking speed with the day/night and condition modifiers (what the Brain would use).</summary>
        internal float EcoBaseSpeed
        {
            get
            {
                bool night = GM != null && GM.DayCycle != null && GM.DayCycle.IsNight;
                float s = Data.moveSpeed * speedMul * (night ? Data.nightSpeedMultiplier : 1f);
                if (!IsBoss && Health < MaxHealth * 0.35f) s *= 0.75f;
                return s;
            }
        }

        /// <summary>Walk to a point at <paramref name="speed"/> (the path is refreshed every 0.2 s).</summary>
        internal void EcoMove(Vector3 to, float speed)
        {
            if (state != State.Wander) SetState(State.Wander);
            brainGrazing = false;
            if (!agent.enabled || !agent.isOnNavMesh) return;
            agent.speed = speed;
            agent.isStopped = false;
            if (Time.time < nextPath) return;
            nextPath = Time.time + 0.2f;
            SetDestinationNear(to, 3f);
        }

        /// <summary>Stand still; with <paramref name="headDown"/> the grazing pose (feeding, pulling).</summary>
        internal void EcoStand(bool headDown)
        {
            if (state != State.Wander) SetState(State.Wander);
            brainGrazing = headDown;
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = 0f;
                if (agent.hasPath) agent.ResetPath();
                agent.isStopped = true;
            }
        }

        /// <summary>The tell pose: stopped, head up, facing something, with a soft call now and then (the Watch state).</summary>
        internal void EcoTell(Vector3 toward, bool call)
        {
            brainGrazing = false;
            if (state != State.Watch)
            {
                SetState(State.Watch);
                nextGrowl = 0f;
            }
            Face(toward - transform.position);
            if (call && Time.time >= nextGrowl)
            {
                nextGrowl = Time.time + Random.Range(1.2f, 2f);
                Sfx.PlayAt(Data.role == CreatureRole.Tank ? Sfx.Charge : Sfx.Tell, transform.position, 0.3f);
            }
        }

        internal void EcoFace(Vector3 direction) => Face(direction);
        internal float EcoDistance(Vector3 p) => FlatDistance(p);
        internal bool EcoOnNavMesh => agent != null && agent.enabled && agent.isOnNavMesh;

        /// <summary>Another creature bites it (predation). No credit goes to the crew; a kill leaves an ordinary carcass.</summary>
        internal bool EcoBitten(Creature by, float damage)
        {
            if (IsDead || replica || by == null) return false;
            Health -= damage;
            flashUntil = Time.time + 0.08f;
            flinch = 1f;
            Vector3 push = transform.position - by.transform.position;
            push.y = 0f;
            if (push.sqrMagnitude > 0.01f) SetFlinch(push.normalized);
            lastDamaged = Time.time;
            if (brain != null) brain.OnHurt(null, by.transform.position); // alarm, flight, a grudge against nobody in particular
            Sfx.PlayAt(Sfx.Hiss, transform.position, 0.35f);
            if (Health <= 0f)
            {
                KilledByCreature = true;
                Die();
            }
            return true;
        }
    }
}
