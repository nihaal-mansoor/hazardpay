using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Core
{
    /// <summary>
    /// Measures how many inputs (key presses and menu clicks) and seconds each task takes, so we can keep
    /// routine tasks down to one input. Movement and combat keys are not counted.
    /// A task starts when you target its object (or open a menu) and ends when it's done.
    /// Saved locally: %USERPROFILE%\AppData\LocalLow\DefaultCompany\Hazard Pay\PlaytestLogs\
    /// </summary>
    [DefaultExecutionOrder(-200)] // count each press before anything reacts to it
    public class InputTracker : MonoBehaviour
    {
        private static InputTracker instance;

        private int inputsSinceStart;
        private float taskStart;
        private string logPath;
        private readonly Dictionary<string, List<(int inputs, float seconds)>> results =
            new Dictionary<string, List<(int, float)>>();

        // Rebindable task keys (read through Keys, so a rebound key is still counted) plus the fixed ones.
        private static readonly GameKey[] CountedActions = { GameKey.Interact, GameKey.Drop, GameKey.Heal, GameKey.Bag };

        private static readonly Key[] CountedKeys =
        {
            Key.Escape, Key.Enter, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4
        };

        private void Awake()
        {
            instance = this;
            string folder = Profile.LogFolder;
            Directory.CreateDirectory(folder);
            logPath = Path.Combine(folder, $"inputs-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
            File.WriteAllText(logPath, "time,task,inputs,seconds\n");
            taskStart = Time.unscaledTime;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                foreach (GameKey g in CountedActions)
                    if (Keys.Down(g)) inputsSinceStart++;
                foreach (Key k in CountedKeys)
                    if (kb[k].wasPressedThisFrame) inputsSinceStart++;
            }

            // Clicks only count when they're on a menu (not when shooting).
            Mouse mouse = Mouse.current;
            if (mouse != null && UIState.CursorNeeded &&
                (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                inputsSinceStart++;
        }

        /// <summary>Starts timing a task (e.g. you started looking at the deposit chute).</summary>
        public static void BeginTask()
        {
            if (instance == null) return;
            instance.inputsSinceStart = 0;
            instance.taskStart = Time.unscaledTime;
        }

        /// <summary>Records a finished task with the inputs and time since it began.</summary>
        public static void CompleteTask(string task)
        {
            if (instance == null) return;
            // The input that completed the task may be counted this frame or the next; never record 0.
            int inputs = Mathf.Max(1, instance.inputsSinceStart);
            float seconds = Time.unscaledTime - instance.taskStart;
            instance.Record(task, inputs, seconds);
            instance.inputsSinceStart = 0;
            instance.taskStart = Time.unscaledTime;
        }

        private void Record(string task, int inputs, float seconds)
        {
            if (!results.TryGetValue(task, out var list)) results[task] = list = new List<(int, float)>();
            list.Add((inputs, seconds));
            try { File.AppendAllText(logPath, $"{DateTime.Now:HH:mm:ss},{task},{inputs},{seconds:0.0}\n"); }
            catch (IOException) { }
        }

        public static string Summary()
        {
            if (instance == null || instance.results.Count == 0) return "No tasks recorded yet.";
            var sb = new StringBuilder();
            sb.AppendLine("task                     count  avg inputs  max inputs  avg seconds");
            foreach (var pair in instance.results.OrderBy(p => p.Key))
            {
                var list = pair.Value;
                sb.AppendLine($"{pair.Key,-24} {list.Count,5}  {list.Average(r => r.inputs),10:0.0}  {list.Max(r => r.inputs),10}  {list.Average(r => r.seconds),11:0.0}");
            }
            sb.Append("log: " + instance.logPath);
            return sb.ToString();
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            try { File.WriteAllText(Path.ChangeExtension(logPath, ".summary.txt"), Summary()); }
            catch (IOException) { }
        }
    }
}
