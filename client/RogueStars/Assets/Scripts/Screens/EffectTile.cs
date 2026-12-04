using System;
using System.Collections.Generic;
using RogueStars.Client.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>Whether an effect helps its carrier (green frame), hurts it (red) or is neither (a guard, a counter: violet).</summary>
    public enum EffectTone { Buff, Debuff, Neutral }

    /// <summary>One origin of an effect: the skill (or attacker) that added stacks to it and how many.</summary>
    public sealed class EffectSource
    {
        public string Key;
        public Sprite Icon;
        public string Name;
        public int Count;
    }

    /// <summary>What a buff / debuff tile shows and its tooltip explains.</summary>
    public sealed class EffectInfo
    {
        /// <summary>Stable id (the tile is named "Effect:&lt;Key&gt;").</summary>
        public string Key;
        public string Title;
        /// <summary>What it does (one or two sentences).</summary>
        public string Body;
        public Sprite Icon;
        /// <summary>The number on the tile's bottom-right (stacks, a counter's value); empty: none.</summary>
        public string Count;
        public EffectTone Tone;
        public List<EffectSource> Sources = new List<EffectSource>();
    }

    /// <summary>
    /// The one buff / debuff tile (owner 2026-12-04) for the worm and the enemies alike: a slim rounded tile in the reward tile's
    /// language at small sizes — the effect's icon inside, its stacks on the bottom-right in outlined digits, the frame green
    /// (buff), red (debuff) or violet (neither). Every tile answers a tap with <see cref="EffectTooltip"/>: what it is, what it does
    /// and the skills it came from, each a small tile with how many stacks it gave on its bottom-left.
    /// </summary>
    public static class EffectTile
    {
        public static readonly Color BuffFill = new Color32(0x2E, 0x8C, 0x4A, 255), DebuffFill = new Color32(0xA8, 0x34, 0x3A, 255), NeutralFill = new Color32(0x5A, 0x48, 0xA8, 255);
        public static readonly Color Ink = new Color32(0x1D, 0x1B, 0x33, 255);

        public static Color FillOf(EffectTone t) => t == EffectTone.Buff ? BuffFill : t == EffectTone.Debuff ? DebuffFill : NeutralFill;

        /// <summary>The tile, <paramref name="size"/> px square, tappable (tooltip). Built inside layouts or placed by the caller.</summary>
        public static RectTransform Build(Transform parent, EffectInfo info, float size)
        {
            var root = Ui.Rect(parent, "Effect:" + info.Key);
            Ui.Size(root, size, size, 0, 0);
            root.sizeDelta = new Vector2(size, size);
            var frame = root.gameObject.AddComponent<Image>();
            UiShapes.Round(frame, size * 0.2f);
            frame.color = FillOf(info.Tone);
            frame.raycastTarget = true;
            UiShapes.Outline(root, Ink, size * 0.2f, Mathf.Max(2, size * 0.06f));
            Glyph(root, info.Icon, size, 0.14f);
            Count(root, info.Count, size, TextAnchor.LowerRight);
            var b = root.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            var data = info;
            b.onClick.AddListener(() => EffectTooltip.Show(root, data));
            return root;
        }

        /// <summary>A small origin tile of the tooltip: the source's icon, its stack count on the bottom-left.</summary>
        public static RectTransform Source(Transform parent, EffectSource src, float size, EffectTone tone)
        {
            var root = Ui.Rect(parent, "Source:" + src.Key);
            Ui.Size(root, size, size, 0, 0);
            root.sizeDelta = new Vector2(size, size);
            var frame = root.gameObject.AddComponent<Image>();
            UiShapes.Round(frame, size * 0.2f);
            frame.color = Color.Lerp(FillOf(tone), new Color(0.12f, 0.1f, 0.2f), 0.45f);
            frame.raycastTarget = false;
            UiShapes.Outline(root, Ink, size * 0.2f, Mathf.Max(2, size * 0.05f));
            Glyph(root, src.Icon, size, 0.12f);
            Count(root, "×" + src.Count, size, TextAnchor.LowerLeft);
            return root;
        }

        private static void Glyph(RectTransform root, Sprite icon, float size, float pad)
        {
            if (icon == null) return;
            var ir = Ui.Rect(root, "Icon");
            ir.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            ir.anchorMin = ir.anchorMax = new Vector2(0.5f, 0.5f);
            ir.sizeDelta = new Vector2(size * (1 - 2 * pad), size * (1 - 2 * pad));
            var img = ir.gameObject.AddComponent<Image>();
            img.sprite = icon; img.preserveAspect = true; img.raycastTarget = false;
        }

        private static void Count(RectTransform root, string text, float size, TextAnchor corner)
        {
            if (string.IsNullOrEmpty(text)) return;
            // outlined digits that stay readable on a 40-px tile (never smaller than 14 px)
            var t = Kit.Title(root, text, Mathf.Max(14, Mathf.RoundToInt(size * 0.36f)), Color.white, corner, "Count");
            t.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(size * 0.04f, -size * 0.06f);
            t.rectTransform.offsetMax = new Vector2(-size * 0.04f, 0);
            t.raycastTarget = false;
        }

        /// <summary>
        /// Counts per origin that add up to <paramref name="total"/> (largest remainder): an effect that lost stacks (consumed, decayed)
        /// keeps each origin's share.
        /// </summary>
        public static List<EffectSource> Normalise(List<EffectSource> sources, int total)
        {
            var list = new List<EffectSource>();
            int sum = 0;
            foreach (var s in sources) if (s.Count > 0) sum += s.Count;
            if (sum <= 0 || total <= 0) return list;
            var rems = new List<(double rem, EffectSource s, int n)>();
            int given = 0;
            foreach (var s in sources)
            {
                if (s.Count <= 0) continue;
                double exact = (double)s.Count * total / sum;
                int n = (int)Math.Floor(exact);
                given += n;
                rems.Add((exact - n, s, n));
            }
            rems.Sort((a, b) => b.rem.CompareTo(a.rem));
            for (int i = 0; i < rems.Count; i++)
            {
                int n = rems[i].n + (i < total - given ? 1 : 0);
                if (n > 0) list.Add(new EffectSource { Key = rems[i].s.Key, Icon = rems[i].s.Icon, Name = rems[i].s.Name, Count = n });
            }
            list.Sort((a, b) => b.Count.CompareTo(a.Count));
            return list;
        }
    }

    /// <summary>
    /// The tooltip of an effect tile: its name, what it does, and "From": a compact row of the origin skills' tiles with how many
    /// stacks each gave (and the skill's name under it). A tap anywhere closes it; one at a time, over everything.
    /// Parts: "EffectTooltip", "EffectTitle", "EffectBody", "EffectSources" (holding "Source:&lt;key&gt;").
    /// </summary>
    public static class EffectTooltip
    {
        private static GameObject _open;
        public static bool IsOpen => _open != null;
        public static RectTransform Current => _open != null ? (RectTransform)_open.transform : null;

        public static void Close()
        {
            if (_open != null) Ui.DestroyGo(_open);
            _open = null;
        }

        public static RectTransform Show(RectTransform anchor, EffectInfo info)
        {
            Close();
            SkillTooltip.Close();
            if (anchor == null || info == null) return null;
            var canvas = anchor.GetComponentInParent<Canvas>();
            var root = canvas != null ? (RectTransform)canvas.rootCanvas.transform : (RectTransform)anchor.root;
            var layer = Ui.Panel(root, new Color(0, 0, 0, 0.001f), "EffectTooltip");
            Ui.Stretch(layer.rectTransform);
            layer.transform.SetAsLastSibling();
            var catcher = layer.gameObject.AddComponent<Button>();
            catcher.transition = Selectable.Transition.None;
            catcher.onClick.AddListener(Close);
            _open = layer.gameObject;

            float w = Mathf.Min(760, root.rect.width > 100 ? root.rect.width - 40 : 760);
            var panel = Ui.Rect(layer.transform, "Popover");
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0);
            var plate = Ui.RoundPanel(panel, new Color32(0x22, 0x1C, 0x30, 255), 24, "Plate");
            plate.raycastTarget = false;
            plate.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Ui.Stretch(plate.rectTransform);
            UiShapes.Outline(panel, EffectTile.FillOf(info.Tone), 24, 5);
            var col = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            col.padding = new RectOffset(26, 26, 20, 22);
            col.spacing = 8;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            panel.sizeDelta = new Vector2(w, 0);

            var title = SliceKit.Chunky(panel, info.Title + (string.IsNullOrEmpty(info.Count) ? "" : "  ×" + info.Count.TrimStart('×')), 40, Color.white, TextAnchor.MiddleLeft, "EffectTitle");
            title.textWrappingMode = TextWrappingModes.Normal; title.raycastTarget = false;
            if (!string.IsNullOrEmpty(info.Body))
            {
                var body = Ui.Label(panel, info.Body, 27, new Color(0.9f, 0.88f, 0.96f), TextAnchor.UpperLeft, "EffectBody");
                body.textWrappingMode = TextWrappingModes.Normal; body.overflowMode = TextOverflowModes.Overflow; body.raycastTarget = false;
            }
            if (info.Sources.Count > 0)
            {
                var cap = Ui.Label(panel, "From", 24, new Color(0.7f, 0.66f, 0.82f), TextAnchor.MiddleLeft, "EffectFrom");
                cap.raycastTarget = false;
                // a compact wrapping row of origin tiles, each with its name under it
                var row = Ui.Rect(panel, "EffectSources");
                var grid = row.gameObject.AddComponent<GridLayoutGroup>();
                const float tile = 76, cellW = 128;
                grid.cellSize = new Vector2(cellW, tile + 34);
                grid.spacing = new Vector2(8, 8);
                grid.childAlignment = TextAnchor.UpperLeft;
                int perRow = Mathf.Max(1, Mathf.FloorToInt((w - 52 + 8) / (cellW + 8)));
                int rows = (info.Sources.Count + perRow - 1) / perRow;
                var rle = row.gameObject.AddComponent<LayoutElement>();
                rle.preferredHeight = rle.minHeight = rows * (tile + 34) + (rows - 1) * 8;
                foreach (var s in info.Sources)
                {
                    var cell = Ui.Rect(row, "Cell:" + s.Key);
                    var t = EffectTile.Source(cell, s, tile, info.Tone);
                    t.anchorMin = t.anchorMax = new Vector2(0.5f, 1); t.pivot = new Vector2(0.5f, 1); t.anchoredPosition = Vector2.zero;
                    var name = Ui.Label(cell, s.Name ?? "", 18, new Color(0.86f, 0.84f, 0.92f), TextAnchor.UpperCenter, "SourceName");
                    name.rectTransform.anchorMin = new Vector2(0, 0); name.rectTransform.anchorMax = new Vector2(1, 0); name.rectTransform.pivot = new Vector2(0.5f, 0);
                    name.rectTransform.sizeDelta = new Vector2(0, 32); name.rectTransform.anchoredPosition = Vector2.zero;
                    name.textWrappingMode = TextWrappingModes.Normal; name.overflowMode = TextOverflowModes.Ellipsis; name.raycastTarget = false;
                }
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            // above the tile, below it when there is no room, always inside the screen
            Vector2 local = root.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            float ah = anchor.rect.height * Mathf.Abs(anchor.lossyScale.y / Mathf.Max(0.0001f, root.lossyScale.y));
            float h = panel.rect.height, half = root.rect.height / 2;
            float y = local.y + ah / 2 + 14;
            if (y + h > half - 20)
            {
                panel.pivot = new Vector2(0.5f, 1);
                y = local.y - ah / 2 - 14;
                if (y - h < -half + 20) { panel.pivot = new Vector2(0.5f, 0.5f); float room = Mathf.Max(0, half - 20 - h / 2); y = Mathf.Clamp(local.y, -room, room); }
            }
            float hw = root.rect.width / 2 - w / 2 - 20;
            panel.anchoredPosition = new Vector2(Mathf.Clamp(local.x, -Mathf.Max(0, hw), Mathf.Max(0, hw)), y);
            UiTween.PopIn(panel, 0.12f);
            return panel;
        }
    }
}
