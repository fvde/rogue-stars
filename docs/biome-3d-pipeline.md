# From art package to a working 3D biome

How a biome of the 3D run (the planet board) is built, the way Lava Fields was (owner 2026-12-03). The first five biomes in
campaign order are the priority: **lava** (done), **toxic_swamp**, **shipwreck**, **gas_giant**, **cloud_islands**
(the order of the main levels: `ContentDb.CampaignBiomeIndex`; the first time each biome appears: 1, 2, 3, 4, 10).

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
shards or columns): leave the group out of the scene set, never borrow another biome's art. A pack may also substitute (the shipwreck's README: an energy orb for the glow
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

`Scripts/World/Terrain/PlanetLayout.cs`. Each map picks one `AreaIdentity` of its biome from its seed (lava: ash hills,
jagged peaks, lava lakes; swamp: bog lowlands, mossy mounds; shipwreck: crash plain, scrap ridges). An identity sets:

- the ground's character: `Relief`, `Terraces` (0 smooth rolling .. 1 sharp risers), `Ridged` (round hills .. jagged
  ridges), `Scale`, `Rubble`, `Channels`;
- the zone mix: `ZoneMap` splits the land into ~18-unit Voronoi zones (Open, Grove, Rocks, Lake, Vents), each shaping its
  ground (rocks rougher, groves gentle, a lake zone holds one wide body of the liquid, never at the path) and growing its own
  clusters;
- its **landmark** (Volcano, Hill with a piece on its crooked top, Crater with a piece in it), every `LandmarkEvery` units.

**The view decides placement.** The camera looks along the path from behind and above at 45° through a narrow portrait
wedge: about ±5 units of the path near the worm, ±10 near the horizon, and the small planet sinks anything further. So:

- beside the tiles (< 3.5 units) only low pieces; `PlanetScenery.HeightCap(d)` grows with the distance, free from 9;
- the ground stays under `PlanetSurfaceSpec.Envelope(d)` (gentle to 4.5 units, then steep: landmarks may climb) and above
  `Floor(d)` (no chasm beside the path: the board would hang over a void); channels are never deeper than half their
  width (a narrow deep rift shows no bottom at 45°);
- a landmark stands 6–10 units beside the path's line, the first ~28 units ahead of the start; where the path fills the
  view (a loop) it goes beyond the path's end and rises behind the boss, past the top of the screen;
- check placement with `PlanetBoardShowcaseTests.PlanetIdentities`: a still per identity plus each landmark's viewport
  position in the log (`[Landmark] … top (x, y)`: x in 0..1 is on screen).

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
  (`PlanetLavaSurface`, `PlanetSwampSurface`, `PlanetShipwreckSurface`): stills by day, close, night, side and the boss's dawn — add the new biome's
  line and look at every shot.

## Placeholders waiting for art (2026-12-04)

Requested in the `zone_fluid_3d` package (`tools/art/gpt_packages.py`). Until the owner's art arrives these files are stand-ins
made from each pack's own art (darkened / tinted copies), under their final names — dropping the real files over them is the
whole swap:

- `Lava3D/tex_obsidian.png` (obsidian field ground), `ToxicSwamp3D/tex_wet_mud.png` (reed marsh, bog shore, gas vents);
- `Lava3D/fx_lava_bubble.png`, `fx_crust_plate.png`, `fx_heat.png`; `ToxicSwamp3D/fx_slime_bubble.png`, `fx_mist.png`;
  `Shipwreck3D/fx_plasma_bubble.png`, `fx_arc.png`.
