# Economy model (Progression) — pull income and long-haul pacing

This page documents the "typical active F2P" income assumptions behind the gacha and hero/mount pacing.
The numbers live in content (`ContentDb.EconomyConfig.F2p`, `ContentDb.GachaConfig`, `ContentDb.HeroConfig`)
and are checked by `EconomyLongHaulTests` (shared/RogueStars.Rules.Tests/Progression). Change both together.

> **Pull currency names (owner, 2026-11-27):** the player sees **Signals** (pull Aliens, `Currencies.AlienTokens`),
> **Schematics** (Blueprints, `BlueprintTokens`), **Crates** (Parts, `PartTokens`), **Crests** (hero events, `HeroTickets`) and
> **Saddles** (mount events, `MountTickets`); singular for 1 ("1 Crate"). Ids, save keys and API fields keep the old names.
> Still open: the pull screen name ("Signals"), the pull type names ("Alien / Part / Blueprint Signal") and the "Alien Signal Beacon".

> **Advancement Plates removed (owner, 2026-11-27):** parts v2 has a fixed level cap per ladder step, so the cap-raise material
> had no use; the currency and its building, the Plate Foundry, are gone (the building for now). Plate rewards became Crates at
> **75 plates = 1 Crate**: a plate was worth ~2 Diamonds (the Plate Foundry made 0.5/h where the Diamond Mine, the same Epic Ore
> building, makes 1/h) and a Crate is one Parts pull = 150 Diamonds. Burrow loot: the plate entry (weight 2, 1–2 plates) is a
> Crate at weight 0.04; Burrow floors 5–10 (1 plate each on completion) roll a 1.5% Crate rare drop each. The alien trait Deep
> Digger keeps Ore and Diamonds. Old saves drop plate balances and the building on load (its tiles free up).

## Income assumptions — active F2P (plays daily, does dailies/weeklies, watches capped ads)
| Source | Per day | Notes |
|---|---|---|
| Diamonds | 300 | quests ~100, Diamond mine ~80, arena/events/login ~120 |
| Share of Diamonds spent on pulls | 60% → 180/day | rest goes to stamina refills, timers, shop |
| Free pull tokens, per pull type | 6 | daily/weekly quests, login cycle, free season track, run drops, 1 ad pull |
| Hero summon event pulls | ~40 per 6-day event | tasks ~24, free pass 10, ad ticket 6 (`F2pIncomeModel.HeroEventPulls`; simulator `--summon`: 47) |

Diamonds for pulls are spent as 10-pulls (1 350 Diamonds) rotating over the three pull types.

## Gacha tuning (per pull type)
- Pull system (docs/design/pull-system.md): flat tiers Common 58.3%, Rare 28%, Epic 9.5%, Legendary 3%, Mythic 1.2% (published
  via `GachaSystem.GetOdds`).
- 1 pull = 1 token or 150 Diamonds; 10 pulls = 10 tokens or 1 350 Diamonds; a 10-pull contains Epic+ (shown on the pull card).
- Fixed, visible pity: "Mythic x/100" (the 100th pull without a Mythic is Mythic) and "Legendary x/40"; no soft or hidden pity.
  Pity is per pull type, shared by all its banners and carried over between banners/weeks. A blueprint / alien result is a
  batch of 50 shards on the shared 10★ table (1 000 shards).
- Weekly themed banners for every type; the featured Mythic takes 50% of Mythic outcomes.
- Alien Signal: ~40% of outcomes are Grain (Common / Rare) and Crests (Epic+); Blueprint Signal ~25% Ore and
  Saddles. Heroes and mounts come from summon events (docs/design/summon-events.md).

## Results (52-week simulation through the real command handlers)
| Metric | Value | Target |
|---|---|---|
| Pulls per type per week | ~45 (42 from tokens, ~3 from Diamonds) | — |
| Mythics per type per week | ~0.75 (1 per ~58 pulls; before the pull system ~1.07 with the hidden pity at 50) | about weekly |
| Shards to hero 10★ | 1 000 (unlock 50, then 50/50/100/100/100/100/150/150/150); a summon event Mythic is 50 shards | genuinely hard |
| Weeks to 10★ via summon events, F2P all-in on one hero | ~78 (seeds 50 / 78 / 84) | many months (test band: 9 months – 3 years) |
| Weeks to 10★, spender (30× Diamonds in that hero's events) | ~9 | clearly faster |

Every hero, mount, blueprint and alien keeps converting duplicates into shards; hero and mount collection
bonuses (per star of every owned hero / per star+awakening of every owned mount) keep extra pulls valuable
after the main hero is maxed.

## Other long-haul curves (content)
- Worm: 500 levels, Biomass cost `80·L^1.5·1.01^L` (>1 billion Biomass to max), +3% HP/ATK/DEF every 25 levels;
  60 talent tiers.
- Parts (`docs/design/parts.md`): 14-step ladder to Mythic SS+2. Below Mythic three parts of a rarity merge into one
  (any def/kind); Mythic+ steps take Legendary+ fodder (fodder points, Legendary = 81 = 1 LE): 2 / 8 / 14 / 24 / 40 /
  70 / 120 / 200 / 340 LE from Mythic to SS+2, own-def copies (Legendary+) 1 / 2 / 3 / 1 for Mythic / S / SS / SS+2 and
  Ore 1.5k ×1.5 per step. Level cap 10 (Common) → 115 (SS+2); Gear Cores from
  part level 10. Five part skills (Epic / Legendary / Mythic / Mythic S / Mythic SS). Awakening: Mythic+, once,
  50 Awaken Cores.
- Awaken Cores (extremely rare): arena shop (200 Arena Medals, 2 per week), repelled high-tier invasions (top 10
  contributors, 4–25%), Burrow floors 9/10 (1% / 1.5%); no routine source. Measured: ~0.6 per week Casual,
  ~1.2 Active, ~2 Hardcore; first awakening ~day 160–300 (Hardcore/Active), ~day 520–580 (Casual).
- Arena Medals: 4 per win, 2 per loss, 20–120 per weekly rank (×1–2.5 by league); arena shop: Awaken Core, part
  tokens, Data, Gear Cores.
- Laboratory: research costs Data; the k-th research level takes h = 1.5 h × 1.0355^k nominal and costs 14 × h^0.75
  Data (19 … 2 464; ≈ 28.7k h and ≈ 95k Data for the whole tree). Data: Dark Side clears 24 × 1.025^(i−1) × 2.5 (levels 1–150; 60 … 2 400;
  endless levels past 150 follow threat^α, see "Endless campaign rewards"),
  daily chests 20/day, weekly chest 100, Laboratory unlock 60, arena shop 300 per 50 medals.
- Biomass: portal runs are the main source — completion (120 + 30·i) × portal scale, loot 45–90 × scale, and the
  **daily Biomass surge**: the first 3 won portal runs (Normal/Overcharged) of each reset-day pay their Biomass ×2
  (`RunTuning.DailyBiomassBonusRuns/Mult`; ×4 before the biome design of 2026-11-28), so short sessions also get much of
  their Biomass from runs. It multiplies after the biome reward: a Biomass biome on a surge run pays ×4. The surge only
  exists once Biomass has a use (`RunSystem.BiomassSurgeActive` = `RewardGate.CurrencyHasUse(Biomass)`: City or Worm
  Level unlocked): before that no surge run is consumed and no surge counter or text is shown. City farms
  (Biomass Farm 30/h, Spore Vats 75/h, half of before) are the secondary source; the daily point chest pays 2 000.
  Sinks: worm levels, talents, buildings (no laboratory).
- Mounts: mount summon events (docs/design/summon-events.md, pull-system.md): a batch of 50 shards unlocks a mount, stars to 10★
  on the shared table (1 000 shards), shards only (Mount Cores are gone; their sources pay Fuel: mount events, Burrow floors 6+,
  the Dark Side 300–1 200 per clear, the guild shop).

## Endless campaign rewards

The main campaign and the Dark Side never end (`ContentDb.Campaign.cs`): main level n (each its own portal and biome)
and Dark Side level i are generated from their number on the same threat curve; the rewards follow **chapters** of 10
levels (chapter i = levels 10i + 1 … 10i + 10, no biome or portal attached) as the old portals of 10 did (levels past 240 add 0.06 threat steps each,
forever). All numbers are `CampaignDef` fields.

**Threat.** Main level n sits at t(n) = n − 1 (n ≤ 30), then +0.4 / 0.3 / 0.12 / 0.12 / 0.1 / 0.08 / 0.07 per level for
30-level bands, then t(n) = 64.7 + 0.06 · (n − 240). Enemies scale with M(t) = 1.075^t · (1 + 0.05 t). No biome is
harder or easier (biome design, 2026-11-28): the old family offsets (void −25%, glacier −20% from level 401) are gone and
the void roster sits on the standard role budget.

**Biome reward ×2** (biome design, `LevelDef.BiomeResource`, `CampaignDef.BiomeRewardMult`): every main level doubles its
biome's resource on a won run — the completion line, its share of the 3 completion loot rolls and of every reward chest
found in the run. A resource without a completion line adds one guaranteed roll first: Grain 20–40, Fuel 10–20, Hero XP
15–30, Gear Cores 1–2 × round(S) (the loot table's ranges), Data 10–20 × round(S) (`BiomeDataRollMin/Max`; Space Station,
Neon City), so it pays 2× that. Event biome chests (`RunTuning.BiomeChestRange`) are already the doubled roll and are not
doubled again. Never doubled by the biome: Diamonds, Crates, Signals, Schematics, milestone / bonus chests, the first-clear
part, feat Diamonds. With 8 live biomes (Ore: Lava Fields; Fuel: Gas Giant, Toxic Swamp; Gear Cores: Shipwreck; Grain:
Cloud Isles, Alien Jungle; Data: Space Station; Biomass: Seabed) a resource in k of the n rotating biomes gains ≈ k/n of its
completion income plus the guaranteed rolls.

**Per-run currencies** (Biomass, Ore, Grain, Fuel, Hero XP, Gear Cores on main levels; Data on the Dark Side) are
multiplied by the chapter's reward scale S:

- chapters 1–50 (levels 1–500, unchanged): S(i) = i + 1 (≈ threat^0.43–0.55 there);
- chapter i ≥ 50 (levels 501+): **S(i) = 50 · (M(t(10 i + 1)) / M(t(491)))^α with α = 0.7** (`EndlessRewardExponent`);
- completion pays (120 + 30 k) · S Biomass and (40 + 10 k) · S Ore on step k of the chapter; loot currency ranges are
  × round(S); every event / Treasure Pod reward chest adds 10% of the level's completion Biomass / Ore / Data / Fuel
  (playtest 0.1.325, `RunTuning.RewardChestCompletionPct`: ≈ +5–20% Biomass per won run at ~0.8 loot opportunities per
  run); the biome reward (×2 of the biome's resource, see above), the daily Biomass surge (first 3 won portal runs ×2),
  Overcharged ×1.8, the double-reward ad and the
  run_reward modifiers apply on top as before;
- Dark Side level i > 150: Data = Data(150) · (M(t_d(i)) / M(t_d(150)))^α (× 2.5 level multiplier), t_d(i) =
  t(40 + 3 (i − 1)) − 5. Fuel (1 200) and Diamonds (8) per clear stay flat.

Why α = 0.7: rewards must grow more slowly than threat (otherwise farming old levels would out-pace the curve) but fast
enough that an upgrade keeps costing about the same number of runs as the player climbs. Measured with the simulator
against the real sinks (cost of the cheapest next worm level / building / part level / mount level / research ÷ the
reward of one won frontier run; Hardcore Whale, 3 seeds, 1 095 days; the α sweep ran before the late glacier offset):

| Worm level (Biomass), runs per upgrade | 200–299 | 300–399 | 400–499 | 500–599 | 600–699 |
|---|---|---|---|---|---|
| α = 0.4 | 48 | 54 | 62 | 87 | 98 |
| α = 0.55 | 48 | 54 | 62 | 79 | 79 |
| α = 0.7 | 48 | 54 | 62 | 69 | 74 |
| **α = 0.7 + late glacier −20% (final)** | 48 | 54 | 60 | **65** | **64** |

α = 0.7 continues the gentle drift of the (unchanged) levels 200–500 instead of a jump at level 500 and then flattens;
part levels stay at ~5–7 runs of Ore and ~70–120 runs of Gear Cores, mount levels ~250–500 runs of Fuel, research
~2 Dark Side clears of Data. Buildings are the exception: their cheapest remaining upgrade climbs from ~10 runs of
Ore (levels 300–399) to 27 / 66 / 126 because the city approaches its level caps (×1.2 per level, average level 30+ of
max 32) — a sink running out, not a reward gap. Past ~650 the threat slope, the reward growth per level (S × 1.035 per chapter) and the
geometric sink curves are all constant, so the ratio stays where it is. The campaign pace itself barely depends on α
(Hardcore Whale level 650 at day 1 095 for α 0.4…0.7): late progress is power-gated by maxed collections, not by run
currencies. Details: `docs/balance/progression-report.md` ("Endless campaign").

**One-time milestones** (first Normal clear only, `LevelDef.FirstClearRewards`; never paid again; the double-rewards ad doubles them like every reward the result screen lists, playtest 0.1.359):

- every 10th main level: **milestone chest** = Diamonds 5 · round(10 · (1 + n/500)) and 1 + ⌊n/500⌋ token of each pull
  type (Part, Blueprint, Alien);
- every 50th main level: **bonus chest** instead = the chest × 4.

**Item drops** (parts, runes, blueprints, aliens from run loot) of chapter i ≥ 50 gain 1 + ⌊(i − 50)/25⌋ rarity tiers
(levels 501–750 +1, 751–1000 +2, 1001+ +3), **capped at Legendary**: Mythic stays pulls/merges only.

**Feats** pay 10 Diamonds each, 3 per level, on every level forever.

| Main level | threat t | enemy × M(t) | S | Biomass / run | Ore / run | Fuel / run | Gear Cores / run | Dark Side level | Data / Dark clear | item drops (lowest tier) | chest at n + 10: 💎 / tokens each | bonus chest at n: 💎 / tokens each |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 100 | 51.2 | 144 | 10 | 3 453 | 1 129 | 36 | 2.7 | 21 | 98 | Common | 60 / 1 | 240 / 4 |
| 250 | 65.3 | 480 | 25 | 8 633 | 2 822 | 89 | 6.7 | 71 | 338 | Common | 75 / 1 | 300 / 4 |
| 500 | 80.3 | 1 669 | 50 | 17.3k | 5 644 | 179 | 13.4 | 154 | 2 478 | Common | 100 / 2 | 400 / 8 |
| 1000 | 110.3 | 19k | 275 | 94.8k | 31.0k | 980 | 73 | 321 | 13.8k | Epic | 150 / 3 | 600 / 12 |
| 2000 | 170.3 | 2.12M | 7 468 | 2.58M | 843k | 26.7k | 2 002 | 654 | 376k | Legendary | 250 / 5 | 1 000 / 20 |

(Since the ~30-roll runs (GDD §3.3; ~23 rolls since 2026-11-27) ordinary tiles pay no account loot; the scattered tile loot of the old short runs
(~0.3–0.8 items per run) moved into a third completion loot roll, and at most 3 risky opportunities per run add more for
players who take the risk. Runs take ~2.5 minutes instead of ~1, so an active player plays fewer runs per day and the
daily income stays near the old model — see docs/balance/progression-report.md, "Run length".)
(Per run = completion + the 3 completion loot rolls, expected value, averaged over the chapter's 10 levels, before the
surge/ads; Dark Side level = the one sitting at that main level. Regenerate with
`dotnet run --project tools/RogueStars.Sim -c Release -- --reward-table`.) From level 100 to 2000 the threat grows
×14 700 and per-run currencies ×750. Milestones add ≈ 2% to a year's Diamonds and pull tokens for an active player
(Active F2P: ~23 chests/bonuses in year one ≈ 2 100 Diamonds and ~34 tokens per pull type).

**State and memory:** generated levels (and their portals) live in a bounded cache (`ContentDb.GeneratedCacheLevels`, regenerated
identically on demand); per-level progress more than 100 levels behind the best clear is folded into one byte per level
(`RunState.MainArchive` / `DarkArchive`, nothing for a fully completed prefix).

The full meta-progression (every system, 9 player profiles, 2 years) is simulated by `tools/RogueStars.Sim`; see
`docs/balance/progression-report.md` for the curves, walls and the balance pass that set the numbers above.

## Rewards follow use (GDD §13.1)

Rewards without a use wait in the reward stash and are released when the use unlocks; free sources keep at most a small
cap per currency (`RewardUseDef.StashCap`), paid/explicit sources everything. The caps are sized from the first sinks
after each unlock and checked with the simulator (`--unlocks`, `--inventory`; `--variant stash_<id>_<cap>` /
`open_<id>` / `no_reward_gate` to experiment): Biomass 5 000 (a few worm levels), Ore 1 000, Grain 2 000, Fuel 4 000, Hero XP
3 000, Data 100, Gear Cores 200, tokens 30 per pull type (three 10-pulls on the Signal's first day),
Runes 5. With caps of 10 tokens the binge bot lost 3–7 main levels in weeks 2–4 (fewer early pulls); at 30 it is within
noise of uncapped. The surge no longer multiplies stashed Biomass: before Biomass has a use there is no surge (the
binge player's day-1 surge Biomass used to be mostly dropped by the cap anyway); it starts paying the day the City or
worm levels unlock. The 60-day guard bands
(`ProgressionGuardTests`) hold unchanged.

What a new F2P player owns at the end of day 1 / 3 / 7 (median of 15 seeds, `--inventory`; before = the commit before the
reward gate):

| Profile | before: currencies in the wallet (day 1) | after (day 1) | after: stash waiting on day 7 |
|---|---|---|---|
| Casual | 14 (Biomass 7.6k, Grain 368, Fuel 300, Data 20, 3 token types, tickets, keys, attempts...) | stamina 100, Diamonds 810, Ore 143 | Fuel 2.2k, Grain 222, Hero XP 108, Data 80, tokens 8–27, tickets 5, keys 2 |
| Active | 15 | stamina, Diamonds 1.1k, Ore 123, Gear Cores 105 | Fuel 3k, Hero XP 1.2k, Schematics 15, tickets 5, keys 2 |
| Hardcore | 15 | stamina, Diamonds 1.2k, Ore 166, Gear Cores 116 | Fuel 4k (cap), Hero XP 3k (cap), Schematics 18, tickets, keys |

Main level (median): Casual 3 / 8 / 11 (before 3 / 10 / 14), Active 8 / 13 / 23 (8 / 14 / 23), Hardcore 10 / 18 / 25
(10 / 18 / 26) on day 1 / 3 / 7. The casual gap is mostly the bot no longer building the Biomass Farm on day 1: the rules
did not gate `CityBuild`, so the bot used the City days before the client shows it; the farm blueprint now arrives with
the City unlock (`--variant open_blueprint,open_biomass,open_ore` restores 14).

## Real money buys only Diamonds (owner, 2026-11-29)

Real money buys Diamond packs (`diamonds_60` … `diamonds_8000`), the pure-Diamond gift week and the passes / funds / No Ads.
Every bundle with anything besides Diamonds (Crates, Signals, Schematics, Stamina, Ore, Fuel, Gear Cores) is priced in Diamonds
(`ProductDef.PriceDiamonds`, bought with `ShopBuyOffer`, no store product; the shop shows it on the blue Diamond price button).
Contents are unchanged. Price = the Diamonds inside (a rebate) + about half the shop value of the rest (Crate / Signal /
Schematic 150, Stamina 30 per 50, Fuel 0.1, Ore 0.02, Gear Core 1.5 Diamonds), rounded to a multiple of 50. A bundle never pays
back as many Diamonds as it costs (tested), so the looping rolling chain cannot mint Diamonds.

| Offer | Contents | Was | Now |
|---|---|---|---|
| Wriggle Starter (`starter_worm`, once) | 300 Diamonds, 10 Crates, 60 Stamina | $0.99 | 1 000 Diamonds |
| Explorer Starter (`starter_explorer`, once) | 900 Diamonds, 10 Schematics, 10 Signals, 5 000 Ore | $4.99 | 2 500 Diamonds |
| Rolling Offer 2 (`rolling_main_1`) | 250 Diamonds, 5 Crates | $1.99 | 600 Diamonds |
| Rolling Offer 4 (`rolling_main_3`) | 650 Diamonds, 8 Schematics | $4.99 | 1 200 Diamonds |
| Rolling Offer 6 (`rolling_main_5`) | 1 400 Diamonds, 15 Signals | $9.99 | 2 500 Diamonds |
| Weekend Fuel Flash | 3 000 Fuel, 150 Diamonds | $2.99 | 300 Diamonds |
| Midweek Ore Flash | 8 000 Ore, 80 Gear Cores | $1.99 | 150 Diamonds |
| Crate Gift Week | 5 Crates, then 3 Crates + 3 Schematics a day for 7 days | $9.99 | 3 500 Diamonds |

Still real money and open for an owner call: the summon event packs (Crests / Saddles + Diamonds) and passes, Monthly / Season
Pass, funds, No Ads. `starter_worm` left the initial Play Console set (`PlayCatalog.InitialProductIds`).

## Levers
- Mythic frequency: tokens per day, the Mythic weight (1.2%) and `MythicPity` (mean pulls per Mythic ≈ (1−0.988^100)/0.012 ≈ 58).
- Hero / mount pacing: summon event Luck max and Mythic weight, featured shard amounts, exchange limits, task targets and pass
  tickets (`ContentDb.SummonEvents`); the shared star table `ContentDb.ShardStars` (pull system).
- Part pacing: `PartMergeRecipe.FodderPoints/SameDefCount/Ore` per rarity; part power: `PartRarityDef.StatMultiplier`,
  `PartsConfig.SkillPowerScale` (0.25; awakened 0.3).
- Awaken Cores: arena shop price/limit, invasion chances, Burrow rare-drop chances.
- Laboratory: `LabTuningDef.BaseHours/Growth/DataBase/DataExponent`, `CampaignDef.DarkSideDataBase/Growth`, chest Data.

## Early run balance (integration with the Run workstream)
Runs use the real Progression loadout (the Run fallback worm stats are only a safety net and no longer trigger).
Worm base stats were raised to HP 900 / ATK 90 / DEF 20 / Speed 100 / Crit 5% (was 500 / 50 / 20 / 100 / 0%) so the
starting worm matches the Run threat curve. Auto-play win rates over 30 seeds (fresh starter kit, parts equipped):

| Worm level | Level 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| 1 | 100% | 87% | 40% | 0% | 0% | 0% | 0% |
| 4 | 100% | 100% | 63% | 50% | 7% | 0% | 0% |
| 8 | 100% | 100% | 100% | 90% | 57% | 37% | 3% |

So the first levels are won most of the time, levels 4–6 are a soft wall, and a few worm levels bought with the
Biomass those runs pay overcome it. `RunIntegrationTests.NewPlayer_AutoPlays_ToLevel3_WithUpgradesBetweenRuns`
checks that a new player reaches level 3 within 25 auto-played runs while spending rewards between runs.
