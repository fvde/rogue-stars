using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The layout rules every kit piece shares (owner, 2026-11-28: "labels spill over icons", "bar icons aren't centred",
    /// "badges spill into the neighbours"), each a single builder so no screen nudges per element:
    /// <list type="bullet">
    /// <item><see cref="IconLabel"/>: an icon over its label as one group, <see cref="IconLabelGap"/> apart, centred in its cell (equal padding on every side).</item>
    /// <item><see cref="BarIcon"/>: the one icon slot of every bar / pill (68 % of its height, centred on the left end cap).</item>
    /// <item><see cref="Badge"/>: THE "something to do here" marker, a red "!", <see cref="BadgeSize"/>, inside its owner's top-right corner.</item>
    /// </list>
    /// docs/design/ui-kit-v2.md "Layout rules".
    /// </summary>
    public static partial class KitV2
    {
        // ---- icon over label ----------------------------------------------------------------------------------------

        /// <summary>Fixed gap between an icon and the label under it (board px).</summary>
        public const float IconLabelGap = 6;

        /// <summary>Height of one label line per font px: the line box holds the glyphs and their outline.</summary>
        public const float LabelLine = 1.18f;

        /// <summary>
        /// An icon over its label inside the cell (x, y, w, h) of <paramref name="parent"/> (board px), as ONE group (owner,
        /// 2026-11-28: "move text closer to icon, ensure distance to padding is equal on all sides"): the icon, then
        /// <see cref="IconLabelGap"/>, then the label box (<paramref name="lines"/> lines of <paramref name="fontSize"/>,
        /// <see cref="LabelLine"/> each); the group is centred in the cell, so the space above the icon equals the space under the
        /// label, and both are centred horizontally (<paramref name="iconDx"/> shifts the icon). The icon is cut to its opaque
        /// pixels (<see cref="KitArt.Opaque"/>, drawn <see cref="BarIconFill"/> of its slot like every trimmed icon) and its box
        /// hugs the art, standing on the slot's floor, so the gap is the gap you see and the labels of a row line up. The slot
        /// is at most <paramref name="iconMax"/>, shrunk so the group keeps
        /// <paramref name="pad"/> above and below; the boxes never overlap. A one-line label shrinks to its width (<see cref="KitFit"/>).
        /// </summary>
        public static (Image icon, TMP_Text label) IconLabel(Transform parent, Sprite icon, string label, float x, float y, float w, float h,
            float iconMax, float fontSize, int minFont = 18, float pad = 0, int lines = 1, float iconDx = 0,
            string iconName = "Icon", string labelName = "Label", Color? labelColor = null, bool centreSolid = false)
        {
            float lh = LabelHeight(fontSize, lines);
            float slot = Mathf.Max(0, Mathf.Min(iconMax, h - 2 * pad - IconLabelGap - lh, w));
            var art = KitArt.Opaque(icon);
            bool trimmed = art != null && art != icon;
            float side = trimmed ? slot * BarIconFill : slot;
            float aspect = art != null && art.rect.height > 0 ? art.rect.width / art.rect.height : 1;
            float iw = aspect >= 1 ? side : side * aspect, ih = aspect >= 1 ? side / aspect : side;
            // the group is the full slot (side) over the label, so labels of a row line up whatever the icons' shapes; a wide
            // icon sits on the slot's floor, right above the gap
            float gy = y + (h - (side + IconLabelGap + lh)) / 2;
            // centreSolid: the solid art (not a faint ground shadow) is what sits on the cell's centre (KitArt.SolidOffsetX)
            if (centreSolid) iconDx -= KitArt.SolidOffsetX(art) * iw;
            var img = Icon(parent, art, x + (w - iw) / 2 + iconDx, gy + side - ih, iw, ih, iconName);
            var t = Text(parent, label, x, gy + side + IconLabelGap, w, lh, fontSize, labelColor ?? Color.white, TextAnchor.MiddleCenter, labelName);
            if (lines > 1) t.lineSpacing = 0f;
            else KitFit.On(t, minFont);
            return (img, t);
        }

        /// <summary>
        /// An icon alone, centred on (<paramref name="cx"/>, <paramref name="cy"/>) of <paramref name="parent"/> (board px): cut to
        /// its opaque pixels like <see cref="IconLabel"/> (then drawn <see cref="BarIconFill"/> of <paramref name="side"/>), fitted
        /// to its aspect, and shifted so its solid art, not a faint ground shadow, is on the centre (<see cref="KitArt.SolidOffsetX"/>).
        /// The nav tiles' icons.
        /// </summary>
        public static Image NavIcon(Transform parent, Sprite icon, float cx, float cy, float side, string name = "Icon")
        {
            var art = KitArt.Opaque(icon);
            bool trimmed = art != null && art != icon;
            float s = trimmed ? side * BarIconFill : side;
            float aspect = art != null && art.rect.height > 0 ? art.rect.width / art.rect.height : 1;
            float iw = aspect >= 1 ? s : s * aspect, ih = aspect >= 1 ? s / aspect : s;
            float dx = NavCentreSolidArt ? -KitArt.SolidOffsetX(art) * iw : 0;
            return Icon(parent, art, cx - iw / 2 + dx, cy - ih / 2, iw, ih, name);
        }

        /// <summary>Height a label of <paramref name="lines"/> lines of <paramref name="fontSize"/> takes (<see cref="IconLabel"/>).</summary>
        public static float LabelHeight(float fontSize, int lines = 1) => Mathf.Ceil(fontSize * LabelLine) * lines;

        // ---- the bar icon slot ----------------------------------------------------------------------------------------

        /// <summary>Side of the bar icon slot as a fraction of the bar's height (tools/art/bar_icons.py SLOT).</summary>
        public const float BarIconFraction = 0.68f;

        /// <summary>Visual extent of a normalised icon on its canvas (bar_icons.py MAX_COMPACT): trimmed icons are drawn this big.</summary>
        public const float BarIconFill = 0.84f;

        /// <summary>Where the value text of a bar of height <paramref name="h"/> starts: right after the icon's end cap.</summary>
        public static float BarTextLeft(float h) => h * (0.5f + BarIconFraction / 2) + 4;

        /// <summary>
        /// THE icon slot of a bar or pill (HP, ATK, DEF, coins, XP, currency pills, stat bars): a square of
        /// <see cref="BarIconFraction"/> × the bar's height, centred on the bar's left end cap (h/2, h/2), a child of
        /// <paramref name="bar"/>. A normalised bar icon (<see cref="KitArt.IsBarIcon"/>) fills the slot with its 128 px canvas;
        /// any other sprite is trimmed to its opaque pixels and drawn <see cref="BarIconFill"/> of the slot, so every bar icon
        /// has the same size and centre. Returns the image (named <paramref name="name"/>).
        /// </summary>
        public static Image BarIcon(RectTransform bar, Sprite icon, string name = "Icon", float? barHeight = null)
        {
            float h = barHeight ?? (bar.rect.height > 1 ? bar.rect.height : bar.sizeDelta.y);
            float slot = h * BarIconFraction;
            var rt = Ui.Rect(bar, name);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(h / 2, 0);
            bool whole = KitArt.IsBarIcon(icon);
            float side = whole ? slot : slot * BarIconFill;
            rt.sizeDelta = new Vector2(side, side);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = whole ? icon : KitArt.Opaque(icon);
            img.preserveAspect = true;
            img.color = icon == null ? Color.clear : Color.white;
            return img;
        }

        // ---- the red badge --------------------------------------------------------------------------------------------

        /// <summary>The red badge's size (board px, the doc's 48 × 48) and its inset from the owner's top-right corner.</summary>
        public const float BadgeSize = 48, BadgeInset = 4;

        /// <summary>The one glyph of the red badge.</summary>
        public const string BadgeGlyph = "!";

        /// <summary>
        /// THE "something to do here" marker (owner, 2026-11-28: one consistent red marker, never "NEW", "▲ UP" or a count): a
        /// red disc with a white "!" inside the top-right corner of <paramref name="owner"/>, anchored to the corner,
        /// <see cref="BadgeInset"/> in, so it never covers a neighbour. <c>badge_red</c> (one red disc with a hugging navy
        /// outline) or the code-drawn disc with a thin navy rim — nothing else around it. Children: "Text" (the "!").
        /// </summary>
        /// <param name="count">Free ad interactions left (owner 2026-12-02): the number replaces the "!" (0 = the "!").</param>
        public static RectTransform Badge(RectTransform owner, string name = "Badge", float size = BadgeSize, int count = 0)
        {
            var holder = Ui.Rect(owner, name);
            var le = holder.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(1, 1);
            holder.sizeDelta = new Vector2(size, size);
            holder.anchoredPosition = new Vector2(-BadgeInset, -BadgeInset);
            var img = holder.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            // a flat red dot, a thin dark rim and a plain white "!" (owner, 2026-12-01: the shaded badge art with an outlined
            // glyph read as noise at this size)
            img.color = Ink;
            img.sprite = UiShapes.Circle;
            var red = Ui.Rect(holder, "Red");
            float rim = Mathf.Max(2, size * 0.06f);
            Ui.Stretch(red, rim, rim, rim, rim);
            var ri = red.gameObject.AddComponent<Image>();
            ri.raycastTarget = false; ri.color = BadgeRedFill; ri.sprite = UiShapes.Circle;
            Text(holder, count > 0 ? count.ToString() : BadgeGlyph, 0, 0, size, size, size * 0.62f, Color.white, TextAnchor.MiddleCenter, "Text", false);
            ReserveCorner(owner, holder);
            return holder;
        }

        /// <summary>
        /// A neutral count in the owner's top-right corner (same place and size as <see cref="Badge"/>), for a number that is
        /// information rather than "something to do" (the run's skills book: how many skills the build holds): the purple slot
        /// disc with a navy rim and the white number. Children: "Text".
        /// </summary>
        public static RectTransform CountChip(RectTransform owner, string text, string name = "Count", float size = BadgeSize)
        {
            var img = Circle(owner, "count_chip", 0, 0, size, SlotBadge, (Ink, Mathf.Max(2, size * 0.07f)));
            var holder = img.rectTransform;
            holder.name = name;
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(1, 1);
            holder.anchoredPosition = new Vector2(-BadgeInset, -BadgeInset);
            var t = Text(holder, text, 0, 0, size, size, size * 0.5f, Color.white, TextAnchor.MiddleCenter, "Text");
            KitFit.On(t, 12);
            ReserveCorner(owner, holder);
            return holder;
        }

        /// <summary>
        /// The badge's corner belongs to the badge: every label of <paramref name="owner"/> (its own texts and those of its
        /// face, two levels down) that shares the badge's rows ends left of it, so a button caption or a tab title is never
        /// covered (a centred caption moves left by half the badge). Labels in other rows (under an icon) are untouched.
        /// </summary>
        public static void ReserveCorner(RectTransform owner, RectTransform badge)
        {
            float ow = owner.rect.width > 1 ? owner.rect.width : owner.sizeDelta.x;
            float oh = owner.rect.height > 1 ? owner.rect.height : owner.sizeDelta.y;
            float bw = badge.sizeDelta.x, bh = badge.sizeDelta.y, inset = -badge.anchoredPosition.x;
            float keep = bw + inset + 2; // px kept free at the owner's right edge
            foreach (var t in owner.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.transform.IsChildOf(badge)) continue;
                var rt = t.rectTransform;
                int depth = 0;
                for (var p = rt.parent; p != null && p != owner; p = p.parent) depth++;
                if (depth > 1) continue;
                if (rt.anchorMin.x == 0 && rt.anchorMax.x == 1 && rt.anchorMin.y == 0 && rt.anchorMax.y == 1)
                {
                    // stretched over the owner (a button's caption): pull its right edge in
                    float right = -rt.offsetMax.x;
                    if (right < keep) rt.offsetMax = new Vector2(-keep, rt.offsetMax.y);
                }
                else if (rt.anchorMin == new Vector2(0, 1) && rt.anchorMax == new Vector2(0, 1) && rt.pivot == new Vector2(0, 1) && depth == 0)
                {
                    // board-placed (KitV2.Place): shrink it when it shares the badge's rows and reaches under it
                    float top = -rt.anchoredPosition.y, bottom = top + rt.sizeDelta.y;
                    bool rows = top < inset + bh && bottom > inset && oh > 0;
                    float limit = ow - keep;
                    if (rows && rt.anchoredPosition.x + rt.sizeDelta.x > limit && limit > rt.anchoredPosition.x + 20)
                        rt.sizeDelta = new Vector2(limit - rt.anchoredPosition.x, rt.sizeDelta.y);
                }
            }
        }

        // ---- power ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// THE power icon (the worm's power: top bar, worm screen; owner 2026-11-28: power, not the attack sword): the kit's
        /// <c>power_icon</c> once imported, else the round purple badge (navy rim) with the <c>icon_power</c> glyph, until that
        /// lands the code-drawn flame (<c>HudArt.Icon("power")</c>). Placed at (x, y), <paramref name="size"/> square.
        /// </summary>
        public static Image PowerIcon(Transform parent, float x, float y, float size, string name = "PowerIcon")
        {
            var badge = Circle(parent, "power_icon", x, y, size, PowerBadge, (Ink, size * 0.066f));
            badge.name = name;
            if (KitArt.Get("power_icon") == null)
                Icon(badge.rectTransform, PowerGlyph(), size * 0.18f, size * 0.16f, size * 0.64f, size * 0.64f, "PowerGlyph");
            return badge;
        }

        /// <summary>The power glyph: <c>icon_power</c>, else the code-drawn flame.</summary>
        public static Sprite PowerGlyph() => KitArt.Get("icon_power") ?? RogueStars.Client.World.HudArt.Icon("power");

        // ---- stamina ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The stamina icon in kit chrome (top bar, START cost, portal header, explainers; owner: a blue lightning bolt): the
        /// approved bar icon <see cref="KitArt.StaminaIcon"/>; only when that file is missing the code-drawn blue bolt.
        /// </summary>
        public static Sprite StaminaIcon() => KitArt.Get(KitArt.StaminaIcon) ?? RogueStars.Client.World.ScreenArt.Icon("stamina");

        // ---- lock ---------------------------------------------------------------------------------------------------------

        /// <summary>The kit id of the one lock glyph (spec 22 × 22), drawn by <see cref="LockSprite"/>.</summary>
        public const string LockId = "pip_lock";
    }
}
