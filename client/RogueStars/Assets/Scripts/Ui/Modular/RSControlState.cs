using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// The state driver of a modular control (docs/design/ui-modular-controls.md, "State handling"). Sits next to the native
    /// <see cref="Selectable"/> (Button / Toggle / Slider / Dropdown, transition None), which keeps its callbacks and navigation;
    /// this only listens and re-renders: pointer down / up / enter / exit (pressed while down and inside), keyboard / controller
    /// submit (a short pressed flash), focus (selected by navigation, not by a tap), persistent <see cref="Selected"/>,
    /// interactable changes (polled, also a CanvasGroup's) and OnDisable (released). <see cref="Locked"/> = not interactable +
    /// the lock symbol.
    /// </summary>
    public abstract class RSControlState : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        /// <summary>How long a submit (keyboard / controller) shows the pressed base.</summary>
        public const float SubmitFlash = 0.1f;
        /// <summary>Caption / symbol alpha while disabled (the project's disabled-caption rule).</summary>
        public const float DisabledContentAlpha = 0.6f;

        [SerializeField] protected Selectable target;
        /// <summary>The label's TMP material presets (KitLabel): outlined while interactable, dim while disabled.</summary>
        public Material labelMaterial, labelDimMaterial;
        private bool _down, _inside, _focused, _selected, _locked, _flashing, _shownInteractable, _rendered;
        private float _flashUntil;

        public Selectable Target => target != null ? target : (target = GetComponent<Selectable>());
        public bool Interactable => Target == null || Target.IsInteractable();
        public bool Pressed => Interactable && ((_down && _inside) || _flashing);
        /// <summary>Focused by keyboard / controller navigation (a tap selects too, but shows no overlay).</summary>
        public bool Focused => _focused;

        /// <summary>Persistent selection (the chosen tab / page / item): the selection overlay, independent of focus.</summary>
        public bool Selected
        {
            get => _selected;
            set { if (_selected == value) return; _selected = value; Refresh(); }
        }

        /// <summary>Locked: interaction off and the lock symbol.</summary>
        public bool Locked
        {
            get => _locked;
            set
            {
                _locked = value;
                if (Target != null) Target.interactable = !value;
                Refresh();
            }
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            _down = _inside = true;
            Refresh();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            _down = false;
            Refresh();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _inside = true;
            if (_down) Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            _inside = false;
            if (_down) Refresh();
        }

        public void OnSelect(BaseEventData e)
        {
            _focused = !(e is PointerEventData);
            Refresh();
        }

        public void OnDeselect(BaseEventData e)
        {
            _focused = false;
            Refresh();
        }

        public void OnSubmit(BaseEventData e)
        {
            if (!Interactable) return;
            _flashing = true;
            _flashUntil = Time.unscaledTime + SubmitFlash;
            Refresh();
        }

        protected virtual void OnEnable() => Refresh();

        protected virtual void OnDisable()
        {
            _down = _inside = _focused = _flashing = false;
            Refresh();
        }

        protected virtual void LateUpdate()
        {
            if (_flashing && Time.unscaledTime >= _flashUntil) { _flashing = false; Refresh(); }
            else if (!_rendered || _shownInteractable != Interactable) Refresh();
        }

        /// <summary>Re-render from the current state.</summary>
        public void Refresh()
        {
            _rendered = true;
            _shownInteractable = Interactable;
            Render(Pressed, _selected || _focused, _shownInteractable);
        }

        protected abstract void Render(bool pressed, bool selected, bool interactable);

        /// <summary>The label's preset for the state (shared materials: one per preset, never per label).</summary>
        protected void FadeLabel(TMP_Text label, bool interactable)
        {
            if (label == null) return;
            var m = interactable ? labelMaterial : labelDimMaterial;
            if (m != null && label.fontSharedMaterial != m) label.fontSharedMaterial = m;
        }

        /// <summary>White at full / disabled alpha (vertex colour only: no material change, no batch break).</summary>
        protected static void Fade(Graphic g, bool interactable)
        {
            if (g == null) return;
            var c = g.color;
            float a = interactable ? 1f : DisabledContentAlpha;
            if (!Mathf.Approximately(c.a, a)) { c.a = a; g.color = c; }
        }
    }
}
