using System;
using System.Collections.Generic;
using TMPro;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The home pieces of UI kit v2 (board "New · home", tools/art/kit_layouts.json screen "home"): the board nav shared by
    /// every main tab, the avatar frame, the season bar, the level hex, the side rails with their timer chips, the quick band,
    /// the big START button and the edge tabs. Each loads its kit sprite by id and otherwise draws the board's fallback.
    /// </summary>
    public static partial class KitV2
    {
        /// <summary>Height of the board nav (px at 1080) and of the top bar.</summary>
        public const float NavDesign = 237, TopBarDesign = 237;

        /// <summary>Horizontal distance between the nav tiles' centres (board: 117, 328, 540, 752, 963).</summary>
        public const float NavPitch = 211.5f;

        public static readonly Color RailFill = new Color32(0x1D, 0x1B, 0x33, 0x8C);
        /// <summary>The home side rails: one calm translucent navy panel and its single thin rim (no inner highlight).</summary>
        public static readonly Color RailCalm = new Color32(0x16, 0x18, 0x34, 0xB4), RailRim = new Color32(0x6E, 0x7C, 0xC8, 0x70);
        public static readonly Color QuickBandFill = new Color32(0x1D, 0x1B, 0x33, 0x73);
        public static readonly (Color top, Color bottom) Gold = (Theme.Hex(0xFFD46B), Theme.Hex(0xE8902A));
        public static readonly (Color top, Color bottom) HexGold = (Theme.Hex(0xF7B52A), Theme.Hex(0xD8862A));
        public static readonly (Color top, Color bottom) Start = (Theme.Hex(0xFFF0A0), Theme.Hex(0xF7B52A));
        public static readonly Color AvatarWindow = Theme.Hex(0x5B4B9B);

        // ---- nav ------------------------------------------------------------------------------------------------

        /// <summary>The two looks of the bottom nav.</summary>
        public enum NavLayout
        {
            /// <summary>The board's fixed slots (<see cref="NavPitch"/> apart) with gaps between the tiles.</summary>
            Spaced,
            /// <summary>The tiles edge to edge across the full width, no gaps; the active one wider and raised (owner, 2026-11-28).</summary>
            Touching,
        }

        /// <summary>
        /// THE switch of the nav's look (owner, 2026-11-28: "try a version of the buttons where they fully touch"):
        /// <see cref="NavLayout.Touching"/>; <see cref="NavLayout.Spaced"/> is the board's original spaced layout.
        /// </summary>
        public const NavLayout NavStyle = NavLayout.Touching;

        /// <summary>Forces the nav's look (showcase screenshots: before / after); null = <see cref="NavStyle"/>.</summary>
        public static NavLayout? NavStyleOverride;

        /// <summary>Centre the nav icons by their solid art (<see cref="KitArt.SolidOffsetX"/>); off only for the showcase's "before" shots.</summary>
        public static bool NavCentreSolidArt = true;

        /// <summary>Touching nav: width of the active tile; the others share the rest of the 1080 equally (5 tabs: 210 each).</summary>
        public const float NavActiveWidth = 240;

        /// <summary>Touching nav: top of the inactive tiles and of the raised active one (board px from the bar's top; both end at the bar's bottom).</summary>
        public const float NavTileTop = 20, NavActiveTop = -12;

        /// <summary>Touching nav: side of an inactive tile's icon, the label size of the active one, how far its icon may rise over the tile.</summary>
        public const float NavIconSide = 150, NavActiveFont = 40, NavIconRise = 40;

        /// <summary>The navy lip along the bottom of <c>nav_tile</c> / <c>nav_tile_active</c> (board px): icons centre on the face above it.</summary>
        public const float NavTileLip = 36, NavActiveLip = 22;

        /// <summary>The 9-slice border given to <c>nav_tile_active</c> in code (imported without one) so the wider active tile keeps its corners.</summary>
        public static readonly Vector4 NavActiveBorder = new Vector4(48, 48, 48, 48);

        /// <summary>Touching nav: width of each inactive tile for <paramref name="n"/> tabs.</summary>
        public static float NavTileWidth(int n, bool anyActive) =>
            n <= 0 ? 0 : anyActive && n > 1 ? (DesignWidth - NavActiveWidth) / (n - 1) : anyActive ? DesignWidth : DesignWidth / n;

        /// <summary>
        /// The board's bottom nav: a navy band, the inactive tabs as dark icon tiles, the active one raised in purple with its
        /// label, the red "!" marker (<see cref="Badge"/>). Every tab keeps its place (owner, 2026-11-28: "always the same, with
        /// future elements locked"): a locked tab is the dark tile with its icon dimmed and the lock on it (<see cref="LockedIcon"/>).
        /// Every icon is centred on its tile by its solid art (<see cref="NavIcon"/>). <paramref name="layout"/> (default
        /// <see cref="NavStyle"/>) picks the touching or the spaced look. A bar along the bottom of <paramref name="root"/> whose
        /// design (1080 x <see cref="NavDesign"/>) <paramref name="fit"/> scales to the width.
        /// </summary>
        public static RectTransform Nav(RectTransform root, IList<KitTab> tabs, out KitDesignFit fit, NavLayout? layout = null)
        {
            var bar = Ui.Rect(root, "MainTabs");
            bar.anchorMin = Vector2.zero; bar.anchorMax = new Vector2(1, 0); bar.pivot = new Vector2(0.5f, 0);
            bar.sizeDelta = new Vector2(0, NavDesign); bar.anchoredPosition = Vector2.zero;
            var design = Ui.Rect(bar, "Nav");
            design.anchorMin = design.anchorMax = design.pivot = new Vector2(0, 1);
            // no band of its own (owner 2026-12-02: "a weird background"): the screen's scene shows behind the tiles; the invisible
            // band still keeps taps on the nav from reaching the body under it
            var band = Place(design, "Bar", 0, 0, 1080, NavDesign + 40).gameObject.AddComponent<Image>();
            band.color = new Color(0, 0, 0, 0);
            band.raycastTarget = true;
            if ((layout ?? NavStyleOverride ?? NavStyle) == NavLayout.Touching) NavTouching(design, tabs);
            else NavSpaced(design, tabs);
            fit = bar.gameObject.AddComponent<KitDesignFit>();
            fit.Target = design; fit.DesignHeight = NavDesign;
            fit.Apply();
            return bar;
        }

        /// <summary>The board's spaced nav: fixed slots <see cref="NavPitch"/> apart, centred on 540.</summary>
        private static void NavSpaced(RectTransform design, IList<KitTab> tabs)
        {
            int n = tabs.Count;
            for (int i = 0; i < n; i++)
            {
                var t = tabs[i];
                float cx = 540 + (i - (n - 1) / 2f) * NavPitch;
                RectTransform tile;
                if (t.Active)
                {
                    tile = Box(design, "nav_tile_active", cx - 93.5f, -16, 187, 224, Purple.top, 26.7f, 6.7f, Ink, Purple.bottom, "Tab:" + t.Id).rectTransform;
                    IconLabel(tile, t.Icon, t.Label, 8, 0, 171, 224, 149, 36, 22, 12, centreSolid: NavCentreSolidArt);
                }
                else
                {
                    tile = Box(design, "nav_tile", cx - 88, 34, 176, 176, NavTile, 26.7f, 6.7f, Ink, null, "Tab:" + t.Id).rectTransform;
                    var icon = NavCentreSolidArt ? NavIcon(tile, t.Icon, 88, 88, 134) : Icon(tile, t.Icon, 21, 21, 134, 134, "Icon"); // off: the old placement (before shots)
                    if (t.Locked) LockedIcon(tile, icon);
                }
                if (t.Badge && !t.Locked) Badge(tile, "Badge");
                var click = t.OnClick;
                Tap(tile, () => click?.Invoke());
            }
        }

        /// <summary>
        /// The touching nav (the owner's reference): the tiles edge to edge over the full 1080, sharing their borders; the
        /// active tile <see cref="NavActiveWidth"/> wide, raised, purple, its icon rising over its top and its label above the
        /// lip, no marker (you are there); the inactive ones icon only, the red "!" in their top-right corner.
        /// </summary>
        private static void NavTouching(RectTransform design, IList<KitTab> tabs)
        {
            int n = tabs.Count;
            bool anyActive = false;
            string activeId = null;
            foreach (var t in tabs) { anyActive |= t.Active; if (t.Active) activeId = t.Id; }
            float w = NavTileWidth(n, anyActive), x = 0;
            var placed = new List<(string id, RectTransform tile, Rect to)>();
            TMPro.TMP_Text activeLabel = null;
            Image activeIcon = null;
            for (int i = 0; i < n; i++)
            {
                var t = tabs[i];
                float tw = t.Active ? (n > 1 ? NavActiveWidth : DesignWidth) : w;
                RectTransform tile;
                if (t.Active)
                {
                    float th = NavDesign - NavActiveTop;
                    tile = Place(design, "Tab:" + t.Id, x, NavActiveTop, tw, th);
                    var img = tile.gameObject.AddComponent<Image>();
                    img.raycastTarget = false;
                    var sliced = KitArt.Sliced("nav_tile_active", NavActiveBorder);
                    if (Kit3Art.IsV3(sliced)) Kit3Art.Apply(img, sliced); // kit v3: slot_purple, sliced at its own scale
                    else if (sliced != null) { img.sprite = sliced; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1; img.color = Color.white; }
                    else Fallback(img, Purple.top, 26.7f, 6.7f, Ink, Purple.bottom);
                    // the icon-label group's cell: from above the tile (the icon rises over it) down to the lip
                    var cell = Place(tile, "Face", 0, -NavIconRise, tw, th + NavIconRise - NavActiveLip);
                    cell.anchorMax = new Vector2(1, 1); cell.sizeDelta = new Vector2(0, cell.sizeDelta.y); // follows the tile's width while it animates
                    (activeIcon, activeLabel) = IconLabel(cell, t.Icon, t.Label, 16, 0, tw - 32, cell.sizeDelta.y, tw - 32, NavActiveFont, 24, centreSolid: NavCentreSolidArt);
                    FollowMiddle(activeIcon.rectTransform, tw); FollowMiddle(activeLabel.rectTransform, tw);
                }
                else
                {
                    float th = NavDesign - NavTileTop;
                    tile = Box(design, "nav_tile", x, NavTileTop, tw, th, NavTile, 26.7f, 6.7f, Ink, null, "Tab:" + t.Id).rectTransform;
                    var icon = NavIcon(tile, t.Icon, tw / 2, (th - NavTileLip) / 2, NavIconSide);
                    if (t.Locked) FollowMiddle(LockedIcon(tile, icon).rectTransform, tw);
                    FollowMiddle(icon.rectTransform, tw);
                    if (t.Badge && !t.Locked) Badge(tile, "Badge");
                }
                var click = t.OnClick;
                Tap(tile, () => click?.Invoke());
                placed.Add((t.Id, tile, new Rect(tile.anchoredPosition, tile.sizeDelta)));
                x += tw;
            }
            AnimateNav(placed, activeId, activeLabel, activeIcon);
        }

        /// <summary>
        /// Re-anchors a piece placed at board px in a tile of width <paramref name="width"/> on the tile's horizontal middle (owner
        /// 2026-12-02: while a tile glided to its new width its icon stayed where the final width puts it, then snapped).
        /// </summary>
        private static void FollowMiddle(RectTransform rt, float width)
        {
            // a left-anchored piece (KitV2.At): the same spot measured from the middle instead of the left edge
            rt.anchorMin = new Vector2(0.5f, rt.anchorMin.y); rt.anchorMax = new Vector2(0.5f, rt.anchorMax.y);
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x - width / 2, rt.anchoredPosition.y);
        }

        /// <summary>The nav as last built (tab id → its tile's position and size) and its open tab: the next nav morphs from it.</summary>
        private static readonly Dictionary<string, Rect> _lastNav = new Dictionary<string, Rect>();
        private static string _lastNavActive;

        /// <summary>The open tab of the nav built last (a screen shown again compares its own with it).</summary>
        public static string LastNavActive => _lastNavActive;

        /// <summary>Seconds of the nav's switch animation.</summary>
        public const float NavSwitchTime = 0.35f;

        /// <summary>
        /// A switch of the open tab glides (owner 2026-12-02: "a nice smooth animation, not a jarring switch"): every tile moves and
        /// resizes from where it was in the last nav to its new place (the new tab rising and widening, the old one settling), the new
        /// tab's label fades in and its icon pops. Same tab or no earlier nav: no animation.
        /// </summary>
        private static void AnimateNav(List<(string id, RectTransform tile, Rect to)> placed, string activeId, TMPro.TMP_Text label, Image icon)
        {
            bool animate = Application.isPlaying && _lastNavActive != null && activeId != null && _lastNavActive != activeId;
            var from = new Dictionary<string, Rect>(_lastNav);
            _lastNav.Clear();
            foreach (var p in placed) _lastNav[p.id] = p.to;
            _lastNavActive = activeId;
            if (!animate) return;
            foreach (var p in placed)
            {
                if (!from.TryGetValue(p.id, out var a)) continue;
                var tile = p.tile; var b = p.to;
                tile.anchoredPosition = a.position; tile.sizeDelta = a.size;
                UiTweens.Play(tile.gameObject, "navmove", NavSwitchTime, k =>
                {
                    if (tile == null) return;
                    float e = 1 - (1 - k) * (1 - k) * (1 - k); // ease out
                    tile.anchoredPosition = Vector2.LerpUnclamped(a.position, b.position, e);
                    tile.sizeDelta = Vector2.LerpUnclamped(a.size, b.size, e);
                }, () => { if (tile != null) { tile.anchoredPosition = b.position; tile.sizeDelta = b.size; } });
            }
            if (label != null)
            {
                if (!label.gameObject.TryGetComponent<CanvasGroup>(out var cg)) cg = label.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0;
                UiTweens.Play(label.gameObject, "navlabel", NavSwitchTime, k => { if (cg != null) cg.alpha = k; }, () => { if (cg != null) cg.alpha = 1; });
            }
            if (icon != null)
            {
                var rt = icon.rectTransform;
                UiTweens.Play(icon.gameObject, "navicon", NavSwitchTime * 1.2f, k =>
                {
                    if (rt == null) return;
                    // grows from the inactive icon's size (owner 2026-12-02: the big active icon flashed over the small tile, then snapped)
                    float start = NavIconSide / Mathf.Max(1f, rt.sizeDelta.y);
                    float pop = k < 0.7f ? Mathf.Lerp(start, 1.06f, Mathf.SmoothStep(0, 1, k / 0.7f)) : Mathf.Lerp(1.06f, 1f, (k - 0.7f) / 0.3f);
                    rt.localScale = Vector3.one * pop;
                }, () => { if (rt != null) rt.localScale = Vector3.one; });
            }
        }

        /// <summary>A locked entry's label colour.</summary>
        public static readonly Color LockedLabel = new Color(1, 1, 1, 0.55f);

        /// <summary>How dark a locked entry's icon is drawn (multiplied onto the art).</summary>
        public static readonly Color LockedTint = new Color(0.36f, 0.34f, 0.48f, 0.85f);

        /// <summary>
        /// A not yet unlocked entry (nav tab, quick band slot): its icon dimmed (<see cref="LockedTint"/>) and the lock
        /// (<see cref="LockSprite"/>) centred on it, 50 % of the icon's shorter side. Returns the lock ("Lock").
        /// </summary>
        public static Image LockedIcon(RectTransform owner, Image icon)
        {
            icon.color = icon.sprite != null ? LockedTint : Color.clear;
            var r = icon.rectTransform;
            float x = r.anchoredPosition.x, y = -r.anchoredPosition.y, w = r.sizeDelta.x, h = r.sizeDelta.y;
            float side = Mathf.Min(w, h) * 0.5f;
            return Icon(owner, LockSprite(), x + (w - side) / 2, y + (h - side) / 2, side, side, "Lock");
        }

        /// <summary>THE lock glyph of locked UI (nav tiles, quick band, pips, part tiles, tabs, cards, lab nodes): the kit <c>pip_lock</c> (<see cref="LockId"/>), else the drawn lock (<c>SummonArt.Icon("lock")</c>).</summary>
        public static Sprite LockSprite() => KitArt.Get(LockId) ?? RogueStars.Client.World.SummonArt.Icon("lock");

        // ---- top bar ------------------------------------------------------------------------------------------------

        /// <summary>How far a kit v3 frame used as an edge band (top bar, edge tabs) reaches past the screen edge (board px): its rim there is off screen.</summary>
        public const float TopBandBleed = 70;

        /// <summary>The navy top bar band with its dark bottom edge (board 0,0 1080×237).</summary>
        public static void TopBand(Transform design)
        {
            if (Kit3Art.For("topbar") != null && KitArt.Get("topbar") != null)
            {
                // kit v3 has no band piece: the steel frame bleeds past the top and both sides, only its bottom rim shows
                Box(design, "topbar", -TopBandBleed, -TopBandBleed, 1080 + 2 * TopBandBleed, TopBarDesign + TopBandBleed, Navy, 1, 0, null, null, "Bar");
                return;
            }
            Box(design, "topbar", 0, 0, 1080, TopBarDesign, Navy, 1, 0, null, null, "Bar");
            Box(design, "topbar_edge", 0, TopBarDesign - 8, 1080, 8, Ink, 1, 0, null, null, "Edge");
        }

        /// <summary>
        /// The avatar: a purple window with the portrait inside the gold frame (board window 128 at (x+14, y+14), frame 155 at
        /// (x, y)). Returns the frame rect (the level badge hangs off it).
        /// </summary>
        public static RectTransform AvatarFrame(Transform parent, float x, float y, Sprite portrait, out Image portraitImage)
        {
            var holder = Place(parent, "AvatarFrame", x, y, 155, 155);
            if (Kit3Art.IsV3(KitArt.Get("avatar_frame")))
            {
                // kit v3: the frame's face is opaque, so the frame goes under the portrait (the window is just its holder)
                Box(holder, "avatar_frame", 0, 0, 155, 155, Color.clear, 1, 0, null, null, "Frame");
                var w3 = Box(holder, "avatar_window", 18, 18, 119, 119, Color.clear, 21.3f, 0, null, null, "Avatar");
                portraitImage = Icon(w3.rectTransform, portrait, 0, 0, 119, 119, "Portrait");
                return holder;
            }
            bool art = KitArt.Get("avatar_frame") != null;
            // fallback: the gold gradient square (navy rim) with the purple window on top; art: the window under the frame sprite
            if (!art) Box(holder, "avatar_gold", 0, 0, 155, 155, Gold.top, 32, 6.7f, Ink, Gold.bottom, "Gold");
            var window = Box(holder, "avatar_window", 14, 14, 128, 128, AvatarWindow, 21.3f, 0, null, null, "Avatar");
            portraitImage = Icon(window.rectTransform, portrait, 4, 4, 120, 120, "Portrait");
            if (art) Box(holder, "avatar_frame", 0, 0, 155, 155, Color.clear, 1, 0, null, null, "Frame");
            else UiShapes.Outline(window.rectTransform, Ink, 21.3f, 4, "Inner");
            return holder;
        }

        // ---- season bar --------------------------------------------------------------------------------------------

        /// <summary>
        /// The season bar (board: bar 219,323 643×101, fill inset 7, hex 187,312 112) at <paramref name="x"/>,
        /// <paramref name="y"/> = the bar's top-left: a navy-rimmed track, the gold fill to <paramref name="progress"/>, the
        /// level hex with <paramref name="level"/>, the centred text and the chest. Returns the bar rect.
        /// </summary>
        public static RectTransform SeasonBar(Transform parent, float x, float y, float progress, string level, string text, Sprite chest, string name = "SeasonBar", Sprite tierBadge = null)
        {
            const float w = 643, h = 101;
            var holder = Place(parent, name, x, y, w, h);
            var rs = RSControls.Bar(holder, RSFill.Season, Mathf.Clamp01(progress), null, true, 0, "Rim");
            if (rs != null)
            {
                // rollout A: the modular season bar (season frame, track, the purple season fill)
                rs.leftInset = 72; // the level hex sits over the left end
                rs.Layout();
                var st = Text(holder, text, 105, 28, 420, 45, 40, Color.white, TextAnchor.MiddleCenter, "SeasonProgress");
                KitFit.On(st, 24);
                if (chest != null) Icon(holder, chest, 530, -1, 101, 102, "Reward");
                SeasonTier(holder, tierBadge, level);
                return holder;
            }
            Box(holder, "season_bar_track", 7, 7, w - 14, h - 14, BarFill, 16, 0, null, null, "Track");
            var fill = Box(holder, "season_bar_fill", 7, 7, Mathf.Max(32, (w - 14) * Mathf.Clamp01(progress)), h - 14, Yellow.top, 16, 0, null, Yellow.bottom, "Fill");
            fill.gameObject.SetActive(progress > 0.001f);
            Box(holder, "season_bar", 0, 0, w, h, Color.clear, 21.3f, 6.7f, Ink, null, "Rim");
            var t = Text(holder, text, 105, 28, 420, 45, 40, Color.white, TextAnchor.MiddleCenter, "SeasonProgress");
            KitFit.On(t, 24);
            if (chest != null) Icon(holder, chest, 530, -1, 101, 102, "Reward");
            SeasonTier(holder, tierBadge, level);
            return holder;
        }

        /// <summary>Height (board px) of the season tier badge over the bar's left end; its centre sits where the level hex's did (x 24).</summary>
        public const float SeasonTierHeight = 132, SeasonTierCx = 24;

        /// <summary>
        /// The season tier over the bar's left end: the kit v3 rank badge (<c>01 rank_&lt;tier&gt;</c>) with the tier number on its star,
        /// else the level hex.
        /// </summary>
        private static void SeasonTier(RectTransform holder, Sprite badge, string level)
        {
            if (badge == null || badge.rect.height <= 0) { LevelHex(holder, -32, -11, 112, level, "Tier"); return; }
            float bh = SeasonTierHeight, bw = bh * badge.rect.width / badge.rect.height;
            var tier = Place(holder, "Tier", SeasonTierCx - bw / 2, (101 - bh) / 2, bw, bh);
            var img = tier.gameObject.AddComponent<Image>();
            img.sprite = badge; img.preserveAspect = true; img.raycastTarget = false;
            var t = Text(tier, level, 0, bh * 0.3f, bw, bh * 0.36f, 40, Color.white, TextAnchor.MiddleCenter, "TierText");
            KitFit.On(t, 22);
        }

        /// <summary>The level hexagon (flat top, gold gradient, navy rim) with its number.</summary>
        public static RectTransform LevelHex(Transform parent, float x, float y, float size, string level, string name = "LevelHex")
        {
            var holder = Place(parent, name, x, y, size, size);
            var s = KitArt.Get("level_hex");
            if (s != null)
            {
                var img = holder.gameObject.AddComponent<Image>();
                img.raycastTarget = false; img.sprite = s; img.preserveAspect = true;
            }
            else
            {
                Image Hex(string n, float inset, Color c)
                {
                    var rt = Ui.Rect(holder, n);
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                    float side = size - 2 * inset;
                    rt.sizeDelta = new Vector2(side * UiShapes.HexAspect * 1.155f, side * 1.04f);
                    rt.localRotation = Quaternion.Euler(0, 0, 90); // pointy-top sprite → flat top, points left and right
                    var img = rt.gameObject.AddComponent<Image>();
                    img.raycastTarget = false; img.sprite = UiShapes.Hex; img.color = c;
                    return img;
                }
                Hex("Rim", 0, Ink);
                var face = Hex("Face", 9, Color.white);
                // the gradient runs top to bottom on screen: the hex is rotated, so it runs along its local x
                face.gameObject.AddComponent<KitHGradient>().Set(HexGold.top, HexGold.bottom);
            }
            var t = Text(holder, level, 8, 26, size - 16, 56, 42.7f, Color.white, TextAnchor.MiddleCenter, "TierText");
            KitFit.On(t, 22);
            return holder;
        }

        // ---- side rails --------------------------------------------------------------------------------------------

        /// <summary>One entry of a side rail.</summary>
        public sealed class RailEntry
        {
            public string Name, Label;
            /// <summary>Shows the red "!" marker.</summary>
            public bool Badge;
            /// <summary>The open tab of a rail used as tabs (the Shop's and the City's menus): a warm highlight behind it.</summary>
            public bool Active;
            public Sprite Icon;
            public Func<string> Timer;
            public Action OnClick;
        }

        /// <summary>
        /// Board metrics of a rail entry: icon 110, <see cref="IconLabelGap"/>, label lines of <see cref="RailFont"/> (never over
        /// the icon), timer chip 32 + 2, gap 16.
        /// </summary>
        /// <summary>The open entry of a tab rail: a warm translucent plate with a gold rim.</summary>
        public static readonly Color RailActive = new Color(1f, 0.78f, 0.25f, 0.32f), RailActiveRim = new Color(1f, 0.84f, 0.35f, 0.95f);

        public const float RailWidth = 181, RailIcon = 110, RailFont = 28, RailPad = 21, RailGap = 16;

        /// <summary>Height of one rail label line (<see cref="LabelHeight"/> of <see cref="RailFont"/>).</summary>
        public static float RailLine => LabelHeight(RailFont);

        /// <summary>Lines of a rail label ("Starter Pack" → 2: the board breaks two-word labels).</summary>
        public static string RailLabel(string label) =>
            string.IsNullOrEmpty(label) ? "" : label.IndexOf('\n') >= 0 ? label : label.Length > 7 && label.IndexOf(' ') > 0 ? label.Replace(' ', '\n') : label;

        /// <summary>Height of a rail entry in board px.</summary>
        public static float RailEntryHeight(RailEntry e) =>
            RailIcon + IconLabelGap + RailLine * RailLabel(e.Label).Split('\n').Length + (e.Timer != null ? 2 + 32 : 0);

        /// <summary>Height of a whole rail (pads and gaps included).</summary>
        public static float RailHeight(IList<RailEntry> entries)
        {
            if (entries.Count == 0) return 0;
            float h = 2 * RailPad + (entries.Count - 1) * RailGap;
            foreach (var e in entries) h += RailEntryHeight(e);
            return h;
        }

        /// <summary>
        /// A translucent rail at (x, y) with its entries top to bottom: icon, outlined label, red badge (top-right) and timer
        /// chip. Returns the rail; every entry is a button named <see cref="RailEntry.Name"/>; <paramref name="live"/> registers
        /// the timer texts (recomputed every tick).
        /// </summary>
        public static RectTransform SideRail(Transform parent, string name, float x, float y, IList<RailEntry> entries, Action<TMP_Text, Func<string>> live, bool tiles = false)
        {
            float h = RailHeight(entries);
            var rail = Place(parent, name, x, y, RailWidth, h);
            // owner 2026-11-29 ("a sidebar with the additional highlight inside? It's too much"): one calm background, no inner
            // highlight or double frame: a translucent navy rounded panel with a single thin rim. The home (owner 2026-12-02):
            // no shared panel, each button on its own calm tile (tiles)
            if (!tiles)
            {
                var railBg = Place(rail, "RailBg", 0, 0, RailWidth, h).gameObject.AddComponent<Image>();
                railBg.raycastTarget = false;
                Fallback(railBg, RailCalm, 32, 3, RailRim);
            }
            float cy = RailPad;
            foreach (var e in entries)
            {
                float eh = RailEntryHeight(e);
                var hit = Place(rail, e.Name, 0, cy - 8, RailWidth, eh + 16);
                if (tiles)
                {
                    var tile = Place(hit, "Tile", 6, 2, RailWidth - 12, eh + 12).gameObject.AddComponent<Image>();
                    tile.raycastTarget = false;
                    Fallback(tile, RailCalm, 26, 3, RailRim);
                }
                if (e.Active)
                {
                    var on = Place(hit, "Active", 8, 0, RailWidth - 16, eh + 16).gameObject.AddComponent<Image>();
                    on.raycastTarget = false;
                    Fallback(on, RailActive, 26, 3, RailActiveRim);
                }
                string label = RailLabel(e.Label);
                int lines = label.Split('\n').Length;
                // icon over label (the one rule: boxes never overlap), the timer chip under the label
                float block = RailIcon + IconLabelGap + RailLine * lines;
                IconLabel(hit, e.Icon, label, 2, 8, RailWidth - 4, block, RailIcon, RailFont, 18, lines: lines);
                if (e.Timer != null)
                {
                    var chip = Box(hit, "timer_chip", 34, 8 + block + 2, 112, 32, Ink, 18.7f, 0, null, null, "Timer").rectTransform;
                    var tt = Text(chip, "", 0, 0, 112, 32, 26.7f, Color.white, TextAnchor.MiddleCenter, "TimerText", false);
                    live?.Invoke(tt, e.Timer);
                    tt.text = e.Timer();
                }
                if (e.Badge) Badge(hit, "Badge");
                var click = e.OnClick;
                Tap(hit, () => click?.Invoke());
                cy += eh + RailGap;
            }
            return rail;
        }

        // ---- quick band, START, edge tabs ----------------------------------------------------------------------------

        /// <summary>One shortcut on the quick band.</summary>
        public sealed class QuickEntry
        {
            public string Name, Label;
            public Sprite Icon;
            /// <summary>Not unlocked yet: the slot keeps its place, dimmed with the lock (<see cref="LockedIcon"/>).</summary>
            public bool Locked;
            /// <summary>The red "!": something waits there (Patrol: a patrol to take or a full haul; Gather: a full store).</summary>
            public bool Badge;
            public Action OnClick;
        }

        /// <summary>Distance between the quick band's slots (board: 116, 354, 592, 830 for 133 px icons).</summary>
        public const float QuickPitch = 238, QuickBandHeight = 171;

        /// <summary>The translucent quick band (board 64,1659 952×171 for four) with its shortcuts, centred on 540.</summary>
        public static RectTransform QuickBand(Transform parent, float y, IList<QuickEntry> entries)
        {
            int n = entries.Count;
            float w = n * QuickPitch;
            var band = Place(parent, "QuickBand", 540 - w / 2, y, w, QuickBandHeight);
            // no shared band (owner 2026-12-02): each shortcut on its own calm tile
            for (int i = 0; i < n; i++)
            {
                var e = entries[i];
                var hit = Place(band, e.Name, i * QuickPitch, 0, QuickPitch, QuickBandHeight);
                var tile = Place(hit, "Tile", 14, 0, QuickPitch - 28, QuickBandHeight).gameObject.AddComponent<Image>();
                tile.raycastTarget = false;
                Fallback(tile, RailCalm, 30, 3, RailRim);
                var (icon, label) = IconLabel(hit, e.Icon, e.Label, 4, 0, QuickPitch - 8, QuickBandHeight, 133, 31, 20, 10);
                if (e.Locked) { LockedIcon(hit, icon); label.color = LockedLabel; }
                else if (e.Badge) Badge(icon.rectTransform, "Badge");
                var click = e.OnClick;
                Tap(hit, () => click?.Invoke());
            }
            return band;
        }

        /// <summary>
        /// The big yellow START (board 272,1867 533×208): navy shadow 11 px under it, the glossy yellow face with a navy rim and
        /// the darker lip along the bottom. Returns the button rect (children: Face).
        /// </summary>
        public static RectTransform StartButton(Transform parent, float x, float y, float w, float h, string name, bool purple = false)
        {
            var holder = Place(parent, name, x, y, w, h + 11);
            if (RSControls.Available)
            {
                // rollout A: the gold modular face (the caller's Tap on the holder keeps the click; UiPress the feedback); purple:
                // the Dark Side's START (design §4.3)
                var rsFace = Place(holder, "Face", 0, 0, w, h).gameObject.AddComponent<Image>();
                rsFace.raycastTarget = false;
                RSControls.Face(rsFace, purple ? RSColor.Purple : RSColor.Gold);
                return holder;
            }
            var s = KitArt.Get("start_button");
            if (s != null)
            {
                var img = Place(holder, "Face", 0, 0, w, h).gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                Skin(img, "start_button");
                return holder;
            }
            Box(holder, "start_shadow", 0, 11, w, h, Ink, 32, 0, null, null, "Shadow");
            var face = Box(holder, "start_face", 0, 0, w, h, Start.top, 32, 8, Ink, Start.bottom, "Face");
            var lip = Place(face.rectTransform, "Lip", 8, h - 8 - 22, w - 16, 22);
            var li = lip.gameObject.AddComponent<Image>();
            li.raycastTarget = false; UiShapes.Round(li, 11); li.color = new Color32(0xC8, 0x78, 0x14, 0x66);
            var gloss = Place(face.rectTransform, "Gloss", 22, 12, w - 44, h * 0.3f);
            var gi = gloss.gameObject.AddComponent<Image>();
            gi.raycastTarget = false; UiShapes.Round(gi, 18); gi.color = new Color(1, 1, 1, 0.28f);
            return holder;
        }

        /// <summary>
        /// An edge tab flush with the screen edge (board: Guild 0,1893 192×181 on the left, Modes 888,1893 on the right): the
        /// outer corners square (drawn past the edge), the inner ones rounded, icon over its label.
        /// </summary>
        public static RectTransform EdgeTab(Transform parent, bool left, float y, Sprite icon, string label, string name, Action onClick)
        {
            const float w = 192, h = 181;
            float x = left ? 0 : 1080 - w;
            var holder = Place(parent, name, x, y, w, h);
            var s = KitArt.Get(left ? "edge_tab_left" : "edge_tab_right");
            // kit v3: the steel frame bleeds past the screen edge (only the inner rim shows), like the code-drawn tab
            bool bleed = s == null || Kit3Art.IsV3(s);
            float over = s == null ? 40 : TopBandBleed;
            var bgRt = Place(holder, "Bg", bleed && left ? -over : 0, 0, bleed ? w + over : w, h);
            var bg = bgRt.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            if (s != null) Skin(bg, left ? "edge_tab_left" : "edge_tab_right");
            else Fallback(bg, NavTile, 32, 6.7f, Ink);
            IconLabel(holder, icon, label, 6, 0, w - 12, h, 90, 34, 22, 24, iconDx: left ? -3 : 3);
            Tap(holder, onClick);
            return holder;
        }
    }

    /// <summary>A horizontal colour gradient (left → right in local space) multiplied onto a graphic: rotated pieces (the level hex).</summary>
    public sealed class KitHGradient : UnityEngine.UI.BaseMeshEffect
    {
        public Color Left = Color.white, Right = Color.gray;

        public void Set(Color left, Color right)
        {
            Left = left; Right = right;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var r = ((RectTransform)transform).rect;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float t = r.width > 0.01f ? Mathf.InverseLerp(r.xMax, r.xMin, v.position.x) : 0;
                var g = Color.Lerp(Left, Right, t);
                var c = (Color)v.color;
                v.color = new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
