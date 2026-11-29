# Modular controls V2 (trial)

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
- **Text (owner, 2026-11-29): TMP** on the modular prefabs and the Settings screen; other screens keep `UnityEngine.UI.Text`.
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
