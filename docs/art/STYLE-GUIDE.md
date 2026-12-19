# Hazard Pay: art style guide (draft)

**Status:** **decided 2026-12-19: A, cel-shaded (toon + ink outlines).** F10 still cycles the styles for comparison.

**Built so far:** toon shader and ink outlines; a low-poly prop kit generated in code (`LowPoly`, `PropKit`): barrels, crates, shipping containers, tire stacks, girders, wrecked trucks, sodium lamps, boulders, ground patches, pebbles, distant mountains; ship dressing (hazard stripes, Tallow & Sons logo, signs, roof antenna, pipes, lockers); standing stones at the summoning site; moonlit nights with blue-grey ink lines; the UI theme (Chakra Petch, slate and olive, see section 7); the notice board. **Creatures, characters and Dross props (2026-12-19):** see `docs/art/CREATURES.md` (code-built creature bodies with procedural animation, the contractor model, first-person hands, wreck site, rendering station, skulls, supply pods, floodlights, signs, barriers).

## 1. The look in one sentence
**"Corporate Grime":** chunky low-poly shapes, flat toon lighting, dark ink outlines, heavy fog, and a cheerful corporate brand clashing with a rusty, hostile world.

## 2. Style tests in the game (F10)

| Style | What it is | Notes from the test |
| --- | --- | --- |
| **A: Toon + ink outlines** | 3 flat light bands, soft rim light, dark outlines that fade with distance | Clearest shapes and silhouettes; looks deliberate even with simple boxes; the ship interior reads very well |
| B: Plain low-poly | Unity's standard lighting (the v0.2 look) | Softer and more realistic; shapes blend together at a distance |
| C: Toon, no outlines | A without the lines | Flat and graphic, but objects merge into each other |

**Night (fixed):** a cold moon rises after dusk and the ink lines shift to a moonlit blue-grey, so shapes stay readable while it's dark. Note for future tuning: lighting colours are display colours, so anything below about 0.05 brightness reads as pure black.

## 3. Colour

### 3.1 Colours with a fixed meaning (everywhere: world, creatures, UI)

| Colour | Meaning |
| --- | --- |
| Cyan | Weak point, "hit here" |
| Red | Danger: an attack is coming, warnings |
| Gold | Valuable: rare variants, loot worth a lot |
| Green | Health, "OK" |
| Tallow & Sons orange + white | The brand in the world: ship, stations |

No other colour may glow. Everything else stays matte, so glowing things always mean something.

### 3.2 Planet palettes

| Planet | Base | Accents |
| --- | --- | --- |
| 1 Scrapyard Moon | Rust, burnt orange, oil-black, dusty brown fog | Sodium-orange lamps |
| 2 Fungal Swamp | Sickly green, violet | Bioluminescent teal |
| 3 Hive World | Amber, black chitin | Honey-gold |
| 4 Glass Canyons | Pale cyan, white | Prism highlights |
| 5 Head Office | Corporate white, blue | Alarm red |

## 4. Shapes
- **Low-poly, chunky, slightly exaggerated.** Big readable forms, few small details.
- **Silhouette first:** every creature must be recognisable as a black shape on fog.
- **Creature language:** Scuttlers are low and wide with many legs; Rustbacks are a tank with a shell (armour plates are clearly separate pieces); Lurkers are long and flat (eel or lamprey); the boss is huge and mound-like.
- **Wear and tear:** dents, rust patches and mismatched panels come from shapes and colour blocks, not textures.

## 5. The employer: Tallow & Sons
- **Brand:** Tallow & Sons (see `docs/NAMES.md`): an orange-and-white logo plate, slogans ("Rendering the frontier useful", "Your safety is our third priority"). Orange is for the brand in the world (ship, stations); the UI uses the slate palette in section 7.
- **Where it appears:** the ship, stations, store screen, crates, posters, the ejection screen.
- **Tone:** cheerful, cold, slightly absurd. It's the joke that keeps the horror from getting exhausting.

## 6. Lighting and atmosphere
- Fog sets the mood per time of day (already in the day/night cycle).
- **Day:** warm, hazy. **Dusk:** orange to red. **Night:** dark blue-black with a faint moon, plus the player's flashlight and glowing creature eyes and weak points.
- The ship is a warm, safe pocket of light.

## 7. UI style (decided 2026-12-19)
Reference: the user's Risk of Rain 2 screenshots. We use the same visual language (palette, bevelled slate bars, olive selection), not its assets.

- **Font:** Chakra Petch (Medium, SemiBold, Bold), one family for everything, including in-world signs.
- **Surfaces:** slate-blue bevelled bars `#425261` (light edge `#55687A`, dark edge `#323E4B`) for buttons, list rows and section headers; dark navy panels (95% opaque) with a thin light frame; small navy HUD boxes.
- **Selection:** hovering or selecting turns a bar olive `#B3B67D` with a 3 px white outline. Tabs work the same way.
- **Text:** white with a dark drop shadow. Numbers that matter are yellow `#F2EB78`; item names blue `#74A9EC`; gilded or valuable gold `#FFC640`; danger red `#E8524A`.
- **Health:** a big framed green bar `#62B032` with "current / max" in the middle; XP is teal `#8BC2BD` on `#294F58`.
- **Currency icon:** a yellow coin (scrip).
- **HUD layout:** scrip and quota top left; day, clock, time-of-day bar and objective list top right; load, level, health and stamina bottom left; hotbar slots with key labels underneath bottom right; event feed on the left.
- **No walls of text:** instructions are on the ship's notice board and in the objective list; the start screen is just a logo and three buttons.
- Code: `UiKit` (theme and widgets), `Hud`, `Menus` (main menu, pause, settings, end screen), `TerminalUI` (store), `BagUI`.

## 8. Mood board (for reference only, not to copy)
Collect images into `docs/art/moodboard/`. What to look for:
- **Stylised low-poly sci-fi with strong silhouettes and dark spaces lit by colour.**
- **Flat shading with ink outlines** (comic-book, cel-shaded games).
- **Industrial sci-fi horror** (worn ships, hazard stripes, fog).
- **Corporate dystopia played for dark comedy** (cheerful brands in grim places).
- **Low-poly creature designs** with clear silhouettes and glowing weak spots.

## 9. Making the assets
1. **Free CC0 packs first** (Kenney, Quaternius, KayKit), recoloured to our palettes; the toon shader and outlines make them match.
2. **Everything else is built in Blender.** Claude writes Blender Python scripts that generate the low-poly models (scrap, ship parts, creatures), then exports them to Unity. You can tweak them in Blender by hand.
3. **Creature movement is procedural** (legs, body bob, rear-up tells) in Unity, so no animator or animation account is needed.
4. Every asset is logged in `docs/ASSET-LICENSES.md`.

**Blender is not installed yet.** It's free, needs no account, and is the next requirement.

## 10. Surfaces and text (2026-12-19)
- **Surface detail:** every material has a surface type (`Surface` in `Core/TextureKit.cs`): Metal (riveted panels, scratches, rust streaks), Painted (chipped paint), Grime, Ground, Rock, Wood, Organic (creature hide), Bone, Fabric, Clean. The textures are generated in code and laid on by the toon shader with triplanar projection (no UVs needed); creatures use object space so their hide moves with them. Props declare their surface with `using var s = PropKit.Use(Surface.Metal);`.
- **Text in the world is always part of an object:** printed on a plate with a frame and bolts (`SignPlate`), painted on a surface (`Paint`: hull lettering, floor stencils, facades) or shown on a screen (`ScreenText`). It's lit like everything else (it gets darker at night and fades in fog). Nothing floats in the air, and labels are one or two words: the interaction card already explains what E does.
