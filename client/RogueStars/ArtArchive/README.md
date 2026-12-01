# Art archive (not shipped)

High-quality art that the game does not use right now. It lives outside `Assets/`, so Unity never imports it and it never
goes into a build; it stays in version control so it can come back (move it under `Assets/Art/Resources/` at the same path).

Moved here by the package-size audit (2026-12-01; owner: unused assets stay in version control when high quality, are
removed when replaced by a better version, and are never shipped). The audit recorded every sprite the game loads while
the whole EditMode suite and every PlayMode showcase ran (`ROGUESTARS_ART_USAGE`, `ArtUsage`), then checked the rest by
hand against the content and the code paths.

- `Art/Hub/Space`: orbit decorations, portals 01–05 (invasions use 06–10), two capital ships not in the flight lists.
- `Art/Ui/Loading`: the battle key art (landscape / portrait).
- `Art/Ui/Kit`: icons imported for later (check, fight, leave, lock, hangar bolts).
- `Art/Slice/Ground`, `Art/Slice/Scatter`: island chunks and board scatter (clean boards draw neither).
- `Art/Summon/Icons`: crests, saddles, signals (nothing references them).
- `Art/Story/Crash/dizzy_stars`, `Art/Anim/Props/campfire_flame_mask`: unused pieces.

Deleted instead (replaced by higher-quality art): the old per-biome board slabs `Art/Boards/<biome>/tiles/slab`
(the biome tile sets in `Art/Board/Tiles` replace them).
