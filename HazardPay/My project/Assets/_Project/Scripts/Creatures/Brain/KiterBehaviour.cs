using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// A grazing herd of Kiters (5 to 9). It owns the herd-wide rules: one animal at a time lifts its head as the lookout
    /// (every 10 to 20 s), and the whole herd drifts to fresh grass now and then (its home moves 20 to 30 m).
    /// Each animal's own rules are in <see cref="KiterBehaviour"/>.
    /// </summary>
    public class KiterHerd
    {
        public const int MinSize = 5, MaxSize = 9;
        public readonly List<Creature> Members = new List<Creature>();
        public Vector3 Centre;
        public float NextLookout = -1f, NextMigrate = -1f;
        public int Lookouts;
        public const float HomeRadius = 14f;

        public void Add(Creature c)
        {
            Members.Add(c);
            KiterBehaviour m = c.Brain != null ? c.Brain.Get<KiterBehaviour>() : null;
            if (m != null) m.Group = this;
            if (NextLookout < 0f)
            {
                NextLookout = Time.time + Random.Range(10f, 20f);
                NextMigrate = Time.time + Random.Range(70f, 130f);
            }
        }

        public IEnumerable<KiterBehaviour> Modules()
        {
            foreach (Creature c in Members)
            {
                if (c == null || c.IsDead || c.Brain == null) continue;
                KiterBehaviour m = c.Brain.Get<KiterBehaviour>();
                if (m != null) yield return m;
            }
        }

        public int Alive
        {
            get
            {
                int n = 0;
                foreach (KiterBehaviour m in Modules()) n++;
                return n;
            }
        }

        /// <summary>Run once per frame by the first living member.</summary>
        public void Tick()
        {
            if (Time.time >= NextLookout)
            {
                var ready = new List<KiterBehaviour>();
                bool someone = false;
                foreach (KiterBehaviour m in Modules())
                {
                    if (m.LookoutActive) someone = true;
                    else if (m.CanLookout) ready.Add(m);
                }
                if (someone) NextLookout = Time.time + 2f;
                else if (ready.Count == 0) NextLookout = Time.time + 3f;
                else
                {
                    ready[Random.Range(0, ready.Count)].StartLookout();
                    Lookouts++;
                    NextLookout = Time.time + Random.Range(10f, 20f);
                }
            }
            if (Time.time >= NextMigrate)
            {
                NextMigrate = Time.time + Random.Range(70f, 130f);
                Migrate();
            }
        }

        /// <summary>The herd was called somewhere: that is home now, and it stays a while before drifting on.</summary>
        public void Settle(Vector3 centre)
        {
            Centre = centre;
            NextMigrate = Time.time + Random.Range(130f, 180f);
        }

        /// <summary>The herd moves on: its home shifts 20 to 30 m (inside its region, on the navmesh).</summary>
        private void Migrate()
        {
            Vector3 mean = Vector3.zero;
            int n = 0;
            foreach (KiterBehaviour m in Modules())
            {
                if (m.Airborne) return;
                mean += m.transform.position;
                n++;
            }
            if (n == 0) return;
            mean /= n;
            int region = Regions.At(mean);
            for (int i = 0; i < 6; i++)
            {
                Vector2 d = Random.insideUnitCircle.normalized * Random.Range(20f, 30f);
                Vector3 to = mean + new Vector3(d.x, 0f, d.y);
                if (Regions.At(to) != region) continue;
                if (!NavMesh.SamplePosition(to, out NavMeshHit hit, 6f, NavMesh.AllAreas)) continue;
                Centre = hit.position;
                foreach (Creature c in Members)
                    if (c != null && !c.IsDead) c.SetHome(Centre, HomeRadius);
                return;
            }
        }
    }

    /// <summary>
    /// The Kiter's own rules (docs/BUILD-PLAN.md T10.1): a lookout lifts its head and scans; a panicked Kiter (shot at, or a
    /// predator very close) swells its bladder, folds its legs and floats 3 to 8 m up, drifting downwind for 10 to 20 s
    /// before it descends. The flight itself is moved here (<see cref="FlyTick"/>); the herd's ground flight is the Brain's.
    /// </summary>
    public class KiterBehaviour : BrainModule
    {
        public KiterHerd Group;
        public bool LookoutActive { get; private set; }
        public bool Airborne { get; private set; }
        public float Altitude { get; private set; }
        public int Lifts { get; private set; }
        public int LookoutCount { get; private set; }
        public Vector3 Drift { get; private set; }
        public float NextLiftOk;

        /// <summary>Tests: no automatic lift-off (the test asks for it).</summary>
        public static bool NoAutoLift;

        public Transform transform => Brain.transform;

        private KiterBody visual;
        private float lookoutUntil;
        private bool panicRequested, heldStill;
        private enum Phase { Rise, Drift, Descend }
        private Phase phase;
        private float flightStart, flyFor, targetAlt;
        private int regionAtLift, landingTries;
        private Vector3 liftOrigin;

        public override void OnAttach()
        {
            visual = Creature.GetComponent<KiterBody>();
            if (Group == null)
            {
                Group = new KiterHerd { Centre = Creature.transform.position }; // a loner is a herd of one
                Group.Add(Creature);
            }
        }

        public bool CanLookout =>
            !LookoutActive && !Airborne && Brain.Awareness.Stage == AwareStage.Unaware && Creature.Disposition == Disposition.Calm;

        // ---------- Lookout ----------

        public void StartLookout()
        {
            LookoutActive = true;
            LookoutCount++;
            lookoutUntil = Time.time + Random.Range(3.5f, 5f);
            if (visual != null) visual.Lookout = 1f;
            if (!Brain.HoldStill)
            {
                Brain.HoldStill = true;
                heldStill = true;
            }
            Brain.Awareness.Note("lookout");
        }

        private void EndLookout()
        {
            LookoutActive = false;
            if (visual != null) visual.Lookout = 0f;
            if (heldStill) Brain.HoldStill = false;
            heldStill = false;
        }

        /// <summary>The lookout sees and smells further: its meter fills faster.</summary>
        public override float SenseGain(Track track, SenseReading reading) => LookoutActive ? 1.5f : 1f;

        // ---------- Panic ----------

        public override void OnHurt(ICreatureTarget by, Vector3 at)
        {
            if (!Airborne) panicRequested = true;
        }

        /// <summary>Asks for a lift-off (tests, and the rules below). False if it is already up or the herd is nowhere.</summary>
        public bool Lift(bool alarmHerd)
        {
            if (Airborne || Creature == null || Creature.IsDead || Creature.Trapped) return false;
            EndLookout();
            Airborne = true;
            Lifts++;
            phase = Phase.Rise;
            Altitude = 0f;
            liftOrigin = Creature.transform.position;
            regionAtLift = Regions.At(liftOrigin);
            flightStart = Time.time;
            flyFor = Random.Range(10f, 20f);
            targetAlt = Random.Range(3f, 8f);
            landingTries = 0;
            Vector3 wind = Wind.Dir;
            wind.y = 0f;
            Drift = wind * (1.1f + 1.6f * Wind.Strength) + Quaternion.Euler(0f, Random.Range(-15f, 15f), 0f) * wind * 0.3f;
            if (visual != null)
            {
                visual.Swell = 1f;
                visual.Fold = 1f;
            }
            Sfx.PlayAt(Sfx.Hiss, Creature.transform.position, 0.45f);
            Brain.Awareness.Note($"lift-off to {targetAlt:0.0} m for {flyFor:0} s");
            Creature.EnterAir();
            if (alarmHerd)
            {
                Brain.Awareness.Alarmed = true;
                Herd.Alarm(Brain, Creature.transform.position + Vector3.back * 4f, null);
            }
            return true;
        }

        public override void Tick(float dt)
        {
            if (Creature == null || Creature.IsDead) return;
            if (Group != null && IsLead) Group.Tick();

            if (Airborne) return;
            if (visual != null) visual.Graze = Brain.Action == BrainAction.Graze && !LookoutActive && Creature.Rig.Speed < 0.3f ? 1f : 0f;

            if (LookoutActive && (Time.time >= lookoutUntil || Brain.Awareness.Stage != AwareStage.Unaware || Creature.Disposition == Disposition.Fleeing))
                EndLookout();

            if (panicRequested)
            {
                panicRequested = false;
                if (!NoAutoLift && Time.time >= NextLiftOk - 10f) Lift(false); // shot at: up it goes (herd already alarmed by the hit)
                return;
            }
            if (NoAutoLift || Time.time < NextLiftOk) return;

            // A predator very close, or something up in its face while it is Alert.
            Vector3 p = Creature.transform.position;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c == Creature || c.IsDead || c.Data.role == HazardPay.Data.CreatureRole.Grazer) continue;
                if (!(c.BrainWantsFight || c.IsEngaged || c.IsPredating)) continue;
                if (Senses.Flat(c.transform.position - p) < 10f)
                {
                    Lift(true);
                    return;
                }
            }
            Track f = Brain.Awareness.Focus;
            if (Brain.Awareness.Stage == AwareStage.Alert && f != null && Time.time - f.LastSensed < 1f &&
                Senses.Flat(f.LastKnown - p) < 5f)
                Lift(true);
        }

        private bool IsLead
        {
            get
            {
                foreach (Creature c in Group.Members)
                    if (c != null && !c.IsDead) return c == Creature;
                return false;
            }
        }

        // ---------- Flight (driven by Creature.AirborneTick) ----------

        public void FlyTick(float dt)
        {
            Transform t = Creature.transform;
            Vector3 p = t.position;
            float since = Time.time - flightStart;

            Vector3 horizontal = phase == Phase.Rise ? Drift * Mathf.Clamp01(Altitude / Mathf.Max(1f, targetAlt)) * 0.5f : Drift;
            Vector3 next = p + horizontal * dt;
            if (Regions.At(next) != regionAtLift) horizontal = Vector3.zero; // the ridge is as far as it goes
            p += horizontal * dt;

            switch (phase)
            {
                case Phase.Rise:
                    Altitude = Mathf.MoveTowards(Altitude, targetAlt, Mathf.Lerp(0.9f, 2.4f, Mathf.Clamp01(Altitude / 2f)) * dt);
                    if (Altitude >= targetAlt - 0.05f) phase = Phase.Drift;
                    break;
                case Phase.Drift:
                    if (since >= flyFor) phase = Phase.Descend;
                    break;
                case Phase.Descend:
                    Altitude = Mathf.MoveTowards(Altitude, 0f, 2.2f * dt);
                    if (Altitude <= 0.02f) Touchdown(p);
                    break;
            }

            float ground = Land.Height(p.x, p.z);
            float bob = phase == Phase.Drift ? Mathf.Sin(Time.time * 1.3f + flightStart) * 0.12f : 0f;
            t.position = new Vector3(p.x, ground + Altitude + bob, p.z);
            if (horizontal.sqrMagnitude > 0.01f)
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(horizontal), 25f * dt);
        }

        private void Touchdown(Vector3 p)
        {
            Vector3 at;
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) at = hit.position;
            else if (++landingTries < 3)
            {
                Altitude = 0.4f;
                flyFor += 3f;
                phase = Phase.Drift;
                Drift = Vector3.zero;
                return;
            }
            else if (NavMesh.SamplePosition(liftOrigin, out hit, 12f, NavMesh.AllAreas)) at = hit.position;
            else at = liftOrigin;
            Airborne = false;
            Altitude = 0f;
            NextLiftOk = Time.time + 15f;
            if (visual != null)
            {
                visual.Swell = 0f;
                visual.Fold = 0f;
            }
            Brain.Awareness.Note("landed");
            Creature.ExitAir(at);
        }

        public override string Describe() =>
            $"kiter: lookout {LookoutActive}, airborne {Airborne} (alt {Altitude:0.0} m, lifts {Lifts}), herd {(Group != null ? Group.Alive : 0)}, lookouts {LookoutCount}";
    }
}
