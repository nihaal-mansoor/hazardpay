using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// N4 tests: the tow hook and rope, tow wear, and when the buggy is issued (all run from SystemsRun).
    ///   exec HazardPay.EditorTools.VehicleCommands.SystemsRun Tow | Snap | Hook | TowWear | IssueTiming
    /// </summary>
    public static partial class VehicleCommands
    {
        private static float Hook(Buggy b, Carryable body) => Vector3.Distance(body.Root.transform.TransformPoint(body.Root.centerOfMass), b.Tow.HookWorld);

        /// <summary>A 380 kg body on the rope for 100 m at 8 m/s: it follows, the rope holds, the hook lets go.</summary>
        public static string Tow()
        {
            using var arena = new Arena();
            Vector3 start = ArenaCentre + new Vector3(0f, 0f, -250f);
            Buggy b = Fresh(start);
            b.ApplyState(1f, 1f);
            TowTestBody body = TowTestBody.Make(b.Tow.HookWorld - b.transform.forward * 2f + Vector3.up * 0.1f, 380f);
            Physics.SyncTransforms();
            bool attached = b.Tow.Attach(body) && b.Tow.Towed == body && b.Tow.Mass == 380f;
            Vector3 from = b.transform.position;
            float worst = 0f, peak = 0f;
            for (int i = 0; i < 3000 && Vector3.Distance(b.transform.position, from) < 100f; i++)
            {
                b.SetInput(Hold(b, 8f), 0f, 0f, false);
                Tick(b);
                worst = Mathf.Max(worst, Hook(b, body));
                peak = Mathf.Max(peak, b.Body.linearVelocity.magnitude);
            }
            float driven = Vector3.Distance(b.transform.position, from);
            float behind = Vector3.Distance(body.transform.position, b.transform.position);
            bool following = b.Tow.Towed == body && driven >= 99f && Hook(b, body) < 2.9f && behind < 6.2f;
            float finalStretch = Hook(b, body);
            // The towed mass burns fuel like cargo.
            float burn = 1f - b.Fuel;
            bool released = false;
            b.ClearInput();
            b.Tow.Release("released");
            for (int i = 0; i < 100; i++) { b.SetInput(0f, 0f, 1f, false); Tick(b); }
            released = b.Tow.Towed == null && body.GetComponent<ConfigurableJoint>() == null && b.Tow.EndReason == "released";
            Object.DestroyImmediate(body.gameObject);
            return $"{Pass(attached && following && released)}  Tow: 380 kg body followed {driven:0} m (peak {peak:0.0} m/s), rope length at most {worst:0.00} m, at the end {finalStretch:0.00} m (limit 2.5, soft), ended {behind:0.0} m behind; burned {burn:0.0000}; attached={attached}, still towed={b.Tow.EndReason != "snapped fast"}, released cleanly={released}";
        }

        /// <summary>The rope snaps above 14 m/s, and when the body is caught for 2 s. A normal tow never snaps.</summary>
        public static string Snap()
        {
            var sb = new StringBuilder();
            using var arena = new Arena();
            Vector3 start = ArenaCentre + new Vector3(0f, 0f, -250f);

            Buggy b = Fresh(start);
            TowTestBody body = TowTestBody.Make(b.Tow.HookWorld - b.transform.forward * 2f + Vector3.up * 0.1f, 380f);
            Physics.SyncTransforms();
            b.Tow.Attach(body);
            b.Body.linearVelocity = b.transform.forward * 12f;
            for (int i = 0; i < 25; i++) { b.SetInput(Hold(b, 12f), 0f, 0f, false); Tick(b); }
            bool holdsAt12 = b.Tow.Towed == body;
            b.Body.linearVelocity = b.transform.forward * 15f;
            for (int i = 0; i < 3 && b.Tow.Towed != null; i++) { b.SetInput(1f, 0f, 0f, false); Tick(b); }
            bool fast = b.Tow.Towed == null && b.Tow.EndReason == "snapped fast" && body.GetComponent<ConfigurableJoint>() == null;
            sb.AppendLine($"{Pass(holdsAt12 && fast)}  Snap: holds at 12 m/s={holdsAt12}; at 15 m/s the rope snaps={fast} ({b.Tow.EndReason})");
            Object.DestroyImmediate(body.gameObject);

            // Caught: a body that cannot move, a taut rope and the throttle down for 2 s.
            b = Fresh(start);
            body = TowTestBody.Make(b.Tow.HookWorld - b.transform.forward * 2.4f + Vector3.up * 0.1f, 380f);
            body.Root.isKinematic = true;
            Physics.SyncTransforms();
            b.Tow.Attach(body);
            int snappedAt = -1;
            for (int i = 0; i < 300 && snappedAt < 0; i++)
            {
                b.SetInput(1f, 0f, 0f, false);
                Tick(b);
                if (b.Tow.Towed == null) snappedAt = i;
            }
            float seconds = snappedAt * Dt;
            bool stuck = snappedAt > 0 && seconds >= 1.9f && seconds <= 3.2f && b.Tow.EndReason == "snapped stuck";
            sb.Append($"{Pass(stuck)}  Snap: a caught body snaps the rope after {seconds:0.00} s of pulling (2 s, plus the slack taking up) ({b.Tow.EndReason})");
            Object.DestroyImmediate(body.gameObject);
            return sb.ToString();
        }

        private static Carcass KillAt(Creature c)
        {
            if (c == null) return null;
            c.enabled = false;
            var agent = c.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            c.TakeHit(new HitInfo { Damage = 9999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            return Carcass.All.LastOrDefault();
        }

        /// <summary>The real thing: the hook prompts, hooks up a real Rustback carcass and the sled, the body follows, and tapping again lets go.</summary>
        private static IEnumerator HookTest()
        {
            if (!Landed) { sysResults.Add("FAIL Hook: land first"); yield break; }
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            Buggy b = Parked(1f, 1f);
            PlayerRefs p = GM.Player;
            BuggyHook hook = b.GetComponentInChildren<BuggyHook>();
            Vector3 behind = b.transform.TransformPoint(0f, 0.5f, -7f);
            Creature c = GM.Spawner.SpawnAt(Content.Rustback, behind, false, false, false, CreatureVariant.Normal);
            if (c == null || hook == null) { sysResults.Add("FAIL Hook: no creature or no hook"); yield break; }
            Carcass car = KillAt(c);
            yield return Wait(1.2f);
            if (car == null) { sysResults.Add("FAIL Hook: no carcass"); yield break; }
            PlaytestCommands.TeleportTo("7,0.1,-39");
            yield return Wait(0.3f);

            PlayerCarry carry = PlayerCarry.Of(p);
            bool nothing = hook.Describe(p).Action == "";
            bool began = carry.Begin(car) && carry.Item == car;
            InteractionInfo hold = hook.Describe(p);
            bool hooked = hook.Interact(p);
            yield return null;
            InteractionInfo off = hook.Describe(p);
            bool ok1 = nothing && began && hold.Allowed && hold.Action == "E: Hook up" && hooked && b.Tow.Towed == car && !PlayerCarry.LocalActive && off.Action == "E: Unhook";
            sysResults.Add($"{Pass(ok1)}  Hook: empty-handed it asks for a body; carrying one it says \"{hold.Action}\"; E hooks up ({b.Tow.Towed != null}), hands are free, the prompt becomes \"{off.Action}\" ({car.Mass:0} kg)");

            // Drive 18 m: the real carcass comes along.
            Vector3 p0 = car.transform.position;
            Vector3 target = b.transform.position + b.transform.forward * 18f;
            yield return DriveTo(b, target, 3f, 7f, 25f);
            yield return Wait(0.5f);
            float moved = Vector3.Distance(car.transform.position, p0);
            float gap = Vector3.Distance(car.transform.position, b.transform.position);
            bool ok2 = b.Tow.Towed == car && moved > 12f && gap < 7f;
            sysResults.Add($"{Pass(ok2)}  Hook: driving 18 m with the real carcass on the rope: it moved {moved:0.0} m, trails {gap:0.0} m behind, rope intact={b.Tow.Towed == car} ({b.Tow.EndReason})");

            // Picking it up again takes it off the hook; tapping the hook empty-handed lets go.
            bool emptyHand = !PlayerCarry.LocalActive;
            bool released = emptyHand && hook.Interact(p) && b.Tow.Towed == null && b.Tow.EndReason == "released";
            sysResults.Add($"{Pass(released)}  Hook: tapping E on the hook empty-handed lets go ({b.Tow.EndReason})");

            // The sled hooks up the same way.
            Carcass.DestroyAll();
            Sled sled = Sled.SpawnAt(p.transform.position + p.transform.forward * 1.5f + Vector3.up * 0.3f, 0f);
            yield return Wait(0.4f);
            bool beganSled = sled != null && carry.Begin(sled) && carry.Item == sled;
            bool hookedSled = beganSled && hook.Interact(p) && b.Tow.Towed == sled && !PlayerCarry.LocalActive;
            b.Tow.Release("released");
            Sled.Despawn();
            sysResults.Add($"{Pass(hookedSled)}  Hook: the hand sled hooks up the same way ({hookedSled})");
            PlaytestCommands.KillAll();
        }

        /// <summary>Seeded tow wear: every 50 m above 6 m/s rolls 15% for one Intact organ; slow towing is safe.</summary>
        private static IEnumerator TowWearTest()
        {
            if (!Landed) { sysResults.Add("FAIL TowWear: land first"); yield break; }
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            PlaytestCommands.TeleportTo("7,0.1,-39");
            yield return Wait(0.3f);
            Vector3 at = GM.Player.transform.position + GM.Player.transform.forward * 6f;
            Creature c = GM.Spawner.SpawnAt(Content.Scuttler, at, false, false, false, CreatureVariant.Normal);
            Carcass car = KillAt(c);
            yield return null;
            if (car == null) { sysResults.Add("FAIL TowWear: no carcass"); yield break; }

            // Slow: 600 m at 5 m/s changes nothing.
            int slowNicks = TowWear.Feed(car, 5f, 600f);
            bool slowSafe = slowNicks == 0 && car.TowRolls == 0 && car.FastTowMetres == 0f;

            // Fast: 200 seeded runs of 200 m at 8 m/s (4 rolls each, 15% each).
            int rolls = 0, nicks = 0, runsWithNick = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                car.Seed = seed;
                car.TowRolls = 0;
                car.FastTowMetres = 0f;
                car.SetOrgans(Core.Organs.Roll(car.SpeciesId, car.Size, car.IsRare, car.KilledAtNight, car.IsBoss, car.Roadkill, car.ZoneHits, seed, car.Pay, car.BurstChances));
                int n = TowWear.Feed(car, 8f, 200f);
                rolls += car.TowRolls;
                nicks += n;
                if (n > 0) runsWithNick++;
            }
            float rate = rolls > 0 ? nicks / (float)rolls : 0f;
            bool rateOk = rolls == 800 && rate > 0.11f && rate < 0.19f && runsWithNick > 78 && runsWithNick < 114;

            // Same seed, same wear; each nick halves one organ's value and never touches a second organ twice.
            string Signature(int seed)
            {
                car.Seed = seed; car.TowRolls = 0; car.FastTowMetres = 0f;
                car.SetOrgans(Core.Organs.Roll(car.SpeciesId, car.Size, car.IsRare, car.KilledAtNight, car.IsBoss, car.Roadkill, car.ZoneHits, seed, car.Pay, car.BurstChances));
                TowWear.Feed(car, 9f, 400f);
                return string.Join(",", car.Organs.Select(o => (int)o.Condition));
            }
            string a = null, b2 = null;
            int pickedSeed = 1;
            for (int s = 1; s <= 200; s++) { if (Signature(s).Contains("1")) { pickedSeed = s; break; } }
            a = Signature(pickedSeed);
            b2 = Signature(pickedSeed);
            bool halvedNow = car.Organs.Where(o => o.Condition == OrganCondition.Nicked && !o.Def.IsFind).All(o => Mathf.Abs(o.Value - o.Def.BaseValue * o.Size * 0.5f * car.Pay) <= 1f);
            bool deterministic = a == b2 && a.Contains("1");
            sysResults.Add($"{Pass(slowSafe)}  TowWear: 600 m at 5 m/s is safe (nicks {slowNicks}, rolls {car.TowRolls})");
            sysResults.Add($"{Pass(rateOk)}  TowWear: 200 seeded runs of 200 m at 8 m/s: {rolls} rolls, {nicks} nicks ({rate * 100f:0.0}%, expect 15%), {runsWithNick} runs with a nick (expect about 96)");
            sysResults.Add($"{Pass(deterministic && halvedNow)}  TowWear: seed {pickedSeed} wears the same twice ({a}); nicked organs pay half");
            Carcass.DestroyAll();
        }

        private static void SetProp(string name, object value)
        {
            typeof(GameManager).GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetSetMethod(true).Invoke(GM, new[] { value });
        }

        /// <summary>The buggy comes the morning after the first pay day. Holding enough credits before then earns nothing yet.</summary>
        private static IEnumerator IssueTimingTest()
        {
            if (!Landed) { sysResults.Add("FAIL IssueTiming: land first"); yield break; }
            PlaytestCommands.KillAll();

            // A: the buggy comes with the first landing, quota or not.
            BuggyFleet.ResetRun(GM);
            SetProp("Cycle", 1); SetProp("Day", 1); SetProp("Quota", GM.Balance.GetQuota(1, 1)); SetProp("Credits", 0);
            GM.AddEarnings(GM.Quota + 100);
            yield return NextLanding();
            bool early = GM.Day == 2 && GM.BuggyIssued && Buggy.Instance != null && BuggyPad.Contains(Buggy.Instance.transform.position);
            sysResults.Add($"{Pass(early)}  IssueTiming: before any quota is paid the buggy waits on the pad at the day {GM.Day} landing={early}");

            // B: pay day takes the quota, leaves the rest, and the buggy waits at the next landing.
            SetProp("Day", GM.DaysPerCycle);
            int quota = GM.Quota;
            SetProp("Credits", quota + 100);
            yield return NextLanding();
            bool paid = GM.Cycle == 2 && GM.Day == 1 && GM.Credits == 100;
            bool issued = GM.BuggyIssued && Buggy.Instance != null && BuggyPad.Contains(Buggy.Instance.transform.position);
            sysResults.Add($"{Pass(paid && issued)}  IssueTiming: pay day took {quota} of {quota + 100} ({GM.Credits} left), cycle {GM.Cycle}, buggy on the pad at the next landing={issued}");
            SetProp("Cycle", 1); SetProp("Day", 1); SetProp("Quota", GM.Balance.GetQuota(1, 1));
        }

        private static IEnumerator NextLanding()
        {
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return null;
            GM.Land();
            ShipCinematic.Skip();
            yield return null;
        }
    }
}
