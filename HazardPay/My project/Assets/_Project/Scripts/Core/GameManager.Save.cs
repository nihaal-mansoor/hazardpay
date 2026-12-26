using System;
using System.Linq;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>Saving and resuming a run (docs/BUILD-PLAN.md N5). Only the host, or a solo player, saves and loads.</summary>
    public partial class GameManager
    {
        /// <summary>How far the Stalker has grown this run (0 to 3, StalkerDirector). Saved and restored with the run.</summary>
        public int StalkerStage { get; set; }

        /// <summary>Writes the run to the save file. Does nothing on a crewmate's machine, before a run starts, or after it ended.</summary>
        public bool SaveRun(bool landed)
        {
            if (Net.IsClientOnly || RunSave.Loading) return false;
            if (State != RunState.Orbit && !(State == RunState.Landed && !landed)) return false;
            return RunSave.Write(CaptureSave(landed));
        }

        /// <summary>This machine's own solo run (never a crewmate's copy of the host's).</summary>
        private bool ownRun;

        /// <summary>Leaving from orbit keeps what was cut, sold, bought and mixed there. (On the ground the save already says that the day is spent.)</summary>
        public void SaveOnLeaving()
        {
            Progression.Save();
            bool mine = ownRun ? !Net.IsOnline : Net.IsOnline && Net.IsServer; // a crewmate's game goes offline as it quits: that is not its run
            if (mine && State == RunState.Orbit && !ShipCinematic.Playing) SaveRun(false);
        }

        /// <summary>Everything the run is, as plain data.</summary>
        public RunSaveData CaptureSave(bool landed)
        {
            if (World.Vat.Instance != null) World.Vat.Instance.FinishNow(); // nothing is lost half-mixed
            var d = new RunSaveData
            {
                version = RunSave.Version,
                saved = DateTime.UtcNow.ToString("o"),
                gameVersion = Application.version,
                landed = landed,
                runSeed = RunSeed, cycle = Cycle, day = Day, credits = Credits, quota = Quota, earnedThisCycle = EarnedThisCycle,
                daysSurvived = DaysSurvived, kills = Kills, totalEarned = TotalEarned, xpThisRun = XpThisRun,
                bestCatch = UI.DaySummary.RunBest, bestCatchValue = UI.DaySummary.RunBestValue,
                regionsUnlocked = RegionsUnlocked,
                buggyIssued = BuggyIssued, hasArmor = HasArmor, hasFloodlights = HasFloodlights,
                bossDefeated = BossDefeated, bossHealthByRegion = (float[])bossHealth.Clone(), bossSacsByRegion = (int[])bossSacs.Clone(),
                sledOwned = Vehicles.Sled.Owned,
                upgrades = (int)Upgrades,
                stalkerStage = StalkerStage,
                deedMask = Deeds.Mask,
                deedOrder = Deeds.EarnedOrder.Select(x => (int)x).ToArray(),
                benefitsOwned = Benefits.Owned, loyaltyUsed = Benefits.LoyaltyUsed, nightManagerUsed = Benefits.NightManagerUsed,
                benefitOfferWaiting = Benefits.OfferWaiting,
                forecast = (int)Conditions.Forecast,
                buggyFuel = Vehicles.BuggyFleet.Fuel, buggyHealth = Vehicles.BuggyFleet.Health, buggyLost = Vehicles.BuggyFleet.Lost,
                buggyIssueAnnouncement = Vehicles.BuggyFleet.IssueAnnouncement,
                shipStock = Organs.Encode(ShipStock.Items),
                recipeMask = Recipes.Mask
            };

            if (Ship != null)
            {
                d.bodies = Carcass.Aboard().Where(c => c != null && !c.Cut).Take(Carcass.MaxAboard)
                    .Select(c => { SavedBody b = c.ToSaved(); b.pos = Ship.transform.InverseTransformPoint(c.Centre); return b; }).ToArray();
                d.loose = WorldItem.All.Where(w => w != null && w.Item != null && w.Item != Content.CrewBody && w.Item != Content.LitGlowStick
                                                   && w.Item != Content.LitFlare && Ship.Contains(w.transform.position))
                    .Select(w => new SavedLoose { item = w.Item.displayName, count = w.Count, value = w.Value, pos = Ship.transform.InverseTransformPoint(w.transform.position) }).ToArray();
            }
            if (Ship != null)
                d.lures = LureSac.Lures.Where(l => l != null && Ship.Contains(l.transform.position))
                    .Select(l => new SavedLure { region = l.Region, prime = l.Prime, pos = Ship.transform.InverseTransformPoint(l.transform.position) }).ToArray();
            // One entry per contractor whose gear the host knows: its own, and each crewmate's latest (they send it, CrewGear).
            var players = new System.Collections.Generic.List<SavedPlayer> { new SavedPlayer { key = RunSave.HostKey, inventory = Player.Inventory.Export() } };
            if (Net.IsOnline) players.AddRange(CrewGear.SaveEntries());
            d.players = players.ToArray();
            StalkerDirector.Instance.Capture(d);
            return d;
        }

        /// <summary>Main menu: resume the saved run. False (with the reason) if there is none or it can't be read.</summary>
        public bool ContinueRun(out string error)
        {
            error = null;
            if (Net.IsClientOnly) { error = "Only the host can continue a saved run."; return false; }
            if (State != RunState.Briefing) { error = "A run is already in progress."; return false; }
            if (!RunSave.TryLoad(out RunSaveData d, out error)) return false;
            ApplySave(d);
            return true;
        }

        /// <summary>Puts a saved run back. Also works over a running one (tests, a second Continue): the world is cleared first.</summary>
        public void ApplySave(RunSaveData d)
        {
            RunSave.Loading = true;
            try { ApplySaveInner(d); }
            finally { RunSave.Loading = false; }
            if (State == RunState.GameOver) RunSave.Delete();
            else RunSave.Refresh();
        }

        private void ApplySaveInner(RunSaveData d)
        {
            // Clear whatever is running.
            if (State == RunState.Landed)
            {
                Spawner.EndDay();
                WorldItem.DestroyAllOutside(Ship);
                Corpse.DestroyAll();
                foreach (LitMarker m in LitMarker.All.ToArray()) if (m != null) Destroy(m.gameObject);
                DayCycle.StopDay();
                Ship.SetDoorOpen(false);
                Player.RespawnAt(Ship.SpawnPoint);
                Yield.Clear();
            }
            Carcass.DestroyAll();
            foreach (WorldItem w in WorldItem.All.ToArray()) if (w != null && Ship.Contains(w.transform.position)) Destroy(w.gameObject);
            EndDeathState();
            PlayerDeadThisDay = false;
            GameOverReason = null;
            allDeadSince = -1f;
            launchCountdownEnd = -1f;

            ownRun = !Net.IsOnline;
            RunSeed = d.runSeed;
            Cycle = d.cycle;
            Day = d.day;
            Credits = d.credits;
            Quota = d.quota;
            EarnedThisCycle = d.earnedThisCycle;
            DaysSurvived = d.daysSurvived;
            Kills = d.kills;
            TotalEarned = d.totalEarned;
            UI.DaySummary.RestoreRunBest(d.bestCatch, d.bestCatchValue);
            XpThisRun = d.xpThisRun;
            RestoreBosses(d);
            Upgrades = (CrewUpgrade)d.upgrades;
            HasFloodlights = d.hasFloodlights;
            StalkerStage = d.stalkerStage;
            StalkerDirector.Instance.Restore(d);
            RegionsUnlocked = d.regionsUnlocked | 1;
            Deeds.Restore(d.deedMask, d.deedOrder);
            if (d.bossHealthByRegion == null || d.bossHealthByRegion.Length == 0) // an old save, from when the boss alone opened the next region
                for (int r = 1; r < Regions.Count; r++)
                    if (IsBossDefeated(r)) Regions.Unlock(r + 1);
            RegionGate.RefreshAll();

            Benefits.Reset();
            Benefits.Owned = d.benefitsOwned;
            Benefits.LoyaltyUsed = d.loyaltyUsed;
            Benefits.NightManagerUsed = d.nightManagerUsed;
            if (d.benefitOfferWaiting) Benefits.QueueOffer();
            Conditions.Reset();
            Conditions.Mirror((DayCondition)d.forecast, DayCondition.Clear);

            Vehicles.BuggyFleet.Restore(this, d.buggyIssued, d.buggyFuel, d.buggyHealth, d.buggyLost, d.buggyIssueAnnouncement);
            Vehicles.Sled.ResetRun();
            Vehicles.Sled.MirrorOwned(d.sledOwned);
            ShipStock.Mirror(Organs.Decode(d.shipStock));
            Recipes.Restore(d.recipeMask);
            if (Vat.Instance != null) Vat.Instance.Cancel();
            LureSac.DestroyAll();
            foreach (SavedLure l in d.lures ?? new SavedLure[0]) LureSac.Spawn(Ship.transform.TransformPoint(l.pos) + Vector3.up * 0.1f, l.region, l.prime);

            SavedPlayer me = d.players.FirstOrDefault(p => p != null && p.key == RunSave.HostKey);
            Player.Inventory.Import(me != null ? me.inventory : null);
            if (d.hasArmor) HasArmor = true; // saves from before worn gear went with the player
            MudWarned = false;
            CrewGear.Loaded(d.players); // crewmates get theirs back (now, or when they join)

            State = RunState.Orbit;
            UIState.OverlayOpen = false;
            UIState.TerminalOpen = false;
            UIState.BagOpen = false;
            Player.RespawnAt(Ship.SpawnPoint);

            RestoreBodies(d.bodies);
            foreach (SavedLoose l in d.loose)
            {
                ItemData item = PlayerInventory.ItemByName(l.item);
                if (item != null) WorldItem.Spawn(item, l.count, l.value, Ship.transform.TransformPoint(l.pos) + Vector3.up * 0.1f);
            }

            if (d.landed) SpendLandedDay();
            else Hud.Toast($"Run resumed: cycle {Cycle}, day {Day} of {DaysPerCycle}. In orbit above {Names.Planet1}.", 6f);

            if (State == RunState.GameOver)
            {
                UIState.OverlayOpen = true;
                Sfx.Play2D(Sfx.Siren);
            }
        }

        private void RestoreBosses(RunSaveData d)
        {
            ResetBosses();
            BossDefeated = d.bossDefeated;
            if (d.bossHealthByRegion != null && d.bossHealthByRegion.Length > 0)
            {
                for (int r = 1; r <= Regions.Count; r++)
                    SetBossWounds(r, r <= d.bossHealthByRegion.Length ? d.bossHealthByRegion[r - 1] : 1f,
                        d.bossSacsByRegion != null && r <= d.bossSacsByRegion.Length ? d.bossSacsByRegion[r - 1] : 0);
            }
            else // an older save had one set of wounds: only the Burrow Mother (region 2) has sacs
                SetBossWounds(d.bossSacs != 0 ? 2 : 1, d.bossHealth, d.bossSacs);
        }

        /// <summary>
        /// The save was written as the ship landed: that day was spent on the ground. Nothing from it is kept (no loot, sales or deeds),
        /// but the day is gone, and if it was the cycle's last the quota is checked.
        /// </summary>
        private void SpendLandedDay()
        {
            DaysSurvived++;
            Day++;
            if (Day > DaysPerCycle) CheckQuota();
            Conditions.RollForecast(DayIndex, RunSeed);
            if (State == RunState.GameOver) return;
            Hud.Toast($"{Names.Mascot}: Last shift's day on the ground went unrecorded. Day {Day} of {DaysPerCycle} begins. You have {Credits} of the {Quota} {Names.Currency} due on pay day.", 7f);
        }

        /// <summary>Loading: each kept body is made by killing a stand-in creature (silently), then taken over by the saved data and set down in the hold.</summary>
        private void RestoreBodies(SavedBody[] bodies)
        {
            int order = 0;
            foreach (SavedBody b in bodies)
            {
                CreatureData data = Content.Creatures.FirstOrDefault(c => c != null && c.displayName == b.species);
                if (data == null) continue;
                Carcass car = MakeStandInCarcass(data, b.rare);
                if (car == null) { Debug.LogWarning("[RunSave] could not rebuild a " + b.species + " carcass"); continue; }
                car.RestoreFrom(b, order++);
                // Back where it lay, unless another body is already there.
                Vector3 to = Ship.transform.TransformPoint(b.pos);
                if (!car.SetDownAboard(to)) car.transform.position = to + Vector3.up * 0.15f;
                Physics.SyncTransforms();
            }
        }

        private Carcass MakeStandInCarcass(CreatureData data, bool rare)
        {
            Creature.SilentDeaths = true;
            try
            {
                Creature c = null;
                for (int ring = 0; ring < 6 && c == null; ring++)
                    for (int k = 0; k < 8 && c == null; k++)
                    {
                        float a = k / 8f * Mathf.PI * 2f + ring * 0.4f;
                        Vector3 p = WorldBuilder.ShipCenter + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (22f + ring * 6f);
                        c = Spawner.SpawnAt(data, p, false, false, rare, CreatureVariant.Normal);
                    }
                if (c == null) return null;
                c.TakeHit(new HitInfo { Damage = 999999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up * 0.3f, Direction = Vector3.forward });
                return Carcass.All.LastOrDefault();
            }
            finally { Creature.SilentDeaths = false; }
        }
    }
}
