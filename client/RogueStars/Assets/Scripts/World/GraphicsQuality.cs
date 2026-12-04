using UnityEngine;

namespace RogueStars.Client.World
{
    /// <summary>The player's graphics setting (owner 2026-12-03: LOW / MEDIUM / HIGH in Settings, HIGH by default).</summary>
    public enum GraphicsLevel { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// The graphics setting of this device (kept in PlayerPrefs: it is about the phone, not the account), and what each level
    /// draws on the 3D run board: HIGH soft, sharp shadows (very high resolution, four cascades), every lava light, all particles and
    /// critters; MEDIUM hard shadows at high resolution, the volcanoes' lights, fewer particles; LOW no shadows, only the worm's and
    /// the bosses' own lights, no particles, half the critters.
    /// </summary>
    public static class GraphicsQuality
    {
        private const string Key = "graphics_quality";
        private static GraphicsLevel? _level;

        public static GraphicsLevel Level
        {
            get
            {
                if (_level == null)
                {
                    int v = 2;
                    try { v = PlayerPrefs.GetInt(Key, 2); } catch { }
                    _level = (GraphicsLevel)Mathf.Clamp(v, 0, 2);
                }
                return _level.Value;
            }
            set
            {
                _level = value;
                try { PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.Save(); } catch { }
                Version++;
            }
        }

        /// <summary>Bumped on every change (the board re-applies its settings).</summary>
        public static int Version { get; private set; }

        public static string Label(GraphicsLevel l) => l == GraphicsLevel.Low ? "Low" : l == GraphicsLevel.Medium ? "Medium" : "High";

        /// <summary>Particle effects at once near the camera.</summary>
        public static int MaxFx => Level == GraphicsLevel.High ? 28 : Level == GraphicsLevel.Medium ? 12 : 0;
        /// <summary>Lava pools' lights (volcanoes and craters keep theirs from MEDIUM up).</summary>
        public static bool PoolLights => Level == GraphicsLevel.High;
        /// <summary>The zones' own lights near the camera at once (shores, mushrooms, cores, vents; owner 2026-12-04): high 12, medium 6, low none.</summary>
        public static int AreaLights => Level == GraphicsLevel.High ? 12 : Level == GraphicsLevel.Medium ? 6 : 0;
        public static bool VolcanoLights => Level != GraphicsLevel.Low;
        public static bool Ash => Level == GraphicsLevel.High;
        /// <summary>Share of the critters that roam.</summary>
        public static float Critters => Level == GraphicsLevel.Low ? 0.5f : 1f;
    }
}
