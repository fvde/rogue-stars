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
    /// an alien's or a blueprint's current star and the next), the bar of the current climb (a part's item level, the copies for the
    /// next star) and a line on what the next step takes. Steps done are red, the current one gold, the rest dark. A short track (up to
    /// 3 steps) is centred with arrows between; the nodes always fit the panel (never wider than its content width).
    /// </summary>
    public static class ProgressionSheet
    {
        public static RectTransform Build(Transform parent, string title, IList<ProgressionStep> steps, float barFill, string barLabel, string next,
            string name = "Progression", string barName = "LevelText", float width = 860)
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
                bool shortTrack = steps.Count <= 3;
                // the content width: the panel minus the frame's insets (46 each side); a long track shares it, a short one is centred
                float inner = Mathf.Max(200, width - 92);
                float node = shortTrack ? 84 : Mathf.Min(84, inner / steps.Count - 6);
                var row = Ui.Row(card, node + (extras ? 64 : 40), shortTrack ? 18 : 6, null, 0, "Steps");
                var rlg = row.GetComponent<HorizontalLayoutGroup>();
                if (shortTrack) { rlg.childAlignment = TextAnchor.UpperCenter; rlg.childForceExpandWidth = false; }
                for (int i = 0; i < steps.Count; i++)
                {
                    var s = steps[i];
                    if (shortTrack && i > 0)
                    {
                        var arrow = Kit.Title(row, "›", 48, Theme.Hex(0xB8B0D8), TextAnchor.MiddleCenter, "Arrow");
                        Ui.Size(arrow.rectTransform, 30, node, 0);
                    }
                    var col = Ui.Column(row, 2, 0, null, s.Name ?? "Step:" + s.Label);
                    col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
                    Ui.Size(col, shortTrack ? node + 40 : -1, node + (extras ? 64 : 40), shortTrack ? 0 : 1);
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

        /// <summary>
        /// A star-levelled item's track (an alien, a blueprint): its current star and the next one (owner 2026-12-02: the whole 1★–10★
        /// row broke the panels; only the current state matters). At max only the current star.
        /// </summary>
        public static List<ProgressionStep> Stars(int stars, int max, System.Func<int, string> extra = null)
        {
            int cur = Mathf.Clamp(stars, 1, max);
            var list = new List<ProgressionStep> { new ProgressionStep { Label = cur + "★", Now = true, Sub = cur >= max ? "max" : "now", Extra = extra?.Invoke(cur), Name = "Star:" + cur } };
            if (cur < max) list.Add(new ProgressionStep { Label = (cur + 1) + "★", Sub = "next", Extra = extra?.Invoke(cur + 1), Name = "Star:" + (cur + 1) });
            return list;
        }

        /// <summary>The copies line of a star-levelled item: "3 / 5 copies" (whole copies; no shards), "MAX" at max.</summary>
        public static string CopiesLabel(long have, long need, bool max) => max ? "MAX" : have + " / " + need + (need == 1 ? " copy" : " copies");
    }
}
