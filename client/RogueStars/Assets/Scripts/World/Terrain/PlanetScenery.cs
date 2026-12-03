using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>What a scenery piece does besides standing there (particles and light, PlanetSceneView).</summary>
    public enum SceneFx { None, Smoke, Glow, Embers, Splash, Volcano }

    /// <summary>A group of interchangeable scenery sprites (Resources "Art/Lava3D/&lt;id&gt;") and how big they stand.</summary>
    public sealed class SceneGroup
    {
        public string Name;
        public string[] Ids;
        /// <summary>World height of the art's visible part (a decal: its width), min .. max.</summary>
        public float MinSize, MaxSize;
        /// <summary>Lies flat on the ground (decals, pools) instead of standing.</summary>
        public bool Flat;
        public SceneFx Fx;
        /// <summary>The group's weight at a spot: (distance to the path, molten lava near, steepness) → weight.</summary>
        public Func<float, float, float, float> Weight;
    }

    /// <summary>A biome's scenery: its groups, the critters that roam it, its particles' art and its sky.</summary>
    public sealed class SceneSet
    {
        public string Folder;
        public List<SceneGroup> Groups = new List<SceneGroup>();
        public List<CritterKind> Critters = new List<CritterKind>();
        public string Sky, Smoke, Ember, Glow, Splash, Ash, Flame;
        /// <summary>The boss's dramatic sunrise (WorldBoard.StartBossIntro): blood red on lava.</summary>
        public Color Dawn = new Color(1f, 0.2f, 0.08f);
        /// <summary>
        /// The biome's own light (point lights at its pools, vents, volcanoes), the hazard liquid's baked glow, the bloom round a
        /// light, and the particle tints (smoke, sparks, the drift in the air). Lava's by default; a pack whose particle art is
        /// already coloured tints them white.
        /// </summary>
        public Color LightColor = new Color(1f, 0.3f, 0.08f), GlowColor = new Color(1.0f, 0.42f, 0.10f, 1), Bloom = new Color(1, 0.36f, 0.12f, 1),
            SmokeTint = new Color(0.62f, 0.55f, 0.62f, 1), EmberTint = new Color(1f, 0.75f, 0.35f, 1), DriftTint = new Color(0.75f, 0.68f, 0.72f, 1);
        /// <summary>The ground textures (terrain shader): basalt, ash, cliff, crust, lava, path.</summary>
        public string Basalt, AshTex, Cliff, Crust, LavaTex, PathTex;

        /// <summary>The lava world (owner's approved pack, 2026-12-03).</summary>
        public static readonly SceneSet Lava = BuildLava();
        /// <summary>The toxic swamp (owner's approved pack, 2026-12-03).</summary>
        public static readonly SceneSet ToxicSwamp = BuildToxicSwamp();
        public static readonly SceneSet Shipwreck = BuildShipwreck();

        /// <summary>
        /// The shipwreck (owner's approved pack, 2026-12-03): rust-orange scrap ground, steel plating, purple plasma in the channels.
        /// The pack's substitutes (README): the round energy orb is the glow disc, oil / scrap / impact decals, dish, pylon and crane
        /// as the tall pieces, dust as the drifting particle; its particle art comes coloured (tints white).
        /// </summary>
        private static SceneSet BuildShipwreck()
        {
            var plasma = new Color(0.78f, 0.35f, 1f);
            var set = new SceneSet
            {
                Folder = "Art/Shipwreck3D/", Sky = "sky_shipwreck", Smoke = "fx_smoke", Ember = "fx_spark", Glow = "fx_energy_orb", Splash = "fx_metal_chip", Ash = "fx_dust", Flame = "fx_lightning",
                Basalt = "tex_ground", AshTex = "tex_ground2", Cliff = "tex_cliff", Crust = "tex_crust", LavaTex = "tex_liquid", PathTex = "tex_path",
                Dawn = new Color(1f, 0.55f, 0.2f), LightColor = plasma, GlowColor = new Color(0.72f, 0.3f, 1f, 1), Bloom = new Color(0.75f, 0.35f, 1f, 1),
                SmokeTint = Color.white, EmberTint = Color.white, DriftTint = Color.white,
            };
            // weights: (d = distance to the path, wet = plasma near, slope = steepness)
            set.Groups.Add(new SceneGroup { Name = "debris", Ids = new[] { "prop_boulder_1", "prop_boulder_2", "prop_boulder_3", "prop_boulder_4", "prop_boulder_5", "prop_boulder_6" }, MinSize = 0.9f, MaxSize = 2.0f, Weight = (d, wet, slope) => slope > 0.15f ? 3.5f : 2.2f });
            set.Groups.Add(new SceneGroup { Name = "core", Ids = new[] { "prop_light_1", "prop_light_2", "prop_light_3", "prop_light_4", "prop_light_5", "prop_light_6" }, MinSize = 0.9f, MaxSize = 1.7f, Fx = SceneFx.Glow, Weight = (d, wet, slope) => wet > 0.15f ? 2.6f : 0.7f });
            set.Groups.Add(new SceneGroup { Name = "pipes", Ids = new[] { "prop_vent_1", "prop_vent_2", "prop_vent_3", "prop_vent_4" }, MinSize = 1.2f, MaxSize = 2.1f, Fx = SceneFx.Smoke, Weight = (d, wet, slope) => slope < 0.3f ? 1.3f : 0.2f });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "prop_flora_1", "prop_flora_2", "prop_flora_3", "prop_flora_4", "prop_flora_5", "prop_flora_6" }, MinSize = 0.8f, MaxSize = 1.5f, Weight = (d, wet, slope) => slope < 0.3f ? (d < 14 ? 3.5f : 2.2f) : 0.3f });
            set.Groups.Add(new SceneGroup { Name = "plates", Ids = new[] { "prop_shards_1", "prop_shards_2", "prop_shards_3" }, MinSize = 1.0f, MaxSize = 1.9f, Weight = (d, wet, slope) => slope > 0.2f ? 2.4f : 0.8f });
            set.Groups.Add(new SceneGroup { Name = "tower", Ids = new[] { "prop_satellite_dish", "prop_communication_pylon", "prop_salvage_crane" }, MinSize = 2.4f, MaxSize = 3.6f, Weight = (d, wet, slope) => slope < 0.25f && d > 5 ? 0.7f : 0 });
            set.Groups.Add(new SceneGroup { Name = "wreck", Ids = new[] { "prop_landmark" }, MinSize = 4.5f, MaxSize = 6f, Fx = SceneFx.Smoke, Weight = (d, wet, slope) => d > 12 && d < 45 && slope < 0.2f ? 0.12f : 0 });
            set.Groups.Add(new SceneGroup { Name = "oil", Ids = new[] { "decal_oil_spill" }, MinSize = 1.8f, MaxSize = 3.2f, Flat = true, Weight = (d, wet, slope) => slope < 0.12f && d > 3.5f ? 0.9f : 0 });
            set.Groups.Add(new SceneGroup { Name = "scrap", Ids = new[] { "decal_scrap", "decal_impact" }, MinSize = 1.6f, MaxSize = 3.2f, Flat = true, Fx = SceneFx.Embers, Weight = (d, wet, slope) => slope < 0.15f && d > 3 ? 1.2f : 0 });

            set.Critters.Add(new CritterKind { Id = "creature_scrap_rat", View = CritterView.Side, Size = 0.85f, Speed = 1.2f, DashSpeed = 4.0f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_lizard", View = CritterView.Side, FacesLeft = true, Size = 0.9f, Speed = 0.6f, DashSpeed = 4.2f, Gait = CritterGait.Darts, StepHz = 14, Bob = 0.02f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_centipede", View = CritterView.Side, Size = 0.9f, Speed = 0.7f, Gait = CritterGait.Scuttle, StepHz = 14, Bob = 0.01f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_snail", View = CritterView.Side, FacesLeft = true, Size = 0.8f, Speed = 0.25f, Gait = CritterGait.Scuttle, StepHz = 2, Bob = 0.01f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.8f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_crab", Size = 0.9f, Speed = 1.2f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_wasp", View = CritterView.Side, Size = 0.8f, Speed = 2.2f, Gait = CritterGait.Buzz, StepHz = 26, Bob = 0.12f, MinAlt = 1.0f, MaxAlt = 2.8f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_bat", Size = 0.9f, Speed = 3.0f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3 });
            return set;
        }

        /// <summary>
        /// The swamp: bog mud, mossy peat and slime channels; glowing mushrooms light the slime's edges, gas vents bubble,
        /// cattails and pitcher plants grow on the flat, mossy rocks and dead trees stand further out, the witch hut far away.
        /// Its light is a sickly green; the pack's particle art comes coloured (green smoke, purple spores, seeds), so the tints
        /// are white. No shards or columns came with the pack (skipped by the art session).
        /// </summary>
        private static SceneSet BuildToxicSwamp()
        {
            var green = new Color(0.55f, 1f, 0.22f);
            var set = new SceneSet
            {
                Folder = "Art/ToxicSwamp3D/", Sky = "sky_toxic_swamp", Smoke = "fx_smoke", Ember = "fx_spark", Glow = "fx_glow", Splash = "fx_splash", Ash = "fx_drift", Flame = "fx_flame",
                Basalt = "tex_ground", AshTex = "tex_ground2", Cliff = "tex_cliff", Crust = "tex_crust", LavaTex = "tex_liquid", PathTex = "tex_path",
                Dawn = new Color(0.55f, 1f, 0.2f), LightColor = green, GlowColor = new Color(0.45f, 1f, 0.2f, 1), Bloom = new Color(0.5f, 1f, 0.3f, 1),
                SmokeTint = Color.white, EmberTint = Color.white, DriftTint = Color.white,
            };
            // weights: (d = distance to the path, wet = slime near, slope = steepness)
            set.Groups.Add(new SceneGroup { Name = "boulder", Ids = new[] { "prop_boulder_1", "prop_boulder_2", "prop_boulder_3", "prop_boulder_4", "prop_boulder_5", "prop_boulder_6" }, MinSize = 0.8f, MaxSize = 1.9f, Weight = (d, wet, slope) => slope > 0.15f ? 3.5f : 2 });
            set.Groups.Add(new SceneGroup { Name = "mushroom", Ids = new[] { "prop_light_1", "prop_light_2", "prop_light_3", "prop_light_4", "prop_light_5", "prop_light_6" }, MinSize = 0.9f, MaxSize = 1.8f, Fx = SceneFx.Glow, Weight = (d, wet, slope) => wet > 0.15f ? 3f : 0.6f });
            set.Groups.Add(new SceneGroup { Name = "vent", Ids = new[] { "prop_vent_1", "prop_vent_2", "prop_vent_3", "prop_vent_4" }, MinSize = 1.1f, MaxSize = 2.0f, Fx = SceneFx.Smoke, Weight = (d, wet, slope) => slope < 0.3f ? (wet > 0.1f ? 1.6f : 0.7f) : 0 });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "prop_flora_1", "prop_flora_2", "prop_flora_3", "prop_flora_4", "prop_flora_5", "prop_flora_6" }, MinSize = 0.8f, MaxSize = 1.6f, Weight = (d, wet, slope) => slope < 0.3f ? (d < 14 ? 5f : 3f) : 0.4f });
            set.Groups.Add(new SceneGroup { Name = "tree", Ids = new[] { "prop_tree_1", "prop_tree_2" }, MinSize = 2.0f, MaxSize = 3.2f, Weight = (d, wet, slope) => slope < 0.3f && d > 4 ? 1.1f : 0 });
            set.Groups.Add(new SceneGroup { Name = "hut", Ids = new[] { "prop_landmark" }, MinSize = 3.5f, MaxSize = 4.5f, Fx = SceneFx.Glow, Weight = (d, wet, slope) => d > 12 && d < 45 && slope < 0.2f ? 0.12f : 0 });
            set.Groups.Add(new SceneGroup { Name = "pool", Ids = new[] { "decal_slime_pool" }, MinSize = 1.8f, MaxSize = 3.4f, Flat = true, Fx = SceneFx.Splash, Weight = (d, wet, slope) => slope < 0.12f && d > 3.5f ? 1.0f : 0 });
            set.Groups.Add(new SceneGroup { Name = "bog", Ids = new[] { "decal_bog_hole", "decal_toxic_crack" }, MinSize = 1.6f, MaxSize = 3.2f, Flat = true, Fx = SceneFx.Embers, Weight = (d, wet, slope) => slope < 0.15f && d > 3 ? 1.2f : 0 });

            set.Critters.Add(new CritterKind { Id = "creature_frog", View = CritterView.Side, Size = 0.95f, Speed = 1.0f, DashSpeed = 3.6f, Gait = CritterGait.Bursts, StepHz = 4, Bob = 0.12f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_slug", View = CritterView.Side, Size = 0.8f, Speed = 0.3f, Gait = CritterGait.Scuttle, StepHz = 2, Bob = 0.01f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_leech", View = CritterView.Side, FacesLeft = true, Size = 0.85f, Speed = 0.5f, DashSpeed = 2.2f, Gait = CritterGait.Darts, StepHz = 5, Bob = 0.02f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_snake", View = CritterView.Side, Size = 0.9f, Speed = 0.8f, DashSpeed = 3.4f, Gait = CritterGait.Darts, StepHz = 8, Bob = 0.015f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.75f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_crab", Size = 0.85f, Speed = 1.2f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_dragonfly", Size = 0.8f, Speed = 2.2f, Gait = CritterGait.Buzz, StepHz = 26, Bob = 0.12f, MinAlt = 1.0f, MaxAlt = 2.8f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_bat", Size = 0.9f, Speed = 3.0f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3 });
            return set;
        }

        private static SceneSet BuildLava()
        {
            var set = new SceneSet
            {
                Folder = "Art/Lava3D/", Sky = "sky_lava", Smoke = "fx_smoke", Ember = "fx_ember", Glow = "fx_glow", Splash = "fx_lava_splash", Ash = "fx_ash", Flame = "fx_flame",
                Basalt = "tex_basalt", AshTex = "tex_ash", Cliff = "tex_cliff", Crust = "tex_crust", LavaTex = "tex_lava", PathTex = "tex_path",
            };
            // weights: (d = distance to the path, lava = molten lava near, slope = steepness)
            set.Groups.Add(new SceneGroup { Name = "boulder", Ids = new[] { "prop_boulder_a", "prop_boulder_b", "boulder_03", "boulder_04", "boulder_05", "boulder_06" }, MinSize = 0.8f, MaxSize = 1.9f, Weight = (d, lava, slope) => 3 });
            set.Groups.Add(new SceneGroup { Name = "crystal", Ids = new[] { "prop_fire_crystal", "fire_crystal_1", "fire_crystal_2", "fire_crystal_3", "fire_crystal_4", "fire_crystal_5", "fire_crystal_6" }, MinSize = 1.0f, MaxSize = 2.0f, Fx = SceneFx.Glow, Weight = (d, lava, slope) => lava > 0.15f ? 3f : 0.5f });
            set.Groups.Add(new SceneGroup { Name = "vent", Ids = new[] { "prop_steam_vent", "vent_03", "vent_04", "vent_05", "vent_06", "prop_ore_geyser" }, MinSize = 1.2f, MaxSize = 2.2f, Fx = SceneFx.Smoke, Weight = (d, lava, slope) => slope < 0.35f ? (lava > 0.1f ? 1.6f : 0.8f) : 0 });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "flora_1", "flora_2", "flora_3", "flora_4", "flora_5", "flora_6", "bonus_mushrooms", "bonus_spiky_plant" }, MinSize = 0.8f, MaxSize = 1.5f, Weight = (d, lava, slope) => slope < 0.3f && lava < 0.3f ? (d < 14 ? 4f : 2.5f) : 0.3f });
            set.Groups.Add(new SceneGroup { Name = "obsidian", Ids = new[] { "prop_obsidian_shards", "obsidian_02", "obsidian_03", "obsidian_04" }, MinSize = 0.9f, MaxSize = 1.8f, Weight = (d, lava, slope) => slope > 0.2f ? 2.5f : 0.6f });
            set.Groups.Add(new SceneGroup { Name = "columns", Ids = new[] { "prop_basalt_columns", "bonus_porous_rocks" }, MinSize = 1.8f, MaxSize = 3.4f, Weight = (d, lava, slope) => slope > 0.25f ? 2f : 0.3f });
            set.Groups.Add(new SceneGroup { Name = "tree", Ids = new[] { "prop_charred_tree" }, MinSize = 1.8f, MaxSize = 2.8f, Weight = (d, lava, slope) => slope < 0.3f ? 0.7f : 0 });
            set.Groups.Add(new SceneGroup { Name = "pool", Ids = new[] { "decal_lava_pool", "bonus_pool_large", "bonus_pool_small" }, MinSize = 1.8f, MaxSize = 3.6f, Flat = true, Fx = SceneFx.Splash, Weight = (d, lava, slope) => slope < 0.12f && d > 3.5f ? 0.9f : 0 });
            set.Groups.Add(new SceneGroup { Name = "crack", Ids = new[] { "decal_crater", "decal_fissure", "bonus_crater" }, MinSize = 1.6f, MaxSize = 3.4f, Flat = true, Fx = SceneFx.Embers, Weight = (d, lava, slope) => slope < 0.15f && d > 3 ? 1.2f : 0 });
            set.Groups.Add(new SceneGroup { Name = "volcano", Ids = new[] { "prop_volcano_small" }, MinSize = 3.5f, MaxSize = 5.5f, Fx = SceneFx.Volcano, Weight = (d, lava, slope) => d > 9 && d < 45 && slope < 0.3f ? 0.25f : 0 });

            set.Critters.Add(new CritterKind { Id = "creature_boar", View = CritterView.Side, Size = 1.4f, Speed = 1.5f, DashSpeed = 4.5f, Gait = CritterGait.Trot, StepHz = 5.5f, Bob = 0.07f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.9f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "crab_step_a", Size = 0.85f, Speed = 1.3f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_crab_alt", Size = 1.0f, Speed = 1.1f, Gait = CritterGait.Bursts, StepHz = 8, Bob = 0.04f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_golem", Size = 2.1f, Speed = 0.45f, Gait = CritterGait.Stomp, StepHz = 1.6f, Bob = 0.12f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_salamander", View = CritterView.Side, Size = 0.75f, Speed = 0.6f, DashSpeed = 4.2f, Gait = CritterGait.Darts, StepHz = 14, Bob = 0.02f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "bat_wings_up", Size = 0.9f, Speed = 3.2f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_bat_alt", Size = 1.1f, Speed = 2.8f, Gait = CritterGait.Flap, StepHz = 6, Bob = 0.3f, MinAlt = 3f, MaxAlt = 6.5f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_flying_insect", Size = 0.7f, Speed = 1.6f, Gait = CritterGait.Buzz, StepHz = 24, Bob = 0.15f, MinAlt = 1.0f, MaxAlt = 2.6f, Count = 4 });
            return set;
        }
    }

    /// <summary>One placed piece of scenery: its group, art, place (strip coordinates and ground height), size and mirroring.</summary>
    public struct ScenePiece
    {
        public int Group;
        public string Id;
        public float S, T, H, Size;
        public bool Flip;
        /// <summary>A flat piece's turn on the ground (degrees).</summary>
        public float Turn;
    }

    /// <summary>
    /// Places a map's scenery (pure, deterministic from the map's seed; runs on the ground's worker thread): a jittered grid over
    /// the ground, finer near the path, each spot weighing the groups by what is there (lava near, steepness, distance to the
    /// path), never on the path's bed or in lava, never overlapping another piece.
    /// </summary>
    public static class PlanetScenery
    {
        /// <summary>Spots (one grid cell each, world units) near the path (within 14), further out (45) and beyond; chance a spot gets a piece.</summary>
        public const float NearCell = 2.6f, MidCell = 5f, FarCell = 11f;
        /// <summary>Nothing stands closer to a tile centre than this (the bed and its rubble rim).</summary>
        public const float PathClearance = 2.1f;

        public static List<ScenePiece> Place(SceneSet set, PlanetSurfaceGen.Result r, int seed, float outer)
        {
            var list = new List<ScenePiece>();
            var rng = new System.Random(seed ^ 0x5CE7E);
            var taken = new Dictionary<(int, int), List<int>>();
            var a = r.Area;
            foreach (var band in new[] { (cell: NearCell, lo: 0f, hi: 14f, p: 0.6f), (cell: MidCell, lo: 14f, hi: 45f, p: 0.55f), (cell: FarCell, lo: 45f, hi: outer, p: 0.45f) })
            {
                for (float t = a.yMin; t < a.yMax; t += band.cell)
                    for (float s = a.xMin; s < a.xMax; s += band.cell)
                    {
                        double roll = rng.NextDouble(), jx = rng.NextDouble(), jy = rng.NextDouble(), pick = rng.NextDouble(), pick2 = rng.NextDouble(), size = rng.NextDouble(), flip = rng.NextDouble();
                        float ps = s + (float)jx * band.cell, pt = t + (float)jy * band.cell;
                        float d = r.PathDistance(ps, pt);
                        if (d < band.lo || d >= band.hi || d < PathClearance || roll > band.p) continue;
                        float lava = Mathf.Max(r.LavaAt(ps, pt), Mathf.Max(r.LavaAt(ps + 2.5f, pt), Mathf.Max(r.LavaAt(ps - 2.5f, pt), Mathf.Max(r.LavaAt(ps, pt + 2.5f), r.LavaAt(ps, pt - 2.5f)))));
                        if (r.LavaAt(ps, pt) > 0.1f) continue; // never in the lava itself
                        float slope = r.SlopeAt(ps, pt);
                        float total = 0;
                        var w = new float[set.Groups.Count];
                        for (int g = 0; g < w.Length; g++) { w[g] = Mathf.Max(0, set.Groups[g].Weight(d, lava, slope)); total += w[g]; }
                        if (total <= 0) continue;
                        float x = (float)pick * total; int gi = 0;
                        while (gi < w.Length - 1 && x > w[gi]) { x -= w[gi]; gi++; }
                        var grp = set.Groups[gi];
                        float sz = Mathf.Lerp(grp.MinSize, grp.MaxSize, (float)size);
                        // the piece's footprint must be clear of the path and of other pieces
                        float radius = sz * (grp.Flat ? 0.5f : 0.4f);
                        if (d - radius < PathClearance - 0.4f) continue;
                        if (Overlaps(list, taken, ps, pt, radius)) continue;
                        var piece = new ScenePiece
                        {
                            Group = gi, Id = grp.Ids[Mathf.Min(grp.Ids.Length - 1, (int)(pick2 * grp.Ids.Length))], S = ps, T = pt,
                            H = r.GroundAt(ps, pt), Size = sz, Flip = flip < 0.5, Turn = (float)(flip * 360),
                        };
                        Take(taken, list.Count, ps, pt);
                        list.Add(piece);
                    }
            }
            return list;
        }

        private static (int, int) Cell(float s, float t) => (Mathf.FloorToInt(s / 4), Mathf.FloorToInt(t / 4));

        private static void Take(Dictionary<(int, int), List<int>> taken, int index, float s, float t)
        {
            var c = Cell(s, t);
            if (!taken.TryGetValue(c, out var l)) taken[c] = l = new List<int>();
            l.Add(index);
        }

        private static bool Overlaps(List<ScenePiece> list, Dictionary<(int, int), List<int>> taken, float s, float t, float radius)
        {
            var c = Cell(s, t);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (taken.TryGetValue((c.Item1 + dx, c.Item2 + dy), out var l))
                        foreach (int i in l)
                        {
                            var o = list[i];
                            float min = radius + o.Size * 0.4f;
                            if ((o.S - s) * (o.S - s) + (o.T - t) * (o.T - t) < min * min) return true;
                        }
            return false;
        }
    }
}
