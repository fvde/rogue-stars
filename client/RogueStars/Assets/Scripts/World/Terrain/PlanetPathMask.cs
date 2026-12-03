using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// Where the run's tiles lie on the ground strip (s along the equator, t across; world units): 1 under a tile, fading out right
    /// beside it. The terrain shader flattens the baked landscape by it, so only the player's path is flat.
    /// </summary>
    public static class PlanetPathMask
    {
        public const float PixelsPerUnit = 4;

        /// <summary>The mask of tile centres <paramref name="st"/> (full within <paramref name="inner"/>, gone at <paramref name="outer"/>) and the strip rectangle it covers.</summary>
        public static byte[] Build(IList<Vector2> st, float inner, float outer, out int width, out int height, out Rect rect)
        {
            float s0 = float.MaxValue, s1 = float.MinValue, t0 = float.MaxValue, t1 = float.MinValue;
            foreach (var p in st) { s0 = Mathf.Min(s0, p.x); s1 = Mathf.Max(s1, p.x); t0 = Mathf.Min(t0, p.y); t1 = Mathf.Max(t1, p.y); }
            if (st.Count == 0) { s0 = s1 = t0 = t1 = 0; }
            float m = outer + 1;
            rect = new Rect(s0 - m, t0 - m, s1 - s0 + 2 * m, t1 - t0 + 2 * m);
            width = Mathf.Min(4096, Mathf.CeilToInt(rect.width * PixelsPerUnit));
            height = Mathf.Min(1024, Mathf.CeilToInt(rect.height * PixelsPerUnit));
            var px = new byte[width * height];
            float sx = rect.width / width, sy = rect.height / height;
            foreach (var p in st)
            {
                int cx = Mathf.FloorToInt((p.x - rect.x) / sx), cy = Mathf.FloorToInt((p.y - rect.y) / sy);
                int hx = Mathf.CeilToInt(outer / sx) + 1, hy = Mathf.CeilToInt(outer / sy) + 1;
                for (int y = Mathf.Max(0, cy - hy); y <= Mathf.Min(height - 1, cy + hy); y++)
                    for (int x = Mathf.Max(0, cx - hx); x <= Mathf.Min(width - 1, cx + hx); x++)
                    {
                        // a rounded square around the tile (tiles are squares; their grid is turned 45° to s / t)
                        float ds = rect.x + (x + 0.5f) * sx - p.x, dt = rect.y + (y + 0.5f) * sy - p.y;
                        float u = Mathf.Abs(ds + dt) * 0.7071f, v = Mathf.Abs(ds - dt) * 0.7071f;
                        float d = Mathf.Sqrt(Mathf.Pow(u, 4) + Mathf.Pow(v, 4));
                        d = Mathf.Sqrt(d);
                        if (d >= outer) continue;
                        float k = d <= inner ? 1 : 1 - (d - inner) / (outer - inner);
                        k = k * k * (3 - 2 * k);
                        byte b = (byte)Mathf.RoundToInt(k * 255);
                        int i = y * width + x;
                        if (b > px[i]) px[i] = b;
                    }
            }
            return px;
        }

        private static Texture2D _tex;

        public static Texture2D Upload(byte[] px, int width, int height)
        {
            if (_tex == null) _tex = new Texture2D(width, height, TextureFormat.R8, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "planet_path_mask" };
            else if (_tex.width != width || _tex.height != height) _tex.Reinitialize(width, height); // resized in place (edit-mode tests may not Destroy)
            _tex.LoadRawTextureData(px);
            _tex.Apply(false);
            return _tex;
        }
    }
}
