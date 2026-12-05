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
        public string Sky, Smoke, Ember, Glow, Splash, Ash, Flame;
        /// <summary>The biome's weather (PlanetWeather; owner 2026-12-05); null: the plain ash drift.</summary>
        public WeatherPreset Weather;
        /// <summary>The boss's dramatic sunrise (WorldBoard.StartBossIntro): blood red on lava.</summary>
        public Color Dawn = new Color(1f, 0.2f, 0.08f);
        /// <summary>
        /// The biome's own light (point lights at its pools, vents, volcanoes), the hazard liquid's baked glow, the bloom round a
        /// light, and the particle tints (smoke, sparks, the drift in the air). Lava's by default; a pack whose particle art is
        /// already coloured tints them white.
        /// </summary>
        public Color LightColor = new Color(1f, 0.3f, 0.08f), GlowColor = new Color(1.0f, 0.42f, 0.10f, 1), Bloom = new Color(1, 0.36f, 0.12f, 1),
            SmokeTint = new Color(0.62f, 0.55f, 0.62f, 1), EmberTint = new Color(1f, 0.75f, 0.35f, 1), DriftTint = new Color(0.75f, 0.68f, 0.72f, 1);
        /// <summary>The ground textures (terrain shader): basalt, ash, cliff, crust, lava, path; the zone texture (obsidian, wet mud: some zones' own ground).</summary>
        public string Basalt, AshTex, Cliff, Crust, LavaTex, PathTex, ZoneTex;
        /// <summary>The fluids' particles (owner 2026-12-04): bubbles popping, vapour over it (steam, mist, haze), floating crust plates, arcs (null: none).</summary>
        public string Bubble, Vapour, Plate, Arc;

        private static SceneCluster C(string name, ClusterRole role, float spacing, string zone, params (string, int, int, float)[] members)
            => SceneCluster.Of(name, role, spacing, new[] { zone }, 1, null, members);

        /// <summary>The lava world (owner's approved pack, 2026-12-03).</summary>
        public static readonly SceneSet Lava = BuildLava();
        /// <summary>The toxic swamp (owner's approved pack, 2026-12-03).</summary>
        public static readonly SceneSet ToxicSwamp = BuildToxicSwamp();
        public static readonly SceneSet Shipwreck = BuildShipwreck();
        /// <summary>The gas giant (owner's approved pack, 2026-12-04).</summary>
        public static readonly SceneSet GasGiant = BuildGasGiant();

        /// <summary>
        /// The gas giant (owner's approved pack, 2026-12-04): metal refinery decks on orange cloud tops over a storm sea. The pack's
        /// substitutes (processing report): pipe assemblies for shards, a filtration tower for the columns, an extraction derrick and a
        /// crane for the trees, crates and barrels for the boulders; extra machinery (compressor, pump, turbine, tank, valve, control
        /// cabin) by role. Its particle art comes coloured (tints white); the drift is an orange gas wisp, the spark a lightning bolt.
        /// No critters came with the pack: none roam here. decal_fuel_pool came back as a creature sheet and is not used.
        /// </summary>
        private static SceneSet BuildGasGiant()
        {
            var amber = new Color(1f, 0.68f, 0.25f);
            var set = new SceneSet
            {
                Folder = "Art/GasGiant3D/", Weather = WeatherPreset.For("gas_giant"), Sky = "sky_gas_giant", Smoke = "fx_smoke", Ember = "fx_spark", Splash = "fx_drift", Ash = "fx_drift", Flame = "fx_spark",
                Basalt = "tex_ground", AshTex = "tex_ground2", Cliff = "tex_cliff", Crust = "tex_crust", LavaTex = "tex_liquid", PathTex = "tex_path", ZoneTex = "tex_crust",
                Vapour = "fx_drift", Arc = "fx_spark",
                Dawn = new Color(1f, 0.45f, 0.15f), LightColor = amber, GlowColor = new Color(1f, 0.5f, 0.15f, 1), Bloom = new Color(1f, 0.6f, 0.2f, 1),
                SmokeTint = Color.white, EmberTint = Color.white, DriftTint = Color.white,
            };
            set.Groups.Add(new SceneGroup { Name = "cargo", Ids = new[] { "prop_boulder_1", "prop_boulder_2", "prop_boulder_3", "prop_boulder_4", "prop_boulder_5", "prop_boulder_6" }, MinSize = 0.9f, MaxSize = 1.8f });
            set.Groups.Add(new SceneGroup { Name = "lamp", Ids = new[] { "prop_light_1", "prop_light_2", "prop_light_3", "prop_light_4", "prop_light_5", "prop_light_6" }, MinSize = 0.9f, MaxSize = 1.7f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "machine", Ids = new[] { "extra_compressor", "extra_pressure_pump", "extra_turbine", "extra_pressure_tank", "extra_valve" }, MinSize = 1.4f, MaxSize = 2.3f });
            set.Groups.Add(new SceneGroup { Name = "tower", Ids = new[] { "prop_columns_1", "prop_vent_2" }, MinSize = 2.4f, MaxSize = 3.4f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "crane", Ids = new[] { "prop_tree_2" }, MinSize = 2.6f, MaxSize = 3.6f });
            set.Groups.Add(new SceneGroup { Name = "cabin", Ids = new[] { "extra_control_cabin" }, MinSize = 2.0f, MaxSize = 2.8f });
            set.Groups.Add(new SceneGroup { Name = "rig", Ids = new[] { "prop_tree_1" }, MinSize = 5f, MaxSize = 7f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "fuel", Ids = new[] { "decal_fuel_pool" }, MinSize = 1.6f, MaxSize = 2.6f, Flat = true });
            set.Groups.Add(new SceneGroup { Name = "scar", Ids = new[] { "decal_lightning_scar" }, MinSize = 1.8f, MaxSize = 3.2f, Flat = true, Fx = SceneFx.Embers });
            // owner 2026-12-05: loose pipe pieces do not work as random scenery (pipes are expected to be attached): none are placed.
            // Critters (the correction pack): jellies and puffers drift over the gas, the beetle buzzes round the buildings, the slug
            // crawls on the decks.
            set.Critters.Add(new CritterKind { Id = "creature_jelly", Size = 1.0f, Speed = 0.5f, Gait = CritterGait.Flap, StepHz = 1.5f, Bob = 0.3f, MinAlt = 0.8f, MaxAlt = 2.4f, Count = 10, Zones = new[] { "jelly_drift", "storm" } });
            set.Critters.Add(new CritterKind { Id = "creature_puffer", View = CritterView.Side, Size = 1.0f, Speed = 0.6f, Gait = CritterGait.Flap, StepHz = 1.2f, Bob = 0.25f, MinAlt = 1.2f, MaxAlt = 3.2f, Count = 7, Zones = new[] { "storm", "jelly_drift" } });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", View = CritterView.Side, Size = 0.8f, Speed = 2.0f, Gait = CritterGait.Buzz, StepHz = 24, Bob = 0.12f, MinAlt = 1.0f, MaxAlt = 2.6f, Count = 5, Zones = new[] { "crane_yard", "landing_pad", "vent_stacks", "cloud_shelves" } });
            set.Critters.Add(new CritterKind { Id = "creature_electric_slug", View = CritterView.Side, Size = 0.85f, Speed = 0.3f, Gait = CritterGait.Scuttle, StepHz = 2, Bob = 0.01f, Count = 5, Zones = new[] { "machine_yard", "cargo_deck", "landing_pad" } });
            // logical groups per zone type, spread over the zone's island (the gas zones take nothing); spaced wide, the islands are big
            // owner 2026-12-05: "other platforms seemed mostly empty": groups close together, each with more pieces
            set.Clusters.Add(C("landing beacon", ClusterRole.Fill, 3.2f, "landing_pad", ("lamp", 1, 1, 0), ("cargo", 1, 2, 1.5f), ("machine", 0, 1, 1.8f)).Lighted());
            set.Clusters.Add(C("machinery", ClusterRole.Fill, 3f, "machine_yard", ("machine", 1, 2, 1.6f), ("fuel", 0, 1, 1.5f), ("cargo", 1, 2, 1.3f), ("lamp", 0, 1, 1.8f)).Lighted());
            set.Clusters.Add(C("cargo stacks", ClusterRole.Fill, 2.8f, "cargo_deck", ("cargo", 2, 3, 1.0f), ("fuel", 0, 1, 1.4f), ("machine", 0, 1, 1.7f)));
            set.Clusters.Add(C("crane", ClusterRole.Fill, 4.2f, "crane_yard", ("crane", 1, 1, 0), ("cabin", 0, 1, 2.2f), ("cargo", 1, 2, 1.5f), ("lamp", 0, 1, 2f)).Lighted());
            set.Clusters.Add(C("vent stacks", ClusterRole.Fill, 3.2f, "vent_stacks", ("tower", 1, 1, 0), ("machine", 0, 1, 1.7f), ("lamp", 0, 1, 1.6f)));
            set.Clusters.Add(C("storm scars", ClusterRole.Fill, 3.4f, "cloud_shelves", ("scar", 1, 1, 0), ("cargo", 0, 2, 1.4f), ("lamp", 0, 1, 1.6f)).Lighted());
            set.Clusters.Add(C("rig foot", ClusterRole.Foot, 4, "rig", ("machine", 1, 1, 0), ("cargo", 1, 2, 1.5f)));
            return set;
        }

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
                Folder = "Art/Shipwreck3D/", Weather = WeatherPreset.For("shipwreck"), Sky = "sky_shipwreck", Smoke = "fx_smoke", Ember = "fx_spark", Glow = "fx_energy_orb", Splash = "fx_metal_chip", Ash = "fx_dust", Flame = "fx_lightning",
                Basalt = "tex_ground", AshTex = "tex_ground2", Cliff = "tex_cliff", Crust = "tex_crust", LavaTex = "tex_liquid", PathTex = "tex_path", ZoneTex = "tex_crust",
                Bubble = "fx_plasma_bubble", Vapour = "fx_smoke", Arc = "fx_arc",
                Dawn = new Color(1f, 0.55f, 0.2f), LightColor = plasma, GlowColor = new Color(0.72f, 0.3f, 1f, 1), Bloom = new Color(0.75f, 0.35f, 1f, 1),
                SmokeTint = Color.white, EmberTint = Color.white, DriftTint = Color.white,
            };
            set.Groups.Add(new SceneGroup { Name = "debris", Ids = new[] { "prop_boulder_1", "prop_boulder_2", "prop_boulder_3", "prop_boulder_4", "prop_boulder_5", "prop_boulder_6" }, MinSize = 0.9f, MaxSize = 2.0f });
            set.Groups.Add(new SceneGroup { Name = "core", Ids = new[] { "prop_light_1", "prop_light_2", "prop_light_3", "prop_light_4", "prop_light_5", "prop_light_6" }, MinSize = 0.9f, MaxSize = 1.7f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "pipes", Ids = new[] { "prop_vent_1", "prop_vent_2", "prop_vent_3", "prop_vent_4" }, MinSize = 1.2f, MaxSize = 2.1f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "prop_flora_1", "prop_flora_2", "prop_flora_3", "prop_flora_4", "prop_flora_5", "prop_flora_6" }, MinSize = 0.8f, MaxSize = 1.5f });
            set.Groups.Add(new SceneGroup { Name = "plates", Ids = new[] { "prop_shards_1", "prop_shards_2", "prop_shards_3" }, MinSize = 1.0f, MaxSize = 1.9f });
            set.Groups.Add(new SceneGroup { Name = "tower", Ids = new[] { "prop_satellite_dish", "prop_communication_pylon", "prop_salvage_crane" }, MinSize = 2.4f, MaxSize = 3.6f });
            set.Groups.Add(new SceneGroup { Name = "wreck", Ids = new[] { "prop_landmark" }, MinSize = 4.5f, MaxSize = 6f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "oil", Ids = new[] { "decal_oil_spill" }, MinSize = 1.8f, MaxSize = 3.2f, Flat = true });
            set.Groups.Add(new SceneGroup { Name = "scrap", Ids = new[] { "decal_scrap", "decal_impact" }, MinSize = 1.6f, MaxSize = 3.2f, Flat = true, Fx = SceneFx.Embers });

            set.Critters.Add(new CritterKind { Id = "creature_scrap_rat", View = CritterView.Side, Size = 0.85f, Speed = 1.2f, DashSpeed = 4.0f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 4, Zones = new[] { "hull", "camp" }, Gathers = true });
            set.Critters.Add(new CritterKind { Id = "creature_lizard", View = CritterView.Side, FacesLeft = true, Size = 0.9f, Speed = 0.6f, DashSpeed = 4.2f, Gait = CritterGait.Darts, StepHz = 14, Bob = 0.02f, Count = 3, Zones = new[] { "plasma", "plates" } });
            set.Critters.Add(new CritterKind { Id = "creature_centipede", View = CritterView.Side, Size = 0.9f, Speed = 0.7f, Gait = CritterGait.Scuttle, StepHz = 14, Bob = 0.01f, Count = 2, Zones = new[] { "weeds" } });
            set.Critters.Add(new CritterKind { Id = "creature_snail", View = CritterView.Side, FacesLeft = true, Size = 0.8f, Speed = 0.25f, Gait = CritterGait.Scuttle, StepHz = 2, Bob = 0.01f, Count = 3, Zones = new[] { "weeds" } });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.8f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 3, Zones = new[] { "debris" } });
            set.Critters.Add(new CritterKind { Id = "creature_crab", Size = 0.9f, Speed = 1.2f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3, Zones = new[] { "debris" } });
            set.Critters.Add(new CritterKind { Id = "creature_wasp", View = CritterView.Side, Size = 0.8f, Speed = 2.2f, Gait = CritterGait.Buzz, StepHz = 26, Bob = 0.12f, MinAlt = 1.0f, MaxAlt = 2.8f, Count = 3, Zones = new[] { "cores" } });
            set.Critters.Add(new CritterKind { Id = "creature_bat", Size = 0.9f, Speed = 3.0f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3, Zones = new[] { "antennas" } });
            // logical groups per zone type (owner 2026-12-04)
            set.Clusters.Add(C("plasma shore", ClusterRole.Shore, 7, "plasma", ("core", 1, 1, 0), ("debris", 0, 1, 1.6f)));
            set.Clusters.Add(C("weeds", ClusterRole.Fill, 2.8f, "weeds", ("flora", 2, 3, 1.0f), ("debris", 0, 1, 1.5f)));
            set.Clusters.Add(C("camp fire", ClusterRole.Centre, 1, "camp", ("core", 1, 1, 0), ("debris", 2, 3, 2.2f)).Lighted());
            set.Clusters.Add(C("camp ring", ClusterRole.Rim, 6, "camp", ("pipes", 1, 1, 0), ("scrap", 0, 1, 1.4f)));
            set.Clusters.Add(C("debris", ClusterRole.Fill, 5, "debris", ("debris", 1, 2, 1.4f), ("scrap", 0, 1, 1.8f)));
            set.Clusters.Add(C("hull plates", ClusterRole.Crest, 4.5f, "plates", ("plates", 1, 2, 1.2f)));
            set.Clusters.Add(C("power cores", ClusterRole.Fill, 6, "cores", ("core", 1, 1, 0), ("oil", 0, 1, 1.8f), ("pipes", 0, 1, 1.8f)).Lighted());
            set.Clusters.Add(C("antennas", ClusterRole.Fill, 9, "antennas", ("tower", 1, 1, 0), ("debris", 1, 2, 2.0f)).Lighted());
            set.Clusters.Add(C("wreckage", ClusterRole.Foot, 6, "hull", ("debris", 1, 2, 1.4f), ("plates", 0, 1, 1.6f)));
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
                Folder = "Art/ToxicSwamp3D/", Weather = WeatherPreset.For("toxic_swamp"), Sky = "sky_toxic_swamp", Smoke = "fx_smoke", Ember = "fx_spark", Glow = "fx_glow", Splash = "fx_splash", Ash = "fx_drift", Flame = "fx_flame",
                Basalt = "tex_ground", AshTex = "tex_ground2", Cliff = "tex_cliff", Crust = "tex_crust", LavaTex = "tex_liquid", PathTex = "tex_path", ZoneTex = "tex_wet_mud",
                Bubble = "fx_slime_bubble", Vapour = "fx_mist",
                Dawn = new Color(0.55f, 1f, 0.2f), LightColor = green, GlowColor = new Color(0.45f, 1f, 0.2f, 1), Bloom = new Color(0.5f, 1f, 0.3f, 1),
                SmokeTint = Color.white, EmberTint = Color.white, DriftTint = Color.white,
            };
            set.Groups.Add(new SceneGroup { Name = "boulder", Ids = new[] { "prop_boulder_1", "prop_boulder_2", "prop_boulder_3", "prop_boulder_4", "prop_boulder_5", "prop_boulder_6" }, MinSize = 0.8f, MaxSize = 1.9f });
            set.Groups.Add(new SceneGroup { Name = "mushroom", Ids = new[] { "prop_light_1", "prop_light_2", "prop_light_3", "prop_light_4", "prop_light_5", "prop_light_6" }, MinSize = 0.9f, MaxSize = 1.8f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "vent", Ids = new[] { "prop_vent_1", "prop_vent_2", "prop_vent_3", "prop_vent_4" }, MinSize = 1.1f, MaxSize = 2.0f, Fx = SceneFx.Smoke });
            set.Groups.Add(new SceneGroup { Name = "flora", Ids = new[] { "prop_flora_1", "prop_flora_2", "prop_flora_3", "prop_flora_4", "prop_flora_5", "prop_flora_6" }, MinSize = 0.8f, MaxSize = 1.6f });
            set.Groups.Add(new SceneGroup { Name = "tree", Ids = new[] { "prop_tree_1", "prop_tree_2" }, MinSize = 2.0f, MaxSize = 3.2f });
            set.Groups.Add(new SceneGroup { Name = "hut", Ids = new[] { "prop_landmark" }, MinSize = 3.5f, MaxSize = 4.5f, Fx = SceneFx.Glow });
            set.Groups.Add(new SceneGroup { Name = "pool", Ids = new[] { "decal_slime_pool" }, MinSize = 1.8f, MaxSize = 3.4f, Flat = true, Fx = SceneFx.Splash });
            set.Groups.Add(new SceneGroup { Name = "bog", Ids = new[] { "decal_bog_hole", "decal_toxic_crack" }, MinSize = 1.6f, MaxSize = 3.2f, Flat = true, Fx = SceneFx.Embers });

            set.Critters.Add(new CritterKind { Id = "creature_frog", View = CritterView.Side, Size = 0.95f, Speed = 1.0f, DashSpeed = 3.6f, Gait = CritterGait.Bursts, StepHz = 4, Bob = 0.12f, Count = 4, Zones = new[] { "bog", "reeds", "frog_pond" }, Gathers = true });
            set.Critters.Add(new CritterKind { Id = "creature_slug", View = CritterView.Side, Size = 0.8f, Speed = 0.3f, Gait = CritterGait.Scuttle, StepHz = 2, Bob = 0.01f, Count = 3, Zones = new[] { "mushrooms", "mossy_rocks" } });
            set.Critters.Add(new CritterKind { Id = "creature_leech", View = CritterView.Side, FacesLeft = true, Size = 0.85f, Speed = 0.5f, DashSpeed = 2.2f, Gait = CritterGait.Darts, StepHz = 5, Bob = 0.02f, Count = 2, Zones = new[] { "bog" } });
            set.Critters.Add(new CritterKind { Id = "creature_snake", View = CritterView.Side, Size = 0.9f, Speed = 0.8f, DashSpeed = 3.4f, Gait = CritterGait.Darts, StepHz = 8, Bob = 0.015f, Count = 2, Zones = new[] { "dead_grove", "witch_hill" } });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.75f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 4, Zones = new[] { "dead_grove", "mossy_rocks" } });
            set.Critters.Add(new CritterKind { Id = "creature_crab", Size = 0.85f, Speed = 1.2f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3, Zones = new[] { "gas_vents" } });
            set.Critters.Add(new CritterKind { Id = "creature_dragonfly", Size = 0.8f, Speed = 2.2f, Gait = CritterGait.Buzz, StepHz = 26, Bob = 0.12f, MinAlt = 1.0f, MaxAlt = 2.8f, Count = 4, Zones = new[] { "reeds" } });
            set.Critters.Add(new CritterKind { Id = "creature_bat", Size = 0.9f, Speed = 3.0f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3, Zones = new[] { "witch_hill" } });
            // logical groups per zone type (owner 2026-12-04)
            set.Clusters.Add(C("bog reeds", ClusterRole.Shore, 4, "bog", ("flora", 2, 3, 1.0f)));
            set.Clusters.Add(C("bog mushrooms", ClusterRole.Shore, 8, "bog", ("mushroom", 1, 2, 1.0f)).Lighted());
            set.Clusters.Add(C("dead trees", ClusterRole.Fill, 2.8f, "dead_grove", ("tree", 1, 2, 1.6f), ("flora", 0, 2, 1.2f), ("mushroom", 0, 1, 1.3f)));
            set.Clusters.Add(C("reeds", ClusterRole.Fill, 2.6f, "reeds", ("flora", 2, 4, 0.9f), ("bog", 0, 1, 1.6f)));
            set.Clusters.Add(C("frog pond", ClusterRole.Centre, 1, "frog_pond", ("pool", 1, 1, 0), ("flora", 2, 3, 1.9f)));
            set.Clusters.Add(C("pond edge", ClusterRole.Rim, 6, "frog_pond", ("flora", 1, 2, 0.8f)));
            set.Clusters.Add(C("mushrooms", ClusterRole.Fill, 3.2f, "mushrooms", ("mushroom", 2, 3, 1.0f), ("flora", 0, 1, 1.2f)).Lighted());
            set.Clusters.Add(C("gas vents", ClusterRole.Fill, 6, "gas_vents", ("vent", 1, 1, 0), ("bog", 1, 1, 2.0f)).Lighted());
            set.Clusters.Add(C("mossy rocks", ClusterRole.Fill, 5, "mossy_rocks", ("boulder", 1, 3, 1.4f)));
            set.Clusters.Add(C("hill trees", ClusterRole.Foot, 7, "witch_hill", ("tree", 1, 1, 0), ("mushroom", 0, 1, 1.2f)));
            set.Clusters.Add(new SceneCluster { Name = "edge reeds", Edge = true, Weight = 2, Members = { ("flora", 1, 2, 0.8f) } });
            set.Clusters.Add(new SceneCluster { Name = "edge bog", Edge = true, Weight = 1, Members = { ("bog", 1, 1, 0) } });
            return set;
        }

        private static SceneSet BuildLava()
        {
            var set = new SceneSet
            {
                Folder = "Art/Lava3D/", Weather = WeatherPreset.For("lava"), Sky = "sky_lava", Smoke = "fx_smoke", Ember = "fx_ember", Glow = "fx_glow", Splash = "fx_lava_splash", Ash = "fx_ash", Flame = "fx_flame",
                Basalt = "tex_basalt", AshTex = "tex_ash", Cliff = "tex_cliff", Crust = "tex_crust", LavaTex = "tex_lava", PathTex = "tex_path", ZoneTex = "tex_obsidian",
                Bubble = "fx_lava_bubble", Vapour = "fx_heat", Plate = "fx_crust_plate",
            };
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

            set.Critters.Add(new CritterKind { Id = "creature_boar", View = CritterView.Side, Size = 1.4f, Speed = 1.5f, DashSpeed = 4.5f, Gait = CritterGait.Trot, StepHz = 5.5f, Bob = 0.07f, Count = 3, Zones = new[] { "charred_forest", "ash_clearing" }, Gathers = true });
            set.Critters.Add(new CritterKind { Id = "creature_beetle", Size = 0.9f, Speed = 0.9f, Gait = CritterGait.Scuttle, StepHz = 11, Bob = 0.025f, Count = 4, Zones = new[] { "charred_forest", "obsidian" } });
            set.Critters.Add(new CritterKind { Id = "crab_step_a", Size = 0.85f, Speed = 1.3f, Gait = CritterGait.Bursts, StepHz = 9, Bob = 0.04f, Count = 3, Zones = new[] { "vent_field" } });
            set.Critters.Add(new CritterKind { Id = "creature_crab_alt", Size = 1.0f, Speed = 1.1f, Gait = CritterGait.Bursts, StepHz = 8, Bob = 0.04f, Count = 2, Zones = new[] { "vent_field" } });
            set.Critters.Add(new CritterKind { Id = "creature_golem", Size = 2.1f, Speed = 0.45f, Gait = CritterGait.Stomp, StepHz = 1.6f, Bob = 0.12f, Count = 2, Zones = new[] { "volcano" } });
            set.Critters.Add(new CritterKind { Id = "creature_salamander", View = CritterView.Side, Size = 0.75f, Speed = 0.6f, DashSpeed = 4.2f, Gait = CritterGait.Darts, StepHz = 14, Bob = 0.02f, Count = 4, Zones = new[] { "lava_lake" } });
            set.Critters.Add(new CritterKind { Id = "bat_wings_up", Size = 0.9f, Speed = 3.2f, Gait = CritterGait.Flap, StepHz = 7, Bob = 0.25f, MinAlt = 2.5f, MaxAlt = 5.5f, Count = 3, Zones = new[] { "basalt_ridge" } });
            set.Critters.Add(new CritterKind { Id = "creature_bat_alt", Size = 1.1f, Speed = 2.8f, Gait = CritterGait.Flap, StepHz = 6, Bob = 0.3f, MinAlt = 3f, MaxAlt = 6.5f, Count = 2, Zones = new[] { "basalt_ridge" } });
            set.Critters.Add(new CritterKind { Id = "creature_flying_insect", Size = 0.7f, Speed = 1.6f, Gait = CritterGait.Buzz, StepHz = 24, Bob = 0.15f, MinAlt = 1.0f, MaxAlt = 2.6f, Count = 4, Zones = new[] { "ember_meadow" } });
            // logical groups per zone type (owner 2026-12-04)
            set.Clusters.Add(C("shore crystals", ClusterRole.Shore, 7, "lava_lake", ("crystal", 1, 2, 1.2f), ("boulder", 0, 1, 1.5f)));
            set.Clusters.Add(C("charred trees", ClusterRole.Fill, 2.6f, "charred_forest", ("tree", 1, 2, 1.4f), ("flora", 0, 2, 1.3f), ("boulder", 0, 1, 1.6f)));
            set.Clusters.Add(C("undergrowth", ClusterRole.Scatter, 6, "charred_forest", ("flora", 2, 3, 1.0f)));
            set.Clusters.Add(C("ember flowers", ClusterRole.Fill, 3f, "ember_meadow", ("flora", 2, 4, 0.9f), ("crystal", 0, 1, 1.4f)));
            set.Clusters.Add(C("meadow tree", ClusterRole.Scatter, 2, "ember_meadow", ("tree", 1, 1, 0)));
            set.Clusters.Add(C("clearing stones", ClusterRole.Rim, 6.5f, "ash_clearing", ("boulder", 1, 1, 0), ("flora", 0, 1, 1.0f)));
            set.Clusters.Add(C("basalt columns", ClusterRole.Crest, 4.5f, "basalt_ridge", ("columns", 1, 1, 0), ("obsidian", 0, 1, 1.4f)));
            set.Clusters.Add(C("ridge foot", ClusterRole.Rim, 9, "basalt_ridge", ("boulder", 1, 2, 1.2f)));
            set.Clusters.Add(C("vents", ClusterRole.Fill, 8, "vent_field", ("vent", 1, 1, 0), ("crack", 1, 1, 1.8f)).Lighted());
            set.Clusters.Add(C("smoking cone", ClusterRole.Centre, 1, "vent_field", ("volcano", 1, 1, 0), ("boulder", 1, 2, 2.6f)).Lighted());
            set.Clusters.Add(C("obsidian shards", ClusterRole.Fill, 4.5f, "obsidian", ("obsidian", 1, 2, 1.2f), ("crystal", 0, 1, 1.4f)));
            set.Clusters.Add(C("dune rocks", ClusterRole.Scatter, 3, "ash_dunes", ("boulder", 1, 1, 0), ("crack", 0, 1, 1.6f)));
            set.Clusters.Add(C("volcano foot", ClusterRole.Foot, 7, "volcano", ("boulder", 1, 2, 1.4f), ("obsidian", 0, 1, 1.6f)));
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
        /// <summary>The logical group (cluster) it grew in, or "landmark" (tools: the zone map).</summary>
        public string Cluster;
        /// <summary>It carries a light (a glowing mushroom, a power core, the witch's hut …; owner 2026-12-04: light per zone).</summary>
        public bool Lit;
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

            bool Put(string group, float s, float t, float size, bool capped, string cluster, bool lit = false)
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
                    H = r.GroundAt(s, t), Size = size, Flip = flip < 0.5, Turn = (float)(flip * 360), Cluster = cluster, Lit = lit,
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
                        // its size within the group's range, then ±25% more (owner 2026-12-04: vary the size)
                        float size = Mathf.Lerp(grp.MinSize, grp.MaxSize, Rnd()) * Mathf.Lerp(0.75f, 1.25f, Rnd());
                        if (!anchored) { anchored = Put(m.Group, s, t, size, true, c.Name, c.Lit); if (anchored) continue; }
                        for (int tries = 0; tries < 4; tries++)
                        {
                            float a = Rnd() * Mathf.PI * 2, rad = Mathf.Max(0.6f, m.Ring) * Mathf.Lerp(0.7f, 1.25f, Rnd());
                            if (Put(m.Group, s + Mathf.Cos(a) * rad, t + Mathf.Sin(a) * rad, size, true, c.Name)) break;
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
                    Put(r.Identity.LandmarkProp, top.x, top.y, r.Identity.LandmarkPropSize, false, "landmark", true);
                }

            // 2. each zone's logical groups by their role (owner 2026-12-04): reeds along the bog's shore, trees filling the forest,
            // columns along the ridge's rim, stones round the clearing's edge, the pond in its middle, boulders at the volcano's foot
            var z = r.Zones;
            if (z != null && r.Fields != null)
                foreach (var patch in z.Patches)
                {
                    if (patch.Size == 0 || patch.Type == null) continue;
                    foreach (var c in set.Clusters)
                    {
                        if (c.Edge || Array.IndexOf(c.Zones, patch.Type.Id) < 0) continue;
                        // candidate spots of the patch for the role, then spaced picks among them (each at least Spacing apart)
                        var spots = new List<Vector2>();
                        foreach (int i in z.Cells[patch.Id])
                        {
                            float e = z.EdgeDist[i];
                            var q = z.CellCentre(i) + new Vector2(Rnd() - 0.5f, Rnd() - 0.5f) * 0.8f;
                            float liq = r.Fields.Liquid(q.x, q.y);
                            bool ok;
                            switch (c.Role)
                            {
                                case ClusterRole.Shore: ok = liq > 0.05f && liq < 0.35f && r.LavaAt(q.x, q.y) < 0.1f; break;
                                case ClusterRole.Crest: ok = e >= 2.5f && e <= 4.5f; break; // a plateau's top, just inside its rim
                                case ClusterRole.Rim: ok = e >= 0.8f && e <= 2.2f; break;
                                case ClusterRole.Fill:
                                    ok = r.Floating // on an island's top, clear of its walls (the zone's edge means nothing over gas)
                                        ? r.LavaAt(q.x, q.y) < 0.05f && r.LavaAt(q.x + 0.8f, q.y) < 0.05f && r.LavaAt(q.x - 0.8f, q.y) < 0.05f && r.LavaAt(q.x, q.y + 0.8f) < 0.05f && r.LavaAt(q.x, q.y - 0.8f) < 0.05f
                                        : e >= 1.2f && liq < 0.05f;
                                    break;
                                case ClusterRole.Foot: ok = false; break;
                                default: ok = e >= 1.5f && liq < 0.05f; break;
                            }
                            if (ok) spots.Add(q);
                        }
                        if (c.Role == ClusterRole.Centre) { var mid = z.Deepest(patch, out _); if (r.LavaAt(mid.x, mid.y) < 0.1f) Grow(c, mid.x, mid.y); continue; }
                        if (c.Role == ClusterRole.Foot)
                        {
                            foreach (var l in r.Landmarks)
                            {
                                if (z.IdAt(l.S, l.T) != patch.Id) continue;
                                int n = Mathf.Max(3, Mathf.RoundToInt(2 * Mathf.PI * l.Radius * 0.95f / c.Spacing));
                                float off = Rnd() * Mathf.PI * 2;
                                for (int i = 0; i < n; i++)
                                {
                                    float a = off + i * Mathf.PI * 2 / n, rad = l.Radius * Mathf.Lerp(0.85f, 1.05f, Rnd());
                                    float s = l.S + Mathf.Cos(a) * rad, t = l.T + Mathf.Sin(a) * rad;
                                    if (r.LavaAt(s, t) <= 0.1f) Grow(c, s, t);
                                }
                            }
                            continue;
                        }
                        for (int k = spots.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); (spots[k], spots[j]) = (spots[j], spots[k]); }
                        var taken2 = new List<Vector2>();
                        int limit = c.Role == ClusterRole.Scatter ? Mathf.RoundToInt(c.Spacing * patch.Area / 300f + 0.5f) : int.MaxValue;
                        float gap0 = c.Role == ClusterRole.Scatter ? 4 : c.Spacing;
                        var clumpOff = new Vector3(Rnd() * 100, Rnd() * 100, 3);
                        foreach (var q in spots)
                        {
                            if (taken2.Count >= limit) break;
                            float gap = gap0;
                            if (c.Role == ClusterRole.Fill)
                            {
                                // organic: a slow noise makes clumps (tight) and glades (empty) instead of an even spread
                                float clump = PlanetSurfaceGen.Fbm(new Vector3(q.x / 6f, q.y / 6f, 0) + clumpOff, 2);
                                if (clump < 0.36f) continue;
                                gap = gap0 * Mathf.Lerp(1.5f, 0.6f, Mathf.InverseLerp(0.36f, 0.7f, clump)) * Mathf.Lerp(0.85f, 1.15f, Rnd());
                            }
                            bool far = true;
                            foreach (var o in taken2) if ((o - q).sqrMagnitude < gap * gap) { far = false; break; }
                            if (!far) continue;
                            taken2.Add(q);
                            Grow(c, q.x, q.y);
                        }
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

        /// <summary>
        /// The fluids' life (owner 2026-12-04): over each fluid zone bubbles every ~6 units and steam / mist every ~10 inside the
        /// liquid, and 2–3 lights along its shore.
        /// </summary>
        public static List<AreaSpot> Spots(PlanetSurfaceGen.Result r, int seed)
        {
            var list = new List<AreaSpot>();
            var z = r.Zones; var rng = new System.Random(seed ^ 0x5B07);
            foreach (var p in z.Patches)
            {
                if (r.Floating && p.Size > 0 && p.Type != null && (p.Type.Role == ZoneRole.Fluid || p.Type.Role == ZoneRole.Vegetation))
                {
                    // the gas zones live (owner 2026-12-05: "particles coming out of them"): plumes rising out of the open gas,
                    // low drifting vapour, and in the storm bubbles with crackling sparks
                    var gas = new List<Vector2>();
                    foreach (int i in z.Cells[p.Id])
                    {
                        var q = z.CellCentre(i);
                        if (r.LavaAt(q.x, q.y) > 0.9f && r.PathDistance(q.x, q.y) > 2.5f) gas.Add(q);
                    }
                    void Take(List<Vector2> from, float gap, SpotKind kind, float size)
                    {
                        var pool = new List<Vector2>(from);
                        for (int k = pool.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); (pool[k], pool[j]) = (pool[j], pool[k]); }
                        var took = new List<Vector2>();
                        foreach (var q in pool)
                        {
                            bool far = true; foreach (var o in took) if ((o - q).sqrMagnitude < gap * gap) { far = false; break; }
                            if (!far) continue;
                            took.Add(q); list.Add(new AreaSpot { Kind = kind, S = q.x, T = q.y, Size = size });
                        }
                    }
                    Take(gas, 5, SpotKind.Plume, p.Type.Role == ZoneRole.Fluid ? 1.2f : 0.9f);
                    Take(gas, 8, SpotKind.Vapour, 1.8f);
                    if (p.Type.Role == ZoneRole.Fluid) Take(gas, 7, SpotKind.Bubbles, 1);
                    continue;
                }
                if (p.Size == 0 || p.Type == null || p.Type.Role != ZoneRole.Fluid) continue;
                var inside = new List<Vector2>(); var shore = new List<Vector2>();
                foreach (int i in z.Cells[p.Id])
                {
                    var q = z.CellCentre(i);
                    float liq = r.Fields.Liquid(q.x, q.y);
                    if (liq > 0.85f) inside.Add(q);
                    else if (liq > 0.1f && liq < 0.35f) shore.Add(q);
                }
                void Spread(List<Vector2> from, float gap, int max, SpotKind kind, float size)
                {
                    for (int k = from.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); (from[k], from[j]) = (from[j], from[k]); }
                    var took = new List<Vector2>();
                    foreach (var q in from)
                    {
                        if (took.Count >= max) break;
                        bool far = true; foreach (var o in took) if ((o - q).sqrMagnitude < gap * gap) { far = false; break; }
                        if (!far) continue;
                        took.Add(q); list.Add(new AreaSpot { Kind = kind, S = q.x, T = q.y, Size = size });
                    }
                }
                Spread(inside, 6, 99, SpotKind.Bubbles, 1);
                Spread(new List<Vector2>(inside), 10, 99, SpotKind.Vapour, 1.5f);
                Spread(shore, 9, p.Area > 300 ? 3 : 2, SpotKind.Lamp, 1);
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
