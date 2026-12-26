using System;
using System.IO;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>One bag stack, hotbar slot or loose item. Items and weapons are named by their display name.</summary>
    [Serializable]
    public class SavedStack
    {
        public string item = "";
        public string weapon = "";
        public int count = 1;
        public int value;
        public int ammo;
        public float charge = 1f;
        public int gx, gy;
        public bool rot;
    }

    /// <summary>What one contractor carries: bag size, quick slots (empty slots have no names), bag grid, both hands.</summary>
    [Serializable]
    public class SavedInventory
    {
        public int bagTier;
        public int selected;
        public SavedStack[] hotbar = new SavedStack[0];
        public SavedStack[] bag = new SavedStack[0];
        public SavedStack hands;
        /// <summary>WornGear bits (0 in saves from before worn gear).</summary>
        public int worn;
    }

    /// <summary>One contractor's gear, keyed by player ("host" for the host or a solo player).</summary>
    [Serializable]
    public class SavedPlayer
    {
        public string key = RunSave.HostKey;
        public SavedInventory inventory = new SavedInventory();
    }

    /// <summary>A carcass kept in the hold: what it was, how it died (the seed and organ state), and where it lies (ship-local).</summary>
    [Serializable]
    public class SavedBody
    {
        public string species = "";
        public bool rare, boss, night, roadkill;
        public float size = 1f, mass = 100f, pay = 1f;
        public int value, seed, bolts, towRolls;
        /// <summary>Organ slots scavengers ate, of how many there were (0 = untouched).</summary>
        public int eatenSlots, startSlots;
        public float fastTowMetres;
        public int[] zoneHits = new int[3];
        public string organs = "";
        public Vector3 pos;
    }

    /// <summary>An item lying loose in the ship.</summary>
    [Serializable]
    public class SavedLure
    {
        public int region = 1;
        public bool prime;
        public Vector3 pos;
    }

    [System.Serializable]
    public class SavedLoose
    {
        public string item = "";
        public int count = 1, value;
        public Vector3 pos;
    }

    /// <summary>The whole run, as written to run_save.json. Plain data only (Unity's JsonUtility): no dictionaries, no polymorphism.</summary>
    [Serializable]
    public class RunSaveData
    {
        public int version;
        public string saved = "";
        public string gameVersion = "";
        /// <summary>Written when the ship lands: loading it spends that day (nothing sold or earned from it).</summary>
        public bool landed;

        public int runSeed, cycle = 1, day = 1, credits, quota, earnedThisCycle, daysSurvived, kills, totalEarned, xpThisRun, regionsUnlocked = 1;
        /// <summary>The best catch of the run, for the planet's report.</summary>
        public string bestCatch;
        public int bestCatchValue;
        public bool buggyIssued, hasArmor, hasFloodlights, bossDefeated, sledOwned;
        /// <summary>CrewUpgrade bits.</summary>
        public int upgrades;
        /// <summary>Saves from before bosses were counted per region: one boss's wounds. Read, never written.</summary>
        public float bossHealth = 1f;
        public int bossSacs;
        /// <summary>Each region boss's wounds (region 1 first).</summary>
        public float[] bossHealthByRegion = new float[0];
        public int[] bossSacsByRegion = new int[0];
        public int stalkerStage;
        /// <summary>The Stalker's kills this run, the gun it took (weapon name, empty for none), its rounds, and how many shots it has practised.</summary>
        public int stalkerKills, stalkerRounds, stalkerShots;
        public string stalkerGun = "";

        public int deedMask;
        public int[] deedOrder = new int[0];

        public int benefitsOwned;
        public bool loyaltyUsed, nightManagerUsed, benefitOfferWaiting;

        public int forecast;

        public float buggyFuel, buggyHealth = 1f;
        public bool buggyLost, buggyIssueAnnouncement;

        public string shipStock = "";
        public int recipeMask;
        public SavedLure[] lures = new SavedLure[0];
        public SavedBody[] bodies = new SavedBody[0];
        public SavedLoose[] loose = new SavedLoose[0];
        public SavedPlayer[] players = new SavedPlayer[0];
    }

    /// <summary>
    /// The run's one save file (docs/BUILD-PLAN.md N5). Written when a launch completes (the ship is in orbit), when a run starts, and
    /// again, marked <c>landed</c>, the moment the ship lands: quitting on the ground resumes in orbit with that day spent. Only the host
    /// (or a solo player) writes or loads it. A failed quota deletes it. Anything unreadable or from another version is rejected, never
    /// loaded half-way.
    /// </summary>
    public static class RunSave
    {
        /// <summary>Bump when a field changes meaning or goes away. Adding a field with a sensible default needs no bump.</summary>
        public const int Version = 1;
        public const string HostKey = "host";

        public enum Status { None, Valid, Rejected }

        private static string fileName;

        /// <summary>The file inside Application.persistentDataPath. The editor has its own file, so editor tests never touch a player's save.</summary>
        public static string FileName
        {
            get
            {
                if (fileName == null) fileName = Application.isEditor ? "run_save_editor.json" : Profile.File("run_save.json");
                return fileName;
            }
        }

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Tests and smoke runs use their own file (<c>-save-slot name.json</c> on the command line).</summary>
        public static void UseSlot(string name)
        {
            fileName = string.IsNullOrEmpty(name) ? null : name;
            Refresh();
        }

        /// <summary>What the menu shows: is there a save, and if the file is there but unusable, why not.</summary>
        public static Status State { get; private set; }
        public static string Problem { get; private set; } = "";
        public static string Summary { get; private set; } = "";

        /// <summary>True while a save is being applied (so nothing writes over it).</summary>
        public static bool Loading { get; set; }

        /// <summary>Reads the file once and caches the verdict for the menu.</summary>
        public static void Refresh()
        {
            if (!File.Exists(FilePath)) { State = Status.None; Problem = ""; Summary = ""; return; }
            if (TryLoad(out RunSaveData d, out string error))
            {
                State = Status.Valid;
                Problem = "";
                int days = Content.Balance != null ? Content.Balance.daysPerCycle : 3;
                ResumePoint(d, days, out int cycle, out int day);
                Summary = $"Cycle {cycle}, day {day} of {days}";
            }
            else
            {
                State = Status.Rejected;
                Problem = error;
                Summary = "";
            }
        }

        /// <summary>The cycle and day Continue puts you on (a landed save has that day spent already).</summary>
        public static void ResumePoint(RunSaveData d, int daysPerCycle, out int cycle, out int day)
        {
            cycle = d.cycle;
            day = d.day;
            if (!d.landed) return;
            day++;
            if (day > daysPerCycle) { cycle++; day = 1; }
        }

        public static bool Exists => State == Status.Valid;

        public static bool TryLoad(out RunSaveData data, out string error)
        {
            data = null;
            error = null;
            string path = FilePath;
            string text;
            try
            {
                if (!File.Exists(path)) { error = "No saved run."; return false; }
                text = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                error = "The save file can't be read (" + e.GetType().Name + ").";
                return false;
            }
            return TryParse(text, out data, out error);
        }

        /// <summary>Parses and checks save text. Never throws.</summary>
        public static bool TryParse(string text, out RunSaveData data, out string error)
        {
            data = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text)) { error = "The save file is empty."; return false; }
            RunSaveData d;
            try { d = JsonUtility.FromJson<RunSaveData>(text); }
            catch (Exception) { error = "The save file is damaged."; return false; }
            if (d == null) { error = "The save file is damaged."; return false; }
            if (d.version != Version)
            {
                error = d.version > Version ? "This save was made by a newer version of the game."
                    : d.version <= 0 ? "The save file is damaged."
                    : "This save was made by an older version of the game.";
                return false;
            }
            if (d.cycle < 1 || d.day < 1 || d.day > 99 || d.quota < 0 || d.credits < 0 || d.earnedThisCycle < 0
                || d.regionsUnlocked < 1 || d.bodies == null || d.players == null || d.loose == null || d.deedOrder == null)
            {
                error = "The save file is damaged.";
                return false;
            }
            data = d;
            return true;
        }

        /// <summary>Writes the save (to a temp file first, then swapped in, so a crash can't leave half a file).</summary>
        public static bool Write(RunSaveData d)
        {
            if (d == null || Loading) return false;
            try
            {
                string path = FilePath;
                string tmp = path + ".tmp";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tmp, JsonUtility.ToJson(d, false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RunSave] could not write the save: " + e.Message);
                return false;
            }
            Refresh();
            return true;
        }

        public static void Delete()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
                if (File.Exists(FilePath + ".tmp")) File.Delete(FilePath + ".tmp");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RunSave] could not delete the save: " + e.Message);
            }
            Refresh();
        }
    }
}
