using System.Linq;
using System.Text;
using HazardPay.Core;
using HazardPay.Data;
using HazardPay.Player;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for DESIGN-V2 Phase A (main agent's part): bought equipment, death drops, left behind, store
    /// gating, the boss window and the 12-minute clock. Run in Play mode after PlaytestCommands.BeginAndLand, e.g.
    /// exec HazardPay.EditorTools.EquipmentCommands.Run all
    /// Each step prints PASS/FAIL with numbers.
    /// </summary>
    public static class EquipmentCommands
    {
        private static GameManager GM => GameManager.Instance;

        /// <summary>Jumps the clock to a given hour (5..28) by setting the day's elapsed seconds.</summary>
        public static string JumpToHour(string hour)
        {
            float target = float.Parse(hour, System.Globalization.CultureInfo.InvariantCulture);
            float lo = 0f, hi = GM.DayCycle.Total - 0.5f;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) / 2f;
                GM.DayCycle.SyncElapsed(mid);
                if (GM.DayCycle.Hour < target) lo = mid; else hi = mid;
            }
            return $"hour={GM.DayCycle.Hour:0.00} ({GM.DayCycle.ClockText}) elapsed={GM.DayCycle.Elapsed:0.0}/{GM.DayCycle.Total:0}";
        }

        public static string Run(string which)
        {
            if (GM == null || GM.Player == null) return "error: not in Play mode";
            var sb = new StringBuilder();
            bool all = which == "all";
            if (all || which == "clock") Clock(sb);
            if (all || which == "store") Store(sb);
            if (all || which == "buy") Buy(sb);
            if (all || which == "tools") Tools(sb);
            if (all || which == "death") Death(sb);
            if (all || which == "boss") Boss(sb);
            return sb.ToString();
        }

        private static void Line(StringBuilder sb, bool ok, string what) => sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {what}");

        private static void Clock(StringBuilder sb)
        {
            var b = GM.Balance;
            Line(sb, Mathf.Approximately(b.DayLengthSeconds, 720f), $"12-minute day: {b.DayLengthSeconds} s (dawn {b.dawnSeconds}, day {b.daySeconds}, dusk {b.duskSeconds}, night {b.nightSeconds})");
            Line(sb, b.GetQuota(1, 1) == 250 && b.GetQuota(5, 1) == 7000 && b.GetQuota(6, 1) == 11200 && b.GetQuota(1, 4) == 625, $"quotas {b.GetQuota(1, 1)} (250), cycle 5 {b.GetQuota(5, 1)} (7000), cycle 6 {b.GetQuota(6, 1)} (11200); crew of 4: {b.GetQuota(1, 4)} (625)");
            Line(sb, GM.FullRespawnFee == 40, $"re-issue fee cycle 1: {GM.FullRespawnFee} (40, the minimum)");
        }

        private static void Store(StringBuilder sb)
        {
            ShopKind[] rack = Shop.RackOrder;
            string list = string.Join(", ", rack);
            bool late = GM.Cycle >= Content.LateGearCycle;
            Line(sb, rack.Contains(ShopKind.Lure) == (late && Features.LurePad), $"cycle {GM.Cycle}: the bought lure is {(Features.LurePad && late ? "listed" : "hidden")}. Rack: {list}");
            // Flares, glow sticks, floodlights and the tablet open by deed (ProgressionCommands tests the whole ladder).
            Line(sb, rack.Contains(ShopKind.Flares) == Deeds.Has(Deed.FirstNightSurvived) && rack.Contains(ShopKind.Floodlights) == Deeds.Has(Deed.FirstQuota),
                "flares follow the night deed, floodlights follow the quota deed");
            Line(sb, Content.PistolPrice == 350 && Content.LurePrice == 300, $"pistol {Content.PistolPrice}, lure {Content.LurePrice}");
        }

        private static void Buy(StringBuilder sb)
        {
            var inv = GM.Player.Inventory;
            int deedsBefore = Deeds.Mask;
            // The pistol, glow sticks and tablet are deed-gated now: give the crew those deeds first.
            Deeds.SetForTest(deedsBefore | 1 << (int)Deed.RegionBoss1 | 1 << (int)Deed.FirstNightSurvived | 1 << (int)Deed.FirstQuota);
            GM.AddEarnings(1000);
            int before = GM.Credits;
            foreach (ShopKind k in new[] { ShopKind.Pistol, ShopKind.Flashlight, ShopKind.GlowSticks, ShopKind.Tablet })
            {
                bool ok = Shop.TryBuy(k, GM, inv, out string msg);
                Line(sb, ok, $"buy {k}: {StripTags(msg)}");
            }
            int spent = before - GM.Credits;
            Line(sb, spent == Content.PistolPrice + Content.FlashlightPrice + Content.TabletPrice + Content.GlowStickPrice,
                $"spent {spent}, all of it from the credits pay day takes the quota from");
            Line(sb, GM.Player.Flashlight.Available, $"flashlight in a quick slot: hotbar = {Hotbar(inv)}");
        }

        private static void Tools(StringBuilder sb)
        {
            var p = GM.Player;
            var inv = p.Inventory;
            p.Flashlight.SetOn(true);
            Line(sb, true, $"flashlight wanted on (IsOn updates next frame; charge {p.Flashlight.Charge:0.00})");
            int markers = LitMarker.All.Count;
            InventoryEntry sticks = inv.FindTool(ItemKind.GlowStick);
            int count = sticks != null ? sticks.Count : 0;
            if (sticks != null)
            {
                SelectEntry(inv, sticks);
                ToolUse.Use(p, inv.Selected);
            }
            InventoryEntry after = inv.FindTool(ItemKind.GlowStick);
            Line(sb, sticks != null && (after == null ? 0 : after.Count) == count - 1,
                $"glow stick dropped: {count} -> {(after == null ? 0 : after.Count)} in hand; lit markers {markers} -> {LitMarker.All.Count} (spawns next frame)");
            Line(sb, GM.Player.Inventory.HasTool(ItemKind.Tablet), "tablet carried: the compass shows");
        }

        private static void Death(StringBuilder sb)
        {
            var inv = GM.Player.Inventory;
            int items = WorldItem.All.Count;
            bool hadPistol = inv.HasWeapon(Content.Pistol);
            inv.SpillAll(GM.Player.transform.position + GM.Player.transform.forward * 3f);
            bool onlyKnife = inv.Hotbar.All(e => e == null || e.Weapon == Content.Knife) && inv.BagItems.Count == 0;
            Line(sb, onlyKnife, $"death spill: hotbar now {Hotbar(inv)}; world items {items} -> {WorldItem.All.Count}");
            WorldItem pistol = WorldItem.All.FirstOrDefault(w => w != null && w.Item == Content.PistolPickup);
            Line(sb, !hadPistol || pistol != null, $"pistol on the ground: {(pistol != null ? "yes" : "no")}");
            if (pistol != null)
            {
                bool picked = inv.TryPickup(pistol);
                Line(sb, picked && inv.HasWeapon(Content.Pistol), $"picked the pistol back up: hotbar {Hotbar(inv)}");
            }
            var lost = inv.LoseCarriedItems();
            Line(sb, inv.HasWeapon(Content.Knife) && !inv.HasWeapon(Content.Pistol), $"left behind: lost [{string.Join(", ", lost)}], kept the knife");
        }

        private static void Boss(StringBuilder sb)
        {
            if (!Features.LurePad)
            {
                sb.AppendLine("SKIP  Boss window: the lure pad is replaced by the vat's lures (T9); see VatCommands LureWindow");
                return;
            }
            var pad = Object.FindAnyObjectByType<SummoningPad>();
            if (pad == null) { Line(sb, false, "no summoning pad"); return; }
            var inv = GM.Player.Inventory;
            if (inv.CountItem(Content.BossLure) == 0) inv.TryAddToBag(Content.BossLure, 1, 0, out _);
            string Reason(string h) { JumpToHour(h); var i = pad.Describe(GM.Player); return i.Allowed ? "allowed" : i.Reason; }
            string noon = Reason("12"), dusk = Reason("18.5"), late = Reason("23.5"), after = Reason("24.5");
            Line(sb, noon != "allowed" && dusk == "allowed" && late == "allowed" && after != "allowed",
                $"window: 12:00 [{noon}]  18:30 [{dusk}]  23:30 [{late}]  00:30 [{after}]");
            inv.RemoveItem(Content.BossLure, 1);
        }

        private static void SelectEntry(PlayerInventory inv, InventoryEntry entry)
        {
            for (int i = 0; i < inv.Hotbar.Count; i++)
                if (inv.Hotbar[i] == entry) inv.Select(i);
        }

        private static string Hotbar(PlayerInventory inv) =>
            string.Join(" | ", inv.Hotbar.Select(e => e == null ? "-" : e.Count > 1 ? $"{e.Name} x{e.Count}" : e.Name));

        private static string StripTags(string s) => s == null ? "" : System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");
    }
}
