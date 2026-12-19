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
            if (Item.twoHanded) info.Allowed = player.Inventory.CanCarryInHands(out reason);
            else if (Item.kind == ItemKind.Medkit) { info.Allowed = true; reason = null; }
            else info.Allowed = player.Inventory.CanFit(Item, Count, out reason);
            info.Reason = reason;
            return info;
        }

        public override void Interact(PlayerRefs player) => player.Inventory.TryPickup(this);

        /// <summary>"12 cr · 1.0 kg · 1 slot"</summary>
        public static string ItemDetails(ItemData item, int count, int value)
        {
            string worth = item.IsSellable ? $"{value} cr · " : "";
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
