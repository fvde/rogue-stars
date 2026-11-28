# Rogue Stars: Asset Unification Instructions

## Objective

Replace two existing asset sets of the mobile game **Rogue Stars** with one **unified, higher-quality set**:

- **Batch 1:** 30 skill icons (`batch1_skill_icons/`)
- **Batch 2:** the complete UI kit (`batch2_ui_kit/`)

The current assets were made over many sessions and drift in outline weight, lighting, detail level, padding and colour. **Consistency is the main goal.** Every asset in both batches must look like it was drawn by one artist, on one day, with one set of rules. Quality comes second only to that.

Everything you need is in `manifest.json`: each asset's id, output filename, the current version (`reference`), target size, kind, and notes. The game meaning of each skill is in its `effect` field.

## What is supplied

- `references/style/`: the **target quality and style** (owner-approved hero art and the loading screen). Match this level of polish, colour richness and line quality.
- `batch1_skill_icons/current/` and `batch2_ui_kit/current/`: the **current assets** to replace, with a `contact_sheet.png` per batch.
- `manifest.json`: the authoritative list. Produce exactly these assets, with exactly these filenames.

## One style guide for every asset

Apply these rules identically across both batches.

- **Look:** high-quality, vibrant cartoon game art in the style of `references/style/`, with glossy cel shading.
- **Outline:** one dark navy outline (`#1d1b33`, `manifest.palette.outline_navy`) of the **same visual weight** everywhere: about 3.5 % of the asset's short side for icons (≈18 px at 512), and 5 px for UI kit pieces at their game size. No black outlines and no outline-free assets.
- **Light:** one light source from the **top-left** for every asset. Shadows fall bottom-right.
- **Shading:** two-tone cel shading (base and shadow) plus **at most two** large highlight shapes. No soft airbrush gradients except one glossy top highlight on UI pieces.
- **Colour:** saturated, friendly colours. Skill icons use their family's accent colour as the dominant colour (`manifest.palette.family_accents`, also in each asset's `family_accent`), so one family reads as one family at a glance.
- **Small-size readability:** skill icons are shown at **48–90 px** on phones. Use a few big, simple shapes. Keep everything readable as a silhouette at 48 px.
- **Never include:** text, letters, numbers, watermarks, backgrounds, frames around icons, ground shadows, pedestals, sparkle dots, specks, glints, hairline detail, or faces on objects. Faces are fine only on creatures that already have them in the current icon.

## Batch 1: skill icons

- **Canvas:** 512 × 512 px. **Subject:** centred, long side **440 px** (`subject_long_side`), so every icon has the same padding and visual weight.
- **No frame or tile:** the game draws the rarity frame behind the icon.
- **One subject per icon,** in the same slight three-quarter view for all icons.
- **Keep each concept.** Redraw what the current icon shows, unified and improved. If a current concept clearly fails to express its `effect`, you may propose a clearer one, but deliver the faithful version as well and say so in the report.
- **Existing characters** (the aliens in Alien-family icons) keep their identity: shape, colours and face.

## Batch 2: UI kit

- **Exact sizes:** deliver each piece at the `size` in the manifest (in px at a 1080 px wide screen). Do not resize to 512 unless the manifest says so (only `kind: "icon"` pieces are 512 × 512).
- **9-slice pieces** (`kind: "frame_9slice"`, `nine_slice_border_px`):
  - All corner curvature, outline and corner detail must fit **inside the border** on every side.
  - Between the borders the piece must be **uniform along the stretch direction**, so it can stretch to any length without visible repetition or distortion. A horizontal top highlight band is fine if it is the same along the whole length.
- **One family of shapes:** the same corner radius family, outline weight, top highlight band and darker bottom lip on every frame, pill, button and tile. Rarity tiles (`tile_common` … `tile_mythic`) differ only in colour.
- **No baked content:** no text, numbers or icons inside frames or buttons, except where `notes` explicitly allow it.
- **Icons in the kit** (`kind: "icon"`, e.g. slot glyphs, power, lock, growth fund, map node): follow the skill-icon rules for consistency. Slot glyphs stay one flat colour, because the game tints them.

## Mobile compatibility

- RGBA PNG, sRGB, straight (non-premultiplied) alpha.
- **Genuine transparency:** no white or coloured halo around edges, a clean anti-aliased edge, and fully transparent pixels outside the asset.
- Keep at least 2 px of empty margin inside the canvas. Nothing may touch or clip at the canvas edge.
- Exact pixel dimensions as specified. Keep the aspect ratio, and never stretch art to fit.

## Generation strategy

- `generation: "individual"`: one image per asset.
- `generation: "sheet"`: generate several assets together on one sheet (for example 3 × 3), so they share exactly the same style. Then extract them individually.
- Ask for a transparent background. If that is not possible, use one flat, pure colour that appears nowhere in the art (for example `#ff00ff`), key it out, and remove any colour fringe.

## Post-processing

- Extract individual assets from the sheets.
- Verify transparency (the corners and background must be fully transparent).
- Normalize every asset to its exact manifest size, with the subject at the specified size and anchor (`center`).
- Use the exact `output` filenames from the manifest.

## Deliverables

Return a single ZIP archive containing:

- All individual PNG assets, in the manifest's folder structure (`batch1_skill_icons/<id>.png`, `batch2_ui_kit/<id>.png`).
- A contact sheet per batch, plus one combined sheet showing old (current) and new side by side.
- A processing report: what was done per asset, and any proposed concept changes.
- A list of missing or failed assets, with the reason.

Do not silently omit assets. Do not claim exact consistency (sizes, outline weight, 9-slice uniformity) where it could not be achieved: say so in the report.
