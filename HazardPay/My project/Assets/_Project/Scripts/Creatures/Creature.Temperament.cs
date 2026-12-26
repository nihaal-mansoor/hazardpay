using System;
using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace HazardPay.Creatures
{
    /// <summary>How a creature feels about you right now (docs/DESIGN-V2.md 2.2).</summary>
    public enum Disposition
    {
        Calm,
        Alert,
        Hostile,
        Fleeing
    }

    /// <summary>
    /// The attack budget (docs/DESIGN-V2.md 2.3): each player can be attacked by at most 2 creatures by day and 3 at
    /// night; the rest stalk until a token is free. Global (not per pack), one budget per player. The boss needs none.
    /// Host only.
    /// </summary>
    public static class AttackTokens
    {
        private static readonly Dictionary<ICreatureTarget, List<Creature>> held = new Dictionary<ICreatureTarget, List<Creature>>();

        public static int Budget
        {
            get
            {
                GameManager gm = GameManager.Instance;
                return gm != null && gm.DayCycle != null && gm.DayCycle.IsNight ? 3 : 2;
            }
        }

        public static bool TryTake(Creature c, ICreatureTarget target)
        {
            if (c == null || target == null) return false;
            if (c.IsBoss) return true;
            foreach (KeyValuePair<ICreatureTarget, List<Creature>> kv in held)
                if (kv.Key != target) kv.Value.Remove(c);
            if (!held.TryGetValue(target, out List<Creature> list)) held[target] = list = new List<Creature>();
            Prune(list);
            if (list.Contains(c)) return true;
            if (list.Count >= Budget) return false;
            list.Add(c);
            return true;
        }

        public static bool Holds(Creature c, ICreatureTarget target) =>
            target != null && held.TryGetValue(target, out List<Creature> list) && list.Contains(c);

        public static void Release(Creature c)
        {
            foreach (List<Creature> list in held.Values) list.Remove(c);
        }

        /// <summary>How many creatures hold a token on this player right now.</summary>
        public static int Count(ICreatureTarget target)
        {
            if (target == null || !held.TryGetValue(target, out List<Creature> list)) return 0;
            Prune(list);
            return list.Count;
        }

        public static void Clear() => held.Clear();

        private static void Prune(List<Creature> list) => list.RemoveAll(x => x == null || x.IsDead || !x.isActiveAndEnabled);
    }

    /// <summary>
    /// Temperaments, not switches (docs/DESIGN-V2.md section 2): the awareness meter, Calm / Alert / Hostile / Fleeing,
    /// the per-species rules, the leash, director hunts, and the Burrow Mother leaving at 02:15 (section 4).
    /// </summary>
    public partial class Creature
    {
        // ---- Tuning (DESIGN-V2 2.2) ----
        private const float AlertAt = 0.4f;
        private const float ViewHalfAngle = 60f;          // a 120 degree view cone
        private const float DaySight = 26f, NightSightLampOff = 12f, NightSightLampOn = 22f;
        private const float LampBeamHalfAngle = 17f, LampBeamRange = 22f;
        private const float SprintHearing = 12f;
        private const float DayPersonalSpace = 8f, NightPersonalSpace = 11f;   // Rustback
        private const float LeashSlack = 25f;             // residents give up at home radius + 25 m
        private const float TerritorySlack = 15f;         // a Rustback never hunts past its territory + 15 m
        private const float HuntPatience = 60f;           // a director hunt gives up after 60 s without sensing you
        public const float BossSinkHour = 26.25f, BossGoneHour = 26.5f; // 02:15 and 02:30

        /// <summary>Tests: a creature began an attack (its tell).</summary>
        public static event Action<Creature> AttackStarted;
        /// <summary>Tests: a creature was built on the host.</summary>
        public static event Action<Creature> Created;
        /// <summary>Tests: the Burrow Mother went back underground (wounds saved).</summary>
        public static event Action<Creature> BurrowedAway;

        private float awareness;
        /// <summary>Set by the spawner from the site's Resident (Core/Sites.cs): asleep (senses x0.25, stays put until awake) or fierce (senses x3 at night).</summary>
        public bool Sleeping, Fierce;
        private float SenseScale => (Sleeping && !aware ? 0.25f : Fierce && GM.DayCycle.IsNight ? 3f : 1f) * Benefits.SenseScale;
        private bool hostile, hunter, beamOnMe;
        private ICreatureTarget huntTarget;
        private float calmUntil, scentUntil, tokenReadyAt, nextGrowl, beamFlinchReady, nextGroupCheck, nextMeatCheck, nextDust;
        private int groupCache = 1;
        private bool meatCache;

        public float Awareness => awareness;
        public bool IsHunter => hunter;
        /// <summary>Lives at a site (leashed to its home).</summary>
        public bool IsResident => leash > 0f;
        public Vector3 Home => home;
        public float HomeRadius => leash;
        public ICreatureTarget Target => player;
        public bool HoldsToken => AttackTokens.Holds(this, player);
        /// <summary>When it last gave up a chase (leash, lost you, hunt over).</summary>
        public float GaveUpAt { get; private set; } = -99f;

        public Disposition Disposition
        {
            get
            {
                if (state == State.Flee || state == State.Retreat || thiefFleeing) return Disposition.Fleeing;
                if (IsBoss || hostile || hunter || state == State.Chase || state == State.Circle || state == State.Tell ||
                    state == State.Attack || state == State.Grab) return Disposition.Hostile;
                if (awareness >= AlertAt || state == State.Watch || warnStart >= 0f) return Disposition.Alert;
                return Disposition.Calm;
            }
        }

        private bool NeedsToken => Data.role == CreatureRole.Fodder || Data.role == CreatureRole.Tank;

        // =====================================================================
        // Disposition
        // =====================================================================

        /// <summary>Provoked (hit, packmate killed nearby, personal space, gunfire at its heap): Hostile at once.</summary>
        private void BecomeHostile(Vector3 threat, ICreatureTarget who)
        {
            if (IsDead || Data.role == CreatureRole.Stalker) return;
            hostile = true;
            calmUntil = 0f;
            awareness = 1f;
            aware = true;
            lastSensed = Time.time;
            lastKnown = threat;
            warnStart = -1f;
            if (who != null && who != player)
            {
                AttackTokens.Release(this);
                player = who;
            }
        }

        /// <summary>Gives up the chase and walks home calm, deaf to you for a while (so it doesn't turn straight round).</summary>
        private void GiveUp(float calmSeconds)
        {
            hostile = false;
            aware = false;
            awareness = 0f;
            calmUntil = Time.time + calmSeconds;
            warnStart = -1f;
            GaveUpAt = Time.time;
            if (brain != null) brain.Forget();
            SetState(State.Wander);
            PickWander();
        }

        /// <summary>The meter crossing 1.0 makes some species Hostile on its own (night Scuttlers); others need provoking.</summary>
        private void TemperamentTick(bool playerOk, bool night)
        {
            if (IsBoss || Data.role == CreatureRole.Thief || Data.role == CreatureRole.Ambusher) return;

            if (!hostile && playerOk && awareness >= 1f && Data.role == CreatureRole.Fodder && night && Time.time >= calmUntil)
                BecomeHostile(player.Transform.position, player);

            // Scuttler rule: a lamp beam on a lone Scuttler at night makes it flinch back for 2 s.
            if (beamOnMe && night && Data.role == CreatureRole.Fodder && Time.time >= beamFlinchReady && PackStrength() < 3 &&
                (state == State.Wander || state == State.Watch || state == State.Circle || state == State.Chase || state == State.Investigate))
            {
                beamFlinchReady = Time.time + 4f;
                Sfx.PlayAt(Sfx.Hiss, transform.position, 0.4f);
                Flee(2f);
            }
        }

        /// <summary>Alert (meter at 0.4): it stops, turns to you, and gives its tell. A Scuttler by day just runs.</summary>
        private bool AlertReaction(bool night)
        {
            if (hostile || awareness < AlertAt || Time.time < calmUntil) return false;
            if (Data.role == CreatureRole.Fodder && !night)
            {
                Flee(4f); // skittish
                return true;
            }
            if (Data.role != CreatureRole.Fodder && Data.role != CreatureRole.Tank) return false;
            SetState(State.Watch);
            nextGrowl = 0f;
            return true;
        }

        private void WatchTick(bool playerOk, bool night)
        {
            if (TerritorialWarning(playerOk, night)) return;
            if (!playerOk || awareness < AlertAt * 0.75f || Time.time < calmUntil)
            {
                SetState(State.Wander);
                return;
            }
            if (WantsToFight(night))
            {
                SetState(State.Chase);
                return;
            }
            if (Data.role == CreatureRole.Fodder && !night)
            {
                Flee(4f);
                return;
            }
            Face(player.Transform.position - transform.position);
            if (Time.time >= nextGrowl)
            {
                // The tell: a Scuttler's chitter, a Rustback's huff.
                nextGrowl = Time.time + Random.Range(2.5f, 4f);
                Sfx.PlayAt(Data.role == CreatureRole.Tank ? Sfx.Charge : Sfx.Tell, transform.position, 0.35f);
            }
        }

        // =====================================================================
        // Species helpers
        // =====================================================================

        /// <summary>Scuttlers near this one (itself included): packmates within 20 m, any Scuttler within 10 m.</summary>
        public int PackStrength()
        {
            if (Time.time < nextGroupCheck) return groupCache;
            nextGroupCheck = Time.time + 0.5f;
            int n = 0;
            foreach (Creature c in Alive)
            {
                if (c == null || c.IsDead || c.Data.role != CreatureRole.Fodder) continue;
                float r = Pack != null && c.Pack == Pack ? 20f : 10f;
                if ((c.transform.position - transform.position).sqrMagnitude <= r * r) n++;
            }
            return groupCache = Mathf.Max(1, n);
        }

        /// <summary>A lone (1-2) Scuttler at night stalks instead of hunting.</summary>
        private bool IsStalker(bool night) => night && Data.role == CreatureRole.Fodder && PackStrength() < 3;

        /// <summary>A stalker only bites if you turn your back on it, or carry a fresh carcass (they smell meat).</summary>
        private bool BiteAllowed() => BackTurned() || CarriesMeat(player);

        private bool BackTurned()
        {
            if (player == null) return false;
            Vector3 facing = player.Transform.forward;
            facing.y = 0f;
            Vector3 toMe = transform.position - player.Transform.position;
            toMe.y = 0f;
            return facing.sqrMagnitude > 0.01f && toMe.sqrMagnitude > 0.01f && Vector3.Angle(facing, toMe) > 110f;
        }

        private static HashSet<ItemData> meat;

        /// <summary>Carcass loot in the bag, hotbar or hands (the local player; a remote crewmate's bag isn't known here).</summary>
        private bool CarriesMeat(ICreatureTarget target)
        {
            if (Time.time < nextMeatCheck) return meatCache;
            nextMeatCheck = Time.time + 0.5f;
            meatCache = false;
            if (!(target is PlayerRefs p) || p.Inventory == null) return false;
            if (meat == null)
            {
                meat = new HashSet<ItemData>();
                if (Content.Creatures != null)
                    foreach (CreatureData d in Content.Creatures)
                    {
                        if (d == null || d.role == CreatureRole.Thief) continue; // a Siphon pouch isn't meat
                        if (d.loot != null) meat.Add(d.loot);
                        if (d.rareLoot != null) meat.Add(d.rareLoot);
                    }
            }
            PlayerInventory inv = p.Inventory;
            if (inv.HandsFull && meat.Contains(inv.Hands.Item)) return meatCache = true;
            foreach (InventoryEntry e in inv.BagItems) if (e != null && meat.Contains(e.Item)) return meatCache = true;
            foreach (InventoryEntry e in inv.Hotbar) if (e != null && meat.Contains(e.Item)) return meatCache = true;
            return false;
        }

        /// <summary>Is the target's lamp beam on this creature?</summary>
        private bool LampBeamOnMe(float distance)
        {
            if (player == null || !player.LampOn || distance > LampBeamRange) return false;
            Vector3 eye = player.EyePosition;
            Vector3 beam = player is PlayerRefs p && p.Camera != null ? p.Camera.transform.forward : player.Transform.forward;
            Vector3 toMe = transform.position + Vector3.up * Mathf.Max(0.3f, Data.bodySize.y * 0.5f) - eye;
            if (Vector3.Angle(beam, toMe) > LampBeamHalfAngle + Mathf.Atan2(Radius, Mathf.Max(1f, distance)) * Mathf.Rad2Deg) return false;
            return HasLineOfSight();
        }

        /// <summary>
        /// Lone creatures keep out of the light: a burning flare (lone Scuttlers) and the ship's floodlit ring (anything
        /// that isn't part of a pack or a hunt). True while it's moving out.
        /// </summary>
        private bool KeepOutOfLight()
        {
            Vector3 p = transform.position;
            if (!ForbiddenLight(p)) return false;
            if (Time.time < nextPath) return true;
            nextPath = Time.time + 1f;
            Vector3 away = GM.InShipLight(p) ? p - WorldBuilder.ShipCenter : -transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            SetDestinationNear(p + away.normalized * 12f, 5f);
            return true;
        }

        /// <summary>Light this creature won't go into: a flare (lone Scuttlers), the ship's floodlit ring (anything alone).</summary>
        private bool ForbiddenLight(Vector3 p)
        {
            if (IsBoss || hunter || Data.role == CreatureRole.Thief || Data.role == CreatureRole.Ambusher) return false;
            bool lone = Data.role != CreatureRole.Fodder || PackStrength() < 3;
            if (!lone) return false;
            return (Data.role == CreatureRole.Fodder && LitMarker.InFlareLight(p)) || GM.InShipLight(p);
        }

        // =====================================================================
        // Leash (DESIGN-V2 2.4)
        // =====================================================================

        /// <summary>Site residents give up at home radius + 25 m (a Rustback once you're past its territory). True if it gave up.</summary>
        private bool LeashTick(bool playerOk)
        {
            if (leash <= 0f || hunter || IsBoss || Data.role == CreatureRole.Ambusher || Data.role == CreatureRole.Thief) return false;
            if (state == State.Tell || state == State.Attack || state == State.Grab || state == State.Stagger) return false;
            bool chasing = hostile || state == State.Chase || state == State.Circle || state == State.Investigate || state == State.Watch;
            if (!chasing) return false;

            bool tooFar = FlatDistance(home) > leash + LeashSlack;
            if (!tooFar && Data.role == CreatureRole.Tank && playerOk && hostile)
            {
                Vector3 d = player.Transform.position - home;
                d.y = 0f;
                tooFar = d.magnitude > leash + TerritorySlack; // it never hunts outside its territory
            }
            if (!tooFar) return false;
            GiveUp(12f);
            return true;
        }

        // =====================================================================
        // Director hunts (DESIGN-V2 2.5)
        // =====================================================================

        /// <summary>Sent by the director after one crewmate: unleashed, gives up after 60 s without sensing them.</summary>
        public void BeginHunt(ICreatureTarget target)
        {
            if (target == null) return;
            hunter = true;
            huntTarget = target;
            BecomeHostile(target.Transform.position, target);
            player = target;
            SetState(State.Chase);
        }

        private void EndHunt()
        {
            hunter = false;
            huntTarget = null;
            GiveUp(15f);
        }

        // =====================================================================
        // The Burrow Mother leaves at 02:15 (DESIGN-V2 section 4)
        // =====================================================================

        /// <summary>Her wounds from an earlier summon this run: health left (fraction of max) and the burst sacs (bits).</summary>
        public void ApplyBossWounds(float healthFraction, int sacMask)
        {
            if (!IsBoss) return;
            Health = MaxHealth * Mathf.Clamp(healthFraction, 0.05f, 1f);
            bool anySac = false;
            for (int i = 0; i < weakPoints.Count; i++)
            {
                WeakPoint w = weakPoints[i];
                if (w == null || w.Health <= 0f) continue;
                anySac = true;
                if ((sacMask & (1 << i)) != 0) w.Damage(float.MaxValue); // stays burst and dark
            }
            if (anySac && kit == null && weakPoints.TrueForAll(w => w == null || w.Destroyed || w.Health <= 0f)) bodyDamageMul = 1f;
            enraged = Health < MaxHealth * 0.5f; // already wounded that badly: she calls her brood from the start
        }

        /// <summary>0 at 02:15, 1 at 02:30 (how far she has sunk).</summary>
        private float LeavingProgress
        {
            get
            {
                if (GM == null || GM.DayCycle == null) return 1f;
                return Mathf.Clamp01(Mathf.InverseLerp(BossSinkHour, BossGoneHour, GM.DayCycle.Hour));
            }
        }

        private void StartLeaving()
        {
            if (Grabbing == this) ReleaseGrab(false);
            if (warningRing != null) Destroy(warningRing);
            if (state == State.Burrowed)
            {
                SetBodyEnabled(true);
                foreach (WeakPoint wp in weakPoints) wp.SetExposed(true, true);
            }
            SetState(State.Leaving);
            foreach (WeakPoint wp in weakPoints) wp.SetExposed(true, true); // the sacs stay open: last chance to burst them
            Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
            Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
            if (player != null && FlatDistance(player.Transform.position) < 30f) player.Shake(0.5f);
            Hud.Announce(kit != null ? kit.LeaveLine : IsBullKiter ? "The Bull Kiter swells its bladders and starts to rise!" : "The Burrow Mother roars and starts to dig in!", 4f);
            Networking.NetGame.Instance?.AnnounceRpc(kit != null ? kit.LeaveLine : IsBullKiter ? "The Bull Kiter is rising! It'll be gone at 02:30."
                : "The Burrow Mother roars and starts to dig in! She'll be gone at 02:30.", 4f);
            Subtitles.Say(kit != null ? kit.LeaveSound : IsBullKiter ? "[a roar, then rushing wind]" : "[a roar, then grinding earth]", 4f, transform.position);
        }

        private void LeavingTick()
        {
            if (Time.time >= nextDust)
            {
                nextDust = Time.time + 0.3f;
                Vector2 o = Random.insideUnitCircle.normalized * Radius;
                Particles.Burst(Puff.Dust, transform.position + new Vector3(o.x, 0.2f, o.y), Vector3.up, 8);
            }
            if (GM.DayCycle.Hour >= BossGoneHour || !GM.DayCycle.Running) GoUnderground();
        }

        /// <summary>Gone for tonight: her wounds are kept for the next summon this run.</summary>
        private void GoUnderground()
        {
            if (IsDead) return;
            GM.SetBossWounds(GameManager.BossRegion(Data.displayName), Mathf.Clamp01(Health / MaxHealth), NetSacs);
            if (GM.ActiveBoss == this) GM.ActiveBoss = null;
            Fx.Burst(transform.position + Vector3.up * 0.5f, new Color(0.5f, 0.4f, 0.3f), 25, 6f, 0.18f);
            Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
            Subtitles.Say(kit != null ? kit.GoneSound : IsBullKiter ? "[the wind dies down]" : "[the ground settles]", 3f, transform.position);
            BurrowedAway?.Invoke(this);
            IsDead = true; // nothing else may act on her this frame
            Destroy(gameObject);
        }

        /// <summary>A burst sac drops a Brood Sac (40, x1.5 at night): a failed attempt still pays.</summary>
        private void DropBroodSac(WeakPoint sac)
        {
            ItemData item = Content.BroodSac;
            if (item == null || sac == null) return;
            bool night = GM.DayCycle.IsNight;
            int value = Mathf.RoundToInt(item.sellValue * GM.KillValueMultiplier(night) * Conditions.LootMultiplier * Networking.Net.LootScale);
            Vector3 side = sac.transform.position - transform.position;
            side.y = 0f;
            if (side.sqrMagnitude < 0.01f) side = transform.right;
            Vector3 at = transform.position + side.normalized * (Radius + 1.2f);
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 3f, NavMesh.AllAreas)) at = hit.position;
            Particles.Burst(Puff.Goo, sac.transform.position, Vector3.up, 20, new Color(1f, 0.45f, 0.15f));
            WorldItem.Spawn(item, 1, value, at + Vector3.up * 0.5f);
        }
    }
}
