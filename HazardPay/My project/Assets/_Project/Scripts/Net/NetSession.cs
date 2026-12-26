using System;
using System.Threading.Tasks;
using HazardPay.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Starting and joining co-op games (docs/COOP.md).
    /// - Online: the host creates a session on Unity's Relay and gets a 6-character join code; friends type the code.
    ///   Players sign in anonymously (no accounts).
    /// - Local (testing on one PC or a LAN): host on port 7777, join by IP. Command line: -host-local, -join-local [ip].
    /// The NetworkManager is created in code, like everything else.
    /// </summary>
    public class NetSession : MonoBehaviour
    {
        public enum Status { Offline, Connecting, Hosting, Joined, Failed }

        public static NetSession Instance { get; private set; }

        public Status State { get; private set; } = Status.Offline;
        public string JoinCode { get; private set; } = "";
        public string Error { get; private set; } = "";
        public bool IsLocal { get; private set; }

        public const ushort LocalPort = 7777;
        public const int MaxCrew = 4;

        private ISession session;
        private UnityTransport transport;
        private GameObject netGamePrefab;

        private void Awake()
        {
            Instance = this;
            EnsureNetworkManager();
        }

        private void Start()
        {
            // Command-line shortcuts for testing two copies on one PC.
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-mute") AudioListener.volume = 0f; // test copies started by Claude are silent
                if (args[i] == "-coop-probe") CoopProbe.Enabled = true; // a test copy that obeys the host's test commands (Net/CoopProbe)
                if (args[i] == "-host-local") HostLocal();
                if (args[i] == "-join-local") JoinLocal(i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "127.0.0.1");
                if (args[i] == "-save-slot" && i + 1 < args.Length) { HazardPay.Core.RunSave.UseSlot(args[i + 1]); HazardPay.Core.HuntRecords.UseSlot(args[i + 1] + ".records.json"); } // a test copy keeps its own save and records
                if (args[i] == "-autoland") StartCoroutine(AutoLand()); // build smoke test: run, land and launch with the cinematics
            }
        }

        /// <summary>
        /// Build smoke test (Claude runs builds with "-mute -autoland" and reads Player.log): starts a solo run, lands with
        /// the full landing cinematic, then launches with the launch cinematic. Exercises what the editor tests can't.
        /// </summary>
        private System.Collections.IEnumerator AutoLand()
        {
            yield return new WaitForSeconds(4f);
            var gm = HazardPay.Core.GameManager.Instance;
            if (gm == null) { Debug.LogError("[AutoLand] no GameManager"); yield break; }
            Debug.Log("[AutoLand] begin run + land");
            gm.BeginRun();
            gm.Land();
            yield return new WaitForSeconds(45f);
            yield return CoopProbe.KeyHunt();
            yield return new WaitForSeconds(3f);
            Debug.Log($"[AutoLand] state={gm.State}, launching");
            gm.LaunchNow();
            yield return new WaitForSeconds(30f);
            Debug.Log($"[AutoLand] done, state={gm.State}, credits={gm.Credits}, dev={HazardPay.Core.DevMode.Enabled}, devMenu={gm.GetComponent<HazardPay.UI.DevMenu>() != null}");
        }

        private void EnsureNetworkManager()
        {
            WorldPalette palette = WorldPalette.Instance;
            netGamePrefab = palette != null ? palette.netGame : null;

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null)
            {
                var go = new GameObject("Network");
                nm = go.AddComponent<NetworkManager>();
                transport = go.AddComponent<UnityTransport>();
                nm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    EnableSceneManagement = false, // the world is built in code on every machine from the same seed
                    ConnectionApproval = true,
                    TickRate = 30
                };
                nm.ConnectionApprovalCallback = Approve;
                if (palette != null)
                {
                    nm.NetworkConfig.PlayerPrefab = palette.netPlayer;
                    foreach (GameObject prefab in new[] { palette.netGame, palette.netPlayer, palette.netCreature, palette.netItem, palette.netProp, palette.netBuggy })
                        if (prefab != null) nm.AddNetworkPrefab(prefab);
                }
            }
            else transport = nm.GetComponent<UnityTransport>();

            nm.OnServerStarted -= OnServerStarted;
            nm.OnServerStarted += OnServerStarted;
            nm.OnClientDisconnectCallback -= OnDisconnected;
            nm.OnClientDisconnectCallback += OnDisconnected;
        }

        /// <summary>Up to four contractors; everyone else is turned away.</summary>
        private static void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool full = NetworkManager.Singleton.ConnectedClientsIds.Count >= MaxCrew;
            response.Approved = !full;
            response.Reason = full ? "The crew is full (4 contractors)." : "";
            response.CreatePlayerObject = !full;
        }

        private void OnServerStarted()
        {
            if (netGamePrefab != null && NetGame.Instance == null)
                Instantiate(netGamePrefab).GetComponent<NetworkObject>().Spawn();
        }

        private void OnDisconnected(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || nm.IsServer) return;
            if (clientId == nm.LocalClientId || clientId == NetworkManager.ServerClientId)
            {
                State = Status.Failed;
                Error = string.IsNullOrEmpty(nm.DisconnectReason) ? "Lost the connection to the host." : nm.DisconnectReason;
            }
        }

        // ---------- Online (Unity Relay join codes) ----------

        private static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                // Two copies on one PC need different anonymous identities.
                string profile = Application.isEditor ? "editor" : "player";
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-profile") profile = args[i + 1];
                options.SetProfile(profile);
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        public async void HostOnline()
        {
            if (State == Status.Connecting) return;
            State = Status.Connecting;
            IsLocal = false;
            try
            {
                await SignIn();
                var options = new SessionOptions { MaxPlayers = MaxCrew, IsPrivate = true }.WithRelayNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(options);
                JoinCode = session.Code;
                State = Status.Hosting;
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        public async void JoinOnline(string code)
        {
            if (State == Status.Connecting || string.IsNullOrWhiteSpace(code)) return;
            State = Status.Connecting;
            IsLocal = false;
            try
            {
                await SignIn();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                JoinCode = session.Code;
                State = Status.Joined;
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        // ---------- Local (same PC / LAN, no services) ----------

        public void HostLocal()
        {
            IsLocal = true;
            transport.SetConnectionData("127.0.0.1", LocalPort, "0.0.0.0");
            if (NetworkManager.Singleton.StartHost())
            {
                State = Status.Hosting;
                JoinCode = "LOCAL";
            }
            else Fail(new Exception("Couldn't host on port " + LocalPort + "."));
        }

        public void JoinLocal(string ip)
        {
            IsLocal = true;
            transport.SetConnectionData(ip, LocalPort);
            if (NetworkManager.Singleton.StartClient())
            {
                State = Status.Joined;
                JoinCode = "LOCAL";
            }
            else Fail(new Exception("Couldn't connect to " + ip + "."));
        }

        /// <summary>Stops the network straight away (so the next scene starts offline), then leaves the session.</summary>
        public void Leave()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown(true);
            ISession leaving = session;
            session = null;
            State = Status.Offline;
            JoinCode = "";
            if (leaving != null) LeaveSession(leaving);
        }

        private static async void LeaveSession(ISession leaving)
        {
            try
            {
                await leaving.LeaveAsync();
            }
            catch (Exception)
            {
                // Leaving is best-effort.
            }
        }

        private void Fail(Exception e)
        {
            Debug.LogWarning("[Co-op] " + e);
            State = Status.Failed;
            Error = e.Message.Length > 160 ? e.Message.Substring(0, 160) : e.Message;
        }

        public void ClearError()
        {
            if (State == Status.Failed) State = Status.Offline;
            Error = "";
        }
    }
}
