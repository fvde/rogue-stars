using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using TMPro;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// UI kit v2 (docs/design/ui-kit-v2.md): the pieces of the owner-approved screen boards ("New · worm" …), placed in board
    /// pixels (1080 wide, y down from the top-left) inside a design container that <see cref="KitDesignFit"/> scales to the
    /// real width. Every piece loads its kit sprite by id (<see cref="KitArt.Get"/>, <c>Resources/Art/Ui/Kit/&lt;id&gt;</c>,
    /// 9-sliced when the sprite has borders) and otherwise draws the board's code-drawn look: navy outlines, flat fills and
    /// two-colour gradients, white outlined display text (tools/art/kit_layouts.json "fallback" entries).
    /// </summary>
    public static partial class KitV2
    {
        /// <summary>Width of the boards (1080 px; 405 css px × 2.667).</summary>
        public const float DesignWidth = 1080;

        // ---- board colours ------------------------------------------------------------------------------------------
        public static readonly Color Navy = Theme.Hex(0x2B2847);
        public static readonly Color Ink = Theme.Hex(0x1D1B33);
        public static readonly Color ParchmentFill = Theme.Hex(0xF3E6C8);
        public static readonly Color PatternLine = new Color32(0xDC, 0xC4, 0x96, 0x40);
        public static readonly Color Plus = Theme.Hex(0x5FD35F);
        public static readonly Color BarFill = Theme.Hex(0x3A3550);
        public static readonly Color Band = Theme.Hex(0xEAD9B0);
        public static readonly Color TabInactive = Theme.Hex(0x5B4B9B);
        public static readonly Color GridPanel = Theme.Hex(0x3E2C2A);
        public static readonly Color GridHeader = Theme.Hex(0x2E201F);
        public static readonly Color SlotBadge = Theme.Hex(0x6A4FD0);
        public static readonly Color DiamondGold = Theme.Hex(0xFFC23D);
        public static readonly Color BadgeRedFill = Theme.Hex(0xFF3B3B);
        public static readonly Color PipLock = Theme.Hex(0x5B5578);
        public static readonly Color ListButton = Theme.Hex(0xE8D5A6), ListRim = Theme.Hex(0xB89A60);
        public static readonly Color PowerBadge = Theme.Hex(0x5B4B9B);
        public static readonly Color NavTile = Theme.Hex(0x3A3550);
        public static readonly (Color top, Color bottom) Yellow = (Theme.Hex(0xFFE86B), Theme.Hex(0xF7B52A));
        public static readonly (Color top, Color bottom) Blue = (Theme.Hex(0x7FD6FF), Theme.Hex(0x3C9EE6));
        public static readonly (Color top, Color bottom) Orange = (Theme.Hex(0xF0A25B), Theme.Hex(0xD97A33));
        public static readonly (Color top, Color bottom) Purple = (Theme.Hex(0x8A6CF0), Theme.Hex(0x5B3FCF));
        public static readonly (Color top, Color bottom) Green = (Theme.Hex(0x8FE39A), Theme.Hex(0x2FA84A));
        public static readonly (Color top, Color bottom) Red = (Theme.Hex(0xFF8F8F), Theme.Hex(0xD93B3B));

        /// <summary>Tile id of a part rarity (0–10): Common … Legendary, every Mythic step = <c>tile_mythic</c>.</summary>
        public static string TileId(int partRarity) =>
            partRarity <= 0 ? "tile_common" : partRarity == 1 ? "tile_rare" : partRarity == 2 ? "tile_epic" : partRarity == 3 ? "tile_legendary" : "tile_mythic";

        /// <summary>Gradient of a rarity tile (board fallbacks: grey, green, blue, purple, red).</summary>
        public static (Color top, Color bottom) TileColors(int partRarity)
        {
            switch (TileId(partRarity))
            {
                case "tile_common": return (Theme.Hex(0xE2E6EC), Theme.Hex(0x9AA3AE));
                case "tile_rare": return Green;
                case "tile_epic": return (Theme.Hex(0x8FC6FF), Theme.Hex(0x3A7FE6));
                case "tile_legendary": return (Theme.Hex(0xD6B0FF), Theme.Hex(0x8B4FE0));
                default: return Red;
            }
        }

        /// <summary>Colour of the big rank letter on a tile (board: gold on Common / Mythic, pale tint on the others).</summary>
        public static Color RankColor(int partRarity)
        {
            switch (partRarity)
            {
                case 1: return Theme.Hex(0xE6FFE9);
                case 2: return Theme.Hex(0xE3F0FF);
                case 3: return Theme.Hex(0xF0E0FF);
                default: return Theme.Hex(0xFFE14D);
            }
        }

        // ---- placement ------------------------------------------------------------------------------------------

        /// <summary>A rect at board position (x, y from the parent's top-left, w × h), outside any layout.</summary>
        public static RectTransform Place(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = Ui.Rect(parent, name);
            return At(rt, x, y, w, h);
        }

        /// <summary>Position an existing rect at board coordinates (top-left anchored; ignores layout).</summary>
        public static RectTransform At(RectTransform rt, float x, float y, float w, float h)
        {
            var le = rt.GetComponent<LayoutElement>() ?? rt.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        /// <summary>
        /// A design container of <paramref name="designHeight"/> board px under a layout parent: a wrapper that takes the
        /// parent's width and the scaled height, its child (returned) 1080 wide, scaled to fit (<see cref="KitDesignFit"/>).
        /// </summary>
        public static RectTransform DesignBlock(Transform parent, string name, float designHeight, out KitDesignFit fit)
        {
            var wrap = Ui.Rect(parent, name);
            var le = wrap.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = designHeight; le.flexibleWidth = 1;
            var inner = Ui.Rect(wrap, "Design");
            inner.anchorMin = inner.anchorMax = inner.pivot = new Vector2(0, 1);
            inner.anchoredPosition = Vector2.zero;
            inner.sizeDelta = new Vector2(DesignWidth, designHeight);
            fit = wrap.gameObject.AddComponent<KitDesignFit>();
            fit.Target = inner; fit.Layout = le; fit.DesignHeight = designHeight;
            fit.Apply();
            return inner;
        }

        // ---- surfaces -------------------------------------------------------------------------------------------

        /// <summary>The kit sprite of <paramref name="id"/> on <paramref name="img"/> (white, sliced when bordered); false = none.</summary>
        public static bool Skin(Image img, string id)
        {
            // rollout A: the universal tile of the package for the tile ids it covers (migration.json)
            var tile = RSControls.TileOf(id);
            if (tile.HasValue && RSControls.ApplyTile(img, tile.Value)) return true;
            var s = KitArt.Get(id);
            if (s == null) return false;
            if (Kit3Art.Apply(img, s)) return true;
            img.sprite = s;
            img.type = s.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.pixelsPerUnitMultiplier = 1;
            img.color = Color.white;
            return true;
        }

        /// <summary>
        /// A kit piece at board coordinates: its sprite when present, else a rounded box in <paramref name="fill"/> (a vertical
        /// gradient when <paramref name="bottom"/> is set) with a navy <paramref name="border"/>.
        /// </summary>
        public static Image Box(Transform parent, string id, float x, float y, float w, float h, Color fill, float radius,
            float border = 0, Color? borderColor = null, Color? bottom = null, string name = null)
        {
            var rt = Place(parent, name ?? id, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (!Skin(img, id)) Fallback(img, fill, radius, border, borderColor, bottom);
            return img;
        }

        /// <summary>The code-drawn look of a kit piece on an existing image.</summary>
        public static void Fallback(Image img, Color fill, float radius, float border = 0, Color? borderColor = null, Color? bottom = null)
        {
            UiShapes.Round(img, Mathf.Max(1, radius));
            if (bottom.HasValue)
            {
                img.color = Color.white;
                var g = img.gameObject.AddComponent<KitGradient>();
                g.Set(fill, bottom.Value);
            }
            else img.color = fill;
            if (border > 0) UiShapes.Outline(img.rectTransform, borderColor ?? Ink, Mathf.Max(1, radius), border);
        }

        /// <summary>A filled circle (badges, the power icon backing) inside rings (outermost first), all code-drawn without the kit sprite.</summary>
        public static Image Circle(Transform parent, string id, float x, float y, float size, Color fill, params (Color color, float width)[] rings)
        {
            var rt = Place(parent, id, x, y, size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (Skin(img, id)) { img.preserveAspect = true; return img; }
            img.sprite = UiShapes.Circle; img.type = Image.Type.Simple;
            if (rings == null || rings.Length == 0) { img.color = fill; return img; }
            img.color = rings[0].color;
            float inset = rings[0].width;
            for (int i = 1; i <= rings.Length; i++)
            {
                var c = i < rings.Length ? rings[i].color : fill;
                var layer = Ui.Rect(rt, i < rings.Length ? "Ring" : "Fill");
                Ui.Stretch(layer, inset, inset, inset, inset);
                var li = layer.gameObject.AddComponent<Image>();
                li.raycastTarget = false; li.sprite = UiShapes.Circle; li.color = c;
                if (i < rings.Length) inset += rings[i].width;
            }
            return img;
        }

        /// <summary>A diamond (rotated rounded square) at board coordinates: copy counts, pip gems.</summary>
        public static Image Diamond(Transform parent, string id, float x, float y, float size, Color fill, float border, Color? tint = null)
        {
            var holder = Place(parent, id, x, y, size, size);
            var s = KitArt.Get(id);
            if (s != null)
            {
                var si = holder.gameObject.AddComponent<Image>();
                si.raycastTarget = false; si.sprite = s; si.preserveAspect = true; si.color = tint ?? Color.white;
                return si;
            }
            float side = size * 0.68f;
            var rt = Ui.Rect(holder, "Shape");
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(side, side);
            rt.localRotation = Quaternion.Euler(0, 0, 45);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            UiShapes.Round(img, side * 0.14f);
            img.color = tint ?? fill;
            if (border > 0) UiShapes.Outline(rt, Ink, side * 0.14f, border);
            return img;
        }

        /// <summary>White display text with the one thin navy outline (<see cref="Ui.Outlined"/>, no drop shadow), placed at board coordinates.</summary>
        public static TMP_Text Text(Transform parent, string text, float x, float y, float w, float h, float size, Color? color = null,
            TextAnchor align = TextAnchor.MiddleCenter, string name = "Text", bool outline = true)
        {
            var t = Kit.Title(parent, text, Mathf.RoundToInt(size), color ?? Color.white, align, name);
            At(t.rectTransform, x, y, w, h);
            if (outline) Ui.Outlined(t, Ink); else Ui.Plain(t);
            return t;
        }

        /// <summary>An icon sprite fitted into a board rect (no raycasts); a null sprite leaves an empty rect.</summary>
        public static Image Icon(Transform parent, Sprite sprite, float x, float y, float w, float h, string name = "Icon", Color? tint = null)
        {
            var rt = Place(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = sprite; img.preserveAspect = true;
            img.color = sprite == null ? Color.clear : tint ?? Color.white;
            return img;
        }

        /// <summary>Make a placed rect tappable (transparent hit area over it).</summary>
        public static Button Tap(RectTransform rt, Action onClick, string name = null)
        {
            var img = rt.GetComponent<Image>();
            if (img == null) { img = rt.gameObject.AddComponent<Image>(); img.color = Color.clear; }
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            if (name != null) rt.name = name;
            return b;
        }

        // ---- composite pieces ------------------------------------------------------------------------------------

        /// <summary>The navy pip strip under a tile: 5 sockets = gems (filled), empty sockets (open) and locks (not yet).</summary>
        public static RectTransform PipStrip(Transform parent, float x, float y, IList<Color?> gems, int open, int total = 5, string name = "Pips")
        {
            const float w = 149, h = 32;
            var strip = Box(parent, "pip_strip", x, y, w, h, BarFill, 16, 0, null, null, name).rectTransform;
            float step = 27, gem = 30;
            float x0 = (w - (total - 1) * step - gem) / 2;
            for (int i = 0; i < total; i++)
            {
                float px = x0 + i * step;
                if (i < gems.Count && gems[i].HasValue)
                {
                    // the coloured gem sprite of this colour (pip_gem_blue / _purple / _gold), else the tinted code-drawn diamond
                    var id = PipGemId(gems[i].Value);
                    if (id != null && KitArt.Get(id) != null) Diamond(strip, id, px + 2, (h - gem) / 2 + 3, gem - 4, gems[i].Value, 0, Color.white).name = "Gem";
                    else Diamond(strip, "pip_gem", px, (h - gem) / 2 + 1, gem, gems[i].Value, 2.7f, gems[i].Value).name = "Gem";
                }
                // empty socket: darker than the code strip, lighter than the kit's near-black pip_strip (else it disappears on it)
                else if (i < open) Diamond(strip, "pip_socket", px + 5, (h - gem) / 2 + 6, gem - 10, KitArt.Get("pip_strip") != null ? Theme.Hex(0x48426A) : Theme.Hex(0x22203A), 2.2f).name = "Socket";
                else
                {
                    // the kit padlock (22 × 22 spec, fitted into the socket), else the code-drawn grey lock block
                    var l = KitArt.Get(LockId) != null ? Icon(strip, LockSprite(), px + 4, (h - 24) / 2, 22, 24, "Lock") : Box(strip, LockId, px + 7, 7, 16, 19, PipLock, 5.3f);
                    l.name = "Lock";
                }
            }
            return strip;
        }

        /// <summary>Kit gem sprites by the gem colours the tiles use (<c>PartTileView.GemColor</c>: blue, purple, gold).</summary>
        private static readonly (string id, Color color)[] PipGems =
        {
            ("pip_gem_blue", Theme.Hex(0x5FD3FF)), ("pip_gem_purple", Theme.Hex(0xC084FC)), ("pip_gem_gold", Theme.Hex(0xFFC23D)),
        };

        /// <summary>The kit gem sprite id of a pip colour (the nearest of blue / purple / gold, if close), else null (code-drawn, tinted).</summary>
        public static string PipGemId(Color c)
        {
            string best = null;
            float bestD = 0.06f; // squared RGB distance: only (near) exact matches
            foreach (var g in PipGems)
            {
                float dr = c.r - g.color.r, dg = c.g - g.color.g, db = c.b - g.color.b, d = dr * dr + dg * dg + db * db;
                if (d < bestD) { bestD = d; best = g.id; }
            }
            return best;
        }

        /// <summary>Kit icon id of each currency with one (tools/art/bar_icons.json; the normalised set is <see cref="KitArt.BarIcons"/>).</summary>
        public static readonly Dictionary<string, string> CurrencyIconIds = new Dictionary<string, string>
        {
            { Currencies.Stamina, KitArt.StaminaIcon }, { Currencies.Diamonds, "icon_diamond" }, { Currencies.Ore, "icon_ore" },
            { Currencies.Biomass, "icon_biomass" }, { Currencies.Metal, "icon_metal" }, { Currencies.GearCores, "icon_gear_cores" },
            { Currencies.Grain, "icon_grain" }, { Currencies.HeroXp, "icon_hero_xp" }, { Currencies.Data, "icon_data" },
            { Currencies.ArenaMedals, "icon_arena_medals" }, { Currencies.GuildMarks, "icon_guild_marks" }, { Currencies.AlienTokens, "icon_signals" },
            { Currencies.BlueprintTokens, "icon_schematics" }, { Currencies.PartTokens, "icon_crates" }, { Currencies.HeroTickets, "icon_crests" },
            { Currencies.MountTickets, "icon_saddles" }, { Currencies.HeroSigils, "icon_star_sigils" }, { Currencies.MountBolts, "icon_hangar_bolts" },
            { RogueStars.Rules.Systems.ProgressionCurrencies.PartAwakenCores, "icon_awaken_cores" }, { Currencies.Fuel, "icon_fuel" },
            { Currencies.ArenaTickets, "icon_arena_tickets" }, { Currencies.BurrowKeys, "icon_burrow_keys" }, { Currencies.InvasionAttempts, "icon_invasion_attempts" },
        };

        /// <summary>
        /// The icon of a currency in kit chrome (the one lookup: top bar pills, START cost, explainers): its kit icon
        /// (<see cref="CurrencyIconIds"/>) when imported, stamina the blue bolt (<see cref="StaminaIcon"/>), else the game's icon.
        /// </summary>
        public static Sprite CurrencyIcon(string c)
        {
            if (c == Currencies.Stamina) return StaminaIcon();
            return (c != null && CurrencyIconIds.TryGetValue(c, out var kit) ? KitArt.Get(kit) : null) ?? RogueStars.Client.World.SummonArt.LegacyCurrencyIcon(c);
        }

        /// <summary>The navy pill of a currency in the top bar: icon, amount, the green "+" (tap = <paramref name="onPlus"/>).</summary>
        public static RectTransform CurrencyPill(Transform parent, float x, float y, float w, Sprite icon, string amount, Action onPlus, string name) =>
            CurrencyPill(parent, x, y, w, GridPillHeight, icon, amount, onPlus, name, false);

        /// <summary>A currency pill's height (board px) and the grid it sits in: up to 6, two rows of 3.</summary>
        public const float GridPillHeight = 78, GridPillWidth = 214, GridPillGap = 10;

        /// <summary>
        /// The currency pill (owner playtest 2026-12-02): the navy pill, a big icon on its left end, the amount large; no "+": the
        /// whole pill does what the "+" did (<paramref name="onTap"/>). With <paramref name="timer"/> the amount sits higher and a
        /// small "Timer" line (a regen countdown, filled by the caller) under it.
        /// </summary>
        public static RectTransform CurrencyPill(Transform parent, float x, float y, float w, float h, Sprite icon, string amount, Action onTap, string name, bool timer)
        {
            var pill = Box(parent, "currency_pill", x, y, w, h, Ink, h / 2, 0, null, null, name).rectTransform;
            // the icon a little bigger than the pill, centred on its left cap
            var ir = Ui.Rect(pill, "Icon");
            ir.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            ir.anchorMin = ir.anchorMax = new Vector2(0, 0.5f); ir.pivot = new Vector2(0.5f, 0.5f);
            ir.anchoredPosition = new Vector2(h / 2, 0); ir.sizeDelta = new Vector2(h * 1.08f, h * 1.08f);
            var img = ir.gameObject.AddComponent<Image>();
            img.sprite = icon != null && !KitArt.IsBarIcon(icon) ? KitArt.Opaque(icon) : icon; img.preserveAspect = true; img.raycastTarget = false;
            float tx = h * 1.02f, tw = w - tx - h * 0.22f;
            // the number always uses the whole pill (owner playtest 2026-12-02: the stamina number sat small in the top half)
            var t = Text(pill, amount, tx, h * 0.12f, tw, h * 0.76f, h * 0.56f, Color.white, TextAnchor.MiddleCenter, "Amount");
            KitFit.On(t, 20);
            if (timer)
            {
                // a regen countdown: a small chip on the pill's lower edge, shown only while it runs (the caller hides "TimerChip")
                var chip = Box(pill, "timer_chip", tx + tw / 2 - 52, h * 0.74f, 104, h * 0.34f, Ink, h * 0.17f, 0, null, null, "TimerChip").rectTransform;
                var tt = Text(chip, "", 0, 0, 104, h * 0.34f, h * 0.26f, Color.white, TextAnchor.MiddleCenter, "Timer", false);
                KitFit.On(tt, 12);
            }
            Tap(pill, onTap);
            return pill;
        }

        /// <summary>
        /// Where pill <paramref name="i"/> of <paramref name="n"/> goes (board px, top-left): rows of 3 under each other from
        /// <paramref name="top"/>, each row right-aligned to <paramref name="right"/>.
        /// </summary>
        public static Vector2 PillAt(int i, int n, float right, float top)
        {
            int row = i / 3, inRow = Math.Min(3, n - row * 3), col = i % 3;
            float start = right - inRow * GridPillWidth - (inRow - 1) * GridPillGap;
            return new Vector2(start + col * (GridPillWidth + GridPillGap), top + row * (GridPillHeight + GridPillGap));
        }

        /// <summary>A glossy small button (By Rarity blue, the inventory's yellow action) with outlined white text.</summary>
        public static Button SmallButton(Transform parent, string id, float x, float y, float w, float h, (Color top, Color bottom) colors, string label, Action onClick, string name)
        {
            if (RSControls.Available)
            {
                var st = RSControls.Button(parent, label, onClick, RSControls.ColorOf(colors.bottom), w, h, true, null, 37.3f, name);
                At((RectTransform)st.transform, x, y, w, h);
                return st.Button;
            }
            var img = Box(parent, id, x, y, w, h, colors.top, 21.3f, 6.7f, Ink, colors.bottom, name);
            var t = Text(img.rectTransform, label, 8, 0, w - 16, h, 37.3f, Color.white, TextAnchor.MiddleCenter, "Label");
            KitFit.On(t, 20);
            return Tap(img.rectTransform, onClick);
        }

        // ---- battle pieces (board "New · battle") -----------------------------------------------------------------

        public static readonly (Color top, Color bottom) HpRed = (Theme.Hex(0xFF7070), Theme.Hex(0xD62F2F));
        public static readonly (Color top, Color bottom) ShieldBlue = (Theme.Hex(0x9FE2FF), Theme.Hex(0x3FA9F5));
        public static readonly (Color top, Color bottom) RageYellow = (Theme.Hex(0xFFE86B), Theme.Hex(0xF7B52A));
        public static readonly (Color top, Color bottom) SkillSilver = (Theme.Hex(0xDFE3EC), Theme.Hex(0xAAB2C4));
        public static readonly (Color top, Color bottom) SkillActive = (Theme.Hex(0xE7F9C8), Theme.Hex(0xA7D66A));
        public static readonly Color SkillGlow = Theme.Hex(0xB8F05A);
        public static readonly Color ShieldText = Theme.Hex(0x7FD3FF);
        public static readonly Color HitBlue = Theme.Hex(0x7FE0FF);
        public static readonly Color TileInner = new Color(1, 1, 1, 0x99 / 255f);

        /// <summary>The navy HUD pill (level, ATK, DEF, run coins) at board coordinates; <paramref name="alpha"/> 0.8 on the coins row.</summary>
        public static Image HudPill(Transform parent, float x, float y, float w, float h, string name, float alpha = 1)
        {
            var img = Box(parent, "hud_pill", x, y, w, h, Ink, 34.7f, 5.3f, Ink, null, name);
            var c = img.color; img.color = new Color(c.r, c.g, c.b, c.a * alpha);
            return img;
        }

        /// <summary>
        /// A bar in the <c>hp_frame</c> (navy rounded frame) with its fill (<c>hp_red</c>, <c>hp_shield_blue</c>,
        /// <c>hp_rage_yellow</c>; code-drawn: a two-colour gradient with a soft gloss) inset by <paramref name="insetX"/> /
        /// <paramref name="insetY"/>. The frame is drawn on <paramref name="holder"/> (any size / anchors); returns the fill
        /// (anchored left: its anchorMax.x is the value, see <see cref="UiBar"/>).
        /// </summary>
        public static RectTransform Bar(RectTransform holder, string fillId, (Color top, Color bottom) colors, float radius, float insetX, float insetY, float fillRadius = 0)
        {
            // rollout A: the modular bar (standard frame, track, the fill theme of the id; the holder = the frame's visible box)
            var rs = RSControls.Bar(holder, RSControls.FillOf(fillId), 1);
            if (rs != null) return (RectTransform)rs.value.transform;
            var frame = holder.GetComponent<Image>() ?? holder.gameObject.AddComponent<Image>();
            frame.raycastTarget = false;
            if (!Skin(frame, "hp_frame")) Fallback(frame, Ink, radius);
            var track = Ui.Rect(holder, "Track");
            Ui.Stretch(track, insetX, insetY, insetX, insetY);
            var fill = Ui.Rect(track, "Fill");
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.pivot = new Vector2(0, 0.5f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var img = fill.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (!Skin(img, fillId))
            {
                UiShapes.Round(img, Mathf.Max(1, fillRadius));
                img.color = Color.white;
                img.gameObject.AddComponent<KitGradient>().Set(colors.top, colors.bottom);
                // a soft gloss over the upper half
                var gloss = Ui.Rect(fill, "Gloss");
                gloss.anchorMin = new Vector2(0, 0.55f); gloss.anchorMax = new Vector2(1, 0.88f);
                float gx = Mathf.Min(8, fillRadius + 2);
                gloss.offsetMin = new Vector2(gx, 0); gloss.offsetMax = new Vector2(-gx, 0);
                var gi = gloss.gameObject.AddComponent<Image>();
                gi.raycastTarget = false; UiShapes.Round(gi, Mathf.Max(1, fillRadius * 0.6f)); gi.color = new Color(1, 1, 1, 0.22f);
            }
            return fill;
        }

        /// <summary>
        /// A battle skill tile of <paramref name="size"/> board px (181 on the board), centred on its rect: the face
        /// ("Face", <c>skill_tile</c>: light silver, navy rim, white inner line), the skill's icon ("IconArt", inset 29/181) or a
        /// family glyph ("Glyph"), and the hidden firing look ("Active", <c>skill_tile_active</c>: green face, lime glow ring
        /// 8/181 outside the tile). <see cref="SetSkillActive"/> switches it.
        /// </summary>
        public static RectTransform SkillTile(Transform parent, float size, Sprite icon, string glyph, Color glyphColor, string name)
        {
            var rt = Ui.Rect(parent, name);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            float k = size / 181f;
            var active = Ui.Rect(rt, "Active");
            Ui.Stretch(active, -8 * k, -8 * k, -8 * k, -8 * k);
            var ai = active.gameObject.AddComponent<Image>();
            ai.raycastTarget = false;
            if (!Skin(ai, "skill_tile_active"))
            {
                Fallback(ai, SkillGlow, 34 * k);
                var inner = Ui.Rect(active, "ActiveFace");
                Ui.Stretch(inner, 8 * k, 8 * k, 8 * k, 8 * k);
                TileFace(inner, SkillActive, k);
            }
            active.gameObject.SetActive(false);
            var face = Ui.Rect(rt, "Face");
            Ui.Stretch(face);
            var fi = face.gameObject.AddComponent<Image>();
            fi.raycastTarget = false;
            if (!Skin(fi, "skill_tile")) TileFace(face, SkillSilver, k);
            float pad = 29 * k;
            if (icon != null) Icon(rt, icon, pad, pad, size - 2 * pad, size - 2 * pad, "IconArt");
            else Text(rt, glyph, 0, 0, size, size, size * 0.46f, glyphColor, TextAnchor.MiddleCenter, "Glyph");
            return rt;
        }

        /// <summary>
        /// The code-drawn tile: a navy rounded plate, the gradient face inset by the rim (6.7/181; drawn on top, so no face
        /// colour bleeds round the rim's edge) and the white inner line along the face's edge.
        /// </summary>
        private static void TileFace(RectTransform tile, (Color top, Color bottom) colors, float k)
        {
            var rim = tile.GetComponent<Image>() ?? tile.gameObject.AddComponent<Image>();
            rim.raycastTarget = false;
            Fallback(rim, Ink, 26.7f * k);
            var fill = Ui.Rect(tile, "Fill");
            float r = 6.7f * k;
            Ui.Stretch(fill, r, r, r, r);
            var img = fill.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            Fallback(img, colors.top, 20 * k, 0, null, colors.bottom);
            UiShapes.Outline(fill, TileInner, 20 * k, 5.3f * k, "Inner");
        }

        /// <summary>The firing look of a <see cref="SkillTile"/> on / off (the green face with the lime glow).</summary>
        public static void SetSkillActive(RectTransform tile, bool on)
        {
            if (tile == null) return;
            var a = tile.Find("Active");
            var f = tile.Find("Face");
            if (a != null) a.gameObject.SetActive(on);
            if (f != null) f.gameObject.SetActive(!on);
        }

        /// <summary>The navy speed button (<c>speed_button</c>, 207 × 112): the "»" glyph and the speed ("x2", named "SpeedText").</summary>
        public static Button SpeedButton(Transform parent, float x, float y, Sprite glyph, string label, Action onClick, string name = "SpeedButton")
        {
            var img = Box(parent, "speed_button", x, y, 207, 112, Navy, 26.7f, 6.7f, Ink, null, name);
            if (KitArt.Get("speed_button") == null) Icon(img.rectTransform, glyph, 37, 35, 59, 43, "SpeedGlyph");
            // the kit art bakes the "»" at 60-135 of 207: the speed sits clear of it (the code glyph ends at 96)
            bool art = KitArt.Get("speed_button") != null;
            var t = Text(img.rectTransform, label, art ? 136 : 104, 22, art ? 62 : 92, 68, art ? 46 : 53.3f, Color.white, TextAnchor.MiddleCenter, "SpeedText");
            KitFit.On(t, 28);
            return Tap(img.rectTransform, onClick);
        }

        /// <summary>The settings glyph: the kit v3 cog while <see cref="KitTheme.V3"/> is on, else the HUD cog.</summary>
        public static Sprite SettingsGlyph()
        {
            var v3 = Kit3Art.For("icon_settings") != null ? KitArt.Get("icon_settings") : null;
            return v3 ?? RogueStars.Client.World.HudArt.Icon("cog");
        }

        /// <summary>The round settings button: the generic <c>round_button</c> (a navy disc) with the cog glyph on top.</summary>
        public static Button SettingsButton(Transform parent, float x, float y, float size, Sprite cog, Action onClick, string name = "SettingsButton")
        {
            if (RSControls.Available)
            {
                var st = RSControls.RoundButton(parent, "settings", null, null, onClick, RSColor.Blue, size, name);
                At((RectTransform)st.transform, x, y, size, size);
                return st.Button;
            }
            var img = Circle(parent, "round_button", x, y, size, BarFill, (Ink, 5.3f));
            img.name = name;
            if (Kit3Art.IsV3(cog))
            {
                // kit v3: the v3 cog (icons/settings) on the blue round button, no hub needed
                Icon(img.rectTransform, cog, size * 0.19f, size * 0.17f, size * 0.62f, size * 0.62f, "Cog");
                return Tap(img.rectTransform, onClick);
            }
            {
                var g = Icon(img.rectTransform, cog, size * 0.2f, size * 0.2f, size * 0.6f, size * 0.6f, "Cog", Theme.Hex(0xE8ECF6));
                // the imported cog has an opaque white hole: a navy hub over it
                var hub = Ui.Rect(g.rectTransform, "CogHub");
                hub.anchorMin = hub.anchorMax = new Vector2(0.5f, 0.495f);
                hub.sizeDelta = new Vector2(size * 0.26f, size * 0.26f);
                var hi = hub.gameObject.AddComponent<Image>();
                hi.sprite = UiShapes.Circle; hi.color = BarFill; hi.raycastTarget = false;
            }
            return Tap(img.rectTransform, onClick);
        }

        // ---- procedural textures ----------------------------------------------------------------------------------

        private static Sprite _parchment;

        /// <summary>The parchment stage fill: <c>parchment_bg</c> (tiled) or a cream tile with the faint diamond lattice.</summary>
        public static Image Parchment(Image img)
        {
            var s = KitArt.Get("parchment_bg");
            img.color = Color.white;
            if (s != null) { img.sprite = s; img.type = Image.Type.Tiled; return img; }
            if (_parchment == null)
            {
                const int n = 118; // one diamond cell every 58.7 board px, lines 5.3 px
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "rs_parchment", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float a = Mathf.Abs(Mathf.Repeat(x + y + 0.5f, n / 2f) - n / 4f);
                        float b = Mathf.Abs(Mathf.Repeat(x - y + 0.5f, n / 2f) - n / 4f);
                        float d = Mathf.Min(n / 4f - a, n / 4f - b) / 1.414f; // distance to the nearest diagonal line
                        float cov = Mathf.Clamp01(2.65f - d);
                        px[y * n + x] = Color.Lerp(ParchmentFill, new Color(PatternLine.r, PatternLine.g, PatternLine.b, 1), cov * PatternLine.a);
                    }
                tex.SetPixels(px);
                tex.Apply(false, true);
                _parchment = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
                _parchment.name = "rs_parchment";
            }
            img.sprite = _parchment; img.type = Image.Type.Tiled; img.pixelsPerUnitMultiplier = 1;
            return img;
        }
    }

    /// <summary>
    /// Scales a 1080-wide board design to its rect's width: the target keeps its design size (board px) with a uniform
    /// local scale; the layout element (if any) takes the scaled height; <see cref="Scaled"/> reports the factor (the
    /// screen moves its body frame under a scaled top bar / nav).
    /// </summary>
    public sealed class KitDesignFit : UIBehaviour
    {
        public RectTransform Target;
        public LayoutElement Layout;
        public float DesignHeight;
        public float Scale { get; private set; } = 1;
        public Action<float> Scaled;

        protected override void OnEnable() { base.OnEnable(); Apply(); }
        protected override void OnRectTransformDimensionsChange() => Apply();

        /// <summary>A new design height (an inventory that grew): resizes the target and the layout height.</summary>
        public void SetDesignHeight(float h)
        {
            if (Mathf.Approximately(h, DesignHeight)) return;
            DesignHeight = h;
            Apply(true);
        }

        public void Apply() => Apply(false);

        private void Apply(bool force)
        {
            if (Target == null) return;
            float w = ((RectTransform)transform).rect.width;
            float k = w > 1 ? w / KitV2.DesignWidth : Scale;
            if (!force && Mathf.Approximately(k, Scale) && Mathf.Approximately(Target.sizeDelta.y, DesignHeight)) return;
            Scale = k;
            Target.localScale = new Vector3(k, k, 1);
            Target.sizeDelta = new Vector2(KitV2.DesignWidth, DesignHeight);
            if (Layout != null && !Mathf.Approximately(Layout.preferredHeight, DesignHeight * k)) Layout.preferredHeight = DesignHeight * k;
            Scaled?.Invoke(k);
        }
    }
    /// <summary>
    /// A code-drawn quad with a slanted top edge (the battle board's dimmed lower area, its "angled cut"): the top edge drops
    /// <see cref="LeftDrop"/> / <see cref="RightDrop"/> (fractions of the height) at the left / right; a vertical gradient from
    /// <see cref="Top"/> at the edge to <see cref="Bottom"/> at <see cref="SolidAt"/> of the height and below.
    /// </summary>
    public sealed class KitSlant : MaskableGraphic
    {
        public float LeftDrop = 0.1f, RightDrop, SolidAt = 0.3f;
        public Color Top = new Color(0x1D / 255f, 0x1B / 255f, 0x33 / 255f, 0.9f), Bottom = new Color(0x1D / 255f, 0x1B / 255f, 0x33 / 255f, 1f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            float h = r.height;
            float yl = r.yMax - LeftDrop * h, yr = r.yMax - RightDrop * h, ys = r.yMax - SolidAt * h;
            Color32 top = Top * color, bottom = Bottom * color;
            vh.AddVert(new Vector3(r.xMin, yl), top, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, yr), top, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, Mathf.Min(ys, yr)), bottom, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin, Mathf.Min(ys, yl)), bottom, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMin), bottom, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMin), bottom, Vector2.zero);
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(0, 2, 3);
            vh.AddTriangle(3, 2, 4); vh.AddTriangle(3, 4, 5);
        }
    }
}
