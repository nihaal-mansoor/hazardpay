using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    /// Bridge tests for N2 (the hand sled). Play mode, landed:
    ///   exec HazardPay.EditorTools.SledCommands.Run all     (Buy Pull Load Speed Slope Launch)
    ///   exec HazardPay.EditorTools.SledCommands.Report
    ///   exec HazardPay.EditorTools.SledCommands.Shot        (a loaded sled in front of the player, for a gameshot), then .Release
    /// </summary>
    public static class SledCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly TestRun run = new TestRun("Sled");
        private static readonly List<GameObject> junk = new List<GameObject>();

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            bool all = which == "all" || string.IsNullOrEmpty(which);
            var tests = new List<(string, Func<IEnumerator>)>();
            void Add(string name, Func<IEnumerator> body)
            {
                if (all || string.Equals(which, name, StringComparison.OrdinalIgnoreCase)) tests.Add((name, body));
            }
            Add("Buy", Buy);
            Add("Pull", Pull);
            Add("Load", Load);
            Add("Speed", Speed);
            Add("Slope", Slope);
            Add("Launch", Launch);
            run.Cleanup = Cleanup;
            return run.Start(tests);
        }

        public static string Report() => run.Report();

        private static void Cleanup()
        {
            if (GM != null && GM.Player != null)
            {
                GM.Player.Movement.TestMoveInput = null;
                PlayerCarry.Of(GM.Player).Drop();
                GM.Player.Inventory.LoseCarriedItems();
            }
            foreach (GameObject g in junk) if (g != null) UnityEngine.Object.Destroy(g);
            junk.Clear();
            foreach (Carcass c in Carcass.All.ToArray()) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            Sled.ResetRun();
            if (GM != null)
            {
                if (GM.Spawner != null) GM.Spawner.enabled = true;
                if (GM.Director != null) GM.Director.enabled = true;
                typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false);
            }
        }

        public static string Release()
        {
            Cleanup();
            return "cleaned up";
        }

        private static string V(Vector3 p) => string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", p.x, p.y, p.z);
        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        // ---------- helpers ----------

        /// <summary>A flat open spot and a clear direction of at least 40 m from it.</summary>
        private static (Vector3 spot, Vector3 dir) Course()
        {
            Vector3 p = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(p, 60f);
            for (int a = 0; a < 12; a++)
            {
                Vector3 d = Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward;
                bool clear = !Physics.CapsuleCast(p + Vector3.up * 0.5f, p + Vector3.up * 1.5f, 0.9f, d, 42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool flat = true;
                for (float t = 0f; t <= 40f; t += 5f)
                {
                    Vector3 q = p + d * t;
                    if (Mathf.Abs(Land.Height(q.x, q.z) - Land.Height(p.x, p.z)) > 1.2f) flat = false;
                }
                if (clear && flat) return (p, d);
            }
            return (p, Vector3.forward);
        }

        private static void Face(Vector3 dir)
        {
            GM.Player.transform.rotation = Quaternion.LookRotation(dir);
            PlaytestCommands.LookAt(V(GM.Player.transform.position + dir * 20f + Vector3.up * 1.6f));
        }

        /// <summary>The player at a spot (feet on the ground), the sled behind them along the line, rope-length away.</summary>
        private static Sled Stage(Vector3 spot, Vector3 dir, bool owned = true)
        {
            Sled.ResetRun();
            Vector3 feet = new Vector3(spot.x, Land.Height(spot.x, spot.z), spot.z);
            PlaytestCommands.TeleportTo(V(feet + Vector3.up * 0.1f));
            Face(dir);
            Vector3 at = feet - dir * 2.2f;
            Sled s = Sled.SpawnAt(new Vector3(at.x, Land.Height(at.x, at.z) + 0.3f, at.z), Quaternion.LookRotation(dir).eulerAngles.y);
            return s;
        }

        /// <summary>A rigid stand-in for a small body: 35 kg, 0.55 x 0.28 x 0.7 m.</summary>
        private static Rigidbody Dummy(Vector3 world, Quaternion rot, float mass = 35f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "TestBody";
            go.transform.SetPositionAndRotation(world, rot);
            go.transform.localScale = new Vector3(0.55f, 0.28f, 0.7f);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            junk.Add(go);
            return rb;
        }

        private static void LoadTwo(Sled s)
        {
            Transform t = s.transform;
            Dummy(t.TransformPoint(new Vector3(0f, 0.5f, 0.42f)), t.rotation);
            Dummy(t.TransformPoint(new Vector3(0f, 0.5f, -0.38f)), t.rotation);
        }

        private static IEnumerator Settle(float seconds = 1.2f) => TestRun.Wait(seconds);

        private class Track { public List<float> t = new List<float>(); public List<Vector3> player = new List<Vector3>(), sled = new List<Vector3>(); public List<float> speed = new List<float>(); public List<string> notes = new List<string>(); public List<int> frame = new List<int>(); public List<float> rigid = new List<float>(); }

        /// <summary>Walks the player forward for some metres (real movement code, W held) and records both tracks.</summary>
        private static IEnumerator Walk(Vector3 dir, float metres, Track track, float maxSeconds = 20f)
        {
            PlayerRefs p = GM.Player;
            Vector3 start = p.transform.position;
            float t0 = Time.time;
            p.Movement.TestMoveInput = new Vector2(0f, 1f);
            while (Flat(p.transform.position - start) < metres && Time.time - t0 < maxSeconds)
            {
                if (track != null)
                {
                    track.t.Add(Time.time);
                    track.frame.Add(Time.frameCount);
                    track.rigid.Add(Sled.Instance != null ? Flat(Sled.Instance.Root.linearVelocity) : 0f);
                    track.player.Add(p.transform.position);
                    track.sled.Add(Sled.Instance != null ? Sled.Instance.transform.position : Vector3.zero);
                    track.speed.Add(p.Movement.HorizontalSpeed);
                    Sled sl = Sled.Instance;
                    track.notes.Add(sl == null ? "-" : $"h {sl.transform.position.y - Land.Height(sl.transform.position.x, sl.transform.position.z):0.00} v {sl.Root.linearVelocity.ToString("0.0")} w {sl.Root.angularVelocity.magnitude:0.0} dist {Vector3.Distance(sl.transform.position, p.transform.position):0.00} pv {p.Movement.HorizontalSpeed:0.0}");
                }
                yield return null;
            }
            p.Movement.TestMoveInput = null;
        }

        // ---------- tests ----------

        private static IEnumerator Buy()
        {
            yield return BrainCommands.Setup();
            Sled.ResetRun();
            GM.AddEarnings(100);
            int before = GM.Credits;
            ShopOffer offer = Shop.Get(ShopKind.HandSled, GM, GM.Player.Inventory);
            bool listed = Shop.RackOrder.Contains(ShopKind.HandSled) && offer.Blocked == null;
            bool ok = Shop.TryBuy(ShopKind.HandSled, GM, GM.Player.Inventory, out string msg);
            yield return null;
            Sled s = Sled.Instance;
            float fromShip = s != null ? Flat(s.transform.position - GM.Ship.transform.position) : -1f;
            float fromRamp = s != null ? Vector3.Distance(s.transform.position, GM.Ship.transform.TransformPoint(new Vector3(0f, 0f, -12.5f))) : -1f;
            bool again = Shop.TryBuy(ShopKind.HandSled, GM, GM.Player.Inventory, out string msg2);
            bool blocked = Shop.Get(ShopKind.HandSled, GM, GM.Player.Inventory).Blocked == "Owned";
            run.Pass("Buy", listed && ok && s != null && before - GM.Credits == offer.Price && offer.Price <= Content.HandSledPrice && !again && blocked && fromRamp < 9f,
                $"listed {listed}, bought {ok} for {before - GM.Credits} (list price {Content.HandSledPrice}), sled appears {fromRamp:0.0} m from the ramp foot ({fromShip:0.0} m from the ship), second one refused {!again} ({msg2?.Substring(0, Math.Min(20, msg2.Length))}), store says Owned {blocked}");
            Sled.ResetRun();
        }

        private static IEnumerator Pull()
        {
            yield return BrainCommands.Setup();
            (Vector3 spot, Vector3 dir) = Course();
            Sled s = Stage(spot, dir);
            yield return Settle(0.8f);
            PlayerRefs p = GM.Player;
            bool begun = PlayerCarry.Of(p).Begin(s);
            bool hands = PlayerCarry.LocalActive;
            var tr = new Track();
            yield return Walk(dir, 30f, tr);
            float travelled = Flat(p.transform.position - tr.player[0]);
            float sledTravelled = Flat(s.transform.position - tr.sled[0]);
            float gap = Flat(p.transform.position - s.transform.TransformPoint(new Vector3(0f, 0.45f, 0.98f)));
            // Lateral wobble of the sled off the straight line, and frame-to-frame speed changes of the sled (jitter).
            float lateral = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            foreach (Vector3 q in tr.sled) lateral = Mathf.Max(lateral, Mathf.Abs(Vector3.Dot(q - tr.sled[0], side)));
            float jitter = 0f;
            int worst = 12;
            for (int i = 12; i < tr.t.Count; i++)
            {
                float dt = tr.t[i] - tr.t[i - 1];
                if (dt <= 0f) continue;
                float v1 = Flat(tr.sled[i] - tr.sled[i - 1]) / dt, v0 = Flat(tr.sled[i - 1] - tr.sled[i - 2]) / Mathf.Max(1e-4f, tr.t[i - 1] - tr.t[i - 2]);
                if (Mathf.Abs(v1 - v0) > jitter) { jitter = Mathf.Abs(v1 - v0); worst = i; }
            }
            string around = "";
            for (int i = Mathf.Max(1, worst - 3); i < Mathf.Min(tr.t.Count, worst + 3); i++)
                around += $" [{i} f{tr.frame[i]} dt {(tr.t[i] - tr.t[i - 1]) * 1000f:0.0}ms moved {Flat(tr.sled[i] - tr.sled[i - 1]) * 100f:0.0}cm player {Flat(tr.player[i] - tr.player[i - 1]) * 100f:0.0}cm rb {tr.rigid[i]:0.0}]";
            Debug.Log($"[Sled] worst step {worst}/{tr.t.Count}, jitter {jitter:0.00}:{around}");
            // Sled y bounces?
            float yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 12; i < tr.sled.Count; i++) { yMin = Mathf.Min(yMin, tr.sled[i].y - Land.Height(tr.sled[i].x, tr.sled[i].z)); yMax = Mathf.Max(yMax, tr.sled[i].y - Land.Height(tr.sled[i].x, tr.sled[i].z)); }
            string trouble = "";
            for (int i = 12; i < tr.sled.Count; i++)
            {
                float hh = tr.sled[i].y - Land.Height(tr.sled[i].x, tr.sled[i].z);
                if (hh > 0.4f || hh < -0.3f)
                {
                    trouble = " | HIST " + string.Join(" ; ", Enumerable.Range(0, i / 40).Select(k => tr.notes[k * 40].Substring(0, Mathf.Min(70, tr.notes[k * 40].Length)))) + $" | first trouble frame {i}/{tr.sled.Count} at {tr.sled[i]} ({Flat(tr.sled[i] - tr.sled[0]):0.0} m along): " + string.Join(" || ", tr.notes.Skip(Mathf.Max(0, i - 3)).Take(4));
                    foreach (Collider c in Physics.OverlapSphere(tr.sled[Mathf.Max(0, i - 6)], 1.6f, ~0, QueryTriggerInteraction.Ignore))
                        if (c.GetComponentInParent<Sled>() == null) trouble += $" [near: {c.name} {c.GetType().Name} {c.bounds.size.ToString("0.0")}]";
                    break;
                }
            }
            PlayerCarry.Of(p).Drop();
            if (trouble != "") Debug.Log("[Sled] " + trouble);
            bool ok = begun && hands && travelled >= 29f && sledTravelled >= 26f && gap < 2.2f && lateral < 2.0f && jitter < 6f && (yMax - yMin) < 0.5f;
            run.Pass("Pull", ok, $"player walked {travelled:0.0} m, sled {sledTravelled:0.0} m behind on its rope (gap {gap:0.00} m), sideways wobble {lateral:0.00} m, worst frame-to-frame speed change {jitter:0.0} m/s, height wobble {(yMax - yMin):0.00} m, hands full {hands}{trouble}");
        }

        private static IEnumerator Load()
        {
            yield return BrainCommands.Setup();
            (Vector3 spot, Vector3 dir) = Course();
            Sled s = Stage(spot, dir);
            yield return Settle(0.5f);
            LoadTwo(s);
            yield return Settle(1.2f);
            s.Poll();
            int onboard = s.Cargo.Count;
            PlayerRefs p = GM.Player;
            PlayerCarry.Of(p).Begin(s);
            yield return null;
            var tr = new Track();
            yield return Walk(dir, 30f, tr, 26f);
            yield return Settle(0.8f);
            s.Poll();
            int still = s.Cargo.Count;
            float worst = 0f;
            foreach (GameObject g in junk) if (g != null) worst = Mathf.Max(worst, Vector3.Distance(g.transform.position, s.transform.TransformPoint(Vector3.up * 0.4f)));
            float travelled = Flat(p.transform.position - tr.player[0]);
            PlayerCarry.Of(p).Drop();
            run.Pass("Load", onboard == 2 && still == 2 && travelled >= 28f && worst < 1.2f,
                $"two 35 kg bodies loaded {onboard}, still on after {travelled:0.0} m: {still}, farthest body {worst:0.00} m from the deck middle, cargo {s.CargoMass:0} kg");
        }

        private static IEnumerator Speed()
        {
            yield return BrainCommands.Setup();
            (Vector3 spot, Vector3 dir) = Course();
            Sled s = Stage(spot, dir);
            yield return Settle(0.5f);
            PlayerRefs p = GM.Player;

            // Bare walking speed (no sled).
            Sled.Despawn();
            var bare = new Track();
            yield return Walk(dir, 14f, bare, 10f);
            float v0 = SteadySpeed(bare);

            PlaytestCommands.TeleportTo(V(spot + Vector3.up * 0.1f));
            Face(dir);
            s = Stage(spot, dir);
            yield return Settle(0.5f);
            PlayerCarry.Of(p).Begin(s);
            var empty = new Track();
            yield return Walk(dir, 14f, empty, 14f);
            float v1 = SteadySpeed(empty);
            float f1 = PlayerCarry.SpeedFactor;
            PlayerCarry.Of(p).Drop();

            PlaytestCommands.TeleportTo(V(spot + Vector3.up * 0.1f));
            Face(dir);
            s = Stage(spot, dir);
            yield return Settle(0.5f);
            LoadTwo(s);
            yield return Settle(1.0f);
            s.Poll();
            PlayerCarry.Of(p).Begin(s);
            var loaded = new Track();
            yield return Walk(dir, 14f, loaded, 16f);
            float v2 = SteadySpeed(loaded);
            float f2 = PlayerCarry.SpeedFactor;
            PlayerCarry.Of(p).Drop();

            bool ok = Mathf.Abs(f1 - 0.8f) < 0.001f && Mathf.Abs(f2 - 0.65f) < 0.001f && Mathf.Abs(v1 / v0 - 0.8f) < 0.06f && Mathf.Abs(v2 / v0 - 0.65f) < 0.06f;
            run.Pass("Speed", ok, $"factors empty {f1:0.00} (0.80) loaded {f2:0.00} (0.65); walked {v0:0.00} m/s bare, {v1:0.00} with the empty sled ({v1 / v0:0.00}), {v2:0.00} loaded ({v2 / v0:0.00})");
        }

        private static float SteadySpeed(Track t)
        {
            if (t.speed.Count < 10) return 0f;
            var tail = t.speed.Skip(t.speed.Count / 2).ToList();
            return tail.Average();
        }

        private static IEnumerator Slope()
        {
            yield return BrainCommands.Setup();
            // A steel ramp in the sky, away from everything.
            float stay = 0f, slide = 0f; string notes = "";
            foreach (float angle in new[] { 20f, 32f })
            {
                var ramp = new GameObject("TestRamp");
                junk.Add(ramp);
                ramp.transform.position = new Vector3(0f, 600f, 900f);
                ramp.transform.rotation = Quaternion.Euler(angle, 0f, 0f); // rises toward +z
                var box = ramp.AddComponent<BoxCollider>();
                box.size = new Vector3(8f, 1f, 24f);
                Physics.SyncTransforms();
                Vector3 up = ramp.transform.up, along = ramp.transform.forward;
                Sled s = Sled.SpawnAt(ramp.transform.position + up * 0.8f, 0f);
                // Along the slope, facing up it (the handle uphill).
                s.transform.rotation = Quaternion.LookRotation(along, up);
                LoadTwoOnSlope(s);
                yield return TestRun.Wait(1.0f);
                s.Poll();
                Vector3 p0 = s.transform.position;
                yield return TestRun.Wait(2.5f);
                float moved = Vector3.Distance(s.transform.position, p0); foreach (BoxCollider bc in s.GetComponents<BoxCollider>()) if (bc.name == "Runner" || (bc.sharedMaterial != null && bc.sharedMaterial.name.StartsWith("SledRunners"))) { notes += $" {{rf {bc.sharedMaterial.dynamicFriction:0.00}}}"; break; }
                notes += $" [{angle:0}: loaded {s.Loaded} {s.CargoMass:0} kg, speed {s.Root.linearVelocity.magnitude:0.00}, sleeping {s.Root.IsSleeping()}]";
                bool downhill = Vector3.Dot(s.transform.position - p0, along) > 0f; // the ramp tilts down toward +z (its forward)
                if (angle < 25f) stay = moved; else slide = downhill ? moved : -moved;
                Sled.Despawn();
                foreach (GameObject g in junk.ToArray()) if (g != null && g.name == "TestBody") { UnityEngine.Object.Destroy(g); junk.Remove(g); }
                UnityEngine.Object.Destroy(ramp);
                yield return null;
            }
            run.Pass("Slope", stay < 0.15f && slide > 1.5f, $"loaded sled released on 20 degrees moved {stay:0.00} m in 2.5 s (stays); on 32 degrees it slid back {slide:0.00} m{notes}");
        }

        private static void LoadTwoOnSlope(Sled s)
        {
            Transform t = s.transform;
            Dummy(t.TransformPoint(new Vector3(0f, 0.5f, 0.42f)), t.rotation);
            Dummy(t.TransformPoint(new Vector3(0f, 0.5f, -0.38f)), t.rotation);
        }

        private static IEnumerator Launch()
        {
            yield return BrainCommands.Setup();
            Sled.ResetRun();
            Sled.Buy(GM);
            Sled s = Sled.Instance;
            bool aboardHold = false, aboardPad = false, lost = false;

            // In the hold: rides along (the object goes, the sled stays owned) and is waiting at the next landing.
            s.transform.position = GM.Ship.SpawnPoint.position + Vector3.up * 0.3f;
            Physics.SyncTransforms();
            bool insideHold = GM.Ship.Contains(s.transform.position);
            Sled.OnLaunch(GM);
            bool rode = Sled.Owned && Sled.Instance == null;
            Sled.OnLand(GM);
            aboardHold = insideHold && rode && Sled.Instance != null;

            // On the parking pad: also aboard.
            Sled.Instance.transform.position = BuggyPad.Centre + Vector3.up * 0.4f;
            Sled.OnLaunch(GM);
            Sled.OnLand(GM);
            aboardPad = Sled.Owned && Sled.Instance != null;

            // Outside: lost, and must be bought again.
            Sled.Instance.transform.position = BrainCommands.OpenSpot() + Vector3.up * 0.4f;
            Sled.OnLaunch(GM);
            lost = !Sled.Owned && Sled.Instance == null;
            Sled.OnLand(GM);
            bool stayedLost = Sled.Instance == null;
            bool buyAgain = Shop.Get(ShopKind.HandSled, GM, GM.Player.Inventory).Blocked == null;
            run.Pass("Launch", aboardHold && aboardPad && lost && stayedLost && buyAgain,
                $"in the hold {aboardHold}, on the pad {aboardPad}, left outside -> lost {lost} (not back at landing {stayedLost}, buyable again {buyAgain})");
        }

        /// <summary>A loaded sled in front of the player for a gameshot (real Scuttler carcasses if they fit).</summary>
        public static string Shot()
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            PlayerRefs p = GM.Player;
            Vector3 f = p.transform.forward; f.y = 0f; f.Normalize();
            Vector3 at = p.transform.position + f * 3.2f;
            Sled.ResetRun();
            Sled s = Sled.SpawnAt(new Vector3(at.x, Land.Height(at.x, at.z) + 0.3f, at.z), Quaternion.LookRotation(-f).eulerAngles.y);
            LoadTwo(s);
            return "sled placed in front of the player";
        }
    }
}
