using System.Collections.Generic;
using HazardPay.Networking;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// Base for world objects with an on/off state that every crewmate must agree on: doors, valves, the breaker,
    /// lockers. Using one asks the host (in co-op), which tells everyone; offline it just switches.
    /// Each has an id from its position, so the same object has the same id on every machine (the level is built
    /// from the same seed everywhere) without sending anything when it is created.
    /// </summary>
    public abstract class Switchable : Interactable
    {
        private static readonly Dictionary<int, Switchable> byId = new Dictionary<int, Switchable>();

        public int Id { get; private set; }
        public bool On { get; private set; }

        /// <summary>Call once after building (sets the starting state without animation or sound).</summary>
        public void Init(bool on)
        {
            Vector3 p = transform.position;
            Id = Mathf.RoundToInt(p.x * 20f) * 73856093 ^ Mathf.RoundToInt(p.y * 20f) * 19349663 ^ Mathf.RoundToInt(p.z * 20f) * 83492791;
            while (byId.TryGetValue(Id, out Switchable other) && other != null && other != this) Id++;
            byId[Id] = this;
            On = on;
            Apply(on, true);
        }

        protected virtual void OnDestroy()
        {
            if (byId.TryGetValue(Id, out Switchable s) && s == this) byId.Remove(Id);
        }

        /// <summary>Ask for a new state: through the host in co-op, directly offline.</summary>
        public void Request(bool on)
        {
            if (on == On) return;
            if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.SwitchRpc(Id, on);
            else Set(on);
        }

        /// <summary>Everyone: the host says this object is now on/off.</summary>
        public static void Receive(int id, bool on)
        {
            if (byId.TryGetValue(id, out Switchable s) && s != null) s.Set(on);
        }

        private void Set(bool on)
        {
            if (on == On) return;
            On = on;
            Apply(on, false);
        }

        /// <summary>Show the state (animate unless instant), play sounds; on the host, do any gameplay effects.</summary>
        protected abstract void Apply(bool on, bool instant);

        public override bool Interact(PlayerRefs player)
        {
            Request(!On);
            return true;
        }
    }
}
