# Hazard Pay: roadmap to a Steam release

Written 2026-12-22. This is the plan from today's state to a released game. `docs/BUILD-PLAN.md` stays the working file for the current phase (Phase 1); this file covers everything after it and the work that runs beside it.

Steam's rules and fees change. Every Steam fact below is marked **(verify)** and must be checked against the Steamworks documentation when that step starts.

---


## 0. Decisions taken (user, 2026-12-22)

- **Scope:** Early Access with the minimum playable version: **Planet 1 only**. It must be **polished and bug-free at release**: rigorous testing, a loop that can't be broken, and as addictive as possible. Polish and testing outrank more content.
- **Order of work: function first, art second, sound last.** Placeholders everywhere until the game plays right. Lane B (art) does not start yet, and when it does, the art direction must be **unique** (a fresh art-direction round with the user comes first; the existing concept renders are not approved).
- **Commit and push:** after the first playable version (M1.6) has been played by the user, push to a private GitHub repo.
- **Name:** the user checks "Hazard Pay" themselves.
- **Randomness from the ecosystem:** nearby creatures come and try to **steal a carcass** (from the ground, the sled or the buggy bed). More mechanisms like this are wanted: see step R1.
- **Props are animated:** plants sway with the wind, and other props move too (Phase 2, step C14).

Changes this makes to the sections below: lane B and section 8's 2B move to after Phase 2's code is complete; Phase 5 grows (see 9, "Testing to a release standard"); step R1 is added to Phase 2.

---

## 1. Where we are (2026-12-22)

| Area | State |
|---|---|
| **Code** | 206 C# files, about 46,000 lines. 24 of them are editor test tools. Compiles. |
| **Loop that exists** | Ship hub, day/night, quota, store, knife + pistol, 4 old creatures + boss, co-op for the old loop (tested with two local copies, never over the internet). |
| **Hunting pivot** | Done and tested: buggy core, physical carcasses, organs + cut table, buggy fuel/damage/pad, The Flats map with region gates. In progress: creature brain (M1.2). Not started: 20 steps of `BUILD-PLAN.md`. |
| **Art** | 192 models, mostly from the old "Dross" look, which the pivot switched off. The ship, crew and arms are final-quality. Every new hunting object (buggy, cut table, flora, gate) is a code-built placeholder. Concept renders for Region 1 await your feedback. |
| **Sound** | 0 audio files. Everything is generated in code as a stand-in. |
| **UI** | Menus and HUD exist in the Resident Evil-style theme. No Field Guide, no map for the new regions. |
| **Version control** | **The last commit is from 2026-12-19. 336 files are uncommitted, there is no remote, and the project sits on an external exFAT drive.** One backup of source and docs exists on E:. This is the biggest risk in the project today. |
| **Steam** | Nothing: no Steamworks account, no app, no Steam code. Networking is Unity Relay with join codes. |
| **Never done** | A person playing the hunting loop. Two people playing over the internet. A build of the hunting game. |

---

## 2. What "finished" means (scope)

The design calls for 5 planets with 5 regions each. That is 25 regions, about 50 species and 25 bosses. Building all of it before release would take a studio years and risks never shipping.

**Recommended: release in Early Access with Planet 1 complete, then add planets as updates.** This is how the comparable co-op games shipped.

| | Early Access launch | 1.0 |
|---|---|---|
| Planets | 1 (5 regions) | 3 to 5 |
| Species | 10 (2 per region) + 5 bosses + the Stalker | about 10 per planet |
| Weapons | Knife, crossbow, pistol, SMG, sniper, assault rifle | + 1 or 2 per planet |
| Players | 1 to 4, Steam invites | same |
| A full run | 5 cycles, about 3 hours, saved at each launch | longer, across planets |
| Languages | English | + 4 to 6 |

Everything below plans for the Early Access launch. Section 11 covers the road from there to 1.0.

---

## 3. How the studio is organised

### 3.1 Roles
> **2026-12-24, user's rule: Opus 5.6 for everything**, main session and agents. Ignore every Sonnet and Haiku entry below.


| Role | Who | Does |
|---|---|---|
| **Creative director, playtester, publisher** | You | Approves designs and art, plays every gate, owns every account (Steam, bank, tax, Discord, YouTube). Nobody else can do these. |
| **Producer** | Main session (Sonnet; Fable only for planning sessions like this one) | Dispatches steps, ticks boxes, keeps the log. Never writes game code. |
| **Lead engineer** | Opus agent | Architecture, netcode, AI brain, the Stalker, save format, Steam integration design, and the code review at the end of each milestone. |
| **Gameplay engineer** | Sonnet agent | Features with a written spec: creatures on the brain, weapons, stations, UI, store, map. |
| **Technical artist** | Sonnet agent (Blender) | Model scripts, renders for approval, export, import. |
| **Designer** | Opus agent | Creature and region design sheets, economy model, onboarding. Output is a document you approve before anything is built. |
| **QA** | Haiku agent | Runs suites, scans, smoke tests, writes bug reports. Never fixes. |
| **Build and release** | Haiku agent | Builds, zips, uploads to Steam branches (once the pipeline exists). |
| **Writer** | Sonnet agent | Mr. Wick lines, item text, store page text, patch notes. |

### 3.2 Lanes (what can run at the same time)

Only one agent can use the Unity editor at a time. Other work doesn't touch Unity and runs beside it:

| Lane | Runs in | At once |
|---|---|---|
| **A. Game code** | Unity editor | 1 agent |
| **B. Art** | Blender only, until import | 1 agent, beside lane A |
| **C. Design and writing** | Documents only | 1 agent, beside A and B |
| **D. Store and marketing** | Documents, images | 1 agent, beside the others |

So up to four agents can work at once without touching each other's files. A second code lane becomes possible in Phase 2 if the project gets a second working copy with its own Unity editor on E: (a git worktree); that needs about 30 GB free and is decided then.

### 3.3 Rules every step follows

1. **A step has a written spec before an agent starts.** The designer or lead writes it; you approve anything a player will notice.
2. **Definition of done:** compiles with 0 errors, its own tests pass, the old suites pass, an "In the game" note is written, and the work is committed on a branch.
3. **Review:** at the end of each milestone, one Opus review of the whole diff (correctness and the code style in section 5). Findings go back to the agent that wrote the code.
4. **QA gate:** a Haiku regression run, a build and a smoke test end every milestone.
5. **Play gate:** you play the build. Feedback becomes the first steps of the next milestone.
6. **Art gate:** nothing is imported before you approve its render.
7. **One source of truth:** `BUILD-PLAN.md` style files hold the steps; the producer ticks them. Bugs go in `docs/BUGS.md` with a severity (blocker, major, minor).

---

## 4. Phases at a glance

| Phase | Name | Ends when | Size |
|---|---|---|---|
| **0** | Foundations | The project is under version control with an off-site copy, on a safe drive | Small, do now |
| **1** | Vertical slice | `BUILD-PLAN.md` M1 to M5: Region 1 start to finish, with a friend | 21 steps left |
| **2** | Alpha: Planet 1 content | All 5 regions playable with placeholder-free art | The largest phase |
| **3** | Sound and music | Nothing in the game uses a stand-in sound | Medium |
| **4** | Steam integration | Friends join through Steam invites; builds upload with one command | Medium |
| **5** | Beta: hardening | A closed playtest finds no blockers for two weeks | Medium |
| **6** | Store and marketing | Runs beside phases 2 to 5; the page goes live as early as possible | Ongoing |
| **7** | Early Access launch | Released | Small, strict checklist |
| **8** | Live | Patches, then Planet 2 | Ongoing |

Phases 0 and 6 run beside the others. Phases 3 and 4 can overlap with the end of Phase 2.

No dates are given. After Phase 1 we will know how long a step really takes with playtests included, and Phase 2 gets dates then.

---

## 5. Code quality: a codebase that reads like a studio wrote it

### 5.1 What this is, and what it is not

Players never see the source: the game ships compiled. So this pass is about a clean, consistent, maintainable codebase that any programmer you hire or show it to can work in.

**It is not a way around Steam's AI disclosure.** Steam's content survey asks about AI use in a game **(verify the current wording)**. Answer it truthfully, whatever the code looks like. If Valve's current form covers this project's use of AI (code tools, model scripts, text), it gets disclosed. I won't help word a store page or survey answer that says otherwise.

### 5.2 What a scan found today

| Marker | Count | Fix |
|---|---|---|
| Files that name the tool (`ClaudeBridge`, comments) | 8 files | Rename to `EditorBridge`; folder `ClaudeBridge/` becomes `DevBridge/`; update `tools/unity.ps1` |
| Comments that cite plan IDs or the conversation ("T3", "M1.2", "user request", "DESIGN-V2", "ECONOMY P9") | 112 | Rewrite to say what the code does and why, or delete |
| `/// <summary>` blocks | 1,460 | Keep on public APIs that need them; delete the ones that restate the name |
| Commit messages | "Step 4: ..." | Conventional, feature-named messages from now on |
| Notes files (`CLAUDE.md`, plan docs) | in the repo | Move agent notes to a `/dev-notes` folder that is not part of any shipped or shared package |

### 5.3 The house style (`docs/CODE-STYLE.md`, enforced by `.editorconfig`)

- **Comments explain why, never what.** No comments that narrate the next line, no step numbering, no "Note:", no references to who asked for something or when.
- **No leftovers:** dead classes kept "for reference" (`Corpse.cs`, the old ship kit, unused `Features` branches once the pivot is settled) are deleted; git keeps the history.
- **Consistent naming and layout:** one namespace per folder, one type per file, fields then properties then Unity messages then public then private, the same brace and spacing rules everywhere (the formatter enforces this).
- **Sized like hand-written code:** files over about 600 lines get split by responsibility (`Creature.cs` at 1,700 lines, `GameManager.cs`, `PlayerInventory.cs`).
- **Data out of code:** tuning values move from `Content.cs` into ScriptableObjects, as the technical decisions already say. This is also what lets you balance the game without an agent.
- **Tests look like tests:** the `*Commands.cs` editor hooks stay editor-only; the ones worth keeping move into Unity Test Framework play-mode tests so they run with one command.
- **No debug in release:** test credits (`PlaytestStartCredits`), `-autoland`, cheat hooks and the bridge are compiled out of release builds with a `DEV_BUILD` define.

### 5.4 How it is done

| ID | Step | Lane | Model | When |
|---|---|---|---|---|
| Q1 | Write `CODE-STYLE.md` and `.editorconfig`; add them to the Shared rules that every agent reads | C | Opus | Phase 0 |
| Q2 | Rename the bridge and its folder; fix the tools scripts | A | Haiku | Phase 0, between two build steps |
| Q3 | Comment pass over all existing code, one folder per run (Core, Player, Creatures, World, UI, Net, Vehicles, Editor) | A | Haiku, reviewed by Sonnet | End of Phase 1 |
| Q4 | Delete dead code and switched-off features that the pivot retired for good | A | Sonnet | Start of Phase 2, after you confirm the list |
| Q5 | Split the oversized files | A | Opus plans, Sonnet does | Start of Phase 2 |
| Q6 | Move tuning data to ScriptableObjects | A | Sonnet | Phase 2 |
| Q7 | `DEV_BUILD` define; release build strips all test and cheat code | A | Sonnet | Phase 4 |
| Q8 | Style check in every milestone review from now on | - | Opus | Ongoing |

From Q1 on, new code is written in the house style, so the backlog stops growing.

---

## 6. Phase 0: foundations (do now, beside Phase 1)

| ID | Step | Who | Done when |
|---|---|---|---|
| F1 | **Commit everything** as a set of feature-named commits on `main` (ship, co-op, UI, hunting pivot, ...). | You say "commit"; Haiku agent groups and commits | `git status` is clean |
| F2 | **Private remote** (GitHub or Unity Version Control; your account, your choice) and push. Git LFS for models and textures. | You create the repo; Haiku sets up LFS and pushes | A fresh clone on another drive opens in Unity |
| F3 | **Move the project to E:** (internal, NTFS). D: stays as a backup target. Free space on C: (Unity's caches live there; 1 GB free is not enough for builds). | You + Haiku | Unity opens from E:, all suites pass |
| F4 | **Branching:** `main` is always buildable; each milestone works on `feature/<name>`; a release is a tag. | Producer rule | Written in Shared rules |
| F5 | Q1 and Q2 from section 5. | Opus, Haiku | Bridge renamed, style guide in force |
| F6 | **`docs/BUGS.md`** and a one-page **`docs/GDD-HUNT.md`** that replaces the old GDD (the game changed; the old document still describes the horror game). | Sonnet (writer) | You approve the GDD |
| F7 | **Name check:** search Steam and trademark databases for "Hazard Pay" and for "Tallow & Sons". Other games may already use the name. | You, with a Sonnet research agent | A name you can use, decided before any store art is made |

F1 to F3 need a pause in the build (the editor must be closed to move the project). Best moment: right after M1.6.

---

## 7. Phase 1: vertical slice (`BUILD-PLAN.md`)

Unchanged: M1.2 is running; 20 steps follow. Two additions:

- **After M1.6:** stop for F1 to F3, then you play Gate 1. This is the first time a person plays the hunting loop. Expect it to change the plan.
- **After M5:** Q3 (comment pass) and the first Opus milestone review.

**Exit:** you and a friend play Region 1 from the first kill to the Bull Kiter and drive into Region 2, over the internet.

---

## 8. Phase 2: alpha (Planet 1 content complete)

### 2A. Design (lane C, starts during Phase 1)

| ID | Step | Model | Output you approve |
|---|---|---|---|
| D1 | Regions 2 to 5: two species and one boss each, with a main sense, movement, tell, counter-play and organs. One page per creature. | Opus | `docs/creatures/*.md` |
| D2 | Weapons: what each one is for, loudness, organ damage, price. The SMG, sniper and rifle must each change how you hunt. | Opus | `docs/WEAPONS.md` |
| D3 | Economy model as a spreadsheet-style simulation: income per day by region and skill, quota, prices, fuel. Target: a good solo player clears cycle 3; a good crew of four clears cycle 5. | Opus | `docs/ECONOMY-HUNT.md` + a sim script |
| D4 | First 15 minutes: how a new player learns stalk, wind, carry, cut and sell without a tutorial screen. | Opus | `docs/ONBOARDING.md` |
| D5 | Planet 1 identity: final names for the planet, regions, species and items. | Sonnet (writer) | `docs/NAMES.md` update |

### 2B. Art (lane B, starts as soon as you give feedback on the concept renders)

Each row is: script, render, your approval, export, import, replace the placeholder.

| ID | Batch | Model |
|---|---|---|
| A2 | Region 1 final: Kiter, Chameleon, Bull Kiter, Flats flora and rock fins | Sonnet |
| A3 | Company kit: buggy, sled, cut table, vat, fuel pump, crossbow, gate, parking pad | Sonnet |
| A4 | The Stalker (needs the most iterations; plan for three rounds) | Sonnet, Opus for the brief |
| A5 to A8 | Regions 2 to 5: creatures, boss, flora, one batch per region | Sonnet |
| A9 | Organs and products: one mesh per organ family, rarity glow | Sonnet |
| A10 | Sky, weather and lighting per region | Sonnet |

Creature animation stays procedural (`CreatureRig`), which is a strength: one system, no animation files.

### 2C. Code (lane A)

| ID | Step | Model |
|---|---|---|
| C1 | Q4, Q5, Q6 (delete dead code, split files, data to ScriptableObjects) | Opus + Sonnet |
| C2 | Regions 3, 4, 5: land, pass, gate, flora, navmesh (one step each) | Sonnet |
| C3 | Two species per region on the brain (8 steps) | Sonnet |
| C4 | Four more bosses (4 steps) | Sonnet; Opus for any boss with a new mechanic |
| C5 | SMG, sniper, assault rifle re-tuned for hunting (D2) | Sonnet |
| C6 | Map and Survey Tablet for the regions; Field Guide screen, final | Sonnet |
| C7 | HUD pass for hunting: wind, noise, carrying, fuel; nothing else | Sonnet |
| C8 | Onboarding (D4) | Sonnet |
| C9 | Day conditions per region (fog, storm, migration day) | Sonnet |
| C10 | Performance: budget of 60 fps at 1080p on a mid-range PC, 4 players, 40 creatures. Profiling, pooling, LODs. | Opus |
| C11 | Co-op sweep per region, as in Phase 1 | Opus |
| C12 | Controller support through the Input System; rebinding screen | Sonnet |
| C13 | Economy tuned to D3, with the sim as a test | Sonnet |
| C14 | Prop animation: flora sways with `Wind` (vertex shader, no per-object scripts), plus moving props per region (gate lamps, flags, the fuel pump hose) | Sonnet |
| R1 | **Ecosystem randomness, set 1** (designer writes one page first, you approve): carcass thieves (nearby scavengers approach an unattended or carried body, tug it, drag it off; they also raid the sled and the buggy bed), predators drawn to gunshots, herds that stampede through the crew, a rival predator arriving mid-hunt, weather turning during a haul | Opus designs, Sonnet builds |

**Order:** one region at a time, each as its own milestone with the same shape as M1 to M4 (map, creatures, boss, co-op, QA, you play).

**Exit:** all 5 regions playable in one run, no placeholder models, no known blockers.

---

## 9. Phases 3, 4 and 5

### Phase 3: sound and music

The game has no audio files. Decide the source first; this needs your choice:

| Option | Cost | Note |
|---|---|---|
| Licensed sound libraries + a hired composer | Money | The usual studio route; best result |
| CC0 libraries (freesound CC0, Sonniss GDC bundles) + in-code synthesis for creatures | Free | Needs careful licence records in `ASSET-LICENSES.md` |

| ID | Step | Model |
|---|---|---|
| S1 | Audio design document: every event that makes a sound, grouped (creatures, weapons, buggy, ship, UI, ambience, Mr. Wick) | Opus |
| S2 | Audio system: mixer groups, distance falloff, occlusion, voice chat ducking, settings | Sonnet |
| S3 | Per group: source, edit, hook up (7 steps) | Sonnet |
| S4 | Creature voices tied to the brain's tells (a Kiter's alarm call must be learnable) | Sonnet |
| S5 | Music: menu, ship, dusk tension, boss, launch | You choose the source |
| S6 | Mr. Wick's voice: recorded actor, or text only. Decide before S3. | You |

### Phase 4: Steam integration

**You do first (nobody else can):** create a Steamworks partner account, complete identity, bank and tax forms, pay the app fee (about USD 100 per game, returned after a revenue threshold **(verify)**). Steam enforces a waiting period of about 30 days between paying the fee and the first release, and the store page must be public as "Coming Soon" for at least 2 weeks before release **(verify both)**. Do this early in Phase 2.

| ID | Step | Model |
|---|---|---|
| ST1 | Steamworks SDK in the project (Steamworks.NET), app ID, overlay working | Sonnet |
| ST2 | **Networking decision and migration:** Steam lobbies, invites and Steam's relay in place of (or beside) Unity Relay join codes. Players expect "Invite friend"; Steam's relay has no usage fees. | Opus designs, Sonnet builds |
| ST3 | Achievements (about 25, from the Deeds list), rich presence, stats | Sonnet |
| ST4 | Steam Cloud for the run save and the Field Guide | Sonnet |
| ST5 | Build pipeline: one command builds, strips dev code (Q7), and uploads to a Steam branch (`internal`, `playtest`, `default`) | Sonnet, then Haiku runs it |
| ST6 | Steam Deck and controller check; Steam Input glyphs | Sonnet |
| ST7 | IL2CPP release build, crash reporting, a version number shown in the menu | Sonnet |

### Phase 5: beta (hardening)

| ID | Step | Who |
|---|---|---|
| B1 | **Closed playtest** through Steam Playtest **(verify)**: 20 to 50 players, two weekends | You invite; Haiku triages reports into `BUGS.md` |
| B2 | Bug-fix cycles: blockers first, one agent per bug, each fix with a test | Sonnet; Opus for netcode and crashes |
| B3 | Four-player soak over the internet: two hours, mixed connections, host migration or a clean "host left" ending | You + friends; Opus fixes |
| B4 | Save compatibility: a version number in the save, and old saves load after an update | Opus |
| B5 | Settings and accessibility complete: remapping, subtitles, colour-blind modes, motion and shake, text size | Sonnet |
| B6 | Minimum-spec test; set the store's system requirements from measurements | Haiku runs, you provide the machine |
| B7 | Legal pack: licences for every font, sound and asset; credits screen; EULA; privacy note for voice chat and crash reports | Sonnet drafts; **a lawyer or at least your own review signs off** |
| B8 | Localisation-ready: all player text in string tables, even if launch is English-only | Sonnet |
| B9 | Full Opus code review of the release branch | Opus |


### Testing to a release standard (user rule: polished and bug-free at launch)

| ID | Step | Who |
|---|---|---|
| X1 | **Automated play-mode test suite** run on every milestone: each mechanic's tests, plus a scripted full run (land, hunt, haul, cut, sell, quota, boss, next region, save, continue). | Sonnet builds, Haiku runs |
| X2 | **Bot soak:** scripted bots play 50 full days unattended, overnight; any exception, stuck bot, lost carcass or negative credit count is a bug. | Opus designs, Haiku runs |
| X3 | **Loop-breaking hunt:** an Opus agent reads the economy and progression code only to find exploits and dead ends (infinite money, soft locks, a run that can't be lost or can't be won, a gate that never opens). Each finding gets a test. | Opus |
| X4 | **Edge-case matrix** for co-op: join mid-day, leave while carrying, host quits while a client drives, death during a cut, two players grab one body, save with a body in the bed. | Opus lists, Sonnet fixes |
| X5 | **Fun review after every play gate:** the user's notes become numbered changes; the first steps of the next milestone are those changes. | You + producer |
| X6 | **Release rule:** 0 blockers, 0 majors, every minor either fixed or written in the known-issues list. | You decide |

**Exit:** two weeks of playtest with no new blockers; crash-free sessions above 99%.

---

## 10. Phase 6 (store and marketing) and Phase 7 (launch)

### Phase 6, beside phases 2 to 5 (lane D)

Wishlists before launch decide how visible the game is on release day, so the page should go up as soon as the game looks like itself (after the Region 1 art, A2 and A3).

| ID | Step | Who |
|---|---|---|
| MK1 | Positioning: one sentence, three pillars, comparable games, price band (similar co-op games sell at about USD 8 to 15) | Opus drafts, you decide |
| MK2 | Store text: short description, long description, features, Early Access questions | Sonnet (writer) |
| MK3 | Capsule art and logo in all required sizes **(verify the list)**. The capsule is the most important marketing image; consider a hired illustrator. | You decide: Blender renders by the tech artist, or commissioned |
| MK4 | Screenshots (at least 5) and a trailer of about 60 seconds: hook in the first 5 seconds, real gameplay | Tech artist stages shots; you or an editor cuts the trailer |
| MK5 | Content survey, age rating answers, **AI disclosure answered truthfully**, system requirements | You, with a prepared draft |
| MK6 | "Coming Soon" page live; Steam review of the page takes a few business days **(verify)** | You submit |
| MK7 | A demo (Region 1, one cycle) and registration for a Steam Next Fest **(verify dates and deadlines)** | Build agent; you register |
| MK8 | Community: a Discord server, short clips of the Stalker and the cut reveal, keys for streamers who play co-op games | You; a Sonnet agent drafts posts and a press kit |
| MK9 | Devlog or patch-note rhythm, once a fortnight | Sonnet drafts, you publish |

### Phase 7: Early Access launch checklist

1. Release build on the `default` branch, reviewed by Steam (allow a week) **(verify)**.
2. Store page final: price, regional pricing, launch discount, release date set.
3. Achievements, cloud, invites and the Deck all checked on the release build, not a dev build.
4. Day-one patch branch ready; a rollback build kept.
5. Launch-week rota: you watch reviews, discussions and Discord; a QA agent triages; fix agents turn blockers around within a day.
6. Press the button. Only you can.

---

## 11. Phase 8: after launch

- **Weeks 1 to 4:** hotfixes, balance from real data, the most-asked quality-of-life requests.
- **Then a content rhythm:** one region or creature drop about every 6 weeks, Planet 2 as the first big update.
- **1.0:** when the planned planets are in, plus localisation and a price review.

---

## 12. Decisions needed from you

| # | Decision | Needed by | My recommendation |
|---|---|---|---|
| 1 | Early Access with Planet 1, or wait for more planets | Now (it sizes everything) | Early Access with Planet 1 |
| 2 | Commit now, and where the private remote lives | Phase 0 | Commit after M1.6; private GitHub repo with LFS |
| 3 | Move the project to E: | Phase 0 | Yes |
| 4 | The game's name, after the name check | Before any store art | Check first |
| 5 | Feedback on the Region 1 concept renders | Starts the art lane | As soon as you can |
| 6 | Sound source and Mr. Wick's voice | Before Phase 3 | CC0 + synthesis first; text-only Mr. Wick at launch |
| 7 | Steam networking in place of Unity Relay | Phase 4 | Yes, Steam invites |
| 8 | Capsule art and trailer: in-house or commissioned | Before MK3 | Commission the capsule |
| 9 | Steamworks account, fee, bank and tax | Early in Phase 2 | Start early because of the waiting period |
| 10 | Price | Before the page goes live | Decide with MK1 |

---

## 13. Biggest risks

| Risk | Why | What we do |
|---|---|---|
| **Losing work** | 336 uncommitted files on an external exFAT drive | Phase 0, F1 to F3 |
| **The loop isn't fun** | Nobody has played it | Gate 1 after M1.6, before more is built |
| **Scope** | 25 regions in the design | Early Access with 5 |
| **Co-op over the internet** | Only local copies were ever tested | Friend tests at every gate; Steam networking in Phase 4 |
| **The art gap** | Every new object is a placeholder | Lane B starts now and runs the whole time |
| **No sound** | 0 audio files | Decide the source early; Phase 3 |
| **One person owns every account and decision** | You are the only human | Decisions are batched in section 12 so that agents are never waiting on you |
| **Name or look-alike trouble** | "Hazard Pay" may be taken; the company look is inspired by a TV series | Name check (F7); keep the look inspired, never copied |
