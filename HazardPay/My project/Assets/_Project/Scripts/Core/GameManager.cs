using System.Collections;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HazardPay.Core
{
    public enum RunState
    {
        Briefing,
        Orbit,
        Landed,
        GameOver,
        Victory
    }

    /// <summary>
    /// Runs one contract (run): days, quota, credits, landing and launching, death, game over.
    /// Single-player for now; in co-op this state will live on the host.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public RunState State { get; private set; } = RunState.Briefing;
        public int Credits { get; private set; }
        public int QuotaPaid { get; private set; }
        public int Quota { get; private set; }
        public int Cycle { get; private set; } = 1;
        public int Day { get; private set; } = 1;
        public int DaysSurvived { get; private set; }
        public int Kills { get; private set; }
        public int TotalEarned { get; private set; }
        public int XpThisRun { get; private set; }
        public bool BossDefeated { get; private set; }
        public bool HasFlashlight { get; set; }
        public bool HasArmor { get; set; }
        public bool GodMode { get; private set; }
        public bool PlayerDeadThisDay { get; private set; }
        public string GameOverReason { get; private set; }

        public DayCycle DayCycle { get; private set; }
        public CreatureSpawner Spawner { get; private set; }
        public Director Director { get; private set; }
        public Ship Ship { get; set; }
        public PlayerRefs Player { get; set; }
        public SummoningPad Pad { get; set; }
        public Creature ActiveBoss { get; set; }

        public GameBalance Balance => Content.Balance;
        public int DaysPerCycle => Balance.daysPerCycle;
        public int DaysLeft => DaysPerCycle - Day + 1;

        private void Awake()
        {
            Instance = this;
            UIState.Reset();
            UIState.OverlayOpen = true; // Briefing screen first.
            Time.timeScale = 1f;

            Content.Load();
            Quota = Balance.GetQuota(1, 1);

            DayCycle = gameObject.AddComponent<DayCycle>();
            Spawner = gameObject.AddComponent<CreatureSpawner>();
            Director = gameObject.AddComponent<Director>();
            Conditions.Reset();
            WorldBuilder.Build(this, GetComponent<WorldPalette>());

            DayCycle.PhaseChanged += OnPhaseChanged;
            DayCycle.LaunchWarning += OnLaunchWarning;
            DayCycle.StopDay();

            if (GetComponent<Hud>() == null) gameObject.AddComponent<Hud>();
            if (GetComponent<TerminalUI>() == null) gameObject.AddComponent<TerminalUI>();
            if (GetComponent<BagUI>() == null) gameObject.AddComponent<BagUI>();
            if (GetComponent<InputTracker>() == null) gameObject.AddComponent<InputTracker>();
            if (GetComponent<ArtStyle>() == null) gameObject.AddComponent<ArtStyle>();
        }

        private void Update()
        {
            if (State == RunState.Landed && DayCycle.Finished && !PlayerDeadThisDay) Launch(true);
            HandleTestKeys();
        }

        // ---------- Run flow ----------

        public void BeginRun()
        {
            if (State != RunState.Briefing) return;
            State = RunState.Orbit;
            UIState.OverlayOpen = false;
            Hud.Toast($"In orbit above {Names.Planet1}. Read the notice board, then hold E on the launch lever to land.", 8f);
        }

        public void Land()
        {
            if (State != RunState.Orbit) return;
            State = RunState.Landed;
            PlayerDeadThisDay = false;
            Player.Health.RestoreFull();
            Ship.SetDoorOpen(true);
            Conditions.Arrive();
            DayCycle.StartDay();
            WorldBuilder.RebuildInterior((Cycle - 1) * DaysPerCycle + Day); // a new layout inside the plant every landing
            Spawner.BeginDay();
            Hud.Toast($"Landed on {Names.Planet1}. Day {Day} of {DaysPerCycle}.", 5f);
            if (Conditions.Current != DayCondition.Clear)
                Hud.Toast($"<color=#F2EB78>{Conditions.Name(Conditions.Current).ToUpper()}</color>: {Conditions.Describe(Conditions.Current)}", 7f);
        }

        /// <summary>Terminal button: leave before the night ends.</summary>
        public void LaunchNow() => Launch(false);

        private void Launch(bool endOfNight)
        {
            if (State != RunState.Landed) return;

            bool aboard = Player.Health.IsAlive && Ship.Contains(Player.transform.position);
            Conditions.Leave();
            Ship.SetDoorOpen(false);
            DayCycle.StopDay();
            Spawner.EndDay();

            if (ActiveBoss != null)
            {
                Destroy(ActiveBoss.gameObject);
                ActiveBoss = null;
                Hud.Toast("The Burrow Mother went back underground. Your lure is gone.", 6f);
            }

            WorldItem.DestroyAllOutside(Ship);
            Corpse.DestroyAll();
            Player.Movement.Pinned = false;
            UIState.BagOpen = false;

            if (!aboard)
            {
                Player.Inventory.LoseCarriedItems();
                Hud.Toast(Player.Health.IsAlive
                    ? "The ship launched without you. Everything you carried is lost."
                    : "Your cargo was left behind with your body.", 6f);
            }
            else
            {
                Hud.Toast(endOfNight ? "Night is over. The ship launched." : "The ship launched.", 4f);
            }

            Player.RespawnAt(Ship.SpawnPoint);
            PlayerDeadThisDay = false;
            UIState.OverlayOpen = false;
            Progression.Save();

            DaysSurvived++;
            Day++;
            State = RunState.Orbit;
            if (Day > DaysPerCycle) CheckQuota();
            else Hud.Toast($"Day {Day} of {DaysPerCycle}. Quota {QuotaPaid} / {Quota} {Names.Currency}.", 6f);
            Conditions.RollForecast((Cycle - 1) * DaysPerCycle + Day);
            if (State == RunState.Orbit && Conditions.Forecast != DayCondition.Clear)
                Hud.Toast($"Forecast for the next landing: <color=#F2EB78>{Conditions.Name(Conditions.Forecast)}</color>.", 6f);
        }

        private void CheckQuota()
        {
            if (QuotaPaid >= Quota)
            {
                Cycle++;
                Day = 1;
                QuotaPaid = 0;
                Quota = Balance.GetQuota(Cycle, 1);
                Sfx.Play2D(Sfx.Sell);
                Hud.Toast($"Quota met. {Names.Corp} is pleased. New quota: {Quota} {Names.Currency} in {DaysPerCycle} days.", 8f);
            }
            else
            {
                State = RunState.GameOver;
                GameOverReason = $"Quota missed: {QuotaPaid} / {Quota} {Names.Currency} paid.";
                UIState.TerminalOpen = false;
                UIState.OverlayOpen = true;
                Sfx.Play2D(Sfx.Siren);
            }
        }

        public void OnPlayerDied()
        {
            if (State != RunState.Landed || PlayerDeadThisDay) return;
            PlayerDeadThisDay = true;
            UIState.TerminalOpen = false;
            UIState.BagOpen = false;
            UIState.OverlayOpen = true;
            StartCoroutine(DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            yield return new WaitForSeconds(3.5f);
            Launch(false);
        }

        public bool TravelToPlanet2()
        {
            if (!BossDefeated || State != RunState.Orbit) return false;
            if (!TrySpend(Content.Planet2TravelCost)) return false;
            State = RunState.Victory;
            UIState.TerminalOpen = false;
            UIState.OverlayOpen = true;
            Sfx.Play2D(Sfx.Sell);
            return true;
        }

        public void ContinueAfterVictory()
        {
            if (State != RunState.Victory) return;
            State = RunState.Orbit;
            UIState.OverlayOpen = false;
        }

        /// <summary>Safety net (pause menu): moves the player to the nearest open spot on the ground.</summary>
        public void Unstuck()
        {
            Vector3 from = Player.transform.position;
            var cc = Player.GetComponent<CharacterController>();
            for (float radius = 1.5f; radius <= 12f; radius += 1.5f)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i / 12f * Mathf.PI * 2f;
                    Vector3 probe = from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(probe, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    Vector3 feet = hit.position + Vector3.up * 0.1f;
                    bool blocked = Physics.CheckCapsule(feet + Vector3.up * (cc.radius + 0.05f), feet + Vector3.up * (cc.height - cc.radius),
                        cc.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    if (blocked) continue;

                    cc.enabled = false;
                    Player.transform.position = feet;
                    cc.enabled = true;
                    Player.Movement.ResetVelocity();
                    Hud.Toast("Moved you to open ground.", 2f);
                    return;
                }
            }
            Hud.Toast("Couldn't find open ground nearby.", 2f);
        }

        public void Restart()
        {
            Progression.Save();
            Time.timeScale = 1f;
            UIState.Reset();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        // ---------- Economy ----------

        public bool TrySpend(int amount)
        {
            if (Credits < amount) return false;
            Credits -= amount;
            return true;
        }

        public void AddEarnings(int amount)
        {
            if (amount <= 0) return;
            Credits += amount;
            QuotaPaid += amount;
            TotalEarned += amount;
        }

        public void RegisterKill(CreatureData data, bool rare, bool night)
        {
            Kills++;
            int levelBefore = Progression.Level(Balance);

            float xp = data.xpReward;
            if (night) xp *= Balance.nightXpMultiplier;
            if (rare) xp *= Balance.rareXpMultiplier;
            int gained = Mathf.RoundToInt(xp);
            XpThisRun += gained;
            Progression.AddXp(gained);

            int levelAfter = Progression.Level(Balance);
            if (levelAfter > levelBefore)
                Hud.Toast($"LEVEL UP: level {levelAfter}, {Progression.Rank(levelAfter)}", 5f);
        }

        public void OnBossKilled()
        {
            BossDefeated = true;
            ActiveBoss = null;
            Hud.Toast($"The Burrow Mother is dead. Coordinates for {Names.Planet2} received. Haul her trophy to the ship.", 9f);
        }

        // ---------- Events ----------

        private void OnPhaseChanged(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Day:
                    Hud.Toast("Full daylight. Creatures are calm unless provoked.", 4f);
                    break;
                case DayPhase.Dusk:
                    Sfx.Play2D(Sfx.Siren, 0.6f);
                    Hud.Toast($"Dusk. Creatures turn aggressive. Night shift earns {Names.NightBonus}: loot +50%.", 6f);
                    break;
                case DayPhase.Night:
                    Spawner.OnNightStarted();
                    Hud.Toast("Night has fallen. Pipe Lurkers are out. The ship launches at 04:00.", 6f);
                    break;
            }
        }

        private void OnLaunchWarning()
        {
            Sfx.Play2D(Sfx.Siren);
            Hud.Toast("WARNING: the ship launches in 30 seconds! Get inside.", 6f);
        }

        // ---------- Test keys ----------

        private void HandleTestKeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || UIState.Paused) return;

            if (kb.f5Key.wasPressedThisFrame && State == RunState.Landed)
            {
                DayCycle.SkipPhase();
                Hud.Toast("[Test] Skipped to the next time of day.", 2f);
            }
            if (kb.f6Key.wasPressedThisFrame && State != RunState.Briefing)
            {
                AddEarnings(100);
                Hud.Toast("[Test] +100 scrip (counts toward the quota).", 2f);
            }
            if (kb.f7Key.wasPressedThisFrame)
            {
                GodMode = !GodMode;
                Hud.Toast(GodMode ? "[Test] God mode ON" : "[Test] God mode OFF", 2f);
            }
            if (kb.f8Key.wasPressedThisFrame && State == RunState.Landed)
            {
                Spawner.SpawnNear(Player.transform.position, Content.Scuttler, true, false, 6f, 10f);
                Hud.Toast("[Test] Spawned a rare Gilded Scuttler nearby. Listen for the chime.", 3f);
            }
            if (kb.f9Key.wasPressedThisFrame && State != RunState.Briefing)
            {
                bool added = Player.Inventory.TryAddToBag(Content.BossLure, 1, 0, out string reason);
                Hud.Toast(added ? "[Test] Added a Brood Lure to your bag." : "[Test] " + reason, 2f);
            }
        }

        private void OnApplicationQuit() => Progression.Save();
    }
}
