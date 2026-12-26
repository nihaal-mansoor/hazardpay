using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.UI
{
    /// <summary>
    /// The shift report, after each launch: kills, loot sold, distance walked, the best find, who went down, what was
    /// lost, and the quota, with Mr. Wick's sign-off. Collected here; shown by <see cref="ReportScreen"/> once the launch
    /// shot is over (Space or Enter closes it; it closes itself after a while).
    /// </summary>
    public class DaySummary : MonoBehaviour
    {
        public struct Line
        {
            public string Label, Value;
            /// <summary>"" normal, "red", "green", "amber".</summary>
            public string Tone;
        }

        private static string bestName;
        private static int bestValue;

        /// <summary>The best catch of the whole run (saved with it).</summary>
        public static string RunBest { get; private set; }
        public static int RunBestValue { get; private set; }

        public static void RestoreRunBest(string name, int value)
        {
            RunBest = string.IsNullOrEmpty(name) ? null : name;
            RunBestValue = value;
        }

        /// <summary>A body was cut open: its best organ counts as a find.</summary>
        public static void NoteOrgans(List<OrganInstance> organs)
        {
            if (organs == null) return;
            foreach (OrganInstance o in organs)
                if (o != null && o.Def != null) NoteBest(o.Def.DisplayName, o.Value);
        }

        private static void OnCut(string species, List<OrganInstance> organs) => NoteOrgans(organs);

        private static void NoteBest(string name, int value)
        {
            if (value > bestValue) { bestValue = value; bestName = name; }
            if (value > RunBestValue) { RunBestValue = value; RunBest = name; }
        }
        private static DaySummary instance;

        /// <summary>Hud.Loot calls this for everything picked up or harvested (the best find of the day).</summary>
        public static void NoteFind(ItemData item, int value)
        {
            if (item == null || !item.IsSellable) return;
            NoteBest(item.displayName, value);
        }

        public static bool Showing => instance != null && instance.showing && !ShipCinematic.Playing;
        public static string Title => instance != null ? instance.title : "";
        public static IReadOnlyList<Line> Lines => instance != null ? instance.lines : new List<Line>();
        public static string SignOff => instance != null ? instance.signOff : "";
        public static float ShownAt => instance != null ? instance.shownAt : 0f;

        public static void Dismiss()
        {
            if (instance != null) instance.showing = false;
        }

        private RunState lastState;
        private int kills0, earned0, day0;
        private float walked;
        private Vector3 lastPos;
        private int myDowns;
        private bool wasAlive = true;
        private readonly List<string> crewDowns = new List<string>();
        private readonly Dictionary<NetPlayer, bool> crewAlive = new Dictionary<NetPlayer, bool>();

        private bool showing;
        private float shownAt;
        private readonly List<Line> lines = new List<Line>();
        private string title, signOff;

        // The planet is finished once the last boss is aboard. It may only count as aboard moments after the launch (it rode in the buggy).
        private const float PlanetDoneWithin = 12f;
        private bool planetReported = true;
        private int runOfReport = -1;
        private float dayEndedAt;

        private void Awake() => instance = this;
        private void OnEnable() => ShipStock.OnCarcassCut += OnCut; // the host hears of every cut
        private void OnDisable() => ShipStock.OnCarcassCut -= OnCut;

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;

            if (gm.State == RunState.Landed && lastState != RunState.Landed) StartDay(gm);
            if (gm.State != RunState.Landed && lastState == RunState.Landed) EndDay(gm);
            lastState = gm.State;
            if (!planetReported && gm.State == RunState.Orbit && gm.RunId == runOfReport && Deeds.Has(Deed.RegionBoss5) && Time.unscaledTime - dayEndedAt < PlanetDoneWithin)
                PlanetDone(gm);

            if (gm.State == RunState.Landed)
            {
                Vector3 p = gm.Player.transform.position;
                Vector3 d = p - lastPos;
                d.y = 0f;
                if (d.magnitude < 5f && gm.Player.Health.IsAlive) walked += d.magnitude; // ignore teleports (doors)
                lastPos = p;
                bool alive = gm.Player.Health.IsAlive;
                if (wasAlive && !alive) myDowns++;
                wasAlive = alive;
                foreach (NetPlayer np in NetPlayer.All)
                {
                    if (np == null || np.IsOwner || !np.IsSpawned) continue;
                    bool a = np.IsAlive.Value;
                    if (crewAlive.TryGetValue(np, out bool was) && was && !a) crewDowns.Add(np.DisplayName);
                    crewAlive[np] = a;
                }
            }

            if (showing && ShipCinematic.Playing) shownAt = Time.unscaledTime; // the report waits for the launch shot
            if (showing)
            {
                Keyboard kb = Keyboard.current;
                bool skip = Time.unscaledTime - shownAt > 0.8f && kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
                if (skip || Time.unscaledTime - shownAt > 25f || gm.State != RunState.Orbit) showing = false;
            }
        }

        private void StartDay(GameManager gm)
        {
            kills0 = gm.Kills;
            earned0 = gm.TotalEarned;
            day0 = gm.Day;
            walked = 0f;
            lastPos = gm.Player.transform.position;
            myDowns = 0;
            wasAlive = true;
            crewDowns.Clear();
            crewAlive.Clear();
            Breakage.ResetDay();
            bestName = null;
            bestValue = 0;
            if (gm.DaysSurvived == 0) RestoreRunBest(null, 0);
            planetReported = Deeds.Has(Deed.RegionBoss5);
            runOfReport = gm.RunId;
        }

        /// <summary>Turns today's report into the one for the whole planet: the run's totals in place of the day's.</summary>
        private void PlanetDone(GameManager gm)
        {
            planetReported = true;
            if (lines.Count < DayRows) return;
            lines.RemoveRange(0, DayRows);
            lines.InsertRange(0, new[]
            {
                new Line { Label = "Days worked", Value = gm.DaysSurvived.ToString(), Tone = "" },
                new Line { Label = "Creatures killed", Value = gm.Kills.ToString("N0"), Tone = "" },
                new Line { Label = "Credits earned", Value = gm.TotalEarned.ToString("N0"), Tone = "green" },
                new Line { Label = "Best catch", Value = RunBest != null ? $"{RunBest}  ({RunBestValue})" : "Every one of them", Tone = "amber" }
            });
            title = "PLANET 1 COMPLETE";
            signOff = $"{Names.Mascot}: All five regions, and every boss brought home! The family has never been prouder. Stay and hunt as long as you like!";
            showing = true;
            shownAt = Time.unscaledTime;
            Sfx.Play2D(Sfx.Rare);
        }

        /// <summary>The rows about the day itself, at the top of every report.</summary>
        private const int DayRows = 4;

        private void Add(string label, string value, string tone = "") => lines.Add(new Line { Label = label, Value = value, Tone = tone });

        private void EndDay(GameManager gm)
        {
            lines.Clear();
            dayEndedAt = Time.unscaledTime;
            int kills = gm.Kills - kills0;
            int sold = gm.TotalEarned - earned0;
            Add("Creatures killed", kills.ToString());
            Add("Loot sold", Names.Scrip(Mathf.Max(0, sold)));
            Add("Distance walked", $"{walked / 1000f:0.0} km");
            Add("Best find", bestName != null ? $"{bestName}  ({bestValue})" : "Nothing worth mentioning", bestName != null ? "" : "off");
            if (myDowns > 0) Add("You went down", myDowns == 1 ? "Once" : myDowns + " times", "red");
            if (crewDowns.Count > 0) Add("Crew down", string.Join(", ", crewDowns), "red");
            if (gm.LeftBehind) Add("You", "Left behind when the ship launched", "red");
            // Left behind or not recovered: what it cost (docs/DESIGN-V2.md 6.2, 12.4).
            if (gm.LastReplacements > 0)
                Add("Replacement contractors", (gm.LastReplacements > 1 ? $"x{gm.LastReplacements}" : "1") +
                    (gm.LastReplacementCost > 0 ? $"   -{Names.Scrip(gm.LastReplacementCost)}" : ""), "red");
            if (gm.LastLosses.Count > 0)
                Add("Lost", string.Join(", ", gm.LastLosses.GetRange(0, Mathf.Min(4, gm.LastLosses.Count))) +
                    (gm.LastLosses.Count > 4 ? $" and {gm.LastLosses.Count - 4} more" : ""), "red");
            if (Vehicles.BuggyFleet.Lost) Add("Buggy", $"Left behind. A new one costs {Names.Scrip(Content.BuggyReplaceFee)}", "red");
            if (Breakage.Total > 0) Add("Breakage", $"-{Names.Scrip(Breakage.Total)}   Handle with family care!", "red");
            // Rendered contractors (docs/MECHANICS-PROPOSALS.md 3): the ledger calls it the yield.
            foreach (GameManager.YieldEntry y in gm.Yield)
                Add("YIELD", $"{y.Name}, {y.Weight} kg   +{Names.Scrip(y.Credits)}", "amber");
            if (gm.LastHoldSale > 0) Add("Sold from the hold", $"+{Names.Scrip(gm.LastHoldSale)} for pay day");
            bool met = gm.Credits >= gm.Quota;
            bool newCycle = gm.Day == 1 && gm.Cycle > 1 && gm.State == RunState.Orbit;
            if (gm.State == RunState.GameOver) Add("Quota", "Missed", "red");
            else if (newCycle) Add("Quota", $"Paid.  {gm.Quota} due in {gm.DaysPerCycle} days", "green");
            else Add("Quota", $"{gm.Credits} / {gm.Quota}" + (met ? "   Covered" : $"   due in {gm.DaysLeft} day{(gm.DaysLeft == 1 ? "" : "s")}"), met ? "green" : "");

            if (gm.State == RunState.Orbit && Conditions.Forecast != DayCondition.Clear) Add("Next landing", Conditions.Name(Conditions.Forecast), "amber");

            // Mr. Wick signs off (docs/WORLD-BIBLE.md 6: cheerful euphemism, at most one dark line).
            if (gm.State == RunState.GameOver) signOff = $"{Names.Mascot}: Thank you for your service. Please return all company property.";
            else if (gm.LastReplacements > 0) signOff = $"{Names.Mascot}: Replacement contractors have been requisitioned. Chin up!";
            else if (Breakage.Total >= 30) signOff = $"{Names.Mascot}: Some of the haul arrived in pieces. Handle with family care!";
            else if (met || newCycle) signOff = $"{Names.Mascot}: Fantastic shift, team! The family is proud of you.";
            else if (sold > 0) signOff = $"{Names.Mascot}: Every gram counts! Same time tomorrow, team.";
            else signOff = $"{Names.Mascot}: A quiet shift! Tomorrow is another chance to make the family proud.";

            title = $"SHIFT REPORT";
            showing = gm.State == RunState.Orbit; // the game-over screen has its own report
            shownAt = Time.unscaledTime;
            // Remember the day this report is about.
            dayOfReport = day0;
        }

        /// <summary>Screenshots: a sample report.</summary>
        public static void Test()
        {
            if (instance == null) return;
            GameManager gm = GameManager.Instance;
            instance.lines.Clear();
            instance.Add("Creatures killed", "7");
            instance.Add("Loot sold", Names.Scrip(214));
            instance.Add("Distance walked", "2.4 km");
            instance.Add("Best find", "Flight Recorder  (70)");
            instance.Add("You went down", "Once", "red");
            instance.Add("Quota", gm != null ? $"{gm.Credits} / {gm.Quota}   due in {gm.DaysLeft} days" : "", "");
            instance.signOff = $"{Names.Mascot}: Every gram counts! Same time tomorrow, team.";
            instance.title = "SHIFT REPORT";
            instance.dayOfReport = gm != null ? gm.Day : 1;
            instance.showing = true;
            instance.shownAt = Time.unscaledTime + 60f;
        }

        private int dayOfReport;
        public static int Day => instance != null ? instance.dayOfReport : 0;
    }
}
