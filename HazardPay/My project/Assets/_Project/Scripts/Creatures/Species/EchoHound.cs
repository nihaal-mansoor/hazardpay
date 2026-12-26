using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.World;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Echo Hound: a blind pack hunter with a horn for a head. One calls, a ring of sound runs out over the ground, and whoever
    /// stands in the open is found. Whoever stands still against rock is not there.
    /// </summary>
    public class EchoHound : SpeciesKit
    {
        private const float NominalHeight = 0.95f;
        private const int Petals = 8;

        public override string Name => "Echo Hound";
        public override int Region => 3;
        public override bool Hunter => true;
        public override float MassKg => 60f;
        public override Resident[] Residents(bool night) => new[] { new Resident(Data, 6, pack: true) };

        public override string[] OrganNames => new[] { "Echo Spleen", "Runner's Lung", "Tuning Bone", "Horn Honey", "Silver Throat", "Perfect Note" };
        // A long shallow curve from the chest to the narrow waist.
        public override CutPattern Cut => Organs.Pattern(0.38f, 1f, Organs.Line(-1f, 0.1f, -0.5f, 0.2f, 0f, 0.1f, 0.5f, -0.08f, 1f, -0.12f));
        public override string FieldNote => "It is blind and hunts by its own echo. When one calls, stand still against rock. If one comes sniffing, stab it.";

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(100f, 18f, 4.4f, new Vector3(0.7f, NominalHeight, 1.9f), new Color(0.93f, 0.88f, 0.75f), 35);
            c.attackRange = 1.8f;
            c.attackCooldown = 1.6f;
            c.tellDuration = 0.65f;
            c.staggerDamage = 45f;
            c.silhouette = "Long, low and thin like a greyhound, with a big open horn where its face should be.";
            c.dayBehaviour = "Trots through the canyons in packs of three and calls now and then.";
            c.nightBehaviour = "Calls more often, and goes for bodies left lying about.";
            c.attackTell = "It lifts its head and the horn opens wide: then the ring comes. Before a leap it drops low.";
            return c;
        }

        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            // Hearing is all it has, and its rules decide what counts; the trace of smell only leads it to an open body.
            Senses = new SenseProfile
            {
                Hearing = 1f, Sight = 0f, Smell = 0.05f, Vibration = 0f,
                SightRange = 0.1f, Fov = 10f, HearingRange = 0.9f, SmellRange = 0.5f, VibrationRange = 0.1f
            },
            Response = AlertResponse.Attack,
            Gain = 1f, Decay = 0.12f, Herd = false, GrazeShare = 0.15f, TellSeconds = 1f,
            CarryKg = 70f,
            Modules = { () => new Scavenger(), () => new PackTrot() }
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Main = new Color(0.94f, 0.90f, 0.78f);
            look.Second = new Color(0.13f, 0.44f, 0.50f);
            look.Dark = new Color(0.07f, 0.12f, 0.20f);
            look.Limb = new Color(0.10f, 0.34f, 0.40f);
            look.Bone = new Color(1f, 0.83f, 0.42f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / NominalHeight;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * k;
            var rules = root.gameObject.AddComponent<EchoHoundRules>();
            rules.Scale = k;

            // Deep chest, narrow waist, small hips.
            Piece(body, LowPoly.Blob(9, 6), V(0f, 0.06f, 0.26f), V(0.36f, 0.48f, 0.82f), look.Main, default, look.Gold).name = "Body";
            Piece(body, LowPoly.Blob(8, 5), V(0f, 0.13f, -0.2f), V(0.24f, 0.27f, 0.7f), look.Main, new Vector3(-6f, 0f, 0f));
            Piece(body, LowPoly.Blob(8, 5), V(0f, 0.1f, -0.5f), V(0.29f, 0.34f, 0.42f), look.Main);
            for (int i = 0; i < 3; i++) // dark bands over the back
                Piece(body, LowPoly.Blob(8, 4), V(0f, 0.17f - i * 0.004f, 0.3f - i * 0.27f), V(0.31f - i * 0.045f, 0.3f - i * 0.045f, 0.1f), look.Second);

            // The neck carries a horn that opens forward: eight petals round a dark throat.
            Transform neck = Joint(body, "Neck", V(0f, 0.16f, 0.56f));
            rules.Neck = neck;
            Piece(neck, LowPoly.Limb(7, 0.75f), V(0f, -0.03f, -0.06f), V(0.24f, 0.36f, 0.24f), look.Main, new Vector3(52f, 0f, 0f));
            Transform head = Joint(neck, "Head", V(0f, 0.16f, 0.2f));
            Piece(head, LowPoly.Blob(8, 5), V(0f, 0f, 0.05f), V(0.3f, 0.3f, 0.34f), look.Second);
            Piece(head, LowPoly.Blob(9, 4), V(0f, 0f, 0.17f), V(0.25f, 0.25f, 0.12f), look.Dark);
            Mesh petal = LowPoly.Limb(4, 1.75f);
            for (int i = 0; i < Petals; i++)
            {
                Transform around = Joint(head, "Around", V(0f, 0f, 0.1f), new Vector3(0f, 0f, i * 360f / Petals));
                Transform hinge = Joint(around, "Petal", V(0f, 0.115f, 0f));
                Piece(hinge, petal, Vector3.zero, V(0.15f, 0.42f, 0.05f), i % 2 == 0 ? look.Second : look.Bone, default, look.Gold && i % 2 == 1);
                rules.Petals.Add(hinge);
            }
            model.Rig.Head = head;

            Transform tail = Joint(body, "Tail", V(0f, 0.15f, -0.66f), new Vector3(-62f, 0f, 0f));
            for (int i = 0; i < 4; i++)
            {
                float w = 0.075f - i * 0.013f;
                Piece(tail, LowPoly.Limb(5, 0.8f), Vector3.zero, V(w, 0.27f, w), i % 2 == 0 ? look.Main : look.Second);
                rules.Tail.Add(tail);
                if (i < 3) tail = Joint(tail, "TailTip", V(0f, 0.25f, 0f));
            }

            for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                Transform hip = Joint(body, "Hip", V(s * 0.13f, 0.02f, f > 0 ? 0.42f : -0.5f));
                model.Rig.AddLeg(hip, 0.27f * k, 0.29f * k, 0.105f * k, look.Limb, V(s * 0.17f, 0f, f > 0 ? 0.46f : -0.56f), new Vector3(0f, 0.1f, f > 0 ? -1f : 1f),
                    s * f > 0 ? 0 : 1, false, LowPoly.Blob(6, 3), V(0.12f, 0.07f, 0.19f));
            }
            model.Rig.StepHeight = 0.16f * k;
            model.Rig.StepDuration = 0.12f;
            model.Rig.StepThreshold = 0.32f * k;
            model.Rig.SwayAmount = 7f;
            model.Rig.OnSlopes = true;

            Weak(model, V(0f, 0.32f, 0.98f), 0.24f * k, new Color(1f, 0.72f, 0.3f));
        }
    }

    /// <summary>What the hounds of one pack share: whose turn it is to call, and where the last echo came from. Host only.</summary>
    public class EchoPack
    {
        public const float RingRange = 25f, RingSpeed = 15f;

        public float NextCall, EchoAt = -99f, NextLunge;
        public Vector3 Echo;
        /// <summary>The hound that leapt last: the next leap comes from somebody else.</summary>
        public Creature LastLunge;
        public bool Ringing;
        public Vector3 RingFrom;
        public float RingRadius;
        public readonly List<ICreatureTarget> Passed = new List<ICreatureTarget>();
        public ICreatureTarget Hiding;
        public bool FoundSomebody;

        public float EchoAge => Time.time - EchoAt;

        public void Hear(Vector3 at)
        {
            Echo = at;
            EchoAt = Time.time;
        }
    }

    public class EchoHoundRules : SpeciesRules
    {
        // What Mode means.
        private const int Run = 0, Call = 1, Sniff = 2;
        private const int CastRing = 0, CastFound = 1, CastHidden = 2;
        private const int MoveLeap = 0;

        private const float CallWindUp = 0.95f, CallSeconds = 1.6f;
        private const float CallGapFightMin = 5f, CallGapFightMax = 7f, CallGapCalmMin = 8f, CallGapCalmMax = 12f;
        private const float EchoFresh = 7f, SprintHeard = 9f, StepHeard = 2.4f, Bumped = 1.5f, LoudNoise = 20f, NoiseReach = 45f;
        private const float LeapFrom = 6.5f, LeapSpeed = 11f, LeapGap = 1.15f, FlankDegrees = 55f, FlankMetres = 5f;
        private const float RockReach = 1.5f, StillSpeed = 0.5f;
        private const float SniffDistance = 1.7f, SniffSeconds = 3.6f, SniffPace = 0.4f, SniffWalk = 9f, SniffCalmChance = 0.6f;
        private const float SniffStab = 4f;
        private static readonly Color ringColour = new Color(0.65f, 0.97f, 1f);
        private static readonly Collider[] near = new Collider[24];

        internal float Scale = 1f;
        internal Transform Neck;
        internal readonly List<Transform> Petals = new List<Transform>(), Tail = new List<Transform>();

        private EchoPack pack;
        private Vector3 searchAt, sniffAt;
        private ICreatureTarget sniffed;
        private float nextSearch, sniffTime, noticed, flare, bow;
        private bool called;

        // ---------- every machine ----------

        public override void OnBuilt()
        {
            WeakPoints[0].transform.SetParent(Neck.Find("Head"), true); // the soft spot sits in the throat of the horn
            if (IsHost) Noise.Made += OnNoise;
        }

        private void OnDisable() => Noise.Made -= OnNoise;

        public override RigPose? Rig => Mode == Sniff ? RigPose.Move : (RigPose?)null;

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            if (Mode == Call) pitch = -20f * Mathf.Clamp01(ModeTime / 0.4f);
            else if (Mode == Sniff) { pitch = 9f; offset.y = -0.05f * Scale; }
            else if (Owner.WindingUp) { pitch = 12f; offset.y = -0.13f * Scale; } // down on its elbows before the leap
            else if (Owner.Striking) pitch = -12f;
        }

        public override void Look(float dt)
        {
            float open = Mode == Call ? 0.35f + 0.65f * Mathf.Clamp01(ModeTime / CallWindUp) : Owner.WindingUp ? 0.7f : Owner.Staggered ? 0.5f : 0f;
            flare = Mathf.MoveTowards(flare, open, dt * 4f);
            float hum = flare > 0.9f ? Mathf.Sin(Time.time * 45f) * 3f : 0f;
            for (int i = 0; i < Petals.Count; i++)
                Petals[i].localRotation = Quaternion.Euler(90f - Mathf.Lerp(20f, 64f, flare) - hum - Mathf.Sin(Time.time * 1.7f + i) * 2f, 0f, 0f);

            bow = Mathf.MoveTowards(bow, Mode == Sniff ? 1f : 0f, dt * 2.5f);
            float sniffle = bow * (Mathf.Sin(Time.time * 9f) * 5f);
            Neck.localRotation = Quaternion.Euler(bow * 48f + sniffle, bow * Mathf.Sin(Time.time * 2.1f) * 16f, 0f);

            float speed = Mode == Call ? 1f : 3.5f;
            for (int i = 0; i < Tail.Count; i++)
                Tail[i].localRotation = Quaternion.Euler(i == 0 ? (Mode == Call ? -30f : -68f) : -9f, 0f, Mathf.Sin(Time.time * speed - i * 0.8f) * 11f);

            WeakPoints[0].SetExposed(flare > 0.45f);
        }

        public override void OnCast(int what, Vector3 at)
        {
            switch (what)
            {
                case CastRing:
                    EchoRing.Send(at, EchoPack.RingRange, EchoPack.RingSpeed, ringColour);
                    Sfx.PlayAtLocal(Sfx.Siren, at, 0.55f);
                    Sfx.PlayAtLocal(Sfx.Ping, at, 1f);
                    break;
                case CastFound:
                    EchoRing.Send(at, 2.6f, 5f, new Color(1f, 0.55f, 0.25f));
                    Sfx.PlayAtLocal(Sfx.Ping, at, 1f);
                    Sfx.PlayAtLocal(Sfx.Tell, at, 0.7f);
                    break;
                case CastHidden: // the ring washed over them: a dull thud, nothing more
                    Particles.Burst(Puff.Dust, at + Vector3.up * 0.3f, Vector3.up, 4);
                    Sfx.PlayAtLocal(Sfx.HeavyStep, at, 0.5f);
                    break;
            }
        }

        public override void OnDied()
        {
            Noise.Made -= OnNoise;
            Transform pivot = Owner.BodyPivot;
            pivot.localPosition = new Vector3(0f, 0.24f * Scale, 0f);
            pivot.localRotation = Quaternion.identity;
            Neck.localRotation = Quaternion.Euler(34f, 24f, 0f);
            RollingShell.SplayLegs(Owner, 1f);
        }

        // ---------- host: the pack ----------

        private EchoPack Mates()
        {
            if (pack != null) return pack;
            if (Owner.Pack != null)
                foreach (Creature c in Owner.Pack.Members)
                    if (c != null && c.Rules is EchoHoundRules r && r.pack != null) return pack = r.pack;
            return pack = new EchoPack { NextCall = Time.time + Random.Range(2f, CallGapCalmMax) };
        }

        private IEnumerable<EchoHoundRules> Hounds()
        {
            if (Owner.Pack == null || !Owner.Pack.Members.Contains(Owner)) { yield return this; yield break; }
            foreach (Creature c in Owner.Pack.Members)
                if (c != null && !c.IsDead && c.Rules is EchoHoundRules r) yield return r;
        }

        private bool First
        {
            get
            {
                foreach (EchoHoundRules r in Hounds()) return r == this;
                return true;
            }
        }

        /// <summary>Its hands are full: carrying off a body, stunned, in the middle of a leap.</summary>
        private bool Busy => Mode != Run || Owner.Staggered || Owner.WindingUp || Owner.Striking || Owner.Trapped
            || Owner.Brain != null && Owner.Brain.Driver is Scavenger;

        private void PackTick(float dt)
        {
            if (pack.Ringing) RingTick(dt);
            if (Time.time < pack.NextCall) return;
            bool fighting = false, sniffing = false;
            var free = new List<EchoHoundRules>();
            foreach (EchoHoundRules r in Hounds())
            {
                fighting |= r.Owner.Fighting;
                sniffing |= r.Mode == Sniff;
                if (!r.Busy) free.Add(r);
            }
            if (sniffing || free.Count == 0 || Owner.NearestContractor(70f) == null)
            {
                pack.NextCall = Time.time + 1.5f;
                return;
            }
            pack.NextCall = Time.time + CallSeconds + (fighting ? Random.Range(CallGapFightMin, CallGapFightMax) : Random.Range(CallGapCalmMin, CallGapCalmMax));
            EchoHoundRules caller = free[Random.Range(0, free.Count)];
            caller.called = false;
            caller.Mode = Call;
            Sfx.PlayAt(Sfx.Charge, caller.transform.position, 0.6f);
        }

        private void SendRing()
        {
            pack.Ringing = true;
            pack.RingFrom = Owner.transform.position;
            pack.RingRadius = 0f;
            pack.Passed.Clear();
            pack.Hiding = null;
            pack.FoundSomebody = false;
            Cast(CastRing, pack.RingFrom);
        }

        /// <summary>The ring runs out; it asks everybody it passes one question: do you stand out from the rock?</summary>
        private void RingTick(float dt)
        {
            pack.RingRadius += EchoPack.RingSpeed * dt;
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (t == null || !t.Alive || t.Transform == null || pack.Passed.Contains(t)) continue;
                Vector3 at = t.Transform.position;
                if (Senses.Flat(at - pack.RingFrom) > Mathf.Min(pack.RingRadius, EchoPack.RingRange)) continue;
                pack.Passed.Add(t);
                if (GameManager.Instance.Ship.Contains(at)) continue;
                if (Hidden(t))
                {
                    pack.Hiding = t;
                    Cast(CastHidden, at);
                }
                else
                {
                    pack.FoundSomebody = true;
                    Cast(CastFound, at);
                    Found(t);
                }
            }
            if (pack.RingRadius < EchoPack.RingRange) return;
            pack.Ringing = false;
            if (!pack.FoundSomebody && pack.Hiding != null) SendSniffer(pack.Hiding);
        }

        private bool Hidden(ICreatureTarget t)
        {
            Vector3 at = t.Transform.position;
            // Behind a rock or a hill: the ring's echo never reached them.
            if (!Senses.Clear(Owner, pack.RingFrom + Vector3.up * 1.1f, at + Vector3.up * 0.9f, t)) return true;
            return AgainstRock(t);
        }

        private static bool AgainstRock(ICreatureTarget t)
        {
            Vector3 at = t.Transform.position;
            if (t.Speed > StillSpeed && !t.Crouching) return false;
            int n = Physics.OverlapSphereNonAlloc(at + Vector3.up * 0.9f, RockReach, near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!(near[i] is MeshCollider) && Slopes.IsRock(near[i])) return true;
            // A steep rise of the ground is rock too.
            float here = Land.Height(at.x, at.z);
            for (int i = 0; i < 12; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (RockReach + 0.3f);
                if (Land.Height(at.x + d.x, at.z + d.z) - here > 1.1f) return true;
            }
            return false;
        }

        /// <summary>Somebody was found: the whole pack knows the spot (not where they go from there).</summary>
        private void Found(ICreatureTarget t)
        {
            Vector3 at = t.Transform.position;
            pack.Hear(at);
            foreach (EchoHoundRules r in Hounds())
            {
                if (r.Owner.Brain == null || r.Owner.Brain.Driver is Scavenger || r.Owner.Called) continue;
                r.EndSniff();
                Awareness a = r.Owner.Brain.Awareness;
                a.Raise(a.Get(t), 1f, at);
                a.ServeTell("the call"); // the call and the ring were the warning
                r.Owner.RulesFight(t);
            }
        }

        private void SendSniffer(ICreatureTarget t)
        {
            EchoHoundRules best = null;
            float nearest = 30f;
            bool hunting = false;
            foreach (EchoHoundRules r in Hounds())
            {
                hunting |= r.Owner.Fighting;
                float d = r.Owner.EcoDistance(t.Transform.position);
                if (r.Busy || r.Owner.Called || d >= nearest) continue;
                nearest = d;
                best = r;
            }
            if (best == null || !hunting && Random.value > SniffCalmChance) return;
            best.sniffed = t;
            best.sniffAt = t.Transform.position;
            best.sniffTime = best.noticed = 0f;
            best.Mode = Sniff;
            pack.EchoAt = -99f;
        }

        private void OnNoise(Vector3 at, float radius)
        {
            // Shots and engines need no call.
            if (radius < LoudNoise || Owner == null || Owner.IsDead || !Owner.Fighting) return;
            if (Owner.EcoDistance(at) < Mathf.Min(radius, NoiseReach)) Mates().Hear(at);
        }

        // ---------- host: one hound ----------

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            Mates();
            if (First) PackTick(dt);
            if (Mode != Run && Owner.Staggered) Mode = Run;
            switch (Mode)
            {
                case Call:
                    Owner.RulesStand();
                    if (Owner.Fighting) Owner.RulesFace((pack.EchoAge < EchoFresh ? pack.Echo : searchAt) - Owner.transform.position, 120f);
                    if (!called && ModeTime >= CallWindUp)
                    {
                        called = true;
                        SendRing();
                    }
                    if (ModeTime >= CallSeconds) Mode = Run;
                    return true;
                case Sniff:
                    SniffTick(dt);
                    return true;
            }
            if (Owner.Fighting) Listen();
            return false;
        }

        /// <summary>Close by, running feet need no call either, nor does somebody it bumps into.</summary>
        private void Listen()
        {
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null) continue;
                float d = Owner.EcoDistance(t.Transform.position);
                if (t.Sprinting && t.Speed > 1f && d < SprintHeard || !t.Crouching && t.Speed > 1f && d < StepHeard || !t.Crouching && d < Bumped && !AgainstRock(t)) pack.Hear(t.Transform.position);
            }
        }

        /// <summary>It was fooled, but something smells odd: nose down, slowly, right up to the rock.</summary>
        private void SniffTick(float dt)
        {
            bool there = sniffed != null && sniffed.Alive && sniffed.Transform != null;
            Vector3 me = Owner.transform.position;
            if (!there || ModeTime > SniffWalk + SniffSeconds) { LeaveSniff(); return; }

            float far = Owner.EcoDistance(sniffed.Transform.position);
            if (far < 5f && (sniffed.Speed > StillSpeed && !sniffed.Crouching || sniffed.Speed > 1.5f)) noticed += dt; else noticed = Mathf.Max(0f, noticed - dt);
            if (noticed > 0.3f)
            {
                EndSniff();
                Cast(CastFound, sniffed.Transform.position);
                Found(sniffed);
                return;
            }
            float reach = Owner.EcoDistance(sniffAt);
            if (sniffTime <= 0f && reach > Owner.BodyRadius + SniffDistance)
            {
                Owner.RulesMove(sniffAt, reach > 7f ? 0.9f : SniffPace);
                return;
            }
            if (sniffTime <= 0f) Sfx.PlayAt(Sfx.Hiss, me, 0.35f);
            sniffTime += dt;
            Owner.RulesStand();
            Owner.RulesFace(sniffAt - me, 90f);
            if (sniffTime > SniffSeconds) LeaveSniff();
        }

        private void EndSniff()
        {
            if (Mode == Sniff) Mode = Run;
        }

        private void LeaveSniff()
        {
            EndSniff();
            Vector3 away = Owner.transform.position - sniffAt;
            away.y = 0f;
            searchAt = Owner.transform.position + (away.sqrMagnitude > 0.1f ? away.normalized : -Owner.transform.forward) * 11f;
            nextSearch = Time.time + 4f;
            pack.NextCall = Mathf.Max(pack.NextCall, Time.time + 3f);
        }

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            Vector3 me = Owner.transform.position;
            if (pack.EchoAge > EchoFresh)
            {
                Search(distance > 22f && Owner.IsHunter ? playerPos : (Vector3?)null); // one that follows a lure keeps to its trail
                return true;
            }

            float far = Owner.EcoDistance(pack.Echo);
            bool alone = true;
            foreach (EchoHoundRules r in Hounds()) alone &= r == this;
            bool myTurn = alone || pack.LastLunge != Owner || Time.time > pack.NextLunge + LeapGap * 1.5f;
            if (ready && myTurn && Time.time >= pack.NextLunge && far < LeapFrom && Owner.Target != null
                && Senses.Clear(Owner, me + Vector3.up * 0.7f, pack.Echo + Vector3.up * 0.7f, Owner.Target) && AttackTokens.TryTake(Owner, Owner.Target))
            {
                pack.NextLunge = Time.time + LeapGap;
                pack.LastLunge = Owner;
                Owner.RulesTell(MoveLeap, Random.Range(0.6f, 0.8f));
                return true;
            }
            if (far < 1.6f) // right on the spot and nobody there
            {
                pack.EchoAt = -99f;
                return true;
            }
            // From two sides: each hound heads for its own flank first.
            Vector3 goal = pack.Echo;
            if (far > LeapFrom * 0.8f || !myTurn)
            {
                Vector3 from = me - pack.Echo;
                from.y = 0f;
                int i = 0;
                foreach (EchoHoundRules r in Hounds()) { if (r == this) break; i++; }
                float side = i % 2 == 0 ? 1f : -1f;
                goal += Quaternion.Euler(0f, side * FlankDegrees * Mathf.Clamp01((far - 3f) / 12f), 0f) * from.normalized * FlankMetres;
                if (Senses.Flat(goal - me) < 1f)
                {
                    Owner.RulesStand();
                    Owner.RulesFace(pack.Echo - me);
                    return true;
                }
            }
            Owner.RulesMove(goal, 1.3f);
            return true;
        }

        /// <summary>Between calls it noses about where the last echo came from.</summary>
        private void Search(Vector3? trail)
        {
            if (Time.time >= nextSearch || Owner.EcoDistance(searchAt) < 1.5f)
            {
                nextSearch = Time.time + Random.Range(2.5f, 4.5f);
                Vector3 centre = trail ?? (pack.Echo != Vector3.zero ? pack.Echo : Owner.transform.position);
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(4f, 9f);
                searchAt = centre + new Vector3(o.x, 0f, o.y);
            }
            Owner.RulesMove(searchAt, trail.HasValue ? 1f : 0.55f);
        }

        public override void TellStarted(int move)
        {
            Vector3 to = pack.Echo - Owner.transform.position; // at the echo, not at whoever made it
            to.y = 0f;
            if (to.sqrMagnitude > 0.1f) Owner.AimDirection = to.normalized;
            Sfx.PlayAt(Sfx.Tell, Owner.transform.position, 1f);
        }

        public override void Strike(int move)
        {
            leapt = false;
            leapMetres = Mathf.Clamp(Owner.EcoDistance(pack.Echo) + 1.3f, 3f, LeapFrom + 1.3f);
            Sfx.PlayAt(Sfx.Swing, Owner.transform.position, 1f);
        }

        private bool leapt;
        private float leapMetres;

        public override bool Attacking(int move, float time, float dt)
        {
            if (time * LeapSpeed > leapMetres || Slopes.Move(Owner, Owner.AimDirection, LeapSpeed, dt)) return false;
            if (leapt) return true;
            foreach (ICreatureTarget t in Targets.All.ToArray())
            {
                if (!Slopes.Touches(Owner, t, 1.35f, 1.6f)) continue;
                leapt = true;
                pack.Hear(t.Transform.position);
                Owner.RulesHit(t, Owner.Data.attackDamage, Owner.AimDirection * 3f + Slopes.Aside(Owner.transform.position, Owner.AimDirection, t) * 2f + Vector3.up * 1.5f, 0.4f);
                return true;
            }
            return true;
        }

        public override float RecoverSeconds(int move) => leapt ? 0.7f : 1.1f;

        public override float DamageFactor(HitInfo hit, HitZone zone)
        {
            if (Mode != Sniff || !hit.Melee || zone == HitZone.Armor) return 1f;
            bool deepAlready = Vector3.Angle(Owner.transform.forward, hit.Direction) < 60f;
            return deepAlready ? SniffStab / Content.Knife.backstabMultiplier : SniffStab;
        }

        public override void OnHit(HitInfo hit, HitZone zone, float damage)
        {
            if (Owner.Target != null && Owner.Target.Transform != null) Mates().Hear(Owner.Target.Transform.position);
            EndSniff();
        }
    }

    /// <summary>A pack trots together: whoever falls behind the first one catches up.</summary>
    public class PackTrot : BrainModule
    {
        private const float TooFar = 10f, CloseEnough = 4.5f;
        private Vector2 place;

        public override void OnAttach() => place = Random.insideUnitCircle.normalized * 3f;

        /// <summary>Blind, and used to noise: only running feet close by wake it up without a call.</summary>
        public override float SenseGain(Track track, SenseReading reading) =>
            track.Who != null && track.Who.Transform != null && track.Who.Sprinting && Creature.EcoDistance(track.Who.Transform.position) < 9f ? 1f : 0f;

        private Creature Lead
        {
            get
            {
                if (Creature.Pack == null) return null;
                foreach (Creature c in Creature.Pack.Members)
                    if (c != null && !c.IsDead) return c;
                return null;
            }
        }

        public override void Tick(float dt)
        {
            if (Brain.Driver != null || Creature.Called || Creature.BrainWantsFight || !Creature.BrainInCalmState || Brain.Awareness.Stage != AwareStage.Unaware) return;
            Creature lead = Lead;
            if (lead != null && lead != Creature && !lead.BrainWantsFight && Creature.EcoDistance(lead.transform.position) > TooFar) Brain.Take(this);
        }

        public override bool Drive(float speed, bool playerOk)
        {
            Creature lead = Lead;
            if (lead == null || lead == Creature || Creature.Called || Creature.EcoDistance(lead.transform.position) < CloseEnough)
            {
                Interrupt();
                return false;
            }
            Creature.EcoMove(lead.transform.position + new Vector3(place.x, 0f, place.y), speed * 0.75f);
            return true;
        }

        public override void OnStage(AwareStage from, AwareStage to)
        {
            if (to != AwareStage.Unaware) Interrupt();
        }

        public override void Interrupt()
        {
            if (Brain.Driver == this) Brain.Release(this);
        }
    }
}
