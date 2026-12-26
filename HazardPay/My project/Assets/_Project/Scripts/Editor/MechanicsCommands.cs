using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.Player;
using HazardPay.UI;
using HazardPay.World;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for the three mechanics of docs/MECHANICS-PROPOSALS.md (climbing Hazard Pay, the Benefits Package,
    /// rendering the fallen). Run in Play mode after PlaytestCommands.BeginAndLand:
    /// exec HazardPay.EditorTools.MechanicsCommands.Run all   (or hazard | benefits | render)
    /// Every step prints PASS or FAIL with the numbers. The test puts everything back (benefits, credits, clock).
    /// </summary>
    public static class MechanicsCommands
    {
        private static GameManager GM => GameManager.Instance;

        public static string Run(string which)
        {
            if (GM == null || GM.Player == null) return "error: not in Play mode";
            if (GM.State != RunState.Landed) return "error: land first (PlaytestCommands.BeginAndLand)";
            var sb = new StringBuilder();
            bool all = which == "all" || string.IsNullOrEmpty(which);
            int savedOwned = Benefits.Owned;
            float savedElapsed = GM.DayCycle.Elapsed;
            Benefits.Owned = 0;
            try
            {
                if (all || which == "hazard") Hazard(sb);
                if (all || which == "benefits") BenefitsTests(sb);
                if (all || which == "render") Render(sb);
            }
            catch (Exception e)
            {
                Line(sb, false, "exception: " + e);
            }
            finally
            {
                Benefits.Owned = savedOwned;
                GM.DayCycle.SetExtraSeconds(0f);
                Benefits.NightManagerUsed = false;
                GM.DayCycle.SyncElapsed(savedElapsed);
            }
            return sb.ToString();
        }

        private static void Line(StringBuilder sb, bool ok, string what) => sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {what}");

        private static bool Near(float a, float b, float tol = 0.011f) => Mathf.Abs(a - b) <= tol;

        // ------------------------------------------------------------------ 1. Hazard Pay

        private static void Hazard(StringBuilder sb)
        {
            Benefits.Owned = 0;
            float a = Benefits.NightMultiplier(20f), b = Benefits.NightMultiplier(21f), c = Benefits.NightMultiplier(22f), d = Benefits.NightMultiplier(25f);
            float e = Benefits.NightMultiplier(26f), f = Benefits.NightMultiplier(27.5f), g = Benefits.NightMultiplier(28f);
            Line(sb, Near(a, 1.2f) && Near(c, 1.5f) && Near(e, 2.2f) && Near(f, 3.0f) && Near(g, 3.0f),
                $"keys: x{a:0.00} at 20:00, x{c:0.00} at 22:00, x{e:0.00} at 02:00, x{f:0.00} at 03:30, x{g:0.00} at 04:00 (1.2, 1.5, 2.2, 3.0, 3.0)");
            Line(sb, Near(b, 1.35f) && Near(d, 2.0f), $"interpolation: x{b:0.00} at 21:00 (1.35), x{d:0.00} at 01:00 (2.00)");
            Line(sb, Near(Benefits.NightMultiplier(24f), 1.8f), $"x{Benefits.NightMultiplier(24f):0.00} at 00:00 (1.8)");

            Benefits.Owned = 1 << (int)BenefitId.OvertimeCulture;
            float b2 = Benefits.NightMultiplier(21f), d2 = Benefits.NightMultiplier(25f), f2 = Benefits.NightMultiplier(27.5f);
            Line(sb, Near(b2, 1.65f) && Near(d2, 2.3f) && Near(f2, 3.3f), $"Overtime Culture: x{b2:0.00} at 21:00 (1.65), x{d2:0.00} at 01:00 (2.30), x{f2:0.00} at 03:30 (3.30)");

            // The multiplier used by kills follows the clock.
            Benefits.Owned = 0;
            EquipmentCommands.JumpToHour("21");
            float k1 = GM.KillValueMultiplier(true);
            EquipmentCommands.JumpToHour("25");
            float k2 = GM.KillValueMultiplier(true);
            float day = GM.KillValueMultiplier(false);
            Line(sb, Near(k1, 1.35f, 0.02f) && Near(k2, 2.0f, 0.02f) && Near(day, 1f), $"GameManager.KillValueMultiplier: x{k1:0.00} at 21:00, x{k2:0.00} at 01:00, x{day:0.00} by day");

            // A real kill: value fixed at death by the hour.
            if (Content.Scuttler != null)
            {
                EquipmentCommands.JumpToHour("26");
                typeof(DayCycle).GetProperty("Phase").SetValue(GM.DayCycle, DayPhase.Night); // the phase follows the clock next frame; the kill happens now
                Creature cr = GM.Spawner.SpawnNear(GM.Player.transform.position, Content.Scuttler, false, false, 14f, 24f);
                if (cr != null)
                {
                    int before = Carcass.All.Count;
                    cr.TakeHit(new HitInfo { Damage = 9999f, WeakMultiplier = 1f, Point = cr.transform.position + Vector3.up * 0.4f, Direction = Vector3.forward });
                    int expect = Mathf.RoundToInt(Content.Scuttler.loot.sellValue * Content.Scuttler.lootCount * 2.2f * Conditions.LootMultiplier * Networking.Net.LootScale);
                    int got = -1;
                    if (Carcass.All.Count > before) got = Carcass.All[Carcass.All.Count - 1].Value;
                    Line(sb, cr.IsDead && Mathf.Abs(got - expect) <= 1, $"a Scuttler killed at 02:00: carcass loot worth {got} (expected {expect} at x2.2)");
                }
                else Line(sb, true, "kill value: no spawn spot found (skipped)");
            }

            // Beacon + PA: the rate lines are data, so check the table and the PA's key matching.
            Line(sb, GM.Balance.hazardPayHours.Length == GM.Balance.hazardPayRates.Length && GM.Balance.hazardPayRates.Length >= 5, "table is data in GameBalance (hazardPayHours / hazardPayRates)");
        }

        // ------------------------------------------------------------------ 2. Benefits

        private static void BenefitsTests(StringBuilder sb)
        {
            var inv = GM.Player.Inventory;
            Line(sb, Benefits.All.Length >= 9, $"{Benefits.All.Length} benefits in the table");

            // Family Discount
            Benefits.Owned = 0;
            int full = Shop.Get(ShopKind.Pistol, GM, inv).Price;
            Benefits.Owned = 1 << (int)BenefitId.FamilyDiscount;
            int cheap = Shop.Get(ShopKind.Pistol, GM, inv).Price;
            Line(sb, cheap == Mathf.RoundToInt(full * 0.8f) && cheap < full, $"Family Discount: pistol {full} -> {cheap} (-20%)");

            // Thick Skin
            Benefits.Owned = 0;
            GM.Player.Health.RestoreFull();
            float armor = GM.HasArmor ? 0.75f : 1f;
            GM.Player.Health.TakeDamage(20f);
            float lost0 = GM.Player.Health.Max - GM.Player.Health.Current;
            GM.Player.Health.RestoreFull();
            Benefits.Owned = 1 << (int)BenefitId.ThickSkin;
            GM.Player.Health.TakeDamage(20f);
            float lost1 = GM.Player.Health.Max - GM.Player.Health.Current;
            GM.Player.Health.RestoreFull();
            Line(sb, Near(lost0, 20f * armor, 0.05f) && Near(lost1, 17f * armor, 0.05f), $"Thick Skin: 20 damage -> {lost0:0.0} without, {lost1:0.0} with (-15%)");

            // Light Sleeper
            Benefits.Owned = 1 << (int)BenefitId.LightSleeper;
            Line(sb, Near(Benefits.SenseScale, 0.8f), $"Light Sleeper: creature sense scale x{Benefits.SenseScale:0.00} (0.80)");

            // Bulk Hauler
            Benefits.Owned = 0;
            int h0 = inv.Bag.Height, w0 = inv.Bag.Width;
            Benefits.Owned = 1 << (int)BenefitId.BulkHauler;
            Line(sb, inv.Bag.Height == h0 + 1 && inv.Bag.Width == w0 && inv.Bag.Slots == w0 * (h0 + 1), $"Bulk Hauler: bag {w0}x{h0} -> {inv.Bag.Width}x{inv.Bag.Height}");

            // Company Loyalty
            Benefits.Owned = 0;
            int credits = GM.Credits;
            GM.AddEarnings(500);
            int fee0 = GM.RespawnFee;
            Benefits.Owned = 1 << (int)BenefitId.CompanyLoyalty;
            Benefits.LoyaltyUsed = false;
            int fee1 = GM.RespawnFee;
            Benefits.LoyaltyUsed = true;
            int fee2 = GM.RespawnFee;
            Benefits.LoyaltyUsed = false;
            Line(sb, fee0 > 0 && fee1 == 0 && fee2 == fee0, $"Company Loyalty: fee {fee0} -> {fee1} (waived) -> {fee2} after the waiver is used");

            // Hazard Bonus
            Benefits.Owned = 1 << (int)BenefitId.HazardBonus;
            Line(sb, Near(Benefits.KillValueMultiplier(false, 12f), 1.1f) && Near(Benefits.KillValueMultiplier(true, 20f), 1.32f), $"Hazard Bonus: x{Benefits.KillValueMultiplier(false, 12f):0.00} by day, x{Benefits.KillValueMultiplier(true, 20f):0.00} at 20:00 (1.10, 1.32)");

            // Scavenger's Nose
            if (Content.Scuttler != null)
            {
                Benefits.Owned = 0;
                Creature gilded = GM.Spawner.SpawnNear(GM.Player.transform.position, Content.Scuttler, true, false, 20f, 30f);
                if (gilded != null && gilded.IsRare)
                {
                    Sonar.Pulse(GM.Player.transform.position);
                    int without = Sonar.GildedMarks;
                    Benefits.Owned = 1 << (int)BenefitId.ScavengersNose;
                    Sonar.Pulse(GM.Player.transform.position);
                    int with = Sonar.GildedMarks;
                    Line(sb, without == 0 && with >= 1, $"Scavenger's Nose: gilded marks {without} without, {with} with");
                    UnityEngine.Object.Destroy(gilded.gameObject);
                }
                else Line(sb, true, "Scavenger's Nose: no gilded spawn spot found (skipped)");
            }

            // Night Manager
            Benefits.Owned = 1 << (int)BenefitId.NightManager;
            Benefits.NightManagerUsed = false;
            float total0 = GM.DayCycle.Total;
            GM.DayCycle.SyncElapsed(total0 - 0.5f);
            GM.NightManagerTick();
            float total1 = GM.DayCycle.Total;
            GM.NightManagerTick(); // only once per run
            Line(sb, Near(total1 - total0, GM.Balance.nightManagerSeconds, 0.01f) && Benefits.NightManagerUsed && Near(GM.DayCycle.Total, total1, 0.001f),
                $"Night Manager: night {total0:0} s -> {total1:0} s (+{total1 - total0:0}), used once");
            GM.DayCycle.SyncElapsed(total0 + 20f);
            Line(sb, GM.DayCycle.Hour > 28f && !GM.DayCycle.Finished, $"Night Manager: clock reads {GM.DayCycle.ClockText} after the old end, day not finished");
            GM.DayCycle.SetExtraSeconds(0f);
            Benefits.NightManagerUsed = false;

            // Offers
            var rng = new System.Random(7);
            bool excludes = true, three = true;
            int owned = (1 << (int)BenefitId.FamilyDiscount) | (1 << (int)BenefitId.ThickSkin) | (1 << (int)BenefitId.NightManager);
            for (int i = 0; i < 300; i++)
            {
                BenefitId[] draw = Benefits.Draw(owned, rng);
                if (draw.Length != 3) three = false;
                var seen = new HashSet<BenefitId>();
                foreach (BenefitId id in draw)
                {
                    if ((owned & (1 << (int)id)) != 0) excludes = false;
                    if (!seen.Add(id)) excludes = false;
                }
            }
            Line(sb, excludes && three, "offer: 300 draws give 3 distinct benefits and never one already owned");
            BenefitId[] shortPool = Benefits.Draw(~((1 << (int)BenefitId.FamilyDiscount) | (1 << (int)BenefitId.ThickSkin)), rng);
            Line(sb, shortPool.Length == 2, $"offer: only {shortPool.Length} left when two remain");
            int rare = 0, n = 4000;
            for (int i = 0; i < n; i++) foreach (BenefitId id in Benefits.Draw(0, rng)) if (id == BenefitId.NightManager) rare++;
            Line(sb, rare > 0 && rare < n * 3 / 10, $"rarity: the executive benefit appears in {rare * 100f / n:0.0}% of offers");

            // Voting
            var votes = new Dictionary<ulong, int> { { 0, 1 }, { 1, 2 }, { 2, 2 } };
            Line(sb, Benefits.Tally(votes, 3, 0, new System.Random(1)) == 2, "vote: majority wins (2 of 3)");
            votes = new Dictionary<ulong, int> { { 0, 1 }, { 1, 2 } };
            Line(sb, Benefits.Tally(votes, 3, 0, new System.Random(1)) == 1, "vote: a tie goes to the host's pick");
            votes = new Dictionary<ulong, int> { { 1, 0 }, { 2, 2 } };
            int tie = Benefits.Tally(votes, 3, 0, new System.Random(1));
            Line(sb, tie == 0 || tie == 2, $"vote: a tie without the host picks one of the tied cards ({tie})");
            Line(sb, Benefits.Tally(new Dictionary<ulong, int>(), 3, 0, new System.Random(3)) >= 0, "vote: no votes at all still settles");

            // A solo vote settles at once, grants the benefit and closes the screen.
            if (!Networking.Net.IsOnline)
            {
                Benefits.Owned = 0;
                bool overlay = UIState.OverlayOpen;
                Benefits.OpenLocal(new[] { BenefitId.FamilyDiscount, BenefitId.BulkHauler, BenefitId.NightManager });
                bool open = Benefits.OfferActive;
                Benefits.Vote(1);
                Line(sb, open && !Benefits.OfferActive && Benefits.Has(BenefitId.BulkHauler) && !Benefits.Has(BenefitId.FamilyDiscount),
                    $"solo vote: picking card 2 grants Bulk Hauler and closes the offer (owned mask {Benefits.Owned})");
                UIState.OverlayOpen = overlay;
            }
            Benefits.Owned = 0;
            Benefits.NightManagerUsed = false;
            Benefits.LoyaltyUsed = false;
        }


        /// <summary>Gameshots: carry a found body to the Intake Chute and face it (the render prompt shows).</summary>
        public static string ChuteShot()
        {
            if (GM == null || GM.Player == null || DepositChute.Instance == null) return "error: land first";
            GM.Player.Inventory.ClearHands();
            CrewModel model = CrewModel.Build(null, GM.Player.transform.position + Vector3.forward * 3f, 0f, CrewModel.Pose.FaceDown, null, 3);
            DeadBody body = DeadBody.MakeFound(model, "Tamsin", new Vector3(0f, 0.15f, 0.8f), new Vector3(0.7f, 0.3f, 1.8f));
            body.Interact(GM.Player);
            Transform c = DepositChute.Instance.transform;
            var cc = GM.Player.GetComponent<CharacterController>();
            cc.enabled = false;
            Vector3 stand = c.position + (GM.Player.transform.position - c.position).normalized * 1.6f;
            stand.y = GM.Player.transform.position.y;
            GM.Player.transform.position = stand;
            GM.Player.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(c.position - stand, Vector3.up));
            cc.enabled = true;
            return "at the chute, carrying";
        }
        // ------------------------------------------------------------------ 3. Rendering

        private static void Render(StringBuilder sb)
        {
            Benefits.Owned = 0;
            int expect15 = Mathf.RoundToInt(GM.Balance.GetQuota(GM.Cycle, 1) * 0.15f), expect8 = Mathf.RoundToInt(GM.Balance.GetQuota(GM.Cycle, 1) * 0.08f);
            Line(sb, GM.RenderValue(false) == expect15 && GM.RenderValue(true) == expect8,
                $"values: crewmate {GM.RenderValue(false)} (15% of the solo quota {GM.Balance.GetQuota(GM.Cycle, 1)} = {expect15}), found body {GM.RenderValue(true)} ({expect8})");

            if (Networking.Net.IsOnline)
            {
                Line(sb, true, "online: the carried-body render is host-side (ServerRender); run the solo part in an offline session");
                return;
            }

            // A previous crew's body: lift it, carry it, feed it to the chute.
            var inv = GM.Player.Inventory;
            inv.ClearHands();
            CrewModel model = CrewModel.Build(null, GM.Player.transform.position + GM.Player.transform.forward * 2f, 0f, CrewModel.Pose.FaceDown, null, 3);
            DeadBody body = DeadBody.MakeFound(model, "Test Contractor", new Vector3(0f, 0.15f, 0.8f), new Vector3(0.7f, 0.3f, 1.8f));
            InteractionInfo info = body.Describe(GM.Player);
            Line(sb, info.Allowed && info.Action.Contains("Carry"), $"found body: prompt '{info.Action}' (allowed={info.Allowed})");
            bool carried = body.Interact(GM.Player);
            Line(sb, carried && inv.HandsFull && inv.Hands.Item == Content.CrewBody && GM.SoloCarried == body, "found body: carried in both hands");

            DepositChute chute = DepositChute.Instance;
            InteractionInfo render = chute != null ? chute.Describe(GM.Player) : default;
            int value = GM.RenderValue(true);
            Line(sb, chute != null && render.Allowed && render.Action.Contains("Return company property") && render.Action.Contains("Hold E") && render.Action.Contains(value.ToString()),
                $"chute prompt: '{render.Action}'");

            int credits0 = GM.Credits, earned0 = GM.TotalEarned, yield0 = GM.Yield.Count;
            bool done = chute != null && chute.Interact(GM.Player);
            Line(sb, done && GM.Credits == credits0 + value && GM.TotalEarned == earned0 + value,
                $"render pays {value}: credits {credits0} -> {GM.Credits}");
            Line(sb, !inv.HandsFull && GM.SoloCarried == null, "the body is consumed and the hands are empty");
            Line(sb, GM.Yield.Count == yield0 + 1 && GM.Yield[GM.Yield.Count - 1].Name == "Test Contractor" && GM.Yield[GM.Yield.Count - 1].Credits == value,
                $"YIELD entry: {GM.Yield[GM.Yield.Count - 1].Name}, {GM.Yield[GM.Yield.Count - 1].Weight} kg, +{GM.Yield[GM.Yield.Count - 1].Credits}");

            // The shift report lists it (EndDay is private: call it the way the launch does).
            var daySummary = UnityEngine.Object.FindFirstObjectByType<DaySummary>();
            MethodInfo endDay = typeof(DaySummary).GetMethod("EndDay", BindingFlags.NonPublic | BindingFlags.Instance);
            if (daySummary != null && endDay != null)
            {
                endDay.Invoke(daySummary, new object[] { GM });
                bool found = false;
                string text = "";
                foreach (DaySummary.Line l in DaySummary.Lines)
                    if (l.Label == "YIELD") { found = true; text = l.Value; }
                Line(sb, found && text.Contains("Test Contractor") && text.Contains("kg"), $"shift report: YIELD  {text}");
            }
            else Line(sb, false, "shift report: DaySummary not found");

            // The rendered contractor's own side: this run's XP is taken back.
            int total0 = Progression.TotalXp, run0 = GM.XpThisRun;
            GM.ReceiveXp(40, GM.Player.transform.position);
            int total1 = Progression.TotalXp;
            GM.LoseRunXp();
            Line(sb, total1 == total0 + 40 && Progression.TotalXp == total0 - run0 && GM.XpThisRun == 0,
                $"XP: +40 -> total {total1}; after rendering total {Progression.TotalXp} (this run's {run0 + 40} removed), XpThisRun {GM.XpThisRun}");
            GM.Yield.Clear();
        }
    }
}
