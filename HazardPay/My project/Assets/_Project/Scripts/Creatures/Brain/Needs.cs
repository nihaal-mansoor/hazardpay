using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// What a creature wants right now (docs/BUILD-PLAN.md T5.4): hunger, fear, rest and territory, each 0 to 1. They drift
    /// with time and with events, and they scale the action scores before the softmax pick, so a hungry animal grazes
    /// longer, a frightened one stays jumpy, a tired one lies down, and one far from home heads back.
    /// Only the calm choices are touched: once a creature is Suspicious or Alert (or fighting) the temperament decides.
    /// </summary>
    public class Needs : BrainModule
    {
        /// <summary>Seconds for hunger to climb from 0 to 1 (about five minutes: a creature feeds a few times a day).</summary>
        public const float HungerSeconds = 300f;
        /// <summary>Seconds for fear to fade from 1 to 0.</summary>
        public const float FearSeconds = 25f;

        public float Hunger, Fear, Rest, Territory;

        /// <summary>Tests: needs stop drifting.</summary>
        public bool Frozen;

        public override void OnAttach()
        {
            Hunger = 0.15f + (float)Brain.Random.NextDouble() * 0.45f;
            Rest = (float)Brain.Random.NextDouble() * 0.3f;
        }

        /// <summary>Food eaten (or a kill made): hunger falls by <paramref name="amount"/>.</summary>
        public void Feed(float amount) => Hunger = Mathf.Clamp01(Hunger - amount);

        public override void Tick(float dt)
        {
            if (Frozen) return;
            float night = Brain.Night ? 1.15f : 1f;
            bool grazing = Brain.Action == BrainAction.Graze;
            bool resting = Brain.Action == BrainAction.Rest;

            Hunger = Mathf.Clamp01(Hunger + dt / HungerSeconds * night);
            if (grazing && Creature.Data.role != HazardPay.Data.CreatureRole.Fodder) Hunger = Mathf.Clamp01(Hunger - dt / 70f); // grazers feed as they graze
            Fear = Mathf.Max(0f, Fear - dt / FearSeconds);
            float moving = Creature.Rig != null ? Creature.Rig.Speed : 0f;
            Rest = Mathf.Clamp01(Rest + (moving > 0.5f ? dt / 420f : resting || grazing ? -dt / 100f : dt / 900f));

            float leash = Creature.HomeRadius;
            Territory = leash > 0f ? Mathf.Clamp01((Senses.Flat(Creature.transform.position - Creature.Home) - leash * 0.6f) / (leash * 0.6f)) : 0f;
        }

        public override void OnHurt(ICreatureTarget by, Vector3 at) => Fear = 1f;

        public override void OnStage(AwareStage from, AwareStage to)
        {
            if (to == AwareStage.Alert) Fear = Mathf.Max(Fear, 0.6f);
            else if (to == AwareStage.Suspicious) Fear = Mathf.Max(Fear, 0.25f);
        }

        public override void Score(ActionScores s)
        {
            if (Brain.Awareness.Stage != AwareStage.Unaware || Creature.BrainWantsFight) return;

            // Idle: hunger keeps it grazing, fear keeps it moving, tiredness makes it lie down, distance from home pulls it back.
            s[BrainAction.Graze] *= (0.55f + Hunger * 0.9f) * (1f - 0.7f * Fear);
            s[BrainAction.Wander] *= (0.7f + 0.6f * (1f - Hunger)) * (1f + 0.4f * Fear) * (1f + Territory * 0.5f);
            if (Rest > 0.7f) s.Add(BrainAction.Rest, (Rest - 0.7f) * 3f);
        }

        public override string Describe() => $"needs: hunger {Hunger:0.00}, fear {Fear:0.00}, rest {Rest:0.00}, territory {Territory:0.00}";
    }
}
