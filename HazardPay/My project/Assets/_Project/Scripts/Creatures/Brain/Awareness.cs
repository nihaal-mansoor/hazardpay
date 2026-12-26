using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>Unaware (&lt; 0.3), Suspicious (0.3-0.7: the tell, then investigate), Alert (&gt; 0.7: act by temperament).</summary>
    public enum AwareStage
    {
        Unaware,
        Suspicious,
        Alert
    }

    /// <summary>One thing a creature is aware of: a contractor, or (Who == null) a sound or smell with no one attached yet.</summary>
    public class Track
    {
        public ICreatureTarget Who;
        public float Level;
        public Vector3 LastKnown;
        public float LastSensed = -99f;
        public SenseReading Reading;
        /// <summary>Optional per-target multiplier on how fast the meter fills (part b: grudges). Modules may set it.</summary>
        public float GainScale = 1f;

        public string Name => Who == null ? "(a sound)" : Who is Object o && o != null ? o.name : Who.ToString();
    }

    /// <summary>
    /// The awareness meter (docs/BUILD-PLAN.md T5.3), one per target, plus the fairness rule: a creature can't go from
    /// Unaware to attacking without at least 1.0 s in Suspicious with a visible tell, unless it was touched or shot.
    /// <see cref="TellTime"/> counts the seconds of visible tell in the current episode (reset when it calms back to
    /// Unaware); <see cref="Exempt"/> is set when the creature is touched or shot; <see cref="MayStrike"/> is the gate
    /// <see cref="Creature"/> checks before every attack wind-up.
    /// </summary>
    public class Awareness
    {
        public const float SuspiciousAt = 0.3f, AlertAt = 0.7f;
        /// <summary>The fairness minimum (seconds of visible tell before an attack).</summary>
        public const float MinTell = 1.0f;
        private const float Hysteresis = 0.08f;
        private const int LogSize = 24;

        public readonly List<Track> Tracks = new List<Track>();
        public Track Focus { get; private set; }
        public AwareStage Stage { get; private set; }
        public AwareStage RawStage { get; private set; }
        /// <summary>Seconds of visible tell (while at least Suspicious) in this episode.</summary>
        public float TellTime { get; private set; }
        /// <summary>Touched or shot this episode: it may fight back at once.</summary>
        public bool Exempt { get; private set; }
        /// <summary>A herd alarm made it Alert (it may flee at once; attacking still needs the tell).</summary>
        public bool Alarmed { get; set; }
        public float StageSince { get; private set; }
        /// <summary>When the current episode began (left Unaware), for tests.</summary>
        public float EpisodeStart { get; private set; } = -1f;

        /// <summary>Recent stage changes and events, newest last (for BrainCommands.Show and tests).</summary>
        public readonly List<string> Log = new List<string>();

        /// <summary>The tell needed before an attack for this species (at least <see cref="MinTell"/>).</summary>
        public float TellNeeded = MinTell;

        /// <summary>The fairness gate: a visible tell of at least <see cref="TellNeeded"/> s this episode, or touched/shot.</summary>
        public bool MayStrike => Exempt || TellTime >= TellNeeded;

        public float FocusLevel => Focus != null ? Focus.Level : 0f;

        public Track Get(ICreatureTarget who, bool create = true)
        {
            foreach (Track t in Tracks)
                if (ReferenceEquals(t.Who, who)) return t;
            if (!create) return null;
            var n = new Track { Who = who };
            Tracks.Add(n);
            return n;
        }

        /// <summary>A sound or smell nobody is attached to: one shared track for anonymous stimuli.</summary>
        public Track Anonymous(Vector3 at)
        {
            Track t = Get(null);
            t.LastKnown = at;
            t.LastSensed = Time.time;
            return t;
        }

        /// <summary>Raises a track (a jolt from a noise, an alarm, a touch).</summary>
        public void Raise(Track t, float amount, Vector3 at)
        {
            if (t == null) return;
            t.Level = Mathf.Clamp01(t.Level + amount);
            t.LastKnown = at;
            t.LastSensed = Time.time;
        }

        /// <summary>A module showed its own visible tell for the full time (the Chameleon's eyes tracking you): it may strike.</summary>
        public void ServeTell(string why)
        {
            if (TellTime >= TellNeeded) return;
            TellTime = TellNeeded;
            Note("tell served: " + why);
        }

        public void MarkExempt(string why)
        {
            if (!Exempt) Note("exempt: " + why);
            Exempt = true;
        }

        /// <summary>Everything forgotten (gave up, calmed down): the next attack needs a fresh tell.</summary>
        public void Clear()
        {
            foreach (Track t in Tracks) t.Level = 0f;
            ResetEpisode();
            SetStage(AwareStage.Unaware);
        }

        /// <summary>Drops tracks of targets that are gone.</summary>
        public void Prune() => Tracks.RemoveAll(t => t.Who != null && (t.Who is Object o && o == null || !t.Who.Alive) && t.Level <= 0f);

        /// <summary>
        /// Picks the focus (highest meter) and the stage. <paramref name="tellVisible"/>: the creature is showing a tell
        /// this frame. <paramref name="engaged"/>: it is fighting (the episode doesn't end while it fights).
        /// </summary>
        public void Tick(float dt, bool tellVisible, bool engaged)
        {
            Focus = null;
            foreach (Track t in Tracks)
                if (Focus == null || t.Level > Focus.Level) Focus = t;
            float level = FocusLevel;

            // Raw stage with a little hysteresis.
            AwareStage raw = RawStage;
            if (level >= AlertAt) raw = AwareStage.Alert;
            else if (level >= SuspiciousAt) raw = raw == AwareStage.Alert && level > AlertAt - Hysteresis ? AwareStage.Alert : AwareStage.Suspicious;
            else if (raw != AwareStage.Unaware && level > SuspiciousAt - Hysteresis) raw = AwareStage.Suspicious;
            else raw = AwareStage.Unaware;
            RawStage = raw;

            if (raw == AwareStage.Unaware && !engaged)
            {
                if (Stage != AwareStage.Unaware) ResetEpisode();
                SetStage(AwareStage.Unaware);
                return;
            }
            if (EpisodeStart < 0f) EpisodeStart = Time.time;

            // The tell counts while it is at least Suspicious (or fighting) and showing it.
            if (tellVisible) TellTime += dt;

            // Alert only after the tell (or a touch, a shot, a herd alarm): it always passes through Suspicious.
            AwareStage stage = raw == AwareStage.Unaware ? AwareStage.Suspicious : raw;
            if (stage == AwareStage.Alert && !MayStrike && !Alarmed) stage = AwareStage.Suspicious;
            SetStage(stage);
        }

        private void ResetEpisode()
        {
            TellTime = 0f;
            Exempt = false;
            Alarmed = false;
            EpisodeStart = -1f;
        }

        private void SetStage(AwareStage s)
        {
            if (s == Stage) return;
            Note($"{Stage} -> {s} (meter {FocusLevel:0.00}, tell {TellTime:0.0} s)");
            Stage = s;
            StageSince = Time.time;
        }

        public void Note(string what)
        {
            Log.Add($"{Time.time:0.0} {what}");
            if (Log.Count > LogSize) Log.RemoveAt(0);
        }
    }
}
