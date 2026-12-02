# Invasions v2: three battles, picks between, flee or fight on

Owner brief (2026-12-02): "currently a very boring tap to contribute situation. Instead 3 battles: normal enemies, a miniboss, a boss.
Between them 3 common skill picks, 2 legendary, 1 mythic (each a pick of 3 of that rarity) before the boss. Loot after each battle.
Player may flee or keep battling. Loss means no reward. Strength and reward tiers (e.g. 'Brutal Invasion'). Enemy strength follows
general enemy scaling, matching the latest level the player has beaten. Contribution also counts for the guild: individual rewards
(tier and how far you got) plus guild rewards for how the guild did against 5 other guilds of similar total power. Borrow the choice
events in between. A proper background follows."

## One attempt

An attempt costs 1 Invasion Attempt (3 a day, as today) and is a run in its own mode (`RunMode.Invasion`): the run's worm, skill
picks, choice events, battles, loot and run screen, on a fixed path of steps instead of the dice board.

| Step | What happens |
|---|---|
| Start | 3 Common picks (3 choices each) |
| Battle 1 | regular enemies of the invader; loot; **Flee** (keep the loot) or **Fight on** |
| Between | a choice event (the run's event pool), then 2 Legendary picks |
| Battle 2 | the invader's miniboss; loot; Flee or Fight on |
| Between | a choice event, then 1 Mythic pick |
| Battle 3 | the invasion boss; loot; the attempt ends |

- HP carries between battles (events can heal). A lost battle ends the attempt with **no reward** (no revive in invasions).
- Enemies use the general enemy scaling of the **highest main level the player has beaten**, times the tier's strength.

## Tiers

The player picks the tier before the attempt; higher tiers unlock with the highest main level beaten.

| Tier | Strength | Rewards and score | Unlocks at main level |
|---|---|---|---|
| Invasion | ×1.0 | ×1 | the feature unlock (44) |
| Fierce Invasion | ×1.3 | ×2 | 70 |
| Brutal Invasion | ×1.7 | ×4 | 100 |
| Nightmare Invasion | ×2.2 | ×8 | 140 |

## Rewards and score

- **Loot after each battle:** the battle loot of that main level × the tier's reward multiplier; the boss adds the invasion chest.
  Flee keeps everything so far; a loss loses it.
- **Score** (contribution): battle 1 = 10, miniboss = 30, boss = 60 (100 for a full clear) × the tier's multiplier. Fleeing keeps
  the score of the battles won; a loss scores nothing, like the loot.

## Guild

- The guild's score is the sum of its members' scores in the invasion.
- At its first score in an invasion the guild is placed in a **bracket of 6 guilds** of similar total player power (server).
- When the invasion ends, each guild's rank in its bracket (1st–6th) pays a guild chest by rank, mailed to every member who scored.
- Players without a guild get the individual rewards only.

## What goes

The 20-player groups, the group HP pool and the repelled / overrun lasting modifiers are replaced by the guild brackets.

## Build phases

1. Rules (done: `RunSystem.Invasion.cs`, `ContentDb.InvasionRuns.cs`): `RunMode.Invasion`, the step path, tiers, scaling, picks, events, flee, loot, score event; tests.
2. Server (done: `Invasions/InvasionBrackets.cs`, `CommandService.AfterEventsAsync`): score from the attempt's finish; guild brackets of 6 by power; rank rewards at the end; remove groups.
3. Client: tier choice on the invasion screen, the attempt on the run screen (the owner's background), Flee / Fight on sheet,
   guild bracket standings.
