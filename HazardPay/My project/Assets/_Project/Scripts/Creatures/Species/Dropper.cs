using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// A bell-shaped seed with four thick arms that hangs from a cap on a thread. Light brings it overhead; then it lets itself fall.
    /// Glowing spores trickle down on the spot first. Beside you it lands on its back.
    /// </summary>
    public class Dropper : SpeciesKit
    {
        internal const int ArmCount = 4;
        private const float Nominal = 1.1f;

        public override string Name => "Dropper";
        public override int Region => 5;
        public override bool Hunter => true;

        public override CreatureData MakeData()
        {
            CreatureData c = Stats(200f, 28f, 4.6f, new Vector3(1.3f, 1.1f, 1.3f), new Color(0.26f, 0.60f, 0.56f), 80);
            c.attackRange = 1.2f;
            c.tellDuration = DropperRules.BiteTell;
            c.silhouette = "A teal bell on a thread, four thick arms folded under it";
            c.dayBehaviour = "Hangs under the caps and glides towards lamps, flares and headlights";
            c.nightBehaviour = "The same; lamps draw it from further";
            c.attackTell = "Glowing spores trickle down and the thread creaks, then it falls on that spot";
            return c;
        }

        public override float MassKg => 70f;
        public override string[] OrganNames => new[] { "Bell Jelly", "Thread Coil", "Cling Pad", "Spore Lamp", "Falling Stone", "Moon Seed" };
        public override CutPattern Cut => Organs.Pattern(0.5f, -1f, Organs.Line(-0.9f, 0.14f, -0.3f, -0.08f, -0.1f, 0.1f), Organs.Line(0.1f, -0.1f, 0.3f, 0.08f, 0.9f, -0.14f));
        public override string FieldNote => "Lamps and flares bring it overhead. When glowing spores trickle down, step back: it lands on its back, soft side up.";
        public override Resident[] Residents(bool night) => new[] { new Resident(Data, night ? 5 : 6) };

        public override BrainProfile Brain() => new BrainProfile
        {
            Species = Name,
            Senses = new SenseProfile
            {
                Sight = 1f, Vibration = 0.3f, Hearing = 0.15f, Smell = 0.1f,
                SightRange = 14f, Fov = 360f, HearingRange = 0.5f, SmellRange = 4f, VibrationRange = 6f
            },
            Response = AlertResponse.Ambush, // its rules decide when it drops
            Gain = 0.8f, Decay = 0.15f, Herd = false, GrazeShare = 1f, TellSeconds = 1.05f
        };

        public override void Colours(ref CreatureLook look)
        {
            look.Second = new Color(0.95f, 0.78f, 0.66f); // the soft underside
            look.Dark = new Color(0.12f, 0.27f, 0.33f);
            look.Limb = new Color(0.36f, 0.72f, 0.64f);
            look.Eye = new Color(0.98f, 0.92f, 0.6f);
        }

        public override void BuildBody(CreatureModel model, Transform root, Transform body, Vector3 size, CreatureLook look)
        {
            float k = size.y / Nominal;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * k;

            Piece(body, LowPoly.Dome(11, 4), V(0f, -0.08f, 0f), V(1.2f, 1.4f, 1.2f), look.Main, default, look.Gold).name = "Body";
            Piece(body, LowPoly.Blob(11, 4), V(0f, -0.1f, 0f), V(1.02f, 0.46f, 1.02f), look.Second);
            Piece(body, LowPoly.Limb(7, 0.45f), V(0f, 0.55f, 0f), V(0.36f, 0.3f, 0.36f), look.Dark); // where the thread comes out
            Eyes(body, V(0.2f, 0.1f, 0.55f), 0.13f * k, look.Eye);
            var arms = new Transform[ArmCount];
            var elbows = new Transform[ArmCount];
            for (int i = 0; i < ArmCount; i++)
            {
                Transform turn = Joint(body, "ArmRoot", Quaternion.Euler(0f, 45f + i * 90f, 0f) * V(0f, -0.1f, 0.42f), new Vector3(0f, 45f + i * 90f, 0f));
                arms[i] = Joint(turn, "Arm", Vector3.zero);
                Piece(arms[i], LowPoly.Limb(7, 0.8f), Vector3.zero, V(0.3f, 0.6f, 0.3f), look.Limb, default, look.Gold);
                elbows[i] = Joint(arms[i], "Elbow", V(0f, 0.57f, 0f));
                Piece(elbows[i], LowPoly.Blob(7, 4), Vector3.zero, V(0.27f, 0.27f, 0.27f), look.Limb, default, look.Gold);
                Piece(elbows[i], LowPoly.Limb(7, 0.45f), Vector3.zero, V(0.24f, 0.62f, 0.24f), look.Dark);
            }
            Weak(model, V(0f, -0.3f, 0f), 0.62f * k, new Color(1f, 0.62f, 0.4f));
            var rules = root.gameObject.AddComponent<DropperRules>();
            rules.Arms = arms;
            rules.Elbows = elbows;
        }
    }

    /// <summary>
    /// The Dropper's whole life: hang, glide after light, trickle, fall, lie on its back, scramble, climb. The host runs it through
    /// <see cref="SpeciesRules.Mode"/> and the creature's Lift; every machine draws thread, spores and arms from those.
    /// </summary>
    public class DropperRules : SpeciesRules
    {
        private const int Hanging = 0, Trickling = 1, Falling = 2, OnItsBack = 3, Scrambling = 4, Climbing = 5, ShotDown = 6;
        private const int CastSplat = 1;

        public const float BiteTell = 0.6f;
        private const float HangHeight = 7.8f, ClimbSpeed = 3.6f, FallPull = 26f, TrickleSeconds = 1.2f;
        private const float LampRange = 45f, HeadlightRange = 55f, MarkerRange = 42f, DarkRangeDay = 11f, DarkRangeNight = 6.5f, CrouchShare = 0.5f;
        private const float OverheadWithin = 1.5f, LeadSeconds = 0.8f, GlidePace = 1f, IdlePace = 0.35f;
        private const float SplatRadius = 1.7f, SplatPush = 5f;
        private const float MissStun = 3.2f, HitStun = 1f, ShotStun = 5f, ShotOffAfter = 45f;
        private const float ScrambleSeconds = 5f, ScrambleRange = 9f, BiteDamage = 16f, BiteReach = 0.9f, LungeSpeed = 9f, LungeSeconds = 0.25f;
        private const int DropsBeforeRest = 2;
        private const float RestSeconds = 14f, BetweenDrops = 5f;
        private const float ThreadReach = 14f, ThreadSwing = 7f;

        internal Transform[] Arms, Elbows;

        private Transform thread;
        private ParticleSystem trickle;
        private GameObject ring;
        private Vector3 anchor;
        private float upperAngle, elbowAngle, gait;
        private bool built;

        // Host.
        private float fallSpeed, stunFor, hurtUpThere, nextLook, nextDrop, nextRoost, nextCreak, biteDone;
        private int drops;
        private ICreatureTarget quarry;
        private Vector3 goal, goalBefore, goalPace;
        private bool hasGoal;

        private Vector3 BodyAt => Owner.BodyPivot.position;

        // =====================================================================
        // Every machine
        // =====================================================================

        public override void OnBuilt()
        {
            thread = WalkingTreeShape.Part(transform, "Thread", LowPoly.Limb(4, 1f), Vector3.one * 0.05f, WorldPalette.Instance.Get(new Color(0.85f, 0.82f, 0.95f)));
            trickle = Particles.Make("DropperTrickle", true, transform, 80);
            ParticleSystem.MainModule main = trickle.main;
            main.startLifetime = 1.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
            main.startColor = new Color(1f, 0.85f, 0.45f, 0.9f);
            main.gravityModifier = 0.75f;
            ParticleSystem.ShapeModule shape = trickle.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.4f;
            ParticleSystem.EmissionModule emission = trickle.emission;
            emission.rateOverTime = 45f;
            if (IsHost && !Creature.SilentDeaths)
            {
                Owner.Lift = HangHeight;
                nextDrop = Time.time + 4f;
            }
            anchor = CapAbove();
            built = true;
        }

        private void OnDestroy()
        {
            if (ring != null) Destroy(ring);
        }

        public override void OnMode(int from, int to)
        {
            if (!built) return;
            if (ring != null) Destroy(ring);
            if (to == Trickling)
            {
                Vector3 ground = Point;
                trickle.Play();
                ring = Fx.GroundRing(ground, SplatRadius, new Color(0.95f, 0.8f, 0.4f));
                Sfx.PlayAtLocal(Sfx.Door, ground + Vector3.up * 2f, 0.9f); // the thread creaks
            }
            else trickle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (to == Falling) Sfx.PlayAtLocal(Sfx.Swing, Point + Vector3.up * 2f, 0.8f);
            if (to == ShotDown) Sfx.PlayAtLocal(Sfx.Weak, BodyAt, 1f);
        }

        public override void Look(float dt)
        {
            if (!built) return;
            trickle.transform.position = BodyAt + Vector3.down * 0.3f;

            bool hung = Mode == Hanging || Mode == Trickling || Mode == Climbing;
            if (thread.gameObject.activeSelf != hung) thread.gameObject.SetActive(hung);
            if (hung)
            {
                anchor = Vector3.MoveTowards(anchor, CapAbove(), ThreadSwing * dt); // it swings from cap to cap
                Vector3 from = BodyAt + Vector3.up * 0.6f, along = anchor - from;
                thread.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, along));
                thread.localScale = new Vector3(0.05f, Mathf.Max(0.1f, along.magnitude), 0.05f);
            }

            // Arms: tilt from straight up (0) over outwards (90) to straight down (180), then the bend at the elbow.
            gait += dt * (2f + Owner.Agent.velocity.magnitude * 2f);
            float upper = 160f, elbow = 32f; // folded under the bell: a pod
            switch (Mode)
            {
                case Trickling: upper = 150f; elbow = 20f; break;
                case Falling:
                case ShotDown: upper = 88f; elbow = -12f; break; // spread wide
                case OnItsBack: upper = 78f; elbow = 24f; break;
                case Scrambling: upper = Owner.WindingUp ? 52f : 80f; elbow = Owner.WindingUp ? 60f : 88f; break;
                case Climbing: upper = 24f; elbow = 6f; break;
            }
            float rate = 1f - Mathf.Exp(-dt * (Mode == Falling || Mode == ShotDown ? 14f : 6f));
            upperAngle = Mathf.Lerp(upperAngle, upper, rate);
            elbowAngle = Mathf.Lerp(elbowAngle, elbow, rate);
            for (int i = 0; i < Arms.Length; i++)
            {
                float wave = Mathf.Sin(gait * 3f + i * Mathf.PI * 0.5f);
                float swing = Mode == Scrambling ? wave * 13f : Mode == OnItsBack ? Mathf.Sin(Time.time * 11f + i * 2f) * 16f : Mode == Trickling ? Mathf.Sin(Time.time * 45f + i) * 3f : wave * 2f;
                Arms[i].localRotation = Quaternion.Euler(upperAngle + swing, Mode == Scrambling ? wave * 14f : 0f, 0f);
                Elbows[i].localRotation = Quaternion.Euler(elbowAngle - swing * 0.6f, 0f, 0f);
            }
        }

        /// <summary>The underside of the nearest cap: what the thread is tied to.</summary>
        private Vector3 CapAbove()
        {
            Vector3 me = transform.position;
            CanopyForest.Giant g = CanopyForest.Instance != null ? CanopyForest.Instance.Nearest(me, ThreadReach) : null;
            if (g == null) return me + Vector3.up * (HangHeight + 7f);
            Vector3 aside = me - g.Foot;
            aside.y = 0f;
            Vector3 at = g.Foot + Vector3.ClampMagnitude(aside, g.CapRadius * 0.8f);
            at.y = Mathf.Max(g.CapY + 1f, BodyAt.y + 1.2f);
            return at;
        }

        public override void Pose(ref float pitch, ref float roll, ref Vector3 offset)
        {
            if (Mode == OnItsBack)
            {
                pitch = Mathf.Sin(Time.time * 9f) * 5f;
                roll = 179f; // soft side up
                offset += Vector3.down * 0.12f;
            }
            else if (Mode == Hanging || Mode == Climbing) roll += Mathf.Sin(Time.time * 1.6f) * 5f;
            else if (Mode == Trickling) roll += Mathf.Sin(Time.time * 40f) * 2.5f;
        }

        public override void OnCast(int what, Vector3 at)
        {
            if (what != CastSplat) return;
            Particles.Burst(Puff.Goo, at + Vector3.up * 0.3f, Vector3.up, 14, new Color(0.95f, 0.8f, 0.45f));
            Particles.Burst(Puff.Dust, at + Vector3.up * 0.1f, Vector3.up, 10);
            Sfx.PlayAtLocal(Sfx.KickHit, at, 1f);
            Sfx.PlayAtLocal(Sfx.Weak, at, 0.8f);
        }

        public override void OnDied()
        {
            built = false;
            if (ring != null) Destroy(ring);
            if (thread != null) DestroyImmediate(thread.gameObject);
            if (trickle != null) DestroyImmediate(trickle.gameObject);
            // The arms go slack: loose limbs from here on.
            var rig = GetComponent<CreatureRig>();
            for (int i = 0; i < Arms.Length; i++)
            {
                Arms[i].localRotation = Quaternion.Euler(98f, 0f, 0f);
                Elbows[i].localRotation = Quaternion.Euler(18f, 0f, 0f);
                rig.AddArm(Arms[i], i);
            }
            Transform body = Owner.BodyPivot;
            body.localRotation = Quaternion.identity;
            body.localPosition = new Vector3(0f, 0.28f * Owner.SizeScale, 0f);
        }

        // =====================================================================
        // The host decides
        // =====================================================================

        public override bool HostTick(float dt, bool playerOk, float distance)
        {
            if (Mode != Scrambling && Mode != OnItsBack && Owner.Staggered) LetGo(); // hit hard enough up there
            switch (Mode)
            {
                case Hanging: HangTick(dt); return true;

                case Trickling:
                    Owner.RulesStand();
                    if (ModeTime >= TrickleSeconds)
                    {
                        fallSpeed = 0f;
                        Mode = Falling;
                    }
                    return true;

                case Falling:
                case ShotDown:
                    Owner.RulesStand();
                    fallSpeed += FallPull * dt;
                    Owner.Lift = Mathf.Max(0f, Owner.Lift - fallSpeed * dt);
                    if (Owner.Lift <= 0f) Splat();
                    return true;

                case OnItsBack:
                    if (ModeTime < stunFor)
                    {
                        if (!Owner.Staggered) Owner.RulesStagger(stunFor - ModeTime); // knocked out of it by nothing
                        return false;
                    }
                    Scramble();
                    return false;

                case Scrambling:
                    if (!Owner.WindingUp && !Owner.Striking && !Owner.Staggered && ScrambleOver())
                    {
                        if (!Owner.IsHunter) Owner.RulesGiveUp(3f);
                        nextDrop = Time.time + BetweenDrops;
                        hurtUpThere = 0f;
                        Mode = Climbing;
                        return true;
                    }
                    return false; // on the ground it fights like any other animal (Chase)

                default:
                    Owner.RulesStand();
                    Owner.Lift = Mathf.Min(HangHeight, Owner.Lift + ClimbSpeed * dt);
                    if (Owner.Lift >= HangHeight) Mode = Hanging;
                    return true;
            }
        }

        // ---------- up there ----------

        private void HangTick(float dt)
        {
            LookForLight();
            if (!hasGoal)
            {
                Roost();
                return;
            }
            Vector3 at = quarry != null && quarry.Transform != null ? quarry.Transform.position : goal;
            goalPace = Vector3.Lerp(goalPace, (at - goalBefore) / Mathf.Max(0.001f, dt), 1f - Mathf.Exp(-dt * 5f));
            goalBefore = goal = at;
            Vector3 over = at + Vector3.ClampMagnitude(goalPace, 5f) * LeadSeconds;
            Owner.RulesMove(over, GlidePace);
            if (Time.time >= nextCreak)
            {
                nextCreak = Time.time + Random.Range(2.2f, 3.6f);
                Sfx.PlayAt(Sfx.Door, BodyAt + Vector3.down * 3f, 0.3f);
            }
            if (Time.time < nextDrop) return;
            // Over a light it waits until somebody comes under it.
            ICreatureTarget below = Owner.NearestContractor(OverheadWithin);
            if (below == null && Flat(over) > OverheadWithin * 0.6f) return;
            if (below == null && Owner.NearestContractor(OverheadWithin * 2f) == null) return;
            if (below != null) quarry = below;
            Owner.RulesStand();
            Point = transform.position;
            Mode = Trickling;
        }

        /// <summary>The nearest light that somebody carries, dropped or drives; in the dark only what moves right below it.</summary>
        private void LookForLight()
        {
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.4f;
            if (Owner.IsHunter)
            {
                Chosen(Owner.Target != null && Owner.Target.Alive && Owner.Target.Transform != null && !GameManager.Instance.Ship.Contains(Owner.Target.Transform.position) ? Owner.Target : null, default, false);
                return;
            }
            if (drops >= DropsBeforeRest)
            {
                drops = 0;
                nextLook = Time.time + RestSeconds; // it has had enough for a while
                Chosen(null, default, false);
                return;
            }
            float best = 0f;
            ICreatureTarget who = null;
            Vector3 light = default;
            bool night = GameManager.Instance.DayCycle.IsNight, marker = false;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (t == null || !t.Alive || t.Transform == null || GameManager.Instance.Ship.Contains(t.Transform.position)) continue;
                Vector3 p = t.Transform.position;
                if (Regions.At(p) != 5) continue;
                float range = (night ? DarkRangeNight : DarkRangeDay) * (t.Crouching ? CrouchShare : 1f);
                if (t.LampOn) range = LampRange;
                if (InLitBuggy(p)) range = HeadlightRange;
                float pull = 1f - Flat(p) / range;
                if (t == quarry) pull += 0.15f;
                if (pull > best) { best = pull; who = t; }
            }
            foreach (LitMarker m in LitMarker.All)
            {
                if (m == null) continue;
                float pull = 1.15f - Flat(m.transform.position) / MarkerRange; // brighter than a lamp: a thrown light is a decoy
                if (pull > best) { best = pull; who = null; light = m.transform.position; marker = true; }
            }
            Chosen(who, light, who == null && marker);
        }

        private void Chosen(ICreatureTarget who, Vector3 light, bool isLight)
        {
            hasGoal = who != null || isLight;
            if (who != quarry || isLight)
            {
                goalPace = Vector3.zero;
                if (who != null) goalBefore = who.Transform.position;
            }
            quarry = who;
            if (isLight) goal = goalBefore = light;
        }

        private static bool InLitBuggy(Vector3 p)
        {
            Buggy b = Buggy.Instance;
            if (b == null || (b.transform.position - p).sqrMagnitude > 9f) return false;
            var lights = b.GetComponent<BuggyHeadlights>();
            return lights != null && lights.On;
        }

        /// <summary>Nothing to go after: now and then it moves to another cap near its home.</summary>
        private void Roost()
        {
            if (Time.time < nextRoost)
            {
                if (Flat(goal) < 1.5f) Owner.RulesStand();
                else Owner.RulesMove(goal, IdlePace);
                return;
            }
            nextRoost = Time.time + Random.Range(14f, 28f);
            goal = transform.position;
            CanopyForest forest = CanopyForest.Instance;
            if (forest == null || forest.Giants.Count == 0) return;
            for (int i = 0; i < 40; i++)
            {
                CanopyForest.Giant g = forest.Giants[Random.Range(0, forest.Giants.Count)];
                Vector3 off = g.Foot - Owner.HomePoint;
                off.y = 0f;
                if (off.magnitude > 24f + i || g.CapY < HangHeight + 0.5f) continue;
                Vector2 side = Random.insideUnitCircle.normalized * Mathf.Lerp(g.Radius + 1.2f, Mathf.Max(g.Radius + 1.3f, g.CapRadius * 0.8f), Random.value);
                goal = g.Foot + new Vector3(side.x, 0f, side.y);
                return;
            }
        }

        private float Flat(Vector3 p)
        {
            p -= transform.position;
            p.y = 0f;
            return p.magnitude;
        }

        // ---------- down here ----------

        private void LetGo()
        {
            fallSpeed = 0f;
            hurtUpThere = 0f;
            Mode = ShotDown;
        }

        private void Splat()
        {
            bool shot = Mode == ShotDown;
            Vector3 at = transform.position;
            Cast(CastSplat, at);
            int hits = Owner.RulesBlast(at, SplatRadius, Owner.Data.attackDamage, SplatPush, 2f, 0.5f, 2.4f);
            stunFor = shot ? ShotStun : hits > 0 ? HitStun : MissStun;
            drops++;
            if (Owner.Brain != null) Owner.Brain.Awareness.ServeTell("its spores trickled down");
            Mode = OnItsBack;
            Owner.RulesStagger(stunFor);
        }

        private void Scramble()
        {
            biteDone = 0f;
            Mode = Scrambling;
            ICreatureTarget near = Owner.NearestContractor(ScrambleRange);
            if (near == null) return;
            Owner.RulesFight(near);
            if (Owner.Brain != null) Owner.Brain.Awareness.ServeTell("it lay on its back in full view");
        }

        private bool ScrambleOver() => biteDone > 0f && Time.time > biteDone + 1f || ModeTime > ScrambleSeconds || Owner.NearestContractor(ScrambleRange) == null;

        public override bool Chase(Vector3 playerPos, float distance, bool ready)
        {
            if (distance < Owner.BodyRadius + BiteReach + 0.8f)
            {
                Owner.RulesStand();
                Owner.RulesFace(playerPos - transform.position, 260f);
                if (ready) Owner.RulesTell(0, BiteTell);
            }
            else Owner.RulesMove(playerPos, 0.75f);
            return true;
        }

        public override void TellStarted(int move) => Sfx.PlayAt(Sfx.Hiss, transform.position, 0.9f);

        public override void Strike(int move)
        {
            biteDone = Time.time;
            Sfx.PlayAt(Sfx.Swing, transform.position, 0.8f);
        }

        public override bool Attacking(int move, float time, float dt)
        {
            Owner.RulesSlide(Owner.AimDirection, LungeSpeed, dt);
            ICreatureTarget t = Owner.Target;
            if (t == null || !t.Alive || t.Transform == null || Flat(t.Transform.position) > Owner.BodyRadius + BiteReach) return time < LungeSeconds;
            Owner.RulesHit(t, BiteDamage, Owner.AimDirection * 4f + Vector3.up * 1.5f, 0.35f);
            return false;
        }

        public override float RecoverSeconds(int move) => 0.8f;

        // ---------- hurt ----------

        /// <summary>Up on its thread the last of its health is spared: it always comes down alive.</summary>
        public override float DamageFactor(HitInfo hit, HitZone zone)
        {
            if (Owner.Lift < 0.5f) return 1f;
            float most = hit.Damage * Mathf.Max(hit.WeakMultiplier, 1f);
            return Mathf.Clamp01((Owner.Health - 5f) / Mathf.Max(1f, most));
        }

        public override void OnHit(HitInfo hit, HitZone zone, float damage)
        {
            if (Mode != Hanging && Mode != Trickling && Mode != Climbing) return;
            hurtUpThere += hit.Damage;
            if (hurtUpThere >= ShotOffAfter) LetGo();
        }
    }
}
