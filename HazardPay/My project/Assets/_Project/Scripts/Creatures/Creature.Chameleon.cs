using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>The Creature side of the Chameleon (docs/BUILD-PLAN.md T10.2): the pounce out of an ambush.</summary>
    public partial class Creature
    {
        /// <summary>The middle of its territory (spawn point, or where its module last moved it).</summary>
        internal Vector3 HomePoint => home;

        /// <summary>Strikes a contractor out of an ambush: the fight code's lunge, wind-up and all. The fairness gate still applies.</summary>
        internal void AmbushStrike(ICreatureTarget who)
        {
            if (IsDead || replica || who == null || who.Transform == null) return;
            BecomeHostile(who.Transform.position, who);
            StartTell(AttackType.Lunge, Data.tellDuration);
        }

        /// <summary>The curled tail of a pounce on prey: the host's body shows it, crewmates copy it.</summary>
        internal bool NetCoil
        {
            get => Camouflage != null && Camouflage.Coil;
            set { if (Camouflage != null) Camouflage.Coil = value; }
        }

        private ChameleonBody camouflage;
        private bool camouflageLooked;
        private ChameleonBody Camouflage
        {
            get
            {
                if (!camouflageLooked) { camouflageLooked = true; camouflage = GetComponent<ChameleonBody>(); }
                return camouflage;
            }
        }

        /// <summary>One frame of a module's own lunge (on the navmesh).</summary>
        internal void EcoLunge(Vector3 step)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(step);
        }
    }
}
