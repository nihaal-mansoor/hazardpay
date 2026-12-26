using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>What a Brain can decide to do (the creature carries it out; see Creature.Brain.cs).</summary>
    public enum BrainAction
    {
        Graze,
        Wander,
        Rest,
        /// <summary>The Suspicious tell: stop, head up, turn to the stimulus, freeze, a soft call.</summary>
        Tell,
        Investigate,
        Flee,
        Stalk,
        Attack,
        CallHerd,
        EatCarcass,
        /// <summary>Hunt a prey species (FoodChain).</summary>
        Hunt,
        /// <summary>Go for a body that someone else owns: tug it, drag it off, raid a sled or buggy bed (Scavenger).</summary>
        Steal
    }

    /// <summary>
    /// Scores for every action, filled each decision: the chooser adds base scores, then every module may add or scale.
    /// The chooser picks from them. <see cref="Top"/> feeds the debug view.
    /// </summary>
    public class ActionScores
    {
        public static readonly BrainAction[] Actions = (BrainAction[])System.Enum.GetValues(typeof(BrainAction));
        public readonly float[] Score = new float[Actions.Length];

        public float this[BrainAction a]
        {
            get => Score[(int)a];
            set => Score[(int)a] = value;
        }

        public void Add(BrainAction a, float v) => Score[(int)a] += v;
        public void Clear() => System.Array.Clear(Score, 0, Score.Length);

        public BrainAction Best
        {
            get
            {
                int best = 0;
                for (int i = 1; i < Score.Length; i++)
                    if (Score[i] > Score[best]) best = i;
                return (BrainAction)best;
            }
        }

        public IEnumerable<(BrainAction action, float score)> Top(int n) =>
            Actions.Select(a => (a, this[a])).OrderByDescending(x => x.Item2).Take(n);
    }

    /// <summary>Picks an action from the scores. Part a: <see cref="RuleChooser"/>; part b swaps in a softmax chooser.</summary>
    public interface IActionChooser
    {
        /// <summary>Fills the scores with base scores for this moment.</summary>
        void BaseScores(Brain brain, ActionScores scores);
        /// <summary>Picks from the final scores (after modules had their say).</summary>
        BrainAction Pick(Brain brain, ActionScores scores);
    }

    /// <summary>
    /// A piece of a Brain (part b adds Needs, Memory and the food chain as modules). Every hook is optional; modules are
    /// called in the order they were added. Add one with <c>brain.Add(new MyModule())</c>.
    /// </summary>
    public abstract class BrainModule
    {
        public Brain Brain { get; internal set; }
        public Creature Creature => Brain.Creature;

        /// <summary>Called once when added.</summary>
        public virtual void OnAttach() { }
        /// <summary>Every frame (host only), before the senses.</summary>
        public virtual void Tick(float dt) { }
        /// <summary>Scales how fast a sensed target fills the meter (1 = no change). E.g. a grudge returns 1.5.</summary>
        public virtual float SenseGain(Track track, SenseReading reading) => 1f;
        /// <summary>True: this one may brush against it unnoticed (somebody under a Stilt). Otherwise a touch alarms it at once.</summary>
        public virtual bool IgnoresTouch(ICreatureTarget who) => false;
        /// <summary>Add to (or scale) the action scores before the chooser picks.</summary>
        public virtual void Score(ActionScores scores) { }
        /// <summary>Carry out an action yourself (e.g. EatCarcass). Return true if handled; the default actions run otherwise.</summary>
        public virtual bool Execute(BrainAction action) => false;
        /// <summary>The creature was hurt (by may be null).</summary>
        public virtual void OnHurt(ICreatureTarget by, Vector3 at) { }
        /// <summary>The awareness stage changed.</summary>
        public virtual void OnStage(AwareStage from, AwareStage to) { }
        /// <summary>One line for BrainCommands.Show (or null).</summary>
        public virtual string Describe() => null;

        /// <summary>The smell of a carcass being cut open reached this creature (Noise.Scent).</summary>
        public virtual void OnScent(Vector3 at) { }

        /// <summary>
        /// A module that moves the creature itself (hunting, stealing) calls <c>Brain.Take(this)</c>; from then on this runs every
        /// frame in place of the calm-time states. Return false when it is finished (it must <c>Brain.Release(this)</c> first).
        /// </summary>
        public virtual bool Drive(float speed, bool playerOk) => false;

        /// <summary>Something took the creature away from the module's job (a fight, a hit, a herd alarm): stand down.</summary>
        public virtual void Interrupt() { }
    }

    /// <summary>
    /// Part a's simple rule set (docs/BUILD-PLAN.md, T5 changes): graze/wander when Unaware, the tell and then investigate
    /// when Suspicious, flee or attack by temperament when Alert. Idle choices are weighted-random; the rest is argmax.
    /// </summary>
    public class RuleChooser : IActionChooser
    {
        public void BaseScores(Brain b, ActionScores s)
        {
            Creature c = b.Creature;
            if (c.BrainWantsFight)
            {
                s[BrainAction.Attack] = 1f; // provoked, hunting, or born angry: the fight code takes over (after its tell)
                return;
            }
            switch (b.Awareness.Stage)
            {
                case AwareStage.Unaware:
                    s[BrainAction.Graze] = b.Profile.GrazeShare;
                    s[BrainAction.Wander] = 1f - b.Profile.GrazeShare;
                    if (c.Sleeping) s[BrainAction.Rest] = 2f;
                    break;
                case AwareStage.Suspicious:
                    bool told = b.Awareness.TellTime >= b.Profile.TellSeconds;
                    s[BrainAction.Tell] = told ? 0.3f : 1f;
                    s[BrainAction.Investigate] = told ? 0.8f : 0f;
                    break;
                case AwareStage.Alert:
                    s[AlertAction(b)] = 1f;
                    break;
            }
        }

        public BrainAction Pick(Brain b, ActionScores s)
        {
            if (b.Awareness.Stage == AwareStage.Unaware && !b.Creature.BrainWantsFight)
            {
                // Idle: weighted random between the idle actions (so a herd doesn't move in lockstep).
                float g = Mathf.Max(0f, s[BrainAction.Graze]), w = Mathf.Max(0f, s[BrainAction.Wander]), r = Mathf.Max(0f, s[BrainAction.Rest]);
                if (r > g + w) return BrainAction.Rest;
                return b.Random.NextDouble() * (g + w) < g ? BrainAction.Graze : BrainAction.Wander;
            }
            return s.Best;
        }

        /// <summary>What an Alert creature of this temperament does.</summary>
        public static BrainAction AlertAction(Brain b)
        {
            bool night = b.Night;
            switch (b.Profile.Response)
            {
                case AlertResponse.Flee: return BrainAction.Flee;
                case AlertResponse.Attack: return BrainAction.Attack;
                case AlertResponse.Territorial:
                    return b.Creature.BrainInPersonalSpace ? BrainAction.Attack : BrainAction.Tell; // watch from afar; warn up close
                case AlertResponse.FleeByDayHuntByNight:
                    if (!night) return b.Awareness.Exempt && b.Creature.PackStrength() >= 3 ? BrainAction.Attack : BrainAction.Flee;
                    return BrainAction.Attack;
            }
            return BrainAction.Tell;
        }
    }
}
