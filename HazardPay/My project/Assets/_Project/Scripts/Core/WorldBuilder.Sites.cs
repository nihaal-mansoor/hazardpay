using HazardPay.Data;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Dross's named sites (docs/LEVEL-DESIGN.md, 3.1). Each one has a landmark you can see from the ship
    /// (with its own beacon colour at night), its own creatures and its own loot. Nearby sites are safer;
    /// the far ones pay off. Layout rules are the same as everywhere: upright box collision, obstacles at least
    /// 1.1 m tall (or flat), lanes at least 3 m wide, no overhangs at head height.
    /// </summary>
    public static partial class WorldBuilder
    {
        public static readonly Vector3 YardCentre = new Vector3(-42f, 0f, -18f);
        public static readonly Vector3 QuarryCentre = new Vector3(44f, 0f, -22f);
        public static readonly Vector3 PipesCentre = new Vector3(42f, 0f, 32f);
        public static readonly Vector3 WreckCentre = new Vector3(-50f, 0f, -62f);
        public static readonly Vector3 PlantCentre = new Vector3(-42f, 0f, 40f);
        public static readonly Vector3 RibcageCentre = new Vector3(-12f, 0f, 10f);

        private static readonly Color Amber = new Color(1f, 0.65f, 0.15f);

        private static void BuildSites(GameManager gm, System.Random rng)
        {
            Sites.All.Clear();
            if (Features.OldDrossSites)
            {
                BuildContainerYard(rng);
                BuildRustQuarry(rng);
                BuildPipeField(rng);
                BuildWreckSite(rng);
                BuildRibcage(rng);
            }
            if (Features.RenderingPlant) { BuildRenderingPlant(rng); RegisterInteriorSite(); }

            Sites.Add("Burrow Crater", Features.LurePad ? "Bring a Brood Lure, after dark" : "Something big dug here", PadCenter, 13f);

            // The open ground between the sites: a few roamers by day, a hunting pack at night.
            if (Features.OldDrossSites)
            {
                SiteInfo field = Sites.Add("Open ground", "", Vector3.zero, 0f);
                field.Hidden = true;
                field.Day = new[] { new Resident(Content.Scuttler, 2), new Resident(Content.Siphon, 1) };
                field.Night = new[] { new Resident(Content.Scuttler, 3, pack: true, aggressive: true) };
            }
            // Each built region keeps its own residents (placeholder species until T10). The spawner places them near contractors.
            foreach (Region r in Regions.All)
            {
                if (!r.Built) continue;
                SiteInfo field = Sites.Add(r.Name, "", new Vector3(r.Centre.x, 0f, r.Centre.y), r.Radius);
                field.Hidden = true;
                field.Region = r.Id;
                field.Day = RegionResidents(r, false);
                field.Night = RegionResidents(r, true);
            }
        }

        private static Resident[] RegionResidents(Region r, bool night)
        {
            var list = new System.Collections.Generic.List<Resident>();
            int total = night ? r.NightPopulation : r.DayPopulation;
            foreach (string name in r.Species)
            {
                Creatures.SpeciesKit kit = Creatures.SpeciesKits.For(name);
                if (kit != null)
                {
                    list.AddRange(kit.Residents(night));
                    continue;
                }
                if (name == "Kiter")
                {
                    list.Add(new Resident(Content.Kiter, total, herd: true)); // Count = animals kept in all; they spawn as herds of 5-9
                    continue;
                }
                if (name == "Chameleon")
                {
                    list.Add(new Resident(Content.Chameleon, night ? 3 : 2)); // lone ambushers, on top of the herds
                    continue;
                }
                CreatureData data = name == "Scuttler" ? Content.Scuttler : name == "Rustback" ? Content.Rustback : name == "Siphon" && Features.Siphon ? Content.Siphon : null;
                if (data == null) continue;
                int others = Mathf.Max(1, r.Species.Length - 1);
                int each = data == Content.Scuttler ? Mathf.Max(1, total * 2 / 3) : Mathf.Max(1, total / 3 / others); // two thirds Scuttlers
                // At night the Scuttlers hunt in packs (a pack of 3 counts as one unit here).
                bool pack = night && data == Content.Scuttler;
                list.Add(new Resident(data, pack ? Mathf.Max(1, each / 3) : each, pack: pack));
            }
            return list.ToArray();
        }

        /// <summary>A blinking beacon light at the top of a landmark.</summary>
        private static void Beacon(Transform parent, Vector3 local, Color colour, float range, float period, float onFraction)
        {
            GameObject bulb = PropKit.Block(parent, local, Vector3.one * 0.6f, colour, default, true);
            Light lamp = PointLight(parent, local, colour, range, 3f);
            var blink = parent.gameObject.AddComponent<Blinker>();
            blink.Lamp = lamp;
            blink.Bulb = bulb;
            blink.Period = period;
            blink.OnFraction = onFraction;
        }

        private static Transform SiteRoot(string name, Vector3 centre)
        {
            Transform t = Group("Site_" + name);
            t.localPosition = centre;
            return t;
        }

        // =====================================================================
        // Container Yard: Scuttler nests in the lanes between stacked containers
        // =====================================================================
        private static void BuildContainerYard(System.Random rng)
        {
            Vector3 c = YardCentre;
            SiteInfo site = Sites.Add("Container Yard", "Scuttler nests", c, 17f);
            Transform root = SiteRoot("ContainerYard", c);
            Color[] paint = { PropKit.FadedTeal, PropKit.FadedRed, PropKit.CompanyOrange * 0.85f, PropKit.Rust, PropKit.Steel };

            // A 3 x 3 grid of containers (some double-stacked), with lanes 6.6 m wide one way and 3.5 m the other.
            // The middle is the nest clearing; the corner facing the ship is left open as the way in.
            if (Models.Available)
                BuildModelYard(root, c, rng); // the Blender kit (WorldBuilder.Kit.cs)
            else
            {
            foreach (float x in new[] { -9f, 0f, 9f })
            foreach (float z in new[] { -9.5f, 0f, 9.5f })
            {
                if (x == 0f && z == 0f) continue;
                if (x == 9f && z == -9.5f) continue;
                PropKit.ShippingContainer(root, new Vector3(x, 0f, z), 0f, paint[rng.Next(paint.Length)]);
                if (rng.NextDouble() < 0.4) PropKit.ShippingContainer(root, new Vector3(x, 0f, z), 0f, paint[rng.Next(paint.Length)], 2.62f);
            }
            // Crates flush against containers: steps up onto the roofs.
            PropKit.Crate(root, new Vector3(-9f + 1.8f, 0f, -1.6f), 0f, 1.2f, PropKit.Wood);
            PropKit.Crate(root, new Vector3(9f - 1.8f, 0f, 9.5f + 1.4f), 0f, 1.2f, PropKit.Wood);

            // The crane: the yard's landmark, with an amber beacon.
            Transform crane = PropKit.Root(root, "Crane", new Vector3(-15.5f, 0f, 13f));
            using var painted = PropKit.Use(Surface.Painted);
            Color yellow = PropKit.HazardYellow * 0.8f;
            Box(crane, "Mast", new Vector3(0f, 10f, 0f), new Vector3(1.4f, 20f, 1.4f), yellow);
            for (int i = 0; i < 10; i++) PropKit.Block(crane, new Vector3(0f, 1f + i * 2f, 0f), new Vector3(1.46f, 0.15f, 1.46f), PropKit.DarkSteel);
            PropKit.Block(crane, new Vector3(6.5f, 20.6f, 0f), new Vector3(16f, 0.9f, 1f), yellow);
            PropKit.Block(crane, new Vector3(-3.5f, 20.6f, 0f), new Vector3(5f, 0.9f, 1.2f), yellow * 0.9f);
            PropKit.Block(crane, new Vector3(-5.5f, 19.6f, 0f), new Vector3(1.8f, 1.6f, 1.6f), PropKit.DarkSteel);
            PropKit.Block(crane, new Vector3(0.9f, 19.1f, 0.9f), new Vector3(1.6f, 1.6f, 1.6f), PropKit.Steel);
            PropKit.Block(crane, new Vector3(12.5f, 15.5f, 0f), new Vector3(0.06f, 9.6f, 0.06f), PropKit.Oil);
            PropKit.Block(crane, new Vector3(12.5f, 9.4f, 0f), new Vector3(2.4f, 2.6f, 6f), paint[rng.Next(paint.Length)], new Vector3(0f, 70f, 0f)); // hanging container
            Beacon(crane, new Vector3(0f, 21.5f, 0f), Amber, 30f, 1.6f, 0.5f);
            }

            Nest(root, Vector3.zero, rng);
            Nest(root, new Vector3(-4.5f, 0f, 9.5f), rng);
            foreach (Vector3 p in new[] { Vector3.zero, new Vector3(-4.5f, 0f, 9.5f), new Vector3(4.5f, 0f, -4.75f), new Vector3(-4.5f, 0f, -4.75f), new Vector3(4.5f, 0f, 4.75f) })
                site.SpawnPoints.Add(c + p);

            site.Day = new[] { new Resident(Content.Scuttler, 3, pack: true), new Resident(Content.Scuttler, 2), new Resident(Content.Siphon, 1) };
            site.Night = new[] { new Resident(Content.Scuttler, 3, pack: true, aggressive: true), new Resident(Content.Scuttler, 2, aggressive: true) };
            site.Salvage = new[] { (Content.CopperCoil, 1, 2), (Content.GaugeCluster, 0, 1) };
        }

        /// <summary>A Scuttler nest: a dark patch with a clutch of eggs and shed carapace (visual only, walk-through).</summary>
        private static void Nest(Transform parent, Vector3 pos, System.Random rng)
        {
            Transform n = PropKit.Root(parent, "ScuttlerNest", pos);
            PropKit.GroundPatch(n, Vector3.zero, 4.5f, new Color(0.15f, 0.1f, 0.08f), R(rng, 0f, 360f));
            Mesh egg = LowPoly.Blob(7, 4, 0.1f, 3);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + R(rng, -0.2f, 0.2f);
                float r = R(rng, 0.3f, 1.4f);
                PropKit.Piece(n, egg, new Vector3(Mathf.Cos(a) * r, 0.13f, Mathf.Sin(a) * r), new Vector3(0.26f, 0.32f, 0.26f) * R(rng, 0.8f, 1.2f),
                    new Color(0.8f, 0.72f, 0.55f));
            }
            Mesh shell = LowPoly.Dome(7, 2);
            for (int i = 0; i < 3; i++)
                PropKit.Piece(n, shell, new Vector3(R(rng, -1.6f, 1.6f), 0f, R(rng, -1.6f, 1.6f)), new Vector3(0.6f, 0.25f, 0.45f), PropKit.Rust,
                    new Vector3(0f, R(rng, 0f, 360f), 0f));
        }

        // =====================================================================
        // Rust Quarry: Rustbacks grazing on scrap heaps around a dead excavator
        // =====================================================================
        private static void BuildRustQuarry(System.Random rng)
        {
            Vector3 c = QuarryCentre;
            SiteInfo site = Sites.Add("Rust Quarry", "Rustbacks graze on the scrap", c, 18f);
            Transform root = SiteRoot("RustQuarry", c);
            Color[] colours = { Rust, RustDark, Steel, DarkSteel, new Color(0.5f, 0.36f, 0.26f) };

            // Four grazing heaps in a ring (Rustbacks spawn and feed beside them).
            foreach (float deg in new[] { 0f, 135f, 225f, 315f })
            {
                float a = deg * Mathf.Deg2Rad;
                var local = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 10f;
                Transform pile = Group("QuarryHeap", root);
                pile.localPosition = local;
                pile.localRotation = Quaternion.Euler(0f, R(rng, 0f, 360f), 0f);
                BuildJunkHeap(pile, rng, colours);
                site.SpawnPoints.Add(c + local * 0.6f);
            }

            // The quarry rim: big boulders with wide gaps, open toward the ship.
            for (float deg = 0f; deg < 360f; deg += 40f)
            {
                if (deg > 180f && deg < 250f) continue; // the way in from the ship
                float a = deg * Mathf.Deg2Rad;
                float s = R(rng, 4f, 5.5f);
                PropKit.Boulder(root, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 17f, new Vector3(s, s * R(rng, 0.7f, 1f), s), rng.Next(1000));
            }

            // The dead excavator in the middle: the quarry's landmark, with an orange beacon on the boom.
            Transform ex = PropKit.Root(root, "Excavator", Vector3.zero);
            using var painted = PropKit.Use(Surface.Painted);
            Color yellow = PropKit.HazardYellow * 0.85f;
            Box(ex, "Tracks", new Vector3(0f, 0.7f, 0f), new Vector3(3.4f, 1.4f, 4.4f), PropKit.Rubber);
            Box(ex, "Body", new Vector3(0f, 2.3f, -0.3f), new Vector3(2.8f, 1.8f, 3f), yellow);
            Box(ex, "Cab", new Vector3(0.6f, 3.9f, 0.4f), new Vector3(1.4f, 1.4f, 1.6f), yellow * 0.85f);
            PropKit.Block(ex, new Vector3(0.6f, 4.0f, 1.22f), new Vector3(1.2f, 0.8f, 0.04f), new Color(0.12f, 0.16f, 0.18f));
            PropKit.Block(ex, new Vector3(0f, 4.9f, 2.6f), new Vector3(0.6f, 0.6f, 5f), yellow, new Vector3(-35f, 0f, 0f));  // boom
            PropKit.Block(ex, new Vector3(0f, 4.3f, 5.9f), new Vector3(0.5f, 0.5f, 4.6f), yellow * 0.9f, new Vector3(55f, 0f, 0f)); // stick
            PropKit.Block(ex, new Vector3(0f, 0.7f, 7.4f), new Vector3(1.6f, 1.4f, 1.2f), PropKit.DarkSteel);                      // bucket
            PropKit.Solid(ex, new Vector3(0f, 0.7f, 7.4f), new Vector3(1.6f, 1.4f, 1.2f));
            Beacon(ex, new Vector3(0f, 7.2f, 4.4f), new Color(1f, 0.4f, 0.1f), 30f, 1.1f, 0.5f);

            site.Day = new[] { new Resident(Content.Rustback, 3) };
            site.Salvage = new[] { (Content.GaugeCluster, 1, 1), (Content.BatteryPack, 0, 1) };
            site.Night = new[] { new Resident(Content.Rustback, 2), new Resident(Content.Scuttler, 2, aggressive: true) };
        }

        // =====================================================================
        // Pipe Field: rows of huge pipes (Lurkers wait at the ends at night), a vent stack, the crashed tower
        // =====================================================================
        private static void BuildPipeField(System.Random rng)
        {
            Vector3 c = PipesCentre;
            SiteInfo site = Sites.Add("Pipe Field", "Something lives in the pipes", c, 18f);
            Transform root = SiteRoot("PipeField", c);
            using var metal = PropKit.Use(Surface.Metal);

            // Three rows, 10 m apart (7.8 m corridors), two pipes per row with a 3-4 m gap to slip through.
            Vector3[] pipes =
            {
                new Vector3(-9f, 0f, -7f), new Vector3(5f, 0f, -7f),
                new Vector3(-4f, 0f, 3f), new Vector3(10f, 0f, 3f),
                new Vector3(-10f, 0f, 13f), new Vector3(3f, 0f, 13f)
            };
            foreach (Vector3 p in pipes)
            {
                Pipe(root, p);
                site.AmbushPoints.Add(c + p + new Vector3(6.4f, 0f, 0f));
                site.AmbushPoints.Add(c + p - new Vector3(6.4f, 0f, 0f));
                site.SpawnPoints.Add(c + p + new Vector3(0f, 0f, 4f));
            }

            // Vent stack with a steam plume (the plume is visual only).
            Transform vent = PropKit.Root(root, "VentStack", new Vector3(13f, 0f, -12f));
            PropKit.Piece(vent, LowPoly.Prism(10), new Vector3(0f, 3.5f, 0f), new Vector3(3f, 7f, 3f), DarkSteel);
            PropKit.Piece(vent, LowPoly.Prism(10), new Vector3(0f, 6.2f, 0f), new Vector3(3.15f, 0.5f, 3.15f), PropKit.HazardYellow);
            PropKit.Piece(vent, LowPoly.Prism(10), new Vector3(0f, 7.02f, 0f), new Vector3(2.4f, 0.05f, 2.4f), new Color(1f, 0.55f, 0.2f), default, true);
            Mesh puff = LowPoly.Blob(8, 4, 0.15f, 5);
            for (int i = 0; i < 3; i++)
                PropKit.Piece(vent, puff, new Vector3(0.3f * i, 8.2f + i * 1.8f, -0.2f * i), Vector3.one * (2f + i * 1.2f), new Color(0.7f, 0.68f, 0.64f));
            PropKit.Solid(vent, new Vector3(0f, 3.5f, 0f), new Vector3(2.6f, 7f, 2.6f));

            // The crashed transmission tower (moved here from mid-map): visible from most of Dross, red beacon.
            Transform tower = Group("CrashedTower", root);
            tower.localPosition = new Vector3(15f, 0f, 15f);
            // A slight lean only: a steeply tilted box leaves an overhang at its foot that traps the player.
            Box(tower, "Tower", new Vector3(0f, 13.5f, 0f), new Vector3(5f, 28f, 5f), Steel, new Vector3(0f, 20f, 8f));
            Box(tower, "TowerTop", new Vector3(-1.8f, 27.6f, 0.7f), new Vector3(7f, 2f, 7f), DarkSteel, new Vector3(0f, 20f, 18f));
            Beacon(tower, new Vector3(-2.1f, 29.2f, 0.8f), RedGlow, 35f, 2.4f, 0.6f);

            site.Day = new[] { new Resident(Content.Scuttler, 2) };
            site.Salvage = new[] { (Content.CopperCoil, 1, 1) };
            site.Night = new[]
            {
                new Resident(Content.PipeLurker, 4, ambush: true),
                new Resident(Content.Scuttler, 3, pack: true, aggressive: true)
            };
        }

        /// <summary>A 10 m pipe lying along x, 2.2 m thick, with flat-sided collision (a round one traps the player).</summary>
        private static void Pipe(Transform parent, Vector3 local)
        {
            GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pipe.name = "Pipe";
            pipe.transform.SetParent(parent, false);
            pipe.transform.localPosition = local + new Vector3(0f, 1.1f, 0f);
            pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            pipe.transform.localScale = new Vector3(2.2f, 5f, 2.2f);
            pipe.GetComponent<Renderer>().sharedMaterial = pal.Get(DarkSteel, Surface.Metal);
            Object.DestroyImmediate(pipe.GetComponent<Collider>());
            pipe.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            // Flanges at both ends.
            foreach (float end in new[] { -4.9f, 4.9f })
                PropKit.Piece(parent, LowPoly.Prism(12), local + new Vector3(end, 1.1f, 0f), new Vector3(2.5f, 0.25f, 2.5f), PropKit.Rust, new Vector3(0f, 0f, 90f));
        }

        // =====================================================================
        // The Wreck: the previous crew's ship, a blue distress beacon
        // =====================================================================
        private static void BuildWreckSite(System.Random rng)
        {
            Vector3 c = WreckCentre;
            SiteInfo site = Sites.Add("The Wreck", "The last crew missed the launch", c, 14f);
            Transform root = SiteRoot("Wreck", c);

            Transform wreck = PropKit.ShipWreck(root, Vector3.zero, 35f);
            // Far side: the camp (Story.cs) owns the camp side. Both can be carried (solo) and rendered at the Intake Chute.
            DeadBody.MakeFound(CrewModel.Build(wreck, new Vector3(-4.85f, 0f, -6.2f), -90f, CrewModel.Pose.Sitting, null, 1), "Tamsin",
                new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 1.2f, 0.6f));
            DeadBody.MakeFound(CrewModel.Build(wreck, new Vector3(-8.5f, 0f, 7.5f), 20f, CrewModel.Pose.FaceDown, null, 2), "M.",
                new Vector3(0f, 0.15f, 0.8f), new Vector3(0.7f, 0.3f, 1.8f));
            PropKit.Bones(wreck, new Vector3(-8f, 0f, -7f), rng, 4);
            Beacon(wreck, new Vector3(-2f, 4.5f, -3f), new Color(0.3f, 0.55f, 1f), 25f, 2.2f, 0.12f);

            Quaternion turn = Quaternion.Euler(0f, 35f, 0f);
            PropKit.SupplyPod(root, turn * new Vector3(9.5f, 0f, -6.5f), 20f, true);
            if (Models.Available) Models.Spawn("drum_pallet", root, turn * new Vector3(-7.5f, 0f, 5f), 10f);
            else PropKit.BarrelCluster(root, turn * new Vector3(-7.5f, 0f, 5f), 10f, rng);
            PropKit.HazardSign(root, turn * new Vector3(-7f, 0f, 10f), 150f);

            foreach (Vector3 p in new[] { new Vector3(9f, 0f, 3f), new Vector3(-9f, 0f, -2f), new Vector3(2f, 0f, 10f), new Vector3(0f, 0f, -11f) })
                site.SpawnPoints.Add(c + turn * p);

            site.Day = new[] { new Resident(Content.Scuttler, 2), new Resident(Content.Siphon, 1) };
            site.Night = new[] { new Resident(Content.Scuttler, 3, pack: true, aggressive: true) };
            site.Salvage = new[] { (Content.BlackBox, 1, 1), (Content.BatteryPack, 0, 1) };
        }

        // =====================================================================
        // Rendering Plant 3: the big Tallow & Sons building (its interior comes later), white strobes on the chimneys
        // =====================================================================
        private static void BuildRenderingPlant(System.Random rng)
        {
            Vector3 c = PlantCentre;
            SiteInfo site = Sites.Add("Rendering Plant 3", "Tallow & Sons property. Keep out.", c, 18f);
            Transform root = SiteRoot("RenderingPlant", c);
            using var metal = PropKit.Use(Surface.Metal);
            Color companyOrange = PropKit.CompanyOrange;

            if (Models.Spawn("rendering_plant", root, Vector3.zero, 0f) != null)
            {
                // The Blender plant (same footprint: hall 22 x 14, annex, two chimneys at (6, 9) and (-3, 9)).
                // Its doorway is a 6 x 5.5 m recess whose back wall is at z = -1.6: the sealed door sits just in front.
                PropKit.Block(root, new Vector3(0f, 2.75f, -1.585f), new Vector3(5.96f, 5.48f, 0.03f), new Color(0.12f, 0.12f, 0.13f));
                Paint(root, "PLANT 3", new Vector3(0f, 6.58f, -2.11f), Vector3.zero, 2.1f, 0.6f, new Color(0.12f, 0.08f, 0.06f)); // on the logo plate, under its orange tab
                Paint(root, Names.CorpUpper, new Vector3(0f, 8.05f, -2.07f), Vector3.zero, 7f, 0.5f, new Color(0.1f, 0.05f, 0.02f));
                SignPlate(root, "STAFF ENTRANCE\nALL VISITORS ARE STAFF", new Vector3(0f, 4.4f, -1.62f), Vector3.zero, 2.6f, 0.6f,
                    new Color(0.85f, 0.82f, 0.75f), new Color(0.7f, 0.12f, 0.08f));
                BuildPlantDoor(root);
                Beacon(root, new Vector3(6f, 28.4f, 9f), Color.white, 40f, 0.9f, 0.12f);
                Beacon(root, new Vector3(-3f, 24.4f, 9f), Color.white, 30f, 1.3f, 0.12f);
                BuildPlantYard(root, site, c, rng);
                return;
            }

            Box(root, "Hall", new Vector3(0f, 5f, 5f), new Vector3(22f, 10f, 14f), Steel * 0.85f);
            PropKit.Block(root, new Vector3(0f, 10.15f, 5f), new Vector3(22.4f, 0.3f, 14.4f), DarkSteel);
            PropKit.Block(root, new Vector3(0f, 8f, 5f), new Vector3(22.2f, 0.8f, 14.2f), companyOrange * 0.8f);
            Box(root, "Annex", new Vector3(-14f, 3f, 7f), new Vector3(8f, 6f, 8f), Steel * 0.7f);

            // The main door, sealed for now, with hazard stripes and the plant's name.
            PropKit.Block(root, new Vector3(0f, 2.75f, -2.06f), new Vector3(6f, 5.5f, 0.1f), new Color(0.12f, 0.12f, 0.13f));
            for (int i = 0; i < 6; i++)
            {
                Color stripe = i % 2 == 0 ? PropKit.HazardYellow : PropKit.Oil;
                PropKit.Block(root, new Vector3(-3.2f, 0.45f + i * 0.9f, -2.08f), new Vector3(0.35f, 0.9f, 0.06f), stripe);
                PropKit.Block(root, new Vector3(3.2f, 0.45f + i * 0.9f, -2.08f), new Vector3(0.35f, 0.9f, 0.06f), i % 2 == 0 ? PropKit.Oil : PropKit.HazardYellow);
            }
            Paint(root, "RENDERING PLANT 3", new Vector3(0f, 6.6f, -2.03f), Vector3.zero, 9f, 1.0f, Color.white * 0.85f);
            Paint(root, Names.CorpUpper, new Vector3(0f, 8f, -2.13f), Vector3.zero, 8f, 0.5f, new Color(0.1f, 0.05f, 0.02f));
            SignPlate(root, "STAFF ENTRANCE\nALL VISITORS ARE STAFF", new Vector3(0f, 4.6f, -2.16f), Vector3.zero, 2.6f, 0.6f, new Color(0.85f, 0.82f, 0.75f), new Color(0.7f, 0.12f, 0.08f));
            BuildPlantDoor(root);

            // Chimneys with white strobes: the tallest landmark on Dross.
            PropKit.Piece(root, LowPoly.Prism(10), new Vector3(6f, 20f, 9f), new Vector3(2.4f, 20f, 2.4f), DarkSteel);
            PropKit.Piece(root, LowPoly.Prism(10), new Vector3(6f, 27f, 9f), new Vector3(2.5f, 1.2f, 2.5f), companyOrange);
            PropKit.Piece(root, LowPoly.Prism(10), new Vector3(-3f, 18f, 9f), new Vector3(2f, 16f, 2f), DarkSteel);
            PropKit.Piece(root, LowPoly.Prism(10), new Vector3(-3f, 23.5f, 9f), new Vector3(2.1f, 1f, 2.1f), Color.white * 0.85f);
            Beacon(root, new Vector3(6f, 30.4f, 9f), Color.white, 40f, 0.9f, 0.12f);
            Beacon(root, new Vector3(-3f, 26.4f, 9f), Color.white, 30f, 1.3f, 0.12f);
            BuildPlantYard(root, site, c, rng);
        }

        /// <summary>The plant's yard (vats, fuel tank, floodlight, smelter), spawn points and residents.</summary>
        private static void BuildPlantYard(Transform root, SiteInfo site, Vector3 c, System.Random rng)
        {
            // The yard in front: vats, a fuel tank, a floodlight aimed at the door.
            PropKit.RenderVat(root, new Vector3(-15f, 0f, -7f), 0f);
            PropKit.RenderVat(root, new Vector3(15f, 0f, -5f), 140f);
            PropKit.FuelTank(root, new Vector3(-6f, 0f, -12f), 90f);
            PropKit.FloodlightTower(root, new Vector3(7f, 0f, -10f), -41f);

            // The smelter on the ridge behind the plant (Blender model): its furnace glow is a landmark at night.
            if (Models.Available) BuildModelSmelter(root, new Vector3(-20f, 0f, 35f));

            foreach (Vector3 p in new[] { new Vector3(-8f, 0f, -6f), new Vector3(8f, 0f, -4f), new Vector3(-17f, 0f, -1f), new Vector3(15f, 0f, 3f), new Vector3(0f, 0f, 15f) })
                site.SpawnPoints.Add(c + p);
            foreach (Vector3 p in new[] { new Vector3(-12.6f, 0f, -7.2f), new Vector3(12.4f, 0f, -3.5f), new Vector3(12f, 0f, 10f), new Vector3(0f, 0f, 14f) })
                site.AmbushPoints.Add(c + p);

            site.Day = new[] { new Resident(Content.Rustback, 1), new Resident(Content.Scuttler, 3, pack: true) };
            site.Salvage = new[] { (Content.TallowBrick, 1, 2) };
            site.Night = new[]
            {
                new Resident(Content.Scuttler, 3, pack: true, aggressive: true),
                new Resident(Content.PipeLurker, 2, ambush: true),
                new Resident(Content.Siphon, 1)
            };
        }

        // =====================================================================
        // The Ribcage: a giant skeleton mid-map, on the way to everything
        // =====================================================================
        private static void BuildRibcage(System.Random rng)
        {
            Vector3 c = RibcageCentre;
            SiteInfo site = Sites.Add("The Ribcage", "Something big died here", c, 14f);
            Transform skeleton = Group("Skeleton");
            using var bone = PropKit.Use(Surface.Bone);
            skeleton.localPosition = c;
            skeleton.localRotation = Quaternion.Euler(0f, 15f, 0f);
            bool model = Models.Spawn("ribcage_skeleton", skeleton, Vector3.zero, 0f) != null; // tools/blender/round2_ribcage.py (spine + skull collide, ribs are overhead)
            if (!model)
            {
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
            }
            PropKit.Bones(skeleton, new Vector3(5f, 0f, -6f), rng, 6);

            site.SpawnPoints.Add(c + new Vector3(6f, 0f, 0f));
            site.SpawnPoints.Add(c + new Vector3(-6f, 0f, 4f));
            site.Day = new[] { new Resident(Content.Scuttler, 2) };
        }
    }
}
