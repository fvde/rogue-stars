using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// Slider (V1 recipe) on a native <see cref="Slider"/> (transition None; it moves the fill / handle anchors): the sliced track,
    /// the sliced fill (hidden at the minimum) and the round base as the handle (blue or purple skin), pressed while dragged.
    /// </summary>
    [ExecuteAlways]
    public sealed class RSSliderState : RSControlState
    {
        public RSButtonSkinView handle;
        public Graphic fill;

        public Slider Slider => (Slider)Target;

        private bool _listening;

        /// <summary>Follow the value (idempotent; also when built in edit mode, where OnEnable does not run).</summary>
        private void Listen()
        {
            if (_listening || Slider == null) return;
            _listening = true;
            Slider.onValueChanged.AddListener(OnValue);
        }

        private void OnValue(float _) => Refresh();

        protected override void Render(bool pressed, bool selected, bool interactable)
        {
            Listen();
            if (handle != null) handle.Apply(pressed, selected, interactable);
            if (fill != null && Slider != null) fill.enabled = Slider.value > Slider.minValue;
        }
    }
}
