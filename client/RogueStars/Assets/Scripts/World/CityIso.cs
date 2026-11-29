using UnityEngine;

namespace RogueStars.Client.World
{
    /// <summary>
    /// The City's iso projection (world units, 1 unit = 100 px): a true 2 : 1 iso like the building art (every plate measured
    /// width / depth ≈ 2.05, tools/art/city_plates.py), so a building's foundation plate can sit corner to corner on its
    /// footprint. The run board keeps its own flatter-looking <see cref="Iso"/> (~1.45 : 1) and its own tile art.
    /// Grid +X runs up-right, +Y up-left; painter's order is the board's (<see cref="Iso.Order"/>).
    /// </summary>
    public static class CityIso
    {
        /// <summary>Screen offset of one grid step: ±StepX across, +StepY up (StepY = StepX / 2).</summary>
        public const float StepX = 0.84f, StepY = StepX / 2;
        /// <summary>One cell's top-face diamond.</summary>
        public const float TileW = 2 * StepX, TileH = 2 * StepY;

        /// <summary>Centre of a cell's top face.</summary>
        public static Vector2 Cell(float gx, float gy) => new Vector2((gx - gy) * StepX, (gx + gy) * StepY);

        /// <summary>The grid point under a world position (inverse of <see cref="Cell"/>).</summary>
        public static Vector2 Grid(Vector2 p)
        {
            float a = p.x / StepX, b = p.y / StepY;
            return new Vector2((a + b) / 2, (b - a) / 2);
        }

        /// <summary>Screen width of a w × h footprint's diamond (whatever the rotation: (w + h) steps).</summary>
        public static float FootprintWidth(int w, int h) => (w + h) * StepX;
    }
}
