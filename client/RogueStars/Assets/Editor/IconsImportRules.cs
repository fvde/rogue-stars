using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// The owner's four approved icons (2026-11-29): <c>~/AI/assets-incoming/four_icons/</c> (env <c>ROGUESTARS_FOUR_ICONS</c>
    /// overrides the root), 1024² transparent PNGs, part of every <see cref="ArtImporter.Import"/> run:
    /// <list type="bullet">
    /// <item><c>icon_power.png</c>: THE power icon, twice: <c>power_icon</c> (trimmed; <c>KitV2.PowerIcon</c>, the top bar next to the
    /// name and the worm power plate) and the bar-icon slot <c>icon_power</c> (the bar-icon rule, <see cref="NormalizeBarIcon"/>:
    /// cut to its solid pixels, the same 128 px canvas, optical size and mass centring as tools/art/bar_icons.py).</item>
    /// <item><c>shortcut_portal_map.png</c>, <c>shortcut_gather.png</c>, <c>shortcut_dark_side.png</c>: the home quick band
    /// (<c>icon_portal_map</c>, <c>icon_gather</c>, <c>icon_dark_side</c>), trimmed like the kit icons.</item>
    /// </list>
    /// The source files are never changed.
    /// </summary>
    public static class IconsImportRules
    {
        public static string DefaultRoot => Environment.GetEnvironmentVariable("ROGUESTARS_FOUR_ICONS")
                                            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/four_icons");

        /// <summary>Source file → (kit id, bar-icon rule) in <c>Art/Ui/Kit/</c>.</summary>
        public static readonly (string file, string id, bool bar)[] Map =
        {
            ("icon_power.png", "power_icon", false),
            ("icon_power.png", "icon_power", true),
            ("shortcut_portal_map.png", "icon_portal_map", false),
            ("shortcut_gather.png", "icon_gather", false),
            ("shortcut_dark_side.png", "icon_dark_side", false),
            // the owner's currency icons (2026-12-02 zip), bar-icon rule like the other currencies (icon_hangar_bolts: already picked, bar-icons2)
            ("icon_arena_tickets.png", "icon_arena_tickets", true),
            ("icon_burrow_keys.png", "icon_burrow_keys", true),
            ("icon_invasion_attempts.png", "icon_invasion_attempts", true),
        };

        /// <summary>The import plan (whether the files exist is checked by the importer).</summary>
        public static List<ArtImportItem> Plan(string root)
        {
            var items = new List<ArtImportItem>();
            foreach (var (file, id, bar) in Map)
                items.Add(new ArtImportItem
                {
                    Kind = ArtKind.Slice, Id = "four-icons/" + id, Source = Path.Combine(root, file), Dest = "Art/Ui/Kit/" + id + ".png",
                    Trim = !bar, BarIcon = bar,
                });
            return items;
        }

        /// <summary>The bar-icon canvas and size rule (tools/art/bar_icons.py: CANVAS, MAX_COMPACT, MAX_LONG, AREA_TARGET).</summary>
        public const int Canvas = 128;
        public const float MaxCompact = 0.84f, MaxLong = 0.94f, AreaTarget = 0.80f * MaxCompact * Canvas;

        /// <summary>
        /// The bar-icon rule on a PNG: glow pixels (alpha &lt; 128) dropped, cut to the solid pixels, scaled so the solid area's
        /// optical size matches every other bar icon (compact shapes at most 84 %, long ones 94 % of the canvas), centred on the
        /// 128 px canvas by visual mass. Null when it cannot be read or nothing is solid.
        /// </summary>
        public static byte[] NormalizeBarIcon(byte[] png)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(png)) return null;
                var px = tex.GetPixels32();
                int w = tex.width, h = tex.height, x0 = w, y0 = h, x1 = -1, y1 = -1;
                long area = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (px[i].a < 128) { px[i] = new Color32(0, 0, 0, 0); continue; }
                        area++;
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
                if (x1 < 0) return null;
                int cw = x1 - x0 + 1, ch = y1 - y0 + 1, longSide = Math.Max(cw, ch);
                float s = AreaTarget / Mathf.Sqrt(area);
                s = Mathf.Min(s, MaxLong * Canvas / longSide);
                if (longSide / (float)Math.Max(1, Math.Min(cw, ch)) < 1.35f) s = Mathf.Min(s, MaxCompact * Canvas / longSide);
                int nw = Mathf.Clamp(Mathf.RoundToInt(cw * s), 1, Canvas), nh = Mathf.Clamp(Mathf.RoundToInt(ch * s), 1, Canvas);
                // box-filter downscale (premultiplied alpha) and the alpha-weighted centroid
                var small = new Color[nw * nh];
                double sumA = 0, sumX = 0, sumY = 0;
                for (int y = 0; y < nh; y++)
                {
                    int sy0 = y0 + (int)((long)y * ch / nh), sy1 = Math.Max(sy0 + 1, y0 + (int)((long)(y + 1) * ch / nh));
                    for (int x = 0; x < nw; x++)
                    {
                        int sx0 = x0 + (int)((long)x * cw / nw), sx1 = Math.Max(sx0 + 1, x0 + (int)((long)(x + 1) * cw / nw));
                        float r = 0, g = 0, b = 0, a = 0;
                        int n = 0;
                        for (int yy = sy0; yy < sy1; yy++)
                            for (int xx = sx0; xx < sx1; xx++)
                            {
                                var c = px[yy * w + xx];
                                float al = c.a / 255f;
                                r += c.r / 255f * al; g += c.g / 255f * al; b += c.b / 255f * al; a += al; n++;
                            }
                        small[y * nw + x] = a > 0 ? new Color(r / a, g / a, b / a, a / n) : new Color(0, 0, 0, 0);
                        double aa = a / n;
                        sumA += aa; sumX += aa * (x + 0.5); sumY += aa * (y + 0.5);
                    }
                }
                if (sumA <= 0) return null;
                int ox = Mathf.Clamp(Mathf.RoundToInt((float)(Canvas / 2.0 - sumX / sumA)), 0, Canvas - nw);
                int oy = Mathf.Clamp(Mathf.RoundToInt((float)(Canvas / 2.0 - sumY / sumA)), 0, Canvas - nh);
                var canvas = new Color[Canvas * Canvas];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                        canvas[(y + oy) * Canvas + x + ox] = small[y * nw + x];
                var outTex = new Texture2D(Canvas, Canvas, TextureFormat.RGBA32, false);
                try
                {
                    outTex.SetPixels(canvas);
                    outTex.Apply();
                    return outTex.EncodeToPNG();
                }
                finally { UnityEngine.Object.DestroyImmediate(outTex); }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
