# Hazard Pay: names

Every proper name in the game. In code, they all live in `Assets/_Project/Scripts/Core/Names.cs` (brand, places, stations), `Content.cs` (items, weapons, creatures, bags) and `Progression.cs` (ranks). Change one there and it updates everywhere.

**2026-12-20 rule (user):** use common, recognisable game names and phrases. Currency is **credits**; weapons are **Combat Knife, Service Pistol, SMG, Sniper Rifle, Assault Rifle** (the office-job names Severance/Notary/Overtime/Auditor/Liquidator are retired).

**Status:** first pass, 2026-12-19. Nothing here is final; strike out what you don't like and pick from the alternatives.

## The rule
- **Things get names. Game terms stay plain.** Weapons, places, the employer and the ship get names. Health, quota, load and XP keep their plain names, so nobody has to learn a glossary to read the HUD.
- **One theme: corporate euphemism.** The employer is cheerful and polite about horrible things. Weapons are named like office jobs, ranks like a corporate ladder. That's the joke that keeps the horror from getting exhausting.

## The employer
| Name | Why | Alternatives |
| --- | --- | --- |
| **Tallow & Sons** | An old rendering firm (tallow is rendered animal fat) that grew into an interplanetary megacorp. You harvest creatures; they render them. A family name sounds respectable and slightly sinister. | Gladhand Provisions, Merriweather Biologics, Orchard Interplanetary |
| Slogan: **"Rendering the frontier useful."** | | "Your safety is our third priority." (kept as a Quota Board line) |

## Money and work
| Term | Name | Why |
| --- | --- | --- |
| Currency | **credits** | Renamed from "scrip" on 2026-12-20: the user wants common game names and phrases. |
| The night bonus (+50% loot value) | **HAZARD PAY** | Ties the game's title into the core risk-for-reward choice. |
| 3-day quota cycle | **pay period** | |
| Game over | **Terminated** | "Your contract has been terminated." |

## The ship and its stations
| Station | Name |
| --- | --- |
| The ship | **Due Diligence** (T&S Contract Vessel 7) |
| Store terminal | **Requisitions** |
| Sell point | **Intake Chute** |
| Wall screen | **Quota Board** |
| Planet travel | **Nav Table** |
| Instructions | **Notice Board** ("New hire orientation") |
| Land / launch | Launch Lever |

## Planets (the ladder)
| # | Name | Biome | Weapon sold there |
| --- | --- | --- | --- |
| 1 | **Dross** | Scrapyard moon (dross = the waste skimmed off molten metal) | Combat Knife, Service Pistol |
| 2 | **Sallow Mire** | Fungal swamp | |
| 3 | **The Comb** | Hive world | SMG |
| 4 | **Glassreach** | Glass canyons | Sniper Rifle |
| 5 | **Head Office** | The Company core world | Assault Rifle |

## Weapons
Named like office jobs, because to Tallow & Sons killing is just admin.

| Weapon | Type | Damage | Rate | Range | Mag | Weak point | Price | Feel |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **Combat Knife** | Melee | 25 | 110/min | 2.3 m | - | x2.0 (backstab x2.5) | starting | Quiet, deadly from behind or on anything that hasn't noticed you |
| **Service Pistol** | .38 sidearm | 18 | 400/min | 120 m | 12 | x2.5 | 150 | Accurate standing still, loud |
| **SMG** | Submachine gun | 11 | 850/min | 60 m | 30 | x1.5 | ~450 | Sprays, burns ammo, weak at range |
| **Sniper Rifle** | Marksman rifle | 90 | 45/min | 300 m | 5 | x3.0 | ~900 | Finds weak points from very far away |
| **Assault Rifle** | Assault rifle | 24 | 600/min | 150 m | 30 | x2.0 | ~1,600 | Strong everywhere once you learn its recoil |

The SMG, Sniper Rifle and Assault Rifle show in the store as locked previews (with stats), so the ladder is visible from day one. Their numbers are plans, to be tuned when their planets exist.

## Gear
| Item | Name |
| --- | --- |
| Pistol ammo | .38 Rounds |
| Medkit | Patch Kit |
| Flashlight | Helmet Lamp |
| Armour | Plate Vest |
| Boss summon | Brood Lure |
| Bags | Tallow Satchel (start), Field Pack, Hauler Frame |

## Creatures and loot (unchanged)
Scuttler, Rustback, Pipe Lurker, Burrow Mother (boss). Loot: Scuttler Carapace, Rustback Shell, Lurker Gland, Burrow Mother Trophy; "Gilded" for rare variants.

## Ranks (meta progression, by level)
| Level | Rank |
| --- | --- |
| 1 | Temp |
| 3 | Contractor |
| 5 | Associate |
| 8 | Senior Associate |
| 12 | Hazard Partner |
| 20 | Regional Asset |
