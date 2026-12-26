using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// A creature in co-op (docs/COOP.md). The host's Creature runs the AI; this publishes what crewmates need to
    /// draw it (position comes from the NetworkTransform). On a crewmate's machine it builds the replica body when
    /// it arrives, and carries their hits, kicks and harvests back to the host.
    /// </summary>
    public class NetCreature : NetworkBehaviour
    {
        // What it is (set once, before spawning).
        public readonly NetworkVariable<int> DataId = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<bool> Rare = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> Variant = new NetworkVariable<int>();
        public readonly NetworkVariable<bool> Leader = new NetworkVariable<bool>();
        public readonly NetworkVariable<float> Scale = new NetworkVariable<float>(1f);

        // What it's doing.
        public readonly NetworkVariable<int> AiState = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Attack = new NetworkVariable<int>();
        public readonly NetworkVariable<bool> Warning = new NetworkVariable<bool>();
        public readonly NetworkVariable<float> Health = new NetworkVariable<float>();
        public readonly NetworkVariable<int> Sacs = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Mashes = new NetworkVariable<int>();
        public readonly NetworkVariable<ulong> GrabTarget = new NetworkVariable<ulong>(ulong.MaxValue);

        /// <summary>A Chameleon gathering itself for a pounce on prey (its tail curls).</summary>
        public readonly NetworkVariable<bool> Coil = new NetworkVariable<bool>();

        /// <summary>The Stalker's phase, stance, stage and stolen gun, packed (Creature.StalkerNet).</summary>
        public readonly NetworkVariable<int> Stalker = new NetworkVariable<int>();

        /// <summary>What an animal of Regions 2 to 5 is up to (SpeciesRules.Mode and Point), and how far off the ground its body is.</summary>
        public readonly NetworkVariable<int> Mode = new NetworkVariable<int>();
        public readonly NetworkVariable<Vector3> Point = new NetworkVariable<Vector3>();
        public readonly NetworkVariable<float> Lift = new NetworkVariable<float>();

        // Its carcass.
        public readonly NetworkVariable<bool> Dead = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> LootId = new NetworkVariable<int>(-1);
        public readonly NetworkVariable<int> LootCount = new NetworkVariable<int>();
        public readonly NetworkVariable<int> LootValue = new NetworkVariable<int>();
        /// <summary>The body's size, and whose kill it was ("" when it counts for nobody: another creature killed it).</summary>
        public readonly NetworkVariable<float> BodySize = new NetworkVariable<float>(1f);
        public readonly NetworkVariable<FixedString64Bytes> KilledBy = new NetworkVariable<FixedString64Bytes>();
        /// <summary>Crossbow bolts stuck in it (alive: <see cref="Creature.BoltsStuck"/>; dead: <see cref="Carcass.Bolts"/>). Host-written.</summary>
        public readonly NetworkVariable<int> Bolts = new NetworkVariable<int>();

        private Creature creature;
        private bool seenAlive;

        /// <summary>Host: called by Creature.Build once the creature is complete.</summary>
        public void ServerSpawn(Creature c, bool leader)
        {
            creature = c;
            DataId.Value = Content.IdOf(c.Data);
            Rare.Value = c.IsRare;
            Variant.Value = (int)c.Variant;
            Leader.Value = leader;
            Scale.Value = c.SizeScale;
            Publish();
            NetworkObject.Spawn();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) return;
            CreatureData data = Content.CreatureById(DataId.Value);
            if (data == null) return;
            Creature.NextScale = Scale.Value;
            creature = Creature.Build(data, transform.position, Rare.Value, false, false, (CreatureVariant)Variant.Value, null, Leader.Value, gameObject);
            seenAlive = !Dead.Value; // joined after it died: not a kill this crewmate was there for
            Apply();
        }

        private void Update()
        {
            if (!IsSpawned || creature == null) return;
            if (IsServer) Publish();
            else Apply();
        }

        private void Publish()
        {
            Carcass body = creature.IsDead ? creature.GetComponent<Carcass>() : null;
            int bolts = body != null ? body.Bolts : creature.BoltsStuck;
            if (Bolts.Value != bolts) Bolts.Value = bolts;
            if (creature.IsDead) return;
            AiState.Value = creature.NetState;
            Attack.Value = creature.NetAttack;
            Warning.Value = creature.NetWarning;
            Health.Value = creature.Health;
            Sacs.Value = creature.NetSacs;
            Mashes.Value = creature.NetMashes;
            GrabTarget.Value = creature.NetGrabTarget;
            Stalker.Value = creature.StalkerNet;
            Coil.Value = creature.NetCoil;
            if (creature.Rules == null) return;
            Mode.Value = creature.Rules.Mode;
            Point.Value = creature.Rules.Point;
            Lift.Value = Mathf.Round(creature.Lift * 20f) / 20f;
        }

        private void Apply()
        {
            if (creature.IsDead) return;
            creature.StalkerNet = Stalker.Value;
            creature.NetCoil = Coil.Value;
            if (creature.Rules != null)
            {
                creature.Rules.Point = Point.Value;
                creature.Rules.Mode = Mode.Value;
                creature.Lift = Lift.Value;
            }
            creature.ApplyNet(AiState.Value, Attack.Value, Warning.Value, Health.Value, Sacs.Value, Mashes.Value, GrabTarget.Value);
            if (Dead.Value) creature.ReplicaDie(Content.ItemById(LootId.Value), LootCount.Value, LootValue.Value, BodySize.Value, seenAlive ? KilledBy.Value.ToString() : "");
        }

        /// <summary>Host: the creature died; crewmates turn their copy into the same carcass.</summary>
        public void ServerDied(ItemData item, int count, int value, float size, string killedBy)
        {
            if (!IsSpawned) return;
            LootId.Value = item != null ? Content.IdOf(item) : -1;
            LootCount.Value = count;
            LootValue.Value = value;
            BodySize.Value = size;
            KilledBy.Value = killedBy ?? "";
            GrabTarget.Value = ulong.MaxValue;
            Dead.Value = true;
        }

        // ---------- Crewmate to host ----------

        [Rpc(SendTo.Server)]
        public void HitRpc(int part, float damage, float weakMultiplier, Vector3 point, Vector3 direction, bool melee, float staggerBonus, float burstChance, RpcParams rpcParams = default)
        {
            if (creature == null || creature.IsDead) return;
            NetPlayer hunter = NetPlayer.For(rpcParams.Receive.SenderClientId);
            creature.ApplyRemoteHit(part, new HitInfo
            {
                Damage = damage, WeakMultiplier = weakMultiplier, Point = point, Direction = direction, Melee = melee, StaggerBonus = staggerBonus,
                BurstChance = burstChance, // the weapon's organ-burst chance: the host rolls the organs with it
                By = hunter != null ? hunter.DisplayName : null
            });
        }

        /// <summary>A crewmate's crossbow bolt stuck in this creature or its carcass: the host counts it (it comes back with the body).</summary>
        [Rpc(SendTo.Server)]
        public void StickBoltRpc()
        {
            if (creature == null) return;
            Carcass body = creature.GetComponent<Carcass>();
            if (body != null) body.Bolts++;
            else creature.BoltsStuck++;
        }

        [Rpc(SendTo.Server)]
        public void KickRpc(Vector3 direction, float damage)
        {
            if (creature != null && !creature.IsDead) creature.ApplyRemoteKick(direction, damage);
        }

        /// <summary>A crewmate's machine saw something the animal's own rules want to know (SpeciesRules.OnTold).</summary>
        [Rpc(SendTo.Server)]
        public void ToldRpc(int what, Vector3 at)
        {
            if (creature != null) creature.ReceiveTold(what, at);
        }

        /// <summary>A crewmate finished harvesting this carcass: first come, first served.</summary>
        [Rpc(SendTo.Server)]
        public void HarvestRpc(RpcParams rpcParams = default)
        {
            var corpse = GetComponent<Corpse>();
            if (corpse == null || !corpse.ServerTake(out ItemData item, out int count, out int value)) return;
            NetGame.Instance?.GrantRpc(Content.IdOf(item), count, value, true,
                RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
        }

        // ---------- Host to crewmates ----------

        /// <summary>A short effect of an animal of Regions 2 to 5 (SpeciesRules.OnCast).</summary>
        [Rpc(SendTo.NotServer)]
        public void CastRpc(int what, Vector3 at)
        {
            if (creature != null) creature.ReceiveCast(what, at);
        }

        /// <summary>The Burrow Mother's warning ring: where she's about to come up.</summary>
        [Rpc(SendTo.NotServer)]
        public void RingRpc(Vector3 at)
        {
            if (creature != null) creature.ShowRing(at);
        }
    }
}
