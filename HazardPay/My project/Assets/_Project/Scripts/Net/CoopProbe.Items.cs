using System.Collections;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.Vehicles;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.Networking
{
    /// <summary>
    /// Probe commands for the store items of docs/ITEMS.md: items, bare, buy kind, equip call|trap|smg|knife, blow, settrap, fire n.
    /// And for putting bodies in their place with E: put Table|Buggy|Chute, liftoff id, lies id.
    /// </summary>
    public static partial class CoopProbe
    {
        private static bool ItemCommand(string[] a, PlayerRefs me, out IEnumerator body)
        {
            body = null;
            switch (a[0])
            {
                case "items": Answer(ItemsLine(me)); return true;
                case "bare":
                    me.Inventory.LoseCarriedItems();
                    GameManager.Instance.Worn = WornGear.None;
                    AnimalCall.ResetCooldown();
                    CrewGear.PushSoon();
                    Answer(ItemsLine(me));
                    return true;
                case "buy": body = Buy(me, (ShopKind)System.Enum.Parse(typeof(ShopKind), a[1])); return true;
                case "equip": body = Equip(me, a[1]); return true;
                case "blow": AnimalCall.Blow(me); Answer($"blown cooldown={F(AnimalCall.CooldownLeft)}"); return true;
                case "settrap": body = SetTrap(me); return true;
                case "fire": body = Fire(me, (int)P(a, 1)); return true;
                case "put": body = Put(me, (CarryPlace)System.Enum.Parse(typeof(CarryPlace), a[1])); return true;
                case "liftoff": body = LiftOff(me, Id(a, 1)); return true;
                case "lies": Answer(LiesLine(Id(a, 1))); return true;
            }
            return false;
        }

        /// <summary>With a body in the arms: stands at the place, waits for the prompt, and presses E.</summary>
        private static IEnumerator Put(PlayerRefs me, CarryPlace where)
        {
            PlayerCarry carry = PlayerCarry.Of(me);
            Vector3 spot, stand;
            if (where == CarryPlace.Table) { spot = CutTable.Instance.BodySpot; stand = spot + CutTable.Instance.transform.forward * 1.1f; }
            else if (where == CarryPlace.Buggy) { spot = Buggy.Instance.Bed.Middle; stand = spot - Buggy.Instance.transform.right * 2.2f; }
            else { Transform c = DepositChute.Instance.transform; spot = c.position + Vector3.up; stand = c.TransformPoint(new Vector3(0f, 0f, 2f)); }
            TeleportExact(me, new Vector3(stand.x, Ground(stand.x, stand.z, spot.y) + 0.1f, stand.z), me.transform.eulerAngles.y);
            Face(me, spot);
            if (carry.Item != null) // the body comes along: left behind, it would hang against the hull
            {
                Vector3 by = me.transform.position + me.transform.forward * 0.9f + Vector3.up * 0.4f - carry.Item.transform.position;
                foreach (Rigidbody rb in carry.Item.GetComponentsInChildren<Rigidbody>()) { rb.position += by; rb.linearVelocity = Vector3.zero; }
                carry.Item.transform.position += by;
                Physics.SyncTransforms();
            }
            yield return new WaitForSeconds(0.3f);
            Face(me, spot);
            float until = Time.time + 2f;
            while (Time.time < until && carry.Place != where) yield return null;
            string offer = $"place={carry.Place} action={OneWord(carry.PlaceAction)}";
            yield return new WaitForSeconds(0.4f);
            yield return PressE();
            yield return new WaitForSeconds(1f);
            Answer($"put {offer} active={PlayerCarry.LocalActive} credits={GameManager.Instance.Credits}");
        }

        private static IEnumerator LiftOff(PlayerRefs me, ulong id)
        {
            var o = Obj(id);
            Carcass c = o != null ? o.GetComponent<Carcass>() : null;
            if (c == null) { Answer($"liftoff error: no body {id}"); yield break; }
            Face(me, c.transform.position);
            yield return new WaitForSeconds(0.3f);
            string prompt = OneWord(me.Interactor.Target != null ? me.Interactor.Info.Details : "nothing");
            yield return PressE();
            float until = Time.time + 4f;
            while (Time.time < until && !(PlayerCarry.LocalActive && c.HasAuthority)) yield return null;
            Answer($"liftoff prompt={prompt} active={PlayerCarry.LocalActive} ontable={c.OnTable}");
        }

        /// <summary>Where this machine sees a body lie: on the table, strapped down, and how far its trunk is above the table top.</summary>
        private static string LiesLine(ulong id)
        {
            var o = Obj(id);
            Carcass c = o != null ? o.GetComponent<Carcass>() : null;
            if (c == null) return $"lies {id} missing";
            Renderer trunk = c.Trunk;
            float gap = trunk != null && CutTable.Instance != null ? trunk.bounds.min.y - CutTable.Instance.BodySpot.y : 99f;
            return $"lies ontable={c.OnTable} stowed={c.Stowed} gap={F(gap)} pos={V(c.transform.position)}";
        }

        private static string ItemsLine(PlayerRefs me)
        {
            GameManager gm = GameManager.Instance;
            PlayerInventory inv = me.Inventory;
            return $"items upgrades={(int)gm.Upgrades} worn={(int)gm.Worn} credits={gm.Credits} " +
                   $"smg={inv.HasWeapon(Content.Smg)} trap={inv.HasTool(ItemKind.Trap)} call={inv.HasTool(ItemKind.Call)} " +
                   $"traps={BearTrap.All.Count} sprung={BearTrap.All.Count(t => t != null && t.Sprung)} " +
                   $"bodies={Carcass.All.Count(c => c != null)} stowed={Carcass.All.Count(c => c != null && c.Stowed)}";
        }

        private static IEnumerator Buy(PlayerRefs me, ShopKind kind)
        {
            bool asked = Shop.TryBuy(kind, GameManager.Instance, me.Inventory, out string message);
            float until = Time.time + 4f;
            while (Shop.Ordering && Time.time < until) yield return null;
            yield return new WaitForSeconds(1f);
            Answer($"bought asked={asked} why={OneWord(message)} {ItemsLine(me)}");
        }

        private static IEnumerator Equip(PlayerRefs me, string what)
        {
            PlayerInventory inv = me.Inventory;
            if (what == "call" && !inv.HasTool(ItemKind.Call)) inv.TryAddHotbarItem(Content.AnimalCall, 1);
            if (what == "trap" && !inv.HasTool(ItemKind.Trap)) inv.TryAddHotbarItem(Content.BearTrap, 1);
            if (what == "smg" && !inv.HasWeapon(Content.Smg)) inv.TryAddWeapon(Content.Smg);
            int slot = -1;
            for (int i = 0; i < inv.Hotbar.Count; i++)
            {
                InventoryEntry e = inv.Hotbar[i];
                if (e == null) continue;
                if (what == "call" && e.Item == Content.AnimalCall || what == "trap" && e.Item == Content.BearTrap
                    || what == "smg" && e.Weapon == Content.Smg || what == "knife" && e.Weapon == Content.Knife) slot = i;
            }
            if (slot >= 0) inv.Select(slot);
            yield return new WaitForSeconds(0.6f);
            Answer($"equipped slot={slot} {ItemsLine(me)}");
        }

        private static IEnumerator SetTrap(PlayerRefs me)
        {
            me.Look.ResetPitch();
            yield return null;
            ToolUse.Use(me, me.Inventory.Selected);
            yield return new WaitForSeconds(2f);
            Answer(ItemsLine(me));
        }

        private static IEnumerator Fire(PlayerRefs me, int times)
        {
            int fired = 0;
            for (int i = 0; i < times; i++)
            {
                InventoryEntry e = me.Inventory.Selected;
                int before = e != null ? e.LoadedAmmo : 0;
                me.Weapons.DebugFire();
                if (e != null && e.LoadedAmmo < before) fired++;
                yield return new WaitForSeconds(0.2f);
            }
            yield return new WaitForSeconds(0.5f);
            Answer($"fired n={fired} {ItemsLine(me)}");
        }
    }
}
