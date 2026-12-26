using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.World;
using UnityEditor;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for the run save (N5). They use their own save file (run_save_test.json), never the player's.
    ///   exec HazardPay.EditorTools.PlaytestCommands.BeginAndLand           (a fresh play session)
    ///   exec HazardPay.EditorTools.SaveCommands.Run all                    (Launch RoundTrip Landed Corrupt Fail)
    ///   exec HazardPay.EditorTools.SaveCommands.Report
    /// "Fail" ends the run (game over), so it runs last. "Menu" needs a fresh session at the main menu (no BeginAndLand), once per part:
    ///   exec HazardPay.EditorTools.SaveCommands.Menu continue    (Continue restores the run)    then   SaveCommands.Report
    ///   exec HazardPay.EditorTools.SaveCommands.Menu solo        (list states, Solo asks before replacing)
    /// </summary>
    public static class SaveCommands
    {
        private const string TestSlot = "run_save_test.json";
        private static GameManager GM => GameManager.Instance;
        private static readonly TestRun run = new TestRun("Save");

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            if (GM.State == RunState.Briefing) return "error: land first (PlaytestCommands.BeginAndLand), or use SaveCommands.Menu";
            bool all = which == "all" || string.IsNullOrEmpty(which);
            var tests = new List<(string, Func<IEnumerator>)>();
            void Add(string name, Func<IEnumerator> body)
            {
                if (all || string.Equals(which, name, StringComparison.OrdinalIgnoreCase)) tests.Add((name, body));
            }
            Add("Launch", LaunchSaves);
            Add("RoundTrip", RoundTrip);
            Add("Landed", Landed);
            Add("Corrupt", Corrupt);
            Add("OldFile", OldFile);
            Add("Fail", Fail);
            run.Cleanup = Cleanup;
            UseTestSlot();
            HuntRecords.UseSlot(HuntRecords.TestSlot);
            HuntRecords.Clear();
            Recipes.Reset();
            return run.Start(tests);
        }

        /// <summary>The main menu: Continue shows only with a save, Solo asks before replacing it, Continue restores the run.</summary>
        public static string Menu(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            if (GM.State != RunState.Briefing) return "error: needs a fresh play session at the main menu";
            run.Cleanup = Cleanup;
            UseTestSlot();
            bool solo = string.Equals(which, "solo", StringComparison.OrdinalIgnoreCase);
            return run.Start(new List<(string, Func<IEnumerator>)> { (solo ? "MenuSolo" : "MenuContinue", solo ? MenuSolo : (Func<IEnumerator>)MenuContinue) });
        }

        public static string Report() => run.Report();

        /// <summary>For a screenshot: the main menu's Play list with a saved run (test slot). SaveCommands.Clean undoes it.</summary>
        public static string ShowMenu(string arg)
        {
            if (GM == null || !EditorApplication.isPlaying || GM.State != RunState.Briefing) return "error: needs a fresh play session at the main menu";
            UseTestSlot();
            if (arg != "none") RunSave.Write(MenuSave());
            HazardPay.UI.UiRoot.Instance.MainMenu.TestPlayList();
            return PlaytestCommands.ShowScreen("menu:play");
        }

        public static string Clean(string arg)
        {
            Cleanup();
            return "ok";
        }

        // ---------- helpers ----------

        private static void UseTestSlot()
        {
            RunSave.UseSlot(TestSlot);
            RunSave.Delete();
        }

        private static void Cleanup()
        {
            Creature.SilentDeaths = false;
            RunSave.Loading = false;
            RunSave.Delete();
            RunSave.UseSlot(null);
        }

        private static void PutAboard()
        {
            Bounds b = GM.Ship.Interior;
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            GM.Player.transform.position = new Vector3(b.center.x, b.min.y + 1.4f, b.center.z - 6f);
            cc.enabled = true;
            Physics.SyncTransforms();
        }

        /// <summary>Kills a real creature of this kind outside the hull and sets the body down in the hold at a grid spot.</summary>
        private static Carcass BodyInHold(CreatureData data, bool rare, int slot, int seed)
        {
            Creature c = null;
            for (int ring = 0; ring < 6 && c == null; ring++)
                for (int k = 0; k < 8 && c == null; k++)
                {
                    float a = k / 8f * Mathf.PI * 2f + ring * 0.4f;
                    c = GM.Spawner.SpawnAt(data, WorldBuilder.ShipCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (22f + ring * 6f), false, false, rare, CreatureVariant.Normal);
                }
            if (c == null) return null;
            c.TakeHit(new HitInfo { Damage = 99999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
            Carcass car = Carcass.All.LastOrDefault();
            if (car == null) return null;
            car.Seed = seed;
            Bounds b = GM.Ship.Interior;
            float x = b.center.x + ((slot % 4) - 1.5f) * 1.5f, z = b.center.z - 3f + (slot / 4) * 1.6f;
            float floor = Physics.Raycast(new Vector3(x, b.max.y - 0.3f, z), Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : b.min.y;
            Vector3 to = new Vector3(x, floor + 0.35f, z);
            Vector3 d = to - car.transform.position;
            foreach (Rigidbody rb in car.GetComponentsInChildren<Rigidbody>()) rb.position += d;
            car.transform.position = to;
            Physics.SyncTransforms();
            car.OnPutDown(GM.Player);
            car.ServerOnReleased(Net.LocalId);
            return car;
        }

        private static string Json(RunSaveData d) => JsonUtility.ToJson(d);

        /// <summary>Two captures compared field for field (the time stamp and the exact resting place of each body are left out).</summary>
        private static string Normal(RunSaveData d)
        {
            RunSaveData c = JsonUtility.FromJson<RunSaveData>(JsonUtility.ToJson(d));
            c.saved = "";
            foreach (SavedBody b in c.bodies) b.pos = Vector3.zero;
            foreach (SavedLoose l in c.loose) l.pos = Vector3.zero;
            // A flashlight recharges aboard the ship, so its battery is checked separately.
            foreach (SavedPlayer p in c.players)
                foreach (SavedStack s in p.inventory.hotbar.Concat(p.inventory.bag))
                    if (s.item == Content.Flashlight.displayName) { s.charge = 0f; s.value = 0; }
            return JsonUtility.ToJson(c);
        }

        private static string FirstDifference(string a, string b)
        {
            int n = Math.Min(a.Length, b.Length), i = 0;
            while (i < n && a[i] == b[i]) i++;
            int from = Math.Max(0, i - 40);
            return $"at {i}: A=...{a.Substring(from, Math.Min(90, a.Length - from))}  B=...{b.Substring(from, Math.Min(90, b.Length - from))}";
        }

        private static IEnumerator ToOrbit()
        {
            if (GM.State == RunState.Landed)
            {
                PutAboard();
                GM.LaunchNow();
                ShipCinematic.Skip();
                yield return TestRun.Wait(0.5f);
            }
        }

        // ---------- tests ----------

        /// <summary>A launch writes the save once the ship is in orbit: bodies kept in the hold, loose items, stock, gear, deeds, day.</summary>
        private static IEnumerator LaunchSaves()
        {
            if (GM.State != RunState.Landed) { run.Pass("Launch", false, "needs a landed run (PlaytestCommands.BeginAndLand)"); yield break; }
            PutAboard();
            yield return null;
            Carcass a = BodyInHold(Content.Scuttler, false, 0, 1111);
            Carcass b = BodyInHold(Content.Rustback, false, 1, 2222);
            Carcass c = BodyInHold(Content.Kiter, true, 2, 3333);
            if (a == null || b == null || c == null) { run.Pass("Launch", false, "could not make the test bodies"); yield break; }
            OrganInstance first = b.Organs.FirstOrDefault(o => !o.Def.IsFind);
            if (first != null) Organs.SetCondition(first, OrganCondition.Nicked); // an organ with a worn condition must come back worn
            WorldItem.Spawn(Content.Medkit, 2, 0, GM.Ship.Interior.center + new Vector3(1f, -1f, 2f));
            GM.AddEarnings(250);
            ShipStock.Add(new OrganInstance { Def = Organs.For("Scuttler")[0], Size = 1.1f, Value = 40, Condition = OrganCondition.Intact, Pos = 0.3f });
            Deeds.Earn(Deed.FirstKill);
            PlayerInventory inv = GM.Player.Inventory;
            inv.TryAddToBag(Content.BossLure, 1, 0, out _);
            inv.TryAddToBag(Content.PistolRounds, 20, 0, out _);
            yield return TestRun.Wait(0.2f);

            int day = GM.Day, credits = GM.Credits, earned = GM.EarnedThisCycle, stock = ShipStock.Count;
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.8f);

            bool orbit = GM.State == RunState.Orbit;
            bool there = RunSave.TryLoad(out RunSaveData d, out string error);
            if (!there) { run.Pass("Launch", false, "state " + GM.State + ", no readable save after the launch: " + error); yield break; }
            bool fields = d.version == RunSave.Version && !d.landed && d.day == day + 1 && GM.Day == day + 1 && d.credits == credits && d.credits == GM.Credits
                          && d.earnedThisCycle == earned && d.runSeed == GM.RunSeed && d.cycle == GM.Cycle && d.quota == GM.Quota;
            bool bodies = d.bodies.Length == 3 && d.bodies.Select(x => x.seed).OrderBy(x => x).SequenceEqual(new[] { 1111, 2222, 3333 })
                          && d.bodies.Any(x => x.species == "Kiter" && x.rare);
            bool organs = d.bodies.All(x => !string.IsNullOrEmpty(x.organs)) && Organs.Decode(d.bodies.First(x => x.seed == 2222).organs).Any(o => o.Condition == OrganCondition.Nicked);
            bool others = Organs.Decode(d.shipStock).Count == stock && d.loose.Length >= 1 && d.loose.Any(l => l.item == Content.Medkit.displayName && l.count == 2);
            bool gear = d.players.Length == 1 && d.players[0].key == RunSave.HostKey && d.players[0].inventory.bag.Any(s => s.item == Content.BossLure.displayName)
                        && d.deedMask == Deeds.Mask && Deeds.Has(Deed.FirstKill);
            bool tmpGone = !File.Exists(RunSave.FilePath + ".tmp");
            run.Pass("Launch", orbit && fields && bodies && organs && others && gear && tmpGone,
                $"after the launch the save holds day {d.day} (landed {d.landed}), {d.credits} credits, {d.bodies.Length} bodies (seeds, gilded Kiter, worn organ {organs}), stock {Organs.Decode(d.shipStock).Count}, {d.loose.Length} loose item(s), the bag and deeds; no temp file left ({tmpGone}); state {GM.State}; fields {fields} bodies {bodies} others {others} gear {gear}");
        }

        /// <summary>Save, scramble everything, load: every field comes back equal.</summary>
        private static IEnumerator RoundTrip()
        {
            yield return ToOrbit();
            if (GM.State != RunState.Orbit) { run.Pass("RoundTrip", false, "needs an orbit state, got " + GM.State); yield break; }

            // Make every part of the run state distinctive.
            GM.RegionsUnlocked = 0b00101;
            GM.BuggyIssued = true;
            Vehicles.BuggyFleet.Fuel = 0.37f;
            Vehicles.BuggyFleet.Health = 0.62f;
            Vehicles.BuggyFleet.Lost = false;
            Vehicles.BuggyFleet.IssueAnnouncement = true;
            Vehicles.Sled.MirrorOwned(true);
            GM.HasArmor = GM.HasFloodlights = true;
            GM.SetBossWounds(1, 0.4f, 0);
            GM.SetBossWounds(2, 0.7f, 5);
            GM.StalkerStage = 2;
            Deeds.Earn(Deed.FirstQuota);
            Deeds.Earn(Deed.FirstCleanCut);
            Benefits.Owned = (1 << 0) | (1 << 2);
            Benefits.LoyaltyUsed = true;
            Conditions.Mirror(DayCondition.DustStorm, DayCondition.Clear);
            GM.AddEarnings(333);
            ShipStock.Add(new OrganInstance { Def = Organs.For("Rustback")[0], Size = 0.9f, Value = 55, Condition = OrganCondition.Intact, Pos = 0.6f });
            ShipStock.Add(new OrganInstance { Def = Organs.For("Rustback")[1], Size = 1.2f, Value = 31, Condition = OrganCondition.Nicked, Pos = 0.1f });
            PlayerInventory inv = GM.Player.Inventory;
            inv.UpgradeBag(1);
            inv.TryAddWeapon(Content.Crossbow);
            inv.TryAddHotbarItem(Content.Medkit, 2);
            inv.TryAddHotbarItem(Content.Flashlight, 1);
            InventoryEntry light = inv.FindTool(ItemKind.Light);
            if (light != null) { light.Charge = 0.55f; light.Value = 55; }
            inv.TryAddToBag(Content.BatteryPack, 1, 24, out _);
            inv.TryAddToBag(Content.RustbackShell, 1, 70, out _);
            inv.TryAddToBag(Content.Carapace, 2, 20, out _);
            InventoryEntry battery = inv.BagItems.FirstOrDefault(e => e.Item == Content.BatteryPack);
            if (battery != null) inv.Move(battery, battery.GridX, battery.GridY, !battery.Rotated);
            inv.Select(2);
            yield return TestRun.Wait(0.3f);

            RunSaveData a = GM.CaptureSave(false);
            RunSave.Write(a);
            bool read = RunSave.TryLoad(out RunSaveData loaded, out string error);
            if (!read) { run.Pass("RoundTrip", false, "the file did not read back: " + error); yield break; }
            bool fileSame = Normal(a) == Normal(loaded);

            // Reset everything the save covers.
            Carcass.DestroyAll();
            foreach (WorldItem w in WorldItem.All.ToArray()) if (w != null && GM.Ship.Contains(w.transform.position)) UnityEngine.Object.Destroy(w.gameObject);
            ShipStock.Clear();
            Deeds.Reset();
            Benefits.Reset();
            GM.RegionsUnlocked = 1;
            Vehicles.BuggyFleet.ResetRun(GM);
            Vehicles.Sled.ResetRun();
            GM.HasArmor = GM.HasFloodlights = false;
            GM.SetBossWounds(1, 1f, 0);
            GM.SetBossWounds(2, 1f, 0);
            GM.StalkerStage = 0;
            Conditions.Reset();
            GM.TrySpend(GM.Credits);
            inv.Import(null);
            yield return TestRun.Wait(0.2f);
            bool scrambled = GM.Credits == 0 && ShipStock.Count == 0 && Deeds.Mask == 0 && Carcass.Aboard().Count == 0 && !GM.HasArmor && inv.BagItems.Count == 0;

            GM.ApplySave(loaded);
            yield return TestRun.Wait(1.8f); // the bodies settle on the floor
            RunSaveData b = GM.CaptureSave(false);
            string na = Normal(a), nb = Normal(b);
            bool same = na == nb;

            // Bodies: same order, near where they were.
            float worst = 0f;
            for (int i = 0; i < Math.Min(a.bodies.Length, b.bodies.Length); i++)
            {
                Vector3 d = a.bodies[i].pos - b.bodies[i].pos;
                worst = Math.Max(worst, new Vector2(d.x, d.z).magnitude);
            }
            for (int i = 0; i < Math.Min(a.loose.Length, b.loose.Length); i++) worst = Math.Max(worst, (a.loose[i].pos - b.loose[i].pos).magnitude);
            bool near = a.bodies.Length == b.bodies.Length && a.bodies.Length >= 3 && a.loose.Length >= 1 && worst < 1.6f;
            bool state = GM.State == RunState.Orbit && GM.Credits == a.credits && Deeds.Mask == a.deedMask && ShipStock.Count == Organs.Decode(a.shipStock).Count
                         && Carcass.Aboard().Count == a.bodies.Length && inv.BagTierIndex == 1;
            bool noKill = GM.Kills == a.kills && GM.XpThisRun == a.xpThisRun; // rebuilding the bodies counted no kills or XP
            SavedStack savedLight = a.players[0].inventory.hotbar.FirstOrDefault(s => s.item == Content.Flashlight.displayName);
            SavedStack backLight = b.players[0].inventory.hotbar.FirstOrDefault(s => s.item == Content.Flashlight.displayName);
            bool chargeOk = savedLight != null && backLight != null && savedLight.charge > 0.4f && backLight.charge >= savedLight.charge - 0.01f && backLight.charge < savedLight.charge + 0.3f;
            run.Pass("RoundTrip", scrambled && fileSame && same && near && state && noKill && chargeOk,
                $"file round trip equal {fileSame}; reset really cleared things {scrambled}; after loading every field equal {same}{(same ? "" : " (" + FirstDifference(na, nb) + ")")}; {b.bodies.Length} bodies back, worst offset {worst:0.00} m; live state {state}; rebuilding bodies counted no kill/XP {noKill}; flashlight charge {savedLight?.charge:0.00} -> {backLight?.charge:0.00} (it recharges aboard) {chargeOk}; {Json(a).Length} bytes");
        }

        /// <summary>Landing marks the save: quitting on the ground resumes in orbit with that day spent and nothing from it kept.</summary>
        private static IEnumerator Landed()
        {
            yield return ToOrbit();
            if (GM.State != RunState.Orbit) { run.Pass("Landed", false, "needs an orbit state, got " + GM.State); yield break; }
            Deeds.Earn(Deed.FirstQuota);
            GM.AddEarnings(40); // what you do in orbit before landing (buying, selling, cutting) is part of the landing save
            int day = GM.Day, cycle = GM.Cycle, credits = GM.Credits, paid = GM.EarnedThisCycle, survived = GM.DaysSurvived, stock = ShipStock.Count, bodiesAboard = Carcass.Aboard().Count;
            long deedMask = Deeds.Mask;

            PutAboard();
            GM.Land();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.8f);
            bool landedNow = GM.State == RunState.Landed;
            bool read = RunSave.TryLoad(out RunSaveData d, out string error);
            if (!read) { run.Pass("Landed", false, "no save after landing: " + error); yield break; }
            bool marked = d.landed && d.day == day && d.credits == credits && d.earnedThisCycle == paid && Organs.Decode(d.shipStock).Count == stock && d.bodies.Length == bodiesAboard;

            // A "bad day" on the ground: money, stock, a deed. None of it may survive quitting.
            GM.AddEarnings(900);
            ShipStock.Add(new OrganInstance { Def = Organs.For("Scuttler")[0], Size = 1f, Value = 15, Condition = OrganCondition.Intact, Pos = 0.5f });
            Deeds.Earn(Deed.FirstLegendaryOrgan);
            bool gainedToday = GM.Credits == credits + 900 && Deeds.Has(Deed.FirstLegendaryOrgan);

            string refused = null;
            GM.ContinueRun(out refused); // a run is on: the menu's Continue must not fire mid-run
            bool guarded = !string.IsNullOrEmpty(refused);

            GM.ApplySave(d); // "quit and Continue"
            yield return TestRun.Wait(0.8f);
            int nextDay = day + 1, nextCycle = cycle;
            if (nextDay > GM.DaysPerCycle) { nextDay = 1; nextCycle++; }
            bool resumed = GM.State == RunState.Orbit && GM.Day == nextDay && GM.Cycle == nextCycle && GM.DaysSurvived == survived + 1;
            bool spent = GM.Credits == credits && GM.EarnedThisCycle == paid && ShipStock.Count == stock && !Deeds.Has(Deed.FirstLegendaryOrgan) && Deeds.Mask == deedMask
                         && Carcass.Aboard().Count == bodiesAboard;
            string line1 = $"landing marked the save {marked}; the day's gains were there {gainedToday}; after quitting and continuing: orbit, day {GM.Day} (was {day}) {resumed}, credits/quota/stock/deeds/bodies as at landing {spent}; Continue refused mid-run {guarded}";

            // The last day of a cycle: the spent day ends the cycle.
            RunSaveData last = GM.CaptureSave(true);
            last.day = GM.DaysPerCycle;
            last.credits = 0;
            RunSave.Write(last);
            GM.ApplySave(last);
            yield return TestRun.Wait(0.2f);
            bool failed = GM.State == RunState.GameOver && !RunSave.Exists && !File.Exists(RunSave.FilePath);

            RunSaveData paidUp = GM.CaptureSave(true);
            paidUp.day = GM.DaysPerCycle;
            paidUp.credits = paidUp.quota + 30;
            GM.ApplySave(paidUp);
            yield return TestRun.Wait(0.2f);
            bool newCycle = GM.State == RunState.Orbit && GM.Cycle == paidUp.cycle + 1 && GM.Day == 1 && GM.Credits == 30 && GM.EarnedThisCycle == 0 && GM.Quota > paidUp.quota;

            GM.ApplySave(d); // leave the run usable
            yield return TestRun.Wait(0.3f);
            run.Pass("Landed", landedNow && marked && gainedToday && guarded && resumed && spent && failed && newCycle,
                $"{line1}; a landed save on the last day with the quota unpaid is game over and deletes the save {failed}; paid up it starts the next cycle with a bigger quota {newCycle}");
        }

        /// <summary>Damaged, empty, wrong-version and half-written saves are refused with a message; unknown content is skipped.</summary>
        private static IEnumerator Corrupt()
        {
            yield return ToOrbit();
            if (GM.State != RunState.Orbit) { run.Pass("Corrupt", false, "needs an orbit state, got " + GM.State); yield break; }
            RunSaveData good = GM.CaptureSave(false);
            string goodText = JsonUtility.ToJson(good);
            var bad = new List<(string name, string text)>
            {
                ("empty", ""), ("blank", "   \n  "), ("text", "this is not a save"), ("array", "[1,2,3]"), ("null", "null"),
                ("braces", "{}"), ("truncated", goodText.Substring(0, goodText.Length / 2)), ("no version", goodText.Replace("\"version\":1,", "")),
                ("newer", goodText.Replace("\"version\":1,", "\"version\":999,")), ("version 0", goodText.Replace("\"version\":1,", "\"version\":0,")),
                ("bad cycle", goodText.Replace("\"cycle\":1,", "\"cycle\":0,").Replace("\"cycle\":2,", "\"cycle\":0,").Replace("\"cycle\":3,", "\"cycle\":0,")),
                ("binary", new string(Enumerable.Range(0, 64).Select(i => (char)(i * 7 % 255)).ToArray()))
            };
            var problems = new List<string>();
            var messages = new HashSet<string>();
            foreach ((string name, string text) in bad)
            {
                bool ok;
                string err;
                try { ok = RunSave.TryParse(text, out _, out err); }
                catch (Exception e) { problems.Add($"{name}: threw {e.GetType().Name}"); continue; }
                if (ok) problems.Add($"{name}: accepted");
                else if (string.IsNullOrEmpty(err)) problems.Add($"{name}: no message");
                else messages.Add(err);
            }
            bool goodOk = RunSave.TryParse(goodText, out _, out _);
            if (!goodOk) problems.Add("the good save was refused");

            // On disk: a rejected file shows as Rejected with its reason, and is never loaded.
            File.WriteAllText(RunSave.FilePath, goodText.Substring(0, goodText.Length / 3));
            RunSave.Refresh();
            bool rejected = RunSave.State == RunSave.Status.Rejected && !string.IsNullOrEmpty(RunSave.Problem) && !RunSave.Exists;
            bool load = RunSave.TryLoad(out _, out string loadError);
            if (!rejected || load || string.IsNullOrEmpty(loadError)) problems.Add($"half-written file: rejected {rejected}, loaded {load}");
            File.WriteAllText(RunSave.FilePath, goodText);
            RunSave.Refresh();
            bool valid = RunSave.State == RunSave.Status.Valid && RunSave.Summary.StartsWith("Cycle");
            if (!valid) problems.Add("good file not seen as valid: " + RunSave.State + " " + RunSave.Summary);

            // Content this build doesn't know (an item, a species, a deed bit) is skipped, never a crash.
            RunSaveData odd = JsonUtility.FromJson<RunSaveData>(goodText);
            odd.bodies = odd.bodies.Concat(new[] { new SavedBody { species = "Zorp", seed = 5 } }).ToArray();
            odd.loose = odd.loose.Concat(new[] { new SavedLoose { item = "Nonexistent Thing", count = 3 } }).ToArray();
            odd.deedOrder = odd.deedOrder.Concat(new[] { 77, -3 }).ToArray();
            var junk = new SavedStack { item = "Nonexistent Thing", count = 2, gx = 99, gy = 99 };
            odd.players[0].inventory.bag = odd.players[0].inventory.bag.Concat(new[] { junk }).ToArray();
            int bodiesBefore = good.bodies.Length;
            bool noThrow = true;
            try { GM.ApplySave(odd); }
            catch (Exception e) { noThrow = false; problems.Add("unknown content threw " + e.GetType().Name + ": " + e.Message); }
            yield return TestRun.Wait(1f);
            bool skipped = noThrow && Carcass.Aboard().Count == bodiesBefore && GM.Player.Inventory.HasWeapon(Content.Knife) && GM.State == RunState.Orbit;
            if (!skipped) problems.Add($"unknown content: bodies {Carcass.Aboard().Count} of {bodiesBefore}, state {GM.State}");
            GM.ApplySave(good); // leave the run as it was
            yield return TestRun.Wait(0.3f);

            run.Pass("Corrupt", problems.Count == 0,
                problems.Count == 0 ? $"{bad.Count} unusable saves (empty, text, truncated, no/newer/zero version, bad numbers, binary) all refused with a message ({messages.Count} different), none threw; a half-written file shows as Rejected and never loads; unknown items, species and deed bits are skipped; good save accepted"
                                    : string.Join("; ", problems));
        }

        /// <summary>A file written before the licence, per-region bosses and records existed still loads, with those fields defaulted.</summary>
        private static IEnumerator OldFile()
        {
            yield return ToOrbit();
            if (GM.State != RunState.Orbit) { run.Pass("OldFile", false, "needs an orbit state, got " + GM.State); yield break; }
            RunSaveData keep = GM.CaptureSave(false);
            string old = "{\"version\":1,\"saved\":\"2026-12-22T10:00:00Z\",\"cycle\":2,\"day\":1,\"runSeed\":99,\"credits\":250,\"quota\":1235," +
                         "\"regionsUnlocked\":1,\"bossDefeated\":true,\"bossHealth\":0.4,\"bossSacs\":0," +
                         "\"deedMask\":" + (1 << (int)Deed.RegionBoss1) + ",\"deedOrder\":[" + (int)Deed.RegionBoss1 + "]," +
                         "\"players\":[{\"key\":\"host\",\"inventory\":{}}]}";
            File.WriteAllText(RunSave.FilePath, old);
            bool loaded = RunSave.TryLoad(out RunSaveData d, out string error);
            if (!loaded) { run.Pass("OldFile", false, "refused: " + error); yield break; }
            GM.ApplySave(d);
            yield return TestRun.Wait(0.5f);
            bool state = GM.State == RunState.Orbit && GM.Cycle == 2 && GM.Credits == 250;
            bool licence = GM.IsBossDefeated(1) && !GM.IsBossDefeated(2) && Regions.IsUnlocked(2) && GM.BossDefeated;
            bool wounds = Mathf.Approximately(GM.BossHealth(1), 0.4f) && Mathf.Approximately(GM.BossHealth(2), 1f) && GM.BossSacs(2) == 0;
            GM.ApplySave(keep);
            yield return TestRun.Wait(0.3f);
            run.Pass("OldFile", state && licence && wounds,
                $"an old file loads {state}; its Region 1 licence opens Region 2 and it keeps the planet coordinates {licence}; its one set of wounds goes to Region 1 {wounds}");
        }

        /// <summary>The real flow: miss the quota on the last day and the save is deleted.</summary>
        private static IEnumerator Fail()
        {
            yield return ToOrbit();
            if (GM.State != RunState.Orbit) { run.Pass("Fail", false, "needs an orbit state, got " + GM.State); yield break; }
            RunSaveData d = GM.CaptureSave(false);
            d.day = GM.DaysPerCycle;
            d.credits = Mathf.Max(0, d.quota - 1);
            GM.ApplySave(d);
            GM.SaveRun(false);
            bool wrote = RunSave.Exists && RunSave.TryLoad(out RunSaveData back, out _) && back.day == GM.DaysPerCycle;

            PutAboard();
            GM.Land();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.5f);
            bool landedSave = RunSave.TryLoad(out RunSaveData ld, out _) && ld.landed;
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.8f);
            bool over = GM.State == RunState.GameOver;
            bool deleted = !RunSave.Exists && !File.Exists(RunSave.FilePath);
            run.Pass("Fail", wrote && landedSave && over && deleted,
                $"last day, quota unpaid: save written {wrote}, landing marked it {landedSave}, the launch ended the run ({GM.State}) {over} and deleted the save {deleted}");
        }

        /// <summary>Main menu, fresh session: Continue only with a save, Solo asks first, Continue restores the run.</summary>
        private static RunSaveData MenuSave() => new RunSaveData
        {
            version = RunSave.Version, saved = DateTime.UtcNow.ToString("o"), cycle = 2, day = 2, runSeed = 424242, credits = 321, quota = 1105, earnedThisCycle = 410,
            daysSurvived = 4, regionsUnlocked = 3, deedMask = (1 << (int)Deed.FirstKill) | (1 << (int)Deed.FirstQuota), deedOrder = new[] { (int)Deed.FirstKill, (int)Deed.FirstQuota },
            buggyIssued = true, buggyFuel = 0.5f, buggyHealth = 0.75f, sledOwned = true, hasArmor = true, stalkerStage = 1,
            bodies = new[] { new SavedBody { species = "Scuttler", seed = 7777, size = 1f, mass = 35f, value = 12, zoneHits = new int[3], organs = "", pos = GM.Ship.transform.InverseTransformPoint(GM.Ship.Interior.center + Vector3.down * 0.8f) } },
            players = new[] { new SavedPlayer { inventory = new SavedInventory { bagTier = 1, hotbar = new[] { new SavedStack { weapon = Content.Knife.displayName, ammo = 0 } }, bag = new[] { new SavedStack { item = Content.BossLure.displayName, count = 1, gx = 1, gy = 1 } } } } }
        };

        /// <summary>Fresh session: no save, an unusable save, then a good one; Solo asks before it would replace it, and a second press does.</summary>
        private static IEnumerator MenuSolo()
        {
            var menu = HazardPay.UI.UiRoot.Instance.MainMenu;
            var problems = new List<string>();

            string none = menu.TestPlayList();
            if (none != "Solo|Host|Join") problems.Add("without a save the list was " + none);

            File.WriteAllText(RunSave.FilePath, "{\"version\":0}"); // a save this build can't read: a greyed-out Continue that says why
            string rejected = menu.TestPlayList();
            string reason = menu.TestPlayDesc(0);
            if (!rejected.StartsWith("Continue!|Solo") || string.IsNullOrEmpty(reason)) problems.Add("unusable save: " + rejected);

            RunSave.Write(MenuSave());
            string withSave = menu.TestPlayList();
            string desc = menu.TestPlayDesc(0);
            if (withSave != "Continue|Solo|Host|Join") problems.Add("with a save the list was " + withSave);
            if (!desc.Contains("Cycle 2, day 2 of 3") || desc.Contains("321") || desc.Contains("1105")) problems.Add("Continue text: " + desc);

            string first = menu.TestPressSolo();
            bool asked = first.Contains("replace saved run") && GM.State == RunState.Briefing && RunSave.Exists;
            if (!asked) problems.Add($"Solo should ask first: {first}, state {GM.State}");
            menu.TestPressSolo(); // the second press starts the new run
            yield return TestRun.Wait(0.5f);
            bool replaced = GM.State == RunState.Orbit && RunSave.TryLoad(out RunSaveData now, out _) && now.cycle == 1 && now.day == 1 && !now.landed && now.runSeed == GM.RunSeed && now.runSeed != 424242;
            if (!replaced) problems.Add("the new run did not replace the save, state " + GM.State);

            run.Pass("MenuSolo", problems.Count == 0,
                problems.Count == 0 ? $"no save: {none}; unusable save: {rejected} (\"{reason}\"); saved run: {withSave} (\"{desc}\", no credits or quota shown); Solo asked first, the second press began a new run and replaced the save with day 1"
                                    : string.Join("; ", problems));
        }

        /// <summary>Fresh session: Continue restores the saved run from the main menu.</summary>
        private static IEnumerator MenuContinue()
        {
            var menu = HazardPay.UI.UiRoot.Instance.MainMenu;
            var problems = new List<string>();
            RunSave.Write(MenuSave());
            menu.TestPlayList();
            menu.TestPressContinue();
            yield return TestRun.Wait(1.2f);
            bool restored = GM.State == RunState.Orbit && GM.Cycle == 2 && GM.Day == 2 && GM.Credits == 321 && GM.Quota == 1105 && GM.EarnedThisCycle == 410
                            && GM.RegionsUnlocked == 3 && Deeds.Has(Deed.FirstQuota) && GM.HasArmor && GM.StalkerStage == 1 && Vehicles.Sled.Owned
                            && GM.BuggyIssued && Carcass.Aboard().Count == 1 && GM.Player.Inventory.BagTierIndex == 1 && GM.Player.Inventory.HasWeapon(Content.Knife)
                            && GM.Player.Inventory.CountItem(Content.BossLure) == 1 && Mathf.Abs(Vehicles.BuggyFleet.Fuel - 0.5f) < 0.001f && GM.Kills == 0;
            if (!restored) problems.Add($"Continue: state {GM.State} cycle {GM.Cycle} day {GM.Day} credits {GM.Credits} quota {GM.Quota} earned {GM.EarnedThisCycle} regions {GM.RegionsUnlocked} bodies {Carcass.Aboard().Count} bag tier {GM.Player.Inventory.BagTierIndex}");

            run.Pass("MenuContinue", problems.Count == 0,
                problems.Count == 0 ? "Continue from the main menu restored cycle 2 day 2, credits, quota, regions, deeds, buggy fuel, sled, armour, Stalker stage, bag size and contents, and rebuilt one body in the hold, with no kill counted"
                                    : string.Join("; ", problems));
        }
    }
}
