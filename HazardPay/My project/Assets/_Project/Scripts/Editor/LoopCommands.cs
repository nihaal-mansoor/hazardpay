using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// The first hunt as a player meets it, with real walking, driving, mouse and E key and a picture at every step: the herd in front of
    /// the ramp, a kill, out to it in the buggy, the body in the bed, home, up the ramp, onto the table, the cut, the sale. Needs a freshly landed run.
    ///   exec HazardPay.EditorTools.LoopCommands.Run        (then Report; pictures: ClaudeBridge/screenshots/loop_*.png)
    ///   exec HazardPay.EditorTools.LoopCommands.Table 20   (that many bodies onto the table, from every side; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.RunInto    (drives into small animals; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.Push       (walks into the parked buggy from all sides; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.Bed 12     (that many bodies into the buggy, walking up to it from all round; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.Beside     (picks up bodies that lie against lamp posts, plants, rocks and the buggy; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.Falls 160  (kills that many animals all over the first plain, one by one and in herds: they must lie flat; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.Parking    (what counts as parked, and that the lever, the driver's hint and the PA say so; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.DayEnd     (three launches with the lever: buggy left out, buggy parked, pay day missed; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.Hold 12    (puts that many bodies down all over the hold, then launches: all must still be there; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.FirstPay   (the store, the crossbow, a death, pay day, leaving from orbit and Continue; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.PayDay     (pay day with too few credits: what is aboard covers it, or the lever warns; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.LastMinute (04:00 comes while you sit in the buggy, carry a body, cut, shop or lie dead; then Report)
    ///   exec HazardPay.EditorTools.LoopCommands.Aim        (aboard: looks at the pet and at every station from all round; then Report)
    /// </summary>
    public static class LoopCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly TestRun run = new TestRun("Loop");

        public static string Report() => run.Report();

        public static string Run()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () =>
            {
                GM.Player.Movement.TestMoveInput = null;
                KeysDown();
            };
            run.BudgetPerTest = 300f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Loop", Loop) });
        }

        public static string Table(string count)
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            int.TryParse(count, out int n);
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Table", () => Tables(Mathf.Max(1, n))) });
        }

        public static string Bed(string count)
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            int.TryParse(count, out int n);
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Bed", () => Beds(Mathf.Max(1, n))), ("BedKeys", BedKeys) });
        }

        public static string Beside()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () => GM.Player.Movement.TestMoveInput = null;
            return run.Start(new List<(string, Func<IEnumerator>)>
            {
                ("Lamp", () => Besides("a lamp post", UnityEngine.Object.FindObjectsByType<NightLamp>().Select(l => l.GetComponentInChildren<Collider>()), true)),
                ("Plant", () => Besides("a plant", SoftPlant.All.Select(p => p.GetComponentInChildren<Collider>()), true)),
                ("Rock", () => Besides("a rock", Rocks(), false)),
                ("Buggy", () => Besides("the buggy", new[] { Buggy.Instance.GetComponentsInChildren<Collider>().OrderByDescending(c => c.bounds.size.sqrMagnitude).First() }, false)),
            });
        }

        public static string Falls(string count)
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            int.TryParse(count, out int n);
            run.BudgetPerTest = 420f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Falls", () => Fallen(Mathf.Max(1, n))), ("Dropped", () => Dropped(Mathf.Clamp(n / 10, 6, 30))) });
        }

        public static string Parking()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () => KeysDown();
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Parking", Parked) });
        }

        public static string Hold(string count)
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            int.TryParse(count, out int n);
            run.Cleanup = () => KeysDown();
            run.BudgetPerTest = 240f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Hold", () => Holds(Mathf.Clamp(n, 1, Carcass.MaxAboard))) });
        }

        public static string FirstPay()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () => { KeysDown(); Pointer(new Vector2(400f, 300f), false); };
            run.BudgetPerTest = 200f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("FirstPay", FirstPays) });
        }

        public static string DayEnd()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () => KeysDown();
            run.BudgetPerTest = 200f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("DayEnd", DayEnds) });
        }

        public static string PayDay()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () => KeysDown();
            run.BudgetPerTest = 200f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("PayDay", PayDays) });
        }

        public static string LastMinute()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () => { KeysDown(); Pointer(new Vector2(400f, 300f), false); };
            run.BudgetPerTest = 260f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("LastMinute", LastMinutes) });
        }

        public static string Aim()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.BudgetPerTest = 200f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Aim", Aims) });
        }

        public static string Push()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Push", Pushes) });
        }

        public static string RunInto()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first";
            run.Cleanup = () => { ChameleonBehaviour.StayPut = false; if (Buggy.Instance != null) Buggy.Instance.ClearInput(); };
            return run.Start(new List<(string, Func<IEnumerator>)> { ("RunInto", RunIntos), ("Plants", Plants) });
        }

        /// <summary>exec HazardPay.EditorTools.LoopCommands.KeyHunt: the hunt a build plays in its smoke test (the result is in the Console, [AutoLand]).</summary>
        public static string KeyHunt()
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first (PlaytestCommands.BeginAndLand)";
            GM.StartCoroutine(Networking.CoopProbe.KeyHunt());
            return "started";
        }

        /// <summary>exec HazardPay.EditorTools.LoopCommands.Hunt 5: the knife hunt with real keys and clicks, five times each way of approaching.</summary>
        public static string Hunt(string each)
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first (PlaytestCommands.BeginAndLand)";
            int.TryParse(each, out int n);
            n = Mathf.Max(1, n);
            run.BudgetPerTest = n * 130f;
            return run.Start(new[] { "walks up", "crouches", "crouches in from downwind" }.Select(style => ("Hunt", (Func<IEnumerator>)(() => Hunts(style, n)))).ToList());
        }

        /// <summary>The first hunt as a newcomer does it: from the foot of the ramp to a dead animal with nothing but the knife, in any wind.</summary>
        private static IEnumerator Hunts(string style, int each)
        {
            PlayerRefs me = GM.Player;
            var firstHerd = typeof(CreatureSpawner).GetMethod("FirstHerd", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int kills = 0;
            var times = new List<float>();
            var way = new UnityEngine.AI.NavMeshPath();
            for (int i = 0; i < each; i++)
            {
                PlaytestCommands.KillAll();
                Carcass.DestroyAll();
                Wind.Override(UnityEngine.Random.Range(0f, 360f));
                GM.DayCycle.StartDay(); // always the first morning
                me.Health.RestoreFull();
                yield return TestRun.Wait(0.3f);
                firstHerd.Invoke(GM.Spawner, null);
                PlaytestCommands.TeleportTo("0,0.2,-35");
                yield return TestRun.Wait(1f);
                float started = Time.time, bolted = -1f, nextClick = 0f, release = 0f, upwind = 0f;
                int swings = 0, scares = 0, hits = 0;
                float healthBefore = 0f;
                bool wasFleeing = false;
                while (Time.time - started < 120f && Carcass.All.Count == 0)
                {
                    Vector3 here = me.transform.position;
                    float health = Creature.Alive.Where(c => c != null && c.Data == Content.Kiter).Sum(c => c.Health);
                    if (health < healthBefore - 1f) hits++;
                    healthBefore = health;
                    Creature prey = Creature.Alive.Where(c => c != null && !c.IsDead && !c.Airborne && c.Data == Content.Kiter).OrderBy(c => FlatDistance(c.transform.position, here)).FirstOrDefault();
                    if (prey == null) { me.Movement.TestMoveInput = null; yield return null; continue; }
                    Vector3 at = prey.transform.position;
                    float d = FlatDistance(at, here);
                    bool fleeing = prey.Disposition == Disposition.Fleeing;
                    if (fleeing && !wasFleeing)
                    {
                        scares++;
                        if (bolted < 0f) { bolted = d; upwind = Wind.Upwindness(here, at); }
                    }
                    wasFleeing = fleeing;
                    Vector3 to = at;
                    bool sneaks = style != "walks up" && !fleeing && d < 26f;
                    if (style == "crouches in from downwind" && !fleeing && d < 45f)
                    {
                        // Round the herd at a distance until the wind blows from it to us, then straight in.
                        Vector3 side = Vector3.ProjectOnPlane(here - at, Vector3.up).normalized;
                        float off = Vector3.SignedAngle(side, Wind.Dir, Vector3.up);
                        if (Mathf.Abs(off) > 35f)
                        {
                            to = at + Quaternion.Euler(0f, Mathf.Sign(off) * 30f, 0f) * side * 34f;
                            sneaks = d < 20f;
                        }
                    }
                    bool chase = fleeing && d < 14f;
                    bool wait = fleeing && !chase;
                    KeysDown(chase ? new[] { Key.LeftShift } : sneaks || wait ? new[] { Key.C } : new Key[0]);
                    if (d > 4f && UnityEngine.AI.NavMesh.CalculatePath(here, to, UnityEngine.AI.NavMesh.AllAreas, way) && way.corners.Length > 1)
                        to = FlatDistance(way.corners[1], here) > 0.5f || way.corners.Length < 3 ? way.corners[1] : way.corners[2]; // round the rocks
                    Vector3 aim = d < 4f ? prey.GetComponentInChildren<Collider>().bounds.center : new Vector3(to.x, me.Camera.transform.position.y - 0.25f, to.z);
                    PlaytestCommands.LookAt(V(aim));
                    me.Movement.TestMoveInput = wait ? Vector2.zero : new Vector2(0f, d > 1.5f ? 1f : 0f);
                    if (d < 2.4f && Time.time >= nextClick)
                    {
                        nextClick = Time.time + 0.5f;
                        release = Time.time + 0.1f;
                        swings++;
                        Pointer(new Vector2(400f, 300f), true);
                    }
                    else if (release > 0f && Time.time >= release)
                    {
                        release = 0f;
                        Pointer(new Vector2(400f, 300f), false);
                    }
                    yield return null;
                }
                KeysDown();
                Pointer(new Vector2(400f, 300f), false);
                me.Movement.TestMoveInput = null;
                bool killed = Carcass.All.Count > 0;
                if (killed) { kills++; times.Add(Time.time - started); }
                run.Add($"info  {style}: {(killed ? "killed" : "NO KILL")} after {Time.time - started:0} s, {swings} swings, {hits} hits, scared them {scares} times{(bolted >= 0f ? $", first at {bolted:0} m (wind {(upwind > 0.3f ? "against us" : upwind < -0.3f ? "with us" : "across")})" : "")}");
            }
            run.Pass("Hunt", kills >= each * 0.6f, $"{style}: {kills} of {each} hunts end in a kill within 2 minutes{(times.Count > 0 ? $", on average after {times.Average():0} s" : "")}");
            Wind.ClearOverride();
        }

        /// <summary>The start of a straight, level lane (towards +z) with nothing solid on it.</summary>
        private static bool FindLane(float length, out Vector3 start)
        {
            for (float r = 40f; r < 170f; r += 10f)
            for (int a = -80; a <= 80; a += 10)
            {
                Vector3 p = WorldBuilder.ShipCenter + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                if (!LaneClear(p, length, null)) continue;
                start = new Vector3(p.x, Land.Height(p.x, p.z) + 0.6f, p.z);
                return true;
            }
            start = default;
            return false;
        }

        /// <summary>Level ground and nothing solid (but the one plant) from 4 m behind a spot to <paramref name="length"/> ahead of it, towards +z.</summary>
        private static bool LaneClear(Vector3 p, float length, SoftPlant plant)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (float z = -4f; z <= length; z += 2f)
            {
                float y = Land.Height(p.x, p.z + z);
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
                if (!Physics.OverlapBox(new Vector3(p.x, y + 1.5f, p.z + z), new Vector3(2.5f, 1.1f, 1f), Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .All(c => c.name.StartsWith("Chunk_") || plant != null && c.GetComponentInParent<SoftPlant>() == plant || c.GetComponentInParent<Creature>() != null || c.GetComponentInParent<Buggy>() != null)) return false;
            }
            return high - low < 1.2f;
        }

        /// <summary>Small animals in the way, at a crawl and at speed, and one lying under the parked buggy: it never hangs on them.</summary>
        private static IEnumerator RunIntos()
        {
            Buggy buggy = Buggy.Instance;
            if (!FindLane(34f, out Vector3 open)) { run.Pass("RunInto", false, "no clear lane"); yield break; }
            run.Add($"info  the lane starts at {open}");
            ChameleonBehaviour.StayPut = true;
            foreach (Data.CreatureData kind in new[] { Content.Scuttler, Content.Chameleon, Content.Kiter })
            foreach (float speed in new[] { 0f, 3f, 12f })
            {
                PlaytestCommands.KillAll();
                Carcass.DestroyAll();
                MoveBuggy(open, Quaternion.identity);
                buggy.ApplyState(1f, 1f);
                yield return TestRun.Wait(1f);
                PlaytestCommands.TeleportTo(V(open + Vector3.left * 2.5f));
                buggy.BoardNearest(GM.Player);
                Vector3 from = buggy.transform.position;
                Vector3 at = from + Vector3.forward * (speed > 0f ? speed + 6f : 1f);
                Creature c = GM.Spawner.SpawnAt(kind, at, false, false, false, CreatureVariant.Normal);
                if (c == null) { run.Pass("RunInto", false, $"no {kind.displayName}"); continue; }
                float started = Time.time, slowest = 99f;
                while (Time.time - started < 12f && buggy.transform.position.z - from.z < 24f)
                {
                    float want = speed > 0f ? speed : 6f;
                    buggy.SetInput(Mathf.Clamp((want - buggy.ForwardSpeed) * 0.9f, -1f, 1f), 0f, 0f, false);
                    if (buggy.transform.position.z - from.z > 6f) slowest = Mathf.Min(slowest, buggy.ForwardSpeed);
                    yield return null;
                }
                float gone = buggy.transform.position.z - from.z;
                if (gone < 24f) run.Add($"info  stands at {buggy.transform.position}, speed {buggy.ForwardSpeed:0.0}, engine {buggy.EngineRunning}, seated {Buggy.LocalSeated}, tilt {buggy.Tilt:0}, body {buggy.Body.linearVelocity}, kinematic {buggy.Body.isKinematic}, touching " +
                    string.Join(", ", Physics.OverlapSphere(buggy.transform.position + Vector3.up * 0.7f, 3.6f, ~0, QueryTriggerInteraction.Ignore).Where(k => !k.transform.IsChildOf(buggy.transform)).Select(k => $"{k.name}/{k.transform.root.name} {k.bounds.center}").Take(8)));
                buggy.ClearInput();
                run.Pass("RunInto", gone >= 24f && slowest > (speed > 0f ? speed : 6f) * 0.4f && buggy.Health > 0.6f,
                    $"{kind.displayName} {(speed > 0f ? $"in the way at {speed:0} m/s" : "under the buggy")}: {gone:0} m in {Time.time - started:0.0} s, slowest {slowest:0.0} m/s, hull {buggy.Health:0.00}, animal {(c == null || c.IsDead ? "dead" : "alive")}");
                if (Buggy.LocalSeated) buggy.Exit(Buggy.LocalSeat);
                yield return TestRun.Wait(0.3f);
            }
        }

        /// <summary>Plants with a soft stalk in the way: the buggy bends them and drives on, and they stand up again.</summary>
        private static IEnumerator Plants()
        {
            Buggy buggy = Buggy.Instance;
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            SoftPlant plant = SoftPlant.All.FirstOrDefault(p => LaneClear(p.transform.position + Vector3.back * 13f, 26f, p));
            if (plant == null) { run.Pass("Plants", false, $"none of the {SoftPlant.All.Count} soft plants has a clear lane"); yield break; }
            foreach (float speed in new[] { 3f, 7f, 12f })
            {
                Vector3 start = plant.transform.position + new Vector3(0.3f, 0f, -13f);
                start.y = Land.Height(start.x, start.z) + 0.6f;
                MoveBuggy(start, Quaternion.identity);
                buggy.ApplyState(1f, 1f);
                yield return TestRun.Wait(1f);
                PlaytestCommands.TeleportTo(V(start + Vector3.left * 2.5f));
                buggy.BoardNearest(GM.Player);
                Vector3 from = buggy.transform.position;
                float started = Time.time, slowest = 99f, most = 0f, upright = plant.Lean;
                bool pictured = false;
                while (Time.time - started < 14f && buggy.transform.position.z - from.z < 22f)
                {
                    float gone = buggy.transform.position.z - from.z;
                    buggy.SetInput(Mathf.Clamp((speed - buggy.ForwardSpeed) * 0.9f, -1f, 1f), 0f, 0f, false);
                    if (gone > 7f) slowest = Mathf.Min(slowest, buggy.ForwardSpeed);
                    most = Mathf.Max(most, plant.Lean);
                    if (!pictured && gone > 9.4f) { pictured = true; ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, $"../ClaudeBridge/screenshots/loop_plant_{speed:0}.png")); }
                    yield return null;
                }
                float came = buggy.transform.position.z - from.z;
                buggy.ClearInput();
                if (Buggy.LocalSeated) buggy.Exit(Buggy.LocalSeat);
                yield return TestRun.Wait(3f);
                run.Pass("Plants", came >= 22f && slowest > speed * 0.5f && buggy.Health > 0.99f && upright < 0.01f && most > 0.9f && plant.Lean <= 0f && plant.GetComponent<Collider>().enabled,
                    $"a {plant.name} in the way at {speed:0} m/s: {came:0} m in {Time.time - started - 3f:0.0} s, slowest {slowest:0.0} m/s, hull {buggy.Health:0.00} {buggy.LastImpact}, leaned {most:0.00}, 3 s later {plant.Lean:0.00} and solid {plant.GetComponent<Collider>().enabled}");
            }
        }

        /// <summary>How far the middle of a body's trunk is above the ground right under it.</summary>
        private static float Up(Carcass c)
        {
            Vector3 middle = c.Trunk.bounds.center;
            return middle.y - Land.Height(middle.x, middle.z);
        }

        /// <summary>Put down or thrown from the arms, a body lies down too.</summary>
        private static IEnumerator Dropped(int count)
        {
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            yield return TestRun.Wait(0.2f);
            PlayerCarry carry = PlayerCarry.Of(GM.Player);
            var at = new Vector3(4f, 0f, 14f);
            at.y = Land.Height(at.x, at.z) + 0.1f;
            Creature k = GM.Spawner.SpawnAt(Content.Kiter, at, false, false, false, CreatureVariant.Normal);
            KillFor(k, k.transform.position + Vector3.right * 3f);
            yield return TestRun.Wait(2f);
            Carcass c = Carcass.All.Last();
            int lying = 0;
            float highest = 0f;
            for (int i = 0; i < count; i++)
            {
                PlaytestCommands.TeleportTo(V(at + Quaternion.Euler(0f, i * 50f, 0f) * Vector3.forward * 3f));
                PlaytestCommands.LookAt(V(at + Vector3.up * (i % 2)));
                carry.Begin(c);
                yield return TestRun.Wait(0.7f);
                carry.Drop();
                yield return TestRun.Wait(2.5f);
                float up = Up(c);
                highest = Mathf.Max(highest, up);
                if (up < 0.7f) { lying++; continue; }
                run.Add($"info  {i}: {up:0.00} m up, asleep {c.Root.IsSleeping()}, speed {c.Root.linearVelocity.magnitude:0.00}, tilted {Vector3.Angle(c.transform.up, Vector3.up):0}, worst joint {c.WorstBend:0}");
                yield return Shot("dropped_" + i);
            }
            run.Pass("Dropped", lying == count, $"{lying} of {count} times a body put down from the arms lies on the ground, {highest:0.00} m up at most");
        }

        /// <summary>Killed where they stand, in a herd, on slopes, beside rocks: no body may end up standing.</summary>
        private static IEnumerator Fallen(int count)
        {
            var rng = new System.Random(count);
            var ups = new List<float>();
            int standing = 0, piled = 0;
            for (int done = 0; done < count;)
            {
                PlaytestCommands.KillAll();
                Carcass.DestroyAll();
                yield return TestRun.Wait(0.2f);
                var batch = new List<Creature>();
                var middle = new Vector3((float)rng.NextDouble() * 60f - 30f, 0f, 10f + (float)rng.NextDouble() * 60f);
                bool herd = done >= count * 3 / 4; // at the end some that stand close together and fall over each other
                for (int i = 0; i < 9; i++)
                {
                    var at = middle + (herd ? new Vector3((float)rng.NextDouble() * 8f - 4f, 0f, (float)rng.NextDouble() * 8f - 4f) : new Vector3(i % 3 * 8f - 8f, 0f, i / 3 * 8f - 8f));
                    at.y = Land.Height(at.x, at.z) + 0.1f;
                    Creature k = GM.Spawner.SpawnAt(i == 8 ? Content.Chameleon : Content.Kiter, at, false, false, false, CreatureVariant.Normal);
                    if (k != null) batch.Add(k);
                }
                if (batch.Count == 0) { run.Add($"info  nothing spawned at {middle}"); done++; continue; }
                PlaytestCommands.TeleportTo(V(middle + new Vector3(-9f, Land.Height(middle.x - 9f, middle.z) + 0.2f, 0f)));
                yield return TestRun.Wait(0.8f);
                foreach (Creature k in batch) if (k != null && !k.IsDead) KillFor(k, k.transform.position + Quaternion.Euler(0f, rng.Next(360), 0f) * Vector3.forward * 3f);
                yield return TestRun.Wait(3f);
                float rolling = Time.time + 5f; // down a steep dune
                while (Time.time < rolling && Carcass.All.Any(c => c != null && c.Root.linearVelocity.magnitude > 0.3f)) yield return null;
                foreach (Carcass c in Carcass.All.Where(c => c != null).ToList())
                {
                    done++;
                    float up = Up(c);
                    ups.Add(up);
                    if (up < 0.7f) continue;
                    Vector3 m = c.Trunk.bounds.center;
                    string on = string.Join(", ", Physics.OverlapBox(m, c.Trunk.bounds.extents + Vector3.one * 0.08f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                        .Where(k => !k.transform.IsChildOf(c.transform)).Select(k => k.GetComponentInParent<Carcass>() != null ? "another body" : k.name).Distinct());
                    if (on.Contains("another body") || on != "" && c.Root.IsSleeping()) { piled++; continue; } // its trunk rests on something: another body, a slope, a lamp post
                    standing++;
                    run.Add($"info  {c.Label} {up:0.00} m up at {m}, asleep {c.Root.IsSleeping()}, speed {c.Root.linearVelocity.magnitude:0.00}, touches: {(on == "" ? "nothing" : on)}, tilted {Vector3.Angle(c.transform.up, Vector3.up):0}, worst joint {c.WorstBend:0}, its own limbs on the ground: {c.GetComponentsInChildren<Collider>().Count(k => k.bounds.min.y - Land.Height(k.bounds.center.x, k.bounds.center.z) < 0.1f)}");
                    if (standing <= 4)
                    {
                        PlaytestCommands.TeleportTo(V(m + new Vector3(-3.4f, 0.3f, 0f)));
                        PlaytestCommands.LookAt(V(m));
                        yield return Shot("fallen_" + standing);
                    }
                }
            }
            run.Pass("Falls", standing == 0, $"{ups.Count - standing - piled} of {ups.Count} bodies lie on the ground, {piled} across or against something else; the middle of the trunk {(ups.Count > 0 ? ups.Average() : 0f):0.00} m up on average, {(ups.Count > 0 ? ups.Max() : 0f):0.00} m at most");
        }

        /// <summary>Where a person looks for a body: the part of it you see (its pivot is at the feet, up to 1.5 m away).</summary>
        private static Vector3 Seen(Carcass c) => c.Trunk.bounds.center;

        private static IEnumerable<Collider> Rocks() =>
            Physics.OverlapSphere(WorldBuilder.ShipCenter + Vector3.forward * 90f, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(c =>
                c.attachedRigidbody == null && !c.name.StartsWith("Chunk_") && c.GetComponentInParent<SoftPlant>() == null
                && Mathf.Min(c.bounds.size.x, c.bounds.size.z) > 1.5f && Mathf.Max(c.bounds.size.x, c.bounds.size.z) < 5f && c.bounds.size.y > 1.2f);

        /// <summary>
        /// Animals that die against something. The body falls toward it, the player comes straight at what is seen of the body:
        /// round a narrow thing (<paramref name="across"/>) from every side, else from the open sides. One press must pick it up.
        /// </summary>
        private static IEnumerator Besides(string what, IEnumerable<Collider> things, bool across)
        {
            PlayerRefs me = GM.Player;
            PlayerCarry carry = PlayerCarry.Of(me);
            Collider thing = things.Where(c => c != null && FlatDistance(c.bounds.center, WorldBuilder.ShipCenter) > 45f || c != null && c.GetComponentInParent<Buggy>() != null)
                .OrderBy(c => FlatDistance(c.bounds.center, WorldBuilder.ShipCenter)).FirstOrDefault();
            if (thing == null) { run.Pass("Beside", false, $"found nothing that is {what}"); yield break; }
            if (thing.GetComponentInParent<Buggy>() != null)
            {
                if (!FindLane(10f, out Vector3 open)) { run.Pass("Beside", false, "no clear spot for the buggy"); yield break; }
                MoveBuggy(open, Quaternion.identity);
                yield return TestRun.Wait(1f);
            }
            int picked = 0, tries = 8;
            float slowest = 0f;
            for (int i = 0; i < tries; i++)
            {
                PlaytestCommands.KillAll();
                Carcass.DestroyAll();
                yield return TestRun.Wait(0.2f);
                Vector3 centre = thing.bounds.center;
                Vector3 side = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                float edge = Mathf.Max(thing.bounds.extents.x, thing.bounds.extents.z);
                Vector3 at = centre + side * (edge + 0.7f);
                at.y = Land.Height(at.x, at.z) + 0.1f;
                Creature k = GM.Spawner.SpawnAt(i % 2 == 0 ? Content.Kiter : Content.Scuttler, at, false, false, false, CreatureVariant.Normal);
                if (k == null) { run.Add($"info  {i}: nothing spawned at {at}"); continue; }
                KillFor(k, k.transform.position + side * 3f); // falls toward the thing
                yield return TestRun.Wait(2f);
                Carcass c = Carcass.All.Last();
                Vector3 come = Quaternion.Euler(0f, across ? 180f - i * 25f : (i % 3 - 1) * 60f, 0f) * side;
                Vector3 from = Seen(c) + come * 6f;
                from.y = Land.Height(from.x, from.z) + 0.1f;
                PlaytestCommands.TeleportTo(V(from));
                yield return TestRun.Wait(0.3f);
                float started = Time.time;
                yield return WalkTo(Seen(c), 1f, () => me.Interactor.Target == c, 6f);
                PlaytestCommands.LookAt(V(Seen(c)));
                yield return TestRun.Wait(0.2f);
                string says = me.Interactor.Target == c ? me.Interactor.Info.Action : me.Interactor.Target != null ? me.Interactor.Info.Title : "nothing";
                float took = Time.time - started;
                Vector3 stood = me.transform.position;
                yield return PressE();
                if (carry.Item == c) { picked++; slowest = Mathf.Max(slowest, took); }
                else
                {
                    Vector3 eye = me.Camera.transform.position;
                    string way = Physics.Linecast(eye, Seen(c), out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.collider.name : "nothing";
                    run.Add($"info  {i} {k.Data.displayName}: it says '{says}', {(Seen(c) - eye).magnitude:0.0} m from the eye, in the way {way}, player {stood}, body {Seen(c)}, thing {centre}");
                    if (i < 4) yield return Shot("beside_" + i);
                    if (Buggy.LocalSeated) Buggy.Instance.Exit(Buggy.LocalSeat);
                }
            }
            run.Pass("Beside", picked == tries, $"{picked} of {tries} bodies lying against {what} picked up at the first press, the slowest {slowest:0.0} s after setting out from 6 m away");
        }

        /// <summary>At the loaded bed, from every side and wherever you look at it: a tap gets in, holding E takes the body out.</summary>
        private static IEnumerator BedKeys()
        {
            PlayerRefs me = GM.Player;
            PlayerCarry carry = PlayerCarry.Of(me);
            Buggy buggy = Buggy.Instance;
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            yield return TestRun.Wait(0.3f);
            Creature k = GM.Spawner.SpawnAt(Content.Kiter, buggy.transform.position - buggy.transform.forward * 7f, false, false, false, CreatureVariant.Normal);
            KillFor(k, k.transform.position + Vector3.right * 3f);
            yield return TestRun.Wait(1f);
            Carcass c = Carcass.All.Last();
            buggy.Bed.TryStrap(c);
            yield return TestRun.Wait(0.5f);
            int looks = 0, tapped = 0, taken = 0;
            for (int i = 0; i < 16; i++)
            {
                Vector3 from = buggy.Bed.Middle + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 2.5f;
                Vector3 local = buggy.transform.InverseTransformPoint(from);
                if (Mathf.Abs(local.x) < 1.5f && local.z < 3.5f && local.z > -3.2f) continue; // that is the buggy itself
                from.y = Land.Height(from.x, from.z) + 0.1f;
                Vector3 Look() => i < 8 ? Seen(c) : buggy.Bed.Middle; // at the body, at the bed
                looks++;
                PlaytestCommands.TeleportTo(V(from));
                PlaytestCommands.LookAt(V(Look()));
                yield return TestRun.Wait(0.3f);
                string shown = HudView.PromptShown;
                yield return PressE(true);
                bool got = Buggy.LocalSeated;
                if (got) { tapped++; buggy.Exit(Buggy.LocalSeat); }
                yield return TestRun.Wait(0.3f);
                PlaytestCommands.TeleportTo(V(from));
                PlaytestCommands.LookAt(V(Look()));
                yield return TestRun.Wait(0.3f);
                KeyE(true);
                yield return TestRun.Wait(0.7f);
                KeyE(false);
                yield return TestRun.Wait(0.3f);
                bool lifted = carry.Item == c;
                if (lifted) { taken++; carry.Drop(); yield return TestRun.Wait(0.3f); buggy.Bed.TryStrap(c); }
                if (!got || !lifted || !shown.Contains("Take out") || !shown.Contains("Tap E"))
                    run.Add($"info  {i} at {local}: the screen says '{shown}', a tap got in {got}, holding took it out {lifted}");
                yield return TestRun.Wait(0.3f);
            }
            run.Pass("BedKeys", looks > 5 && tapped == looks && taken == looks, $"from {looks} spots round the loaded bed: a tap got in {tapped} times, holding E took the body out {taken} times");
        }

        /// <summary>Touching the paint is parked; anywhere else the lever, the driver's hint and the 03:00 call warn about it.</summary>
        private static IEnumerator Parked()
        {
            PlayerRefs me = GM.Player;
            Buggy buggy = Buggy.Instance;
            PlaytestCommands.KillAll();
            Vector3 pad = BuggyPad.Centre;
            float up = buggy.transform.position.y;
            var wrong = new List<string>();
            foreach ((float x, float z, float yaw, bool parked) in new[]
            {
                (0f, 0f, 0f, true), (2.5f, 0f, 0f, true), (3.5f, 0f, 0f, true), (4.1f, 0f, 0f, false), (-3.5f, 0f, 0f, true), (0f, 6.9f, 0f, true), (0f, 7.6f, 0f, false),
                (0f, -7f, 0f, true), (0f, -7.8f, 0f, false), (5.2f, 0f, 90f, true), (5.8f, 0f, 90f, false), (4.4f, 5.6f, 45f, true), (5f, 6.4f, 45f, false), (0f, 20f, 0f, false)
            })
            {
                MoveBuggy(new Vector3(pad.x + x, up, pad.z + z), Quaternion.Euler(0f, yaw, 0f));
                if (BuggyPad.Contains(buggy) != parked) wrong.Add($"({x}, {z}, {yaw} degrees)");
            }
            run.Pass("Parking", wrong.Count == 0, $"14 places on, half on and off the paint{(wrong.Count > 0 ? ", wrong at " + string.Join(", ", wrong) : "")}");

            // Off the pad: getting out says so once a day, the lever says so every time.
            MoveBuggy(new Vector3(pad.x + 1f, up + 0.2f, pad.z + 16f), Quaternion.identity);
            yield return TestRun.Wait(1f);
            for (int i = 0; i < 2; i++)
            {
                PlaytestCommands.TeleportTo(V(buggy.transform.position + Vector3.left * 2.4f));
                buggy.BoardNearest(me);
                yield return TestRun.Wait(0.5f);
                yield return PressE(true);
                bool told = HudView.LastCaption.StartsWith("Park on the painted pad");
                run.Pass("Parking", !Buggy.LocalSeated && told == (i == 0), $"getting out off the pad the {(i == 0 ? "first" : "second")} time says '{HudView.LastCaption}'");
            }
            LaunchLever lever = UnityEngine.Object.FindAnyObjectByType<LaunchLever>();
            PlaytestCommands.TeleportTo(V(lever.transform.position + lever.transform.forward * 1.4f + Vector3.up * 0.1f));
            PlaytestCommands.LookAt(V(lever.GetComponentInChildren<Collider>().bounds.center));
            yield return TestRun.Wait(0.5f);
            yield return Shot("lever_off");
            string off = HudView.PromptShown;
            MoveBuggy(new Vector3(pad.x, up, pad.z), Quaternion.identity);
            yield return TestRun.Wait(0.3f);
            string on = HudView.PromptShown;
            run.Pass("Parking", off.Contains("buggy") && on.Contains("Launch now") && !on.Contains("buggy"), $"at the lever the screen says '{off}' off the pad and '{on}' on it");

            // The pump explains itself when there is nothing to do, or nothing to do it with.
            FuelPump pump = UnityEngine.Object.FindAnyObjectByType<FuelPump>();
            PlaytestCommands.TeleportTo(V(pump.transform.position + Vector3.left * 1.6f + Vector3.up * 0.2f));
            PlaytestCommands.LookAt(V(pump.GetComponentInChildren<Collider>().bounds.center));
            buggy.ApplyState(1f, 1f);
            yield return TestRun.Wait(0.5f);
            string full = HudView.PromptShown;
            MoveBuggy(new Vector3(pad.x, up + 0.2f, pad.z + 30f), Quaternion.identity);
            yield return TestRun.Wait(0.5f);
            string far = HudView.PromptShown;
            run.Pass("Parking", full.Contains("Full tank") && far.Contains("hose"), $"at the pump the screen says '{full}' and, with the buggy away, '{far}'");
        }

        /// <summary>Bodies set down with G all over the hold: every one of them is aboard, at the launch, in orbit and in the save.</summary>
        private static IEnumerator Holds(int count)
        {
            PlayerCarry carry = PlayerCarry.Of(GM.Player);
            Transform ship = GM.Ship.transform;
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            var put = new List<Carcass>();
            int feet = 0;
            for (int i = 0; i < count; i++)
            {
                Data.CreatureData kind = i % 4 == 3 ? Content.Scuttler : i % 4 == 1 ? Content.Chameleon : Content.Kiter;
                Creature k = GM.Spawner.SpawnAt(kind, new Vector3(0f, 0.1f, -28f), false, false, false, CreatureVariant.Normal);
                KillFor(k, k.transform.position + UnityEngine.Random.onUnitSphere * 3f);
                yield return TestRun.Wait(1f);
                Carcass c = Carcass.All.Last();
                PlaytestCommands.TeleportTo(V(ship.TransformPoint(new Vector3(0f, 1.25f, -2.2f))));
                c.SetDownAboard();
                carry.Begin(c);
                yield return TestRun.Wait(0.8f);
                // All over the floor, looking every way except at the chute.
                Vector3 stand = ship.TransformPoint(new Vector3((i % 3 - 1) * 1.7f, 1.25f, -7.4f + i / 3 * 1.1f));
                yield return WalkTo(stand, 0.35f, null, 5f);
                Vector3 look = Quaternion.Euler(0f, i * 50f, 0f) * Vector3.forward;
                if (i % 3 == 0 && ship.InverseTransformDirection(look).x < 0f) look = -look;
                PlaytestCommands.LookAt(V(GM.Player.Camera.transform.position + look * 2f + Vector3.down * 0.7f));
                yield return TestRun.Wait(0.5f);
                bool carried = carry.Item == c;
                KeysDown(Key.G);
                yield return TestRun.Wait(0.12f);
                KeysDown();
                yield return TestRun.Wait(1.5f);
                if (c == null || !carried || c.IsCarried) { run.Add($"info  body {i}: carried {carried}, let go {c != null && !c.IsCarried}, at {GM.Player.transform.position}"); continue; }
                put.Add(c);
                if (GM.Ship.Contains(c.transform.position)) feet++;
                if (!c.InHold) run.Add($"info  body {i} ({kind.displayName}) at {c.Trunk.bounds.center} doesn't count as aboard, put down from {GM.Player.transform.position}");
            }
            run.Pass("Hold", put.Count == count && put.All(c => c != null && c.InHold), $"{put.Count(c => c != null && c.InHold)} of {count} bodies put down in the hold count as aboard ({feet} by where their feet were)");
            yield return LegsInTheChute(ship);

            PlaytestCommands.TeleportTo(V(ship.TransformPoint(new Vector3(0f, 1.25f, 3f))));
            GM.LaunchNow();
            yield return Real(0.5f);
            while (ShipCinematic.Playing) yield return null;
            yield return Real(1.5f);
            float floor = ship.position.y + 1.2f;
            run.Pass("Hold", put.All(c => c != null && c.InHold && c.Trunk.bounds.max.y > floor), $"after the launch {put.Count(c => c != null && c.InHold)} of {count} still lie in the hold");
            DaySummary.Dismiss();
            RunSave.TryLoad(out RunSaveData saved, out string problem);
            run.Pass("Hold", saved != null && saved.bodies.Length == count, $"the save has {(saved != null ? saved.bodies.Length : 0)} bodies {problem}");
            PlaytestCommands.TeleportTo(V(ship.TransformPoint(new Vector3(0f, 1.25f, -1.5f))));
            PlaytestCommands.LookAt(V(ship.TransformPoint(new Vector3(0f, 1.2f, -6f))));
            yield return Real(0.5f);
            yield return Shot("hold");
        }

        /// <summary>A body lying beside the chute with its legs in front of the hatch stays; one lying in front of the hatch is sold.</summary>
        private static IEnumerator LegsInTheChute(Transform ship)
        {
            Collider mouth = UnityEngine.Object.FindAnyObjectByType<CarcassIntake>().GetComponent<Collider>();
            Vector3 aisle = ship.right, along = ship.forward;
            foreach ((float gap, bool sale) in new[] { (0.75f, false), (-0.35f, true) })
            {
                Creature k = GM.Spawner.SpawnAt(Content.Kiter, new Vector3(0f, 0.1f, -28f), false, false, false, CreatureVariant.Normal);
                KillFor(k, k.transform.position + Vector3.back * 3f);
                yield return TestRun.Wait(0.6f);
                Carcass c = Carcass.All.Last();
                foreach (Carcass other in Carcass.All) // whatever lies there already is not part of this
                    if (other != c)
                        foreach (Collider a in other.GetComponentsInChildren<Collider>())
                            foreach (Collider b in c.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(a, b);
                int before = GM.Credits;
                Vector3 edge = mouth.bounds.center + aisle * Mathf.Abs(Vector3.Dot(mouth.bounds.extents, aisle));
                Vector3 spot = edge + aisle * gap;
                spot.y = ship.position.y + 1.6f;
                c.LieDown(spot, along, aisle);
                Physics.SyncTransforms();
                bool legIn = c.GetComponentsInChildren<Collider>().Any(p => p.enabled && !p.isTrigger && p.bounds.Intersects(mouth.bounds));
                yield return TestRun.Wait(1.2f);
                bool sold = c == null;
                run.Pass("Hold", legIn && sold == sale, $"a Kiter lying {Mathf.Abs(gap):0.00} m {(gap > 0f ? "beside" : "inside")} the chute's edge, legs {(legIn ? "in it" : "clear of it")}: {(sold ? $"sold for {GM.Credits - before}" : "stays")}");
                if (!sold)
                {
                    Carcass.All.Remove(c);
                    UnityEngine.Object.Destroy(c.gameObject);
                }
                yield return null;
            }
        }

        /// <summary>What a newcomer does with the first money, all with real keys, and what they find when they come back the next evening.</summary>
        private static IEnumerator FirstPays()
        {
            PlayerRefs me = GM.Player;
            PlayerInventory bag = me.Inventory;
            PlaytestCommands.KillAll();
            Deeds.Earn(Deed.FirstKill);
            PlaytestCommands.Credits("500");
            Terminal desk = UnityEngine.Object.FindAnyObjectByType<Terminal>();
            PlaytestCommands.TeleportTo(V(desk.transform.position + desk.transform.forward * 1.5f + Vector3.up * 0.1f));
            PlaytestCommands.LookAt(V(desk.GetComponentInChildren<Collider>().bounds.center));
            yield return Real(0.6f);
            string asks = HudView.PromptShown;
            yield return PressE(true);
            run.Pass("Store", UIState.TerminalOpen, $"at the desk it says '{asks}', E opens the store");
            yield return Tap(Key.Enter);
            yield return Shot("pay_1_store");
            run.Pass("Store", bag.HasWeapon(Content.Crossbow), $"Enter buys the first line: crossbow {bag.HasWeapon(Content.Crossbow)}, {GM.Credits} credits left, the screen says '{HudView.CaptionsShown}'");
            foreach (Key k in new[] { Key.LeftArrow, Key.DownArrow, Key.RightArrow, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.Enter }) yield return Tap(k);
            yield return Shot("pay_2_tools");
            run.Pass("Store", bag.CountItem(Content.Flashlight) == 1, $"arrows to the tools, fourth line: flashlight {bag.CountItem(Content.Flashlight)}, the screen says '{HudView.CaptionsShown}'");
            yield return Tap(Key.Escape);
            run.Pass("Store", !UIState.TerminalOpen && !UIState.Paused, "Esc closes the store and nothing else");

            Vector3 stand = new Vector3(0f, Land.Height(0f, -32f) + 0.2f, -32f);
            PlaytestCommands.TeleportTo(V(stand));
            Creature prey = GM.Spawner.SpawnAt(Content.Kiter, new Vector3(0f, Land.Height(0f, -18f) + 0.1f, -18f), false, false, false, CreatureVariant.Normal);
            float full = prey.Health;
            yield return Tap(Key.Digit2);
            yield return Real(0.8f);
            run.Pass("Crossbow", bag.EquippedWeapon == Content.Crossbow, $"key 2 takes {(bag.EquippedWeapon != null ? bag.EquippedWeapon.displayName : "nothing")}");
            int shots = 0;
            while (shots < 4 && prey != null && !prey.IsDead)
            {
                for (float until = Time.time + 0.3f; Time.time < until && prey != null;)
                {
                    PlaytestCommands.LookAt(V(prey.GetComponentInChildren<Collider>().bounds.center + Vector3.up * 0.1f));
                    yield return null;
                }
                Pointer(new Vector2(400f, 300f), true);
                yield return TestRun.Wait(0.12f);
                Pointer(new Vector2(400f, 300f), false);
                shots++;
                yield return TestRun.Wait(0.5f);
                if (shots == 1) yield return Shot("pay_3_crossbow");
                yield return TestRun.Wait(2.6f);
            }
            run.Pass("Crossbow", prey == null || prey.IsDead || prey.Health < full, $"a Kiter 14 m away after {shots} shots: {(prey == null || prey.IsDead ? "dead" : $"{prey.Health:0} of {full:0} health")}");

            int before = GM.Credits;
            PlaytestCommands.Damage("1000");
            yield return Real(2.6f);
            yield return Shot("pay_4_down");
            run.Pass("Death", GM.PlayerDeadThisDay, "down");
            yield return Real(4.2f);
            yield return Tap(Key.R);
            yield return Real(1.6f);
            yield return Shot("pay_5_back");
            run.Pass("Death", me.Health.IsAlive && GM.Ship.Contains(me.transform.position) && !bag.HasWeapon(Content.Crossbow) && bag.HasWeapon(Content.Knife),
                $"R: back aboard {GM.Ship.Contains(me.transform.position)}, {before - GM.Credits} credits less, only the knife {!bag.HasWeapon(Content.Crossbow)}");

            typeof(GameManager).GetProperty("Day").SetValue(GM, GM.DaysPerCycle);
            int had = GM.Credits, owed = GM.Quota;
            yield return Lever("pay_6", true);
            string report = string.Join(" | ", DaySummary.Lines.Select(l => $"{l.Label}: {l.Value}"));
            run.Pass("PayDay", GM.State == RunState.Orbit && GM.Cycle == 2 && GM.Day == 1 && GM.Credits == had - owed, $"{had} credits, {owed} due: {GM.Credits} left. {report}");
            yield return CloseReport("pay_6");
            yield return Real(1f);
            yield return Shot("pay_7_benefit");
            yield return Tap(Key.Enter);
            yield return Real(1f);
            run.Pass("PayDay", Benefits.Owned != 0 && !Benefits.OfferActive, "Enter takes the marked benefit");

            GM.AddEarnings(77); // a sale in orbit
            int credits = GM.Credits, day = GM.Day, cycle = GM.Cycle, benefits = Benefits.Owned;
            yield return Tap(Key.Escape);
            yield return Shot("pay_8_pause");
            for (int i = 0; i < 3; i++) yield return Tap(Key.DownArrow);
            yield return Tap(Key.Enter);
            yield return Real(4f);
            run.Pass("Leave", GM.State == RunState.Briefing, $"Esc, Main Menu: {GM.State}");
            yield return Tap(Key.Enter);
            yield return Real(0.6f);
            yield return Shot("pay_9_play");
            yield return Tap(Key.Enter);
            yield return Real(2.5f);
            yield return Shot("pay_10_again");
            run.Pass("Leave", GM.State == RunState.Orbit && GM.Credits == credits && GM.Day == day && GM.Cycle == cycle && Benefits.Owned == benefits,
                $"Play, Continue: {GM.State}, day {GM.Day} of cycle {GM.Cycle}, {GM.Credits} credits (had {credits})");
        }

        private static IEnumerator Tap(Key key)
        {
            KeysDown(key);
            yield return Real(0.12f);
            KeysDown();
            yield return Real(0.2f);
        }

        /// <summary>One cycle's launches, landings and reports as a player sees them. Day 1 ends with the buggy off its pad, day 2 with it parked
        /// and a body in its bed, day 3 is pay day with too little.</summary>
        private static IEnumerator DayEnds()
        {
            PlaytestCommands.KillAll();
            PlaytestCommands.Credits("180");
            Vector3 pad = BuggyPad.Centre;
            float up = Buggy.Instance.transform.position.y;

            MoveBuggy(new Vector3(pad.x + 1f, up + 0.2f, pad.z + 16f), Quaternion.identity);
            yield return TestRun.Wait(0.5f);
            yield return Lever("end_1", true);
            string report = string.Join(" | ", DaySummary.Lines.Select(l => $"{l.Label}: {l.Value}"));
            run.Pass("DayEnd", DaySummary.Showing && report.Contains("Left behind") && GM.State == RunState.Orbit && GM.Day == 2, $"day 1, buggy left out: {report}");
            yield return CloseReport("end_1");
            yield return Lever("end_1", false);
            Buggy b = Buggy.Instance;
            run.Pass("DayEnd", BuggyFleet.LastFee == 150 && GM.Credits == 30 && b != null && BuggyPad.Contains(b) && b.Fuel > 0.99f,
                $"next morning: fee {BuggyFleet.LastFee}, {GM.Credits} credits left, a new one on the pad with {b.Fuel:P0} fuel");
            run.Pass("DayEnd", HudView.CaptionsShown.Contains("requisitioned") && HudView.CaptionsShown.Contains("Day 2 of 3"), $"2 s after touchdown the screen says '{HudView.CaptionsShown}'");

            PlaytestCommands.KillAll();
            b.ApplyState(0.6f, 0.75f);
            yield return TestRun.Wait(2f);
            int hold = Carcass.Aboard().Count;
            Carcass fresh = Carcass.All.First(c => c != null && !c.Stowed && !GM.Ship.Contains(c.Trunk.bounds.center) && b.Bed.SeemsToHaveRoomFor(c));
            bool strapped = b.Bed.TryStrap(fresh);
            yield return TestRun.Wait(0.5f);
            yield return Lever("end_2", true);
            report = string.Join(" | ", DaySummary.Lines.Select(l => $"{l.Label}: {l.Value}"));
            run.Pass("DayEnd", DaySummary.Showing && !report.Contains("Left behind") && GM.Day == 3, $"day 2, buggy parked: {report}");
            yield return CloseReport("end_2");
            int aboard = Carcass.Aboard().Count;
            run.Pass("DayEnd", strapped && aboard == hold + 1, $"the body from its bed is in the hold ({hold} before, {aboard} now)");
            if (fresh != null)
            {
                Vector3 middle = fresh.Trunk.bounds.center;
                PlaytestCommands.TeleportTo(V(new Vector3(middle.x, GM.Ship.transform.position.y + 1.25f, middle.z) + GM.Ship.transform.forward * 2.2f));
                PlaytestCommands.LookAt(V(middle));
                yield return TestRun.Wait(0.5f);
                yield return Shot("end_2_hold");
            }
            yield return Lever("end_2", false);
            b = Buggy.Instance;
            run.Pass("DayEnd", BuggyFleet.LastFee == 150 && GM.Credits == 30 && Mathf.Abs(b.Fuel - 0.6f) < 0.03f && Mathf.Abs(b.Health - 0.75f) < 0.03f,
                $"it rode along: {b.Fuel:P0} fuel, {b.Health:P0} health, still {GM.Credits} credits");

            yield return Lever("end_3", true);
            yield return Real(1.5f);
            yield return Shot("end_3_over");
            run.Pass("DayEnd", GM.State == RunState.GameOver, $"pay day with {GM.Credits} of {GM.Quota}: {GM.State}, '{GM.GameOverReason}'");
            KeysDown(Key.Enter);
            yield return Real(0.1f);
            KeysDown();
            yield return Real(4f);
            yield return Shot("end_4_new");
            run.Pass("DayEnd", GM != null && GM.State == RunState.Orbit && GM.Day == 1 && GM.Cycle == 1 && GM.Credits == 0 && !BuggyFleet.Lost, $"Enter on 'New Contract': {GM.State}, day {GM.Day}, {GM.Credits} credits");
        }

        /// <summary>Pay day with too few credits. First the organs on the tray, a body in the hold and one on the parked buggy are worth more than
        /// what is missing; then there is nothing aboard.</summary>
        private static IEnumerator PayDays()
        {
            var day = typeof(GameManager).GetProperty("Day");
            for (int i = 0; i < 3; i++) GM.Spawner.SpawnAt(Content.Kiter, new Vector3(i * 4f - 4f, 0.1f, -14f), false, false, false, CreatureVariant.Normal);
            yield return Real(0.5f);
            foreach (Creature c in Creature.Alive.ToArray())
                if (c != null && !c.IsDead && c.Data == Content.Kiter && FlatDistance(c.transform.position, new Vector3(0f, 0f, -14f)) < 7f) KillFor(c, c.transform.position + Vector3.right);
            yield return Real(2f);
            List<Carcass> three = Carcass.All.Where(c => c != null && c.SpeciesId == Content.Kiter.displayName).Take(3).ToList();
            foreach (OrganInstance o in three[0].Organs) ShipStock.Add(o);
            UnityEngine.Object.Destroy(three[0].gameObject);
            bool aboard = three[1].SetDownAboard(), strapped = Buggy.Instance.Bed.TryStrap(three[2]);
            yield return Real(0.5f);
            int tray = ShipStock.TotalValue, first = three[1].ChuteValue, second = three[2].ChuteValue;
            day.SetValue(GM, GM.DaysPerCycle);
            int had = GM.Quota - tray - 1; // one credit more than the tray holds: exactly one body has to go too
            PlaytestCommands.Credits(had.ToString());
            run.Pass("PayDay", aboard && strapped && GM.HoldValue == tray + first && GM.PayDayShort == 0,
                $"{had} of {GM.Quota} credits, {tray} in organs, a body worth {first} in the hold {aboard} and one worth {second} on the buggy {strapped}: the hold is worth {GM.HoldValue}, short by {GM.PayDayShort}");
            yield return Lever("payday_1", true);
            string report = string.Join(" | ", DaySummary.Lines.Select(l => $"{l.Label}: {l.Value}"));
            int cheap = Mathf.Min(first, second), left = Carcass.Aboard().Count;
            run.Pass("PayDay", GM.State == RunState.Orbit && GM.Cycle == 2 && GM.Credits == cheap - 1 && ShipStock.TotalValue == 0 && left == 1 && report.Contains("Sold from the hold"),
                $"the hold covers it: cycle {GM.Cycle}, {GM.Credits} credits left, {ShipStock.TotalValue} in organs and {left} body still aboard. {report}");
            yield return CloseReport("payday_1");
            yield return Real(1.2f);
            if (Benefits.OfferActive) yield return Tap(Key.Enter);

            yield return Lever("payday_2", false);
            foreach (Carcass c in Carcass.Aboard()) UnityEngine.Object.Destroy(c.gameObject);
            day.SetValue(GM, GM.DaysPerCycle);
            LaunchLever lever = UnityEngine.Object.FindAnyObjectByType<LaunchLever>();
            PlaytestCommands.TeleportTo(V(lever.transform.position + lever.transform.forward * 1.4f + Vector3.up * 0.1f));
            PlaytestCommands.LookAt(V(lever.GetComponentInChildren<Collider>().bounds.center));
            yield return Real(0.8f);
            string says = HudView.PromptShown;
            yield return Shot("payday_2_lever");
            run.Pass("PayDay", says.Contains($"{GM.Quota - GM.Credits} credits short"), $"with {GM.Credits} of {GM.Quota} and an empty hold the lever says '{says}'");
            yield return Lever("payday_2", true);
            run.Pass("PayDay", GM.State == RunState.GameOver, $"launching anyway: {GM.State}, '{GM.GameOverReason}'");
        }

        /// <summary>The clock runs out while the player is busy: out in the buggy, with a body in the arms, at a half finished cut, in the store, dead.</summary>
        private static IEnumerator LastMinutes()
        {
            PlayerRefs me = GM.Player;
            PlayerInventory bag = me.Inventory;
            PlayerCarry carry = PlayerCarry.Of(me);
            int errors = 0;
            string firstError = "";
            void Listen(string text, string trace, LogType type)
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert && !text.Contains("kinematic")) return;
                if (errors++ == 0) firstError = text;
            }
            Application.logMessageReceived += Listen;
            string Lines() => string.Join(" | ", DaySummary.Lines.Select(l => $"{l.Label}: {l.Value}"));
            void Quiet(string when)
            {
                run.Pass("Console", errors == 0, $"{when}: {errors} errors {firstError}");
                errors = 0;
            }

            // Out in the buggy.
            PlaytestCommands.KillAll();
            PlaytestCommands.Credits("500");
            bag.TryAddHotbarItem(Content.Flashlight, 1);
            Vector3 pad = BuggyPad.Centre;
            MoveBuggy(new Vector3(pad.x + 2f, Buggy.Instance.transform.position.y + 0.3f, pad.z + 26f), Quaternion.identity);
            PlaytestCommands.TeleportTo(V(Buggy.Instance.transform.position + Vector3.right * 2.4f));
            yield return Real(0.5f);
            Buggy.Instance.GetComponent<BuggySeat>().Interact(me);
            yield return Real(0.5f);
            bool seated = Buggy.LocalSeated;
            yield return Midnight("late_1");
            run.Pass("Buggy", seated && DaySummary.Showing && !Buggy.LocalSeated && me.Health.IsAlive && GM.Ship.Contains(me.transform.position) && bag.CountItem(Content.Flashlight) == 0 && GM.Credits == 460, $"at the wheel {seated}, {GM.Credits} credits. {Lines()}");
            yield return CloseReport("late_1");
            run.Pass("Buggy", HudView.CaptionsShown.Contains("eclassified") && !Deeds.Has(Deed.FirstNightSurvived), $"no night survived {!Deeds.Has(Deed.FirstNightSurvived)}, then the screen says '{HudView.CaptionsShown}'");
            Quiet("in the buggy");

            // Aboard, a body in the arms.
            yield return Lever("late_2", false);
            PlaytestCommands.KillAll();
            yield return Real(1.5f);
            Carcass body = Carcass.All.First(c => c != null && !c.DragOnly && c.SpeciesId == Content.Kiter.displayName);
            PlaytestCommands.TeleportTo(V(GM.Ship.transform.TransformPoint(new Vector3(0f, 1.25f, -4f))));
            body.SetDownAboard();
            carry.Begin(body);
            yield return Real(1.2f);
            bool held = carry.Item == body;
            yield return Midnight("late_2");
            run.Pass("Arms", held && body != null && body.InHold, $"carried {held}, the body is aboard {body != null && body.InHold}, still in the arms {carry.Item == body}, {Carcass.Aboard().Count} in the hold. {Lines()}");
            yield return CloseReport("late_2");
            yield return Real(1f);
            run.Pass("Arms", Deeds.Has(Deed.FirstNightSurvived), $"home when the night ended: the night counts as survived, the screen says '{HudView.CaptionsShown}'");
            run.Pass("Arms", body != null && body.InHold && FlatDistance(body.Centre, me.transform.position) < 6f, $"after the report: aboard {body != null && body.InHold}, {(body != null ? FlatDistance(body.Centre, me.transform.position) : -1f):0.0} m from the player, in the arms {carry.Item == body} ({carry.EndReason})");
            Quiet("body in the arms");
            if (carry.Item != null) yield return Tap(Key.G);

            // At the table, the cut half done.
            yield return Lever("late_3", false);
            CutTable table = CutTable.Instance;
            bool put = table.Seated != null || table.TryPut(body);
            PlaytestCommands.TeleportTo(V(table.BodySpot + table.transform.forward * 1.5f + Vector3.down * 0.7f));
            yield return Real(0.6f);
            table.Interact(me);
            yield return Real(0.8f);
            CutView view = CutView.Current;
            for (float until = Time.time + 1.2f; view != null && Time.time < until;)
            {
                Pointer(view.Cam.WorldToScreenPoint(view.PointAt(view.Progress + 0.04f)), true);
                yield return null;
            }
            float cut = view != null ? view.Progress / view.Length : 0f;
            Pointer(new Vector2(400f, 300f), false);
            yield return Midnight("late_3");
            run.Pass("Cut", put && cut > 0.1f && cut < 1f && DaySummary.Showing && CutView.Current == null, $"on the table {put}, cut {cut:P0}, the view is closed {CutView.Current == null}. {Lines()}");
            yield return CloseReport("late_3");
            yield return Real(1.2f);
            if (Benefits.OfferActive) yield return Tap(Key.Enter);
            yield return Real(0.6f);
            run.Pass("Cut", table.Seated == body && !UIState.AnyMenuOpen && me.Camera.isActiveAndEnabled && me.Movement.enabled, $"in orbit: the body is on the table {table.Seated == body}, menus closed {!UIState.AnyMenuOpen}, own eyes {me.Camera.isActiveAndEnabled}, can walk {me.Movement.enabled}");
            PlaytestCommands.TeleportTo(V(table.BodySpot + table.transform.forward * 1.5f + Vector3.down * 0.7f));
            PlaytestCommands.LookAt(V(table.BodySpot));
            yield return Real(0.5f);
            yield return Shot("late_3_again");
            string says = HudView.PromptShown;
            yield return PressE();
            yield return Real(0.8f);
            run.Pass("Cut", CutView.Current != null, $"the screen says '{says}', E opens the cut again {CutView.Current != null}");
            if (CutView.Current != null) yield return Tap(Key.Escape);
            Quiet("at the table");

            // In the store.
            yield return Lever("late_4", false);
            Terminal desk = UnityEngine.Object.FindAnyObjectByType<Terminal>();
            PlaytestCommands.TeleportTo(V(desk.transform.position + desk.transform.forward * 1.5f + Vector3.up * 0.1f));
            PlaytestCommands.LookAt(V(desk.GetComponentInChildren<Collider>().bounds.center));
            yield return Real(0.6f);
            yield return PressE(true);
            bool shopping = UIState.TerminalOpen;
            int had = GM.Credits;
            yield return Midnight("late_4");
            run.Pass("Store", shopping && DaySummary.Showing, $"store open {shopping}. {Lines()}");
            yield return CloseReport("late_4");
            run.Pass("Store", GM.Credits == had, $"closing the report bought nothing: {had} credits before, {GM.Credits} now, store still open {UIState.TerminalOpen}");
            if (UIState.TerminalOpen) yield return Tap(Key.Escape);
            Quiet("in the store");

            // Dead on the planet: Enter ends the day.
            yield return Lever("late_5", false);
            had = GM.Credits;
            PlaytestCommands.TeleportTo("0,0.2,-20");
            yield return Real(0.5f);
            PlaytestCommands.Damage("1000");
            yield return Real(3f);
            yield return Shot("late_5_down");
            yield return Tap(Key.Enter);
            yield return Real(0.8f);
            run.Pass("Dead", ShipCinematic.Playing, "Enter launches the ship");
            yield return Flight("late_5");
            run.Pass("Dead", DaySummary.Showing && me.Health.IsAlive && GM.Ship.Contains(me.transform.position) && had - GM.Credits == Mathf.Min(had, GM.FullRespawnFee), $"{had - GM.Credits} credits less. {Lines()}");
            yield return CloseReport("late_5");
            Quiet("dead");
            Application.logMessageReceived -= Listen;
        }

        /// <summary>The clock reaches 04:00 by itself, then the flight and the report.</summary>
        private static IEnumerator Midnight(string name)
        {
            GM.DayCycle.SkipToLaunch(2.5f);
            float until = Time.realtimeSinceStartup + 8f;
            while (GM.State == RunState.Landed && Time.realtimeSinceStartup < until) yield return null;
            yield return Real(1.2f);
            bool outside = ShipCinematic.Playing && !GM.Player.Camera.enabled;
            run.Pass("Launch", GM.State == RunState.Orbit && outside, $"at 04:00 the ship goes: {GM.State}, seen from outside {outside}");
            yield return Flight(name);
        }

        private static IEnumerator Flight(string name)
        {
            yield return Shot(name + "_launch");
            float until = Time.realtimeSinceStartup + 12f;
            while (ShipCinematic.Playing && Time.realtimeSinceStartup < until) yield return null;
            yield return Real(2f);
            yield return Shot(name + "_report");
        }

        /// <summary>The launch lever with the real key, then the ship's flight and what the screen shows after it.</summary>
        private static IEnumerator Lever(string name, bool launch)
        {
            LaunchLever lever = UnityEngine.Object.FindAnyObjectByType<LaunchLever>();
            PlaytestCommands.TeleportTo(V(lever.transform.position + lever.transform.forward * 1.4f + Vector3.up * 0.1f));
            PlaytestCommands.LookAt(V(lever.GetComponentInChildren<Collider>().bounds.center));
            yield return Real(0.6f);
            yield return PressE();
            yield return Real(1.6f);
            run.Pass("DayEnd", ShipCinematic.Playing || GM.State == RunState.GameOver, $"holding E at the lever {(launch ? "launches" : "lands")}");
            yield return Shot(name + (launch ? "_launch" : "_land"));
            float until = Time.realtimeSinceStartup + 12f;
            while (ShipCinematic.Playing && Time.realtimeSinceStartup < until) yield return null;
            yield return Real(2f);
            yield return Shot(name + (launch ? "_report" : "_morning"));
        }

        private static IEnumerator CloseReport(string name)
        {
            KeysDown(Key.Space);
            yield return Real(0.1f);
            KeysDown();
            yield return Real(1f);
            run.Pass("DayEnd", !DaySummary.Showing, "Space closes the report");
            yield return Shot(name + "_orbit");
        }

        private static IEnumerator Real(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>Aboard, whatever the crosshair is right on is what answers E: the pet (from all round, wherever it walks) and every station.</summary>
        private static IEnumerator Aims()
        {
            PlayerRefs me = GM.Player;
            Transform ship = GM.Ship.transform;
            Interactable[] aboard = Interactable.All.Where(i => i != null && i.isActiveAndEnabled && GM.Ship.Contains(i.transform.position)).ToArray();
            foreach (Interactable it in aboard)
            {
                Collider[] parts = it.GetComponentsInChildren<Collider>().Where(c => c.enabled).ToArray();
                if (parts.Length == 0) continue;
                int tried = 0, right = 0;
                var instead = new List<string>();
                for (int i = 0; i < 24; i++)
                {
                    Vector3 at = parts[i % parts.Length].bounds.center; // again each time: the pet walks about
                    Vector3 stand = at + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (1.1f + i / 8 * 0.55f);
                    stand.y = ship.position.y + 1.25f;
                    if (!GM.Ship.Contains(stand) || Physics.CheckCapsule(stand + Vector3.up * 0.45f, stand + Vector3.up * 1.4f, 0.36f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    PlaytestCommands.TeleportTo(V(stand));
                    PlaytestCommands.LookAt(V(at));
                    yield return TestRun.Wait(0.12f);
                    at = parts[i % parts.Length].bounds.center;
                    PlaytestCommands.LookAt(V(at));
                    yield return null;
                    yield return null;
                    // Only where the crosshair really is on it, with nothing in front.
                    var view = new Ray(me.Camera.transform.position, me.Camera.transform.forward);
                    float solid = Physics.Raycast(view, out RaycastHit wall, 3.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? wall.distance : 3.4f;
                    bool on = parts.Any(p => p.Raycast(view, out RaycastHit h, 3.4f) && h.distance <= solid + 0.01f);
                    if (!on) continue;
                    tried++;
                    if (me.Interactor.Target == it) right++;
                    else instead.Add(me.Interactor.Target != null ? me.Interactor.Target.name : "nothing");
                }
                if (tried == 0) run.Add($"info  {it.name}: nowhere to stand with a clear view of its middle");
                else run.Pass("Aim", right == tried, $"{it.name} ({it.GetType().Name}): {right} of {tried} looks find it{(instead.Count > 0 ? ", instead: " + string.Join(", ", instead.Distinct()) : "")}");
            }
        }

        /// <summary>The parked buggy is a ton of steel: walking into it, from any side, must not shove it about.</summary>
        private static IEnumerator Pushes()
        {
            Buggy buggy = Buggy.Instance;
            var moved = new List<string>();
            float worst = 0f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 open = WorldBuilder.ShipCenter + Vector3.forward * 45f;
                open.y = Land.Height(open.x, open.z) + 0.6f;
                MoveBuggy(open, Quaternion.identity);
                yield return TestRun.Wait(2f);
                Vector3 from = buggy.transform.position;
                Vector3 stand = from + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 6f;
                PlaytestCommands.TeleportTo(V(new Vector3(stand.x, Land.Height(stand.x, stand.z) + 0.1f, stand.z)));
                yield return TestRun.Wait(0.3f);
                yield return WalkTo(from, 0.3f, null, 5f);
                float d = FlatDistance(from, buggy.transform.position);
                worst = Mathf.Max(worst, d);
                moved.Add($"{(i == 0 ? "front" : i == 1 ? "right" : i == 2 ? "tail" : "left")} {d:0.00} m");
            }
            run.Pass("Push", worst < 0.3f, "walking into the parked buggy for 5 s moves it: " + string.Join(", ", moved));
        }

        /// <summary>Bodies carried up to the parked buggy from all round it: the moment the prompt offers the bed, and a moment later, E must load it.</summary>
        private static IEnumerator Beds(int count)
        {
            PlayerCarry carry = PlayerCarry.Of(GM.Player);
            Buggy buggy = Buggy.Instance;
            if (!FindLane(10f, out Vector3 open)) { run.Pass("Bed", false, "no clear spot"); yield break; }
            MoveBuggy(open, Quaternion.identity);
            yield return TestRun.Wait(1f);
            int loaded = 0;
            for (int i = 0; i < count; i++)
            {
                PlaytestCommands.KillAll();
                Carcass.DestroyAll();
                yield return TestRun.Wait(0.2f);
                MoveBuggy(open, Quaternion.identity);
                yield return TestRun.Wait(0.8f);
                float side = i * 360f / count; // from all round, the cab and the hood too
                Vector3 from = buggy.Bed.Middle + Quaternion.Euler(0f, side, 0f) * Vector3.forward * 7f;
                from.y = Land.Height(from.x, from.z) + 0.1f;
                Creature k = GM.Spawner.SpawnAt(i % 2 == 0 ? Content.Kiter : Content.Scuttler, from, false, false, false, CreatureVariant.Normal);
                if (k == null) { run.Add($"info  {i}: nothing spawned at {from}"); continue; }
                KillFor(k, k.transform.position + UnityEngine.Random.onUnitSphere * 3f);
                yield return TestRun.Wait(0.6f);
                Carcass c = Carcass.All.Last();
                PlaytestCommands.TeleportTo(V(from));
                carry.Begin(c);
                yield return TestRun.Wait(0.4f);
                yield return WalkTo(buggy.Bed.Middle, 0.5f, () => carry.Place == CarryPlace.Buggy, 8f);
                bool offered = carry.Place == CarryPlace.Buggy;
                if (i % 3 != 0) yield return TestRun.Wait(0.35f); // a person reads the prompt first
                if (i % 3 == 2) // the buggy settles or rolls a little meanwhile
                {
                    Vector3 away = buggy.Bed.Middle - GM.Player.transform.position;
                    away.y = 0f;
                    MoveBuggy(buggy.transform.position + away.normalized * 0.25f, buggy.transform.rotation);
                    yield return TestRun.Wait(0.1f);
                }
                CarryPlace pressed = carry.Place;
                Vector3 stood = buggy.transform.InverseTransformPoint(GM.Player.transform.position);
                yield return PressE(true);
                bool climbed = Buggy.LocalSeated;
                if (climbed) buggy.Exit(Buggy.LocalSeat);
                if (c.Stowed && !climbed) loaded++;
                else run.Add($"info  {i} from {side:0}: offered {offered}, at the press {pressed}, strapped {c.Stowed}, climbed in {climbed}, lost because '{carry.EndReason}', player at {stood}");
            }
            run.Pass("Bed", loaded == count, $"{loaded} of {count} bodies strapped down at the first press");
        }

        private static IEnumerator Shot(string name)
        {
            string dir = Path.Combine(Application.dataPath, "../ClaudeBridge/screenshots");
            Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"loop_{name}.png"));
            yield return Real(0.4f); // (the pause menu stops game time)
        }

        private static void Pointer(Vector2 at, bool down)
        {
            var state = new MouseState { position = at };
            InputSystem.QueueStateEvent(Mouse.current, down ? state.WithButton(MouseButton.Left) : state);
        }

        private static void KeysDown(params Key[] keys) => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
        private static void KeyE(bool down)
        {
            if (down) KeysDown(Key.E);
            else KeysDown();
        }

        /// <summary>E, for as long as the prompt asks (a tap when it doesn't).</summary>
        private static IEnumerator PressE(bool tap = false)
        {
            float hold = tap ? 0f : GM.Player.Interactor.Info.HoldSeconds;
            KeyE(true);
            yield return TestRun.Wait(hold + 0.12f);
            KeyE(false);
            yield return TestRun.Wait(0.4f);
        }

        /// <summary>The direction nearest to <paramref name="want"/> with room for the buggy: a driver steers round rocks.</summary>
        private static Vector3 ClearWay(Buggy b, Vector3 want, float length)
        {
            Vector3 from = b.transform.position + Vector3.up * 1.4f;
            foreach (float turn in new[] { 0f, 12f, -12f, 25f, -25f, 40f, -40f, 60f, -60f, 85f, -85f })
            {
                Vector3 dir = Quaternion.Euler(0f, turn, 0f) * want;
                bool free = Physics.SphereCastAll(from, 1.3f, dir, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).All(h =>
                    h.rigidbody != null || h.collider.name.StartsWith("Chunk_") || h.collider.transform.IsChildOf(b.transform)
                    || h.collider.bounds.max.y - Land.Height(h.collider.bounds.center.x, h.collider.bounds.center.z) < 0.45f);
                if (free) return dir;
            }
            return want;
        }

        /// <summary>How often the last drive had to back out of something.</summary>
        private static int backedOut;

        /// <summary>Drives there with the real keys (W, A, S, D, then Space), round whatever stands in the way; backs up when it stands still.</summary>
        private static IEnumerator DriveTo(Vector3 to, float within, float seconds = 45f)
        {
            Buggy b = Buggy.Instance;
            float until = Time.time + seconds, slowSince = Time.time;
            backedOut = 0;
            while (Time.time < until && Buggy.LocalIsDriver && FlatDistance(b.transform.position, to) > within)
            {
                Vector3 way = Vector3.ProjectOnPlane(to - b.transform.position, Vector3.up);
                Vector3 ahead = Vector3.ProjectOnPlane(b.transform.forward, Vector3.up);
                float turn = Vector3.SignedAngle(ahead, ClearWay(b, way.normalized, Mathf.Min(14f, way.magnitude)), Vector3.up);
                float want = Mathf.Abs(turn) > 40f ? 5f : Mathf.Min(13f, 3f + (way.magnitude - within) * 0.5f);
                var keys = new List<Key>();
                if (b.ForwardSpeed < want) keys.Add(Key.W);
                else if (b.ForwardSpeed > want + 1.5f) keys.Add(Key.S);
                if (turn > 5f) keys.Add(Key.D);
                else if (turn < -5f) keys.Add(Key.A);
                KeysDown(keys.ToArray());
                if (Mathf.Abs(b.ForwardSpeed) > 1.5f) slowSince = Time.time;
                else if (Time.time - slowSince > 1.5f)
                {
                    backedOut++;
                    string near = string.Join(", ", Physics.OverlapSphere(b.transform.position + b.transform.forward * 2.2f + Vector3.up * 0.8f, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        .Where(c => !c.transform.IsChildOf(b.transform)).Select(c => $"{c.name} of {c.transform.root.name} at {c.bounds.center}").Distinct().Take(6));
                    run.Add($"info  the buggy stands still at {b.transform.position}, tilt {b.Tilt:0}; in front of it: {near}");
                    yield return Shot("stuck");
                    KeysDown(Key.S, turn > 0f ? Key.A : Key.D);
                    yield return TestRun.Wait(1.8f);
                    slowSince = Time.time;
                }
                yield return null;
            }
            KeysDown(Key.Space);
            until = Time.time + 4f;
            while (Time.time < until && b.Body.linearVelocity.magnitude > 0.3f) yield return null;
            KeysDown();
            yield return TestRun.Wait(0.3f);
        }

        private static string V(Vector3 v) => FormattableString.Invariant($"{v.x},{v.y},{v.z}");
        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Walks there with the real movement; stops early once <paramref name="arrived"/> is true.</summary>
        private static IEnumerator WalkTo(Vector3 to, float within, Func<bool> arrived = null, float seconds = 40f)
        {
            PlayerMovement mv = GM.Player.Movement;
            float until = Time.time + seconds;
            while (Time.time < until && FlatDistance(GM.Player.transform.position, to) > within && !(arrived != null && arrived()))
            {
                PlaytestCommands.LookAt(V(new Vector3(to.x, GM.Player.Camera.transform.position.y - 0.25f, to.z)));
                mv.TestMoveInput = new Vector2(0f, 1f);
                yield return null;
            }
            mv.TestMoveInput = null;
        }

        private static void MoveBuggy(Vector3 to, Quaternion turn)
        {
            Buggy b = Buggy.Instance;
            b.Body.position = to;
            b.Body.rotation = turn;
            b.transform.SetPositionAndRotation(to, turn);
            b.Body.linearVelocity = b.Body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private static void KillFor(Creature c, Vector3 from) =>
            c.TakeHit(new HitInfo { Damage = 9999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up, Direction = (c.transform.position - from).normalized });

        /// <summary>The first hunt, and what the objective line tells a new crew on the way: every step, in the right order.</summary>
        private static IEnumerator Loop()
        {
            var said = new List<string>();
            IEnumerator hunt = Played();
            while (hunt.MoveNext())
            {
                string line = HudView.Objective(GM, GM.Player);
                if (said.Count == 0 || said[said.Count - 1] != line) said.Add(line);
                yield return hunt.Current;
            }
            string[] steps =
            {
                "Sneak up", "Get the body home", "Load the body", "Load it onto", "Drive the body home", "Take it from the buggy",
                "Carry it up the ramp", "Put it on the cutting table", "Cut it open", "Sell the organs", "Meet the quota"
            };
            int next = 0;
            foreach (string line in said) if (next < steps.Length && line.StartsWith(steps[next])) next++;
            run.Pass("Guide", next == steps.Length, $"{(next == steps.Length ? "every step was told in time" : $"never said '{steps[next]}'")}: {string.Join(" > ", said)}");
        }

        private static IEnumerator Played()
        {
            PlayerRefs me = GM.Player;
            Buggy buggy = Buggy.Instance;
            run.Pass("Buggy", buggy != null && BuggyPad.Contains(buggy.transform.position) && buggy.Fuel > 0.99f, $"day {GM.Day}: on the pad {buggy != null}, fuel {(buggy != null ? buggy.Fuel : 0f):0.00}");
            if (buggy == null) yield break;
            Vector3 pad = buggy.transform.position;
            Quaternion padTurn = buggy.transform.rotation;

            // 1. The herd.
            PlaytestCommands.TeleportTo("0,0.2,-35");
            Creature prey = Creature.Alive.Where(c => c != null && !c.IsDead && c.Data == Content.Kiter).OrderBy(c => FlatDistance(c.transform.position, me.transform.position)).FirstOrDefault();
            if (prey == null) { run.Pass("Herd", false, "no Kiter anywhere"); yield break; }
            float walk = FlatDistance(prey.transform.position, me.transform.position);
            PlaytestCommands.LookAt(V(prey.transform.position + Vector3.up));
            yield return TestRun.Wait(1f);
            yield return Shot("1_herd");
            Vector3 eye = me.Camera.transform.position;
            List<Creature> near = Creature.Alive.Where(c => c != null && !c.IsDead && c.Data == Content.Kiter && FlatDistance(c.transform.position, me.transform.position) < 90f).ToList();
            int inSight = near.Count(c => !Physics.Linecast(eye, c.transform.position + Vector3.up * 1.4f, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<Creature>() != null);
            run.Pass("Herd", walk < 70f && inSight >= 2, $"nearest Kiter {walk:0} m from the foot of the ramp ({walk / 5.5f:0} s on foot); {inSight} of the {near.Count} within 90 m are in sight");

            // 2. The kill.
            Vector3 at = prey.transform.position;
            PlaytestCommands.TeleportTo(V(at + (me.transform.position - at).normalized * 3.5f + Vector3.up * 0.5f));
            KillFor(prey, me.transform.position);
            yield return TestRun.Wait(3f);
            Carcass body = Carcass.All.Last();
            PlaytestCommands.LookAt(V(body.transform.position));
            yield return Shot("2_kill");
            float height = Up(body);
            run.Pass("Falls", height < 0.7f, $"3 s after the kill the trunk lies {height:0.00} m up");

            // 3. Out to it in the buggy, from the foot of the ramp.
            at = Seen(body);
            PlaytestCommands.TeleportTo("0,0.2,-35");
            BuggySeat door = buggy.GetComponent<BuggySeat>();
            float started = Time.time;
            yield return WalkTo(buggy.transform.position, 1f, () => me.Interactor.Target == door, 12f);
            string says = me.Interactor.Target == door ? me.Interactor.Info.Action : "nothing";
            yield return PressE();
            run.Pass("Get in", Buggy.LocalIsDriver, $"at the buggy it says '{says}', at the wheel {Buggy.LocalIsDriver} after {Time.time - started:0.0} s from the ramp");
            if (!Buggy.LocalIsDriver) yield break;
            // It pulls up next to the body, the bed beside it.
            Vector3 course = Vector3.ProjectOnPlane(at - pad, Vector3.up).normalized;
            started = Time.time;
            bool pictured = false;
            Vector3 stop = at + Vector3.Cross(Vector3.up, course) * 4f + course * 3f;
            IEnumerator drive = DriveTo(stop, 2f);
            while (drive.MoveNext())
            {
                if (!pictured && Time.time - started > 2.5f) { pictured = true; ScreenCapture.CaptureScreenshot(Path.Combine(Application.dataPath, "../ClaudeBridge/screenshots/loop_3a_drive.png")); }
                yield return drive.Current;
            }
            float took = Time.time - started;
            bool beams = buggy.GetComponent<BuggyHeadlights>().On;
            yield return PressE(true);
            run.Pass("Headlights", beams && !buggy.GetComponent<BuggyHeadlights>().On, $"at {GM.DayCycle.Phase}: on at the wheel {beams}, off after getting out {!buggy.GetComponent<BuggyHeadlights>().On}");
            float away = FlatDistance(buggy.transform.position, at);
            run.Pass("Drive out", !Buggy.LocalSeated && away < 9f && buggy.Health > 0.6f,
                $"{FlatDistance(pad, at):0} m in {took:0.0} s, backed out {backedOut} times, stands {away:0.0} m from the body, on foot {!Buggy.LocalSeated}, hull {buggy.Health:0.00} {buggy.LastImpact}, fuel {buggy.Fuel:0.00}");

            // 4. Into the bed.
            PlayerCarry carry = PlayerCarry.Of(me);
            started = Time.time;
            yield return WalkTo(Seen(body), 1.2f, () => me.Interactor.Target == body);
            PlaytestCommands.LookAt(V(Seen(body)));
            yield return TestRun.Wait(0.2f);
            says = me.Interactor.Target == body ? me.Interactor.Info.Action : "nothing";
            yield return PressE();
            bool lifted = carry.Item == body;
            Vector3 flank = buggy.transform.right * (Vector3.Dot(me.transform.position - buggy.transform.position, buggy.transform.right) > 0f ? 2.8f : -2.8f);
            yield return WalkTo(buggy.Bed.Middle + flank, 0.8f, () => carry.Place == CarryPlace.Buggy, 15f);
            yield return WalkTo(buggy.Bed.Middle, 0.5f, () => carry.Place == CarryPlace.Buggy, 10f);
            bool offered = carry.Place == CarryPlace.Buggy;
            yield return Shot("3_load");
            yield return PressE(true);
            run.Pass("Load", lifted && offered && body.Stowed, $"at the body it says '{says}', in hands {lifted}, bed offered {offered}, strapped {body.Stowed}, {Time.time - started:0.0} s from the wheel to a loaded bed");
            yield return Shot("3b_loaded");

            // 5. Home: a tap gets in, the drive, a tap gets out.
            started = Time.time;
            yield return WalkTo(buggy.transform.position, 1f, () => me.Interactor.Target == door, 8f);
            yield return null;
            says = HudView.PromptShown;
            yield return PressE(true);
            bool wheel = Buggy.LocalIsDriver;
            yield return DriveTo(pad, 1.5f);
            took = Time.time - started;
            yield return PressE(true);
            run.Pass("Drive home", wheel && !Buggy.LocalSeated && body.Stowed && BuggyPad.Contains(buggy) && buggy.Health > 0.6f,
                $"at the loaded buggy it says '{says}', at the wheel {wheel}, on the pad {BuggyPad.Contains(buggy)} after {took:0.0} s, backed out {backedOut} times, body still strapped {body.Stowed}, hull {buggy.Health:0.00} {buggy.LastImpact}, fuel {buggy.Fuel:0.00}");
            if (!wheel) MoveBuggy(pad + Vector3.up * 0.3f, padTurn);

            // 6. Out of the bed and onto the table.
            started = Time.time;
            flank = buggy.transform.right * (Vector3.Dot(me.transform.position - buggy.transform.position, buggy.transform.right) > 0f ? 2.4f : -2.4f);
            bool Offers() => me.Interactor.Target != null && me.Interactor.Info.Action == "Hold E: Take out";
            yield return WalkTo(buggy.Bed.Middle + flank, 0.6f, Offers, 10f);
            PlaytestCommands.LookAt(V(body.transform.position));
            yield return TestRun.Wait(0.4f);
            string atBed = HudView.PromptShown;
            yield return Shot("4_bed");
            bool takes = Offers();
            yield return PressE();
            run.Pass("Unload", takes && atBed.Contains("Tap E: Drive") && carry.Item == body, $"at the bed the screen says '{atBed}', in hands {carry.Item == body}");
            CutTable table = CutTable.Instance;
            if (me.transform.position.x > buggy.transform.position.x) yield return WalkTo(buggy.Bed.Middle - buggy.transform.forward * 4f, 1f, null, 8f); // round the tail
            yield return WalkTo(new Vector3(1.5f, 0f, -33.5f), 0.8f, null, 12f);
            yield return WalkTo(new Vector3(0f, 0f, -36.5f), 0.8f, null, 8f);
            yield return WalkTo(new Vector3(0f, 0f, table.BodySpot.z + 1f), 0.6f, () => carry.Place == CarryPlace.Table);
            yield return WalkTo(table.BodySpot, 1.4f, () => carry.Place == CarryPlace.Table, 10f);
            offered = carry.Place == CarryPlace.Table;
            PlaytestCommands.LookAt(V(table.BodySpot));
            yield return Shot("5_table");
            run.Pass("Reach", PlayerCarry.LocalActive && offered, $"carrying {PlayerCarry.LocalActive} ({carry.EndReason}), table offered {offered}, player at {me.transform.position}");
            // With the real key, held a moment as a person does: it must not lift the body off again.
            KeyE(true);
            yield return TestRun.Wait(0.35f);
            KeyE(false);
            yield return TestRun.Wait(0.8f);
            Vector3 lay = body.transform.position;
            yield return Shot("6_onTable");
            yield return TestRun.Wait(2f);
            float gap = body.Trunk.bounds.min.y - table.BodySpot.y;
            run.Pass("Lies flat", Mathf.Abs(gap) < 0.03f, $"trunk {gap * 100f:0.0} cm above the table top");
            run.Pass("Table", table.Seated == body && (body.transform.position - lay).magnitude < 0.001f, $"seated {table.Seated == body}, moved {(body.transform.position - lay).magnitude * 100f:0.0} cm in 2 s, {Time.time - started - 5.2f:0.0} s from bed to table");
            run.Pass("Table", HudView.PromptShown.Contains("Cut open") && HudView.PromptShown.Contains("Lift it off"), $"at the table the screen says '{HudView.PromptShown}'");

            // 7. The cut.
            table.Interact(me);
            yield return TestRun.Wait(1f);
            CutView view = CutView.Current;
            if (view == null) { run.Pass("Cut", false, "the view did not open"); yield break; }
            yield return Shot("7_cut");
            // With the real mouse: the button held, the pointer led along the line.
            view.HoldReveal = true;
            bool half = false;
            float until = Time.time + 20f;
            while (Time.time < until && ShipStock.Count == 0)
            {
                if (view.SeamDone) // the pulls are scripted
                {
                    view.ScriptedOffset = 0f;
                    view.SpeedScale = 3f;
                    Pointer(Vector2.zero, false);
                    yield return null;
                    continue;
                }
                int stroke = view.Stroke;
                Vector3 aim = view.Cam.WorldToScreenPoint(view.PointAt(view.Progress + 0.04f));
                Pointer(aim, true);
                yield return null;
                if (view.Stroke != stroke) { Pointer(aim, false); yield return null; yield return null; }
                if (!half && view.Progress > view.Length * 0.55f) { half = true; yield return Shot("8_halfway"); }
            }
            Pointer(Vector2.zero, false);
            run.Pass("Mouse", view.Progress >= view.Length - 0.03f && view.NickedMask == 0, $"cut {view.Progress:0.00} of {view.Length:0.00} m with the mouse in {20f - (until - Time.time):0.0} s, slips {view.Slips}, nicked {view.NickedMask}");
            yield return TestRun.Wait(3f);
            yield return Shot("9_organs");
            view.HoldReveal = false;
            yield return TestRun.Wait(2.5f);
            run.Pass("Cut", view == null && table.Seated == null && ShipStock.Count > 0, $"{ShipStock.Count} organs in the tray worth {ShipStock.TotalValue}, table free {table.Seated == null}");

            // 8. The sale: the organs, and a second body whole.
            Transform chute = DepositChute.Instance.transform;
            Vector3 front = chute.TransformPoint(new Vector3(0f, 0f, 2.4f));
            yield return WalkTo(front, 0.5f, null, 12f);
            PlaytestCommands.LookAt(V(chute.position + Vector3.up));
            yield return TestRun.Wait(0.4f);
            string prompt = me.Interactor.Target != null ? me.Interactor.Info.Action : "nothing";
            int credits = GM.Credits, stock = ShipStock.TotalValue;
            KeyE(true);
            yield return TestRun.Wait(1.5f);
            KeyE(false);
            run.Pass("Sell", GM.Credits == credits + stock && ShipStock.TotalValue == 0, $"at the chute it says '{prompt}': credits {credits} -> {GM.Credits} for organs worth {stock}");
            yield return Shot("10_sold");
            Creature second = GM.Spawner.SpawnAt(Content.Scuttler, new Vector3(0f, 0.1f, -28f), false, false, false, CreatureVariant.Normal);
            KillFor(second, second.transform.position + Vector3.right);
            yield return TestRun.Wait(1f);
            body = Carcass.All.Last();
            PlaytestCommands.TeleportTo("0,0.1,-30");
            carry.Begin(body);
            yield return TestRun.Wait(0.5f);
            yield return WalkTo(new Vector3(0f, 0f, -36.5f), 0.8f);
            yield return WalkTo(front, 0.5f, () => carry.Place == CarryPlace.Chute, 10f);
            offered = carry.Place == CarryPlace.Chute;
            string action = carry.PlaceAction;
            credits = GM.Credits;
            int worth = body.ChuteValue;
            KeyE(true);
            yield return TestRun.Wait(0.3f);
            KeyE(false);
            yield return TestRun.Wait(0.5f);
            run.Pass("Sell whole", offered && body == null && GM.Credits == credits + worth, $"with a body in the arms it says '{action}': gone {body == null}, credits {credits} -> {GM.Credits}");
        }

        private static IEnumerator Tables(int count)
        {
            CutTable table = CutTable.Instance;
            PlayerCarry carry = PlayerCarry.Of(GM.Player);
            int seated = 0;
            var spots = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                PlaytestCommands.KillAll();
                Carcass.DestroyAll();
                yield return TestRun.Wait(0.2f);
                Data.CreatureData kind = i % 3 == 0 ? Content.Chameleon : i % 3 == 1 ? Content.Kiter : Content.Scuttler;
                Creature k = GM.Spawner.SpawnAt(kind, new Vector3(0f, 0.1f, -28f), false, false, false, CreatureVariant.Normal);
                KillFor(k, k.transform.position + UnityEngine.Random.onUnitSphere * 3f);
                yield return TestRun.Wait(UnityEngine.Random.Range(0.3f, 1.5f));
                Carcass c = Carcass.All.Last();
                PlaytestCommands.TeleportTo("0,0.1,-30");
                carry.Begin(c);
                yield return TestRun.Wait(0.5f);
                yield return WalkTo(new Vector3(0f, 0f, -36.5f), 0.8f);
                yield return WalkTo(new Vector3(0f, 0f, table.BodySpot.z + 1f), 0.6f, () => carry.Place == CarryPlace.Table);
                yield return WalkTo(table.BodySpot, 1.4f, () => carry.Place == CarryPlace.Table, 8f);
                bool offered = carry.Place == CarryPlace.Table;
                yield return PressE(true);
                yield return TestRun.Wait(0.2f);
                bool on = table.Seated == c;
                if (on) seated++;
                else run.Add($"info  {i} {kind.displayName}: offered {offered}, lost because '{carry.EndReason}', player {GM.Player.transform.position}, body {c.transform.position}");
                if (on) spots.Add(table.transform.InverseTransformPoint(c.Trunk.bounds.center));
                if (on && i < 3) { PlaytestCommands.LookAt(V(table.BodySpot)); yield return Shot("lie_" + kind.displayName); }
            }
            run.Pass("Table", seated == count, $"{seated} of {count} bodies on the table at the first press; trunk middles within {(spots.Count > 0 ? spots.Max(s => (s - spots[0]).magnitude) * 100f : -1f):0} cm of each other");
        }
    }
}
