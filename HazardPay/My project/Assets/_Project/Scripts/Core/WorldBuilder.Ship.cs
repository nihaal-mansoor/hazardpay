using HazardPay.World;
using UnityEngine;

namespace HazardPay.Core
{
    /// <summary>
    /// The crew's ship, the Due Diligence (see docs/art/CREATURES.md, "The ship").
    /// Collision is unchanged from the prototype (a 12.8 x 16.8 m box with a 3 m door at the front), so the
    /// stations and the no-stuck rules still hold; everything else is visual dressing.
    /// Text rule: every word in the world is part of an object: printed on a plate, painted on a surface,
    /// or shown on a screen. Nothing floats in the air.
    /// </summary>
    public static partial class WorldBuilder
    {
        private static readonly Color Glass = new Color(0.08f, 0.13f, 0.15f);
        private static readonly Color Ink = new Color(0.08f, 0.07f, 0.06f);

        // ---------- Text that belongs to objects ----------

        // World text has its own fonts (the UI keeps Chakra Petch): stencil for paint and plates, monospace for screens,
        // typewriter for paper. Each falls back to the UI font if missing.
        // Never the UI font in the world (user rule): if a world font is missing, the built-in one stands in.
        private static Font Fallback => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        private static Font SignFont => pal.signFont != null ? pal.signFont : Fallback;
        private static Font ScreenFont => pal.screenFont != null ? pal.screenFont : Fallback;
        private static Font PaperFont => pal.paperFont != null ? pal.paperFont : Fallback;

        /// <summary>The TextMesh character size that makes this text fit a box (world metres), in that font.</summary>
        private static float FitSize(string text, float maxWidth, float maxHeight, Font font = null) =>
            TextFit.Size(font != null ? font : SignFont, text, maxWidth, maxHeight);

        /// <summary>Records the box a text must stay inside (TextFit.Refit and PlaytestCommands.TextScan use it).</summary>
        private static TextMesh Boxed(TextMesh tm, float width, float height)
        {
            var box = tm.gameObject.AddComponent<TextBox>();
            box.Width = width;
            box.Height = height;
            box.MaxCharacterSize = tm.characterSize;
            return tm;
        }

        /// <summary>A sign that is part of an object: a painted plate with a darker frame and corner bolts, text printed on it.
        /// The text faces the plate's local -Z (same convention as <see cref="Sign"/>).</summary>
        private static TextMesh SignPlate(Transform parent, string text, Vector3 localPos, Vector3 euler, float width, float height,
            Color plate, Color ink, bool frame = true)
        {
            var t = new GameObject("Plate").transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = Quaternion.Euler(euler);
            using (PropKit.Use(Surface.Painted))
            {
                // The plate sits inside its frame and the side bars fit between the top and bottom bars: no faces meet flush.
                PropKit.Block(t, new Vector3(0f, 0f, 0.02f), frame ? new Vector3(width - 0.03f, height - 0.03f, 0.03f) : new Vector3(width, height, 0.03f), plate);
                if (frame)
                {
                    Color edge = plate * 0.55f;
                    const float e = 0.03f;
                    PropKit.Block(t, new Vector3(0f, height / 2f - e / 2f, 0f), new Vector3(width, e, 0.035f), edge);
                    PropKit.Block(t, new Vector3(0f, -height / 2f + e / 2f, 0f), new Vector3(width, e, 0.035f), edge);
                    PropKit.Block(t, new Vector3(-width / 2f + e / 2f, 0f, 0f), new Vector3(e, height - 2f * e, 0.035f), edge);
                    PropKit.Block(t, new Vector3(width / 2f - e / 2f, 0f, 0f), new Vector3(e, height - 2f * e, 0.035f), edge);
                    Mesh bolt = LowPoly.Blob(5, 3);
                    float bx = width / 2f - 0.06f, by = height / 2f - 0.06f;
                    if (width > 0.4f && height > 0.25f)
                        foreach (var c in new[] { new Vector3(-bx, by), new Vector3(bx, by), new Vector3(-bx, -by), new Vector3(bx, -by) })
                            PropKit.Piece(t, bolt, c + new Vector3(0f, 0f, -0.005f), Vector3.one * 0.03f, PropKit.Steel);
                }
            }
            float w = width * 0.84f, h = height * 0.7f;
            return Boxed(Sign(t, text, new Vector3(0f, 0f, -0.004f), Vector3.zero, FitSize(text, w, h), ink), w, h);
        }

        /// <summary>Lettering painted straight onto a surface (hulls, floors, facades): stencil, unless a font is given.</summary>
        private static TextMesh Paint(Transform parent, string text, Vector3 localPos, Vector3 euler, float width, float height, Color ink,
            Font font = null)
        {
            Font f = font != null ? font : SignFont;
            return Boxed(Sign(parent, text, localPos, euler, FitSize(text, width, height, f), ink, f), width, height);
        }

        /// <summary>World lettering for objects built outside WorldBuilder (breaker labels, notes). Faces local -Z.
        /// paper = the typewriter font, otherwise stencil.</summary>
        public static TextMesh WorldText(Transform parent, string text, Vector3 localPos, Vector3 euler, float width, float height, Color ink,
            bool paper = false) => Paint(parent, text, localPos, euler, width, height, ink, paper ? PaperFont : null);

        /// <summary>
        /// Glowing text on a screen (quota board, clock face, terminal), in the screen font, fitted to the screen's
        /// width x height (it is refitted whenever the text changes, see TextFit.Refit).
        /// </summary>
        private static TextMesh ScreenText(Transform parent, string text, Vector3 localPos, Vector3 euler, float width, float height, Color colour)
        {
            Font f = ScreenFont;
            string sample = string.IsNullOrEmpty(text) ? "00:00" : text;
            TextMesh tm = Sign(parent, text, localPos, euler, FitSize(sample, width, height, f), colour, f);
            tm.GetComponent<MeshRenderer>().sharedMaterial = pal.TextMaterial(tm.font, true);
            return Boxed(tm, width, height);
        }

        /// <summary>Drops the visual of a primitive box (keeps its collider) when a Blender model stands in for it.</summary>
        private static GameObject Bare(GameObject go, bool when)
        {
            if (!when) return go;
            Object.Destroy(go.GetComponent<MeshRenderer>());
            Object.Destroy(go.GetComponent<MeshFilter>());
            return go;
        }


        // ---------- The ship ----------
        // The Due Diligence is the company cargo hauler from tools/blender/company (docs/art/COMPANY-STYLE.md). Its models and
        // collision boxes were authored in Blender; ship-local Blender (x, y, z) is Unity (x, z, y): the nose is +z, the tail
        // ramp is at z = -9.15, the cabin floor top is y = 1.2 (stations stand on a group origin 1.16 up: floor top = 0.04 in their
        // models). The root is turned 180 degrees about y, so the ramp faces the world (+z) where the roads run.

        /// <summary>Height of the station models' origin above the pad (their floor is 0.04 above it: floor top 1.2).</summary>
        internal const float ShipFloor = 1.16f;

        private static readonly Color CrtAmber = new Color(0.95f, 0.66f, 0.23f);

        private static Ship BuildShip()
        {
            Transform root = Group("Ship");
            root.localPosition = ShipCenter;
            root.localRotation = Quaternion.Euler(0f, 180f, 0f);

            // ---- Structure: the hull model carries all the collision (deck, walls, bulkheads, solid hull sides and nose) ----
            foreach (string m in new[] { "hauler_hull", "hauler_floor", "hauler_walls", "hauler_bridge", "hauler_bridge_frame", "hauler_glass" })
                Models.Spawn(m, root, Vector3.zero, 0f);

            // The cargo ramp: hinged at the hold's floor edge, built standing up (closed); the navmesh is baked with it closed.
            Transform ramp = Models.Spawn("hauler_ramp", root, new Vector3(0f, 1.2f, -9.15f), 0f);
            if (ramp != null) ramp.name = "CargoRamp";

            // Two VTOL nacelles on the wing tips (ShipCinematic swivels them about their axes) with a collision box each, and two
            // fixed main engines in the tail (their flames are ShipCinematic's).
            foreach (int side in new[] { -1, 1 })
            {
                Transform pod = Models.Spawn("hauler_pod", root, new Vector3(side * 8.75f, 1.40f, -5.0f), 0f);
                if (pod != null) pod.name = "EnginePod";
            }

            // ---- Stations: every routine job is one E (docs/LOOK-AND-FEEL.md, section 1) ----

            // Quota Board (aft bulkhead, above Requisitions): a walnut-framed panel; the game prints the numbers on it.
            Transform quota = Group("QuotaBoard", root);
            quota.localPosition = new Vector3(-3.36f, 3.61f, -2.44f);
            Models.Spawn("hauler_quota", quota, Vector3.zero, 0f);
            TextMesh monitorText = ScreenText(quota, "", new Vector3(0f, -0.07f, 0.062f), new Vector3(0f, 180f, 0f), 2.7f, 0.46f, new Color(1f, 0.8f, 0.35f));
            TextMesh monitorFooter = ScreenText(quota, "", new Vector3(0f, -0.405f, 0.062f), new Vector3(0f, 180f, 0f), 2.7f, 0.1f, new Color(0.8f, 0.62f, 0.3f));
            var monitor = root.gameObject.AddComponent<ContractMonitor>();
            monitor.Screen = monitorText;
            monitor.Footer = monitorFooter;

            // Requisitions: the company desk with its CRT; E opens the store.
            Transform station = Group("TerminalStation", root);
            station.localPosition = new Vector3(-3.36f, ShipFloor, -2.0f);
            Models.Spawn("hauler_terminal", station, Vector3.zero, 0f);
            ScreenText(station, $"{Names.CorpUpper}\n{Names.StoreUpper}\n> PRESS E_", new Vector3(0f, 1.44f, 0.176f), new Vector3(0f, 180f, 0f), 0.46f, 0.32f, CrtAmber);
            station.gameObject.AddComponent<Terminal>();

            // Intake (pneumatic tube station, left wall of the hold): E sends everything up the tubes. Its hatch faces +x.
            Transform chute = Group("DepositChute", root);
            chute.localPosition = new Vector3(-4.42f, ShipFloor, -5.2f);
            chute.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Models.Spawn("hauler_chute", chute, Vector3.zero, 0f);
            WorldText(chute, "ALL COMPANY PROPERTY\nIS RETURNED", new Vector3(0f, 0.2f, 0.566f), new Vector3(0f, 180f, 0f), 0.82f, 0.09f, Ink, paper: true);
            chute.gameObject.AddComponent<DepositChute>();
            CutTable.Build(root, ShipFloor);
            Vat.Build(root, ShipFloor);

            // Launch lever (bridge, between the nav table and the captain's chair): the pull happens facing the canopy.
            Transform lever = Group("LaunchLever", root);
            lever.localPosition = new Vector3(0f, ShipFloor, 8.2f);
            Models.Spawn("hauler_lever", lever, Vector3.zero, 0f);
            var pivot = new GameObject("HandlePivot").transform;
            pivot.SetParent(lever, false);
            pivot.localPosition = new Vector3(0f, 1.0f, 0f);
            var leverComponent = lever.gameObject.AddComponent<LaunchLever>();
            leverComponent.Handle = pivot;
            Transform arm = Models.Attach("hauler_lever_handle", pivot, Vector3.zero, Vector3.zero);
            if (arm != null) leverComponent.HandleRenderer = arm.GetComponentInChildren<Renderer>();

            // Shift Clock (aft bulkhead, right of the door): a starburst clock over four nixie tubes. Faces -x (turned to face +z).
            Transform clock = Group("ShiftClock", root);
            clock.localPosition = new Vector3(3.36f, ShipFloor, -2.42f);
            clock.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Models.Spawn("hauler_clock", clock, Vector3.zero, 0f);
            var shiftClock = clock.gameObject.AddComponent<ShiftClock>();
            shiftClock.Tubes = new TextMesh[4];
            for (int i = 0; i < 4; i++)
            {
                float z = 0.36f - i * 0.24f - (i >= 2 ? 0.04f : 0f); // the first digit is on the viewer's left (+z in the clock's frame)
                shiftClock.Tubes[i] = ScreenText(clock, "0", new Vector3(-0.249f, 1.615f, z), new Vector3(0f, 90f, 0f), 0.1f, 0.19f, new Color(1f, 0.6f, 0.2f));
            }

            // Nav table (bridge, port side): a brass orrery on a walnut table.
            Transform map = Group("StarMap", root);
            map.localPosition = new Vector3(-2.1f, ShipFloor, 6.0f);
            Models.Spawn("hauler_navtable", map, Vector3.zero, 0f);
            map.gameObject.AddComponent<StarMap>();

            // The Notice Board beside the forward doorway; stations along the hold and cabin.
            BuildNoticeBoard(root);
            BuildRecordWall(root);
            Models.Spawn("hauler_lockers", root, new Vector3(4.72f, 1.205f, 0.95f), 0f);
            Models.Spawn("hauler_seats", root, new Vector3(1.0f, ShipFloor, 0f), 0f);
            Models.Spawn("hauler_crates", root, new Vector3(0f, ShipFloor, 0f), 0f);
            // The nav CRT on the front console.
            ScreenText(root, "DROSS\nLZ-1", new Vector3(0f, 2.395f, 9.04f), Vector3.zero, 0.3f, 0.18f, CrtAmber);

            // ---- Light: the ship is the warm, cosy company home; the world outside stays dark ----
            Color warm = new Color(1f, 0.82f, 0.58f);
            PointLight(root, new Vector3(0f, 4.2f, -6.3f), warm, 10f, 2.6f);   // cargo hold
            PointLight(root, new Vector3(0f, 4.2f, -0.9f), warm, 11f, 2.8f);   // cabin, aft
            PointLight(root, new Vector3(0f, 4.2f, 2.6f), warm, 10f, 2.6f);    // cabin, fore
            PointLight(root, new Vector3(0f, 4.0f, 5.8f), warm, 10f, 2.6f);    // bridge
            PointLight(root, new Vector3(0f, 3.0f, 8.2f), new Color(1f, 0.78f, 0.5f), 7f, 1.4f); // console and canopy
            PointLight(root, new Vector3(-3.4f, 2.9f, -1.4f), new Color(1f, 0.7f, 0.3f), 5f, 1.2f); // the terminal's amber glow
            PointLight(root, new Vector3(0f, 4.6f, -10.0f), new Color(1f, 0.85f, 0.62f), 14f, 3.2f);  // the ramp flood
            PointLight(root, new Vector3(0f, 1.6f, -12.2f), new Color(1f, 0.85f, 0.62f), 7f, 1.6f);   // the ramp's foot

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetParent(root, false);
            spawn.localPosition = new Vector3(2.0f, 1.25f, -0.5f);
            spawn.localRotation = Quaternion.identity;

            var ship = root.gameObject.AddComponent<Ship>();
            ship.Ramp = ramp;
            // Hold + cabin + bridge (the bridge is narrower), from the deck to the roof slab.
            Vector3 localCentre = new Vector3(0f, 3.4f, 0.325f);
            ship.Interior = new Bounds(root.TransformPoint(localCentre), new Vector3(10.2f, 4.8f, 18.2f));
            ship.SpawnPoint = spawn;
            // The ship pet and its basket by the jump seats (left of the cabin, clear of the terminal and the seats).
            ShipPet.Build(root, new Vector3(-3.6f, ShipFloor, 1.4f), 90f);
            return ship;
        }

        /// <summary>The Record Wall: a walnut board on the forward bulkhead, across the doorway from the Notice Board.</summary>
        private static void BuildRecordWall(Transform root)
        {
            var board = new GameObject("RecordWall").transform;
            board.SetParent(root, false);
            board.localPosition = new Vector3(3.27f, 3.16f, 4.34f);
            Color walnut = new Color(0.353f, 0.227f, 0.141f), cream = new Color(0.89f, 0.83f, 0.69f);
            SignPlate(board, "RECORD WALL", new Vector3(0f, 0.56f, 0f), Vector3.zero, 2.2f, 0.3f, walnut * 0.7f, new Color(1f, 0.8f, 0.4f));
            TextMesh list = SignPlate(board, World.RecordWall.Empty, new Vector3(0f, -0.11f, 0f), Vector3.zero, 2.2f, 0.98f, walnut, cream);
            // Closes the gap between the two plates: a poster of the wall model hangs behind them.
            using (PropKit.Use(Surface.Painted)) PropKit.Block(board, new Vector3(0f, 0.395f, 0.01f), new Vector3(2.196f, 0.05f, 0.04f), walnut * 0.4f);
            // Room for a full board: the letters shrink to fit, never past this.
            var box = list.GetComponent<World.TextBox>();
            box.MaxCharacterSize = FitSize("SPECIES NAME   x0.00\n.\n.\n.\n.\n.", box.Width, box.Height);
            list.characterSize = Mathf.Min(list.characterSize, box.MaxCharacterSize);
            board.gameObject.AddComponent<World.RecordWall>().Text = list;
        }

        /// <summary>
        /// The notice board on the forward bulkhead, facing you when you spawn: the whole loop in a few lines on Mr. Wick's
        /// welcome sheet, plus the memos. The model is the frame, cork and sheets; the typewriter text is code (world text).
        /// </summary>
        private static void BuildNoticeBoard(Transform root)
        {
            var board = new GameObject("NoticeBoard").transform;
            board.SetParent(root, false);
            board.localPosition = new Vector3(-3.27f, 3.16f, 4.355f);
            Models.Spawn("hauler_noticeboard", board, Vector3.zero, 0f);
            const float k = 0.85f;      // the model is built at 0.85 of the 3.8 x 1.7 m board
            const float face = -0.0125f; // in front of the sheets (a few mm each)
            Color rust = new Color(0.56f, 0.23f, 0.15f);
            // Welcome sheet: x -1.68 .. -0.32, z -0.62 .. 0.22 (unscaled), left-aligned.
            TextMesh list = Paint(board, "1. LAND. HUNT. HAUL.\n2. SELL AT THE INTAKE.\n3. MEET THE QUOTA.\n4. BACK BY 04:00.\n    THE SHIP DOES NOT WAIT.",
                new Vector3(-1.68f * k, -0.2f * k, face), Vector3.zero, 1.36f * k, 0.84f * k, new Color(0.24f, 0.15f, 0.09f), PaperFont);
            list.anchor = TextAnchor.MiddleLeft;
            list.alignment = TextAlignment.Left;
            // Memos: "quota raised" (x 1.34 .. 1.74, z 0 .. 0.46) and the night shift note (x 1.32 .. 1.76, z -0.7 .. -0.28).
            Paint(board, "MEMO\nQUOTA\nRAISED\nAGAIN", new Vector3(1.54f * k, 0.23f * k, face), Vector3.zero, 0.4f * k, 0.46f * k, rust, PaperFont);
            Paint(board, "NIGHT SHIFT\nPAYS\nHAZARD PAY!", new Vector3(1.54f * k, -0.49f * k, face), Vector3.zero, 0.44f * k, 0.42f * k,
                new Color(0.24f, 0.15f, 0.09f), PaperFont);
        }
    }
}
