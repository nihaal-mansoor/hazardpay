using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HazardPay.Core;
using HazardPay.Creatures;
using HazardPay.UI;
using HazardPay.World;
using UnityEditor;
using UnityEngine;

namespace HazardPay.EditorTools
{
    /// <summary>
    /// Bridge tests for deeds and the deed-gated store (M2.3). Play mode, on a freshly landed run:
    ///   exec HazardPay.EditorTools.PlaytestCommands.BeginAndLand
    ///   exec HazardPay.EditorTools.ProgressionCommands.Run all     (Store Deeds Quota Cut PA Mirror Rank Night)
    ///   exec HazardPay.EditorTools.ProgressionCommands.Report
    /// "Night" launches the ship and re-lands it, so it runs last.
    /// </summary>
    public static class ProgressionCommands
    {
        private static GameManager GM => GameManager.Instance;
        private static readonly TestRun run = new TestRun("Progression");

        public static string Run(string which)
        {
            if (GM == null || !EditorApplication.isPlaying) return "error: not in Play mode";
            bool all = which == "all" || string.IsNullOrEmpty(which);
            var tests = new List<(string, Func<IEnumerator>)>();
            void Add(string name, Func<IEnumerator> body)
            {
                if (all || string.Equals(which, name, StringComparison.OrdinalIgnoreCase)) tests.Add((name, body));
            }
            Add("Store", Store);
            Add("Deeds", DeedEvents);
            Add("Quota", Quota);
            Add("Cut", Cut);
            Add("PA", PA);
            Add("Mirror", MirrorTest);
            Add("Rank", Rank);
            Add("Licence", Licence);
            Add("Pay", Pay);
            Add("Records", Records);
            Add("Night", Night);
            return run.Start(tests);
        }

        public static string Report() => run.Report();

        // Which deed opens each item (the ladder from docs/BUILD-PLAN.md T8 item 2; the SMG, sniper and rifle join the store later).
        private static readonly (ShopKind kind, Deed? deed)[] Ladder =
        {
            (ShopKind.Crossbow, Deed.FirstKill), (ShopKind.Bolts, Deed.FirstKill),
            (ShopKind.Flares, Deed.FirstNightSurvived), (ShopKind.GlowSticks, Deed.FirstNightSurvived),
            (ShopKind.Floodlights, Deed.FirstQuota), (ShopKind.Tablet, Deed.FirstQuota),
            (ShopKind.Bag, Deed.FirstQuota),
            (ShopKind.Pistol, Deed.RegionBoss1), (ShopKind.Rounds, Deed.RegionBoss1),
            (ShopKind.HandSled, null), (ShopKind.Flashlight, null), (ShopKind.Medkit, null), (ShopKind.Walkie, null), (ShopKind.Armor, null)
        };

        private static IEnumerator Store()
        {
            Deeds.Reset();
            var problems = new List<string>();
            foreach (var (kind, deed) in Ladder)
            {
                bool open = Shop.IsOpen(kind, GM), listed = Shop.RackOrder.Contains(kind);
                bool shouldOpen = deed == null;
                if (open != shouldOpen || listed != shouldOpen) problems.Add($"{kind} open={open} listed={listed} at the start");
            }
            bool cantBuy = !Shop.CanBuy(ShopKind.Pistol, GM, GM.Player.Inventory, out string why) && why == "Not available yet";
            if (!cantBuy) problems.Add("a hidden item could be bought");

            // Each deed opens exactly its own items and nothing else.
            foreach (Deed d in Ladder.Where(l => l.deed != null).Select(l => l.deed.Value).Distinct())
            {
                Deeds.SetForTest(1 << (int)d);
                foreach (var (kind, deed) in Ladder)
                {
                    bool open = Shop.IsOpen(kind, GM);
                    bool should = deed == null || deed == d;
                    if (open != should) problems.Add($"{kind} open={open} with only {d}");
                }
            }
            // The tag says why an item is there, and goes away once the store has shown it.
            Deeds.SetForTest(1 << (int)Deed.FirstKill);
            bool isNew = Deeds.IsNew(ShopKind.Crossbow) && Deeds.NewTag(ShopKind.Crossbow) == "New · unlocked by your first kill" && !Deeds.IsNew(ShopKind.Medkit);
            Deeds.MarkSeen(ShopKind.Crossbow);
            bool seen = !Deeds.IsNew(ShopKind.Crossbow);
            if (!isNew || !seen) problems.Add($"new tag: shown {isNew}, cleared {seen}");
            Deeds.Reset();
            run.Pass("Store", problems.Count == 0, problems.Count == 0 ? $"{Ladder.Length} items: hidden until their deed, each deed opens only its own, sled/flashlight/medkit open from the start, hidden items can't be bought, New tag shows once" : string.Join("; ", problems));
            yield break;
        }

        private static IEnumerator DeedEvents()
        {
            Deeds.Reset();
            int fired = 0;
            Action<Deed> count = d => { if (d == Deed.FirstKill) fired++; };
            Deeds.OnEarned += count;
            bool first = Deeds.Earn(Deed.FirstKill), again = Deeds.Earn(Deed.FirstKill);
            Deeds.OnEarned -= count;
            bool once = first && !again && fired == 1 && Deeds.Has(Deed.FirstKill) && !Deeds.Has(Deed.FirstQuota);

            // A real kill earns it.
            Deeds.Reset();
            GM.RegisterKill(Content.Scuttler, false, false, GM.Player.transform.position);
            bool kill = Deeds.Has(Deed.FirstKill) && Deeds.EarnedOrder.Count == 1;

            // Every deed has a label and a Mr. Wick line, and bit positions are all different.
            var all = (Deed[])Enum.GetValues(typeof(Deed));
            bool words = all.All(d => !string.IsNullOrEmpty(Deeds.Line(d)) && !string.IsNullOrEmpty(Deeds.Label(d)));
            bool bits = all.Select(d => 1 << (int)d).Distinct().Count() == all.Length;
            Deeds.Reset();
            run.Pass("Deeds", once && kill && words && bits, $"earned once (event x{fired}), a real kill earns FirstKill {kill}, {all.Length} deeds all with a line and label {words}, bits unique {bits}");
            yield break;
        }

        private static IEnumerator Quota()
        {
            Deeds.Reset();
            int quota = GM.Quota;
            GM.AddEarnings(quota + 1);
            bool notYet = !Deeds.Has(Deed.FirstQuota); // credits in hand are not a paid quota
            GM.EarnFirstQuota(); // what pay day calls (VehicleCommands IssueTiming runs the real one)
            bool earned = Deeds.Has(Deed.FirstQuota);
            bool opens = Shop.IsOpen(ShopKind.Floodlights, GM) && Shop.IsOpen(ShopKind.Tablet, GM);
            // Spending never loses a deed.
            GM.TrySpend(GM.Credits);
            bool stays = GM.Credits < quota && Deeds.Has(Deed.FirstQuota) && Shop.IsOpen(ShopKind.Tablet, GM);
            Deeds.Reset();
            run.Pass("Quota", notYet && earned && opens && stays, $"credits in hand earn nothing {notYet}; paying it earns FirstQuota {earned}; store opens {opens}; spending it all keeps them {stays}");
            yield break;
        }

        private static OrganInstance Organ(Rarity rarity, OrganCondition condition) => new OrganInstance { Def = Organs.Def("kiter", rarity, 0), Size = 1f, Condition = condition };

        private static IEnumerator Cut()
        {
            Deeds.Reset();
            var stock = new List<OrganInstance>(ShipStock.Items);
            ShipStock.NoteCut("kiter", new List<OrganInstance> { Organ(Rarity.Common, OrganCondition.Intact), Organ(Rarity.Common, OrganCondition.Nicked) });
            ShipStock.NoteCut("kiter", new List<OrganInstance> { Organ(Rarity.Common, OrganCondition.Burst) });
            ShipStock.NoteCut("kiter", new List<OrganInstance>());
            bool sloppy = !Deeds.Has(Deed.FirstCleanCut);
            ShipStock.NoteCut("kiter", new List<OrganInstance> { Organ(Rarity.Common, OrganCondition.Intact), Organ(Rarity.Uncommon, OrganCondition.Intact) });
            bool clean = Deeds.Has(Deed.FirstCleanCut);

            ShipStock.Add(Organ(Rarity.Rare, OrganCondition.Intact));
            bool notLegend = !Deeds.Has(Deed.FirstLegendaryOrgan);
            ShipStock.Add(Organ(Rarity.Legendary, OrganCondition.Nicked)); // a damaged one still counts: you found it
            bool legend = Deeds.Has(Deed.FirstLegendaryOrgan);
            ShipStock.Mirror(stock);
            Deeds.Reset();
            run.Pass("Cut", sloppy && clean && notLegend && legend, $"nicked/burst/empty cuts earn nothing {sloppy}, an all-intact cut earns FirstCleanCut {clean}; a Rare doesn't earn FirstLegendaryOrgan {notLegend}, a Legendary does {legend}");
            yield break;
        }

        private static IEnumerator PA()
        {
            Deeds.Reset();
            ShipPA.Spoken.Clear();
            string a = Deeds.Line(Deed.FirstCleanCut), b = Deeds.Line(Deed.FirstQuota), c = Deeds.Line(Deed.StalkerDrivenOff);
            Deeds.Earn(Deed.FirstCleanCut);
            Deeds.Earn(Deed.FirstCleanCut); // a second time says nothing
            Deeds.Earn(Deed.FirstQuota);
            Deeds.Earn(Deed.StalkerDrivenOff);   // two deeds at once: they take turns
            float until = Time.realtimeSinceStartup + 30f;
            while (ShipPA.Spoken.Count < 3 && Time.realtimeSinceStartup < until) yield return null;
            yield return TestRun.Wait(1f);
            int na = ShipPA.Spoken.Count(s => s == a), nb = ShipPA.Spoken.Count(s => s == b), nc = ShipPA.Spoken.Count(s => s == c);
            bool order = ShipPA.Spoken.Count >= 3 && ShipPA.Spoken[0] == a && ShipPA.Spoken[1] == b && ShipPA.Spoken[2] == c;
            Deeds.Reset();
            run.Pass("PA", na == 1 && nb == 1 && nc == 1 && order, $"each deed's line spoken once (x{na}, x{nb}, x{nc}), in order and one at a time {order}");
        }

        private static IEnumerator MirrorTest()
        {
            // What a crewmate's machine does with the host's mask (NetGame.DeedMask -> Deeds.Mirror).
            Deeds.Reset();
            var heard = new List<Deed>();
            Action<Deed> listen = d => heard.Add(d);
            Deeds.OnEarned += listen;
            int before = ShipPA.Spoken.Count;
            Deeds.Mirror(0);
            Deeds.Mirror(1 << (int)Deed.FirstKill);
            bool joined = Deeds.Has(Deed.FirstKill) && Shop.IsOpen(ShopKind.Crossbow, GM);
            Deeds.Mirror((1 << (int)Deed.FirstKill) | (1 << (int)Deed.FirstQuota));
            bool added = heard.SequenceEqual(new[] { Deed.FirstKill, Deed.FirstQuota }) && Shop.IsOpen(ShopKind.Tablet, GM);
            Deeds.Mirror(0);
            bool cleared = Deeds.Mask == 0 && Deeds.EarnedOrder.Count == 0 && !Shop.IsOpen(ShopKind.Tablet, GM);
            Deeds.OnEarned -= listen;
            Deeds.Reset();
            ShipPA.Spoken.RemoveRange(Math.Min(before, ShipPA.Spoken.Count), Math.Max(0, ShipPA.Spoken.Count - before));
            run.Pass("Mirror", joined && added && cleared, $"the host's mask opens the store {joined}, new bits fire once each {added}, a new run (mask 0) clears it {cleared}");
            yield break;
        }

        private static IEnumerator Rank()
        {
            bool low = Benefits.PoolSize(1) == Benefits.StartingPool && Benefits.PoolSize(2) == Benefits.StartingPool + 1 && Benefits.PoolSize(99) == Benefits.All.Length;
            var rng = new System.Random(7);
            int worst = 0;
            for (int i = 0; i < 300; i++)
                foreach (BenefitId id in Benefits.Draw(0, rng, 3, 1)) worst = Mathf.Max(worst, (int)id + 1);
            bool limited = worst <= Benefits.StartingPool;
            int top = 0;
            for (int i = 0; i < 600; i++)
                foreach (BenefitId id in Benefits.Draw(0, rng, 3, 4)) top = Mathf.Max(top, (int)id + 1);
            bool opened = top == Benefits.All.Length;
            bool noLevel = Benefits.Draw(0, new System.Random(1)).Length == 3; // the default still draws from everything
            run.Pass("Rank", low && limited && opened && noLevel, $"pool {Benefits.PoolSize(1)} at level 1, +1 per level ({low}); level 1 never offers past benefit {worst} {limited}; level 4 reaches all {Benefits.All.Length} {opened}");
            yield break;
        }

        private static void MoveAboard(Carcass body)
        {
            body.transform.position = GM.Ship.SpawnPoint.position + Vector3.up * 1f;
            if (body.Root != null) { body.Root.position = body.transform.position; body.Root.linearVelocity = Vector3.zero; }
            Physics.SyncTransforms();
        }

        private static Carcass Fell(Data.CreatureData data)
        {
            Vector3 at = GM.Player.transform.position + GM.Player.transform.forward * 8f;
            Creature c = data.role == Data.CreatureRole.Boss ? GM.Spawner.SpawnBoss(at, data, 1f)
                : GM.Spawner.SpawnAt(data, at, false, false, false, CreatureVariant.Normal);
            if (c == null) return null;
            c.TakeHit(new HitInfo { Damage = 999999f, WeakMultiplier = 1f, Point = c.transform.position + Vector3.up, Direction = Vector3.forward });
            return c.GetComponent<Carcass>();
        }

        private static IEnumerator Licence()
        {
            if (GM.State != RunState.Landed) { run.Pass("Licence", false, "land first (PlaytestCommands.BeginAndLand)"); yield break; }
            int deeds = Deeds.Mask, regions = GM.RegionsUnlocked;
            bool planet = GM.BossDefeated;
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            PlaytestCommands.TeleportTo("0,0.1,-36");
            PlaytestCommands.LookAt("0,0.1,-20");
            Deeds.Reset();
            GM.RegionsUnlocked = 1;
            RegionGate.RefreshAll();
            GM.SetBossWounds(1, 0.5f, 0);
            yield return TestRun.Wait(0.3f);

            // Another boss can neither earn nor block Region 1's licence, and doesn't touch its wounds.
            Carcass mother = Fell(Content.BurrowMother);
            if (mother != null) MoveAboard(mother);
            yield return TestRun.Wait(1f);
            bool separate = mother != null && !Deeds.Has(Deed.RegionBoss1) && !GM.IsBossDefeated(1) && Deeds.Has(Deed.RegionBoss2) && !Regions.IsUnlocked(2)
                            && Mathf.Approximately(GM.BossHealth(1), 0.5f) && !Shop.IsOpen(ShopKind.Pistol, GM);
            if (mother != null) UnityEngine.Object.Destroy(mother.gameObject);
            Deeds.Reset();
            GM.RegionsUnlocked = 1;
            RegionGate.RefreshAll();
            yield return null;

            ShipPA.ClearQueue();
            ShipPA.Spoken.Clear();
            Carcass bull = Fell(Content.BullKiter);
            yield return TestRun.Wait(1f);
            bool notYet = bull != null && !Deeds.Has(Deed.RegionBoss1) && !Regions.IsUnlocked(2); // killed, not home
            if (bull != null) MoveAboard(bull);
            yield return TestRun.Wait(1f);
            bool granted = Deeds.Has(Deed.RegionBoss1) && Shop.IsOpen(ShopKind.Pistol, GM) && !Regions.IsUnlocked(2) && GM.IsBossDefeated(1);
            // The boss puts the licence on sale; the crew still has to pay for it.
            int price = Shop.Get(ShopKind.Licence, GM, GM.Player.Inventory).Price;
            GM.TrySpend(GM.Credits);
            bool poor = Shop.IsOpen(ShopKind.Licence, GM) && !Shop.TryBuy(ShopKind.Licence, GM, GM.Player.Inventory, out _) && !Regions.IsUnlocked(2);
            GM.AddEarnings(price + 5);
            bool sold = Shop.TryBuy(ShopKind.Licence, GM, GM.Player.Inventory, out _) && GM.Credits == 5 && Regions.IsUnlocked(2) && !Shop.IsOpen(ShopKind.Licence, GM) && price == Benefits.DiscountedPrice(400);
            bool shut = (RegionGate.OpenMask() & 2) == 0; // not before the next landing
            GM.GrantLicence(1); // a loaded save raises it again
            bool once = Deeds.EarnedOrder.Count(d => d == Deed.RegionBoss1) == 1;
            yield return TestRun.Wait(11f);
            int lines = ShipPA.Spoken.Count(l => l.Contains("You qualify for"));

            Carcass.DestroyAll();
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.5f);
            GM.Land();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.8f);
            bool open = (RegionGate.OpenMask() & 2) != 0;

            Deeds.SetForTest(deeds);
            GM.RegionsUnlocked = regions;
            RegionGate.RefreshAll();
            GM.SetBossWounds(1, 1f, 0);
            typeof(GameManager).GetProperty("BossDefeated").SetValue(GM, planet);
            run.Pass("Licence", separate && notYet && granted && poor && sold && shut && once && lines == 1 && open,
                $"the Burrow Mother leaves Region 1 alone {separate}; a felled Bull Kiter grants nothing until it is home {notYet}; aboard: RegionBoss1, pistol open, licence on sale {granted}; refused without the credits {poor}, sold for {price} {sold}; gate still shut {shut}, open after the next landing {open}; granted once {once}, licence read {lines} time(s)");
        }

        /// <summary>What a body pays: the region it fell in, night, weather and bulk; a nick halves it; boss hearts have a fixed price.</summary>
        private static IEnumerator Pay()
        {
            var problems = new List<string>();
            float weather = Conditions.LootMultiplier, bonus = GM.KillValueMultiplier(false);
            Vector3 flats = new Vector3(Regions.Get(1).Centre.x, 0f, Regions.Get(1).Centre.y), fen = new Vector3(Regions.Get(2).Centre.x, 0f, Regions.Get(2).Centre.y);
            void Expect(string what, float got, float want) { if (Mathf.Abs(got - want) > 0.01f) problems.Add($"{what} {got:0.00}, expected {want:0.00}"); }
            Expect("Flats by day", Carcass.PayFor(flats, Data.CreatureRole.Grazer, false), weather * bonus);
            Expect("Bloomfen by day", Carcass.PayFor(fen, Data.CreatureRole.Grazer, false), 1.8f * weather * bonus);
            Expect("Bloomfen, large", Carcass.PayFor(fen, Data.CreatureRole.Tank, false), 1.8f * 1.8f * weather * bonus);
            Expect("Flats at night", Carcass.PayFor(flats, Data.CreatureRole.Grazer, true), weather * GM.KillValueMultiplier(true));

            // The same body twice, at ×1 and ×1.8: the organs differ in price only.
            List<OrganInstance> a = Organs.Roll("Scuttler", 1f, false, false, false, false, null, 4711), b = Organs.Roll("Scuttler", 1f, false, false, false, false, null, 4711, 1.8f);
            bool same = a.Count == b.Count && a.Zip(b, (x, y) => x.Def.Id == y.Def.Id && Mathf.Abs(y.Value - (x.Def.IsFind ? x.Value : x.Value * 1.8f)) <= 1f).All(x => x);
            if (!same) problems.Add("organ prices don't follow the pay factor");
            OrganInstance first = b.First(o => !o.Def.IsFind);
            int whole = first.Value;
            Organs.SetCondition(first, OrganCondition.Nicked);
            if (Mathf.Abs(first.Value - whole * 0.5f) > 0.51f) problems.Add($"a nick took {whole} to {first.Value}");

            int bull = Organs.Roll("Bull Kiter", 1f, false, true, true, false, null, 1, 3f).First(o => o.Def.Rarity == Rarity.Legendary).Value;
            int mother = Organs.Roll("Burrow Mother", 1f, false, true, true, false, null, 1, 3f).First(o => o.Def.Rarity == Rarity.Legendary).Value;
            if (bull != 250 || mother != 450) problems.Add($"boss hearts {bull} and {mother}, expected 250 and 450");
            run.Pass("Pay", problems.Count == 0, problems.Count == 0 ? $"Flats x1, Bloomfen x1.8, large x1.8, night x{GM.KillValueMultiplier(true):0.0#} now; a nick halves; hearts {bull} and {mother}" : string.Join("; ", problems));
            yield break;
        }

        private static IEnumerator Records()
        {
            int recipes = Recipes.Mask;
            PlaytestCommands.KillAll();
            Carcass.DestroyAll();
            PlaytestCommands.TeleportTo("0,0.1,-36");
            PlaytestCommands.LookAt("0,0.1,-20");
            yield return null;
            HuntRecords.UseSlot(HuntRecords.TestSlot);
            HuntRecords.Clear();
            Recipes.Reset();
            Carcass kiter = Fell(Content.Kiter);
            yield return TestRun.Wait(0.3f);
            SpeciesRecord r = HuntRecords.Find("Kiter");
            bool killed = kiter != null && r != null && r.kills == 1 && Mathf.Approximately(r.biggest, kiter.Size) && r.biggestBy == "You";
            HuntRecords.NoteKill("Kiter", 0.1f, "Smaller");
            HuntRecords.NoteKill("Kiter", 9f, "Ann");
            bool best = r != null && r.kills == 3 && Mathf.Approximately(r.biggest, 9f) && r.biggestBy == "Ann";
            ShipStock.NoteCut("Kiter", new List<OrganInstance> { Organ(Rarity.Common, OrganCondition.Intact), Organ(Rarity.Rare, OrganCondition.Nicked) });
            Recipes.Discover(Recipe.RefinedOil);

            // A new run: everything it holds goes, and the records are read back from disk.
            Deeds.Reset();
            ShipStock.Clear();
            Recipes.Reset();
            HuntRecords.Load();
            r = HuntRecords.Find("Kiter");
            bool kept = r != null && r.kills == 3 && r.organs[(int)Rarity.Common] == 1 && r.organs[(int)Rarity.Rare] == 1 && r.cleanCuts == 0
                        && Recipes.Known(Recipe.RefinedOil) && !Recipes.Known(Recipe.TallowBrick);
            string wall = World.RecordWall.Board();
            bool shown = wall.Contains("KITER   x9.00   Ann");
            yield return null;
            var board = UnityEngine.Object.FindAnyObjectByType<World.RecordWall>();
            bool onWall = board != null && board.Text.text == wall;
            string guide = Journal.Record(Content.Kiter);
            bool page = guide.Contains("Kills: 3") && guide.Contains("x9.00 (Ann)") && guide.Contains("Main sense: smell") && guide.Contains("1 Rare");

            Carcass.DestroyAll();
            HuntRecords.UseSlot(null);
            Recipes.Restore(recipes);
            run.Pass("Records", killed && best && kept && shown && onWall && page,
                $"a kill is recorded {killed}, only a bigger one takes the record {best}, kills, organs and recipes survive a run reset {kept}, the Record Wall shows it {shown && onWall}, the Field Guide page {page}");
        }

        private static IEnumerator Night()
        {
            // The first night survived: a day launch doesn't count, a launch at night with the crew home does.
            if (GM.State != RunState.Landed) { run.Pass("Night", false, "land first (PlaytestCommands.BeginAndLand)"); yield break; }
            Deeds.Reset();
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.5f);
            bool dayLaunch = GM.State == RunState.Orbit && !Deeds.Has(Deed.FirstNightSurvived);
            GM.Land();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.5f);
            GM.DayCycle.SkipToNight();
            yield return TestRun.Wait(0.5f);
            bool night = GM.DayCycle.IsNight;
            GM.LaunchNow();
            ShipCinematic.Skip();
            yield return TestRun.Wait(0.5f);
            bool earned = Deeds.Has(Deed.FirstNightSurvived) && Shop.IsOpen(ShopKind.Flares, GM) && Shop.IsOpen(ShopKind.GlowSticks, GM);
            run.Pass("Night", dayLaunch && night && earned, $"a daytime launch earns nothing {dayLaunch}; launching at night {night} earns FirstNightSurvived and opens flares and glow sticks {earned}");
        }
    }
}
