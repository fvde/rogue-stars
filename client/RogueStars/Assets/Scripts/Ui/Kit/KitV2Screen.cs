using System;
using System.Collections.Generic;
using TMPro;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The shared chrome of every secondary screen in kit v2 (docs/design/ui-kit-v2-migration.md, "Scaffold"): the screen
    /// top bar (the home's navy <c>topbar</c> with a round back button, the title, the round "?" and the currency pills), the
    /// round buttons, section headers, content panels, list rows, cards, tabs and progress bars. Everything here is built from
    /// approved kit pieces (loaded by id, <see cref="KitArt.Get"/>) with the board fallback when a file is missing, and follows
    /// the kit's layout rules (<see cref="BarIcon"/>, <see cref="IconLabel"/>, <see cref="Badge"/>). Pieces that live in a
    /// layout (panels, rows, tabs, buttons) size themselves with a <see cref="LayoutElement"/>; the top bar is placed in a
    /// 1080-wide design rect like the home's.
    /// </summary>
    public static partial class KitV2
    {
        // ---- the screen top bar -----------------------------------------------------------------------------------

        /// <summary>Height of a secondary screen's top bar (board px; the home's height, so every screen's bar lines up).</summary>
        public const float ScreenBarDesign = 237;

        /// <summary>Side of the round buttons in the top bar (back, "?", close) and their margin from the screen edge.</summary>
        public const float RoundButtonSize = 104, ScreenBarMargin = 24;

        /// <summary>Title size and the y of the bar's two rows (back / title / "?" row, pills row).</summary>
        public const float ScreenTitleSize = 58, ScreenBarRow1 = 26, ScreenBarRow2 = 142, ScreenBarPillHeight = 69;

        /// <summary>What <see cref="ScreenBar"/> built (the screen keeps the title / subtitle texts up to date).</summary>
        public sealed class ScreenBarParts
        {
            public Button Back, Help;
            public TMP_Text Title, Subtitle;
            /// <summary>The row the currency pills go in (1080 × 95 at the bar's second row, right-aligned pills).</summary>
            public RectTransform Pills;
        }

        /// <summary>
        /// A secondary screen's top bar in a 1080 × <see cref="ScreenBarDesign"/> design rect (board px, y down): the navy band
        /// (<see cref="TopBand"/>, the home's), the round back button top-left (none when <paramref name="onBack"/> is null), the
        /// title in the screen's display type next to it (shrinks, then ends in "…"), the round "?" top-right (none when
        /// <paramref name="onHelp"/> is null), the optional subtitle and an empty pills row (<see cref="ScreenBarParts.Pills"/>)
        /// that <see cref="ScreenBarPills"/> or the app's resource bar fills.
        /// </summary>
        public static ScreenBarParts ScreenBar(RectTransform design, string title, Action onBack, Action onHelp, string subtitle = null)
        {
            var parts = new ScreenBarParts();
            TopBand(design);
            float x = ScreenBarMargin, right = DesignWidth - ScreenBarMargin;
            if (onBack != null)
            {
                parts.Back = BackButton(design, onBack);
                At((RectTransform)parts.Back.transform, x, ScreenBarRow1, RoundButtonSize, RoundButtonSize);
                x += RoundButtonSize + 20;
            }
            if (onHelp != null)
            {
                parts.Help = HelpButton(design, onHelp);
                At((RectTransform)parts.Help.transform, right - RoundButtonSize, ScreenBarRow1, RoundButtonSize, RoundButtonSize);
            }
            float titleRight = right - RoundButtonSize - 20;
            parts.Title = Text(design, title ?? "", x, ScreenBarRow1, titleRight - x, RoundButtonSize, ScreenTitleSize, Color.white, TextAnchor.MiddleLeft, "Title");
            KitFit.On(parts.Title, 34).Ellipsis = true;
            parts.Subtitle = Text(design, subtitle ?? "", ScreenBarMargin, ScreenBarRow2, 420, ScreenBarPillHeight, 30, SubtitleInk, TextAnchor.MiddleLeft, "Subtitle");
            KitFit.On(parts.Subtitle, 20).Ellipsis = true;
            parts.Subtitle.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));
            parts.Pills = Place(design, "Pills", 0, ScreenBarRow2, DesignWidth, ScreenBarDesign - ScreenBarRow2 - 8);
            return parts;
        }

        /// <summary>The pale lavender of secondary text on navy (subtitles, timers).</summary>
        public static readonly Color SubtitleInk = new Color32(0xC9, 0xCF, 0xF5, 255);

        /// <summary>One currency pill of a top bar (<see cref="ScreenBarPills"/>).</summary>
        public sealed class PillSpec
        {
            public string Id;
            public Sprite Icon;
            public string Amount;
            public Action OnPlus;
            /// <summary>Wider pill with a regen timer under it ("Timer:" + id).</summary>
            public bool Timer;
        }

        /// <summary>Width of a pill in the top bar (one with a regen timer is wider, like the home's).</summary>
        public static float PillWidth(bool timer) => timer ? 235 : 210;

        /// <summary>
        /// The currency pills of a top bar, right-aligned in <paramref name="row"/> (the bar's pills row), 16 apart, ending at
        /// the right margin: <see cref="CurrencyPill"/> named "ChipBg:" + id with its amount "Chip:" + id (the app bar's names,
        /// fly-to targets) and a regen timer "Timer:" + id under a timed one. Returns the pills' left edge (board px).
        /// </summary>
        public static float ScreenBarPills(RectTransform row, IList<PillSpec> pills, Action<TMP_Text, string> live = null)
        {
            float x = DesignWidth - ScreenBarMargin + 16;
            foreach (var p in pills) x -= PillWidth(p.Timer) + 16;
            float left = x;
            foreach (var p in pills)
            {
                float w = PillWidth(p.Timer);
                var cell = Place(row, "Cell:" + p.Id, x, 0, w, ScreenBarPillHeight + 26);
                var pill = CurrencyPill(cell, 0, 0, w, p.Icon, p.Amount ?? "", p.OnPlus, "ChipBg:" + p.Id);
                var amount = pill.Find("Amount").GetComponent<TMP_Text>();
                amount.name = "Chip:" + p.Id;
                live?.Invoke(amount, p.Id);
                if (p.Timer)
                {
                    var timer = Text(cell, "", 0, ScreenBarPillHeight, w, 26, 22, SubtitleInk, TextAnchor.MiddleCenter, "Timer:" + p.Id);
                    live?.Invoke(timer, "timer:" + p.Id);
                }
                x += w + 16;
            }
            return left;
        }

        // ---- round buttons ------------------------------------------------------------------------------------------

        /// <summary>
        /// THE round button (<c>round_button</c>: a navy disc; back, "?", close, settings): <paramref name="glyph"/> (60 % of the
        /// disc) or the outlined <paramref name="text"/>. Layout-friendly (preferred size = <paramref name="size"/>); place it on a
        /// board with <see cref="At"/>. Named <paramref name="name"/>.
        /// </summary>
        public static Button RoundButton(Transform parent, Sprite glyph, string text, Action onClick, float size = RoundButtonSize, string name = "RoundButton")
        {
            if (RSControls.Available) return RSControls.RoundButton(parent, null, glyph, text, onClick, RSColor.Blue, size, name).Button;
            var img = Circle(parent, "round_button", 0, 0, size, BarFill, (Ink, size * 0.066f));
            img.name = name;
            var rt = img.rectTransform;
            var le = rt.GetComponent<LayoutElement>();
            le.ignoreLayout = false; le.preferredWidth = le.minWidth = le.preferredHeight = le.minHeight = size;
            if (glyph != null) Icon(rt, glyph, size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f, "Glyph");
            else if (!string.IsNullOrEmpty(text)) Text(rt, text, 0, -size * 0.02f, size, size, size * 0.56f, Color.white, TextAnchor.MiddleCenter, "Glyph");
            return Tap(rt, onClick);
        }

        /// <summary>The round back button: <see cref="RoundButton"/> with the code-drawn white chevron ("BackButton").</summary>
        public static Button BackButton(Transform parent, Action onBack, float size = RoundButtonSize)
        {
            var arrow = KitArt.Get("icon_back"); // the owner's arrow glyph (2026-11-30 icon set) on the round button
            if (RSControls.Available) return RSControls.RoundButton(parent, arrow != null ? null : "back", arrow, null, onBack, RSColor.Blue, size, "BackButton").Button;
            var v3 = V3Icon("back");
            if (v3 != null) return IconButton(parent, v3, onBack, size, "BackButton");
            var b = RoundButton(parent, null, null, onBack, size, "BackButton");
            Chevron((RectTransform)b.transform, size, "Glyph");
            return b;
        }

        /// <summary>The round "?" button (feature help; "HelpButton").</summary>
        public static Button HelpButton(Transform parent, Action onHelp, float size = RoundButtonSize) =>
            KitArt.Get("icon_help") is Sprite help ? IconButton(parent, help, onHelp, size, "HelpButton") // the owner's "?" disc (2026-11-30)
            : RSControls.Available ? RSControls.RoundButton(parent, null, null, "?", onHelp, RSColor.Blue, size, "HelpButton").Button
            : V3Icon("help") is Sprite v3 ? IconButton(parent, v3, onHelp, size, "HelpButton") : RoundButton(parent, null, "?", onHelp, size, "HelpButton");

        /// <summary>The round close button: <see cref="RoundButton"/> with a code-drawn white cross ("CloseButton").</summary>
        public static Button CloseButton(Transform parent, Action onClose, float size = 84)
        {
            if (RSControls.Available) return RSControls.RoundButton(parent, "close", null, null, onClose, RSColor.Red, size, "CloseButton").Button;
            var v3 = V3Icon("close");
            if (v3 != null) return IconButton(parent, v3, onClose, size, "CloseButton");
            var b = RoundButton(parent, null, null, onClose, size, "CloseButton");
            var rt = (RectTransform)b.transform;
            for (int i = 0; i < 2; i++) GlyphBar(rt, size * 0.5f, size * 0.12f, i == 0 ? 45 : -45, Vector2.zero, "Cross" + i);
            return b;
        }

        /// <summary>A kit v3 UI icon (<c>03_icons/&lt;name&gt;</c>: back, help, close, settings, mail…) while <see cref="KitTheme.V3"/> is on, else null.</summary>
        public static Sprite V3Icon(string name) => KitTheme.V3 ? Kit3Art.Get(Kit3Art.Icons + name) : null;

        /// <summary>
        /// A kit v3 icon that is itself a button (back: the blue octagon with the chevron, help: the "?" disc, close: the red
        /// octagon with the cross), drawn whole with its aspect, <paramref name="size"/> square, layout-friendly like
        /// <see cref="RoundButton"/>. Named <paramref name="name"/>.
        /// </summary>
        public static Button IconButton(Transform parent, Sprite art, Action onClick, float size, string name)
        {
            var rt = Place(parent, name, 0, 0, size, size);
            var le = rt.GetComponent<LayoutElement>();
            le.ignoreLayout = false; le.preferredWidth = le.minWidth = le.preferredHeight = le.minHeight = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = art; img.preserveAspect = true; img.color = Color.white;
            return Tap(rt, onClick);
        }

        /// <summary>A "&lt;" chevron of two rounded white bars (navy rim) centred in a round button.</summary>
        private static void Chevron(RectTransform owner, float size, string name)
        {
            var holder = Ui.Rect(owner, name);
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(size * 0.5f, size * 0.5f);
            holder.anchoredPosition = new Vector2(-size * 0.04f, 0);
            float len = size * 0.3f, th = size * 0.12f, d = len * 0.34f;
            GlyphBar(holder, len, th, 45, new Vector2(0, d), "Upper");
            GlyphBar(holder, len, th, -45, new Vector2(0, -d), "Lower");
        }

        private static void GlyphBar(RectTransform parent, float len, float thickness, float angle, Vector2 pos, string name)
        {
            var rim = Ui.Rect(parent, name);
            rim.anchorMin = rim.anchorMax = new Vector2(0.5f, 0.5f);
            rim.sizeDelta = new Vector2(len + 4, thickness + 4);
            rim.anchoredPosition = pos;
            rim.localRotation = Quaternion.Euler(0, 0, angle);
            var ri = rim.gameObject.AddComponent<Image>();
            ri.raycastTarget = false; UiShapes.Round(ri, (thickness + 4) / 2); ri.color = Ink;
            var bar = Ui.Rect(rim, "Bar");
            Ui.Stretch(bar, 2, 2, 2, 2);
            var bi = bar.gameObject.AddComponent<Image>();
            bi.raycastTarget = false; UiShapes.Round(bi, thickness / 2); bi.color = Color.white;
        }

        // ---- section header and content panel ---------------------------------------------------------------------------

        /// <summary>Kit v3: the section title's inset (clear of the hologram brackets) and the rim a panel's / dialog's title band sits inside (board px).</summary>
        public const int SectionInsetV3 = 60, PanelRimV3 = 16;

        /// <summary>Height of a <see cref="SectionHeader"/> and of a panel's / dialog's title band.</summary>
        public const float SectionHeight = 96, PanelRadius = 30;

        /// <summary>
        /// A section header in a layout (replaces the old ribbon): the dark <c>grid_header</c> strip (9-slice) with the outlined
        /// title left-aligned and an optional right-hand text (a count, a timer: "Right"). Named <paramref name="name"/>; the
        /// title is "Text".
        /// </summary>
        public static RectTransform SectionHeader(Transform parent, string text, string right = null, string name = null)
        {
            var rt = Ui.Rect(parent, name ?? "Section:" + text);
            Ui.Size(rt, -1, SectionHeight, 1, 0);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (!Skin(img, "grid_header")) Fallback(img, GridHeader, PanelRadius, 5.3f, Ink);
            var t = Kit.Title(rt, text, 44, Color.white, TextAnchor.MiddleLeft, "Text");
            float inX = Kit3Art.IsV3(img.sprite) ? SectionInsetV3 : 32; // kit v3: clear of the hologram's corner brackets
            Ui.Stretch(t.rectTransform, inX, 0, string.IsNullOrEmpty(right) ? inX : 300, 0);
            KitFit.On(t, 26);
            if (!string.IsNullOrEmpty(right))
            {
                var r = Kit.Title(rt, right, 34, SubtitleInk, TextAnchor.MiddleRight, "Right");
                Ui.Stretch(r.rectTransform, 0, 0, inX, 0);
                r.rectTransform.anchorMin = new Vector2(1, 0); r.rectTransform.pivot = new Vector2(1, 0.5f);
                r.rectTransform.sizeDelta = new Vector2(280, 0);
            }
            return rt;
        }

        /// <summary>
        /// A content panel in a layout: the warm brown <c>grid_panel</c> (9-slice 30) holding a padded column (returned, named
        /// "Content"); with a <paramref name="title"/> the panel starts with the <c>grid_header</c> title band ("Header", flush
        /// with the panel's top). The panel itself is <paramref name="name"/>.
        /// </summary>
        public static RectTransform Panel(Transform parent, string title = null, int padding = 28, float spacing = 14, string name = "Panel")
        {
            var rt = Ui.Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            PanelSkin(img);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            int rim = Kit3Art.IsV3(img.sprite) ? PanelRimV3 : 0; // kit v3: the title band sits inside the steel rim
            v.padding = new RectOffset(rim, rim, rim, padding);
            v.spacing = 0;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            if (!string.IsNullOrEmpty(title)) SectionHeader(rt, title, null, "Header");
            var content = Ui.Column(rt, spacing, 0, null, "Content");
            content.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(padding, padding, padding, 0);
            return content;
        }

        /// <summary>The panel look on an existing image: <c>grid_panel</c>, else the board's brown rounded box with a navy rim.</summary>
        public static Image PanelSkin(Image img)
        {
            if (!Skin(img, "grid_panel")) Fallback(img, GridPanel, PanelRadius, 5.3f, Ink);
            return img;
        }

        // ---- list rows and cards -------------------------------------------------------------------------------------------

        /// <summary>Height of a <see cref="ListRow"/> (board px) and the side of its icon tile.</summary>
        public const float ListRowHeight = 164, ListRowIcon = 124;

        /// <summary>
        /// A list row (quests, mail, offers, members): the beige <c>feature_band</c> (9-slice 40), an icon on a rarity tile on
        /// the left ("Tile", <paramref name="tileRarity"/> &lt; 0 = the icon alone), the outlined title and the detail line in navy
        /// ink, and a right-hand slot (returned as <paramref name="right"/>, a right-aligned row for a button or a value). Named
        /// <paramref name="name"/>; tappable when <paramref name="onTap"/> is set.
        /// </summary>
        public static RectTransform ListRow(Transform parent, Sprite icon, string title, string detail, out RectTransform right,
            int tileRarity = 0, Action onTap = null, string name = "Row", float height = ListRowHeight)
        {
            var rt = Ui.Rect(parent, name);
            Ui.Size(rt, -1, height, 1, 0);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = onTap != null;
            if (!Skin(img, "feature_band")) Fallback(img, Band, 40, 5.3f, Ink, Theme.Hex(0xD9C08C));
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(20, 24, 16, 20);
            h.spacing = 20;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            float side = Mathf.Min(ListRowIcon, height - 36);
            if (icon != null || tileRarity >= 0)
            {
                var slot = Ui.Rect(rt, "Tile");
                Ui.Size(slot, side, side, 0, 0);
                if (tileRarity >= 0)
                {
                    var tile = slot.gameObject.AddComponent<Image>();
                    tile.raycastTarget = false;
                    SkinRarityTile(tile, tileRarity, 24, 5.3f);
                }
                if (icon != null)
                {
                    float pad = tileRarity >= 0 ? side * 0.16f : 0;
                    Icon(slot, KitArt.Opaque(icon), pad, pad, side - 2 * pad, side - 2 * pad, "Icon");
                }
            }
            var texts = Ui.Column(rt, 2, 0, null, "Texts");
            Ui.Size(texts, -1, -1, 1, 0);
            texts.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var t = Kit.Title(texts, title ?? "", 40, Color.white, TextAnchor.MiddleLeft, "Title");
            Ui.Size(t, -1, LabelHeight(40), 1, 0);
            KitFit.On(t, 24).Ellipsis = true;
            if (!string.IsNullOrEmpty(detail))
            {
                var d = Ui.Label(texts, detail, 26, BodyInk, TextAnchor.UpperLeft, "Detail");
                d.textWrappingMode = TextWrappingModes.Normal;
            }
            right = Ui.Rect(rt, "Right");
            var rl = right.gameObject.AddComponent<HorizontalLayoutGroup>();
            rl.spacing = 12; rl.childAlignment = TextAnchor.MiddleRight;
            rl.childControlWidth = rl.childControlHeight = true; rl.childForceExpandWidth = rl.childForceExpandHeight = false;
            Ui.Size(right, -1, height - 36, 0, 0);
            if (onTap != null) Tap(rt, onTap);
            return rt;
        }

        /// <summary>Body text of the list rows: navy on kit v2's beige band, pale lavender on kit v3's navy frame.</summary>
        public static Color BodyInk => KitTheme.V3 ? SubtitleInk : BodyInkV2;

        /// <summary>Kit v2's navy body ink (on the beige band).</summary>
        public static readonly Color BodyInkV2 = Theme.Hex(0x3A2E4A);

        /// <summary>
        /// A tile card for grids (heroes, mounts, buildings, features): the navy <c>nav_tile</c> (9-slice 56) with the icon over
        /// its label as one group (<see cref="IconLabel"/>), optional "!" badge and lock (<see cref="LockedIcon"/>). Layout
        /// size <paramref name="w"/> × <paramref name="h"/>; named <paramref name="name"/>.
        /// </summary>
        public static RectTransform Card(Transform parent, Sprite icon, string label, Action onTap, float w = 236, float h = 260,
            bool badge = false, bool locked = false, bool active = false, string name = "Card")
        {
            var rt = Ui.Rect(parent, name);
            Ui.Size(rt, w, h, 0, 0);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (active) { if (!Skin(img, "nav_tile_active")) Fallback(img, Purple.top, 26.7f, 6.7f, Ink, Purple.bottom); }
            else if (!Skin(img, "nav_tile")) Fallback(img, NavTile, 26.7f, 6.7f, Ink);
            var (ic, lb) = IconLabel(rt, icon, label, 0, 0, w, h, h * 0.58f, 32, 18, 14);
            if (locked) { LockedIcon(rt, ic); lb.color = LockedLabel; }
            if (badge && !locked) Badge(rt);
            if (onTap != null) Tap(rt, onTap);
            return rt;
        }

        // ---- tabs ------------------------------------------------------------------------------------------------------------

        /// <summary>Height of the kit tabs (board px).</summary>
        public const float TabHeight = 104;

        /// <summary>
        /// Tabs (the worm screen's Parts / Levels / Stats look): equal tabs in a row, the selected one <c>tab_active</c>
        /// (orange), the others <c>tab_inactive</c> (purple), both 9-sliced with square bottoms that sit on the panel under them;
        /// outlined labels that never wrap; the red "!" (<see cref="Badge"/>) per tab. Buttons are named
        /// <paramref name="prefix"/> + label. Returns a <see cref="UiTabBar"/> whose Select swaps the art.
        /// </summary>
        public static UiTabBar Tabs(Transform parent, IList<string> labels, int selected, Action<int> onSelect, IList<bool> badges = null,
            float height = TabHeight, string prefix = "Tab:", string name = "Tabs", string badgeName = "Badge")
        {
            var row = Ui.Row(parent, height, 8, null, 0, name);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childForceExpandWidth = true; hl.childAlignment = TextAnchor.LowerCenter;
            var bar = new UiTabBar();
            bar.Look = (b, on) => TabLook(b, on);
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                if (RSControls.Available)
                {
                    // rollout A: a modular rect button per tab (selected = blue + the selection overlay, idle = gray)
                    var st = RSControls.Button(row, labels[i], () => { bar.Select(index); onSelect?.Invoke(index); }, RSColor.Gray, -1, height, true, null, 40, prefix + labels[i]);
                    KitLabel.Fit(st.label, 20);
                    bar.Buttons.Add(st.Button);
                    if (badges != null && i < badges.Count && badges[i]) Badge((RectTransform)st.transform, badgeName);
                    continue;
                }
                var rt = Ui.Rect(row, prefix + labels[i]);
                Ui.Size(rt, -1, height, 1, 0);
                var img = rt.gameObject.AddComponent<Image>();
                var b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                var colors = b.colors; colors.pressedColor = new Color(0.85f, 0.85f, 0.85f); colors.fadeDuration = 0; b.colors = colors;
                b.onClick.AddListener(() => { bar.Select(index); onSelect?.Invoke(index); });
                var t = Kit.Title(rt, labels[i], 40, Color.white, TextAnchor.MiddleCenter, "Label");
                Ui.Stretch(t.rectTransform, 12, 0, 12, 6);
                KitFit.On(t, 20);
                bar.Buttons.Add(b);
                if (badges != null && i < badges.Count && badges[i]) Badge(rt, badgeName);
            }
            bar.Select(selected);
            return bar;
        }

        /// <summary>The selected / idle look of one kit tab (sprite or the board's orange / purple fallback).</summary>
        public static void TabLook(Button b, bool on)
        {
            if (b == null) return;
            var rs = b.GetComponent<RSButtonState>();
            if (rs != null)
            {
                rs.SetSkin(RSControls.Theme.Skin(on ? RSColor.Blue : RSColor.Gray, RSShape.Rect));
                rs.Selected = on;
                return;
            }
            var img = b.targetGraphic as Image;
            if (img == null) return;
            var g = img.GetComponent<KitGradient>();
            if (g != null) UnityEngine.Object.DestroyImmediate(g);
            img.color = Color.white;
            if (!Skin(img, on ? "tab_active" : "tab_inactive"))
            {
                Color top = on ? Orange.top : TabInactive, bottom = on ? Orange.bottom : Theme.Shade(TabInactive, 0.8f);
                Fallback(img, top, 24, 0, null, bottom);
            }
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = on ? Color.white : new Color(1, 1, 1, 0.82f);
        }

        // ---- progress ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A progress bar in a layout: the navy <c>hp_frame</c> with a coloured fill (<c>hp_rage_yellow</c> gold by default,
        /// <c>hp_red</c>, <c>hp_shield_blue</c>) and the outlined value text centred on it. Returns a <see cref="UiBar"/> (Set
        /// moves the fill). <paramref name="icon"/> sits in the bar icon slot (<see cref="BarIcon"/>), on top of the fill.
        /// </summary>
        public static UiBar ProgressBar(Transform parent, float value, string label = null, string fillId = "hp_rage_yellow", float height = 52,
            Sprite icon = null, string name = "Bar")
        {
            var holder = Ui.Rect(parent, name);
            Ui.Size(holder, -1, height, 1, 0);
            var colors = fillId == "hp_red" ? HpRed : fillId == "hp_shield_blue" ? ShieldBlue : RageYellow;
            float inset = height * 0.14f;
            var fill = Bar(holder, fillId, colors, height / 2, inset, inset, height / 2 - inset);
            if (icon != null) BarIcon(holder, icon, "Icon", height); // on top of the fill's left end; the fill spans the whole bar
            TMP_Text text = null;
            if (label != null)
            {
                text = Kit.Title(holder, label, Mathf.RoundToInt(height * 0.56f), Color.white, TextAnchor.MiddleCenter, "Label");
                Ui.Stretch(text.rectTransform, icon != null ? BarTextLeft(height) : 8, 0, 8, 0);
                KitFit.On(text, 14);
            }
            var bar = new UiBar(fill, text) { Holder = holder };
            bar.Set(value, label);
            return bar;
        }
    }
}
