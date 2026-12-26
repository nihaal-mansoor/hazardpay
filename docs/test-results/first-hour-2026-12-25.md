# The first hunt after the first playtest (2026-12-24 / 25)

What went wrong in the user's first playtest, what it is now, and how it was checked. "Real keys" means the test walks, drives and clicks with the game's own keyboard and mouse input, as a player does. Command: `LoopCommands.Run` (and `Table 9`, `Bed 12`, `Beside`, `Falls 300`, `Parking`, `Aim`, `RunInto`, `Push`, `DayEnd`, `LastMinute`, `FirstPay`, `PayDay`, `Hold 12`, `Hunt 5`).

## The complaints

| First playtest | Now (measured with real keys) |
|---|---|
| Had to walk far to find animals | A herd grazes in sight of the ramp at every landing, 43 to 63 m away: 8 to 12 s on foot |
| Carrying the body back took ages | The buggy is there from the first landing. Ramp to wheel 1.1 s, 46 to 69 m out in 8 to 11 s, body into the bed 2.6 to 3.3 s, home in 14 to 16 s |
| The body glitched and would not lie on the table | One press of E lays it down: 9 of 9 bodies of three species. It does not move afterwards (0.0 cm in 2 s) |
| No cut marks to be seen | The line is always drawn on the animal. A cut with the mouse takes 3.5 s |
| Too much blood | A few small drops and one small pool |
| (asked in chat) "How do I cut them up?" | The objective line tells the next step, 11 steps from the first animal to the first sale |

From the foot of the ramp to money for the first animal: about 1 minute 15, plus the kill.

## Found only by playing it with real keys, and fixed

- One press of E loaded the body **and** put the player in the driver's seat.
- The body could not be loaded from the cab or the hood; the prompt vanished when the buggy rolled 25 cm.
- A lamp post in front of the parking pad, and plants, stopped the buggy dead. Small animals did too, and could wreck it within seconds.
- Brushing a dune cost 12% of the hull; one Chameleon could chew off half of it on a single trip.
- Getting out while rolling let the buggy drift away. It now brakes by itself.
- A careful, crouched approach was worse than charging: a stab to the front only wounded the animal. Now one stab kills if it hasn't noticed you.
- The buggy had no headlights although the Stalker already reacted to them.
- The spokes of its wheels, and the cutting table's edges, flickered (faces in one plane).
- The landing at 05:00 was darker than midnight: the first kill, a few metres away, could hardly be seen.
- In co-op a crewmate's game sometimes missed that a body lay on the table, so they could not cut it or lift it off.
- **Bodies and items left in Bloomfen fell out of the world** as soon as everybody and the buggy was more than 160 m away (the ground there switched itself off). Two trips for one hunt would have lost the second load.
- An animal coming straight at the parked buggy stood at its bumper for ever, so a contractor could hide behind it. It now walks round.
- With the crosshair right on a body that had fallen against the buggy, the prompt said "Buggy" and E climbed in. What you look at now wins.
- A lamp post or a plant hid a body you could plainly see beside it, and the prompt came and went at the edge of reach.
- About 1 dead Kiter in 20 came to rest standing on its own legs. Now 306 of 306 lie down.
- **Parking a step off the painted pad lost the buggy, the bodies on it and 150 credits, without a warning.** Touching the paint now counts, and the lever, a hint when you get out and the 03:00 announcement all warn you.
- The prompt never showed its detail line, so nobody could know that a tap gets into a loaded buggy or lifts a body off the table again. It now does, and things you can't use say why ("Full tank, no dents").
- The guide skipped "a buggy waits by the ramp" when the herd stood close.

At the end of the day (three launches with the lever, then a lost run):

- **A long-legged body that came home in the buggy did not count as aboard**, because the game looked at its feet, which were under the floor. It was missing from the save and would have been gone after the next launch.
- A body put down in the hold with one leg in front of the chute was sold whole, for about a third of what cutting it brings. Now its middle has to be there.
- The messages after a landing ran out while the landing was still being shown, so nobody read that a buggy was waiting or what the lost one had cost. They now wait.
- The shift report did not say that the buggy was left behind, and its red, green and amber lines were all white.
- "New Contract" after a lost run led to the title screen. It now starts one.
- In the store, messages were written over the note line, and the 12 tools of a later run would have run into it.
- An old poster showed through a gap in the Record Wall.
- **What was sold or bought in orbit was lost when you quit from there.** Leaving from orbit now saves.
- **Pay day only counted credits:** a run ended with enough unsold organs and bodies in the hold to pay for it. The hold now covers what is missing, the cheapest first, and the lever warns when even that is not enough.
- The Quota Board aboard always said "in the hold 0". It now counts organs and bodies.
- Dying told you the price of the re-issue twice, in different words.
- On the marked line of the store and of the benefit cards, one word could not be read (light grey on light grey).

When 04:00 comes while you are busy (out in the buggy, a body in your arms, halfway through a cut, in the store, dead):

- **Being left behind counted as "You survived a night shift!"** and opened flares and glow sticks. Now somebody has to be home alive.
- The report never said that you were left behind, only that a replacement was paid for.
- A cut that was still open stayed on top of the launch; the view now closes and the body stays on the table. The store closes too, so the report comes first.
- The messages after a launch were shown behind the report, where nobody could read them. They now come after it, without the lines the report has already told you.

## Knife hunts from the foot of the ramp

| Approach | Kills | Average time | Stabs |
|---|---|---|---|
| Walks straight up | 5 of 5 | 46 s | 1 to 4 |
| Crouches | 5 of 5 | 42 s | 1 each |
| Crouches in from downwind | 3 of 3 (then stopped) | 19, 25 and 75 s | 1 each |

## Checks

The user took over the testing on 2026-12-25 at 06:05, so the last full run was stopped after 14 of 18 suites: 291 checks passed, 4 failed. **The build of 06:06 has not been started by anyone.**

Open failures:

| Test | What happened | State |
|---|---|---|
| Systems, "Hook" (2 lines, one cause) | The tow rope snapped after 14 of 18 m with a body behind the buggy | Not looked into. Passed at 02:36 |
| NewItem, "Rails haul" | In one of three tries only 1 of 5 bodies thrown loosely onto the bed was strapped down (4 expected) | Not looked into. Passed at 02:36. Loading with E straps every body, and that passed |
| Save, "Fail" | The run went on although it was 1 credit short on the last day | Probably the test: bodies from earlier tests are still aboard, and pay day now sells them. It needs an empty hold (`Carcass.DestroyAll(); ShipStock.Clear();`). Not confirmed |

Not run on the final code: Region 1 (only partly), Brain, the AI suite, the Stalker, co-op with two copies (last: 91 passed, 0 failed, with the 01:22 build), the smoke test of a build (last: the 01:01 build), and `Table`, `Bed`, `Beside`, `Falls`, `Aim`, `Push`, `RunInto`, `Hunt`, `Hold` (all passed earlier the same night).

Never tried: two people over the internet, and 3 or 4 players.

