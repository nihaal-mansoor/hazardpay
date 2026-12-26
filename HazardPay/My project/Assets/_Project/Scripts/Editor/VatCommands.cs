using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEditor;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for T9 (vat, recipes, lure, summon). Play mode, landed:
    ///   exec HazardPay.EditorTools.VatCommands.Run all     (Mix Discover Fuel Panel LureWindow LureFill Drop Summon Smell)
    ///   exec HazardPay.EditorTools.VatCommands.Report
    ///   exec HazardPay.EditorTools.VatCommands.Shot vat|panel|lure   (for a gameshot), then .Release
    /// </summary>
    public static class VatCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly TestRun run = new TestRun("Vat");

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
            Add("Mix", Mix);
            Add("Discover", Discover);
            Add("Fuel", Fuel);
            Add("Panel", Panel);
            Add("LureWindow", LureWindow);
            Add("LureFill", LureFill);
            Add("Drop", Drop);
            Add("Summon", Summon);
            Add("Smell", Smell);
            run.Cleanup = Cleanup;
            return run.Start(tests);
        }

        public static string Report() => run.Report();

        public static string Shot(string what)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            if (what == "lure")
            {
                Field();
                EquipmentCommands.JumpToHour("19");
                LureSac.Spawn(GM.Player.transform.position + GM.Player.transform.forward * 1.8f + Vector3.up * 0.4f, 1, false).SetHeat(0.6f);
                return "a warm lure ahead";
            }
            Transform vat = Vat.Instance.transform;
            Teleport(vat.position + vat.forward * 2.2f + Vector3.up * 0.05f, -vat.forward);
            Stock(("Kiter", Rarity.Common, OrganCondition.Intact), ("Kiter", Rarity.Uncommon, OrganCondition.Intact), ("Chameleon", Rarity.Common, OrganCondition.Nicked),
                  ("Kiter", Rarity.Rare, OrganCondition.Burst));
            if (what == "panel")
            {
                Recipes.Discover(Recipe.TallowBrick);
                Recipes.Discover(Recipe.RegionLure);
                UIState.VatOpen = true;
                EditorApplication.delayCall += () => EditorApplication.delayCall += () => { if (UiRoot.Instance != null) UiRoot.Instance.Vat.TestPick(2); };
            }
            return "at the vat";
        }

        public static string Release()
        {
            Cleanup();
            return "cleaned up";
        }

        private static void Cleanup()
        {
            LureSac.RateScale = 1f;
            UIState.VatOpen = false;
            if (GM == null || GM.Player == null) return;
            GM.Player.Movement.TestMoveInput = null;
            PlayerCarry.Of(GM.Player).Drop();
            LureSac.DestroyAll();
            if (Vat.Instance != null) Vat.Instance.Cancel();
            foreach (JerryCan c in JerryCan.Cans.ToArray()) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            if (GM.ActiveBoss != null) { UnityEngine.Object.Destroy(GM.ActiveBoss.gameObject); GM.ActiveBoss = null; }
            foreach (Creature c in Creature.Alive.ToArray()) if (c != null && c.IsBoss) UnityEngine.Object.Destroy(c.gameObject);
            ShipStock.Clear();
            Recipes.Reset();
            if (GM.Spawner != null) GM.Spawner.enabled = true;
            if (GM.Director != null) GM.Director.enabled = true;
            typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false);
            if (GM.State == RunState.Landed) EquipmentCommands.JumpToHour("10");
        }

        // ---------- helpers ----------

        private static OrganInstance Organ(string species, Rarity rarity, OrganCondition condition = OrganCondition.Intact, int slot = 0)
        {
            OrganDef def = Organs.Def(species, rarity, slot);
            var o = new OrganInstance { Def = def, Size = 1f, Value = def.BaseValue, Condition = OrganCondition.Intact, Pos = 0.5f };
            if (condition != OrganCondition.Intact) Organs.SetCondition(o, condition);
            return o;
        }

        private static List<OrganInstance> Stock(params (string s, Rarity r, OrganCondition c)[] what)
        {
            ShipStock.Clear();
            var list = what.Select(w => Organ(w.s, w.r, w.c)).ToList();
            foreach (OrganInstance o in list) ShipStock.Add(o);
            return list;
        }

        private static void Teleport(Vector3 at, Vector3 face)
        {
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            face.y = 0f;
            GM.Player.transform.SetPositionAndRotation(at, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
            cc.enabled = true;
            GM.Player.Movement.ResetVelocity();
            GM.Player.Look.ResetPitch();
        }

        /// <summary>Out on The Flats, nothing else alive near, nothing spawning, can't die.</summary>
        private static void Field()
        {
            typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, true);
            GM.Spawner.enabled = false;
            GM.Director.enabled = false;
            Vector3 p = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(p, 80f);
            Teleport(p + Vector3.up * 0.1f, Vector3.forward);
        }

        private static LureSac Lure(int region, bool prime = false) =>
            LureSac.Spawn(GM.Player.transform.position + GM.Player.transform.forward * 1.1f + Vector3.up * 0.8f, region, prime);

        /// <summary>Walks a small circle for the given time (or until the test says stop).</summary>
        private static IEnumerator Walk(float seconds, Func<bool> stop = null)
        {
            float start = Time.time;
            while (Time.time - start < seconds && (stop == null || !stop()))
            {
                float a = (Time.time - start) * 1.2f;
                GM.Player.Movement.TestMoveInput = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                yield return null;
            }
            GM.Player.Movement.TestMoveInput = null;
        }

        private static string Mixed(List<OrganInstance> picks)
        {
            MixResult r = Recipes.Resolve(picks);
            return $"{r.Recipe}:{r.Value}:{r.Region}";
        }

        // ---------- tests ----------

        private static IEnumerator Mix()
        {
            const OrganCondition ok = OrganCondition.Intact, nick = OrganCondition.Nicked, burst = OrganCondition.Burst;
            OrganInstance K(Rarity r, OrganCondition c = ok) => Organ("Kiter", r, c);
            var wrong = new List<string>();
            int checkedCount = 0;
            void Expect(string name, string want, params OrganInstance[] picks)
            {
                checkedCount++;
                string got = Mixed(picks.ToList());
                if (got != want) wrong.Add($"{name}: wanted {want}, got {got}");
            }
            Expect("3 burst", "FuelCan:0:0", K(Rarity.Common, burst), K(Rarity.Rare, burst), K(Rarity.Common, burst));
            Expect("2 nicked + 1 burst", "FuelCan:0:0", K(Rarity.Common, nick), K(Rarity.Uncommon, nick), K(Rarity.Common, burst));
            Expect("brick", "TallowBrick:88:0", K(Rarity.Common), K(Rarity.Uncommon));
            OrganInstance n = K(Rarity.Common, nick);
            Expect("nicked brick", $"TallowBrick:{Mathf.RoundToInt((n.Value + 40) * 1.6f * 0.75f)}:0", n, K(Rarity.Uncommon));
            Expect("oil", "RefinedOil:352:0", K(Rarity.Uncommon), K(Rarity.Rare));
            Expect("extract", "PrimeExtract:1560:0", K(Rarity.Rare), K(Rarity.Epic));
            Expect("Flats lure", "RegionLure:0:1", K(Rarity.Common), Organ("Chameleon", Rarity.Common), K(Rarity.Uncommon));
            Expect("Bloomfen lure", "RegionLure:0:2", Organ("Scuttler", Rarity.Common), Organ("Rustback", Rarity.Common), Organ("Scuttler", Rarity.Uncommon));
            Expect("no uncommon", "Sludge:5:0", K(Rarity.Common), K(Rarity.Common), K(Rarity.Rare));
            Expect("mixed regions", "Sludge:5:0", K(Rarity.Common), Organ("Scuttler", Rarity.Common), K(Rarity.Uncommon));
            Expect("2 commons", "Sludge:5:0", K(Rarity.Common), K(Rarity.Common));
            Expect("burst in a brick", "Sludge:5:0", K(Rarity.Common, burst), K(Rarity.Uncommon));
            Expect("prime (3)", "PrimeLure:0:1", K(Rarity.Common), K(Rarity.Uncommon), K(Rarity.Legendary));
            Expect("prime (4)", "PrimeLure:0:1", K(Rarity.Common), K(Rarity.Common), K(Rarity.Uncommon), K(Rarity.Legendary));
            bool four = !Recipes.CountAllowed(new List<OrganInstance> { K(Rarity.Common), K(Rarity.Common), K(Rarity.Common), K(Rarity.Uncommon) });
            run.Pass("Mix rules", wrong.Count == 0 && four, $"{checkedCount - wrong.Count}/{checkedCount} recipes right, 4 without a legendary refused {four}; {string.Join("; ", wrong)}");

            // Through the vat: the organs leave the stock, 3 s of bubbling, the product is on the tray and sells.
            var picks = Stock(("Kiter", Rarity.Common, ok), ("Kiter", Rarity.Uncommon, ok), ("Kiter", Rarity.Rare, burst));
            bool started = Vat.Instance.TryMix(picks.Take(2).ToList());
            bool taken = ShipStock.Count == 1 && Vat.Instance.Busy;
            bool second = Vat.Instance.TryMix(ShipStock.Items.ToList());
            yield return TestRun.Wait(Vat.MixSeconds + 0.3f);
            OrganInstance product = ShipStock.Items.Find(Recipes.IsProduct);
            bool made = product != null && product.Value == 88 && !Recipes.Mixable(product);
            var round = Organs.Decode(Organs.Encode(ShipStock.Items));
            bool travels = round.Count == ShipStock.Count && round.Any(o => Recipes.IsProduct(o) && o.Value == 88);
            int sold = ShipStock.TakeAll();
            bool kept = sold == 88 && ShipStock.Count == 1 && ShipStock.Items[0].Condition == burst;
            run.Pass("Mix vat", started && taken && !second && made && travels && kept,
                $"started {started}, organs taken and busy {taken}, a second mix refused {!second}, {product?.Def.DisplayName} worth {product?.Value} made {made}, encodes {travels}, sold {sold} and the burst organ stayed {kept}");
        }

        private static IEnumerator Discover()
        {
            HuntRecords.UseSlot(HuntRecords.TestSlot); // recipes are kept across runs: start from an empty book
            HuntRecords.Clear();
            Recipes.Reset();
            int events = 0;
            Action<Recipe> count = _ => events++;
            Recipes.OnDiscovered += count;
            bool before = !Recipes.Known(Recipe.RefinedOil);
            for (int i = 0; i < 2; i++)
            {
                var picks = Stock(("Kiter", Rarity.Uncommon, OrganCondition.Intact), ("Kiter", Rarity.Rare, OrganCondition.Intact));
                Vat.Instance.TryMix(picks);
                if (i == 0) yield return TestRun.Wait(Vat.MixSeconds + 0.3f);
                else Vat.Instance.FinishNow();
                yield return null;
            }
            Recipes.OnDiscovered -= count;
            bool known = Recipes.Known(Recipe.RefinedOil) && events == 1;
            LureSac hold = LureSac.Spawn(Vat.Instance.transform.position + Vat.Instance.transform.forward * 1.2f + Vector3.up * 0.6f, 1, true);
            yield return null;
            var save = GM.CaptureSave(false);
            bool saved = save.recipeMask == Recipes.Mask && save.lures.Length == 1 && save.lures[0].prime && save.lures[0].region == 1;
            run.Pass("Discover", before && known && saved,
                $"unknown first {before}, recorded once {known} ({events} event), saved: recipe mask {save.recipeMask}, lures aboard {save.lures.Length} {saved}");
            HuntRecords.UseSlot(null);
            Recipes.Reset();
        }

        private static IEnumerator Fuel()
        {
            typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, true);
            bool had = Buggy.Instance != null, issued = GM.BuggyIssued;
            GM.BuggyIssued = true;
            Buggy b = had ? Buggy.Instance : Buggy.SpawnAtShip();
            b.ApplyState(0.3f, 1f);
            Physics.SyncTransforms();
            var picks = Stock(("Kiter", Rarity.Common, OrganCondition.Burst), ("Kiter", Rarity.Common, OrganCondition.Nicked), ("Kiter", Rarity.Uncommon, OrganCondition.Burst));
            int cans = JerryCan.Cans.Count;
            Teleport(Vat.Instance.transform.position + Vat.Instance.transform.forward * 1.9f + Vector3.up * 0.05f, -Vat.Instance.transform.forward);
            bool started = Vat.Instance.TryMix(picks);
            yield return TestRun.Wait(Vat.MixSeconds + 0.6f);
            bool made = JerryCan.Cans.Count == cans + 1 && ShipStock.Count == 0;
            bool carried = false, poured = false;
            if (made)
            {
                JerryCan can = JerryCan.Cans[JerryCan.Cans.Count - 1];
                carried = PlayerCarry.Of(GM.Player).Begin(can);
                poured = carried && b.GetComponentInChildren<BuggyService>().Interact(GM.Player);
                yield return null;
            }
            bool fuel = Mathf.Abs(b.Fuel - 0.7f) < 0.01f;
            run.Pass("Fuel", started && made && carried && poured && fuel, $"3 ruined organs -> a fuel can {made}, carried {carried}, poured {poured}: tank 0.30 -> {b.Fuel:0.00}");
            if (!had) { Buggy.Despawn(); GM.BuggyIssued = issued; }
        }

        private static IEnumerator Panel()
        {
            Transform vat = Vat.Instance.transform;
            Teleport(vat.position + vat.forward * 1.8f + Vector3.up * 0.05f, -vat.forward);
            Stock(("Kiter", Rarity.Common, OrganCondition.Intact), ("Kiter", Rarity.Uncommon, OrganCondition.Intact), ("Chameleon", Rarity.Common, OrganCondition.Burst));
            yield return TestRun.Wait(0.3f);
            string inFront = string.Join(",", Physics.OverlapBox(vat.position + Vector3.up * 0.8f + vat.forward * 0.9f, new Vector3(0.25f, 0.4f, 0.25f), vat.rotation, ~(1 << 2), QueryTriggerInteraction.Ignore).Where(c => c.transform.root != GM.Player.transform.root || !c.transform.IsChildOf(GM.Player.transform)).Select(c => c.name));
            bool blocked = inFront.Length > 0;
            InteractionInfo info = Vat.Instance.Describe(GM.Player);
            bool opened = Vat.Instance.Interact(GM.Player);
            yield return TestRun.Wait(0.5f);
            bool showing = UiRoot.Instance.Current == UiRoot.Instance.Vat && UIState.AnyMenuOpen;
            UiRoot.Instance.Vat.TestPick(2);
            yield return TestRun.Wait(0.3f);
            string scan = UiRoot.TextScan();
            UIState.VatOpen = false;
            yield return TestRun.Wait(0.2f);
            bool closed = UiRoot.Instance.Current == null;
            run.Pass("Panel", info.Allowed && opened && showing && closed && scan.StartsWith("0 overflowing") && !blocked,
                $"at {Vat.Instance.transform.localPosition}: hold allowed {info.Allowed}, opened {opened}, showing {showing}, closed {closed}, space in front {!blocked} [{inFront}]; {scan}");
        }

        private static IEnumerator LureWindow()
        {
            Field();
            yield return null;
            EquipmentCommands.JumpToHour("12");
            LureSac.RateScale = 10f;
            LureSac.LastLine = "";
            LureSac lure = Lure(1);
            yield return TestRun.Wait(0.3f);
            bool carried = PlayerCarry.Of(GM.Player).Begin(lure);
            yield return Walk(3f);
            float noon = lure.Heat;
            string line = LureSac.LastLine;
            EquipmentCommands.JumpToHour("24.5");
            yield return Walk(3f);
            float late = lure.Heat;
            // The right hour, the wrong region.
            PlayerCarry.Of(GM.Player).Drop();
            LureSac.DestroyAll();
            yield return null;
            EquipmentCommands.JumpToHour("19");
            LureSac other = Lure(2);
            yield return TestRun.Wait(0.3f);
            bool carried2 = PlayerCarry.Of(GM.Player).Begin(other);
            yield return Walk(3f);
            float wrong = other.Heat;
            bool noGun = PlayerCarry.LocalActive;
            run.Pass("LureWindow", carried && carried2 && noon <= 0f && late <= 0f && wrong <= 0f && line.Contains("Not yet") && noGun,
                $"carried {carried}; heat at 12:00 {noon:0.000}, at 00:30 {late:0.000}, Bloomfen lure on The Flats at 19:00 {wrong:0.000}; said '{line}'; arms stay full {noGun}");
        }

        private static IEnumerator LureFill()
        {
            Field();
            yield return null;
            EquipmentCommands.JumpToHour("18.2");
            LureSac.LastSummoned = null;
            LureSac lure = Lure(1);
            yield return TestRun.Wait(0.3f);
            bool carried = PlayerCarry.Of(GM.Player).Begin(lure);
            LureSac.RateScale = 6f;
            // Standing still: a quarter of the walking rate.
            yield return TestRun.Wait(1f);
            float a = lure.Heat, t0 = Time.time;
            yield return TestRun.Wait(3f);
            float still = (lure.Heat - a) / (Time.time - t0) / LureSac.RateScale;
            yield return Walk(1f);
            lure.SetHeat(0f);
            float start = Time.time, heatAt5 = 0f;
            yield return Walk(30f, () =>
            {
                if (lure == null) return true;
                if (Time.time - start <= 5f) heatAt5 = lure.Heat;
                return false;
            });
            float took = (Time.time - start) * LureSac.RateScale;
            bool filled = lure == null;
            float stillShare = still * LureSac.FillSeconds;
            run.Pass("LureFill", carried && filled && took > 80f && took < 110f && Mathf.Abs(stillShare - 0.25f) < 0.05f,
                $"full after {took:0} s of walking (target 90; heat {heatAt5:0.00} after {5f * 6f:0} s); standing still fills at {stillShare:0.00} of that");
        }

        private static IEnumerator Drop()
        {
            Field();
            yield return null;
            EquipmentCommands.JumpToHour("19");
            LureSac lure = Lure(1);
            yield return TestRun.Wait(0.5f);
            lure.SetHeat(0.5f);
            float t0 = Time.time;
            yield return TestRun.Wait(5f);
            float rate = (0.5f - lure.Heat) / (Time.time - t0);
            run.Pass("Drop", Mathf.Abs(rate - 0.02f) < 0.004f, $"lying on the ground: 0.50 -> {lure.Heat:0.000}, {rate * 100f:0.0}% a second (2)");
        }

        private static IEnumerator Summon()
        {
            foreach (bool prime in new[] { false, true })
            {
                Cleanup();
                Field();
                yield return null;
                if (GM.IsBossDefeated(1)) { run.Add("FAIL  Summon: the boss is already dead in this run"); yield break; }
                EquipmentCommands.JumpToHour("19");
                LureSac.LastSummoned = null;
                LureSac lure = Lure(1, prime);
                yield return TestRun.Wait(0.3f);
                PlayerCarry.Of(GM.Player).Begin(lure);
                lure.SetHeat(0.995f);
                yield return Walk(12f, () => LureSac.LastSummoned != null);
                Creature boss = LureSac.LastSummoned;
                if (boss == null) { run.Add($"FAIL  Summon ({(prime ? "prime" : "plain")}): no boss (heat {(lure != null ? lure.Heat : 1f):0.00})"); continue; }
                Vector3 at = boss.transform.position;
                float d0 = Flat(at - GM.Player.transform.position);
                bool seen = LureSac.Seen(at);
                float scale = boss.SizeScale;
                bool active = GM.ActiveBoss == boss;
                yield return null;
                bool spent = lure == null && !PlayerCarry.LocalActive;
                float closest = d0, until = Time.time + 8f;
                while (Time.time < until && boss != null)
                {
                    closest = Mathf.Min(closest, Flat(boss.transform.position - GM.Player.transform.position));
                    yield return null;
                }
                bool size = prime ? scale >= 1.3f && scale <= 1.4f : Mathf.Approximately(scale, 1f);
                run.Pass($"Summon ({(prime ? "prime" : "plain")})", active && d0 >= 38f && d0 <= 62f && !seen && spent && closest < d0 - 15f && size,
                    $"{boss?.Data.displayName} x{scale:0.00} came up {d0:0} m away, seen {seen}, lure used up {spent}, within 8 s closed to {closest:0} m");
            }
        }

        private static IEnumerator Smell()
        {
            Field();
            yield return null;
            EquipmentCommands.JumpToHour("19");
            var profile = new Creatures.SenseProfile { SmellRange = 10f };
            var me = GM.Player.GetComponent<ICreatureTarget>();
            float plain = Creatures.Senses.SmellRange(profile, me);
            LureSac lure = Lure(1);
            yield return TestRun.Wait(0.3f);
            PlayerCarry.Of(GM.Player).Begin(lure);
            yield return null;
            float with = Creatures.Senses.SmellRange(profile, me);
            var before = new HashSet<Creature>(Creature.Alive);
            LureSac.RateScale = 0f; // no boss during the wait
            yield return TestRun.Wait(LureSac.HunterEvery + 2f);
            var came = Creature.Alive.Where(c => c != null && !before.Contains(c)).ToList();
            run.Pass("Smell", Mathf.Abs(with - plain * 3f) < 0.01f && came.Count(c => c.Data == Content.Scuttler) == 1,
                $"smell range {plain:0} -> {with:0} m carrying the lure; after 32 s new creatures: {string.Join(", ", came.Select(c => c.Data.displayName))}");
            foreach (Creature c in Creature.Alive.ToArray()) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
