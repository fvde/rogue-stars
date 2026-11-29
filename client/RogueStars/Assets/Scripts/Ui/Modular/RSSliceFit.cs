using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// Rect pieces (bases, overlays, field, track, fill) keep the artwork's proportions at any height: the 9-slice is scaled so the
    /// sprite's height maps to the rect's height (pixelsPerUnitMultiplier = sprite height / rect height), so corners, outlines and
    /// bevels never squash and never float. Applied on a rect change and on a sprite swap.
    /// </summary>
    [RequireComponent(typeof(Image))]
    [ExecuteAlways]
    public sealed class RSSliceFit : UnityEngine.EventSystems.UIBehaviour
    {
        private Image _image;
        private Sprite _fitted;
        private float _height;

        protected override void OnEnable() { base.OnEnable(); Fit(); }
        protected override void OnRectTransformDimensionsChange() => Fit();
        private void LateUpdate()
        {
            if (_image != null && _image.sprite != _fitted) Fit();
        }

        public void Fit()
        {
            if (_image == null) _image = GetComponent<Image>();
            var s = _image.sprite;
            float h = ((RectTransform)transform).rect.height;
            _fitted = s;
            if (s == null || h <= 0 || (_image.type != Image.Type.Sliced && _image.type != Image.Type.Tiled)) return;
            float m = s.rect.height / h;
            if (Mathf.Abs(_image.pixelsPerUnitMultiplier - m) > 0.0005f || Mathf.Abs(_height - h) > 0.01f)
            {
                _height = h;
                _image.pixelsPerUnitMultiplier = m;
            }
        }
    }
}
