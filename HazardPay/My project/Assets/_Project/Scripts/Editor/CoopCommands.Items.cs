using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using Unity.Netcode;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Co-op tests for the store items of docs/ITEMS.md. <c>Online Items</c> runs them all; each also runs by its own name.
    /// Same two-copy setup as the other online tests (see CoopCommands).
    /// </summary>
    public static partial class CoopCommands
    {
        /// <summary>The host's side of a test: these deeds earned (mirrored to the crewmate) and this much money.</summary>
        private static IEnumerator ItemsSetup(int credits, params Deed[] deeds)
        {
            yield return Clear();
            Quiet();
            int mask = 0;
            foreach (Deed d in deeds) mask |= 1 << (int)d;
            Deeds.SetForTest(mask);
            GM.Upgrades = CrewUpgrade.None;
            GM.Worn = WornGear.None;
            GM.TrySpend(GM.Credits);
            GM.AddEarnings(credits);
            yield return Ask("bare");
            yield return TestRun.Wait(1.2f);
        }

        private static IEnumerator ItemsBuyTest()
        {
            yield return ItemsSetup(2000, Deed.FirstQuota, Deed.RegionBoss1, Deed.RegionBoss2);
            int credits = GM.Credits;
            yield return Ask("buy BedRails");
            string rails = answer;
            yield return Ask("buy Winch");
            yield return Ask("items");
            CrewUpgrade both = CrewUpgrade.BedRails | CrewUpgrade.Winch;
            run.Pass("ItemsBuy", (GM.Upgrades & both) == both && (int)Num("upgrades") == (int)GM.Upgrades && credits - GM.Credits == Content.BedRailsPrice + Content.WinchPrice && (int)Num("credits") == GM.Credits,
                $"the crewmate bought rails and the winch ({rails}): host {GM.Upgrades}, crewmate {Val("upgrades")}; spent {credits - GM.Credits}, both read {GM.Credits} credits");

            credits = GM.Credits;
            yield return Ask("buy Waders");
            yield return Ask("buy Suppressor");
            yield return Ask("items");
            run.Pass("ItemsBuy", (int)Num("worn") == (int)(WornGear.Waders | WornGear.Suppressor) && GM.Worn == WornGear.None && credits - GM.Credits == Content.WadersPrice + Content.SuppressorPrice,
                $"waders and suppressor are the buyer's own: crewmate worn {Val("worn")}, host worn {GM.Worn}; spent {credits - GM.Credits}");
        }

        private static IEnumerator ItemsCallTest()
        {
            yield return ItemsSetup(0);
            Vector3 me = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(me, 200f);
            Vector3 at = default;
            bool found = false;
            for (int i = 0; i < 24 && !found; i++)
            {
                Vector3 p = me + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * 95f;
                p.y = Land.Height(p.x, p.z);
                if (Regions.At(p) == Regions.At(me) && UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) { at = hit.position; found = true; }
            }
            if (!found) { run.Pass("ItemsCall", false, "no spot for a herd"); yield break; }
            yield return Ask($"goto {F(me.x)} {F(me.z)} 0");
            Vector3 toHerd = at - me;
            Wind.Override(Mathf.Atan2(toHerd.x, toHerd.z) * Mathf.Rad2Deg, 0.7f, true); // the worst case: toward the herd
            KiterHerd herd = GM.Spawner.SpawnHerd(Content.Kiter, at, 5);
            yield return TestRun.Wait(1.5f);
            float Away() => (float)herd.Members.Where(c => c != null && !c.IsDead).Average(c => (double)Senses.Flat(c.transform.position - me));
            float start = Away();
            yield return Ask("equip call");
            yield return Ask("blow");
            yield return TestRun.Wait(1f);
            bool walking = herd.Members.All(c => c != null && c.Called);
            yield return TestRun.Wait(20f);
            float end = Away();
            Wind.ClearOverride();
            run.Pass("ItemsCall", walking && start - end > 20f, $"the crewmate blew the call: the host's herd answers {walking}, {start:0} m -> {end:0} m from them in 21 s");
        }

        /// <summary>A parked buggy on open ground with this many Kiters put in its bed, one at a time.</summary>
        private static IEnumerator ItemsLoad(List<Carcass> bodies, int count)
        {
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 90f);
            Buggy b = SpawnBuggy(o, 0f);
            yield return TestRun.Wait(1.5f);
            for (int i = 0; i < count; i++)
            {
                Carcass c = KillAt(Content.Kiter, o + new Vector3(8f + i * 3f, 0f, 6f));
                if (c == null) continue;
                bodies.Add(c);
                yield return TestRun.Wait(1f);
                Move(c, b.transform.TransformPoint(new Vector3(0f, 1.6f, -1.7f)));
                yield return TestRun.Wait(2.5f);
            }
        }

        /// <summary>The crewmate presses E with a body in their arms: onto the table and off again, into the buggy and out again, into the chute.</summary>
        private static IEnumerator PlaceTest()
        {
            yield return Clear();
            Carcass c = KillAt(Content.Kiter, new Vector3(3f, 0f, -26f));
            yield return TestRun.Wait(1.5f);
            if (c == null) { run.Pass("Place", false, "no carcass"); yield break; }
            ulong id = Id(c);
            yield return Ask("goto 0 -30 0");
            yield return Ask($"pick {id}");
            string pick = answer;
            yield return Ask("put Table", 12f);
            string put = answer;
            yield return Ask($"lies {id}");
            float gap = c.Trunk.bounds.min.y - CutTable.Instance.BodySpot.y;
            run.Pass("Place", put.Contains("place=Table") && put.Contains("active=False") && CutTable.Instance.Seated == c && Mathf.Abs(gap) < 0.03f && Val("ontable") == "True" && Mathf.Abs(Num("gap")) < 0.06f,
                $"table: the crewmate's {pick}; {put}; the host has it seated {CutTable.Instance.Seated == c}, trunk {gap * 100f:0} cm above the top; the crewmate sees {answer}");

            yield return Ask($"liftoff {id}", 8f);
            string off = answer;
            yield return TestRun.Wait(0.5f);
            run.Pass("Place", off.Contains("active=True") && CutTable.Instance.Seated == null && c.IsCarried, $"tap E lifts it off again ({off}); the host's table is free {CutTable.Instance.Seated == null}");

            Buggy b = SpawnBuggy(new Vector3(10f, 0f, -20f), 0f);
            yield return TestRun.Wait(2f);
            yield return Ask("put Buggy", 12f);
            put = answer;
            yield return Ask($"lies {id}");
            run.Pass("Place", put.Contains("place=Buggy") && put.Contains("active=False") && c.Stowed && b.Bed.Holds(c.Root.worldCenterOfMass) && Val("stowed") == "True",
                $"buggy: {put}; strapped on the host {c.Stowed}, in the bed {b.Bed.Holds(c.Root.worldCenterOfMass)}; the crewmate sees {answer}");

            yield return Ask($"pick {id}", 12f);
            string again = answer;
            int credits = GM.Credits, worth = c.ChuteValue;
            yield return Ask("put Chute", 12f);
            run.Pass("Place", again.Contains("active=True") && answer.Contains("place=Chute") && worth > 0 && GM.Credits == credits + worth && c == null,
                $"chute: taken out of the bed ({again}); {answer}; the host's credits {credits} -> {GM.Credits} (worth {worth}), body gone {c == null}");
            Buggy.Despawn();
        }

        private static IEnumerator ItemsBundleTest()
        {
            yield return ItemsSetup(0);
            var bodies = new List<Carcass>();
            yield return ItemsLoad(bodies, 1);
            Carcass c = bodies.FirstOrDefault();
            if (c == null || !c.Stowed) { run.Pass("ItemsBundle", false, $"the body did not strap (stowed {(c != null && c.Stowed)})"); yield break; }
            yield return Ask("items");
            float there = Num("stowed");
            yield return Ask($"pick {Id(c)}", 12f);
            string pick = answer;
            yield return TestRun.Wait(0.8f);
            run.Pass("ItemsBundle", there == 1f && pick.Contains("active=True") && !c.Stowed,
                $"strapped on the crewmate's copy too ({there}); the crewmate lifted it ({pick}); unwrapped on the host {!c.Stowed}");
            yield return Ask("drop");
            Buggy.Despawn();
        }

        private static IEnumerator ItemsRideTest()
        {
            yield return ItemsSetup(0);
            var bodies = new List<Carcass>();
            yield return ItemsLoad(bodies, 4);
            Buggy b = Buggy.Instance;
            int loaded = bodies.Count(c => c != null && c.Stowed);
            yield return Ask("seat 0");
            string sat = answer;
            Vector3 from = b.transform.position;
            yield return Ask("straight 5 1", 20f);
            string drive = answer;
            yield return TestRun.Wait(1f);
            yield return Ask("items");
            float seen = Num("stowed");
            int kept = bodies.Count(c => c != null && c.Stowed && b.Bed.Holds(c.Root.worldCenterOfMass));
            run.Pass("ItemsRide", loaded == 4 && Vector3.Distance(from, b.transform.position) > 10f && kept == 4 && seen == 4f,
                $"{loaded} bundles strapped; the crewmate drove ({sat}; {drive}): still aboard on the host {kept}, strapped on the crewmate's copy {seen}");
            yield return Ask("leave");
            Buggy.Despawn();
        }

        private static IEnumerator ItemsTrapTest()
        {
            yield return ItemsSetup(0);
            foreach (BearTrap t in BearTrap.All.ToArray()) if (t != null) Object.Destroy(t.gameObject);
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 60f);
            yield return Ask($"goto {F(o.x)} {F(o.z)} 0");
            yield return Ask("equip trap");
            yield return Ask("settrap", 12f);
            yield return TestRun.Wait(0.8f);
            BearTrap trap = BearTrap.All.FirstOrDefault(t => t != null);
            yield return Ask("items");
            run.Pass("ItemsTrap", trap != null && !trap.Sprung && Num("traps") == 1f && Num("sprung") == 0f && Val("trap") == "False",
                $"the crewmate set it: host has it open {trap != null && !trap.Sprung}, crewmate sees {answer}");
            if (trap == null) yield break;
            Vector3 at = trap.transform.position;
            Creature kiter = GM.Spawner.SpawnAt(Content.Kiter, at + Vector3.up * 0.1f, false, false, false, CreatureVariant.Normal);
            float health = kiter.Health;
            yield return TestRun.Wait(1.5f);
            yield return Ask("items");
            run.Pass("ItemsTrap", trap.Sprung && kiter.Trapped && Mathf.Abs(health - kiter.Health - BearTrap.Damage) < 0.1f && Num("sprung") == 1f,
                $"a Kiter walked in: host sprung {trap.Sprung}, held {kiter.Trapped}, lost {health - kiter.Health:0}; crewmate sees sprung {Val("sprung")}");
            Object.Destroy(kiter.gameObject);
            Object.Destroy(trap.gameObject);
        }

        private static IEnumerator ItemsWinchTest()
        {
            yield return ItemsSetup(0);
            GM.Upgrades = CrewUpgrade.Winch;
            var bodies = new List<Carcass>();
            yield return ItemsLoad(bodies, 0);
            Buggy b = Buggy.Instance;
            Vector3 behind = b.Tow.HookWorld - b.transform.forward * 3.5f;
            Carcass c = KillAt(Content.Kiter, behind);
            yield return TestRun.Wait(2.5f);
            yield return Ask("hook", 12f);
            string hook = answer;
            yield return TestRun.Wait(9f);
            bool inBed = c != null && (c.Stowed || b.Bed.Holds(c.Root.worldCenterOfMass));
            yield return Ask("items");
            run.Pass("ItemsWinch", inBed && Num("stowed") == 1f, $"the crewmate ran the winch ({hook}): in the host's bed {inBed}, strapped on the crewmate's copy {Val("stowed")}");
            Buggy.Despawn();
        }

        private static IEnumerator ItemsSmgTest()
        {
            yield return ItemsSetup(0);
            Vector3 o = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(o, 90f);
            PlaytestCommands.TeleportTo($"{F(o.x)},{F(Land.Height(o.x, o.z) + 0.1f)},{F(o.z)}");
            yield return Ask($"goto {F(o.x)} {F(o.z + 4f)} 0");
            NetPlayer mate = NetPlayer.For(ClientId);
            var heard = new List<float>();
            void Heard(Vector3 p, float r) => heard.Add(r);
            foreach (bool quiet in new[] { false, true })
            {
                if (quiet) { GM.TrySpend(GM.Credits); GM.AddEarnings(Content.SuppressorPrice); Deeds.SetForTest(1 << (int)Deed.RegionBoss2); yield return TestRun.Wait(1.2f); yield return Ask("buy Suppressor"); }
                yield return Ask("equip smg");
                yield return TestRun.Wait(0.8f);
                int held = mate.Held.Value, before = mate.AttacksSeen;
                bool drawn = mate.ShowsSmg, tube = mate.ShowsSuppressor;
                heard.Clear();
                Noise.Made += Heard;
                yield return Ask("fire 3", 12f);
                yield return TestRun.Wait(0.5f);
                Noise.Made -= Heard;
                float radius = quiet ? Content.SuppressedNoise : Noise.Gunshot;
                run.Pass("ItemsSmg", held == (quiet ? 6 | NetPlayer.SuppressedBit : 6) && drawn && tube == quiet && mate.AttacksSeen - before == 3 && mate.LastAttack == (quiet ? 3 : 2) && heard.Count(r => r == radius) == 3,
                    $"{(quiet ? "suppressed" : "bare")}: the host draws the SMG {drawn}, tube {tube} (held {held}); {mate.AttacksSeen - before} shots shown and played (kind {mate.LastAttack}), heard at {string.Join(", ", heard)} m ({answer})");
            }
        }

        /// <summary>Upgrades and each contractor's worn gear come back on Continue. Runs from the ground or from orbit, and ends in orbit.</summary>
        private static IEnumerator ItemsContinueTest()
        {
            yield return ItemsSetup(2000, Deed.FirstQuota, Deed.RegionBoss1, Deed.RegionBoss2);
            yield return Ask("buy BedRails");
            yield return Ask("buy Waders");
            yield return Ask("buy Suppressor");
            yield return TestRun.Wait(3f);
            if (GM.State == RunState.Landed)
            {
                Bounds hold = GM.Ship.Interior;
                Vector3 inside = HoldSlot(1);
                yield return Ask($"goto3 {F(inside.x)} {F(inside.y - 0.25f)} {F(inside.z)} 0");
                GM.Player.transform.position = new Vector3(hold.center.x + 1f, hold.min.y + 1.4f, hold.center.z - 6f);
                Physics.SyncTransforms();
                yield return TestRun.Wait(0.5f);
                GM.LaunchNow();
                ShipCinematic.Skip();
                float until = Time.realtimeSinceStartup + 10f;
                while (GM.State != RunState.Orbit && Time.realtimeSinceStartup < until) yield return null;
                yield return TestRun.Wait(3f);
            }
            RunSave.UseSlot("run_save_coop_items.json");
            bool wrote = GM.SaveRun(false);
            bool read = RunSave.TryLoad(out RunSaveData d, out string error);
            if (!read) { run.Pass("ItemsContinue", false, $"wrote {wrote}, read {read} {error}"); RunSave.Delete(); RunSave.UseSlot(null); yield break; }
            GM.Upgrades = CrewUpgrade.None;
            yield return Ask("bare");
            yield return TestRun.Wait(2.5f);
            GM.ApplySave(d);
            yield return TestRun.Wait(3f);
            yield return Ask("items");
            run.Pass("ItemsContinue", GM.Upgrades == CrewUpgrade.BedRails && (int)Num("upgrades") == (int)CrewUpgrade.BedRails && (int)Num("worn") == (int)(WornGear.Waders | WornGear.Suppressor) && GM.Worn == WornGear.None,
                $"continued: upgrades host {GM.Upgrades} / crewmate {Val("upgrades")}; worn crewmate {Val("worn")} (waders + suppressor = 6), host {GM.Worn}");
            RunSave.Delete();
            RunSave.UseSlot(null);
        }
    }
}
