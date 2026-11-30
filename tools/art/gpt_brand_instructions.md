# Rogue Stars: Title and Logo

## Objective

Create the **title wordmark, the logo mark and the app icon** for the mobile game **Rogue Stars**. They must match the quality of the owner-approved art in `references/style/` and say at a glance what this game is.

`manifest.json` is authoritative. It lists every deliverable with its exact size, background, where it is used and what it must do. It also has a short description of the game (`game`, `hero`) and the owner's feedback on everything tried so far (`owner_feedback_so_far`). Read that feedback first: it is the most important input in this package.

## The game in one breath

You raise a tiny **pink worm** into a mech-enhanced god-worm who leads an alien civilization. Runs are dice-board roguelike adventures across alien worlds, with auto-battles against monsters and bosses. The tone is funny, bold, colourful cartoon space adventure, never grim. **The worm is the face of the game.**

## What is supplied

- `references/style/`: the **target quality**. These are the base worm, three hero skins, the loading screen and the battle key art. Match their polish, colour and line quality.
- `references/characters/`: the cast (aliens, bosses), in case a design uses them.
- `previous/shortlist/`: earlier attempts that are still open: titles the owner liked or asked to develop, and three logo-mark candidates the owner has not reviewed yet. `manifest.shortlist_notes` says what each one is and what the owner said about it.
  - The **bubble lettering (s9401)** is the owner's chosen aesthetic.
  - **The worm being part of the title** is the direction the owner wants explored.
- `previous/rejected/`: app icons, emblems and badges the owner rejected. Generic stars, portals and shields say nothing about this game. Do not repeat them.
- `current_in_game/`: today's placeholder app icon, and the loading screen the title is placed on (upper third).

## Process

**Step 1: exploration.** Before you make the finals, show the owner:

- **4 directions for the title wordmark**, all in the bubble-lettering family but different in layout (straight, arc, stacked, playful bounce). At least 2 of them have the worm built in: peeking from behind the letters, or forming a letter (the O, an S, or wrapping around).
- **4 directions for the logo mark**: small, text-free symbols that capture the game. Starting points include the worm's face or silhouette combined with a star, a die or a planet. Explore freely, but every mark must still read at 48 px.
- Show each direction on a **mock-up**:
  - the title over `current_in_game/loading_bg.png` (upper third);
  - the mark at 512, 96 and 48 px;
  - the mark as an app icon in a circle mask and a rounded-square mask.

**Step 2: finals.** Once the owner picks, produce every deliverable in `manifest.deliverables` from the picked directions.

## Rules

- **Spelling:** the title reads exactly `ROGUE STARS`. No other text, no tagline, no ™.
- **The worm:** use the real worm design from `references/style/base_worm.png`. Keep its shape, its pink, its face and its proportions. Do not invent a different worm. It has no arms.
- **Outline:** a bold dark navy outline (`#1d1b33`) on the letters and the mark, as in the game art.
- **Readability:** the title must read over the busy battle art of the loading screen, using a strong outline and a solid fill rather than a background box. The mark and the app icon must read as a silhouette at **48 px**.
- **No text** in the logo mark or the app icon.
- **Transparency:** transparent deliverables have genuine alpha, a clean anti-aliased edge and no halo. Keep at least 2 px of empty margin. Opaque deliverables are full bleed.
- **Adaptive icon:** the `app_icon_fg` motif must sit inside the central 288 × 288 px of its 432 canvas. `app_icon_bg` is a calm, motif-free background.
- **Consistency:** the mark, the wordmark, the lockup and the app icon are one family: the same outline, the same palette and the same light from the top-left.

## Deliverables

Return a single ZIP archive containing:

- `exploration/`: the Step 1 direction sheets and mock-ups.
- `final/`: every file in `manifest.deliverables` at its exact size and filename, plus `app_icon_full_512.png`.
- `final/mockups/`: the finals on the loading screen, at small sizes and in both icon masks.
- A short report: the reasoning behind each direction, which one became final, and anything that could not be met.

Do not silently omit deliverables. Do not claim the spelling, the readability at 48 px or the adaptive safe zone were met unless they were: check them on the mock-ups.
