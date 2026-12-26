using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Bloomfen's living bagpipe: a round frog-like animal with a throat bag and three pipes on its back. It lies in a pool with
    /// only its eyes out and feels every hurried step. Its boom throws people about; hit the swollen throat first and it fizzles.
    /// </summary>
    public class Bellows : SpeciesKit
    {
        private static readonly Color Throat = new Color(1f, 0.80f, 0.42f);

        public override string Name => "Bellows";
        public override int Region => 2;
        public override bool Boss => false;

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(80f, 17f, 4.2f, new Vector3(1.5f, 1.1f, 1.6f), new Color(0.90f, 0.50f, 0.36f), 45);
            c.staggerDamage = 1000f; // only a hit in the swollen throat knocks it over
            c.attackRange = 2f;
            c.silhouette = "Two yellow eyes in a pool. Out of it: a round body with three pipes on its back";
            c.attackTell = "Its throat swells up like a balloon and the pipes whistle";
            c.dayBehaviour = "Lies in a pool and waits";
            c.nightBehaviour = "Changes pools more often";
            return c;
        }

        public override float MassKg => 110f;
        public override string[] OrganNames => new[] { "Pond Gland", "Whistle Pipe", "Bellows Lung", "Echo Bladder", "Golden Reed", "Thunder Bag" };
        public override CutPattern Cut => Organs.Pattern(0.6f, -1f, Organs.Line(-1f, 0.02f, -0.55f, -0.16f, 0f, -0.2f, 0.55f, -0.16f, 1f, 0.02f)); // round under the bag
        public override string FieldNote => "It feels fast steps near its pool, so walk slowly or crouch. When its throat swells, hit it there: the boom fizzles and it rolls onto its back.";

        public override Resident[] Residents(bool night) => new[] { new Resident(Data, night ? 4 : 5) };

        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            Senses = new SenseProfile
            {
                Vibration = 1f, Hearing = 0.3f, Sight = 0.2f, Smell = 0f,
                VibrationRange = 17f, HearingRange = 0.7f, SightRange = 9f, Fov = 220f, SmellRange = 0f
            },
            Response = AlertResponse.Attack,
            Gain = 1f, Decay = 0.16f, Herd = false, GrazeShare = 0.8f, TellSeconds = 1.1f,
            Modules = { () => new BellowsBehaviour() }
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Second = new Color(0.97f, 0.86f, 0.64f);
            look.Dark = new Color(0.42f, 0.24f, 0.44f);
            look.Limb = new Color(0.74f, 0.36f, 0.32f);
            look.Eye = new Color(1f, 0.85f, 0.3f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / 1.1f;
            Piece(body, LowPoly.Blob(10, 6), new Vector3(0f, 0f, -0.08f) * k, new Vector3(1.42f, 0.98f, 1.5f) * k, look.Main, default, look.Gold).name = "Body";
            Piece(body, LowPoly.Blob(9, 5), new Vector3(0f, -0.17f, 0.03f) * k, new Vector3(1.28f, 0.74f, 1.42f) * k, look.Second);

            // Three pipes, like a bagpipe.
            for (int i = -1; i <= 1; i++)
            {
                Transform pipe = Joint(body, "Pipe", new Vector3(i * 0.3f, 0.32f, -0.3f - Mathf.Abs(i) * 0.08f) * k, new Vector3(-28f, 0f, -i * 16f));
                float length = i == 0 ? 0.62f : 0.46f;
                Piece(pipe, LowPoly.Limb(7, 1.25f), Vector3.zero, new Vector3(0.17f, length, 0.17f) * k, look.Dark);
                Piece(pipe, LowPoly.Prism(7), new Vector3(0f, length + 0.02f, 0f) * k, new Vector3(0.27f, 0.09f, 0.27f) * k, look.Second);
            }

            Transform head = Joint(body, "Head", new Vector3(0f, 0.2f, 0.42f) * k);
            for (int s = -1; s <= 1; s += 2) Piece(head, LowPoly.Blob(7, 5), new Vector3(s * 0.34f, 0.27f, -0.04f) * k, Vector3.one * 0.38f * k, look.Main);
            Eyes(head, new Vector3(0.36f, 0.33f, 0.09f) * k, 0.25f * k, look.Eye);
            Piece(head, LowPoly.Blob(9, 4), new Vector3(0f, -0.03f, 0.1f) * k, new Vector3(1.08f, 0.14f, 0.66f) * k, look.Dark); // a very wide mouth

            var rules = root.gameObject.AddComponent<BellowsRules>();
            rules.Bag = Joint(body, "Throat", new Vector3(0f, -0.14f, 0.5f) * k);
            Piece(rules.Bag, LowPoly.Blob(9, 6), new Vector3(0f, 0f, 0.12f) * k, new Vector3(0.74f, 0.52f, 0.5f) * k, look.Second);
            Weak(model, new Vector3(0f, -0.14f, 0.78f) * k, 0.5f * k, Throat);

            Mesh foot = LowPoly.Blob(6, 3);
            for (int s = -1; s <= 1; s += 2)
            {
                Transform hind = Joint(body, "HipBack", new Vector3(s * 0.52f, -0.1f, -0.42f) * k), front = Joint(body, "HipFront", new Vector3(s * 0.44f, -0.22f, 0.36f) * k);
                model.Rig.AddLeg(hind, 0.55f * k, 0.55f * k, 0.3f * k, look.Limb, new Vector3(s * 0.86f, 0.04f, -0.3f) * k, new Vector3(s * 0.8f, 0.7f, 0.5f), 0, false, foot, new Vector3(0.34f, 0.12f, 0.5f) * k);
                model.Rig.AddLeg(front, 0.3f * k, 0.32f * k, 0.18f * k, look.Limb, new Vector3(s * 0.6f, 0.04f, 0.58f) * k, new Vector3(s, 0.3f, -0.4f), 1, false, foot, new Vector3(0.26f, 0.1f, 0.34f) * k);
            }
            model.Rig.StepHeight = 0.15f * k;
            model.Rig.SwayAmount = 2f;
        }
    }

    /// <summary>
    /// The Bellows out of its pool: it hops, booms, leaps, and hops on to the next pool. The boom is a long, loud wind-up with a
    /// ring; the bag that swells is the way to stop it.
    /// </summary>
    public class BellowsRules : SpeciesRules
    {
        public const int Out = 0, Hidden = 1, Peeking = 2;
        private const int Boom = 0, Leap = 1;
        private const int CastBoom = 1, CastFizzle = 2, CastSplash = 3;

        private const float BoomSeconds = 1.25f, BoomRadius = 6f, BoomPush = 14f, BoomUp = 5.5f, BoomFrom = 5.2f;
        private const float LeapTell = 0.65f, LeapSeconds = 0.45f, LeapFrom = 8.5f, LeapSpeed = 17f, LeapHeight = 1.3f, LeapDamage = 20f, LeapPush = 7f;
        private const float FizzleStun = 3.6f, StunnedDamage = 1.4f, SwollenDamage = 1.2f;
        private const float HideLift = -0.72f, PeekLift = -0.55f, WadeLift = -0.18f;
        private const float HopSeconds = 0.42f, HopHeight = 0.55f, HopPace = 1.7f;
        private const float MoveOnChance = 0.6f, NextPoolWithin = 60f, MoveOnSeconds = 7f;
        private static readonly Color Warning = new Color(1f, 0.70f, 0.32f), Water = new Color(0.55f, 0.95f, 0.95f, 0.7f);

        internal Transform Bag;

        private GameObject ring;
        private float bagSize = 1f, rippleAt;
        private bool onBack;

        // Host
        private float hop, moveOnUntil;
        private int goal = -1;
        private bool leapHit;

        // ---------- every machine ----------

        public override RigPose? Rig => Mode != Out ? RigPose.Hidden : (RigPose?)null;

        public override void Look(float dt)
        {
            bool swelling = Owner.WindingUp && Owner.Move == Boom;
            // It breathes in jerks: every one is a step nearer the bang.
            float share = Owner.TellShare, want = swelling ? 1f + 1.7f * Mathf.Clamp01(share + Mathf.Sin(share * 25f) * 0.05f)
                : Owner.Staggered ? 0.75f : 1f + Mathf.Max(0f, Mathf.Sin(Time.time * 2.2f)) * 0.12f;
            bagSize = Mathf.MoveTowards(bagSize, want, (want > bagSize ? 4f : 9f) * dt);
            Bag.localScale = Vector3.one * bagSize;
            if (WeakPoints.Count > 0 && WeakPoints[0] != null) WeakPoints[0].SizeScale = swelling ? Mathf.Max(1f, bagSize * 0.95f) : 1f;

            if (swelling && ring == null) ring = Fx.GroundRing(Ground(transform.position), BoomRadius, Warning);
            else if (!swelling && ring != null) DropRing();

            bool stunned = Owner.Staggered;
            if (stunned != onBack)
            {
                onBack = stunned;
                foreach (CreatureRig.Leg leg in Owner.Rig.Legs) // on its back the legs wave in the air
                    leg.Hold = stunned ? new Vector3(-leg.RestLocal.x * 0.9f, 1.35f * Owner.SizeScale, leg.RestLocal.z * 1.2f) : (Vector3?)null;
            }
            Owner.Rig.Fold = Owner.Lift > 0.2f ? 0.6f : 0f;

            // Rings on the water give it away before the eyes do.
            if (Mode == Peeking && Time.time >= rippleAt)
            {
                rippleAt = Time.time + 0.55f;
                Particles.Burst(Puff.Goo, Ground(transform.position) + Vector3.up * 0.1f, Vector3.up, 7, Water, 0.8f);
            }
        }

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            if (Owner.Staggered)
            {
                pitch = 0f;
                roll = 180f + Mathf.Sin(Time.time * 7f) * 9f; // rolled over, rocking
            }
            else if (Owner.WindingUp && Owner.Move == Boom) pitch = -16f * Owner.TellShare;
            else if (Owner.WindingUp) { pitch = 12f; offset.y -= 0.14f; } // pressed flat: it is going to leap
            else if (Mode == Hidden) pitch = roll = 0f;
        }

        public override void OnMode(int from, int to)
        {
            if (from != Out && to == Out || to == Hidden && from == Out) Splash(transform.position);
        }

        public override void OnCast(int what, Vector3 at)
        {
            switch (what)
            {
                case CastBoom:
                    GroundWave.Run(Ground(at), 1.2f, BoomRadius, 0.22f, Water);
                    for (int i = 0; i < 10; i++)
                    {
                        Vector3 way = Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward;
                        Particles.Burst(Puff.Dust, at + way + Vector3.up * 0.5f, way, 4, Water, 5f);
                    }
                    break;
                case CastFizzle:
                    Particles.Burst(Puff.Dust, at, Vector3.up, 22, new Color(1f, 0.86f, 0.6f, 0.7f), 2.5f);
                    break;
                case CastSplash:
                    Splash(at);
                    break;
            }
        }

        private static void Splash(Vector3 at) => Particles.Burst(Puff.Goo, Ground(at) + Vector3.up * 0.1f, Vector3.up, 16, Water, 1.4f);

        private static Vector3 Ground(Vector3 p) => new Vector3(p.x, 0.02f, p.z);

        public override void OnDied()
        {
            DropRing();
            Bag.localScale = Vector3.one * 0.8f;
            // Whatever way up it was, the dead body starts on its feet: the cut and the straps expect that.
            Owner.BodyPivot.localRotation = Quaternion.identity;
            Owner.Rig.Fold = 0f;
            foreach (CreatureRig.Leg leg in Owner.Rig.Legs)
            {
                leg.Hold = null;
                leg.StepT = 1f;
                leg.FootWorld = transform.TransformPoint(leg.RestLocal);
            }
            Owner.Rig.Animate(0.01f);
        }

        private void OnDestroy() => DropRing();

        private void DropRing()
        {
            if (ring != null) Destroy(ring);
            ring = null;
        }

        // ---------- host ----------

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (Owner.Striking && Owner.Move == Leap) return false; // the leap has its own arc
            Vector3 v = Owner.Agent != null && Owner.Agent.enabled ? Owner.Agent.velocity : Vector3.zero;
            bool still = Owner.Staggered || Owner.WindingUp || Owner.Striking;
            if (Mode == Out && !still && (v.magnitude > 0.8f || hop > 0f))
            {
                hop += dt / HopSeconds;
                if (hop >= 1f)
                {
                    hop = v.magnitude > 0.8f ? hop - 1f : 0f;
                    Sfx.PlayAt(Sfx.HeavyStep, transform.position, 0.25f);
                    if (Bloomfen.PoolAt(transform.position) >= 0) Cast(CastSplash, transform.position);
                }
                Owner.Lift = Mathf.Sin(hop * Mathf.PI) * HopHeight;
                return false;
            }
            hop = 0f;
            float want = Owner.Staggered ? 0f : Mode == Hidden ? HideLift : Mode == Peeking ? PeekLift : Bloomfen.PoolAt(transform.position) >= 0 ? WadeLift : 0f;
            Owner.Lift = Mathf.MoveTowards(Owner.Lift, want * Owner.SizeScale, (Mode == Out ? 5f : 1.6f) * dt);
            return false;
        }

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            Mode = Out;
            if (goal >= 0)
            {
                Vector3 to = Bloomfen.Pools[goal].Centre;
                if (Time.time < moveOnUntil && Bloomfen.Flat(to, transform.position) > 1.6f)
                {
                    Owner.RulesMove(to, HopPace);
                    return true;
                }
                goal = -1;
            }
            if (ready && distance < BoomFrom && (distance < 2.5f || Random.value < 0.7f))
            {
                Owner.RulesTell(Boom, BoomSeconds * Random.Range(0.95f, 1.2f)); // never quite the same count
                return true;
            }
            if (ready && distance < LeapFrom && Owner.SeesTarget)
            {
                Owner.RulesTell(Leap, LeapTell);
                return true;
            }
            if (distance > 3.2f) Owner.RulesMove(playerPos);
            else
            {
                Owner.RulesStand();
                Owner.RulesFace(playerPos - transform.position);
            }
            return true;
        }

        public override void TellStarted(int move)
        {
            if (move == Boom)
            {
                Sfx.PlayAt(Sfx.Charge, transform.position, 1f);
                Sfx.PlayAt(Sfx.Hiss, transform.position, 0.6f); // air through the pipes
            }
            else Sfx.PlayAt(Sfx.Tell, transform.position, 0.9f);
        }

        public override bool Tracks(int move) => move == Boom; // the throat stays turned to you: that is your chance

        public override void Strike(int move)
        {
            if (move == Leap)
            {
                leapHit = false;
                Sfx.PlayAt(Sfx.Swing, transform.position, 0.8f);
                return;
            }
            Vector3 at = transform.position;
            Owner.RulesBlast(at, BoomRadius, Owner.Data.attackDamage, BoomPush, BoomUp, 0.8f);
            Sfx.PlayAt(Sfx.Roar, at, 0.8f);
            Sfx.PlayAt(Sfx.KickHit, at, 1f);
            Cast(CastBoom, at);
            goal = -1;
            if (Random.value > MoveOnChance) return;
            int here = Bloomfen.PoolAt(at, 2f);
            int next = Bloomfen.NearestPool(at, i => i == here);
            if (next < 0 || Bloomfen.Flat(Bloomfen.Pools[next].Centre, at) > NextPoolWithin) return;
            goal = next;
            moveOnUntil = Time.time + MoveOnSeconds;
        }

        public override bool Attacking(int move, float time, float dt)
        {
            if (move == Boom) return time < 0.25f;
            if (time >= LeapSeconds) return false;
            Owner.Lift = Mathf.Sin(time / LeapSeconds * Mathf.PI) * LeapHeight;
            float speed = Mathf.Min(LeapSpeed, (Bloomfen.Flat(Owner.AimPoint, transform.position) + 1f) / Mathf.Max(0.08f, LeapSeconds - time));
            if (!leapHit) Owner.RulesSlide(Owner.AimDirection, speed, dt);
            if (leapHit) return true;
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null || Bloomfen.Flat(t.Transform.position, transform.position) > Owner.BodyRadius + 0.7f) continue;
                if (t.Transform.position.y - transform.position.y > 1.8f) continue;
                leapHit = true;
                Owner.RulesHit(t, LeapDamage, Owner.AimDirection * LeapPush + Vector3.up * 3f);
            }
            return true;
        }

        public override float RecoverSeconds(int move) => move == Boom ? (goal >= 0 ? 0.6f : 1.6f) : 1.2f;

        public override float DamageFactor(HitInfo hit, HitZone zone) =>
            Owner.Staggered ? StunnedDamage : zone == HitZone.Weak && Owner.WindingUp ? SwollenDamage : 1f;

        public override void OnHit(HitInfo hit, HitZone zone, float damage)
        {
            if (zone != HitZone.Weak || !Owner.WindingUp || Owner.Move != Boom) return;
            Cast(CastFizzle, hit.Point);
            Sfx.PlayAt(Sfx.Squeak, transform.position, 1f);
            Sfx.PlayAt(Sfx.Hiss, transform.position, 1f);
            Owner.RulesStagger(FizzleStun);
        }
    }

    /// <summary>
    /// The Bellows in peace: it has a pool to itself and lies in it up to the eyes. Ripples bring the eyes up; if they go on, it
    /// comes out. From time to time it hops over to another pool, more often at night.
    /// </summary>
    public class BellowsBehaviour : BrainModule
    {
        private const float HomeRadius = 34f, ComesOutWithin = 13f, NearPool = 1.5f, SlowStep = 2.2f;
        private const float RippleGain = 1.6f, SoftGain = 0.35f;
        private const float StayMin = 45f, StayMax = 100f, NightStay = 0.55f, NextPoolWithin = 80f, Alone = 28f;

        /// <summary>The pool that is its own, or -1.</summary>
        public int Pool { get; private set; } = -1;

        private BellowsRules rules;
        private Vector3 spot;
        private float stayUntil, warned;
        private bool started;

        public override void OnAttach() => rules = Creature.Rules as BellowsRules;

        public override void Tick(float dt)
        {
            if (rules == null) return;
            if (!started)
            {
                started = true;
                if (Settle(Bloomfen.NearestPool(Creature.transform.position, Taken)) && Creature.RulesWarp(spot))
                {
                    rules.Mode = BellowsRules.Hidden; // already there when you arrive
                    Creature.Lift = -0.7f * Creature.SizeScale;
                }
            }
            if (Brain.Driver == null && Pool >= 0 && !Creature.Called && !Creature.BrainWantsFight && Creature.BrainInCalmState && Creature.EcoOnNavMesh) Brain.Take(this);
        }

        private bool Taken(int pool)
        {
            foreach (Creature c in Creature.Alive)
                if (c != null && c != Creature && c.Brain != null && c.Brain.Get<BellowsBehaviour>() is BellowsBehaviour other && other.Pool == pool) return true;
            return false;
        }

        private bool Settle(int pool)
        {
            if (pool < 0) return false;
            Pool = pool;
            Bloomfen.Pool p = Bloomfen.Pools[pool];
            float a = (float)Brain.Random.NextDouble() * Mathf.PI * 2f, d = p.Radius * 0.35f * (float)Brain.Random.NextDouble();
            spot = p.Centre + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            Creature.SetHome(p.Centre, HomeRadius);
            stayUntil = Time.time + Mathf.Lerp(StayMin, StayMax, (float)Brain.Random.NextDouble()) * (Brain.Night ? NightStay : 1f);
            return true;
        }

        /// <summary>Its pool is its ear: hurried feet in it or at the edge count for more, soft ones hardly at all.</summary>
        public override float SenseGain(Track track, SenseReading reading)
        {
            ICreatureTarget who = track.Who;
            if (who == null || who.Transform == null || Pool < 0) return 1f;
            if (who.Crouching || who.Speed < SlowStep) return SoftGain;
            return Bloomfen.Flat(who.Transform.position, Bloomfen.Pools[Pool].Centre) < Bloomfen.Pools[Pool].Radius + NearPool ? RippleGain : 1f;
        }

        public override bool Drive(float speed, bool playerOk)
        {
            if (Creature.Called)
            {
                Stop();
                return false;
            }
            if (Creature.EcoDistance(spot) > 1.3f)
            {
                rules.Mode = BellowsRules.Out;
                warned = 0f;
                Creature.EcoMove(spot, speed * 1.1f);
                return true;
            }

            Track focus = Brain.Awareness.Focus;
            if (Brain.Awareness.Stage == AwareStage.Unaware || focus == null)
            {
                rules.Mode = BellowsRules.Hidden;
                warned = 0f;
                Creature.EcoStand(false);
                if (Time.time > stayUntil) MoveHouse();
                return true;
            }

            // The eyes come up and turn to the ripples: the warning.
            rules.Mode = BellowsRules.Peeking;
            warned += Time.deltaTime;
            Creature.EcoTell(focus.LastKnown, true);
            ICreatureTarget who = focus.Who;
            if (who == null || who.Transform == null || !who.Alive || Creature.EcoDistance(who.Transform.position) > ComesOutWithin) return true;
            if (!Brain.Awareness.Exempt && (Brain.Awareness.Stage != AwareStage.Alert || warned < Mathf.Max(Awareness.MinTell, Brain.Awareness.TellNeeded))) return true;
            Brain.Awareness.ServeTell("its eyes came up");
            Stop();
            Creature.RulesFight(who);
            return false;
        }

        private void MoveHouse()
        {
            stayUntil = Time.time + 20f;
            foreach (ICreatureTarget t in Targets.All)
                if (t != null && t.Alive && t.Transform != null && Creature.EcoDistance(t.Transform.position) < Alone) return; // it doesn't show itself with somebody about
            int from = Pool;
            int next = Bloomfen.NearestPool(Creature.transform.position, i => i == from || Taken(i) || Brain.Random.NextDouble() < 0.35);
            if (next >= 0 && Creature.EcoDistance(Bloomfen.Pools[next].Centre) < NextPoolWithin) Settle(next);
        }

        private void Stop()
        {
            warned = 0f;
            rules.Mode = BellowsRules.Out;
            // It fights its way from pool to pool: the nearest free one is home afterwards.
            Brain.Release(this);
        }

        public override void OnStage(AwareStage from, AwareStage to)
        {
            if (to != AwareStage.Unaware || Brain.Driver == this || rules == null) return;
            int near = Bloomfen.NearestPool(Creature.transform.position, Taken);
            if (near >= 0 && near != Pool) Settle(near);
        }

        public override void Interrupt()
        {
            if (Brain.Driver == this) Stop();
        }

        public override void OnHurt(ICreatureTarget by, Vector3 at) => Interrupt();

        public override string Describe() => $"bellows: pool {Pool}, mode {rules?.Mode}, warned {warned:0.0} s, stays {Mathf.Max(0f, stayUntil - Time.time):0} s";
    }
}
