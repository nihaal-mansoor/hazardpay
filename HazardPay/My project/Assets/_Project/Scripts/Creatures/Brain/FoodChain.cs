using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// The food chain (docs/BUILD-PLAN.md T5.7). A species whose profile lists <see cref="BrainProfile.Prey"/> is a predator:
    /// hungry at night (a little by day) it picks the nearest prey animal it can see or smell, stalks it slowly, charges
    /// when it is close or the prey has noticed it, shows a short tell (the Watch pose) and bites. A kill leaves an ordinary
    /// carcass (no credit for the crew) that scavengers may then eat or drag away. The prey side of the same module notices
    /// a hunting predator nearby and runs.
    /// </summary>
    public class FoodChain : BrainModule
    {
        /// <summary>Tests: scales the damage of a bite.</summary>
        public static float BiteScale = 1f;
        /// <summary>How far a predator looks for prey.</summary>
        public const float HuntRange = 40f;
        /// <summary>A hunting predator this close is noticed by its prey.</summary>
        public const float PreyNotices = 14f;

        public Creature Quarry { get; private set; }
        /// <summary>The prey it has its eye on (before any hunt), or null.</summary>
        public Creature Candidate => candidate != null && !candidate.IsDead ? candidate : null;
        public bool Hunting => Brain != null && Brain.Driver == this;
        public int Bites { get; private set; }
        public int Kills { get; private set; }
        public int Hunts { get; private set; }
        public string Phase => phase.ToString();

        private enum Stage { Stalk, Charge, Windup }
        private Stage phase;
        private float nextScan, nextWatch, huntStart, biteAt, lastSeenAt;
        private Creature candidate;
        private Vector3 lastSeen;

        private string[] Prey => Brain.Profile.Prey;

        public bool IsPrey(Creature c)
        {
            if (c == null || c == Creature || c.IsDead || c.IsReplica) return false;
            foreach (string s in Prey) if (s == c.Data.displayName) return true;
            return false;
        }

        public override void Tick(float dt)
        {
            if (Prey.Length > 0 && Time.time >= nextScan)
            {
                nextScan = Time.time + 0.7f + (float)Brain.Random.NextDouble() * 0.3f;
                candidate = Hunting ? Quarry : FindPrey();
            }
            if (Time.time >= nextWatch)
            {
                nextWatch = Time.time + 0.5f;
                WatchForPredators();
            }
        }

        private Creature FindPrey()
        {
            Creature best = null;
            float bd = HuntRange;
            Vector3 me = Creature.transform.position;
            foreach (Creature c in Creature.Alive)
            {
                if (!IsPrey(c) || c.Airborne) continue;
                float d = Senses.Flat(c.transform.position - me);
                if (d >= bd) continue;
                // It has to see or smell it: close by (a predator smells a herd that near), or a clear line (a herd behind a ridge is not a target).
                if (d > 25f && !Senses.Clear(Creature, me + Vector3.up * 0.5f, c.transform.position + Vector3.up * 0.5f)) continue;
                best = c;
                bd = d;
            }
            return best;
        }

        /// <summary>The prey side: a hunting predator nearby that eats my species makes me nervous, then run.</summary>
        private void WatchForPredators()
        {
            if (Creature.BrainWantsFight || Brain.Driver != null) return;
            Vector3 me = Creature.transform.position;
            foreach (Brain b in Brain.All)
            {
                if (b == null || b == Brain || b.Creature == null || b.Creature.IsDead) continue;
                FoodChain f = b.Get<FoodChain>();
                if (f == null || !f.Hunting || !f.IsPrey(Creature)) continue;
                float d = Senses.Flat(b.transform.position - me);
                float notices = b.Profile.HuntNoticeRange;
                if (d > notices) continue;
                // Herd animals smell it; the closer it comes the more certain they are.
                float amount = 0.3f + 0.4f * (1f - d / notices);
                Brain.Awareness.Raise(Brain.Awareness.Anonymous(b.transform.position), amount, b.transform.position);
                Brain.Awareness.Note($"a {b.Profile.Species} is hunting nearby ({d:0} m)");
            }
        }

        public override void Score(ActionScores s)
        {
            if (Prey.Length == 0 || candidate == null || Brain.Driver != null) return;
            if (Brain.Awareness.Stage != AwareStage.Unaware || Creature.BrainWantsFight) return;
            float hunger = Brain.Needs != null ? Brain.Needs.Hunger : 0.5f;
            float time = Brain.Night ? 1f : 0.08f; // mainly at night
            s[BrainAction.Hunt] = Mathf.Clamp01(0.25f + hunger) * time * 1.3f;
        }

        public override bool Execute(BrainAction action)
        {
            if (action != BrainAction.Hunt) return false;
            if (candidate == null || candidate.IsDead || !Brain.Take(this)) return true; // nothing to hunt after all: stay put this round
            Quarry = candidate;
            phase = Stage.Stalk;
            huntStart = Time.time;
            lastSeen = Quarry.transform.position;
            lastSeenAt = Time.time;
            biteAt = 0f;
            Hunts++;
            Brain.Awareness.Note($"hunting a {Quarry.Data.displayName}");
            return true;
        }

        public override bool Drive(float speed, bool playerOk)
        {
            if (Quarry == null || Quarry.IsDead || Quarry.Airborne) return End(Quarry != null && Quarry.IsDead);
            if (Time.time - huntStart > 60f) return End(false);
            // Something else comes first: a contractor it has noticed (the normal temperament takes over).
            if (Brain.Awareness.Stage != AwareStage.Unaware) return End(false);

            Vector3 q = Quarry.transform.position;
            float d = Creature.EcoDistance(q);
            bool sees = d < 25f || Senses.Clear(Creature, Creature.transform.position + Vector3.up * 0.5f, q + Vector3.up * 0.5f);
            if (sees)
            {
                lastSeen = q;
                lastSeenAt = Time.time;
            }
            else if (Time.time - lastSeenAt > Memory.FadeSeconds) return End(false);
            Vector3 goal = sees ? q : lastSeen;
            float reach = Creature.BodyRadius + Quarry.BodyRadius + 0.5f;

            switch (phase)
            {
                case Stage.Stalk:
                    Creature.EcoMove(goal, speed * 0.55f);
                    bool noticed = Quarry.Brain != null && Quarry.Brain.Awareness.Stage != AwareStage.Unaware;
                    if (d < Brain.Profile.HuntChargeRange || noticed) phase = Stage.Charge;
                    break;

                case Stage.Charge:
                    Creature.EcoMove(goal, speed * 1.35f);
                    if (sees && d <= reach + 0.3f)
                    {
                        phase = Stage.Windup;
                        biteAt = Time.time + 0.6f; // the tell before the first bite
                    }
                    else if (!sees && Creature.EcoDistance(lastSeen) < 2f) return End(false); // it was gone when it got there
                    break;

                case Stage.Windup:
                    Creature.EcoTell(q, true);
                    if (d > reach + 1.8f)
                    {
                        phase = Stage.Charge;
                        break;
                    }
                    if (Time.time < biteAt) break;
                    Bite();
                    if (Quarry == null || Quarry.IsDead) return End(true);
                    biteAt = Time.time + 1.1f; // the next bite shows a tell again
                    break;
            }
            return true;
        }

        private void Bite()
        {
            float damage = Creature.Data.attackDamage * 0.9f * BiteScale;
            Quarry.EcoBitten(Creature, damage);
            Bites++;
            HazardPay.Core.Sfx.PlayAt(HazardPay.Core.Sfx.Hiss, Creature.transform.position, 0.4f);
            if (Brain.Needs != null) Brain.Needs.Feed(0.04f);
        }

        /// <summary>Ends the hunt (a kill feeds it a lot). Always returns false: the Brain chooses again.</summary>
        private bool End(bool killed)
        {
            if (killed)
            {
                Kills++;
                if (Brain.Needs != null) Brain.Needs.Feed(0.5f);
                Brain.Awareness.Note("the hunt ended in a kill");
            }
            else Brain.Awareness.Note("the hunt ended");
            Quarry = null;
            candidate = null;
            nextScan = Time.time + 2f;
            Brain.Release(this);
            return false;
        }

        public override void Interrupt() { if (Hunting) End(false); }

        public override void OnHurt(ICreatureTarget by, Vector3 at) { if (Hunting) End(false); }

        public override string Describe()
        {
            if (Prey.Length == 0) return nextWatch > 0f ? "food chain: prey only" : null;
            return $"food chain: eats {string.Join(", ", Prey)}; {(Hunting ? $"hunting {Quarry?.name} ({phase})" : candidate != null ? $"sees {candidate.name}" : "no prey in view")}; hunts {Hunts}, bites {Bites}, kills {Kills}";
        }
    }
}
