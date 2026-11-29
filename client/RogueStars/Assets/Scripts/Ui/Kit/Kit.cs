using System;
using System.Collections.Generic;
using RogueStars.Client.World;
using TMPro;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    public enum KitTone { Card, Raised, Well }

    /// <summary>Button skin colours (the sprite slot is <c>button_&lt;name&gt;</c>, falling back to the shared <c>button</c>).</summary>
    public enum KitButtonColor { Primary, Secondary, Positive, Danger, Premium, Accent, Gold }

    /// <summary>One entry of the <see cref="Kit.BottomTabBar"/>.</summary>
    public sealed class KitTab
    {
        public string Id, Label;
        public Sprite Icon;
        /// <summary>Shows the red "!" marker (<see cref="KitV2.Badge"/>).</summary>
        public bool Badge;
        public bool Active;
        /// <summary>The tab's feature is not unlocked yet: dimmed icon with a lock (the tile keeps its place).</summary>
        public bool Locked;
        public Action OnClick;
    }

    /// <summary>
    /// The UI kit: the reusable menu pieces every redesigned screen is composed from. Procedural look today, optional
    /// sprite per piece (<see cref="KitArt"/>, docs/design/ui-kit.md). Built on <see cref="Ui"/> / <see cref="UiShapes"/> /
    /// <see cref="Theme"/>, never parallel to them.
    /// </summary>
    public static class Kit
    {
        // ---- palette of the kit (menu chrome: hub-matching plum for navigation, warm browns for cards) ----------------
        public static readonly Color NavDark = new Color32(0x2A, 0x26, 0x3E, 255);
        public static readonly Color NavBar = new Color32(0x1A, 0x16, 0x2A, 255);
        public static readonly Color NavActive = new Color32(0x7C, 0x5C, 0xE0, 255);
        public static readonly Color Ink = new Color32(0x1E, 0x16, 0x24, 255);
        public static readonly Color DotRed = new Color32(0xE5, 0x30, 0x3A, 255);

        public static Color ButtonColor(KitButtonColor c)
        {
            switch (c)
            {
                case KitButtonColor.Primary: return Theme.Accent;
                case KitButtonColor.Positive: return Theme.Good;
                case KitButtonColor.Danger: return Theme.Bad;
                case KitButtonColor.Premium: return Theme.Premium;
                case KitButtonColor.Accent: return Theme.Purple;
                case KitButtonColor.Gold: return Theme.Gold;
                default: return Theme.Button;
            }
        }

        public static Color ToneColor(KitTone t) => t == KitTone.Raised ? Theme.Header : t == KitTone.Well ? Theme.PanelAlt : Theme.Panel;

        // ---- surfaces -------------------------------------------------------------------------------------------

        /// <summary>
        /// The shared look of every kit surface: the panel sprite slot (else the rounded rectangle), a soft top-to-bottom
        /// gradient and a drop shadow. No extra child objects (layout and tests see the same hierarchy).
        /// </summary>
        public static Image Decorate(Image img, float radius, string piece = "panel", bool shadow = true, float lighten = 1.14f, float darken = 0.86f)
        {
            if (img == null) return null;
            KitArt.Skin(img, piece, radius);
            var g = img.GetComponent<KitGradient>();
            if (g == null) g = img.gameObject.AddComponent<KitGradient>();
            g.Set(new Color(lighten, lighten, lighten, 1), new Color(darken, darken, darken, 1));
            if (shadow && img.GetComponent<Shadow>() == null)
            {
                var sh = img.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, 0.32f);
                sh.effectDistance = new Vector2(0, -5);
            }
            return img;
        }

        /// <summary>A rounded kit surface (free-positioned; no layout): panel / card frame.</summary>
        public static Image Surface(Transform parent, Color fill, float radius = Theme.RadiusCard, Color? border = null, string piece = "panel", string name = "Surface")
        {
            var img = Ui.Panel(parent, fill, name);
            Decorate(img, radius, piece);
            if (border.HasValue) UiShapes.Outline(img.rectTransform, border.Value, radius, 4);
            return img;
        }

        /// <summary>Fill and rim of a <see cref="Plate"/>: near-opaque dark plum, a light rim (reads on light and dark art).</summary>
        public static readonly Color PlateFill = new Color32(0x14, 0x10, 0x22, 236);
        public static readonly Color PlateRim = new Color(1f, 0.93f, 0.78f, 0.7f);

        /// <summary>
        /// A solid backing plate for HUD pieces floating over art (battle backgrounds, the board): the near-opaque dark
        /// <see cref="PlateFill"/>, a light rim and a drop shadow, so whatever sits on it reads on every background (sprite slot
        /// <c>plate</c>). Free-positioned, no layout, never takes input.
        /// </summary>
        public static Image Plate(Transform parent, float radius = 24, string name = "Plate")
        {
            var img = Ui.Panel(parent, PlateFill, name);
            img.raycastTarget = false;
            var le = img.GetComponent<LayoutElement>() ?? img.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            Decorate(img, radius, "plate", true, 1.1f, 0.9f);
            var sh = img.GetComponent<Shadow>();
            if (sh != null) { sh.effectColor = new Color(0, 0, 0, 0.55f); sh.effectDistance = new Vector2(0, -6); }
            UiShapes.Outline(img.rectTransform, PlateRim, radius, 3);
            return img;
        }

        /// <summary>Makes a text read on any background: the one thin dark outline (<see cref="Ui.Outlined"/>, HUD labels over art).</summary>
        public static TMP_Text Legible(TMP_Text text) => text == null || KitLabel.IsOutlined(text) ? text : Ui.Outlined(text);

        /// <summary>
        /// A card: padded column on the tone's surface. Card and Raised are the kit v2 content panel (<c>grid_panel</c>,
        /// <see cref="KitV2.PanelSkin"/>: no gradient, shadow or drawn rim); Well stays the old inset well.
        /// </summary>
        public static RectTransform Card(Transform parent, KitTone tone = KitTone.Card, int padding = 24, float spacing = 10, string name = "Card")
        {
            var rt = Ui.Card(parent, ToneColor(tone), tone == KitTone.Raised ? Theme.Border : (Color?)null, Theme.RadiusCard, padding, spacing, 4, name);
            var img = rt.GetComponent<Image>();
            if (tone == KitTone.Well) { KitArt.Skin(img, "panel_well", Theme.RadiusCard); return rt; }
            foreach (var g in img.GetComponents<KitGradient>()) Ui.DestroyComponent(g);
            foreach (var sh in img.GetComponents<Shadow>()) Ui.DestroyComponent(sh);
            var border = rt.Find("Border");
            if (border != null) Ui.DestroyGo(border.gameObject);
            KitV2.PanelSkin(img);
            return rt;
        }

        /// <summary>A rarity-coloured tappable card (part tile, alien card): gradient in the rarity colour, light rim, gem top-left.</summary>
        public static Button RarityCard(Transform parent, string name, Color rarity, Action onClick, out RectTransform content,
            float radius = 30, int padding = 16, float spacing = 4, bool highlight = false, Color? rim = null, float strength = 0.3f)
        {
            var fill = Color.Lerp(Theme.Panel, rarity, strength);
            var edge = rim ?? (highlight ? Theme.Good : Color.Lerp(rarity, Color.white, 0.25f));
            var btn = Ui.CardButton(parent, name, fill, edge, onClick, out content, radius, padding, spacing);
            var img = content.GetComponent<Image>();
            var piece = KitArt.Get("card_frame") != null ? "card_frame" : "panel";
            KitArt.Skin(img, piece, radius);
            Gem(content, rarity, 26);
            return btn;
        }

        /// <summary>The rarity gem: a small faceted dot in the rarity colour in the top-left corner of <paramref name="card"/>.</summary>
        public static Image Gem(Transform card, Color rarity, float size = 26, string name = "Gem")
        {
            var g = Ui.Dot(card, rarity, size, name);
            var s = KitArt.Get("gem");
            if (s != null) g.sprite = s;
            var le = g.GetComponent<LayoutElement>();
            if (le == null) le = g.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            var rt = g.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(10, -10);
            var shine = Ui.Dot(rt, new Color(1, 1, 1, 0.55f), size * 0.38f, "Shine");
            var srt = shine.rectTransform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.34f, 0.68f);
            srt.sizeDelta = new Vector2(size * 0.38f, size * 0.38f);
            srt.anchoredPosition = Vector2.zero;
            shine.raycastTarget = false;
            UiShapes.Outline(rt, Theme.Shade(rarity, 0.45f), size / 2, 3);
            return g;
        }

        // ---- text -----------------------------------------------------------------------------------------------

        /// <summary>Display text with the one thin dark outline (<see cref="Ui.Outlined"/>: titles, numbers on art); size is exact (no theme scaling).</summary>
        public static TMP_Text Title(Transform parent, string text, int size, Color? color = null, TextAnchor align = TextAnchor.MiddleCenter, string name = "Label")
        {
            var t = Ui.Display(parent, text, size, color ?? Color.white, align, name);
            t.fontSize = size;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return Ui.Outlined(t, Ink);
        }

        // ---- buttons --------------------------------------------------------------------------------------------

        /// <summary>
        /// A kit button in one of the skin colours. Primary, Gold and Positive are the kit v2 yellow primary, Secondary, Accent
        /// and Premium the blue secondary (<see cref="KitV2.Button"/>); Danger is kit v3's red face (<see cref="KitButtonStyle.Danger"/>),
        /// under kit v2 the old code-drawn red face.
        /// </summary>
        public static Button Button(Transform parent, string text, Action onClick, KitButtonColor color = KitButtonColor.Primary, float width = -1,
            float height = Theme.ButtonHeight, bool interactable = true, int fontSize = Theme.FontNormal)
        {
            if (color == KitButtonColor.Danger && KitTheme.V3)
                return KitV2.Button(parent, text, onClick, KitButtonStyle.Danger, width, height, interactable, Mathf.Max(fontSize, 34));
            if (color != KitButtonColor.Danger)
            {
                var style = color == KitButtonColor.Primary || color == KitButtonColor.Gold || color == KitButtonColor.Positive ? KitButtonStyle.Primary : KitButtonStyle.Secondary;
                return KitV2.Button(parent, text, onClick, style, width, height, interactable, Mathf.Max(fontSize, 34));
            }
            var b = Ui.Button(parent, text, onClick, ButtonColor(color), width, height, interactable, fontSize);
            var skin = b.GetComponent<RSButtonState>() == null ? KitArt.Get("button_" + color.ToString().ToLowerInvariant()) : null;
            if (skin != null)
            {
                var face = b.targetGraphic as Image;
                if (face != null) { face.sprite = skin; face.type = Image.Type.Sliced; face.pixelsPerUnitMultiplier = 1; }
            }
            return b;
        }

        /// <summary>The screen header's back button: the kit v2 round back button (<see cref="KitV2.BackButton"/>, "BackButton").</summary>
        public static Button BackButton(Transform parent, string label, Action onBack) => KitV2.BackButton(parent, onBack);

        // ---- navigation -----------------------------------------------------------------------------------------

        /// <summary>
        /// Chip tabs (sub-tabs, filters, shop sections): the kit v2 tabs (<see cref="KitV2.Tabs"/>), labels that never wrap, the
        /// red "!" per tab. Buttons are named <c>Tab:&lt;label&gt;</c>.
        /// </summary>
        public static UiTabBar TabChips(Transform parent, IList<string> labels, int selected, Action<int> onSelect, float height = 84, IList<bool> dots = null) =>
            KitV2.Tabs(parent, labels, selected, onSelect, dots, height, "Tab:", "Row", "NotifyDot");

        /// <summary>
        /// The main tab bar along the bottom of a screen: equal tabs on a dark plum bar, the active one raised, taller and
        /// purple with a bigger label, icons from <see cref="KitTab.Icon"/> (else the label's initial), "!" badges. Returns the
        /// bar (anchored to the bottom of <paramref name="parent"/>, <paramref name="height"/> tall; the active tab rises above it).
        /// </summary>
        public static RectTransform BottomTabBar(Transform parent, IList<KitTab> tabs, float height = 150, float raise = 40)
        {
            var bar = Ui.Rect(parent, "MainTabs");
            bar.anchorMin = Vector2.zero; bar.anchorMax = new Vector2(1, 0); bar.pivot = new Vector2(0.5f, 0);
            bar.sizeDelta = new Vector2(0, height); bar.anchoredPosition = Vector2.zero;
            var bg = Ui.Panel(bar, NavBar, "Bar");
            KitArt.Skin(bg, "bottom_bar", 0);
            if (bg.sprite == UiShapes.Fill) { bg.sprite = null; bg.type = Image.Type.Simple; }
            Ui.Stretch(bg.rectTransform);
            bg.raycastTarget = true;
            int n = Mathf.Max(1, tabs.Count);
            for (int i = 0; i < tabs.Count; i++)
            {
                var t = tabs[i];
                var rt = Ui.Rect(bar, "Tab:" + t.Id);
                rt.anchorMin = new Vector2(i / (float)n, 0); rt.anchorMax = new Vector2((i + 1f) / n, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = new Vector2(5, 6); rt.offsetMax = new Vector2(-5, t.Active ? raise : -6);
                var face = Ui.Panel(rt, t.Active ? NavActive : NavDark, "Face");
                Decorate(face, 24, t.Active ? "bottom_tab_active" : "bottom_tab", false, 1.18f, 0.84f);
                Ui.Stretch(face.rectTransform);
                UiShapes.Outline(rt, t.Active ? Color.Lerp(NavActive, Color.white, 0.45f) : Theme.Shade(NavDark, 0.55f), 24, 4);
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = face;
                var cb = btn.colors; cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); cb.fadeDuration = 0; btn.colors = cb;
                if (t.OnClick != null) { var click = t.OnClick; btn.onClick.AddListener(() => click()); }
                var icon = Ui.Panel(rt, Color.white, "Icon");
                icon.raycastTarget = false;
                if (t.Icon != null)
                {
                    icon.sprite = t.Icon; icon.preserveAspect = true;
                    Ui.Stretch(icon.rectTransform, 26, 14, 26, t.Active ? 66 : 54);
                }
                else
                {
                    icon.color = new Color(0, 0, 0, 0);
                    var g = Title(rt, string.IsNullOrEmpty(t.Label) ? "" : t.Label.Substring(0, 1), 54, Color.white, TextAnchor.MiddleCenter, "Glyph");
                    Ui.Stretch(g.rectTransform, 0, 8, 0, 50);
                }
                var l = Title(rt, t.Label, t.Active ? 32 : 26, t.Active ? Color.white : new Color32(0xD8, 0xD2, 0xF0, 255), TextAnchor.LowerCenter, "Label");
                Ui.Stretch(l.rectTransform, 0, 0, 0, 8);
                KitFit.On(l, 18);
                if (t.Badge) NotifyDot(rt);
            }
            return bar;
        }

        /// <summary>The screen header's title in the kit's chunky outlined type.</summary>
        public static TMP_Text HeaderTitle(Transform parent, string text, TextAnchor align) => Title(parent, text, Theme.FontTitle, Theme.Text, align, "Title");

        // ---- headers --------------------------------------------------------------------------------------------

        /// <summary>
        /// Section header: the kit v2 section header (<see cref="KitV2.SectionHeader"/>, the <c>grid_header</c> strip with the
        /// outlined title). Named "Ribbon:" + text (the title is "Text"); <paramref name="color"/> and <paramref name="height"/>
        /// are the old ribbon's and no longer change the look.
        /// </summary>
        public static RectTransform Ribbon(Transform parent, string text, Color? color = null, float height = 88) =>
            KitV2.SectionHeader(parent, text, null, "Ribbon:" + text);

        // ---- chips and badges -----------------------------------------------------------------------------------

        /// <summary>Currency chip: icon slot (the currency's icon art) and a chunky amount on a dark pill. Tappable when <paramref name="onTap"/> is set.</summary>
        public static RectTransform CurrencyChip(Transform parent, string currencyId, string text, Action onTap = null, string name = null, float height = 60)
        {
            var rt = Ui.Rect(parent, name ?? "CurrencyChip:" + currencyId);
            var img = rt.gameObject.AddComponent<Image>();
            // kit v2's currency_pill is the same dark navy pill (outline baked in, untinted)
            if (!KitV2.Skin(img, "currency_pill"))
            {
                img.color = new Color32(0x16, 0x12, 0x2A, 255);
                Decorate(img, height / 2, "chip", false, 1.1f, 0.9f);
                UiShapes.Outline(rt, Theme.Shade(NavActive, 0.5f), height / 2, 3);
            }
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            // the icon in the one bar slot (KitV2.BarIcon, outside the layout), the amount after it
            h.padding = new RectOffset(Mathf.RoundToInt(KitV2.BarTextLeft(height)), Mathf.RoundToInt(height * 0.4f), 4, 4);
            h.spacing = 8; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            KitV2.BarIcon(rt, KitV2.CurrencyIcon(currencyId), "Icon", height);
            var t = Title(rt, text, Mathf.RoundToInt(height * 0.48f), Color.white, TextAnchor.MiddleLeft, "Amount");
            Ui.Size(t, -1, height - 8, 0, 0);
            if (onTap != null)
            {
                img.raycastTarget = true;
                var b = rt.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.onClick.AddListener(() => onTap());
            }
            else img.raycastTarget = false;
            Ui.Size(rt, -1, height, 0, 0);
            return rt;
        }

        /// <summary>Level badge ("Lv 12", "3/10"): the kit v2 status chip (<see cref="KitV2.StatusChip"/>, navy <c>timer_chip</c>).</summary>
        public static RectTransform LevelBadge(Transform parent, string text, Color? color = null, float height = 38, string name = "LevelBadge") =>
            KitV2.StatusChip(parent, text, color, Mathf.Max(height, 40), name);

        /// <summary>The red "!" marker inside the top-right corner of <paramref name="host"/> (<see cref="KitV2.Badge"/>: the one marker); never takes layout or raycasts.</summary>
        public static RectTransform NotifyDot(Transform host, float size = KitV2.BadgeSize, string name = "NotifyDot") =>
            KitV2.Badge((RectTransform)host, name, size);

        /// <summary>A round coloured badge in the top-right corner of a card (level-up arrow, check), outside its layout.</summary>
        public static RectTransform CornerBadge(Transform card, string text, Color color, string name, float size = 52)
        {
            var b = Ui.Dot(card, color, size, name);
            var le = b.GetComponent<LayoutElement>();
            if (le == null) le = b.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            var rt = b.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = new Vector2(-8, -8);
            var t = Ui.Label(b.transform, text, 26, Theme.OnAccent, TextAnchor.MiddleCenter, "BadgeText");
            t.fontStyle = FontStyles.Bold;
            Ui.Stretch(t.rectTransform);
            UiShapes.Outline(rt, Theme.Shade(color, 0.55f), size / 2, 3);
            return rt;
        }

        /// <summary>Small status pill (EQUIPPED, LOCKED, MAXED).</summary>
        public static RectTransform Pill(Transform parent, string text, Color? fill, Color textColor, string name = "Pill", float height = 36) =>
            Ui.Chip(parent, text, fill, textColor, 18, height, null, name);

        // ---- progress -------------------------------------------------------------------------------------------

        /// <summary>
        /// Progress pill: the kit v2 progress bar (<see cref="KitV2.ProgressBar"/>: navy <c>hp_frame</c>, the fill nearest to
        /// <paramref name="fill"/> of gold <c>hp_rage_yellow</c>, red <c>hp_red</c> and blue <c>hp_shield_blue</c>), the label on it.
        /// </summary>
        public static UiBar ProgressPill(Transform parent, float value, Color fill, string label = null, float height = 36) =>
            KitV2.ProgressBar(parent, value, label, KitV2.FillIdOf(fill), Mathf.Max(height, 40));

        /// <summary>
        /// A row of stat pills (icon disc + value): the stat bar under the worm and the aliens' bonus row. Entries are
        /// (key, colour, value); the icon slot is <c>stat_&lt;key&gt;</c> (else the key's abbreviation on a coloured disc).
        /// </summary>
        public static RectTransform StatPills(Transform parent, IList<(string key, string abbr, Color color, string value)> stats, string name = "StatPills")
        {
            var row = Ui.Row(parent, 64, 14, null, 0, name);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            foreach (var st in stats)
            {
                var pill = Ui.Rect(row, "Stat:" + st.key);
                Ui.Size(pill, -1, 56, 1, 0);
                var track = Ui.Panel(pill, new Color(0.05f, 0.03f, 0.08f, 0.78f), "Track");
                // kit v2's stat_bar is the same dark value pill the icon overlaps (untinted), else the tinted v1 slot
                if (!KitV2.Skin(track, "stat_bar")) Decorate(track, 28, "stat_pill", false, 1.1f, 0.9f);
                track.raycastTarget = false;
                Ui.Stretch(track.rectTransform, 28, 8, 0, 8);
                var disc = Ui.Dot(pill, st.color, 56, "Icon");
                var icon = KitArt.Get("stat_" + st.key);
                if (icon != null) { disc.sprite = icon; disc.color = Color.white; }
                var drt = disc.rectTransform;
                drt.anchorMin = drt.anchorMax = new Vector2(0, 0.5f); drt.pivot = new Vector2(0, 0.5f);
                drt.sizeDelta = new Vector2(56, 56); drt.anchoredPosition = Vector2.zero;
                UiShapes.Outline(drt, Theme.Shade(st.color, 0.5f), 28, 3);
                if (icon == null)
                {
                    var a = Title(disc.transform, st.abbr, 18, Color.white, TextAnchor.MiddleCenter, "Abbr");
                    Ui.Stretch(a.rectTransform);
                }
                var v = Title(pill, st.value, 30, Color.white, TextAnchor.MiddleCenter, "Value");
                Ui.Stretch(v.rectTransform, 56, 0, 4, 0);
                KitFit.On(v, 16);
            }
            return row;
        }

        // ---- nodes, slots, backdrops, lines ---------------------------------------------------------------------

        /// <summary>
        /// Hex node (skill tree): a rounded hexagon in <paramref name="color"/> with a rim, a glyph on top and "x/y" under it.
        /// Locked nodes are greyed; maxed nodes get a gold rim. Free-positioned; the caller adds a Button when needed.
        /// </summary>
        public static RectTransform HexNode(Transform parent, Color color, string glyph, string level, float size, bool locked, bool maxed, string name = "Node")
        {
            var root = Ui.Rect(parent, name);
            root.sizeDelta = new Vector2(size, size);
            var fillColor = locked ? new Color(0.28f, 0.26f, 0.34f, 1) : color;
            var fill = Ui.Panel(root, fillColor, "Hex");
            var s = KitArt.Get("node_hex");
            fill.sprite = s != null ? s : UiShapes.Hex;
            fill.preserveAspect = true;
            var g = fill.gameObject.AddComponent<KitGradient>();
            g.Set(new Color(1.18f, 1.18f, 1.18f, 1), new Color(0.8f, 0.8f, 0.8f, 1));
            Ui.Stretch(fill.rectTransform);
            var ring = Ui.Panel(root, maxed ? Theme.Gold : Theme.Shade(fillColor, 0.45f), "Rim");
            var rs = KitArt.Get("node_hex_ring");
            ring.sprite = rs != null ? rs : UiShapes.HexRing;
            ring.preserveAspect = true; ring.raycastTarget = false;
            Ui.Stretch(ring.rectTransform);
            var gt = Title(root, glyph ?? "", Mathf.RoundToInt(size * 0.34f), locked ? new Color(1, 1, 1, 0.5f) : Color.white, TextAnchor.MiddleCenter, "Glyph");
            Ui.Stretch(gt.rectTransform, 0, size * 0.12f, 0, size * 0.3f);
            if (!string.IsNullOrEmpty(level))
            {
                var lt = Title(root, level, Mathf.RoundToInt(size * 0.2f), Color.white, TextAnchor.MiddleCenter, "Level");
                Ui.Stretch(lt.rectTransform, 0, size * 0.62f, 0, size * 0.1f);
                KitFit.On(lt, 12);
            }
            return root;
        }

        /// <summary>
        /// Reward slot: the kit v2 reward slot (<see cref="KitV2.RewardSlot"/>): the rarity tile nearest to <paramref name="rim"/>
        /// (Common without one), icon, amount and state (open, ready, claimed, locked). Named <paramref name="name"/>.
        /// </summary>
        public static RectTransform RewardSlot(Transform parent, Sprite icon, string amount, float size, string state = "open", Color? rim = null, string name = "RewardSlot") =>
            KitV2.RewardSlot(parent, icon, amount, size, KitV2.RarityOfColor(rim), state, name);

        /// <summary>A stretched backdrop behind a screen or a stage (<paramref name="piece"/> slot, else a vertical gradient).</summary>
        public static Image Backdrop(Transform parent, string piece, Color top, Color bottom, string name = "Backdrop")
        {
            var img = Ui.Panel(parent, Color.white, name);
            var s = KitArt.Get(piece);
            if (s != null) { img.sprite = s; img.type = Image.Type.Simple; img.preserveAspect = false; }
            var g = img.gameObject.AddComponent<KitGradient>();
            g.Set(s != null ? Color.white : top, s != null ? Color.white : bottom);
            if (s == null) img.color = Color.white;
            img.raycastTarget = false;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            Ui.Stretch(img.rectTransform);
            img.transform.SetAsFirstSibling();
            return img;
        }

        /// <summary>
        /// A full-frame picture (kit slot <paramref name="piece"/>, e.g. <c>backdrop_aliens</c>) covering <paramref name="frame"/>
        /// without stretching: scaled to fill, cropped to the frame's own (rounded) shape. <paramref name="focusY"/> is the
        /// picture's height fraction (from the bottom) kept in view where the frame is wider than the picture. Null without art.
        /// </summary>
        public static Image CoverArt(Image frame, string piece, float focusY = 0.5f)
        {
            var s = KitArt.Get(piece);
            if (s == null || frame == null) return null;
            if (frame.GetComponent<Mask>() == null) frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var img = Ui.Panel(frame.transform, Color.white, "BackdropArt");
            img.sprite = s; img.type = Image.Type.Simple; img.raycastTarget = false;
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            img.rectTransform.pivot = new Vector2(0.5f, focusY);
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = s.rect.width / s.rect.height;
            img.transform.SetAsFirstSibling();
            return img;
        }

        /// <summary>A straight connector between two points of <paramref name="area"/> (anchored bottom-left); skill-tree and progress-track lines.</summary>
        public static Image Line(RectTransform area, Vector2 a, Vector2 b, float thickness, Color color, string name = "Line")
        {
            var img = Ui.Panel(area, color, name);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            var d = b - a;
            rt.sizeDelta = new Vector2(d.magnitude, thickness);
            rt.anchoredPosition = (a + b) / 2;
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            return img;
        }
    }
}
