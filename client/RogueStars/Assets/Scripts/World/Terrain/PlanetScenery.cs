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
    }

    /// <summary>A biome's scenery: its groups, the critters that roam it, its particles' art and its sky.</summary>
    public sealed class SceneSet
    {
        public string Folder;
        public List<SceneGroup> Groups = new List<SceneGroup>();
        public List<CritterKind> Critters = new List<CritterKind>();
        /// <summary>The biome's logical groups (owner 2026-12-04: "less is more … more deliberate placement in logical groups").</summary>
        public List<SceneCluster> Clusters = new List<SceneCluster>();
        /// <summary>How many clusters grow in one zone of each kind (Open, Grove, Rocks, Lake, Vents).</summary>
        public float[] ZoneDensity = { 1f, 2.5f, 2f, 1.5f, 2f };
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
            set.Groups.Add(new SceneGroup { Name = "debris", Ids = new[] { "prop_boulder_1", "prop_boulder_2", "prop_boulder_3", "prop_boulder_4", "prop_boulder_5", "prop_boulder_6" }, MinSize = 0.9f, MaxSize = 2.0f });
            set.Groups.Add(new SceneGroup { Name = "core", Ids = new[] { "prop_light_1", "prop_light_2", "prop_light_3", "prop_light_4", "prop_light_5", "prop_light_6" }, MinSize = 0.9f, MaxSize = 1.7f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "pipes", Ids = new[] { "prop_vent_1", "prop_vent_2", "prop_vent_3", "prop_vent_4" }, MinSize = 1.2f, MaxSize = 2.1f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "prop_flora_1", "prop_flora_2", "prop_flora_3", "prop_flora_4", "prop_flora_5", "prop_flora_6" }, MinSize = 0.8f, MaxSize = 1.5f });
            set.Groups.Add(new SceneGroup { Name = "plates", Ids = new[] { "prop_shards_1", "prop_shards_2", "prop_shards_3" }, MinSize = 1.0f, MaxSize = 1.9f });
            set.Groups.Add(new SceneGroup { Name = "tower", Ids = new[] { "prop_satellite_dish", "prop_communication_pylon", "prop_salvage_crane" }, MinSize = 2.4f, MaxSize = 3.6f });
            set.Groups.Add(new SceneGroup { Name = "wreck", Ids = new[] { "prop_landmark" }, MinSize = 4.5f, MaxSize = 6f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "oil", Ids = new[] { "decal_oil_spill" }, MinSize = 1.8f, MaxSize = 3.2f, Flat = true });
            set.Groups.Add(new SceneGroup { Name = "scrap", Ids = new[] { "decal_scrap", "decal_impact" }, MinSize = 1.6f, MaxSize = 3.2f, Flat = true, Fx = SceneFx.Embers });

            set.Critters.Add(new CritterKind { Id = "creature_scrap_rat", View = CritterView.Side, Size = 0.85f, Speed = 1.2f, DashSpeed = 4.0f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_lizard", View = CritterView.Side, FacesLeft = true, Size = 0.9f, Speed = 0.6f, DashSpeed = 4.2f, Gait = CritterGait.Darts, StepHz = 14, Bob = 0.02f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_centipede", View = CritterView.Side, Size = 0.9f, Speed = 0.7f, Gait = CritterGait.Scuttle, StepHz = 14, Bob = 0.01f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_snail", View = CritterView.Side, FacesLeft = true, Size = 0.8f, Speed = 0.25f, Gait = CritterGait.Scuttle, StepHz = 2, Bob = 0.01f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.8f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_crab", Size = 0.9f, Speed = 1.2f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_wasp", View = CritterView.Side, Size = 0.8f, Speed = 2.2f, Gait = CritterGait.Buzz, StepHz = 26, Bob = 0.12f, MinAlt = 1.0f, MaxAlt = 2.8f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_bat", Size = 0.9f, Speed = 3.0f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3 });
            // logical groups: debris fields of hull plates, power cores leaking plasma, pipe stacks, an antenna with its scrap,
            // weeds overgrowing the plain, oil slicks
            Func<float, float, float, bool> shore = (d, wet, slope) => wet > 0.12f;
            set.Clusters.Add(SceneCluster.Of("debris field", new[] { ZoneKind.Rocks }, 3, null, ("debris", 2, 3, 1.8f), ("plates", 1, 1, 2.0f), ("scrap", 0, 1, 2.6f)));
            set.Clusters.Add(SceneCluster.Of("power core", new[] { ZoneKind.Vents, ZoneKind.Lake }, 2, null, ("core", 1, 1, 0), ("pipes", 0, 1, 2.0f), ("oil", 0, 1, 2.4f)));
            set.Clusters.Add(SceneCluster.Of("shore cores", new[] { ZoneKind.Lake }, 3, shore, ("core", 1, 2, 1.6f), ("debris", 0, 1, 1.8f)));
            set.Clusters.Add(SceneCluster.Of("pipe stack", new[] { ZoneKind.Vents }, 2, (d, wet, slope) => slope < 0.3f, ("pipes", 1, 2, 1.6f), ("debris", 1, 1, 1.8f)));
            set.Clusters.Add(SceneCluster.Of("antenna", new[] { ZoneKind.Open, ZoneKind.Rocks }, 1, (d, wet, slope) => d > 8 && slope < 0.25f, ("tower", 1, 1, 0), ("debris", 1, 2, 2.4f)));
            set.Clusters.Add(SceneCluster.Of("weeds", new[] { ZoneKind.Grove, ZoneKind.Open }, 3, (d, wet, slope) => slope < 0.3f, ("flora", 2, 4, 1.1f)));
            set.Clusters.Add(SceneCluster.Of("plate slope", new[] { ZoneKind.Rocks }, 1.5f, (d, wet, slope) => slope > 0.12f, ("plates", 1, 2, 1.6f)));
            set.Clusters.Add(SceneCluster.Of("oil slick", new[] { ZoneKind.Open }, 1.5f, (d, wet, slope) => slope < 0.12f && d > 4, ("oil", 1, 1, 0), ("debris", 0, 1, 2.0f)));
            set.Clusters.Add(new SceneCluster { Name = "edge scrap", Edge = true, Weight = 1.5f, Members = { ("scrap", 1, 1, 0) } });
            set.Clusters.Add(new SceneCluster { Name = "edge weeds", Edge = true, Weight = 1.5f, Members = { ("flora", 1, 2, 0.8f) } });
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
            set.Groups.Add(new SceneGroup { Name = "boulder", Ids = new[] { "prop_boulder_1", "prop_boulder_2", "prop_boulder_3", "prop_boulder_4", "prop_boulder_5", "prop_boulder_6" }, MinSize = 0.8f, MaxSize = 1.9f });
            set.Groups.Add(new SceneGroup { Name = "mushroom", Ids = new[] { "prop_light_1", "prop_light_2", "prop_light_3", "prop_light_4", "prop_light_5", "prop_light_6" }, MinSize = 0.9f, MaxSize = 1.8f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "vent", Ids = new[] { "prop_vent_1", "prop_vent_2", "prop_vent_3", "prop_vent_4" }, MinSize = 1.1f, MaxSize = 2.0f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "prop_flora_1", "prop_flora_2", "prop_flora_3", "prop_flora_4", "prop_flora_5", "prop_flora_6" }, MinSize = 0.8f, MaxSize = 1.6f });
            set.Groups.Add(new SceneGroup { Name = "tree", Ids = new[] { "prop_tree_1", "prop_tree_2" }, MinSize = 2.0f, MaxSize = 3.2f });
            set.Groups.Add(new SceneGroup { Name = "hut", Ids = new[] { "prop_landmark" }, MinSize = 3.5f, MaxSize = 4.5f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "pool", Ids = new[] { "decal_slime_pool" }, MinSize = 1.8f, MaxSize = 3.4f, Flat = true, Fx = SceneFx.Splash });
            set.Groups.Add(new SceneGroup { Name = "bog", Ids = new[] { "decal_bog_hole", "decal_toxic_crack" }, MinSize = 1.6f, MaxSize = 3.2f, Flat = true, Fx = SceneFx.Embers });

            set.Critters.Add(new CritterKind { Id = "creature_frog", View = CritterView.Side, Size = 0.95f, Speed = 1.0f, DashSpeed = 3.6f, Gait = CritterGait.Bursts, StepHz = 4, Bob = 0.12f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_slug", View = CritterView.Side, Size = 0.8f, Speed = 0.3f, Gait = CritterGait.Scuttle, StepHz = 2, Bob = 0.01f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_leech", View = CritterView.Side, FacesLeft = true, Size = 0.85f, Speed = 0.5f, DashSpeed = 2.2f, Gait = CritterGait.Darts, StepHz = 5, Bob = 0.02f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_snake", View = CritterView.Side, Size = 0.9f, Speed = 0.8f, DashSpeed = 3.4f, Gait = CritterGait.Darts, StepHz = 8, Bob = 0.015f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.75f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_crab", Size = 0.85f, Speed = 1.2f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_dragonfly", Size = 0.8f, Speed = 2.2f, Gait = CritterGait.Buzz, StepHz = 26, Bob = 0.12f, MinAlt = 1.0f, MaxAlt = 2.8f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "creature_bat", Size = 0.9f, Speed = 3.0f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3 });
            // logical groups: dead trees with reeds in groves, ponds ringed by cattails, glowing mushrooms at the slime's edge,
            // gas vents with their bog holes, mossy rocks
            Func<float, float, float, bool> shore = (d, wet, slope) => wet > 0.12f, dry = (d, wet, slope) => wet < 0.1f && slope < 0.3f;
            set.Clusters.Add(SceneCluster.Of("bog grove", new[] { ZoneKind.Grove }, 3, dry, ("tree", 1, 3, 2.4f), ("flora", 2, 3, 1.5f)));
            set.Clusters.Add(SceneCluster.Of("pond", new[] { ZoneKind.Open, ZoneKind.Grove }, 2, (d, wet, slope) => slope < 0.12f && d > 4, ("pool", 1, 1, 0), ("flora", 2, 3, 1.9f), ("mushroom", 0, 1, 2.0f)));
            set.Clusters.Add(SceneCluster.Of("shore mushrooms", new[] { ZoneKind.Lake, ZoneKind.Grove }, 3, shore, ("mushroom", 2, 3, 1.2f)));
            set.Clusters.Add(SceneCluster.Of("shore reeds", new[] { ZoneKind.Lake }, 3, shore, ("flora", 2, 4, 1.2f)));
            set.Clusters.Add(SceneCluster.Of("dead tree", new[] { ZoneKind.Lake, ZoneKind.Open }, 1.5f, (d, wet, slope) => slope < 0.3f, ("tree", 1, 1, 0), ("mushroom", 0, 1, 1.0f)));
            set.Clusters.Add(SceneCluster.Of("gas vents", new[] { ZoneKind.Vents }, 3, (d, wet, slope) => slope < 0.3f, ("vent", 1, 2, 2.0f), ("bog", 1, 1, 2.6f)));
            set.Clusters.Add(SceneCluster.Of("mossy rocks", new[] { ZoneKind.Rocks, ZoneKind.Open }, 2, null, ("boulder", 1, 3, 1.6f), ("flora", 0, 1, 1.4f)));
            set.Clusters.Add(new SceneCluster { Name = "edge reeds", Edge = true, Weight = 2, Members = { ("flora", 1, 2, 0.8f) } });
            set.Clusters.Add(new SceneCluster { Name = "edge bog", Edge = true, Weight = 1, Members = { ("bog", 1, 1, 0) } });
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
            set.Groups.Add(new SceneGroup { Name = "boulder", Ids = new[] { "prop_boulder_a", "prop_boulder_b", "boulder_03", "boulder_04", "boulder_05", "boulder_06" }, MinSize = 0.8f, MaxSize = 1.9f });
            set.Groups.Add(new SceneGroup { Name = "crystal", Ids = new[] { "prop_fire_crystal", "fire_crystal_1", "fire_crystal_2", "fire_crystal_3", "fire_crystal_4", "fire_crystal_5", "fire_crystal_6" }, MinSize = 1.0f, MaxSize = 2.0f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "vent", Ids = new[] { "prop_steam_vent", "vent_03", "vent_04", "vent_05", "vent_06", "prop_ore_geyser" }, MinSize = 1.2f, MaxSize = 2.2f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "flora_1", "flora_2", "flora_3", "flora_4", "flora_5", "flora_6", "bonus_mushrooms", "bonus_spiky_plant" }, MinSize = 0.8f, MaxSize = 1.5f });
            set.Groups.Add(new SceneGroup { Name = "obsidian", Ids = new[] { "prop_obsidian_shards", "obsidian_02", "obsidian_03", "obsidian_04" }, MinSize = 0.9f, MaxSize = 1.8f });
            set.Groups.Add(new SceneGroup { Name = "columns", Ids = new[] { "prop_basalt_columns", "bonus_porous_rocks" }, MinSize = 1.8f, MaxSize = 3.4f });
            set.Groups.Add(new SceneGroup { Name = "tree", Ids = new[] { "prop_charred_tree" }, MinSize = 1.8f, MaxSize = 2.8f });
            set.Groups.Add(new SceneGroup { Name = "pool", Ids = new[] { "decal_lava_pool", "bonus_pool_large", "bonus_pool_small" }, MinSize = 1.8f, MaxSize = 3.6f, Flat = true, Fx = SceneFx.Splash });
            set.Groups.Add(new SceneGroup { Name = "crack", Ids = new[] { "decal_crater", "decal_fissure", "bonus_crater" }, MinSize = 1.6f, MaxSize = 3.4f, Flat = true, Fx = SceneFx.Embers });
            set.Groups.Add(new SceneGroup { Name = "volcano", Ids = new[] { "prop_volcano_small" }, MinSize = 3.5f, MaxSize = 5.5f, Fx = SceneFx.Volcano });

            set.Critters.Add(new CritterKind { Id = "creature_boar", View = CritterView.Side, Size = 1.4f, Speed = 1.5f, DashSpeed = 4.5f, Gait = CritterGait.Trot, StepHz = 5.5f, Bob = 0.07f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.9f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "crab_step_a", Size = 0.85f, Speed = 1.3f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_crab_alt", Size = 1.0f, Speed = 1.1f, Gait = CritterGait.Bursts, StepHz = 8, Bob = 0.04f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_golem", Size = 2.1f, Speed = 0.45f, Gait = CritterGait.Stomp, StepHz = 1.6f, Bob = 0.12f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_salamander", View = CritterView.Side, Size = 0.75f, Speed = 0.6f, DashSpeed = 4.2f, Gait = CritterGait.Darts, StepHz = 14, Bob = 0.02f, Count = 4 });
            set.Critters.Add(new CritterKind { Id = "bat_wings_up", Size = 0.9f, Speed = 3.2f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3 });
            set.Critters.Add(new CritterKind { Id = "creature_bat_alt", Size = 1.1f, Speed = 2.8f, Gait = CritterGait.Flap, StepHz = 6, Bob = 0.3f, MinAlt = 3f, MaxAlt = 6.5f, Count = 2 });
            set.Critters.Add(new CritterKind { Id = "creature_flying_insect", Size = 0.7f, Speed = 1.6f, Gait = CritterGait.Buzz, StepHz = 24, Bob = 0.15f, MinAlt = 1.0f, MaxAlt = 2.6f, Count = 4 });
            // logical groups: vents with their cracks, a small smoking cone ringed by boulders, crystals at the lava's shore,
            // basalt columns on the slopes, charred trees in groves, flowers in patches
            Func<float, float, float, bool> shore = (d, wet, slope) => wet > 0.12f, dry = (d, wet, slope) => wet < 0.1f && slope < 0.3f, steep = (d, wet, slope) => slope > 0.12f;
            set.Clusters.Add(SceneCluster.Of("vent field", new[] { ZoneKind.Vents }, 3, (d, wet, slope) => slope < 0.35f, ("vent", 1, 2, 2.2f), ("crack", 1, 2, 2.6f), ("boulder", 0, 2, 1.8f)));
            set.Clusters.Add(SceneCluster.Of("smoking cone", new[] { ZoneKind.Vents, ZoneKind.Rocks }, 1, (d, wet, slope) => d > 12 && slope < 0.3f, ("volcano", 1, 1, 0), ("boulder", 1, 3, 2.8f)));
            set.Clusters.Add(SceneCluster.Of("shore crystals", new[] { ZoneKind.Lake, ZoneKind.Vents }, 3, shore, ("crystal", 2, 3, 1.4f), ("boulder", 0, 1, 1.6f)));
            set.Clusters.Add(SceneCluster.Of("crystal outcrop", new[] { ZoneKind.Rocks }, 1.5f, null, ("boulder", 1, 1, 0), ("crystal", 1, 2, 1.3f), ("obsidian", 0, 1, 1.5f)));
            set.Clusters.Add(SceneCluster.Of("column ridge", new[] { ZoneKind.Rocks }, 2.5f, steep, ("columns", 1, 2, 1.8f), ("obsidian", 1, 2, 1.6f)));
            set.Clusters.Add(SceneCluster.Of("charred grove", new[] { ZoneKind.Grove }, 3, dry, ("tree", 2, 3, 2.2f), ("flora", 2, 3, 1.6f)));
            set.Clusters.Add(SceneCluster.Of("ember flowers", new[] { ZoneKind.Grove, ZoneKind.Open }, 2, dry, ("flora", 3, 4, 1.0f)));
            set.Clusters.Add(SceneCluster.Of("lone boulder", new[] { ZoneKind.Open, ZoneKind.Rocks }, 1.5f, null, ("boulder", 1, 1, 0), ("flora", 0, 1, 1.0f)));
            set.Clusters.Add(SceneCluster.Of("lava pool", new[] { ZoneKind.Open, ZoneKind.Vents }, 1, (d, wet, slope) => slope < 0.12f && d > 4, ("pool", 1, 1, 0), ("crystal", 0, 1, 2.2f)));
            set.Clusters.Add(new SceneCluster { Name = "edge flowers", Edge = true, Weight = 2, Members = { ("flora", 1, 2, 0.8f) } });
            set.Clusters.Add(new SceneCluster { Name = "edge crack", Edge = true, Weight = 1, Members = { ("crack", 1, 1, 0) } });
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
    /// Places a map's scenery (pure, deterministic from the map's seed; runs on the ground's worker thread), owner 2026-12-04, "less
    /// is more": the landmarks' pieces first, then in each zone a few of its biome's logical groups (an anchor and its companions in
    /// a ring), then a gentle dressing right beside the path. Nothing on the path's bed or in the liquid, nothing overlapping, and
    /// nothing taller than the view allows at its distance from the path (<see cref="HeightCap"/>): low near and between the
    /// tiles, tall only well beyond them.
    /// </summary>
    public static class PlanetScenery
    {
        /// <summary>Nothing stands closer to a tile centre than this (the bed and its rubble rim).</summary>
        public const float PathClearance = 2.1f;

        /// <summary>
        /// The tallest a standing piece may be at a distance from the nearest tile (owner 2026-12-04, "zones where assets may not
        /// obstruct view"): knee-high beside the tiles, growing with the distance, free beyond the camera's band.
        /// </summary>
        public static float HeightCap(float d) => d < 3.5f ? 0.9f : d > 9 ? 99 : 0.9f + (d - 3.5f) * 0.35f;

        public static List<ScenePiece> Place(SceneSet set, PlanetSurfaceGen.Result r, int seed, float outer)
        {
            var list = new List<ScenePiece>();
            var rng = new System.Random(seed ^ 0x5CE7E);
            var taken = new Dictionary<(int, int), List<int>>();
            var index = new Dictionary<string, int>();
            for (int g = 0; g < set.Groups.Count; g++) index[set.Groups[g].Name] = g;
            float Rnd() => (float)rng.NextDouble();
            float Wet(float s, float t) => Mathf.Max(r.LavaAt(s + 2.5f, t), Mathf.Max(r.LavaAt(s - 2.5f, t), Mathf.Max(r.LavaAt(s, t + 2.5f), r.LavaAt(s, t - 2.5f))));

            bool Put(string group, float s, float t, float size, bool capped)
            {
                if (!index.TryGetValue(group, out int gi)) return false;
                var grp = set.Groups[gi];
                float d = r.PathDistance(s, t);
                if (d > outer || r.LavaAt(s, t) > 0.1f) return false;
                if (!grp.Flat && capped)
                {
                    float cap = HeightCap(d);
                    if (size > cap) { if (cap < grp.MinSize * 0.6f) return false; size = cap; }
                }
                float radius = size * (grp.Flat ? 0.5f : 0.4f);
                if (d < PathClearance || d - radius < PathClearance - 0.4f) return false;
                if (Overlaps(list, taken, s, t, radius)) return false;
                double pick = rng.NextDouble(), flip = rng.NextDouble();
                Take(taken, list.Count, s, t);
                list.Add(new ScenePiece
                {
                    Group = gi, Id = grp.Ids[Mathf.Min(grp.Ids.Length - 1, (int)(pick * grp.Ids.Length))], S = s, T = t,
                    H = r.GroundAt(s, t), Size = size, Flip = flip < 0.5, Turn = (float)(flip * 360),
                });
                return true;
            }

            void Grow(SceneCluster c, float s, float t)
            {
                bool anchored = false;
                foreach (var m in c.Members)
                {
                    if (!index.TryGetValue(m.Group, out int gi)) continue;
                    var grp = set.Groups[gi];
                    int n = m.Min + rng.Next(m.Max - m.Min + 1);
                    for (int i = 0; i < n; i++)
                    {
                        float size = Mathf.Lerp(grp.MinSize, grp.MaxSize, Rnd());
                        if (!anchored) { anchored = Put(m.Group, s, t, size, true); if (anchored) continue; }
                        for (int tries = 0; tries < 4; tries++)
                        {
                            float a = Rnd() * Mathf.PI * 2, rad = Mathf.Max(0.6f, m.Ring) * Mathf.Lerp(0.7f, 1.25f, Rnd());
                            if (Put(m.Group, s + Mathf.Cos(a) * rad, t + Mathf.Sin(a) * rad, size, true)) break;
                        }
                    }
                }
            }

            SceneCluster Choose(List<SceneCluster> from, float d, float wet, float slope)
            {
                float total = 0;
                foreach (var c in from) if (c.Fits(d, wet, slope)) total += c.Weight;
                if (total <= 0) return null;
                float x = Rnd() * total;
                foreach (var c in from)
                {
                    if (!c.Fits(d, wet, slope)) continue;
                    if (x <= c.Weight) return c;
                    x -= c.Weight;
                }
                return null;
            }

            // 1. the landmarks' pieces: the witch hut on its crooked hill, the wreck in its crater
            if (r.Identity != null && r.Identity.LandmarkProp != null)
                foreach (var l in r.Landmarks)
                {
                    var top = l.Kind == LandmarkKind.Hill ? l.Top : new Vector2(l.S, l.T);
                    Put(r.Identity.LandmarkProp, top.x, top.y, r.Identity.LandmarkPropSize, false);
                }

            // 2. the zones' logical groups
            if (r.Zones != null)
                foreach (var cell in r.Zones.CellsIn(new Rect(r.Area.xMin - r.Zones.Size, r.Area.yMin - r.Zones.Size, r.Area.width + 2 * r.Zones.Size, r.Area.height + 2 * r.Zones.Size)))
                {
                    var fits = set.Clusters.FindAll(c => !c.Edge && Array.IndexOf(c.Zones, cell.Kind) >= 0);
                    if (fits.Count == 0) continue;
                    int k = (int)cell.Kind;
                    float density = k < set.ZoneDensity.Length ? set.ZoneDensity[k] : 1;
                    // the camera looks along the path: far to the side only a turned camera sees, so it gets a third as much
                    float cd = r.PathDistance(cell.Centre.x, cell.Centre.y);
                    if (cd > 20) density *= 0.35f; else if (cd < 12) density *= 1.5f;
                    int count = Mathf.RoundToInt(density * Mathf.Lerp(0.75f, 1.25f, Rnd()));
                    for (int i = 0; i < count; i++)
                        for (int tries = 0; tries < 10; tries++)
                        {
                            float a = Rnd() * Mathf.PI * 2, rad = Mathf.Sqrt(Rnd()) * r.Zones.Size * 0.6f;
                            float s = cell.Centre.x + Mathf.Cos(a) * rad, t = cell.Centre.y + Mathf.Sin(a) * rad;
                            if (!r.Area.Contains(new Vector2(s, t))) continue;
                            var at = r.Zones.Nearest(s, t, out float inside);
                            if (at.X != cell.X || at.Y != cell.Y || inside < 1.5f) continue;
                            float d = r.PathDistance(s, t);
                            if (d < 3.5f || d > outer || r.LavaAt(s, t) > 0.1f) continue;
                            var c = Choose(fits, d, Wet(s, t), r.SlopeAt(s, t));
                            if (c == null) continue;
                            int before = list.Count;
                            Grow(c, s, t);
                            if (list.Count > before) break;
                        }
                }

            // 3. the gentle dressing beside the path: now and then a few low flowers or a crack, never between the camera and the tiles' view
            var edge = set.Clusters.FindAll(c => c.Edge);
            if (edge.Count > 0)
                for (float t = r.Area.yMin; t < r.Area.yMax; t += 4.5f)
                    for (float s = r.Area.xMin; s < r.Area.xMax; s += 4.5f)
                    {
                        float ps = s + Rnd() * 4.5f, pt = t + Rnd() * 4.5f, roll = Rnd();
                        float d = r.PathDistance(ps, pt);
                        if (d < 2.4f || d > 4.5f || roll > 0.3f) continue;
                        var c = Choose(edge, d, Wet(ps, pt), r.SlopeAt(ps, pt));
                        if (c != null) Grow(c, ps, pt);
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
