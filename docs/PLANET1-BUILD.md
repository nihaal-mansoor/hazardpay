# Building the rest of Planet 1

The user's order (2026-12-25): "build the whole planet then i will go section by section then test it out." This file is the brief everyone who works on it shares. The designs come from `docs/FINISH-PLAN.html`.

## How the planet is laid out

The Flats (Region 1, radius 220) lie in the middle with the ship. The other four regions (radius 175) sit around them, each 400 m from the ship behind its own gate and track: Bloomfen east, The Ribs north-east, Glass Dunes north, The Canopy west. Data: `Core/Regions.cs`.

## Rules for the code

- **Your own files.** Work in the files named in your task. If a shared file needs a change, make the smallest edit possible with the Edit tool (never rewrite or reformat it: others are editing at the same time) and list it in your report.
- **Check that it compiles** with `bash /e/Code/Game/tools/compile.sh` (a few seconds, no Unity needed). `tools/compile.sh Bellows` shows only lines that contain "Bellows". Errors in other people's files are theirs: wait and try again. Finish with 0 errors in yours.
- **Do not start Unity, a build or the game.** The main session does that. **No test suites and no test code**: the user tests by playing.
- Runtime files are Windows text; new files need no `.meta` (Unity makes it).
- Look at how the existing code does it before inventing: `Creatures/Brain/ChameleonBehaviour.cs` + `ChameleonBody.cs` (a calm-time module with its own modes), `Creatures/Creature.BullKiter.cs` + `BullKiterBody.cs` (a boss), `Core/WorldBuilder.Bloomfen.cs` (a region's plants).
- Code style: short comments that say why, no plan numbers, no mention of the conversation, C# 9, constants at the top of the class for everything tunable.
- Player-facing text: common words, short, no jargon, no numbers for weight. Currency is "credits". The company's voice (Mr. Wick) is cheerful.
- Nothing horror, no gore, no plain bugs.

## Animals

One file per animal in `Creatures/Species/`: a `SpeciesKit` (data, body, words), a `SpeciesRules` component (fighting and looks) and, if it has its own calm-time behaviour, a `BrainModule`. Read `SpeciesKit.cs`, `SpeciesRules.cs` and `Creatures/Creature.Rules.cs` first: they are the whole interface. The stubs there now are only so that it compiles: replace them, keep the class names and `Name`.

- **Host decides, everyone draws.** `SpeciesRules` is on every machine. A crewmate's copy gets the creature's position, its state (winding up, striking, staggered), `Rules.Mode`, `Rules.Point`, `Creature.Lift`, health and destroyed weak points, nothing else. So everything visible must follow from those (`Look`, `Pose`, `OnMode`) or be sent with `Cast` (a short effect). Never change health, positions or players on a crewmate's machine: check `IsHost`. A `BrainModule` only runs on the host.
- **Calm time**: the `Brain` (senses, awareness, grazing, fleeing). A module that wants to move the animal itself calls `Brain.Take(this)`, runs in `Drive` and gives it back with `Brain.Release(this)`. Fighting starts with `Creature.RulesFight(who)`.
- **Fair play**: an attack must be readable. Nothing strikes without a wind-up you can see and hear (0.5 s or more; the brain also enforces 1 s of visible warning before the first blow unless the animal was touched or shot), and moving well avoids it. One hit takes 15 to 35 of the player's 100 health, never all of it.
- **Every animal has one rule** the player can learn and use against it (it is written in the design). Make that rule obvious in how it looks and acts. The trick must pay: soft spot open, stunned, or not noticed.
- **Scary good and unpredictable**, but never random damage: vary timing, direction and choice of move.
- **Bodies** are built in code from `LowPoly` shapes with `Piece`, `Joint`, `Eyes`, `Weak` (sizes in metres, +z is forward, the body pivot sits at half the hit box height). The hit box is `bodySize`, scaled by the variant (`size` in `BuildBody` is the real one: build at the nominal size and scale by `k = size.y / nominal`). Style: Moebius and Scavengers Reign: big smooth simple shapes, a clear silhouette you know from 60 m, 3 to 5 flat colours that suit the region but stand out from its ground, one odd idea per animal. Never a jumble of small blobs, and no two faces lying in the same plane. Legs: `model.Rig.AddLeg` (feet plant themselves). Name the largest piece of the trunk's object "Body" or attach it first: the dead body is laid and carried by its trunk.
- **Colliders**: only the hit box, the capsule and weak points are made for you. Do not add colliders to pieces unless the design needs one (then remove it in `OnDied`).
- **Dead** (`OnDied`): remove rings, lights and effects; the body lies low and can be carried, towed or winched. Size and weight: `MassKg` (small 35 to 70, medium 120, large 380), a boss's box at most 2.2 x 1.8 x 3.6 m so it goes up the ramp: big scenery on its back breaks off.
- **Soft spots**: `Weak(...)`. Always open, or only during a wind-up and stagger. With health they can be destroyed (`OnWeakPointGone`).
- **Numbers**, so the climb fits the weapons the crew owns by then (knife 25 or so with x-times for a stab from behind, crossbow, pistol 18 a shot; from Region 3 the SMG 11 at 850 a minute; from Region 4 the Sniper Rifle 90; from Region 5 the Assault Rifle 24 at 600 a minute): ordinary animals have 60 to 90 health in Bloomfen, 100 to 180 in The Ribs, 130 to 260 in Glass Dunes, 180 to 320 in The Canopy; bosses 1,100 / 1,600 / 2,200 / 3,000 before their soft spots. A boss fight should take 3 to 6 minutes solo.
- **Residents** (`Residents(night)`): about 8 to 12 animals of both species together by day, 7 to 9 at night. Packs of three: `pack: true`.
- **Bosses** come when a lure is full, in the evening, and leave at 02:15 with their wounds kept. Three stages of a fight are enough: learn, answer, enraged (below half health: faster, one new twist).
- Sounds: reuse `Sfx` clips with fitting volume. A sound pass comes at the very end of the project.

## Regions

`Core/WorldBuilder.<Region>.cs` (what stands there) and `Core/Land.<Region>.cs` (the ground).

- `Land.Height` is a pure function: same on every machine, no random numbers but hash noise (`Fbm`, `VNoise`). It is called hundreds of thousands of times while the world is built: keep it cheap. Slopes steeper than about 45 degrees can't be walked. Pads (`Disc`, `Cap`) are exactly y = 0.
- Things that stand on the ground: on flat spots (`Land.IsFlat`) at y = 0, or on a slope at `Land.Height` minus enough to hide the base. Seeded `System.Random` only.
- **No getting stuck**: collision is upright boxes or capsules, obstacles are at least 1.1 m tall or have no collider at all, gaps between obstacles are at least 3 m or closed, nothing overhangs at head height with a collider (arches start above 6 m). Keep the track, the gate and the middle (where the track ends) clear: `NearReservedArea`, `NearRoad`.
- **No overlapping flat faces** (they flicker).
- The buggy must be able to drive across the region: 6 m wide ways between big things.
- Landmarks: two or three big shapes per region that you can navigate by from its gate. The gate view (from `region.Centre - region.EntryDir * 135` looking along `EntryDir`) must be a picture.
- Budget: up to about 700 objects per region; combine small repeated things (`StaticBatchingUtility.Combine`), `material.enableInstancing = true`.
- Small soft plants use `SoftPlant.Make` (they bend, the buggy drives through them).
- The air (tint, fog, light) of your region is in `Core/Regions.cs`: you may tune those four numbers.

## Report

End with a short report: what you built (one line per animal and per landmark), how each one is beaten, every shared file you touched and why, anything you left out or are unsure of. No praise.
