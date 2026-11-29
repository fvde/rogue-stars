using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// Rendering adapter of a modular base (the owner's V2 starter source, adapted): swaps the base Image's mask A sprite and
    /// shared material between the skin's normal / pressed pair, the disabled skin (gray) while not interactable, and shows the
    /// independent selection overlay. Image.color stays white. No per-instance material allocation: the materials are the
    /// shared skin assets (a parent Mask makes uGUI's own shared stencil copy, as for any Image).
    /// The events that call <see cref="Apply"/> live in <see cref="RSControlState"/>.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class RSButtonSkinView : MonoBehaviour
    {
        public RSButtonSkin skin, disabledSkin;
        public Graphic selectionOverlay;
        private Image _image;

        public Image Image => _image != null ? _image : (_image = GetComponent<Image>());

        public void Apply(bool pressed, bool selected, bool interactable)
        {
            var s = interactable ? skin : disabledSkin;
            if (s == null) s = skin;
            if (s == null) return;
            var image = Image;
            bool down = pressed && interactable;
            var sprite = down ? s.pressed : s.normal;
            var material = down ? s.pressedMaterial : s.normalMaterial;
            if (image.sprite != sprite) image.sprite = sprite;
            if (image.material != material) image.material = material;
            if (image.color != Color.white) image.color = Color.white;
            if (selectionOverlay != null) selectionOverlay.enabled = selected && interactable;
        }
    }
}
