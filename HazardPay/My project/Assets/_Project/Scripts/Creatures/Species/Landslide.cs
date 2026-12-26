using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Vehicles;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Landslide, boss of The Ribs: a Shellback as wide as the canyon. It rolls at whatever is loud. Make it roll into the
    /// arch legs and columns: each crash breaks a plate off its shell and leaves it on its side with its belly open.
    /// </summary>
    public class Landslide : SpeciesKit
    {
        private const float NominalHeight = 1.6f; // the Shellback's: the same body, three times the size
        /// <summary>More than any weapon does: only a crash breaks a plate.</summary>
        private const float PlateHealth = 99999f;

        public override string Name => "Landslide";
        public override int Region => 3;
        public override bool Boss => true;
        public override float MassKg => 1100f;
        public override float BodyDamage => 0.12f;

        public override string[] OrganNames => new[] { "Gravel Stomach", "Thunder Lung", "Boulder Gland", "Rolling Marrow", "Quake Pearl", "Heart of the Landslide" };
        // Two cuts: one along each edge of the belly.
        public override CutPattern Cut => Organs.Pattern(0.7f, 1f, Organs.Line(-1f, 0.16f, -0.5f, 0.24f, -0.1f, 0.18f), Organs.Line(0.1f, -0.18f, 0.5f, -0.24f, 1f, -0.14f));
        public override string FieldNote => "It rolls at whatever is loud. Make noise in front of an arch leg, then step aside. Every crash breaks its shell.";

        public override string SummonLine => "The ground is shaking. Something heavy is rolling this way.";
        public override string EnrageLine => "The Landslide is furious! It rolls twice now, and rocks are coming loose.";
        public override string LeaveLine => "The Landslide is digging in! It'll be gone at 02:30.";
        public override string LeaveSound => "[stone grinding on stone]";

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(1600f, 30f, 3.6f, new Vector3(4.35f, 4.64f, 7.2f), new Color(0.32f, 0.23f, 0.38f), 400);
            c.attackRange = 4f;
            c.attackCooldown = 1.7f;
            c.tellDuration = 1.4f;
            c.staggerDamage = 420f;
            c.silhouette = "A Shellback as wide as the canyon. Rolled up: a ball of plates as tall as a house.";
            c.dayBehaviour = "Sleeps under the canyon floor.";
            c.nightBehaviour = "Comes when a full lure calls it, and leaves before the night is over.";
            c.attackTell = "It curls up and rocks, and the whole canyon hums. Then it rolls at the last loud thing it heard.";
            return c;
        }

        /// <summary>It comes rolling from somewhere down the canyon: flat floor, far enough that you hear it first.</summary>
        public override bool SummonSpot(ICreatureTarget who, out Vector3 at)
        {
            at = default;
            if (who == null || who.Transform == null) return false;
            Vector3 from = who.Transform.position;
            Core.Region region = Regions.Get(Region);
            for (int i = 0; i < 40; i++)
            {
                float a = Random.value * Mathf.PI * 2f, d = Random.Range(38f, 62f);
                var p = new Vector3(from.x + Mathf.Cos(a) * d, 0f, from.z + Mathf.Sin(a) * d);
                if (new Vector2(p.x - region.Centre.x, p.z - region.Centre.y).magnitude > region.CrestRadius - 25f) continue;
                if (i < 24 && Vector3.Dot((p - from).normalized, who.ViewForward) > 0.4f) continue; // behind your back, if there is room
                bool flat = true;
                for (int s = 0; s < 8 && flat; s++)
                    flat = Mathf.Abs(Land.Height(p.x + Mathf.Cos(s * 0.785f) * 5f, p.z + Mathf.Sin(s * 0.785f) * 5f)) < 0.5f;
                foreach (WorldBuilder.RibPillar pillar in WorldBuilder.RibPillars)
                    if (Senses.Flat(pillar.Foot - p) < pillar.Radius + 5f) { flat = false; break; }
                if (!flat || !NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
                at = hit.position;
                return true;
            }
            return false;
        }

        public override void Colours(ref CreatureLook look)
        {
            look.Main = new Color(0.36f, 0.25f, 0.42f);
            look.Dark = new Color(0.24f, 0.17f, 0.31f);
            look.Second = new Color(0.66f, 0.85f, 0.72f);
            look.Limb = new Color(0.78f, 0.66f, 0.48f);
            look.Eye = new Color(1f, 0.6f, 0.2f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / NominalHeight;
            var shell = new RollingShell(model, body, k, look, true);
            Weak(model, new Vector3(0f, -0.3f, 0f) * k, 0.75f * k, new Color(0.75f, 1f, 0.8f));
            // One hidden mark per plate: they carry which plates are gone to the crew and into the save.
            for (int i = 0; i < RollingShell.Plates; i++)
                Weak(model, new Vector3(0f, 0f, (2 - i) * 0.2f) * k, 0.05f * k, look.Dark, false, PlateHealth);
            root.gameObject.AddComponent<LandslideRules>().Shell = shell;
        }
    }

    public class LandslideRules : SpeciesRules
    {
        // What Mode means.
        private const int Walk = 0, Curl = 1, Rolling = 2, DownLeft = 3, DownRight = 4;
        private const int MoveRoll = 0, MoveStomp = 1, MoveSweep = 2, MoveShake = 3;
        private const int CastCrash = 0, CastThud = 1, CastStomp = 2, CastStompWarning = 3, CastSweep = 4, CastRock = 5;

        private const float StartSpeed = 5f, Push = 9f, TopSpeed = 14.5f, TopSpeedEnraged = 17f, SteerDegrees = 9f, RollSeconds = 4.2f;
        private const float CrashSpeed = 6.5f, DownSeconds = 6f, CrashShare = 0.04f, BuggyDent = 0.25f;
        private const float RollNear = 8f, RollGap = 3f, HeardFor = 7f, LoudEnough = 12f, Guess = 5f;
        private const float StompAhead = 2.6f, StompRadius = 4.4f, SweepReach = 2.8f, SweepBlind = 50f;
        private const float KnockAside = 10f, KnockUp = 4.5f;
        private const float RockRadius = 1.9f, RockDamage = 0.6f, ShakeGapMin = 13f, ShakeGapMax = 19f;
        /// <summary>What a body shot does with 0 to 5 plates gone, and which plate goes first.</summary>
        private static readonly float[] bodyDamage = { 0.12f, 0.25f, 0.4f, 0.55f, 0.75f, 1f };
        private static readonly int[] breakOrder = { 2, 1, 3, 0, 4 };

        internal RollingShell Shell;

        private readonly List<ICreatureTarget> hit = new List<ICreatureTarget>();
        private readonly List<(Vector3 at, float when)> rocks = new List<(Vector3, float)>();
        private Vector3 rollDir, heard;
        private float builtAt, speed, dust, rumble, stepped, swipe, slam, heardAt = -99f, nextShake, nextRoll;
        private bool buggyHit, secondRoll;

        private bool Down => Mode == DownLeft || Mode == DownRight;

        // ---------- every machine ----------

        public override void OnBuilt()
        {
            builtAt = Time.time;
            Shell.Attach(Owner);
            if (IsHost) Noise.Made += OnNoise;
        }

        private void OnDisable() => Noise.Made -= OnNoise;

        public int PlatesGone
        {
            get
            {
                int n = 0;
                for (int i = 1; i < WeakPoints.Count; i++) if (WeakPoints[i] == null || WeakPoints[i].Destroyed) n++;
                return n;
            }
        }

        public override RigPose? Rig => Mode != Walk ? RigPose.Idle : (RigPose?)null;

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            float k = Shell.Scale;
            if (Mode == Curl || Mode == Rolling)
            {
                pitch = roll = 0f;
                return;
            }
            if (Down)
            {
                pitch = 0f;
                roll = Shell.Side * (97f + Mathf.Sin(ModeTime * 5f) * 5f);
                return;
            }
            if (!Owner.WindingUp && slam <= 0f) return;
            if (Owner.Move == MoveStomp || Owner.Move == MoveShake) // up on its hind legs, then down
            {
                float up = Owner.WindingUp ? Mathf.SmoothStep(0f, 1f, Owner.TellShare * 1.4f) : 0f;
                pitch = -24f * up;
                offset.y = 0.16f * k * up;
            }
        }

        public override void Look(float dt)
        {
            ShowPlates();
            bool ball = Mode == Curl || Mode == Rolling;
            if (Down) Shell.Side = Mode == DownRight ? 1f : -1f;
            Shell.Rock = Mode == Curl ? Mathf.Sin(ModeTime * 7f) * Mathf.Lerp(4f, 24f, ModeTime / 1.4f) : Mathf.MoveTowards(Shell.Rock, 0f, 90f * dt);
            Shell.Step(dt, ball ? RollingShell.Form.Ball : Down ? RollingShell.Form.OnSide : RollingShell.Form.Walking);

            WeakPoints[0].SetExposed(Down);
            for (int i = 1; i < WeakPoints.Count; i++) WeakPoints[i].SetExposed(false);

            CreatureRig rig = Owner.GetComponent<CreatureRig>();
            rig.Fold = ball ? 1f : 0f;
            for (int i = 0; i < rig.Legs.Count; i++)
            {
                CreatureRig.Leg leg = rig.Legs[i];
                float s = Mathf.Sign(leg.RestLocal.x), f = Mathf.Sign(leg.RestLocal.z), kick = Mathf.Sin(ModeTime * 8f + i * 1.9f) * 0.13f;
                leg.Hold = Down ? new Vector3(Shell.Side * 0.86f, 0.8f + s * Shell.Side * 0.46f + kick, f * 0.66f + kick) * Shell.Scale : (Vector3?)null;
            }

            swipe = Mathf.MoveTowards(swipe, 0f, dt / 0.6f);
            slam = Mathf.MoveTowards(slam, 0f, dt / 0.3f);
            bool raising = Owner.WindingUp && Owner.Move == MoveSweep;
            float wag = raising ? 60f * Owner.TellShare + Mathf.Sin(Owner.StateTime * 20f) * 5f : Mathf.Sin(Time.time) * 8f;
            Shell.Tail.localRotation = Quaternion.Euler(raising ? 14f : 0f, wag - Mathf.Sin(swipe * Mathf.PI) * 130f, 0f);

            GroundEffects(dt, ball);
        }

        /// <summary>The plates that are gone, on every machine (one that joins late, or a wounded one that comes back, just lacks them).</summary>
        private void ShowPlates()
        {
            for (int i = 1; i < WeakPoints.Count; i++)
                if (WeakPoints[i].Destroyed && !Shell.Lost(i - 1)) Shell.Lose(i - 1, Time.time - builtAt > 1.5f);
            Owner.BodyDamage = bodyDamage[Mathf.Clamp(PlatesGone, 0, bodyDamage.Length - 1)];
        }

        /// <summary>You feel it before you see it.</summary>
        private void GroundEffects(float dt, bool ball)
        {
            Vector3 p = Owner.transform.position;
            rumble -= dt;
            if (Mode == Rolling)
            {
                dust -= Shell.Moved;
                if (dust <= 0f)
                {
                    dust = 1.6f;
                    Particles.Burst(Puff.Dust, p + Vector3.up * 0.4f, Vector3.up, 7, null, 2.2f);
                    Slopes.Flatten(p, Shell.Radius + 0.5f, Owner.transform.forward);
                }
                if (rumble > 0f) return;
                rumble = 0.22f;
                Sfx.PlayAtLocal(Sfx.HeavyStep, p, 1f);
                Sfx.PlayAtLocal(Sfx.Tremor, p, 0.4f);
                Slopes.Shake(p, 60f, 0.4f);
            }
            else if (Mode == Curl)
            {
                if (rumble > 0f) return;
                rumble = 0.45f;
                Particles.Burst(Puff.Dust, p + Vector3.up * 0.2f, Vector3.up, 5, null, 1.6f);
                Sfx.PlayAtLocal(Sfx.HeavyStep, p, 1f);
                Slopes.Shake(p, 45f, 0.16f);
            }
            else if (Mode == Walk)
            {
                stepped += Shell.Moved;
                if (stepped < 2.4f) return;
                stepped = 0f;
                Particles.Burst(Puff.Dust, p + Vector3.up * 0.2f, Vector3.up, 4, null, 1.4f);
                Sfx.PlayAtLocal(Sfx.HeavyStep, p, 1f);
                Slopes.Shake(p, 28f, 0.14f);
            }
        }

        public override void OnCast(int what, Vector3 at)
        {
            switch (what)
            {
                case CastCrash:
                    Particles.Burst(Puff.Dust, at, Vector3.up, 26, null, 3f);
                    Particles.Burst(Puff.Sparks, at, -Owner.transform.forward, 24, new Color(1f, 0.65f, 0.25f), 1.5f);
                    Sfx.PlayAtLocal(Sfx.KickHit, at, 1f);
                    Sfx.PlayAtLocal(Sfx.Crack, at, 1f);
                    Sfx.PlayAtLocal(Sfx.Roar, at, 1f);
                    Slopes.Shake(at, 45f, 0.9f);
                    break;
                case CastThud:
                    Particles.Burst(Puff.Dust, at, Vector3.up, 16, null, 2.4f);
                    Sfx.PlayAtLocal(Sfx.KickHit, at, 1f);
                    Slopes.Shake(at, 35f, 0.5f);
                    break;
                case CastStompWarning:
                    Destroy(Fx.GroundRing(at, StompRadius, new Color(1f, 0.5f, 0.15f)), 1.15f);
                    break;
                case CastStomp:
                    slam = 1f;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 d = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                        Particles.Burst(Puff.Dust, at + d * StompRadius * 0.7f, d + Vector3.up * 0.4f, 4, null, 2f);
                    }
                    Sfx.PlayAtLocal(Sfx.KickHit, at, 1f);
                    Slopes.Shake(at, 30f, 0.6f);
                    break;
                case CastSweep:
                    swipe = 1f;
                    Sfx.PlayAtLocal(Sfx.Swing, at, 1f);
                    break;
                case CastRock:
                    FallingRock.Drop(at, RockRadius);
                    break;
            }
        }

        public override void OnDied()
        {
            Noise.Made -= OnNoise;
            rocks.Clear();
            // The rest of the shell breaks off: what is left fits up the ramp.
            for (int i = 0; i < RollingShell.Plates; i++) Shell.Lose(i, !Creature.SilentDeaths);
            Shell.Die(0.64f);
            if (!Creature.SilentDeaths) Particles.Burst(Puff.Dust, Owner.transform.position + Vector3.up, Vector3.up, 30, null, 3f);
        }

        // ---------- host ----------

        private void OnNoise(Vector3 at, float radius)
        {
            if (radius < LoudEnough || Owner == null || Owner.IsDead) return;
            if (Senses.Flat(at - Owner.transform.position) > Mathf.Max(radius * 1.6f, 40f)) return;
            heard = at;
            heardAt = Time.time;
        }

        public override void OnEnraged() => nextShake = Time.time + 3f;

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (Down ? !Owner.Staggered : Mode != Walk && Owner.Move != MoveRoll) Mode = Walk;
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Alive && t.Transform != null && t.Sprinting && t.Speed > 1f && Owner.EcoDistance(t.Transform.position) < 40f) OnNoise(t.Transform.position, LoudEnough);
            for (int i = rocks.Count - 1; i >= 0; i--)
            {
                if (Time.time < rocks[i].when) continue;
                Owner.RulesBlast(rocks[i].at, RockRadius, Owner.Data.attackDamage * RockDamage, 4f, 2f, 0.5f);
                rocks.RemoveAt(i);
            }
            return false;
        }

        /// <summary>Where it rolls to: the last loud thing, or (if all is quiet) about where it last felt somebody.</summary>
        private Vector3 RollTarget()
        {
            if (Time.time - heardAt < HeardFor) return heard;
            Vector3 at = Owner.Target.Transform.position;
            Vector2 off = Random.insideUnitCircle * Guess;
            return at + new Vector3(off.x, 0f, off.y);
        }

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            Vector3 me = Owner.transform.position;
            Vector3 to = playerPos - me;
            to.y = 0f;
            if (!ready)
            {
                if (distance > Owner.BodyRadius + 2f) Owner.RulesMove(playerPos);
                else Owner.RulesStand();
                return true;
            }
            if (distance < Owner.BodyRadius + SweepReach)
            {
                bool ahead = Vector3.Angle(Owner.transform.forward, to) < 65f;
                if (ahead) Owner.RulesTell(MoveStomp, 1.1f); else Owner.RulesTell(MoveSweep, 1f);
                return true;
            }
            if (Owner.Enraged && Time.time >= nextShake && distance < 45f)
            {
                nextShake = Time.time + Random.Range(ShakeGapMin, ShakeGapMax);
                Owner.RulesTell(MoveShake, 1.2f);
                return true;
            }
            if (distance > RollNear && Time.time >= nextRoll)
            {
                secondRoll = false;
                Owner.RulesTell(MoveRoll, Random.Range(1.3f, 1.8f));
                return true;
            }
            Owner.RulesMove(playerPos);
            return true;
        }

        public override void TellStarted(int move)
        {
            Vector3 p = Owner.transform.position;
            switch (move)
            {
                case MoveRoll:
                    Mode = Curl;
                    Aim(RollTarget());
                    Sfx.PlayAt(Sfx.Charge, p, 1f);
                    Sfx.PlayAt(Sfx.Tremor, p, 1f);
                    break;
                case MoveStomp:
                    Cast(CastStompWarning, StompSpot);
                    Sfx.PlayAt(Sfx.Roar, p, 0.7f);
                    break;
                case MoveSweep: Sfx.PlayAt(Sfx.Hiss, p, 1f); break;
                case MoveShake: Sfx.PlayAt(Sfx.Roar, p, 1f); break;
            }
        }

        private Vector3 StompSpot
        {
            get
            {
                Vector3 at = Owner.transform.position + Owner.AimDirection * StompAhead;
                at.y = Land.Height(at.x, at.z);
                return at;
            }
        }

        private void Aim(Vector3 at)
        {
            Vector3 to = at - Owner.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1f) Owner.AimDirection = to.normalized;
        }

        public override bool Tracks(int move)
        {
            // A louder noise while it rocks turns it round; for the last third it is committed.
            if (move == MoveRoll && Owner.TellShare < 0.65f && Time.time - heardAt < 0.5f) Aim(heard);
            return false;
        }

        public override void Strike(int move)
        {
            hit.Clear();
            buggyHit = false;
            Vector3 p = Owner.transform.position;
            float damage = Owner.Data.attackDamage;
            switch (move)
            {
                case MoveRoll:
                    Mode = Rolling;
                    rollDir = Owner.AimDirection;
                    speed = StartSpeed;
                    break;
                case MoveStomp:
                    Vector3 at = StompSpot;
                    Cast(CastStomp, at);
                    Owner.RulesBlast(at, StompRadius, damage, 8f, 4f, 0.7f);
                    break;
                case MoveSweep:
                    Cast(CastSweep, p);
                    foreach (ICreatureTarget t in Targets.All.ToArray())
                    {
                        if (!Slopes.Touches(Owner, t, Owner.BodyRadius + SweepReach, 2.2f)) continue;
                        Vector3 out_ = t.Transform.position - p;
                        out_.y = 0f;
                        if (Vector3.Angle(Owner.transform.forward, out_) < SweepBlind) continue; // the tail doesn't reach round to its face
                        Owner.RulesHit(t, damage * 0.8f, out_.normalized * 9f + Vector3.up * 3.5f, 0.6f);
                    }
                    break;
                case MoveShake:
                    Cast(CastStomp, p);
                    DropRocks(p, 6);
                    break;
            }
        }

        public override bool Attacking(int move, float time, float dt) => move == MoveRoll ? Roll(time, dt) : time < 0.35f;

        private bool Roll(float time, float dt)
        {
            Vector3 p = Owner.transform.position;
            float r = Shell.Radius;
            if (Time.time - heardAt < 1f) // it leans towards a noise ahead of it, no more
            {
                Vector3 to = heard - p;
                to.y = 0f;
                if (to.magnitude > 6f && Vector3.Dot(to.normalized, rollDir) > 0.5f)
                    rollDir = Vector3.RotateTowards(rollDir, to.normalized, SteerDegrees * Mathf.Deg2Rad * dt, 0f);
            }
            speed = Mathf.Min(speed + (Push + Slopes.Fall(p, rollDir) * 14f) * dt, Owner.Enraged ? TopSpeedEnraged : TopSpeed);
            Owner.RulesFace(rollDir, 720f);

            foreach (WorldBuilder.RibPillar pillar in WorldBuilder.RibPillars)
            {
                Vector3 to = pillar.Foot - p;
                to.y = 0f;
                if (to.magnitude > r + pillar.Radius + 0.2f + speed * dt || Vector3.Dot(to.normalized, rollDir) < 0.35f) continue;
                return Crash(p + to.normalized * r + Vector3.up * r * 0.8f, pillar.Arch);
            }
            if (speed < 0.5f || Slopes.Blocked(Owner, rollDir, r * 0.45f + speed * dt, r * 0.65f, r, out Vector3 point) || Slopes.Move(Owner, rollDir, speed, dt))
            {
                Cast(CastThud, p + rollDir * r + Vector3.up * r * 0.6f); // a canyon wall stops it, but it doesn't break its shell
                return Again();
            }

            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (hit.Contains(t) || !Slopes.Touches(Owner, t, r + 0.7f, r * 2f)) continue;
                hit.Add(t);
                Owner.RulesHit(t, Owner.Data.attackDamage * 1.1f, Slopes.Aside(p, rollDir, t) * KnockAside + Vector3.up * KnockUp, 1f);
                Sfx.PlayAt(Sfx.KickHit, p, 1f);
            }
            RollOverBuggy(p, r);
            return time < RollSeconds || Again();
        }

        private void RollOverBuggy(Vector3 p, float r)
        {
            Buggy buggy = Buggy.Instance;
            if (buggy == null || buggyHit || Senses.Flat(buggy.transform.position - p) > r + 1.6f) return;
            buggyHit = true;
            buggy.Damage(BuggyDent);
            Vector3 right = Vector3.Cross(Vector3.up, rollDir);
            Vector3 aside = Vector3.Dot(buggy.transform.position - p, right) >= 0f ? right : -right;
            if (buggy.HasAuthority && buggy.Body != null && !buggy.Body.isKinematic) buggy.Body.AddForce(aside * 7f + Vector3.up * 1.5f, ForceMode.VelocityChange);
            Cast(CastThud, buggy.transform.position + Vector3.up);
        }

        /// <summary>The roll is over without a crash. Furious, it curls up again at once. False: it stops.</summary>
        private bool Again()
        {
            if (!Owner.Enraged || secondRoll || Owner.Target == null || !Owner.Target.Alive || Owner.Target.Transform == null) return false;
            secondRoll = true;
            Mode = Walk;
            Owner.RulesTell(MoveRoll, 0.9f);
            return true;
        }

        private bool Crash(Vector3 point, bool arch)
        {
            if (speed < CrashSpeed) return false;
            foreach (int i in breakOrder)
            {
                WeakPoint plate = WeakPoints[1 + i];
                if (plate.Destroyed) continue;
                plate.Damage(float.MaxValue);
                break;
            }
            Cast(CastCrash, point);
            Owner.EcoBitten(Owner, Mathf.Clamp(Owner.MaximumHealth * CrashShare, 0f, Owner.Health - 1f)); // the last blow is the crew's
            if (arch && Owner.Enraged) DropRocks(Owner.transform.position, 4);

            // It falls over with its belly to whoever it was after.
            float side = Owner.Target != null && Owner.Target.Transform != null
                ? Vector3.Dot(Owner.Target.Transform.position - Owner.transform.position, Owner.transform.right) : 1f;
            Mode = side >= 0f ? DownRight : DownLeft;
            nextRoll = Time.time + DownSeconds + RollGap;
            Owner.RulesStagger(DownSeconds);
            return true;
        }

        /// <summary>Loose rock from the arches: one near everybody, the rest here and there. The ring on the ground comes first.</summary>
        private void DropRocks(Vector3 around, int count)
        {
            var at = new List<Vector3>();
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null || at.Count >= 4 || GameManager.Instance.Ship.Contains(t.Transform.position)) continue;
                if (Senses.Flat(t.Transform.position - around) > 50f) continue;
                Vector2 o = Random.insideUnitCircle * 1.5f;
                at.Add(t.Transform.position + new Vector3(o.x, 0f, o.y));
            }
            for (int tries = 0; at.Count < count && tries < 30; tries++)
            {
                Vector2 o = Random.insideUnitCircle * 20f;
                Vector3 p = around + new Vector3(o.x, 0f, o.y);
                if (at.TrueForAll(q => Senses.Flat(q - p) > RockRadius * 2.4f)) at.Add(p); // always room to step between them
            }
            foreach (Vector3 p in at)
            {
                var spot = new Vector3(p.x, Land.Height(p.x, p.z), p.z);
                rocks.Add((spot, Time.time + FallingRock.Seconds));
                Cast(CastRock, spot);
            }
        }

        public override float RecoverSeconds(int move)
        {
            if (move != MoveRoll) return 0.9f;
            nextRoll = Time.time + RollGap;
            return 1.8f;
        }

        public override float DamageFactor(HitInfo hit, HitZone zone)
        {
            if (Mode == Rolling || Mode == Curl && ModeTime > 0.3f) return 0f;
            float broken = PlatesGone / (float)RollingShell.Plates;
            // The belly opens further with every plate, and the gaps in the armour let more through.
            return zone == HitZone.Weak ? Mathf.Lerp(0.35f, 0.7f, broken) : zone == HitZone.Armor ? Mathf.Lerp(0.5f, 3f, broken) : 1f;
        }
    }

    /// <summary>A rock on its way down: a ring marks the spot, then it lands there and breaks. Drawn only; the host does the hurting.</summary>
    public class FallingRock : MonoBehaviour
    {
        public const float Seconds = 1.5f;
        private const float FallSeconds = 0.55f, From = 17f;

        private GameObject ring;
        private Transform rock;
        private Material material;
        private float landsAt;

        public static void Drop(Vector3 at, float radius)
        {
            var go = new GameObject("FallingRock");
            go.transform.position = at;
            var f = go.AddComponent<FallingRock>();
            f.landsAt = Time.time + Seconds;
            f.ring = Fx.GroundRing(at, radius, new Color(1f, 0.5f, 0.15f));
            f.ring.transform.SetParent(go.transform, true);
            f.material = WorldPalette.Instance.Get(new Color(0.90f, 0.62f, 0.52f), Surface.Rock);
            f.rock = new GameObject("Rock").transform;
            f.rock.SetParent(go.transform, false);
            f.rock.localPosition = Vector3.up * From;
            f.rock.localScale = Vector3.one * radius * 0.95f;
            f.rock.rotation = Random.rotation;
            f.rock.gameObject.AddComponent<MeshFilter>().sharedMesh = LowPoly.Rock(Random.Range(0, 5));
            f.rock.gameObject.AddComponent<MeshRenderer>().sharedMaterial = f.material;
            Particles.Burst(Puff.Dust, at + Vector3.up * From, Vector3.down, 5);
        }

        private void Update()
        {
            float left = Mathf.Clamp01((landsAt - Time.time) / FallSeconds);
            rock.localPosition = Vector3.up * From * (1f - (1f - left) * (1f - left));
            rock.Rotate(140f * Time.deltaTime, 60f * Time.deltaTime, 0f, Space.World);
            if (Time.time < landsAt) return;
            Vector3 at = transform.position;
            for (int i = 0; i < 4; i++)
                ShellDebris.Throw(LowPoly.Rock(i), material, at + Vector3.up * 0.5f, Vector3.one * Random.Range(0.3f, 0.6f),
                    Quaternion.Euler(0f, i * 90f + Random.Range(-30f, 30f), 0f) * Vector3.forward * 3f + Vector3.up * 4f, 3f);
            Particles.Burst(Puff.Dust, at, Vector3.up, 12, null, 2f);
            Sfx.PlayAtLocal(Sfx.KickHit, at, 1f);
            Slopes.Shake(at, 14f, 0.35f);
            Destroy(gameObject);
        }
    }
}
