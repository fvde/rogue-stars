using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Layout battle backgrounds (owner 2026-12-02): a 1080 × 2400 picture per biome and kind — "_side" for every battle (minibosses
    /// too), "_boss" for the boss with a 3D-like staging — with a spot for each fighter (board px, top-left origin; UI keeps y 0–420
    /// and 1600–2400). Grounded spots are the fighter's feet, airborne ones (sidekick_N, drones) the sprite's centre.
    /// Lava: the owner's placement guide (recommended anchors; sidekick_2 of the boss estimated). Gas giant: estimated from the art
    /// (no guide yet); both need an in-game review.
    /// </summary>
    public static class BattleLayouts
    {
        public sealed class Layout
        {
            public readonly Dictionary<string, Vector2> Spots = new Dictionary<string, Vector2>();
            public bool Boss;
            /// <summary>Scale of the worm (the boss staging draws it a little smaller, deeper in the scene) and of the regular enemies.</summary>
            public float WormScale = 1, EnemyScale = 0.62f; // enemies shorter (owner 2026-12-02; was 0.75)
            public Layout Spot(string id, float x, float y) { Spots[id] = new Vector2(x, y); return this; }
        }

        private static readonly Dictionary<string, Layout> All = new Dictionary<string, Layout>
        {
            ["battle_lava_side"] = new Layout()
                .Spot("alien_1", 109, 561).Spot("alien_2", 109, 828).Spot("alien_3", 109, 1109).Spot("player", 398, 1514)
                .Spot("enemy_1", 1006, 688).Spot("enemy_2", 832, 970).Spot("enemy_3", 1006, 1207)
                .Spot("sidekick_1", 305, 531).Spot("sidekick_2", 495, 531),
            // boss stagings: the guide's alien spots overlap the worm's saucer, so the aliens stand on the ledge behind it and on the floor to its right
            ["battle_lava_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("alien_1", 100, 1380).Spot("alien_2", 620, 1590).Spot("alien_3", 790, 1590).Spot("player", 299, 1545)
                .Spot("boss", 831, 863).Spot("enemy_ally_1", 376, 1116).Spot("enemy_ally_2", 883, 1162)
                .Spot("sidekick_1", 81, 1131).Spot("sidekick_2", 200, 1100),
            // gas giant: the aliens stand on the player's platform left of the worm (owner 2026-12-02: on the small ledges they floated)
            ["battle_gas_giant_side"] = new Layout()
                .Spot("alien_1", 100, 1390).Spot("alien_2", 285, 1420).Spot("alien_3", 170, 1550).Spot("player", 570, 1520)
                .Spot("enemy_1", 912, 750).Spot("enemy_2", 912, 996).Spot("enemy_3", 912, 1278)
                .Spot("sidekick_1", 305, 531).Spot("sidekick_2", 495, 531),
            ["battle_gas_giant_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("alien_1", 90, 1290).Spot("alien_2", 215, 1340).Spot("alien_3", 100, 1490).Spot("player", 380, 1500)
                .Spot("boss", 790, 900).Spot("enemy_ally_1", 528, 1122).Spot("enemy_ally_2", 936, 1182)
                .Spot("sidekick_1", 81, 1131).Spot("sidekick_2", 200, 1100),
            // the Arena's mirror arena (owner 2026-12-03): the worms face each other on the floor, five platforms a side (the three
            // lower ones for the aliens, the two upper ones for the drones, their centres)
            [StarArena] = new Layout { WormScale = 0.85f }
                .Spot("player", 330, 1200).Spot("alien_1", 220, 1010).Spot("alien_2", 160, 880).Spot("alien_3", 150, 760)
                .Spot("sidekick_1", 140, 548).Spot("sidekick_2", 130, 440)
                .Spot("enemy_player", 750, 1200).Spot("enemy_alien_1", 860, 1010).Spot("enemy_alien_2", 900, 880).Spot("enemy_alien_3", 915, 760)
                .Spot("enemy_sidekick_1", 930, 548).Spot("enemy_sidekick_2", 940, 440),
            // the 2026-12-02 delivery (owner): every other biome and the bonus Deep Space (fights outside regular levels); spots from
            // its placement guide, checked on the art and moved onto the ledges / platforms where the guide floated them (feet at the
            // surface; on the boss stagings the aliens left and right of the worm, the third in front of it)
            ["battle_alien_jungle_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 330, 1255).Spot("alien_1", 105, 1235).Spot("alien_2", 560, 1240).Spot("alien_3", 460, 1320).Spot("sidekick_1", 90, 1090).Spot("sidekick_2", 540, 1060).Spot("boss", 810, 740).Spot("enemy_ally_1", 690, 1050).Spot("enemy_ally_2", 955, 1050),
            ["battle_alien_jungle_side"] = new Layout()
                .Spot("player", 470, 1288).Spot("alien_1", 115, 656).Spot("alien_2", 115, 876).Spot("alien_3", 125, 1096).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 624).Spot("enemy_2", 767, 880).Spot("enemy_3", 929, 1124),
            ["battle_candy_planet_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 330, 1250).Spot("alien_1", 100, 1228).Spot("alien_2", 545, 1238).Spot("alien_3", 450, 1320).Spot("sidekick_1", 90, 1090).Spot("sidekick_2", 560, 1060).Spot("boss", 810, 838).Spot("enemy_ally_1", 670, 1165).Spot("enemy_ally_2", 930, 1165),
            ["battle_candy_planet_side"] = new Layout()
                .Spot("player", 465, 1028).Spot("alien_1", 110, 645).Spot("alien_2", 110, 805).Spot("alien_3", 110, 952).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 930, 600).Spot("enemy_2", 760, 805).Spot("enemy_3", 930, 1050),
            ["battle_clockwork_city_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 290, 1352).Spot("alien_1", 90, 1335).Spot("alien_2", 480, 1345).Spot("alien_3", 380, 1415).Spot("sidekick_1", 90, 1120).Spot("sidekick_2", 560, 1100).Spot("boss", 810, 990).Spot("enemy_ally_1", 645, 1296).Spot("enemy_ally_2", 950, 1300),
            ["battle_clockwork_city_side"] = new Layout()
                .Spot("player", 440, 1150).Spot("alien_1", 108, 682).Spot("alien_2", 108, 862).Spot("alien_3", 108, 1030).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 616).Spot("enemy_2", 767, 846).Spot("enemy_3", 929, 1150),
            ["battle_cloud_islands_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 300, 1550).Spot("alien_1", 90, 1010).Spot("alien_2", 90, 780).Spot("alien_3", 570, 1545).Spot("sidekick_1", 220, 1150).Spot("sidekick_2", 380, 1080).Spot("boss", 810, 958).Spot("enemy_ally_1", 590, 1316).Spot("enemy_ally_2", 935, 1316),
            ["battle_cloud_islands_side"] = new Layout()
                .Spot("player", 440, 1360).Spot("alien_1", 108, 692).Spot("alien_2", 108, 910).Spot("alien_3", 108, 1128).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 662).Spot("enemy_2", 770, 885).Spot("enemy_3", 929, 1150),
            ["battle_coral_reef_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 300, 1585).Spot("alien_1", 110, 1120).Spot("alien_2", 100, 950).Spot("alien_3", 560, 1585).Spot("sidekick_1", 220, 1300).Spot("sidekick_2", 600, 1380).Spot("boss", 820, 912).Spot("enemy_ally_1", 470, 1190).Spot("enemy_ally_2", 900, 1200),
            ["battle_coral_reef_side"] = new Layout()
                .Spot("player", 480, 1075).Spot("alien_1", 110, 770).Spot("alien_2", 115, 950).Spot("alien_3", 130, 1110).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 900, 690).Spot("enemy_2", 790, 900).Spot("enemy_3", 905, 1166),
            ["battle_crystal_cave_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 260, 1255).Spot("alien_1", 80, 1250).Spot("alien_2", 440, 1258).Spot("alien_3", 200, 1345).Spot("sidekick_1", 100, 1080).Spot("sidekick_2", 560, 1120).Spot("boss", 810, 1004).Spot("enemy_ally_1", 640, 1244).Spot("enemy_ally_2", 950, 1244),
            ["battle_crystal_cave_side"] = new Layout()
                .Spot("player", 440, 1065).Spot("alien_1", 108, 684).Spot("alien_2", 108, 828).Spot("alien_3", 108, 984).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 624).Spot("enemy_2", 767, 804).Spot("enemy_3", 929, 1032),
            ["battle_deep_space_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 290, 1112).Spot("alien_1", 90, 1095).Spot("alien_2", 480, 1105).Spot("alien_3", 380, 1150).Spot("sidekick_1", 100, 950).Spot("sidekick_2", 560, 950).Spot("boss", 810, 780).Spot("enemy_ally_1", 648, 1056).Spot("enemy_ally_2", 950, 1056),
            ["battle_deep_space_side"] = new Layout()
                .Spot("player", 440, 1012).Spot("alien_1", 119, 648).Spot("alien_2", 119, 768).Spot("alien_3", 119, 900).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 940, 600).Spot("enemy_2", 724, 744).Spot("enemy_3", 940, 900),
            ["battle_desert_ruins_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 300, 1480).Spot("alien_1", 90, 1470).Spot("alien_2", 560, 1470).Spot("alien_3", 660, 1530).Spot("sidekick_1", 150, 1150).Spot("sidekick_2", 400, 1150).Spot("boss", 810, 1030).Spot("enemy_ally_1", 530, 1310).Spot("enemy_ally_2", 920, 1310),
            ["battle_desert_ruins_side"] = new Layout()
                .Spot("player", 440, 1350).Spot("alien_1", 100, 900).Spot("alien_2", 100, 1120).Spot("alien_3", 110, 1350).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 920, 940).Spot("enemy_2", 785, 1130).Spot("enemy_3", 910, 1370),
            ["battle_frozen_future_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 270, 1245).Spot("alien_1", 80, 1240).Spot("alien_2", 450, 1245).Spot("alien_3", 200, 1330).Spot("sidekick_1", 100, 1080).Spot("sidekick_2", 560, 1080).Spot("boss", 810, 912).Spot("enemy_ally_1", 648, 1176).Spot("enemy_ally_2", 950, 1176),
            ["battle_frozen_future_side"] = new Layout()
                .Spot("player", 440, 1165).Spot("alien_1", 108, 792).Spot("alien_2", 108, 936).Spot("alien_3", 108, 1104).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 672).Spot("enemy_2", 724, 912).Spot("enemy_3", 929, 1140),
            ["battle_ice_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 242, 1440).Spot("alien_1", 90, 1420).Spot("alien_2", 470, 1440).Spot("alien_3", 380, 1530).Spot("sidekick_1", 100, 1200).Spot("sidekick_2", 560, 1200).Spot("boss", 864, 1008).Spot("enemy_ally_1", 709, 1320).Spot("enemy_ally_2", 1033, 1320),
            ["battle_ice_side"] = new Layout()
                .Spot("player", 440, 1340).Spot("alien_1", 108, 624).Spot("alien_2", 108, 864).Spot("alien_3", 108, 1104).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 624).Spot("enemy_2", 767, 888).Spot("enemy_3", 929, 1128),
            ["battle_mushroom_forest_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 280, 1245).Spot("alien_1", 80, 1240).Spot("alien_2", 480, 1245).Spot("alien_3", 380, 1305).Spot("sidekick_1", 100, 1080).Spot("sidekick_2", 560, 1080).Spot("boss", 810, 864).Spot("enemy_ally_1", 680, 1170).Spot("enemy_ally_2", 950, 1170),
            ["battle_mushroom_forest_side"] = new Layout()
                .Spot("player", 430, 1002).Spot("alien_1", 108, 696).Spot("alien_2", 108, 864).Spot("alien_3", 108, 1026).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 624).Spot("enemy_2", 767, 816).Spot("enemy_3", 929, 1080),
            ["battle_neon_city_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 270, 1200).Spot("alien_1", 80, 1195).Spot("alien_2", 450, 1200).Spot("alien_3", 380, 1250).Spot("sidekick_1", 100, 1050).Spot("sidekick_2", 560, 1050).Spot("boss", 810, 790).Spot("enemy_ally_1", 648, 1104).Spot("enemy_ally_2", 950, 1104),
            ["battle_neon_city_side"] = new Layout()
                .Spot("player", 440, 1172).Spot("alien_1", 108, 744).Spot("alien_2", 108, 912).Spot("alien_3", 108, 1056).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 648).Spot("enemy_2", 767, 864).Spot("enemy_3", 929, 1128),
            ["battle_seabed_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 300, 1500).Spot("alien_1", 90, 1150).Spot("alien_2", 560, 1495).Spot("alien_3", 640, 1560).Spot("sidekick_1", 150, 1300).Spot("sidekick_2", 420, 1300).Spot("boss", 810, 1008).Spot("enemy_ally_1", 485, 1300).Spot("enemy_ally_2", 910, 1300),
            ["battle_seabed_side"] = new Layout()
                .Spot("player", 430, 1450).Spot("alien_1", 100, 684).Spot("alien_2", 100, 862).Spot("alien_3", 100, 1080).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 900, 730).Spot("enemy_2", 720, 990).Spot("enemy_3", 900, 1236),
            ["battle_shipwreck_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 280, 1285).Spot("alien_1", 80, 1280).Spot("alien_2", 480, 1285).Spot("alien_3", 380, 1335).Spot("sidekick_1", 100, 1100).Spot("sidekick_2", 560, 1100).Spot("boss", 810, 924).Spot("enemy_ally_1", 680, 1188).Spot("enemy_ally_2", 950, 1188),
            ["battle_shipwreck_side"] = new Layout()
                .Spot("player", 440, 1052).Spot("alien_1", 108, 660).Spot("alien_2", 108, 816).Spot("alien_3", 108, 984).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 588).Spot("enemy_2", 767, 792).Spot("enemy_3", 929, 1056),
            ["battle_space_station_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 260, 1325).Spot("alien_1", 80, 1320).Spot("alien_2", 450, 1322).Spot("alien_3", 330, 1380).Spot("sidekick_1", 100, 1130).Spot("sidekick_2", 560, 1130).Spot("boss", 810, 948).Spot("enemy_ally_1", 680, 1219).Spot("enemy_ally_2", 950, 1219),
            ["battle_space_station_side"] = new Layout()
                .Spot("player", 470, 1142).Spot("alien_1", 108, 782).Spot("alien_2", 108, 965).Spot("alien_3", 108, 1142).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 713).Spot("enemy_2", 767, 919).Spot("enemy_3", 929, 1212),
            ["battle_toxic_swamp_boss"] = new Layout { Boss = true, WormScale = 0.85f }
                .Spot("player", 280, 1262).Spot("alien_1", 80, 1255).Spot("alien_2", 500, 1262).Spot("alien_3", 380, 1300).Spot("sidekick_1", 100, 1080).Spot("sidekick_2", 560, 1080).Spot("boss", 810, 792).Spot("enemy_ally_1", 680, 1104).Spot("enemy_ally_2", 950, 1105),
            ["battle_toxic_swamp_side"] = new Layout()
                .Spot("player", 440, 1078).Spot("alien_1", 108, 684).Spot("alien_2", 108, 852).Spot("alien_3", 108, 1020).Spot("sidekick_1", 330, 520).Spot("sidekick_2", 560, 520).Spot("enemy_1", 929, 624).Spot("enemy_2", 767, 888).Spot("enemy_3", 929, 1128),
        };

        /// <summary>The background id of a biome's battle ("battle_lava_side" / "battle_lava_boss"), or null without a biome.</summary>
        public static string BackgroundId(string biome, bool boss) => "battle_" + (string.IsNullOrEmpty(biome) ? DeepSpace : biome) + (boss ? "_boss" : "_side");

        /// <summary>The arena of fights outside the regular levels (Arena, invasions, the Loop, Dark Side …; owner 2026-12-02).</summary>
        public const string DeepSpace = "deep_space";

        public static Layout For(string backgroundId) => backgroundId != null && All.TryGetValue(backgroundId, out var l) ? l : null;

        /// <summary>The spot of a sidekick by its order: the three grounded alien spots, then the airborne ones.</summary>
        public static string SidekickSpot(int ordinal) => ordinal < 3 ? "alien_" + (ordinal + 1) : "sidekick_" + (ordinal - 2);

        /// <summary>The spot of the i-th of n enemies (the boss has its own): one stands in the middle, two at the top and middle.</summary>
        public static string EnemySpot(Layout l, int index, int count, bool isBoss)
        {
            if (l.Boss) return isBoss ? "boss" : "enemy_ally_" + (index % 2 + 1);
            if (count == 1) return "enemy_2";
            return "enemy_" + (index % 3 + 1);
        }

        public static bool Airborne(string spot) => spot.StartsWith("sidekick_") || spot.StartsWith(EnemySide + "sidekick_");

        /// <summary>The Arena's mirror arena (owner 2026-12-03): both worms on the floor, their sidekicks on their side's platforms.</summary>
        public const string StarArena = "battle_star_arena_pvp";
        /// <summary>Prefix of the opponent's spots in a duel ("enemy_player", "enemy_alien_1", "enemy_sidekick_1").</summary>
        public const string EnemySide = "enemy_";
    }
}
