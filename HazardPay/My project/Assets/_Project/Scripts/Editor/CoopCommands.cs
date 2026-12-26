using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.Vehicles;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Co-op tests for carried physics objects (BUILD-PLAN S1).
    /// <para>Offline (any play session): <c>exec HazardPay.EditorTools.CoopCommands.Offline all</c> (lift together with a
    /// stand-in partner, the organ list's wire format).</para>
    /// <para>Two copies: the editor hosts and a test build joins as a probe (Net/CoopProbe), then the editor drives both:
    /// stop, play, <c>PlaytestCommands.CoopHostLocal</c>; start <c>Builds/Windows/HazardPay.exe -join-local -mute -coop-probe
    /// -screen-fullscreen 0</c>; when <c>CoopStatus</c> shows crew=2, <c>PlaytestCommands.BeginAndLand</c>, then
    /// <c>CoopCommands.Online all</c> and <c>CoopCommands.Report</c>. Tests: Connect, Carry, Lift, Cut, Sell, Bolts, Sled, then the S2
    /// ones (CoopCommands.Buggy: Buggy, Seats, Drive200, CargoRaw (info only), Service, Ram, Roadside, Tow, Limbs, Shared, Regions),
    /// Hold (the 13th body's warning), Launch (kept bodies on the crewmate's copy across a launch and landing), Continue (crewmates'
    /// gear in the save; it leaves the run in orbit, so it is last).</para>
    /// </summary>
    public static partial class CoopCommands
    {
        private static readonly TestRun run = new TestRun("Coop");
        private static GameManager GM => GameManager.Instance;

        public static string Report() => run.Report();

        public static string Offline(string which)
        {
            if (GM == null) return "error: not in Play mode";
            bool all = string.IsNullOrEmpty(which) || which == "all";
            var tests = new List<(string, Func<IEnumerator>)>();
            if (all || which == "Lift") tests.Add(("LiftOffline", LiftOffline));
            if (all || which == "Wire") tests.Add(("Wire", Wire));
            if (all || which == "SledBodies") tests.Add(("SledBodies", SledBodies));
            if (all || which == "GateMask") tests.Add(("GateMask", GateMaskOffline));
            if (all || which == "Gear") tests.Add(("Gear", GearOffline));
            if (all || which == "BossDrag") tests.Add(("BossDrag", BossDrag));
            if (all || which == "Hooked") tests.Add(("Hooked", Hooked));
            if (which == "BossRamp") tests.Add(("BossRamp", BossRamp)); // the long version of BossDrag's second half
            if (all || which == "SlowWalk") tests.Add(("SlowWalk", SlowWalk));
            run.Cleanup = Cleanup;
            return run.Start(tests);
        }

        public static string Online(string which)
        {
            if (GM == null) return "error: not in Play mode";
            if (!Net.IsOnline || !Net.IsServer) return "error: host first (PlaytestCommands.CoopHostLocal) and let the probe build join";
            bool all = string.IsNullOrEmpty(which) || which == "all";
            var tests = new List<(string, Func<IEnumerator>)>();
            if (all || which == "Connect") tests.Add(("Connect", Connect));
            if (all || which == "Carry") tests.Add(("Carry", Carry));
            if (all || which == "Lift") tests.Add(("Lift", Lift));
            if (all || which == "Cut") tests.Add(("Cut", Cut));
            if (all || which == "Sell") tests.Add(("Sell", Sell));
            if (all || which == "Place") tests.Add(("Place", PlaceTest));
            if (all || which == "Bolts") tests.Add(("Bolts", Bolts));
            if (all || which == "Sled") tests.Add(("Sled", SledTest));
            // S2: the networked buggy and the rest of the shared state.
            if (all || which == "Buggy") tests.Add(("Buggy", BuggyTest));
            if (all || which == "Seats") tests.Add(("Seats", Seats));
            if (all || which == "Drive200") tests.Add(("Drive200", Drive200));
            if (all || which == "CargoRaw") tests.Add(("CargoRaw", CargoRaw));
            if (all || which == "Service") tests.Add(("Service", Service));
            if (all || which == "Ram") tests.Add(("Ram", Ram));
            if (all || which == "Roadside") tests.Add(("Roadside", Roadside));
            if (all || which == "Tow") tests.Add(("Tow", TowTest));
            if (all || which == "Limbs") tests.Add(("Limbs", Limbs));
            if (all || which == "Shared") tests.Add(("Shared", Shared));
            if (all || which == "Regions") tests.Add(("Regions", RegionsTest));
            // M3.3: the Stalker hunts the crewmate.
            if (all || which == "Stalker" || which == "StalkerSight") tests.Add(("StalkerSight", StalkerSightTest));
            if (all || which == "Stalker" || which == "StalkerPin") tests.Add(("StalkerPin", StalkerPinTest));
            if (all || which == "Stalker" || which == "StalkerKill") tests.Add(("StalkerKill", StalkerKillTest));
            if (all || which == "Stalker" || which == "StalkerShot") tests.Add(("StalkerShot", StalkerShotTest));
            // S3: the rest of the loop with two players (CoopCommands.Sweep).
            if (all || which == "Vat") tests.Add(("Vat", VatTest));
            if (all || which == "Fuel") tests.Add(("Fuel", FuelTest));
            if (all || which == "Lure") tests.Add(("Lure", LureTest));
            if (all || which == "Boss") tests.Add(("Boss", BossTest));
            if (all || which == "Wall") tests.Add(("Wall", WallTest));
            if (all || which == "Knowledge") tests.Add(("Knowledge", KnowledgeTest));
            if (all || which == "Thieves") tests.Add(("Thieves", ThievesTest));
            if (all || which == "Stare") tests.Add(("Stare", StareTest));
            if (all || which == "Hold") tests.Add(("Hold", Hold));
            if (all || which == "Launch") tests.Add(("Launch", Launch));
            if (all || which == "NextDay") tests.Add(("NextDay", NextDayTest));
            // docs/ITEMS.md (CoopCommands.Items).
            bool items = all || which == "Items";
            if (items || which == "ItemsBuy") tests.Add(("ItemsBuy", ItemsBuyTest));
            if (items || which == "ItemsCall") tests.Add(("ItemsCall", ItemsCallTest));
            if (items || which == "ItemsBundle") tests.Add(("ItemsBundle", ItemsBundleTest));
            if (items || which == "ItemsRide") tests.Add(("ItemsRide", ItemsRideTest));
            if (items || which == "ItemsTrap") tests.Add(("ItemsTrap", ItemsTrapTest));
            if (items || which == "ItemsWinch") tests.Add(("ItemsWinch", ItemsWinchTest));
            if (items || which == "ItemsSmg") tests.Add(("ItemsSmg", ItemsSmgTest));
            // These two end in orbit, so they stay last.
            if (all || which == "Continue") tests.Add(("Continue", ContinueTest));
            if (items || which == "ItemsContinue") tests.Add(("ItemsContinue", ItemsContinueTest));
            run.Cleanup = Cleanup;
            run.BudgetPerTest = 150f;
            return run.Start(tests);
        }

        private static void Cleanup()
        {
            NetBuggy.SoftCargo = true;
            Buggy.ScriptedWins = false;
            SweepCleanup();
            if (GM == null || GM.Player == null) return;
            PlayerCarry.Of(GM.Player).Drop();
            if (Buggy.LocalSeated && Buggy.LocalBuggy != null) Buggy.LocalBuggy.Exit(Buggy.LocalSeat);
        }

        // ---------- plumbing ----------

        private static string answer = "";

        /// <summary>Sends a command to the crewmate's probe and waits for its one-line answer.</summary>
        private static IEnumerator Ask(string command, float timeout = 10f)
        {
            int n = CoopProbe.Reports.Count;
            CoopProbe.Send(command);
            float until = Time.realtimeSinceStartup + timeout;
            while (CoopProbe.Reports.Count == n && Time.realtimeSinceStartup < until) yield return null;
            answer = CoopProbe.Reports.Count > n ? CoopProbe.Reports[n] : "(no answer to " + command + ")";
        }

        /// <summary>A key=value from the last answer ("" if missing).</summary>
        private static string Val(string key)
        {
            foreach (string part in answer.Split(' '))
                if (part.StartsWith(key + "=")) return part.Substring(key.Length + 1);
            return "";
        }

        private static float Num(string key) => float.TryParse(Val(key), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : float.NaN;

        private static ulong ClientId => NetworkManager.Singleton.ConnectedClientsIds.FirstOrDefault(id => id != NetworkManager.ServerClientId);

        private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static void GodMode(bool on) => typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, on);

        /// <summary>Clears the area: the host's hands, the creatures and bodies, the sled; the host stands aside.</summary>
        private static IEnumerator Clear(bool keepBodies = false)
        {
            GodMode(true);
            PlayerCarry.Of(GM.Player).Drop();
            PlaytestCommands.KillAll();
            if (!keepBodies) Carcass.DestroyAll();
            Sled.Despawn();
            PlaytestCommands.TeleportTo("8,0.1,-40");
            yield return TestRun.Wait(0.8f);
        }

        private static Carcass KillAt(CreatureData data, Vector3 flat)
        {
            Vector3 pos = new Vector3(flat.x, Land.Height(flat.x, flat.z) + 0.2f, flat.z);
            Creature c = GM.Spawner.SpawnAt(data, pos, false, false, false, CreatureVariant.Normal);
            if (c == null) return null;
            c.TakeHit(new HitInfo { Damage = 99999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            return c.GetComponent<Carcass>();
        }

        private static ulong Id(Component c) => c.GetComponent<NetworkObject>().NetworkObjectId;

        private static void Move(Component c, Vector3 to)
        {
            Vector3 d = to - c.transform.position;
            foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>()) { rb.position += d; rb.linearVelocity = Vector3.zero; }
            c.transform.position = to;
            Physics.SyncTransforms();
        }

        private static string V(Vector3 p) => $"{F(p.x)},{F(p.y)},{F(p.z)}";

        /// <summary>A spot on the hold floor (grid slot), as in the organ tests.</summary>
        private static Vector3 HoldSlot(int slot)
        {
            Bounds b = GM.Ship.Interior;
            float x = b.center.x + ((slot % 4) - 1.5f) * 1.5f, z = b.center.z - 3f + (slot / 4) * 1.6f;
            float floor = Physics.Raycast(new Vector3(x, b.max.y - 0.3f, z), Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : b.min.y;
            return new Vector3(x, floor + 0.35f, z);
        }

        // ---------- offline ----------

        private static IEnumerator LiftOffline()
        {
            GodMode(true);
            PlayerCarry.Of(GM.Player).Drop();
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            PlaytestCommands.TeleportTo("0,0.1,-36");
            PlaytestCommands.LookAt("0,0.1,-20");
            yield return TestRun.Wait(0.6f);
            PlayerRefs p = GM.Player;
            Carcass c = KillAt(Content.Rustback, p.transform.position + Vector3.forward * 4f);
            yield return TestRun.Wait(1.8f);
            if (c == null) { run.Pass("LiftOffline", false, "no carcass"); yield break; }
            Vector3 at = c.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(at.x)},{F(p.transform.position.y)},{F(at.z - 1.3f)}");
            PlaytestCommands.LookAt(V(at));
            var partner = new GameObject("TestPartner").transform;
            partner.position = new Vector3(at.x, p.transform.position.y, at.z + 1.2f);
            c.TestPartner = partner;
            c.TestPartnerSpeed = 1f;
            yield return TestRun.Wait(0.3f);
            InteractionInfo info = c.Describe(p);
            c.Interact(p);
            yield return TestRun.Wait(1.2f);
            PlayerCarry pc = PlayerCarry.Of(p);
            float expect = Mathf.Max(0.45f, 1f - c.Mass * 0.5f / 400f) * Mathf.Min(1f, 1f / p.Inventory.SpeedMultiplier);
            float factor = PlayerCarry.SpeedFactor;
            Vector3 mid = PlayerCarry.LiftPoint(p.transform.position, partner.position);
            float off = Vector3.Distance(c.Root.worldCenterOfMass, mid);
            run.Pass("LiftOffline", pc.Together && Mathf.Abs(factor - expect) < 0.02f && off < 0.9f && PlayerCarry.JumpFactor == 0f,
                $"together {pc.Together}, {c.Mass:0} kg, speed factor {factor:0.000} (expected {expect:0.000}), body {off:0.00} m from the point between the lifters, no jump {PlayerCarry.JumpFactor == 0f}; prompt was '{info.Action}'");

            c.TestPartnerSpeed = 0.6f;
            yield return null;
            float slow = PlayerCarry.SpeedFactor;
            run.Pass("LiftOffline", Mathf.Abs(slow - expect * 0.6f) < 0.02f, $"a partner at 0.6 speed: factor {slow:0.000} (expected {expect * 0.6f:0.000}, the slower one's pace)");

            partner.position += Vector3.forward * 1.5f; // 2.5 m apart -> 4 m: past the stretch, the pair slows down
            yield return null;
            float stretched = PlayerCarry.SpeedFactor;
            run.Pass("LiftOffline", stretched < slow * 0.5f && PlayerCarry.LocalActive, $"{Vector3.Distance(partner.position, p.transform.position):0.0} m apart: factor {stretched:0.000} (waiting for them), still held {PlayerCarry.LocalActive}");

            partner.position += Vector3.forward * 2f;
            yield return TestRun.Wait(0.2f);
            run.Pass("LiftOffline", !PlayerCarry.LocalActive && pc.EndReason == "slipped", $"pulled {Vector3.Distance(partner.position, p.transform.position):0.0} m apart: dropped {!PlayerCarry.LocalActive} ({pc.EndReason})");
            c.TestPartner = null;
            UnityEngine.Object.Destroy(partner.gameObject);
        }

        /// <summary>Two real carcasses (not stand-in boxes) on the sled, pulled for 3 s: they stay on (the co-op Sled test's control).</summary>
        private static IEnumerator SledBodies()
        {
            GodMode(true);
            PlayerCarry.Of(GM.Player).Drop();
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            Sled.Despawn();
            yield return TestRun.Wait(0.5f);
            Vector3 o = BrainCommands.OpenSpot(); // flat open ground, as the co-op Sled test
            BrainCommands.ClearAround(o, 30f);
            Sled s = Sled.SpawnAt(new Vector3(o.x, Land.Height(o.x, o.z) + 0.3f, o.z), 0f);
            Carcass a = KillAt(Content.Scuttler, o + new Vector3(3f, 0f, -4f));
            Carcass b = KillAt(Content.Scuttler, o + new Vector3(-3f, 0f, -4f));
            yield return TestRun.Wait(1.2f);
            Move(a, s.transform.TransformPoint(new Vector3(0f, 0.5f, 0.05f))); // one body in the middle of the deck; b stays on the ground beside it

            yield return TestRun.Wait(1.5f);
            bool loaded = s.OnDeck(a) && !s.OnDeck(b);
            PlayerRefs p = GM.Player;
            PlaytestCommands.TeleportTo($"{F(o.x)},{F(Land.Height(o.x, o.z + 1.3f) + 0.1f)},{F(o.z + 1.3f)}");
            PlaytestCommands.LookAt(V(s.transform.position));
            yield return TestRun.Wait(0.3f);
            s.Interact(p);
            yield return TestRun.Wait(0.5f);
            p.transform.rotation = Quaternion.identity;
            Vector3 start = s.transform.position;
            p.Movement.TestMoveInput = new Vector2(0f, 1f);
            float t0 = Time.time, speed = 0f; int n = 0;
            while (Time.time - t0 < 3f) { speed += p.Movement.HorizontalSpeed; n++; yield return null; }
            p.Movement.TestMoveInput = null;
            yield return TestRun.Wait(0.8f);
            bool still = s.OnDeck(a);
            run.Pass("SledBodies", loaded && still && Vector3.Distance(s.transform.position, start) > 1.5f,
                $"loaded {loaded} (deck positions {V(s.transform.InverseTransformPoint(a.Root.worldCenterOfMass))} / {V(s.transform.InverseTransformPoint(b.Root.worldCenterOfMass))}), pulled {Vector3.Distance(s.transform.position, start):0.0} m at {speed / Mathf.Max(1, n):0.00} m/s average, the body still on the deck {still}");
            PlayerCarry.Of(p).Drop();
            Sled.Despawn();
        }

        private static IEnumerator Wire()
        {
            var list = new List<OrganInstance>();
            var defs = Organs.For("Scuttler").Concat(Organs.For("Rustback")).ToList();
            for (int i = 0; i < defs.Count; i++)
                list.Add(new OrganInstance { Def = defs[i], Size = 0.8f + i * 0.13f, Value = 10 + i * 7, Condition = (OrganCondition)(i % 3) });
            string text = Organs.Encode(list);
            List<OrganInstance> back = Organs.Decode(text);
            bool same = back.Count == list.Count;
            for (int i = 0; same && i < list.Count; i++)
                same = back[i].Def.Id == list[i].Def.Id && back[i].Def.DisplayName == list[i].Def.DisplayName && back[i].Def.Rarity == list[i].Def.Rarity
                    && back[i].Def.BaseValue == list[i].Def.BaseValue && back[i].Def.Zone == list[i].Def.Zone &&Mathf.Abs(back[i].Size - list[i].Size) < 0.01f && back[i].Value == list[i].Value && back[i].Condition == list[i].Condition;
            run.Pass("Wire", same, $"{list.Count} organs -> {text.Length} chars -> {back.Count} organs, identical {same}");
            yield break;
        }

        // ---------- two copies ----------

        private static IEnumerator Connect()
        {
            yield return Ask("ping");
            ulong id = ClientId;
            run.Pass("Connect", answer == "pong " + id, $"probe answered '{answer}', client id {id}, crew {Net.CrewCount}, run {GM.State}");
            // The crewmate's machine plays the landing shot (movement is off until it ends): wait for it.
            float until = Time.realtimeSinceStartup + 45f;
            do { yield return Ask("state"); if (Val("cinematic") == "True") yield return TestRun.Wait(1f); }
            while (Val("cinematic") == "True" && Time.realtimeSinceStartup < until);
            run.Add("info  Connect: " + answer);
        }

        private static IEnumerator Carry()
        {
            yield return Clear();
            ulong cid = ClientId;
            Carcass c = KillAt(Content.Scuttler, new Vector3(0f, 0f, -30f));
            yield return TestRun.Wait(1.5f);
            if (c == null) { run.Pass("Carry", false, "no carcass"); yield break; }
            NetworkObject obj = c.GetComponent<NetworkObject>();
            yield return Ask("goto 0 -34 0");
            yield return Ask($"pick {Id(c)}");
            string pick = answer;
            yield return TestRun.Wait(0.3f);
            bool lead = c.Net.Lead.Value == cid, owner = obj.OwnerClientId == cid, hostKinematic = c.Root.isKinematic;
            run.Pass("Carry", pick.Contains("active=True") && pick.Contains("auth=True") && lead && owner && hostKinematic,
                $"crewmate picked it up ({pick}); host: carrier {c.Net.Lead.Value} (client {cid}), owner {obj.OwnerClientId}, host copy kinematic {hostKinematic}, event '{c.Net.LastEvent}'");

            Vector3 before = c.transform.position;
            yield return Ask("walk 0 2", 8f);
            string walk = answer;
            yield return TestRun.Wait(0.5f);
            NetPlayer them = NetPlayer.For(cid);
            float moved = Vector3.Distance(c.transform.position, before);
            float gap = them != null ? Vector3.Distance(c.Root.worldCenterOfMass, them.transform.position) : -1f;
            run.Pass("Carry", Num("moved") > 2f && moved > 2f && gap > 0f && gap < 2.6f,
                $"crewmate walked ({walk}); on the host the body moved {moved:0.0} m and is {gap:0.00} m from the crewmate's avatar");

            if (them != null) yield return Ask($"face {F(them.transform.position.x)} {F(them.transform.position.z + 20f)}"); // look level, straight ahead (as the solo throw test)
            yield return TestRun.Wait(0.3f);
            Vector3 thrownFrom = c.transform.position;
            yield return Ask("throw");
            string trace = $"v0 {c.Root.linearVelocity.magnitude:0.0} kin {c.Root.isKinematic} at {V(c.transform.position)}";
            for (int i = 0; i < 4; i++) { yield return null; trace += $" | {c.Root.linearVelocity.magnitude:0.0} {V(c.transform.position)}"; }
            run.Add("info  Carry throw trace: " + trace);
            yield return TestRun.Wait(2f);
            bool back = obj.OwnerClientId == NetworkManager.ServerClientId && !c.Net.AnyCarrier && !c.Root.isKinematic;
            float flew = Vector3.Distance(c.transform.position, thrownFrom);
            run.Pass("Carry", back && flew > 1f, $"thrown ({answer}): host owns it again {obj.OwnerClientId == NetworkManager.ServerClientId}, carriers cleared {!c.Net.AnyCarrier}, dynamic on the host {!c.Root.isKinematic}, it flew {flew:0.0} m, event '{c.Net.LastEvent}'");
            yield return Ask($"where {Id(c)}");
            run.Pass("Carry", answer.Contains("kinematic=True") && answer.Contains("owner=False"), $"crewmate's copy after the throw: {answer}");
        }

        private static IEnumerator Lift()
        {
            yield return Clear();
            ulong cid = ClientId;
            PlayerRefs p = GM.Player;
            Carcass c = KillAt(Content.Rustback, new Vector3(0f, 0f, -28f));
            yield return TestRun.Wait(2f);
            if (c == null) { run.Pass("Lift", false, "no carcass"); yield break; }
            Vector3 at = c.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(at.x)},{F(Land.Height(at.x, at.z - 1.3f) + 0.1f)},{F(at.z - 1.3f)}");
            PlaytestCommands.LookAt(V(at));
            yield return TestRun.Wait(0.3f);
            c.Interact(p);
            yield return TestRun.Wait(0.6f);
            bool hostLead = PlayerCarry.LocalActive && PlayerCarry.Local.Item == c && c.Net.Lead.Value == NetworkManager.ServerClientId;
            yield return Ask($"goto {F(at.x)} {F(at.z + 3f)} 180");
            yield return Ask($"pick {Id(c)}");
            string pick = answer;
            yield return TestRun.Wait(1.2f);
            NetPlayer them = NetPlayer.For(cid);
            bool helper = c.Net.Helper.Value == cid;
            bool together = PlayerCarry.Local != null && PlayerCarry.Local.Together;
            Vector3 mid = them != null ? PlayerCarry.LiftPoint(p.transform.position, them.transform.position) : Vector3.zero;
            float off = Vector3.Distance(c.Root.worldCenterOfMass, mid);
            float clientFactor = Num("factor");
            run.Pass("Lift", hostLead && helper && together && pick.Contains("helper=True") && pick.Contains("together=True") && off < 1.2f && clientFactor > 0.15f && clientFactor < 0.6f,
                $"{c.Mass:0} kg: host lifts first {hostLead}, crewmate takes the other end ({pick}); host: helper {c.Net.Helper.Value}, together {together}, body {off:0.00} m from the point between them, host factor {PlayerCarry.SpeedFactor:0.000}");

            yield return Ask("drop");
            yield return TestRun.Wait(1f);
            run.Pass("Lift", !PlayerCarry.LocalActive && !c.Net.AnyCarrier && c.Net.Helper.Value == NetCarryable.Nobody && !c.Root.isKinematic,
                $"the crewmate let go ({answer}): host still carrying {PlayerCarry.LocalActive}, carriers cleared {!c.Net.AnyCarrier}, host runs the physics {!c.Root.isKinematic}, host's carry ended because '{PlayerCarry.Of(p).EndReason}'");
        }

        private static Carcass OnTable(Carcass c)
        {
            CutTable t = CutTable.Instance;
            if (t == null || c == null) return null;
            Move(c, t.BodySpot + Vector3.up * 0.4f);
            return c;
        }

        private static IEnumerator Cut()
        {
            yield return Clear();
            CutTable t = CutTable.Instance;
            if (t == null) { run.Pass("Cut", false, "no cut table"); yield break; }
            ShipStock.Clear();
            Carcass c = OnTable(KillAt(Content.Scuttler, new Vector3(0f, 0f, -30f)));
            float until = Time.realtimeSinceStartup + 5f;
            while (c != null && t.Seated != c && Time.realtimeSinceStartup < until) yield return null;
            if (c == null || t.Seated != c) { run.Pass("Cut", false, "the body never sat on the table"); yield break; }
            yield return TestRun.Wait(1.5f); // the crewmate's copy catches up with the snapped body
            int organs = c.Organs.Count;
            Vector3 table = t.BodySpot;
            PlaytestCommands.TeleportTo($"{F(table.x + 2f)},{F(table.y + 0.2f)},{F(table.z)}"); // the host watches from beside the table
            float revealBefore = CutReveal.LastAt;
            int revealed = 0, worthless = 0;
            System.Action<OrganInstance> count = o => { revealed++; if (o.Value <= 0) worthless++; };
            ShipStock.OnOrganRevealed += count;
            yield return Ask("cut sloppy", 45f);
            string cut = answer;
            yield return TestRun.Wait(1.5f);
            ShipStock.OnOrganRevealed -= count;
            bool gone = c == null;
            // Organs a sloppy cut made worthless are stocked too (fuel for the vat, T9); only worthless stomach finds would not be.
            bool stock = revealed == organs && ShipStock.Count == organs;
            bool reveal = CutReveal.LastAt > revealBefore && CutReveal.LastCount == organs;
            run.Pass("Cut", cut.Contains("organs=" + organs) && gone && stock && reveal,
                $"crewmate cut it ({cut}); host: '{CutTable.LastServerCut}', {revealed} revealed ({worthless} worthless), stock {ShipStock.Count} organs worth {ShipStock.TotalValue}, body cleared {gone}, host saw the reveal {reveal} ({CutReveal.LastCount} organs)");
            yield return Ask("stock");
            run.Pass("Cut", Val("count") == ShipStock.Count.ToString() && Val("value") == ShipStock.TotalValue.ToString(), $"crewmate's stock {answer} = host's {ShipStock.Count} / {ShipStock.TotalValue}");
        }

        private static IEnumerator Sell()
        {
            if (ShipStock.Count == 0)
                foreach (OrganDef def in Organs.For("Scuttler")) ShipStock.Add(new OrganInstance { Def = def, Size = 1f, Value = def.BaseValue, Condition = OrganCondition.Intact });
            yield return TestRun.Wait(2f); // the stock reaches the crewmate
            int stock = ShipStock.TotalValue, credits = GM.Credits;
            yield return Ask("sell", 8f);
            string sold = answer;
            yield return TestRun.Wait(1f);
            yield return Ask("stock");
            run.Pass("Sell", GM.Credits - credits >= stock && stock > 0 && ShipStock.TotalValue == 0 && Val("value") == "0",
                $"crewmate sold at the chute ({sold}); host credits {credits} -> {GM.Credits} (stock was {stock}), host stock {ShipStock.Count}, crewmate's {answer}");
        }

        private static IEnumerator Bolts()
        {
            yield return Clear();
            Carcass c = KillAt(Content.Scuttler, new Vector3(0f, 0f, -30f));
            yield return TestRun.Wait(1.5f);
            if (c == null) { run.Pass("Bolts", false, "no carcass"); yield break; }
            c.Bolts = 2;
            yield return Ask("bolts");
            float before = Num("n");
            yield return Ask("goto 0 -34 0");
            yield return Ask($"pick {Id(c)}");
            yield return TestRun.Wait(0.8f);
            yield return Ask("bolts");
            float after = Num("n");
            run.Pass("Bolts", after - before == 2f && c.Bolts == 0, $"two bolts in the body; the crewmate picked it up: their bolts {before} -> {after}, left in the body {c.Bolts}");
            yield return Ask("drop");

            Creature live = GM.Spawner.SpawnAt(Content.Kiter, new Vector3(6f, Land.Height(6f, -26f) + 0.2f, -26f), false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(1.5f);
            if (live == null) { run.Pass("Bolts", false, "no live creature"); yield break; }
            float hp = live.Health;
            int stuck = live.BoltsStuck;
            yield return Ask($"shoot {Id(live)}", 6f);
            string shot = answer;
            yield return TestRun.Wait(0.8f);
            run.Pass("Bolts", live != null && (live.BoltsStuck == stuck + 1 || live.IsDead) && (live.IsDead || live.Health < hp),
                $"crewmate shot a live Kiter ({shot}): host health {hp:0} -> {(live != null ? live.Health : 0f):0}, bolts stuck {stuck} -> {(live != null ? live.BoltsStuck : -1)}");
        }

        private static IEnumerator SledTest()
        {
            yield return Clear();
            ulong cid = ClientId;
            Vector3 o = BrainCommands.OpenSpot(); // flat open ground (as the solo sled tests)
            BrainCommands.ClearAround(o, 30f);
            Sled s = Sled.SpawnAt(new Vector3(o.x, Land.Height(o.x, o.z) + 0.3f, o.z), 0f);
            yield return TestRun.Wait(1f);
            Carcass a = KillAt(Content.Scuttler, o + new Vector3(3f, 0f, -4f));
            Carcass b = KillAt(Content.Scuttler, o + new Vector3(-3f, 0f, -4f));
            yield return TestRun.Wait(1.2f);
            if (s == null || a == null || b == null) { run.Pass("Sled", false, "no sled or bodies"); yield break; }
            Move(a, s.transform.TransformPoint(new Vector3(0f, 0.5f, 0.05f))); // one body in the middle of the deck; b stays on the ground beside it

            string rest = "";
            for (int i = 0; i < 6; i++) { yield return TestRun.Wait(0.25f); rest += " " + V(s.transform.InverseTransformPoint(a.Root.worldCenterOfMass)); }
            bool loaded = s.OnDeck(a) && !s.OnDeck(b);
            run.Add($"info  Sled: the body settling on the deck{rest}, moving at {a.Root.linearVelocity.magnitude:0.00} m/s");
            NetworkObject so = s.GetComponent<NetworkObject>(), ao = a.GetComponent<NetworkObject>(), bo = b.GetComponent<NetworkObject>();
            yield return Ask($"goto {F(o.x)} {F(o.z + 4f)} 0");
            yield return Ask($"pick {Id(s)} {Id(a)}");
            string pick = answer;
            yield return TestRun.Wait(1f);
            bool owners = so.OwnerClientId == cid && ao.OwnerClientId == cid && bo.OwnerClientId == NetworkManager.ServerClientId;
            run.Pass("Sled", loaded && pick.Contains("active=True") && owners,
                $"networked sled {so.IsSpawned}, a body on the deck and one beside it {loaded}; crewmate took the rope ({pick}); owners: sled {so.OwnerClientId}, rider {ao.OwnerClientId}, the one on the ground {bo.OwnerClientId} (client {cid})");

            yield return Ask($"deck {Id(a)} {Id(b)}");
            run.Add("info  Sled before the pull, crewmate's view: " + answer);
            Vector3 start = s.transform.position;
            yield return Ask("walk 0 3", 8f);
            string walk = answer;
            yield return TestRun.Wait(0.8f);
            yield return Ask($"deck {Id(a)} {Id(b)}");
            run.Add("info  Sled after the pull, crewmate's view: " + answer + $"; host: a {V(s.transform.InverseTransformPoint(a.Root.worldCenterOfMass))} owner {ao.OwnerClientId}, b {V(s.transform.InverseTransformPoint(b.Root.worldCenterOfMass))} owner {bo.OwnerClientId}");
            float pulled = Vector3.Distance(s.transform.position, start);
            bool still = a != null && b != null && s.OnDeck(a) && bo.OwnerClientId == NetworkManager.ServerClientId;
            // (the rope has 1.2 m of slack before it pulls)
            run.Pass("Sled", pulled > 1.5f && still, $"crewmate pulled it ({walk}); on the host the sled moved {pulled:0.0} m, the rider still on the deck and the other one still the host's {still}");

            yield return Ask("drop");
            yield return TestRun.Wait(1.5f);
            bool home = so.OwnerClientId == NetworkManager.ServerClientId && ao.OwnerClientId == NetworkManager.ServerClientId && bo.OwnerClientId == NetworkManager.ServerClientId;
            run.Pass("Sled", home && !s.Root.isKinematic && !a.Root.isKinematic, $"let go ({answer}): the host owns the sled and the rider again {home}, dynamic on the host {!s.Root.isKinematic && !a.Root.isKinematic}");
            Sled.Despawn();
        }

        private static IEnumerator Hold()
        {
            yield return Clear();
            Carcass.FullWarnedAt = -1f;
            var bodies = new List<Carcass>();
            for (int i = 0; i < 12; i++)
            {
                Carcass c = KillAt(Content.Scuttler, new Vector3(-6f + (i % 4) * 1.5f, 0f, -30f + (i / 4) * 1.5f));
                if (c == null) continue;
                Move(c, HoldSlot(i));
                c.ServerOnReleased(Net.LocalId);
                bodies.Add(c);
                yield return null;
            }
            Carcass last = KillAt(Content.Scuttler, new Vector3(0f, 0f, -30f));
            yield return TestRun.Wait(1.2f);
            if (last == null || bodies.Count < 12) { run.Pass("Hold", false, $"made {bodies.Count} + {(last != null ? 1 : 0)} bodies"); yield break; }
            Vector3 spot = HoldSlot(12);
            Move(last, spot);
            yield return TestRun.Wait(1f);
            Vector3 lp = last.transform.position;
            yield return Ask($"goto3 {F(lp.x)} {F(spot.y - 0.25f)} {F(lp.z - 1.4f)} 0");
            yield return Ask($"pick {Id(last)}");
            string pick = answer;
            yield return Ask("drop");
            yield return TestRun.Wait(1.2f);
            yield return Ask("state");
            run.Pass("Hold", pick.Contains("active=True") && Val("fullWarned") == "True" && last.InHold,
                $"12 bodies in the hold, the crewmate put down a 13th ({pick}); host aboard {Carcass.Aboard().Count}, the crewmate was warned: {Val("fullWarned")} ({answer})");
        }

        private static IEnumerator Launch()
        {
            int aboard = Carcass.Aboard().Count;
            if (aboard < 2) { run.Pass("Launch", false, $"run Hold first (only {aboard} bodies aboard)"); yield break; }
            Bounds hold = GM.Ship.Interior;
            Vector3 inside = HoldSlot(1) + Vector3.back * 1.5f;
            yield return Ask($"goto3 {F(inside.x)} {F(inside.y - 0.25f)} {F(inside.z)} 0");
            GM.Player.transform.position = new Vector3(hold.center.x + 1f, hold.min.y + 1.4f, hold.center.z - 6f);
            Physics.SyncTransforms();
            yield return TestRun.Wait(0.5f);
            GM.LaunchNow();
            ShipCinematic.Skip();
            float until = Time.realtimeSinceStartup + 10f;
            while (GM.State != RunState.Orbit && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(2f);
            int hostKept = Carcass.All.Count(c => c != null);
            yield return Ask("state");
            string orbit = answer;
            bool okOrbit = GM.State == RunState.Orbit && Val("carcasses") == hostKept.ToString() && Val("inHold") == hostKept.ToString() && Val("gameState") == "Orbit";
            run.Pass("Launch", okOrbit && hostKept == Carcass.MaxAboard, $"in orbit: host keeps {hostKept} (max {Carcass.MaxAboard}); crewmate sees {orbit}");

            GM.Land();
            until = Time.realtimeSinceStartup + 40f;
            while ((GM.State != RunState.Landed || ShipCinematic.Playing) && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(2.5f);
            int hostNow = Carcass.All.Count(c => c != null);
            yield return Ask("state");
            run.Pass("Launch", GM.State == RunState.Landed && Val("carcasses") == hostNow.ToString() && Val("inHold") == hostNow.ToString() && Val("shown") == hostNow.ToString() && hostNow == hostKept,
                $"landed again: host keeps {hostNow}; crewmate sees {answer}");
        }
    }
}
