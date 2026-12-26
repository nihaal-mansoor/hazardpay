using System;
using System.Collections.Generic;
using System.Text;

// Pure C# on purpose (no UnityEngine): the plant's room graph can be generated and checked headless
// (Editor/PlantCommands.PlantGenTest, or a plain console app). WorldBuilder.Interior.Rooms.cs turns it into geometry.
namespace HazardPay.Core
{
    public enum PlantRoomKind
    {
        Lobby, Office, Lockers, Canteen, Storage,         // Tier 1: Intake (Storage also appears lower down)
        VatHall, Conveyor, PipeHall, Control,              // Tier 2: Rendering floor
        ColdStore, Pressure, Nest,                         // Tier 3: The Deep
        Corridor, Stairs                                   // connectors (not counted as rooms)
    }

    public enum PlantSide { North, East, South, West } // +z, +x, -z, -x

    /// <summary>Loot the generator hands out (values mirror Content.cs; the builder spawns the real items).</summary>
    public enum PlantLoot { CopperCoil, GaugeCluster, BatteryPack, TallowBrick, VatValve, Ledger, NightShiftTags, ReserveDrum, GildedCarapace, GildedGland }

    /// <summary>A room (or corridor, or stairwell) on the plant's 4 m grid.</summary>
    public sealed class PlantRoom
    {
        public int Id;
        public PlantRoomKind Kind;
        /// <summary>1 Intake, 2 Rendering floor, 3 The Deep (a stairwell belongs to the tier at its top).</summary>
        public int Tier;
        /// <summary>Footprint in grid units (4 m): min corner and size.</summary>
        public int X, Z, W, D;
        /// <summary>Floor height in metres (a stairwell: its top landing; it drops 4 m toward <see cref="Dir"/>).</summary>
        public float Floor;
        public float Height;
        /// <summary>Corridors and stairwells: the way through (from the entry to the far end).</summary>
        public PlantSide Dir;
        public bool Critical, Branch;
        /// <summary>A dead end: it always holds a loot closet.</summary>
        public bool Closet;
        /// <summary>Order on the planned critical path (lobby 0), -1 if not on it.</summary>
        public int PathIndex = -1;
        /// <summary>Doorway hops to the nearest exit, and the link to take (-1: this room has an exit door).</summary>
        public int ExitHops = -1, ExitLink = -1;
        public int EntryLink = -1;
        public readonly List<int> Links = new List<int>();
        public int LootPoints;
        public readonly List<PlantLoot> Loot = new List<PlantLoot>();
        /// <summary>Corridors and stairwells: where the next piece attaches.</summary>
        internal PlantGen.Socket Exit;

        public bool IsRoom => Kind != PlantRoomKind.Corridor && Kind != PlantRoomKind.Stairs;
        public float CentreX => (X + W * 0.5f) * PlantGen.Unit;
        public float CentreZ => (Z + D * 0.5f) * PlantGen.Unit;
        public bool Overlaps(int x, int z, int w, int d) => X < x + w && x < X + W && Z < z + d && z < Z + D;

        public override string ToString() => $"#{Id} {Kind} T{Tier} [{X},{Z} {W}x{D}]{(Critical ? " crit" : "")}{(Closet ? " closet" : "")}";
    }

    /// <summary>A 3.2 m doorway between two rooms, in one 4 m grid unit of their shared wall.</summary>
    public sealed class PlantLink
    {
        public int Id, A, B;
        /// <summary>True: the wall runs along x at grid z = Line (the doorway spans x = Unit..Unit+1). False: along z at grid x = Line.</summary>
        public bool AlongX;
        public int Line, Unit;
        public bool Loop;

        public int Other(int room) => room == A ? B : A;
        public float PX => AlongX ? (Unit + 0.5f) * PlantGen.Unit : Line * PlantGen.Unit;
        public float PZ => AlongX ? Line * PlantGen.Unit : (Unit + 0.5f) * PlantGen.Unit;
    }

    /// <summary>A door in an outer wall (the lobby exit, the fire exit).</summary>
    public struct PlantOpening
    {
        public int Room;
        public PlantSide Side;
        public int Line, Unit;
        public bool AlongX => Side == PlantSide.North || Side == PlantSide.South;
        public float PX => AlongX ? (Unit + 0.5f) * PlantGen.Unit : Line * PlantGen.Unit;
        public float PZ => AlongX ? Line * PlantGen.Unit : (Unit + 0.5f) * PlantGen.Unit;
    }

    public sealed class PlantLayout
    {
        public int Seed, Crew, Attempts;
        public bool Fallback;
        public string Failures = "";
        public readonly List<PlantRoom> Rooms = new List<PlantRoom>();
        public readonly List<PlantLink> Links = new List<PlantLink>();
        public PlantOpening Exit = new PlantOpening { Room = -1 }, FireExit = new PlantOpening { Room = -1 };
        public float CriticalMetres, CriticalSeconds;
        public int[] LoopsPerTier = new int[4];

        public PlantRoom Lobby => Rooms[0];
        public PlantRoom Nest => Rooms.Find(r => r.Kind == PlantRoomKind.Nest);
        public int RoomCount { get { int n = 0; foreach (PlantRoom r in Rooms) if (r.IsRoom) n++; return n; } }
        public int Loops => LoopsPerTier[1] + LoopsPerTier[2] + LoopsPerTier[3];

        public int MinX { get { int m = int.MaxValue; foreach (PlantRoom r in Rooms) m = Math.Min(m, r.X); return m; } }
        public int MaxX { get { int m = int.MinValue; foreach (PlantRoom r in Rooms) m = Math.Max(m, r.X + r.W); return m; } }
        public int MinZ { get { int m = int.MaxValue; foreach (PlantRoom r in Rooms) m = Math.Min(m, r.Z); return m; } }
        public int MaxZ { get { int m = int.MinValue; foreach (PlantRoom r in Rooms) m = Math.Max(m, r.Z + r.D); return m; } }

        /// <summary>Total value of the loot handed out, per tier (index 1..3).</summary>
        public int[] TierValue()
        {
            var v = new int[4];
            foreach (PlantRoom r in Rooms)
                foreach (PlantLoot l in r.Loot) v[r.Tier] += PlantGen.Value(l);
            return v;
        }

        /// <summary>Which side of the link's wall this room is on (the side of the room the doorway is in).</summary>
        public static PlantSide SideOf(PlantRoom r, PlantLink l) =>
            l.AlongX ? (r.Z + r.D == l.Line ? PlantSide.North : PlantSide.South) : (r.X + r.W == l.Line ? PlantSide.East : PlantSide.West);

        public string Describe()
        {
            var sb = new StringBuilder();
            int[] v = TierValue();
            sb.AppendLine($"seed {Seed} crew {Crew} attempts {Attempts}{(Fallback ? " FALLBACK" : "")} rooms {RoomCount} loops {Loops} critical {CriticalMetres:0} m / {CriticalSeconds:0.0} s value T1 {v[1]} T2 {v[2]} T3 {v[3]}");
            foreach (PlantRoom r in Rooms) sb.AppendLine("  " + r + $" exitHops {r.ExitHops} loot [{string.Join(",", r.Loot)}]");
            sb.AppendLine($"  exit room {Exit.Room} {Exit.Side}; fire exit room {FireExit.Room} {FireExit.Side}");
            return sb.ToString();
        }
    }

    /// <summary>
    /// Rendering Plant 3, version 2 (docs/DESIGN-V2.md 5.5): a seeded room graph that goes down three tiers.
    /// 1 critical path (lobby -> Intake rooms -> stairs -> Rendering floor -> stairs -> The Deep -> the Nest) with socket
    /// attachment, footprint overlap tests and backtracking; 2 side branches per tier (every dead end gets a loot closet);
    /// 3 loops where same-tier rooms touch; 4 one fire exit on a Tier 2 outer wall; 5 validation with rerolls and a fixed
    /// fallback; 6 exit hops for the EXIT arrows; plus the loot split by tier (5.4).
    /// </summary>
    public static class PlantGen
    {
        public const float Unit = 4f;          // grid cell, metres
        public const float TierDrop = 4f;      // each flight of stairs goes down 4 m
        public const float RunSpeed = 5.5f;    // the default move speed (sprint is stamina-limited), m/s
        public const float MinSeconds = 45f, MaxSeconds = 75f;
        public const int MaxAttempts = 20;

        /// <summary>Sell values used for the tier split (keep in step with Content.cs).</summary>
        public static int Value(PlantLoot l)
        {
            switch (l)
            {
                case PlantLoot.CopperCoil: return 12;
                case PlantLoot.GaugeCluster: return 16;
                case PlantLoot.BatteryPack: return 24;
                case PlantLoot.TallowBrick: return 18;
                case PlantLoot.VatValve: return 90;
                case PlantLoot.Ledger: return 120;
                case PlantLoot.NightShiftTags: return 35;
                case PlantLoot.ReserveDrum: return 160;
                case PlantLoot.GildedCarapace: return 120;
                case PlantLoot.GildedGland: return 350;
            }
            return 0;
        }

        public static int MaxRooms(int crew) => Math.Min(16, 14 + Math.Max(0, crew - 1));

        /// <summary>The plant for this seed: up to 20 tries, then the fixed layout.</summary>
        public static PlantLayout Generate(int seed, int crew = 1)
        {
            var fails = new StringBuilder();
            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                var g = new Gen(seed, attempt, crew);
                PlantLayout layout = g.Build();
                string why = layout == null ? "placement" : Validate(layout, crew);
                if (why == null)
                {
                    layout.Attempts = attempt + 1;
                    layout.Failures = fails.ToString();
                    return layout;
                }
                fails.Append(why).Append(' ');
            }
            PlantLayout fixedLayout = FixedLayout(seed, crew);
            fixedLayout.Attempts = MaxAttempts;
            fixedLayout.Fallback = true;
            fixedLayout.Failures = fails.ToString();
            return fixedLayout;
        }

        /// <summary>Null if the layout passes every rule, otherwise the first rule it breaks.</summary>
        public static string Validate(PlantLayout l, int crew)
        {
            int rooms = l.RoomCount;
            if (rooms < 10 || rooms > MaxRooms(crew)) return "rooms" + rooms;
            var perTier = new int[4];
            foreach (PlantRoom r in l.Rooms) if (r.IsRoom) perTier[r.Tier]++;
            if (perTier[1] < 3 || perTier[2] < 4 || perTier[3] < 2) return "tiers";
            if (l.Nest == null) return "nest";
            foreach (PlantRoom r in l.Rooms) if (r.ExitHops < 0) return "disconnected";
            if (l.FireExit.Room < 0) return "fireexit";
            if (l.CriticalSeconds < MinSeconds) return "short" + (int)l.CriticalSeconds;
            if (l.CriticalSeconds > MaxSeconds) return "long" + (int)l.CriticalSeconds;
            foreach (PlantRoom r in l.Rooms)
            {
                if (!r.IsRoom || r.Kind == PlantRoomKind.Lobby || r.Kind == PlantRoomKind.Nest || r.Links.Count != 1) continue;
                // A dead end: count rooms back to the first junction or critical room.
                int count = 1, prev = r.Id, cur = l.Links[r.Links[0]].Other(r.Id);
                while (!l.Rooms[cur].Critical && l.Rooms[cur].Links.Count == 2)
                {
                    count++;
                    int next = -1;
                    foreach (int li in l.Rooms[cur].Links) if (l.Links[li].Other(cur) != prev) next = l.Links[li].Other(cur);
                    prev = cur;
                    cur = next;
                }
                if (count > 2) return "deadend" + count;
            }
            return null;
        }

        // =====================================================================
        // The generator
        // =====================================================================

        internal struct Socket
        {
            public int Room;
            public PlantSide Side;
            public int Line, Unit;
        }

        private struct Spec
        {
            public PlantRoomKind Kind;
            public int Tier;
            public int Length; // corridors
            public Spec(PlantRoomKind kind, int tier, int length = 0) { Kind = kind; Tier = tier; Length = length; }
        }

        private struct Place
        {
            public int X, Z, W, D;
            public PlantSide Dir;
            public int ExitUnit;
        }

        private sealed class Gen
        {
            private readonly Random rng;
            private readonly PlantLayout layout = new PlantLayout();
            private readonly List<(int x, int z, int w, int d)> reserved = new List<(int, int, int, int)>();
            private int budget = 600;
            private readonly int crew;

            public Gen(int seed, int attempt, int crew)
            {
                rng = new Random(unchecked(seed * 7919 + attempt * 104729 + 17));
                this.crew = crew;
                layout.Seed = seed;
                layout.Crew = crew;
            }

            public Gen(int crew, Random fixedRng)
            {
                rng = fixedRng;
                this.crew = crew;
            }

            internal PlantLayout Layout => layout;

            public PlantLayout Build()
            {
                // 1 Critical path
                PlantRoom lobby = AddLobby(3, rng.Next(3) == 0 ? 3 : 2);
                List<Spec> plan = PlanCritical();
                if (!PlaceChain(plan, 0, lobby)) return null;
                int idx = 0;
                foreach (PlantRoom r in layout.Rooms) { r.Critical = true; r.PathIndex = idx++; }

                // 2 Side branches, until the room target is met
                int target = Math.Min(MaxRooms(crew), 10 + rng.Next(5) + Math.Max(0, crew - 1));
                AddBranches(target);

                Finish(layout, rng);
                return layout;
            }

            // ---- the plan ----

            private List<Spec> PlanCritical()
            {
                var plan = new List<Spec>();
                PlantRoomKind[] t1 = Shuffle(new[] { PlantRoomKind.Office, PlantRoomKind.Lockers, PlantRoomKind.Canteen });
                int n1 = 2 + rng.Next(2);
                for (int i = 0; i < n1; i++)
                {
                    MaybeCorridor(plan, 1, 0.7);
                    plan.Add(new Spec(t1[i], 1));
                }
                MaybeCorridor(plan, 1, 0.6);
                plan.Add(new Spec(PlantRoomKind.Stairs, 1));

                // Tier 2 always has a vat hall and the pipe hall (Pipe Lurkers live there at night).
                var t2 = new List<PlantRoomKind> { PlantRoomKind.VatHall, PlantRoomKind.PipeHall };
                PlantRoomKind[] extra = Shuffle(new[] { PlantRoomKind.Conveyor, PlantRoomKind.Control });
                int n2 = 3 + rng.Next(2);
                for (int i = 0; t2.Count < n2; i++) t2.Add(extra[i]);
                PlantRoomKind[] t2s = Shuffle(t2.ToArray());
                for (int i = 0; i < t2s.Length; i++)
                {
                    if (i > 0) MaybeCorridor(plan, 2, 0.75);
                    plan.Add(new Spec(t2s[i], 2));
                }
                MaybeCorridor(plan, 2, 0.6);
                plan.Add(new Spec(PlantRoomKind.Stairs, 2));

                // Tier 3: the cold store (a Rustback sleeps there), sometimes the pressure room, the Nest last.
                bool pressure = rng.Next(2) == 0;
                if (pressure && rng.Next(2) == 0) plan.Add(new Spec(PlantRoomKind.Pressure, 3));
                plan.Add(new Spec(PlantRoomKind.ColdStore, 3));
                if (pressure && plan[plan.Count - 2].Kind != PlantRoomKind.Pressure) plan.Add(new Spec(PlantRoomKind.Pressure, 3));
                MaybeCorridor(plan, 3, 0.5);
                plan.Add(new Spec(PlantRoomKind.Nest, 3));
                return plan;
            }

            private void MaybeCorridor(List<Spec> plan, int tier, double chance)
            {
                if (rng.NextDouble() < chance) plan.Add(new Spec(PlantRoomKind.Corridor, tier, 2 + rng.Next(4)));
            }

            // ---- placement with backtracking ----

            private bool PlaceChain(List<Spec> plan, int i, PlantRoom prev)
            {
                if (i == plan.Count) return true;
                if (--budget < 0) return false;
                Spec spec = plan[i];
                foreach (Socket s in SocketsFrom(prev, spec))
                {
                    int tries = 0;
                    foreach (Place p in Candidates(s, spec))
                    {
                        if (!Fits(p.X, p.Z, p.W, p.D)) continue;
                        if (tries++ >= 3) break;
                        PlantRoom room = Add(spec, p, s, prev.Floor - (prev.Kind == PlantRoomKind.Stairs ? TierDrop : 0f));
                        if (PlaceChain(plan, i + 1, room)) return true;
                        Undo(room);
                        if (budget < 0) return false;
                    }
                }
                return false;
            }

            private PlantRoom AddLobby(int w, int d)
            {
                var lobby = new PlantRoom { Id = 0, Kind = PlantRoomKind.Lobby, Tier = 1, X = 0, Z = 0, W = w, D = d, Floor = 0f, Height = HeightOf(PlantRoomKind.Lobby, 1) };
                layout.Rooms.Add(lobby);
                // The exit is in the middle of the south wall; keep the ground outside it clear of rooms.
                layout.Exit = new PlantOpening { Room = 0, Side = PlantSide.South, Line = 0, Unit = w / 2 };
                reserved.Add((w / 2 - 1, -3, 3, 3));
                return lobby;
            }

            private PlantRoom Add(Spec spec, Place p, Socket s, float floor)
            {
                var room = new PlantRoom
                {
                    Id = layout.Rooms.Count, Kind = spec.Kind, Tier = spec.Tier, X = p.X, Z = p.Z, W = p.W, D = p.D, Dir = p.Dir,
                    Floor = floor, Height = HeightOf(spec.Kind, spec.Tier)
                };
                layout.Rooms.Add(room);
                Link(s.Room, room.Id, s.Side == PlantSide.North || s.Side == PlantSide.South, s.Line, s.Unit, false);
                room.EntryLink = layout.Links.Count - 1;
                if (spec.Kind == PlantRoomKind.Corridor || spec.Kind == PlantRoomKind.Stairs)
                {
                    int line = p.Dir == PlantSide.North ? p.Z + p.D : p.Dir == PlantSide.South ? p.Z : p.Dir == PlantSide.East ? p.X + p.W : p.X;
                    room.Exit = new Socket { Room = room.Id, Side = p.Dir, Line = line, Unit = p.ExitUnit };
                }
                return room;
            }

            private void Undo(PlantRoom room)
            {
                PlantLink l = layout.Links[layout.Links.Count - 1];
                layout.Rooms[l.A].Links.Remove(l.Id);
                layout.Links.RemoveAt(layout.Links.Count - 1);
                layout.Rooms.RemoveAt(layout.Rooms.Count - 1);
            }

            private void Link(int a, int b, bool alongX, int line, int unit, bool loop)
            {
                var l = new PlantLink { Id = layout.Links.Count, A = a, B = b, AlongX = alongX, Line = line, Unit = unit, Loop = loop };
                layout.Links.Add(l);
                layout.Rooms[a].Links.Add(l.Id);
                layout.Rooms[b].Links.Add(l.Id);
            }

            private bool Fits(int x, int z, int w, int d)
            {
                foreach (PlantRoom r in layout.Rooms) if (r.Overlaps(x, z, w, d)) return false;
                foreach (var (rx, rz, rw, rd) in reserved)
                    if (rx < x + w && x < rx + rw && rz < z + d && z < rz + rd) return false;
                return true;
            }

            /// <summary>Free doorway units of a piece, best first (away from where you came in).</summary>
            private List<Socket> SocketsFrom(PlantRoom prev, Spec next)
            {
                var list = new List<Socket>();
                if (prev.Kind == PlantRoomKind.Corridor || prev.Kind == PlantRoomKind.Stairs)
                {
                    list.Add(prev.Exit);
                    return list;
                }
                if (prev.Kind == PlantRoomKind.Nest) return list;
                PlantLink entry = prev.EntryLink >= 0 ? layout.Links[prev.EntryLink] : null;
                float ex = entry != null ? entry.PX : layout.Exit.PX, ez = entry != null ? entry.PZ : layout.Exit.PZ;
                PlantSide entrySide = entry != null ? PlantLayout.SideOf(prev, entry) : layout.Exit.Side;
                var scored = new List<(Socket s, double score)>();
                foreach (Socket s in FreeSockets(layout, prev))
                {
                    if (s.Side == entrySide) continue; // never back out through the wall you came in by
                    float px = s.Side == PlantSide.North || s.Side == PlantSide.South ? (s.Unit + 0.5f) * Unit : s.Line * Unit;
                    float pz = s.Side == PlantSide.North || s.Side == PlantSide.South ? s.Line * Unit : (s.Unit + 0.5f) * Unit;
                    double dist = Math.Sqrt((px - ex) * (px - ex) + (pz - ez) * (pz - ez));
                    scored.Add((s, dist + rng.NextDouble() * 10.0));
                }
                scored.Sort((a, b) => b.score.CompareTo(a.score));
                foreach (var (s, _) in scored) list.Add(s);
                return list;
            }

            /// <summary>Every way a piece can sit against this socket, shuffled.</summary>
            private List<Place> Candidates(Socket s, Spec spec)
            {
                var list = new List<Place>();
                bool ns = s.Side == PlantSide.North || s.Side == PlantSide.South;
                if (spec.Kind == PlantRoomKind.Corridor || spec.Kind == PlantRoomKind.Stairs)
                {
                    int len = spec.Kind == PlantRoomKind.Stairs ? 4 : spec.Length;
                    int width = spec.Kind == PlantRoomKind.Stairs ? 2 : 1;
                    for (int off = 0; off < width; off++)
                    {
                        int w = ns ? width : len, d = ns ? len : width;
                        int start = s.Unit - off;
                        int x = ns ? start : (s.Side == PlantSide.East ? s.Line : s.Line - w);
                        int z = ns ? (s.Side == PlantSide.North ? s.Line : s.Line - d) : start;
                        int exitUnit = spec.Kind == PlantRoomKind.Stairs ? start + rng.Next(width) : s.Unit;
                        list.Add(new Place { X = x, Z = z, W = w, D = d, Dir = s.Side, ExitUnit = exitUnit });
                    }
                }
                else
                {
                    foreach ((int a, int b) in SizesOf(spec.Kind))
                        for (int turn = 0; turn < 2; turn++)
                        {
                            int w = turn == 0 ? a : b, d = turn == 0 ? b : a;
                            if (a == b && turn == 1) continue;
                            int span = ns ? w : d;
                            for (int off = 0; off < span; off++)
                            {
                                int start = s.Unit - off;
                                int x = ns ? start : (s.Side == PlantSide.East ? s.Line : s.Line - w);
                                int z = ns ? (s.Side == PlantSide.North ? s.Line : s.Line - d) : start;
                                list.Add(new Place { X = x, Z = z, W = w, D = d, Dir = s.Side });
                            }
                        }
                }
                return Shuffle(list);
            }

            // ---- side branches ----

            private void AddBranches(int target)
            {
                // Every tier gets one branch first; then more (up to 2 per tier) while the plant is under its room target.
                var branchesPerTier = new int[4];
                for (int round = 0; round < 2; round++)
                    foreach (int tier in Shuffle(new[] { 1, 2, 3 }))
                    {
                        if (layout.RoomCount >= target && round > 0) continue;
                        if (layout.RoomCount >= MaxRooms(crew)) continue;
                        int length = layout.RoomCount + 2 <= target && rng.Next(3) == 0 ? 2 : 1;
                        if (TryBranch(tier, length)) branchesPerTier[tier]++;
                    }
            }

            private bool TryBranch(int tier, int length)
            {
                var hosts = new List<PlantRoom>();
                foreach (PlantRoom r in layout.Rooms)
                    if (r.Tier == tier && r.IsRoom && r.Kind != PlantRoomKind.Nest && !r.Branch) hosts.Add(r);
                // Every fitting spot, scored: a spot that also touches another room of the tier makes a loop possible.
                var spec = new Spec(BranchKind(tier), tier);
                Socket bestSocket = default;
                Place best = default;
                double bestScore = double.MinValue;
                foreach (PlantRoom host in hosts)
                    foreach (Socket s in FreeSockets(layout, host))
                        foreach (Place p in Candidates(s, spec))
                        {
                            if (!Fits(p.X, p.Z, p.W, p.D)) continue;
                            double score = rng.NextDouble() * 4.0 + (TouchesTier(p, tier, host.Id, host.Floor) ? 6.0 : 0.0);
                            if (score <= bestScore) continue;
                            bestScore = score;
                            best = p;
                            bestSocket = s;
                        }
                if (bestScore == double.MinValue) return false;
                PlantRoom first = Add(spec, best, bestSocket, layout.Rooms[bestSocket.Room].Floor);
                first.Branch = true;
                if (length > 1) TryExtend(first, tier);
                return true;
            }

            private bool TouchesTier(Place p, int tier, int host, float floor)
            {
                foreach (PlantRoom r in layout.Rooms)
                {
                    if (r.Id == host || r.Tier != tier || !r.IsRoom || r.Kind == PlantRoomKind.Nest || Math.Abs(r.Floor - floor) > 0.01f) continue;
                    bool side = (r.X + r.W == p.X || p.X + p.W == r.X) && Math.Min(r.Z + r.D, p.Z + p.D) - Math.Max(r.Z, p.Z) >= 1;
                    bool end = (r.Z + r.D == p.Z || p.Z + p.D == r.Z) && Math.Min(r.X + r.W, p.X + p.W) - Math.Max(r.X, p.X) >= 1;
                    if (side || end) return true;
                }
                return false;
            }

            private void TryExtend(PlantRoom from, int tier)
            {
                var spec = new Spec(BranchKind(tier), tier);
                foreach (Socket s in Shuffle(FreeSockets(layout, from)))
                    foreach (Place p in Candidates(s, spec))
                    {
                        if (!Fits(p.X, p.Z, p.W, p.D)) continue;
                        Add(spec, p, s, from.Floor).Branch = true;
                        return;
                    }
            }

            private PlantRoomKind BranchKind(int tier)
            {
                PlantRoomKind[] pool = tier == 1 ? new[] { PlantRoomKind.Office, PlantRoomKind.Lockers, PlantRoomKind.Canteen, PlantRoomKind.Storage }
                    : tier == 2 ? new[] { PlantRoomKind.Control, PlantRoomKind.Storage, PlantRoomKind.Conveyor }
                    : new[] { PlantRoomKind.Pressure, PlantRoomKind.ColdStore };
                // Prefer a kind the tier doesn't have yet.
                foreach (PlantRoomKind k in Shuffle(pool))
                    if (!layout.Rooms.Exists(r => r.Kind == k && r.Tier == tier)) return k;
                return pool[rng.Next(pool.Length)];
            }

            internal T[] Shuffle<T>(T[] a)
            {
                for (int i = a.Length - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (a[i], a[j]) = (a[j], a[i]);
                }
                return a;
            }

            internal List<T> Shuffle<T>(List<T> a)
            {
                for (int i = a.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (a[i], a[j]) = (a[j], a[i]);
                }
                return a;
            }

            // ---- the fixed fallback ----

            internal PlantRoom Fixed(PlantRoomKind kind, int tier, int x, int z, int w, int d, int from, bool alongX, int line, int unit,
                PlantSide dir = PlantSide.North, int exitUnit = 0, bool branch = false)
            {
                var spec = new Spec(kind, tier);
                var p = new Place { X = x, Z = z, W = w, D = d, Dir = dir, ExitUnit = exitUnit };
                PlantSide side = alongX ? (layout.Rooms[from].Z + layout.Rooms[from].D == line ? PlantSide.North : PlantSide.South)
                    : (layout.Rooms[from].X + layout.Rooms[from].W == line ? PlantSide.East : PlantSide.West);
                PlantRoom prev = layout.Rooms[from];
                PlantRoom room = Add(spec, p, new Socket { Room = from, Side = side, Line = line, Unit = unit },
                    prev.Floor - (prev.Kind == PlantRoomKind.Stairs ? TierDrop : 0f));
                room.Branch = branch;
                return room;
            }

            internal PlantRoom FixedLobby() => AddLobby(3, 2);
        }

        private static IEnumerable<(int, int)> SizesOf(PlantRoomKind k)
        {
            switch (k)
            {
                case PlantRoomKind.Lobby: return new[] { (3, 2), (3, 3) };
                case PlantRoomKind.Office: return new[] { (2, 2), (3, 2) };
                case PlantRoomKind.Lockers: return new[] { (3, 2), (2, 2) };
                case PlantRoomKind.Canteen: return new[] { (3, 2), (3, 3) };
                case PlantRoomKind.Storage: return new[] { (2, 2) };
                case PlantRoomKind.VatHall: return new[] { (4, 3), (4, 4) };
                case PlantRoomKind.Conveyor: return new[] { (4, 3), (3, 3) };
                case PlantRoomKind.PipeHall: return new[] { (4, 2), (4, 3) };
                case PlantRoomKind.Control: return new[] { (2, 2), (3, 2) };
                case PlantRoomKind.ColdStore: return new[] { (3, 3) };
                case PlantRoomKind.Pressure: return new[] { (3, 3), (3, 2) };
                case PlantRoomKind.Nest: return new[] { (4, 4) };
            }
            return new[] { (2, 2) };
        }

        /// <summary>Ceiling height (m): low in the Intake, tall halls with catwalks on the Rendering floor.</summary>
        public static float HeightOf(PlantRoomKind k, int tier)
        {
            switch (k)
            {
                case PlantRoomKind.Lobby: return 4.4f;
                case PlantRoomKind.VatHall: return 7.2f;
                case PlantRoomKind.Conveyor: case PlantRoomKind.PipeHall: return 5.2f;
                case PlantRoomKind.ColdStore: return 4.4f;
                case PlantRoomKind.Pressure: case PlantRoomKind.Nest: return 6f;
                case PlantRoomKind.Corridor: return tier == 1 ? 3.6f : 4.4f;
                case PlantRoomKind.Stairs: return 4.4f;
            }
            return 3.6f;
        }

        /// <summary>The free 4 m doorway units on a room's walls.</summary>
        internal static List<Socket> FreeSockets(PlantLayout layout, PlantRoom r)
        {
            var list = new List<Socket>();
            if (!r.IsRoom) return list;
            foreach (PlantSide side in new[] { PlantSide.North, PlantSide.East, PlantSide.South, PlantSide.West })
            {
                int line = LineOf(r, side);
                bool ns = side == PlantSide.North || side == PlantSide.South;
                int from = ns ? r.X : r.Z, to = from + (ns ? r.W : r.D);
                for (int u = from; u < to; u++)
                {
                    if (Used(layout, r, side, line, u)) continue;
                    list.Add(new Socket { Room = r.Id, Side = side, Line = line, Unit = u });
                }
            }
            return list;
        }

        public static int LineOf(PlantRoom r, PlantSide side) =>
            side == PlantSide.North ? r.Z + r.D : side == PlantSide.South ? r.Z : side == PlantSide.East ? r.X + r.W : r.X;

        private static bool Used(PlantLayout layout, PlantRoom r, PlantSide side, int line, int unit)
        {
            bool ns = side == PlantSide.North || side == PlantSide.South;
            foreach (int li in r.Links)
            {
                PlantLink l = layout.Links[li];
                if (l.AlongX == ns && l.Line == line && l.Unit == unit) return true;
            }
            foreach (PlantOpening o in new[] { layout.Exit, layout.FireExit })
                if (o.Room == r.Id && o.Side == side && o.Line == line && o.Unit == unit) return true;
            return false;
        }

        // =====================================================================
        // Steps 3-6 (shared by the generator and the fixed layout)
        // =====================================================================

        private static void Finish(PlantLayout layout, Random rng)
        {
            layout.FireExit = new PlantOpening { Room = -1 };
            AddLoops(layout, rng);
            foreach (PlantRoom r in layout.Rooms)
                r.Closet = r.IsRoom && r.Kind != PlantRoomKind.Lobby && r.Kind != PlantRoomKind.Nest && r.Links.Count == 1;
            PlaceFireExit(layout);
            ExitHops(layout);
            CriticalPath(layout);
            AssignLoot(layout, rng);
        }

        /// <summary>Step 3: a doorway between same-tier rooms that touch (1-2 per tier), so there's more than one way round.</summary>
        private static void AddLoops(PlantLayout layout, Random rng)
        {
            for (int tier = 1; tier <= 3; tier++)
            {
                var candidates = new List<(PlantRoom a, PlantRoom b, bool alongX, int line, int from, int to)>();
                foreach (PlantRoom a in layout.Rooms)
                foreach (PlantRoom b in layout.Rooms)
                {
                    if (a.Id >= b.Id || a.Tier != tier || b.Tier != tier || !a.IsRoom || !b.IsRoom) continue;
                    if (a.Kind == PlantRoomKind.Nest || b.Kind == PlantRoomKind.Nest || Math.Abs(a.Floor - b.Floor) > 0.01f) continue;
                    if (Linked(layout, a, b)) continue;
                    if (Touch(a, b, out bool alongX, out int line, out int from, out int to)) candidates.Add((a, b, alongX, line, from, to));
                }
                // Shuffle, then open 1 (sometimes 2).
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                }
                int want = 1 + (rng.Next(3) == 0 ? 1 : 0);
                foreach (var c in candidates)
                {
                    if (layout.LoopsPerTier[tier] >= want) break;
                    int unit = (c.from + c.to - 1) / 2;
                    if (Used(layout, c.a, SideFacing(c.a, c.alongX, c.line), c.line, unit) ||
                        Used(layout, c.b, SideFacing(c.b, c.alongX, c.line), c.line, unit)) continue;
                    var l = new PlantLink { Id = layout.Links.Count, A = c.a.Id, B = c.b.Id, AlongX = c.alongX, Line = c.line, Unit = unit, Loop = true };
                    layout.Links.Add(l);
                    c.a.Links.Add(l.Id);
                    c.b.Links.Add(l.Id);
                    layout.LoopsPerTier[tier]++;
                }
            }
        }

        private static PlantSide SideFacing(PlantRoom r, bool alongX, int line) =>
            alongX ? (r.Z + r.D == line ? PlantSide.North : PlantSide.South) : (r.X + r.W == line ? PlantSide.East : PlantSide.West);

        private static bool Linked(PlantLayout layout, PlantRoom a, PlantRoom b)
        {
            foreach (int li in a.Links) if (layout.Links[li].Other(a.Id) == b.Id) return true;
            return false;
        }

        /// <summary>Do two footprints share a wall at least one unit long? (from..to: the shared units)</summary>
        private static bool Touch(PlantRoom a, PlantRoom b, out bool alongX, out int line, out int from, out int to)
        {
            alongX = false;
            line = from = to = 0;
            if (a.X + a.W == b.X || b.X + b.W == a.X)
            {
                from = Math.Max(a.Z, b.Z);
                to = Math.Min(a.Z + a.D, b.Z + b.D);
                line = a.X + a.W == b.X ? b.X : a.X;
                alongX = false;
                return to - from >= 1;
            }
            if (a.Z + a.D == b.Z || b.Z + b.D == a.Z)
            {
                from = Math.Max(a.X, b.X);
                to = Math.Min(a.X + a.W, b.X + b.W);
                line = a.Z + a.D == b.Z ? b.Z : a.Z;
                alongX = true;
                return to - from >= 1;
            }
            return false;
        }

        /// <summary>Step 4: the fire exit, in the deepest Tier 2 room with a wall on the outside of the plant.</summary>
        private static void PlaceFireExit(PlantLayout layout)
        {
            var rooms = layout.Rooms.FindAll(r => r.Tier == 2 && r.IsRoom);
            rooms.Sort((a, b) => (b.Critical ? 100 + b.PathIndex : 0).CompareTo(a.Critical ? 100 + a.PathIndex : 0));
            foreach (PlantRoom r in rooms)
                foreach (Socket s in FreeSockets(layout, r))
                {
                    if (!OuterEdge(layout, s)) continue;
                    // Keep it off the corners, and not next to another doorway on the same wall.
                    bool ns = s.Side == PlantSide.North || s.Side == PlantSide.South;
                    int from = ns ? r.X : r.Z, to = from + (ns ? r.W : r.D);
                    if (s.Unit == from && to - from > 2 || s.Unit == to - 1 && to - from > 2) continue;
                    if (Used(layout, r, s.Side, s.Line, s.Unit - 1) || Used(layout, r, s.Side, s.Line, s.Unit + 1)) continue;
                    layout.FireExit = new PlantOpening { Room = r.Id, Side = s.Side, Line = s.Line, Unit = s.Unit };
                    return;
                }
        }

        /// <summary>Nothing of the plant lies beyond this wall unit (a straight look outward hits no room).</summary>
        private static bool OuterEdge(PlantLayout layout, Socket s)
        {
            foreach (PlantRoom o in layout.Rooms)
            {
                if (o.Id == s.Room) continue;
                switch (s.Side)
                {
                    case PlantSide.North: if (o.X <= s.Unit && s.Unit < o.X + o.W && o.Z >= s.Line) return false; break;
                    case PlantSide.South: if (o.X <= s.Unit && s.Unit < o.X + o.W && o.Z + o.D <= s.Line) return false; break;
                    case PlantSide.East: if (o.Z <= s.Unit && s.Unit < o.Z + o.D && o.X >= s.Line) return false; break;
                    case PlantSide.West: if (o.Z <= s.Unit && s.Unit < o.Z + o.D && o.X + o.W <= s.Line) return false; break;
                }
            }
            return true;
        }

        /// <summary>Step 6: breadth-first hops from the exits (lobby door, fire exit), and which doorway leads there.</summary>
        private static void ExitHops(PlantLayout layout)
        {
            var queue = new Queue<int>();
            foreach (PlantRoom r in layout.Rooms) { r.ExitHops = -1; r.ExitLink = -1; }
            foreach (int start in new[] { layout.Exit.Room, layout.FireExit.Room })
            {
                if (start < 0 || layout.Rooms[start].ExitHops == 0) continue;
                layout.Rooms[start].ExitHops = 0;
                queue.Enqueue(start);
            }
            while (queue.Count > 0)
            {
                PlantRoom r = layout.Rooms[queue.Dequeue()];
                foreach (int li in r.Links)
                {
                    PlantRoom n = layout.Rooms[layout.Links[li].Other(r.Id)];
                    if (n.ExitHops >= 0) continue;
                    n.ExitHops = r.ExitHops + 1;
                    n.ExitLink = li;
                    queue.Enqueue(n.Id);
                }
            }
        }

        /// <summary>The shortest walk from the lobby door to the middle of the Nest (doorway to doorway through each room).</summary>
        private static void CriticalPath(PlantLayout layout)
        {
            // Nodes: every doorway, plus the start (inside the exit) and the goal (the Nest's middle).
            int n = layout.Links.Count + 2, start = n - 2, goal = n - 1;
            var px = new float[n];
            var pz = new float[n];
            for (int i = 0; i < layout.Links.Count; i++) { px[i] = layout.Links[i].PX; pz[i] = layout.Links[i].PZ; }
            px[start] = layout.Exit.PX;
            pz[start] = layout.Exit.PZ + 2f;
            PlantRoom nest = layout.Nest;
            if (nest == null) { layout.CriticalSeconds = 0f; return; }
            px[goal] = nest.CentreX;
            pz[goal] = nest.CentreZ;

            var dist = new float[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) dist[i] = float.MaxValue;
            dist[start] = 0f;
            for (int iter = 0; iter < n; iter++)
            {
                int best = -1;
                for (int i = 0; i < n; i++) if (!done[i] && dist[i] < float.MaxValue && (best < 0 || dist[i] < dist[best])) best = i;
                if (best < 0) break;
                done[best] = true;
                if (best == goal) break;
                // Rooms this node is in.
                foreach (PlantRoom r in layout.Rooms)
                {
                    bool inRoom = best == start ? r.Id == layout.Exit.Room : best != goal && (layout.Links[best].A == r.Id || layout.Links[best].B == r.Id);
                    if (!inRoom) continue;
                    float factor = r.IsRoom ? 1.15f : 1f; // furniture and vats to walk round
                    float extra = r.Kind == PlantRoomKind.Stairs ? 1f : 0f; // the slope is longer than its plan
                    void Relax(int other)
                    {
                        float dx = px[other] - px[best], dz = pz[other] - pz[best];
                        float d = dist[best] + (float)Math.Sqrt(dx * dx + dz * dz) * factor + extra;
                        if (d < dist[other]) dist[other] = d;
                    }
                    foreach (int li in r.Links) if (li != best) Relax(li);
                    if (r.Kind == PlantRoomKind.Nest) Relax(goal);
                }
            }
            layout.CriticalMetres = dist[goal] < float.MaxValue ? dist[goal] : 0f;
            layout.CriticalSeconds = layout.CriticalMetres / RunSpeed;
        }

        /// <summary>
        /// The loot split by tier (5.4): Tier 3 gets the fixed prizes (about half the plant's value), then Tier 1 and 2 are
        /// filled with small salvage to about 30% and 70% of Tier 3's value.
        /// </summary>
        private static void AssignLoot(PlantLayout layout, Random rng)
        {
            foreach (PlantRoom r in layout.Rooms)
            {
                r.Loot.Clear();
                r.LootPoints = LootPointsOf(r.Kind) + (r.Closet ? 2 : 0);
            }
            PlantRoom Find(int tier, params PlantRoomKind[] kinds)
            {
                foreach (PlantRoomKind k in kinds)
                {
                    PlantRoom hit = layout.Rooms.Find(r => r.Tier == tier && r.Kind == k);
                    if (hit != null) return hit;
                }
                return null;
            }

            PlantRoom nest = layout.Nest;
            nest.Loot.Add(PlantLoot.Ledger);
            // Economy (docs/ECONOMY.md, base quota 650): a full clear is about 450 cr, so the extras are chances, not certainties.
            if (rng.Next(4) == 0) nest.Loot.Add(rng.Next(4) == 0 ? PlantLoot.GildedGland : PlantLoot.GildedCarapace);
            if (rng.Next(4) == 0) (Find(3, PlantRoomKind.Pressure, PlantRoomKind.ColdStore) ?? nest).Loot.Add(PlantLoot.ReserveDrum);
            var deep = layout.Rooms.FindAll(r => r.Tier == 3 && r.IsRoom && r.Kind != PlantRoomKind.Nest);
            deep.Sort((a, b) => b.Closet.CompareTo(a.Closet));
            int tags = 1 + rng.Next(2);
            for (int i = 0; i < tags; i++) (deep.Count > 0 ? deep[i % deep.Count] : nest).Loot.Add(PlantLoot.NightShiftTags);

            (Find(2, PlantRoomKind.VatHall, PlantRoomKind.Conveyor, PlantRoomKind.Control) ?? layout.Rooms.Find(r => r.Tier == 2 && r.IsRoom))?.Loot.Add(PlantLoot.VatValve);

            int t3 = 0;
            foreach (PlantRoom r in layout.Rooms) if (r.Tier == 3) foreach (PlantLoot l in r.Loot) t3 += Value(l);
            Fill(layout, rng, 1, (int)Math.Round(t3 * 0.25), new[] { PlantLoot.CopperCoil, PlantLoot.GaugeCluster, PlantLoot.CopperCoil });
            Fill(layout, rng, 2, (int)Math.Round(t3 * 0.60), new[] { PlantLoot.BatteryPack, PlantLoot.TallowBrick, PlantLoot.GaugeCluster });
        }

        private static void Fill(PlantLayout layout, Random rng, int tier, int target, PlantLoot[] pool)
        {
            var rooms = layout.Rooms.FindAll(r => r.Tier == tier && r.IsRoom && r.LootPoints > 0);
            if (rooms.Count == 0) return;
            int value = 0;
            foreach (PlantRoom r in rooms) foreach (PlantLoot l in r.Loot) value += Value(l);
            // Rooms with more loot points get proportionally more; closets first.
            var slots = new List<PlantRoom>();
            foreach (PlantRoom r in rooms) for (int i = 0; i < r.LootPoints; i++) slots.Add(r);
            for (int i = slots.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (slots[i], slots[j]) = (slots[j], slots[i]);
            }
            int k = 0;
            while (value < target && k < 60)
            {
                PlantLoot item = pool[rng.Next(pool.Length)];
                slots[k % slots.Count].Loot.Add(item);
                value += Value(item);
                k++;
            }
        }

        private static int LootPointsOf(PlantRoomKind k)
        {
            switch (k)
            {
                case PlantRoomKind.Lobby: return 1;
                case PlantRoomKind.Office: return 2;
                case PlantRoomKind.Lockers: return 1;
                case PlantRoomKind.Canteen: return 2;
                case PlantRoomKind.Storage: return 2;
                case PlantRoomKind.VatHall: return 2;
                case PlantRoomKind.Conveyor: return 2;
                case PlantRoomKind.PipeHall: return 1;
                case PlantRoomKind.Control: return 2;
                case PlantRoomKind.ColdStore: return 2;
                case PlantRoomKind.Pressure: return 2;
                case PlantRoomKind.Nest: return 2;
            }
            return 0;
        }

        // =====================================================================
        // The fixed fallback (used when 20 seeded tries all fail; logged by the builder)
        // =====================================================================

        public static PlantLayout FixedLayout(int seed, int crew)
        {
            var g = new Gen(crew, new Random(seed));
            PlantLayout l = g.Layout;
            l.Seed = seed;
            l.Crew = crew;
            PlantRoom lobby = g.FixedLobby();                                                                            // [0..3, 0..2]
            PlantRoom ca = g.Fixed(PlantRoomKind.Corridor, 1, 3, 1, 6, 1, lobby.Id, false, 3, 1, PlantSide.East, 1);      // [3..9, 1..2]
            PlantRoom office = g.Fixed(PlantRoomKind.Office, 1, 9, 0, 2, 2, ca.Id, false, 9, 1);                          // [9..11, 0..2]
            PlantRoom cb = g.Fixed(PlantRoomKind.Corridor, 1, 10, 2, 1, 4, office.Id, true, 2, 10, PlantSide.North, 10);  // [10..11, 2..6]
            PlantRoom canteen = g.Fixed(PlantRoomKind.Canteen, 1, 9, 6, 3, 2, cb.Id, true, 6, 10);                       // [9..12, 6..8]
            PlantRoom cc = g.Fixed(PlantRoomKind.Corridor, 1, 12, 7, 6, 1, canteen.Id, false, 12, 7, PlantSide.East, 7);  // [12..18, 7..8]
            PlantRoom lockers = g.Fixed(PlantRoomKind.Lockers, 1, 18, 6, 3, 2, cc.Id, false, 18, 7);                     // [18..21, 6..8]
            PlantRoom s1 = g.Fixed(PlantRoomKind.Stairs, 1, 19, 8, 2, 4, lockers.Id, true, 8, 19, PlantSide.North, 20);  // [19..21, 8..12]
            PlantRoom vat = g.Fixed(PlantRoomKind.VatHall, 2, 18, 12, 4, 3, s1.Id, true, 12, 20);                        // [18..22, 12..15]
            PlantRoom cd = g.Fixed(PlantRoomKind.Corridor, 2, 22, 13, 6, 1, vat.Id, false, 22, 13, PlantSide.East, 13);   // [22..28, 13..14]
            PlantRoom pipes = g.Fixed(PlantRoomKind.PipeHall, 2, 28, 12, 4, 2, cd.Id, false, 28, 13);                    // [28..32, 12..14]
            PlantRoom ce = g.Fixed(PlantRoomKind.Corridor, 2, 30, 14, 1, 5, pipes.Id, true, 14, 30, PlantSide.North, 30); // [30..31, 14..19]
            PlantRoom conveyor = g.Fixed(PlantRoomKind.Conveyor, 2, 29, 19, 3, 3, ce.Id, true, 19, 30);                  // [29..32, 19..22]
            PlantRoom control = g.Fixed(PlantRoomKind.Control, 2, 27, 19, 2, 2, conveyor.Id, false, 29, 20);             // [27..29, 19..21]
            PlantRoom s2 = g.Fixed(PlantRoomKind.Stairs, 2, 27, 21, 2, 4, control.Id, true, 21, 27, PlantSide.North, 28); // [27..29, 21..25]
            PlantRoom cold = g.Fixed(PlantRoomKind.ColdStore, 3, 27, 25, 3, 3, s2.Id, true, 25, 28);                     // [27..30, 25..28]
            PlantRoom cf = g.Fixed(PlantRoomKind.Corridor, 3, 30, 26, 5, 1, cold.Id, false, 30, 26, PlantSide.East, 26);  // [30..35, 26..27]
            g.Fixed(PlantRoomKind.Nest, 3, 35, 24, 4, 4, cf.Id, false, 35, 26);                                          // [35..39, 24..28]
            int i = 0;
            foreach (PlantRoom r in l.Rooms) { r.Critical = true; r.PathIndex = i++; }
            g.Fixed(PlantRoomKind.Storage, 1, 0, 2, 2, 2, lobby.Id, true, 2, 0, branch: true);                            // [0..2, 2..4]
            g.Fixed(PlantRoomKind.Storage, 2, 28, 10, 2, 2, pipes.Id, true, 12, 29, branch: true);                        // [28..30, 10..12]
            g.Fixed(PlantRoomKind.Pressure, 3, 24, 26, 3, 2, cold.Id, false, 27, 26, branch: true);                       // [24..27, 26..28]
            Finish(l, new Random(seed));
            return l;
        }
    }
}
