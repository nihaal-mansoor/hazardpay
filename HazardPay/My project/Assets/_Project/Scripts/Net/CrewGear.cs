using System.Collections.Generic;
using HazardPay.Core;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Crewmates' gear in the host's save (BUILD-PLAN S2). Only the host writes the save, so each crewmate's machine sends what its
    /// contractor carries to the host (every 2 s when it changed). The host keeps the latest copy per crewmate, keyed by a stable id
    /// that machine keeps between sessions (<see cref="LocalKey"/>), and writes it into the save next to its own. Continuing a run
    /// hands each crewmate its saved gear back when it is (or later gets) connected.
    /// </summary>
    public static class CrewGear
    {
        private const string PrefsKey = "HP.CrewKey";
        private static string localKey;

        /// <summary>This machine's crewmate id: <c>-crew-key name</c> on the command line, else a random id kept in PlayerPrefs.</summary>
        public static string LocalKey
        {
            get
            {
                if (!string.IsNullOrEmpty(localKey)) return localKey;
                string[] args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-crew-key" && !string.IsNullOrEmpty(args[i + 1])) { localKey = args[i + 1]; return localKey; }
                localKey = PlayerPrefs.GetString(PrefsKey, "");
                if (string.IsNullOrEmpty(localKey) || localKey == RunSave.HostKey)
                {
                    localKey = "crew-" + System.Guid.NewGuid().ToString("N").Substring(0, 12);
                    PlayerPrefs.SetString(PrefsKey, localKey);
                    PlayerPrefs.Save();
                }
                return localKey;
            }
        }

        // ---------- host ----------

        /// <summary>Host: the latest gear of every crewmate seen this run (and of those in the loaded save), by key.</summary>
        private static readonly Dictionary<string, string> known = new Dictionary<string, string>();
        /// <summary>Host: gear from a loaded save, or of a crewmate who left, that hasn't gone back yet (their pushes are ignored until then).</summary>
        private static readonly Dictionary<string, string> waiting = new Dictionary<string, string>();
        private static readonly Dictionary<ulong, string> keyOf = new Dictionary<ulong, string>();
        private static float saveAt = -1f;

        /// <summary>Tests: how many crewmates' gear the host holds, and how many loaded entries were handed back.</summary>
        public static int KnownCount => known.Count;
        public static int Delivered { get; private set; }

        public static bool TryGetKnown(string key, out string json) => known.TryGetValue(key, out json);

        /// <summary>A new run: nobody's gear carries over.</summary>
        public static void ResetRun()
        {
            known.Clear();
            waiting.Clear();
            saveAt = -1f;
            Delivered = 0;
        }

        /// <summary>Host: the crewmates' entries for the save.</summary>
        public static IEnumerable<SavedPlayer> SaveEntries()
        {
            foreach (KeyValuePair<string, string> kv in known)
            {
                if (kv.Key == RunSave.HostKey) continue;
                SavedInventory inv = Parse(kv.Value);
                if (inv != null) yield return new SavedPlayer { key = kv.Key, inventory = inv };
            }
        }

        /// <summary>Host: a save was loaded. Its crewmates' gear goes back to them (now if connected, else when they say hello).</summary>
        public static void Loaded(SavedPlayer[] players)
        {
            known.Clear();
            waiting.Clear();
            Delivered = 0;
            if (players == null) return;
            foreach (SavedPlayer p in players)
            {
                if (p == null || string.IsNullOrEmpty(p.key) || p.key == RunSave.HostKey || p.inventory == null) continue;
                string json = JsonUtility.ToJson(p.inventory);
                known[p.key] = json;
                waiting[p.key] = json;
            }
            foreach (KeyValuePair<ulong, string> kv in new List<KeyValuePair<ulong, string>>(keyOf)) TryDeliver(kv.Key, kv.Value);
        }

        /// <summary>Host: a crewmate's machine told us who it is (on joining).</summary>
        public static void HostHello(ulong clientId, string key)
        {
            if (string.IsNullOrEmpty(key) || key == RunSave.HostKey) return;
            keyOf[clientId] = key;
            TryDeliver(clientId, key);
        }

        /// <summary>Host: a crewmate's current gear.</summary>
        public static void HostReceive(ulong clientId, string key, string json)
        {
            if (string.IsNullOrEmpty(key) || key == RunSave.HostKey || string.IsNullOrEmpty(json)) return;
            keyOf[clientId] = key;
            if (waiting.ContainsKey(key)) { TryDeliver(clientId, key); return; } // its saved gear goes back first
            if (known.TryGetValue(key, out string had) && had == json) return;
            known[key] = json;
            // In orbit the save is rewritten shortly (the launch saved before the crew's gear came in).
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State == RunState.Orbit) saveAt = Time.unscaledTime + 1f;
        }

        private static void TryDeliver(ulong clientId, string key)
        {
            if (!waiting.TryGetValue(key, out string json)) return;
            NetPlayer p = NetPlayer.For(clientId);
            if (p == null || !p.IsSpawned) return;
            p.SendGear(json);
            waiting.Remove(key);
            Delivered++;
        }

        /// <summary>Host: a crewmate who dropped out mid-run gets the gear they had when they come back (their fresh, empty bag must not replace it).</summary>
        private static void KeepForLeavers()
        {
            var connected = Net.Manager.ConnectedClientsIds;
            List<ulong> gone = null;
            foreach (KeyValuePair<ulong, string> kv in keyOf)
                if (!System.Linq.Enumerable.Contains(connected, kv.Key)) (gone ??= new List<ulong>()).Add(kv.Key);
            if (gone == null) return;
            foreach (ulong id in gone)
            {
                if (known.TryGetValue(keyOf[id], out string json)) waiting[keyOf[id]] = json;
                keyOf.Remove(id);
            }
        }

        /// <summary>Host, every frame: who left, and the delayed re-save in orbit.</summary>
        public static void HostTick()
        {
            KeepForLeavers();
            if (saveAt < 0f || Time.unscaledTime < saveAt || ShipCinematic.Playing) return;
            saveAt = -1f;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State == RunState.Orbit) gm.SaveRun(false);
        }

        // ---------- crewmate ----------

        private static string lastSent = "";
        private static float nextPush;
        private static bool helloSent;

        /// <summary>A crewmate's machine (owner NetPlayer): say hello once, then send the gear when it changes.</summary>
        public static void ClientTick(NetPlayer me)
        {
            if (me == null || !me.IsSpawned) return;
            if (!helloSent) { helloSent = true; lastSent = ""; me.SendHello(LocalKey); }
            if (Time.unscaledTime < nextPush) return;
            nextPush = Time.unscaledTime + 2f;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || RunSave.Loading) return;
            string json = JsonUtility.ToJson(gm.Player.Inventory.Export());
            if (json == lastSent) return;
            lastSent = json;
            me.SendGearUp(LocalKey, json);
        }

        /// <summary>Send the gear at the next tick (after a launch, or a test that changed it).</summary>
        public static void PushSoon() => nextPush = 0f;

        /// <summary>A new connection: say hello again.</summary>
        public static void ClientReset()
        {
            helloSent = false;
            lastSent = "";
            nextPush = 0f;
        }

        /// <summary>A crewmate's machine: the host handed back the gear from the save.</summary>
        public static void ClientReceive(string json)
        {
            GameManager gm = GameManager.Instance;
            SavedInventory inv = Parse(json);
            if (gm == null || gm.Player == null || inv == null) return;
            gm.Player.Inventory.Import(inv);
            lastSent = "";
            nextPush = Time.unscaledTime + 0.5f; // and confirm it back
            Received++;
            UI.Hud.Toast("Your gear from the last shift is back in your bag.", 3f);
        }

        /// <summary>Tests: how many times saved gear came back to this machine.</summary>
        public static int Received { get; private set; }

        private static SavedInventory Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<SavedInventory>(json); }
            catch { return null; }
        }
    }
}
