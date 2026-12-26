using System.Linq;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The horror pack and Mr. Wick in the world, each piece where its story is (docs/WORLD-BIBLE.md section 4,
    /// dressing rules in section 5). One of each story prop, never a scatter:
    /// - The Due Diligence: Mr. Wick's statue by the door (flame lit), his cheerful posters, and the one scratched
    ///   sticker in the airlock. No other horror aboard.
    /// - The Wreck (Crew 6): the 23-mark tally wall on the hull, the photo under a stone, one defaced poster.
    /// - Rust Quarry edge: Crew 6's helmet on a lone fence post (grave marker).
    /// - Pipe Field: the maintenance crew's lost boot and a helmet marker by the pipes.
    /// - Plant yard: the "days without incident" board at the gate, company candles by the door.
    /// - The Ribcage: the wax pool with teeth under the ribs, burnt-down candle stubs.
    /// Plant interior pieces (plant lockers, the crayon drawing, v1 EXIT signs, the snuffed statue) belong to the
    /// plant generator's rooms. Wall pieces are mounted by casting at the wall and facing out along its normal
    /// (their back plane is local z = 0, the front faces -Z).
    /// </summary>
    public static partial class WorldBuilder
    {
        private static void PlaceStory(Transform parent, Ship ship, System.Random rng)
        {
            if (!Models.Available) return;
            DressShipStory(ship);
            if (!Features.HorrorProps) return; // the horror layer is switched off (docs/HUNTING.md); Mr. Wick and the ship dressing above stay

            // ---- The Wreck: Crew 6 waited here and counted the days. ----
            // The wreck lies at the site centre turned 35 degrees, its long axis along local z. The camp side is local +x:
            // the count is scratched into the outer hull there, by the photo; the defaced poster is on the far side.
            Quaternion wreckRot = Quaternion.Euler(0f, 35f, 0f);
            Vector3 W(float x, float y, float z) => WreckCentre + wreckRot * new Vector3(x, y, z);
            MountFrom("wreck_tally_wall", parent, W(8f, 1.25f, 3.0f), wreckRot * Vector3.left, "ship_wreck");
            MountFrom("poster_quiet_defaced", parent, W(-8f, 1.6f, -2f), wreckRot * Vector3.right, "ship_wreck");
            PlaceWreckVignettes(parent, W);

            // ---- Container Yard: the lift nobody finished. ----
            PlaceYardVignette(parent);

            // ---- Rust Quarry: the barricade the Rustback went through, and Crew 6's helmet on a lone post beside it. ----
            Transform barricade = PlaceQuarryBarricade(parent);
            Vector3 toShip = (ShipCenter - QuarryCentre).normalized;
            float postYaw = Mathf.Atan2(toShip.x, toShip.z) * Mathf.Rad2Deg;
            Vector3 postAt = barricade != null ? barricade.TransformPoint(new Vector3(6.8f, 0f, 0.5f)) : QuarryCentre + toShip * 15f;
            Transform post = OnGround("fence_post", parent, postAt, postYaw, 0.6f);
            if (post != null) Models.Spawn("fence_helmet_6", post, new Vector3(0f, 2.135f, -0.02f), 0f, solid: false);

            // ---- Pipe Field: the last maintenance job (the pipe mouth with its rope, ladder and toolbox). ----
            PlacePipeVignette(parent);

            // ---- Burrow Crater: survey posts round the lure pad. ----
            PlaceCraterVignette(parent);
            // ---- The Ribcage: the rendering crane over the skeleton, and the company's plaque. ----
            PlaceRibcageVignette(parent);
            // ---- Plant yard: "WELCOME BACK" over the road. ----
            PlacePlantGate(parent);

            // ---- Plant yard: the company's face, and the evacuation. ----
            Vector3 toShipFromPlant = (ShipCenter - PlantCentre).normalized;
            OnGround("incident_board", parent, PlantCentre + toShipFromPlant * 14f, Mathf.Atan2(toShipFromPlant.x, toShipFromPlant.z) * Mathf.Rad2Deg + 180f, 0.8f);
            Transform cp = OnGround("candle_post", parent, PlantCentre + toShipFromPlant * 11f + new Vector3(3f, 0f, 0f), 0f, 0.6f);
            if (cp != null) CandleLight(cp, new Vector3(0f, 1.62f, 0f));
            Transform cc = OnGround("caged_candle", parent, PlantCentre + toShipFromPlant * 11f + new Vector3(-3f, 0f, 0f), 0f, 0.6f);
            if (cc != null) CandleLight(cc, new Vector3(0f, 0.42f, -0.14f));

            // ---- The Ribcage: rendered where it fell. ----
            OnGround("wax_pool_teeth", parent, RibcageCentre + new Vector3(1f, 0f, -1f), 30f, 0.4f);
            Transform stubs = OnGround("candle_stubs", parent, RibcageCentre + new Vector3(-2.5f, 0f, 1.5f), 0f, 0.4f);
            if (stubs != null) CandleLight(stubs, new Vector3(0f, 0.18f, 0f), 0.8f);
            Physics.SyncTransforms();
        }

        // =====================================================================
        // Phase D: the story vignettes (one of each, never a scatter)
        // =====================================================================

        private static float GroundY(Vector3 p) =>
            Physics.Raycast(new Vector3(p.x, 1.5f, p.z), Vector3.down, out RaycastHit h, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? h.point.y : 0f;

        /// <summary>A model placed at an exact world spot on the ground (no clearance search), yaw in degrees.</summary>
        private static Transform AtWorld(string name, Transform parent, Vector3 world, float yaw, bool solid = true, float? y = null)
        {
            if (!Models.Has(name)) return null;
            world.y = y ?? GroundY(world);
            Transform t = Models.Spawn(name, parent, parent.InverseTransformPoint(world), yaw, solid);
            Physics.SyncTransforms();
            return t;
        }

        /// <summary>Yaw (degrees) that turns a model's front (local -Z) to look along <paramref name="dir"/> (world, xz).</summary>
        private static float FrontYaw(Vector3 dir) => Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;

        /// <summary>Container Yard: a second container hangs from the gantry crane, doors burst, wax down to the ground.</summary>
        private static void PlaceYardVignette(Transform parent)
        {
            GameObject craneGo = GameObject.Find("gantry_crane");
            Vector3 craneAt = craneGo != null ? craneGo.transform.position : YardCentre + new Vector3(0f, 0f, 23f);
            // Under the crane's own trolley (crane-local x 2.5, 2.6 m along the girders, 6.4 m across, underside at y 11.65).
            Vector3 plumb = craneAt + new Vector3(2.5f, 0f, 0f);
            Transform hang = AtWorld("vignette_hanging_container", parent, plumb, 90f, true, 0f); // doors and wax curtain face south, the way in from the yard
            if (hang != null)
            {
                // Hoist cables from the vignette's cap (y 9.2) up to the trolley.
                using (PropKit.Use(Surface.Painted))
                    foreach (float s in new[] { -1f, 1f })
                        PropKit.Block(parent, new Vector3(plumb.x, craneAt.y + 10.45f, plumb.z + s * 0.11f), new Vector3(0.07f, 2.5f, 0.07f), PropKit.DarkSteel);
            }
            // The forklift with its seat torn open, nosing at the load; the operator's lunch tin on the seat.
            Transform fork = OnGround("prop_forklift_torn", parent, plumb + new Vector3(-1.5f, 0f, 8.0f), 12f, 1.9f);
            if (fork != null) Models.Spawn("prop_lunch_tin", fork, new Vector3(0f, 1.0f, 0.5f), 25f, solid: false);
        }

        /// <summary>Rust Quarry: the barricade across the way in, the gap smashed where the path leads, two drums rolled out along the charge line.</summary>
        private static Transform PlaceQuarryBarricade(Transform parent)
        {
            Vector3 at = QuarryCentre + new Vector3(-15.7f, 0f, -2.3f);
            Vector3 into = (QuarryCentre - at).normalized;
            float yaw = Mathf.Atan2(into.x, into.z) * Mathf.Rad2Deg;
            Transform b = AtWorld("vignette_quarry_barricade", parent, at, yaw);
            if (b == null) return null;
            // The plywood board wired to the left panel carries the defaced mascot.
            Transform poster = Models.Spawn("wick_poster_defaced", b, new Vector3(-3.6f, 1.35f, -0.06f), 0f, solid: false);
            if (poster != null)
            {
                Renderer r = poster.GetComponentInChildren<Renderer>();
                if (r != null) poster.position += b.TransformPoint(new Vector3(-3.6f, 1.35f, -0.06f)) - r.bounds.center;
            }
            // Drums rolled out along the charge line (local -Z, towards the road), skid decals pointing back to the gap.
            foreach (float dist in new[] { 5.2f, 9.4f })
            {
                Vector3 p = b.TransformPoint(new Vector3(dist * 0.12f - 0.4f, 0f, -dist));
                OnGround("prop_drum_rolled", parent, p, yaw + (dist > 6f ? 10f : -8f), 0.7f);
            }
            return b;
        }

        /// <summary>Pipe Field: the pipe mouth, facing the path in from the road, and the knocked-over ladder beside it.</summary>
        private static void PlacePipeVignette(Transform parent)
        {
            Vector3 at = PipesCentre + new Vector3(-17.5f, 0f, 4.5f);
            Transform m = AtWorld("vignette_pipe_mouth", parent, at, 0f);
            Vector3 toolbox = at + new Vector3(-1.45f, 0f, -1.55f);
            OnGround("lost_boot", parent, toolbox + new Vector3(-1.2f, 0f, -0.8f), 200f, 0.4f);
            OnGround("helmet_marker", parent, at + new Vector3(-4.6f, 0f, 0.4f), 160f, 0.8f);
            if (m != null) OnGround("prop_ladder_fallen", parent, at + new Vector3(4.2f, 0f, 0.6f), 8f, 1.2f);
        }

        /// <summary>The Wreck: Crew 6's camp on the camp side of the hull, the SOS plate on the far side.</summary>
        private static void PlaceWreckVignettes(Transform parent, System.Func<float, float, float, Vector3> W)
        {
            // The camp: long axis along the hull (camp +X is the hull's +Z), photo board towards the hull, front facing away.
            AtWorld("vignette_wreck_camp", parent, W(6.8f, 0f, -1.0f), 35f - 90f);
            // The SOS plate, far side of the wreck, its face towards the road in from the ship.
            Vector3 want = W(-11.5f, 0f, -1.0f);
            Vector3 toRoad = (roads.Count > 2 ? roads[2][roads[2].Length - 1] : new Vector3(-39f, 0f, -51f)) - want;
            toRoad.y = 0f;
            OnGround("prop_sos_panel", parent, want, FrontYaw(toRoad.normalized), 1.9f);
        }

        /// <summary>Burrow Crater: six survey posts ring the lure pad, plates inward, the south left open.</summary>
        private static void PlaceCraterVignette(Transform parent)
        {
            foreach (float deg in new[] { 30f, 90f, 150f, 210f, 270f, 330f })
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 p = PadCenter + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 11f;
                Transform post = AtWorld("prop_survey_post", parent, p, deg);   // front (-Z) towards the centre
                if (post != null)
                    PointLight(post, new Vector3(0f, 4.9f, 0f), new Color(1f, 0.7f, 0.35f), 8f, 0.7f);
            }
            // The cast-iron lure plate on the platform (platform top is 0.2 m).
            Models.Spawn("prop_lure_pad", parent, parent.InverseTransformPoint(PadCenter + new Vector3(0f, 0.2f, 0f)), 0f, solid: false);
        }

        /// <summary>The Ribcage: the portal crane straddling the skeleton, its legs standing in the gaps between ribs.</summary>
        private static void PlaceRibcageVignette(Transform parent)
        {
            const float yaw = 15f; // the skeleton's yaw
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 craneAt = RibcageCentre + rot * new Vector3(0f, 0f, 0.5f); // legs at +/-6.5 land between the ribs (every 3 m from -10)
            Transform crane = AtWorld("prop_ribcage_crane", parent, craneAt, yaw, true, 0f); // y fixed: the spine under it is 1.4 m tall
            if (crane == null) return;
            // The plaque at the east foot, facing the way in (the road comes from the east).
            Vector3 plaqueAt = RibcageCentre + rot * new Vector3(7.0f, 0f, -5.5f);
            AtWorld("prop_plaque_first_yield", parent, plaqueAt, yaw - 90f);
        }

        /// <summary>The plant yard gate: straddles the end of the plant road, its face towards whoever arrives from the ship.</summary>
        private static void PlacePlantGate(Transform parent)
        {
            if (!Models.Has("prop_gate_welcome")) return;
            Vector3 at = new Vector3(-30f, 0f, 25.3f); // the plant road runs west along z = 25
            if (roads.Count > 5)
            {
                float best = float.MaxValue;
                foreach (Vector3 p in roads[5])
                    if (Mathf.Abs(p.x + 30f) < best) { best = Mathf.Abs(p.x + 30f); at = p; }
            }
            AtWorld("prop_gate_welcome", parent, at, -90f);
        }

#if UNITY_EDITOR
        /// <summary>Test hook: lists the colliders every instance of a model really penetrates (box colliders only, > 2 cm).</summary>
        public static string StoryClash(string name)
        {
            var sb = new System.Text.StringBuilder();
            int found = 0;
            foreach (BoxCollider bc in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                Transform root = bc.transform;
                while (root != null && root.name != name) root = root.parent;
                if (root == null) continue;
                found++;
                Vector3 c = bc.transform.TransformPoint(bc.center), half = Vector3.Scale(bc.size, bc.transform.lossyScale) * 0.5f;
                foreach (Collider o in Physics.OverlapBox(c, half, bc.transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (o.transform.IsChildOf(root) || o.name == "Ground" || o is MeshCollider { convex: false } || o.GetComponentInParent<Player.PlayerRefs>() != null) continue;
                    if (Physics.ComputePenetration(bc, bc.transform.position, bc.transform.rotation, o, o.transform.position, o.transform.rotation, out _, out float d) && d > 0.02f)
                        sb.AppendLine($"  {name}@{root.position:0.0} collider vs {o.name} ({o.transform.parent?.name}) by {d:0.00} m");
                }
            }
            return $"{name}: {found} boxes\n{sb}";
        }

        /// <summary>Test hook: a bright point light on the camera (screenshots in the dark plant).</summary>
        public static string StoryLight(string on)
        {
            Camera cam = Camera.main;
            if (cam == null) return "no camera";
            Transform t = cam.transform.Find("StoryTestLight");
            if (t == null)
            {
                var go = new GameObject("StoryTestLight");
                go.transform.SetParent(cam.transform, false);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point; l.range = 14f; l.intensity = 6f; l.color = new Color(0.9f, 0.95f, 1f);
                t = go.transform;
            }
            t.gameObject.SetActive(on != "off");
            return "ok";
        }

        /// <summary>Test hook: world position, yaw and bounds of every instance of a model.</summary>
        public static string StoryWhere(string name)
        {
            var sb = new System.Text.StringBuilder();
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == name) { Renderer r = t.GetComponentInChildren<Renderer>(); sb.AppendLine($"{name} pos={t.position:0.00} yaw={t.eulerAngles.y:0} bounds={(r != null ? r.bounds.ToString() : "-")}"); }
            return sb.ToString();
        }
#endif

        // =====================================================================
        // Plant interior vignettes (WORLD-BIBLE 4.6): each piece once per layout, in a room of the right tier and kind
        // =====================================================================

        /// <summary>Called by DressPlantRoom before the room's own furniture, so these pieces get first pick of the floor.</summary>
        private static void PlantVignetteProps(PlantBuild b)
        {
            PlantRoomKind k = b.Room.Kind;
            switch (b.Tier)
            {
                case 1:
                    if (k == PlantRoomKind.Lobby) PlantClock(b);
                    if (k == PlantRoomKind.Lockers || (k == PlantRoomKind.Office && !plantStory.Contains("prop_coat_hooks") && b.Rng.Next(2) == 0))
                        PlantWallModel(b, "prop_coat_hooks", 2.5f, 0.34f);
                    if (k == PlantRoomKind.Canteen) PlantFloorModel(b, "prop_canteen_table", 2.5f, 2.3f);
                    break;
                case 2:
                    if (k == PlantRoomKind.VatHall) PlantToppledVat(b);
                    if (k == PlantRoomKind.Control || k == PlantRoomKind.PipeHall || k == PlantRoomKind.Conveyor)
                        PlantWallModel(b, "prop_office_door_barricaded", 1.5f, 1.8f);
                    break;
                case 3:
                    if (k == PlantRoomKind.ColdStore) PlantWallModel(b, "prop_helmet_row", 3.0f, 0.62f);
                    if (k == PlantRoomKind.Pressure)
                    {
                        Transform v = PlantWallModel(b, "prop_pressure_valve", 2.3f, 0.6f);
                        if (v != null)
                        {
                            // The fault lamp (Blender 0.84, -0.17, 1.95) is still flashing.
                            Light lamp = PointLight(v, new Vector3(0.84f, 1.95f, -0.3f), RedGlow, 4.5f, 1.1f);
                            var blink = v.gameObject.AddComponent<Blinker>();
                            blink.Lamp = lamp;
                            blink.Period = 1.3f;
                            blink.OnFraction = 0.55f;
                        }
                    }
                    if (k == PlantRoomKind.Nest) PlantLedger(b);
                    break;
            }
        }

        /// <summary>The time clock beside the lobby's way in: a punch card still stuck "IN". Hung with its bottom edge at 0.6 m.</summary>
        private static void PlantClock(PlantBuild b)
        {
            const string model = "prop_time_clock";
            if (!Models.Has(model) || plantStory.Contains(model)) return;
            if (!WallSlot(b, 1.12f, 0.6f, 1.8f, out PlantSide s, out float a)) return;
            Vector3 pos = Outward(s) * ((IsNS(s) ? b.Iz : b.Ix) - 0.004f) + (IsNS(s) ? new Vector3(a, 0.6f, 0f) : new Vector3(0f, 0.6f, a));
            Transform t = Models.Spawn(model, b.T, pos, 0f, solid: false);
            if (t == null) return;
            t.localRotation = Quaternion.LookRotation(Outward(s));
            plantStory.Add(model);
        }

        /// <summary>Slides a model sideways/back so its drawn bounds sit inside the footprint rectangle reserved for it (models are not always centred on their origin).</summary>
        private static void ShiftInto(PlantBuild b, Transform t, PRect r)
        {
            Renderer rend = t.GetComponentInChildren<Renderer>();
            if (rend == null) return;
            Bounds wb = rend.bounds;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 l = b.T.InverseTransformPoint(c);
                x0 = Mathf.Min(x0, l.x); x1 = Mathf.Max(x1, l.x); z0 = Mathf.Min(z0, l.z); z1 = Mathf.Max(z1, l.z);
            }
            float dx = x0 < r.X0 ? r.X0 - x0 : x1 > r.X1 ? r.X1 - x1 : 0f;
            float dz = z0 < r.Z0 ? r.Z0 - z0 : z1 > r.Z1 ? r.Z1 - z1 : 0f;
            t.position += b.T.TransformVector(new Vector3(dx, 0f, dz));
        }

        /// <summary>A floor-standing wall piece (origin at the floor, back plane on the wall, front into the room).</summary>
        private static Transform PlantWallModel(PlantBuild b, string model, float length, float depth)
        {
            if (!Models.Has(model) || plantStory.Contains(model)) return null;
            if (!FindWallSpot(b, length, depth, out PlantSide s, out float a)) return null;
            PRect r = WallRect(b, s, a, length, depth);
            b.Solids.Add(r);
            Vector3 centre = new Vector3((r.X0 + r.X1) / 2f, 0f, (r.Z0 + r.Z1) / 2f);
            Vector3 pos = centre + Outward(s) * (depth / 2f + PlantFlush - 0.004f); // back plane 4 mm off the wall
            Transform t = Models.Spawn(model, b.T, pos, 0f);
            if (t == null) return null;
            t.localRotation = Quaternion.LookRotation(Outward(s));
            SitOnFloor(t, b.T.position.y);
            ShiftInto(b, t, r);
            plantStory.Add(model);
            return t;
        }

        /// <summary>A free-standing piece in the room (2.5 m clear of everything), turned 0 or 90 degrees, whichever fits.</summary>
        private static Transform PlantFloorModel(PlantBuild b, string model, float w, float d)
        {
            if (!Models.Has(model) || plantStory.Contains(model)) return null;
            foreach (Vector2 at in Grid(b, Mathf.Max(w, d)))
            foreach (bool turned in new[] { false, true })
            {
                Transform t = CentreProp(b, model, at, w, d, turned, p => SitOnFloor(Models.Spawn(model, p, Vector3.zero, 0f), b.T.position.y));
                if (t == null) continue;
                plantStory.Add(model);
                return t;
            }
            return null;
        }

        /// <summary>The toppled vat (Tier 2): the vat is solid, the wax flood it spilled (4-8 cm deep, 5.5 m long) is kept clear of furniture.</summary>
        private static void PlantToppledVat(PlantBuild b)
        {
            const string model = "prop_vat_toppled";
            if (!Models.Has(model) || plantStory.Contains(model)) return;
            var vat = new PRect(-1.2f, -1.5f, 1.2f, 1.8f);      // the vat's collision, pivot-local (x, z)
            var flood = new PRect(-2.4f, -5.9f, 2.9f, -1.5f);   // the wax running out of it
            foreach (Vector2 at in Grid(b, 5.4f))
            foreach (bool turned in new[] { false, true, false })
            {
                PRect Place(PRect f) => turned ? new PRect(at.x + f.Z0, at.y - f.X1, at.x + f.Z1, at.y - f.X0) : new PRect(at.x + f.X0, at.y + f.Z0, at.x + f.X1, at.y + f.Z1);
                PRect fl = Place(flood);
                if (fl.X0 < -b.Ix || fl.X1 > b.Ix || fl.Z0 < -b.Iz || fl.Z1 > b.Iz) continue;
                bool blocked = false;
                foreach (PRect o in b.Solids) if (o.Overlaps(fl)) blocked = true;
                foreach (PRect o in b.Keep) if (o.Overlaps(fl)) blocked = true;
                if (blocked) continue;
                Transform t = CentreProp(b, model, at, 2.4f, 3.3f, turned, p => SitOnFloor(Models.Spawn(model, p, Vector3.zero, 0f), b.T.position.y), vat);
                if (t == null) continue;
                b.Keep.Add(fl);
                plantStory.Add(model);
                return;
            }
        }

        /// <summary>The Rendering Ledger on its lectern in the Nest, its page facing the way in.</summary>
        private static void PlantLedger(PlantBuild b)
        {
            const string model = "prop_ledger_lectern";
            Transform pivot = PlantFloorModel(b, model, 0.82f, 0.62f);
            if (pivot == null || pivot.childCount == 0) return;
            Transform lectern = pivot.GetChild(0);
            POpening entry = b.Openings.Count > 0 ? b.Openings[0] : default;
            Vector3 door = (IsNS(entry.Side) ? new Vector3(entry.Along, 0f, 0f) : new Vector3(0f, 0f, entry.Along)) + Outward(entry.Side) * 4f;
            Vector3 dir = door - pivot.localPosition; // room-local
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            lectern.rotation = b.T.rotation * Quaternion.Euler(0f, FrontYaw(dir), 0f);
        }

        /// <summary>
        /// Aboard: Mr. Wick greeting the ramp with his flame lit, four cheerful posters, one scratched sticker in the airlock.
        /// Exact spots from docs/art/COMPANY-STYLE.md (ship-local, Blender x right, y toward the nose, z up; Unity = (x, z, y)).
        /// The hauler's interior models (floor, walls, bridge) carry none of these.
        /// </summary>
        private static void DressShipStory(Ship ship)
        {
            if (ship == null) return;
            Transform root = ship.transform;
            const float fl = ShipFloor;

            // The statue stands left of the ramp's opening, facing the ramp (so he faces whoever walks in).
            Transform statue = Models.Spawn("hauler_wick", root, new Vector3(-3.1f, fl + 0.04f, -7.8f), 0f);
            if (statue != null)
            {
                Light flame = CandleLight(statue, new Vector3(-0.075f, 1.357f, -0.006f), 2.2f);
                flame.gameObject.AddComponent<FurnaceFlicker>();
            }

            // Posters (flat on the walls; yaw is Blender's, negated).
            Models.Spawn("hauler_poster_welcome", root, new Vector3(-4.995f, fl + 1.6f, -7.7f), -90f, solid: false);
            Models.Spawn("hauler_poster_quota", root, new Vector3(-4.995f, fl + 1.85f, 1.35f), -90f, solid: false);
            Models.Spawn("hauler_poster_safety", root, new Vector3(3.0f, fl + 1.5f, 4.395f), 0f, solid: false);
            Models.Spawn("hauler_poster_launch", root, new Vector3(3.0f, fl + 1.6f, 4.605f), -180f, solid: false);

            // The airlock: one sticker someone scratched the face off, right of the ramp opening at hand height. Easy to miss.
            Models.Spawn("hauler_sticker", root, new Vector3(2.4f, fl + 1.25f, -8.749f), -180f, solid: false);
        }
        /// <summary>A model standing on the ground near <paramref name="desired"/> (world), clear of everything else.</summary>
        private static Transform OnGround(string name, Transform parent, Vector3 desired, float yaw, float halfSize)
        {
            if (!Models.Has(name)) return null;
            desired.y = 0f;
            if (!FindNear(desired, new Vector3(halfSize, 0.6f, halfSize), 0.3f, out Vector3 spot)) return null;
            if (Physics.Raycast(spot + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                spot.y = hit.point.y;
            Transform t = Models.Spawn(name, parent, parent.InverseTransformPoint(spot), yaw);
            Physics.SyncTransforms();
            return t;
        }

        /// <summary>
        /// Story props belong at their exact spot, inside the sites the scenery filler keeps clear: search in small
        /// rings (0.75 m) out to 6 m for a clear box, ignoring site reservations.
        /// </summary>
        private static bool FindNear(Vector3 desired, Vector3 half, float clearance, out Vector3 spot)
        {
            Vector3 box = half + new Vector3(clearance, 0f, clearance);
            for (int ring = 0; ring <= 8; ring++)
            for (int i = 0; i < (ring == 0 ? 1 : 10 + ring * 2); i++)
            {
                float a = i / (float)(10 + ring * 2) * Mathf.PI * 2f;
                spot = desired + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * ring * 0.75f;
                if (!Physics.CheckBox(spot + Vector3.up * (half.y + 0.15f), box)) return true;
            }
            spot = desired;
            return false;
        }

        /// <summary>
        /// Casts outwards from <paramref name="eye"/> in eight directions and hangs the model on the first wall that
        /// belongs to <paramref name="onModel"/> (by name), facing out of it.
        /// </summary>
        private static Transform MountOnWall(string name, Transform parent, Vector3 eye, float minDistance, string onModel, bool skipFirst = false)
        {
            if (!Models.Has(name)) return null;
            bool skipped = false;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                if (!Physics.Raycast(eye, dir, out RaycastHit hit, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (hit.distance < minDistance) continue;
                Transform owner = hit.collider.transform;
                while (owner != null && !owner.name.StartsWith(onModel)) owner = owner.parent;
                if (owner == null || Mathf.Abs(hit.normal.y) > 0.3f) continue;
                if (skipFirst && !skipped) { skipped = true; continue; }
                return Hang(name, parent, hit);
            }
            return null;
        }

        /// <summary>Casts from <paramref name="from"/> along <paramref name="dir"/> (world) and hangs the model on the first face of <paramref name="onModel"/>.</summary>
        private static Transform MountFrom(string name, Transform parent, Vector3 from, Vector3 dir, string onModel)
        {
            if (!Models.Has(name)) return null;
            foreach (RaycastHit hit in Physics.RaycastAll(from, dir, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                Transform owner = hit.collider.transform;
                while (owner != null && !owner.name.StartsWith(onModel)) owner = owner.parent;
                if (owner != null && Mathf.Abs(hit.normal.y) < 0.3f) return Hang(name, parent, hit);
            }
            return null;
        }

        /// <summary>Aboard: cast from a point inside the ship (ship-local) towards a wall and hang the model there.</summary>
        private static Transform MountOnShipWall(string name, Transform shipRoot, Vector3 localEye, Vector3 localDir)
        {
            if (!Models.Has(name)) return null;
            Vector3 eye = shipRoot.TransformPoint(localEye), dir = shipRoot.TransformDirection(localDir);
            if (!Physics.Raycast(eye, dir, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return null;
            if (Mathf.Abs(hit.normal.y) > 0.3f) return null;
            return Hang(name, shipRoot, hit);
        }

        private static Transform Hang(string name, Transform parent, RaycastHit hit)
        {
            Vector3 n = hit.normal;
            n.y = 0f;
            n.Normalize();
            Vector3 at = hit.point + n * 0.004f; // back plane a few mm off the wall: no flicker
            Transform t = Models.Spawn(name, parent, parent.InverseTransformPoint(at), 0f, solid: false);
            if (t == null) return null;
            t.rotation = Quaternion.LookRotation(-n, Vector3.up); // local -Z (the front) faces out of the wall
            // Wall models have their origin at the bottom edge: centre them on the point we aimed at.
            Renderer r = t.GetComponentInChildren<Renderer>();
            if (r != null) t.position += Vector3.up * (hit.point.y - r.bounds.center.y);
            return t;
        }

        /// <summary>A small warm flame light for a company candle (or Mr. Wick).</summary>
        private static Light CandleLight(Transform on, Vector3 local, float intensity = 1.2f)
        {
            var go = new GameObject("CandleFlame");
            go.transform.SetParent(on, false);
            go.transform.localPosition = local;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.38f);
            l.range = 4.5f;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
