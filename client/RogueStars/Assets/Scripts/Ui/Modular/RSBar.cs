using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>The fill themes of the tile / bar package (themes.json): health red, shield blue, rage yellow, season purple, xp green.</summary>
    public enum RSFill { Health, Shield, Rage, Season, Xp }

    /// <summary>The tile themes of the tile / bar package (themes.json): the five part rarities and the neutral skill tile.</summary>
    public enum RSTile { Common, Rare, Epic, Legendary, Mythic, Neutral }

    /// <summary>
    /// A modular progress bar (docs/design/ui-modular-controls.md "Tiles and bars"): track → fill(s) → frame, each a sliced
    /// mask-A Image with a shared ButtonMask material. The bar's rect is the frame's visible box: the art ("Art") extends
    /// 12/104 of the height above and below (the sources' transparent padding), the fill area ("Area") is the track aperture
    /// inset by the fill's rim (31 / 38 source px of 128). Values are the anchorMax.x of the value rects (the <c>UiBar</c>
    /// convention), laid out by <see cref="RSBarFill"/>. The secondary value (shield) is drawn behind the main one.
    /// </summary>
    [ExecuteAlways]
    public sealed class RSBar : UIBehaviour
    {
        /// <summary>Source geometry (px of the 1024 × 128 sources): frame visible height, fill area insets.</summary>
        public const float FrameVisible = 104, FramePad = 12, AreaInsetX = 31, AreaInsetY = 38, SourceHeight = 128;

        public RectTransform art, area;
        public Image track, frame;
        public RSBarFill value, secondary;
        public TMP_Text label;
        /// <summary>The fill area starts at least this far from the bar's left edge (bar px): the bar icon slot (KitV2.BarIcon).</summary>
        public float leftInset;

        public float Value => value != null ? value.Value : 0;

        protected override void OnEnable() { base.OnEnable(); Layout(); }
        protected override void OnRectTransformDimensionsChange() => Layout();

        public void Layout()
        {
            if (art == null || area == null) return;
            float h = art.rect.height;
            if (h <= 0) return;
            float s = h / SourceHeight;
            var min = new Vector2(Mathf.Max(AreaInsetX * s, leftInset), AreaInsetY * s);
            var max = new Vector2(-AreaInsetX * s, -AreaInsetY * s);
            if ((area.offsetMin - min).sqrMagnitude > 0.0001f || (area.offsetMax - max).sqrMagnitude > 0.0001f)
            {
                area.offsetMin = min;
                area.offsetMax = max;
            }
        }

        public void Set(float v, string text = null)
        {
            if (value != null) value.Set(v);
            if (label != null && text != null) label.text = text;
        }

        /// <summary>The secondary fill (shield behind health); &lt;= 0 hides it.</summary>
        public void SetSecondary(float v)
        {
            if (secondary == null) return;
            secondary.gameObject.SetActive(v > 0);
            secondary.Set(v);
        }

        /// <summary>Swap the main fill's theme (a shared material).</summary>
        public void SetFill(RSFill fill)
        {
            var m = RSControlTheme.Instance != null ? RSControlTheme.Instance.FillMaterial(fill) : null;
            if (m != null && value != null && value.fill != null && value.fill.material != m) value.fill.material = m;
        }
    }
}
