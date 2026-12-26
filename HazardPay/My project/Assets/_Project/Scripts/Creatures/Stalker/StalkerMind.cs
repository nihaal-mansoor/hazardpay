using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>What the Stalker is doing. The number is sent to crewmates: new ones go at the end (16 at most).</summary>
    public enum StalkerPhase { Lurk, Glimpse, Break, LieLow, Close, Pin, Retreat, Carcass, Prey, Fetch, Aim, Leave }

    /// <summary>
    /// The Stalker (docs/BUILD-PLAN.md T6): it keeps to the crew's blind side, lets itself be glimpsed, and strikes the one who is
    /// alone with their hands full. It takes the driver's seat of its Brain when it is made and keeps it. Host only.
    /// This file: its senses, being seen, and changing its mind. Moving around unseen is in StalkerMind.Hide.cs, what it does to
    /// people and carcasses in StalkerMind.Acts.cs.
    /// </summary>
    public sealed partial class StalkerMind : BrainModule
    {
        // ---------- Tuning ----------
        /// <summary>Rounds count in full from this close.</summary>
        public const float CloseRange = 6f;
        private const float SeenSeconds = 0.15f, BeamSeconds = 1f;
        private const float CreepSpeed = 2.2f, NoisySpeed = 8.5f, SlipSpeed = 14f, BreakSpeed = 24f, StrikeSpeed = 11f, RunSpeed = 13f;
        private const float AloneRadius = 12f;
        private const float StrikeWarmup = 90f;

        // ---------- What it is up to ----------
        public StalkerPhase Phase { get; private set; }
        public ICreatureTarget Target { get; private set; }
        public bool Tall { get; private set; }
        public bool EyesOpen { get; private set; }
        public Vector3 Goal { get; private set; }
        /// <summary>The last thing it reacted to, in words.</summary>
        public string Why { get; private set; } = "-";
        public float PhaseTime => Time.time - phaseStart;
        public bool Hiding => Phase == StalkerPhase.LieLow || Phase == StalkerPhase.Break;
        public float LieLowLeft => Phase == StalkerPhase.LieLow ? Mathf.Max(0f, phaseUntil - Time.time) : 0f;

        private float phaseStart, phaseUntil;
        private float nextTarget, nextThink, nextRing, nextRoll, nextStrike, primedAt, bornAt, nextPrey, nextBite;
        private float seenFor, beamFor, unseenFor;
        /// <summary>How much noise the crew makes (0..1): it moves under the cover of it and freezes when it's quiet.</summary>
        private float loud, quietFor;
        private float noChanceSince;

        // ---------- Log and test hooks ----------
        public struct GlimpseRecord { public float At, Angle, MinAngle, Shown; }
        public struct BreakRecord { public float At, OutOfViewAfter; public string Why; }
        public readonly List<GlimpseRecord> Glimpses = new List<GlimpseRecord>();
        public readonly List<BreakRecord> Breaks = new List<BreakRecord>();
        /// <summary>0.2 s samples: all of them, those in which someone had it in the middle of their view, and those in which it was anywhere in a view.</summary>
        public int Ticks, SeenTicks, InViewTicks;
        /// <summary>Tests: strike at the first chance (no dice, no warm-up).</summary>
        public static bool Eager;
        /// <summary>Tests: it only does what the test asks for (no glimpses, strikes, shots, prey or carcasses of its own accord).</summary>
        public static bool Passive;
        private float nextSample;

        private StalkerDirector Run => StalkerDirector.Instance;
        private int Stage => Run != null ? Run.Stage : 0;
        private float StageSpeed => Stage == 0 ? 1f : 1.2f;
        private Vector3 Feet => Creature.transform.position;

        public override void OnAttach()
        {
            Creature.stalker = this;
            Creature.StalkerSetup();
            Brain.Take(this);
            bornAt = primedAt = Time.time;
            primedAt = -1f;
            nextGlimpse = Time.time + Random.Range(15f, 35f);
            nextStrike = Time.time + 10f;
            noChanceSince = Time.time;
            Goal = Feet;
            Phase = StalkerPhase.Lurk;
            phaseStart = Time.time;
            Publish();
        }

        public override bool Drive(float speed, bool playerOk)
        {
            if (Run == null || Creature.IsDead) return true;
            float dt = Time.deltaTime;
            Sense(dt);
            React();
            if (Time.time >= nextTarget || !StalkerSight.Living(Target))
            {
                nextTarget = Time.time + 10f;
                if (Phase != StalkerPhase.Pin && Phase != StalkerPhase.Close) ChooseTarget();
            }

            switch (Phase)
            {
                case StalkerPhase.Lurk: LurkTick(dt); break;
                case StalkerPhase.Glimpse: GlimpseTick(dt); break;
                case StalkerPhase.Break: BreakTick(); break;
                case StalkerPhase.LieLow: LieLowTick(); break;
                case StalkerPhase.Retreat: RetreatTick(); break;
                case StalkerPhase.Close: CloseTick(); break;
                case StalkerPhase.Pin: PinTick(dt); break;
                case StalkerPhase.Carcass: CarcassTick(dt); break;
                case StalkerPhase.Prey: PreyTick(); break;
                case StalkerPhase.Fetch: FetchTick(); break;
                case StalkerPhase.Aim: AimTick(); break;
                case StalkerPhase.Leave: LeaveTick(); break;
            }

            // It knits itself back together wherever nobody is looking.
            if (unseenFor > 0.5f && Creature.StalkerSinceHurt > 4f && Phase != StalkerPhase.Pin)
                Creature.StalkerHeal(Creature.Data.maxHealth * 0.02f * dt);
            Creature.StalkerFit(Tall);
            Publish();
            return true;
        }

        private void Publish() => Creature.StalkerNet = new StalkerLook
        {
            Phase = Phase, Stage = Stage, Tall = Tall, EyesOpen = EyesOpen,
            GunItem = Run != null && Run.Gun != null ? Content.IdOf(Content.PickupFor(Run.Gun)) : -1
        }.Pack();

        private void Begin(StalkerPhase next, string why, float seconds = 0f)
        {
            if (Phase == StalkerPhase.Pin && next != StalkerPhase.Pin) Run.LetGo(this);
            if (Phase == StalkerPhase.Carcass && next != StalkerPhase.Carcass) DropBody();
            Phase = next;
            Why = why;
            phaseStart = Time.time;
            phaseUntil = Time.time + seconds;
            Tall = next == StalkerPhase.Pin;
            EyesOpen = next == StalkerPhase.Pin;
            Brain.Awareness.Note($"{next}: {why}");
        }

        // =====================================================================
        // Senses
        // =====================================================================

        private void Sense(float dt)
        {
            ICreatureTarget seenBy = StalkerSight.Viewer(Creature, Feet, Tall, StalkerSight.SeenAngle, StalkerSight.SeenRange);
            seenFor = seenBy != null ? seenFor + dt : 0f;
            unseenFor = seenBy == null ? unseenFor + dt : 0f;
            viewer = seenBy;
            bool beamed = StalkerSight.Beamed(Creature, Feet, Tall, Phase == StalkerPhase.Pin ? Target : null);
            beamFor = beamed ? beamFor + dt : Mathf.Max(0f, beamFor - dt * 2f);

            loud = Mathf.Max(0f, loud - dt * 0.3f);
            if (StalkerSight.Living(Target))
            {
                float d = Senses.Flat(Target.Transform.position - Feet);
                float steps = Mathf.InverseLerp(2f, 7f, Target.Speed) * 0.55f * Senses.StepCarry(Target);
                if (d < 40f) loud = Mathf.Max(loud, steps);
            }
            Vehicles.Buggy b = Vehicles.Buggy.Instance;
            if (b != null && b.EngineRunning && Senses.Flat(b.transform.position - Feet) < 80f) loud = Mathf.Max(loud, 0.8f);
            quietFor = loud < 0.05f ? quietFor + dt : 0f;

            if (Time.time < nextSample) return;
            nextSample = Time.time + 0.2f;
            if (Phase == StalkerPhase.Pin) return;
            Ticks++;
            if (seenBy != null) SeenTicks++;
            if (StalkerSight.Viewer(Creature, Feet, Tall, StalkerSight.ViewHalf, StalkerSight.SeenRange) != null) InViewTicks++;
        }

        private ICreatureTarget viewer;

        /// <summary>A sound somewhere (the director passes them on): shots, engines, voices, heavy steps.</summary>
        internal void Hear(Vector3 at, float radius)
        {
            float d = Senses.Flat(at - Feet);
            float reach = radius * 2f + 10f;
            if (d < reach) loud = Mathf.Max(loud, Mathf.Clamp01(radius / 30f) * (1f - 0.5f * d / reach));
        }

        /// <summary>Tests: as if the crew made this much noise.</summary>
        public void SetLoud(float v) => loud = v;

        // =====================================================================
        // Being seen, lit and shot
        // =====================================================================

        private void React()
        {
            if (Phase == StalkerPhase.Pin) return; // PinTick has its own rules

            bool flare = StalkerSight.FlareLit(Feet), ship = StalkerSight.ShipLit(Feet);
            if ((flare || ship || beamFor >= BeamSeconds) && Phase != StalkerPhase.Retreat && Phase != StalkerPhase.Break)
            {
                bool leaving = Phase == StalkerPhase.Leave;
                Run.DropGun("the light drove it off");
                if (!ship) Run.DrivenOff();
                beamFor = 0f;
                if (!leaving) BeginRetreat(flare ? "a flare" : ship ? "the ship's lights" : "a light on it");
                return;
            }

            if (seenFor < SeenSeconds) return;
            switch (Phase)
            {
                case StalkerPhase.Break:
                case StalkerPhase.Retreat:
                case StalkerPhase.Leave:
                    return; // already running
                case StalkerPhase.Close when TargetDistance() < 3f:
                    return; // too late to turn round
            }
            BeginBreak("seen", Random.Range(20f, 40f), true);
        }

        /// <summary>Creature.TakeHit: how hard it was hit (<paramref name="raw"/>) and what got through.</summary>
        internal void OnShot(float raw, float dealt)
        {
            if (Phase == StalkerPhase.Pin)
            {
                pinHurt += raw;
                return;
            }
            if (Phase == StalkerPhase.Leave) return;
            bool badly = Creature.StalkerHealth01 - dealt / Creature.Data.maxHealth < 0.5f;
            if (Phase == StalkerPhase.Break && PhaseTime < 1f) return;
            BeginBreak(badly ? "badly hurt" : "shot", badly ? 60f : Random.Range(20f, 40f), true);
        }

        internal void OnDied()
        {
            if (Phase == StalkerPhase.Pin) Run.LetGo(this);
            DropBody();
            Run?.Killed(this);
        }

        // =====================================================================
        // Who it is after
        // =====================================================================

        /// <summary>Out of the ship and its lights: fair game.</summary>
        public static bool Fair(ICreatureTarget t) =>
            StalkerSight.Living(t) && !StalkerSight.Aboard(t) && !StalkerSight.ShipLit(t.Transform.position);

        public static bool Alone(ICreatureTarget t)
        {
            foreach (ICreatureTarget o in Targets.All)
                if (o != t && StalkerSight.Living(o) && !StalkerSight.Aboard(o) && Senses.Flat(o.Transform.position - t.Transform.position) < AloneRadius) return false;
            return true;
        }

        public static bool Busy(ICreatureTarget t) => t.Task == CrewTask.Carrying || t.Task == CrewTask.Loading || t.Task == CrewTask.Refuelling;

        /// <summary>How tempting a contractor is.</summary>
        public static float Weight(ICreatureTarget t)
        {
            if (!Fair(t)) return 0f;
            float w = 1f;
            if (Alone(t)) w *= 3f;
            if (t.Task == CrewTask.Carrying || t.HandsFull) w *= 2f;
            if (t.Task == CrewTask.Loading || t.Task == CrewTask.Refuelling) w *= 2f;
            if (t.Sprinting || t.Task == CrewTask.Riding) w *= 1.5f; // noisy
            return w;
        }

        private void ChooseTarget()
        {
            float total = 0f;
            foreach (ICreatureTarget t in Targets.All) total += Weight(t);
            if (total <= 0f)
            {
                Target = null;
                return;
            }
            float roll = (float)Brain.Random.NextDouble() * total;
            foreach (ICreatureTarget t in Targets.All)
            {
                float w = Weight(t);
                if (w <= 0f) continue;
                Target = t;
                roll -= w;
                if (roll <= 0f) return;
            }
        }

        private float TargetDistance() => StalkerSight.Living(Target) ? Senses.Flat(Target.Transform.position - Feet) : 999f;

        /// <summary>Tests: this one, now.</summary>
        public void Hunt(ICreatureTarget who)
        {
            Target = who;
            nextTarget = Time.time + 9999f;
        }

        /// <summary>Tests: put it here, creeping, with a clean slate.</summary>
        public void Place(Vector3 at)
        {
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 4f, NavMesh.AllAreas)) at = hit.position;
            Begin(StalkerPhase.Lurk, "placed");
            Creature.StalkerWarp(at);
            Goal = at;
            seenFor = beamFor = loud = 0f;
            nextRing = 0f;
        }

        public override string Describe() =>
            $"stalker: {Phase} ({Why}) for {PhaseTime:0.0} s, stage {Stage}, target {(StalkerSight.Living(Target) ? Target.Transform.name + " at " + TargetDistance().ToString("0") + " m" : "-")}, " +
            $"loud {loud:0.00}, health {Creature.StalkerHealth01:0%}, seen {SeenTicks}/{Ticks} ticks (in view {InViewTicks}), glimpses {Glimpses.Count}, breaks {Breaks.Count}, " +
            $"gun {(Run != null && Run.Gun != null ? $"{Run.Gun.displayName} ({Run.Rounds} left, {Run.Shots} fired)" : "none")}";
    }
}
