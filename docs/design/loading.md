# Loading screen, splash and app icon

What the player sees from tapping the icon to the home screen, and where the art session's files go. Every slot has a
code-drawn placeholder today; an approved file dropped at its path replaces it 1:1 (same name, no code change).

## Sequence

1. **Android system splash** (Android 12+): navy background (`#1d1b33`, the kit's ink) with the app icon's adaptive
   foreground centred. Unity writes the background colour from the splash colour; `AndroidSplashPatch`
   (`Assets/Editor/BrandingSetup.cs`, a post-generate Gradle step) copies `app_icon_fg.png` in as
   `@drawable/rs_splash_icon` and makes the window background navy instead of black.
2. **Engine start**: no "Made with Unity" splash (`PlayerSettings.SplashScreen.show = false`); any frame before the first
   UI frame is the same navy.
3. **Loading screen** (`Assets/Scripts/App/LoadingScreen.cs`): the first thing the app draws, on its own overlay canvas
   above the app. Built in `AppBootstrap.Awake` before the app, so the first rendered frame is already the loading screen.
   - full-screen illustration (`loading_bg`), placeholder: the calm home sky (`HubBackdrop` grade + vignette);
   - the logo in the upper third (`logo`), placeholder: "ROGUE / STARS" in the display font with the kit's navy outline
     (`KitV2.Text`, so it follows the global display font);
   - a progress bar in the bottom band (kit `hp_frame` + `hp_rage_yellow`, owner 2026-11-28) and a gameplay tip under it
     that changes every 4 s (`LoadingScreen.Tips`: short, round numbers), over a soft navy shade.
4. **Fade into the home** (0.35 s) once the boot flow is ready.

### Readiness

The loading screen waits for `ClientApp.ConnectionStatus` to leave `connecting`, i.e. the callback of
`IGameService.Connect` in `ClientApp.Start`: the content is loaded (service construction), auth (Firebase / dev auth) and
the session / state sync (`POST /v1/session`) are done, or the local save is loaded offline. On failure the existing
"Connection failed" modal (Retry / Play offline) is already up under the overlay when it fades. It stays at least 1 s (no
flash) and at most 30 s (`MaxWaitSeconds`: a hanging login never blocks the app; requests themselves time out after 20 s).
The bar shows the boot steps' floor and creeps toward 90% while waiting, filling up only when ready.

Batchmode editor runs (tests, screenshot showcases) skip the loading screen so their shots show the app;
`LoadingShowcaseTests` shows it by hand.

## Art slots

| Slot | Path | Format | Placeholder |
|---|---|---|---|
| `app_icon_fg` | `client/RogueStars/Assets/Art/AppIcon/app_icon_fg.png` | 432×432 PNG, transparent; motif inside the central 288 px (adaptive safe zone, ~66%). Also the Android 12 splash icon. | pink disc, navy rim, white star |
| `app_icon_bg` | `client/RogueStars/Assets/Art/AppIcon/app_icon_bg.png` | 432×432 PNG, opaque, full bleed (the launcher masks it) | navy with a lighter centre |
| `app_icon_full` | `client/RogueStars/Assets/Art/AppIcon/app_icon_full.png` | 512×512 PNG, opaque, square, full bleed: default icon + Play Store listing icon | bg + fg composited |
| `loading_bg` | `client/RogueStars/Assets/Art/Resources/Art/Ui/Loading/loading_bg.png` | portrait (owner art 2026-11-28: 942×1670), scaled to cover the screen at its own aspect (a tall phone crops the sides); keep the bottom band calm for the bar and tip | calm home sky |
| `keyart_battle_landscape` / `keyart_battle_portrait` | `client/RogueStars/Assets/Art/Resources/Art/Ui/Loading/` | battle key art (1672×941 / 941×1672), imported, not used in game yet | — |
| `logo` | `client/RogueStars/Assets/Art/Resources/Art/Ui/Loading/logo.png` | transparent PNG, ~900×400 box (fitted, aspect kept) | "ROGUE STARS" set in code |

- The app icon files are imported as plain uncompressed textures (`AppIconImport`); `BrandingSetup.Apply` (part of
  `ProjectSetup.Apply`, which the Android build runs) wires them into the player settings and writes a placeholder only for
  a missing file — an approved file is never overwritten. After replacing an icon, no settings change is needed (the slots
  reference the files by GUID; keep the `.meta` files).
- **Logo with or without text:** an emblem without text keeps the title set in code under it. If the approved logo includes
  the "ROGUE STARS" wordmark, set `LoadingArt.LogoIncludesTitle = true`.
- No text baked into the icon (it must read at 48 px).
