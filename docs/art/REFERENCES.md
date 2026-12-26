# Art direction references

*2026-12-20. References only: nothing in `HazardPay/` was changed. Five key moments, each rendered in six art directions (30 frames, 1600x900). Frames are built in Blender from the exported models (read-only FBX) plus primitives, rendered as data passes (lit, albedo, normal, depth, object masks, glow) with EEVEE, then turned into each look with numpy. Scripts: `tools/blender/references/` (`refs_run.py`, `refscenes.py`, `refstyles.py`, `reflib.py`; run through `rb.sh passes|styles`).*

**Where to look**
- Per moment (6 up): `docs/art/references/<moment>/_overview.png`, moments `1-arrival`, `2-hunt`, `3-deep`, `4-last-call`, `5-company`.
- Per direction (5 up): `docs/art/references/_overview_<direction>.png`.
- Full frames: `docs/art/references/<moment>/<direction>.png`.

**Honest caveats.** These are post-process mock-ups on stand-in geometry (the Rustback and the contractor are blocked in from primitives, the ship is a box). They show where a look could go, not finished in-engine quality. Fog, lighting and compositions are tuned per frame, so judge the treatment, not the framing. The Wreck rule (tally marks only there) and "no handprints" were respected: none appear.

---

## a. Industrial Safety Print
- **Look.** A 1950s safety poster that came alive. Day paper `#EBDFC0`, ink `#151C26`, safety orange `#D8431B`, yellow `#F2B91F`. Night and dark scenes flip to a navy stock `#16212F` with cream ink `#EADFC2` (same orange and yellow). The paper border is part of the picture.
- **Lines and shadow.** Shadows are black halftone dots at 45 degrees; the darkest areas go solid. Edges get a 2 px ink line from depth and normal discontinuities. Orange is a flat colour field that is deliberately misregistered about 6 px, yellow 5 px the other way. Distance lightens the dots (aerial perspective). Wax and lights stay as bare paper.
- **Day, night, indoors.** Dusk: orange halftone sky gradient, black ridge silhouettes. Night: dark stock, light ink, so the print reads as a "night edition". Indoors it becomes a clean three-colour poster (the Company frame is the best one).
- **Inspiration.** 1950s industrial safety posters, Soviet constructivist propaganda printing, Risograph and screenprint misregistration, Tallow & Sons' own mascot posters.
- **Unique for Hazard Pay.** The company's voice becomes the visual language: the game looks like Tallow & Sons printed it. Defaced posters, scratches and in-world signs become native.
- **Risks.** Readability at night depends on fine dots; at 1080p or lower the halftone shimmers. Moving halftone needs screen-space dots anchored to the world or the camera, or it swims. URP cost: a full-screen pass with a few texture reads (cheap), plus a hand-tuned ink-layer split per scene (design cost, not GPU cost).
- **Unique 9/10. Readable in play 6/10.** Silhouettes read very well; small enemies in dark halftone fields do not.

## b. Tallow Chiaroscuro
- **Look.** Painterly darkness, lit only by lamps and candles. Palette: umber black `#050304`, `#4A2412`, `#A8561C`, `#E8A650`, candle cream `#FFF0C8`, with a slight cold teal in the deepest shadows.
- **Lines and shadow.** No ink lines. Brush streaks, a canvas weave and a slight coordinate warp make edges wobble like paint. Shadows are crushed to near black; wax gets a faked subsurface glow (pale material picks up the nearest light and glows from within).
- **Day, night, indoors.** Dusk keeps a low orange horizon band and warm bloom around lamps. The Deep (frame 3) is the best frame: the nest, the statue and candles are the only warm things in the picture. Bright interiors (the Company) turn into a blown, golden Vermeer-gone-wrong, which is a feature.
- **Inspiration.** Caravaggio, Georges de La Tour candlelight paintings, Edward Hopper's window light, Barry Lyndon candle scenes, Return of the Obra Dinn's gloom (not its dither).
- **Unique for Hazard Pay.** Tallow, wax and candles become the game's light language: a glowing translucent material is the horror, and it ties straight to the company's product.
- **Risks.** Hard to make readable: this is the darkest direction. Players will turn gamma up. Needs generous creature eye glints and light rims. In URP: real subsurface for wax is a custom shader (thin-translucency hack), plus bloom, colour grade and a painterly filter (Kuwahara-style, moderate cost). Shadow-heavy scenes also fight the existing toon bands.
- **Unique 7/10. Readable in play 4/10.**

## c. Linocut / Woodcut
- **Look.** Two colours on paper: block ink `#14100E`, rust-orange plate `#C8481E`, cream `#EADFC4`. Dark scenes invert to white lines cut into a black block.
- **Lines and shadow.** Carved hatching: diagonal line thickness grows with darkness, a second cross-hatch cuts in below mid-tone, true black pools fill solid. Thick jittered outlines. The orange plate is printed offset with chips missing. The sky is wavy woodcut bands that thicken upward.
- **Day, night, indoors.** Dusk is the sweet spot (frame 1). Night works as "white-line cuts into black" (frame 4). Interiors lose the drama, because everything is lit, so the hatching goes fussy (frame 5).
- **Inspiration.** Linocut and woodcut prints, Frans Masereel, Lynd Ward's wordless woodcut novels, Kathe Kollwitz, Soviet block-print posters, Return of the Obra Dinn's single-colour reading.
- **Unique for Hazard Pay.** Shadows become carved textures: "the dark is cut away" fits a game about rendering and carving. Surfaces always have hand-made grit.
- **Risks.** Visually busy: line patterns compete with enemy silhouettes and moving hatch lines flicker badly. Needs hatch coordinates stuck to object space (texture-based, not screen-space), which means authoring a hatch texture set and a tonal-art-map shader. Highest implementation cost of the six if done well; the cheap screen-space version will shimmer.
- **Unique 8/10. Readable in play 4/10.**

## d. Mignola Shadow Shapes
- **Look.** Big flat black shapes, almost no detail, one accent against desaturated rust. Black `#0C0A0B`, shadow `#4B3A35`, light `#8F7766`, accent sodium `#FF8A1F` (outdoors) or tallow yellow `#F2C230` (the Deep and interiors).
- **Lines and shadow.** No outlines; the black shapes are the drawing. Lighting is thresholded and rounded off into three flat values with a dry-brush rough edge. Lamp pools are flat accent-tinted shapes; glow sources and wax are pure accent.
- **Day, night, indoors.** Dusk is three flat sky bands. Night is near-black with only the accent speaking. The Deep (frame 3) is the strongest: black with tallow-yellow wax and a pale statue. Bright interiors are the weak spot (frame 5 goes muddy).
- **Inspiration.** Mike Mignola (Hellboy), Frank Miller's Sin City, Inside's silhouette depth, Noma Bar silhouette posters, Bauhaus-era film noir shadows.
- **Unique for Hazard Pay.** The accent colour does the storytelling: if only wax and lights carry colour, the player's eye goes to the things that matter, and the monster is a black shape with two eyes. Works with the existing "colour is meaning" palette rule.
- **Risks.** Cheap to build (threshold on lit luminance in a post effect or in the toon ramp), but the shapes are only as good as the lighting. Needs authored shadow-shape lighting per site or it turns into noise. Enemies standing in shadow vanish, so every creature needs an accent mark (eyes, weak points, a stripe).
- **Unique 8/10. Readable in play 7/10** (the best silhouette reading, provided accents are consistent).

## e. Company Diorama
- **Look.** A toy-like miniature. Outdoors is grey, cool and flat: sky `#E4D6D0` to `#8C93AE`, desaturated ground. Anything with company colour (orange `#E8742A`, teal `#4F7A78`, red `#8F3B33`, yellow) is boosted to candy saturation. Night is a toy-blue `#27406E`.
- **Lines and shadow.** No ink. Soft plastic-looking light, bevel highlights on edges, strong tilt-shift blur at the top and bottom of frame, gentle bloom. Soft shadows from the real lights.
- **Day, night, indoors.** The Company interior (frame 5) is the cheerful lie at full strength: candy and clean. Outdoors, the hi-vis jacket and ramp are the only saturated things (frame 1), which also tells the player who is "company property". Night keeps the toy-blue backdrop, so it reads as a model set rather than a threat.
- **Inspiration.** Tilt-shift miniature photography, Wes Anderson interiors, Pixar-era plastic toys, Moonrise Kingdom colour blocking, Fischli and Weiss, Inside's muted world with one bright thing.
- **Unique for Hazard Pay.** This is the only direction that makes the central joke visual: cheerful corporate colour is the lie, grey reality is the truth. A horror game that looks like a toy set is uncommon and the contrast is the scare.
- **Risks.** The tilt-shift blur costs readability for a first-person game (the player's centre of view must stay sharp, the effect works best for a third-person or camera-pulled-back shot, so in an FPS it is more of an art-direction mood than a full-time filter). Greys can read as "unfinished". In URP: saturation by material via a brand mask is nearly free (a per-material tint), the blur is a cheap post effect.
- **Unique 7/10. Readable in play 8/10.**

## f. Survey Scanner
- **Look.** The world seen through the company's Survey Tablet. Night: phosphor green `#2FD068` on `#020A06`, hostile contacts and lights in amber `#FFB000`. Day, dusk and indoors: warm print duotone `#24150E` to `#C27A3E` to `#F3E2BC`, with dark-brown HUD text `#33140A`.
- **Lines and shadow.** Thin edge lines, scan lines every 2 px, range rings radiating from the player, a 100 px grid, corner brackets, and a drawn box with a label around any hostile ("RUSTBACK 412 KG, HOSTILE, CHARGING"). Shadows are phosphor-dark; no bloom at night except on lights.
- **Day, night, indoors.** Night and the Deep are green (frames 3 and 4). Daylight scenes look like a warm field printout (frames 1, 2, 5). The scan overlay can be turned on at night as a night-vision-style tool and off in the ship, which is a gameplay hook as well as a look.
- **Inspiration.** Alien (1979) motion tracker and Nostromo terminals, Return of the Obra Dinn's one-colour display, Soviet industrial photography prints, Dead Space diegetic UI, Metal Gear night vision, old oscilloscope and CRT amber monitors.
- **Unique for Hazard Pay.** It is diegetic and tied to an item the player already owns (`item_survey_tablet`): the look can be switched on and off by gameplay, so it never has to carry the whole game. Contact brackets and labels double as the readable creature UI.
- **Risks.** Seen full-time it is a filter, not a style, and monochrome green is a cliche. Best used as an equipment mode, or day/night split. In URP: depth rings, scan lines and a luminance gradient map are one cheap full-screen pass; the contact brackets need creature screen bounds from script.
- **Unique 6/10. Readable in play 8/10.**

---

## Which two to pursue

1. **Mignola Shadow Shapes, combined with Tallow Rot accents.** It is the cheapest to build, the most readable at night, and it gives the signature a simple rule: black shapes, one accent, and the accent is always wax or light. The Deep frame shows it at its best.
2. **Industrial Safety Print**, as the *world* language for company things (posters, UI, loading, signage and the ship), possibly paired with the Diorama's "candy company on grey world" rule for the ship interior. It is the most unique and ties to the story, but is too busy to carry all night gameplay, so use it where the company speaks. Survey Scanner is the best add-on mode, not a base look. Linocut is gorgeous in stills but the hardest to read and ship in motion.

## Notes on how these were made
- Lighting: sodium lamps, sun and flashlight are real Blender lights, so shadows are physically consistent between directions.
- Directions are not filters on one image: each derives its own tone map, ink layers, sky and (for Scanner) text overlay from the pass data.
- Replaced direction: none. All six requested directions were rendered as specified.
- Known flaws: the primitive contractor is crude; frame 4's runner is small; the hunt's quarry cliffs are plain boxes; Mignola's bright-interior frame and Linocut's night ground are the weakest renders.
