using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The co-op side of a creature (docs/COOP.md).
    /// - On the host the creature is the real thing: its AI runs there, and NetCreature publishes its state
    ///   (what it's doing, health, broken sacs, death and loot).
    /// - A crewmate's machine builds a replica on the same network object: same body, same rig, no AI. It plays
    ///   the host's state, and hits or kicks on it are forwarded to the host, which decides what they did.
    /// </summary>
    public partial class Creature
    {
        private bool replica;
        private NetCreature link;

        /// <summary>A crewmate's copy of a creature that lives on the host.</summary>
        public bool IsReplica => replica;
        public NetCreature Link => link;

        private void MakeReplica()
        {
            replica = true;
            link = GetComponent<NetCreature>();
            if (agent != null) agent.enabled = false;
        }

        private void ServerSpawn(bool leader)
        {
            link = GetComponent<NetCreature>();
            if (link != null) link.ServerSpawn(this, leader);
        }

        // ---------- Host: what gets published ----------

        public int NetState => (int)state;
        public int NetAttack => (int)attack;
        public bool NetWarning => warnStart >= 0f;
        public int NetMashes => mashCount;
        public ulong NetGrabTarget => state == State.Grab && player != null ? player.ClientId : ulong.MaxValue;

        /// <summary>Destroyed weak points (the boss's sacs), as bits.</summary>
        public int NetSacs
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < weakPoints.Count; i++)
                    if (weakPoints[i] != null && weakPoints[i].Destroyed) mask |= 1 << i;
                return mask;
            }
        }

        private void ServerDied(ItemData item, int count, int value, float size, string killedBy)
        {
            if (link != null) link.ServerDied(item, count, value, size, killedBy);
        }

        private void RelayRing(Vector3 at)
        {
            if (link != null && link.IsSpawned) link.RingRpc(at);
        }

        /// <summary>A crewmate's hit, applied on the host. The part is a weak point index, -2 for armour, -1 for the body.</summary>
        public void ApplyRemoteHit(int part, HitInfo hit)
        {
            hit.Collider = PartCollider(part);
            TakeHit(hit);
        }

        public void ApplyRemoteKick(Vector3 direction, float damage) => Kick(direction, damage);

        private int PartOf(Collider c)
        {
            if (c == null) return -1;
            WeakPoint wp = c.GetComponent<WeakPoint>();
            if (wp != null) return weakPoints.IndexOf(wp);
            return c.GetComponent<ArmorPlate>() != null ? -2 : -1;
        }

        private Collider PartCollider(int part)
        {
            if (part >= 0 && part < weakPoints.Count && weakPoints[part] != null) return weakPoints[part].GetComponent<Collider>();
            if (part == -2)
            {
                ArmorPlate plate = GetComponentInChildren<ArmorPlate>();
                if (plate != null) return plate.GetComponent<Collider>();
            }
            return hitbox;
        }

        // ---------- Crewmate: playing the host's state ----------

        public void ApplyNet(int netState, int netAttack, bool warning, float health, int sacs, int mashes, ulong grabTarget)
        {
            if (IsDead) return;
            Health = health;
            attack = (AttackType)netAttack;
            mashCount = mashes;
            if (!warning) warnStart = -1f;
            else if (warnStart < 0f) warnStart = Time.time;

            for (int i = 0; i < weakPoints.Count; i++)
                if ((sacs & (1 << i)) != 0 && weakPoints[i] != null && !weakPoints[i].Destroyed)
                {
                    weakPoints[i].Damage(float.MaxValue);
                    if (IsBoss && kit == null && weakPoints.TrueForAll(w => w == null || w.Destroyed || w.Health <= 0f)) bodyDamageMul = 1f;
                }

            var next = (State)netState;
            if (next != state)
            {
                State previous = state;
                state = next;
                stateStart = Time.time;
                bool exposed = next == State.Tell || next == State.Attack || next == State.Stagger || next == State.Grab;
                foreach (WeakPoint wp in weakPoints)
                    if (wp != null && !wp.AlwaysExposed) wp.SetExposed(exposed);

                if (next == State.Burrowed)
                {
                    SetBodyEnabled(false);
                    foreach (WeakPoint wp in weakPoints) if (wp != null) wp.SetExposed(false, true);
                }
                else if (previous == State.Burrowed)
                {
                    SetBodyEnabled(true);
                    foreach (WeakPoint wp in weakPoints) if (wp != null) wp.SetExposed(true, true);
                }

                if (next == State.Grab) SetPlayerCollision(false);
                else if (previous == State.Grab) SetPlayerCollision(true);
            }

            // Pinning me? Then the HUD shows the mash prompt and my kick goes to this creature.
            bool grabbingMe = state == State.Grab && grabTarget == Net.LocalId;
            if (grabbingMe) Grabbing = this;
            else if (Grabbing == this) Grabbing = null;
        }

        /// <param name="killedBy">Whose kill it was, for this crewmate's own Field Guide ("" = nobody's, or it was dead already).</param>
        public void ReplicaDie(ItemData item, int count, int value, float size, string killedBy)
        {
            if (IsDead) return;
            IsDead = true;
            if (Grabbing == this) Grabbing = null;
            if (warningRing != null) Destroy(warningRing);
            BecomeCarcass(item, count, value);
            GetComponent<World.Carcass>()?.MatchSize(size);
            if (!string.IsNullOrEmpty(killedBy)) HuntRecords.NoteKill(Data.displayName, size, killedBy);
            enabled = false;
        }

        public void ShowRing(Vector3 at)
        {
            if (warningRing != null) Destroy(warningRing);
            warningRing = Fx.GroundRing(at, 3.2f, new Color(1f, 0.35f, 0.1f));
            Destroy(warningRing, 1.4f);
        }

        private void ReplicaTick() => UpdateVisuals(Time.deltaTime);

        /// <summary>Instant feedback on the crewmate's screen; the host applies the real damage.</summary>
        private HitResult ReplicaHit(HitInfo hit)
        {
            var result = new HitResult { Landed = true, Zone = HitZone.Body };
            if (state == State.Burrowed || rules != null && rules.Immune)
            {
                result.Zone = HitZone.Immune;
                return result;
            }

            WeakPoint wp = hit.Collider != null ? hit.Collider.GetComponent<WeakPoint>() : null;
            if (wp != null && wp.Exposed) result.Zone = HitZone.Weak;
            else if (hit.Collider != null && hit.Collider.GetComponent<ArmorPlate>() != null) result.Zone = HitZone.Armor;

            float multiplier = result.Zone == HitZone.Weak ? hit.WeakMultiplier : result.Zone == HitZone.Armor ? 0.25f : bodyDamageMul;
            if (hit.Melee && result.Zone != HitZone.Armor && Vector3.Angle(transform.forward, hit.Direction) < 60f)
                multiplier *= Content.Knife.backstabMultiplier;
            result.Killed = Health - hit.Damage * multiplier <= 0f;

            flashUntil = Time.time + 0.08f;
            flinch = 1f;
            SetFlinch(hit.Direction);
            HitSpray(hit, result.Zone);

            if (link != null && link.IsSpawned)
                link.HitRpc(PartOf(hit.Collider), hit.Damage, hit.WeakMultiplier, hit.Point, hit.Direction, hit.Melee, hit.StaggerBonus, hit.BurstChance);
            return result;
        }

        private HitResult ReplicaKick(Vector3 direction, float damage)
        {
            flashUntil = Time.time + 0.08f;
            flinch = 1f;
            SetFlinch(direction);
            if (link != null && link.IsSpawned) link.KickRpc(direction, damage);
            return new HitResult { Landed = true, Zone = HitZone.Body };
        }
    }
}
