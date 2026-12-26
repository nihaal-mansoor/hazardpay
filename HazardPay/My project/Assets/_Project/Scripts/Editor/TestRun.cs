using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// A small runner for bridge tests that need play mode: a list of named coroutines run one after another from
    /// EditorApplication.update. An exception or an overrun becomes a FAIL line and the next test runs.
    /// Use: <c>run.Start(tests)</c> from a command, <c>run.Report()</c> from another.
    /// </summary>
    internal sealed class TestRun
    {
        public readonly List<string> Results = new List<string>();
        public Action Cleanup;
        public float BudgetPerTest = 150f;

        private IEnumerator routine;
        private bool running;
        private string current = "-";
        private float deadline;
        private readonly string title;

        public TestRun(string title) { this.title = title; }

        public bool Running => running;

        public void Add(string line)
        {
            Results.Add(line);
            Debug.Log($"[{title}] {line}");
        }

        public void Pass(string name, bool ok, string detail) => Add($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");

        public string Start(List<(string name, Func<IEnumerator> body)> tests)
        {
            if (!EditorApplication.isPlaying) return "error: not in Play mode";
            Results.Clear();
            routine = Flatten(Sequence(tests));
            running = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return $"started {tests.Count} tests ({title}.Report for the result)";
        }

        public string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(running ? $"[running: {current}]" : "[done]");
            foreach (string r in Results) sb.AppendLine(r);
            return sb.ToString().TrimEnd();
        }

        public string Stop()
        {
            Finish("stopped");
            return Report();
        }

        private IEnumerator Sequence(List<(string name, Func<IEnumerator> body)> tests)
        {
            foreach ((string name, Func<IEnumerator> body) in tests)
            {
                current = name;
                deadline = Time.realtimeSinceStartup + BudgetPerTest;
                yield return Guard(name, body());
                Cleanup?.Invoke();
            }
        }

        private IEnumerator Guard(string name, IEnumerator body)
        {
            IEnumerator flat = Flatten(body);
            while (true)
            {
                bool more;
                try { more = flat.MoveNext(); }
                catch (Exception e)
                {
                    Add($"FAIL {name}: exception {e.GetType().Name}: {e.Message}");
                    Debug.LogException(e);
                    yield break;
                }
                if (!more) yield break;
                if (Time.realtimeSinceStartup > deadline)
                {
                    Add($"FAIL {name}: timed out after {BudgetPerTest:0} s");
                    yield break;
                }
                yield return null;
            }
        }

        private static IEnumerator Flatten(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
                else yield return null;
            }
        }

        private void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying) { Finish("aborted: Play mode ended"); return; }
            try { if (!routine.MoveNext()) Finish(null); }
            catch (Exception e)
            {
                Add($"FAIL {current}: exception {e.GetType().Name}: {e.Message}");
                Debug.LogException(e);
                Finish(null);
            }
        }

        private void Finish(string note)
        {
            EditorApplication.update -= Tick;
            if (note != null) Results.Add(note);
            running = false;
            try { Cleanup?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            current = "-";
        }

        public static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }
    }
}
