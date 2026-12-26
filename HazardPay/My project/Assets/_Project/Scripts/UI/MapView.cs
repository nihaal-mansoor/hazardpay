using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Networking;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>
    /// What you've walked through today, for the map (docs/DESIGN-V2.md 13.6): the plant rooms you entered and the
    /// sites you visited. Updated a few times a second from UiRoot, reset when a new plant is built.
    /// </summary>
    public static class MapTracker
    {
        public static readonly HashSet<int> Rooms = new HashSet<int>();
        public static readonly HashSet<SiteInfo> SitesSeen = new HashSet<SiteInfo>();
        private static PlantLayout layout;
        private static float next;

        public static void Tick()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;
            if (WorldBuilder.PlantLayout != layout)
            {
                layout = WorldBuilder.PlantLayout;
                Rooms.Clear();
                SitesSeen.Clear();
            }
            if (gm.State != RunState.Landed) return;
            Vector3 p = gm.Player.transform.position;
            SiteInfo site = Sites.At(p);
            if (site != null) SitesSeen.Add(site);
            if (layout == null || p.x < WorldBuilder.InteriorOrigin.x - 20f) return;
            int room = RoomAt(layout, p);
            if (room >= 0) Rooms.Add(room);
        }

        /// <summary>Test hook (bridge exec): stand in the plant's lobby and mark the rooms of tiers up to N as entered.</summary>
        public static string TestVisitPlant(string tiers)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || WorldBuilder.PlantLayout == null) return "error: no plant";
            Tick();
            var cc = gm.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            gm.Player.transform.position = WorldBuilder.PlantLobbyPoint;
            cc.enabled = true;
            int max = int.TryParse(tiers, out int t) ? t : 1;
            layout = WorldBuilder.PlantLayout;
            foreach (PlantRoom r in layout.Rooms) if (r.Tier <= max) Rooms.Add(r.Id);
            return $"visited {Rooms.Count} rooms";
        }

        /// <summary>The plant room (or corridor) containing a world point, or -1.</summary>
        public static int RoomAt(PlantLayout l, Vector3 world)
        {
            Vector3 g = world - WorldBuilder.PlantGridOrigin;
            float u = PlantGen.Unit;
            int best = -1;
            foreach (PlantRoom r in l.Rooms)
            {
                if (g.x < r.X * u || g.x > (r.X + r.W) * u || g.z < r.Z * u || g.z > (r.Z + r.D) * u) continue;
                float dy = g.y - r.Floor;
                if (r.Kind == PlantRoomKind.Stairs ? dy < -5f || dy > 3.5f : dy < -1.2f || dy > 3.5f) continue;
                if (best < 0 || r.IsRoom) best = r.Id;
            }
            return best;
        }

        /// <summary>Sellable loot still lying in a plant room.</summary>
        public static bool LootLeft(PlantLayout l, PlantRoom r)
        {
            float u = PlantGen.Unit;
            foreach (WorldItem w in WorldItem.All)
            {
                if (w == null || w.Item == null || !w.Item.IsSellable) continue;
                Vector3 g = w.transform.position - WorldBuilder.PlantGridOrigin;
                if (g.x < r.X * u || g.x > (r.X + r.W) * u || g.z < r.Z * u || g.z > (r.Z + r.D) * u) continue;
                float dy = g.y - r.Floor;
                if (dy > -1f && dy < 3.5f) return true;
            }
            return false;
        }

        public static bool LootLeft(SiteInfo s)
        {
            foreach (WorldItem w in WorldItem.All)
                if (w != null && w.Item != null && w.Item.IsSellable && s.Contains(w.transform.position)) return true;
            foreach (Carcass c in Carcass.All)
                if (c != null && s.Contains(c.transform.position)) return true;
            return false;
        }
    }

    /// <summary>
    /// The Survey Tablet's map, in the reference's style: a floor plan with named rooms, red where loot is left, blue
    /// where you've searched; area tabs (Dross Surface / Plant 3), a floor selector (1F / B1 / B2) and a legend.
    /// Without a tablet: "No survey data."
    /// </summary>
    public class MapView
    {
        private readonly VisualElement root, areaTabs, floors, legend;
        private readonly Label empty;
        private readonly Canvas canvas;
        private readonly Label[] areaLabels = new Label[2];
        private readonly Label[] floorLabels = new Label[3];
        private int area = 1, floor = 1; // area 0 surface, 1 plant; floor = tier 1..3
        private bool hasTablet;

        public string Description { get; private set; } = "";

        public MapView(VisualElement parent)
        {
            root = parent;
            areaTabs = Ui.El(root, "map-area-tabs");
            Ui.Chip(areaTabs, "A").style.marginRight = 22f;
            areaLabels[0] = Ui.Text(areaTabs, $"{Names.Planet1} Surface", "area-tab");
            areaLabels[1] = Ui.Text(areaTabs, "Rendering Plant 3", "area-tab");
            Ui.Chip(areaTabs, "D");
            areaLabels[0].Clickable(null, () => { area = 0; Ui.Tick(); });
            areaLabels[1].Clickable(null, () => { area = 1; Ui.Tick(); });

            canvas = new Canvas(this);
            canvas.AddToClassList("map-canvas");
            root.Add(canvas);

            floors = Ui.El(root, "floors");
            string[] names = { "1F", "B1", "B2" };
            for (int i = 0; i < 3; i++)
            {
                int k = i + 1;
                floorLabels[i] = Ui.Text(floors, names[i], "floor");
                floorLabels[i].Clickable(null, () => { floor = k; Ui.Tick(); });
            }

            legend = Ui.El(root, "legend");
            var red = Ui.El(legend, "legend-sw");
            red.style.backgroundColor = Ui.RoomRed;
            Ui.Text(legend, "Loot left", "legend-label");
            var blue = Ui.El(legend, "legend-sw");
            blue.style.backgroundColor = Ui.RoomBlue;
            Ui.Text(legend, "Searched", "legend-label");

            empty = Ui.Text(root, "", "map-empty");
        }

        public void Tick(bool tablet)
        {
            hasTablet = tablet;
            GameManager gm = GameManager.Instance;
            bool plant = WorldBuilder.PlantLayout != null;
            bool show = tablet && gm != null && gm.State == RunState.Landed;
            areaTabs.Show(show);
            canvas.Show(show);
            legend.Show(show);
            floors.Show(show && area == 1 && plant);
            empty.Show(!show);
            if (!tablet) empty.SetText($"No survey data. {Names.Store} stocks the Survey Tablet.");
            else if (!show) empty.SetText("No survey data in orbit. Land first.");
            for (int i = 0; i < 2; i++) areaLabels[i].Set("sel", area == i);
            for (int i = 0; i < 3; i++) floorLabels[i].Set("sel", floor == i + 1);
            Description = !show ? "" : area == 1 ? "Rooms you've entered: red where loot is left, blue once searched." : "Sites you've visited today: red where loot is left, blue once searched.";
            if (show) canvas.Refresh(area, floor);
        }

        public void HandleKeys(Keyboard kb)
        {
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) { area = 0; Ui.Tick(); }
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) { area = 1; Ui.Tick(); }
            if (area == 1)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) { floor = Mathf.Max(1, floor - 1); Ui.Tick(); }
                if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) { floor = Mathf.Min(3, floor + 1); Ui.Tick(); }
            }
        }

        /// <summary>Opens on the floor you're on.</summary>
        public void FollowPlayer()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || WorldBuilder.PlantLayout == null) return;
            Vector3 p = gm.Player.transform.position;
            area = p.x > WorldBuilder.InteriorOrigin.x - 20f ? 1 : 0;
            int r = MapTracker.RoomAt(WorldBuilder.PlantLayout, p);
            if (r >= 0) floor = Mathf.Clamp(WorldBuilder.PlantLayout.Rooms[r].Tier, 1, 3);
        }

        /// <summary>The painted map plus its room-name labels.</summary>
        private class Canvas : VisualElement
        {
            private readonly MapView owner;
            private int area, floor;
            private readonly List<Label> labels = new List<Label>();
            private int labelsUsed;

            public Canvas(MapView owner)
            {
                this.owner = owner;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Refresh(int a, int f)
            {
                area = a;
                floor = f;
                // Labels are laid out here (not while painting: the hierarchy can't change during a repaint).
                labelPass = true;
                using (var dry = new Painter2D()) Paint(dry);
                labelPass = false;
                MarkDirtyRepaint();
            }

            private bool labelPass;
            private readonly Label scratch = new Label();

            private Label NextLabel()
            {
                if (!labelPass) return scratch; // painting pass: labels are left alone
                if (labelsUsed < labels.Count) return labels[labelsUsed++];
                Label l = Ui.Text(this, "", "map-room-label");
                labels.Add(l);
                labelsUsed++;
                return l;
            }

            private void Draw(MeshGenerationContext mgc) => Paint(mgc.painter2D);

            private void Paint(Painter2D painter)
            {
                if (labelPass) labelsUsed = 0;
                Rect r = contentRect;
                if (r.width < 10f) return;
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.Player == null) return;
                if (area == 1 && WorldBuilder.PlantLayout != null) DrawPlant(painter, r, gm);
                else DrawSurface(painter, r, gm);
                if (labelPass) for (int i = labelsUsed; i < labels.Count; i++) labels[i].Show(false);
            }

            // ---- Plant 3 ----
            private void DrawPlant(Painter2D p, Rect r, GameManager gm)
            {
                PlantLayout l = WorldBuilder.PlantLayout;
                float u = PlantGen.Unit;
                // Frame this floor only (each tier is its own floor plan), with a little room around it.
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (PlantRoom room in l.Rooms)
                {
                    if (room.Tier != floor) continue;
                    minX = Mathf.Min(minX, room.X * u); maxX = Mathf.Max(maxX, (room.X + room.W) * u);
                    minZ = Mathf.Min(minZ, room.Z * u); maxZ = Mathf.Max(maxZ, (room.Z + room.D) * u);
                }
                if (minX > maxX) { minX = l.MinX * u; maxX = l.MaxX * u; minZ = l.MinZ * u; maxZ = l.MaxZ * u; }
                minX -= u; maxX += u; minZ -= u; maxZ += u;
                float scale = Mathf.Min((r.width - 40f) / (maxX - minX), (r.height - 40f) / (maxZ - minZ));
                Vector2 off = new Vector2(r.width / 2f - (minX + maxX) / 2f * scale, r.height / 2f + (minZ + maxZ) / 2f * scale);
                Vector2 Map(float gx, float gz) => new Vector2(off.x + gx * scale, off.y - gz * scale);

                foreach (PlantRoom room in l.Rooms)
                {
                    if (room.Tier != floor || !MapTracker.Rooms.Contains(room.Id)) continue;
                    Vector2 a = Map(room.X * u, (room.Z + room.D) * u), b = Map((room.X + room.W) * u, room.Z * u);
                    bool loot = MapTracker.LootLeft(l, room);
                    Color fillC = !room.IsRoom ? new Color(0.24f, 0.33f, 0.4f, 0.85f) : loot ? Ui.RoomRed : Ui.RoomBlue;
                    fillC.a = 0.9f;
                    Rectangle(p, a, b, fillC, new Color(0.82f, 0.86f, 0.88f, 0.55f), 1.5f);
                    if (room.IsRoom && (b.x - a.x) > 46f)
                    {
                        Label lab = NextLabel();
                        lab.Show(true);
                        lab.SetText(RoomName(room.Kind));
                        lab.style.left = a.x;
                        lab.style.top = a.y;
                        lab.style.width = b.x - a.x;
                        lab.style.height = b.y - a.y;
                    }
                }
                // Doorways between rooms you've seen.
                foreach (PlantLink link in l.Links)
                {
                    if (!MapTracker.Rooms.Contains(link.A) && !MapTracker.Rooms.Contains(link.B)) continue;
                    PlantRoom ra = l.Rooms[link.A];
                    if (ra.Tier != floor && l.Rooms[link.B].Tier != floor) continue;
                    Vector2 c = Map(link.PX, link.PZ);
                    Vector2 half = link.AlongX ? new Vector2(1.6f * scale, 2f) : new Vector2(2f, 1.6f * scale);
                    Rectangle(p, c - half, c + half, new Color(0.35f, 0.55f, 0.85f, 0.95f), Color.clear, 0f);
                }
                // Exits.
                DrawExit(p, l, l.Exit, Map, new Color(0.42f, 0.8f, 0.47f), floor);
                DrawExit(p, l, l.FireExit, Map, new Color(0.88f, 0.66f, 0.29f), floor);

                // You and the crew.
                Vector3 me = gm.Player.transform.position - WorldBuilder.PlantGridOrigin;
                int myRoom = MapTracker.RoomAt(l, gm.Player.transform.position);
                if (myRoom >= 0 && l.Rooms[myRoom].Tier == floor) DrawYou(p, Map(me.x, me.z), gm.Player.transform.forward);
                foreach (NetPlayer np in NetPlayer.All)
                {
                    if (np == null || np.IsOwner || !np.IsSpawned) continue;
                    int cr = MapTracker.RoomAt(l, np.transform.position);
                    if (cr < 0 || l.Rooms[cr].Tier != floor) continue;
                    Vector3 c = np.transform.position - WorldBuilder.PlantGridOrigin;
                    Dot(p, Map(c.x, c.z), 5f, new Color(0.9f, 0.886f, 0.847f, 0.9f));
                }
            }

            private static void DrawExit(Painter2D p, PlantLayout l, PlantOpening o, System.Func<float, float, Vector2> map, Color c, int floor)
            {
                if (o.Room < 0 || !MapTracker.Rooms.Contains(o.Room) || l.Rooms[o.Room].Tier != floor) return;
                Vector2 at = map(o.PX, o.PZ);
                Rectangle(p, at - new Vector2(7f, 7f), at + new Vector2(7f, 7f), c, new Color(0f, 0f, 0f, 0.6f), 1f);
            }

            public static string RoomName(PlantRoomKind k) => k switch
            {
                PlantRoomKind.Lobby => "Lobby",
                PlantRoomKind.Office => "Office",
                PlantRoomKind.Lockers => "Locker Room",
                PlantRoomKind.Canteen => "Canteen",
                PlantRoomKind.Storage => "Storage",
                PlantRoomKind.VatHall => "Vat Hall",
                PlantRoomKind.Conveyor => "Conveyor Hall",
                PlantRoomKind.PipeHall => "Pipe Hall",
                PlantRoomKind.Control => "Control Room",
                PlantRoomKind.ColdStore => "Cold Store",
                PlantRoomKind.Pressure => "Pressure Room",
                PlantRoomKind.Nest => "???",
                _ => ""
            };

            // ---- Dross surface ----
            private void DrawSurface(Painter2D p, Rect r, GameManager gm)
            {
                var sites = new List<SiteInfo>();
                foreach (SiteInfo s in Sites.All)
                    if (!s.Hidden && s.Centre.x < WorldBuilder.InteriorOrigin.x - 40f) sites.Add(s);
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                void Grow(Vector3 v, float pad)
                {
                    min = Vector2.Min(min, new Vector2(v.x - pad, v.z - pad));
                    max = Vector2.Max(max, new Vector2(v.x + pad, v.z + pad));
                }
                foreach (SiteInfo s in sites) Grow(s.Centre, s.Radius);
                if (gm.Ship != null) Grow(gm.Ship.transform.position, 20f);
                foreach (Vector3[] road in WorldBuilder.RoadPaths) foreach (Vector3 v in road) Grow(v, 4f);
                if (min.x > max.x) return;
                float scale = Mathf.Min((r.width - 40f) / (max.x - min.x), (r.height - 40f) / (max.y - min.y));
                Vector2 centre = (min + max) / 2f;
                Vector2 Map(Vector3 w) => new Vector2(r.width / 2f + (w.x - centre.x) * scale, r.height / 2f - (w.z - centre.y) * scale);

                // Roads.
                p.strokeColor = new Color(0.62f, 0.64f, 0.6f, 0.45f);
                p.lineWidth = Mathf.Max(2f, 5f * scale);
                p.lineJoin = LineJoin.Round;
                foreach (Vector3[] road in WorldBuilder.RoadPaths)
                {
                    if (road == null || road.Length < 2) continue;
                    p.BeginPath();
                    p.MoveTo(Map(road[0]));
                    for (int i = 1; i < road.Length; i++) p.LineTo(Map(road[i]));
                    p.Stroke();
                }

                // Sites: seen ones are filled red or blue, unseen ones only outlined (you know where they are, not what's left).
                foreach (SiteInfo s in sites)
                {
                    bool seen = MapTracker.SitesSeen.Contains(s);
                    Color fillC = !seen ? new Color(0.1f, 0.12f, 0.12f, 0.35f) : MapTracker.LootLeft(s) ? Ui.RoomRed : Ui.RoomBlue;
                    Vector2 c = Map(s.Centre);
                    float rad = Mathf.Max(10f, s.Radius * scale);
                    p.fillColor = new Color(fillC.r, fillC.g, fillC.b, seen ? 0.85f : 0.35f);
                    p.BeginPath();
                    p.Arc(c, rad, 0f, 360f);
                    p.Fill();
                    p.strokeColor = new Color(0.82f, 0.86f, 0.88f, seen ? 0.6f : 0.3f);
                    p.lineWidth = 1.5f;
                    p.Stroke();
                    Label lab = NextLabel();
                    lab.Show(true);
                    lab.SetText(s.Name);
                    lab.style.left = c.x - 90f;
                    lab.style.top = c.y - 14f;
                    lab.style.width = 180f;
                    lab.style.height = 28f;
                    lab.style.color = seen ? Ui.Hi : Ui.Grey;
                }

                // The ship.
                if (gm.Ship != null)
                {
                    Vector2 c = Map(gm.Ship.transform.position);
                    Rectangle(p, c - new Vector2(9f, 6f), c + new Vector2(9f, 6f), new Color(0.9f, 0.886f, 0.847f, 0.95f), Color.clear, 0f);
                    Label lab = NextLabel();
                    lab.Show(true);
                    lab.SetText(Names.Ship);
                    lab.style.left = c.x - 90f;
                    lab.style.top = c.y + 8f;
                    lab.style.width = 180f;
                    lab.style.height = 24f;
                    lab.style.color = Ui.Hi;
                }

                Vector3 me = gm.Player.transform.position;
                if (me.x < WorldBuilder.InteriorOrigin.x - 20f) DrawYou(p, Map(me), gm.Player.transform.forward);
                foreach (NetPlayer np in NetPlayer.All)
                    if (np != null && !np.IsOwner && np.IsSpawned && np.transform.position.x < WorldBuilder.InteriorOrigin.x - 20f)
                        Dot(p, Map(np.transform.position), 5f, new Color(0.9f, 0.886f, 0.847f, 0.9f));
            }

            // ---- Shapes ----
            private static void Rectangle(Painter2D p, Vector2 a, Vector2 b, Color fill, Color stroke, float width)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(a.x, a.y));
                p.LineTo(new Vector2(b.x, a.y));
                p.LineTo(new Vector2(b.x, b.y));
                p.LineTo(new Vector2(a.x, b.y));
                p.ClosePath();
                p.fillColor = fill;
                p.Fill();
                if (width > 0f)
                {
                    p.strokeColor = stroke;
                    p.lineWidth = width;
                    p.Stroke();
                }
            }

            private static void Dot(Painter2D p, Vector2 c, float r, Color col)
            {
                p.fillColor = col;
                p.BeginPath();
                p.Arc(c, r, 0f, 360f);
                p.Fill();
            }

            /// <summary>You: an arrow pointing where you face (north is up).</summary>
            private static void DrawYou(Painter2D p, Vector2 c, Vector3 forward)
            {
                float a = Mathf.Atan2(forward.x, forward.z);
                Vector2 Rot(Vector2 v) => new Vector2(v.x * Mathf.Cos(a) + v.y * Mathf.Sin(a), -v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));
                Vector2 tip = Rot(new Vector2(0f, -12f)), l = Rot(new Vector2(-8f, 9f)), m = Rot(new Vector2(0f, 4f)), r = Rot(new Vector2(8f, 9f));
                p.fillColor = new Color(0.95f, 0.93f, 0.88f, 1f);
                p.strokeColor = new Color(0f, 0f, 0f, 0.7f);
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.MoveTo(c + tip);
                p.LineTo(c + r);
                p.LineTo(c + m);
                p.LineTo(c + l);
                p.ClosePath();
                p.Fill();
                p.Stroke();
            }
        }
    }

    /// <summary>
    /// The Files tab (docs/DESIGN-V2.md 13.7): notes you've read, the Field Guide (creatures you've met), and the
    /// contract, on a typewritten page.
    /// </summary>
    public class FilesView
    {
        private readonly VisualElement list;
        private readonly Label title, body, sign;
        private readonly List<(string head, string title, string body, string sign)> entries = new List<(string, string, string, string)>();
        private readonly List<Label> rows = new List<Label>();
        private int index;
        private string sig;

        public string Description { get; private set; } = "";

        public FilesView(VisualElement parent)
        {
            list = Ui.El(parent, "files-list");
            VisualElement page = Ui.El(parent, "file-page");
            title = Ui.Text(page, "", "file-title", "f-type");
            body = Ui.Text(page, "", "file-body", "f-type");
            sign = Ui.Text(page, "", "file-sign", "f-type");
        }

        private void Collect()
        {
            entries.Clear();
            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                var owned = Benefits.OwnedList();
                string perks = owned.Count == 0 ? "" : "\n\nBENEFITS PACKAGE\n" + string.Join("\n", owned.ConvertAll(b => $"- {b.Name}: {b.Effect}"));
                string policy = "The ship launches at 04:00 local. Contractors not aboard at departure are reclassified as local assets " +
                                "and replaced at the contractor's expense.\n\nThe quota is taken from your credits on pay day, and out of the hold if they don't cover it. What is left is yours.";
                entries.Add(("COMPANY", "Contract", $"Credits: {gm.Credits} of the {gm.Quota} {Names.Currency} due on pay day\nDays left in this pay period: {gm.DaysLeft}\n\n{policy}{perks}",
                    $"{Names.Mascot}, for {Names.Corp}"));
            }
            if (Content.Creatures != null)
                foreach (Data.CreatureData c in Content.Creatures)
                    if (Journal.Met(c) || HuntRecords.Find(c.displayName) != null)
                        entries.Add(("FIELD GUIDE", c.displayName, Journal.FieldNotes(c) + "\n\n" + Journal.Record(c), "Field notes"));
            if (HuntRecords.RecipeMask != 0) entries.Add(("FIELD GUIDE", "Recipes", Journal.RecipeBook(), "Recipe book"));
            foreach (Lore.Page n in Journal.Notes) entries.Add(("NOTES", n.Title, n.Body, n.Signed));
        }

        public void Tick()
        {
            Collect();
            string now = string.Join("|", entries.ConvertAll(e => e.title));
            if (now != sig)
            {
                sig = now;
                list.Clear();
                rows.Clear();
                string head = null;
                for (int i = 0; i < entries.Count; i++)
                {
                    if (entries[i].head != head)
                    {
                        head = entries[i].head;
                        Ui.Text(list, head, "file-head");
                    }
                    int k = i;
                    Label row = Ui.Text(list, entries[i].title, "file-item");
                    row.Clickable(() => { if (index != k) { index = k; Ui.Tick(); } }, null);
                    rows.Add(row);
                }
                if (Content.Creatures != null)
                {
                    int met = 0;
                    foreach (Data.CreatureData c in Content.Creatures) if (Journal.Met(c) || HuntRecords.Find(c.displayName) != null) met++;
                    if (met == 0) Ui.Text(list, "FIELD GUIDE", "file-head");
                    Ui.Text(list, $"{met} of {Content.Creatures.Length} creatures recorded", "file-item", "locked");
                }
                if (Journal.Notes.Count == 0)
                {
                    Ui.Text(list, "NOTES", "file-head");
                    Ui.Text(list, "None found yet", "file-item", "locked");
                }
            }
            index = Mathf.Clamp(index, 0, Mathf.Max(0, entries.Count - 1));
            for (int i = 0; i < rows.Count; i++) rows[i].Set("sel", i == index);
            if (entries.Count > 0)
            {
                var e = entries[index];
                title.SetText(e.title);
                body.SetText(e.body);
                sign.SetText(e.sign ?? "");
                Description = e.head == "FIELD GUIDE" ? "Recorded on the first kill. Each creature has one rule worth knowing." : e.head == "NOTES" ? "Notes you've read." : "Your contract with the company.";
            }
        }

        public void HandleKeys(Keyboard kb)
        {
            int before = index;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) index = Mathf.Max(0, index - 1);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) index = Mathf.Min(entries.Count - 1, index + 1);
            if (index != before) Ui.Tick();
        }
    }
}
