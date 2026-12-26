using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Co-op tests for S2: the networked buggy (seats, the driver's machine owning the physics, the bed's cargo while a crewmate drives,
    /// fuel, damage, the pump, rams, the tow hook), limb poses of carried bodies, deeds / store / issue flags / region gates, and the
    /// crewmates' gear in the host's save (Continue). Same two-copy setup as the S1 tests (see CoopCommands).
    /// </summary>
    public static partial class CoopCommands
    {
        private static Buggy SpawnBuggy(Vector3 flat, float yaw, float fuel = 1f, float health = 1f)
        {
            Buggy.Despawn();
            Buggy b = Buggy.SpawnAt(new Vector3(flat.x, Land.Height(flat.x, flat.z) + 0.6f, flat.z), yaw);
            b.ApplyState(fuel, health);
            return b;
        }

        private static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        private static bool Near(float a, float b, float tolerance = 0.02f) => !float.IsNaN(a) && Mathf.Abs(a - b) <= tolerance;

        // ---------- offline ----------

        private static IEnumerator GateMaskOffline()
        {
            RegionGate.RefreshAll();
            int mask = RegionGate.OpenMask();
            RegionGate gate = RegionGate.All.FirstOrDefault(g => g != null && g.Closed);
            if (gate == null) { run.Pass("GateMask", false, $"no closed gate to try (open mask {mask})"); yield break; }
            int bit = 1 << (gate.TargetRegion - 1);
            RegionGate.ApplyOpenMask(mask | bit);
            bool opened = !gate.Closed && RegionGate.OpenMask() == (mask | bit);
            RegionGate.ApplyOpenMask(mask);
            bool closed = gate.Closed && RegionGate.OpenMask() == mask;
            RegionGate.RefreshAll();
            run.Pass("GateMask", opened && closed && RegionGate.OpenMask() == mask,
                $"open mask {mask}; the host's mask with region {gate.TargetRegion} opens that gate {opened}, the old mask closes it again {closed}");
            yield break;
        }

        private static IEnumerator GearOffline()
        {
            string key = CrewGear.LocalKey;
            bool stable = !string.IsNullOrEmpty(key) && key == CrewGear.LocalKey && key != RunSave.HostKey;
            var inv = new SavedInventory { bagTier = 1, selected = 2, bag = new[] { new SavedStack { item = Content.Bolts.displayName, count = 5 } } };
            CrewGear.Loaded(new[] { new SavedPlayer { key = RunSave.HostKey, inventory = new SavedInventory() }, new SavedPlayer { key = "crew-test", inventory = inv } });
            bool known = CrewGear.KnownCount == 1 && CrewGear.TryGetKnown("crew-test", out string json) && json.Contains(Content.Bolts.displayName);
            SavedPlayer back = CrewGear.SaveEntries().FirstOrDefault();
            bool round = back != null && back.key == "crew-test" && back.inventory.bagTier == 1 && back.inventory.bag.Length == 1 && back.inventory.bag[0].count == 5;
            RunSaveData d = GM.CaptureSave(false);
            bool solo = d.players.Length == 1 && d.players[0].key == RunSave.HostKey; // offline: only the host's own entry is written
            CrewGear.ResetRun();
            run.Pass("Gear", stable && known && round && solo && CrewGear.KnownCount == 0,
                $"this machine's crew key '{key}'; a loaded crewmate entry is kept {known} and written back the same {round}; a solo save has only the host's entry {solo}; a new run forgets it {CrewGear.KnownCount == 0}");
            yield break;
        }

        // ---------- two copies ----------

        private static IEnumerator BuggyTest()
        {
            yield return Clear();
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 25f);
            Buggy b = SpawnBuggy(o, 0f, 0.6f, 0.8f);
            yield return TestRun.Wait(1.5f);
            yield return Ask("buggy");
            Vector3 hostPos = b.transform.position;
            string[] p = Val("pos").Split(',');
            Vector3 theirs = p.Length == 3 ? new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture)) : Vector3.positiveInfinity;
            run.Pass("Buggy", b.Networked && Val("net") == "True" && Val("owner") == "False" && Val("kin") == "True" && Near(Num("fuel"), 0.6f) && Near(Num("health"), 0.8f) && Vector3.Distance(theirs, hostPos) < 0.3f,
                $"host spawned a networked buggy {b.Networked} (owner {b.Link.OwnerClientId}); the crewmate sees it ({answer}), {Vector3.Distance(theirs, hostPos):0.00} m from the host's");
            b.ApplyState(0.75f, 0.8f);
            yield return TestRun.Wait(0.6f);
            yield return Ask("buggy");
            run.Pass("Buggy", Near(Num("fuel"), 0.75f), $"the host's tank changed to 0.75: the crewmate reads {Val("fuel")}");
        }

        private static IEnumerator Seats()
        {
            Buggy b = Buggy.Instance;
            if (b == null || !b.Networked) { yield return Clear(); b = SpawnBuggy(BrainCommands.OpenSpot(), 0f); yield return TestRun.Wait(1.5f); }
            ulong cid = ClientId;
            NetBuggy n = b.Link;
            yield return Ask("seat 0");
            string sat = answer;
            yield return TestRun.Wait(0.4f);
            run.Pass("Seats", Val("ok") == "True" && Val("owner") == "True" && Val("kin") == "False" && n.Seat0.Value == cid && n.OwnerClientId == cid && b.Body.isKinematic,
                $"crewmate took the driver's seat ({sat}); host: seat 0 = {n.Seat0.Value}, owner {n.OwnerClientId} (client {cid}), host copy kinematic {b.Body.isKinematic}, '{n.LastEvent}'");

            n.RequestSeat(0); // the host asks for the same seat
            yield return TestRun.Wait(0.3f);
            run.Pass("Seats", n.Seat0.Value == cid && !Buggy.LocalSeated && n.LastEvent.Contains("refused"), $"the host asked for the taken seat: '{n.LastEvent}', host seated {Buggy.LocalSeated}");

            yield return Ask("leave");
            string left = answer;
            yield return TestRun.Wait(0.5f);
            run.Pass("Seats", n.Seat0.Value == NetBuggy.Nobody && n.OwnerClientId == NetworkManager.ServerClientId && !b.Body.isKinematic && Val("owner") == "False",
                $"crewmate got out ({left}); host: seat 0 free {n.Seat0.Value == NetBuggy.Nobody}, owner {n.OwnerClientId}, host runs the physics {!b.Body.isKinematic}");

            yield return Ask("seat 3");
            string rear = answer;
            yield return TestRun.Wait(0.3f);
            bool rearOk = n.Seat3.Value == cid && n.OwnerClientId == NetworkManager.ServerClientId;
            yield return Ask("leave");
            run.Pass("Seats", rearOk && Val("ok") != "False" && n.Seat3.Value == NetBuggy.Nobody, $"a rear seat ({rear}) keeps the physics on the host {rearOk}; out again: seat 3 free {n.Seat3.Value == NetBuggy.Nobody}");
        }

        private static List<Carcass> LoadBed(Buggy b, int count)
        {
            var bodies = new List<Carcass>();
            for (int i = 0; i < count && i < 3; i++)
            {
                Carcass c = KillAt(Content.Scuttler, b.transform.position + b.transform.right * (6f + i * 2f));
                if (c == null) continue;
                bodies.Add(c);
            }
            return bodies;
        }

        private static IEnumerator PlaceInBed(Buggy b, List<Carcass> bodies)
        {
            yield return TestRun.Wait(1.2f);
            Vector3[] slots = { new Vector3(-0.38f, 1.05f, -1.25f), new Vector3(0.38f, 1.05f, -1.25f), new Vector3(0f, 1.05f, -2.2f) };
            for (int i = 0; i < bodies.Count; i++) if (bodies[i] != null) Move(bodies[i], b.transform.TransformPoint(slots[i]));
            yield return TestRun.Wait(2.5f);
        }

        /// <summary>The S2 check: a crewmate drives 200 m with the host in the passenger seat and three bodies in the bed.</summary>
        private static IEnumerator Drive200()
        {
            yield return Clear();
            ulong cid = ClientId;
            Vector3[] road = WorldBuilder.RoadPaths.Count > 1 ? WorldBuilder.RoadPaths[1] : null;
            if (road == null || road.Length < 12) { run.Pass("Drive200", false, "no Flats track"); yield break; }
            Vector3 start = road[2], dir = road[8] - road[2];
            BrainCommands.ClearAround(start, 30f);
            Buggy b = SpawnBuggy(start, Yaw(new Vector3(dir.x, 0f, dir.z)));
            yield return TestRun.Wait(1f);
            List<Carcass> bodies = LoadBed(b, 3);
            yield return PlaceInBed(b, bodies);
            int inBed0 = bodies.Count(c => c != null && b.Bed.Holds(c.Root.worldCenterOfMass));
            if (inBed0 < 3) { run.Pass("Drive200", false, $"only {inBed0} of {bodies.Count} bodies settled in the bed"); yield break; }

            bool hostSat = b.RequestBoard(GM.Player, b.Seats[1]);
            yield return TestRun.Wait(0.6f);
            bool passenger = Buggy.LocalSeated && Buggy.LocalSeat == b.Seats[1];
            yield return Ask("seat 0");
            string sat = answer;
            float until = Time.realtimeSinceStartup + 3f;
            while (b.Link.RidingCount() < 3 && Time.realtimeSinceStartup < until) yield return null;
            int riding = b.Link.RidingCount();
            run.Pass("Drive200", passenger && Val("owner") == "True" && b.Link.OwnerClientId == cid && riding == 3,
                $"host in the passenger seat {passenger} (asked {hostSat}); crewmate drives ({sat}); bodies riding fixed in the bed {riding} of 3");

            yield return Ask($"avatar {NetworkManager.ServerClientId}");
            string hostAvatar = answer;
            NetPlayer them = NetPlayer.For(cid);
            Buggy.Seat theirSeat = them != null ? them.SeatInBuggy(out _) : null;
            float theirOff = theirSeat != null ? Vector3.Distance(them.AvatarPosition, theirSeat.Point.position - b.transform.up * CrewModel.HipHeight) : -1f;
            run.Pass("Drive200", Val("seat") == "1" && Num("off") < 0.05f && theirSeat == b.Seats[0] && theirOff < 0.05f,
                $"the crewmate draws the host in the passenger seat ({hostAvatar}); the host draws the crewmate in the driver's seat {theirSeat == b.Seats[0]} ({theirOff:0.000} m off)");

            float fuel0 = b.Fuel;
            CargoSampler sampler = CargoSampler.Begin(b, bodies);
            Vector3 from = b.transform.position;
            string ids = string.Join(" ", bodies.Select(c => Id(c).ToString()));
            yield return Ask($"drive 200 12 {ids}", 100f);
            string drove = answer;
            float clientDist = Num("dist"), clientDev = Num("dev"), clientJit = Num("jmax");
            yield return TestRun.Wait(0.5f);
            sampler.Worst(out float hostDev, out float hostJit, out float hostMean, out int lost);
            float hostDist = sampler.Distance;
            sampler.End();
            float fuelUsed = fuel0 - b.Fuel;
            int ridingNow = b.Link.RidingCount();
            run.Add($"info  Drive200 crewmate: {drove}");
            run.Add($"info  Drive200 host: {sampler.Summary()} straight-line {Vector3.Distance(from, b.transform.position):0} m, fuel {fuel0:0.000} -> {b.Fuel:0.000}, rides ended {b.Link.RideEnds} (last: {b.Link.LastRideEnd})");
            run.Pass("Drive200", clientDist >= 195f && hostDist >= 180f && Val("why") == "distance",
                $"driven {clientDist:0} m on the driver's machine ({Val("why")}, top {Val("top")} m/s), {hostDist:0} m seen by the host");
            run.Pass("Drive200", clientDev < 0.05f && hostDev < 0.05f && clientJit < 0.02f && hostJit < 0.02f && lost == 0 && ridingNow == 3 && Val("inBed") == "3",
                $"bodies in the bed: wandered at most {clientDev:0.000} m on the driver's machine and {hostDev:0.000} m on the host's (biggest frame step {clientJit:0.000} / {hostJit:0.000} m), still riding {ridingNow}, in the bed {Val("inBed")}");
            run.Pass("Drive200", fuelUsed > 0.0005f && Near(Num("fuel"), b.Fuel, 0.01f),
                $"the host burned the fuel: {fuelUsed:0.0000} of a tank (crewmate's gauge {Val("fuel")}, host {b.Fuel:0.000})");

            yield return Ask("leave");
            yield return TestRun.Wait(2.5f);
            int stillRiding = b.Link.RidingCount();
            bool strapped = bodies.All(c => c != null && c.Stowed); // bodies in the bed are bundles now (docs/ITEMS.md)
            int inBed = bodies.Count(c => c != null && b.Bed.Holds(c.Root.worldCenterOfMass));
            run.Pass("Drive200", stillRiding == 3 && strapped && inBed == 3 && b.Link.OwnerClientId == NetworkManager.ServerClientId,
                $"crewmate got out: the host has the buggy {b.Link.OwnerClientId == NetworkManager.ServerClientId}, the bodies are still strapped down {strapped} (riding {stillRiding}) and lie in the bed {inBed}");
            if (Buggy.LocalSeated) b.Exit(Buggy.LocalSeat);
        }

        /// <summary>Diagnostic (info only): the same kind of drive without the bed ride, to see the jitter it prevents.</summary>
        private static IEnumerator CargoRaw()
        {
            yield return Clear();
            Vector3[] road = WorldBuilder.RoadPaths.Count > 1 ? WorldBuilder.RoadPaths[1] : null;
            if (road == null || road.Length < 12) { run.Add("info  CargoRaw: no track"); yield break; }
            Vector3 start = road[2], dir = road[8] - road[2];
            Buggy b = SpawnBuggy(start, Yaw(new Vector3(dir.x, 0f, dir.z)));
            yield return TestRun.Wait(1f);
            List<Carcass> bodies = LoadBed(b, 3);
            yield return PlaceInBed(b, bodies);
            NetBuggy.SoftCargo = false; // (Cleanup puts it back if this test dies half-way)
            yield return Ask("seat 0");
            CargoSampler sampler = CargoSampler.Begin(b, bodies);
            string ids = string.Join(" ", bodies.Select(c => Id(c).ToString()));
            yield return Ask($"drive 80 10 {ids}", 60f);
            string drove = answer;
            yield return TestRun.Wait(0.5f);
            string host = sampler.Summary();
            sampler.End();
            int inBed = bodies.Count(c => c != null && b.Bed.Holds(c.Root.worldCenterOfMass));
            yield return Ask("leave");
            NetBuggy.SoftCargo = true;
            run.Add($"info  CargoRaw (bodies left to plain physics while a crewmate drives): driver's machine {drove}; host {host}; in the bed after {inBed} of {bodies.Count}");
        }

        private static IEnumerator Service()
        {
            yield return Clear();
            Buggy.Despawn();
            Buggy b = Buggy.SpawnAtShip();
            b.ApplyState(0.3f, 0.5f);
            if (GM.Credits < 400) typeof(GameManager).GetProperty("Credits").SetValue(GM, 400); // (test money)
            yield return TestRun.Wait(1.5f);
            yield return Ask("addfuel 0.1");
            run.Pass("Service", Near(b.Fuel, 0.4f) && Near(Num("fuel"), 0.4f), $"crewmate poured 10% (a jerry can's path): host tank {b.Fuel:0.000}, crewmate's gauge {Val("fuel")}");
            yield return Ask("damage 0.1");
            run.Pass("Service", Near(b.Health, 0.4f) && Near(Num("health"), 0.4f), $"a hit reported by the crewmate's machine: host health {b.Health:0.000}, crewmate's {Val("health")}");
            int credits0 = GM.Credits;
            float fuel0 = b.Fuel;
            yield return Ask("pump 2", 12f);
            string pumped = answer;
            yield return TestRun.Wait(0.5f);
            run.Pass("Service", b.Fuel - fuel0 > 0.12f && GM.Credits < credits0 && Num("credits") < credits0,
                $"crewmate held the pump 2 s ({pumped}): host tank {fuel0:0.000} -> {b.Fuel:0.000}, credits {credits0} -> {GM.Credits}");
            credits0 = GM.Credits;
            float h0 = b.Health;
            yield return Ask("tap", 8f);
            run.Pass("Service", b.Health > h0 + 0.4f && GM.Credits == credits0 - Content.RepairPumpPrice,
                $"crewmate tapped for a repair ({answer}): host health {h0:0.00} -> {b.Health:0.00}, credits {credits0} -> {GM.Credits} (price {Content.RepairPumpPrice})");
        }

        private static IEnumerator Ram()
        {
            yield return Clear();
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 40f);
            Buggy b = SpawnBuggy(o, 0f);
            yield return TestRun.Wait(1.2f);
            yield return Ask("seat 0");
            Vector3 spot = b.transform.position + b.transform.forward * 14f;
            ChameleonBehaviour.StayPut = true; // it lies in wait where it is
            Creature c = GM.Spawner.SpawnAt(Content.Chameleon, new Vector3(spot.x, Land.Height(spot.x, spot.z) + 0.2f, spot.z), false, false, false, CreatureVariant.Normal);
            if (c == null) { run.Pass("Ram", false, "could not spawn a Chameleon"); yield return Ask("leave"); yield break; }
            yield return TestRun.Wait(0.6f);
            float h0 = b.Health;
            yield return Ask("push 11", 6f);
            if (!c.IsDead) yield return Ask("straight 2 1", 10f);
            float until = Time.realtimeSinceStartup + 3f;
            while (!c.IsDead && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(0.4f);
            Carcass car = c != null ? c.GetComponent<Carcass>() : null;
            float lost = h0 - b.Health;
            run.Pass("Ram", c.IsDead && car != null && car.Roadkill && lost > 0.02f && lost < 0.5f,
                $"the crewmate drove into a Chameleon ({answer}): host says it died {c.IsDead}, roadkill {(car != null && car.Roadkill)}, the buggy lost {lost:0.000} health");
            ChameleonBehaviour.StayPut = false;
            yield return Ask("leave");
            if (car != null) Object.Destroy(car.gameObject);
        }

        /// <summary>A body lying in the way of a crewmate's buggy: the buggy rolls on (the host's copy shoves the body).</summary>
        private static IEnumerator Roadside()
        {
            yield return Clear();
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 40f);
            Buggy b = SpawnBuggy(o, 0f);
            yield return TestRun.Wait(1f);
            Carcass c = KillAt(Content.Rustback, b.transform.position + b.transform.forward * 9f);
            yield return TestRun.Wait(2f);
            if (c == null) { run.Pass("Roadside", false, "no carcass"); yield break; }
            Vector3 body0 = c.transform.position;
            int shoves0 = b.Link.Shoves;
            yield return Ask("seat 0");
            yield return TestRun.Wait(0.6f);
            yield return Ask("buggy");
            string seen = answer;
            yield return Ask("straight 3 0.8", 12f);
            string drove = answer;
            yield return TestRun.Wait(1f);
            float shoved = Vector3.Distance(c.transform.position, body0);
            run.Pass("Roadside", Num("moved", drove) > 12f && Num("pass", seen) >= 1f && b.Link.Shoves > shoves0 && shoved > 1f,
                $"a {c.Label} lay 9 m ahead; the crewmate's buggy doesn't hit the host's copies like a wall ({Num("pass", seen)} passed through) and drove on ({drove}); the host knocked the body {shoved:0.0} m aside ({b.Link.Shoves - shoves0} shoves)");
            yield return Ask("leave");
        }

        private static IEnumerator TowTest()
        {
            yield return Clear();
            ulong cid = ClientId;
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 40f);
            Buggy b = SpawnBuggy(o, 0f);
            yield return TestRun.Wait(1f);
            Carcass c = KillAt(Content.Scuttler, b.transform.position - b.transform.forward * 5f + b.transform.right * 1.5f);
            yield return TestRun.Wait(1.5f);
            if (c == null) { run.Pass("Tow", false, "no carcass"); yield break; }
            NetworkObject co = c.GetComponent<NetworkObject>();
            Vector3 at = c.Root.worldCenterOfMass;
            yield return Ask($"goto {F(at.x + 1.5f)} {F(at.z - 1.5f)} 0");
            yield return Ask($"pick {Id(c)}");
            yield return Ask("hook");
            string hooked = answer;
            yield return TestRun.Wait(0.5f);
            run.Pass("Tow", b.Tow.Towed == c && b.Link.Towed.Value == Id(c) && Val("towed") == Id(c).ToString(),
                $"crewmate carried a body to the hook and hooked it up ({hooked}); host: towing it {b.Tow.Towed == c}, '{b.Link.LastEvent}'");

            yield return Ask("seat 0");
            yield return TestRun.Wait(1f);
            bool towedToDriver = co.OwnerClientId == cid;
            Vector3 before = c.transform.position;
            yield return Ask("straight 4 0.5", 15f);
            string drove = answer;
            yield return TestRun.Wait(0.6f);
            float moved = Vector3.Distance(c.transform.position, before);
            yield return Ask($"where {Id(c)}");
            run.Pass("Tow", towedToDriver && moved > 5f && b.Tow.Towed == c && answer.Contains("owner=True") && answer.Contains("kinematic=False"),
                $"the towed body goes to the driver's machine {towedToDriver}; driven ({drove}): on the host it followed {moved:0.0} m, still towed {b.Tow.Towed == c}; the driver's copy: {answer}");

            yield return Ask("push 16", 6f);
            string pushed = answer;
            yield return TestRun.Wait(1.2f);
            run.Pass("Tow", b.Tow.Towed == null && b.Tow.EndReason == "snapped fast" && b.Link.Towed.Value == NetBuggy.Nobody && co.OwnerClientId == NetworkManager.ServerClientId,
                $"the driver's machine went past 14 m/s ({pushed}): host rope '{b.Tow.EndReason}', the body is the host's again {co.OwnerClientId == NetworkManager.ServerClientId}");
            yield return Ask("leave");
            yield return TestRun.Wait(1f);

            at = c.Root.worldCenterOfMass;
            yield return Ask($"goto {F(at.x + 1.5f)} {F(at.z - 1.5f)} 0");
            yield return Ask($"pick {Id(c)}");
            yield return Ask("hook");
            bool again = b.Tow.Towed == c;
            yield return Ask("unhook");
            string unhooked = answer;
            yield return TestRun.Wait(0.6f);
            run.Pass("Tow", again && b.Tow.Towed == null && b.Tow.EndReason == "released" && Val("towed") == "-",
                $"hooked again {again}, then unhooked empty-handed ({unhooked}): host '{b.Tow.EndReason}'");
        }

        private static float PoseGap(string a, string b)
        {
            string[] pa = a.Split(new[] { ';', ',' }, System.StringSplitOptions.RemoveEmptyEntries), pb = b.Split(new[] { ';', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (pa.Length == 0 || pa.Length != pb.Length) return float.PositiveInfinity;
            float worst = 0f;
            for (int i = 0; i < pa.Length; i++)
            {
                if (!float.TryParse(pa[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) || !float.TryParse(pb[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)) return float.PositiveInfinity;
                worst = Mathf.Max(worst, Mathf.Abs(x - y));
            }
            return worst;
        }

        private static IEnumerator Limbs()
        {
            yield return Clear();
            Carcass c = KillAt(Content.Rustback, new Vector3(0f, 0f, -28f));
            yield return TestRun.Wait(2f);
            if (c == null) { run.Pass("Limbs", false, "no carcass"); yield break; }
            string rest = c.CapturePoseLite();
            if (string.IsNullOrEmpty(rest)) { run.Pass("Limbs", false, "the body has no limbs"); yield break; }
            Vector3 at = c.Root.worldCenterOfMass;
            int received0 = c.Net.PosesReceived;
            yield return Ask($"goto {F(at.x)} {F(at.z - 3f)} 0");
            yield return Ask($"pick {Id(c)}");
            string pick = answer;
            yield return Ask("walk 0 2", 8f);
            yield return TestRun.Wait(1.5f); // stand still: the limbs settle and the last poses arrive
            yield return Ask($"pose {Id(c)}");
            string theirs = answer.Substring(answer.IndexOf("limbs=") + 6);
            yield return TestRun.Wait(0.4f);
            string ours = c.CapturePoseLite();
            float gap = PoseGap(theirs, ours);
            int received = c.Net.PosesReceived - received0;
            run.Pass("Limbs", pick.Contains("active=True") && received >= 5 && gap < 0.08f && c.PoseStreaming,
                $"crewmate carried a {c.Label} ({pick}): the host got {received} limb poses, its copy eases towards them {c.PoseStreaming}; host vs carrier pose: largest difference {gap:0.000} (local position m / rotation quaternion parts)");
            yield return Ask("drop");
            yield return TestRun.Wait(1.5f);
            run.Pass("Limbs", !c.Root.isKinematic && !c.PoseStreaming, $"let go: the host runs the limbs again {!c.Root.isKinematic}, stream over {!c.PoseStreaming}");
        }

        /// <summary>Deeds, the store's open offers and the buggy's issue flags reach the crewmate.</summary>
        private static IEnumerator Shared()
        {
            int mask0 = Deeds.Mask;
            bool issued0 = GM.BuggyIssued;
            Deeds.Earn(Deed.FirstNightSurvived);
            Deeds.Earn(Deed.FirstKill);
            yield return TestRun.Wait(1f);
            yield return Ask("deeds");
            string deeds = answer;
            yield return Ask("store");
            string store = answer;
            string hostStore = CoopProbe.StoreMask();
            run.Pass("Shared", Val("open") == hostStore && deeds == $"deeds mask={Deeds.Mask}",
                $"deeds: host {Deeds.Mask}, crewmate '{deeds}'; open store offers: host {hostStore}, crewmate '{store}'");

            GM.BuggyIssued = true;
            yield return TestRun.Wait(0.8f);
            yield return Ask("issued");
            string issued = answer;
            GM.BuggyIssued = issued0;
            yield return TestRun.Wait(0.8f);
            yield return Ask("issued");
            run.Pass("Shared", issued.Contains("issued=True") && Val("issued") == issued0.ToString(),
                $"the issue flag reaches the crewmate ({issued}) and goes back ({answer})");
            Deeds.SetForTest(mask0);
            yield return TestRun.Wait(0.5f);
        }

        private static IEnumerator RegionsTest()
        {
            int before = GM.RegionsUnlocked;
            RegionGate.RefreshAll();
            int open0 = RegionGate.OpenMask();
            Regions.Unlock(2);
            yield return TestRun.Wait(1f);
            yield return Ask("gates");
            string unlocked = answer;
            bool waits = Val("r2") == "True" && Val("open") == open0.ToString() && ((int)Num("unlocked") & 2) != 0;
            RegionGate.RefreshAll(); // what the next landing does
            yield return TestRun.Wait(1f);
            yield return Ask("gates");
            string opened = answer;
            int hostOpen = RegionGate.OpenMask();
            bool open = Val("open") == hostOpen.ToString() && (hostOpen & 2) != 0;
            GM.RegionsUnlocked = before;
            RegionGate.RefreshAll();
            yield return TestRun.Wait(1f);
            yield return Ask("gates");
            bool back = Val("open") == RegionGate.OpenMask().ToString() && Val("unlocked") == before.ToString();
            run.Pass("Regions", waits && open && back,
                $"region 2 unlocked: the crewmate knows at once but its gate waits for the landing ({unlocked}); at the landing it opens there too ({opened}, host mask {hostOpen}); put back {back} ({answer})");
        }

        /// <summary>The crewmate's gear goes into the host's save, and a Continue hands it back (co-op Continue, in orbit).</summary>
        private static IEnumerator ContinueTest()
        {
            if (GM.State != RunState.Landed) { run.Pass("Continue", false, $"needs a landed run (state {GM.State})"); yield break; }
            Buggy.Despawn();
            yield return Ask("gear");
            float bolts0 = Num("bolts");
            string key = Val("key");
            Bounds hold = GM.Ship.Interior;
            Vector3 inside = HoldSlot(1) + Vector3.back * 1.5f;
            yield return Ask($"goto3 {F(inside.x)} {F(inside.y - 0.25f)} {F(inside.z)} 0");
            yield return Ask("givegear 7");
            yield return TestRun.Wait(3f);
            bool known = CrewGear.TryGetKnown(key, out string json) && json.Contains(Content.Bolts.displayName);
            GM.Player.transform.position = new Vector3(hold.center.x + 1f, hold.min.y + 1.4f, hold.center.z - 6f);
            Physics.SyncTransforms();
            yield return TestRun.Wait(0.5f);
            GM.LaunchNow();
            ShipCinematic.Skip();
            float until = Time.realtimeSinceStartup + 10f;
            while (GM.State != RunState.Orbit && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(3f);

            RunSave.UseSlot("run_save_coop_test.json");
            bool wrote = GM.SaveRun(false);
            RunSave.TryLoad(out RunSaveData d, out string error);
            SavedPlayer entry = d != null ? d.players.FirstOrDefault(p => p != null && p.key == key) : null;
            int saved = entry == null ? -1 : entry.inventory.bag.Concat(entry.inventory.hotbar).Where(s => s != null && s.item == Content.Bolts.displayName).Sum(s => s.count);
            run.Pass("Continue", known && wrote && d != null && entry != null && saved == (int)bolts0 + 7,
                $"the host knows the crewmate's gear {known} (key {key}); saved in orbit {wrote}, read back {(d != null)} {error}; the crewmate's entry has {saved} bolts (expected {(int)bolts0 + 7}); {d?.players.Length} entries");
            if (d == null) { RunSave.Delete(); RunSave.UseSlot(null); yield break; }

            yield return Ask("cleargear");
            yield return TestRun.Wait(2.5f);
            int hostBodies = Carcass.All.Count(c => c != null);
            int deeds = Deeds.Mask, unlocked = GM.RegionsUnlocked, recipes = Recipes.Mask;
            bool issuedThen = GM.BuggyIssued;
            Deeds.SetForTest(0); // the save has to bring these back, here and on the crewmate's copy
            GM.RegionsUnlocked = 1;
            GM.BuggyIssued = false;
            yield return TestRun.Wait(1f);
            yield return Ask("progress");
            string wiped = answer;
            GM.ApplySave(d);
            yield return TestRun.Wait(3f);
            yield return Ask("progress");
            run.Pass("Continue", Num("deeds", wiped) == 0f && Deeds.Mask == deeds && Num("deeds") == deeds && Num("unlocked") == unlocked && Num("recipes") == recipes && Val("issued") == issuedThen.ToString() && Num("credits") == GM.Credits,
                $"deeds {deeds}, regions {unlocked}, recipes {recipes} and the buggy issue {issuedThen} come back for the crewmate too: wiped '{wiped}', continued '{answer}'");
            int hostAfter = Carcass.All.Count(c => c != null);
            yield return Ask("gear");
            string gear = answer;
            yield return Ask("state");
            run.Pass("Continue", Num("bolts", gear) == bolts0 + 7 && Num("received", gear) >= 1 && Val("gameState") == "Orbit" && Val("carcasses") == hostAfter.ToString() && hostAfter == hostBodies,
                $"after clearing the crewmate's bag and continuing the save: crewmate {gear}; run {GM.State}, the crewmate sees {Val("carcasses")} bodies (host {hostAfter}, before {hostBodies})");
            RunSave.Delete();
            RunSave.UseSlot(null);
        }

        private static float Num(string key, string line)
        {
            foreach (string part in line.Split(' '))
                if (part.StartsWith(key + "=") && float.TryParse(part.Substring(key.Length + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return v;
            return float.NaN;
        }
    }
}
