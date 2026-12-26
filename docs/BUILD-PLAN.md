# Hazard Pay: build plan for the hunting game (v2, milestones)

Design sources: `docs/HUNTING-PLAN.html` (the design), `docs/HUNTING-REVIEW.html` (the 12 changes, all taken with the recommended answer on 2026-12-21), `docs/HUNTING.md` (text).
This file is the only thing a build session needs. It is written so that cheap models can do the work.

## Start here (new session)

Paste this to start or resume:

> Continue the build in `docs/BUILD-PLAN.md`. Read only the sections "Start here", "How the main session works" and "Steps". Do the first unticked step.

> **2026-12-24, user's rule: Opus 5.6 for everything**, main session and agents. Ignore every Sonnet and Haiku entry below.

**Recommended main-session model: Sonnet** (`/model sonnet`). The main session only dispatches agents and reads short reports, so it does not need a bigger model. The hard thinking happens inside the Opus agents named below.

## How the main session works (token rules)

1. **Never do a step yourself.** Dispatch one agent per step with the Agent tool, using the agent type and model in the Steps table. Always set `model`.
2. **One agent at a time.** Steps run in order. Two agents in Unity at once caused editor hangs. (The Blender-only art step is the one exception.)
3. **Short prompts.** The spec is in this file, so the prompt is only:
   > You are building step `<ID>` of Hazard Pay. Read `E:\Code\Game\docs\BUILD-PLAN.md`: the section "Shared rules" and every task section listed for your step: `<sections>`. Don't read the rest of the file. Do the step, make its tests pass, append your "In the game" note, and send the final report (25 lines at most).
4. **Don't read code or re-run tests yourself.** Trust the agent's report. If a report says tests failed or work is unfinished, send the same agent a follow-up with SendMessage (it keeps its context) rather than starting a new one.
5. **After each step:** tick its box in the Steps table and add one line under "Log" (date, result, anything left open). Nothing else.
6. **At a gate (🎮):** stop. Give the user the gate's playtest list and wait for their feedback. Don't start the next milestone until the user says so.
7. **If Unity hangs:** see "If Unity freezes" in Shared rules. Kill only Unity, `bee_backend` and `Unity.ILPP.Runner`.
8. **Don't read CLAUDE.md again** if it is already in context, and never read the task specs for steps you aren't dispatching.
9. When M5.1 is done, the main session puts the PC to sleep (see the 2026-12-24 Log entry). Never before that, and no watchdog script.

**Which model does what, and why:**

| Model | Agent type | Used for |
|---|---|---|
| **Haiku** | `general-purpose` | Running test suites, builds, smoke tests, reports. No design, no new code beyond one-line fixes. |
| **Sonnet** | `general-purpose` | All normal feature code with a written spec: map, creatures on an existing brain, weapons, stations, UI, store, saves. |
| **Opus** | `general-purpose` | Only where the structure has to be right first time: the brain's skeleton, the Stalker, and network ownership of physics objects. 5 steps in total. |
| **Haiku** | `Explore` | Only if an agent's report leaves a factual question about the code ("where is X?"). Never for building. |

## Steps

Tick `[x]` when a step's report says its tests pass. "Sections" are the headings in this file that the agent must read.

### M0 · Safe ground

| ✓ | ID | Step | Model | Sections to read |
|---|---|---|---|---|
| [x] | M0.1 | **User, not an agent:** close Unity and VS Code, run `chkdsk D: /f` as administrator. Optional: move the project to E: (if moved, replace the `E:\Code\Game` paths in this file first). | - | - |
| [x] | M0.2 | Finish testing organs + cut table and the buggy systems | Sonnet | `M0.2`, `T3`, `T4`, and the notes "T3 status" and "T4 · Buggy systems: status" |

### M1 · First hunt

| ✓ | ID | Step | Model | Sections to read |
|---|---|---|---|---|
| [x] | M1.1 | Map: The Flats, feature flags, a closed gate to Region 2 | Sonnet | `T7`, `T7 changes` (do part **a**) |
| [x] | M1.2 | Brain skeleton: wind, senses, awareness + tells, herds, the Brain hook | **Opus** | `T5`, `T5 changes` (do part **a**) |
| [x] | M1.3 | Kiter herds | Sonnet | `T10` (item 1 and its tests only), `T10 changes` |
| [x] | M1.4 | Crossbow, hand sled, cutting in orbit | Sonnet | `N1`, `N2`, `N3` |
| [x] | M1.5 | Co-op: bodies, carrying, cut table, ship stock | **Opus** | `S1`, `T12` |
| [x] | M1.6 | Test run + build + smoke test | Haiku | `T13` |
| 🎮 | Gate 1 | **User plays solo, 15 min:** stalk a Kiter herd from downwind; kill with the knife, then buy and use the crossbow; carry a body and use the sled; cut in orbit; sell. Questions: is one day fun? How many bodies fit in a day? Does carrying feel good? | - | - |

### M2 · The long haul

| ✓ | ID | Step | Model | Sections to read |
|---|---|---|---|---|
| [x] | M2.1 | Map: Bloomfen (Region 2), its pass and gate | Sonnet | `T7`, `T7 changes` (do part **b**) |
| [x] | M2.2 | Tow hook; buggy issued the morning after the quota is paid | Sonnet | `N4` |
| [x] | M2.3 | Deeds and the deed-gated store | Sonnet | `T8` (items 1, 2, 5, 6 and their tests), `T8 changes` |
| [x] | M2.4 | Save at launch, Continue on the main menu | Sonnet | `N5` |
| [x] | M2.5 | Co-op: buggy, seats, fuel, damage, tow, sled, deeds | **Opus** | `S2`, `T12` |
| [x] | M2.6 | Test run + build + smoke test + zip | Haiku | `T13` |
| 🎮 | Gate 2 | **User + a friend, one full 3-day cycle:** pay the quota, get the buggy, haul a full bed home, tow a big body, run out of fuel once on purpose, quit after a launch and use Continue. | - | - |

### M3 · Hunted

| ✓ | ID | Step | Model | Sections to read |
|---|---|---|---|---|
| [x] | M3.1 | Rest of the brain: needs, memory, grudges, food chain, scavengers | Sonnet | `T5`, `T5 changes` (do part **b**) |
| [x] | M3.2 | The Chameleon | Sonnet | `T10` (item 2 and its tests only), `T10 changes` |
| [x] | M3.3 | The Stalker, co-op included | **Opus** | `T6`, `T6 changes` |
| [x] | M3.4 | Test run + build + smoke test + zip | Haiku | `T13` |
| 🎮 | Gate 3 | **User + a friend, two nights out:** look for glimpses; get pinned and rescued; get pinned alone with and without a flare; let it take a gun. Question: does it feel hunted, or cheated? | - | - |

### M4 · The boss

| ✓ | ID | Step | Model | Sections to read |
|---|---|---|---|---|
| [x] | M4.1 | Vat, recipes, the lure, the summon | Sonnet | `T9`, `T9 changes` |
| [x] | M4.2 | The Bull Kiter | Sonnet | `T10` (items 3, 4 and their tests), `T10 changes` |
| [x] | M4.3 | Survey Licence, Field Guide, Record Wall, learned cut lines | Sonnet | `T8` (items 3, 4 and their tests), `T8 changes`, `N8` |
| [x] | M4.4 | Co-op sweep: vat, lure, licences, records, the two-copy test of everything | **Opus** | `S3`, `T12` |
| [x] | M4.5 | Test run + build + smoke test + zip | Haiku | `T13` |
| 🎮 | Gate 4 | **User + a friend:** Region 1 from first kill to the Bull Kiter, then drive into Region 2. | - | - |

### M5 · Ship it

| ✓ | ID | Step | Model | Sections to read |
|---|---|---|---|---|
| [x] | M5.0 | Dev test menu (F9), launchers, and the playtest guide for the user | Sonnet | `N9` |
| [x] | M5.1 | Full regression, build, smoke test, zip, written report in `docs/test-results/` | Haiku | `T13` |

### Later (not in this plan)
Regions 3–5 (their creatures are designed with the user first) · importing Blender models (after the user approves the renders in `docs/art/renders/hunt/`) · sound, last.

### Log
- 2026-12-25 night: **all of Planet 1 is built and has never been played** (user: "build the whole planet then i will go section by section then test it out"; Claude's preselected picks in `docs/FINISH-PLAN.html` were used). Regions 2 to 5 with eight animals and four bosses, the new cutting ("open it and pull"), the modelled teal and gold Kiter and Bull Kiter, Sniper Rifle, Assault Rifle, Quiet Boots, Gas Mask, and the end of the planet in the shift report. Checked: it compiles, the Windows build is made, and still pictures of every animal, every opened body and every region were looked at. Next: the user goes through `docs/PLAYTEST-PLANET1.md` region by region; sound comes last. Brief for more animals or regions: `docs/PLANET1-BUILD.md`. Nothing committed.
- 2026-12-25 21:15: the user played the 06:06 build: "This looks okay. Better than previous version." They did not understand the green dot in the cut (the bile sac): it is red now and the game says what bursting it costs. `Play-dev.bat` starts with 15,000 credits and the whole store open. The user wants the game finished until it is fully playable: **`docs/FINISH-PLAN.html` waits for their answers** (eight animals and four bosses for Regions 2 to 5, the cutting, the Kiter colours, what first). Do not build those before they answer.
- 2026-12-25 06:10: **the user does the testing from now on** (no suites, smoke tests or play sessions by Claude unless asked; the test steps in this file are switched off with it). The build of 06:06 has every fix since the first playtest and has not been started by anyone; copies in `Builds/Milestones/M7-first-hour/` and the co-op zip. The last test run was stopped after 14 of 18 suites: results and three open failures under "Checks" in `docs/test-results/first-hour-2026-12-25.md`. Nothing committed.
- 2026-12-25: **the first hunt works from the ramp to the first sale, played with real keys** (walk, sneak, stab, drive, load, table, cut, sell): times and the bugs found that way in `docs/test-results/first-hour-2026-12-25.md`, rules and tests at the end of CLAUDE.md. New besides the fixes: an objective line that teaches the loop, a sneak attack with the knife, headlights, plants and small animals give way to the buggy. Next: the user's second playtest and their answers to `docs/CUTTING-PLAN.html`, then the cutting redesign with real models.
- 2026-12-24: the user's first real playtest failed on hauling, the table, the cut marks and blood. Buggy from the first landing, herds near the ship, one-press placing, a visible cut line and far less blood are done; details at the end of CLAUDE.md. Next: the user's answers to `docs/CUTTING-PLAN.html`, then the cutting redesign with real models.
- 2026-12-24: **M5.1 done: the build plan is finished.** Report `docs/test-results/REPORT-2026-12-24.md`; build `Builds/Milestones/M5/`, zip refreshed with the launchers; smoke test 0 exceptions with and without `-dev`; `Online all` 76/0; every solo suite 0 fail in its final run. Seen: Crossbow Quiet failed once, passed on rerun (supposedly fixed in M4.4, so still flaky); ZFightScan 3 pairs on the cut table (Top against Rim and Tray); engine error 6x `GetRemainingDistance` at `Creature.Brain.cs:102`, not investigated. Not tested: Relay, 3-4 players, two real people, feel. Next: the user's playtest with `docs/PLAYTEST-HUNT.md`. Postponed: frame rate limit + VSync. To confirm: `GameManager.FinalBossRegion`. Nothing committed.
- 2026-12-24: M5.0 done (F9 test menu with 27 buttons, only in the editor or with `-dev`, host or solo: `Core/DevMode.cs`, `Core/DevActions.cs`, `UI/DevMenu.cs`; `Play.bat`, `Play-dev.bat`; guide `docs/PLAYTEST-HUNT.md`). Old test keys F5-F8 and F10 worked in release builds and are now behind the same gate. Normal play starts with 0 credits, `-dev` with 500 and its own save. DevCommands 27/27, other suites run 0 fail, build + smoke test 0 exceptions with and without `-dev`. F9 not pressed by hand. Zip and milestone folder are refreshed in M5.1.
- 2026-12-24: M4.5 done (`Builds/Milestones/M4/`, 160 MB, zip refreshed; smoke test 0 exceptions). All solo suites 0 fail, `Online all` 76/0 on the new build; index in `docs/test-results/_summary.txt`. Unity crashed once (12:21, play entry); cut-off suites were rerun. The build tool leaves `Assets/Resources/PerformanceTestRun*.json` behind: check before committing. Gate 4 not stopped at.
- 2026-12-24: M4.4 done (S3 co-op sweep: vat, cans, lure, boss, licence, records, Stalker, thieves, Chameleon stare with two copies). `Online all` 76/0 on one PC, all solo suites 0 fail, build + smoke test 0 exceptions. Both flaky tests were game bugs and are fixed: Roadside 6/10 to 21/21 (the crewmate's wheels drove on the host's body copies), Sled Pull 27/27 (buried walls between terrain chunks, rope pulled too high). Also fixed: trophy stuck in the hatch, body thrown off the sled at hand-over, slow gaits crawling at high fps. **Open:** after a hard kill a crewmate can't rejoin over direct IP (quit and rejoin works); gear syncs every 2 s, so quitting right after a change can lose or double an item; `StartJumpTest` makes 0 jumps on the new map and checks nothing; a shoved Rustback flies about 12 m; crew kills read "Contractor 2"; no real buggy headlights. Not verified: Relay, 3-4 players, two real people. Unity crashed twice more (10:21, 11:42), no project code in the stacks. If port 7777 is refused, restart Unity.
- 2026-12-24 08:45: the build stood still from 00:43 (the Claude process ended while the M4.4 agent waited for its final player build; cause not found) until 08:40. Windows Update restarted the PC at 05:35 and Windows blue-screened once while booting (0x3B again). No damaged files. Backup: `E:\HazardPay-backup-2026-12-24-0845`. M4.4 resumed at its last item: final build, smoke test, note and report.
- 2026-12-24: **User decision (replaces "no automatic sleep" of 2026-12-23): finish through M5.1, then let the PC sleep.** No watchdog and no hook. The main session does it once, as its last action after M5.1 is ticked and the final summary is written: check that no agent, build or game copy is still running and that `tools/.unity-lock` is gone, then start this detached (60 s delay): `Start-Process powershell -WindowStyle Hidden -ArgumentList '-NoProfile','-Command','Start-Sleep 60; Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.Application]::SetSuspendState("Suspend",$false,$false)'`. Never sleep the PC before that. The frame rate limit + VSync setting is postponed by the user (the game has no cap today).
- 2026-12-23 23:20: **Windows blue-screened at about 14:07 (0x3B, access violation, twice in 35 s) in the middle of M4.4**, which stood still until 23:15. Source files are intact; the wiped `ProjectSettings/ProjectAuditorSettings.asset` was restored. Backup: `E:\HazardPay-backup-2026-12-23-2320` (source, docs, git; no Library or Builds). The PC looks unstable, not the project: i9-14900K, and in 14 days Defender, PowerShell, Windows Update and Unity all crashed with memory errors. This probably explains the Unity crashes logged above better than the pipeline package. Hardware checks are the user's to do. If a crash happens: check changed files for NUL bytes before continuing. M4.4 resumed.
- 2026-12-23: M4.3 done (licences, Field Guide, Record Wall, learned cuts: `Core/GameManager.Bosses.cs`, `Core/HuntRecords.cs`, `World/RecordWall.cs`, `hunt_records.json`; boss wounds, licence and deed now per region). Progression 10/0, Save 6/0 + menu, Organ, Vat 11/0, Region1 19/0, Map, Equipment, Mechanics, AiPlaytest 7/0. **For the user to confirm: planet travel opens with the last BUILT region's licence (Region 2, Burrow Mother), because Regions 3-5 do not exist yet; one property, `GameManager.FinalBossRegion`.** Open for S3: licence, records and learned cuts untried with two copies; a crewmate's kills are recorded by the host only. Playtest: blind zigzag cuts (Chameleon) may be hard to learn; the SMG is announced as "on order" but is not in the store; species page in the Field Guide not checked by eye.
- 2026-12-23: M4.2 done (Bull Kiter: `Creatures/Creature.BullKiter.cs`, `BullKiterBody.cs`; updraft, neck slam, charge; 900 kg carcass with a boss heart). Region1 all pass incl. Boss 7, Brain 14/0, Vat 11/0, Equipment, Mechanics, Systems 0 fail, Save 5/0, Progression 8/0; AiPlaytest DayFleeTest failed once when run after other suites in the same session, 7/0 from a fresh landing (cause not confirmed). Hook for M4.3: `World.Carcass.BossBroughtAboard` (make the handler idempotent, check `SpeciesId`). **For M4.3: a Region 2 lure still calls the Burrow Mother, whose kill earns `RegionBoss1` and shares wounds and `BossDefeated`, which blocks the Bull Kiter.** Open for S3: boss untried with two copies. Bladder glow very bright (placeholder).
- 2026-12-23: M4.1 done (vat, recipes, lure sac with heat meter, boss summon: `World/Vat.cs`, `World/LureSac.cs`, `UI/VatScreen.cs`, `Core/Recipes.cs`; old pad and bought lure off via `Features.LurePad`). Vat all pass, Carry 16/0, AiPlaytest, Brain, Region1, Organ, Mechanics, Coop Offline, Progression, Save, Equipment 0 fail; ship WalkTest had 2 stalls that predate this step (waypoints inside the launch lever and the cut table), waypoints moved, now 0 stalls. Hook for M4.2: `LureSac.BossFor(region)` still returns the Burrow Mother. Open for S3: vat and lure untried with two copies; expectations changed in `CoopCommands` Online Cut/Sell (ruined organs stay in stock) not run yet. Not run here: Stalker, Vehicle, Sled, Crossbow, Map (M4.5). Recipes are per run until M4.3. Save and Progression must start from a fresh landed state. Nobody has walked a sled or a carried body through the ship since the vat went in.
- 2026-12-23: M3.4 done (`Builds/Milestones/M3/`, 160 MB, zip refreshed; smoke test 0 exceptions). Final results: Vehicle pass, Systems 38/0, Carry 16/0, Organ 10/0, Map 26/0, Brain 14/0, Stalker 15/0, Region1 13/0, Progression 8/0, Save 5/0, Crossbow 7/0, Equipment 19/0, Mechanics 33/0, AiPlaytest 7/0. **Sled Pull is flaky (failed the first run in both M3.2 and M3.4, 6/0 on each rerun): for S3 to look into.** Progression Quota failed once while suites overlapped, then passed 2 standalone runs. Two-copy tests were not run here. Unity crashed twice entering Play mode, no project code in the first stack, no stack for the second; the `com.unity.pipeline` package runs a server in the editor and is a suspect, not proven. Gate 3 not stopped at.
- 2026-12-23: M3.3 done (Stalker, co-op included: `Creatures/Stalker/`, `Creature.Stalker.cs`, `Editor/StalkerCommands.cs`). Stalker 15/15, two copies `Online Stalker` 7/7, build + smoke test 0 exceptions, other suites run 0 fail. **Open for S3: `Online all` `Roadside` (crewmate drives into a carcass) failed 2 of 4 runs by small margins (body 1.0 m vs >1; buggy 11.1 m vs >12); cause unknown, not shown to predate this step.** Also open: placeholder body, buggy has no real headlights (a front cone counts as light), no Relay or 3-4 player test, strike frequency needs a human playtest.
- 2026-12-23: M3.2 done (Chameleon: `Creatures/ChameleonBody.cs`, `Brain/ChameleonBehaviour.cs`, `Creature.Chameleon.cs`; Region1 pass incl. Chameleon 6/6, Brain 14/14, other solo suites 0 fail; Sled Pull flaked once on speed jitter 6.6 vs 6, then 6/6). Vehicle suites not run (M3.4). Open for S3: ambush and hunting host only, replicas do not show the coil before a strike on a Kiter, a crewmate's stare is judged by body facing.
- 2026-12-23 07:40: **User decision: no automatic sleep.** `tools/sleep-pc.ps1`, its watchdog and its Stop hook are deleted; ignore every other entry here about `-WatchIdle`, `-Cancel` or `-Arm`. The user is away, connecting over AnyDesk. Run straight through M5.1; when it is ticked, give the final summary and leave the PC on. No commits.
- 2026-12-22: M1.3 done (Kiter herds; Region1 7/7, Brain 5/5, AiPlaytest 7/7, Equipment and Mechanics 0 fail). Open: Director night hunts can still bring Scuttlers into Region 1; bladder glow very bright (placeholder); replicas show no Kiter tells until S1.
- 2026-12-22: M1.4 done (crossbow, hand sled, cutting in orbit; Crossbow 7/7, Sled 6/6, Organ 10/10, old suites pass). New shared test runner `Editor/TestRun.cs`. Always `stop`/`play` before `BeginAndLand` (BeginRun ignores a second call). Open: all three offline only (S1/T12 sync); Scuttler carcass (1 m) overhangs the 0.8 m sled deck; pay day does not sell bodies kept in the hold.
- 2026-12-23: M1.5 done (S1 co-op: bodies, carrying, lift together, cut table, ship stock, sled, bolts; pattern in `Net/NetCarryable.cs`, how-to in the S1 note). Solo suites all pass; `CoopCommands.Offline all` 6/6; two copies on one PC `CoopCommands.Online all` 18/18. Not tested over Relay or with 3-4 players. For S2: limb poses of carried bodies, buggy/bed/tow hook/deeds/saves, pay day selling kept bodies. Gameplay: a Scuttler slides off the rear of the sled deck; loaded sled uphill is slow (1.5 m/s).
- 2026-12-23: M1.6 done. All 11 suites 0 fail (results in `docs/test-results/`), build OK, smoke test 0 exceptions. First playable hunting build: `Builds/Milestones/M1/`; zip refreshed. CoopCommands Online (two copies) was not rerun in this step. Gate 1 is not stopped at (user asleep; straight through to M5.1).
- 2026-12-23: M2.1 done (Bloomfen: ridge, entry pass, gate to The Ribs, per-region ground tint, flora, NavMesh baked at landing when unlocked + NavMeshLink). MapCommands 27/0, StuckScan 0 snags, DriveBloomfen pass, other suites 0 fail. Open: StuckScan only samples Region 1; a road lamp near a hairpin snagged the drive bot once; no water visual; Bloomfen species are placeholders (T10); `RegionsUnlocked` + NavMesh bake host-only (S2).
- 2026-12-23: M2.2 done (tow hook `Vehicles/BuggyTow.cs`: 2.5 m rope, snaps above 14 m/s or 2 s stuck, tow wear 15% per 50 m above 6 m/s; `GameManager.BuggyEarned`, buggy issued at the landing after the cycle-1 quota is paid). SystemsRun 39/0, other suites 0 fail. Open: hook is offline/host only (S2); check by hand that a lifted body does not hide the hook prompt; steep-slope towing untested; do not run VehicleCommands.Run and SystemsRun together.
- 2026-12-23: M2.3 done (`Core/Deeds.cs`, store gated by deeds, `NetGame.DeedMask`, ShipPA line queue; ProgressionCommands 8/8, other suites 0 fail). Pistol is now behind `RegionBoss1`, earned for now by killing the Burrow Mother (`OnBossKilled`): M4.3 must move it to the boss carcass and add the licence. Open: deed mirroring not run with two copies; `Deeds.EarnedOrder` not shown on any screen; night-launch deed counts only the host. Do not send `exec` with an empty argument (hung the bridge once).
- 2026-12-23: M2.4 done (`Core/RunSave.cs`: `run_save.json` v1 in persistentDataPath, saved at BeginRun, at Land (marked landed) and when a launch completes; Continue on the main menu; corrupt saves rejected; test/editor/smoke saves use their own files). SaveCommands 5/5 + Menu 2/2, other suites 0 fail (Systems Hook checks flaked once: `snapped stuck`). Open for S2: crewmates' bags are not saved (`players[]` list is ready), co-op Continue untested with two copies. Not yet checked in a real build. Items are saved by display name.
- 2026-12-23: Unity hung at 04:57 during the M2.5 build ("volume externally altered" on D:). Main session backed up source + docs to `E:\HazardPay-backup-2026-12-23`, killed and restarted Unity (a stale `Temp/__Backupscenes` makes Unity wait on a "Recovering Scene Backups" prompt: move it away before starting). No drive errors since.
- 2026-12-23: M2.5 done (S2 co-op: `Net/NetBuggy.cs`, seats, fuel, damage, tow, bed cargo ride, limb poses, regions, deeds, crew gear in the save, co-op Continue). Two copies on one PC: `CoopCommands.Online all` 47 PASS / 0 FAIL twice; Offline 8/0; all solo suites 0 fail; build + smoke test OK (05:59). One unreproduced flake: Drive200 lost all 3 bodies once right after the restart (diagnostics added: `NetBuggy.LastRideEnd`, CargoSampler `tilt=`/`leftAt=`). For S3: jerry can local only, sled-in-bed does not ride, winch while a client drives, crewmate clearing the bag overwrites saved gear, no Relay or 3-4 player test.
- 2026-12-23 06:10: PROJECT MOVED to `E:\Code\Game` (user request; internal NVMe). All paths in this file, CLAUDE.md and the tools now point there. The old D: copy is a frozen fallback: never work in it. Unity opened from E:, compiled, landed a run: 0 errors. M2.6 was interrupted by the move and is redone from E:.
- 2026-12-23: M2.6 done from E: (build 84 s, 160 MB; `Builds/Milestones/M2/`; smoke test 0 exceptions; zip refreshed). Suites were run in M2.5 on the same source, not again here. Gate 2 not stopped at.
- 2026-12-23: M3.1 done (needs, memory, grudges, softmax choice, food chain, scavengers, carcass thieves; Brain 14/14, all other suites 0 fail). Open for S3: thieves ignore bodies carried by remote crewmates, client-pulled sleds and client-driven beds; none of it tried with two copies. Scuttlers list Kiters as prey but share no region yet; the eaten fraction is not saved. C: was full during this step; since freed to ~90 GB.
- 2026-12-23 07:25: paused before M3.2 so the user could eject D: and reopen VS Code on `E:\Code\Game`. M3.2 was not started (no files changed). Next: M3.2, then straight through to M5.1 with no gate stops. The user wants the PC to sleep only when the build is done: start the watchdog with `tools\sleep-pc.ps1 -WatchIdle -IdleMinutes 40` (it is off now) and after M5.1 run `-Cancel` then `-Arm`. No commits.
- 2026-12-22 night: the user is asleep; run straight through M5.1 with no stops. Windows sleep is set to never; the idle watchdog is at 40 min. **When M5.1 is ticked: give the final summary, then run `tools\sleep-pc.ps1 -Cancel` and `tools\sleep-pc.ps1 -Arm` so the PC sleeps.** No commits (the user pushes to GitHub after playing).
- 2026-12-22: M1.2 done (brain skeleton; Brain 5/5, AiPlaytest 7/7, Equipment 19/19, Mechanics pass). Open for M3.1: scavenger module must restore "Scuttlers come ready to fight at carcass smell"; a hit Scuttler in a fleeing pack fights alone; crewmates' carried carcass has no smell until co-op sync; no grass sway.
- 2026-12-22 (STOPPED by the user to eject the SSD; Unity closed cleanly, watchdog cancelled, no agents running): M0.1, M0.2 and M1.1 done and ticked. **M1.2 (Opus brain skeleton) is HALF-WRITTEN and the project does NOT compile**: `Creatures/Brain/` has BrainProfile, Senses, Awareness, BrainModule, Herd and Brain; Brain.cs calls hooks on `Creature` that aren't added yet (`BrainSenseScale`, `BrainWantsFight`, `BrainCalm`, `BrainProvoke`), plus Herd.cs reports "type Brain not found". No tests, no Wind.cs, no BrainCommands, no "In the game" note yet. To resume: restart Unity, then send a NEW Opus agent for M1.2 and tell it that partial files exist in `Creatures/Brain/` to finish, not restart (the old agent's transcript is at the task output path, but a fresh agent is simpler). Then M1.3 onward. The user's "no stops at the gates" decision still stands; re-arm the sleep (`sleep-pc.ps1 -WatchIdle`) when restarting.
- 2026-12-21: **User decision: run M1 to M5 straight through with no stops at the 🎮 gates** (the user wants one playable build with every new mechanic at the end; the Haiku test/build step after each milestone still runs). The PC sleeps when the build finishes (`sleep-pc.ps1 -Arm` after the final message) and via `-WatchIdle` if tokens run out. No commits.
- 2026-12-24: Planet 1 economy (user's decisions, `docs/ECONOMY-PLAN.html`) and eight new items (`docs/ITEMS.md`) built. Solo suites pass one per fresh session; two copies: `Online Items` 11/11, `Online all` 84/87, and the three others pass alone (Drive200 check updated for strapped bodies). Build + smoke test 0 exceptions; copy in `Builds/Milestones/M6-economy/`, zip refreshed. Spawner fix: a landing could start almost empty. Open: `NewItemCommands:Thieves` failed 1 of 7 repeats in one session (the thief never came within 60 s). Next: the user plays three solo days; compare `PlaytestLogs/economy-*.csv` with `tools/economy/sim.py`.
- 2026-12-21 21:xx: M0.1 done (chkdsk read-only scan of D: found no problems). M0.2 done: Organ 7/7, Systems 21/21, Vehicle, Carry, Equipment, Mechanics all pass; StuckScan 0 snags. Fixed buggy ram damage (speed² × 1.2). Open: a prop at about (10, -10.5) snags a U-turn north of the buggy pad; `QuotaSafe()` leaves QuotaPaid at 1,000,000 until the next BeginAndLand.
- 2026-12-21 06:30: A1 (concept renders, awaiting user feedback), T1 (buggy core) and T2 (physical carcasses) done and tested. T3 (organs, cut table) and T4 (buggy systems) written and compiling (0 errors), not fully tested: that is M0.2.

## Decisions in force

- **Round 2 (defaults):** cut aboard the ship; the Stalker grows from every kill it makes and the growth lasts the whole run; killable but close to impossible; a stolen gun drops when light drives it off; super rare organ 1 in 200; cargo can bounce out of the bed.
- **Review (2026-12-21):** crossbow unlocked by the first kill; tow hook + hand sled; a belt flare breaks the Stalker's pin; the cut table works in orbit; the buggy is issued the morning after the first quota is paid in full; the Stalker makes one kill a night and its first shot each night misses; burst and nicked organs make fuel; each species has its own cut, learned in the Field Guide; the run is saved at every launch; Regions 1 and 2 are built first; co-op sync is built as we go; the user playtests at every gate.
- **Unity hang lesson:** a force-killed Unity can leave its compiler (`bee_backend`) behind, so the next Unity waits forever on "compiling". Fix: kill Unity, `bee_backend` and `Unity.ILPP.Runner`, delete `Temp/UnityLockfile`, restart. In Unity 6.5 the live log is the bridge's `console.log`.
- The task sections A1, T1 and T2 below are **done**; they are kept only as reference for what exists.

---

## Shared rules (every agent reads this)

**Project.** Unity 6 (6000.5.9f1) URP co-op FPS. The project is at `E:\Code\Game\HazardPay\My project`, and game code lives in `Assets/_Project/Scripts/`. Namespaces start with `HazardPay.` (`HazardPay.Core`, `.World`, `.Player`, `.Creatures`, `.UI`, `.Networking`, `.EditorTools`). Almost everything is built from code at runtime (`Core/WorldBuilder*.cs`); scenes hold little. Item, creature and shop data live in code (`Core/Content.cs`, `Core/Shop.cs`).

**Don't read CLAUDE.md in full** (it's huge); everything you need is here. Don't read big files whole either: `Creatures/Creature.cs` is 1,700 lines, and `GameManager.cs` and `PlayerInventory.cs` are about 900. Use Grep to find the method, then Read with offset/limit.

**Driving Unity** (the editor is open; you control it through a bridge):
```
powershell -ExecutionPolicy Bypass -File "E:\Code\Game\tools\unity.ps1" <command>
```
- Commands: `ping`, `status`, `refresh` (import and compile changed scripts), `play`, `stop`, `save`, `hierarchy`.
- `exec <Namespace.Type.Method> [one string arg]` runs a public static method that returns a string; use it for tests.
- `gameshot [name.png]` takes a Game-view screenshot to `HazardPay/My project/ClaudeBridge/screenshots/`. View it with Read.
- The command prints its result plus new Console lines. Compile errors are mirrored in `HazardPay/My project/ClaudeBridge/console.log`; the full log is `%LOCALAPPDATA%\Unity\Editor\Editor.log` (search for `error CS`).
- After editing **runtime** scripts: `refresh`, then check for `error CS`. After editing **Editor** scripts: `stop` first, then `refresh`, then `play`.
- Commands queue while Unity compiles; just send the next one.
- A landed test state: `exec HazardPay.EditorTools.PlaytestCommands.BeginAndLand` (in play mode).
- Useful existing test hooks: `PlaytestCommands.Status`, `KillAll`, `SpawnAhead`, `Creatures`, `ShowScreen`, `UseTarget`, `FaceNearest <Type>`.

**Unity lock (two agents share one editor).** Before any `play`/`stop`/test session, check `E:\Code\Game\tools\.unity-lock`.
- If it exists and is younger than 15 minutes, wait 60 seconds and check again (up to 20 tries).
- Then write your task ID into the file, do your play-mode work, and delete it when done.
- `refresh` (compile only) doesn't need the lock.
- Never stop play mode while another agent holds the lock.

**Compile hygiene.** The other agent shares the compiler, so keep the project compiling at every step and make changes in small compiling chunks. If errors appear in files you don't own, wait 3 minutes and re-check; don't edit their files. Never leave errors behind.

**If Unity freezes** (no response for more than 5 minutes, `ping` times out):
```
Stop-Process -Name Unity -Force
Remove-Item "E:\Code\Game\HazardPay\My project\Temp\UnityLockfile" -ErrorAction SilentlyContinue
Start-Process "C:\Program Files\Unity\Hub\Editor\6000.5.9f1\Editor\Unity.exe" -ArgumentList '-projectPath "E:\Code\Game\HazardPay\My project"'
```
Then `ping` until it answers (about 2–4 minutes).

**If Unity crashes, or a restart stops at a "Recovering Scene Backups" window** (`ping` never answers): stop Unity, move (don't delete) `HazardPay\My project\Temp\__Backupscenes` to your scratchpad, remove `Temp\UnityLockfile`, then start Unity as above. The live editor log is `HazardPay\My project\Logs\Editor.log`. On 2026-12-23 Unity crashed twice while entering Play mode (once after 49 entries, once 3 minutes after a fresh start), so it can happen at any `play`: if `ping` stops answering after one, check whether Unity is still running before waiting. Don't enter Play mode more often than the tests need, and restart Unity cleanly before a build.

**Rules:**
- **Tests are silent.** The bridge's `play` mutes audio. Never play sound otherwise.
- **No git commits.** No Artifacts or cloud documents. No new packages or accounts.
- **No Blender exports into Unity.** Models are code-built placeholders (see `Core/LowPoly.cs`, `World/PropKit.cs`) until the user approves art. Name placeholders clearly (e.g., `BuggyPlaceholderModel`).
- **Player-facing text** follows the UI rules: as little UI as possible, common game words, no numbers for weight. Use the existing toast/prompt helpers (`UI.Hud.Toast`, `UI.HudView` prompts, `ShipPA` for the company voice "Mr. Wick").
- The player GameObject is on layer 2 (Ignore Raycast); keep it that way.
- **Interaction:** E is the single interaction key (tap = quick, hold = commit). Keys go through `Core/Keys.cs` (`GameKey`). World interactions subclass `World/Interactable` (`Describe` + `Interact`).
- **Look gotchas:** set shader colour globals with `Look.SetColour`, and any camera made in code needs `GetUniversalAdditionalCameraData()`.
- **Co-op:** the host owns game state. In your task, keep single-player working and keep the host-authority pattern where it exists (`Net/NetGame.cs` RPCs); full sync is task T12. Don't break the existing co-op code paths.
- **Tests:** add an Editor test class for your feature (`Editor/<Feature>Commands.cs`, static methods returning a string, `Run(string which)` with `all`). Make them pass. Before finishing, also run the existing suites (after `BeginAndLand`) and note any regressions you caused: `EquipmentCommands.Run all`, `MechanicsCommands.Run all`. Fix regressions you caused. If an old test checks a removed design (scrap, plant), mark it skipped with a one-line reason rather than deleting it.
- **Docs:** when you finish, append a short "In the game" note for your task at the end of this file (files, keys, tuning values, test command).

**Final report** (≤ 25 lines, to save tokens): what works, files added or changed, test results (numbers), anything not done, risks.

---

## A1 · Art: concept renders (Blender, no Unity)

**Goal.** Approval renders in the chosen style: **Moebius + Scavengers Reign**, i.e. flat colour, clean ink outlines, strange and beautiful alien nature in cool pastels and saturated colours. Company objects use the warm mid-century "TVA" palette (mustard #C8962E, burnt orange #C4622D, cream #E3D3B0, walnut #5A3A24, teal #2F6E6A). **No horror.**

**Tools.**
- Blender: `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`. Run headless: `blender -b -P <script.py> -- [args]`.
- Reuse the toolkit `tools/blender/hp.py` (bevels, vertex-colour AO, toon/ink preview look, render helpers). Read its top-level function list first. Look at one existing script for the pattern, e.g. `tools/blender/crew_contractor.py` (first 80 lines).

**Make** one script, `tools/blender/hunt_concepts.py`, that renders into `docs/art/renders/hunt/`:
1. `palette.png`: swatches for the 5 regions (Flats #B9B65A/#F2E3A0/#9fd3c9, Bloomfen #4FA394/#6B5BA8, Ribs #D9825B/#E9785F, Glass Dunes #7FB6D1/#E3EEF2, Canopy #8A6BB8/#C9B6F0) and the company palette.
2. `flats_mood.png`: a small patch of The Flats. Rolling pastel grass ground, 3–4 tall smooth stone fins, a few bulbous plants, a low horizon, a soft gradient sky.
3. `kiter.png`: a grazer about 2.2 m tall. A round translucent gas bladder (pale yellow-green) held above a small body on 4 very long thin legs, a long neck with a gentle head, no teeth. Front, side and 3/4 views.
4. `chameleon.png`: a low ambush predator about 2.5 m long. A long flat body, independently turning turret eyes, curled tail, skin of large flat colour patches. Show it twice: "blended" (ground colours) and "revealed" (its own coral/violet).
5. `bull_kiter.png`: a 6 m boss Kiter with a scarred, double bladder, thick legs and a crest. Show a crew member silhouette for scale (a 1.8 m box-person in mustard).
6. `stalker.png`: tall (2.6 m) and thin, with long arms. A dark violet-black body that reads as a shape against the night, two small coral eyes. Elegant and unsettling, but not gory (no horror gore). Show a night scene with tall grass and it half-hidden.
7. `buggy.png`: a company 4-seat utility buggy. Mid-century and boxy, mustard body, cream trim, walnut bed rails, chunky roll cage, round headlights, flat cargo bed. 3/4 front and 3/4 rear views.
8. `_overview.png`: a contact sheet of all the above.

**Rules.** Clean silhouettes, flat shading with the ink-line look from `hp.py`, no overlapping coplanar faces. Don't export to Unity. Keep the script re-runnable with `only=name` (see how `dross_batch1.py` parses args). Report the paths.

---

## T1 · Buggy core (physics, seats, camera)

**Goal.** A drivable company buggy that feels **heavy and planted, never floaty**. This is the most important requirement.

**Read first:** `Player/PlayerMovement.cs` (how movement is enabled/disabled and the CharacterController is used), `Player/PlayerLook.cs` (camera, shake setting, FOV), `World/Interactable.cs`, `Core/ShipCinematic.cs` (it disables the CharacterController for riders: copy the pattern), `Core/WorldBuilder.Ship.cs` (`ShipCenter`, ramp `CargoRamp`), and `Core/Land.cs` (`Land.Height(x, z)`).

**Build** (new folder `Scripts/Vehicles/`, namespace `HazardPay.Vehicles`):
1. **`Buggy.cs`: physics.**
   - **Body:** one Rigidbody, mass 1400, centre of mass (0, 0.35, 0.1) local, interpolation on, continuous collision.
   - **Wheels:** four wheel points. Each FixedUpdate, each wheel SphereCasts down (radius 0.38) over suspension length 0.55.
     - Spring force = k·compression + damping·compressionVelocity, applied at the wheel point along the body's up. Start with k = 38000 and damping = 4200 per wheel; aim for critical-ish damping (it settles in 1–2 bounces).
   - **Anti-roll:** a bar per axle, force = 9000 · (compressionL − compressionR).
   - **Tyres:** sideways grip = −lateralVelocity · grip · load factor, clamped by a friction circle so it slides predictably past the limit.
     - Forward: engine force from a torque curve (strong low, fading to 0 at top speed 18 m/s), brakes 9 m/s², rolling resistance and air drag 0.4·v².
     - **Handbrake (Space):** rear grip × 0.35.
   - **Steering:** max steer angle 32° at 0 m/s, falling to 9° at top speed. Steer input is smoothed.
   - **Air:** extra gravity 1.5 × g while fewer than 2 wheels touch the ground. Slight air pitch damping so it lands flat.
   - **Upright assist:** if roll is above 70° and the buggy is stationary for 3 s, show the prompt "Hold E: Winch upright". The winch rotates it upright over 2 s.
   - Expose every number as a `[SerializeField]` with these defaults.
2. **`BuggyModel.cs`: code-built placeholder** (call it `BuggyPlaceholderModel`).
   - Body: mustard #C8962E box about 3.6 × 1.9 × 0.6 m on the chassis. Cream #E3D3B0 trim. Walnut #5A3A24 bed rails around an open flat bed (2.0 × 1.7 m) at the rear.
   - A roll cage of thin dark tubes, two front seats plus a rear bench (2), round headlights, and 4 chunky dark wheels (radius 0.45).
   - The visual wheels spin with ground speed, steer at the front, and follow suspension travel. The body visibly pitches and rolls with the springs.
   - Colliders: one box for the chassis, and a **bed floor + 4 low rails** as separate colliders so cargo can rest in the bed.
3. **Seats** (`BuggySeat.cs`, an Interactable):
   - Driver seat + 3 passenger seats + 1 "stand on the bed" gunner spot. Tap E on the buggy picks the nearest free seat (driver first). Tap E while seated gets out.
   - **While seated:** disable the CharacterController and PlayerMovement, parent the player to the seat point, and keep mouse look free with yaw clamped ±120° from forward (gunner: free 360°).
   - The driver steers with WASD. Passengers can use weapons; the gunner on the bed can shoot. The driver can't use weapons.
   - **Exiting:** find clear ground beside the buggy (left side first, then right, rear, front), using `Physics.CheckCapsule` with the player's size. Re-enable movement.
   - **Driving camera** (in PlayerLook, as an optional "vehicle mode"): the camera follows the seat with a small positional lag (0.06 s). Bumps add a dip proportional to suspension velocity, scaled by `Settings` shake. FOV +6° at top speed.
4. **Spawning (temporary; T4 makes it earned):** on landing, spawn one buggy parked beside the ship's ramp on flat ground, facing away from the ship. Add `Buggy.Instance` (static).
5. **Bed sensor** (`BuggyBed.cs`): a trigger box over the bed that tracks the Rigidbodies resting in it (`Cargo` list and `CargoMass`). Don't freeze cargo: real physics, so weight presses the springs naturally.

**Tests** (`Editor/VehicleCommands.cs`, scripted input via a public `Buggy.SetInput(throttle, steer, brake, handbrake)` used by tests):
- `DriveTest`: report 0→15 m/s time (target 4–7 s), top speed (17–19), braking distance from 15 m/s (target < 16 m), turn circle at 8 m/s, max roll in a full-lock turn at 12 m/s (< 12°, no flip), and settle time after driving over a 0.4 m step (fewer than 3 oscillations above 2 cm).
- `Slope`: climbs a 20° ramp (spawn a test ramp at y=0 far from the ship).
- `Seats`: enter, exit, and the exit position has no overlap; a passenger can fire, the driver can't.
- `Bed`: drop 3 boxes of 80 kg into the bed. `CargoMass` is about 240 and the springs compress more than when empty.
- `Flip`: roll it over, then the winch puts it upright.
- `Shots`: two `gameshot`s (driving, and parked by the ship). Look at them and fix any floating wheels or clipping.

---

## T2 · Physical carcasses (ragdoll, carry, drag, drop, throw)

**Goal.** Kills are physical bodies. **No inventory for kills.** You carry the body, dump it somewhere (the buggy bed, the ship), and sell it.

**Read first:** `World/Corpse.cs` (the current harvest-to-bag design that you replace), `Creatures/Creature.cs` (Grep `private void Die(`, around line 1464, and read ~80 lines; `Corpse.Make` is called at ~1526), `Creatures/DeathFall.cs`, `Creatures/CreatureRig.cs` (joint names), `World/Ragdoll.cs` (the crew ragdoll, a good pattern), `Player/PlayerInventory.cs` (Grep `HandsFull`, `TryCarryInHands`, `EquippedWeapon`), `World/ShipPet.cs` (Grep `CarryScale`: an existing carry pose), and `World/DepositChute` (Grep `class DepositChute`) plus `GameManager` selling (Grep `Sold for`).

**Build:**
1. **`World/Carcass.cs`** (replaces `Corpse` for creatures):
   - Made in `Creature.Die()` instead of `Corpse.Make(...)`. Keep `Corpse.cs` compiling (other code references `Corpse.All`); just stop creating corpses.
   - **Data:** `SpeciesId` (string, the creature name for now), `Size` (0.7–1.4), `IsBoss`, `IsRare`/variant, `Roadkill` (bool), `ZoneHits` (int counts per hit zone: torso, head, limbs; take them from the creature's hit history, adding a small record in Creature where damage is applied), and `KilledAtNight`.
   - **Mass** by creature size class: small 35 kg, medium 120 kg, large 380 kg, boss 900 kg (× Size).
   - **Physics:** a root Rigidbody on the body, plus **ragdoll-lite**. Up to 4 limb or neck/tail segments become Rigidbodies joined with `CharacterJoint`s (limits ±40°), with capsule colliders sized from the renderer bounds. Other parts stay as visual children of the nearest segment. If a creature's rig has no suitable joints, use the root only, plus a procedural limp droop on the rig.
   - Use solver iterations 12 on the root, and a layer that collides with the world, the buggy bed and other carcasses, but **not with the player capsule** (avoid the player being launched).
   - **Lifetime:** carcasses no longer sink after 2 minutes. They persist until the end of the day, except at most 40 in the world (the oldest unwatched ones far from players despawn first).
2. **`Player/PlayerCarry.cs`: carrying.**
   - **Hold E** (0.4 s) on a carcass up to 150 kg (one carrier): pick it up. A spring joint (or velocity-based follow on the root, at 18 m/s max) pulls the root to a hold point 0.9 m ahead and 0.4 m below the camera, so limbs dangle and swing.
   - **While carrying:**
     - hands are full: no weapon, no flashlight beam toggle;
     - speed × (1 − mass/400, min 0.45);
     - no sprint;
     - no jump above 60 kg.
   - **Tap E or G:** drop. **Hold G and release:** throw forward and up (impulse scaled down by mass) to toss it into a bed or chute.
   - **Over 150 kg:** one player can only **drag**. Hold E grabs the nearest limb segment, and you walk at most 1.6 m/s while it slides behind you. Two players lifting together comes in T12; leave a clear hook (`Carcass.Carriers` list).
   - Prompt via the existing interaction prompt: "Hold E: Pick up" / "Hold E: Drag".
3. **`Carryable` base class** (in Carcass.cs or its own file): make the carry generic so T4 (jerry can), T9 (lure) and T6 can reuse it. Carcass derives from it.
4. **Selling (interim, until T3):** the DepositChute aboard accepts carcasses dropped or thrown into its intake volume, paying the creature's old loot value (keep the existing value calculation from the old corpse loot) through the existing GameManager sell path, so the quota keeps working.
5. **Siphon:** make the old thief creature ignore carcasses (it used `Corpse.Steal`). It is disabled later in T7.
6. **Death spills and the rest** of `PlayerInventory` stay as they are (weapons and tools still use the bag).

**Tests** (`Editor/CarryCommands.cs`):
- `KillAndCarry`: spawn a small creature ahead, kill it, check a Carcass exists with mass about 35·Size; pick it up; walk 5 m; it followed.
- `NoShoot`: while carrying, fire input does nothing.
- `Throw`: throw into a 2 × 2 m box volume placed 3 m ahead; it lands inside.
- `Drag`: a large creature can't be lifted, can be dragged, and speed ≤ 1.6.
- `Sell`: drop a carcass into the chute; credits and the quota go up.
- `Stable`: 10 carcasses dropped in a pile settle (all velocities < 0.1 within 6 s, no jitter).
- One `gameshot` of a carried carcass, checked by eye: it should hang naturally and not clip the camera.

---

## T3 · Organs, cut table, ship stock, selling

**Goal.** You sell what's inside. Cutting a carcass open aboard the ship reveals its organs: usually common, sometimes rare, and very rarely a super rare organ. Your shot and your cut decide the condition.

**Read first:** `World/Carcass.cs` and `Player/PlayerCarry.cs` (from T2), `Core/WorldBuilder.Ship.cs` (stations and the floor layout; Grep `DepositChute`), the GameManager sell path (Grep `Sold for`), `Core/Content.cs` (how creature data and values are defined), `UI/HudView.cs` (toasts and prompts), and `Core/Particles.cs`.

**Build:**
1. **`Core/Organs.cs`: data.**
   - `enum Rarity { Common, Uncommon, Rare, Epic, Legendary }`.
   - **Colours:** grey #9A958C, green #5E9E4A, blue #3C7CC4, purple #8A4FBF, gold #E0A21B.
   - **`OrganDef`:** id, displayName, rarity, baseValue, zone (Torso or Head), colour, shape (`ItemShape` or a simple blob).
   - **Base values:** Common 15, Uncommon 40, Rare 120, Epic 400, Legendary 1500.
   - **Per-species table** (`Organs.For(speciesId)`): 2 guaranteed Commons, 1 Uncommon slot (40%), 1 Rare slot (8%), 1 Epic slot (2%), and **one Legendary roll at 1 in 200** per carcass. Use placeholder names per species, e.g. "Kiter liver", "Bladder sac", "Pale gland", "Glass node", "Heartstone".
   - **Modifiers:** Rare+ chances × 1.5 at night (`KilledAtNight`), × 2 for variants (`IsRare`), × 1.5 if Size > 1.2. A boss always has a Legendary heart.
   - **Value** = base × Size × condition (Intact 1, Nicked 0.5, Burst 0) × region tier. Region tier is `Regions.ValueTier`, or 1 if T7 hasn't landed (`Content.RegionValueTier` default 1).
   - **Stomach find, 1 in 8:** ammo, a flare, a battery, a credit chip (25), or (at 5%) a "weapon mod", for now a trinket worth 200.
   - **Condition from the kill:** each torso hit has a 25% chance to burst a random Torso organ; head hits do the same for Head organs. `Roadkill` bursts everything.
   - Use a seeded RNG per carcass (Random state from a carcass seed) so co-op can replay it later.
2. **`World/CutTable.cs`** (station aboard, placeholder model: steel top, walnut legs, a tray at one end):
   - Put it on the ship floor near the DepositChute. Find a clear spot by reading the station layout in `WorldBuilder.Ship.cs`, and check it with `Physics.CheckBox`.
   - A carcass dropped onto the table snaps into place (one at a time). Big carcasses (> 150 kg) can be cut where they lie on the hold floor near the table (the table detects within 3 m).
   - **Hold E: Cut open** starts the cut view.
3. **`UI/CutView.cs`: the cut minigame** (simple, tense, 5–8 s; no timer; Esc cancels):
   - **Camera:** a temporary camera looks down at the carcass, close-up (needs `GetUniversalAdditionalCameraData()`).
   - **Guide:** a dotted guide line (LineRenderer, 3 connected segments across the belly) is drawn on the body surface (raycast the points onto the colliders).
   - **Cutting:** hold the left mouse button and drag the knife marker along the line. The marker follows the mouse at a limited speed, so you can't flick.
   - **Deviation:** each 0.05 s, the distance from the marker to the line is measured. Beyond 3 cm, the nearest organ along that stretch becomes **Nicked** (once per organ). Beyond 8 cm, the cut "slips" with a short screen jolt.
   - **Bile sac:** one point on the line (a small dark blob). Passing within 2 cm of it **bursts** it, which nicks the organs on both sides.
   - **Reveal:** when the line is complete, the organs pop up one by one (0.35 s apart, rarest last), each glowing its rarity colour. Show a short stamp (rarity name + condition) through the existing toast/announce helpers. Legendary gets a bigger stamp, a light burst (Particles) and a camera punch.
   - Then the carcass is removed (it becomes a small "remains" mesh that fades), and the organs go into **ShipStock**.
4. **`Core/ShipStock.cs`:**
   - The organs and finds held aboard: a list of `OrganInstance` {def, size, condition, value}. It persists across days and is lost on run end.
   - **The tray shows them:** small glowing blobs, up to 20 visible.
   - **Selling:** **Hold E on the DepositChute: "Sell stock"** sells everything in ShipStock through the existing sell path (credits + quota + the existing "Sold for" message).
   - Throwing a whole carcass into the chute still works but pays **only 30%** of an average roll, so cutting is better.
   - **Gating:** keep the existing ship terminal store working. Ship-only organs can't be taken outside in this task.
5. **Record keeping hook:** call `Progression.Record(...)`-style static events (`ShipStock.OnOrganRevealed`, `OnCarcassCut`) that T8 subscribes to.

**Tests** (`Editor/OrganCommands.cs`):
- `Rolls`: 20,000 simulated carcasses give Legendary between 0.35% and 0.65%, Epic about 2%, Rare about 8%, and Uncommon about 40%.
- `Night` and `Variant` modifiers raise the Rare+ rate.
- `CutPerfect`: a scripted drag exactly on the line gives everything Intact.
- `CutSloppy`: an offset drag gives nicks.
- `Bile`: crossing the bile sac nicks its neighbours.
- `Roadkill`: everything Burst.
- `Sell`: stock sells, and credits and the quota rise by the sum.
- `Shots`: one `gameshot` mid-cut and one at the reveal.

---

## T4 · Buggy systems (fuel, damage, roadkill, cargo, hold, issued)

**Goal.** The buggy is risky to rely on. It runs out of fuel (stranding), creatures damage it, it's useless as a weapon, it must be back aboard at launch, and it's earned after the first quota.

**Read first:** `Vehicles/*` (T1), `World/Carcass.cs` and `Player/PlayerCarry.cs` (T2), `Core/Noise.cs` (`Noise.Make(pos, radius)`), `Creatures/ICreatureTarget.cs` (what creatures can attack), `Creatures/Creature.Temperament.cs` (Grep `BecomeHostile`), the GameManager quota and launch code (Grep `QuotaPaid >= Quota`, `LaunchNow`, `OnPlayerDied`), `Core/Shop.cs` (how store items are defined and bought), `Core/Content.cs`, and `Core/Particles.cs`.

**Build:**
1. **Fuel** (`BuggyFuel` in Buggy):
   - Tank 1.0 = 5 minutes at full throttle; idle uses 1/8 of that.
   - Burn × (1 + CargoMass/1000).
   - At 0 the engine cuts: no drive force; it can still coast and steer weakly.
   - **Fuel pump station** by the ship ramp (placeholder: a mustard pump with a hose). Hold E fills while held, at 1% per 0.1 s, costing credits via `GameManager.TrySpend` (`Content.FuelPricePerTank = 40` placeholder).
   - **Jerry can:** a store item and a physical `Carryable` (T2 base), 20 kg, two-handed, `Content.JerryCan` price 25. Hold E at the buggy to pour 40% of a tank (2 s).
   - **HUD:** only while driving, a small fuel gauge and a damage light (no numbers), drawn in the HudView style.
2. **Damage:**
   - Health 1.0.
   - **Collisions with creatures:** damage = relative speed² × creature mass / 120,000. A heavy creature (> 300 kg) above 6 m/s stops the buggy hard (a big velocity cut). Collisions with terrain or props above 9 m/s deal light damage.
   - **Roadkill:** a creature killed by the buggy sets `Carcass.Roadkill = true`, so all organs burst in T3. Track the last damage source in Creature, so a kill counts as roadkill if the buggy dealt the killing blow.
   - **Creatures attack it:** implement `ICreatureTarget` on the buggy, or add it as a provoking target, so provoked creatures nearby attack the buggy when it's closer than any player. Each hit is damage 0.08 × the creature's damage scale. Keep the change minimal and safe in Creature.
   - **Engine noise:** `Noise.Make(position, 35 + 25·throttle)` every 0.5 s while the engine runs.
   - **Below 0.3:** smoke (Particles), top speed × 0.6, occasional stalls.
   - **At 0:** wrecked. The engine won't start and the body darkens.
   - **Repair:** a Repair Kit store item (`Content.RepairKit` 60, in the bag), hold E at the buggy (4 s) for +50%, or at the ship pump, which also repairs for credits.
3. **Cargo:** carcasses in the bed are real Rigidbodies (no freezing). Rough driving can bounce them out; keep the rails low (0.35 m). Show the spring sag (from T1 physics) when loaded.
4. **Ship hold:**
   - Test whether the buggy can drive up `CargoRamp` into the hold (measure the hold floor and door from `WorldBuilder.Ship.cs` with the buggy bounds). If it fits, mark a hold zone. If not, add a marked **parking pad** beside the ramp (painted lines via the ground decal helpers) that counts as aboard; the ship carries it.
   - **At launch** (Grep the launch flow): if the buggy isn't in the hold or on the pad, it is **lost**. Next day, charge `Content.BuggyReplaceFee = 150` from credits (it may go to 0) with a Mr. Wick toast, and the buggy is replaced.
   - **On launch with the buggy aboard:** fuel and damage persist.
5. **Earned:**
   - `GameManager.BuggyIssued` (bool, saved for the run) becomes true when the **first quota** is met.
   - Before that, there's no buggy. Remove T1's temporary spawning, or gate it on `BuggyIssued`.
   - **The first landing after issue:** the buggy waits by the ramp, with a Mr. Wick PA line ("Tallow & Sons has issued your crew a utility vehicle. Fuel is not included.").
   - Add the test hook `VehicleCommands.Issue`.

**Tests** (extend `Editor/VehicleCommands.cs`):
- `Fuel`: drain to 0, the engine stops, the pump refills and charges credits, and the jerry can pours.
- `Damage`: ram a medium creature at 10 m/s; the buggy loses health and the carcass is roadkill. A provoked creature attacks the buggy. At 0 it is wrecked, and repair works.
- `Noise`: the engine emits noise.
- `Cargo`: load 3 carcasses, then drive over bumps at speed. Report how many stayed. Check sag.
- `Launch`: buggy outside means lost and the fee charged next day; buggy aboard means kept.
- `Issue`: no buggy before the first quota, buggy after.

---

## T7 · Map shell: 1.2 km land, five regions, gates, cleanup

**Goal.** One big walkable and drivable map. The ship hub sits at the edge of Region 1, and Regions 2–5 chain outward, each farther away. Old off-theme content (scrap, the Rendering Plant, the horror layer, the rust-belt sites) is switched off behind flags, not deleted.

**Read first:**
- `Core/Land.cs` (the whole file, 276 lines: the pure height function with flat pads at y = 0).
- `Core/WorldBuilder.cs` (Grep `Build`, `ShipCenter`).
- `Core/WorldBuilder.Sites.cs`, `Core/WorldBuilder.Kit.cs`, `Core/WorldBuilder.Roads.cs`, `Core/WorldBuilder.Story.cs`, `Core/WorldBuilder.Interior.cs` (only their entry methods, to know what to gate).
- `Core/Sites.cs`, `Creatures/CreatureSpawner.cs`.
- `Core/GroundMask.cs` (ground colours), `Core/DayCycle.cs` (fog).

**Build:**
1. **`Core/Features.cs`:** static bools, all `false`: `Scrap`, `RenderingPlant`, `HorrorProps`, `Siphon`, `OldDrossSites`, `Lockers`, `LoreNotes`. Gate every builder, spawner and placement for these with them.
   - **Mr. Wick, the ship, all stations and the existing creatures stay.**
   - The old summoning pad stays for now (T9 replaces it).
   - Tests that depend on gated content: mark them skipped with a reason.
2. **`Core/Regions.cs`:**
   - Region records: id 1–5, name (The Flats, Bloomfen, The Ribs, Glass Dunes, The Canopy), centre and bounds (polygon or rect), `ValueTier` (1, 1.8, 3, 5, 8), and a ground palette (two colours each: Flats #B9B65A/#F2E3A0, Bloomfen #4FA394/#6B5BA8, Ribs #D9825B/#E9785F, Dunes #7FB6D1/#E3EEF2, Canopy #8A6BB8/#C9B6F0).
   - Species ids per region: Region 1 uses the existing small creatures as placeholders until T10.
   - `Regions.At(Vector3)`, `Regions.IsUnlocked(id)` (from `GameManager.RegionsUnlocked`, a bitmask; Region 1 always unlocked; saved in the run).
   - Add `Content.RegionValueTier` passthrough for T3.
3. **The land** (extend `Land.cs`, keeping it a pure function so co-op builds the same world):
   - **Extent:** −600..+600 m on both axes. The ship hub stays where the ship is now; move the hub or region centres so Region 1 surrounds the ship (radius ~220 m), with Regions 2–5 placed outward at increasing distances: centres about 400, 550, 700 and 850 m from the ship, arranged around it, each roughly 350 × 350 m.
   - **Character per region:** Flats gentle rolling (amplitude 3 m); Bloomfen low flat basins (shallow 0–1.5 m, with a flat "water" level marker; the water visual comes later); Ribs canyons and ridges (up to 25 m walls with a winding floor); Dunes long sine dunes (6–10 m); Canopy rounded hills (12 m).
   - **Borders:** natural ridges 15–30 m high, with **one pass** per border (15 m wide, flat-bottomed).
   - **Gates:** in each pass, a `World/RegionGate.cs` placeholder (a rockfall pile or barrier with company hazard stripes) blocks it until `Regions.IsUnlocked(next)`. On unlock it is removed at the next landing.
   - **Haul tracks:** dirt tracks from the ship to each pass and through each region, painted with the GroundMask helpers like the current roads, and kept flat (pad caps).
   - **Chunking:** split the mesh into 96 m chunks. LOD0 at 2 m grid within 220 m of the nearest player; LOD1 at 6 m beyond. Swap every 0.5 s. MeshColliders only on LOD0 chunks within 160 m of any player (and any creature that is awake). Keep `Land.Height` exact everywhere.
   - **Edge of the world:** an invisible wall at ±590 m.
   - **Fog/draw distance:** set the camera far plane to 900 m and keep the DayCycle fog so distant chunks fade.
   - **Performance target:** less than 6 s total build on landing (log it), and 60 fps in the editor at 1080p looking across Region 1.
4. **Flora placeholders** (code-built, shared materials, GPU instancing on):
   - Per region, 150–400 low-poly instances in the Moebius style: Flats tall smooth stone fins + bulb plants + grass tufts; Bloomfen giant flower stalks; Ribs bone-like arches; Dunes glass shards; Canopy giant mushrooms.
   - Keep the tracks, passes and ship pad clear: reuse the `Reserve()`/FindSpot pattern from `WorldBuilder.Kit.cs`.
   - Colliders: upright box or capsule colliders only (the project's no-stuck rule: heights < 0.35 m or ≥ 1.1 m, flush to the ground).
5. **NavMesh:**
   - One `NavMeshSurface` per region (bounds = the region box + 10 m). Build Region 1 at landing; build others asynchronously only when unlocked.
   - Creatures stay in their region: home leash via the existing `Creature.SetHome`.
6. **Spawning:**
   - `CreatureSpawner` spawns residents per **unlocked** region from that region's species list.
   - Only within 320 m of a player; creatures more than 420 m from every player despawn quietly (respawning later).
   - Cap of 40 live creatures. Keep the existing day/night resident logic.
7. **Ship landing spot:** unchanged (the cinematic, the ramp and everything aboard keep working).

**Tests** (`Editor/MapCommands.cs`):
- `Build`: build time and chunk count are logged.
- `Regions`: `At()` returns the right id for 10 sample points.
- `Gates`: closed until unlocked; open after unlocking + the next landing.
- `Walk`: the existing `PlaytestCommands.StuckScan` still passes in Region 1. Run it and report snags.
- `Drive`: if T1 exists, drive the buggy from the ship to the Region 1→2 pass along the track without getting stuck.
- `NavMesh`: Region 1 has a navmesh, and a creature walks 50 m.
- `Perf`: average frame ms over 5 s while looking across the map.
- `Shots`: an overview `gameshot` from 120 m up (use an existing overview camera helper, or move a temporary camera) plus one at eye level in The Flats. Look at them.

---

## T5 · Creature brain v2 (senses, wind, awareness, needs, memory, herds, food chain)

**Goal.** Creatures feel alive and "scary good": unpredictable but fair. Each species has one main sense, readable warning signs, and its own goals.

**Read first:** `Creatures/Creature.cs` (Grep the class fields, `Update`, `Provoke`, `AlertNearby`, the attack code; read in ranges), `Creatures/Creature.Temperament.cs` (all, 468 lines), `Creatures/Director.cs` (hunts), `Core/Noise.cs`, `Creatures/ICreatureTarget.cs`, `Core/DayCycle.cs` (light level), `Player/PlayerMovement.cs` (crouch/sprint state), and `Player/PlayerCarry.cs` (T2: carrying a carcass smells).

**Build** (`Creatures/Brain/`, opt-in per species so old behaviour keeps working until a species uses it):
1. **`Core/Wind.cs`:** one wind direction per day (seeded from the run seed + day) with slow gusts (±15°, period 20–40 s). `Wind.Dir` and `Wind.Strength`. Show it in the world: grass sway direction (if flora supports it), drifting dust particles (`Particles`). Expose it to tests.
2. **`Senses.cs`.** Each species has a `SenseProfile`: sight, hearing, smell and vibration weights (main sense 1.0, others 0.15–0.4), plus ranges.
   - **Sight:** a cone (FOV per species), range × light level (DayCycle: day 1.0, dusk 0.6, night 0.35; × 1.6 if the target's flashlight is on toward the creature). Crouching × 0.6, still × 0.5, sprinting × 1.4. Needs line of sight (raycast to head and chest).
   - **Hearing:** subscribe to `Noise.Made`. Loudness falls with distance and walls (one raycast → × 0.5).
   - **Smell:** a target is smelled if it lies **upwind** of the creature within the smell range, inside an ellipse stretched downwind (×2.5 along the wind, ×0.6 across). Carrying a carcass or lure: × 2 range. Standing in water: × 0.5 (water comes later; leave the hook).
   - **Vibration:** the target's ground speed (and the buggy's) within range. Crouch-walking produces almost none.
3. **`Awareness.cs`:** per target, a meter from 0 to 1, raised by senses and decaying when nothing is sensed. Stages:
   - **Unaware** (< 0.3);
   - **Suspicious** (0.3–0.7): **tells**: stop, head up and turn toward the stimulus, ears or body freeze, a soft call; investigate the last-known position;
   - **Alert** (> 0.7): act by temperament (flee, attack, call the herd).
   - **Fairness rule:** a creature can't go from Unaware to attacking without spending at least **1.0 s in Suspicious with a visible tell**, unless the player touches or shoots it.
4. **`Needs.cs` + utility choice:** hunger, fear, rest and territory change over time and with events. Every 0.5–1.0 s, score the actions (graze/feed, wander, rest, investigate, flee, stalk, attack, call herd, eat carcass) and pick by **softmax with temperature 0.25** (unpredictable, but sensible).
5. **`Memory.cs`:** last-known position per target (fading over 30 s); "hurt here" spots (avoided for the rest of the day); a grudge per player (after being shot, awareness of that player rises faster for the day).
6. **Herds:** an alarm call reaches herd members within 30 m. They flee together, mostly downwind and away from the threat, with a little spread and randomness. A herd leader is optional; the existing `CreaturePack` can be reused.
7. **Food chain:**
   - A species can list prey species: a predator hunts them, mainly at night, and a kill leaves a carcass.
   - A species can be a **scavenger**: it approaches carcasses that no player is near and "eats" them, removing one organ slot every 20 s (add a hook in Carcass for T3: `Carcass.ScavengedSlots`).
8. **Integration:** a `Brain` component that the existing `Creature` consults if present (a minimal hook in Creature's update/think, keeping the current behaviour when no Brain is attached). Give the **current** small creatures a Brain with sensible profiles, so the whole loop uses it now.
9. **Debug:** `BrainCommands.Show <name>` prints awareness, the current action and the top-3 utility scores.

**Tests** (`Editor/BrainCommands.cs`, using bot players placed and moved by script; look at `Editor/AiPlaytestCommands.cs` for the bot pattern):
- `Wind`: approaching from downwind (crouched) gets 8 m closer before detection than approaching from upwind.
- `Crouch`: crouch-walking gets closer than sprinting.
- `Tells`: across 20 provocations, every attack was preceded by ≥ 1.0 s Suspicious (log timestamps) unless the creature was shot.
- `Herd`: alarming one member makes the others within 30 m flee within 1.5 s.
- `FoodChain`: a predator hunts a prey species at night.
- `Scavenge`: a scavenger eats an unattended carcass.
- `Random`: 10 runs of the same scenario don't produce identical paths.
- Then run the old `AiPlaytestCommands.RunAll` + `Report` (~4 min). Keep it passing, or update tests that assume the old behaviour, with a one-line reason each.

---

## T6 · The Stalker

**Goal.** A creature that hunts the crew while they hunt something else.
- It comes out only after dusk (from day 2).
- It always keeps to the players' blind side; they get only glimpses. If seen, it hides.
- It evolves with every kill during the run, takes a dead player's gun and learns to use it.
- It is close to impossible to kill.

**Read first:** `Creatures/Brain/*` (T5: reuse the senses and memory), `Creatures/Creature.cs` (spawning, damage, death; Grep), `Creatures/Director.cs` (`MostIsolated`, `FindHuntSpot`, `SpotOk`: useful patterns), `Core/DayCycle.cs` (dusk time, light), `Core/GameManager.cs` (Grep `OnPlayerDied`, `Day`, run reset), `Player/PlayerInventory.cs` (Grep `SpillAll`: the dead player's weapons drop as world items), `World/WorldItem.cs`, `Player/WeaponController` (Grep: how a shot is fired and damage applied), `Player/PlayerCarry.cs` (T2: hands full), `Vehicles/Buggy.cs` (T4: refuelling, headlights), `World/LitMarker.cs` (`LitMarker.InFlareLight`), and `Player/PlayerFlashlight.cs`.

**Build** (`Creatures/Stalker/`):
1. **Activity:**
   - Exists from day 2. Active from dusk (`DayCycle` 18:00) until launch. By day it is absent and only leaves signs: footprints near player paths (reuse the track-print helper, Grep `PlaceTracks`).
   - At dusk it may take an unattended carcass (no player within 40 m for 60 s).
   - One Stalker per run. Its stage (0–3) persists for the run and resets when the run ends.
2. **Target choice** (every 10 s), weighted:
   - alone (no other player within 12 m) × 3;
   - hands full (carrying) × 2;
   - refuelling or loading × 2;
   - noisy (recent `Noise` near them) × 1.5;
   - outside the ship's floodlights only.
3. **Blind-side movement** (the core; make it excellent):
   - Every 0.2 s, compute each living player's view: camera forward, 100° horizontal FOV, and line of sight.
   - Candidate positions are a ring of 24 points at 12–30 m from the target, scored by:
     - not visible to any player (hard rule);
     - cover nearby (raycast to the obstacle);
     - darkness (no lamps or flares within 10 m);
     - behind the target (angle from the target's forward > 110°);
     - path length.
   - It moves between hidden points on the NavMesh. It **moves faster while the players make noise** (shots, the engine, sprinting, voice; `Noise` events) and freezes when it's quiet.
4. **Seen = gone:**
   - If any player's view contains it near the screen centre (within 25° of forward) with clear line of sight within 45 m, for 0.15 s or more, it **breaks**: it sprints to the nearest hidden point out of all views, then lies low for 20–40 s.
   - **Glimpses on purpose:** about every 40–90 s it allows itself at the edge of a target's vision (50–75° off centre) for 0.3–0.8 s. These don't count as "seen".
   - Log every glimpse and every break, for tests.
5. **Strike:**
   - When the target is alone and no other player's view covers the target's back, and the target is carrying, loading, refuelling or looking away: it closes in fast from behind and **pins** the target.
   - **Pinned:** the player can't move, the screen narrows, and an existing hurt effect plays.
   - **Rescue window: 4 s.** Other players can break the pin with damage above a threshold, a flare within 8 m, or a flashlight or headlight beam on it for 1 s. Then it flees and lies low for 60 s.
   - If the window passes, the player dies through the normal death flow (`GameManager.OnPlayerDied`: the bag and weapons spill, everything carried is lost), and it gains a **kill**.
6. **Evolution** (kills of players or creatures it hunts when it has no chance at a player):
   - **Stage 0 Watcher:** slow, glimpses, takes carcasses.
   - **Stage 1 Hunter** (1 kill): +20% speed, strikes lone players.
   - **Stage 2 Ghost** (2 kills): fewer glimpses (every 90–150 s), quieter footsteps, may strike one of a pair when the other faces away.
   - **Stage 3 Armed** (3 kills, or earlier if a dead player dropped a gun near it): it **picks up a dropped gun** (a WorldItem weapon from the death spill) and uses it.
7. **Armed:**
   - It only shoots from hiding: it can see the target, the target can't see it, and the range is 15–40 m.
   - Shot rate from the WeaponData, but bursts of 1–3 at most, then it relocates.
   - **Accuracy:** starts at a 10% hit chance and rises 8% per shot fired, capped at 70%. Misses land near the target (visible tracer and impact).
   - Uses the weapon's real damage, and has the gun's ammo (from the dropped item or a default clip). It drops the gun when light drives it off; the crew can pick it up again.
8. **Near-unkillable:**
   - HP 3000, damage taken × 0.5 except from close range (< 6 m) or headshots × 1.
   - Below 50% it flees and regenerates 2% per second while hidden.
   - **If it dies:** a huge carcass (boss-class) with a guaranteed Legendary "Stalker heart", plus a deed hook for T8 (`Deeds.StalkerKilled`).
9. **Light pushes it back:**
   - within 8 m of a lit flare (`LitMarker`);
   - in the ship floodlights;
   - in a buggy headlight or flashlight beam aimed at it for 1 s.
   Each makes it retreat 20 m and change its approach.
10. **Placeholder body** (code-built): tall (2.6 m) and thin, long arms, dark violet-black, two small coral eyes using `CreatureModels.EyeMaterial` (Toon `_FogResist`), a loping gait using `CreatureRig` if practical. No gore.

**Tests** (`Editor/StalkerCommands.cs`, with scripted bot players):
- `Day`: inactive by day, active after dusk.
- `Hidden`: over 2 minutes with 2 bots looking around randomly, the Stalker is "seen" (centre-of-view rule) on fewer than 3% of 0.2 s ticks.
- `Break`: when a bot turns to face it, it leaves view within 0.6 s.
- `Glimpse`: glimpses occur at the edge of vision.
- `Strike`: an isolated bot carrying a carcass gets pinned; a second bot with a flare in range breaks the pin.
- `Kill`: an unrescued pin kills, and the stage rises.
- `Gun`: after a bot dies with a pistol, the Stalker picks it up, accuracy rises per shot (log), and the gun drops when lit.
- `Tank`: 2,000 damage from 30 m doesn't kill it; it flees and regenerates.

---

## T8 · Progression: deeds, deed-gated store, licences, Field Guide, records

**Goal.** Everything is earned: you can always name the deed that unlocked something. The store opens by **deeds**, not by cycle number.

**Read first:** `Core/Shop.cs` (all: `IsOpen`, `ShopKind`), `Core/GameManager.cs` (Grep quota, cycle, `BeginRun`, `OnPlayerDied`, `Victory`), `Core/Progression.cs` (XP), `Core/Benefits.cs` (keep it), `UI/` store screen (Grep `StoreScreen`), `Core/ShipPA.cs`, `Core/Regions.cs` (T7), and `Core/ShipStock.cs` (T3 events).

**Build:**
1. **`Core/Deeds.cs`:** a run-scoped set of deeds with events.
   - **Deeds:** `FirstKill`, `FirstNightSurvived`, `FirstQuota`, `RegionBoss1..5`, `FirstLegendaryOrgan`, `StalkerDrivenOff`, `StalkerKilled`.
   - `Deeds.Earn(id)` is idempotent. It raises an event, plays a Mr. Wick PA line (`ShipPA`; write one short cheerful corporate line per deed), and records the deed for the run summary.
2. **The store by deeds** (`Shop.IsOpen`):
   - Flares, glow sticks → `FirstNightSurvived`.
   - Floodlights, Survey Tablet → `FirstQuota`.
   - **Weapons:** Service Pistol → `RegionBoss1`, SMG → `RegionBoss2`, Sniper Rifle → `RegionBoss3`, Assault Rifle → `RegionBoss4`.
   - Jerry Can and Repair Kit → `FirstQuota` (with the buggy).
   - The lure (T9) is always available once its recipe is known (T9 handles that).
   - Locked items are **hidden**.
   - A newly opened item shows a small "New · unlocked by <deed>" tag until first viewed.
3. **Survey Licence:**
   - When a region boss carcass (`IsBoss`, region N) is cut or sold aboard, earn `RegionBossN`. That unlocks region N+1 (`GameManager.RegionsUnlocked`) from the **next landing** (gate opens; T7).
   - Mr. Wick reads the licence over the PA.
   - Region 5's boss unlocks the next planet (keep the existing planet travel; just set the flag).
4. **Field Guide + Record Wall** (persistent across runs, a JSON file in `Application.persistentDataPath/hunt_records.json`):
   - species killed (count);
   - biggest size per species, with the player's name (`NetPlayer` name or "You");
   - organs found per rarity;
   - recipes known (T9 adds them).
   - **Record Wall:** a plaque board aboard (placeholder: a walnut board, text via the existing `SignPlate` world text), listing the top record per species.
   - **Field Guide:** add a page to an existing ship screen or terminal. A simple UI Toolkit list showing species, kills, biggest, the main sense (from T5's profile) and organs found. Keep it minimal.
5. **Meta rank:** keep XP, but rank adds **options, not power**: each rank adds 1 Benefit to the Benefits pool (Grep how the pool is built). No stat boosts.
6. `Content.PlaytestStartCredits` stays as it is (a test setting; the user decides).

**Tests** (`Editor/ProgressionCommands.cs`):
- `Store`: items are hidden until their deed, then visible.
- `Licence`: a region 1 boss cut gives `RegionBoss1`, the pistol unlocks, and region 2 unlocks at the next landing.
- `Records`: they persist across a run reset.
- `PA`: a deed plays its line once.

---

## T9 · Vat recipes, the lure, the boss summon

**Goal.** Mixing organs at the vat makes products worth more, fuel, or the region lure. You carry the lure around its region (two-handed) to call the boss.

**Read first:** `Core/ShipStock.cs` and `Core/Organs.cs` (T3), `Player/PlayerCarry.cs` (`Carryable`, T2), `Vehicles/*` (T4 jerry can), `World/SummoningPad.cs` (the current boss summon and window `SummonFrom 18`, `SummonUntil 24`), `Creatures/CreatureSpawner.cs` (Grep `SpawnHunt`), `Core/Deeds.cs` (T8), `Core/Regions.cs` (T7), and the Brain smell (T5: Grep `Smell`).

**Build:**
1. **`World/Vat.cs`:** a ship station (placeholder: a big rounded copper vat with a brass lid and a hopper; find a clear spot aboard).
   - Hold E opens a small mix panel (UI Toolkit, using the existing theme). Pick 2–3 organs from ShipStock, then **Mix** (3 s bubbling, steam via Particles).
2. **Recipes** (`Core/Recipes.cs`), hidden until discovered:
   - 2 Commons of the same species → **Fuel can** (a physical jerry can, T4).
   - Common + Uncommon → **Tallow brick** (sells ×1.6 of the inputs).
   - Uncommon + Rare → **Refined oil** (×2.2).
   - Rare + Epic → **Prime extract** (×3).
   - **Region lure:** 3 organs from that region's species including ≥ 1 Uncommon → that region's **Lure**.
   - Legendary + a lure's inputs → **Prime lure** (the boss rolls a bigger size: Size 1.3–1.4, with a better trophy).
   - Anything else → **Sludge** (worth 5).
   - Discovered recipes go to the Recipe Book (T8 records) and show in the panel.
3. **The lure:** a two-handed `Carryable` (the carrier can't shoot).
   - **Outside the boss window** (dusk to midnight), the heat meter doesn't fill, and a Mr. Wick line says "Not yet."
   - **Inside the window, in its own region:** the **heat meter** fills from 0 to 1 over about 90 s while carried and moving (25% speed when standing still). It decays at 2% per second when dropped.
   - **The lure smells** (×3 smell range in T5), and it draws small creatures (one hunter every 30 s via `SpawnHunt`).
   - Show the meter as a subtle glow on the lure itself plus a heartbeat-like pulse (diegetic, no HUD bar).
   - **When full:** the region boss spawns 40–60 m away, out of all players' view, and comes for the carrier.
4. **Replace** the old SummoningPad flow (gate it off with a `Features` flag; keep the code).
5. **Boss:** the region's boss species (T10 makes the Region 1 boss; other regions use the existing boss as a placeholder). The boss carcass gives the licence (T8).

**Tests** (`Editor/VatCommands.cs`):
- `Mix`: each recipe gives the expected product.
- `Discover`: a recipe is recorded.
- `Fuel`: the fuel can pours into the buggy.
- `LureWindow`: no fill outside the window.
- `LureFill`: about 90 s to fill while walking (time-scaled test OK).
- `Summon`: the boss spawns out of view and comes to the carrier.
- `Drop`: the meter decays.

---

## T10 · Region 1 creatures: Kiters, the Chameleon, the Bull Kiter

**Goal.** The first real species, built on the T5 brain with placeholder code-built bodies. They should look like the A1 renders if those exist in `docs/art/renders/hunt/`, but code-built.

**Read first:** `Creatures/Brain/*` (T5), `Creatures/CreatureModels.cs` (how bodies are built), `Creatures/CreatureRig.cs` (legs, IK), `Core/Content.cs` (creature data), `Core/Regions.cs` (species per region), `Core/Organs.cs` (species organ tables), and `docs/art/CREATURES.md` (the old creature docs, as a pattern only).

**Build:**
1. **Kiter** (herd grazer, prey):
   - **Body:** a round translucent gas bladder (pale yellow-green) above a small body, 4 very long thin legs (2-bone IK, a slow high-stepping gait), a long neck, a gentle head. About 2.2 m tall.
   - **Senses:** main sense **smell** (wind matters most); hearing 0.4; sight 0.3.
   - **Behaviour:** herds of 5–9 graze; one lifts its head as a lookout every 10–20 s (a visible tell).
   - **On alarm:** the herd flees downwind. If panicked (shot at, or a predator very close), they **lift off**: the bladder swells, the legs fold, and they float up 3–8 m and drift downwind for 10–20 s, then descend.
   - **Shooting the bladder** drops it (an easy kill), but bursts the "Bladder sac" Uncommon organ. That's a trade-off for the player.
   - **Organs:** Kiter liver, Kiter lung (Common); Bladder sac (Uncommon, Head zone counts as the bladder); Pale gland (Rare); Drift node (Epic); Heartstone (Legendary 1/200).
2. **Chameleon** (ambush predator):
   - **Body:** low and long (2.5 m), a flat body, turret eyes that turn independently, a curled tail, skin of flat colour patches.
   - **Camouflage:** its material colour lerps to the ground colour at its position (sample the GroundMask/region palette) when still. When it moves, its colours flicker and shimmer slightly (a vertex wobble or colour noise). **Tells:** the eyes swivel toward you, and a slow breathing pulse (scale ± 2%) shows when you look closely.
   - **Senses:** main sense **vibration**; sight 0.5.
   - **Behaviour:** picks a spot near Kiter herds or tracks and freezes. It strikes prey or players that pass within 4 m from the side or behind (a 0.4 s lunge with a short tell: a tail curl and hiss pose). If a player stares at it from within 10 m for 2 s, it gives up the ambush and repositions (it is shy, not suicidal).
   - **Food chain:** it hunts Kiters at night.
   - **A lit flare within 8 m reveals it** (the shimmer becomes strong).
   - **Organs:** a unique table with names in the same style.
3. **Bull Kiter** (Region 1 boss, summoned by the lure):
   - **Body:** a 6 m Kiter with a double bladder, thick legs and a crest.
   - **Behaviour:** defends, charges the lure carrier, and stomps with an **updraft** (bladder inflate → a radial knockback ring 8 m, telegraphed by 1.2 s of inflating), and slams its neck sideways.
   - Very tough (use the existing boss health scale).
   - The trophy is its carcass (boss-class mass, two carriers or drag), with a guaranteed Legendary heart.
4. **Region 1 species list:** Kiter herds + Chameleons. Remove the old placeholder creatures from Region 1 (keep their code for other regions as placeholders).

**Tests** (`Editor/Region1Commands.cs`):
- `Herd`: the herd grazes, the lookout tell happens, the alarm flees downwind, and panic lift-off floats and lands.
- `Bladder`: a bladder shot kills and bursts the organ.
- `Chameleon`: blends (its colour distance to the ground < 0.1 when still); strikes a passing bot; flees a staring bot; a flare reveals it.
- `Boss`: the lure summons the Bull Kiter, the updraft is telegraphed ≥ 1.0 s, and its carcass gives the licence.
- `Shots`: one `gameshot` each of the herd, the Chameleon blended, and the Bull Kiter, checked by eye.

---

## T12 · Co-op sync for the new systems

**In v2 this section is reference only:** the work is split into S1 (M1.5), S2 (M2.5), the Stalker's own step, and S3 (M4.4). Read the bullets that your step names.

**Goal.** Everything above works with 2–4 players. The host owns state, and clients request changes.

**Read first:** `Net/NetGame.cs`, `Net/NetPlayer.cs` (Grep the RPC patterns, `CarriedBy`, `HandsFull`), `Net/NetCreature.cs`, `Net/NetItem.cs`, `Creatures/Creature.Net.cs`, `docs/COOP.md` (the local two-copy test), plus each new system's main file.

**Build:**
- **Buggy:** a NetworkObject. Ownership transfers to the driver's client on entering the driver seat (instant steering), using NetworkTransform with interpolation. Seats are claimed through the host. Fuel and damage are host-owned NetworkVariables.
- **Carcasses:** host-owned physics. A carrier's client requests a pickup. While carried, ownership goes to the carrier (smooth hands). Drop and throw go back to the host. **Two-carrier lift** for big carcasses: both players hold E on it, and it's carried between them at the speed of the slower one.
- **Cut table:** the host rolls the organs (seeded per carcass). The cutting player's deviation results are sent to the host. The reveal plays for everyone watching.
- ShipStock, the vat, recipes, deeds, licences and region unlocks are host-owned and replicated.
- **Lure:** carry ownership like carcasses; the heat meter is host-computed.
- **Stalker:** host-run like other creatures (replica on clients). The blind-side logic uses **all** players' views (clients send camera forward at 10 Hz through NetPlayer). The pin, rescue and gun pickup are host-decided.
- **Test:** the local two-copy test from `docs/COOP.md` (`-host-local` / `-join-local`, both with `-mute`). Script what you can. Report what you verified by hand versus by script.

---

## T13 · Regression run, build, smoke test (Haiku)

**Goal.** Check everything without changing game code (only tiny obvious fixes, like a missing `using`).

**In v2 this runs at the end of every milestone.** Run only the suites whose `Editor/<Name>Commands.cs` file exists (Glob the Editor folder first); the list in step 3 also includes `CrossbowCommands`, `SledCommands` and `SaveCommands`. After the smoke test, when the step says "zip", refresh `Builds/HazardPay-coop.zip` from `Builds/Windows/` without the `*_BurstDebugInformation_DoNotShip` folder. Don't try to fix failing tests: report them, and the main session sends them to the agent that built the feature.

**Keep every milestone's build (2026-12-22):** after the smoke test, copy `Builds/Windows/` (without the `*_BurstDebugInformation_DoNotShip` folder) to `Builds/Milestones/<M1|M2|M3|M4|M5>/`, so the user can play each milestone later even though the build continues. If the smoke test shows exceptions, still copy it and say so in the report.

**Steps:**
1. `refresh`, then check `console.log` for `error CS`. Report any errors.
2. `play`, then `exec HazardPay.EditorTools.PlaytestCommands.BeginAndLand`.
3. Run each suite, saving the output to `docs/test-results/<suite>.txt`: `VehicleCommands.Run all`, `CarryCommands.Run all`, `OrganCommands.Run all`, `MapCommands.Run all`, `BrainCommands.Run all`, `StalkerCommands.Run all`, `ProgressionCommands.Run all`, `VatCommands.Run all`, `Region1Commands.Run all`, `EquipmentCommands.Run all`, `MechanicsCommands.Run all`, then `AiPlaytestCommands.RunAll` and `AiPlaytestCommands.Report`. Run `BeginAndLand` again before each suite.
4. **Build:** `stop`, then `exec HazardPay.EditorTools.PrototypeBuilder.Build`. If that name doesn't exist, Grep `PrototypeBuilder.cs` for the public static build method.
5. **Smoke test:** run `HazardPay/My project/Builds/Windows/HazardPay.exe -mute -autoland -screen-fullscreen 0`. Wait 100 s, then close it. Read `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Hazard Pay\Player.log` and count `Exception` lines and "ICU".
6. **Report:** a table of suite → passed/failed counts, the failing test names with one-line reasons, and the build/smoke result.

---

## New and changed tasks (v2)

Where a "changes" section disagrees with the original task section, the changes section wins.

**Co-op rule for every step from M1.5 on:** S1 sets the pattern for network ownership of physics objects. Later steps build their feature host-authoritative from the start and follow that pattern (read the S1 "In the game" note), so that S2 and S3 only verify and fill gaps.

---

## M0.2 · Finish testing T3 and T4

**Goal.** Organs, the cut table, ship stock, and the buggy's fuel, damage, roadkill, pad and issue flow all pass their tests. Fix what fails.

**Steps:**
1. `refresh`; `console.log` must have 0 `error CS`.
2. `play`, `BeginAndLand`, then `exec HazardPay.EditorTools.OrganCommands.Run all`. Fix failures. `Bile` failed once before a swept-distance fix that was never re-run: check it first.
3. Take the two T3 `gameshot`s (mid-cut and the reveal) and one of a carried carcass. Look at them. Fix clipping, a table that floats or overlaps a station, and a body that blocks the camera.
4. `BeginAndLand`, then `VehicleCommands.SystemsRun all` and `SystemsReport`. Fix failures. The parking pad was chosen from measurements and never driven: drive the buggy onto it by script and confirm it counts as aboard.
5. Run `PlaytestCommands.StuckScan` and `OverlapScan`. The pad, the pump and the cut table must add no new hits.
6. Regressions, each after a fresh `BeginAndLand`: `VehicleCommands.Run all`, `CarryCommands.Run all` (the `Sell` test may need its expected value updated to the 30% whole-carcass rule), `EquipmentCommands.Run all`, `MechanicsCommands.Run all`.
7. Append proper "In the game" notes for T3 and T4, replacing the two status notes.

---

## T7 changes · Map in two parts

**Part a (M1.1): The Flats.**
- Do T7 items 1 (feature flags), 2 (`Regions.cs` with all five region records as data), 5, 6 and 7 as written.
- Item 3 (land): build **Region 1 only** (radius about 220 m around the ship), its border ridge, and the one pass towards Region 2 with a closed `RegionGate`. Beyond the ridge the land simply continues as low rolling ground to the invisible wall; put the wall 40 m outside the ridge for now. Write the chunking so that a later region is added by data, not by new code.
- Item 4 (flora): The Flats only.
- Tests: all of T7's except `Drive` to the pass, which becomes "drive to the closed gate" (use `VehicleCommands.Issue` to get a buggy).

**Part b (M2.1): Bloomfen.**
- Add Region 2's land (low flat basins, centre about 400 m from the ship, about 350 × 350 m), its border ridge, the haul track through it, its flora (giant flower stalks), its NavMeshSurface (built when unlocked), and the closed pass towards Region 3.
- Move the invisible wall to 40 m outside Region 2's ridge.
- Region 2 uses the existing small creatures as placeholder species with `ValueTier` 1.8.
- Add a test hook `MapCommands.Unlock 2`. Tests: `Regions`, `Gates`, `NavMesh` and `Drive` (ship → through the pass → the far side of Bloomfen and back) and `Perf`.

---

## T5 changes · Brain in two parts

**Part a (M1.2, Opus): the skeleton.** Do T5 items 1 (Wind), 2 (Senses), 3 (Awareness, including the fairness rule), 6 (Herds), 8 (the `Brain` component and the hook in `Creature`) and 9 (debug). Tests: `Wind`, `Crouch`, `Tells`, `Herd`, `Random`, then the old `AiPlaytestCommands.RunAll` + `Report`.
- Design the `Brain` so that part b adds Needs, Memory and the food chain as separate small classes without touching `Creature.cs` again. Until part b lands, action choice is a simple rule set: graze/wander when Unaware, the tell and investigate when Suspicious, flee or attack by temperament when Alert.
- In your "In the game" note, write a 15-line guide "How to add a species" and "How to add a module to the Brain". Later Sonnet steps rely on it.

**Part b (M3.1, Sonnet): the rest.** Do T5 items 4 (Needs + softmax utility choice, replacing the simple rule set), 5 (Memory, grudges), and 7 (food chain, scavengers; `Carcass.ScavengedSlots`). Tests: `FoodChain`, `Scavenge`, `Random` again, and every part-a test must still pass.
- **Added by the user (2026-12-22): carcass thieves.** In the scavenger module, a scavenger near a carcass does not only eat it. If a player is close or carrying it, the scavenger approaches with a clear tell, grabs a limb and tugs (the carrier feels the pull and is slowed), and if it wins or the body is unattended it drags the body away toward its home at walking pace. Hitting or shooting it makes it let go. Scavengers also raid bodies on the sled and in the buggy bed when no player is within 8 m. Scuttlers that arrive at a carcass smell come ready to fight for it (this restores the old rule). Tests: `Thief` (an unattended body is dragged at least 10 m), `Tug` (a carried body is contested and a hit frees it), `Raid` (a body is pulled out of the bed).

---

## T10 changes · Region 1 creatures in three steps

- **M1.3 Kiter:** item 1. The brain's part b doesn't exist yet, so the herd uses the part-a rule set; the lookout tell, downwind flight and lift-off are built here. Region 1's species list becomes Kiter herds only (remove the old placeholder creatures from Region 1).
- **M3.2 Chameleon:** item 2. It hunts Kiters at night using the part-b food chain.
- **M4.2 Bull Kiter:** items 3 and 4.
- **Organ burst by weapon (all three):** a torso hit bursts an organ with the weapon's `organBurstChance` (see N1), not a flat 25%.

---

## N1 · Crossbow

**Goal.** The first ranged weapon: silent, one shot, and the cleanest way to kill. Guns that come later are stronger but louder and burst more organs.

**Read first:** `Player/WeaponController.cs` (Grep how the pistol fires, reloads and is drawn), `Core/Content.cs` (Grep `Pistol` for the weapon data and the store entry), the `WeaponData` class, `Core/Shop.cs` (`IsOpen`), `Core/Noise.cs`, `Core/Organs.cs` (Grep the 25% burst roll), `World/Carcass.cs`.

**Build:**
1. `Content.Crossbow` ("Crossbow"), price 60, sold with 6 bolts; "Bolts ×6" is a separate store item at 10.
2. **Shooting:** one bolt loaded. Reload 2.2 s (can't sprint while reloading). The bolt is a real projectile: 70 m/s, gravity 9.8, a thin 0.5 m mesh, checked each frame by a raycast from its last position to its new one.
3. **Damage:** set it so that a Kiter-sized creature dies from one head or neck hit, or two body hits. Weak points count as they do for the pistol.
4. **Noise:** `Noise.Make` radius 6 when fired. No muzzle flash.
5. **Bolts come back:** a bolt that hits the world sticks in and can be picked up (tap E; it also works with the hold-E area pickup). A bolt that hits a creature goes back to the player who first picks up or cuts that creature's carcass. Store the count on the `Carcass`.
6. **Organ burst by weapon:** add `organBurstChance` to the weapon data: crossbow 0.10, knife 0.10, pistol 0.25, SMG 0.35, sniper 0.20, assault rifle 0.35. The creature records the chance of each hit beside its `ZoneHits`; `Organs` uses it in place of the flat 25%.
7. **Unlock:** hidden in the store until the crew has made its first kill this run. Use a simple run flag on `GameManager` (`FirstKillMade`); step M2.3 moves it to the `FirstKill` deed.
8. **Model:** a code-built placeholder (`CrossbowPlaceholderModel`: walnut stock, mustard limbs, a dark string) held with the existing first-person arms; reuse the pistol's hold pose.

**Tests** (`Editor/CrossbowCommands.cs`): `Unlock` (hidden before a kill, visible after), `Shot` (bolt drop at 40 m is between 1.2 and 2.0 m), `Kill` (one head hit kills a small creature), `Quiet` (a creature at 15 m facing away stays Unaware after a shot that misses it; a pistol shot alerts it), `Bolts` (world and carcass bolts come back), `Burst` (over 2,000 simulated torso hits, the crossbow bursts about 10% and the pistol about 25%).

---

## N2 · Hand sled

**Goal.** Before the buggy, a crew can move two small bodies at once.

**Read first:** `World/Carryable.cs`, `Player/PlayerCarry.cs` (the drag code), `Vehicles/BuggyBed.cs` (the cargo sensor), `Vehicles/BuggyPad.cs` and `BuggyFleet.cs` (how "aboard at launch" is decided), `Core/Shop.cs`.

**Build:**
1. Store item "Hand sled", price 20, available from the start. When bought it appears beside the ramp. One per crew.
2. `World/Sled.cs`: a Rigidbody (25 kg), a low-friction box 1.6 × 0.8 m with 0.25 m rails (placeholder: mustard runners, a walnut deck), and a cargo sensor reusing the `BuggyBed` logic. It fits 2 small bodies or 1 medium one.
3. **Pulling:** hold E on its handle. It follows on a 1.2 m rope joint, like dragging a body. Hands are full (no weapon). Speed × 0.8 empty and × 0.65 loaded. Tap E or G lets go.
4. Steep ground: on slopes above 25° a loaded sled slides back when released. Bodies can fall off when it tips.
5. **Aboard at launch:** inside the hold or on the parking pad counts as aboard. Left outside, it is lost and must be bought again.

**Tests** (`Editor/SledCommands.cs`): `Buy`, `Pull` (follows for 30 m without jitter), `Load` (two 35 kg bodies stay on over 30 m of flat ground), `Speed` (the two factors), `Launch` (lost outside, kept aboard), one `gameshot`.

---

## N3 · Cutting in orbit

**Goal.** Ground time is for hunting. Bodies brought aboard can be cut after launch, so the reveal is the end-of-day show.

**Read first:** `World/CutTable.cs`, `UI/CutView.cs`, `World/Carcass.cs` (Grep `DestroyAll`, the 40-body cap), `Core/GameManager.cs` (Grep `LaunchLocal`, the day-end flow), `Core/ShipCinematic.cs` (Grep `GatherRiders`).

**Build:**
1. Bodies inside the ship's hold when it launches are **kept**: they are skipped by `Carcass.DestroyAll` at day end, and they ride with the ship in the launch and landing cinematics (use the riders pattern, or make them kinematic children of the ship root during the cinematic and restore them after).
2. The cut table and "Sell stock" work in orbit exactly as on the ground.
3. At most 12 bodies aboard. When the hold is full, a body dropped inside gets a short Mr. Wick line and the day-end rule applies to it.
4. `Organs`: `KilledAtNight` and everything else is fixed at the kill, so cutting later changes nothing.

**Tests** (add to `OrganCommands`): `Orbit` (a body in the hold survives launch and day end, is cut in orbit, and its stock sells), `Cinematic` (bodies stay inside the hold through `LaunchWithCinematic` and `LandWithCinematic`), `Cap`.

---

## N4 · Tow hook, and when the buggy is issued

**Goal.** One player can bring a big body home. The buggy arrives the morning after the first quota is paid in full.

**Read first:** `Vehicles/Buggy.cs`, `Buggy.Systems.cs` (fuel burn), `BuggyFleet.cs` (Grep `Issue`), `Player/PlayerCarry.cs` (dragging), `World/Carcass.cs`, `Core/Organs.cs` (conditions), `Core/GameManager.cs` (Grep `BuggyIssued`, `QuotaPaid >= Quota`, `TrySpend`).

**Build:**
1. **Hook:** an Interactable at the buggy's rear. While you drag a body, tap E on the hook to attach it with a 2.5 m rope (a `ConfigurableJoint` with a linear limit, plus a `LineRenderer`). Tap E on the hook again to release. One towed body at a time. The sled can be hooked the same way.
2. **Towing:** the towed mass counts in the fuel burn like cargo. The rope snaps (with a toast) if the buggy exceeds 14 m/s while towing or the body gets stuck for 2 s.
3. **Tow wear:** for each 50 m towed faster than 6 m/s, a 15% chance (seeded from the carcass seed) that one random Intact organ becomes Nicked. Slow towing is safe.
4. **Issue timing:** the first time `QuotaPaid` reaches `Quota` in cycle 1 (at any sale, not at the cycle's end), set a run flag. At the **next landing** the buggy is issued with the existing Mr. Wick line. Remove the issue call from the cycle-end code. Spending lowers `QuotaPaid`, so set the flag only at the moment the quota is reached; it does not un-set.

**Tests** (add to `VehicleCommands.Systems`): `Tow` (a 380 kg body follows for 100 m; the rope releases), `TowWear` (fast towing nicks, slow towing doesn't, over 200 seeded runs), `Snap`, `IssueTiming` (quota paid on day 1 → buggy at the day-2 landing; not paid → none).

---

## T8 changes · Progression in two steps

- **M2.3:** items 1, 2, 5 and 6. Add to the deed store: **Crossbow and bolts → `FirstKill`** (replace N1's run flag); the hand sled is open from the start. Add the deeds `FirstCleanCut` and `BuggyEarned` (with a Mr. Wick line each). Rank still adds options only.
- **M4.3:** items 3 and 4, plus N8.

---

## N5 · Save at launch

**Goal.** A run can be stopped after any day and resumed later. There is no saving on the ground, so nothing can be undone.

**Read first:** `Core/GameManager.cs` (Grep `Save`, `Resume`, `BeginRun`, `LaunchLocal`, `RunSeed`; check what save code already exists and extend it rather than duplicating it), `Core/ShipStock.cs`, `Vehicles/BuggyFleet.cs`, `Core/Deeds.cs`, `Core/Regions.cs`, `Player/PlayerInventory.cs`, the main menu screen in `UI/` (Grep `MainMenu`), `Net/NetSession.cs`.

**Build:**
1. `Core/RunSave.cs`: one JSON file, `Application.persistentDataPath/run_save.json`, written when a launch completes (the ship is in orbit).
2. **Contents:** run seed, cycle, day, credits, quota and quota paid, deeds, regions unlocked, the buggy (issued, fuel, health, lost), the sled, ship stock, bodies aboard (their seed and data), the Stalker's stage (a plain int, 0 until M3.3 uses it), store state, and each player's bag and quick slots keyed by player (solo: one entry).
3. **Landing marks the save `landed`.** Loading a save marked `landed` resumes in orbit with that day spent and nothing sold from it. This is what stops quitting to undo a bad day.
4. **Main menu:** "Continue" appears when a save exists (shows cycle and day only). Starting a new run asks once before overwriting. A failed quota deletes the save.
5. **Co-op:** only the host saves and loads. Joining players get the host's state; a player with no saved entry gets the knife.

**Tests** (`Editor/SaveCommands.cs`): `RoundTrip` (save, reset, load: every field equal), `Landed` (a landed save resumes with the day spent), `Fail` (a failed quota deletes it), `Menu` (Continue shown only with a save; one `gameshot`).

---

## S1 · Co-op: bodies, carrying, the cut table, ship stock (M1.5, Opus)

**Goal.** Two to four players can all carry, drop, throw, load, cut and sell. This step sets the ownership pattern that every later physics object copies.

**Read first:** the T12 section (the bullets for carcasses, the cut table and ShipStock), `Net/NetGame.cs`, `Net/NetPlayer.cs` (Grep `CarriedBy`, the RPC patterns), `Net/NetItem.cs`, `Creatures/Creature.Net.cs`, `World/Carcass.cs`, `World/Carryable.cs`, `Player/PlayerCarry.cs`, `World/CutTable.cs`, `UI/CutView.cs`, `Core/ShipStock.cs`, `World/Sled.cs`, `docs/COOP.md` (the local two-copy test).

**Build:**
1. Bodies are host-owned physics. A client asks to pick up; while carried, ownership moves to the carrier's client; drop and throw hand it back to the host with its velocity.
2. **Two-carrier lift** for bodies over 150 kg: both players hold E; it hangs between them and moves at the slower player's speed; either letting go drops it.
3. The host rolls organs from the carcass seed. The cutting client sends its result (which organs were nicked, bile burst) and the host applies it. Everyone aboard sees the reveal.
4. Ship stock, selling, the sled, bolts stuck in bodies, and bodies kept aboard across launch are host-owned and replicated.
5. Put the shared part in a base class or helper (`NetCarryable` or similar) and document it in your "In the game" note: "How to network a new physics object" in 15 lines. S2, the Stalker and the lure follow it.

**Tests:** script what can be scripted with the two-copy launchers (`-host-local` / `-join-local`, both `-mute`); report what was verified by script and what by hand. Solo suites must still pass.

---

## S2 · Co-op: buggy, tow, deeds, saves (M2.5, Opus)

**Goal.** The crew drives together.

**Read first:** the T12 section (the buggy bullet), the S1 "In the game" note, `Vehicles/*`, `Core/Deeds.cs`, `Core/RunSave.cs`.

**Build:** the buggy is a NetworkObject; ownership moves to the driver's client when they take the driver's seat; seats are claimed through the host; fuel, damage, the hook and the towed body are host-owned; cargo in the bed stays host-simulated (check that bodies don't jitter in the bed of a client-owned buggy, and if they do, parent them softly to the bed while it moves). Deeds, the store's state, the issue flag and region unlocks replicate. Only the host saves.

**Tests:** as S1. Include "client drives with the host as passenger and 3 bodies in the bed for 200 m".

---

## T6 changes · The Stalker

Build T6 as written, with these changes. Build it **host-run from the start**: replicas on clients, blind-side logic fed by every player's camera forward (sent at 10 Hz through `NetPlayer`), and the pin, rescue and gun pickup decided by the host.

1. **Flare escape.** A pinned player with a flare in a quick slot sees "Hold E: Flare". Holding E for 0.5 s inside the window lights it at their feet, uses it up, breaks the pin, and the Stalker flees and lies low for 60 s. Without a flare there is no escape. The window (also the rescue window) is 4 s at stages 0–1, 3 s at stage 2, and 2.5 s at stage 3.
2. **One kill a night.** After it kills a player it leaves (taking a dropped gun if one is within reach) and does not return until the next dusk. Creature kills don't end its night.
3. **Warning shot.** When armed, its first shot each night always misses, landing 1–2 m from the target with a visible tracer and impact. Accuracy then follows the T6 rule.
4. Its stage is stored in `RunSave`.
5. Deeds: `StalkerDrivenOff` and `StalkerKilled` call `Deeds.Earn`.
6. Extra tests: `FlareEscape` (with and without a flare, at each stage's window), `OneKill` (after a kill, no strike until the next dusk), `WarningShot` (20 nights: the first shot never hits).

---

## T9 changes · Vat and lure

1. **Ruined organs make the fuel.** Burst and Nicked organs go into ship stock too, marked ruined (Burst still sells for 0, Nicked for half). The fuel recipe becomes: **any 3 ruined organs → one Fuel can**. Remove "2 Commons → Fuel can".
2. Mixing a Nicked organ into any other recipe counts as its rarity but lowers the product's value by a quarter.
3. Build the vat, the recipes and the lure host-authoritative, following the S1 note.

---

## N8 · Each species has its own cut

**Goal.** The cut stays interesting, and knowledge is earned and kept across runs.

**Read first:** `UI/CutView.cs`, `Core/Organs.cs`, the Field Guide code from this same step (T8 item 4).

**Build:**
1. `CutPattern` per species in `Organs`: a guide polyline of 3–5 segments in the body's local space, and where the bile sac lies on it. Make each species' pattern clearly different (Kiter: a long curve under the bladder; Chameleon: a zigzag along the flank; Bull Kiter: two separate cuts).
2. The Field Guide counts **clean cuts** per species (a cut with nothing nicked), saved with the other records.
3. **Fewer than 3 clean cuts:** no guide line and no visible bile sac; only the start and end marks are shown. **3 or more:** the guide line and the bile sac are drawn. The first time, Mr. Wick announces that the species has been added to the Field Guide.
4. Earn the deed `FirstCleanCut` on the first clean cut of a run.

**Tests** (add to `OrganCommands`): `Blind` (no guide before 3 clean cuts), `Learned` (the guide appears after 3 and persists across a run reset), `Patterns` (each species' pattern differs).

---

## S3 · Co-op sweep (M4.4, Opus)

**Goal.** Everything works with two players, end to end.

**Read first:** the T12 section, the S1 and S2 notes, and the "In the game" notes of M3 and M4.

**Build:** verify and fill gaps for the vat, recipes, the lure (carry ownership as bodies; heat computed by the host), the boss summon, licences and gates, the Field Guide and Record Wall (each player keeps their own file; the wall shows the host's), learned cut lines (the cutter's own knowledge decides what they see), and the Stalker with two players.

**Test:** the full two-copy run: land, kill, carry, sled, cut, sell, earn the buggy, drive together, tow, summon and kill the Bull Kiter, unlock Region 2, launch, save, Continue. Report each step as verified by script, by hand, or not verified.

---

## N9 · Dev test menu and the playtest guide (M5.0)

**Goal.** The user can reach and test every new mechanic in minutes, without playing three in-game days to get there.

**Read first:** `Editor/PlaytestCommands.cs`, `Editor/VehicleCommands.Systems.cs` (`Issue`), `Editor/MapCommands.cs` (`Unlock`), `Core/GameManager.cs` (Grep `PlaytestStartCredits`), `Core/DayCycle.cs` (`SkipToNight`), `Net/NetSession.cs` (how `-autoland` reads a command-line flag), the "In the game" notes of every step in this file (for the test hooks each feature already has).

**Build:**
1. `UI/DevMenu.cs` (runtime, not Editor): a plain IMGUI panel toggled with **F9**, only when the game was started with the `-dev` flag or runs in the editor. Host or solo only.
2. Buttons, each calling existing runtime code (move logic out of Editor classes where needed, keeping the Editor commands working): +500 credits; pay the quota; skip to dusk; skip to the end of night; issue the buggy; refuel; give crossbow + bolts, flares, sled; spawn a Kiter herd / a Chameleon / the Bull Kiter 30 m ahead; kill what I'm looking at (leaves a carcass); put a fresh carcass at my feet; force a Legendary organ in the next cut; add 6 random organs to ship stock; unlock Region 2; summon the Stalker now and set its stage 0-3; teleport to the ship / the gate / Bloomfen; toggle god mode.
3. `Content.PlaytestStartCredits` becomes 0 for normal play; the old 500 applies only with `-dev`.
4. Launchers in `Builds/Windows/`: `Play.bat` (normal), `Play-dev.bat` (`-dev`), next to the existing host/join ones.
5. Write `docs/PLAYTEST-HUNT.md` for the user: a checklist with one short block per mechanic (what to do, what should happen, which F9 button gets you there), in the order of the loop: stalk and wind, kill, carry, sled, cut and organs, sell, crossbow, buggy, fuel and damage, tow, deeds and store, save and Continue, Region 2, Chameleon, carcass thieves, Stalker (glimpse, pin, rescue, flare, stolen gun), vat and recipes, lure and Bull Kiter, licence, Field Guide, co-op (how to start two copies and what to try). End with "What to tell Claude": fun, pace of a day, anything confusing, bugs.

**Tests:** every button runs without an exception in a landed solo game (script them through a `DevCommands.Run all` editor test); the panel does not open without `-dev` in a build.

---

## In the game (agents append notes below)

### T2 · Physical carcasses: in the game
- Files: `World/Carryable.cs` (generic carry base: `Mass`, `Carriers` list for T12, hold E 0.4 s), `World/Carcass.cs` (+ `CarcassIntake` trigger), `Player/PlayerCarry.cs` (added to the player on first pickup), `Editor/CarryCommands.cs`. Changed: `Creature.cs` (`BecomeCarcass` makes a `Carcass` instead of a `Corpse`; `ZoneHits` torso/head/limbs; Siphon ignores carcasses; Scuttlers still scavenge `Carcass.All`), `PlayerInventory` (speed/sprint/jump factors, G handled by PlayerCarry), `WeaponController`, `PlayerFlashlight`, `PlayerInteractor`, `DepositChute` (intake volume, chute-local (0,0.7,1.1), 1.8 x 1.4 x 1.2 m), `GameManager` (`Carcass.DestroyAll` at day end/reset).
- Keys: hold E = pick up / drag; tap E or G = drop; hold G (0.3 s+) and release = throw. Carrying: no weapon, no flashlight, speed x (1 - mass/400, min 0.45), no sprint, no jump over 60 kg. Over 150 kg: drag only, 1.6 m/s.
- Mass: small 35, medium 120, large 380, boss 900 kg, times Size (0.7 to 1.4). Up to 4 limb segments per body are rigid bodies on CharacterJoints (+-40 deg). Max 40 carcasses (oldest far ones go first); all go at day end.
- Throw speed 8 / (1 + mass/70) m/s; hold point 0.9 m ahead, 0.4 m below the camera, body tilted 35 deg.
- Selling: a carcass inside the chute's intake volume pays its death-time loot value into credits and quota (`Carcass.Sell`).
- Co-op: only the host/solo owns physics; crewmates' copies are kinematic (old DeathFall) and can't be lifted yet ("Only the host can move bodies for now"). Old `Corpse` harvest no longer used for creatures (class kept).
- Tests: `exec HazardPay.EditorTools.CarryCommands.Run all` then `.Report`; `.Pose` + gameshot + `.Release` for the visual check.

### T1 · Buggy core (done)
- Files: `Scripts/Vehicles/Buggy.cs` (physics, seats, winch, `SpawnAtShip/Despawn`, `SetInput`), `BuggyModel.cs` (`BuggyPlaceholderModel`, code-built, no Blender), `BuggySeat.cs` (Interactable: tap E = nearest free seat, hold E = winch), `BuggyBed.cs` (cargo sensor: `Cargo`, `CargoMass`). Tests: `Editor/VehicleCommands.cs` (`Run all|DriveTest|Slope|Seats|Bed|Flip`, `Shots parked|drive|stop`, `Info`). Tests step physics by hand (`Buggy.ManualStepping` + `Physics.Simulate`) on a private arena at (2000,0,2000).
- Hooks: `PlayerLook` vehicle mode (`EnterVehicle/ExitVehicle`, yaw clamp +-120 deg for seats, free on the bed, vertical lag 0.06 s, bump dip x `Settings.ShakeIntensity`, FOV +6, a third of the body roll); `PlayerInteractor` is off while seated; `WeaponController` blocks the driver (`Buggy.CanUseWeapons`); `GameManager.LandLocal` spawns it (offline only, T12 syncs) and `LaunchLocal` despawns it.
- Frame: origin at the chassis underside, +z forward, wheel anchors at y 0.39, rest height 0.45. Seats: driver, passenger, rear bench x2, and "Bed" (stand). Exit tries the seat's side, other side, rear, front with a capsule check.
- Keys: W/S throttle and brake/reverse, A/D steer, Space handbrake (rear grip x0.35), E get in/out. Spec numbers are the defaults. Additions: 4-wheel drive, wheels rise at most 5 m/s (steps feel like ramps), parking hold under 1.5 m/s, bump stop, air extra gravity 1.5 g.
- Results: 0-15 m/s 4.78 s, top 18.4, brake from 15 = 12.2 m, turn circle at 8 m/s 18.9 m, roll 1.0 deg at 12 m/s, 0.4 m step 1 swing, 20 deg ramp climbed, 3 x 80 kg = 240 kg (springs 9.0 -> 10.6 cm), flip prompt after 3 s and upright in 2 s.
- Spawn spots are checked with `Land.IsFlat` (the old west side sat against a ridge); it parks at about (7, -34) on the road, facing +z.

### T3 · Organs, cut table, ship stock, selling: in the game
- Files: `Core/Organs.cs` (Rarity, OrganDef, seeded `Roll`, modifiers, bursts, stomach finds, `WholeCarcassValue`), `Core/ShipStock.cs` (+ `OnOrganRevealed`, `OnCarcassCut` hooks; cleared in `GameManager.BeginRun`), `World/CutTable.cs` (placeholder table in the hold, snaps one carcass, tray blobs, remains fade), `UI/CutView.cs` (cut minigame), `Editor/OrganCommands.cs`. Changed: `Carcass` (`Seed/Organs/ChuteValue/Cut`), `DepositChute` (hold E sells stock), `Content.RegionValueTier`, `PlayerCarry` (hold point lower and to the right), `MapView`.
- Odds per carcass: 2 Commons, Uncommon 40%, Rare 8%, Epic 2%, Legendary 1 in 200; night x1.5, variant x2, size > 1.2 x1.5; boss always a Legendary heart. A whole carcass through the chute pays 30%.
- Cut: hold the mouse on the guide line; nicks at 3 cm, slips at 8 cm, bile sac bursts within 2 cm (swept check), Esc cancels. Test hooks `ScriptedOffset/ScriptedSide/SpeedScale/PauseAt/HoldReveal`.
- Tests: `OrganCommands.Rolls`, `Modifiers`, `Run all` then `Report` (CutPerfect, CutSloppy, Bile, Roadkill, Sell, Table: all pass); `Shot mid|reveal` + `gameshot` + `Release` for the visuals. Shots reviewed: no clipping; the placeholder body and organ blobs are plain (real models later).
- Not done: co-op sync of stock and cuts (host/solo only), real models.

### T4 · Buggy systems: in the game
- Files: `Vehicles/Buggy.Systems.cs` (fuel, damage, noise, stalls, smoke, bites, collisions), `BuggyFleet.cs` (issue, land, launch, lost fee), `BuggyPad.cs` (painted parking pad at (7, -34), half size 2.7 x 4.4; counts as aboard, the hold is too tight), `FuelPump.cs` (hold E fills, tap E repairs), `JerryCan.cs`, `BuggyService.cs` (hood: pour / Repair Kit), `BuggyHud.cs`, `Creatures/Creature.Buggy.cs`, `Editor/VehicleCommands.Systems.cs`. Edited: `Buggy.cs`, `WeaponController`, `GameManager` (`BuggyIssued`, issued at the first quota), `Shop/Content/ItemData`, `Creature.cs` (roadkill flag), `Carryable/PlayerCarry`, `WorldBuilder.cs`.
- Tuning: tank 5 min full throttle, idle 1/8, burn x (1 + cargo/1000); ram damage to the buggy = speed^2 x mass / 120,000; creature takes speed^2 x 1.2 (kills a 55 hp Pipe Lurker at 10 m/s, a 380 kg Rustback stops the buggy hard); bites 0.08 x scale; engine noise 35 to 60 m every 0.5 s; replacement fee 150 (or what is left).
- Tests: `VehicleCommands.SystemsRun all` then `SystemsReport` (all 21 pass, incl. `Pad`: driven off and reversed back on, counts as aboard and rides the ship; `Launch` sets quota paid by reflection so the cycle can't end); `VehicleCommands.Issue` is the hook.
- Not done: co-op sync, real model, the pad's turn-in from the north is cluttered (a prop at about (10, -10.5) blocks a U-turn).

### T7 part a (M1.1) · Map shell, The Flats: in the game
- Files: `Core/Features.cs` (flags, all false), `Core/Regions.cs` (five `Region` records as data: centre, radius, `Built`, `PassTo/PassAngle`, `ValueTier`, ground colours, species names, day/night population; `At`, `IsUnlocked`, `Unlock`, `WorldBounds`, `WallBounds`), `Core/Land.cs` (rewritten: chunked), `Core/WorldBuilder.Regions.cs` (`BuildRegionNavMesh(id)`, gates, Flats flora), `World/RegionGate.cs`, `Editor/MapCommands.cs`. Changed: `WorldBuilder.cs` (gating, walls from `Regions.WallBounds`, far plane 900, `BuildMs`), `.Roads.cs` (`RoadSpines` is computed: main road + a haul track to each pass; lamps 3.4 m off the track), `.Sites.cs` (region resident entries, `SiteInfo.Region`), `CreatureSpawner` (region spawning), `Director`/`ShipCinematic` (use `Regions.At`), `GameManager` (`RegionsUnlocked` bitmask, reset each run; `RegionGate.RefreshAll()` at each landing), `PlantCommands` (plant tests skipped).
- Flags off: scrap, plant (not built, no `RebuildInterior`), horror props (`PlaceStory` still dresses the ship and Mr. Wick), Siphon (also not sent by the Director), old sites, lockers, lore notes, rock/oil scenery and tracks. `InteriorOrigin` moved to x = 4000 so "indoors" checks (x > origin - 20) never fire in the regions.
- Land: 96 m chunks over `Regions.WorldBounds()`; LOD1 6 m grid always, LOD0 2 m within 220 m of a viewer, `MeshCollider` only on LOD0 chunks within 160 m of a viewer (players, 25 m ahead of the buggy, or a chunk with an awake creature), swapped every 0.5 s (3 new LOD0 meshes per tick). 3 m skirts hide cracks; normals come from the height field. `Land.Height` stays exact and pure; ridge = 26 m gaussian ring at `CrestRadius` (Radius - 5), pass = flat 15 m corridor (pad capsule) from crest-35 to crest+45. Region 1: centre = ship (0,-50), radius 220; Region 2 is at 400 m east (data only, `Built` false): flip `Built`, add its flora kit in `BuildFlora`, call `Land.Invalidate()`/`WorldBuilder.ResetSpines()` before building. Gate closed at (215,-50) facing +x; the wall is at x = 255.
- Flats flora (361 instances, 60 ms): 34 stone fins (upright box colliders), 110 bulb plants (capsules), 230 grass tufts (no collider, static batched). Ground tint = Region 1 `GroundA`.
- Spawning: region entries keep 10 residents by day / 9 at night (2/3 Scuttlers, rest Rustbacks; Scuttlers in packs at night), only within 320 m of a contractor, none within 20 m (35 m at night), despawned quietly beyond 420 m, cap 40; leash 45 m. NavMesh: one surface per region, Volume = radius + 10 m, voxel 0.3 (baked in about 0.3 s with every chunk collider on, then released).
- Tests: `MapCommands.Run all` (Build Regions Gates NavMesh Streaming Spawn Walk) after `BeginAndLand`; `MapCommands.Drive` then `DriveReport` (buggy ship -> closed gate, about 25 s); `MapCommands.Unlock <2..5>`; `MapCommands.Ahead` (what is in front of the buggy). Results: build 0.5 s total (land 40 ms, navmesh 260 ms, flora 45 ms), 10/10 region points, gates closed -> open at the next landing -> closed on a new run, StuckScan 300: clean 182, wall 4, low-ledge 1, snags 0, Drive PASS (stops 4 m short of the barrier). Equipment 17/17 and Mechanics all pass.
- Not done / notes: the 60 fps check was not measured (editor unfocused); old AI tests that rely on sites (`Swarm`, `Leash`) may need adapting in M1.2. Buggy is issued with 10% fuel (tests fill it).

### T5 part a (M1.2) · Creature brain v2 skeleton: in the game
- Files: `Core/Wind.cs` (one wind per day from RunSeed + cycle + day, +-15 deg gusts over 20-40 s; `Wind.Dir` = the way it blows TOWARD, `Angle`, `Strength` 0.2-1, `Upwindness`, test `Override(angle, strength, noGusts)`/`ClearOverride`), `Creatures/Brain/` (`BrainProfile.cs`: `SenseProfile`, `AlertResponse`, `BrainProfile`, `SpeciesBrains` registry; `Senses.cs`; `Awareness.cs`: `Track` per target + stages + fairness gate; `BrainModule.cs`: `BrainAction`, `ActionScores`, `IActionChooser`, `RuleChooser`, `BrainModule`; `Herd.cs`; `Brain.cs`), `Creatures/Creature.Brain.cs` (the glue), `Editor/BrainCommands.cs`. Changed: `Creature.cs` (hooks below), `Creature.Temperament.cs` (`GiveUp` -> `brain.Forget()`), `Core/Atmosphere.cs` (dust sheets and motes drift along `Wind.Dir`, emitter kept upwind of the camera). Grass sway: not done (the flora has no sway support yet).
- Hooks in `Creature.cs` (all `if (brain != null)`, so a species without a profile runs the old code): the factory calls `AttachBrain()` (host/offline only, never replicas); `Update` runs `BrainSense` instead of `UpdateSenses`+`TemperamentTick`, then `BrainTick` owns the calm states (Wander, Investigate, Watch, Flee) and returns before the old state switch; the fight states (Chase, Circle, Tell, Attack...) stay Creature's. `StartTell` asks `brain.Awareness.MayStrike` first; if not, `BrainDemandTell` (stop, face, soft call in Watch until the tell is served). `OnNoise` -> `brain.Hear`, `OnScent` -> `brain.Scent`, `TakeHit` -> `brain.OnHurt` (exempt + herd alarm + flee heading), `AlertNearby` skips brain creatures that would flee (they answer the herd alarm instead), `UpdateVisuals` -> `BrainPose` (head down while grazing).
- Tuning: stages Unaware < 0.3 <= Suspicious < 0.7 <= Alert (0.08 hysteresis); fairness `Awareness.MinTell` 1.0 s (Scuttler 1.1, Rustback 1.3); senses tick every 0.2 s, choice every 0.5-1.0 s or at once on a stage change/alarm. Sight: light day 1 / dawn 0.8 / dusk 0.6 / night 0.35, lamp toward x1.6, crouch x0.6, still x0.5, sprint x1.4, needs a clear ray to head or chest. Footsteps carry 1.5 m crouched / 6 m walking / 14 m sprinting, a wall halves them. Smell plume from the target: 2.5x range downwind, 0.6x across, 0.3x upwind; carcass (or `Senses.CarriesScent`, for the T9 lure) x2, `Senses.InWater` hook x0.5. Vibration: ground speed (crouch x0.1), a driven buggy at 3x range. Herd alarm: same species within 30 m, any brain creature within 15 m, each answers after 0.15-0.6 s; flee heading = 55% away + 45% downwind (never back toward the threat), +-25 deg each.
- Profiles: Scuttler = ears first (hearing 1.0, feel 0.4, sight 0.35 22 m fov 150, smell 0.3 9 m), skittish by day (flees with the herd), pack hunter at night. Rustback = nose first (smell 1.0 14 m, sight 0.35 20 m fov 170, hearing 0.3, feel 0.25), territorial: watches from afar, warns then charges inside its personal space (8 m / 11 m at night).
- Tests (after `BeginAndLand`; they park the player in the ship, pause the spawner and the Director, and use a scripted bot target): `BrainCommands.Run all` (Wind Crouch Tells Herd Random, about 4 min) + `BrainCommands.Report`. Results: Wind PASS (upwind noticed at 31 m, downwind 2.7 m: 28 m closer), Crouch PASS (front 8.9 vs 17.1 m, behind 2.7 vs 6.0 m), Tells PASS (20/20 provocations attacked, 0 unfair, 5 after a shot), Herd PASS (5/5 within 30 m fled in <= 0.6 s, the one at 42 m stayed), Random PASS (0/45 identical path pairs). Old suites: `AiPlaytestCommands.RunAll` 7/7 PASS, Equipment 19/19, Mechanics all pass. Debug: `BrainCommands.Show [name]` (stage, meter, tell time, action, top-3 scores, tracks, log), `Profiles`, `Poke [name]` (1-damage hit on the nearest).
- Not done / notes: Needs, Memory, the food chain and `Carcass.ScavengedSlots` are part b. Carcass scent (`Noise.Scent`) is a plain 0.45 jolt to brain creatures (no wind) and replaces the old "Scuttlers come ready to fight" rule; part b's scavenger module should take this over. A crewmate's carried carcass doesn't count for smell until T12 (local player only).

**How to add a species (Brain)**
1. Make the species as before (`CreatureData` in `Core/Content.cs`, a body in `CreatureModels`); its `displayName` is the key.
2. In `SpeciesBrains.Build()` (`Creatures/Brain/BrainProfile.cs`) add `profiles["Name"] = new BrainProfile { ... }` (or call `SpeciesBrains.Register(p)` from the species' own setup code).
3. `Senses`: give the main sense 1.0 and the others 0.15-0.4; set `SightRange`, `Fov` (full angle), `HearingRange` (x on how far sounds carry), `SmellRange`, `VibrationRange`.
4. `Response`: `Flee`, `Attack`, `Territorial` or `FleeByDayHuntByNight`; for a new temperament add an enum value and a case in `RuleChooser.AlertAction`.
5. `Gain` (meter per second at full strength, ~0.8-1.0) and `Decay` (~0.1-0.15/s; x0.7 at night); `TellSeconds` >= 1.0 (the fairness minimum is enforced anyway).
6. `Herd` + `HerdRadius` (30 m) if it answers its own kind's alarm calls; `GrazeShare` (idle time spent standing vs wandering).
7. Nothing in `Creature.cs` changes: every creature built with that `displayName` gets a Brain on the host (`AttachBrain`).
8. The tell the player sees is the Watch state: pose in `Creature.UpdateVisuals` (case `State.Watch`), the soft call in `Creature.Brain.cs` (`BrainTick`, Watch); give a new species its own look there.
9. Fight moves (chase, wind-ups) stay in `Creature.ChaseTick` by `CreatureRole`; `StartTell` already asks the fairness gate.
10. Check it: `BrainCommands.Profiles`, then spawn one and watch `BrainCommands.Show <name>` while you sneak up / sprint / stand upwind.
11. Add the species to the `BrainCommands` tests if it has a new rule (copy `WindTest` for a nose, `CrouchTest` for ears).
12. Replicas never get a Brain (the host's state is published as before).

**How to add a module to the Brain**
1. Make a class in `Creatures/Brain/` deriving `BrainModule` (one file per module: `Needs.cs`, `Memory.cs`, `FoodChain.cs`...).
2. Override only what it needs: `OnAttach()`, `Tick(dt)` (every host frame, before the senses), `SenseGain(track, reading)` (x on how fast a target fills the meter: grudges), `Score(scores)` (add to or scale `ActionScores` before the pick), `Execute(action)` (carry an action out yourself, return true; e.g. `EatCarcass`), `OnHurt(by, at)`, `OnStage(from, to)`, `Describe()` (one line for `Show`).
3. Attach it per species in `Creature.AttachBrain()` (`Creature.Brain.cs`): `brain.Add(new Needs())`; or give `BrainProfile` a list of module factories and attach them all there (one place, no other Creature edits).
4. Per-target data: keep it in the module, or use `Track.GainScale` (a multiplier the meter fill already applies) and `Track.LastKnown/LastSensed`.
5. To replace the rule set (part b's softmax): write an `IActionChooser` (`BaseScores` + `Pick`) and set `brain.Chooser = new SoftmaxChooser()` in `AttachBrain`; `brain.Random` is the brain's own RNG.
6. Movement for a new action: if no existing action fits, add a `BrainAction` value and handle it in `Execute`; only when it needs a new kind of movement add a case to `Creature.Execute`/`BrainTick` (`Creature.Brain.cs`, not `Creature.cs`).
7. Keep fairness: never set a creature hostile and strike in one go; let the fight code's `StartTell` gate do it (it demands the tell).
8. Events for tests: `Brain.StageChanged`, `Awareness.Log` (`Note(...)`), and `Creature.AttackStarted`.

### T10 part 1 (M1.3) · Kiter herds, Region 1: in the game
- Files: `Creatures/Brain/KiterBehaviour.cs` (`KiterHerd` + `KiterBehaviour` module), `Creatures/KiterBody.cs` (neck, bladder swell, leg fold, graze), `Creatures/Creature.Kiter.cs` (`EnterAir/ExitAir/AirborneTick`, `PopBladder`), `Editor/Region1Commands.cs`. Changed: `CreatureRole.Grazer` (end of enum), `Content.Kiter/KiterHide/GildedKiterHide` (items appended), `Resident.Herd`, `CreatureSpawner.SpawnHerd` (herds of 5-9, only whole herds refill), `Regions` (Region 1 = Kiter, 14 day / 9 night), `CreatureModels.Kiter`, `CreatureRig.Fold`, `WeakPoint.Bladder/SizeScale`, `Organs` (Kiter names, bladder burst via `ZoneHits[3]`), `BrainProfile.DownwindBias` + `Modules` (module factories per species), `Herd.FleeHeading(..., windShare)`.
- Rules: lookout = one animal per herd, every 10-20 s, neck up 3.5-5 s (sense gain x1.5). Flee heading 75% downwind, never toward the threat. Lift-off (shot and survived, a hostile predator within 10 m, or Alert with a threat < 5 m): bladder swells x1.4, legs fold, rises to 3-8 m, drifts downwind (1.1 + 1.6 x wind m/s, stops at the region edge) for 10-20 s, descends 2.2 m/s, 15 s cooldown. The bladder is an always-exposed weak point: any hit kills and bursts the Bladder sac. Herd home moves 20-30 m every 70-130 s.
- Shared fix: a flee in progress is no longer cancelled by calm actions (`Creature.Brain.Execute`).
- Tests: `Region1Commands.Run all` (Herd, Lift, Bladder: all pass), `Shot herd|lookout|lift` + `gameshot` + `Release`. Brain 5/5, AiPlaytest 7/7, Equipment and Mechanics 0 FAIL.
- Not done: `organBurstChance` by weapon (needs N1), co-op replicas have no Brain (no lookout/swell/fold visuals), the bladder glow is very bright (placeholder). Chameleon M3.2, Bull Kiter M4.2.

### N1 Crossbow (M1.4): in the game
- Files: `World/CrossbowBolt.cs` (projectile: 70 m/s, gravity 9.8, raycast per step via `Buggy.WeaponCast`; sticks in the creature or drops as a `Bolts` world item), `Data/WeaponData.cs` (`ammoItem`, `projectile`, `projectileSpeed`, `noiseRadius`, `quiet`, `organBurstChance`), `Core/Content.cs` (`Crossbow`, `Bolts`, `CrossbowPickup`, `AmmoFor(weapon)`; prices `CrossbowPrice` 60, `BoltsPrice` 10 for a pack of `BoltsPerPack` 6), `Core/Shop.cs` (`ShopKind.Crossbow/Bolts`, gated on `GameManager.FirstKillMade`), `Player/WeaponController.cs` (quiet fire, `BuildCrossbowModel` placeholder, sprint blocked while reloading), `Core/Organs.cs` (`Roll(..., burstChances)`), `World/Carcass.cs` (`Bolts`, `ReturnBolts`), `Editor/CrossbowCommands.cs`, `Editor/TestRun.cs` (shared coroutine runner for new suites).
- Numbers: damage 34 (weak spot x2), reload 2.2 s, magazine 1, noise radius 6 (pistol is far louder), organ burst chance per hit: knife 0.10, crossbow 0.10, pistol 0.25, sniper 0.20, SMG and rifle 0.35 (default 0.25). A purchase gives the crossbow loaded plus 5 spare bolts.
- Bolts: a bolt in a living creature stays with it and comes back when its body is picked up or put on the cut table; bolts that miss are `Bolts` items on the ground.
- Tests: `CrossbowCommands.Run all` + `Report` (Unlock, Buy, Shot, Kill, Quiet, Bolts, Burst: 7/7). `CrossbowCommands.Hold` gives and selects the crossbow for a `gameshot`.
- Not done: no real model (code placeholder), no bolt sound of its own, co-op: other players don't see the bolt (T12).

### N2 Hand sled (M1.4): in the game
- Files: `Vehicles/Sled.cs` (the object, its rope, its static state: `Owned`, `Buy`, `OnLand`, `OnLaunch`, `ResetRun`), `World/Carryable.cs` (new virtuals `DragOnly`, `DragSpeedFactor`, `DragStep`), `Player/PlayerCarry.cs` (uses them), `Core/Shop.cs` (`ShopKind.HandSled`, 20 credits, one per run), `Core/GameManager.cs` (hooks in landing, launch and run reset), `Editor/SledCommands.cs`.
- Behaviour: Hold E on the handle to pull; a 1.2 m soft rope (spring joint to a kinematic grip) so it trails and swings on turns. Deck 1.6 x 0.8 m with rails: bodies dropped on it ride. Walking speed x0.8 empty, x0.65 loaded (over 5 kg of cargo; counted by an overlap box every 0.25 s). Round capsule runners (a box edge caught terrain seams). Loaded runner friction 0.25: it holds on 20 degrees and slides back on 32; empty it stays put.
- Launch: in the hold or on the buggy pad it rides along and waits beside the ramp next landing; outside it is lost and must be bought again. Offline only for now (co-op sync is T12).
- Tests: `SledCommands.Run all` + `Report` (Buy, Pull, Load, Speed, Slope, Launch: 6/6). `SledCommands.Shot` + `gameshot` shows a loaded sled.
- Known: a real Scuttler carcass (about 1 m wide) is wider than the 0.8 m deck, so it hangs over the rails (tests use 0.55 m boxes). Widen the deck if that feels bad. The Pull test allows 2.0 m sideways drift (the sled finds its line behind you).

### N3 Cutting in orbit (M1.4): in the game
- Rule: at launch the first 12 bodies inside the hold (in the order they were put down) stay; everything else, and every body outside, goes with the day-end sweep. Bodies ride the launch and landing cinematics (frozen, interpolation off, parented to the ship and released at the end: `ShipCinematic.GatherRiders/ReleaseRiders`). The cut table and Sell stock already work in orbit.
- Files: `World/Carcass.cs` (`MaxAboard` 12, `InHold`, `Aboard()`, `OnPutDown` warns "Mr. Wick: Hold's full. This one won't make the trip.", `DestroyAll(keepAboard)`, `Enforce` skips bodies in the hold), `Core/GameManager.cs` (day-end sweep calls `DestroyAll(true)`; run reset still clears all), `Core/ShipCinematic.cs`, `Editor/OrganCommands.cs` (`Run orbit|cinematic|cap`, all three in `Run all`).
- Tests: `OrganCommands.Run all` 10/10 (Orbit: 3 kept, outside one swept, table and sale work in orbit; Cinematic: bodies rode 33 m up and returned within 1 cm with physics on; Cap: 13 dropped, 12 kept, the 13th warned and gone).
- Pay day sells kept bodies and organs when the credits don't cover the quota (done 2026-12-25); co-op clients don't get the hold rule (T12).

### S1 Co-op: bodies, carrying, the cut table, ship stock (M1.5): in the game
- Files: `Net/NetCarryable.cs` (new: the ownership pattern), `World/Carryable.cs` (network-aware `IsCarried`, `HasAuthority`, host hooks, `SetPhysicsAuthority`, `CapturePose/ApplyPose`, lift together), `Player/PlayerCarry.cs` (pickup is a request; lift together; `EndReason` for tests), `World/Carcass.cs` (host hooks: bolts back, hold rule, cut lock; limb pose sync), `World/CutTable.cs` + `UI/CutView.cs` (host-run cut), `UI/CutReveal.cs` (new: onlookers see the organs come out), `Core/ShipStock.cs` (`Mirror`), `Core/Organs.cs` (`Encode/Decode`), `World/DepositChute.cs`, `Vehicles/Sled.cs` + `Net/NetProp.cs` (new: the networked sled), `World/CrossbowBolt.cs` + `Net/NetCreature.cs` (bolts stuck, bolt flight seen by others), `Net/NetGame.cs` (stock, sell, cut, hold, bolt RPCs), `Core/ShipCinematic.cs` (kept bodies in co-op), `Net/CoopProbe.cs` (new: test probe, only with `-coop-probe`), `Editor/CoopCommands.cs` (new), `Editor/PrototypeBuilder.cs` (`EnsureNetPrefabsInScene`, NetProp prefab).
- Carrying: E on a body asks the host. The host records the carrier (`Lead`), hands the network object to that client (their machine runs the physics, so the body is smooth in their hands) and answers. Dropping or throwing sends pose, limb pose and velocity back; the host takes the object back and carries on. A carrier who disconnects lets go.
- Lift together: a body over 150 kg can't be lifted alone (drag). A second crewmate holding E on it while someone drags it takes the other end ("Hold E: Lift together"). The body hangs between them, waist high; both walk at the slower one's pace x (1 - mass x 0.5 / 400, min 0.45); x0.4 when more than 2.8 m apart; over 4.5 m apart it slips ("It slipped: stay close to each other."; 1 s grace when the second lifter joins). No jumping. Either one letting go drops it for both.
- Cut table: the crewmate asks; the host checks and locks the body to them (`CutBy`), returns their bolts and sends the organs it rolled from the body's seed. The crewmate cuts locally and sends the result (nicked organs as a bit mask, bile burst). The host applies it, adds the organs to the stock and sends the reveal to everyone else aboard or within 15 m (`CutReveal`). A cutter who leaves or stalls frees the body (180 s; 20 s after the cut).
- Host-owned and replicated: ship stock (whole list sent on change), selling (the crewmate's sale runs on the host), the sled (a network object; its riders go to whoever pulls it and come back on release), bolts stuck in bodies (`NetCreature.Bolts`, returned to the client who picks up or cuts), the hold rule (the 13th body's warning goes to whoever put it down), bodies kept aboard across launch (hidden during the cinematic instead of parented, as network objects can't be parented to the ship).
- **How to network a new physics object** (S2, the Stalker's gun, the lure follow this):
  1. Give its prefab a `NetworkObject`, a `NetworkTransform` (it is switched to owner authority by `NetCarryable`) and `NetCarryable`. Register the prefab (`NetSession` lists the network prefabs; build them in `PrototypeBuilder.EnsureNetPrefabs`, then `exec ...PrototypeBuilder.EnsureNetPrefabsInScene`).
  2. Make its script a `Carryable` (or reuse one). Every machine builds the same object; build the visual and colliders in a method the network copy can call too (see `Sled.BuildOn` + `NetProp`).
  3. The host spawns it (`NetworkObject.Spawn()`); offline it is a plain object and none of the network code runs (`Carryable.Networked` is false, `HasAuthority` is true).
  4. Only the machine with `HasAuthority` moves its rigid bodies. Others are kinematic (`SetPhysicsAuthority(false)`); never write velocity on a copy.
  5. Rules that decide things (may this client take it, what happens when it is put down) go in the host hooks: `ServerMayCarry`, `ServerOnPickedUp`, `ServerOnReleased`. Never decide them in `OnPickedUp/OnPutDown`, which run on the carrier's machine.
  6. Pick up with `PlayerCarry.Begin(item)` (it asks the host); let go with `PlayerCarry.Drop/Throw` (it sends the release). Don't call `ChangeOwnership` yourself: use `NetCarryable.ServerGive/ServerTakeBack`.
  7. Things that ride on it (cargo) override `ServerRiders()` and, on the cargo, `ServerRidesWith(owner)`: they follow the owner and come home with it.
  8. Parts that hang off the root with their own rigid bodies (limbs, a strap) are not in the network transform: override `CapturePose/ApplyPose` (see `Carcass`); the host sends it before a hand-over and when the object comes to rest.
  9. Two carriers: override `LiftTogether`. The lead's machine moves it; the helper only walks.
  10. Everything else the host decides goes through `NetGame` RPCs (`[Rpc(SendTo.Server)]` to ask, `SendTo.NotServer`/`SpecifiedInParams` to answer). Outside a NetworkBehaviour use `NetGame.Instance.RpcTarget.Single(id, RpcTargetUse.Temp)`.
  11. Test it with the probe: add a command to `Net/CoopProbe.cs` (runs on the crewmate's machine) and a test to `Editor/CoopCommands.cs` (runs on the host and checks both sides).
- Tests (offline): `CoopCommands.Offline all` 6/6 (lift together with a stand-in partner: factor 0.525 for 380 kg, 0.315 with a slower partner, 0.126 stretched, slips at 6 m; organ wire format round trip; a carcass rides the sled 9.7 m). Old suites all pass on fresh sessions (PASS lines): Carry 16/16, Organ 10/10, Crossbow 7/7, Sled 6/6, Vehicle 9/9 + Systems 25/25, Region1 7/7, Brain 5/5, AI 7/7, Equipment 19/19, Mechanics 34/34. Build smoke test (`-mute -autoland`): 0 exceptions, landed and launched.
- Tests (two copies, scripted): play, `PlaytestCommands.CoopHostLocal`, start `Builds/Windows/HazardPay.exe -join-local -mute -coop-probe -screen-fullscreen 0`, wait for `CoopStatus` crew=2, `PlaytestCommands.BeginAndLand`, then `CoopCommands.Online all` + `CoopCommands.Report`. Last run 18/18 PASS, 0 exceptions on either copy: Connect; Carry (the crewmate owns it while carrying, the host copy follows 8.6 m, a throw flies 2 m and the host owns it again); Lift (host leads, crewmate helps, body on the midpoint within 0.02 m, both factors 0.525, one letting go drops it for both); Cut (sloppy cut by the crewmate: host stock 2 organs, nicked mask applied, body cleared, host saw the reveal, both stocks equal); Sell (credits on the host, stock empty on both); Bolts (2 bolts back to the crewmate on pickup; the crewmate's bolt into a live Kiter: 60 to 26 hp, 1 bolt stuck on the host); Sled (sled and rider owned by the puller, 9.7 m pull, rider still on, a body on the ground stays the host's, all back to the host on release); Hold (13th body: the crewmate is warned); Launch (12 kept, the crewmate sees 12 in the hold in orbit and after landing). Everything above ran with two real copies on one PC (editor host + build client over loopback); not tested over the internet (Relay) or with 3-4 players.
- Also fixed: dragging a big body by a limb now slides the whole body (a 380 kg Rustback gripped by a leg stayed put; the solo Drag test failed 3 runs in 5).
- Gaps for S2: limb poses are synced only at hand-over, release and rest (a carried body's limbs don't swing on other machines; a rider taken back without a release keeps the host's old limb pose); the buggy, its bed cargo, the tow hook, deeds and saves are not networked; pay day still doesn't sell kept bodies; the crossbow bolt others see is a visual copy (no hit); `CutView` cuts are not seen live by onlookers, only the reveal; no voice or HUD line names who is cutting. Physics notes (solo too): a Scuttler laid on the rear half of the sled deck slides off when the pull starts (it is wider than the deck); pulling a loaded sled uphill near the ship is slow (about 1.5 m/s).

### T7 part b (M2.1) · Bloomfen, Region 2: in the game
- Data: `Regions.Get(2).Built = true` (centre 400 m east of the ship, radius 175, tier 1.8, Scuttlers + Rustbacks as placeholders, 12 day / 9 night). Its pass faces The Ribs (north, about 100 degrees) and is closed by a `RegionGate` until Region 3 is unlocked. The invisible wall now sits 40 m outside Bloomfen's ridge (x about -255..610).
- Land (`Core/Land.cs`): rolling terrain blends by `Regions.Weight(2, x, z)` into basins: threshold 0.52 instead of 0.44 and amplitude `BasinBankHeight` 1.5 m instead of 3 m, so 54% of the interior is flat floor at y = 0 with banks up to 1.5 m (`Land.WaterLevel` = 0 is the marker for the water surface, drawn later). Ridge and passes come from the region data as before; the entry pass from The Flats is flat at y = 0 (checked along its length).
- Ground colour per region: `Regions.GroundAt(x, z)` (colours ease over 40 m). Each chunk mesh carries the colour relative to The Flats in UV channel 1 (`MakeChunkMesh`), and `Toon.shader` multiplies the ground by it (`groundTint`, ground-mask branch only). Bloomfen is teal/violet.
- Tracks: `WorldBuilder.Roads.cs` adds, per built region after the first, an entry track (previous pass -> middle) and the region's own track (middle -> its pass). `RoadPaths` order: main, Flats, entry, Bloomfen.
- Flora (`Core/WorldBuilder.Bloomfen.cs`, 460 instances): 70 giant flower stalks (4.5-9 m, one upright capsule), 130 bell flowers (1.3-2.2 m, capsule), 260 reed tufts (no collider, static batched). Placeholder look.
- NavMesh: one surface per region. Region 1 is baked at build; `WorldBuilder.BuildUnlockedNavMeshes()` (called in `GameManager.LandLocal`, host only, after the gates refresh) bakes every unlocked region that has none (about 230-350 ms for Bloomfen, only its own chunks held). `WorldBuilder.RegionNavReady(id)`; the spawner skips regions without a mesh. The meshes of two regions only overlap, so `LinkRegions` adds a `NavMeshLink` across the pass (10 m before the barrier to 25 m past it) that is on only while the region is unlocked (`RefreshRegionLinks`, called from `RegionGate.RefreshAll`).
- Tests (after `BeginAndLand`): `MapCommands.Run all` now ends with `Bloomfen` (basins, ridge, passes, track, tint + wall, flora rules), `BloomfenGates` (gate to The Ribs closed, opens only after unlocking 3 and a landing) and `BloomfenNav` (no mesh before unlock, bake on unlock, route across, join with The Flats, a creature walks 50 m, the spawner fills it; it unlocks Region 2, so run it last / on a fresh session). `MapCommands.DriveBloomfen` then `DriveReport` (about 3 min: ship -> through the pass -> Bloomfen's far pass, barrier holds, and back). `MapCommands.Unlock <2..5>` now also bakes. `MapCommands.Perf` / `PerfReport` (5 s of frames). Debug: `MapCommands.Throttle "1 0"`.
- Results: Run all 27 PASS 0 FAIL (plus the StuckScan line) (build 0.6 s, 15/15 region points, StuckScan 300 snags 0, flora 70/130/260 with 0 tilted and 0 on a track), DriveBloomfen PASS (113 s, 1 back-away recovery at a lamp post), Perf PASS (editor, unfocused: about 3 ms/frame), Region1 7/7, Brain 5/5, Vehicle 9/9, AiPlaytest 7/7, Equipment 20 PASS 0 FAIL, Mechanics 35 PASS 0 FAIL.
- Notes: StuckScan only scans Region 1 (it samples around the origin), so Bloomfen's walking was checked by rule (upright flush capsules >= 1.1 m, none on a track) and by the drive, not by a scan. The drive bot cut a corner into a road lamp on the way back (it backs away and carries on); lamps sit 3.4 m off the track. Region 2 residents are placeholders until T10; no water visual; Regions 3-5 are still data only. The ground tint assumes The Flats' material colour equals `Regions.Get(1).GroundA`. Co-op: clients don't bake navmeshes; unlocking is still host-only state (`RegionsUnlocked` is not synced to crewmates).

### N4 Tow hook, and when the buggy is issued (M2.2): in the game
- Files: `Vehicles/BuggyTow.cs` (`BuggyTow` = the rope, `TowWear`, `BuggyHook` = the Interactable), `Vehicles/TowTestBody.cs` (a plain towable box for the arena tests; it must live outside `Editor/` because it is a component), `Editor/VehicleCommands.Tow.cs`. Changed: `Buggy.cs` (builds `Tow` and the hook collider at the tail, local (0, 0.5, -2.85); `Throttle`; releases the rope when destroyed), `Buggy.Systems.cs` (`Tow.Step(dt)` from `SystemsStep`; fuel burn x (1 + (cargo + towed kg) / 1000)), `World/Carryable.cs` (`Towable` flag; `WantsHeldE` is true while you look at the hook, so E hooks instead of dropping), `Carcass.cs` (`Towable`, `FastTowMetres`, `TowRolls`), `Sled.cs` (`Towable`), `Core/GameManager.cs` (`BuggyEarned`), `BuggyFleet.cs`.
- Hook: while you carry or drag a body (or the sled), look at the hook at the buggy's tail and tap E: "E: Hook up". You let go, and a `ConfigurableJoint` on the towed body (soft linear limit 2.5 m, spring 16000, damper 4500, no collision with the buggy) ties it to the hook; a LineRenderer draws the rope. Tap E on the hook empty-handed: "E: Unhook". One body at a time (the prompt says the hook is in use). Picking the body up by hand takes it off the hook. A towed sled counts its riders in the mass and in the wear.
- Snaps: buggy above 14 m/s (toast "too fast"), or the rope taut and the body under 0.3 m/s while the buggy is pulling (speed over 2 m/s or throttle over 0.3) for 2 s (toast "caught on something").
- Tow wear: every 50 m towed above 6 m/s rolls 15% (`TowWear.Roll(seed, rollIndex)`, a hash of the carcass seed, not `System.Random`, so nearby seeds don't correlate) for one random Intact non-find organ to become Nicked (half value). Slow towing changes nothing.
- Issue timing: `GameManager.AddEarnings` sets `BuggyEarned` the first time `QuotaPaid >= Quota` in cycle 1 (any sale, a toast says it comes tomorrow morning); spending can't un-set it. `BuggyFleet.OnLand` issues it (the existing Mr. Wick line and chime) at the next landing. The issue call is gone from `CheckQuota`. `ResetRun` clears both flags. Reaching the quota in cycle 2 or later issues nothing.
- Tests: `VehicleCommands.SystemsRun Tow | Snap | Hook | TowWear | IssueTiming` (all run in `all`; the systems chain deadline is now 420 s), then `SystemsReport`. Results: Tow 380 kg for 100 m at 8 m/s (rope 2.77 m at the end, 2.81 m worst), Snap (holds at 12, snaps at 15; caught body snaps at 2.00 s), Hook (real Rustback carcass hooked, drives 18 m with it, unhooks; the sled hooks too), TowWear (800 rolls, 14.4%, 95 of 200 runs nicked, same seed same wear, slow tow safe), IssueTiming (3 cases). Do not run `VehicleCommands.Run` while `SystemsRun` is going: both use the private arena.
- Not done: co-op (the buggy itself is still host/offline only, so the hook is host only; a client gets a toast); the hook is a plain box and the rope a black line (placeholder); no rope sound; the hook prompt is hidden behind a carried body if it blocks the line of sight (the interactor ray); towing over steep slopes was not tested.

### T8 part a (M2.3) · Deeds and the deed-gated store: in the game
- Files: `Core/Deeds.cs` (new), `Editor/ProgressionCommands.cs` (new). Changed: `Core/Shop.cs` (`IsOpen` asks `Deeds.For(kind)`), `Core/GameManager.cs` (deed hooks; `FirstKillMade` removed), `Core/ShipPA.cs` (`Say` queue, `Spoken`, `ClearQueue`), `Core/Benefits.cs` (rank pool), `Net/NetGame.cs` (`DeedMask`, host rejects orders for locked items), `UI/GameScreens.cs` (the "New · unlocked by ..." note), tests `CrossbowCommands`, `EquipmentCommands`, `VehicleCommands.Systems` updated to the deed rules.
- Deeds (all run-scoped; `Deeds.Earn` is idempotent, host/solo only): `FirstKill` (any kill, `RegisterKill`), `FirstNightSurvived` (a launch at 04:00, or at night with the host aboard alive), `FirstQuota` (`QuotaPaid >= Quota` at any sale, any cycle; spending never takes it back), `BuggyEarned` (the same moment in cycle 1; replaces the old toast, the buggy still arrives at the next landing), `FirstCleanCut` (a cut where every organ stays Intact; hook `ShipStock.OnCarcassCut`), `FirstLegendaryOrgan` (hook `OnOrganRevealed`, any condition), `RegionBoss1..5`, `StalkerDrivenOff`, `StalkerKilled` (the last two have lines but nothing earns them until M3.3).
- Store ladder (`Deeds.For`): Crossbow + Bolts -> FirstKill; Flares + Glow Sticks -> FirstNightSurvived; Floodlights, Survey Tablet, Jerry Can, Repair Kit -> FirstQuota; Service Pistol + Rounds -> RegionBoss1 (SMG -> 2, Sniper -> 3, Assault Rifle -> 4 when they join the store; `Deeds.WeaponDeed(region)`). Open from the start: hand sled, flashlight, medkit, walkie, plate vest, bag. The lure and the Hauler Frame keep their cycle 2 rule until T9. Locked items are not listed and `CanBuy` says "Not available yet". Cycle-2 gating of flares and floodlights is gone. Fresh run rack: Hand sled, Flashlight, Medkit, Walkie, Plate vest, Bag.
- Interim: `GameManager.OnBossKilled` earns `RegionBoss1` (the Burrow Mother is Region 1's boss) so the pistol is reachable now. M4.3 should move this to "boss carcass cut or sold" and add the licence and region unlock.
- Mr. Wick: each deed has a line (`Deeds.Line`) and a label (`Deeds.Label`). `ShipPA.Say` queues them, 5 s apart, so two deeds at once take turns. The store marks newly opened items NEW with "New · unlocked by <deed>" until the store screen has shown them (run-scoped, no longer PlayerPrefs). `Deeds.EarnedOrder` is the list for a run summary (no screen shows it yet).
- Rank (item 5): rank adds options only. A new contractor's Benefits offers draw from the first 6 benefits and each level adds one (`Benefits.PoolSize`, `Draw(..., level)`); no stat boosts exist.
- Co-op: the host earns; `NetGame.DeedMask` carries the mask and crewmates call `Deeds.Mirror` (lines play on their machine; the first sync after joining is silent). Not tested over a real two-copy session.
- Tests: `ProgressionCommands.Run all` + `Report` (Store, Deeds, Quota, Cut, PA, Mirror, Rank, Night: 8/8). `Night` launches and re-lands the ship, so it runs last. `Licence` and `Records` tests belong to M4.3. Old suites in `Deeds.SetForTest` grant the deeds they need.

### N5 Save at launch (M2.4): in the game
- Files: `Core/RunSave.cs` (the file, the data classes, versioning, checks), `Core/GameManager.Save.cs` (new: `SaveRun`, `CaptureSave`, `ContinueRun`, `ApplySave`, `StalkerStage`; `GameManager` is now `partial`), `Player/PlayerInventory.Save.cs` (new: `Export/Import`; `PlayerInventory` is now `partial`), `Editor/SaveCommands.cs`. Changed: `GameManager.cs` (save calls), `UI/MenuScreens.cs` (Continue, the replace-question, a lobby Continue for the host), `World/Carcass.cs` (`ToSaved/RestoreFrom`), `Creatures/Creature.cs` (`SilentDeaths`), `Core/Deeds.cs` (`Restore`), `Core/Benefits.cs` (`OfferWaiting`), `Core/Conditions.cs` (seeded `RollForecast`), `Vehicles/BuggyFleet.cs` (`Restore`), `Net/NetSession.cs` (`-save-slot`).
- **File:** `Application.persistentDataPath/run_save.json` in a build (`%USERPROFILE%\AppData\LocalLow\<company>\<product>\`). The editor uses `run_save_editor.json` and the tests use `run_save_test.json`, so no test or editor run touches a player's save. A test copy can choose its file with `-save-slot name.json`; `-autoland` (the build smoke test) writes `run_save_smoke.json`. Writes go to `<file>.tmp` first and are swapped in, so a crash can't leave half a file.
- **Format:** one JSON document made by Unity's `JsonUtility` from `RunSaveData` (plain `[Serializable]` classes: no dictionaries, no polymorphism). Starts with `"version":1`. A file that is empty, unreadable, not JSON, truncated, has bad numbers (cycle < 1, ...), or has a version other than `RunSave.Version` is **rejected, never half-loaded**: `RunSave.State` is `Rejected` and `RunSave.Problem` says why ("damaged", "older version", "newer version").
- **When it is written:** (1) `BeginRun` (day 1 in orbit, so a first landing can already be continued); (2) when a launch completes: the callback of the launch cinematic, after the bodies are back in the hold and the left-behind losses are applied; (3) at the start of `Land()`, as a fresh full snapshot marked `"landed":true` (it includes what you bought, sold or cut in orbit). Loading a `landed` save puts you in orbit with that day spent (`Day++`, `DaysSurvived++`, the cycle's quota check if it was the last day, tomorrow's weather rolled from the run seed so quitting can't re-roll it), and nothing from the day on the ground is kept. A failed quota (`CheckQuota`) deletes the file. Only the host or a solo player writes or loads; a crewmate's `SaveRun` does nothing.
- **Saved:** run seed, cycle, day, days survived, credits, quota and quota paid, kills, total earned, XP this run, regions unlocked, deeds (mask and earned order), benefits (owned, loyalty and night-manager flags, an offer still waiting), tomorrow's forecast, buggy (issued, earned, fuel, health, lost, the pending announcement), sled owned, armour, floodlights, boss defeated and boss wounds (health fraction, sacs), `StalkerStage`, ship stock (organs, all fields via `Organs.Encode`), bodies kept in the hold (up to 12 in put-down order: species, gilded, size, mass, value, seed, night, roadkill, zone hits, bolts, tow wear, the organs with their condition, ship-local position), loose items lying in the ship, and the host's bag (tier, quick slots with ammo and flashlight charge, every bag stack with its grid place and rotation, hands).
- **Not saved:** anything outside the ship (ends with the day), the buggy's world position (it appears at the next landing), the Field Guide and XP (persistent already, in `Progression`/`Journal`), a flashlight's live charge beyond its saved value (it recharges aboard), the Stalker itself (only its stage int), crewmates' gear in co-op (see below), the cut table's seated body, the exact resting pose of a body (it is rebuilt upright and falls flat in the hold).
- **Co-op:** the host saves and loads, with the same file. The host's gear is keyed `"host"` (`RunSave.HostKey`); the file format already has one entry per player (`players[]`). Crewmates keep their gear on their own machines and the host does not see it, so their bags are not in the save yet: they join a continued run with the knife. Saving each crewmate's gear means asking them for `Export()` at launch and giving them `Import()` on joining: that is S2's "saves" part. Lobby: the host sees Continue (when a save exists) above Start Contract, which asks once before replacing it.
- **Main menu:** Play -> Continue (only when a valid save exists; shows "Cycle 2, day 2 of 3" and nothing else), Solo (asks "Solo: replace saved run?" once; moving off the entry cancels the question). A rejected save shows a greyed-out Continue with the reason. Continue refuses to run mid-run.
- **How bodies are rebuilt:** `GameManager.RestoreBodies` spawns a stand-in creature of the saved species outside the hull, kills it with `Creature.SilentDeaths` set (no kill, XP, deed, boss credit, sound, blood or Field Guide entry), then `Carcass.RestoreFrom` overwrites its seed, size, mass, value, bolts, tow wear and organs and moves it into the hold. A species this build doesn't know is skipped with a warning.
- **How to add a field to the save:** (1) add a public field with a sensible default to `RunSaveData` (or one of its nested classes) in `Core/RunSave.cs`; (2) set it in `GameManager.CaptureSave` and read it in `ApplySaveInner` (`GameManager.Save.cs`), restoring it silently (no toasts or events); (3) add a line to `SaveCommands.RoundTrip` that makes it distinctive (the test compares the whole captured JSON before and after, so a field that is captured but not restored fails it). Adding a field with a default needs no version bump: old files load with the default. Bump `RunSave.Version` only when a field changes meaning or goes away; older files are then refused with a message (write a converter first if players should keep them). New per-player data goes in `SavedInventory`/`SavedPlayer`. A new item or weapon is found by its display name, so renaming one orphans it in old saves (it is skipped).
- **Tests** (`Editor/SaveCommands.cs`; they use the test slot and delete it when done): `Run all` after `BeginAndLand` = `Launch` (the launch writes a readable save: day, credits, 3 bodies with seeds, a gilded Kiter, a nicked organ, stock, loose item, bag, deeds), `RoundTrip` (distinctive state everywhere, save, scramble, load: the captured JSON is identical, bodies back within 0.2 m, rebuilding counted no kill or XP), `Landed` (landing marks the save; the day's gains are discarded; Continue refused mid-run; a landed save on the last day with the quota unpaid is game over and deletes the file; paid up it starts the next cycle), `Corrupt` (12 unusable files all refused with a message; half-written file shows as Rejected; unknown items, species and deed bits are skipped), `Fail` (the real flow: a missed quota deletes the save; ends the run, so it is last). Menu tests need a fresh session at the main menu: `SaveCommands.Menu continue` and `SaveCommands.Menu solo`, each followed by `SaveCommands.Report`; `SaveCommands.ShowMenu save` + `gameshot` shows the Play list with Continue (then `SaveCommands.Clean x`). Results: Run all 5/5, Menu continue 1/1, Menu solo 1/1.
- Not done: crewmates' gear in co-op saves (S2); the pay-day sale of bodies kept aboard is still missing (unchanged from N3); a save made while a crewmate is dead and being carried does not record the body; `Quit` mid-day does not save (by design: that is what the `landed` mark is for).

### S2 Co-op: the buggy, its cargo, the tow hook, deeds, regions and saves (M2.5): in the game
- Files: new `Net/NetBuggy.cs` (seats, ownership, host-owned fuel/damage/engine/tow, service RPCs, cargo ride, pass-through and shove), `Vehicles/Buggy.Net.cs` (partial `Buggy`: authority, copies, seat requests), `Net/CrewGear.cs` (crewmates' bags in the save), `Net/CargoSampler.cs` (test sampler: how far bed cargo wanders in the buggy's frame), `Net/CoopProbe.Buggy.cs`, `Editor/CoopCommands.Buggy.cs`. Changed: `Vehicles/Buggy.cs`, `Buggy.Systems.cs`, `BuggyBed.cs`, `BuggyTow.cs`, `FuelPump.cs`, `BuggyFleet.cs`, `Net/NetCarryable.cs` (ride + pose stream), `World/Carryable.cs`, `World/Carcass.cs` (`CapturePoseLite/ApplyPoseSmooth`), `World/CrewModel.cs` (`Seated` pose), `Net/NetPlayer.cs` (seated avatars, gear RPCs), `Net/NetGame.cs` (`RegionsUnlocked`, `GateMask`, `BuggyIssued`, `BuggyEarned`), `Core/GameManager.cs` + `GameManager.Save.cs`, `World/RegionGate.cs` (`OpenMask/ApplyOpenMask`), `Creatures/Brain/Brain.cs`, `Net/NetSession.cs`, `Core/WorldPalette.cs` (`netBuggy`), `Editor/PrototypeBuilder.cs` (NetBuggy prefab: NetworkObject + NetBuggy + owner-authority transform; run `EnsureNetPrefabsInScene` after changing it).
- **Driver owns the physics.** The buggy is a network object spawned by the host. Every seat (driver, passenger, 3 bed) is claimed through the host (`RequestSeat` -> `ServerSeat` -> answer); the driver's client gets ownership and runs the rigid body, every other copy is kinematic, turns its wheels from the movement and estimates velocity from it. The driver writes `Throttle` and `SteerAngle`; the host computes fuel burn, damage and the engine state from them and publishes `Fuel`, `Health`, `EngineOn`. Fuel, repairs, the pump, damage and rams a client causes are requests to the host. Getting out gives the buggy back to the host. Seated crewmates show the `CrewModel.Seated` pose in their seat (bed riders stand).
- **Bed cargo rides softly.** Host-simulated cargo jittered and fell out under a client driver (test `CargoRaw`, sampler: all 3 bodies out within 87 m). So while the buggy moves, a body in the bed is held kinematic on every machine and placed in the buggy's frame each LateUpdate (`NetCarryable.RideOn/RidePos/RideRot`, written by the host every 0.2 s); its collisions with the buggy are ignored and the driver's machine adds its weight to the springs (`PressRiders`). At rest it is a dynamic body again, where it lay. `NetBuggy.SoftCargo` switches the ride off for the raw test.
- **Pass-through and shove.** On the driver's machine the buggy ignores collisions with host-owned loose bodies (otherwise it hits their frozen copies like walls) and asks the host to shove a body it drives into (`ShoveRpc`: velocity from the buggy's point speed, shared by mass 1400 / (1400 + body)). The shove is approximate (no real contact solve).
- **Tow.** The hook and the towed body are host state (`Towed`). Whoever owns the buggy also gets the towed body (it rides with the owner, `Carryable.ServerRidesWith`), so the rope is simulated on one machine; snaps found by the driver are reported (`RequestSnap`), wear is rolled only on the host. Hook / unhook from a client are requests with toasts.
- **Limb poses** are streamed 8 times a second from whoever owns a body (carrier, buggy owner) through the host to everyone; copies ease towards them (`ApplyPoseSmooth`, k = 1 - exp(-14 dt)).
- **Replicated host state:** deeds (`DeedMask`, unchanged from T8), store state (follows the deeds), `BuggyIssued/BuggyEarned`, `RegionsUnlocked`, and the host's actual open gates (`GateMask`: crewmates copy them, so they see the pass open where the host does).
- **Crewmates' bags in the save (`CrewGear`).** Each copy has a stable key (`-crew-key <name>`, else a random id kept in PlayerPrefs `HP.CrewKey`). A crewmate pushes its `PlayerInventory.Export()` to the host every 2 s when it changed; the host keeps the latest per key, writes them into `players[]` of the save (next to `"host"`) and re-saves in orbit when one changes. After Continue the host hands each crewmate its bag back, at once or when they say hello on joining. Only the host saves.
- Tests (two copies, scripted): play, `PlaytestCommands.CoopHostLocal`, start `Builds/Windows/HazardPay.exe -join-local -mute -coop-probe -screen-fullscreen 0 -crew-key probe-crew`, wait for crew=2, `BeginAndLand`, `CoopCommands.Online all` + `Report`. New tests: Buggy, Seats, Drive200, CargoRaw (information only), Service, Ram, Roadside, Tow, Limbs, Shared, Regions, Continue. Offline additions: `GateMask`, `Gear`. Results (two real copies: editor host + build client on loopback, fresh sessions): `Online all` 47 PASS 0 FAIL in two runs in a row, 0 exceptions on either copy; one earlier run had Drive200 fail once (the bodies left the bed and the drive took 29 s instead of 20 s, probably a creature spawned onto the track by the refill; not reproduced; the test now logs why a ride ended (`NetBuggy.RideEnds/LastRideEnd`) and the buggy's worst tilt (`CargoSampler`)). The Cut test now counts `OnOrganRevealed` (a worthless sloppy-cut organ is never stocked). Numbers: Drive200 = the crewmate drives 207 m along the Flats track with the host in the passenger seat and 3 bodies in the bed: the bodies wandered 0.000 m in the bed with 0.000 m jitter on both machines, 3/3 riding and still in the bed after getting out (dynamic again), host burned 0.0246 of a tank, avatars within 0.00 m of their seats; Seats 4/4; Service 4/4; Ram 1/1; Tow 4/4; Limbs 2/2 (17 poses streamed, pose gap 0.000); Shared 2/2 (deeds, store, issue flag); Regions 1/1; Hold, Launch 2/2; Continue 2/2 (the crewmate's 9 bolts saved and given back, 12 bodies); Roadside (the driver passes through the host's copy of a Rustback carcass and the host knocks it 1.3-2.1 m aside with 3-4 shoves). CargoRaw for comparison: without the ride all 3 bodies leave the bed in the first metre and are 87 m behind after 87 m. Offline: `CoopCommands.Offline all` 8 PASS (5 tests). Other suites on fresh sessions: Carry 16/16, Organ 10/10, Crossbow 7/7, Sled 6/6, Vehicle 9/9, Systems 38 PASS 0 FAIL, Map 27 PASS 0 FAIL, Progression 8/8, Save 5/5, Region1 7/7, Brain 5/5, AI 7/7, Equipment 20 PASS 0 FAIL, Mechanics 34 PASS 0 FAIL. Build smoke test (`-mute -autoland`): landed and launched, 0 exceptions, no "icu data".
- Gaps for S3: the jerry can is local only (a client's can does not fuel the host's buggy); a body on a sled in the bed does not ride; the winch can't be started by a passenger while a client drives; a remote passenger in a host-driven buggy follows the network transform's interpolation (no ride); the host-side shove is approximate; a crewmate who clears their bag overwrites their cached gear; the `NetCreature.ServerSpawn` "NetworkVariable is written to" warnings (older code); not tested over Relay or with 3-4 players.

### T5 part b (M3.1) · Needs, memory, food chain, scavengers and carcass thieves: in the game
- Files: `Creatures/Brain/Needs.cs`, `Memory.cs`, `SoftmaxChooser.cs`, `FoodChain.cs`, `Scavenger.cs`; `Creatures/Creature.Ecology.cs` (what the modules need from a creature: `EcoMove/EcoStand/EcoTell`, `EcoBitten`, `IsPredating`, `KilledByCreature`); `Editor/BrainCommands.Ecology.cs` (tests). Changed: `BrainModule.cs` (new actions `Hunt`, `Steal`; new hooks `OnScent`, `Drive`, `Interrupt`), `Brain.cs` (`Driver`, `Take/Release`, `Needs/Memory`, `WakeChoice`; a fight interrupts the driver), `Creature.Brain.cs` (every Brain creature gets `SoftmaxChooser`, `Needs`, `Memory`, then its profile modules; `BrainTick` runs the driver first), `BrainProfile.cs` (`Prey`, `CarryKg`; Scuttler = scavenger + eats Kiters), `Creature.cs` (`PickWander` avoids hurt spots; no kill credit when a creature killed it; the old Scuttler carcass drift is only for creatures without a Brain), `World/Carcass.cs` (`ScavengedSlots`, `Scavenge`, `Consumed`, `Thieves`, `Tuggers`, `TugProgress`, `TearFromHands`, chute value less what was eaten), `Carryable.CarrySlow` + `PlayerCarry.SpeedFactor`, `KiterBehaviour` (lifts off for a hunting predator).
- Choice: softmax over the positive scores, temperature 0.25 while idle, 0.1 once it has noticed something. Needs (0..1): hunger +1 per 300 s (grazers feed while grazing), fear 1 on a hit and fades over 25 s, rest, territory; they scale Graze/Wander/Rest only while Unaware. Memory: hurt spots (12 m, the rest of the day), grudge +0.35 per hit up to 1 (meter fills x1 to x2), last known position fades over 30 s.
- Food chain: `Prey` in the profile; hunt score = (0.25 + hunger) x 1.3 at night, x0.08 by day; stalk at 0.55 speed, charge at 1.35 when within 14 m or noticed, 0.6 s tell (Watch pose), a bite every 1.1 s for 0.9 x attack damage; prey nearby run (raised awareness, herd alarm). A predator's kill leaves an ordinary carcass, no XP/deeds/kill count.
- Scavenger (`CarryKg` 70 for a Scuttler, up to 3 add up): unattended body = eat one organ slot per 20 s (`Scavenger.EatSeconds`) or, when not hungry and the body is no more than 3.3x its strength, drag it toward its home at 0.4 x speed; attended or carried body = only when bold (night, hunger >= 0.6, or 2+ packmates): approach, 1.3 s tell, tug (carrier slowed to 0.78 per tugger, min 0.35, the body is torn out of their hands after 6 s alone), then drag; a hit makes it let go (12 s cooldown); body on the sled or in the buggy bed with nobody within 8 m (buggy parked, no driver): 0.9 s tell, throws it out, drags it off; the smell of a cut carcass (`Noise.Scent`) brings it to the spot and, finding a contractor there who has noticed it, it turns hostile (the fight code still demands its tell).
- Tests: `BrainCommands.Run all` + `Report` now runs Wind Crouch Tells Herd Random Needs Memory FoodChain Scavenge Scent Thief Tug Raid (14 PASS). Hooks: `Scavenger.EatSeconds/ForceBold/Disabled/PlanOverride`, `FoodChain.BiteScale`, `Needs.Frozen`. Debug: `BrainCommands.Show Scuttler` lists needs, memory, scavenger and food chain lines.
- Not done / co-op: host or solo only (replicas have no Brain). A body carried by a remote crewmate is left alone; the "torn from your hands" and the slow only apply to the local player. Bodies on a sled pulled by a client or in a bed ridden by a client are not raided (authority check). Eaten bodies are not in saves (organs already reduced are). Kiters flee a predator by awareness only (they can still lift off); in Region 1 no predator exists yet (Chameleon is M3.2).

### T10 part 2 (M3.2) · The Chameleon: in the game
- Files: `Creatures/ChameleonBody.cs` (camouflage, eyes, breathing, tail curl), `Creatures/Brain/ChameleonBehaviour.cs`, `Creatures/Creature.Chameleon.cs`. Changed: `CreatureRole.Camouflage` (end of enum), `Content.Chameleon/ChameleonHide/GildedChameleonHide` (appended), `CreatureModels.Chameleon`, `Organs` (Chameleon liver, Coiled tongue, Colour sac, Turret eye, Mirror node, Prism heart), `Regions` (Region 1 = Kiter + Chameleon), `WorldBuilder.Sites` (2 by day, 3 at night, on top of the herds), `Carcass.ClassMass` (120 kg class), `BrainProfile` (`AlertResponse.Ambush`, `HuntNoticeRange` 6, `HuntChargeRange` 7), `FoodChain.Candidate`, `Awareness.ServeTell`, `GroundMask.Road/RoadColour`, `ItemText` field notes.
- Rules: 90 hp, 20 damage, main sense vibration. Lies still 30-60 s, then moves 6-11 m from the nearest Kiter. Takes prey within 4 m (0.4 s coil, lunge, 65 damage). Pounces on a contractor within 4 m who is not looking (view more than 50 deg off it) after its eyes have followed them for the full tell (1.1 s, the fairness rule), then fights with the normal lunge. Stared at within 10 m for 2 s, or lit by a flare within 8 m for 2 s, it moves 15-22 m away. At night, when hungry, it leaves cover to hunt (FoodChain, 45 s apart).
- Camouflage: ground colour = region palette plus road paint; still blend 1 (colour distance 0.03), moving 0.65 with flicker, flare 0.1 with flashing; no shadow when blended. The ink outline still edges it (the "look closely" tell). Computed locally on each machine, so replicas blend too.
- Tests: `Region1Commands.Run all` (Herd, Lift, Bladder, Chameleon: all pass), `Shot chameleon` + `gameshot` + `Release`. Test hook `ChameleonBehaviour.StayPut`.
- Choices made (user away): "from the side or behind" read as the victim's blind side; the fairness minimum is kept on top of the 0.4 s lunge tell. Co-op: ambush and hunting are host only; replicas show the tail curl only during a contractor attack, and a crewmate's stare is judged by body facing (no camera pitch).

### T6 (M3.3) · The Stalker, co-op included: in the game
- Files: new `Creatures/Stalker/` = `StalkerMind.cs` (tuning, senses, being seen, target choice), `StalkerMind.Hide.cs` (blind-side ring, glimpse, break, lie low), `StalkerMind.Acts.cs` (strike, pin, kill, aim, carcass, prey), `StalkerDirector.cs` (when it is out, the run's stage/kills/gun, unattended carcasses), `StalkerSight.cs` (all view and light checks), `StalkerGun.cs` (shots, tracer), `StalkerVictim.cs` (the pinned player's side: hold E for a flare), `StalkerPrints.cs` (day footprints), `StalkerBody.cs` (placeholder body); `Creatures/Creature.Stalker.cs`; tests `Editor/StalkerCommands.cs`, `Editor/CoopCommands.Stalker.cs`, `Net/CoopProbe.Stalker.cs`. Changed: `Creature`, `CreatureRig` (`Leg.Hold`), `ICreatureTarget` (`ViewForward`, `Task`, `StalkerPin`, `SpendFlare`), `NetPlayer` (view and task at 10 Hz), `NetCreature`, `NetGame`, `RunSave` + `GameManager.Save` (stalker kills, gun, rounds, shots), `Content.Stalker`, `Organs`, `Carcass.ClassMass`, `HudView` (pin line), `PostFx.Narrow`.
- How it is built: a `Creature` with role `Stalker` whose brain module `StalkerMind` takes the driver's seat for good. Host only. What it shows (phase, stage, stance, eyes, gun) is one packed int, `Creature.StalkerNet`, replicated by `NetCreature`; the body reads only that, so every machine draws the same.
- "Seen" everywhere means within 25 degrees of the middle of a living contractor's view, in the open, within 45 m. The Break times below are the time to leave that cone, not the whole screen (half-width about 50 degrees; `InViewTicks` counts that).
- Break: it commits to one side (doubling back crosses the middle of the view), runs at 24 to 40 m/s (faster from farther off), never stops while still seen, and then moves on to a spot nobody could see by turning round, by a way that doesn't cross their view.
- Tests: `StalkerCommands.Run all` + `Report` (about 8 min, after `BeginAndLand`): Day Hidden Break Glimpse Strike Kill Gun Tank FlareEscape OneKill WarningShot Carcass Prey Heart Save, 15 PASS on the final code. Hidden 1.3% of samples seen (limit 3%). Break 0.38 s at worst; an earlier version failed it now and then, so the final one was repeated 10 times: 93 breaks, 0.48 s at worst (limit 0.6 s). Glimpses 45-70 s apart at 52-53 degrees for 0.5-0.7 s. Gun 25/150 hits early, 98/150 practised, first shot of a night 0/20. `Pose lurk|glimpse|aim|pin` for `gameshot`, `Summon`, `Show`.
- Two copies (editor host + build client on loopback): `CoopCommands.Online Stalker` = StalkerSight, StalkerPin, StalkerKill, StalkerShot, 7 checks, all PASS in two fresh sessions; 0 exceptions on the client. (`Online` takes one name or `all`, not a comma list: a list starts 0 tests and still says done.)
- Regression: Equipment, Mechanics, Brain, Region1, Save, Progression, Coop Offline, AiPlaytest: no failures. `Online all`: everything passes except S2's `Roadside`, which is flaky: 2 of 4 runs failed (body knocked 1.0 m, needs over 1; buggy moved 11.1 m, needs over 12). Not investigated further; a Rustback's mass and the buggy's driving code were not changed here. For S3.
- Choices made (user away): stage 0 strikes only someone busy (carrying, loading, refuelling); stage 1 anyone alone who isn't looking its way; stage 2 also one of a pair whose partner faces away. The night's first strike needs an earlier glimpse or 90 s. 30 raw damage breaks a pin; the victim's own lamp doesn't. The first animal it kills in a night counts as a stage, only after 45 s without a chance at a player. At most 2 carcasses a night, until 22:00. Stage 3 lasts as long as it holds a gun, which it keeps across nights and saves; empty, it drops it. Killed = gone for the run. Each night it starts at full health. People in the buggy are not pinned. Footprints last 180 s.
- Not done / gaps for S3: the body is a code-built placeholder and there is no new sound; the buggy has no headlight `Light`, so a front cone while the engine runs stands in for it; not tested over Relay or with 3-4 players; balance (how often it strikes, stage speed) needs a human playtest.

### T9 + T9 changes (M4.1) · Vat, recipes, the lure, the summon: in the game
- Files: new `World/Vat.cs` (placeholder copper vat in the hold, hold E), `UI/VatScreen.cs` (+ `.vt-*` in `Theme.uss`), `Core/Recipes.cs`, `World/LureSac.cs`, `Editor/VatCommands.cs`. Changed: `ShipStock` (ruined organs are kept, products live in the stock), `NetProp` (`Kind.Lure`, `PropData/PropValue`), `NetGame` (`VatMixRpc`, `VatBubbleRpc`, `VatFuelRpc`, `RecipeMask`), `RunSave`/`GameManager.Save` (`recipeMask`, lures aboard), `ShipCinematic` (lures ride), `Creature`/`CreatureSpawner`/`NetCreature` (`SizeScale`, `SpawnBoss(pos, data, scale)`), `Senses` (x3 smell with a lure), `Features.LurePad = false` (old pad, bought Brood Lure and its HUD hint are off, code kept), F9 now drops a Flats lure.
- Recipes: 3 ruined (Burst/Nicked) = fuel can. Common + Uncommon = tallow brick x1.6, Uncommon + Rare = refined oil x2.2, Rare + Epic = prime extract x3 (of what the inputs would sell for; x0.75 if any is Nicked). 3 organs of one built region with an Uncommon = that region's lure; with a Legendary among them (or as a 4th) = prime lure. Anything else = sludge (5). A Burst organ outside the fuel recipe = sludge. Burst organs stay when stock is sold (at most 40).
- Lure: 35 kg, two hands. Fills in its region 18:00-24:00: 90 s walking, a quarter rate standing, -2%/s on the ground; "Not yet." otherwise. One hunter every 30 s (max 3) while carried outside. Full: the boss comes up 40-60 m away out of view and hunts the carrier; the lure is used up. Prime boss is x1.3-1.4 (bigger carcass and organs; health unchanged).
- **M4.2 hook:** `LureSac.BossFor(region)` returns the Burrow Mother for every region; put the Bull Kiter there for region 1. No summon while a boss is up or once `GameManager.BossDefeated`.
- M4.3: recipes are run-scoped for now; the Recipe Book reads `Recipes.Mask` / `Recipes.OnDiscovered` to persist them.
- Tests: `VatCommands.Run all` + `Report` (Mix, Discover, Fuel, Panel, LureWindow, LureFill, Drop, Summon, Smell; all pass, about 2 min); `Shot vat|panel|lure` then `Release`.
- Co-op (M4.4): host-authoritative paths are written (vat requests, lure as a network prop, fuel can made on the asker's machine) but not tried with two copies.
- `ShipCommands.WalkTest` passes (0 stalls): the legs 12 and 20 waypoints now stop in front of the launch lever and the cutting table; both stalls were there without the vat. The vat stands at ship-local (3.6, -3.6).

### T10 part 3 (M4.2) · The Bull Kiter: in the game
- Files: new `Creatures/Creature.BullKiter.cs` (chase, updraft, neck slam, death), `Creatures/BullKiterBody.cs` (bladder swell, neck, warning ring; reads only the creature's state, so replicas draw it too). Changed: `CreatureModels` (6 m placeholder body), `Content.BullKiter` (appended to `Creatures`: role Boss, 900 hp, 30 damage), `Creature` (`AttackType.Updraft/NeckSweep`), `Creature.Temperament` (it rises instead of digging in at 02:15), `LureSac.BossFor(1)`, `Organs` (Bull Kiter names), `Carcass`, `GameManager.OnBossKilled(name)`, `ItemText`, `StarMap`, `Editor/Region1Commands.cs`, `Editor/BrainCommands.cs` (the bot records its hits).
- Rules: the region 1 lure calls it (other regions still get the Burrow Mother). Updraft: bladders inflate 1.2 s with a ground ring, then everyone within 8 m is thrown (18 damage), 10 s cooldown (7 s under half health). Neck slam within 4.6 m (0.9 s draw-back, 24 damage, sideways). Charge from 9-22 m (1 s pawing, 9 s cooldown). Body hits x0.5; the two bladders take weak-point damage and never pop. No brood, no burrowing. Wounds persist as for any boss.
- Carcass: 900 kg (two carriers, drag or tow), Legendary "Bull Kiter heart" always present and never burst by shots or bumper (a cut can still nick it). Sells whole like any boss carcass.
- **M4.3 hook:** `World.Carcass.BossBroughtAboard` (static event, host/solo) fires once when a region boss carcass is inside the hold, however it got there. Grant the licence and `Deed.RegionBoss1` there, and take the deed out of `GameManager.OnBossKilled` (it still earns it, and sets `BossDefeated`, on the kill). A save that restores a body in the hold raises the event again, so make the handler idempotent. The handler should check `SpeciesId`: the Burrow Mother raises it too.
- Tests: `Region1Commands.Run all` now ends with `Boss` (lure, updraft, dodge, neck, charge, carcass, aboard); `Shot boss|updraft` + `gameshot` + `Release`. The spec's "carcass gives the licence" is tested as the hook firing.
- For later: co-op not tried with two copies (M4.4); wounds (`BossHealthFraction`) and `BossDefeated` are shared with the Burrow Mother, which a Region 2 lure still calls (killing her also earns `RegionBoss1` and stops the Bull Kiter): M4.3 should sort that out. Bladder glow is a placeholder.

### T8 part b + N8 (M4.3) · Survey Licence, Field Guide, Record Wall, learned cuts: in the game
- Files: new `Core/GameManager.Bosses.cs` (per-region wounds, licence), `Core/HuntRecords.cs` (records file), `World/RecordWall.cs`. Changed: `UI/CutView.cs`, `Core/Organs.cs` (`CutPattern`, `IsCleanCut`), `Core/Deeds.cs`, `Core/Recipes.cs`, `Core/RunSave.cs` + `GameManager.Save.cs`, `Core/WorldBuilder.Ship.cs` (wall board, starboard of the doorway), `UI/MapView.cs` + `UI/ItemText.cs` (Files tab), `Creatures/Creature*.cs`, `World/LureSac.cs`, `SummoningPad.cs`, `StarMap.cs`, `Net/NetCreature.cs`, `Net/NetSession.cs`, and the test classes.
- **Licence:** a boss carcass inside the hold (`Carcass.BossBroughtAboard`) earns `RegionBossN` and unlocks region N+1; its gate opens at the next landing. Bull Kiter = region 1, Burrow Mother = region 2 (`GameManager.BossRegion`). A kill alone grants nothing, so a boss whose body is lost can be called again. Wounds are per region (`BossHealth/BossSacs/SetBossWounds`), lures are refused per region (`IsBossDefeated`).
- **Planet travel:** the spec gives it to Region 5's boss. Regions 3-5 aren't built, so it is the last built region's licence (`FinalBossRegion`: the Burrow Mother today), no longer the Bull Kiter kill.
- **Records:** `hunt_records.json` in persistentDataPath (editor `hunt_records_editor.json`, tests `hunt_records_test.json`): kills, biggest size + name, clean cuts, organs by rarity, recipes. Recipes are now known across runs (`Recipes.Reset` reads them back). Record Wall: top 6 species by size. Field Guide: the Files tab, one page per species (kills, biggest, main sense, organs, cut line) plus a Recipes page. Rank already added options only.
- **Cuts (N8):** each species has its own pattern (`Organs.PatternFor`; Bull Kiter is two cuts, button released between them). Under 3 clean cuts: only start/end marks, no line, no visible bile sac; your own trail shows, and the blade goes red while straying beyond 3 cm (added so an unseen line can be learned). Clean = nothing nicked and at least one organ whole; `FirstCleanCut` uses the same rule (shot-burst organs no longer spoil it).
- **Saves:** still version 1. New `bossHealthByRegion/bossSacsByRegion`; old files load (old wounds go to region 1, or region 2 if sacs were burst; a held RegionBoss licence opens the next region).
- **Co-op (M4.4):** the host keeps its own records; a crewmate records its own cuts, but not yet its kills (`HitInfo.By` already carries its name to the host's Record Wall). Not tried with two copies.
- **Tests:** `ProgressionCommands` adds `Licence`, `Records`; `OrganCommands` adds `Blind`, `Learned`, `Patterns`; `SaveCommands` adds `OldFile`. Updated for per-region bosses: `Region1Commands`, `VatCommands`, `AiPlaytestCommands`.

### S3 (M4.4) · Co-op sweep: in the game
- **Files:** new `Net/CoopProbe.Sweep.cs`, `Editor/CoopCommands.Sweep.cs`. Changed: `Net/CoopProbe`, `Net/NetGame`, `NetProp` (`Kind.JerryCan`), `NetCreature`, `NetCarryable`, `NetBuggy`, `CrewGear`; `Player/PlayerCarry`, `PlayerMovement`; `World/Carryable`, `Carcass`, `CutTable`, `RecordWall`, `Vat`; `Vehicles/Sled`, `Buggy`, `Buggy.Net`, `BuggyBed`, `BuggyService`, `JerryCan`; `Core/Land`, `Recipes`, `Shop`, `ShipStock`, `HuntRecords`, `RunSave`, `GameManager.Bosses`; `Creatures/Creature*`, `Brain/Scavenger`, `Brain/ChameleonBehaviour`; `UI/HudView` (`LastCaption`, for tests), `UI/CutView` (the scripted test knife only); test fixes in `Editor/CoopCommands`, `OrganCommands`, `CrossbowCommands`.
- **Slow gaits (single player too):** dragging, a lift for two and crouching asked for less than 3 m/s, and below that friction beat acceleration, so the player crawled (0.08 m/s at 300 fps; the faster the PC, the slower). Friction's floor is now never above the speed asked for. Normal walking and sprinting are unchanged.
- **Dragging:** a body that lags (2.4 m) slows you and is lifted over a lip (never above hand height), and it swings its long side into the pull. The chute only takes a body too heavy to lift when its middle is in the hatch volume: a trophy dragged past used to be sold whole.
- **Vat, cans, lure:** the host mixes and makes the can as a network prop; a refused crewmate is told why. Recipes the crew finds go into every player's own Recipe Book.
- **Records:** each player's file is their own (kills the crew makes, their own cuts); the wall shows the host's. The cutter's own knowledge decides whether the line shows.
- **Thieves** tug at bodies in a crewmate's hands. **Chameleon:** a crewmate's stare counts, and the curled tail shows on their copy.
- **A trophy stuck in the hatch (was 1 crewmate drag in about 6):** three causes, all in the game. A leg pressed through the thin ramp plate pinned the body; the drag hauled a lagging torso upward without a limit, so it tilted under the frame; and the 3.6 x 2.2 m torso wedged corner to corner in the 4 m opening. Now a body that is pulled and doesn't move (0.35 s) backs off, its legs touch nothing and its torso box is 28% smaller for 1.5 s, it turns into the pull and is pulled on (`Carryable.Unhook`, `Carcass.Slip`, `PlayerCarry.FixedUpdate`). You walk slowly meanwhile and it isn't dropped until 6 m (4.5 m otherwise).
- **A body thrown off the sled when a crewmate took the rope (was 5 of 14):** each machine makes the leg joints from the pose its own copy died in, so a leg posed by the host could lie outside the crewmate's limits; waking up snapped it back and threw the body. The probe trace showed it: bends of 56-57 degrees stayed still, 83-180 were thrown. Such joints are remade as the leg lies (`Carcass.RefitJoints`), and for 0.5 s after any hand-over overlaps ease apart instead of kicking (`Carryable.Settle`). This holds for every hand-over of a body, not only on sleds.
- **Buggy:** wheels never treat a body as ground (crewmates climbed over and slowed on the host's copies), and the host's network-moved copy of the buggy lets a shoved body slip through for 1 s instead of pinning it. A sled in the bed rides, a crewmate's cans pour through the host (once, within 8 m), and a leaver's gear is kept for the save.
- **Sled Pull (was flaky), causes in the game:** the ground's collider chunks had buried 3 m skirts that made walls every 96 m, and the rope pulled at the handle, tipping the runners into them. Colliders have no skirt now and the rope pulls at runner height.
- **Roadside (was flaky), causes in the game:** the two buggy points above. Fixing only the wheels made the body's part worse (2 of 12), which exposed the second.
- **OrganCommands CutSloppy (was flaky), cause in the test:** the scripted knife aims a fixed distance ahead of the cut; held 5 cm to the side it can come to rest inside a bend. The script's aim now runs on while the cut stands still. A player's mouse is not affected, limits unchanged.
- **Order of tests:** `MapCommands.Drive` needs a landing without `MapCommands.Run all` before it (that leaves Region 2 open, so the "closed" gate is open). `SaveCommands.Run` needs a fresh landing; `SaveCommands.Menu all` and `Menu solo` each need a fresh play session at the main menu.
- **How to run the co-op round:** play + BeginAndLand in the editor, start the build with `-coop-probe`, then `CoopCommands.Online all` + `Report` (about 7 min).
- **Tests, two copies on one PC (`CoopCommands.Online all`, build of 2026-12-24):** 76 PASS / 0 FAIL, 0 exceptions in the crewmate's log. The two rounds before it on the same day had failures, all explained and fixed since: 73/3 (Sled twice, Boss once) and 75/1 (Stare). Sweep tests: Vat, Fuel, Lure, Boss, Wall, Knowledge, Thieves, Stare, NextDay.
- **The full run, step by step (all by script; nothing was played by hand):** land, kill (crossbow and ram; the boss dies to scripted damage), carry, lift together, sled, cut, sell, vat, lure, summon the Bull Kiter and drag its body aboard, licence, buggy issued the next morning, Region 2's gate open at that landing, drive together 200 m, tow, launch and land with bodies in the hold, save, Continue: verified by script. They run as separate tests in one session, not as one continuous contract. Not verified: any of it over Relay, with 3-4 players, or by two people.
- **Repeats:** Roadside 6/10 before, 21/21 after both fixes, plus every full round since. Sled Pull failed the first run of a session now and then; after the fixes 10/10, 12/12 (3 of them first thing in a fresh session) and 5/5 on the final code (speed jitter 0.3-0.8 m/s, limit 6). Crewmate takes the sled rope 9/14 before, 30/30 after. Trophy through the hatch: online Boss 10/10, `BossRamp` 8/8, `Hooked` (a body hooked on purpose) 90/90; 4 of these jammed and freed themselves. CutSloppy stalled 3 of 9, then 12/12.
- **Two more flaky tests, cause in the test:** `Stare` (3/10, then 10/10) put its second Chameleon under the crewmate's own 8 m stare, so it never got to hunt. Crossbow `Quiet` (5/8 on one landing) didn't set the wind: blowing from the player it carries the scent to a Scuttler 15 m away, shot or no shot (forced: 0/4 with that wind, 4/4 against it). The test now fixes the wind; limits unchanged.
- **Solo suites, all rerun on the final code (pass/fail):** Coop Offline 20/0, Carry 16/0, Sled 6/0, Organ 13/0, Vat 11/0, Crossbow 7/0 (first run 6/1: `Quiet`, above), Vehicle Run 9/0 and SystemsRun 38/0, Map Run 27/0 and Drive pass, Brain 14/0, Stalker 15/0, Region1 20/0, Progression 10/0, Save 6/0 and Menu 2/0, Equipment 19/0 (1 skip: the old lure pad), Mechanics 34/0, AiPlaytest 7/0. Smoke test of the final build: landed, launched, orbit, 0 exceptions, 0 "icu data".
- **Machine:** the editor crashed twice on 2026-12-24 (10:21 while loading assemblies, 11:42 while entering Play mode, inside Mono), no project code in either stack. If the host says it can't use port 7777, the editor kept its socket: restart Unity.
- **Jump test finding:** `PlaytestCommands.StartJumpTest` made 0 jumps: it looks for junk heaps named "Pile...", which the new map doesn't have. It checks nothing until it is pointed at Region 1's props. StuckScan has 0 snags.
- **Gaps:** after a hard kill in the direct-IP test mode a crewmate can't rejoin (a normal quit and rejoin works); real play uses Relay, where this is untested. Gear is sent to the host every 2 s, so quitting right after a change can lose or double an item. A shoved Rustback flies about 12 m (feel needs a person). A crewmate's own kills read "Contractor 2" in their Field Guide, not "You". Placeholder bodies; the buggy has no real headlights; "NetworkVariable is written to before spawn" warnings are harmless.

### N9 (M5.0) · Test menu, launchers, playtest guide: in the game
- **Files:** new `Core/DevMode.cs`, `Core/DevActions.cs` (the 27 buttons), `Core/GameManager.Dev.cs`, `UI/DevMenu.cs` (IMGUI, F9), `Editor/DevCommands.cs`, `docs/PLAYTEST-HUNT.md`, `Builds/Windows/Play.bat` and `Play-dev.bat`. Changed: `UIState.DevOpen`, `Hud` (Esc), `GameManager`, `DayCycle` (`SkipToDusk/SkipToLaunch`), `CutTable` + `Organs.ForceLegendary`, `ArtStyle`, `OptionsScreen`, `NetSession`, `Content`.
- **Gating:** `DevMode.Enabled` = editor, or started with `-dev`. The menu component is only added when enabled, each action checks it again and is host/solo only. The old test keys were reachable in release builds (F7 god mode, F6 money): F5-F8 and F10 are now behind the same gate, and F9's old "free lure" is a menu button. `PlaytestStartCredits` is 500 only with `-dev` (0 in the editor too). `-dev` uses `run_save_dev.json` and `hunt_records_dev.json`; XP (PlayerPrefs) is shared.
- **Also fixed:** the objective said "Kill the Burrow Mother" for the Bull Kiter; the night toast still announced Pipe Lurkers.
- **Tests:** `DevCommands.Run all` (fresh landing) + `Report`: 27/27 buttons. Smoke test of the build without `-dev`: `dev=False, devMenu=False, credits=0`; with `-dev`: True, True, 500 (AutoLand's last log line). Equipment 19/0 (1 skip), Mechanics 34/0, Save 6/0 + Menu 2/2, Coop Offline 20/0, Crossbow 7/0, Sled 6/0, Vehicle Systems, Progression 10/0, Vat 11/0, Organ 13/0: no fails.
- **For M5.1:** `Builds/HazardPay-coop.zip` and `Builds/Milestones/` were not refreshed; the two new `.bat` files should go into them. The F9 key itself was not pressed by hand (the test calls the button actions; the panel was checked by screenshot).
