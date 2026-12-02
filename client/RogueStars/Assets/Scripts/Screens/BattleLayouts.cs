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
        };

        /// <summary>The background id of a biome's battle ("battle_lava_side" / "battle_lava_boss"), or null without a biome.</summary>
        public static string BackgroundId(string biome, bool boss) => string.IsNullOrEmpty(biome) ? null : "battle_" + biome + (boss ? "_boss" : "_side");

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

        public static bool Airborne(string spot) => spot.StartsWith("sidekick_");
    }
}
