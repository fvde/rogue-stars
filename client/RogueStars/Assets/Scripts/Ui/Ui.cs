using System;
using System.Collections.Generic;
using RogueStars.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Code-built uGUI toolkit. Everything is a RectTransform under a layout group; widgets size themselves
    /// with LayoutElements. Look: rounded cards and pills (<see cref="UiShapes"/>), chunky buttons with a darker bottom
    /// lip, the display font (<see cref="DisplayFont"/>) for titles and numbers with one thin outline (<see cref="Outlined"/>), the body font for text.
    /// </summary>
    public static class Ui
    {
        /// <summary>
        /// THE font switch (owner, 2026-11-28: Fredoka Bold read as too heavy): the display font for titles, buttons and numbers
        /// (Paytone One, SIL OFL, Resources/Fonts/PaytoneOne-OFL.txt) and the body font for descriptions (Fredoka Regular, SIL OFL).
        /// Since rollout A (owner, 2026-11-29: "TMP everywhere") every text is TextMeshPro: the TTFs are the sources of the dynamic
        /// SDF font assets (<see cref="KitLabel"/>, Resources/Fonts/TMP); glyphs the kit fonts lack (★ ☆ ✓ →) come from the
        /// DejaVu Sans fallback asset in their fallback table.
        /// </summary>
        public const string DisplayFontResource = "Fonts/PaytoneOne-Regular", BodyFontResource = "Fonts/Fredoka-Regular";

        /// <summary>The body font (Fredoka SDF) — the default for all Ui text (G6).</summary>
        public static TMP_FontAsset BodyFont => KitLabel.Font(false);

        /// <summary>The body font for <paramref name="text"/> (missing glyphs come from the fallback table).</summary>
        public static TMP_FontAsset BodyFontFor(string text) => BodyFont;

        /// <summary>The display font (Paytone One SDF) for titles, buttons and numbers.</summary>
        public static TMP_FontAsset DisplayFont => KitLabel.Font(true);

        /// <summary>The display font for <paramref name="text"/> (missing glyphs come from the fallback table).</summary>
        public static TMP_FontAsset FontFor(string text) => DisplayFont;

        /// <summary>The TMP alignment of a legacy <see cref="TextAnchor"/> (middle rows centre on the glyphs' midline).</summary>
        public static TextAlignmentOptions Align(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Midline;
            }
        }

        // ---- the one text treatment ----------------------------------------------------------------------------

        /// <summary>The navy of the kit outlines (#1d1b33): the colour of every text outline.</summary>
        public static readonly Color TextInk = new Color32(0x1D, 0x1B, 0x33, 255);

        /// <summary>Width of the text outline for a font size: thin (5 % of the size, 1.5 to 4 px), never a drop shadow.</summary>
        public static float OutlineWidth(float fontSize) => Mathf.Clamp(fontSize * 0.05f, 1.5f, 4f);

        /// <summary>
        /// THE outlined-text look (owner, 2026-11-28: no heavy shadows): the TMP Outlined preset of the label's font (one thin navy
        /// outline grown outward, no drop shadow; a shared material). Calling it twice is harmless. The outline is always the kit
        /// navy (<see cref="TextInk"/>): <paramref name="ink"/> is kept for the callers and ignored.
        /// </summary>
        public static TMP_Text Outlined(TMP_Text t, Color? ink = null)
        {
            KitLabel.SetStyle(t, KitLabelStyle.Outlined);
            return t;
        }

        /// <summary>Removes the outline of a text (plain text on a light face).</summary>
        public static TMP_Text Plain(TMP_Text t)
        {
            KitLabel.SetStyle(t, KitLabelStyle.Plain);
            return t;
        }

        // ---- primitives -------------------------------------------------------------------------

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Anchor to all four edges with the given insets.</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Set layout sizes (negative = leave unset).</summary>
        public static LayoutElement Size(Component c, float width = -1, float height = -1, float flexWidth = -1, float flexHeight = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
            if (height >= 0) { le.preferredHeight = height; le.minHeight = height; }
            if (flexWidth >= 0) le.flexibleWidth = flexWidth;
            if (flexHeight >= 0) le.flexibleHeight = flexHeight;
            return le;
        }

        /// <summary>Flat rectangle (board pieces, overlays, bar fills).</summary>
        public static Image Panel(Transform parent, Color color, string name = "Panel")
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        /// <summary>Rounded rectangle with the given corner radius.</summary>
        public static Image RoundPanel(Transform parent, Color color, float radius = Theme.RadiusCard, string name = "Panel") =>
            UiShapes.Round(Panel(parent, color, name), radius);

        /// <summary>A filled circle (dots, pips, avatars).</summary>
        public static Image Dot(Transform parent, Color color, float size, string name = "Dot")
        {
            var img = Panel(parent, color, name);
            img.sprite = UiShapes.Circle;
            img.raycastTarget = false;
            Size(img, size, size, 0, 0);
            return img;
        }

        /// <summary>Vertical stack (children fill the width, use their preferred height). A background makes it a rounded card.</summary>
        public static RectTransform Column(Transform parent, float spacing = 12, int padding = 0, Color? background = null, string name = "Column")
        {
            var rt = Rect(parent, name);
            if (background.HasValue) UiShapes.Round(rt.gameObject.AddComponent<Image>(), padding > 0 ? Theme.RadiusCard : Theme.RadiusSmall).color = background.Value;
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return rt;
        }

        /// <summary>Horizontal row of a fixed height; children with flexibleWidth share the rest. A background is rounded.</summary>
        public static RectTransform Row(Transform parent, float height = Theme.RowHeight, float spacing = 12, Color? background = null, int padding = 0, string name = "Row")
        {
            var rt = Rect(parent, name);
            if (background.HasValue) UiShapes.Round(rt.gameObject.AddComponent<Image>(), height > 0 ? Mathf.Min(Theme.RadiusButton, height / 2) : Theme.RadiusButton).color = background.Value;
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padding, padding, padding / 2, padding / 2);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            if (height > 0) Size(rt, height: height);
            return rt;
        }

        /// <summary>
        /// A rounded card: padded vertical stack on <paramref name="fill"/>, optionally outlined with <paramref name="border"/>.
        /// </summary>
        public static RectTransform Card(Transform parent, Color fill, Color? border = null, float radius = Theme.RadiusCard, int padding = 28, float spacing = 12, float borderWidth = 4, string name = "Card")
        {
            var rt = Rect(parent, name);
            var cardImg = rt.gameObject.AddComponent<Image>();
            cardImg.color = fill;
            Kit.Decorate(cardImg, radius); // gradient + shadow (+ the panel sprite slot)
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            if (border.HasValue) UiShapes.Outline(rt, border.Value, radius, borderWidth);
            return rt;
        }

        /// <summary>Flexible empty space inside a row/column.</summary>
        public static RectTransform Spacer(Transform parent, float size = -1)
        {
            var rt = Rect(parent, "Spacer");
            if (size >= 0) Size(rt, size, size); else Size(rt, flexWidth: 1);
            return rt;
        }

        /// <summary>
        /// THE text creator: a TMP label (<see cref="KitLabel"/>, body font, plain preset) in a layout (flexible width), wrapping,
        /// rich text, no raycasts. <paramref name="align"/> is the legacy anchor (<see cref="Align"/>).
        /// </summary>
        public static TMP_Text Label(Transform parent, string text, int size = Theme.FontNormal, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft, string name = "Label")
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            KitLabel.Setup(t, text, Theme.Type(size), color ?? Theme.Text, Align(align), false, KitLabelStyle.Plain, true);
            Size(t, flexWidth: 1);
            return t;
        }

        /// <summary>A label in the rounded display font (titles, big numbers, button captions).</summary>
        public static TMP_Text Display(Transform parent, string text, int size = Theme.FontLarge, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft, string name = "Label")
        {
            var t = Label(parent, text, size, color, align, name);
            KitLabel.SetFont(t, true);
            t.lineSpacing = KitLabel.TightLines;
            return t;
        }

        /// <summary>Small caps label above a section ("LOOT SECURED").</summary>
        public static TMP_Text Caption(Transform parent, string text, Color? color = null)
        {
            var t = Label(parent, (text ?? "").ToUpperInvariant(), 24, color ?? Theme.TextDim, TextAnchor.MiddleLeft, "Caption");
            t.fontStyle = FontStyles.Bold;
            return t;
        }

        /// <summary>
        /// A pill chip sized to its text (status, risk/reward, priority). <paramref name="fill"/> null = outlined only.
        /// </summary>
        public static RectTransform Chip(Transform parent, string text, Color? fill, Color textColor, int fontSize = 24, float height = 48, Color? border = null, string name = "Chip")
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            UiShapes.Round(img, height / 2);
            img.color = fill ?? new Color(0, 0, 0, 0);
            img.raycastTarget = false;
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            int pad = Mathf.RoundToInt(height * 0.4f);
            h.padding = new RectOffset(pad, pad, 0, 0);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var t = Label(rt, text, fontSize, textColor, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Size(t, flexWidth: 0);
            Size(rt, -1, height, 0, 0);
            if (border.HasValue || !fill.HasValue) UiShapes.Outline(rt, border ?? textColor, height / 2, 3);
            return rt;
        }

        /// <summary>A row that holds chips left-aligned without stretching them.</summary>
        public static RectTransform ChipRow(Transform parent, float height = 48, float spacing = 10)
        {
            var row = Row(parent, height, spacing);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            return row;
        }

        /// <summary>
        /// Chunky button: rounded face (<see cref="Button.targetGraphic"/>) over a darker lip, a soft top shine, caption in
        /// the display font (dark on bright faces). Named "Button:" + text.
        /// </summary>
        public static Button Button(Transform parent, string text, Action onClick, Color? color = null, float width = -1, float height = Theme.ButtonHeight, bool interactable = true, int fontSize = Theme.FontNormal)
        {
            var faceColor = color ?? Theme.Button;
            // rollout A: the modular button (theme from the colour, RSControls.ColorOf); invisible hit areas (alpha < 0.5) stay as they are
            if (RSControls.Available && faceColor.a >= 0.5f)
                return RSControls.Button(parent, text, onClick, RSControls.ColorOf(faceColor), width, height, interactable, null, Theme.Type(fontSize)).Button;
            var root = Rect(parent, "Button:" + text);
            bool chunky = height >= 56;
            float lip = chunky ? Mathf.Min(Theme.ButtonLip, height * 0.1f) : 0;
            float radius = Mathf.Min(Theme.RadiusButton, height / 2);
            var lipImg = root.gameObject.AddComponent<Image>();
            KitArt.Skin(lipImg, "button_lip", radius);
            var face = Kit.Decorate(Stretch(Rect(root, "Face"), 0, 0, 0, lip).gameObject.AddComponent<Image>(), radius, "button", false, 1.1f, 0.88f);
            Image shine = null;
            if (chunky && faceColor.a > 0.5f && Theme.TextOn(faceColor) == Theme.OnAccent)
            {
                // soft highlight on bright faces (the wireframes' top-to-bottom gradient); hidden while disabled (G4)
                shine = UiShapes.Round(Panel(face.transform, new Color(1, 1, 1, 0.13f), "Shine"), Mathf.Max(4, radius - 8));
                shine.raycastTarget = false;
                var srt = shine.rectTransform;
                srt.anchorMin = new Vector2(0, 0.55f); srt.anchorMax = Vector2.one;
                srt.offsetMin = new Vector2(10, 0); srt.offsetMax = new Vector2(-10, -5);
            }
            var btn = root.gameObject.AddComponent<Button>();
            btn.targetGraphic = face;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = Color.white; // the disabled look is the flat face colour itself (UiButtonLook)
            colors.fadeDuration = 0;
            btn.colors = colors;
            btn.onClick.AddListener(() => LastPressed = btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var label = Label(face.transform, text, fontSize, Theme.TextOn(faceColor), TextAnchor.MiddleCenter);
            KitLabel.SetFont(label, true);
            label.lineSpacing = KitLabel.TightLines;
            Stretch(label.rectTransform, 10, 2, 10, 2);
            Size(btn, width, height, width < 0 ? 1 : 0);
            btn.interactable = interactable;
            var look = root.gameObject.AddComponent<UiButtonLook>();
            look.Init(btn, face, lipImg, shine, label, faceColor, lip > 0);
            return btn;
        }

        /// <summary>The last <see cref="Button"/> the player pressed (anchor of the error bubble, G1 T57); null when destroyed.</summary>
        public static UnityEngine.UI.Button LastPressed;

        /// <summary>
        /// A chunky button with a one-line reason under it while disabled (G4: "Needs 100 shards"). The reason label is named
        /// "DisabledReason"; enabled buttons get no reason.
        /// </summary>
        public static Button ButtonWithReason(Transform parent, string text, Action onClick, Color? color, float width, float height, bool interactable, string reason, int fontSize = Theme.FontNormal)
        {
            if (interactable || string.IsNullOrEmpty(reason)) return Button(parent, text, onClick, color, width, height, interactable, fontSize);
            // a fixed-height row grows to fit the reason under the button (never over the content above)
            var rowLayout = parent.GetComponent<HorizontalLayoutGroup>();
            var rowSize = parent.GetComponent<LayoutElement>();
            if (rowLayout != null && rowSize != null && rowSize.preferredHeight > 0 && rowSize.preferredHeight < height + 34)
            {
                rowSize.preferredHeight = height + 34;
                rowLayout.childForceExpandHeight = false;
                rowLayout.childAlignment = rowLayout.childAlignment == TextAnchor.MiddleCenter || rowLayout.childAlignment == TextAnchor.UpperCenter ? TextAnchor.UpperCenter
                    : rowLayout.childAlignment == TextAnchor.MiddleRight || rowLayout.childAlignment == TextAnchor.UpperRight ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            }
            var col = Column(parent, 4, 0, null, "ButtonWithReason");
            col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            Size(col, width, -1, width < 0 ? 1 : 0);
            var b = Button(col, text, onClick, color, width, height, false, fontSize);
            DisabledReason(col, reason);
            return b;
        }

        /// <summary>The one-line reason under a disabled button (G4).</summary>
        public static TMP_Text DisabledReason(Transform parent, string reason)
        {
            var t = Label(parent, reason, 20, Theme.TextDim, TextAnchor.MiddleCenter, "DisabledReason");
            Size(t, -1, 30, 1);
            return t;
        }

        /// <summary>Recolour a button made by <see cref="Button"/> (face, lip, caption contrast).</summary>
        public static void SetButtonColor(Button b, Color face)
        {
            if (b == null) return;
            var rs = b.GetComponent<RSButtonState>();
            if (rs != null && rs.view != null)
            {
                rs.SetSkin(RSControls.Theme.Skin(RSControls.ColorOf(face), RSControls.Theme.ShapeOf(rs.view.skin)));
                return;
            }
            var look = b.GetComponent<UiButtonLook>();
            if (look != null) { look.SetFace(face); return; }
            if (b.targetGraphic != null) b.targetGraphic.color = face;
            var lip = b.GetComponent<Image>();
            if (lip != null && lip != b.targetGraphic && lip.color.a > 0) lip.color = LipColor(face, b.interactable);
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null && b.interactable) label.color = Theme.TextOn(face);
        }

        internal static Color LipColor(Color face, bool interactable)
        {
            if (face.a < 0.5f) return new Color(0, 0, 0, 0);
            var c = face == Theme.Accent ? Theme.AccentLip : Theme.Shade(face, 0.55f);
            return interactable ? c : Theme.Shade(c, 0.6f);
        }

        /// <summary>
        /// A text field: the modular <c>RSField</c> (field sprite, TMP_InputField, body font) named "Input"; without the modular
        /// assets the rounded panel with a TMP_InputField.
        /// </summary>
        public static TMP_InputField Input(Transform parent, string value, string placeholder, float height = Theme.ButtonHeight, Action<string> onEndEdit = null)
        {
            TMP_InputField input;
            if (RSControls.Available && RSControls.Theme.textField != null)
                input = RSControls.Field(parent, value, placeholder, height);
            else
            {
                var img = RoundPanel(parent, Theme.PanelAlt, Theme.RadiusButton, "Input");
                UiShapes.Outline(img.rectTransform, Theme.Border, Theme.RadiusButton, 3);
                Size(img, height: height, flexWidth: 1);
                var area = Stretch(Rect(img.transform, "Text Area"), 24, 4, 24, 4);
                area.gameObject.AddComponent<RectMask2D>();
                input = img.gameObject.AddComponent<TMP_InputField>();
                var text = Label(area, "", Theme.FontNormal);
                text.richText = false;
                Stretch(text.rectTransform);
                var ph = Label(area, placeholder, Theme.FontNormal, Theme.TextFaint);
                ph.fontStyle = FontStyles.Italic;
                Stretch(ph.rectTransform);
                input.textViewport = area;
                input.textComponent = text;
                input.placeholder = ph;
                input.targetGraphic = img;
                input.text = value ?? "";
            }
            if (onEndEdit != null) input.onEndEdit.AddListener(v => onEndEdit(v));
            return input;
        }

        // ---- composites -------------------------------------------------------------------------

        /// <summary>Full-size vertical scroll view; returns the content (a Column that grows with its children).</summary>
        public static RectTransform Scroll(Transform parent, out ScrollRect scrollRect, float spacing = 18, int padding = 24)
        {
            var root = Stretch(Rect(parent, "Scroll"));
            scrollRect = root.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 40;
            var viewport = Stretch(Rect(root, "Viewport"));
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0); // raycast target for drags
            var content = Column(viewport, spacing, padding, null, "Content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero; content.offsetMax = Vector2.zero;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            return content;
        }

        /// <summary>A fixed-height scrolling list inside a layout (e.g. chat); returns the list content.</summary>
        public static RectTransform List(Transform parent, float height, Color? background = null)
        {
            var frame = RoundPanel(parent, background ?? Theme.PanelAlt, Theme.RadiusButton, "List");
            Size(frame, height: height);
            return Scroll(frame.transform, out _, 8, 14);
        }

        /// <summary>
        /// A column inside a layout that scrolls once its content is taller than <paramref name="maxHeight"/> (tall modal
        /// bodies: the part detail): <paramref name="build"/> fills it, then the frame takes the content's height, capped.
        /// Returns the content column.
        /// </summary>
        public static RectTransform ScrollingColumn(Transform parent, float maxHeight, Action<RectTransform> build, float spacing = 14, float width = ModalInnerWidth)
        {
            var frame = Rect(parent, "ScrollFrame");
            frame.sizeDelta = new Vector2(width, maxHeight); // text wraps at the real width while measuring (the layout sets it later)
            var le = Size(frame, height: maxHeight);
            var content = Scroll(frame, out var sr, spacing, 0);
            build?.Invoke(content);
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            le.preferredHeight = le.minHeight = Mathf.Min(maxHeight, LayoutUtility.GetPreferredHeight(content)); // short lists stay short
            sr.verticalNormalizedPosition = 1;
            return content;
        }

        /// <summary>Fixed-column grid; preferred height follows the child count.</summary>
        public static RectTransform Grid(Transform parent, Vector2 cellSize, int columns, float spacing = 12)
        {
            var rt = Rect(parent, "Grid");
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = cellSize;
            g.spacing = new Vector2(spacing, spacing);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.childAlignment = TextAnchor.UpperCenter;
            return rt;
        }

        /// <summary>Rounded progress bar (track + fill); the label sits centred on it.</summary>
        public static UiBar Bar(Transform parent, float value, Color color, string label = null, float height = 36)
        {
            if (RSControls.Available)
            {
                // rollout A: the modular bar (fill theme by the colour's hue, RSControls.FillOf), its outlined label
                var holder = Rect(parent, "Bar");
                Size(holder, height: height, flexWidth: 1);
                var rs = RSControls.Bar(holder, RSControls.FillOf(color), value, label, false, height >= 34 ? Theme.Type(Theme.FontSmall) : 20);
                var ub = new UiBar((RectTransform)rs.value.transform, label != null ? rs.label : null) { Holder = holder };
                ub.Set(value, label);
                return ub;
            }
            float r = height / 2;
            var bg = Panel(parent, Theme.Track, "Bar");
            Kit.Decorate(bg, r, "pill_track", false, 0.92f, 1.12f);
            Size(bg, height: height, flexWidth: 1);
            var fill = Panel(bg.transform, color, "Fill");
            Kit.Decorate(fill, r, "pill_fill", false, 1.22f, 0.86f);
            fill.raycastTarget = false;
            var frt = fill.rectTransform;
            frt.anchorMin = Vector2.zero; frt.pivot = new Vector2(0, 0.5f);
            frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            TMP_Text text = null;
            if (label != null)
            {
                text = Label(bg.transform, label, height >= 34 ? Theme.FontSmall : 20, Theme.Text, TextAnchor.MiddleCenter);
                text.fontStyle = FontStyles.Bold;
                Outlined(text);
                Stretch(text.rectTransform);
            }
            if (height >= 24) UiShapes.Outline(bg.rectTransform, Theme.Shade(Theme.Track, 0.45f), r, 3);
            var bar = new UiBar(fill.rectTransform, text) { Holder = bg.rectTransform };
            bar.Set(value, label);
            return bar;
        }

        /// <summary>
        /// Segmented tabs: the kit v2 tabs (<see cref="KitV2.Tabs"/>: orange <c>tab_active</c>, purple <c>tab_inactive</c>), buttons
        /// named "Button:" + label as before.
        /// </summary>
        public static UiTabBar TabBar(Transform parent, IList<string> labels, int selected, Action<int> onSelect, float height = 84) =>
            KitV2.Tabs(parent, labels, selected, onSelect, null, height, "Button:", "Row");

        /// <summary>Width of a <see cref="Modal"/>'s body (940 box − 2 × 36 padding).</summary>
        public const float ModalInnerWidth = 868;

        /// <summary>
        /// Modal dialog over <paramref name="layer"/>; any button closes it unless KeepOpen. The kit v2 dialog
        /// (<see cref="KitV2.Dialog"/>: <c>grid_panel</c> box, <c>grid_header</c> title band, yellow / blue kit buttons).
        /// </summary>
        public static UiModal Modal(Transform layer, string title, Action<RectTransform> buildBody, params ModalButton[] buttons) =>
            KitV2.Dialog(layer, title, buildBody, buttons);

        /// <summary>
        /// Modal with a fully custom box (event, draft, shop): <paramref name="build"/> fills the rounded box. Nothing is
        /// closed automatically; actions call <see cref="UiModal.Close"/> themselves.
        /// </summary>
        public static UiModal Sheet(Transform layer, string name, Color fill, Color? border, Action<RectTransform, UiModal> build, float width = 960)
        {
            var dim = Panel(layer, Theme.Dim, "Modal:" + name);
            Stretch(dim.rectTransform);
            var modal = new UiModal(dim.gameObject);
            var box = Card(dim.transform, fill, border, 56, 36, 20, 5, "Box");
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(width, 0);
            box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            modal.Body = box;
            build?.Invoke(box, modal);
            ShowModal(dim.gameObject, box);
            return modal;
        }

        /// <summary>
        /// A tappable card (event option, draft card): rounded <paramref name="fill"/> with an outline; returns the button and
        /// the card's content column. Named <paramref name="name"/> (e.g. "Button:" + caption, as the tests look buttons up).
        /// </summary>
        public static Button CardButton(Transform parent, string name, Color fill, Color border, Action onClick, out RectTransform content, float radius = 40, int padding = 26, float spacing = 10)
        {
            content = Card(parent, fill, border, radius, padding, spacing, 5, name);
            var btn = content.gameObject.AddComponent<Button>();
            btn.targetGraphic = content.GetComponent<Image>();
            var colors = btn.colors;
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.9f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        // ---- housekeeping -----------------------------------------------------------------------

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var go = t.GetChild(i).gameObject;
                if (go.name.StartsWith("Modal:")) Remember(go);
                DestroyGo(go);
            }
        }

        // ---- a modal rebuilt in place ---------------------------------------------------------------
        // An upgrade inside a modal (a part's level, an alien's star, a building's level) rebuilds it with the new numbers: the
        // same modal built again in the same frame is that update, not a new modal — no pop-in, its scroll where it was (owner
        // 2026-12-03: "level up on part reloads the entire modal").

        private static readonly Dictionary<string, (int frame, List<Vector2> scroll)> _cleared = new Dictionary<string, (int, List<Vector2>)>();

        private static void Remember(GameObject modal)
        {
            var scroll = new List<Vector2>();
            foreach (var sr in modal.GetComponentsInChildren<ScrollRect>(true)) scroll.Add(sr.normalizedPosition);
            _cleared[modal.name] = (Time.frameCount, scroll);
        }

        /// <summary>
        /// A modal's box after its build: popped in when it is new; when the same modal was cleared this frame (rebuilt in place)
        /// it stays put and its scroll lists keep their positions.
        /// </summary>
        public static void ShowModal(GameObject root, RectTransform box)
        {
            if (root != null && _cleared.TryGetValue(root.name, out var was) && was.frame == Time.frameCount)
            {
                _cleared.Remove(root.name);
                var rects = root.GetComponentsInChildren<ScrollRect>(true);
                if (rects.Length == 0) return;
                Canvas.ForceUpdateCanvases();
                for (int i = 0; i < rects.Length && i < was.scroll.Count; i++) rects[i].normalizedPosition = was.scroll[i];
                return;
            }
            UiTween.PopIn(box);
        }

        /// <summary>Remove a component (edit mode included: tests).</summary>
        public static void DestroyComponent(Component c)
        {
            if (c == null) return;
            if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c);
        }

        /// <summary>Destroy that also works in edit mode (tests).</summary>
        public static void DestroyGo(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) { go.SetActive(false); go.transform.SetParent(null, false); Object.Destroy(go); }
            else Object.DestroyImmediate(go);
        }
    }

    public sealed class ModalButton
    {
        public string Label;
        public Action Action;
        public Color? Color;
        public bool KeepOpen;
        /// <summary>False: shown disabled (owner 2026-12-04: an action without the resources it needs is greyed, not tappable).</summary>
        public bool Enabled = true;
        public ModalButton(string label, Action action, Color? color = null, bool keepOpen = false) { Label = label; Action = action; Color = color; KeepOpen = keepOpen; }
    }

    public sealed class UiModal
    {
        public readonly GameObject Root;
        public RectTransform Body;
        public bool IsOpen => Root != null;
        public event Action Closed;
        public UiModal(GameObject root) { Root = root; }
        public void Close()
        {
            if (Root == null) return;
            Ui.DestroyGo(Root);
            Closed?.Invoke();
        }
    }

    public sealed class UiBar
    {
        private readonly RectTransform _fill;
        private readonly TMP_Text _label;
        public float Value { get; private set; }
        public TMP_Text Label => _label;
        public RectTransform Fill => _fill;
        /// <summary>The bar's layout rect (<see cref="Ui.Bar"/>'s "Bar").</summary>
        public RectTransform Holder { get; set; }
        public UiBar(RectTransform fill, TMP_Text label) { _fill = fill; _label = label; }

        /// <summary>Recolour the fill: the modular bar's fill theme of the colour (<see cref="RSControls.FillOf(Color)"/>), else the fill image's tint.</summary>
        public void SetColor(Color c)
        {
            var rs = _fill.GetComponentInParent<RSBar>(true);
            if (rs != null) { rs.SetFill(RSControls.FillOf(c)); return; }
            var img = _fill.GetComponent<Image>();
            if (img != null) img.color = c;
        }
        public void Set(float value, string label = null)
        {
            Value = Mathf.Clamp01(float.IsNaN(value) ? 0 : value);
            _fill.anchorMax = new Vector2(Value, 1);
            _fill.offsetMax = Vector2.zero;
            _fill.gameObject.SetActive(Value > 0.001f);
            if (_label != null && label != null) _label.text = label;
        }
    }

    public sealed class UiTabBar
    {
        public readonly List<Button> Buttons = new List<Button>();
        public int Selected { get; private set; }
        public Color Active = Theme.Accent, Inactive = Theme.PanelAlt;
        /// <summary>Draws a tab selected / idle (the kit v2 tabs swap their art); null = recolour the old buttons.</summary>
        public Action<Button, bool> Look;
        public void Select(int index)
        {
            Selected = index;
            for (int i = 0; i < Buttons.Count; i++)
            {
                if (Buttons[i] == null) continue;
                if (Look != null) Look(Buttons[i], i == index);
                else Ui.SetButtonColor(Buttons[i], i == index ? Active : Inactive);
            }
        }
    }
}
