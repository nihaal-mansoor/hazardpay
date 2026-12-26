using System;
using System.Collections.Generic;
using System.Text;
using HazardPay.Core;
using HazardPay.Player;
using HazardPay.Vehicles;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for the buggy (T1). The physics tests run the simulation by hand (Physics.Simulate) on a private flat arena far from
    /// the level, so they are fast, repeatable and never touch the running game. Run in Play mode:
    /// exec HazardPay.EditorTools.VehicleCommands.Run all   (or DriveTest | Slope | Seats | Bed | Flip)
    /// exec HazardPay.EditorTools.VehicleCommands.Shots parked|drive|stop   then gameshot.
    /// </summary>
    public static partial class VehicleCommands
    {
        private static GameManager GM => GameManager.Instance;
        private const float Dt = 0.02f;
        private static readonly Vector3 ArenaCentre = new Vector3(2000f, 0f, 2000f);

        public static string Run(string which)
        {
            if (GM == null) return "error: not in Play mode";
            var sb = new StringBuilder();
            bool all = string.IsNullOrEmpty(which) || which == "all";
            if (all || which == "DriveTest") sb.AppendLine(DriveTest());
            if (all || which == "Slope") sb.AppendLine(Slope());
            if (all || which == "Seats") sb.AppendLine(Seats());
            if (all || which == "Bed") sb.AppendLine(Bed());
            if (all || which == "Flip") sb.AppendLine(Flip());
            if (Buggy.Instance == null && GM.State == RunState.Landed) Buggy.SpawnAtShip();
            return sb.ToString();
        }

        // ---------- Plumbing ----------

        private sealed class Arena : IDisposable
        {
            private readonly GameObject root;
            private readonly SimulationMode previous;
            public Arena()
            {
                Buggy.Despawn();
                previous = Physics.simulationMode;
                Physics.simulationMode = SimulationMode.Script;
                Buggy.ManualStepping = true;
                root = new GameObject("VehicleTestArena");
                var floor = root.AddComponent<BoxCollider>();
                floor.center = ArenaCentre + Vector3.down;
                floor.size = new Vector3(600f, 2f, 600f);
            }
            public Transform Root => root.transform;
            public void Dispose()
            {
                Buggy.Despawn();
                UnityEngine.Object.DestroyImmediate(root);
                Buggy.ManualStepping = false;
                Physics.simulationMode = previous;
            }
        }

        private static void Tick(Buggy b)
        {
            b.PhysicsStep(Dt);
            Physics.Simulate(Dt);
        }

        private static void Settle(Buggy b, int ticks = 120)
        {
            b.SetInput(0f, 0f, 0f, false);
            for (int i = 0; i < ticks; i++) Tick(b);
        }

        private static Buggy Fresh(Vector3 at, float yaw = 0f)
        {
            Buggy.Despawn();
            Buggy b = Buggy.SpawnAt(at + Vector3.up * 0.6f, yaw);
            Physics.SyncTransforms();
            Settle(b);
            return b;
        }

        /// <summary>Throttle that holds a target speed.</summary>
        private static float Hold(Buggy b, float target) => Mathf.Clamp((target - b.ForwardSpeed) * 0.9f, -1f, 1f);

        private static string Pass(bool ok) => ok ? "PASS" : "FAIL";

        // ---------- Tests ----------

        /// <summary>exec HazardPay.EditorTools.VehicleCommands.DriveTest</summary>
        public static string DriveTest()
        {
            if (GM == null) return "error: not in Play mode";
            var sb = new StringBuilder();
            using var arena = new Arena();
            Vector3 start = ArenaCentre + new Vector3(0f, 0f, -250f);

            // 0 to 15 m/s, then top speed.
            Buggy b = Fresh(start);
            float rest = b.transform.position.y;
            float t015 = -1f, top = 0f;
            for (int i = 0; i < 1500 && b.transform.position.z < ArenaCentre.z + 280f; i++)
            {
                b.SetInput(1f, 0f, 0f, false);
                Tick(b);
                float v = b.Body.linearVelocity.magnitude;
                if (t015 < 0f && v >= 15f) t015 = (i + 1) * Dt;
                top = Mathf.Max(top, v);
            }
            bool okAcc = t015 >= 4f && t015 <= 7f, okTop = top >= 17f && top <= 19f;
            sb.AppendLine($"{Pass(okAcc)} 0-15 m/s in {t015:0.00} s (target 4-7)");
            sb.AppendLine($"{Pass(okTop)} top speed {top:0.00} m/s (target 17-19)");
            sb.AppendLine($"     rest height {rest:0.000} m above the arena, compression {b.AverageCompression:0.000}");

            // Braking from 15 m/s.
            b = Fresh(start);
            b.Body.linearVelocity = b.transform.forward * 15f;
            Vector3 p0 = b.transform.position;
            for (int i = 0; i < 600; i++)
            {
                b.SetInput(0f, 0f, 1f, false);
                Tick(b);
                if (b.Body.linearVelocity.magnitude < 0.15f) break;
            }
            float dist = Vector3.Distance(p0, b.transform.position);
            sb.AppendLine($"{Pass(dist < 16f)} braking from 15 m/s: {dist:0.0} m (target < 16), nose dip {b.Tilt:0.0} deg at the end");

            // Turn circle at 8 m/s, full lock.
            b = Fresh(start);
            b.Body.linearVelocity = b.transform.forward * 8f;
            var pts = new List<Vector3>();
            for (int i = 0; i < 520; i++)
            {
                b.SetInput(Hold(b, 8f), i > 25 ? 1f : 0f, 0f, false);
                Tick(b);
                if (i > 250) pts.Add(b.transform.position);
            }
            float xmin = float.MaxValue, xmax = float.MinValue, zmin = float.MaxValue, zmax = float.MinValue;
            foreach (Vector3 p in pts) { xmin = Mathf.Min(xmin, p.x); xmax = Mathf.Max(xmax, p.x); zmin = Mathf.Min(zmin, p.z); zmax = Mathf.Max(zmax, p.z); }
            float diameter = ((xmax - xmin) + (zmax - zmin)) * 0.5f;
            sb.AppendLine($"     turn circle at 8 m/s, full lock: diameter {diameter:0.0} m, speed {b.Body.linearVelocity.magnitude:0.0} m/s");

            // Roll in a full-lock turn at 12 m/s.
            b = Fresh(start);
            b.Body.linearVelocity = b.transform.forward * 12f;
            float maxRoll = 0f, maxTilt = 0f;
            for (int i = 0; i < 420; i++)
            {
                b.SetInput(Hold(b, 12f), i > 20 ? 1f : 0f, 0f, false);
                Tick(b);
                Vector3 f = Vector3.ProjectOnPlane(b.transform.forward, Vector3.up).normalized;
                float roll = Mathf.Abs(Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(b.transform.up, f), f));
                maxRoll = Mathf.Max(maxRoll, roll);
                maxTilt = Mathf.Max(maxTilt, b.Tilt);
            }
            sb.AppendLine($"{Pass(maxRoll < 12f && maxTilt < 30f)} max roll in a full-lock turn at 12 m/s: {maxRoll:0.0} deg (tilt {maxTilt:0.0}; target roll < 12, no flip)");

            // A 0.4 m step at 3 m/s: how long does the body ring afterwards?
            b = Fresh(start);
            float h0 = b.transform.position.y;
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.name = "TestStep";
            step.transform.SetParent(arena.Root, true);
            step.transform.position = new Vector3(start.x, 0.2f, start.z + 30f);
            step.transform.localScale = new Vector3(8f, 0.4f, 1.5f);
            Physics.SyncTransforms();
            float clearZ = start.z + 30f + 0.75f + 1.5f + 0.4f; // rear axle (1.5 m behind the origin) well past the step
            var samples = new List<float>();
            for (int i = 0; i < 900; i++)
            {
                b.SetInput(Hold(b, 3f), 0f, 0f, false);
                Tick(b);
                if (b.transform.position.z > clearZ) samples.Add(b.transform.position.y - h0);
            }
            int lobes = 0;
            bool inLobe = false;
            float peak = 0f;
            foreach (float s in samples)
            {
                if (!inLobe && Mathf.Abs(s) > 0.02f) { inLobe = true; peak = 0f; }
                if (inLobe)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(s));
                    if (Mathf.Abs(s) < 0.005f) { inLobe = false; lobes++; }
                }
            }
            if (inLobe) lobes++;
            float tail = 0f;
            for (int i = Mathf.Max(0, samples.Count - 50); i < samples.Count; i++) tail = Mathf.Max(tail, Mathf.Abs(samples[i]));
            UnityEngine.Object.DestroyImmediate(step);
            sb.AppendLine($"{Pass(lobes < 3 && samples.Count > 100 && tail < 0.05f)} after a 0.4 m step: {lobes} swing(s) above 2 cm (target < 3), {samples.Count} samples, residual {tail * 100f:0.0} cm");
            return sb.ToString().TrimEnd();
        }

        /// <summary>exec HazardPay.EditorTools.VehicleCommands.Slope: climbs a 20 degree ramp from a standing start 10 m before it.</summary>
        public static string Slope()
        {
            if (GM == null) return "error: not in Play mode";
            using var arena = new Arena();
            var ramp = new GameObject("TestRamp");
            ramp.transform.SetParent(arena.Root, true);
            Quaternion rot = Quaternion.Euler(-20f, 0f, 0f);
            Vector3 foot = ArenaCentre + new Vector3(0f, 0f, 0f);
            ramp.transform.rotation = rot;
            ramp.transform.position = foot - rot * new Vector3(0f, 0.5f, -20f);
            var box = ramp.AddComponent<BoxCollider>();
            box.size = new Vector3(10f, 1f, 40f);
            Physics.SyncTransforms();

            Buggy b = Fresh(foot + new Vector3(0f, 0f, -10f));
            float best = 0f, speedAtTop = 0f;
            for (int i = 0; i < 700; i++)
            {
                b.SetInput(1f, 0f, 0f, false);
                Tick(b);
                if (b.transform.position.y > best) { best = b.transform.position.y; speedAtTop = b.Body.linearVelocity.magnitude; }
            }
            // Then stop on it: does it stay put (parking hold)?
            for (int i = 0; i < 150; i++) { b.SetInput(0f, 0f, 1f, false); Tick(b); }
            float slideStart = b.transform.position.y;
            for (int i = 0; i < 150; i++) { b.SetInput(0f, 0f, 0f, false); Tick(b); }
            float slid = slideStart - b.transform.position.y;
            bool ok = best > 8f;
            return $"{Pass(ok)} Slope: climbed to {best:0.0} m up a 20 degree ramp (ramp is 13.7 m high), {speedAtTop:0.0} m/s there; parked on it it rolled {slid * 100f:0} cm in 3 s";
        }

        /// <summary>exec HazardPay.EditorTools.VehicleCommands.Seats: enter, exit, exit spot is clear, driver can't fire, others can.</summary>
        public static string Seats()
        {
            if (GM == null || GM.Player == null) return "error: not in Play mode";
            var sb = new StringBuilder();
            PlayerRefs p = GM.Player;
            var cc = p.GetComponent<CharacterController>();
            if (Buggy.Instance == null) Buggy.SpawnAtShip();
            Buggy b = Buggy.Instance;
            int fails = 0;
            void Check(bool ok, string what) { if (!ok) fails++; sb.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}"); }

            Transform parent0 = p.transform.parent;
            Vector3 home = p.transform.position;
            cc.enabled = false;
            p.transform.position = b.transform.position - b.transform.right * 2.6f + Vector3.up * 0.1f;
            cc.enabled = true;
            Physics.SyncTransforms();

            Check(b.BoardNearest(p), "tap E near the left side boards");
            Check(Buggy.LocalIsDriver, "nearest free seat is the driver's");
            Check(!p.Movement.enabled && !cc.enabled, "walking is off while seated");
            Check(p.transform.parent == Buggy.LocalSeat.Point, "player is parented to the seat point");
            Check(!Buggy.CanUseWeapons(p), "the driver can't fire");
            Check(p.Look.InVehicle, "look is in vehicle mode");
            Buggy.Seat driver = Buggy.LocalSeat;
            b.Exit(driver);
            Vector3 spot = p.transform.position;
            float h = Mathf.Max(1.6f, cc.height), r = cc.radius;
            Check(!Buggy.LocalSeated && p.Movement.enabled && cc.enabled && p.transform.parent == parent0, "exit restores walking and the parent");
            Check(!Physics.CheckCapsule(spot + Vector3.up * (r + 0.04f), spot + Vector3.up * (h - r), r, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                $"exit spot is clear ({Vector3.Distance(spot, b.transform.position):0.0} m from the buggy)");
            Check(!Buggy.LocalSeated && !p.Look.InVehicle, "look is back to normal");

            // Every seat boards and releases cleanly; only the driver is barred from weapons.
            foreach (Buggy.Seat s in b.Seats)
            {
                bool boarded = b.Board(p, s);
                bool gate = Buggy.CanUseWeapons(p);
                Check(boarded && gate == !s.Driver, $"{s.Name}: boards, weapons {(gate ? "allowed" : "blocked")}");
                b.Exit(s);
                Vector3 e = p.transform.position;
                Check(!Physics.CheckCapsule(e + Vector3.up * (r + 0.04f), e + Vector3.up * (h - r), r, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{s.Name}: exit spot clear");
            }

            // Two players' worth: with the driver's seat taken, E picks another.
            Check(b.Board(p, b.Seats[0]) && b.NearestFreeSeat(p.transform.position) != b.Seats[0], "a taken seat is never offered");
            b.Exit(b.Seats[0]);

            cc.enabled = false;
            p.transform.position = home;
            cc.enabled = true;
            p.Movement.ResetVelocity();
            Physics.SyncTransforms();
            return $"{Pass(fails == 0)} Seats ({fails} failures)\n{sb.ToString().TrimEnd()}";
        }

        /// <summary>exec HazardPay.EditorTools.VehicleCommands.Bed: three 80 kg crates in the bed press the springs.</summary>
        public static string Bed()
        {
            if (GM == null) return "error: not in Play mode";
            using var arena = new Arena();
            Buggy b = Fresh(ArenaCentre);
            float empty = b.AverageCompression;
            b.Bed.Poll();
            float emptyMass = b.Bed.CargoMass;
            for (int i = 0; i < 3; i++)
            {
                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "TestCrate";
                crate.transform.SetParent(arena.Root, true);
                crate.transform.localScale = Vector3.one * 0.5f;
                crate.transform.position = b.transform.TransformPoint(new Vector3((i - 1) * 0.5f, 1.4f, -1.7f));
                var rb = crate.AddComponent<Rigidbody>();
                rb.mass = 80f;
            }
            Physics.SyncTransforms();
            Settle(b, 250);
            b.Bed.Poll();
            float mass = b.Bed.CargoMass, loaded = b.AverageCompression;
            bool ok = Mathf.Abs(mass - 240f) < 30f && loaded > empty + 0.01f && emptyMass == 0f;
            return $"{Pass(ok)} Bed: cargo {b.Bed.Cargo.Count} crates = {mass:0} kg (empty read {emptyMass:0}); springs {empty * 100f:0.0} cm -> {loaded * 100f:0.0} cm compressed";
        }

        /// <summary>exec HazardPay.EditorTools.VehicleCommands.Flip: turned over, the winch prompt appears after 3 s and rights it in 2 s.</summary>
        public static string Flip()
        {
            if (GM == null || GM.Player == null) return "error: not in Play mode";
            using var arena = new Arena();
            Buggy b = Fresh(ArenaCentre);
            b.Body.position = ArenaCentre + Vector3.up * 1.6f;
            b.Body.rotation = Quaternion.Euler(0f, 30f, 180f);
            Physics.SyncTransforms();
            Settle(b, 100); // 2 s: not yet
            bool early = b.NeedsWinch;
            Settle(b, 100); // 4 s total
            bool needs = b.NeedsWinch;
            float tiltBefore = b.Tilt;
            var seat = b.GetComponent<HazardPay.Vehicles.BuggySeat>();
            string prompt = seat.Describe(GM.Player).Action;
            bool started = b.StartWinch();
            for (int i = 0; i < 160; i++) Tick(b);
            Settle(b, 60);
            bool ok = !early && needs && started && prompt.Contains("Winch") && b.Tilt < 5f && !b.Body.isKinematic && b.WheelsOnGround == 4;
            return $"{Pass(ok)} Flip: prompt at 2 s={early}, at 4 s={needs} (\"{prompt}\"), tilt {tiltBefore:0} -> {b.Tilt:0.0} deg, wheels on ground {b.WheelsOnGround}";
        }

        /// <summary>exec HazardPay.EditorTools.VehicleCommands.Info: where the buggy is and how fast.</summary>
        public static string Info()
        {
            Buggy b = Buggy.Instance;
            if (b == null) return "no buggy";
            return $"buggy at {b.transform.position}, speed {b.Body.linearVelocity.magnitude:0.0} m/s, steer {b.SteerAngle:0}, wheels down {b.WheelsOnGround}, seated={Buggy.LocalSeated}";
        }

        // ---------- Screenshots ----------

        /// <summary>exec HazardPay.EditorTools.VehicleCommands.Shots parked|drive|stop (then gameshot).</summary>
        public static string Shots(string which)
        {
            if (GM == null || GM.Player == null) return "error: not in Play mode";
            if (Buggy.Instance == null) Buggy.SpawnAtShip();
            Buggy b = Buggy.Instance;
            PlayerRefs p = GM.Player;
            var cc = p.GetComponent<CharacterController>();
            if (which == "stop")
            {
                b.ClearInput();
                Buggy.ScriptedWins = false;
                if (Buggy.LocalSeated) b.Exit(Buggy.LocalSeat);
                return "stopped";
            }
            if (which == "parked")
            {
                if (Buggy.LocalSeated) b.Exit(Buggy.LocalSeat);
                Vector3 look = b.transform.position + Vector3.up * 0.9f;
                Vector3 stand = b.transform.position + b.transform.right * 5.5f + b.transform.forward * 5.5f;
                stand.y = Land.Height(stand.x, stand.z) + 0.1f;
                cc.enabled = false;
                p.transform.position = stand;
                p.transform.rotation = Quaternion.Euler(0f, Quaternion.LookRotation(Vector3.ProjectOnPlane(look - stand, Vector3.up)).eulerAngles.y, 0f);
                cc.enabled = true;
                p.Look.SetPitch(8f);
                Physics.SyncTransforms();
                return "player placed beside the parked buggy";
            }
            if (which == "drive")
            {
                if (!Buggy.LocalSeated) b.Board(p, b.Seats[0]);
                Buggy.ScriptedWins = true;
                b.SetInput(0.9f, 0.25f, 0f, false);
                return "driving: throttle 0.9, steer 0.25 (then 'Shots stop')";
            }
            return "usage: parked | drive | stop";
        }
    }
}
