# Hazard Pay: development plan

**Last updated:** 2026-12-19
**Where we are:** v0.2 "Hunt & Haul" is built (2026-12-19) and waiting for playtest feedback (`docs/PLAYTEST.md`). All the section 9 decisions were taken as recommended. After feedback and tuning: co-op (v0.3).

---

## 1. Playtest feedback on v0.1

| Area | Feedback | Cause | Fix in v0.2 |
| --- | --- | --- | --- |
| Picking up loot | Very difficult | A thin ray from the exact screen centre must hit a 35 cm cube that bounces and rolls | Wider, smarter detection; loot harvested from the body; clear highlight (section 4) |
| Inventory | Every pickup should go into a bag | Big items go to "both hands", not the backpack | A bag for all loot, with size and weight (section 5) |
| Weight | Each object should slow you | Weight exists, but the effect is mild and hard to see | Clear weight curve and HUD meter (section 5) |
| Combat | The most interesting part; creatures should be harder to kill | Creatures only walk at you and swing | Combat v2: armour, dodgeable attacks, stagger, senses, tactics (section 6) |
| Overall | "I see my vision coming to life" | The core loop works | Keep the loop; refine the parts above |

---

## 2. How games are made (and where we are)

Studios and indie developers broadly follow the same stages. The names vary, so treat them as guideposts, not rules ([Unity Learn](https://learn.unity.com/tutorial/the-stages-of-game-development), [GameMaker](https://gamemaker.io/de/blog/stages-of-game-development), [Game Dev Foundry](https://rikukat.github.io/game-dev-foundry/StagesOfGameDevelopment.html)).

| Stage | Goal | Hazard Pay |
| --- | --- | --- |
| Concept | The idea, pillars, target player | Done: GDD |
| Pre-production / prototype | Prove the core loop is fun, quickly and roughly | **Here.** v0.1 done; v0.2 refines it |
| Vertical slice | One small part of the game at near-final quality: proof of the whole | Planet 1 in co-op, with real art and audio |
| Production (alpha) | All features and content in, unpolished | Planets 2 to 5, weapons, creatures, bosses |
| Beta | Content complete: fix bugs, balance, performance | External playtests, Steam demo |
| Release and post-release | Launch, patch, update | Steam |

### Three rules we follow

1. **Design, build, playtest, repeat.** Get a playable version in front of players as early as possible, watch what they do (not just what they say), and change the design ([Game Developer: iterative design](https://www.gamedeveloper.com/design/iterative-design-why-playtesting-matters), [Wayline: rapid iteration](https://www.wayline.io/blog/rapid-iteration-effective-feedback-loops-game-design)). Small regular playtests beat one big one at the end.
2. **Add multiplayer early.** Converting a finished single-player game to co-op is expensive: every system that assumed one player becomes a bug hunt ([Bugnet](https://bugnet.io/blog/how-to-implement-local-co-op-without-doubling-your-bugs), [Unity: LEGO Voyagers](https://gw-stg.hexagon.unity.com/blog/light-brick-studio-lego-voyagers), [Photon: Dino Party](https://blog.photonengine.com/dino-party-multiplayer-development/)). So co-op comes **right after v0.2**, before any more content.
3. **One system at a time, fully.** Finish and test a system before starting the next, so problems stay small.

---

## 3. Roadmap

| Version | Name | Goal | Done when |
| --- | --- | --- | --- |
| v0.1 | Core loop prototype | The whole loop works, single player | Done (2026-12-19) |
| v0.2 | Hunt & Haul | Interaction, bag, weight, combat v2, settings | Done (2026-12-19) |
| **v0.3** | **Look, Feel & Flow** | Art style, real characters, creatures and animation, sound, UI, minimal-click flow, loop improvements (`docs/LOOK-AND-FEEL.md`) | It looks, sounds and flows like a real game; routine tasks take 1 input |
| v0.4 | Co-op foundation | 2 to 4 players over Steam: everything works networked | Two friends finish a 3-day cycle together |
| v0.5 | Alpha | Planets 2 to 5, all weapons, creatures, bosses, meta progression | A full run plays start to finish |
| v0.6 | Beta + demo | Balance, performance, bugs, Steam page and demo | Strangers finish the demo and wishlist |
| v1.0 | Launch | Release on Steam | Released |

---

## 4. Object detection and interaction (v0.2)

**Goal:** you never fight the controls to pick something up.

### 4.1 Detection
Common approach in first-person games: a camera-centred sweep that collects candidates, then picks the best one rather than the first hit ([Unity Discussions](https://discussions.unity.com/t/raycasting-for-interactables/920097), [Sphere Raycasting](https://github.com/ALee1303/Sphere-Raycasting), [Unity docs: SphereCast](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/physics/spherecast.md)).

- **Wider aim:** find every interactable within 3.5 m inside a cone in front of you.
- **Best target:** score each one by how close it is to the crosshair and how near it is. The best one wins, so you don't need pixel-perfect aim.
- **Line of sight:** ignore things behind walls.
- **Sticky target:** keep the current target unless another is clearly better, so the prompt doesn't flicker.

### 4.2 Clear feedback
- **Highlight:** the target glows or pulses.
- **Label:** name, value, weight and size, e.g. `Scuttler Carapace · 12 cr · 1.0 kg · 1 slot`.
- **Fit check:** the label turns red with the reason if it won't fit ("Bag full", "Too heavy").

### 4.3 Harvesting instead of tiny drops
When a creature dies, **its body stays.** A body is big and easy to aim at.
- **Hold E** on the body to harvest it (1 to 2 seconds; quicker with the knife equipped). The parts go **straight into your bag**.
- Harvesting is a **risk moment**: you can't shoot while doing it, and at night other creatures hear you.
- Bodies fade after 2 minutes, so you can't hoard them.
- Things that do lie on the ground (dropped items) stop bouncing and rolling. They drop and settle.
- **Ammo and small pickups** are pulled in automatically when you walk over them.

### 4.4 Other interactions
- **E** use: terminal, door, summoning site.
- **Hold E** harvest, or pick up a heavy item.
- **G** drop the selected item. **Hold G** to drop everything you're carrying from the bag.
- **Inside the ship: "Deposit all loot"** at the cargo hold in one press.

---

## 5. Bag, inventory and weight (v0.2)

Practitioners describe the trade-offs between the three common systems ([Game Developer: inventory management](https://gamedeveloper.com/design/inventory-management-sucks-), [Game Developer: Unexplored 2](https://www.gamedeveloper.com/game-platforms/never-enough-space-redesigning-the-inventory-system-for-unexplored-2), [gamedev.net](https://gamedev.net/forums/topic/669150-inventory-management-grid-vs-list/5234955/)):
- **Grids** reward spatial puzzles but add micromanagement.
- **Weight** adds realism and pressure but is harder to balance.
- **Plain slots** are simple but feel arbitrary.

A common middle ground is slots that limit space plus a weight layer that affects speed and stamina rather than blocking pickups ([itch.io discussion](https://itch.io/post/8612266)). That suits a game where every trip is "how much do I carry back?".

### 5.1 Recommended design: hotbar + bag

| Part | Holds | Keys |
| --- | --- | --- |
| **Hotbar** (4 slots) | Weapons and tools: knife, pistol, flashlight, medkits | 1 to 4, mouse wheel |
| **Bag** (slots + weight) | All loot and spare ammo | Tab opens the bag screen |

- Every pickup goes into the bag. **Items have a size**: small 1 slot, medium 2, large 4. That way a Rustback Shell takes real space.
- **Bags are upgrades** bought at the terminal:

| Bag | Slots | Comfortable weight | Price |
| --- | --- | --- | --- |
| Company Satchel (start) | 6 | 12 kg | Free |
| Field Pack | 10 | 20 kg | 120 cr |
| Hauler Frame | 16 | 35 kg | 400 cr |

### 5.2 Weight and movement

| Load (share of the bag's comfortable weight) | Speed | Other effects |
| --- | --- | --- |
| 0 to 40% | 100% | None |
| 40 to 100% | Falls steadily to 75% | Stamina drains faster |
| 100 to 150% (overloaded) | 55% | No sprinting, lower jumps, loud footsteps (creatures hear you) |
| Over 150% | Can't pick up more | — |

- **HUD:** a weight bar with these zones marked, plus the current speed percentage.
- **The decision every trip:** one more kill, or walk back slow?

### 5.3 Bag screen (Tab)
- A grid of what you carry: each item's size, weight and value, with totals.
- Click to select, **G** or drag out to drop, "Sort" button.
- **The game does not pause** while it's open: managing your bag in the field is a risk.

### 5.4 Open question: the boss trophy
The trophy could stay the one **two-person carry** (a co-op moment: one carries, one guards), or simply be a large bag item. Recommendation: two-person carry, once co-op exists.

---

## 6. Combat v2: creatures that are harder to kill (v0.2)

Good enemy design comes from **clear warnings** (gestures, colour, sound) that come early enough to react to, and silhouettes you can read from a distance ([Game Developer: enemy attacks and telegraphing](https://gamedeveloper.com/design/enemy-attacks-and-telegraphing), [Game Developer: Dark Souls 3 attack anatomy](https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3), [Game Developer: ARPG readability](https://www.gamedeveloper.com/game-platforms/designing-for-difficulty-readability-in-arpgs)). One warning: if creatures die before their warning finishes, the warning is pointless. So creatures need to be **harder to kill quickly**, not just have more health.

### 6.1 Systems every creature uses

| System | What it does | Why it's more challenging |
| --- | --- | --- |
| **Hit zones** | Armour (25% damage, sparks and a clink), body (100%), weak point (250%) | Where you hit matters more than how often |
| **Weak points that open and close** | Weak points are exposed only during an attack wind-up or a stagger | You must stand your ground and time your shot |
| **Dodgeable attacks** | Attacks aim where you were when the warning started. Strafe or jump to make them miss | Uses the Counter-Strike movement; skill beats health |
| **Attack types** | Lunge (sidestep), slam (back off), spit (strafe), grab (break free) | Each needs a different answer |
| **Stagger** | Enough damage in a short time staggers a creature for 1.5 s, exposing the weak point and allowing a backstab | Rewards focused, accurate fire |
| **Senses** | Sight cone plus hearing. Gunshots draw creatures within 40 m; the knife is silent | Choice between loud and fast, or quiet and slow |
| **Tactics** | Packs circle and flank; creatures back off and come again; wounded creatures flee and heal if not finished | Fights move around; you can't stand still |
| **Hit reactions** | Flinch, goo splash, limping at low health | You can read how hurt a creature is without a health bar |
| **Difficulty by day** | Later days and cycles add armoured or frenzied variants | Difficulty keeps pace with your gear |

**One new player tool: a kick (V).** It shoves small creatures back and briefly stuns them. It gives you an answer when cornered, and makes the knife a real option.

### 6.2 Planet 1 creatures, redesigned

| Creature | Behaviour | Attacks (and the warning) | How to beat it |
| --- | --- | --- | --- |
| **Scuttler** (pack fodder) | Zig-zags in; packs of 3 circle; one baits while the others flank; flees if the pack leader dies | **Lunge:** clicks and rears up for 0.4 s, then leaps where you stood | Sidestep the lunge, then hit the back sac it exposes while rearing. Kill the leader to scatter the pack |
| **Rustback** (tank) | Slow, front armour plates; turns to face you | **Charge:** paws the ground and roars for 1 s, then charges in a straight line. **Tail swipe** if you're behind it | Dodge the charge. If it hits a wall or scrap pile it's stunned for 2 s with its belly exposed |
| **Pipe Lurker** (ambusher, night) | Hides in pipes and lunges when you pass. Retreats into a pipe to heal when hurt | **Grab:** a hiss, then it pins you (screen shakes) and drains health | Mash E to break free, or a teammate shoots it off. Kill it before it gets back to the pipe |
| **Burrow Mother** (boss) | Burrows underground (invulnerable) and resurfaces under you | **Tremor:** dust and a rumble ring show where she'll come up. **Slam:** a ground-shaking area attack | Three glowing sacs on her back; destroy them one at a time. Phase 2: she calls Scuttler waves |

### 6.3 Combat feel
- **Sounds:** a distinct sound for each hit zone (armour clink, body thud, weak-point crack).
- **Feedback:** hit flinch and screen shake on big hits. The hitmarker colour shows what you hit.
- **Kill moment:** a short slow-down on boss kills only.

---

## 7. The basics checklist

Everything a finished game needs, and when it comes.

### 7.1 Project basics (do now)
- [ ] **Version control:** first Git commit now, then commit after every working change, with an off-site backup (a private GitHub repo).
- [ ] **Bug list:** `docs/BUGS.md` (move to GitHub Issues later).
- [ ] **Changelog:** `docs/CHANGELOG.md`: what changed in each build.
- [ ] **Playtest log:** feedback per version (`docs/PLAYTEST.md`).
- [ ] **Data in assets:** move item, weapon and creature stats from code into ScriptableObject assets so you can tune them in the Inspector.

### 7.2 Game basics
| Basic | When |
| --- | --- |
| Settings menu: mouse sensitivity, field of view, invert Y, volume (master, effects, music), graphics quality, resolution, fullscreen | v0.2 |
| Key rebinding | v0.4 |
| Main menu (play, host or join, settings, quit) | v0.3 (needed for co-op) |
| Pause menu | Done (v0.1) |
| HUD | Done; reworked in v0.2 for the bag and weight |
| Saving: settings and XP (done); run save and resume | v0.5 |
| Tutorial and first-time hints | v0.4 |
| Audio: real sound effects, ambience, music, 3D creature sounds | Basics in v0.2, full pass in v0.4 |
| Accessibility: subtitles for important sounds, colour-blind-safe weak points, screen-shake toggle | v0.4 |
| Performance target: steady 60 fps or more on a mid-range PC | Checked every milestone |
| Crash and error logs collected from playtesters | v0.3 |

### 7.3 Art and content basics
- [ ] **Art style guide** (from GDD section 13): colour palette per planet, silhouettes, materials (v0.4).
- [ ] **Asset sourcing:** licensed packs plus our own; keep a license list (v0.4).
- [ ] **Naming and folder conventions** in `Assets/_Project` (now).

### 7.4 Release basics
- [ ] Check the name "Hazard Pay" isn't taken on Steam or trademarked (before v0.4).
- [ ] Steam developer account and store page, early for wishlists (v0.4).
- [ ] Trailer and screenshots (v0.4 to v0.6).
- [ ] Public demo and Steam Next Fest (v0.6).

---

## 8. v0.2 build order

Each step is built, tested by me through the bridge, then handed to you to play.

- [x] **Interaction v2:** cone detection, highlight, labels, fit check (section 4.1, 4.2).
- [x] **Harvesting:** bodies stay; hold E to harvest into the bag (section 4.3).
- [x] **Bag and hotbar:** sizes, weight, speed curve, HUD weight bar, bag upgrades (section 5).
- [x] **Bag screen (Tab):** slot strip, item list, drop, sort (section 5.3).
- [x] **Combat systems:** hit zones, opening weak points, dodgeable attacks, stagger, kick (section 6.1).
- [x] **Creature redesigns:** Scuttler, Rustback, Pipe Lurker, Burrow Mother (section 6.2).
- [x] **Senses and tactics:** sight and hearing, packs circling, retreat and heal, variants (section 6.1).
- [x] **Settings menu** (section 7.2).
- [x] **First Git commit** (v0.1).
- [ ] **Playtest v0.2** with the checklist; tune; then start co-op (v0.3).

**Found and fixed while building v0.2:** the camera sits inside the player's own collision capsule, so rays aimed downward (interaction, shooting) were hitting the player's body. This was the main cause of "picking up is very difficult" in v0.1. The player now sits on the "Ignore Raycast" layer.

---

## 9. Decisions needed

| # | Question | Recommendation |
| --- | --- | --- |
| 1 | Hotbar for weapons and tools + bag for loot, or everything in one bag? | Hotbar + bag |
| 2 | Bodies stay and are harvested with a hold of E, or loot drops as items (made easier to pick up)? | Harvest bodies |
| 3 | Item sizes (1, 2 or 4 slots) plus weight, or plain slots plus weight? | Sizes plus weight |
| 4 | Boss trophy: two-person carry in co-op, or a normal large bag item? | Two-person carry |
| 5 | Add a kick (V)? | Yes |
| 6 | Make the first Git commit now? | Yes |

---

## Sources
- [Unity Learn: The Stages of Game Development](https://learn.unity.com/tutorial/the-stages-of-game-development)
- [GameMaker: The Seven Stages of Game Development](https://gamemaker.io/de/blog/stages-of-game-development)
- [Game Dev Foundry: Stages of Game Development](https://rikukat.github.io/game-dev-foundry/StagesOfGameDevelopment.html)
- [Game Developer: Iterative design, why playtesting matters](https://www.gamedeveloper.com/design/iterative-design-why-playtesting-matters)
- [Wayline: Rapid iteration and feedback loops](https://www.wayline.io/blog/rapid-iteration-effective-feedback-loops-game-design)
- [Bugnet: Local co-op without doubling your bugs](https://bugnet.io/blog/how-to-implement-local-co-op-without-doubling-your-bugs)
- [Unity: Light Brick Studio, LEGO Voyagers](https://gw-stg.hexagon.unity.com/blog/light-brick-studio-lego-voyagers)
- [Photon: Dino Party multiplayer development](https://blog.photonengine.com/dino-party-multiplayer-development/)
- [Unity Discussions: Raycasting for interactables](https://discussions.unity.com/t/raycasting-for-interactables/920097)
- [GitHub: Sphere Raycasting](https://github.com/ALee1303/Sphere-Raycasting)
- [Unity docs: Physics.SphereCast](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/physics/spherecast.md)
- [Game Developer: Inventory management sucks](https://gamedeveloper.com/design/inventory-management-sucks-)
- [Game Developer: Redesigning the inventory for Unexplored 2](https://www.gamedeveloper.com/game-platforms/never-enough-space-redesigning-the-inventory-system-for-unexplored-2)
- [gamedev.net: Inventory management, grid vs list](https://gamedev.net/forums/topic/669150-inventory-management-grid-vs-list/5234955/)
- [itch.io: inventory discussion](https://itch.io/post/8612266)
- [Game Developer: Enemy attacks and telegraphing](https://gamedeveloper.com/design/enemy-attacks-and-telegraphing)
- [Game Developer: Anatomy of an enemy attack in Dark Souls 3](https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3)
- [Game Developer: Designing for difficulty readability in ARPGs](https://www.gamedeveloper.com/game-platforms/designing-for-difficulty-readability-in-arpgs)
