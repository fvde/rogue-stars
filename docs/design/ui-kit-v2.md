# UI kit v2: graphics to replace code-drawn UI

Source: the owner-approved screen layouts on the design canvas "Rogue Stars UI Redesign" (boards "New · worm", "New · home", "New · battle"), which follow the reference screenshots' layout and treatment. Everything below is drawn in code today (flat rounded rects, CSS-like gradients); each entry becomes a proper sprite so all screens share one consistent kit.

Style for every piece: bold cartoon game UI, thick dark navy outline (#1d1b33), soft inner highlight on the top edge, flat colours with a two-tone cel shade, no text baked in (text is set in code), no icons baked into frames. Sizes are at 1080 px screen width. "9-slice" = stretchable; give the border in px. One neutral-tint variant is fine where a piece appears in several colours (code tints), but rarity frames get their own art.

## A. Frames, panels and bars

| # | Id | Where | Size | Notes |
|---|---|---|---|---|
| 1 | `topbar` | dark navy strip at the top of every hub screen | 1080x230, 9-slice 24 | bottom edge darker lip |
| 2 | `avatar_frame` | player avatar, top-left | 160x160 | gold square frame, rounded, inner window transparent |
| 3 | `currency_pill` | currency chips in the top bar | 240x70, 9-slice 34 | dark navy pill |
| 4 | `plus_button` | green "+" on currency pills | 48x48 | green rounded square, white plus may be baked |
| 5 | `season_bar` / `season_bar_fill` | season progress under the top bar | 640x90, 9-slice 40 | gold frame + yellow fill |
| 6 | `level_hex` | hexagon level badge (season, run level) | 110x110 | gold/orange hexagon, empty centre |
| 7 | ~~`side_rail`~~ | translucent rails left/right on home | — | dropped (owner): drawn from `nav_tile`, 9-slice 56 px, at 75% opacity |
| 8 | `timer_chip` | "7h 14m" under rail icons | 140x40, 9-slice 20 | small dark pill |
| 9 | `badge_red` | red notification dot ("!" or number) | 48x48 | one red disc with a hugging navy outline (no ring, no gap: the old ring read as a black circle) |
| 10 | `quick_band` | band behind the 4 home shortcuts | 900x170, 9-slice 40 | translucent dark |
| 11 | `start_button` (+ `_pressed`) | the big START | 540x210, 9-slice 60 | glossy yellow, darker bottom lip; pressed state 6 px lower |
| 12 | `edge_tab_left` / `edge_tab_right` | Guild / Modes buttons attached to the screen edge | 190x170 | dark navy, flat edge on the screen side |
| 13 | `nav_tile` | bottom nav buttons | 170x170 | dark navy rounded square |
| 14 | `nav_tile_active` | active bottom nav button (raised, label space) | 190x230 | purple, taller, room for the label at the bottom |
| 15 | `parchment_bg` | stage behind the worm on the worm screen | 512x512 tileable | cream with a faint diamond pattern |
| 16 | `power_plate` | power value under the worm | 460x90, 9-slice 40 + `power_icon` 90x90 | yellow plate + round purple badge on the left |
| 17 | `stat_bar` | HP / ATK / DEF bars | 340x70, 9-slice 34 | dark navy pill, the icon sits inside its left end (the bar icon slot) |
| 18 | `feature_band` | beige band under the stats (Talents, Runes, …) | 1000x140, 9-slice 40 | warm beige, rounded |
| 19 | `tab_active` / `tab_inactive` | Parts / Levels / Stats tabs | 340x110, 9-slice 30 (top corners only) | orange active, purple inactive |
| 20 | `grid_panel` + `grid_header` | dark brown inventory area + its header strip | 1080x900 / 1080x130, 9-slice 30 | warm dark brown, header darker |
| 21 | `button_small_blue` / `button_small_yellow` | "By Rarity", "Merge" | 260x86, 9-slice 30 | glossy, dark outline |
| 22 | `list_button` | small beige list button next to the power plate | 80x70 | beige with brown rim |

## B. Item tiles (parts, also reused for rewards)

| # | Id | Size | Notes |
|---|---|---|---|
| 23 | `tile_common` | 170x170 | grey; frame + inner highlight; empty centre for the item art |
| 24 | `tile_rare` | 170x170 | green |
| 25 | `tile_epic` | 170x170 | blue |
| 26 | `tile_legendary` | 170x170 | purple |
| 27 | `tile_mythic` | 170x170 | red/orange (the top rarity should feel hottest) |
| 28 | `tile_selected` / `tile_equipped` overlays | 170x170 | glow ring / small check corner |
| 29 | `slot_badge` | 48x48 | small purple square, top-left of a tile; plus 5 white glyphs: head, body, arm, legs, tail (32x32 each) |
| 30 | `copy_diamond` | 48x48 | gold diamond for the copy count, empty centre for the number |
| 31 | `pip_strip` + `pip_gem` (5 colours) + `pip_lock` | 150x34 / 22x22 | dark strip under a tile with small gems; rune/skill slots |

## C. Battle HUD

| # | Id | Where | Size | Notes |
|---|---|---|---|---|
| 32 | `hud_pill` | Lv, ATK, DEF, coins at the top of a battle/run | 200x70, 9-slice 34 | dark navy |
| 33 | `hp_frame` + fills `hp_red`, `hp_shield_blue`, `hp_rage_yellow` | top HP bar and the stacked bars under fighters | 600x60 / 460x30, 9-slice 14 | rounded, navy frame; fills slightly glossy |
| 34 | `skill_tile` (+ `_active` green glow) | skill tiles at the bottom of a battle | 170x170 | light grey/silver frame, empty centre |
| 35 | `speed_button` | x2 / x3 bottom-left | 200x110, 9-slice 30 | dark navy, arrows baked |
| 36 | `round_plate` (optional) | "Round 3" | 300x70 | can stay outlined text |
| 37 | `round_button` | cog (settings), top-right | 80x80 | generic round navy button; the settings button is `round_button` + the HUD cog icon |

## D. Illustrated icons (no frame, big and readable, 128x128 unless noted)

- Bottom nav: shop (exists), worm (use the worm sprite), planet (exists), city (new), arena (new).
- Home rails and shortcuts: quests, hero/summon event, mail, invasion, starter pack, pass (exists), growth fund, event (exists), portal map, chapter rewards (exists), patrol (exists), dark side, guild, modes.
- Worm screen features: talents, runes, mounts, laboratory.
- Currencies (64x64): stamina, diamond, ore, biomass, run coin (exists), Signals / Schematics / Crates (in progress).
- Stats (64x64): HP (exists), ATK (sword), DEF (shield), power (a flame on the purple badge; not the attack sword).

## E. Not in the kit but blocking the look

- Part art: every part in the redesign needs its own item sprite (the parts screen uses stand-ins today). This is the largest visual gap; plan it with the parts redesign.
- Fonts: Paytone One (display: titles, buttons, numbers) and Fredoka Regular (body), one thin navy outline, no drop shadow (code, not sprites; see "Text" below).

## Code-drawn on purpose (no sprite needed)

Rank letters (M, S, L, E, R, C) and all numbers (outlined font), damage numbers, the dimmed lower battle area, and plain dividers.

## Import (how the approved pieces get into the client)

Approved kit files live in `~/AI/assets/ui-kit-v2/<id>/<file>.png`, already at the sizes above. They are picked in
`tools/art/slice-picks.json` like the other approved art and copied by the art importer (`Tools/Art/Import Generated Art`, batch:
`-executeMethod RogueStars.Client.Editor.ArtImporter.ImportCli`) to `client/RogueStars/Assets/Art/Resources/Art/Ui/Kit/<id>.png`,
where `KitArt.Get(id)` / `KitV2` load them by id:

- `"ui-kit-v2/<id>": "<file>"`: a kit piece, copied full-frame (no trim, so the 9-slice borders stay where they were drawn).
- `"ui-kit-icons/<id>": "~/AI/assets/…"`: an approved game icon reused as a kit icon, trimmed to its opaque pixels.

Import settings (`ArtImportSettings` + `KitImportRules` in `client/RogueStars/Assets/Editor/ArtImporter.cs`): Sprite, single, full
rect, no mip maps, bilinear, high-quality compression; icons capped at 256 px. `KitImportRules.NineSlice` is the kit import list of
the 9-slice pieces with the borders from the tables above; the importer writes the border into the sprite, scaled to the file's
actual pixel size (a file at 2× the spec size gets 2× the border). Every other piece is fixed (no border). A new 9-slice piece =
one line there plus its pick; `KitArtImportTests` checks every id loads as a sprite and every 9-slice id has its border.

Batch 1 (2026-11-28, all `N_s9001.png`): every piece of sections A to C except `side_rail`, `feature_band`, `parchment_bg`,
`power_icon`, `tile_selected` / `tile_equipped`, `slot_glyph_*`, `pip_lock`, `hud_pill`, `round_plate`, `settings_button` and
`start_button_pressed` (not delivered yet) and `copy_diamond` (dropped: no copy count, every owned part item is its own tile). Pip gems come as three coloured sprites
(`pip_gem_blue`, `_purple`, `_gold`; `KitV2.PipGemId` picks one by the rune colour, any other colour stays the tinted code
diamond). Kit icons: `icon_stamina`, `icon_diamond`, `icon_ore` (the approved currency icons; `KitV2.CurrencyIcon`) and
`icon_settings` (the approved HUD cog, the glyph on the code-drawn round settings button until the generic `round_button` arrives).

Old kit (docs/design/ui-kit.md) slots drawn with the v2 sprite where it is the same element: `badge_dot` → `badge_red`
(`Kit.NotifyDot`), `chip` → `currency_pill` (`Kit.CurrencyChip`, which also takes the kit currency icons), `stat_pill` → `stat_bar`
(`Kit.StatPills`). The v2 sprites are coloured, so these draw untinted.

Batch 2 (2026-11-28): `round_button`. `nav_tile` became a 9-slice piece (border 56) so the home side rails draw it stretched at 75% opacity.

Batch 3 (2026-11-28, owner UI feedback): `feature_band` (1000x140, 9-slice 40; the worm screen's feature band) and `hud_pill`
(200x70, 9-slice 34; every battle HUD pill, `KitV2.HudPill`) imported. `badge_red` re-imported as one red disc with a hugging navy
outline (the old art had a separate navy ring with a gap: the "black circle"). The normalised bar icon set (below) replaces the
`ui-kit-icons` picks of `icon_diamond` / `icon_ore`; the old `icon_stamina` (a teal ring) is no longer imported (the blue bolt
replaced it, below).

### Bar icons (normalised set)

`tools/art/bar_icons.py` normalises every icon that sits in a bar or pill: one 128 px transparent canvas, glow dropped, the same
visual size, centred by visual mass. Picks `"bar-icons/<id>": "N_s9100.png"` (source `~/AI/assets/bar-icons/<id>/`), imported
whole: **never trimmed** (trimming throws the centring away; `KitImportRules.BarIcons`, `KitArt.BarIcons`). Ids: `icon_hp`,
`icon_exp`, `icon_run_coin`, `icon_diamond`, `icon_ore`, `icon_gear_cores`, `icon_arena_medals`, `icon_guild_marks`,
`icon_schematics`, `icon_crates`, `icon_star_sigils`, `icon_awaken_cores`, `icon_fuel`, `icon_stamina`. `KitV2.CurrencyIconIds`
maps every currency to its kit icon id (`KitV2.CurrencyIcon` is the one lookup).

Stamina is a blue lightning bolt (owner). The approved bolt is `icon_stamina` (`KitArt.StaminaIcon`, rebuilt bar icon
`bar-icons/icon_stamina`): `KitV2.StaminaIcon()` returns it for every stamina icon in kit chrome (top bar, START cost, portal
header, explainers, `SummonArt.CurrencyIcon`); the code bolt (`ScreenArt.Icon("stamina")`) only draws when the file is missing.

### Bolt / ore / bits batch (2026-11-28)

- Currency art (trimmed, `Art/Summon/Icons`, renamed to the game ids by `ArtImportRules.SliceRename`):
  `currency-stamina-bolt/stamina_bolt_core` → `stamina` (lists, rewards, shop: `SummonArt.IconOfCurrency(Stamina)` = "stamina",
  no longer the generic token) and `currency-ore-redo/ore_lump` → `ore` (replaces the drawn ore; also the intro's ore icon). The
  bar icons `icon_stamina` / `icon_ore` were rebuilt from the same art.
- Kit bits (picks `ui-kit-v2-bits/…`, `KitImportRules.Bits`, trimmed, downscaled to 256 and mip-mapped like kit icons):
  `slot_glyph_head`, `_body`, `_legs`, `_tail` (navy art; `PartArt.SlotGlyph` whitens it in code, `KitArt.White`: navy body →
  white, white detail lines → navy, so callers tint it like before; without a graphics device, and for the arm whose glyph is
  still in review, the code-drawn glyph) and `pip_lock` (spec 22x22). `KitV2.LockSprite()` (`KitV2.LockId`) is THE lock glyph (also the home nav tiles and quick band):
  locked rune pips (`KitV2.PipStrip`), locked part tiles, worm tabs / slots, hero / mount cards, breeding, summon reward slots,
  the lab's locked nodes; fallback the drawn lock (`SummonArt.Icon("lock")`).
- `mounts-redo/mount_rift_racer` → `Art/Slice/Mounts/mount_rift_racer` (the purple hover bike; same mount id).
- `skills-v3-redo5/combo_opening_ribbon` → `Art/Skills/combo_opening` (Opening Flurry; `BaseCategory` maps the redo5 suffix to
  `skills-v3-redo`).

## Layout rules (code, `Ui/Kit/KitV2Rules.cs`; locked by `KitLayoutRulesTests`)

- **Icon over label** (`KitV2.IconLabel`; owner 2026-11-28: "move text closer to icon, equal distance to the padding on all
  sides"): icon, `IconLabelGap` (6 px), label box (lines × `LabelLine` (1.18) × the font size, so the box holds the glyphs and
  their outline) form ONE group that is centred in its cell: the space above the icon equals the space under the label, and
  icon and label are centred horizontally. The icon is cut to its opaque pixels (`KitArt.Opaque`, drawn 84 % of its slot like
  every trimmed icon) and its box hugs the art, standing on the floor of its square slot, so the 6 px gap is the gap you
  see and the labels of a row (quick band, worm feature band) line up whatever the icons' shapes. The slot shrinks to keep the minimum
  padding, never moves over the label. Used by the bottom nav (active tile), the home side rails, the quick band, the edge
  tabs and the worm feature band.
- **Bar icon slot** (`KitV2.BarIcon`): every bar or pill with an icon (HP, EXP / level, ATK, DEF, run coins, currency pills, worm
  stat bars, the run HUD) puts it in one slot: a square of 68 % of the bar's height, centred on the bar's left end cap (h/2, h/2),
  a child of the bar. Normalised bar icons fill the slot with their canvas; any other sprite is cut to its opaque pixels at load
  (`KitArt.Opaque`, GPU read-back, cached) and drawn at 84 % of the slot (the normalised icons' extent). The value text starts at
  `KitV2.BarTextLeft(h)`, right after the slot. Fills (HP, XP, progress bars) span the bar's whole interior with the icon on
  top of their left end (owner review 2026-11-29: "The bar should fill the entire health bar, heart sitting on top of it.").
- **Red badge** (`KitV2.Badge`): THE one "something to do here" marker (owner 2026-11-28): a red disc with a white "!", 48 px,
  inside the owner's top-right corner (inset 4), so it never covers a neighbour. No words ("NEW", "▲ UP") and no counts: nav
  tabs, rails, worm tabs, part tiles (level-up and climb), Feed, shop / summon / city buttons all show the same "!".
  `Kit.NotifyDot` and `SummonKit.Badge` are this badge. A number that is information, not a to-do (the run's skills book: the
  build size), uses the neutral purple `KitV2.CountChip` in the same corner.
- **Locked entries** (`KitV2.LockedIcon`): menus keep every slot (owner 2026-11-28: "always the same, with future elements
  locked"). The bottom nav always has Shop, Worm, Planet, City, Arena and the home quick band always Portal Map, Gather,
  Dark Side (2026-11-29: Chapter merged into the portal map, Patrol renamed Gather); a not yet unlocked one shows its icon dimmed with the game's lock on it, and a tap shows "X unlocks at
  level N" (`HubLayout.LockedHint`). The side rails stay dynamic (timed offers and live events come and go).
- **Bottom nav** (`KitV2.Nav`; owner 2026-11-28: "try a version of the buttons where they fully touch"): one switch,
  `KitV2.NavStyle`. `Touching` (default): the five tiles edge to edge over the full 1080 (adjacent tiles share their edge), the
  active one `NavActiveWidth` (240) wide, raised 32 px, purple (`nav_tile_active`, given a 48 px 9-slice border in code,
  `KitArt.Sliced`), its icon rising over its top and its label above the lip, no "!" on the tab you are on; the inactive ones
  210 wide, icon only, the "!" in their corner. `Spaced`: the board's fixed slots (`NavPitch` 211.5) with gaps. In both, every
  icon is centred on its tile by its solid art (`KitV2.NavIcon` / `IconLabel(centreSolid)`: `KitArt.SolidOffsetX`, the bbox of
  pixels with alpha >= 200), so a faint ground shadow (the worm tab icon's) no longer pulls the art off-centre ("the worm is
  not centered correctly").
- **Next-feature banner** (`KitV2.UnlockBannerView`, `Ui/Kit/KitV2Teaser.cs`; owner 2026-11-28: redesign the "1 more level to
  the next feature" card): one switch, `HubScreen.TeaserStyle` (`KitV2.UnlockBanner`), 660 x 120 in the home's guide column.
  A `Pill`: a navy `hud_pill` with the feature's icon dimmed and locked in a `round_button`, "New feature in 2 levels".
  B `Band` (default; no name, no art: the next feature stays a surprise): the cream `feature_band`, a `level_hex` counting the
  levels down, "levels to a new feature" (navy on the cream) and a mini bar (`hud_pill` track, `season_bar_fill`) filled
  to the unlock level with "cleared / level". C `Tile`: a locked `tile_common` preview (icon dimmed, lock), the
  feature's name, "Unlocks at level N" and a `timer_chip` with the levels to go. No badge on any of them.
- **Top bar profile**: avatar, name, and the worm's power with the power icon (`KitV2.PowerIcon`: `power_icon`, else the
  purple badge with the code-drawn flame; never the attack sword). No connection status (Settings shows the mode). The name /
  power column ends 16 px left of the first currency pill at every width; a long name shrinks, then ends in "…"
  (`KitFit.Ellipsis`).

## Text

One switch point: `Ui.DisplayFontResource` (Paytone One, SIL OFL, `Resources/Fonts/PaytoneOne-OFL.txt`) for titles, buttons and
numbers, `Ui.BodyFontResource` (Fredoka Regular, SIL OFL) for descriptions; each with its cmap ranges for the system-font
fallback (★ ✓ →). One treatment: `Ui.Outlined` = exactly one thin navy `Outline` (5 % of the font size, 1.5 to 4 px), no drop
shadow (owner: Fredoka Bold plus a double outline and a drop read as a heavy shadow, e.g. on START). `KitV2.Text`, `Kit.Title`,
`Kit.Legible`, `SliceKit.Chunky` and `SummonKit.Chunky` all use it.

## Migration

The shared scaffold for secondary screens, dialogs and overlays (screen top bar, round buttons, section header, panel, list row,
card, tabs, progress bar, buttons and pair, dialog, toast, tooltip, reward slot, status chip) and the phase 2 batch plan:
[ui-kit-v2-migration.md](ui-kit-v2-migration.md).
