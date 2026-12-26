# Hazard Pay: design v2 (game design and level design plan)

*2026-12-20. **Approved by the user on 2026-12-20, apart from the open items at the end of section 11. Nothing is built yet.** It answers the user's feedback from 2026-12-20:*
- *monsters overdo it at night;*
- *the pistol and the lure cost the same;*
- *the plant feels like a chore;*
- *add the ship-leaves-without-you scare, without the boss fight dooming the crew;*
- *roads look like they overlap where they meet;*
- *tally marks are overused, and handprints should go;*
- *every small detail should tell a story.*

*The background story is in `docs/WORLD-BIBLE.md`. Every section below starts from what the code does today (with file references), then gives the design, then gives the test that proves it works.*

---

## 0. Summary

| Problem | Cause in today's code | Fix |
| --- | --- | --- |
| At night every creature charges | `Creature.WantsToFight` is true at night for Scuttlers and Rustbacks. Night sight is 30 m with the lamp on, which is always on. The director sends an aggressive "quiet" pack every 35 s at night, from anywhere, ship included. Sites refill every 14 s. Nothing caps how many attack at once. | Per-creature temperaments with an awareness meter. Night makes creatures **bolder, not suicidal**. At most 2-3 attackers per player at a time; the rest circle and stalk. One telegraphed director **hunt** at a time, never at the ship, aimed at the most isolated player. (Section 2) |
| Pistol 150 = lure 150 | `Content.PistolPrice` and `Content.LurePrice` are both 150 | A price ladder priced in "days of work": pistol 120 (a day-1 buy), lure 300 (a cycle-2 goal, shown from the second cycle). (Section 3) |
| Boss + launch = a lost run | The lure only works at night. At launch the boss is deleted and the lure is gone (`GameManager.Launch`). | A summoning window: dusk to midnight. She burrows at 02:30, keeps her wounds for the next summon, and pays for every sac you burst. (Section 4) |
| The plant is a chore | A 4x4 maze of same-size 12 m rooms (depth-first, so long dead ends). One way in and out. Loot spread evenly, so you search every room. The nest is just the deepest cell. | A generated **three-tier descent** with stairs down, branching rooms of different sizes, loot value rising with depth, a fire exit shortcut, EXIT arrows painted by the generator, and a loot **scan**. (Section 5) |
| No left-behind scare | Missing the launch only loses carried items. You reappear aboard (`LaunchLocal`). | Left behind = dead, on the company's terms: carried loot is lost, the re-issue fee is charged, and the mascot's PA counts you down. Inside the plant the HUD clock loses signal. (Section 6) |
| Roads overlap at junctions | Each road is its own strip mesh with faded ends; branches sit 6 mm higher (`WorldBuilder.Roads.AddRoad`, `y = 0.045 + 0.006 * layer`) | Roads, dirt patches and tracks become one **ground mask** painted into the ground shader. No road geometry, so nothing can stack. (Section 7) |
| Handprints, tally marks, detail with no meaning | The horror layer was applied "everywhere" (`HORROR-LAYER.md`) | Remove all handprints. Tally marks appear once, in the Wreck. Each site gets one story told in three layers (`WORLD-BIBLE.md`, sections 4-5). (Section 8) |

**Order of work** (section 10): the loop first (AI, deadline, boss, economy). Then the plant. Then the roads. Then the story dressing in Blender (one group at a time, each shown to you before import). Then Mr. Wick. The UI overhaul (section 13) can run alongside the plant work.

---

## 1. The core loop (stays at the front)

```
LAND (05:00)  ->  pick a plan: hunt outside / dive the plant / both
              ->  hunt or loot  ->  haul to the ship  ->  sell at the chute (counts toward quota)
              ->  buy gear (spending also lowers quota progress)
DUSK          ->  decide: launch now, or stay for HAZARD PAY (night kills x1.5, boss window)
NIGHT         ->  bolder creatures, a hunt or two, the boss if you brought a lure
04:00         ->  the ship leaves. Aboard = safe. Outside = reclassified.
DAY 3 LAUNCH  ->  quota review. Missed = run over.
```

### 1.1 Pillars, and what each section serves

| Pillar | What the player feels | Served by |
| --- | --- | --- |
| **Hunt** | Reading a creature, picking the moment, winning the fight | AI temperaments (2), weapons and prices (3), boss (4) |
| **Haul** | Weight, bag space, carrying two-handed, the walk back | Plant tiers (5), heavy deep loot, fire exits |
| **Get back** | The clock, the PA, the ship's lights in the fog | Deadline (6), roads and lamps (7) |
| **The company** | Dark comedy, a cheerful voice, a grim world | Mascot (9), world bible, storytelling (8) |

### 1.2 Day length

Today a day lasts 8 minutes (dawn 45 s, day 240 s, dusk 45 s, night 150 s; `Content.Load`). That is too short to dive a three-tier plant *and* hunt, and too short for a boss night.

**Proposed: 12 minutes** (dawn 45 s, day 330 s, dusk 60 s, night 285 s).

| Clock | Real time from landing | Phase |
| --- | --- | --- |
| 05:00 | 0:00 | Landing (dawn) |
| 07:00 | 0:45 | Day |
| 18:00 | 6:15 | Dusk. The boss window opens. |
| 20:00 | 7:15 | Night. HAZARD PAY is on. |
| 00:00 | 9:37 | Last summon |
| 02:30 | 11:07 | The Burrow Mother burrows |
| 04:00 | 12:00 | Departure |

At night, one clock hour is about 36 seconds.

The base quota scales with it (section 3.4). Playtests can still shorten it with one `GameBalance` change.

---

## 2. Monster AI

### 2.1 Today (why everything charges at night)

1. `Creature.WantsToFight(night)` (Creature.cs ~646) returns true at night for **Fodder (Scuttler) and Tank (Rustback)**. Any creature that notices you at night fights.
2. `UpdateSenses`: night sight is **30 m with the lamp on**, 14 m with it off. The lamp is standard issue and always on, so every creature within 30 m that can see you notices you.
3. `Director`: after 35 s of "quiet" at night it sends an **aggressive pack** (`SendPack(..., aggressive: true)`) every 45 s, from anywhere, including next to the ship.
4. `CreatureSpawner`: sites refill every **14 s** at night. Night residents of the plant spawn aggressive.
5. Nothing limits how many creatures attack one player at once. `CreaturePack` has an attack token, but only within a pack.

### 2.2 Design: temperaments, not switches

Each creature has a **disposition**: *Calm → Alert → Hostile* (and *Fleeing*). An **awareness meter** (0 to 1) moves it from Calm to Alert to Hostile. Night changes the *numbers*, not the species' personality.

**Awareness fill per second while it can sense you:**

| Source | Day | Night | Notes |
| --- | --- | --- | --- |
| Seen, in its 120° view cone, within sight range | 0.5 | 0.6 | Sight: day 26 m. Night 12 m with your lamp off, 22 m with it on. |
| Your lamp beam is on it | n/a | +0.4 | The lamp is a trade-off: you see, and you're seen. |
| Heard (`Noise`: gunshots, sprinting, the breaker) | per event | per event x1.5 | As today, through `Noise.Emit` |
| Crouching | x0.4 | x0.4 | |
| Ignored (out of senses) | decays 0.15/s | decays 0.1/s | |

Thresholds: **Alert at 0.4** (it stops, turns to you, gives a species tell). **Hostile at 1.0**, or at once when provoked.

**Universal provocations** (instantly Hostile): it is hit; a packmate dies within 15 m (`Creature.AlertNearby`, as today); you enter its **personal space** (per species, below).

**Per species:**

| Species | Day | Night | Its tell (so you can read it) |
| --- | --- | --- | --- |
| **Scuttler** (pack) | Skittish. Alert = it flees. Fights only when provoked. | **Bold in numbers.** A pack of 3+ that turns Hostile hunts you. A pack of 1-2 stalks you at 8-12 m and only bites if you turn your back or are carrying a fresh carcass (they smell meat). Your lamp beam on a lone Scuttler makes it flinch back for 2 s. | Chitter rising in pitch; its legs splay low |
| **Rustback** (tank) | Territorial. Personal space 8 m from its heap. Stamps a warning, then charges. Leashed to its heap. | The same, with personal space **11 m**. It never hunts outside its territory. | Stamp, huff, head down (already built: `TerritorialWarning`) |
| **Pipe Lurker** (ambusher, night) | Not out | As today. Strikes within 4 m if it hears you; crouch-walk past it. | A click, then silence |
| **Siphon** (thief) | Steals carcasses and dropped loot, never fights | The same, more often | A sniff and a giggle |
| **Burrow Mother** (boss) | Only when summoned | Only when summoned | Section 4 |

### 2.3 Attack budget (no swarming)

- Each player has **attack tokens**: **2 by day, 3 at night** (the boss needs none). A Hostile creature without a token **stalks**: it circles at 6-10 m, growls, eyes glowing, and takes the next free token.
- Tokens are global, not per pack (they extend `CreaturePack`'s token). In co-op each player has their own, so a crew of four can face 12 attackers at once, spread across four people.

### 2.4 Leash

- Site residents give up a chase when they get **home radius + 25 m** from home (`Creature.SetHome`). They walk back Calm, with a cool-down so they don't turn around at once.
- Director hunts (below) have no leash, but they give up after 60 s without sensing you.

### 2.5 The director at night: one hunt at a time

- It sends at most **one active hunt**. The cool-down after one ends is **100-140 s**. There are no "quiet" packs by day at all (ECONOMY P10).
- **Telegraphed:** 10 s before the hunt arrives, a call is heard from its direction ("[chittering, getting closer, north-west]" through `Subtitles` and `CreaturePresence`). Then it comes.
- **Where it spawns:** at least 35 m from the target, at least 40 m from the ship, out of line of sight. Never during the director's Relax mood. Never inside the ship's light ring.
- **Who it hunts:** the **most isolated** living player outside (furthest from any crewmate). This teaches "stick together" without a tutorial.
- **Size:** Scuttlers, 3 + 1 per extra crew member.
- **Refill at night:** every 30 s (not 14 s). Per-site caps stay. The night population cap is 18 solo, scaled by `PopulationScale`.

### 2.6 Acceptance tests (new `PlaytestCommands`)

| Test | Pass |
| --- | --- |
| `NightWalkTest`: a bot walks the main road from the ship to the crater and back at night, lamp on, never entering a site | 0 attacks from site residents; at most 1 telegraphed hunt |
| `NightIdleTest`: a bot stands 50 m from the ship for 3 min at night | At most 2 hunts, each telegraphed ≥ 8 s ahead; no spawn within 35 m |
| `SwarmTest`: spawn 8 hostile Scuttlers on the player | Never more than 3 attacking at once; the rest stalk |
| `LeashTest`: aggro a Rustback and run 40 m | It turns back within 3 s |
| Day check (existing `AggroTest`) | Lone daytime Scuttlers still flee |

---

## 3. Economy and prices

### 3.1 Principles

1. **A price means time.** Every item is priced in "cautious days of work", so choices are readable. The pistol is a day. The lure is a big bet. The Hauler Frame is an investment.
2. **Spending counts against the quota** (decided 2026-12-20). So every buy has to *earn its price back*, and the store says how ("pays for itself in about 2 Quarry trips").
3. **Each upgrade opens a new way to earn**, not just more of the same:
   - the pistol opens night hunting and Rustbacks;
   - bags open deep-plant hauling;
   - the lure opens the boss and Planet 2.
4. **Things that come later appear later.** The lure is shown in the store from cycle 2 ("Available after your first quota review"), so cycle 1 is about the pistol and a bag.

### 3.2 Price ladder (proposed)

| Item | Now | Proposed | Days of work* | What it opens |
| --- | --- | --- | --- | --- |
| Service Pistol | 150 | **120** | ~0.5 | Night hunting, Rustbacks, Lurkers at range |
| .38 rounds x12 | 10 | **20** | small | A running cost, so the knife stays useful by day (ECONOMY P5) |
| Patch Kit | 30 | **25** | small | |
| Walkie-Talkie | 60 | **40** | small | Talking to the crew from the plant |
| Plate Vest | 120 | **100** | ~0.4 | Surviving night hunts |
| Field Pack (5x2) | 120 | **100** | ~0.4 | 2 Rustback shells or a deep plant run per trip (P7) |
| Hauler Frame (4x4) | 400 | **300** | ~1.1 | Bulk hauling: 4 shells or a whole Tier 3 haul |
| **Brood Lure** | 150 | **300**, from cycle 2 | ~1.1 | The boss, its payout, and Planet 2 |
| Re-issue fee (death or left behind) | 40 | **8% of the cycle's solo quota, minimum 40** (P8) | 0.15-0.2 | |
| Travel to Sallow Mire | 180 | 180 (revisit with Planet 2) | | |

Tools, and the order the store opens them in: section 12.3.

\* "Days of work" uses the ECONOMY.md model for a cautious solo day after P1-P2, scaled to 12-minute days (about 270 credits). It is a guide for ordering prices, not a promise. P12's logging replaces it with measured rates.

**Why the lure costs 300:** the boss pays about 630 if you kill her at night: the trophy (300 × 1.5) plus three Brood Sacs (40 × 1.5 each, section 4). On top of that she unlocks Planet 2. If she gets away, you still keep the sacs you burst, and her wounds carry over. So the lure is a **bet with a floor**: never a total loss, a big win, and the gateway to the next planet. A pistol is a tool. They should not cost the same.

### 3.3 Earning (adopting ECONOMY.md P1, P3, P4, P6, P9, P11, P12)

- **Salvage becomes a bonus** (P1): the outdoor salvage values are cut. The plant holds most of the salvage value, rising by tier (section 5.4).
- **Co-op is taxed once** (P3): `LootScale` is removed. Crew quota multipliers become 1 / 1.7 / 2.4 / 3.0.
- **Night is worth it** (P4): gilded creatures are twice as likely at night.
- **Rustbacks pay** (P6): the shell goes to 70.
- **Pay day sells the hold** (P9): surplus earns Overtime XP.
- **Boss trophy** (P11): 300.
- **Log it** (P12): an `EconomyLog` in PlaytestLogs, so the numbers get tuned from real play.

### 3.4 Quota

- Growth stays at **1.9** (locked).
- **Base quota 650** for 12-minute days. That is between ECONOMY P2's 450 for 8-minute days and its ~800 for 14-minute days. It gets retuned after two logged runs.
- Target feel (unchanged from ECONOMY.md 3.1):
  - cycle 1 comfortable;
  - cycle 2 needs a night or a deep plant dive;
  - cycle 3 is a squeeze where the boss is the lifeline;
  - cycle 4 is a wall until Planet 2 exists.

---

## 4. The boss and the clock

**Problem:** the lure only works at night, and the night ends with the launch. If the fight runs long, the crew either abandons it (and the lure is deleted) or gets left behind. That isn't a scare; it's a trap.

**Rules (taught by the plaque at the crater and by the mascot's PA):**

1. **Window:** the lure works from **dusk (18:00) until midnight**. After midnight the pad says: "Too late. She won't surface before the ship leaves."
2. **She burrows at 02:30:** 53 s before departure. The crater is 112 m from the ship: about 20 s at a sprint, or about 40 s carrying the trophy between two players. There is always time to get home.
3. **Wounds persist:** if she burrows alive, her health and her burst sacs carry over (for this run) to the next summon. The plaque: "She remembers. So do we."
4. **Partial pay:** each of her three glowing sacs drops a **Brood Sac** (loot, 40, ×1.5 at night) when burst. A failed attempt still pays.
5. **Warnings:** at 01:30 (if she's up) the PA says, "The Burrow Mother returns underground at 02:30!" At 02:15 she roars and starts to sink. At 02:30 she's gone.
6. **The fight is at least 89 s long** even if you summon at the last minute (midnight to 02:30). Summoning at dusk gives about 4.5 minutes.

Code: `SummoningPad.Describe` (window), `Creature` (boss burrow at the hour), `GameManager` (boss state kept between days: health and sacs), `Content` (Brood Sac item), `ShipPA` (lines).

**Test:** `BossWindowTest` summons at 23:59. Pass: the boss burrows at 02:30, a bot reaches the ship with the trophy before 04:00, and her wounds persist on the next summon.

---

## 5. Rendering Plant 3, version 2: the descent

### 5.1 Why it's a chore today (`WorldBuilder.Interior.cs`)

- A **4x4 grid of identical 12 m cells**, carved as a depth-first maze. Depth-first gives long winding corridors and long dead ends.
- **Flat:** no up or down. Depth is invisible.
- **One door in and out**, so every trip ends with the whole walk back.
- **Loot is spread evenly**, with the ledger in the deepest cell. You have to search every room, and nothing tells you you're getting closer to the good stuff.
- **Rooms look alike** at a glance. Players get lost and backtrack.

### 5.2 What Lethal Company does well (the bits to keep)

- A different layout every visit, built from hand-made room pieces.
- A main entrance plus fire exits.
- Going further in is scarier, and is where you find the stuff worth the trip.
- A scan that shows nearby loot through walls, so you search with purpose.
- No clock inside, so you lose track of time.

### 5.3 Structure: three tiers, going down

```
OUTSIDE (plant yard) --front door--> TIER 1 INTAKE (ground level)
                                        |  stairs down (-4 m)
                                     TIER 2 RENDERING FLOOR  --fire exit--> back yard (one way: opens from inside)
                                        |  stairs down (-8 m)
                                     TIER 3 THE DEEP (the nest, the ledger, the reserve)
```

| | Tier 1: Intake | Tier 2: Rendering floor | Tier 3: The Deep |
| --- | --- | --- | --- |
| Rooms | 3-4: lobby (breaker, exit), offices, locker room, canteen | 4-5: vat halls, conveyor room, pipe hall, control room | 2-3: cold store, pressure room, the **Nest** (always last) |
| Room sizes | 8x8 and 12x8, low ceilings | 16x12 halls with catwalks, 8x8 side rooms | 12x12 cold, 16x16 nest |
| Light | Dim sodium (the breaker makes it full) | Red emergency | Cold blue + caged tallow candles |
| Day threat | 2-3 Scuttlers, a Siphon | Scuttlers, steam vents | A sleeping Rustback in the cold store, Scuttler brood in the nest |
| Night threat | + a Scuttler pack | + Pipe Lurkers in the pipe hall | + Lurkers; the brood is Hostile |
| Share of plant loot value | **~15%** | **~35%** | **~50%** |

### 5.4 Loot by tier

| Tier | Loot | Values (after P1) |
| --- | --- | --- |
| 1 | Copper Coil, Gauge Cluster, Patch Kits in lockers | 12-16 each |
| 2 | Battery Pack, Tallow Brick, Gauge Cluster; one heavy **Vat Valve** (new, two-handed, 90) | 18-24 each |
| 3 | **Rendering Ledger** (120); **Night Shift Tags** (new, small, 35 each, 2-3; ties to the story); **Tallow Reserve Drum** (new, 2x2, 25 kg, two-handed, 160); a guaranteed **gilded spoil** in the nest (gilded carapace or gland) | 35-160 |

Heavy deep loot is what makes bags and the second crewmate matter. A Tier 3 run with a Hauler Frame or a friend is the big payday.

### 5.5 Generator (replaces the maze)

**Module kit.** Rooms are built in code from a kit, like today, but with different sizes on a 4 m grid. Each room has doorway sockets on its edges (3.2 m, as today). Every module keeps the existing rules: upright box collision, props flush or at least 2.5 m clear, nothing that snags between 0.35 and 1.1 m.

**Steps (seeded per landing; the host's seed in co-op):**

1. **Critical path:** Lobby → 2-3 Tier 1 rooms → stairs → 3-4 Tier 2 rooms → stairs → 1-2 Tier 3 rooms → Nest. Each room attaches to a free socket of the previous one. Footprints must not overlap (bounding-box test). On a failure, back up one step and try another socket.
2. **Side branches:** each tier gets 1-2 branches of 1-2 rooms. **A dead end always holds a loot closet** (a reason to look, never an empty walk).
3. **Loops:** where two rooms of the same tier end up adjacent, open a door between them (at least 1 loop per tier when possible).
4. **Fire exit:** one Tier 2 room on the plant's outer edge gets the fire exit. It is barred from inside: hold E to open it, then it stays open as a shortcut. It comes out in the plant's back yard, by the Pipe Field road.
5. **Validation:**
   - total rooms 10-14 (+1 per extra crewmate, up to 16);
   - critical path walk ≤ 75 s at a run from the lobby to the Nest;
   - no dead end longer than 2 rooms;
   - the navmesh connects every room.
   Reroll on failure (budget: 20 tries, then fall back to a fixed layout and log it).
6. **Wayfinding:** the generator knows the room graph. At every doorway it paints a stencilled **EXIT arrow** pointing toward the nearest exit (breadth-first distance). Arrows use the stencil font (no UI font in the world). Each tier also has its own colour of floor stripe. A lost player can always follow the arrows out.
7. **Dressing:** each room picks one or two vignettes from its tier's set (`WORLD-BIBLE.md` 4.6). Gameplay props (cover, catwalks, vents) come first; dressing fills what's left.

### 5.6 Finding loot (stops "search every corner")

*Changed by decision 8: comfort is bought.*
- Without equipment, the plant's design does the work:
  - loot sits on readable "loot points" (shelves, desks, carts, lit by a small work lamp);
  - dead ends always hold a closet.
- With a **Survey Tablet** (section 12), the sonar pulse marks loot within 25 m through walls, and the map colours rooms with loot left in red (13.6).
- The pulse is a soft ping that creatures hear within 8 m (a small risk, so it isn't spammed).
- **Glow sticks** mark your way.

### 5.7 Acceptance tests

| Test | Pass |
| --- | --- |
| `PlantGenTest 200` (200 seeds) | 100% valid; critical path 45-75 s; rooms 10-16; at least 1 loop in ≥ 80% of layouts |
| Scans on 10 seeds | StuckScan 0 snags, OverlapScan 0, ZFightScan 0 new, TextScan 0 |
| Tier value split (`PlantGenTest` report) | Tier 3 ≥ 45% of plant value on average |
| Playtest | Lobby to Nest and out the fire exit in under 4 min for a solo player who knows what they're doing |

---

## 6. The deadline: the ship leaves at 04:00

### 6.1 Today

At 04:00 `GameManager.Launch` runs. Anyone outside **loses what they carried and reappears aboard** (`LaunchLocal`). The PA warns at 03:00, 03:30 and 03:50 (`ShipPA`), and a roof beacon turns on. Nothing really happens to you, so there is no scare.

### 6.2 Design

- **Left behind = reclassified.** Being outside at 04:00 counts as death:
  - **everything you carried is lost, weapons and tools included** (decision 1; see 12.4);
  - the **re-issue fee** is charged (P8), shown in the shift report as "Replacement contractor";
  - you are re-issued aboard in orbit.
- **What you see:** if you're outside, the camera holds on you while the ship's engine roar fades overhead. The mascot says "Contractor reclassified. Thanks for your service!" Then a fade to the shift report.
- **Build-up (the scare comes from what you hear):**

| Clock | Real s left | What happens |
| --- | --- | --- |
| 01:30 | ~89 s | PA: "Two and a half hours to departure!" (+ the boss line, if she's up) |
| 03:00 | ~36 s | PA: "One hour! Wrap it up, team!" The roof beacon turns on. |
| 03:30 | ~18 s | The engines spool up (a deep rumble audible across the map). The ramp lights flash. |
| 03:50 | ~6 s | PA: "Ten minutes! Contractors not aboard will be reclassified!" A horn sounds. |
| 04:00 | 0 | The ramp closes and the ship lifts. |

- **Inside the plant the clock loses signal.** The HUD clock shows "--:--" (static flicker) past the front door. The PA is still heard, muffled and crackly, so you're never blindsided, but you can't glance at the time. A crewmate on the ship can call the time over the walkie. (This is Lethal Company's best trick, and it makes a deep dive tense.)
- **Co-op:**
  - the launch-lever countdown stays as it is (`LaunchNow`);
  - bodies carried aboard before 04:00 are revived (as today);
  - if *every* crewmate is outside or dead at 04:00, the ship launches on autopilot, and each of them pays the fee.
- **Nothing ever leaves early by surprise.** The time is fixed. The only variable is you.

**Test:** `DeadlineTest`: a bot is outside at 04:00. Pass: the fee is charged, the loot is lost, the report shows "Replacement contractor", and the bot is re-issued aboard.

---

## 7. Level design outside

### 7.1 Roads: why the junctions look wrong

`WorldBuilder.Roads.AddRoad` builds each road as its own flat strip. The ends fade out, and each branch is lifted 6 mm above its parent so it doesn't flicker. Where roads meet, two or three semi-transparent strips lie on top of each other. You see double edges, a visible seam and two shades of dirt. It looks like tape laid over tape.

### 7.2 Fix: one ground mask (recommended)

- At level build, paint every road into a single **mask texture** covering the map (2048x2048 over ~260 m is about 13 cm per pixel). The road's centre line is drawn as a chain of soft-edged circles, and every junction gets an extra rounded disc (radius 0.8 x road width). Because the mask is one image, **junctions merge into one shape by construction**.
- The ground's Toon material samples the mask:
  - red = road (packed dirt colour, tyre ruts from the detail map);
  - green = dirt patches;
  - blue = tracks and drag marks.
  Edges get a worn, noisy falloff.
- The road strips, `GroundPatch` decals and `PlaceTracks` decals are **removed as geometry**. This also removes most of what is left in ZFightScan.
- The lamp placement along roads (`PlaceRoadLamps`) and filler reservation (`Reserve()`) are unchanged: they read the same road polylines.
- *(Alternative, not recommended: merge the strips into one mesh with polygon union. It is more code and still risks thin slivers.)*

### 7.3 The map's risk gradient

| Site | From ship | Day | Night | Main value |
| --- | --- | --- | --- | --- |
| Container Yard | ~53 m | Safe-ish: skittish Scuttlers | Packs; the director's favourite hunting ground | Carapaces, a little salvage |
| Rust Quarry | ~52 m | Rustbacks: fight on your terms | The same, wider territory | Shells (70) |
| The Wreck | ~51 m | Quiet | Quiet; Siphons | Flight recorder (story + value) |
| Pipe Field | ~92 m | Steam, a few Scuttlers | **Lurkers** (best night value) | Glands |
| Rendering Plant 3 | ~99 m | The dive (section 5) | The dive, harder, no clock | Most salvage value |
| The Ribcage | far side | Landmark, a few Scuttlers | Packs | Story; gilded chances |
| Burrow Crater | ~112 m | Nothing | The boss window | Trophy, sacs, Planet 2 |

Rules kept from `LEVEL-DESIGN.md`:
- every site has a landmark you can navigate by;
- roads lead to every site, lit at night;
- the ship's beacon is visible from every site at night.

---

## 8. Visual storytelling: the art pass

Follows `WORLD-BIBLE.md` section 5 (the dressing rules).

1. **Remove handprints** from every Blender script: `crew_contractor.py`, `dross_batch1.py`, `dross_batch2.py`, `dross_horror_kit.py`, `weapon_horror.py`. Also from `HORROR-LAYER.md` section 1.
2. **Remove tally marks** everywhere (posters, walls, props, the kit). Add **one** tally wall to the Wreck's interior (23 marks, the last group unfinished).
3. **Pull the wax back** to rendering places only: vats, the plant, the Yard's drums, the Ribcage. Teeth and bones only in Tier 3 and the Ribcage.
4. **Defaced posters** only at the Wreck, Tier 2 and the Quarry barricade. Intact cheerful posters everywhere else.
5. **New vignette props**, one group at a time, rendered and shown to you before import:
   - **Group 1 (outdoor heroes):** the hanging container with burst doors; the Quarry barricade with the charge gap; the pipe mouth with ladder, cut rope, toolbox and half-turned valve; the Wreck camp (bedrolls, stove, signal fire, tally wall, SOS roof).
   - **Group 2 (plant tiers):**
     - Tier 1: time clock and punch cards, canteen table, coat hooks;
     - Tier 2: toppled vat, barricaded office door;
     - Tier 3: the row of helmets, the pressure valve with its fault light, the open ledger lectern.
   - **Group 3 (landmarks):** the Ribcage's crane and plaque, the crater's survey posts and lure pad, the gate's "WELCOME BACK!" sign.
6. **Placement:** each site gets one hero, 2-3 supporting vignettes and at most one note (`Lore.cs` notes get reassigned to sites; nine notes today, about seven after).
7. **The no-artifacts rules still apply:** `hp.py` audit 0, ZFightScan, OverlapScan, StuckScan, TextScan.

**Still pending from before** (on import of the horror batches):
- switch the kit posters away from Chakra Petch;
- check the glow flag bug in `hp.Asset.build`;
- add candle point lights;
- adjust the pistol hold.

---

## 9. The mascot: Mr. Wick

- **Name: Mr. Wick** (user, 2026-12-20). It replaces "Tally" everywhere: posters, `ShipPA` lines, the horror-layer renders' slogans ("TALLY SAYS" becomes "MR. WICK SAYS"), and `Names.cs`.
- **Still waiting on you:** which visual upgrades to make.
- **Role** (`WORLD-BIBLE.md` section 6): the company's voice, everywhere the company speaks:
  - the Notice Board induction and the first-day objective list ("Hi! I'm Mr. Wick. Let's get you earning!");
  - the loading screen icon (13.1);
  - the Requisitions store greeting and item blurbs ("pays for itself in about 2 Quarry trips!");
  - every PA call (section 6);
  - the shift report sign-off;
  - the boss plaque.
- **Tone guard:** cheerful euphemism, never a wink to the player, never a meme. At most one "dark" line per screen.
- **Never in Tier 3** except defaced. The deeper you go, the quieter the company gets.

### 9.1 Visual upgrades (proposals, awaiting the user's pick)

These are based on the current renders (`docs/art/renders/horror/kit/tally_statue.png`, `tally_poster_a.png`):
- the flame reads as an orange wedge or party hat;
- the body is a stiff cylinder;
- the drips look like strips of tape;
- the arms are thin tubes;
- he is the same orange as Dross, so he blends into the background;
- the poster's slogan and scrawl overlap.

1. **Silhouette and pose:**
   - a stout candle, slightly tapered, with a soft melted "shoulder" drooping to one side like a hairstyle;
   - his face sits high (big-head mascot proportions);
   - every pose leans or tilts (a relaxed S-curve), never standing straight up.
2. **The wick is his signature:**
   - a curled black wick stands up like a cowlick, and the flame sits on it as a real flame: a two-tone teardrop (orange edge, yellow core) with a curl at the tip, glowing, swaying and flickering in game;
   - storytelling: lit in the ship and on company property, **snuffed out** (a charred wick, a wisp of smoke) at the Wreck and in Tier 3.
3. **Face:**
   - big glossy eyes with two highlight dots;
   - eyebrows made of little wax drips, which change his expression per pose;
   - rosy cheeks;
   - a rounded open smile.
4. **Real wax:** thick rounded drips with beads at the ends, running down from the rim (not tape strips). When he's nervous he "sweats" more drips (on the deadline posters).
5. **A corporate outfit for a "Mr.":**
   - classic white four-finger mascot gloves (not orange mittens);
   - a paper collar and the bow tie;
   - a name badge: "MR. WICK, EMPLOYEE OF THE MONTH". Safety posters add a hard hat with the flame poking through a hole.
6. **Contrast colour:** the bow tie and badge go **deep navy/teal** so he stands out against Dross's rust-orange. The body is cream, warmer and glowing near the flame (vertex-colour gradient).
7. **A pose library,** one per message:
   - waving (welcome, the Notice Board);
   - thumbs-up (Requisitions);
   - pointing (EXIT signs in the plant, objectives);
   - finger to his lips, "shh" (quiet-zone signs, which makes the defaced "IT HEARS YOU" land harder);
   - clipboard (quota);
   - saluting at a clock (the launch policy).
8. **One poster style:**
   - mid-century print: three colours, halftone dots, slightly off-register ink, paper wear;
   - a fixed layout grid with a "MR. WICK SAYS:" speech bubble, so text never overlaps;
   - posters printed in Saira Stencil / paper fonts, never the UI font.
9. **The rebrand as story:** 40-year-old signage at the plant shows **Mr. Wick v1**, the founding-era design: thinner, longer, painted eyes with tiny pupils, a stiff smile (vintage-mascot uncanny). The ship and new posters show the friendly modern one. Players see the company repainting its face over the decades.
10. **In motion:**
    - on the Notice Board screen and the loading icon, he blinks;
    - his flame flickers in time with the PA voice (a cheap stand-in for lip sync);
    - he burns down as the loading bar fills.
    - A 3D statue stands by the ship's ramp with a real point light in its flame.


---

## 10. Phases, in order

Each phase ends with its tests, the scans, a Windows build, and your playtest before the next one starts.

| Phase | What | Main files | Done when |
| --- | --- | --- | --- |
| **A. Loop** | Covers:<br>• AI temperaments, attack tokens, leash, director hunts (2)<br>• prices, store gating, quota, ECONOMY P1-P12 (3)<br>• boss window, burrow, wounds, Brood Sacs (4)<br>• left behind = reclassified, deadline audio, no clock indoors (6)<br>• 12-minute day<br>• **bought equipment: flashlight replaces the helmet lamp, glow sticks, flares, ship floodlights, charging rack, unlock fields (12)**<br>• **death drops everything (12.4)** | `Creature.cs`, `CreaturePack.cs`, `Director.cs`, `CreatureSpawner.cs`, `Content.cs`, `GameBalance`, `Shop.cs`, `GameManager.cs`, `SummoningPad.cs`, `ShipPA.cs`, `PlayerFlashlight.cs`, `PlayerInventory.cs`, `DaySummary.cs` | The AI tests in 2.6, `BossWindowTest`, `DeadlineTest`; the economy log writes; your playtest feels right at night |
| **B. Plant v2** | Tiered generator, module kit, fire exit, EXIT arrows, tier loot and new items, Survey Tablet sonar | `WorldBuilder.Interior.cs` (rewrite, split into `Interior.Gen.cs` + `Interior.Rooms.cs`), `Content.cs`, new `Player/SurveyTablet.cs` | `PlantGenTest 200` + scans (5.7) |
| **F. UI overhaul** (can start alongside B) | Section 13: UI Toolkit screens (menu, options, lobby, loading, inventory with MAP/ITEM/FILES, map, store, report), the minimal HUD, the icon baker, the new fonts | new `UI/Toolkit/` (UXML + USS), `Hud.cs` (cut down), `BagUI.cs` logic kept behind the new view | Reference comparison shots approved by you; text overflow 0; keyboard-only pass |
| **C. Roads** | Ground mask (roads, patches, tracks), ground shader sampling | `WorldBuilder.Roads.cs`, `Toon.shader` (mask variant for the ground), `PropKit.GroundPatch`, `WorldBuilder.PlaceTracks` | Junction screenshots approved; ZFightScan ≤ the 2 known plant wall tops |
| **D. Story dressing** | Handprint/tally removal; wax rules; vignette groups 1-3 in Blender (each approved before import); notes reassigned to sites | `tools/blender/*`, `WorldBuilder.Sites.cs`, `Lore.cs` | You approve each render group; scans pass |
| **E. Mascot** | Name, visual upgrades, voice lines across the game | Blender mascot script, `Names.cs`, `ShipPA.cs`, Notice Board, store | You approve his look and lines |

Phase A changes no art and can start the moment this plan is approved. The Blender clean-up in Phase D (handprints and tallies) can run in parallel with A as a background agent, because it only touches `tools/blender` and renders.

---

## 11. Decisions (user, 2026-12-20)

1. **Left behind at 04:00 = death.** **Any death loses everything you carried, weapons included** (section 12.4). Approved.
2. **No clock inside the plant** (the PA is still heard). Approved.
3. **12-minute days.** Approved.
4. **Prices:**
   - the section 3.2 ladder (pistol 120, lure 300 from cycle 2) is approved;
   - the ECONOMY.md proposals are approved (P1-P12, base quota 650);
   - section 12 now adds the bought equipment.
5. **Boss rules** (dusk to midnight, she burrows at 02:30, keeps her wounds, sacs pay). Approved. This replaces the locked "at night" summon.
6. **Roads painted into a ground mask.** Approved.
7. **Mascot: Mr. Wick.** His visual upgrades are still open.
8. **New: quality of life is bought, not given** (Lethal Company style): the flashlight and the map are store items that take inventory space, and the store opens up over the run and over planets. See section 12.
9. **New: UI overhaul** following the user's Resident Evil 2 reference screenshots. Show as little as possible; players learn things like weight by playing. See section 13.

Also approved (user, 2026-12-20):
- UI fonts Oswald (headers) + Roboto Condensed (text) + Special Elite (files), with Chakra Petch retired;
- UI Toolkit for the full screens;
- the 12.3 prices (flashlight 25, tablet 80, glow sticks 10, flares 30, floodlights 150).

Still open: Mr. Wick's visual upgrades (proposals in section 9.1).

---

## 12. Equipment: quality of life you pay for

### 12.1 The principle

Lethal Company turns comfort into a choice: a flashlight costs credits *and* a slot you could have used for loot. Hazard Pay does the same:

- **Nothing is free except the knife and the watch.**
  - The helmet lamp stops being standard issue. Light is a store item.
  - The map is a store item.
  - The HUD compass comes with the map.
- **Every tool takes space.** Quick slots and bag cells are shared between tools and loot. Bringing the flashlight means one less carapace home. Going without a gun is a real option by day.
- **The store grows with the run.** Day 1 has a short list. Cycle 2 opens the lure and night tools. Each new planet adds its weapon and new gear, and each new item is a new *way to play*, not just a bigger number.
- **What you own is what you see.** HUD elements come from equipment:
  - the clock comes from the standard wristwatch, and loses signal indoors;
  - the map and compass come from the Survey Tablet;
  - loot pings come from the tablet's sonar.

### 12.2 Equipment rules

- **Quick slots:** 4, laid out as a cross (13.5), keys 1-4. A tool works when it's in a quick slot:
  - a flashlight in a quick slot is clipped to your chest (F toggles it, a weaker beam);
  - held in your hand, it is the full beam and you can aim it.
- **Batteries:** the flashlight drains while on (about 4 minutes) and **recharges by itself while you are aboard** (no station to visit: the user's minimal-clicks rule; changed during build, 2026-12-20). The battery level is shown only on the item's tile in the bag, as a thin bar like the knife's durability bar in the reference shots.
- **Starting kit:** Combat Knife, wristwatch (not an item, can't be lost), 0 credits. Day 1 is daylight work, and the first sale buys the first flashlight. Mr. Wick's induction points this out.
- **Night without light:** the night look keeps enough moonlight to walk the lit roads. Away from the road lamps and inside the plant it's properly dark, and that is what you're paying to fix.

### 12.3 The store, by when it opens (proposal: prices to confirm)

Planet 1 (Dross) has the full price list. Later planets are placeholders that keep room in the design; their prices get set when those planets are built.

| Opens | Item | Price | Size | What it does |
| --- | --- | --- | --- | --- |
| **Day 1** | Service Pistol | 120 | 2x1 | Night hunting, range |
| Day 1 | .38 rounds x12 | 20 | 1x1 | |
| Day 1 | **Flashlight** | 25 | 1x1 | Clip-on or handheld light; battery ~4 min, recharge aboard |
| Day 1 | Patch Kit | 25 | 1x1 | Q to quick-heal |
| Day 1 | **Survey Tablet** | 80 | 1x1 | The map (13.6): the surface and the plant's floors, with a sonar pulse that marks loot within 25 m for a few seconds. It also turns on the HUD compass. |
| Day 1 | **Glow Sticks** x5 | 10 | 1x1 (stacks) | Drop to mark your way in the plant; they last the day |
| Day 1 | Walkie-Talkie | 40 | 1x1 | Talk to the crew anywhere (the radio filter already exists) |
| Day 1 | Field Pack (5x2) | 100 | worn | |
| Day 1 | Plate Vest | 100 | worn | |
| **Cycle 2** | Brood Lure | 300 | 1x1 | The boss |
| Cycle 2 | **Signal Flares** x3 | 30 | 1x1 | Thrown: lights an area for 60 s, and lone Scuttlers won't enter the light. Also a marker for the crew. |
| Cycle 2 | Hauler Frame (4x4) | 300 | worn | |
| Cycle 2 | **Ship Floodlights** (ship upgrade) | 150 | none | Lights a 30 m ring around the ship at night, which becomes a safe zone for lone creatures |
| **Planet 2: Sallow Mire** | SMG | tbd | 2x1 | The planet's weapon |
| Planet 2 | Pro Flashlight | tbd | 1x1 | Brighter, longer battery |
| Planet 2 | **Bolt Cutters** | tbd | 2x1 | Opens locked storerooms in facilities (bonus loot rooms the generator adds from Planet 2) |
| Planet 2 | Stun Charge | tbd | 1x1 | Thrown: stuns creatures for 4 s |
| **Planet 3: The Comb** | Sniper Rifle | tbd | 3x1 | |
| Planet 3 | **Signal Booster** (ship upgrade) | tbd | none | Restores the clock inside facilities: buying back the comfort the deadline takes away |
| Planet 3 | Haul Trolley | tbd | two-handed | Push 4 heavy items at once; slow, loud |
| **Planet 4: Glassreach** | Assault Rifle | tbd | 3x1 | |
| Planet 4 | Decoy Beacon | tbd | 1x1 | Draws creatures to it for 20 s |
| **Planet 5: Head Office** | (endgame gear) | tbd | | |

How the store shows it:
- an item appears only once it's open;
- locked items are **not** listed (no spoilers);
- a new item gets a small "NEW" tag the first time.

Expansion hooks in code: each `ItemData` gets `opensOnPlanet`, `opensOnCycle` and (later) `opensAtRank` for the persistent XP ranks. The store filters on them.

### 12.4 Death and being left behind

- **Death drops everything** at your body: the bag's contents, quick slots, weapons, flashlight, tablet. The watch and the standard-issue knife stay, and so does worn kit (the bag upgrade and the Plate Vest are upgrades, not items).
- **Re-issue** (R, after 6 s; fee 8% of the quota, minimum 40) puts you aboard with **the knife only**.
- **Your gear stays where you fell** until the launch. You or a crewmate can go and get it back. A crewmate who carries your body aboard revives you (as today); your gear is still on the ground where you dropped it.
- **Left behind at 04:00 = dead,** and everything outside the ship is gone at launch, including your weapons. The shift report lists what was lost ("Lost: Service Pistol, Flashlight, 3 items").
- Combined with "spending counts against quota", losing a pistol is a real cost. It is a big reason to get back in time, and to recover crewmates' bodies.

---

## 13. UI overhaul (reference: the user's Resident Evil 2 screenshots)

### 13.1 What the references show, and what we take

| Reference | What it does | What Hazard Pay takes |
| --- | --- | --- |
| Main menu (rainy skyline) | A full-screen living scene, darkened. A short left-aligned list of plain words. The selected word is brighter and nudged right; the others are grey. One sentence at the bottom centre describes the selection. Key prompts at the bottom right. No panels, no boxes. | The same structure, over a live shot of the Due Diligence on the pad at dusk: fog, sodium lamps, slow camera drift, dust. Items: **Play, Options, Quit** (Play opens Solo / Host / Join). |
| Story / Load Game | A big uppercase header with a "<" back chevron and a thin rule under it, spanning the screen. A left column of sub-options. A right-hand table with thin row separators; the selected row has a light 1 px outline and a faint fill. | The same layout for every sub-screen. The table form is used for the **co-op lobby** (crew rows: portrait, name, rank, ready) and the **contractor file** (rank, XP, runs). |
| Options (Controls, Graphics) | Category list on the left. Rows on the right: "Label ... < Value >", sliders drawn as tick marks. The selected row is outlined. A description at the bottom. Prompts: Confirm / Return / Default. | Replaces today's tabbed settings. Same categories as now (Gameplay, Controls, Accessibility, Video, Audio, Voice). Every row has a one-line description. |
| Loading screen | A greyscale still of a real place in the game. A title plus 2-3 lines of tip text at the left. A small icon at the bottom left with "NOW LOADING" in a typewriter font and a thin progress bar. | Shown while hosting or joining, and during the orbit → landing hand-off. Stills are greyscale renders of our sites. The text is **field notes about a creature you've met** (never one you haven't). The icon is Mr. Wick's candle, burning down as the bar fills. |
| Inventory (Items tab) | Darkened game view behind it. The objective at the top left ("> Escape the lab"). An ECG **vitals** trace at the bottom left with one word (FINE). The quick-slot cross in the centre. The item grid on the right: dark tiles, count bottom-right, an "E" corner tag for equipped, **X tiles for slots you don't have yet**, a thin bar for durability. Below the grid: item name, category, a 2-3 line description. Click opens a small menu (Use / Examine / Combine / Discard). Tabs at the top: MAP · ITEM · FILES, switched with Q / E. | All of it (13.5). Our grid keeps the multi-cell items and drag and drop from `BagUI`. X tiles show the cells a bigger bag would give you. |
| Map | The floor plan with named rooms. Rooms where items remain are **red**, searched rooms are **blue**. A floor selector (4F to B1) at the right. Area tabs along the top. A legend. | Exactly this, as the Survey Tablet's screen (13.6). Area tabs: Dross Surface / Plant 3. Floors: 1F / B1 / B2 for the plant's tiers. **Only with a tablet.** |
| Keyboard version (last shot) | The same screen with keyboard prompts: Q / E tab chips, Shift Move, Space Confirm, numbered quick slots 1-4 | Our prompts are keyboard-first: key chips drawn from `Keys.cs` (rebindable), with gamepad later. |

### 13.2 Look (replaces STYLE-GUIDE section 7: the Risk of Rain 2 slate bevels, olive selection and navy panels)

- **Backgrounds:**
  - menus sit on the live darkened scene;
  - in-game screens sit on the game view, darkened, desaturated and tinted green-grey, with film grain and a vignette;
  - no solid panels.
- **Text colours:** off-white `#E6E2D8` for selected and important text; grey `#9A9E9C` for the rest; dark grey `#5E6462` for disabled.
- **Selection:**
  - lists: brighter text + a 16 px nudge right (no bars, no fills);
  - rows: a 1 px light outline + a 6% white fill;
  - tiles: a light outline.
- **Status colours** (vitals only): green `#6BCB77`, amber `#E0A84A`, red `#D9534F`.
- **Fonts (to approve):**
  - **headers and UI:** a condensed grotesque like the references, e.g. *Oswald* for headers and *Roboto Condensed* for body (both free, licence checked before import). Chakra Petch is retired.
  - **files, notes, loading text:** *Special Elite* (already in the project for paper).
  - World text keeps its own fonts: stencil, VT323, paper.
- **Rules lines:** a 1 px `#E6E2D8` rule at 35% under headers, and thin row separators at 15%.
- **Prompts:** bottom right, "[key chip] Action", in the same grey; chips are small rounded squares.
- **Motion:** 120 ms fades, the 16 px nudge eased, no bounce. Hover and select play the soft tick sound that already exists.

### 13.3 What the HUD shows in play (as little as possible)

The rule: **if the world or a sound can tell you, the HUD doesn't.**

| Element | Shown | Notes |
| --- | --- | --- |
| Crosshair | Always (a small dot) | The hitmarker stays |
| Interaction prompt | When looking at something | "[E] Pick up". **No value, no weight, no shape.** |
| Objective | When it changes, for 6 s, top left ("> Get back to the ship") | Always visible in the inventory |
| Clock | Top centre, small; "--:--" with static indoors | From the wristwatch |
| Ammo | Bottom right, only while a gun is out | "12 / 36" |
| Quick slots | Fade in for 2 s when you switch, then hide | |
| Vitals | **No health bar.** The ECG strip fades in at the bottom left for 4 s when you're hurt or heal. | Low health is already shown by desaturation, heartbeat and screen effects |
| **Overweight** | Only when you're over your comfortable weight: a small "OVERWEIGHT" tag by the vitals, plus the slow-down | **Weight is never shown as a number.** You learn it by playing. |
| Compass | Top, faint, only with a Survey Tablet | |
| Captions | Bottom centre, one line, like the reference's description line | Replaces today's toasts and event feed: subtitles, PA, "Sold for…" |
| Quota and credits | **Not on the HUD.** On the ship's monitors, at the chute, and in the inventory screen when aboard. | |
| Pings, crew panel, quick chat | As built (restyled) | |

**Removed:** the money readout, the phase bar, the load bar, the loot cards, the event feed and the big green health bar.

### 13.4 Showing less, learning by play

- **Item value** is not shown when you pick something up. You learn it by selling: the chute preview lists each item's price. After you've sold one, its Examine text shows "Last sold for 18".
- **Weight** is never a number. The Overweight tag and your speed teach it.
- **Creature info** exists only in the **Files tab's Field Guide**. An entry unlocks on your first kill and gains a line for each rule you discover (for example, the first time a Rustback stamps at you).
- **Store descriptions** are one line in Mr. Wick's voice. The **stat bars are removed**: you learn a gun by firing it.
- **No tutorials on menus.** The ship's Notice Board, Mr. Wick's induction and the objective line teach the loop (as decided before).

### 13.5 Inventory screen (Tab)

- **Tabs:** MAP · ITEM · FILES (Q / E while open). MAP is greyed out without a tablet.
- **Left:**
  - the objective (top);
  - the ECG vitals with one word: **FIT**, **HURT** or **CRITICAL**, in green / amber / red (our words);
  - the Overweight tag when it applies;
  - when aboard: credits and quota in grey.
- **Centre:** the quick-slot cross 1-4 (top 1, left 2, right 3, bottom 4). Drag an item from the grid onto a slot to assign it.
- **Right:** the bag grid in reference style:
  - dark tiles, the item's rendered icon, count bottom-right;
  - an "E" tag on what's in your hands;
  - a battery or durability bar;
  - **X tiles for cells a bigger bag would add** (the satchel's 3x2 shows as 3x2 open + X cells up to the 5x2 footprint, so the Field Pack sells itself).
  - Multi-cell items span tiles.
  - Below: name, category ("Loot", "Tool", "Weapon"), 2-3 lines of description.
- **Item menu** (click or Space): **Use / Examine / Equip / Drop**, with icons. Examine shows the 3D model turning, as in the reference games.
- **Prompts** (bottom right): Shift Move, Space Confirm, R Turn, Esc Close.
- **Item icons:** an icon baker renders every item's model to a 256 px texture at load (studio light, slight desaturation). No hand-drawn icons to maintain.

### 13.6 Map (Survey Tablet)

- **Plant 3:**
  - the generated floor plan, drawn from the generator's room graph (5.5), with room names (Lobby, Vat Hall, Cold Store...);
  - floors 1F / B1 / B2 on the right;
  - rooms you haven't entered are hidden; entered rooms with loot left are **red**, rooms you've cleared are **blue**;
  - icons for the exits, the fire exit, you, and crewmates.
- **Dross Surface:** the sites as named shapes, the roads, the ship. Sites are coloured the same red/blue by today's loot left.
- **Sonar:** the tablet's pulse (hold the tablet in your hand, click) marks loot within 25 m for 4 s, in the world and on the map. Creatures are not shown.
- **Without a tablet** the tab shows: "No survey data. Requisitions stocks the Survey Tablet."

### 13.7 Files

- **Notes** you've picked up (`Lore.cs`, typewriter font, as the reference's files).
- **Field Guide** (13.4).
- **Contract:** the quota, the days left and the Launch Policy, in company voice.

### 13.8 Other screens in the same language

- Requisitions (the store terminal):
  - categories on the left (Weapons / Tools / Bags / Ship);
  - rows with name and price on the right;
  - the description line at the bottom;
  - Confirm buys.
- Pause: the main-menu layout over the darkened game.
- Shift report: header + rows, as the load-game table, ticking in.
- Game over: the same.
- Death / spectate: a black fade, then minimal prompts in the bottom right ("[R] Re-issue (40 credits)").

### 13.9 Technology

The UI today is IMGUI (`UiKit`, `Hud`, `Menus`, `BagUI`, `TerminalUI`): every frame it is drawn from code. **Recommended: move the full screens (menus, options, inventory, map, files, store, lobby, report) to Unity's UI Toolkit.** It is the closest thing in Unity to HTML + CSS:
- UXML for structure, USS for styles (selectors, hover states, transitions, flexbox layout);
- one stylesheet holds the whole look in 13.2.

Small in-game overlays (crosshair, prompts, captions, pings) can stay IMGUI for now and move later.

### 13.10 Acceptance

- Every screen is checked against its reference at 1920x1080 and 2560x1440 with `gameshot`.
- No text overflows (a UI version of TextScan).
- Every action can be done with the keyboard.
- The HUD in normal play shows only the crosshair, the clock, and the ammo when armed.
