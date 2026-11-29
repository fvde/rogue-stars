using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.UI
{
    /// <summary>
    /// Quantity (V1 recipe): minus button, the field with the value, plus button. Clamped to [<see cref="Min"/>, <see cref="Max"/>];
    /// a step that cannot go further is disabled; locked disables both and shows the lock on them.
    /// </summary>
    public sealed class RSQuantity : MonoBehaviour
    {
        public RSButtonState minus, plus;
        public TMP_Text valueText;
        public int Min = 1, Max = 99, Step = 1;
        public event Action<int> Changed;
        private int _value = 1;
        private bool _locked, _wired;

        public int Value => _value;
        public bool Locked => _locked;

        private void Awake() => Wire();

        private void Wire()
        {
            if (_wired) return;
            _wired = true;
            if (minus != null) minus.Button.onClick.AddListener(() => Set(_value - Step, true));
            if (plus != null) plus.Button.onClick.AddListener(() => Set(_value + Step, true));
        }

        public void Set(int value, bool notify = false)
        {
            Wire();
            int v = Mathf.Clamp(value, Min, Max);
            bool changed = v != _value;
            _value = v;
            if (valueText != null) valueText.text = v.ToString();
            UpdateButtons();
            if (changed && notify) Changed?.Invoke(v);
        }

        public void SetLocked(bool locked)
        {
            _locked = locked;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            if (minus != null) { minus.Locked = _locked; if (!_locked) minus.Button.interactable = _value > Min; minus.Refresh(); }
            if (plus != null) { plus.Locked = _locked; if (!_locked) plus.Button.interactable = _value < Max; plus.Refresh(); }
        }
    }
}
