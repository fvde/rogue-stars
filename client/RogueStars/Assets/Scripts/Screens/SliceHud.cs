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
    /// Look helpers of the vertical slice: the chunky outlined display text (white with a dark stroke), pill chips with an
    /// icon on the left, and placement in reference pixels (a 1080-px-wide portrait screen, scaled to the real width).
    /// </summary>
    public static class SliceKit
    {
        public static readonly Color Ink = new Color32(0x1E, 0x16, 0x24, 255);
        public static readonly Color PillDark = new Color32(0x24, 0x1E, 0x34, 235);
        public static readonly Color PillEdge = new Color32(0x0E, 0x0A, 0x14, 255);

        /// <summary>White display text with the one thin dark outline (<see cref="Ui.Outlined"/>: numbers, titles).</summary>
        public static TMP_Text Chunky(Transform parent, string text, int size, Color? color = null, TextAnchor align = TextAnchor.MiddleCenter, string name = "Label")
        {
            var t = Ui.Display(parent, text != null ? text.Replace("→", "»") : text, size, color ?? Color.white, align, name);
            KitLabel.SetFont(t, true);
            t.fontSize = size; // exact: chunky text is sized against the references (no Theme.Type scaling)
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return Ui.Outlined(t, Ink);
        }

        /// <summary>Places a rect by its centre and size in reference pixels (from the top or the bottom edge of the parent).</summary>
        public static RectTransform Place(RectTransform rt, float scale, float x, float y, float w, float h, bool fromBottom = false, float refHeight = 2400)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, fromBottom ? 0 : 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w * scale, h * scale);
            rt.anchoredPosition = fromBottom ? new Vector2(x * scale, (refHeight - y) * scale) : new Vector2(x * scale, -y * scale);
            return rt;
        }

        /// <summary>
        /// A full-width backdrop clipped to <paramref name="height"/> px from the top of <paramref name="parent"/>: a sprite covers
        /// the box at its own aspect (never stretched), <paramref name="zoom"/> enlarges it about the top centre and
        /// <paramref name="shiftUp"/> (px) slides it up, so the art's lower edge can be cropped away. No sprite: the drawn arena.
        /// </summary>
        public static Image Backdrop(RectTransform parent, Sprite sprite, float height, string name, float zoom = 1f, float shiftUp = 0f)
        {
            var box = Ui.Rect(parent, name);
            box.anchorMin = new Vector2(0, 1); box.anchorMax = new Vector2(1, 1); box.pivot = new Vector2(0.5f, 1);
            box.sizeDelta = new Vector2(0, height); box.anchoredPosition = Vector2.zero;
            box.gameObject.AddComponent<RectMask2D>();
            var img = Ui.Panel(box, Color.white, "Art");
            img.raycastTarget = false;
            var rt = img.rectTransform;
            float width = parent.rect.width;
            if (sprite == null || sprite.rect.height <= 0 || width <= 0)
            {
                img.sprite = sprite ?? HudArt.Arena();
                Ui.Stretch(rt);
                return img;
            }
            img.sprite = sprite;
            float k = Mathf.Max(width / sprite.rect.width, height / sprite.rect.height) * zoom;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(sprite.rect.width * k, sprite.rect.height * k);
            rt.anchoredPosition = new Vector2(0, shiftUp);
            return img;
        }

        /// <summary>An icon image (HudArt) at a reference position.</summary>
        public static Image Icon(RectTransform parent, string id, float scale, float x, float y, float size, bool fromBottom = false, string name = null)
        {
            var img = Ui.Panel(parent, Color.white, name ?? "Icon:" + id);
            img.sprite = HudArt.Icon(id);
            img.preserveAspect = true;
            img.raycastTarget = false;
            Place(img.rectTransform, scale, x, y, size, size, fromBottom);
            return img;
        }

        /// <summary>A dark rounded pill with an outline at a reference position.</summary>
        public static Image Pill(RectTransform parent, float scale, float x, float y, float w, float h, Color fill, string name, bool fromBottom = false)
        {
            var edge = Ui.RoundPanel(parent, PillEdge, h * scale / 2, name);
            edge.raycastTarget = false;
            Place(edge.rectTransform, scale, x, y, w, h, fromBottom);
            float t = Mathf.Max(4, 6 * scale);
            var face = Ui.RoundPanel(edge.transform, fill, h * scale / 2 - t, "Face");
            face.raycastTarget = false;
            Ui.Stretch(face.rectTransform, t, t, t, t);
            // inner bevel: a dark lip along the bottom, a soft gloss over the top half
            var lip = Ui.RoundPanel(face.transform, new Color(0, 0, 0, 0.22f), h * scale / 2 - t, "Lip");
            lip.raycastTarget = false;
            Ui.Stretch(lip.rectTransform);
            lip.rectTransform.anchorMax = new Vector2(1, 0.3f);
            var gloss = Ui.RoundPanel(face.transform, new Color(1, 1, 1, 0.12f), h * scale / 3, "Gloss");
            gloss.raycastTarget = false;
            gloss.rectTransform.anchorMin = new Vector2(0, 0.52f); gloss.rectTransform.anchorMax = new Vector2(1, 0.92f);
            gloss.rectTransform.offsetMin = new Vector2(h * scale * 0.3f, 0); gloss.rectTransform.offsetMax = new Vector2(-h * scale * 0.3f, 0);
            return edge;
        }
    }

    /// <summary>
    /// The run's HUD floating over the world board and its decision sheets: the battle's top strip (<see cref="BattleHud"/>:
    /// level with the XP line, the full-width HP bar with the heart on top, ATK / DEF, settings, coins), same pieces, positions
    /// and look as in the fight (owner review 2026-11-29: "use the in-fight UI consistently"), scaled from board px to the
    /// holder's width. Board-only: no Round / Skip, the level pill's tap shows the "Run level … · XP" tip, the settings button
    /// opens the pause menu; the boss rail down the left edge (<see cref="BossRail"/>). Names kept for tests: TopStrip,
    /// SettingsButton, HpBar, HpFill, AtkChip, DefChip, RunLevel, LvNumber, XpFill, CoinsChip, BossClock (the rail),
    /// RollCounter, MinibossMarker:i, ClockFill.
    /// </summary>
    public sealed class SliceHud
    {
        /// <summary>The battle strip this HUD shows.</summary>
        public BattleHud Strip;
        /// <summary>The strip (TopStrip), a direct child of the parent, scaled by <see cref="Scale"/>; its parts in board px.</summary>
        public RectTransform Root;
        public Image XpFill;
        /// <summary>The HP fill (its anchorMax.x is the value).</summary>
        public RectTransform HpFill;
        public TMP_Text Level, HpText, Atk, Def, Coins, Skills;
        public RectTransform CoinsChip, AtkPill, DefPill, HpBar, SettingsButton;
        /// <summary>Holder px per board px.</summary>
        public float Scale;

        public string XpText => Strip.XpText;

        /// <summary>Plain-text view (tests): "HP a / b | ATK n | DEF n | Lv n | XP x / y | SKILLS n".</summary>
        public string Summary => Strip.Summary;

        /// <summary>Builds the strip at the top of <paramref name="parent"/> (a full-screen rect of width <paramref name="width"/>).</summary>
        /// <summary>How far the board's HUD strip sits higher than the battle's (board px): its first row 36 px from the top.</summary>
        public const float BoardLift = BattleHud.Row1 - 36;

        public static SliceHud Build(RectTransform parent, float width, Action onCog, Action onLevel, bool coins)
        {
            var b = BattleHud.Build(parent, coins, onCog, null, null, onLevel);
            var h = new SliceHud
            {
                Strip = b, Root = b.Root, Scale = width / KitV2.DesignWidth,
                XpFill = b.XpFill, HpFill = b.HpFill, Level = b.Level, HpText = b.HpText, Atk = b.Atk, Def = b.Def, Coins = b.Coins,
                CoinsChip = b.CoinsChip, AtkPill = b.AtkPill, DefPill = b.DefPill, HpBar = b.HpBar, SettingsButton = b.SettingsButton,
            };
            b.Root.localScale = new Vector3(h.Scale, h.Scale, 1); // pivot top-left: the battle's design container, scaled the same way
            // on the board the strip hugs the top of the (safe-area) screen: no empty band above it (owner playtest 2026-12-01)
            b.Root.anchoredPosition += new Vector2(0, BoardLift * h.Scale);
            if (b.Coins != null) b.Coins.text = "-";
            // no Round / Skip on the board
            b.Round.gameObject.SetActive(false);
            b.SkipButton.gameObject.SetActive(false);
            // the pills pop about their centres (stat changes, level-ups, shop buys): same rects, centred pivots
            foreach (var rt in new[] { b.RunLevel, b.HpBar, b.AtkPill, b.DefPill, b.CoinsChip }) CentrePivot(rt);
            return h;
        }

        private static void CentrePivot(RectTransform rt)
        {
            if (rt == null) return;
            var size = rt.sizeDelta;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition += new Vector2(size.x / 2, -size.y / 2);
        }

        /// <summary>The shown values (<see cref="BattleHud.Show"/>) and the skills book's count.</summary>
        public void Show(RunHudStats st, int level, float xpFrac, int skills, bool known = true, bool inRun = true)
        {
            Strip.Show(st, level, xpFrac, skills, known, inRun);
            if (Skills != null) Skills.text = skills.ToString();
        }

        // ---- the boss rail ----------------------------------------------------------------------------------------------

        /// <summary>
        /// The boss rail down the left edge (reference 1): the boss skull on top, a dark track filling up (blue → red) as the
        /// boss wakes, a skull pip per clock miniboss (bright once passed), the dice icon and "n/N" (rolls / the roll the
        /// boss is expected after) at the bottom. Named BossClock (tests).
        /// </summary>
        /// <summary>The boss rail's fill as last drawn (-1: none yet, a new run starts there without a glide).</summary>
        private static float _shownBossFill = -1;

        /// <summary>Forget the last fill (a new run's rail starts where it is, no glide from the last run).</summary>
        public static void ResetBossFill() => _shownBossFill = -1;

        /// <summary>Seconds the boss rail's fill takes to glide to its new value.</summary>
        public const float BossFillSeconds = 0.6f;

        public static RectTransform BossRail(RectTransform parent, BossClockInfo info, float s)
        {
            var root = Ui.Rect(parent, "BossClock");
            Ui.Stretch(root);
            float top = 800, bottom = 1240, x = 74;
            // a standard vertical bar (owner: not warped at the ends): uniform round caps (radius = half the width), a navy
            // edge and a dark face, like the kit's other bars turned upright
            var face = VerticalBar(root, s, x, (top + bottom) / 2, 56, bottom - top + 40, new Color32(0x14, 0x12, 0x22, 245), "ClockTrack");
            // the clock only fills during a run: a lower value is a new run, drawn where it is
            float from = _shownBossFill < 0 || info.Fill < _shownBossFill ? info.Fill : _shownBossFill;
            _shownBossFill = info.Fill;
            if (info.Fill > 0.001f || from > 0.001f)
            {
                // the fill: a gradient from calm blue at the bottom to the awakening's colour at its top
                var hot = Color.Lerp(new Color32(0x5C, 0xC8, 0xF4, 255), new Color32(0xF0, 0x4A, 0x52, 255), info.Fill);
                var holder = Ui.Rect(face, "ClockFillHolder");
                holder.anchorMin = Vector2.zero; holder.anchorMax = new Vector2(1, Mathf.Max(info.Fill, 0.08f));
                holder.offsetMin = holder.offsetMax = Vector2.zero;
                // the fill glides from where it was (owner 2026-12-02: "needs to fill smoothly"), the bar is rebuilt on every refresh
                float target = Mathf.Max(info.Fill, 0.08f), start = Mathf.Max(from, 0.08f);
                if (Application.isPlaying && Mathf.Abs(target - start) > 0.001f)
                {
                    holder.anchorMax = new Vector2(1, start);
                    UiTweens.Play(holder.gameObject, "fill", BossFillSeconds, k =>
                    {
                        if (holder == null) return;
                        float e = 1 - (1 - k) * (1 - k);
                        holder.anchorMax = new Vector2(1, Mathf.Lerp(start, target, e));
                        holder.offsetMax = Vector2.zero;
                    }, () => { if (holder != null) { holder.anchorMax = new Vector2(1, target); holder.offsetMax = Vector2.zero; } });
                }
                var fill = Ui.RoundPanel(holder, Color.white, 18 * s, "ClockFill");
                fill.raycastTarget = false;
                Ui.Stretch(fill.rectTransform);
                var grad = Ui.Panel(fill.transform, Color.white, "ClockGradient");
                grad.sprite = HudArt.Gradient(new Color32(0x3C, 0x9C, 0xE8, 255), hot);
                grad.raycastTarget = false;
                Ui.Stretch(grad.rectTransform, 3 * s, 3 * s, 3 * s, 3 * s);
                var shine = Ui.Panel(fill.transform, new Color(1, 1, 1, 0.25f), "Shine");
                shine.raycastTarget = false;
                shine.rectTransform.anchorMin = new Vector2(0.2f, 0.04f); shine.rectTransform.anchorMax = new Vector2(0.38f, 0.96f);
                shine.rectTransform.offsetMin = shine.rectTransform.offsetMax = Vector2.zero;
            }
            for (int i = 0; i < info.Markers.Count; i++)
            {
                var m = info.Markers[i];
                float y = bottom - (bottom - top) * m.At;
                // a framed pip: dark ring, then the skull
                var frame = Ui.Dot(root, SliceKit.PillEdge, 66 * s, "MinibossFrame:" + i);
                var fle = frame.GetComponent<LayoutElement>(); if (fle != null) fle.ignoreLayout = true;
                frame.raycastTarget = false;
                SliceKit.Place(frame.rectTransform, s, x, y, 66, 66);
                UiShapes.Outline(frame.rectTransform, m.Passed ? (Color)new Color32(0xF0, 0xCC, 0x6A, 255) : new Color32(0x6A, 0x64, 0x80, 255), 33 * s, 4);
                var pip = SliceKit.Icon(root, "skull", s, x, y - 2, 54, false, "MinibossMarker:" + i);
                pip.color = m.Passed ? Color.white : new Color(1, 1, 1, 0.5f);
            }
            SliceKit.Icon(root, "boss_rail_top", s, x, top - 36, 88, false, "BossSkull");
            if (!string.IsNullOrEmpty(info.ApproachText))
            {
                // the boss approaches on the board: how many steps away it hovers (owner playtest 2026-11-28)
                var near = SliceKit.Chunky(root, info.ApproachText, (int)(32 * s), new Color32(0xFF, 0xB4, 0xB0, 255), TextAnchor.MiddleLeft, "BossApproach");
                near.textWrappingMode = TextWrappingModes.NoWrap;
                SliceKit.Place(near.rectTransform, s, x + 150, top - 36, 200, 48);
            }
            SliceKit.Icon(root, "dice", s, x + 4, bottom + 40, 104, false, "RailDice");
            var roll = SliceKit.Chunky(root, ShortRoll(info.RollText), (int)(40 * s), Color.white, TextAnchor.MiddleCenter, "RollCounter");
            SliceKit.Place(roll.rectTransform, s, x + 2, bottom + 112, 160, 50);
            var boss = Ui.Label(root, "BOSS", 2, Color.clear, TextAnchor.MiddleCenter, "BossLabel"); // keeps "BOSS" readable for tests / screen readers
            boss.raycastTarget = false;
            SliceKit.Place(boss.rectTransform, s, x, top - 36, 10, 10);
            return root;
        }

        /// <summary>
        /// An upright bar at (x, y) board coords: its caps are half circles of the bar's width (a horizontal pill's radius would
        /// warp a tall bar's ends). Returns the face (the fill goes inside it).
        /// </summary>
        public static RectTransform VerticalBar(RectTransform parent, float s, float x, float y, float w, float h, Color fill, string name)
        {
            var edge = Ui.RoundPanel(parent, SliceKit.PillEdge, w * s / 2, name);
            edge.raycastTarget = false;
            SliceKit.Place(edge.rectTransform, s, x, y, w, h);
            float t = Mathf.Max(4, 6 * s);
            var face = Ui.RoundPanel(edge.transform, fill, w * s / 2 - t, "Face");
            face.raycastTarget = false;
            Ui.Stretch(face.rectTransform, t, t, t, t);
            return face.rectTransform;
        }

        /// <summary>"Roll 12/30" → "12/30" (the rail shows only the numbers).</summary>
        public static string ShortRoll(string rollText) => string.IsNullOrEmpty(rollText) ? "" : rollText.StartsWith("Roll ") ? rollText.Substring(5) : rollText;
    }
}
