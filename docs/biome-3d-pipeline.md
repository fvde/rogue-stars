# From art package to a working 3D biome

How a biome of the 3D run (the planet board) is built, the way Lava Fields was (owner 2026-12-03). The first five biomes in
campaign order are the priority: **lava**, **toxic_swamp**, **shipwreck**, **gas_giant** (done, 2026-12-04), **cloud_islands**
(the order of the main levels: `ContentDb.CampaignBiomeIndex`; the first time each biome appears: 1, 2, 3, 4, 10).

## 0. Plan the zones first (owner 2026-12-04)

Before requesting or placing any art, write the biome's **zone plan** — every later step hangs off it:

| Role | How many | What it is | Example (gas giant) |
|---|---|---|---|
| Defining | exactly 1 per level, in the path's **last third**, placed first | the level's identity, looming on the horizon | the great extraction rig on its hill |
| Fluid | ≥ 1; never next to another fluid | the biome's liquid in a basin: bubbles, vapour, arcs, lamps on its shore | storm cloud sea |
| Vegetation | ≥ 1 (a "vegetation-like" dense fill where the world has no plants) | a zone filled with one kind of growth | jelly drift (gas the jellies roam) |
| Clearing | ≥ 1, small | an open spot with a centre piece and a rim | landing pad |
| Features | 3–5 | the biome's other characters | machinery yard, cargo deck, crane yard, vent stacks, cloud shelves |

For each zone write: its ground (relief, lift / basin, terraces, ridge, rough, ash / zone-texture share, tone), the logical
groups that grow in it and their role (Shore, Fill, Crest, Foot, Rim, Centre, Scatter), whether it is lit, its critters.
That table is the art request's shopping list (step 1) and becomes `ZoneType.For(biome)` and the scene set's `Clusters` (step 3b).

## 1. The art package (request)

`tools/art/gpt_packages.py` builds the request for ChatGPT image generation:

```
uv run -q --with pillow python tools/art/gpt_packages.py <out> <biome>_3d_level
```

The biome's content lives in `BIOME_3D[<biome>]` (the lava template, `req_biome_3d`). Each pack asks for 55 assets:

| Kind | Ids | Used by |
|---|---|---|
| 6 ground textures, seamless, from above, opaque | `tex_ground`, `tex_ground2`, `tex_crust`, `tex_liquid`, `tex_path`, `tex_cliff` | the terrain shader (step 4) |
| 3 decals, from above, faded edges | crater-like hole, a pool of the biome's liquid, a long glowing crack | flat scenery pieces |
| props in groups of variants (3/4 view, base at the bottom) | boulders ×6, light sources ×6, vents ×4, flora ×6, shards ×3, columns ×2, trees ×2, one landmark | standing scenery |
| 8 critters, ONE pose each, say the facing | side view facing right, or front | `CritterKind` (step 6) |
| particle sprites (tinted by the game) | smoke, spark, a ROUND soft glow, a drifting flake, a splash, a flame | particles and glows |
| sky (portrait), concept (target look) | `sky_<biome>`, `concept_<biome>_level` | the sky; review only |

**Ask by the zone plan** (step 0): name each zone in the request and what it needs, so nothing arrives without a zone and
no zone stays bare — the defining piece TALL (it must clear the horizon ~130 units out: lava's volcano is 40–48 high, the
gas giant's derrick 12–13 on a 28–32 hill), the fluid's own particles (a bubble, a vapour / mist, plates or arcs where it has
them), a second "zone" ground texture for the feature zones, light sources for the lit zones, critters per zone. A pack may
substitute by role (the gas giant's first pack: pipe assemblies for shards, a derrick and a crane for trees, crates for boulders,
extra machines): map them in the plan, never borrow another biome's art.

Lessons from lava, already in the template: no body-part chains or frame pairs (code animates one pose), no horizon backdrop
(the generated terrain makes the horizon), the glow must be a disc (`fx_glow` came back as a star and drew one on the pools).

The pack comes back as a zip of approved, cut-out PNGs (the art session does QC). Keep the original under
`~/AI/assets-incoming/<biome>_<date>/`.

## 2. Import

Copy the PNGs to `client/RogueStars/Assets/Art/Resources/Art/<Biome>3D/` (lava: `Lava3D/`, swamp: `ToxicSwamp3D/`, shipwreck: `Shipwreck3D/`).
`Editor/ArtImportSettings` sets up every `Art/<Name>3D/` folder by name (no change needed):

- `tex_*`: textures, repeat, mip-mapped, trilinear, aniso 4, ≤ 1024, ASTC 6×6;
- `fx_*`: textures, clamp, ≤ 256;
- `sky_*`: a sprite, no mips;
- everything else: sprites, mip-mapped, ≤ 512, standing ones pivoted on their ground contact (`SpriteContact`), decals centred.

Ground textures often come back not quite seamless: `uv run -q --with pillow --with numpy python -I tools/art/seamless.py <in.png> <out.png>`, once per `tex_*` (from the
unpacked pack into the biome folder), cross-fades it
over its own wrap and writes it at 1024 (check one tiled 3×3 before and after). A pack may miss groups (the swamp had no
shards or columns; the gas giant's first pack no critters): leave the group out of the scene set, never borrow another biome's art.
Check every sprite for stray fragments of its neighbours from the sheet cut (the gas giant had seven): cleaning them changes
approved art, so it needs a before / after and the owner's OK; until then import as delivered. A mislabelled file (the gas
giant's `decal_fuel_pool` was a creature sheet) is left out and reported. A pack may also substitute (the shipwreck's README: an energy orb for the glow
disc, a dish / pylon / crane for columns and trees): map them by role, the glow must still be round.

## 3. The scene set (what goes where)

`Scripts/World/Terrain/PlanetScenery.cs` — a `SceneSet` per biome (`SceneSet.Lava` is the model):

- `Folder`, the texture ids (`Basalt` … `PathTex`), the particle ids, `Sky`, `Dawn` (the colour of the boss's sunrise);
- its colours (defaults are lava's): `LightColor` (the local lamps), `GlowColor` (the terrain's hazard glow), `Bloom`,
  and the particle tints `SmokeTint`, `EmberTint`, `DriftTint` (white when the pack's particle art is already coloured, as
  the swamp's is);
- `Groups`: each prop group's ids, size range (world units; a tile is 1.35), `Flat` for decals, its `Fx`
  (Smoke, Glow, Embers, Splash, Volcano) and a `Weight(distanceToPath, lavaNear, slope)` that decides where it grows
  (light sources near the hazard, columns and shards on slopes, flora on gentle ground near the path, decals on the flat);
- `Critters`: id, size, speeds, gait (Trot, Scuttle, Bursts, Stomp, Darts, Flap, Buzz), step rhythm, bounce, flyers'
  height band, how many, and `View` (Side = the art faces right; Front); `FacesLeft` when a side-view critter came back
  facing left (the swamp's leech).

- `Clusters` (owner 2026-12-04, "less is more"): the biome's **logical groups**, an anchor and its companions in a ring
  (vents with their cracks, crystals at the lava's shore, charred trees with flowers, a pond ringed by reeds), each grown in
  the zone kinds it belongs to where it fits (distance, liquid near, slope); `Edge = true` ones are the gentle low dressing
  right beside the path. `ZoneDensity` says how many grow per zone. Groups have no weights of their own any more.

Add the biome to `PlanetSurfaceSpec.All` with its `SceneSet`, its terrain numbers and its **identities** (step 3b).

## 3b. Identity, zones, landmarks, the view (owner 2026-12-04)

`Scripts/World/Terrain/PlanetZones.cs`, `PlanetLayout.cs`, `PlanetScenery.cs`. In this order:

1. **Identities.** Each map picks one `AreaIdentity` of its biome from its seed (lava: ash hills, jagged peaks, lava lakes;
   swamp: bog lowlands, mossy mounds; shipwreck: crash plain, scrap ridges; gas giant: refinery decks, storm shelves). An
   identity sets the ground's character (`Relief`, `Terraces`, `Ridged`, `Scale`, `Rubble`, `Channels`) and the landmark
   (Volcano; Hill with `LandmarkProp` on its crooked top; Crater with the prop in it), its size and height.
2. **Zone types** (`ZoneType.For(biome)`): the plan's zones with their `ZoneRole`, weight, size range (a clearing ≤ 260 cells,
   a fluid ≥ 120) and `ZoneLook` (relief, lift, rough, dunes, terraces, ash, crust, tone, ridge, special = the zone texture's
   share, liquid).
3. **Zone patches** (`ZonePatches`): organic patches on a 0.5-unit grid over what the camera can ever show (`ViewBounds`); the
   path and 1.75 units round it is its own zone; growth is noise-warped and smoothed, slivers merge. Types: the defining one
   first, in the last third along the path; never fluid next to fluid, never a type next to itself; at least one fluid, one
   vegetation, one clearing. Check with `PlanetZoneMapTool.DrawZoneMaps` (a top-down map of the patches and their types).
4. **Ground per zone**: `ZoneFields` blurs each look across the patch borders (noise-warped, ±0.8 units), the shader paints the
   zone texture by its share, the fluid's basin holds the liquid with a shore rim.
5. **Clusters per zone** (`SceneSet.Clusters`, `C(name, role, spacing, zone, members…)`): Shore along the fluid, Fill through the
   zone's mass, Crest along a ridge, Foot round the landmark, Rim round a clearing, Centre once in its middle, Scatter N per zone;
   `.Lighted()` gives the anchors a lamp. **Less is more**: start sparse (Fill spacing 4–6 for props, 2–3 only for small
   flora) and look; the gas giant's first pipe thicket at 2.6 was a solid carpet.
   **Loose pipes, cables and rails don't work as scattered props** (owner 2026-12-05): they read as attached things, so
   they either run along the ground in long connected lines or stay out. Ask the pack for self-contained pieces instead.
6. **Living spots** (`Spots()`): bubbles and vapour on the fluids, lamps on their shores (`GraphicsQuality.AreaLights` 12 / 6 / 0).
7. **Critters per zone** (`CritterKind.Zones`, `Gathers` for ones that flock to a clearing); a pack without critters has none.

**The view decides placement.** The camera looks along the path from behind and above at 45° through a narrow portrait
wedge: about ±5 units of the path near the worm, ±10 near the horizon, and the small planet sinks anything further. So:

- beside the tiles (< 3.5 units) only low pieces; `PlanetScenery.HeightCap(d)` grows with the distance, free from 9;
- the ground stays under `PlanetSurfaceSpec.Envelope(d)` and above `Floor(d)` (no chasm beside the path);
- the defining landmark sits in the last third, ~130 units from the start camera: it must be tall enough to clear the
  planet's curve (check the `[Landmark] … top (x, y, distance)` log line and the stills: the piece must show on the horizon);
- check with `PlanetBoardShowcaseTests.PlanetIdentities` (`ROGUESTARS_BIOME=<biome>` runs one biome): a still per identity.

## 4. The ground (mesh generation)

`PlanetSurfaceGen` builds the ground per map when the board opens (a worker thread, deterministic from the run; ~0.6 s):

- **Shape**: chunks of 16 units around the actual tiles — the *inner band* (how far the camera may roam, 6 units) plus the
  camera's horizon distance; behind the first tile only what the camera can see from there (`WorldBoard.BackReach`).
  Vertex spacing 0.33 near the path, 1 mid, 3.2 far; skirts hide the steps; merged into ~2 meshes.
- **Landscape** (`Field.Sample`): terraced plateaus with sharp risers, rubble, channels of the hazard liquid (lava rivers),
  craters, volcanoes beside the path. A biome tunes the numbers in its `PlanetSurfaceSpec` (heights, scales, how many
  volcanoes, `VolcanoEvery = 0` for none, as in the swamp); a flatter biome (cloud islands) lowers `PlateauHeight` and the
  volcano height, a watery one (swamp: `ChannelWidth` 2.6, `ChannelScale` 44) widens the channels.
- **The path's bed**: flat under every tile and under the whole footprint of the big platforms (miniboss / boss tiles, a
  loop's boss platform: `WorldBoard.GroundPoints`), rising back into the landscape over `BedRamp`.
- **Baked per vertex**: masks (R hazard liquid, G cliff, B crust), ambient occlusion and the hazard's glow, the bed.
- **Floating mode** (`PlanetSurfaceSpec.Floating`, the gas giant; owner 2026-12-05: "almost everything should float in the
  sea of gas", then "the zones shall not be organic, but square in larger blocks … the zones ARE the island … keep walls
  parallel to sell the idea of an intelligent construction"): no landscape. The zones are axis-aligned rectangles
  (`ZonePatches` blocky: the view split recursively, `BlockAreaMin..Max` square units, sides ≥ `BlockSideMin`). Every zone
  that is not gas (fluid and vegetation-like roles are open gas) is ONE island over its whole rectangle, plated, at the deck's
  height, `IslandGap` of gas on each side to the next; on it 0–2 raised rectangular storeys (side by side or stacked), clear
  of the path, all walls parallel. The landing pad stays flat; the defining zone's landmark is a tall square tower on its
  island. The path runs over islands at their height and crosses the gas zones on its deck (`DeckHalfWidth`, sheer walls).
  The sea is the hazard liquid by height; steep facets paint as cliffs (`_FacetWalls`). Fill clusters stand on island tops.
  Everything is square with the tiles' grid (owner 2026-12-05: "align the axis of the tiles with the generated meshes,
  don't allow organic pathing"): the biome is in `RunTuning.StrictBiomes` (board-game paths only), the rectangles, storeys,
  the rig tower and the deck (`DeckField`, a square distance) live in the grid frame `PlanetSurfaceGen.GridUV` (45° in the
  strip), and the shader samples plating, grating and walls in that frame. Storeys: 1–4 per island, stacked up to three;
  the rig tower has three stepped levels. **Pipes are meshes** (`PlanetPipes`, owner: "actual pipes (meshes)"), always
  attached at both ends: edge bundles diving into the deck, risers up storey walls onto the roof with a vent, wall belts,
  links between storeys, bundles bridging the gas to the neighbouring island, the tower's risers and rings; one extra
  ground chunk, painted by uv4.y (1 steel, 2 flange). Chimney stacks stand up off every top roof, the open decks and the
  tower (owner: "more pipes should stick up into the air"); buildings get 2–3 floors where there is room (`FloorHeight`).
  The ground mesh draws only the gas in this mode (`Field.RenderSample`): islands, the deck (a square per tile), floors and
  the tower are crisp box meshes in the same chunk (the height grid drew 45° walls as a sawtooth); queries still see them The gas zones live: `SpotKind.Plume` columns rising out of the gas
  (their own fx budget), vapour, sparks in the storm; jellies and puffers fly over them.
- **Shader** (`Resources/Planet/PlanetTerrain.shader`): bends the strip onto the planet, paints the 6 textures by the masks
  (cliffs sampled from the side), flowing liquid, real lighting (step 5). Textures come from the `SceneSet` (`PlanetSurfaces`).

## 5. Light

- **The sun** (`WorldBoard.SunState`): rises, arcs to ~58° and sets in 3 minutes, then a minute of moonlight; a run starts at
  noon. Before a boss fight the sun sets in fast forward and a sunrise in the biome's `Dawn` colour follows.
  Shadows: the shadow map (Settings → Graphics: HIGH soft, very high resolution, 4 cascades, 70 units; MEDIUM hard;
  LOW none).
- **Flat art casts real shadows**: each prop's and critter's silhouette on an invisible card (`ShadowCard`) turned to the sun
  (critters: along their heading), the worm a capsule, markers sit on 3D chips.
- **Local lights**: point lights at the hazard's pools, small volcanoes and the terrain volcanoes' craters (`PlanetSceneView.Lamp`),
  flickering, red-orange for lava; pick each biome's colour from its light (`BIOME_3D[...]["light"]`): swamp green, shipwreck
  purple, gas giant amber, cloud isles pale blue. Only near the camera; how many by the graphics setting.
- **Carried lights**: the worm (a warm lantern) and the bosses / minibosses (an aura) carry a light that keeps them bright
  in the dark; the board's own sprites take the scene's light (`BoardSprite`).
- **Ambient**: `_RsNight` dims and cools it at night; the hazard's baked glow shows more then.

## 6. Critters

`Critter` (pure, tested): each lives around a home beside the path, picks spots it can reach in a straight clear line (not on
the path's bed, not in the liquid, not up a cliff, not through a prop or a pool), keeps clear of the others, rests, goes on in
its gait. It stands on the highest ground under its footprint and is drawn a little nearer in depth (it never sinks).

## 7. Check

- `PlanetSurfaceGenTests` (EditMode): flat only under the path, scenery rules, critters roaming 90 s per species.
- `PlanetBoardShowcaseTests` (PlayMode, without -nographics): one line per biome on the shared `BiomeSurface(biome, prefix)`
  (`PlanetLavaSurface`, `PlanetSwampSurface`, `PlanetShipwreckSurface`, `PlanetGasGiantSurface`): stills by day, close, night, side and the boss's dawn — add the new biome's
  line and look at every shot.

## Placeholders waiting for art (2026-12-04)

Requested in the `zone_fluid_3d` package (`tools/art/gpt_packages.py`). Until the owner's art arrives these files are stand-ins
made from each pack's own art (darkened / tinted copies), under their final names — dropping the real files over them is the
whole swap:

- `Lava3D/tex_obsidian.png` (obsidian field ground), `ToxicSwamp3D/tex_wet_mud.png` (reed marsh, bog shore, gas vents);
- `Lava3D/fx_lava_bubble.png`, `fx_crust_plate.png`, `fx_heat.png`; `ToxicSwamp3D/fx_slime_bubble.png`, `fx_mist.png`;
  `Shipwreck3D/fx_plasma_bubble.png`, `fx_arc.png`.
