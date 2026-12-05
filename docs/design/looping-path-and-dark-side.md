# The Loop and the Dark Side (design draft)

Status: **draft for the owner's review** (started 2026-12-05). Nothing here is built yet. Sections marked **Open** need a
decision; the modifier list in §4.4 is a proposal to review line by line.

Owner's brief (2026-12-05): the Burrow and the current Dark Side were never approved as concepts. The Burrow becomes **The
Loop** (a key-gated, push-your-luck dive around the whole planet); the Dark Side becomes the **flip side of the campaign**
(level by level, mirrored, with three brutal modifiers per level). Neither uses the endless board generator, which is removed.

---

## 1. Path types

The game has three board shapes, no others:

| Shape | Today's name | What it is | Used by |
|---|---|---|---|
| **Fixed** | Fixed | A path from the start to the boss's arena; minibosses on the path, a shop before, between and after them | Main campaign (about half the levels), the Dark Side |
| **Circular** | Loop | A closed lap round the boss's platform; the boss comes when its bar (120) is full | Main campaign (the other half), the Dark Side |
| **Looping** | — (new) | Fixed paths chained end to end round the whole planet until the last one reaches the first start | The Loop |

- Fixed and Circular runs both take **25–30 rolls** (owner 2026-12-05; measured 27–29).
- **Endless** boards (the segment-by-segment generator that grows as the worm walks) are **deleted** with everything that
  only serves them (§5).
- Rename in code: `BoardShape.Loop` → `BoardShape.Circular`, new `BoardShape.Looping`.

---

## 2. The Loop (replaces the Burrow)

### 2.1 Loop Keys
- A new resource, **Loop Key**: one key enters the Loop once.
- **Never regenerates over time.** Sources, after the Loop is unlocked:
  - the **final daily quest** chest: **1 key**;
  - the **final weekly quest** chest: **3 keys**.
  - → at most **10 keys a week** for a player who finishes every day and the week.
- Burrow Keys and the Burrow's daily attempts are removed.
- **Open:** a cap on stored keys (none proposed: they are scarce already)? Keys in the shop or the season pass (none proposed)?

### 2.2 The path: round the whole planet
- A Looping path is **Fixed paths chained**: start → path → boss → (push deeper) → the next path starts right behind the boss's
  arena → boss → … until the last path ends **back at the first start tile**.
- Each stretch is a normal Fixed path: same length rules (25–30 rolls), minibosses evenly spread, a shop before, between and
  after them, the boss's arena at its end.
- **The planet grows to fit:** today a bounded board covers at most 85 % of the equator (`WorldBoard.GlobeRingShare`) and the
  planet's radius is solved from the board. A Looping path covers the whole equator, the radius is solved so the chain's total
  length is the circumference, and the last stretch's end meets the first start. Owner: "let's see if this breaks our
  generator, but I'd like to see it" — the first build step is exactly this prototype (§6, step 1).
- **Stretches per Loop:** the number it takes to come round. A first guess: 4 stretches (about 4 × 90 tiles with one die).
  **Open:** a fixed count (e.g. 4) or as many as a planet of a given size needs?
- The 3D ground (biomes, zones, scenery) runs round the whole planet; each stretch may take the next biome of the campaign's
  order. **Open:** one biome per Loop, or a biome per stretch?

### 2.3 Push deeper or go home
- After each boss the **victory screen** offers one big choice:
  - **Push deeper** — the next stretch starts; the run keeps its HP, skills, level and coins.
  - **Return home** — the run ends and pays everything collected so far.
- **A loss loses all of the Loop's rewards** (nothing is banked at a boss).
- **Scaling per push** (k = bosses beaten so far in this Loop):
  - **Enemies, bosses included: × 1.5 per push, compounding** → stats × 1.5^k (1, 1.5, 2.25, 3.4, 5.1, 7.6, …).
  - **Rewards: × (1 + 0.5 k), linear** on the *original* value → 1, 1.5, 2, 2.5, 3, … This applies to **resources, pulls and
    Mythic drop chances**.
- **Start difficulty:** stretch 1 uses the enemy scaling of the **highest main level the player has beaten** (the same as that
  level's own path); the pushes multiply on top.
- **The hard end:** after **20 pushes** no further push is offered; the only button is "**The Loop Dissolves — Well done!**"
  and the run returns home with its rewards.

### 2.4 What we want to learn (simulations)
- The question the Loop asks: how far does the worm's build scale, and does the player dare to go deeper?
- New sim scenario **LoopDepth**: the sim players (casual, active, whale) at their progression, a push policy each (e.g. push
  while the worm won the last boss fight with ≥ X % HP left), many seeds; reports the depth reached, wins vs losses, and the
  rewards per key.
- **Guards (tests):**
  - no sim player ever continues a Loop **more than 10 times** (more would mean a game-breaking, infinitely scaling build);
  - the rules never offer a push after the 20th.
- Like every balance guard, a failing Loop depth test is **reported, never tuned to green** (docs/agent-workflow.md).

### 2.5 Open questions (the Loop)
- Revive: once per Loop, once per stretch, or none?
- HP between stretches: carried as it is (proposed), or a heal at each boss?
- Stamina: does a Loop run also cost stamina, or only the key (proposed: only the key)?
- Rewards: which base rewards (the Burrow paid Gear Cores every floor and rare Awaken Cores on deep floors)? Proposed: a
  stretch pays like the highest beaten main level's clear, × (1 + 0.5 k).
- The Loop's unlock level (the Burrow's was main level 46).

---

## 3. Removing the Burrow
- Delete: Burrow floors, cash-out between floors (`RunPhase.BurrowChoice`), Burrow Keys and attempts, the Burrow portal and
  its levels (`the_burrow_1..10`), Burrow tuning and its client screens. The Loop reuses the "choice after a win" moment.
- Pre-release: no save migration (owner rule).

---

## 4. The Dark Side (replaces the current Dark Side)

### 4.1 What it is
- The **flip side of the campaign's levels**: tuned up, crazier, more stamina, extreme modifiers.
- **Level based**, cleared one by one like the campaign; earlier levels can be replayed.
- **Pathing:** each Dark Side level is the **mirror (left ↔ right) of its campaign level's path**, with a new, crazy lighting
  (a dark, violet sky and sun).
- **Difficulty:** Dark Side level 1 starts at the **enemy scaling of the main level the Dark Side unlocks on** (today main
  level 53) and grows the same way as the campaign, with the modifiers on top.
- **Open:** which campaign level does Dark Side level n mirror — main level n (the first planets again, flipped), or main
  level 52 + n (the level whose difficulty it carries)? Proposed: main level n (its layout and biome), at the difficulty of
  main level 52 + n.

### 4.2 Cost and rewards
- **15 Stamina** a level (main levels 5, Overcharged / today's Dark Side 10).
- **About double the standard rewards** of the main level it carries the difficulty of.
- The **primary source of Data** (as today).
- Today's Dark Side numbers (2.5 × rewards, +45–90 % enemy ATK / HP, −50 % healing, +50 % danger, 2 dice) are replaced by this.

### 4.3 The Dark Side switch (UI)
- After the Dark Side unlocks, a **switch next to the main start button** (home screen).
- Flipping it, animated:
  - the **start button turns purple** and shows the 15 stamina cost;
  - the **planet the worm sits on rolls over to its dark side** (a half turn of the globe, its night face up);
  - the **background crossfades to the dark invasion sky**.
- The **level screen** gets the same switch at its top and then shows the **Dark Side level progress**.
- **Open:** does the switch remember its state between sessions (proposed: yes)?

### 4.4 Modifiers: three per level, fixed per level and player
- Every Dark Side level has **3 modifiers**, drawn once per **player and level** (seeded by the player and the level id: the
  same three every time that player plays that level; another player gets another three).
- Shown before the run starts and on the run's HUD.
- Draft list for review (owner: "draft about 50 different modifiers"). **E** = uses existing mechanics only, **N** = needs a new
  rule in the battle or the run.

| # | Modifier | Effect | Kind |
|---|---|---|---|
| 1 | No Critical Hits | The worm's side cannot crit | N |
| 2 | No Combos | Combo never triggers | N |
| 3 | No Counters | Counter never triggers | N |
| 4 | Fireproof | −75 % Fire damage dealt | E (weather-style weak synergy) |
| 5 | Grounded | −75 % Lightning damage dealt | E |
| 6 | Antidote | −75 % Poison / Radiation damage dealt | E |
| 7 | Clotting | −75 % Bleed damage dealt | E |
| 8 | Thaw | −75 % Ice damage dealt | E |
| 9 | Bloodletting | The worm loses 10 % of its max HP every turn | N |
| 10 | Withering | The worm loses 3 % max HP every roll on the board | N |
| 11 | No Healing | All healing on the worm's side −100 % | E (HealPct) |
| 12 | Scarce Healing | All healing −60 % | E |
| 13 | Glass Worm | Worm ATK +40 %, worm HP −50 % | E |
| 14 | Thick Skins | Enemy DEF +60 % | E |
| 15 | Swarm | One more enemy in every normal fight | N |
| 16 | Elite Ranks | Every normal fight has an elite | N |
| 17 | Twin Lieutenants | Minibosses come in pairs | N |
| 18 | Restless Boss | The boss arrives 30 % sooner (its bar 30 % smaller) | E (AwakeningPct) |
| 19 | Enraged Boss | Boss ATK +50 % | E |
| 20 | Boss Regeneration | The boss heals 5 % of its HP every turn | N |
| 21 | First Strike | Enemies always act first in the first round | N |
| 22 | Haste | Enemy speed +40 % | E |
| 23 | Sluggish | Worm speed −30 % | E |
| 24 | Silenced Aliens | The aliens do not act in battle | N |
| 25 | Grounded Mount | The mount gives no stats and does not act | N |
| 26 | No Hero Skill | The hero's ability is off | N |
| 27 | Rage Drain | The worm starts every fight with 0 rage and gains rage 50 % slower | N |
| 28 | Shieldbreaker | Shields on the worm's side −75 % | N |
| 29 | Thorns | Enemies reflect 20 % of the damage they take | N |
| 30 | Vampires | Enemies heal 25 % of the damage they deal | N |
| 31 | Explosive Deaths | A dying enemy deals 15 % of its max HP to the worm | N |
| 32 | Second Wind | Enemies revive once at 30 % HP | N |
| 33 | Bleeding Path | Every tile the worm lands on costs 2 % HP | N |
| 34 | Hazard Bloom | 30 % more hazard tiles on the path | N |
| 35 | No Shops | The path has no shops | N |
| 36 | Pricey | Shop prices +100 % | N |
| 37 | Poverty | Run coins −50 % | N |
| 38 | Fog | The next tiles' contents stay hidden until the worm is next to them | N |
| 39 | Short Dice | Dice roll 1–4 instead of 1–6 | N |
| 40 | Wild Dice | Every roll is 1 or 6 | N |
| 41 | Reversed Draft | Skill drafts offer 2 options instead of 3 | N |
| 42 | No Rerolls | Drafts and shops cannot be rerolled | N |
| 43 | Cursed Loot | Every chest also adds a curse (a −10 % stat) | N |
| 44 | Danger Rising | Danger grows twice as fast | E (DangerPct) |
| 45 | Elemental Chaos | Enemies resist the worm's strongest synergy by 50 % | N |
| 46 | Status Immunity | Enemies cannot be stunned or frozen | N |
| 47 | Long Statuses | Debuffs on the worm last twice as long | N |
| 48 | Brittle | The worm takes +30 % damage from crits | N |
| 49 | Overgrowth | Enemies gain +5 % ATK every round | N |
| 50 | Doom Clock | A fight not won in 12 rounds is lost | N |
| 51 | Mirror Match | Enemies copy the worm's signature effect | N |
| 52 | Lights Out | The board is dark: only the 3 tiles ahead are visible | N |

- Rules for drawing three: never two of the same family (e.g. two "−75 % synergy" ones), never a combination that makes a level
  impossible by design (e.g. No Healing + Bloodletting at the same time) — the review marks such pairs.
- **Open:** do modifiers scale with the Dark Side level (e.g. Bloodletting 5 % → 10 %), or stay fixed?

### 4.5 Open questions (the Dark Side)
- Dice: two dice like today, or the mirrored level's dice?
- Does a Dark Side level unlock only after its mirrored main level is cleared?
- Feats / stars per Dark Side level like the campaign?

---

## 5. Removing the endless generator
- Rules: `RunBoard.Generate` / `AppendSegment` (segments, board layouts and their styles `RunTuning.BoardLayouts`, segment
  themes for endless boards, grid band), `BoardShape.Endless`, the run's growing board, endless roll-limit handling.
- Client: endless branches in `WorldBoard` (e.g. `PlaceBoard`), `TrailLayout`'s curving of endless natural tiles, anything
  keyed on `BoardShape.Endless`.
- Tests: the mechanic tests that run on endless boards (`RunTestKit` sets `Shape = Endless` on main levels) move to Fixed paths;
  endless-only layout tests are deleted.
- Order: last, once the Dark Side and the Loop run on Fixed / Circular / Looping paths (§6), so the game always has a board for
  every mode.

---

## 6. Build order (proposal)
1. **Prototype the Looping path**: chain Fixed paths round the planet and solve the planet's size; screenshots for the owner.
2. **The Dark Side**: mirrored Fixed / Circular levels, the modifier system (start with the E modifiers), 15 stamina, rewards,
   the switch and its animations, the level screen.
3. **The Loop**: Loop Keys and their quest sources, push / return on the victory screen, the scaling, the 20-push end, the
   LoopDepth simulation and its guards.
4. **Remove** the Burrow and the endless generator; rename Loop → Circular.
5. Server deploy with each rules step.
