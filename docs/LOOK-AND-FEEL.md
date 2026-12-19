# v0.3 "Look, Feel & Flow": plan

**Last updated:** 2026-12-19
**Goal:** before the first online test, the game should look, sound and flow like a real game: a clear art style, real characters and creatures with animation, proper sound, a polished UI with as few clicks as possible, and a stronger loop.
**Then:** co-op (v0.4).

> Order note: research recommends adding co-op early, because systems built for one player are expensive to convert ([Bugnet](https://bugnet.io/blog/how-to-implement-local-co-op-without-doubling-your-bugs)). Art, sound and UI are mostly separate from the networking code, so doing them first is a reasonable trade. To keep it safe, all visuals stay separate from game logic: a creature's model and animation can be swapped without touching its AI.

---

## 1. Flow: fewer clicks, one button

### 1.1 Rules
1. **E is the only world-interaction key.** Look at something and press E. The prompt always says exactly what E will do.
2. **Tap E for quick, safe actions** (pick up, sell, open). **Hold E for actions you commit to** (harvest, buy, land or launch, summon the boss), so you never do them by accident.
3. **No menus for routine tasks.** Selling, buying, landing and checking the quota happen in the world, at physical stations in the ship.
4. **Combat keeps its own keys** (mouse, R, V, Q), because fighting needs several actions at once.
5. **Information is always visible.** The quota, days left and credits are on the HUD and on a big monitor in the ship. You never open a menu to read them.

### 1.2 Click audit: v0.2 now vs target

| Task | Inputs now (v0.2) | What you do now | Target | How |
| --- | --- | --- | --- | --- |
| Sell carried loot | **3** | Walk to terminal, E, click SELL, Esc | **1** | E on the **Company Deposit Chute** sells everything you carry and everything in the cargo hold |
| Sell loot in the cargo hold | 3 to 4 | E, (Sell tab), click, Esc | **1** | Same chute |
| Buy something | **4** | E, Shop tab, click BUY, Esc | **1** | Hold E on the item on the **shop rack** in the ship |
| Upgrade the bag | 4 | E, Shop tab, click, Esc | **1** | Hold E on the bag on the rack |
| Land | 2 to 3 | E, (Navigation tab), click LAND | **1** | Hold E on the **launch lever** |
| Launch early | 3 | E, Navigation tab, click LAUNCH | **1** | Hold E on the launch lever |
| Check quota or days left | 2 | E, read, Esc | **0** | Always on the HUD and the ship's contract monitor |
| Heal | **3** | Select medkit, click, re-select weapon | **1** | **Q** quick-heal from any slot |
| Harvest a carcass | 1 | Hold E | 1 | Already minimal |
| Pick up an item | 1 | E | 1 | Already minimal |
| Drop all loot | 1 | Hold G | 1 | Already minimal |
| Summon the boss | 1 | E at the site | 1 | Hold E (it can't be undone) |

The terminal menu stops being necessary for routine tasks. It stays only as an optional "Company messages and lore" screen.

**Status (2026-12-19): step 1 built.** Every row above now hits its target: deposit chute (E, sells carried + cargo), shop rack (hold E 0.6 s per item), launch lever (hold E 0.8 s to land, 1.5 s to launch early), star map (hold E 1.2 s to travel), contract monitor (always on), Q quick-heal (medkits now live in the bag), summoning site (hold E 1 s). Verified through the bridge; real-player numbers come from the input tracker during your playtest.

### 1.3 Measuring it
A small **input tracker**, saved locally to a file on your PC:
- It logs every key press and click, and every task completed (sold, bought, landed, harvested, healed), with how many inputs and seconds each one took.
- After your playtest I read the log and write a short report: inputs per task, slowest tasks, where you hesitated.
- I also run the same tasks automatically through the bridge, so the target numbers are checked every build.

---

## 2. Art style

### 2.1 Options

| Style | Looks like | Pros | Cons |
| --- | --- | --- | --- |
| **A. Toon-shaded low-poly with ink outlines** (recommended) | Bold shapes, flat colours, black outlines, heavy fog, glowing accents | One shader makes assets from different sources look like one game; very readable silhouettes (good for combat); suits horror with a comic edge; cheap | Needs a strong palette to avoid looking generic |
| B. Plain low-poly (Synty-like) | Clean, colourful, simple shading | Fastest; many ready-made packs | Very common look; packs are easy to recognise |
| C. Hand-painted textures | Painterly, warm detail | Distinctive | Slow and expensive; hard to keep consistent |
| D. Retro console (PS1) | Grainy, low resolution, wobbly | Cheap; strong horror mood | Closely tied to the games we want to stand apart from |

### 2.2 Recommended direction: "Corporate Grime"
- **Toon shading and outlines** on everything, through one shared shader.
- **A strict palette per planet.** Scrapyard Moon: rust, burnt orange, oil-black.
- **Colour has a fixed meaning, everywhere:**
  - **cyan**: weak point
  - **red**: danger, an attack coming
  - **gold**: valuable or rare
  - **green**: the Company terminal and UI
- **The Company's cheerful branding** (clean white and orange, a smiling mascot, slogans) clashes with the grim, rusty world. That clash *is* the comedy.
- **Fog and lighting do the heavy lifting**, especially at night.

### 2.3 How we lock it in
1. **Mood board.** We collect 20 to 30 reference images (games, films, concept art) in `docs/art/moodboard/`. I propose what to look for, and you pick what feels right.
2. **Style tests.** I build the same small scene (ship interior, a Scuttler, a scrap pile, night lighting) in 2 or 3 styles, using the grey-box shapes and shaders, so you compare them in the game itself, not as pictures.
3. **Style guide.** A one-page `docs/art/STYLE-GUIDE.md` with the palette, materials, outline width, silhouette rules and UI look. Every asset is checked against it.

---

## 3. Getting assets

### 3.1 Sources

| Need | Free options | Paid or other options |
| --- | --- | --- |
| Environment props (scrap, ship parts, sci-fi kit) | **Kenney** (CC0), **Quaternius** (CC0), **KayKit** (CC0) | Unity Asset Store packs (e.g. Synty) |
| Player character | **KayKit** and **Quaternius** characters (CC0, rigged); KayKit Adventurers ships with 75 animations ([itch.io](https://kaylousberg.itch.io/kaykit-adventurers)) | Asset Store sci-fi characters; a commissioned "Company contractor" |
| Animations for humans | **Mixamo** (free with an Adobe account) | Asset Store animation packs |
| Creatures | **Quaternius** animated monster packs (CC0) ([OpenGameArt](https://opengameart.org/content/lowpoly-animated-monsters)) as stand-ins | **Commission** the 4 creatures + boss (they are what makes the game unique) |
| Sound effects | **Sonniss GDC bundles** (free, royalty-free, commercial use; check each year's licence) ([Bedroom Producers Blog](https://bedroomproducersblog.com/2026/03/16/sonniss-gdc-2026-bundle/)); Kenney audio (CC0); freesound.org (check each sound's licence) | Asset Store sound packs |
| Music | Royalty-free music packs | Commissioned soundtrack |
| Fonts | Google Fonts (open licence) | — |

### 3.2 Unity's built-in AI generators
Unity 6 has built-in AI generators for 3D objects, animations, materials, sounds, sprites and textures ([Unity docs](https://docs.unity3d.com/Manual/ai-menu-access.html)):
- The 3D Object Generator makes static mesh prefabs ([Unity blog](https://unity.com/vn/blog/unity-ai-3d-object-generator)).
- Generated assets carry metadata marking them as AI-generated ([Unity docs](https://docs.unity3d.com/Packages/com.unity.ai.generators@1.6/manual/index.html)).
- Unity itself positions them largely as placeholders while final art is made.
- Usage depends on your Unity account's plan and credits.
- Steam asks developers to disclose AI-generated content.

**Recommendation:** use them for quick placeholders and variations (textures, extra sound variations), not for the hero creatures.

### 3.3 Creatures without an animator: procedural animation
Scuttlers (six legs), Rustbacks and Lurkers can be animated **in code**: legs step to the ground, bodies bob and lean, and attack poses are driven by the AI states we already have. I can build this myself, and it reacts naturally to the terrain. Hand-made animation is then only needed for special moments (boss burrow, death).

### 3.4 Pipeline and licences
- You download or buy anything that needs your accounts (Unity Asset Store, Mixamo). I can't sign in for you. I then import, organise and integrate it.
- Every asset is recorded in `docs/ASSET-LICENSES.md`: source, licence, link, where it's used.
- One folder structure: `Assets/_Project/Art/{Environment, Characters, Creatures, Weapons, UI, VFX}`, `Assets/_Project/Audio/...`.

---

## 4. Characters and animation

| Who | Model | Animations |
| --- | --- | --- |
| Player, first person | Arms + weapons (knife, pistol) | Idle, walk sway, knife swing, pistol fire and reload, harvest, kick, carry, heal |
| Player, seen by others (needed for co-op) | A Company contractor body | Idle, walk, run, crouch, jump, carry, harvest, kick, downed, death |
| Scuttler, Rustback, Pipe Lurker | Custom or adapted creature models | Procedural movement + tell, attack, stagger, death |
| Burrow Mother | Custom | Burrow, emerge, slam, enraged, death |

---

## 5. Sound

- **Mixer:** separate volume groups for Master, Effects, Music, Ambience and UI (already partly in Settings).
- **3D sound:** creatures, footsteps and gunshots come from where they happen; the ship gets its own echo.
- **Ambience:** wind and creaking metal by day, insects and distant calls at night, a low hum inside the ship.
- **Telling sounds:** every creature attack has a distinct warning sound (the "tell"). This is a gameplay feature, not decoration.
- **Feedback sounds:** satisfying hit, weak-point, kill, sell and purchase sounds. These drive the reward loop.
- **Music:** quiet by day, tension at dusk, a stinger when night falls, boss music.

---

## 6. UI

- **Replace the current debug-style UI** with Unity's proper UI system and a small design system: two fonts (a clean HUD font and a terminal font), the colour meanings from 2.2, and consistent panels and icons.
- **HUD:** minimal; health, stamina and load in one compact corner; hotbar with icons; the prompt under the crosshair.
- **Diegetic screens:** the ship's contract monitor and station labels are part of the world.
- **Menus that remain:** main menu (and the co-op lobby later), pause and settings, bag screen, game over and victory.

---

## 7. Loop improvements

Candidates, to decide after the next playtest. My top three come first.

1. **Daily work orders:** optional Company requests like "Bring 3 Lurker Glands today: +60 cr bonus". This gives every day a direction and a reason to take a risk.
2. **Planet conditions:** each day rolls a modifier: *Dense Fog*, *Gilded Bloom* (more rares), *Swarm Night*, *Calm*. Every day feels different.
3. **End-of-day report:** a short screen in orbit showing what you earned, killed and lost, the quota progress and your best moment. This gives a satisfying rhythm.
4. **Scanner tool:** buy it to ping nearby creatures and carcasses for a moment, which rewards exploring.
5. **Visible ship upgrades:** the ship interior changes as you upgrade (cargo racks, better lights, trophies on the wall).
6. **Danger zones:** signs and colour show which areas pay more and hit harder.

---

## 8. Build order

| Step | What | Who | Needs |
| --- | --- | --- | --- |
| 1 | **Flow:** ship stations (deposit chute, shop rack, launch lever, contract monitor), the hold-vs-tap rules, Q quick-heal, input tracker and click report | Me | **Done** (2026-12-19) |
| 2 | **Art direction:** mood board, then 2 to 3 in-game style tests | Me builds, you choose | **Done:** cel-shaded (toon + ink outlines) chosen; `docs/art/STYLE-GUIDE.md` |
| 3 | **Asset sourcing:** shortlist per category, licence log | Me | **Started:** fonts (OFL) in; licence log `docs/ASSET-LICENSES.md`; props generated in code |
| 4 | **Environment art:** ship and Scrapyard Moon in the chosen style | Me | **First pass done:** prop kit, junk heaps, lamps, boulders, mountains, ship dressing, night lighting |
| 6b | **UI pass (first)** | Me | **Done:** new theme, HUD cards, prompt card, store, bag, menus |
| 5 | **Characters and creatures:** player body and arms, creature models, procedural and clip animation | Me + packs, or a commissioned artist | Assets |
| 6 | **Sound pass** | Me | Sound libraries |
| 7 | **UI pass** | Me | Fonts, style guide |
| 8 | **Loop features:** work orders, conditions, day report | Me | Your pick from section 7 |
| 9 | **Playtest v0.3**, then **co-op (v0.4)** with your friend | You | — |

---

## 9. Decisions (2026-12-19)

1. **Art style:** low-poly (direction A, toon + outlines, to be confirmed in the style tests).
2. **Assets:** free (CC0) assets wherever possible; everything else made ourselves in **Blender**, with Claude writing Blender Python scripts that build the low-poly models (and procedural animation in Unity).
3. **No accounts:** no Mixamo, no paid stores. Humanoid animation comes from CC0 packs that already include animations (KayKit, Quaternius) or is made in Blender.
4. **Blender** is not installed yet: needed from step 2 on (free, no account: blender.org).

---

## Sources
- [KayKit Adventurers (itch.io)](https://kaylousberg.itch.io/kaykit-adventurers)
- [Quaternius low-poly animated monsters (OpenGameArt)](https://opengameart.org/content/lowpoly-animated-monsters)
- [All CC0 uploads by Quaternius (OpenGameArt)](https://opengameart.org/content/all-cc0-uploader-quaternius)
- [KayKit character animations (OpenGameArt)](https://opengameart.org/content/kaykit-character-animations)
- [Unity Manual: AI menu and generators](https://docs.unity3d.com/Manual/ai-menu-access.html)
- [Unity AI Generators package docs](https://docs.unity3d.com/Packages/com.unity.ai.generators@1.6/manual/index.html)
- [Unity blog: 3D Object Generator](https://unity.com/vn/blog/unity-ai-3d-object-generator)
- [Bedroom Producers Blog: Sonniss GDC 2026 bundle](https://bedroomproducersblog.com/2026/03/16/sonniss-gdc-2026-bundle/)
- [Bugnet: Local co-op without doubling your bugs](https://bugnet.io/blog/how-to-implement-local-co-op-without-doubling-your-bugs)
