using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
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
    /// Co-op tests for the rest of the loop: the vat and its recipes, fuel cans, the lure, the boss and its licence, the Record Wall
    /// and Field Guide, learned cut lines, carcass thieves, the Chameleon's stare and the morning after the first quota.
    /// Same two-copy setup as the other online tests (see CoopCommands).
    /// </summary>
    public static partial class CoopCommands
    {
        private static bool spawnersPaused;

        /// <summary>Alone: the Bull Kiter's body dragged over open ground, then from the foot of the ramp into the hold.</summary>
        private static IEnumerator BossDrag()
        {
            yield return Clear();
            Quiet();
            int deeds = Deeds.Mask, regions = GM.RegionsUnlocked; // killing the boss earns its licence: hand it back afterwards
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 90f);
            Creature boss = GM.Spawner.SpawnBoss(new Vector3(o.x, Land.Height(o.x, o.z) + 0.2f, o.z), Content.BullKiter, 1f);
            boss.TakeHit(new HitInfo { Damage = 100000f, WeakMultiplier = 1f, Point = boss.transform.position + Vector3.up * 3f, Direction = Vector3.forward });
            yield return TestRun.Wait(3.5f);
            Carcass body = boss.GetComponent<Carcass>();
            PlayerRefs p = GM.Player;
            PlayerCarry pc = PlayerCarry.Of(p);

            Vector3 c = body.Root.worldCenterOfMass;
            PlaytestCommands.TeleportTo($"{F(c.x)},{F(Land.Height(c.x, c.z + 2.5f) + 0.1f)},{F(c.z + 2.5f)}");
            yield return TestRun.Wait(0.3f);
            pc.Begin(body);
            yield return TestRun.Wait(0.3f);
            p.transform.rotation = Quaternion.identity;
            Vector3 start = p.transform.position;
            p.Movement.TestMoveInput = new Vector2(0f, 1f);
            yield return TestRun.Wait(6f);
            p.Movement.TestMoveInput = null;
            float walked = Vector3.Distance(p.transform.position, start), moved = Vector3.Distance(body.Root.worldCenterOfMass, c);
            run.Pass("BossDrag", pc.Item == body && moved > 5f, $"open ground, 6 s: walked {walked:0.0} m, the body came {moved:0.0} m; still held {pc.Item == body} ({pc.EndReason}); {Touching(body)}");
            pc.Drop();

            Transform ship = GM.Ship.transform;
            GM.Ship.SnapRamp(true);
            Vector3 foot = ship.TransformPoint(new Vector3(0f, 0f, -17.5f));
            foot.y = Land.Height(foot.x, foot.z) + 1.2f;
            Move(body, foot);
            yield return TestRun.Wait(2f);
            Vector3 lead = ship.TransformPoint(new Vector3(0f, 0f, -14f));
            PlaytestCommands.TeleportTo($"{F(lead.x)},{F(lead.y + 0.6f)},{F(lead.z)}");
            yield return TestRun.Wait(0.5f);
            pc.Begin(body);
            yield return TestRun.Wait(0.3f);
            p.transform.rotation = Quaternion.Euler(0f, ship.eulerAngles.y, 0f);
            p.Movement.TestMoveInput = new Vector2(0f, 1f);
            string trail = "";
            float t0 = Time.time;
            for (int i = 0; i < 15 && !body.BroughtAboard; i++)
            {
                yield return TestRun.Wait(2f);
                trail += $" {F(ship.InverseTransformPoint(p.transform.position).z)}/{F(ship.InverseTransformPoint(body.Root.worldCenterOfMass).z)}";
            }
            p.Movement.TestMoveInput = null;
            run.Pass("BossDrag", body.BroughtAboard, $"up the ramp: ship-local z of me/the body every 2 s{trail}; aboard {body.BroughtAboard} after {Time.time - t0:0} s, held {pc.Item == body} ({pc.EndReason}); {Touching(body)}");
            pc.Drop();
            Object.Destroy(body.gameObject);
            Deeds.SetForTest(deeds);
            GM.RegionsUnlocked = regions;
        }

        /// <summary>The trophy up the ramp from eight different headings: it must never wedge in the hatch.</summary>
        private static IEnumerator BossRamp()
        {
            yield return Clear();
            Quiet();
            int deeds = Deeds.Mask, regions = GM.RegionsUnlocked;
            Transform ship = GM.Ship.transform;
            GM.Ship.SnapRamp(true);
            PlayerRefs p = GM.Player;
            PlayerCarry pc = PlayerCarry.Of(p);
            for (int n = 0; n < 8; n++)
            {
                Vector3 o = BrainCommands.OpenSpot();
                Creature boss = GM.Spawner.SpawnBoss(new Vector3(o.x, Land.Height(o.x, o.z) + 0.2f, o.z), Content.BullKiter, 1f);
                boss.TakeHit(new HitInfo { Damage = 100000f, WeakMultiplier = 1f, Point = boss.transform.position + Vector3.up * 3f, Direction = Vector3.forward });
                yield return TestRun.Wait(2.5f);
                Carcass body = boss.GetComponent<Carcass>();
                Vector3 pivot = body.Root.worldCenterOfMass;
                Quaternion turn = Quaternion.Euler(0f, n * 45f, 0f);
                foreach (Rigidbody rb in body.GetComponentsInChildren<Rigidbody>())
                {
                    rb.transform.SetPositionAndRotation(pivot + turn * (rb.position - pivot), turn * rb.rotation);
                    rb.position = rb.transform.position;
                    rb.rotation = rb.transform.rotation;
                }
                Vector3 foot = ship.TransformPoint(new Vector3(0f, 0f, -17.5f));
                foot.y = Land.Height(foot.x, foot.z) + 1.2f;
                Move(body, foot);
                yield return TestRun.Wait(2f);
                Vector3 lead = ship.TransformPoint(new Vector3(0f, 0f, -14f));
                PlaytestCommands.TeleportTo($"{F(lead.x)},{F(lead.y + 0.6f)},{F(lead.z)}");
                yield return TestRun.Wait(0.5f);
                pc.Begin(body);
                yield return TestRun.Wait(0.3f);
                p.transform.rotation = Quaternion.Euler(0f, ship.eulerAngles.y, 0f);
                p.Movement.TestMoveInput = new Vector2(0f, 1f);
                string trail = "", stuck = "";
                float t0 = Time.time, last = -99f;
                while (Time.time - t0 < 24f && !body.InHold && pc.Item == body)
                {
                    yield return TestRun.Wait(1.5f);
                    float z = ship.InverseTransformPoint(body.Root.worldCenterOfMass).z;
                    trail += $" {F(ship.InverseTransformPoint(p.transform.position).z)}/{F(z)}";
                    if (Mathf.Abs(z - last) < 0.1f && stuck == "") stuck = $"; stuck, turned {body.Root.transform.eulerAngles.y - ship.eulerAngles.y:0} degrees, {Touching(body)}";
                    last = z;
                }
                p.Movement.TestMoveInput = null;
                run.Pass("BossRamp", body.InHold, $"heading {n * 45}: z of me/the body{trail}; in the hold {body.InHold} after {Time.time - t0:0} s ({pc.EndReason}){stuck}");
                pc.Drop();
                Object.Destroy(body.gameObject);
                yield return TestRun.Wait(0.3f);
            }
            Deeds.SetForTest(deeds);
            GM.RegionsUnlocked = regions;
        }

        /// <summary>Dragging a trophy whose leg was pressed through the ramp plate: it comes free, and the ramp is solid for it again afterwards.</summary>
        private static IEnumerator Hooked()
        {
            yield return Clear();
            Quiet();
            int deeds = Deeds.Mask, regions = GM.RegionsUnlocked;
            Transform ship = GM.Ship.transform;
            GM.Ship.SnapRamp(true);
            PlayerRefs p = GM.Player;
            PlayerCarry pc = PlayerCarry.Of(p);
            for (int n = 0; n < 6; n++)
            {
                Vector3 o = BrainCommands.OpenSpot();
                Creature boss = GM.Spawner.SpawnBoss(new Vector3(o.x, Land.Height(o.x, o.z) + 0.2f, o.z), Content.BullKiter, 1f);
                boss.TakeHit(new HitInfo { Damage = 100000f, WeakMultiplier = 1f, Point = boss.transform.position + Vector3.up * 3f, Direction = Vector3.forward });
                yield return TestRun.Wait(2.5f);
                Carcass body = boss.GetComponent<Carcass>();
                Move(body, ship.TransformPoint(new Vector3(0f, 1.9f, -11.2f)));
                yield return TestRun.Wait(1.5f);
                List<CapsuleCollider> legs = body.GetComponentsInChildren<CapsuleCollider>().Where(c => c.name.StartsWith("LegUpper")).ToList();
                foreach (CapsuleCollider leg in legs)
                {
                    Rigidbody rb = leg.attachedRigidbody;
                    Vector3 axis = leg.transform.TransformDirection(leg.direction == 0 ? Vector3.right : leg.direction == 1 ? Vector3.up : Vector3.forward);
                    if (Vector3.Dot(leg.bounds.center - rb.position, axis) < 0f) axis = -axis;
                    rb.transform.rotation = Quaternion.FromToRotation(axis, Vector3.down) * rb.transform.rotation;
                    rb.rotation = rb.transform.rotation;
                }
                Physics.SyncTransforms();
                string pressed = Touching(body);
                PlaytestCommands.TeleportTo(PosArg(ship.TransformPoint(new Vector3(0f, 1.3f, -8.4f))));
                yield return TestRun.Wait(0.2f);
                pc.Begin(body);
                p.transform.rotation = Quaternion.Euler(0f, ship.eulerAngles.y, 0f);
                p.Movement.TestMoveInput = new Vector2(0f, 1f);
                float t0 = Time.time, last = -99f;
                string trail = "";
                while (Time.time - t0 < 14f && !body.InHold && pc.Item == body)
                {
                    yield return TestRun.Wait(1f);
                    float z = ship.InverseTransformPoint(body.Root.worldCenterOfMass).z;
                    trail += $" {F(z)}";
                    if (Mathf.Abs(z - last) < 0.1f) trail += $" [stuck: slipped {body.Unhooks}x, torso {body.Root.rotation.eulerAngles - ship.eulerAngles} at {V(ship.InverseTransformPoint(body.Root.worldCenterOfMass))}, v {V(body.Root.linearVelocity)}, {Touching(body)}]";
                    last = z;
                }
                p.Movement.TestMoveInput = null;
                run.Pass("Hooked", body.InHold && pressed.Contains("CargoRamp"), $"legs through the ramp ({pressed}); dragged, z{trail}: in the hold {body.InHold} after {Time.time - t0:0} s ({pc.EndReason})");
                pc.Drop();
                Object.Destroy(body.gameObject);
                yield return TestRun.Wait(0.3f);
            }
            Deeds.SetForTest(deeds);
            GM.RegionsUnlocked = regions;
        }

        private static string PosArg(Vector3 v) => $"{F(v.x)},{F(v.y)},{F(v.z)}";

        /// <summary>The slow gaits (dragging, a lift for two, a full bag, a normal walk) reach the speed they ask for at any frame rate.</summary>
        private static IEnumerator SlowWalk()
        {
            yield return Clear();
            Quiet();
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 60f);
            PlayerRefs p = GM.Player;
            PlaytestCommands.TeleportTo($"{F(o.x)},{F(Land.Height(o.x, o.z) + 0.1f)},{F(o.z)}");
            yield return TestRun.Wait(0.3f);
            p.transform.rotation = Quaternion.identity;
            var walk = typeof(PlayerMovement).GetField("walkSpeed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            float normal = (float)walk.GetValue(p.Movement);
            foreach (float share in new[] { 0.29f, 0.45f, 0.6f, 1f })
            {
                walk.SetValue(p.Movement, normal * share);
                float t0 = Time.time, sum = 0f;
                int n = 0;
                p.Movement.TestMoveInput = new Vector2(0f, 1f);
                while (Time.time - t0 < 2f)
                {
                    if (Time.time - t0 > 1f) { sum += p.Movement.HorizontalSpeed; n++; }
                    yield return null;
                }
                p.Movement.TestMoveInput = null;
                float speed = sum / Mathf.Max(1, n);
                run.Pass("SlowWalk", Mathf.Abs(speed - 5.5f * share) < 0.15f, $"asked for {5.5f * share:0.00} m/s, walked {speed:0.00} m/s at {n} frames a second");
                yield return TestRun.Wait(0.3f);
            }
            walk.SetValue(p.Movement, normal);
        }

        /// <summary>What a body's colliders are pressed against (for one that won't move).</summary>
        private static string Touching(Carcass body)
        {
            var names = new HashSet<string>();
            foreach (Collider part in body.GetComponentsInChildren<Collider>())
            {
                if (part.isTrigger || !part.enabled) continue;
                foreach (Collider other in Physics.OverlapBox(part.bounds.center, part.bounds.extents + Vector3.one * 0.05f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (other.transform.IsChildOf(body.transform)) continue;
                    if (Physics.ComputePenetration(part, part.transform.position, part.transform.rotation, other, other.transform.position, other.transform.rotation, out _, out float deep) && deep > 0.005f)
                        names.Add($"{part.name} in {other.name} {deep:0.00} m");
                }
            }
            return "pressed: " + (names.Count == 0 ? "nothing" : string.Join(", ", names.Take(8)));
        }

        /// <summary>Quiet ground for a test: no spawns, no director, the host's own Field Guide out of it.</summary>
        private static void Quiet()
        {
            HuntRecords.UseSlot(HuntRecords.TestSlot);
            GM.Spawner.enabled = false;
            GM.Director.enabled = false;
            spawnersPaused = true;
        }

        private static void SweepCleanup()
        {
            if (!spawnersPaused) return;
            spawnersPaused = false;
            HuntRecords.UseSlot(null);
            LureSac.RateScale = 1f;
            Scavenger.ForceBold = false;
            ChameleonBehaviour.StayPut = false;
            if (GM == null) return;
            GM.Spawner.enabled = true;
            GM.Director.enabled = true;
        }

        private static OrganInstance StockOrgan(string species, Rarity rarity, OrganCondition condition = OrganCondition.Intact)
        {
            OrganDef def = Organs.Def(species, rarity, 0);
            var o = new OrganInstance { Def = def, Size = 1f, Value = def.BaseValue, Condition = OrganCondition.Intact, Pos = 0.5f };
            if (condition != OrganCondition.Intact) Organs.SetCondition(o, condition);
            ShipStock.Add(o);
            return o;
        }

        /// <summary>Waits until the crewmate's stock has as many entries as the host's.</summary>
        private static IEnumerator StockArrives()
        {
            float until = Time.realtimeSinceStartup + 6f;
            do { yield return TestRun.Wait(0.4f); yield return Ask("stock"); }
            while (Val("count") != ShipStock.Count.ToString() && Time.realtimeSinceStartup < until);
        }

        private static IEnumerator VatIdle()
        {
            float until = Time.realtimeSinceStartup + 8f;
            while (Vat.Instance != null && Vat.Instance.Busy && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(1f);
        }

        /// <summary>Stands the crewmate in the hold, by the vat.</summary>
        private static IEnumerator CrewmateAboard()
        {
            Vector3 inside = HoldSlot(1);
            yield return Ask($"goto3 {F(inside.x)} {F(inside.y - 0.25f)} {F(inside.z)} 0");
        }

        private static IEnumerator VatTest()
        {
            yield return Clear();
            Quiet();
            if (Vat.Instance == null) { run.Pass("Vat", false, "no vat aboard"); yield break; }
            Vat.Instance.Cancel();
            HuntRecords.Clear();
            Recipes.Reset();
            ShipStock.Clear();
            yield return Ask("clearrecords");
            yield return CrewmateAboard();
            yield return TestRun.Wait(1f);
            yield return Ask("recipes");
            string before = answer;
            StockOrgan("Scuttler", Rarity.Common);
            StockOrgan("Scuttler", Rarity.Uncommon);
            yield return StockArrives();
            Vat.LastMade = null;
            yield return Ask("mix 0 1", 8f);
            string mix = answer;
            yield return VatIdle();
            yield return Ask("recipes");
            int brick = 1 << (int)Recipe.TallowBrick;
            bool made = Vat.LastMade?.Recipe == Recipe.TallowBrick && ShipStock.Count == 1 && Num("stock") == 1f;
            bool learned = Recipes.Known(Recipe.TallowBrick) && ((int)Num("mask") & brick) != 0 && ((int)Num("book") & brick) != 0 && ((int)Num("book", before) & brick) == 0;
            string after = answer;
            yield return Ask("caption");
            run.Pass("Vat", mix.Contains("asked=True") && mix.Contains("bubbled=True") && made && learned && answer.Contains("Tallow_brick"),
                $"crewmate mixed two organs ({mix}); host made {Vat.LastMade?.Recipe}, stock {ShipStock.Count}; crewmate before '{before}', after '{after}' (in its own Recipe Book too); it read '{Val("text")}'");

            // Two people press Mix at once: one of them is told why nothing came of it.
            ShipStock.Clear();
            for (int i = 0; i < 3; i++) StockOrgan("Scuttler", Rarity.Common, OrganCondition.Burst);
            OrganInstance a = StockOrgan("Scuttler", Rarity.Common), b = StockOrgan("Scuttler", Rarity.Common);
            yield return StockArrives();
            CoopProbe.Send("mix 0 1 2");
            Vat.Instance.ServerMix(new List<OrganInstance> { a, b });
            yield return TestRun.Wait(2f);
            yield return Ask("caption");
            string told = Val("text");
            yield return VatIdle();
            yield return StockArrives();
            run.Pass("Vat", told.Contains("already_bubbling") && ShipStock.Count == 4 && Num("count") == 4f,
                $"the host was first: the crewmate read '{told}' and its organs stay in the stock (host {ShipStock.Count}, crewmate {Val("count")}; expected 4 = three ruined ones and the sludge)");
            ShipStock.Clear();
        }

        private static IEnumerator FuelTest()
        {
            yield return Clear();
            Quiet();
            if (Vat.Instance == null) { run.Pass("Fuel", false, "no vat aboard"); yield break; }
            JerryCan.DestroyAll();
            Vat.Instance.Cancel();
            ShipStock.Clear();
            Buggy.Despawn();
            Buggy buggy = Buggy.SpawnAtShip();
            buggy.ApplyState(0.2f, 1f);
            for (int i = 0; i < 3; i++) StockOrgan("Scuttler", Rarity.Common, OrganCondition.Burst);
            yield return CrewmateAboard();
            yield return StockArrives();
            yield return Ask("mix 0 1 2", 8f);
            string mix = answer;
            yield return VatIdle();
            yield return Ask("props");
            JerryCan can = JerryCan.Cans.FirstOrDefault();
            run.Pass("Fuel", can != null && JerryCan.Cans.Count == 1 && Num("cans") == 1f, $"crewmate rendered three ruined organs ({mix}): cans on the host {JerryCan.Cans.Count}, on the crewmate's copy {Val("cans")}");
            if (can == null) yield break;
            yield return Ask($"pick {Id(can)}");
            string pick = answer;
            yield return Ask("pour", 8f);
            string poured = answer;
            yield return TestRun.Wait(0.8f);
            run.Pass("Fuel", pick.Contains("active=True") && poured.Contains("ok=True") && Near(buggy.Fuel, 0.6f) && Near(Num("fuel", poured), 0.6f) && Num("cans", poured) == 0f && JerryCan.Cans.Count == 0,
                $"crewmate carried it ({pick}) and poured it ({poured}): host tank {buggy.Fuel:0.000} (0.2 + 0.4), cans left {JerryCan.Cans.Count}");

            // The can from the store arrives on every machine too.
            JerryCan bought = JerryCan.Spawn(HoldSlot(2) + Vector3.up * 0.3f);
            yield return TestRun.Wait(1.5f);
            yield return Ask("props");
            run.Pass("Fuel", Num("cans") == 1f, $"a store can stands in the hold for the crewmate as well: {answer}");
            if (bought != null) Object.Destroy(bought.gameObject);
            ShipStock.Clear();
        }

        /// <summary>The crewmate mixes a lure, carries it at dusk (the host works out the heat), and it rides in the bed of a buggy they drive.</summary>
        private static IEnumerator LureTest()
        {
            yield return Clear();
            Quiet();
            if (Vat.Instance == null) { run.Pass("Lure", false, "no vat aboard"); yield break; }
            LureSac.DestroyAll();
            Vat.Instance.Cancel();
            ShipStock.Clear();
            StockOrgan("Chameleon", Rarity.Common);
            StockOrgan("Kiter", Rarity.Common);
            StockOrgan("Kiter", Rarity.Uncommon);
            yield return CrewmateAboard();
            yield return StockArrives();
            yield return Ask("mix 0 1 2", 8f);
            string mix = answer;
            yield return VatIdle();
            yield return Ask("props");
            LureSac lure = LureSac.Lures.FirstOrDefault();
            run.Pass("Lure", lure != null && lure.Region == 1 && Num("lures") == 1f && Num("region") == 1f, $"crewmate mixed three organs from the Flats ({mix}): host has '{(lure != null ? lure.Label : "none")}', crewmate sees {answer}");
            if (lure == null) yield break;

            EquipmentCommands.JumpToHour("19");
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 90f);
            Move(lure, new Vector3(o.x, Land.Height(o.x, o.z) + 0.5f, o.z));
            yield return TestRun.Wait(1f);
            yield return Ask($"goto {F(o.x)} {F(o.z - 3f)} 0");
            yield return Ask($"pick {Id(lure)}");
            string pick = answer;
            LureSac.RateScale = 5f;
            float heat0 = lure.Heat;
            yield return Ask("walk 0 4", 10f);
            string walk = answer;
            float walked = lure.Heat - heat0;
            yield return TestRun.Wait(0.5f);
            LureSac.RateScale = 0f; // the needle stands still while both sides are read
            yield return TestRun.Wait(0.5f);
            yield return Ask("props");
            bool smells = LureSac.CarriedBy(NetPlayer.For(ClientId));
            // Four seconds of walking at 5 times the rate: 20 / 90 s = 0.22.
            run.Pass("Lure", pick.Contains("active=True") && walked > 0.15f && walked < 0.35f && Near(Num("heat"), lure.Heat) && smells && Val("lureOwner") == "True",
                $"crewmate carried it ({pick}; {walk}): the host warmed it by {walked:0.00} (0.22 expected), the crewmate's sac shows {Val("heat")} (host {lure.Heat:0.00}); creatures smell it on them {smells}");
            yield return Ask("drop");
            yield return TestRun.Wait(1f);

            Buggy b = SpawnBuggy(o + Vector3.forward * 20f, 0f);
            yield return TestRun.Wait(1f);
            Move(lure, b.transform.TransformPoint(new Vector3(0f, 1.05f, -1.4f)));
            yield return TestRun.Wait(1.5f);
            bool inBed = b.Bed.Holds(lure.Root.worldCenterOfMass);
            Vector3 start = b.transform.position;
            yield return Ask("seat 0");
            string seat = answer;
            yield return Ask("straight 3 0.5", 12f);
            string drove = answer;
            yield return TestRun.Wait(1f);
            bool still = b.Bed.Holds(lure.Root.worldCenterOfMass);
            yield return Ask("leave");
            yield return TestRun.Wait(1f);
            run.Pass("Lure", inBed && still && Num("moved", drove) > 5f && lure.HasAuthority && !lure.Root.isKinematic && b.Bed.Holds(lure.Root.worldCenterOfMass),
                $"the lure in the bed {inBed}, the crewmate drove {Vector3.Distance(start, b.transform.position):0} m ({seat}; {drove}): still in the bed {still}, the host's again afterwards {lure.HasAuthority}");
            Buggy.Despawn();
            LureSac.DestroyAll();
        }

        /// <summary>The crewmate's full lure calls the Bull Kiter, they bring it down, drag it aboard, and the crew has its licence.</summary>
        private static IEnumerator BossTest()
        {
            yield return Clear();
            Quiet();
            HuntRecords.Clear();
            yield return Ask("clearrecords");
            LureSac.DestroyAll();
            Buggy.Despawn();
            int deeds0 = Deeds.Mask, regions0 = GM.RegionsUnlocked;
            Deeds.SetForTest(deeds0 & ~(1 << (int)Deeds.WeaponDeed(1)));
            GM.RegionsUnlocked = 1;
            GM.SetBossWounds(1, 1f, 0);
            EquipmentCommands.JumpToHour("19");
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 120f);
            LureSac lure = LureSac.Spawn(new Vector3(o.x, Land.Height(o.x, o.z) + 0.6f, o.z), 1, false);
            LureSac.LastSummoned = null;
            yield return TestRun.Wait(1f);
            yield return Ask($"goto {F(o.x)} {F(o.z - 3f)} 0");
            yield return Ask($"pick {Id(lure)}");
            string pick = answer;
            lure.SetHeat(1f);
            float until = Time.realtimeSinceStartup + 20f;
            while (LureSac.LastSummoned == null && Time.realtimeSinceStartup < until) yield return null;
            Creature boss = LureSac.LastSummoned;
            if (boss == null) { run.Pass("Boss", false, $"nothing answered the full lure ({pick}); heat {(lure != null ? lure.Heat : -1f):0.00}, '{LureSac.LastLine}'"); yield break; }
            NetPlayer them = NetPlayer.For(ClientId);
            float away = Vector3.Distance(boss.transform.position, them.transform.position);
            yield return TestRun.Wait(1.5f);
            ulong id = Id(boss);
            yield return Ask($"creature {id}");
            string seen = answer;
            yield return Ask("carrying");
            run.Pass("Boss", pick.Contains("active=True") && seen.Contains("kind=Bull_Kiter") && seen.Contains("replica=True") && seen.Contains("boss=True") && Val("active") == "False" && LureSac.Lures.Count == 0 && away > 35f,
                $"the lure in the crewmate's hands called {boss.Data.displayName} {away:0} m away; on their copy: {seen}; their hands are empty ({answer})");

            // What it does to them: it hunts the lure's carrier.
            until = Time.realtimeSinceStartup + 25f;
            float closest = away;
            while (Time.realtimeSinceStartup < until && closest > 20f) { closest = Mathf.Min(closest, Vector3.Distance(boss.transform.position, them.transform.position)); yield return null; }
            run.Pass("Boss", closest <= 20f, $"it came for the crewmate: {away:0} m -> {closest:0} m");

            float full = boss.Health;
            yield return Ask($"hit {id} 40 3 3", 8f);
            float hurt = full - boss.Health;
            bool shown = Near(Num("health"), boss.Health, 1f);
            yield return Ask($"hit {id} 100000 1 3", 8f);
            string dead = answer;
            yield return TestRun.Wait(2f);
            Carcass body = boss != null ? boss.GetComponent<Carcass>() : null;
            if (body == null) { run.Pass("Boss", false, $"the crewmate's hits didn't bring it down ({dead}); host health {boss.Health:0} of {full:0}"); yield break; }
            yield return Ask($"carcass {id}");
            string theirs = answer;
            yield return Ask("record Bull_Kiter");
            SpeciesRecord mine = HuntRecords.Find("Bull Kiter");
            run.Pass("Boss", hurt > 10f && shown && dead.Contains("dead=True") && Num("mass", theirs) == Mathf.Round(body.Mass * 100f) / 100f && theirs.Contains("dragOnly=True") && Num("kills") == 1f && Val("by") == "Contractor_2" && mine != null && mine.kills == 1 && mine.biggestBy == "Contractor 2",
                $"the crewmate's hits took {hurt:0} of {full:0} and killed it ({dead}); their body: {theirs} (host {body.Mass:0} kg); records: host {mine?.kills} by {mine?.biggestBy}, crewmate {answer}");

            // Home: from the foot of the ramp into the hold, dragged by the crewmate.
            Transform ship = GM.Ship.transform;
            GM.Ship.SnapRamp(true);
            Vector3 foot = ship.TransformPoint(new Vector3(0f, 0f, -17.5f));
            foot.y = Land.Height(foot.x, foot.z) + 1.2f;
            Move(body, foot);
            yield return TestRun.Wait(2f);
            Vector3 lead = ship.TransformPoint(new Vector3(0f, 0f, -14f));
            yield return Ask($"goto {F(lead.x)} {F(lead.z)}");
            yield return Ask($"pick {id}");
            pick = answer;
            string trail = "", stuck = "";
            float last = -99f;
            for (int i = 0; i < 15 && !body.BroughtAboard; i++)
            {
                yield return Ask($"walk {F(ship.eulerAngles.y)} 1.5", 12f);
                if (body == null) { run.Pass("Boss", false, $"the body was gone on the way in (z{trail}; credits {GM.Credits})"); yield break; }
                trail += $" {F(ship.InverseTransformPoint(body.Root.worldCenterOfMass).z)}";
                float z = ship.InverseTransformPoint(body.Root.worldCenterOfMass).z;
                if (Mathf.Abs(z - last) < 0.1f && stuck == "") stuck = $"; stuck, the crewmate at {V(ship.InverseTransformPoint(them.transform.position))}, the body turned {body.Root.transform.eulerAngles.y - ship.eulerAngles.y:0} degrees, {Touching(body)}";
                last = z;
                if (i == 0) trail += $" [{answer}]";
                if (Val("active") != "True") break;
            }
            bool dragged = body.BroughtAboard;
            yield return Ask("carrying");
            run.Pass("Boss", dragged, $"the crewmate dragged the body up the ramp alone ({pick}): ship-local z{trail}, aboard {dragged} ({answer}){stuck}");
            if (!dragged) { yield return Ask("drop"); yield return TestRun.Wait(0.5f); Move(body, GM.Ship.SpawnPoint.position + Vector3.up); }
            yield return TestRun.Wait(1.5f);
            yield return Ask("progress");
            string progress = answer;
            yield return Ask("caption");
            bool licence = GM.IsBossDefeated(1) && GM.LicenceForSale == 2;
            Shop.ApplyShipWide(ShopKind.Licence, GM); // bought, as BuyRpc does it
            yield return TestRun.Wait(0.5f);
            yield return Ask("progress");
            progress = answer;
            run.Pass("Boss", licence && ((int)Num("deeds", progress) & (1 << (int)Deeds.WeaponDeed(1))) != 0 && ((int)Num("unlocked", progress) & 2) != 0,
                $"licence held {licence}; crewmate: {progress}, last line '{Val("text")}'");
            yield return Ask("drop");
            yield return TestRun.Wait(0.5f);
            Object.Destroy(body.gameObject);
            EquipmentCommands.JumpToHour("10");
        }

        /// <summary>The wall aboard shows the host's records on both machines; each player's file stays their own.</summary>
        private static IEnumerator WallTest()
        {
            yield return Clear();
            Quiet();
            HuntRecords.Clear();
            yield return Ask("clearrecords");
            HuntRecords.NoteKill("Kiter", 1.42f, "You");
            HuntRecords.NoteKill("Scuttler", 1.13f, "Contractor 2");
            yield return TestRun.Wait(2f);
            yield return Ask("wall");
            string wall = Val("text"), host = CoopProbe.OneWord(RecordWall.Board("Contractor 1"));
            yield return Ask("record Kiter");
            run.Pass("Wall", wall == host && Num("kills") == 0f, $"crewmate's wall '{wall}', the host's records '{host}'; their own file is untouched ({answer})");

            HuntRecords.NoteKill("Kiter", 1.9f, "Contractor 2");
            yield return TestRun.Wait(2f);
            yield return Ask("wall");
            run.Pass("Wall", Val("text").Contains("1.90"), $"a new record reaches the wall: '{Val("text")}'");
        }

        /// <summary>Whoever holds the knife learns, and what they have learned decides whether they see the line.</summary>
        private static IEnumerator KnowledgeTest()
        {
            yield return Clear();
            Quiet();
            HuntRecords.Clear();
            CutTable t = CutTable.Instance;
            if (t == null) { run.Pass("Knowledge", false, "no cut table"); yield break; }
            ShipStock.Clear();
            yield return Ask("clearrecords");
            yield return Ask($"seedcuts Scuttler {HuntRecords.CutsToLearn - 1}");
            string seeded = answer;
            var guides = new List<string>();
            var records = new List<string>();
            for (int i = 0; i < 2; i++)
            {
                Carcass c = OnTable(KillAt(Content.Scuttler, new Vector3(0f, 0f, -30f)));
                float until = Time.realtimeSinceStartup + 5f;
                while (c != null && t.Seated != c && Time.realtimeSinceStartup < until) yield return null;
                yield return TestRun.Wait(1.5f);
                yield return Ask("cut", 45f);
                guides.Add(Val("guide"));
                if (i == 0) run.Add("info  Knowledge first cut: " + answer);
                yield return TestRun.Wait(1f);
                yield return Ask("record Scuttler");
                records.Add(answer);
            }
            run.Pass("Knowledge", seeded.Contains("learned=False") && guides[0] == "True" && records[0].Contains("learned=True") && guides[1] == "True" && HuntRecords.CleanCuts("Scuttler") == 0 && !HuntRecords.CutLearned("Scuttler"),
                $"crewmate began at '{seeded}'; line shown on the first cut {guides[0]}, then '{records[0]}'; line shown on the next {guides[1]}; the host, who only watched, has {HuntRecords.CleanCuts("Scuttler")} clean cuts");
            ShipStock.Clear();
        }

        /// <summary>A scavenger tugs a body out of the crewmate's hands: they are slowed, warned, and lose it.</summary>
        private static IEnumerator ThievesTest()
        {
            yield return Clear();
            Quiet();
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 90f);
            Carcass body = KillAt(Content.Kiter, o);
            yield return TestRun.Wait(1.5f);
            if (body == null) { run.Pass("Thieves", false, "no carcass"); yield break; }
            yield return Ask($"goto {F(o.x)} {F(o.z - 3f)} 0");
            yield return Ask($"pick {Id(body)}");
            string pick = answer;
            yield return Ask("carrying");
            float free = Num("factor");
            Scavenger.ForceBold = true;
            Creature thief = GM.Spawner.SpawnAt(Content.Scuttler, new Vector3(o.x, Land.Height(o.x, o.z - 14f) + 0.2f, o.z - 14f), false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(0.6f);
            if (thief == null || thief.Brain == null) { run.Pass("Thieves", false, "no scavenger"); yield break; }
            thief.Brain.Needs.Frozen = true;
            thief.Brain.Needs.Hunger = 1f;
            Scavenger sc = thief.Brain.Get<Scavenger>();
            float until = Time.realtimeSinceStartup + 40f;
            bool told = false;
            while (Time.realtimeSinceStartup < until && sc.Phase != Scavenger.Step.Tug) { told |= sc.Phase == Scavenger.Step.Tell; yield return null; }
            bool tug = sc.Phase == Scavenger.Step.Tug;
            yield return TestRun.Wait(1f);
            yield return Ask("carrying");
            string during = answer;
            until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && body != null && body.Net.AnyCarrier) yield return null;
            yield return TestRun.Wait(0.8f);
            yield return Ask("carrying");
            run.Pass("Thieves", pick.Contains("active=True") && told && tug && Num("tuggers", during) == 1f && Num("factor", during) < free - 0.05f && Val("active") == "False" && body != null && body.HasAuthority,
                $"it showed itself first {told}, then tugged {tug}: crewmate {during} (free factor {free:0.00}); after the tug: {answer}; the body is the host's again {body != null && body.HasAuthority}, thief is at {sc.Phase}");
        }

        /// <summary>The Chameleon: the coil shows on the crewmate's copy, and their stare drives it off.</summary>
        private static IEnumerator StareTest()
        {
            yield return Clear();
            Quiet();
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 90f);
            Creature c = GM.Spawner.SpawnAt(Content.Chameleon, new Vector3(o.x, Land.Height(o.x, o.z) + 0.2f, o.z), false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(1f);
            if (c == null || c.Brain == null || c.Brain.Get<ChameleonBehaviour>() == null) { run.Pass("Stare", false, "no Chameleon"); yield break; }
            ChameleonBehaviour ch = c.Brain.Get<ChameleonBehaviour>();
            // Let it settle down to lurk first; the crewmate then steps into view 8 m off.
            float until = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < until && ch.Now != ChameleonBehaviour.Mode.Lurk) yield return null;
            int before = ch.Relocations;
            Vector3 at = c.transform.position;
            yield return Ask($"goto {F(at.x)} {F(at.z - 8f)} 0");
            yield return Ask($"watch {Id(c)} 5", 12f);
            run.Pass("Stare", ch.Relocations > before && ch.LastRelocation == "stare", $"crewmate stared at it from 8 m ({answer}): it moved off {ch.Relocations - before} time(s), because of '{ch.LastRelocation}' ({ch.Now})");
            Object.Destroy(c.gameObject);

            // A Kiter wanders past another one: the crewmate, out of the stare's reach, sees the tail curl before the pounce.
            ChameleonBehaviour.StayPut = true;
            yield return Ask($"goto {F(o.x)} {F(o.z - 14f)} 180"); // back and turned round first: from 8 m their look alone drives the new one off
            c = GM.Spawner.SpawnAt(Content.Chameleon, new Vector3(o.x, Land.Height(o.x, o.z) + 0.2f, o.z), false, false, false, CreatureVariant.Normal);
            yield return TestRun.Wait(2f);
            ch = c.Brain.Get<ChameleonBehaviour>();
            at = c.transform.position;
            yield return Ask($"goto {F(at.x)} {F(at.z - 14f)} 0");
            GM.Spawner.SpawnAt(Content.Kiter, new Vector3(at.x, Land.Height(at.x, at.z + 3f) + 0.2f, at.z + 3f), false, false, false, CreatureVariant.Normal);
            yield return Ask($"watch {Id(c)} 10", 16f);
            run.Pass("Stare", ch.PreyStrikes > 0 && Num("coiled") > 0.2f, $"it pounced on a Kiter {ch.PreyStrikes} time(s); the crewmate's copy showed the curled tail for {Val("coiled")} s ({answer}); it left its spot {ch.Relocations} time(s) {ch.LastRelocation}");
            Object.Destroy(c.gameObject);
        }

        /// <summary>The crewmate's sale covers the first quota on its last day: pay day takes it, and the next morning the buggy waits and Region 2's gate stands open on both machines.</summary>
        private static IEnumerator NextDayTest()
        {
            if (GM.State != RunState.Landed) { run.Pass("NextDay", false, $"needs a landed run (state {GM.State})"); yield break; }
            yield return Clear(keepBodies: true);
            Buggy.Despawn();
            bool fresh = GM.Cycle == 1;
            Regions.Unlock(2);
            typeof(GameManager).GetProperty("Day").GetSetMethod(true).Invoke(GM, new object[] { GM.DaysPerCycle }); // tonight is pay day
            int need = Mathf.Max(0, GM.Quota - GM.Credits) + 50;
            ShipStock.Clear();
            while (ShipStock.TotalValue < need && ShipStock.Count < 60) StockOrgan("Rustback", Rarity.Rare);
            yield return StockArrives();
            yield return Ask("sell", 8f);
            string sold = answer;
            yield return TestRun.Wait(1f);
            yield return Ask("progress");
            string evening = answer;
            run.Pass("NextDay", fresh && !Deeds.Has(Deed.FirstQuota) && GM.Credits >= GM.Quota,
                $"day {GM.Day}, no quota paid yet {fresh}; the crewmate's sale ({sold}) covers the quota: {evening}");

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
            GM.Land();
            until = Time.realtimeSinceStartup + 40f;
            while ((GM.State != RunState.Landed || ShipCinematic.Playing) && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(3f);
            yield return Ask("progress");
            RegionGate gate = RegionGate.All.FirstOrDefault(g => g != null && g.TargetRegion == 2);
            run.Pass("NextDay", GM.Cycle == 2 && Buggy.Instance != null && GM.BuggyIssued && gate != null && !gate.Closed && Val("buggy") == "True" && Val("networked") == "True" && Val("issued") == "True" && ((int)Num("open") & 2) != 0,
                $"the next morning (day {GM.Day}): buggy by the ramp {Buggy.Instance != null}, Region 2's gate open {gate != null && !gate.Closed}; crewmate: {answer}");
        }
    }
}
