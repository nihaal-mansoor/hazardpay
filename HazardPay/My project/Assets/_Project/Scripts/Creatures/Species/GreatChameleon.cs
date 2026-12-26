using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The Great Chameleon: five metres of lizard that hunts you. It circles in the colour of the ground, stands still when you look at
    /// it, and strikes from behind. Its skin gives every attack away: red it jumps, purple the tongue, blue teeth or tail. Hurt badly
    /// it runs off to heal, and then you hunt it. Only in the fight test (<see cref="FightTest"/>).
    /// </summary>
    public class GreatChameleon : SpeciesKit
    {
        public const float BaseHealth = 340f;

        public override string Name => "Great Chameleon";
        public override int Region => 1;
        public override float MassKg => 380f;
        public override Vector3 CarcassBox => new Vector3(1.5f, 1f, 3.6f);
        public override string[] OrganNames => new[] { "Great liver", "Coiled tongue", "Colour sac", "Turret eye", "Mirror node", "Prism heart" };
        public override string FieldNote => "Keep your eyes on it: it won't strike from behind while you do. Red skin means it jumps.";

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(BaseHealth, 34f, 5.2f, new Vector3(1.5f, 1.4f, 5f), new Color(0.42f, 0.55f, 0.28f), 0);
            c.attackRange = 2f;
            c.staggerDamage = 150f;
            c.rareVariantChance = 0f;
            c.silhouette = "Long and low, a curled tail, eyes on turrets; the colour of the ground";
            c.attackTell = "Its skin turns red, purple or blue";
            return c;
        }

        public override void Colours(ref CreatureLook look)
        {
            look.Main = new Color(0.20f, 0.50f, 0.42f);
            look.Dark = new Color(0.13f, 0.28f, 0.33f);
            look.Second = new Color(0.86f, 0.72f, 0.38f);
            look.Limb = new Color(0.17f, 0.40f, 0.38f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            CreatureModels.Chameleon(model, root, body, size, look);
            root.gameObject.AddComponent<GreatChameleonRules>().Skin = root.GetComponent<ChameleonBody>();
        }
    }

    public class GreatChameleonRules : SpeciesRules
    {
        // What Mode means.
        public const int Stalk = 0, Fight = 1, Slip = 2, Lair = 3, Intro = 4, Gloat = 5;
        // Its moves.
        public const int Pounce = 0, Tongue = 1, Tail = 2, Snap = 3;

        // ---------- tuning ----------
        private const float PounceDamage = 34f, SnapDamage = 22f, TailDamage = 18f, BiteDamage = 28f;
        private const float PounceSpeed = 17f, PounceMax = 13.5f, PounceMin = 5f;
        private const float TongueReach = 15f, TongueSpeed = 42f, PullSpeed = 9f, PullSeconds = 1.6f;
        private const float TailReach = 4.1f, TailJump = 0.75f;
        private const float LairAt = 0.3f, LairHealsTo = 0.55f, LairHealPerSecond = 0.03f;
        private const float StareAngle = 14f, StareSeconds = 2.2f;

        private static readonly Color Red = new Color(1f, 0.16f, 0.06f), Purple = new Color(0.72f, 0.16f, 1f), Blue = new Color(0.25f, 0.75f, 1f);

        internal ChameleonBody Skin;

        private AudioSource voice;
        private Vector3 spot, preyVelocity, preyWas, dir, lastDrip, lastStep;
        private float stalkFor, stared, nextSpot, nextMove, nextBreath, speed, flight, leaveLairAt, warn;
        private float tongueOut, tongueStop, latchedAt;
        private int chain, side = 1, lastMove = -1, sameMoves;
        private bool roared, blowDone, feint, feinted, laired, retracting, preyKnown;
        private ICreatureTarget caught;
        private Transform tongue, tongueTip;

        private float HealthShare => Owner.Health / Owner.MaximumHealth;
        private bool Angry => HealthShare < 0.5f;
        private float Tempo => FightTest.Tempo * (Angry ? 0.9f : 1f);
        private static FightTest.Temper Nature => FightTest.Nature;

        // ---------- looks ----------

        public override void OnBuilt()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f;
            voice.minDistance = 5f;
            voice.maxDistance = 70f;
            voice.dopplerLevel = 0f;
            lastDrip = lastStep = transform.position;
            Mode = Intro;
        }

        private void Say(AudioClip clip, float volume) => voice.PlayOneShot(clip, volume * Settings.EffectsVolume);

        private static Color ColourOf(int move) => move == Pounce ? Red : move == Tongue ? Purple : Blue;

        public override void Look(float dt)
        {
            bool attacking = Owner.WindingUp || Owner.Striking;
            float want = Owner.WindingUp ? Mathf.Lerp(0.55f, 1f, Owner.TellShare * 2f) : Owner.Striking ? 1f : 0f;
            warn = Mathf.MoveTowards(warn, want, dt * (want > warn ? 7f : 2.5f));
            if (attacking) Skin.WarnColour = ColourOf(Owner.Move);
            else if (Mode == Intro && ModeTime < IntroShow)
            {
                warn = 1f;
                Skin.WarnColour = Color.HSVToRGB(Mathf.Repeat(ModeTime * 0.9f, 1f), 0.8f, 1f);
            }
            Skin.Warn = warn;

            // The more it is hurt, the worse it hides.
            float best = Mathf.Lerp(0.72f, 1f, HealthShare / 0.7f);
            Skin.Hide = attacking || Owner.Staggered ? 0f
                : Mode == Stalk ? Mathf.Min(best, Skin.Speed > 0.4f ? 0.86f : 1f)
                : Mode == Lair ? Mathf.Min(best, 0.8f)
                : Mode == Slip ? (ModeTime > 0.7f ? 0.85f : 0.1f)
                : Mode == Intro ? (ModeTime > IntroShow ? 1f : 0f) : 0.1f;

            Skin.Rig.Fold = Owner.Move == Pounce && Owner.Striking ? 1f : 0f;

            Vector3 at = transform.position;
            if ((at - lastStep).sqrMagnitude > 1.7f * 1.7f)
            {
                lastStep = at;
                if (!Owner.Striking) Say(Sfx.HeavyStep, Mode == Stalk ? 0.4f : 0.7f);
            }
            if (Time.time > nextBreath && !attacking)
            {
                nextBreath = Time.time + (Mode == Lair ? 1.5f : Random.Range(2.6f, 4.4f));
                Say(Sfx.Breath, Mode == Lair ? 0.8f : 0.5f);
            }
            if (HealthShare < 0.65f && (at - lastDrip).sqrMagnitude > (Mode == Lair ? 1.2f : 2.4f) * (Mode == Lair ? 1.2f : 2.4f))
            {
                lastDrip = at;
                Blood.Drip(at + Vector3.up * 0.3f, "Great Chameleon", Mode == Lair ? 0.3f : 0.18f);
            }
            DrawTongue();
        }

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            float t = Owner.TellShare;
            if (Owner.WindingUp)
                switch (Owner.Move)
                {
                    case Pounce: // down on its belly, its hips wiggling like a cat's
                        pitch = 7f * t;
                        roll = t > 0.35f ? Mathf.Sin(Owner.StateTime * 26f) * 5f : 0f;
                        offset.y = -0.3f * t;
                        break;
                    case Tongue: // head up, throat open
                        pitch = -17f * Mathf.Min(1f, t * 2f);
                        break;
                    case Tail:
                        roll = Mathf.Sin(Owner.StateTime * 24f) * 8f;
                        offset.y = -0.12f * t;
                        break;
                    default:
                        pitch = -8f * t;
                        offset.z = -0.45f * t;
                        break;
                }
            else if (Owner.Striking && Owner.Move == Pounce) pitch = Mathf.Lerp(-24f, 20f, Owner.StateTime / Mathf.Max(0.1f, flight));
        }

        public override void OnDied()
        {
            RollUpTongue();
            FightTest.Instance?.AnimalDied(Owner);
        }

        private void OnDestroy() => RollUpTongue();

        private void RollUpTongue()
        {
            LetGo();
            if (tongue != null) Destroy(tongue.gameObject);
            if (tongueTip != null) Destroy(tongueTip.gameObject);
        }

        // ---------- what it does ----------

        private float IntroShow => FightTest.FightsPlayed <= 1 ? 1.9f : 1.1f;

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            FollowPrey(dt);
            if (Owner.Lift != 0f && !(Owner.Striking && Owner.Move == Pounce)) Owner.Lift = Mathf.MoveTowards(Owner.Lift, 0f, 9f * dt);
            if (caught != null && (!Owner.Striking || !playerOk)) LetGo();

            if (Owner.WindingUp && feint && Owner.TellShare > 0.6f) // it only pretended
            {
                feint = false;
                feinted = true;
                Owner.RulesRecover(0.05f);
                side = Random.value < 0.5f ? -1 : 1;
                nextMove = Time.time + Random.Range(0.35f, 0.7f);
                return false;
            }
            if (Owner.WindingUp || Owner.Striking || Owner.Staggered || Owner.Recovering) return false;

            if (!playerOk)
            {
                Mode = Gloat;
                Vector3 body = Owner.Target != null && Owner.Target.Transform != null ? Owner.Target.Transform.position : transform.position;
                if (Owner.EcoDistance(body) > 3.2f) Owner.RulesMove(body, 0.5f);
                else Owner.RulesStand();
                return true;
            }
            if (!Owner.Fighting) Owner.RulesFight(Owner.NearestContractor());
            if (Owner.Target == null || Owner.Target.Transform == null) return true;

            if (!laired && Mode != Intro && HealthShare < LairAt) GoToLair();
            switch (Mode)
            {
                case Intro: IntroTick(); break;
                case Stalk: StalkTick(dt, distance); break;
                case Slip: SlipTick(); break;
                case Lair: LairTick(dt, distance); break;
                case Gloat: Mode = Stalk; break;
                default: FightTick(dt, distance); break;
            }
            return true;
        }

        private void FollowPrey(float dt)
        {
            ICreatureTarget t = Owner.Target;
            if (t == null || t.Transform == null) { preyKnown = false; return; }
            Vector3 p = t.Transform.position;
            if (preyKnown && dt > 0f) preyVelocity = Vector3.Lerp(preyVelocity, Flat(p - preyWas) / dt, Mathf.Min(1f, dt * 9f));
            preyWas = p;
            preyKnown = true;
        }

        /// <summary>It shows itself once, in every colour, and fades away before your eyes.</summary>
        private void IntroTick()
        {
            Owner.RulesStand();
            Owner.RulesFace(Prey - transform.position, 200f);
            if (!roared && ModeTime > 0.25f)
            {
                roared = true;
                Say(Sfx.Roar, 1f);
                Slopes.Shake(transform.position, 40f, 0.5f);
            }
            if (ModeTime > IntroShow + 1.3f) StartStalk();
        }

        private void StartStalk()
        {
            Mode = Stalk;
            stared = 0f;
            nextSpot = 0f;
            stalkFor = Random.Range(Nature.StalkMin, Nature.StalkMax) * (Angry ? 0.75f : 1f);
            side = Random.value < 0.5f ? -1 : 1;
        }

        /// <summary>
        /// Round you in the colour of the ground, closer and closer. It stands still while you look its way. It strikes when you have
        /// turned your back or its patience runs out; stare at it and it comes from the front, where you can see it.
        /// </summary>
        private void StalkTick(float dt, float distance)
        {
            float off = Vector3.Angle(Owner.Target.ViewForward, transform.position + Vector3.up * 0.7f - Owner.Target.EyePosition);
            bool seen = off < StareAngle && Owner.SeesTarget;
            stared = seen ? stared + dt : Mathf.Max(0f, stared - dt * 1.5f);

            bool behind = off > 100f && distance < 13f && ModeTime > stalkFor * 0.45f;
            if (ModeTime > stalkFor || behind || stared > StareSeconds && distance < 17f)
            {
                StartFight(0f);
                return;
            }
            if (seen && distance > 6f)
            {
                Owner.RulesStand();
                nextSpot = 0f;
                return;
            }
            if (Time.time > nextSpot || Owner.EcoDistance(spot) < 1.6f)
            {
                nextSpot = Time.time + 2.5f;
                if (Random.value < 0.2f) side = -side;
                float ring = Mathf.Lerp(17f, 9f, ModeTime / Mathf.Max(1f, stalkFor));
                Vector3 round = Quaternion.Euler(0f, side * Random.Range(35f, 70f), 0f) * Flat(transform.position - Prey).normalized;
                if (!OnGround(Prey + round * ring, out spot)) side = -side;
            }
            Owner.RulesMove(spot, 0.8f);
        }

        private void StartFight(float wait)
        {
            Mode = Fight;
            chain = Random.Range(Nature.ChainMin, Nature.ChainMax + 1) + (Angry ? 1 : 0);
            nextMove = Time.time + wait;
            feinted = false;
        }

        private void FightTick(float dt, float distance)
        {
            if (chain <= 0) { SlipAway(); return; }
            if (ModeTime > 14f && distance > PounceMax) { SlipAway(); return; } // you outran it
            if (Time.time < nextMove) { Prowl(dt, distance); return; }

            int move = Choose(distance);
            if (move < 0) { Owner.RulesMove(Prey, 1.35f); return; }
            sameMoves = move == lastMove ? sameMoves + 1 : 0;
            lastMove = move;
            feint = move == Pounce && !feinted && (Angry || FightTest.Streak > 0) && Random.value < Nature.Feint;
            if (!feint) chain--;

            Owner.RulesStand();
            bool unseen = Vector3.Angle(Owner.Target.ViewForward, transform.position - Prey) > 70f;
            float tell = move == Pounce ? 0.8f : move == Tongue ? 0.85f : move == Tail ? 0.6f : 0.5f;
            Owner.RulesTell(move, tell * Tempo + (unseen ? 0.25f : 0f)); // you need the time to turn round
        }

        /// <summary>The move for this distance, or -1: get closer (or round the rock) first.</summary>
        private int Choose(float distance)
        {
            float angle = Vector3.Angle(transform.forward, Prey - transform.position);
            if (distance < 4f) return angle > 75f || Random.value < 0.35f ? Tail : Snap;
            if (!Owner.SeesTarget || distance > PounceMax) return -1;
            if (distance < PounceMin) return Snap;
            bool tongue = distance < TongueReach - 1.5f && Random.value < Nature.TongueShare;
            if (sameMoves >= 1) tongue = lastMove != Tongue; // never the same three times
            return tongue ? Tongue : Pounce;
        }

        /// <summary>Between blows it paces round you with its eyes on you.</summary>
        private void Prowl(float dt, float distance)
        {
            Owner.RulesStand();
            Vector3 to = Flat(Prey - transform.position).normalized;
            Vector3 step = Vector3.Cross(Vector3.up, to) * side + to * (distance > 9f ? 0.7f : distance < 6f ? -0.8f : 0f);
            if (Slopes.Move(Owner, step.normalized, 4.4f, dt)) side = -side;
            Owner.RulesFace(to, 500f);
        }

        private void SlipAway()
        {
            Mode = Slip;
            if (!FightTest.HidingPlace(transform.position, Prey, 12f, 24f, out spot))
                OnGround(transform.position + Flat(transform.position - Prey).normalized * 16f, out spot);
            Say(Sfx.Hiss, 0.6f);
        }

        private void SlipTick()
        {
            Owner.RulesMove(spot, 1.75f);
            if (Owner.EcoDistance(spot) < 2f || ModeTime > 3.4f) StartStalk();
        }

        private void GoToLair()
        {
            laired = true;
            float best = 0f;
            spot = transform.position;
            for (int i = 0; i < 16; i++)
            {
                Vector3 to = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * Random.Range(34f, 42f);
                if (!OnGround(transform.position + to, out Vector3 p)) continue;
                float far = Senses.Flat(p - Prey);
                if (far > best) { best = far; spot = p; }
            }
            Mode = Lair;
            leaveLairAt = Time.time + 40f;
            Say(Sfx.Stagger, 1f);
            Say(Sfx.Roar, 0.5f);
            FightTest.Instance?.Tell("It's badly hurt and running. Follow the blood before it heals.");
        }

        private void LairTick(float dt, float distance)
        {
            bool there = Owner.EcoDistance(spot) < 2.2f;
            if (!there && ModeTime < 9f)
            {
                Owner.RulesMove(spot, 1.9f);
                return;
            }
            Owner.RulesStand();
            Owner.RulesHeal(Owner.MaximumHealth * LairHealPerSecond * dt);
            if (distance < 10f && Owner.SeesTarget) StartFight(0.25f); // cornered
            else if (HealthShare >= LairHealsTo || Time.time > leaveLairAt) StartStalk();
        }

        // ---------- the moves ----------

        public override void TellStarted(int move)
        {
            blowDone = false;
            Say(move == Pounce ? Sfx.Charge : move == Tongue ? Sfx.Tell : Sfx.Hiss, 1f);
            if (move == Pounce) Say(Sfx.Hiss, 0.7f);
        }

        public override bool Tracks(int move)
        {
            if (move == Tail) return false;
            // It aims until just before the end; then the way it goes is fixed.
            if (Owner.TellShare < (move == Tongue ? 0.82f : 0.75f) && Owner.Target != null && Owner.Target.Transform != null)
            {
                Vector3 to = Flat(Prey + preyVelocity * (move == Pounce ? Nature.Lead : move == Tongue ? 0.12f : 0f) - transform.position);
                if (to.sqrMagnitude > 0.1f) Owner.AimDirection = to.normalized;
            }
            return false;
        }

        public override void Strike(int move)
        {
            dir = Owner.AimDirection;
            switch (move)
            {
                case Pounce:
                    float far = Mathf.Clamp(Owner.EcoDistance(Prey) + 1.2f, 4f, PounceMax);
                    flight = Mathf.Clamp(far / PounceSpeed, 0.38f, 0.75f);
                    speed = far / flight;
                    Say(Sfx.Roar, 0.9f);
                    Particles.Burst(Puff.Dust, transform.position, Vector3.up, 10);
                    break;
                case Tongue:
                    tongueOut = 0f;
                    retracting = false;
                    tongueStop = TongueReach;
                    if (Slopes.Blocked(Owner, dir, TongueReach, 0.12f, 0.9f, out Vector3 rock)) tongueStop = Mathf.Max(2f, Senses.Flat(rock - transform.position));
                    Say(Sfx.Swing, 1f);
                    break;
                default:
                    Say(Sfx.Swing, 1f);
                    break;
            }
        }

        public override bool Attacking(int move, float time, float dt)
        {
            switch (move)
            {
                case Pounce: return PounceTick(time, dt);
                case Tongue: return TongueTick(dt);
                case Tail:
                    transform.Rotate(0f, side * 720f * dt, 0f);
                    if (!blowDone && time > 0.08f)
                    {
                        blowDone = true;
                        FightTest.Blow(Tail);
                        if (Owner.RulesBlast(transform.position, TailReach, TailDamage, 9f, 3f, 0.5f, TailJump) > 0) FightTest.Hurt();
                        Particles.Burst(Puff.Dust, transform.position, Vector3.up, 12);
                    }
                    return time < 0.32f;
                default:
                    if (time < 0.2f) Slopes.Move(Owner, dir, 11f, dt);
                    if (!blowDone && Touches(0.9f)) Bite(Snap, SnapDamage, 7f);
                    return time < 0.28f;
            }
        }

        private bool PounceTick(float time, float dt)
        {
            float s = time / flight;
            if (s >= 1f)
            {
                Particles.Burst(Puff.Dust, transform.position, Vector3.up, 12);
                Say(Sfx.KickHit, 0.9f);
                Slopes.Shake(transform.position, 12f, 0.35f);
                return false;
            }
            if (Slopes.Blocked(Owner, dir, 1.9f + speed * dt, 0.45f, 0.9f, out Vector3 rock))
            {
                // Head first into the rock: this is the moment you wanted.
                Particles.Burst(Puff.Dust, rock, -dir, 18, null, 1.6f);
                Particles.Burst(Puff.Sparks, rock, -dir, 8);
                Say(Sfx.KickHit, 1f);
                Say(Sfx.Crack, 0.7f);
                Slopes.Shake(rock, 18f, 0.6f);
                chain = 0;
                FightTest.Count("rocks");
                Owner.RulesStagger(2.8f);
                return true;
            }
            Owner.Lift = Mathf.Sin(s * Mathf.PI) * Mathf.Min(1.4f, speed * flight * 0.12f);
            Slopes.Move(Owner, dir, speed, dt);
            if (!blowDone && Touches(0.95f)) Bite(Pounce, PounceDamage, 9f);
            return true;
        }

        private void Bite(int move, float damage, float push)
        {
            blowDone = true;
            FightTest.Blow(move);
            FightTest.Hurt();
            Say(Sfx.KickHit, 1f);
            Owner.RulesHit(Owner.Target, damage, dir * push + Vector3.up * 3f, 0.8f);
        }

        private bool TongueTick(float dt)
        {
            if (caught != null)
            {
                Vector3 to = Flat(caught.Transform.position - transform.position);
                tongueOut = to.magnitude;
                Owner.RulesFace(to, 500f);
                Pull(caught, -to.normalized * PullSpeed);
                if (tongueOut < 2.9f)
                {
                    LetGo();
                    dir = to.normalized;
                    Bite(Tongue, BiteDamage, 9f);
                    return false;
                }
                if (Time.time - latchedAt < PullSeconds) return true;
                LetGo(); // you held out
                retracting = true;
                return true;
            }
            if (retracting)
            {
                tongueOut -= 34f * dt;
                return tongueOut > 1.5f;
            }
            float before = tongueOut;
            tongueOut += TongueSpeed * dt;
            ICreatureTarget who = Owner.Target;
            if (who != null && who.Alive && who.Transform != null)
            {
                Vector3 to = who.Transform.position - transform.position;
                float along = Vector3.Dot(Flat(to), dir), beside = (Flat(to) - dir * along).magnitude;
                if (beside < 0.6f && along > before - 0.5f && along < Mathf.Min(tongueOut, tongueStop) + 0.3f && to.y < 0.9f)
                {
                    caught = who;
                    latchedAt = Time.time;
                    Say(Sfx.Grab, 1f);
                    who.Shake(0.6f);
                    FightTest.Count("caught");
                    FightTest.Instance?.TellOnce("tongue", "Hit it! It lets go.");
                    return true;
                }
            }
            if (tongueOut >= tongueStop) { tongueOut = tongueStop; retracting = true; }
            return true;
        }

        public override float RecoverSeconds(int move)
        {
            float rest = move == Pounce ? (blowDone ? 0.9f : 1.5f) : move == Tongue ? 1.2f : move == Tail ? 0.8f : blowDone ? 0.7f : 0.95f;
            nextMove = Time.time + rest + Random.Range(0.25f, 0.9f) * Tempo;
            side = Random.value < 0.5f ? -1 : 1;
            return rest;
        }

        // ---------- being hit ----------

        public override float DamageFactor(HitInfo hit, HitZone zone) => Mode == Stalk && !Owner.WindingUp && !Owner.Striking ? 1.6f : 1f;

        public override void OnHit(HitInfo hit, HitZone zone, float damage)
        {
            bool kick = hit.StaggerBonus > 0f;
            if (!hit.Melee && !kick) StickBolt(hit);
            FightTest.Count(kick ? "kicks" : hit.Melee ? "stabs" : "bolts hit");
            if (Owner.Health <= 0f) return;

            if (caught != null)
            {
                LetGo();
                chain = 0;
                Owner.RulesStagger(2f);
            }
            else if (Owner.WindingUp && zone == HitZone.Weak && !kick)
            {
                chain = 0;
                feint = false;
                FightTest.Count("throats");
                Owner.RulesStagger(2.4f);
            }
            else if (Mode == Stalk || Mode == Slip || Mode == Lair && ModeTime > 2f)
            {
                if (Mode == Stalk && !Owner.WindingUp) FightTest.Count("spotted");
                Say(Sfx.Hiss, 1f);
                StartFight(0.8f);
            }
        }

        /// <summary>The bolt stays in it, and a bolt doesn't take the colour of the ground: each one makes it easier to find.</summary>
        private void StickBolt(HitInfo hit)
        {
            var bolt = new GameObject("StuckBolt").transform;
            bolt.SetParent(Owner.BodyPivot, false);
            // The hit box is bigger than the body: the bolt goes in as far as the flank.
            Vector3 local = Owner.BodyPivot.InverseTransformPoint(hit.Point);
            local.x = Mathf.Clamp(local.x, -0.55f, 0.55f);
            local.y = Mathf.Clamp(local.y, -0.25f, 0.35f);
            local.z = Mathf.Clamp(local.z, -0.9f, 1.7f);
            bolt.localPosition = local;
            bolt.rotation = Quaternion.LookRotation(hit.Direction);
            PropKit.Block(bolt, new Vector3(0f, 0f, -0.2f), new Vector3(0.03f, 0.03f, 0.5f), new Color(0.95f, 0.9f, 0.75f));
            PropKit.Block(bolt, new Vector3(0f, 0f, -0.42f), new Vector3(0.1f, 0.02f, 0.12f), PropKit.CompanyOrange);
        }

        // ---------- the tongue ----------

        private static void Pull(ICreatureTarget who, Vector3 velocity)
        {
            if (who is PlayerRefs p) p.Movement.Pull = velocity;
        }

        private void LetGo()
        {
            if (caught == null) return;
            if (caught is PlayerRefs p && p != null) p.Movement.Pull = Vector3.zero;
            caught = null;
        }

        private void DrawTongue()
        {
            bool show = Owner.Striking && Owner.Move == Tongue && tongueOut > 0.5f;
            if (tongue == null)
            {
                if (!show) return;
                tongue = new GameObject("Tongue").transform;
                PropKit.Piece(tongue, LowPoly.Limb(6, 0.7f), Vector3.zero, new Vector3(0.2f, 1f, 0.2f), new Color(0.95f, 0.35f, 0.5f), new Vector3(90f, 0f, 0f));
                tongueTip = PropKit.Piece(null, LowPoly.Blob(7, 4), Vector3.zero, new Vector3(0.42f, 0.34f, 0.5f), new Color(0.85f, 0.18f, 0.35f)).transform;
            }
            tongue.gameObject.SetActive(show);
            tongueTip.gameObject.SetActive(show);
            if (!show) return;
            Vector3 mouth = Skin.Rig.Head.TransformPoint(new Vector3(0f, -0.12f, 0.45f));
            Vector3 tip = caught != null ? caught.Transform.position + Vector3.up * 0.95f : transform.position + dir * Mathf.Max(2.2f, tongueOut) + Vector3.up * 0.9f;
            Vector3 way = tip - mouth;
            if (way.sqrMagnitude < 0.01f) return;
            tongue.SetPositionAndRotation(mouth, Quaternion.LookRotation(way));
            tongue.localScale = new Vector3(1f, 1f, way.magnitude);
            tongueTip.SetPositionAndRotation(tip, tongue.rotation);
        }

        // ---------- helpers ----------

        private Vector3 Prey => Owner.Target != null && Owner.Target.Transform != null ? Owner.Target.Transform.position : transform.position;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Its front half is within reach of the prey (it is long: the distance to its middle says nothing).</summary>
        private bool Touches(float reach)
        {
            ICreatureTarget t = Owner.Target;
            if (t == null || !t.Alive || t.Transform == null) return false;
            Vector3 to = t.Transform.position - transform.position;
            if (to.y > 1.9f + Owner.Lift) return false;
            float along = Mathf.Clamp(Vector3.Dot(Flat(to), transform.forward), 0f, 2f);
            return (Flat(to) - transform.forward * along).magnitude < reach;
        }

        private static bool OnGround(Vector3 want, out Vector3 at)
        {
            want.y = Land.Height(want.x, want.z);
            bool ok = NavMesh.SamplePosition(want, out NavMeshHit hit, 4f, NavMesh.AllAreas);
            at = ok ? hit.position : want;
            return ok;
        }
    }
}
