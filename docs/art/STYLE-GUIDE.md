# Hazard Pay: art style guide (draft)

**Status:** **decided 2026-12-19: A, cel-shaded (toon + ink outlines).** F10 still cycles the styles for comparison.

**Built so far:** toon shader and ink outlines; a low-poly prop kit generated in code (`LowPoly`, `PropKit`): barrels, crates, shipping containers, tire stacks, girders, wrecked trucks, sodium lamps, boulders, ground patches, pebbles, distant mountains; ship dressing (hazard stripes, Company logo, signs, roof antenna, pipes, lockers); standing stones at the summoning site; moonlit nights with blue-grey ink lines; the UI theme (Rajdhani + Share Tech Mono, Company-orange headers, cards).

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
| Green | The Company's screens and UI; "OK" |
| Company orange + white | The Company brand: ship, stations, store |

No other colour may glow. Everything else stays matte, so glowing things always mean something.

### 3.2 Planet palettes

| Planet | Base | Accents |
| --- | --- | --- |
| 1 Scrapyard Moon | Rust, burnt orange, oil-black, dusty brown fog | Sodium-orange lamps |
| 2 Fungal Swamp | Sickly green, violet | Bioluminescent teal |
| 3 Hive World | Amber, black chitin | Honey-gold |
| 4 Glass Canyons | Pale cyan, white | Prism highlights |
| 5 Company Core | Corporate white, blue | Alarm red |

## 4. Shapes
- **Low-poly, chunky, slightly exaggerated.** Big readable forms, few small details.
- **Silhouette first:** every creature must be recognisable as a black shape on fog.
- **Creature language:** Scuttlers are low and wide with many legs; Rustbacks are a tank with a shell (armour plates are clearly separate pieces); Lurkers are long and flat (eel or lamprey); the boss is huge and mound-like.
- **Wear and tear:** dents, rust patches and mismatched panels come from shapes and colour blocks, not textures.

## 5. The Company
- **Brand:** a clean orange-and-white logo, a smiling mascot, and slogans ("Your safety is our third priority").
- **Where it appears:** the ship, stations, store screen, crates, posters, the ejection screen.
- **Tone:** cheerful, cold, slightly absurd. It's the joke that keeps the horror from getting exhausting.

## 6. Lighting and atmosphere
- Fog sets the mood per time of day (already in the day/night cycle).
- **Day:** warm, hazy. **Dusk:** orange to red. **Night:** dark blue-black with a faint moon, plus the player's flashlight and glowing creature eyes and weak points.
- The ship is a warm, safe pocket of light.

## 7. UI style
- **Two fonts:** a clean condensed sans for the HUD, and a monospace terminal font for Company screens. Both open-licence (Google Fonts).
- Green-on-black Company terminals; a minimal HUD with the colour meanings from 3.1.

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
