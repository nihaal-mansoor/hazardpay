# Refinement audit (2026-12-20, one pass, ~35 gameshots)

Shots are in `HazardPay/My project/ClaudeBridge/screenshots/`: `au_sheet_sites.png` (Yard, Quarry, Pipe Field, Wreck, Plant yard, Ribcage, Crater, ship door), `au_sheet_2.png` (plant tiers 1-3, night road, benefits/report), `sheet_lr.png` (landing cinematic, 4 runs), `pet_*.png`, `bl_*.png`.
Not reviewed in this pass: the main menu and co-op over the internet. Benefits and Shift-report screens did NOT appear in `gameshot` (UI Toolkit overlay not captured, or `ShowScreen` did not open them): unverified, check by hand.

## P1 (first impression / readability)
1. **Plant interior is almost black without a flashlight** (`au_plant_Tier1..3.png`). Tier 3 reads as a silhouette. The flashlight is now a store item, so a first run with only the knife is a blind crawl. Fix: floor the interior ambient (DayCycle indoor term) and make the emergency/ceiling lights throw more light; or give the first-cycle contractor a free flashlight. Effort: S.
2. **Underside of the landing ship is very dark** in the cinematic's early frames (`land1a.png`): hull is black against a dark ground. Fix: lift hull rim light/ambient for the cinematic or start with the camera on the engines. Effort: S.
3. **Arrival banner subtitle is tiny and low contrast** (`au_sheet_sites.png`, e.g. "Rustbacks graze on the scrap"), and the banner keeps saying "The Wreck" once you are back inside the ship (shot 8). Fix: bigger/brighter sub line; clear the banner when entering the ship. `UI/HudView.TickBanner`. Effort: S.
4. **Three overlapping captions for one event** ("Hazard pay is now x1.5!" shown as toast, "PA, Mr. Wick:" and plain, `bl_pistol_night.png`). Fix: dedupe toast vs. PA vs. subtitle for the same line. `Hud.Toast`/`Subtitles.Say`/`ShipPA`. Effort: S.
5. **Held pet covers a quarter of the screen** (`pet_held.png`). Fix: lower/right and smaller `CarryScale` in `World/ShipPet`. Effort: S.

## P2
6. Creature bodies look flat orange against the brown dusk ground (`bl_knife.png`); the Scuttler needs a darker or more saturated back plate so it separates from the ground. Creatures are known code-built placeholders. Effort: M (remodel pass).
7. Plant rooms are known code-built and visually far below the ship interior (`au_plant_*`); dark, empty rooms with little dressing. Effort: L.
8. Blood spray drops read as translucent spheres up close (`bl_knife.png`); a harder alpha edge and slight squash by velocity would look more like liquid. Effort: S (`Particles.BloodDropMat`).
9. Flat dusk ground and sky: sites read well but the open ground between them is a uniform brown (`au_crater.png`); roads and patches help, but a slow noise tint in `GroundMask` would break it up. Effort: M.
10. Cabin held-knife bob and the clipping of the hand sleeve at the screen corner are fine, but the HUD objective line ("Meet the quota in 3 days") sits over the world at mid-left on every screen; consider hiding it after the first minute. Effort: S.
11. `PlaytestStartCredits = 500` is a test setting; set to 0 before real play. Effort: XS.
12. Pet wander spots near the front bulkhead were inside the hull wall (fixed); two spot pairs still have stations on the straight line (the pet re-picks). Fine.

## P3
13. Known leftovers: ship Door/Plate z-fight pair, voice indicators not restyled, remote carcass flag for Scuttlers, cold-store Rustback can't spawn asleep.
14. OverlapScan reports 87 model overlaps; the largest are intended (hanging container vignette on the crane, crates inside the hull model). Triage the rest when touching placement.
15. Performance: no hitches seen in tests; first `play` after domain reload takes several seconds; build is 159 MB uncompressed.

## Bugs found and fixed in this pass
- `UiRoot.Update` NRE: `Loading`/`Hud` now null-guarded, stale `LoadingScreen.IsShowing` reset.
- `MenuScene.End` re-enabled the player camera in the middle of a landing cinematic (a landing started the same frame as the run), showing the cabin under the letterbox. Now respects `ShipCinematic.Playing`.
- "In orbit above Dross" caption stayed after landing: added `HudView.ClearCaptions` and call it in `GameManager.LandLocal`.
- Pet wander spots (2.7, 4.2) and (-1.8, 4.2) were inside the hull bulkhead at z 4.2; moved to z 3.5.
- Blood: more saturated species tints, chunkier hard-edged drops with bright core, 2-3 big arcing drops, larger ragged splats with dark rim and light centre, redder pool, brighter stained blade.
- NightWalkTest flake: attacks by hunters destroyed later counted as nulls (read as "resident attacks 3 []"), and open-ground roamers (leashed where they spawned, can be beside the road) counted as site residents. Now classified at the moment of attack; only site residents fail.
