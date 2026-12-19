# Game Design Document

**Title:** Hazard Pay
**Last updated:** 2026-12-19
**Status:** pre-production. All numbers are placeholders for tuning.
**Names:** this document still says "the Company" and "credits". The in-game names are in `docs/NAMES.md`: the Company is **Tallow & Sons**, credits are **scrip**, Scrapyard Moon is **Dross**, Fungal Swamp is **Sallow Mire**.

---

## 1. Overview

A 1 to 4 player co-op, light-horror first-person shooter. The crew are contract hunters for the Company: they fly a ship to hostile planets, hunt alien creatures and haul the remains back to sell. Every run starts with 0 credits and a knife. It ends at the Company's core world with an assault rifle, or with the crew ejected into space for missing a quota.

### Design pillars

Every feature must serve at least one pillar. A feature that serves none is cut.

| Pillar | What it means | Test for a feature |
| --- | --- | --- |
| Zero to something | Every session ends stronger than it started | Does it make progress visible? |
| Greed or getting home | Every trip is a risk-and-reward choice | Does it create a "push on or head back" decision? |
| Guns feel great | Snappy, responsive, Counter-Strike-like movement and shooting | Does it make moving or shooting feel better? |
| Scared together | Horror moments shared with friends | Does it create a story the crew tells afterwards? |

### Inspirations and how this game differs

- **How to Fish:** the climb from nothing, a new weapon at each stage, a boss that gates progress, simple rules.
- **Counter-Strike:** the feel of movement and gunplay.
- **Co-op quota games:** a ship hub, a quota with a deadline, a day cycle.

The game stands apart through: hunting with satisfying gunplay (not scavenging and hiding), a ladder of planets and weapons, boss fights that unlock planets, and its own Company, tone and art.

### Target

| Item | Decision |
| --- | --- |
| Platform | PC, released on Steam |
| Players | 1 to 4, online co-op; one player hosts through Steam |
| Run length | 60 to 90 minutes |
| Tone | Light horror with corporate comedy |
| Engine | Unity 6 (URP) |

---

## 2. Core loops

```mermaid
flowchart TD
    A[Ship: terminal] -->|check quota, buy gear| B[Choose planet<br/>travel costs credits]
    B --> C[Land: ship lands with crew]
    C --> D[Hunt creatures, collect loot]
    D --> E{Backpack full<br/>or danger rising?}
    E -->|keep hunting| D
    E -->|head back| F[Carry loot to ship, sell at terminal]
    F --> G{Stay into the night?}
    G -->|yes: riskier, worth more| D
    G -->|no| H[Ship launches at end of night]
    H --> I{End of 3-day cycle?}
    I -->|no| A
    I -->|yes| J{Quota met?}
    J -->|yes: new, higher quota| A
    J -->|no| K[EJECTED: run ends]
```

| Loop | Length | What happens |
| --- | --- | --- |
| Moment | ~30 seconds | Spot a creature, shoot it, grab its loot |
| Trip | 3 to 6 minutes | Leave the ship, fill the backpack, get back alive |
| Day | 12 to 15 minutes | Several trips; decide whether to stay into the night |
| Quota cycle | 3 days | Earn enough to meet the quota or be ejected |
| Run | 60 to 90 minutes | Climb from Planet 1 to Planet 5 |
| Meta | Across runs | XP from kills unlocks perks, cosmetics and ranks |

The game repeats the "zero to something" climb at two scales: within each planet (weak on arrival, strong by the boss) and across the run.

---

## 3. Ship hub and terminal

The ship is home base: every run starts on board, and every credit is earned at its terminal. The ship lands on the chosen planet with the crew, so players can walk back and sell during the day.

| Area | Purpose |
| --- | --- |
| Terminal | Sell loot, shop, choose a planet, see the quota and days left |
| Cargo hold | Safe storage for unsold loot; capacity can be upgraded |
| Armory locker | Stores weapons the crew isn't carrying |
| Airlock | The way out to the planet, and where a failed crew is ejected |
| Bunk | Ends the day early |

### The terminal

The game's signature screen: a retro computer monitor in the Company's style, used by walking up to it. It holds every menu, so the HUD stays minimal.

- **Sell:** drop loot on the counter; credits count up with sound and animation.
- **Shop:** weapons, ammo, upgrades and boss lures.
- **Navigation:** a star map of unlocked planets and their travel costs.
- **Contract:** the quota, credits paid in, days left.
- **Messages:** cheerful, cold Company messages that carry the comedy.

---

## 4. Planets and progression

Each boss unlocks the next planet's coordinates; credits pay for the trip. Planet 1 is free, so a crew with 0 credits has exactly one place to go.

| # | Planet | Palette | Travel cost | Unlocked by | New weapon in shop | Night danger |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Scrapyard Moon | Rust, orange | Free | Start of run | Knife (starting weapon) | Low |
| 2 | Fungal Swamp | Sickly green, violet | 60 | Planet 1 boss | Pistol | Medium |
| 3 | Hive World | Amber, black | 180 | Planet 2 boss | SMG | High |
| 4 | Glass Canyons | Pale cyan, white | 450 | Planet 3 boss | Sniper rifle | Very high |
| 5 | Company Core | Corporate blue, red | 1,000 | Planet 4 boss | Assault rifle | Extreme |

**Rules**

- **Cleared planets can be revisited** at their lower travel cost: safer, but they pay less.
- **A planet's weapon appears in the shop** the first time the crew lands there.
- **Rising quotas force progress:** by the third quota cycle, Planet 1 no longer pays enough.
- **Each planet is built for its weapon.** The old weapon should feel wrong there; buying the new one is the power spike.

**Win condition:** killing the Planet 5 boss pays off the contract and ends the campaign. Endless mode continues with ever-rising quotas.

---

## 5. Weapons

Each player carries **two weapons at most**, and weapons take backpack slots, so loadout is a real choice.

| Weapon | Planet | Role | Ammo | Strength | Weakness |
| --- | --- | --- | --- | --- | --- |
| Knife | 1 | Melee | None | Free, silent, backstab bonus | Must get close |
| Pistol | 2 | Precision | 12-round magazine | Headshot multiplier, cheap ammo | Low damage per second |
| SMG | 3 | Crowd control | 30-round magazine | High fire rate against swarms | Burns ammo, weak at range |
| Sniper rifle | 4 | Long range | 5-round magazine | One-shots weak points from far away | Slow, poor up close |
| Assault rifle | 5 | All-rounder | 30-round magazine | Strong at every range | Recoil pattern to master |

**Feel targets (Counter-Strike-like):** first shot accurate, learnable recoil patterns, moving while shooting reduces accuracy, crisp hitmarkers and kill sounds, fast weapon swaps.

**Upgrades (money sinks):** damage, magazine size, reload speed, recoil control. **Attachments:** flashlight, then night-vision sight, then a thermal scope for the sniper.

---

## 6. Creatures

### Design card template

Every creature gets a card. The **tell** is the most important field: horror is fair when danger is readable.

| Field | Example: Scuttler (Planet 1) |
| --- | --- |
| Role | Fodder |
| Silhouette | Low and wide, six legs |
| By day | Grazes; flees when shot |
| At night | Hunts in groups of 3 |
| Tell before attacking | Clicking sound, then raises its front legs |
| Weak point | Glowing back sac (2x damage) |
| Loot | Carapace: 1 slot, light, 12 credits |
| Rare variant | Gilded Scuttler: 5% spawn chance, 120 credits |

**Roles:** fodder, runner, ranged, tank, ambusher, swarm.

### Roster (first pass)

| Planet | Creature | Role | Behaviour | Loot size |
| --- | --- | --- | --- | --- |
| 1 Scrapyard Moon | Scuttler | Fodder | Grazes by day, packs at night | 1 slot |
| 1 | Rustback | Tank | Slow, armoured back; weak belly | Two-handed |
| 1 | Pipe Lurker | Ambusher (night only) | Waits in pipes, grabs passers-by | 1 slot |
| 2 Fungal Swamp | Hopper | Runner | Fast, erratic jumps | 1 slot |
| 2 | Spore Spitter | Ranged | Lobs spore clouds that blur vision | 1 slot |
| 2 | Bog Leech | Ambusher (night only) | Hides in shallow water | 1 slot |
| 3 Hive World | Drone | Swarm | Attacks in groups of 6 to 10 | 1 slot (stacks) |
| 3 | Hive Guard | Tank | Shields drones; armoured head | Two-handed |
| 3 | Herald | Caller (night only) | Screams to summon swarms; kill it first | 1 slot |
| 4 Glass Canyons | Glass Grazer | Giant, passive | Huge, harmless unless attacked | Two-handed, heavy |
| 4 | Shard Stalker | Predator | Near-invisible against glass at night | 1 slot |
| 4 | Cliff Wyrm | Ranged | Spits from cliff faces | 1 slot |
| 5 Company Core | Escaped experiments | Mixed elites | Upgraded versions of earlier creatures | Varies |

Every creature has a **rare variant** (2 to 5% chance) worth about 10 times its normal value, signalled by a distinct sound.

---

## 7. Bosses

- **Summoned with a lure** bought at the terminal and placed at the planet's summoning site.
- **Lures only work at night**, so every boss fight happens at the most tense time.
- **2 to 3 phases**, each with a readable tell and a weak point.
- **Reward:** a large credit payout, a trophy that **two players must carry together**, and the next planet's coordinates.
- **Failure:** the lure is used up. The crew can buy another and try again on a later night.

| Planet | Boss | Concept |
| --- | --- | --- |
| 1 | Burrow Mother | Tunnels under the scrapyard; surfaces at weak points |
| 2 | The Bloom | A giant fungal mass that releases spore pods; arena fills with fog |
| 3 | Hive Matriarch | Spawns drone waves; armoured until the Heralds are dead |
| 4 | Prism Titan | A huge crystalline creature; only the sniper can hit its high weak points |
| 5 | Asset 001 | The Company's own creation, and the final twist |

---

## 8. Inventory and carrying

Inventory management is a core skill. Every trip is a decision about space, weight and safety.

*(Updated for v0.2; details and reasoning in `docs/PLAN.md` section 5.)*

- **Hotbar (4 slots, keys 1-4):** weapons and medkits.
- **Bag:** all loot and spare ammo. Items have a **size** (1 or 4 slots) and a **weight**. Bags are upgrades: Company Satchel (6 slots, 12 kg, start), Field Pack (10 slots, 20 kg, 120 cr), Hauler Frame (16 slots, 35 kg, 400 cr).
- **Weight slows movement in stages:** up to 40% of the bag's comfortable weight, no effect; 40 to 100%, speed falls to 75%; over 100% (overloaded), 55% speed, no sprinting, lower jumps, footsteps creatures can hear; over 150%, you can't pick up more.
- **Carcasses:** creatures leave bodies; **hold E** to harvest the loot straight into the bag (faster with the knife; noisy at night).
- **Both hands:** only boss trophies, too big for any bag. You can't fight while carrying one. In co-op, a two-person carry.
- **Dying or being left behind loses everything carried** (weapons are kept). The cargo hold (items dropped inside the ship) is always safe.

**Later options:** spoilage of organic loot (sell fast or use cold storage), a cargo drone, a hauling cart.

---

## 9. Day and night cycle

Night is harder **and** worth more. If it were only harder, players would skip it.

| Phase | Length | What changes |
| --- | --- | --- |
| Dawn | 2 min | Calm, few creatures, safe for scouting |
| Day | 6 to 8 min | Normal creatures and values |
| Dusk | 1 to 2 min | Warning siren, light fades, daytime creatures go to ground |
| Night | 4 to 5 min | Night-only species, aggression up, low visibility, higher value, more rare variants |
| Launch | End of night | Anyone not aboard dies and loses what they carry |

Night gear is a money sink: flashlight, then night vision, then a thermal scope.

---

## 10. Economy and quota

### Quota

- One quota cycle = **3 days**.
- Credits from selling count toward the quota **and** stay spendable. The pressure comes from time, not from splitting money.
- Missing the quota ejects the crew and ends the run.

Quota for cycle *n* (solo):

```
Quota(n) = 200 Ã— 1.9^(n âˆ’ 1)      â†’ 200, 380, 722, 1372, 2606, ...
```

**Co-op scaling:** multiply the quota by 1.0 (1 player), 1.5 (2), 1.9 (3) or 2.3 (4).

### Tuning rules

- Quota, creature values and new-weapon kill speed each roughly **double** per planet. Difficulty feels steady while the numbers climb fast.
- A competent crew meets the quota in about **60% of the available time**. The rest is slack for the boss, mistakes and greed.
- **Every purchase should visibly raise earnings per minute.**

### Credit sinks

| Sink | Example cost (Planet 1 to 5) |
| --- | --- |
| Travel | Free to 1,000 |
| New weapon | 0 (knife), 150, 400, 900, 2,000 |
| Ammo | 1 to 5 per round |
| Personal upgrades (slots, armour, stamina, night vision) | 50 to 1,500 |
| Ship upgrades (cargo hold, cold storage, scanner) | 100 to 2,000 |
| Boss lure | 150, 350, 800, 1,800, 4,000 |

### Planet 1 example values

| Item | Value (credits) |
| --- | --- |
| Scuttler carapace | 12 |
| Rustback shell (two-handed) | 40 |
| Pipe Lurker gland (night) | 35 |
| Gilded Scuttler (rare) | 120 |
| Burrow Mother trophy | 200 |

---

## 11. Co-op, death and revival

- **Credits and the quota are shared** by the crew. Each player has their own inventory.
- **Downed state:** at 0 health a player goes down for 30 seconds. A teammate revives them in 4 seconds.
- **Bleeding out:** the player dies, drops their items, and spectates until the day ends. They respawn on the ship the next day.
- **Whole crew dead:** the day ends early; all carried loot is lost.
- **Left behind at launch:** counts as death.
- **Proximity voice chat:** voices fade with distance. A core horror tool.

---

## 12. XP and meta progression

Credits reset every run; XP never does. This keeps the climb from zero in every run while rewarding time played.

| XP source | Amount |
| --- | --- |
| Creature kill | Scaled by creature difficulty |
| Night kill | +50% |
| Rare variant kill | Ã—5 |
| Boss kill | Large, shared by the whole crew |

- **XP is shared** with teammates within 30 m of a kill, so players cooperate instead of stealing last hits.
- **XP to next level:** `100 Ã— level^1.5` (placeholder).
- **Levels unlock:** small perks (one active per run, e.g. +1 starting slot, faster reload), cosmetics, starting-loadout options, and Company rank titles shown in the lobby.
- **Rule:** meta unlocks are sideways, never big power, or the climb from zero disappears.

---

## 13. Art direction

"Mid graphics" look deliberate when they are consistent.

- **Stylised low-poly models** with flat or simple textures. Cheap to make, easy to source.
- **Lighting, fog and colour do the work**, not detail (URP volumes, fog, emissive weak points).
- **A strict colour palette per planet** (see section 4).
- **Readable silhouettes:** a creature is identifiable by shape in the dark.
- **A corporate identity for the Company:** logo, slogan, cheerful posters inside the grim ship.
- **The terminal** is the signature screen: a retro computer monitor UI.
- **Avoid** the grainy retro-console style, which is strongly tied to similar games.

---

## 14. Audio

Sound is half of horror.

- Creatures are **heard before they're seen**; every attack has a sound tell.
- **Silence** before danger; a rising tone in the dusk siren.
- Satisfying weapon, hitmarker and selling sounds (the reward loop).
- Rare variants have a distinct call.
- Placeholder sounds from Milestone 2; a full audio pass in Phase 5.

---

## 15. UI and UX

- **Minimal HUD:** health, stamina, inventory slots, and a wrist-watch clock. Nothing else.
- **Information in the world** where possible: the quota on a ship monitor, the time on the watch.
- **The terminal** holds every menu (shop, map, selling, contract).
- **Clear feedback** for every important event: hit, kill, pickup, sale, warning siren.

---

## 16. Technical architecture

| Area | Choice |
| --- | --- |
| Engine | Unity 6, Universal Render Pipeline (URP) |
| Language | C# |
| Networking | Netcode for GameObjects (NGO) |
| Transport and lobbies | Steam peer-to-peer via Facepunch.Steamworks and its NGO transport |
| Voice chat | To be decided (Steam voice, Vivox or Dissonance) |
| Input | Unity Input System |
| AI movement | NavMesh (AI Navigation package) |
| Version control | Git + Git LFS, private GitHub repo |

### Authority model

- **The host owns the game state:** credits, quota, day timer, creature health and AI, loot.
- **Clients send requests** (sell this, buy that, pick up this) through RPCs; the host validates and applies.
- **Hit detection is client-side** for responsiveness (the Counter-Strike feel), reported to the host. Acceptable for co-op among friends.

### Data-driven design

All stats live in **ScriptableObjects** (Unity's config assets): `ItemData`, `WeaponData`, `CreatureData`, `PlanetData`, `GameBalance`. Balancing means editing values in the editor, not code.

### Scenes

| Scene | Purpose |
| --- | --- |
| Bootstrap | Starts Steam and networking, loads the main menu |
| MainMenu | Host or join a lobby |
| Ship | The hub, always loaded during a run |
| Planet_01 to Planet_05 | Loaded additively when the ship lands |

---

## 17. Roadmap

Estimates assume 10 to 15 hours a week.

| Phase | Goal | Done when | Estimate |
| --- | --- | --- | --- |
| 0. Setup and learning | Tools installed, Unity basics, a networking tutorial | You can build a small scene without a tutorial | 3 to 5 weeks |
| 1. Feel (M1) | Networked co-op movement and shooting in a grey-box level | Running and shooting with a friend is fun on its own | 4 to 6 weeks |
| 2. One planet (M2) | Ship, terminal, Planet 1, inventory, day/night, quota, ejection | A 3-day cycle on Planet 1 is tense and fun | 6 to 8 weeks |
| 3. Full loop (M3) | Planet map, travel, boss, Planet 2, XP | Playtesters go from Planet 1 to 2 and want more | 4 to 6 weeks |
| 4. Content | All planets, weapons, creatures, bosses; economy tuning | A full run plays start to finish | 3 to 5 months |
| 5. Art, audio, polish | Final art, lighting, sound, voice chat, UI | Ready for outside playtesters | 2 to 4 months |
| 6. Launch | Steam page, 2-planet demo, Next Fest, release | Released | Ongoing |

A playable demo in roughly 6 to 8 months; a full release in roughly 12 to 18 months.

---

## 18. Open questions

- The Company's name.
- Voice chat solution.
- Slots + weight inventory confirmed, or a grid?
- Quota cycle length (3 days) and day length, to tune in Milestone 2.
- Can a boss be retried the same night if a second lure is bought?
- Platforms beyond PC.
