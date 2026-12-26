using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Networking;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// An item lying in the world (dropped loot or gear). Press E to pick it up. Ammo is picked up
    /// automatically when you walk over it.
    /// </summary>
    public class WorldItem : Interactable
    {
        public static new readonly List<WorldItem> All = new List<WorldItem>();

        public ItemData Item;
        public int Count = 1;
        /// <summary>Total sell value of this stack (includes night bonus).</summary>
        public int Value;
        /// <summary>0..0.75: how battered a fragile item looks (set by impacts; derived from the value when it is dropped from a bag).</summary>
        public float Wear;

        private float nextHit;
        private readonly List<(Renderer r, Color baseColour, Color emission)> tints = new List<(Renderer, Color, Color)>();
        private MaterialPropertyBlock block;

        protected override void OnEnable()
        {
            base.OnEnable();
            All.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            All.Remove(this);
        }

        /// <summary>
        /// Drops an item into the world. In co-op only the host creates items (as network objects); on a crewmate's
        /// machine this asks the host to do it, and returns null.
        /// </summary>
        public static WorldItem Spawn(ItemData item, int count, int value, Vector3 position)
        {
            if (Net.IsClientOnly)
            {
                NetGame.Instance?.SpawnItemRpc(Content.IdOf(item), count, value, position);
                return null;
            }

            position = FreeSpot(position);
            WorldPalette palette = WorldPalette.Instance;
            bool networked = Net.IsOnline && palette != null && palette.netItem != null;
            GameObject go = networked ? Instantiate(palette.netItem) : new GameObject();
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            WorldItem worldItem = Build(go, item, count, value, true);
            if (networked) go.GetComponent<NetItem>().ServerSpawn(item, count, value);
            return worldItem;
        }

        /// <summary>
        /// Several drops at the same spot (a full bag, a dead Siphon, loot that didn't fit) would pile into a tower.
        /// Each new item takes the first free place on a small spiral around the spot: clear of other items and walls.
        /// </summary>
        private static Vector3 FreeSpot(Vector3 desired)
        {
            const float spacing = 0.5f;
            for (int i = 0; i < 40; i++)
            {
                float angle = i * 2.39996f;                                    // golden angle: an even spiral
                float radius = i == 0 ? 0f : 0.35f + 0.22f * Mathf.Sqrt(i);
                Vector3 c = desired + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                bool clear = true;
                foreach (WorldItem w in All)
                {
                    if (w == null) continue;
                    Vector3 d = w.transform.position - c;
                    if (Mathf.Abs(d.y) < 1.5f && d.x * d.x + d.z * d.z < spacing * spacing)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear && !Physics.CheckSphere(c, 0.22f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return c;
            }
            return desired;
        }

        private static Mesh cube;

        /// <summary>
        /// Makes <paramref name="go"/> into the item: shape, collider, and a rigidbody that only the host simulates
        /// (a crewmate's copy is moved by the network).
        /// </summary>
        public static WorldItem Build(GameObject go, ItemData item, int count, int value, bool simulate)
        {
            Vector3 size = item.twoHanded ? new Vector3(1f, 0.7f, 1f)
                : item.size >= 4 ? new Vector3(0.8f, 0.45f, 0.8f)
                : item.size >= 2 ? new Vector3(0.55f, 0.35f, 0.55f)
                : new Vector3(0.38f, 0.26f, 0.38f);

            string slug = ItemModels.SlugFor(item);
            if (slug != null) return BuildFromModel(go, item, count, value, simulate, slug);

            if (cube == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = tmp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmp);
            }
            go.name = "Item_" + item.displayName;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = go.AddComponent<MeshRenderer>();
            var collider = go.AddComponent<BoxCollider>();

            WorldPalette palette = WorldPalette.Instance;
            if (palette != null) renderer.sharedMaterial = palette.Get(item.colour, item.glows);
            if (palette != null) Dress(go, item, size, palette);
            return Finish(go, item, count, value, simulate, collider);
        }

        private static WorldItem Finish(GameObject go, ItemData item, int count, int value, bool simulate, BoxCollider collider)
        {
            // Drops and settles: no bouncing or rolling away.
            var body = go.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.5f, item.weight);
            body.linearDamping = 1.5f;
            body.angularDamping = 10f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = simulate ? CollisionDetectionMode.ContinuousSpeculative : CollisionDetectionMode.Discrete;
            body.isKinematic = !simulate;

            // Items never block or shove the player.
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.Player != null)
            {
                var playerCollider = gm.Player.GetComponent<CharacterController>();
                if (playerCollider != null) Physics.IgnoreCollision(collider, playerCollider);
            }

            var worldItem = go.AddComponent<WorldItem>();
            worldItem.Item = item;
            worldItem.Count = count;
            worldItem.Value = value;
            if (item.kind == ItemKind.LitMarker) go.AddComponent<LitMarker>().Init(item);
            if (item == Content.BearTrapSet) go.AddComponent<BearTrap>().Init(worldItem);
            worldItem.link = go.GetComponent<NetItem>();
            // Dropped from a bag already damaged: the value is below the base price, so it looks battered.
            if (item.fragility > 0f && item.sellValue > 0)
                worldItem.SetWear(Mathf.Clamp01(1f - value / (float)(item.sellValue * Mathf.Max(1, count))));
            return worldItem;
        }

        // ---------- Fragile haul (Core/Breakage) ----------

        private void OnCollisionEnter(Collision c)
        {
            if (Item == null || Item.fragility <= 0f || IsRemote) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State != RunState.Landed || ShipCinematic.Playing) return;
            Hit(c.relativeVelocity.magnitude, c.contactCount > 0 ? c.GetContact(0).point : transform.position);
        }

        /// <summary>Host: an impact at this speed. Returns the credits it cost (0 for soft hits or sturdy items).</summary>
        public int Hit(float speed, Vector3 at)
        {
            if (Item == null || Item.fragility <= 0f || IsRemote || Time.time < nextHit) return 0;
            int now = Breakage.Damaged(Item, Count, Value, speed);
            int lost = Value - now;
            if (lost <= 0) return 0;
            nextHit = Time.time + 0.2f;
            Value = now;
            Breakage.Record(lost, at);
            SetWear(Wear + lost / (float)Mathf.Max(1, Item.sellValue * Count));
            Crack(at);
            if (link != null && link.IsSpawned)
            {
                link.Value.Value = Value;
                link.Wear.Value = Mathf.RoundToInt(Wear * 100f);
                link.BreakFxRpc(at);
            }
            return lost;
        }

        /// <summary>The crack sound and a puff of grit (everyone's machine plays this).</summary>
        public void Crack(Vector3 at)
        {
            Sfx.PlayAtLocal(Sfx.Crack, at, 0.9f);
            Particles.Burst(Puff.Dust, at, Vector3.up, 10, new Color(0.75f, 0.7f, 0.6f), 0.7f);
            Particles.Burst(Puff.Sparks, at, Vector3.up, 4, null, 0.5f);
        }

        /// <summary>Darkens the item with wear: a cheap per-renderer tint (no new materials).</summary>
        public void SetWear(float wear)
        {
            Wear = Mathf.Clamp(wear, 0f, 0.75f);
            if (Wear <= 0.001f) return;
            if (tints.Count == 0)
            {
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                {
                    Material m = r.sharedMaterial;
                    if (m == null || !m.HasProperty("_BaseColor")) continue;
                    tints.Add((r, m.GetColor("_BaseColor"), m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black));
                }
            }
            if (block == null) block = new MaterialPropertyBlock();
            float k = 1f - 0.55f * Wear / 0.75f;
            foreach (var t in tints)
            {
                if (t.r == null) continue;
                t.r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", new Color(t.baseColour.r * k, t.baseColour.g * k * 0.95f, t.baseColour.b * k * 0.9f, t.baseColour.a));
                block.SetColor("_EmissionColor", t.emission * (k * k));
                t.r.SetPropertyBlock(block);
            }
        }

        /// <summary>An item shown by its Blender model: no cube mesh, a box collider fitted to the model.</summary>
        private static WorldItem BuildFromModel(GameObject go, ItemData item, int count, int value, bool simulate, string slug)
        {
            go.name = "Item_" + item.displayName;
            go.transform.localScale = Vector3.one;
            bool weapon = item == Content.PistolPickup;
            Transform model = Models.Attach(slug, go.transform, Vector3.zero, weapon ? new Vector3(0f, 0f, 90f) : Vector3.zero);
            Bounds b = Models.LocalBounds(model);
            model.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);   // rests on the item origin, centred
            b = Models.LocalBounds(go.transform);
            Vector3 size = Vector3.Max(b.size, new Vector3(0.2f, 0.14f, 0.2f));
            var collider = go.AddComponent<BoxCollider>();
            collider.size = size;
            collider.center = new Vector3(b.center.x, size.y * 0.5f, b.center.z);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return Finish(go, item, count, value, simulate, collider);
        }

        // ---------- Co-op ----------

        private NetItem link;
        private bool requested;

        /// <summary>Host: already handed to someone (so two pickups can't both get it).</summary>
        public bool Claimed { get; set; }

        /// <summary>A crewmate's copy of an item the host owns.</summary>
        private bool IsRemote => link != null && link.IsSpawned && !link.IsServer;

        /// <summary>Crewmate: ask the host for this item. It disappears here straight away; the host sends it to the bag.</summary>
        private bool RequestPickup()
        {
            if (requested || NetGame.Instance == null) return false;
            requested = true;
            foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            NetGame.Instance.PickupRpc(link.NetworkObjectId);
            return true;
        }

        /// <summary>Crewmate: the host granted an item or a harvest. If it no longer fits, it drops at your feet.</summary>
        public static void Receive(ItemData item, int count, int value, bool harvested)
        {
            PlayerRefs player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null) return;
            if (!Corpse.Give(player, item, count, value, harvested))
                Spawn(item, count, value, player.transform.position + player.transform.forward * 0.8f + Vector3.up * 0.8f);
        }

        /// <summary>
        /// Gives the item its shape (the cube stays as the physics collider, hidden): shells for carapaces,
        /// blobs for glands, canisters for batteries, copper spools for coils, banded bricks for black boxes.
        /// </summary>
        private static void Dress(GameObject go, ItemData item, Vector3 size, WorldPalette palette)
        {
            if (item.kind == ItemKind.Trap)
            {
                go.GetComponent<Renderer>().enabled = false;
                var holder = new GameObject("TrapHolder").transform;
                holder.SetParent(go.transform, false);
                holder.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z); // the item is scaled to its box
                Transform trap = BearTrap.BuildModel(holder);
                if (item == Content.BearTrapSet)
                {
                    // Full size, and the jaws hang straight off the item so BearTrap can find them.
                    trap.SetParent(go.transform, false);
                    trap.localScale = holder.localScale;
                    DestroyImmediate(holder.gameObject);
                }
                else holder.localScale *= 0.75f;
                foreach (Collider c in go.GetComponentsInChildren<Collider>()) if (c.gameObject != go) Object.DestroyImmediate(c);
                return;
            }
            if (item == Content.SmgPickup)
            {
                // Lying on its side.
                go.GetComponent<Renderer>().enabled = false;
                var holder = new GameObject("SmgHolder").transform;
                holder.SetParent(go.transform, false);
                holder.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
                Transform smg = GunModels.BuildSmg(holder);
                smg.localRotation = Quaternion.Euler(0f, 0f, 90f);
                smg.localPosition = new Vector3(0f, 0f, -0.03f);
                return;
            }
            if (item == Content.SniperPickup || item == Content.RiflePickup)
            {
                // The long guns lie on their side at the bottom of the box, slightly smaller so they don't reach far out of it.
                go.GetComponent<Renderer>().enabled = false;
                var holder = new GameObject("LongGunHolder").transform;
                holder.SetParent(go.transform, false);
                holder.localScale = new Vector3(0.8f / size.x, 0.8f / size.y, 0.8f / size.z);
                bool sniper = item == Content.SniperPickup;
                Transform longGun = sniper ? GunModels.BuildSniper(holder) : GunModels.BuildRifle(holder);
                longGun.localRotation = Quaternion.Euler(0f, 0f, 90f);
                longGun.localPosition = new Vector3(0.02f, 0.045f - size.y * 0.625f, sniper ? -0.22f : -0.12f);
                return;
            }
            if (item.kind == ItemKind.Call)
            {
                go.GetComponent<Renderer>().enabled = false;
                var horn = new GameObject("Horn").transform;
                horn.SetParent(go.transform, false);
                horn.localScale = new Vector3(1.8f / size.x, 1.8f / size.y, 1.8f / size.z); // the item is scaled to its box
                ItemModels.BuildCall(horn, Vector3.zero);
                foreach (Collider c in horn.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                return;
            }
            if (item.shape == ItemShape.Box) return;
            Surface surface = item.shape == ItemShape.Dome || item.shape == ItemShape.Blob ? Surface.Organic
                : item.shape == ItemShape.Brick ? Surface.Painted : Surface.Metal;
            Material main = item.glows ? palette.Get(item.colour, true, 1.2f, surface) : palette.Get(item.colour, surface);
            Material dark = palette.Get(item.colour * 0.5f, Surface.Metal);
            go.GetComponent<Renderer>().enabled = false;

            GameObject Part(Mesh mesh, Vector3 pos, Vector3 scale, Vector3 euler, Material m)
            {
                var p = new GameObject("Shape");
                p.transform.SetParent(go.transform, false);
                p.transform.localPosition = pos;
                p.transform.localRotation = Quaternion.Euler(euler);
                p.transform.localScale = scale;
                p.AddComponent<MeshFilter>().sharedMesh = mesh;
                p.AddComponent<MeshRenderer>().sharedMaterial = m;
                return p;
            }

            switch (item.shape)
            {
                case ItemShape.Dome:
                    Part(LowPoly.Dome(8, 2), new Vector3(0f, -0.5f, 0f), new Vector3(1.1f, 2f, 1.2f), Vector3.zero, main);
                    Part(LowPoly.Dome(8, 2), new Vector3(0f, -0.3f, -0.15f), new Vector3(0.8f, 1.5f, 0.8f), Vector3.zero, main);
                    break;
                case ItemShape.Blob:
                    Part(LowPoly.Blob(8, 4, 0.15f, 9), Vector3.zero, new Vector3(1.05f, 1.1f, 1.05f), Vector3.zero, main);
                    break;
                case ItemShape.Cylinder:
                    Part(LowPoly.Prism(10), Vector3.zero, new Vector3(0.9f, 1f, 0.9f), new Vector3(0f, 0f, 90f), main);
                    Part(LowPoly.Prism(10), new Vector3(0.47f, 0f, 0f), new Vector3(0.6f, 0.1f, 0.6f), new Vector3(0f, 0f, 90f), dark); // terminal cap, standing proud
                    break;
                case ItemShape.Coil:
                    Part(LowPoly.Prism(10), Vector3.zero, new Vector3(0.55f, 1f, 0.55f), new Vector3(0f, 0f, 90f), dark);     // spool
                    for (int i = -1; i <= 1; i++)
                        Part(LowPoly.Prism(10), new Vector3(i * 0.28f, 0f, 0f), new Vector3(1f, 0.22f, 1f), new Vector3(0f, 0f, 90f), main); // windings
                    break;
                case ItemShape.Brick:
                    Part(LowPoly.Prism(4), Vector3.zero, new Vector3(1.4f, 1f, 1.4f), new Vector3(0f, 45f, 0f), main);
                    Part(LowPoly.Prism(4), Vector3.zero, new Vector3(1.5f, 0.2f, 1.5f), new Vector3(0f, 45f, 0f), dark); // band, standing proud
                    break;
            }
        }

        /// <summary>What picking this up puts in your hands (a set trap folds back into a trap).</summary>
        public ItemData GivesAs => Item == Content.BearTrapSet ? Content.BearTrap : Item;

        public override InteractionInfo Describe(PlayerRefs player)
        {
            if (Item.kind == ItemKind.LitMarker)
                return new InteractionInfo { Title = Item.displayName, Details = "Marking the way", Action = "", Allowed = false, Reason = "Leave it lit" };
            var info = new InteractionInfo
            {
                Title = Count > 1 ? $"{Item.displayName} x{Count}" : Item.displayName,
                Details = ItemDetails(Item, Count, Value),
                Action = Item.twoHanded ? "E: Carry with both hands" : "E: Pick up",
                Allowed = true
            };

            string reason;
            info.Allowed = Item.twoHanded
                ? player.Inventory.CanCarryInHands(out reason)
                : player.Inventory.CanFit(GivesAs, Count, out reason);
            info.Reason = reason;
            if (Item == Content.BearTrapSet)
            {
                info.Title = GivesAs.displayName;
                info.Details = Value != 0 ? "Sprung" : "Set";
                info.Action = "Hold E: Pick up";
                info.HoldSeconds = 0.8f;
                if (!info.Allowed && PlayerInventory.IsTool(GivesAs) && System.Array.IndexOf(player.Inventory.Hotbar.ToArray(), null) >= 0) { info.Allowed = true; info.Reason = null; }
                return info;
            }
            return info;
        }

        public override string TaskName => "Pick up";

        public override bool Interact(PlayerRefs player) => IsRemote ? RequestPickup() : !Claimed && player.Inventory.TryPickup(this);

        /// <summary>"12 scrip · 1.0 kg · 1 slot"</summary>
        public static string ItemDetails(ItemData item, int count, int value)
        {
            string worth = item.IsSellable ? $"{Names.Scrip(value)} · " : "";
            Vector2Int shape = Player.InventoryEntry.Shape(item);
            string space = item.twoHanded ? "both hands" : $"{shape.x}x{shape.y} blocks";
            return $"{worth}{item.weight * count:0.0} kg · {space}";
        }

        private void Update()
        {
            if (Item == null || Item.kind != ItemKind.Ammo) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || !gm.Player.Health.IsAlive) return;
            if ((gm.Player.transform.position - transform.position).sqrMagnitude > 1.6f * 1.6f) return;
            if (IsRemote)
            {
                if (gm.Player.Inventory.CanFit(Item, Count, out _)) RequestPickup();
                return;
            }
            if (gm.Player.Inventory.TryAddToBag(Item, Count, Value, out _))
            {
                Sfx.Play2D(Sfx.Pickup, 0.6f);
                Destroy(gameObject);
            }
        }

        public static void DestroyAllOutside(Ship ship)
        {
            foreach (WorldItem item in All.ToArray())
                if (item != null && !ship.Contains(item.transform.position)) Destroy(item.gameObject);
        }

        public static List<WorldItem> SellableInside(Ship ship) =>
            All.Where(w => w != null && w.Item.IsSellable && ship.Contains(w.transform.position)).ToList();
    }
}
