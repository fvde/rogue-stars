using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The layout rules every kit piece shares (owner, 2026-11-28: "labels spill over icons", "bar icons aren't centred",
    /// "badges spill into the neighbours"), each a single builder so no screen nudges per element:
    /// <list type="bullet">
    /// <item><see cref="IconLabel"/>: an icon box over a label box, never overlapping, <see cref="IconLabelGap"/> apart.</item>
    /// <item><see cref="BarIcon"/>: the one icon slot of every bar / pill (68 % of its height, centred on the left end cap).</item>
    /// <item><see cref="Badge"/>: the red notification badge, <see cref="BadgeSize"/>, inside its owner's top-right corner.</item>
    /// </list>
    /// docs/design/ui-kit-v2.md "Layout rules".
    /// </summary>
    public static partial class KitV2
    {
        // ---- icon over label ----------------------------------------------------------------------------------------

        /// <summary>Fixed gap between an icon box and the label box under it (board px).</summary>
        public const float IconLabelGap = 6;

        /// <summary>Height of one label line per font px: the line box holds the glyphs and their outline.</summary>
        public const float LabelLine = 1.18f;

        /// <summary>
        /// An icon over its label inside the cell (x, y, w, h) of <paramref name="parent"/> (board px): the label box takes the
        /// bottom (<paramref name="lines"/> lines of <paramref name="fontSize"/>, <see cref="LabelLine"/> each, inset
        /// <paramref name="bottom"/>), the icon the square above it — at most <paramref name="iconMax"/>, shrunk so its box ends
        /// <see cref="IconLabelGap"/> above the label, centred horizontally (<paramref name="iconDx"/> shifts it). The boxes
        /// never overlap; the label shrinks to its width (<see cref="KitFit"/>) when it is one line.
        /// </summary>
        public static (Image icon, Text label) IconLabel(Transform parent, Sprite icon, string label, float x, float y, float w, float h,
            float iconMax, float fontSize, int minFont = 18, float top = 0, float bottom = 0, int lines = 1, float iconDx = 0,
            string iconName = "Icon", string labelName = "Label", Color? labelColor = null)
        {
            float lh = Mathf.Ceil(fontSize * LabelLine) * lines;
            float ly = y + h - bottom - lh;
            float side = Mathf.Max(0, Mathf.Min(iconMax, ly - IconLabelGap - (y + top), w));
            float iy = ly - IconLabelGap - side;
            var img = Icon(parent, icon, x + (w - side) / 2 + iconDx, iy, side, side, iconName);
            var t = Text(parent, label, x, ly, w, lh, fontSize, labelColor ?? Color.white, TextAnchor.MiddleCenter, labelName);
            if (lines > 1) t.lineSpacing = 1f;
            else KitFit.On(t, minFont);
            return (img, t);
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

        /// <summary>
        /// THE red notification badge ("!" or a count; a word as a pill) inside the top-right corner of
        /// <paramref name="owner"/>: anchored to the corner, <see cref="BadgeInset"/> in, so it never covers a neighbour.
        /// <c>badge_red</c> (one red disc with a hugging navy outline) or the code-drawn disc with a thin navy rim — nothing
        /// else around it. Children: "Text" (the label).
        /// </summary>
        public static RectTransform Badge(RectTransform owner, string text = "!", string name = "Badge", float size = BadgeSize)
        {
            text = string.IsNullOrEmpty(text) ? "!" : text;
            bool pill = text.Length > 2;
            float room = (owner.rect.width > 1 ? owner.rect.width : owner.sizeDelta.x) - 2 * BadgeInset;
            float w = pill ? Mathf.Max(size, Mathf.Min(Mathf.Max(size * 2.2f, size * 0.42f * text.Length + size * 0.5f), room)) : size;
            var holder = Ui.Rect(owner, name);
            var le = holder.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(1, 1);
            holder.sizeDelta = new Vector2(w, size);
            holder.anchoredPosition = new Vector2(-BadgeInset, -BadgeInset);
            var img = holder.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            var s = pill ? KitArt.Get("badge_red_pill") : KitArt.Get("badge_red");
            if (s != null) { img.sprite = s; img.type = s.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple; img.preserveAspect = !pill; img.color = Color.white; }
            else
            {
                img.color = Ink;
                if (pill) UiShapes.Round(img, size / 2); else img.sprite = UiShapes.Circle;
                var red = Ui.Rect(holder, "Red");
                float rim = Mathf.Max(2, size * 0.07f);
                Ui.Stretch(red, rim, rim, rim, rim);
                var ri = red.gameObject.AddComponent<Image>();
                ri.raycastTarget = false; ri.color = BadgeRedFill;
                if (pill) UiShapes.Round(ri, size / 2 - rim); else ri.sprite = UiShapes.Circle;
            }
            var t = Text(holder, text, 0, 0, w, size, text == "!" ? size * 0.6f : size * 0.5f, Color.white, TextAnchor.MiddleCenter, "Text");
            if (pill || text.Length > 1) KitFit.On(t, 12);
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
            foreach (var t in owner.GetComponentsInChildren<Text>(true))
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

        // ---- stamina ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The stamina icon in kit chrome (top bar, START cost, portal header, explainers; owner: a blue lightning bolt): the
        /// approved bar icon <see cref="KitArt.StaminaIcon"/>; only when that file is missing the code-drawn blue bolt.
        /// </summary>
        public static Sprite StaminaIcon() => KitArt.Get(KitArt.StaminaIcon) ?? RogueStars.Client.World.ScreenArt.Icon("stamina");

        // ---- lock ---------------------------------------------------------------------------------------------------------

        /// <summary>The kit id of the one lock glyph (spec 22 × 22: locked pips, locked tiles, tabs and nodes).</summary>
        public const string LockId = "pip_lock";

        /// <summary>
        /// THE lock glyph of locked UI: the approved kit <c>pip_lock</c> (grey padlock), else the code-drawn gold lock
        /// (<c>SummonArt.Icon("lock")</c>).
        /// </summary>
        public static Sprite LockIcon() => KitArt.Get(LockId) ?? RogueStars.Client.World.SummonArt.Icon("lock");
    }
}
