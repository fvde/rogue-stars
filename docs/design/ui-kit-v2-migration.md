# UI kit v2 migration: inventory, scaffold, batches

Goal (owner, 2026-11-28): run every screen and overlay through the UI kit and lift the whole UI to the level of the home screen.
Phase 1 (this document, the scaffold and the old-helper delegation) builds the shared foundation; phase 2 migrates the screens in
the five batches below, in parallel. Kit spec and layout rules: [ui-kit-v2.md](ui-kit-v2.md). Before screenshots of every screen:
the scratchpad `uikit-review/before/` folder (`inv_*` = `UiInventoryShowcaseTests`, plus the run, summon, worm, city, loading and
slice showcases). New kit pieces the owner still has to approve: the review document `uikit-review/review.md`.

**Kit v3 (2026-11-29):** the owner's kit v3 replaces kit v2 everywhere ([ui-kit-v3.md](ui-kit-v3.md)). Step 1 imported it and
retargeted the scaffold, the home and the delegating old helpers behind `KitTheme.V3` (default on), so every phase-2 batch below now
targets **v3**: build with the same `KitV2.*` scaffold calls (they draw v3), use `KitV2.Button` styles (Primary gold, Secondary blue,
Danger red, Neutral gray, Positive green, Premium purple), `KitV2.Toggle` / `Checkbox`, `KitV2.IconButton` for v3 icon buttons, and
load any other v3 piece by id (`Kit3Art.Get("05_panels/frame_gold")` + `Kit3Art.Apply`). Kit v2 sprite ids without a v3 counterpart
(bars, skill tiles, pips, part tiles, speed button) stay v2 until the gap below is filled. "v2 piece" in the tables below now means
"the scaffold piece", which draws v3.

Paths are relative to `client/RogueStars/Assets/Scripts/`.

## Already kit v2 (the quality bar)

Home (`HubScreen`, `KitV2Home`, `HubKit` internals, the nav `KitV2.Nav`, the home-hosted `ResourceBar.BuildKit`), the worm screen's
top bar, stage, power plate, stat bars, feature band and tabs (`WormScreen`), the parts inventory (`GearScreen.BuildInventory`,
`PartTileView`), the battle HUD (`BattleHud`) and most of `BattlePlaybackScreen`, the loading screen (`LoadingScreen`). Two home
pieces are still HubKit, not kit v2: the "More" modal (`HubScreen.ShowMore`) and the tutorial guide card (`HubScreen.BuildGuide`);
they belong to the home owner.

## Scaffold (phase 1, `Ui/Kit/KitV2Screen.cs`, `Ui/Kit/KitV2Dialog.cs`)

Every piece is built from approved kit sprites (`KitArt.Get`) with the board fallback when a file is missing, and follows the
layout rules (`BarIcon`, `IconLabel`, `Badge`). Sheets: `KitV2ScaffoldShowcaseTests` (`kit_scaffold_1..5`, rendered to the scratchpad `uikit-review/scaffold/`); behaviour:
`KitV2ScaffoldTests`.

| Piece | API | Kit art | Notes |
|---|---|---|---|
| Screen top bar | `UiScreen.KitHeader => true` (uses `KitV2.ScreenBar` + `KitV2.ScreenBarPills`) | `topbar`, `round_button`, `currency_pill`, `plus_button` | 1080 x 237 like the home's bar. Row 1: round back (24, 26, 104), title 58 px (shrinks, then "…"), round "?" top-right (shown once an intro feature is unlocked). Row 2: subtitle left, up to 3 currency pills right-aligned (the app's `ResourceBar` builds them: same names `ChipBg:` / `Chip:` / `Timer:`, taps, fly-to targets). The screen covers the old app bar; the menu backdrop shows under it. |
| Round buttons | `KitV2.RoundButton`, `BackButton`, `HelpButton`, `CloseButton` | `round_button` | Chevron and cross are code-drawn white bars with a navy rim; "?" is outlined text. |
| Screen title | `ScreenBar` row 1 (`ScreenTitleSize` 58) | — | Paytone One, the one thin outline (`Ui.Outlined`). |
| Section header | `KitV2.SectionHeader(parent, text, right)` | `grid_header` | 96 tall, title 44 left, optional right text (count, timer). |
| Content panel | `KitV2.Panel(parent, title)` → content column; `KitV2.PanelSkin(img)` | `grid_panel` (+ `grid_header` band) | Warm brown, the inventory's panel. |
| List row | `KitV2.ListRow(parent, icon, title, detail, out right, tileRarity, onTap)` | `feature_band`, `tile_*` | 164 tall: icon on a rarity tile, outlined title, navy detail line, right slot for a button / chip. |
| Card (grid) | `KitV2.Card(parent, icon, label, onTap, w, h, badge, locked, active)` | `nav_tile` / `nav_tile_active` | Icon over label (`IconLabel`), "!" badge, lock. |
| Tabs | `KitV2.Tabs(parent, labels, selected, onSelect, badges, height, prefix)` → `UiTabBar` | `tab_active`, `tab_inactive` | Select swaps the art (`UiTabBar.Look`). |
| Progress bar | `KitV2.ProgressBar(parent, value, label, fillId, height, icon)` → `UiBar` | `hp_frame` + `hp_rage_yellow` / `hp_red` / `hp_shield_blue` | Icon in the bar icon slot. |
| Buttons | `KitV2.Button(parent, label, onClick, KitButtonStyle.Primary/Secondary, w, h, interactable, font, icon)` | `button_small_yellow`, `button_small_blue` | Named "Button:" + label. Disabled = grey face, faded caption (`KitButtonLook`). |
| Confirm / cancel pair | `KitV2.ButtonPair(parent, confirm, onConfirm, cancel, onCancel)` | as above | Cancel (blue) left, confirm (yellow) right. |
| Dialog | `KitV2.Dialog(layer, title, buildBody, buttons, width, onClose)`; `KitV2.Confirm(...)` | `grid_panel`, `grid_header`, buttons, `round_button` (close) | Names kept: `Modal:<title>`, `Box`, `Header/Title`, `Body`, `Buttons/Button:<label>`. Button style from the old colour (`StyleOf`: accent / gold / good → yellow, the rest blue). |
| Toast | `KitV2.Toast(parent, pos, text, icon)` | `hud_pill` | `RunFx.Toast` animates it. |
| Tip bubble | `GameFeedback.Tip` / `Error` (`KitV2.PillSkin`) | `hud_pill` | Text tinted towards the accent (errors read red). |
| Tooltip | `KitV2.Tooltip(parent, title, body, width, below, accent)` | `nav_tile` | Navy box with a code tail; caller positions it. |
| Reward slot | `KitV2.RewardSlot(parent, icon, amount, size, rarity, state)` | `tile_*`, `pip_lock` | States open / ready (lime glow) / claimed (dim + check) / locked (kit lock). |
| Status chip | `KitV2.StatusChip(parent, text, color, height)` | `timer_chip` | "Lv 12", "EQUIPPED", "3 / 10". |

### Old helpers that now draw the v2 piece (lift every caller at once)

| Old helper | Now | Callers lifted |
|---|---|---|
| `Ui.Modal` (and `UiScreen.Modal`) | `KitV2.Dialog` | ~30 popups: profile, resources, currency explainer, stamina, help topics, pause, part confirms, level details, mail, odds, … |
| `Ui.TabBar` | `KitV2.Tabs` (names "Button:" + label) | Portals modes, Parts / Runes, Arena, Guild, Reactor, Settings jump |
| `Kit.TabChips` | `KitV2.Tabs` (names "Tab:" + label, "!" badges) | Shop sections, Quests, Aliens footer, Lab, run skills book |
| `Kit.BackButton` | `KitV2.BackButton` | the old screen header on every secondary screen, the lab's bottom bar |
| UiScreen "?" help button | `KitV2.HelpButton` | every screen with intro features |
| `Kit.Ribbon` | `KitV2.SectionHeader` (name "Ribbon:" + text) | Shop, Passes, Quests, Aliens, Lab, worm Levels / Talents |
| `Kit.Card` (Card, Raised) | `KitV2.PanelSkin` (`grid_panel`) | Quests, Passes, Lab, worm tabs, Aliens |
| `Kit.Button` (all but Danger) | `KitV2.Button` (Primary / Gold / Positive yellow, the rest blue) | Shop, Passes, Aliens, Quests, worm Levels |
| `Kit.LevelBadge` | `KitV2.StatusChip` | Aliens, Lab, Passes, Quests, worm track |
| `Kit.ProgressPill` | `KitV2.ProgressBar` | Aliens, Quests, Passes |
| `Kit.RewardSlot` | `KitV2.RewardSlot` | Passes |
| `RunFx.Toast` | `KitV2.Toast` | run outcome toasts |
| `GameFeedback` tip / error bubble | `KitV2.PillSkin` | every Tip / Error |
| `Kit.NotifyDot`, `SummonKit.Badge`, `Kit.CurrencyChip`, `Kit.StatPills` | (earlier) `KitV2.Badge`, `currency_pill`, `stat_bar` | — |

Not delegated on purpose: `Ui.Button` (164 call sites in every colour; the kit only has yellow and blue faces, so a global swap
would mix kit and code faces on one screen; phase 2 replaces the calls per screen, and the neutral tintable face from the review
covers green / red / grey), `Ui.Card` (tinted per caller: rarity, warnings), `Kit.Pill` (colour carries meaning), `Ui.Sheet` (each
caller paints its own box; the part sheets are already navy).

## Inventory

Kind: S screen, T tab, M modal, Sh sheet, O overlay, H HUD, To toast, Tt tooltip, B banner, C coach, L loading. "Today": the
helpers it is built from. "Kit v2 target": what phase 2 should build it from (scaffold names above). Shots: `before/<name>.png`.

### Run (batch 1)

| Entry | Kind | Builder | Today | Kit v2 target | Shot |
|---|---|---|---|---|---|
| Run board, bottom controls | S | `RunScreen.cs:355` Build, `Controls` 1133 | SliceKit pills, code roll button, `PlaySpeed.BuildChip` | `speed_button`, `start_button` (roll), `round_button` (skills book, auto), `KitV2.CountChip` | `1080_board`, `sc_board` |
| Run HUD strip, boss rail | H | `SliceHud.cs:141`, `BossRail` 281 | SliceKit pills, code cog / level circle | `BattleHud` pieces: `hud_pill`, `hp_frame` + `hp_red`, `level_hex`, `KitV2.SettingsButton`; rail: `pip_strip` upright or code | `1080_board_hud` |
| Speed chip | H | `PlaySpeed.cs:80` | code pill | `speed_button` | `1080_board_footer` |
| Dice, landing popups, run toast | O / To | `RunFx.cs:319`, `FloatText` 172, `Toast` 217 | code dice, outlined text | dice stay code; toast = `KitV2.Toast` (done) | `1080_board_rolling` |
| Floor banner | B | `RunScreen.cs:126` → `RevealBanner.cs:19` | code band | `quick_band` strip + outlined text | — |
| Coach marks | C | `CoachMarks.cs:68` | cream bubble, ring, hand | tooltip (`KitV2.Tooltip`) or the proposed speech bubble | `lu_*` (LevelUnlocks showcase) |
| Pause / abandon, burrow, event fallback | M | `RunScreen.cs:1273`, 1947; `Decisions.cs:53` | `Ui.Modal` | done (dialog) | — |
| Skills book (+ stats) | M + T | `RunScreen.cs:1970`, `RunStatSheet` | `Ui.Modal`, `Kit.TabChips`, `SkillTileView` | done for frame / tabs; skill tiles = `skill_tile` | `1080_skills_tab`, `1080_skills_stats` |
| Skill tooltip | Tt | `SkillTileView.cs:173` | dark rounded panel, tier rim | `KitV2.Tooltip` (tier colour as accent) | `s2_levelup_tooltip`, `s3_battle_tooltip` |
| Level-up draft, Mythic choice, signature pick, train / offering picker, signature reveal | O | `RunScreen.cs:1756`, 1819; `Decisions.cs:172`, 236, 365; `SliceCards` | `SliceCards.Overlay/Header/Card/Reroll`, code ribbons | dim + proposed `banner_ribbon` title, cards on `feature_band` (cream) with `tile_*` / `skill_tile` icon, `KitV2.Button` reroll | `1080_levelup_draft`, `1080_mythic_choice`, `1080_signature_pick` |
| Chest intro / reveal | O | `Decisions.cs:300` | chest art, code glow | `banner_ribbon` + `KitV2.Button` | `1080_mythic_chest`, `sc_chest` |
| Revive | O | `RunScreen.cs:1865` | paper card, code buttons | `KitV2.Panel` + `ButtonPair` | `1080_revive` |
| Event scene, vendor, outcome sheet | O / Sh | `Decisions.cs:94`, 142, 406; `RunScenes` | code title band, paper sheet, option tiles, vendor cards, speech bubble | `grid_header` band, `feature_band` paper, option tiles on `nav_tile_active`, `KitV2.Button` | `1080_event_card`, `1080_event_vendor`, `1080_outcome_sheet`, `1080_campfire` |
| Run shop | O | `Decisions.cs:637` | vendor frame, code price signs, sold stamp | `button_small_yellow` price buttons with `icon_run_coin`, `feature_band` cards | `1080_shop`, `1080_shop_hurt_sold_poor` |
| Quest visitor, story so far | O / M | `RunScreen.Quests.cs:22`, 107 | code stage, option cards | as event scene | `1080_quest_m04` |
| Minigames | O | `MinigameHost.cs:51` | own title / timer / score chrome | `ScreenBar`-like strip, `ProgressBar`, `StatusChip` | (MinigameShowcase) |
| Run result | S | `RunResultScreen.cs:69` | own backdrop, crest, ribbon, code reward strip and buttons | `banner_ribbon`, `KitV2.RewardSlot`, `StatusChip`, `start_button` / `KitV2.Button` | `1080_result_victory`, `1080_result_defeat` |
| Dead code | — | `RunHud.cs` (no caller), `RunScreen.LootModal` 1956 | — | delete | — |

### Battle, portals, onboarding (batch 2)

| Entry | Kind | Builder | Today | Kit v2 target | Shot |
|---|---|---|---|---|---|
| Battle playback | S | `BattlePlaybackScreen.cs:159` | mostly kit v2; `Kit.Plate` turn order, `Ui.Card` log, `Ui.Chip` fire chips | turn order on `hud_pill` + small `tile_*`; log in `KitV2.Panel`; fire chip = `StatusChip` | `1080_battle_*` |
| Fighter cards, popups | H / To | BPS 561, 1203 | mixed | `hp_frame` stack (done), outlined numbers | `1080_battle_three_enemies_mid` |
| Battle paused | M | BPS 300 | `Ui.Modal` | done | — |
| Portals map | S | `PortalsScreen.cs:238`, node 485, footer 656 | old header + stamina chip, `Ui.TabBar`, code nodes and roads | `KitHeader` (stamina in the pills), `KitV2.Tabs` (done), `level_hex` nodes, footer `KitV2.Panel` + `start_button` | `inv_portals` |
| Level details, refill stamina | M | `PortalsScreen.cs:722`, 787 | `Ui.Modal` | done; rows as `ListRow` | `inv_p_stamina` |
| Unlock / how it works | S | `UnlockScreen.cs:75` | HubKit pages (cyan plaque, dashed cards) | `KitV2.Panel`, `SectionHeader`, `start_button` "Next", blue "Skip" | `inv_x_unlock_replay` |
| Loading | L | `LoadingScreen.cs` | kit v2 already | — | `loading_*` |

### Worm, gear, heroes, mounts, lab (batch 3)

| Entry | Kind | Builder | Today | Kit v2 target | Shot |
|---|---|---|---|---|---|
| Worm Levels / Stats / Talents tabs | T | `WormScreen.cs:369`, 388, 419, 473 | `Kit.Card` / `Ribbon` / `HexNode` / `LevelBadge` (now v2 via delegation), `Kit.Pill`, `Kit.CornerBadge`, `Kit.StatPills` | `SectionHeader`, `Panel`, `level_hex` nodes, `StatusChip`, `Badge` | `inv_worm_tab_levels`, `inv_worm_tab_stats` |
| Worm locked feature, stat sheet | M | `WormScreen.cs:281`, 323 | `Ui.Modal` | done | — |
| Part detail, empty slot, climb picker, feed / replicator sheets | Sh | `GearScreen.cs:210`, 484, 543, 705 | `Ui.Sheet` (navy), `Kit.Title`, `Ui.Row/Chip/Bar/Button` | `KitV2.Dialog`-style frame (navy sheet stays), `SectionHeader`, `ProgressBar`, `StatusChip`, `KitV2.Button` | `w03_sheet_common`, `w05_sheet_mythic_s`, `w06_climb_picker`, `w07_feed_spares` |
| Part confirms (feed, pick, awaken, socket) | M | `GearScreen.cs:463`, 608, 772, 836 | `Ui.Modal` | done | — |
| Parts screen, Runes tab | S + T | `PartsScreen.cs:29`, `GearScreen.cs:872` | old header, `Ui.TabBar` | `KitHeader`, tabs done | `inv_parts` |
| Heroes, Mounts | S | `HeroesMountsScreens.cs:27`, 108, `KitView.Card` 190 | old header, `Ui.Card` rows, `Ui.Button` / `ButtonWithReason` | `KitHeader`, `ListRow` or `Card`, `KitV2.Button` | `inv_heroes`, `inv_mounts` |
| Kit details | M | `HeroesMountsScreens.cs:236` | `Ui.Modal` | done | — |
| Laboratory | S | `LaboratoryScreen.cs:224`, bottom bar 244, tree 381 | own bottom bar (`Kit.BackButton` + `Kit.TabChips`, now v2), code hex tree, `Kit.Surface` | `KitHeader` top bar instead of the bottom bar, `level_hex` nodes, `Panel` | `inv_laboratory`, `inv_laboratory_tab_status` |
| Research node | M | `LaboratoryScreen.cs:708` | `Ui.Modal` + `TimerControls` | done; timers as `ProgressBar` | — |
| Shard Reactor | S | `ReactorScreen.cs:33` | old header, `Ui.TabBar`, `Ui.Button` | `KitHeader`, `ListRow`, `KitV2.Button` | `inv_x_reactor` |

### Shop, passes, quests, social, settings, app popups (batch 4)

| Entry | Kind | Builder | Today | Kit v2 target | Shot |
|---|---|---|---|---|---|
| Shop (+ pull sections, odds) | S + T + M | `ShopScreen.cs:56`, `ShopScreen.Pulls.cs:38`, 212 | old header over the nav, `Kit.TabChips` x2 (now v2), `Kit.Ribbon` / `Button` (now v2), `Ui.Button` pull buttons, `SummonKit.ActionButton` | `KitHeader`, `KitV2.Button` with currency icon, `ProgressBar` pity | `inv_shop*` |
| Passes | S | `PassesScreen.cs:106` | `Kit.*` (mostly v2 now), `Kit.Surface` ticket, `Ui.*` | `KitHeader`, `Panel`, `RewardSlot`, `KitV2.Button` | `inv_passes`, `inv_passes_end` |
| Daily quests (+ chests, login, newbie) | S + T | `QuestsScreen.cs:31` | `Kit.*` (mostly v2 now), `Kit.Surface`, `Ui.Button` "Claim" | `KitHeader`, `ListRow` per quest, `RewardSlot` chests on a `ProgressBar` | `inv_quests*` |
| Mail (+ message) | S + M | `MailScreen.cs:23`, 88 | `Ui.Card` rows, `SummonKit.RewardTile`, `Ui.Dot` unread | `KitHeader`, `ListRow`, `RewardSlot`, `Badge` for unread | `inv_mail` |
| Observatory | S | `ObservatoryScreen.cs:34` | `Ui` rows, chips | `KitHeader`, `SectionHeader`, `ListRow` + `StatusChip` | `inv_observatory` |
| Arena (+ result) | S + M | `ArenaScreen.cs:38`, 75 | old header over the nav, `Ui.TabBar` (now v2), `Ui.Button` "Fight" | `KitHeader`, `ListRow` + `KitV2.Button` | `inv_arena` |
| Guild | S | `GuildScreen.cs:62` | `Ui.Input`, `Ui.TabBar` (now v2) | `KitHeader`, `Panel`, input on `currency_pill` look | `inv_guild` |
| Journal | S | `JournalScreen.cs:23` | `Ui` cards | `KitHeader`, `Panel`, `ListRow` | `inv_journal` |
| Settings (+ reset, jump to day) | S + M | `SettingsScreen.cs:21` | `UiScreen` helpers, `Ui.Input`, `Ui.Button` | `KitHeader`, `Panel`, `KitV2.Tabs` for the mode, `KitV2.Button` | `inv_settings` |
| Profile, resources, currency explainer, connection failed | M | `ClientApp.cs:564`, 587, 637, 147 | `Ui.Modal` | done; rows as `ListRow` | `inv_p_profile`, `inv_p_resources`, `inv_p_currency` |
| Legacy app resource bar | H | `ClientApp.cs:294` `ResourceBar.Build` | code plum bar, chips, wallet | gone once every screen is `KitHeader` (or a full-screen game screen); delete with the last screen | every `inv_*` top |
| Hurray banner, float number, reconnect strip | B / To | `GameFeedback.cs:238`, 303, 365; `RevealBanner.cs` | code band, chunky text, brown strip | `banner_ribbon` (proposed) or `quick_band` strip; strip = `hud_pill` | `inv_p_banner` |
| Tip / error bubble | Tt | `GameFeedback.cs:327` | (done: `hud_pill`) | — | `inv_p_tip`, `inv_p_error` |

### Summon, city, aliens (batch 5)

| Entry | Kind | Builder | Today | Kit v2 target | Shot |
|---|---|---|---|---|---|
| Summon event (+ luck info) | S + M | `SummonEventScreen.cs:44`, 288 | own `SummonKit.TopBar`, night backdrop, side buttons, lime action buttons | `ScreenBar` (via `KitHeader` or directly), side buttons as `IconLabel` on `nav_tile` (home rail look), `KitV2.Button` draws, `RewardSlot` milestones | `inv_summon`, `summon_01_event_hub` |
| Packs, tasks | Sh | `SummonEventScreen.cs:320`, 378 | `Ui.Sheet` plum, `SummonKit.CreamList/CreamCard` | `KitV2.Dialog` frame, `ListRow` | `summon_04_packs`, `summon_06_tasks` |
| Exchange shop, summon pass | S | `SummonExchangeScreen.cs:28`, `SummonPassScreen.cs:29` | own top bar, code track | `KitHeader`, `Card` grid, `RewardSlot` track | `inv_x_summon_exchange`, `inv_x_summon_pass` |
| Pull reveal | O | `PullReveal.cs:258` | code card backs / faces, "NEW" ribbon, code end buttons | proposed `reveal_card_back`, faces on `tile_*`, `banner_ribbon`, `KitV2.Button` | `summon_02_draw_10`, `inv_p_reveal` |
| City HUD, dock, pins, building card, dig, output, workers, edit bar, rail | S + H + Sh | `CityScreen.cs:421`, 452, 321, 609, 788, 961, 1006; `CityScreen.Edit.cs:480`, 553; `CityScreen.Camp.cs:21` | own top strip, code dock buttons, `Ui.Card` popovers, `Ui.Sheet` | top strip as `ScreenBar` (back + pills), dock = `Card` on `nav_tile` + yellow "Collect all", building card = `Panel` popover, `KitV2.Button` | `city_*`, `inv_city` |
| Aliens (+ assign) | S + M | `AliensScreen.cs:47`, 342 | `Kit.RarityCard`, `Kit.Surface` stage, `Kit.TabChips` footer (now v2) | `KitHeader`, alien cards on `tile_*` + `StatusChip`, `ProgressBar` | `inv_aliens`, `inv_aliens_tab_shop` |
| Breeding pen (+ keep baby) | S + M | `BreedingScreen.cs:31`, 70 | `Ui` cards | `KitHeader`, `Panel`, `ListRow` | `inv_breeding` |

## Kit v3 gaps (step 1)

What v3 can't cover yet; resolution-only issues wait for the owner's high-res files ("resolution, high-res pending").

- No plain progress track / fill (sliders bake fill and knob): progress bars, season bar and battle HP stay v2; no slider builder.
- No tab piece (tabs use the selected blue / grey rect buttons), no top-bar band and no one-sided edge tab (`frame_plain` bleeds past
  the screen edges), no nav bar band (code-drawn), no pill with an icon socket and no small chip (`frame_blue` at 32–69 px, its rim
  crowds short texts), no text input, no bare padlock (the octagon `status_locked` is the lock), no red / Mythic product frame (gold).
- Baked content: `03_icons/mail` has its own red dot (kept the hub mail icon: one marker only); ornamented modals / frames stretch
  only vertically (fine at the 940 dialog width); title banners and ribbons are whole, not section headers; composites and the
  cut-off `button_home` / `_mail` / `_upgrade` are skipped (list in ui-kit-v3.md).
- Battle / run pieces (skill tiles, pips, part tiles, speed button) have no v3 equivalent yet.
- Resolution, high-res pending: rect buttons (225 × 68 atlas px at 100 board px, START at 533 × 208), round / icon buttons and
  controls (47–75 atlas px), `slot_purple`, `frame_hexagon`.
- Doubts left to the owner: v3 diamond / energy / chest / gift / trophy icons vs the approved game icons; v3 home / shop / hero /
  map icons vs the hub tab icons.

## Phase 2 batches

Each batch owns its files; no two batches edit the same file. The shared foundation (`Ui/Kit/KitV2*.cs`, `Ui/Kit/Kit.cs`,
`Ui/Ui.cs`, `App/UiScreen.cs`, `Ui/RunFx.cs`) is phase 1's: a batch that needs a new shared piece adds it in a new partial file of
its own (`Ui/Kit/KitV2<Batch>.cs`) and reports it, so batches never collide on the kit files. A screen moves to the kit chrome by
overriding `KitHeader => true` (and dropping its own header / top bar).

| Batch | Scope | Files (all under `Scripts/`) |
|---|---|---|
| 1 Run | board, run HUD, decision overlays, shop, events, quests, skills book, tooltip, minigames, result; delete `RunHud.cs` and `LootModal` | `Screens/RunScreen.cs`, `RunScreen.Decisions.cs`, `RunScreen.Quests.cs`, `RunScenes.cs`, `SliceCards.cs`, `SliceHud.cs`, `PlaySpeed.cs`, `SignaturePick.cs`, `SkillTileView.cs`, `RunStatSheet.cs`, `QuestView.cs`, `BiomeView.cs`, `RunPresentation.cs`, `RunResultScreen.cs`, `RunHud.cs`, `App/CoachMarks.cs`, `Minigames/MinigameHost.cs`, `Minigames/MinigameRenderer.cs` |
| 2 Battle, portals, onboarding | battle playback leftovers, portals map + stamina, unlock pages | `Screens/BattlePlaybackScreen.cs`, `BattleSkillFx.cs`, `BattleHud.cs`, `PortalsScreen.cs`, `UnlockScreen.cs`, `App/LoadingScreen.cs` |
| 3 Worm, gear, heroes, lab | worm lower tabs and modals, part sheets, parts / runes, heroes, mounts, lab, reactor | `Screens/WormScreen.cs` (tab content only), `GearScreen.cs`, `PartsScreen.cs`, `PartTileView.cs`, `HeroesMountsScreens.cs`, `LaboratoryScreen.cs`, `ReactorScreen.cs` |
| 4 Shop, social, app | shop, passes, quests, mail, observatory, arena, guild, journal, settings, app popups, feedback; finally the legacy app bar | `Screens/ShopScreen.cs`, `ShopScreen.Pulls.cs`, `PassesScreen.cs`, `QuestsScreen.cs`, `MailScreen.cs`, `ObservatoryScreen.cs`, `ArenaScreen.cs`, `GuildScreen.cs`, `JournalScreen.cs`, `SettingsScreen.cs`, `App/ClientApp.cs`, `App/GameFeedback.cs`, `App/FeedbackFx.cs`, `Ui/RevealBanner.cs` |
| 5 Summon, city, aliens | summon event / packs / tasks / exchange / pass, pull reveal, city (all modes), aliens, breeding | `Screens/SummonEventScreen.cs`, `SummonExchangeScreen.cs`, `SummonPassScreen.cs`, `SummonKit.cs`, `PullReveal.cs`, `CityScreen.cs`, `CityScreen.Edit.cs`, `CityScreen.Camp.cs`, `AliensScreen.cs`, `BreedingScreen.cs` |

Cross-batch call sites that only *call* another batch's file (no edit): `RevealBanner.Show` (run floor banner, pull reveal; owned
by 4), `PullReveal.Show` (shop, quests, mail, reactor, result, city; owned by 5), `JournalScreen.Entries` (run quests; owned by 4),
`StaminaModal.Show` (app bar; owned by 2), `SkillTooltip` (battle; owned by 1). Not in any batch: the home files (`HubScreen*`,
`KitV2Home`, `HubKit`, the nav) belong to the home owner, including the "More" modal and the guide card.

Order inside a batch: switch the screen to `KitHeader`, replace `Ui.Button` with `KitV2.Button`, cards with `Panel` / `ListRow` /
`Card`, then the screen's own chrome. Each batch extends `UiInventoryShowcaseTests` (or its own showcase) for after shots and
keeps the EditMode tests green (tests look buttons up by name: keep "Button:" + label).
