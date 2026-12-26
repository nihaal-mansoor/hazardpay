using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Vehicles;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// How the Sun Eel fights. It circles the running buggy, or the nearest contractor, in a narrowing spiral and lays glass behind it;
    /// moving drags its circle over glass it has already made. When there is no way left but over glass, it is stranded. The host swims
    /// it and sends each new bit of track in <see cref="SpeciesRules.Point"/> (x and z; y is 1 when it joins the one before).
    /// </summary>
    public class SunEelRules : SpeciesRules
    {
        // What Mode means.
        private const int Swim = 0, Below = 1, Leap = 2, Rear = 3, Stranded = 4, Coil = 5, Sweep = 6, Escape = 7;
        private const int MoveBurst = 0, MoveSweep = 1, MoveSpit = 2;
        private const int CastBurstMark = 0, CastSpitMark = 1, CastSpit = 2, CastSweepMark = 3, CastShatter = 4, CastShatterWide = 5;

        private const float Depth = -2.6f, BodyLength = 9.5f;

        // Swimming.
        private const float Speed = 9f, SpeedLater = 10f, SpeedEnraged = 12f, TurnDegrees = 135f;
        private const float WidestCircle = 14f, TightestCircle = 5.5f, ShrinkPerLoop = 2.8f, LobeRadius = 8f;
        private const float CentreOnFoot = 7.5f, CentreOnWheels = 18f; // how fast the middle of its circle follows
        private const float FeelsEngine = 90f, FeelsPeople = 95f, KeepsInside = 126f;
        private const float SampleEvery = 2f, LooksAhead = 5f, TooNearGlass = 0.7f;
        private const int OwnTail = 6; // the newest pieces of glass don't count: that is where it is

        // Its own trap.
        private const float StrandedSeconds = 9f, StrandedShare = 0.6f; // a soft spot is open that long, so each hit counts for less
        private const float NextTrap = 13f, NextTrapEnraged = 10f, PityAfter = 34f, PityAfterEnraged = 24f;
        private const float BreakRadius = 7f, EscapeSeconds = 1.7f, EscapeRadius = 2.4f;

        // Attacks.
        private const float PauseShort = 4.6f, PauseLong = 7f, EnragedPause = 0.65f, ReachesFor = 42f;
        private const float BurstTell = 1.3f, BurstTellEnraged = 1.05f, BurstRadius = 2.3f, BurstPush = 8f, BurstLift = 7f, BurstDent = 0.15f;
        private const float LeapSeconds = 2.1f, Span = 9f, Height = 4f, ArcLength = 12.6f;
        private const float SweepTell = 0.95f, SweepRadius = 6f, SweepDamage = 26f, SweepPush = 9f, SweepLift = 4f, SweepSeconds = 0.6f, SweepHeight = 1.3f;
        private const float SpitTell = 1.15f, SpitFlight = 0.75f, SpitPause = 1f, PatchRadius = 2.1f, PatchSeconds = 7f, PatchDamage = 7f, PatchEvery = 0.5f, SpitSpread = 5.5f;

        private static readonly Color Glow = new Color(1f, 0.66f, 0.2f), Ember = new Color(1f, 0.42f, 0.12f), Dust = new Color(0.86f, 0.93f, 0.96f, 0.7f);

        private struct Patch { public Vector3 At; public float From, Until; public SandMark Mark; }
        private struct Glob { public Transform T; public Vector3 From, To; public float Start; }

        internal EelBody Eel;
        internal float Scale = 1f;

        // Every machine.
        private readonly EelPath path = new EelPath(BodyLength + 2f);
        private readonly List<SandMark> spitMarks = new List<SandMark>();
        private readonly List<Patch> patches = new List<Patch>();
        private readonly List<Glob> globs = new List<Glob>();
        private Vector3[] shown;
        private GlassTrack glass;
        private SandRidge ridge;
        private SandMark mark;
        private float markSince, markSeconds, travelled, nextRumble;
        private Vector3 lastPoint, lastSample, lastPlace, spot, way = Vector3.forward;
        private bool snap;
        private Buggy known;

        // Host.
        private Vector3 heading = Vector3.forward, centre, eightAxis = Vector3.right, lastChecked;
        private float circle = WidestCircle, side = 1f, sinceSample, nextAttack, trapReady, trappedAt, nextShatter, nextPatchHurt, lobeTurned;
        private bool laying, eights, placed, told;
        private int lastMove = -1, sameMoves;
        private readonly List<Vector3> targets = new List<Vector3>();

        private float NowSpeed => (Owner.Enraged ? SpeedEnraged : Owner.Health < Owner.MaximumHealth * 0.75f ? SpeedLater : Speed);

        // ---------- every machine ----------

        public override void OnBuilt()
        {
            for (int i = 0; i < WeakPoints.Count; i++) Eel.Ride(WeakPoints[i].transform, 0.2f + i * 0.24f, 0f, 0.8f);
            shown = new Vector3[Eel.Rings];
            snap = true;
            lastPlace = transform.position;
            path.Reset(transform.position, transform.forward);
            if (!IsHost) { lastPoint = Point; return; }
            if (!Creature.SilentDeaths) Owner.Lift = Depth;
            heading = transform.forward;
            side = Random.value < 0.5f ? -1f : 1f;
            nextAttack = Time.time + 6f;
            trapReady = Time.time + 8f;
            trappedAt = Time.time;
        }

        private void OnDisable() => Clear();

        private void Clear()
        {
            DropMarks();
            glass?.Remove();
            ridge?.Remove();
            foreach (Patch p in patches) p.Mark?.Remove();
            foreach (Glob g in globs) if (g.T != null) Destroy(g.T.gameObject);
            patches.Clear();
            globs.Clear();
            glass = null;
            ridge = null;
        }

        private void DropMarks()
        {
            mark?.Remove();
            mark = null;
            foreach (SandMark m in spitMarks) m.Remove();
            spitMarks.Clear();
        }

        public override RigPose? Rig => Mode == Rear || Mode == Coil || Mode == Sweep ? RigPose.Tell : Mode == Leap ? RigPose.Attack : Mode == Stranded ? RigPose.Stagger : RigPose.Move;

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset) => pitch = roll = 0f;

        public override void OnMode(int from, int to)
        {
            if (from == Below || from == Coil) { mark?.Remove(); mark = null; }
            switch (to)
            {
                case Leap:
                    way = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                    snap = true;
                    Particles.Burst(Puff.Dust, spot + Vector3.up * 0.3f, Vector3.up, 40, Dust, 2.6f);
                    Fx.Burst(spot + Vector3.up * 0.4f, Glow, 26, 9f, 0.14f);
                    Sfx.PlayAtLocal(Sfx.Roar, spot, 1f);
                    break;
                case Rear:
                    Sfx.PlayAtLocal(Sfx.Hiss, transform.position, 1f);
                    break;
                case Stranded:
                    Sfx.PlayAtLocal(Sfx.Crack, transform.position, 1f);
                    Particles.Burst(Puff.Dust, OnSand(transform.position, 0.3f), Vector3.up, 24, Dust, 1.6f);
                    break;
                case Sweep:
                    Sfx.PlayAtLocal(Sfx.Swing, transform.position, 1f);
                    Particles.Burst(Puff.Dust, OnSand(transform.position, 0.3f), Vector3.up, 34, Dust, 2.4f);
                    break;
            }
            if (from == Leap) { path.Reset(transform.position, way); lastPlace = transform.position; snap = true; }
        }

        public override void OnCast(int what, Vector3 at)
        {
            switch (what)
            {
                case CastBurstMark:
                    spot = OnSand(at, 0f);
                    Mark(new SandMark(spot, BurstRadius * Scale, 0.8f, Glow), Owner.Enraged ? BurstTellEnraged : BurstTell);
                    Sfx.PlayAtLocal(Sfx.Tremor, spot, 1f);
                    break;
                case CastSweepMark:
                    Mark(new SandMark(at, SweepRadius * Scale, 0f, Glow), SweepTell);
                    Sfx.PlayAtLocal(Sfx.Charge, at, 1f);
                    break;
                case CastSpitMark:
                    spitMarks.Add(new SandMark(at, PatchRadius, 0f, Glow));
                    break;
                case CastSpit:
                    SpitAt(OnSand(at, 0f));
                    break;
                case CastShatter:
                    glass?.Shatter(at, EscapeRadius);
                    break;
                case CastShatterWide:
                    glass?.Shatter(at, BreakRadius);
                    break;
            }
        }

        private void Mark(SandMark m, float seconds)
        {
            mark?.Remove();
            mark = m;
            markSince = Time.time;
            markSeconds = seconds;
        }

        private void SpitAt(Vector3 to)
        {
            foreach (SandMark m in spitMarks) m.Remove();
            spitMarks.Clear();
            Transform t = World.PropKit.Piece(null, LowPoly.Blob(7, 5), Vector3.zero, Vector3.one * 0.7f, Ember, default, true).transform;
            Vector3 mouth = Eel.Middle(0f);
            t.position = mouth;
            globs.Add(new Glob { T = t, From = mouth, To = to, Start = Time.time });
            patches.Add(new Patch { At = to, From = Time.time + SpitFlight, Until = Time.time + SpitFlight + PatchSeconds, Mark = new SandMark(to, PatchRadius, 0f, Ember) });
            Sfx.PlayAtLocal(Sfx.Swing, mouth, 1f);
        }

        public override void Look(float dt)
        {
            if (glass == null) glass = new GlassTrack();
            if (ridge == null) ridge = new SandRidge("SunEelRidge", 7f * Scale, 1.35f * Scale, 0.6f * Scale, 1f);
            LetBuggyThrough();
            if (Point != lastPoint) Lay(Point);
            glass.Tick();

            Vector3 here = transform.position;
            float moved = new Vector2(here.x - lastPlace.x, here.z - lastPlace.z).magnitude;
            lastPlace = here;
            if (moved < 4f) travelled += moved;
            path.Add(here, transform.forward);
            bool swims = Mode == Swim || Mode == Escape;
            ridge.Tick(here, transform.forward, swims && !Owner.Leaving ? 1f : 0f, swims && moved > 0.01f, dt);
            if (swims && Time.time >= nextRumble)
            {
                nextRumble = Time.time + 0.55f;
                Sfx.PlayAtLocal(Sfx.HeavyStep, here, 1f);
            }
            if (Owner.Leaving) DropMarks();
            mark?.Tick((Time.time - markSince) / Mathf.Max(0.1f, markSeconds));
            foreach (SandMark m in spitMarks) m.Tick(ModeTime / SpitTell);
            Patches();

            Vector3 across = Vector3.Cross(Vector3.up, Mode == Leap ? way : transform.forward);
            Eel.Bend(t => Eased(t, Shape(t), dt), across);
            snap = false;
        }

        /// <summary>One more piece of glass from the last point the host sent to this one.</summary>
        private void Lay(Vector3 point)
        {
            lastPoint = point;
            var at = new Vector3(point.x, 0f, point.z);
            if (point.y > 0.5f && (at - lastSample).sqrMagnitude < 100f) glass.Add(lastSample, at);
            lastSample = at;
        }

        /// <summary>Its rising back must not throw the buggy: the two never collide.</summary>
        private void LetBuggyThrough()
        {
            Buggy buggy = Buggy.Instance;
            if (buggy == null || buggy == known) return;
            known = buggy;
            foreach (Collider mine in GetComponentsInChildren<Collider>(true))
                foreach (Collider theirs in buggy.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(mine, theirs, true);
        }

        private void Patches()
        {
            for (int i = globs.Count - 1; i >= 0; i--)
            {
                Glob g = globs[i];
                float u = (Time.time - g.Start) / SpitFlight;
                if (u >= 1f)
                {
                    Fx.Burst(g.To + Vector3.up * 0.3f, Ember, 18, 5f, 0.12f);
                    Sfx.PlayAtLocal(Sfx.KickHit, g.To, 0.9f);
                    if (g.T != null) Destroy(g.T.gameObject);
                    globs.RemoveAt(i);
                    continue;
                }
                g.T.position = Vector3.Lerp(g.From, g.To, u) + Vector3.up * (4f * 2.2f * u * (1f - u));
            }
            for (int i = patches.Count - 1; i >= 0; i--)
            {
                Patch p = patches[i];
                if (Time.time > p.Until) { p.Mark.Remove(); patches.RemoveAt(i); continue; }
                // Before it lands this is the warning; then it glows for a while and shrinks away at the end.
                p.Mark.Tick(Time.time < p.From ? 1f : Mathf.Clamp01((p.Until - Time.time) / 1.2f) * 0.34f);
                if (Time.time > p.From && Random.value < Time.deltaTime * 9f)
                    Particles.Burst(Puff.Embers, p.At + new Vector3(Random.Range(-1f, 1f), 0.15f, Random.Range(-1f, 1f)), Vector3.up, 2, Ember, 0.6f);
            }
        }

        private static Vector3 OnSand(Vector3 p, float above) => new Vector3(p.x, Land.Height(p.x, p.z) + above, p.z);

        // ---------- every machine: the shape of its body ----------

        /// <summary>No part of it jumps from one pose into the next.</summary>
        private Vector3 Eased(float t, Vector3 want, float dt)
        {
            int i = Mathf.RoundToInt(t * (shown.Length - 1));
            shown[i] = snap ? want : Vector3.MoveTowards(shown[i], want, (14f + Vector3.Distance(shown[i], want) * 8f) * dt);
            return shown[i];
        }

        private Vector3 Shape(float t)
        {
            float behind = t * BodyLength * Scale;
            if (Owner.Leaving) return Flat(t, behind, 0.3f) + Vector3.down * (Owner.StateTime * 0.22f);
            switch (Mode)
            {
                case Leap: return Leaping(behind);
                case Rear: return Rearing(behind);
                case Stranded: return Flat(t, behind, 1f);
                case Coil: return Coiled(t, 0f);
                case Sweep: return Coiled(t, Mathf.Clamp01(ModeTime / SweepSeconds));
                case Below: return OnSand(path.At(behind), Depth * Scale);
                default: return Swimming(behind);
            }
        }

        /// <summary>The arcs stand still over the sand while the body runs through them.</summary>
        private Vector3 Swimming(float behind)
        {
            float wave = Mathf.Max(0f, Mathf.Sin((travelled - behind) * 0.8f / Scale));
            return OnSand(path.At(behind), (-1.35f + 2.15f * Mathf.Sqrt(wave) * Mathf.Clamp01(behind * 0.6f) * Mathf.Clamp01(ModeTime * 1.2f)) * Scale); // after a leap the arcs rise again
        }

        private Vector3 Leaping(float behind)
        {
            float d = Mathf.Lerp(-0.5f, ArcLength + BodyLength + 1.5f, ModeTime / LeapSeconds) - behind / Scale;
            if (d < 0f) return spot + Vector3.up * (d * Scale);
            float u = d / ArcLength;
            if (u <= 1f)
            {
                Vector3 p = spot + way * (Span * u * Scale);
                float from = Mathf.Lerp(spot.y, Land.Height(spot.x + way.x * Span * Scale, spot.z + way.z * Span * Scale), u);
                return new Vector3(p.x, from + 4f * Height * u * (1f - u) * Scale, p.z);
            }
            return OnSand(spot + way * (Span * Scale), (ArcLength - d) * Scale);
        }

        /// <summary>Head and neck stand up out of the sand, bent like a hook towards whom it spits at.</summary>
        private Vector3 Rearing(float behind)
        {
            float s = behind / Scale, up = Mathf.Clamp01(ModeTime / 0.55f);
            up = up * up * (3f - 2f * up);
            const float neck = 4.4f;
            if (s > neck) return OnSand(path.At(behind - neck * Scale), Mathf.Max(-1.6f, -0.6f - (s - neck) * 0.8f) * Scale);
            float u = 1f - s / neck; // 1 at the head
            float sway = Mathf.Sin(Time.time * 3f + u * 2f) * 0.18f * u;
            Vector3 p = transform.position + (transform.forward * (1.5f * Mathf.Max(0f, u - 0.6f) * 2f - 0.5f * Mathf.Sin(u * Mathf.PI)) + transform.right * sway) * Scale;
            float high = -0.6f + 3.9f * Mathf.Sin(Mathf.Min(1f, u * 1.12f) * Mathf.PI * 0.5f);
            return OnSand(p, Mathf.Lerp(-1.6f, high, up) * Scale);
        }

        /// <summary>On top of the sand, thrashing.</summary>
        private Vector3 Flat(float t, float behind, float wild)
        {
            Vector3 p = path.At(behind);
            float beat = Time.time * 9f - t * 11f;
            Vector3 across = Vector3.Cross(Vector3.up, path.At(Mathf.Max(0f, behind - 0.5f)) - path.At(behind + 0.5f)).normalized;
            float hop = Mathf.Max(0f, Mathf.Sin(Time.time * 6f - t * 5f)) * 0.55f * wild + (t < 0.18f ? (0.18f - t) * 5f * (0.6f + 0.4f * Mathf.Sin(Time.time * 7f)) * wild : 0f);
            return OnSand(p + across * (Mathf.Sin(beat) * 0.4f * wild * Scale), (0.55f - 0.45f * t + hop) * Scale);
        }

        /// <summary>Rolled up round its own middle; the sweep lets the coil fly open.</summary>
        private Vector3 Coiled(float t, float open)
        {
            float swing = open * open * (3f - 2f * open);
            float r = Mathf.Lerp(1.1f + 1.5f * t, 1.1f + 5.2f * t, Mathf.Sin(swing * Mathf.PI));
            float a = t * Mathf.PI * Mathf.Lerp(3.4f, 1.2f, Mathf.Sin(swing * Mathf.PI)) + swing * Mathf.PI * 4f + (open > 0f ? 0f : ModeTime * -0.5f);
            return OnSand(transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r * Scale), (0.6f - 0.4f * t + (t < 0.12f ? (0.12f - t) * 8f : 0f)) * Scale);
        }

        public override void OnDied()
        {
            Clear();
            Vector3 at = transform.position;
            Quaternion turned = transform.rotation;
            // One and a half turns, the head resting on top: low and narrow enough for the ramp.
            Eel.Bend(t =>
            {
                float a = (1f - t) * Mathf.PI * 2f * 1.45f, high = Mathf.Lerp(1.12f, 0.45f, Mathf.Clamp01(t * 1.7f)) - 0.3f * Mathf.Clamp01(t * 1.7f - 0.7f);
                return at + turned * new Vector3(Mathf.Sin(a) * 0.55f, high, Mathf.Cos(a) * 1.2f) * Scale;
            }, transform.right);
            Eel.Dull(Owner.IsRare);
        }

        // ---------- the host: swimming ----------

        /// <summary>What it swims round: the running buggy, or whoever is nearest.</summary>
        private bool Prey(out Vector3 at, out bool wheels)
        {
            Buggy buggy = Buggy.Instance;
            wheels = buggy != null && buggy.EngineRunning && Owner.EcoDistance(buggy.transform.position) < FeelsEngine && Regions.At(buggy.transform.position) == 4;
            if (wheels) { at = buggy.transform.position; return true; }
            ICreatureTarget who = Owner.NearestContractor(FeelsPeople);
            bool any = who != null && Regions.At(who.Transform.position) == 4;
            at = any ? who.Transform.position : centre;
            return any;
        }

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (!placed)
            {
                placed = true;
                Prey(out centre, out _);
                lastChecked = transform.position;
            }
            HurtOnPatches();
            if (Owner.Staggered) return false;
            if (Owner.WindingUp || Owner.Striking) { MoveTick(dt); return false; }

            if (Mode == Stranded) // it has got its breath back
            {
                if (Owner.NearestContractor(SweepRadius * Scale + 3f) != null && Owner.Target != null) { Owner.RulesTell(MoveSweep, SweepTell); return true; }
                BreakOut();
            }
            else if (Mode == Coil || Mode == Sweep) BreakOut();
            else if (Mode != Swim && Mode != Escape) Mode = Swim;
            Owner.Lift = Mathf.MoveTowards(Owner.Lift, Depth, dt * 5f);

            bool prey = Prey(out Vector3 at, out bool wheels);
            Vector2 middle = Regions.Get(4).Centre;
            Vector3 from = at - new Vector3(middle.x, 0f, middle.y);
            from.y = 0f;
            if (from.magnitude > KeepsInside) at = new Vector3(middle.x, 0f, middle.y) + from.normalized * KeepsInside;
            at.y = 0f;
            centre.y = 0f;
            centre = Vector3.MoveTowards(centre, at, (wheels ? CentreOnWheels : CentreOnFoot) * dt);

            if (Mode == Escape) { EscapeTick(dt); return true; }
            SwimTick(dt);
            if (Mode == Swim && prey && Time.time >= nextAttack) Attack(wheels);
            return true;
        }

        private void SwimTick(float dt)
        {
            Vector3 here = transform.position, round = centre;
            float want = circle;
            if (eights)
            {
                round = centre + eightAxis * (LobeRadius * side);
                want = LobeRadius;
            }
            Vector3 out_ = here - round;
            out_.y = 0f;
            float dist = Mathf.Max(0.5f, out_.magnitude);
            out_ /= dist;
            Vector3 along = Vector3.Cross(Vector3.up, out_) * side;
            Vector3 wish = (along - out_ * Mathf.Clamp((dist - want) * 0.3f, -1f, 2.2f)).normalized;

            bool close = dist < want + 6f, pity = Time.time - trappedAt > (Owner.Enraged ? PityAfterEnraged : PityAfter);
            if (close) laying = true;
            if (close && !eights) circle = Mathf.Max(TightestCircle, circle - ShrinkPerLoop * NowSpeed * dt / (2f * Mathf.PI * dist) * (pity ? 0f : 1f)); // out of patience it stops minding, and closes its circle
            if (!eights && !pity) wish = RoundGlass(here, wish);

            float before = Mathf.Atan2(heading.z, heading.x);
            heading = Vector3.RotateTowards(heading, wish, TurnDegrees * Mathf.Deg2Rad * dt * (NowSpeed / Speed), 0f);
            heading.y = 0f;
            heading.Normalize();
            if (eights)
            {
                lobeTurned += Mathf.Abs(Mathf.DeltaAngle(before * Mathf.Rad2Deg, Mathf.Atan2(heading.z, heading.x) * Mathf.Rad2Deg));
                if (lobeTurned > 360f) { lobeTurned = 0f; side = -side; }
            }
            if (Move(dt)) return;
            Sample(dt);
        }

        /// <summary>True: something solid stands in the way, and it has turned round.</summary>
        private bool Move(float dt)
        {
            Owner.RulesFace(heading, 900f);
            if (!Owner.RulesSlide(heading, NowSpeed, dt, 0.5f)) return false;
            Vector3 back = centre - transform.position;
            back.y = 0f;
            heading = Vector3.RotateTowards(heading, back.sqrMagnitude > 1f ? back.normalized : -heading, 500f * Mathf.Deg2Rad * dt, 0f).normalized;
            return true;
        }

        /// <summary>The nearest free direction to the one it wants. When there is none it keeps going, and that is the trap.</summary>
        private Vector3 RoundGlass(Vector3 here, Vector3 wish)
        {
            if (glass == null) return wish;
            for (int i = 0; i < 9; i++)
            {
                float turn = (i + 1) / 2 * 20f * (i % 2 == 0 ? 1f : -1f);
                Vector3 d = Quaternion.Euler(0f, turn, 0f) * wish;
                if (!glass.Meets(here, here + d * LooksAhead, OwnTail, TooNearGlass + 0.4f)) return d;
            }
            return wish;
        }

        /// <summary>Every two metres: is there glass in the way, and a new bit of its own.</summary>
        private void Sample(float dt)
        {
            sinceSample += NowSpeed * dt;
            if (sinceSample < SampleEvery || glass == null) return;
            sinceSample = 0f;
            Vector3 here = transform.position;
            bool blocked = glass.Meets(lastChecked, here, OwnTail, TooNearGlass);
            lastChecked = here;
            if (blocked)
            {
                if (Time.time >= trapReady) { Strand(); return; }
                Cast(CastShatter, here); // too soon after the last time: it breaks through
            }
            if (!laying) return;
            bool joins = (lastSample - new Vector3(here.x, 0f, here.z)).sqrMagnitude < 25f && Mode == Swim;
            Point = new Vector3(here.x, joins ? 1f : 0f, here.z);
            Lay(Point);
        }

        private void Strand()
        {
            trappedAt = Time.time;
            Mode = Stranded;
            Owner.RulesStand();
            Owner.Lift = 0f;
            Owner.RulesStagger(StrandedSeconds);
            Creature.RulesAnnounce(told ? "It has shut itself in again!" : "It has shut itself in with its own glass! Hit the soft spots!", told ? 2.5f : 4.5f);
            told = true;
        }

        private void BreakOut()
        {
            Cast(CastShatterWide, transform.position);
            Mode = Escape;
            laying = false;
            nextShatter = 0f;
            // Off to the side with the most room, away from the middle of its circle.
            Vector3 off = transform.position - centre;
            off.y = 0f;
            heading = off.sqrMagnitude > 1f ? off.normalized : transform.forward;
        }

        private void EscapeTick(float dt)
        {
            Move(dt);
            if (Time.time >= nextShatter && glass != null)
            {
                nextShatter = Time.time + 0.15f;
                if (glass.Near(transform.position, EscapeRadius)) Cast(CastShatter, transform.position);
            }
            if (ModeTime < EscapeSeconds) return;
            Mode = Swim;
            StartCircle();
            trapReady = Time.time + (Owner.Enraged ? NextTrapEnraged : NextTrap);
            nextAttack = Time.time + Random.Range(1.5f, 3f);
        }

        private void StartCircle()
        {
            circle = WidestCircle;
            side = Random.value < 0.5f ? -1f : 1f;
            laying = false;
            lastChecked = transform.position;
            lobeTurned = 0f;
            eights = Owner.Enraged && Random.value < 0.65f;
            eightAxis = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.right;
        }

        // ---------- the host: attacking ----------

        private void Attack(bool wheels)
        {
            ICreatureTarget who = Owner.NearestContractor(ReachesFor);
            Vector3 at;
            if (wheels && Owner.EcoDistance(Buggy.Instance.transform.position) < ReachesFor) at = Buggy.Instance.transform.position;
            else if (who != null) at = who.Transform.position;
            else return;
            if (who == null) who = Owner.Target;
            if (who == null || who.Transform == null) return;

            // It can't come up through glass: whoever stands on some gets spat at instead.
            bool open = glass == null || !glass.Near(at, 1.2f);
            int move = open && Random.value < 0.58f ? MoveBurst : MoveSpit;
            if (move == lastMove && ++sameMoves >= 2) { move = move == MoveSpit && open ? MoveBurst : MoveSpit; }
            if (move != lastMove) sameMoves = 0;
            lastMove = move;

            targets.Clear();
            targets.Add(OnSand(at, 0f));
            if (move == MoveSpit)
            {
                int more = Owner.Enraged ? 2 : Owner.Health < Owner.MaximumHealth * 0.75f ? 1 : 0;
                float turn = Random.value * 360f;
                for (int i = 0; i < more; i++) targets.Add(OnSand(at + Quaternion.Euler(0f, turn + i * 150f, 0f) * Vector3.forward * SpitSpread, 0f));
            }
            Owner.RulesFight(who);
            Owner.RulesTell(move, move == MoveSpit ? SpitTell : Owner.Enraged ? BurstTellEnraged : BurstTell);
        }

        public override void TellStarted(int move)
        {
            Owner.RulesStand();
            switch (move)
            {
                case MoveBurst:
                    Cast(CastBurstMark, targets[0]);
                    Owner.AimDirection = ClearWay();
                    Mode = Below;
                    break;
                case MoveSpit:
                    foreach (Vector3 t in targets) Cast(CastSpitMark, t);
                    Vector3 to = targets[0] - transform.position;
                    to.y = 0f;
                    if (to.sqrMagnitude > 1f) Owner.AimDirection = to.normalized;
                    Mode = Rear;
                    break;
                case MoveSweep:
                    Cast(CastSweepMark, OnSand(transform.position, 0f));
                    Mode = Coil;
                    break;
            }
        }

        /// <summary>Open, fairly level sand to come down on.</summary>
        private Vector3 ClearWay()
        {
            float first = Random.value * 360f;
            for (int i = 0; i < 12; i++)
            {
                Vector3 d = Quaternion.Euler(0f, first + i * 30f, 0f) * Vector3.forward, end = OnSand(spot + d * (Span * Scale), 0f);
                if (Mathf.Abs(end.y - spot.y) < 3f && !NavMesh.Raycast(spot, end, out _, NavMesh.AllAreas)) return d;
            }
            return Quaternion.Euler(0f, first, 0f) * Vector3.forward;
        }

        public override void Strike(int move)
        {
            switch (move)
            {
                case MoveBurst:
                    Owner.RulesWarp(spot);
                    Mode = Leap;
                    way = Owner.AimDirection;
                    Owner.RulesBlast(spot, BurstRadius * Scale, Owner.Damage, BurstPush, BurstLift, 1f, 2.5f);
                    Buggy buggy = Buggy.Instance;
                    if (buggy != null && buggy.DistanceToBody(spot + Vector3.up * 0.4f) < BurstRadius * 0.7f) buggy.Damage(BurstDent);
                    break;
                case MoveSpit:
                    foreach (Vector3 t in targets) Cast(CastSpit, t);
                    break;
                case MoveSweep:
                    Mode = Sweep;
                    Owner.RulesBlast(transform.position, SweepRadius * Scale, SweepDamage, SweepPush, SweepLift, 0.9f, SweepHeight);
                    break;
            }
        }

        /// <summary>Where it is while it winds up and strikes.</summary>
        private void MoveTick(float dt)
        {
            if (Mode == Stranded || Mode == Coil || Mode == Sweep) { Owner.Lift = 0f; return; }
            Owner.Lift = Mathf.MoveTowards(Owner.Lift, Depth, dt * 5f);
            if (Mode == Leap && ModeTime < LeapSeconds) Owner.RulesSlide(way, Span * Scale / LeapSeconds, dt, 0.3f);
        }

        public override bool Attacking(int move, float time, float dt) => time < (move == MoveBurst ? LeapSeconds : move == MoveSpit ? SpitPause : SweepSeconds);

        public override float RecoverSeconds(int move)
        {
            nextAttack = Time.time + Random.Range(PauseShort, PauseLong) * (Owner.Enraged ? EnragedPause : 1f);
            if (move == MoveSweep) BreakOut();
            else
            {
                Mode = Swim;
                laying = false; // it swam deep; the glass starts again once it is back on its circle
                lastChecked = transform.position;
                if (move == MoveBurst) heading = way;
            }
            return 0.05f;
        }

        private void HurtOnPatches()
        {
            if (Time.time < nextPatchHurt || patches.Count == 0) return;
            nextPatchHurt = Time.time + PatchEvery;
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null) continue;
                foreach (Patch p in patches)
                {
                    Vector3 off = t.Transform.position - p.At;
                    if (Time.time < p.From || Time.time > p.Until - 0.6f || new Vector2(off.x, off.z).magnitude > PatchRadius || Mathf.Abs(off.y) > 1.2f) continue;
                    Owner.RulesHit(t, PatchDamage, Vector3.zero, 0.15f);
                    break;
                }
            }
        }

        public override float DamageFactor(HitInfo hit, HitZone zone) => zone == HitZone.Weak ? StrandedShare : 1f;

        public override void OnEnraged()
        {
            Fx.Burst(OnSand(transform.position, 1f), Color.white, 40, 9f, 0.14f);
            eights = true;
            lobeTurned = 0f;
        }
    }
}
