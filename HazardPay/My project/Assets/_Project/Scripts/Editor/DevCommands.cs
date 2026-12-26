using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Vehicles;
using HazardPay.World;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Presses every button of the F9 test menu in a landed solo game and checks what it did (PlaytestCommands.BeginAndLand
    /// first, on a fresh play session). <c>Run all</c>, then <c>Report</c>. <c>Open</c> shows the panel for a screenshot.
    /// </summary>
    public static class DevCommands
    {
        private static readonly TestRun run = new TestRun("DevCommands") { BudgetPerTest = 120f };
        private static GameManager GM => GameManager.Instance;
        private static readonly List<string> errors = new List<string>();

        public static string Report() => run.Report();

        public static string Open()
        {
            UIState.DevOpen = !UIState.DevOpen;
            return $"panel open {UIState.DevOpen}, component {GM.GetComponent<UI.DevMenu>() != null}";
        }

        public static string Run(string which)
        {
            if (GM == null || GM.State != RunState.Landed) return "error: land first (PlaytestCommands.BeginAndLand)";
            run.Cleanup = () => Application.logMessageReceived -= Catch;
            return run.Start(new List<(string, Func<IEnumerator>)> { ("Buttons", Buttons) });
        }

        private static void Catch(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) errors.Add(message);
        }

        private static void Press(string label, Func<string, bool> check)
        {
            errors.Clear();
            var button = DevActions.All.First(b => b.Label == label);
            string said;
            try { said = button.Run(); }
            catch (Exception e) { run.Add($"FAIL {label}: {e}"); return; }
            bool ok = check(said);
            run.Pass(label, ok && errors.Count == 0, said + (errors.Count > 0 ? " | " + string.Join(" / ", errors) : ""));
            pressed.Add(label);
        }

        private static readonly HashSet<string> pressed = new HashSet<string>();

        private static int Alive(string species) => Creature.Alive.Count(c => c != null && !c.IsDead && c.Data.displayName == species);

        private static IEnumerator Buttons()
        {
            pressed.Clear();
            Application.logMessageReceived += Catch;
            GM.Director.enabled = false;
            Press("God mode on/off", _ => GM.GodMode);

            int credits = GM.Credits;
            Press("+500 credits", _ => GM.Credits == credits + 500);
            Press("Pay the quota", _ => GM.Credits >= GM.Quota && Deeds.Has(Deed.FirstQuota));

            Press("Issue the buggy", _ => true);
            yield return TestRun.Wait(1f);
            run.Pass("buggy exists", Buggy.Instance != null, "after Issue");
            if (Buggy.Instance != null) Buggy.Instance.Damage(0.5f);
            Press("Refuel and repair the buggy", _ => Buggy.Instance != null && Buggy.Instance.Fuel > 0.99f && Buggy.Instance.Health > 0.99f);

            var inv = GM.Player.Inventory;
            Press("Crossbow + bolts", _ => inv.HasWeapon(Content.Crossbow) && inv.CountItem(Content.Bolts) >= 12);
            Press("Flares", _ => inv.CountItem(Content.Flares) >= Content.FlaresPerPack);
            Press("Hand sled", _ => Sled.Owned && Sled.Instance != null);

            yield return Teleport("Go to the Region 2 gate", () => Regions.At(GM.Player.transform.position) == 1
                && Vector3.Distance(GM.Player.transform.position, RegionGate.All.First(g => g.TargetRegion == 2).transform.position) < 20f);
            Press("Unlock Region 2 (Bloomfen)", _ => Regions.IsUnlocked(2) && RegionGate.All.All(g => g.TargetRegion != 2 || !g.Closed));
            yield return Teleport("Go to Bloomfen", () => Regions.At(GM.Player.transform.position) == 2);
            yield return Teleport("Go to the ship", () => GM.Ship.Contains(GM.Player.transform.position));

            // Outside, on the open ground of The Flats, for the spawns.
            Vector3 open = BrainCommands.OpenSpot();
            PlaytestCommands.TeleportTo(FormattableString.Invariant($"{open.x},{open.y + 0.3f},{open.z}"));
            BrainCommands.ClearAround(open, 80f);
            yield return TestRun.Wait(1f);

            int kiters = Alive("Kiter");
            Press("Kiter herd 30 m ahead", _ => Alive("Kiter") >= kiters + 3);
            int chameleons = Alive("Chameleon");
            Press("Chameleon 30 m ahead", _ => Alive("Chameleon") == chameleons + 1);
            Press("Bull Kiter 30 m ahead", _ => GM.ActiveBoss != null && GM.ActiveBoss.Data == Content.BullKiter);
            if (GM.ActiveBoss != null) UnityEngine.Object.Destroy(GM.ActiveBoss.gameObject);
            GM.ActiveBoss = null;
            yield return TestRun.Wait(0.5f);

            // Aim the camera at a lone Scuttler 6 m ahead, then press the kill button.
            Transform p = GM.Player.transform;
            Creature target = GM.Spawner.SpawnAt(Content.Scuttler, p.position + p.forward * 6f, rare: false, variant: CreatureVariant.Normal);
            yield return null;
            if (target != null) PlaytestCommands.LookAt(FormattableString.Invariant($"{target.transform.position.x},{target.transform.position.y + 0.5f},{target.transform.position.z}"));
            yield return null;
            int bodies = Carcass.All.Count;
            Press("Kill what I'm looking at", _ => target != null && target.IsDead);
            yield return TestRun.Wait(0.5f);
            run.Pass("kill leaves a carcass", Carcass.All.Count > bodies, $"{bodies} -> {Carcass.All.Count}");

            bodies = Carcass.All.Count;
            Press("Fresh carcass at my feet", _ => Carcass.All.Count == bodies + 1
                && Vector3.Distance(Carcass.All[Carcass.All.Count - 1].transform.position, GM.Player.transform.position) < 3f);
            Carcass body = Carcass.All[Carcass.All.Count - 1];

            Press("Legendary organ in the next cut", _ => DevActions.LegendaryNextCut);
            yield return TestRun.Wait(1f);
            CutTable table = CutTable.Instance;
            body.transform.position = table.BodySpot + Vector3.up * 0.2f;
            Physics.SyncTransforms();
            yield return TestRun.Wait(2f);
            string organs = CutTable.ServerBeginCut(body, Networking.Net.LocalId);
            run.Pass("legendary in the cut", organs != null && !DevActions.LegendaryNextCut
                && body.Organs.Any(o => !o.Def.IsFind && o.Def.Rarity == Rarity.Legendary && o.Condition == OrganCondition.Intact),
                organs == null ? "the table refused the body" : string.Join(", ", body.Organs.Select(o => o.StampText)));
            body.CutBy = Networking.NetCarryable.Nobody;

            int stock = ShipStock.Items.Count;
            Press("6 random organs to ship stock", _ => ShipStock.Items.Count == stock + 6);
            int lures = LureSac.Lures.Count;
            Press("Lure for The Flats here", _ => true);
            yield return TestRun.Wait(0.5f);
            run.Pass("lure exists", LureSac.Lures.Count == lures + 1, $"{lures} -> {LureSac.Lures.Count}");

            StalkerDirector stalker = StalkerDirector.Instance;
            Press("Summon it now", said => said.StartsWith("It is out") && stalker.Body != null && GM.DayCycle.Hour >= 18f);
            for (int s = 0; s <= 3; s++)
            {
                int stage = s;
                Press(s == 3 ? "Stage 3 (armed)" : "Stage " + s, _ => stalker.Stage == stage && (stalker.Gun != null) == (stage == 3));
                yield return TestRun.Wait(0.5f);
            }
            stalker.Gone();
            stalker.SetStage(0);

            yield return Teleport("Go to the ship", () => GM.Ship.Contains(GM.Player.transform.position));
            Press("Skip to dusk", _ => GM.DayCycle.Hour >= 18f); // (already dusk after the summon)
            Press("Skip to 35 s before launch", _ => GM.DayCycle.TimeUntilLaunch <= 35.1f);
            run.Pass("every button pressed", pressed.Count == DevActions.All.Count,
                $"{pressed.Count}/{DevActions.All.Count}: missed {string.Join(", ", DevActions.All.Select(b => b.Label).Where(l => !pressed.Contains(l)))}");
            GM.Director.enabled = true;
        }

        private static IEnumerator Teleport(string label, Func<bool> there)
        {
            string said = "";
            Press(label, s => { said = s; return true; });
            yield return TestRun.Wait(1.5f); // long enough to fall through a missing floor
            run.Pass(label + " (still there)", there() && GM.Player.transform.position.y > -5f, $"at {GM.Player.transform.position}");
        }
    }
}
