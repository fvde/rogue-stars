using System;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// THE quest row (owner 2026-12-02: the events' tasks "should look and feel the same as general daily quests"; 2026-12-04: "more
    /// compact, all content horizontally aligned, no resize when claimed"): one fixed-height card in every state — its left slot (an
    /// icon or a reward tile), the title (one line, shrinking to fit) over the progress bar and an optional line, and the right slot:
    /// the action button (Claim / GO, the one red "!" on its top right while it can be taken) or the tick once done, the same size. The
    /// same card in every state; a claimed one greys its content. Used by the daily, weekly, achievement and Week 1 quests and the hero / mount events' tasks.
    /// </summary>
    public static class QuestRow
    {
        public const float CardHeight = 150, RowHeight = 106, LeftWidth = 106, RightWidth = 180, ButtonHeight = 70;
        public static readonly Vector4 Pad = new Vector4(40, 22, 40, 22);

        public static RectTransform Build(Transform parent, string name, Action<RectTransform> left, string title, long progress, long target, string line,
            bool done, bool ready, string action, Action onAction, bool actionEnabled, string actionName, string lineName = "Line")
        {
            // the same card in every state (owner 2026-12-04: the gold frame and the well panel changed its size): ready shows the green
            // Claim button with its "!", done the tick and the rest greyed out
            var card = Kit.Card(parent, KitTone.Raised, 16, 8, name);
            var lg = card.GetComponent<HorizontalOrVerticalLayoutGroup>();
            if (lg != null) { lg.padding = new RectOffset((int)Pad.x, (int)Pad.z, (int)Pad.y, (int)Pad.w); lg.childForceExpandHeight = false; }
            // one height in every state: the card never grows with its content
            if (!card.TryGetComponent<LayoutElement>(out var le)) le = card.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = CardHeight; le.flexibleHeight = 0;
            var fitter = card.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var row = Ui.Row(card, RowHeight, 18, null, 0, "QuestRow");
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var lcol = Ui.Rect(row, "PointsBadge");
            Ui.Size(lcol, LeftWidth, RowHeight, 0, 0);
            left?.Invoke(lcol);
            if (done) Grey(lcol);

            var mid = Ui.Column(row, 4, 0, null, "Mid");
            mid.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            Ui.Size(mid, -1, RowHeight, 1);
            var t = Ui.Display(mid, title, Theme.FontNormal, done ? Theme.TextDim : Theme.Text, TextAnchor.MiddleLeft, "QuestName");
            t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            t.enableAutoSizing = true; t.fontSizeMin = 22; t.fontSizeMax = Theme.FontNormal;
            t.overflowMode = TMPro.TextOverflowModes.Ellipsis;
            Ui.Size(t.rectTransform, -1, 40, 1, 0);
            Kit.ProgressPill(mid, target > 0 ? Mathf.Clamp01((float)progress / target) : 1, done ? Theme.Locked : Theme.Good, Math.Min(progress, target) + " / " + target, 30);
            if (!string.IsNullOrEmpty(line))
            {
                var l = Ui.Label(mid, line, Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleLeft, lineName);
                l.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                l.overflowMode = TMPro.TextOverflowModes.Ellipsis;
                Ui.Size(l.rectTransform, -1, 26, 1, 0);
            }

            if (done) Grey(mid);
            var right = Ui.Rect(row, done ? "Claimed" : "ClaimColumn");
            Ui.Size(right, RightWidth, RowHeight, 0, 0);
            if (done)
            {
                if (KitMeta.Check(right, 76, new Vector2(0.5f, 0.5f), Vector2.zero).sprite == null)
                    Ui.Stretch(Kit.Title(right, "✓", 60, Theme.Good, TextAnchor.MiddleCenter, "Tick").rectTransform);
            }
            else
            {
                var b = Ui.Button(right, action, () => onAction?.Invoke(), ready ? Theme.Good : action == "Claim" ? Theme.Button : Theme.Accent, RightWidth, ButtonHeight, actionEnabled);
                b.name = actionName;
                var brt = (RectTransform)b.transform;
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = Vector2.zero;
                if (ready) KitV2.Badge(brt, "Todo");
            }
            return card;
        }

        /// <summary>A claimed quest's content: dimmed and desaturated (the tick stays bright).</summary>
        private static void Grey(RectTransform part)
        {
            if (!part.TryGetComponent<CanvasGroup>(out var g)) g = part.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0.55f;
            foreach (var im in part.GetComponentsInChildren<Image>(true)) im.color = Color.Lerp(im.color, new Color(0.5f, 0.5f, 0.55f, im.color.a), 0.6f);
        }
    }
}
