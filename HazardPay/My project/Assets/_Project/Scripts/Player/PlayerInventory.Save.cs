using System.Collections.Generic;
using HazardPay.Core;
using HazardPay.Data;
using UnityEngine;

namespace HazardPay.Player
{
    /// <summary>Saving and loading what a contractor carries (Core/RunSave). Items and weapons are saved by display name.</summary>
    public partial class PlayerInventory
    {
        public static ItemData ItemByName(string name)
        {
            if (string.IsNullOrEmpty(name) || Content.Items == null) return null;
            foreach (ItemData i in Content.Items) if (i != null && i.displayName == name) return i;
            return null;
        }

        public static WeaponData WeaponByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (Content.Crossbow != null && Content.Crossbow.displayName == name) return Content.Crossbow;
            if (Content.Ladder != null) foreach (WeaponData w in Content.Ladder) if (w != null && w.displayName == name) return w;
            return null;
        }

        private static SavedStack Pack(InventoryEntry e)
        {
            if (e == null) return new SavedStack();
            return new SavedStack
            {
                item = e.Item != null ? e.Item.displayName : "",
                weapon = e.Weapon != null ? e.Weapon.displayName : "",
                count = e.Count, value = e.Value, ammo = e.LoadedAmmo, charge = e.Charge,
                gx = e.GridX, gy = e.GridY, rot = e.Rotated
            };
        }

        private static InventoryEntry Unpack(SavedStack s)
        {
            if (s == null) return null;
            WeaponData w = WeaponByName(s.weapon);
            ItemData i = w == null ? ItemByName(s.item) : null;
            if (w == null && i == null) return null;
            return new InventoryEntry
            {
                Weapon = w, Item = i, Count = Mathf.Max(1, s.count), Value = s.value, LoadedAmmo = s.ammo,
                Charge = s.charge, GridX = s.gx, GridY = s.gy, Rotated = s.rot
            };
        }

        /// <summary>Everything this contractor carries (a carried crew body is not part of the save).</summary>
        public SavedInventory Export()
        {
            var s = new SavedInventory { bagTier = BagTierIndex, selected = SelectedIndex };
            if (GameManager.Instance != null) s.worn = (int)GameManager.Instance.Worn;
            s.hotbar = new SavedStack[hotbar.Length];
            for (int i = 0; i < hotbar.Length; i++) s.hotbar[i] = Pack(hotbar[i]);
            s.bag = new SavedStack[bag.Count];
            for (int i = 0; i < bag.Count; i++) s.bag[i] = Pack(bag[i]);
            if (HandsFull && Hands.Item != Content.CrewBody) s.hands = Pack(Hands);
            return s;
        }

        /// <summary>
        /// Replaces everything carried with the saved gear. Unknown items are skipped (a save from a build with other items), and anything
        /// that no longer fits its saved place is packed into the first free spot; whatever still doesn't fit is dropped from the list.
        /// </summary>
        public void Import(SavedInventory s)
        {
            for (int i = 0; i < hotbar.Length; i++) hotbar[i] = null;
            bag.Clear();
            Hands = null;
            BagTierIndex = 0;
            SelectedIndex = 0;
            previousIndex = 0;
            if (GameManager.Instance != null) GameManager.Instance.Worn = s != null ? (WornGear)s.worn : WornGear.None;
            if (s != null)
            {
                BagTierIndex = Mathf.Clamp(s.bagTier, 0, Content.Bags.Length - 1);
                if (s.hotbar != null)
                    for (int i = 0; i < hotbar.Length && i < s.hotbar.Length; i++) hotbar[i] = Unpack(s.hotbar[i]);
                var grid = new bool[Bag.Width, Bag.Height];
                var unplaced = new List<InventoryEntry>();
                if (s.bag != null)
                {
                    foreach (SavedStack st in s.bag)
                    {
                        InventoryEntry e = Unpack(st);
                        if (e == null || e.Item == null) continue;
                        if (e.W > 0 && Fits(grid, e.GridX, e.GridY, e.W, e.H)) { Mark(grid, e.GridX, e.GridY, e.W, e.H, true); bag.Add(e); }
                        else unplaced.Add(e);
                    }
                    foreach (InventoryEntry e in unplaced)
                    {
                        if (!FindSpace(grid, e.Item, out int x, out int y, out bool rot)) continue;
                        Vector2Int shape = InventoryEntry.Shape(e.Item);
                        e.GridX = x; e.GridY = y; e.Rotated = rot;
                        Mark(grid, x, y, rot ? shape.y : shape.x, rot ? shape.x : shape.y, true);
                        bag.Add(e);
                    }
                }
                InventoryEntry hands = Unpack(s.hands);
                if (hands != null && hands.Item != null) Hands = hands;
                SelectedIndex = Mathf.Clamp(s.selected, 0, hotbar.Length - 1);
            }
            if (!HasWeapon(Content.Knife)) TryAddWeapon(Content.Knife); // a player with no saved gear gets the standard-issue knife
            Changed();
        }
    }
}
