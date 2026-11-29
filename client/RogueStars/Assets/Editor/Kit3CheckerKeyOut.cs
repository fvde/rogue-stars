using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// How a kit v3 piece with a baked checkerboard is keyed (docs/design/ui-kit-v3.md "Checkerboard key-out"): <see cref="Halo"/>
    /// = a glow (auras, bursts, claim / time effects): the checker regions and a band along the outer edge; <see cref="Beam"/>
    /// = a pedestal: like Halo, plus everything above the base becomes a soft light column.
    /// </summary>
    public enum Kit3KeyOut { None, Halo, Beam }

    public static partial class Kit3ImportRules
    {
        /// <summary>
        /// The pieces whose "transparent" light has an opaque grey / white checkerboard baked in (asset plan 2026-11-29: 04 auras,
        /// pedestal beams, 04 bursts, claim_effect, time_effect). Only these are keyed; the source files are never changed.
        /// </summary>
        public static readonly Dictionary<string, Kit3KeyOut> CheckerKeyOut = Build();

        private static Dictionary<string, Kit3KeyOut> Build()
        {
            var d = new Dictionary<string, Kit3KeyOut>();
            foreach (var t in new[] { "common", "uncommon", "rare", "epic", "legendary", "mythic" })
            {
                d["04_rewards/aura_" + t] = Kit3KeyOut.Halo;
                d["04_rewards/pedestal_" + t] = Kit3KeyOut.Beam;
            }
            foreach (var n in new[] { "burst_blue", "burst_purple", "burst_gold", "claim_effect", "time_effect" }) d["04_rewards/" + n] = Kit3KeyOut.Halo;
            return d;
        }

        public static Kit3KeyOut CheckerKeyOutOf(string id) => id != null && CheckerKeyOut.TryGetValue(id, out var k) ? k : Kit3KeyOut.None;

        /// <summary>The PNG with its baked checkerboard keyed out (<see cref="KeyOutPixels"/>); null when unreadable.</summary>
        public static byte[] KeyOutChecker(byte[] png, Kit3KeyOut mode)
        {
            if (mode == Kit3KeyOut.None) return png;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(png)) return null;
                tex.SetPixels32(KeyOutPixels(tex.GetPixels32(), tex.width, tex.height, mode));
                tex.Apply();
                return tex.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        // tuning, in px of a 512 px piece (scaled with the file)
        private const float Bg = 250f, Opaque = 0.4f, Floor = 0.05f, EdgeBand = 48, CheckerBand = 16, Window = 24, Smooth = 12, BeamFade = 6, BeamGlow = 0.6f;

        /// <summary>
        /// Key out a baked checkerboard (pure; tested). <paramref name="px"/> is bottom-up (Unity's GetPixels32). The checker is two
        /// near-white neutral tones (≈ 242 / 253): a pixel is in it when a window of one cell around it holds both tones and few
        /// in-between values (a smooth white glow core has the in-between values, so it stays). The keyed zone (the checker
        /// regions, a band along the outer edge, for <see cref="Kit3KeyOut.Beam"/> everything above the base) is un-blended from
        /// the light background: alpha from how far a pixel is from white (opaque from <see cref="Opaque"/> on), the colour
        /// pushed back to the glow's own; then the pale part is smoothed over one checker cell so no pattern is left. Pixels
        /// outside the zone (the crate, the clock face, the burst core, the base metal) are unchanged.
        /// </summary>
        public static Color32[] KeyOutPixels(Color32[] px, int w, int h, Kit3KeyOut mode)
        {
            int n = w * h;
            var output = (Color32[])px.Clone();
            if (mode == Kit3KeyOut.None || n == 0) return output;
            float s = Math.Max(w, h) / 512f;
            var r = new float[n]; var g = new float[n]; var b = new float[n]; var al = new float[n];
            var dark = new float[n]; var light = new float[n]; var mid = new float[n];
            var pale = new bool[n];
            var dist = new float[n]; // how far from the light background: 0 white … 1 black
            for (int i = 0; i < n; i++)
            {
                var c = px[i];
                r[i] = c.r; g[i] = c.g; b[i] = c.b; al[i] = c.a;
                float mn = Math.Min(c.r, Math.Min(c.g, c.b)), mx = Math.Max(c.r, Math.Max(c.g, c.b)), lum = (c.r + c.g + c.b) / 3f;
                pale[i] = c.a > 200 && mn >= 228 && mx - mn <= 16;
                if (pale[i])
                {
                    if (lum < 246) dark[i] = 1;
                    else if (lum >= 250) light[i] = 1;
                    else mid[i] = 1;
                }
                dist[i] = Math.Max(0, (Bg - mn) / Bg);
            }
            int win = Math.Max(1, (int)(Window * s));
            var fd = Box(dark, w, h, win); var fl = Box(light, w, h, win); var fm = Box(mid, w, h, win);
            var checker = new bool[n];
            bool anyChecker = false;
            for (int i = 0; i < n; i++)
            {
                float both = Math.Min(fd[i], fl[i]);
                checker[i] = pale[i] && both >= 0.15f && fm[i] < both;
                anyChecker |= checker[i];
            }
            // the exterior: transparent pixels reachable from the border
            var ext = new bool[n];
            var stack = new Stack<int>();
            void Seed(int x, int y) { int j = y * w + x; if (!ext[j] && px[j].a <= 8) { ext[j] = true; stack.Push(j); } }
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
            var de = Distance(ext, w, h);
            var dc = anyChecker ? Distance(checker, w, h) : null;
            var weight = new float[n];
            for (int i = 0; i < n; i++)
            {
                float e = Mathf.Clamp01(1 - (de[i] - 1) / (EdgeBand * s));
                float k = dc != null ? Mathf.Clamp01(1 - dc[i] / (CheckerBand * s)) : 0;
                weight[i] = Math.Max(e, k);
            }
            // keyed alpha (0..1) and colour
            var ka = new float[n];
            var kr = new float[n]; var kg = new float[n]; var kb = new float[n];
            for (int i = 0; i < n; i++)
            {
                float d = dist[i], f = Mathf.Clamp01(d / Opaque);
                ka[i] = Mathf.Clamp01((f - Floor) / (1 - Floor));
                float at = Math.Max(d, 1e-3f);
                kr[i] = Mathf.Lerp(Mathf.Clamp(Bg + (r[i] - Bg) / at, 0, 255), r[i], f);
                kg[i] = Mathf.Lerp(Mathf.Clamp(Bg + (g[i] - Bg) / at, 0, 255), g[i], f);
                kb[i] = Mathf.Lerp(Mathf.Clamp(Bg + (b[i] - Bg) / at, 0, 255), b[i], f);
            }
            if (mode == Kit3KeyOut.Beam)
            {
                // the base: the first row from the top where the dark / saturated base pixels reach half their widest row
                var count = new int[h];
                int most = 0, topOpaque = -1;
                for (int t = 0; t < h; t++)
                {
                    int y = h - 1 - t;
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (px[i].a > 200 && dist[i] > 0.55f) count[t]++;
                        if (topOpaque < 0 && px[i].a > 8) topOpaque = t;
                    }
                    most = Math.Max(most, count[t]);
                }
                int top = 0;
                while (top < h - 1 && count[top] < 0.5f * most) top++;
                float span = Math.Max(1, top - Math.Max(0, topOpaque));
                for (int t = 0; t < h; t++)
                {
                    float wb = Mathf.Clamp01((top - t) / (BeamFade * s));
                    if (wb <= 0) continue;
                    float glow = BeamGlow * Mathf.Clamp01(1 - (top - t) / span);
                    int y = h - 1 - t;
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        ka[i] = Mathf.Lerp(ka[i], Math.Max(glow, ka[i]), wb);
                        kr[i] = Mathf.Lerp(kr[i], r[i], wb); kg[i] = Mathf.Lerp(kg[i], g[i], wb); kb[i] = Mathf.Lerp(kb[i], b[i], wb);
                        weight[i] = Math.Max(weight[i], wb);
                    }
                }
            }
            // blend by the zone weight, premultiplied
            var pa = new float[n]; var pr = new float[n]; var pg = new float[n]; var pb = new float[n];
            for (int i = 0; i < n; i++)
            {
                float wt = weight[i];
                float a = (al[i] * (1 - wt) + al[i] * ka[i] * wt) / 255f;
                pa[i] = a;
                pr[i] = (r[i] * (1 - wt) + kr[i] * wt) * a;
                pg[i] = (g[i] * (1 - wt) + kg[i] * wt) * a;
                pb[i] = (b[i] * (1 - wt) + kb[i] * wt) * a;
            }
            // smooth the pale keyed pixels over one checker cell
            int sm = Math.Max(1, (int)(Smooth * s));
            var ba = Box(pa, w, h, sm); var br = Box(pr, w, h, sm); var bg = Box(pg, w, h, sm); var bb = Box(pb, w, h, sm);
            for (int i = 0; i < n; i++)
            {
                float ws = Mathf.Clamp01(weight[i] * (1 - Mathf.Clamp01(dist[i] / Opaque)) * 2);
                float a = Mathf.Lerp(pa[i], ba[i], ws);
                if (a * 255 < 1) { output[i] = new Color32(0, 0, 0, 0); continue; }
                float cr = Mathf.Lerp(pr[i], br[i], ws) / a, cg = Mathf.Lerp(pg[i], bg[i], ws) / a, cb = Mathf.Lerp(pb[i], bb[i], ws) / a;
                output[i] = new Color32(To8(cr), To8(cg), To8(cb), To8(a * 255));
            }
            return output;
        }

        private static byte To8(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);

        /// <summary>Mean over a (2r+1)² window, edges clamped (separable running sums).</summary>
        public static float[] Box(float[] src, int w, int h, int r)
        {
            var tmp = new float[src.Length];
            var dst = new float[src.Length];
            float k = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float sum = 0;
                for (int dx = -r; dx <= r; dx++) sum += src[row + Mathf.Clamp(dx, 0, w - 1)];
                for (int x = 0; x < w; x++)
                {
                    tmp[row + x] = sum * k;
                    sum += src[row + Math.Min(x + r + 1, w - 1)] - src[row + Math.Max(x - r, 0)];
                }
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0;
                for (int dy = -r; dy <= r; dy++) sum += tmp[Mathf.Clamp(dy, 0, h - 1) * w + x];
                for (int y = 0; y < h; y++)
                {
                    dst[y * w + x] = sum * k;
                    sum += tmp[Math.Min(y + r + 1, h - 1) * w + x] - tmp[Math.Max(y - r, 0) * w + x];
                }
            }
            return dst;
        }

        /// <summary>Distance (px, chamfer 1 / √2) of every pixel to the nearest set pixel of <paramref name="mask"/>; 0 on it.</summary>
        public static float[] Distance(bool[] mask, int w, int h)
        {
            const float D1 = 1f, D2 = 1.41421356f;
            var d = new float[w * h];
            for (int i = 0; i < d.Length; i++) d[i] = mask[i] ? 0 : 1e9f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float v = d[i];
                    if (x > 0) v = Math.Min(v, d[i - 1] + D1);
                    if (y > 0)
                    {
                        v = Math.Min(v, d[i - w] + D1);
                        if (x > 0) v = Math.Min(v, d[i - w - 1] + D2);
                        if (x < w - 1) v = Math.Min(v, d[i - w + 1] + D2);
                    }
                    d[i] = v;
                }
            for (int y = h - 1; y >= 0; y--)
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    float v = d[i];
                    if (x < w - 1) v = Math.Min(v, d[i + 1] + D1);
                    if (y < h - 1)
                    {
                        v = Math.Min(v, d[i + w] + D1);
                        if (x < w - 1) v = Math.Min(v, d[i + w + 1] + D2);
                        if (x > 0) v = Math.Min(v, d[i + w - 1] + D2);
                    }
                    d[i] = v;
                }
            return d;
        }
    }
}
