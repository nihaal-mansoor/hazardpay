using System;

namespace HazardPay.Core
{
    /// <summary>
    /// Whose progress this copy of the game writes. Copies started for testing (<c>-dev</c>, <c>-autoland</c>,
    /// <c>-coop-probe</c>) keep their own save, records, XP and journal, so a test never touches the player's.
    /// </summary>
    public static class Profile
    {
        /// <summary>Empty for a player, otherwise "dev", "smoke", "probe" or "fight".</summary>
        public static readonly string Name = Pick(Environment.GetCommandLineArgs());

        private static string Pick(string[] args)
        {
            if (Array.IndexOf(args, "-coop-probe") >= 0) return "probe";
            if (Array.IndexOf(args, "-autoland") >= 0) return "smoke";
            if (FightTest.On) return "fight";
            return DevMode.Flag ? "dev" : "";
        }

        /// <summary>A PlayerPrefs key for progress (settings are shared by every copy).</summary>
        public static string Key(string key) => Name.Length == 0 ? key : Name + "." + key;

        /// <summary>Where playtest logs go: a player's own in PlaytestLogs, those of the editor and test copies in a folder below it.</summary>
        public static string LogFolder
        {
            get
            {
                string folder = System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "PlaytestLogs");
                string test = UnityEngine.Application.isEditor ? "editor" : Name;
                return test.Length == 0 ? folder : System.IO.Path.Combine(folder, test);
            }
        }

        /// <summary>A progress file: for a -dev copy run_save.json becomes run_save_dev.json.</summary>
        public static string File(string name) => Name.Length == 0 ? name : name.Replace(".json", "_" + Name + ".json");
    }
}
