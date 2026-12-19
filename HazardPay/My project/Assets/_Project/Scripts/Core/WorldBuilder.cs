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
    public static partial class WorldBuilder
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
            BuildSites(gm, rng);              // named places first (docs/LEVEL-DESIGN.md); filler avoids them
            Physics.SyncTransforms();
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
            go.GetComponent<Renderer>().sharedMaterial = glow ? pal.Get(colour, true) : pal.Get(colour, PropKit.CurrentSurface);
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
            // The named sites (and the ribcage landmark) are designed spaces: filler stays out of them.
            foreach (SiteInfo s in Sites.All)
                if (!s.Hidden && new Vector2(x - s.Centre.x, z - s.Centre.z).magnitude < s.Radius + 2f + margin) return true;
            // Keep the path from the ship to the crater (sodium lamps along x = 6.5) clear.
            if (Mathf.Abs(x - 4f) < 5f + margin && z > ShipCenter.z && z < PadCenter.z) return true;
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
            using (PropKit.Use(Surface.Ground))
            Box(t, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size), Ground);
            float edge = MapHalfSize + 2f;
            using var rock = PropKit.Use(Surface.Rock);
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
            for (int attempt = 0; attempt < 1500 && placed < 16; attempt++) // a few heaps of cover between the sites
            {
                float x = R(rng, -MapHalfSize + 7f, MapHalfSize - 7f);
                float z = R(rng, -MapHalfSize + 7f, MapHalfSize - 7f);
                if (NearReservedArea(x, z, 2f) || Crowded(x, z, 16f)) continue;
                taken.Add(new Vector2(x, z));

                Transform pile = Group("Pile_" + placed, scrap);
                pile.localPosition = new Vector3(x, 0f, z);
                pile.localRotation = Quaternion.Euler(0f, R(rng, 0f, 360f), 0f);
                BuildJunkHeap(pile, rng, colours);
                placed++;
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
            // Signpost outside the ship pointing north to the summoning site.
            Transform post = Group("Signpost");
            post.localPosition = ShipCenter + new Vector3(4f, 0f, 14f);
            Box(post, "Post", new Vector3(0f, 1.2f, 0f), new Vector3(0.2f, 2.4f, 0.2f), DarkSteel);
            SignPlate(post, "BURROW CRATER  >>  NORTH", new Vector3(0f, 2.2f, -0.12f), Vector3.zero, 2.6f, 0.5f, Warning, Ink);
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

            var spawn = new GameObject("BossSpawn").transform;
            spawn.SetParent(root, false);
            spawn.localPosition = new Vector3(0f, 0f, 6f);

            var pad = altarGroup.gameObject.AddComponent<SummoningPad>();
            pad.BossSpawnPoint = spawn;
            return pad;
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
