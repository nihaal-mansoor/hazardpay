using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Scavengers and carcass thieves (docs/BUILD-PLAN.md T5.7 and the user's "carcass thieves" addition).
    /// A species with <see cref="BrainProfile.CarryKg"/> &gt; 0 goes for bodies:
    ///   * unattended (no contractor within 8 m): it walks up and eats it, one organ slot every 20 s
    ///     (<see cref="Carcass.ScavengedSlots"/>), or, when it isn't hungry and can manage the weight, drags it off toward its home at
    ///     walking pace;
    ///   * attended or carried, when it is bold (night, hungry, or in a pack of three): it approaches, stops with a clear tell
    ///     (the Watch pose and a soft call, 1.3 s), grabs a limb and tugs. The carrier is slowed; if the tug wins (6 s alone, faster
    ///     with more thieves) the body is torn out of their hands and dragged away. A hit on the thief makes it let go;
    ///   * bodies on the hand sled or in the buggy bed with nobody within 8 m are raided: a tell, then it hauls the body out and
    ///     drags it off. A strapped bundle is torn loose first (4 s of tugging at the straps);
    ///   * the smell of a cut carcass (Noise.Scent) brings it ready to fight for it: arriving to find a contractor there, it turns
    ///     on them (the fight code still demands its tell).
    /// Host or solo only. A body in a crewmate's hands is tugged at like the host's own (Carcass.Tuggers, ShakeCarriers, TearFromHands).
    /// </summary>
    public class Scavenger : BrainModule
    {
        /// <summary>Seconds of feeding per organ slot (tests shorten it).</summary>
        public static float EatSeconds = 20f;
        /// <summary>Tests: every scavenger counts as bold (it dares to contest an attended body).</summary>
        public static bool ForceBold;
        /// <summary>Tests: a scavenger doesn't go for bodies at all.</summary>
        public static bool Disabled;
        /// <summary>Tests: 0 = the scavenger decides (eat on the spot, or haul home), 1 = always eat, 2 = haul whenever it can.</summary>
        public static int PlanOverride;

        public const float AttendedRadius = 8f;
        public const float ScanRange = 28f;
        public const float TellSeconds = 1.3f, RaidTellSeconds = 0.9f;
        public const float TugWinSeconds = 6f;
        public const float TearSeconds = 4f;

        public enum Kind { Unattended, Contested, RaidSled, RaidBed }
        public enum Step { Idle, Approach, Tell, Tug, Drag, Eat, Raid, Trail, Tear }

        public Step Phase { get; private set; }
        public Carcass Body { get; private set; }
        public Kind Job { get; private set; }
        public int Stolen { get; private set; }
        public int Raids { get; private set; }
        /// <summary>Strapped bundles torn loose (tests).</summary>
        public int Tears { get; private set; }
        public int SlotsEaten { get; private set; }
        public int TugsStarted { get; private set; }
        public int Contests { get; private set; }
        public float DragMetres { get; private set; }
        public float EatClock => eatClock;
        public bool Busy => Phase != Step.Idle;

        private Carcass candidate;
        private Kind candidateKind;
        private float nextScan, cooldownUntil, phaseStart, eatClock, unattendedFor, nextShake, lastProgressCheck, nextRip;
        private float scentUntil;
        private Vector3 scentAt, dragGoal, lastBodyPos, lastCheckPos;
        private bool tugging, plansDrag, ignored;
        private float tellFor, trailArrivedAt = -1f;
        private int raidTries;

        private Needs NeedsOf => Brain.Needs;

        // =====================================================================
        // Looking for something to take
        // =====================================================================

        public override void Tick(float dt)
        {
            if (Disabled || Creature.IsReplica || Brain.Profile.CarryKg <= 0f)
            {
                candidate = null;
                return;
            }
            if (Brain.Driver == null && Time.time >= nextScan)
            {
                nextScan = Time.time + 0.6f + (float)Brain.Random.NextDouble() * 0.3f;
                candidate = Time.time < cooldownUntil ? null : Find(out candidateKind);
                if (candidate != null) Brain.WakeChoice();
            }
            ScentRule();
        }

        public override void OnScent(Vector3 at)
        {
            scentAt = at;
            scentUntil = Time.time + 25f;
            Brain.WakeChoice();
        }

        /// <summary>
        /// A scavenger that followed a smell to the body arrives ready to fight for it: if a contractor stands at the spot
        /// and it has noticed them, it turns on them (the fight code still shows its tell first).
        /// </summary>
        private void ScentRule()
        {
            if (Time.time >= scentUntil || (Brain.Driver != null && Phase != Step.Trail) || Creature.BrainWantsFight) return;
            if (Creature.EcoDistance(scentAt) > 10f) return;
            foreach (ICreatureTarget t in Targets.All)
            {
                if (!Usable(t) || Senses.Flat(t.Transform.position - scentAt) > 12f) continue;
                Track tr = Brain.Awareness.Get(t, false);
                if (tr == null || tr.Level < Awareness.SuspiciousAt) continue;
                scentUntil = 0f;
                Brain.Awareness.Note("followed the smell to a contractor at the body: ready to fight");
                Creature.BrainProvoke(t.Transform.position, t);
                return;
            }
        }

        private bool Bold
        {
            get
            {
                if (ForceBold || Brain.Night) return true;
                if (NeedsOf != null && NeedsOf.Hunger >= 0.6f) return true;
                return Companions() >= 2;
            }
        }

        private int Companions()
        {
            int n = 0;
            foreach (Brain b in Brain.All)
            {
                if (b == null || b == Brain || b.Creature == null || b.Creature.IsDead || b.Get<Scavenger>() == null) continue;
                if (Senses.Flat(b.transform.position - Creature.transform.position) < 15f) n++;
            }
            return n;
        }

        private float GroupCarryKg => Brain.Profile.CarryKg * Mathf.Min(3, 1 + Companions());

        private static bool Usable(ICreatureTarget t)
        {
            if (t == null || (t is Object o && o == null) || t.Transform == null || !t.Alive) return false;
            GameManager gm = GameManager.Instance;
            return gm == null || gm.Ship == null || !gm.Ship.Contains(t.Transform.position);
        }

        /// <summary>A contractor within 8 m of the body, or someone is carrying it.</summary>
        public static bool Attended(Carcass c)
        {
            if (c == null || c.Root == null) return false;
            if (c.IsCarried) return true;
            Vector3 p = c.Root.worldCenterOfMass;
            foreach (ICreatureTarget t in Targets.All)
                if (Usable(t) && Senses.Flat(t.Transform.position - p) < AttendedRadius) return true;
            return false;
        }

        /// <summary>Is this body something this scavenger may go for, and what kind of job is it?</summary>
        private bool Classify(Carcass c, out Kind kind)
        {
            kind = Kind.Unattended;
            if (c == null || c.Root == null || c.Cut || c.CutBy != Networking.NetCarryable.Nobody || c.Consumed || c.InHold || c.IsBoss) return false;
            if (!c.HasAuthority && !c.IsCarried) return false; // on a crewmate's sled or tow rope
            Buggy b = Buggy.Instance;
            if (b != null && b.Tow != null && b.Tow.Towed == c) return false;

            Vector3 p = c.Root.worldCenterOfMass;
            bool attended = Attended(c);
            Sled sled = Sled.Instance;
            if (sled != null && sled.OnDeck(c)) kind = Kind.RaidSled;
            else if (b != null && b.Bed != null && b.Bed.Holds(p)) kind = Kind.RaidBed;
            else if (attended) kind = Kind.Contested;
            if (c.Stowed && kind != Kind.RaidBed) return false; // strapped, and this isn't an unattended bed

            if (kind == Kind.RaidBed && (b.HasDriver || b.Velocity.magnitude > 0.5f)) return false;
            if ((kind == Kind.RaidSled || kind == Kind.RaidBed) && attended) return false;
            if (kind != Kind.Unattended && GroupCarryKg < c.Mass * 0.3f) return false; // it can't haul that
            return true;
        }

        private Carcass Find(out Kind kind)
        {
            kind = Kind.Unattended;
            Carcass best = null;
            float bestScore = 0f;
            Vector3 me = Creature.transform.position;
            foreach (Carcass c in Carcass.All)
            {
                if (!Classify(c, out Kind k)) continue;
                if (k == Kind.Contested && !Bold) continue;
                if (c.Thieves.Count >= 3 && !c.Thieves.Contains(Creature)) continue;
                float d = Senses.Flat(c.transform.position - me);
                if (d > ScanRange) continue;
                float score = 1f - d / ScanRange + (k == Kind.Contested ? 0.1f : 0f);
                if (Time.time < scentUntil && Senses.Flat(c.transform.position - scentAt) < 12f) score += 0.5f;
                if (score <= bestScore) continue;
                best = c;
                bestScore = score;
                kind = k;
            }
            return best;
        }

        // =====================================================================
        // Choosing
        // =====================================================================

        private bool ScentToFollow => Time.time < scentUntil && Creature.EcoDistance(scentAt) > 6f && Brain.Profile.CarryKg > 0f;

        public override void Score(ActionScores s)
        {
            if (Brain.Driver != null || Creature.BrainWantsFight || Time.time < cooldownUntil || Disabled) return;
            if (candidate == null)
            {
                // Nothing to take yet, but the smell of an open carcass is in the air: follow it.
                if (ScentToFollow) s[BrainAction.Steal] = 0.9f + (NeedsOf != null ? NeedsOf.Hunger * 0.5f : 0.25f);
                return;
            }
            bool bold = Bold;
            if (Brain.Awareness.Stage == AwareStage.Alert && !bold) return; // the skittish ones run
            float hunger = NeedsOf != null ? NeedsOf.Hunger : 0.5f;
            float want = 0.55f + hunger * 0.8f + (candidateKind == Kind.Contested ? 0.1f : 0f);
            if (Brain.Awareness.Stage != AwareStage.Unaware && !bold) return;
            s[candidateKind == Kind.Unattended ? BrainAction.EatCarcass : BrainAction.Steal] = want;
        }

        public override bool Execute(BrainAction action)
        {
            if (action != BrainAction.EatCarcass && action != BrainAction.Steal) return false;
            if (candidate == null)
            {
                if (ScentToFollow && Brain.Take(this))
                {
                    Phase = Step.Trail;
                    phaseStart = Time.time;
                    trailArrivedAt = -1f;
                    Brain.Awareness.Note("following the smell of an open carcass");
                }
                return true;
            }
            if (!Classify(candidate, out Kind k) || !Brain.Take(this)) return true; // nothing to take after all
            Begin(candidate, k);
            return true;
        }

        /// <summary>Walks to the place the smell came from; a contractor standing there is dealt with by <see cref="ScentRule"/>.</summary>
        private bool TrailTick(float speed)
        {
            if (Time.time >= scentUntil || Time.time - phaseStart > 30f) return Done(6f);
            if (candidate != null) return Done(0f); // a body turned up on the way: go for that instead
            if (Creature.EcoDistance(scentAt) < 4f)
            {
                // At the spot: it sniffs about for a few seconds (a contractor here sets ScentRule off).
                Creature.EcoStand(true);
                if (trailArrivedAt < 0f) trailArrivedAt = Time.time;
                return Time.time - trailArrivedAt < 3f || Done(6f);
            }
            Creature.EcoMove(scentAt, speed * 0.9f);
            return true;
        }

        private void Begin(Carcass c, Kind kind)
        {
            Body = c;
            Job = kind;
            if (!c.Thieves.Contains(Creature)) c.Thieves.Add(Creature);
            Phase = Step.Approach;
            phaseStart = Time.time;
            eatClock = 0f;
            unattendedFor = 0f;
            raidTries = 0;
            ignored = false;
            tugging = false;
            DragMetres = 0f;
            bool canDrag = GroupCarryKg >= c.Mass * 0.3f;
            float hunger = NeedsOf != null ? NeedsOf.Hunger : 0.5f;
            // Thieves always haul; an unattended body is hauled home when it isn't hungry and can manage it, else eaten on the spot.
            plansDrag = canDrag && (kind != Kind.Unattended || hunger < 0.5f || Brain.Random.NextDouble() < 0.2);
            if (PlanOverride == 1) plansDrag = false;
            else if (PlanOverride == 2) plansDrag = canDrag;
            Brain.Awareness.Note($"going for a {c.SpeciesId} body ({kind}, {(plansDrag ? "to drag" : "to eat")})");
        }

        // =====================================================================
        // The job
        // =====================================================================

        public override bool Drive(float speed, bool playerOk)
        {
            if (Phase == Step.Trail) return TrailTick(speed);
            if (!Valid()) return Done(0f);
            if (Brain.Awareness.Alarmed && Phase != Step.Drag) return Done(4f); // the herd runs: so does it
            IgnoreBody();
            if (Body.Stowed && Phase != Step.Approach && Phase != Step.Tear) StartPhase(Step.Approach); // strapped down under its nose

            Vector3 bp = Body.Root.worldCenterOfMass;
            float d = Creature.EcoDistance(bp);
            bool attended = Attended(Body);
            float reach = Creature.BodyRadius + Body.HoldRadius + 0.7f;
            float dt = Time.deltaTime;

            switch (Phase)
            {
                case Step.Approach:
                    if (Time.time - phaseStart > 40f) return Done(10f);
                    Creature.EcoMove(bp, speed * (attended ? 1f : 0.8f));
                    if (d > reach) break;
                    if (Body.Stowed) // strapped since it set off, or all along: the straps first
                    {
                        if (attended || !Parked()) return Done(8f);
                        Job = Kind.RaidBed;
                        StartPhase(Step.Tear);
                        nextRip = 0f;
                        break;
                    }
                    if (Job == Kind.Contested || Job == Kind.RaidSled || Job == Kind.RaidBed)
                    {
                        if (Job == Kind.Contested && !Bold) return Done(8f);
                        Contests += Job == Kind.Contested ? 1 : 0;
                        StartPhase(Step.Tell);
                        tellFor = Job == Kind.Contested ? TellSeconds : RaidTellSeconds;
                    }
                    else StartPhase(plansDrag ? Step.Drag : Step.Eat);
                    if (Phase == Step.Drag) BeginDrag();
                    break;

                case Step.Tell:
                    if (Job == Kind.Contested && attended && !Bold) return Done(8f);
                    if (d > reach + 1.2f) { StartPhase(Step.Approach); break; }
                    Creature.EcoTell(bp, true);
                    if (Time.time - phaseStart < tellFor) break;
                    if (Job == Kind.RaidSled || Job == Kind.RaidBed) { StartPhase(Step.Raid); Launch(); }
                    else if (attended) { StartPhase(Step.Tug); SetTugging(true); Body.TugProgress = 0f; TugsStarted++; }
                    else { StartPhase(plansDrag ? Step.Drag : Step.Eat); if (Phase == Step.Drag) BeginDrag(); }
                    break;

                case Step.Tear:
                    if (attended || !Parked()) return Done(8f);
                    if (!Body.Stowed) { StartPhase(Step.Approach); break; }
                    if (d > reach + 1.2f) { StartPhase(Step.Approach); break; }
                    TearTick(bp);
                    break;

                case Step.Tug:
                    TugTick(bp, d, reach, speed, attended, dt);
                    break;

                case Step.Raid:
                    if (!OnVehicle(Body) || Time.time - phaseStart > 2.4f)
                    {
                        Raids++;
                        Stolen++;
                        StartPhase(Step.Drag);
                        BeginDrag();
                        Brain.Awareness.Note("hauled a body out of the " + (Job == Kind.RaidSled ? "sled" : "buggy bed"));
                    }
                    else if (Time.time - phaseStart > 0.9f * (raidTries + 1) && raidTries < 2)
                    {
                        raidTries++;
                        Launch();
                    }
                    else Creature.EcoStand(true);
                    break;

                case Step.Drag:
                    DragTick(speed, dt);
                    break;

                case Step.Eat:
                    EatTick(bp, d, reach, speed, attended, dt);
                    break;
            }
            return Phase != Step.Idle;
        }

        private static bool Parked()
        {
            Buggy b = Buggy.Instance;
            return b == null || !b.HasDriver && b.Velocity.magnitude <= 0.5f;
        }

        /// <summary>The tell: head at the straps, canvas ripping, the bundle jerking. Then it is out on the ground.</summary>
        private void TearTick(Vector3 bp)
        {
            Creature.EcoTell(bp, true);
            if (Time.time >= nextRip)
            {
                nextRip = Time.time + 0.7f;
                Sfx.PlayAt(Sfx.Harvest, bp, 0.9f);
                Body.ShakeStraps();
            }
            if (Time.time - phaseStart < TearSeconds) return;
            Body.NoStrapUntil = Time.time + 12f;
            Body.Unstow();
            Body.SetDownBeside(Buggy.Instance != null ? Buggy.Instance.transform : Body.transform, Creature.transform.position - bp);
            ignored = false; // its colliders are new to this one
            Tears++;
            Raids++;
            Stolen++;
            Brain.Awareness.Note("tore a body loose from the buggy bed");
            StartPhase(Step.Drag);
            BeginDrag();
        }

        private void StartPhase(Step next)
        {
            Phase = next;
            phaseStart = Time.time;
            eatClock = 0f;
            if (next != Step.Tug) SetTugging(false);
        }

        private void SetTugging(bool on)
        {
            if (Body == null || on == tugging) return;
            tugging = on;
            Body.Tuggers = Mathf.Max(0, Body.Tuggers + (on ? 1 : -1));
            if (!on && Body.Tuggers == 0) Body.TugProgress = 0f;
        }

        private void TugTick(Vector3 bp, float d, float reach, float speed, bool attended, float dt)
        {
            if (d > reach + 0.5f) Creature.EcoMove(bp, speed);
            else
            {
                Creature.EcoStand(true); // head down, hauling
                Creature.EcoFace(bp - Creature.transform.position);
            }

            if (!attended && !Body.IsCarried)
            {
                unattendedFor += dt;
                if (unattendedFor > 1.5f)
                {
                    StartPhase(plansDrag ? Step.Drag : Step.Eat);
                    if (Phase == Step.Drag) BeginDrag();
                    return;
                }
            }
            else unattendedFor = 0f;

            if (Body.Tuggers > 0 && Body.IsCarried && Time.time >= nextShake)
            {
                nextShake = Time.time + 0.8f;
                Body.ShakeCarriers(0.12f); // the carrier feels the pull
            }

            Body.TugProgress += dt / TugWinSeconds;
            if (Body.TugProgress < 1f) return;

            // It wins.
            if (Body.Carriers.Count > 0) Hud.Toast(Carcass.TornLine, 3f);
            Body.TearFromHands();
            Stolen++;
            Brain.Awareness.Note("won the tug");
            StartPhase(Step.Drag);
            BeginDrag();
        }

        private void BeginDrag()
        {
            Vector3 bp = Body.Root.worldCenterOfMass;
            dragGoal = Creature.Home;
            Vector3 flat = dragGoal - bp;
            flat.y = 0f;
            if (flat.magnitude < 10f)
            {
                float a = (float)Brain.Random.NextDouble() * 360f;
                dragGoal = bp + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 14f;
            }
            if (NavMesh.SamplePosition(dragGoal, out NavMeshHit hit, 8f, NavMesh.AllAreas)) dragGoal = hit.position;
            lastBodyPos = Body.Root.position;
            lastCheckPos = Creature.transform.position;
            lastProgressCheck = Time.time;
        }

        private void DragTick(float speed, float dt)
        {
            if (Body.IsCarried)
            {
                // Someone took it back: a new contest.
                StartPhase(Step.Tug);
                SetTugging(true);
                Body.TugProgress = 0f;
                return;
            }
            float total = 0f;
            foreach (Creature t in Body.Thieves) if (t != null && t.Brain != null) total += t.Brain.Profile.CarryKg;
            float ratio = Mathf.Clamp01(total / Mathf.Max(1f, Body.Mass));
            if (ratio < 0.25f)
            {
                StartPhase(Step.Eat);
                return;
            }
            if (Creature.EcoDistance(dragGoal) < 3f || DragMetres > 80f)
            {
                StartPhase(Step.Eat);
                return;
            }
            float pace = speed * 0.4f * Mathf.Lerp(0.6f, 1f, ratio); // walking pace
            Creature.EcoMove(dragGoal, pace);

            bool lead = Body.Thieves.Count > 0 && Body.Thieves[0] == Creature;
            if (lead)
            {
                Rigidbody rb = Body.Root;
                Vector3 fwd = Creature.transform.forward;
                fwd.y = 0f;
                Vector3 grip = Creature.transform.position - fwd.normalized * (Creature.BodyRadius + Body.HoldRadius * 0.9f);
                Vector3 to = grip - rb.worldCenterOfMass;
                to.y = 0f;
                Vector3 want = to * 5f;
                float max = pace * 1.25f + 0.4f;
                if (want.magnitude > max) want = want.normalized * max;
                Vector3 v = rb.linearVelocity;
                rb.linearVelocity = new Vector3(want.x, v.y, want.z);
                rb.WakeUp();
                Vector3 now = rb.position;
                Vector3 step = now - lastBodyPos;
                step.y = 0f;
                if (step.magnitude < 3f) DragMetres += step.magnitude;
                lastBodyPos = now;
            }

            // Stuck on something for four seconds: eat it where it lies.
            if (Time.time - lastProgressCheck >= 4f)
            {
                if (Senses.Flat(Creature.transform.position - lastCheckPos) < 0.6f) StartPhase(Step.Eat);
                lastCheckPos = Creature.transform.position;
                lastProgressCheck = Time.time;
            }
        }

        private void EatTick(Vector3 bp, float d, float reach, float speed, bool attended, float dt)
        {
            if (d > reach + 0.8f)
            {
                Creature.EcoMove(bp, speed * 0.8f);
                return;
            }
            Creature.EcoStand(true);
            Creature.EcoFace(bp - Creature.transform.position);
            if (attended)
            {
                if (!Bold) { Done(8f); return; }
            }
            eatClock += dt;
            if (eatClock < EatSeconds) return;
            eatClock = 0f;
            if (Body.Scavenge(Brain.Random))
            {
                SlotsEaten++;
                if (NeedsOf != null) NeedsOf.Feed(0.35f);
                Sfx.PlayAt(Sfx.Hiss, Creature.transform.position, 0.25f);
            }
            if (Body.Consumed)
            {
                Carcass eaten = Body;
                Brain.Awareness.Note("ate the body");
                Done(0f);
                Carcass.All.Remove(eaten);
                Object.Destroy(eaten.gameObject);
                return;
            }
            if (NeedsOf != null && NeedsOf.Hunger <= 0.02f) Done(15f); // full: it leaves the rest
        }

        /// <summary>Throws the body out of the sled or bed toward the thief.</summary>
        private void Launch()
        {
            Rigidbody rb = Body.Root;
            Vector3 away = Creature.transform.position - rb.worldCenterOfMass;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Creature.transform.forward;
            rb.linearVelocity = away * 2.2f + Vector3.up * 4f;
            rb.angularVelocity = Random.insideUnitSphere * 1.5f;
            rb.WakeUp();
            Creature.EcoTell(rb.worldCenterOfMass, false);
        }

        private bool OnVehicle(Carcass c)
        {
            Vector3 p = c.Root.worldCenterOfMass;
            Sled sled = Sled.Instance;
            if (sled != null && sled.OnDeck(c)) return true;
            Buggy b = Buggy.Instance;
            return b != null && b.Bed != null && b.Bed.Holds(p);
        }

        /// <summary>The body doesn't collide with the thief that hauls it (it would shove the thief and itself around).</summary>
        private void IgnoreBody()
        {
            if (ignored || Body == null) return;
            ignored = true;
            Collider[] mine = Creature.GetComponentsInChildren<Collider>();
            foreach (Collider cb in Body.GetComponentsInChildren<Collider>())
                foreach (Collider ct in mine)
                    if (cb != null && ct != null && cb != ct) Physics.IgnoreCollision(cb, ct, true);
        }

        private bool Valid()
        {
            if (Body == null || Body.Root == null || Body.Cut || Body.CutBy != Networking.NetCarryable.Nobody || Body.Consumed || Body.InHold) return false;
            return Body.HasAuthority || Body.IsCarried;
        }

        // =====================================================================
        // Ending
        // =====================================================================

        /// <summary>Lets go of the job (the Brain chooses again). Always returns false.</summary>
        private bool Done(float cooldown)
        {
            if (Body != null)
            {
                SetTugging(false);
                Body.Thieves.Remove(Creature);
            }
            Body = null;
            candidate = null;
            Phase = Step.Idle;
            cooldownUntil = Time.time + cooldown;
            nextScan = Time.time + 1f;
            Brain.Release(this);
            return false;
        }

        public override void Interrupt()
        {
            if (Phase != Step.Idle) Done(8f);
        }

        /// <summary>Hit or shot: it lets go at once (and then fights or runs by its temperament).</summary>
        public override void OnHurt(ICreatureTarget by, Vector3 at)
        {
            if (Phase != Step.Idle) Done(12f);
        }

        private void OnDestroy()
        {
            if (Body != null) { SetTugging(false); Body.Thieves.Remove(Creature); }
        }

        public override string Describe()
        {
            if (Brain.Profile.CarryKg <= 0f) return null;
            string job = Phase == Step.Idle
                ? (candidate != null ? $"eyeing a {candidate.SpeciesId} body ({candidateKind})" : "no body in reach")
                : $"{Phase} a {Body?.SpeciesId} body ({Job}, tug {(Body != null ? Body.TugProgress : 0f):0.00}, dragged {DragMetres:0.0} m, eat clock {eatClock:0.0}/{EatSeconds:0})";
            return $"scavenger: {job}; bold {Bold}; slots eaten {SlotsEaten}, stolen {Stolen}, raids {Raids}";
        }
    }
}
