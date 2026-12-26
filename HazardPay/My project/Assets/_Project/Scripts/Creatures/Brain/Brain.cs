using System;
using System.Collections.Generic;
using System.Text;
using HazardPay.Core;
using HazardPay.Vehicles;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Creature brain v2 (docs/BUILD-PLAN.md T5, part a): senses -> awareness per target -> a chosen action. Opt-in per
    /// species (<see cref="SpeciesBrains"/>): a <see cref="Creature"/> with a Brain hands its calm-time decisions to it
    /// (Creature.Brain.cs) and keeps its own fight code (chase, tokens, attacks), which asks <see cref="Awareness.MayStrike"/>
    /// before every wind-up. Host only (replicas never get one).
    /// Modules (<see cref="BrainModule"/>) add needs, memory, food chain... without touching Creature.cs.
    /// </summary>
    public class Brain : MonoBehaviour
    {
        public static readonly List<Brain> All = new List<Brain>();
        /// <summary>Tests: a brain's stage changed (brain, from, to).</summary>
        public static event Action<Brain, AwareStage, AwareStage> StageChanged;

        private const float SenseInterval = 0.2f;
        private const float NoiseGain = 0.9f;

        public Creature Creature { get; private set; }
        public BrainProfile Profile { get; private set; }
        public readonly Awareness Awareness = new Awareness();
        public IActionChooser Chooser = new RuleChooser();
        public readonly ActionScores Scores = new ActionScores();
        public BrainAction Action { get; private set; } = BrainAction.Wander;
        public float ActionSince { get; private set; }
        public System.Random Random { get; private set; }

        /// <summary>Tests: idle in place (graze without turning) while Unaware.</summary>
        public bool HoldStill;
        /// <summary>The fight code asked to strike before the tell was served: hold a tell until it is.</summary>
        public bool TellDemanded;
        /// <summary>Where to run (set by the herd alarm or its own alarm call).</summary>
        public Vector3 FleeHeading { get; set; }

        public bool Night
        {
            get
            {
                GameManager gm = GameManager.Instance;
                return gm != null && gm.DayCycle != null && gm.DayCycle.IsNight;
            }
        }

        private readonly List<BrainModule> modules = new List<BrainModule>();
        public IReadOnlyList<BrainModule> Modules => modules;

        private float nextSense, nextChoice;
        private bool choiceDue = true;
        private float pendingAlarmAt = -1f;
        private Vector3 pendingThreat, pendingHeading;
        private ICreatureTarget pendingWho;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        internal void Init(Creature c, BrainProfile p)
        {
            Creature = c;
            Profile = p;
            Random = new System.Random(unchecked(Environment.TickCount * 31 + GetEntityId().GetHashCode() * 7919));
            Awareness.TellNeeded = Mathf.Max(Awareness.MinTell, p.TellSeconds);
            nextSense = Time.time + (float)Random.NextDouble() * SenseInterval; // stagger the herd's sense ticks
        }

        // =====================================================================
        // Modules
        // =====================================================================

        public T Add<T>(T module) where T : BrainModule
        {
            module.Brain = this;
            modules.Add(module);
            module.OnAttach();
            return module;
        }

        public T Get<T>() where T : BrainModule
        {
            foreach (BrainModule m in modules)
                if (m is T t) return t;
            return null;
        }

        /// <summary>The module that is moving the creature itself right now (hunting, stealing), or null.</summary>
        public BrainModule Driver { get; private set; }

        /// <summary>A module takes over the movement (see <see cref="BrainModule.Drive"/>). A creature has one driver at a time.</summary>
        public bool Take(BrainModule module)
        {
            if (Driver != null && Driver != module) return false;
            Driver = module;
            return true;
        }

        /// <summary>The driver is finished: the Brain chooses again at once.</summary>
        public void Release(BrainModule module)
        {
            if (Driver != module) return;
            Driver = null;
            choiceDue = true;
        }

        /// <summary>Choose again at the next opportunity (a module saw something worth deciding about).</summary>
        public void WakeChoice() => choiceDue = true;

        private Needs needs;
        private Memory memory;
        private bool coreLooked;

        /// <summary>Hunger, fear, rest, territory (null for a Brain made without them).</summary>
        public Needs Needs { get { Look(); return needs; } }
        /// <summary>Hurt spots, grudges, last-known positions.</summary>
        public Memory Memory { get { Look(); return memory; } }

        private void Look()
        {
            if (coreLooked) return;
            coreLooked = true;
            needs = Get<Needs>();
            memory = Get<Memory>();
        }

        // =====================================================================
        // Thinking (called by Creature.Update on the host)
        // =====================================================================

        /// <summary>
        /// Senses, fills or drains the meters and updates the stage. <paramref name="tellVisible"/>: the creature shows a tell
        /// this frame; <paramref name="engaged"/>: it is fighting (the episode can't end mid-fight).
        /// </summary>
        internal void Think(float dt, bool tellVisible, bool engaged)
        {
            foreach (BrainModule m in modules) m.Tick(dt);

            // A fight (or anything that takes it out of the calm states) ends a module's job.
            if (Driver != null && (Creature.BrainWantsFight || !Creature.BrainInCalmState)) Driver.Interrupt();

            if (pendingAlarmAt >= 0f && Time.time >= pendingAlarmAt) FireAlarm();

            if (Time.time >= nextSense)
            {
                nextSense = Time.time + SenseInterval;
                SenseAll();
            }

            bool calm = Creature.BrainCalm;
            float decay = Profile.Decay * (Night ? 0.7f : 1f);
            foreach (Track t in Awareness.Tracks)
            {
                if (t.Who != null && t.Reading.Any && !calm)
                {
                    float gain = t.GainScale;
                    foreach (BrainModule m in modules) gain *= m.SenseGain(t, t.Reading);
                    t.Level = Mathf.Min(1f, t.Level + Profile.Gain * t.Reading.Total * Creature.BrainSenseScale * gain * dt);
                }
                else t.Level = Mathf.Max(0f, t.Level - decay * dt);
            }

            AwareStage before = Awareness.Stage;
            Awareness.Tick(dt, tellVisible, engaged);
            if (Awareness.Stage != before)
            {
                choiceDue = true;
                foreach (BrainModule m in modules) m.OnStage(before, Awareness.Stage);
                StageChanged?.Invoke(this, before, Awareness.Stage);
            }
        }

        /// <summary>True when it is time to (re)choose: every 0.5-1.0 s, or at once after a stage change or an alarm.</summary>
        internal bool ChoiceDue => choiceDue || Time.time >= nextChoice;

        /// <summary>Scores every action (chooser, then modules) and picks one.</summary>
        internal BrainAction Choose()
        {
            choiceDue = false;
            nextChoice = Time.time + 0.5f + (float)Random.NextDouble() * 0.5f;
            Scores.Clear();
            Chooser.BaseScores(this, Scores);
            foreach (BrainModule m in modules) m.Score(Scores);
            BrainAction a = Chooser.Pick(this, Scores);
            if (a != Action)
            {
                Action = a;
                ActionSince = Time.time;
            }
            return a;
        }

        /// <summary>Lets a module carry out an action itself.</summary>
        internal bool ModuleExecutes(BrainAction a)
        {
            foreach (BrainModule m in modules)
                if (m.Execute(a)) return true;
            return false;
        }

        private void SenseAll()
        {
            Awareness.Prune();
            GameManager gm = GameManager.Instance;
            float touch = Creature.BodyRadius + 0.7f;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || t.Transform == null) continue;
                bool usable = t.Alive && (gm == null || gm.Ship == null || !gm.Ship.Contains(t.Transform.position));
                Track track = Awareness.Get(t, usable);
                if (track == null) continue;
                if (!usable)
                {
                    track.Reading = default;
                    continue;
                }
                track.Reading = Senses.Read(Creature, Profile.Senses, t);
                if (Creature.IgnoresScent) // it walked over to a call: the caller's scent is no surprise
                {
                    track.Reading.Total -= track.Reading.Smell * Profile.Senses.Smell;
                    track.Reading.Smell = 0f;
                }
                if (track.Reading.Any)
                {
                    track.LastSensed = Time.time;
                    track.LastKnown = t.Transform.position;
                }
                // Touched: bumping into it counts like a shot for the fairness rule.
                // (Only a calm creature: one chasing you that catches up hasn't been "touched".)
                if (!Creature.BrainWantsFight && Senses.Flat(t.Transform.position - transform.position) < touch && t.Speed > 0.3f
                    && !modules.Exists(m => m.IgnoresTouch(t)))
                {
                    Awareness.MarkExempt("touched");
                    Awareness.Raise(track, 1f, t.Transform.position);
                }
            }

            // A driven buggy shakes the ground for three times the vibration range.
            Buggy buggy = Buggy.Instance;
            if (buggy != null && Profile.Senses.Vibration > 0f && buggy.Body != null)
            {
                float speed = buggy.Velocity.magnitude; // (co-op: the host's copy is kinematic while a crewmate drives)
                float range = Profile.Senses.VibrationRange * 3f;
                float d = Senses.Flat(buggy.transform.position - transform.position);
                if (speed > 1.5f && d < range)
                {
                    float s = Mathf.Clamp01(1f - d / range) * Mathf.Clamp01(speed / 10f);
                    Track nearest = NearestTrack(buggy.transform.position, 5f);
                    if (nearest != null)
                    {
                        nearest.Reading.Vibration = Mathf.Max(nearest.Reading.Vibration, s);
                        nearest.Reading.Total += s * Profile.Senses.Vibration;
                        nearest.LastSensed = Time.time;
                        nearest.LastKnown = buggy.transform.position;
                    }
                    else Awareness.Raise(Awareness.Anonymous(buggy.transform.position), s * Profile.Senses.Vibration * Profile.Gain * SenseInterval, buggy.transform.position);
                }
            }
        }

        private Track NearestTrack(Vector3 at, float within)
        {
            Track best = null;
            float bd = within;
            foreach (Track t in Awareness.Tracks)
            {
                if (t.Who == null || t.Who.Transform == null || !t.Who.Alive) continue;
                float d = Senses.Flat(t.Who.Transform.position - at);
                if (d < bd) { bd = d; best = t; }
            }
            return best;
        }

        // =====================================================================
        // Stimuli
        // =====================================================================

        /// <summary>A noise (Noise.Made): a jolt to whoever made it (the nearest target within 4 m) or to an unknown sound.</summary>
        internal void Hear(Vector3 position, float radius)
        {
            if (Creature.BrainCalm) return;
            float range = radius * Profile.Senses.HearingRange;
            float d = Senses.Flat(position - transform.position);
            if (d > range || range <= 0f) return;
            float loud = Mathf.Clamp01(1f - d / range);
            Vector3 ear = transform.position + Vector3.up * Mathf.Max(0.5f, Creature.Data.bodySize.y * 0.8f);
            if (!Senses.Clear(Creature, ear, position + Vector3.up * 0.5f)) loud *= Senses.WallMuffle;
            float amount = Mathf.Max(0.1f, Profile.Senses.Hearing) * loud * NoiseGain * (Night ? 1.3f : 1f) * Creature.BrainSenseScale;
            Track who = NearestTrack(position, 4f) ?? Awareness.Anonymous(position);
            Awareness.Raise(who, amount, position);
            Awareness.Note($"heard {radius:0} m noise at {d:0} m (+{amount:0.00})");
            choiceDue = true;
            // Territorial: gunfire near its ground sets it off (the fight code still asks for the tell first).
            if (Profile.Response == AlertResponse.Territorial && radius >= Noise.Gunshot && d < 18f)
                Creature.BrainProvoke(position, who.Who);
        }

        /// <summary>The smell of a carcass being cut open (Noise.Scent), within <see cref="Noise.ScentRadius"/>.</summary>
        internal void Scent(Vector3 position)
        {
            if (Creature.BrainCalm || Profile.Senses.Smell <= 0f) return;
            foreach (BrainModule m in modules) m.OnScent(position);
            Awareness.Raise(Awareness.Anonymous(position), 0.45f, position);
            Awareness.Note("smelled an open carcass");
            choiceDue = true;
        }

        /// <summary>It was shot or kicked: exempt from the tell, the shooter at the top of its mind, and the herd hears.</summary>
        internal void OnHurt(ICreatureTarget by, Vector3 at)
        {
            Awareness.MarkExempt("shot");
            Vector3 threat = by != null && by.Transform != null ? by.Transform.position : at;
            Track t = by != null ? Awareness.Get(by) : Awareness.Anonymous(threat);
            Awareness.Raise(t, 1f, threat);
            FleeHeading = Herd.Scatter(Herd.FleeHeading(transform.position, threat, Profile.DownwindBias), Random); // if it runs, it runs away
            foreach (BrainModule m in modules) m.OnHurt(by, at);
            choiceDue = true;
            Herd.Alarm(this, threat, by);
        }

        /// <summary>A herd alarm (or the commotion of a fight nearby) reaches it after <paramref name="delay"/> seconds.</summary>
        internal void OnAlarm(Vector3 threat, ICreatureTarget who, float delay, Vector3 heading)
        {
            if (pendingAlarmAt >= 0f && pendingAlarmAt <= Time.time + delay) return; // an earlier one is already coming
            pendingAlarmAt = Time.time + delay;
            pendingThreat = threat;
            pendingWho = who;
            pendingHeading = heading;
        }

        private void FireAlarm()
        {
            pendingAlarmAt = -1f;
            if (Creature == null || Creature.IsDead) return;
            Track t = pendingWho != null ? Awareness.Get(pendingWho) : Awareness.Anonymous(pendingThreat);
            t.Level = Mathf.Max(t.Level, Awareness.AlertAt + 0.1f);
            t.LastKnown = pendingThreat;
            t.LastSensed = Time.time;
            Awareness.Alarmed = true;
            FleeHeading = Herd.Scatter(pendingHeading, Random);
            Awareness.Note("answered an alarm");
            choiceDue = true;
        }

        /// <summary>Gave up / calmed down: everything forgotten.</summary>
        internal void Forget()
        {
            Awareness.Clear();
            TellDemanded = false;
            pendingAlarmAt = -1f;
            choiceDue = true;
        }

        // =====================================================================
        // Debug
        // =====================================================================

        public string Describe()
        {
            var sb = new StringBuilder();
            Track f = Awareness.Focus;
            sb.AppendLine($"{name} [{Profile.Species}] stage {Awareness.Stage} (raw {Awareness.RawStage}) meter {Awareness.FocusLevel:0.00} on {(f != null ? f.Name : "-")}, " +
                          $"tell {Awareness.TellTime:0.0}/{Awareness.TellNeeded:0.0} s, mayStrike {Awareness.MayStrike}, exempt {Awareness.Exempt}, alarmed {Awareness.Alarmed}");
            sb.AppendLine($"  action {Action} for {Time.time - ActionSince:0.0} s, creature state {Creature.StateName}, disposition {Creature.Disposition}{(TellDemanded ? ", tell demanded" : "")}");
            sb.Append("  top: ");
            foreach ((BrainAction a, float s) in Scores.Top(3)) sb.Append($"{a} {s:0.00}  ");
            sb.AppendLine();
            foreach (Track t in Awareness.Tracks)
                sb.AppendLine($"  {t.Name}: {t.Level:0.00} [{t.Reading}] main {t.Reading.Main}, last sensed {Time.time - t.LastSensed:0.0} s ago");
            sb.AppendLine("  " + Wind.Describe());
            foreach (BrainModule m in modules)
            {
                string line = m.Describe();
                if (line != null) sb.AppendLine("  " + line);
            }
            int from = Mathf.Max(0, Awareness.Log.Count - 6);
            for (int i = from; i < Awareness.Log.Count; i++) sb.AppendLine("  log " + Awareness.Log[i]);
            return sb.ToString().TrimEnd();
        }
    }
}
