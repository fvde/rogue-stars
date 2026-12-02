using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>One line of a <see cref="StatsSheet"/>: icon, stat, value; with a next level its value, the gain (green) too.</summary>
    public sealed class StatsRow
    {
        /// <summary>A kit3 icon id (<see cref="KitMeta.StatIcon"/>) or null.</summary>
        public string Icon, Label, Value, Next, Gain, Note;
        public bool Grows;
        /// <summary>Row object name ("Stat:" + label when null).</summary>
        public string Name;
    }

    /// <summary>
    /// THE stats sheet (owner 2026-12-02: one shared component): a framed panel, its title and — when rows carry a next value — the
    /// heads "now → next"; per row the stat icon, the stat (an optional dim note under it), the value, and with a next value the
    /// arrow, the next value and the gain in green. Used for parts, the worm, an alien's star-up, a building's upgrade and the
    /// run's stats book.
    /// </summary>
    public static class StatsSheet
    {
        public static readonly Color Gain = Theme.Hex(0x8FE39A);

        public static RectTransform Build(Transform parent, string title, IList<StatsRow> rows, string nowHead = null, string nextHead = null, string name = "Stats", float valueWidth = 170)
        {
            bool next = false;
            foreach (var r in rows) if (r.Next != null) next = true;
            var card = Ui.Column(parent, 6, 0, Theme.Panel, name);
            var lg = card.GetComponent<VerticalLayoutGroup>();
            lg.childAlignment = TextAnchor.UpperCenter;
            if (!KitMeta.Skin(card, Kit3Art.Panels + "frame_blue", new Vector4(46, 40, 46, 40))) lg.padding = new RectOffset(20, 20, 16, 16);
            var head = Ui.Row(card, 56, 10, null, 0, "StatsHead");
            head.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var t = KitLabel.Label(head, title ?? "", 32, Theme.Hex(0xFFE14D), TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Outlined, "SectionTitle", false);
            KitLabel.Fit(t, 22);
            if (nowHead != null)
            {
                var now = KitLabel.Label(head, nowHead, 26, Color.white, TextAlignmentOptions.MidlineRight, true, KitLabelStyle.Outlined, "NowHead", false);
                Ui.Size(now, valueWidth, 56, 0, 0);
            }
            if (next && nextHead != null)
            {
                var nx = KitLabel.Label(head, nextHead, 26, Gain, TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Outlined, "NextHead", false);
                Ui.Size(nx, valueWidth * 1.9f, 56, 0, 0);
            }
            var div = KitShop.Piece(card, KitMeta.Divider, "Divider");
            Ui.Size(div, -1, 34, 1, 0);
            foreach (var r in rows)
            {
                var row = Ui.Row(card, r.Note != null ? 76 : 52, 10, null, 0, r.Name ?? "Stat:" + r.Label);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                if (r.Icon != null) KitMeta.Piece(row, r.Icon, 44, 44, "StatIcon");
                var names = Ui.Column(row, 0, 0, null, "Names");
                names.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                Ui.Size(names, -1, -1, 1);
                var l = KitLabel.Label(names, r.Label, 26, Theme.Cream, TextAlignmentOptions.MidlineLeft, false, KitLabelStyle.Plain, "StatName", false);
                KitLabel.Fit(l, 18);
                if (r.Note != null) KitLabel.Label(names, r.Note, 20, Theme.TextDim, TextAlignmentOptions.MidlineLeft, false, KitLabelStyle.Plain, "StatNote", false);
                var v = KitLabel.Label(row, r.Value ?? "", 28, Color.white, TextAlignmentOptions.MidlineRight, true, KitLabelStyle.Outlined, "StatValue", false);
                Ui.Size(v, valueWidth, 52, 0, 0);
                KitLabel.Fit(v, 18);
                if (!next) continue;
                var arrow = KitMeta.Piece(row, KitMeta.Icon("forward"), 34, 34, "Arrow");
                if (arrow.sprite == null || r.Next == null) arrow.color = new Color(0, 0, 0, 0);
                var n = KitLabel.Label(row, r.Next ?? "", 28, r.Grows ? Gain : Color.white, TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Outlined, "StatNext", false);
                Ui.Size(n, valueWidth, 52, 0, 0);
                KitLabel.Fit(n, 18);
                var d = KitLabel.Label(row, r.Gain ?? "", 24, r.Grows ? Gain : Theme.TextDim, TextAlignmentOptions.MidlineRight, true, KitLabelStyle.Plain, "StatGain", false);
                Ui.Size(d, valueWidth * 0.72f, 52, 0, 0);
                KitLabel.Fit(d, 16);
            }
            return card;
        }

        /// <summary>A row from two numbers (<paramref name="fmt"/> formats a value; the gain is the signed difference, green when it grows) (pure).</summary>
        public static StatsRow Row(string icon, string label, double now, double next, Func<double, string> fmt)
        {
            double d = next - now;
            return new StatsRow
            {
                Icon = icon, Label = label, Value = fmt(now), Next = fmt(next), Grows = d > 1e-9,
                Gain = Math.Abs(d) < 1e-9 ? "" : (d > 0 ? "+" : "−") + fmt(Math.Abs(d)),
            };
        }

        /// <summary>A row without a next value.</summary>
        public static StatsRow Row(string icon, string label, string value, string note = null, string name = null) =>
            new StatsRow { Icon = icon, Label = label, Value = value, Note = note, Name = name };
    }
}
