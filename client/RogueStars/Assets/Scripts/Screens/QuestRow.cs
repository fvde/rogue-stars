using System;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// THE quest row (owner 2026-12-02: the events' tasks "should look and feel the same as general daily quests"): a card (the
    /// gold frame while it can be claimed), its left column (an icon, a reward tile), the title over the progress bar (no "x to go"),
    /// an optional line, and the right column: the action button (Claim / GO) with the one red "!" while it can be taken, or the
    /// tick once done. One size in every state. Used by the Quests screen and the summon events' Tasks page.
    /// </summary>
    public static class QuestRow
    {
        public const float RowHeight = 160, LeftWidth = 130, RightWidth = 190;
        public static readonly Vector4 Pad = new Vector4(44, 40, 44, 34);

        public static RectTransform Build(Transform parent, string name, Action<RectTransform> left, string title, long progress, long target, string line,
            bool done, bool ready, string action, Action onAction, bool actionEnabled, string actionName, string lineName = "Line")
        {
            var card = Kit.Card(parent, done ? KitTone.Well : KitTone.Raised, 16, 8, name);
            if (!(ready && KitMeta.Skin(card, Kit3Art.Panels + "frame_gold", Pad)))
            {
                var lg = card.GetComponent<HorizontalOrVerticalLayoutGroup>();
                if (lg != null) lg.padding = new RectOffset((int)Pad.x, (int)Pad.z, (int)Pad.y, (int)Pad.w);
            }
            var row = Ui.Row(card, RowHeight, 16, null, 0, "QuestRow");
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var lcol = Ui.Column(row, 0, 0, null, "PointsBadge");
            lcol.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Ui.Size(lcol, LeftWidth, -1, 0);
            left?.Invoke(lcol);
            var mid = Ui.Column(row, 6, 0, null, "Mid");
            Ui.Size(mid, -1, -1, 1);
            var t = Ui.Display(mid, title, Theme.FontNormal, done ? Theme.TextDim : Theme.Text, TextAnchor.MiddleLeft, "QuestName");
            t.textWrappingMode = TMPro.TextWrappingModes.Normal;
            Kit.ProgressPill(mid, target > 0 ? Mathf.Clamp01((float)progress / target) : 1, done ? Theme.Locked : Theme.Good, Math.Min(progress, target) + " / " + target, 34);
            if (!string.IsNullOrEmpty(line)) Ui.Label(mid, line, Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleLeft, lineName);
            if (done)
            {
                var d = Ui.Rect(row, "Claimed");
                Ui.Size(d, RightWidth, 110, 0, 0);
                if (KitMeta.Check(d, 84, new Vector2(0.5f, 0.5f), Vector2.zero).sprite == null)
                    Ui.Stretch(Kit.Title(d, "✓", 64, Theme.Good, TextAnchor.MiddleCenter, "Tick").rectTransform);
            }
            else
            {
                var col = Ui.Column(row, 4, 0, null, "ClaimColumn");
                col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                Ui.Size(col, RightWidth, 110, 0, 0);
                var b = Ui.Button(col, action, () => onAction?.Invoke(), ready ? Theme.Good : action == "Claim" ? Theme.Button : Theme.Accent, RightWidth, 76, actionEnabled);
                b.name = actionName;
                if (ready) KitV2.Badge((RectTransform)b.transform, "Todo");
            }
            return card;
        }
    }
}
