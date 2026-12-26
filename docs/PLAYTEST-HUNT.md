# Playtest guide: the hunting game

Play solo first, then with a friend. Tick the boxes as you go and note anything odd.

**The rest of Planet 1 (Regions 2 to 5, their animals and bosses, the new cutting) has its own list: [PLAYTEST-PLANET1.md](PLAYTEST-PLANET1.md).** This file covers the basics.

## Start

Folder: `E:\Code\Game\HazardPay\My project\Builds\Windows\`

| File | What it is |
|---|---|
| `Play.bat` | The real game. No test menu. You start with 0 credits. |
| `Play-dev.bat` | Same game with the **F9 test menu**, 20,000 credits and the whole store open from the start. It keeps its own save and hunt records, so cheating never touches your real run. (Only your settings are shared.) |

In the main menu: **Play**, then **Solo** (or **Continue**). Arrows or mouse to move, Enter to confirm.

**Pick Solo, not Continue**, and press Enter once more when it asks to replace the saved run: older runs were made on the old map.

**Suggestion:** do one honest day with `Play.bat` first. Then use `Play-dev.bat` for the rest of this list.

**New since your first playtest (2026-12-24), please check these first:**
- [ ] The line at the **top left tells you the next step**, from the first animal to the first sale. (Before, it only said "Meet the quota".)
- [ ] The **buggy is on the painted pad from the first landing**, with a full tank.
- [ ] A **herd grazes in sight of the ramp** at every landing. On the first morning the wind is in your favour.
- [ ] **One stab kills** an animal that hasn't noticed you, or that you creep up on crouched (C), or that you hit from behind. A stab to the face only wounds it.
- [ ] With a body in your arms, look at the buggy (any side), the cutting table or the chute: **one press of E** puts it there. No balancing.
- [ ] The buggy **pushes small animals and soft plants aside** and has **headlights** from dusk to dawn.
- [ ] Far less blood, and the first minute after landing is no longer dark.
- [ ] The **shift report** after a launch tells you if you or the buggy were left behind and what the weather will be at the next landing.
- [ ] On **pay day**, unsold organs and bodies aboard cover what your credits don't. The launch lever warns you if even that is not enough.
- [ ] After a lost run, **New Contract** starts the next one at once. **Main Menu** is now its own entry, also in the Esc menu.

## Controls

| Key | Action |
|---|---|
| W A S D, mouse | Move, look |
| Shift / C / Space | Sprint / crouch / jump |
| Left mouse | Attack, shoot, throw the selected flare |
| E | Everything in the world. Tap, or hold when the prompt says "Hold E" |
| G | Drop. Carrying a body: tap to put down, hold and release to throw |
| 1-4, mouse wheel, X | Pick a quick slot, X = the last one |
| R / Q / V / F | Reload / heal (needs a medkit) / kick / flashlight (needs one) |
| Tab | Inventory. Q and E switch between Map, Item and Files |
| Esc | Pause menu (it has **Unstuck**) |
| `[` `]` | Mouse sensitivity |
| B or middle mouse, hold Z, hold Left Alt, T | Co-op: ping, quick chat, crew panel, push to talk |

## The F9 test menu (Play-dev only)

F9 opens it once a run has started; F9 or Esc closes it. You can't move while it's open. Only the host has it.

- **Money and time:** +500 credits, pay the quota, skip to dusk, skip to 35 s before launch.
- **Gear:** buggy, refuel and repair, crossbow and bolts, flares, hand sled.
- **Creatures:** Kiter herd, Chameleon or Bull Kiter 30 m ahead; kill what you're aiming at.
- **Carcass and organs:** carcass at your feet, Legendary organ in the next cut, 6 organs into ship stock, a lure.
- **Map:** open every region; go to the ship or any region; bring the buggy.
- **Any region:** its animals ahead, its boss ahead, its lure.
- **Stalker:** summon, set its stage (0-3).
- **God mode.**

Also F5 (next time of day), F6 (+100 credits toward the quota), F7 (god mode), F8 (rare creature), F10 (art style).

## The loop

Land by holding E on the **launch lever**. A day is 12 minutes: dusk at about 6 minutes, night at about 7, and the ship leaves at 04:00. **Anyone outside then dies and loses what they carry.** Pay day is after 3 days: the quota (250 the first time) is taken out of your credits, and what is left is yours. If they don't cover it, organs and bodies aboard are sold until they do, the cheapest first. **If that isn't enough either, the run is over.** So money you spend before pay day is money you still have to earn back.

### 1. Stalk a Kiter herd (wind)
- [ ] Find a herd of 5 to 9. The drifting dust shows the wind. Approach so it blows **from the animals toward you**, crouched (C).
- Expect: upwind they smell you early; downwind and crouched you get within reach of the knife. One lookout lifts its neck now and then. A startled herd flees downwind.
- F9: *Kiter herd 30 m ahead*.

### 2. Kill
- [ ] Knife one: a single stab if it hasn't recognised you or from behind, otherwise three. You can outrun a fleeing one.
- Expect: a wounded Kiter inflates its bladder and floats off for 10 to 20 s; hitting the bladder kills it and ruins that organ.
- F9: *Kill what I'm looking at* (skips the fight).

### 3. Carry
- [ ] Hold E on a body to pick it up (very heavy ones: drag). Take it to the buggy or walk it home.
- Expect: slower, no weapon, no flashlight, no sprint. E puts it down, or straight onto the buggy, the table or into the chute when you stand at one (the prompt says which). G always puts it on the ground; hold G to throw.
- F9: *Fresh carcass at my feet*.

### 4. Hand sled
- [ ] Buy it (60) at **Requisitions** (E on the terminal in the ship). It appears by the ramp. Drop bodies on the deck, hold E on the handle to **pull**, E or G to let go.
- Expect: two small bodies fit; slower when loaded; slides back on steep slopes. Left outside at launch, it's lost.
- [ ] **Pull it up the ramp and through the ship.** Also carry a body through the ship.
- F9: *Hand sled*.

### 5. Cut and organs
- [ ] Put a body on the **cutting table** in the hold (E), then hold E to cut. Hold the left mouse button and draw the knife along the beads, then pull each organ out slowly. E or Esc leaves and keeps what is out. Tap E lifts the body off again (the prompt says so).
- Expect: the animal lies on its side, always the same way round. An organ's strands turn red before they tear: the first tear halves its price, after the second it is only good for fuel. Cutting also works in orbit.
- F9: *Legendary organ in the next cut*.

### 6. Sell
- [ ] At the **Intake Chute**, hold E to sell the organ stock. A whole uncut body dropped in the chute pays only 30%. It is sold only if its middle lies in front of the hatch, so you can put bodies down in the hold.
- F9: *6 random organs to ship stock*.

### 7. Crossbow
- [ ] After your first kill, buy it (90, with 6 bolts; 6 more cost 10).
- Expect: quiet, slow reload, the bolt drops over distance. Pick bolts up where they land; bolts in a body come back when you carry or cut it.
- F9: *Crossbow + bolts*.

### 8. Buggy
- [ ] It waits on the painted pad from the first landing. E to get in or out, W S drive and reverse, A D steer, Space handbrake. Passengers can shoot, the driver can't. Hold E to winch it upright if it tips.
- [ ] Carry a body to the buggy, from any side, and press E: it is strapped down in the bed. The bed takes 4 (6 with Bed Rails). At the loaded bed, **hold E takes a body out, tap E gets in**.
- Expect: small animals and soft plants give way. Rocks, dunes taken head-on and big animals stop it and dent it. Angry animals bite it.
- [ ] Drive home. **Park on the painted pad** before launch (touching the paint is enough), or it's lost with everything on it (replacement costs 150). The launch lever warns you.
- F9: *Issue the buggy* (if you lost it).

### 9. Fuel and damage
- [ ] The first tank is free. After that, at the **fuel pump** by the pad: hold E to fill (40 a tank), tap E to repair (60).
- [ ] Run out of fuel once on purpose. Buy a Jerry Can (25) and pour it in.
- Expect: the engine cuts and you coast. Damage slows it. The engine is noisy.
- F9: *Refuel and repair the buggy*.

### 10. Tow hook
- [ ] Carry or drag a body to the back of the buggy: **E: Hook up**. E again to unhook. The sled hooks up too.
- Expect: the rope snaps if you drive fast or the body snags. Dragging fast nicks organs.

### 11. Deeds and the store
- [ ] Watch new items appear: first kill (crossbow, bolts), first night you are home alive when the ship leaves in the dark (flares, glow sticks), first quota (floodlights, survey tablet, bigger bag, bed rails), Flats boss (pistol, waders, bear trap), Bloomfen boss (SMG, suppressor, winch), Ribs boss (sniper rifle, quiet boots), Glass Dunes boss (assault rifle, gas mask).
- Expect: Mr. Wick announces each one.

### 12. Save and Continue
- [ ] Launch, quit to desktop, start the same `.bat`, **Play > Continue**.
- Expect: same day, credits, bodies and organs aboard, gear.
- [ ] Sell or buy something in orbit, then quit (or Esc > Main Menu) and continue. Expect: it is all still there.
- [ ] Also quit while on the ground. Expect: you resume in orbit and that day is used up.
- F9: none needed (Play-dev has its own save).

### 13. Region 2: Bloomfen
- [ ] Bring the Flats boss home (18), then buy the **Survey Licence** for Bloomfen (400) at Requisitions. The gate opens at the next landing. Go through the pass.
- Expect: green swamp, giant flowers, new animals; organs are worth more. The later regions open the same way (licences 1,000, 2,200 and 4,000).
- F9: *Open every region*, *Go to Bloomfen*.

### 14. Chameleon
- [ ] Find one in The Flats. It takes the colour of the ground; look for its outline and eyes.
- Expect: it takes Kiters that come close; it pounces on you from your blind side; stare at it (or light it with a flare) and it moves off.
- F9: *Chameleon 30 m ahead*.

### 15. Carcass thieves
- [ ] In The Ribs, leave a body and watch from a distance. Then try walking off with one while Echo Hounds are near.
- Expect: they eat organs out of it or drag it away; a few together will tug it from your hands. A hit makes them let go.
- F9: *Open every region*, *Go to The Ribs*, *Fresh carcass at my feet*, *This region's animals ahead*.

### 16. The Stalker: glimpse, pin, flare, stolen gun
It comes from day 2, after 18:00. F9: *Skip to dusk*, *Summon it now*, then a stage. Keep **God mode off** to feel it.

- [ ] **Glimpse:** walk at night and look around. You should catch it at the edge of your view, and it should slip away when you look.
- [ ] **Pin:** alone, it can grab you from your blind side. Stage 0 only strikes when you're busy (carrying, loading, refuelling). Its first strike of a night comes after a glimpse or a while.
- [ ] **Flare escape:** have flares in a **quick slot**; when pinned, **hold E** for half a second. F9: *Flares*. (Buying them needs one launch at night.)
- [ ] **Rescue (co-op):** a friend hits or shoots it to free you.
- [ ] **Stolen gun:** if it kills someone who has a gun, it takes it and practises on you. The first shot of a night misses. Drive it off with a flare and it drops the gun. F9: *Stage 3 (armed)*.
- Expect: at most one contractor killed per night.

### 17. Vat and recipes
- [ ] The vat in the hold: hold E, mix organs.
- Expect: 3 ruined organs = fuel can; Common + Uncommon, Uncommon + Rare, Rare + Epic = better products; 3 organs of one region including an Uncommon = that region's **lure**. A bad mix = sludge.
- F9: *6 random organs to ship stock* (press twice if you lack an Uncommon).

### 18. Lure and the Bull Kiter
- [ ] Carry the lure (two hands) around The Flats between 18:00 and 24:00 until its meter is full (about 90 s of walking; it loses heat on the ground). Hunters come meanwhile.
- Expect: the Bull Kiter arrives 40-60 m away. Watch for the ground ring (get out of it), the neck slam and the charge. Shoot the two bladders.
- F9: *Lure for this region here* then *Skip to dusk*; or *Bull Kiter 30 m ahead* to skip the lure.

### 19. Licence
- [ ] Get the Bull Kiter's body **into the hold** (drag, tow, or two people lifting). The kill alone gives nothing.
- Expect: 250 credits' worth of heart inside, the pistol in the store, and Bloomfen's Survey Licence on sale (400).
- Each region's lure calls its own boss. The Walking Tree of The Canopy is the last: its body aboard completes Planet 1.

### 20. Field Guide and Record Wall
- [ ] Tab, then **Files**: one page per species, plus recipes. Look at the Record Wall by the ship's doorway.
- Expect: your kills, biggest specimen, organs found and learned cuts.

### 21. When you die
- After 6 s, **R** re-issues you aboard for a fee. Solo: **Enter** ends the day. You lose everything carried, weapons included.
- Co-op: a friend can carry your body to the ship to revive you.

## Co-op (with a friend)

**First, alone on this PC:** run `Co-op test on this PC.bat`. Two windows open, already connected, no internet. Start the contract from the first window.

**With a friend:**
1. Give them the same build: zip the `Builds\Windows` folder without the `..._DoNotShip` folder. (`Builds\HazardPay-coop.zip` works only if its date is as new as this guide.)
2. You: `Play.bat`, **Play > Host**, **Copy Code**, send it.
3. Friend: `Play.bat`, **Play > Join**, paste with Ctrl+V, Enter.
4. You: **Start Contract**.

To give yourself the test menu while hosting, host with `Play-dev.bat`.

Try together:
- [ ] Lift a heavy body between you (both hold E). Stay close or it slips.
- [ ] One drives, one rides the bed and shoots; bring home a full bed.
- [ ] One pulls the sled; one cuts while the other watches.
- [ ] One stares at a Chameleon; one gets pinned and the other rescues.
- [ ] Kill the Bull Kiter and get it home. Die once and carry each other back.
- [ ] Quit, host again, **Continue**.

## Known problems

- **Never tested over the internet, or with 3 or 4 players.** All co-op tests were two copies on one PC, run by script.
- A crewmate whose game **crashed** can't rejoin over a direct (same PC or LAN test) connection; a normal quit and rejoin works. Over the internet this is untested.
- **Quitting right after picking up, buying or dropping something can lose or double that item** (crew gear is sent to the host every 2 s).
- The Kiter is a finished model; the other animals, the buggy and the sled are simple shapes built in code. There are no new sounds.
- **No frame rate limit** (postponed at your request): the game may run your graphics card hard. Lower it in the NVIDIA app if it runs hot.
- A small body hangs over the sled's rails. A shoved Rustback can fly a long way.
- In co-op, your own kills can read "Contractor 2" in your Field Guide.
- Regions 2-5 and the new cutting have never been played (see PLAYTEST-PLANET1.md). There is no second planet yet.
- This PC has blue-screened and crashed programs (not just the game) during the build. If the game dies, note what you were doing; hardware checks are worth doing.

## What to tell Claude

The tests can't judge these:
1. **Is one day fun?** What did you want to do next, and what felt like a chore?
2. **Pace:** how many bodies fit in a day? Is 250 in 3 days fair?
3. **Does carrying feel good?** Sled? Buggy loading?
4. Could you **pull the sled and carry a body through the ship** without getting stuck?
5. **Stalker:** fair, or cheating? Too often, too rare?
6. **Cuts:** is opening and pulling fun, also after the fifth animal?
7. Anything confusing (where you didn't know what to do).
8. **Bugs:** what you did, what happened, roughly what time of the in-game day.
