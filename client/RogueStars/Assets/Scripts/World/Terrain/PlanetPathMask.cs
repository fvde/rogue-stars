using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// Where the run's tiles stand on the planet, as a latitude / longitude map (1 under a tile, fading out around it). The terrain
    /// shader flattens the baked surface (<see cref="PlanetSurfaceGen"/>) by it: the landscape is generated at build time, the run only
    /// stamps its path. u = longitude / 2π (0 at the globe's EqU, +Z), v = (latitude + π/2) / π, like the surface mesh.
    /// </summary>
    public static class PlanetPathMask
    {
        public const int Width = 1024, Height = 512;

        /// <summary>
        /// The mask of points (latitude, longitude in radians) on a planet of <paramref name="radius"/>: full within
        /// <paramref name="inner"/> world units of a point, fading to nothing at <paramref name="outer"/>.
        /// </summary>
        public static byte[] Build(IEnumerable<Vector2> latLon, float radius, float inner, float outer)
        {
            var px = new byte[Width * Height];
            float ri = inner / radius, ro = outer / radius;
            float perU = Width / (2 * Mathf.PI), perV = Height / Mathf.PI;
            foreach (var ll in latLon)
            {
                float lat = ll.x, lon = Mathf.Repeat(ll.y, 2 * Mathf.PI);
                float cosLat = Mathf.Max(0.05f, Mathf.Cos(lat));
                int cy = Mathf.RoundToInt((lat + Mathf.PI / 2) * perV), cx = Mathf.RoundToInt(lon * perU);
                int hy = Mathf.CeilToInt(ro * perV) + 1, hx = Mathf.Min(Width / 2, Mathf.CeilToInt(ro / cosLat * perU) + 1);
                var c = PlanetSurfaceGen.Dir(lat, lon, 0);
                var centre = new Vector3(c.x, c.y, c.z);
                for (int y = Mathf.Max(0, cy - hy); y <= Mathf.Min(Height - 1, cy + hy); y++)
                {
                    float plat = (y + 0.5f) / perV - Mathf.PI / 2;
                    for (int dx = -hx; dx <= hx; dx++)
                    {
                        int x = ((cx + dx) % Width + Width) % Width;
                        var q = PlanetSurfaceGen.Dir(plat, (x + 0.5f) / perU, 0);
                        float ang = Mathf.Acos(Mathf.Clamp(q.x * centre.x + q.y * centre.y + q.z * centre.z, -1, 1));
                        if (ang >= ro) continue;
                        float t = ang <= ri ? 1 : 1 - (ang - ri) / (ro - ri);
                        t = t * t * (3 - 2 * t);
                        byte b = (byte)Mathf.RoundToInt(t * 255);
                        int i = y * Width + x;
                        if (b > px[i]) px[i] = b;
                    }
                }
            }
            return px;
        }

        private static Texture2D _tex;

        /// <summary>The shared mask texture (one board on the globe at a time), filled with <paramref name="px"/>.</summary>
        public static Texture2D Upload(byte[] px)
        {
            if (_tex == null) _tex = new Texture2D(Width, Height, TextureFormat.R8, false) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "planet_path_mask" };
            _tex.LoadRawTextureData(px);
            _tex.Apply(false);
            return _tex;
        }
    }
}
