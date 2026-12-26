using System;
using System.Collections.Generic;
using HazardPay.Data;

namespace HazardPay.Creatures
{
    /// <summary>One species' senses (docs/BUILD-PLAN.md T5.2): a weight per sense (main sense 1.0, others 0.15-0.4) and ranges.</summary>
    [Serializable]
    public class SenseProfile
    {
        public float Sight = 0.4f, Hearing = 0.4f, Smell = 0.4f, Vibration = 0.3f;
        /// <summary>Daylight sight range (m), before light level and the target's stance.</summary>
        public float SightRange = 22f;
        /// <summary>Full field of view (degrees).</summary>
        public float Fov = 140f;
        /// <summary>Scales how far footsteps and noises carry for this species (1 = as loud as they are).</summary>
        public float HearingRange = 1f;
        /// <summary>Smell range (m) across the wind; the plume reaches 2.5x this downwind of the source.</summary>
        public float SmellRange = 10f;
        /// <summary>A sprinting contractor is felt this far away (m); a driven buggy three times as far.</summary>
        public float VibrationRange = 8f;

        public string MainSense
        {
            get
            {
                float m = Math.Max(Math.Max(Sight, Hearing), Math.Max(Smell, Vibration));
                return m == Sight ? "sight" : m == Hearing ? "hearing" : m == Smell ? "smell" : "vibration";
            }
        }
    }

    /// <summary>What an Alert creature does about you (its temperament).</summary>
    public enum AlertResponse
    {
        /// <summary>Runs, and its alarm call sends the herd running.</summary>
        Flee,
        /// <summary>Attacks (after its tell).</summary>
        Attack,
        /// <summary>Watches you from a distance; inside its personal space it warns, then charges (the Rustback).</summary>
        Territorial,
        /// <summary>Skittish by day (flees with the herd), a pack hunter at night (the Scuttler).</summary>
        FleeByDayHuntByNight,
        /// <summary>Lies in wait (the Chameleon): its module decides when to strike; on its own it only watches.</summary>
        Ambush
    }

    /// <summary>
    /// Everything the Brain needs to know about a species. Add one in <see cref="SpeciesBrains"/> to give a species a Brain
    /// (see the "How to add a species" guide in docs/BUILD-PLAN.md, T5 part a "In the game").
    /// </summary>
    [Serializable]
    public class BrainProfile
    {
        public string Species;
        public SenseProfile Senses = new SenseProfile();
        public AlertResponse Response = AlertResponse.Flee;
        /// <summary>Awareness gained per second by the main sense at full strength.</summary>
        public float Gain = 0.9f;
        /// <summary>Awareness lost per second when nothing is sensed (x0.7 at night: they stay jumpy).</summary>
        public float Decay = 0.12f;
        /// <summary>Herd animals answer each other's alarm calls within <see cref="HerdRadius"/> (same species).</summary>
        public bool Herd = true;
        public float HerdRadius = 30f;
        /// <summary>Share of idle time spent grazing in place (the rest is wandering).</summary>
        public float GrazeShare = 0.4f;
        /// <summary>Seconds of visible tell before it may act (the fairness rule's minimum is 1.0).</summary>
        public float TellSeconds = 1.1f;
        /// <summary>How much of a fleeing heading comes from the wind (the rest is straight away from the threat). Kiters: 0.75.</summary>
        public float DownwindBias = 0.45f;
        /// <summary>Species (display names) this one hunts, mainly at night (the food chain). Empty: not a predator.</summary>
        public string[] Prey = System.Array.Empty<string>();
        /// <summary>Prey notices this hunter from this close (a camouflaged one gets much nearer).</summary>
        public float HuntNoticeRange = FoodChain.PreyNotices;
        /// <summary>A stalking hunter breaks into a charge inside this range.</summary>
        public float HuntChargeRange = 14f;
        /// <summary>Kilograms this species can drag when it steals a body (several thieves add up). 0: not a thief.</summary>
        public float CarryKg;
        /// <summary>Module factories: each creature of the species gets one of each on the host (see "How to add a module").</summary>
        public List<Func<BrainModule>> Modules = new List<Func<BrainModule>>();
    }

    /// <summary>The species that have a Brain. A species missing here keeps the old Creature behaviour.</summary>
    public static class SpeciesBrains
    {
        private static readonly Dictionary<string, BrainProfile> profiles = new Dictionary<string, BrainProfile>();
        private static bool built;

        /// <summary>The profile for a species (by display name), or null (no Brain: the old behaviour).</summary>
        public static BrainProfile For(CreatureData data)
        {
            if (data == null) return null;
            Build();
            return profiles.TryGetValue(data.displayName, out BrainProfile p) ? p : null;
        }

        /// <summary>Adds or replaces a species' profile (new species register here, or from their own static setup).</summary>
        public static void Register(BrainProfile p)
        {
            Build();
            profiles[p.Species] = p;
        }

        public static IEnumerable<BrainProfile> All
        {
            get
            {
                Build();
                return profiles.Values;
            }
        }

        private static void Build()
        {
            if (built) return;
            built = true;

            // Scuttler: small skittering scavenger. Ears first (hearing 1.0), feels footsteps; poor eyes, a fair nose.
            profiles["Scuttler"] = new BrainProfile
            {
                Species = "Scuttler",
                Senses = new SenseProfile
                {
                    Hearing = 1f, Vibration = 0.4f, Sight = 0.35f, Smell = 0.3f,
                    SightRange = 22f, Fov = 150f, HearingRange = 1f, SmellRange = 9f, VibrationRange = 7f
                },
                Response = AlertResponse.FleeByDayHuntByNight,
                Gain = 1.0f, Decay = 0.14f, Herd = true, HerdRadius = 30f, GrazeShare = 0.35f, TellSeconds = 1.1f,
                // The scavenger of the plains: eats unattended bodies, drags small ones home, steals from the careless, and
                // at night harries the Kiter herds.
                Prey = new[] { "Kiter" },
                CarryKg = 70f,
                Modules = { () => new Scavenger(), () => new FoodChain() }
            };

            // Rustback: big territorial grazer. Nose first (smell 1.0): approach from downwind. Wide but short sight.
            profiles["Rustback"] = new BrainProfile
            {
                Species = "Rustback",
                Senses = new SenseProfile
                {
                    Smell = 1f, Sight = 0.35f, Hearing = 0.3f, Vibration = 0.25f,
                    SightRange = 20f, Fov = 170f, HearingRange = 0.8f, SmellRange = 14f, VibrationRange = 10f
                },
                Response = AlertResponse.Territorial,
                Gain = 0.8f, Decay = 0.1f, Herd = true, HerdRadius = 30f, GrazeShare = 0.6f, TellSeconds = 1.3f
            };

            // Kiter: a gentle herd grazer on stilt legs. Nose first (the wind matters most); poor ears and eyes. Never fights:
            // it bolts downwind with the herd, and floats away when panicked (KiterBehaviour).
            profiles["Kiter"] = new BrainProfile
            {
                Species = "Kiter",
                Senses = new SenseProfile
                {
                    Smell = 1f, Hearing = 0.4f, Sight = 0.3f, Vibration = 0.2f,
                    SightRange = 24f, Fov = 200f, HearingRange = 0.9f, SmellRange = 20f, VibrationRange = 6f
                },
                Response = AlertResponse.Flee,
                Gain = 0.9f, Decay = 0.12f, Herd = true, HerdRadius = 30f, GrazeShare = 0.65f, TellSeconds = 1.2f,
                DownwindBias = 0.75f,
                Modules = { () => new KiterBehaviour() }
            };

            // Chameleon: a lone ambush predator. It feels the ground (vibration 1.0) and watches; poor ears and nose.
            // It lies still near the Kiter herds (ChameleonBehaviour) and hunts them at night (FoodChain).
            profiles["Chameleon"] = new BrainProfile
            {
                Species = "Chameleon",
                Senses = new SenseProfile
                {
                    Vibration = 1f, Sight = 0.5f, Hearing = 0.2f, Smell = 0.15f,
                    SightRange = 18f, Fov = 300f, HearingRange = 0.7f, SmellRange = 6f, VibrationRange = 14f
                },
                Response = AlertResponse.Ambush,
                Gain = 0.9f, Decay = 0.12f, Herd = false, GrazeShare = 1f, TellSeconds = 1.1f,
                Prey = new[] { "Kiter" },
                HuntNoticeRange = 6f, HuntChargeRange = 7f,
                Modules = { () => new FoodChain(), () => new ChameleonBehaviour() }
            };

            // The Stalker: it hears everything. Its own module moves it for its whole life (Creatures/Stalker).
            profiles["Stalker"] = new BrainProfile
            {
                Species = "Stalker",
                Senses = new SenseProfile
                {
                    Hearing = 1f, Sight = 0.4f, Vibration = 0.4f, Smell = 0.3f,
                    SightRange = 45f, Fov = 320f, HearingRange = 2f, SmellRange = 20f, VibrationRange = 20f
                },
                Response = AlertResponse.Ambush,
                Gain = 1f, Decay = 0.05f, Herd = false, GrazeShare = 1f,
                Modules = { () => new StalkerMind() }
            };
        }
    }
}
