using System;
using System.Collections.Generic;
using TMPro;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The kit button faces. Kit v2: yellow primary (<c>button_small_yellow</c>), blue secondary (<c>button_small_blue</c>), the
    /// others code-drawn. Kit v3 (<see cref="KitV2.ButtonColorV3"/>): gold primary, blue secondary, red danger, grey neutral, green
    /// positive, purple premium, each with its pressed and disabled art.
    /// </summary>
    public enum KitButtonStyle { Primary, Secondary, Danger, Neutral, Positive, Premium }

    /// <summary>
    /// Kit v2 dialogs and their parts (docs/design/ui-kit-v2-migration.md, "Scaffold"): the glossy buttons and the confirm /
    /// cancel pair, the modal dialog frame, the toast, the tooltip, the reward slot and the status chip. Built from approved
    /// kit pieces with the board fallback when a file is missing.
    /// </summary>
    public static partial class KitV2
    {
        // ---- buttons ---------------------------------------------------------------------------------------------------

        /// <summary>Default height and caption size of a kit button (board px).</summary>
        public const float ButtonHeight = 100, ButtonFont = 40;

        /// <summary>The 9-slice id of a button style.</summary>
        public static string ButtonId(KitButtonStyle style) => style == KitButtonStyle.Primary ? "button_small_yellow" : "button_small_blue";

        /// <summary>The kit v3 colour of a button style (<c>06_controls/button_rect_&lt;colour&gt;_&lt;state&gt;</c>).</summary>
        public static string ButtonColorV3(KitButtonStyle style)
        {
            switch (style)
            {
                case KitButtonStyle.Primary: return "gold";
                case KitButtonStyle.Danger: return "red";
                case KitButtonStyle.Neutral: return "gray";
                case KitButtonStyle.Positive: return "green";
                case KitButtonStyle.Premium: return "purple";
                default: return "blue";
            }
        }

        /// <summary>The kit v3 button art of <paramref name="style"/> in <paramref name="state"/> (normal, pressed, selected, disabled); null without kit v3.</summary>
        public static Sprite ButtonSpriteV3(KitButtonStyle style, string state = "normal") =>
            KitTheme.V3 ? Kit3Art.Get(Kit3Art.Controls + "button_rect_" + ButtonColorV3(style) + "_" + state) : null;

        /// <summary>The kit v2 code-drawn colours of a style (the art covers only primary / secondary).</summary>
        private static (Color top, Color bottom) ButtonColors(KitButtonStyle style)
        {
            switch (style)
            {
                case KitButtonStyle.Primary: return Yellow;
                case KitButtonStyle.Danger: return Red;
                case KitButtonStyle.Neutral: return (Theme.Hex(0xB9C0CC), Theme.Hex(0x7D8796));
                case KitButtonStyle.Positive: return Green;
                case KitButtonStyle.Premium: return Purple;
                default: return Blue;
            }
        }

        /// <summary>
        /// A glossy kit button in a layout: the style's 9-slice face, the outlined white caption (never wraps; shrinks), an
        /// optional icon in front of the caption, the pressed tint and the disabled look (<see cref="KitButtonLook"/>: grey face,
        /// faded caption). Named "Button:" + <paramref name="label"/> (the old buttons' names, which tests and flows look up).
        /// <paramref name="width"/> &lt; 0 = flexible.
        /// </summary>
        public static Button Button(Transform parent, string label, Action onClick, KitButtonStyle style = KitButtonStyle.Primary,
            float width = -1, float height = ButtonHeight, bool interactable = true, float fontSize = ButtonFont, Sprite icon = null, string name = null)
        {
            // rollout A: the modular button of the style's theme (Primary gold, Secondary blue, Danger red, Neutral gray, Positive green, Premium purple)
            if (RSControls.Available)
                return RSControls.Button(parent, label, onClick, RSControls.ColorOf(style), width, height, interactable, null, fontSize, name ?? "Button:" + label,
                    RSShape.Rect, icon != null ? (KitArt.IsBarIcon(icon) ? icon : KitArt.Opaque(icon)) : null).Button;
            var rt = Ui.Rect(parent, name ?? "Button:" + label);
            Ui.Size(rt, width, height, width < 0 ? 1 : 0, 0);
            var img = rt.gameObject.AddComponent<Image>();
            var colors = ButtonColors(style);
            var v3 = ButtonSpriteV3(style);
            if (v3 != null) Kit3Art.Apply(img, v3);
            else if ((style != KitButtonStyle.Primary && style != KitButtonStyle.Secondary) || !Skin(img, ButtonId(style)))
                Fallback(img, colors.top, 21.3f, 6.7f, Ink, colors.bottom);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            if (v3 != null)
            {
                // kit v3: the pressed and disabled faces are their own art (Kit3Fit rescales on the swap)
                b.transition = Selectable.Transition.SpriteSwap;
                var ss = b.spriteState;
                ss.pressedSprite = ButtonSpriteV3(style, "pressed");
                ss.disabledSprite = ButtonSpriteV3(style, "disabled");
                b.spriteState = ss;
            }
            var bc = b.colors;
            bc.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            bc.disabledColor = Color.white; // KitButtonLook draws the disabled face
            bc.fadeDuration = 0;
            b.colors = bc;
            b.onClick.AddListener(() => Ui.LastPressed = b);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            float left = 16;
            if (icon != null)
            {
                float side = height * 0.56f;
                var ic = Ui.Rect(rt, "Icon");
                ic.anchorMin = ic.anchorMax = new Vector2(0, 0.5f); ic.pivot = new Vector2(0, 0.5f);
                ic.sizeDelta = new Vector2(side, side); ic.anchoredPosition = new Vector2(20, 2);
                var ii = ic.gameObject.AddComponent<Image>();
                ii.sprite = KitArt.IsBarIcon(icon) ? icon : KitArt.Opaque(icon); ii.preserveAspect = true; ii.raycastTarget = false;
                left = 20 + side + 6;
            }
            var t = Kit.Title(rt, label ?? "", Mathf.RoundToInt(fontSize), Color.white, TextAnchor.MiddleCenter, "Label");
            Ui.Stretch(t.rectTransform, left, 0, 16, height * 0.06f);
            KitFit.On(t, 18);
            b.interactable = interactable;
            rt.gameObject.AddComponent<KitButtonLook>().Init(b, img, t);
            return b;
        }

        /// <summary>
        /// The confirm / cancel pair in a layout: the blue secondary (<paramref name="cancel"/>) on the left, the yellow primary
        /// (<paramref name="confirm"/>) on the right, equal widths, 24 apart ("Buttons"). A null <paramref name="cancel"/> leaves
        /// the primary alone and centred.
        /// </summary>
        public static RectTransform ButtonPair(Transform parent, string confirm, Action onConfirm, string cancel, Action onCancel,
            bool confirmEnabled = true, float height = ButtonHeight, string name = "Buttons")
        {
            var row = Ui.Row(parent, height, 24, null, 0, name);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = true;
            if (cancel != null) Button(row, cancel, onCancel, KitButtonStyle.Secondary, -1, height);
            Button(row, confirm, onConfirm, KitButtonStyle.Primary, cancel != null ? -1 : 460, height, confirmEnabled);
            return row;
        }

        /// <summary>The kit style a modal button gets from its colour: the bright accents yellow, everything else blue.</summary>
        public static KitButtonStyle StyleOf(Color? color)
        {
            if (!color.HasValue) return KitButtonStyle.Secondary;
            var c = color.Value;
            if (KitTheme.V3 && c == Theme.Bad) return KitButtonStyle.Danger; // kit v3 has a red face
            return c == Theme.Accent || c == Theme.Gold || c == Theme.Warn || c == Theme.Good || c == Theme.AccentLight ? KitButtonStyle.Primary : KitButtonStyle.Secondary;
        }

        // ---- dialog --------------------------------------------------------------------------------------------------------

        /// <summary>Width of a kit dialog (board px) and of its body (the panel's padding off).</summary>
        public const float DialogWidth = 940, DialogPad = 36;

        /// <summary>Kit v3 dialog: the side rim and the top (under the modal's tab) the title band sits inside (board px).</summary>
        public const int DialogRimV3 = 26, DialogTopV3 = 44;

        /// <summary>
        /// THE modal dialog (every popup): the dim over <paramref name="layer"/> ("Modal:" + <paramref name="title"/>), the
        /// <c>grid_panel</c> box ("Box") with the <c>grid_header</c> title band ("Header", title "Title"), the body column
        /// ("Body", built by <paramref name="buildBody"/>) and the button row ("Buttons": <see cref="StyleOf"/> per button, a
        /// confirm / cancel pair reads cancel left, confirm right). Any button closes the dialog unless KeepOpen; with
        /// <paramref name="onClose"/> a round close button sits in the title band ("CloseButton"). No buttons = one "Close".
        /// </summary>
        public static UiModal Dialog(Transform layer, string title, Action<RectTransform> buildBody, IList<ModalButton> buttons,
            float width = DialogWidth, Action onClose = null, string name = null)
        {
            var dim = Ui.Panel(layer, Theme.Dim, "Modal:" + (name ?? title));
            Ui.Stretch(dim.rectTransform);
            var modal = new UiModal(dim.gameObject);
            var box = Ui.Rect(dim.transform, "Box");
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(width, 0);
            var img = box.gameObject.AddComponent<Image>();
            img.raycastTarget = true; // taps on the box never reach the dim
            // kit v3: the standard modal frame, the title band inside its rim and under its top tab; v2: grid_panel
            bool v3 = Kit3Art.For("dialog") != null && Skin(img, "dialog");
            if (!v3) PanelSkin(img);
            var v = box.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = v3 ? new RectOffset(DialogRimV3, DialogRimV3, DialogTopV3, Mathf.RoundToInt(DialogPad) + 8) : new RectOffset(0, 0, 0, Mathf.RoundToInt(DialogPad));
            v.spacing = 24;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var header = SectionHeader(box, title ?? "", null, "Header");
            var tt = header.Find("Text").GetComponent<TMP_Text>();
            tt.name = "Title"; tt.alignment = TextAlignmentOptions.Midline; tt.fontSize = 50;
            KitFit.On(tt, 28);
            Ui.Stretch(tt.rectTransform, onClose != null ? 110 : 32, 0, onClose != null ? 110 : 32, 0);
            if (onClose != null)
            {
                var x = CloseButton(header, () => { modal.Close(); onClose(); }, 76);
                var xr = (RectTransform)x.transform;
                xr.GetComponent<LayoutElement>().ignoreLayout = true;
                xr.anchorMin = xr.anchorMax = xr.pivot = new Vector2(1, 0.5f);
                xr.anchoredPosition = new Vector2(-14, 0);
            }
            var body = Ui.Column(box, 14, 0, null, "Body");
            body.GetComponent<VerticalLayoutGroup>().padding = new RectOffset((int)DialogPad, (int)DialogPad, 0, 0);
            buildBody?.Invoke(body);
            modal.Body = body;
            if (buttons == null || buttons.Count == 0) buttons = new[] { new ModalButton("Close", null) };
            var row = Ui.Row(box, ButtonHeight, 20, null, 0, "Buttons");
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset((int)DialogPad, (int)DialogPad, 0, 0);
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = true;
            foreach (var mb in buttons)
            {
                var b = mb;
                Button(row, b.Label, () =>
                {
                    if (!b.KeepOpen) modal.Close();
                    b.Action?.Invoke();
                }, StyleOf(b.Color), buttons.Count == 1 ? 420 : -1, ButtonHeight, b.Enabled);
            }
            Ui.ShowModal(modal.Root, box);
            return modal;
        }

        /// <summary>A confirm dialog: <paramref name="message"/> and the cancel / confirm pair (<see cref="Dialog"/>).</summary>
        public static UiModal Confirm(Transform layer, string title, string message, string confirm, Action onConfirm, string cancel = "Cancel", Action onCancel = null)
        {
            return Dialog(layer, title, b =>
            {
                var t = Ui.Label(b, message, Theme.FontNormal, Theme.Text, TextAnchor.MiddleCenter, "Message");
                t.textWrappingMode = TextWrappingModes.Normal;
            }, new[] { new ModalButton(cancel, onCancel), new ModalButton(confirm, onConfirm, Theme.Accent) });
        }

        // ---- toast / tip / tooltip -----------------------------------------------------------------------------------------

        /// <summary>
        /// A one-line toast (top-left anchored <paramref name="pos"/> = its centre, no animation; <c>RunFx.Toast</c> animates it):
        /// the navy <c>hud_pill</c> stretched round the outlined text ("Text"), an optional icon in the bar icon slot. Never
        /// takes input. Named "Toast".
        /// </summary>
        public static RectTransform Toast(RectTransform parent, Vector2 pos, string text, Sprite icon = null, float maxWidth = 900, float fontSize = 40)
        {
            var rt = Ui.Rect(parent, "Toast");
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            PillSkin(bg, 0.94f);
            float h = fontSize * 2.1f;
            var fit = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            fit.padding = new RectOffset(icon != null ? Mathf.RoundToInt(BarTextLeft(h)) : 44, 44, 18, 18);
            fit.childAlignment = TextAnchor.MiddleCenter;
            fit.childControlWidth = true; fit.childControlHeight = true;
            fit.childForceExpandWidth = false;
            var csf = rt.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var t = Kit.Title(rt, text, Mathf.RoundToInt(fontSize), Color.white, TextAnchor.MiddleCenter, "Text");
            t.textWrappingMode = TextWrappingModes.Normal;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = Mathf.Min(maxWidth - 88, Mathf.Max(200, t.preferredWidth));
            if (icon != null) BarIcon(rt, icon, "Icon", h);
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            return rt;
        }

        /// <summary>The navy pill look (<c>hud_pill</c>, 9-slice 34) on an image, at <paramref name="alpha"/>; else the board's rounded navy.</summary>
        public static Image PillSkin(Image img, float alpha = 1)
        {
            if (!Skin(img, "hud_pill")) Fallback(img, Ink, 34.7f, 4, Theme.Hex(0x4A4570));
            var c = img.color; img.color = new Color(c.r, c.g, c.b, c.a * alpha);
            return img;
        }

        /// <summary>
        /// A tooltip box in a layout-free layer: the navy <c>nav_tile</c> (9-slice 56) with an outlined title ("TipTitle") and
        /// body text ("TipText", Fredoka, pale), <paramref name="width"/> wide, height to fit; a small navy tail points at the
        /// anchor side (<paramref name="below"/>: the box hangs under its anchor, the tail on top). The caller positions it
        /// (pivot bottom-centre, or top-centre when below). Named "Tooltip".
        /// </summary>
        public static RectTransform Tooltip(Transform parent, string title, string body, float width = 760, bool below = false, Color? accent = null)
        {
            var rt = Ui.Rect(parent, "Tooltip");
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, below ? 1 : 0);
            rt.sizeDelta = new Vector2(width, 0);
            // no tail (owner playtest 2026-12-02: the little black diamond between tip and subject is gone)
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (!Skin(img, "nav_tile")) Fallback(img, NavTile, 26.7f, 5.3f, Ink);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(32, 32, 24, 28);
            v.spacing = 6;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            rt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (!string.IsNullOrEmpty(title))
            {
                var t = Kit.Title(rt, title, 42, accent ?? Color.white, TextAnchor.MiddleLeft, "TipTitle");
                t.textWrappingMode = TextWrappingModes.Normal;
            }
            if (!string.IsNullOrEmpty(body))
            {
                var b = Ui.Label(rt, body, 28, new Color(0.93f, 0.92f, 0.98f), TextAnchor.UpperLeft, "TipText");
                b.textWrappingMode = TextWrappingModes.Normal;
            }
            return rt;
        }

        /// <summary>
        /// An item's tooltip (aliens, blueprints, parts): the name in its rarity colour, then one dark panel per section
        /// (heading + text: "In battle", "At work", "Stats", …) and an optional dim footer. Same frame and tail as
        /// <see cref="Tooltip"/>; sized to its text.
        /// </summary>
        public static RectTransform InfoTooltip(Transform parent, string title, Color accent, IList<InfoSection> sections, string footer = null, float width = 680)
        {
            var rt = Tooltip(parent, title, null, width, false, accent);
            rt.GetComponent<VerticalLayoutGroup>().spacing = 12;
            for (int i = 0; i < sections.Count; i++)
            {
                // a shared panel (stats sheet, progression sheet, skill block: owner 2026-12-02), else a text section
                if (sections[i].Panel != null)
                {
                    var host = Ui.Column(rt, 0, 0, null, "Section:" + i);
                    sections[i].Panel(host);
                    continue;
                }
                var panel = Ui.Rect(rt, "Section:" + i);
                var bg = panel.gameObject.AddComponent<Image>();
                bg.raycastTarget = false; UiShapes.Round(bg, 14); bg.color = new Color(0.04f, 0.05f, 0.14f, 0.55f);
                var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
                v.padding = new RectOffset(20, 20, 12, 14); v.spacing = 4;
                v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
                var h = Ui.Label(panel, sections[i].Heading, 24, Color.Lerp(accent, Color.white, 0.35f), TextAnchor.MiddleLeft, "Heading");
                h.fontStyle = TMPro.FontStyles.Bold; h.textWrappingMode = TextWrappingModes.Normal;
                var b = Ui.Label(panel, sections[i].Body, 26, new Color(0.93f, 0.92f, 0.98f), TextAnchor.UpperLeft, "Body");
                b.richText = true; b.textWrappingMode = TextWrappingModes.Normal;
            }
            if (!string.IsNullOrEmpty(footer))
            {
                var f = Ui.Label(rt, footer, 22, new Color(0.73f, 0.71f, 0.85f), TextAnchor.MiddleLeft, "TipFooter");
                f.textWrappingMode = TextWrappingModes.Normal;
            }
            return rt;
        }

        // ---- reward slot / status chip ----------------------------------------------------------------------------------

        /// <summary>
        /// A reward slot (pass tracks, chests, mail, event rewards): the rarity tile (<see cref="TileId"/>) with the reward's
        /// icon, the amount outlined bottom-right ("Amount") and a state: "open", "ready" (the lime glow ring behind it, like an
        /// active skill), "claimed" (dimmed, green check "Check"), "locked" (dimmed, the kit lock "Lock"). Layout size
        /// <paramref name="size"/>; named <paramref name="name"/>.
        /// </summary>
        /// <summary>
        /// Re-anchors <paramref name="child"/> (laid out for a <paramref name="size"/> square parent, any anchors) on the parent's middle,
        /// so it keeps its place in that square whatever size a layout gives the parent.
        /// </summary>
        public static void CentreInSquare(RectTransform child, float size)
        {
            float x0 = child.anchorMin.x * size + child.offsetMin.x, x1 = child.anchorMax.x * size + child.offsetMax.x;
            float y0 = child.anchorMin.y * size + child.offsetMin.y, y1 = child.anchorMax.y * size + child.offsetMax.y;
            child.anchorMin = child.anchorMax = child.pivot = new Vector2(0.5f, 0.5f);
            child.sizeDelta = new Vector2(x1 - x0, y1 - y0);
            child.anchoredPosition = new Vector2((x0 + x1 - size) / 2, (y0 + y1 - size) / 2);
        }

        public static RectTransform RewardSlot(Transform parent, Sprite icon, string amount, float size, int rarity = 0, string state = "open", string name = "RewardSlot")
        {
            var root = Ui.Rect(parent, name);
            Ui.Size(root, size, size, 0, 0);
            // its own size too, not only the layout's (owner playtest 2026-12-02: placed outside a layout it kept a new rect's
            // 100 × 100 and its icon hung off the frame in the exchange and the event's ladder)
            root.sizeDelta = new Vector2(size, size);
            bool ready = state == "ready", claimed = state == "claimed", locked = state == "locked";
            float k = size / 170f;
            if (ready)
            {
                var glow = Ui.Rect(root, "Glow");
                Ui.Stretch(glow, -8 * k, -8 * k, -8 * k, -8 * k);
                var gi = glow.gameObject.AddComponent<Image>();
                gi.raycastTarget = false; UiShapes.Round(gi, 34 * k); gi.color = SkillGlow;
            }
            var tile = Ui.Rect(root, "Tile");
            Ui.Stretch(tile);
            var ti = tile.gameObject.AddComponent<Image>();
            ti.raycastTarget = false;
            SkinRarityTile(ti, rarity, 26.7f * k, 6.7f * k);
            if (claimed || locked) ti.color = new Color(0.6f, 0.6f, 0.66f, 1);
            if (icon != null)
            {
                // always centred in the tile (owner playtest 2026-12-02), the amount over its bottom-right corner
                float pad = size * 0.18f;
                var ic = Icon(root, KitArt.Opaque(icon), pad, pad, size - 2 * pad, size - 2 * pad, "Icon");
                if (claimed || locked) ic.color = new Color(1, 1, 1, 0.5f);
            }
            if (!string.IsNullOrEmpty(amount))
            {
                var a = Kit.Title(root, amount, Mathf.RoundToInt(size * 0.24f), Color.white, TextAnchor.LowerRight, "Amount");
                Ui.Stretch(a.rectTransform, size * 0.08f, 0, size * 0.1f, size * 0.06f);
                KitFit.On(a, 12);
            }
            if (claimed)
            {
                var ch = Kit.Title(root, "✓", Mathf.RoundToInt(size * 0.5f), Theme.Good, TextAnchor.MiddleCenter, "Check");
                Ui.Stretch(ch.rectTransform);
            }
            if (locked)
            {
                float side = size * 0.42f;
                Icon(root, LockSprite(), (size - side) / 2, (size - side) / 2, side, side, "Lock");
            }
            // every piece centred on the slot's middle as a size × size square (owner 2026-12-02: a layout that made the slot taller or
            // wider than square left the icon pinned to the top / left, the amount off the frame and the frame itself square in between)
            for (int i = 0; i < root.childCount; i++) CentreInSquare((RectTransform)root.GetChild(i), size);
            return root;
        }

        /// <summary>The bar fill nearest to <paramref name="c"/>: red <c>hp_red</c>, blue <c>hp_shield_blue</c>, else gold <c>hp_rage_yellow</c>.</summary>
        public static string FillIdOf(Color c)
        {
            if (c.r > 0.6f && c.g < 0.45f && c.b < 0.45f) return "hp_red";
            if (c.b > 0.6f && c.r < 0.5f) return "hp_shield_blue";
            return "hp_rage_yellow";
        }

        /// <summary>The rarity tile whose colour is nearest to <paramref name="c"/> (old callers pass a rim colour).</summary>
        public static int RarityOfColor(Color? c)
        {
            if (!c.HasValue) return 0;
            int best = 0; float bestD = float.MaxValue;
            for (int r = 0; r <= 4; r++)
            {
                var t = TileColors(r).bottom;
                float d = (t.r - c.Value.r) * (t.r - c.Value.r) + (t.g - c.Value.g) * (t.g - c.Value.g) + (t.b - c.Value.b) * (t.b - c.Value.b);
                if (d < bestD) { bestD = d; best = r; }
            }
            return best;
        }

        /// <summary>
        /// A small status chip in a layout ("Lv 12", "EQUIPPED", "MAXED", "3/10"): the navy <c>timer_chip</c> (9-slice 20) round
        /// the outlined text in <paramref name="color"/> ("Text"), sized to the text. Named <paramref name="name"/>.
        /// </summary>
        public static RectTransform StatusChip(Transform parent, string text, Color? color = null, float height = 44, string name = "Chip")
        {
            var rt = Ui.Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (!Skin(img, "timer_chip")) Fallback(img, Ink, height / 2);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            int pad = Mathf.RoundToInt(height * 0.42f);
            h.padding = new RectOffset(pad, pad, 0, 0);
            h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var t = Kit.Title(rt, text, Mathf.RoundToInt(height * 0.6f), color ?? Color.white, TextAnchor.MiddleCenter, "Text");
            Ui.Size(t, -1, height, 0, 0);
            Ui.Size(rt, -1, height, 0, 0);
            return rt;
        }
    }

    /// <summary>
    /// The enabled / disabled look of a kit button (<see cref="KitV2.Button"/>): the art untinted when enabled; disabled = a grey
    /// face and the caption faded to <see cref="UiButtonLook.DisabledTextAlpha"/>. Follows <see cref="Selectable.interactable"/>.
    /// </summary>
    public sealed class KitButtonLook : MonoBehaviour
    {
        public static readonly Color DisabledFace = new Color(0.55f, 0.55f, 0.6f, 1);
        private Button _button;
        private Image _face;
        private TMP_Text _label;
        private bool _applied, _shown;

        public void Init(Button b, Image face, TMP_Text label) { _button = b; _face = face; _label = label; Apply(); }

        public void Apply()
        {
            if (_button == null) return;
            bool on = _button.interactable;
            _applied = true; _shown = on;
            if (_face != null) _face.color = on || Kit3Art.IsV3(_face.sprite) ? Color.white : DisabledFace; // kit v3: the disabled art
            if (_label != null) _label.color = new Color(1, 1, 1, on ? 1 : UiButtonLook.DisabledTextAlpha);
        }

        private void LateUpdate()
        {
            if (_button != null && (!_applied || _shown != _button.interactable)) Apply();
        }
    }
}
