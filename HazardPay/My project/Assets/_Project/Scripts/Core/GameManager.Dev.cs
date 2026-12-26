using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>The parts of the F9 test menu that need the game's private state (see <see cref="DevActions"/>).</summary>
    public partial class GameManager
    {
        internal void DevAddCredits(int amount)
        {
            if (DevMode.Enabled) Credits += amount;
        }

        internal void DevToggleGod()
        {
            if (DevMode.Enabled) GodMode = !GodMode;
        }

        /// <summary>A silent kill of a stand-in creature, set down at a spot (also aboard, where nothing can spawn).</summary>
        internal Carcass DevCarcass(CreatureData data, Vector3 at)
        {
            if (!DevMode.Enabled) return null;
            Carcass body = MakeStandInCarcass(data, false);
            if (body == null) return null;
            body.transform.position = at;
            foreach (Rigidbody rb in body.GetComponentsInChildren<Rigidbody>())
            {
                if (rb.isKinematic) continue;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
            return body;
        }
    }
}
