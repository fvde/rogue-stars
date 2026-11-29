using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// Dropdown (V1 recipe) on a native <see cref="TMP_Dropdown"/> (transition None): the rect
    /// base, the caption and the down symbol, the up symbol while the list is open. The open list is the native template
    /// (ScrollRect, field-sprite frame) with reusable rows: each row a <see cref="RSToggleState"/> on the rect base.
    /// </summary>
    [ExecuteAlways]
    public sealed class RSDropdownState : RSControlState
    {
        public RSButtonSkinView view;
        public Image arrow;
        public Sprite downSprite, upSprite;
        private bool _open;

        public TMP_Dropdown Dropdown => (TMP_Dropdown)Target;

        public bool IsOpen => Dropdown != null && Dropdown.IsExpanded;

        protected override void LateUpdate()
        {
            if (IsOpen != _open) Refresh();
            base.LateUpdate();
        }

        protected override void Render(bool pressed, bool selected, bool interactable)
        {
            _open = IsOpen;
            if (view != null) view.Apply(pressed, selected || _open, interactable);
            if (arrow != null)
            {
                var s = _open ? upSprite : downSprite;
                if (arrow.sprite != s) arrow.sprite = s;
                Fade(arrow, interactable);
            }
            if (Dropdown != null) FadeLabel(Dropdown.captionText, interactable);
        }
    }
}
