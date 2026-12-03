using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World
{
    /// <summary>
    /// Each biome's primary light colours, independent of its art package (owner 2026-12-03: "gameplay should be 100% working on
    /// all maps, regardless of whether the specific art package has already landed"): the boss's dawn (the sunrise before a
    /// boss fight) and the light a boss / miniboss carries. A landed package's own dawn (PlanetSurfaceSpec.Scenery.Dawn) wins.
    /// </summary>
    public static class BiomeLight
    {
        private static readonly Dictionary<string, (Color dawn, Color boss)> Colors = new Dictionary<string, (Color, Color)>
        {
            { "lava", (new Color(1f, 0.22f, 0.1f), new Color(1f, 0.38f, 0.16f)) },
            { "toxic_swamp", (new Color(0.55f, 1f, 0.2f), new Color(0.5f, 1f, 0.3f)) },
            { "shipwreck", (new Color(1f, 0.55f, 0.2f), new Color(1f, 0.6f, 0.3f)) },
            { "gas_giant", (new Color(0.85f, 0.35f, 1f), new Color(0.8f, 0.45f, 1f)) },
            { "cloud_islands", (new Color(1f, 0.6f, 0.7f), new Color(1f, 0.85f, 0.6f)) },
            { "space_station", (new Color(0.3f, 0.8f, 1f), new Color(0.4f, 0.85f, 1f)) },
            { "seabed", (new Color(0.15f, 0.75f, 0.8f), new Color(0.3f, 0.9f, 0.9f)) },
            { "alien_jungle", (new Color(0.6f, 1f, 0.3f), new Color(0.75f, 1f, 0.4f)) },
            { "clockwork_city", (new Color(1f, 0.7f, 0.3f), new Color(1f, 0.75f, 0.35f)) },
            { "desert_ruins", (new Color(1f, 0.5f, 0.15f), new Color(1f, 0.65f, 0.3f)) },
            { "ice", (new Color(0.55f, 0.8f, 1f), new Color(0.6f, 0.85f, 1f)) },
            { "neon_city", (new Color(1f, 0.2f, 0.75f), new Color(1f, 0.3f, 0.8f)) },
            { "mushroom_forest", (new Color(0.8f, 0.4f, 1f), new Color(0.9f, 0.5f, 0.9f)) },
            { "crystal_cave", (new Color(0.6f, 0.4f, 1f), new Color(0.7f, 0.6f, 1f)) },
            { "coral_reef", (new Color(1f, 0.45f, 0.45f), new Color(1f, 0.55f, 0.5f)) },
            { "candy_planet", (new Color(1f, 0.45f, 0.75f), new Color(1f, 0.6f, 0.8f)) },
            { "frozen_future", (new Color(0.7f, 0.9f, 1f), new Color(0.75f, 0.9f, 1f)) },
        };

        private static readonly (Color dawn, Color boss) Fallback = (new Color(1f, 0.3f, 0.15f), new Color(1f, 0.45f, 0.2f));

        public static bool Has(string biome) => biome != null && Colors.ContainsKey(biome);
        public static Color Dawn(string biome) => biome != null && Colors.TryGetValue(biome, out var c) ? c.dawn : Fallback.dawn;
        public static Color Boss(string biome) => biome != null && Colors.TryGetValue(biome, out var c) ? c.boss : Fallback.boss;
    }
}
