using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// A progress snake of reward tiles (owner 2026-12-02, the hero event's pull progress; 2026-12-04 Week 1 too): the steps on a line,
    /// left to right, then right to left on the next row, each its reward tile (a tap: its tooltip; a ready one claims) with its label
    /// under it; the line fills as the progress comes in.
    /// </summary>
    public static class RewardSnake
    {
        public const int Columns = 4;
        public const float Row = 210, Tile = 124, Line = 14;

        public struct Step
        {
            public long At;
            public Reward Reward;
            public bool Claimed, Ready;
            /// <summary>Its reward needs a feature the player has not unlocked: a locked "?" tile, the reward stays hidden.</summary>
            public bool Locked;
            public string Label;
        }

        public static RectTransform Build(RectTransform parent, float w, ContentDb content, IList<Step> steps, long progress, Action<int> onReady, string name = "Track", int columns = Columns)
        {
            int n = steps.Count, rows = (n + columns - 1) / columns;
            float cellW = w / columns;
            var area = Ui.Rect(parent, name);
            Ui.Size(area, w, rows * Row + 10, 0, 0);
            Vector2 Center(int i)
            {
                int r = i / columns, c = i % columns;
                if (r % 2 == 1) c = columns - 1 - c;
                return new Vector2((c + 0.5f) * cellW, -(r * Row + Tile / 2 + 16));
            }
            var lines = Ui.Rect(area, "Line");
            Ui.Stretch(lines);
            // the line between steps, under the tiles: the dark track and its fill (done green, the open step part blue)
            long prev = 0;
            for (int i = 0; i < n; i++)
            {
                long at = steps[i].At;
                float fill = at <= prev ? 1 : Mathf.Clamp01((float)(progress - prev) / (at - prev));
                if (i > 0) Segment(lines, Center(i - 1), Center(i), fill, "Seg:" + at);
                prev = at;
            }
            for (int i = 0; i < n; i++)
            {
                var st = steps[i];
                var col = Ui.Rect(area, "Milestone:" + st.At);
                col.anchorMin = col.anchorMax = new Vector2(0, 1); col.pivot = new Vector2(0.5f, 0.5f);
                col.sizeDelta = new Vector2(cellW, Row); col.anchoredPosition = Center(i) + new Vector2(0, -(Row / 2 - Tile / 2 - 16));
                var t = st.Locked
                    ? KitV2.RewardSlot(col, IsoArt.Marker("mystery"), "", Tile, 0, "locked", "Reward:locked")
                    : RewardTiles.Tile(col, st.Reward, content, Tile, st.Claimed ? "claimed" : st.Ready ? "ready" : "open");
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 1); t.pivot = new Vector2(0.5f, 1); t.anchoredPosition = new Vector2(0, -16);
                if (st.Ready && onReady != null)
                {
                    var btn = t.GetComponent<Button>();
                    btn.onClick.RemoveAllListeners();
                    int index = i;
                    btn.onClick.AddListener(() => onReady(index));
                    KitV2.Badge(t, "Ready");
                }
                var label = KitLabel.Label(col, st.Label, 24, st.Ready ? Theme.Good : progress >= st.At ? Theme.Gold : Color.white, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Pulls", false);
                var lr = label.rectTransform;
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 1); lr.pivot = new Vector2(0.5f, 1);
                lr.sizeDelta = new Vector2(cellW, 34); lr.anchoredPosition = new Vector2(0, -(16 + Tile + 8));
            }
            return area;
        }

        /// <summary>One piece of the snake line from <paramref name="a"/> to <paramref name="b"/> (straight: same row or one row down), filled to <paramref name="fill"/>.</summary>
        private static void Segment(RectTransform parent, Vector2 a, Vector2 b, float fill, string name)
        {
            var track = Ui.Rect(parent, name);
            track.anchorMin = track.anchorMax = new Vector2(0, 1);
            bool vertical = Mathf.Abs(a.x - b.x) < 1;
            float len = vertical ? Mathf.Abs(a.y - b.y) : Mathf.Abs(a.x - b.x);
            track.pivot = new Vector2(0, 0.5f);
            track.sizeDelta = new Vector2(len, Line);
            track.anchoredPosition = a;
            // point it from a towards b
            float angle = vertical ? (b.y < a.y ? -90 : 90) : (b.x < a.x ? 180 : 0);
            track.localRotation = Quaternion.Euler(0, 0, angle);
            var bg = track.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            UiShapes.Round(bg, Line / 2);
            bg.color = Theme.Hex(0x2B2847);
            if (fill <= 0) return;
            var f = Ui.Rect(track, "Fill");
            f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(fill, 1); f.offsetMin = f.offsetMax = Vector2.zero;
            var fi = f.gameObject.AddComponent<Image>();
            fi.raycastTarget = false;
            UiShapes.Round(fi, Line / 2);
            fi.color = fill >= 1 ? Theme.Good : Theme.Blue;
        }
    }
}
