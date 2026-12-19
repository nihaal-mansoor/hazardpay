using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HazardPay.Player
{
    /// <summary>One backpack slot: either a weapon or a stack of items.</summary>
    public class InventoryEntry
    {
        public ItemData Item;
        public WeaponData Weapon;
        public int Count = 1;
        /// <summary>Total sell value of the stack.</summary>
        public int Value;
        /// <summary>Rounds in the magazine (weapons only).</summary>
        public int LoadedAmmo;

        public bool IsWeapon => Weapon != null;
        public string Name => IsWeapon ? Weapon.displayName : Item.displayName;
        public float Weight => IsWeapon ? Weapon.weight : Item.weight * Count;
    }

    /// <summary>
    /// Backpack slots (weapons take slots too), plus a separate "both hands" carry for big items.
    /// Carried weight slows the player down.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        private readonly List<InventoryEntry> slots = new List<InventoryEntry>();
        private PlayerRefs refs;

        public IReadOnlyList<InventoryEntry> Slots => slots;
        public int SelectedIndex { get; private set; }
        public InventoryEntry Hands { get; private set; }
        public bool HandsFull => Hands != null;
        public InventoryEntry Selected => slots.Count > 0 ? slots[SelectedIndex] : null;
        public WeaponData EquippedWeapon => !HandsFull && Selected != null ? Selected.Weapon : null;
        public bool CanAddSlot => slots.Count < Content.Balance.maxBackpackSlots;

        public float TotalWeight
        {
            get
            {
                float w = slots.Where(s => s != null).Sum(s => s.Weight);
                return HandsFull ? w + Hands.Weight : w;
            }
        }

        public float SpeedMultiplier => Content.Balance.SpeedMultiplierForWeight(TotalWeight);

        private void Awake()
        {
            refs = GetComponent<PlayerRefs>();
            for (int i = 0; i < Content.Balance.startingBackpackSlots; i++) slots.Add(null);
        }

        public void Initialise() => TryAddWeapon(Content.Knife);

        private void Update()
        {
            refs.Movement.SpeedMultiplier = SpeedMultiplier;
            if (UIState.AnyMenuOpen || !refs.Health.IsAlive) return;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < slots.Count && i < 8; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Select(i);
                if (kb.gKey.wasPressedThisFrame) DropSelected();
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && slots.Count > 0)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) Select((SelectedIndex - 1 + slots.Count) % slots.Count);
                else if (scroll < -0.1f) Select((SelectedIndex + 1) % slots.Count);
            }
        }

        public void Select(int index)
        {
            if (index < 0 || index >= slots.Count || index == SelectedIndex) return;
            if (HandsFull)
            {
                Deny("Your hands are full. Drop what you're carrying first (G).");
                return;
            }
            SelectedIndex = index;
            refs.Weapons.OnSelectionChanged();
        }

        public void AddSlot()
        {
            if (CanAddSlot) slots.Add(null);
        }

        // ---------- Adding ----------

        public void TryPickup(WorldItem worldItem)
        {
            ItemData item = worldItem.Item;

            if (item.twoHanded)
            {
                if (HandsFull)
                {
                    Deny("Your hands are full. Drop what you're carrying first (G).");
                    return;
                }
                Hands = new InventoryEntry { Item = item, Count = 1, Value = worldItem.Value };
                Destroy(worldItem.gameObject);
                Sfx.Play2D(Sfx.Pickup);
                Hud.Toast($"Carrying {item.displayName} in both hands: you can't use weapons. G to drop.", 4f);
                refs.Weapons.OnSelectionChanged();
                return;
            }

            float unitValue = worldItem.Count > 0 ? worldItem.Value / (float)worldItem.Count : 0f;
            int remaining = AddToSlots(item, worldItem.Count, unitValue);

            if (remaining == worldItem.Count)
            {
                Deny($"Backpack full ({slots.Count} slots). Sell, drop (G) or buy more slots.");
                return;
            }

            Sfx.Play2D(Sfx.Pickup);
            if (remaining > 0)
            {
                worldItem.Count = remaining;
                worldItem.Value = Mathf.RoundToInt(unitValue * remaining);
                Hud.Toast("Backpack full: part of the stack was left behind.", 3f);
            }
            else
            {
                Destroy(worldItem.gameObject);
            }
            refs.Weapons.OnSelectionChanged();
        }

        /// <summary>Adds items to the backpack only if all of them fit.</summary>
        public bool TryAddItem(ItemData item, int count, int totalValue)
        {
            if (FreeCapacity(item) < count) return false;
            AddToSlots(item, count, count > 0 ? totalValue / (float)count : 0f);
            refs.Weapons.OnSelectionChanged();
            return true;
        }

        public bool TryAddWeapon(WeaponData weapon)
        {
            int index = slots.IndexOf(null);
            if (index < 0) return false;
            slots[index] = new InventoryEntry { Weapon = weapon, LoadedAmmo = weapon.magazineSize };
            if (refs != null && refs.Weapons != null) refs.Weapons.OnSelectionChanged();
            return true;
        }

        private int AddToSlots(ItemData item, int count, float unitValue)
        {
            int remaining = count;
            foreach (InventoryEntry s in slots)
            {
                if (remaining == 0) break;
                if (s == null || s.Item != item || s.Count >= item.maxStack) continue;
                int take = Mathf.Min(item.maxStack - s.Count, remaining);
                s.Count += take;
                s.Value += Mathf.RoundToInt(unitValue * take);
                remaining -= take;
            }
            for (int i = 0; i < slots.Count && remaining > 0; i++)
            {
                if (slots[i] != null) continue;
                int take = Mathf.Min(item.maxStack, remaining);
                slots[i] = new InventoryEntry { Item = item, Count = take, Value = Mathf.RoundToInt(unitValue * take) };
                remaining -= take;
            }
            return remaining;
        }

        private int FreeCapacity(ItemData item) =>
            slots.Sum(s => s == null ? item.maxStack : s.Item == item ? item.maxStack - s.Count : 0);

        // ---------- Querying and removing ----------

        public bool HasWeapon(WeaponData weapon) => slots.Any(s => s != null && s.Weapon == weapon);

        public int CountItem(ItemData item) => slots.Where(s => s != null && s.Item == item).Sum(s => s.Count);

        public bool RemoveItem(ItemData item, int count)
        {
            if (CountItem(item) < count) return false;
            for (int i = slots.Count - 1; i >= 0 && count > 0; i--)
            {
                InventoryEntry s = slots[i];
                if (s == null || s.Item != item) continue;
                int take = Mathf.Min(count, s.Count);
                int unit = s.Count > 0 ? s.Value / s.Count : 0;
                s.Count -= take;
                s.Value -= unit * take;
                count -= take;
                if (s.Count <= 0) slots[i] = null;
            }
            refs.Weapons.OnSelectionChanged();
            return true;
        }

        public int TakeAmmo(ItemData ammo, int wanted)
        {
            int take = Mathf.Min(CountItem(ammo), wanted);
            if (take > 0) RemoveItem(ammo, take);
            return take;
        }

        public void RemoveOneFromSelected()
        {
            InventoryEntry s = Selected;
            if (s == null || s.IsWeapon) return;
            int unit = s.Count > 0 ? s.Value / s.Count : 0;
            s.Count--;
            s.Value -= unit;
            if (s.Count <= 0) slots[SelectedIndex] = null;
            refs.Weapons.OnSelectionChanged();
        }

        public void DropSelected()
        {
            Transform cam = refs.Camera.transform;
            Vector3 position = cam.position + cam.forward * 1.1f;

            if (HandsFull)
            {
                WorldItem.Spawn(Hands.Item, Hands.Count, Hands.Value, position);
                Hands = null;
                refs.Weapons.OnSelectionChanged();
                return;
            }

            InventoryEntry s = Selected;
            if (s == null) return;
            if (s.IsWeapon)
            {
                Deny("Weapons can't be dropped in this prototype.");
                return;
            }
            WorldItem.Spawn(s.Item, s.Count, s.Value, position);
            slots[SelectedIndex] = null;
            refs.Weapons.OnSelectionChanged();
        }

        // ---------- Selling and losing ----------

        public int SellableValue =>
            slots.Where(s => s != null && !s.IsWeapon && s.Item.IsSellable).Sum(s => s.Value) +
            (HandsFull && Hands.Item.IsSellable ? Hands.Value : 0);

        public IEnumerable<InventoryEntry> SellableEntries
        {
            get
            {
                foreach (InventoryEntry s in slots)
                    if (s != null && !s.IsWeapon && s.Item.IsSellable) yield return s;
                if (HandsFull && Hands.Item.IsSellable) yield return Hands;
            }
        }

        /// <summary>Removes all sellable loot from the player and returns its value.</summary>
        public int SellCarried()
        {
            int total = SellableValue;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] != null && !slots[i].IsWeapon && slots[i].Item.IsSellable) slots[i] = null;
            if (HandsFull && Hands.Item.IsSellable) Hands = null;
            refs.Weapons.OnSelectionChanged();
            return total;
        }

        /// <summary>Death or being left behind: lose everything except weapons.</summary>
        public void LoseCarriedItems()
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] != null && !slots[i].IsWeapon) slots[i] = null;
            Hands = null;
            refs.Weapons.OnSelectionChanged();
        }

        private static void Deny(string message)
        {
            Sfx.Play2D(Sfx.Deny);
            Hud.Toast(message, 3f);
        }
    }
}
