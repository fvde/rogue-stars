# UI kit v3

The owner's kit v3 (2026-11-29) replaces kit v2 everywhere, the home included: sci-fi bevelled navy / steel frames with coloured
faces. Hero, alien, enemy and skill art is separate and stays. Step 1 (this document) imports the kit and retargets the shared
kit layer; the screens move in the phase-2 batches of [ui-kit-v2-migration.md](ui-kit-v2-migration.md). Layout rules (IconLabel,
BarIcon, the one "!" marker) are unchanged: [ui-kit-v2.md](ui-kit-v2.md) "Layout rules".

## Import

Source: `~/AI/assets-incoming/uikit3/rogue_stars_NN_<pack>_reviewed/sprites/*.png` (six packs; env `ROGUESTARS_UIKIT3` overrides
the root). The files are never edited. Every `ArtImporter.Import` run (`Tools/Art/Import Generated Art`, or batchmode
`-executeMethod RogueStars.Client.Editor.ArtImporter.ImportCli`) also imports kit v3 (`Editor/Kit3ImportRules.cs`):

- destination `Assets/Art/Resources/Art/Ui/Kit3/NN_<pack>/<name>.png`, id `NN_<pack>/<name>` (e.g. `05_panels/frame_plain`);
  runtime `Kit3Art.Get(id)`;
- only the pieces in the table `Kit3Art.Pieces` (`Scripts/Ui/Kit/Kit3Art.cs`): 301 of 310 sprites (01 banners 39, 02 shop 37,
  03 icons 51, 04 rewards 43, 05 panels 24, 06 controls 107);
- each is trimmed to its opaque pixels (alpha > 8, 2 px margin); pieces flagged `isolate` first lose the detached bits of
  neighbouring atlas cells (components mostly outside the main one's box, and small crumbs more than 2 px off its silhouette);
- `ArtImportSettings`: the piece's 9-slice border, bilinear, CompressedHQ; the small pieces (`03_icons`, status markers, medals,
  ranks, emblems, shop badges) capped at 256 and mip-mapped (Kaiser, trilinear) like the small-icon rule; the rest up to 2048.

Skipped (not in the table): `02_shop/ribbon_red` (two ribbons in one crop), `05_panels/leaderboard_rows`, `slots_three`,
`inventory_grid`, `06_controls/pagination_group`, `dropdown_open` (composites), `06_controls/button_home`, `button_mail`,
`button_upgrade` (crop cuts the frame off). The owner's redraw of `02_shop/ribbon_red` (2026-11-30) is clean now but stays out:
it is the same ribbon as `01_banners/ribbon_red`, which every tag uses.

High-res redraws that changed a piece's shape (2026-11-30: the 01 ribbons and status markers, 02 plus / gift badges, bursts, diamonds, product
frames, mascot, satellite, claw, hourglass, flag; then the boss / premium banners, status_combat / locked / selected, diamond_capsule /
large_pile, orbital_diamond, planet, portal_gate, with `KitRun.Face` re-measured for the two banners) carry the imported remaster's size in `Kit3Art.Pieces` (scale kept at the old
board width); the product frames' borders and segments are re-measured on the remaster (`borders.py`, `segments.py`).
`badge_crown`'s redraw is not imported yet: its export has an opaque white background (the old crop stays until it is re-exported).

### High-res replacements

The art is cut from a 1536 × 1024 atlas and upscaled; high-res (and some vector) versions come later. A new file at the same path
just drops in: each piece stores the trimmed size it was measured on (`RefSize`), and the border (`Kit3Piece.BorderFor`, used by the
importer) and the native scale (`ScaleFor`, used at runtime) scale with the file's actual size, so slices and on-screen sizes stay
the same. Re-measure only when a new file's proportions change (`tools/art/kit3`).

### Measuring (tools/art/kit3)

`arch -arm64 ~/AI/ComfyUI/.venv/bin/python -I tools/art/kit3/gen_table.py` measures every stretchable piece (on the same trim /
isolation the importer does) and writes the C# table (`out/table.cs.txt`; `splice.py <Kit3Art.cs>` puts it in). Per axis the stretch
band grows outward from the centre line while each column (row) stays within 14 of the centre one (mean abs RGBA, premultiplied);
the borders are the rest plus 3 px. An axis with a band under 6 % (a centred ornament) is not stretched. `stretch.py` renders every
used piece at its real UI sizes (`out/stretch.png`), `verify.py <Kit3 folder>` checks the imported files against the measure.
`isolate.json` lists the cleaned sprites; `gen_table.py` holds the skip list and which pieces are sliced.

### Checkerboard key-out

The 04 auras, pedestal beams, the three 04 bursts, `claim_effect` and `time_effect` (asset plan 2026-11-29) came with an opaque grey /
white checkerboard baked into their "transparent" light. The importer keys it out after the trim (so `RefSize` stays the source's):
`Kit3ImportRules.CheckerKeyOut` lists exactly these 17 pieces, `Editor/Kit3CheckerKeyOut.cs` does it (pure `KeyOutPixels`, tested).
A pixel is checker when a one-cell window holds both near-white neutral tones (≈ 242 / 253) and few in-between values (a smooth white
glow core has them and stays). The keyed zone (the checker, a band along the outer edge; for a pedestal everything above the base,
which becomes a soft light column fading upwards) is un-blended from the light background (alpha from the distance to white, opaque
from 0.4 on) and its pale part smoothed over one cell. The crate, clock face, burst core and base metal are unchanged. Source files
are never edited; a remaster under the same name skips the step.

## Reveal (`KitReveal`)

The shared reward staging (`Scripts/Ui/Kit/KitReveal.cs`): `Pedestal(rarity)` = `pedestal_<tier>` with `aura_<tier>` behind (slow
spin + breathing) and a slot on top; `Crate(rarity)` = `crate_<tier>_closed` on one, `Open()` swaps to `_open` with `burst_*` +
`claim_effect` (+ `stars` and `confetti` from Legendary up); a second call skips to the end; `Celebrate` = `burst_gold` + `stars` +
`confetti` (victory); `Flash` = a one-shot effect (`upgrade_effect` on a doubled tile). Existing tweens only. One table maps the game
rarity to the kit tier by colour (`TierOfRarity`): Common → common, Rare (green) → uncommon, Epic (blue) → rare, Legendary
(purple) → epic, Mythic (red, the hottest) → mythic; currencies stage by worth (Diamonds Epic, Biomass Rare, the rest Common).
Used by the run chest (treasure pod: the rarest loot inside; Mythic chest; signal chest) and the run result (rewards on pedestals,
`banner_victory` / `banner_defeat`, score in `modal_reward` / `modal_standard`, stars as `medal_gold`, ×N on `02 burst_red`).

## Shop (`KitShop`)

The shop pieces (`Scripts/Ui/Kit/KitShop.cs`, batch 2): the Diamond ladder (`Ladder` = `diamond_single` → `small_pile` →
`large_pile` → `capsule` → `cargo` → `rift` in `LadderFrames` = `product_frame_gray` → `green` → `blue` → `purple` → `gold` → `gold`),
`PriceButton` (`price_button_green` real money, `blue` Diamonds with the Diamond icon, `gold` other currencies / free, `gray` Soon /
PENDING), `Corner` badges (`badge_plus` = first-purchase bonus still open, `badge_crown` = most Diamonds per dollar), `Sticker`
(`burst_*` with a short text), `Tag` (text centred on `ribbon_<colour>`'s front band, placed in the drawn ribbon's box, not the rect) and `PurchaseDialog` (`purchase_dialog` at its native aspect;
title band, message bar, cancel / confirm labels on the baked faces). Shop use: Diamonds tab header `offer_banner_planet` +
`mascot_worm` + `burst_gold` "x2" (shown while a pack still doubles), `divider_star`, then the ladder three to a row; offers on
`premium_panel` with 04 key art (starter `diamond_chest`, rolling `cargo_blue`, flash `cargo_orange`, gift `diamond_capsule` / a
crate) and ribbon tags (once, days, time left); items in `product_frame` by price; the Monthly Pass card on `premium_panel`.
Pull sections (Aliens / Blueprints / Parts, owner review 2026-11-29): the banner on `05 modal_reward` (its rays rise behind the
stage) with the banner name, time left and the round "?" (pity, odds, featured share in one dialog), the headline featured item
(alien sprite, building, part icon) big on its tier's `pedestal_` + `aura_` (`KitReveal.Pedestal`), up to two more featured items on
smaller pedestals beside it, the name and the tier on its `KitRarity` ribbon; the standard pool an Epic crate. Below: free 10×
`price_button_gold` with the red "!", Pull ×1 / ×10 in two columns, the pull currency on `price_button_purple`, Diamonds on
`price_button_blue`, the ad pull gold.

## Run decisions (`KitRun`)

The run's decision pieces (`Scripts/Ui/Kit/KitRun.cs`, batch 3), used by `SliceCards` and `RunScenes`:

- **Skill cards** (level-up draft, Mythic choice, Train, Offering, signature pick, Resonance, run-shop skills): the frame, tint and
  ribbon of the tier from the rarity table (`KitRarity`, below), a dark glass inside the frame's face (`KitSegmentedFrame.Insets`) with
  light keyword colours (`SliceCards.Keywords(text, onDark)`). The ornate frames are segmented, so a 4:1 card keeps their corners
  and ornaments undistorted.
- **Title banners** (`SliceCards.Header(..., banner)`, `RunScenes.Panel(..., banner)`), the title in the banner's measured face
  (`Face`): LEVEL UP and TRAIN `banner_worm`, MYTHIC! `banner_premium`, signatures, Offering, events, vendors and the outcome sheet
  `banner_chapter`, story quests `banner_transmission`.
- **Event options** framed by risk (`RiskOf`: several outcomes = gamble, a single outcome with a battle = fight, else safe):
  safe `product_frame_gray`, gamble `product_frame_gold`, fight the gray frame tinted red (the kit has no red frame).

## Rarity looks (`KitRarity`)

THE rarity → look table (owner 2026-11-29: "Legendary shall stay consistently purple"), read by the run cards (`KitRun`), the reveal
(`KitReveal`) and the rarity tiles (`KitV2.RarityFrameV3` / `SkinRarityTile`):

| Tier | Colour | Card frame | Tile frame | Tint | Ribbon | 04 reveal set | Burst |
|---|---|---|---|---|---|---|---|
| Common | grey | `frame_plain` | `product_frame_gray` | – | cyan | common | blue |
| Rare | green | `product_frame_green` | `product_frame_green` | – | green | uncommon | blue |
| Epic | blue | `frame_blue` | `product_frame_blue` | – | blue | rare | blue |
| Legendary | purple | `frame_portal` | `product_frame_purple` | – | purple | epic | purple |
| Mythic | red | `frame_portal` | `product_frame_gold` | red (1, 0.42, 0.42) | red | mythic (pink-red) | gold |
| Signature | gold | `frame_gold` | `product_frame_gold` | – | gold | legendary (gold) | gold |
| Coins (run) | amber | `frame_blue` | – | – | amber | – | – |

Mythic is the hottest, but kit v3 has no red frame: it borrows ornate pieces tinted red (Legendary's portal frame: same shape, red instead of purple). Missing red pieces for a true
Mythic (to order from the art session): a red wide frame (`05 frame_red`, the `frame_portal` / `modal_premium` class with its own
ornament), a red product / tile frame (`02 product_frame_red`), a red 04 reward set (`pedestal_` / `aura_` / `crate_red_closed` /
`_open`; today's `mythic` set is pink-magenta) and a red opening flash (`04 burst_red`; `02 burst_red` is a sticker, not a flash).
Common has no grey ribbon either (cyan stands in). The shop's Diamond ladder (`KitShop.LadderFrames`) is a price ladder, not a rarity.

## Segmented frames (`KitSegmentedFrame`)

Frames are never stretched whole (owner 2026-11-29: "cut the corners and embellishments and stretch only the generic
connectors"). `tools/art/kit3/segments.py` measures every frame on the imported file (the owner's remaster where there is one) into
`KitSegmentedFrame.Table`: the y segments (top first) and, per y segment, its own x segments, each fixed (corners, centred top /
bottom ornaments, walls, side pieces) or stretch (plain connectors). A connector is a run of columns / rows in which no frame pixel
(outside the face insets) changes by more than 30 from one to the next and the run drifts less than 10 (mean) from its start, so an
edge, ornament, sparkle or bevel breaks it; runs over the empty margin are dropped, x runs are paired with their mirror so a centred
ornament stays centred; a band with no run at all gets the calmest window each side (`frame_portal`'s and `modal_reward`'s top
band: their leaves / wings span the width). Lengths are px of the measured file; the C# scales them with the file's size, so a
high-res remaster drops in (re-run the script when a remaster changes the art's proportions; `KitSegmentedFrameTests` fails while
the table's size and the imported file's differ).

`Kit3Art.Apply` gives every table piece a `KitSegmentedFrame` mesh effect: the Image stays sliced (layouts read the same preferred size) but its mesh becomes the
grid, every fixed cell at one scale for both axes (`Multiplier`: the piece's native scale, so an ornament has one size on a card
and on a dialog, raised until the fixed segments of every band fit the rect), the connectors share the rest by their length (`Layout`). The cells are sub-rects (UVs) of the one sprite in one
mesh with shared edges: no seams, tint and raycasts stay the Image's. Segmented: `frame_gold`, `frame_portal`, `frame_blue`,
`frame_plain`, `frame_octagonal`, `modal_standard` / `premium` / `warning` / `reward` and the five `product_frame_*`. The title
banners are drawn whole at their own aspect (`KitRun.Height`), never stretched, so they need no segments. Stretch test:
`segments.py --sheet` (each frame with its cuts, at 2:1, 4:1 and 1:1.6).
- **Speech**: vendor and shopkeeper lines on `speech_light` (tail mirrored toward the speaker), story characters on `speech_dark`
  with the tail up toward the portrait.
- **Gamble result**: the landed SUCCESS! on `banner_victory` with `burst_gold` behind, NO LUCK on `banner_defeat`.

## Draw modes (`Kit3Mode`, applied by `Kit3Art.Apply` + `Kit3Fit`)

- **Whole**: drawn simple with its aspect (icons, markers, medals, emblems, crates, banners, round buttons, toggles).
- **Fixed**: 9-sliced in both axes at the piece's native scale (1 atlas px = 1.3 board px); the multiplier grows only when the rect is
  smaller than the borders, so corners never squash (panels, frames, cards, product frames).
- **FitHeight**: scaled to the rect's height, stretched in x between fixed ends (rect buttons, price buttons, dropdown).
- **FitWidth**: scaled to the rect's width, stretched in y (ornamented modals and frames: the ornament keeps its shape).

`Kit3Fit` re-applies on a rect change and on a sprite swap (a button's pressed / disabled art), so no caller sets
`pixelsPerUnitMultiplier` by hand.

## The switch and the id map

`KitTheme.V3` (default on). While on, `KitArt.Get(v2Id)` returns the v3 piece of `Kit3Art.V2Map`, and `KitV2.Skin` / `KitArt.Skin`
apply it, so every builder that loads a v2 id draws v3. Off = kit v2 exactly as before. v2 ids without an entry keep their v2 art.

| v2 id | v3 piece | Used by |
|---|---|---|
| `topbar` | `05_panels/frame_plain` (bleeds 70 px past top and sides) | `TopBand`: home and secondary top bars |
| `grid_panel` | `05_panels/frame_plain` | `Panel`, `PanelSkin`, `Kit.Card` |
| `dialog` (new) | `05_panels/modal_standard` | `Dialog`, `Confirm`, `Ui.Modal` |
| `grid_header` | `05_panels/panel_hologram` | `SectionHeader`, panel / dialog title bands, `Kit.Ribbon` |
| `feature_band` | `05_panels/frame_blue` | `ListRow`, teaser band |
| `hud_pill`, `currency_pill`, `timer_chip` | `05_panels/frame_blue` | toast, battle pills, currency pills, `StatusChip`, rail timers |
| `quick_band` | `05_panels/frame_blue` | home quick band |
| `side_rail` (new) | `05_panels/panel_hologram` (85 %) | home side rails |
| `nav_tile` | `05_panels/frame_octagonal` | nav tiles, `Card`, tooltip |
| `nav_tile_active`, `avatar_frame` | `05_panels/slot_purple` | active nav tile and card, avatar (frame under the portrait) |
| `edge_tab_left` / `_right` | `05_panels/frame_plain` (bleeds past the edge) | Guild / Modes tabs |
| `level_hex` | `05_panels/frame_hexagon` | season tier, teaser hex |
| `tab_active` / `tab_inactive` | `06_controls/button_rect_blue_selected` / `button_rect_gray_normal` | `Tabs`, `Ui.TabBar`, `Kit.TabChips` |
| `button_small_yellow` / `_blue`, `start_button` | `06_controls/button_rect_gold_normal` / `button_rect_blue_normal` | `SmallButton`, START |
| `round_button` | `06_controls/button_round_blue_normal` | `RoundButton`, settings button |
| `plus_button` | `02_shop/badge_plus` | currency pill "+" |
| `badge_red` | `01_banners/status_notification` (+ the white "!") | `Badge`: THE one marker |
| `pip_lock` | `01_banners/status_locked` | `LockSprite` |
| `icon_settings`, `icon_guild` | `03_icons/settings`, `03_icons/guild` | settings cog (`SettingsGlyph`), Guild edge tab |

Built directly from v3 (not through the map): back / help / close buttons are the whole icons `03_icons/back`, `help`, `close`
(`KitV2.IconButton`); `KitV2.Button` styles map to `06_controls/button_rect_<colour>_<state>` (Primary gold, Secondary blue, Danger
red, Neutral gray, Positive green, Premium purple; pressed and disabled are sprite swaps); reward / list tiles use
`02_shop/product_frame_<gray|green|blue|purple|gold>` by rarity (`SkinRarityTile`); `KitV2.Toggle` / `Checkbox` use
`06_controls/toggle_on|off`, `checkbox_on|off` (Settings: the online switch). Kept on purpose: the mail icon (v3 bakes a red dot),
the approved currency icons (blue stamina bolt, ore lump), the hub tab and rail icons, progress bars (v3 has no plain track / fill).

Open gaps (missing pieces, baked content, resolution): [ui-kit-v2-migration.md](ui-kit-v2-migration.md) "Kit v3 gaps".

## Borders of the sliced pieces

Measured on the imported file of the listed size; `BorderFor` scales them to a replacement file.

| Piece | Mode | Ref size (px) | Border l, b, r, t (px) | Scale |
|---|---|---|---|---|
| `01_banners/banner_worm` | FitHeight | 2155 × 687 | 1437, 0, 679, 0 | 3.43 |
| `02_shop/product_frame_gray` | Fixed | 378 × 500 | 63, 136, 61, 100 | 2.17 |
| `02_shop/product_frame_green` | Fixed | 375 × 500 | 70, 130, 67, 110 | 2.17 |
| `02_shop/product_frame_blue` | Fixed | 383 × 500 | 73, 111, 76, 106 | 2.19 |
| `02_shop/product_frame_purple` | Fixed | 383 × 500 | 105, 150, 103, 136 | 2.17 |
| `02_shop/product_frame_gold` | Fixed | 435 × 500 | 154, 212, 157, 143 | 2.16 |
| `02_shop/shop_panel` | Fixed | 500 × 374 | 188, 95, 189, 94 | 1.37 |
| `02_shop/premium_panel` | FitWidth | 500 × 335 | 0, 115, 0, 99 | 1.24 |
| `02_shop/purchase_dialog` | FitWidth | 500 × 291 | 0, 140, 0, 113 | 1.00 |
| `02_shop/price_button_green` | FitHeight | 500 × 174 | 94, 57, 58, 51 | 2.11 |
| `02_shop/price_button_gold` | FitHeight | 500 × 207 | 74, 70, 64, 66 | 2.56 |
| `02_shop/price_button_blue` | FitHeight | 500 × 262 | 85, 91, 90, 84 | 3.31 |
| `02_shop/price_button_purple` | FitHeight | 500 × 240 | 69, 80, 76, 78 | 3.08 |
| `02_shop/price_button_gray` | FitHeight | 500 × 246 | 72, 80, 70, 76 | 3.20 |
| `05_panels/modal_standard` | Fixed | 1012 × 594 | 309, 100, 291, 115 | 2.25 |
| `05_panels/modal_premium` | FitWidth | 1012 × 625 | 0, 149, 0, 203 | 2.07 |
| `05_panels/modal_warning` | FitWidth | 1012 × 671 | 0, 158, 0, 213 | 3.00 |
| `05_panels/modal_reward` | FitWidth | 1012 × 787 | 0, 290, 0, 304 | 2.93 |
| `05_panels/speech_dark` | Fixed | 1012 × 881 | 299, 211, 79, 87 | 4.10 |
| `05_panels/speech_light` | Fixed | 1012 × 534 | 377, 188, 103, 112 | 3.66 |
| `05_panels/speech_worm` | Fixed | 1012 × 388 | 398, 152, 57, 170 | 2.46 |
| `05_panels/panel_hologram` | Fixed | 1012 × 434 | 165, 139, 161, 100 | 3.03 |
| `05_panels/banner_portal` | Fixed | 1012 × 421 | 362, 174, 409, 171 | 2.63 |
| `05_panels/character_card` | Fixed | 1012 × 691 | 450, 317, 114, 299 | 2.28 |
| `05_panels/shop_card` | FitHeight | 952 × 1012 | 441, 0, 440, 0 | 3.33 |
| `05_panels/quest_card` | Fixed | 1012 × 962 | 350, 271, 343, 450 | 3.24 |
| `05_panels/event_card` | FitHeight | 1012 × 846 | 353, 0, 459, 0 | 2.88 |
| `05_panels/comparison_panel` | FitHeight | 1012 × 659 | 459, 0, 458, 0 | 2.21 |
| `05_panels/scroll_panel` | Fixed | 1012 × 490 | 56, 78, 125, 64 | 1.99 |
| `05_panels/frame_blue` | Fixed | 1012 × 560 | 210, 148, 214, 123 | 3.56 |
| `05_panels/frame_gold` | FitWidth | 1012 × 596 | 0, 184, 0, 182 | 3.35 |
| `05_panels/frame_portal` | FitWidth | 1012 × 626 | 0, 185, 0, 218 | 3.42 |
| `05_panels/frame_plain` | Fixed | 1012 × 546 | 158, 145, 160, 122 | 3.75 |
| `05_panels/frame_octagonal` | Fixed | 1012 × 733 | 169, 191, 190, 152 | 4.63 |
| `05_panels/slot_purple` | Fixed | 1002 × 1012 | 155, 200, 146, 169 | 7.65 |
| `05_panels/frame_hexagon` | Fixed | 1012 × 886 | 277, 397, 273, 408 | 6.15 |
| `06_controls/button_rect_blue_normal` | FitHeight | 500 × 154 | 44, 35, 47, 39 | 1.75 |
| `06_controls/button_rect_blue_pressed` | FitHeight | 500 × 185 | 47, 41, 46, 42 | 2.21 |
| `06_controls/button_rect_blue_selected` | FitHeight | 500 × 206 | 217, 65, 82, 47 | 2.23 |
| `06_controls/button_rect_blue_disabled` | FitHeight | 500 × 186 | 46, 39, 46, 42 | 2.15 |
| `06_controls/button_rect_green_normal` | FitHeight | 500 × 156 | 37, 36, 42, 35 | 1.75 |
| `06_controls/button_rect_green_pressed` | FitHeight | 500 × 185 | 49, 37, 48, 40 | 2.21 |
| `06_controls/button_rect_green_selected` | FitHeight | 500 × 197 | 95, 55, 82, 45 | 2.23 |
| `06_controls/button_rect_green_disabled` | FitHeight | 500 × 187 | 43, 40, 45, 38 | 2.16 |
| `06_controls/button_rect_gold_normal` | FitHeight | 500 × 156 | 38, 34, 41, 34 | 1.75 |
| `06_controls/button_rect_gold_pressed` | FitHeight | 500 × 188 | 48, 40, 43, 42 | 2.21 |
| `06_controls/button_rect_gold_selected` | FitHeight | 500 × 203 | 70, 60, 62, 42 | 2.23 |
| `06_controls/button_rect_gold_disabled` | FitHeight | 500 × 187 | 44, 39, 45, 38 | 2.16 |
| `06_controls/button_rect_purple_normal` | FitHeight | 500 × 154 | 38, 34, 39, 35 | 1.75 |
| `06_controls/button_rect_purple_pressed` | FitHeight | 500 × 185 | 45, 40, 42, 40 | 2.21 |
| `06_controls/button_rect_purple_selected` | FitHeight | 500 × 197 | 82, 57, 52, 47 | 2.23 |
| `06_controls/button_rect_purple_disabled` | FitHeight | 500 × 187 | 46, 38, 45, 39 | 2.16 |
| `06_controls/button_rect_red_normal` | FitHeight | 500 × 155 | 40, 33, 41, 36 | 1.74 |
| `06_controls/button_rect_red_pressed` | FitHeight | 500 × 188 | 44, 40, 49, 44 | 2.21 |
| `06_controls/button_rect_red_selected` | FitHeight | 500 × 201 | 50, 52, 73, 44 | 2.24 |
| `06_controls/button_rect_red_disabled` | FitHeight | 500 × 184 | 46, 39, 46, 36 | 2.16 |
| `06_controls/button_rect_gray_normal` | FitHeight | 500 × 147 | 53, 36, 40, 33 | 1.74 |
| `06_controls/button_rect_gray_pressed` | FitHeight | 500 × 177 | 42, 35, 39, 42 | 2.25 |
| `06_controls/button_rect_gray_selected` | FitHeight | 500 × 190 | 51, 49, 52, 41 | 2.24 |
| `06_controls/button_rect_gray_disabled` | FitHeight | 500 × 176 | 45, 38, 45, 38 | 2.16 |
| `06_controls/dropdown_closed` | FitHeight | 500 × 102 | 32, 31, 86, 28 | 1.49 |
| `06_controls/quantity_normal` | FitHeight | 500 × 112 | 128, 58, 126, 47 | 1.59 |
| `06_controls/quantity_alt` | FitHeight | 500 × 114 | 128, 56, 128, 50 | 1.58 |
