# Planet 1, region by region

Everything here is new and **nobody has played it yet**. Go one region at a time and note what feels wrong. The basics (carrying, buggy, store, saving) are in [PLAYTEST-HUNT.md](PLAYTEST-HUNT.md).

## Start

1. Open `E:\Code\Game\HazardPay\My project\Builds\Windows\` and start **`Play-dev.bat`** (20,000 credits, the whole store open, its own save).
2. **Play > Solo**, buy what you want at the terminal, then hold E on the launch lever.
3. Press **F9** for the test menu. The useful buttons here:

| Button | What it does |
|---|---|
| Open every region | All four gates open, no licences needed |
| Go to Bloomfen / The Ribs / Glass Dunes / The Canopy | Puts you there |
| Bring the buggy here | The buggy comes to you |
| This region's animals ahead | One of each animal of the region you are in |
| This region's boss ahead | Its boss, without a lure |
| Lure for this region here | To call the boss the real way (carry it between 18:00 and midnight) |
| Kill what I'm looking at, Fresh carcass at my feet | To get to the cutting quickly |
| Skip to dusk, God mode | Night, and no damage |

`Play.bat` is the real game: 0 credits, regions open one after another.

**For every animal, tell me:** did you see its attack coming? Did you find out how to beat it by yourself? Was it worth the trouble?

## 1. The Flats: the new cutting and the new Kiter

- [ ] The Kiter is **teal and gold** now, with a real model.
- [ ] Kill one, bring it to the cutting table (or use F9: *Fresh carcass at my feet*), and hold E to cut.
- [ ] **Open it:** hold the left mouse button and draw the knife along the row of beads. The hide folds open.
- [ ] **Pull:** grab an organ and pull it out **slowly**. Its strands turn red before they tear. The first tear halves its price; after the second it is only good for fuel.
- [ ] **Leave halfway** with E or Esc: what is out is yours, the rest stays inside for later.
- [ ] Is it fun after the fifth animal? Is the pull too slow, too fast, or right? The green sac is gone.
- [ ] Try it on the animals of the other regions too. Each body opens in its own size and colour.

## 2. Bloomfen (green swamp, giant flowers, glowing pools)

| Animal | What it does | How to beat it |
|---|---|---|
| **Bellows** | Hides in a pool with only its eyes out and feels your steps. Its boom throws you backwards. | Go slowly. Hit the throat while it swells: the boom fizzles and it lies belly up. |
| **Stilt** | Five metres tall, sees very far, kicks hard. | It can't see straight down. Get between its legs and stab a glowing knee; it folds up. |
| **Old Island** (boss) | One of the little islands you walked past stands up. | Let its slam miss: it lies down. Climb on and cut the roots of its four flowers. Jump off when it shakes. |

- [ ] Can you **climb and stay on** Old Island, also while it moves? This is the riskiest part of the region.
- [ ] Do the pools look like something can hide in them?

## 3. The Ribs (orange canyons, rock arches)

| Animal | What it does | How to beat it |
|---|---|---|
| **Shellback** | Climbs a slope, curls up and rolls down at you. | Step aside so it hits rock: it lies on its back for 4 seconds, soft side up. |
| **Echo Hound** | Blind, in packs of three. One calls, and a ring runs out over the ground. | Stand still against rock when the ring passes, and you aren't there. |
| **Landslide** (boss) | A Shellback as wide as the canyon. Rolls at the loudest thing. | Make noise so it rolls into an arch or column. Each crash breaks one of its five plates. |

- [ ] Is the hounds' ring clear enough to understand?
- [ ] Buy the **Sniper Rifle** and **Quiet Boots** (both open after Landslide in the real game). Right mouse is the scope, the wheel zooms.

## 4. Glass Dunes (blue and white, very far views)

| Animal | What it does | How to beat it |
|---|---|---|
| **Prism Eel** | Swims under the sand and bursts out under your feet. | Walk softly, step off the glowing spot, hit it while it lies on the sand. Or get out and let the buggy idle as bait. |
| **Mirage Stag** | You see a whole herd. Only one is real. | The real one has a shadow. Take it from far away with the sniper. |
| **Sun Eel** (boss) | Circles the running buggy, or you, and leaves glass behind it. | It can't dive through glass. Keep it circling until it traps itself, then hit the bright spots. |

- [ ] Can you tell the real stag from its shadow, also from far away?
- [ ] Does the Sun Eel trap itself often enough?

## 5. The Canopy (violet mushroom forest)

The air hurts here. Buy the **Gas Mask** first (and the **Assault Rifle**).

| Animal | What it does | How to beat it |
|---|---|---|
| **Mocker** | Repeats your shots and steps from somewhere else, then attacks from behind. | A sound from where nobody is = your target. While its fan is open it is deaf. |
| **Dropper** | Hangs high up on a thread, comes to your light and falls on you. | Glowing spores fall first: look up and step back. |
| **Walking Tree** (boss) | The trunks you walk between are its legs. | When a stamp hits nobody it kneels: break the glowing knee. Four knees, then the heart. |

- [ ] Without the mask, is it clear why you are losing health?
- [ ] Does the game run smoothly here? It is the fullest region.
- [ ] Bring the Walking Tree's body home and launch: the shift report says **PLANET 1 COMPLETE**, and you can keep playing.

## Then once for real

With `Play.bat`, from 0 credits: is it clear what to do next, and does each new region feel earned?

## Known gaps

- No new sounds yet: the new animals use sounds that were already there. Sound is the last step.
- Only the Kiter is a finished model. The others are built from simple shapes in code.
- All health, damage and price numbers of Regions 2 to 5 are first guesses.
- Co-op in the new regions has never been tried.
