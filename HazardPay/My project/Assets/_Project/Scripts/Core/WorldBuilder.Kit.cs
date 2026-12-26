using System.Collections.Generic;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// Placing the Blender models (Core/Models.cs) in Dross. Same rules as the code-built props: every collider is an
    /// upright box, props are either flush against each other or at least 2.5 m apart, and no model's mesh pokes into
    /// another's (no flicker where surfaces meet). Run StuckScan after changing anything here.
    /// </summary>
    public static partial class WorldBuilder
    {
        // Landmarks reserve their footprint, so filler (heaps, rocks, lamps) never lands inside them.
        private static readonly List<(Vector2 centre, Vector2 half)> reserved = new List<(Vector2, Vector2)>();

        private static void Reserve(Vector3 centre, float halfX, float halfZ) =>
            reserved.Add((new Vector2(centre.x, centre.z), new Vector2(halfX, halfZ)));

        private static bool InReservedBox(float x, float z, float margin)
        {
            foreach ((Vector2 c, Vector2 h) in reserved)
                if (Mathf.Abs(x - c.x) < h.x + margin && Mathf.Abs(z - c.y) < h.y + margin) return true;
            return false;
        }

        /// <summary>A sodium street light (model) whose lamp comes on at dusk; failing ones stutter.</summary>
        private static Transform ModelLamp(Transform parent, Vector3 pos, float yaw, bool failing)
        {
            Transform t = Models.Spawn("lamp_post", parent, pos, yaw);
            if (t == null) return PropKit.LampPost(parent, pos, yaw);
            var go = new GameObject("LampLight");
            go.transform.SetParent(t, false);
            go.transform.localPosition = new Vector3(1.66f, 4.85f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // straight down
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 120f;
            light.innerSpotAngle = 50f;
            light.range = 22f;
            light.color = new Color(1f, 0.68f, 0.3f);
            light.shadows = LightShadows.None;
            var lamp = t.gameObject.AddComponent<NightLamp>();
            lamp.Light = light;
            lamp.Failing = failing;
            return t;
        }

        /// <summary>
        /// A run of chain-link panels (3 m each) from <paramref name="start"/> along <paramref name="yaw"/>; the
        /// barbed arms lean to the panel's left (local +z). One panel can be the torn one.
        /// </summary>
        private static void FenceRun(Transform parent, Vector3 start, float yaw, int panels, int tornAt)
        {
            Vector3 along = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            for (int i = 0; i < panels; i++)
                Models.Spawn(i == tornAt ? "fence_torn" : "fence", parent, start + along * (3f * i), yaw);
            Models.Spawn("fence_post", parent, start + along * (3f * panels), yaw); // closes the run
        }

        /// <summary>
        /// A junk heap from the models (BuildScrap): props share the heap's orientation and sit flush (3 cm apart),
        /// so there are no wedge gaps, and no model's visible mesh pokes into another's.
        /// </summary>
        private static void BuildModelHeap(Transform pile, System.Random rng)
        {
            switch (rng.Next(4))
            {
                case 0: // A container (long side along z), a crate and a drum pallet against its flanks.
                {
                    bool open = rng.NextDouble() < 0.5;
                    Models.Spawn(open ? "container_red_open" : "container_teal", pile, Vector3.zero, 90f);
                    if (!open && rng.NextDouble() < 0.4) Models.Spawn("container_teal", pile, new Vector3(0f, 2.62f, 0f), 90f);
                    // Open doors swing out at the -z end: keep the flank props at the far end, well clear of them.
                    Models.Spawn("supply_crate", pile, new Vector3(1.27f + 0.64f + (open ? 0.13f : 0.03f), 0f, open ? R(rng, 1f, 2f) : R(rng, -2f, 1.5f)), 0f);
                    Models.Spawn("drum_pallet", pile, new Vector3(-1.27f - 0.605f - (open ? 0.13f : 0.03f), 0f, open ? R(rng, 1f, 1.9f) : R(rng, -1.5f, 1.5f)), 0f);
                    break;
                }
                case 1: // A big scrap heap.
                    Models.Spawn("scrap_heap", pile, Vector3.zero, 0f);
                    break;
                case 2: // A small heap.
                    Models.Spawn("scrap_heap_small", pile, Vector3.zero, 0f);
                    break;
                default: // Rocks with a crushed drum beside them (clear of the rocks' mesh).
                    Models.Spawn("rocks", pile, Vector3.zero, 0f);
                    Models.Spawn("drum_crushed", pile, new Vector3(2.16f + 0.675f + 0.03f, 0f, R(rng, -0.6f, 0.6f)), 0f);
                    break;
            }
        }

        /// <summary>
        /// The Container Yard from the models: the same 3 x 3 grid of containers (long side along z, lanes 6.6 m and
        /// 3.5 m), drum pallets as steps onto the roofs, a gantry crane north of the yard with a container still
        /// hanging from it, chain-link fences on the far sides (one panel torn open) and sodium lamps, one failing.
        /// </summary>
        private static void BuildModelYard(Transform root, Vector3 centre, System.Random rng)
        {
            foreach (float x in new[] { -9f, 0f, 9f })
            foreach (float z in new[] { -9.5f, 0f, 9.5f })
            {
                if (x == 0f && z == 0f) continue;   // the nest clearing
                if (x == 9f && z == -9.5f) continue; // the way in, facing the ship
                // Open doors swing out on the south end: only where they open onto a wide lane (no narrow gaps).
                bool roomForDoors = x == 9f && z == 0f; // opens towards the empty way-in slot
                bool open = roomForDoors && rng.NextDouble() < 0.75;
                // One container in the whole map carries Kim's "KIM 07" tape (WORLD-BIBLE: one of each story prop).
                bool kim = !open && x == -9f && z == 9.5f && Models.Has("container_teal_kim"); // a slot with no drum pallet against it
                Models.Spawn(open ? "container_red_open" : kim ? "container_teal_kim" : "container_teal", root, new Vector3(x, 0f, z), 90f);
                if (!open && rng.NextDouble() < 0.4) Models.Spawn("container_teal", root, new Vector3(x, 2.62f, z), 90f);
            }
            // Drum pallets flush against containers: steps up onto the roofs.
            // Offsets measured from the re-exported models (container half-width 1.27 m; the pallet is off-centre: -0.785 / +0.605 m).
            Models.Spawn("drum_pallet", root, new Vector3(-9f + 1.27f + 0.785f + 0.03f, 0f, -1.6f), 0f);
            Models.Spawn("drum_pallet", root, new Vector3(9f - 1.27f - 0.605f - 0.03f, 0f, 10.9f), 0f);

            // Fences on the two far sides (3 m clear of the containers), the torn panel on the west run.
            FenceRun(root, new Vector3(-13.3f, 0f, -15.5f), -90f, 9, 4);
            FenceRun(root, new Vector3(-1.5f, 0f, -15.5f), 180f, 4, -1); // ends 0.2 m past the west run: posts never coincide

            // The gantry crane straddles the open ground north of the yard (walk between its legs).
            var cranePos = new Vector3(0f, 0f, 23f);
            Transform crane = Models.Spawn("gantry_crane", root, cranePos, 0f);
            if (crane != null) Beacon(crane, new Vector3(-8f, 11.8f, 0f), Amber, 30f, 1.6f, 0.5f);
            Reserve(centre + cranePos + new Vector3(1f, 0f, 0f), 11f, 5.5f);

            // Sodium lamps: the yard entrance, and north between the containers and the crane (that one is failing).
            ModelLamp(root, new Vector3(9f, 0f, -9.5f), 160f, false);
            ModelLamp(root, new Vector3(-4.5f, 0f, 15.6f), 0f, true);
        }

        /// <summary>The smelter on the ridge north-west of the plant: the glow you can steer by at night.</summary>
        private static void BuildModelSmelter(Transform root, Vector3 local)
        {
            Transform smelter = Models.Spawn("smelter", root, local, 0f);
            if (smelter == null) return;
            Vector3 world = smelter.position;
            Reserve(world + new Vector3(2.5f, 0f, -7.1f), 11f, 13f);
            // The furnace mouth throws orange light onto the yard in front of it.
            var go = new GameObject("FurnaceGlow");
            go.transform.SetParent(smelter, false);
            go.transform.localPosition = new Vector3(0f, 2.5f, -6.5f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 16f;
            light.intensity = 6f;
            light.color = new Color(1f, 0.42f, 0.12f);
            light.shadows = LightShadows.None;
            go.AddComponent<FurnaceFlicker>();

            // Embers off the molten run and slag puddle, embers and dark smoke from the three chimney tops
            // (positions from tools/blender/dross_batch1.py: Blender x, y, z -> Unity x, z, y).
            Particles.EmbersLoop(smelter, new Vector3(0f, 1.9f, -5.1f), new Vector3(2.4f, 0.3f, 0.4f), 9f);
            Particles.EmbersLoop(smelter, new Vector3(0f, 0.4f, -9.6f), new Vector3(2f, 0.1f, 1.4f), 4f);
            foreach (Vector3 top in new[] { new Vector3(-3.8f, 29.1f, 1.6f), new Vector3(0f, 33.1f, 2.2f), new Vector3(3.8f, 26.1f, 1.6f) })
            {
                Particles.EmbersLoop(smelter, top, new Vector3(1.2f, 0.2f, 1.2f), 5f);
                ParticleSystem smoke = Particles.SteamLoop(smelter, top, Vector3.up, 5f);
                var main = smoke.main;
                main.startColor = new Color(0.16f, 0.14f, 0.13f, 0.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                var drift = smoke.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(1.5f, 2.5f); // the wind leans the plumes east
                drift.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                drift.z = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            }

            // Steam escaping from cracks in the yard in front of the furnace (scenery: no scald outside).
            SteamVent.Build(smelter, new Vector3(-4.5f, 0.05f, -8.5f), Vector3.up, false, 3f);
            SteamVent.Build(smelter, new Vector3(5.2f, 0.05f, -6f), Vector3.up, false, 3f);
        }

        /// <summary>Batch 2 set dressing with no code-built twin: a wrecked haul truck, tyre stacks and girder piles.</summary>
        private static void PlaceBatch2Props(Transform parent, System.Random rng)
        {
            if (!Models.Has("wrecked_truck")) return;
            var wanted = new (string name, Vector3 near)[]
            {
                ("wrecked_truck", new Vector3(-36f, 0f, -22f)), ("wrecked_truck", new Vector3(44f, 0f, 20f)),
                ("tire_stack", new Vector3(-30f, 0f, -18f)), ("tire_stack", new Vector3(26f, 0f, -14f)), ("tire_stack", new Vector3(-50f, 0f, 30f)),
                ("girder_stack", new Vector3(14f, 0f, 30f)), ("girder_stack", new Vector3(-20f, 0f, 12f))
            };
            foreach (var (name, near) in wanted)
            {
                float yaw = (float)rng.NextDouble() * 360f;
                Vector3 half = Models.HalfExtents(name);
                float r = Mathf.Max(half.x, half.z); // any yaw fits inside this square
                if (!FindSpot(near, new Vector3(r, half.y, r), 2.5f, out Vector3 at)) continue;
                Models.Spawn(name, parent, parent.InverseTransformPoint(at), yaw);
                Physics.SyncTransforms();
            }
        }

        /// <summary>
        /// Tracks: trails of clawed prints in the dust leading out from where creatures live (each outdoor site with
        /// residents), so you can read a site before you see what's in it. Flat decals between the ground patches
        /// (tops up to 0.032 m) and the footpath (0.045 m+); skipped on paths and under props.
        /// </summary>
        private static void PlaceTracks(Transform parent, System.Random rng)
        {
            using var surface = PropKit.Use(Surface.Ground);
            foreach (SiteInfo site in Sites.All)
            {
                if (site.Hidden || site == InteriorSite || site.SpawnPoints.Count == 0) continue;
                if ((site.Day == null || site.Day.Length == 0) && (site.Night == null || site.Night.Length == 0)) continue;
                for (int trail = 0; trail < 2; trail++)
                {
                    Vector3 p = site.SpawnPoints[rng.Next(site.SpawnPoints.Count)];
                    float heading = (float)rng.NextDouble() * 360f;
                    bool big = rng.NextDouble() < 0.3; // a Rustback's heavier tread
                    float stride = big ? 0.8f : 0.5f, scale = big ? 1.8f : 1f;
                    for (int i = 0; i < 12; i++)
                    {
                        heading += (float)(rng.NextDouble() - 0.5) * 18f; // trails wander
                        Quaternion q = Quaternion.Euler(0f, heading, 0f);
                        p += q * Vector3.forward * stride;
                        Vector3 at = p + q * Vector3.right * ((i % 2 == 0 ? 0.13f : -0.13f) * scale);
                        if (NearRoad(at.x, at.z, 0.4f) || Physics.CheckSphere(at + Vector3.up * 0.45f, 0.3f)) continue;
                        float yaw = heading + (float)(rng.NextDouble() - 0.5) * 14f;
                        GroundMask.Ellipse(at.x, at.z, 0.14f * scale, 0.11f * scale, yaw, 0.12f * scale, 2); // the pad
                        Vector3 toe = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.17f * scale;
                        GroundMask.Ellipse(at.x + toe.x, at.z + toe.z, 0.1f * scale, 0.08f * scale, yaw, 0.08f * scale, 2, 0.8f); // claw marks fan out ahead
                    }
                }
            }
        }

        /// <summary>Outside notes: a flat field case (under 0.35 m, so it can't snag you) with a page on its lid.</summary>
        private static void PlaceFieldNotes(Transform parent, System.Random rng)
        {
            // One note per site, where its lesson or its story is (docs/WORLD-BIBLE.md 5, rule 7). Lore.Outside order: Rustback page,
            // the glove note (Lurkers), the launch policy, the Siphon scrawl, the last entry. The Wreck has none: its scene says it.
            Vector3[] near = { QuarryCentre + new Vector3(-8f, 0f, 4f), PipesCentre + new Vector3(-4f, 0f, -8f),
                               PlantCentre + new Vector3(4f, 0f, -14f), YardCentre + new Vector3(6f, 0f, -12f),
                               RibcageCentre + new Vector3(6f, 0f, 4f) };
            for (int i = 0; i < near.Length && i < Lore.Outside.Length; i++)
            {
                if (!FindNear(near[i], new Vector3(0.45f, 0.15f, 0.35f), 0.4f, out Vector3 at)) continue;
                float yaw = (float)rng.NextDouble() * 360f;
                var t = new GameObject("FieldCase").transform;
                t.SetParent(parent, false);
                t.position = at;
                t.rotation = Quaternion.Euler(0f, yaw, 0f);
                using (PropKit.Use(Surface.Painted))
                {
                    GameObject box = PropKit.Block(t, new Vector3(0f, 0.14f, 0f), new Vector3(0.8f, 0.28f, 0.56f), new Color(0.27f, 0.31f, 0.24f));
                    box.AddComponent<BoxCollider>();
                    PropKit.Block(t, new Vector3(0f, 0.2f, 0.285f), new Vector3(0.14f, 0.06f, 0.02f), PropKit.DarkSteel); // latch
                }
                Note.Build(t, new Vector3(0.05f, 0.28f, 0f), (float)rng.NextDouble() * 30f - 15f, Lore.Outside[i]);
                Physics.SyncTransforms();
            }
        }
    }
}
