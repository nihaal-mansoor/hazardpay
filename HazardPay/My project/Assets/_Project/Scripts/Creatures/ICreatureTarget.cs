using System.Collections.Generic;
using UnityEngine;

namespace HazardPay.Creatures
{
    /// <summary>
    /// Someone a creature can hunt: the local player (PlayerRefs) or, on the host in co-op, a remote crewmate
    /// (NetPlayer, which forwards damage, pins and thefts to that player's machine).
    /// </summary>
    public interface ICreatureTarget
    {
        Transform Transform { get; }
        bool Alive { get; }
        Vector3 EyePosition { get; }
        bool LampOn { get; }
        bool Crouching { get; }
        bool Sprinting { get; }
        float Speed { get; }
        int LootValue { get; }
        bool HandsFull { get; }
        bool Pinned { get; set; }
        /// <summary>How many times E has been mashed (for breaking out of a grab).</summary>
        int MashCount { get; }
        /// <summary>The player's own collider, for ignoring collisions during a grab (null for remote players).</summary>
        Collider Body { get; }
        /// <summary>Whose player this is (the network client id; 0 offline), so a crewmate knows it is the one pinned.</summary>
        ulong ClientId { get; }

        // ---- For the Stalker (Creatures/Stalker). The defaults suit scripted test targets. ----
        /// <summary>Where they are looking (camera forward; a crewmate sends it 10 times a second).</summary>
        Vector3 ViewForward => Transform.forward;
        /// <summary>What keeps their hands busy right now.</summary>
        CrewTask Task => HandsFull ? CrewTask.Carrying : CrewTask.None;
        /// <summary>The Stalker pins them (with the seconds they have to break free) or lets go.</summary>
        void StalkerPin(bool on, float window) { }
        /// <summary>The flare they broke free with is used up.</summary>
        void SpendFlare() { }

        /// <summary>Wears Quiet Boots: steps are felt and heard from much closer.</summary>
        bool QuietSteps => false;

        void Hurt(float damage, Vector3 impulse, float shake);
        void Shake(float amount);
        /// <summary>Grab feedback for that player (pinned flag, sound, message).</summary>
        void Grabbed(bool on);
        /// <summary>A Siphon snatches one thing from this player's bag and hands it to the thief.</summary>
        void Steal(Creature thief);
    }

    /// <summary>What a contractor is busy with (busy hands are easy prey for the Stalker).</summary>
    public enum CrewTask { None, Carrying, Loading, Refuelling, Riding }

    /// <summary>Everyone creatures can hunt right now (only meaningful on the host).</summary>
    public static class Targets
    {
        public static readonly List<ICreatureTarget> All = new List<ICreatureTarget>();

        public static void Add(ICreatureTarget t)
        {
            if (!All.Contains(t)) All.Add(t);
        }

        public static void Remove(ICreatureTarget t) => All.Remove(t);
    }
}
