using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The glue between a <see cref="Creature"/> and its optional <see cref="Creatures.Brain"/> (docs/BUILD-PLAN.md T5 part a).
    /// With a Brain: the senses and the calm-time states (Wander, Investigate, Watch, Flee) are the Brain's; the fight code
    /// (Chase, Circle, Tell, Attack...) stays Creature's, and <see cref="StartTell"/> asks the fairness gate first.
    /// Without a Brain nothing here runs (the old behaviour).
    /// </summary>
    public partial class Creature
    {
        private Brain brain;
        private bool brainGrazing, brainTerritorial;

        /// <summary>The Brain, or null for species that keep the old behaviour.</summary>
        public Brain Brain => brain;

        // ---- What the Brain may read ----
        internal float BrainSenseScale => SenseScale;
        internal bool BrainCalm => Time.time < calmUntil;
        /// <summary>Provoked, hunting, or born angry: the fight code is in charge.</summary>
        public bool BrainWantsFight => hostile || hunter || IsBoss;
        /// <summary>Its current target is inside its personal space (Rustback: 8 m by day, 11 m at night, +1.5).</summary>
        public bool BrainInPersonalSpace
        {
            get
            {
                if (player == null || !player.Alive || player.Transform == null) return false;
                float space = GM != null && GM.DayCycle.IsNight ? NightPersonalSpace : DayPersonalSpace;
                return FlatDistance(player.Transform.position) < space + 1.5f;
            }
        }
        private bool BrainTellVisible => state == State.Watch || warnStart >= 0f;
        private bool BrainEngaged => hostile || hunter || IsEngaged || state == State.Retreat || state == State.Stagger || state == State.Recover;

        private void AttachBrain()
        {
            if (replica) return;
            BrainProfile p = SpeciesBrains.For(Data);
            if (p == null) return;
            brain = gameObject.AddComponent<Brain>();
            brain.Init(this, p);
            brain.Chooser = new SoftmaxChooser(); // T5 part b: scores from the rules and the modules, picked by softmax
            brain.Add(new Needs());               // first, so the later modules score on top of the needs-scaled base
            brain.Add(new Memory());
            foreach (System.Func<BrainModule> make in p.Modules) brain.Add(make());
            if (hostile) brain.Awareness.Raise(brain.Awareness.Get(player), 1f, player != null ? player.Transform.position : transform.position);
        }

        /// <summary>Replaces UpdateSenses + TemperamentTick when a Brain is attached.</summary>
        private void BrainSense(bool playerOk, float distance, bool night, float dt)
        {
            brain.Think(dt, BrainTellVisible, BrainEngaged);
            awareness = brain.Awareness.FocusLevel;
            aware = brain.Awareness.Stage != AwareStage.Unaware || hostile;
            Track t = player != null ? brain.Awareness.Get(player, false) : null;
            if (t != null && Time.time - t.LastSensed < 0.3f)
            {
                lastSensed = t.LastSensed;
                lastKnown = t.LastKnown;
            }

            // Scuttler rule kept: a lamp beam on a lone Scuttler at night makes it flinch back for 2 s.
            beamOnMe = night && playerOk && Data.role == CreatureRole.Fodder && LampBeamOnMe(distance);
            if (beamOnMe && Time.time >= beamFlinchReady && PackStrength() < 3 && !brain.TellDemanded &&
                (state == State.Wander || state == State.Watch || state == State.Circle || state == State.Chase || state == State.Investigate))
            {
                beamFlinchReady = Time.time + 4f;
                Sfx.PlayAt(Sfx.Hiss, transform.position, 0.4f);
                BrainFlee(player.Transform.position, 2f, Herd.FleeHeading(transform.position, player.Transform.position));
            }
        }

        /// <summary>Runs the calm-time states for a Brain. False: a fight state, Creature's own code runs it.</summary>
        private bool BrainTick(float speed, bool playerOk, float distance, bool night)
        {
            if (state != State.Wander && state != State.Investigate && state != State.Watch && state != State.Flee) return false;

            if (brain.TellDemanded)
            {
                DemandedTellTick(playerOk);
                return true;
            }
            if (brain.Driver != null && brain.Driver.Drive(speed, playerOk)) return true; // a module (hunting, stealing) moves it
            if (brain.ChoiceDue) Execute(brain.Choose());

            switch (state)
            {
                case State.Wander:
                    if (CallWalk(speed)) break;
                    if (brainGrazing || brain.HoldStill || (Sleeping && !aware))
                    {
                        agent.speed = 0f;
                        if (agent.enabled && agent.isOnNavMesh && agent.hasPath) agent.ResetPath();
                        break;
                    }
                    agent.speed = speed * 0.5f;
                    if (KeepOutOfLight()) break;
                    if (Time.time >= nextWander || Arrived(0.5f)) PickWander();
                    break;

                case State.Watch:
                    if (brainTerritorial && TerritorialWarning(playerOk, night)) break; // up close: rear up, paw, then charge
                    if (warnStart < 0f && agent.enabled && agent.isOnNavMesh && !agent.isStopped)
                    {
                        agent.isStopped = true;
                        agent.ResetPath();
                    }
                    Track f = brain.Awareness.Focus;
                    Vector3 look = f != null ? (f.Who != null && f.Who.Transform != null && Time.time - f.LastSensed < 1f ? f.Who.Transform.position : f.LastKnown) : lastKnown;
                    Face(look - transform.position);
                    if (Time.time >= nextGrowl)
                    {
                        nextGrowl = Time.time + Random.Range(2.5f, 4f);
                        Sfx.PlayAt(Data.role == CreatureRole.Tank ? Sfx.Charge : Sfx.Tell, transform.position, 0.25f); // the soft call
                    }
                    break;

                case State.Investigate:
                    agent.speed = speed * 0.55f;
                    Track focus = brain.Awareness.Focus;
                    Vector3 goal = focus != null ? focus.LastKnown : lastKnown;
                    MoveTo(goal);
                    if (Time.time >= stateUntil || FlatDistance(goal) < 2f)
                    {
                        if (agent.enabled && agent.isOnNavMesh) agent.ResetPath();
                        SetState(State.Watch); // arrived: look around
                        nextGrowl = Time.time + 1f;
                    }
                    break;

                case State.Flee:
                    agent.speed = speed * 1.4f;
                    if (Time.time >= stateUntil)
                    {
                        SetState(State.Wander);
                        break;
                    }
                    if (Time.time < nextPath) break;
                    nextPath = Time.time + 1f;
                    Vector3 h = brain.FleeHeading.sqrMagnitude > 0.01f ? brain.FleeHeading : Herd.FleeHeading(transform.position, lastKnown);
                    SetDestinationNear(transform.position + h * 12f, 6f);
                    break;
            }
            return true;
        }

        /// <summary>Carries out the Brain's choice.</summary>
        private void Execute(BrainAction a)
        {
            if (brain.ModuleExecutes(a)) return;
            // A flight in progress runs its course: the meter falling out of Alert mid-run must not stop the herd after two steps.
            if (state == State.Flee && Time.time < stateUntil && a != BrainAction.Flee && a != BrainAction.Attack) return;
            Track f = brain.Awareness.Focus;
            brainTerritorial = false;
            switch (a)
            {
                case BrainAction.Graze:
                case BrainAction.Rest:
                    if (state != State.Wander || !brainGrazing) SetState(State.Wander);
                    brainGrazing = true;
                    break;

                case BrainAction.Wander:
                    if (state != State.Wander || brainGrazing)
                    {
                        SetState(State.Wander);
                        PickWander();
                    }
                    brainGrazing = false;
                    break;

                case BrainAction.Tell:
                case BrainAction.CallHerd:
                    brainGrazing = false;
                    if (state != State.Watch)
                    {
                        SetState(State.Watch);
                        nextGrowl = 0f; // the call right away
                    }
                    if (a == BrainAction.CallHerd && f != null) Herd.Alarm(brain, f.LastKnown, f.Who);
                    break;

                case BrainAction.Investigate:
                case BrainAction.Stalk:
                    brainGrazing = false;
                    if (state != State.Investigate) SetState(State.Investigate, 12f);
                    break;

                case BrainAction.Flee:
                    brainGrazing = false;
                    if (state != State.Flee)
                    {
                        Vector3 threat = f != null ? f.LastKnown : transform.position - transform.forward;
                        Vector3 heading = brain.Awareness.Alarmed && brain.FleeHeading.sqrMagnitude > 0.01f
                            ? brain.FleeHeading
                            : Herd.Scatter(Herd.FleeHeading(transform.position, threat, brain.Profile.DownwindBias), brain.Random);
                        if (!brain.Awareness.Alarmed)
                        {
                            Herd.Alarm(brain, threat, f?.Who); // its own alarm call (once per episode)
                            brain.Awareness.Alarmed = true;
                        }
                        BrainFlee(threat, Random.Range(4f, 6f), heading);
                    }
                    break;

                case BrainAction.Attack:
                    brainGrazing = false;
                    if (BrainWantsFight)
                    {
                        if (player != null && state != State.Chase) SetState(State.Chase);
                        break;
                    }
                    if (f == null || f.Who == null)
                    {
                        if (state != State.Investigate) SetState(State.Investigate, 12f);
                        break;
                    }
                    if (brain.Profile.Response == AlertResponse.Territorial)
                    {
                        brainTerritorial = true; // warn first (TerritorialWarning in the Watch state charges if you stay)
                        if (state != State.Watch) SetState(State.Watch);
                        break;
                    }
                    BecomeHostile(f.LastKnown, f.Who);
                    SetState(State.Chase);
                    break;

                case BrainAction.EatCarcass:
                    if (state != State.Wander) SetState(State.Wander);
                    brainGrazing = true;
                    break;
            }
        }

        private void BrainFlee(Vector3 threat, float seconds, Vector3 heading)
        {
            brain.FleeHeading = heading;
            lastKnown = threat;
            SetState(State.Flee, seconds);
            nextPath = 0f;
        }

        /// <summary>The fight code wanted to strike before the tell: stop, face the target and show the tell until it's served.</summary>
        private void BrainDemandTell()
        {
            if (!brain.TellDemanded) brain.Awareness.Note("tell demanded before the strike");
            brain.TellDemanded = true;
            brainGrazing = false;
            if (state != State.Watch)
            {
                SetState(State.Watch);
                nextGrowl = 0f;
            }
        }

        private void DemandedTellTick(bool playerOk)
        {
            if (playerOk) Face(player.Transform.position - transform.position);
            if (Time.time >= nextGrowl)
            {
                nextGrowl = Time.time + Random.Range(2.5f, 4f);
                Sfx.PlayAt(Data.role == CreatureRole.Tank ? Sfx.Charge : Sfx.Tell, transform.position, 0.3f);
            }
            if (!brain.Awareness.MayStrike && playerOk) return;
            brain.TellDemanded = false;
            SetState(playerOk && BrainWantsFight ? State.Chase : State.Wander);
        }

        /// <summary>The Brain's verdict on gunfire near a territorial creature: hostile (the strike still waits for the tell).</summary>
        internal void BrainProvoke(Vector3 threat, ICreatureTarget who) => BecomeHostile(threat, who);

        /// <summary>Head down while grazing (the other poses come from the state).</summary>
        private void BrainPose(ref float pitch)
        {
            if (state == State.Wander && brainGrazing && rig.Speed < 0.3f) pitch = Data.role == CreatureRole.Grazer ? 3f : 14f; // a Kiter lowers its neck instead (KiterBody.Graze)
        }
    }
}
