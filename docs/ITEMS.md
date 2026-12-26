# New items for Planet 1

The user approved these names and prices on 2026-12-24 (`docs/ECONOMY-PLAN.html`). Every item answers one problem the player has already felt. The effects below are what the economy model assumes, so keep them close to these numbers.

The last four (Sniper Rifle, Quiet Boots, Assault Rifle, Gas Mask) came with Regions 3 to 5, together with the Rifle Rounds both rifles fire.

## Shared rules

- **Two kinds of upgrade, two places to store them.**
  - *Crew upgrades* (Skinning Knife, Bed Rails, Winch) are bought once for the crew. One flags enum `CrewUpgrade` on `GameManager` (`Upgrades`, `Has(CrewUpgrade)`), one int in `RunSaveData`, one NetworkVariable in `NetGame` next to `Floodlights`. The host applies a crewmate's order in `Shop.ApplyShipWide`. They survive death and a replaced buggy, and reset with a new run.
  - *Worn gear* (Waders, Suppressor, Quiet Boots, Gas Mask) is bought per player and works like the Plate Vest (`HasArmor`): no slot, kept after death, reset with a new run. Save it per player in `SavedInventory` as an int of flags, so a crewmate gets it back on Continue. Put the Plate Vest in the same field (today only the host's vest is saved); still read the old `hasArmor` from existing saves.
- New `ShopKind`, `ItemKind`, `CrewUpgrade` and `Content.Items` entries go at the **end**: their numbers go over the network.
- An offer opens by deed in `Deeds.For`. An owned one-time item shows "Owned", or "Installed" for something fitted to the buggy or the ship.
- Carried items (Animal Call, Bear Trap) take a quick slot or bag space, are lost on death like everything carried, and are host-spawned world items when dropped.
- Store text: one or two short sentences in Mr. Wick's cheerful company voice, saying what it does. No numbers for weight.
- Models are code-built placeholders in the style of the ones around them (`LowPoly`, `PropKit`).
- Sounds: reuse an existing `Sfx` clip that fits. The sound pass comes last.

## The items

| Item | Price | Opens with | Bought per |
|---|---|---|---|
| Animal Call | 80 | start | item |
| Skinning Knife | 120 | start | crew |
| Bed Rails | 220 | first quota | crew |
| Waders | 200 | Flats boss (`RegionBoss1`) | player |
| Bear Trap | 180 | Flats boss | item |
| Winch | 600 | Bloomfen boss (`RegionBoss2`) | crew |
| SMG | 500 | Bloomfen boss | player |
| Suppressor | 300 | Bloomfen boss | player |
| Sniper Rifle | 1,400 | Ribs boss (`RegionBoss3`) | player |
| Rifle Rounds (30) | 80 | Ribs boss | item |
| Quiet Boots | 700 | Ribs boss | player |
| Assault Rifle | 2,600 | Glass Dunes boss (`RegionBoss4`) | player |
| Gas Mask | 1,400 | Glass Dunes boss | player |

### Animal Call
Problem: you spend the day walking to herds.
- Held + click: one call, 60 s cooldown, only on foot and outside the ship.
- The nearest calm, living herd within 150 m in the same region walks to a grazing spot about 30 m from the caller, on the herd's side, on the navmesh (move the herd's home, as `KiterHerd.Migrate` does; animals without a herd use `Creature.SetHome`). It arrives calm: the call must **not** go through `Noise`, which scares grazers. It does not cancel fear: an alarmed herd ignores it.
- Each herd answers once a day. Then: "They've heard that one before."
- Risk: hunters within 60 m (Chameleon, Scuttler, and the Stalker at night) learn where the caller stood.
- If nothing answers, say so in a short toast.

### Skinning Knife
Problem: your cuts ruin organs.
- The cut line forgives more: the nick distance goes from 3 cm to 4.5 cm, and the bile sac's burst radius from 2 cm to 1.2 cm. The slip distance stays.
- The blade marker in the cut view looks different, so you can see you own it.
- The knife you fight with does not change.

### Bed Rails
Problem: the buggy bed is full and the herd isn't.
- Loose, the bed holds only about one dead Kiter (found while building the rails). So every bed straps bodies down: a small or medium body that comes to rest in it is wrapped into a bundle and strapped into a slot. **4 slots without rails, 6 with.**
- Lifting a bundle unwraps it. Tipping over 50 degrees spills the bed.
- Strapped bodies are not safe from thieves. With no contractor within 8 m, a scavenger tears one loose (4 s, with a clear tell and a sound), unwraps it and hauls it off, exactly as it raids a loose body.
- A large (380 kg) body is never bundled. It lies loose and takes the room of 3 slots, so it only goes in when 3 are free, and the free ones stay usable.
- Strapped bodies that ride home on the ship's pad, are saved, or are released at launch come back side by side, never inside each other.
- The raised planks are looks only, so loading over the side and the tail is the same with and without rails.
- Fitted at once if the buggy is standing there, otherwise at its next spawn.

### Waders
Problem: Bloomfen's mud slows you and gets you killed.
- New: **mud**. Bloomfen's flat basin floor (ground height under 5 cm inside Region 2, outside the gate corridor and other flat pads) is mud: players walk and sprint at 65%, can't sprint-jump out of it, and each running step makes a 10 m noise. Creatures, carcasses and the buggy are unaffected. Use `Senses.InWater` for players in mud (it halves their smell).
- Mud must be visible: darker, slightly glossy ground where the rule applies (the ground colour or ground mask is enough), and the same function decides both the look and the rule.
- With Waders: 95% speed and no extra noise.
- The first time a player without Waders steps into mud in a run: one toast that names the problem, not the item.

### Bear Trap
Problem: animals get away wounded.
- Held + click: sets it on the ground in front of you (0.8 s). Reusable: hold E to pick it up again, sprung or not.
- The first creature to walk over it (not flying, not a boss) is held for 10 s and takes 15 damage without harming organs. A held Kiter cannot lift off. The Stalker springs it but is only held for 2 s.
- It is quiet to set and loud when it snaps (20 m).
- The host decides. Every crewmate sees it open or shut. Left outside at launch, it is gone.
- Players don't set it off.

### Winch
Problem: a 380 kg body won't go in the bed by hand.
- With the buggy parked and any body (large ones too, not bosses) within 6 m of its tail: hold E at the tail (1.5 s). The winch pulls the body over the tail and into the bed in about 4 s. It is real physics until the body is in the bed; if it can't get there in 8 s, it stops and lets go.
- Works for crewmates (the host moves the body). Must not collide with towing (T8) or the hand sled.

### SMG
Problem: packs reach you faster than you can aim.
- The existing preview stats (`Content.Smg`): 30 rounds, 850 per minute, automatic, 11 damage. It fires the same rounds as the Service Pistol. Give it a learnable recoil pattern, a view model, a held model for crewmates, an icon, a reload time of 2.0 s, and a pickup item so it spills on death and the Stalker can take it.
- It stops being a preview: set `planet` to 1.

### Suppressor
Problem: one shot scares off the whole herd.
- The Service Pistol's and SMG's shots carry 14 m instead of 40 m. No muzzle light and a quieter shot. Visible on both view models.
- Damage is unchanged.

### Sniper Rifle
Problem: the animals that matter see you long before you reach them.
- 90 damage, 5 rounds, 300 m, weak points x3, a bolt worked by hand after every shot, reload 2.8 s. Its shot carries 60 m, further than any other gun. The Suppressor doesn't fit.
- Hold the right mouse button for the scope: 4x, or 8x with the mouse wheel. Perfect when you stand still, poor from the hip. The view sways, and settles after a second of standing still; crouching steadies it.
- The scope comes down when you sprint, reload, open a screen, are grabbed, die or switch weapon, and for a moment while the bolt is worked.

### Assault Rifle
Problem: the last regions are too big and too fast for small rounds.
- 24 damage, 600 a minute, 30 rounds, 150 m, reload 2.2 s. The recoil is the same every time, so it can be learned. The Suppressor doesn't fit.

### Rifle Rounds
- What both rifles fire. A pack of 30; the .38 rounds don't fit them.

### Quiet Boots
Problem: your own steps give you away.
- Worn. Steps carry a quarter as far to ears and through the ground, half as far when sprinting. Mud and an overloaded bag stay as loud as they were.

### Gas Mask
Problem: the Canopy's spores.
- Worn. It keeps the spores out of you. Crewmates see it on your helmet.

## In the game (first batch, 2026-12-24)

Shared: `Core/GameManager.Gear.cs` (`CrewUpgrade`, `WornGear`), `Core/Shop.cs`, `Core/Deeds.cs`, `Core/RunSave.cs` (`upgrades`, `worn`), `Net/NetGame.cs`. Tests: `tools\suite.ps1 -Fresh -Suites NewItemCommands` (one test: `NewItemCommands:Rails`). Pictures: `exec HazardPay.EditorTools.NewItemCommands.Shot mud|mudedge|rails|cut|call|store`, then `.Release`.

**Animal Call** (80). Files: `Creatures/AnimalCall.cs`, `Creatures/Creature.Call.cs`. Tuning (top of `AnimalCall`): cooldown 60 s, range 150 m, arrive 30 m, hunters 60 m; `Creature.CallSeconds` 120, `CallPace` 0.8. Loose grazers count as one herd when they are within 30 m of each other. Tests: `NewItemCommands:Call`, `:CallRisk`.

**Skinning Knife** (120). File: `UI/CutView.cs`. Nick 4.5 cm, bile sac 1.2 cm, slip unchanged; the marker is a slim teal blade with a brass collar. Test: `NewItemCommands:Knife`.

**Bed Rails** (220). Files: `Vehicles/BuggyModel.cs` (`BuildBedRails`, `RailRaise` 0.3 m), `Vehicles/BuggyBed.cs`, `Vehicles/BuggyBed.Lash.cs`, `World/Carcass.Stow.cs`. Every bed straps now: a small or medium body that comes to rest in it is wrapped into a bundle, 4 places without rails and 6 with. See "The buggy bed" below. Tests: `NewItemCommands:Rails`, `:Loading`.

**Waders and mud** (200). Files: `Core/Mud.cs`, `Core/Land.cs`, `Art/Shaders/Toon.shader`, `Player/PlayerMovement.cs`, `Creatures/Brain/Senses.cs`. Tuning (`Mud`): height under 5 cm, speed 0.65 (0.95 in Waders), step noise 10 m every 0.35 s of sprinting. Test: `NewItemCommands:Mud`.

## In the game (second batch, 2026-12-24)

Tests: `tools\suite.ps1 -Fresh -Suites NewItemCommands`. Pictures: `NewItemCommands.Shot bundles|trap|trapshut|smg|suppressor`. Two-copy checks: `CoopCommands.Online Items` (`Editor/CoopCommands.Items.cs`, `Net/CoopProbe.Items.cs`). All new models are code-built placeholders.

**The buggy bed.** Files: `Vehicles/BuggyBed.Lash.cs`, `World/Carcass.Place.cs`, `Creatures/Brain/Scavenger.cs`, `Creatures/Stalker/StalkerDirector.cs`. "Large" means over 250 kg: it lies loose, takes the room of 3 places, and one that doesn't fit is set down behind the tail with a message. A thief tears a strapped body loose in 4 s when no contractor is within 8 m of a parked buggy. At a launch from the pad the buggy goes back to the ship, so its bodies are set down side by side in the hold; a save and load does the same. Loose bodies in the bed stay safe from the Stalker. Tests: `:Large`, `:Thieves`, `:Ride`.

**Winch** (600). File: `Vehicles/BuggyWinch.cs`. It is worked from the tow hook: with nothing on tow and empty hands the hook offers "Winch it in". It reaches 6 m, pulls in about 4 s, gives up after 8 s, and refuses while the buggy is driven. Test: `:Winch`.

**Bear Trap** (180). Files: `World/BearTrap.cs`, `Creatures/Creature.Trap.cs`, `Player/ToolUse.cs`. As written. Tests: `:Trap`, `:TrapStalker`.

**SMG** (500). Files: `Core/Content.cs`, `Core/GunModels.cs`, `Player/WeaponController.cs`, `Net/NetPlayer.cs`. 30 rounds, 850 a minute, 11 damage, reload 2 s, the Service Pistol's rounds. Recoil: 7 shots straight up, 10 off to the right, then back left. Test: `:Smg`.

**Suppressor** (300). Worn gear (`WornGear.Suppressor`): it is on both guns whenever you hold one. Shots carry 14 m instead of 40 m, no muzzle light or flash, quieter sound, a tube on both guns (crewmates see it too). The Stalker's stolen gun is not suppressed. Test: `:Suppressor`.

## In the game (third batch, 2026-12-25)

Not played yet, and there are no tests for these. All models are code-built placeholders.

**Sniper Rifle** (1,400). Files: `Core/Content.cs`, `Core/GunModels.cs`, `Player/WeaponController.Scope.cs` (scope, sway, bolt, poses of both rifles), `UI/ScopeView.cs` (the picture), `Player/PlayerLook.cs` (`Zoom`, `AimSway`). Tuning (top of `WeaponController.Scope`): sway 0.4 degrees falling to 0.07 in 1 s, moving 0.8 more; bolt 1.05 s. The mouse slows down with the zoom. If the button is still held, the scope comes back up after the bolt; after anything else that lowers it, press again. On the last round it stays up a moment, then the reload lowers it.

**Long shots.** Animals keep solid, fully drawn ground under them wherever they are, so they can be hit at 300 m. Hills more than 160 m away have no collider unless something stands on them: `Core/LongShot.cs` checks them by the height of the land, so a shot can't pass through one. The scope also thins the fog to about a third (`WeaponController.ScopeFog`, used in `Core/DayCycle.cs`); at night far animals are still hard to see.

**Assault Rifle** (2,600). Same files. Recoil: 8 shots straight up, 10 off to the left, then back right (the SMG goes the other way).

**Rifle Rounds** (80 for 30). `Content.RifleRounds`, stacks of 60.

**Quiet Boots** (700). `Senses.StepCarry` (0.25, sprinting 0.5) scales hearing and vibration, and is used by the Stalker and the older creatures too. `ICreatureTarget.QuietSteps` comes from `GameManager.Wears`, for crewmates from `NetPlayer.WornVar`. On the suit: pale felt round the soles and an ankle band (`World/CrewWear.cs`).

**Gas Mask** (1,400). The rule itself is in the spores' code; this is the item, the mask on the helmet (`World/CrewWear.cs`) and a slightly darker screen edge inside Region 5 (`PostFx.MaskShade`).

**The Stalker** can take both rifles. Its shots never do more than 35 (`StalkerGun.MostDamage`), or the Sniper Rifle would nearly end a healthy contractor in one hit.
