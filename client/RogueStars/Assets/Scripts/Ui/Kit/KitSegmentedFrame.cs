using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>One segment of a frame axis: its length (px of a <see cref="KitSegments.RefSize"/> file) and whether it stretches.</summary>
    public struct KitSeg
    {
        public float Len;
        public bool Stretch;
        public KitSeg(float len, bool stretch) { Len = len; Stretch = stretch; }
    }

    /// <summary>
    /// The segments of one kit v3 frame (docs/design/ui-kit-v3.md "Segmented frames"; measured on the imported file by
    /// tools/art/kit3/segments.py): the y segments top first and, per y segment, its own x segments (a top band with a centred
    /// ornament has connectors left and right of it, the face band only between its side walls). Fixed segments are corners,
    /// ornaments and walls (drawn at one uniform scale, so they keep their pixel aspect); stretch segments are the plain
    /// connectors. <see cref="Face"/> = where content sits clear of the frame (left, bottom, right, top px).
    /// </summary>
    public sealed class KitSegments
    {
        public string Id;
        public Vector2 RefSize;
        public Vector4 Face;
        public KitSeg[] Y;
        public KitSeg[][] X;

        /// <summary>The fixed px of the widest x band (of a <see cref="RefSize"/> file).</summary>
        public float FixedX
        {
            get
            {
                float m = 0;
                foreach (var band in X) m = Mathf.Max(m, KitSegmentedFrame.FixedSum(band));
                return m;
            }
        }

        /// <summary>The fixed px of the y axis (of a <see cref="RefSize"/> file).</summary>
        public float FixedY => KitSegmentedFrame.FixedSum(Y);
    }

    /// <summary>
    /// Draws a kit v3 frame without distorting it (owner 2026-11-29: "you cannot stretch frames; cut the corners and
    /// embellishments and stretch only the generic connectors"): a mesh effect on the frame's Image that replaces its quad by
    /// the frame's segment grid (<see cref="KitSegments"/>): every fixed cell at one uniform scale (<see cref="Multiplier"/>),
    /// only the connector cells stretch, horizontally and vertically. The cells are sub-rects of the one sprite (the UV rects a
    /// Sprite.Create per piece would cut) in one mesh with shared edges, so no seam opens between them; colour, tint and
    /// raycasts stay the Image's. <see cref="Kit3Art.Apply"/> adds it for every piece in <see cref="Table"/>.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    public sealed class KitSegmentedFrame : BaseMeshEffect
    {
        private static KitSegments S(string id, int w, int h, int l, int b, int r, int t, string y, string x)
        {
            var bands = x.Split('|');
            var xs = new KitSeg[bands.Length][];
            for (int i = 0; i < bands.Length; i++) xs[i] = Parse(bands[i]);
            return new KitSegments { Id = id, RefSize = new Vector2(w, h), Face = new Vector4(l, b, r, t), Y = Parse(y), X = xs };
        }

        /// <summary>"120,s300,92": lengths in px, an "s" marks a stretch segment (pure).</summary>
        public static KitSeg[] Parse(string spec)
        {
            var parts = spec.Split(',');
            var o = new KitSeg[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i].Trim();
                bool s = p.StartsWith("s");
                o[i] = new KitSeg(float.Parse(s ? p.Substring(1) : p, CultureInfo.InvariantCulture), s);
            }
            return o;
        }

        /// <summary>Every segmented frame (generated: tools/art/kit3/segments.py → out/segments.cs.txt; sizes of the imported files).</summary>
        public static readonly KitSegments[] Table =
        {
            S("05_panels/frame_gold", 1012, 596, 60, 157, 62, 145, "255,s149,30,s14,148",
                "258,s50,396,s50,258 | 77,s858,77 | 81,s850,81 | 89,s834,89 | 263,s486,263"),
            S("05_panels/frame_portal", 1012, 626, 68, 142, 73, 149, "278,s149,199",
                "126,s30,700,s30,126 | 88,s836,88 | 269,s44,9,s26,132,s52,132,s26,9,s44,269"),
            S("05_panels/frame_blue", 1012, 560, 64, 90, 67, 75, "221,s32,9,s81,217",
                "311,s390,311 | 82,s848,82 | 82,s848,82 | 82,s848,82 | 282,s448,282"),
            S("05_panels/frame_plain", 1012, 546, 70, 75, 70, 72, "169,s204,173",
                "178,s656,178 | 85,s842,85 | 201,s610,201"),
            S("05_panels/frame_octagonal", 1012, 733, 87, 92, 87, 78, "201,s325,207",
                "217,s578,217 | 102,s808,102 | 241,s530,241"),
            S("05_panels/modal_standard", 1012, 594, 50, 64, 47, 80, "141,s24,54,s217,158",
                "184,s70,242,s20,242,s70,184 | 65,s882,65 | 65,s882,65 | 65,s882,65 | 87,s25,180,s155,36,s46,36,s155,180,s25,87"),
            S("05_panels/modal_premium", 1012, 625, 57, 140, 61, 150, "254,s213,158",
                "191,s48,534,s48,191 | 76,s860,76 | 197,s38,133,s276,133,s38,197"),
            S("05_panels/modal_warning", 1012, 671, 56, 73, 53, 174, "205,s20,61,s29,26,s144,186",
                "225,s27,53,s28,346,s28,53,s27,225 | 71,s870,71 | 71,s870,71 | 71,s870,71 | 71,s870,71 | 71,s870,71 | 204,s27,134,s32,82,s54,82,s32,134,s27,204"),
            S("05_panels/modal_reward", 1012, 787, 275, 275, 290, 257, "316,s18,25,s118,26,s48,236",
                "150,s21,670,s21,150 | 64,s884,64 | 65,s882,65 | 65,s208,17,s432,17,s208,65 | 62,s222,58,s25,50,s178,50,s25,58,s222,62 | 70,s90,58,s31,19,s38,21,s35,87,s114,87,s35,21,s38,19,s31,58,s90,70 | 484,s44,484"),
            S("02_shop/product_frame_gray", 1015, 1353, 117, 182, 118, 175, "368,s44,624,s58,259",
                "471,s73,471 | 133,s749,133 | 133,s749,133 | 31,s36,66,s749,66,s36,31 | 196,s25,107,s65,27,s32,18,s30,15,s30,18,s32,27,s65,107,s25,196"),
            S("02_shop/product_frame_green", 1013, 1356, 116, 182, 118, 177, "375,s39,618,s51,273",
                "307,s132,135,s132,307 | 133,s747,133 | 133,s747,133 | 30,s35,68,s747,68,s35,30 | 322,s65,239,s65,322"),
            S("02_shop/product_frame_blue", 960, 1280, 118, 169, 132, 167, "347,s44,78,s33,329,s35,109,s58,247",
                "440,s80,440 | 147,s666,147 | 147,s666,147 | 147,s666,147 | 147,s666,147 | 147,s666,147 | 147,s666,147 | 30,s33,70,s694,70,s33,30 | 307,s66,214,s66,307"),
            S("02_shop/product_frame_purple", 1014, 1354, 116, 179, 117, 181, "374,s41,618,s54,267",
                "330,s63,228,s63,330 | 132,s750,132 | 132,s750,132 | 30,s37,65,s750,65,s37,30 | 325,s38,288,s38,325"),
            S("02_shop/product_frame_gold", 1016, 1358, 116, 182, 116, 176, "373,s41,86,s35,823",
                "307,s127,148,s127,307 | 131,s754,131 | 131,s754,131 | 131,s754,131 | 323,s67,236,s67,323"),
        };

        private static Dictionary<string, KitSegments> _byId;

        /// <summary>The segments of frame <paramref name="id"/>, else null (the piece is drawn as before).</summary>
        public static KitSegments Of(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, KitSegments>();
                foreach (var s in Table) _byId[s.Id] = s;
            }
            return id != null && _byId.TryGetValue(id, out var g) ? g : null;
        }

        public static float FixedSum(KitSeg[] segs)
        {
            float f = 0;
            foreach (var s in segs) if (!s.Stretch) f += s.Len;
            return f;
        }

        /// <summary>
        /// The file px per rect unit: the piece's native scale (<see cref="Kit3Piece.ScaleFor"/>: 1 atlas px = 1.3 board px, so an
        /// ornament is the same size on a card and on a dialog; the old FitWidth rule scaled ornaments with the rect's width),
        /// raised until the fixed segments of every band fit the rect in both axes. One value for both axes, so no cell is ever
        /// squashed (pure).
        /// </summary>
        public static float Multiplier(Kit3Piece p, KitSegments g, Vector2 spriteSize, Vector2 rect)
        {
            if (g == null || rect.x <= 0.5f || rect.y <= 0.5f) return 1;
            float kx = g.RefSize.x > 0 ? spriteSize.x / g.RefSize.x : 1, ky = g.RefSize.y > 0 ? spriteSize.y / g.RefSize.y : 1;
            float m = p != null ? p.ScaleFor(spriteSize.x) : 1;
            m = Mathf.Max(m, g.FixedX * kx / rect.x, g.FixedY * ky / rect.y);
            return Mathf.Max(0.01f, m);
        }

        /// <summary>
        /// The edges (n + 1, from 0 to <paramref name="size"/>) of <paramref name="segs"/> along an axis of <paramref name="size"/>
        /// units: a fixed segment is its px · <paramref name="k"/> (file px per table px) / <paramref name="m"/>, the stretch
        /// segments share the rest by their length (a centred ornament stays centred). An axis without a stretch segment scales
        /// whole (the generator gives every band at least one) (pure).
        /// </summary>
        public static float[] Layout(KitSeg[] segs, float k, float size, float m)
        {
            var e = new float[segs.Length + 1];
            float fixedU = FixedSum(segs) * k / m, st = 0, all = 0;
            foreach (var s in segs) { if (s.Stretch) st += s.Len; all += s.Len; }
            float free = Mathf.Max(0, size - fixedU);
            float x = 0;
            for (int i = 0; i < segs.Length; i++)
            {
                var s = segs[i];
                e[i] = x;
                x += st > 0 ? (s.Stretch ? free * s.Len / st : s.Len * k / m) : size * s.Len / all;
            }
            e[segs.Length] = st > 0 && fixedU <= size ? size : x; // the frame closes exactly on the rect (no float drift)
            return e;
        }

        /// <summary>The face insets (left, bottom, right, top) in rect units of a segmented frame image (zero for any other image).</summary>
        public static Vector4 Insets(Image img)
        {
            var s = img != null ? img.overrideSprite : null;
            var p = Kit3Art.PieceOf(s);
            var g = p != null ? Of(p.Id) : null;
            if (g == null) return Vector4.zero;
            float m = Multiplier(p, g, s.rect.size, img.rectTransform.rect.size);
            float kx = s.rect.width / g.RefSize.x, ky = s.rect.height / g.RefSize.y;
            return new Vector4(g.Face.x * kx / m, g.Face.y * ky / m, g.Face.z * kx / m, g.Face.w * ky / m);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            var img = graphic as Image;
            var sprite = img != null ? img.overrideSprite : null;
            var piece = Kit3Art.PieceOf(sprite);
            var g = piece != null ? Of(piece.Id) : null;
            if (g == null) return;
            var r = img.GetPixelAdjustedRect();
            if (r.width <= 0.5f || r.height <= 0.5f) return;
            Vector2 size = sprite.rect.size;
            float m = Multiplier(piece, g, size, r.size);
            float kx = size.x / g.RefSize.x, ky = size.y / g.RefSize.y;
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            Color32 col = img.color;
            vh.Clear();
            var ey = Layout(g.Y, ky, r.height, m);
            float sy = 0; // table px from the top
            for (int j = 0; j < g.Y.Length; j++)
            {
                float sy1 = sy + g.Y[j].Len;
                var band = g.X[Mathf.Min(j, g.X.Length - 1)];
                var ex = Layout(band, kx, r.width, m);
                float yTop = r.yMax - ey[j], yBottom = r.yMax - ey[j + 1];
                float vTop = Mathf.Lerp(uv.w, uv.y, sy / g.RefSize.y), vBottom = Mathf.Lerp(uv.w, uv.y, sy1 / g.RefSize.y);
                float sx = 0;
                for (int i = 0; i < band.Length; i++)
                {
                    float sx1 = sx + band[i].Len;
                    float x0 = r.xMin + ex[i], x1 = r.xMin + ex[i + 1];
                    if (x1 > x0 && yTop > yBottom)
                    {
                        float u0 = Mathf.Lerp(uv.x, uv.z, sx / g.RefSize.x), u1 = Mathf.Lerp(uv.x, uv.z, sx1 / g.RefSize.x);
                        int n = vh.currentVertCount;
                        vh.AddVert(new Vector3(x0, yBottom), col, new Vector2(u0, vBottom));
                        vh.AddVert(new Vector3(x0, yTop), col, new Vector2(u0, vTop));
                        vh.AddVert(new Vector3(x1, yTop), col, new Vector2(u1, vTop));
                        vh.AddVert(new Vector3(x1, yBottom), col, new Vector2(u1, vBottom));
                        vh.AddTriangle(n, n + 1, n + 2);
                        vh.AddTriangle(n + 2, n + 3, n);
                    }
                    sx = sx1;
                }
                sy = sy1;
            }
        }
    }
}
