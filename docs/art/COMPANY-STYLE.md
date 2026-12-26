# Company style (TVA-inspired): the Due Diligence and its crew

*2026-12-20. Proposal for approval. These are renders only: nothing is exported to Unity yet.*

**Round 2 (same day).** The user's verdict on round 1: "the ship looks like a restaurant on rockets, not an actual space ship. Colour palette is good, and the objects are decent and look old-school futuristic."

So round 2 changes two things:
- **The ship's shape and layout are now a cargo hauler (dropship).** The palette, materials, stations and props, the interior dressing and the crew all stay.
- **The crew's faces are hidden** behind a full-face helmet, at the user's request.

The round 1 building variants are kept for reference in `docs/art/renders/company/_v1_building/`.

## The idea

Everything Tallow & Sons owns looks like **mid-century corporate design put on a working spacecraft**. That covers the ship, the crew uniform, the stations, Mr. Wick and the posters.

- The inspiration is the TVA in *Loki*. Its designer called it "Mad Men meets Blade Runner": American mid-century modernism and civic Brutalism, cheerful surfaces and patterns, and analog tech.
- **Dross is the opposite:** a dark, desaturated rust world with flat near-black shapes (Tallow Noir).
- The ship and its crew are the only warm, saturated, orderly things in that world. **We are out of place in a strange world, hunting.**

This is inspiration only. The style uses no TVA logo, no hourglass, no TVA names and no clock-faced mascot. The brand is Tallow & Sons, the T&S mark and Mr. Wick.

## Rules

1. **Shapes.**
   - **Vehicles read as vehicles.** They need a direction (nose and tail), a rounded tapering hull, engines on pylons, landing gear, and a cockpit at the nose. Never a flat roof, a porch, billboards, or a boxy plan.
   - Interiors are mid-century offices inside a fuselage: vertical walls, chamfered ceiling corners, and walnut ribs every 1.4 to 2.8 m.
   - Edges are bevelled. Keep the low-poly cel-shaded house style: bevels, worn edges, baked AO in the vertex colours, and readable silhouettes.
2. **Materials.** Each material has one job.
   - **Cream** (the upper hull, upper walls, collars, the helmet shell).
   - **Warm-grey concrete tones** (the lower hull, plinths, legs; the darkest on the belly).
   - **Walnut:** panelling, consoles, ribs and frames.
   - **Brass:** trims, rails, the canopy frames, tubes, the lever and lamp housings. Never a large surface.
   - **Bakelite:** knobs, keys and engine bells.
   - **Terrazzo tiles:** floors.
   - **The patterned carpet runner:** rust ground, mustard border, teal diamonds and burnt-orange discs, running ramp to bridge.
3. **The three bands.**
   - Mustard, burnt orange and rust red always appear together as horizontal stripes. They are the company livery.
   - **On the ship:** along the hull under the brass split rail, nose to tail, and across the rear face. Also round the nacelles and across the ramp.
   - **On interior walls:** above the walnut panelling.
4. **Light.**
   - Station light is **CRT amber** (screens, nixies, indicator lamps). Teal is the second indicator colour.
   - Room light is warm white (round ceiling lights, brass sconces).
   - Outside, the ship shows these lights:
     - a warm ramp flood and landing lights;
     - amber running lights;
     - an amber beacon on the dorsal fin;
     - red and green wing-tip lamps;
     - dull glowing engine throats.
   - Glowing parts use vertex alpha 0.
5. **Typography.** World text uses only two fonts:
   - **Saira Stencil One** for the hull name, station plates, split-flap tiles and nixie digits;
   - **Special Elite** for papers, memos, small print and CRT text in the renders.
   - Open question: keep VT323 on in-game screens, or switch to Special Elite.
6. **Company vs world.** Anything in company colours belongs to us.
   - The world never uses mustard, the three bands, brass or walnut.
   - The company never uses Dross ink-black or rust grime.
   - The ship has no horror dressing except the scratched Mr. Wick sticker by the ramp (the "airlock", World Bible 4.1). There are no handprints and no tally marks.

## Palette

The sheet is `docs/art/renders/company/palette/palette_sheet.png`. The values are in `tools/blender/company/company.py` (`CORE`, `EXTRA`, `CREW`).

| Swatch | Hex | Role |
| --- | --- | --- |
| Mustard | #C8962E | Company colour 1: livery band, crew coverall A, the Requisitions desk, fin leading edge |
| Burnt orange | #C4622D | Company colour 2: livery band, the dorsal fin, "DUE DILIGENCE", the Intake hatch |
| Rust red | #8E3B26 | Company colour 3: third band, carpet ground, the lever knob |
| Walnut | #5A3A24 | Panelling, ribs, consoles, sills, notice board frame |
| Cream | #E3D3B0 | Upper hull, nacelles, upper walls, collars and piping, the helmet shell |
| Olive | #6E6A3A | Lockers, cargo matting and net |
| Teal | #2F6E6A | The cool accent: nozzle rings, intake cones, bridge carpet, carpet diamonds, Mr. Wick's tie |
| CRT amber | #F2A93B | Screens and indicators, beacon, running lights |
| Concrete | #8A8478 | Lower hull, rear face, landing gear, belly (darker) |
| Brass | #B08D57 | Split rail, canopy frames, trunnions, struts, fittings, tubes, lever |

- **Crew (co-op) coveralls:** Mustard #C8962E, Burnt orange #C4622D, Teal #3B847E and Cream #DCCBA4.
- **World (not company):** Ground #3B2C26, Dust #4A372E, Rock #2A201C, Ink #120D0C, Sky #2B1C1C.

## The ship: a company cargo hauler

The hull is lofted from rounded-square sections (superellipse n = 4). It is a stubby, heavy 1950s-60s space-age hauler about 21 m long, 12.5 m wide across the hull, and 19.5 m across the nacelles.

- **Nose:** a multi-pane brass-framed canopy wraps the nose (the bridge), over a grey chin. A brass sensor probe and two landing lights sit at the front.
- **Hull:**
  - The upper hull is cream and the lower hull warm grey, with a dark belly.
  - A brass rail runs along the split, with the three company bands under it from nose to tail.
  - Raised ribs run round the belly and the roof.
  - "DUE DILIGENCE" in burnt-orange stencil and "T&S CONTRACT VESSEL 7" sit on both sides, with the T&S mark forward of them.
- **Wings and nacelles:**
  - Stub wings carry the two VTOL nacelles: cream torpedoes with the three bands, a brass intake with a teal cone, a teal nozzle ring and small fins. Red and green lamps sit at the wing tips.
  - The pods turn nozzle-down for the descent, round brass trunnions at the wing tips. `hauler_landing` shows the ship hovering 4 m up with the pods vertical.
- **Tail:**
  - A burnt-orange dorsal fin with a mustard leading edge carries **Mr. Wick as a small livery decal** on both sides, and the amber beacon on top.
  - Two fixed main engines sit either side of the tail.
  - On the roof: radiator blocks, a sensor dish and antennas.
- **Rear:** the big cargo **ramp**. It is 4.2 m wide, with brass treads and mustard edges, and the bands, the T&S mark and "CREW 7" on its outer face. It lowers to a 20° slope.
  - The rear face is in livery: cream above the brass rail, the three bands below, and a brass frame round the opening.
- **Landing gear:** four legs with belly bays, oleo struts, knee braces and round pads.

The 100 m dusk check (`ctx_silhouette_100m`) reads as a spacecraft: nose canopy, fin, a pod on a wing, legs.

## Interior layout (follows the hull)

All positions are ship-local metres, in Blender axes: x right, y forward to the nose, z up. **Unity = (x, z, y)**. The origin is the landing-pad centre at ground level. The floor top is z = 1.20.

You walk up the ramp into the cargo hold, through the main cabin, and forward to the bridge.

| Zone | Extent | Height | Doorways |
| --- | --- | --- | --- |
| Cargo hold | x ±5.0, y -8.75 .. -2.7 | walls 3.06 m, ceiling 3.46 m (z 4.66) | ramp opening x ±2.0, z 1.2 .. 4.26 |
| Aft bulkhead | y -2.7 .. -2.5 | | doorway x ±1.5 (3.0 wide), 2.86 high |
| Main cabin | x ±5.0, y -2.5 .. 4.4 | as the hold | |
| Forward bulkhead | y 4.4 .. 4.6 | | doorway x ±1.3 (2.6 wide), 2.86 high |
| Bridge | y 4.6 .. 9.4, x ±4.8 tapering to ±2.6 at the console | ceiling 3.38 m to y 6.4, then the canopy rises over the front | |

The bridge window sills are 1.3 m above the floor at y 6.4 and 0.95 m at y 9.4.

| Item | Position (x, y, z) | Facing / notes |
| --- | --- | --- |
| Cargo ramp (`CargoRamp`) | hinge (0, -9.15, 1.20), axis x | Closed 0°, lowered +110° about x (20°), foot at (0, -12.44, 0) |
| Intake (pneumatic tubes, `DepositChute`) | (-4.42, -5.20, 1.16) | Yaw -90: hatch faces +x. Tubes rise to the ceiling at z 4.66 |
| Mr. Wick statue | (-3.10, -7.80, 1.20) | Faces -y, greeting the ramp |
| Cargo bay (mustard frame, olive matting, cargo net on the right wall) | x 1.7 .. 4.85, y -8.5 .. -3.2 | Crates inside |
| Scratched airlock sticker | (2.40, -8.749, 2.41) | On the rear wall, right of the ramp opening |
| Requisitions terminal | (-3.36, -2.00, 1.16) | Faces +y (cabin side of the aft bulkhead, left of the door) |
| Quota Board | (-3.36, -2.44, 3.61) | Faces +y, above Requisitions |
| Shift Clock | (3.36, -2.42, 1.16) | Yaw -90: faces +y (aft bulkhead, right of the door) |
| Crew lockers (7) | (4.72, 0.95, 1.205) | Fronts face -x, y -1.68 .. 3.58 |
| Jump seats (3) | left wall x -5.0, y 0.60 / 1.35 / 2.10 | Seats at z ≈ 1.6 |
| Notice Board | (-3.27, 4.355, 3.16), scale 0.85 | Faces -y (forward bulkhead, left of the bridge door) |
| Posters | welcome (-5.0, -7.7), quota (-5.0, 1.35), safety (3.0, 4.40), launch (3.0, 4.60) | Scale 1.3 |
| Launch lever | pedestal (0, 8.20, 1.16), handle pivot (0, 8.20, 2.16) | LAUNCH plate faces -y (pulled while facing the canopy) |
| Nav table (brass orrery) | (-2.10, 6.00, 1.16) | |
| Captain's chair | (2.10, 7.10, 1.20) | Faces +y |
| Front console (gauges, toggles, nav CRT) | x ±2.3, y 8.85 .. 9.34 | Under the canopy |
| Suggested spawn point | (2.0, -0.5, 1.25) | In the cabin |

**Exterior attachments:**

| Item | Position | Notes |
| --- | --- | --- |
| `EnginePod_L` / `EnginePod_R` roots | (∓8.75, -5.0, 1.40) | Nacelle axis at (∓8.75, -5.0, 2.95). Same local conventions as today: axis 1.55 above the root along y, nozzle at local -y 1.95. The pivot rule in `ShipCinematic.SetPodTilt` is unchanged |
| Main engine bells | (±4.05, -9.1, 3.25) | Facing -y |
| Beacon | (0, -8.6, 7.1) | |
| Landing-gear pads | (±2.95, 7.2) and (±4.95, -6.6) | |

**Overall bounds:** x ±9.8 (nacelles), y -9.3 (tail; -12.44 with the ramp down) to 12.0 (probe), z 0 to 7.4 (beacon).

**Rules for the import:**
- Station props between 0.35 and 1.1 m tall keep the game's own solid colliders, as today (the lever pedestal is 1.0 m; the console is 1.08 m).
- New consoles get boxes that are either 1.1 m or taller, or under 0.35 m.
- Doorways are at least 2.6 m wide, and the ceilings are 3.46 m.

## The crew (contractor) and first-person arms

The crew renders are in `docs/art/renders/company/crew/` and the arms in `.../arms/`.

- **The uniform:** a mid-century camp-collar coverall in the tint colour. It has:
  - a cream collar, placket and piping, and brass buttons;
  - piped pockets, knee patches, turn-ups and knit cuffs;
  - leather belt, straps and satchel;
  - a brass T&S badge and a CONTRACTOR name tape;
  - leather gloves and boots, and a brass watch.
- **Head (round 2, no face):** a full-face retro helmet.
  - A rounded cream shell with a brim and crest.
  - A smoked amber visor in a brass rim.
  - A brass lamp housing.
  - A tinted crown stripe in the crew colour (the `Head_suit` mesh), so the four colours stay distinct.
- **Alternative:** a respirator mask plus goggles, via `build_crew(head="mask")`. It is rendered but not the default, because it reads as a gas-mask horror character.
- **Rig:** the 11 joint segments match `CrewModel.cs`. The coverall and the helmet stripe are neutral-grey `_suit` meshes, so the game tints them per crew member. The model is 9,703 triangles.
- **Colourways:** mustard (default), burnt orange, and teal. The four co-op tints are mustard, burnt orange, teal and cream. The night and 20 m renders show they stay readable against the dark world.
- **First-person arms:** sleeve, knit cuff, leather glove and watch, with a knife hold and a separate pistol hold. No helmet is visible in first person.

## Open choices for the user

1. Approve the hauler shape. Things that could still change are the canopy pane count, the fin height, and whether the main engines stay or go.
2. The default crew colour: mustard (recommended). Also, whether crew colour 4 is cream or olive.
3. The helmet: visor (recommended) or the respirator.
4. Screen font: keep VT323 on the in-game CRTs, or switch to Special Elite to match the renders.
5. Should the nav table's brass orrery replace the hologram?

## Notes for the import pass (after approval)

- **Glyph triangles:** text-heavy models (the notice board, the Requisitions screen, the posters) are heavy with Special Elite glyphs. The terminal is 15k triangles and the board 32k. In the game the board's sheet and the screens stay code text.
- **Ship models:** the hull is about 10k triangles, each pod about 1.1k, the ramp about 0.9k, and the canopy glass is its own model.
- **Colliders:** the hull and pods need new colliders. That means the floor deck at 1.2 m, the ramp as an inclined box (20°), the walls and bulkheads, and a pod box per nacelle.
- **Pistol hold:** it is a separate right-arm model, so the game swaps the whole arm mesh per hold.

## Scripts and renders

Scripts are in `tools/blender/company/`:

| Script | What it builds |
| --- | --- |
| `company.py` | Shared palette, helpers, moods and the Dross set |
| `ship_hauler.py` | The ship (hull, pods, ramp, canopy, interior) |
| `ship_company.py` | Round 1 buildings; also the shared station and prop builders the hauler uses |
| `crew_company.py` | The contractor |
| `arms_company.py` | The first-person arms |
| `context_company.py` | The Dross context shots |
| `palette_sheet.py` | The palette sheet |

Run them headless:

```
blender -b -P tools/blender/company/ship_hauler.py -- [noao] [only=exterior,interior]
blender -b -P tools/blender/company/crew_company.py -- [noao] [only=crew_hero,...]
blender -b -P tools/blender/company/arms_company.py -- [noao]
blender -b -P tools/blender/company/context_company.py -- [noao]
blender -b -P tools/blender/company/palette_sheet.py
```

Renders (1600 x 900) are in `docs/art/renders/company/`, with an `_overview.png` sheet in each folder. `exterior/`, `interior/` and `context/` are the hauler; `stations/` holds the station close-ups (unchanged); `crew/`, `arms/` and `palette/` complete the set. Every model audits at 0 unresolved coplanar overlaps.

## In the game (imported 2026-12-20)

Export: `blender -b -P tools/blender/company/ship_hauler.py -- export`, `crew_company.py -- export`, `arms_company.py -- export` write FBX to `Assets/_Project/Art/Models/Company/` and the collision boxes to `colliders_company.json` (`WorldPalette.modelColliders4`). Then `exec HazardPay.EditorTools.ModelImport.Reimport` and `exec HazardPay.EditorTools.PrototypeBuilder.AssignModelsInScene`. In export mode `company.GAME` drops glow and Special Elite glyph meshes: screens, the Quota Board, the Shift Clock digits, the Notice Board sheets and the nav CRT are code text (VT323 / Special Elite via `ScreenText` / `Paint`).

Models: `hauler_hull` (all collision), `hauler_floor/walls/bridge/bridge_frame/glass`, `hauler_pod` (spawned twice as `EnginePod`), `hauler_ramp` (`CargoRamp`), stations `hauler_terminal/chute/quota/clock/lockers/seats/noticeboard/crates/lever/lever_handle/navtable`, `hauler_wick`, `hauler_poster_*`, `hauler_sticker`, crew `crew_<Joint>` (11 segments + tintable `_suit`), arms `co_fparm_r/l` (knife hold, medkit, carry) and `co_fparm_r_pistol/l_pistol` (built round the pistol, attached with the gun's own offset and scale).

Unity placement (ship-local, Unity = (x, y up, z toward the nose); the ship root is turned 180 degrees so the ramp faces the world): floor top 1.2, station origins at y 1.16.

| Station | Unity local position | Yaw |
| --- | --- | --- |
| Requisitions (`Terminal`) | (-3.36, 1.16, -2.0) | 0 |
| Quota Board (`ContractMonitor`) | (-3.36, 3.61, -2.44) | 0 |
| Shift Clock (`ShiftClock`, 4 nixie `Tubes`) | (3.36, 1.16, -2.42) | 90 |
| Intake (`DepositChute`) | (-4.42, 1.16, -5.2) | 90 |
| Launch lever (`LaunchLever`, handle pivot +1.0 up) | (0, 1.16, 8.2) | 0 |
| Nav table (`StarMap`, brass orrery) | (-2.1, 1.16, 6.0) | 0 |
| Notice Board | (-3.27, 3.16, 4.355) | 0 |
| Mr. Wick statue (flame light at +(-0.075, 1.357, -0.006)) | (-3.1, 1.2, -7.8) | 0 |
| Lockers / seats / crates | (4.72, 1.205, 0.95) / (1.0, 1.16, 0) / (0, 1.16, 0) | 0 |
| Spawn point | (2.0, 1.25, -0.5) | 0 |
| `EnginePod` L / R | (-8.75 / 8.75, 1.40, -5.0) | 0 |
| `CargoRamp` hinge (lowered = Euler x -110) | (0, 1.2, -9.15) | |

`Ship.SetDoorOpen` lowers and raises the ramp (100 degrees per second; the navmesh is baked with it closed, so creatures never path inside). `Ship.Interior` is a world bounds over hold, cabin and bridge. Landing pad and road: `WorldBuilder.RoadSpines` main road starts at the ramp foot (z -37.4); filler stays out of x +-14, z +-18 around `ShipCenter`. Crew suits: `CrewModel.SlotSuits` (mustard, burnt orange, teal, cream); the helmet lamp is at Head-local (0, 0.31, 0.23). Tests: `ShipCommands.WalkTest` (ramp, doorways, bridge, closed ramp), `ShipCommands.Lineup`, `ShipCommands.Ramp`.
