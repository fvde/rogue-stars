# The Loop and the Dark Side (design draft)

Status: **reviewed by the owner 2026-12-05** (the decisions are folded in; the review lives in the Claude doc "The Loop and the
Dark Side"). Build order §6.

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
| **Looping** | — (new) | Fixed paths chained end to end round the whole planet until the last one reaches the first start (no board shape of its own: each stretch is a Fixed path) | The Loop |

- Fixed and Circular runs both take **25–30 rolls** (owner 2026-12-05; measured 27–29).
- **Endless** boards (the segment-by-segment generator that grows as the worm walks) are **deleted** with everything that
  only serves them (§5).
- In code: `BoardShape { Fixed, Circular }` (renamed and the endless shape deleted 2026-12-05; the Looping shape removed the
  same day: The Loop walks Fixed paths in a row, below).

---

## 2. The Loop (replaces the Burrow)

### 2.1 Loop Keys
- A new resource, **Loop Key**: one key enters the Loop once.
- **Never regenerates over time.** Sources, after the Loop is unlocked:
  - the **final daily quest** chest: **1 key**;
  - the **final weekly quest** chest: **3 keys**.
  - → at most **10 keys a week** for a player who finishes every day and the week.
- Burrow Keys and the Burrow's daily attempts are removed.
- No cap on stored keys; no keys in the shop or the season pass.

### 2.2 The path: a wavy ring round the planet
- Owner 2026-12-05: the planet keeps **exactly** a normal level's size and curvature (everything is tuned to it); the path
  winds round it instead of beelining along the equator.
- Built (`RunBoard.GenerateLooping`, `RunTrack.Meander`): one closed ring of `RunTuning.LoopingLapClimb` = 181 climb units —
  the circumference a normal two-dice level's planet has (radius 27.5, unchanged) — each half holding **one normal two-dice
  Fixed path** (~175 tiles on the main path, ~5 splits, 2 minibosses, 3 shops, its arena).
- **One smooth curve first, then the pathways** (owner 2026-12-05): each half is a meander — bends whose heading is a half
  sine (round turns, straight flanks, turn radius ≥ 2.4 tiles), alternating sides of the equator with swings of half the band
  to all of it, big swings curling back a little like a river's, small ones gentle S-steps, an occasional straight; a straight
  where each lair goes and on the equator round the start and the far arena. Its line stays within ±17 lateral units, split
  lanes within ±22 (`LoopingMaxLateral` / `LoopingMaxSplitLateral`; ≈ 46° of latitude). A strict ring traces the same curve
  as grid corridors of four or five cells.
- **The seam** (the lap closing onto the start): a strict ring of an odd lap cannot close on the grid, so it closes one
  lateral cell across (`RunBoard.SeamShift`); the planet spreads that back over the lap (`WorldBoard.GlobeST`, 1/181 of a cell
  a step, invisible). `RunBoard.SeamClear` checks the seam measured round the ring; the ring is laid again when crowded.
- **Splits of three kinds** on every shaped board (owner 2026-12-05: "shortcuts every now and then ... variety in length is
  an interesting strategic element"): a **shortcut** across a bend's neck (at least 8 tiles shorter than the stretch it
  skips; that stretch holds 13+ tiles and may hold a lair or shop — skipping them is the price; the path stays the default
  branch, so auto rolls and bots walk it), a **long way** swinging wide (twice the tiles or more), or a **pocket** beside the
  path. Natural lanes are smooth curves.
- **The start is a big platform** on every path (owner 2026-12-05), room for the boss that comes to sit on it here: a fixed
  path's start moves back along its first heading, a ring's start (a Circular loop's campsite, the Loop's start) sits on a
  straight and its neighbours make room.
- **Two boss paths a lap:** path 1 runs from the start to the far side, where boss 1's arena stands; **path 2 starts on that
  arena** and comes round to the start, where **boss 2's arena** stands.
- **Individual stretches in a row** (owner 2026-12-05: "make sure that the code barely knows it's running in several attached
  stretches … stitched together with added rewards. Anything else will break loop mode whenever we touch the core game"):
  the ring is laid once (`RunBoard.GenerateLoopRing`, kept as `ActiveRun.LoopRing`, its two halves), and every stretch is an
  **ordinary Fixed path** — a copy of its half (a whole lap further round for every time round, the same spot on the planet;
  from the second time round its plain tiles drawn again) put in front of the worm by the same `SetupBoard` a level start uses
  (own tile ids, the boss at its end, rolls and the way to the boss from scratch; `ActiveRun.BoardNo` counts boards). Only
  `RunSystem.Loop.cs` knows the stretches; the client knows only the ring's planet (`WorldBoard.PlaceBoard`: its size, its
  ground) and draws the half not walked as plain path round the planet (`WorldBoard.RingScenery`), so the loop is visibly
  closed from the start.
- The 3D ground (biomes, zones, scenery) uses **one biome per Loop, chosen at random**.
- Built: the ground is made once for the whole lap and **wraps at the seam** (its noise, bed, tones and zones repeat every lap,
  so the last chunk meets the first). Ground meshes, geometry and tiles are never discarded. The **props stream**: a piece's
  sprite and shadow card exist only within 50 along the ring from the worm and go again past 60 (the limb of the radius-27.5
  planet is about 43 away); its particles and lamp already live only near the camera. About half the ring's props exist at once.

### 2.3 Push deeper or go home
- After each boss the **victory screen** offers one big choice:
  - **Push deeper** — the next stretch starts; the run keeps its HP, skills, level and coins.
  - **Return home** — the run ends and pays everything collected so far.
- **A loss loses all of the Loop's rewards** (nothing is banked at a boss).
- **Scaling per push** (k = bosses beaten so far in this Loop):
  - **Enemies, bosses included: × 1.5 per push, compounding** → stats × 1.5^k (1, 1.5, 2.25, 3.4, 5.1, 7.6, …).
  - **Rewards: × (1 + 0.5 s) for stretch s, linear** on the *original* value → the first stretch already pays × 1.5 (then 2,
    2.5, 3, …). This applies to **resources, pulls, Mythic drop chances and Awaken Core chances**.
  - The rewards can be doubled with the daily doubles, by the same rules as normal runs.
- **Start difficulty:** stretch 1 uses the enemy scaling of the **highest main level the player has beaten** (the same as that
  level's own path); the pushes multiply on top.
- **The hard end:** after **20 pushes** no further push is offered; the only button is "**The Loop Dissolves — Well done!**"
  and the run returns home with its rewards.

- **Built (2026-12-05):** `RunMode.Loop` (`RunSystem.Loop.cs`): a Loop Key (`loop_keys`, no regeneration) starts the
  highest main level beaten on the ring with two dice; each stretch is a Fixed path whose boss waits at its end (the far side
  for odd s, round on the start for even s). At each boss the stretch's loot and the level's completion rewards and rolls are banked ×(1 + 0.5 s)
  (currencies but Diamonds), rare drops and an Awaken Core (2 %) at chances ×the same; the choice is `RunLoopPush` /
  `RunLoopReturn` (`RunPhase.LoopChoice`). A push: the next stretch's board (fresh: lairs, shops and the arena open, plain
  tiles re-drawn from the second time round), enemies `RunTuning.LoopEnemyGrowth`^k; HP, skills, level, coins carry.
  After `LoopMaxPushes` = 20 only the way home. A loss (or giving up) pays nothing. No main-level progress. Keys: the last daily
  chest 1, the last weekly 3 (`QuestSystem.ChestRewards`). Client: Portals → "The Loop" tab (rules, scaling table, keys,
  ENTER THE LOOP), the run HUD's stretch line, the choice modal ("The Loop Dissolves — Well done!" at the end), the result
  screen's bosses. Settings → Developer → "Test Loop run (no key)": the same run without key or unlock (dev-tools players).
- **One random biome per Loop** (`ActiveRun.RunBiome`, `RunSystem.RunBiome`): its ground, scenery, art and biome events.
- **Mythic drop chances:** run loot never drops Mythic items (drops stop at Legendary, `CampaignDef.MaxDropRarity`), so
  there is nothing to scale; the Awaken Core and the level's rare drops take the stretch multiplier.

### 2.4 What we want to learn (simulations)
- The question the Loop asks: how far does the worm's build scale, and does the player dare to go deeper?
- New sim scenario **LoopDepth**: the sim players (casual, active, whale) at their progression, a push policy each (e.g. push
  while the worm won the last boss fight with ≥ X % HP left), many seeds; reports the depth reached, wins vs losses, and the
  rewards per key.
- **Guards (tests):**
  - no sim player ever continues a Loop **more than 10 times** (more would mean a game-breaking, infinitely scaling build);
  - the rules never offer a push after the 20th.
- Like every balance guard, a failing Loop depth test is **reported, never tuned to green** (docs/agent-workflow.md).

- **LoopDepth (2026-12-05, `LoopDepthTests`, 60-day Active F2P / Whale, push while ≥ 50 % HP):** F2P 58 Loops from day 18,
  40 % past boss 1 (its normal runs at the frontier win 34 %), deepest 7 bosses, 7 continues; Whale 68 Loops from day 13, 40 %
  past boss 1 (normal runs 46 %), deepest 8 bosses, 8 continues. The guard (≤ 10 continues) holds.

### 2.5 Decisions (owner review)
- Revive: **once per Loop**.
- HP between stretches: **carried as it is**.
- Cost: **only the key**, no stamina.
- Base rewards: the same amounts as the player's latest level, already × 1.5 on the first stretch (a single stretch is worth
  the key).
- **Awaken Cores** are in the Loop's table at **twice the Mythic drop rate**, growing with depth the same way.
- Unlock: main level 46.

---

## 3. Removing the Burrow (done 2026-12-05)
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
- **Unlock:** earlier than today, in the **mid 20s** of the campaign (proposed main level 25). Dark Side level 1 starts at
  the enemy scaling of the unlock level and grows the same way as the campaign, with the modifiers on top.
- Dark Side level n mirrors **main level n's layout and biome**, at the difficulty of main level (unlock − 1) + n.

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
- The switch keeps its state between sessions.

### 4.4 Modifiers: three per level, fixed per level and player
- Every Dark Side level has **3 modifiers**, drawn once per **player and level** (seeded by the player and the level id: the
  same three every time that player plays that level; another player gets another three).
- Shown before the run starts and on the run's HUD.
- The reviewed list (46; dropped in review: Scarce Healing, Restless Boss, Haste, Sluggish, Short Dice, Wild Dice). **E** = uses
  existing mechanics only, **N** = needs a new rule in the battle or the run.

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
| 10 | Withering | The worm loses 5 % max HP every roll on the board | N |
| 11 | No Healing | All healing on the worm's side −100 % | E (HealPct) |
| 13 | Glass Worm | Worm ATK +40 %, worm HP −50 % | E |
| 14 | Thick Skins | Enemy DEF +100 % | E |
| 15 | Swarm | One more enemy in every normal fight | N |
| 16 | Elite Ranks | Every normal fight has an elite | N |
| 17 | Twin Lieutenants | Minibosses come in pairs | N |
| 19 | Enraged Boss | Boss ATK +50 % | E |
| 20 | Boss Regeneration | The boss heals 5 % of its HP every turn | N |
| 21 | First Strike | Enemies always act first in the first round | N |
| 24 | Silenced Aliens | The aliens do not act in battle | N |
| 25 | Grounded Mount | The mount gives no stats and does not act | N |
| 26 | No Hero Skill | The hero's ability is off | N |
| 27 | Rage Drain | The worm starts every fight with 0 rage and gains rage 75 % slower | N |
| 28 | Shieldbreaker | Shields on the worm's side −75 % | N |
| 29 | Thorns | Enemies reflect 20 % of the damage they take | N |
| 30 | Vampires | Enemies heal 25 % of the damage they deal | N |
| 31 | Explosive Deaths | A dying enemy deals 15 % of its max HP to the worm | N |
| 32 | Second Wind | Enemies revive once at 30 % HP | N |
| 33 | Bleeding Path | Every tile the worm passes over costs 2 % HP | N |
| 34 | Hazard Bloom | 30 % more hazard tiles on the path | N |
| 35 | No Shops | The path has no shops | N |
| 36 | Pricey | Shop prices +100 % | N |
| 37 | Poverty | Run coins −50 % | N |
| 38 | Fog | The next tiles' contents stay hidden until the worm is next to them | N |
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

### 4.6 Built (2026-12-05)
- **Levels** (`ContentDb.CampaignBuildDarkSideLevel`): Dark Side n takes main level n's biome, roster, boss and board shape and
  look (`LevelDef.MirrorOf`; `RunBoard.Mirror` swaps X ↔ Y, left ↔ right) at main level (`DarkSideUnlockLevel` 25 − 1) + n's
  threat, fine scaling, run content and completion rewards ×2 (`RewardMultiplier`), two dice, 15 stamina, Data and the 5 %
  Legendary part. Main level 1 is the tutorial: Dark Side 1 mirrors level 2. Unlock at main level 25 (onboarding moved).
- **Modifiers** (`Content.DarkSideModifiers`, `RunSystem.DarkSide.cs`): the 46 reviewed ones, three drawn per player and level
  (FNV hash of player id + level id), never two of a family, never an impossible pair (No Healing with any drain, Glass Worm with
  Bloodletting / Explosive Deaths, Doom Clock with Second Wind / Thick Skins, No Shops / Pricey with Poverty). Built: all but
  **Mirror Match** (not drawn until built). Stats on the fighters (crit / combo / counter off, element damage −75 %, healing,
  shields, rage, lifesteal, crit damage, boss regen; aliens / mount / hero removed), the run (coins, boss ATK, rerolls, drafts of
  2, shop prices, no shops, hazard bloom, cursed chests, Withering per roll, Bleeding Path per tile, swarm / elites / twin
  minibosses, danger, enemy DEF) and the simulator (`BattleSetup.Dark`: First Strike, Bloodletting, Second Wind, Explosive
  Deaths, Overgrowth, Status Immunity, Thorns, Long Statuses; Doom Clock = a 12-round cap). Fog / Lights Out hide the markers
  beyond the next 1 / 3 tiles (client), Lights Out darkens the light.
- **Client:** the home screen's switch (edge tab, "Dark Side" / "Main"; `DarkSideSwitch`, kept on the device): flipping rolls the
  planet a half turn onto its violet night face and crossfades to the invasion sky, then the START is purple, "DARK SIDE ×15";
  the level screen opens on the Dark Side when the switch is on and has the same switch at its top; the level card and its
  details list the three modifiers; the run shows them under the top bar (tap: their effects) with a violet sky and sun.

### 4.5 Decisions (owner review)
- **Two dice.**
- A Dark Side level does **not** wait for its mirrored main level to be cleared.
- **Feats and stars** per Dark Side level, like the campaign.
- Modifiers **stay fixed** (they do not grow with the level).

---

## 5. Removing the endless generator (done 2026-12-05)
- Rules: `RunBoard.Generate` / `AppendSegment` (segments, board layouts and their styles `RunTuning.BoardLayouts`, segment
  themes for endless boards, grid band), `BoardShape.Endless`, the run's growing board, endless roll-limit handling.
- Client: endless branches in `WorldBoard` (e.g. `PlaceBoard`), `TrailLayout`'s curving of endless natural tiles, anything
  keyed on `BoardShape.Endless`.
- Tests: the mechanic tests that run on endless boards (`RunTestKit` sets `Shape = Endless` on main levels) move to Fixed paths;
  endless-only layout tests are deleted.
- Order: last, once the Dark Side and the Loop run on Fixed / Circular / Looping paths (§6), so the game always has a board for
  every mode.

---

- **Done:** `RunBoard.Generate` / `AppendSegment` / `Wrap`, the grid layouts (`BoardLayoutDef`, `RunTuning.BoardLayouts`,
  `InitialSegments`, `BoardLookAhead`, `BranchMinArm` / `MaxArm`, `GridBand`), the growing board (`EnsureBoardAhead`) and the
  boss gliding along it (`SyncBoss`, `BossColumn`); the client's endless branches (`WorldBoard.PlaceBoard`, `TrailLayout`'s
  curving). The mechanic tests run on laps (Circular) now; the endless-only tests are deleted. `RunTuning.SegmentThemes` stays
  (the shaped boards' stretch mixes).
- Found on the way: a board laid again (an attempt that missed its platforms) kept the discarded attempt's mini-game count,
  and a platform's room could remove a counted mini-game tile; both fixed (`RunBoard.GenerateShaped`, `MakeRoom`).

## 6. Build order (proposal)
1. **Prototype the Looping path**: chain Fixed paths round the planet and solve the planet's size; screenshots for the owner.
2. **The Dark Side**: mirrored Fixed / Circular levels, the modifier system (start with the E modifiers), 15 stamina, rewards,
   the switch and its animations, the level screen.
3. **The Loop**: Loop Keys and their quest sources, push / return on the victory screen, the scaling, the 20-push end, the
   LoopDepth simulation and its guards.
4. **Remove** the Burrow and the endless generator; rename Loop → Circular.
5. Server deploy with each rules step.
