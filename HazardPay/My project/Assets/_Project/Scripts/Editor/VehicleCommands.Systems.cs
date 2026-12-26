using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEditor;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for the buggy's systems (T4: fuel, damage, roadkill, noise, cargo, launch, issue).
    ///   exec HazardPay.EditorTools.VehicleCommands.SystemsRun all      (play mode; BeginAndLand first)
    ///   exec HazardPay.EditorTools.VehicleCommands.SystemsReport
    /// Single tests: Fuel | Wreck | Noise | Cargo | Rays (instant, private arena) and Pump | Ram | Bite | Service | Launch | Issue (real world, take seconds).
    ///   exec HazardPay.EditorTools.VehicleCommands.Issue     issues the buggy now (test hook) and parks it by the ramp.
    /// </summary>
    public static partial class VehicleCommands
    {
        private static readonly List<string> sysResults = new List<string>();
        private static IEnumerator sysRoutine;
        private static bool sysRunning;
        private static float sysDeadline;

        /// <summary>Test hook: the company issues the buggy right now and it waits by the ramp (the landed ship only).</summary>
        public static string Issue()
        {
            if (GM == null) return "error: not in Play mode";
            BuggyFleet.Issue(GM);
            if (GM.State == RunState.Landed) BuggyFleet.OnLand(GM);
            Buggy b = Buggy.Instance;
            return b != null ? $"buggy issued at {b.transform.position}, fuel {b.Fuel:0.00}, health {b.Health:0.00}" : "issued; it spawns at the next landing";
        }

        public static string SystemsRun(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            sysResults.Clear();
            bool all = string.IsNullOrEmpty(which) || which == "all";
            if (all || which == "Fuel") sysResults.Add(Fuel());
            if (all || which == "Wreck") sysResults.Add(Wreck());
            if (all || which == "Noise") sysResults.Add(NoiseTest());
            if (all || which == "Cargo") sysResults.Add(Cargo());
            if (all || which == "Rays") sysResults.Add(Rays());
            if (all || which == "Tow") sysResults.Add(Tow());
            if (all || which == "Snap") sysResults.Add(Snap());
            var live = new List<IEnumerator>();
            if (all || which == "Issue") live.Add(IssueTest());
            if (all || which == "Pump") live.Add(PumpTest());
            if (all || which == "Service") live.Add(ServiceTest());
            if (all || which == "Pad") live.Add(PadTest());
            if (all || which == "Ram") live.Add(RamTest());
            if (all || which == "Bite") live.Add(BiteTest());
            if (all || which == "Launch") live.Add(LaunchTest());
            if (all || which == "Hook") live.Add(HookTest());
            if (all || which == "TowWear") live.Add(TowWearTest());
            if (all || which == "IssueTiming") live.Add(IssueTimingTest());
            sysRoutine = SysChain(live);
            sysRunning = live.Count > 0;
            sysDeadline = Time.realtimeSinceStartup + 420f;
            EditorApplication.update -= SysTick;
            if (sysRunning) EditorApplication.update += SysTick;
            return "started (VehicleCommands.SystemsReport)\n" + string.Join("\n", sysResults);
        }

        public static string SystemsReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine(sysRunning ? "running..." : "done");
            foreach (string r in sysResults) sb.AppendLine(r);
            return sb.ToString();
        }

        // ---------- instant tests in the private arena ----------

        /// <summary>Burn rates, the engine cutting out, weak steering.</summary>
        public static string Fuel()
        {
            var sb = new StringBuilder();
            using var arena = new Arena();
            Vector3 start = ArenaCentre + new Vector3(0f, 0f, -250f);

            Buggy b = Fresh(start);
            b.ApplyState(1f, 1f);
            for (int i = 0; i < 1500; i++) { b.SetInput(1f, 0f, 0f, false); Tick(b); } // 30 s at full throttle
            float full = 1f - b.Fuel;
            bool okFull = full > 0.095f && full < 0.105f;

            b = Fresh(start);
            b.ApplyState(1f, 1f);
            for (int i = 0; i < 1500; i++) { b.SetInput(0f, 0f, 0f, false); Tick(b); } // 30 s idling
            float idle = 1f - b.Fuel;
            bool okIdle = idle > 0.0115f && idle < 0.0135f;

            b = Fresh(start);
            b.ApplyState(0.002f, 1f);
            float vCut = -1f;
            for (int i = 0; i < 700; i++)
            {
                b.SetInput(1f, 0f, 0f, false);
                Tick(b);
                if (vCut < 0f && b.OutOfFuel) vCut = b.ForwardSpeed;
            }
            float vEnd = b.ForwardSpeed;
            bool okCut = b.OutOfFuel && !b.EngineRunning && vCut > 0f && vEnd <= vCut + 0.2f;
            b.SetInput(0f, 1f, 0f, false);
            for (int i = 0; i < 80; i++) Tick(b);
            bool okSteer = b.SteerAngle > 1f && b.SteerAngle < 14f; // 32 deg * 0.4 at most

            sb.AppendLine($"{Pass(okFull)} full throttle burns {full:0.0000} of a tank in 30 s (0.1 = 5 min tank)");
            sb.AppendLine($"{Pass(okIdle)} idle burns {idle:0.0000} in 30 s (0.0125 = one eighth)");
            sb.AppendLine($"{Pass(okCut)} at 0 fuel the engine cuts: speed {vCut:0.0} -> {vEnd:0.0} m/s under full throttle (coasts, no push)");
            sb.Append($"{Pass(okSteer)} steering still works but weakly: lock {b.SteerAngle:0.0} deg (normal 32)");
            return sb.ToString();
        }

        /// <summary>Terrain hits, damage below 0.3, wrecked, repaired.</summary>
        public static string Wreck()
        {
            var sb = new StringBuilder();
            using var arena = new Arena();
            Vector3 start = ArenaCentre + new Vector3(0f, 0f, -250f);

            // A wall at 12 m/s (above 9: light damage).
            var wall = new GameObject("TestWall").AddComponent<BoxCollider>();
            wall.transform.position = start + new Vector3(0f, 1.5f, 60f);
            wall.size = new Vector3(20f, 3f, 1f);
            Buggy b = Fresh(start);
            b.ApplyState(1f, 1f);
            for (int i = 0; i < 700 && b.Health >= 1f; i++) { b.SetInput(Hold(b, 12f), 0f, 0f, false); Tick(b); }
            float lost = 1f - b.Health;
            sb.AppendLine($"{Pass(lost > 0.01f && lost < 0.25f)} hitting a wall at about 12 m/s costs {lost:0.000} health (light)");
            UnityEngine.Object.DestroyImmediate(wall.gameObject);

            // Below 0.3: top speed x0.6.
            b = Fresh(start);
            b.ApplyState(1f, 0.2f);
            float top = 0f;
            for (int i = 0; i < 1500; i++) { b.SetInput(1f, 0f, 0f, false); Tick(b); top = Mathf.Max(top, b.Body.linearVelocity.magnitude); }
            sb.AppendLine($"{Pass(top < 12f && top > 6f)} damaged (0.2 health): top speed {top:0.0} m/s (healthy 18, now about 10.8)");

            // Wrecked: engine will not drive; repair brings it back.
            b = Fresh(start);
            b.ApplyState(1f, 1f);
            b.Damage(5f);
            for (int i = 0; i < 150; i++) { b.SetInput(1f, 0f, 0f, false); Tick(b); }
            float vWrecked = b.Body.linearVelocity.magnitude;
            bool wrecked = b.Wrecked && !b.EngineRunning;
            b.Repair(0.5f);
            for (int i = 0; i < 150; i++) { b.SetInput(1f, 0f, 0f, false); Tick(b); }
            float vFixed = b.Body.linearVelocity.magnitude;
            sb.Append($"{Pass(wrecked && vWrecked < 0.5f && !b.Wrecked && vFixed > 3f)} wrecked: stays put ({vWrecked:0.00} m/s), repaired to {b.Health:0.00}: drives again ({vFixed:0.0} m/s)");
            return sb.ToString();
        }

        /// <summary>The engine makes noise: 35 m idling up to 60 m flat out.</summary>
        public static string NoiseTest()
        {
            using var arena = new Arena();
            Vector3 start = ArenaCentre + new Vector3(0f, 0f, -250f);
            var radii = new List<float>();
            Action<Vector3, float> handler = (p, r) => radii.Add(r);
            Noise.Made += handler;
            try
            {
                Buggy b = Fresh(start);
                b.ApplyState(1f, 1f);
                radii.Clear();
                for (int i = 0; i < 100; i++) { b.SetInput(0f, 0f, 0f, false); Tick(b); } // 2 s idle
                int idleN = radii.Count;
                float idleR = idleN > 0 ? radii.Average() : 0f;
                radii.Clear();
                for (int i = 0; i < 100; i++) { b.SetInput(1f, 0f, 0f, false); Tick(b); } // 2 s flat out
                int fullN = radii.Count;
                float fullR = fullN > 0 ? radii.Max() : 0f;
                bool ok = idleN >= 3 && idleN <= 5 && Mathf.Abs(idleR - 35f) < 0.5f && fullN >= 3 && Mathf.Abs(fullR - 60f) < 0.5f;
                return $"{Pass(ok)} engine noise: idle {idleN} calls of radius {idleR:0} (35), full throttle {fullN} calls up to {fullR:0} (60), every 0.5 s";
            }
            finally { Noise.Made -= handler; }
        }

        /// <summary>Three heavy loose bodies in the bed over bumps: how many stay, and the spring sag.</summary>
        public static string Cargo()
        {
            using var arena = new Arena();
            Vector3 start = ArenaCentre + new Vector3(0f, 0f, -250f);
            Buggy b = Fresh(start);
            b.ApplyState(1f, 1f);
            float emptyCompression = b.AverageCompression;

            var loads = new List<Rigidbody>();
            Vector3[] spots = { new Vector3(-0.35f, 1.15f, -1.15f), new Vector3(0.35f, 1.15f, -1.15f), new Vector3(0f, 1.15f, -2.1f) };
            foreach (Vector3 s in spots)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "TestCarcass";
                go.transform.position = b.transform.TransformPoint(s);
                go.transform.localScale = new Vector3(0.55f, 0.35f, 0.7f);
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 80f;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                loads.Add(rb);
            }
            for (int i = 0; i < 150; i++) Tick(b);
            b.Bed.Poll();
            int before = b.Bed.Cargo.Count;
            float loadedCompression = b.AverageCompression;
            float sag = (loadedCompression - emptyCompression) * 100f;

            // Rough road: a row of 0.2 m bars, 6 m apart, at 10 m/s.
            var bars = new List<GameObject>();
            for (int i = 0; i < 10; i++)
            {
                var bar = new GameObject("Bump").AddComponent<BoxCollider>();
                bar.transform.position = start + new Vector3(0f, 0.1f, 25f + i * 6f);
                bar.size = new Vector3(20f, 0.2f, 0.6f);
                bars.Add(bar.gameObject);
            }
            for (int i = 0; i < 600; i++) { b.SetInput(Hold(b, 10f), 0f, 0f, false); Tick(b); }
            b.Bed.Poll();
            int after = b.Bed.Cargo.Count;
            float peak = b.Body.linearVelocity.magnitude;

            foreach (Rigidbody rb in loads) UnityEngine.Object.DestroyImmediate(rb.gameObject);
            foreach (GameObject g in bars) UnityEngine.Object.DestroyImmediate(g);
            return $"{Pass(before == 3 && after >= 2 && sag > 0.2f)} cargo: {before} loaded, {after} still in the bed after 10 bumps at about {peak:0} m/s; spring sag {sag:0.0} cm for 240 kg";
        }

        /// <summary>Shots from a seat skip the buggy's own colliders.</summary>
        public static string Rays()
        {
            if (GM.State != RunState.Landed) return "FAIL Rays: land first (PlaytestCommands.BeginAndLand)";
            GM.BuggyIssued = true;
            Buggy b = Buggy.SpawnAtShip();
            Physics.SyncTransforms();
            Vector3 from = b.transform.TransformPoint(0f, 2.5f, -1.7f);
            bool free = Buggy.WeaponCast(from, Vector3.down, out RaycastHit h1, 6f);
            bool hitsBuggy = free && h1.collider.transform.IsChildOf(b.transform);
            Buggy.Seat seat = b.Seats.First(s => s.Gunner);
            bool seated = b.Board(GM.Player, seat);
            bool hit = Buggy.WeaponCast(from, Vector3.down, out RaycastHit h2, 6f);
            bool skips = hit && !h2.collider.transform.IsChildOf(b.transform) && h2.distance > h1.distance;
            b.Exit(seat);
            return $"{Pass(hitsBuggy && seated && skips)} weapon rays: standing outside they hit the buggy bed ({h1.distance:0.00} m), seated they pass through to {(hit ? h2.collider.name : "nothing")} ({h2.distance:0.00} m)";
        }

        // ---------- live tests in the landed world ----------

        private static bool Landed => GM.State == RunState.Landed;

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static Buggy Parked(float fuel, float health)
        {
            GM.BuggyIssued = true;
            Deeds.SetForTest(Deeds.Mask | 1 << (int)Deed.FirstQuota); // the buggy supplies are on sale once the first quota is paid
            Buggy b = Buggy.SpawnAtShip();
            b.ApplyState(fuel, health);
            Physics.SyncTransforms();
            return b;
        }

        private static IEnumerator IssueTest()
        {
            if (!Landed) { sysResults.Add("FAIL Issue: land first"); yield break; }
            Buggy.Despawn();
            BuggyFleet.ResetRun(GM);
            Deeds.SetForTest(Deeds.Mask & ~(1 << (int)Deed.FirstQuota));
            bool none = Buggy.Instance == null && !GM.BuggyIssued;
            BuggyFleet.OnLand(GM);
            yield return null;
            bool has = Buggy.Instance != null && GM.BuggyIssued;
            bool pad = has && BuggyPad.Contains(Buggy.Instance.transform.position);
            bool full = has && Buggy.Instance.Fuel > 0.99f;
            ShopKind[] rack = Shop.RackOrder;
            bool supplies = rack.Contains(ShopKind.JerryCan) && rack.Contains(ShopKind.RepairKit);
            sysResults.Add($"{Pass(none && has && pad && full && supplies)}  Issue: the first landing of a run puts it on the pad with {(has ? Buggy.Instance.Fuel : 0f):0.00} fuel, and the store sells the jerry can and Repair Kit from the start");
        }

        private static IEnumerator PumpTest()
        {
            if (!Landed) { sysResults.Add("FAIL Pump: land first"); yield break; }
            Buggy b = Parked(0.2f, 1f);
            FuelPump pump = FuelPump.Instance;
            if (pump == null) { sysResults.Add("FAIL Pump: no pump built"); yield break; }
            GM.AddEarnings(300);
            int before = GM.Credits;
            for (int i = 0; i < 10; i++) pump.Pump(0.1f); // one second of holding E = 10%
            int paid = before - GM.Credits;
            bool ok1 = Mathf.Abs(b.Fuel - 0.3f) < 0.002f && paid >= 3 && paid <= 4;
            // A dry wallet stops the pump.
            b.ApplyState(0.1f, 1f);
            bool stopped = false;
            int purse = GM.Credits;
            GM.TrySpend(purse);
            for (int i = 0; i < 40 && !stopped; i++) stopped = !pump.Pump(0.1f);
            bool ok2 = stopped && b.Fuel < 0.3f;
            // Repairing at the pump.
            GM.AddEarnings(200);
            b.ApplyState(0.5f, 0.2f);
            int c0 = GM.Credits;
            bool tapped = pump.Tap(GM.Player);
            bool ok3 = tapped && Mathf.Abs(b.Health - 0.7f) < 0.01f && c0 - GM.Credits == Content.RepairPumpPrice;
            sysResults.Add($"{Pass(ok1)}  Pump: 1 s of holding E added {b.Fuel - 0f:0.00} (target 0.30 from 0.20) and charged {paid} credits (40 a tank = 4)");
            sysResults.Add($"{Pass(ok2)}  Pump: with no credits left it shuts off (fuel {b.Fuel:0.00})");
            sysResults.Add($"{Pass(ok3)}  Pump: a tap repairs +50% for {Content.RepairPumpPrice} credits (health {b.Health:0.00})");
        }

        private static IEnumerator ServiceTest()
        {
            if (!Landed) { sysResults.Add("FAIL Service: land first"); yield break; }
            Buggy b = Parked(0.3f, 0.2f);
            BuggyService svc = b.GetComponentInChildren<BuggyService>();
            PlayerRefs p = GM.Player;
            // Jerry can: bought in the store, carried, poured.
            int cans = JerryCan.Cans.Count;
            GM.AddEarnings(100);
            int c0 = GM.Credits;
            bool bought = Shop.TryBuy(ShopKind.JerryCan, GM, p.Inventory, out string msg);
            yield return null;
            bool spawned = JerryCan.Cans.Count == cans + 1 && c0 - GM.Credits == Content.JerryCanPrice;
            JerryCan can = JerryCan.Cans.Last();
            can.transform.position = p.transform.position + p.transform.forward * 1.2f + Vector3.up;
            yield return null;
            bool carried = PlayerCarry.Of(p).Begin(can);
            bool poured = carried && svc.Interact(p);
            yield return null;
            bool ok1 = bought && spawned && poured && Mathf.Abs(b.Fuel - 0.7f) < 0.01f && !PlayerCarry.LocalActive;
            sysResults.Add($"{Pass(ok1)}  Jerry can: bought for {Content.JerryCanPrice}, carried, poured: fuel 0.30 -> {b.Fuel:0.00} (+0.40), can used up, carry state cleared");

            // Repair kit.
            GM.AddEarnings(100);
            bool kitBought = Shop.TryBuy(ShopKind.RepairKit, GM, p.Inventory, out msg);
            int kits = p.Inventory.CountItem(Content.RepairKit);
            bool fixedIt = svc.Interact(p);
            bool ok2 = kitBought && kits == 1 && fixedIt && Mathf.Abs(b.Health - 0.7f) < 0.01f && p.Inventory.CountItem(Content.RepairKit) == 0;
            sysResults.Add($"{Pass(ok2)}  Repair Kit: bought for {Content.RepairKitPrice}, used at the hood: health 0.20 -> {b.Health:0.00}, kit consumed");
            b.Damage(5f);
            bool wrecked = b.Wrecked;
            p.Inventory.TryAddToBag(Content.RepairKit, 1, 0, out _);
            svc.Interact(p);
            sysResults.Add($"{Pass(wrecked && !b.Wrecked)}  Repair Kit also revives a wreck (health {b.Health:0.00})");
        }

        private static IEnumerator RamTest()
        {
            if (!Landed) { sysResults.Add("FAIL Ram: land first"); yield break; }
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            // Medium creature (120 kg), 10 m/s.
            Buggy b = Parked(1f, 1f);
            PlaytestCommands.TeleportTo("0,0.1,-36");
            Vector3 spot = b.transform.position + new Vector3(0f, 0f, 14f);
            Creature c = GM.Spawner.SpawnAt(Content.PipeLurker, spot, false, false, false, CreatureVariant.Normal);
            if (c == null) { sysResults.Add("FAIL Ram: could not spawn a Pipe Lurker"); yield break; }
            c.enabled = false;
            c.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            yield return Wait(0.3f);
            c.transform.position = new Vector3(b.transform.position.x, c.transform.position.y, b.transform.position.z + 14f);
            Physics.SyncTransforms();
            float healthBefore = b.Health;
            b.Body.linearVelocity = b.transform.forward * 10f;
            float until = Time.realtimeSinceStartup + 4f;
            float peak = 0f;
            while (!c.IsDead && Time.realtimeSinceStartup < until)
            {
                b.SetInput(Mathf.Clamp((10f - b.ForwardSpeed) * 0.9f, -1f, 1f), 0f, 0f, false);
                peak = Mathf.Max(peak, b.ForwardSpeed);
                yield return null;
            }
            yield return Wait(0.3f);
            b.ClearInput();
            Carcass car = Carcass.All.LastOrDefault();
            float lost = healthBefore - b.Health;
            bool ok = c.IsDead && car != null && car.Roadkill && lost > 0.03f && lost < 0.4f;
            sysResults.Add($"{Pass(ok)}  Ram: a Pipe Lurker at about {peak:0.0} m/s: it died={c.IsDead}, roadkill flag={(car != null && car.Roadkill)}, buggy lost {lost:0.000} health (expect about 0.1)");
            if (car != null) UnityEngine.Object.Destroy(car.gameObject);

            // A shot kill is NOT roadkill.
            Creature shot = GM.Spawner.SpawnAt(Content.Scuttler, b.transform.position + new Vector3(8f, 0f, 8f), false, false, false, CreatureVariant.Normal);
            shot.TakeHit(new HitInfo { Damage = 9999f, WeakMultiplier = 1f, Point = shot.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            Carcass shotCar = Carcass.All.LastOrDefault();
            sysResults.Add($"{Pass(shotCar != null && !shotCar.Roadkill)}  Ram: a creature killed by a gun is not roadkill");
            if (shotCar != null) UnityEngine.Object.Destroy(shotCar.gameObject);

            // A big one (Rustback, 380 kg): stops the buggy hard.
            PlaytestCommands.KillAll();
            b = Parked(1f, 1f);
            yield return Wait(0.5f);
            Creature big = GM.Spawner.SpawnAt(Content.Rustback, b.transform.position + new Vector3(0f, 0f, 16f), false, false, false, CreatureVariant.Normal);
            if (big == null) { sysResults.Add("FAIL Ram: could not spawn a Rustback"); yield break; }
            big.enabled = false;
            big.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            big.transform.position = new Vector3(b.transform.position.x, big.transform.position.y, b.transform.position.z + 16f);
            Physics.SyncTransforms();
            float h0 = b.Health;
            b.Body.linearVelocity = b.transform.forward * 10f;
            float vAfter = 99f;
            float t0 = Time.realtimeSinceStartup;
            float z0 = b.transform.position.z;
            while (Time.realtimeSinceStartup - t0 < 3f)
            {
                b.SetInput(b.Health >= h0 - 0.01f ? Mathf.Clamp((10f - b.ForwardSpeed) * 0.9f, -1f, 1f) : 0f, 0f, 0f, false);
                yield return null;
                if (b.Health < h0 - 0.01f) { yield return null; vAfter = Mathf.Min(vAfter, b.Body.linearVelocity.magnitude); }
            }
            b.ClearInput();
            float lost2 = h0 - b.Health;
            sysResults.Add($"{Pass(lost2 > 0.15f && vAfter < 4f)}  Ram: a Rustback at 10 m/s hurts the buggy {lost2:0.000} (expect about 0.32) and the buggy slows to {vAfter:0.0} m/s");
            PlaytestCommands.KillAll();
        }

        private static IEnumerator DriveTo(Buggy b, Vector3 target, float stopRadius, float maxSpeed, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < timeout)
            {
                Vector3 flat = new Vector3(target.x - b.transform.position.x, 0f, target.z - b.transform.position.z);
                if (flat.magnitude < stopRadius) break;
                Vector3 local = b.transform.InverseTransformDirection(flat.normalized);
                float steer = Mathf.Clamp(local.x * 2.5f, -1f, 1f);
                float want = Mathf.Min(maxSpeed, 1.5f + flat.magnitude * 0.8f);
                if (local.z < 0f) want = 3f; // turning round: keep rolling forward with full lock
                if (local.z < 0f) steer = local.x >= 0f ? 1f : -1f;
                b.SetInput(Mathf.Clamp((want - b.ForwardSpeed) * 0.8f, -1f, 1f), steer, 0f, false);
                yield return null;
            }
            b.ClearInput();
        }

        /// <summary>Test only: plenty of credits, and back to day 1, so a launch is never pay day.</summary>
        private static void QuotaSafe()
        {
            typeof(GameManager).GetProperty("Credits").GetSetMethod(true).Invoke(GM, new object[] { 1000000 });
            typeof(GameManager).GetProperty("Day").GetSetMethod(true).Invoke(GM, new object[] { 1 });
        }

        /// <summary>Drives the buggy off the pad and back onto it: it must count as aboard, and ride the ship.</summary>
        private static IEnumerator PadTest()
        {
            QuotaSafe();
            if (!Landed) { sysResults.Add("FAIL Pad: land first"); yield break; }
            PlaytestCommands.KillAll();
            Buggy b = Parked(0.8f, 0.9f);
            bool startsOn = BuggyPad.Contains(b.transform.position);
            PlaytestCommands.TeleportTo("-12,0.1,-30");
            yield return Wait(0.3f);
            yield return DriveTo(b, new Vector3(7f, 0f, -12f), 3f, 8f, 20f);
            bool outside = !BuggyPad.Contains(b.transform.position);
            Vector3 p1 = b.transform.position;
            // Reverse straight back (a clear line: the turn-round spot north of the pad is cluttered).
            float tr = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - tr < 25f && b.transform.position.z > BuggyPad.Centre.z + 0.5f)
            {
                float vz = b.Body.linearVelocity.z;
                b.SetInput(vz > -3.5f ? -0.6f : 0f, 0f, 0f, false);
                yield return null;
            }
            for (int i = 0; i < 40 && b.Body.linearVelocity.magnitude > 0.3f; i++) { b.SetInput(0f, 0f, 1f, false); yield return null; }
            b.ClearInput();
            yield return Wait(0.5f);
            Vector3 p = b.transform.position;
            bool on = BuggyPad.Contains(p);
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return null;
            bool kept = !BuggyFleet.Lost && Mathf.Abs(BuggyFleet.Fuel - b.Fuel) < 0.2f;
            GM.Land();
            ShipCinematic.Skip();
            yield return null;
            sysResults.Add($"{Pass(startsOn && outside && on && kept)}  Pad: spawns on the pad={startsOn}; driven off to {outside}; driven back to ({p.x:0.0}, {p.z:0.0}) counts as aboard={on}; launch kept it={kept}");
        }

        private static IEnumerator BiteTest()
        {
            if (!Landed) { sysResults.Add("FAIL Bite: land first"); yield break; }
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            Buggy b = Parked(1f, 1f);
            PlaytestCommands.TeleportTo("0,0.1,-36");
            yield return Wait(0.3f);
            Vector3 at = b.transform.position + b.transform.right * 2.2f;
            Creature c = GM.Spawner.SpawnAt(Content.Scuttler, at, false, false, false, CreatureVariant.Normal);
            if (c == null) { sysResults.Add("FAIL Bite: no creature"); yield break; }
            c.Provoke(GM.Player.transform.position, null);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f && b.BittenTotal <= 0f) yield return null;
            sysResults.Add($"{Pass(b.BittenTotal > 0f && b.Health < 1f)}  Bite: a provoked Scuttler next to the buggy (player {Vector3.Distance(c.transform.position, GM.Player.transform.position):0} m away) bit it: {b.BittenTotal:0.000} damage (0.08 x its scale)");
            PlaytestCommands.KillAll();
        }

        private static IEnumerator LaunchTest()
        {
            if (!Landed) { sysResults.Add("FAIL Launch: land first"); yield break; }
            QuotaSafe();
            // Aboard (on the pad): fuel and damage persist.
            Buggy b = Parked(0.37f, 0.6f);
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return null;
            bool gone = Buggy.Instance == null;
            bool kept = !BuggyFleet.Lost && Mathf.Abs(BuggyFleet.Fuel - 0.37f) < 0.001f && Mathf.Abs(BuggyFleet.Health - 0.6f) < 0.001f;
            GM.Land();
            ShipCinematic.Skip();
            yield return null;
            bool back = Buggy.Instance != null && Mathf.Abs(Buggy.Instance.Fuel - 0.37f) < 0.001f && Mathf.Abs(Buggy.Instance.Health - 0.6f) < 0.001f;
            sysResults.Add($"{Pass(gone && kept && back)}  Launch (buggy on the pad): rode the ship, back next landing with fuel {(back ? Buggy.Instance.Fuel : 0f):0.00} and health {(back ? Buggy.Instance.Health : 0f):0.00}");

            // Outside: lost, 150 credits next day, fresh buggy.
            b = Buggy.Instance;
            b.ApplyState(0.9f, 0.9f);
            b.Body.position = b.Body.position + new Vector3(0f, 0f, 30f);
            b.transform.position = b.Body.position;
            Physics.SyncTransforms();
            GM.AddEarnings(300);
            QuotaSafe();
            int credits = GM.Credits;
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return null;
            bool lost = BuggyFleet.Lost && Buggy.Instance == null && GM.Credits == credits;
            GM.Land();
            ShipCinematic.Skip();
            yield return null;
            bool charged = credits - GM.Credits == Content.BuggyReplaceFee;
            bool fresh = Buggy.Instance != null && !BuggyFleet.Lost && Buggy.Instance.Health > 0.99f && Buggy.Instance.Fuel <= Content.BuggyStartFuel + 0.001f;
            sysResults.Add($"{Pass(lost && charged && fresh)}  Launch (buggy left outside): lost={lost}, next day charged {credits - GM.Credits} credits (150), replaced with a fresh one={fresh}");
            // And with nothing in the purse the fee is whatever is left.
            Buggy.Instance.Body.position += new Vector3(0f, 0f, 30f);
            Buggy.Instance.transform.position = Buggy.Instance.Body.position;
            Physics.SyncTransforms();
            QuotaSafe();
            GM.TrySpend(GM.Credits);
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return null;
            GM.Land();
            ShipCinematic.Skip();
            yield return null;
            sysResults.Add($"{Pass(GM.Credits == 0 && Buggy.Instance != null)}  Launch: with no credits the replacement fee is just what is left (credits now {GM.Credits}, state {GM.State}, day {GM.Day}, buggy {(Buggy.Instance != null)}, issued {GM.BuggyIssued})");
        }

        // ---------- plumbing (as OrganCommands) ----------

        private static IEnumerator SysChain(List<IEnumerator> list)
        {
            foreach (IEnumerator test in list)
            {
                var stack = new Stack<IEnumerator>();
                stack.Push(test);
                while (stack.Count > 0)
                {
                    bool more;
                    try { more = stack.Peek().MoveNext(); }
                    catch (Exception e) { sysResults.Add($"FAIL exception {e.GetType().Name}: {e.Message}"); Debug.LogException(e); stack.Clear(); break; }
                    if (!more) { stack.Pop(); continue; }
                    if (stack.Peek().Current is IEnumerator inner) { stack.Push(inner); continue; }
                    yield return null;
                }
            }
        }

        private static void SysTick()
        {
            if (!sysRunning) return;
            if (!EditorApplication.isPlaying || GM == null) { SysFinish("aborted: Play mode ended"); return; }
            if (Time.realtimeSinceStartup > sysDeadline) { SysFinish("FAIL timeout"); return; }
            try { if (!sysRoutine.MoveNext()) SysFinish(null); }
            catch (Exception e) { sysResults.Add($"FAIL exception {e.GetType().Name}: {e.Message}"); Debug.LogException(e); SysFinish(null); }
        }

        private static void SysFinish(string note)
        {
            EditorApplication.update -= SysTick;
            if (note != null) sysResults.Add(note);
            sysRunning = false;
        }
    }
}
