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
        /// <summary>Battery 0..1 (the flashlight). Mirrored into <see cref="Value"/> as a percentage so it survives being dropped.</summary>
        public float Charge = 1f;

        public bool IsWeapon => Weapon != null;
        public string Name => IsWeapon ? Weapon.displayName : Item.displayName;
        public float Weight => IsWeapon ? Weapon.weight : Item.weight * Count;
        public int Size => IsWeapon ? 0 : Item.size;

        // Bag grid placement (top-left block, and whether it's turned 90 degrees).
        public int GridX, GridY;
        public bool Rotated;

        /// <summary>The block shape an item takes in the bag: 1 = 1x1, 2 = 2x1, 4 = 2x2, n = n x 1.</summary>
        public static Vector2Int Shape(ItemData item) => item.size switch
        {
            <= 1 => new Vector2Int(1, 1),
            2 => new Vector2Int(2, 1),
            4 => new Vector2Int(2, 2),
            _ => new Vector2Int(item.size, 1)
        };

        public int W => Rotated ? Shape(Item).y : Shape(Item).x;
        public int H => Rotated ? Shape(Item).x : Shape(Item).y;
    }

    /// <summary>
    /// Hotbar (weapons and medkits, keys 1-4) + bag (all loot and spare ammo, limited by slots and weight)
    /// + both hands (only for items too big for any bag, like boss trophies).
    /// Load slows you down in stages; overloaded means no sprinting and footsteps creatures can hear.
    /// </summary>
    public partial class PlayerInventory : MonoBehaviour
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
        /// <summary>The bag you carry; Bulk Hauler adds a row to any bag.</summary>
        public BagTier Bag
        {
            get
            {
                BagTier b = Content.Bags[BagTierIndex];
                return Benefits.Has(BenefitId.BulkHauler) ? new BagTier(b.Name, b.Width, b.Height + 1, b.ComfortableWeight, b.Price) : b;
            }
        }
        public int SelectedIndex { get; private set; }
        public InventoryEntry Hands { get; private set; }
        public bool HandsFull => Hands != null;
        public InventoryEntry Selected => hotbar[SelectedIndex];
        public WeaponData EquippedWeapon => !HandsFull && Selected != null ? Selected.Weapon : null;

        public int UsedSlots => bag.Sum(e => e.W * e.H); // blocks taken in the grid
        public int FreeSlots => Bag.Slots - UsedSlots;

        public float TotalWeight =>
            hotbar.Where(e => e != null).Sum(e => e.Weight) + bag.Sum(e => e.Weight) + (HandsFull ? Hands.Weight : 0f);

        public float LoadRatio => TotalWeight / Bag.ComfortableWeight;
        public bool Overloaded => LoadRatio > FullLoad;

        public float SpeedMultiplier => SpeedForLoad(LoadRatio);

        /// <summary>Walking speed multiplier for a load ratio (also used for a crewmate's load, from NetPlayer.LoadPct).</summary>
        public static float SpeedForLoad(float r)
        {
            if (r <= LightLoad) return 1f;
            if (r <= FullLoad) return Mathf.Lerp(1f, 0.75f, (r - LightLoad) / (FullLoad - LightLoad));
            return 0.55f;
        }

        public float StaminaDrainMultiplier => LoadRatio <= LightLoad ? 1f : 1f + (Mathf.Min(LoadRatio, MaxLoad) - LightLoad) * 1.5f;

        private void Awake() => refs = GetComponent<PlayerRefs>();

        private void Start()
        {
            if (refs != null && refs.Movement != null)
            {
                refs.Movement.Bumped += CarryBump;
                refs.Movement.Landed += CarryBump;
            }
        }

        private void OnDestroy()
        {
            if (refs != null && refs.Movement != null)
            {
                refs.Movement.Bumped -= CarryBump;
                refs.Movement.Landed -= CarryBump;
            }
        }

        /// <summary>Fragile haul: walking into a wall, a creature, or a hard landing jolts what is in your hands.</summary>
        public void CarryBump(float speed)
        {
            if (!HandsFull || Hands.Item == null || !Hands.Item.IsSellable || Hands.Item.fragility <= 0f) return;
            Hands.Value = Breakage.Carried(Hands.Item, Hands.Count, Hands.Value, speed, transform.position + Vector3.up);
        }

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
                if (Keys.Down(GameKey.LastWeapon)) Select(previousIndex); // X: swap back to what you had before
                HandleDropKey(kb);
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && !UIState.BagOpen && !refs.Weapons.Scoping) // through a scope the wheel is its zoom
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.1f) Select((SelectedIndex - 1 + hotbar.Length) % hotbar.Length);
                else if (scroll < -0.1f) Select((SelectedIndex + 1) % hotbar.Length);
            }
        }

        private void ApplyEncumbrance()
        {
            PlayerMovement mv = refs.Movement;
            mv.SpeedMultiplier = SpeedMultiplier * PlayerCarry.SpeedFactor;
            mv.CanSprint = !Overloaded && PlayerCarry.CanSprint;
            mv.JumpMultiplier = (Overloaded ? 0.55f : 1f) * PlayerCarry.JumpFactor;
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
            if (World.ShipPet.Instance != null && World.ShipPet.Instance.CarriedByMe) return; // G puts the pet down instead (ShipPet)
            if (PlayerCarry.LocalActive) return; // G drops or throws the body instead (PlayerCarry)
            if (Keys.Down(GameKey.Drop))
            {
                dropKeyDownTime = Time.time;
                dropHoldTriggered = false;
            }
            if (Keys.Held(GameKey.Drop) && !dropHoldTriggered && Time.time - dropKeyDownTime >= 0.6f)
            {
                dropHoldTriggered = true;
                DropAllLoot();
            }
            if (Keys.Up(GameKey.Drop) && !dropHoldTriggered) DropSelected();
        }

        public void Select(int index)
        {
            if (index < 0 || index >= hotbar.Length || index == SelectedIndex) return;
            if (HandsFull)
            {
                Deny("Your hands are full. Drop it first (G).");
                return;
            }
            previousIndex = SelectedIndex;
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

            // Every new stack needs room for its shape in the grid (tried both ways round).
            bool[,] grid = Occupancy(null);
            for (int s = 0; s < stacksNeeded; s++)
            {
                if (!FindSpace(grid, item, out int gx, out int gy, out bool rot))
                {
                    Vector2Int shape = InventoryEntry.Shape(item);
                    reason = $"No room in the bag for a {shape.x}x{shape.y} item (Tab to rearrange)";
                    return false;
                }
                Mark(grid, gx, gy, rot ? InventoryEntry.Shape(item).y : InventoryEntry.Shape(item).x,
                    rot ? InventoryEntry.Shape(item).x : InventoryEntry.Shape(item).y, true);
            }

            reason = null;
            return true;
        }

        // ---------- The grid ----------

        /// <summary>Which blocks are taken (optionally not counting one entry, e.g. the one being moved).</summary>
        private bool[,] Occupancy(InventoryEntry except)
        {
            var grid = new bool[Bag.Width, Bag.Height];
            foreach (InventoryEntry e in bag)
                if (e != except) Mark(grid, e.GridX, e.GridY, e.W, e.H, true);
            return grid;
        }

        private static void Mark(bool[,] grid, int x, int y, int w, int h, bool value)
        {
            for (int i = x; i < x + w && i < grid.GetLength(0); i++)
            for (int j = y; j < y + h && j < grid.GetLength(1); j++)
                if (i >= 0 && j >= 0) grid[i, j] = value;
        }

        private static bool Fits(bool[,] grid, int x, int y, int w, int h)
        {
            if (x < 0 || y < 0 || x + w > grid.GetLength(0) || y + h > grid.GetLength(1)) return false;
            for (int i = x; i < x + w; i++)
            for (int j = y; j < y + h; j++)
                if (grid[i, j]) return false;
            return true;
        }

        /// <summary>First free spot for this item's shape, scanning row by row (as is, then turned).</summary>
        private static bool FindSpace(bool[,] grid, ItemData item, out int gx, out int gy, out bool rotated)
        {
            Vector2Int s = InventoryEntry.Shape(item);
            foreach (bool rot in new[] { false, true })
            {
                int w = rot ? s.y : s.x, h = rot ? s.x : s.y;
                if (rot && w == h) continue;
                for (int y = 0; y < grid.GetLength(1); y++)
                for (int x = 0; x < grid.GetLength(0); x++)
                    if (Fits(grid, x, y, w, h))
                    {
                        gx = x;
                        gy = y;
                        rotated = rot;
                        return true;
                    }
            }
            gx = gy = 0;
            rotated = false;
            return false;
        }

        /// <summary>Puts a new stack in the first free spot (the caller has checked it fits).</summary>
        private void Place(InventoryEntry entry)
        {
            if (FindSpace(Occupancy(null), entry.Item, out int x, out int y, out bool rot))
            {
                entry.GridX = x;
                entry.GridY = y;
                entry.Rotated = rot;
            }
            bag.Add(entry);
        }

        /// <summary>Would a new item of this kind fit at (x, y), turned or not?</summary>
        public bool CanPlaceNew(ItemData item, int x, int y, bool rotated)
        {
            Vector2Int s = InventoryEntry.Shape(item);
            return Fits(Occupancy(null), x, y, rotated ? s.y : s.x, rotated ? s.x : s.y);
        }

        /// <summary>
        /// Takes a world item straight into a chosen spot of the grid (dragged in from the bag screen's "new item" tray).
        /// Online as a crewmate, it asks the host as usual (the item lands in the first free spot, which you just made).
        /// </summary>
        public bool TryPickupAt(WorldItem worldItem, int x, int y, bool rotated)
        {
            if (worldItem == null) return false;
            ItemData item = worldItem.Item;
            if (!CanPlaceNew(item, x, y, rotated)) return false;
            if (Networking.Net.IsClientOnly) return worldItem.Interact(refs);
            if ((TotalWeight + item.weight * worldItem.Count) / Bag.ComfortableWeight > MaxLoad)
            {
                Deny("Too heavy: drop something or get a bigger bag");
                return false;
            }
            var entry = new InventoryEntry { Item = item, Count = worldItem.Count, Value = worldItem.Value, GridX = x, GridY = y, Rotated = rotated };
            bag.Add(entry);
            Sfx.Play2D(Sfx.Pickup);
            Hud.Loot(item, worldItem.Count, worldItem.Value, "Picked up");
            Destroy(worldItem.gameObject);
            Changed();
            return true;
        }

        /// <summary>Would this entry fit at (x, y), turned or not? (Ignoring its own current blocks.)</summary>
        public bool CanMove(InventoryEntry entry, int x, int y, bool rotated)
        {
            if (!bag.Contains(entry)) return false;
            Vector2Int s = InventoryEntry.Shape(entry.Item);
            return Fits(Occupancy(entry), x, y, rotated ? s.y : s.x, rotated ? s.x : s.y);
        }

        /// <summary>Moves (and turns) an item in the bag grid, if the blocks there are free.</summary>
        public bool Move(InventoryEntry entry, int x, int y, bool rotated)
        {
            if (!CanMove(entry, x, y, rotated)) return false;
            entry.GridX = x;
            entry.GridY = y;
            entry.Rotated = rotated;
            Changed();
            return true;
        }

        /// <summary>Packs everything tightly: biggest shapes first. False (and nothing moved) if it can't all fit.</summary>
        public bool AutoArrange()
        {
            var order = bag.OrderByDescending(e => InventoryEntry.Shape(e.Item).x * InventoryEntry.Shape(e.Item).y)
                .ThenByDescending(e => e.Item.IsSellable).ThenByDescending(e => e.Value).ToList();
            var grid = new bool[Bag.Width, Bag.Height];
            var placed = new List<(InventoryEntry e, int x, int y, bool r)>();
            foreach (InventoryEntry e in order)
            {
                if (!FindSpace(grid, e.Item, out int x, out int y, out bool rot)) return false;
                Vector2Int s = InventoryEntry.Shape(e.Item);
                Mark(grid, x, y, rot ? s.y : s.x, rot ? s.x : s.y, true);
                placed.Add((e, x, y, rot));
            }
            foreach (var (e, x, y, r) in placed)
            {
                e.GridX = x;
                e.GridY = y;
                e.Rotated = r;
            }
            bag.Clear();
            bag.AddRange(order);
            Changed();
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
                Place(new InventoryEntry { Item = item, Count = take, Value = Mathf.RoundToInt(unitValue * take) });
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

        private int previousIndex;

        /// <summary>True for a moment after something didn't fit (the HUD flashes the bag).</summary>
        public static float BagFullFlashUntil;

        /// <summary>
        /// Packing would make room for this (shapes only, ignoring weight)? Used to repack automatically on pickup
        /// instead of refusing.
        /// </summary>
        private bool FitsAfterRepack(ItemData item)
        {
            var grid = new bool[Bag.Width, Bag.Height];
            var shapes = bag.Select(e => e.Item).Append(item)
                .OrderByDescending(i => InventoryEntry.Shape(i).x * InventoryEntry.Shape(i).y).ToList();
            foreach (ItemData i in shapes)
            {
                if (!FindSpace(grid, i, out int x, out int y, out bool rot)) return false;
                Vector2Int s = InventoryEntry.Shape(i);
                Mark(grid, x, y, rot ? s.y : s.x, rot ? s.x : s.y, true);
            }
            return true;
        }

        /// <summary>Pick up something lying in the world.</summary>
        public bool TryPickup(WorldItem worldItem)
        {
            ItemData item = worldItem.Item;
            string reason;

            // Equipment (docs/DESIGN-V2.md 12.2): weapons go back on the hotbar; tools prefer a quick slot.
            if (item.kind == ItemKind.LitMarker) return false;
            if (item == Content.BearTrapSet) // it folds up again
            {
                item = Content.BearTrap;
                if (!TryAddHotbarItem(item, 1) && !TryAddToBag(item, 1, 0, out reason)) { Deny(reason ?? "Your bag is full"); return false; }
                Sfx.Play2D(Sfx.Pickup);
                Hud.Loot(item, 1, 0, "Picked up");
                Destroy(worldItem.gameObject);
                return true;
            }
            if (item.kind == ItemKind.Weapon && item.weapon != null)
            {
                if (HasWeapon(item.weapon)) { Deny($"You already have a {item.weapon.displayName}"); return false; }
                if (!TryAddWeapon(item.weapon)) { Deny("Your quick slots are full"); return false; }
                Sfx.Play2D(Sfx.Pickup);
                Hud.Loot(item, 1, 0, "Picked up");
                Destroy(worldItem.gameObject);
                return true;
            }
            if (IsTool(item) && TryAddHotbarItem(item, worldItem.Count))
            {
                if (item.kind == ItemKind.Light) SetCharge(item, worldItem.Value);
                Sfx.Play2D(Sfx.Pickup);
                Hud.Loot(item, worldItem.Count, 0, "Picked up");
                Destroy(worldItem.gameObject);
                return true;
            }

            bool ok = item.twoHanded
                ? TryCarryInHands(item, worldItem.Value, out reason)
                : TryAddToBag(item, worldItem.Count, worldItem.Value, out reason);

            // No free spot, but the bag would hold it packed tighter: repack and try again.
            if (!ok && !item.twoHanded && TotalWeight + item.weight * worldItem.Count <= Bag.ComfortableWeight * MaxLoad && FitsAfterRepack(item))
            {
                AutoArrange();
                ok = TryAddToBag(item, worldItem.Count, worldItem.Value, out reason);
                if (ok) Hud.Toast("Bag repacked to make room.", 1.5f);
            }

            if (!ok)
            {
                BagFullFlashUntil = Time.time + 1.5f;
                // Out of room: open the bag with the item waiting beside it, so you can make space and drag it in.
                if (!item.twoHanded && !UIState.BagOpen && reason != null && reason.StartsWith("No room"))
                {
                    BagUI.Offer(worldItem);
                    Sfx.Play2D(Sfx.Deny);
                    return false;
                }
                Deny(reason);
                return false;
            }
            Sfx.Play2D(Sfx.Pickup);
            Hud.Loot(item, worldItem.Count, worldItem.Value, "Picked up");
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
            AutoArrange(); // a bigger grid: repack into it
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

        /// <summary>Uses up one tool from the quick slots (not the bag). False if there is none.</summary>
        public bool TakeFromQuickSlot(ItemKind kind)
        {
            for (int i = 0; i < hotbar.Length; i++)
            {
                if (hotbar[i] == null || hotbar[i].IsWeapon || hotbar[i].Item.kind != kind) continue;
                TakeFrom(hotbar[i], 1);
                if (hotbar[i].Count <= 0) hotbar[i] = null;
                Changed();
                return true;
            }
            return false;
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

        /// <summary>Empties both hands without dropping anything (a carried body that was taken away).</summary>
        public void ClearHands()
        {
            Hands = null;
            Changed();
        }

        public void DropSelected()
        {
            if (HandsFull && Hands.Item == Content.CrewBody)
            {
                Vector3 putDown = transform.position + Vector3.ProjectOnPlane(refs.Camera.transform.forward, Vector3.up).normalized * 0.9f;
                Networking.NetPlayer.DropCarriedBody(putDown);
                GameManager.Instance.SoloDropBody(putDown);
                Hands = null;
                Changed();
                return;
            }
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
            if (HandsFull && Hands.Item == Content.CrewBody) DropSelected(); // put the body down too
            else if (HandsFull)
            {
                WorldItem.Spawn(Hands.Item, Hands.Count, Hands.Value, DropPoint(loot.Count));
                Hands = null;
            }
            Hud.Toast("Dropped all loot.", 1.5f);
            Changed();
        }

        // ---------- Quick slots and the bag (the inventory screen, docs/DESIGN-V2.md 13.5) ----------

        /// <summary>Puts a tool from the bag into quick slot <paramref name="slot"/> (a tool already there swaps into the bag).</summary>
        public bool MoveBagToSlot(InventoryEntry entry, int slot, out string reason)
        {
            reason = null;
            if (!bag.Contains(entry) || slot < 0 || slot >= hotbar.Length) return false;
            if (!IsTool(entry.Item)) { reason = "Only tools work from a quick slot"; return false; }
            InventoryEntry there = hotbar[slot];
            if (there != null && there.IsWeapon) { reason = "Weapons keep their quick slot"; return false; }
            if (there != null)
            {
                // The tool in the slot goes into the bag where this one was (or anywhere it fits).
                bag.Remove(entry);
                bool[,] grid = Occupancy(null);
                Vector2Int s = InventoryEntry.Shape(there.Item);
                if (Fits(grid, entry.GridX, entry.GridY, s.x, s.y)) { there.GridX = entry.GridX; there.GridY = entry.GridY; there.Rotated = false; }
                else if (FindSpace(grid, there.Item, out int gx, out int gy, out bool rot)) { there.GridX = gx; there.GridY = gy; there.Rotated = rot; }
                else { bag.Add(entry); reason = "No room in the bag for what's in that slot"; return false; }
                bag.Add(there);
            }
            else bag.Remove(entry);
            entry.Rotated = false;
            hotbar[slot] = entry;
            Changed();
            return true;
        }

        /// <summary>Takes a tool out of a quick slot into the bag at (x, y).</summary>
        public bool MoveSlotToBag(int slot, int x, int y, bool rotated, out string reason)
        {
            reason = null;
            if (slot < 0 || slot >= hotbar.Length || hotbar[slot] == null) return false;
            InventoryEntry e = hotbar[slot];
            if (e.IsWeapon) { reason = "Weapons keep their quick slot"; return false; }
            Vector2Int s = InventoryEntry.Shape(e.Item);
            if (!Fits(Occupancy(null), x, y, rotated ? s.y : s.x, rotated ? s.x : s.y)) { reason = "No room there"; return false; }
            e.GridX = x;
            e.GridY = y;
            e.Rotated = rotated;
            hotbar[slot] = null;
            bag.Add(e);
            Changed();
            return true;
        }

        /// <summary>Swaps two quick slots (the one in your hands stays selected).</summary>
        public void SwapSlots(int a, int b)
        {
            if (a == b || a < 0 || b < 0 || a >= hotbar.Length || b >= hotbar.Length) return;
            (hotbar[a], hotbar[b]) = (hotbar[b], hotbar[a]);
            if (SelectedIndex == a) SelectedIndex = b;
            else if (SelectedIndex == b) SelectedIndex = a;
            Changed();
        }

        /// <summary>Drops what's in a quick slot on the ground (weapons can't be dropped).</summary>
        public void DropHotbarSlot(int slot)
        {
            if (slot < 0 || slot >= hotbar.Length || hotbar[slot] == null) return;
            InventoryEntry e = hotbar[slot];
            if (e.IsWeapon) { Deny("Weapons can't be dropped."); return; }
            WorldItem.Spawn(e.Item, e.Count, e.Item.kind == ItemKind.Light ? Mathf.RoundToInt(e.Charge * 100f) : e.Value, DropPoint());
            hotbar[slot] = null;
            Changed();
        }

        /// <summary>"Sort": packs the grid tightly (biggest shapes first).</summary>
        public void SortBag() => AutoArrange();

        /// <summary>The item covering this block of the bag grid, if any.</summary>
        public InventoryEntry At(int x, int y) =>
            bag.FirstOrDefault(e => x >= e.GridX && x < e.GridX + e.W && y >= e.GridY && y < e.GridY + e.H);

        /// <summary>
        /// Death: everything tumbles out around the body, weapons and tools included (docs/DESIGN-V2.md 12.4); the crew
        /// (or you, after re-issue) can go back for it until the ship leaves. Only the standard-issue knife stays.
        /// </summary>
        public void SpillAll(Vector3 at)
        {
            int i = 0;
            Vector3 Around() => at + new Vector3(Mathf.Cos(i * 2.4f), 0.6f, Mathf.Sin(i++ * 2.4f)) * 0.8f;
            foreach (InventoryEntry e in bag)
                WorldItem.Spawn(e.Item, e.Count, e.Value, Around());
            if (HandsFull && Hands.Item != Content.CrewBody)
                WorldItem.Spawn(Hands.Item, Hands.Count, Hands.Value, at + Vector3.up * 0.8f);
            for (int s = 0; s < hotbar.Length; s++)
            {
                InventoryEntry e = hotbar[s];
                if (e == null || e.Weapon == Content.Knife) continue;
                if (e.IsWeapon)
                {
                    ItemData pickup = Content.PickupFor(e.Weapon);
                    if (pickup != null) WorldItem.Spawn(pickup, 1, 0, Around());
                }
                else WorldItem.Spawn(e.Item, e.Count, e.Value, Around());
                hotbar[s] = null;
            }
            bag.Clear();
            Hands = null;
            SelectKnifeSlot();
            Changed();
        }

        /// <summary>Tools prefer a quick slot (they only work from there).</summary>
        public static bool IsTool(ItemData item) =>
            item.kind == ItemKind.Light || item.kind == ItemKind.Tablet || item.kind == ItemKind.GlowStick ||
            item.kind == ItemKind.Flare || item.kind == ItemKind.Radio || item.kind == ItemKind.Medkit ||
            item.kind == ItemKind.Call || item.kind == ItemKind.Trap;

        /// <summary>The flashlight's battery comes back from the ground as a percentage in the item's value.</summary>
        private void SetCharge(ItemData item, int percent)
        {
            foreach (InventoryEntry e in hotbar)
                if (e != null && e.Item == item)
                {
                    e.Charge = Mathf.Clamp01(percent / 100f);
                    e.Value = percent;
                }
        }

        /// <summary>The quick-slot entry of the first item of this kind, or null.</summary>
        public InventoryEntry FindTool(ItemKind kind)
        {
            foreach (InventoryEntry e in hotbar)
                if (e != null && !e.IsWeapon && e.Item.kind == kind) return e;
            return null;
        }

        public bool HasTool(ItemKind kind) => FindTool(kind) != null || bag.Any(e => e.Item.kind == kind);

        private void SelectKnifeSlot()
        {
            for (int s = 0; s < hotbar.Length; s++)
                if (hotbar[s] != null && hotbar[s].Weapon == Content.Knife) { SelectedIndex = s; return; }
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

        /// <summary>
        /// Left behind at launch: everything is gone, weapons and tools included; only the standard-issue knife is
        /// re-issued (docs/DESIGN-V2.md 12.4). Returns what was lost, for the shift report.
        /// </summary>
        public List<string> LoseCarriedItems()
        {
            var lost = new List<string>();
            foreach (InventoryEntry e in bag) lost.Add(e.Count > 1 ? $"{e.Name} x{e.Count}" : e.Name);
            if (HandsFull && Hands.Item != Content.CrewBody) lost.Add(Hands.Name);
            for (int i = 0; i < hotbar.Length; i++)
            {
                InventoryEntry e = hotbar[i];
                if (e == null || e.Weapon == Content.Knife) continue;
                lost.Add(e.Count > 1 ? $"{e.Name} x{e.Count}" : e.Name);
                hotbar[i] = null;
            }
            bag.Clear();
            Hands = null;
            if (!HasWeapon(Content.Knife)) TryAddWeapon(Content.Knife);
            SelectKnifeSlot();
            Changed();
            return lost;
        }

        /// <summary>Re-issued after death (everything already spilled at the body): make sure the knife is there.</summary>
        public void EnsureStandardIssue()
        {
            if (!HasWeapon(Content.Knife)) TryAddWeapon(Content.Knife);
            SelectKnifeSlot();
            Changed();
        }

        /// <summary>The fight test: a knife, a loaded crossbow (in your hands) and so many bolts, nothing else.</summary>
        internal void FightLoadout(int bolts)
        {
            System.Array.Clear(hotbar, 0, hotbar.Length);
            bag.Clear();
            Hands = null;
            TryAddWeapon(Content.Knife);
            TryAddWeapon(Content.Crossbow);
            for (int left = bolts; left > 0; left -= Content.Bolts.maxStack)
                TryAddToBag(Content.Bolts, Mathf.Min(left, Content.Bolts.maxStack), 0, out _);
            SelectedIndex = 1;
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
