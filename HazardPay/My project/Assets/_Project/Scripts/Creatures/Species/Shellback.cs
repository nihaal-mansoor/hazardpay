using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Vehicles;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Shellback: a big plated grazer that stands high on a slope, curls up when it sees you below and rolls down at you.
    /// Sidestep so that it hits rock, and it lands on its back with its soft belly up.
    /// </summary>
    public class Shellback : SpeciesKit
    {
        private const float NominalHeight = 1.6f;

        public override string Name => "Shellback";
        public override int Region => 3;
        public override float MassKg => 300f;
        public override Vector3 CarcassBox => new Vector3(1.5f, 1.1f, 2.2f);
        public override Resident[] Residents(bool night) => new[] { new Resident(Data, night ? 2 : 4) };

        public override string[] OrganNames => new[] { "Shell Oil", "Slope Liver", "Roller Heart", "Spinning Gland", "Plate Pearl", "Hill Star" };
        // Round the edge of the belly, where the plates end.
        public override CutPattern Cut => Organs.Pattern(0.62f, -1f, Organs.Line(-1f, 0f, -0.55f, 0.2f, 0.1f, 0.22f, 0.65f, 0.12f, 1f, -0.08f));
        public override string FieldNote => "It rolls down at you from high ground. Step aside so it hits rock: it lands on its back, soft belly up.";

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(170f, 26f, 3f, new Vector3(1.5f, NominalHeight, 2.6f), new Color(0.42f, 0.27f, 0.47f), 60);
            c.attackRange = 2f;
            c.attackCooldown = 1.8f;
            c.tellDuration = 1.3f;
            c.staggerDamage = 110f;
            c.silhouette = "A low dome of five broad plates on short legs, with a flat tail. Rolled up: a ball as tall as your shoulder.";
            c.dayBehaviour = "Stands high on the slopes and looks out over the canyon.";
            c.nightBehaviour = "Dozes on the ridges; fewer of them are about.";
            c.attackTell = "It curls into a ball and rocks back and forth with a deep hum before it rolls.";
            return c;
        }

        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            Senses = new SenseProfile
            {
                Sight = 1f, Hearing = 0.3f, Smell = 0.15f, Vibration = 0.25f,
                SightRange = 32f, Fov = 170f, HearingRange = 0.8f, SmellRange = 6f, VibrationRange = 6f
            },
            Response = AlertResponse.Attack,
            Gain = 0.8f, Decay = 0.12f, Herd = false, GrazeShare = 0.7f, TellSeconds = 1.2f,
            Modules = { () => new HighGround() }
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Main = new Color(0.46f, 0.28f, 0.52f);
            look.Dark = new Color(0.32f, 0.20f, 0.42f);
            look.Second = new Color(0.72f, 0.88f, 0.76f);
            look.Limb = new Color(0.90f, 0.80f, 0.62f);
            look.Eye = new Color(1f, 0.85f, 0.35f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / NominalHeight;
            var shell = new RollingShell(model, body, k, look, false);
            Weak(model, new Vector3(0f, -0.3f, 0f) * k, 0.75f * k, new Color(0.75f, 1f, 0.8f));
            model.Rig.OnSlopes = true;
            root.gameObject.AddComponent<ShellbackRules>().Shell = shell;
        }
    }

    public class ShellbackRules : SpeciesRules
    {
        // What Mode means.
        private const int Walk = 0, Curl = 1, Rolling = 2, OnBack = 3;
        private const int MoveRoll = 0, MoveTail = 1, MoveBarge = 2;
        private const int CastCrash = 0, CastSwipe = 1;

        private const float MinDrop = 1.5f, RollNear = 6f, RollFar = 36f;
        private const float StartSpeed = 6.5f, TopSpeed = 14f, SlopePull = 17f, FlatDrag = 3f, SteerDegrees = 13f;
        private const float BackSeconds = 4.2f, CrashSpeed = 4.5f, BuggyDent = 0.12f;
        private const float SwipeReach = 1.9f, BargeSpeed = 8f, BargeSeconds = 0.8f;
        private const float RollPush = 8f, RollLift = 4f;

        internal RollingShell Shell;

        private readonly List<ICreatureTarget> hit = new List<ICreatureTarget>();
        private Vector3 rollDir, perch;
        private float speed, nextPerch, nextBarge, waitingSince, dust, rumble, rolled, swipe;
        private bool hasPerch;

        // ---------- every machine ----------

        public override void OnBuilt() => Shell.Attach(Owner);

        public override RigPose? Rig => Mode == OnBack || Mode == Curl || Mode == Rolling ? RigPose.Idle : (RigPose?)null;

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            float k = Shell.Scale;
            switch (Mode)
            {
                case Curl:
                    pitch = roll = 0f;
                    break;
                case Rolling:
                    pitch = roll = 0f;
                    offset.y = Mathf.Abs(Mathf.Sin(rolled * 0.55f)) * 0.22f * k; // a little bounce
                    break;
                case OnBack:
                    pitch = 0f;
                    roll = 180f + Mathf.Sin(ModeTime * 7f) * 9f;
                    offset.y = -0.12f * k;
                    break;
                default:
                    if (Owner.Staggered) break;
                    Vector3 p = Owner.transform.position; // it leans with the slope it stands on
                    pitch += Mathf.Atan(Slopes.Fall(p, Owner.transform.forward)) * Mathf.Rad2Deg;
                    roll += Mathf.Atan(Slopes.Fall(p, -Owner.transform.right)) * Mathf.Rad2Deg;
                    break;
            }
        }

        public override void Look(float dt)
        {
            bool ball = Mode == Curl || Mode == Rolling;
            // Rocking: a little at first, then further and further, until it goes.
            Shell.Rock = Mode == Curl ? Mathf.Sin(ModeTime * 10f) * Mathf.Lerp(6f, 34f, ModeTime / 1.2f) : Mathf.MoveTowards(Shell.Rock, 0f, 120f * dt);
            Shell.Step(dt, ball ? RollingShell.Form.Ball : Mode == OnBack ? RollingShell.Form.OnBack : RollingShell.Form.Walking);
            WeakPoints[0].SetExposed(Mode == OnBack);

            CreatureRig rig = Owner.GetComponent<CreatureRig>();
            rig.Fold = ball ? 1f : 0f;
            for (int i = 0; i < rig.Legs.Count; i++)
            {
                CreatureRig.Leg leg = rig.Legs[i];
                if (Mode != OnBack) { leg.Hold = null; continue; }
                float kick = Mathf.Sin(ModeTime * 13f + i * 1.9f) * 0.16f;
                leg.Hold = new Vector3(-Mathf.Sign(leg.RestLocal.x) * 0.42f, 1.42f + kick * 0.4f, Mathf.Sign(leg.RestLocal.z) * 0.6f + kick) * Shell.Scale;
            }

            swipe = Mathf.MoveTowards(swipe, 0f, dt / 0.45f);
            float wag = Owner.Move == MoveTail && Owner.WindingUp ? Mathf.Sin(Owner.StateTime * 16f) * 22f + 35f * Owner.TellShare : Mathf.Sin(Time.time * 1.4f) * 9f;
            Shell.Tail.localRotation = Quaternion.Euler(Owner.WindingUp && Owner.Move == MoveTail ? 18f : 0f, wag - Mathf.Sin(swipe * Mathf.PI) * 95f, 0f);

            if (Mode == Rolling) RollEffects(dt);
        }

        private void RollEffects(float dt)
        {
            Vector3 p = Owner.transform.position;
            rolled += Shell.Moved;
            dust -= Shell.Moved;
            if (dust <= 0f)
            {
                dust = 0.9f;
                Particles.Burst(Puff.Dust, p + Vector3.up * 0.2f, Vector3.up, 3);
                Slopes.Flatten(p, Shell.Radius + 0.4f, Owner.transform.forward);
            }
            rumble -= dt;
            if (rumble > 0f) return;
            rumble = 0.24f;
            Sfx.PlayAtLocal(Sfx.HeavyStep, p, 1f);
        }

        public override void OnCast(int what, Vector3 at)
        {
            if (what == CastSwipe) { swipe = 1f; return; }
            Particles.Burst(Puff.Dust, at, Vector3.up, 16, null, 1.8f);
            Particles.Burst(Puff.Sparks, at, -Owner.transform.forward, 10);
            Sfx.PlayAtLocal(Sfx.KickHit, at, 1f);
            Sfx.PlayAtLocal(Sfx.Crack, at, 0.7f);
            Slopes.Shake(at, 14f, 0.45f);
        }

        public override void OnDied() => Shell.Die();

        // ---------- host ----------

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            // A hit or a trap can end any of this at any time.
            bool rolling = Owner.Move == MoveRoll;
            if (Mode == OnBack ? !Owner.Staggered : Mode != Walk && !rolling) Mode = Walk;
            return false;
        }

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            Vector3 me = Owner.transform.position;
            float drop = Land.Height(me.x, me.z) - Land.Height(playerPos.x, playerPos.z);

            if (ready && distance < Owner.BodyRadius + SwipeReach * 0.8f && Take())
            {
                Owner.RulesTell(MoveTail, 0.7f);
                return true;
            }
            if (ready && distance > RollNear && distance < RollFar && drop > MinDrop && Owner.SeesTarget && Slopes.CleanRun(me, playerPos, MinDrop) && Take())
            {
                hasPerch = false;
                Owner.RulesTell(MoveRoll, Random.Range(1.2f, 1.6f));
                return true;
            }
            if (ready && Time.time > nextBarge && distance > 3.2f && distance < 7.5f && Mathf.Abs(drop) < 1.2f && Owner.SeesTarget && Take())
            {
                nextBarge = Time.time + Random.Range(5f, 8f);
                Owner.RulesTell(MoveBarge, 0.85f);
                return true;
            }

            // Back up the hill, to somewhere it can roll from.
            if (Time.time >= nextPerch)
            {
                nextPerch = Time.time + 1.2f;
                bool stale = hasPerch && !Slopes.CleanRun(perch, playerPos, MinDrop);
                if (!hasPerch || stale || waitingSince > 0f && Time.time - waitingSince > 5f)
                {
                    hasPerch = Slopes.Perch(me, 0f, 34f, playerPos, out perch);
                    waitingSince = 0f;
                }
            }
            if (!hasPerch) Owner.RulesMove(playerPos, 0.9f);
            else if (Owner.EcoDistance(perch) > 1.4f) Owner.RulesMove(perch, 1.35f);
            else
            {
                if (waitingSince <= 0f) waitingSince = Time.time;
                Owner.RulesStand();
                Owner.RulesFace(playerPos - me, 200f);
            }
            return true;
        }

        private bool Take() => AttackTokens.TryTake(Owner, Owner.Target);

        public override void TellStarted(int move)
        {
            Vector3 p = Owner.transform.position;
            if (move != MoveRoll) { Sfx.PlayAt(move == MoveTail ? Sfx.Hiss : Sfx.Charge, p, 0.9f); return; }
            Mode = Curl;
            Sfx.PlayAt(Sfx.Charge, p, 1f);
            Sfx.PlayAt(Sfx.Tell, p, 0.8f);
        }

        public override bool Tracks(int move)
        {
            if (move != MoveRoll) return move == MoveTail;
            // It aims while it rocks and commits for the last third.
            if (Owner.TellShare < 0.65f && Owner.Target != null && Owner.Target.Transform != null)
            {
                Vector3 to = Owner.Target.Transform.position - Owner.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.1f) Owner.AimDirection = to.normalized;
            }
            return false;
        }

        public override void Strike(int move)
        {
            hit.Clear();
            Vector3 p = Owner.transform.position;
            switch (move)
            {
                case MoveRoll:
                    Mode = Rolling;
                    rollDir = Owner.AimDirection;
                    speed = StartSpeed;
                    break;
                case MoveTail:
                    Cast(CastSwipe, p);
                    Sfx.PlayAt(Sfx.Swing, p, 1f);
                    Owner.RulesBlast(p, Owner.BodyRadius + SwipeReach, Owner.Data.attackDamage * 0.65f, 7f, 2.5f, 0.4f, 1.8f);
                    break;
                case MoveBarge:
                    Sfx.PlayAt(Sfx.HeavyStep, p, 1f);
                    break;
            }
        }

        public override bool Attacking(int move, float time, float dt)
        {
            if (move == MoveRoll) return Roll(time, dt);
            if (move != MoveBarge) return time < 0.25f;

            if (Slopes.Move(Owner, Owner.AimDirection, BargeSpeed, dt) || time > BargeSeconds) return false;
            foreach (ICreatureTarget t in Targets.All.ToArray())
                if (Slopes.Touches(Owner, t, Owner.BodyRadius + 0.5f, 1.8f))
                {
                    Owner.RulesHit(t, Owner.Data.attackDamage * 0.75f, Owner.AimDirection * 6f + Vector3.up * 2.5f, 0.5f);
                    return false;
                }
            return true;
        }

        private bool Roll(float time, float dt)
        {
            Vector3 p = Owner.transform.position;
            ICreatureTarget who = Owner.Target;
            if (who != null && who.Transform != null)
            {
                Vector3 to = who.Transform.position - p;
                to.y = 0f;
                if (to.magnitude > 3f && Vector3.Dot(to.normalized, rollDir) > 0.6f)
                    rollDir = Vector3.RotateTowards(rollDir, to.normalized, SteerDegrees * Mathf.Deg2Rad * dt, 0f);
            }
            speed = Mathf.Clamp(speed + (Slopes.Fall(p, rollDir) * SlopePull - FlatDrag) * dt, 0f, TopSpeed);
            Owner.RulesFace(rollDir, 720f);

            float r = Shell.Radius;
            if (Slopes.Blocked(Owner, rollDir, r * 0.45f + speed * dt, r * 0.65f, r, out Vector3 point)) return Crash(point);
            Buggy buggy = Buggy.Instance;
            if (buggy != null && Senses.Flat(buggy.transform.position - p) < r + 1.5f && Vector3.Dot(buggy.transform.position - p, rollDir) > 0f)
            {
                if (speed > CrashSpeed) buggy.Damage(BuggyDent);
                return Crash(Vector3.Lerp(p, buggy.transform.position, 0.5f) + Vector3.up * r);
            }
            if (Slopes.Move(Owner, rollDir, speed, dt)) return Crash(p + rollDir * r + Vector3.up * r);

            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (hit.Contains(t) || !Slopes.Touches(Owner, t, r + 0.55f, r * 2f)) continue;
                hit.Add(t);
                Owner.RulesHit(t, Owner.Data.attackDamage, Slopes.Aside(p, rollDir, t) * RollPush + Vector3.up * RollLift, 0.8f);
                Sfx.PlayAt(Sfx.KickHit, p, 1f);
            }
            return speed > 1.6f && time < 7f;
        }

        /// <summary>It ran into something: over on its back, or (too slow for that) it just stops.</summary>
        private bool Crash(Vector3 point)
        {
            if (speed < CrashSpeed) return false;
            Cast(CastCrash, point);
            Mode = OnBack;
            Owner.RulesStagger(BackSeconds);
            return true;
        }

        public override float RecoverSeconds(int move) => move == MoveRoll ? 1.4f : move == MoveTail ? 0.7f : 1.1f;

        public override float DamageFactor(HitInfo hit, HitZone zone) =>
            Mode == Rolling || Mode == Curl && ModeTime > 0.25f ? 0f : 1f;
    }

    /// <summary>In quiet hours a Shellback climbs to a high place, looks down from it for a while, then grazes its way somewhere else.</summary>
    public class HighGround : BrainModule
    {
        private const float ClimbPace = 0.55f;

        private Vector3 spot;
        private float next, leaveAt;
        private bool arrived;

        public override void OnAttach() => next = Time.time + Random.Range(0.5f, 6f);

        /// <summary>It looks down: what is below it, it sees well; what is above it, hardly at all.</summary>
        public override float SenseGain(Track track, SenseReading reading)
        {
            if (track.Who == null || track.Who.Transform == null) return 1f;
            float above = Creature.transform.position.y - track.Who.Transform.position.y;
            return above > MinAbove ? 1.5f : above < -MinAbove ? 0.4f : 0.8f;
        }

        private const float MinAbove = 1.5f;

        public override void Tick(float dt)
        {
            if (Brain.Driver == this)
            {
                if (Creature.Called) Interrupt();
                return;
            }
            if (Time.time < next || Brain.Driver != null || Creature.Called || Creature.BrainWantsFight || !Creature.BrainInCalmState
                || Brain.Awareness.Stage != AwareStage.Unaware) return;
            next = Time.time + Random.Range(6f, 10f);
            if (!Slopes.Perch(Creature.HomePoint, 0f, Mathf.Max(30f, Creature.HomeRadius), null, out spot) || !Brain.Take(this)) return;
            arrived = false;
            leaveAt = Time.time + 40f;
        }

        public override bool Drive(float speed, bool playerOk)
        {
            if (Time.time > leaveAt)
            {
                Interrupt();
                return false;
            }
            if (!arrived && Creature.EcoDistance(spot) > 1.5f)
            {
                Creature.EcoMove(spot, speed * ClimbPace);
                return true;
            }
            if (!arrived)
            {
                arrived = true;
                leaveAt = Time.time + Random.Range(16f, 34f);
            }
            Creature.EcoStand(false);
            Creature.RulesFace(Slopes.Downhill(Creature.transform.position), 60f);
            return true;
        }

        public override void OnStage(AwareStage from, AwareStage to)
        {
            if (to != AwareStage.Unaware) Interrupt();
        }

        public override void Interrupt()
        {
            if (Brain.Driver != this) return;
            next = Time.time + Random.Range(8f, 18f);
            Brain.Release(this);
        }
    }
}
