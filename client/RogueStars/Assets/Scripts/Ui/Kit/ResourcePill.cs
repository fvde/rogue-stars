using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// THE resource pill (owner 2026-12-02: one shared component, no copies): the navy pill, the currency's icon big on its left
    /// end, the amount large over the pill, a regen countdown chip on its lower edge while one runs; a tap opens the stamina refill
    /// or what the currency is for. It keeps its amount and timer live by itself (<see cref="ResourcePillLive"/>). Names: the cell
    /// "Cell:id", the pill "ChipBg:id" (the bar's fly-to target), its amount "Chip:id", the timer chip "TimerChip" with "Timer:id".
    /// Used by the top bars (<see cref="Grid"/>) and every screen that shows a balance.
    /// </summary>
    public static class ResourcePill
    {
        public const float Width = 214, Height = 78, Gap = 10;
        /// <summary>At most this many pills in a bar (two rows of 3).</summary>
        public const int MaxInBar = 6;

        /// <summary>One pill at (<paramref name="x"/>, <paramref name="y"/>) board px in <paramref name="parent"/>; in a layout group the layout places it.</summary>
        public static RectTransform Build(Transform parent, ClientApp app, string id, float x = 0, float y = 0, float w = Width, float h = Height)
        {
            var cell = KitV2.Place(parent, "Cell:" + id, x, y, w, h);
            var le = cell.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = w; le.preferredHeight = le.minHeight = h;
            bool regen = app?.Session?.Content?.Regen(id) != null;
            Action tap = () =>
            {
                if (app == null) return;
                if (id == Currencies.Stamina) StaminaModal.Show(app.Router.Current, app);
                else app.Bar.ShowCurrency(id);
            };
            var pill = KitV2.Box(cell, "currency_pill", 0, 0, w, h, KitV2.Ink, h / 2, 0, null, null, "ChipBg:" + id).rectTransform;
            // the icon a little bigger than the pill, centred on its left cap
            var ir = Ui.Rect(pill, "Icon");
            ir.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            ir.anchorMin = ir.anchorMax = new Vector2(0, 0.5f); ir.pivot = new Vector2(0.5f, 0.5f);
            ir.anchoredPosition = new Vector2(h / 2, 0); ir.sizeDelta = new Vector2(h * 1.08f, h * 1.08f);
            var icon = KitV2.CurrencyIcon(id);
            var img = ir.gameObject.AddComponent<Image>();
            img.sprite = icon != null && !KitArt.IsBarIcon(icon) ? KitArt.Opaque(icon) : icon; img.preserveAspect = true; img.raycastTarget = false;
            float tx = h * 1.02f, tw = w - tx - h * 0.22f;
            var amount = KitV2.Text(pill, app?.Bar != null ? app.Bar.ChipText(id) : "", tx, h * 0.12f, tw, h * 0.76f, h * 0.56f, Color.white, TextAnchor.MiddleCenter, "Chip:" + id);
            KitFit.On(amount, 20);
            GameObject chip = null; TMP_Text timer = null;
            if (regen)
            {
                // a regen countdown on the pill's lower edge, shown only while it runs (full: just the number)
                chip = KitV2.Box(pill, "timer_chip", tx + tw / 2 - 52, h * 0.74f, 104, h * 0.34f, KitV2.Ink, h * 0.17f, 0, null, null, "TimerChip").gameObject;
                timer = KitV2.Text(chip.GetComponent<RectTransform>(), "", 0, 0, 104, h * 0.34f, h * 0.26f, Color.white, TextAnchor.MiddleCenter, "Timer:" + id, false);
                KitFit.On(timer, 12);
            }
            KitV2.Tap(pill, tap);
            var live = cell.gameObject.AddComponent<ResourcePillLive>();
            live.Init(app, id, amount, chip, timer);
            live.Refresh();
            return cell;
        }

        /// <summary>The bar's pills: rows of 3 under each other from <paramref name="top"/>, each row right-aligned to <paramref name="right"/>.</summary>
        public static void Grid(RectTransform parent, ClientApp app, IList<string> ids, float right, float top)
        {
            for (int i = 0; i < ids.Count && i < MaxInBar; i++)
            {
                var at = At(i, Math.Min(ids.Count, MaxInBar), right, top);
                Build(parent, app, ids[i], at.x, at.y);
            }
        }

        /// <summary>Where pill <paramref name="i"/> of <paramref name="n"/> goes (board px, top-left) in a <see cref="Grid"/>.</summary>
        public static Vector2 At(int i, int n, float right, float top)
        {
            int row = i / 3, inRow = Math.Min(3, n - row * 3), col = i % 3;
            float start = right - inRow * Width - (inRow - 1) * Gap;
            return new Vector2(start + col * (Width + Gap), top + row * (Height + Gap));
        }

        /// <summary>Width and height of a <see cref="Grid"/> of <paramref name="n"/> pills.</summary>
        public static Vector2 GridSize(int n)
        {
            n = Math.Min(n, MaxInBar);
            int perRow = Math.Min(3, n), rows = (n + 2) / 3;
            return new Vector2(perRow * Width + Math.Max(0, perRow - 1) * Gap, rows * Height + Math.Max(0, rows - 1) * Gap);
        }

        /// <summary>Updates every pill under <paramref name="root"/> now (the bar's Tick; edit-mode tests).</summary>
        public static void RefreshAll(Transform root)
        {
            if (root == null) return;
            foreach (var p in root.GetComponentsInChildren<ResourcePillLive>(true)) p.Refresh();
        }
    }

    /// <summary>Keeps a <see cref="ResourcePill"/>'s amount and regen timer current (4 times a second).</summary>
    public sealed class ResourcePillLive : MonoBehaviour
    {
        private ClientApp _app;
        private string _id;
        private TMP_Text _amount, _timer;
        private GameObject _chip;
        private float _next;

        public string Currency => _id;

        public void Init(ClientApp app, string id, TMP_Text amount, GameObject chip, TMP_Text timer)
        {
            _app = app; _id = id; _amount = amount; _chip = chip; _timer = timer;
        }

        public void Refresh()
        {
            var bar = _app?.Bar;
            if (bar == null) return;
            string a = bar.ChipText(_id);
            if (_amount != null && _amount.text != a) _amount.text = a;
            if (_timer == null) return;
            string t = bar.RegenTimer(_id);
            if (_timer.text != t) _timer.text = t;
            if (_chip != null && _chip.activeSelf != (t.Length > 0)) _chip.SetActive(t.Length > 0);
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            Refresh();
        }
    }
}
