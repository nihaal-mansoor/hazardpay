# Hazard Pay: history and audit from our own files

Written 2026-12-26. Read-only: nothing was run or changed. **[F]** = fact from a file. **[J]** = judgement. Code paths are relative to `HazardPay/My project/Assets/_Project/Scripts/`. Log paths are relative to the game's `PlaytestLogs/` folder.

## 1. Short version

- **[F]** The hunting game was designed on 2026-12-20/21. A person first played it on 2026-12-24 at 19:59, almost four days later. All identified human play of it is three sessions, **about 26 minutes**.
- **[F]** The code holds **89,068 lines in 346 C# files**, 21 creatures and 31 store offers.
- **[F]** The plan had "you play" gates. They were switched off on 2026-12-21, before the first milestone was built.
- **[J]** We built a complete economy, haulage chain, co-op layer and five regions around a prey animal that cannot hurt you, cannot outrun you and dies to one hit in several ways. Nobody tested whether killing it was exciting before building the rest.

## 2. Timeline

| When | What was built or decided | Source |
|---|---|---|
| 12-19, 13:11 to 19:42 | Project created. 15 commits: v0.1 loop (15:22), v0.2 combat/bag (15:44), stations, cel shading, UI redesign, creatures, sites, plant interior, director | `git log` |
| 12-19 night | Co-op code, first Blender art batch, feel/atmosphere pass | `CLAUDE.md` |
| 12-20 | Grid bag, ragdolls, horror layer, mascot, world bible, economy proposal, Design v2 (AI temperaments, tiered plant), UI overhaul, voice chat, ship pet, five mechanics, TVA-style ship and crew | `CLAUDE.md`, `docs/DESIGN-V2.md`, `docs/art/` |
| 12-20 late | **Pivot: hunting is the only income, horror comes out** | `CLAUDE.md`, `docs/HUNTING.md` (saved 12-21 00:08) |
| 12-21 | Buggy, physical carcasses. Review plus milestone plan M0-M5 with play gates, then the decision to skip the gates | `docs/BUILD-PLAN.md` Log |
| 12-22 to 12-24 14:57 | M1-M5: herds, brain, crossbow, sled, Bloomfen, tow, deeds, saves, co-op sync, Chameleon, Stalker, vat, Bull Kiter, licences | same |
| 12-24 | Economy model, eight new items (M6). **First human play, 19:59** | `docs/ECONOMY-PLAN.html`, `docs/ITEMS.md` |
| 12-24 night to 12-25 06:06 | Fixes to hauling, table, buggy, blood, onboarding | `docs/test-results/first-hour-2026-12-25.md` |
| 12-25 21:05 | Second human play | `inputs-20261225-210447.csv` |
| 12-25, 21:09 to 22:17 | Regions 2-5 (eight animals, four bosses), new cutting, two rifles, boots, mask: in the build **68 minutes** after that session ended | `Builds/Milestones/M8-planet1` (22:17), file dates in `Creatures/Species/` |
| 12-25 22:19 | Third human play: too easy, boring, a chore | `dev/` logs, the user's message |

### Changes of direction [F]
1. Lethal Company-like scrap and horror shooter, then hunting only (12-20).
2. Art: Rust Belt Dusk, "dread layer", Tallow Rot horror, Tallow Noir outside, TVA company style, then Moebius + Scavengers Reign. Six in about two days (`CLAUDE.md`).
3. Progression: weapon per planet, then per region boss. Buggy: after the first quota, after the quota is paid, then from the first landing.
4. Cutting: hold-E harvest, guided cut line, then "open it and pull".

### Work later removed or replaced
- **[F]** `Core/Features.cs` switches off eight things: scrap, the plant, horror props, the Siphon, old sites, lockers, lore notes, the lure pad.
- **[F]** Sixteen files that serve mainly those features (interior generator, rooms, story placement, plant doors/power/valves, lockers, notes, lore, old corpse and pad) total 4,406 lines, still in the project.
- **[F]** 83 of 218 FBX models are in the old `Dross` folder.
- **[J]** Roughly the first two of seven days went largely into a theme we threw away. The exact share of effort cannot be measured: nothing has been committed since 12-19 19:42.

## 3. Who played, when, and what followed

### Before the pivot (scrap/horror game)
| Feedback | Source | Response |
|---|---|---|
| v0.1: "I see my vision coming to life". Combat was **the most interesting part, creatures should be harder to kill** | `docs/PLAN.md` §1 | Combat v2: armour, weak points, dodgeable attacks, packs |
| 12-19: "hard to find enough enemies... I walk to one end, kill, walk to the other end; it feels bland, **like a chore**" | `docs/LEVEL-DESIGN.md` line 3 | Sites, creature rules, plant, director |
| 12-20: monsters overdo it at night; the plant "feels like **a chore**" | `docs/DESIGN-V2.md` | Temperaments, price ladder, tiered plant |
| 12-20: "still feels amateurish" | `CLAUDE.md` | Polish plan, more art |

**[F]** Several logs from 12-19 and 12-20 look human (e.g. `inputs-20261219-235829.csv`, 15 min; `inputs-20261220-224055.csv`, 6 min, the matching economy log shows a crew of 2). Whether they are cannot be proven.

### The hunting game
| Session | Length | From the log | Reaction | Response |
|---|---|---|---|---|
| 12-24 19:59 (`economy-20261224-195947`, `inputs-20261224-195832`) | 8 min 15 | First kill about 21 s after landing. First sale **7 min later, 21 credits**. 15 carry actions | "this is the worst": walking, carrying, table, cuts, blood | About ten hours of fixes, checked by scripted key presses |
| 12-25 21:05 (`inputs-20261225-210447`) | 3 min 40 | First kill about 43 s after landing, sale 76 s after that, 23 credits | "This looks okay. Better than previous version." | Bile sac recoloured, then four regions built |
| 12-25 22:19 (`dev/`) | 14 min 17 | See section 5 | Too easy, no excitement, a chore | This review |

- **[F]** Gap from pivot to first human play: about 3 days 20 hours. The first playable hunting build existed on 12-23 at 00:44 (`Builds/Milestones/M1`), **43 hours before anyone played it**.
- **[F]** Scripts: 1,185 input logs exist in total, 940 of them from 12-21 on. Three of those are the sessions above. All economy logs in the main and `editor` folders add up to at least 14.4 hours of run time (a few early ones may be human).
- **[F]** Two people over the internet: never (`first-hour-2026-12-25.md`).
- **[J]** "Chore" is the user's word on 12-19, on 12-20 and now. We answered each time with more systems.
- **[J]** The first feedback of all asked for harder creatures. The pivot replaced those creatures with a harmless one, and the request was lost.

## 4. Did we ever state and test what makes the hunt fun?

**Partly stated, never tested in time.**

- **[F]** `GDD.md` §17 had the right idea. Phase 1 is done when "running and shooting with a friend is fun on its own" in a grey box, estimated at 4 to 6 weeks. Phase 2 is done when "a 3-day cycle on Planet 1 is tense and fun". No record shows either being checked.
- **[F]** `HUNTING.md` §2 describes the 30-second loop as "read the wind, stalk, shoot the right spot, skin". It names the reward (cut grade, rare part). It says nothing about what makes the stalk tense, how often it should fail, or how we would know.
- **[F]** `HUNTING-REVIEW.html` hole 12 (12-21): "Nobody has played it yet... If carrying a body isn't fun, we find out now, not after the Stalker is built."
- **[F]** `BUILD-PLAN.md`, Gate 1: user plays 15 minutes, "is one day fun?"
- **[F]** Same file, Log, 12-21: "User decision: run M1 to M5 straight through with no stops at the gates." Gates 1 to 4 were passed unplayed.
- **[F]** `ROADMAP.md` §13 (12-22) still lists the risk "The loop isn't fun / Nobody has played it", with the remedy "Gate 1 after M1.6, before more is built".
- **[F]** The nearest test, `LoopCommands.Hunt`, counts a **kill as success**: 13 of 13 knife hunts succeeded, average 42 to 46 s for the two full sets. Nobody read that as "impossible to fail".
- **[F]** The economy model's hunting speeds and danger are marked GUESS (`tools/economy/sim.py`).

**[J] Responsibility.** Skipping the gates and "build the whole planet" were the user's calls. The assistant wrote the warning, then built on. The files show no renewed objection (the chat itself is not in them). It also offered feature menus with its own picks preselected, which made "more" easy. Someone new to game development should have been told plainly: stop, play 15 minutes, or this is likely wasted.

## 5. One hunt today, with numbers

### The animal and the player [F]
| | Value | Source |
|---|---|---|
| Kiter health / damage | 60 / **0** ("Never attacks") | `Core/Content.cs` |
| Kiter flee speed | 3.2 x 1.4 = **4.5 m/s** | `Creatures/Creature.Brain.cs:137` |
| Player walk / sprint / crouch | **5.5** / 7.5 / 2.75 m/s | `Player/PlayerMovement.cs:22` |
| Flee duration | 4 to 6 s per flight, then it stops running | `Creature.Brain.cs`, `Execute` |
| Escape by air | 3 to 8 m up for 10 to 20 s, drifting slowly downwind | `Creatures/Brain/KiterBehaviour.cs` |
| Nearest herd | 5 to 9 animals, 55 to 80 m from the ship, in plain sight, every landing | `Creatures/CreatureSpawner.cs` |


### Ways to kill it [F]
- **Any hit on the gas bag kills.** It is always exposed and 0.92 m wide before scaling (`KiterModel.cs:28`, `Creature.Kiter.cs`, `PopBladder`). The cost: it ruins the 40-credit organ, which only 40% of bodies carry.
- **Knife:** 25 x 2.5 = 62.5 on an animal that hasn't noticed you: one stab. This also applies if it is suspicious and you crouch (`Creature.cs:1433`), added after the first playtest.
- **Crossbow:** 34 a bolt, two body hits, 2.2 s reload, 70 m/s, silent.
- **Pistol:** 18 a shot, four body hits, about half a second at its maximum rate.
- **A head shot gives no extra damage.** Damage changes only for weak points, armour and backstabs. The comment "one head or neck hit" (`Content.cs`) is wrong, and the review's "clean head shot is the first skill you learn" does not exist as a damage rule. Head hits only change which organs may burst.

### Threats in Region 1 [F]
By day: two Chameleons (90 health, 20 damage against your 100). At night: three Chameleons and at most one director hunt at a time. The Stalker comes only from day 2, after 18:00 (`StalkerDirector.cs:101`). On day 1 there are about 7 minutes of daylight with almost nothing to fear.

### Where the time went, 12-25 22:19 [F]
Dev start: 20,000 credits, whole store open. Crossbow and pistol bought in the first seconds.
- First kill about 38 s after landing, **including** shopping and the drive.
- First kill to last sale: 446 s. **About 278 s (62%) was unloading, carrying, cutting and selling at the ship.** The other 38% covers driving, loading *and* hunting.
- Second trip: at most 55 s from getting into the buggy to the first body picked up, then **about 250 s** of loading, driving home, cutting and selling.
- Day 1: 9 cut starts, 4 sales, **390 credits against a 250 quota due after three days**. The quota was passed in under six minutes. The economy page expected a first-time player to earn about 150 a day (bought guns explain part of the difference).
- The save shows 20 kills at the start of day 2, so more than half the bodies were probably never sold. Some kills may have come from the test menu.

**Caveat:** stalking time is not logged. The split is reconstructed from interaction times, so 38% is a ceiling for hunting, not a measurement.

### Decisions the player gets [J]
- **Real:** when to go home, whether to buy or save, night or not.
- **Nominal:** wind, crouching, which animal, where to hit. They exist in code, but ignoring them costs little: the prey is slow, stops running within seconds, and has others beside it.
- **Missing:** a reason to choose one animal over another, a chance of losing it for good, danger while aiming, a trade-off that hurts.

### Promise against code
| Promise | Today |
|---|---|
| "Read the wind, stalk, shoot the right spot" (`HUNTING.md`) | Wind and senses work (31 m upwind, 2.7 m downwind in tests), but failing the stalk has no real price |
| "Rare stuff only goes to clean hunters" | Rarity is rolled from the seed; skill only prevents damage |
| Skinning "never a chore", 5 to 8 s | About 10 s planned (`FINISH-PLAN.html`), plus carrying, for every body |
| Creatures "harder to kill" (`PLAN.md`) | Main prey dies to one or two hits |

**[J]** After the first playtest we removed friction from hauling (good) and also from hunting: herd at the door, one-stab kills. The second made the core emptier.

## 6. What is sound, untested, or weight

**Sound base [J], supported by tests [F]:**
- Movement and interaction rules (single E key, one press does one thing).
- Senses, wind, awareness and herd alarm (`Creatures/Brain/`, 2,978 lines): exactly what a tense stalk needs. The tuning and the prey are the problem.
- Buggy, physical bodies and one-press loading, after the 12-25 fixes.
- Day clock, saving, quota, dev menu, logs, build and screenshot tools.
- The ship and crew art, which the user approved.

**Built, but unproven with people:**
- Regions 2-5: "has never been played" (`BUILD-PLAN.md` Log). The dev records show two Bellows kills and nothing else from those regions.
- The Stalker (2,190 lines), vat, lures, bosses, thieves, tow hook, sled, benefits. No log shows a person using them, apart from one look at the vat.
- Co-op with real people, Relay, 3 to 4 players.

**Possibly weight for now [J]:**
- The switched-off plant, scrap and horror code and models.
- 31 store offers, five weapons after the knife and crossbow, licences, five rarity tiers.
- The hours-to-finish economy model: precise answers about a loop nobody enjoys yet.


## 7. Scale against human play [F]

| | Count |
|---|---|
| C# files / lines | 346 / 89,068 (13,532 at the last commit; about 46,000 on 12-22 per `ROADMAP.md`) |
| Of which editor and test code | 43 files / 18,496 lines |
| Creatures | 21 (9 in `Content.cs`, 12 in `Creatures/Species/`) |
| Store offers | 31 |
| FBX models / audio files | 218 / **0** |
| Docs | 30 markdown files, about 94,000 words, plus 5 HTML plans |
| Checks in the M5.1 report | about 390 passed |
| Commits since 12-19 / changed or new paths | **0** / 515 |
| **Human play of the hunting game** | **3 sessions, about 26 minutes** |

**[J]** The tests did real work: they found dozens of true bugs. But they answer "does it work?", and a green report was treated as progress on "is it good?".

**[J]** No sound matters more than we assumed. Stalking depends on hearing the animal, the alarm and your own noise, and we scheduled sound last. All current sound is generated in code.

## 8. What went wrong, in order of weight [J]

1. We never proved the 30-second hunt in a bare test scene before building on it.
2. Play gates were written, then skipped. Warnings in our own documents were not acted on.
3. Feedback was treated as a list of defects to fix, not as evidence about the core.
4. Prey with no threat, no real escape and one-hit kills, with most of the time spent on processing.
5. Breadth was cheap (four regions in about an hour), so breadth won over depth.
6. Theme, art and UI were redone several times before the game underneath was settled.

**Done well:** honest logs and written warnings, close reading of feedback, strong tooling, a pivot towards what the user wanted, and a sensing AI worth keeping.

## 9. What cannot be known from the files

- Exact hunting time per kill, shots fired and misses (not logged).
- Whether the test menu was used in the last session.
- Which early logs were human, and how many hours of work each system took.
- Whether sound, a friend or night play would have changed the verdict.
