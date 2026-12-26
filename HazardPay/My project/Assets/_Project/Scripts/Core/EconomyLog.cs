using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The economy ledger for tuning (docs/ECONOMY.md P12): one CSV line per credit earned or spent, plus notes
    /// (sales by item, fees, pay day), saved next to the input logs:
    /// %USERPROFILE%\AppData\LocalLow\DefaultCompany\Hazard Pay\PlaytestLogs\economy-*.csv (one file per session).
    /// "earn" and "spend" lines are the ledger (they add up to the credits); "note" lines explain them.
    /// Only the host (or single player) writes: the books live there.
    /// </summary>
    public static class EconomyLog
    {
        private static string path;

        public static void Write(string kind, string detail, int amount)
        {
            try
            {
                if (Networking.Net.IsClientOnly) return;
                GameManager gm = GameManager.Instance;
                if (path == null)
                {
                    string folder = Profile.LogFolder;
                    Directory.CreateDirectory(folder);
                    path = Path.Combine(folder, $"economy-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
                    File.AppendAllText(path, "realtime,cycle,day,clock,crew,kind,detail,amount,credits,earnedThisCycle,quota\n");
                }
                string clock = gm != null && gm.DayCycle != null && gm.State == RunState.Landed
                    ? gm.DayCycle.Hour.ToString("0.00", CultureInfo.InvariantCulture) : "";
                string line = string.Join(",",
                    Time.realtimeSinceStartup.ToString("0.0", CultureInfo.InvariantCulture),
                    gm != null ? gm.Cycle : 0, gm != null ? gm.Day : 0, clock, Networking.Net.CrewCount,
                    kind, Quote(detail), amount,
                    gm != null ? gm.Credits : 0, gm != null ? gm.EarnedThisCycle : 0, gm != null ? gm.Quota : 0);
                File.AppendAllText(path, line + "\n");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[EconomyLog] " + e.Message);
            }
        }

        private static string Quote(string s) => string.IsNullOrEmpty(s) ? "" : "\"" + s.Replace("\"", "'") + "\"";
    }
}
