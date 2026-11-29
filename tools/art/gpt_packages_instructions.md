# Rogue Stars: {TITLE}

## Objective

Produce the complete, production-ready set of **{TITLE}** for the mobile game **Rogue Stars**:

1. **Rework the {N_SAMPLES} approved samples** in `samples/` into the target quality shown in `references/style/`. Keep each sample's identity: its shape, colours, character and personality. Raise the polish to the reference level.
2. **Extrapolate to all {N_REQUESTED} requested assets** in `manifest.json` (`requested`). Use the reworked samples as the style anchor, so the whole set looks like one artist made it in one sitting.

`manifest.json` is authoritative. It lists every asset with its id, name, what it is or does in the game, visual notes and the output file. Produce every listed asset, with exactly the listed filenames.

## About this category

{CATEGORY_NOTES}

Every asset must express its **game meaning** (the `ability`, `role`, `used_for` or `effect` fields), not just its name. Where a `visual` note exists, follow it. Where it is empty, design from the name, the game meaning and the biome context (`biome_fantasy`, `biome_palette`).

## Art direction (same for every asset)

- High-quality, vibrant cartoon game art, matching `references/style/`.
- Glossy cel shading: two tones plus at most two large highlight shapes.
- Bold, clean outline in dark navy (`#1d1b33`), the same weight on every asset.
- One light source from the **top-left** for every asset.
- Readable silhouettes. Few big shapes rather than many small details, because assets are often shown small on phones.
- Within one biome, every asset shares that biome's palette and fantasy, so a biome reads as one world.
- Keep the identity of existing characters (names, signature traits, colours).

## Technical requirements

- Canvas: **{CANVAS}** px, RGBA PNG, sRGB, straight alpha.
- Genuine transparency: no background, no halo or fringe around edges. Full-screen backgrounds are the exception and are fully opaque.
- Anchor: **{ANCHOR}**. Keep the same scale and position logic across the set, as in the samples.
- No text, labels, numbers or watermarks. No ground shadows, pedestals or ground patches under characters and icons, unless the samples have them as part of the design (for example building plates).
- Nothing clipped at the canvas edge. Keep at least 2 px of empty margin.
- No extra limbs, weapons or held objects unless the description asks for them.

## Generation strategy

- Characters, bosses, buildings and backgrounds: **one image per asset**.
- Small icons and markers: generate in **sheets** (for example 3 × 3) so siblings share exactly the same style, then extract them.
- Ask for a transparent background. If that is not possible, use one flat colour that appears nowhere in the art (for example `#ff00ff`), key it out, and remove any colour fringe.

## Post-processing

- Extract individual assets from the sheets.
- Verify transparency (corners fully transparent, no fringe).
- Normalize to the canvas size, preserve the aspect ratio, and align to the anchor.
- Use the exact `output` filenames from the manifest (`{CAT}/<id>.png`).

## Deliverables

Return a single ZIP archive containing:

- All PNG assets, at their manifest `output` paths: the reworked samples and all requested assets.
- A contact sheet (all assets on one page), plus one with each sample shown before and after.
- A processing report: per asset, what was done, and any design decisions taken where the description was thin.
- A list of missing or failed assets, with the reason.

Do not silently omit assets. Do not claim consistency (scale, palette, outline, anchor) where it could not be achieved: say so in the report.
