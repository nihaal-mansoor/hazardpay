using Unity.Netcode;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Who's in charge right now (docs/COOP.md). Offline play counts as "server", so all the game logic that
    /// only the host runs in co-op (creature AI, spawning, the clock, the quota) also runs in single player.
    /// </summary>
    public static class Net
    {
        public static NetworkManager Manager => NetworkManager.Singleton;

        /// <summary>A co-op session is running (hosting or joined).</summary>
        public static bool IsOnline => Manager != null && Manager.IsListening;

        /// <summary>This machine runs the world: offline, or hosting.</summary>
        public static bool IsServer => !IsOnline || Manager.IsServer;

        /// <summary>Joined someone else's game: the world is a copy, actions go to the host.</summary>
        public static bool IsClientOnly => IsOnline && !Manager.IsServer;

        public static ulong LocalId => IsOnline ? Manager.LocalClientId : 0;

        /// <summary>How many contractors are in the session (1 offline).</summary>
        public static int CrewCount
        {
            get
            {
                if (!IsOnline) return 1;
                if (Manager.IsServer) return Mathf.Max(1, Manager.ConnectedClientsIds.Count);
                return NetGame.Instance != null ? Mathf.Max(1, NetGame.Instance.Crew.Value) : 1;
            }
        }

        /// <summary>
        /// Co-op loot: more people farm faster, so each kill or salvage is worth less (docs/ECONOMY.md):
        /// 1 player 100%, 2 players 70%, 3 players 55%, 4 players 45%.
        /// </summary>
        /// Item values no longer shrink with crew size (docs/ECONOMY.md P3: co-op pays through the quota multiplier only).
        public static float LootScale => 1f;

        /// <summary>More crew, a few more creatures, so there's enough to hunt (1.0, 1.3, 1.55, 1.8).</summary>
        public static float PopulationScale => CrewCount switch { 1 => 1f, 2 => 1.3f, 3 => 1.55f, _ => 1.8f };
    }
}
