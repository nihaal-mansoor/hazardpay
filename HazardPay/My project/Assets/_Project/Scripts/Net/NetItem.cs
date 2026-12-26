using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// An item lying in the world, in co-op (docs/COOP.md). The host simulates it; crewmates build the same shape
    /// when it arrives and see it moved by the NetworkTransform. Picking it up is a request to the host.
    /// Fragile haul: the host lowers Value and raises Wear when it breaks; crewmates mirror both (the item darkens).
    /// </summary>
    public class NetItem : NetworkBehaviour
    {
        public readonly NetworkVariable<int> ItemId = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<int> Count = new NetworkVariable<int>(1);
        public readonly NetworkVariable<int> Value = new NetworkVariable<int>();
        /// <summary>Damage look, in percent (0-75).</summary>
        public readonly NetworkVariable<int> Wear = new NetworkVariable<int>();

        public void ServerSpawn(ItemData item, int count, int value)
        {
            ItemId.Value = Content.IdOf(item);
            Count.Value = count;
            Value.Value = value;
            NetworkObject.Spawn();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) return;
            ItemData item = Content.ItemById(ItemId.Value);
            if (item != null) WorldItem.Build(gameObject, item, Count.Value, Value.Value, false);
            if (Wear.Value > 0 && TryGetComponent(out WorldItem built)) built.SetWear(Wear.Value / 100f);
            Value.OnValueChanged += OnValue;
            Wear.OnValueChanged += OnWear;
        }

        public override void OnNetworkDespawn()
        {
            Value.OnValueChanged -= OnValue;
            Wear.OnValueChanged -= OnWear;
        }

        private void OnValue(int _, int now)
        {
            if (TryGetComponent(out WorldItem w)) w.Value = now;
        }

        private void OnWear(int _, int now)
        {
            if (TryGetComponent(out WorldItem w)) w.SetWear(now / 100f);
        }

        /// <summary>Crewmates: something broke here (the host already played it).</summary>
        [Rpc(SendTo.NotServer)]
        public void BreakFxRpc(Vector3 at)
        {
            if (TryGetComponent(out WorldItem w)) w.Crack(at);
        }
    }
}
