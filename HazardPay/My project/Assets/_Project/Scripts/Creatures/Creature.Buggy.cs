using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// What the buggy needs from a creature (docs/BUILD-PLAN.md, T4): getting run over, and being hunted by creatures that would rather
    /// chew on the buggy than on you.
    /// </summary>
    public partial class Creature
    {
        /// <summary>When the buggy last hit it (Time.time). A death within <see cref="RoadkillWindow"/> of that is roadkill.</summary>
        public float LastBuggyHit { get; private set; } = -99f;

        /// <summary>A kill this soon after the buggy's blow counts as roadkill (every organ bursts).</summary>
        public const float RoadkillWindow = 0.6f;

        /// <summary>It is angry and fighting right now (the buggy can be its target).</summary>
        public bool IsHostileAndFighting => !IsDead && !replica && hostile && IsEngaged && !OverHead;

        /// <summary>What its bite does to the buggy's steel: that takes weight, not sharp teeth (kilograms, times its rage).</summary>
        public float BuggyDamageScale => BodyMass * damageMul;

        /// <summary>Its body mass in kilograms (small 35, medium 120, large 380, boss 900).</summary>
        public float BodyMass => (kit != null ? kit.MassKg : Carcass.ClassMass(Data.role)) * (IsRare ? 1.05f : 1f);

        /// <summary>Its body radius (how close it must be to bite the buggy).</summary>
        public float BodyRadius => Radius;

        /// <summary>Distance from it to the player (or crewmate) it hunts; large if none.</summary>
        public float DistanceToTarget => player != null && player.Transform != null ? Vector3.Distance(transform.position, player.Transform.position) : 999f;

        /// <summary>The buggy pushes it out of the way (one step). A Chameleon that lay hidden there gives up its spot.</summary>
        internal void Shouldered(Vector3 from, Vector3 step)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(step);
            else transform.position += step;
            if (Brain != null) Brain.Get<ChameleonBehaviour>()?.Disturbed(from);
        }

        /// <summary>The next corner on its way and how fast it wants to go there (false while it stands or flies).</summary>
        internal bool WalkingTo(out Vector3 goal, out Vector3 pace)
        {
            goal = pace = Vector3.zero;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || agent.isStopped || !agent.hasPath) return false;
            goal = agent.steeringTarget;
            pace = Vector3.ProjectOnPlane(agent.desiredVelocity, Vector3.up);
            return pace.sqrMagnitude > 0.04f;
        }

        /// <summary>The buggy ran into it: damage from the impact speed, and a note so a death counts as roadkill.</summary>
        public HitResult BuggyRam(float speed, Collider collider, Vector3 point, Vector3 direction)
        {
            LastBuggyHit = Time.time;
            return TakeHit(new HitInfo
            {
                Damage = speed * speed * 1.2f, WeakMultiplier = 1f, Collider = collider, Point = point,
                Direction = direction, Melee = false, StaggerBonus = speed * 2f
            });
        }
    }
}
