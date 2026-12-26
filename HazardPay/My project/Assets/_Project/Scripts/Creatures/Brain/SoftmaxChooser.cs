using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Picks an action by softmax over the scores (docs/BUILD-PLAN.md T5.4): the best scoring action is the most likely, but a
    /// close second still gets its turn, so two animals in the same spot don't always do the same thing. Only actions with a
    /// positive score are candidates. The base scores are the rule set's (<see cref="RuleChooser"/>); the modules (needs,
    /// memory, food chain, scavenging) add to and scale them before the pick.
    /// </summary>
    public class SoftmaxChooser : IActionChooser
    {
        /// <summary>The temperature for idle choices (0.25: sensible, but not predictable).</summary>
        public const float IdleTemperature = 0.25f;
        /// <summary>Once it has noticed something the choice is nearly decisive.</summary>
        public const float AwareTemperature = 0.1f;

        private readonly RuleChooser rules = new RuleChooser();
        private readonly float[] weights = new float[ActionScores.Actions.Length];

        public void BaseScores(Brain brain, ActionScores scores) => rules.BaseScores(brain, scores);

        public BrainAction Pick(Brain b, ActionScores s)
        {
            bool idle = b.Awareness.Stage == AwareStage.Unaware && !b.Creature.BrainWantsFight;
            float t = idle ? IdleTemperature : AwareTemperature;
            float top = 0f;
            int count = 0;
            for (int i = 0; i < s.Score.Length; i++)
            {
                if (s.Score[i] > 0.001f) count++;
                if (s.Score[i] > top) top = s.Score[i];
            }
            if (count == 0) return BrainAction.Wander;
            if (count == 1) return s.Best;

            float sum = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = s.Score[i] > 0.001f ? Mathf.Exp((s.Score[i] - top) / t) : 0f;
                sum += weights[i];
            }
            float roll = (float)b.Random.NextDouble() * sum;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (weights[i] > 0f && roll <= 0f) return (BrainAction)i;
            }
            return s.Best;
        }

        /// <summary>The probability of each action for the given scores (tests and the debug view).</summary>
        public static float[] Probabilities(ActionScores s, float temperature)
        {
            var p = new float[s.Score.Length];
            float top = 0f;
            foreach (float v in s.Score) top = Mathf.Max(top, v);
            float sum = 0f;
            for (int i = 0; i < p.Length; i++)
            {
                p[i] = s.Score[i] > 0.001f ? Mathf.Exp((s.Score[i] - top) / temperature) : 0f;
                sum += p[i];
            }
            if (sum > 0f) for (int i = 0; i < p.Length; i++) p[i] /= sum;
            return p;
        }
    }
}
