using System.Collections.Generic;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.World
{
    /// <summary>
    /// Art of the parts v2 items (docs/art/parts-v2-icons.md): one icon per part, keyed by the part's game id
    /// (<c>c_head_guard</c> … <c>l_arm_fury</c>, <c>myth_*</c>; a Mythic's awakened form uses its id too), under
    /// <c>Resources/Art/Parts/&lt;id&gt;</c>. Until an icon exists the tile shows the slot glyph (<see cref="SlotGlyph"/>) in the
    /// role / synergy colour. The slot glyphs are the kit's <c>slot_glyph_&lt;slot&gt;</c> sprites, else drawn here (white
    /// silhouettes with a navy outline, tinted by the caller).
    /// </summary>
    public static class PartArt
    {
        public const string Folder = "Art/Parts";

        /// <summary>The icon key of a part def: its game id (one icon per part).</summary>
        public static string IconKey(PartDef def) => def?.Id;

        /// <summary>Lower-case slot word of a kind (head, body, tail, legs, arm).</summary>
        public static string SlotKey(PartKind k) => k.ToString().ToLowerInvariant();

        /// <summary>The item icon of a part def, or null while no art exists (callers draw the glyph fallback).</summary>
        public static Sprite Icon(PartDef def)
        {
            return Icon(IconKey(def));
        }

        /// <summary>The item icon of a part id (reveal cards, reward rows), or null while no art exists (or for a random part, "*").</summary>
        public static Sprite Icon(string partId) =>
            string.IsNullOrEmpty(partId) || partId == "*" ? null : ArtCatalog.Load(Folder + "/" + partId);

        /// <summary>The visible share of its square every part icon is scaled towards (the median of the art), so slim and blocky icons read the same size.</summary>
        public const float TargetCover = 0.52f;
        /// <summary>How far an icon may grow / shrink from its fitted size to reach <see cref="TargetCover"/>.</summary>
        public const float MinScale = 0.84f, MaxScale = 1.06f;
        /// <summary>How much of the shift is towards the art's centre of mass (the rest: its bounding box centre, i.e. none: the art is trimmed).</summary>
        public const float MassWeight = 0.75f;
        /// <summary>The largest shift (share of the box) a centring may apply.</summary>
        public const float MaxShift = 0.1f;

        /// <summary>
        /// Where a part icon sits in a square box (fractions of the box, y up): aspect-fitted, scaled towards
        /// <see cref="TargetCover"/>, and shifted so its visible centre of mass (<see cref="PartIconMetrics"/>) lands on the box
        /// centre (owner review 2026-11-29: "Part assets not correctly centered"). <paramref name="aspect"/> = width / height of
        /// the art; no metric: the plain centred fit (pure).
        /// </summary>
        public static Rect IconFrame(float aspect, PartIconMetric? metric, float fill = 1f)
        {
            float s = fill;
            float dx = 0, dy = 0;
            if (metric.HasValue && aspect > 0)
            {
                var m = metric.Value;
                s *= Mathf.Clamp(Mathf.Sqrt(TargetCover / Mathf.Max(0.05f, m.Cover)), MinScale, MaxScale);
                float dw = aspect >= 1 ? s : s * aspect, dh = aspect >= 1 ? s / aspect : s;
                dx = Mathf.Clamp(-(m.CentreX - 0.5f) * MassWeight * dw, -MaxShift, MaxShift);
                dy = Mathf.Clamp(-(m.CentreY - 0.5f) * MassWeight * dh, -MaxShift, MaxShift);
            }
            return new Rect(0.5f + dx - s / 2, 0.5f + dy - s / 2, s, s);
        }

        /// <summary>The measured metric of a part icon (by part id), or null (no art / not measured).</summary>
        public static PartIconMetric? Metric(string partId) =>
            partId != null && PartIconMetrics.ById.TryGetValue(partId, out var m) ? m : (PartIconMetric?)null;

        /// <summary>The frame of a part icon sprite (<see cref="IconFrame"/>) for the part <paramref name="partId"/>.</summary>
        public static Rect IconFrame(Sprite sprite, string partId, float fill = 1f) =>
            IconFrame(sprite != null && sprite.rect.height > 0 ? sprite.rect.width / sprite.rect.height : 1f, Metric(partId), fill);

        /// <summary>
        /// The drawn rect of a part icon in a square box at (<paramref name="x"/>, <paramref name="y"/>) of side
        /// <paramref name="side"/>, board px (top-left origin, y down): <see cref="IconFrame"/> fitted to the art's aspect, so
        /// the rect is exactly the art and its pivot does not matter (Unity's preserveAspect aligns the art to the pivot).
        /// </summary>
        public static Rect IconRect(Sprite sprite, string partId, float x, float y, float side, float fill = 1f)
        {
            float aspect = sprite != null && sprite.rect.height > 0 ? sprite.rect.width / sprite.rect.height : 1f;
            var f = IconFrame(aspect, Metric(partId), fill);
            float w = f.width * side, h = f.height * side;
            float dw = aspect >= 1 ? w : w * aspect, dh = aspect >= 1 ? h / aspect : h;
            float cx = x + f.center.x * side, cy = y + (1 - f.center.y) * side;
            return new Rect(cx - dw / 2, cy - dh / 2, dw, dh);
        }

        /// <summary>
        /// Centre a part icon image by its visible art inside the anchor box it was given (e.g. stretched over its slot): its
        /// anchors become <see cref="IconFrame"/> of that box, the offsets (padding) stay.
        /// </summary>
        public static void CentreIn(Image img, string partId, float fill = 1f)
        {
            if (img == null || img.sprite == null) return;
            var f = IconFrame(img.sprite, partId, fill);
            var rt = img.rectTransform;
            Vector2 a = rt.anchorMin, b = rt.anchorMax;
            rt.anchorMin = new Vector2(Mathf.LerpUnclamped(a.x, b.x, f.xMin), Mathf.LerpUnclamped(a.y, b.y, f.yMin));
            rt.anchorMax = new Vector2(Mathf.LerpUnclamped(a.x, b.x, f.xMax), Mathf.LerpUnclamped(a.y, b.y, f.yMax));
            rt.pivot = new Vector2(0.5f, 0.5f); // preserveAspect aligns the art to the pivot: centre it
            img.preserveAspect = true;
        }

        /// <summary>Colour of the fallback glyph: the role colour (docs/art/parts-v2-icons.md) or a Mythic's synergy colour.</summary>
        public static Color GlyphColor(PartDef def)
        {
            if (def == null) return Color.white;
            if (def.IsMythic)
            {
                switch ((def.Synergy ?? "").ToLowerInvariant())
                {
                    case "fire": return Theme.Hex(0xFFB066);
                    case "ice": return Theme.Hex(0xBFEFFF);
                    case "lightning": return Theme.Hex(0xFFF07A);
                    case "radiation": return Theme.Hex(0xC8FF6A);
                    case "bleed": return Theme.Hex(0xFF9A9A);
                    case "combo": return Theme.Hex(0xE0B8FF);
                    case "counter": return Theme.Hex(0xE6E6EE);
                    case "alien": return Theme.Hex(0x9AF5E6);
                    case "time": return Theme.Hex(0xFFB3F0);
                    default: return Theme.Hex(0xFFE7A0);
                }
            }
            switch (def.Role)
            {
                case PartRole.Guard: return Theme.Hex(0xA9C8F0);
                case PartRole.Strike: return Theme.Hex(0xFFB08A);
                case PartRole.Swift: return Theme.Hex(0x9AF0E0);
                case PartRole.Keen: return Theme.Hex(0xFFE98A);
                case PartRole.Mend: return Theme.Hex(0xC4F5B0);
                case PartRole.Fury: return Theme.Hex(0xE7A6E0);
                default: return Color.white;
            }
        }

        /// <summary>Short rank of a part rarity (0–10): C, R, E, L, M, M+1, M+2, S, S+1, S+2, SS.</summary>
        public static string Rank(int partRarity)
        {
            switch (partRarity)
            {
                case 0: return "C";
                case 1: return "R";
                case 2: return "E";
                case 3: return "L";
                case 4: return "M";
                case 5: return "M+1";
                case 6: return "M+2";
                case 7: return "S";
                case 8: return "S+1";
                case 9: return "S+2";
                default: return partRarity >= 10 ? "SS" : "C";
            }
        }

        /// <summary>The rank as tile text: the letter big, a "+n" step smaller ("M<size=..>+1</size>").</summary>
        public static string RankRich(int partRarity, int bigSize)
        {
            var r = Rank(partRarity);
            int plus = r.IndexOf('+');
            return plus < 0 ? r : r.Substring(0, plus) + "<size=" + Mathf.RoundToInt(bigSize * 0.55f) + ">" + r.Substring(plus) + "</size>";
        }

        private static readonly Dictionary<PartKind, Sprite> Glyphs = new Dictionary<PartKind, Sprite>();

        /// <summary>The kit id of a slot's glyph art (<c>slot_glyph_head</c> …; no arm art yet: the arm stays code-drawn).</summary>
        public static string SlotGlyphId(PartKind kind) => "slot_glyph_" + SlotKey(kind);

        /// <summary>
        /// The white slot glyph: the kit's navy <c>slot_glyph_&lt;slot&gt;</c> art whitened (<see cref="KitArt.White"/>, so callers
        /// tint it like the drawn one), else drawn (the arm; or no graphics device to whiten on).
        /// </summary>
        public static Sprite SlotGlyph(PartKind kind)
        {
            var kit = KitArt.White(KitArt.Get(SlotGlyphId(kind)));
            if (kit != null) return kit;
            if (Glyphs.TryGetValue(kind, out var s) && s != null) return s;
            s = DrawGlyph(kind);
            Glyphs[kind] = s;
            return s;
        }

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        /// <summary>A 128 px white silhouette of the slot with a navy outline (y up).</summary>
        private static Sprite DrawGlyph(PartKind kind)
        {
            const int n = 128;
            var p = new IsoPaint(n, n);
            var ink = KitV2.Ink;
            var w = Color.white;
            var shade = new Color(0.82f, 0.84f, 0.9f, 1);
            switch (kind)
            {
                case PartKind.Head:
                {
                    // a helm: dome, brim and a visor slit
                    var dome = new List<Vector2>();
                    for (int i = 0; i <= 16; i++) { float a = Mathf.PI * i / 16f; dome.Add(V(64 + Mathf.Cos(a) * 46, 52 + Mathf.Sin(a) * 52)); }
                    dome.Add(V(18, 30)); dome.Add(V(110, 30));
                    dome.Reverse();
                    p.Shape(dome, w, ink, 7);
                    p.Shape(IsoPaint.RoundRect(30, 46, 68, 18, 8), ink, ink, 2);
                    p.Line(V(64, 100), V(64, 116), 9, ink);
                    break;
                }
                case PartKind.Body:
                {
                    // a chest plate with shoulder pads
                    p.Shape(new[] { V(30, 104), V(98, 104), V(110, 78), V(96, 70), V(92, 30), V(64, 12), V(36, 30), V(32, 70), V(18, 78) }, w, ink, 7);
                    p.Line(V(64, 88), V(64, 24), 6, shade);
                    p.Shape(IsoPaint.RoundRect(46, 56, 36, 22, 8), shade, ink, 4);
                    break;
                }
                case PartKind.Tail:
                {
                    // a segmented tail curling up to a spike
                    var pts = new[] { V(24, 30), V(48, 22), V(72, 28), V(92, 46), V(100, 70) };
                    float[] r = { 17, 16, 15, 13, 11 };
                    for (int i = 0; i < pts.Length; i++) p.Blob(pts[i].x, pts[i].y, r[i], r[i], i % 2 == 0 ? w : shade, ink, 6);
                    p.Shape(new[] { V(92, 78), V(110, 78), V(106, 116) }, w, ink, 6);
                    break;
                }
                case PartKind.Legs:
                {
                    // a pair of boots
                    for (int i = 0; i < 2; i++)
                    {
                        float x = i == 0 ? 18 : 68;
                        p.Shape(IsoPaint.RoundRect(x + 8, 40, 26, 66, 8), w, ink, 6);
                        p.Shape(IsoPaint.RoundRect(x, 16, 44, 30, 10), shade, ink, 6);
                    }
                    break;
                }
                default:
                {
                    // a weapon arm: socket, forearm and a fist
                    p.Shape(IsoPaint.RoundRect(14, 16, 34, 40, 10), shade, ink, 6);
                    p.Shape(new[] { V(36, 34), V(54, 22), V(96, 76), V(78, 90) }, w, ink, 7);
                    p.Blob(94, 92, 22, 22, w, ink, 7);
                    p.Line(V(84, 100), V(104, 82), 5, shade);
                    break;
                }
            }
            return p.ToSprite("rs_slot_glyph_" + SlotKey(kind), V(n / 2f, n / 2f));
        }
    }
}
