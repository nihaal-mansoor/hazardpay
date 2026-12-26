using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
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
    /// Runs one contract (run): days, quota, scrip, landing and launching, death, game over.
    /// In co-op (docs/COOP.md) the host is the authority: it decides, NetGame publishes, and everyone else mirrors.
    /// Every transition is split in two: the authoritative part (host or single player only) and the local part
    /// (doors, clock, lighting, your own gear), which runs on every machine.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public partial class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public RunState State { get; private set; } = RunState.Briefing;
        public int Credits { get; private set; }
        /// <summary>Income since the last pay day (for the overtime XP; the quota itself is paid from <see cref="Credits"/>).</summary>
        public int EarnedThisCycle { get; private set; }
        public int Quota { get; private set; }
        public int Cycle { get; private set; } = 1;
        public int Day { get; private set; } = 1;
        /// <summary>The company has issued the crew a buggy (at the first landing; reset each run). See Vehicles/BuggyFleet.</summary>
        public bool BuggyIssued { get; set; }
        public int DaysSurvived { get; private set; }
        public int Kills { get; private set; }
        public int TotalEarned { get; private set; }
        public int XpThisRun { get; private set; }
        public bool BossDefeated { get; private set; }
        /// <summary>Ship upgrade: floodlights light a 30 m ring around the ship at night (docs/DESIGN-V2.md 12.3). Ship-wide.</summary>
        public bool HasFloodlights { get; set; }
        /// <summary>The floodlit ring around the ship, for creature AI (lone creatures keep out of it).</summary>
        public bool InShipLight(Vector3 p) => HasFloodlights && DayCycle != null && (DayCycle.IsNight || DayCycle.Hour >= 18f) && Ship != null
                                              && Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(Ship.transform.position.x, 0f, Ship.transform.position.z)) < 30f;
        /// <summary>What the local player lost at the last launch (left behind), for the shift report.</summary>
        public List<string> LastLosses { get; } = new List<string>();
        /// <summary>The local player was alive but not aboard at the last launch, for the shift report.</summary>
        public bool LeftBehind { get; private set; }
        /// <summary>Replacement contractors paid for at the last launch (left behind or not recovered), for the shift report.</summary>
        public int LastReplacements { get; private set; }
        public int LastReplacementCost { get; private set; }
        public bool GodMode { get; private set; }
        public bool PlayerDeadThisDay { get; private set; }
        public string GameOverReason { get; private set; }
        /// <summary>Changes on every co-op restart, so crewmates know to reset their gear.</summary>
        public int RunId { get; private set; }
        /// <summary>Rolled by the host when a run starts; mixed into the plant layout seed so every run is different (synced to the crew).</summary>
        public int RunSeed { get; private set; } = 1;

        public DayCycle DayCycle { get; private set; }
        public CreatureSpawner Spawner { get; private set; }
        public Director Director { get; private set; }
        public Ship Ship { get; set; }
        public PlayerRefs Player { get; set; }
        public SummoningPad Pad { get; set; }
        public Creature ActiveBoss { get; set; }
        /// <summary>Bit mask of the regions opened this run (bit id-1; Region 1 is always open). Gates open at the next landing (Core/Regions.cs).</summary>
        public int RegionsUnlocked { get; set; } = 1;

        public GameBalance Balance => Content.Balance;
        public int DaysPerCycle => Balance.daysPerCycle;
        public int DaysLeft => DaysPerCycle - Day + 1;
        private int DayIndex => (Cycle - 1) * DaysPerCycle + Day;

        private float allDeadSince = -1f;

        private void Awake()
        {
            Instance = this;
            UIState.Reset();
            UIState.OverlayOpen = true; // Main menu first.
            Time.timeScale = 1f;

            Content.Load();
            Benefits.Reset();
            Quota =Balance.GetQuota(1, 1);

            DayCycle = gameObject.AddComponent<DayCycle>();
            Spawner = gameObject.AddComponent<CreatureSpawner>();
            Director = gameObject.AddComponent<Director>();
            gameObject.AddComponent<StalkerDirector>();
            gameObject.AddComponent<StalkerVictim>();
            if (DevMode.Enabled) gameObject.AddComponent<DevMenu>();
            if (FightTest.On) gameObject.AddComponent<FightTest>();
            Conditions.Reset();
            WorldBuilder.Build(this, GetComponent<WorldPalette>());

            DayCycle.PhaseChanged += OnPhaseChanged;
            DayCycle.LaunchWarning += OnLaunchWarning;
            DayCycle.StopDay();

            if (GetComponent<NetSession>() == null) gameObject.AddComponent<NetSession>();
            if (GetComponent<Hud>() == null) gameObject.AddComponent<Hud>();
            if (GetComponent<TerminalUI>() == null) gameObject.AddComponent<TerminalUI>();
            if (GetComponent<BagUI>() == null) gameObject.AddComponent<BagUI>();
            if (GetComponent<InputTracker>() == null) gameObject.AddComponent<InputTracker>();
            if (GetComponent<ArtStyle>() == null) gameObject.AddComponent<ArtStyle>();
            if (GetComponent<PostFx>() == null) gameObject.AddComponent<PostFx>();
            if (GetComponent<Atmosphere>() == null) gameObject.AddComponent<Atmosphere>();
            if (GetComponent<NoteReader>() == null) gameObject.AddComponent<NoteReader>();
            if (GetComponent<ShipCinematic>() == null) gameObject.AddComponent<ShipCinematic>();
            if (GetComponent<Spectator>() == null) gameObject.AddComponent<Spectator>();
            if (GetComponent<Subtitles>() == null) gameObject.AddComponent<Subtitles>();
            foreach (System.Type t in new[] { typeof(Pings), typeof(QuickChat), typeof(HazardPay.UI.Compass), typeof(CrewPanel), typeof(Cues), typeof(ShipPA), typeof(DaySummary), typeof(Sonar), typeof(ShipFloodlights) })
                if (GetComponent(t) == null) gameObject.AddComponent(t);
            if (GetComponent<Creatures.CreaturePresence>() == null) gameObject.AddComponent<Creatures.CreaturePresence>();
        }

        private static bool beginOnLoad;

        /// <summary>"New Contract" after a run has ended: the fresh scene goes straight into orbit, past the title screen.</summary>
        private System.Collections.IEnumerator Start()
        {
            if (FightTest.On)
            {
                yield return null;
                FightTest.Instance.Begin();
                yield break;
            }
            if (!beginOnLoad) yield break;
            beginOnLoad = false;
            yield return null; // everything else has started
            BeginRun();
        }

        private void Update()
        {
            if (Net.IsServer) Benefits.HostTick();
            if (Net.IsServer && State == RunState.Landed) NightManagerTick();
            if (Net.IsServer && State == RunState.Landed)
            {
                if (DayCycle.Finished) Launch(true);
                else if (Net.IsOnline) { CheckWholeCrewDead(); TickLaunchCountdown(); }
                else if (!PlayerDeadThisDay && DayCycle.Finished) Launch(true);
            }
            HandleTestKeys();
        }

        /// <summary>Night Manager: the first time the night would end, the ship waits ten more clock minutes.</summary>
        public void NightManagerTick()
        {
            if (!Benefits.Has(BenefitId.NightManager) || Benefits.NightManagerUsed || !DayCycle.Running || DayCycle.TimeUntilLaunch > 1f) return;
            Benefits.NightManagerUsed = true;
            DayCycle.SetExtraSeconds(Balance.nightManagerSeconds);
            TellCrew($"{Names.Mascot}: Management has asked the ship to wait. Ten extra minutes, team! Make them count!");
        }

        /// <summary>The loot value multiplier for a kill made now: Hazard Pay by the hour at night, plus benefits.</summary>
        public float KillValueMultiplier(bool night) => Benefits.KillValueMultiplier(night, DayCycle.Hour);

        /// <summary>Co-op: when every contractor is down, the ship leaves (a few seconds later).</summary>
        private void CheckWholeCrewDead()
        {
            bool anyAlive = Targets.All.Any(t => t != null && t.Alive);
            if (anyAlive)
            {
                allDeadSince = -1f;
                return;
            }
            if (allDeadSince < 0f) allDeadSince = Time.time;
            if (Time.time - allDeadSince > 3.5f)
            {
                allDeadSince = -1f;
                Launch(false);
            }
        }

        // ---------- Requests (a crewmate's machine forwards these to the host) ----------

        private static bool Forward(NetGame.Action action)
        {
            if (!Net.IsClientOnly) return false;
            NetGame.Instance?.RequestRpc((int)action);
            return true;
        }

        public void BeginRun()
        {
            if (Forward(NetGame.Action.BeginRun)) return;
            if (State != RunState.Briefing) return;
            ownRun = !Net.IsOnline;
            RunSeed = Random.Range(1, 1000000);
            RegionsUnlocked = 1;
            RegionGate.RefreshAll(); // gates close again for the new run
            ShipStock.Clear();
            ResetVat();
            Vehicles.BuggyFleet.ResetRun(this);
            Vehicles.Sled.ResetRun();
            CrewGear.ResetRun();
            Deeds.Reset();
            Benefits.Reset();
            Quota = Balance.GetQuota(1, Net.CrewCount);
            Credits = Content.PlaytestStartCredits; // playtest money (not quota progress)
            Conditions.Reset();
            Conditions.RollForecast(1);
            StalkerStage = 0;
            StalkerDirector.Instance.ResetRun();
            State = RunState.Orbit;
            BeginRunLocal();
            SaveRun(false); // day 1 in orbit: a run can be continued from its first landing on
        }

        private void BeginRunLocal()
        {
            UIState.OverlayOpen = false;
            Hud.Toast($"In orbit above {Names.Planet1}. Read the notice board, then hold E on the launch lever to land.", 8f);
        }

        public void Land()
        {
            if (Forward(NetGame.Action.Land)) return;
            if (State != RunState.Orbit) return;
            SaveRun(true); // the save now says "landed": quitting on the ground resumes in orbit with this day spent
            State = RunState.Landed;
            Conditions.Arrive();
            LandLocal();
            Spawner.BeginDay(); // after the interior is rebuilt (its rooms are spawn points)
        }

        /// <summary>What landing looks like on every machine.</summary>
        private void LandLocal()
        {
            HazardPay.UI.HudView.ClearCaptions(); // the "in orbit" hint is stale once we land
            if (CutView.Current != null) CutView.Current.EndNow();
            PlayerDeadThisDay = false;
            EndDeathState();
            allDeadSince = -1f;
            Player.Health.RestoreFull();
            DayCycle.StartDay();
            ShipCinematic.PlayLanding(() => Ship.SetDoorOpen(true)); // the door opens once the ship is down
            RegionGate.RefreshAll(); // a region unlocked last day opens its pass now
            if (!Net.IsClientOnly) WorldBuilder.BuildUnlockedNavMeshes(); // and its NavMesh is baked (host only; crewmates never path creatures)
            if (Features.RenderingPlant) WorldBuilder.RebuildInterior(DayIndex * 7919 + RunSeed); // the same layout on every machine (day + the host's run seed), new each run
            Yield.Clear();
            if (!Net.IsClientOnly) Vehicles.BuggyFleet.OnLand(this); // the host spawns it for the crew
            if (!Net.IsClientOnly) Vehicles.Sled.OnLand(this); // N2: a sled that rode up waits beside the ramp (S1: the host spawns it for the crew)
            Hud.Toast($"{Names.Mascot}: Welcome to {Names.Planet1}, team! Day {Day} of {DaysPerCycle}. " +
                      (DaysLeft > 1 ? "Every gram counts!" : $"Pay day: {Names.Scrip(Quota)} are due when the ship leaves."), DaysLeft > 1 ? 5f : 8f);
            if (Conditions.Current != DayCondition.Clear)
                Hud.Toast($"<color=#F2EB78>{Conditions.Name(Conditions.Current).ToUpper()}</color>: {Conditions.Describe(Conditions.Current)}", 7f);
        }

        /// <summary>Launch lever: leave before the night ends.</summary>
        public void LaunchNow()
        {
            if (Forward(NetGame.Action.Launch)) return;
            if (State != RunState.Landed) return;
            // Co-op: nobody gets left behind by accident. With crew still outside, the lever starts a 10 s countdown
            // (launches early if they board; pulling the lever again cancels it).
            int outside = CrewOutside();
            if (Net.IsOnline && outside > 0)
            {
                if (launchCountdownEnd > 0f)
                {
                    launchCountdownEnd = -1f;
                    TellCrew("Launch cancelled.");
                    return;
                }
                launchCountdownEnd = Time.time + 10f;
                Sfx.Play2D(Sfx.PaChime, 0.8f);
                TellCrew($"Launching in 10 seconds: {outside} crew still outside. Get aboard! (Pull the lever again to cancel.)");
                return;
            }
            launchCountdownEnd = -1f;
            Launch(false);
        }

        private float launchCountdownEnd = -1f;

        /// <summary>Seconds left on the launch countdown (host), or -1.</summary>
        public float LaunchCountdown => launchCountdownEnd > 0f ? Mathf.Max(0f, launchCountdownEnd - Time.time) : -1f;

        /// <summary>Host: living crewmates who aren't aboard.</summary>
        private int CrewOutside()
        {
            int n = 0;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.IsSpawned && p.IsAlive.Value && !Ship.Contains(p.transform.position)) n++;
            return n;
        }

        private static void TellCrew(string text)
        {
            Hud.Announce(text, 4f);
            Subtitles.Say(text, 4f);
            NetGame.Instance?.AnnounceRpc(text, 4f);
        }

        /// <summary>Host, every frame: the launch countdown runs out, or everyone made it aboard.</summary>
        private void TickLaunchCountdown()
        {
            if (launchCountdownEnd < 0f) return;
            if (State != RunState.Landed) { launchCountdownEnd = -1f; return; }
            if (CrewOutside() == 0 || Time.time >= launchCountdownEnd)
            {
                launchCountdownEnd = -1f;
                Launch(false);
            }
        }

        /// <summary>Shift Clock: wait aboard until the night shift.</summary>
        public void SkipToNight()
        {
            if (Forward(NetGame.Action.SkipToNight)) return;
            if (State != RunState.Landed || DayCycle.IsNight) return;
            DayCycle.SkipToNight();
            Hud.Announce($"The crew waits aboard until nightfall. The night shift begins: {Names.NightBonus} is on.", 5f);
        }

        private void Launch(bool endOfNight)
        {
            if (State != RunState.Landed) return;

            if (ActiveBoss != null)
            {
                // She normally burrows at 02:30 on her own (keeping her wounds); this is only a safety net.
                Destroy(ActiveBoss.gameObject);
                ActiveBoss = null;
            }

            // Everyone not aboard and alive at departure is replaced, at the re-issue fee each (docs/DESIGN-V2.md 6.2).
            int missing = MissingContractors();
            int fee = FullRespawnFee;
            LastReplacements = missing;
            LastReplacementCost = 0;
            for (int i = 0; i < missing; i++)
            {
                int pay = Mathf.Min(Credits, fee);
                if (pay > 0 && TrySpend(pay)) { LastReplacementCost += pay; EconomyLog.Write("note", "replacement contractor", -pay); }
            }

            Spawner.EndDay();
            WorldItem.DestroyAllOutside(Ship);
            LureSac.DestroyOutside(Ship); // a lure left on the planet is gone
            // Glow sticks and flares only last until the ship leaves, aboard or not.
            foreach (LitMarker m in LitMarker.All.ToArray()) if (m != null) Destroy(m.gameObject);
            Corpse.DestroyAll();
            // A buggy on the pad rides along: what is in its bed comes into the hold.
            Vehicles.Buggy parked = Vehicles.Buggy.Instance;
            if (parked != null && parked.Bed != null && Vehicles.BuggyPad.Contains(parked)) parked.Bed.UnloadIntoHold();
            if (CutView.Current != null) CutView.Current.EndNow(); // (the organs of a finished cut go onto the tray before anything is sold)
            LastHoldSale = 0;
            if (Day >= DaysPerCycle) PayDaySell();
            Carcass.DestroyAll(true); // N3: bodies in the hold are kept

            // A night survived: somebody was home alive when the ship left in the dark.
            int crew = Net.IsOnline ? NetPlayer.All.Count(p => p != null && p.IsSpawned) : 1;
            if (missing < crew && (endOfNight || DayCycle.IsNight)) Deeds.Earn(Deed.FirstNightSurvived);
            DaysSurvived++;
            Day++;
            State = RunState.Orbit;
            if (Day > DaysPerCycle) CheckQuota();
            Conditions.Leave();
            Conditions.RollForecast(DayIndex);

            LaunchLocal(endOfNight);
        }

        /// <summary>What launching looks like on every machine: anyone outside the ship loses what they carried.</summary>
        private bool inLaunchLocal, saveAfterLaunchLocal;

        private void LaunchLocal(bool endOfNight)
        {
            inLaunchLocal = true;
            if (CutView.Current != null) CutView.Current.EndNow();
            Vehicles.BuggyFleet.OnLaunch(this); // aboard (on the pad) it rides along; anywhere else it is lost
            Vehicles.Sled.OnLaunch(this);   // N2: in the hold or on the pad it rides along; outside it is lost
            bool aboard = Player.Health.IsAlive && Ship.Contains(Player.transform.position);
            Ship.SetDoorOpen(false);
            // The launch is seen in the planet's light; orbit lighting comes when the ship is gone.
            if (State == RunState.Orbit)
            {
                // The launch is complete once the cinematic ends: the bodies are back in the hold and the crew is aboard. That is the save point.
                ShipCinematic.PlayLaunch(() =>
                {
                    if (State != RunState.Orbit) return;
                    DayCycle.StopDay();
                    if (inLaunchLocal) saveAfterLaunchLocal = true; // the cinematic couldn't play and ended at once: the gear isn't sorted yet
                    else SaveRun(false);
                });
            }
            else DayCycle.StopDay();
            Player.Movement.Pinned = false;
            UIState.BagOpen = UIState.TerminalOpen = UIState.VatOpen = false; // the shift report comes first

            LastLosses.Clear();
            bool alive = Player.Health.IsAlive;
            LeftBehind = alive && !aboard;
            if (!aboard)
            {
                // Left behind = reclassified (docs/DESIGN-V2.md 6.2): everything you carried is gone, weapons included.
                LastLosses.AddRange(Player.Inventory.LoseCarriedItems());
                Hud.Toast(alive
                    ? $"{Names.Mascot}: Contractor reclassified as a local asset. A replacement has been requisitioned. Thanks for your service!"
                    : $"{Names.Mascot}: Early retirement processed! A replacement has been requisitioned.", 7f);
                if (alive) Hud.FadeFromBlack(2.5f);
            }
            else if (endOfNight) Hud.Toast("Night is over. The ship launched.", 4f);

            Player.RespawnAt(Ship.SpawnPoint);
            OffsetSpawn();
            PlayerDeadThisDay = false;
            EndDeathState();
            UIState.OverlayOpen = State == RunState.GameOver || State == RunState.Victory;
            Progression.Save();

            // (The shift report says what day it is, what is due and the forecast.)
            if (State == RunState.Orbit && Day == 1 && Cycle > 1)
                Hud.Toast($"{Names.Mascot}: Quota paid! The family is so proud. The next {Quota} {Names.Currency} are due in {DaysPerCycle} days!", 8f);
            else if (State == RunState.GameOver) Sfx.Play2D(Sfx.Siren);

            inLaunchLocal = false;
            if (saveAfterLaunchLocal)
            {
                saveAfterLaunchLocal = false;
                SaveRun(false);
            }
        }

        /// <summary>Crewmates don't all stand on the same spot when they spawn.</summary>
        public void OffsetSpawn()
        {
            if (!Net.IsOnline) return;
            float slot = Net.LocalId % 4;
            Vector3 offset = Ship.SpawnPoint.right * (slot - 1.5f) * 1.1f;
            var cc = Player.GetComponent<CharacterController>();
            cc.enabled = false;
            Player.transform.position += offset;
            cc.enabled = true;
        }

        /// <summary>Host: contractors who won't be aboard when the doors close (alive outside, or dead and not carried back).</summary>
        private int MissingContractors()
        {
            if (!Net.IsOnline) return Player.Health.IsAlive && Ship.Contains(Player.transform.position) ? 0 : 1;
            int n = 0;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.IsSpawned && !(p.IsAlive.Value && Ship.Contains(p.transform.position))) n++;
            return n;
        }

        /// <summary>What the hold would bring at the chute now: loose finds, the organs on the tray, the bodies aboard sold whole.</summary>
        public int HoldValue
        {
            get
            {
                if (Ship == null) return 0;
                int sum = WorldItem.SellableInside(Ship).Sum(w => w.Value) + ShipStock.TotalValue;
                foreach (Carcass c in Carcass.Aboard()) if (!c.Cut) sum += c.ChuteValue;
                return sum;
            }
        }

        /// <summary>On pay day: how many credits a launch now would fall short, with everything aboard and on a parked buggy sold. 0 = covered, or not pay day.</summary>
        public int PayDayShort
        {
            get
            {
                if (State != RunState.Landed || DaysLeft > 1) return 0;
                int have = Credits + HoldValue;
                if (!Vehicles.BuggyFleet.OffPad)
                    foreach (Carcass c in Carcass.All) if (c != null && c.Stowed) have += c.ChuteValue;
                return Mathf.Max(0, Quota - have);
            }
        }

        /// <summary>What the hold brought on the last pay day, for the shift report.</summary>
        public int LastHoldSale { get; private set; }

        /// <summary>Pay day: loose finds are sold, and whatever the credits don't cover then comes out of the hold: organs first, then whole
        /// bodies, the cheapest first. The rest stays aboard.</summary>
        private void PayDaySell()
        {
            var cargo = WorldItem.SellableInside(Ship);
            int total = cargo.Sum(w => w.Value);
            foreach (WorldItem w in cargo) Destroy(w.gameObject);

            var organs = new List<OrganInstance>();
            foreach (OrganInstance o in ShipStock.Items.Where(o => o.Value > 0).OrderBy(o => o.Value))
            {
                if (Credits + total >= Quota) break;
                total += o.Value;
                organs.Add(o);
            }
            if (organs.Count > 0) ShipStock.Remove(organs);
            foreach (Carcass c in Carcass.Aboard().OrderBy(c => c.ChuteValue))
            {
                if (Credits + total >= Quota) break;
                total += c.TakeWhole();
            }

            if (total <= 0) return;
            LastHoldSale = total;
            AddEarnings(total);
            EconomyLog.Write("note", "pay day: the hold", total);
            if (Net.IsOnline) NetGame.Instance?.AnnounceRpc($"Pay day: sold from the hold for <color=#F2EB78>{Names.Scrip(total)}</color>.", 5f);
        }

        private string QuotaMissedText => $"Quota missed: you had {Credits} of {Quota} {Names.Currency} on pay day.";

        /// <summary>The first quota is paid: more shelves open in the store.</summary>
        public void EarnFirstQuota() => Deeds.Earn(Deed.FirstQuota);

        private void CheckQuota()
        {
            if (Credits >= Quota)
            {
                Credits -= Quota; // pay day: the quota is a bill, and what is left is the crew's to spend
                EconomyLog.Write("spend", "quota", -Quota);
                if (Cycle == 1) EarnFirstQuota();
                // Earning more than the quota pays Overtime XP: 1 XP per 5 credits, for the whole crew.
                int overtime = (EarnedThisCycle - Quota) / 5;
                if (overtime > 0)
                {
                    if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.XpRpc(overtime, Ship.transform.position);
                    else ReceiveXp(overtime, Ship.transform.position);
                    Hud.Toast($"Overtime: +{overtime} XP for beating the quota.", 5f);
                }
                Cycle++;
                Day = 1;
                EarnedThisCycle = 0;
                Quota = Balance.GetQuota(Cycle, Net.CrewCount);
                Sfx.Play2D(Sfx.Sell);
                Benefits.LoyaltyUsed = false;  // a new pay period: the waiver is back
                Benefits.QueueOffer();         // Mr. Wick offers a benefit once the launch and the report are over
            }
            else
            {
                State = RunState.GameOver;
                GameOverReason = QuotaMissedText;
                if (!Net.IsClientOnly) RunSave.Delete(); // a failed run can't be continued
            }
        }

        /// <summary>When the local player went down (Time.time): the respawn option waits a moment.</summary>
        public float DiedAt { get; private set; } = -99f;
        public const float RespawnDelay = 6f;

        public void OnPlayerDied()
        {
            if (State != RunState.Landed || PlayerDeadThisDay) return;
            PlayerDeadThisDay = true;
            DiedAt = Time.time;
            UIState.TerminalOpen = false;
            UIState.BagOpen = false;
            // Everything you carried tumbles out around the body; a body you were carrying is put down.
            Vector3 at = Player.transform.position;
            if (Player.Inventory.HandsFull && Player.Inventory.Hands.Item == Content.CrewBody) { NetPlayer.DropCarriedBody(at); SoloDropBody(at); }
            if (!FightTest.On) Player.Inventory.SpillAll(at);
            // Solo, your body falls here (online, NetPlayer shows it on every machine).
            if (!Net.IsOnline) soloBody = DeadBody.Make(CrewModel.Build(null, at, Player.transform.eulerAngles.y, CrewModel.Pose.Standing),
                Player.transform.forward * -1.5f, "You");
            if (soloBody != null)
            {
                soloBody.CanBeCarried = false;
                CrewWear.Apply(soloBody.Model, Worn);
            }
            Spectator.Begin();
            if (FightTest.On) FightTest.Instance.PlayerDied();
        }

        private DeadBody soloBody;

        /// <summary>The respawn fee: what you can pay of it (never more than you have).</summary>
        public int RespawnFee => RespawnWaived ? 0 : Mathf.Min(Credits, FullRespawnFee);

        /// <summary>Company Loyalty waives the first re-issue fee of each pay period.</summary>
        public bool RespawnWaived => Benefits.Has(BenefitId.CompanyLoyalty) && !Benefits.LoyaltyUsed;

        /// <summary>8% of this cycle's solo quota, at least 40 (docs/ECONOMY.md P8).</summary>
        public int FullRespawnFee => Mathf.Max(Content.RespawnFee, Mathf.RoundToInt(0.08f * Balance.GetQuota(Cycle, 1)));

        /// <summary>Dead player: get re-issued aboard the ship now, for a fee (instead of waiting to be carried back).</summary>
        public void RequestRespawn()
        {
            if (FightTest.On || !PlayerDeadThisDay || State != RunState.Landed || Time.time - DiedAt < RespawnDelay) return;
            if (Net.IsClientOnly)
            {
                NetGame.Instance?.RespawnRpc();
                return;
            }
            ServerRespawn(Net.LocalId);
        }

        /// <summary>Host: charge the fee (from the shared scrip) and bring that contractor back aboard.</summary>
        public void ServerRespawn(ulong clientId)
        {
            bool waived = RespawnWaived;
            int fee = RespawnFee;
            if (waived) Benefits.LoyaltyUsed = true;
            if (fee > 0) TrySpend(fee);
            string cost = fee > 0 ? $" (-{Names.Scrip(fee)})" : waived ? " (fee waived: Company Loyalty)" : "";
            if (!Net.IsOnline)
            {
                ReviveLocal(false, $"Re-issued aboard the ship{cost}. Try not to do that again.");
                return;
            }
            NetPlayer whose = NetPlayer.For(clientId);
            string message = $"{(whose != null ? whose.DisplayName : "A contractor")} was re-issued aboard the ship{cost}.";
            NetGame.Instance?.AnnounceRpc(message, 4f);
            if (clientId == Net.LocalId) ReviveLocal(false);
            else whose?.ReviveRpc(false);
            Hud.Toast(message, 4f);
        }

        /// <summary>Solo, dead: give up the day (the ship leaves; you wake up aboard in orbit).</summary>
        public void EndDayAfterDeath()
        {
            if (FightTest.On || !PlayerDeadThisDay || Net.IsOnline) return;
            Launch(false);
        }

        /// <summary>Launch, landing or a restart: no more spectating, the solo body is cleared away.</summary>
        private void EndDeathState()
        {
            Spectator.End();
            if (soloBody != null) Destroy(soloBody.gameObject);
            soloBody = null;
        }

        /// <summary>This machine's player is alive again, aboard the ship.</summary>
        public void ReviveLocal(bool carried, string message = null)
        {
            if (!PlayerDeadThisDay) return;
            PlayerDeadThisDay = false;
            Spectator.End();
            Player.RespawnAt(Ship.SpawnPoint);
            Player.Inventory.EnsureStandardIssue();
            OffsetSpawn();
            UIState.OverlayOpen = false;
            if (soloBody != null) Destroy(soloBody.gameObject);
            soloBody = null;
            Hud.FadeFromBlack(0.8f);
            Hud.Toast(message ?? (carried ? "Your crew carried you home. Back on your feet." : "Re-issued aboard the ship. Try not to do that again."), 4f);
        }

        public bool TravelToPlanet2()
        {
            if (Forward(NetGame.Action.Travel)) return true;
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
            if (Forward(NetGame.Action.Continue)) return;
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

        /// <summary>Solo: back to the title screen, or straight into a new run. Co-op: the host resets the run in place and everyone resets their gear.</summary>
        public void Restart(bool newRun = false)
        {
            if (Forward(NetGame.Action.Restart)) return;
            SaveOnLeaving();
            Time.timeScale = 1f;
            if (!Net.IsOnline)
            {
                beginOnLoad = newRun;
                UIState.Reset();
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            if (State == RunState.Landed)
            {
                Spawner.EndDay();
                WorldItem.DestroyAllOutside(Ship);
                Corpse.DestroyAll();
                Carcass.DestroyAll();
            }
            Credits = EarnedThisCycle = DaysSurvived = Kills = TotalEarned = 0;
            Deeds.Reset();
            Cycle = Day = 1;
            ResetBosses();
            StalkerStage = 0;
            StalkerDirector.Instance.ResetRun();
            BossDefeated = false;
            Quota = Balance.GetQuota(1, Net.CrewCount);
            Conditions.Reset();
            State = RunState.Orbit;
            RunId++;
            Benefits.Reset();
            RunSeed = Random.Range(1, 1000000);
            RegionsUnlocked = 1;
            RegionGate.RefreshAll(); // gates close again for the new run
            ShipStock.Clear();
            ResetVat();
            Vehicles.BuggyFleet.ResetRun(this);
            Vehicles.Sled.ResetRun();
            CrewGear.ResetRun();
            Credits = Content.PlaytestStartCredits;
            ResetLocalForNewRun();
            NetGame.Instance?.RestartRpc();
        }

        /// <summary>Your own side of a co-op restart: fresh gear, back on the ship.</summary>
        public void ResetLocalForNewRun()
        {
            UIState.Reset();
            Time.timeScale = 1f;
            if (DayCycle.Running) DayCycle.StopDay();
            Ship.SetDoorOpen(false);
            HasFloodlights = false;
            ResetGear();
            XpThisRun = 0;
            if (Net.IsClientOnly) Benefits.Reset();
            soloCarried = null;
            Yield.Clear();
            Player.Inventory.Initialise();
            Player.RespawnAt(Ship.SpawnPoint);
            OffsetSpawn();
            PlayerDeadThisDay = false;
            EndDeathState();
            Hud.Toast("New contract. Quota due in 3 days.", 5f);
        }

        // ---------- Mirroring the host (crewmates' machines) ----------

        private int mirroredRunId;

        /// <summary>Copies the host's state and plays the transitions locally (landing, launching, end screens).</summary>
        public void ApplyMirror(NetGame net)
        {
            var newState = (RunState)net.State.Value;
            Credits = net.Credits.Value;
            Quota = net.Quota.Value;
            Cycle = net.Cycle.Value;
            Day = net.Day.Value;
            DaysSurvived = net.DaysSurvived.Value;
            Kills = net.Kills.Value;
            TotalEarned = net.TotalEarned.Value;
            BossDefeated = net.BossDefeated.Value;
            HasFloodlights = net.Floodlights.Value;
            Upgrades = (CrewUpgrade)net.Upgrades.Value;
            RunSeed = net.RunSeed.Value;
            Benefits.Owned = net.OwnedBenefits.Value;
            Benefits.LoyaltyUsed = net.LoyaltyUsed.Value;
            Benefits.NightManagerUsed = net.NightManagerUsed.Value;
            DayCycle.SetExtraSeconds(net.NightExtra.Value);
            Conditions.Mirror((DayCondition)net.Forecast.Value, (DayCondition)net.Condition.Value);
            RegionsUnlocked = net.RegionsUnlocked.Value | 1; // before the landing below (its gates refresh from it)
            BuggyIssued = net.BuggyIssued.Value;
            if (newState == RunState.GameOver) GameOverReason = QuotaMissedText;

            if (mirroredRunId != net.RunId.Value)
            {
                mirroredRunId = net.RunId.Value; // a restart arrives as an RPC; nothing else to do here
            }

            RunState old = State;
            State = newState;
            if (old != newState)
            {
                if (old == RunState.Briefing && newState != RunState.Landed) BeginRunLocal();
                if (newState == RunState.Landed && old != RunState.Landed)
                {
                    UIState.OverlayOpen = false;
                    LandLocal();
                }
                if (old == RunState.Landed && newState != RunState.Landed) LaunchLocal(false);
                if (newState == RunState.GameOver || newState == RunState.Victory)
                {
                    UIState.TerminalOpen = false;
                    UIState.OverlayOpen = true;
                }
                if ((old == RunState.Victory || old == RunState.GameOver) && newState == RunState.Orbit) UIState.OverlayOpen = false;
            }

            if (State == RunState.Landed) DayCycle.SyncElapsed(net.Elapsed.Value);
        }

        // ---------- Rendering the fallen (docs/MECHANICS-PROPOSALS.md 3) ----------

        /// <summary>One contractor returned as company property today: for the shift report's YIELD line.</summary>
        public struct YieldEntry
        {
            public string Name;
            public int Weight, Credits;
        }

        /// <summary>Who was rendered since the last landing (every machine keeps the list from NoteRendered).</summary>
        public List<YieldEntry> Yield { get; } = new List<YieldEntry>();

        /// <summary>Credits for rendering a body now: 15% of this cycle's solo quota (a crewmate), or 8% (a previous crew's).</summary>
        public int RenderValue(bool wreck) =>
            Mathf.RoundToInt(Balance.GetQuota(Cycle, 1) * (wreck ? Balance.renderWreckFraction : Balance.renderCrewFraction));

        /// <summary>Every machine: the YIELD line, and Mr. Wick says thanks.</summary>
        public void NoteRendered(string who, int weight, int credits)
        {
            Yield.Add(new YieldEntry { Name = who, Weight = weight, Credits = credits });
            string line = $"{Names.Mascot}: Thank you for your contribution, {who}!";
            Hud.Announce($"{line}  <color=#F2EB78>+{Names.Scrip(credits)}</color>", 5f);
            Subtitles.Say(line, 5f);
            Sfx.Play2D(Sfx.Sell);
        }

        /// <summary>Host: a crewmate holds a fallen contractor at the Intake Chute and chooses to return company property.</summary>
        public bool ServerRender(ulong carrierId)
        {
            if (State != RunState.Landed || Ship == null) return false;
            NetPlayer carrier = NetPlayer.For(carrierId);
            if (carrier == null || !carrier.IsAlive.Value || !Ship.Contains(carrier.transform.position)) return false;
            DepositChute chute = DepositChute.Instance;
            if (chute != null && Vector3.Distance(chute.transform.position, carrier.transform.position) > 7f) return false;
            NetPlayer body = null;
            foreach (NetPlayer p in NetPlayer.All)
                if (p != null && p.IsSpawned && !p.IsAlive.Value && !p.Rendered.Value && p.CarriedBy.Value == carrierId) body = p;
            if (body == null) return false;

            int credits = RenderValue(false);
            AddEarnings(credits);
            body.ServerRendered();
            NoteRendered(body.DisplayName, Mathf.RoundToInt(Content.CrewBody.weight), credits);
            NetGame.Instance?.RenderedRpc(body.DisplayName, Mathf.RoundToInt(Content.CrewBody.weight), credits);
            return true;
        }

        /// <summary>The rendered contractor's own machine: this run's XP is taken back.</summary>
        public void LoseRunXp()
        {
            int lost = XpThisRun;
            if (lost > 0) Progression.RemoveXp(lost);
            XpThisRun = 0;
            Hud.Toast(lost > 0 ? $"Rendered: this run's {lost} XP stays with the company." : "Rendered. Nothing earned this run to lose.", 5f);
        }

        // Solo: a previous crew's body found in the world, carried by the player (null otherwise).
        private DeadBody soloCarried;
        public DeadBody SoloCarried => soloCarried;

        public void SoloCarry(DeadBody body, PlayerRefs p)
        {
            if (Net.IsOnline || soloCarried != null) return;
            if (!p.Inventory.TryCarryInHands(Content.CrewBody, 0, out _)) return;
            body.EnsureRagdoll();
            body.AttachTo(p.transform);
            soloCarried = body;
        }

        public void SoloDropBody(Vector3 at)
        {
            if (soloCarried == null) return;
            soloCarried.DropAt(at, Vector3.zero);
            soloCarried = null;
        }

        /// <summary>Solo: feed the carried body to the chute.</summary>
        public bool SoloRender()
        {
            if (Net.IsOnline || soloCarried == null || State != RunState.Landed) return false;
            int credits = RenderValue(true);
            string who = soloCarried.Name;
            Destroy(soloCarried.gameObject);
            soloCarried = null;
            Player.Inventory.ClearHands();
            AddEarnings(credits);
            NoteRendered(who, Mathf.RoundToInt(Content.CrewBody.weight), credits);
            return true;
        }

        // ---------- Economy ----------

        public bool TrySpend(int amount)
        {
            if (Credits < amount) return false;
            Credits -= amount;
            EconomyLog.Write("spend", "", -amount);
            return true;
        }

        public void AddEarnings(int amount)
        {
            if (amount <= 0) return;
            EconomyLog.Write("earn", "", amount);
            Credits += amount;
            EarnedThisCycle += amount;
            TotalEarned += amount;
        }

        /// <summary>The Intake Chute (host side): a crewmate's carried loot plus everything lying in the cargo hold.</summary>
        public void SellAtChute(int carriedValue)
        {
            var cargo = WorldItem.SellableInside(Ship);
            int total = carriedValue + cargo.Sum(w => w.Value);
            foreach (WorldItem w in cargo) Destroy(w.gameObject);
            if (total <= 0) return;
            AddEarnings(total);
            Sfx.Play2D(Sfx.Sell);
            Hud.Announce($"Sold for <color=#F2EB78>{Names.Scrip(total)}</color>.  Credits {Credits} / quota {Quota}", 3f);
        }

        /// <summary>Host side of a kill: counts it and shares the XP with everyone nearby.</summary>
        public void RegisterKill(CreatureData data, bool rare, bool night, Vector3 where)
        {
            if (FightTest.On) return;
            Kills++;
            Deeds.Earn(Deed.FirstKill);
            float xp = data.xpReward;
            if (night) xp *= Balance.nightXpMultiplier;
            if (rare) xp *= Balance.rareXpMultiplier;
            int gained = Mathf.RoundToInt(xp);
            if (Net.IsOnline && NetGame.Instance != null) NetGame.Instance.XpRpc(gained, where);
            else ReceiveXp(gained, where);
        }

        /// <summary>Your share of a kill's XP, if you were close enough (or offline).</summary>
        public void ReceiveXp(int xp, Vector3 where)
        {
            if (Net.IsOnline && Player != null && Vector3.Distance(Player.transform.position, where) > Balance.xpShareRadius) return;
            int levelBefore = Progression.Level(Balance);
            XpThisRun += xp;
            Progression.AddXp(xp);
            int levelAfter = Progression.Level(Balance);
            if (levelAfter > levelBefore) Hud.Toast($"LEVEL UP: level {levelAfter}, {Progression.Rank(levelAfter)}", 5f);
        }

        /// <summary>A new run: no recipes known, no lures, the vat empty.</summary>
        private void ResetVat()
        {
            Recipes.Reset();
            LureSac.DestroyAll();
            if (Vat.Instance != null) Vat.Instance.Cancel();
        }


        // ---------- Events ----------

        private void OnPhaseChanged(DayPhase phase)
        {
            if (FightTest.On) return;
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
                    if (Net.IsServer) Spawner.OnNightStarted();
                    Hud.Toast("Night has fallen. The ship launches at 04:00.", 6f);
                    break;
            }
        }

        private void OnLaunchWarning()
        {
            Sfx.Play2D(Sfx.Siren);
            Hud.Toast("WARNING: the ship launches in 30 seconds! Get inside.", 6f);
        }

        // ---------- Test keys (the host's machine, or single player) ----------

        private void HandleTestKeys()
        {
            Keyboard kb = Keyboard.current;
            if (!DevMode.Enabled || kb == null || UIState.Paused || !Net.IsServer) return;

            if (kb.f5Key.wasPressedThisFrame && State == RunState.Landed)
            {
                DayCycle.SkipPhase();
                Hud.Toast("[Test] Skipped to the next time of day.", 2f);
            }
            if (kb.f6Key.wasPressedThisFrame && State != RunState.Briefing)
            {
                AddEarnings(100);
                Hud.Toast("[Test] +100 credits (counts toward the quota).", 2f);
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
            }        }

        private void OnApplicationQuit() => SaveOnLeaving();
    }
}
