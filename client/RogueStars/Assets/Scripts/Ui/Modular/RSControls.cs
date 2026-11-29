using System;
using System.Collections.Generic;
using RogueStars.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Builders of the modular controls V2 (docs/design/ui-modular-controls.md): instances of the shared prefabs from
    /// <see cref="RSControlTheme"/>, themed by swapping the shared skin (no material is ever created at runtime), wired to the
    /// native Selectable's callbacks. Labels are TMP (<see cref="KitLabel"/>). Trial: only the Settings screen uses them.
    /// </summary>
    public static class RSControls
    {
        public const float ButtonHeight = 100, ButtonFont = 40, RowHeight = 100;

        public static RSControlTheme Theme => RSControlTheme.Instance;

        /// <summary>The modular assets are built (Resources/RSControlTheme).</summary>
        public static bool Available => Theme != null;

        /// <summary>
        /// The theme of a legacy <see cref="Ui.Button"/> colour (legacy_mapping: accent / gold → gold, bad → red, good → green,
        /// premium → purple, the default button colour → blue); any other colour by hue (red, gold for orange / yellow, green,
        /// blue, purple), greyish or very dark faces (idle / off states) → gray.
        /// </summary>
        public static RSColor ColorOf(Color? legacy)
        {
            if (!legacy.HasValue) return RSColor.Blue;
            var c = legacy.Value;
            if (c == RogueStars.Client.UiKit.Theme.Bad) return RSColor.Red;
            if (c == RogueStars.Client.UiKit.Theme.Good) return RSColor.Green;
            if (c == RogueStars.Client.UiKit.Theme.Premium || c == RogueStars.Client.UiKit.Theme.Purple) return RSColor.Purple;
            if (c == RogueStars.Client.UiKit.Theme.Accent || c == RogueStars.Client.UiKit.Theme.Gold || c == RogueStars.Client.UiKit.Theme.Warn) return RSColor.Gold;
            if (c == RogueStars.Client.UiKit.Theme.Button) return RSColor.Blue;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.2f || v < 0.3f) return RSColor.Gray;
            if (h < 0.04f || h >= 0.93f) return RSColor.Red;
            if (h < 0.19f) return RSColor.Gold;
            if (h < 0.46f) return RSColor.Green;
            if (h < 0.70f) return RSColor.Blue;
            return RSColor.Purple;
        }

        /// <summary>The theme of a kit button style (Primary gold, Secondary blue, Danger red, Neutral gray, Positive green, Premium purple).</summary>
        public static RSColor ColorOf(KitButtonStyle style)
        {
            switch (style)
            {
                case KitButtonStyle.Primary: return RSColor.Gold;
                case KitButtonStyle.Danger: return RSColor.Red;
                case KitButtonStyle.Neutral: return RSColor.Gray;
                case KitButtonStyle.Positive: return RSColor.Green;
                case KitButtonStyle.Premium: return RSColor.Purple;
                default: return RSColor.Blue;
            }
        }

        /// <summary>
        /// A static modular face on an existing Image (START, the currency pill's "+", decorative bases): the skin's normal mask A
        /// and shared material, 9-sliced to the rect's height for rect. False when the modular assets are not built.
        /// </summary>
        public static bool Face(Image img, RSColor color, RSShape shape = RSShape.Rect)
        {
            var skin = Available ? Theme.Skin(color, shape) : null;
            if (img == null || skin == null) return false;
            img.sprite = skin.normal;
            img.material = skin.normalMaterial;
            img.color = Color.white;
            img.pixelsPerUnitMultiplier = 1;
            if (shape == RSShape.Rect)
            {
                img.type = Image.Type.Sliced;
                img.preserveAspect = false;
                (img.GetComponent<RSSliceFit>() ?? img.gameObject.AddComponent<RSSliceFit>()).Fit();
            }
            else
            {
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
            }
            return true;
        }

        /// <summary>
        /// A round modular button (back, help, close, settings, icon buttons) of <paramref name="size"/>, layout-friendly: the
        /// symbol by name (<paramref name="symbol"/>), else <paramref name="glyph"/> as its symbol, else the outlined
        /// <paramref name="text"/>. Named <paramref name="name"/>.
        /// </summary>
        public static RSButtonState RoundButton(Transform parent, string symbol, Sprite glyph, string text, Action onClick, RSColor color, float size, string name)
        {
            var st = Button(parent, text, onClick, color, size, size, true, symbol, size * 0.5f, name, RSShape.Round, glyph);
            var le = st.GetComponent<LayoutElement>();
            if (le != null) { le.minWidth = le.preferredWidth = size; le.minHeight = le.preferredHeight = size; }
            return st;
        }

        /// <summary>
        /// A modular button in a layout (rect: 9-sliced, round: square). <paramref name="width"/> &lt; 0 = flexible. Named
        /// "Button:" + label unless <paramref name="name"/>. The symbol (e.g. "play") sits centred alone, or left of the label.
        /// </summary>
        public static RSButtonState Button(Transform parent, string label, Action onClick, RSColor color = RSColor.Blue, float width = -1,
            float height = ButtonHeight, bool interactable = true, string symbol = null, float fontSize = ButtonFont, string name = null,
            RSShape shape = RSShape.Rect, Sprite icon = null)
        {
            var st = UnityEngine.Object.Instantiate(shape == RSShape.Rect ? Theme.rectButton : Theme.roundButton, parent, false);
            st.name = name ?? "Button:" + label;
            var rt = (RectTransform)st.transform;
            rt.sizeDelta = new Vector2(width > 0 ? width : rt.sizeDelta.x, height);
            Ui.Size(rt, width, height, width < 0 ? 1 : 0, 0);
            st.view.skin = Theme.Skin(color, shape);
            var b = st.Button;
            b.onClick.AddListener(() => Ui.LastPressed = b);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var sym = Theme.Symbol(symbol) ?? icon;
            bool hasLabel = !string.IsNullOrEmpty(label);
            if (sym != null)
            {
                var srt = st.symbol.rectTransform;
                float side = hasLabel ? height * 0.56f : Mathf.Min(height, width > 0 ? width : height) * 0.65f;
                srt.sizeDelta = new Vector2(side, side);
                if (hasLabel)
                {
                    srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0, 0.5f);
                    srt.anchoredPosition = new Vector2(20, 2);
                }
                st.SetSymbol(sym);
            }
            var t = st.label;
            t.text = label ?? "";
            t.fontSize = fontSize;
            KitLabel.Fit(t, 18);
            if (sym != null && hasLabel) t.rectTransform.offsetMin = new Vector2(20 + height * 0.56f + 6, t.rectTransform.offsetMin.y);
            b.interactable = interactable;
            st.Refresh();
            return st;
        }

        /// <summary>A settings row with the switch (on = blue knob right with the check, off = gray knob left).</summary>
        public static RSToggleState Toggle(Transform parent, string label, bool on, Action<bool> onChange, string name = null) =>
            ToggleRow(Theme.toggle, parent, label, on, onChange, name ?? "Toggle:" + label);

        /// <summary>A settings row with the checkbox (square rect base, check when on).</summary>
        public static RSToggleState Checkbox(Transform parent, string label, bool on, Action<bool> onChange, string name = null) =>
            ToggleRow(Theme.checkbox, parent, label, on, onChange, name ?? "Checkbox:" + label);

        /// <summary>A radio row (round base, dot when on) in <paramref name="group"/>.</summary>
        public static RSToggleState Radio(Transform parent, string label, bool on, ToggleGroup group, Action<bool> onChange, string name = null)
        {
            var st = ToggleRow(Theme.radio, parent, label, on, onChange, name ?? "Radio:" + label);
            st.Toggle.group = group;
            return st;
        }

        private static RSToggleState ToggleRow(RSToggleState prefab, Transform parent, string label, bool on, Action<bool> onChange, string name)
        {
            var st = UnityEngine.Object.Instantiate(prefab, parent, false);
            st.name = name;
            Ui.Size((RectTransform)st.transform, -1, RowHeight, 1, 0);
            st.label.text = label ?? "";
            KitLabel.Fit(st.label, 24);
            st.Toggle.SetIsOnWithoutNotify(on);
            st.Toggle.onValueChanged.AddListener(v => onChange?.Invoke(v));
            st.Refresh();
            return st;
        }

        /// <summary>A slider (track, fill, round handle of <paramref name="handle"/>: blue or purple).</summary>
        public static RSSliderState Slider(Transform parent, float value, Action<float> onChange, RSColor handle = RSColor.Blue, string name = "Slider")
        {
            var st = UnityEngine.Object.Instantiate(Theme.slider, parent, false);
            st.name = name;
            Ui.Size((RectTransform)st.transform, -1, 74, 1, 0);
            st.handle.skin = Theme.Skin(handle, RSShape.Round);
            st.Slider.SetValueWithoutNotify(value);
            if (onChange != null) st.Slider.onValueChanged.AddListener(v => onChange(v));
            st.Refresh();
            return st;
        }

        /// <summary>A dropdown (rect base, caption, down / up symbol; the native TMP list).</summary>
        public static RSDropdownState Dropdown(Transform parent, IList<string> options, int value, Action<int> onChange, float width = -1, string name = "Dropdown")
        {
            var st = UnityEngine.Object.Instantiate(Theme.dropdown, parent, false);
            st.name = name;
            Ui.Size((RectTransform)st.transform, width, ButtonHeight, width < 0 ? 1 : 0, 0);
            var dd = st.Dropdown;
            dd.ClearOptions();
            dd.AddOptions(new List<string>(options));
            dd.SetValueWithoutNotify(value);
            if (onChange != null) dd.onValueChanged.AddListener(v => onChange(v));
            st.Refresh();
            return st;
        }

        /// <summary>Quantity: minus, the value field, plus; clamped to [min, max].</summary>
        public static RSQuantity Quantity(Transform parent, int value, int min, int max, Action<int> onChange, string name = "Quantity")
        {
            var q = UnityEngine.Object.Instantiate(Theme.quantity, parent, false);
            q.name = name;
            Ui.Size((RectTransform)q.transform, 440, ButtonHeight, 0, 0);
            q.Min = min; q.Max = max;
            if (onChange != null) q.Changed += onChange;
            q.Set(value);
            return q;
        }

        /// <summary>Pagination: <paramref name="count"/> dots, <paramref name="selected"/> highlighted.</summary>
        public static RSPagination Pagination(Transform parent, int count, int selected, Action<int> onSelect, string name = "Pagination")
        {
            var p = UnityEngine.Object.Instantiate(Theme.pagination, parent, false);
            p.name = name;
            Ui.Size((RectTransform)p.transform, -1, 48, 1, 0);
            p.Set(count, selected, onSelect);
            return p;
        }

        /// <summary>A text field (field sprite, TMP input; body font) in a layout, flexible width.</summary>
        public static TMP_InputField Field(Transform parent, string value, string placeholder, float height = ButtonHeight, string name = "Input")
        {
            var f = UnityEngine.Object.Instantiate(Theme.textField, parent, false);
            f.name = name;
            Ui.Size((RectTransform)f.transform, -1, height, 1, 0);
            ((TMP_Text)f.placeholder).text = placeholder ?? "";
            f.text = value ?? "";
            return f;
        }

        // ---- tiles and bars (package modular_tiles_bars) ---------------------------------------------------------------

        /// <summary>The fill theme of a legacy fill colour by hue: red → health, orange / yellow → rage, green → xp, blue → shield, purple → season.</summary>
        public static RSFill FillOf(Color c)
        {
            Color.RGBToHSV(c, out float h, out float sat, out _);
            if (sat < 0.2f) return RSFill.Shield;
            if (h < 0.05f || h >= 0.92f) return RSFill.Health;
            if (h < 0.19f) return RSFill.Rage;
            if (h < 0.46f) return RSFill.Xp;
            if (h < 0.70f) return RSFill.Shield;
            return RSFill.Season;
        }

        /// <summary>The fill theme of a kit fill id (migration.json: hp_red, hp_shield_blue, hp_rage_yellow, season_bar_fill).</summary>
        public static RSFill FillOf(string kitId)
        {
            switch (kitId)
            {
                case "hp_red": return RSFill.Health;
                case "hp_shield_blue": return RSFill.Shield;
                case "season_bar_fill": return RSFill.Season;
                default: return RSFill.Rage;
            }
        }

        /// <summary>The tile theme of a kit tile id (migration.json: tile_common … tile_mythic, skill_tile, skill_tile_active); null = not covered.</summary>
        public static RSTile? TileOf(string kitId)
        {
            switch (kitId)
            {
                case "tile_common": return RSTile.Common;
                case "tile_rare": return RSTile.Rare;
                case "tile_epic": return RSTile.Epic;
                case "tile_legendary": return RSTile.Legendary;
                case "tile_mythic": return RSTile.Mythic;
                case "skill_tile": return RSTile.Neutral;
                case "skill_tile_active": return RSTile.Rare;
                default: return null;
            }
        }

        /// <summary>The tile theme of a part / reward rarity (0 Common, 1 Rare, 2 Epic, 3 Legendary, 4+ Mythic).</summary>
        public static RSTile TileOf(int rarity) =>
            rarity <= 0 ? RSTile.Common : rarity == 1 ? RSTile.Rare : rarity == 2 ? RSTile.Epic : rarity == 3 ? RSTile.Legendary : RSTile.Mythic;

        /// <summary>
        /// The universal tile on an existing Image: the tile mask A + the theme's shared material, a fixed square (Simple, preserve
        /// aspect; never stretched). False when the modular assets are not built.
        /// </summary>
        public static bool ApplyTile(Image img, RSTile tile)
        {
            var skin = Available ? Theme.Tile(tile) : null;
            if (img == null || skin == null || skin.normal == null) return false;
            img.sprite = skin.normal;
            img.material = skin.normalMaterial;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.pixelsPerUnitMultiplier = 1;
            img.color = Color.white;
            return true;
        }

        /// <summary>
        /// A modular bar filling <paramref name="holder"/> (the holder's rect = the frame's visible box): track, the
        /// <paramref name="fill"/> (+ the hidden secondary shield fill behind it), the standard or season frame, an outlined
        /// TMP label over the aperture (empty when <paramref name="label"/> is null). Null when the modular assets are not built.
        /// </summary>
        public static RSBar Bar(RectTransform holder, RSFill fill, float value, string label = null, bool season = false, float fontSize = 0, string name = "RSBar")
        {
            if (!Available || Theme.bar == null) return null;
            var bar = UnityEngine.Object.Instantiate(season && Theme.seasonBar != null ? Theme.seasonBar : Theme.bar, holder, false);
            bar.name = name;
            Ui.Stretch((RectTransform)bar.transform);
            bar.SetFill(fill);
            if (bar.label != null)
            {
                bar.label.text = label ?? "";
                float h = holder.rect.height > 1 ? holder.rect.height : 40;
                bar.label.fontSize = fontSize > 0 ? fontSize : Mathf.Clamp(h * 0.62f, 16, 44);
                KitLabel.Fit(bar.label, 12);
                bar.label.gameObject.SetActive(label != null);
            }
            bar.Set(value);
            bar.Layout();
            return bar;
        }

        /// <summary>A tile button (the universal tile of <paramref name="tile"/>, an icon, the state driver: pressed / selected / locked).</summary>
        public static RSButtonState Tile(Transform parent, RSTile tile, Sprite icon, float size, Action onClick, string name = "Tile")
        {
            if (!Available || Theme.tile == null) return null;
            var st = UnityEngine.Object.Instantiate(Theme.tile, parent, false);
            st.name = name;
            Ui.Size((RectTransform)st.transform, size, size, 0, 0);
            st.view.skin = Theme.Tile(tile);
            if (icon != null) st.SetSymbol(icon);
            var b = st.Button;
            b.onClick.AddListener(() => Ui.LastPressed = b);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            if (st.label != null) st.label.text = "";
            st.Refresh();
            return st;
        }

        /// <summary>The decorative divider (preserves its aspect).</summary>
        public static Image Divider(Transform parent, float width = 512, string name = "Divider")
        {
            var rt = Ui.Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Theme.divider;
            img.preserveAspect = true;
            img.raycastTarget = false;
            Ui.Size(rt, width, width / 8f, 0, 0);
            return img;
        }
    }
}
