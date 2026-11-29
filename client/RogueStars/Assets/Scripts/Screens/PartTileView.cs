using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The rarity tile of a part (board "New · worm"): rarity tile (<c>tile_&lt;rarity&gt;</c>), item icon (or the slot glyph
    /// in the role colour), slot badge top-left, the red "!" top-right, the big rank letter bottom-left only from Mythic up
    /// (M M+1 … S SS), "Lv.N" bottom-right, the green ▲ level-up mark on the left edge under the slot badge and the rune pip
    /// strip under it. Duplicates have no counter: every owned part item is its own tile (owner 2026-11-28). Board px: a tile
    /// is <c>size</c> square plus the strip (46 px), placed by the caller.
    /// </summary>
    public static class PartTileView
    {
        public const float GridTile = 181, SlotTile = 171, StripHeight = 46;
        /// <summary>A part icon's share of the tile's icon box (centred, it leaves the rank and level corners readable).</summary>
        public const float IconFill = 0.92f;

        /// <summary>Everything a tile shows.</summary>
        public sealed class Data
        {
            public PartDef Def;
            public PartKind Kind;
            public int Rarity, Level;
            public bool Alert, Locked, Equipped, Selected, Empty, Pips = true, Awakened, LevelUp;
            public List<Color?> Gems = new List<Color?>();
            public int OpenSockets;
            public string Caption;
        }

        public static Data From(GameState s, ContentDb c, PartItem p, ISet<string> locks, bool alerts = true)
        {
            var def = PartsSystem.Def(c, p);
            var d = new Data
            {
                Def = def, Kind = def.Kind, Rarity = p.Rarity, Level = p.Level,
                Alert = alerts && GearGuide.Alert(s, c, p, locks) != PartAlert.None,
                Locked = p.Locked || locks != null && locks.Contains(p.Uid), Equipped = PartsSystem.IsEquipped(s, p.Uid),
                OpenSockets = PartsSystem.RuneSlotCount(c, p), Awakened = p.Awaken > 0,
            };
            for (int i = 0; i < d.OpenSockets; i++)
            {
                string ru = i < p.Runes.Count ? p.Runes[i] : null;
                if (!string.IsNullOrEmpty(ru) && s.Parts.Runes.TryGetValue(ru, out var rune)) d.Gems.Add(GemColor(rune.Rarity));
                else d.Gems.Add(null);
            }
            return d;
        }

        /// <summary>Key of everything <see cref="From"/> reads (in-place parts).</summary>
        public static string Key(Data d) => string.Join("|", d.Def?.Id, d.Rarity, d.Level, d.Alert, d.Locked, d.Equipped, d.Selected,
            d.OpenSockets, string.Join(",", d.Gems), d.Awakened, d.Pips, d.Caption, d.LevelUp);

        /// <summary>Pip gem colour of a socketed rune by its rarity (blue, purple, gold).</summary>
        public static Color GemColor(int runeRarity) => runeRarity >= 3 ? Theme.Hex(0xFFC23D) : runeRarity >= 2 ? Theme.Hex(0xC084FC) : Theme.Hex(0x5FD3FF);

        /// <summary>
        /// Build a tile at (0, 0) of a fresh container under <paramref name="parent"/> (board px). Tap → <paramref name="onClick"/>.
        /// Returns the container (size × size + strip), named <paramref name="name"/>.
        /// </summary>
        public static RectTransform Build(Transform parent, Data d, float size, Action onClick, string name)
        {
            float k = size / GridTile;
            var root = Ui.Rect(parent, name);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.sizeDelta = new Vector2(size, size + (d.Pips ? StripHeight : 0));
            if (d.Selected)
            {
                var glow = KitV2.Box(root, "tile_selected", -10, -10, size + 20, size + 20, Theme.Hex(0xFFE14D), 32, 0, null, null, "Selected");
                glow.color = KitArt.Get("tile_selected") != null ? Color.white : Theme.Hex(0xFFE14D);
            }
            if (d.Empty)
            {
                var hole = KitV2.Box(root, "tile_empty", 0, 0, size, size, new Color(0.11f, 0.1f, 0.2f, 0.28f), 24 * k, 5.3f, new Color(0.11f, 0.1f, 0.2f, 0.55f), null, "Tile");
                var g = KitV2.Icon(root, PartArt.SlotGlyph(d.Kind), size * 0.27f, size * 0.24f, size * 0.46f, size * 0.46f, "Glyph", new Color(0.24f, 0.2f, 0.36f, 0.55f));
                if (d.Caption != null) KitV2.Text(root, d.Caption, 4, size * 0.72f, size - 8, size * 0.22f, 28 * k + 4, Theme.Hex(0x6A5A8C), TextAnchor.MiddleCenter, "Caption", false);
                if (d.Alert) AlertBadge(root, size);
                if (onClick != null) KitV2.Tap(root, onClick);
                return root;
            }
            var colors = KitV2.TileColors(d.Rarity);
            var tile = KitV2.Box(root, KitV2.TileId(d.Rarity), 0, 0, size, size, colors.top, 24 * k, 6.7f, KitV2.Ink, colors.bottom, "Tile");
            if (KitArt.Get(KitV2.TileId(d.Rarity)) == null)
            {
                var inner = Ui.Rect(tile.rectTransform, "Inner");
                Ui.Stretch(inner, 6.7f, 6.7f, 6.7f, 6.7f);
                inner.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                UiShapes.Outline(inner, new Color(1, 1, 1, 0.35f), 18 * k, 5.3f);
            }
            if (d.Rarity >= (int)PartRarity.MythicSS) UiShapes.Outline(tile.rectTransform, Theme.Hex(0xFFE14D), 24 * k, 4, "Crown");

            var icon = PartArt.Icon(d.Def);
            float ix = size * 0.177f, isz = size * 0.646f;
            if (icon != null)
            {
                // centred by its visible art, the same visual size for every part: the rect is the drawn art itself
                // (PartArt.IconRect), so the top-left pivot of a board rect no longer pins a wide icon to the box's top
                var f = PartArt.IconRect(icon, d.Def?.Id, ix, ix, isz, IconFill);
                KitV2.Icon(root, icon, f.x, f.y, f.width, f.height, "Icon");
            }
            else KitV2.Icon(root, PartArt.SlotGlyph(d.Kind), ix + isz * 0.08f, ix + isz * 0.06f, isz * 0.84f, isz * 0.84f, "Glyph", PartArt.GlyphColor(d.Def));

            // slot badge (kit slot_badge + the white slot glyph)
            var badge = KitV2.Box(root, "slot_badge", -3, -2, 56, 56, KitV2.SlotBadge, 13.3f, 5.3f, KitV2.Ink, null, "SlotBadge").rectTransform;
            KitV2.Icon(badge, PartArt.SlotGlyph(d.Kind), 13, 13, 30, 30, "Glyph");

            // rank letter only from Mythic up (owner 2026-11-28): below that the tile colour already says the rarity
            if (d.Rarity >= (int)PartRarity.Mythic)
            {
                var rank = KitV2.Text(root, PartArt.RankRich(d.Rarity, 59), 8, size - 61, 120, 67, 58.7f, KitV2.RankColor(d.Rarity), TextAnchor.MiddleLeft, "Rank");
                rank.richText = true;
            }
            // level bottom-right (owner 2026-11-28: where the "xN" copies sat)
            // a "+N" rank (M+1 … S+2) is wider: the level goes smaller and further right so they never touch
            bool wideRank = d.Rarity >= (int)PartRarity.Mythic && PartArt.Rank(d.Rarity).Length > 2;
            KitV2.Text(root, "Lv." + d.Level, size - (wideRank ? 7 : 13) - 110, size - 50, 110, 44, wideRank ? 25 : 32, Color.white, TextAnchor.MiddleRight, "Level");
            if (d.Locked)
            {
                var lk = KitV2.Icon(root, KitV2.LockSprite(), size - 46, 52, 34, 34, "LockIcon");
            }
            if (d.Equipped)
            {
                var eq = KitV2.Box(root, "tile_equipped", size - 44, size - 102, 40, 40, Theme.Good, 20, 4, KitV2.Ink, null, "EquippedMark");
                if (KitArt.Get("tile_equipped") == null) KitV2.Icon(eq.rectTransform, SummonArt.Icon("check"), 6, 6, 28, 28, "Check");
            }
            // equipped and the wallet pays its next level: the one red "!" marker (the hub's Worm tab says the same)
            if (d.Alert) AlertBadge(root, size);
            else if (d.LevelUp) KitV2.Badge(root, "LevelUpBadge");
            if (d.Pips) KitV2.PipStrip(root, (size - 149) / 2, size + 14, d.Gems, d.OpenSockets);
            if (onClick != null) KitV2.Tap(root, onClick);
            return root;
        }

        /// <summary>The red "!" inside the tile's top-right corner (the one kit badge, <see cref="KitV2.Badge"/>).</summary>
        private static void AlertBadge(RectTransform root, float size) => KitV2.Badge(root, "Alert");
    }
}
