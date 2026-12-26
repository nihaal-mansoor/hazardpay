using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// How the Old Island fights. On its feet the edge of the island is out of reach. A slam that hits nobody tires it: it lies down
    /// and you can walk up. With somebody on its back it soon shakes, then dives and comes up under a glowing ring. Every root that
    /// is cut opens its shell a little and makes it stagger, then it dives in a hurry; with all four gone it can only buck.
    /// </summary>
    public class OldIslandRules : SpeciesRules
    {
        /// <summary>What a body shot does with every root in place (all cut: full damage).</summary>
        public const float ClosedDamage = 0.5f;

        private const int Slam = 0, Sweep = 1, Spit = 2;

        private const float SlamRadius = 5.6f, SlamTell = 1.3f, SlamDamage = 28f, WaveRadius = 9f, WaveDelay = 0.65f, WaveDamage = 16f;
        private const float WaveHeight = 0.45f; // feet higher than this are over it
        private const float SweepReach = 5.8f, SweepAngle = 85f, SweepTell = 0.95f, SweepDamage = 22f;
        private const float SpitTell = 0.85f, SpitDamage = 15f, SpitRadius = 2.3f, SpitFrom = 7f, SpitTo = 26f;
        private const float RestSeconds = 5.5f, AngryRest = 4f, RootStagger = 1.7f, RootDamage = 0.6f;
        private const float Pace = 1f, AngryPace = 1.35f, BuckDamage = 6f;
        /// <summary>Seconds with somebody on its back before it shakes them.</summary>
        private const float Patience = 5f, AngryPatience = 3.8f;
        private const float WakeSeconds = 1.8f, ShakeSeconds = 1.6f, UnderSeconds = 1.7f;
        private const float DeepLift = -4.7f, DunkLift = -2.6f, SinkSpeed = 0.85f, HurtSinkSpeed = 1.5f, PlungeSpeed = 3.5f, SurfaceSpeed = 5.5f;
        private const float DunkDamage = 8f, SurfaceRadius = 4.2f, SurfaceDamage = 18f;
        private const float FarAway = 28f, FarSeconds = 5f;

        /// <summary>What it is doing; <see cref="SpeciesRules.Mode"/> also carries which islet it was (times ten, plus one).</summary>
        private enum Act { Stand, Rest, Shake, Sink, Under, Surface, Wake }

        private const int CastMud = 1, CastWave = 2, CastThud = 3;

        // Set by the kit when the body is built.
        internal readonly List<Transform> Flowers = new List<Transform>();
        internal Transform Island, Stretch, Skull;
        internal float Scale = 1f;

        private static readonly Color Warning = new Color(1f, 0.62f, 0.28f), MudTint = new Color(0.42f, 0.33f, 0.38f, 0.8f);

        private MeshCollider ground;
        private Quaternion[] flowerRest;
        private Quaternion tilt = Quaternion.identity;
        private GameObject ring;
        private int ringFor = -1;
        private float bubbleAt;

        // Host
        private float rideTime, farTime, restUntil, waveAt = -1f;
        private Vector3 waveFrom;
        private bool dunked, surfaced, toldDive, stung;
        private int lastMove = -1, repeats;
        private float sweepSide = 1f;
        private readonly List<(float at, Vector3 where)> flying = new List<(float, Vector3)>();

        private Act Now => (Act)(Mode % 10);
        private void Go(Act a) => Mode = Mode / 10 * 10 + (int)a;
        private static GameManager GM => GameManager.Instance;

        private int RootsLeft
        {
            get
            {
                int n = 0;
                foreach (WeakPoint w in WeakPoints) if (w != null && !w.Destroyed) n++;
                return n;
            }
        }

        // ---------- every machine ----------

        public override void OnBuilt()
        {
            // The box and the capsule every creature gets are as wide as the island: they would hide the roots and stop you at a wall
            // of air. Shots and boots meet the island itself instead.
            var box = GetComponent<BoxCollider>();
            box.size = new Vector3(2f, 1.2f, 3.2f) * Scale;
            box.center = new Vector3(0f, 1.05f * Scale, 0f);
            if (Owner.Solid is CapsuleCollider core)
            {
                core.radius = 0.55f * Scale;
                core.height = 3f * Scale;
                core.center = new Vector3(0f, 1.05f * Scale, 0f);
            }
            if (Owner.Agent != null) Owner.Agent.radius = 2.4f * Scale;
            ground = OldIslandShape.AddCollider(Island);

            flowerRest = new Quaternion[Flowers.Count];
            for (int i = 0; i < Flowers.Count; i++) flowerRest[i] = Flowers[i].localRotation;

            if (!IsHost) return;
            int islet = Bloomfen.NearestIslet(transform.position, 5f);
            if (islet >= 0) transform.rotation = Bloomfen.Islets[islet].transform.rotation;
            Owner.Lift = OldIslandShape.LieLift * Scale;
            Mode = (islet + 1) * 10 + (int)Act.Wake;
            Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
        }

        public override void OnMode(int from, int to)
        {
            // Its islet is gone from the scenery on every machine, also for somebody who joins later.
            int islet = to / 10 - 1;
            if (islet != from / 10 - 1 && islet >= 0 && islet < Bloomfen.Islets.Count && Bloomfen.Islets[islet] != null) Bloomfen.Islets[islet].Hide();
            if ((Act)(to % 10) == Act.Shake) Subtitles.Say("[the island rumbles]", 2f, transform.position);
        }

        public override bool Immune => Now == Act.Under || (Now == Act.Sink || Now == Act.Surface) && Owner.Lift < DunkLift * Scale - 0.4f;

        public override RigPose? Rig => Now == Act.Rest || Now == Act.Sink || Now == Act.Under || Now == Act.Wake ? RigPose.Hidden : (RigPose?)null;

        public override void Look(float dt)
        {
            int left = RootsLeft;
            Owner.BodyDamage = Mathf.Lerp(1f, ClosedDamage, left / (float)OldIslandShape.Flowers);

            // Its own tilt instead of the usual one: people stand on it, so it rocks slowly and never jerks.
            float t = Time.time, pitch = 0f, roll = 0f;
            if (Now == Act.Shake || Now == Act.Wake) { roll = Mathf.Sin(t * 13f) * 4.5f; pitch = Mathf.Sin(t * 9f) * 2.5f; }
            else if (Now == Act.Sink) roll = Mathf.Sin(t * 6f) * 2f;
            else if (Owner.Staggered) roll = Mathf.Sin(t * 5f) * 3f;
            else if (Owner.WindingUp && Owner.Move == Slam) pitch = -10f * Owner.TellShare;
            else if (Owner.WindingUp && Owner.Move == Spit) pitch = -5f * Owner.TellShare;
            tilt = Quaternion.Slerp(tilt, Quaternion.Euler(pitch, 0f, roll), 1f - Mathf.Exp(-10f * dt));
            Owner.BodyPivot.localRotation = tilt;

            for (int i = 0; i < Flowers.Count && i < WeakPoints.Count; i++)
            {
                if (Flowers[i] == null) continue;
                bool cut = WeakPoints[i] == null || WeakPoints[i].Destroyed;
                Quaternion to = cut ? flowerRest[i] * Quaternion.Euler(72f, 0f, 0f) : flowerRest[i] * Quaternion.Euler(Mathf.Sin(t * 1.1f + i) * 4f, 0f, 0f);
                Flowers[i].localRotation = Quaternion.RotateTowards(Flowers[i].localRotation, to, (cut ? 90f : 30f) * dt);
            }

            // Cheeks puffed: the neck pulls back before it spits.
            float pull = Owner.WindingUp && Owner.Move == Spit ? Owner.TellShare : 0f;
            Skull.localScale = Vector3.MoveTowards(Skull.localScale, Vector3.one * (1f + 0.3f * pull), 2f * dt);

            SweepLook();
            Rings();
            Bubbles();
        }

        /// <summary>The front flipper on the side it hits with goes up and back, then across. (Mode has no room for the side: it shows in Point.)</summary>
        private void SweepLook()
        {
            bool tell = Owner.WindingUp && Owner.Move == Sweep, hit = Owner.Striking && Owner.Move == Sweep;
            float side = Mathf.Sign(Point.x);
            foreach (CreatureRig.Leg leg in Owner.Rig.Legs)
            {
                bool front = leg.RestLocal.z > 0f && Mathf.Sign(leg.RestLocal.x) == side;
                if (!front || !tell && !hit) { leg.Hold = null; continue; }
                float swing = hit ? Mathf.Clamp01(Owner.StateTime / 0.3f) : 0f;
                Vector3 back = new Vector3(side * 3.7f, 1.7f, 0.9f), across = new Vector3(-side * 0.6f, 0.5f, 4.1f);
                leg.Hold = Vector3.Lerp(back, across, swing) * Scale;
            }
        }

        private void Rings()
        {
            int want = Owner.WindingUp && Owner.Move == Slam ? 1 : Owner.WindingUp && Owner.Move == Sweep ? 2 : Now == Act.Under || Now == Act.Surface && Owner.Lift < DunkLift ? 3 : -1;
            if (want == ringFor) return;
            ringFor = want;
            DropRing();
            if (want == 1) ring = Fx.GroundRing(Flat(transform.position), SlamRadius * Scale, Warning);
            if (want == 3) ring = Fx.GroundRing(Flat(Point), SurfaceRadius * Scale, Warning);
        }

        private void DropRing()
        {
            if (ring != null) Destroy(ring);
            ring = null;
        }

        private void Bubbles()
        {
            bool under = Now == Act.Under;
            if (!under && Now != Act.Sink && Now != Act.Shake && Now != Act.Wake && Now != Act.Surface || Time.time < bubbleAt) return;
            bubbleAt = Time.time + 0.12f;
            Vector2 edge = Random.insideUnitCircle.normalized * (under ? Random.Range(0f, SurfaceRadius) : OldIslandShape.Radius) * Scale;
            Vector3 at = Flat(under ? Point : transform.position) + new Vector3(edge.x, 0.1f, edge.y);
            Particles.Burst(Puff.Dust, at, Vector3.up, 3, MudTint, 1.6f);
        }

        public override void OnCast(int what, Vector3 at)
        {
            if (what == CastMud) MudBall.Throw(Skull.position + transform.forward * Scale, at, SpitRadius);
            else if (what == CastWave) GroundWave.Run(Flat(at), SlamRadius * Scale * 0.6f, WaveRadius * Scale, WaveDelay, Warning);
            else if (what == CastThud)
                for (int i = 0; i < 12; i++)
                {
                    Vector3 out_ = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                    Particles.Burst(Puff.Dust, Flat(at) + out_ * 3.4f * Scale + Vector3.up * 0.2f, out_ + Vector3.up, 5, MudTint, 3f);
                }
        }

        private static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);

        public override void OnDied()
        {
            DropRing();
            foreach (CreatureRig.Leg leg in Owner.Rig.Legs) // the long flippers go under with the island: what is left fits up the ramp
            {
                foreach (Transform part in new[] { leg.Upper, leg.Lower, leg.Foot })
                    if (part != null) DestroyImmediate(part.gameObject);
            }
            Owner.Rig.Legs.Clear();
            if (Island != null)
            {
                if (ground != null) DestroyImmediate(ground.gameObject);
                Island.SetParent(null, true);
                Island.gameObject.AddComponent<SinkingIsland>();
                Island = null;
            }
            // The neck pulls in.
            Owner.Rig.Head.localPosition += Vector3.back * 0.75f * Scale;
            Stretch.localScale = new Vector3(1f, 1f, 0.3f);
            Skull.localPosition = new Vector3(0f, -0.1f, 1.05f) * Scale;
            Skull.localScale = Vector3.one * 0.8f;
            Owner.BodyPivot.localRotation = Quaternion.identity;
            Owner.BodyPivot.localPosition += Vector3.down * 0.25f * Scale;
        }

        private void OnDestroy() => DropRing();

        // ---------- standing on it ----------

        private Matrix4x4 lastIsland;
        private bool hasLast;

        /// <summary>
        /// Every machine moves its own player with the island: the game carries people only on a creature's plain capsule, and this
        /// back is wider than any capsule. Afterwards nobody may be inside it.
        /// </summary>
        private void LateUpdate()
        {
            if (Owner == null || Owner.IsDead || Island == null || ground == null) return;
            Matrix4x4 before = lastIsland, now = Island.localToWorldMatrix;
            bool had = hasLast;
            lastIsland = now;
            hasLast = true;

            PlayerRefs me = GM != null ? GM.Player : null;
            if (!had || me == null || !me.Alive || !(me.Body is CharacterController body) || !body.enabled) return;
            Vector3 feet = me.transform.position;
            if ((Flat(feet) - Flat(transform.position)).sqrMagnitude > 49f * Scale * Scale) return;

            Vector3 on = before.inverse.MultiplyPoint3x4(feet);
            float r = new Vector2(on.x, on.z).magnitude;
            float over = on.y - OldIslandShape.Top(Mathf.Min(r, OldIslandShape.Radius));
            if (r < OldIslandShape.Radius + 0.15f && over > -0.4f && over < 0.3f && me.Movement.Velocity.y < 2f)
            {
                Vector3 carry = now.MultiplyPoint3x4(on) - feet;
                if (carry.sqrMagnitude < 1f && carry.sqrMagnitude > 1e-8f)
                {
                    // Up: move before the ground does. Down: the other way round, or the old ground is in the way.
                    if (carry.y >= 0f) { body.Move(carry); Physics.SyncTransforms(); }
                    else { Physics.SyncTransforms(); body.Move(carry); }
                }
            }

            Transform g = ground.transform;
            if (!Physics.ComputePenetration(body, me.transform.position, me.transform.rotation, ground, g.position, g.rotation, out Vector3 dir, out float depth) || depth < 0.02f) return;
            Vector3 push = dir * depth;
            if (dir.y < 0.6f)
            {
                Vector3 away = Flat(me.transform.position) - Flat(transform.position);
                away = away.sqrMagnitude > 0.01f ? away.normalized : transform.right;
                push = away * Mathf.Min(depth + 0.05f, 9f * Time.deltaTime);
            }
            Physics.SyncTransforms();
            body.Move(push);
        }

        private bool Rides(ICreatureTarget t)
        {
            if (t == null || !t.Alive || t.Transform == null || Island == null) return false;
            Vector3 p = Island.InverseTransformPoint(t.Transform.position);
            float r = new Vector2(p.x, p.z).magnitude;
            if (r > OldIslandShape.Radius) return false;
            float over = p.y - OldIslandShape.Top(r);
            return over > -0.6f && over < 1.5f; // a jump on its back still counts
        }

        private bool Ridden()
        {
            foreach (ICreatureTarget t in Targets.All) if (Rides(t)) return true;
            return false;
        }

        // ---------- host: rising, resting, diving ----------

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (waveAt > 0f && Time.time >= waveAt)
            {
                waveAt = -1f;
                Owner.RulesBlast(waveFrom, WaveRadius * Scale, WaveDamage, 7f, 3f, 0.4f, WaveHeight);
            }
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                if (Time.time < flying[i].at) continue;
                Vector3 where = flying[i].where;
                flying.RemoveAt(i);
                Owner.RulesBlast(where, SpitRadius, SpitDamage, 6f, 2f, 0.4f, 2.5f);
            }

            float lie = OldIslandShape.LieLift * Scale;
            bool ridden = Ridden();
            bool canDive = RootsLeft > 0;
            rideTime = ridden ? rideTime + dt : Mathf.Max(0f, rideTime - dt * 0.7f);
            farTime = playerOk && distance > FarAway ? farTime + dt : 0f;

            if (Owner.Staggered && Now != Act.Under)
            {
                if (Now != Act.Stand) Go(Act.Stand); // a cut root ends a dive
                LiftTo(lie, 2.5f, dt);
                return false;
            }

            switch (Now)
            {
                case Act.Wake:
                    Owner.RulesStand();
                    if (ModeTime > WakeSeconds)
                    {
                        LiftTo(0f, 1.3f, dt);
                        if (Owner.Lift > -0.01f)
                        {
                            Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
                            Go(Act.Stand);
                        }
                    }
                    return true;

                case Act.Shake:
                    Owner.RulesStand();
                    if (ModeTime > ShakeSeconds)
                    {
                        if (!canDive)
                        {
                            ThrowOff(BuckDamage);
                            Sfx.PlayAt(Sfx.Roar, transform.position, 0.8f);
                            rideTime = 0f;
                            Go(Act.Stand);
                            return true;
                        }
                        dunked = false;
                        Sfx.PlayAt(Sfx.Hiss, transform.position, 1f);
                        Go(Act.Sink);
                    }
                    return true;

                case Act.Sink:
                    Owner.RulesStand();
                    LiftTo(DeepLift * Scale, dunked ? PlungeSpeed : stung ? HurtSinkSpeed : SinkSpeed, dt);
                    if (!dunked && Owner.Lift < DunkLift * Scale)
                    {
                        dunked = true;
                        ThrowOff(DunkDamage);
                    }
                    if (Owner.Lift <= DeepLift * Scale + 0.01f)
                    {
                        Point = ComeUpAt(playerOk);
                        surfaced = stung = false;
                        Sfx.PlayAt(Sfx.Tremor, Point, 1f);
                        Go(Act.Under);
                    }
                    return true;

                case Act.Under:
                    Owner.RulesStand();
                    if (ModeTime > (Owner.Enraged ? UnderSeconds * 0.8f : UnderSeconds))
                    {
                        Owner.RulesWarp(Point, 6f);
                        Point = transform.position;
                        Go(Act.Surface);
                    }
                    return true;

                case Act.Surface:
                    LiftTo(0f, SurfaceSpeed, dt);
                    if (!surfaced && Owner.Lift > DunkLift * Scale)
                    {
                        surfaced = true;
                        Owner.RulesBlast(transform.position, SurfaceRadius * Scale, SurfaceDamage, 11f, 6f, 0.8f, 2f);
                        Cast(CastThud, transform.position);
                        Sfx.PlayAt(Sfx.Roar, transform.position, 1f);
                    }
                    if (Owner.Lift > -0.01f)
                    {
                        rideTime = farTime = 0f;
                        Go(Act.Stand);
                    }
                    return true;
            }

            bool busy = Owner.WindingUp || Owner.Striking;
            if (!busy && (rideTime > (Owner.Enraged ? AngryPatience : Patience) || canDive && farTime > FarSeconds))
            {
                if (ridden && canDive && !toldDive)
                {
                    toldDive = true;
                    Creature.RulesAnnounce("It's shaking: it's about to dive! Jump off!", 3f);
                }
                Sfx.PlayAt(Sfx.Charge, transform.position, 1f);
                farTime = 0f;
                Go(Act.Shake);
                return true;
            }

            if (Now == Act.Rest)
            {
                LiftTo(lie, 2.4f, dt);
                if (Time.time > restUntil) Go(Act.Stand);
            }
            else if (Owner.WindingUp && Owner.Move == Slam) LiftTo(0.5f * Scale, 0.7f, dt);
            else if (Owner.Striking && Owner.Move == Slam) LiftTo(-0.55f * Scale, 9f, dt);
            else LiftTo(0f, 1.8f, dt);
            return false;
        }

        private void LiftTo(float to, float speed, float dt) => Owner.Lift = Mathf.MoveTowards(Owner.Lift, to, speed * dt);

        /// <summary>Everybody on its back flies off.</summary>
        private void ThrowOff(float damage)
        {
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (!Rides(t)) continue;
                Vector3 away = Flat(t.Transform.position - transform.position);
                away = away.sqrMagnitude > 0.05f ? away.normalized : transform.forward;
                Owner.RulesHit(t, damage, away * 9f + Vector3.up * 6f, 0.6f);
            }
        }

        /// <summary>Near the one it is after, but not exactly under them.</summary>
        private Vector3 ComeUpAt(bool playerOk)
        {
            Vector3 here = Flat(transform.position);
            if (!playerOk || Owner.Target == null || Owner.Target.Transform == null) return here;
            Vector2 off = Random.insideUnitCircle * 2.5f;
            Vector3 to = Flat(Owner.Target.Transform.position) + new Vector3(off.x, 0f, off.y);
            return Regions.At(to) == 2 && Land.IsFlat(to.x, to.z, 2f) ? to : here;
        }

        // ---------- host: attacks ----------

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            if (Now == Act.Rest) { Owner.RulesStand(); return true; }
            if (Rides(Owner.Target))
            {
                // It can't reach its own back; anybody on the ground beside it gets the slam.
                if (ready && SomebodyBeside()) Owner.RulesTell(Slam, SlamTell);
                else Owner.RulesMove(transform.position + transform.forward * 6f + transform.right * 3f, 0.8f);
                return true;
            }
            if (ready && distance < SweepReach * Scale)
            {
                Begin(Random.value < 0.55f ? Slam : Sweep);
                return true;
            }
            if (ready && distance > SpitFrom && distance < SpitTo && Owner.SeesTarget && Random.value < 0.6f * Time.deltaTime)
            {
                Begin(Spit);
                return true;
            }
            if (distance > 4.2f * Scale) Owner.RulesMove(playerPos, Owner.Enraged ? AngryPace : Pace);
            else
            {
                Owner.RulesStand();
                Owner.RulesFace(playerPos - transform.position, 60f);
            }
            return true;
        }

        private bool SomebodyBeside()
        {
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Alive && t.Transform != null && !Rides(t) && Bloomfen.Flat(t.Transform.position, transform.position) < SlamRadius * Scale) return true;
            return false;
        }

        private void Begin(int move)
        {
            repeats = move == lastMove ? repeats + 1 : 0;
            if (repeats > 1 && move != Spit) { move = move == Slam ? Sweep : Slam; repeats = 0; } // never three times the same
            lastMove = move;
            float pace = Owner.Enraged ? 0.8f : 1f;
            Owner.RulesTell(move, (move == Slam ? SlamTell : move == Sweep ? SweepTell : SpitTell) * pace);
        }

        public override void TellStarted(int move)
        {
            if (move == Sweep)
            {
                sweepSide = Random.value < 0.5f ? -1f : 1f;
                Point = new Vector3(sweepSide, 0f, 0f);
            }
            Sfx.PlayAt(move == Slam ? Sfx.Roar : move == Sweep ? Sfx.Charge : Sfx.Hiss, transform.position, 0.9f);
        }

        public override bool Tracks(int move) => move == Spit;

        public override void Strike(int move)
        {
            switch (move)
            {
                case Slam:
                    missed = Owner.RulesBlast(transform.position, SlamRadius * Scale, SlamDamage, 9f, 4f, 0.8f, 1.1f) == 0;
                    Sfx.PlayAt(Sfx.Tremor, transform.position, 1f);
                    Sfx.PlayAt(Sfx.HeavyStep, transform.position, 1f);
                    Cast(CastThud, transform.position);
                    if (Owner.Enraged) // a second wave runs out along the ground: jump it
                    {
                        waveFrom = transform.position;
                        waveAt = Time.time + WaveDelay;
                        Cast(CastWave, waveFrom);
                    }
                    break;

                case Sweep:
                    Sfx.PlayAt(Sfx.Swing, transform.position, 1f);
                    foreach (ICreatureTarget t in Targets.All.ToArray())
                    {
                        if (t == null || !t.Alive || t.Transform == null || Rides(t)) continue;
                        Vector3 to = Flat(t.Transform.position - transform.position);
                        if (to.magnitude > SweepReach * Scale || Vector3.Angle(transform.forward, to) > SweepAngle || t.Transform.position.y > 1.2f) continue;
                        Owner.RulesHit(t, SweepDamage, (-transform.right * sweepSide + to.normalized * 0.6f).normalized * 11f + Vector3.up * 3f, 0.6f);
                    }
                    break;

                case Spit:
                {
                    ICreatureTarget who = Owner.Target;
                    if (who == null || who.Transform == null) break;
                    Sfx.PlayAt(Sfx.Grab, transform.position, 0.8f);
                    Vector3 at = Flat(who.Transform.position);
                    Vector3 side = Vector3.Cross(Vector3.up, Flat(at - transform.position).normalized);
                    ThrowMud(at);
                    if (!Owner.Enraged) break;
                    ThrowMud(at + side * 3.6f);
                    ThrowMud(at - side * 3.6f);
                    break;
                }
            }
        }

        private bool missed;

        private void ThrowMud(Vector3 at)
        {
            flying.Add((Time.time + MudBall.FlightSeconds, at));
            Cast(CastMud, at);
        }

        public override bool Attacking(int move, float time, float dt) => time < (move == Sweep ? 0.45f : 0.35f);

        public override float RecoverSeconds(int move)
        {
            if (move != Slam || !missed) return Owner.Enraged ? 0.7f : 1.2f;
            float rest = Owner.Enraged ? AngryRest : RestSeconds;
            restUntil = Time.time + rest;
            Go(Act.Rest);
            return rest + 0.4f;
        }

        // ---------- host: being hurt ----------

        /// <summary>On its back every stab would count as one from behind. The roots have their own price, so that doesn't count there.</summary>
        public override float DamageFactor(HitInfo hit, HitZone zone) =>
            zone != HitZone.Weak ? 1f
            : hit.Melee && Vector3.Angle(transform.forward, hit.Direction) < 60f ? RootDamage / Content.Knife.backstabMultiplier : RootDamage;

        public override void OnWeakPointGone(WeakPoint w, int left)
        {
            Creature.RulesAnnounce(left > 0 ? $"Root cut! {left} left." : "All roots cut! It can't dive any more: hit it anywhere.", 3f);
            stung = true;
            rideTime = Patience + 1f; // it wants whoever did that off, now
            Owner.RulesStagger(RootStagger);
        }
    }

    /// <summary>The island that broke off a dead Old Island: it settles into the mud and is gone.</summary>
    public class SinkingIsland : MonoBehaviour
    {
        private const float Seconds = 5f, Depth = 5.5f;
        private float age;

        private void Update()
        {
            age += Time.deltaTime;
            transform.position += Vector3.down * Depth / Seconds * Time.deltaTime;
            transform.Rotate(3f * Time.deltaTime, 0f, 2f * Time.deltaTime, Space.Self);
            if (age > Seconds) Destroy(gameObject);
        }
    }

    /// <summary>A flat ring that runs out over the ground.</summary>
    public class GroundWave : MonoBehaviour
    {
        private float from, to, seconds, age;

        public static void Run(Vector3 at, float from, float to, float seconds, Color colour)
        {
            GameObject go = Fx.GroundRing(at, from, colour);
            Destroy(go.GetComponent<FxPulse>());
            var w = go.AddComponent<GroundWave>();
            w.from = from;
            w.to = to;
            w.seconds = seconds;
        }

        private void Update()
        {
            age += Time.deltaTime;
            float r = Mathf.Lerp(from, to, age / seconds) * 2f;
            transform.localScale = new Vector3(r, 0.05f, r);
            if (age > seconds + 0.12f) Destroy(gameObject);
        }
    }

    /// <summary>
    /// A ball of mud in the air with a ring where it will land, then a sticky puddle for a few seconds. Only what you see and the
    /// drag on this machine's own player: the host works out the hit.
    /// </summary>
    public class MudBall : MonoBehaviour
    {
        public const float FlightSeconds = 1f;
        private const float PuddleSeconds = 5f, Arc = 4f, Drag = 5f, StickySpeed = 1.6f;
        private static readonly Color Mud = new Color(0.38f, 0.29f, 0.35f);

        private Vector3 from, to;
        private float radius, age;
        private GameObject ring;
        private bool landed;

        public static void Throw(Vector3 from, Vector3 to, float radius)
        {
            GameObject go = World.PropKit.Piece(null, LowPoly.Blob(8, 5), from, Vector3.one * 0.9f, Mud);
            go.name = "MudBall";
            var b = go.AddComponent<MudBall>();
            b.from = from;
            b.to = to;
            b.radius = radius;
            b.ring = Fx.GroundRing(to, radius, new Color(1f, 0.62f, 0.28f));
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (!landed)
            {
                float t = Mathf.Clamp01(age / FlightSeconds);
                transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * Arc;
                if (t < 1f) return;
                landed = true;
                age = 0f;
                if (ring != null) Destroy(ring);
                Particles.Burst(Puff.Dust, to + Vector3.up * 0.3f, Vector3.up, 14, new Color(Mud.r, Mud.g, Mud.b, 0.8f), 2.5f);
                transform.SetPositionAndRotation(to + Vector3.up * 0.13f, Quaternion.identity); // above a pool's water and most of its pads
                return;
            }
            float left = 1f - age / PuddleSeconds;
            if (left <= 0f) { Destroy(gameObject); return; }
            float wide = radius * 2f * Mathf.Min(1f, left * 3f);
            transform.localScale = new Vector3(wide, 0.1f, wide);

            PlayerRefs me = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (me == null || !me.Alive || !me.Movement.IsGrounded || me.transform.position.y > 0.5f || Bloomfen.Flat(me.transform.position, to) > radius) return;
            Vector3 v = me.Movement.Velocity;
            v.y = 0f;
            if (v.magnitude > StickySpeed) me.Movement.AddImpulse(-v * Mathf.Min(1f, Drag * Time.deltaTime));
        }

        private void OnDestroy()
        {
            if (ring != null) Destroy(ring);
        }
    }
}
