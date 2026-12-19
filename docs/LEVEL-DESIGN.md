# Hazard Pay: level and encounter design (research + proposal)

**Status:** proposal, 2026-12-19. Written after playtest feedback: "hard to find enough enemies; the level is random; I walk to one end, kill, walk to the other end; it feels bland, like a chore."

## 1. What's wrong with Dross right now
1. **No destinations.** 60 junk heaps and creatures are scattered evenly over a 176 m square. Every direction looks the same, so there's no reason to go anywhere in particular.
2. **Long empty walks.** Creatures are spread thin, so most of the time is spent walking with nothing happening.
3. **Every creature asks the same thing of you:** walk up, dodge, hit the glow. Nothing to read, plan or exploit.
4. **Only one kind of loot:** carcasses. No surprise, no "what's in there?".
5. **The day has one tension curve** (night, then launch). Nothing builds and releases inside a trip.

## 2. How other games solve this (research notes)

| Game | What it does | What we take from it |
| --- | --- | --- |
| **Lethal Company** | Short outdoor walk from the ship to one **facility entrance**; inside, a dense, dark interior procedurally built from a fixed pool of room tiles, so it's new every time but always readable. Danger depends on the moon and the weather. ([layouts](https://www.switchbladegaming.com/co-op-games/lethal-company-facility-layouts/), [Wikipedia](https://en.wikipedia.org/wiki/Lethal_Company)) | A clear **destination** and a dense "inside" where the risk and the loot are. Variety from tiles and conditions, not from a random scatter. |
| **Lethal Company monsters** | Each monster has **one readable rule**: the Coil-Head moves only when nobody looks at it; the Hoarding Bug is harmless until you steal from its hoard; the Bracken stalks you. ([GamesRadar](https://gamesradar.com/lethal-company-enemies), [Dot Esports](https://dotesports.com/indies/news/all-monsters-in-lethal-company-and-how-to-deal-with-them)) | Give every creature a **signature rule** you learn and play around, not just more health. |
| **Hunt: Showdown** | The map is a set of **compounds** (dense buildings) separated by open land. **Clues** inside compounds narrow down where the boss lair is. Exploration is open; the boss fight is tightly designed. ([fan wiki](https://huntshowdown.fandom.com/wiki/Maps), [dev diary](https://www.dualshockers.com/hunt-showdown-level-design-dev-diary/)) | Named **sites** worth visiting, and **clues** that point you to the big target. |
| **Monster Hunter: World** | **Track, hunt, carve, craft.** Tracks fill a gauge until your scoutflies lead you to the monster. Players praise the anticipation; critics say it gets tiring when it's too simple. ([guide](https://www.gamepressure.com/monster-hunter-world/tracking-a-monster/z5a776), [PC Gamer](https://pcgamer.com/games/action/why-did-monster-hunter-wilds-dedicate-so-much-effort-to-its-environments-only-to-completely-drop-the-actual-hunting-from-monster-hunter)) | Finding the prey should be part of the fun, but short. |
| **Deep Rock Galactic** | Drop in, a **main objective plus an optional one**, swarms on timers, then a dramatic **extraction** with a countdown. The cave's shape sets the difficulty. ([wiki](https://deeprockgalactic.wiki.gg/wiki/Mission), [PC Gamer](https://www.pcgamer.com/deep-rock-galactic-is-basically-starship-troopers-but-with-space-miner-dwarves)) | Every landing gets **goals**, and the run home is the climax. |
| **Left 4 Dead's AI Director** | Pacing cycles through **build-up, peak, relax**. It spawns based on how the players are doing, not from a fixed list. ([Valve GDC talk](https://cdn.fastly.steamstatic.com/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf), [Valve wiki](https://developer.valvesoftware.com/wiki/L4D2_Director_Scripts)) | A **director** that sends creatures *to* the action, and gives you quiet moments to harvest. |
| **Open-world level design** | **Landmarks** ("weenies") visible from afar pull you toward them; Ghost of Tsushima aimed for something of interest about every **30 seconds**; keep 2-3 points of interest in view. ([Game Developer](https://gamedeveloper.com/design/a-taxonomy-of-weenies-the-landmarks-that-define-i-ghost-of-tsushima-i-), [MY.GAMES](https://medium.com/my-games-company/how-to-make-an-exciting-open-world-the-pois-diversity-rule-90de6d748eac)) | Each site has a silhouette you can see from the ship, and no walk is longer than about 30 seconds without something happening. |
| **Pacing** | Constant combat is a slog; build tension, release it before it overwhelms, at every scale. ([Game Developer](https://gamedeveloper.com/design/the-art-and-science-of-pacing-and-sequencing-combat-encounters), [Kotaku](https://kotaku.com/game-combat-is-great-when-it-gives-you-time-to-rest-1785947318)) | Fights, then a quiet harvest, then a tense haul home. |
| **Melee feel** | Attacks have **wind-up, strike, recovery**; follow-through sells momentum; a brief **hit stop** sells impact. In first person the wind-up is easy to lose. ([Game Developer](https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3), [PC Gamer on Avowed](https://www.pcgamer.com/games/rpg/if-youve-been-worried-about-avowed-not-looking-punchy-enough-obsidians-combat-designer-has-a-hitstop-animation-superpower-that-might-reassure-you)) | Done: the knife now winds up, slashes across the screen and freezes briefly on a hit. |

## 3. Proposal: Dross as hunting grounds
Keep what makes us different (hunting, weak points, harvesting, the weapon ladder), but give the planet a **shape**.

### 3.1 Sites instead of scatter
Replace the even scatter with **5 named sites** around the landing zone, each 40-70 m from the ship (about 15-25 seconds of running), each with its own landmark, creature, loot and risk. The space between them stays open with small things to find (a supply pod, a dead contractor, tracks).

| Site | Landmark (seen from the ship) | Who lives there | Loot | Risk |
| --- | --- | --- | --- | --- |
| **Container Yard** | Stacked shipping containers, a crane | Scuttler nests (packs) | Carapaces, eggs | Low-medium |
| **Rust Quarry** | A pit with a broken excavator | Rustbacks grazing on scrap | Rustback shells (heavy) | Medium |
| **Pipe Field** | Giant pipes, a steaming vent | Pipe Lurkers (at night) | Lurker glands | High at night |
| **The Wreck** | The crashed contractor ship | Scavengers | Dead crew's gear, scrap, a **clue** | Low |
| **The Rendering Plant** | Tall chimneys, floodlights | Everything that got inside | The best salvage | High: it's the "dungeon" |
| **Burrow Crater** | A ring of standing stones | The Burrow Mother (summoned) | Trophy | Boss |

### 3.2 One "inside" place: the Rendering Plant
A derelict Tallow & Sons plant, entered through one big door. Inside: dark corridors, vats, catwalks, built from **room tiles** that shuffle every day (Lethal Company's lesson). Dense creatures, salvage loot (valuable scrap that isn't a carcass), and narrow spaces where the knife matters more than the pistol. This is where the big money and the big risk are. It's on-theme too: you're inside the factory that renders what you hunt.

### 3.3 Every creature gets one rule
| Creature | Signature rule | How you play it |
| --- | --- | --- |
| **Scuttler** | **Scavenger:** packs come to carcasses. Harvesting makes noise and smell. | Clear the area or harvest fast; the pack leader's death scatters them. |
| **Rustback** | **Territorial grazer:** passive while eating scrap, charges anyone who gets between it and its heap or makes loud noise nearby. | Pick your moment; flank it; or leave it alone. |
| **Pipe Lurker** | **Listens:** wakes up to footsteps and sprinting near pipes; crouch-walking past keeps it asleep. | Sneak or fight on your terms. |
| **NEW: Siphon** | **Thief:** small and fast, it snatches loot (from carcasses, your dropped items, even the cargo hold) and runs for its burrow. | Chase it down; kill it and it drops everything it stole. |
| **Burrow Mother** | **Tremors:** clues (tracks, tremors, egg shells) at the sites point to where the lure works best. | Follow the clues, prepare, summon. |

### 3.4 ~~Contracts~~ (rejected by the user, 2026-12-19: no daily contracts)
The Quota Board posts **2-3 contracts** each morning, e.g. "Bring back 2 Rustback shells (+60 scrip)", "A Gilded Scuttler was seen in the Container Yard", "Recover the black box from the Wreck". They point you at sites and give the day a goal (DRG's main objective plus an optional one).

### 3.5 A director instead of a fixed spawn list
Creatures live at their sites and refill over time, so there's always something to hunt. A simple director watches what you're doing: quiet while you harvest, a build-up when you carry a lot of loot, a peak on the run home at night, then calm. Nothing waits to be walked to across empty ground.

### 3.6 Conditions per day
One random condition per day changes the risk: **Dust storm** (short sight lines, more ambushes), **Eclipse** (night all day, hazard pay all day), **Calm** (fewer creatures, lower pay). Shown on the Quota Board before you land.

## 4. Order of work (suggested)
1. **Sites layout** + landmarks + compressed distances + creatures that live at sites and refill. **Done 2026-12-19** (see section 6).
2. **Creature rules** (scavenger, territorial, listening) + the **Siphon** + salvage loot.
3. ~~Contracts~~ (rejected).
4. **The Rendering Plant** interior from room tiles.
5. **Director** pacing and **day conditions**.

## 5. Done in this pass
- **Knife:** a real blade profile (spine, curved belly, tip), a slash with wind-up, strike and follow-through that alternates direction, the hit lands mid-swing, and a short hit stop with a camera kick.
- **Night from the ship:** the **Shift Clock** by the door. Hold E to wait aboard until the night shift (skips to 20:00, HAZARD PAY on). The cost is the daylight hours you didn't hunt.

## 6. Step 1 built: Dross sites (2026-12-19)
| Site | Distance from ship | Landmark / night beacon | Day residents | Night residents |
| --- | --- | --- | --- | --- |
| Container Yard | 53 m | Crane, amber | Scuttler pack + 2 | Hunting pack + 2 |
| Rust Quarry | 52 m | Excavator, orange | 3 Rustbacks (grazing heaps) | 2 Rustbacks + 2 hunting Scuttlers |
| The Wreck | 51 m | Crashed ship, blue flash | 2 Scuttlers | Hunting pack |
| The Ribcage | 61 m | Giant skeleton | 2 Scuttlers | - |
| Pipe Field | 92 m | Leaning tower, red | 2 Scuttlers | 4 Lurkers in the pipes + hunting pack |
| Rendering Plant 3 | 99 m | Chimneys, white strobes | Rustback + Scuttler pack | Hunting pack + 2 Lurkers |
| Burrow Crater | 112 m | Standing stones | - (boss, summoned) | - |
| Open ground | - | - | 2 roamers | Hunting pack |

- About 20 creatures by day, about 27 at night (cap 30). A cleared site refills one unit every 25 s by day, 14 s at night, never within 20 m of you.
- At nightfall the calm day residents leave (unless they're near you) and the night residents move in.
- Residents wander inside their site. Walking into a site shows its name and one line.
- The random scatter is down to 16 cover heaps between sites; the path from the ship to the crater stays clear.
- StuckScan after: 0 level snags (a render vat pipe gap was found and closed).
- Test commands: `SiteList`, `GoToSite <name>`.

## 7. Step 2 built: creature rules, the Siphon, salvage (2026-12-19)
- **Scuttler (scavenger):** cutting open a carcass gives off a scent every second (30 m): Scuttlers come to it and are ready to fight for it. Idle ones drift to fresh carcasses nearby.
- **Rustback (territorial):** by day it ignores you until you come within 9 m; then it rears up and paws (2.2 s warning). Back off past 12 m and it calms down; stay within 8.5 m and it charges. Gunfire within 18 m sets it off at once.
- **Pipe Lurker (listens):** it wakes to footsteps: 2.2 m crouching, 3 m standing still, 7 m walking, 12 m sprinting. Gunshots within about 24 m wake it too.
- **Siphon (thief):** see docs/art/CREATURES.md.
- **Salvage:** each landing, the sites get fresh salvage on the ground: Copper Coils and Gauge Clusters (Container Yard), Gauge Clusters and Battery Packs (Rust Quarry), the Flight Recorder (90 scrip) and Battery Packs (the Wreck), Copper Coils (Pipe Field), Tallow Bricks (Rendering Plant). Loot now has shapes (shells, blobs, canisters, coils, banded bricks).

## 8. Step 3 built: inside Rendering Plant 3 (2026-12-19)
- **Getting in:** the plant's front door (STAFF ENTRANCE). Tap E to go in; the EXIT door in the lobby takes you back out. If you're still inside at 04:00, the ship leaves without you.
- **Layout:** a 4 x 4 grid of 12 m rooms, rebuilt every landing as a random maze with a few extra openings. Hazard-striped doorways, with yellow floor lines through them.
- **Rooms:** Lobby (exit, company welcome sign), Storage (shelves and crates; salvage), Office (desks, lockers, posters), Vat Hall (a rendering vat, a glowing tallow spill; Lurkers lurk), Conveyor (a belt carrying tallow bricks), Pipe room (big pipes along the walls), and the **Nest**: the deepest room, red-lit, Scuttler eggs, and the **Rendering Ledger** (120 scrip).
- **Dark:** no sun and little ambient light inside. Each room has a lamp (some flicker), so the Helmet Lamp is worth buying.
- **Residents:** day: a Scuttler pack, a Siphon, a Rustback. Night: 3 Lurkers waiting in vat halls and pipe rooms, a hunting pack and 2 more Scuttlers. Salvage: coils, gauges, batteries, tallow bricks.
- StuckScan inside (`StuckScan "1500 interior"`): 0 level snags. Test commands: `UseStation plant|exit`, `GoToRoom <type>`.

## 9. Step 4 built: pacing director and day conditions (2026-12-19)
- **Director** (`Creatures/Director.cs`): tracks intensity (damage taken, kills, creatures fighting you within 25 m) and cycles Build-up, Peak (intensity over 0.8, at least 8 s) and Relax (30 s; sites don't refill). During build-up:
  - quiet for 55 s by day or 35 s at night: a pack is sent toward you from behind (prey by day, hunters at night);
  - carrying 50+ scrip of loot by day: a Siphon catches the scent (every 2 min at most);
  - the haul home at night (60+ scrip, within 70 m of the ship): a hunting pack (every 100 s at most).
- **Day conditions** (`Core/Conditions.cs`): forecast rolled on reaching orbit, shown on the Quota Board, the launch lever and the HUD. Day 1 is always clear.

| Condition | Chance | Effect |
| --- | --- | --- |
| Clear | 50% | - |
| Dust storm | 20% | Fog x5, creatures see 55% as far, loot +20% |
| Calm | 20% | 55% of the residents, loot -15% |
| Eclipse | 10% | Night light, night residents and HAZARD PAY all day |
