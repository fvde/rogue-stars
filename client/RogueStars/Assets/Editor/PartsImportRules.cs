using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// The owner's parts v2 item icons (2026-11-29): <c>~/AI/assets-incoming/parts-ai/parts/&lt;id&gt;.png</c> (env
    /// <c>ROGUESTARS_PARTS_AI</c> overrides the root), one per part id (<c>c_/r_/e_/l_&lt;slot&gt;_&lt;role&gt;</c>, <c>myth_*</c>) →
    /// <c>Assets/Art/Resources/Art/Parts/&lt;id&gt;.png</c> (<see cref="World.PartArt"/>), part of every <see cref="ArtImporter.Import"/>
    /// run. The files are AI sheet crops fitted to a 512 px canvas: each first loses the detached bits of neighbouring sheet cells
    /// (<see cref="FragmentMask"/>), then is trimmed to its opaque pixels. The source files are never changed.
    /// </summary>
    public static class PartsImportRules
    {
        public const string DestFolder = "Art/Parts/";

        public static string DefaultRoot => Environment.GetEnvironmentVariable("ROGUESTARS_PARTS_AI")
                                            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/parts-ai");

        /// <summary>The import plan: one item per <c>&lt;root&gt;/parts/*.png</c>, cleaned and trimmed.</summary>
        public static List<ArtImportItem> Plan(string root, Func<string, IEnumerable<string>> files) =>
            files(Path.Combine(root, "parts"))
                .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .Select(f =>
                {
                    var id = Path.GetFileNameWithoutExtension(f);
                    return new ArtImportItem { Kind = ArtKind.Slice, Id = "parts/" + id, Source = f, Dest = DestFolder + id + ".png", Trim = true, DropCellFragments = true };
                })
                .ToList();

        // tuned on the 2026-11-29 set (tools/art/parts_cleanup.py is the same rule, for the before / after sheet)
        /// <summary>Width of the band along the content box's edges (the source cell's edges) where cut-off bits sit.</summary>
        public const int Band = 2;
        /// <summary>A neighbour bit is at least this far from the main body (px; legitimate effect bits hug it closer).</summary>
        public const int MinDistance = 10;
        /// <summary>Only bits smaller than this share of the main body are candidates (a second leg would be about half).</summary>
        public const float MaxShare = 0.4f;
        /// <summary>A bit cut by the cell edge has at least this many opaque (alpha ≥ 200) pixels in the edge band.</summary>
        public const int MinCut = 5;
        /// <summary>A crumb (smaller than this share of the main body) only needs to touch the edge band.</summary>
        public const float CrumbShare = 0.005f;

        /// <summary>The PNG without its neighbour-cell bits; the PNG itself when nothing is cleared, null when unreadable.</summary>
        public static byte[] DropCellFragments(byte[] png)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(png)) return null;
                var px = tex.GetPixels32();
                var mask = FragmentMask(px, tex.width, tex.height);
                if (mask == null) return png;
                for (int i = 0; i < px.Length; i++) if (mask[i]) px[i] = new Color32(0, 0, 0, 0);
                tex.SetPixels32(px);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        /// <summary>
        /// Pixels to clear: the 8-connected components (alpha &gt; 8) other than the largest (the main body) that are leftovers of a
        /// neighbouring sheet cell: smaller than <see cref="MaxShare"/> of the main body, at least <see cref="MinDistance"/> px from it,
        /// and cut by the content box's edge (≥ <see cref="MinCut"/> opaque pixels in the <see cref="Band"/>), or a crumb in that band.
        /// Pieces near the body (both legs, mythic sparks and rings) and pieces inside the box are kept. Null when nothing is
        /// cleared. Pure; tested.
        /// </summary>
        public static bool[] FragmentMask(Color32[] px, int w, int h)
        {
            var label = new int[w * h];
            var sizes = new List<int> { 0 };
            var stack = new Stack<int>();
            int n = 0, bx0 = w, by0 = h, bx1 = -1, by1 = -1;
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].a <= 8 || label[i] != 0) continue;
                n++;
                int count = 0;
                label[i] = n;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int c = stack.Pop(), cx = c % w, cy = c / w;
                    count++;
                    if (cx < bx0) bx0 = cx;
                    if (cx > bx1) bx1 = cx;
                    if (cy < by0) by0 = cy;
                    if (cy > by1) by1 = cy;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            int j = ny * w + nx;
                            if (label[j] != 0 || px[j].a <= 8) continue;
                            label[j] = n;
                            stack.Push(j);
                        }
                }
                sizes.Add(count);
            }
            if (n < 2) return null;
            int main = 1;
            for (int k = 2; k <= n; k++) if (sizes[k] > sizes[main]) main = k;

            // chamfer (3-4) distance to the main body, in thirds of a pixel
            var dist = new int[w * h];
            const int far = int.MaxValue / 4;
            for (int i = 0; i < dist.Length; i++) dist[i] = label[i] == main ? 0 : far;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, d = dist[i];
                    if (x > 0) d = Math.Min(d, dist[i - 1] + 3);
                    if (y > 0)
                    {
                        d = Math.Min(d, dist[i - w] + 3);
                        if (x > 0) d = Math.Min(d, dist[i - w - 1] + 4);
                        if (x < w - 1) d = Math.Min(d, dist[i - w + 1] + 4);
                    }
                    dist[i] = d;
                }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x, d = dist[i];
                    if (x < w - 1) d = Math.Min(d, dist[i + 1] + 3);
                    if (y < h - 1)
                    {
                        d = Math.Min(d, dist[i + w] + 3);
                        if (x < w - 1) d = Math.Min(d, dist[i + w + 1] + 4);
                        if (x > 0) d = Math.Min(d, dist[i + w - 1] + 4);
                    }
                    dist[i] = d;
                }

            var minDist = new int[n + 1];
            var cut = new int[n + 1];
            var inBand = new bool[n + 1];
            for (int k = 0; k <= n; k++) minDist[k] = far;
            for (int i = 0; i < label.Length; i++)
            {
                int k = label[i];
                if (k == 0 || k == main) continue;
                if (dist[i] < minDist[k]) minDist[k] = dist[i];
                int x = i % w, y = i / w;
                if (x < bx0 + Band || x > bx1 - Band || y < by0 + Band || y > by1 - Band)
                {
                    inBand[k] = true;
                    if (px[i].a >= 200) cut[k]++;
                }
            }
            var drop = new bool[n + 1];
            bool any = false;
            for (int k = 1; k <= n; k++)
            {
                if (k == main || sizes[k] >= MaxShare * sizes[main] || minDist[k] < MinDistance * 3) continue;
                if (cut[k] >= MinCut || (inBand[k] && sizes[k] < CrumbShare * sizes[main])) { drop[k] = true; any = true; }
            }
            if (!any) return null;
            var mask = new bool[w * h];
            for (int i = 0; i < label.Length; i++) mask[i] = drop[label[i]];
            return mask;
        }
    }
}
