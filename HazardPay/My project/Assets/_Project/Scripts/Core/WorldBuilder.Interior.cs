using System.Collections.Generic;
using System.Linq;
using HazardPay.Data;
using HazardPay.World;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Core
{
    /// <summary>
    /// Rendering Plant 3, version 2: the descent (docs/DESIGN-V2.md section 5, WORLD-BIBLE 4.6). A separate indoor level
    /// entered through the plant's front door, rebuilt every landing from the day's seed (the same layout on every machine):
    /// Tier 1 Intake (ground level, the breaker), stairs down to Tier 2 the Rendering floor (red emergency light, the fire
    /// exit), stairs down to Tier 3 The Deep (cold blue, candles, the Nest and the best loot).
    /// It sits far east of the map (x >= 300: anything past x = 280 counts as indoors), with its own navmesh.
    /// Files: this one (entry, sites, items), .Gen (the pure room graph), .Rooms (geometry and dressing).
    /// </summary>
    public static partial class WorldBuilder
    {
        public static readonly Vector3 InteriorOrigin = new Vector3(4000f, 0f, 0f); // far from every region (regions run to x ~ 1000)

        private static Transform interiorRoot;
        private static PlantDoor outsideDoor;
        private static BreakerSwitch breaker;
        private static PlantPower plantPower;
        private static FireExit fireExitInside;
        private static FireExitOutside fireExitOutside;
        private static Vector3 lobbyArrive, lobbyForward = Vector3.forward, fireExitArrive, fireExitForward = Vector3.forward;
        private static int noteCounter;

        /// <summary>The whole plant (what the HUD calls "inside"). Its own residents are empty: the tiers have them.</summary>
        public static SiteInfo InteriorSite { get; private set; }
        /// <summary>Per-tier sites (index 1..3) with their spawn points; plus the cold store's sleeper and the Nest's brood.</summary>
        public static readonly SiteInfo[] PlantTierSites = new SiteInfo[4];
        private static SiteInfo coldStoreSite, nestSite;

        /// <summary>Today's layout (for the map, tests and anything that wants the room graph).</summary>
        public static PlantLayout PlantLayout { get; private set; }

        /// <summary>Registers the plant's sites (filled in by <see cref="RebuildInterior"/>). The whole-plant site is added first
        /// so <see cref="Sites.At"/> always answers "Inside Plant 3" indoors.</summary>
        private static void RegisterInteriorSite()
        {
            Vector3 far = InteriorOrigin + new Vector3(60f, 0f, 0f);
            InteriorSite = Sites.Add("Inside Plant 3", "It's dark in here. Mind the vats.", far, 40f);

            // Threat by tier (DESIGN-V2 5.3). Residents spawn calm; their temperament decides the rest.
            SiteInfo t1 = PlantTierSites[1] = Sites.Add("Plant 3: Intake", "", far, 20f);
            t1.Day = new[] { new Resident(Content.Scuttler, 2), new Resident(Content.Siphon, 1) };
            t1.Night = new[] { new Resident(Content.Scuttler, 3, pack: true), new Resident(Content.Siphon, 1) };

            SiteInfo t2 = PlantTierSites[2] = Sites.Add("Plant 3: Rendering floor", "", far, 20f);
            t2.Day = new[] { new Resident(Content.Scuttler, 2) };
            t2.Night = new[] { new Resident(Content.Scuttler, 2), new Resident(Content.PipeLurker, 2, ambush: true) }; // the pipe hall

            SiteInfo t3 = PlantTierSites[3] = Sites.Add("Plant 3: The Deep", "", far, 20f);
            t3.Night = new[] { new Resident(Content.PipeLurker, 1, ambush: true) };

            coldStoreSite = Sites.Add("Plant 3: Cold store", "", far, 8f);
            coldStoreSite.Day = new[] { new Resident(Content.Rustback, 1, sleeping: true) };   // asleep among the meat hooks
            coldStoreSite.Night = new[] { new Resident(Content.Rustback, 1, sleeping: true) };

            nestSite = Sites.Add("Plant 3: The Nest", "", far, 10f);
            nestSite.Day = new[] { new Resident(Content.Scuttler, 3, pack: true) };                       // the brood
            nestSite.Night = new[] { new Resident(Content.Scuttler, 3, pack: true, fierce: true) };   // the brood is fierce at night
        }

        /// <summary>Builds a fresh plant for this landing (call before the spawner fills the sites).</summary>
        public static void RebuildInterior(int seed)
        {
            // Destroy now, not at the end of the frame: the new doors and lockers take ids from their positions, and the
            // old ones must be gone first or the ids would differ between machines.
            if (interiorRoot != null) Object.DestroyImmediate(interiorRoot.gameObject);
            interiorRoot = new GameObject("PlantInterior").transform;
            interiorRoot.position = InteriorOrigin;
            noteCounter = seed;
            plantBuilds.Clear();
            PlantVignettes.Clear();
            plantStory.Clear();
            breaker = null;
            fireExitInside = null;

            // Anything left lying in yesterday's plant would now float in the void (normally the launch clears it anyway).
            if (Networking.Net.IsServer)
                foreach (WorldItem item in WorldItem.All.ToArray())
                    if (item != null && item.transform.position.x > InteriorOrigin.x - 20f) Object.Destroy(item.gameObject);

            PlantLayout layout = PlantGen.Generate(seed, Networking.Net.CrewCount);
            PlantLayout = layout;
            if (layout.Fallback)
                Debug.LogWarning($"[Plant] seed {seed}: no valid layout in {PlantGen.MaxAttempts} tries ({layout.Failures.Trim()}); using the fixed layout.");

            // Grid (0,0) is the lobby's corner; shift so the whole plant is east of x = 304 and centred on z = 0.
            float u = PlantGen.Unit;
            plantBase = new Vector3(InteriorOrigin.x + 4f - layout.MinX * u, 0f, InteriorOrigin.z - (layout.MinZ + layout.MaxZ) * u / 2f);

            plantPower = interiorRoot.gameObject.AddComponent<PlantPower>();
            foreach (PlantRoom r in layout.Rooms) plantBuilds.Add(BuildPlantRoom(layout, r, seed));
            foreach (PlantLink l in layout.Links) PlantDoorFrame(layout, l);
            foreach (PlantBuild b in plantBuilds) DressPlantRoom(b, layout);
            if (breaker == null) breaker = BreakerSwitch.Build(interiorRoot, new Vector3(0f, -50f, 0f), Vector3.forward); // never: the lobby always has room
            plantPower.Breaker = breaker;

            // Only floors, landings and ramps are walkable: furniture tops (desks, the conveyor) are not, so nothing spawns or
            // paths on them. (Overriding the area keeps them as obstacles; ignoring them would not.)
            foreach (Collider col in interiorRoot.GetComponentsInChildren<Collider>())
            {
                string n = col.gameObject.name;
                if (n == "Floor" || n == "Sill" || n == "Landing" || n == "StairRamp" || n == "RecessFloor" || col.GetComponent<NavMeshModifier>() != null) continue;
                var mod = col.gameObject.AddComponent<NavMeshModifier>();
                mod.overrideArea = true;
                mod.area = 1; // Not Walkable
            }
            Physics.SyncTransforms();
            var surface = interiorRoot.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            // Doors go in after the navmesh is baked, so a closed door never cuts the creatures' paths
            // (they shove doors open instead, see SlidingDoor).
            var doorRng = new System.Random(seed * 13 + 1);
            foreach (PlantLink l in layout.Links)
                if (doorRng.NextDouble() < 0.35 && DoorPocketFree(layout, l))
                {
                    Vector3 at = PlantPoint(l.PX, layout.Rooms[l.B].Floor + 0.03f, l.PZ);
                    SlidingDoor.Build(interiorRoot, interiorRoot.InverseTransformPoint(at), l.AlongX, PlantDoorW, 2.94f, new Color(0.34f, 0.37f, 0.36f)).Init(false);
                }
            breaker.Init(false);
            if (fireExitInside != null) fireExitInside.Init(false);

            UpdatePlantSites(layout);
            BuildFireExitOutside();
            if (outsideDoor != null)
            {
                outsideDoor.ArrivePosition = lobbyArrive;
                outsideDoor.ArriveForward = lobbyForward;
            }
            CheckPlantNavmesh(layout);
            if (Networking.Net.IsServer) SpawnPlantLoot(layout); // the host owns items; crewmates get them over the network
        }

        /// <summary>A sliding door needs a solid stretch of wall beside the doorway on both sides to slide into.</summary>
        private static bool DoorPocketFree(PlantLayout layout, PlantLink l)
        {
            // The panel slides toward +x (doorways along x) or -z (along z, the door is turned 90 degrees).
            int pocket = l.AlongX ? l.Unit + 1 : l.Unit - 1;
            foreach (int id in new[] { l.A, l.B })
            {
                PlantRoom r = layout.Rooms[id];
                int from = l.AlongX ? r.X : r.Z, to = from + (l.AlongX ? r.W : r.D);
                if (pocket < from || pocket >= to) return false;
                foreach (int li in r.Links)
                {
                    PlantLink o = layout.Links[li];
                    if (o.AlongX == l.AlongX && o.Line == l.Line && o.Unit == pocket) return false;
                }
                foreach (PlantOpening o in new[] { layout.Exit, layout.FireExit })
                    if (o.Room == id && o.AlongX == l.AlongX && o.Line == l.Line && o.Unit == pocket) return false;
            }
            return true;
        }

        private static void UpdatePlantSites(PlantLayout layout)
        {
            float u = PlantGen.Unit;
            Vector3 min = PlantPoint(layout.MinX * u, 0f, layout.MinZ * u), max = PlantPoint(layout.MaxX * u, 0f, layout.MaxZ * u);
            InteriorSite.Centre = (min + max) / 2f;
            InteriorSite.Radius = (max - min).magnitude / 2f + 6f;
            InteriorSite.SpawnPoints.Clear();
            InteriorSite.AmbushPoints.Clear();
            InteriorSite.Salvage = new (ItemData, int, int)[0]; // plant loot is placed by the builder (SpawnPlantLoot)

            foreach (SiteInfo s in new[] { PlantTierSites[1], PlantTierSites[2], PlantTierSites[3], coldStoreSite, nestSite })
            {
                s.SpawnPoints.Clear();
                s.AmbushPoints.Clear();
            }
            for (int tier = 1; tier <= 3; tier++)
            {
                SiteInfo s = PlantTierSites[tier];
                Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
                foreach (PlantBuild b in plantBuilds)
                {
                    if (b.Room.Tier != tier || !b.Room.IsRoom) continue;
                    lo = Vector3.Min(lo, b.T.position);
                    hi = Vector3.Max(hi, b.T.position);
                    // The lobby stays quiet: you arrive there.
                    if (b.Room.Kind != PlantRoomKind.Lobby && b.Room.Kind != PlantRoomKind.Nest && b.Room.Kind != PlantRoomKind.ColdStore)
                        s.SpawnPoints.AddRange(b.SpawnPoints);
                    if (tier == 2 && b.Room.Kind == PlantRoomKind.PipeHall) s.AmbushPoints.AddRange(b.AmbushPoints);
                    if (tier == 3) s.AmbushPoints.AddRange(b.AmbushPoints);
                }
                if (lo.x == float.MaxValue) continue;
                s.Centre = (lo + hi) / 2f;
                s.Radius = Mathf.Max(10f, new Vector2(hi.x - lo.x, hi.z - lo.z).magnitude / 2f + 8f);
            }
            if (PlantTierSites[3].AmbushPoints.Count == 0)
                foreach (PlantBuild b in plantBuilds)
                    if (b.Room.Tier == 3 && b.Room.IsRoom) PlantTierSites[3].AmbushPoints.Add(b.T.position + new Vector3(b.Hx - 2.2f, 0f, b.Hz - 2.2f));

            foreach (PlantBuild b in plantBuilds)
            {
                SiteInfo s = b.Room.Kind == PlantRoomKind.ColdStore ? coldStoreSite : b.Room.Kind == PlantRoomKind.Nest ? nestSite : null;
                if (s == null || s.SpawnPoints.Count > 0) continue;
                s.Centre = b.T.position;
                s.Radius = Mathf.Max(b.Hx, b.Hz) + 2f;
                s.SpawnPoints.Add(b.T.position);
                if (b.Room.Kind == PlantRoomKind.Nest) s.SpawnPoints.AddRange(b.SpawnPoints);
            }
        }

        /// <summary>Every room must be reachable on the navmesh from the lobby (logged if not).</summary>
        private static int CheckPlantNavmesh(PlantLayout layout)
        {
            if (!NavMesh.SamplePosition(lobbyArrive, out NavMeshHit from, 3f, NavMesh.AllAreas))
            {
                Debug.LogWarning("[Plant] no navmesh at the lobby.");
                return -1;
            }
            int bad = 0;
            var path = new NavMeshPath();
            foreach (PlantBuild b in plantBuilds)
            {
                Vector3 target = b.T.position;
                if (b.Room.Kind != PlantRoomKind.Stairs && b.Room.EntryLink >= 0)
                {
                    PlantLink e = layout.Links[b.Room.EntryLink];
                    Vector3 door = PlantPoint(e.PX, b.Room.Floor, e.PZ);
                    target = door + (b.T.position - door).normalized * 1.5f; // just inside the doorway (the middle may be a vat)
                }
                if (b.Room.Kind == PlantRoomKind.Stairs) target += Outward(b.Room.Dir) * 6f + Vector3.down * PlantGen.TierDrop; // the bottom landing
                if (!NavMesh.SamplePosition(target, out NavMeshHit to, 5f, NavMesh.AllAreas) ||
                    !NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    bad++;
                    Debug.LogWarning($"[Plant] room {b.Room} is not reachable on the navmesh.");
                }
            }
            return bad;
        }

        // =====================================================================
        // Loot (host only): each room's share of the tier split, on its loot points
        // =====================================================================

        private static ItemData PlantItem(PlantLoot l)
        {
            switch (l)
            {
                case PlantLoot.CopperCoil: return Content.CopperCoil;
                case PlantLoot.GaugeCluster: return Content.GaugeCluster;
                case PlantLoot.BatteryPack: return Content.BatteryPack;
                case PlantLoot.TallowBrick: return Content.TallowBrick;
                case PlantLoot.VatValve: return Content.VatValve;
                case PlantLoot.Ledger: return Content.PlantLedger;
                case PlantLoot.NightShiftTags: return Content.NightShiftTags;
                case PlantLoot.ReserveDrum: return Content.ReserveDrum;
                case PlantLoot.GildedCarapace: return Content.GildedCarapace;
                case PlantLoot.GildedGland: return Content.GildedGland;
            }
            return null;
        }

        private static void SpawnPlantLoot(PlantLayout layout)
        {
            foreach (PlantBuild b in plantBuilds)
            {
                int surface = 0, floor = 0;
                var surfaces = b.Spots.FindAll(s => !s.floor);
                var floors = b.Spots.FindAll(s => s.floor);
                foreach (PlantLoot l in b.Room.Loot)
                {
                    ItemData item = PlantItem(l);
                    if (item == null) continue;
                    bool heavy = item.twoHanded || l == PlantLoot.GildedCarapace || l == PlantLoot.GildedGland;
                    Vector3 at;
                    if (heavy && floors.Count > 0) at = floors[floor++ % floors.Count].pos;
                    else if (surfaces.Count > 0) at = surfaces[surface++ % surfaces.Count].pos;
                    else if (floors.Count > 0) at = floors[floor++ % floors.Count].pos;
                    else at = b.T.position + new Vector3(0f, 0.1f, 0f);
                    if (at.y - b.T.position.y < 0.3f && NavMesh.SamplePosition(at, out NavMeshHit hit, 3f, NavMesh.AllAreas)) at = hit.position;
                    WorldItem.Spawn(item, 1, Mathf.RoundToInt(item.sellValue * Networking.Net.LootScale), at + Vector3.up * 0.4f);
                }
            }
        }

        // =====================================================================
        // Doors to the outside
        // =====================================================================

        /// <summary>The outside door of the plant: E takes you to the lobby.</summary>
        private static void BuildPlantDoor(Transform plantRoot)
        {
            var go = new GameObject("PlantDoor");
            go.transform.SetParent(plantRoot, false);
            go.transform.localPosition = new Vector3(0f, 2.75f, -2.25f);
            go.AddComponent<BoxCollider>().size = new Vector3(6f, 5.5f, 0.4f);
            outsideDoor = go.AddComponent<PlantDoor>();
            outsideDoor.ArrivePosition = InteriorOrigin + new Vector3(10f, 0.1f, 0f); // set properly when the interior is built
            outsideDoor.ArriveForward = Vector3.forward;
        }

        /// <summary>
        /// The fire exit's outside end: a steel door on the plant hall's east wall (the back yard, facing the main road and
        /// the Pipe Field). Barred until someone opens it from inside. Part of the interior's root, so it's rebuilt with it.
        /// </summary>
        private static void BuildFireExitOutside()
        {
            if (fireExitInside == null) return;
            Vector3 wall = PlantCentre + new Vector3(11f, 0f, 8f); // the hall is 22 x 14: its east face is at local x = 11
            fireExitOutside = FireExitOutside.Build(interiorRoot, wall, Vector3.right);
            fireExitOutside.Inside = fireExitInside;
            fireExitOutside.ArrivePosition = fireExitArrive;
            fireExitOutside.ArriveForward = fireExitForward;
            fireExitInside.ArrivePosition = wall + Vector3.right * 2.2f + Vector3.up * 0.1f;
            fireExitInside.ArriveForward = Vector3.right;
        }

        /// <summary>Tests: where the lobby puts you, and the plant's rooms (world centre, kind, tier).</summary>
        public static Vector3 PlantLobbyPoint => lobbyArrive;
        public static Vector3 PlantLobbyForward => lobbyForward;

        public static List<(Vector3 centre, PlantRoomKind kind, int tier, Vector3 half)> PlantRooms()
        {
            var list = new List<(Vector3, PlantRoomKind, int, Vector3)>();
            foreach (PlantBuild b in plantBuilds) list.Add((b.T.position, b.Room.Kind, b.Room.Tier, new Vector3(b.Hx, b.H, b.Hz)));
            return list;
        }

        public static int PlantNavmeshFailures() => PlantLayout == null ? -1 : CheckPlantNavmesh(PlantLayout);
    }
}
