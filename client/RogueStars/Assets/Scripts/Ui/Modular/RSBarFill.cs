using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// The value rect of an <see cref="RSBar"/> (anchored left in the fill area, anchorMax.x = value): lays out its sliced fill
    /// Image so the fill's visible bounds (6 / 38 px of transparent padding in the 1024 × 128 source) match the rect, never
    /// narrower than its two 30 px caps, and hides it at zero (scale 0: no graphic rebuild).
    /// </summary>
    [ExecuteAlways]
    public sealed class RSBarFill : UIBehaviour
    {
        public const float PadX = 6, PadY = 38, Visible = 52, Cap = 30;
        public Image fill;

        public float Value => ((RectTransform)transform).anchorMax.x;

        public void Set(float v)
        {
            var rt = (RectTransform)transform;
            v = Mathf.Clamp01(float.IsNaN(v) ? 0 : v);
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(v, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            Layout();
        }

        protected override void OnEnable() { base.OnEnable(); Layout(); }
        protected override void OnRectTransformDimensionsChange() => Layout();

        public void Layout()
        {
            if (fill == null) return;
            var rt = (RectTransform)transform;
            var r = rt.rect;
            if (r.height <= 0) return;
            float s = r.height / Visible;
            bool show = r.width > 0.5f;
            var f = fill.rectTransform;
            var scale = show ? Vector3.one : Vector3.zero;
            if (f.localScale != scale) f.localScale = scale;
            if (!show) return;
            var min = new Vector2(-PadX * s, -PadY * s);
            var max = new Vector2(Mathf.Max(r.width + PadX * s, (2 * Cap - PadX) * s), PadY * s);
            if (f.anchorMin != Vector2.zero || f.anchorMax != new Vector2(0, 1))
            {
                f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(0, 1); f.pivot = new Vector2(0, 0.5f);
            }
            if ((f.offsetMin - min).sqrMagnitude > 0.0001f || (f.offsetMax - max).sqrMagnitude > 0.0001f)
            {
                f.offsetMin = min;
                f.offsetMax = max;
            }
        }
    }
}
