# Project notes for Claude

All of Claude's notes for this project live in this file (inside the project folder), not in Claude's user-level memory. Keep it that way: record new decisions and preferences here, never in `~/.claude` memory files.

## Project: Hazard Pay
Co-op (1-4 players) light-horror FPS in Unity 6 URP. "How to Fish in space": the crew works for the employer (Tallow & Sons), starts on a ship with 0 scrip and a knife, hunts creatures on planets and hauls loot back to meet a rising quota. Full design: `docs/GDD.md`. Setup and learning plan: `docs/SETUP.md`.

## The user
- Experienced web application developer, new to game development and Unity.
- Explain Unity concepts with web analogies, and give exact, step-by-step Unity Editor instructions (menu paths, Inspector fields) for anything done in the editor.
- Wants special attention to design (game design, art direction, UX).

## Working agreement
- Never create Artifacts, Claude Docs or anything stored in the user's claude.ai account. Docs go in `docs/` as markdown. (Unity's own cloud is fine.)
- Claude writes C# scripts and data definitions; the user does editor work (scenes, prefabs, wiring references) and playtests.
- Only commit when the user asks.

## Layout
- `HazardPay/My project/` - the Unity project (Unity 6000.5.9f1, URP template), linked to Unity Cloud and Unity Version Control by Unity Hub.
- `HazardPay/My project-2026-12-19-13-36-25/` - Unity Version Control workspace folder created by Unity Hub. Leave it alone.
- Game code lives under `HazardPay/My project/Assets/_Project/` (Scripts, Data, Prefabs, Scenes, Art, Audio). Template content outside `_Project` can be deleted later.
- Code namespaces start with `HazardPay.` (e.g. `HazardPay.Data`).
- Unity Editor log: `%LOCALAPPDATA%\Unity\Editor\Editor.log` (check for `error CS` after script changes).

## Driving Unity (ClaudeBridge)
The user has given full permission for Claude to drive the Unity Editor. `Assets/_Project/Scripts/Editor/ClaudeBridge.cs` auto-imports/compiles changed files without Unity focus and runs commands. Send them with:
`& "d:\02 Personal Projects\Game\tools\unity.ps1" <command>` (prints the result plus new Console lines)
- `ping`, `status`, `refresh`, `save`, `play`, `stop`, `hierarchy`
- `menu <Menu/Path>`, `open <Assets/...unity>`
- `exec <Namespace.Type.Method> [string arg]` (static editor methods; avoid ones that open dialogs)
- `screenshot [main|overview|scene] [name.png]` -> saved in `HazardPay/My project/ClaudeBridge/screenshots/`, view with Read
- Console + compile errors mirror: `HazardPay/My project/ClaudeBridge/console.log`; live state: `ClaudeBridge/status.json`
- Commands queue while Unity compiles. After editing scripts, just send the next command; it runs after the reload.
- If the bridge itself is broken (compile error in an editor script), Unity needs focus once: `(New-Object -ComObject WScript.Shell).AppActivate(<Unity PID>)`.
- Test scene: `Assets/_Project/Scenes/TestRange.unity`, rebuilt by `exec HazardPay.EditorTools.TestRangeBuilder.BuildFromBridge force`.
- Compile check without the editor: Unity's Roslyn at `C:\Program Files\Unity\Hub\Editor\6000.5.9f1\Editor\Data\DotNetSdk` (no system .NET SDK installed).

## Locked design decisions (2026-12-19)
- Ship hub with terminal (sell, shop, planet select). Travel costs credits; Planet 1 free. The ship lands with the crew.
- 5 planets, each sells a new weapon: knife, pistol, SMG, sniper, assault rifle. A boss (summoned with a bought lure, at night) unlocks the next planet's coordinates.
- Quota per 3-day cycle, rising about 1.9x; missing it ejects the crew and ends the run (roguelite).
- Day/night cycle; night is harder but worth more; the ship launches at the end of night, and anyone left behind dies and loses carried loot.
- Inventory: slots + weight; two-handed heavy items (can't shoot while carrying); boss trophies need two carriers.
- Persistent XP from kills (shared with nearby teammates) is the meta progression; credits reset each run.
- Differentiate from Lethal Company: hunting and gunplay, the weapon/planet ladder, bosses, own art and tone.

## Technical decisions
- Networking: Netcode for GameObjects, Steam P2P via Facepunch.Steamworks transport. Build networked from day one.
- Host owns game state (credits, quota, timer, creature AI/health, loot). Clients request via RPC. Hit detection client-side for feel.
- All tunable stats in ScriptableObjects (`ItemData`, `WeaponData`, `CreatureData`, `PlanetData`, `GameBalance`).
- Unity Input System (new), NavMesh for creature movement.

## Current phase
Single-player playable prototype of the core loop is built (2026-12-19): `Assets/_Project/Scenes/Prototype.unity`, Windows build in `HazardPay/My project/Builds/Windows/`. Playtest checklist: `docs/PLAYTEST.md`. v0.2 "Hunt & Haul" built 2026-12-19 (interaction cone + highlight, carcass harvesting, hotbar + bag with sizes/weight, combat v2, settings). Plan and roadmap: `docs/PLAN.md`. v0.3 step 1 (flow) done 2026-12-19: ship stations (DepositChute, ShopItem rack via `Shop` offers, LaunchLever, StarMap, ContractMonitor), Q quick-heal, InputTracker (logs inputs per task to persistentDataPath/PlaytestLogs). Shop rack removed (user wants one shop: the terminal = one-page Company store). Movement fix: collisions can't add speed (JumpTester verified).
Step 2 in progress: Toon.shader + InkOutline.shader (URP FullScreenPassRendererFeature "InkOutline" on PC/Mobile renderers), ArtStyle (F10 cycles A toon+outlines / B plain / C toon), draft `docs/art/STYLE-GUIDE.md`. User picked A (cel-shaded) 2026-12-19. Then: LowPoly (procedural flat-shaded meshes) + PropKit props, junk heaps (obey no-stuck rules: upright box colliders, heights <0.35 or >=1.1, shared orientation, flush), scenery, ship dressing, moonlit night, UI theme (fonts in palette; UiKit cards/panels/key chips), `gameshot` bridge command (Game view incl. UI). Always rerun StuckScan + JumpTest after level changes. Blender not installed yet (needed for models; Claude writes bpy scripts; CC0 assets first; no accounts).
UI and naming pass done 2026-12-19 (user feedback: too much text on the start screen, disliked the old font and UI, "The Company" felt amateur): UI now follows the user's Risk of Rain 2 reference screenshots (slate bevel bars, olive + white-outline selection, navy panels, yellow numbers, big green health bar; palette in STYLE-GUIDE section 7), font Chakra Petch only. Names: employer **Tallow & Sons**, currency **scrip**, ship **Due Diligence**, store **Requisitions**, planets Dross / Sallow Mire / The Comb / Glassreach / Head Office, weapons Severance / Notary / Overtime / Auditor / Liquidator (office-job names), corporate-ladder ranks. All in `docs/NAMES.md` (user hasn't approved them yet); proper names live in `Core/Names.cs`. No instructions on menus: the ship's Notice Board + the HUD objective list teach the loop.
Creatures/characters/props pass done 2026-12-19 (user: "perfect the first world before moving to the next"): design sheets in `docs/art/CREATURES.md`. All four creatures are code-built low-poly bodies (`CreatureModels`) animated by `CreatureRig` (2-bone IK legs with planted feet and gait groups, jaws, boss arms, Lurker tail chain); the Creature AI feeds it a `RigPose` + velocity. Armour is now invisible colliders; weak points are faceted blobs. Contractor model `World/CrewModel` (joint skeleton, poses Standing/Sitting/Lying/FaceDown) is used for dead previous crews; first-person gloved hands + sleeves on the knife/pistol/patch kit. Dross props in `PropKit` (ShipWreck, RenderVat, Skull, Bones, SupplyPod, FloodlightTower, HazardSign, Barrier, CableSpool, FuelTank), placed by `WorldBuilder.BuildDrossSet` via `FindSpot` (clearance checks). StuckScan after: 0 level snags. Still no Blender; no third-party assets yet.
Level design research + proposal 2026-12-19 in `docs/LEVEL-DESIGN.md` (user feedback: too few enemies, random open map, walking is a chore, wants Lethal-Company-like structure and creatures with their own mechanics). Proposal: named sites with landmarks, the Rendering Plant interior, one rule per creature + a Siphon thief, daily contracts, a director, day conditions. User approved everything except daily contracts (rejected: do not add contracts/bounties). Build order, one at a time: 1 sites (DONE: `Core/Sites.cs` registry, `Core/WorldBuilder.Sites.cs` layouts, site-based `CreatureSpawner` with day/night residents + refill, `Creature.SetHome` leash, HUD arrival banner, `World/Blinker` beacons), 2 creature rules + Siphon + salvage (DONE: rules in `Creature` (OnScent, TerritorialWarning, AmbushTick hearing, ThiefTick), `CreatureRole.Thief`, `Content.Siphon` + salvage items, `ItemShape` loot visuals, `SiteInfo.Salvage`), 3 Rendering Plant interior (DONE: `Core/WorldBuilder.Interior.cs` (RebuildInterior each landing at x=300, own NavMeshSurface), `World/PlantDoor`, indoor darkness in `DayCycle`), 4 director + day conditions (DONE: `Creatures/Director.cs`, `Core/Conditions.cs`). All four steps built 2026-12-19; awaiting the user's all-in-one playtest (checklist at the end of docs/PLAYTEST.md). Also done: knife with real blade profile + wind-up/strike/follow-through slash + hit stop (`WeaponController.AnimateKnife`, hit resolves mid-swing); Shift Clock station (`World/ShiftClock`, `DayCycle.SkipToNight`, `Hud.FadeFromBlack`).
Look pass 2026-12-19 (user: "text sticks out", "add textures so they dont look like a webpage", "design the ship"): procedural triplanar surface detail (`TextureKit`, `Surface`, Toon.shader `_DetailMap`), lit WorldText shader, all world text via `SignPlate`/`Paint`/`ScreenText` (no floating labels), ship redesign in `Core/WorldBuilder.Ship.cs`. User then asked: do steps 2, 3, 4 and they will test everything in one go.
User chose to do art, sound, UI and flow BEFORE co-op: next is v0.3 "Look, Feel & Flow" (`docs/LOOK-AND-FEEL.md`), then co-op (v0.4). User priorities: minimal clicks (E is the single world-interaction key; tap = quick, hold = commit), track inputs per task, a clear art style, real characters/animation/sound.
- The Player GameObject is on layer 2 (Ignore Raycast) so camera rays don't hit the player's own capsule. Keep it that way.
- Playtest automation: `PlaytestCommands` (Status, BeginAndLand, KillAll, CollectLoot, SpawnAhead, Creatures, HitZoneTest, DebugInteract, LookAtNearestCorpse, SummonBoss...). Editor-script changes need Play mode stopped first (stop, refresh, play).

Prototype code map (`Assets/_Project/Scripts/`):
- `Core/` GameManager (run flow, quota, days), DayCycle (time + lighting), WorldBuilder (generates the level, ship, player at runtime), Content (all item/weapon/creature data in code), Progression (XP), Sfx (generated sounds), UIState, WorldPalette (materials)
- `Player/` movement, look, health, inventory, interactor, weapons, flashlight, PlayerRefs
- `Creatures/` Creature (AI + factory), CreatureSpawner, WeakPoint
- `World/` Interactable (Describe/Interact + highlight), WorldItem, Corpse (hold-E harvest), Ship, Terminal, SummoningPad
- `UI/` Hud (HUD, event feed, objectives, Esc/cursor), Menus (main menu, pause, tabbed settings, end-of-run report), BagUI (Tab), TerminalUI (Requisitions store with weapon stat bars), UiKit (IMGUI theme + widgets: Bevel, Button, Panel, Box, Header, BigBar, StatBar, Coin, Diamond, Stripes)
- `Creatures/CreatureModels` (bodies per role) + `CreatureRig` (procedural animation); `World/CrewModel` (contractor); `Core/LowPoly` also has Blob, Dome, Limb (pivot at base, for IK segments)
- PlaytestCommands for art checks: Showcase ("scuttler|rustback|lurker|boss[:gilded|:armored|:frenzied|:leader|:walk]"), RigPose, ClearCreatures, Find(name), SelectSlot
- `Core/Names.cs` all proper names (brand, currency, ship, stations, planets); PlaytestCommands.ShowScreen opens any menu for `gameshot`
- `Core/` also: Settings (PlayerPrefs), Noise (creature hearing), Fx (bursts, warning rings)
- `Creatures/` also: CreaturePack (attack token, leader), HitZone/HitResult/HitInfo, ArmorPlate
- `Editor/` ClaudeBridge, PrototypeBuilder (scene + Windows build), PlaytestCommands (bridge test commands), TestRangeBuilder
- Movement feel chosen: accel 14, friction 12, stopSpeed 3.5; mouse sensitivity 0.15 default (saved per user with [ ]).
