# Loop design and the psychology of "one more round"

Source labels used below:
- **[R]** = research finding. **[D]** = developer or designer statement. **[S]** = secondary source (press, Wikipedia, blog).
- **(excerpt)** = I only saw the abstract, a search excerpt or a press summary, not the full text. Treat the wording and numbers with more care.
- Everything under "Inferences" is mine, including every link to our hunt.

---

## 1. How do designers define and build core loops and nested loops?

### Takeaway
A core loop is a repeated cycle: the player has an idea of how the game works, acts, sees the result, and updates the idea. It stays alive only while the player's idea still changes. Hits nest a very short loop inside longer ones, and the context changes on every pass. First-hand accounts say these loops were found by building something small, watching people play it, and noticing who would not stop.

### Cited Findings

**Definitions**
- [D] Daniel Cook's loop: a mental model prompts the player to take an action, the game system responds with feedback, and the player "updates their mental model and starts the loop all over again". Loops are "fractal and occur at multiple levels and frequencies throughout a game" and "deliver value through the act of being exercised". — [Lost Garden, Loops and Arcs](https://lostgarden.com/2012/04/30/loops-and-arcs/)
- [D] Cook contrasts loops with arcs: "An arc is a broken loop you exit immediately". People "burn out on them rapidly, rarely desiring to experience them more than once". — [Lost Garden](https://lostgarden.com/2012/04/30/loops-and-arcs/)
- [D] Cook's test for telling them apart: "What repeats and what does not?" His design exercise: remove everything you can "beat" or that becomes boring on repeat, then see if the remaining bones still make a good game. — [Lost Garden](https://lostgarden.com/2012/04/30/loops-and-arcs/)
- [D] MDA (Hunicke, LeBlanc, Zubek): "Dramatic tension comes from dynamics that encourage a rising tension, a release, and a denouement." Their Monopoly example: once the leader keeps getting stronger, "dramatic tension and agency are lost". — [MDA paper](https://users.cs.northwestern.edu/~hunicke/MDA.pdf)
- [D] Raph Koster (quoted by Soren Johnson): "the destiny of games is to become boring, not to be fun... fun is a process and routine is its destination." — [Soren Johnson, Water Finds a Crack](https://www.designer-notes.com/game-developer-column-17-water-finds-a-crack/)

**Bungie / Halo: the most misquoted loop in games**
- [D] The famous "30 seconds of fun" line lost its second half in editing. Jaime Griesemer says that half was about playing the 30 seconds "in different environments, with different weapons, different vehicles, against different enemies... No 30 second stretch of Halo is ever repeated; the missions are constantly changing the context on you." — [Engadget interview](https://www.engadget.com/2011-07-14-half-minute-halo-an-interview-with-jaime-griesemer.html)
- [D] The real model: "a 3-second loop inside of a 30-second loop inside of a 3-minute loop that is always different". Enemy AI owns the 30-second scale and mission designers own the 3-minute scale. — [Engadget](https://www.engadget.com/2011-07-14-half-minute-halo-an-interview-with-jaime-griesemer.html)
- [D] The enemies create the rhythm. If the player's shields drop and they run to cover, the AI "backs off and lets you catch your breath"; the game "waits to see what you will do, how hard you will push, and then it pushes back at just the right resistance". — [Engadget](https://www.engadget.com/2011-07-14-half-minute-halo-an-interview-with-jaime-griesemer.html)

**Civilization: overlapping goals**
- [S] Notes from Sid Meier's GDC 2012 talk explain "one more turn" by short-, medium- and long-term goals running at once: at any moment something is unresolved. — [Notes on "Interesting Decisions"](https://dandylyons.github.io/notes/Clippings/Sid-Meier's-Interesting-Decisions)
- [S] A reader's notes on Meier's memoir: tease the next turn like a cliffhanger, reward arrival, "but focus your attention on the next thing to do"; losing should come later, "after the rewards have been established". — [Notes on the memoir](https://darenn.github.io/en/just-one-more-turn)

**Slay the Spire: the loop came together through playtests**
- [S] At first enemies did not show their next move. Playtesters were confused about when to use which card. The team built a "Next Turn" display, then "Intents" icons, then added exact damage numbers. They feared the numbers would overwhelm people, but playtests showed the numbers made it more engaging and opened new strategies. — [Wikipedia, citing developer interviews](https://en.wikipedia.org/wiki/Slay_the_Spire)
- [D] They built a server that logged every player decision while still prototyping with a small group. "We weren't afraid of throwing things away and starting over with whole archetypes." — [Game Developer](https://gamedeveloper.com/design/how-i-slay-the-spire-i-s-devs-use-data-to-balance-their-roguelike-deck-builder)
- [D] A card that is rarely picked is "basically not a card in our game at that point". They keep infinite combos very rare because they make "the actual playing of the game trivial". — [Game Developer](https://gamedeveloper.com/design/how-i-slay-the-spire-i-s-devs-use-data-to-balance-their-roguelike-deck-builder)
- [D] "The numbers are really useful but they're not telling us how things feel." — [Game Developer](https://gamedeveloper.com/design/how-i-slay-the-spire-i-s-devs-use-data-to-balance-their-roguelike-deck-builder)

**Balatro: the signal was unprompted hours**
- [D] LocalThunk's earlier hobby games got only polite replies from friends. For Balatro a friend said he had played it "for 20, 30, or 40 — I can't remember the number, but a lot of hours". LocalThunk: "There must be something here if he was playing it for that long." — [PC Gamer, quoting Bloomberg](https://pcgamer.com/games/roguelike/localthunk-had-made-hobby-games-in-the-past-but-realized-balatro-was-something-special-when-a-friend-revealed-he-had-played-it-for-20-30-or-40-hours)
- [D] He only "properly" played it himself about a week before launch, "and it's actually fun". — [GamesRadar](https://www.gamesradar.com/games/roguelike/balatro-creator-started-properly-playing-the-game-myself-about-a-week-before-launch-and-had-a-pretty-emotional-moment-where-he-realized-its-actually-fun)

**Hades: make failure pay**
- [D] Greg Kasavin: "It was an explicit goal of our early development, to take the pain out of dying and having to restart... we had to make sure the moment of death isn't about rage-quitting. You have to be compelled to explore further and feel the time you spent wasn't a waste of your time." — [Game Developer](https://gamedeveloper.com/design/how-supergiant-weaves-narrative-rewards-into-i-hades-i-cycle-of-perpetual-death)
- [D] The game checks what is happening mid-run (for example low health when meeting a character) and picks a fitting pre-written event, for "those moments where you feel the game is paying attention". — [Game Developer](https://gamedeveloper.com/design/how-supergiant-weaves-narrative-rewards-into-i-hades-i-cycle-of-perpetual-death)

**Vampire Survivors: a popular story that is overstated**
- [S] It is often said that Luca Galante's gambling-industry job shaped the whole game. A Game Developer summary of his Game Informer interview says it influenced only the treasure chest openings. — [Game Developer](https://gamedeveloper.com/design/vampire-survivors-development-sounds-like-an-open-source-fueled-fever-dream); contradicted by [TechXplore / The Conversation](https://techxplore.com/news/2023-04-vampire-survivors-gambling-psychology-bafta-winning.pdf) (excerpt)

### Inferences
- Written at Bungie's three scales, our hunt has to work first at the 3-second scale (aim, breath, step, freeze) and the 30-second scale (the animal reacts, you answer). Hauling, selling and the quota are the 3-minute-and-longer scales. They cannot rescue a dull 30 seconds.
- An easy kill ends the loop on its first pass. The animal never pushes back, so the player learns nothing and has no reason to change plan. By Cook's definition that is closer to an arc than a loop.
- The Spire story is the most useful one for us. The fix was not more content. It was showing players what the enemy was about to do, so that their choices meant something. For a hunt, the equivalent is an animal whose state (calm, curious, alarmed, about to bolt) can be read and acted on.
- None of these developers describe planning a full game and then building it. They built the smallest loop, let people play it, and threw things away.

### Gaps
- I did not find a full first-hand account of how the Vampire Survivors or Civilization loops were tuned.
- The Ars Technica "War Stories" video on Slay the Spire was not reachable; that story comes through Wikipedia's citations.
- No developer account from Lethal Company, R.E.P.O. or PEAK about how their loops were found turned up in one search.

---

## 2. What does the research say? (graded)

### Takeaway
The best-supported drivers are curiosity about an uncertain result, feeling competent, making your own choices, and connection with others. Several popular "addiction tricks" are weak: the Zeigarnik memory effect did not hold up in a 2025 meta-analysis, the slot-machine near miss failed a direct test, and matching difficulty to skill did not change how long people played in a preregistered study.

### Cited Findings

| Idea | Grade | Short verdict |
|---|---|---|
| Curiosity / uncertain success | **Strong for games** (growing, recent) | Strongest predictor of enjoyment, and the only one of play time, in a large preregistered experiment |
| Self-determination theory (competence, autonomy, relatedness) | **Good, but loosely specified** | Predicts enjoyment repeatedly; the theory is criticised as too vague to test hard |
| Success and learning progress | **Good** | Large datasets: middling difficulty, matched expectations and winning are all preferred |
| Goal gradient | **Good outside games** | Effort rises near a goal, then drops right after the reward |
| Pull to resume an interrupted task (Ovsiankina) | **Good** | A general tendency across studies |
| Flow / difficulty-skill balance | **Mixed** | Moderate link to feeling flow; did not change behaviour in a direct test |
| Loss aversion | **Mixed** | Solid for larger money losses; weak or absent at small stakes |
| Variable-ratio reward | **Mixed for enjoyment** | Classic for response rate; thin, small studies in games |
| Rewards, points and levels | **Mixed, can backfire** | More output, not more enjoyment |
| Zeigarnik (we remember unfinished tasks better) | **Weak / overclaimed** | No memory advantage in the 2025 meta-analysis |
| Near misses make people play on | **Weak / overclaimed** | Failed in pigeons and humans |

**Curiosity and uncertainty**
- [R] Preregistered experiment, n=1,699, purpose-built action RPG: curiosity was "the strongest enjoyment and only playtime predictor". The authors call "uncertain success affording curiosity" an "underappreciated moment-to-moment engagement driver". — [Kao et al., CHI 2024](https://publikationen.bibliothek.kit.edu/1000171104/152952099)
- [R] A theory paper argues that players enjoy reducing uncertainty at a good pace, which could also explain why both idle games and Souls-likes appeal. It is a hypothesis, not a test. — [Deterding et al. 2022](https://www.frontiersin.org/journals/psychology/articles/10.3389/fpsyg.2022.924953/pdf)
- [D] Greg Costikyan's book argues that games need uncertainty and lists eleven sources of it, including randomness, hidden information and the player's own performance. (excerpt) — [Publishers Weekly](https://www.publishersweekly.com/9780262018968), [Kumari thesis](https://eprints.whiterose.ac.uk/149801/1/fp1369_kumariA.pdf)
- [R] Limit: researchers note that Costikyan's list does not say when or why uncertainty is engaging and was not validated by observing players. (excerpt) — [Kumari thesis](https://eprints.whiterose.ac.uk/149801/1/fp1369_kumariA.pdf)
- [S] "While we're always striving for certainty in real life, it's the death of any game." Execution difficulty is itself a source of uncertainty: you know what to do but not whether you will manage it. — [Game Developer, Sources of Uncertainty](https://gamedeveloper.com/design/sources-of-uncertainty)

**Self-determination theory**
- [R] Four studies: autonomy and competence during play were associated with enjoyment; in the multiplayer study, autonomy, competence and relatedness each independently predicted enjoyment and future play. — [Ryan, Rigby & Przybylski 2006](https://www.rochester.edu/warner/lida/wp-content/uploads/2022/11/02bfe513dd59366750000000.pdf)
- [R] In Study 1 of that paper, only competence predicted whether people actually chose to keep playing the game when free to switch. — [same paper](https://www.rochester.edu/warner/lida/wp-content/uploads/2022/11/02bfe513dd59366750000000.pdf)
- [R] Criticism: SDT work on games shows "theoretical inconsistencies, unfounded claims, underspecified propositions". (excerpt) — [Tyack & Mekler 2024](https://arxiv.org/html/2405.12639v1)
- [R] High play time related to lower well-being only when players reported obsessive passion ("have to" play rather than "want to"). (excerpt) — [Przybylski et al. 2009](https://repository.essex.ac.uk/1605/)

**Flow and difficulty**
- [R] A 28-study meta-analysis describes the link between challenge-skill balance and flow as moderate. I could not confirm the exact number. (excerpt) — [Fong et al. 2015 summary](https://www.instituteofcoaching.org/resources/challenge%E2%80%93skill-balance-and-antecedents-flow-meta-analytic-investigation)
- [R] **Did not hold in a direct test:** preregistered, n=309, AI opponent set to win, draw or lose. Balance "did not impact play behaviour", and the predicted uniform inverted U was not found. The authors conclude that balance and competence "likely matter less for behavioural engagement than commonly held" and suggest novelty and progress instead. — [Cutting & Deterding 2023](https://spiral.imperial.ac.uk/entities/publication/a565b0e3-1e01-4814-a842-635dac144d23)
- [R] Large datasets point the other way on liking: across a puzzle game, a racing game and a platformer (about 260,000 levels, 1.8 million votes), people preferred middling difficulty, levels that matched the difficulty they expected, and success. — [Brändle, Wu & Schulz 2025](https://charleywu.github.io/downloads/braendle2025leveling.pdf)

**Variable rewards and near misses**
- [R] In one custom game, variable reward schedules were preferred to fixed ones with the same average, except when the range was widened. (abstract) — [Princeton tech report](https://www.cs.princeton.edu/research/techreps/920)
- [R] A thesis with 51 participants found ratio rewards lengthened play, but variable versus fixed was not a significant difference. (excerpt) — [UTAS thesis](https://figshare.utas.edu.au/articles/thesis/The_influence_of_ratio-reinforcement_on_video-gaming_behaviour/23239106/1)
- [D] John Hopson (Bungie research): reward schedules "are not the Philosopher's Stone of game design"; good ones help "just as good graphics or good music is helpful, but not sufficient". — [Game Developer](https://gamedeveloper.com/design/10-years-of-behavioral-game-design-with-bungie-s-research-boss)
- [R] **Did not replicate:** a review plus experiments in pigeons and humans failed to support the near-miss effect on continued gambling. Near misses do change brain activity and heart rate, but there is no conclusive evidence that they make people play more. (excerpt) — [University of Alberta on Pisklak et al.](https://www.ualberta.ca/en/folio/2019/09/near-misses-on-slot-machines-may-not-encourage-continued-gambling-study.html), [paper](https://link.springer.com/article/10.1007%2Fs10899-019-09891-8)

**Goals and unfinished business**
- [R] Cafe customers bought coffee more often as they neared a free one. A 12-stamp card with 2 stamps already filled was finished faster than a plain 10-stamp card. Effort **reset to a lower level right after the reward**, then rose again. — [Kivetz et al. 2006](https://business.columbia.edu/sites/default/files-efs/pubfiles/1200/goalgradient.pdf)
- [R] **Did not hold up:** a 2025 meta-analysis "found no memory advantage for unfinished tasks but found a general tendency to resume tasks". The Zeigarnik effect "lacks universal validity"; the Ovsiankina effect (resuming) "represents a general tendency". — [Ghibellini & Meier 2025, abstract](https://ideas.repec.org/a/pal/palcom/v12y2025i1d10.1057_s41599-025-05000-w.html)

**Loss aversion and external rewards**
- [R] Prospect theory (the wider theory) replicated in 19 countries with about 4,100 people; some effects were weaker than in 1979. (excerpt) — [Columbia](https://www.publichealth.columbia.edu/news/global-study-confirms-influential-theory-behind-loss-aversion)
- [R] At small stakes it is disputed: critics report neutrality between small losses and gains, defenders find a very weak effect (ratio 1.16 for $40 losses). The often-quoted "losses hurt twice as much" does not carry over automatically to small game stakes. (excerpt) — [Judgment and Decision Making 2022](https://dlab.sauder.ubc.ca/sjdm/journal/22/220414/jdm220414.html), [Stanford comment on Gal & Rucker](https://www.gsb.stanford.edu/faculty-research/publications/bringing-contingent-loss-aversion-down-earth-comment-gal-ruckers)
- [R] Points, levels and leaderboards raised output in an image-tagging task but did not significantly change competence or intrinsic motivation. (excerpt) — [Mekler et al. 2017](https://glassmanlab.seas.harvard.edu/annotated_works/mekler17.pdf)
- [R] A 128-study meta-analysis found expected, tangible rewards reduced motivation for things people already liked. A rival 1994 review argued the harm is limited, so the size is disputed. (excerpt) — [Deci, Koestner & Ryan 1999](https://leeds-faculty.colorado.edu/dahe7472/deci%201999.pdf), [follow-up 2001](https://journals.sagepub.com/doi/10.3102/00346543071001001)

### Inferences
- The strongest single lesson: the player must not know whether the hunt will succeed, but must feel that their skill decides it. An easy gun removes the uncertainty, and curiosity goes with it.
- Do not simply make the animals harder. The evidence favours uncertain but legible success, plus learning something new, over raw difficulty. Unreadable failure would swap boredom for frustration.
- Goal gradient has a practical twist: motivation dips right after a payout. So the sale should show the next goal at once (what the next licence or weapon costs, a trace of a rarer animal).
- "Unfinished business" is safest as something to **resume** (a wounded animal that got away, a trail that goes on), not as a memory trick.
- Rare drops (our 1-in-200 organ) are seasoning. Nothing here suggests they can carry a dull activity.

### Gaps
- I found no meta-analysis of need satisfaction and enjoyment specifically in video games.
- No replication study of the pre-filled stamp card was found.
- Little of this research covers co-op first-person games. Most uses puzzles, tagging tasks, gambling or solo play.

---

## 3. Tension and pacing: how do games alternate tension and release, and what does push-your-luck need?

### Takeaway
Valve found that constant combat tires people and long quiet stretches bore them, so Left 4 Dead measures stress and switches threats on and off. Anticipation, meaning a clear sign that something is coming, does much of the work. Push-your-luck needs a growing pot, a growing and roughly readable risk, a free choice to stop, and a loss that hurts but is survivable.

### Cited Findings

**The AI Director**
- [D] Valve's observation from Counter-Strike: natural pacing is "spiky", "periods of quiet tension punctuated by unpredictable moments of intense combat". "Constant, unchanging combat is fatiguing. Long periods of inactivity are boring." Unpredictable peaks and valleys are "powerfully compelling and replayable". — [Booth, Replayable Cooperative Game Design, GDC 2009](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ReplayableCooperativeGameDesign_Left4Dead.pdf)
- [D] The algorithm: estimate each player's "emotional intensity" (rises with damage taken, being knocked down, enemies dying close by; decays over time, but not while enemies are engaging) and use the highest of the four. — [Booth, AI Systems of L4D](https://cdn.fastly.steamstatic.com/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf)
- [D] The four phases:
  1. **Build Up:** full threats until intensity crosses the peak.
  2. **Sustain Peak:** 3-5 more seconds.
  3. **Peak Fade:** minimal threats until the fight ends naturally.
  4. **Relax:** 30-45 seconds, or until the team has travelled far enough.
  — [Booth, AI Systems](https://cdn.fastly.steamstatic.com/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf)
- [D] It "adjusts pacing, not difficulty". Boss encounters are exempt because they are meant to break the rhythm. "Survivor Intensity estimation is crude, yet the resulting pacing works." — [Booth, AI Systems](https://cdn.fastly.steamstatic.com/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf)

**Anticipation and rare drama**
- [D] "Dramatic Anticipation": "Set up moments where event X implies interesting event Y after a short delay." Examples: the Witch sobbing somewhere out of sight, the Tank's distant yelling and footsteps, the music before a horde. — [Booth, Replayable Co-op](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ReplayableCooperativeGameDesign_Left4Dead.pdf)
- [D] "Low probability + High drama = Memorable." Designers want everything seen every time; "resist the temptation". — [Booth, Replayable Co-op](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ReplayableCooperativeGameDesign_Left4Dead.pdf)
- [D] For co-op: each special enemy exists to break a habit (going alone, clumping together, shooting everything). A helpless teammate creates a chance to be the hero; "players really enjoy helping each other". — [Booth, Replayable Co-op](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ReplayableCooperativeGameDesign_Left4Dead.pdf)

**Travel**
- [D] Thomas Grip (Frictional): in stealth, tactical and horror games, walking stays engaging because the player is planning and anticipating ("What might attack me from behind that door"). Without that "your brain is basically unoccupied" and the mind drifts. His question: "When the player is simply walking around, what keeps their mind in the game's world?" His answer is information along the way that feeds the player's plan and changes over time. — [Game Developer](https://gamedeveloper.com/design/traversal-and-the-problem-with-walking-simulators)

**Push-your-luck**
- [S] Core choice: "settling for existing gains" or "risking them all for further rewards". In Can't Stop you may stop and bank at any time; a bust loses that turn's progress only. — [Push-Your-Luck mechanism notes](https://gamesushi.github.io/quartz/Uncertainty/Push-Your-Luck)
- [S] In Incan Gold, as others leave, those who stay split the treasure fewer ways, so staying gets "more rewarding as well as riskier". — [same](https://gamesushi.github.io/quartz/Uncertainty/Push-Your-Luck)
- [S] Players get bolder when a rival is close to a goal or when they have nothing left to lose. — [same](https://gamesushi.github.io/quartz/Uncertainty/Push-Your-Luck)
- [S] Games where you can lose everything tend to be short, or make each push matter less. — [TV Tropes](https://tvtropes.org/pmwiki/pmwiki.php/Sandbox/DraftYourLuck)
- [S] A reviewer of Geoffrey Engelstein's book on loss aversion warns that a strong loss brings regret, and players then avoid choices they might regret. — [The Strong museum journal review](https://www.museumofplay.org/app/uploads/2022/05/14-1-Book-Review-5.pdf)

### Inferences
- Push-your-luck checklist, combined from the sources above:
  1. The pot grows visibly.
  2. The danger grows with it.
  3. Signs let the player estimate the danger, but not exactly.
  4. Stopping is always possible and always a real option.
  5. A bust hurts but doesn't erase the evening.
  6. In co-op, the group has to argue about it.
- Our game already has the parts: dusk, the Stalker, a loaded buggy, the launch time. The question for a playtest is whether players actually say "one more or go home?" out loud.
- Our likely pacing fault: a long flat valley (walk), a tiny peak (one easy shot), another long flat valley (haul, cut, sell). Valve's planned lull was 30-45 seconds. That number is for a shooter and is not a target for a hunting game, but it shows how short a deliberate lull can be.
- Stalking can fill the walk with tension only if the walk contains signs to read and mistakes to make. Making the walk shorter helps, but making it matter is the real fix.

### Gaps
- No first-hand talk by a push-your-luck designer (Sackson, Moon, Faidutti) was found; those findings rest on secondary sources.
- I found no published study that isolates "losing carried loot" and measures tension or enjoyment.

---

## 4. Meaningful decisions, chores, and game feel versus depth

### Takeaway
A decision is interesting when no option is always right and the player knows enough to choose. No source gives a proven "one choice every N seconds" rule. A loop becomes a chore when the best move is known, the result is certain and only time is being spent. Good feedback strengthens a loop that already works, but too much of it can hurt.

### Cited Findings
- [D] Sid Meier: "Games are a series of interesting decisions." If players always pick the same option, or pick at random, it isn't interesting. "Good decisions are situational" and usually involve a trade-off, such as risk versus reward or short term versus long term. — [Game Developer on GDC 2012](https://gamedeveloper.com/design/gdc-2012-sid-meier-on-how-to-see-games-as-sets-of-interesting-decisions)
- [D] Meier on information: "It's almost worth erring on the side of providing the player with too much information." On pace: too many complex decisions at once overwhelm; sparse simple ones feel dull. — [same](https://gamedeveloper.com/design/gdc-2012-sid-meier-on-how-to-see-games-as-sets-of-interesting-decisions)
- [D] Soren Johnson: "Given the opportunity, players will optimize the fun out of a game." If one style offers "a trickle of reward for little or no risk", players "will inevitably gravitate towards" it. — [Water Finds a Crack](https://www.designer-notes.com/game-developer-column-17-water-finds-a-crack/)
- [D] A dominant strategy "actually takes away choice from a game because all other options are provably sub-optimal". The sweet spot is a decision that is "right in some circumstances but not in others, with a wide grey area". — [same](https://www.designer-notes.com/game-developer-column-17-water-finds-a-crack/)
- [D] How grind appears: easy rewards feel good at first, but the time needed will "slowly seep away the fun per minute, until the game begins to feel like a grind". — [same](https://www.designer-notes.com/game-developer-column-17-water-finds-a-crack/)
- [S] If another pass through a loop does not change the player's mental model, it is "completely redundant and uninteresting". — [Game Developer, Sources of Uncertainty](https://gamedeveloper.com/design/sources-of-uncertainty)
- [D] Jonathan Blow: when difficulty is removed from a game built on difficulty, "we kind of took away the reasons to play", and "fake reasons" such as reward schedules have to replace it. — [Kotaku](https://kotaku.com/jonathan-blow-opinionated-creator-of-two-video-games-5829591)
- [R] Juice: feedback that depended on **success** raised competence, curiosity and effectance (the sense of having an effect). Simply **amplifying** feedback unexpectedly reduced them, possibly because it got in the way of the player's sense of control. The authors tie good game feel to "legible action-outcome bindings and graded success". — [Kao et al. 2024](https://publikationen.bibliothek.kit.edu/1000171104/152952099)
- [R] An earlier Kao study, also in an action RPG, found that no juice and too much juice both hurt experience, play time and performance, while medium and high amounts helped. — [as summarised in a study of juicy audio](https://eprints.staffs.ac.uk/8527/1/3677084.pdf)

### Inferences
- A gun that kills easily at range is a dominant strategy in Johnson's sense. Even players who would enjoy stalking will stop doing it, because shooting is safer and faster. The game teaches them the boring way.
- A quick chore test for each step of our loop (find, approach, shoot, haul, cut, sell). Three "no" answers mean chore:
  1. Could a skilled player do this clearly better than a new one?
  2. Is the best action ever different from last time?
  3. Can it go wrong in an interesting way?
- "Graded success" fits hunting well: clean kill, wounded and running, spooked herd, full miss. Each result should look different and lead to a different next 30 seconds.
- Two separate problems should not be mixed up: the kill lacks uncertainty, and the walking and hauling lack decisions. Better sound, blood or recoil fixes neither.

### Gaps
- I found no reliable source for how many seconds should pass between interesting decisions. Any fixed number would be a rule of thumb.

---

## 5. How do teams test whether a loop is compelling, with few testers?

### Takeaway
Watch what people do rather than what they say. Test early with three to five people per round, change something, and repeat. The strongest cheap signal is voluntary play: nobody asked them to continue, and they did. This is practitioner advice, not a validated measure.

### Cited Findings
- [D] Valve (Mike Ambinder): "Game designs are hypotheses. Playtests are experiments." The goal is fun, "not bug testing", "not game balancing", "DEFINITELY not focus testing". "Get data early, get data often." — [Valve's Approach to Playtesting, GDC 2009](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ValvesApproachToPlaytesting.pdf)
- [D] "Nothing beats direct gameplay observation", because of the "importance of what people do — not what they say". Be cautious with Q&A: "People don't know why they do what they do", and groups anchor each other, so Valve runs a survey first, then individual questions, then the group. — [same](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ValvesApproachToPlaytesting.pdf)
- [D] Brian Cronin (GDC 2026, ultra-small teams) ran 50 one-hour 1:1 tests over Discord in his first year as a part-time solo developer. Rounds of 1-5 people; "in my experience, 3 is enough"; at least one change per test. — [GDC 2026 slides](https://media.gdcvault.com/gdc2026/Slides/Cronin_Brian_PlaytestingProcessForUltraSmallTeams.pdf)
- [D] His four questions, in order: Is the second-to-second gameplay fun? Is the minute-to-minute loop fun? Do players understand what is happening? Do they find the theme, art and world compelling? — [same](https://media.gdcvault.com/gdc2026/Slides/Cronin_Brian_PlaytestingProcessForUltraSmallTeams.pdf)
- [D] His prompts while they play: "What are you feeling now?", "I sense you're a bit frustrated. I'm curious to learn why." Never defend the game, because then testers stop telling you things. — [same](https://media.gdcvault.com/gdc2026/Slides/Cronin_Brian_PlaytestingProcessForUltraSmallTeams.pdf)
- Sources disagree on silence. Cronin says "DON'T BE SILENT" (but don't chat too much). A Carnegie Mellon playtesting guide has the moderator mostly observe silently. (excerpt for the guide) — [Cronin](https://media.gdcvault.com/gdc2026/Slides/Cronin_Brian_PlaytestingProcessForUltraSmallTeams.pdf); [CMU ETC Press](https://press.etc.cmu.edu/file/download/2390/ce819c7d-bd7d-41c3-9ff6-3d7a1904b1d0)
- [D] The same CMU guide says asking "was it fun?" is weaker than letting players stop whenever they like and watching when they do. (excerpt) — [CMU ETC Press](https://press.etc.cmu.edu/file/download/2390/ce819c7d-bd7d-41c3-9ff6-3d7a1904b1d0)
- [R] Researchers use the same idea: "free-choice" continued play when people could do something else. — [Ryan et al. 2006](https://www.rochester.edu/warner/lida/wp-content/uploads/2022/11/02bfe513dd59366750000000.pdf), [Kao et al. 2024](https://publikationen.bibliothek.kit.edu/1000171104/152952099)
- [D] Balatro's first real sign was a friend's unprompted hours after polite reactions to earlier games. — [PC Gamer](https://pcgamer.com/games/roguelike/localthunk-had-made-hobby-games-in-the-past-but-realized-balatro-was-something-special-when-a-friend-revealed-he-had-played-it-for-20-30-or-40-hours)

### Inferences
A test kit for a tiny team, built from the above:
- **The one-hunt test.** A flat field, one animal, one weapon, no quota, shop, hauling or art. Say "play as long as you like, stop whenever". Record how many hunts they do unprompted. If one hunt isn't worth repeating here, nothing around it will save it.
- **Things to count:**
  - unprompted repeat hunts, and minutes until they stop
  - seconds between noticing an animal and the kill or escape
  - share of hunts that end in a clean kill, a wounded chase or an escape
  - minutes with no decision (walking or carrying with nothing to react to)
  - times someone swears, laughs, whispers or holds their breath
- **Things to ask afterwards, one person at a time:**
  1. Tell me about one hunt. (Can they tell a story, or was it "I shot it"?)
  2. When were you most tense? When were you bored?
  3. What would you do differently next time? (No answer means nothing was learned.)
  4. What were you about to do when we stopped?
- **The next-day signal:** did they ask to play again without being asked?
- The user is currently the main tester, and they said "bored" and "chore". By Valve's logic that is already a valid result: the hunt hypothesis failed. More automated tests of whether the loop *works* cannot answer whether it is *fun*.

### Gaps
- No source sets a pass mark for "unprompted replays". Compare builds against each other rather than against a target.

---

## 6. Where is the ethical line between compelling and exploitative?

### Takeaway
Respected designers put the line at intent and at the activity itself: would the player still be glad they played, and would the actions be fun without the reward? A game that is paid for once has no money reason to hold players against their will, so "can't stop playing" should mean "wants to", not "feels they have to".

### Cited Findings
- [D] John Hopson: "Both the actions and rewards must be genuinely fun things for a game contingency to be ethical." "The designer is responsible for the reward system they create and its consequences." He also rejects the "Skinner box" label, since the box is only a laboratory tool. — [Game Developer](https://gamedeveloper.com/design/10-years-of-behavioral-game-design-with-bungie-s-research-boss)
- [D] Jonathan Blow takes the stricter view: "Skinnerian reward scheduling in general... is unethical and games should not do it." In Braid, collectibles come only from solving a puzzle; "unearned rewards are false and meaningless". — [Interview excerpt on Raph Koster's blog](https://www.raphkoster.com/?p=1322)
- [D] Bennett Foddy (QWOP) offers a test: "Are the things that make my game more addictive also things that make my game more enjoyable?" His ideal: "I want them to play intently for a while and then get over it." Games that create craving without pleasure fail the test, and "the onus is on the game designers to make sure their games aren't like this". — [Filmmaker Magazine](https://filmmakermagazine.com/?p=70250)
- [R] "Dark patterns" in games were defined as things used intentionally to cause negative experiences that are against players' best interests and likely to happen without their consent. Time-based examples: grinding and "playing by appointment". (excerpt) — [Chalmers, Zagal, Björk & Lewis 2013](https://research.chalmers.se/en/publication/177148), [deceptive.design](https://deceptive.design/articles/dark-patterns-in-the-design-of-games)
- [R] Counterpoint: Deterding, Stenros and Montola argue that the concept lacks empirical grounding and never states its ethical framework. (excerpt) — [DiGRA 2020](https://eprints.whiterose.ac.uk/156460/1/DiGRA_2020_paper_189.pdf)
- [D] LocalThunk (Balatro) wrote into his will that the game may never be sold or licensed to a gambling company or casino. (excerpt) — [PC Gamer](https://pcgamer.com/games/roguelike/i-hate-the-thought-of-balatro-becoming-a-true-gambling-game-localthunk-is-making-sure-casinos-cant-get-their-hands-on-his-game-even-after-he-dies-by-literally-writing-it-into-his-will)
- [R] Well-being tracked how people play rather than how much. "Have to" play went with worse outcomes (excerpt) — [Przybylski et al. 2009](https://repository.essex.ac.uk/1605/). In 703 US adults on Nintendo Switch (over 140,000 logged hours), how well players felt gaming fitted their life predicted well-being and hours played did not; the result is a correlation, not proof of cause — [Ballou et al. 2025](https://ora.ox.ac.uk/objects/uuid:91f3b2e4-005b-4779-8300-d00b00ec0d96)

### Inferences
- A working rule for us: **strip the money and the unlocks; is the hunt still worth doing?** If not, more rewards would only hide the problem, and by Hopson's, Blow's and Foddy's standards that is the wrong side of the line.
- This matches the project's own rule that everything must feel earned.
- Fine to use: a visible next goal, a natural stopping point after each day, uncertain hunts, rare surprises, a wounded animal to go back for.
- Avoid: daily log-in rewards, timers that punish time away, padding travel or carrying to stretch play time, faked near misses.
- Clean stopping points may help rather than hurt a co-op game: friends need to be able to end an evening and come back.

### Gaps
- No direct statements from Rami Ismail or Adam Saltsman were found. Daniel Cook's 2023 essay on social systems came up but was not read.

---

## 7. Summary of popular claims that are wrong or overstated

### Takeaway
Much "addictive loop" advice online rests on effects that failed, were never tested in games, or were misquoted.

### Cited Findings
- "Players remember unfinished tasks better" (Zeigarnik): not supported; the pull to **resume** is. — [Ghibellini & Meier 2025](https://ideas.repec.org/a/pal/palcom/v12y2025i1d10.1057_s41599-025-05000-w.html)
- "Near misses keep people playing": not supported in direct tests. (excerpt) — [University of Alberta](https://www.ualberta.ca/en/folio/2019/09/near-misses-on-slot-machines-may-not-encourage-continued-gambling-study.html)
- "Match difficulty to skill and they'll keep playing": changed how balanced it felt, not how people played. — [Cutting & Deterding 2023](https://spiral.imperial.ac.uk/entities/publication/a565b0e3-1e01-4814-a842-635dac144d23)
- "Losses hurt twice as much": weak or disputed at small stakes. (excerpt) — [JDM 2022](https://dlab.sauder.ubc.ca/sjdm/journal/22/220414/jdm220414.html)
- "More juice = more fun": amplification alone reduced motivation; feedback tied to success helped. — [Kao et al. 2024](https://publikationen.bibliothek.kit.edu/1000171104/152952099)
- "Halo is 30 seconds of fun, repeated": its author says no 30 seconds is ever repeated. — [Engadget](https://www.engadget.com/2011-07-14-half-minute-halo-an-interview-with-jaime-griesemer.html)
- "Vampire Survivors is slot-machine psychology": reported to apply only to the chests. — [Game Developer](https://gamedeveloper.com/design/vampire-survivors-development-sounds-like-an-open-source-fueled-fever-dream)

### Inferences
- What survives is less glamorous and more useful: an uncertain result, skill that visibly matters, something new to learn each time, a next goal in sight, and friends to share it with.
- Ranked by evidence and fit, the order of work this suggests for our hunt:
  1. Make the outcome of each hunt uncertain but readable.
  2. Give the animal a response, so that a hunt has a middle.
  3. Remove the dominant easy shot.
  4. Put decisions, or nothing, into walking and hauling.
  5. Only then tune rewards, rarity and juice.

### Gaps
- Several papers were seen only as abstracts or summaries because the publisher sites refused access (Nature, Springer, PubMed). Check the originals before quoting exact figures.
