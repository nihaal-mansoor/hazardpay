# Hazard Pay: the hunting game (plan, 2026-12-20)

The game is about **hunting**. Lethal Company's loop (go in, grab scrap, bring it back) is gone. The crew lands, the clock starts, and the only income is what the crew kills, skins and hauls back. The horror layer is removed: this is a hunting game in a strange, beautiful alien world.

The physics, interactions and creature AI are the experience. Everything else serves them.

Status: **PLANNING. Nothing is built until the user says so.** User decisions are marked **(decided)**; everything else is Claude's proposal awaiting approval.

**Core rule (decided): everything in the game should feel EARNED.** See section 2b.

**Visual version with the Stalker, loot rarity and the decision form: [HUNTING-PLAN.html](HUNTING-PLAN.html).**

---

## 1. Decisions so far

- **Hunting only** (decided). No scrap, salvage, lockers or plant loot. Creature parts are the only income.
- **No horror** (decided). Tallow Rot, the defaced mascot, dead crews and the story vignettes come out. Mr. Wick stays as a cheerful mascot.
- **Style A: Moebius + Scavengers Reign** (decided). Flat colour, clean ink lines, strange and beautiful alien nature.
  - Nature: organic curves, cool pastels and saturated colours (teal, violet, coral, pale yellow).
  - Company (ship, crew, buggy, tools, Mr. Wick): boxy, mid-century and warm (the TVA palette).
  - Every object follows one of the two.
- **Planets stay** (decided). Each planet has **5 regions**, and planet 1 is built first.
- **The 3-day quota, day/night and left behind = death all stay** (decided). The clock starts the moment the ship lands.
- **Regions open one by one** (decided). You finish one region to reach the next.
- **Buggy** (decided):
  - It needs fuel, so the crew can be stranded.
  - Creatures can damage it.
  - It must not be a weapon.
  - It drives heavy and planted, never floaty.
- **Region loop** (decided): small creatures → parts → craft a lure → carry the lure around the region → the region boss comes.
- **Skinning minigame** (decided): precision cuts with the knife. A sloppy job gives less value or none. It must feel simple and tense, never a chore.
- **Vat mixing** (decided): combine parts into products (Schedule I style).
- **The Chameleon** (decided).
- **Creatures** (decided): imaginative designs, no plain bugs. Each has its own movement, senses and aggro, and the AI should feel "scary good" and unpredictable.

---

## 2. The loop, at four time scales

Good loops nest: a short loop inside a longer one, inside a longer one (the GDC "Turducken" method). Each layer should end with a reward that also starts the next layer.

| Scale | Loop | The reward that pulls you on |
|---|---|---|
| **30 seconds** | Read the wind → stalk → shoot the right spot → skin | The cut grade, and sometimes a **rare part** found inside |
| **One day (12 min + night)** | Drive out → hunt → fill the buggy bed → get back before night (or push your luck) | The sale, and the quota bar moving |
| **One run (3-day cycles)** | Meet the quota → craft the lure → kill the region boss → open the next region (richer, farther, harder) | A new region, new creatures, a better weapon |
| **Forever (meta)** | XP, the **Field Guide** (species and variants found), the **Recipe Book**, the **Record Wall** (biggest catch per species) | Collection and bragging rights |

### What developers do to make loops addictive, applied here

1. **Variable rewards.** A fixed reward gets boring; a chance of something better keeps you going.
   - Every carcass has a small chance of a **rare part** (a pearl in a Kiter's bladder), revealed only when you cut.
   - Every creature has a **size roll**, and a big one is a new record.
   - Both happen at the moment of the cut, so the skinning minigame becomes the slot-machine pull. This is Monster Hunter's carve.
2. **Competence: mastery you can see.** Players stay when they feel themselves getting better (self-determination theory: competence, autonomy, relatedness predict enjoyment and replay).
   - Each creature has one main sense and readable warning signs.
   - Clean shots and clean cuts pay more, so skill shows on the sale screen.
3. **Autonomy: real choices.** Which region, sell or craft, approach from downwind or go loud, push into the night or go home.
4. **Relatedness: the crew needs each other.**
   - Roles: driver, gunner on the bed, skinner, guard, lure carrier.
   - Shared XP, two-person boss trophies, stories the crew retells.
5. **Push your luck.** The best moments are "one more before night". Fuel, the buggy's health, the clock and a full bed are four meters you gamble against.
6. **Goal gradient.** People try harder as a goal gets closer.
   - Always show how close you are: the quota bar, lure ingredients 3/4, the next region's licence.
   - A near miss ("40 short") makes the next day feel urgent.
7. **Juice.** Every hit, cut and sale gets strong, immediate feedback: a camera punch, particles, a grade stamp. Sound comes in the sound pass.
8. **Collection.** The Field Guide, Recipe Book and Record Wall give long-term goals that never block play.
9. **Emergent stories from the AI.** Creatures that live their own lives (Rain World) make every hunt different. Players come back for the story they haven't had yet.
10. **What we will NOT do:** daily login rewards, timers outside play, loot boxes, or anything that punishes not playing. All pressure stays inside a session.

---

## 2b. Earned, not given (proposal for the user's rule)

A reward feels earned when the player can name the deed that got it: "we got the sniper because we killed the Bull Kiter at night". Rules:

1. **Nothing free.** Every run starts with 0 credits and a knife. The test setting `PlaytestStartCredits` (500) goes back to 0.
2. **Unlocks come from deeds, not the calendar.** Today the store opens by cycle number. Instead, each unlock has a named feat, shown in the store as "Unlocked: first night survived". For example:
   - flares after your first night survived;
   - the next lure recipe after that region's boss;
   - a weapon after a region boss.
3. **Skill multiplies luck; luck never replaces skill.**
   - Rare parts and record sizes are random, but the odds rise with a clean shot and a Pristine cut, and with older or bigger creatures you had to find.
   - A sloppy hunt can't win the jackpot.
4. **Pay follows risk.** Night pays more than day, far regions more than near ones, a clean kill more than a messy one. There is no pay just for showing up.
5. **Danger is real.** Losses stick: left behind = death, a lost buggy has to be replaced, roadkill is worthless. Without real loss, nothing feels earned.
6. **Proof you can see.**
   - Boss trophies on the ship wall.
   - The Record Wall with the hunter's name.
   - Field Guide entries that need a real kill by your crew (they can't be bought).
   - Suit badges and job titles for deeds.
7. **Unlocks are a moment.** When the licence arrives, Mr. Wick reads it over the PA, the new item lights up in the store with the reason, and the trophy is mounted. Never a silent menu change.
8. **The buggy is earned too (proposal).** Region 1 is close enough to the ship to hunt on foot. The company issues the buggy after the crew proves itself, either by meeting the first quota or by killing the Region 1 boss. Fuel and repairs always cost credits.
9. **No pity gifts.** No catch-up handouts, no free revives mid-day, no rubber-banding. If the crew struggles, the help is information (the Field Guide teaches the creature), not free stuff.

---

## 3. The planet: five regions

- **Layout:** one big map, about 1.2 × 1.2 km. The ship lands at a hub on the edge of Region 1. The regions chain outward, so each new region is **farther** from the ship: more fuel, more time, more risk, more reward.
- **The buggy is how you get around.** Walking is for the final stalk.
- **Night:** worth more and more dangerous; predators hunt. The ship still launches at 04:00, and anyone left behind dies and loses everything they carried.

### Unlocking the next region (proposal: the Survey Licence)

1. Kill the region boss and bring its trophy aboard (two carriers, as now).
2. Tallow & Sons issues the next region's **Survey Licence**.
3. The next morning the way opens in a way that fits the border: a bridge is air-dropped over the gorge, a rockfall is blasted, or a gate lifts.
4. The licence also unlocks the next region's lure recipe.
5. Because each quota is 1.9× the last, later quotas can only be met in deeper regions. That pushes the crew outward without forcing them.

### Planet 1 region sketches (names and creatures are placeholders)

Real designs come as design sheets and Blender renders for approval.

| # | Region | Look | Creatures (sketch) |
|---|---|---|---|
| 1 | **The Flats** | Pastel grass sea, wind, tall stone fins | **Kiters** (herds of grazers held up by gas bladders; they drift off when spooked), **the Chameleon** (ambush predator) |
| 2 | **Bloomfen** | Shallow glowing swamp, giant flowers | **Bellows** (sits underwater with only its eyes showing; its boom knocks you back) |
| 3 | **The Ribs** | Canyons and huge rock arches | **Shellbacks** (roll down slopes at you; flip them over) |
| 4 | **Glass Dunes** | Sand and glass, heat shimmer | **Prism Eels** (swim through sand and hunt by vibration: walk slowly) |
| 5 | **The Canopy** | Giant fungus forest, spores | Tree-top hunters (to design) |

Each region has 2–3 small species, a food chain between them, and one boss.

---

## 4. The buggy

**The feel: heavy and planted.** These are the standard techniques:

- **Physics:** a single rigidbody of about 1,400 kg with a low centre of mass. Each of the four wheels casts a sphere down and pushes back as a spring with a strong damper.
  - Weight transfer comes from the springs: the nose dips when braking and the body rolls in turns.
  - An anti-roll bar stops tipping.
- **Grip:** tyre grip comes from sideways slip, so the buggy grips and then slides predictably. A handbrake lets you slide on purpose.
  - Engine force falls off near top speed, and there is rolling resistance and air drag.
- **Extra gravity in the air** (about 1.5×) so it never floats over bumps. It lands with a thump and a camera dip.
- **The driver's view:** the camera follows the chassis with a small lag. Bumps come through as head movement, scaled by the shake setting. FOV widens slightly with speed, and dust comes off the wheels.
- **Speed:** top speed about 18 m/s on flat ground, slower uphill. Steering narrows as speed rises.

**Fuel (stranding):**
- A full tank gives about 5 minutes of driving, and idling uses a little.
- Refuel at the ship's pump (costs credits) or carry a **jerry can** (store item, two-handed) out to it.
- Proposal: the vat can render low-grade parts into fuel, so the company literally runs on what you kill.
- When the tank runs empty the engine dies and the buggy rolls to a stop. You walk or carry fuel out.

**Damage (so it isn't a weapon):**
- **Roadkill ruins every part (value 0).** Hitting a creature costs the buggy health in proportion to the speed and the creature's weight.
- Big creatures stop it dead or push it over.
- The engine is **loud**: it attracts creatures, and some species attack the buggy.
- Below 30% health it smokes and loses top speed. At 0 it is wrecked and won't drive.
- Repair kit (store item, hold E) or repair at the ship.
- **Flipped:** two crew hold E to push it upright. Solo, a slower winch.

**The ship:**
- The buggy drives up the cargo ramp into the hold.
- If it isn't aboard at launch it is lost, and a replacement is deducted from your credits the next day (amount to be set in the economy pass).

**Co-op:**
- The driver's machine controls the buggy, so steering feels instant.
- Passengers sit in the seats or **stand on the bed and shoot** (gunner).
- Seats are first come, first served. E gets in and out.

---

## 5. Creatures: the brain

One shared brain, with each species adding its own moves.

- **Senses.** Each species has one **main sense**, plus weak versions of the others.
  - The senses: sight (light, movement, crouching), hearing (the existing `Noise`), **smell carried by the wind**, ground vibration, heat.
  - The main sense shows in the body: huge ears, no eyes, a flaring nose.
- **Wind.** One wind direction per day, shown by grass, dust and spores. Scent travels downwind, so approaching from downwind is the oldest hunting rule there is, and players learn it in one death.
- **Needs and choice.** Hunger, fear, territory, curiosity and rest are scored every few seconds, and the creature does one of the best options with some randomness. The result is unpredictable but never random nonsense.
- **Memory.** A creature remembers where it was hurt, who hurt it and where the buggy was. Survivors become warier, which ties into "the one that got away".
- **Herds and packs.** They warn each other with alarm calls. Herds stampede as one; packs flank.
- **Food chain.** Predators hunt grazers and scavengers come to carcasses, including yours: leave a kill too long and something eats your parts. The world moves without you.
- **Fairness rule.** Every surprise is preceded by a warning the player *could* have noticed (a sound, a posture, grass moving). That is the difference between "scary good" and cheap.
- **Physics.** Creatures have mass:
  - they flinch and stagger where they're hit;
  - big ones shove the buggy;
  - carcasses can be dragged;
  - limbs react to the ground (the existing IK rig).

---

## 6. Skinning (the 30-second payoff)

1. Hold E on a carcass. The camera locks to it in a close view (you are exposed; the crew guards).
2. Two to four **cut lines** show as dotted guides (limbs, head, back). Drag the knife along each line: staying on it gives a cleaner part, and drifting off tears it.
3. Each creature has **one risky spot** (a gland or bile sac). Cut it and that part is ruined.
4. Each cut lifts a part off the body as its own piece. Rare parts are revealed here.
5. **Where you shot it matters:** damage to a part's area lowers that part's grade before you even cut. A headshot is an easy kill but ruins the head trophy.
6. **Grades:** Pristine ×1.5 · Clean ×1 · Rough ×0.5 · Ruined ×0. Each grade appears as a stamp with a punch.
7. **Length:** about 5–8 seconds per creature, with no timer. The pressure comes from the world. A better knife cuts faster.

---

## 7. The vat and the lure

- **The vat (aboard):** drop in 2–3 parts and get a product worth several times their value, a **lure**, or (proposal) fuel.
- **Recipes:** hidden. The Recipe Book fills in as you discover them, and a failed mix gives sludge (a small loss, a funny moment).
- **The lure:**
  - Made from that region's parts.
  - **Two-handed**, so the carrier can't shoot.
  - Carrying it lays a scent trail and fills a **heat meter** while you walk through the region.
  - It also draws small creatures, so the crew escorts the carrier.
  - When the meter is full the boss arrives.
- **Boss window:** dusk to midnight, as decided earlier.

---

## 8. Build order: a vertical slice of Region 1

Two tracks run side by side: code with placeholder models, and art with approvals before import.

| Step | Code track | Art track (renders shown before import) |
|---|---|---|
| 1 | **Buggy**: heavy physics, fuel, damage, roadkill, ramp into the hold, seats | Style sheet: Moebius + Scavengers Reign palette and rules, one Flats mood render |
| 2 | **Map shell**: the 1.2 km map, Region 1 built, gates to 2–5, ship hub. Scrap, plant and horror switched off | Kiter + Chameleon + boss design sheets |
| 3 | **Creature brain v2**: senses, wind, needs, memory, herds, food chain, tells, test bots | Creature models + rigs |
| 4 | **Region 1 creatures**: Kiters, Chameleon, boss | The Flats terrain and plant kit |
| 5 | **Skinning** + grades + rare parts + size records | Buggy model (company style) |
| 6 | **Vat + lure + boss fight + Survey Licence** | Vat, lure and Record Wall models |
| 7 | **Economy rebalance** (hunting-only quota), Field Guide, playtest logs | Effects pass |

Then the user's playtest of Region 1. Regions 2–5 follow the same recipe. Sound comes last, as before.

---

## 9. Open questions for the user

1. The **Survey Licence** as the region gate (section 3)?
2. **Fuel from the vat** (section 4)?
3. Region names and the planet name: placeholders until you approve them (`docs/NAMES.md`).
4. **Weapons:** they used to unlock one per planet. Should planet 1's regions unlock them instead (knife → pistol → SMG → sniper → assault rifle), with later planets bringing upgrades?
5. **Earned (section 2b):** should store unlocks move from the calendar (cycle number) to deeds? Should the buggy be earned (after the first quota, or after the Region 1 boss)?

---

## Sources

- [GDC Vault: the "Turducken" method (nested compulsion loops)](https://gdcvault.com/play/1014958/The-Turducken-Method-of-Game)
- [Wikipedia: Compulsion loop](https://en.wikipedia.org/wiki/Compulsion_loop)
- [GameAnalytics: the compulsion loop explained](https://www.gameanalytics.com/blog/the-compulsion-loop-explained)
- [gamedesign.gg: Compulsion loop](https://gamedesign.gg/glossary/compulsion-loop/)
- [Ryan, Rigby & Przybylski (2006): the motivational pull of video games](https://link.springer.com/content/pdf/10.1007%2Fs11031-006-9051-8.pdf)
- [SDT and HCI games research (2024)](https://arxiv.org/html/2405.12639v1)
- [GameDev.net: arcade car physics thread](https://gamedev.net/forums/topic/699625-arcade-car-physics/5395521/)
- [Godot forum: raycast car suspension](https://forum.godotengine.org/t/raycast-car-suspension/38896)
