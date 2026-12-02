using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Kit v3 showpieces for the meta screens (asset plan 2026-11-29, batch E: quests, mail, arena, passes, guild, journal,
    /// observatory, the upgrade previews): a title on a <c>01 banner_*</c>, an icon in <c>05 frame_hexagon</c>, a frame skin for a
    /// layout card, the mascot hint in <c>05 speech_worm</c>, the <c>01 status_completed</c> check and the before → after
    /// comparison panel (<see cref="Compare"/>: <c>frame_blue</c> + <c>divider_star</c> + <c>03</c> stat icons, the kit's own
    /// <c>comparison_panel</c> bakes cannons in, so it is built from parts). Every piece falls back to nothing (or the old
    /// look) while its art is not imported.
    /// </summary>
    public static class KitMeta
    {
        public const string Hexagon = Kit3Art.Panels + "frame_hexagon", Completed = Kit3Art.Banners + "status_completed",
            Divider = Kit3Art.Panels + "divider_star", WormBubble = Kit3Art.Panels + "speech_worm";

        /// <summary>The kit icon id of a 03 icon name ("trophy" → "03_icons/trophy").</summary>
        public static string Icon(string name) => Kit3Art.Icons + name;

        // ---- banner titles ------------------------------------------------------------------------------------------

        /// <summary>
        /// A page / section title on a <c>01 banner_*</c> in a layout (full width, the banner's aspect at <paramref name="width"/>):
        /// the outlined title in the banner's face (<see cref="KitRun.Face"/>). Named <paramref name="name"/>; the text "Title".
        /// While the banner is missing it is a plain outlined title.
        /// </summary>
        public static RectTransform TitleBanner(Transform parent, string bannerId, string text, float width, string name = "TitleBanner", float textSize = 46)
        {
            var rt = Ui.Rect(parent, name);
            float h = KitRun.Height(bannerId, width);
            Ui.Size(rt, -1, h, 1, 0);
            var img = Ui.Panel(rt, new Color(1, 1, 1, 0), "Banner");
            img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = new Vector2(width, h);
            var t = KitLabel.Label(img.transform, text, textSize, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Title", false);
            t.GetComponent<LayoutElement>().ignoreLayout = true;
            if (!KitRun.Banner(img, bannerId, t, textSize * 0.5f)) Ui.Stretch(t.rectTransform);
            return rt;
        }

        // ---- small pieces -------------------------------------------------------------------------------------------

        /// <summary>A whole kit piece of <paramref name="w"/> × <paramref name="h"/> in a layout (aspect kept); transparent while missing.</summary>
        public static Image Piece(Transform parent, string id, float w, float h, string name)
        {
            var img = KitShop.Piece(parent, id, name);
            Ui.Size(img, w, h, 0, 0);
            return img;
        }

        /// <summary>
        /// An icon in a <c>05 frame_hexagon</c> (<paramref name="size"/> wide, the hexagon's 0.875 aspect), in a layout. The icon is
        /// a 03 icon id or any sprite (<paramref name="sprite"/> wins); named "Hex", the icon "Icon".
        /// </summary>
        public static RectTransform Hex(Transform parent, string iconId, float size, Sprite sprite = null, string name = "Hex")
        {
            var hex = Ui.Rect(parent, name);
            Ui.Size(hex, size, size * 0.875f, 0, 0);
            var frame = KitShop.Piece(hex, Hexagon, "HexFrame");
            KitShop.Anchor(frame.rectTransform, 0, 0, 1, 1);
            if (frame.sprite == null) { frame.sprite = UiShapes.Hex; frame.color = Theme.PanelAlt; }
            var icon = KitShop.Piece(hex, iconId, "Icon");
            if (sprite != null) { icon.sprite = sprite; icon.color = Color.white; icon.preserveAspect = true; icon.type = Image.Type.Simple; }
            KitShop.Anchor(icon.rectTransform, 0.2f, 0.18f, 0.8f, 0.82f);
            return hex;
        }

        /// <summary>The <c>01 status_completed</c> check (a green tick) of <paramref name="size"/> centred on <paramref name="anchor"/> of the owner, outside its layout.</summary>
        public static Image Check(Transform owner, float size, Vector2 anchor, Vector2 offset, string name = "Completed") =>
            KitShop.Corner(owner, Completed, size, anchor, offset, name);

        /// <summary>
        /// Skins a layout card (its own <see cref="Image"/>) with kit frame <paramref name="id"/> (segmented / sliced by the piece) and
        /// pads its layout to the frame's face (<paramref name="pad"/>: left, top, right, bottom). False while the art is missing.
        /// </summary>
        public static bool Skin(RectTransform card, string id, Vector4 pad)
        {
            var img = card != null ? card.GetComponent<Image>() : null;
            if (img == null || !Kit3Art.Apply(img, Kit3Art.Get(id))) return false;
            foreach (var g in img.GetComponents<KitGradient>()) Ui.DestroyComponent(g);
            foreach (var sh in img.GetComponents<Shadow>()) Ui.DestroyComponent(sh);
            var border = card.Find("Border");
            if (border != null) Ui.DestroyGo(border.gameObject);
            var lg = card.GetComponent<HorizontalOrVerticalLayoutGroup>();
            if (lg != null) lg.padding = new RectOffset((int)pad.x, (int)pad.z, (int)pad.y, (int)pad.w);
            return true;
        }

        /// <summary>
        /// The mascot's hint (<c>05 speech_worm</c>: the worm on the left, the light bubble): <paramref name="text"/> in navy ink right
        /// of the worm, in a layout at <paramref name="height"/>. Named <paramref name="name"/>, the text "HintText". Null while missing.
        /// </summary>
        public static RectTransform WormHint(Transform parent, string text, float height, string name = "WormHint")
        {
            var s = Kit3Art.Get(WormBubble);
            if (s == null) return null;
            var g = Ui.Rect(parent, name);
            Ui.Size(g, -1, height, 1, 0);
            var art = Ui.Panel(g, Color.white, "Art");
            art.raycastTarget = false;
            Ui.Stretch(art.rectTransform);
            Kit3Art.Apply(art, s);
            var t = KitLabel.Label(g, text, 30, Theme.Hex(0x1E2452), TextAlignmentOptions.MidlineLeft, false, KitLabelStyle.Plain, "HintText");
            t.GetComponent<LayoutElement>().ignoreLayout = true;
            // the bubble's face: right of the worm portrait (0.36 of the piece's width at its aspect), clear of the rim
            float worm = height * (398f / 388f);
            t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 1);
            t.rectTransform.offsetMin = new Vector2(worm + 8, height * 0.16f); t.rectTransform.offsetMax = new Vector2(-height * 0.2f, -height * 0.14f);
            KitLabel.Fit(t, 20);
            return g;
        }

        /// <summary>
        /// A crate milestone (<c>04 crate_&lt;tier&gt;_closed/open</c>) for a reward ladder: the tier climbs with the step
        /// (<paramref name="step"/> of <paramref name="steps"/> over common → uncommon → rare → epic → legendary) (pure).
        /// </summary>
        public static string LadderTier(int step, int steps)
        {
            string[] tiers = { "common", "uncommon", "rare", "epic", "legendary" };
            if (steps <= 1) return tiers[0];
            return tiers[Mathf.Clamp(Mathf.RoundToInt(step * (tiers.Length - 1) / (float)(steps - 1)), 0, tiers.Length - 1)];
        }

        public static string CrateOfTier(string tier, bool open) => Kit3Art.Rewards + "crate_" + tier + (open ? "_open" : "_closed");

        /// <summary>The achievement tier medal for a count of claimed milestones: bronze, silver, gold, purple, then diamond (pure).</summary>
        public static string MedalForClaims(long claimed)
        {
            string[] m = { "medal_bronze", "medal_silver", "medal_gold", "medal_purple", "medal_diamond" };
            return Kit3Art.Banners + m[(int)Math.Max(0, Math.Min(m.Length - 1, claimed))];
        }

        /// <summary>The top-3 medal of a leaderboard rank (gold / silver / bronze), else null (pure).</summary>
        public static string RankMedal(int rank) =>
            rank == 1 ? Kit3Art.Banners + "medal_gold" : rank == 2 ? Kit3Art.Banners + "medal_silver" : rank == 3 ? Kit3Art.Banners + "medal_bronze" : null;

        /// <summary>The league badge (<c>01 rank_*</c>) of an arena league index: Pebble and Copper bronze, Silver, Gold, Comet blue, Nova purple, Galaxy cosmic (pure).</summary>
        public static string LeagueRank(int league)
        {
            string[] r = { "rank_bronze", "rank_bronze", "rank_silver", "rank_gold", "rank_blue", "rank_purple", "rank_cosmic" };
            return Kit3Art.Banners + r[Mathf.Clamp(league, 0, r.Length - 1)];
        }

        /// <summary>The 03 icon of a stat (attack, defense, health, speed, critical, dodge; energy for the rest) (pure).</summary>
        public static string StatIcon(StatId s)
        {
            switch (s)
            {
                case StatId.Hp: case StatId.Regen: case StatId.HealPower: case StatId.HealReceived: case StatId.LifeSteal: return Icon("health");
                case StatId.Atk: case StatId.BossDamage: case StatId.DamageDealt: case StatId.ComboChance: case StatId.CounterChance: return Icon("attack");
                case StatId.Def: case StatId.DamageReduction: case StatId.ShieldPower: case StatId.StatusResist: case StatId.CritResist: return Icon("defense");
                case StatId.Speed: case StatId.SidekickHaste: return Icon("speed");
                case StatId.CritChance: case StatId.CritDamage: return Icon("critical");
                case StatId.Dodge: case StatId.DodgeIgnore: return Icon("dodge");
                default: return Icon("energy");
            }
        }
    }
}
