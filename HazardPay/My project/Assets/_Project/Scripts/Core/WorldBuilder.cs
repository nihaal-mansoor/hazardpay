using HazardPay.Player;
using HazardPay.World;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace HazardPay.Core
{
    /// <summary>
    /// Builds the grey-box Scrapyard Moon at runtime: terrain, scrap piles, pipes, landmarks,
    /// the ship, the summoning pad, the creature navigation mesh and the player.
    /// Built from code so the whole level can be changed without editor work.
    /// </summary>
    public static class WorldBuilder
    {
        public static readonly Vector3 ShipCenter = new Vector3(0f, 0f, -50f);
        public static readonly Vector3 PadCenter = new Vector3(0f, 0f, 62f);
        public const float MapHalfSize = 88f;

        private static WorldPalette pal;
        private static Transform world;

        private static readonly Color Ground = new Color(0.36f, 0.29f, 0.25f);
        private static readonly Color Cliff = new Color(0.29f, 0.23f, 0.2f);
        private static readonly Color Rust = new Color(0.55f, 0.3f, 0.16f);
        private static readonly Color RustDark = new Color(0.4f, 0.22f, 0.13f);
        private static readonly Color Steel = new Color(0.42f, 0.44f, 0.47f);
        private static readonly Color DarkSteel = new Color(0.22f, 0.23f, 0.25f);
        private static readonly Color Bone = new Color(0.85f, 0.82f, 0.74f);
        private static readonly Color Warning = new Color(0.85f, 0.65f, 0.1f);
        private static readonly Color RedGlow = new Color(1f, 0.15f, 0.1f);

        public static void Build(GameManager gm, WorldPalette palette)
        {
            pal = palette != null ? palette : gm.gameObject.AddComponent<WorldPalette>();
            world = new GameObject("World").transform;

            BuildSun(gm);
            BuildTerrain();
            var rng = new System.Random(1234); // Same layout every time.
            BuildScrap(rng, gm);
            BuildLandmarks();
            gm.Pad = BuildSummoningPad();
            gm.Ship = BuildShip();
            Physics.SyncTransforms(); // so scenery placement can check against what's already built
            BuildDrossSet(rng);
            BuildScenery(rng);

            // Navigation mesh: lets creatures find paths around the scrap. Built with the ship door closed,
            // so creatures can never path inside the ship.
            var surface = world.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            gm.Player = BuildPlayer(gm.Ship);
        }

        // ---------- Helpers ----------

        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Color colour,
            Vector3 euler = default, bool glow = false)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = pal.Get(colour, glow);
            return go;
        }

        private static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent != null ? parent : world, false);
            return t;
        }

        private static float R(System.Random rng, float min, float max) => (float)(rng.NextDouble() * (max - min) + min);

        private static TextMesh Sign(Transform parent, string text, Vector3 localPos, Vector3 euler, float size, Color colour)
        {
            var go = new GameObject("Sign_" + text.Split('\n')[0]);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            var tm = go.AddComponent<TextMesh>();
            tm.font = pal.hudFontBold != null ? pal.hudFontBold : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = colour;
            go.GetComponent<MeshRenderer>().sharedMaterial = pal.TextMaterial(tm.font);
            return tm;
        }

        private static Light PointLight(Transform parent, Vector3 localPos, Color colour, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        private static bool NearReservedArea(float x, float z, float margin)
        {
            if (Mathf.Abs(x - ShipCenter.x) < 13f + margin && Mathf.Abs(z - ShipCenter.z) < 15f + margin) return true;
            if (new Vector2(x - PadCenter.x, z - PadCenter.z).magnitude < 12f + margin) return true;
            if (new Vector2(x - 45f, z - 25f).magnitude < 9f + margin) return true; // tower
            if (new Vector2(x + 45f, z - 30f).magnitude < 16f + margin) return true; // skeleton
            return false;
        }

        // ---------- Parts of the world ----------

        private static void BuildSun(GameManager gm)
        {
            var go = new GameObject("Sun");
            var sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.2f;
            go.transform.rotation = Quaternion.Euler(50f, -40f, 0f);
            RenderSettings.sun = sun;
            gm.DayCycle.Sun = sun;
        }

        private static void BuildTerrain()
        {
            Transform t = Group("Terrain");
            float size = MapHalfSize * 2f + 4f;
            Box(t, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size), Ground);
            float edge = MapHalfSize + 2f;
            Box(t, "Cliff_N", new Vector3(0f, 6f, edge), new Vector3(size + 8f, 12f, 4f), Cliff);
            Box(t, "Cliff_S", new Vector3(0f, 6f, -edge), new Vector3(size + 8f, 12f, 4f), Cliff);
            Box(t, "Cliff_E", new Vector3(edge, 6f, 0f), new Vector3(4f, 12f, size + 8f), Cliff);
            Box(t, "Cliff_W", new Vector3(-edge, 6f, 0f), new Vector3(4f, 12f, size + 8f), Cliff);
        }

        private static void BuildScrap(System.Random rng, GameManager gm)
        {
            Transform scrap = Group("Scrap");
            Color[] colours = { Rust, RustDark, Steel, DarkSteel, new Color(0.5f, 0.36f, 0.26f) };

            // Level-design rules that keep the player from getting stuck (found with the StuckScan test):
            // - no tilted boxes (a tilted box leaves a wedge-shaped gap under one edge);
            // - every piece in a pile shares the pile's orientation and overlaps the base, so there are only
            //   right-angle corners, never V-shaped notches;
            // - stacked pieces sit fully on top of the base (no overhangs);
            // - pieces are at least 1.1 m tall: clearly a wall or a crate to jump on, never a "looks
            //   steppable but isn't" ledge;
            // - piles and pipes keep their distance, so there are no narrow gaps between them.
            var taken = new System.Collections.Generic.List<Vector2>();
            bool Crowded(float x, float z, float spacing)
            {
                foreach (Vector2 c in taken)
                    if ((c - new Vector2(x, z)).magnitude < spacing) return true;
                return false;
            }

            int placed = 0;
            for (int attempt = 0; attempt < 1500 && placed < 60; attempt++)
            {
                float x = R(rng, -MapHalfSize + 7f, MapHalfSize - 7f);
                float z = R(rng, -MapHalfSize + 7f, MapHalfSize - 7f);
                if (NearReservedArea(x, z, 2f) || Crowded(x, z, 12f)) continue;
                taken.Add(new Vector2(x, z));

                Transform pile = Group("Pile_" + placed, scrap);
                pile.localPosition = new Vector3(x, 0f, z);
                pile.localRotation = Quaternion.Euler(0f, R(rng, 0f, 360f), 0f);
                BuildJunkHeap(pile, rng, colours);
                placed++;
            }

            // Big pipes: Pipe Lurkers hide at their ends at night.
            Transform pipes = Group("Pipes");
            int pipeCount = 0;
            for (int attempt = 0; attempt < 600 && pipeCount < 12; attempt++)
            {
                float x = R(rng, -MapHalfSize + 12f, MapHalfSize - 12f);
                float z = R(rng, -MapHalfSize + 12f, MapHalfSize - 25f);
                if (NearReservedArea(x, z, 4f) || Crowded(x, z, 13f)) continue;
                taken.Add(new Vector2(x, z));

                GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pipe.name = "Pipe_" + pipeCount;
                pipe.transform.SetParent(pipes, false);
                float yaw = R(rng, 0f, 180f);
                pipe.transform.localPosition = new Vector3(x, 1.1f, z);
                pipe.transform.localRotation = Quaternion.Euler(0f, yaw, 90f);
                pipe.transform.localScale = new Vector3(2.2f, 5f, 2.2f);
                pipe.GetComponent<Renderer>().sharedMaterial = pal.Get(DarkSteel);

                // A round pipe lying on the ground leaves a wedge under its curve that traps the player.
                // Use flat-sided collision instead (removed immediately so the navmesh never sees the old one).
                Object.DestroyImmediate(pipe.GetComponent<Collider>());
                var flat = pipe.AddComponent<BoxCollider>();
                flat.size = new Vector3(1f, 2f, 1f);

                Vector3 axis = pipe.transform.up;
                Vector3 side = Vector3.Cross(axis, Vector3.up).normalized;
                gm.Spawner.LurkerSpots.Add(new Vector3(x, 0f, z) + axis * 6.5f);
                gm.Spawner.LurkerSpots.Add(new Vector3(x, 0f, z) - axis * 6.5f);
                gm.Spawner.LurkerSpots.Add(new Vector3(x, 0f, z) + side * 2.2f);
                pipeCount++;
            }
        }

        /// <summary>
        /// One junk heap, built from props that share the heap's orientation and touch or overlap
        /// (right-angle corners only, no gaps, no overhangs at head height or below).
        /// </summary>
        private static void BuildJunkHeap(Transform pile, System.Random rng, Color[] colours)
        {
            Color[] paint = { PropKit.FadedTeal, PropKit.FadedRed, PropKit.CompanyOrange * 0.85f, PropKit.Rust, PropKit.Steel };
            switch (rng.Next(5))
            {
                case 0: // Container yard: one or two containers, crates against the side.
                    PropKit.ShippingContainer(pile, Vector3.zero, 0f, paint[rng.Next(paint.Length)]);
                    if (rng.NextDouble() < 0.4)
                        PropKit.ShippingContainer(pile, new Vector3(0f, 0f, R(rng, -0.8f, 0.8f)), 0f, paint[rng.Next(paint.Length)], 2.62f);
                    PropKit.Crate(pile, new Vector3(1.2f + 0.6f, 0f, R(rng, -2f, 2f)), 0f, 1.2f, PropKit.Wood);
                    if (rng.NextDouble() < 0.6) PropKit.BarrelCluster(pile, new Vector3(-1.2f - 0.72f, 0f, R(rng, -2f, 2f)), 0f, rng);
                    break;

                case 1: // Crate and barrel heap.
                    PropKit.Crate(pile, Vector3.zero, 0f, 1.4f, PropKit.Wood);
                    PropKit.Crate(pile, new Vector3(0f, 1.4f, 0f), 0f, 1.1f, PropKit.Wood * 0.9f);
                    PropKit.BarrelCluster(pile, new Vector3(1.4f / 2f + 0.72f, 0f, 0f), 0f, rng);
                    PropKit.TireStack(pile, new Vector3(-1.4f / 2f - 0.47f, 0f, 0.2f), 0f);
                    break;

                case 2: // Wrecked truck with barrels.
                    PropKit.WreckedTruck(pile, Vector3.zero, 0f, paint[rng.Next(paint.Length)] * 0.8f);
                    PropKit.BarrelCluster(pile, new Vector3(0f, 0f, -2.5f - 0.72f), 0f, rng);
                    break;

                case 3: // Girders and tires.
                    PropKit.GirderStack(pile, Vector3.zero, 0f, R(rng, 5f, 7f));
                    PropKit.TireStack(pile, new Vector3(0.8f + 0.47f, 0f, R(rng, -1.5f, 1.5f)), 0f);
                    PropKit.Crate(pile, new Vector3(-0.8f - 0.6f, 0f, R(rng, -1.5f, 1.5f)), 0f, 1.2f, colours[rng.Next(colours.Length)]);
                    break;

                default: // Old-style scrap block with props around it.
                {
                    var size = new Vector3(R(rng, 2.5f, 4.5f), R(rng, 1.2f, 2.4f), R(rng, 2.5f, 4.5f));
                    Box(pile, "Scrap", new Vector3(0f, size.y / 2f, 0f), size, colours[rng.Next(colours.Length)]);
                    PropKit.BarrelCluster(pile, new Vector3(size.x / 2f + 0.72f, 0f, 0f), 0f, rng);
                    if (rng.NextDouble() < 0.5) PropKit.Crate(pile, new Vector3(0f, size.y, 0f), 0f, 1.1f, PropKit.Wood);
                    break;
                }
            }
        }

        /// <summary>Boulders, lamps, ground patches, pebbles and a ring of distant mountains.</summary>
        /// <summary>
        /// Finds a clear spot near <paramref name="desired"/> for something with the given half-size (plus clearance,
        /// so no narrow gaps form between props). Returns false if nothing nearby is free.
        /// </summary>
        private static bool FindSpot(Vector3 desired, Vector3 half, float clearance, out Vector3 spot)
        {
            Vector3 box = half + new Vector3(clearance, 0f, clearance);
            for (int ring = 0; ring < 12; ring++)
            for (int i = 0; i < (ring == 0 ? 1 : 12); i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                spot = desired + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring * 4f;
                if (Mathf.Abs(spot.x) > MapHalfSize - box.x - 2f || Mathf.Abs(spot.z) > MapHalfSize - box.z - 2f) continue;
                if (NearReservedArea(spot.x, spot.z, Mathf.Max(box.x, box.z))) continue;
                if (Physics.CheckBox(spot + Vector3.up * (half.y + 0.15f), box)) continue;
                return true;
            }
            spot = desired;
            return false;
        }

        /// <summary>
        /// The Dross set dressing (docs/art/CREATURES.md): the previous crew's wreck, rendering vats, skulls,
        /// supply pods, floodlights, signs. Everything obeys the no-stuck rules (upright boxes, >= 1.1 m tall or flat).
        /// </summary>
        private static void BuildDrossSet(System.Random rng)
        {
            Transform set = Group("DrossSet");
            void Sync() => Physics.SyncTransforms();

            // The previous crew: a crashed contractor ship with two of its crew who didn't make the launch.
            if (FindSpot(new Vector3(-55f, 0f, -30f), new Vector3(6.5f, 2.5f, 7.5f), 2f, out Vector3 wreckAt))
            {
                Transform wreck = PropKit.ShipWreck(set, wreckAt, 35f);
                CrewModel.Build(wreck, new Vector3(4.85f, 0f, -2.5f), 90f, CrewModel.Pose.Sitting, null, 1);
                CrewModel.Build(wreck, new Vector3(7.5f, 0f, 5.5f), 200f, CrewModel.Pose.FaceDown, null, 2);
                PropKit.Bones(wreck, new Vector3(8f, 0f, -1f), rng, 4);
                PropKit.SupplyPod(set, wreckAt + Quaternion.Euler(0f, 35f, 0f) * new Vector3(9f, 0f, -6f), 20f, true);
                PropKit.HazardSign(set, wreckAt + Quaternion.Euler(0f, 35f, 0f) * new Vector3(-7f, 0f, 9f), 150f);
                Sync();
            }

            // A rendering station: vats, a fuel tank, cable drums, a floodlight and barriers.
            if (FindSpot(new Vector3(52f, 0f, -45f), new Vector3(7f, 2.2f, 6f), 2.5f, out Vector3 vatsAt))
            {
                Transform station = PropKit.Root(set, "RenderStation", vatsAt, 20f);
                PropKit.RenderVat(station, new Vector3(-2.5f, 0f, 0f), 0f);
                PropKit.RenderVat(station, new Vector3(3f, 0f, 1f), 140f);
                PropKit.FuelTank(station, new Vector3(0f, 0f, -5f), 90f);
                PropKit.CableSpool(station, new Vector3(5.5f, 0f, -4.5f), 30f);
                PropKit.FloodlightTower(station, new Vector3(-6f, 0f, 4f), 120f);
                Sync();
            }

            // Skulls and bones: the food chain, and landmarks you can navigate by.
            Vector3[] skulls = { new Vector3(20f, 0f, 55f), new Vector3(-62f, 0f, 60f), new Vector3(62f, 0f, 62f) };
            foreach (Vector3 s in skulls)
            {
                float scale = R(rng, 0.85f, 1.25f);
                if (!FindSpot(s, new Vector3(1.4f, 1f, 1.8f) * scale, 2.5f, out Vector3 at)) continue;
                PropKit.Skull(set, at, R(rng, 0f, 360f), scale);
                PropKit.Bones(set, at + new Vector3(2.5f, 0f, 1f), rng, 5);
                Sync();
            }

            // Supply pods dropped by Tallow & Sons, scattered across the field.
            Vector3[] pods = { new Vector3(-28f, 0f, -12f), new Vector3(30f, 0f, 5f), new Vector3(-12f, 0f, 30f), new Vector3(40f, 0f, 45f), new Vector3(-48f, 0f, 5f) };
            foreach (Vector3 p in pods)
            {
                if (!FindSpot(p, new Vector3(0.7f, 1.1f, 0.7f), 2.5f, out Vector3 at)) continue;
                PropKit.SupplyPod(set, at, R(rng, 0f, 360f), rng.NextDouble() < 0.4);
                Sync();
            }

            // Floodlights: pools of white light at night, away from the sodium lamps on the main path.
            Vector3[] floods = { new Vector3(-30f, 0f, -40f), new Vector3(28f, 0f, 30f), new Vector3(-25f, 0f, 50f), new Vector3(60f, 0f, 5f) };
            foreach (Vector3 f in floods)
            {
                if (!FindSpot(f, new Vector3(0.6f, 3.6f, 0.6f), 2.5f, out Vector3 at)) continue;
                PropKit.FloodlightTower(set, at, R(rng, 0f, 360f));
                Sync();
            }

            // Warning signs and barrier lines: corporate rules in a place nobody follows them.
            Vector3[] signs = { new Vector3(15f, 0f, -20f), new Vector3(-18f, 0f, 8f), new Vector3(35f, 0f, -10f), new Vector3(-40f, 0f, 45f), new Vector3(10f, 0f, 48f), new Vector3(-8f, 0f, -60f) };
            foreach (Vector3 s in signs)
            {
                if (!FindSpot(s, new Vector3(0.3f, 1.2f, 0.3f), 2f, out Vector3 at)) continue;
                PropKit.HazardSign(set, at, R(rng, 0f, 360f));
                Sync();
            }
            Vector3[] barriers = { new Vector3(-35f, 0f, 20f), new Vector3(22f, 0f, -55f), new Vector3(-60f, 0f, -60f) };
            foreach (Vector3 b in barriers)
            {
                float yaw = R(rng, 0f, 180f);
                if (!FindSpot(b, new Vector3(3.5f, 0.6f, 3.5f), 2f, out Vector3 at)) continue;
                Transform line = PropKit.Root(set, "BarrierLine", at, yaw);
                PropKit.Barrier(line, new Vector3(-2.25f, 0f, 0f), 0f); // two flush barriers: one 4.4 m wall
                PropKit.Barrier(line, new Vector3(-0.05f, 0f, 0f), 0f);
                Sync();
            }

            // Fuel tanks and cable drums as smaller clutter.
            for (int i = 0; i < 4; i++)
            {
                var want = new Vector3(R(rng, -70f, 70f), 0f, R(rng, -70f, 70f));
                bool tank = i % 2 == 0;
                if (!FindSpot(want, tank ? new Vector3(2.1f, 0.9f, 2.1f) : new Vector3(0.8f, 0.7f, 0.8f), 2.5f, out Vector3 at)) continue;
                if (tank) PropKit.FuelTank(set, at, R(rng, 0f, 360f));
                else PropKit.CableSpool(set, at, R(rng, 0f, 360f));
                Sync();
            }
        }

        private static void BuildScenery(System.Random rng)
        {
            Transform scenery = Group("Scenery");

            // Boulders, spaced out so they never form narrow gaps with each other.
            var placedRocks = new System.Collections.Generic.List<Vector2>();
            for (int attempt = 0; attempt < 400 && placedRocks.Count < 22; attempt++)
            {
                float x = R(rng, -MapHalfSize + 6f, MapHalfSize - 6f);
                float z = R(rng, -MapHalfSize + 6f, MapHalfSize - 6f);
                if (NearReservedArea(x, z, 3f)) continue;
                bool crowded = false;
                foreach (Vector2 p in placedRocks) if ((p - new Vector2(x, z)).magnitude < 9f) crowded = true;
                // Keep clear of heaps and pipes (the box starts above the ground so the ground doesn't count).
                if (crowded || Physics.CheckBox(new Vector3(x, 2f, z), new Vector3(4.5f, 1.5f, 4.5f))) continue;
                placedRocks.Add(new Vector2(x, z));
                float s = R(rng, 1.6f, 3.4f);
                PropKit.Boulder(scenery, new Vector3(x, 0f, z), new Vector3(s * R(rng, 0.9f, 1.3f), s * R(rng, 0.7f, 1f), s), rng.Next(1000));
            }

            Physics.SyncTransforms();

            // Sodium lamps: landmarks that light the way at night (ship to summoning site, and a few strays).
            var lamps = new[]
            {
                new Vector3(6.5f, 0f, -28f), new Vector3(6.5f, 0f, -6f), new Vector3(6.5f, 0f, 16f), new Vector3(6.5f, 0f, 38f),
                new Vector3(40f, 0f, 18f), new Vector3(-40f, 0f, 22f), new Vector3(-30f, 0f, -45f), new Vector3(32f, 0f, -40f)
            };
            foreach (Vector3 lamp in lamps)
            {
                // Nudge sideways until the spot is clear of heaps.
                Vector3 spot = lamp;
                for (int tries = 0; tries < 6 && Physics.CheckBox(spot + Vector3.up * 2f, new Vector3(0.8f, 1.5f, 0.8f)); tries++)
                    spot += new Vector3(2.5f, 0f, 0f);
                PropKit.LampPost(scenery, spot, -90f);
            }

            // Ground variety: oil stains and dusty patches (visual only).
            for (int i = 0; i < 45; i++)
            {
                float x = R(rng, -MapHalfSize + 3f, MapHalfSize - 3f);
                float z = R(rng, -MapHalfSize + 3f, MapHalfSize - 3f);
                bool oil = rng.NextDouble() < 0.5;
                PropKit.GroundPatch(scenery, new Vector3(x, 0f, z), R(rng, 2f, 7f),
                    oil ? PropKit.Oil * 1.4f : new Color(0.45f, 0.37f, 0.3f), R(rng, 0f, 360f));
            }

            // Pebbles (visual only, too small to block anything).
            for (int i = 0; i < 90; i++)
            {
                float x = R(rng, -MapHalfSize + 2f, MapHalfSize - 2f);
                float z = R(rng, -MapHalfSize + 2f, MapHalfSize - 2f);
                float s = R(rng, 0.15f, 0.35f);
                PropKit.Boulder(scenery, new Vector3(x, 0f, z), new Vector3(s, s * 0.6f, s), rng.Next(1000), false);
            }

            // Distant mountains above the cliff walls, so the horizon isn't a flat line (visual only).
            Transform backdrop = Group("Backdrop");
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f + R(rng, -0.08f, 0.08f);
                float dist = R(rng, 105f, 135f);
                float w = R(rng, 30f, 55f), h = R(rng, 18f, 45f);
                PropKit.Boulder(backdrop, new Vector3(Mathf.Cos(a) * dist, -2f, Mathf.Sin(a) * dist), new Vector3(w, h, w), rng.Next(1000), false);
            }
        }

        private static void BuildLandmarks()
        {
            // Crashed tower: visible from most of the map, helps navigation.
            Transform tower = Group("CrashedTower");
            tower.localPosition = new Vector3(45f, 0f, 25f);
            // A slight lean only: a steeply tilted box leaves an overhang at its foot that traps the player.
            Box(tower, "Tower", new Vector3(0f, 13.5f, 0f), new Vector3(5f, 28f, 5f), Steel, new Vector3(0f, 20f, 8f));
            Box(tower, "TowerTop", new Vector3(-1.8f, 27.6f, 0.7f), new Vector3(7f, 2f, 7f), DarkSteel, new Vector3(0f, 20f, 18f));
            PointLight(tower, new Vector3(-2.1f, 29.2f, 0.8f), RedGlow, 30f, 3f);
            Box(tower, "Beacon", new Vector3(-2.1f, 29f, 0.8f), new Vector3(0.6f, 0.6f, 0.6f), RedGlow, default, true);

            // Giant skeleton.
            Transform skeleton = Group("Skeleton");
            skeleton.localPosition = new Vector3(-45f, 0f, 30f);
            skeleton.localRotation = Quaternion.Euler(0f, 15f, 0f);
            // Spine and skull sit flat on the ground (no gap underneath to wedge into).
            Box(skeleton, "Spine", new Vector3(0f, 0.7f, 0f), new Vector3(1.4f, 1.4f, 26f), Bone);
            Box(skeleton, "Skull", new Vector3(0f, 1.5f, 15f), new Vector3(3.5f, 3f, 4.5f), Bone);
            // Ribs arc outwards from above the spine and never come below head height,
            // so you can walk under and beside them without bumping or getting wedged.
            for (int i = 0; i < 8; i++)
            {
                float z = -10f + i * 3f;
                Box(skeleton, "Rib_L" + i, new Vector3(-2.85f, 5.06f, z), new Vector3(0.5f, 7f, 0.5f), Bone, new Vector3(0f, 0f, 38f));
                Box(skeleton, "Rib_R" + i, new Vector3(2.85f, 5.06f, z), new Vector3(0.5f, 7f, 0.5f), Bone, new Vector3(0f, 0f, -38f));
            }

            // Signpost outside the ship pointing north to the summoning site.
            Transform post = Group("Signpost");
            post.localPosition = ShipCenter + new Vector3(4f, 0f, 14f);
            Box(post, "Post", new Vector3(0f, 1.2f, 0f), new Vector3(0.2f, 2.4f, 0.2f), DarkSteel);
            Box(post, "Board", new Vector3(0f, 2.2f, 0f), new Vector3(2.6f, 0.7f, 0.1f), Warning);
            Sign(post, "SUMMONING SITE\nNORTH ^", new Vector3(0f, 2.2f, -0.07f), Vector3.zero, 0.05f, Color.black);
        }

        private static SummoningPad BuildSummoningPad()
        {
            Transform root = Group("SummoningPad");
            root.localPosition = PadCenter;
            Box(root, "Platform", new Vector3(0f, 0.1f, 0f), new Vector3(12f, 0.2f, 12f), DarkSteel);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Box(root, "Rune" + i, new Vector3(Mathf.Cos(a) * 5f, 0.25f, Mathf.Sin(a) * 5f),
                    new Vector3(0.7f, 0.1f, 0.7f), RedGlow, new Vector3(0f, -a * Mathf.Rad2Deg, 0f), true);
            }
            PointLight(root, new Vector3(0f, 3f, 0f), RedGlow, 18f, 2f);

            // Standing stones around the site, and old bones.
            for (int i = 0; i < 7; i++)
            {
                float a = (i + 0.5f) / 7f * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.Sin(a) + 1f) < 0.35f) continue; // leave the south side open (the way in)
                PropKit.Boulder(root, new Vector3(Mathf.Cos(a) * 8.5f, 0f, Mathf.Sin(a) * 8.5f),
                    new Vector3(1.3f, 3.5f + (i % 3) * 1.2f, 1.3f), 500 + i);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.1f;
                PropKit.Block(root, new Vector3(Mathf.Cos(a) * 5.4f, 0.25f, Mathf.Sin(a) * 5.4f), new Vector3(0.18f, 0.12f, 1.2f),
                    PropKit.Bone, new Vector3(0f, a * 57f, 0f));
            }

            Transform altarGroup = Group("Altar", root);
            altarGroup.localPosition = new Vector3(0f, 0f, -4f);
            Box(altarGroup, "AltarBlock", new Vector3(0f, 0.8f, 0f), new Vector3(1.4f, 1.4f, 1.4f), Rust);
            Box(altarGroup, "AltarGlow", new Vector3(0f, 1.55f, 0f), new Vector3(0.8f, 0.1f, 0.8f), RedGlow, default, true);
            Sign(altarGroup, "SUMMONING SITE", new Vector3(0f, 2.6f, 0f), Vector3.zero, 0.06f, new Color(1f, 0.4f, 0.3f));

            var spawn = new GameObject("BossSpawn").transform;
            spawn.SetParent(root, false);
            spawn.localPosition = new Vector3(0f, 0f, 6f);

            var pad = altarGroup.gameObject.AddComponent<SummoningPad>();
            pad.BossSpawnPoint = spawn;
            return pad;
        }

        private static Ship BuildShip()
        {
            Transform root = Group("Ship");
            root.localPosition = ShipCenter;

            Color hull = new Color(0.5f, 0.52f, 0.56f);
            Color floor = new Color(0.2f, 0.21f, 0.23f);

            Box(root, "Floor", new Vector3(0f, 0.02f, 0f), new Vector3(12.8f, 0.04f, 16.8f), floor);
            Box(root, "Wall_Back", new Vector3(0f, 2f, -8.2f), new Vector3(12.8f, 4f, 0.4f), hull);
            Box(root, "Wall_Left", new Vector3(-6.2f, 2f, 0f), new Vector3(0.4f, 4f, 16.8f), hull);
            Box(root, "Wall_Right", new Vector3(6.2f, 2f, 0f), new Vector3(0.4f, 4f, 16.8f), hull);
            Box(root, "Wall_Front_L", new Vector3(-3.95f, 2f, 8.2f), new Vector3(4.9f, 4f, 0.4f), hull);
            Box(root, "Wall_Front_R", new Vector3(3.95f, 2f, 8.2f), new Vector3(4.9f, 4f, 0.4f), hull);
            Box(root, "Lintel", new Vector3(0f, 3.5f, 8.2f), new Vector3(3f, 1f, 0.4f), hull);
            Box(root, "Roof", new Vector3(0f, 4.1f, 0f), new Vector3(12.8f, 0.2f, 16.8f), hull);
            GameObject door = Box(root, "Door", new Vector3(0f, 1.5f, 8.2f), new Vector3(3f, 3f, 0.3f), Warning);
            Box(root, "DoorLight_L", new Vector3(-1.9f, 3.3f, 8.45f), new Vector3(0.25f, 0.25f, 0.1f), RedGlow, default, true);
            Box(root, "DoorLight_R", new Vector3(1.9f, 3.3f, 8.45f), new Vector3(0.25f, 0.25f, 0.1f), RedGlow, default, true);

            // Landing struts.
            foreach (var p in new[] { new Vector3(-6.6f, 0f, -8.6f), new Vector3(6.6f, 0f, -8.6f), new Vector3(-6.6f, 0f, 8.6f), new Vector3(6.6f, 0f, 8.6f) })
                Box(root, "Strut", p + new Vector3(0f, 1f, 0f), new Vector3(0.6f, 2f, 0.6f), DarkSteel);

            // ---- Stations: every routine job is one E (see docs/LOOK-AND-FEEL.md, section 1) ----
            Color companyOrange = new Color(0.95f, 0.45f, 0.1f);
            Color screenGreen = new Color(0.3f, 1f, 0.5f);

            // Quota board (back wall): quota, days, scrip, what to do next. Zero inputs.
            Box(root, "MonitorPanel", new Vector3(0f, 3.0f, -7.97f), new Vector3(4.8f, 1.5f, 0.05f), new Color(0.03f, 0.06f, 0.04f));
            TextMesh monitorText = Sign(root, "", new Vector3(0f, 3.0f, -7.93f), new Vector3(0f, 180f, 0f), 0.028f, screenGreen);
            root.gameObject.AddComponent<ContractMonitor>().Screen = monitorText;

            // Terminal = the store (Requisitions): E opens it, one click (or number key) buys.
            Transform station = Group("TerminalStation", root);
            station.localPosition = new Vector3(0f, 0f, -7.3f);
            Box(station, "Desk", new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 0.9f), DarkSteel);
            Box(station, "Screen", new Vector3(0f, 1.55f, -0.3f), new Vector3(1.7f, 1f, 0.08f), new Color(0.1f, 0.9f, 0.4f), default, true);
            station.gameObject.AddComponent<Terminal>();
            Sign(root, Names.StoreUpper, new Vector3(0f, 2.15f, -7.75f), new Vector3(0f, 180f, 0f), 0.025f, companyOrange);

            // Deposit chute (back left, next to the cargo hold): E sells everything.
            Transform chute = Group("DepositChute", root);
            chute.localPosition = new Vector3(-4.3f, 0f, -7.1f);
            Box(chute, "Body", new Vector3(0f, 0.7f, 0f), new Vector3(2f, 1.4f, 1.1f), companyOrange);
            Box(chute, "Slot", new Vector3(0f, 1.15f, 0.56f), new Vector3(1.4f, 0.18f, 0.04f), new Color(1f, 0.8f, 0.2f), default, true);
            chute.gameObject.AddComponent<DepositChute>();
            Sign(chute, "INTAKE CHUTE\nE: SELL ALL", new Vector3(0f, 1.95f, 0.5f), new Vector3(0f, 180f, 0f), 0.03f, Color.white);

            // Launch lever (front right, by the door): hold E to land or launch.
            Transform lever = Group("LaunchLever", root);
            lever.localPosition = new Vector3(3.6f, 0f, 6.4f);
            Box(lever, "Pedestal", new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 1f, 0.7f), DarkSteel);
            var pivot = new GameObject("HandlePivot").transform;
            pivot.SetParent(lever, false);
            pivot.localPosition = new Vector3(0f, 1.0f, 0f);
            GameObject handle = Box(pivot, "Handle", new Vector3(0f, 0.35f, 0f), new Vector3(0.12f, 0.7f, 0.12f), new Color(0.3f, 1f, 0.4f), default, true);
            var leverComponent = lever.gameObject.AddComponent<LaunchLever>();
            leverComponent.Handle = pivot;
            leverComponent.HandleRenderer = handle.GetComponent<Renderer>();
            Sign(lever, "LAUNCH LEVER\nHOLD E", new Vector3(0f, 2.05f, -0.4f), Vector3.zero, 0.025f, Color.white);

            // Shift Clock (right wall, by the door): hold E to wait aboard until the night shift.
            Transform clock = Group("ShiftClock", root);
            clock.localPosition = new Vector3(5.92f, 0f, 4.2f);
            Box(clock, "Panel", new Vector3(0f, 1.75f, 0f), new Vector3(0.12f, 1.0f, 1.3f), new Color(0.12f, 0.13f, 0.15f));
            Box(clock, "Bezel", new Vector3(-0.02f, 2.32f, 0f), new Vector3(0.1f, 0.14f, 1.3f), companyOrange);
            Box(clock, "NightLamp", new Vector3(-0.07f, 1.32f, 0f), new Vector3(0.04f, 0.1f, 0.9f), new Color(0.3f, 0.45f, 1f), default, true);
            var shiftClock = clock.gameObject.AddComponent<ShiftClock>();
            shiftClock.Face = Sign(clock, "--:--", new Vector3(-0.08f, 1.78f, 0f), new Vector3(0f, 90f, 0f), 0.05f, new Color(1f, 0.75f, 0.3f));
            Sign(clock, "SHIFT CLOCK", new Vector3(-0.08f, 2.32f, 0f), new Vector3(0f, 90f, 0f), 0.018f, new Color(0.1f, 0.06f, 0.03f));
            Sign(clock, "HOLD E: WAIT FOR NIGHT", new Vector3(-0.08f, 1.47f, 0f), new Vector3(0f, 90f, 0f), 0.014f, Color.white);

            // Star map (front left): hold E to travel once a new planet is unlocked.
            Transform map = Group("StarMap", root);
            map.localPosition = new Vector3(-3.6f, 0f, 6.4f);
            Box(map, "Table", new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 1.2f), DarkSteel);
            GameObject planet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            planet.name = "Hologram";
            planet.transform.SetParent(map, false);
            planet.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            planet.transform.localScale = Vector3.one * 0.6f;
            planet.GetComponent<Renderer>().sharedMaterial = pal.Get(new Color(0.3f, 0.8f, 1f), true);
            map.gameObject.AddComponent<StarMap>().Hologram = planet.transform;
            Sign(map, "NAV TABLE", new Vector3(0f, 2.1f, -0.4f), Vector3.zero, 0.025f, Color.white);

            // Cargo hold marking.
            Box(root, "CargoFrame", new Vector3(-3.9f, 0.045f, -2.5f), new Vector3(3.4f, 0.02f, 7f), Warning);
            Box(root, "CargoInner", new Vector3(-3.9f, 0.05f, -2.5f), new Vector3(3f, 0.02f, 6.6f), floor);
            Sign(root, "CARGO HOLD\nitems left here are safe", new Vector3(-5.95f, 2.4f, -2.5f), new Vector3(0f, -90f, 0f), 0.035f, Warning);
            Sign(root, Names.CorpUpper + " VALUES YOUR SACRIFICE", new Vector3(-5.95f, 3.4f, 3f), new Vector3(0f, -90f, 0f), 0.03f, Color.white);
            Sign(root, Names.Ship.ToUpper() + "\nT&S CONTRACT VESSEL 7", new Vector3(0f, 4.9f, 8.45f), new Vector3(0f, 180f, 0f), 0.06f, Color.white);

            BuildNoticeBoard(root, companyOrange);

            DressShip(root, companyOrange);

            PointLight(root, new Vector3(0f, 3.6f, -4f), new Color(1f, 0.85f, 0.65f), 12f, 4f);
            PointLight(root, new Vector3(0f, 3.6f, 3.5f), new Color(1f, 0.85f, 0.65f), 12f, 3.5f);
            PointLight(root, new Vector3(0f, 3.3f, 9.5f), new Color(1f, 0.8f, 0.5f), 10f, 1.5f); // Porch light.

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetParent(root, false);
            spawn.localPosition = new Vector3(2.5f, 0.1f, -1f);
            spawn.localRotation = Quaternion.identity;

            var ship = root.gameObject.AddComponent<Ship>();
            ship.Door = door.transform;
            ship.DoorClosedLocal = door.transform.localPosition;
            ship.DoorOpenLocal = door.transform.localPosition + new Vector3(3.1f, 0f, 0f);
            ship.Interior = new Bounds(ShipCenter + new Vector3(0f, 2f, 0f), new Vector3(12f, 4.2f, 16f));
            ship.SpawnPoint = spawn;
            return ship;
        }

        /// <summary>
        /// The notice board on the inside of the front wall, facing you when you spawn: the whole loop in six lines.
        /// Readable just by looking at it (zero inputs), so the start screen doesn't need instructions.
        /// </summary>
        private static void BuildNoticeBoard(Transform root, Color companyOrange)
        {
            const float x = -3.95f, y = 3.12f, z = 7.97f;
            PropKit.Block(root, new Vector3(x, y, z), new Vector3(3.7f, 1.6f, 0.04f), new Color(0.16f, 0.2f, 0.25f));
            PropKit.Block(root, new Vector3(x, y + 0.67f, z - 0.01f), new Vector3(3.7f, 0.26f, 0.04f), companyOrange);
            Sign(root, Names.CorpUpper + "  ·  NEW HIRE ORIENTATION", new Vector3(x, y + 0.67f, z - 0.04f), Vector3.zero, 0.02f, new Color(0.1f, 0.06f, 0.03f));

            const string y1 = "<color=#F2EB78>";
            const string end = "</color>";
            string body =
                $"{y1}1  LAND{end}   hold E on the launch lever\n" +
                $"{y1}2  HUNT{end}   hit the glowing weak points\n" +
                $"{y1}3  HARVEST{end}   hold E on a carcass\n" +
                $"{y1}4  SELL{end}   E at the intake chute\n" +
                $"{y1}5  QUOTA{end}   pay it by day 3, or be ejected\n" +
                $"{y1}6  LAUNCH{end}   04:00 sharp. We don't wait.";
            TextMesh text = Sign(root, body, new Vector3(x - 1.7f, y - 0.04f, z - 0.04f), Vector3.zero, 0.021f, Color.white);
            text.anchor = TextAnchor.MiddleLeft;
            text.alignment = TextAlignment.Left;
            text.lineSpacing = 1.05f;
            Sign(root, "Night shifts earn HAZARD PAY: loot is worth 50% more.", new Vector3(x, y - 0.66f, z - 0.04f), Vector3.zero, 0.0165f,
                new Color(0.55f, 0.85f, 1f));
        }

        /// <summary>Decoration for the ship, inside and out. Visual only, except the lockers and crates.</summary>
        private static void DressShip(Transform root, Color companyOrange)
        {
            // Outside: hazard stripes around the door.
            for (int i = 0; i < 6; i++)
            {
                Color c = i % 2 == 0 ? PropKit.HazardYellow : PropKit.Oil;
                PropKit.Block(root, new Vector3(-1.62f, 0.25f + i * 0.5f, 8.43f), new Vector3(0.22f, 0.5f, 0.04f), c);
                PropKit.Block(root, new Vector3(1.62f, 0.25f + i * 0.5f, 8.43f), new Vector3(0.22f, 0.5f, 0.04f), i % 2 == 0 ? PropKit.Oil : PropKit.HazardYellow);
            }

            // Outside: Tallow & Sons logo plates on the front, an orange band along the sides.
            PropKit.Block(root, new Vector3(-3.95f, 2.2f, 8.43f), new Vector3(2.4f, 2.4f, 0.04f), companyOrange);
            PropKit.Piece(root, LowPoly.Prism(16), new Vector3(-3.95f, 2.4f, 8.47f), new Vector3(1.5f, 0.03f, 1.5f), Color.white, new Vector3(90f, 0f, 0f));
            Sign(root, "TALLOW\n& SONS", new Vector3(-3.95f, 2.4f, 8.5f), new Vector3(0f, 180f, 0f), 0.04f, companyOrange * 0.8f);
            Sign(root, "CAUTION\nCREW MAY BE\nEJECTED", new Vector3(3.95f, 2.2f, 8.45f), new Vector3(0f, 180f, 0f), 0.03f, PropKit.HazardYellow);
            PropKit.Block(root, new Vector3(-6.43f, 2.9f, 0f), new Vector3(0.04f, 0.4f, 16.8f), companyOrange);
            PropKit.Block(root, new Vector3(6.43f, 2.9f, 0f), new Vector3(0.04f, 0.4f, 16.8f), companyOrange);

            // Roof: antenna with a dish and a red beacon, and vents.
            PropKit.Piece(root, LowPoly.Prism(6), new Vector3(4f, 5.7f, -5f), new Vector3(0.14f, 3f, 0.14f), PropKit.DarkSteel);
            PropKit.Piece(root, LowPoly.Prism(12), new Vector3(4f, 6.5f, -4.6f), new Vector3(1.3f, 0.12f, 1.3f), PropKit.Steel, new Vector3(-55f, 0f, 0f));
            PropKit.Block(root, new Vector3(4f, 7.25f, -5f), new Vector3(0.2f, 0.2f, 0.2f), new Color(1f, 0.15f, 0.1f), default, true);
            PropKit.Block(root, new Vector3(-3f, 4.45f, -4f), new Vector3(1.2f, 0.5f, 1.2f), PropKit.DarkSteel);
            PropKit.Block(root, new Vector3(-3f, 4.45f, 2f), new Vector3(1.2f, 0.5f, 1.2f), PropKit.DarkSteel);

            // Inside: ceiling pipes.
            Mesh pipe = LowPoly.Prism(8);
            PropKit.Piece(root, pipe, new Vector3(-4.6f, 3.75f, 0f), new Vector3(0.28f, 16f, 0.28f), PropKit.Steel, new Vector3(90f, 0f, 0f));
            PropKit.Piece(root, pipe, new Vector3(4.8f, 3.75f, 0f), new Vector3(0.22f, 16f, 0.22f), companyOrange * 0.8f, new Vector3(90f, 0f, 0f));
            PropKit.Piece(root, pipe, new Vector3(4.4f, 3.8f, 0f), new Vector3(0.14f, 16f, 0.14f), PropKit.DarkSteel, new Vector3(90f, 0f, 0f));

            // Inside: a row of crew lockers on the right wall (one solid block).
            Transform lockers = PropKit.Root(root, "Lockers", new Vector3(5.72f, 0f, -3f));
            for (int i = 0; i < 7; i++)
            {
                float z = -2.25f + i * 0.75f;
                PropKit.Block(lockers, new Vector3(0f, 1f, z), new Vector3(0.55f, 2f, 0.72f), i % 3 == 0 ? PropKit.FadedTeal : PropKit.DarkSteel);
                PropKit.Block(lockers, new Vector3(-0.28f, 1.55f, z), new Vector3(0.02f, 0.12f, 0.4f), PropKit.Oil);   // vents
                PropKit.Block(lockers, new Vector3(-0.28f, 1.0f, z + 0.25f), new Vector3(0.03f, 0.25f, 0.05f), PropKit.Steel); // handle
            }
            PropKit.Solid(lockers, new Vector3(0f, 1f, 0f), new Vector3(0.55f, 2f, 5.25f));
            Sign(root, "CREW LOCKERS", new Vector3(5.42f, 2.3f, -3f), new Vector3(0f, 90f, 0f), 0.025f, Color.white);

            // Inside: spare crates by the star map; hazard stripes on the floor at the door.
            PropKit.Crate(root, new Vector3(-5.35f, 0f, 3.2f), 0f, 1.1f, PropKit.Wood);
            for (int i = 0; i < 6; i++)
                PropKit.Block(root, new Vector3(-1.25f + i * 0.5f, 0.045f, 7.6f), new Vector3(0.5f, 0.01f, 0.4f),
                    i % 2 == 0 ? PropKit.HazardYellow : PropKit.Oil);
        }

        private static PlayerRefs BuildPlayer(Ship ship)
        {
            var go = new GameObject("Player");
            go.transform.SetPositionAndRotation(ship.SpawnPoint.position, ship.SpawnPoint.rotation);
            // "Ignore Raycast" layer: the camera sits inside the player's capsule, so without this every
            // look/shoot/interact ray aimed downward would hit the player's own body.
            go.layer = 2;

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.05f;       // about 15% of the radius, as Unity recommends
            cc.minMoveDistance = 0f;    // never ignore small moves (a common cause of sticking)

            var camGo = new GameObject("PlayerCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.AddComponent<AudioListener>();

            var refs = go.AddComponent<PlayerRefs>();
            go.AddComponent<PlayerHealth>();
            go.AddComponent<PlayerMovement>();
            go.AddComponent<PlayerLook>();
            var inventory = go.AddComponent<PlayerInventory>();
            go.AddComponent<PlayerInteractor>();
            go.AddComponent<WeaponController>();
            go.AddComponent<PlayerFlashlight>();
            inventory.Initialise();
            return refs;
        }
    }
}
