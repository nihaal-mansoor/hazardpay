using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Vehicles;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// How the Prism Eel hunts. The host steers it in every state (it never uses the ordinary walking and chasing); all machines draw
    /// the ridge while it is under and the body while it is out, from <see cref="SpeciesRules.Mode"/>, its place and
    /// <see cref="SpeciesRules.Point"/> (where it comes up).
    /// </summary>
    public class PrismEelRules : SpeciesRules
    {
        // What Mode means. Up to Under it is below the sand.
        private const int Roam = 0, Listen = 1, Race = 2, Circle = 3, Under = 4, Leap = 5, Lying = 6, Dive = 7;

        public const float TellSeconds = 1.1f;
        private const float Depth = -1.7f;
        private const float RoamSpeed = 2.4f, RaceSpeed = 9.5f, CircleSpeed = 8.5f, CircleRadius = 3.4f;
        private const float LeapSeconds = 0.95f, LieSeconds = 3.8f, TangledSeconds = 8f, DiveSeconds = 0.85f;
        private const float BlastRadius = 1.35f, BlastPush = 5f, BlastLift = 5f, BuggyDent = 0.08f, BuggyReach = 1.1f;
        // The jump: how far, how high, and how long that way is.
        private const float Span = 3.4f, Height = 2f, ArcLength = 5.5f, HeadEnd = 5.3f, BodyLength = 3.4f;

        // What it feels, in metres.
        private const float FeelsSprint = 46f, FeelsWalk = 24f, FeelsCrouch = 3.5f, WalkPace = 4f;
        private const float FeelsEngine = 130f, FeelsIdleEngine = 95f, EngineLingers = 10f; // the ground hums on for a while after it stops
        private const float AttentionPerSecond = 0.95f, AttentionLost = 0.16f, ListensAt = 0.3f;
        private const float RoamRadius = 34f, GiveUpAfter = 16f, RestShort = 3.5f, RestLong = 6.5f;
        private const float OthersKeepOff = 16f;
        private const int MostAtOnce = 2; // this many race for the same noise; the rest listen

        private static readonly List<PrismEelRules> all = new List<PrismEelRules>();
        private static readonly Color Glow = new Color(1f, 0.62f, 0.75f), Dust = new Color(0.86f, 0.93f, 0.96f, 0.7f);

        internal EelBody Eel;
        internal float Scale = 1f;

        private SandRidge ridge;
        private SandMark mark;
        private Vector3 way = Vector3.forward;
        private float nextRumble;

        // Host.
        private float attention, nextFeel, heardAt = -99f, restUntil, lieUntil, turned, circleTurns = 1f, side = 1f, startAngle, nextRoam, engineAt = -99f;
        private Vector3 heard, roamTo, enginePlace;
        private ICreatureTarget heardWho;

        public override bool Immune => Mode <= Under && !Creature.SilentDeaths;
        /// <summary>It is after something, or coming up.</summary>
        private bool Busy => Mode >= Race && Mode <= Lying;
        private bool IsOut => Mode == Leap || Mode == Lying || Mode == Dive;

        // ---------- every machine ----------

        private void OnEnable() => all.Add(this);

        private void OnDisable()
        {
            all.Remove(this);
            Clear();
        }

        private void Clear()
        {
            ridge?.Remove();
            mark?.Remove();
            ridge = null;
            mark = null;
        }

        public override void OnBuilt()
        {
            foreach (WeakPoint w in WeakPoints) Eel.Ride(w.transform, 0.42f, 0f, 0.85f);
            Eel.Bend(t => Lain(transform.position, transform.forward, t), transform.right);
            Eel.Show(false);
            if (IsHost && !Creature.SilentDeaths) Owner.Lift = Depth;
            restUntil = Time.time + Random.Range(0f, 3f);
        }

        public override RigPose? Rig => RigPose.Idle;

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset) => pitch = roll = 0f;

        public override void OnMode(int from, int to)
        {
            if (to != Under) { mark?.Remove(); mark = null; }
            switch (to)
            {
                case Under:
                    mark = new SandMark(Point, BlastRadius * Scale, 0.42f, Glow);
                    Sfx.PlayAtLocal(Sfx.Tremor, Point, 0.8f);
                    break;
                case Leap:
                    way = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                    Vector3 at = OnSand(Point, 0.2f);
                    Particles.Burst(Puff.Dust, at, Vector3.up, 26, Dust, 1.9f);
                    Fx.Burst(at, new Color(0.75f, 0.95f, 1f), 14, 6f, 0.09f);
                    Sfx.PlayAtLocal(Sfx.Charge, at, 1f);
                    Sfx.PlayAtLocal(Sfx.Swing, at, 1f);
                    break;
                case Lying:
                    Particles.Burst(Puff.Dust, OnSand(Point + way * (Span + 0.6f), 0.15f), Vector3.up, 14, Dust, 1.1f);
                    Sfx.PlayAtLocal(Sfx.HeavyStep, OnSand(Point + way * Span, 0.2f), 1f);
                    break;
                case Dive:
                    Sfx.PlayAtLocal(Sfx.Hiss, transform.position, 0.7f);
                    break;
                case Roam when from == Dive:
                    ridge?.Restart(transform.position, transform.forward);
                    break;
            }
        }

        public override void Look(float dt)
        {
            if (ridge == null) ridge = new SandRidge("PrismEelRidge", 4.2f * Scale, 0.72f * Scale, 0.4f * Scale, 0.5f * Scale, new Color(1f, 0.62f, 0.64f), new Color(1f, 0.88f, 0.5f), new Color(0.55f, 0.95f, 0.85f));
            float speed = Owner.Rig.Speed;
            float want = IsOut || Mode == Under ? 0f : Mode == Listen ? 0.35f : speed < 0.4f ? 0.3f : Mode == Roam ? 0.75f : 1f;
            ridge.Tick(transform.position, transform.forward, want, speed > 1f, dt);
            mark?.Tick(ModeTime / TellSeconds);

            if ((Mode == Race || Mode == Circle) && Time.time >= nextRumble)
            {
                nextRumble = Time.time + 0.4f;
                Sfx.PlayAtLocal(Sfx.HeavyStep, transform.position, 0.8f);
            }

            Eel.Show(IsOut);
            if (!IsOut) return;
            if (Mode == Leap) Eel.Bend(t => Jumping(t, ModeTime), Vector3.Cross(Vector3.up, way));
            else Eel.Bend(t => Lain(t, Mode == Dive ? ModeTime : 0f), Vector3.Cross(Vector3.up, way));
        }

        private static Vector3 OnSand(Vector3 p, float above) => new Vector3(p.x, Land.Height(p.x, p.z) + above, p.z);

        /// <summary>Where the part this far behind the head is, so many seconds into the jump: up out of the sand, over, and flat down.</summary>
        private Vector3 Jumping(float t, float time)
        {
            float share = Mathf.Clamp01(time / LeapSeconds), behind = t * BodyLength;
            float d = Mathf.Lerp(-0.3f, ArcLength + 2f, 1f - (1f - share) * (1f - share) * (1f - share * 0.4f)) - behind;
            Vector3 p;
            if (d < 0f) p = OnSand(Point, d * Scale);
            else
            {
                float u = Mathf.Min(1f, d / ArcLength), x = Span * u + Mathf.Max(0f, d - ArcLength);
                p = OnSand(Point + way * (x * Scale), (4f * Height * u * (1f - u) + 0.3f * u) * Scale);
            }
            float flop = Mathf.Clamp01((share - 0.7f) / 0.3f);
            return flop > 0f ? Vector3.Lerp(p, Lain(t, 0f), flop * flop) : p;
        }

        /// <summary>Lying on the sand beyond the spot where it came up; diving, it slides on, head first into the sand.</summary>
        private Vector3 Lain(float t, float diving)
        {
            float x = HeadEnd - t * BodyLength + diving / DiveSeconds * (BodyLength + 1.2f), under = Mathf.Max(0f, x - HeadEnd);
            float squirm = Mathf.Sin(Time.time * 8f - t * 7f) * 0.13f * (0.4f + t);
            Vector3 p = Point + (way * (x - under * 0.45f) + Vector3.Cross(Vector3.up, way) * squirm) * Scale;
            return OnSand(p, (0.29f - 0.16f * t - under * 0.9f + (t < 0.2f ? (0.2f - t) * (0.5f + 0.5f * Mathf.Sin(Time.time * 5f)) : 0f)) * Scale);
        }

        /// <summary>Dead (or standing in for a picture): a gentle curve on the ground round its middle.</summary>
        private Vector3 Lain(Vector3 middle, Vector3 forward, float t)
        {
            Vector3 across = Vector3.Cross(Vector3.up, forward);
            return middle + (forward * (1.22f - 2.5f * t) + across * (Mathf.Sin(t * Mathf.PI * 2.2f) * 0.26f) + Vector3.up * (0.33f - 0.29f * Mathf.Pow(Mathf.Clamp01((t - 0.35f) / 0.65f), 1.4f))) * Scale;
        }

        public override void OnDied()
        {
            Clear();
            Eel.Show(true);
            // In its own frame, whichever way it is turned: the box it is carried by is measured from there.
            Vector3 at = transform.position;
            Quaternion turned = transform.rotation;
            Eel.Bend(t => at + turned * Lain(Vector3.zero, Vector3.forward, t), transform.right);
            Eel.Dull(Owner.IsRare);
        }

        // ---------- the host: what it feels ----------

        private void Feel(float dt)
        {
            attention = Mathf.Max(0f, attention - AttentionLost * dt);
            if (Time.time < nextFeel) return;
            const float every = 0.1f;
            nextFeel = Time.time + every;

            float best = 0f;
            Vector3 place = default;
            ICreatureTarget who = null;
            Buggy buggy = Buggy.Instance;
            if (buggy != null && buggy.EngineRunning)
            {
                engineAt = Time.time;
                enginePlace = buggy.transform.position;
            }
            float hum = 1f - (Time.time - engineAt) / EngineLingers;
            if (hum > 0f)
            {
                float reach = (buggy != null && buggy.Velocity.magnitude > 2f ? FeelsEngine : FeelsIdleEngine) * hum * Benefits.SenseScale, d = Owner.EcoDistance(enginePlace);
                if (d < reach && Home(enginePlace)) { best = 1.4f - d / reach * 0.6f; place = enginePlace; }
            }
            if (best <= 0f)
                foreach (ICreatureTarget t in Targets.All)
                {
                    if (t == null || !t.Alive || t.Transform == null || t.Speed < 0.4f || !Home(t.Transform.position)) continue;
                    if (buggy != null && buggy.DistanceToBody(t.Transform.position) < 0.3f) continue; // riding: no steps
                    float reach = t.Crouching ? FeelsCrouch : t.Sprinting ? FeelsSprint : FeelsWalk * Mathf.Clamp01(t.Speed / WalkPace);
                    reach *= Senses.StepCarry(t); // Quiet Boots
                    float s = 1f - Owner.EcoDistance(t.Transform.position) / (reach * Benefits.SenseScale);
                    if (s > best) { best = s; place = t.Transform.position; who = t; }
                }
            if (best <= 0f) return;
            attention = Mathf.Min(1.3f, attention + (best + 0.15f) * AttentionPerSecond * every);
            heard = place;
            heardWho = who;
            heardAt = Time.time;
        }

        private static bool Home(Vector3 p) => Regions.At(p) == 4;

        /// <summary>Enough others are already after this noise.</summary>
        private bool Crowded()
        {
            int n = 0;
            foreach (PrismEelRules e in all)
                if (e != this && e.IsHost && e.Busy && (e.heard - heard).sqrMagnitude < 30f * 30f) n++;
            return n >= MostAtOnce;
        }

        /// <summary>Another one is circling or coming up right here: wait until it is done.</summary>
        private bool Taken()
        {
            foreach (PrismEelRules e in all)
                if (e != this && e.IsHost && e.Mode >= Circle && e.Mode <= Lying && (e.heard - heard).sqrMagnitude < 12f * 12f) return true;
            return false;
        }

        // ---------- the host: what it does ----------

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            Feel(dt);
            if (IsOut) { OutTick(dt); return !Owner.WindingUp && !Owner.Striking && !Owner.Staggered; }
            if (Owner.WindingUp)
            {
                // To the spot itself, under the swelling sand.
                Vector3 to = Point - transform.position;
                to.y = 0f;
                if (to.magnitude > 0.1f) Owner.RulesSlide(to, Mathf.Min(8f, to.magnitude / dt), dt, 0.3f);
                return false;
            }
            Owner.Lift = Mathf.MoveTowards(Owner.Lift, Depth, dt * 4f);
            switch (Mode)
            {
                case Race: RaceTick(); break;
                case Circle: CircleTick(dt); break;
                default: RoamTick(); break;
            }
            return true;
        }

        private void RoamTick()
        {
            if (attention >= 1f && Time.time >= restUntil && !Crowded())
            {
                Mode = Race;
                Sfx.PlayAt(Sfx.Hiss, transform.position, 0.8f);
                return;
            }
            // Something moved: it stops and listens. Hold still now, and it swims on.
            bool listens = attention > ListensAt && Time.time >= restUntil;
            Mode = listens ? Listen : Roam;
            if (listens) { Owner.EcoStand(false); return; }
            if (Time.time >= nextRoam || Owner.EcoDistance(roamTo) < 3f)
            {
                nextRoam = Time.time + Random.Range(9f, 16f);
                Vector2 r = Random.insideUnitCircle * RoamRadius;
                Vector3 to = Owner.HomePoint + new Vector3(r.x, 0f, r.y);
                roamTo = NavMesh.SamplePosition(OnSand(to, 0f), out NavMeshHit hit, 8f, NavMesh.AllAreas) ? hit.position : transform.position;
            }
            Owner.EcoMove(roamTo, RoamSpeed);
        }

        private void RaceTick()
        {
            float away = Owner.EcoDistance(heard);
            if (ModeTime > GiveUpAfter || !Home(heard)) { Calm(RestShort); return; }
            if (Taken() && away < OthersKeepOff) { Owner.EcoStand(false); return; }
            if (away > CircleRadius + 0.8f)
            {
                Owner.EcoMove(heard, RaceSpeed);
                return;
            }
            Vector3 from = transform.position - heard;
            startAngle = Mathf.Atan2(from.z, from.x);
            side = Random.value < 0.5f ? -1f : 1f;
            circleTurns = Random.Range(0.85f, 1.3f);
            turned = 0f;
            Owner.RulesStand();
            Mode = Circle;
        }

        private void CircleTick(float dt)
        {
            turned += CircleSpeed / CircleRadius * dt;
            float a = startAngle + side * turned;
            Vector3 to = heard + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * CircleRadius - transform.position;
            to.y = 0f;
            Owner.RulesSlide(to, Mathf.Min(CircleSpeed * 1.35f, to.magnitude / Mathf.Max(dt, 0.001f)), dt, 0.3f);
            Owner.RulesFace(to, 720f);
            if (Owner.EcoDistance(heard) > CircleRadius * 3.5f) { Mode = Race; return; } // it felt you further off
            if (turned < circleTurns * Mathf.PI * 2f) return;

            ICreatureTarget who = heardWho ?? Owner.NearestContractor() ?? Owner.Target;
            if (who == null || who.Transform == null) { Calm(RestShort); return; }
            Point = OnSand(heard, 0f);
            Owner.Brain?.Awareness.ServeTell("the ridge raced up and circled");
            Owner.RulesFight(who);
            Owner.RulesTell(0, TellSeconds);
            if (!Owner.WindingUp) Calm(RestShort);
        }

        public override void TellStarted(int move)
        {
            Owner.AimDirection = ClearWay();
            Mode = Under;
        }

        /// <summary>A direction with open, fairly level sand to land on; beside the buggy if it is about to come up under it.</summary>
        private Vector3 ClearWay()
        {
            Buggy buggy = Buggy.Instance;
            bool under = buggy != null && buggy.DistanceToBody(Point) < BuggyReach + 1.5f;
            float first = Random.value * 360f;
            Vector3 best = Quaternion.Euler(0f, first, 0f) * Vector3.forward;
            for (int i = 0; i < 10; i++)
            {
                Vector3 d = under && i < 2 ? Vector3.ProjectOnPlane(buggy.transform.right * (i == 0 ? 1f : -1f), Vector3.up).normalized : Quaternion.Euler(0f, first + i * 36f, 0f) * Vector3.forward;
                Vector3 end = OnSand(Point + d * (HeadEnd + 0.5f), 0f);
                if (Mathf.Abs(end.y - Land.Height(Point.x, Point.z)) > 1.6f || NavMesh.Raycast(OnSand(Point, 0f), end, out _, NavMesh.AllAreas)) continue;
                return d;
            }
            return best;
        }

        public override void Strike(int move)
        {
            Owner.RulesWarp(Point);
            Mode = Leap;
            way = Owner.AimDirection;
            lieUntil = Time.time + LeapSeconds + LieSeconds;
            Owner.RulesBlast(Point, BlastRadius * Scale, Owner.Damage, BlastPush, BlastLift, 0.7f, 1.6f);
            Buggy buggy = Buggy.Instance;
            if (buggy == null || buggy.DistanceToBody(OnSand(Point, 0.4f)) > BuggyReach) return;
            buggy.Damage(BuggyDent);
            lieUntil = Time.time + LeapSeconds + TangledSeconds; // caught in the wheels
        }

        public override bool Attacking(int move, float time, float dt) => Time.time < lieUntil;
        public override float RecoverSeconds(int move) => 0.05f;

        /// <summary>Jumping, lying and diving: the hit box goes where the body is.</summary>
        private void OutTick(float dt)
        {
            float land = (HeadEnd - BodyLength * 0.5f) * Scale;
            switch (Mode)
            {
                case Leap:
                    if (ModeTime < LeapSeconds)
                    {
                        Owner.RulesSlide(way, land / LeapSeconds, dt, 0.3f);
                        Vector3 middle = Jumping(0.5f, ModeTime);
                        Owner.Lift = Mathf.Max(Depth, middle.y - Land.Height(middle.x, middle.z) - 0.35f);
                        break;
                    }
                    Mode = Lying;
                    Owner.Lift = 0f;
                    break;
                case Lying:
                    Owner.Lift = 0f;
                    if (Owner.Staggered || Owner.Striking) break;
                    if (Time.time < lieUntil - 0.2f) Owner.RulesStagger(lieUntil - Time.time); // a stun must not save it from the rest of its time in the open
                    else Mode = Dive;
                    break;
                case Dive:
                    Owner.RulesStand();
                    Owner.RulesSlide(way, 2.4f, dt, 0.3f);
                    Owner.Lift = Mathf.MoveTowards(Owner.Lift, Depth, dt * 2.2f);
                    if (ModeTime < DiveSeconds) break;
                    Calm(Random.Range(RestShort, RestLong));
                    break;
            }
        }

        /// <summary>Back to swimming its rounds, away from here, and deaf for a while.</summary>
        private void Calm(float seconds)
        {
            attention = 0f;
            restUntil = Time.time + seconds;
            Owner.RulesGiveUp(0f);
            Mode = Roam;
            Vector3 off = transform.position - heard;
            off.y = 0f;
            off = Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * (off.sqrMagnitude > 0.1f ? off.normalized : transform.forward);
            roamTo = NavMesh.SamplePosition(OnSand(transform.position + off * 16f, 0f), out NavMeshHit hit, 8f, NavMesh.AllAreas) ? hit.position : transform.position;
            nextRoam = Time.time + 9f;
        }
    }
}
