using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEditor;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for N1 (the Crossbow). Play mode:
    ///   exec HazardPay.EditorTools.CrossbowCommands.Run all     (Unlock Buy Shot Kill Quiet Bolts Burst)
    ///   exec HazardPay.EditorTools.CrossbowCommands.Report
    /// </summary>
    public static class CrossbowCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly TestRun run = new TestRun("Crossbow");

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            bool all = which == "all" || string.IsNullOrEmpty(which);
            var tests = new List<(string, Func<IEnumerator>)>();
            void Add(string name, Func<IEnumerator> body)
            {
                if (all || string.Equals(which, name, StringComparison.OrdinalIgnoreCase)) tests.Add((name, body));
            }
            Add("Unlock", Unlock);
            Add("Buy", Buy);
            Add("Shot", Shot);
            Add("Kill", Kill);
            Add("Quiet", Quiet);
            Add("Bolts", Bolts);
            Add("Burst", Burst);
            run.Cleanup = Cleanup;
            return run.Start(tests);
        }

        public static string Report() => run.Report();

        /// <summary>Puts the crossbow (and bolts) in the player's hands for a gameshot.</summary>
        public static string Hold()
        {
            PlayerInventory inv = GM.Player.Inventory;
            if (!inv.HasWeapon(Content.Crossbow)) { inv.TryAddWeapon(Content.Crossbow); inv.TryAddToBag(Content.Bolts, 5, 0, out _); }
            SelectWeapon(inv, Content.Crossbow);
            return "crossbow selected";
        }

        /// <summary>Debug: what a ray from each side hits on a fresh Scuttler's weak point.</summary>
        public static string Probe()
        {
            Vector3 p = new Vector3(0f, 0f, -60f);
            Creature c = GM.Spawner.SpawnAt(Content.Scuttler, p, false, false, false, CreatureVariant.Normal);
            c.enabled = false;
            var sb = new System.Text.StringBuilder();
            foreach (WeakPoint wp in c.GetComponentsInChildren<WeakPoint>(true)) { wp.SetExposed(true, true); Physics.SyncTransforms(); var col = wp.GetComponent<Collider>(); sb.AppendLine($"wp {wp.name} at {wp.transform.position - c.transform.position} col {col?.GetType().Name} on {col?.enabled} bounds {col?.bounds.size}"); }
            Vector3 centre = c.GetComponentInChildren<WeakPoint>(true).GetComponent<Collider>().bounds.center;
            foreach (Vector3 d in new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up })
            {
                Vector3 from = centre + d * 3f;
                if (Physics.Raycast(from, -d, out RaycastHit h, 6f)) sb.AppendLine($"from {d}: hit {h.collider.name} ({h.collider.GetType().Name}) at {h.distance:0.00}");
            }
            UnityEngine.Object.Destroy(c.gameObject);
            return sb.ToString();
        }

        private static void Cleanup()
        {
            CrossbowBolt.ManualStepping = false;
            Wind.ClearOverride();
            foreach (CrossbowBolt b in UnityEngine.Object.FindObjectsByType<CrossbowBolt>(FindObjectsInactive.Include)) UnityEngine.Object.Destroy(b.gameObject);
            if (GM != null)
            {
                if (GM.Spawner != null) GM.Spawner.enabled = true;
                if (GM.Director != null) GM.Director.enabled = true;
                typeof(GameManager).GetProperty("GodMode")?.SetValue(GM, false);
            }
        }

        private static string V(Vector3 p) => string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", p.x, p.y, p.z);

        private static void Strip(PlayerInventory inv)
        {
            inv.LoseCarriedItems(); // knife only, empty bag
        }

        private static void SelectWeapon(PlayerInventory inv, WeaponData w)
        {
            for (int i = 0; i < inv.Hotbar.Count; i++)
                if (inv.Hotbar[i] != null && inv.Hotbar[i].Weapon == w) { inv.Select(i); return; }
        }

        // ---------- tests ----------

        private static IEnumerator Unlock()
        {
            int had = Deeds.Mask;
            Deeds.SetForTest(0);
            bool hidden = !Shop.IsOpen(ShopKind.Crossbow, GM) && !Shop.IsOpen(ShopKind.Bolts, GM) && !Shop.RackOrder.Contains(ShopKind.Crossbow);
            Deeds.SetForTest(1 << (int)Deed.FirstKill);
            bool shown = Shop.IsOpen(ShopKind.Crossbow, GM) && Shop.IsOpen(ShopKind.Bolts, GM) && Shop.RackOrder.Contains(ShopKind.Crossbow);
            Deeds.SetForTest(had);
            run.Pass("Unlock", hidden && shown, $"hidden before the first kill {hidden}, listed after {shown}");
            yield break;
        }

        private static IEnumerator Buy()
        {
            PlayerInventory inv = GM.Player.Inventory;
            Strip(inv);
            int had = Deeds.Mask;
            Deeds.SetForTest(had | 1 << (int)Deed.FirstKill);
            GM.AddEarnings(500);
            int before = GM.Credits;
            bool ok = Shop.TryBuy(ShopKind.Crossbow, GM, inv, out string msg);
            InventoryEntry cb = inv.Hotbar.FirstOrDefault(e => e != null && e.Weapon == Content.Crossbow);
            int spare = inv.CountItem(Content.Bolts);
            bool pack = Shop.TryBuy(ShopKind.Bolts, GM, inv, out _);
            int after = inv.CountItem(Content.Bolts);
            Deeds.SetForTest(had);
            Strip(inv);
            bool good = ok && cb != null && cb.LoadedAmmo == 1 && spare + 1 == Content.CrossbowBolts && pack && after == spare + Content.BoltsPerPack
                        && before - GM.Credits == Content.CrossbowPrice + Content.BoltsPrice;
            run.Pass("Buy", good, $"crossbow bought {ok}, loaded {cb?.LoadedAmmo}, bag bolts {spare} (+1 loaded = {Content.CrossbowBolts}), pack of {Content.BoltsPerPack} -> {after}, spent {before - GM.Credits}");
            yield break;
        }

        /// <summary>A bolt shot level from the sky at 70 m/s: where is it after 40 m?</summary>
        private static IEnumerator Shot()
        {
            CrossbowBolt.ManualStepping = true;
            Vector3 start = new Vector3(0f, 400f, 0f);
            CrossbowBolt bolt = CrossbowBolt.Launch(Content.Crossbow, start, Vector3.forward * Content.Crossbow.projectileSpeed, GM.Player);
            float dropAt40 = float.NaN;
            for (int i = 0; i < 2000 && bolt != null; i++)
            {
                bolt.Step(1f / 200f);
                float flat = bolt.transform.position.z - start.z;
                if (flat >= 40f) { dropAt40 = start.y - bolt.transform.position.y; break; }
            }
            bool ok = dropAt40 > 1.2f && dropAt40 < 2.0f;
            if (bolt != null) UnityEngine.Object.Destroy(bolt.gameObject);
            run.Pass("Shot", ok, $"drop at 40 m = {dropAt40:0.00} m (expected 1.2 to 2.0; v {Content.Crossbow.projectileSpeed} m/s, g 9.8)");
            CrossbowBolt.ManualStepping = false;
            yield break;
        }

        private static Vector3 AimPoint(Creature c, bool weak)
        {
            Physics.SyncTransforms();
            if (weak)
            {
                foreach (WeakPoint wp in c.GetComponentsInChildren<WeakPoint>(true))
                {
                    if (wp.Bladder) continue;
                    wp.SetExposed(true, true);
                    Physics.SyncTransforms();
                    Collider col = wp.GetComponent<Collider>();
                    if (col != null && col.enabled) return col.bounds.center;
                }
            }
            var box = c.GetComponent<BoxCollider>();
            return box != null ? box.bounds.center : c.transform.position + Vector3.up * 0.6f;
        }

        /// <summary>The horizontal direction from the creature's middle out to a point on its surface (where a weak point can be seen from).</summary>
        private static Vector3 Approach(Creature c, Vector3 target)
        {
            Vector3 d = target - c.transform.position;
            d.y = 0f;
            return d.sqrMagnitude < 0.01f ? Vector3.back : d.normalized;
        }

        /// <summary>Fires one bolt at a point from 6 m away (level, with its tiny drop allowed for) and runs it to the end.</summary>
        private static void ShootAt(Vector3 target, Vector3 from6m)
        {
            Vector3 dir = (target - from6m).normalized;
            from6m.y += 0.04f;
            CrossbowBolt bolt = CrossbowBolt.Launch(Content.Crossbow, from6m, dir * Content.Crossbow.projectileSpeed, GM.Player);
            for (int i = 0; i < 400 && bolt != null && bolt.Step(1f / 200f); i++) { }
        }

        private static IEnumerator Kill()
        {
            yield return BrainCommands.Setup();
            CrossbowBolt.ManualStepping = true;
            Vector3 p = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(p, 40f);

            // A small creature: one head (weak point) hit.
            Creature a = GM.Spawner.SpawnAt(Content.Scuttler, p, false, false, false, CreatureVariant.Normal);
            a.enabled = false;
            Vector3 tgt = AimPoint(a, true);
            Vector3 from = tgt + Approach(a, tgt) * 6f;
            float hpBefore = a.Health;
            ShootAt(tgt, from);
            bool headKill = a.IsDead;
            string headNote = $"scuttler {hpBefore:0} hp -> {(headKill ? "dead" : a.Health.ToString("0"))} ({CrossbowBolt.LastOutcome})";
            if (a != null) UnityEngine.Object.Destroy(a.gameObject);

            // A Kiter-sized one: two body hits (one is not enough).
            Creature k = GM.Spawner.SpawnAt(Content.Kiter, p + Vector3.right * 12f, false, false, false, CreatureVariant.Normal);
            k.enabled = false;
            Vector3 body = AimPoint(k, false);
            body.y = k.transform.position.y + 1.0f;
            Vector3 f2 = body + Vector3.back * 6f;
            ShootAt(body, f2);
            bool aliveAfterOne = !k.IsDead;
            float hpOne = k.Health;
            ShootAt(body, f2);
            bool deadAfterTwo = k.IsDead;
            run.Pass("Kill", headKill && aliveAfterOne && deadAfterTwo,
                $"{headNote}; kiter 60 hp: one body bolt -> {hpOne:0} hp alive {aliveAfterOne}, two -> dead {deadAfterTwo}");
            if (k != null) UnityEngine.Object.Destroy(k.gameObject);
            foreach (Carcass c in Carcass.All.ToArray()) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            foreach (WorldItem w in WorldItem.All.ToArray()) if (w != null && w.Item == Content.Bolts) UnityEngine.Object.Destroy(w.gameObject);
        }

        private static IEnumerator Quiet()
        {
            yield return BrainCommands.Setup();
            // The wind blows from the creature to the player: a nose downwind of the player would notice without any shot.
            Wind.Override(180f, 0.6f, true);
            Vector3 p = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(p, 60f);
            PlayerRefs player = GM.Player;
            PlayerInventory inv = player.Inventory;
            Strip(inv);
            inv.TryAddWeapon(Content.Crossbow);
            inv.TryAddWeapon(Content.Pistol);
            PlaytestCommands.TeleportTo(V(p));
            yield return null;

            Creature c = GM.Spawner.SpawnAt(Content.Scuttler, p + Vector3.forward * 15f, false, false, false, CreatureVariant.Normal);
            c.transform.rotation = Quaternion.LookRotation(Vector3.forward); // facing away from the player
            yield return TestRun.Wait(0.5f);
            AwareStage start = c.Brain.Awareness.Stage;

            // The player looks the other way; the shot goes into the empty distance and misses.
            PlaytestCommands.LookAt(V(p + Vector3.back * 40f + Vector3.up * 1.6f));
            SelectWeapon(inv, Content.Crossbow);
            yield return TestRun.Wait(0.4f);
            player.Weapons.DebugFire();
            yield return TestRun.Wait(1.6f);
            AwareStage afterBolt = c.Brain.Awareness.Stage;
            Track noticed = c.Brain.Awareness.Focus;
            float turned = Vector3.Angle(c.transform.forward, Vector3.forward);
            string sensed = noticed != null ? $"{noticed.Name} {noticed.Level:0.00} ({noticed.Reading})" : "nothing";

            SelectWeapon(inv, Content.Pistol);
            yield return TestRun.Wait(0.5f);
            player.Weapons.DebugFire();
            yield return TestRun.Wait(1.6f);
            AwareStage afterPistol = c.Brain.Awareness.Stage;

            run.Pass("Quiet", start == AwareStage.Unaware && afterBolt == AwareStage.Unaware && afterPistol != AwareStage.Unaware,
                $"at 15 m facing away: before {start}, after a crossbow shot {afterBolt} (radius {Content.Crossbow.noiseRadius} m), after a pistol shot {afterPistol} (radius {Noise.Gunshot} m); before the pistol it had turned {turned:0} degrees and sensed {sensed}");
            UnityEngine.Object.Destroy(c.gameObject);
            Strip(inv);
            foreach (WorldItem w in WorldItem.All.ToArray()) if (w != null && w.Item == Content.Bolts) UnityEngine.Object.Destroy(w.gameObject);
        }

        private static IEnumerator Bolts()
        {
            yield return BrainCommands.Setup();
            CrossbowBolt.ManualStepping = true;
            PlayerRefs player = GM.Player;
            PlayerInventory inv = player.Inventory;
            Strip(inv);
            Vector3 p = BrainCommands.OpenSpot();
            BrainCommands.ClearAround(p, 40f);
            PlaytestCommands.TeleportTo(V(p + Vector3.back * 30f));
            yield return null;

            // 1. A bolt into the ground stays there as an item, and tap E gives it back.
            Vector3 hitSpot = p + Vector3.forward * 5f;
            CrossbowBolt bolt = CrossbowBolt.Launch(Content.Crossbow, hitSpot + new Vector3(0f, 3f, 0f), Vector3.down * 30f, player);
            for (int i = 0; i < 400 && bolt != null && bolt.Step(1f / 200f); i++) { }
            WorldItem stuck = WorldItem.All.FirstOrDefault(w => w != null && w.Item == Content.Bolts);
            bool worldOutcome = CrossbowBolt.LastOutcome == "world" && stuck != null;
            int before = inv.CountItem(Content.Bolts);
            bool took = stuck != null && stuck.Interact(player);
            yield return null;
            bool worldBack = took && inv.CountItem(Content.Bolts) == before + 1;

            // 2. A bolt into a creature that dies: it travels with the carcass and goes to whoever picks it up.
            Creature c = GM.Spawner.SpawnAt(Content.Scuttler, p, false, false, false, CreatureVariant.Normal);
            c.enabled = false;
            Vector3 tgt = AimPoint(c, true);
            ShootAt(tgt, tgt + Approach(c, tgt) * 6f);
            Carcass car = c.GetComponent<Carcass>();
            bool onCarcass = c.IsDead && car != null && car.Bolts == 1;
            yield return null;
            before = inv.CountItem(Content.Bolts);
            bool picked = car != null && car.Interact(player);
            yield return TestRun.Wait(0.3f);
            bool carBack = picked && inv.CountItem(Content.Bolts) == before + 1 && car.Bolts == 0;
            PlayerCarry.Of(player).Drop();

            // 3. A bolt into a body that is already down also stays with it, and cutting takes it too.
            ShootAt(AimPoint(c, false), AimPoint(c, false) + Vector3.back * 6f);
            bool lodged = car != null && car.Bolts == 1;
            before = inv.CountItem(Content.Bolts);
            int got = car != null ? car.ReturnBolts(player) : 0;
            bool cutBack = lodged && got == 1 && inv.CountItem(Content.Bolts) == before + 1;

            run.Pass("Bolts", worldOutcome && worldBack && onCarcass && carBack && cutBack,
                $"world bolt item {worldOutcome}, picked up {worldBack}; killing bolt sits on the carcass {onCarcass}, comes back with the pick-up {carBack}; a second one into the body {lodged}, back when cut {cutBack}");
            foreach (Carcass x in Carcass.All.ToArray()) if (x != null) UnityEngine.Object.Destroy(x.gameObject);
            Strip(inv);
        }

        private static (float rate, int n) BurstRate(float chance, int n)
        {
            int eligible = 0, burst = 0;
            for (int i = 1; i <= n; i++)
            {
                var chances = new List<float>[] { new List<float> { chance }, new List<float>(), new List<float>(), new List<float>() };
                var list = Organs.Roll("Scuttler", 1f, false, false, false, false, new[] { 1, 0, 0, 0 }, i * 7919 + 13, 1f, chances);
                if (!list.Any(o => !o.Def.IsFind && o.Def.Zone == OrganZone.Torso)) continue;
                eligible++;
                if (list.Any(o => !o.Def.IsFind && o.Def.Zone == OrganZone.Torso && o.Condition == OrganCondition.Burst)) burst++;
            }
            return (eligible > 0 ? burst / (float)eligible : 0f, eligible);
        }

        private static IEnumerator Burst()
        {
            (float cross, int nc) = BurstRate(Content.Crossbow.organBurstChance, 2000);
            (float pistol, int np) = BurstRate(Content.Pistol.organBurstChance, 2000);
            bool data = Content.Crossbow.organBurstChance == 0.10f && Content.Knife.organBurstChance == 0.10f && Content.Pistol.organBurstChance == 0.25f
                        && Content.Smg.organBurstChance == 0.35f && Content.Sniper.organBurstChance == 0.20f && Content.Rifle.organBurstChance == 0.35f;

            // The creature records the chance of each hit beside its zone count.
            yield return BrainCommands.Setup();
            Vector3 p = BrainCommands.OpenSpot();
            Creature c = GM.Spawner.SpawnAt(Content.Rustback, p, false, false, false, CreatureVariant.Normal);
            c.enabled = false;
            Vector3 mid = c.transform.position + Vector3.up * 1.0f;
            c.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = mid, Direction = Vector3.forward, BurstChance = Content.Crossbow.organBurstChance });
            c.TakeHit(new HitInfo { Damage = 1f, WeakMultiplier = 1f, Point = mid, Direction = Vector3.forward, BurstChance = Content.Pistol.organBurstChance });
            var seen = c.HitBurstChances.SelectMany(l => l).ToList();
            bool recorded = seen.Count == 2 && seen.Contains(0.10f) && seen.Contains(0.25f);
            UnityEngine.Object.Destroy(c.gameObject);

            bool ok = data && Mathf.Abs(cross - 0.10f) < 0.025f && Mathf.Abs(pistol - 0.25f) < 0.035f && recorded;
            run.Pass("Burst", ok, $"over {nc} torso hits: crossbow bursts {cross:P1} (about 10%), pistol {pistol:P1} (about 25%); weapon data {data}; creature records each hit's chance {recorded} ({string.Join(",", seen)})");
        }
    }
}
