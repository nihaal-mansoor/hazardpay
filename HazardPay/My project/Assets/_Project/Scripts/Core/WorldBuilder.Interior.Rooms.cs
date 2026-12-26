using System;
using System.Collections.Generic;
using System.Linq;
using HazardPay.World;
using Unity.AI.Navigation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HazardPay.Core
{
    /// <summary>
    /// A spot kept free in a plant room for a story vignette (WORLD-BIBLE 4.6), to be filled later with Blender props.
    /// Position is on the floor (OnWall: the foot of the wall, the prop's back against it); Rotation faces into the room.
    /// </summary>
    public struct PlantVignetteAnchor
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public int Tier;
        public PlantRoomKind Room;
        public bool OnWall;
        /// <summary>Free footprint (width along the wall x depth), metres.</summary>
        public Vector2 Size;
    }

    /// <summary>
    /// Rendering Plant 3 v2, the room kit (docs/DESIGN-V2.md 5.5): turns a <see cref="PlantLayout"/> into geometry.
    /// Every room is a shell (floor, walls 0.2 m thick inside its own footprint, so neighbours stand back to back; 3.2 m
    /// doorways with lintels; a ceiling the navmesh ignores), lit by its tier, then furnished by kind. Furniture is placed
    /// through one rule check: flush (3 cm) against walls and other props, or at least 2.5 m clear; never in front of a
    /// doorway; solid boxes are at least 1.1 m tall (nothing to snag on between 0.35 and 1.1 m).
    /// </summary>
    public static partial class WorldBuilder
    {
        private const float PlantWallT = 0.2f, PlantDoorW = 3.2f, PlantDoorH = 3.0f, PlantFlush = 0.03f, PlantClear = 2.5f;

        private static readonly Color[] TierStripe =
        {
            Color.white, PropKit.HazardYellow * 0.85f, new Color(0.2f, 0.7f, 0.66f), new Color(0.82f, 0.8f, 0.74f)
        };
        private static readonly Color[] TierWall =
        {
            Color.white, new Color(0.43f, 0.44f, 0.42f), new Color(0.38f, 0.34f, 0.32f), new Color(0.33f, 0.36f, 0.4f)
        };
        private static readonly Color Sodium = new Color(1f, 0.7f, 0.36f);
        private static readonly Color EmergencyRed = new Color(1f, 0.2f, 0.12f);
        private static readonly Color ColdBlue = new Color(0.45f, 0.62f, 1f);
        private static readonly Color Candle = new Color(1f, 0.6f, 0.28f);
        private static readonly Color ExitGreen = new Color(0.15f, 0.62f, 0.28f);

        /// <summary>A rectangle on the floor, room-local metres.</summary>
        private struct PRect
        {
            public float X0, Z0, X1, Z1;
            public PRect(float x0, float z0, float x1, float z1) { X0 = x0; Z0 = z0; X1 = x1; Z1 = z1; }
            public static PRect Around(float cx, float cz, float w, float d) => new PRect(cx - w / 2f, cz - d / 2f, cx + w / 2f, cz + d / 2f);
            public bool Overlaps(PRect o) => X0 < o.X1 - 0.001f && o.X0 < X1 - 0.001f && Z0 < o.Z1 - 0.001f && o.Z0 < Z1 - 0.001f;
            public float Gap(PRect o)
            {
                float dx = Mathf.Max(0f, Mathf.Max(o.X0 - X1, X0 - o.X1));
                float dz = Mathf.Max(0f, Mathf.Max(o.Z0 - Z1, Z0 - o.Z1));
                return Mathf.Sqrt(dx * dx + dz * dz);
            }
        }

        private struct POpening
        {
            public PlantSide Side;
            public float Along;   // room-local, along the wall
            public float Base;    // floor of the opening, relative to the room floor (a stairwell's bottom door: -4)
            public int Link;      // -1: exit or fire exit
            public bool Exit, Fire;
        }

        /// <summary>One room while it's being built.</summary>
        private sealed class PlantBuild
        {
            public PlantRoom Room;
            public Transform T;
            public float Hx, Hz, H;
            public System.Random Rng;
            public readonly List<POpening> Openings = new List<POpening>();
            public readonly List<PRect> Solids = new List<PRect>();
            public readonly List<PRect> Keep = new List<PRect>();
            /// <summary>Where loot goes (world), and whether it's a floor spot (heavy items).</summary>
            public readonly List<(Vector3 pos, bool floor)> Spots = new List<(Vector3, bool)>();
            public readonly List<Vector3> SpawnPoints = new List<Vector3>();
            public readonly List<Vector3> AmbushPoints = new List<Vector3>();
            public readonly List<(PlantSide s, float a0, float a1, float y0, float y1)> WallUsed = new List<(PlantSide, float, float, float, float)>();
            public float Ix => Hx - PlantWallT;
            public float Iz => Hz - PlantWallT;
            public int Tier => Room.Tier;
        }

        private static readonly List<PlantBuild> plantBuilds = new List<PlantBuild>();
        public static readonly List<PlantVignetteAnchor> PlantVignettes = new List<PlantVignetteAnchor>();
        private static Vector3 plantBase;

        private static Vector3 PlantPoint(float gx, float y, float gz) => plantBase + new Vector3(gx, y, gz);

        // =====================================================================
        // Shell
        // =====================================================================

        private static PlantBuild BuildPlantRoom(PlantLayout layout, PlantRoom r, int seed)
        {
            var b = new PlantBuild
            {
                Room = r, Hx = r.W * PlantGen.Unit / 2f, Hz = r.D * PlantGen.Unit / 2f, H = r.Height,
                Rng = new System.Random(seed * 31 + r.Id * 977 + 5)
            };
            b.T = new GameObject($"P{r.Id}_{r.Kind}_T{r.Tier}").transform;
            b.T.SetParent(interiorRoot, false);
            b.T.position = PlantPoint(r.CentreX, r.Floor, r.CentreZ);

            foreach (int li in r.Links)
            {
                PlantLink l = layout.Links[li];
                PlantSide side = PlantLayout.SideOf(r, l);
                float along = l.AlongX ? l.PX - r.CentreX : l.PZ - r.CentreZ;
                float baseY = r.Kind == PlantRoomKind.Stairs && li != r.EntryLink ? -PlantGen.TierDrop : 0f;
                b.Openings.Add(new POpening { Side = side, Along = along, Base = baseY, Link = li });
            }
            if (layout.Exit.Room == r.Id) b.Openings.Add(Opening(r, layout.Exit, exit: true));
            if (layout.FireExit.Room == r.Id) b.Openings.Add(Opening(r, layout.FireExit, fire: true));

            // Doorways stay clear: nothing within 2.4 m of the opening (4.4 m wide; 6.8 m for the fire exit's door leaves).
            foreach (POpening o in b.Openings)
            {
                if (o.Base < -0.01f) continue;
                float half = o.Fire ? 3.4f : PlantDoorW / 2f + 0.6f;
                b.Keep.Add(WallRect(b, o.Side, o.Along, half * 2f, 2.4f));
            }

            float wallBottom = r.Kind == PlantRoomKind.Stairs ? -PlantGen.TierDrop : 0f;
            Color wall = TierWall[r.Tier];
            using (PropKit.Use(Surface.Grime))
            {
                Box(b.T, "Floor", new Vector3(0f, wallBottom - 0.1f, 0f), new Vector3(b.Hx * 2f, 0.2f, b.Hz * 2f), new Color(0.3f, 0.29f, 0.28f) * (r.Tier == 3 ? 0.85f : 1f));
                GameObject ceiling = Box(b.T, "Ceiling", new Vector3(0f, b.H + 0.1f, 0f), new Vector3(b.Hx * 2f, 0.2f, b.Hz * 2f), new Color(0.24f, 0.24f, 0.24f));
                ceiling.AddComponent<NavMeshModifier>().ignoreFromBuild = true; // no navmesh on the roofs
            }
            using (PropKit.Use(r.Tier == 1 ? Surface.Painted : Surface.Metal))
                foreach (PlantSide s in new[] { PlantSide.North, PlantSide.South, PlantSide.East, PlantSide.West })
                    BuildPlantWall(b, s, wallBottom, wall);

            if (r.Kind == PlantRoomKind.Stairs) BuildStairs(b);
            else PlantStripes(b);
            return b;
        }

        private static POpening Opening(PlantRoom r, PlantOpening o, bool exit = false, bool fire = false) => new POpening
        {
            Side = o.Side, Along = o.AlongX ? o.PX - r.CentreX : o.PZ - r.CentreZ, Base = 0f, Link = -1, Exit = exit, Fire = fire
        };

        private static bool IsNS(PlantSide s) => s == PlantSide.North || s == PlantSide.South;

        /// <summary>Outward normal of a wall, room-local.</summary>
        private static Vector3 Outward(PlantSide s) =>
            s == PlantSide.North ? Vector3.forward : s == PlantSide.South ? Vector3.back : s == PlantSide.East ? Vector3.right : Vector3.left;

        /// <summary>Yaw that turns a prop's front (+Z) to face into the room from this wall.</summary>
        private static float FacingYaw(PlantSide s) =>
            s == PlantSide.North ? 180f : s == PlantSide.South ? 0f : s == PlantSide.East ? -90f : 90f;

        /// <summary>A rectangle against the inside of a wall: `length` along it, `depth` into the room, 3 cm off the wall.</summary>
        private static PRect WallRect(PlantBuild b, PlantSide s, float along, float length, float depth)
        {
            float gap = PlantFlush;
            switch (s)
            {
                case PlantSide.North: return new PRect(along - length / 2f, b.Iz - gap - depth, along + length / 2f, b.Iz - gap);
                case PlantSide.South: return new PRect(along - length / 2f, -b.Iz + gap, along + length / 2f, -b.Iz + gap + depth);
                case PlantSide.East: return new PRect(b.Ix - gap - depth, along - length / 2f, b.Ix - gap, along + length / 2f);
                default: return new PRect(-b.Ix + gap, along - length / 2f, -b.Ix + gap + depth, along + length / 2f);
            }
        }

        private static void BuildPlantWall(PlantBuild b, PlantSide s, float bottom, Color colour)
        {
            bool ns = IsNS(s);
            float run = ns ? b.Hx : b.Iz; // N/S walls run the full length; E/W walls fit between them
            float line = ns ? (s == PlantSide.North ? b.Hz - PlantWallT / 2f : -b.Hz + PlantWallT / 2f)
                            : (s == PlantSide.East ? b.Hx - PlantWallT / 2f : -b.Hx + PlantWallT / 2f);
            var openings = b.Openings.FindAll(o => o.Side == s);
            openings.Sort((x, y) => x.Along.CompareTo(y.Along));

            Vector3 At(float along, float y) => ns ? new Vector3(along, y, line) : new Vector3(line, y, along);
            Vector3 Size(float length, float height) => ns ? new Vector3(length, height, PlantWallT) : new Vector3(PlantWallT, height, length);

            float cursor = -run;
            foreach (POpening o in openings)
            {
                float a0 = o.Along - PlantDoorW / 2f, a1 = o.Along + PlantDoorW / 2f;
                if (a0 > cursor + 0.001f) Box(b.T, "Wall", At((cursor + a0) / 2f, (bottom + b.H) / 2f), Size(a0 - cursor, b.H - bottom), colour);
                float top = o.Base + PlantDoorH;
                if (b.H - top > 0.01f) Box(b.T, "Lintel", At(o.Along, (top + b.H) / 2f), Size(PlantDoorW, b.H - top), colour * 0.88f);
                if (o.Base - bottom > 0.01f) Box(b.T, "Sill", At(o.Along, (bottom + o.Base) / 2f), Size(PlantDoorW, o.Base - bottom), colour * 0.88f);
                cursor = a1;
            }
            if (run > cursor + 0.001f) Box(b.T, "Wall", At((cursor + run) / 2f, (bottom + b.H) / 2f), Size(run - cursor, b.H - bottom), colour);
        }

        /// <summary>A strip of the tier's colour on the floor from every doorway in toward the middle (N/S and E/W strips at different heights).</summary>
        private static void PlantStripes(PlantBuild b)
        {
            Color c = TierStripe[b.Tier] * 0.75f;
            using (PropKit.Use(Surface.Painted))
                foreach (POpening o in b.Openings)
                {
                    if (o.Fire) continue;
                    bool ns = IsNS(o.Side);
                    float len = ns ? b.Iz : b.Ix;
                    float sign = o.Side == PlantSide.North || o.Side == PlantSide.East ? 1f : -1f;
                    Vector3 pos = ns ? new Vector3(o.Along, 0.040f, sign * len / 2f) : new Vector3(sign * len / 2f, 0.046f, o.Along);
                    Vector3 size = ns ? new Vector3(0.3f, 0.008f, len) : new Vector3(len, 0.008f, 0.3f);
                    PropKit.Block(b.T, pos, size, c);
                }
        }

        /// <summary>Doorway trim (hazard posts at both jambs), built once per link, centred on the shared wall.</summary>
        private static void PlantDoorFrame(PlantLayout layout, PlantLink l)
        {
            PlantRoom room = layout.Rooms[l.B];
            float floor = room.Floor;
            Vector3 c = PlantPoint(l.PX, floor, l.PZ);
            Vector3 along = l.AlongX ? Vector3.right : Vector3.forward;
            Vector3 post = l.AlongX ? new Vector3(0.12f, PlantDoorH, 0.46f) : new Vector3(0.46f, PlantDoorH, 0.12f);
            Color colour = TierStripe[room.Tier] * 0.85f;
            using (PropKit.Use(Surface.Painted))
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject g = PropKit.Block(interiorRoot, Vector3.zero, post, colour);
                    g.name = "DoorPost";
                    g.transform.position = c + along * (side * PlantDoorW / 2f) + Vector3.up * (PlantDoorH / 2f);
                }
        }

        // =====================================================================
        // Stairs: a landing, a ramp you walk (one tilted box collider) under 16 visual steps, a landing 4 m down
        // =====================================================================

        private static void BuildStairs(PlantBuild b)
        {
            PlantRoom r = b.Room;
            Vector3 a = Outward(r.Dir);                     // down the stairs
            Vector3 p = Vector3.Cross(Vector3.up, a);       // across
            float halfLen = IsNS(r.Dir) ? b.Hz : b.Hx;      // 8
            float innerLen = halfLen - PlantWallT;          // 7.8
            float width = (IsNS(r.Dir) ? b.Hx : b.Hz) * 2f - 2f * PlantWallT; // 7.6
            float drop = PlantGen.TierDrop;
            Vector3 Local(float along, float y, float across) => a * along + Vector3.up * y + p * across;
            Vector3 Size(float along, float y, float across) => IsNS(r.Dir) ? new Vector3(across, y, along) : new Vector3(along, y, across);

            Color concrete = new Color(0.34f, 0.33f, 0.31f);
            // Top landing: solid down to the bottom floor (no hollow underneath).
            float landing = halfLen - PlantGen.Unit;     // the ramp runs from -4 to +4 along the stairs
            using (PropKit.Use(Surface.Grime))
                Box(b.T, "Landing", Local((-innerLen + -landing) / 2f, -drop / 2f, 0f), Size(innerLen - landing, drop, width), concrete);

            // The ramp: thick enough that its underside is below the bottom floor all the way (no hollow under it either).
            float run = landing * 2f;
            float angle = Mathf.Atan2(drop, run);
            float slope = Mathf.Sqrt(run * run + drop * drop);
            const float thick = 4.4f;
            Vector3 down = a * Mathf.Cos(angle) - Vector3.up * Mathf.Sin(angle);
            Vector3 normal = a * Mathf.Sin(angle) + Vector3.up * Mathf.Cos(angle);
            var ramp = new GameObject("StairRamp").transform;
            ramp.SetParent(b.T, false);
            ramp.localPosition = Local(0f, -drop / 2f, 0f) - normal * (thick / 2f);
            ramp.localRotation = Quaternion.LookRotation(down, normal);
            ramp.gameObject.AddComponent<BoxCollider>().size = new Vector3(width, thick, slope);

            // Visual steps, each filled to the bottom floor, tops centred on the ramp.
            int steps = Mathf.RoundToInt(run / 0.5f);
            float tread = run / steps;
            using (PropKit.Use(Surface.Grime))
                for (int k = 0; k < steps; k++)
                {
                    float s0 = -landing + k * tread;
                    float top = -(s0 + tread / 2f + landing) * drop / run;
                    PropKit.Block(b.T, Local(s0 + tread / 2f, (top - drop) / 2f, 0f), Size(tread, top + drop, width), concrete * (k % 2 == 0 ? 1f : 0.94f));
                    using (PropKit.Use(Surface.Painted))
                        PropKit.Block(b.T, Local(s0 + tread - 0.04f, top + 0.003f, 0f), Size(0.08f, 0.006f, width - 0.4f), TierStripe[r.Tier] * 0.7f);
                }

            // Signs: on the top landing (what's below) and the bottom landing (where you are).
            int below = r.Tier + 1;
            string name = below == 2 ? "RENDERING FLOOR" : "COLD STORE";
            Vector3 wallTop = p * (width / 2f - 0.04f);
            SignPlate(b.T, $"DOWN\nLEVEL {below}", Local(-innerLen + 1.6f, 2.0f, 0f) + wallTop, new Vector3(0f, Yaw(-p), 0f), 1.4f, 0.7f,
                new Color(0.82f, 0.8f, 0.72f), new Color(0.12f, 0.1f, 0.08f));
            Paint(b.T, $"LEVEL {below}\n{name}", Local(innerLen - 2.2f, -drop + 2.1f, 0f) + wallTop + p * 0.01f, new Vector3(0f, Yaw(-p), 0f), 2.6f, 1.0f,
                TierStripe[below] * 0.9f);

            // Light at both landings.
            Color lampColour = r.Tier == 1 ? Sodium : EmergencyRed;
            PlantLamp(b, Local(-innerLen + 2f, b.H, 0f), lampColour, r.Tier == 1 ? 4f : 2.8f, 12f, r.Tier == 1);
            PlantLamp(b, Local(innerLen - 2f, b.H, 0f), below == 2 ? EmergencyRed : ColdBlue, below == 2 ? 2.8f : 2f, 14f, false);
        }

        /// <summary>The yaw (degrees) whose -Z points along `facing` (for text, which faces its local -Z).</summary>
        private static float Yaw(Vector3 facing) => Quaternion.LookRotation(-facing).eulerAngles.y;

        // =====================================================================
        // Light
        // =====================================================================

        /// <summary>A ceiling fitting and its lamp. Tier 1 fittings follow the breaker (dim sodium until it's thrown).</summary>
        private static Light PlantLamp(PlantBuild b, Vector3 ceilingLocal, Color colour, float intensity, float range, bool onBreaker)
        {
            GameObject fitting = PropKit.Block(b.T, ceilingLocal + Vector3.down * 0.06f, new Vector3(1.2f, 0.08f, 0.4f), colour, default, true);
            Light lamp = PointLight(b.T, ceilingLocal + Vector3.down * 0.6f, colour, range, intensity);
            if (onBreaker && plantPower != null) plantPower.Add(lamp, fitting.GetComponent<Renderer>(), colour);
            return lamp;
        }

        private static void PlantRoomLights(PlantBuild b)
        {
            PlantRoom r = b.Room;
            if (r.Kind == PlantRoomKind.Stairs) return;
            Color colour = r.Tier == 1 ? Sodium : r.Tier == 2 ? EmergencyRed : ColdBlue;
            float intensity = r.Tier == 1 ? 4.5f : r.Tier == 2 ? 3f : 2f;
            int nx = Mathf.Max(1, r.W / 2), nz = Mathf.Max(1, r.D / 2);
            if (r.Kind == PlantRoomKind.Corridor) { nx = Mathf.Max(1, (r.W + 1) / 2); nz = Mathf.Max(1, (r.D + 1) / 2); }
            float range = Mathf.Max(b.Hx * 2f / nx, b.Hz * 2f / nz) * 1.1f + 5f;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = -b.Hx + b.Hx * 2f * (i + 0.5f) / nx, z = -b.Hz + b.Hz * 2f * (j + 0.5f) / nz;
                    Light lamp = PlantLamp(b, new Vector3(x, b.H, z), colour, intensity, range, r.Tier == 1);
                    if (r.Tier == 2 && b.Rng.NextDouble() < 0.3)
                    {
                        var flicker = lamp.gameObject.AddComponent<Blinker>();
                        flicker.Lamp = lamp;
                        flicker.Period = 0.3f + (float)b.Rng.NextDouble() * 2.5f;
                        flicker.OnFraction = 0.85f;
                    }
                }
            // The Deep: a few caged tallow candles that are still burning. Who lit them is never explained.
            if (r.Tier == 3 && r.IsRoom)
            {
                int candles = 2 + b.Rng.Next(2);
                for (int i = 0; i < candles; i++)
                {
                    if (!FindWallSpot(b, 0.4f, 0.4f, out PlantSide s, out float along, solid: false)) break;
                    PRect rect = WallRect(b, s, along, 0.4f, 0.4f);
                    b.Solids.Add(rect); // keep furniture off it (it's visual only)
                    DeepCandle(b, s, rect);
                }
            }
        }

        private static void CagedCandle(PlantBuild b, Vector3 local)
        {
            Transform t = PropKit.Root(b.T, "CagedCandle", local);
            using (PropKit.Use(Surface.Metal))
            {
                PropKit.Block(t, new Vector3(0f, 0.02f, 0f), new Vector3(0.3f, 0.04f, 0.3f), PropKit.DarkSteel);
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? -0.13f : 0.13f, z = i < 2 ? -0.13f : 0.13f;
                    PropKit.Block(t, new Vector3(x, 0.2f, z), new Vector3(0.02f, 0.32f, 0.02f), PropKit.DarkSteel);
                }
                PropKit.Block(t, new Vector3(0f, 0.37f, 0f), new Vector3(0.3f, 0.02f, 0.3f), PropKit.DarkSteel);
            }
            using (PropKit.Use(Surface.Clean))
                PropKit.Piece(t, LowPoly.Prism(8), new Vector3(0f, 0.12f, 0f), new Vector3(0.09f, 0.16f, 0.09f), new Color(0.9f, 0.85f, 0.66f));
            PropKit.Piece(t, LowPoly.Blob(5, 3), new Vector3(0f, 0.23f, 0f), new Vector3(0.035f, 0.06f, 0.035f), Candle, default, true);
            Light l = PointLight(t, new Vector3(0f, 0.35f, 0f), Candle, 4.5f, 1.4f);
            l.gameObject.AddComponent<FurnaceFlicker>();
        }

        /// <summary>A small work lamp lighting a loot point (the plant tells you where to look).</summary>
        private static void WorkLamp(PlantBuild b, Vector3 surfaceLocal)
        {
            PropKit.Block(b.T, surfaceLocal + new Vector3(0f, 0.09f, 0f), new Vector3(0.12f, 0.18f, 0.12f), PropKit.DarkSteel * 1.2f);
            PropKit.Block(b.T, surfaceLocal + new Vector3(0f, 0.2f, 0f), new Vector3(0.16f, 0.04f, 0.16f), new Color(1f, 0.88f, 0.62f), default, true);
            PointLight(b.T, surfaceLocal + Vector3.up * 0.9f, new Color(1f, 0.86f, 0.62f), 3.4f, 1.5f);
        }

        // =====================================================================
        // Placement (the level rules in one place)
        // =====================================================================

        private static bool PlantFree(PlantBuild b, PRect r)
        {
            if (r.X0 < -b.Ix - 0.001f || r.X1 > b.Ix + 0.001f || r.Z0 < -b.Iz - 0.001f || r.Z1 > b.Iz + 0.001f) return false;
            foreach (float d in new[] { b.Ix - r.X1, r.X0 + b.Ix, b.Iz - r.Z1, r.Z0 + b.Iz })
                if (d > PlantFlush + 0.006f && d < PlantClear) return false;
            foreach (PRect o in b.Keep) if (o.Overlaps(r)) return false;
            foreach (PRect o in b.Solids)
            {
                if (o.Overlaps(r)) return false;
                float gap = o.Gap(r);
                if (gap > PlantFlush + 0.006f && gap < PlantClear) return false;
            }
            return true;
        }

        /// <summary>Finds a free spot against a wall (corners first, then 2.5 m clear of the side walls).</summary>
        private static bool FindWallSpot(PlantBuild b, float length, float depth, out PlantSide side, out float along, bool solid = true,
            PlantSide? only = null)
        {
            var sides = new List<PlantSide> { PlantSide.North, PlantSide.East, PlantSide.South, PlantSide.West };
            for (int i = sides.Count - 1; i > 0; i--)
            {
                int j = b.Rng.Next(i + 1);
                (sides[i], sides[j]) = (sides[j], sides[i]);
            }
            foreach (PlantSide s in sides)
            {
                if (only.HasValue && s != only.Value) continue;
                float run = IsNS(s) ? b.Ix : b.Iz;
                var options = new List<float> { -run + PlantFlush + length / 2f, run - PlantFlush - length / 2f };
                for (float x = -run + PlantClear + length / 2f; x <= run - PlantClear - length / 2f + 0.001f; x += 0.5f) options.Add(x);
                if (b.Rng.Next(2) == 0) options.Reverse();
                foreach (float x in options)
                {
                    if (b.WallUsed.Exists(w => w.s == s && w.y0 < 2.6f && x - length / 2f < w.a1 && w.a0 < x + length / 2f)) continue; // a poster or drawing hangs there
                    if (PlantFree(b, WallRect(b, s, x, length, depth)))
                    {
                        side = s;
                        along = x;
                        return true;
                    }
                }
            }
            side = PlantSide.North;
            along = 0f;
            return false;
        }

        /// <summary>
        /// A prop against a wall: builds it under a pivot whose +Z faces the room, footprint x = ±length/2, z = ±depth/2.
        /// Returns the pivot (null if no room).
        /// </summary>
        private static Transform WallProp(PlantBuild b, string name, float length, float depth, Action<Transform> build, PlantSide? only = null)
        {
            if (!FindWallSpot(b, length, depth, out PlantSide s, out float along, true, only)) return null;
            PRect r = WallRect(b, s, along, length, depth);
            b.Solids.Add(r);
            Transform t = PropKit.Root(b.T, name, new Vector3((r.X0 + r.X1) / 2f, 0f, (r.Z0 + r.Z1) / 2f), FacingYaw(s));
            build(t);
            return t;
        }

        /// <summary>A free-standing prop (2.5 m clear of everything), footprint w x d around `at` (room-local), yaw 0 or 90.</summary>
        private static Transform CentreProp(PlantBuild b, string name, Vector2 at, float w, float d, bool turned, Action<Transform> build,
            PRect? footprint = null)
        {
            PRect r = footprint.HasValue
                ? (turned ? new PRect(at.x + footprint.Value.Z0, at.y - footprint.Value.X1, at.x + footprint.Value.Z1, at.y - footprint.Value.X0)
                          : new PRect(at.x + footprint.Value.X0, at.y + footprint.Value.Z0, at.x + footprint.Value.X1, at.y + footprint.Value.Z1))
                : (turned ? PRect.Around(at.x, at.y, d, w) : PRect.Around(at.x, at.y, w, d));
            if (!PlantFree(b, r)) return null;
            b.Solids.Add(r);
            Transform t = PropKit.Root(b.T, name, new Vector3(at.x, 0f, at.y), turned ? 90f : 0f);
            build(t);
            return t;
        }

        private static void Spot(PlantBuild b, Transform pivot, Vector3 local, bool floor = false, bool lamp = true)
        {
            Vector3 world = pivot.TransformPoint(local) + Vector3.up * 0.35f; // local is the surface; items drop from just above it
            b.Spots.Add((world, floor));
            if (lamp) WorkLamp(b, b.T.InverseTransformPoint(pivot.TransformPoint(local + new Vector3(0.6f, 0f, -0.1f))));
        }

        // =====================================================================
        // Furniture (each built facing +Z, back at z = -depth/2, on the floor)
        // =====================================================================

        private static void Desk(Transform t, float length, float depth, Color colour, bool monitor)
        {
            using (PropKit.Use(Surface.Wood)) Box(t, "Desk", new Vector3(0f, 0.55f, 0f), new Vector3(length, 1.1f, depth), colour);
            if (!monitor) return;
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Block(t, new Vector3(-length / 4f, 1.31f, -depth / 2f + 0.25f), new Vector3(0.5f, 0.4f, 0.08f), new Color(0.2f, 0.2f, 0.19f));
                PropKit.Block(t, new Vector3(-length / 4f, 1.31f, -depth / 2f + 0.205f), new Vector3(0.42f, 0.3f, 0.01f), new Color(0.15f, 0.3f, 0.25f), default, true);
                PropKit.Block(t, new Vector3(-length / 4f, 1.125f, -depth / 2f + 0.25f), new Vector3(0.2f, 0.05f, 0.16f), new Color(0.2f, 0.2f, 0.19f));
            }
        }

        private static void Cabinet(Transform t, float length, float depth, Color colour)
        {
            using (PropKit.Use(Surface.Metal))
            {
                Box(t, "Cabinet", new Vector3(0f, 0.6f, 0f), new Vector3(length, 1.2f, depth), colour);
                for (int i = 0; i < 2; i++)
                    PropKit.Block(t, new Vector3(0f, 0.3f + i * 0.5f, depth / 2f + 0.006f), new Vector3(length - 0.2f, 0.02f, 0.012f), colour * 0.6f); // drawer lines
                // Open shelves above, within the cabinet's footprint (nothing overhangs).
                for (int i = 0; i < 2; i++)
                    PropKit.Block(t, new Vector3(0f, 1.7f + i * 0.55f, -depth / 2f + 0.2f), new Vector3(length - 0.1f, 0.04f, 0.34f), colour * 0.8f);
                PropKit.Block(t, new Vector3(-length / 2f + 0.03f, 1.75f, -depth / 2f + 0.2f), new Vector3(0.04f, 1.1f, 0.36f), colour * 0.7f);
                PropKit.Block(t, new Vector3(length / 2f - 0.03f, 1.75f, -depth / 2f + 0.2f), new Vector3(0.04f, 1.1f, 0.36f), colour * 0.7f);
            }
        }

        private static void Rack(Transform t, float length, float depth, System.Random rng, Color crate)
        {
            using (PropKit.Use(Surface.Metal)) Box(t, "Rack", new Vector3(0f, 1.2f, 0f), new Vector3(length, 2.4f, depth), PropKit.DarkSteel);
            using (PropKit.Use(Surface.Wood))
                for (float x = -length / 2f + 0.5f; x < length / 2f - 0.3f; x += 0.95f)
                    PropKit.Block(t, new Vector3(x, 2.4f + 0.3f, 0f), new Vector3(0.8f, 0.6f, depth * 0.8f), crate * (0.8f + (float)rng.NextDouble() * 0.3f));
        }

        private static void Pallet(Transform t)
        {
            using (PropKit.Use(Surface.Wood))
                for (int i = -1; i <= 1; i++) PropKit.Block(t, new Vector3(0f, 0.06f, i * 0.42f), new Vector3(1.2f, 0.12f, 0.24f), PropKit.Wood * 0.85f);
        }

        // =====================================================================
        // Dressing by room kind
        // =====================================================================

        private static void DressPlantRoom(PlantBuild b, PlantLayout layout)
        {
            PlantRoom r = b.Room;
            System.Random rng = b.Rng;
            Vector3 c = b.T.position;

            // Exits first (they shape the walls), then a dead end's loot closet, then the room's own kit.
            foreach (POpening o in b.Openings)
            {
                if (o.Exit) BuildLobbyExit(b, o);
                if (o.Fire) BuildFireExitInside(b, o);
            }
            if (r.Closet) SupplyCloset(b);

            if (r.IsRoom) PlantVignetteProps(b); // Phase D story pieces get first pick of the floor
            switch (r.Kind)
            {
                case PlantRoomKind.Lobby: DressLobby(b); break;
                case PlantRoomKind.Office: DressOffice(b); break;
                case PlantRoomKind.Lockers: DressLockers(b); break;
                case PlantRoomKind.Canteen: DressCanteen(b); break;
                case PlantRoomKind.Storage: DressStorage(b); break;
                case PlantRoomKind.VatHall: DressVatHall(b); break;
                case PlantRoomKind.Conveyor: DressConveyor(b); break;
                case PlantRoomKind.PipeHall: DressPipeHall(b); break;
                case PlantRoomKind.Control: DressControl(b); break;
                case PlantRoomKind.ColdStore: DressColdStore(b); break;
                case PlantRoomKind.Pressure: DressPressure(b); break;
                case PlantRoomKind.Nest: DressNest(b); break;
                case PlantRoomKind.Corridor: DressCorridor(b); break;
            }

            if (r.IsRoom)
            {
                // Where creatures appear: the middle and the four quarters.
                b.SpawnPoints.Add(c);
                foreach (var (sx, sz) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
                    b.SpawnPoints.Add(c + new Vector3(sx * b.Hx * 0.5f, 0f, sz * b.Hz * 0.5f));
                PlantStory(b);
                RecordVignettes(b);
            }
            PlantRoomLights(b);
            if (r.ExitLink >= 0 || r.ExitHops == 0) ExitSign(b, layout);
        }

        private static void DressLobby(PlantBuild b)
        {
            // The main breaker by the door, a reception desk with the power memo, and the company's welcome.
            if (FindWallSpot(b, 0.8f, 0.35f, out PlantSide s, out float along))
            {
                PRect rect = WallRect(b, s, along, 0.8f, 0.35f);
                b.Solids.Add(rect);
                Vector3 wall = new Vector3((rect.X0 + rect.X1) / 2f, 1.35f, (rect.Z0 + rect.Z1) / 2f) + Outward(s) * 0.195f;
                breaker = BreakerSwitch.Build(b.T, wall, -Outward(s));
            }
            Transform desk = WallProp(b, "Reception", 2.6f, 1.0f, t => Desk(t, 2.6f, 1.0f, PropKit.Wood, true));
            if (desk != null)
            {
                Note.Build(desk, new Vector3(0.6f, 1.1f, 0.1f), 78f, Lore.Plant[0]); // the power memo, on the reception desk
                Spot(b, desk, new Vector3(-0.2f, 1.1f, 0.15f));
            }
            WallSign(b, $"{Names.CorpUpper}\nRENDERING PLANT 3\nTHANK YOU FOR YOUR SACRIFICE", 3.6f, 1.2f, b.H - 0.85f,
                new Color(0.86f, 0.8f, 0.66f), PropKit.CompanyOrange * 0.8f);
        }

        private static void DressOffice(PlantBuild b)
        {
            int desks = 1 + b.Rng.Next(2);
            for (int i = 0; i < desks; i++)
            {
                Transform d = WallProp(b, "Desk", 2.2f, 0.9f, t => Desk(t, 2.2f, 0.9f, PropKit.Wood * 0.9f, true));
                if (d != null) Spot(b, d, new Vector3(0.4f, 1.1f, 0.1f), lamp: i == 0);
                if (d != null && i == 0) PlantNote(b, 0.85, d, new Vector3(-0.3f, 1.1f, 0.15f));
            }
            for (int i = 0; i < 2; i++)
                WallProp(b, "FilingCabinet", 0.6f, 0.7f, t =>
                {
                    using (PropKit.Use(Surface.Metal)) Box(t, "Filing", new Vector3(0f, 0.7f, 0f), new Vector3(0.6f, 1.4f, 0.7f), new Color(0.45f, 0.47f, 0.44f));
                    for (int k = 0; k < 3; k++) PropKit.Block(t, new Vector3(0f, 0.3f + k * 0.42f, 0.356f), new Vector3(0.3f, 0.03f, 0.012f), PropKit.DarkSteel);
                });
            WallSign(b, "QUOTAS ARE\nNOT OPTIONAL", 1.3f, 0.9f, 2.2f, new Color(0.86f, 0.8f, 0.66f), new Color(0.6f, 0.12f, 0.08f));
            Papers(b, 6);
        }

        private static void DressLockers(PlantBuild b)
        {
            // The horror pack's locker bank (names crossed out) is the look along one wall; the openable lockers sit opposite.
            bool bank = false;
            if (Models.Has("plant_lockers") && !plantStory.Contains("plant_lockers"))
                bank = WallProp(b, "PlantLockers", 5.3f, 0.62f, t => SitOnFloor(Models.Spawn("plant_lockers", t, Vector3.zero, 90f), t.position.y)) != null;
            if (bank)
            {
                plantStory.Add("plant_lockers");
                if (Once("crayon_drawing")) HangModel(b, "crayon_drawing", 0.5f, 0.4f, 1.0f);
            }
            int rows = bank ? 1 : 1 + b.Rng.Next(2);
            for (int i = 0; i < rows; i++)
            {
                int n = 3 + b.Rng.Next(3);
                float len = n * 0.86f;
                WallProp(b, "LockerRow", len, 0.56f, t =>
                {
                    for (int k = 0; k < n; k++)
                        Locker.Build(t, new Vector3(-len / 2f + 0.43f + k * 0.86f, 0f, 0f), 0f, PropKit.FadedTeal, 0.3f, b.Rng.Next()).Init(false);
                });
            }
            Transform cab = WallProp(b, "Cabinet", 1.6f, 0.8f, t => Cabinet(t, 1.6f, 0.8f, new Color(0.4f, 0.42f, 0.4f)));
            if (cab != null) Spot(b, cab, new Vector3(0f, 1.2f, 0.1f));
        }

        private static void DressCanteen(PlantBuild b)
        {
            Transform counter = WallProp(b, "Counter", 3.2f, 0.9f, t =>
            {
                Desk(t, 3.2f, 0.9f, new Color(0.55f, 0.55f, 0.52f), false);
                for (int k = 0; k < 3; k++) PropKit.Block(t, new Vector3(-1f + k, 1.13f, 0f), new Vector3(0.45f, 0.06f, 0.35f), new Color(0.6f, 0.5f, 0.35f)); // trays
            });
            if (counter != null) Spot(b, counter, new Vector3(0.6f, 1.1f, 0.2f));
            WallProp(b, "Vending", 1.0f, 0.8f, t =>
            {
                using (PropKit.Use(Surface.Painted)) Box(t, "Vending", new Vector3(0f, 1f, 0f), new Vector3(1f, 2f, 0.8f), PropKit.FadedRed);
                PropKit.Block(t, new Vector3(-0.15f, 1.2f, 0.405f), new Vector3(0.6f, 1.1f, 0.012f), new Color(0.7f, 0.85f, 0.75f), default, true);
            });
            // Standing tables (counter height: nothing to stumble on), each 2.5 m clear.
            int placed = 0;
            foreach (Vector2 at in Grid(b, 1.0f))
            {
                Transform tbl = CentreProp(b, "Table", at, 1.0f, 1.0f, false, t =>
                {
                    using (PropKit.Use(Surface.Metal)) Box(t, "Table", new Vector3(0f, 0.55f, 0f), new Vector3(1.0f, 1.1f, 1.0f), new Color(0.5f, 0.5f, 0.48f));
                    PropKit.Block(t, new Vector3(0.15f, 1.13f, 0.1f), new Vector3(0.42f, 0.06f, 0.32f), new Color(0.6f, 0.5f, 0.35f)); // a tray: the meal left
                });
                if (tbl == null) continue;
                if (placed == 0) Spot(b, tbl, new Vector3(-0.2f, 1.1f, -0.2f), lamp: false);
                if (++placed >= 2) break;
            }
            PlantNote(b, 0.5);
        }

        private static void DressStorage(PlantBuild b)
        {
            for (int i = 0; i < 2; i++)
            {
                Transform cab = WallProp(b, "Cabinet", 2.0f, 0.9f, t => Cabinet(t, 2.0f, 0.9f, new Color(0.38f, 0.4f, 0.38f)));
                if (cab != null) Spot(b, cab, new Vector3(-0.3f, 1.2f, 0.1f), lamp: i == 0);
            }
            WallProp(b, "Rack", 2.4f, 0.7f, t => Rack(t, 2.4f, 0.7f, b.Rng, PropKit.Wood));
        }

        private static void DressVatHall(PlantBuild b)
        {
            // One or two rendering vats down the middle; a catwalk along a long wall (overhead, hung from the ceiling).
            bool alongX = b.Hx >= b.Hz;
            var vatFoot = new PRect(-1.7f, -1.7f, 2.9f, 1.7f);
            int vats = 0;
            foreach (float off in new[] { -3.4f, 3.4f, 0f })
            {
                if (vats >= 2) break;
                Vector2 at = alongX ? new Vector2(off, 0f) : new Vector2(0f, off);
                if (CentreProp(b, "Vat", at, 4.6f, 3.4f, false, t => PropKit.RenderVat(t, Vector3.zero, 0f), vatFoot) != null)
                {
                    vats++;
                    PropKit.Piece(b.T, LowPoly.Prism(9), new Vector3(at.x - 2.6f, 0.075f, at.y + 1.6f), new Vector3(2.4f, 0.01f, 1.8f), new Color(0.8f, 0.6f, 0.3f),
                        new Vector3(0f, (float)b.Rng.NextDouble() * 360f, 0f)).GetComponent<Renderer>().sharedMaterial = pal.Get(new Color(0.8f, 0.55f, 0.2f), true, 0.5f); // tallow spill
                }
            }
            Catwalk(b, alongX ? (b.Rng.Next(2) == 0 ? PlantSide.North : PlantSide.South) : (b.Rng.Next(2) == 0 ? PlantSide.East : PlantSide.West));
            Transform cab = WallProp(b, "Cabinet", 1.8f, 0.9f, t => Cabinet(t, 1.8f, 0.9f, new Color(0.4f, 0.36f, 0.32f)));
            if (cab != null) Spot(b, cab, new Vector3(0f, 1.2f, 0.1f));
            Transform pallet = WallProp(b, "Pallet", 1.2f, 1.0f, Pallet);
            if (pallet != null) Spot(b, pallet, new Vector3(0f, 0.12f, 0f), floor: true);
            HangingHooks(b, 3, 4.6f);
        }

        private static void DressConveyor(PlantBuild b)
        {
            bool alongX = b.Hx >= b.Hz;
            float len = (alongX ? b.Ix : b.Iz) * 2f - 2f * PlantClear - 0.2f;
            Transform line = CentreProp(b, "Conveyor", Vector2.zero, len, 1.4f, !alongX, t =>
            {
                using (PropKit.Use(Surface.Metal)) Box(t, "Conveyor", new Vector3(0f, 0.6f, 0f), new Vector3(len, 1.2f, 1.4f), PropKit.DarkSteel);
                PropKit.Block(t, new Vector3(0f, 1.22f, 0f), new Vector3(len - 0.1f, 0.04f, 1.2f), PropKit.Rubber);
                using (PropKit.Use(Surface.Grime))
                    for (float x = -len / 2f + 0.8f; x < len / 2f - 0.6f; x += 1.5f)
                        PropKit.Block(t, new Vector3(x, 1.39f, 0f), new Vector3(0.6f, 0.3f, 0.4f), new Color(0.86f, 0.8f, 0.58f)); // tallow bricks, stopped mid-load
            });
            if (line != null)
            {
                Spot(b, line, new Vector3(-len / 4f, 1.24f, 0.3f));
                Spot(b, line, new Vector3(len / 4f, 1.24f, -0.3f), lamp: false);
            }
            Transform cab = WallProp(b, "Cabinet", 1.8f, 0.9f, t => Cabinet(t, 1.8f, 0.9f, new Color(0.4f, 0.36f, 0.32f)));
            if (cab != null) Spot(b, cab, new Vector3(0f, 1.2f, 0.1f));
            OverheadPipes(b);
        }

        private static void DressPipeHall(PlantBuild b)
        {
            // Pipe banks against the walls; a split pipe jets scalding steam across the room (its valve at the far end).
            bool alongX = b.Hx >= b.Hz;
            PlantSide[] longSides = alongX ? new[] { PlantSide.North, PlantSide.South } : new[] { PlantSide.East, PlantSide.West };
            bool vent = false;
            foreach (PlantSide s in longSides)
            {
                float run = (IsNS(s) ? b.Ix : b.Iz) * 2f;
                float len = Mathf.Min(run - 0.06f, 6f);
                for (int tries = 0; tries < 2; tries++, len -= 2f)
                {
                    Transform bank = WallProp(b, "PipeBank", len, 1.2f, t =>
                    {
                        using (PropKit.Use(Surface.Metal))
                        {
                            Box(t, "Pipes", new Vector3(0f, 1.2f, 0f), new Vector3(len, 2.4f, 1.2f), PropKit.DarkSteel);
                            for (int k = 0; k < 3; k++)
                                PropKit.Piece(t, LowPoly.Prism(10), new Vector3(0f, 0.5f + k * 0.7f, 0.40f), new Vector3(0.5f, len - 0.02f, 0.5f), PropKit.Rust * (0.9f + k * 0.08f),
                                    new Vector3(0f, 0f, 90f));
                        }
                    }, s);
                    if (bank == null) continue;
                    if (!vent && len >= 4f)
                    {
                        vent = true;
                        SteamVent sv = SteamVent.Build(bank, new Vector3(len / 2f - 1.2f, 1.55f, 0.9f), Vector3.forward, true, 4f);
                        Valve.Build(bank, new Vector3(-len / 2f + 0.6f, 1.3f, 0.75f), Vector3.forward, sv).Init(true);
                    }
                    break;
                }
            }
            OverheadPipes(b);
            Transform cab = WallProp(b, "Cabinet", 1.6f, 0.9f, t => Cabinet(t, 1.6f, 0.9f, new Color(0.4f, 0.36f, 0.32f)));
            if (cab != null) Spot(b, cab, new Vector3(0f, 1.2f, 0.1f));
            // Pipe Lurkers dig in here at night.
            foreach (var (sx, sz) in new[] { (1, 1), (-1, -1), (1, -1) })
                b.AmbushPoints.Add(b.T.position + new Vector3(sx * (b.Hx - 2.2f), 0f, sz * (b.Hz - 2.2f)));
        }

        private static void DressControl(PlantBuild b)
        {
            for (int i = 0; i < 2; i++)
            {
                Transform console = WallProp(b, "Console", 2.4f, 0.9f, t =>
                {
                    using (PropKit.Use(Surface.Metal)) Box(t, "Console", new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 0.9f), new Color(0.3f, 0.32f, 0.33f));
                    for (int k = 0; k < 6; k++)
                        PropKit.Block(t, new Vector3(-0.9f + k * 0.36f, 1.105f, 0.15f), new Vector3(0.14f, 0.01f, 0.1f),
                            k % 3 == 0 ? new Color(1f, 0.3f, 0.2f) : new Color(0.9f, 0.75f, 0.2f), default, true);
                    // Dead screens on the wall above (3 cm proud of it).
                    for (int k = -1; k <= 1; k++)
                        PropKit.Block(t, new Vector3(k * 0.78f, 1.9f, -0.42f), new Vector3(0.7f, 0.5f, 0.06f), new Color(0.12f, 0.16f, 0.15f));
                });
                if (console != null) Spot(b, console, new Vector3(0.5f, 1.1f, 0.25f), lamp: i == 0);
                if (console != null && i == 0) PlantNote(b, 0.85, console, new Vector3(-0.6f, 1.1f, -0.22f)); // behind the button row
            }
        }

        private static void DressColdStore(PlantBuild b)
        {
            for (int i = 0; i < 2; i++)
            {
                Transform cab = WallProp(b, "ColdCabinet", 1.8f, 0.9f, t => Cabinet(t, 1.8f, 0.9f, new Color(0.55f, 0.6f, 0.64f)));
                if (cab != null) Spot(b, cab, new Vector3(0f, 1.2f, 0.1f), lamp: i == 0);
            }
            WallProp(b, "Rack", 2.4f, 0.8f, t => Rack(t, 2.4f, 0.8f, b.Rng, new Color(0.75f, 0.78f, 0.8f)));
            Transform pallet = WallProp(b, "Pallet", 1.2f, 1.0f, Pallet);
            if (pallet != null) Spot(b, pallet, new Vector3(0f, 0.12f, 0f), floor: true, lamp: false);
            HangingHooks(b, 4, 2.4f);
            // Frost on the floor.
            using (PropKit.Use(Surface.Clean))
                for (int i = 0; i < 3; i++)
                    PropKit.Piece(b.T, LowPoly.Prism(7), new Vector3(R(b.Rng, -b.Ix + 1.5f, b.Ix - 1.5f), 0.07f + i * 0.006f, R(b.Rng, -b.Iz + 1.5f, b.Iz - 1.5f)),
                        new Vector3(R(b.Rng, 1.5f, 2.6f), 0.004f, R(b.Rng, 1.2f, 2f)), new Color(0.78f, 0.85f, 0.9f), new Vector3(0f, R(b.Rng, 0f, 360f), 0f));
        }

        private static void DressPressure(PlantBuild b)
        {
            // Pressure tanks (one still hissing), the fault lamp still flashing.
            int tanks = 0;
            SteamVent hiss = null;
            foreach (Vector2 at in Grid(b, 2.4f))
            {
                Transform tank = CentreProp(b, "Tank", at, 2.4f, 2.4f, false, t =>
                {
                    using (PropKit.Use(Surface.Metal))
                    {
                        PropKit.Piece(t, LowPoly.Prism(12), new Vector3(0f, 2f, 0f), new Vector3(2.4f, 4f, 2.4f), PropKit.Steel * 0.85f);
                        PropKit.Piece(t, LowPoly.Dome(12, 2), new Vector3(0f, 4f, 0f), new Vector3(2.4f, 0.8f, 2.4f), PropKit.Steel * 0.75f);
                        PropKit.Piece(t, LowPoly.Prism(12), new Vector3(0f, 2.6f, 0f), new Vector3(2.45f, 0.3f, 2.45f), PropKit.FadedRed);
                        PropKit.Solid(t, new Vector3(0f, 2.2f, 0f), new Vector3(2.4f, 4.4f, 2.4f));
                    }
                });
                if (tank == null) continue;
                if (hiss == null) hiss = SteamVent.Build(tank, new Vector3(0f, 4.3f, 0f), Vector3.up, false, 5f);
                if (++tanks >= 2) break;
            }
            Transform board = WallProp(b, "ValveBoard", 1.6f, 0.5f, t =>
            {
                using (PropKit.Use(Surface.Metal)) Box(t, "Board", new Vector3(0f, 0.9f, 0f), new Vector3(1.6f, 1.8f, 0.5f), new Color(0.32f, 0.34f, 0.32f));
                GameObject fault = PropKit.Block(t, new Vector3(0.5f, 1.55f, 0.256f), new Vector3(0.16f, 0.16f, 0.012f), EmergencyRed, default, true);
                Light l = PointLight(t, new Vector3(0.5f, 1.55f, 0.6f), EmergencyRed, 6f, 2.5f);
                var blink = t.gameObject.AddComponent<Blinker>();
                blink.Lamp = l;
                blink.Bulb = fault;
                blink.Period = 0.9f;
                blink.OnFraction = 0.5f;
            });
            if (board != null && hiss != null) Valve.Build(board, new Vector3(-0.4f, 1.2f, 0.25f), Vector3.forward, hiss).Init(true);
            Transform cab = WallProp(b, "Cabinet", 1.6f, 0.9f, t => Cabinet(t, 1.6f, 0.9f, new Color(0.4f, 0.42f, 0.44f)));
            if (cab != null) Spot(b, cab, new Vector3(0f, 1.2f, 0.1f));
            Transform pallet = WallProp(b, "Pallet", 1.2f, 1.0f, Pallet);
            if (pallet != null) Spot(b, pallet, new Vector3(0f, 0.12f, 0f), floor: true);
        }

        private static void DressNest(PlantBuild b)
        {
            // The deepest room: the Scuttlers have moved in. Eggs, shed shells, bones; the ledger on its lectern.
            Transform lectern = WallProp(b, "Lectern", 1.4f, 0.8f, t => Desk(t, 1.4f, 0.8f, PropKit.Wood * 0.7f, false));
            if (lectern != null) Spot(b, lectern, new Vector3(0f, 1.1f, 0.05f));
            Transform pallet = WallProp(b, "Pallet", 1.2f, 1.0f, Pallet);
            if (pallet != null) Spot(b, pallet, new Vector3(0f, 0.12f, 0f), floor: true, lamp: false);
            Nest(b.T, new Vector3(-2.5f, 0f, -2f), b.Rng);
            Nest(b.T, new Vector3(2.5f, 0f, 2.5f), b.Rng);
            PropKit.Bones(b.T, new Vector3(0f, 0f, 3f), b.Rng, 5);
            b.Spots.Add((b.T.TransformPoint(new Vector3(-2.5f, 0.5f, -2f)), true)); // in the clutch: the gilded spoil
            b.SpawnPoints.Add(b.T.position + new Vector3(2.5f, 0f, 2.5f));
            b.AmbushPoints.Add(b.T.position + new Vector3(-(b.Hx - 2.2f), 0f, b.Hz - 2.2f));
        }

        private static void DressCorridor(PlantBuild b)
        {
            OverheadPipes(b);
        }

        // ---- shared dressing ----

        private static void SupplyCloset(PlantBuild b)
        {
            // A dead end always pays: a lit supply cage against the far wall.
            Transform cage = WallProp(b, "SupplyCloset", 2.4f, 1.0f, t =>
            {
                Cabinet(t, 2.4f, 1.0f, new Color(0.42f, 0.4f, 0.32f));
                using (PropKit.Use(Surface.Painted))
                    PropKit.Block(t, new Vector3(0f, 2.62f, -0.5f + 0.02f), new Vector3(2.4f, 0.12f, 0.04f), PropKit.HazardYellow * 0.8f);
                Paint(t, "SUPPLY", new Vector3(0f, 2.95f, -0.5f + 0.005f), new Vector3(0f, 180f, 0f), 1.6f, 0.4f, PropKit.HazardYellow * 0.75f);
            });
            if (cage == null) return;
            Spot(b, cage, new Vector3(-0.6f, 1.2f, 0.15f));
            Spot(b, cage, new Vector3(0.5f, 1.2f, 0.2f), lamp: false);
        }

        private static void Catwalk(PlantBuild b, PlantSide s)
        {
            bool ns = IsNS(s);
            float run = (ns ? b.Ix : b.Iz) * 2f - 0.06f;
            const float y = 4.2f, depth = 1.2f;
            PRect r = WallRect(b, s, 0f, run, depth);
            b.WallUsed.Add((s, -run / 2f, run / 2f, y - 0.1f, y + 1.1f));
            Vector3 centre = new Vector3((r.X0 + r.X1) / 2f, y, (r.Z0 + r.Z1) / 2f);
            Vector3 inward = -Outward(s);
            Vector3 Sz(float along, float h, float d) => ns ? new Vector3(along, h, d) : new Vector3(d, h, along);
            using (PropKit.Use(Surface.Metal))
            {
                PropKit.Block(b.T, centre, Sz(run, 0.08f, depth), PropKit.DarkSteel * 1.1f);
                PropKit.Block(b.T, centre + inward * (depth / 2f - 0.03f) + Vector3.up * 1.0f, Sz(run, 0.05f, 0.05f), PropKit.HazardYellow * 0.6f);
                PropKit.Block(b.T, centre + inward * (depth / 2f - 0.03f) + Vector3.up * 0.5f, Sz(run, 0.04f, 0.04f), PropKit.DarkSteel);
                for (float a = -run / 2f + 0.5f; a < run / 2f; a += 2f)
                {
                    Vector3 along = ns ? new Vector3(a, 0f, 0f) : new Vector3(0f, 0f, a);
                    PropKit.Block(b.T, centre + along + inward * (depth / 2f - 0.03f) + Vector3.up * 0.52f, new Vector3(0.07f, 0.96f, 0.07f), PropKit.DarkSteel); // posts wider than the rails: no shared faces
                    float rod = b.H - y - 0.04f;
                    PropKit.Block(b.T, centre + along + inward * (depth / 2f - 0.1f) + Vector3.up * (0.04f + rod / 2f), new Vector3(0.04f, rod - 0.02f, 0.04f), PropKit.DarkSteel);
                }
            }
        }

        private static void OverheadPipes(PlantBuild b)
        {
            bool alongX = b.Hx >= b.Hz;
            float len = (alongX ? b.Hx : b.Hz) * 2f - 0.3f; // ends stop inside the end walls
            float y = b.H - 0.45f;
            float off = (alongX ? b.Iz : b.Ix) - 0.5f;
            if (b.H < 5f)
            {
                // Low rooms and corridors: one thin pipe tucked under the ceiling, its ends inside the door lintels.
                Vector3 pos = alongX ? new Vector3(0f, b.H - 0.25f, off) : new Vector3(off, b.H - 0.25f, 0f);
                using (PropKit.Use(Surface.Metal))
                    PropKit.Piece(b.T, LowPoly.Prism(10), pos, new Vector3(0.24f, len, 0.24f), PropKit.Rust * 0.8f,
                        alongX ? new Vector3(0f, 0f, 90f) : new Vector3(90f, 0f, 0f));
                return;
            }
            using (PropKit.Use(Surface.Metal))
                for (int i = 0; i < 2; i++)
                {
                    Vector3 pos = alongX ? new Vector3(0f, y - i * 0.45f, off - i * 0.5f) : new Vector3(off - i * 0.5f, y - i * 0.45f, 0f);
                    PropKit.Piece(b.T, LowPoly.Prism(10), pos, new Vector3(0.32f - i * 0.08f, len, 0.32f - i * 0.08f), PropKit.Rust * (0.8f + i * 0.15f),
                        alongX ? new Vector3(0f, 0f, 90f) : new Vector3(90f, 0f, 0f));
                }
        }

        private static void HangingHooks(PlantBuild b, int count, float lowest)
        {
            using (PropKit.Use(Surface.Metal))
                for (int i = 0; i < count; i++)
                {
                    float x = R(b.Rng, -b.Ix + 2.5f, b.Ix - 2.5f), z = R(b.Rng, -b.Iz + 2.5f, b.Iz - 2.5f);
                    float chain = b.H - lowest - 0.3f;
                    PropKit.Block(b.T, new Vector3(x, lowest + 0.3f + chain / 2f, z), new Vector3(0.04f, chain - 0.02f, 0.04f), PropKit.DarkSteel);
                    PropKit.Block(b.T, new Vector3(x, lowest + 0.15f, z), new Vector3(0.05f, 0.3f, 0.05f), PropKit.Rust);
                    PropKit.Block(b.T, new Vector3(x + 0.08f, lowest + 0.03f, z), new Vector3(0.16f, 0.04f, 0.04f), PropKit.Rust);
                }
        }

        private static void Papers(PlantBuild b, int count)
        {
            using (PropKit.Use(Surface.Clean))
                for (int i = 0; i < count; i++)
                    PropKit.Block(b.T, new Vector3(R(b.Rng, -b.Ix + 1f, b.Ix - 1f), 0.07f + i * 0.005f, R(b.Rng, -b.Iz + 1f, b.Iz - 1f)), new Vector3(0.3f, 0.003f, 0.4f),
                        new Color(0.85f, 0.83f, 0.78f), new Vector3(0f, R(b.Rng, 0f, 360f), 0f));
        }

        /// <summary>Positions to try for free-standing props: the middle, then a 3 x 3 grid.</summary>
        private static IEnumerable<Vector2> Grid(PlantBuild b, float size)
        {
            yield return Vector2.zero;
            float gx = b.Ix - PlantClear - size / 2f, gz = b.Iz - PlantClear - size / 2f;
            foreach (float x in new[] { -gx, gx, 0f })
                foreach (float z in new[] { -gz, gz, 0f })
                    if (x != 0f || z != 0f) yield return new Vector2(x, z);
        }

        /// <summary>A sign plate high on a wall that has no doorway under it.</summary>
        /// <summary>
        /// A free stretch of wall for something flat (a sign, a poster): no doorway (or its EXIT plate) under it, nothing else
        /// hung there, and no furniture in front of it if it's low enough to be hidden.
        /// </summary>
        private static bool WallSlot(PlantBuild b, float width, float y0, float y1, out PlantSide side, out float along,
            PlantSide? only = null, float? near = null)
        {
            foreach (PlantSide s in new[] { PlantSide.North, PlantSide.West, PlantSide.East, PlantSide.South })
            {
                if (only.HasValue && s != only.Value) continue;
                float run = IsNS(s) ? b.Ix : b.Iz;
                var options = new List<float>();
                if (near.HasValue) options.Add(near.Value);
                else
                    for (float x = 0f; x < run; x += 1f)
                    {
                        options.Add(x);
                        if (x > 0f) options.Add(-x);
                    }
                foreach (float a in options)
                {
                    if (Mathf.Abs(a) + width / 2f > run - 0.1f) continue;
                    if (b.Openings.Exists(o => o.Side == s && Mathf.Abs(o.Along - a) < PlantDoorW / 2f + width / 2f + 0.1f && y0 < o.Base + PlantDoorH + 0.6f)) continue;
                    if (b.WallUsed.Exists(w => w.s == s && a - width / 2f < w.a1 + 0.1f && w.a0 - 0.1f < a + width / 2f && y0 < w.y1 + 0.1f && w.y0 - 0.1f < y1)) continue;
                    bool hidden = false;
                    if (y0 < 3.1f)
                        foreach (PRect r in b.Solids)
                        {
                            float fromWall = s == PlantSide.North ? b.Iz - r.Z1 : s == PlantSide.South ? r.Z0 + b.Iz : s == PlantSide.East ? b.Ix - r.X1 : r.X0 + b.Ix;
                            float r0 = IsNS(s) ? r.X0 : r.Z0, r1 = IsNS(s) ? r.X1 : r.Z1;
                            if (fromWall < 0.7f && r0 < a + width / 2f && a - width / 2f < r1) { hidden = true; break; }
                        }
                    if (hidden) continue;
                    b.WallUsed.Add((s, a - width / 2f, a + width / 2f, y0, y1));
                    side = s;
                    along = a;
                    return true;
                }
            }
            side = PlantSide.North;
            along = 0f;
            return false;
        }

        /// <summary>A sign plate on a free stretch of wall.</summary>
        private static void WallSign(PlantBuild b, string text, float width, float height, float y, Color plate, Color ink)
        {
            if (!WallSlot(b, width, y - height / 2f, y + height / 2f, out PlantSide s, out float a)) return;
            Vector3 pos = Outward(s) * ((IsNS(s) ? b.Iz : b.Ix) - 0.04f) + (IsNS(s) ? new Vector3(a, y, 0f) : new Vector3(0f, y, a));
            SignPlate(b.T, text, pos, new Vector3(0f, Yaw(-Outward(s)), 0f), width, height, plate, ink);
        }

        /// <summary>A flat Blender piece (poster, drawing, enamel sign) hung 4 mm off a wall, its front (local -Z) facing the room.</summary>
        private static Transform HangModel(PlantBuild b, string model, float width, float height, float y, PlantSide? only = null, float? near = null)
        {
            if (!Models.Has(model)) return null;
            if (!WallSlot(b, width, y - height / 2f, y + height / 2f, out PlantSide s, out float a, only, near)) return null;
            Vector3 pos = Outward(s) * ((IsNS(s) ? b.Iz : b.Ix) - 0.004f) + (IsNS(s) ? new Vector3(a, y, 0f) : new Vector3(0f, y, a));
            Transform t = Models.Spawn(model, b.T, pos, 0f, solid: false);
            if (t != null) t.localRotation = Quaternion.LookRotation(Outward(s));
            return t;
        }

        // ---- the story pieces (WORLD-BIBLE 4.6, the horror pack): one of each per layout ----

        private static readonly HashSet<string> plantStory = new HashSet<string>();
        private static int plantCandle;

        private static bool Once(string piece) => Models.Has(piece) && plantStory.Add(piece);

        private static void PlantStory(PlantBuild b)
        {
            PlantRoom r = b.Room;
            if (!r.IsRoom) return;
            switch (r.Tier)
            {
                case 1:
                    // Up to two of the old enamel EXIT signs (Mr. Wick pointing) beside the doorway out.
                    if (r.ExitLink >= 0 && Models.Has("sign_exit_v1") && Enumerable.Count(plantStory, x => x.StartsWith("sign_exit_v1")) < 2)
                    {
                        POpening o = b.Openings.Find(x => x.Link == r.ExitLink);
                        foreach (float side in new[] { 1f, -1f })
                            if (HangModel(b, "sign_exit_v1", 0.8f, 0.3f, 2.3f, o.Side, o.Along + side * (PlantDoorW / 2f + 0.7f)) != null)
                            {
                                plantStory.Add("sign_exit_v1#" + r.Id);
                                break;
                            }
                    }
                    break;
                case 2:
                    foreach (string poster in new[] { "wick_poster_defaced", "wick_poster_torn", "poster_quiet_defaced" })
                    {
                        if (plantStory.Contains(poster) || !Models.Has(poster)) continue;
                        if (HangModel(b, poster, 0.9f, 1.25f, 1.75f) != null) plantStory.Add(poster);
                        break; // one per room
                    }
                    break;
                case 3:
                    if ((r.Kind == PlantRoomKind.ColdStore || r.Kind == PlantRoomKind.Pressure) && Models.Has("wick_statue_snuffed") && !plantStory.Contains("wick_statue_snuffed"))
                    {
                        if (FindWallSpot(b, 1.2f, 1.2f, out PlantSide s, out float a))
                        {
                            PRect rect = WallRect(b, s, a, 1.2f, 1.2f);
                            b.Solids.Add(rect);
                            SitOnFloor(Models.Spawn("wick_statue_snuffed", b.T, new Vector3((rect.X0 + rect.X1) / 2f, 0f, (rect.Z0 + rect.Z1) / 2f), FacingYaw(s)), b.T.position.y);
                            plantStory.Add("wick_statue_snuffed");
                        }
                    }
                    if (r.Kind == PlantRoomKind.Nest && Once("wax_pool_teeth"))
                        SitOnFloor(Models.Spawn("wax_pool_teeth", b.T, new Vector3(2.5f, 0f, -3f), (float)b.Rng.NextDouble() * 360f, solid: false), b.T.position.y);
                    break;
            }
        }

        /// <summary>Outdoor models are sunk a little into the ground; indoors they stand on the floor slab (no overlap with it).</summary>
        private static Transform SitOnFloor(Transform model, float floorY)
        {
            if (model == null) return null;
            float min = float.MaxValue;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) min = Mathf.Min(min, r.bounds.min.y);
            if (min < floorY - 0.001f && min > floorY - 0.5f) model.position += Vector3.up * (floorY - min + 0.002f);
            return model;
        }

        /// <summary>A Tier 3 candle against a wall: the horror pack's caged candle, candle post or stubs, else the code-built cage.</summary>
        private static void DeepCandle(PlantBuild b, PlantSide s, PRect rect)
        {
            Vector3 local = new Vector3((rect.X0 + rect.X1) / 2f, 0f, (rect.Z0 + rect.Z1) / 2f);
            string[] names = { "caged_candle", "candle_post", "candle_stubs" };
            Vector3[] flames = { new Vector3(0f, 0.42f, -0.14f), new Vector3(0f, 1.62f, 0f), new Vector3(0f, 0.18f, 0f) };
            int i = plantCandle++ % names.Length;
            Transform m = Models.Has(names[i]) ? Models.Spawn(names[i], b.T, local, FacingYaw(s) + 180f, solid: i == 1) : null;
            SitOnFloor(m, b.T.position.y);
            if (m == null)
            {
                CagedCandle(b, local);
                return;
            }
            ClearOfWalls(m);
            Light l = PointLight(m, flames[i], Candle, 4.5f, i == 2 ? 1.0f : 1.4f);
            l.gameObject.AddComponent<FurnaceFlicker>();
        }

        /// <summary>
        /// Off-centre models (the stubs) can poke a few cm into the wall they stand against when turned: step them out
        /// (3 cm gap) in whichever direction frees them, so nothing overlaps (OverlapScan).
        /// </summary>
        private static void ClearOfWalls(Transform m)
        {
            Renderer r = m.GetComponentInChildren<Renderer>();
            if (r == null) return;
            bool HitsWall()
            {
                Physics.SyncTransforms();
                Bounds bb = r.bounds;
                foreach (Collider c in Physics.OverlapBox(bb.center, bb.extents + new Vector3(0.03f, -0.02f, 0.03f), Quaternion.identity))
                    if (c.name == "Wall" || c.transform.name == "Wall") return true;
                return false;
            }
            if (!HitsWall()) return;
            Vector3 start = m.position;
            foreach (float d in new[] { 0.05f, 0.1f, 0.15f })
            foreach (Vector3 dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                m.position = start + dir * d;
                if (!HitsWall()) return;
            }
            m.position = start;
        }

        private static void PlantNote(PlantBuild b, double chance, Transform surface = null, Vector3 local = default)
        {
            if (b.Rng.NextDouble() >= chance) return;
            Lore.Page page = Lore.Plant[1 + noteCounter++ % (Lore.Plant.Length - 1)];
            if (surface != null) Note.Build(surface, local, (float)b.Rng.NextDouble() * 40f - 20f, page);
            else
            {
                Transform t = WallProp(b, "NoteStand", 0.8f, 0.6f, p => Desk(p, 0.8f, 0.6f, PropKit.Wood * 0.8f, false));
                if (t != null) Note.Build(t, new Vector3(0f, 1.1f, 0f), (float)b.Rng.NextDouble() * 40f - 20f, page);
            }
        }

        // ---- wayfinding ----

        /// <summary>
        /// The EXIT sign over the doorway that leads toward the nearest exit (breadth-first over the room graph), and a
        /// painted arrow on the floor pointing through it. In a room with an exit door, the sign is over that door.
        /// </summary>
        private static void ExitSign(PlantBuild b, PlantLayout layout)
        {
            PlantRoom r = b.Room;
            POpening target = default;
            bool found = false;
            foreach (POpening o in b.Openings)
            {
                if (r.ExitHops == 0 ? (o.Exit || o.Fire) : o.Link == r.ExitLink)
                {
                    target = o;
                    found = true;
                    if (o.Exit) break; // the front door beats the fire exit
                }
            }
            if (!found) return;
            Vector3 outward = Outward(target.Side);
            float wallFace = IsNS(target.Side) ? b.Iz : b.Ix;
            Vector3 along = IsNS(target.Side) ? new Vector3(target.Along, 0f, 0f) : new Vector3(0f, 0f, target.Along);
            float top = target.Base + PlantDoorH;
            float y = Mathf.Min(top + 0.33f, b.H - 0.25f);
            string label = target.Fire ? "FIRE EXIT" : "EXIT";
            if (b.H - top > 0.45f)
                SignPlate(b.T, label, along + outward * (wallFace - 0.04f) + Vector3.up * y, new Vector3(0f, Yaw(-outward), 0f), target.Fire ? 1.6f : 1.1f, 0.36f,
                    ExitGreen, Color.white);
            if (r.Kind == PlantRoomKind.Stairs) return;

            // The floor arrow, 1.6 m in from the doorway, pointing out through it.
            Vector3 at = along + outward * (wallFace - 1.6f) + Vector3.up * target.Base;
            float yaw = Quaternion.FromToRotation(Vector3.right, outward).eulerAngles.y;
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Piece(b.T, LowPoly.Prism(3), at + outward * 0.15f + Vector3.up * 0.060f, new Vector3(0.9f, 0.008f, 0.9f), ExitGreen, new Vector3(0f, yaw, 0f));
                PropKit.Block(b.T, at - outward * 0.55f + Vector3.up * 0.054f, IsNS(target.Side) ? new Vector3(0.22f, 0.008f, 0.8f) : new Vector3(0.8f, 0.008f, 0.22f), ExitGreen);
            }
            Paint(b.T, "EXIT", at - outward * 1.45f + Vector3.up * 0.068f, new Vector3(90f, Quaternion.LookRotation(outward).eulerAngles.y, 0f), 1.0f, 0.4f, ExitGreen * 1.1f);
        }

        // ---- exits ----

        private static void BuildLobbyExit(PlantBuild b, POpening o)
        {
            Vector3 outward = Outward(o.Side);
            float line = (IsNS(o.Side) ? b.Hz : b.Hx) - PlantWallT / 2f;
            Vector3 at = (IsNS(o.Side) ? new Vector3(o.Along, 0f, 0f) : new Vector3(0f, 0f, o.Along)) + outward * line;
            var exit = new GameObject("ExitDoor").transform;
            exit.SetParent(b.T, false);
            exit.localPosition = at + Vector3.up * (PlantDoorH / 2f);
            exit.localRotation = Quaternion.LookRotation(-outward);
            exit.gameObject.AddComponent<BoxCollider>().size = new Vector3(PlantDoorW, PlantDoorH, PlantWallT);
            using (PropKit.Use(Surface.Painted)) PropKit.Block(exit, new Vector3(0f, 0f, 0.02f), new Vector3(PlantDoorW, PlantDoorH, 0.12f), Warning * 0.85f);
            PropKit.Block(exit, new Vector3(0f, 0.25f, 0.095f), new Vector3(1.2f, 0.3f, 0.02f), new Color(0.2f, 1f, 0.4f), default, true);
            var door = exit.gameObject.AddComponent<PlantDoor>();
            door.Title = "Exit";
            door.Details = "Back out to Dross";
            door.ActionText = "E: Go outside";
            door.ArrivePosition = PlantCentre + new Vector3(0f, 0.1f, -4.5f);
            door.ArriveForward = Vector3.back;
            lobbyArrive = b.T.TransformPoint(at - outward * 2.6f + Vector3.up * 0.1f);
            lobbyForward = b.T.TransformDirection(-outward);
        }

        private static void BuildFireExitInside(PlantBuild b, POpening o)
        {
            Vector3 outward = Outward(o.Side);
            float face = IsNS(o.Side) ? b.Hz : b.Hx; // the room's outer boundary
            Vector3 along = IsNS(o.Side) ? new Vector3(o.Along, 0f, 0f) : new Vector3(0f, 0f, o.Along);
            Vector3 across = IsNS(o.Side) ? Vector3.right : Vector3.forward;
            Vector3 Sz(float a, float h, float d) => IsNS(o.Side) ? new Vector3(a, h, d) : new Vector3(d, h, a);
            // A shallow recess behind the doorway (outside the footprint: nothing of the plant is out there).
            Color dark = new Color(0.08f, 0.09f, 0.11f);
            using (PropKit.Use(Surface.Grime))
            {
                Box(b.T, "RecessFloor", along + outward * (face + 0.3f) + Vector3.down * 0.1f, Sz(PlantDoorW, 0.2f, 0.6f), new Color(0.3f, 0.29f, 0.28f));
                Box(b.T, "RecessBack", along + outward * (face + 0.65f) + Vector3.up * 1.55f, Sz(PlantDoorW + 0.4f, 3.3f, 0.1f), dark);
                Box(b.T, "RecessTop", along + outward * (face + 0.3f) + Vector3.up * (PlantDoorH + 0.15f), Sz(PlantDoorW + 0.4f, 0.3f, 0.6f), TierWall[2] * 0.8f);
                for (int s = -1; s <= 1; s += 2)
                    Box(b.T, "RecessSide", along + across * (s * (PlantDoorW / 2f + 0.1f)) + outward * (face + 0.3f) + Vector3.up * (PlantDoorH / 2f), Sz(0.2f, PlantDoorH, 0.6f),
                        TierWall[2] * 0.8f);
            }
            Vector3 doorAt = along + outward * (face - PlantWallT / 2f);
            fireExitInside = FireExit.Build(b.T, doorAt, -outward, PlantDoorW, PlantDoorH);
            fireExitArrive = b.T.TransformPoint(along + outward * (face - 2.2f) + Vector3.up * 0.1f);
            fireExitForward = b.T.TransformDirection(-outward);
        }

        // ---- vignette hooks ----

        private static void RecordVignettes(PlantBuild b)
        {
            int wall = 0;
            for (int i = 0; i < 6 && wall < 2; i++)
            {
                if (!FindWallSpot(b, 1.6f, 0.8f, out PlantSide s, out float along)) break;
                PRect rect = WallRect(b, s, along, 1.6f, 0.8f);
                b.Solids.Add(rect); // reserved for the vignette prop
                PlantVignettes.Add(new PlantVignetteAnchor
                {
                    Position = b.T.TransformPoint(new Vector3((rect.X0 + rect.X1) / 2f, 0f, (rect.Z0 + rect.Z1) / 2f)),
                    Rotation = b.T.rotation * Quaternion.Euler(0f, FacingYaw(s), 0f),
                    Tier = b.Tier, Room = b.Room.Kind, OnWall = true, Size = new Vector2(1.6f, 0.8f)
                });
                wall++;
            }
            foreach (Vector2 at in Grid(b, 2f))
            {
                PRect r = PRect.Around(at.x, at.y, 2f, 2f);
                if (!PlantFree(b, r)) continue;
                b.Solids.Add(r);
                PlantVignettes.Add(new PlantVignetteAnchor
                {
                    Position = b.T.TransformPoint(new Vector3(at.x, 0f, at.y)), Rotation = b.T.rotation, Tier = b.Tier, Room = b.Room.Kind,
                    OnWall = false, Size = new Vector2(2f, 2f)
                });
                break;
            }
        }
    }
}
