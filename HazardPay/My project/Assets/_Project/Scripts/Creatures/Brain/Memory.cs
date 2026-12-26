using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// What a creature remembers (docs/BUILD-PLAN.md T5.5):
    /// last-known positions that fade over 30 s (<see cref="Recall"/>), places where it was hurt (it won't wander back to them
    /// for the rest of the day), and a grudge per contractor: after being shot, that contractor fills its awareness meter faster
    /// for the rest of the day (x1.35 per hit, at most x2).
    /// </summary>
    public class Memory : BrainModule
    {
        public const float FadeSeconds = 30f;
        public const float AvoidRadius = 12f;
        public const float GrudgeStep = 0.35f, GrudgeMax = 1f;

        private struct Spot { public Vector3 At; public int Day; }
        private sealed class Grudge { public float Level; public int Day; }

        private readonly List<Spot> hurtSpots = new List<Spot>();
        private readonly Dictionary<ICreatureTarget, Grudge> grudges = new Dictionary<ICreatureTarget, Grudge>();

        public int HurtSpots => hurtSpots.Count;

        /// <summary>The day the memories belong to (a new cycle or day wipes grudges and hurt spots).</summary>
        public static int DayKey
        {
            get
            {
                GameManager gm = GameManager.Instance;
                return gm == null ? 0 : gm.Cycle * 100 + gm.Day;
            }
        }

        public override void OnHurt(ICreatureTarget by, Vector3 at)
        {
            int day = DayKey;
            hurtSpots.Add(new Spot { At = Creature.transform.position, Day = day });
            if (hurtSpots.Count > 8) hurtSpots.RemoveAt(0);
            if (by == null) return;
            if (!grudges.TryGetValue(by, out Grudge g) || g.Day != day) grudges[by] = g = new Grudge { Day = day };
            g.Level = Mathf.Min(GrudgeMax, g.Level + GrudgeStep);
            Brain.Awareness.Note($"grudge against {(by.Transform != null ? by.Transform.name : "?")} ({g.Level:0.00})");
        }

        /// <summary>A grudge fills the meter faster: 1 to 2 times.</summary>
        public override float SenseGain(Track track, SenseReading reading) => 1f + GrudgeOf(track.Who);

        public float GrudgeOf(ICreatureTarget who)
        {
            if (who == null || !grudges.TryGetValue(who, out Grudge g) || g.Day != DayKey) return 0f;
            return g.Level;
        }

        /// <summary>True if <paramref name="p"/> is near a place where it was hurt today.</summary>
        public bool Avoids(Vector3 p)
        {
            int day = DayKey;
            foreach (Spot s in hurtSpots)
                if (s.Day == day && Senses.Flat(s.At - p) < AvoidRadius) return true;
            return false;
        }

        /// <summary>Where it last sensed <paramref name="who"/>, if that was within the last 30 s.</summary>
        public bool Recall(ICreatureTarget who, out Vector3 at, out float confidence)
        {
            at = default;
            confidence = 0f;
            Track t = Brain.Awareness.Get(who, false);
            if (t == null) return false;
            float age = Time.time - t.LastSensed;
            if (age > FadeSeconds) return false;
            at = t.LastKnown;
            confidence = 1f - age / FadeSeconds;
            return true;
        }

        public override void Tick(float dt)
        {
            // Sounds and smells with nobody attached are forgotten after 30 s (a target's track stays: its meter decays on its own).
            if (hurtSpots.Count > 0 && hurtSpots[0].Day != DayKey) hurtSpots.RemoveAll(s => s.Day != DayKey);
            Brain.Awareness.Tracks.RemoveAll(t => t.Who == null && t.Level <= 0f && Time.time - t.LastSensed > FadeSeconds);
        }

        public override string Describe() => $"memory: {hurtSpots.Count} hurt spots, {grudges.Count} grudges";
    }
}
