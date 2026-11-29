using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RogueStars.Client.UiKit;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// UI kit v3 (docs/design/ui-kit-v3.md): the owner's six packs in
    /// <c>~/AI/assets-incoming/uikit3/rogue_stars_NN_&lt;pack&gt;_reviewed/sprites/</c> (env <c>ROGUESTARS_UIKIT3</c> overrides the root)
    /// → <c>Assets/Art/Resources/Art/Ui/Kit3/NN_&lt;pack&gt;/&lt;name&gt;.png</c>, part of every <see cref="ArtImporter.Import"/> run. Only
    /// the pieces of <see cref="Kit3Art.Pieces"/> are imported (the skipped composites and broken crops are not in it); each is
    /// trimmed to its opaque pixels (2 px margin), flagged ones first lose the detached bits of neighbouring atlas cells
    /// (<see cref="Isolate"/>). <see cref="ArtImportSettings"/> writes the piece's measured 9-slice border into the sprite.
    /// The source files are never changed.
    /// </summary>
    public static partial class Kit3ImportRules
    {
        public const string Folder = "/Art/Ui/Kit3/";

        public static string DefaultRoot => Environment.GetEnvironmentVariable("ROGUESTARS_UIKIT3")
                                            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/uikit3");

        /// <summary>The pack folder of a pack id ("05_panels") among <paramref name="packDirs"/> ("…/rogue_stars_05_panels_reviewed"), else null.</summary>
        public static string PackDir(IEnumerable<string> packDirs, string pack) =>
            packDirs.FirstOrDefault(d =>
            {
                var n = Path.GetFileName(d);
                return n.Contains("_" + pack + "_") || n.EndsWith("_" + pack, StringComparison.Ordinal);
            });

        /// <summary>The import plan: one item per table piece whose pack folder exists under <paramref name="root"/>.</summary>
        public static List<ArtImportItem> Plan(string root, Func<string, IEnumerable<string>> dirs)
        {
            var items = new List<ArtImportItem>();
            var packDirs = dirs(root).ToList();
            // approved high-res remasters (owner's raster remaster pipeline) replace the atlas-derived file 1:1 under the same name:
            // <RemasterRoot>/<pack dir>/<name>.png, or a flat <RemasterRoot>/<name>.png when the name is unique across the packs
            var names = Kit3Art.Pieces.Select(x => x.Id.Substring(x.Id.IndexOf('/') + 1)).ToList();
            foreach (var p in Kit3Art.Pieces)
            {
                int slash = p.Id.IndexOf('/');
                string pack = p.Id.Substring(0, slash), name = p.Id.Substring(slash + 1);
                var dir = PackDir(packDirs, pack);
                if (dir == null) continue;
                var remaster = RemasterOr(Path.GetFileName(dir), name, names.Count(n => n == name) == 1);
                items.Add(new ArtImportItem
                {
                    Kind = ArtKind.Slice, Id = "kit3/" + p.Id, Source = remaster ?? Path.Combine(dir, "sprites", name + ".png"),
                    // a remaster is a clean standalone render: no neighbouring atlas bits to isolate away
                    Dest = "Art/Ui/Kit3/" + p.Id + ".png", Trim = true, Isolate = remaster == null && p.Isolate,
                    KeyOut = remaster == null ? CheckerKeyOutOf(p.Id) : Kit3KeyOut.None,
                });
            }
            return items;
        }

        /// <summary>Where approved remasters land (env <c>ROGUESTARS_UIKIT3_REMASTER</c> overrides).</summary>
        public static string RemasterRoot => Environment.GetEnvironmentVariable("ROGUESTARS_UIKIT3_REMASTER")
                                             ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/improved/Raster/Runtime/sprites");

        /// <summary>The approved remaster of <paramref name="name"/> if one exists, else null (the atlas-derived original is used).</summary>
        public static string RemasterOr(string packDir, string name, bool uniqueName)
        {
            var perPack = Path.Combine(RemasterRoot, packDir ?? "", name + ".png");
            if (File.Exists(perPack)) return perPack;
            var flat = Path.Combine(RemasterRoot, name + ".png");
            return uniqueName && File.Exists(flat) ? flat : null;
        }

        /// <summary>The kit v3 id ("05_panels/frame_plain") of an asset path under <c>…/Art/Ui/Kit3/</c>, else null.</summary>
        public static string IdOf(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            int i = assetPath.IndexOf(Folder, StringComparison.Ordinal);
            if (i < 0) return null;
            var rest = assetPath.Substring(i + Folder.Length);
            return rest.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? rest.Substring(0, rest.Length - 4) : rest;
        }

        /// <summary>
        /// The 9-slice border of a kit v3 piece for its file of <paramref name="width"/> × <paramref name="height"/> px (left, bottom,
        /// right, top): the measured border scaled from the piece's reference size, so a higher-resolution file at the same path
        /// keeps its slices; zero for whole pieces.
        /// </summary>
        public static Vector4 Border(string id, int width, int height)
        {
            var p = Kit3Art.Piece(id);
            return p == null || p.Mode == Kit3Mode.Whole ? Vector4.zero : p.BorderFor(width, height);
        }

        /// <summary>Small pieces drawn at icon size (mip-mapped like the small icons, capped at 256): the UI icons, status markers, medals, ranks, emblems and shop badges.</summary>
        public static bool IsSmall(string id) =>
            id != null && (id.StartsWith(Kit3Art.Icons, StringComparison.Ordinal)
                           || id.StartsWith(Kit3Art.Banners + "status_", StringComparison.Ordinal) || id.StartsWith(Kit3Art.Banners + "medal_", StringComparison.Ordinal)
                           || id.StartsWith(Kit3Art.Banners + "rank_", StringComparison.Ordinal) || id.StartsWith(Kit3Art.Banners + "emblem_", StringComparison.Ordinal)
                           || id.StartsWith(Kit3Art.Shop + "badge_", StringComparison.Ordinal));

        /// <summary>
        /// The PNG without the detached bits of neighbouring atlas cells (<see cref="IsolateMask"/> cleared to transparent); the
        /// PNG itself when nothing is cleared, null when unreadable.
        /// </summary>
        public static byte[] Isolate(byte[] png)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(png)) return null;
                var px = tex.GetPixels32();
                var mask = IsolateMask(px, tex.width, tex.height);
                if (mask == null) return png;
                for (int i = 0; i < px.Length; i++) if (mask[i]) px[i] = new Color32(0, 0, 0, 0);
                tex.SetPixels32(px);
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        /// <summary>
        /// Pixels to clear: every 8-connected component of alpha &gt; 8 other than the largest that lies less than half inside the
        /// largest one's box. Null when there is nothing to clear. Pure; tested (mirrors tools/art/kit3/borders.py load()).
        /// </summary>
        public static bool[] IsolateMask(Color32[] px, int w, int h)
        {
            var label = new int[w * h];
            var sizes = new List<int> { 0 };
            var boxes = new List<RectInt> { default };
            var stack = new Stack<int>();
            int n = 0;
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].a <= 8 || label[i] != 0) continue;
                n++;
                int count = 0, x0 = w, y0 = h, x1 = -1, y1 = -1;
                label[i] = n;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int c = stack.Pop(), cx = c % w, cy = c / w;
                    count++;
                    if (cx < x0) x0 = cx;
                    if (cx > x1) x1 = cx;
                    if (cy < y0) y0 = cy;
                    if (cy > y1) y1 = cy;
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
                boxes.Add(new RectInt(x0, y0, x1 - x0, y1 - y0));
            }
            if (n < 2) return null;
            int main = 1;
            for (int k = 2; k <= n; k++) if (sizes[k] > sizes[main]) main = k;
            var mb = boxes[main];
            var inside = new int[n + 1];
            for (int i = 0; i < label.Length; i++)
            {
                int k = label[i];
                if (k == 0 || k == main) continue;
                int x = i % w, y = i / w;
                if (x >= mb.xMin && x <= mb.xMax && y >= mb.yMin && y <= mb.yMax) inside[k]++;
            }
            // the main silhouette with its holes filled: everything not reachable from the border (4-connected) through non-main pixels
            var outside = new bool[w * h];
            for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
            for (int y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }
            while (stack.Count > 0)
            {
                int c = stack.Pop(), cx = c % w, cy = c / w;
                if (cx > 0) Seed(cx - 1, cy);
                if (cx < w - 1) Seed(cx + 1, cy);
                if (cy > 0) Seed(cx, cy - 1);
                if (cy < h - 1) Seed(cx, cy + 1);
            }
            void Seed(int x, int y)
            {
                int j = y * w + x;
                if (outside[j] || label[j] == main) return;
                outside[j] = true;
                stack.Push(j);
            }
            // a small bit (< 1 % of the main) with no pixel within 2 px of that silhouette is a neighbour crumb
            var near = new bool[n + 1];
            for (int i = 0; i < label.Length; i++)
            {
                int k = label[i];
                if (k == 0 || k == main || near[k] || sizes[k] * 100 >= sizes[main]) continue;
                int x = i % w, y = i / w;
                for (int dy = -2; dy <= 2 && !near[k]; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h || outside[ny * w + nx]) continue;
                        near[k] = true;
                        break;
                    }
            }
            var drop = new bool[n + 1];
            bool any = false;
            for (int k = 1; k <= n; k++)
            {
                if (k == main) continue;
                bool crumb = sizes[k] * 100 < sizes[main] && !near[k];
                if (inside[k] * 2 < sizes[k] || crumb) { drop[k] = true; any = true; }
            }
            if (!any) return null;
            var mask = new bool[w * h];
            for (int i = 0; i < label.Length; i++) mask[i] = drop[label[i]];
            return mask;
        }
    }
}
