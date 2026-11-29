using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The three TMP material presets of a font (docs/design/ui-modular-controls.md "Text"): Plain (no outline: navy on light
    /// surfaces, or any vertex colour), Outlined (light text with the thin navy outline, like <see cref="Ui.Outlined"/>, no drop
    /// shadow) and Dim (the disabled caption: greyed face, faded outline). Few presets on purpose: each is one shared material.
    /// </summary>
    public enum KitLabelStyle { Plain, Outlined, Dim }

    /// <summary>
    /// TextMeshPro labels (owner, 2026-11-29: "apply the modular assets and the TMP everywhere": every text of the client, made
    /// by <see cref="Ui.Label"/> and the kit helpers on top of it). Dynamic SDF font assets of Paytone One (display) and Fredoka (body) in
    /// <c>Resources/Fonts/TMP</c>, built by <c>ModularControlsSetup</c>; one helper for every TMP label.
    /// </summary>
    public static class KitLabel
    {
        public const string Folder = "Fonts/TMP/";
        public const string DisplayFont = "PaytoneOne SDF", BodyFont = "Fredoka SDF";
        /// <summary>The symbol fallback (DejaVu Sans SDF) in both fonts' fallback tables: ★ ☆ ✓ ✕ → ⚒ … the kit fonts lack.</summary>
        public const string SymbolFont = "DejaVuSans SDF";

        private static TMP_FontAsset _display, _body;
        private static readonly Material[] _presets = new Material[6];

        public static TMP_FontAsset Font(bool display)
        {
            if (display) return _display != null ? _display : (_display = Resources.Load<TMP_FontAsset>(Folder + DisplayFont));
            return _body != null ? _body : (_body = Resources.Load<TMP_FontAsset>(Folder + BodyFont));
        }

        /// <summary>The preset material of a font and style (Plain = the font asset's own material).</summary>
        public static Material Preset(bool display, KitLabelStyle style)
        {
            int i = (display ? 0 : 3) + (int)style;
            if (_presets[i] != null) return _presets[i];
            var font = Font(display);
            if (font == null) return null;
            _presets[i] = style == KitLabelStyle.Plain ? font.material
                : Resources.Load<Material>(Folder + (display ? DisplayFont : BodyFont) + " " + style) ?? font.material;
            return _presets[i];
        }

        /// <summary>The asset name of a preset material ("PaytoneOne SDF Outlined").</summary>
        public static string PresetName(bool display, KitLabelStyle style) => (display ? DisplayFont : BodyFont) + " " + style;

        /// <summary>
        /// A TMP label in a layout (flexible width): <paramref name="size"/> is exact, <paramref name="display"/> picks Paytone One
        /// (else Fredoka), <paramref name="style"/> the preset. Not a raycast target; wraps unless <paramref name="wrap"/> is off.
        /// </summary>
        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color? color = null, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft,
            bool display = false, KitLabelStyle style = KitLabelStyle.Plain, string name = "Label", bool wrap = true)
        {
            var rt = Ui.Rect(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            Setup(t, text, size, color ?? Color.white, align, display, style, wrap);
            Ui.Size(rt, -1, -1, 1, 0);
            return t;
        }

        /// <summary>Configure an existing TMP text (prefab labels) like <see cref="Label"/>.</summary>
        public static void Setup(TMP_Text t, string text, float size, Color color, TextAlignmentOptions align, bool display, KitLabelStyle style, bool wrap)
        {
            var font = Font(display);
            if (font != null) t.font = font;
            var m = Preset(display, style);
            if (m != null) t.fontSharedMaterial = m;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            t.text = text ?? "";
        }

        /// <summary>Switch a label to another preset of its font.</summary>
        public static void SetStyle(TMP_Text t, KitLabelStyle style)
        {
            if (t == null) return;
            bool display = t.font == Font(true);
            var m = Preset(display, style);
            if (m != null && t.fontSharedMaterial != m) t.fontSharedMaterial = m;
        }

        /// <summary>The preset a label wears (by its shared material).</summary>
        public static KitLabelStyle StyleOf(TMP_Text t)
        {
            if (t == null) return KitLabelStyle.Plain;
            bool display = t.font == Font(true);
            var m = t.fontSharedMaterial;
            if (m != null && m == Preset(display, KitLabelStyle.Outlined)) return KitLabelStyle.Outlined;
            if (m != null && m == Preset(display, KitLabelStyle.Dim)) return KitLabelStyle.Dim;
            return KitLabelStyle.Plain;
        }

        /// <summary>The label wears the outlined preset (<see cref="Ui.Outlined"/>).</summary>
        public static bool IsOutlined(TMP_Text t) => StyleOf(t) == KitLabelStyle.Outlined;

        /// <summary>Switch a label to the display (Paytone One) or body (Fredoka) font, keeping its preset.</summary>
        public static void SetFont(TMP_Text t, bool display)
        {
            if (t == null) return;
            var style = StyleOf(t);
            var font = Font(display);
            if (font != null && t.font != font) t.font = font;
            SetStyle(t, style);
        }

        /// <summary>TMP line spacing of the display font's tight lines (the legacy 0.9 line height).</summary>
        public const float TightLines = -10f;

        /// <summary>Shrink a one-line label to fit its rect between <paramref name="min"/> and its size (TMP auto size).</summary>
        public static void Fit(TMP_Text t, float min)
        {
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = Mathf.Min(min, t.fontSize);
        }
    }
}
