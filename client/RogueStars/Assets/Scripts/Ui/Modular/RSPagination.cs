using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// Pagination (V1 recipe): repeated round bases, the page count dynamic; the current page uses <see cref="selectedSkin"/> and
    /// the selection overlay, the others <see cref="pageSkin"/>. Dots are instances of <see cref="dot"/> (the round button
    /// prefab), reused when the count changes.
    /// </summary>
    public sealed class RSPagination : MonoBehaviour
    {
        public RSButtonState dot;
        public RSButtonSkin pageSkin, selectedSkin;
        public float dotSize = 44;
        private readonly List<RSButtonState> _dots = new List<RSButtonState>();
        private Action<int> _onSelect;
        private int _selected;

        public int Count => _dots.Count;
        public int Current => _selected;
        public IReadOnlyList<RSButtonState> Dots => _dots;

        public void Set(int count, int selected, Action<int> onSelect = null)
        {
            _onSelect = onSelect;
            while (_dots.Count < count)
            {
                int i = _dots.Count;
                var d = Instantiate(dot, transform, false);
                d.name = "Page" + i;
                var le = d.GetComponent<LayoutElement>();
                if (le == null) le = d.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = dotSize;
                d.Button.onClick.AddListener(() => Select(i, true));
                _dots.Add(d);
            }
            for (int i = 0; i < _dots.Count; i++) _dots[i].gameObject.SetActive(i < count);
            Select(selected, false);
        }

        public void Select(int page, bool notify)
        {
            _selected = page;
            for (int i = 0; i < _dots.Count; i++)
            {
                var d = _dots[i];
                d.view.skin = i == page ? selectedSkin : pageSkin;
                d.Selected = i == page;
                d.Refresh();
            }
            if (notify) _onSelect?.Invoke(page);
        }
    }
}
