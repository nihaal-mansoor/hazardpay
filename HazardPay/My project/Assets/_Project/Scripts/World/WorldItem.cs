using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Data;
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

        public static WorldItem Spawn(ItemData item, int count, int value, Vector3 position)
        {
            Vector3 size = item.twoHanded ? new Vector3(1f, 0.7f, 1f)
                : item.size >= 4 ? new Vector3(0.8f, 0.45f, 0.8f)
                : item.size >= 2 ? new Vector3(0.55f, 0.35f, 0.55f)
                : new Vector3(0.38f, 0.26f, 0.38f);

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Item_" + item.displayName;
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = size;

            WorldPalette palette = WorldPalette.Instance;
            if (palette != null) go.GetComponent<Renderer>().sharedMaterial = palette.Get(item.colour, item.glows);
            if (palette != null) Dress(go, item, size, palette);

            // Drops and settles: no bouncing or rolling away.
            var body = go.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.5f, item.weight);
            body.linearDamping = 1.5f;
            body.angularDamping = 10f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            // Items never block or shove the player.
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.Player != null)
            {
                var playerCollider = gm.Player.GetComponent<CharacterController>();
                if (playerCollider != null) Physics.IgnoreCollision(go.GetComponent<Collider>(), playerCollider);
            }

            var worldItem = go.AddComponent<WorldItem>();
            worldItem.Item = item;
            worldItem.Count = count;
            worldItem.Value = value;
            return worldItem;
        }

        /// <summary>
        /// Gives the item its shape (the cube stays as the physics collider, hidden): shells for carapaces,
        /// blobs for glands, canisters for batteries, copper spools for coils, banded bricks for black boxes.
        /// </summary>
        private static void Dress(GameObject go, ItemData item, Vector3 size, WorldPalette palette)
        {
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
                    Part(LowPoly.Prism(10), new Vector3(0.45f, 0f, 0f), new Vector3(0.6f, 0.1f, 0.6f), new Vector3(0f, 0f, 90f), dark); // terminal cap
                    break;
                case ItemShape.Coil:
                    Part(LowPoly.Prism(10), Vector3.zero, new Vector3(0.55f, 1f, 0.55f), new Vector3(0f, 0f, 90f), dark);     // spool
                    for (int i = -1; i <= 1; i++)
                        Part(LowPoly.Prism(10), new Vector3(i * 0.28f, 0f, 0f), new Vector3(1f, 0.22f, 1f), new Vector3(0f, 0f, 90f), main); // windings
                    break;
                case ItemShape.Brick:
                    Part(LowPoly.Prism(4), Vector3.zero, new Vector3(1.4f, 1f, 1.4f), new Vector3(0f, 45f, 0f), main);
                    Part(LowPoly.Prism(4), Vector3.zero, new Vector3(1.43f, 0.2f, 1.43f), new Vector3(0f, 45f, 0f), dark); // band
                    break;
            }
        }

        public override InteractionInfo Describe(PlayerRefs player)
        {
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
                : player.Inventory.CanFit(Item, Count, out reason);
            info.Reason = reason;
            return info;
        }

        public override string TaskName => "Pick up";

        public override bool Interact(PlayerRefs player) => player.Inventory.TryPickup(this);

        /// <summary>"12 scrip · 1.0 kg · 1 slot"</summary>
        public static string ItemDetails(ItemData item, int count, int value)
        {
            string worth = item.IsSellable ? $"{Names.Scrip(value)} · " : "";
            string space = item.twoHanded ? "both hands" : item.size == 1 ? "1 slot" : $"{item.size} slots";
            return $"{worth}{item.weight * count:0.0} kg · {space}";
        }

        private void Update()
        {
            if (Item == null || Item.kind != ItemKind.Ammo) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Player == null || !gm.Player.Health.IsAlive) return;
            if ((gm.Player.transform.position - transform.position).sqrMagnitude > 1.6f * 1.6f) return;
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
