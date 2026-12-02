using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// A sideways strip inside a vertical page (owner playtest 2026-12-02: the Shop's banner strips fought the page's scroll):
    /// the first movement of a drag decides it. Mostly sideways: this strip scrolls and, on release, snaps to the nearest card
    /// (<see cref="SnapStep"/>). Mostly up or down: the whole drag goes to the page's scroll view instead.
    /// </summary>
    public sealed class LockedScrollRect : ScrollRect
    {
        /// <summary>Card width + gap (px of the content); 0 = no snapping.</summary>
        public float SnapStep;
        private ScrollRect _parent;
        private bool _routeToParent;
        private float _snapTo = -1;

        protected override void Start()
        {
            base.Start();
            if (transform.parent != null) _parent = transform.parent.GetComponentInParent<ScrollRect>();
        }

        public override void OnInitializePotentialDrag(PointerEventData e)
        {
            if (_parent != null) _parent.OnInitializePotentialDrag(e);
            base.OnInitializePotentialDrag(e);
        }

        public override void OnBeginDrag(PointerEventData e)
        {
            _routeToParent = Mathf.Abs(e.delta.y) > Mathf.Abs(e.delta.x);
            _snapTo = -1;
            if (_routeToParent) { if (_parent != null) _parent.OnBeginDrag(e); }
            else base.OnBeginDrag(e);
        }

        public override void OnDrag(PointerEventData e)
        {
            if (_routeToParent) { if (_parent != null) _parent.OnDrag(e); }
            else base.OnDrag(e);
        }

        public override void OnEndDrag(PointerEventData e)
        {
            if (_routeToParent) { if (_parent != null) _parent.OnEndDrag(e); _routeToParent = false; return; }
            base.OnEndDrag(e);
            if (SnapStep <= 0 || content == null) return;
            // the nearest card in the swipe's direction (a flick moves one card on)
            float x = -content.anchoredPosition.x, v = -velocity.x;
            int index = Mathf.RoundToInt((x + Mathf.Clamp(v * 0.15f, -SnapStep * 0.6f, SnapStep * 0.6f)) / SnapStep);
            float max = Mathf.Max(0, content.rect.width - viewport.rect.width);
            _snapTo = Mathf.Clamp(index * SnapStep, 0, max);
            StopMovement();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (_snapTo < 0 || content == null) return;
            var p = content.anchoredPosition;
            p.x = Mathf.Lerp(p.x, -_snapTo, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime));
            if (Mathf.Abs(p.x + _snapTo) < 0.5f) { p.x = -_snapTo; _snapTo = -1; }
            content.anchoredPosition = p;
        }
    }
}
