# Hazard Pay: polish plan (art direction and the passes to a professional look)

*2026-12-20. The user's goals: a unique art style where everything matches; the game should stop feeling amateurish. Sound comes last (user decision). Each pass ends with side-by-side screenshots and the scans, and a build.*

---

## 1. Why it reads as amateur today

1. **Mixed fidelity.** Blender-made props (bevelled, worn, AO-baked) stand next to code-built boxes:
   - the ship interior and the plant's walls and furniture;
   - loot shown as coloured cubes, so the inventory icons are cubes too;
   - creatures built from primitives;
   - a flat first-person knife and blocky hands.

   The eye reads the worst asset in view, not the best.
2. **No art direction holds the image together.** Toon bands, ink lines and the posters' print style each exist, but the world doesn't look like it belongs to the posters. Uniform orange fog flattens everything into one brown value. There is no sky.
3. **A flat world.** The map is a plane with props scattered on it. It has no ridges, pits, rims or views, so the sites don't sit in a landscape.
4. **Stiff motion.** Creatures move by procedural IK only. First person has a swing and a recoil, nothing else. Crewmates slide.
5. **Weightless moments.** Few effects, no sense of arrival when you land, and a weak first minute.
6. **Sound** (last, by user decision): everything is generated in code.

## 2. Art direction: "Company Print" (proposed; the look pass shows it next to two alternatives)

**The idea.** Dross is seen through Tallow & Sons' own printed material, the way Mr. Wick's posters are printed:
- ink outlines and flat colour fields;
- shadows printed as **halftone dots**;
- a limited palette per time of day;
- paper grain;
- a hint of ink misregistration at the edges of the frame.

The horror comes from what the cheerful print shows: tallow, teeth, the dark. It connects the UI (the Resident Evil-style restraint), the posters and the world into one identity no other game has.

**Pillars**
1. **Print, not paint.** Light is shown as up to three flat tones. The darkest tone becomes a halftone dot screen, fine and only in the shadow band, never on faces of UI or text. Ink lines only darken (existing rule).
2. **Limited palette by time of day.**

   | Time of day | Base | Accent | Shadow ink |
   | --- | --- | --- | --- |
   | Day | Dust ochre | Company teal and safety yellow | Burnt umber |
   | Dusk | Rust orange | Sodium amber | Violet-brown |
   | Night | Blue-grey | Sodium amber pools and the teal of the company's lights | Near-black blue |
   | Plant | Sodium / red emergency / cold blue by tier (already decided) | | |

3. **Value first.** Every frame needs a clear foreground / mid / back separation:
   - fog is height-based (low in the ground hollows, thinner up high), not a flat wall;
   - silhouettes against the sky must read.
4. **Wax glows.** Tallow is the one soft material in a hard-edged world. It gets a warm subsurface-style glow (vertex-colour driven, not a texture). It makes the vats, candles and Mr. Wick the brightest things in a dark scene.
5. **One fidelity.** Everything you see is either a Blender model in the house style (bevels, worn edges, baked AO, vertex colours) or a flat print decal. No code-built boxes in view.
6. **Shape language.**
   - Company things are rounded, cheerful and bolted.
   - Creatures are chitin plates, hooks and asymmetry.
   - Ruins are bent, sagging and waxed.

**Alternatives the look pass will also show:**
- **A "Rust Belt Dusk, refined":** today's look done properly (sky, height fog, contrast, AO), no halftone.
- **C "Tallow Noir":** high-contrast chiaroscuro. Near-black shadows, warm wax and lamp pools, heavy vignette; the most horror, the least daylight readability.

The user picks one, and it becomes the style for every following pass.

## 3. The passes

Each pass has an owner, its files, and when it's done.

### Pass 1: Look (sky, fog, lighting, grade, ambient occlusion, plus the three style options)
**What:**
- a sky dome (gradient, dull sun disc, layered dust clouds, stars and a moon at night);
- height fog with distance tint;
- ambient occlusion (URP SSAO);
- rim light on creatures and items;
- a colour grade per time of day;
- the "Company Print" shader features (halftone shadow band, paper grain, misregistration) as a style option next to A and C, on the existing F10 art-style switch;
- wax glow for tallow surfaces.

**Done when:**
- Side-by-side screenshots of A / B / C at the same 8 views:
  - ship interior and ramp;
  - the Yard at noon;
  - the Quarry at dusk;
  - the Pipe Field at night with the lamp;
  - the plant Tier 1 and Tier 3;
  - a creature close-up;
  - the menu.
- No performance drop over 15%.
- The night rules still hold.
- **The user picks a style.**

### Pass 2: The house-style models replace the code-built ones
**What:**
- Import the approved Combat Knife, Service Pistol and contractor:
  - first-person viewmodels and hands;
  - world pickups;
  - crewmates and bodies, with the import notes in CLAUDE.md.
- Model every item (loot, gilded variants, salvage, tools, ammo, the boss trophy, the new plant items) as a world model, which also makes the inventory icons real.
- Replace the code-built ship interior and the plant's room kit (walls, doors, stairs, catwalks, furniture) with modular Blender kits.

**Done when:**
- No code-built box is visible in normal play.
- Inventory icons show real items.
- The scans are clean.
- Tri budgets are kept.

### Pass 3: Terrain
**What:** a sculpted heightmap:
- the crater rim around the lure pad;
- a sunken quarry pit;
- ridges and spoil heaps around the edge;
- gullies along the Pipe Field outflow;
- a rise for the plant, so it looms.

Sites and road corridors stay flat pads that blend into the slopes, so every placement and the plant door still work. The road and ground mask drape over the terrain. There are views from rises toward landmarks. The navmesh covers slopes, and the ship lands on a flat pad.

**Done when:**
- StuckScan shows 0 snags.
- Every site is reachable by creatures and players.
- Screenshots from 5 rises show a landscape, not a plane.

### Pass 4: Creatures remodelled and animated
**What:** the Scuttler, Rustback, Pipe Lurker, Siphon and the Burrow Mother as Blender models in the chosen style, rigged, with clips:
- idle, walk, run, alert, tell, attack, hurt (directional), stagger, death, plus each species' special (Rustback stamp, Lurker lunge from flat, Siphon snatch, Mother burrow).

An Animator drives them, with the AI state feeding parameters. Foot IK is kept for the ground. Gilded and armoured variants come by vertex colour and attachments. Weak points stay readable.

**Done when:**
- Every AI state has a matching clip.
- All creature tests still pass.
- Silhouettes read at 30 m at night.

### Pass 5: Effects and the first minutes
**Effects:**
- impact sparks / ichor / dust by surface;
- muzzle smoke;
- Rustback charge dust;
- wax drips and steam;
- flare smoke;
- creature blood decals that fade;
- the burrowing boss's dirt eruption.

**First minutes:**
- Mr. Wick's induction on the ship's screen (the first time only);
- the doors opening onto the dusk with a reveal shot;
- a better landing shot;
- the first night's arrival moment.

**Done when:** a new player's first 3 minutes have no dead time and nothing reads as placeholder.

### Pass 6 (last): Sound
**What:**
- Recorded sound effects from free CC0 libraries (downloaded directly, no accounts, licences in `docs/ASSET-LICENSES.md`):
  - layered weapons;
  - surface footsteps;
  - creature voices per state;
  - ambience beds per site and tier.
- Reverb zones in the plant.
- Music stings: landing, nightfall, 03:00, boss, launch.
- PA voice processing.

## 4. More improvements after these passes

- **Co-op testing with two real players** (untested today): hunt warnings, shared plant layout, items dropped on death, floodlights, voice.
- **Performance budget and settings:** frame time per area, LODs for the big models, the Video tab's quality presets actually changing costs.
- **Accessibility:** colourblind check of the red/blue map and the vitals; subtitles for every PA and creature cue; hold-to-toggle options.
- **Planet 2 (Sallow Mire),** which the store ladder already expects: its weapon (SMG), creatures, facility type and story.
- **Meta progression:** what the persistent XP ranks unlock (store items by rank, cosmetic suits, Mr. Wick's titles for you).
- **Telemetry for tuning:** the economy log exists; add a death log (where, by what) to tune the AI and the plant.
- **Steam readiness (later):** achievements, invites, a store page look.

## 5. How the work is split (token budget: the cheapest model that fits)

| Pass | Agent | Model |
| --- | --- | --- |
| 1 Look | shader / lighting look-dev, 3 style options | Opus (art direction judgment) |
| 2 Models | Blender items + kits, Unity import of weapons, contractor, items | Sonnet |
| 3 Terrain | heightmap, flat pads, navmesh | Sonnet |
| 4 Creatures | Blender rig + clips, Animator hookup | Sonnet for models, Opus for the AI/animation hookup if needed |
| 5 Effects and first minutes | particles, decals, cinematic | Sonnet |
| 6 Sound | sourcing + mixing | Sonnet |

Passes 1, 2 and 3 run in parallel; they don't touch the same files. Passes 4 and 5 wait for the style pick, so the new models match it.
