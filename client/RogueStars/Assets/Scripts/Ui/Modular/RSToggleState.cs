using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// Toggle, checkbox and radio (V1 recipes) on a native <see cref="Toggle"/> (transition None; it owns isOn, onValueChanged,
    /// a ToggleGroup for radios). The box is a modular base: on = <see cref="onSkin"/> + the mark (check / dot), off =
    /// <see cref="offSkin"/>; locked = not interactable + the lock as the mark. The switch (<see cref="slide"/>) is a track with
    /// the round base as its knob, moved between the ends.
    /// </summary>
    [ExecuteAlways]
    public sealed class RSToggleState : RSControlState
    {
        public RSButtonSkinView box;
        public RSButtonSkin onSkin, offSkin;
        public Image mark;
        public Sprite markSprite, lockSprite;
        public TMP_Text label;
        /// <summary>Switch: move <see cref="box"/> (the knob) to the right end while on.</summary>
        public bool slide;
        public float knobInset = 4;

        public Toggle Toggle => (Toggle)Target;

        private bool _listening;

        /// <summary>Follow the value (idempotent; also when built in edit mode, where OnEnable does not run).</summary>
        private void Listen()
        {
            if (_listening || Toggle == null) return;
            _listening = true;
            Toggle.onValueChanged.AddListener(OnValue);
        }

        private void OnValue(bool _) => Refresh();

        protected override void Render(bool pressed, bool selected, bool interactable)
        {
            Listen();
            bool on = Toggle != null && Toggle.isOn;
            if (box != null)
            {
                box.skin = on ? onSkin : offSkin;
                box.Apply(pressed, selected, interactable);
                if (slide)
                {
                    var k = (RectTransform)box.transform;
                    float x = on ? 1 : 0;
                    if (k.anchorMin.x != x || k.pivot.x != x)
                    {
                        k.anchorMin = new Vector2(x, k.anchorMin.y);
                        k.anchorMax = new Vector2(x, k.anchorMax.y);
                        k.pivot = new Vector2(x, k.pivot.y);
                    }
                    k.anchoredPosition = new Vector2(on ? -knobInset : knobInset, k.anchoredPosition.y);
                }
            }
            if (mark != null)
            {
                var s = Locked ? lockSprite : on ? markSprite : null;
                if (mark.sprite != s) mark.sprite = s;
                mark.enabled = s != null;
            }
            FadeLabel(label, interactable);
        }
    }
}
