using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace HazardPay.Creatures
{
    /// <summary>What it does to people, animals and carcasses, and with a stolen gun.</summary>
    public sealed partial class StalkerMind
    {
        // =====================================================================
        // The strike
        // =====================================================================

        private const float PinReach = 1.7f;
        /// <summary>Damage (before its thick skin) that makes it let go of someone.</summary>
        private const float RescueDamage = 30f;

        /// <summary>
        /// May it strike this one now? Alone (or, from stage 2, with a partner who faces the other way), nobody watching their
        /// back, not looking its way, and at stage 0 only with their hands full.
        /// </summary>
        public bool CanStrike(ICreatureTarget t, out string why)
        {
            why = "";
            if (!Fair(t)) { why = "aboard or in the light"; return false; }
            if (t.Task == CrewTask.Riding) { why = "riding"; return false; }
            Vector3 p = t.Transform.position;
            if (StalkerSight.FlareLit(p, StalkerSight.FlareRange + 2f)) { why = "a flare burns"; return false; }
            if (Stage == 0 && !Busy(t)) { why = "hands free"; return false; }
            if (StalkerSight.FlatAngle(t, Feet) < 75f) { why = "looking this way"; return false; }
            Vector3 back = p - StalkerSight.FlatForward(t) * 1.2f;
            foreach (ICreatureTarget o in Targets.All)
            {
                if (o == t || !StalkerSight.Living(o) || StalkerSight.Aboard(o)) continue;
                if (Senses.Flat(o.Transform.position - p) < AloneRadius && (Stage < 2 || StalkerSight.FlatAngle(o, back) < StalkerSight.ViewHalf + 10f)) { why = "not alone"; return false; }
                if (StalkerSight.InView(Creature, o, back, true, StalkerSight.ViewHalf, StalkerSight.SeenRange)) { why = "someone watches their back"; return false; }
            }
            return true;
        }

        private bool TryStrike(float d)
        {
            if (Time.time < nextStrike && !Eager) return false;
            if (d < 3f || d > 28f) return false;
            bool primed = Eager || primedAt >= 0f || Time.time - bornAt > StrikeWarmup;
            if (!primed || !CanStrike(Target, out _)) return false;
            if (!Eager && Random.value > (Busy(Target) ? 0.22f : 0.08f)) return false;
            if (Creature.StalkerPathLength(Target.Transform.position) < 0f) return false;
            Begin(StalkerPhase.Close, "alone and busy");
            Run.Log($"closing in from {d:0} m");
            return true;
        }

        /// <summary>Tests: go for the target now, whatever the odds.</summary>
        public void Strike()
        {
            forced = true;
            Begin(StalkerPhase.Close, "told to");
        }

        private bool forced;
        private float nextStep;

        private void CloseTick()
        {
            float d = TargetDistance();
            if (!CanStrike(Target, out string why) && d > 3f && !forced)
            {
                nextStrike = Time.time + 10f;
                Begin(StalkerPhase.Lurk, "strike off: " + why);
                nextRing = 0f;
                return;
            }
            if (!Fair(Target) || PhaseTime > 6f)
            {
                nextStrike = Time.time + 15f;
                Begin(StalkerPhase.Lurk, "too slow");
                nextRing = 0f;
                return;
            }
            Tall = d < 4f;
            if (d <= PinReach)
            {
                BeginPin();
                return;
            }
            Vector3 behind = Target.Transform.position - StalkerSight.FlatForward(Target) * 0.6f;
            Creature.StalkerGo(behind, StrikeSpeed * StageSpeed, true);
            if (Time.time >= nextStep) // quick feet: the only warning (fainter once it has learned)
            {
                nextStep = Time.time + 0.22f;
                Sfx.PlayAt(Sfx.HeavyStep, Feet, Stage >= 2 ? 0.18f : 0.4f);
            }
        }

        // =====================================================================
        // The pin
        // =====================================================================

        private float pinHurt, pinUntil, lethalAt = -1f, pinWindow;

        /// <summary>Seconds a pinned contractor has (theirs to light a flare, their crew's to help).</summary>
        public static float WindowFor(int stage) => stage <= 1 ? 4f : stage == 2 ? 3f : 2.5f;

        private void BeginPin()
        {
            Begin(StalkerPhase.Pin, "got them");
            forced = false;
            pinHurt = beamFor = 0f;
            lethalAt = -1f;
            pinWindow = WindowFor(Stage);
            pinUntil = Time.time + pinWindow;
            Vector3 p = Target.Transform.position, front = StalkerSight.FlatForward(Target);
            // It drops in front of them: they should see what has them.
            Vector3 at = p + front * 1.05f;
            Creature.StalkerSolid(false);
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 1f, NavMesh.AllAreas)) Creature.StalkerWarp(hit.position);
            else Creature.StalkerStop();
            Creature.transform.rotation = Quaternion.LookRotation(-front);
            Run.Pin(Target, pinWindow);
            Run.Log($"pinned {Target.Transform.name} ({pinWindow:0.0} s, stage {Stage})");
        }

        private void PinTick(float dt)
        {
            if (Target is Object o && o == null) { EndPin("they are gone", 20f, false); return; }
            if (lethalAt >= 0f)
            {
                // The blow is on its way (a crewmate's own machine takes it).
                if (!Target.Alive) KilledTarget();
                else if (Time.time - lethalAt > 2.5f) EndPin("it didn't take", 20f, false);
                return;
            }
            if (!StalkerSight.Living(Target)) { EndPin("already dead", 20f, false); return; }

            Creature.StalkerStop();
            Creature.EcoFace(Target.Transform.position - Feet);
            if (pinHurt >= RescueDamage) { EndPin("shot off them", 60f, true); return; }
            if (StalkerSight.FlareLit(Feet)) { EndPin("a flare", 60f, true); return; }
            if (beamFor >= BeamSeconds) { EndPin("a light on it", 60f, true); return; }
            if (Time.time < pinUntil + 0.2f) return; // (a crewmate's flare may still be on the wire)
            lethalAt = Time.time;
            Run.Log("the window closed");
            Target.Hurt(9999f, StalkerSight.FlatForward(Target) * -2f, 0.8f);
        }

        /// <summary>They broke free, or their crew helped. It runs, lies low, and drops the gun if light did it.</summary>
        private void EndPin(string why, float lieLow, bool beaten)
        {
            Run.Log("pin broken: " + why);
            Creature.StalkerSolid(true);
            if (beaten)
            {
                if (why.Contains("flare") || why.Contains("light")) Run.DropGun("the light drove it off");
                Run.DrivenOff();
            }
            beamFor = 0f;
            nextStrike = Time.time + lieLow + 20f;
            BeginBreak("pin broken: " + why, lieLow, false);
        }

        /// <summary>The pinned contractor lit a flare in time.</summary>
        internal void FlareInTheFace() => EndPin("a flare", 60f, true);

        /// <summary>It holds this one, and it isn't too late.</summary>
        internal bool HasPinned(ICreatureTarget who) => Phase == StalkerPhase.Pin && who == Target && lethalAt < 0f;

        private void KilledTarget()
        {
            Creature.StalkerSolid(true);
            Vector3 at = Target.Transform.position;
            Run.CountKill(Target.Transform.name, true);
            WorldItem gun = Run.Gun == null ? StalkerGun.Nearest(at, 12f) : null;
            if (gun != null)
            {
                fetch = gun;
                leaveAfterFetch = true;
                Begin(StalkerPhase.Fetch, "their gun");
            }
            else BeginLeave("one a night");
        }

        private void BeginLeave(string why)
        {
            Begin(StalkerPhase.Leave, why);
            Goal = FarAway();
        }

        private Vector3 FarAway()
        {
            Vector3 best = Feet;
            float bestScore = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                Vector3 p = Feet + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * (i % 2 == 0 ? 60f : 85f);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 6f, NavMesh.AllAreas) || Creature.StalkerPathLength(hit.position) < 0f) continue;
                float near = 200f;
                foreach (ICreatureTarget t in Targets.All)
                    if (StalkerSight.Living(t)) near = Mathf.Min(near, Senses.Flat(t.Transform.position - hit.position));
                float s = near + (StalkerSight.Viewer(Creature, hit.position, false, 60f, 60f) == null ? 40f : 0f);
                if (s > bestScore) { bestScore = s; best = hit.position; }
            }
            return best;
        }

        private void LeaveTick()
        {
            Creature.StalkerGo(Goal, RunSpeed * 1.2f);
            bool far = PhaseTime > 2f && StalkerSight.Viewer(Creature, Feet, true, 65f, 90f) == null;
            StalkerSight.Nearest(Feet, out float near);
            if ((far && (near > 40f || PhaseTime > 8f)) || PhaseTime > 25f) Run.Gone();
        }

        // =====================================================================
        // Somebody's gun
        // =====================================================================

        private WorldItem fetch;
        private bool leaveAfterFetch;

        private bool LookForGun()
        {
            if (Run.Gun != null || StalkerGun.Forbidden) return false;
            WorldItem gun = Run.FallenGun(Feet);
            if (gun == null) return false;
            fetch = gun;
            leaveAfterFetch = false;
            Begin(StalkerPhase.Fetch, "a dead one's gun");
            return true;
        }

        private void FetchTick()
        {
            if (fetch == null || fetch.Claimed || PhaseTime > 12f)
            {
                fetch = null;
                if (leaveAfterFetch) BeginLeave("one a night");
                else Begin(StalkerPhase.Lurk, "no gun after all");
                return;
            }
            Creature.StalkerGo(fetch.transform.position, RunSpeed);
            if (Senses.Flat(fetch.transform.position - Feet) > 1.4f) return;
            Run.TakeGun(fetch);
            fetch = null;
            if (leaveAfterFetch) BeginLeave("one a night");
            else BeginBreak("armed", 6f, false);
        }

        private float nextBurst, nextRound;
        private int burst;
        private Vector3 lastShotFrom = Vector3.positiveInfinity;
        private const float AimSeconds = 1.1f, AimNear = 15f, AimFar = 40f;

        /// <summary>From hiding only: it sees them, they can't see it.</summary>
        public bool CanShoot(ICreatureTarget t)
        {
            if (Run.Gun == null || Run.Rounds <= 0 || !Fair(t)) return false;
            float d = Senses.Flat(t.Transform.position - Feet);
            if (d < AimNear || d > AimFar) return false;
            if (!Senses.Clear(Creature, StalkerGun.Muzzle(Creature), t.EyePosition, t)) return false;
            return StalkerSight.Viewer(Creature, Feet, true, StalkerSight.ViewHalf + 5f, 60f) == null;
        }

        private bool TryShoot(float d)
        {
            if (Run.Gun == null || (Time.time < nextBurst && !Eager)) return false;
            if (Senses.Flat(Feet - lastShotFrom) < 10f || !CanShoot(Target)) return false; // never twice from one spot
            BeginAim();
            return true;
        }

        /// <summary>Tests: aim and fire now, from here.</summary>
        public void BeginAim()
        {
            Begin(StalkerPhase.Aim, "a clear shot");
            Tall = EyesOpen = true;
            burst = Mathf.Min(Run.Rounds, Random.Range(1, 4));
            nextRound = Time.time + AimSeconds;
            Sfx.PlayAt(Sfx.Empty, Feet, 0.6f); // the click of the safety: listen for it
        }

        private void AimTick()
        {
            Creature.StalkerStop();
            if (!StalkerSight.Living(Target) || StalkerSight.Aboard(Target)) { Relocate("lost the shot"); return; }
            Creature.EcoFace(Target.Transform.position - Feet);
            if (Time.time < nextRound) return;
            if (!CanShoot(Target)) { Relocate("they moved"); return; }
            StalkerGun.Fire(Creature, Target);
            burst--;
            nextRound = Time.time + Mathf.Max(0.3f, Run.Gun != null ? Run.Gun.SecondsPerShot * 1.6f : 0.3f);
            if (Run.Gun == null || Run.Rounds <= 0) { Run.DropGun("empty"); Relocate("out of rounds"); }
            else if (burst <= 0) Relocate("fired");
        }

        private void Relocate(string why)
        {
            if (why == "fired" || why == "out of rounds") lastShotFrom = Feet;
            nextBurst = Time.time + Random.Range(12f, 25f);
            BeginBreak(why, Random.Range(3f, 7f), false);
        }

        // =====================================================================
        // Carcasses and prey
        // =====================================================================

        private Carcass body;
        private Vector3 lair;
        private bool dragging;
        private float ateFor;
        /// <summary>Bodies it took tonight.</summary>
        public int BodiesTaken { get; private set; }

        private bool LookForBody()
        {
            if (BodiesTaken >= 2) return false;
            Carcass c = Run.Unattended(Feet, 90f);
            if (c == null) return false;
            return TakeBody(c);
        }

        public bool TakeBody(Carcass c)
        {
            if (Creature.StalkerPathLength(c.transform.position) < 0f && !NavMesh.SamplePosition(c.transform.position, out _, 3f, NavMesh.AllAreas)) return false;
            Begin(StalkerPhase.Carcass, "nobody minds this one");
            body = c;
            dragging = false;
            tearFrom = -1f;
            ateFor = 0f;
            if (!c.Thieves.Contains(Creature)) c.Thieves.Add(Creature);
            Collider[] mine = Creature.GetComponentsInChildren<Collider>();
            foreach (Collider cb in c.GetComponentsInChildren<Collider>())
                foreach (Collider ct in mine) Physics.IgnoreCollision(cb, ct, true);
            Run.Log($"going for a {c.SpeciesId} carcass left alone");
            return true;
        }

        private void CarcassTick(float dt)
        {
            if (body == null || body.Root == null || body.IsCarried || body.InHold || body.Cut || !body.HasAuthority || PhaseTime > 90f)
            {
                Begin(StalkerPhase.Lurk, "the carcass is gone");
                return;
            }
            Vector3 at = body.Root.worldCenterOfMass;
            if (!dragging)
            {
                Creature.StalkerGo(at, NoisySpeed);
                if (Senses.Flat(at - Feet) > Creature.BodyRadius + body.HoldRadius + 0.8f) { tearFrom = -1f; return; }
                if (body.Stowed && !TearLoose(at)) return;
                dragging = true;
                lair = FarAway();
                Goal = lair;
            }
            if (Senses.Flat(lair - Feet) > 3f && ateFor <= 0f)
            {
                float pace = Mathf.Lerp(5f, 2.5f, body.Mass / 400f);
                Creature.StalkerGo(lair, pace);
                Rigidbody rb = body.Root;
                Vector3 back = Creature.transform.forward;
                back.y = 0f;
                Vector3 pull = Feet - back.normalized * (Creature.BodyRadius + body.HoldRadius * 0.9f) - rb.worldCenterOfMass;
                pull.y = 0f;
                Vector3 v = Vector3.ClampMagnitude(pull * 5f, pace * 1.3f + 0.5f);
                rb.linearVelocity = new Vector3(v.x, rb.linearVelocity.y, v.z);
                rb.WakeUp();
                if (PhaseTime < 45f) return;
            }
            // Home, and nobody looking: it is gone, bones and all.
            Creature.StalkerStop();
            ateFor += dt;
            if (ateFor < 4f || StalkerSight.Viewer(Creature, body.transform.position, false, 60f, 60f) != null) return;
            Carcass eaten = body;
            BodiesTaken++;
            Run.Log($"took a {eaten.SpeciesId} carcass");
            Begin(StalkerPhase.LieLow, "fed", 10f);
            Carcass.All.Remove(eaten);
            Object.Destroy(eaten.gameObject);
        }

        private float tearFrom = -1f, nextRip;

        /// <summary>A strapped bundle: it takes the Stalker as long as any thief to pull the straps. True once the body is out.</summary>
        private bool TearLoose(Vector3 at)
        {
            Vehicles.Buggy b = Vehicles.Buggy.Instance;
            if (b != null && (b.HasDriver || b.Velocity.magnitude > 0.5f)) { Begin(StalkerPhase.Lurk, "they drove off with it"); return false; }
            Creature.StalkerStop();
            if (tearFrom < 0f) tearFrom = Time.time;
            if (Time.time >= nextRip)
            {
                nextRip = Time.time + 0.7f;
                Core.Sfx.PlayAt(Core.Sfx.Harvest, at, 0.9f);
                body.ShakeStraps();
            }
            if (Time.time - tearFrom < Scavenger.TearSeconds) return false;
            tearFrom = -1f;
            body.NoStrapUntil = Time.time + 12f;
            body.Unstow();
            body.SetDownBeside(b != null ? b.transform : body.transform, Feet - at);
            foreach (Collider cb in body.GetComponentsInChildren<Collider>())
                foreach (Collider ct in Creature.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(cb, ct, true);
            return true;
        }

        private void DropBody()
        {
            if (body != null) body.Thieves.Remove(Creature);
            body = null;
            dragging = false;
        }

        private Creature prey;

        /// <summary>No chance at a contractor for a while: it takes an animal instead, and grows on that too.</summary>
        private bool LookForPrey()
        {
            bool chance = Target != null && Fair(Target) && Alone(Target);
            if (chance) noChanceSince = Time.time;
            if (Time.time - noChanceSince < 45f || Time.time < nextPrey) return false;
            nextPrey = Time.time + 8f;
            return HuntAnimal(45f);
        }

        public bool HuntAnimal(float within)
        {
            Creature best = null;
            float bd = within;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c == Creature || c.IsDead || c.IsBoss || c.Airborne || c.Data.maxHealth > 700f) continue;
                float d = Senses.Flat(c.transform.position - Feet);
                if (d >= bd || StalkerSight.Viewer(Creature, c.transform.position, true, 60f, 60f) != null) continue;
                bd = d;
                best = c;
            }
            if (best == null) return false;
            prey = best;
            Begin(StalkerPhase.Prey, "an animal will do");
            return true;
        }

        private void PreyTick()
        {
            if (prey == null || prey.IsDead || prey.Airborne || PhaseTime > 15f)
            {
                Begin(StalkerPhase.Lurk, "lost the animal");
                return;
            }
            Creature.StalkerGo(prey.transform.position, StrikeSpeed * StageSpeed, true);
            if (Senses.Flat(prey.transform.position - Feet) > prey.BodyRadius + 1.4f) return;
            string species = prey.Data.displayName;
            prey.EcoBitten(Creature, 9999f);
            prey = null;
            nextPrey = Time.time + 120f;
            noChanceSince = Time.time;
            Run.CountKill(species, false);
            Begin(StalkerPhase.LieLow, "fed", 12f);
        }
    }
}
