# Modular controls V2 (trial → rollout A)

The owner's "Rogue Stars Modular UI Controls V2" (2026-11-29, package `~/AI/assets-incoming/modular_v2/`: `INSTRUCTIONS.md`,
`manifest.json`, `themes.json`, `legacy_mapping.json`, `QA.json`, `Reference/V1_INSTRUCTIONS.md`). One shared base per shape
(rect / round) drawn by a mask shader with the theme colours, so one set of masks + 24 shared materials replaces the precomposed
per-colour button PNGs. **Trial on one screen: Settings.** No other screen is migrated, no legacy asset is removed.

## Legacy inventory (how controls are built today)

All UI is built in code (no prefabs, no scenes), labels are `UnityEngine.UI.Text` (Paytone One / Fredoka, `Ui.Outlined`).

| Control | Builder (call sites in `Scripts/`) | Look |
|---|---|---|
| Chunky button | `Ui.Button` (152), `Ui.ButtonWithReason` (9) | code-drawn rounded face + lip + shine (`Kit.Decorate`), colour tint per `Theme` colour, `UiButtonLook` disabled |
| Kit button | `Kit.Button` (23) → `KitV2.Button` | kit v3 precomposed PNG per colour × state (`06_controls/button_rect_<colour>_<state>`), Button SpriteSwap, `KitButtonLook` |
| Round / icon / back / close / speed / settings | `HubKit.RoundButton` (6), `KitV2.RoundButton`, `IconButton`, `BackButton`, `CloseButton`, `SpeedButton`, `SettingsButton` | kit v2 / v3 whole PNGs (approved speed button kept) |
| Toggle / checkbox | `KitV2.Toggle` (1: Settings), `KitV2.Checkbox` (0) → `KitToggle` | kit v3 `toggle_on/off`, `checkbox_on/off` PNGs |
| Tabs | `Ui.TabBar` (6), `KitV2.Tabs` (2) | v3 `button_rect_blue_selected` / `gray_normal` |
| Text field | `Ui.Input` (5) | code-drawn rounded panel, `InputField` |
| Slider, dropdown, radio, quantity, pagination | none (the jump-to-day modal steps with ±1 / ±7 buttons) | — |

## Layout

| What | Where |
|---|---|
| Masks (8: rect / round × normal / pressed, A + B) | `Assets/Ui/Modular/Masks/` |
| Ordinary sprites (31: symbols, selection overlays, track, fill, field, divider) | `Assets/Ui/Modular/Sprites/` |
| `themes.json`, `manifest.json`, `legacy_mapping.json` (copies; themes.json is the colour source) | `Assets/Ui/Modular/Data/` |
| Shader `RogueStars/UI/ButtonMask` | `Assets/Ui/Modular/Shaders/RSButtonMask.shader` |
| 24 shared materials `RSButton_<theme>_<shape>_<state>.mat` | `Assets/Ui/Modular/Materials/` |
| 12 skins `RSSkin_<theme>_<shape>.asset` (`RSButtonSkin`) | `Assets/Ui/Modular/Skins/` |
| Prefabs `RSButton_Rect`, `RSButton_Round`, `RSToggle`, `RSCheckbox`, `RSRadio`, `RSSlider`, `RSDropdown`, `RSQuantity`, `RSPagination`, `RSField` | `Assets/Ui/Modular/Prefabs/` |
| `RSControlTheme` (skins by theme × shape, sprites, prefabs; loaded once) | `Assets/Ui/Modular/Resources/` |
| TMP font assets + presets | `Assets/Resources/Fonts/TMP/` (TMP Essentials in `Assets/TextMesh Pro/`) |
| Runtime | `Scripts/Ui/Modular/` (`RSButtonSkin`, `RSButtonSkinView`, `RSControlState` + `RSButtonState` / `RSToggleState` / `RSSliderState` / `RSDropdownState`, `RSQuantity`, `RSPagination`, `RSSliceFit`, `RSControls` builders), `Scripts/Ui/Kit/KitLabel.cs` |
| Generator | `Editor/ModularControlsSetup.cs` (+ `ModularImportSettings` postprocessor) |

`Reference/` and `SourceVectors/` stay outside Assets. Re-run (deterministic, updates in place, GUIDs kept):

```
arch -arm64 $U -batchmode -nographics -projectPath $P -executeMethod RogueStars.Client.Editor.ModularControlsSetup.ImportTmpEssentialsCli   # once, no -quit
arch -arm64 $U -batchmode -nographics -quit -projectPath $P -executeMethod RogueStars.Client.Editor.ModularControlsSetup.Build
```

(`RSDropdown.prefab` re-saves with its YAML blocks reordered — same content, two children named "Selection".)

Import (`ModularImportSettings`, as INSTRUCTIONS): mask A Sprite / mask B Default texture, sRGB off, alpha from input, alpha is
transparency off; ordinary sprites sRGB on, alpha is transparency on; all Single, Full Rect, PPU 100, RGBA32 uncompressed
(Android / iOS / Standalone overrides), no mips, clamp, bilinear, NPOT none, manifest border (L, B, R, T). Not atlased: the masks
must not be, and the project's sprite packer is off (`m_SpritePackerMode: 0`), so the ordinary sprites are not atlased either
(deviation: an atlas needs a project decision).

## Runtime

- **Skin view** (`RSButtonSkinView`, owner's starter source): swaps mask A sprite + shared material between normal / pressed, the
  gray skin while not interactable, toggles the independent gold selection overlay. Image.color stays white. No runtime material
  is ever created (a parent `Mask` makes uGUI's own shared stencil variant, as for every Image).
- **State** (`RSControlState`, next to the native Selectable with transition None — callbacks, navigation, onClick untouched):
  pointer down / up / enter / exit (pressed while down and inside), submit (100 ms pressed flash), focus (selected by navigation,
  not by a tap), persistent `Selected`, interactable changes (polled, incl. CanvasGroup), OnDisable (released). `Locked` =
  not interactable + lock symbol. The app-wide `UiPress` scale feedback still applies.
- **Rect 9-slice** (`RSSliceFit`): pixelsPerUnitMultiplier = sprite height / rect height, so the artwork keeps its proportions at
  any height (corners never squash; minimum width ≈ 0.41 × height).
- **Controls** per the V1 recipes: switch (track + round knob, blue + check on / gray off), checkbox (square rect base + check),
  radio (round + dot, ToggleGroup), slider (track, fill hidden at 0, blue / purple round handle), dropdown (TMP_Dropdown: rect
  base, down / up symbol, field-sprite list with rect-base rows), quantity (minus / field / plus, clamped, locked), pagination
  (gray dots, selected blue + overlay), divider.
- **Text (owner, 2026-11-29): TMP** on the modular prefabs and the Settings screen (since rollout A everywhere, see below).
  `KitLabel.Label(...)` is the one helper; dynamic SDF assets `PaytoneOne SDF` / `Fredoka SDF` (90 pt sampling, padding 9,
  1024² atlas, ASCII + common symbols prebaked) with three presets per font: Plain (the font material: navy on light or any
  vertex colour), Outlined (white face, thin navy outline grown outward, `_OutlineWidth` = `_FaceDilate` = 0.22), Dim (grey face,
  60 % outline: disabled captions).

## Settings migration

`SettingsScreen.Modular` (default on; off = main's controls exactly). Mapping (legacy_mapping themes via `RSControls.ColorOf`):
Accent → gold (Save & reconnect, Jump to day, Link Play Games), Bad → red (Reset progress), Theme.Button → blue (Unlock / Relock
features, the jump modal's ±1 / ±7 steps), online switch → `RSToggle`, server URL / display name → `RSField` (TMP_InputField),
section / note / key-value labels → TMP. Names (`Button:Save & reconnect`, `DevReset`, `DevJump`, `DevUnlockAll`,
`JumpDay±N`, `Toggle:Online`, `JumpDay`, `JumpProfileNote`) and every callback are kept. Not migrated: the shared modal frame
and its Cancel / Reset / Jump buttons (`Ui.Modal`) and the profile tabs (`Ui.TabBar`) — shared with other screens.
Settings has no checkbox; the checkbox / radio / slider / dropdown / quantity / pagination are only on the showcase sheet.

Tests that look up `Text`: `DevToolsCardTests` (JumpDay, JumpProfileNote) and `CreatureAnimTests` (AnimLevel caption) read
TMP_Text or Text; `ScreenSmokeTests` counts Text + TMP_Text. New: `ModularControlsTests` (EditMode: materials vs themes.json,
import settings, state driving, no material instances, toggle / quantity, Settings wiring); showcase
`ModularControlsShowcaseTests` (PlayMode, explicit: `Settings`, `Sheet` = settings legacy / after with UnityStats + the control
sheet + texture memory log).

## Trial findings

- **Shader**: compiles unchanged in structure on 6000.6 / built-in RP / linear. Adapted: exact sRGB↔linear (UnityCG's
  `LinearToGammaSpace` / `GammaToLinearSpace` are approximations), the canvas' `vertexColorAlwaysGammaSpace` honoured like
  UI-Default. RectMask2D (with softness), stencil Mask, CanvasGroup fade and alpha all work in the sheet. Not tested: Gamma
  colour space (the project is linear), device GPUs (GLES3 / Vulkan / Metal precision), SRP.
- **Colour**: rendered faces match themes.json exactly in linear space (blue #159edc, pressed #1183b7, green #55b54b, gold
  #e8b332, red #d94e60, gray #8793a7).
- **Geometry vs V1**: highlight line and lower bevel stay inside the base at every size (no floating highlights), corners round
  at 36–150 px heights. The pressed masks are byte-identical to the normal ones: pressed is a colour change only (no inset).
  Stencil `Mask` edges are hard (expected; RectMask2D is smooth).
- **Visual differences vs main** (owner to judge): the field sprite is a navy panel (was a dark brown rounded panel); buttons are
  flat-faced kit V2 bases instead of the glossy orange / brown chunky ones; Unlock features is blue (was brown); the switch knob
  is a gray / blue disc on the navy track. TMP outline is thinner and crisper than `UnityEngine.UI.Outline` (which offsets copies);
  thickness is one constant (`OutlineWidth`).
- **Missing references**: none in the package (all 39 PNGs + manifest entries). Gaps: no pressed-geometry, no TMP in the
  project before (TMP Essentials imported), no sprite atlas (packer off), approved speed button untouched.
- **Texture memory** (RGBA32 uncompressed as instructed): masks 2.5 MB (8 textures), ordinary sprites 7.3 MB (31; the 25
  256² symbols are 6.3 MB of it), TMP atlases 2 × 1 MB Alpha8 (+ CPU copies, dynamic). The editor's `Profiler` reports 2× (CPU
  copy). Compression (ASTC) of the ordinary sprites would cut that ~4–8×; the masks must stay uncompressed.
- **Batching** (batchmode, `UnityStats` after a manual camera render; a device Frame Debugger is needed for real numbers):
  Settings legacy 1 SetPass / 21 draw calls, modular 11 SetPass / 28 draw calls; the full sheet 58 / 99. Every distinct ButtonMask
  material (theme × state) and each TMP preset is its own material, and every mask / sprite texture breaks a batch, so mixed-theme
  screens split more than the old single-material UI. Frame time and GPU cost need a device.

# Rollout A (owner, 2026-11-29: "Apply these modular assets and the TMP everywhere")

The shared layer draws the modular controls and TMP, so every screen lifted at once. Screen code was only touched where a caller
reached into the old images (noted below); bespoke per-screen pieces are listed under "Rollout gaps" for the phase-2 batches
(`docs/design/ui-kit-v2-migration.md`). Showcase: `RolloutAShowcaseTests` (explicit PlayMode, needs graphics): one combined
`sheet.png` (home, worm, battle HUD, run board HUD, shop, a dialog, settings, the control sheet) + the full-size shots and
"[rollout-stats]" for home / battle.

## Tiles and bars package (`~/AI/assets-incoming/modular_tiles_bars/`)

Additive to V2, its own folder so its `track` / `fill` never clash with V2's: `Assets/Ui/Modular/TilesBars/{Masks,Sprites,Data}`
(10 masks, 5 ordinary reference sprites, themes / manifest / migration / QA JSON). Same import rules as V2
(`ModularImportSettings`); borders per INSTRUCTIONS.md: frames and track 96 px left / right, fill 30 px, tile none (its
manifest says 160 — the instructions win). Generated by `ModularControlsSetup.Build` (re-runnable, GUIDs kept; env
`ROGUESTARS_MODULAR_TILES` overrides the package path):

| What | Asset |
|---|---|
| 14 shared ButtonMask materials (palettes from the package's themes.json) | `Materials/RSTile_<common…mythic,neutral>.mat`, `RSBar_standard_frame`, `RSBar_season_frame`, `RSBar_track`, `RSBar_fill_<health,shield,rage,season,xp>` |
| 6 tile skins (normal = pressed: the package has no pressed state) | `Skins/RSSkin_tile_<theme>.asset` |
| Prefabs | `RSBar` (standard frame), `RSSeasonBar` (season frame + season fill), `RSTile` (tile button: skin view, V2 selection overlay, icon slot, label) |
| Runtime | `RSBar` (root = the frame's visible box; "Art" extends the 12/104 transparent padding; track → "Area" (Secondary shield behind Value) → frame → label; `leftInset` = the BarIcon slot), `RSBarFill` (value rect, anchorMax.x = value: the fill's visible bounds (6 / 38 px source padding) match the rect, never narrower than its two 30 px caps, hidden at zero by scale 0), `RSControls.Bar / Tile / ApplyTile / TileOf / FillOf`, `RSTile`, `RSFill` |

Tests: `ModularTilesBarsTests` (materials vs themes.json, borders / import, bar geometry: aperture, value, caps clamp, hidden at
zero, layering, shield behind health; tiles square with the theme material).

## TMP everywhere

`UnityEngine.UI.Text` is gone from runtime, editor and test code (0 uses; `InputField` too). `Ui.Label` is the one text creator
(a `TextMeshProUGUI` set up by `KitLabel.Setup`); `Ui.Display` / `Caption`, `KitV2.Text`, `Kit.Title`, `SliceKit.Chunky`,
`SummonKit.Chunky` build on it. Mapping: `Ui.Outlined` / `Ui.Plain` = the TMP Outlined / Plain presets (shared materials; the
outline is always the kit navy), `KitFit` = TMP auto size (+ ellipsis overflow: the full text stays in `text`), best fit → auto
size, wrap / overflow → `textWrappingMode` / `overflowMode`, rich text, bold / italic, `TextAnchor` → `Ui.Align` (middle rows on
the midline), line spacing 0.9 → `KitLabel.TightLines`. `KitLabel.SetFont` switches display / body font and keeps the preset
(a bare `font =` resets the material). Fonts stay the TTFs in `Resources/Fonts` as TMP sources; glyphs the kit fonts lack
(★ ☆ ✓ ✕ → ⚒ …, which the legacy Text took from the OS font) come from **DejaVu Sans SDF** (Bitstream Vera licence,
`Resources/Fonts/DejaVuSans-LICENSE.txt`) in both fonts' fallback tables. `Ui.Input` = `RSField` (TMP_InputField).
Note: the dynamic font assets grow (glyph / kerning tables) whenever the editor renders text; don't commit that growth
(revert `Resources/Fonts/TMP/*.asset` after showcase / test runs unless the generator changed them).

## What draws modular now

| Shared builder | Now |
|---|---|
| `Ui.Button` / `ButtonWithReason` | `RSControls.Button`, theme from the colour (`RSControls.ColorOf`: accent / gold / warn → gold, bad → red, good → green, premium / purple → purple, the default button colour → blue; other colours by hue; greyish or very dark → gray). Faces with alpha < 0.5 (invisible hit areas) stay plain |
| `Ui.SetButtonColor` | swaps the shared skin |
| `KitV2.Button` / `ButtonPair`, `Kit.Button` (all tones), purchase / price buttons, modal buttons | rect buttons: Primary gold, Secondary blue, Danger red, Neutral gray, Positive green, Premium purple; the icon in the symbol slot |
| `KitV2.Tabs`, `Ui.TabBar`, `Kit.TabChips` | rect buttons: selected blue + the V2 selection overlay, idle gray; the red "!" badge kept |
| `KitV2.BackButton` / `HelpButton` / `CloseButton` / `RoundButton` / `SettingsButton`, `Kit.BackButton` | round buttons: back / settings blue with the V2 symbol, help blue "?", close red with the cross |
| `KitV2.SmallButton` | rect button at its board rect |
| `KitV2.CurrencyPill` "+" | green round face + plus symbol (static; the pill is the tap) |
| START (`KitV2Home.StartButton`) | gold rect face (static; the caller's tap and `UiPress` feedback) |
| `KitV2.Toggle` / `Checkbox` | `RSToggle` / `RSCheckbox` |
| `KitV2.Bar` (battle HP / shield / rage, loading), `KitV2.ProgressBar`, `Ui.Bar` | `RSBar` (fill theme from the kit id / colour hue; icon slot via `KitV2.BarFillFrom`) |
| home season bar (`KitV2Home.SeasonBar`) | `RSSeasonBar` (season frame, purple fill; the level hex over the left end) |
| feature teaser mini bar | `RSBar` with the gold rage fill |
| `tile_*`, `skill_tile`, `skill_tile_active` (`KitV2.Skin`), `KitV2.SkinRarityTile` (reward slots, part tiles, battle skill tiles) | the universal tile of the theme (fixed square) |
| unchanged by design | the approved speed button, kit v3 frames / panels / dialogs / section headers / badges, the one red "!" marker, the BarIcon slot and IconLabel group rules |

Screen code touched only where it reached into the old pieces: `BattleHud.HpFill` is now the value rect, `MinigameHost` /
`RunHud` / `ShopScreen.Pulls` use `UiBar.Holder` / `UiBar.SetColor`, the battle popup no longer fades an `Outline` (TMP fades
the outline with the text), `HubKit.RoundButton` / `Kit.Button` (danger, v2) skip their old face tweaks on a modular button.

## Batching (rollout A, batchmode `UnityStats` after one UI camera render, same state as the baseline)

| Screen | Before (main) | After |
|---|---|---|
| Home | 3 SetPass / 69 draw calls | 21 SetPass / 66 draw calls |
| Battle | 1 SetPass / 61 draw calls | 33 SetPass / 69 draw calls |

Draw calls stay flat, SetPass passes go up: every ButtonMask material (theme × state, tiles, frame / track / fill) and every TMP
preset (Paytone / Fredoka × Plain / Outlined, the DejaVu fallback) is its own material, where the old UI was one default UI
material with a sprite atlas. A device Frame Debugger is needed for real cost; options if it matters: fewer presets per
screen, one TMP atlas for both fonts, sorting bars / tiles so equal materials neighbour each other.

## Rollout gaps

Bespoke per-screen pieces with no modular / kit v3 equivalent in the shared layer yet (screen · element · why). Phase-2 batches
pick these up one by one.

| Screen | Element | Why |
|---|---|---|
| Run board (`SliceHud`) | HP bar, level pill XP track, ATK / DEF / coin pills, cog | code-drawn `RoundPanel` / Filled images, not `KitV2.Bar` / `Ui.Bar`: no modular bar yet |
| Run board (`RunScreen`) | fork "Go left / right" buttons | `Ui.Button` (now modular) plus the screen's own `UiShapes.Outline` ring and an outlined Chunky caption on top of an empty label: the ring doubles the frame |
| Run board (`RunScreen`) | dice "Hold for Auto" stand, speed chip | bespoke art (the approved speed button stays) |
| Battle (`BattlePlaybackScreen`) | boss HP frame | the gold `UiShapes.Outline` rim round the HP holder now sits outside the modular frame; the package has no boss frame (season frame is the closest gold) |
| Battle | skill tile firing state | rare tile + the old lime glow ring; the V2 selection overlay is not applied yet (owner to pick: overlay vs glow) |
| Battle HUD (`BattleHud`) | XP strip in the level pill | a Filled image, not a bar builder |
| Summon (`SummonKit`) | `ActionButton` (CLAIM / Draw) | builds a content column inside the button and tints its caption dark (`Theme.TextOn`), which reads poorly on the modular faces |
| Summon (`SummonKit`, `SummonEventScreen`, `SummonPassScreen`) | side buttons, skip-animation box, pass claim cells | own `Button` + images |
| Quests (`QuestsScreen`) | task progress pill | its own `pill_track` decoration, not `Ui.Bar` |
| Shop (`ShopScreen`) | timer ring on offers | a radial Filled ring: no modular ring |
| Parts (`PartTileView`) | `tile_empty`, `tile_selected`, `tile_equipped` | not in the package's migration.json (empty / selected / equipped states) — kit art kept |
| Hub (`HubKit`) | `IconButton`, `PlayCard`, teaser cards, `Ui.CardButton` | card-shaped tap areas, no modular card |
| Hub / app bar (`ClientApp`, `HubScreen.CrashSite`, `HubCreatureTap`) | profile chip, wallet pills, crash-site pod, creature taps | own `Button` + art (pills are not controls in the packages) |
| Portals (`PortalsScreen`) | map node buttons | bespoke node art |
| City (`CityScreen`) | build / edit buttons on the map | own `Button` |
| Pull reveal (`PullReveal`) | tap-to-continue | own `Button` |
| Skill tooltip (`SkillTileView`) | close / tile taps | own `Button` |
| Any | radio, slider, dropdown, quantity, pagination | the modular builders exist (`RSControls`) but no screen uses such a control yet (the jump-to-day modal steps with ±1 / ±7 buttons) |
| Any | "locked" buttons | the shared builders have no locked state parameter; screens draw their own lock (`RSButtonState.Locked` = disabled + lock symbol is ready for the batches) |
| Any | edge tabs, nav tiles, panels, dialogs, section headers, ribbons | no modular piece: kit v3 kept (as instructed) |
