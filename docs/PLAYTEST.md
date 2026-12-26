# Playtest: prototype v0.2 "Hunt & Haul" (single player, Scrapyard Moon)

## How to start

- **Windows build:** `HazardPay/My project/Builds/Windows/HazardPay.exe`
- **In Unity:** open `Assets/_Project/Scenes/Prototype` and press Play.

## What's new since v0.1

- **Picking things up:** no more pixel-perfect aiming. Whatever you're roughly looking at within reach is targeted, highlighted, and labelled (name · value · weight · size). Red text tells you why you can't take it.
- **Carcasses:** creatures leave bodies. **Hold E** to harvest straight into your bag (faster with the knife out). Harvesting at night makes noise.
- **Bag + hotbar:** weapons and medkits on the hotbar (1-4); all loot in the bag. Items take 1 or 4 slots and have weight. **Tab** opens the bag screen. Buy bigger bags at the terminal.
- **Weight:** the heavier your load, the slower you move. Overloaded: no sprint, lower jumps, loud footsteps creatures hear.
- **Combat v2:** armour plates (25% damage), weak points that only open (glow) when a creature rears up to attack or is staggered, attacks that hit where you *were* (sidestep them), stagger, a kick (V), packs that circle and take turns with a crested leader, Rustbacks that charge (and stun themselves on walls), Lurkers that pin you, creatures that hear gunshots and retreat to heal, armoured/frenzied variants on later days, and a boss that burrows under you.
- **Settings** in the pause menu: sensitivity, field of view, volume, invert Y, screen shake, fullscreen, quality.

## Ship stations (v0.3 step 1: one E each)

| Station | Where | What E does |
| --- | --- | --- |
| Launch lever | By the door, right | Hold E: land (in orbit) or launch early (on the planet) |
| Intake Chute | Back wall, left | E: sell everything you carry + everything in the cargo hold |
| Requisitions (store terminal) | Back wall, centre | E: open. Click an item or press its number to buy. Walk away to close. |
| Quota Board | Back wall, top | Nothing to press: quota, day, scrip, what to do next |
| Nav Table | By the door, left | Hold E: travel to Sallow Mire (after the boss) |
| Notice Board | Front wall, left of the door | Nothing to press: the whole loop in six lines |
| Shift Clock | Right wall, by the door | Hold E (landed, before night): wait aboard until the night shift |

Every task's inputs and time are logged to `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Hazard Pay\PlaytestLogs\`, so after you play I can report how many presses each task really took.

## Controls

| Key | Action |
| --- | --- |
| WASD / Mouse | Move / look |
| Space / C / Shift | Jump / crouch / sprint |
| Left click | Attack |
| Q | Heal (uses a medkit from your bag) |
| V | Kick (shoves small creatures, frees you from a grab) |
| R | Reload |
| E | Interact. **Hold E** to harvest a carcass. **Mash E** when pinned |
| Tab | Bag screen (click an item, G to drop it) |
| G | Drop selected hotbar item or what's in your hands. **Hold G**: drop all loot |
| 1-4, mouse wheel | Hotbar |
| F | Flashlight (once bought) |
| Esc | Pause menu and Settings |

## Test keys

| Key | Effect |
| --- | --- |
| F5 | Skip to the next time of day |
| F6 | +100 credits (counts toward the quota) |
| F7 | God mode on/off |
| F8 | Spawn a rare Gilded Scuttler nearby |
| F9 | Free Boss Lure |

## Checklist

- [ ] Harvest a few carcasses: is targeting easy now, even looking down at your feet?
- [ ] Fill the Satchel: feel the slowdown; get overloaded once (watch the load bar)
- [ ] Open the bag (Tab), drop something, sort; buy the Field Pack
- [ ] Knife a Scuttler from behind (backstab); hit its chest glow when it rears up
- [ ] Sidestep a Scuttler lunge; fight a pack (kill the crested leader first)
- [ ] Shoot a Rustback's front armour (sparks), then make it charge into a scrap pile and hit its belly
- [ ] Get pinned by a Pipe Lurker at night: mash E, then try kicking (V) instead
- [ ] Fire the pistol near calm creatures and watch them react to the noise
- [ ] Beat the Burrow Mother: stay mobile when the ring appears; shoot the three sacs on her back
- [ ] Try the Settings menu

## Questions to answer

1. Is picking up and harvesting effortless now?
2. Is the bag a real decision (what to carry, when to head back), or just annoying?
3. Are creatures harder to kill in an *interesting* way? Which fight was best, which felt unfair?
4. Can you read when a creature is about to attack, and dodge it?
5. Is the weight slowdown too strong, too weak, or right?
6. Anything confusing? Any bugs (what you did, what happened)?

## Known limits

- Single player only. Co-op networking is the next milestone (v0.3).
- One planet; travelling to Planet 2 ends the prototype.
- Grey-box art, generated placeholder sounds, basic on-screen UI.
- The pistol is sold on Planet 1 so there's shooting to test (in the full design it arrives on Planet 2).
- Days are about 8 minutes (the full design is about 15).

## Test plan: look pass + steps 1-4 (2026-12-19)
Play a full run (3 days). Things to look out for:

1. **The look:** surfaces have texture (container panels and rust streaks, ground, rock, creature hide). Every sign is on a plate, painted on a surface, or on a screen, with no floating text. The ship has engine pods, wings, cockpit windows; inside, ribs, beams, lights, seats, a cargo net.
2. **Sites:** walk into each site and check the name banner. Container Yard, Rust Quarry and the Wreck are close; Pipe Field and Rendering Plant 3 are far; the Ribcage is in the middle.
3. **Creature rules:**
   - Harvest a carcass near Scuttlers: they should come for it.
   - Walk up to a grazing Rustback by day: it should rear up as a warning. Back off and it calms; stay and it charges.
   - At night in the Pipe Field, crouch-walk (C) past the pipe ends, then sprint past: Lurkers should only wake when you're loud.
   - A Siphon will try to steal from your bag. Kill it to get your loot back.
4. **Salvage:** coils, gauges, batteries, tallow bricks lying at the sites; the Flight Recorder at the Wreck.
5. **Inside Rendering Plant 3:** E on the plant's door. It's dark, so buy the Helmet Lamp. The layout changes every landing; the Rendering Ledger is in the deepest room. Find the EXIT before 04:00.
6. **Pacing:** stand around quietly and something should find you. Carry loot by day and a Siphon shows up. At night, the run back to the ship with loot should get tense.
7. **Conditions:** the forecast shows on the Quota Board and the lever (dust storm, calm or eclipse from day 2).
8. **Night from the ship:** the Shift Clock (hold E) skips to the night shift.

Tell me what felt fun, what felt like a chore, and anything that looked broken.

## Test plan: feel, atmosphere and interactions (2026-12-19, late)
Solo first, then co-op (see COOP.md). Things to look out for:

1. **Landing and launch:** after pulling the lever, an outside shot shows the ship dropping through the haze on its engines and thumping down; launching shows it climbing away. Space/E/Esc skips. In co-op each of you sees it.
2. **Night:** no glowing outline "wireframe", moonlit shapes readable, dust doesn't glow like stars. Press F for the helmet lamp (everyone has one now): a soft beam with dust drifting in it. Creature eyes show as points in the fog before the bodies do. Distant calls now and then (outside, at night).
3. **Hits:** sparks off armour, dark spray off flesh, glowing splashes off weak points; creatures flinch away from where you hit them and collapse with a thud and a last twitch. Pistol: muzzle flash, smoke, brass casings bouncing, the slide kicking back.
4. **Your body:** your shadow walks with you; landing from a jump dips the view; walking sways gently; the weapon breathes when you stand still.
5. **Inside the plant:** red emergency light. The main breaker (lobby, right wall) brings the lights up, but everything inside hears it. Blast doors slide (creatures shove them open). Pipe rooms jet scalding steam until you hold E on the red valve. Staff lockers sometimes hold loot. Notes on desks: tap E to read, E again to put down.
6. **Outside:** clawed tracks lead out from creature haunts; field cases with notes at the wreck, skulls and the plant; embers and smoke from the smelter; steam cracks in front of it.
7. **New models:** the wreck, plant building, vats, supply pods, skull, floodlights, signs, barriers, fuel tanks, cable spools, a wrecked truck, tyre stacks, girder piles; ship lockers and jump seats.
8. **Co-op specifics:** doors, valves, the breaker and lockers should match on both screens; locker loot appears once for the whole crew.
