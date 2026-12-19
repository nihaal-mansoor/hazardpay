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

        private static Font SignFont => pal.hudFontBold != null ? pal.hudFontBold : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>The TextMesh character size that makes this text fit a box (world metres).</summary>
        private static float FitSize(string text, float maxWidth, float maxHeight)
        {
            const int size = 64;
            Font font = SignFont;
            string plain = System.Text.RegularExpressions.Regex.Replace(text, "<.*?>", "");
            font.RequestCharactersInTexture(plain, size);
            float widest = 1f;
            int lines = 0;
            foreach (string line in plain.Split('\n'))
            {
                lines++;
                float w = 0f;
                foreach (char ch in line)
                    if (font.GetCharacterInfo(ch, out CharacterInfo info, size)) w += info.advance;
                widest = Mathf.Max(widest, w);
            }
            return Mathf.Min(maxWidth / (widest * 0.1f), maxHeight / (lines * size * 0.1f * 1.2f));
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
                PropKit.Block(t, new Vector3(0f, 0f, 0.02f), new Vector3(width, height, 0.03f), plate);
                if (frame)
                {
                    Color edge = plate * 0.55f;
                    const float e = 0.03f;
                    PropKit.Block(t, new Vector3(0f, height / 2f - e / 2f, 0f), new Vector3(width, e, 0.035f), edge);
                    PropKit.Block(t, new Vector3(0f, -height / 2f + e / 2f, 0f), new Vector3(width, e, 0.035f), edge);
                    PropKit.Block(t, new Vector3(-width / 2f + e / 2f, 0f, 0f), new Vector3(e, height, 0.035f), edge);
                    PropKit.Block(t, new Vector3(width / 2f - e / 2f, 0f, 0f), new Vector3(e, height, 0.035f), edge);
                    Mesh bolt = LowPoly.Blob(5, 3);
                    float bx = width / 2f - 0.06f, by = height / 2f - 0.06f;
                    if (width > 0.4f && height > 0.25f)
                        foreach (var c in new[] { new Vector3(-bx, by), new Vector3(bx, by), new Vector3(-bx, -by), new Vector3(bx, -by) })
                            PropKit.Piece(t, bolt, c + new Vector3(0f, 0f, -0.005f), Vector3.one * 0.03f, PropKit.Steel);
                }
            }
            return Sign(t, text, new Vector3(0f, 0f, -0.004f), Vector3.zero, FitSize(text, width * 0.84f, height * 0.7f), ink);
        }

        /// <summary>Lettering painted straight onto a surface (hulls, floors, facades).</summary>
        private static TextMesh Paint(Transform parent, string text, Vector3 localPos, Vector3 euler, float width, float height, Color ink)
            => Sign(parent, text, localPos, euler, FitSize(text, width, height), ink);

        /// <summary>Glowing text on a screen (quota board, clock face, terminal).</summary>
        private static TextMesh ScreenText(Transform parent, string text, Vector3 localPos, Vector3 euler, float size, Color colour)
        {
            TextMesh tm = Sign(parent, text, localPos, euler, size, colour);
            tm.GetComponent<MeshRenderer>().sharedMaterial = pal.TextMaterial(tm.font, true);
            return tm;
        }

        // ---------- The ship ----------

        private static Ship BuildShip()
        {
            using var metal = PropKit.Use(Surface.Metal);
            Transform root = Group("Ship");
            root.localPosition = ShipCenter;

            Color hull = new Color(0.5f, 0.52f, 0.56f);
            Color floor = new Color(0.22f, 0.23f, 0.25f);
            Color orange = PropKit.CompanyOrange;

            // ---- Structure (collision; same footprint as always) ----
            Box(root, "Floor", new Vector3(0f, 0.02f, 0f), new Vector3(12.8f, 0.04f, 16.8f), floor);
            Box(root, "Wall_Back", new Vector3(0f, 2f, -8.2f), new Vector3(12.8f, 4f, 0.4f), hull);
            Box(root, "Wall_Left", new Vector3(-6.2f, 2f, 0f), new Vector3(0.4f, 4f, 16.8f), hull);
            Box(root, "Wall_Right", new Vector3(6.2f, 2f, 0f), new Vector3(0.4f, 4f, 16.8f), hull);
            Box(root, "Wall_Front_L", new Vector3(-3.95f, 2f, 8.2f), new Vector3(4.9f, 4f, 0.4f), hull);
            Box(root, "Wall_Front_R", new Vector3(3.95f, 2f, 8.2f), new Vector3(4.9f, 4f, 0.4f), hull);
            Box(root, "Lintel", new Vector3(0f, 3.5f, 8.2f), new Vector3(3f, 1f, 0.4f), hull);
            Box(root, "Roof", new Vector3(0f, 4.1f, 0f), new Vector3(12.8f, 0.2f, 16.8f), hull);

            // The door: an empty with the collider, so its painted details slide with it.
            var door = new GameObject("Door").transform;
            door.SetParent(root, false);
            door.localPosition = new Vector3(0f, 1.5f, 8.2f);
            door.gameObject.AddComponent<BoxCollider>().size = new Vector3(3f, 3f, 0.3f);
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Block(door, Vector3.zero, new Vector3(3f, 3f, 0.3f), Warning * 0.9f);
                PropKit.Block(door, new Vector3(0f, 0.65f, 0f), new Vector3(1f, 0.3f, 0.32f), Glass);                 // window slit
                PropKit.Block(door, new Vector3(0f, -1.2f, 0f), new Vector3(3f, 0.45f, 0.32f), PropKit.Oil);           // kick plate
                for (int i = 0; i < 6; i++)
                    PropKit.Block(door, new Vector3(-1.25f + i * 0.5f, -1.2f, 0f), new Vector3(0.18f, 0.5f, 0.33f), PropKit.HazardYellow, new Vector3(0f, 0f, 35f));
                PropKit.Block(door, new Vector3(0f, 0.05f, 0f), new Vector3(3f, 0.06f, 0.32f), PropKit.Oil);            // panel seam
                PropKit.Block(door, new Vector3(1.15f, 0f, 0.17f), new Vector3(0.08f, 0.7f, 0.06f), PropKit.DarkSteel); // handle
            }
            Box(root, "DoorLight_L", new Vector3(-1.9f, 3.3f, 8.45f), new Vector3(0.25f, 0.25f, 0.1f), RedGlow, default, true);
            Box(root, "DoorLight_R", new Vector3(1.9f, 3.3f, 8.45f), new Vector3(0.25f, 0.25f, 0.1f), RedGlow, default, true);

            // Landing legs: the collision struts, dressed as hydraulic legs with foot pads.
            foreach (var p in new[] { new Vector3(-6.6f, 0f, -8.6f), new Vector3(6.6f, 0f, -8.6f), new Vector3(-6.6f, 0f, 8.6f), new Vector3(6.6f, 0f, 8.6f) })
            {
                Box(root, "Strut", p + new Vector3(0f, 1f, 0f), new Vector3(0.6f, 2f, 0.6f), DarkSteel);
                PropKit.Piece(root, LowPoly.Prism(10), p + new Vector3(0f, 0.08f, 0f), new Vector3(1.3f, 0.16f, 1.3f), PropKit.DarkSteel);
                PropKit.Piece(root, LowPoly.Prism(8), p + new Vector3(0f, 2.6f, 0f), new Vector3(0.35f, 1.4f, 0.35f), PropKit.Steel);
                PropKit.Block(root, p + new Vector3(0f, 1.2f, 0f), new Vector3(0.66f, 0.12f, 0.66f), PropKit.HazardYellow);
            }

            // ---- Stations: every routine job is one E (docs/LOOK-AND-FEEL.md, section 1) ----

            // Quota Board (back wall, high): a framed screen.
            Box(root, "MonitorFrame", new Vector3(0f, 3.0f, -7.96f), new Vector3(5.1f, 1.75f, 0.08f), PropKit.DarkSteel);
            Box(root, "MonitorPanel", new Vector3(0f, 3.0f, -7.91f), new Vector3(4.8f, 1.5f, 0.04f), new Color(0.02f, 0.05f, 0.035f));
            TextMesh monitorText = ScreenText(root, "", new Vector3(0f, 3.0f, -7.87f), new Vector3(0f, 180f, 0f), 0.026f, new Color(0.35f, 1f, 0.55f));
            root.gameObject.AddComponent<ContractMonitor>().Screen = monitorText;

            // Terminal (Requisitions): a console desk with an angled screen and keyboard.
            Transform station = Group("TerminalStation", root);
            station.localPosition = new Vector3(0f, 0f, -7.3f);
            Box(station, "Desk", new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 0.9f), DarkSteel);
            PropKit.Block(station, new Vector3(0f, 1.13f, 0.12f), new Vector3(2.3f, 0.06f, 0.6f), PropKit.Steel, new Vector3(-12f, 0f, 0f));
            PropKit.Block(station, new Vector3(0f, 1.18f, 0.18f), new Vector3(1.1f, 0.04f, 0.28f), PropKit.Oil, new Vector3(-12f, 0f, 0f)); // keyboard
            PropKit.Block(station, new Vector3(0f, 1.7f, -0.32f), new Vector3(1.9f, 1.15f, 0.1f), PropKit.DarkSteel, new Vector3(-8f, 0f, 0f));
            PropKit.Block(station, new Vector3(0f, 1.7f, -0.265f), new Vector3(1.7f, 0.97f, 0.02f), new Color(0.05f, 0.3f, 0.14f), new Vector3(-8f, 0f, 0f), true);
            ScreenText(station, $"{Names.CorpUpper}\n{Names.StoreUpper}\n> press E_", new Vector3(0f, 1.7f, -0.25f), new Vector3(-8f, 180f, 0f), 0.022f,
                new Color(0.75f, 1f, 0.8f));
            SignPlate(station, Names.StoreUpper, new Vector3(0f, 0.75f, 0.47f), new Vector3(0f, 180f, 0f), 1.4f, 0.24f, orange, Ink);
            station.gameObject.AddComponent<Terminal>();

            // Intake Chute (back left): E sells everything.
            Transform chute = Group("DepositChute", root);
            chute.localPosition = new Vector3(-4.3f, 0f, -7.1f);
            using (PropKit.Use(Surface.Painted))
            {
                Box(chute, "Body", new Vector3(0f, 0.7f, 0f), new Vector3(2f, 1.4f, 1.1f), orange);
                PropKit.Block(chute, new Vector3(0f, 1.32f, 0f), new Vector3(2.05f, 0.18f, 1.15f), PropKit.DarkSteel);
                PropKit.Block(chute, new Vector3(0f, 1.05f, 0.4f), new Vector3(1.6f, 0.5f, 0.5f), PropKit.DarkSteel, new Vector3(35f, 0f, 0f)); // hopper lip
            }
            Box(chute, "Slot", new Vector3(0f, 1.15f, 0.56f), new Vector3(1.4f, 0.12f, 0.04f), new Color(1f, 0.8f, 0.2f), default, true);
            SignPlate(chute, "INTAKE", new Vector3(0f, 0.55f, 0.57f), new Vector3(0f, 180f, 0f), 1.1f, 0.3f, new Color(0.9f, 0.88f, 0.82f), Ink);
            chute.gameObject.AddComponent<DepositChute>();

            // Launch Lever (front right, by the door).
            Transform lever = Group("LaunchLever", root);
            lever.localPosition = new Vector3(3.6f, 0f, 6.4f);
            Box(lever, "Pedestal", new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 1f, 0.7f), DarkSteel);
            PropKit.Block(lever, new Vector3(0f, 1.02f, 0f), new Vector3(0.8f, 0.06f, 0.8f), PropKit.HazardYellow);
            PropKit.Block(lever, new Vector3(0f, 1.06f, 0f), new Vector3(0.12f, 0.04f, 0.5f), PropKit.Oil); // slot
            var pivot = new GameObject("HandlePivot").transform;
            pivot.SetParent(lever, false);
            pivot.localPosition = new Vector3(0f, 1.0f, 0f);
            GameObject handle = Box(pivot, "Handle", new Vector3(0f, 0.35f, 0f), new Vector3(0.12f, 0.7f, 0.12f), new Color(0.3f, 1f, 0.4f), default, true);
            var leverComponent = lever.gameObject.AddComponent<LaunchLever>();
            leverComponent.Handle = pivot;
            leverComponent.HandleRenderer = handle.GetComponent<Renderer>();
            SignPlate(lever, "LAUNCH", new Vector3(0f, 0.72f, -0.37f), Vector3.zero, 0.6f, 0.2f, PropKit.HazardYellow, Ink);

            // Shift Clock (right wall, by the door).
            Transform clock = Group("ShiftClock", root);
            clock.localPosition = new Vector3(5.92f, 0f, 4.2f);
            Box(clock, "Panel", new Vector3(0f, 1.75f, 0f), new Vector3(0.12f, 1.0f, 1.3f), new Color(0.12f, 0.13f, 0.15f));
            PropKit.Block(clock, new Vector3(-0.07f, 1.78f, 0f), new Vector3(0.02f, 0.5f, 1.05f), new Color(0.05f, 0.04f, 0.03f));
            Box(clock, "NightLamp", new Vector3(-0.07f, 1.38f, 0f), new Vector3(0.04f, 0.1f, 0.9f), new Color(0.3f, 0.45f, 1f), default, true);
            var shiftClock = clock.gameObject.AddComponent<ShiftClock>();
            shiftClock.Face = ScreenText(clock, "--:--", new Vector3(-0.085f, 1.78f, 0f), new Vector3(0f, 90f, 0f), 0.045f, new Color(1f, 0.75f, 0.3f));
            SignPlate(clock, "SHIFT CLOCK", new Vector3(-0.08f, 2.36f, 0f), new Vector3(0f, 90f, 0f), 1.3f, 0.2f, orange, Ink);

            // Nav Table (front left): hologram over a round table.
            Transform map = Group("StarMap", root);
            map.localPosition = new Vector3(-3.6f, 0f, 6.4f);
            Box(map, "Table", new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 1.2f), DarkSteel);
            PropKit.Piece(map, LowPoly.Prism(16), new Vector3(0f, 0.93f, 0f), new Vector3(1.0f, 0.04f, 1.0f), new Color(0.3f, 0.8f, 1f), default, true);
            GameObject planet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            planet.name = "Hologram";
            planet.transform.SetParent(map, false);
            planet.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            planet.transform.localScale = Vector3.one * 0.6f;
            planet.GetComponent<MeshFilter>().sharedMesh = LowPoly.Blob(10, 6);
            planet.GetComponent<Renderer>().sharedMaterial = pal.Get(new Color(0.3f, 0.8f, 1f), true);
            map.gameObject.AddComponent<StarMap>().Hologram = planet.transform;
            SignPlate(map, "NAV", new Vector3(0f, 0.62f, -0.61f), Vector3.zero, 0.6f, 0.22f, PropKit.Steel, Color.white);

            // Cargo hold: a painted frame and stencil on the floor.
            Box(root, "CargoFrame", new Vector3(-3.9f, 0.045f, -2.5f), new Vector3(3.4f, 0.02f, 7f), Warning);
            Box(root, "CargoInner", new Vector3(-3.9f, 0.05f, -2.5f), new Vector3(3f, 0.02f, 6.6f), floor);
            Paint(root, "CARGO HOLD", new Vector3(-3.9f, 0.065f, -2.5f), new Vector3(90f, -90f, 0f), 5f, 1.2f, Warning * 0.85f);

            BuildNoticeBoard(root, orange);
            DressShip(root, hull, orange);

            PointLight(root, new Vector3(0f, 3.6f, -4f), new Color(1f, 0.85f, 0.65f), 13f, 5.5f);
            PointLight(root, new Vector3(0f, 3.6f, 3.5f), new Color(1f, 0.85f, 0.65f), 13f, 5f);
            PointLight(root, new Vector3(-3.5f, 2.6f, -6.5f), new Color(0.6f, 1f, 0.75f), 6f, 1.5f); // terminal and chute glow
            PointLight(root, new Vector3(0f, 3.3f, 9.5f), new Color(1f, 0.8f, 0.5f), 10f, 1.5f); // porch light

            var spawn = new GameObject("SpawnPoint").transform;
            spawn.SetParent(root, false);
            spawn.localPosition = new Vector3(2.5f, 0.1f, -1f);
            spawn.localRotation = Quaternion.identity;

            var ship = root.gameObject.AddComponent<Ship>();
            ship.Door = door;
            ship.DoorClosedLocal = door.localPosition;
            ship.DoorOpenLocal = door.localPosition + new Vector3(3.1f, 0f, 0f);
            ship.Interior = new Bounds(ShipCenter + new Vector3(0f, 2f, 0f), new Vector3(12f, 4.2f, 16f));
            ship.SpawnPoint = spawn;
            return ship;
        }

        /// <summary>
        /// The notice board on the inside of the front wall, facing you when you spawn: the whole loop in six lines,
        /// printed on a sheet pinned to a framed board (zero inputs to read it).
        /// </summary>
        private static void BuildNoticeBoard(Transform root, Color orange)
        {
            const float x = -3.95f, y = 3.08f, z = 7.97f;
            var board = new GameObject("NoticeBoard").transform;
            board.SetParent(root, false);
            board.localPosition = new Vector3(x, y, z);
            using (PropKit.Use(Surface.Wood)) PropKit.Block(board, Vector3.zero, new Vector3(3.8f, 1.7f, 0.05f), new Color(0.36f, 0.27f, 0.18f));
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Block(board, new Vector3(0f, 0f, -0.03f), new Vector3(3.55f, 1.45f, 0.01f), new Color(0.88f, 0.85f, 0.76f)); // the sheet
                PropKit.Block(board, new Vector3(0f, 0.6f, -0.036f), new Vector3(3.55f, 0.24f, 0.01f), orange);                       // its header
            }
            Mesh pin = LowPoly.Blob(5, 3);
            foreach (var p in new[] { new Vector3(-1.7f, 0.66f), new Vector3(1.7f, 0.66f), new Vector3(-1.7f, -0.66f), new Vector3(1.7f, -0.66f) })
                PropKit.Piece(board, pin, p + new Vector3(0f, 0f, -0.045f), Vector3.one * 0.05f, new Color(0.8f, 0.15f, 0.1f));

            Paint(board, Names.CorpUpper + "  ·  NEW HIRE ORIENTATION", new Vector3(0f, 0.6f, -0.045f), Vector3.zero, 3.2f, 0.16f, Ink);
            const string accent = "<color=#B4501E>";
            const string end = "</color>";
            string body =
                $"{accent}1  LAND{end}   hold E on the launch lever\n" +
                $"{accent}2  HUNT{end}   hit the glowing weak points\n" +
                $"{accent}3  HARVEST{end}   hold E on a carcass\n" +
                $"{accent}4  SELL{end}   E at the intake chute\n" +
                $"{accent}5  QUOTA{end}   pay it by day 3, or be ejected\n" +
                $"{accent}6  LAUNCH{end}   04:00 sharp. We don't wait.";
            TextMesh text = Paint(board, body, new Vector3(-1.62f, -0.06f, -0.045f), Vector3.zero, 3.1f, 0.95f, Ink);
            text.anchor = TextAnchor.MiddleLeft;
            text.alignment = TextAlignment.Left;
            Paint(board, "Night shifts earn HAZARD PAY: loot is worth 50% more.", new Vector3(0f, -0.62f, -0.045f), Vector3.zero, 3.1f, 0.1f,
                new Color(0.2f, 0.3f, 0.5f));
        }

        /// <summary>The ship's look, inside and out. Visual only, except the engine pods, lockers and crates.</summary>
        private static void DressShip(Transform root, Color hull, Color orange)
        {
            // ===== Outside =====
            // Hazard stripes around the door frame.
            using (PropKit.Use(Surface.Painted))
                for (int i = 0; i < 6; i++)
                {
                    Color c = i % 2 == 0 ? PropKit.HazardYellow : PropKit.Oil;
                    PropKit.Block(root, new Vector3(-1.62f, 0.25f + i * 0.5f, 8.43f), new Vector3(0.22f, 0.5f, 0.04f), c);
                    PropKit.Block(root, new Vector3(1.62f, 0.25f + i * 0.5f, 8.43f), new Vector3(0.22f, 0.5f, 0.04f), i % 2 == 0 ? PropKit.Oil : PropKit.HazardYellow);
                }

            // Cockpit brow and windows above the door.
            PropKit.Block(root, new Vector3(0f, 4.05f, 8.55f), new Vector3(12.9f, 0.45f, 0.5f), hull * 0.75f);
            foreach (float wx in new[] { -4.6f, -2.4f, 2.4f, 4.6f })
                PropKit.Block(root, new Vector3(wx, 3.45f, 8.42f), new Vector3(1.9f, 0.45f, 0.05f), Glass, new Vector3(0f, 0f, wx < 0 ? 4f : -4f));

            // Tallow & Sons logo plate (left), caution plate (right), the ship's name painted on the hull.
            SignPlate(root, "TALLOW\n& SONS", new Vector3(-3.95f, 2.1f, 8.42f), new Vector3(0f, 180f, 0f), 1.9f, 1.3f, Color.white * 0.9f, orange * 0.85f);
            SignPlate(root, "CAUTION\nCREW MAY BE\nEJECTED", new Vector3(3.95f, 2.1f, 8.42f), new Vector3(0f, 180f, 0f), 1.5f, 1.0f, PropKit.HazardYellow, Ink);
            Paint(root, Names.Ship.ToUpper(), new Vector3(-6.42f, 1.9f, -1.5f), new Vector3(0f, 90f, 0f), 7f, 0.7f, Color.white * 0.85f);
            Paint(root, "T&S CONTRACT VESSEL 7", new Vector3(-6.42f, 1.3f, -1.5f), new Vector3(0f, 90f, 0f), 4.5f, 0.3f, Color.white * 0.75f);
            Paint(root, Names.Ship.ToUpper(), new Vector3(6.42f, 1.9f, -1.5f), new Vector3(0f, -90f, 0f), 7f, 0.7f, Color.white * 0.85f);
            using (PropKit.Use(Surface.Painted))
            {
                PropKit.Block(root, new Vector3(-6.43f, 2.9f, 0f), new Vector3(0.04f, 0.4f, 16.8f), orange);
                PropKit.Block(root, new Vector3(6.43f, 2.9f, 0f), new Vector3(0.04f, 0.4f, 16.8f), orange);
            }

            // Roof: a raised spine, chamfered edges, antenna with a dish and red beacon, vents.
            PropKit.Block(root, new Vector3(0f, 4.55f, -0.5f), new Vector3(3f, 0.7f, 14f), hull * 0.85f);
            PropKit.Block(root, new Vector3(-6.1f, 4.15f, 0f), new Vector3(0.9f, 0.5f, 16.9f), hull * 0.8f, new Vector3(0f, 0f, 35f));
            PropKit.Block(root, new Vector3(6.1f, 4.15f, 0f), new Vector3(0.9f, 0.5f, 16.9f), hull * 0.8f, new Vector3(0f, 0f, -35f));
            PropKit.Piece(root, LowPoly.Prism(6), new Vector3(4f, 5.7f, -5f), new Vector3(0.14f, 3f, 0.14f), PropKit.DarkSteel);
            PropKit.Piece(root, LowPoly.Prism(12), new Vector3(4f, 6.5f, -4.6f), new Vector3(1.3f, 0.12f, 1.3f), PropKit.Steel, new Vector3(-55f, 0f, 0f));
            PropKit.Block(root, new Vector3(4f, 7.25f, -5f), new Vector3(0.2f, 0.2f, 0.2f), new Color(1f, 0.15f, 0.1f), default, true);
            PropKit.Block(root, new Vector3(-3f, 5.0f, -4f), new Vector3(1.2f, 0.5f, 1.2f), PropKit.DarkSteel);
            PropKit.Block(root, new Vector3(-3f, 5.0f, 2f), new Vector3(1.2f, 0.5f, 1.2f), PropKit.DarkSteel);

            // Stub wings with running lights (red port, green starboard), above head height.
            foreach (int side in new[] { -1, 1 })
            {
                PropKit.Block(root, new Vector3(side * 7.6f, 3.5f, -2f), new Vector3(2.6f, 0.22f, 5f), hull * 0.8f, new Vector3(0f, 0f, side * -10f));
                PropKit.Block(root, new Vector3(side * 8.85f, 3.28f, -2f), new Vector3(0.18f, 0.18f, 0.5f),
                    side < 0 ? new Color(1f, 0.15f, 0.1f) : new Color(0.2f, 1f, 0.35f), default, true);
            }

            // Engine pods at the back: two big nacelles with glowing nozzles (solid down to the ground: no gap under them).
            foreach (int side in new[] { -1, 1 })
            {
                Transform pod = PropKit.Root(root, "EnginePod", new Vector3(side * 3.6f, 0f, -10.2f));
                PropKit.Piece(pod, LowPoly.Prism(12), new Vector3(0f, 1.55f, 0f), new Vector3(2.9f, 3.6f, 2.9f), hull * 0.7f, new Vector3(90f, 0f, 0f));
                PropKit.Piece(pod, LowPoly.Prism(12), new Vector3(0f, 1.55f, 0.6f), new Vector3(3.0f, 0.35f, 3.0f), orange * 0.85f, new Vector3(90f, 0f, 0f));
                PropKit.Piece(pod, LowPoly.Prism(12), new Vector3(0f, 1.55f, -1.7f), new Vector3(3.05f, 0.3f, 3.05f), PropKit.DarkSteel, new Vector3(90f, 0f, 0f));
                PropKit.Piece(pod, LowPoly.Prism(12), new Vector3(0f, 1.55f, -1.86f), new Vector3(2.0f, 0.05f, 2.0f), new Color(1f, 0.5f, 0.15f), new Vector3(90f, 0f, 0f))
                    .GetComponent<Renderer>().sharedMaterial = pal.Get(new Color(0.9f, 0.4f, 0.12f), true, 0.6f); // banked engines: a dull glow
                PropKit.Block(pod, new Vector3(0f, 0.15f, 0f), new Vector3(1.6f, 0.3f, 3.2f), PropKit.DarkSteel);
                PropKit.Solid(pod, new Vector3(0f, 1.5f, 0f), new Vector3(2.9f, 3f, 3.6f));
            }

            // ===== Inside =====
            // Wall ribs (skipping the lockers and the clock), ceiling beams and light fixtures.
            for (float z = -6.6f; z <= 6.7f; z += 2.2f)
            {
                bool leftBlocked = (z > -0.5f && z < 2.6f) || (z > 3.4f && z < 5.0f); // seats, poster
                if (!leftBlocked) PropKit.Block(root, new Vector3(-5.92f, 2f, z), new Vector3(0.16f, 3.9f, 0.3f), hull * 0.7f);
                bool blocked = (z > -5.8f && z < -0.2f) || (z > 3.3f && z < 5.1f);
                if (!blocked) PropKit.Block(root, new Vector3(5.92f, 2f, z), new Vector3(0.16f, 3.9f, 0.3f), hull * 0.7f);
                PropKit.Block(root, new Vector3(0f, 3.88f, z), new Vector3(11.8f, 0.2f, 0.3f), PropKit.DarkSteel);
            }
            foreach (float lz in new[] { -4f, 3.5f })
            {
                PropKit.Block(root, new Vector3(0f, 3.86f, lz), new Vector3(1.4f, 0.12f, 0.5f), PropKit.DarkSteel);
                PropKit.Block(root, new Vector3(0f, 3.79f, lz), new Vector3(1.2f, 0.03f, 0.36f), new Color(1f, 0.9f, 0.7f), default, true);
            }

            // Ceiling pipes and cable runs.
            Mesh pipe = LowPoly.Prism(8);
            PropKit.Piece(root, pipe, new Vector3(-4.6f, 3.65f, 0f), new Vector3(0.28f, 16f, 0.28f), PropKit.Steel, new Vector3(90f, 0f, 0f));
            PropKit.Piece(root, pipe, new Vector3(4.8f, 3.65f, 0f), new Vector3(0.22f, 16f, 0.22f), orange * 0.8f, new Vector3(90f, 0f, 0f));
            PropKit.Piece(root, pipe, new Vector3(4.4f, 3.7f, 0f), new Vector3(0.14f, 16f, 0.14f), PropKit.DarkSteel, new Vector3(90f, 0f, 0f));

            // Floor: a darker centre walkway with grate seams, hazard stripes at the door.
            PropKit.Block(root, new Vector3(1.5f, 0.043f, 0.5f), new Vector3(2.2f, 0.01f, 14f), PropKit.DarkSteel * 1.1f);
            for (float z = -6f; z <= 7f; z += 1.1f) PropKit.Block(root, new Vector3(1.5f, 0.05f, z), new Vector3(2.2f, 0.01f, 0.04f), PropKit.Oil);
            using (PropKit.Use(Surface.Painted))
                for (int i = 0; i < 6; i++)
                    PropKit.Block(root, new Vector3(-1.25f + i * 0.5f, 0.045f, 7.6f), new Vector3(0.5f, 0.01f, 0.4f), i % 2 == 0 ? PropKit.HazardYellow : PropKit.Oil);

            // Fold-up jump seats along the left wall (flat against it), with orange straps.
            for (int i = 0; i < 3; i++)
            {
                float z = 0.6f + i * 0.75f;
                PropKit.Block(root, new Vector3(-5.85f, 1.25f, z), new Vector3(0.1f, 0.6f, 0.55f), PropKit.DarkSteel);
                PropKit.Block(root, new Vector3(-5.79f, 1.25f, z), new Vector3(0.02f, 0.55f, 0.08f), orange);
            }

            // A cargo net on the wall above the hold.
            for (int i = 0; i < 7; i++)
                PropKit.Block(root, new Vector3(-5.95f, 2.6f, -5.2f + i * 0.9f), new Vector3(0.03f, 1.8f, 0.03f), PropKit.Oil);
            for (int i = 0; i < 3; i++)
                PropKit.Block(root, new Vector3(-5.95f, 1.9f + i * 0.7f, -2.5f), new Vector3(0.03f, 0.03f, 5.5f), PropKit.Oil);

            // A company poster on the left wall.
            SignPlate(root, $"{Names.CorpUpper}\nVALUES YOUR\nSACRIFICE", new Vector3(-5.96f, 2.35f, 4.2f), new Vector3(0f, -90f, 0f), 1.1f, 1.2f,
                new Color(0.86f, 0.8f, 0.66f), orange * 0.8f);

            // Crew lockers on the right wall (one solid block), with a small plate.
            Transform lockers = PropKit.Root(root, "Lockers", new Vector3(5.72f, 0f, -3f));
            using (PropKit.Use(Surface.Painted))
                for (int i = 0; i < 7; i++)
                {
                    float z = -2.25f + i * 0.75f;
                    PropKit.Block(lockers, new Vector3(0f, 1f, z), new Vector3(0.55f, 2f, 0.72f), i % 3 == 0 ? PropKit.FadedTeal : PropKit.DarkSteel);
                    PropKit.Block(lockers, new Vector3(-0.28f, 1.55f, z), new Vector3(0.02f, 0.12f, 0.4f), PropKit.Oil);
                    PropKit.Block(lockers, new Vector3(-0.28f, 1.0f, z + 0.25f), new Vector3(0.03f, 0.25f, 0.05f), PropKit.Steel);
                }
            PropKit.Solid(lockers, new Vector3(0f, 1f, 0f), new Vector3(0.55f, 2f, 5.25f));
            SignPlate(lockers, "CREW", new Vector3(-0.29f, 1.82f, 0f), new Vector3(0f, 90f, 0f), 0.6f, 0.16f, Color.white * 0.85f, Ink, false);

            // Spare crates.
            PropKit.Crate(root, new Vector3(-5.35f, 0f, 3.2f), 0f, 1.1f, PropKit.Wood);
        }
    }
}
