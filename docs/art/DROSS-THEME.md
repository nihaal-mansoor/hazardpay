# Dross: theme guide ("Rust Belt Dusk")

**Status:** theme chosen 2026-12-19. Batch 1 approved and in the game (2026-12-19): junk heaps, the Container Yard (gantry crane, fences, sodium lamps), rocks, lamps along the paths and the smelter on the ridge behind Rendering Plant 3. Lighting keyframes follow section 5.
Extends `docs/art/STYLE-GUIDE.md` (cel shading, ink outlines, fixed colour meanings). Where they differ, this file wins for Dross.

## 1. The place
Dross is a moon that used to be a smelting and salvage yard for Tallow & Sons. Ships came here to be broken up, and the metal was melted down in the smelters on the ridge. Then the yard was "paused for restructuring" and the crews never came back. The smelters still smoulder. The dust never settles, so the sun is a dull coin behind an orange haze all day.

**In one line:** a dead industrial yard under a permanent orange sky, where the only clean things are the company's signs.

**Pillars**
1. **Heavy industry, abandoned mid-shift.** Things were left as they were: a crane with a load still hanging, a container half-open, a lunch tin on a girder.
2. **Warm haze, cold shadows.** The air is orange; anything in shadow goes cool and dark. That contrast is the look.
3. **Big shapes first.** Cranes, smelter stacks and ship hulks give the skyline its shape and are how you find your way. Small clutter only sits close to paths.
4. **The brand is the only fresh paint.** Tallow & Sons orange and white is crisp; everything else is faded, rusted or oily.

## 2. Palette
Every asset uses only these colours (plus the fixed meaning colours: cyan weak points, red danger, gold valuable, green OK).

| Role | Name | Hex | Use |
| --- | --- | --- | --- |
| Sky and haze | Haze | `#D98A4E` | Day fog and sky; the horizon glow |
| | Haze Deep | `#8C4A2F` | Dusk fog, distant silhouettes |
| Metal | Rust | `#8E4A2A` | Raw rusted steel, most scrap |
| | Rust Light | `#B8693A` | Rust on edges and tops that catch the light |
| | Oxide Dark | `#4A2B20` | Deep rust, crevices, undersides |
| | Gunmetal | `#3E4347` | Clean-ish machinery, girders |
| | Oil Black | `#1E1C1B` | Tyres, slag, oil stains, shadowed openings |
| Paint (faded) | Yard Yellow | `#C9A23A` | Faded hazard and machinery paint (cranes, loaders) |
| | Yard Teal | `#4F7A78` | Faded container paint (the one cool accent) |
| | Yard Red | `#8F3B33` | Faded container paint |
| Ground | Dust | `#A8764F` | Ground in the light |
| | Dust Shadow | `#6B4A36` | Ground in shadow, tyre tracks |
| | Slag | `#2E2624` | Slag heaps, burnt ground near smelters |
| Light | Sodium | `#FFB347` | Lamps and work lights (warm, glowing) |
| | Smelt Glow | `#FF6A1A` | Molten metal in the smelters (glowing; reads as heat, not loot) |
| Brand | Tallow Orange | `#E8742A` | Company signs, crates, the ship |
| | Company White | `#EDE6DA` | Logo plates, stripes |

**Value rule:** in any shot, the darkest 20% is Oil Black or Oxide Dark, the lightest 10% is haze, lamps or brand white. Everything else sits in the middle. That keeps the haze readable and the outlines visible.

## 3. Shape language
- **Rectangles and heavy cylinders** for industry: containers, tanks, smelter stacks, girders. Slightly oversized and chunky, like toys made of steel.
- **Broken diagonals** for wreckage: snapped girders, tilted hulls, crane arms at angles. Wreckage is the only place lines aren't straight.
- **Bevelled edges everywhere.** Every hard edge gets a small bevel (2 to 4 cm at game scale) so the light and outlines catch it. This is the biggest difference between "premium low-poly" and "grey boxes".
- **Big, medium, small (70 / 20 / 10).** Each asset has one big main shape, a few medium parts and a handful of small details (bolts, handles, vents). Never more than about 10 small details.
- **Wear from shape, not noise:** dents (pushed-in faces), missing panels, bent corners, rust patches as separate colour blocks.

## 4. Materials
One look across everything: flat colour blocks + baked ambient occlusion in the vertex colours + the game's triplanar surface detail (riveted metal, chipped paint, grime) on top. No photo textures.

| Material | Look | Surface type in game |
| --- | --- | --- |
| Rusted steel | Rust with lighter edges and darker undersides | Metal |
| Faded paint | Yard Yellow, Teal or Red, edges worn to Rust | Painted |
| Machinery | Gunmetal with Oil Black joints | Metal |
| Rubber | Oil Black, matte | Grime |
| Slag and ground | Slag / Dust, lumpy faceted | Rock / Ground |
| Brand plates | Tallow Orange and Company White, crisp | Clean |
| Glow | Sodium and Smelt Glow only | (emissive) |

**How the colour is built (per asset, in Blender):**
1. Each part gets a palette colour.
2. Edges that face up get lighter (Rust Light), undersides darker (Oxide Dark): a vertical gradient baked into the vertex colours.
3. Ambient occlusion is baked into the vertex colours, so creases and contact points darken.
4. The game's toon shader turns this into 3 light bands and adds the ink outline.

## 5. Lighting by time of day
| Time | Sky and fog | Sun | Shadows | Mood |
| --- | --- | --- | --- | --- |
| Dawn | Dusty pink-orange, thick fog | Low, weak | Long, soft | Quiet, the yard waking up |
| Day | Haze `#D98A4E`, medium fog | High, dull coin through haze | Short, warm-brown | Hot, dusty, readable |
| Dusk | Haze Deep `#8C4A2F` to red | Low, red | Long, dark | Uneasy: lamps flicker on |
| Night | Blue-black, the smelters glow orange on the ridge | Cold moon | Deep blue | Dangerous: you navigate by sodium lamps and smelter glow |

The smelters on the ridge are always visible as orange glow at night: a landmark you can steer by.

## 6. Landmarks (skyline)
Each site gets one big shape you can see from anywhere:
- **Gantry Crane** (Container Yard): a yellow gantry crane frozen with a container still hanging.
- **Smelter Stacks** (Rendering Plant): three chimneys with a glowing furnace mouth.
- **The Hulk** (Wreck): half a cargo ship, bow pointing at the sky.
- **Bucket Wheel** (Rust Quarry): a giant rusted excavator wheel.
- **Pipe Bridge** (Pipe Field): an elevated pipe rack crossing the valley.
- **The Ribcage** (Ribcage): a huge creature skeleton propped up with scaffolding.

## 7. Asset list
Built in this order. Batch 1 sets the quality bar; nothing goes into the game until you approve the renders.

**Batch 1: the yard kit (quality bar)**
1. Shipping container (closed, open, stacked), with corrugated sides, doors, locking bars and corner castings
2. Oil drums (upright, tipped, crushed) and a drum pallet
3. Tallow & Sons supply crate
4. Sodium lamp post (with glowing head)
5. Scrap heap (big and small)
6. Rusted rocks and slag lumps
7. Gantry crane (hero landmark)
8. Smelter stack with furnace mouth (hero landmark)

**Batch 2: wreckage and machinery:** ship hulk section, bucket wheel, loader truck, girders and I-beams, pipe rack, tyre stacks, generator, fuel tank.

**Batch 3: dressing and interaction props:** doors, switches, valves, lockers, ladders, catwalks, fences, warning signs, cables, lunch tins and other little story props.

## 8. Technical rules (premium low-poly)
- **Triangle budgets:** small props 50 to 400, medium 400 to 1,500, hero landmarks 1,500 to 6,000.
- **Bevels on every hard edge**, then weighted normals, so faces stay flat but edges catch light.
- **Flat shading look, smooth where it matters:** cylinders (drums, pipes) are smooth-shaded around, sharp at the caps.
- **Scale:** 1 Blender unit = 1 metre. The player is 1.8 m; doors are 2.2 m; a container is 6.1 x 2.6 x 2.4 m.
- **Pivots** at the base centre, facing +Z (Unity forward). Exported as FBX to `Assets/_Project/Art/Models/Dross/`.
- **Colliders:** simple upright boxes in Unity, following the no-stuck rules (CLAUDE.md).
- **Source:** every asset is a Python script in `tools/blender/` (re-runnable and editable); `.blend` files are saved next to the renders for hand-tweaking.

## 9. The dread layer (added 2026-12-19, user: "add a little Silent Hill")
Light horror, nothing explicit. Silent Hill's Otherworld is built from rust that reads like old blood, chain-link and grating you can see through, machinery that hums, and fog that hides everything past a few metres. Dross borrows the vocabulary, not the gore:
- **Rust weeping like old blood:** dark red-brown streaks (`Dried` `#4A1812`, `DriedLight` `#6B2416`) run down from roof rails, girders, windows and bolts. Only as streaks and stains, never as pools.
- **See-through barriers:** chain-link fences topped with barbed strands and razor-wire coils; some torn open, with a scrap of cloth snagged on the wire. Grated footwalks and landings.
- **Things that hang:** chains and meat hooks left dangling from the crane, swaying slightly.
- **Machines that never stopped:** the smelter still glows; a big extractor fan in the annex wall.
- **Fog as a wall at dusk:** past about 40 m everything dissolves into the haze; the smelter is a ghost. Sodium lamps make small pools of light you walk between.
- **Left mid-shift:** a container still hanging from the crane, doors open onto darkness, a cab with nobody in it.

## 10. Real-world references used
Assets follow real equipment, then get stylised:
- **Rail-mounted gantry crane:** fixed caged ladders or stairs from the ground to the footwalk, rest landings, guardrails with top rail, mid rail and toe board, an operator cab hung from the trolley, rails and buffers under the bogies. Sources: [OSHA gantry crane access rules (NOAA training)](https://www.labtrain.noaa.gov/osha600/mod12/1234----.htm), [Konecranes footwalk and ladder standards](https://www.konecranes.com/en-us/safety/crane-equipment-safety/footwalks-and-ladder-standards), [Liebherr RMG technical description](https://www-assets.liebherr.com/media/bu-media/lhbu-mcc/downloads-and-brochures/brochures/lcc/liebherr-rmg-technical-description.pdf).
- **ISO 20 ft container:** 6.06 x 2.44 x 2.59 m, corrugated walls, four locking bars (two per door) with cams at both ends turning into keepers, handles with retainers, four hinges per door, corner castings with oval apertures. Source: [HZ Containers door hardware notes](https://hz-containers.com/en/glossary/door-locking-mechanism-door-keeper-cam-keeper/).
- **55-gallon drum:** about 0.57 m wide and 0.88 m tall, two rolling hoops, two bung caps on the lid.
- **Street light:** a tapered pole on a concrete footing with anchor bolts, a rising mast arm and a cobra-head luminaire.
- **Chain-link security fence:** line posts every 3 m, top rail, bottom tension wire, 45-degree extension arms with three barbed strands, concertina razor wire.
- **Silent Hill's Otherworld** (mood only): [Silent Hill Wiki: Otherworld](https://silenthill.fandom.com/wiki/Otherworld), [Dread Central: Nightmares in the Fog](https://www.dreadcentral.com/editorials/444219/silent-hill-alessas-anguish-made-manifest-nightmares-in-the-fog/).

## 11. Review process
1. Claude builds a batch in Blender and renders it: one lineup shot of the batch, close-ups of each asset, and a small diorama with the Dross dusk lighting and ink outlines (close to the in-game look).
2. Renders go to `docs/art/renders/dross/`. You review them and give notes.
3. Approved assets are exported and imported into the game, replacing the code-built versions.

## Batch 2 (2026-12-19, in game)
Script `tools/blender/dross_batch2.py` (same arguments as batch 1; `parts` prints the heaviest parts). 16 models: ship_wreck, render_vat, fuel_tank, cable_spool, floodlight_tower, hazard_sign, concrete_barrier, supply_pod(+_open), skull, tire_stack, girder_stack, wrecked_truck, rendering_plant, ship_lockers, jump_seat. Renders in `renders/dross/batch2/`. Collision in `Art/Models/Dross/colliders_batch2.json` (same footprints as the code-built props they replace). Audit: 0 unresolved coplanar pairs. Over budget like batch 1's heroes: the plant (11.7k tris), vat, truck, girders and floodlight.
