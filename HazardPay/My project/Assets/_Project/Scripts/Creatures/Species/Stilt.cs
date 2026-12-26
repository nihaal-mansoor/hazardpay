using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// A small body on two enormous legs, with a collar of petals: standing still it could be one more flower. From up there it sees
    /// you long before you see it, but never what is right under it. A stab in the knee brings it down to you.
    /// </summary>
    public class Stilt : SpeciesKit
    {
        /// <summary>Height of its body, hips and knees above its feet.</summary>
        private const float BodyHeight = 3.95f, HipHeight = 3.75f, Thigh = 2.4f, Shin = 1.55f;
        /// <summary>What its senses and the map take for its height: its eyes look out over the bell flowers, not over the big stalks.</summary>
        private const float SightHeight = 3.2f;
        private static readonly Color Knee = new Color(1f, 0.62f, 0.4f);

        public override string Name => "Stilt";
        public override int Region => 2;
        public override bool Boss => false;

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(85f, 26f, 5.4f, new Vector3(1f, SightHeight, 1.7f), new Color(0.88f, 0.84f, 0.95f), 50);
            c.staggerDamage = 1000f; // only its knees bring it down
            c.attackRange = 4f;
            c.silhouette = "Two thin legs as tall as a house, a tiny body with a collar of petals, a long yellow beak";
            c.attackTell = "One leg swings up and back before it kicks, wide and hard";
            c.dayBehaviour = "Paces from pool to pool and fishes";
            c.nightBehaviour = "Fishes; sees less far";
            return c;
        }

        public override float MassKg => 120f;
        public override string[] OrganNames => new[] { "Fishing Crop", "Spring Tendon", "Petal Gland", "Skylark Lung", "Long Marrow", "Pearl Eye" };
        public override CutPattern Cut => Organs.Pattern(0.4f, 1f, Organs.Line(-1f, -0.14f, -0.35f, -0.02f, 0.35f, 0.02f, 1f, 0.16f)); // one long slant
        public override string FieldNote => "It sees far, but not straight down. Sneak up from behind, get right under it and stab a knee: it folds up and its body comes down to you.";

        public override Resident[] Residents(bool night) => new[] { new Resident(Data, night ? 4 : 5) };

        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            Senses = new SenseProfile
            {
                Sight = 1f, Hearing = 0.25f, Smell = 0f, Vibration = 0.1f,
                SightRange = 46f, Fov = 250f, HearingRange = 0.6f, SmellRange = 0f, VibrationRange = 6f
            },
            Response = AlertResponse.Flee,
            Gain = 0.75f, Decay = 0.12f, Herd = true, HerdRadius = 22f, GrazeShare = 0.5f, TellSeconds = 1.1f, DownwindBias = 0.2f,
            Modules = { () => new StiltBehaviour() }
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Second = new Color(0.94f, 0.52f, 0.54f);
            look.Dark = new Color(0.40f, 0.29f, 0.58f);
            look.Limb = new Color(0.33f, 0.24f, 0.46f);
            look.Bone = new Color(0.98f, 0.74f, 0.30f);
            look.Eye = new Color(0.12f, 0.08f, 0.16f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / SightHeight;
            Vector3 V(float x, float y, float z) => new Vector3(x, y - SightHeight * 0.5f, z) * k; // heights above its feet

            Piece(body, LowPoly.Blob(9, 6), V(0f, BodyHeight, 0f), new Vector3(0.92f, 0.85f, 1.45f) * k, look.Main, default, look.Gold).name = "Body";
            Piece(body, LowPoly.Limb(7, 0.1f), V(0f, BodyHeight + 0.05f, -0.45f), new Vector3(0.5f, 1.1f, 0.22f) * k, look.Dark, new Vector3(-68f, 0f, 0f)); // a short tail

            var rules = root.gameObject.AddComponent<StiltRules>();
            rules.Scale = k;
            rules.Neck = Joint(body, "Neck", V(0f, BodyHeight + 0.12f, 0.5f), new Vector3(StiltRules.NeckUp, 0f, 0f));
            Piece(rules.Neck, OldIslandShape.Crown(), new Vector3(0f, 0.12f, 0f) * k, Vector3.one * 1.15f * k, look.Second); // the collar
            Piece(rules.Neck, LowPoly.Limb(7, 0.7f), Vector3.zero, new Vector3(0.3f, 1.65f, 0.3f) * k, look.Main);
            Transform head = Joint(rules.Neck, "Head", new Vector3(0f, 1.68f, 0f) * k, new Vector3(-StiltRules.NeckUp, 0f, 0f));
            Piece(head, LowPoly.Blob(8, 5), Vector3.zero, new Vector3(0.44f, 0.42f, 0.54f) * k, look.Main);
            Piece(head, LowPoly.Limb(6, 0.08f), new Vector3(0f, -0.03f, 0.18f) * k, new Vector3(0.2f, 1.05f, 0.2f) * k, look.Bone, new Vector3(98f, 0f, 0f));
            Piece(head, LowPoly.Limb(5, 0.15f), new Vector3(0f, 0.12f, -0.12f) * k, new Vector3(0.12f, 0.55f, 0.12f) * k, look.Dark, new Vector3(-55f, 0f, 0f));
            Eyes(head, new Vector3(0.17f, 0.07f, 0.13f) * k, 0.14f * k, look.Eye);
            model.Rig.Head = head;
            model.Rig.SwayAmount = 9f;

            Mesh foot = LowPoly.Blob(6, 3);
            for (int s = -1; s <= 1; s += 2)
            {
                Transform hip = Joint(body, "Hip", V(s * 0.3f, HipHeight, -0.05f));
                model.Rig.AddLeg(hip, Thigh * k, Shin * k, 0.2f * k, look.Limb, new Vector3(s * 0.5f, 0.05f, 0f) * k, new Vector3(0f, 0f, -1f), s > 0 ? 0 : 1, false,
                    foot, new Vector3(0.42f, 0.1f, 0.6f) * k);
                Weak(model, V(s * 0.45f, 1.5f, -0.2f), 0.56f * k, Knee, true); // the rules keep it on the knee
            }
            model.Rig.StepHeight = 0.55f * k;
            model.Rig.StepDuration = 0.42f;
            model.Rig.StepThreshold = 0.8f * k;
        }
    }

    /// <summary>The Stilt awake: one or two wide kicks for anybody who comes close in front of it, then long strides away. Hit in the knee it folds up.</summary>
    public class StiltRules : SpeciesRules
    {
        public const int Walking = 0, Fishing = 1;
        private const int KickLeft = 2, KickRight = 3;

        /// <summary>It neither sees nor kicks anybody closer than this.</summary>
        public const float Blind = 3.5f;
        public const float KickFrom = 5.6f;
        public const float NeckUp = 22f;

        private const float KickReach = 6f, KickInner = 2.6f, KickAngle = 75f, KickTell = 0.9f, KickPush = 12f, KickSwing = 0.28f;
        private const float DownSeconds = 4.5f, DownByShot = 3f, DownLift = -2.95f, KneeDamage = 0.45f, DownDamage = 1.25f;
        private const float FishLift = -0.95f, FleePace = 1.55f, SafeDistance = 24f, LeaveSeconds = 7f, StandOffSeconds = 2.5f, HardShot = 30f, UpAgainSeconds = 2f;

        internal Transform Neck;
        internal float Scale = 1f;

        private float neckAngle = NeckUp;

        // Host
        private int kicks;
        private float leaving, facing, downUntil;

        /// <summary>Sent in by the behaviour when somebody walked up to it.</summary>
        public void ReadyToKick(int times)
        {
            kicks = times;
            leaving = facing = 0f;
        }

        // ---------- every machine ----------

        public override void OnBuilt()
        {
            // The box and the capsule start at its feet; its body is up there. Between the legs there is only air and two knees.
            var up = new Vector3(0f, 3.95f * Scale, 0f);
            var box = GetComponent<BoxCollider>();
            box.size = new Vector3(1.05f, 1f, 1.6f) * Scale;
            box.center = up;
            if (Owner.Solid is CapsuleCollider c)
            {
                c.direction = 2;
                c.radius = 0.4f * Scale;
                c.height = 1.4f * Scale;
                c.center = up;
            }
            if (Owner.Variant != CreatureVariant.Armored) return;
            // The armoured kind gets its plates at half its height, which here is thin air: bring them up to its back.
            foreach (Transform part in Owner.BodyPivot)
            {
                bool plate = part.GetComponent<ArmorPlate>() != null;
                if (!plate && !part.name.StartsWith("dome")) continue;
                part.localPosition = new Vector3(0f, (3.95f - 1.6f + (plate ? 0.5f : 0.1f)) * Scale, 0f);
                if (!plate) part.localScale = new Vector3(part.localScale.x * 1.15f, 0.9f * Scale, part.localScale.z);
            }
        }

        public override void Look(float dt)
        {
            List<CreatureRig.Leg> legs = Owner.Rig.Legs;
            bool tell = Owner.WindingUp && Owner.Move == 0, kick = Owner.Striking && Owner.Move == 0;
            for (int i = 0; i < legs.Count; i++)
            {
                float side = i == 0 ? -1f : 1f;
                bool swings = (tell || kick) && i == (Mode == KickRight ? 1 : 0);
                // Down: the feet slide out in front and the knees stick up on either side of the body, not into the ground.
                legs[i].PoleLocal = Owner.Staggered ? new Vector3(side * 0.3f, 1f, -0.3f) : Vector3.back;
                if (Owner.Staggered) legs[i].Hold = new Vector3(side * 1.6f, 0.05f, 1.9f) * Scale;
                else if (!swings) legs[i].Hold = null;
                else
                {
                    Vector3 back = new Vector3(side * 1.5f, 2.5f, -1.5f), wide = new Vector3(side * 2.4f, 1.3f, 2.2f), across = new Vector3(-side * 2.2f, 1.5f, 2.6f);
                    float t = kick ? Mathf.Clamp01(Owner.StateTime / KickSwing) : 0f;
                    Vector3 at = tell ? Vector3.Lerp(new Vector3(side * 0.5f, 0f, 0f), back, Owner.TellShare * 2f) : t < 0.5f ? Vector3.Lerp(back, wide, t * 2f) : Vector3.Lerp(wide, across, t * 2f - 1f);
                    legs[i].Hold = at * Scale;
                }
                if (i < WeakPoints.Count && WeakPoints[i] != null && legs[i].Lower != null) WeakPoints[i].transform.position = legs[i].Lower.position;
            }

            float want = Owner.Staggered ? 70f : tell ? 5f : Mode == Fishing ? (Pecking ? 140f : 118f) : NeckUp + Mathf.Sin(Time.time * 0.7f) * 5f;
            neckAngle = Mathf.MoveTowards(neckAngle, want, (Mode == Fishing && Pecking ? 260f : 120f) * dt);
            Neck.localRotation = Quaternion.Euler(neckAngle, 0f, 0f);
        }

        /// <summary>It stares at the water, then stabs down.</summary>
        private bool Pecking => Mathf.Repeat(ModeTime, 3.1f) > 2.55f;

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            if (Owner.Staggered) { pitch = 6f; roll = Mathf.Sin(Time.time * 6f) * 6f; }
            else if (Owner.WindingUp) { pitch = -9f * Owner.TellShare; roll = (Mode == KickRight ? 8f : -8f) * Owner.TellShare; }
            else if (Owner.Striking) pitch = 10f;
            else if (Mode == Fishing) pitch = Pecking ? 20f : 12f;
        }

        public override void OnDied()
        {
            // Everything folds up, so that what lies there is a body and not two poles.
            Owner.BodyPivot.localRotation = Quaternion.identity;
            Owner.BodyPivot.localPosition += Vector3.down * 1.5f * Scale;
            Neck.localRotation = Quaternion.Euler(95f, 0f, 0f);
            Owner.Rig.Head = Neck; // the whole neck goes limp, not just the head
            foreach (CreatureRig.Leg leg in Owner.Rig.Legs)
            {
                float side = Mathf.Sign(leg.RestLocal.x);
                Vector3 back = transform.TransformDirection(new Vector3(side * 0.2f, -0.3f, -1f).normalized), forth = transform.TransformDirection(new Vector3(side * 0.05f, -0.12f, 1f).normalized);
                Vector3 hip = leg.Hip.position, knee = hip + back * leg.UpperLength;
                Lay(leg.Upper, hip, back);
                Lay(leg.Lower, knee, forth);
                if (leg.Foot != null) leg.Foot.SetPositionAndRotation(knee + forth * leg.LowerLength, transform.rotation);
            }
        }

        private void Lay(Transform segment, Vector3 from, Vector3 along) =>
            segment.SetPositionAndRotation(from, Quaternion.LookRotation(along, transform.up) * Quaternion.Euler(90f, 0f, 0f));

        // ---------- host ----------

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (Mode == Fishing && (Owner.Fighting || Owner.Staggered)) Mode = Walking;
            float want = Owner.Staggered && Time.time < downUntil ? DownLift : Mode == Fishing ? FishLift + (Pecking ? -0.55f : 0f) : 0f;
            Owner.Lift = Mathf.MoveTowards(Owner.Lift, want * Scale, (Owner.Staggered ? 8f : 2.6f) * dt);
            return false;
        }

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            Vector3 to = playerPos - transform.position;
            to.y = 0f;
            if (kicks > 0)
            {
                facing += Time.deltaTime;
                if (distance < Blind || distance > KickFrom + 2f || facing > StandOffSeconds) kicks = 0; // lost sight of them, or they thought better of it
                else
                {
                    Owner.RulesStand();
                    Owner.RulesFace(to, 220f);
                    if (ready && distance < KickFrom && Vector3.Angle(transform.forward, to) < 45f)
                    {
                        kicks--;
                        facing = 0f;
                        Owner.RulesTell(0, KickTell * Random.Range(0.9f, 1.15f));
                    }
                    return true;
                }
            }
            leaving += Time.deltaTime;
            Vector3 away = distance < Blind || to.sqrMagnitude < 0.01f ? transform.forward : -to.normalized;
            Owner.RulesMove(transform.position + away * 14f, FleePace);
            if (distance > SafeDistance || leaving > LeaveSeconds)
            {
                leaving = 0f;
                Owner.RulesGiveUp(2f);
            }
            return true;
        }

        public override void TellStarted(int move)
        {
            Mode = Random.value < 0.5f ? KickLeft : KickRight;
            Sfx.PlayAt(Sfx.Tell, transform.position, 1f);
            Sfx.PlayAt(Sfx.Hiss, transform.position, 0.7f);
        }

        public override void Strike(int move)
        {
            Sfx.PlayAt(Sfx.Swing, transform.position, 1f);
            Vector3 across = transform.right * (Mode == KickRight ? -0.5f : 0.5f);
            bool hit = false;
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null) continue;
                Vector3 to = t.Transform.position - transform.position;
                float up = to.y;
                to.y = 0f;
                if (to.magnitude > KickReach * Scale || to.magnitude < KickInner * Scale || up > 2.5f || Vector3.Angle(transform.forward, to) > KickAngle) continue;
                Owner.RulesHit(t, Owner.Data.attackDamage, (to.normalized + across).normalized * KickPush + Vector3.up * 4f, 0.7f);
                hit = true;
            }
            if (hit) Sfx.PlayAt(Sfx.KickHit, transform.position, 1f);
        }

        public override bool Attacking(int move, float time, float dt)
        {
            if (time < KickSwing) Owner.RulesSlide(Owner.AimDirection, 4f, dt); // it steps into the kick
            return time < KickSwing + 0.12f;
        }

        public override float RecoverSeconds(int move)
        {
            Mode = Walking;
            return 0.8f;
        }

        public override float DamageFactor(HitInfo hit, HitZone zone) => zone == HitZone.Weak ? KneeDamage : Owner.Staggered ? DownDamage : 1f;

        public override void OnHit(HitInfo hit, HitZone zone, float damage)
        {
            bool hard = hit.Melee || hit.Damage >= HardShot; // a small bullet only stings
            if (zone != HitZone.Weak || !hard || Owner.Staggered || Time.time < downUntil + UpAgainSeconds) return;
            float seconds = hit.Melee ? DownSeconds : DownByShot;
            downUntil = Time.time + seconds - 0.5f; // it is getting up before it can walk again
            kicks = 0;
            leaving = 0f;
            Mode = Walking;
            Sfx.PlayAt(Sfx.Crack, transform.position, 1f);
            Owner.RulesStagger(seconds);
        }
    }

    /// <summary>
    /// The Stilt in peace: it paces from pool to pool and fishes. It can't see what is under it. It leaves as soon as something
    /// bothers it, and kicks whoever walks up to its front all the same.
    /// </summary>
    public class StiltBehaviour : BrainModule
    {
        private const float FishMin = 9f, FishMax = 20f, NextPoolWithin = 95f, Pace = 0.42f, WalkPatience = 60f;
        private const float KickAgain = 7f, TwoKicks = 0.4f, ForgetPerSecond = 0.25f;

        private StiltRules rules;
        private int pool = -1;
        private Vector3 spot;
        private float fishUntil, walkSince, nextKick;
        private bool fishing;

        public override void OnAttach() => rules = Creature.Rules as StiltRules;

        private bool Under(ICreatureTarget who) =>
            who != null && who.Transform != null && Creature.EcoDistance(who.Transform.position) < StiltRules.Blind * Creature.SizeScale;

        public override float SenseGain(Track track, SenseReading reading)
        {
            if (!Under(track.Who)) return 1f;
            track.Level = Mathf.MoveTowards(track.Level, 0f, ForgetPerSecond * Time.deltaTime); // gone from view: soon forgotten
            return 0f;
        }

        /// <summary>Somebody brushing past its shins is a reed, as far as it knows.</summary>
        public override bool IgnoresTouch(ICreatureTarget who) => Under(who);

        public override void Tick(float dt)
        {
            if (rules == null || Creature.Called || Creature.BrainWantsFight || !Creature.BrainInCalmState || !Creature.EcoOnNavMesh) return;
            if (KickSomebody()) return;
            if (Brain.Driver == null && Brain.Awareness.Stage == AwareStage.Unaware && Bloomfen.Pools.Count > 0) Brain.Take(this);
        }

        private bool KickSomebody()
        {
            if (Time.time < nextKick || Brain.Awareness.Stage != AwareStage.Alert || !Brain.Awareness.MayStrike) return false;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null || Under(t) || Creature.EcoDistance(t.Transform.position) > StiltRules.KickFrom * Creature.SizeScale) continue;
                Track track = Brain.Awareness.Get(t, false);
                if (track == null || Time.time - track.LastSensed > 0.6f) continue;
                nextKick = Time.time + KickAgain;
                Stop();
                rules.ReadyToKick(Brain.Random.NextDouble() < TwoKicks ? 2 : 1);
                Creature.RulesFight(t);
                return true;
            }
            return false;
        }

        public override void Score(ActionScores scores)
        {
            // It doesn't go and look what that was: it goes.
            if (Brain.Awareness.Stage != AwareStage.Suspicious || scores[BrainAction.Investigate] <= 0f) return;
            scores[BrainAction.Flee] = Mathf.Max(scores[BrainAction.Flee], scores[BrainAction.Investigate]);
            scores[BrainAction.Investigate] = 0f;
        }

        public override bool Drive(float speed, bool playerOk)
        {
            if (Creature.Called || Brain.Awareness.Stage != AwareStage.Unaware)
            {
                Stop();
                return false;
            }
            if (pool < 0 || !fishing && Time.time - walkSince > WalkPatience) NextPool();
            if (pool < 0)
            {
                Stop();
                return false;
            }
            if (!fishing)
            {
                Creature.EcoMove(spot, speed * Pace);
                if (Creature.EcoDistance(spot) > 1.4f) return true;
                fishing = true;
                fishUntil = Time.time + Mathf.Lerp(FishMin, FishMax, (float)Brain.Random.NextDouble());
            }
            Creature.EcoStand(false);
            Creature.RulesFace(Bloomfen.Pools[pool].Centre - Creature.transform.position, 60f);
            rules.Mode = StiltRules.Fishing;
            if (Time.time > fishUntil) NextPool();
            return true;
        }

        private void NextPool()
        {
            rules.Mode = StiltRules.Walking;
            fishing = false;
            walkSince = Time.time;
            int from = pool;
            int next = Bloomfen.NearestPool(Creature.transform.position, i => i == from || Brain.Random.NextDouble() < 0.5);
            if (next >= 0 && from >= 0 && Creature.EcoDistance(Bloomfen.Pools[next].Centre) > NextPoolWithin) next = from; // back to another side of the same one
            pool = next;
            if (pool < 0) return;
            Bloomfen.Pool p = Bloomfen.Pools[pool];
            float a = (float)Brain.Random.NextDouble() * Mathf.PI * 2f, d = p.Radius * 0.8f; // its feet in the shallow edge
            spot = p.Centre + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
            Creature.SetHome(p.Centre, 60f);
        }

        private void Stop()
        {
            fishing = false;
            walkSince = Time.time;
            if (rules != null && rules.Mode == StiltRules.Fishing) rules.Mode = StiltRules.Walking;
            Brain.Release(this);
        }

        public override void Interrupt()
        {
            if (Brain.Driver == this) Stop();
        }

        public override void OnHurt(ICreatureTarget by, Vector3 at) => Interrupt();

        public override string Describe() => $"stilt: pool {pool}, {(fishing ? "fishing" : "walking")}{(Brain.Driver == this ? "" : " (not driving)")}";
    }
}
