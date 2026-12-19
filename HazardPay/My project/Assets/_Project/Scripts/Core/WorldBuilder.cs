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
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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

                var baseSize = new Vector3(R(rng, 2.5f, 5f), R(rng, 1.1f, 2.6f), R(rng, 2.5f, 5f));
                Box(pile, "Scrap", new Vector3(0f, baseSize.y / 2f, 0f), baseSize, colours[rng.Next(colours.Length)]);

                int extras = rng.Next(1, 4);
                for (int p = 0; p < extras; p++)
                {
                    Vector3 size, pos;
                    if (rng.NextDouble() < 0.4)
                    {
                        // On top, fully supported by the base.
                        size = new Vector3(R(rng, 0.8f, baseSize.x * 0.7f), R(rng, 0.8f, 1.8f), R(rng, 0.8f, baseSize.z * 0.7f));
                        float px = R(rng, -(baseSize.x - size.x) / 2f, (baseSize.x - size.x) / 2f);
                        float pz = R(rng, -(baseSize.z - size.z) / 2f, (baseSize.z - size.z) / 2f);
                        pos = new Vector3(px, baseSize.y + size.y / 2f, pz);
                    }
                    else
                    {
                        // Against one side, overlapping the base by 0.6 m.
                        size = new Vector3(R(rng, 1.2f, 3f), R(rng, 1.1f, baseSize.y + 0.8f), R(rng, 1.2f, 3f));
                        bool alongX = rng.NextDouble() < 0.5;
                        float sign = rng.NextDouble() < 0.5 ? -1f : 1f;
                        if (alongX)
                        {
                            float slide = Mathf.Max(0f, (baseSize.z - size.z) / 2f);
                            pos = new Vector3(sign * (baseSize.x / 2f + size.x / 2f - 0.6f), size.y / 2f, R(rng, -slide, slide));
                        }
                        else
                        {
                            float slide = Mathf.Max(0f, (baseSize.x - size.x) / 2f);
                            pos = new Vector3(R(rng, -slide, slide), size.y / 2f, sign * (baseSize.z / 2f + size.z / 2f - 0.6f));
                        }
                    }
                    Box(pile, "Scrap", pos, size, colours[rng.Next(colours.Length)]);
                }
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

            // Contract monitor (back wall): quota, days, credits, what to do next. Zero inputs.
            Box(root, "MonitorPanel", new Vector3(0f, 3.0f, -7.97f), new Vector3(4.8f, 1.5f, 0.05f), new Color(0.03f, 0.06f, 0.04f));
            TextMesh monitorText = Sign(root, "", new Vector3(0f, 3.0f, -7.93f), new Vector3(0f, 180f, 0f), 0.028f, screenGreen);
            root.gameObject.AddComponent<ContractMonitor>().Screen = monitorText;

            // Terminal (optional: full lists and Company messages).
            Transform station = Group("TerminalStation", root);
            station.localPosition = new Vector3(0f, 0f, -7.3f);
            Box(station, "Desk", new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 0.9f), DarkSteel);
            Box(station, "Screen", new Vector3(0f, 1.55f, -0.3f), new Vector3(1.7f, 1f, 0.08f), new Color(0.1f, 0.9f, 0.4f), default, true);
            station.gameObject.AddComponent<Terminal>();
            Sign(root, "TERMINAL", new Vector3(0f, 2.15f, -7.75f), new Vector3(0f, 180f, 0f), 0.025f, screenGreen);

            // Deposit chute (back left, next to the cargo hold): E sells everything.
            Transform chute = Group("DepositChute", root);
            chute.localPosition = new Vector3(-4.3f, 0f, -7.1f);
            Box(chute, "Body", new Vector3(0f, 0.7f, 0f), new Vector3(2f, 1.4f, 1.1f), companyOrange);
            Box(chute, "Slot", new Vector3(0f, 1.15f, 0.56f), new Vector3(1.4f, 0.18f, 0.04f), new Color(1f, 0.8f, 0.2f), default, true);
            chute.gameObject.AddComponent<DepositChute>();
            Sign(chute, "DEPOSIT CHUTE\nE: SELL ALL", new Vector3(0f, 1.95f, 0.5f), new Vector3(0f, 180f, 0f), 0.03f, Color.white);

            // Shop rack (right wall): hold E on an item to buy it.
            Box(root, "ShopShelf", new Vector3(5.55f, 0.55f, -2.4f), new Vector3(0.8f, 1.1f, 9.4f), DarkSteel);
            Sign(root, "COMPANY STORE  ·  HOLD E TO BUY", new Vector3(5.95f, 3.1f, -2.4f), new Vector3(0f, 90f, 0f), 0.035f, companyOrange);
            for (int i = 0; i < Shop.RackOrder.Length; i++)
            {
                ShopKind kind = Shop.RackOrder[i];
                float z = -6.5f + i * 1.35f;
                GameObject display = Box(root, "Shop_" + kind, new Vector3(5.45f, 1.1f + ShopDisplaySize(kind).y / 2f, z),
                    ShopDisplaySize(kind), ShopDisplayColour(kind), default, kind == ShopKind.Lure);
                var item = display.AddComponent<ShopItem>();
                item.Kind = kind;
                item.PriceTag = Sign(root, "", new Vector3(5.2f, 2.05f, z), new Vector3(0f, 90f, 0f), 0.02f, screenGreen);
            }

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
            Sign(map, "STAR MAP", new Vector3(0f, 2.1f, -0.4f), Vector3.zero, 0.025f, Color.white);

            // Cargo hold marking.
            Box(root, "CargoFrame", new Vector3(-3.9f, 0.045f, -2.5f), new Vector3(3.4f, 0.02f, 7f), Warning);
            Box(root, "CargoInner", new Vector3(-3.9f, 0.05f, -2.5f), new Vector3(3f, 0.02f, 6.6f), floor);
            Sign(root, "CARGO HOLD\nitems left here are safe", new Vector3(-5.95f, 2.4f, -2.5f), new Vector3(0f, -90f, 0f), 0.035f, Warning);
            Sign(root, "THE COMPANY VALUES YOUR SACRIFICE", new Vector3(-5.95f, 3.4f, 3f), new Vector3(0f, -90f, 0f), 0.03f, Color.white);
            Sign(root, "HAZARD PAY\nCONTRACT VESSEL 7", new Vector3(0f, 4.9f, 8.45f), new Vector3(0f, 180f, 0f), 0.06f, Color.white);

            PointLight(root, new Vector3(0f, 3.6f, -4f), new Color(1f, 0.85f, 0.65f), 12f, 4f);
            PointLight(root, new Vector3(0f, 3.6f, 3.5f), new Color(1f, 0.85f, 0.65f), 12f, 3.5f);
            PointLight(root, new Vector3(4.5f, 3.2f, -2.4f), new Color(1f, 0.7f, 0.4f), 7f, 2f); // store rack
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

        private static Vector3 ShopDisplaySize(ShopKind kind)
        {
            switch (kind)
            {
                case ShopKind.Pistol: return new Vector3(0.3f, 0.2f, 0.45f);
                case ShopKind.Rounds: return new Vector3(0.3f, 0.2f, 0.3f);
                case ShopKind.Medkit: return new Vector3(0.35f, 0.25f, 0.45f);
                case ShopKind.Flashlight: return new Vector3(0.18f, 0.18f, 0.45f);
                case ShopKind.Armor: return new Vector3(0.15f, 0.55f, 0.6f);
                case ShopKind.Bag: return new Vector3(0.45f, 0.55f, 0.6f);
                default: return new Vector3(0.3f, 0.35f, 0.3f); // Lure
            }
        }

        private static Color ShopDisplayColour(ShopKind kind)
        {
            switch (kind)
            {
                case ShopKind.Pistol: return new Color(0.2f, 0.21f, 0.23f);
                case ShopKind.Rounds: return new Color(0.8f, 0.7f, 0.3f);
                case ShopKind.Medkit: return new Color(0.95f, 0.95f, 0.95f);
                case ShopKind.Flashlight: return new Color(0.9f, 0.85f, 0.4f);
                case ShopKind.Armor: return new Color(0.45f, 0.47f, 0.5f);
                case ShopKind.Bag: return new Color(0.45f, 0.32f, 0.2f);
                default: return new Color(1f, 0.15f, 0.1f); // Lure
            }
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
