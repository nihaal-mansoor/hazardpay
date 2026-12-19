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
    /// <summary>One hotbar slot or one bag stack: either a weapon or a stack of items.</summary>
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
        public int Size => IsWeapon ? 0 : Item.size;
    }

    /// <summary>
    /// Hotbar (weapons and medkits, keys 1-4) + bag (all loot and spare ammo, limited by slots and weight)
    /// + both hands (only for items too big for any bag, like boss trophies).
    /// Load slows you down in stages; overloaded means no sprinting and footsteps creatures can hear.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        // Load stages, as a share of the bag's comfortable weight.
        public const float LightLoad = 0.4f;
        public const float FullLoad = 1f;
        public const float MaxLoad = 1.5f;

        private readonly InventoryEntry[] hotbar = new InventoryEntry[Content.HotbarSlots];
        private readonly List<InventoryEntry> bag = new List<InventoryEntry>();
        private PlayerRefs refs;
        private float nextHeavyStep;
        private float dropKeyDownTime;
        private bool dropHoldTriggered;

        public IReadOnlyList<InventoryEntry> Hotbar => hotbar;
        public IReadOnlyList<InventoryEntry> BagItems => bag;
        public int BagTierIndex { get; private set; }
        public BagTier Bag => Content.Bags[BagTierIndex];
        public int SelectedIndex { get; private set; }
        public InventoryEntry Hands { get; private set; }
        public bool HandsFull => Hands != null;
        public InventoryEntry Selected => hotbar[SelectedIndex];
        public WeaponData EquippedWeapon => !HandsFull && Selected != null ? Selected.Weapon : null;

        public int UsedSlots => bag.Sum(e => e.Size);
        public int FreeSlots => Bag.Slots - UsedSlots;

        public float TotalWeight =>
            hotbar.Where(e => e != null).Sum(e => e.Weight) + bag.Sum(e => e.Weight) + (HandsFull ? Hands.Weight : 0f);

        public float LoadRatio => TotalWeight / Bag.ComfortableWeight;
        public bool Overloaded => LoadRatio > FullLoad;

        public float SpeedMultiplier
        {
            get
            {
                float r = LoadRatio;
                if (r <= LightLoad) return 1f;
                if (r <= FullLoad) return Mathf.Lerp(1f, 0.75f, (r - LightLoad) / (FullLoad - LightLoad));
                return 0.55f;
            }
        }

        public float StaminaDrainMultiplier => LoadRatio <= LightLoad ? 1f : 1f + (Mathf.Min(LoadRatio, MaxLoad) - LightLoad) * 1.5f;

        private void Awake() => refs = GetComponent<PlayerRefs>();

        public void Initialise() => TryAddWeapon(Content.Knife);

        // ---------- Every frame ----------

        private void Update()
        {
            ApplyEncumbrance();
            if (UIState.AnyMenuOpen || !refs.Health.IsAlive) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && !UIState.BagOpen)
            {
                for (int i = 0; i < hotbar.Length; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Select(i);
                HandleDropKey(kb);
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && !UIState.BagOpen)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) Select((SelectedIndex - 1 + hotbar.Length) % hotbar.Length);
                else if (scroll < -0.1f) Select((SelectedIndex + 1) % hotbar.Length);
            }
        }

        private void ApplyEncumbrance()
        {
            PlayerMovement mv = refs.Movement;
            mv.SpeedMultiplier = SpeedMultiplier;
            mv.CanSprint = !Overloaded;
            mv.JumpMultiplier = Overloaded ? 0.55f : 1f;
            mv.StaminaDrainMultiplier = StaminaDrainMultiplier;

            // Overloaded footsteps are loud: creatures nearby hear them.
            if (Overloaded && mv.IsGrounded && mv.HorizontalSpeed > 1f && Time.time >= nextHeavyStep)
            {
                nextHeavyStep = Time.time + 0.45f;
                Sfx.Play2D(Sfx.HeavyStep, 0.5f);
                Noise.Make(transform.position, Noise.HeavyFootstep);
            }
        }

        /// <summary>Tap G: drop the selected hotbar item (or what's in your hands). Hold G: drop all loot from the bag.</summary>
        private void HandleDropKey(Keyboard kb)
        {
            if (kb.gKey.wasPressedThisFrame)
            {
                dropKeyDownTime = Time.time;
                dropHoldTriggered = false;
            }
            if (kb.gKey.isPressed && !dropHoldTriggered && Time.time - dropKeyDownTime >= 0.6f)
            {
                dropHoldTriggered = true;
                DropAllLoot();
            }
            if (kb.gKey.wasReleasedThisFrame && !dropHoldTriggered) DropSelected();
        }

        public void Select(int index)
        {
            if (index < 0 || index >= hotbar.Length || index == SelectedIndex) return;
            if (HandsFull)
            {
                Deny("Your hands are full. Drop it first (G).");
                return;
            }
            SelectedIndex = index;
            Changed();
        }

        // ---------- Capacity ----------

        /// <summary>Checks whether items fit in the bag; gives a reason if not.</summary>
        public bool CanFit(ItemData item, int count, out string reason)
        {
            float newRatio = (TotalWeight + item.weight * count) / Bag.ComfortableWeight;
            if (newRatio > MaxLoad)
            {
                reason = "Too heavy: drop something or get a bigger bag";
                return false;
            }

            int remaining = count;
            foreach (InventoryEntry e in bag)
                if (e.Item == item) remaining -= Mathf.Max(0, item.maxStack - e.Count);
            int stacksNeeded = remaining > 0 ? Mathf.CeilToInt(remaining / (float)item.maxStack) : 0;
            if (stacksNeeded * item.size > FreeSlots)
            {
                reason = $"Bag full ({UsedSlots}/{Bag.Slots} slots, needs {item.size})";
                return false;
            }

            reason = null;
            return true;
        }

        public bool CanCarryInHands(out string reason)
        {
            reason = HandsFull ? "Your hands are already full" : null;
            return !HandsFull;
        }

        // ---------- Adding ----------

        public bool TryAddToBag(ItemData item, int count, int totalValue, out string reason)
        {
            if (!CanFit(item, count, out reason)) return false;

            float unitValue = count > 0 ? totalValue / (float)count : 0f;
            int remaining = count;
            foreach (InventoryEntry e in bag)
            {
                if (remaining == 0) break;
                if (e.Item != item || e.Count >= item.maxStack) continue;
                int take = Mathf.Min(item.maxStack - e.Count, remaining);
                e.Count += take;
                e.Value += Mathf.RoundToInt(unitValue * take);
                remaining -= take;
            }
            while (remaining > 0)
            {
                int take = Mathf.Min(item.maxStack, remaining);
                bag.Add(new InventoryEntry { Item = item, Count = take, Value = Mathf.RoundToInt(unitValue * take) });
                remaining -= take;
            }
            Changed();
            return true;
        }

        public bool TryCarryInHands(ItemData item, int value, out string reason)
        {
            if (!CanCarryInHands(out reason)) return false;
            Hands = new InventoryEntry { Item = item, Count = 1, Value = value };
            Hud.Toast($"Carrying {item.displayName} in both hands: you can't use weapons. G to drop.", 4f);
            Changed();
            return true;
        }

        /// <summary>Pick up something lying in the world.</summary>
        public bool TryPickup(WorldItem worldItem)
        {
            ItemData item = worldItem.Item;
            string reason;
            bool ok = item.twoHanded
                ? TryCarryInHands(item, worldItem.Value, out reason)
                : TryAddToBag(item, worldItem.Count, worldItem.Value, out reason);

            if (!ok)
            {
                Deny(reason);
                return false;
            }
            Sfx.Play2D(Sfx.Pickup);
            Destroy(worldItem.gameObject);
            return true;
        }

        public bool TryAddWeapon(WeaponData weapon)
        {
            for (int i = 0; i < hotbar.Length; i++)
            {
                if (hotbar[i] != null) continue;
                hotbar[i] = new InventoryEntry { Weapon = weapon, LoadedAmmo = weapon.magazineSize };
                Changed();
                return true;
            }
            return false;
        }

        /// <summary>Medkits live on the hotbar so they're one key away.</summary>
        public bool TryAddHotbarItem(ItemData item, int count)
        {
            foreach (InventoryEntry e in hotbar)
            {
                if (e == null || e.Item != item || e.Count + count > item.maxStack) continue;
                e.Count += count;
                Changed();
                return true;
            }
            for (int i = 0; i < hotbar.Length; i++)
            {
                if (hotbar[i] != null) continue;
                hotbar[i] = new InventoryEntry { Item = item, Count = count };
                Changed();
                return true;
            }
            return false;
        }

        public bool UpgradeBag(int tier)
        {
            if (tier <= BagTierIndex || tier >= Content.Bags.Length) return false;
            BagTierIndex = tier;
            Changed();
            return true;
        }

        // ---------- Querying and removing ----------

        public bool HasWeapon(WeaponData weapon) => hotbar.Any(e => e != null && e.Weapon == weapon);

        public int CountItem(ItemData item) =>
            bag.Where(e => e.Item == item).Sum(e => e.Count) + hotbar.Where(e => e != null && e.Item == item).Sum(e => e.Count);

        public bool RemoveItem(ItemData item, int count)
        {
            if (CountItem(item) < count) return false;
            for (int i = bag.Count - 1; i >= 0 && count > 0; i--)
            {
                if (bag[i].Item != item) continue;
                count -= TakeFrom(bag[i], count);
                if (bag[i].Count <= 0) bag.RemoveAt(i);
            }
            for (int i = 0; i < hotbar.Length && count > 0; i++)
            {
                if (hotbar[i] == null || hotbar[i].Item != item) continue;
                count -= TakeFrom(hotbar[i], count);
                if (hotbar[i].Count <= 0) hotbar[i] = null;
            }
            Changed();
            return true;
        }

        /// <summary>A Siphon snatches one unit of your most valuable loot from the bag.</summary>
        public bool StealOne(out ItemData item, out int value)
        {
            item = null;
            value = 0;
            InventoryEntry best = null;
            foreach (InventoryEntry e in bag)
                if (e.Item != null && e.Item.IsSellable && (best == null || e.Value / Mathf.Max(1, e.Count) > best.Value / Mathf.Max(1, best.Count)))
                    best = e;
            if (best == null) return false;
            item = best.Item;
            value = best.Value / Mathf.Max(1, best.Count);
            TakeFrom(best, 1);
            if (best.Count <= 0) bag.Remove(best);
            Changed();
            return true;
        }

        private static int TakeFrom(InventoryEntry e, int wanted)
        {
            int take = Mathf.Min(wanted, e.Count);
            int unit = e.Count > 0 ? e.Value / e.Count : 0;
            e.Count -= take;
            e.Value -= unit * take;
            return take;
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
            TakeFrom(s, 1);
            if (s.Count <= 0) hotbar[SelectedIndex] = null;
            Changed();
        }

        // ---------- Dropping ----------

        private Vector3 DropPoint(int index = 0)
        {
            Transform cam = refs.Camera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            return transform.position + forward * 1.2f + side * ((index % 3) - 1) * 0.5f + Vector3.up * (0.6f + index / 3 * 0.4f);
        }

        public void DropSelected()
        {
            if (HandsFull)
            {
                WorldItem.Spawn(Hands.Item, Hands.Count, Hands.Value, DropPoint());
                Hands = null;
                Changed();
                return;
            }

            InventoryEntry s = Selected;
            if (s == null) return;
            if (s.IsWeapon)
            {
                Deny("Weapons can't be dropped. Hold G to drop all the loot in your bag.");
                return;
            }
            WorldItem.Spawn(s.Item, s.Count, s.Value, DropPoint());
            hotbar[SelectedIndex] = null;
            Changed();
        }

        public void DropBagEntry(InventoryEntry entry)
        {
            if (!bag.Contains(entry)) return;
            WorldItem.Spawn(entry.Item, entry.Count, entry.Value, DropPoint());
            bag.Remove(entry);
            Changed();
        }

        /// <summary>Drops every loot stack from the bag at your feet (ammo and lures stay).</summary>
        public void DropAllLoot()
        {
            List<InventoryEntry> loot = bag.Where(e => e.Item.IsSellable).ToList();
            if (loot.Count == 0 && !HandsFull)
            {
                Hud.Toast("No loot to drop.", 1.5f);
                return;
            }
            for (int i = 0; i < loot.Count; i++)
            {
                WorldItem.Spawn(loot[i].Item, loot[i].Count, loot[i].Value, DropPoint(i));
                bag.Remove(loot[i]);
            }
            if (HandsFull)
            {
                WorldItem.Spawn(Hands.Item, Hands.Count, Hands.Value, DropPoint(loot.Count));
                Hands = null;
            }
            Hud.Toast("Dropped all loot.", 1.5f);
            Changed();
        }

        public void SortBag()
        {
            List<InventoryEntry> sorted = bag.OrderByDescending(e => e.Item.IsSellable)
                .ThenByDescending(e => e.Value).ThenBy(e => e.Item.displayName).ToList();
            bag.Clear();
            bag.AddRange(sorted);
            Changed();
        }

        // ---------- Selling and losing ----------

        public int SellableValue => bag.Where(e => e.Item.IsSellable).Sum(e => e.Value) + (HandsFull && Hands.Item.IsSellable ? Hands.Value : 0);

        public IEnumerable<InventoryEntry> SellableEntries
        {
            get
            {
                foreach (InventoryEntry e in bag)
                    if (e.Item.IsSellable) yield return e;
                if (HandsFull && Hands.Item.IsSellable) yield return Hands;
            }
        }

        /// <summary>Removes all sellable loot and returns its value.</summary>
        public int SellCarried()
        {
            int total = SellableValue;
            bag.RemoveAll(e => e.Item.IsSellable);
            if (HandsFull && Hands.Item.IsSellable) Hands = null;
            Changed();
            return total;
        }

        /// <summary>Death or being left behind: lose everything except weapons.</summary>
        public void LoseCarriedItems()
        {
            bag.Clear();
            Hands = null;
            for (int i = 0; i < hotbar.Length; i++)
                if (hotbar[i] != null && !hotbar[i].IsWeapon) hotbar[i] = null;
            Changed();
        }

        private void Changed()
        {
            if (refs != null && refs.Weapons != null) refs.Weapons.OnSelectionChanged();
        }

        private static void Deny(string message)
        {
            Sfx.Play2D(Sfx.Deny);
            Hud.Toast(message, 3f);
        }
    }
}
