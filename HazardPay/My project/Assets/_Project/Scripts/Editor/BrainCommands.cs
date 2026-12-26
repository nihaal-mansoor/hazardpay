using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Creature brain v2 tests and debug (docs/BUILD-PLAN.md T5 part a). Play mode, after PlaytestCommands.BeginAndLand.
    /// The tests use a scripted bot target (not the player, who waits in the ship) whose stance and speed they set.
    ///   exec HazardPay.EditorTools.BrainCommands.Run all        (or Wind | Crouch | Tells | Herd | Random)
    ///   exec HazardPay.EditorTools.BrainCommands.Report
    ///   exec HazardPay.EditorTools.BrainCommands.Show [name]    (nearest brain creature to the player if no name)
    /// </summary>
    public static partial class BrainCommands
    {
        private static GameManager GM => GameManager.Instance;

        // ---------- Debug ----------

        /// <summary>Awareness, stage, current action and the top-3 scores of a creature (by name, or the nearest).</summary>
        public static string Show(string name)
        {
            if (GM == null) return "error: not in Play mode";
            Vector3 from = bot?.Transform != null ? bot.Transform.position : GM.Player.transform.position;
            IEnumerable<Brain> brains = Brain.All.Where(b => b != null && b.Creature != null && !b.Creature.IsDead);
            if (!string.IsNullOrWhiteSpace(name))
                brains = brains.Where(b => b.name.IndexOf(name.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           b.Profile.Species.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));
            Brain best = brains.OrderBy(b => (b.transform.position - from).sqrMagnitude).FirstOrDefault();
            if (best == null) return "no creature with a Brain" + (string.IsNullOrWhiteSpace(name) ? "" : " matching " + name);
            return $"{(best.transform.position - from).magnitude:0} m away\n" + best.Describe();
        }

        /// <summary>Debug: hits the nearest brain creature (by name, or any) for 1 damage, as if shot from the player's side.</summary>
        public static string Poke(string name)
        {
            if (GM == null) return "error: not in Play mode";
            Vector3 from = GM.Player.transform.position;
            Brain b = Brain.All.Where(x => x != null && x.Creature != null && !x.Creature.IsDead &&
                                           (string.IsNullOrWhiteSpace(name) || x.name.IndexOf(name.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderBy(x => (x.transform.position - from).sqrMagnitude).FirstOrDefault();
            if (b == null) return "no creature with a Brain";
            Vector3 dir = b.transform.position - from;
            dir.y = 0f;
            b.Creature.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = b.transform.position + Vector3.up * 0.3f, Direction = dir.normalized });
            return "poked\n" + b.Describe();
        }

        /// <summary>Every species profile (main sense, ranges, temperament).</summary>
        public static string Profiles()
        {
            var sb = new StringBuilder();
            foreach (BrainProfile p in SpeciesBrains.All)
                sb.AppendLine($"{p.Species}: main {p.Senses.MainSense} (see {p.Senses.Sight} {p.Senses.SightRange} m fov {p.Senses.Fov}, hear {p.Senses.Hearing} x{p.Senses.HearingRange}, " +
                              $"smell {p.Senses.Smell} {p.Senses.SmellRange} m, feel {p.Senses.Vibration} {p.Senses.VibrationRange} m), {p.Response}, gain {p.Gain} decay {p.Decay}, " +
                              $"herd {p.Herd} {p.HerdRadius} m, tell {p.TellSeconds} s");
            sb.Append(Wind.Describe());
            return sb.ToString();
        }

        // ---------- Runner ----------

        private static IEnumerator routine;
        private static string current = "-";
        private static readonly List<string> results = new List<string>();
        private static bool running;
        private static float deadline = float.MaxValue;
        private const float TestBudgetSeconds = 150f;

        public static string Run(string which)
        {
            if (GM == null) return "error: not in Play mode";
            which = string.IsNullOrWhiteSpace(which) ? "all" : which.Trim().ToLowerInvariant();
            var tests = new List<(string, Func<IEnumerator>)>();
            void Want(string n, Func<IEnumerator> t)
            {
                if (which == "all" || which == n.ToLowerInvariant()) tests.Add((n, t));
            }
            Want("Wind", WindTest);
            Want("Crouch", CrouchTest);
            Want("Tells", TellsTest);
            Want("Herd", HerdTest);
            Want("Random", RandomTest);
            // T5 part b (BrainCommands.Ecology.cs): needs, memory, food chain, scavengers and carcass thieves.
            Want("Needs", NeedsTest);
            Want("Memory", MemoryTest);
            Want("FoodChain", FoodChainTest);
            Want("Scavenge", ScavengeTest);
            Want("Scent", ScentTest);
            Want("Thief", ThiefTest);
            Want("Tug", TugTest);
            Want("Raid", RaidTest);
            if (tests.Count == 0) return "unknown test: " + which + " (Wind, Crouch, Tells, Herd, Random, Needs, Memory, FoodChain, Scavenge, Thief, Tug, Raid, all)";
            if (running) Finish("interrupted");
            results.Clear();
            routine = Flatten(Sequence(tests));
            running = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return $"started {string.Join(", ", tests.Select(t => t.Item1))} (read with BrainCommands.Report)";
        }

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(running ? $"[running: {current}]" : "[idle]");
            foreach (string r in results) sb.AppendLine(r);
            return sb.ToString().TrimEnd();
        }

        public static string Stop()
        {
            Finish("stopped");
            return Report();
        }

        private static IEnumerator Sequence(List<(string name, Func<IEnumerator> body)> tests)
        {
            foreach ((string name, Func<IEnumerator> body) in tests)
            {
                current = name;
                deadline = Time.realtimeSinceStartup + TestBudgetSeconds;
                yield return Guard(name, body());
                Cleanup();
            }
        }

        /// <summary>Runs a test; an exception or an overrun becomes a FAIL line and the next test runs.</summary>
        private static IEnumerator Guard(string name, IEnumerator body)
        {
            IEnumerator flat = Flatten(body);
            while (true)
            {
                bool more;
                try
                {
                    more = flat.MoveNext();
                }
                catch (Exception e)
                {
                    Add($"FAIL {name}: exception {e.GetType().Name}: {e.Message}");
                    Debug.LogException(e);
                    yield break;
                }
                if (!more) yield break;
                if (Time.realtimeSinceStartup > deadline)
                {
                    Add($"FAIL {name}: timed out after {TestBudgetSeconds:0} s");
                    yield break;
                }
                yield return null;
            }
        }

        private static void Tick()
        {
            if (!running) return;
            if (!EditorApplication.isPlaying || GM == null)
            {
                Finish("aborted: Play mode ended");
                return;
            }
            try
            {
                if (!routine.MoveNext()) Finish(null);
            }
            catch (Exception e)
            {
                Add($"FAIL {current}: exception {e.GetType().Name}: {e.Message}");
                Debug.LogException(e);
                Finish(null);
            }
        }

        private static void Finish(string note)
        {
            EditorApplication.update -= Tick;
            if (note != null) results.Add(note);
            running = false;
            Cleanup();
            RemoveBot();
            if (GM != null)
            {
                if (GM.Spawner != null) GM.Spawner.enabled = true;
                if (GM.Director != null) GM.Director.enabled = true;
                typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false);
            }
            Wind.ClearOverride();
            Time.timeScale = 1f;
            current = "-";
        }

        private static readonly List<Creature> made = new List<Creature>();

        private static void Cleanup()
        {
            foreach (Creature c in made)
                if (c != null) Object.Destroy(c.gameObject);
            made.Clear();
            Creature.AttackStarted -= OnAttack;
            Brain.StageChanged -= OnStage;
            ResetEcology();
            Time.timeScale = 1f;
        }

        private static void Add(string line)
        {
            results.Add(line);
            Debug.Log("[BrainTest] " + line);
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

        internal static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        private static string Pass(bool ok) => ok ? "PASS" : "FAIL";
        internal static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---------- The bot ----------

        /// <summary>A scripted contractor for the creatures to sense: stance and speed are set by the test.</summary>
        internal sealed class Bot : ICreatureTarget
        {
            public GameObject Go;
            public int Hits;
            public Transform Transform => Go != null ? Go.transform : null;
            public bool Alive => Go != null;
            public Vector3 EyePosition => Transform.position + Vector3.up * (Crouching ? 1.0f : 1.6f);
            public bool LampOn { get; set; }
            public bool Crouching { get; set; }
            public bool Sprinting { get; set; }
            public float Speed { get; set; }
            public int LootValue => 0;
            public bool HandsFull => false;
            public bool Pinned { get; set; }
            public int MashCount => 0;
            public Collider Body => null;
            public ulong ClientId => 9999;
            public float LastDamage, LastHurtAt = -1f;
            public Vector3 LastImpulse;
            public void Hurt(float damage, Vector3 impulse, float shake)
            {
                Hits++;
                LastDamage = damage;
                LastImpulse = impulse;
                LastHurtAt = Time.time;
            }
            public void Shake(float amount) { }
            public void Grabbed(bool on) { }
            public void Steal(Creature thief) { }
            public override string ToString() => "bot";
        }

        internal static Bot bot;

        internal static Bot MakeBot()
        {
            RemoveBot();
            bot = new Bot { Go = new GameObject("BrainTestBot") };
            Targets.Add(bot);
            return bot;
        }

        /// <summary>Moves the bot without turning it (tests that follow a creature around).</summary>
        internal static void NudgeBot(Vector3 p) => bot.Go.transform.position = Ground(p);

        internal static void RemoveBot()
        {
            if (bot == null) return;
            Targets.Remove(bot);
            if (bot.Go != null) Object.Destroy(bot.Go);
            bot = null;
        }

        private static Vector3 Ground(Vector3 p)
        {
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) return hit.position;
            return new Vector3(p.x, Land.Height(p.x, p.z), p.z);
        }

        internal static void PlaceBot(Vector3 p, Vector3 facing)
        {
            bot.Go.transform.position = Ground(p);
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.01f) bot.Go.transform.rotation = Quaternion.LookRotation(facing);
        }

        /// <summary>Day (or night), landed, the player parked in the ship, no spawns or hunts, a fresh bot.</summary>
        internal static IEnumerator Setup(bool night = false)
        {
            Time.timeScale = 1f;
            if (GM.State == RunState.Briefing) GM.BeginRun();
            if (GM.State == RunState.Orbit)
            {
                GM.Land();
                ShipCinematic.Skip();
                yield return Wait(1.5f);
            }
            if (GM.State != RunState.Landed) throw new Exception("can't land (state " + GM.State + ")");
            typeof(GameManager).GetProperty("GodMode").SetValue(GM, true);
            if (GM.Spawner != null) GM.Spawner.enabled = false;
            if (GM.Director != null) GM.Director.enabled = false;
            if (night && !GM.DayCycle.IsNight)
            {
                GM.DayCycle.SkipToNight();
                float until = Time.time + 3f;
                while (!GM.DayCycle.IsNight && Time.time < until) yield return null;
            }
            else if (!night && (GM.DayCycle.IsNight || GM.DayCycle.Phase != DayPhase.Day))
            {
                float mid = Content.Balance.dawnSeconds + Content.Balance.daySeconds * 0.4f;
                typeof(DayCycle).GetProperty("Elapsed").SetValue(GM.DayCycle, mid);
                yield return Wait(0.3f);
            }
            GM.Player.RespawnAt(GM.Ship.SpawnPoint);
            MakeBot();
            yield return null;
        }

        /// <summary>Flat open navmesh ground about 60-90 m from the ship, cleared of creatures.</summary>
        internal static Vector3 OpenSpot()
        {
            for (int pass = 0; pass < 2; pass++)
                for (float r = 60f; r <= 110f; r += 25f)
                    for (int a = 0; a < 24; a++)
                    {
                        Vector3 p = WorldBuilder.ShipCenter + Quaternion.Euler(0f, a * 15f + r, 0f) * Vector3.forward * r;
                        if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                        if (Regions.At(hit.position) == 0) continue;
                        if (pass == 0 && !Land.IsFlat(hit.position.x, hit.position.z, 45f)) continue;
                        return hit.position;
                    }
            throw new Exception("no open spot near the ship");
        }

        internal static void ClearAround(Vector3 p, float radius)
        {
            foreach (Creature c in Creature.Alive.ToArray())
                if (c != null && !c.IsBoss && Flat(c.transform.position - p) < radius) Object.Destroy(c.gameObject);
        }

        internal static Creature Spawn(Data.CreatureData data, Vector3 at, Vector3 facing)
        {
            Creature c = GM.Spawner.SpawnAt(data, at, false, rare: false, variant: CreatureVariant.Normal);
            if (c == null) throw new Exception("spawn failed at " + at);
            if (c.Brain == null) throw new Exception(data.displayName + " has no Brain");
            made.Add(c);
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.LookRotation(facing);
            return c;
        }

        private static Brain BrainOf(Creature c) => c != null ? c.Brain : null;

        /// <summary>
        /// Walks the bot from <paramref name="from"/> straight at a creature that holds still, until its brain leaves
        /// Unaware (detected; returns the distance) or the bot is <paramref name="stopAt"/> m away (returns 0: never).
        /// </summary>
        private static IEnumerator Approach(Creature c, Vector3 from, float speed, bool crouch, bool sprint, float stopAt, float[] result)
        {
            Brain b = BrainOf(c);
            b.HoldStill = true;
            bot.Crouching = crouch;
            bot.Sprinting = sprint;
            bot.Speed = 0f;
            Vector3 at = from;
            PlaceBot(at, c.transform.position - at);
            result[0] = 0f;
            while (c != null && !c.IsDead)
            {
                float d = Flat(c.transform.position - at);
                if (b.Awareness.Stage != AwareStage.Unaware)
                {
                    result[0] = d;
                    break;
                }
                if (d <= stopAt) break;
                Vector3 dir = c.transform.position - at;
                dir.y = 0f;
                at += dir.normalized * Mathf.Min(speed * Time.deltaTime, d - stopAt + 0.01f);
                bot.Speed = speed;
                PlaceBot(at, dir);
                yield return null;
            }
            bot.Speed = 0f;
        }

        // =====================================================================
        // Wind
        // =====================================================================

        /// <summary>A Rustback (nose first): a crouched approach from downwind gets 8+ m closer than one from upwind.</summary>
        private static IEnumerator WindTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            PlaceBot(spot + Vector3.right * 70f, Vector3.left);
            Wind.Override(25f, 0.7f, true);
            Vector3 w = Wind.Dir;
            Time.timeScale = 2f;
            var down = new List<float>();
            var up = new List<float>();
            for (int trial = 0; trial < 4; trial++)
            {
                bool fromDownwind = trial % 2 == 0;
                // The bot comes from behind it either way (so sight doesn't count): only the nose differs.
                Vector3 start = spot + (fromDownwind ? w : -w) * 42f;
                PlaceBot(start + Vector3.right * 60f, Vector3.left); // out of range while it settles
                Creature c = Spawn(Content.Rustback, spot, fromDownwind ? -w : w);
                yield return Wait(1f);
                c.transform.rotation = Quaternion.LookRotation(fromDownwind ? -w : w);
                BrainOf(c).HoldStill = true;
                yield return Wait(0.5f);
                if (BrainOf(c).Awareness.Stage != AwareStage.Unaware) throw new Exception("the Rustback was already alert before the approach");
                var r = new float[1];
                yield return Approach(c, start, 1.5f, true, false, 1.5f, r);
                (fromDownwind ? down : up).Add(r[0]);
                made.Remove(c);
                Object.Destroy(c.gameObject);
                yield return null;
            }
            Time.timeScale = 1f;
            float avgDown = down.Average(), avgUp = up.Average();
            bool ok = avgUp - avgDown >= 8f && up.All(u => u > 0f);
            Add($"{Pass(ok)} Wind: Rustback noticed a crouched contractor from upwind at {string.Join(", ", up.Select(x => x.ToString("0.0")))} m, " +
                $"from downwind at {string.Join(", ", down.Select(x => x > 0f ? x.ToString("0.0") : "never"))} m (0 = never, stopped at 1.5 m); " +
                $"downwind gets {avgUp - avgDown:0.0} m closer (need 8). {Wind.Describe()}");
        }

        // =====================================================================
        // Crouch
        // =====================================================================

        /// <summary>A Scuttler (ears first): crouch-walking gets closer than sprinting, from the front and from behind.</summary>
        private static IEnumerator CrouchTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            Wind.Override(90f, 0.6f, true); // blows toward +x
            Vector3 w = Wind.Dir;
            Vector3 approachAxis = Vector3.Cross(Vector3.up, w).normalized; // across the wind: the nose plays no part
            Time.timeScale = 2f;
            var lines = new List<string>();
            float crouchSum = 0f, sprintSum = 0f;
            bool eachCloser = true;
            foreach (bool front in new[] { true, false })
            {
                var dist = new float[2];
                for (int k = 0; k < 2; k++)
                {
                    bool crouch = k == 0;
                    Vector3 start = spot + approachAxis * 40f;
                    Vector3 facing = front ? approachAxis : -approachAxis;
                    PlaceBot(spot - approachAxis * 80f, approachAxis);
                    Creature c = Spawn(Content.Scuttler, spot, facing);
                    yield return Wait(1f);
                    c.transform.rotation = Quaternion.LookRotation(facing);
                    BrainOf(c).HoldStill = true;
                    yield return Wait(0.5f);
                    var r = new float[1];
                    yield return Approach(c, start, crouch ? 1.5f : 6.5f, crouch, !crouch, 1.5f, r);
                    dist[k] = r[0];
                    made.Remove(c);
                    Object.Destroy(c.gameObject);
                    yield return null;
                }
                crouchSum += dist[0];
                sprintSum += dist[1];
                if (dist[0] >= dist[1]) eachCloser = false;
                lines.Add($"{(front ? "front" : "behind")}: crouch {(dist[0] > 0f ? dist[0].ToString("0.0") + " m" : "never")}, sprint {(dist[1] > 0f ? dist[1].ToString("0.0") + " m" : "never")}");
            }
            Time.timeScale = 1f;
            bool ok = eachCloser && sprintSum / 2f - crouchSum / 2f >= 2f;
            Add($"{Pass(ok)} Crouch: Scuttler noticed the bot at ({string.Join("; ", lines)}); crouching gets {(sprintSum - crouchSum) / 2f:0.0} m closer on average");
        }

        // =====================================================================
        // Tells (the fairness rule)
        // =====================================================================

        private static Creature watched;
        private static float watchedTell, firstSuspicious;
        private static readonly List<string> attackLog = new List<string>();
        private static int attacks, violations, exemptAttacks;

        private static void OnStage(Brain b, AwareStage from, AwareStage to)
        {
            if (watched == null || b == null || b.Creature != watched) return;
            if (from == AwareStage.Unaware && firstSuspicious < 0f) firstSuspicious = Time.time;
        }

        private static void OnAttack(Creature c)
        {
            if (c == null || c != watched || c.Brain == null) return;
            Awareness a = c.Brain.Awareness;
            float suspicious = firstSuspicious >= 0f ? Time.time - firstSuspicious : 0f;
            bool fair = a.Exempt || (watchedTell >= Awareness.MinTell && suspicious >= Awareness.MinTell);
            attacks++;
            if (a.Exempt) exemptAttacks++;
            if (!fair) violations++;
            attackLog.Add($"{Time.time:0.0} {c.name} {c.StateName}: suspicious {suspicious:0.0} s, visible tell {watchedTell:0.0} s, exempt {a.Exempt}{(fair ? "" : " UNFAIR")}");
            watched = null; // one attack per provocation
        }

        /// <summary>20 provocations (walk-ins, packmate alarms, hunts, shots): every attack had 1.0 s of tell unless shot.</summary>
        private static IEnumerator TellsTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            attackLog.Clear();
            attacks = violations = exemptAttacks = 0;
            Brain.StageChanged -= OnStage;
            Brain.StageChanged += OnStage;
            Creature.AttackStarted -= OnAttack;
            Creature.AttackStarted += OnAttack;
            Time.timeScale = 2f;
            string[] kinds = { "walk-in (Rustback)", "provoked by a packmate (Scuttler)", "shot (Rustback)", "director hunt (Scuttler)" };
            var perKind = new int[4];
            for (int i = 0; i < 20; i++)
            {
                int kind = i % 4;
                bool rust = kind == 0 || kind == 2;
                Vector3 facing = Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward;
                PlaceBot(spot + facing * (kind == 0 ? 16f : 9f), -facing);
                bot.Crouching = bot.Sprinting = false;
                bot.Speed = 0f;
                Creature c = Spawn(rust ? Content.Rustback : Content.Scuttler, spot, facing);
                watched = c;
                watchedTell = 0f;
                firstSuspicious = -1f;
                yield return null;
                switch (kind)
                {
                    case 0:
                        break; // the bot walks into its personal space below
                    case 1:
                        c.Provoke(bot.Transform.position, bot);
                        break;
                    case 2:
                        c.TakeHit(new HitInfo { Damage = 3f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up, Direction = -facing });
                        break;
                    case 3:
                        c.BeginHunt(bot);
                        break;
                }
                float start = Time.time;
                Vector3 botAt = bot.Transform.position;
                while (watched != null && c != null && !c.IsDead && Time.time - start < 14f)
                {
                    if (c.StateName == "Watch") watchedTell += Time.deltaTime;
                    if (kind == 0 && Flat(c.transform.position - botAt) > 4f)
                    {
                        // Walk in at 2 m/s and stand 4 m from it (deep inside its 8 m personal space).
                        Vector3 d = c.transform.position - botAt;
                        d.y = 0f;
                        botAt += d.normalized * 2f * Time.deltaTime;
                        bot.Speed = 2f;
                        PlaceBot(botAt, d);
                    }
                    else bot.Speed = 0f;
                    yield return null;
                }
                if (watched == null) perKind[kind]++;
                watched = null;
                made.Remove(c);
                if (c != null) Object.Destroy(c.gameObject);
                yield return null;
            }
            Time.timeScale = 1f;
            Brain.StageChanged -= OnStage;
            Creature.AttackStarted -= OnAttack;
            bool ok = violations == 0 && attacks >= 15;
            Add($"{Pass(ok)} Tells: 20 provocations, {attacks} attacks ({exemptAttacks} after being shot), unfair attacks {violations}; " +
                $"attacks per kind: {string.Join(", ", kinds.Select((k, n) => $"{k} {perKind[n]}/5"))}");
            foreach (string line in attackLog.Take(6)) Add("    " + line);
        }

        // =====================================================================
        // Herd
        // =====================================================================

        /// <summary>Shooting one Scuttler of a herd by day sends the others within 30 m running within 1.5 s; one at 42 m stays.</summary>
        private static IEnumerator HerdTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 100f);
            Wind.Override(0f, 0.6f, true);
            PlaceBot(spot + Vector3.left * 18f, Vector3.right);
            bot.Speed = 0f;
            Vector3[] offsets =
            {
                Vector3.zero, new Vector3(6f, 0f, 2f), new Vector3(-5f, 0f, 4f), new Vector3(3f, 0f, -7f),
                new Vector3(-8f, 0f, -6f), new Vector3(24f, 0f, 3f), new Vector3(42f, 0f, 0f)
            };
            var herd = new List<Creature>();
            foreach (Vector3 o in offsets)
                herd.Add(Spawn(Content.Scuttler, spot + o, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward));
            // Park the bot far away while they settle, so nothing is alarmed yet.
            PlaceBot(spot + Vector3.left * 80f, Vector3.right);
            yield return Wait(1.5f);
            PlaceBot(spot + Vector3.left * 18f, Vector3.right);
            Creature shot = herd[0];
            float t0 = Time.time;
            shot.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = shot.transform.position + Vector3.up * 0.3f, Direction = Vector3.right });
            var fledAt = new float[herd.Count];
            for (int i = 0; i < fledAt.Length; i++) fledAt[i] = -1f;
            var headings = new List<float>();
            while (Time.time - t0 < 3f)
            {
                for (int i = 1; i < herd.Count; i++)
                    if (fledAt[i] < 0f && herd[i] != null && herd[i].Disposition == Disposition.Fleeing)
                    {
                        fledAt[i] = Time.time - t0;
                        Vector3 h = herd[i].Brain.FleeHeading;
                        Vector3 away = herd[i].transform.position - bot.Transform.position;
                        headings.Add(Vector3.Angle(h, new Vector3(away.x, 0f, away.z)));
                    }
                yield return null;
            }
            int near = 0, nearFled = 0;
            float worst = 0f;
            var parts = new List<string>();
            for (int i = 1; i < herd.Count; i++)
            {
                float d = Flat(offsets[i]);
                bool inRange = d <= 30f;
                if (inRange)
                {
                    near++;
                    if (fledAt[i] >= 0f && fledAt[i] <= 1.5f) nearFled++;
                    worst = Mathf.Max(worst, fledAt[i] < 0f ? 99f : fledAt[i]);
                }
                parts.Add($"{d:0} m: {(fledAt[i] >= 0f ? fledAt[i].ToString("0.00") + " s" : "stayed")}");
            }
            bool farStayed = fledAt[herd.Count - 1] < 0f;
            bool ok = nearFled == near && farStayed;
            Add($"{Pass(ok)} Herd: shot one Scuttler; {nearFled}/{near} herd members within 30 m fled within 1.5 s (slowest {worst:0.00} s), " +
                $"the one at 42 m {(farStayed ? "stayed" : "fled")}; [{string.Join(", ", parts)}]; flee headings {(headings.Count > 0 ? headings.Average() : 0f):0} deg off straight-away (avg), shot one: {shot.Disposition}");
        }

        // =====================================================================
        // Random
        // =====================================================================

        /// <summary>10 runs of the same scenario (a Scuttler idles, then is shot) never trace identical paths.</summary>
        private static IEnumerator RandomTest()
        {
            yield return Setup();
            Vector3 spot = OpenSpot();
            ClearAround(spot, 90f);
            Wind.Override(45f, 0.6f, true);
            Time.timeScale = 3f;
            var paths = new List<List<Vector3>>();
            for (int run = 0; run < 10; run++)
            {
                PlaceBot(spot + Vector3.back * 16f, Vector3.forward);
                Creature c = Spawn(Content.Scuttler, spot, Vector3.forward);
                c.transform.position = Ground(spot);
                var path = new List<Vector3>();
                float start = Time.time, next = start;
                bool hit = false;
                while (Time.time - start < 7f && c != null)
                {
                    if (!hit && Time.time - start >= 2.5f)
                    {
                        hit = true;
                        c.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
                    }
                    if (Time.time >= next)
                    {
                        next += 0.5f;
                        path.Add(c.transform.position);
                    }
                    yield return null;
                }
                paths.Add(path);
                made.Remove(c);
                if (c != null) Object.Destroy(c.gameObject);
                yield return null;
            }
            Time.timeScale = 1f;
            int identicalPairs = 0;
            float minDev = float.MaxValue;
            for (int i = 0; i < paths.Count; i++)
                for (int j = i + 1; j < paths.Count; j++)
                {
                    int n = Mathf.Min(paths[i].Count, paths[j].Count);
                    float dev = 0f;
                    for (int k = 0; k < n; k++) dev = Mathf.Max(dev, Flat(paths[i][k] - paths[j][k]));
                    minDev = Mathf.Min(minDev, dev);
                    if (dev < 0.25f) identicalPairs++;
                }
            float endSpread = paths.Select(p => p.Count > 0 ? Flat(p[p.Count - 1] - spot) : 0f).DefaultIfEmpty(0f).Max();
            bool ok = identicalPairs == 0 && paths.Count == 10;
            Add($"{Pass(ok)} Random: 10 runs, identical path pairs {identicalPairs}/45, the two most alike still differ by {minDev:0.0} m, farthest end point {endSpread:0} m from the start");
        }
    }
}
