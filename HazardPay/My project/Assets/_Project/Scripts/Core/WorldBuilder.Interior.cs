using System.Collections.Generic;
using HazardPay.World;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Core
{
    /// <summary>
    /// The inside of Rendering Plant 3 (docs/LEVEL-DESIGN.md, 3.2): a separate indoor level, entered through the
    /// plant's front door. Rebuilt every landing from room tiles on a 4 x 4 grid (a maze with a few loops), so the
    /// layout is new each time but always readable. Rooms: lobby (exit), storage, office, vat hall, conveyor room,
    /// pipe room, and the nest (the deepest room, with the best loot).
    /// It sits far east of the map (x = 300), with its own navmesh, so nothing outside can wander in.
    /// Layout rules as everywhere: upright box collision, props flush against walls or at least 2.5 m clear,
    /// 3.2 m doorways, nothing below head height that you could wedge into.
    /// </summary>
    public static partial class WorldBuilder
    {
        public static readonly Vector3 InteriorOrigin = new Vector3(300f, 0f, 0f);
        private const int GridW = 4, GridH = 4;
        private const float Cell = 12f, WallH = 5f, Door = 3.2f;

        private static Transform interiorRoot;
        private static PlantDoor outsideDoor;
        public static SiteInfo InteriorSite { get; private set; }

        private enum Room { Lobby, Storage, Office, VatHall, Conveyor, Pipes, Nest }

        private static Vector3 CellCentre(int x, int z) => InteriorOrigin + new Vector3(x * Cell, 0f, z * Cell);

        /// <summary>Registers the interior as a site (its rooms are filled in by <see cref="RebuildInterior"/>).</summary>
        private static void RegisterInteriorSite()
        {
            Vector3 centre = InteriorOrigin + new Vector3((GridW - 1) * Cell / 2f, 0f, (GridH - 1) * Cell / 2f);
            InteriorSite = Sites.Add("Inside Plant 3", "It's dark in here. Mind the vats.", centre, Cell * GridW * 0.75f);
            InteriorSite.Day = new[]
            {
                new Resident(Content.Scuttler, 3, pack: true), new Resident(Content.Siphon, 1), new Resident(Content.Rustback, 1)
            };
            InteriorSite.Night = new[]
            {
                new Resident(Content.PipeLurker, 3, ambush: true), new Resident(Content.Scuttler, 3, pack: true, aggressive: true),
                new Resident(Content.Scuttler, 2, aggressive: true)
            };
            InteriorSite.Salvage = new[]
            {
                (Content.CopperCoil, 2, 3), (Content.GaugeCluster, 1, 2), (Content.BatteryPack, 1, 2), (Content.TallowBrick, 2, 3)
            };
        }

        /// <summary>Builds a fresh interior for this landing (call before the spawner fills the sites).</summary>
        public static void RebuildInterior(int seed)
        {
            if (interiorRoot != null) Object.Destroy(interiorRoot.gameObject);
            interiorRoot = new GameObject("PlantInterior").transform;
            interiorRoot.position = InteriorOrigin;
            InteriorSite.SpawnPoints.Clear();
            InteriorSite.AmbushPoints.Clear();
            var rng = new System.Random(seed * 7919 + 17);

            // ---- Layout: a random maze over the grid, plus a few extra openings so it isn't one long corridor ----
            var open = new HashSet<(int, int, int, int)>();
            bool Linked(int ax, int az, int bx, int bz) => open.Contains((ax, az, bx, bz)) || open.Contains((bx, bz, ax, az));
            var visited = new bool[GridW, GridH];
            var stack = new Stack<(int x, int z)>();
            stack.Push((0, 0));
            visited[0, 0] = true;
            (int dx, int dz)[] dirs = { (1, 0), (-1, 0), (0, 1), (0, -1) };
            while (stack.Count > 0)
            {
                var (cx, cz) = stack.Peek();
                var options = new List<(int, int)>();
                foreach (var (dx, dz) in dirs)
                {
                    int nx = cx + dx, nz = cz + dz;
                    if (nx >= 0 && nz >= 0 && nx < GridW && nz < GridH && !visited[nx, nz]) options.Add((nx, nz));
                }
                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }
                var (px, pz) = options[rng.Next(options.Count)];
                open.Add((cx, cz, px, pz));
                visited[px, pz] = true;
                stack.Push((px, pz));
            }
            for (int i = 0; i < 4; i++)
            {
                int x = rng.Next(GridW - 1), z = rng.Next(GridH);
                if (rng.Next(2) == 0) open.Add((x, z, x + 1, z));
                else
                {
                    x = rng.Next(GridW);
                    z = rng.Next(GridH - 1);
                    open.Add((x, z, x, z + 1));
                }
            }

            // Distance from the lobby (breadth-first), to put the nest in the deepest room.
            var depth = new int[GridW, GridH];
            for (int x = 0; x < GridW; x++) for (int z = 0; z < GridH; z++) depth[x, z] = -1;
            var queue = new Queue<(int, int)>();
            queue.Enqueue((0, 0));
            depth[0, 0] = 0;
            (int x, int z) deepest = (0, 0);
            while (queue.Count > 0)
            {
                var (cx, cz) = queue.Dequeue();
                if (depth[cx, cz] > depth[deepest.x, deepest.z]) deepest = (cx, cz);
                foreach (var (dx, dz) in dirs)
                {
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < 0 || nz < 0 || nx >= GridW || nz >= GridH || depth[nx, nz] >= 0 || !Linked(cx, cz, nx, nz)) continue;
                    depth[nx, nz] = depth[cx, cz] + 1;
                    queue.Enqueue((nx, nz));
                }
            }

            // ---- Rooms ----
            for (int x = 0; x < GridW; x++)
            for (int z = 0; z < GridH; z++)
            {
                int links = 0;
                foreach (var (dx, dz) in dirs) if (Linked(x, z, x + dx, z + dz)) links++;
                Room type = x == 0 && z == 0 ? Room.Lobby
                    : (x, z) == deepest ? Room.Nest
                    : links == 1 ? (rng.Next(2) == 0 ? Room.Storage : Room.Office)
                    : links >= 3 ? (rng.Next(2) == 0 ? Room.VatHall : Room.Conveyor)
                    : (rng.Next(3) == 0 ? Room.Storage : Room.Pipes);

                bool n = Linked(x, z, x, z + 1), s = Linked(x, z, x, z - 1), e = Linked(x, z, x + 1, z), w = Linked(x, z, x - 1, z);
                BuildCell(x, z, type, n, s, e, w, rng);
            }

            Physics.SyncTransforms();
            var surface = interiorRoot.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            // The ledger waits in the nest.
            Vector3 nest = CellCentre(deepest.x, deepest.z);
            if (NavMesh.SamplePosition(nest + new Vector3(1.5f, 0f, 1.5f), out NavMeshHit hit, 4f, NavMesh.AllAreas))
                WorldItem.Spawn(Content.PlantLedger, 1, Content.PlantLedger.sellValue, hit.position + Vector3.up * 0.4f);
        }

        private static void BuildCell(int x, int z, Room type, bool n, bool s, bool e, bool w, System.Random rng)
        {
            Vector3 c = CellCentre(x, z);
            Transform cell = new GameObject($"Room_{x}_{z}_{type}").transform;
            cell.SetParent(interiorRoot, false);
            cell.position = c;

            Color concrete = new Color(0.34f, 0.33f, 0.32f), wall = new Color(0.4f, 0.41f, 0.43f);
            using (PropKit.Use(Surface.Grime))
            {
                Box(cell, "Floor", new Vector3(0f, -0.1f, 0f), new Vector3(Cell, 0.2f, Cell), concrete);
                Box(cell, "Ceiling", new Vector3(0f, WallH + 0.1f, 0f), new Vector3(Cell, 0.2f, Cell), concrete * 0.7f);
            }
            using (PropKit.Use(Surface.Metal))
            {
                // Each cell owns its south and west walls; the outer north and east walls close the grid.
                Wall(cell, new Vector3(0f, 0f, -Cell / 2f), true, s || (x == 0 && z == 0), wall);
                Wall(cell, new Vector3(-Cell / 2f, 0f, 0f), false, w, wall);
                if (z == GridH - 1) Wall(cell, new Vector3(0f, 0f, Cell / 2f), true, false, wall);
                if (x == GridW - 1) Wall(cell, new Vector3(Cell / 2f, 0f, 0f), false, false, wall);
            }

            // A strip of hazard paint along the floor through every doorway (wayfinding).
            using (PropKit.Use(Surface.Painted))
            {
                if (n) PropKit.Block(cell, new Vector3(0f, 0.01f, Cell / 4f), new Vector3(0.3f, 0.02f, Cell / 2f), PropKit.HazardYellow * 0.7f);
                if (s) PropKit.Block(cell, new Vector3(0f, 0.01f, -Cell / 4f), new Vector3(0.3f, 0.02f, Cell / 2f), PropKit.HazardYellow * 0.7f);
                if (e) PropKit.Block(cell, new Vector3(Cell / 4f, 0.01f, 0f), new Vector3(Cell / 2f, 0.02f, 0.3f), PropKit.HazardYellow * 0.7f);
                if (w) PropKit.Block(cell, new Vector3(-Cell / 4f, 0.01f, 0f), new Vector3(Cell / 2f, 0.02f, 0.3f), PropKit.HazardYellow * 0.7f);
            }

            // Light: one lamp per room, some flickering; the nest gets a sick red glow.
            Color lampColour = type == Room.Nest ? new Color(1f, 0.35f, 0.25f) : type == Room.VatHall ? new Color(1f, 0.85f, 0.5f) : new Color(0.85f, 0.95f, 0.75f);
            PropKit.Block(cell, new Vector3(0f, WallH - 0.08f, 0f), new Vector3(1.2f, 0.08f, 0.4f), lampColour, default, true);
            Light lamp = PointLight(cell, new Vector3(0f, WallH - 0.6f, 0f), lampColour, 15f, type == Room.Nest ? 4f : 5.5f);
            if (rng.NextDouble() < 0.3)
            {
                var flicker = cell.gameObject.AddComponent<Blinker>();
                flicker.Lamp = lamp;
                flicker.Period = (float)(0.2 + rng.NextDouble() * 2.5);
                flicker.OnFraction = 0.85f;
            }

            InteriorSite.SpawnPoints.Add(c + new Vector3(rng.Next(-2, 3), 0f, rng.Next(-2, 3)));
            DressRoom(cell, type, n, s, e, w, rng);
        }

        /// <summary>A wall along x (alongX) or z, centred at local, with a doorway in the middle if open.</summary>
        private static void Wall(Transform cell, Vector3 local, bool alongX, bool open, Color colour)
        {
            const float t = 0.4f;
            if (!open)
            {
                Box(cell, "Wall", local + new Vector3(0f, WallH / 2f, 0f), alongX ? new Vector3(Cell, WallH, t) : new Vector3(t, WallH, Cell), colour);
                return;
            }
            float seg = (Cell - Door) / 2f;
            float offset = Door / 2f + seg / 2f;
            Vector3 a = alongX ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset);
            Vector3 segSize = alongX ? new Vector3(seg, WallH, t) : new Vector3(t, WallH, seg);
            Box(cell, "Wall", local + a + new Vector3(0f, WallH / 2f, 0f), segSize, colour);
            Box(cell, "Wall", local - a + new Vector3(0f, WallH / 2f, 0f), segSize, colour);
            float lintel = WallH - 3f;
            Box(cell, "Lintel", local + new Vector3(0f, 3f + lintel / 2f, 0f), alongX ? new Vector3(Door, lintel, t) : new Vector3(t, lintel, Door), colour * 0.85f);
            // Hazard-striped door frame.
            using (PropKit.Use(Surface.Painted))
            {
                Vector3 side = alongX ? new Vector3(Door / 2f, 0f, 0f) : new Vector3(0f, 0f, Door / 2f);
                Vector3 post = alongX ? new Vector3(0.12f, 3f, t + 0.06f) : new Vector3(t + 0.06f, 3f, 0.12f);
                PropKit.Block(cell, local + side + new Vector3(0f, 1.5f, 0f), post, PropKit.HazardYellow * 0.8f);
                PropKit.Block(cell, local - side + new Vector3(0f, 1.5f, 0f), post, PropKit.HazardYellow * 0.8f);
            }
        }

        private static void DressRoom(Transform cell, Room type, bool n, bool s, bool e, bool w, System.Random rng)
        {
            Vector3 c = cell.position;
            const float h = Cell / 2f - 0.2f; // inner face of the walls
            switch (type)
            {
                case Room.Lobby:
                {
                    // Reception desk against the west wall, the exit door in the south wall, the company's welcome.
                    using (PropKit.Use(Surface.Wood)) Box(cell, "Desk", new Vector3(-h + 0.6f, 0.55f, 2f), new Vector3(1.2f, 1.1f, 3.4f), PropKit.Wood);
                    SignPlate(cell, $"{Names.CorpUpper}\nRENDERING PLANT 3\nTHANK YOU FOR YOUR SACRIFICE", new Vector3(0f, 4.0f, h - 0.02f),
                        Vector3.zero, 3.6f, 1.2f, new Color(0.86f, 0.8f, 0.66f), PropKit.CompanyOrange * 0.8f);
                    // Exit: a door in the south wall's doorway, back to the outside.
                    var exit = new GameObject("ExitDoor").transform;
                    exit.SetParent(cell, false);
                    exit.localPosition = new Vector3(0f, 1.5f, -Cell / 2f);
                    exit.gameObject.AddComponent<BoxCollider>().size = new Vector3(Door, 3f, 0.5f);
                    using (PropKit.Use(Surface.Painted)) PropKit.Block(exit, Vector3.zero, new Vector3(Door, 3f, 0.3f), Warning * 0.85f);
                    PropKit.Block(exit, new Vector3(0f, 1.75f, 0.2f), new Vector3(1.2f, 0.3f, 0.05f), new Color(0.2f, 1f, 0.4f), default, true);
                    SignPlate(cell, "EXIT", new Vector3(0f, 3.4f, -Cell / 2f + 0.23f), new Vector3(0f, 180f, 0f), 1.2f, 0.35f, new Color(0.15f, 0.55f, 0.25f), Color.white);
                    var door = exit.gameObject.AddComponent<PlantDoor>();
                    door.Title = "Exit";
                    door.Details = "Back out to Dross";
                    door.ActionText = "E: Go outside";
                    Vector3 outside = PlantCentre + new Vector3(0f, 0.1f, -4.5f);
                    door.ArrivePosition = outside;
                    door.ArriveForward = Vector3.back;
                    break;
                }
                case Room.Storage:
                    // Shelving flush against the walls that have no doorway; crates on the shelves; salvage in front.
                    foreach (var (open, pos, size) in new[]
                             {
                                 (n, new Vector3(0f, 1.2f, h - 0.6f), new Vector3(Cell - 4.6f, 2.4f, 1.2f)),
                                 (s, new Vector3(0f, 1.2f, -h + 0.6f), new Vector3(Cell - 4.6f, 2.4f, 1.2f)),
                                 (e, new Vector3(h - 0.6f, 1.2f, 0f), new Vector3(1.2f, 2.4f, Cell - 4.6f)),
                                 (w, new Vector3(-h + 0.6f, 1.2f, 0f), new Vector3(1.2f, 2.4f, Cell - 4.6f))
                             })
                    {
                        if (open) continue;
                        using (PropKit.Use(Surface.Metal)) Box(cell, "Shelf", pos, size, PropKit.DarkSteel);
                        using (PropKit.Use(Surface.Wood))
                            for (int i = -1; i <= 1; i++)
                            {
                                Vector3 along = size.x > size.z ? new Vector3(i * 2.2f, 0f, 0f) : new Vector3(0f, 0f, i * 2.2f);
                                PropKit.Block(cell, pos + along + new Vector3(0f, 1.55f, 0f), new Vector3(0.9f, 0.7f, 0.9f), PropKit.Wood * (0.8f + (float)rng.NextDouble() * 0.3f));
                            }
                        InteriorSite.SpawnPoints.Add(c + pos * 0.6f);
                    }
                    break;
                case Room.Office:
                    // Desks and a locker row flush against closed walls, papers on the floor.
                    if (!n) using (PropKit.Use(Surface.Wood)) Box(cell, "Desk", new Vector3(-2f, 0.55f, h - 0.5f), new Vector3(2.6f, 1.1f, 1f), PropKit.Wood);
                    if (!s) using (PropKit.Use(Surface.Wood)) Box(cell, "Desk", new Vector3(2f, 0.55f, -h + 0.5f), new Vector3(2.6f, 1.1f, 1f), PropKit.Wood);
                    if (!e) using (PropKit.Use(Surface.Painted)) Box(cell, "Lockers", new Vector3(h - 0.3f, 1f, -2.5f), new Vector3(0.6f, 2f, 3.6f), PropKit.FadedTeal);
                    if (!w) SignPlate(cell, "QUOTAS ARE\nNOT OPTIONAL", new Vector3(-h + 0.02f, 2.4f, 0f), new Vector3(0f, -90f, 0f), 1.3f, 0.9f,
                        new Color(0.86f, 0.8f, 0.66f), new Color(0.6f, 0.12f, 0.08f));
                    using (PropKit.Use(Surface.Clean))
                        for (int i = 0; i < 6; i++)
                            PropKit.Block(cell, new Vector3((float)rng.NextDouble() * 6f - 3f, 0.02f, (float)rng.NextDouble() * 6f - 3f), new Vector3(0.3f, 0.01f, 0.4f),
                                new Color(0.85f, 0.83f, 0.78f), new Vector3(0f, (float)rng.NextDouble() * 360f, 0f));
                    break;
                case Room.VatHall:
                    // A rendering vat in the middle (4.4 m clear to every wall), a glowing tallow spill.
                    PropKit.RenderVat(cell, Vector3.zero, (float)rng.NextDouble() * 360f);
                    PropKit.Piece(cell, LowPoly.Prism(9), new Vector3(2.5f, 0.02f, -2.8f), new Vector3(3.5f, 0.02f, 2.4f), new Color(1f, 0.75f, 0.3f),
                        new Vector3(0f, 30f, 0f)).GetComponent<Renderer>().sharedMaterial = pal.Get(new Color(0.8f, 0.55f, 0.2f), true, 0.5f); // tallow spill
                    InteriorSite.AmbushPoints.Add(c + new Vector3(3.2f, 0f, 3.2f));
                    InteriorSite.AmbushPoints.Add(c + new Vector3(-3.2f, 0f, -3.2f));
                    break;
                case Room.Conveyor:
                {
                    // A conveyor line through the middle (2.5 m+ clear of the walls) with tallow bricks riding it.
                    bool alongX = !(e && w) || rng.Next(2) == 0;
                    Vector3 size = alongX ? new Vector3(7f, 1.2f, 1.4f) : new Vector3(1.4f, 1.2f, 7f);
                    using (PropKit.Use(Surface.Metal)) Box(cell, "Conveyor", new Vector3(0f, 0.6f, 0f), size, PropKit.DarkSteel);
                    PropKit.Block(cell, new Vector3(0f, 1.22f, 0f), alongX ? new Vector3(7f, 0.04f, 1.2f) : new Vector3(1.2f, 0.04f, 7f), PropKit.Rubber);
                    using (PropKit.Use(Surface.Grime))
                        for (int i = -2; i <= 2; i++)
                            PropKit.Block(cell, (alongX ? new Vector3(i * 1.4f, 1.4f, 0f) : new Vector3(0f, 1.4f, i * 1.4f)), new Vector3(0.6f, 0.3f, 0.4f),
                                new Color(0.86f, 0.8f, 0.58f));
                    break;
                }
                case Room.Pipes:
                    // Big pipes along the closed walls (flush), steam lamps; Lurkers like it here at night.
                    using (PropKit.Use(Surface.Metal))
                    {
                        if (!n) Box(cell, "Pipe", new Vector3(0f, 1.2f, h - 0.75f), new Vector3(Cell - 4.6f, 2.4f, 1.5f), DarkSteel);
                        if (!s) Box(cell, "Pipe", new Vector3(0f, 1.2f, -h + 0.75f), new Vector3(Cell - 4.6f, 2.4f, 1.5f), DarkSteel);
                        if (!e) Box(cell, "Pipe", new Vector3(h - 0.75f, 1.2f, 0f), new Vector3(1.5f, 2.4f, Cell - 4.6f), DarkSteel);
                        if (!w) Box(cell, "Pipe", new Vector3(-h + 0.75f, 1.2f, 0f), new Vector3(1.5f, 2.4f, Cell - 4.6f), DarkSteel);
                    }
                    PropKit.Piece(cell, LowPoly.Prism(8), new Vector3(0f, WallH - 0.5f, 0f), new Vector3(0.5f, Cell, 0.5f), PropKit.Rust, new Vector3(90f, 0f, 0f));
                    InteriorSite.AmbushPoints.Add(c + new Vector3(2.5f, 0f, 2.5f));
                    break;
                case Room.Nest:
                    // The deepest room: the Scuttlers have moved in. Eggs, shed shells, red light; the ledger is here.
                    Nest(cell, new Vector3(-2f, 0f, -1.5f), rng);
                    Nest(cell, new Vector3(2.5f, 0f, 2f), rng);
                    PropKit.Bones(cell, new Vector3(0f, 0f, 3f), rng, 5);
                    InteriorSite.SpawnPoints.Add(c);
                    InteriorSite.AmbushPoints.Add(c + new Vector3(-3.5f, 0f, 3.5f));
                    break;
            }
        }

        /// <summary>The outside door of the plant: E takes you to the lobby.</summary>
        private static void BuildPlantDoor(Transform plantRoot)
        {
            var go = new GameObject("PlantDoor");
            go.transform.SetParent(plantRoot, false);
            go.transform.localPosition = new Vector3(0f, 2.75f, -2.25f);
            go.AddComponent<BoxCollider>().size = new Vector3(6f, 5.5f, 0.4f);
            outsideDoor = go.AddComponent<PlantDoor>();
            outsideDoor.ArrivePosition = CellCentre(0, 0) + new Vector3(0f, 0.1f, -3.5f);
            outsideDoor.ArriveForward = Vector3.forward;
        }
    }
}
