using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// A modular button (prefabs <c>RSButton_Rect</c> / <c>RSButton_Round</c>): native <see cref="Button"/> (transition None, its
    /// onClick untouched) + the skinned base (<see cref="RSButtonSkinView"/>) + an independent selection overlay, symbol and label.
    /// Locked swaps the symbol for the lock.
    /// </summary>
    [ExecuteAlways]
    public sealed class RSButtonState : RSControlState
    {
        public RSButtonSkinView view;
        public TMP_Text label;
        public Image symbol;
        public Sprite lockSprite;
        private Sprite _symbolSprite;
        private bool _symbolKept;

        public Button Button => (Button)Target;

        /// <summary>Set the theme (the shared skin of this shape; gray stays the disabled skin).</summary>
        public void SetSkin(RSButtonSkin skin)
        {
            view.skin = skin;
            Refresh();
        }

        /// <summary>Set the symbol (null hides it).</summary>
        public void SetSymbol(Sprite sprite)
        {
            _symbolSprite = sprite;
            _symbolKept = true;
            Refresh();
        }

        protected override void Render(bool pressed, bool selected, bool interactable)
        {
            if (view != null) view.Apply(pressed, selected, interactable);
            FadeLabel(label, interactable);
            if (symbol != null)
            {
                if (!_symbolKept) { _symbolSprite = symbol.sprite; _symbolKept = true; }
                var s = Locked && lockSprite != null ? lockSprite : _symbolSprite;
                if (symbol.sprite != s) symbol.sprite = s;
                symbol.enabled = s != null;
                Fade(symbol, interactable || Locked);
            }
        }
    }
}
