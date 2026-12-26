using System;
using System.Collections.Generic;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Core
{
    /// <summary>
    /// What the buttons of the F9 test menu do. Each returns a short line saying what happened. Host or solo only,
    /// and only when <see cref="DevMode.Enabled"/>.
    /// </summary>
    public static class DevActions
    {
        private static GameManager GM => GameManager.Instance;

        /// <summary>Consumed by the next cut (<see cref="CutTable.ServerBeginCut"/>).</summary>
        public static bool LegendaryNextCut;

        /// <summary>Every button, in menu order.</summary>
        public static readonly List<(string Group, string Label, Func<string> Run)> All = new List<(string, string, Func<string>)>
        {
            ("Money and time", "+500 credits", () => Run(AddCredits)),
            ("Money and time", "Pay the quota", () => Run(PayQuota)),
            ("Money and time", "Skip to dusk", () => RunLanded(Dusk)),
            ("Money and time", "Skip to 35 s before launch", () => RunLanded(EndOfNight)),
            ("Gear", "Issue the buggy", () => Run(IssueBuggy)),
            ("Gear", "Refuel and repair the buggy", () => Run(Refuel)),
            ("Gear", "Crossbow + bolts", () => Run(GiveCrossbow)),
            ("Gear", "Flares", () => Run(GiveFlares)),
            ("Gear", "Hand sled", () => Run(GiveSled)),
            ("Creatures", "Kiter herd 30 m ahead", () => RunLanded(Herd)),
            ("Creatures", "Chameleon 30 m ahead", () => RunLanded(SpawnChameleon)),
            ("Creatures", "Bull Kiter 30 m ahead", () => RunLanded(SpawnBull)),
            ("Creatures", "This region's animals ahead", () => RunLanded(SpawnLocals)),
            ("Creatures", "This region's boss ahead", () => RunLanded(SpawnLocalBoss)),
            ("Creatures", "Kill what I'm looking at", () => RunLanded(KillLooked)),
            ("Carcass and organs", "Fresh carcass at my feet", () => Run(CarcassAtFeet)),
            ("Carcass and organs", "Legendary organ in the next cut", () => Run(Legendary)),
            ("Carcass and organs", "6 random organs to ship stock", () => Run(RandomOrgans)),
            ("Carcass and organs", "Lure for this region here", () => Run(DropLure)),
            ("Map", "Open every region", () => Run(UnlockAll)),
            ("Map", "Go to the ship", () => Run(GoShip)),
            ("Map", "Go to Bloomfen (Region 2)", () => RunLanded(() => GoRegion(2))),
            ("Map", "Go to The Ribs (Region 3)", () => RunLanded(() => GoRegion(3))),
            ("Map", "Go to Glass Dunes (Region 4)", () => RunLanded(() => GoRegion(4))),
            ("Map", "Go to The Canopy (Region 5)", () => RunLanded(() => GoRegion(5))),
            ("Map", "Bring the buggy here", () => RunLanded(BringBuggy)),
            ("Stalker", "Summon it now", () => RunLanded(SummonStalker)),
            ("Stalker", "Stage 0", () => Run(() => Stage(0))),
            ("Stalker", "Stage 1", () => Run(() => Stage(1))),
            ("Stalker", "Stage 2", () => Run(() => Stage(2))),
            ("Stalker", "Stage 3 (armed)", () => Run(() => Stage(3))),
            ("You", "God mode on/off", () => Run(God)),
        };

        private static string Run(Func<string> action)
        {
            if (!DevMode.Enabled) return "Test features are off.";
            if (GM == null || GM.Player == null) return "The game isn't ready.";
            if (Net.IsClientOnly) return "Only the host can use the test menu.";
            if (GM.State != RunState.Orbit && GM.State != RunState.Landed) return "Start or continue a run first.";
            return action();
        }

        private static string RunLanded(Func<string> action) =>
            Run(() => GM.State == RunState.Landed ? action() : "Land first (hold E on the launch lever).");

        // ---------- money and time ----------

        private static string AddCredits()
        {
            GM.DevAddCredits(500);
            return $"Credits: {GM.Credits}";
        }

        private static string PayQuota()
        {
            GM.AddEarnings(Mathf.Max(0, GM.Quota - GM.Credits));
            GM.EarnFirstQuota();
            return $"Enough for pay day ({GM.Credits} / {GM.Quota}).";
        }

        private static string Dusk()
        {
            GM.DayCycle.SkipToDusk();
            return "Skipped to dusk.";
        }

        private static string EndOfNight()
        {
            GM.DayCycle.SkipToLaunch(35f);
            return "The ship launches in 35 s. Get aboard.";
        }

        // ---------- gear ----------

        private static string IssueBuggy()
        {
            if (Buggy.Instance != null) return "The buggy is already out.";
            BuggyFleet.Issue(GM);
            if (GM.State != RunState.Landed) return "Issued. It waits beside the ramp at the next landing.";
            BuggyFleet.OnLand(GM);
            return "The buggy is on its pad by the ramp.";
        }

        private static string Refuel()
        {
            BuggyFleet.Fuel = BuggyFleet.Health = 1f;
            if (Buggy.Instance == null) return "No buggy is out; the next one is full.";
            Buggy.Instance.AddFuel(1f);
            Buggy.Instance.Repair(1f);
            return "Tank full, repaired.";
        }

        private static string GiveCrossbow()
        {
            var inv = GM.Player.Inventory;
            if (!inv.HasWeapon(Content.Crossbow) && !inv.TryAddWeapon(Content.Crossbow)) return "No free quick slot for the crossbow.";
            Give(Content.Bolts, 12);
            return "Crossbow and 12 bolts.";
        }

        private static string GiveFlares()
        {
            var inv = GM.Player.Inventory;
            if (!inv.TryAddHotbarItem(Content.Flares, Content.FlaresPerPack)) Give(Content.Flares, Content.FlaresPerPack);
            return "Flares given (quick slot, or the bag).";
        }

        private static void Give(ItemData item, int count)
        {
            var inv = GM.Player.Inventory;
            if (!inv.TryAddToBag(item, count, 0, out _))
                WorldItem.Spawn(item, count, 0, inv.transform.position + inv.transform.forward + Vector3.up);
        }

        private static string GiveSled()
        {
            if (Sled.Owned) return "The crew already has a sled.";
            Sled.Buy(GM);
            return GM.State == RunState.Landed ? "The sled is beside the ramp." : "The sled appears at the next landing.";
        }

        // ---------- creatures ----------

        /// <summary>A walkable spot about <paramref name="distance"/> m ahead, turning aside if the way ahead has none.</summary>
        private static bool Ahead(float distance, out Vector3 at)
        {
            Transform p = GM.Player.transform;
            foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f, 100f, -100f, 180f })
            {
                Vector3 dir = Quaternion.Euler(0f, turn, 0f) * Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized;
                if (NavMesh.SamplePosition(p.position + dir * distance, out NavMeshHit hit, 8f, NavMesh.AllAreas) && !GM.Ship.Contains(hit.position))
                {
                    at = hit.position;
                    return true;
                }
            }
            at = default;
            return false;
        }

        private static string Herd()
        {
            if (!Ahead(30f, out Vector3 at)) return "No open ground nearby.";
            int n = GM.Spawner.SpawnHerd(Content.Kiter, at, 6).Members.Count;
            return $"{n} Kiters {Vector3.Distance(at, GM.Player.transform.position):0} m away.";
        }

        private static string SpawnChameleon()
        {
            if (!Ahead(30f, out Vector3 at)) return "No open ground nearby.";
            Creature c = GM.Spawner.SpawnAt(Content.Chameleon, at, rare: false, variant: CreatureVariant.Normal);
            return c != null ? $"A Chameleon is {Vector3.Distance(at, GM.Player.transform.position):0} m ahead. Look closely." : "Could not spawn it there.";
        }

        private static string SpawnBull()
        {
            if (GM.ActiveBoss != null) return "A boss is already up.";
            if (!Ahead(30f, out Vector3 at)) return "No open ground nearby.";
            Creature boss = GM.Spawner.SpawnBoss(at, Content.BullKiter, 1f);
            if (boss == null) return "Could not spawn it there.";
            GM.ActiveBoss = boss;
            return "The Bull Kiter is here.";
        }

        /// <summary>One of each animal of the region you stand in, a little apart.</summary>
        private static string SpawnLocals()
        {
            int region = Regions.At(GM.Player.transform.position);
            if (region <= 1) return "You are in The Flats: use the buttons for the herd and the Chameleon.";
            var made = new List<string>();
            foreach (SpeciesKit k in SpeciesKits.All)
            {
                if (k.Region != region || k.Boss || !Ahead(28f + made.Count * 9f, out Vector3 at)) continue;
                if (GM.Spawner.SpawnAt(k.Data, at, rare: false, variant: CreatureVariant.Normal) != null) made.Add(k.Name);
            }
            return made.Count > 0 ? string.Join(" and ", made) + " ahead." : "No open ground nearby.";
        }

        private static string SpawnLocalBoss()
        {
            if (GM.ActiveBoss != null) return "A boss is already up.";
            CreatureData data = LureSac.BossFor(Mathf.Max(1, Regions.At(GM.Player.transform.position)));
            SpeciesKit kit = SpeciesKits.For(data);
            Vector3 at = default;
            if ((kit == null || !kit.SummonSpot(GM.Player, out at)) && !Ahead(35f, out at)) return "No open ground nearby.";
            Creature boss = GM.Spawner.SpawnBoss(at, data, 1f);
            if (boss == null) return "Could not spawn it there.";
            GM.ActiveBoss = boss;
            boss.BeginHunt(GM.Player);
            return $"The {data.displayName} is here. (It leaves at 02:15: test it by day or in the evening.)";
        }

        private static string KillLooked()
        {
            Camera cam = Camera.main;
            if (cam == null) return "No camera.";
            Vector3 eye = cam.transform.position, look = cam.transform.forward;
            Creature best = null;
            float bestAngle = 12f;
            foreach (Creature c in Creature.Alive)
            {
                if (c == null || c.IsDead) continue;
                Vector3 to = c.transform.position + Vector3.up * 0.5f - eye;
                if (to.magnitude > 60f) continue;
                float angle = Vector3.Angle(look, to);
                if (angle < bestAngle) { best = c; bestAngle = angle; }
            }
            if (best == null) return "No creature in front of you (aim at one within 60 m).";
            string name = best.name;
            best.TakeHit(new HitInfo { Damage = 100000f, WeakMultiplier = 1f, Point = best.transform.position, Direction = look });
            return best == null || best.IsDead ? $"Killed: {name}." : $"{name} survived.";
        }

        // ---------- carcass and organs ----------

        private static string CarcassAtFeet()
        {
            Transform p = GM.Player.transform;
            Carcass body = GM.DevCarcass(Content.Kiter, p.position + Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized * 1.6f + Vector3.up * 0.4f);
            return body != null ? "A fresh Kiter carcass lies in front of you." : "Could not make a carcass.";
        }

        private static string Legendary()
        {
            LegendaryNextCut = true;
            return "The next body you cut holds a Legendary organ.";
        }

        private static string RandomOrgans()
        {
            var rng = new System.Random();
            int n = 0;
            while (n < 6)
            {
                string species = rng.Next(2) == 0 ? Content.Kiter.displayName : Content.Chameleon.displayName;
                foreach (OrganInstance o in Organs.Roll(species, 1f, false, false, false, false, null, rng.Next()))
                {
                    if (n >= 6) break;
                    ShipStock.Add(o);
                    n++;
                }
            }
            return $"6 organs added to ship stock ({ShipStock.Items.Count} there now).";
        }

        private static string DropLure()
        {
            Transform p = GM.Player.transform;
            int region = Mathf.Max(1, Regions.At(p.position));
            LureSac.Spawn(p.position + p.forward * 1.5f + Vector3.up * 0.6f, region, false);
            return $"A lure for {Regions.Get(region).Name} lies in front of you. It fills 18:00 to 24:00, while you carry it around there.";
        }

        // ---------- map ----------

        private static string UnlockAll()
        {
            for (int id = 2; id <= Regions.Count; id++) Regions.Unlock(id);
            Opened();
            return "Every gate is open. Their animals come at the next landing (or use a Go to button).";
        }

        private static void Opened()
        {
            RegionGate.RefreshAll();
            if (GM.State != RunState.Landed) return;
            WorldBuilder.BuildUnlockedNavMeshes();
            GM.Spawner.OpenRegions();
        }

        private static void MovePlayer(Vector3 to, float yaw)
        {
            Buggy.Instance?.ExitLocalSeat(true);
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            GM.Player.transform.SetPositionAndRotation(to, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
            GM.Player.Movement.ResetVelocity();
            if (Land.Streamer != null) Land.Streamer.Refresh(true); // the ground there needs its collider now
            Physics.SyncTransforms();
        }

        private static Vector3 OnGround(float x, float z)
        {
            var at = new Vector3(x, Land.Height(x, z), z);
            if (NavMesh.SamplePosition(at, out NavMeshHit hit, 8f, NavMesh.AllAreas)) at = hit.position;
            return at + Vector3.up * 0.3f;
        }

        private static string GoShip()
        {
            Transform s = GM.Ship.SpawnPoint;
            MovePlayer(s.position, s.eulerAngles.y);
            return "Aboard.";
        }

        /// <summary>Just inside a region, looking down the track to its middle.</summary>
        private static string GoRegion(int id)
        {
            Region r = Regions.Get(id);
            if (!Regions.IsUnlocked(id))
            {
                Regions.Unlock(id);
                Opened();
            }
            Vector2 at = r.Centre - r.EntryDir * (r.CrestRadius - 40f);
            MovePlayer(OnGround(at.x, at.y), Mathf.Atan2(r.EntryDir.x, r.EntryDir.y) * Mathf.Rad2Deg);
            return $"In {r.Name}. The ship is 260 m behind you.";
        }

        private static string BringBuggy()
        {
            if (Buggy.Instance == null) IssueBuggy();
            if (Buggy.Instance == null) return "No buggy.";
            Transform p = GM.Player.transform;
            Vector3 at = OnGround(p.position.x + p.right.x * 5f, p.position.z + p.right.z * 5f) + Vector3.up * 0.8f;
            Rigidbody rb = Buggy.Instance.GetComponent<Rigidbody>();
            Quaternion turn = Quaternion.Euler(0f, p.eulerAngles.y, 0f);
            rb.linearVelocity = rb.angularVelocity = Vector3.zero;
            Buggy.Instance.transform.SetPositionAndRotation(at, turn);
            rb.position = at;
            rb.rotation = turn;
            return "The buggy is beside you.";
        }

        // ---------- Stalker ----------

        private static string SummonStalker()
        {
            StalkerDirector d = StalkerDirector.Instance;
            if (GM.DayCycle.Hour < StalkerDirector.FirstHour) GM.DayCycle.SkipToDusk();
            Creature body = d.Spawn();
            if (body == null)
            {
                Transform p = GM.Player.transform;
                body = d.Spawn(p.position - p.forward * 30f);
            }
            return body != null ? $"It is out (stage {d.Stage}). Step outside." : "Nowhere for it to stand. Step outside and try again.";
        }

        private static string Stage(int stage)
        {
            StalkerDirector d = StalkerDirector.Instance;
            d.SetStage(stage);
            if (stage == 3) d.Arm(Content.Pistol, 12);
            return $"Stalker stage {d.Stage}.";
        }

        private static string God()
        {
            GM.DevToggleGod();
            return GM.GodMode ? "God mode on." : "God mode off.";
        }
    }
}
