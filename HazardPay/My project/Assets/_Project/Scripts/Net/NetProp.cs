using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// A networked physics prop built in code (BUILD-PLAN S1): the prefab is only a NetworkObject, an owner-authoritative
    /// NetworkTransform (all rotation axes), a <see cref="NetCarryable"/> and this. The host builds the object on the instance
    /// and spawns it with its <see cref="Kind"/>; every other machine builds the same thing when it arrives (like NetItem does
    /// for items). New physics objects add a Kind and a case in <see cref="Build"/>.
    /// </summary>
    public class NetProp : NetworkBehaviour
    {
        public enum Kind { None, Sled, Lure, JerryCan }

        public readonly NetworkVariable<int> PropKind = new NetworkVariable<int>();
        /// <summary>What this one is (the lure: region, plus 256 for a prime one) and a live value (the lure's heat).</summary>
        public readonly NetworkVariable<int> PropData = new NetworkVariable<int>();
        public readonly NetworkVariable<float> PropValue = new NetworkVariable<float>();

        /// <summary>Host: the object is already built on this instance; publish what it is and spawn it.</summary>
        public void ServerSpawn(Kind kind)
        {
            PropKind.Value = (int)kind;
            NetworkObject.Spawn();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) return;
            Build((Kind)PropKind.Value);
        }

        private void Build(Kind kind)
        {
            switch (kind)
            {
                case Kind.Sled: Vehicles.Sled.BuildOn(gameObject); break;
                case Kind.Lure: World.LureSac.BuildOn(gameObject, PropData.Value & 255, (PropData.Value & 256) != 0); break;
                case Kind.JerryCan: Vehicles.JerryCan.BuildOn(gameObject); break;
            }
        }

        /// <summary>A crewmate pours the can they carried to the buggy: the host checks it is there, fills the tank and removes the can.</summary>
        [Rpc(SendTo.Server)]
        public void PourRpc()
        {
            Vehicles.Buggy buggy = Vehicles.Buggy.Instance;
            if (buggy == null || Vector3.Distance(transform.position, buggy.transform.position) > PourReach) return;
            GetComponent<Vehicles.JerryCan>()?.ServerPour(buggy);
        }

        private const float PourReach = 8f;
    }
}
