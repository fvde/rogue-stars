using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The home's "next feature" banner in UI kit v2 (owner, 2026-11-28: redesign the "1 more level to the next feature" card
    /// with the kit; three options to pick from). One builder, <see cref="UnlockBannerView"/>, draws the option
    /// <see cref="UnlockBanner"/> asks for in a <see cref="BannerWidth"/> × <see cref="BannerHeight"/> board rect. Every piece
    /// is a direct child of the banner and none overlaps another (only the background "Bg" sits under them); texts in the
    /// display font (Paytone One) with the one thin outline; no badge (the one-marker rule).
    /// </summary>
    public static partial class KitV2
    {
        /// <summary>The three looks of the next-feature banner (the owner picks one: HubScreen.TeaserStyle).</summary>
        public enum UnlockBanner
        {
            /// <summary>A: a compact navy pill, the feature's icon dimmed with the lock in a round button, "New feature in 2 levels".</summary>
            Pill,
            /// <summary>B: the cream feature band, a level hex counting the levels down, the line and a mini progress bar to the unlock level.</summary>
            Band,
            /// <summary>C: a locked tile preview (the feature's icon dimmed with the lock), the feature's name, its level and a chip with the levels to go.</summary>
            Tile,
        }

        /// <summary>What the banner shows: the next unlock (Rules' NextUnlock, turned into display values by the screen).</summary>
        public sealed class UnlockBannerInfo
        {
            /// <summary>Main levels still to clear (0: unlocking now).</summary>
            public long LevelsToGo;
            /// <summary>The main level that unlocks it and the main levels cleared.</summary>
            public long Level, Cleared;
            /// <summary>0–1 of the way to the unlock level (levels cleared / its level).</summary>
            public float Progress;
            /// <summary>The feature's name (option C only: A and B keep the surprise).</summary>
            public string Name;
            /// <summary>The feature's art (A and C draw it dimmed with the lock).</summary>
            public Sprite Icon;
        }

        /// <summary>The locked feature's icon on the banner: a light silhouette (the nav's darker <see cref="LockedTint"/> vanishes on the navy disc).</summary>
        public static readonly Color BannerSilhouette = new Color(0.58f, 0.56f, 0.74f, 1f);

        /// <summary>Size of the banner (board px): the guide column's width and a guide card's height.</summary>
        public const float BannerWidth = 660, BannerHeight = 120;

        /// <summary>"2 levels", "1 level".</summary>
        public static string LevelsText(long n) => n == 1 ? "1 level" : n + " levels";

        /// <summary>Option A's line: "New feature in 2 levels" (no name: a surprise).</summary>
        public static string PillText(long levelsToGo) => levelsToGo <= 0 ? "New feature unlocking" : "New feature in " + LevelsText(levelsToGo);

        /// <summary>Option B's line next to the hex with the count: "levels to a new feature".</summary>
        public static string BandText(long levelsToGo) =>
            levelsToGo <= 0 ? "New feature unlocking" : levelsToGo == 1 ? "level to a new feature" : "levels to a new feature";

        /// <summary>The main line ("TeaserText") of option <paramref name="style"/>.</summary>
        public static string BannerLine(UnlockBanner style, long levelsToGo, long level) =>
            style == UnlockBanner.Pill ? PillText(levelsToGo) : style == UnlockBanner.Band ? BandText(levelsToGo)
            : level > 0 ? "Unlocks at level " + level : "Unlocks soon";

        /// <summary>
        /// The next-feature banner of <paramref name="style"/> under <paramref name="parent"/> (a layout column: it takes
        /// <see cref="BannerHeight"/>; elsewhere it is placed at the parent's top-left). Children: "Bg" and the pieces of the
        /// option, the main line always "TeaserText". Returns the banner (named <paramref name="name"/>).
        /// </summary>
        public static RectTransform UnlockBannerView(Transform parent, UnlockBanner style, UnlockBannerInfo info, string name = "Teaser")
        {
            var holder = Ui.Rect(parent, name);
            var le = holder.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = BannerHeight; le.minHeight = BannerHeight; le.preferredWidth = BannerWidth; le.flexibleWidth = 0;
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0, 1);
            holder.sizeDelta = new Vector2(BannerWidth, BannerHeight);
            switch (style)
            {
                case UnlockBanner.Pill: BannerPill(holder, info); break;
                case UnlockBanner.Band: BannerBand(holder, info); break;
                default: BannerTile(holder, info); break;
            }
            return holder;
        }

        /// <summary>A: the navy <c>hud_pill</c> (560 × 100, centred), the <c>round_button</c> with the dimmed icon and the lock, the line.</summary>
        private static void BannerPill(RectTransform holder, UnlockBannerInfo info)
        {
            const float w = 560, h = 100, x = (BannerWidth - w) / 2, y = (BannerHeight - h) / 2;
            var bg = Box(holder, "hud_pill", x, y, w, h, Ink, h / 2, 5.3f, Ink, null, "Bg");
            bg.color = new Color(bg.color.r, bg.color.g, bg.color.b, 0.92f);
            const float disc = 84, dx = x + 8, dy = y + (h - disc) / 2;
            var button = Circle(holder, "round_button", dx, dy, disc, BarFill, (Ink, 4f));
            button.name = "Disc";
            var icon = NavIcon(button.rectTransform, info.Icon, disc / 2, disc / 2, disc * 0.8f);
            LockedIcon(button.rectTransform, icon);
            icon.color = BannerSilhouette;
            float tx = dx + disc + 14, tw = x + w - 28 - tx;
            var t = Text(holder, BannerLine(UnlockBanner.Pill, info.LevelsToGo, info.Level), tx, y + 14, tw, h - 28, 40, Color.white, TextAnchor.MiddleCenter, "TeaserText");
            KitFit.On(t, 24);
        }

        /// <summary>
        /// B: the cream <c>feature_band</c>, the <c>level_hex</c> with the levels to go (the unlock level once it is reached),
        /// the line, and a mini bar (<c>hud_pill</c> track, <c>season_bar_fill</c>) filled to the unlock level
        /// with "cleared / level".
        /// </summary>
        private static void BannerBand(RectTransform holder, UnlockBannerInfo info)
        {
            const float h = 108, y = (BannerHeight - h) / 2;
            Box(holder, "feature_band", 0, y, BannerWidth, h, Band, 26.7f, 5.3f, Ink, null, "Bg");
            const float hex = 100;
            LevelHex(holder, 10, (BannerHeight - hex) / 2, hex, (info.LevelsToGo > 0 ? info.LevelsToGo : info.Level).ToString(), "Hex");
            float tx = 10 + hex + 12, tw = BannerWidth - 22 - tx;
            // navy on the cream band (white outlined text washes out on it)
            var t = Text(holder, BannerLine(UnlockBanner.Band, info.LevelsToGo, info.Level), tx, y + 8, tw, 44, 34, KitTheme.V3 ? Color.white : Ink, TextAnchor.MiddleLeft, "TeaserText", KitTheme.V3);
            KitFit.On(t, 20);
            // the mini progress bar to the unlock level
            const float bh = 40;
            if (RSControls.Available)
            {
                // rollout A: the modular bar (standard frame, the gold rage fill) with its count
                var holderBar = Place(holder, "Bar", tx, y + h - 10 - bh, tw, bh);
                RSControls.Bar(holderBar, RSFill.Rage, Mathf.Clamp01(info.Progress), info.Cleared + " / " + info.Level, false, 26, "RSBar");
                return;
            }
            var bar = Box(holder, "hud_pill", tx, y + h - 10 - bh, tw, bh, Ink, bh / 2, 0, null, null, "Bar").rectTransform;
            var track = bar.GetComponent<Image>();
            if (track.type == Image.Type.Sliced && !Kit3Art.IsV3(track.sprite)) track.pixelsPerUnitMultiplier = 34 * 2 / bh; // the pill's 34 px ends fit the 40 px bar
            const float inset = 5;
            float fw = (tw - 2 * inset) * Mathf.Clamp01(info.Progress);
            var fill = Box(bar, "season_bar_fill", inset, inset, Mathf.Max(bh - 2 * inset, fw), bh - 2 * inset, Yellow.top, (bh - 2 * inset) / 2, 0, null, Yellow.bottom, "Fill");
            if (fill.type == Image.Type.Sliced) fill.pixelsPerUnitMultiplier = 40 * 2 / (bh - 2 * inset);
            fill.gameObject.SetActive(info.Progress > 0.001f);
            var bt = Text(bar, info.Cleared + " / " + info.Level, 0, 0, tw, bh, 26, Color.white, TextAnchor.MiddleCenter, "BarText");
            KitFit.On(bt, 18);
        }

        /// <summary>
        /// C: the navy rail panel (<c>nav_tile</c> at 75 %), a <c>tile_common</c> with the feature's icon dimmed and the lock, its
        /// name, "Unlocks at level 6" and a <c>timer_chip</c> with the levels to go.
        /// </summary>
        private static void BannerTile(RectTransform holder, UnlockBannerInfo info)
        {
            var bg = Box(holder, "nav_tile", 0, 0, BannerWidth, BannerHeight, RailFill, 32, 0, null, null, "Bg");
            if (bg.sprite != null && bg.sprite == KitArt.Get("nav_tile")) bg.color = new Color(1, 1, 1, 0.75f);
            const float tile = 100, pad = (BannerHeight - tile) / 2;
            var tileImg = Box(holder, "tile_common", pad + 2, pad, tile, tile, TileColors(0).top, 21.3f, 5.3f, Ink, TileColors(0).bottom, "Tile");
            var icon = NavIcon(tileImg.rectTransform, info.Icon, tile / 2, tile / 2, tile * 0.78f);
            LockedIcon(tileImg.rectTransform, icon);
            icon.color = BannerSilhouette;
            const float chipW = 150, chipH = 48;
            float chipX = BannerWidth - 18 - chipW;
            float tx = pad + 2 + tile + 16, tw = chipX - 14 - tx;
            var n = Text(holder, string.IsNullOrEmpty(info.Name) ? "New feature" : info.Name, tx, 12, tw, 50, 40, Color.white, TextAnchor.MiddleLeft, "Name");
            KitFit.On(n, 22);
            var t = Text(holder, BannerLine(UnlockBanner.Tile, info.LevelsToGo, info.Level), tx, 64, tw, 40, 28, Gold.top, TextAnchor.MiddleLeft, "TeaserText");
            KitFit.On(t, 18);
            var chip = Box(holder, "timer_chip", chipX, (BannerHeight - chipH) / 2, chipW, chipH, Ink, chipH / 2, 0, null, null, "Chip").rectTransform;
            var ct = Text(chip, info.LevelsToGo > 0 ? LevelsText(info.LevelsToGo) : "Now", 0, 0, chipW, chipH, 28, Color.white, TextAnchor.MiddleCenter, "ChipText");
            KitFit.On(ct, 18);
        }
    }
}
