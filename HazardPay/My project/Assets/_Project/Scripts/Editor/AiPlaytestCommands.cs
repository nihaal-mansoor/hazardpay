using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Acceptance tests for the creature AI (docs/DESIGN-V2.md 2.6 and section 4), driven through the ClaudeBridge in
    /// Play mode. Each test runs over many frames: start it with exec (it returns at once), then read the result with
    /// <see cref="Report"/>. Every finished test also logs one "[AiTest] PASS/FAIL ..." line to the Console.
    /// The bot is the local player, moved by teleporting along a path each frame (god mode on, lamp on).
    ///   exec HazardPay.EditorTools.AiPlaytestCommands.RunAll
    ///   exec HazardPay.EditorTools.AiPlaytestCommands.Report
    /// </summary>
    public static class AiPlaytestCommands
    {
        private static GameManager GM => GameManager.Instance;

        private static IEnumerator routine;
        private static string current = "-";
        private static readonly List<string> results = new List<string>();
        private static bool running;

        // ---------- Commands ----------

        public static string NightWalkTest() => Start("NightWalkTest", Timed("NightWalkTest", NightWalk()));
        public static string NightIdleTest() => Start("NightIdleTest", Timed("NightIdleTest", NightIdle()));
        public static string SwarmTest() => Start("SwarmTest", Timed("SwarmTest", Swarm()));
        public static string LeashTest() => Start("LeashTest", Timed("LeashTest", Leash()));
        public static string DayFleeTest() => Start("DayFleeTest", Timed("DayFleeTest", DayFlee()));
        public static string BossBurrowTest() => Start("BossBurrowTest", Timed("BossBurrowTest", BossBurrow()));

        /// <summary>Every test in turn (day tests first). Takes about 3-4 minutes.</summary>
        public static string RunAll() => Start("RunAll", All());

        public static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(running ? $"[running: {current}]" : "[idle]");
            foreach (string r in results) sb.AppendLine(r);
            return sb.ToString().TrimEnd();
        }

        public static string StopTest()
        {
            Finish("stopped");
            return Report();
        }

        /// <summary>A snapshot of every creature's temperament (for eyeballing).</summary>
        public static string Dispositions()
        {
            if (GM == null) return "error: not in Play mode";
            Vector3 p = GM.Player.transform.position;
            var sb = new StringBuilder();
            sb.AppendLine($"tokens on player: {AttackTokens.Count(GM.Player)}/{AttackTokens.Budget}  director: {GM.Director.State} last={GM.Director.LastEvent} hunts={GM.Director.HuntLog.Count} next={GM.Director.NextHuntAt - Time.time:0}s");
            foreach (Creature c in Creature.Alive.Where(c => c != null && !c.IsDead).OrderBy(c => Vector3.Distance(c.transform.position, p)))
                sb.AppendLine($"{c.name,-24} {Vector3.Distance(c.transform.position, p),5:0} m  {c.Disposition,-8} {c.StateName,-12} aw={c.Awareness:0.00} token={c.HoldsToken} hunter={c.IsHunter} resident={c.IsResident}");
            return sb.ToString();
        }

        /// <summary>Debug: what the nearest creature senses of the player.</summary>
        public static string Probe()
        {
            if (GM == null) return "error: not in Play mode";
            Vector3 p = GM.Player.transform.position;
            Creature c = Creature.Alive.Where(x => x != null && !x.IsDead).OrderBy(x => Vector3.Distance(x.transform.position, p)).FirstOrDefault();
            if (c == null) return "no creatures";
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            object target = typeof(Creature).GetField("player", flags).GetValue(c);
            Vector3 to = GM.Player.transform.position - c.transform.position;
            Vector3 eye = c.transform.position + Vector3.up * Mathf.Max(0.5f, c.Data.bodySize.y * 0.8f);
            Vector3 dir = GM.Player.EyePosition - eye;
            bool hit = Physics.Raycast(eye, dir.normalized, out RaycastHit h, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return $"{c.name} d={Flat(to):0.0} angle={Vector3.Angle(c.transform.forward, to):0} target={(target == null ? "null" : ReferenceEquals(target, GM.Player) ? "player" : target.ToString())} " +
                   $"aware={typeof(Creature).GetField("aware", flags).GetValue(c)} aw={c.Awareness:0.00} state={c.StateName} ray={(hit ? h.collider.name + " @" + h.distance.ToString("0.0") : "clear")} " +
                   $"inShip={GM.Ship.Contains(p)} alive={GM.Player.Alive} sightMul={Conditions.SightMultiplier} crouch={GM.Player.Crouching} night={GM.DayCycle.IsNight} hour={GM.DayCycle.Hour:0.00} enabled={c.enabled}";
        }

        // ---------- Runner ----------

        private static string Start(string name, IEnumerator body)
        {
            if (GM == null) return "error: not in Play mode";
            if (running) Finish("interrupted by " + name);
            results.Clear();
            routine = Flatten(body);
            running = true;
            current = name;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            return name + " started (read the result with AiPlaytestCommands.Report)";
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
            // Setup() turned god mode on; leave the game as found so later suites (Mechanics' damage tests) aren't skewed.
            if (GM != null) typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false);
            timedFrame = null;
            deadline = float.MaxValue;
            Time.timeScale = 1f;
            Creature.AttackStarted -= OnAttack;
            Creature.Created -= OnCreated;
        }

        private static void Add(string line)
        {
            results.Add(line);
            Debug.Log("[AiTest] " + line);
        }

        private static IEnumerator All()
        {
            yield return Timed("DayFleeTest", DayFlee());
            yield return Timed("LeashTest", Leash());
            yield return Timed("SwarmTest", Swarm());
            yield return Timed("NightWalkTest", NightWalk());
            yield return Timed("NightIdleTest", NightIdle());
            yield return Timed("BossBurrowTest", BossBurrow());
        }

        private const float TestBudgetSeconds = 150f; // real seconds per test
        private static float deadline = float.MaxValue;
        private static IEnumerator timedFrame;
        private static bool timedOut;

        /// <summary>Wraps a test with a hard real-time budget: on overrun it logs FAIL, cleans up and moves on.</summary>
        private static IEnumerator Timed(string name, IEnumerator body) => new TimedRun(name, body);

        private sealed class TimedRun : IEnumerator
        {
            private readonly string name;
            private readonly IEnumerator body;
            private bool started;

            public TimedRun(string name, IEnumerator body)
            {
                this.name = name;
                this.body = body;
            }

            public object Current { get; private set; }
            public void Reset() { }

            public bool MoveNext()
            {
                if (!started)
                {
                    started = true;
                    timedFrame = this;
                    timedOut = false;
                    deadline = Time.realtimeSinceStartup + TestBudgetSeconds;
                }
                if (timedOut)
                {
                    Add($"FAIL {name}: timed out after {TestBudgetSeconds:0} s (bot at {GM.Player.transform.position}, state {GM.State})");
                    Unlisten();
                    Time.timeScale = 1f;
                    End();
                    return false;
                }
                if (!body.MoveNext())
                {
                    End();
                    return false;
                }
                Current = body.Current;
                return true;
            }

            private static void End()
            {
                timedFrame = null;
                deadline = float.MaxValue;
            }
        }

        /// <summary>Runs nested enumerators (yield return SubTest()) to completion, one frame per plain yield.</summary>
        private static IEnumerator Flatten(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                if (timedFrame != null && Time.realtimeSinceStartup > deadline && stack.Contains(timedFrame))
                {
                    // A test overran its budget (stuck bot, unreachable goal): drop whatever it was waiting on and let
                    // Timed report FAIL instead of hanging.
                    while (stack.Peek() != timedFrame) stack.Pop();
                    timedOut = true;
                    deadline = float.MaxValue;
                }
                IEnumerator top = stack.Peek();
                if (!top.MoveNext()) stack.Pop();
                else if (top.Current is IEnumerator inner) stack.Push(inner);
                else yield return null;
            }
        }

        // ---------- Events ----------

        private static readonly List<Creature> attackers = new List<Creature>();
        // Classified at the moment of the attack (a hunter that is destroyed later would otherwise read as a null "resident").
        private static int hunterAttackCount, siteResidentAttacks, roamerAttacks;
        private static readonly List<(Creature c, float distance)> spawns = new List<(Creature, float)>();

        private static void OnAttack(Creature c)
        {
            if (c != null && ReferenceEquals(c.Target, GM.Player)) { attackers.Add(c); if (c.IsHunter) hunterAttackCount++; else if (Sites.At(c.transform.position) != null) siteResidentAttacks++; else roamerAttacks++; Debug.Log($"[AiTest] attack by {c.name} resident={c.IsResident} hunter={c.IsHunter} dist={Flat(c.transform.position - GM.Player.transform.position):0.0} newlySpawned={spawns.Exists(s => s.c == c)} pos={c.transform.position} state={c.StateName} disp={c.Disposition}"); }
        }

        private static void OnCreated(Creature c)
        {
            if (c == null || c.IsBoss || GM == null || GM.Player == null) return;
            spawns.Add((c, Flat(c.transform.position - GM.Player.transform.position)));
        }

        private static void Listen()
        {
            attackers.Clear();
            hunterAttackCount = siteResidentAttacks = roamerAttacks = 0;
            spawns.Clear();
            Creature.AttackStarted -= OnAttack;
            Creature.Created -= OnCreated;
            Creature.AttackStarted += OnAttack;
            Creature.Created += OnCreated;
        }

        private static void Unlisten()
        {
            Creature.AttackStarted -= OnAttack;
            Creature.Created -= OnCreated;
        }

        // ---------- Helpers ----------

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        /// <summary>Lands if needed, god mode on, a lit flashlight, and the time of day wanted.</summary>
        private static IEnumerator Setup(bool night)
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
            var inv = GM.Player.Inventory;
            if (!GM.Player.Flashlight.Available) inv.TryAddHotbarItem(Content.Flashlight, 1);
            GM.Player.Flashlight.SetOn(true);

            if (night && !GM.DayCycle.IsNight)
            {
                GM.DayCycle.SkipToNight();
                float until = Time.time + 3f;
                while (!GM.DayCycle.IsNight && Time.time < until) yield return null;
                yield return Wait(1f);
            }
            else if (!night && GM.DayCycle.IsNight)
            {
                Balance b = new Balance();
                SetElapsed(b.Dawn + b.Day * 0.4f); // back to the middle of the day (the clock only; residents stay)
                yield return Wait(0.5f);
            }
        }

        private struct Balance
        {
            public float Dawn => Content.Balance.dawnSeconds;
            public float Day => Content.Balance.daySeconds;
            public float Dusk => Content.Balance.duskSeconds;
            public float Night => Content.Balance.nightSeconds;
        }

        private static void SetElapsed(float seconds) => typeof(DayCycle).GetProperty("Elapsed").SetValue(GM.DayCycle, seconds);

        /// <summary>Sets the night clock: 20 = 20:00 ... 28 = 04:00.</summary>
        private static void SetHour(float hour)
        {
            var b = new Balance();
            SetElapsed(b.Dawn + b.Day + b.Dusk + Mathf.Clamp01((hour - 20f) / 8f) * b.Night);
        }

        private static void Teleport(Vector3 p, Vector3 facing)
        {
            if (NavMesh.SamplePosition(p, out NavMeshHit hit, 6f, NavMesh.AllAreas)) p = hit.position;
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            facing.y = 0f;
            GM.Player.transform.position = p + Vector3.up * 0.1f;
            if (facing.sqrMagnitude > 0.01f) GM.Player.transform.rotation = Quaternion.LookRotation(facing);
            cc.enabled = true;
            GM.Player.Movement.ResetVelocity();
        }

        /// <summary>Walks the bot along a path at a speed (one step per frame). Yields until it arrives.</summary>
        private static IEnumerator Walk(IList<Vector3> waypoints, float speed, Action perFrame = null)
        {
            Vector3 at = GM.Player.transform.position;
            // The land has hills: a straight line can cross unwalkable slopes, so every leg follows the navmesh corners.
            var path = new List<Vector3>();
            Vector3 from = at;
            foreach (Vector3 w in waypoints)
            {
                if (NavMesh.SamplePosition(w, out NavMeshHit end, 10f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(from, end.position, NavMesh.AllAreas, navPath) && navPath.corners.Length > 1)
                {
                    path.AddRange(navPath.corners.Skip(1));
                    from = end.position;
                }
                else path.Add(w);
            }
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 goal = path[i];
                float lastProgress = Time.time, best = Flat(goal - at);
                while (Flat(goal - at) > 0.3f)
                {
                    float left = Flat(goal - at);
                    if (left < best - 0.05f) { best = left; lastProgress = Time.time; }
                    if (Time.time - lastProgress > 3f) throw new Exception($"bot stuck at {at} on the way to {goal} (blocked terrain or off the navmesh)");
                    Vector3 d = goal - at;
                    d.y = 0f;
                    float step = speed * Time.deltaTime;
                    at += d.normalized * Mathf.Min(step, d.magnitude);
                    Teleport(at, d);
                    at = GM.Player.transform.position;
                    perFrame?.Invoke();
                    yield return null;
                }
            }
        }

        private static readonly NavMeshPath navPath = new NavMeshPath();

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private static void ClearCreatures(Vector3 around, float radius)
        {
            foreach (Creature c in Creature.Alive.ToArray())
                if (c != null && !c.IsBoss && Flat(c.transform.position - around) < radius) Object.Destroy(c.gameObject);
        }

        /// <summary>Open ground about <paramref name="fromShip"/> m from the ship, outside every site (at least 8 m from its edge).</summary>
        private static Vector3 OpenSpot(float fromShip)
        {
            // The tests walk the bot in straight lines, so the spot (and a corridor round it) must be flat y = 0 ground
            // (the land has hills now); the second pass accepts any navmesh spot if no flat one exists at this distance.
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < 72; a++)
                {
                    float bearing = a * 25f;
                    Vector3 p = WorldBuilder.ShipCenter + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * fromShip;
                    if (Mathf.Abs(p.x) > WorldBuilder.MapHalfSize - 10f || Mathf.Abs(p.z) > WorldBuilder.MapHalfSize - 10f) continue;
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                    bool nearSite = Sites.All.Any(s => !s.Hidden && Flat(s.Centre - hit.position) < s.Radius + 8f);
                    if (nearSite) continue;
                    if (pass == 0 && !FlatCorridor(hit.position)) continue;
                    return hit.position;
                }
            throw new Exception("no open spot " + fromShip + " m from the ship");
        }

        /// <summary>Flat ground within 25 m of the spot in every direction (the Leash test runs 70 m, so also check the ray outward).</summary>
        private static bool FlatCorridor(Vector3 p)
        {
            if (!Land.IsFlat(p.x, p.z, 25f)) return false;
            Vector3 away = p - WorldBuilder.ShipCenter;
            away.y = 0f;
            away.Normalize();
            for (float d = 0f; d <= 75f; d += 5f)
            {
                Vector3 q = p + away * d;
                if (Land.Height(q.x, q.z) > 0.004f || !NavMesh.SamplePosition(q, out _, 2f, NavMesh.AllAreas)) return false;
            }
            return true;
        }

        private static string Pass(bool ok) => ok ? "PASS" : "FAIL";

        // =====================================================================
        // Tests
        // =====================================================================

        /// <summary>Day check: a lone Scuttler that sees you by day runs away instead of attacking.</summary>
        private static IEnumerator DayFlee()
        {
            current = "DayFleeTest";
            yield return Setup(false);
            Vector3 spot = OpenSpot(55f);
            Teleport(spot, Vector3.forward);
            ClearCreatures(spot, 60f);
            yield return Wait(0.3f);
            Listen();
            Vector3 at = spot + GM.Player.transform.forward * 12f;
            Creature c = GM.Spawner.SpawnAt(Content.Scuttler, at, false, rare: false, variant: CreatureVariant.Normal);
            if (c == null) throw new Exception("spawn failed");
            // A wandering Scuttler faces a random way and only sees inside its 120 degree cone: a player walking up from
            // behind is unseen until 3 m (by design), so approach it from the front, as the test intends.
            Vector3 front = c.transform.forward;
            front.y = 0f;
            Teleport(c.transform.position + front.normalized * 12f, -front);
            // Walk up to it (3 m/s), as a player would; stop 4 m short.
            bool fled = false;
            float start = Time.time, closest = 99f;
            float approach = 12f;
            while (Time.time - start < 10f && c != null && !fled)
            {
                if (c.Disposition == Disposition.Fleeing) fled = true;
                Vector3 me = GM.Player.transform.position;
                Vector3 to = c.transform.position - me;
                to.y = 0f;
                closest = Mathf.Min(closest, to.magnitude);
                // Keep walking up from the creature's front (it wanders and turns, and only sees inside its view cone).
                approach = Mathf.Max(4f, approach - 3f * Time.deltaTime);
                Vector3 fwd = c.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.01f) Teleport(c.transform.position + fwd.normalized * approach, -fwd);
                yield return null;
            }
            int bites = attackers.Count(a => a == c);
            Unlisten();
            Add($"{Pass(fled && bites == 0)} DayFleeTest: lone day Scuttler fled={fled} after {Time.time - start:0.0} s (closest {closest:0.0} m), attacks={bites}");
            if (c != null) Object.Destroy(c.gameObject);
        }

        /// <summary>Aggro a Rustback and run 40 m: it turns back within 3 s.</summary>
        private static IEnumerator Leash()
        {
            current = "LeashTest";
            yield return Setup(false);
            Vector3 spot = OpenSpot(60f);
            Vector3 away = spot - WorldBuilder.ShipCenter;
            away.y = 0f;
            away.Normalize();
            Teleport(spot, -away);
            ClearCreatures(spot, 80f);
            yield return Wait(0.3f);

            // Its "heap": a home of 10 m right in front of you.
            Vector3 heap = spot - away * 10f;
            Creature c = GM.Spawner.SpawnAt(Content.Rustback, heap, false, rare: false, variant: CreatureVariant.Normal);
            if (c == null) throw new Exception("spawn failed");
            c.SetHome(c.transform.position, 10f);
            heap = c.transform.position;
            yield return Wait(0.5f);
            c.TakeHit(new HitInfo { Damage = 5f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up, Direction = away * -1f });
            yield return Wait(0.6f);
            string startState = c.Disposition + "/" + c.StateName;

            // Run straight away (towards the ship side), 6.5 m/s, 70 m.
            Vector3 from = GM.Player.transform.position;
            float t40 = -1f, gaveUp = -1f, start = Time.time;
            float giveUpDistance = 0f, homeAtGiveUp = 0f;
            Vector3 runGoal = from + away * 70f;
            // Hills: take the bearing (nearest the straight-away one) whose navmesh route to ~70 m out exists and isn't a huge detour.
            foreach (float turn in new[] { 0f, 20f, -20f, 40f, -40f, 60f, -60f, 90f, -90f })
            {
                Vector3 g = from + Quaternion.Euler(0f, turn, 0f) * away * 70f;
                if (!NavMesh.SamplePosition(g, out NavMeshHit gh, 6f, NavMesh.AllAreas) || Flat(gh.position - from) < 60f) continue;
                if (NavMesh.CalculatePath(from, gh.position, NavMesh.AllAreas, navPath) && navPath.status == NavMeshPathStatus.PathComplete)
                {
                    float len = 0f;
                    for (int k = 1; k < navPath.corners.Length; k++) len += Vector3.Distance(navPath.corners[k - 1], navPath.corners[k]);
                    if (len < 110f) { runGoal = gh.position; break; }
                }
            }
            var path = new List<Vector3> { runGoal };
            IEnumerator run = Walk(path, 6.5f, () =>
            {
                if (t40 < 0f && Flat(GM.Player.transform.position - from) >= 40f) t40 = Time.time;
                if (c != null && gaveUp < 0f && c.GaveUpAt >= start)
                {
                    gaveUp = c.GaveUpAt;
                    giveUpDistance = Flat(GM.Player.transform.position - from);
                    homeAtGiveUp = Flat(c.transform.position - heap);
                }
            });
            while (run.MoveNext()) yield return null;
            // Is it walking home afterwards?
            float homeThen = c != null ? Flat(c.transform.position - heap) : -1f;
            yield return Wait(3f);
            float homeLater = c != null ? Flat(c.transform.position - heap) : -1f;
            string after = c != null ? c.Disposition + "/" + c.StateName : "gone";

            bool ok = gaveUp > 0f && t40 > 0f && gaveUp - t40 <= 3f && c != null && c.Disposition != Disposition.Hostile;
            Add($"{Pass(ok)} LeashTest: Rustback started {startState}; gave up {(gaveUp > 0f ? $"after you ran {giveUpDistance:0} m ({gaveUp - t40:+0.0;-0.0} s vs the 40 m mark)" : "never")}, " +
                $"it was {homeAtGiveUp:0} m from its heap; 3 s later {after}, heap distance {homeThen:0} -> {homeLater:0} m");
            if (c != null) Object.Destroy(c.gameObject);
        }

        /// <summary>8 hostile Scuttlers on the player at night: never more than 3 attacking at once, the rest stalk.</summary>
        private static IEnumerator Swarm()
        {
            current = "SwarmTest";
            yield return Setup(true);
            Vector3 spot = OpenSpot(55f);
            Teleport(spot, Vector3.forward);
            ClearCreatures(spot, 70f);
            yield return Wait(0.3f);
            Listen();
            var made = new List<Creature>();
            for (int i = 0; i < 8; i++)
            {
                Creature c = GM.Spawner.SpawnNear(spot, Content.Scuttler, false, true, 7f, 13f);
                if (c != null) made.Add(c);
            }
            int maxTokens = 0, maxStriking = 0, maxStalking = 0, samples = 0;
            float start = Time.time;
            while (Time.time - start < 25f)
            {
                // The bot turns slowly on the spot.
                GM.Player.transform.Rotate(0f, 20f * Time.deltaTime, 0f);
                int tokens = AttackTokens.Count(GM.Player);
                var mine = made.Where(c => c != null && !c.IsDead).ToList();
                int striking = mine.Count(c => c.StateName.StartsWith("Tell") || c.StateName.StartsWith("Attack"));
                int stalking = mine.Count(c => c.StateName == "Circle");
                maxTokens = Mathf.Max(maxTokens, tokens);
                maxStriking = Mathf.Max(maxStriking, striking);
                maxStalking = Mathf.Max(maxStalking, stalking);
                samples++;
                yield return null;
            }
            int attacks = attackers.Count;
            Unlisten();
            bool ok = made.Count == 8 && maxTokens <= 3 && maxStriking <= 3 && maxStalking > 0 && attacks > 0;
            Add($"{Pass(ok)} SwarmTest: {made.Count} spawned; max tokens held {maxTokens}/3, max striking at once {maxStriking}, max stalking {maxStalking}, attacks started {attacks} ({samples} frames)");
            foreach (Creature c in made) if (c != null) Object.Destroy(c.gameObject);
        }

        /// <summary>Walk the main road at night, lamp on, ship to crater and back: no site resident attacks, at most 1 hunt.</summary>
        private static IEnumerator NightWalk()
        {
            current = "NightWalkTest";
            yield return Setup(true);
            yield return Wait(2f); // the night residents settle in
            var path = new List<Vector3>
            {
                new Vector3(0f, 0f, -36f), new Vector3(4f, 0f, -24f), new Vector3(4f, 0f, 45f),
                new Vector3(4f, 0f, -24f), new Vector3(0f, 0f, -36f)
            };
            string entered = "";
            for (float z = -24f; z <= 45f; z += 2f)
            {
                SiteInfo s = Sites.At(new Vector3(4f, 0f, z));
                if (s != null && !entered.Contains(s.Name)) entered += s.Name + " ";
            }
            Teleport(path[0], Vector3.forward);
            Listen();
            int huntsBefore = GM.Director.HuntLog.Count;
            int maxHostileResidents = 0;
            float start = Time.time;
            IEnumerator walk = Walk(path, 4.5f, () =>
            {
                int n = Creature.Alive.Count(c => c != null && !c.IsDead && c.IsResident && !c.IsHunter && c.Disposition == Disposition.Hostile);
                maxHostileResidents = Mathf.Max(maxHostileResidents, n);
            });
            while (walk.MoveNext()) yield return null;
            float took = Time.time - start;
            var residentAttacks = attackers.Where(c => c != null && !c.IsHunter).ToList();
            int unknown = attackers.Count(c => c == null);
            var hunts = GM.Director.HuntLog.Skip(huntsBefore).ToList();
            Unlisten();
            bool ok = siteResidentAttacks == 0 && hunts.Count(h => h.TelegraphAt > 0f) <= 1;
            Add($"{Pass(ok)} NightWalkTest: {took:0} s walk ({(entered.Length > 0 ? "road crosses: " + entered : "no site on the road")}), " +
                $"site-resident attacks {siteResidentAttacks}, open-ground roamer attacks {roamerAttacks} (allowed), " +
                $"max hostile residents {maxHostileResidents}, hunts {hunts.Count} [{string.Join("; ", hunts.Select(Describe))}], hunter attacks {hunterAttackCount}");
            GM.Player.RespawnAt(GM.Ship.SpawnPoint);
            yield return Wait(0.5f);
        }

        /// <summary>Stand 50 m from the ship for 3 minutes of night: at most 2 hunts, each telegraphed 8+ s ahead, no spawn within 35 m.</summary>
        private static IEnumerator NightIdle()
        {
            current = "NightIdleTest";
            yield return Setup(true);
            // Plenty of night left for 3 minutes (the clock at 20:30).
            SetHour(20.5f);
            Vector3 spot = OpenSpot(50f);
            Teleport(spot, (spot - WorldBuilder.ShipCenter));
            // A clean slate: no creatures (so any hunt still on from an earlier test ends and the cool-down starts now).
            ClearCreatures(spot, 1000f);
            yield return Wait(0.5f);
            Listen();
            int huntsBefore = GM.Director.HuntLog.Count;
            Time.timeScale = 3f;
            float start = Time.time;
            int maxTokens = 0, defended = 0;
            while (Time.time - start < 180f)
            {
                Teleport(spot, GM.Player.transform.forward); // stand still (no knockback drift)
                maxTokens = Mathf.Max(maxTokens, AttackTokens.Count(GM.Player));
                // The bot fights back: hunters that reach it die, so a hunt can end and the next one come.
                foreach (Creature c in Creature.Alive.ToArray())
                    if (c != null && !c.IsDead && c.IsHunter && Flat(c.transform.position - spot) < 5f)
                    {
                        c.TakeHit(new HitInfo { Damage = 1000f, WeakMultiplier = 1f, Point = c.transform.position, Direction = c.transform.position - spot, Melee = true });
                        defended++;
                    }
                yield return null;
            }
            Time.timeScale = 1f;
            var hunts = GM.Director.HuntLog.Skip(huntsBefore).ToList();
            var spawned = hunts.Where(h => h.SpawnedAt > 0f).ToList();
            float minLead = spawned.Count > 0 ? spawned.Min(h => h.SpawnedAt - h.TelegraphAt) : -1f;
            float minHuntDistance = spawned.Count > 0 ? spawned.Min(h => h.TargetDistance) : -1f;
            float minSpawn = spawns.Count > 0 ? spawns.Min(s => s.distance) : -1f;
            Unlisten();
            bool ok = spawned.Count <= 2 && (spawned.Count == 0 || minLead >= 8f) && (spawns.Count == 0 || minSpawn >= 35f);
            Add($"{Pass(ok)} NightIdleTest: 180 s at {Flat(spot - WorldBuilder.ShipCenter):0} m from the ship; hunts {spawned.Count} (telegraphed {hunts.Count}) " +
                $"[{string.Join("; ", hunts.Select(Describe))}], min telegraph lead {minLead:0.0} s, min hunt distance {minHuntDistance:0} m, " +
                $"creatures spawned {spawns.Count}, closest spawn {minSpawn:0} m, max tokens on you {maxTokens}, hunters killed by the bot {defended}");
            GM.Player.RespawnAt(GM.Ship.SpawnPoint);
            yield return Wait(0.5f);
        }

        private static string Describe(Director.HuntRecord h) =>
            h.SpawnedAt > 0f
                ? $"x{h.Size} lead {h.SpawnedAt - h.TelegraphAt:0.0}s, {h.TargetDistance:0} m from you, {h.ShipDistance:0} m from ship, hidden={h.OutOfSight}, {h.Outcome}"
                : h.Outcome;

        /// <summary>Summon, wound her, jump to 02:15: she sinks, is gone by 02:30 with her wounds saved; resummon: wounds applied.</summary>
        private static IEnumerator BossBurrow()
        {
            current = "BossBurrowTest";
            yield return Setup(true);
            SetHour(23f);
            if (GM.ActiveBoss != null) Object.Destroy(GM.ActiveBoss.gameObject);
            GM.ActiveBoss = null;
            GM.SetBossWounds(2, 1f, 0);
            Vector3 pad = GM.Pad.BossSpawnPoint.position;
            Vector3 stand = pad + (WorldBuilder.ShipCenter - pad).normalized * 26f;
            Teleport(stand, pad - stand);
            yield return Wait(0.5f);

            Creature boss = GM.Spawner.SpawnBoss(pad);
            GM.ActiveBoss = boss;
            if (boss == null) throw new Exception("boss failed to spawn");
            float max = boss.Data.maxHealth;
            yield return Wait(1f);

            // Burst one sac and hit the body.
            WeakPoint[] sacs = boss.GetComponentsInChildren<WeakPoint>(true).Where(w => w.Health > 0f).ToArray();
            int sacsBefore = WorldItem.All.Count(w => w != null && w.Item == Content.BroodSac);
            WeakPoint sac = sacs.Length > 0 ? sacs[0] : null;
            if (sac == null) throw new Exception("no sacs found");
            boss.TakeHit(new HitInfo { Damage = 200f, WeakMultiplier = 1f, Collider = sac.GetComponent<Collider>(), Point = sac.transform.position, Direction = Vector3.forward });
            boss.TakeHit(new HitInfo { Damage = 300f, WeakMultiplier = 1f, Point = boss.transform.position + Vector3.up, Direction = Vector3.forward });
            yield return Wait(0.5f);
            var dropped = WorldItem.All.Where(w => w != null && w.Item == Content.BroodSac).ToList();
            int sacDrops = dropped.Count - sacsBefore;
            int dropValue = dropped.Count > 0 ? dropped.Last().Value : 0;
            int expectedValue = Mathf.RoundToInt(Content.BroodSac.sellValue * GM.KillValueMultiplier(true) * Conditions.LootMultiplier * Networking.Net.LootScale);
            bool sacBurst = sac.Destroyed;

            // To 02:12 and wait for 02:15.
            SetHour(26.2f);
            float expectedFraction = boss.Health / max;
            float leftAtHour = -1f, goneAtHour = -1f, start = Time.time;
            while (Time.time - start < 30f)
            {
                if (boss != null && leftAtHour < 0f && boss.StateName == "Leaving") leftAtHour = GM.DayCycle.Hour;
                if (boss != null && boss.StateName == "Leaving") expectedFraction = boss.Health / max;
                if (boss == null || boss.IsDead)
                {
                    goneAtHour = GM.DayCycle.Hour;
                    break;
                }
                yield return null;
            }
            yield return null;
            float savedFraction = GM.BossHealth(2); // the Burrow Mother is region 2's boss
            int savedMask = GM.BossSacs(2);
            bool activeCleared = GM.ActiveBoss == null;
            bool burrowOk = leftAtHour >= 26.25f && leftAtHour < 26.3f && goneAtHour >= 26.5f && goneAtHour < 26.55f && activeCleared &&
                            Mathf.Abs(savedFraction - expectedFraction) < 0.01f && savedMask != 0 && sacBurst && sacDrops == 1 && Mathf.Abs(dropValue - expectedValue) <= 1;
            Add($"{Pass(burrowOk)} BossBurrowTest (burrow): sac burst={sacBurst}, Brood Sacs dropped {sacDrops} worth {dropValue} (expected 1 x {expectedValue}); " +
                $"sank at {Clock(leftAtHour)}, gone at {Clock(goneAtHour)}, ActiveBoss cleared={activeCleared}; saved health {savedFraction:0.000} (expected {expectedFraction:0.000}), sacs mask {savedMask}");

            // Resummon: the wounds carry over.
            SetHour(23f);
            yield return Wait(0.5f);
            Creature again = GM.Spawner.SpawnBoss(pad);
            GM.ActiveBoss = again;
            if (again == null) throw new Exception("resummon failed");
            yield return null;
            float fraction = again.Health / max;
            WeakPoint[] sacs2 = again.GetComponentsInChildren<WeakPoint>(true).Where(w => w.Health > 0f || w.Destroyed).ToArray();
            int burst = sacs2.Count(w => w.Destroyed);
            int mask2 = again.NetSacs;
            bool resummonOk = Mathf.Abs(fraction - savedFraction) < 0.01f && mask2 == savedMask && burst == 1;
            Add($"{Pass(resummonOk)} BossBurrowTest (resummon): health {fraction:0.000} (saved {savedFraction:0.000}), sacs burst {burst}/{sacs2.Length}, mask {mask2} (saved {savedMask})");

            Object.Destroy(again.gameObject);
            GM.ActiveBoss = null;
            GM.SetBossWounds(2, 1f, 0);
            GM.Player.RespawnAt(GM.Ship.SpawnPoint);
        }

        private static string Clock(float hour)
        {
            if (hour < 0f) return "never";
            float h = hour % 24f;
            int hh = Mathf.FloorToInt(h);
            return $"{hh:00}:{Mathf.FloorToInt((h - hh) * 60f):00}";
        }
    }
}
