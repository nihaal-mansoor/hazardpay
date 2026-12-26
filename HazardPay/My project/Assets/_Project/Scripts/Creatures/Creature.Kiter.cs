using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Creature side of the Kiter (docs/BUILD-PLAN.md T10.1): lift-off takes it off the navmesh (the agent is switched
    /// off and <see cref="KiterBehaviour.FlyTick"/> moves it), and the bladder is a weak point that drops it when popped.
    /// </summary>
    public partial class Creature
    {
        /// <summary>Floating: the navmesh agent is off and the Kiter module moves the body.</summary>
        public bool Airborne { get; private set; }
        /// <summary>The bladder was shot: the animal dropped and its bladder-sac organ bursts.</summary>
        public bool BladderPopped { get; private set; }
        /// <summary>Index into <see cref="ZoneHits"/> for bladder pops (the other three are torso, head, limbs).</summary>
        public const int BladderZone = 3;

        public CreatureRig Rig => rig;

        internal void EnterAir()
        {
            Airborne = true;
            if (agent != null && agent.enabled)
            {
                if (agent.isOnNavMesh) agent.ResetPath();
                agent.enabled = false;
            }
        }

        internal void ExitAir(Vector3 ground)
        {
            Airborne = false;
            transform.position = ground;
            if (agent != null)
            {
                agent.enabled = true;
                if (!agent.isOnNavMesh) agent.Warp(ground);
            }
            SetState(State.Wander);
        }

        private void AirborneTick(float dt)
        {
            UpdateVisuals(dt);
            KiterBehaviour k = brain != null ? brain.Get<KiterBehaviour>() : null;
            if (k != null) k.FlyTick(dt);
        }

        /// <summary>A hit on the bladder: it pops and the animal drops, however hard the hit.</summary>
        private float PopBladder(WeakPoint wp, float damage)
        {
            BladderPopped = true;
            ZoneHits[BladderZone]++;
            Particles.Burst(Puff.Goo, wp.transform.position, Vector3.up, 26, KiterModel.BagGold);
            Sfx.PlayAt(Sfx.Weak, wp.transform.position, 0.7f);
            return Mathf.Max(damage, Health + 1f);
        }

        /// <summary>Dead: legs and neck settle, a slack bladder hangs on the back (unless it was popped).</summary>
        private void KiterDied()
        {
            Airborne = false;
            KiterBody kb = GetComponent<KiterBody>();
            if (kb == null) return;
            kb.OnDeath();
            if (!BladderPopped && GetComponent<KiterParts>() == null)
                PropKit.Piece(body, LowPoly.Blob(6, 3), new Vector3(0f, 0.2f, -0.16f), new Vector3(0.5f, 0.12f, 0.5f), KiterModel.DullGold);
        }
    }
}
