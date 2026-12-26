using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>Held in a Bear Trap: no walking, no attacking, no lift-off until it lets go.</summary>
    public partial class Creature
    {
        private float trappedUntil, nextStruggle;

        public bool Trapped => Time.time < trappedUntil;

        /// <summary>Walking, grown and no boss: something a trap on the ground can close on.</summary>
        public bool CanBeTrapped => !IsDead && !replica && !IsBoss && !Airborne && !OverHead && !Trapped && isActiveAndEnabled;

        /// <summary>Host: held this long, and hurt. No hit is recorded on a body zone, so its organs are unharmed.</summary>
        public void Trap(float seconds, float damage)
        {
            if (!CanBeTrapped) return;
            if (Grabbing == this) ReleaseGrab(false);
            EndCall();
            Health -= damage;
            flashUntil = Time.time + 0.08f;
            flinch = 1f;
            lastDamaged = Time.time;
            if (Health <= 0f) { Die(); return; }
            trappedUntil = Time.time + seconds;
            if (Data.role != HazardPay.Data.CreatureRole.Stalker) SetState(State.Stagger, seconds);
            Sfx.PlayAt(Sfx.Hurt, transform.position, 0.8f);
        }

        private void TrapTick(float dt)
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                if (agent.hasPath) agent.ResetPath();
                agent.velocity = Vector3.zero;
            }
            if (Time.time >= nextStruggle)
            {
                nextStruggle = Time.time + 0.7f;
                flinch = 1f;
                SetFlinch(Random.insideUnitSphere);
            }
            UpdateVisuals(dt);
        }
    }
}
