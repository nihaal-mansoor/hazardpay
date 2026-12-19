using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using UnityEngine;

namespace HazardPay.World
{
    /// <summary>
    /// An item lying in the world (creature loot, dropped gear). Press E to pick it up.
    /// </summary>
    public class WorldItem : Interactable
    {
        public static readonly List<WorldItem> All = new List<WorldItem>();

        public ItemData Item;
        public int Count = 1;
        /// <summary>Total sell value of this stack (includes night bonus).</summary>
        public int Value;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public static WorldItem Spawn(ItemData item, int count, int value, Vector3 position)
        {
            Vector3 size = item.twoHanded ? new Vector3(0.9f, 0.6f, 0.9f) : new Vector3(0.35f, 0.25f, 0.35f);
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Item_" + item.displayName;
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = size;

            WorldPalette palette = WorldPalette.Instance;
            if (palette != null) go.GetComponent<Renderer>().sharedMaterial = palette.Get(item.colour, item.glows);

            var body = go.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.5f, item.weight);
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var worldItem = go.AddComponent<WorldItem>();
            worldItem.Item = item;
            worldItem.Count = count;
            worldItem.Value = value;
            return worldItem;
        }

        public override string GetPrompt(PlayerRefs player)
        {
            string count = Count > 1 ? $" x{Count}" : "";
            string value = Item.IsSellable ? $"  ({Value} cr)" : "";
            string hands = Item.twoHanded ? "  [needs both hands]" : "";
            return $"E: Pick up {Item.displayName}{count}{value}{hands}";
        }

        public override void Interact(PlayerRefs player) => player.Inventory.TryPickup(this);

        public static void DestroyAllOutside(Ship ship)
        {
            foreach (WorldItem item in All.ToArray())
                if (item != null && !ship.Contains(item.transform.position)) Destroy(item.gameObject);
        }

        public static List<WorldItem> SellableInside(Ship ship) =>
            All.Where(w => w != null && w.Item.IsSellable && ship.Contains(w.transform.position)).ToList();
    }
}
