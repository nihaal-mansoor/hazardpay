using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for the new items (docs/ITEMS.md). Play mode, landed:
    ///   exec HazardPay.EditorTools.NewItemCommands.Run all     (Store Call CallRisk Knife Rails Loading Large Thieves Ride Mud Save Winch Trap TrapStalker Smg Suppressor)
    ///   exec HazardPay.EditorTools.NewItemCommands.Report
    ///   exec HazardPay.EditorTools.NewItemCommands.Shot mud|rails|cut|call|store|bundles|trap|trapshut|smg|suppressor   (for a gameshot), then .Release
    /// </summary>
    public static class NewItemCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly TestRun run = new TestRun("NewItems");
        private const string TestSlot = "run-test-items.json";
        private static readonly Vector3 ArenaCentre = new Vector3(0f, 0f, -2000f);

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            if (GM.State != RunState.Landed) return "error: land first (PlaytestCommands.BeginAndLand)";
            bool all = which == "all" || string.IsNullOrEmpty(which);
            var tests = new List<(string, Func<IEnumerator>)>();
            void Add(string name, Func<IEnumerator> body)
            {
                if (all || string.Equals(which, name, StringComparison.OrdinalIgnoreCase)) tests.Add((name, body));
            }
            Add("Store", Store);
            Add("Call", Call);
            Add("CallRisk", CallRisk);
            Add("Knife", Knife);
            Add("Rails", Rails);
            Add("Loading", Loading);
            Add("Large", Large);
            Add("Thieves", BedThieves);
            Add("Ride", RideHome);
            Add("Winch", WinchTest);
            Add("Trap", TrapTest);
            Add("TrapStalker", TrapStalker);
            Add("Smg", SmgTest);
            Add("Suppressor", SuppressorTest);
            Add("Mud", MudTest);
            Add("Save", Save);
            run.Cleanup = Cleanup;
            run.BudgetPerTest = 150f;
            return run.Start(tests);
        }

        public static string Report() => run.Report();

        public static string Release()
        {
            Cleanup();
            return "cleaned up";
        }

        private static void Cleanup()
        {
            if (GM == null || GM.Player == null) return;
            if (CutView.Current != null) UnityEngine.Object.DestroyImmediate(CutView.Current.gameObject);
            PlayerRefs p = GM.Player;
            p.Movement.TestMoveInput = null;
            p.Weapons.DebugTrigger = false;
            Wind.ClearOverride();
            SetSprint(false);
            PlayerCarry.Of(p).Drop();
            Buggy.Despawn();
            Carcass.DestroyAll();
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            foreach (WorldItem w in WorldItem.All.ToArray()) if (w != null) UnityEngine.Object.Destroy(w.gameObject);
            GM.Upgrades = CrewUpgrade.None;
            GM.Worn = WornGear.None;
            GM.MudWarned = false;
            AnimalCall.ResetCooldown();
            if (GM.Spawner != null) GM.Spawner.enabled = true;
            if (GM.Director != null) GM.Director.enabled = true;
            typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false);
        }

        // ---------- helpers ----------

        private static void Teleport(Vector3 at, Vector3 face)
        {
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            face.y = 0f;
            GM.Player.transform.SetPositionAndRotation(at, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
            cc.enabled = true;
            GM.Player.Movement.ResetVelocity();
            GM.Player.Look.ResetPitch();
            if (Land.Streamer != null) Land.Streamer.Refresh(true); // from an arena 2 km away: the ground here needs its collider now
            Physics.SyncTransforms();
        }

        /// <summary>Out on The Flats, nothing else alive near, nothing spawning, can't die.</summary>
        private static Vector3 Field()
        {
            typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, true);
            GM.Spawner.enabled = false;
            GM.Director.enabled = false;
            Vector3 p = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(p, 250f);
            Teleport(p + Vector3.up * 0.1f, Vector3.forward);
            return p;
        }

        /// <summary>A navmesh point this far from the middle, in the same region, on the first bearing that has one.</summary>
        private static bool PointAt(Vector3 centre, float distance, float from, out Vector3 at, out float bearing)
        {
            for (int i = 0; i < 24; i++)
            {
                bearing = from + i * 15f;
                Vector3 p = centre + Quaternion.Euler(0f, bearing, 0f) * Vector3.forward * distance;
                p.y = Land.Height(p.x, p.z);
                if (Regions.At(p) == Regions.At(centre) && NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas))
                {
                    at = hit.position;
                    return true;
                }
            }
            at = centre;
            bearing = 0f;
            return false;
        }

        private static void Fund(int credits)
        {
            GM.TrySpend(GM.Credits);
            GM.AddEarnings(credits);
        }

        private static Vector3 Mean(IEnumerable<Creature> who)
        {
            List<Creature> l = who.Where(c => c != null && !c.IsDead).ToList();
            Vector3 sum = Vector3.zero;
            foreach (Creature c in l) sum += c.transform.position;
            return sum / Mathf.Max(1, l.Count);
        }

        private static void SetSprint(bool on)
        {
            if (on) Settings.ToggleSprint = true;
            var f = typeof(PlayerMovement).GetField("sprintLatched", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (GM != null && GM.Player != null) f?.SetValue(GM.Player.Movement, on);
        }

        // ---------- the store ----------

        private static IEnumerator Store()
        {
            GM.Player.Inventory.LoseCarriedItems();
            Deeds.SetForTest(0);
            GM.Upgrades = CrewUpgrade.None;
            GM.Worn = WornGear.None;
            PlayerInventory inv = GM.Player.Inventory;
            bool start = Shop.IsOpen(ShopKind.AnimalCall, GM) && Shop.IsOpen(ShopKind.SkinningKnife, GM)
                         && !Shop.IsOpen(ShopKind.BedRails, GM) && !Shop.IsOpen(ShopKind.Waders, GM);
            run.Pass("Store start", start, "at the start the call and the knife are on sale, rails and waders are not");
            Deeds.SetForTest(1 << (int)Deed.FirstQuota);
            bool quota = Shop.IsOpen(ShopKind.BedRails, GM) && !Shop.IsOpen(ShopKind.Waders, GM);
            Deeds.SetForTest(1 << (int)Deed.FirstQuota | 1 << (int)Deed.RegionBoss1);
            run.Pass("Store deeds", quota && Shop.IsOpen(ShopKind.Waders, GM), "rails open with the first quota, waders with the Flats boss");

            foreach ((ShopKind kind, int price, string owned) in new[]
                     { (ShopKind.AnimalCall, 80, null), (ShopKind.SkinningKnife, 120, "Owned"), (ShopKind.BedRails, 220, "Installed"), (ShopKind.Waders, 200, "Owned") })
            {
                Fund(price - 1);
                bool poor = !Shop.TryBuy(kind, GM, inv, out _);
                Fund(price);
                ShopOffer before = Shop.Get(kind, GM, inv);
                bool bought = Shop.TryBuy(kind, GM, inv, out string message);
                int left = GM.Credits;
                string after = Shop.Get(kind, GM, inv).Blocked;
                run.Pass("Buy " + kind, poor && before.Price == price && bought && left == 0 && after == owned,
                    $"price {before.Price} (want {price}), refused 1 short, bought {bought}, {left} left, then '{after ?? "for sale"}'");
            }
            bool has = inv.HasTool(ItemKind.Call) && GM.Has(CrewUpgrade.SkinningKnife) && GM.Has(CrewUpgrade.BedRails) && GM.Wears(WornGear.Waders);
            run.Pass("Bought", has, "call in a quick slot, both upgrades on the crew, waders worn");

            // Death: the carried call spills; what's bought for the crew or worn stays.
            inv.SpillAll(GM.Player.transform.position);
            yield return TestRun.Wait(0.3f);
            bool lost = !inv.HasTool(ItemKind.Call) && WorldItem.All.Any(w => w != null && w.Item == Content.AnimalCall);
            bool kept = GM.Has(CrewUpgrade.SkinningKnife) && GM.Has(CrewUpgrade.BedRails) && GM.Wears(WornGear.Waders);
            run.Pass("Death", lost && kept, $"the call drops as a world item ({lost}); knife, rails and waders stay ({kept})");
            WorldItem dropped = WorldItem.All.FirstOrDefault(w => w != null && w.Item == Content.AnimalCall);
            run.Pass("Pickup", dropped != null && inv.TryPickup(dropped) && inv.HasTool(ItemKind.Call), "the dropped call goes back to a quick slot");
            Deeds.SetForTest(0);
        }

        // ---------- the Animal Call ----------

        private static IEnumerator Call()
        {
            Vector3 me = Field();
            AnimalCall.ResetCooldown();
            if (!PointAt(me, 95f, 0f, out Vector3 at, out float bearing)) { run.Pass("Call", false, "no spot for a herd"); yield break; }
            // Worst case for "arrives calm": the wind carries your scent to the herd.
            Vector3 toHerd = at - me;
            Wind.Override(Mathf.Atan2(toHerd.x, toHerd.z) * Mathf.Rad2Deg, 0.7f, true);
            KiterHerd herd = GM.Spawner.SpawnHerd(Content.Kiter, at, 5);
            yield return TestRun.Wait(1.5f);

            float start = Senses.Flat(Mean(herd.Members) - me);
            int noises = 0;
            void Heard(Vector3 p, float r) => noises++;
            Noise.Made += Heard;
            AnimalCall.Blow(GM.Player);
            Noise.Made -= Heard;
            bool walking = herd.Members.All(c => c.Called);
            float cooldown = AnimalCall.CooldownLeft;
            run.Pass("Call answered", walking && noises == 0 && cooldown > 59f,
                $"herd at {start:0} m is walking ({walking}), Noise events {noises}, cooldown {cooldown:0} s");

            float until = Time.time + 45f;
            float spot = Senses.Flat(herd.Centre - me);
            bool alarmed = false;
            while (Time.time < until && herd.Members.Any(c => c != null && c.Called))
            {
                alarmed |= herd.Members.Any(c => c != null && c.Disposition == Disposition.Fleeing);
                yield return null;
            }
            yield return TestRun.Wait(3f);
            float end = Senses.Flat(Mean(herd.Members) - me);
            alarmed |= herd.Members.Any(c => c != null && c.Disposition == Disposition.Fleeing);
            run.Pass("Call arrives", spot > 28f && spot < 32f && end > 20f && end < 42f && !alarmed,
                $"grazing spot {spot:0.0} m away, herd went {start:0} -> {end:0} m, fled: {alarmed}");

            // Once a day: with the herd far off again it says no.
            foreach (Creature c in herd.Members) if (c != null) { c.GetComponent<NavMeshAgent>().Warp(at + UnityEngine.Random.insideUnitSphere * 3f); c.Brain.Awareness.Clear(); c.Brain.Awareness.Alarmed = false; }
            yield return TestRun.Wait(0.5f);
            CallAnswer again = AnimalCall.Answer(me);
            run.Pass("Call once a day", again == CallAnswer.HeardBefore, "second call to the same herd: " + again);

            foreach (Creature c in herd.Members) if (c != null) { c.CalledDay = 0; c.Brain.Awareness.Alarmed = true; }
            CallAnswer scared = AnimalCall.Answer(me);
            run.Pass("Call alarmed", scared == CallAnswer.Nothing, "an alarmed herd: " + scared);
            foreach (Creature c in herd.Members) if (c != null) c.Brain.Awareness.Alarmed = false;
            CallAnswer calm = AnimalCall.Answer(me);
            run.Pass("Call calm again", calm == CallAnswer.Coming, "the same herd calm, on a new day: " + calm);

            AnimalCall.ResetCooldown();
            Bounds ship = GM.Ship.Interior;
            Teleport(new Vector3(ship.center.x, ship.min.y + 1.4f, ship.center.z), Vector3.forward);
            AnimalCall.Blow(GM.Player);
            run.Pass("Call aboard", AnimalCall.CooldownLeft == 0f, "refused inside the ship (no cooldown spent)");
        }

        private static IEnumerator CallRisk()
        {
            Vector3 me = Field();
            if (!PointAt(me, 45f, 0f, out Vector3 a, out float bearing) || !PointAt(me, 45f, bearing + 120f, out Vector3 b, out _)
                || !PointAt(me, 80f, bearing + 210f, out Vector3 far, out _)) { run.Pass("CallRisk", false, "no spots"); yield break; }
            Creature lizard = GM.Spawner.SpawnAt(Content.Chameleon, a, false);
            Creature scuttler = GM.Spawner.SpawnAt(Content.Scuttler, b, false);
            Creature distant = GM.Spawner.SpawnAt(Content.Scuttler, far, false);
            yield return TestRun.Wait(1f);
            float l0 = Senses.Flat(lizard.transform.position - me), s0 = Senses.Flat(scuttler.transform.position - me);
            CallAnswer answer = AnimalCall.Answer(me);
            bool told = scuttler.Called && !distant.Called;
            float l1 = l0, s1 = s0, until = Time.time + 14f;
            while (Time.time < until)
            {
                l1 = Mathf.Min(l1, Senses.Flat(lizard.transform.position - me));
                s1 = Mathf.Min(s1, Senses.Flat(scuttler.transform.position - me));
                yield return null;
            }
            run.Pass("CallRisk", answer == CallAnswer.Nothing && told && l0 - l1 > 10f && s0 - s1 > 10f,
                $"no grazer: {answer}; Chameleon {l0:0} -> {l1:0} m, Scuttler {s0:0} -> {s1:0} m, the one at 80 m not told ({!distant.Called})");
        }

        // ---------- the Skinning Knife ----------

        private static Carcass Kill(CreatureData data, Vector3 at)
        {
            Creature c = GM.Spawner.SpawnAt(data, at, false, false, false, CreatureVariant.Normal);
            if (c == null) return null;
            c.TakeHit(new HitInfo { Damage = 99999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            return Carcass.All.LastOrDefault();
        }

        private static IEnumerator Knife()
        {
            Vector3 me = Field();
            var lines = new List<string>();
            bool ok = true;
            // 4 cm beside the seam is forgiven, 6 cm only with the knife, 8 cm never.
            foreach ((string name, float offset) in new[] { ("4 cm beside", 0.04f), ("6 cm beside", 0.06f), ("8 cm beside", 0.08f) })
                foreach (bool knife in new[] { false, true })
                {
                    GM.Upgrades = knife ? CrewUpgrade.SkinningKnife : CrewUpgrade.None;
                    Carcass c = Kill(Content.Kiter, me + Vector3.forward * 3f);
                    if (c == null) { run.Pass("Knife", false, "no carcass"); yield break; }
                    yield return null;
                    CutView v = CutView.Begin(c);
                    if (v == null) { run.Pass("Knife", false, "no cut view"); yield break; }
                    v.ScriptedOffset = offset; v.ScriptedSide = -1f; v.SpeedScale = 4f;
                    List<OrganInstance> organs = v.Organs;
                    float t = Time.realtimeSinceStartup;
                    while (v != null && Time.realtimeSinceStartup - t < 40f)
                    {
                        if (v.SeamDone && v.ScriptedOffset != 0f) v.ScriptedOffset = 0f; // only the knife is tested here: steady pulls
                        yield return null;
                    }
                    int nicked = organs.Count(o => o.Condition != OrganCondition.Intact);
                    bool good = nicked > 0 == offset > (knife ? CutView.SkinningNickDistance : CutView.NickDistance);
                    ok &= good;
                    lines.Add($"{name}{(knife ? " with the knife" : "")}: {nicked} spoiled{(good ? "" : " (WRONG)")}");
                    Carcass.DestroyAll();
                    yield return null;
                }
            run.Pass("Knife", ok, string.Join("; ", lines));
        }

        // ---------- Bed Rails ----------

        private static int strapped;

        /// <summary>Loads medium bodies into a buggy's bed, drives a rough course by hand-stepped physics, counts what stayed.</summary>
        private static string Haul(int bodies, bool rails, out int stayed)
        {
            stayed = 0;
            strapped = 0;
            GM.Upgrades = rails ? CrewUpgrade.BedRails : CrewUpgrade.None;
            var list = new List<Carcass>();
            for (int i = 0; i < bodies; i++) list.Add(Kill(Content.Kiter, GM.Player.transform.position + Vector3.forward * (6f + i * 3f)));
            if (list.Any(c => c == null)) return "no carcass";

            SimulationMode previous = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            Buggy.ManualStepping = true;
            var floor = new GameObject("HaulFloor").AddComponent<BoxCollider>();
            floor.center = ArenaCentre + Vector3.down;
            floor.size = new Vector3(600f, 2f, 600f);
            try
            {
                Buggy.Despawn();
                Buggy b = Buggy.SpawnAt(ArenaCentre + Vector3.up * 0.6f, 0f, true);
                void Tick(float throttle, float steer)
                {
                    b.SetInput(throttle, steer, 0f, false);
                    b.Bed.LashStep();
                    b.PhysicsStep(0.02f);
                    Physics.Simulate(0.02f);
                }
                Physics.SyncTransforms();
                for (int i = 0; i < 100; i++) Tick(0f, 0f);
                for (int i = 0; i < list.Count; i++)
                {
                    // Lowered in one at a time, as a player does it: just over the rails, alternately left and right.
                    Carcass c = list[i];
                    float height = 1.5f + (rails ? BuggyPlaceholderModel.RailRaise : 0f) + (i / 2) * 0.2f;
                    // Lengthwise, placed by the middle of the body (its pivot is at the feet).
                    c.transform.rotation = b.transform.rotation;
                    Physics.SyncTransforms();
                    var box = c.GetComponent<BoxCollider>();
                    Vector3 middle = c.transform.TransformPoint(box.center);
                    c.transform.position += b.transform.TransformPoint(new Vector3(0f, height + box.size.y / 2f - 0.6f, -1.7f)) - middle;
                    foreach (Rigidbody r in c.GetComponentsInChildren<Rigidbody>()) { r.linearVelocity = r.angularVelocity = Vector3.zero; }
                    Physics.SyncTransforms();
                    for (int k = 0; k < 60; k++) Tick(0f, 0f);
                }
                for (int k = 0; k < 100; k++) Tick(0f, 0f);
                b.Bed.Poll();
                int settled = list.Count(c => c.Stowed || b.Bed.Holds(c.Root.worldCenterOfMass));
                float top = 0f;
                // 24 s: pull away, weave, a hard turn each way, brake.
                for (int k = 0; k < 1200; k++)
                {
                    float t = k * 0.02f;
                    float target = t > 21f ? 0f : 9f;
                    float steer = t < 4f ? 0f : t < 12f ? Mathf.Sin((t - 4f) * 1.6f) * 0.6f : t < 16f ? 0.8f : t < 20f ? -0.8f : 0f;
                    Tick(t > 21f ? (b.ForwardSpeed > 0.5f ? -1f : 0f) : Mathf.Clamp((target - b.ForwardSpeed) * 0.9f, -1f, 1f), steer);
                    top = Mathf.Max(top, b.ForwardSpeed);
                }
                for (int k = 0; k < 100; k++) Tick(0f, 0f);
                stayed = list.Count(c => c.Stowed || b.Bed.Holds(c.Root.worldCenterOfMass));
                strapped = list.Count(c => c.Stowed);
                return $"{stayed}/{bodies} stayed ({list.Count(c => c.Stowed)} strapped, {settled} settled in, top {top:0.0} m/s, tilt {b.Tilt:0})";
            }
            finally
            {
                Buggy.Despawn();
                UnityEngine.Object.DestroyImmediate(floor.gameObject);
                Buggy.ManualStepping = false;
                Physics.simulationMode = previous;
                Carcass.DestroyAll();
            }
        }

        /// <summary>Diagnostic: the size of a dead body of each medium species.</summary>
        public static string Sizes()
        {
            Vector3 me = Field();
            var lines = new List<string>();
            foreach (CreatureData d in new[] { Content.Kiter, Content.Chameleon })
                for (int i = 0; i < 3; i++)
                {
                    Carcass c = Kill(d, me + Vector3.forward * (5f + i * 4f));
                    var box = c.GetComponent<BoxCollider>();
                    lines.Add($"{d.displayName}: {Vector3.Scale(box.size, c.transform.lossyScale)} centre {box.center} mass {c.Mass:0}");
                }
            Cleanup();
            return string.Join("\n", lines);
        }

        /// <summary>Tuning: exec ... NewItemCommands.HaulTable "0.3" prints what stays for 4 and 6 bodies with rails raised that far.</summary>
        public static string HaulTable(string raise)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            float was = BuggyPlaceholderModel.RailRaise;
            BuggyPlaceholderModel.RailRaise = float.Parse(raise, System.Globalization.CultureInfo.InvariantCulture);
            Field();
            var lines = new List<string>();
            foreach (int n in new[] { 4, 6 })
                foreach (bool rails in new[] { false, true })
                    for (int trial = 0; trial < 3; trial++)
                        lines.Add($"{n} bodies, rails {rails}: {Haul(n, rails, out _)}");
            BuggyPlaceholderModel.RailRaise = was;
            Cleanup();
            return string.Join("\n", lines);
        }

        private static IEnumerator Rails()
        {
            Field();
            yield return null;
            var with = new List<int>();
            var without = new List<int>();
            var fifth = new List<int>();
            for (int trial = 0; trial < 3; trial++)
            {
                Haul(6, true, out _);
                with.Add(strapped);
                Haul(4, false, out _);
                without.Add(strapped);
                Haul(5, false, out _);
                fifth.Add(strapped);
                yield return null;
            }
            run.Pass("Rails haul", with.All(x => x == 6) && without.All(x => x == 4) && fifth.All(x => x == 4),
                $"medium (about 120 kg) bodies strapped after a 24 s drive: 6 with rails {string.Join(",", with)}; 4 without {string.Join(",", without)}; 5 without {string.Join(",", fifth)} (the fifth stays loose)");

            // Fitted at once on a standing buggy, and at the next spawn; the sensor grows.
            GM.Upgrades = CrewUpgrade.None;
            Buggy.Despawn();
            yield return null;
            Buggy b = Buggy.SpawnAt(ArenaCentre + Vector3.up * 0.6f, 0f, true);
            bool plain = !b.Bed.Raised;
            Vector3 high = new Vector3(0f, 1.95f, -1.7f);
            bool lowSensor = !b.Bed.Holds(b.transform.TransformPoint(high));
            Vector3 inertia = b.Body.inertiaTensor;
            GM.Upgrades = CrewUpgrade.BedRails;
            yield return TestRun.Wait(0.2f);
            bool fitted = b.Bed.Raised && b.Bed.Holds(b.transform.TransformPoint(high));
            bool same = (b.Body.inertiaTensor - inertia).magnitude < 1f;
            Buggy.Despawn();
            yield return null;
            b = Buggy.SpawnAt(ArenaCentre + Vector3.up * 0.6f, 0f, true);
            bool spawned = b.Bed.Raised;
            run.Pass("Rails fitting", plain && lowSensor && fitted && same && spawned,
                $"none before ({plain}), fitted at once ({fitted}), at the next spawn ({spawned}), sensor grew ({lowSensor}), handling inertia unchanged ({same})");
            Buggy.Despawn();
        }

        /// <summary>Standing at the side or the tail with a body in your arms (the player's own carry): letting go puts it in.</summary>
        private static IEnumerator Loading()
        {
            Vector3 field = Field();
            GM.Upgrades = CrewUpgrade.BedRails;
            // A flat floor of its own: the country slopes too much to judge a drop.
            var floor = new GameObject("LoadingFloor").AddComponent<BoxCollider>();
            floor.center = ArenaCentre + Vector3.down;
            floor.size = new Vector3(200f, 2f, 200f);
            PlayerRefs p = GM.Player;
            foreach ((string name, Vector3 stand, Vector3 face) in new[]
                     { ("over the side", new Vector3(-1.75f, 0f, -1.7f), Vector3.right), ("over the tail", new Vector3(0f, 0f, -3.35f), Vector3.forward) })
            {
                Buggy.Despawn();
                yield return null;
                Teleport(ArenaCentre + new Vector3(8f, 0.1f, 0f), Vector3.forward);
                Buggy b = Buggy.SpawnAt(ArenaCentre + Vector3.up * 0.6f, 0f, true); // a fresh one: a shoved buggy rolls
                yield return TestRun.Wait(2f);
                Vector3 at = b.transform.TransformPoint(stand);
                at.y = ArenaCentre.y + 0.1f;
                Teleport(at, b.transform.TransformDirection(face));
                Carcass c = Kill(Content.Kiter, field + Vector3.forward * 8f); // (spawned on the navmesh, then brought here)
                if (c == null) { run.Pass("Loading " + name, false, "no carcass"); break; }
                // It starts where the arms hold it: above the bed, on the player's side of it.
                c.transform.position = b.transform.TransformPoint(new Vector3(name.EndsWith("side") ? -0.5f : 0f, 1.1f, name.EndsWith("side") ? -1.7f : -2.2f));
                c.Root.position = c.transform.position;
                Physics.SyncTransforms();
                PlayerCarry carry = PlayerCarry.Of(p);
                carry.Begin(c);
                SetPitch(p, -35f);
                yield return TestRun.Wait(0.8f);
                Vector3 held = b.transform.InverseTransformPoint(c.Root.worldCenterOfMass);
                carry.Drop();
                yield return TestRun.Wait(2f);
                bool strapped = c.Stowed, holds = b.Bed.Holds(c.Root.worldCenterOfMass);
                run.Pass("Loading " + name, holds && strapped,
                    $"held at {held:0.00}, let go: in the bed {holds}, strapped {strapped}, at {b.transform.InverseTransformPoint(c.Root.worldCenterOfMass):0.00}");
                // And out again: lifting it unwraps it.
                carry.Begin(c);
                yield return TestRun.Wait(0.5f);
                int shown = c.GetComponentsInChildren<Renderer>().Count(r => r.enabled);
                run.Pass("Unwrap " + name, strapped && !c.Stowed && shown > 1, $"strapped before {strapped}, after lifting {c.Stowed}, renderers on {shown}");
                carry.Drop();
                Carcass.DestroyAll();
                SetPitch(p, 0f);
            }
            GameObject rails = Buggy.Instance != null ? Buggy.Instance.transform.Find("BedRailsUpper")?.gameObject : null;
            int solid = rails != null ? rails.GetComponentsInChildren<Collider>().Count(c => c.enabled) : -1;
            run.Pass("Rails add no walls", solid == 0, $"{solid} colliders on the raised planks, so a carried body meets the same buggy as before");
            Buggy.Despawn();
            UnityEngine.Object.DestroyImmediate(floor.gameObject);
        }

        // ---------- the bed: large bodies, thieves, the ride home ----------

        private static BoxCollider Floor()
        {
            var floor = new GameObject("BedFloor").AddComponent<BoxCollider>();
            floor.center = ArenaCentre + Vector3.down;
            floor.size = new Vector3(200f, 2f, 200f);
            return floor;
        }

        private static void Put(Carcass c, Vector3 middle, Quaternion turn)
        {
            c.transform.rotation = turn;
            Physics.SyncTransforms();
            var box = c.GetComponent<BoxCollider>();
            c.transform.position += middle - c.transform.TransformPoint(box.center);
            foreach (Rigidbody r in c.GetComponentsInChildren<Rigidbody>()) if (!r.isKinematic) { r.linearVelocity = r.angularVelocity = Vector3.zero; }
            Physics.SyncTransforms();
        }

        /// <summary>Lowers a fresh body into the bed and waits for it to settle.</summary>
        private static IEnumerator Load(Buggy b, List<Carcass> into, CreatureData data, Vector3 field, float height = 1.6f)
        {
            Carcass c = Kill(data, field + new Vector3(6f, 0f, 8f));
            into.Add(c);
            if (c == null) yield break;
            yield return null;
            Put(c, b.transform.TransformPoint(new Vector3(0f, height, -1.7f)), b.transform.rotation);
            yield return TestRun.Wait(2.5f);
        }

        /// <summary>The deepest two bodies are into each other (metres).</summary>
        private static float Overlap(IReadOnlyList<Carcass> bodies)
        {
            float worst = 0f;
            Physics.SyncTransforms();
            for (int i = 0; i < bodies.Count; i++)
                for (int j = i + 1; j < bodies.Count; j++)
                    foreach (Collider a in bodies[i].GetComponentsInChildren<Collider>())
                        foreach (Collider b in bodies[j].GetComponentsInChildren<Collider>())
                            if (a.enabled && b.enabled && Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float d))
                                worst = Mathf.Max(worst, d);
            return worst;
        }

        private static IEnumerator Large()
        {
            Vector3 field = Field();
            BoxCollider floor = Floor();
            Teleport(ArenaCentre + new Vector3(20f, 0.1f, 0f), Vector3.forward);
            var lines = new List<string>();
            bool ok = true;
            foreach (bool rails in new[] { false, true })
            {
                GM.Upgrades = rails ? CrewUpgrade.BedRails : CrewUpgrade.None;
                Buggy.Despawn();
                yield return null;
                Buggy b = Buggy.SpawnAt(ArenaCentre + Vector3.up * 0.6f, 0f, true);
                yield return TestRun.Wait(2f);
                var bodies = new List<Carcass>();
                // Fill it until only two slots are free, then try the large one.
                int first = b.Bed.Capacity - 2;
                for (int i = 0; i < first; i++) yield return Load(b, bodies, Content.Kiter, field);
                int before = b.Bed.FreeSlots, refused = b.Bed.Refused;
                yield return Load(b, bodies, Content.Rustback, field);
                Carcass big = bodies[bodies.Count - 1];
                bool away = !b.Bed.Holds(big.Root.worldCenterOfMass) && b.Bed.Refused > refused && b.Bed.LargeAboard == 0 && b.Bed.FreeSlots == 2;
                // One bundle out: three free, and it goes in.
                Carcass taken = bodies[0];
                taken.Unstow();
                UnityEngine.Object.Destroy(taken.gameObject);
                bodies.RemoveAt(0);
                yield return TestRun.Wait(0.5f);
                int three = b.Bed.FreeSlots;
                yield return TestRun.Wait(0.2f);
                Put(big, b.transform.TransformPoint(new Vector3(0f, 2f, -1.7f)), b.transform.rotation);
                yield return TestRun.Wait(3f);
                int left = b.Bed.FreeSlots, aboard = b.Bed.LargeAboard;
                bool lies = !big.Stowed && b.Bed.Holds(big.Root.worldCenterOfMass);
                for (int i = 0; i < left; i++) yield return Load(b, bodies, Content.Kiter, field, 2.4f);
                int strappedNow = bodies.Count(c => c.Stowed);
                bool good = before == 2 && away && three == 3 && aboard == 1 && lies && left == b.Bed.Capacity - (first - 1) - 3 && strappedNow == first - 1 + left && b.Tilt < 30f;
                ok &= good;
                lines.Add($"rails {rails}: mass {big.Mass:0} kg; with {before} free it was turned away {away}; with {three} free it went in ({aboard}, lying {lies}), {left} still free, {strappedNow} bundles strapped, tilt {b.Tilt:0}");
                Buggy.Despawn();
                Carcass.DestroyAll();
                yield return TestRun.Wait(0.3f);
            }
            run.Pass("Large body", ok, string.Join("; ", lines));
            UnityEngine.Object.DestroyImmediate(floor.gameObject);
        }

        private static IEnumerator BedThieves()
        {
            Vector3 field = Field();
            Vector3 spot = field;
            int plan = Scavenger.PlanOverride;
            Scavenger.PlanOverride = 2;
            try
            {
                Teleport(spot + Vector3.back * 40f + Vector3.up * 0.1f, Vector3.forward);
                Buggy.Despawn();
                yield return null;
                Buggy b = Buggy.SpawnAt(spot + Vector3.up * 0.8f, 0f, true);
                yield return TestRun.Wait(2f);
                var bodies = new List<Carcass>();
                yield return Load(b, bodies, Content.Kiter, field + Vector3.left * 20f, 1.4f);
                Carcass body = bodies[0];
                bool strappedIn = body.Stowed;
                // Someone stands by: it is left alone.
                Vector3 beside = b.transform.position + Vector3.left * 4f;
                Teleport(new Vector3(beside.x, Land.Height(beside.x, beside.z) + 0.1f, beside.z), Vector3.right);
                Vector3 from = b.transform.position + Vector3.right * 14f;
                Creature thief = GM.Spawner.SpawnAt(Content.Scuttler, new Vector3(from.x, Land.Height(from.x, from.z) + 0.2f, from.z), false, false, false, CreatureVariant.Normal);
                yield return TestRun.Wait(0.6f);
                thief.Brain.Needs.Frozen = true;
                thief.Brain.Needs.Hunger = 0.3f;
                Scavenger sc = thief.Brain.Get<Scavenger>();
                yield return TestRun.Wait(10f);
                bool safe = body.Stowed && sc.Tears == 0;
                // Everyone leaves.
                Teleport(spot + Vector3.back * 60f + Vector3.up * 0.1f, Vector3.forward);
                float until = Time.time + 60f, began = -1f, took = -1f;
                int tries = 0; // a startled thief runs and starts over: only the try that succeeds is timed
                while (Time.time < until && sc.Tears == 0)
                {
                    if (sc.Phase != Scavenger.Step.Tear) began = -1f;
                    else if (began < 0f) { began = Time.time; tries++; }
                    yield return null;
                }
                if (began > 0f) took = Time.time - began;
                Vector3 start = body.Root.position;
                yield return TestRun.Wait(5f);
                bool gone = !body.Stowed && !b.Bed.Holds(body.Root.worldCenterOfMass);
                run.Pass("Bed thieves", strappedIn && safe && sc.Tears == 1 && took > 3.8f && took < 5f && gone,
                    $"strapped {strappedIn}; left alone with a contractor 4 m away {safe}; unattended it tore the straps in {took:0.0} s ({tries} tries) and hauled it off {gone} ({Senses.Flat(body.Root.position - start):0.0} m in 5 s)"
                    + (sc.Tears == 1 ? "" : $"; the thief: {ThiefLine(b, thief, body)}"));
                UnityEngine.Object.Destroy(thief.gameObject);
            }
            finally { Scavenger.PlanOverride = plan; }
            Buggy.Despawn();
        }

        private static string ThiefLine(Buggy b, Creature thief, Carcass body)
        {
            Scavenger sc = thief.Brain.Get<Scavenger>();
            Vector3 at = b.transform.InverseTransformPoint(thief.transform.position), lies = b.transform.InverseTransformPoint(body.Root.worldCenterOfMass);
            return $"{sc.Phase}, at {at.x:0.0},{at.z:0.0} beside the buggy, the body at {lies.x:0.00},{lies.z:0.00}, {Senses.Flat(thief.transform.position - body.Root.worldCenterOfMass):0.00} m apart, "
                 + $"radius {thief.BodyRadius:0.00} + {body.HoldRadius:0.00}, {thief.Brain.Awareness.Stage}; {string.Join(" | ", thief.Brain.Awareness.Log.Skip(Mathf.Max(0, thief.Brain.Awareness.Log.Count - 5)))}";
        }

        /// <summary>exec NewItemCommands.ThiefSides: how long a Scuttler needs to a strapped bundle from eight sides, the body on either side of the bed.</summary>
        public static string ThiefSides(string count)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            run.Cleanup = Cleanup;
            run.BudgetPerTest = 60f + int.Parse(count) * 45f;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Sides", () => Sides(int.Parse(count))) });
        }

        private static IEnumerator Sides(int count)
        {
            Vector3 field = Field();
            int plan = Scavenger.PlanOverride;
            Scavenger.PlanOverride = 2;
            int good = 0;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    BrainCommands.ClearAround(field, 250f);
                    Carcass.DestroyAll();
                    Buggy.Despawn();
                    yield return null;
                    Teleport(field + Vector3.back * 60f + Vector3.up * 0.1f, Vector3.forward);
                    Buggy b = Buggy.SpawnAt(field + Vector3.up * 0.8f, 0f, true);
                    yield return TestRun.Wait(1.5f);
                    var bodies = new List<Carcass>();
                    yield return Load(b, bodies, Content.Kiter, field + Vector3.left * 20f, 1.4f);
                    Vector3 from = field + Quaternion.Euler(0f, i * 360f / count, 0f) * Vector3.right * 14f;
                    Creature thief = GM.Spawner.SpawnAt(Content.Scuttler, new Vector3(from.x, Land.Height(from.x, from.z) + 0.2f, from.z), false, false, false, CreatureVariant.Normal);
                    yield return TestRun.Wait(0.5f);
                    thief.Brain.Needs.Frozen = true;
                    thief.Brain.Needs.Hunger = 0.3f;
                    Scavenger sc = thief.Brain.Get<Scavenger>();
                    float t0 = Time.time;
                    while (Time.time - t0 < 35f && sc.Tears == 0) yield return null;
                    if (sc.Tears == 1) good++;
                    run.Add($"info  from {i * 360 / count}: torn {sc.Tears == 1} after {Time.time - t0:0.0} s; {ThiefLine(b, thief, bodies[0])}");
                    UnityEngine.Object.Destroy(thief.gameObject);
                    yield return null;
                }
            }
            finally { Scavenger.PlanOverride = plan; }
            run.Pass("Sides", good == count, $"{good} of {count} thieves got the body out of the bed");

            // No hiding behind it: a hunter straight across comes round to the contractor on the far side.
            Carcass.DestroyAll();
            Buggy car = Buggy.Instance;
            int found = 0;
            var times = new List<string>();
            foreach (Vector3 mine in new[] { new Vector3(2.2f, 0f, 0.1f), new Vector3(-2.2f, 0f, 0.1f), new Vector3(0f, 0f, -4f), new Vector3(0f, 0f, 4.3f) })
            {
                BrainCommands.ClearAround(field, 250f);
                yield return null;
                Vector3 me = car.transform.TransformPoint(mine), from = car.transform.TransformPoint(mine.normalized * -9f + Vector3.forward * 0.1f);
                Teleport(new Vector3(me.x, Land.Height(me.x, me.z) + 0.1f, me.z), car.transform.position - me);
                Creature hunter = GM.Spawner.SpawnAt(Content.Scuttler, new Vector3(from.x, Land.Height(from.x, from.z) + 0.2f, from.z), false, false, false, CreatureVariant.Normal);
                yield return TestRun.Wait(0.5f);
                hunter.Provoke(GM.Player.transform.position, null);
                float t1 = Time.time, nearest = 99f;
                while (Time.time - t1 < 12f && nearest > 2f)
                {
                    nearest = Mathf.Min(nearest, Senses.Flat(hunter.transform.position - GM.Player.transform.position));
                    yield return null;
                }
                if (nearest <= 2f) found++;
                times.Add($"{Time.time - t1:0.0} s ({nearest:0.0} m)");
                UnityEngine.Object.Destroy(hunter.gameObject);
            }
            run.Pass("No hiding place", found == 4, $"a hunter got round the parked buggy in {string.Join(", ", times)}");
            Buggy.Despawn();
        }

        /// <summary>Bodies strapped in a buggy on the pad ride home side by side, and a save round trip leaves them that way.</summary>
        private static IEnumerator RideHome()
        {
            Vector3 field = Field();
            RunSave.UseSlot(TestSlot);
            try
            {
                GM.Upgrades = CrewUpgrade.BedRails;
                Buggy.Despawn();
                yield return null;
                Buggy b = Buggy.SpawnAt(BuggyPad.Centre + Vector3.up * 0.7f, 0f, true);
                yield return TestRun.Wait(2f);
                var bodies = new List<Carcass>();
                for (int i = 0; i < 6; i++) yield return Load(b, bodies, Content.Kiter, field);
                int tied = bodies.Count(c => c.Stowed);
                Teleport(GM.Ship.SpawnPoint.position, Vector3.forward);
                GM.LaunchNow();
                yield return null;
                List<Carcass> aboard = Carcass.Aboard();
                float overlap = Overlap(aboard);
                run.Pass("Ride home", tied == 6 && GM.State == RunState.Orbit && aboard.Count == 6 && aboard.All(c => !c.Stowed) && overlap < 0.05f,
                    $"{tied} strapped on the pad; {aboard.Count} in the hold after launch, deepest overlap {overlap:0.000} m");
                yield return TestRun.Wait(2f);
                while (ShipCinematic.Playing) yield return null;
                int still = Carcass.Aboard().Count;
                RunSaveData d = GM.CaptureSave(false);
                RunSave.Write(d);
                bool read = RunSave.TryLoad(out RunSaveData back, out string error);
                // Stack two on one spot in the save: they still must not come back inside each other.
                if (read && back.bodies.Length > 1) back.bodies[1].pos = back.bodies[0].pos;
                if (read) GM.ApplySave(back);
                yield return null;
                List<Carcass> loaded = Carcass.Aboard();
                overlap = Overlap(loaded);
                run.Pass("Save bodies", read && still == 6 && loaded.Count == 6 && overlap < 0.05f,
                    $"{still} saved, {loaded.Count} back, deepest overlap {overlap:0.000} m {error}");
            }
            finally
            {
                RunSave.Delete();
                RunSave.UseSlot(null);
            }
            Carcass.DestroyAll();
            GM.Upgrades = CrewUpgrade.None;
            PlaytestCommands.BeginAndLand();
            yield return TestRun.Wait(1f);
        }

        private static void SetPitch(PlayerRefs p, float degrees)
        {
            Vector3 eye = p.Camera.transform.position;
            Vector3 flat = p.transform.forward;
            Vector3 to = eye + Quaternion.AngleAxis(degrees, p.transform.right) * flat * 5f;
            PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", to.x, to.y, to.z));
        }

        // ---------- the winch ----------

        private static IEnumerator WinchTest()
        {
            Vector3 field = Field();
            PlayerInventory inv = GM.Player.Inventory;
            GM.Upgrades = CrewUpgrade.None;
            Deeds.SetForTest(1 << (int)Deed.RegionBoss1);
            bool shut = !Shop.IsOpen(ShopKind.Winch, GM);
            Deeds.SetForTest(1 << (int)Deed.RegionBoss1 | 1 << (int)Deed.RegionBoss2);
            Fund(599);
            bool poor = !Shop.TryBuy(ShopKind.Winch, GM, inv, out _);
            Fund(600);
            int price = Shop.Get(ShopKind.Winch, GM, inv).Price;
            bool bought = Shop.TryBuy(ShopKind.Winch, GM, inv, out _);
            string after = Shop.Get(ShopKind.Winch, GM, inv).Blocked;
            run.Pass("Winch store", shut && poor && price == 600 && bought && GM.Credits == 0 && after == "Installed",
                $"shut before the Bloomfen boss {shut}, price {price}, refused 1 short {poor}, bought {bought}, then '{after}'");
            Deeds.SetForTest(0);

            BoxCollider floor = Floor();
            Buggy.Despawn();
            yield return null;
            Buggy b = Buggy.SpawnAt(ArenaCentre + Vector3.up * 0.6f, 0f, true);
            yield return TestRun.Wait(2f);
            BuggyWinch winch = b.Winch;
            var hook = b.GetComponentInChildren<BuggyHook>();
            PlayerRefs p = GM.Player;
            Teleport(b.transform.TransformPoint(new Vector3(1.6f, 0f, -3.4f)) + Vector3.down * 0.3f, Vector3.left);

            foreach ((string name, CreatureData data, Vector3 from) in new[]
                     { ("medium behind", Content.Kiter, new Vector3(0f, 0f, -7.5f)), ("large behind", Content.Rustback, new Vector3(0.5f, 0f, -7.6f)),
                       ("medium beside", Content.Kiter, new Vector3(-3.5f, 0f, -4f)) })
            {
                Carcass c = Kill(data, field + new Vector3(6f, 0f, 8f));
                if (c == null) { run.Pass("Winch " + name, false, "no carcass"); continue; }
                yield return null;
                Vector3 at = b.transform.TransformPoint(from);
                Put(c, new Vector3(at.x, ArenaCentre.y + 1f, at.z), b.transform.rotation * Quaternion.Euler(0f, 60f, 0f));
                yield return TestRun.Wait(1.5f);
                float distance = Vector3.Distance(c.Root.worldCenterOfMass, b.Tow.HookWorld);
                InteractionInfo info = hook.Describe(p);
                bool prompt = info.Allowed && info.HoldSeconds == 1.5f && info.Action.Contains("Winch");
                bool started = hook.Interact(p);
                float began = Time.time;
                while (winch.Pulling != null && Time.time - began < 10f) yield return null;
                yield return TestRun.Wait(2.5f);
                bool inBed = b.Bed.Holds(c.Root.worldCenterOfMass);
                bool stowed = c.IsLarge ? !c.Stowed && b.Bed.LargeAboard == 1 : c.Stowed;
                run.Pass("Winch " + name, prompt && started && winch.LastEnd == "in" && inBed && stowed && winch.LastSeconds < 6f,
                    $"{c.Mass:0} kg from {distance:0.0} m: prompt {prompt}, ended '{winch.LastEnd}' after {winch.LastSeconds:0.0} s, in the bed {inBed}, {(c.IsLarge ? "lying loose" : "strapped")} {stowed}");
                Carcass.DestroyAll();
                yield return TestRun.Wait(0.5f);
            }

            // Out of reach, a full bed, a towed hook, and something that can't come: it gives up.
            Carcass far = Kill(Content.Kiter, field + new Vector3(6f, 0f, 8f));
            yield return null;
            Put(far, b.transform.TransformPoint(new Vector3(0f, 1f, -11f)), b.transform.rotation);
            yield return TestRun.Wait(1f);
            bool none = winch.Candidate() == null;
            Put(far, b.transform.TransformPoint(new Vector3(0f, 1f, -5f)), b.transform.rotation);
            yield return TestRun.Wait(1f);
            b.Tow.Attach(far);
            yield return null;
            bool towing = !winch.Begin(far, out string towWhy);
            b.Tow.Release("released");
            yield return TestRun.Wait(0.5f);
            Put(far, b.transform.TransformPoint(new Vector3(0f, 1f, -5.5f)), b.transform.rotation);
            yield return TestRun.Wait(1f);
            var wall = new GameObject("WinchWall").AddComponent<BoxCollider>();
            wall.transform.position = b.transform.TransformPoint(new Vector3(0f, 1.5f, -4f));
            wall.size = new Vector3(8f, 5f, 0.3f);
            bool began2 = winch.Begin(far, out _);
            float t0 = Time.time;
            while (winch.Pulling != null && Time.time - t0 < 12f) yield return null;
            run.Pass("Winch limits", none && towing && began2 && winch.LastEnd == "gave up" && winch.LastSeconds > 7.9f && winch.LastSeconds < 8.5f && !b.Bed.Holds(far.Root.worldCenterOfMass),
                $"nothing beyond 6 m {none}, not while towing {towing} ('{towWhy}'), behind a wall it '{winch.LastEnd}' after {winch.LastSeconds:0.0} s");
            UnityEngine.Object.DestroyImmediate(wall.gameObject);
            Buggy.Despawn();
            UnityEngine.Object.DestroyImmediate(floor.gameObject);
        }

        // ---------- the bear trap ----------

        private static IEnumerator SetOne(Vector3 field)
        {
            PlayerInventory inv = GM.Player.Inventory;
            Teleport(field + Vector3.up * 0.1f, Vector3.forward);
            SetPitch(GM.Player, 0f);
            yield return null;
            inv.Select(Array.FindIndex(inv.Hotbar.ToArray(), e => e != null && e.Item == Content.BearTrap));
            yield return TestRun.Wait(0.3f);
            ToolUse.Use(GM.Player, inv.Selected);
        }

        private static IEnumerator TrapTest()
        {
            Vector3 field = Field();
            PlayerInventory inv = GM.Player.Inventory;
            inv.LoseCarriedItems();
            Deeds.SetForTest(0);
            bool shut = !Shop.IsOpen(ShopKind.BearTrap, GM);
            Deeds.SetForTest(1 << (int)Deed.RegionBoss1);
            Fund(179);
            bool poor = !Shop.TryBuy(ShopKind.BearTrap, GM, inv, out _);
            Fund(180);
            int price = Shop.Get(ShopKind.BearTrap, GM, inv).Price;
            bool bought = Shop.TryBuy(ShopKind.BearTrap, GM, inv, out _);
            run.Pass("Trap store", shut && poor && price == 180 && bought && GM.Credits == 0 && inv.HasTool(ItemKind.Trap),
                $"shut before the Flats boss {shut}, price {price}, refused 1 short {poor}, bought {bought} into a quick slot");
            Deeds.SetForTest(0);

            int noises = 0;
            float loudest = 0f;
            void Heard(Vector3 p, float r) { noises++; loudest = Mathf.Max(loudest, r); }
            Noise.Made += Heard;
            yield return SetOne(field);
            yield return TestRun.Wait(0.4f);
            bool early = BearTrap.All.Count == 0;
            yield return TestRun.Wait(1f);
            Noise.Made -= Heard;
            BearTrap trap = BearTrap.All.FirstOrDefault();
            string why = "";
            if (trap == null)
            {
                Vector3 above = GM.Player.transform.position + Vector3.forward * 1.2f + Vector3.up * 1.2f;
                Vector3 feet = GM.Player.transform.position;
                why = $"; stands at {feet}, the ground there at {Land.Height(feet.x, feet.z):0.00}, field {field}; in hand {inv.Selected?.Item?.displayName ?? "nothing"}, " + (Physics.Raycast(above, Vector3.down, out RaycastHit under, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                    ? $"under the spot {under.collider.name} of {under.collider.transform.root.name}, upright {under.normal.y:0.00}" : "nothing under the spot");
            }
            run.Pass("Trap set", early && trap != null && !trap.Sprung && !inv.HasTool(ItemKind.Trap) && noises == 0,
                $"not down after 0.4 s ({early}), then on the ground open ({trap != null && !trap.Sprung}), {noises} noises{why}");
            if (trap == null) yield break;
            Vector3 at = trap.transform.position;

            // The contractor stands on it.
            Teleport(at + Vector3.up * 0.1f, Vector3.forward);
            yield return TestRun.Wait(0.5f);
            bool players = !trap.Sprung;
            Teleport(at + new Vector3(0f, 0.1f, -20f), Vector3.forward);

            Creature kiter = GM.Spawner.SpawnAt(Content.Kiter, at + Vector3.right * 6f, false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(0.6f);
            float health = kiter.Health;
            int torso = kiter.ZoneHits.Sum();
            noises = 0;
            loudest = 0f;
            Noise.Made += Heard;
            kiter.GetComponent<NavMeshAgent>().Warp(at);
            float snapped = -1f, until = Time.time + 3f;
            while (Time.time < until && !trap.Sprung) yield return null;
            snapped = Time.time;
            Noise.Made -= Heard;
            float lost = health - kiter.Health;
            bool held = kiter.Trapped && trap.Sprung && trap.Caught == kiter;
            var fly = kiter.Brain.Get<KiterBehaviour>();
            bool lift = fly.Lift(false) || kiter.Airborne;
            Vector3 where = kiter.transform.position;
            yield return TestRun.Wait(8f);
            float moved = Senses.Flat(kiter.transform.position - where);
            bool still = kiter.Trapped;
            while (kiter.Trapped && Time.time - snapped < 14f) yield return null;
            float heldFor = Time.time - snapped;
            run.Pass("Trap snaps", players && held && Mathf.Abs(lost - 15f) < 0.1f && kiter.ZoneHits.Sum() == torso && loudest == 20f && !lift && still && moved < 0.2f && heldFor > 9.5f && heldFor < 10.6f,
                $"the contractor on it: left open {players}; held {held}, took {lost:0} damage, zone hits {kiter.ZoneHits.Sum() - torso}, noise {loudest:0} m, lifted off {lift}, moved {moved:0.00} m, held {heldFor:0.0} s");

            // Shut, it catches nothing more.
            Creature second = GM.Spawner.SpawnAt(Content.Scuttler, at + Vector3.right * 6f, false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(0.3f);
            second.GetComponent<NavMeshAgent>().Warp(at);
            yield return TestRun.Wait(0.3f);
            bool once = !second.Trapped;
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();

            WorldItem lying = trap.GetComponent<WorldItem>();
            Teleport(at + new Vector3(0f, 0.1f, -1.4f), Vector3.forward);
            yield return null;
            InteractionInfo info = lying.Describe(GM.Player);
            bool picked = lying.Interact(GM.Player);
            yield return null;
            run.Pass("Trap back", once && info.Allowed && info.HoldSeconds > 0f && picked && inv.HasTool(ItemKind.Trap) && BearTrap.All.Count == 0,
                $"shut it took no second animal ({once}); '{info.Action}' allowed {info.Allowed}, back in a quick slot {inv.HasTool(ItemKind.Trap)}");

            // Death spills the carried one; one left outside is gone at launch.
            inv.SpillAll(GM.Player.transform.position);
            yield return TestRun.Wait(0.3f);
            bool spilled = !inv.HasTool(ItemKind.Trap) && WorldItem.All.Any(w => w != null && w.Item == Content.BearTrap);
            WorldItem.Spawn(Content.BearTrapSet, 1, 0, field + Vector3.right * 3f);
            yield return TestRun.Wait(0.5f);
            WorldItem.DestroyAllOutside(GM.Ship); // what a launch does
            yield return null;
            run.Pass("Trap lost", spilled && BearTrap.All.Count == 0 && !WorldItem.All.Any(w => w != null && w.Item.kind == ItemKind.Trap),
                $"dropped on death {spilled}; left outside at launch, gone {BearTrap.All.Count == 0}");
        }

        private static IEnumerator TrapStalker()
        {
            Vector3 field = Field();
            Vector3 at = field + Vector3.forward * 4f;
            WorldItem.Spawn(Content.BearTrapSet, 1, 0, at + Vector3.up * 0.05f);
            yield return TestRun.Wait(0.5f);
            BearTrap trap = BearTrap.All.FirstOrDefault();
            Creature rex = GM.Spawner.SpawnAt(Content.BurrowMother, field + Vector3.right * 30f, false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(0.5f);
            bool boss = rex == null || !rex.CanBeTrapped;
            if (rex != null) UnityEngine.Object.Destroy(rex.gameObject);
            Creature st = GM.Spawner.SpawnAt(Content.Stalker, field + Vector3.right * 20f, false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(0.5f);
            if (st == null || trap == null) { run.Pass("Trap and Stalker", false, $"stalker {st != null}, trap {trap != null}"); yield break; }
            st.GetComponent<NavMeshAgent>().Warp(trap.transform.position);
            float until = Time.time + 3f;
            while (Time.time < until && !trap.Sprung) yield return null;
            float t0 = Time.time;
            bool caught = trap.Sprung && st.Trapped;
            while (st.Trapped && Time.time - t0 < 6f) yield return null;
            float held = Time.time - t0;
            run.Pass("Trap and Stalker", boss && caught && held > 1.6f && held < 2.5f, $"a boss walks through ({boss}); the Stalker sprang it {caught} and was held {held:0.0} s");
            UnityEngine.Object.Destroy(st.gameObject);
        }

        // ---------- mud and waders ----------

        /// <summary>A patch of mud with firm room to run north through it, clear of flora.</summary>
        private static bool FindMud(out Vector3 at, float run)
        {
            Region r = Regions.Get(2);
            for (float ring = 30f; ring < r.CrestRadius - 30f; ring += 7f)
                for (int k = 0; k < 36; k++)
                {
                    float a = k * 10f * Mathf.Deg2Rad;
                    var p = new Vector3(r.Centre.x + Mathf.Cos(a) * ring, 0f, r.Centre.y + Mathf.Sin(a) * ring);
                    bool ok = true;
                    for (float d = -2f; d <= run && ok; d += 1f)
                        ok = Mud.At(p.x, p.z + d) && !Physics.CheckCapsule(p + new Vector3(0f, 0.7f, d), p + new Vector3(0f, 1.6f, d), 0.6f, 1, QueryTriggerInteraction.Ignore);
                    if (!ok) continue;
                    at = p;
                    return true;
                }
            at = default;
            return false;
        }

        private static float peak;

        private static IEnumerator RunOn(Vector3 from, bool sprint, float seconds)
        {
            Teleport(from + Vector3.up * 0.1f, Vector3.forward);
            Land.Streamer.Refresh(true);
            Teleport(from + Vector3.up * 0.1f, Vector3.forward);
            yield return TestRun.Wait(0.8f);
            SetSprint(sprint);
            GM.Player.Movement.TestMoveInput = new Vector2(0f, 1f);
            yield return TestRun.Wait(seconds);
            peak = GM.Player.Movement.HorizontalSpeed;
        }

        private static void Stop()
        {
            GM.Player.Movement.TestMoveInput = null;
            SetSprint(false);
        }

        private static IEnumerator MudTest()
        {
            typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, true);
            GM.Spawner.enabled = false;
            GM.Director.enabled = false;
            bool wasToggle = Settings.ToggleSprint;
            PlaytestCommands.KillAll();
            GM.Player.Inventory.LoseCarriedItems();
            GM.Worn = WornGear.None;
            GM.MudWarned = false;
            if (!FindMud(out Vector3 mud, 14f)) { run.Pass("Mud", false, "no mud found in Region 2"); yield break; }
            Region r = Regions.Get(2);
            Land.PassSegment(Regions.Get(1), out _, out _);
            Vector2 toPrev = (Regions.Get(1).Centre - r.Centre).normalized;
            Vector2 gate = r.Centre + toPrev * (r.CrestRadius - 25f);
            bool where = Mud.At(mud.x, mud.z) && !Mud.At(gate.x, gate.y) && !Mud.At(WorldBuilder.ShipCenter.x, WorldBuilder.ShipCenter.z);
            int total = 0, muddy = 0;
            for (float x = -160f; x <= 160f; x += 4f)
                for (float z = -160f; z <= 160f; z += 4f)
                    if (x * x + z * z < 160f * 160f) { total++; if (Mud.At(r.Centre.x + x, r.Centre.y + z)) muddy++; }
            run.Pass("Mud rule", where && muddy > total / 4, $"mud on the basin floor, not on the gate track or the ship pad; {100 * muddy / total}% of Bloomfen");

            // Dry reference: the ship's pad.
            Vector3 dry = WorldBuilder.ShipCenter + new Vector3(17f, 0f, -6f);
            yield return RunOn(dry, false, 1f);
            float dryWalk = peak; Stop();
            yield return RunOn(dry, true, 1f);
            float dryRun = peak; Stop();

            int noises = 0;
            float radius = 0f;
            void Heard(Vector3 p, float n) { noises++; radius = n; }

            Noise.Made += Heard;
            yield return RunOn(mud, false, 1.2f);
            float walk = peak; Stop();
            int walkNoise = noises;
            noises = 0;
            yield return RunOn(mud, true, 1.4f);
            float sprint = peak;
            int sprintNoise = noises;
            float y0 = GM.Player.transform.position.y;
            GM.Player.Movement.TestJump = true;
            float up = 0f, until = Time.time + 0.4f;
            while (Time.time < until) { up = Mathf.Max(up, GM.Player.transform.position.y - y0); yield return null; }
            Stop();
            Noise.Made -= Heard;
            run.Pass("Mud speed", Mathf.Abs(walk / dryWalk - 0.65f) < 0.03f && Mathf.Abs(sprint / dryRun - 0.65f) < 0.03f,
                $"walk {walk:0.00} of {dryWalk:0.00} m/s, sprint {sprint:0.00} of {dryRun:0.00} m/s (want 65%)");
            run.Pass("Mud noise and jump", walkNoise == 0 && sprintNoise >= 3 && Mathf.Approximately(radius, 10f) && up < 0.15f,
                $"walking {walkNoise} noises, sprinting {sprintNoise} of {radius:0} m in 1.4 s; sprint-jump rose {up:0.00} m");
            run.Pass("Mud warning and smell", GM.MudWarned && Senses.InWater(GM.Player), $"warned {GM.MudWarned}, counts as water for smell {Senses.InWater(GM.Player)}");

            GM.Worn = WornGear.Waders;
            noises = 0;
            Noise.Made += Heard;
            yield return RunOn(mud, false, 1.2f);
            float wWalk = peak; Stop();
            yield return RunOn(mud, true, 1.4f);
            float wRun = peak;
            y0 = GM.Player.transform.position.y;
            GM.Player.Movement.TestJump = true;
            up = 0f; until = Time.time + 0.4f;
            while (Time.time < until) { up = Mathf.Max(up, GM.Player.transform.position.y - y0); yield return null; }
            Stop();
            Noise.Made -= Heard;
            run.Pass("Waders", Mathf.Abs(wWalk / dryWalk - 0.95f) < 0.03f && Mathf.Abs(wRun / dryRun - 0.95f) < 0.03f && noises == 0 && up > 0.5f,
                $"walk {wWalk:0.00} ({100f * wWalk / dryWalk:0}%), sprint {wRun:0.00} ({100f * wRun / dryRun:0}%), noises {noises}, sprint-jump rose {up:0.00} m");
            Settings.ToggleSprint = wasToggle;
        }

        // ---------- saving ----------

        // ---------- the SMG and the suppressor ----------

        private static void Select(WeaponData w)
        {
            PlayerInventory inv = GM.Player.Inventory;
            for (int i = 0; i < inv.Hotbar.Count; i++)
                if (inv.Hotbar[i] != null && inv.Hotbar[i].Weapon == w) { inv.Select(i); return; }
        }

        private static InventoryEntry Gun(WeaponData w) => GM.Player.Inventory.Hotbar.FirstOrDefault(e => e != null && e.Weapon == w);

        private static IEnumerator SmgTest()
        {
            Vector3 field = Field();
            PlayerRefs p = GM.Player;
            PlayerInventory inv = p.Inventory;
            inv.LoseCarriedItems();
            Deeds.SetForTest(1 << (int)Deed.RegionBoss1);
            bool shut = !Shop.IsOpen(ShopKind.Smg, GM);
            Deeds.SetForTest(1 << (int)Deed.RegionBoss1 | 1 << (int)Deed.RegionBoss2);
            Fund(499);
            bool poor = !Shop.TryBuy(ShopKind.Smg, GM, inv, out _);
            Fund(500);
            int price = Shop.Get(ShopKind.Smg, GM, inv).Price;
            bool bought = Shop.TryBuy(ShopKind.Smg, GM, inv, out _);
            string after = Shop.Get(ShopKind.Smg, GM, inv).Blocked;
            run.Pass("Smg store", shut && poor && price == 500 && bought && GM.Credits == 0 && after == "Owned" && Gun(Content.Smg)?.LoadedAmmo == 30,
                $"shut before the Bloomfen boss {shut}, price {price}, refused 1 short {poor}, bought {bought}, then '{after}', {Gun(Content.Smg)?.LoadedAmmo} loaded");
            Deeds.SetForTest(0);
            WeaponData w = Content.Smg;
            run.Pass("Smg stats", w.automatic && w.magazineSize == 30 && w.fireRate == 850f && w.damage == 11f && w.reloadSeconds == 2f && Content.AmmoFor(w) == Content.PistolRounds,
                $"automatic {w.automatic}, {w.magazineSize} rounds, {w.fireRate}/min, {w.damage} damage, reload {w.reloadSeconds} s, takes {Content.AmmoFor(w).displayName}");
            if (Gun(w) == null) yield break;

            bool Shown() => p.Camera.GetComponentsInChildren<Transform>(false).Any(x => x.name == "SmgPlaceholderModel");
            Select(Content.Knife);
            yield return null;
            bool away = !Shown();
            Select(w);
            yield return null;
            run.Pass("Smg in hand", away && Shown(), $"not in view with the knife out ({away}), in view when selected ({Shown()})");
            SetPitch(p, 0f);
            inv.TryAddToBag(Content.PistolRounds, 30, 0, out _);
            yield return TestRun.Wait(0.4f);
            float loudest = 0f;
            void Heard(Vector3 at, float r) => loudest = Mathf.Max(loudest, r);
            Noise.Made += Heard;
            float from = Time.time;
            p.Weapons.DebugTrigger = true;
            yield return TestRun.Wait(1f);
            int spent = 30 - Gun(w).LoadedAmmo;
            float rate = (spent - 1) * 60f / (Time.time - from);
            float empty = -1f, filled = -1f, until = Time.time + 8f;
            while (Time.time < until && filled < 0f)
            {
                if (empty < 0f && p.Weapons.IsReloading) empty = Time.time;
                if (empty > 0f && !p.Weapons.IsReloading) { filled = Time.time; p.Weapons.DebugTrigger = false; }
                yield return null;
            }
            p.Weapons.DebugTrigger = false;
            Noise.Made -= Heard;
            run.Pass("Smg fire", rate > 750f && rate < 900f && empty > 0f && filled > 0f && Mathf.Abs(filled - empty - 2f) < 0.25f && loudest == 40f,
                $"trigger held: {spent} rounds in the first second ({rate:0}/min), emptied 30 and reloaded in {filled - empty:0.00} s, heard at {loudest:0} m");

            Creature target = GM.Spawner.SpawnAt(Content.Kiter, field + Vector3.forward * 8f, false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(0.5f);
            target.enabled = false;
            float hp = target.Health;
            Vector3 body = target.transform.position + Vector3.up * 1f;
            PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", body.x, body.y, body.z));
            yield return TestRun.Wait(0.3f);
            p.Weapons.DebugFire();
            yield return null;
            run.Pass("Smg damage", Mathf.Abs(hp - target.Health - 11f) < 0.1f || Mathf.Abs(hp - target.Health - 11f * w.weakPointMultiplier) < 0.1f,
                $"one round took {hp - target.Health:0.#} from a Kiter");
            UnityEngine.Object.Destroy(target.gameObject);
            Carcass.DestroyAll();

            // Saved with what's in the magazine.
            Gun(w).LoadedAmmo = 17;
            RunSave.UseSlot(TestSlot);
            try
            {
                RunSave.Write(GM.CaptureSave(false));
                bool read = RunSave.TryLoad(out RunSaveData d, out _);
                inv.LoseCarriedItems();
                if (read) GM.ApplySave(d);
                yield return TestRun.Wait(0.3f);
                run.Pass("Smg save", read && Gun(w)?.LoadedAmmo == 17, $"back after loading with {Gun(w)?.LoadedAmmo} in the magazine (saved 17)");
            }
            finally { RunSave.Delete(); RunSave.UseSlot(null); }
            PlaytestCommands.BeginAndLand();
            yield return TestRun.Wait(1f);
            field = Field();

            // Death spills it; the Stalker can take it; picking it up puts it back.
            if (Gun(w) == null) inv.TryAddWeapon(w);
            inv.SpillAll(p.transform.position);
            yield return TestRun.Wait(1f);
            WorldItem lying = WorldItem.All.FirstOrDefault(x => x != null && x.Item == Content.SmgPickup);
            bool takeable = StalkerGun.IsGun(lying);
            bool down = lying != null;
            bool picked = down && inv.TryPickup(lying);
            yield return null;
            run.Pass("Smg death", down && takeable && picked && Gun(w) != null, $"lies on the ground {down}, the Stalker would take it {takeable}, picked up {picked}");
            inv.LoseCarriedItems();
            run.Pass("Smg launch", Gun(w) == null, "left behind: the SMG is gone");
        }

        private static IEnumerator SuppressorTest()
        {
            Vector3 field = Field();
            PlayerRefs p = GM.Player;
            PlayerInventory inv = p.Inventory;
            inv.LoseCarriedItems();
            GM.Worn = WornGear.None;
            Deeds.SetForTest(1 << (int)Deed.RegionBoss1);
            bool shut = !Shop.IsOpen(ShopKind.Suppressor, GM);
            Deeds.SetForTest(1 << (int)Deed.RegionBoss2);
            Fund(299);
            bool poor = !Shop.TryBuy(ShopKind.Suppressor, GM, inv, out _);
            Fund(300);
            int price = Shop.Get(ShopKind.Suppressor, GM, inv).Price;
            bool bought = Shop.TryBuy(ShopKind.Suppressor, GM, inv, out _);
            string after = Shop.Get(ShopKind.Suppressor, GM, inv).Blocked;
            run.Pass("Suppressor store", shut && poor && price == 300 && bought && GM.Credits == 0 && after == "Owned" && GM.Wears(WornGear.Suppressor),
                $"shut before the Bloomfen boss {shut}, price {price}, refused 1 short {poor}, bought {bought}, then '{after}'");
            Deeds.SetForTest(0);

            Wind.Override(180f, 0.6f, true);
            inv.TryAddWeapon(Content.Pistol);
            inv.TryAddWeapon(Content.Smg);
            var heard = new List<float>();
            void Heard(Vector3 at, float r) => heard.Add(r);
            var stages = new List<AwareStage>();
            var lights = new List<bool>();
            var tubes = new List<bool>();
            foreach (bool fitted in new[] { true, false })
                foreach (WeaponData w in new[] { Content.Pistol, Content.Smg })
                {
                    GM.Worn = fitted ? WornGear.Suppressor : WornGear.None;
                    PlaytestCommands.KillAll();
                    Carcass.DestroyAll();
                    Vector3 at = field + Vector3.forward * 18f;
                    at.y = Land.Height(at.x, at.z) + 0.2f;
                    Creature c = GM.Spawner.SpawnAt(Content.Scuttler, at, false, false, false, CreatureVariant.Normal);
                    c.transform.rotation = Quaternion.LookRotation(Vector3.forward); // facing away
                    Select(w);
                    Vector3 away = field + Vector3.back * 40f + Vector3.up * 1.6f;
                    PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", away.x, away.y, away.z));
                    yield return TestRun.Wait(1f);
                    AwareStage before = c.Brain.Awareness.Stage;
                    Noise.Made += Heard;
                    p.Weapons.DebugFire();
                    Noise.Made -= Heard;
                    bool lit = UnityEngine.Object.FindObjectsByType<Light>().Any(l => l.name == "Muzzle" && l.enabled);
                    bool tube = p.Camera.GetComponentsInChildren<Transform>(false).Any(t => t.name == "SuppressorPlaceholderModel");
                    yield return TestRun.Wait(1.6f);
                    stages.Add(before == AwareStage.Unaware ? c.Brain.Awareness.Stage : AwareStage.Alert);
                    lights.Add(lit);
                    tubes.Add(tube);
                    UnityEngine.Object.Destroy(c.gameObject);
                }
            Wind.ClearOverride();
            run.Pass("Suppressor noise", heard.SequenceEqual(new[] { 14f, 14f, 40f, 40f }), $"pistol, SMG suppressed then bare: heard at {string.Join(", ", heard)} m");
            run.Pass("Suppressor creature", stages.Count == 4 && stages[0] == AwareStage.Unaware && stages[1] == AwareStage.Unaware && stages[2] != AwareStage.Unaware && stages[3] != AwareStage.Unaware,
                $"a Scuttler 18 m off, facing away: {string.Join(", ", stages)}");
            run.Pass("Suppressor look", lights.SequenceEqual(new[] { false, false, true, true }) && tubes.SequenceEqual(new[] { true, true, false, false }),
                $"muzzle light {string.Join(", ", lights)}; tube on the gun {string.Join(", ", tubes)}");

            GM.Worn = WornGear.Suppressor;
            inv.SpillAll(p.transform.position);
            yield return TestRun.Wait(0.3f);
            bool kept = GM.Wears(WornGear.Suppressor);
            inv.LoseCarriedItems();
            run.Pass("Suppressor keep", kept && GM.Wears(WornGear.Suppressor), "still fitted after a death and after being left behind");
        }

        private static IEnumerator Save()
        {
            RunSave.UseSlot(TestSlot);
            try
            {
                PlayerInventory inv = GM.Player.Inventory;
                inv.LoseCarriedItems();
                const CrewUpgrade bought = CrewUpgrade.SkinningKnife | CrewUpgrade.BedRails | CrewUpgrade.Winch;
                const WornGear worn = WornGear.Waders | WornGear.Vest | WornGear.Suppressor;
                GM.Upgrades = bought;
                GM.Worn = worn;
                inv.TryAddHotbarItem(Content.AnimalCall, 1);
                inv.TryAddHotbarItem(Content.BearTrap, 1);
                RunSaveData a = GM.CaptureSave(false);
                RunSave.Write(a);
                bool read = RunSave.TryLoad(out RunSaveData d, out string error);
                GM.Upgrades = CrewUpgrade.None;
                GM.Worn = WornGear.None;
                inv.LoseCarriedItems();
                if (read) GM.ApplySave(d);
                yield return TestRun.Wait(0.3f);
                bool back = read && GM.Upgrades == bought && GM.Worn == worn && inv.HasTool(ItemKind.Call) && inv.HasTool(ItemKind.Trap);
                run.Pass("Save round trip", back, $"upgrades {GM.Upgrades}, worn {GM.Worn}, call {inv.HasTool(ItemKind.Call)}, trap {inv.HasTool(ItemKind.Trap)} {error}");

                // An old save: neither new field, the vest only as hasArmor.
                string json = JsonUtility.ToJson(a);
                string old = System.Text.RegularExpressions.Regex.Replace(json, "\"(upgrades|worn)\":\\d+,?", "").Replace(",}", "}");
                bool parsed = RunSave.TryParse(old, out RunSaveData o, out error);
                if (parsed) GM.ApplySave(o);
                yield return TestRun.Wait(0.3f);
                run.Pass("Old save", parsed && !old.Contains("\"worn\"") && !old.Contains("\"upgrades\"") && GM.Upgrades == CrewUpgrade.None && GM.Worn == WornGear.Vest,
                    $"loads ({parsed}) with upgrades {GM.Upgrades}, worn {GM.Worn} {error}");

                // A new run clears everything bought.
                GM.Upgrades = CrewUpgrade.BedRails;
                GM.ResetLocalForNewRun();
                run.Pass("New run", GM.Worn == WornGear.None, "worn gear is gone after a restart");
            }
            finally
            {
                RunSave.Delete();
                RunSave.UseSlot(null);
            }
            GM.Upgrades = CrewUpgrade.None;
            PlaytestCommands.BeginAndLand();
            yield return TestRun.Wait(1f);
        }

        // ---------- screenshots ----------

        public static string Shot(string what)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            Vector3 me = Field();
            if (GM.DayCycle.Phase == DayPhase.Dawn) GM.DayCycle.SkipPhase(); // daylight for the pictures
            Land.Streamer.Refresh(true);
            Teleport(me + Vector3.up * 0.1f, Vector3.forward);
            switch (what)
            {
                case "mud":
                {
                    // At the edge of the gate track, looking into the basin: firm ground and mud side by side.
                    Region r = Regions.Get(2);
                    Vector2 toPrev = (Regions.Get(1).Centre - r.Centre).normalized;
                    Vector2 from = r.Centre + toPrev * (r.CrestRadius - 40f);
                    Teleport(new Vector3(from.x, 0.1f, from.y), new Vector3(-toPrev.x, 0f, -toPrev.y));
                    PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},0,{1}", from.x - toPrev.x * 12f, from.y - toPrev.y * 12f));
                    Land.Streamer.Refresh(true);
                    return "at the edge of Bloomfen's mud";
                }
                case "mudedge":
                {
                    // Standing on firm rising ground, looking down onto the mud: the two looks side by side.
                    Region r = Regions.Get(2);
                    for (float ring = 30f; ring < r.CrestRadius - 20f; ring += 5f)
                        for (int k = 0; k < 72; k++)
                        {
                            float a = k * 5f * Mathf.Deg2Rad;
                            var out2 = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            var mud = new Vector3(r.Centre.x, 0f, r.Centre.y) + out2 * ring;
                            Vector3 firm = mud + out2 * 9f;
                            if (!Mud.At(mud.x, mud.z) || !Mud.At((mud - out2 * 5f).x, (mud - out2 * 5f).z)) continue;
                            if (Land.Height(firm.x, firm.z) < 0.8f || Mud.At((firm - out2 * 3f).x, (firm - out2 * 3f).z)) continue;
                            firm.y = Land.Height(firm.x, firm.z) + 0.3f;
                            Teleport(firm, -out2);
                            Land.Streamer.Refresh(true);
                            PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},0,{1}", mud.x, mud.z));
                            return $"firm ground above the mud (height {firm.y:0.0} m)";
                        }
                    return "no edge found";
                }
                case "rails":
                {
                    GM.Upgrades = CrewUpgrade.BedRails;
                    PointAt(me, 8f, 0f, out Vector3 park, out _);
                    Buggy b = Buggy.SpawnAt(park + Vector3.up * 0.6f, 35f, true);
                    Vector3 eye = b.transform.TransformPoint(new Vector3(-4.2f, 0f, -4.6f));
                    Vector3 look = b.transform.TransformPoint(new Vector3(0f, 0.6f, -1.2f));
                    Teleport(new Vector3(eye.x, Land.Height(eye.x, eye.z) + 0.1f, eye.z), look - eye);
                    PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", look.x, look.y, look.z));
                    return "behind a buggy with Bed Rails";
                }
                case "cut":
                {
                    GM.Upgrades = CrewUpgrade.SkinningKnife;
                    Carcass c = Kill(Content.Kiter, me + Vector3.forward * 3f);
                    CutView v = CutView.Begin(c);
                    v.ScriptedOffset = 0f;
                    v.PauseAt = 0.45f;
                    return "cutting with the Skinning Knife";
                }
                case "call":
                {
                    GM.Player.Inventory.LoseCarriedItems();
                    GM.Player.Inventory.TryAddHotbarItem(Content.AnimalCall, 1);
                    GM.Player.Inventory.Select(Array.FindIndex(GM.Player.Inventory.Hotbar.ToArray(), e => e != null && e.Item == Content.AnimalCall));
                    WorldItem.Spawn(Content.AnimalCall, 1, 0, me + Vector3.forward * 1.6f + Vector3.up * 0.4f);
                    PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", me.x, me.y + 0.6f, me.z + 2.5f));
                    return "holding the call, one on the ground";
                }
                case "store":
                    Deeds.SetForTest(~0);
                    Fund(1000);
                    return PlaytestCommands.ShowScreen("terminal");
                case "bundles":
                {
                    GM.Upgrades = CrewUpgrade.None;
                    Buggy.Despawn();
                    PointAt(me, 8f, 0f, out Vector3 park, out _);
                    Buggy b = Buggy.SpawnAt(park + Vector3.up * 0.6f, 35f, true);
                    for (int i = 0; i < 4; i++)
                    {
                        Carcass body = Kill(Content.Kiter, me + new Vector3(6f, 0f, 8f));
                        if (body != null) Put(body, b.transform.TransformPoint(new Vector3(0f, 1.6f + i * 1.1f, -1.7f)), b.transform.rotation);
                    }
                    Vector3 eye = b.transform.TransformPoint(new Vector3(-3.2f, 0f, -4.4f));
                    Vector3 look = b.transform.TransformPoint(new Vector3(0f, 0.7f, -1.6f));
                    Teleport(new Vector3(eye.x, Land.Height(eye.x, eye.z) + 0.1f, eye.z), look - eye);
                    PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", look.x, look.y, look.z));
                    return "four bodies dropping into a plain bed (wait 5 s)";
                }
                case "trap":
                case "trapshut":
                {
                    GM.Player.Inventory.LoseCarriedItems();
                    Vector3 at = me + Vector3.forward * 1.9f;
                    at.y = Land.Height(at.x, at.z) + 0.15f;
                    WorldItem item = WorldItem.Spawn(Content.BearTrapSet, 1, what == "trapshut" ? 1 : 0, at);
                    PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", at.x, at.y - 0.1f, at.z));
                    return what == "trapshut" ? "a sprung trap" : "a set trap";
                }
                case "smg":
                case "suppressor":
                {
                    PlayerInventory inv = GM.Player.Inventory;
                    inv.LoseCarriedItems();
                    GM.Worn = what == "suppressor" ? WornGear.Suppressor : WornGear.None;
                    WeaponData w = what == "smg" ? Content.Smg : Content.Pistol;
                    inv.TryAddWeapon(w);
                    Select(w);
                    PlaytestCommands.LookAt(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", me.x, me.y + 1.2f, me.z + 8f));
                    if (what == "smg") WorldItem.Spawn(Content.SmgPickup, 1, 0, me + new Vector3(-0.6f, 0.4f, 3.6f));
                    return what == "smg" ? "holding the SMG, one on the ground" : "holding the suppressed pistol";
                }
                default:
                    return "usage: mud|rails|cut|call|store|bundles|trap|trapshut|smg|suppressor";
            }
        }
    }
}
