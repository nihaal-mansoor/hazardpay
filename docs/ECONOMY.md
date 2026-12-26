# Economy: balance proposal

*2026-12-20. A proposal for review: no code has changed. Amounts are in scrip and assume a solo player unless a crew size is given. Times use the prototype day of 8 minutes (dawn 45 s, day 240 s, dusk 45 s, night 150 s, set in `Content.Load`).*

## Summary

- **Salvage pays more than hunting.** One landing scatters about 765 scrip of salvage. That is nearly 4x the first quota, and picking it up earns about 130 scrip a minute, against about 50 for hunting. Cycles 1-3 are easy, and a solo player only feels the quota at cycle 5.
- **Co-op is taxed twice.** Every item is worth less in a crew (`LootScale`), and the quota is also higher. A crew of 4 earns about the same per day as one player but owes 2.3x the quota.
- **Scrip has little to buy.** Spending never reduces quota progress, and everything on Planet 1 costs about 940 in total. Ammo, the respawn fee and the pistol are too cheap to be real choices.
- **The proposal:** cut salvage roughly in half, raise the base quota to 450, remove `LootScale` and set crew quotas to 1 / 1.7 / 2.4 / 3.0, double the chance of gilded creatures at night, charge 20 per 12 rounds, make bags cheaper and the starting satchel lighter, base the respawn fee on the cycle, sell the hold automatically on pay day, and stop the director's "you've been quiet" packs from spawning at the ship.
- **The target curve:** cycle 1 takes about 55% of a cautious crew's three days. Cycle 2 needs one night out or a trip into the plant. Cycle 3 takes about 80% of what an aggressive crew can earn. Cycle 4 is a wall until Planet 2 exists.

---

## 1. The economy today

### 1.1 How scrip moves

- Selling happens at the Intake Chute. It sells what you carry **plus everything lying in the ship** (`GameManager.SellAtChute`). Each sale adds to both the crew's **scrip** and its **quota progress** (`AddEarnings`).
- Spending only reduces scrip (`TrySpend`). **Quota progress is never reduced.**
- The quota is checked at launch at the end of day 3 (`CheckQuota`). Quota progress then resets to 0, and **any surplus is lost**.
- Loot left outside the ship is destroyed at launch. **Unsold loot inside the ship is kept** from one day to the next.
- When you die, everything you carried falls beside your body and can be picked up again.
- A kill's value is fixed at the moment of death (`Creature.Die`): `sellValue × night 1.5 × condition × LootScale`.

### 1.2 Income

**Creature loot** (`Core/Content.cs`; gilded chance `CreatureData.rareVariantChance` = 5%, the same day and night)

| Creature | Loot | Value | kg / bag space | Gilded | Expected value per kill, day / night |
| --- | --- | --- | --- | --- | --- |
| Scuttler | Carapace | 12 | 1 kg, 1 cell (stacks to 3) | 120 | 17 / 26 |
| Rustback | Shell | 45 | 5 kg, 2x2 | 450 | 65 / 98 |
| Pipe Lurker (night only) | Gland | 35 | 0.5 kg, 1 cell (stacks to 3) | 350 | n/a / 76 |
| Siphon | Pouch (+ anything it stole) | 22 | 0.5 kg | none | 22 / 33 |
| Burrow Mother | Trophy | 250 | 12 kg, carried in both hands | none | n/a / 375 (the lure only works at night) |

**Salvage per landing** (`CreatureSpawner.SpawnSalvage`; counts are set in `WorldBuilder.Sites.cs` and `WorldBuilder.Interior.cs`)

| Site | Distance from ship | Salvage (count per landing) | Expected scrip |
| --- | --- | --- | --- |
| Container Yard | ~53 m | Copper Coil 2-3, Gauge Cluster 0-1 | 58 |
| Rust Quarry | ~52 m | Gauge Cluster 1-2, Battery Pack 0-1 | 57 |
| Pipe Field | ~92 m | Copper Coil 1-2, Battery Pack 0-1 | 45 |
| The Wreck | ~51 m | Flight Recorder 1, Battery Pack 1-2 | 143 |
| Rendering Plant yard | ~99 m | Tallow Brick 2-3, Battery Pack 0-1 | 93 |
| Inside Plant 3 | through the plant door | Coil 2-3, Gauge 1-2, Battery 1-2, Brick 2-3 | 212 |
| Rendering Ledger (in the nest room) | inside | 1 | 120 |
| Staff lockers (`World/Locker.cs`, 45% stocked) | inside | about 6 lockers | ~40 (estimate) |
| **Total** | | about 42 kg | **~765** |

Item values: Coil 18 (1.5 kg), Gauge 26 (1 kg), Battery 35 (3 kg, 1x2), Brick 30 (2 kg), Flight Recorder 90 (4 kg, 1x2), Ledger 120 (1 kg).

**Multipliers**

| Modifier | Effect | Where |
| --- | --- | --- |
| Night (HAZARD PAY) | x1.5 on **kills** made at night (not on salvage, the ledger or lockers) | `GameBalance.nightValueMultiplier` |
| Dust storm (20% of days from day 2) | loot x1.2, sight x0.55 | `Core/Conditions.cs` |
| Calm (20%) | loot x0.85, creatures x0.55 | same |
| Eclipse (10%) | night all day: hazard pay and night creatures from landing | same |
| Crew size | x1 / 0.7 / 0.55 / 0.45 on **every** item value (kills, salvage, ledger, lockers) | `Net.LootScale` |

**Creature supply.** Each site refills one unit (a single creature or a pack) every 25 s by day and 14 s at night. The cap is 30 creatures, raised by up to 1.5x in co-op. The spawner never runs out of creatures. What limits income is the player's time.

### 1.3 Costs (`Content.cs`, `Shop.cs`)

| Item | Price | Notes |
| --- | --- | --- |
| Notary (pistol) | 150 | comes with a full 12-round magazine |
| .38 rounds x12 | 10 | 0.83 per round |
| Patch Kit | 30 | +50 health |
| Plate Vest | 120 | -25% damage taken |
| Field Pack | 120 | 5x2 grid, 20 kg comfortable |
| Hauler Frame | 400 | 4x4 grid, 35 kg comfortable |
| Brood Lure | 150 | summons the boss |
| Travel to Sallow Mire | 180 | needs the boss dead; ends the prototype |
| Respawn fee | 40 | never more than the crew has (`GameManager.RespawnFee`) |

One of each item on Planet 1 costs about 940 in total.

### 1.4 Quota (`GameBalance.GetQuota`: 200 × 1.9^(cycle-1) × crew multiplier 1 / 1.5 / 1.9 / 2.3)

| Cycle | Solo | 2 | 3 | 4 |
| --- | --- | --- | --- | --- |
| 1 | 200 | 300 | 380 | 460 |
| 2 | 380 | 570 | 722 | 874 |
| 3 | 722 | 1,083 | 1,372 | 1,661 |
| 4 | 1,372 | 2,058 | 2,606 | 3,156 |
| 5 | 2,606 | 3,910 | 4,952 | 5,995 |

---

## 2. Model

### 2.1 Assumptions

These rates are estimates built from the code: walking speed 5.5 m/s, sites 50-100 m from the ship, creature health and loot values. A trip from the ship to a site and back takes 20-40 s, so walking is cheap and the day's length is what limits income. Proposal P12 adds logging so real playtest numbers can replace these.

| Assumption | Value |
| --- | --- |
| Usable daylight | about 5 min |
| Night | 2.5 min |
| Collecting all salvage alone | outdoor sites about 3 min; the plant interior about 2.5 min |
| Hunting income by day | about 50 scrip/min (knife backstabs on grazing Scuttlers, including harvesting and hauling) |
| Hunting income at night | about 110 scrip/min (pistol, Lurkers in the Pipe Field, hazard pay) |
| Co-op efficiency per player | 90% / 85% / 80% for crews of 2 / 3 / 4 (sharing targets, reviving, regrouping) |
| Cautious crew | collects outdoor salvage, hunts by day, launches at dusk |
| Aggressive crew | collects all salvage including the plant, hunts the rest of the day, stays out at night |

### 2.2 Income per day today

| Crew | Cautious | Aggressive |
| --- | --- | --- |
| Solo | 490 | 970 |
| 2 | 500 | 1,030 |
| 3 | 500 | 1,030 |
| 4 | 480 | 1,000 |

A crew's income stays flat as it grows for two reasons: salvage is a fixed amount that `LootScale` shrinks, and each extra hunter earns only 45-70% of a solo kill's value.

### 2.3 Share of three days' income each quota needs, today (cautious / aggressive)

| Cycle | Solo | 2 | 3 | 4 |
| --- | --- | --- | --- | --- |
| 1 | 14% / 7% | 20% / 10% | 25% / 12% | 32% / 15% |
| 2 | 26% / 13% | 38% / 18% | 48% / 23% | 60% / 29% |
| 3 | 49% / 25% | 72% / 35% | 91% / 44% | **115%** / 55% |
| 4 | 93% / 47% | **137%** / 67% | **174%** / 84% | **218%** / **105%** |
| 5 | **177%** / 90% | **261%** / **127%** | **330%** / **160%** | n/a |

Bold means the crew can't meet that quota.

### 2.4 Where it breaks

1. **Too easy at the start, for every crew size.** Day 1 of a solo run pays the first quota about 2.5 times over. A solo player only feels pressure at cycle 4-5.
2. **Walking pays better than hunting.** Collecting salvage earns about 130 scrip/min. The Wreck alone gives 143 scrip for a round trip of about 30 s. Hunting earns about 50/min. The best plan is to sweep salvage, which works against the game's main pillar (hunting).
3. **Co-op is taxed twice.** Each item is worth less in a crew, and the quota is higher too. Measured in solo scrip, a crew of 4 owes 5.1x the solo quota (2.3 / 0.45). It also means item values change with crew size: a Gilded Carapace shows 54 in a crew of 4, so players can't learn what things are worth. Salvage, the ledger and lockers only ever shrink in a crew; they never grow.
4. **Scrip has nowhere to go.** Spending never touches quota progress, and everything on Planet 1 costs about 940. By day 1-2 the crew owns everything, and from then on scrip is just a score.
   - Ammo is free in practice. A Scuttler takes about 2 rounds (1.7 scrip) and is worth 17, so once you own the pistol the knife has no economic reason to exist.
   - The respawn fee of 40 is 4-8% of a day's income, so dying costs almost nothing.
   - The pistol costs a third of a cautious first day, so everyone buys it without thinking.
5. **Bag upgrades barely matter.** A trip to a site and back takes 20-40 s, and a full night's or plant run's haul fits in the starting satchel. The Field Pack saves about one trip a day. The Hauler Frame (400) never pays for itself on Planet 1.
6. **Rustbacks aren't worth fighting.** You face 170 health and a charge for 45 scrip, and the shell takes 4 of your 6 cells. That is 11 scrip per cell, against 36 per cell for stacked carapaces.
7. **Night pays too little overall.** Night earns about 2x per minute, but it only lasts 2.5 min while the day is full of salvage. Night is about 28% of an aggressive day's income. The GDD also says gilded creatures are more common at night, but the code doesn't do that.
8. **Hoarding.** Surplus is lost when a new cycle starts, but unsold loot in the ship is kept. So the best play is to meet the quota, stop selling, pile the rest on the cargo floor, and sell it on day 1 of the next cycle. It works, but it's a chore: any chute sale sells the whole hold.
9. **Camping at the ship.** When you've been quiet for 55 s by day or 35 s at night, the director sends a pack at you from anywhere outside the ship. At night, standing at the ramp earns about 60 scrip/min with the chute 10 m away. That is half the Pipe Field's rate at a small fraction of the risk.
10. **Not a problem: the Shift Clock.** Skipping to night throws away about 5 min of income to reach the same 2.5-min night, so it isn't an exploit. Eclipse days (10%) are big paydays, which is fine as luck.
11. **Side effect:** the director's thresholds (carrying 50+ scrip brings a Siphon, 60+ brings a pack on the way home at night) are measured in scaled values, so in co-op they trigger later.

---

## 3. Proposals

**Targets:** cycle 1 takes about 55% of a cautious crew's three days (the GDD rule of "about 60% of the time"). Cycle 2 needs about 100% of cautious play, so the crew has to go out at night or into the plant. Cycle 3 needs about 80% of what an aggressive crew earns: a real squeeze. Cycle 4 needs about 150%, a wall until Planet 2 exists. Each player in a crew should work about as hard as a solo player.

### P1. Salvage becomes a bonus, not the job

| Item | Value now → proposed |
| --- | --- |
| Copper Coil | 18 → **12** |
| Gauge Cluster | 26 → **16** |
| Battery Pack | 35 → **24** |
| Tallow Brick | 30 → **18** |
| Flight Recorder | 90 → **70** |
| Rendering Ledger, Siphon Pouch | 120, 22 (unchanged) |

| Site | Counts now → proposed | Expected scrip |
| --- | --- | --- |
| Container Yard | Coil 2-3 → **1-2**, Gauge 0-1 | 58 → 26 |
| Rust Quarry | Gauge 1-2 → **1**, Battery 0-1 | 57 → 28 |
| Pipe Field | Coil 1-2 → **1**, Battery 0-1 → **none** | 45 → 12 |
| The Wreck | Recorder 1, Battery 1-2 → **0-1** | 143 → 82 |
| Plant yard | Brick 2-3 → **1-2**, Battery 0-1 → **none** | 93 → 27 |
| Inside Plant 3 | Coil **1-2**, Gauge 1-2, Battery **0-1**, Brick **1-2** (+ ledger, lockers) | 372 → 226 |

Per landing, salvage drops from about 765 to about 400, and more than half of it is inside the plant (the dungeon is where the money is). It now earns about 60-90 scrip/min, close to hunting, so it's worth grabbing on the way but no longer replaces the hunt. Files to change: `Content.cs` (`Item(...)` values), `WorldBuilder.Sites.cs` and `WorldBuilder.Interior.cs` (`Salvage` arrays). The locker loot table stays the same; its values follow the new item values.

### P2. Base quota 200 → 450

Set `Balance.baseQuota = 450` in `Content.Load`, beside the prototype day lengths. Growth stays at 1.9 (a locked decision).

If days are lengthened toward the GDD's 12-15 min, scale the base with hunting time: about 800 for a 14-minute day, because salvage stays the same size while hunting time grows.

### P3. Co-op: one tax instead of two

- **Remove `LootScale`** (always 1). It is used in four places: `Creature.Die`, `CreatureSpawner.SpawnSalvage`, `Locker.StockLoot`, and the ledger spawn in `WorldBuilder.Interior.cs`. An item is then worth the same for every crew size, and the director's thresholds become consistent again.
- **`GameBalance.crewQuotaMultiplier` {1, 1.5, 1.9, 2.3} → {1, 1.7, 2.4, 3.0}.** In the model, crew income is 1 / 1.75 / 2.45 / 3.05 times solo, so each player earns about the same share of the quota as a solo player. A crew comes out about 2-4% ahead in total, which is the reward for teamwork.
- **Refill faster in bigger crews:** in `CreatureSpawner.Update`, divide the refill interval by `Net.PopulationScale`, so four hunters don't empty a site. `PopulationScale` itself stays at 1 / 1.3 / 1.55 / 1.8.

### P4. Night: gilded creatures twice as likely

`nightValueMultiplier` stays at 1.5. Add a new field `GameBalance.nightRareMultiplier = 2` and use it in `CreatureSpawner.SpawnAt`. The gilded chance then becomes 10% for creatures that spawn at night, as the GDD already intends. Each night kill is then worth more on average: a Lurker goes from 76 to 100, a Scuttler from 26 to 34.

Night then earns about 130/min against about 50 by day, and makes up about 45% of an aggressive day's income. Listening for the gilded chime becomes a reason to stay out.

### P5. Pistol and ammo: a tool with a running cost

- The pistol stays at **150**. Each pack of 12 rounds goes from **10 to 20** (`Content.RoundsPrice`), or 1.67 per round, inside the GDD's range of 1-5.
- Ammo cost per kill: a Scuttler takes about 2.5 rounds (4 scrip of its 17), so the knife's backstab stays the cheap daytime tool. A Lurker takes about 3.5 rounds (6 of 100 at night), and a Rustback about 7 (12 of 100). The pistol is the tool for the night and for big game, and it pays for itself within one or two nights.

### P6. Rustbacks become worth the fight

Shell 45 → **70**, gilded shell 450 → **700** (`Content.cs`: `RustbackShell`, `GildedShell`). That is about 100 per kill on average by day. The shell is still bulky (2x2, 5 kg), which is the reason to buy a bigger bag (P7).

### P7. Bags unlock the big-game route

| Bag | Grid | Comfortable weight now → proposed | Price now → proposed | Rustback shells per trip |
| --- | --- | --- | --- | --- |
| Tallow Satchel | 3x2 | 12 → **10 kg** | free | 1 (and it slows you) |
| Field Pack | 5x2 | 20 kg | 120 → **100** | 2 |
| Hauler Frame | 4x4 | 35 kg | 400 → **300** | 4 (about 400 scrip per trip) |

`Content.Bags`. Both upgrades now pay for themselves within a day or two of hunting at the Quarry. A lighter satchel also means you slow down sooner, which matters when you're running back at night.

### P8. Respawn fee grows with the cycle

The fee becomes **8% of the solo quota for the current cycle, minimum 40**: 40 / 68 / 130 / 247 in cycles 1-4. It is still never more than the crew has, it still only reduces scrip (never quota progress), and carrying a fallen crewmate back stays free. That is 10-20% of a day's income: enough to make you play carefully, not enough to end a run. In `GameManager.RespawnFee`:
`Mathf.Min(Credits, Mathf.Max(Content.RespawnFee, Mathf.RoundToInt(0.08f * Balance.GetQuota(Cycle, 1))))`.

### P9. Pay day sells the hold, and surplus pays Overtime XP

When day 3 ends, sell everything in the ship before checking the quota (`GameManager.CheckQuota`, reusing the chute's logic). Surplus above the quota earns **1 XP per 5 scrip**, shared by the crew. This removes hoarding on the cargo floor and losses from forgetting to sell. It also gives the crew a reason to keep working on days 2-3 after meeting the quota early.

### P10. No "you've been quiet" packs at the ship

In `Director.cs`, only send a quiet-pressure pack when the player is more than 40 m from the ship. The night pack that hunts you on the way home is unchanged.

### P11. A bigger boss trophy

Trophy 250 → **300**, which is 450 with hazard pay (`Content.BossTrophy`). The lure stays at 150. A boss night is worth about +300 after the lure, or about 18% of the solo cycle-3 quota. That makes the boss the crew's lifeline in cycle 3.

### P12. Log the economy

Write an `EconomyLog` next to the input logs (`PlaytestLogs`). Log one line per sale (day, time of day, item, value, crew size), plus deaths, fees and purchases, and a daily summary (scrip by source, per minute). After 2-3 runs, replace the assumptions in section 2.1 with measured rates and retune P2 and P3.

### 3.1 After the changes (model: day hunting 50-55/min, night 130/min)

| Crew | Cautious per day | Aggressive per day | Cycle 1 quota | Cycle 2 | Cycle 3 | Cycle 4 |
| --- | --- | --- | --- | --- | --- | --- |
| Solo | 275 | 690 | 450 | 855 | 1,624 | 3,087 |
| 2 | 490 | 1,210 | 765 | 1,454 | 2,762 | 5,247 |
| 3 | 685 | 1,670 | 1,080 | 2,052 | 3,899 | 7,408 |
| 4 | 855 | 2,080 | 1,350 | 2,565 | 4,873 | 9,260 |

Share of three days' income each quota needs (cautious / aggressive). The numbers come out almost the same for every crew size:

| Cycle | Every crew size | What it feels like |
| --- | --- | --- |
| 1 | ~54% / 22% | Comfortable: a cautious crew is done by the middle of day 2 |
| 2 | ~100% / 41% | Cautious isn't enough: go out at night or into the plant |
| 3 | n/a / ~78% (~64% with the boss trophy) | A real squeeze: a bad day or a few deaths can sink it |
| 4 | n/a / ~148% | The wall: Planet 2's job |

What the shop feels like afterwards: a cautious solo player earns about 275 on day 1. That means choosing between the pistol and a Field Pack with some Patch Kits. By the end of cycle 1 the crew has the pistol, the Field Pack and the vest. The Hauler Frame and the lure come in cycle 2. Scrip only starts to pile up in cycle 3, and Planet 2's travel cost and weapon are what will absorb it.

---

## 4. Open questions

1. **Should spending count against the quota?** **Decided 2026-12-20 (user): yes.** Every scrip spent (shop, respawn fee, travel) also comes off this cycle's quota progress (never below zero). Implemented in `GameManager.TrySpend`.
2. **Pay day (P9) or allow hoarding?** Other options: carry 50% of any surplus into the next cycle, or let organic loot spoil in the hold (the GDD's "later options").
3. **Crew changes mid-cycle.** **Decided 2026-12-20 (user): the quota stays the same.** It is set when the run starts and at each new cycle (from the crew aboard then); a crewmate leaving or joining mid-cycle does not change it. (Already how the code works.)
4. **Day length.** Keep 8-minute days for playtests, or move toward the GDD's 12-15 minutes? The base quota scales with it (about 800 at 14 minutes).
5. **Boss trophy in co-op.** It is one item whether the crew is 1 or 4. Should it pay more in a bigger crew, or is unlocking Planet 2 reward enough?
6. **The cycle-4 wall.** Until Planet 2 exists, a run on Dross ends at cycle 4 (about 12 days, roughly 95 minutes). Is that the right length for prototype runs, or should growth be gentler until Planet 2 is built? Growth of 1.9 is currently a locked decision.
7. **The model's rates.** Every number in section 3.1 depends on the hunting-rate assumptions. Is it worth adding P12's logging before tuning, or tune first and log during the next playtest?
