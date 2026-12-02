using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>One step of a <see cref="ProgressionSheet"/>: a hex node with its label, a line under it and an optional unlock note.</summary>
    public sealed class ProgressionStep
    {
        public string Label, Sub, Extra;
        public bool Done, Now;
        public string Name;
    }

    /// <summary>
    /// THE progression sheet (owner 2026-12-02: one shared component): a framed panel with the step track (a part's Mythic ladder;
    /// an alien's or a blueprint's 1★–10★), the bar of the current climb (a part's item level, the shards for the next star) and a
    /// line on what the next step takes. Steps done are red, the current one gold, the rest dark.
    /// </summary>
    public static class ProgressionSheet
    {
        public static RectTransform Build(Transform parent, string title, IList<ProgressionStep> steps, float barFill, string barLabel, string next,
            string name = "Progression", string barName = "LevelText")
        {
            var card = Ui.Column(parent, 8, 0, Theme.Panel, name);
            var lg = card.GetComponent<VerticalLayoutGroup>();
            lg.childAlignment = TextAnchor.UpperCenter;
            if (!KitMeta.Skin(card, Kit3Art.Panels + "frame_blue", new Vector4(46, 40, 46, 40))) lg.padding = new RectOffset(20, 20, 16, 16);
            var t = KitLabel.Label(card, title ?? "", 32, Theme.Hex(0xFFE14D), TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Outlined, "SectionTitle", false);
            Ui.Size(t, -1, 48, 1, 0);
            if (steps != null && steps.Count > 0)
            {
                bool extras = false;
                foreach (var s in steps) if (!string.IsNullOrEmpty(s.Extra)) extras = true;
                float node = Mathf.Min(84, 860f / steps.Count - 8);
                var row = Ui.Row(card, node + (extras ? 64 : 40), 6, null, 0, "Steps");
                foreach (var s in steps)
                {
                    var col = Ui.Column(row, 2, 0, null, s.Name ?? "Step:" + s.Label);
                    col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
                    Ui.Size(col, -1, node + (extras ? 64 : 40), 1);
                    var n = Ui.Rect(col, "Node");
                    Ui.Size(n, node, node, 0, 0);
                    var ni = n.gameObject.AddComponent<Image>();
                    ni.sprite = UiShapes.Hex; ni.preserveAspect = true; ni.raycastTarget = false;
                    ni.color = s.Now ? Theme.Hex(0xFFC23D) : s.Done ? Theme.Hex(0xD93B3B) : Theme.Hex(0x2B2847);
                    var nt = Kit.Title(n, s.Label, Mathf.RoundToInt(node * (s.Label.Length > 2 ? 0.3f : 0.4f)), Color.white, TextAnchor.MiddleCenter, "Rank");
                    Ui.Stretch(nt.rectTransform);
                    if (!string.IsNullOrEmpty(s.Sub))
                        KitLabel.Label(col, s.Sub, 20, s.Now ? Theme.Hex(0xFFE14D) : Theme.Hex(0xB8B0D8), TextAlignmentOptions.Center, false, KitLabelStyle.Plain, "Cap", false);
                    if (extras)
                        KitLabel.Label(col, s.Extra ?? "", 18, s.Done || s.Now ? Theme.Hex(0x8FE39A) : Theme.Hex(0xC084FC), TextAlignmentOptions.Center, false, KitLabelStyle.Plain, "Adds", false);
                }
            }
            if (barLabel != null)
            {
                var bar = Ui.Bar(card, Mathf.Clamp01(barFill), Theme.Hex(0xFFC23D), barLabel, 40);
                if (bar.Label != null) bar.Label.name = barName;
            }
            if (!string.IsNullOrEmpty(next))
            {
                var l = KitLabel.Label(card, next, 22, Theme.Hex(0xB8B0D8), TextAlignmentOptions.MidlineLeft, false, KitLabelStyle.Plain, "Next", false);
                l.textWrappingMode = TextWrappingModes.Normal;
            }
            return card;
        }

        /// <summary>The 1★–10★ track of a star-levelled item (an alien, a blueprint): done up to <paramref name="stars"/>, the next one lit.</summary>
        public static List<ProgressionStep> Stars(int stars, int max, System.Func<int, string> extra = null)
        {
            var list = new List<ProgressionStep>();
            for (int s = 1; s <= max; s++)
                list.Add(new ProgressionStep { Label = s + "★", Done = s < stars, Now = s == stars, Extra = extra?.Invoke(s), Name = "Star:" + s });
            return list;
        }
    }
}
