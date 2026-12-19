# Dross: creature, character and prop design sheets

**Status:** first pass, 2026-12-19. Built in code (low-poly, flat-shaded, cel-shaded with ink outlines), animated procedurally (no animator, no animation files). Code: `Creatures/CreatureModels.cs` (the bodies), `Creatures/CreatureRig.cs` (the movement), `World/CrewModel.cs` (the contractor), `World/PropKit.cs` (props).

## Rules for every creature
- **Silhouette first:** each creature must be recognisable as a black shape in fog. Fodder is low and wide, the tank is a dome, the ambusher is a long line, the boss is a mound.
- **The weak point is part of the anatomy,** not a sticker: a soft sac, a throat seam, a mouth. It's hidden (dull, shrunk) until the creature commits to an attack, then it opens and glows **cyan**. Exception: the boss's egg sacs glow **orange** all the time.
- **Tells are body language:** every attack starts with a pose you can read from 20 m away (rear up, lower head, coil).
- **Eyes glow amber** (red for the boss and frenzied variants). Gilded variants are gold all over.
- **Dross palette:** rust, oxidised teal, oil black, bone. The creatures eat scrap, so their shells look like corroded metal.

---

## Scuttler (fodder, packs)
*"A rust tick the size of a dog. They come in sixes."*
- **Shape:** flat, wide oval body of three overlapping carapace plates; small head with two hooked mandibles; **six thin legs** with high knees, splayed out like a spider's.
- **Colours:** rust-orange plates, dark brown underside, near-black legs, amber eyes.
- **Weak point:** a soft belly sac under the head (cyan), visible when it rears up.
- **Moves:** fast skitter (alternating tripod gait), body bobs, mandibles twitch.
- **Tell (lunge):** front rears up, front legs lift, mandibles spread wide.
- **Death:** flips onto its back, legs curl in.
- **Loot:** Scuttler Carapace.

## Rustback (tank)
*"It eats scrap metal, and it wears what it eats."*
- **Shape:** big low quadruped under a **domed shell of overlapping rusty plates** with teal verdigris patches; short thick legs; low head behind a blunt **ram plate**.
- **Colours:** rust-brown shell, teal oxidation, dark grey-brown body, amber eyes.
- **Armour:** the ram plate and the shell (hits there say ARMOUR).
- **Weak point:** a glowing throat seam under the ram plate, opened when it rears to charge.
- **Moves:** slow, heavy walk (diagonal legs together), head sways.
- **Tell (charge):** head drops, front leg scrapes the ground, body shakes.
- **Death:** rolls onto its side.
- **Loot:** Rustback Shell.

## Pipe Lurker (ambusher, night only)
*"You hear it in the pipes before you see it."*
- **Shape:** long, segmented eel body (six segments, tapering to the tail), a **round lamprey mouth** ringed with teeth, two pairs of small hooked claws behind the head.
- **Colours:** oil-black and dark green, pale belly, faint green glands along the sides (the loot).
- **Weak point:** the inside of its mouth (cyan) when it opens to strike.
- **Moves:** slithers in an S-wave; the body follows the head.
- **Ambush:** buried in the ground, only the head ring showing.
- **Tell (grab):** rears its head high, mouth opens, hiss.
- **Loot:** Lurker Gland.

## Burrow Mother (boss)
*"The ground is her back."*
- **Shape:** a huge armoured **mound**; two massive shovel-claws at the front; an eyeless head with a wide jaw; three **orange egg sacs** in a crown on her back; a fringe of stubby legs.
- **Colours:** dark red-brown plates, bone-white claws, glowing orange sacs, red eye-pits.
- **Weak points:** the three egg sacs (destructible, always lit). When all burst, her armour cracks.
- **Moves:** lumbers, claws dig in alternately.
- **Tell (slam):** both claws rise high.
- **Loot:** Burrow Mother Trophy (two-handed).

---

## The contractor (the player and co-op crewmates)
- **Shape:** chunky hazard suit, big boots, chest rig with pouches, a backpack with a canister, a rounded helmet with a dark visor and a small lamp.
- **Colours:** faded ochre suit, dark grey rig, Tallow & Sons orange shoulder patches, crew number on the back.
- **In single player:** previous crews' bodies lie around Dross (environmental storytelling: they missed the launch). In co-op, the same model is your friend.

## Dross props (first world)
| Prop | Why it's there |
| --- | --- |
| Tallow & Sons supply pods | Dropped cargo with the logo: the employer is everywhere |
| Rendering vats and tanks | What happens to what you sell |
| Creature skeletons (ribcages, skulls) | The food chain, and landmarks |
| Wrecked contractor ship | The previous crew; a big landmark |
| Floodlight towers | Light pools at night, navigation |
| Hazard signs and barriers | Corporate warnings in a place nobody follows them |
| Cable spools, drills, fuel tanks | Industrial clutter |

## The ship: Due Diligence
*"A Tallow & Sons contract hauler: cheap, sturdy, and older than the contract."*
- **Outside:** a boxy hull with a raised roof spine and chamfered edges, a cockpit brow with four window panes over the door, stub wings with red and green running lights, two engine pods at the back with dull orange nozzles, hydraulic landing legs with foot pads, an orange company band, the name painted on both sides, a Tallow & Sons logo plate and a CAUTION plate by the door.
- **Inside:** wall ribs and ceiling beams, two warm ceiling lights, a dark centre walkway with grate seams, the stations (Quota Board screen, Requisitions console with keyboard and screen, Intake Chute hopper, Launch Lever, Nav Table hologram, Shift Clock), a painted CARGO HOLD stencil, a cargo net, fold-up jump seats, crew lockers, a company poster, the notice board as a pinned sheet.
- Collision is unchanged from the prototype box, so the no-stuck rules and station positions still hold.

## Siphon (thief) — added in step 2
*"It doesn't want to fight you. It wants your bag."*
- **Shape:** lanky and long-legged, a slim violet-grey body with a pale belly, a crest of bristles, a long snout, big ears, a bushy tail, and a **throat pouch**.
- **Rule:** goes for loot: your bag if you're carrying any, an open carcass, or anything dropped. It snatches one thing and runs for its burrow (about 40 m away). Kill it and it drops everything; let it get away and the loot is gone. Without loot to take, it keeps its distance.
- **Weak point:** the pouch, which glows gold while it's full.
- 30 health (one knife hit and a bit, or two pistol shots), fast (7.2 m/s, just under your sprint), harmless.
- **Lives at:** the Container Yard and the Wreck by day, the Rendering Plant at night, and one roams the open ground.
