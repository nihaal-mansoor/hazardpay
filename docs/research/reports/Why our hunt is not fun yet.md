# We built everything except the hunt

*Written 26 December 2026. "I" is Claude, the assistant that built the game. Nothing in the game was changed for this report.*

**The answer.** Studios first build the smallest ugly version of the one thing the player does over and over. They watch people play it, and only build the rest once those people want another go. We did it backwards. Hazard Pay has five regions, 21 creatures in its code, 31 store offers, an economy and co-op, but nobody checked whether hunting one animal is exciting. Your three play sessions of the hunting game, about 26 minutes in total, say it is not. The cause is easy to see in the code: the main prey can't hurt you, runs slower than you walk, and dies to one hit in several ways. More regions, animals or rewards won't fix that. I recommend stopping all other work and making one animal worth hunting in an empty field, then watching a few outsiders play it. Much of what exists can be reused, and the project is only a week old, so this is a cheap moment to find out.

**How to read it.** Facts about our game come from our own files and logs. Statements about other games link to their source. Anything marked *Judgement* is my reading.

## 1. Studios buy answers first and content later

Studios split a project into phases, and each phase answers one question.

| Phase | Question it answers | What exists at the end |
|---|---|---|
| Concept | What could this be? | Ideas and a few rough toys |
| Prototype (a throwaway test version) | Is the main activity fun while it is still ugly? | Something people play again unasked |
| Pre-production | Do we know exactly what we are making? | A *first playable*: a small piece at near-final quality, plus a short plan |
| Production | Can we make enough of it? | All levels, creatures and items |
| Alpha to launch | Does the whole hold together? | A cut, tuned, stable game |

*(The table is a synthesis of the sources below. Studios use different names.)*

**What is built first.** Usually one thing, not one of everything:

- **Horizon Zero Dawn**, a game about hunting machines, started with one machine. Its team needed [a year and a half](https://80.lv/articles/the-production-of-horizon-zero-dawn/) to get that fight right, and [treated it as proof](https://blog.playstation.com/2017/02/24/the-making-of-horizon-zero-dawns-machines/) that the whole game could work.
- **Sea of Thieves** began as a [crude five-month prototype](https://gameinformer.com/b/features/archive/2017/11/17/how-rare-cast-away-its-developmental-process-for-sea-of-thieves.aspx) by about seven people. It already had the crew, the ship and the treasure.
- **PEAK**, a co-op climbing hit, found its key idea on day three and had a [playable multiplayer prototype by day seven](https://www.gamesradar.com/games/co-op/peak-devs-originally-borrowed-from-zelda-breath-of-the-wilds-climbing-but-everything-changed-1-week-into-development-at-this-point-the-game-kind-of-made-itself/).

"Ugly" applies to the art, not to how it feels. One team's advice is to ["build the toy first"](https://www.gamedeveloper.com/game-platforms/how-to-prototype-a-game-in-under-7-days): get the main action working without goals or score, and tune it until it feels good.

**How they decide it's fun.** They watch people. In Valve's Half-Life sessions an outside volunteer played for two hours while the makers [sat behind and were not allowed to speak](https://www.jmeiners.com/shamans/papers/art/half_life_design.pdf). Good signs are behaviour: players carry on without being asked and tell stories afterwards. Polite approval is a warning. When Splatoon's testers said ["Well, I guess it's fun"](https://iwataasks.nintendo.com/interviews/wiiu/splatoon/0/2), Nintendo kept looking.

**When they stop.** Mark Cerny, who shaped how many studios run pre-production, says to cancel if the first playable isn't good enough, because ["Your project will not miraculously get better during Production!"](https://www.slideshare.net/slideshow/the-cerny-method/71184108) At Supercell, of ten recent games in 2016, [seven died as prototypes, two in test launch, and one shipped](https://www.gamedeveloper.com/business/quality-is-worth-killing-for-supercell-s-ruthless-approach-to-production).

**The closest match to us is Half-Life.** After most of a year Valve had good monsters, levels and technology, but ["the game wasn't any fun"](https://www.jmeiners.com/shamans/papers/art/half_life_design.pdf). A small group took the best working pieces, put them into one level for a month, and cut whatever wasn't fun. Almost everyone else waited. That level became the plan for the game.

**Where experts disagree.** Nearly all want the risky part proven early, but they argue about how. Some say a polished slice [misleads you](https://grumpygamer.com/vertical_slice). One simulation developer says you must also test the [rough connected whole](https://www.gamedeveloper.com/production/building-simulations-part-4-the-connected-systems-playable), because some fun only appears over minutes. *Judgement:* we need both, in that order: the hunt first, then a rough full trip.

## 2. Loops hold players through doubt, not tricks

A *core loop* is the cycle a player repeats: have an idea, act, see what happens, [adjust the idea](https://lostgarden.com/2012/04/30/loops-and-arcs/). It dies when there is nothing left to learn.

The most famous advice, Halo's "30 seconds of fun", is usually quoted wrongly. Its author says the point was the opposite of repetition: ["No 30 second stretch of Halo is ever repeated"](https://www.engadget.com/2011-07-14-half-minute-halo-an-interview-with-jaime-griesemer.html). He describes a 3-second loop inside a 30-second loop inside a 3-minute loop. For us those are aiming, the animal reacting, and the trip home. *Judgement:* our 30-second loop is empty, and the longer ones can't rescue it.

These loops were found by testing, not planned on paper. Slay the Spire became clearer and more engaging when testers' confusion led the team to [show what each enemy would do next](https://en.wikipedia.org/wiki/Slay_the_Spire). Balatro's maker realised he had something when a friend [played for dozens of hours unprompted](https://pcgamer.com/games/roguelike/localthunk-had-made-hobby-games-in-the-past-but-realized-balatro-was-something-special-when-a-friend-revealed-he-had-played-it-for-20-30-or-40-hours).

### What the research supports

| Idea | Evidence | What it means for a hunt |
|---|---|---|
| Curiosity about an uncertain result | **Strong**, but recent. In [an experiment with 1,699 players](https://publikationen.bibliothek.kit.edu/1000171104/152952099), curiosity was the only thing measured that predicted play time | You must not know if you'll get the animal |
| Feeling skilled, free to choose, and connected to others | **Good**, though the theory is loose ([four studies](https://www.rochester.edu/warner/lida/wp-content/uploads/2022/11/02bfe513dd59366750000000.pdf)) | Your skill has to decide the result |
| Middling difficulty and success | **Good** ([about 260,000 levels](https://charleywu.github.io/downloads/braendle2025leveling.pdf)) | Harder alone is not better |
| Effort rises near a goal, then drops after the reward | **Good**, but tested [outside games](https://business.columbia.edu/sites/default/files-efs/pubfiles/1200/goalgradient.pdf) | Show the next goal right after a sale |
| Matching difficulty to skill ("flow") | **Mixed**. It [did not change how people played](https://spiral.imperial.ac.uk/entities/publication/a565b0e3-1e01-4814-a842-635dac144d23) in a direct test | Not a recipe |
| Random rewards | **Mixed** for enjoyment. Bungie's researcher calls them [helpful, but not sufficient](https://gamedeveloper.com/design/10-years-of-behavioral-game-design-with-bungie-s-research-boss) | Our 1-in-200 organ is seasoning |
| "We remember unfinished tasks better" | **Weak**. A 2025 review [found no memory advantage](https://ideas.repec.org/a/pal/palcom/v12y2025i1d10.1057_s41599-025-05000-w.html), only a pull to resume | A wounded animal to follow is still a good idea |
| "Near misses keep people playing" | **Weak**. [Not supported when tested](https://www.ualberta.ca/en/folio/2019/09/near-misses-on-slot-machines-may-not-encourage-continued-gambling-study.html) (I saw a summary only) | Don't use it |

Little of this research covers co-op first-person games, so treat it as direction, not proof.

**Compelling or exploitative?** The designer Bennett Foddy asks whether the things that make a game more addictive [also make it more enjoyable](https://filmmakermagazine.com/?p=70250). Our version: take away the money and the unlocks. Is the hunt still worth doing? If not, stronger rewards would only hide the problem.

## 3. Successful hunts make the player work for the kill

The games that work have different thrills, but each puts most of its minutes into its thrill. Our table row shows the opposite.

| Game | Where the excitement is | What happens after | Numbers in our notes |
|---|---|---|---|
| Monster Hunter | A long fight | Players report [about a minute](https://steamcommunity.com/app/582010/discussions/0/1735462352475642062) of carving | Demo hunts averaged [11 and 22 minutes](https://nintendosoup.com/capcom-shares-monster-hunter-rise-quest-completion-stats/amp) |
| theHunter: Call of the Wild | A slow approach that [can easily fail](https://www.gamedeveloper.com/design/thehunter-call-of-the-wild---designing-believable-simulated-animal-ai) | A quick kill is [the prize for a good approach](https://www.pcgamer.com/the-hunter-call-of-the-wild-review) | One critic: [at least an hour](https://worthplaying.com/article/2017/6/2/reviews/103805-pc-review-thehunter-call-of-the-wild/) per hunt. Some critics find it too slow |
| Hunt: Showdown | Not knowing who is near | The way out is dangerous: [everyone sees who carries the prize](https://en.wikipedia.org/wiki/Hunt:_Showdown_1896) | – |
| R.E.P.O. (co-op, not hunting) | The haul itself: [every knock lowers the price](https://www.pcgamer.com/games/horror/r-e-p-o-is-my-new-favourite-co-op-horror-game-which-combines-lethal-companys-looting-loop-with-content-warnings-zany-monsters) | Same thing | Launched 26 Feb 2025 |
| **How to Fish** | The catch [flops, flees or bites back](https://www.screenhype.co.uk/how-to-fish-review-a-pretty-good-catch/), and stylish kills [pay more](https://www.gamebrief.net/blog/how-to-fish-review-2026) | You feed the catch to [a fisherman on the dock](https://www.pcgamer.com/games/sim/i-never-thought-a-fishing-sim-could-be-this-fun-but-how-to-fish-proves-me-wrong-with-its-ridiculous-physics-killer-spider-crabs-and-classic-co-op-chaos/) for coins | 20 Aug 2026. Two programmers, one year, [a million sold in two days](https://swedengamearena.com/en/news/dazed-games-hits-one-million-copies-sold-just-two-days/). [96% positive of 36,270 reviews](https://store.steampowered.com/app/4001890)† |
| **How to Hunt** | Meant to be the hunt; [reviewers](https://steamcommunity.com/app/5208540/negativereviews/?browsefilter=toprated) call it boring, repetitive and unfinished | Haul to camp, sell, buy bigger guns, five regions with bosses | 9 Dec 2026. [22% positive of 747 reviews](https://store.steampowered.com/app/5208540)† |
| **Huntin' Buddies** | Dragging bodies together [while something hunts you](https://steamcommunity.com/app/4383880/positivereviews/?browsefilter=toprated) | Weight quotas; overstretched bodies explode | 24 Jul 2026. [74% positive of 58 reviews](https://store.steampowered.com/app/4383880)† |
| **Hazard Pay today** | Nowhere yet (*my judgement*) | Carry, cut and sell, mostly in safety | At least 62% of the measured stretch went on handling bodies at the ship |

*† Read on 26 December 2026. How to Hunt had been out for only 17 days, so its score may move.*

The uncomfortable line is How to Hunt. "Hunt, haul, sell, buy bigger guns, five regions with bosses" also describes our plan, and players rejected it. *Judgement:* that list of features is not what makes How to Fish work. The animal stays a problem after you catch it, and how you kill it matters.

R.E.P.O. offers a second lesson. It started as a cleaning game, and its makers dropped the cleaning because [nothing in it kept players together](https://www.pcgamer.com/games/horror/lets-just-fail-quickly-this-time-semiwork-took-a-big-risk-on-repo-after-its-first-game-took-6-years-to-make-and-didnt-sell-very-well). Stalking, shooting, carrying and cutting are all one-person jobs in our design.

## 4. What we did wrong, most important first

### 1. We never proved the hunt

The game design document had the right rule: running and shooting with a friend must be [fun on its own](../../GDD.md) in a plain test level before anything else. No record shows that anyone checked. Then we built on top of the gap. The code holds 89,068 lines in 346 files.

**Practice broken:** prove the main activity first. In web terms, we built the checkout, the loyalty scheme and five country sites before finding out whether anyone wanted the product.

### 2. The checkpoint was written, then skipped

On 21 December our own review warned that [nobody had played it yet](../../HUNTING-REVIEW.html). The [build plan](../../BUILD-PLAN.md) then had a first stop: you play for 15 minutes and answer "is one day fun?" The same day you chose to run all five milestones without stops, to get one build with everything in it. I had written the warning, and I carried on. Our files show no second objection from me.

It was a shared decision, but not between equals in experience. You were new to this, and it was my job to say plainly: "stop here, or this work is probably wasted." The first playable hunting build then sat for 43 hours before a person tried it. By then all five milestones were finished.

**Practice broken:** a gate only works if work stops at it.

### 3. The hunt has almost no way to fail

| Fact in today's code | Effect |
|---|---|
| The Kiter, the main prey, does no damage and never attacks | No danger |
| It flees at 4.5 m/s; you walk at 5.5 and sprint at 7.5 | It can't outrun you on the ground |
| It runs for 4 to 6 seconds, then stops. It can float off for 10 to 20 seconds, slowly | It rarely escapes for good |
| Any hit on the large gas bag on its back kills it | One shot from any weapon |
| A knife stab kills it if it hasn't noticed you, or from behind | One stab |
| A herd of 5 to 9 stands 55 to 80 metres from the ship on every landing | No search |

**Head shots give no extra damage.** A comment in the code and an earlier plan say they matter, but no such rule exists. Aiming well at the head earns nothing, while a big, always visible target kills at once.

In your last session the first kill came about 38 seconds after landing, including shopping and the drive. From first kill to last sale took 446 seconds, and about 278 of them (62%) went on unloading, carrying, cutting and selling at the ship. Hunting, driving and loading shared the rest.

One caution: that session used the test mode, with 20,000 credits and every weapon available. That explains part of "too easy", but not the one-hit kills, which need no purchase.

**Practice broken:** interesting decisions need [a trade-off and no answer that is always right](https://gamedeveloper.com/design/gdc-2012-sid-meier-on-how-to-see-games-as-sets-of-interesting-decisions). Ours has one: walk up and shoot.

### 4. I treated your feedback as a repair list

After the very first version you said combat was the most interesting part and creatures should be [harder to kill](../../PLAN.md). On 19 December you said it felt ["like a chore"](../../LEVEL-DESIGN.md). On the 20th you said the same about the indoor level, and now about the hunt. Each time I answered with more systems. When we moved to hunting, the main animal became a harmless one, and your first request was lost.

After the first hunting playtest I removed friction from the hauling, which was right. I also moved the herd closer and added the one-stab kill, which made the hunt emptier.

**Practice broken:** the same complaint three times is evidence about the core, not a list of defects.

### 5. I counted "it works" as "it's good"

About 390 automated checks passed in the last big report. They caught real bugs, but they are like a green build pipeline: they say nothing about whether anyone likes the product. One test ran 13 knife hunts, got 13 kills, and reported success. It should have been read as "this can't be failed".

**Practice broken:** evidence of fun comes from watching people.

### 6. Building was cheap, so we built wide

Four regions, eight animals and four bosses were finished 68 minutes after your second session ended. You asked for the whole planet. I made that easy, with menus of features and my own picks already ticked. Our documents run to about 94,000 words; Cerny's advice for the plan is [about five pages](https://www.slideshare.net/slideshow/the-cerny-method/71184108), written after the prototypes.

**Practice broken:** depth in one place before quantity.

### 7. We kept changing the look and theme

We went through roughly six art directions in two days, and a horror theme that is now switched off. *Judgement:* about two of the seven days went into things we no longer use. Meanwhile the game has no audio files at all; every sound is generated in code. Sound was planned last, although a stalk depends on hearing the animal and your own noise.

## 5. Much of it is worth keeping

*Judgement, supported by our tests:*

- **The animals' senses.** Sight, hearing, wind, suspicion and herd alarm already work. In tests an animal noticed the player from 31 metres when the wind carried their scent to it, and from under 3 metres when it didn't. That is what a tense stalk needs; the prey and its settings are the problem.
- **Movement, the single E key, the buggy and the one-press loading** after the last fixes.
- **The frame around the hunt:** day clock, quota, saving, test menu, logs and builds.
- **The ship and crew art**, which you approved.
- **Possibly the animals of Regions 2 to 5.** On paper several have what the Kiter lacks: a warning, a danger and a rule to learn. The Shellback, for example, rolls at you, and lies helpless if you make it hit a rock. Your logs show two kills of one of these species and nothing else, so this is a promise, not a finding.

Valve and Blizzard also [reused parts of failed work](https://www.pcgamer.com/games/fps/it-was-supposed-to-be-the-greatest-time-ever-jeff-kaplan-only-got-6-weeks-to-come-up-with-and-pitch-overwatch-we-were-probably-the-most-demoralised-wed-ever-been) in something smaller. Starting small doesn't mean deleting.

## 6. Four ways forward, and the one I recommend

I give no durations, because we have no measured basis for them.

| Option | What it means | What it costs or risks |
|---|---|---|
| **A. One-animal test (recommended)** | An empty field, one animal, one weapon. Everything else is paused, not deleted | No visible progress on the big game for a while. It may show that the idea doesn't work |
| **B. Adjust the hunt inside the full game** | Faster prey, no easy gas bag, herds further away | Least work. But hauling and selling hide the result, and it repeats how we got here |
| **C. Make the trip home the thrill** | Short hunts. Bodies lose value, attract thieves, and need two people | Close to what works in R.E.P.O. Needs real friends to test, and co-op has never been tried by two people over the internet. The biggest redesign |
| **D. Play Regions 2 to 5 first** | Go through what is built, as planned | No new building. But you would be judging animals together with walking, cutting and selling, and the first region stays dull |

**My recommendation is A, with one small piece of D first.** Use the F9 test menu to meet the existing animals one at a time, ignoring hauling and money. Note which one, if any, makes you want a second try. Then we build the test around that animal, or around a changed Kiter.

For the test to mean anything, the hunt needs four things: the animal can get away for good; you can see what it is about to do; a bad hit starts something new (it bolts, bleeds or turns on you); and it can hurt you or cost you something. I would use the crossbow, because its slow reload makes a miss matter, and rough sounds for steps, breathing and alarm.

### The pass/fail test

You play first. If you are bored, nobody else needs to see it. Then five people who have never seen the game play one at a time for up to 15 minutes each. Tell them they can stop whenever they like. Watch in silence, then ask: "Tell me about one hunt."

| What we look at | Pass | Fail |
|---|---|---|
| They start a third hunt without being asked | 4 or 5 of 5 | 2 or fewer |
| They can tell a story of one hunt | 4 or 5 of 5 | "I walked up and shot it" |
| The animal gets away | Roughly a quarter to a half of hunts | Almost never, or almost always |
| They know why it got away | Nearly always | "It just ran" |
| You want to play again the next day | Yes | No |

**All of these numbers are my own suggestion, not an industry standard.** Valve's practice and [a solo developer's advice](https://media.gdcvault.com/gdc2026/Slides/Cronin_Brian_PlaytestingProcessForUltraSmallTeams.pdf) that three testers a round are enough support the method, not the thresholds. That developer also prefers talking with testers to staying silent; I chose silence because hints would hide confusion.

A result in between means we change one thing and try again with new people. After three rounds without a pass, we change the animal or the main idea. We don't add features. After a pass, we add one thing at a time and test again: a second animal, a short risky haul, a friend.

Doubt along the way is normal. Horizon's team doubted its fight for a year. The difference is knowing which question you are still trying to answer.

## 7. Five decisions are yours

1. **Which option:** A, B, C or D?
2. **What is the thrill, in one sentence?** Sneaking up, the fight, or getting home alive? I lean towards a short stalk that turns into a fight, because it suits co-op and your wish for harder creatures.
3. **Who are the five outsiders?** Friends are fine for a first round, but only if they haven't seen the game and won't be polite.
4. **When do we stop?** Agree now on what happens after three failed rounds.
5. **May I save a snapshot first?** Nothing has been committed to version control since 19 December, and over 500 files or folders are new or changed. I'd want that done before any experiment.

**What remains unknown.** We never logged stalking time, shots or misses, so the time split above is rebuilt from other events. We don't know how much a friend would change your verdict. Critics find several of these co-op games weaker alone, but they still offer a struggle alone, and you described none. We don't know if anyone will enjoy the haul, the cutting, the Stalker or the later regions, because hardly anyone has played them. And no source covers a game with our exact mix, so every lesson here is borrowed from a neighbour. Only the test can answer for ours.

*Sources for our own facts: the project's history audit in [our_project_history.md](<../research_notes/Why our hunt is not fun yet/our_project_history.md>), with the main code values and plan entries checked again for this report. Some web sources were read only as summaries; none of those is quoted word for word.*
