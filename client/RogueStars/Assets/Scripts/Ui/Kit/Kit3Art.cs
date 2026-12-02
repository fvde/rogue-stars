using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// THE switch of the UI kit's look (docs/design/ui-kit-v3.md): <see cref="V3"/> on = the shared kit layer (KitV2 scaffold,
    /// home, dialogs, the old helpers that delegate to it) draws the kit v3 sprites (sci-fi bevelled navy / steel frames with
    /// coloured faces, <c>Resources/Art/Ui/Kit3/&lt;pack&gt;/&lt;name&gt;</c>); off = kit v2 as before. v2 pieces without a v3
    /// counterpart (<see cref="Kit3Art.V2Map"/>) keep their v2 art either way (phase-2 batches move them).
    /// </summary>
    public static class KitTheme
    {
        /// <summary>Kit v3 on (owner, 2026-11-29: kit v3 replaces kit v2 everywhere, the home included).</summary>
        public static bool V3 = true;
    }

    /// <summary>How a kit v3 piece is drawn (its 9-slice scale, set per image by <see cref="Kit3Fit"/>).</summary>
    public enum Kit3Mode
    {
        /// <summary>Drawn whole (no border): icons, markers, medals, emblems, crates, banners with centred ornaments.</summary>
        Whole,
        /// <summary>9-sliced in both axes at the piece's native scale (borders shrink only when the rect is too small): panels, frames, cards.</summary>
        Fixed,
        /// <summary>Scaled to the rect's height, stretched in x between fixed ends: buttons, pills, bars, headers.</summary>
        FitHeight,
        /// <summary>Scaled to the rect's width, stretched in y (a centred ornament on top / bottom): ornamented modals and frames.</summary>
        FitWidth,
    }

    /// <summary>
    /// One kit v3 sprite: its id (<c>&lt;pack&gt;/&lt;name&gt;</c>, the file at <c>Resources/Art/Ui/Kit3/&lt;id&gt;.png</c>), draw mode,
    /// 9-slice border and native scale, all measured on a file of <see cref="RefSize"/> px. A higher-resolution file dropped in
    /// at the same path keeps working: <see cref="BorderFor"/> and <see cref="ScaleFor"/> scale with the file's actual size.
    /// </summary>
    public sealed class Kit3Piece
    {
        public string Id;
        public Kit3Mode Mode;
        /// <summary>The trimmed file size the border and scale were measured on (px).</summary>
        public Vector2 RefSize;
        /// <summary>9-slice border (left, bottom, right, top) in px of a <see cref="RefSize"/> file.</summary>
        public Vector4 Border;
        /// <summary>Sprite px per board px at the art's native size for a <see cref="RefSize"/> file (1 source-atlas px = 1.3 board px).</summary>
        public float Scale;

        /// <summary>The border for a file of <paramref name="w"/> × <paramref name="h"/> px (scaled from <see cref="RefSize"/>, rounded).</summary>
        public Vector4 BorderFor(float w, float h)
        {
            float kx = RefSize.x > 0 && w > 0 ? w / RefSize.x : 1, ky = RefSize.y > 0 && h > 0 ? h / RefSize.y : 1;
            return new Vector4(Mathf.Round(Border.x * kx), Mathf.Round(Border.y * ky), Mathf.Round(Border.z * kx), Mathf.Round(Border.w * ky));
        }

        /// <summary>The native scale for a file <paramref name="w"/> px wide (a 2x file has twice the px per board px).</summary>
        public float ScaleFor(float w) => RefSize.x > 0 && w > 0 ? Scale * w / RefSize.x : Scale;
        /// <summary>The import drops detached bits of neighbouring atlas cells (components mostly outside the main one's box).</summary>
        public bool Isolate;
    }

    /// <summary>
    /// Kit v3 sprites (docs/design/ui-kit-v3.md): every imported piece (<see cref="Pieces"/>, borders measured by
    /// tools/art/kit3/gen_table.py and written into the sprites by the importer), the map from kit v2 ids to their v3 counterpart
    /// (<see cref="V2Map"/>, used by <see cref="KitArt.Get"/> while <see cref="KitTheme.V3"/> is on) and the skinning helper
    /// (<see cref="Apply"/>: sliced with the piece's scale via <see cref="Kit3Fit"/>).
    /// </summary>
    public static class Kit3Art
    {
        public const string Folder = "Art/Ui/Kit3/";

        public const string Banners = "01_banners/", Shop = "02_shop/", Icons = "03_icons/", Rewards = "04_rewards/", Panels = "05_panels/", Controls = "06_controls/";

        private static Kit3Piece P(string id, Kit3Mode mode, int w, int h, int l, int b, int r, int t, float scale, bool isolate = false) =>
            new Kit3Piece { Id = id, Mode = mode, RefSize = new Vector2(w, h), Border = new Vector4(l, b, r, t), Scale = scale, Isolate = isolate };

        /// <summary>
        /// Every imported kit v3 piece (generated: tools/art/kit3/gen_table.py; skipped sprites and why: docs/design/ui-kit-v3.md).
        /// The owner's high-res redraws that changed a piece's shape (2026-11-30: the 01 ribbons and status markers, the 02 plus / gift badges,
        /// bursts, diamonds, product frames, mascot, satellite, claw, hourglass, flag; then banner_boss / premium, status_combat / locked / selected, diamond_capsule / large_pile, orbital_diamond,
        /// planet, portal_gate; 2026-12-01: banner_chapter / defeat / event / planet / transmission / victory / worm, rank_blue, status_completed,
        /// diamond_cargo, banner_worm's stretch band re-measured on the redraw; medal_bronze / silver / gold / purple / diamond; 2026-12-02: emblem_ufo, diamond_rift, offer_banner_planet / portal) carry the imported remaster's size, their scale
        /// keeps the old board width and the product frames' borders are re-measured on the remaster (tools/art/kit3/borders.py).
        /// </summary>
        public static readonly Kit3Piece[] Pieces =
        {
            P("01_banners/banner_planet", Kit3Mode.Whole, 2167, 709, 0, 0, 0, 0, 3.456f),
            P("01_banners/banner_premium", Kit3Mode.Whole, 1024, 380, 0, 0, 0, 0, 1.718f),
            P("01_banners/banner_victory", Kit3Mode.Whole, 2158, 700, 0, 0, 0, 0, 3.499f),
            P("01_banners/banner_defeat", Kit3Mode.Whole, 2153, 694, 0, 0, 0, 0, 3.506f),
            P("01_banners/banner_boss", Kit3Mode.Whole, 1024, 335, 0, 0, 0, 0, 1.71f),
            P("01_banners/banner_event", Kit3Mode.Whole, 2172, 724, 0, 0, 0, 0, 3.516f),
            P("01_banners/banner_chapter", Kit3Mode.Whole, 2172, 699, 0, 0, 0, 0, 3.516f),
            P("01_banners/banner_transmission", Kit3Mode.Whole, 2172, 716, 0, 0, 0, 0, 3.552f),
            P("01_banners/banner_worm", Kit3Mode.FitHeight, 2155, 687, 1437, 0, 679, 0, 3.431f),
            P("01_banners/ribbon_cyan", Kit3Mode.Whole, 1024, 430, 0, 0, 0, 0, 4.129f),
            P("01_banners/ribbon_red", Kit3Mode.Whole, 1024, 430, 0, 0, 0, 0, 4.285f),
            P("01_banners/ribbon_gold", Kit3Mode.Whole, 1024, 431, 0, 0, 0, 0, 4.152f),
            P("01_banners/ribbon_green", Kit3Mode.Whole, 1024, 433, 0, 0, 0, 0, 4.195f),
            P("01_banners/ribbon_purple", Kit3Mode.Whole, 1024, 430, 0, 0, 0, 0, 4.262f),
            P("01_banners/ribbon_blue", Kit3Mode.Whole, 1024, 432, 0, 0, 0, 0, 4.251f, isolate: true),
            P("01_banners/ribbon_pink", Kit3Mode.Whole, 1024, 431, 0, 0, 0, 0, 4.607f),
            P("01_banners/ribbon_amber", Kit3Mode.Whole, 1024, 430, 0, 0, 0, 0, 4.404f),
            P("01_banners/status_notification", Kit3Mode.Whole, 760, 766, 0, 0, 0, 0, 7.301f),
            P("01_banners/status_locked", Kit3Mode.Whole, 765, 750, 0, 0, 0, 0, 6.43f),
            P("01_banners/status_completed", Kit3Mode.Whole, 1045, 1066, 0, 0, 0, 0, 9.007f, isolate: true),
            P("01_banners/status_combat", Kit3Mode.Whole, 766, 763, 0, 0, 0, 0, 6.736f),
            P("01_banners/status_selected", Kit3Mode.Whole, 767, 679, 0, 0, 0, 0, 6.315f),
            P("01_banners/status_attention", Kit3Mode.Whole, 766, 749, 0, 0, 0, 0, 6.646f),
            P("01_banners/medal_bronze", Kit3Mode.Whole, 1024, 1083, 0, 0, 0, 0, 7.063f),
            P("01_banners/medal_silver", Kit3Mode.Whole, 1042, 1096, 0, 0, 0, 0, 7.187f),
            P("01_banners/medal_gold", Kit3Mode.Whole, 1028, 1092, 0, 0, 0, 0, 6.973f),
            P("01_banners/medal_purple", Kit3Mode.Whole, 1042, 1096, 0, 0, 0, 0, 7.01f),
            P("01_banners/medal_diamond", Kit3Mode.Whole, 1069, 1124, 0, 0, 0, 0, 7.153f),
            P("01_banners/medal_worm", Kit3Mode.Whole, 239, 244, 0, 0, 0, 0, 1.441f),
            P("01_banners/rank_bronze", Kit3Mode.Whole, 209, 244, 0, 0, 0, 0, 1.7f),
            P("01_banners/rank_silver", Kit3Mode.Whole, 208, 244, 0, 0, 0, 0, 1.597f),
            P("01_banners/rank_gold", Kit3Mode.Whole, 206, 244, 0, 0, 0, 0, 1.582f),
            P("01_banners/rank_blue", Kit3Mode.Whole, 1212, 1131, 0, 0, 0, 0, 8.342f),
            P("01_banners/rank_purple", Kit3Mode.Whole, 231, 244, 0, 0, 0, 0, 1.355f),
            P("01_banners/rank_cosmic", Kit3Mode.Whole, 240, 244, 0, 0, 0, 0, 1.175f),
            P("01_banners/emblem_portal", Kit3Mode.Whole, 244, 216, 0, 0, 0, 0, 1.132f),
            P("01_banners/emblem_time", Kit3Mode.Whole, 244, 229, 0, 0, 0, 0, 1.223f),
            P("01_banners/emblem_ufo", Kit3Mode.Whole, 244, 148, 0, 0, 0, 0, 1.186f), // 2026-12-02 remaster: a wide saucer (same native width)
            P("01_banners/emblem_worm", Kit3Mode.Whole, 244, 195, 0, 0, 0, 0, 1.053f),
            P("02_shop/diamond_single", Kit3Mode.Whole, 768, 572, 0, 0, 0, 0, 3.928f),
            P("02_shop/diamond_small_pile", Kit3Mode.Whole, 766, 498, 0, 0, 0, 0, 3.55f),
            P("02_shop/diamond_large_pile", Kit3Mode.Whole, 768, 553, 0, 0, 0, 0, 2.937f),
            P("02_shop/diamond_capsule", Kit3Mode.Whole, 537, 766, 0, 0, 0, 0, 2.789f),
            P("02_shop/diamond_cargo", Kit3Mode.Whole, 1227, 1136, 0, 0, 0, 0, 3.502f),
            P("02_shop/diamond_rift", Kit3Mode.Whole, 500, 510, 0, 0, 0, 0, 1.165f),
            P("02_shop/product_frame_gray", Kit3Mode.Fixed, 577, 767, 163, 250, 166, 203, 3.319f),
            P("02_shop/product_frame_green", Kit3Mode.Fixed, 574, 768, 147, 250, 153, 205, 3.326f),
            P("02_shop/product_frame_blue", Kit3Mode.Fixed, 577, 768, 153, 283, 154, 248, 3.293f),
            P("02_shop/product_frame_purple", Kit3Mode.Fixed, 576, 768, 154, 248, 156, 206, 3.263f),
            P("02_shop/product_frame_gold", Kit3Mode.Fixed, 575, 767, 153, 241, 155, 193, 3.3f),
            P("02_shop/offer_banner_planet", Kit3Mode.Whole, 500, 174, 0, 0, 0, 0, 1.172f),
            P("02_shop/offer_banner_portal", Kit3Mode.Whole, 500, 166, 0, 0, 0, 0, 1.088f),
            P("02_shop/shop_panel", Kit3Mode.Fixed, 500, 374, 188, 95, 189, 94, 1.368f),
            P("02_shop/premium_panel", Kit3Mode.FitWidth, 500, 335, 0, 115, 0, 99, 1.235f),
            P("02_shop/purchase_dialog", Kit3Mode.FitWidth, 500, 291, 0, 140, 0, 113, 1.0f),
            P("02_shop/diamond_offer_panel", Kit3Mode.Whole, 500, 279, 0, 0, 0, 0, 0.987f),
            P("02_shop/price_button_green", Kit3Mode.FitHeight, 500, 174, 94, 57, 58, 51, 2.106f),
            P("02_shop/price_button_gold", Kit3Mode.FitHeight, 500, 207, 74, 70, 64, 66, 2.557f),
            P("02_shop/price_button_blue", Kit3Mode.FitHeight, 500, 262, 85, 91, 90, 84, 3.31f),
            P("02_shop/price_button_purple", Kit3Mode.FitHeight, 500, 240, 69, 80, 76, 78, 3.077f),
            P("02_shop/price_button_gray", Kit3Mode.FitHeight, 500, 246, 72, 80, 70, 76, 3.202f),
            P("02_shop/burst_red", Kit3Mode.Whole, 766, 766, 0, 0, 0, 0, 7.269f),
            P("02_shop/burst_gold", Kit3Mode.Whole, 766, 766, 0, 0, 0, 0, 7.499f, isolate: true),
            P("02_shop/burst_blue", Kit3Mode.Whole, 766, 737, 0, 0, 0, 0, 7.979f, isolate: true),
            P("02_shop/burst_purple", Kit3Mode.Whole, 766, 755, 0, 0, 0, 0, 8.91f, isolate: true),
            P("02_shop/badge_plus", Kit3Mode.Whole, 648, 767, 0, 0, 0, 0, 7.112f),
            P("02_shop/badge_gift", Kit3Mode.Whole, 638, 768, 0, 0, 0, 0, 6.46f),
            P("02_shop/badge_crown", Kit3Mode.Whole, 447, 500, 0, 0, 0, 0, 4.646f),
            P("02_shop/mascot_worm", Kit3Mode.Whole, 598, 767, 0, 0, 0, 0, 2.391f),
            P("02_shop/satellite", Kit3Mode.Whole, 591, 767, 0, 0, 0, 0, 3.011f),
            P("02_shop/portal_gate", Kit3Mode.Whole, 767, 728, 0, 0, 0, 0, 2.324f),
            P("02_shop/robotic_claw", Kit3Mode.Whole, 716, 767, 0, 0, 0, 0, 3.575f),
            P("02_shop/planet", Kit3Mode.Whole, 767, 554, 0, 0, 0, 0, 2.991f),
            P("02_shop/hourglass", Kit3Mode.Whole, 738, 767, 0, 0, 0, 0, 4.966f),
            P("02_shop/orbital_diamond", Kit3Mode.Whole, 716, 766, 0, 0, 0, 0, 2.576f, isolate: true),
            P("02_shop/flag_planet", Kit3Mode.Whole, 659, 768, 0, 0, 0, 0, 3.929f),
            P("03_icons/home", Kit3Mode.Whole, 214, 244, 0, 0, 0, 0, 1.481f),
            P("03_icons/shop", Kit3Mode.Whole, 244, 218, 0, 0, 0, 0, 1.407f),
            P("03_icons/hero", Kit3Mode.Whole, 205, 244, 0, 0, 0, 0, 1.669f),
            P("03_icons/inventory", Kit3Mode.Whole, 244, 232, 0, 0, 0, 0, 1.437f),
            P("03_icons/skills", Kit3Mode.Whole, 244, 242, 0, 0, 0, 0, 1.387f),
            P("03_icons/map", Kit3Mode.Whole, 244, 231, 0, 0, 0, 0, 1.331f),
            P("03_icons/settings", Kit3Mode.Whole, 242, 244, 0, 0, 0, 0, 1.683f),
            P("03_icons/sound", Kit3Mode.Whole, 241, 210, 0, 0, 0, 0, 1.758f, isolate: true),
            P("03_icons/music", Kit3Mode.Whole, 205, 244, 0, 0, 0, 0, 2.238f),
            P("03_icons/vibration", Kit3Mode.Whole, 233, 230, 0, 0, 0, 0, 1.698f, isolate: true),
            P("03_icons/language", Kit3Mode.Whole, 244, 204, 0, 0, 0, 0, 1.551f),
            P("03_icons/mail", Kit3Mode.Whole, 244, 188, 0, 0, 0, 0, 1.349f),
            P("03_icons/news", Kit3Mode.Whole, 244, 213, 0, 0, 0, 0, 1.417f),
            P("03_icons/info", Kit3Mode.Whole, 242, 244, 0, 0, 0, 0, 1.669f),
            P("03_icons/help", Kit3Mode.Whole, 240, 244, 0, 0, 0, 0, 1.698f),
            P("03_icons/close", Kit3Mode.Whole, 244, 242, 0, 0, 0, 0, 1.614f),
            P("03_icons/back", Kit3Mode.Whole, 238, 244, 0, 0, 0, 0, 1.712f),
            P("03_icons/forward", Kit3Mode.Whole, 244, 196, 0, 0, 0, 0, 1.322f),
            P("03_icons/refresh", Kit3Mode.Whole, 238, 244, 0, 0, 0, 0, 1.669f),
            P("03_icons/search", Kit3Mode.Whole, 238, 244, 0, 0, 0, 0, 1.712f),
            P("03_icons/filter", Kit3Mode.Whole, 244, 240, 0, 0, 0, 0, 1.727f),
            P("03_icons/attack", Kit3Mode.Whole, 244, 225, 0, 0, 0, 0, 1.527f),
            P("03_icons/defense", Kit3Mode.Whole, 222, 244, 0, 0, 0, 0, 1.655f),
            P("03_icons/health", Kit3Mode.Whole, 244, 226, 0, 0, 0, 0, 1.601f),
            P("03_icons/critical", Kit3Mode.Whole, 241, 238, 0, 0, 0, 0, 1.575f, isolate: true),
            P("03_icons/dodge", Kit3Mode.Whole, 230, 244, 0, 0, 0, 0, 1.538f),
            P("03_icons/speed", Kit3Mode.Whole, 244, 164, 0, 0, 0, 0, 1.601f),
            P("03_icons/gift", Kit3Mode.Whole, 229, 244, 0, 0, 0, 0, 1.588f),
            P("03_icons/chest", Kit3Mode.Whole, 244, 187, 0, 0, 0, 0, 1.427f),
            P("03_icons/ticket", Kit3Mode.Whole, 233, 191, 0, 0, 0, 0, 1.358f, isolate: true),
            P("03_icons/key", Kit3Mode.Whole, 207, 244, 0, 0, 0, 0, 1.875f),
            P("03_icons/trophy", Kit3Mode.Whole, 244, 234, 0, 0, 0, 0, 1.387f),
            P("03_icons/friends", Kit3Mode.Whole, 244, 165, 0, 0, 0, 0, 1.179f),
            P("03_icons/guild", Kit3Mode.Whole, 217, 244, 0, 0, 0, 0, 1.34f),
            P("03_icons/profile", Kit3Mode.Whole, 244, 221, 0, 0, 0, 0, 1.481f),
            P("03_icons/leaderboard", Kit3Mode.Whole, 244, 242, 0, 0, 0, 0, 1.437f),
            P("03_icons/upgrade", Kit3Mode.Whole, 220, 244, 0, 0, 0, 0, 1.698f),
            P("03_icons/merge", Kit3Mode.Whole, 244, 223, 0, 0, 0, 0, 1.47f),
            P("03_icons/recycle", Kit3Mode.Whole, 244, 225, 0, 0, 0, 0, 1.417f),
            P("03_icons/equip", Kit3Mode.Whole, 244, 206, 0, 0, 0, 0, 1.34f),
            P("03_icons/unequip", Kit3Mode.Whole, 244, 225, 0, 0, 0, 0, 1.417f),
            P("03_icons/planet", Kit3Mode.Whole, 244, 184, 0, 0, 0, 0, 1.193f),
            P("03_icons/portal", Kit3Mode.Whole, 244, 231, 0, 0, 0, 0, 1.358f),
            P("03_icons/clock", Kit3Mode.Whole, 244, 211, 0, 0, 0, 0, 1.193f),
            P("03_icons/ufo", Kit3Mode.Whole, 244, 213, 0, 0, 0, 0, 1.216f),
            P("03_icons/alien", Kit3Mode.Whole, 207, 244, 0, 0, 0, 0, 1.614f),
            P("03_icons/worm", Kit3Mode.Whole, 244, 223, 0, 0, 0, 0, 1.239f),
            P("03_icons/diamond", Kit3Mode.Whole, 244, 207, 0, 0, 0, 0, 1.448f),
            P("03_icons/energy", Kit3Mode.Whole, 190, 244, 0, 0, 0, 0, 1.84f),
            P("03_icons/hourglass", Kit3Mode.Whole, 181, 244, 0, 0, 0, 0, 1.912f),
            P("03_icons/rocket", Kit3Mode.Whole, 206, 244, 0, 0, 0, 0, 1.538f),
            P("04_rewards/crate_common_closed", Kit3Mode.Whole, 500, 341, 0, 0, 0, 0, 2.106f),
            P("04_rewards/crate_uncommon_closed", Kit3Mode.Whole, 500, 348, 0, 0, 0, 0, 2.117f),
            P("04_rewards/crate_rare_closed", Kit3Mode.Whole, 500, 324, 0, 0, 0, 0, 1.94f),
            P("04_rewards/crate_epic_closed", Kit3Mode.Whole, 500, 319, 0, 0, 0, 0, 1.84f),
            P("04_rewards/crate_legendary_closed", Kit3Mode.Whole, 500, 323, 0, 0, 0, 0, 1.849f),
            P("04_rewards/crate_mythic_closed", Kit3Mode.Whole, 500, 304, 0, 0, 0, 0, 1.676f),
            P("04_rewards/crate_common_open", Kit3Mode.Whole, 500, 429, 0, 0, 0, 0, 2.084f),
            P("04_rewards/crate_uncommon_open", Kit3Mode.Whole, 500, 425, 0, 0, 0, 0, 2.051f),
            P("04_rewards/crate_rare_open", Kit3Mode.Whole, 500, 405, 0, 0, 0, 0, 1.94f),
            P("04_rewards/crate_epic_open", Kit3Mode.Whole, 500, 391, 0, 0, 0, 0, 1.875f),
            P("04_rewards/crate_legendary_open", Kit3Mode.Whole, 500, 384, 0, 0, 0, 0, 1.849f),
            P("04_rewards/crate_mythic_open", Kit3Mode.Whole, 500, 322, 0, 0, 0, 0, 1.551f),
            P("04_rewards/cargo_orange", Kit3Mode.Whole, 500, 329, 0, 0, 0, 0, 1.743f),
            P("04_rewards/cargo_blue", Kit3Mode.Whole, 500, 447, 0, 0, 0, 0, 2.462f),
            P("04_rewards/cargo_satellite", Kit3Mode.Whole, 500, 494, 0, 0, 0, 0, 2.358f),
            P("04_rewards/potion_capsule", Kit3Mode.Whole, 335, 500, 0, 0, 0, 0, 3.787f),
            P("04_rewards/alien_capsule", Kit3Mode.Whole, 500, 447, 0, 0, 0, 0, 2.225f),
            P("04_rewards/diamond_capsule", Kit3Mode.Whole, 419, 500, 0, 0, 0, 0, 2.833f),
            P("04_rewards/diamond_chest", Kit3Mode.Whole, 500, 336, 0, 0, 0, 0, 1.807f),
            P("04_rewards/portal_gate", Kit3Mode.Whole, 500, 467, 0, 0, 0, 0, 2.041f),
            P("04_rewards/pedestal_common", Kit3Mode.Whole, 500, 362, 0, 0, 0, 0, 1.95f),
            P("04_rewards/pedestal_uncommon", Kit3Mode.Whole, 500, 357, 0, 0, 0, 0, 1.893f),
            P("04_rewards/pedestal_rare", Kit3Mode.Whole, 500, 362, 0, 0, 0, 0, 1.858f),
            P("04_rewards/pedestal_epic", Kit3Mode.Whole, 500, 352, 0, 0, 0, 0, 1.867f),
            P("04_rewards/pedestal_legendary", Kit3Mode.Whole, 500, 328, 0, 0, 0, 0, 1.608f),
            P("04_rewards/pedestal_mythic", Kit3Mode.Whole, 500, 331, 0, 0, 0, 0, 1.575f),
            P("04_rewards/aura_common", Kit3Mode.Whole, 500, 448, 0, 0, 0, 0, 2.591f),
            P("04_rewards/aura_uncommon", Kit3Mode.Whole, 500, 455, 0, 0, 0, 0, 2.541f),
            P("04_rewards/aura_rare", Kit3Mode.Whole, 477, 500, 0, 0, 0, 0, 2.716f),
            P("04_rewards/aura_epic", Kit3Mode.Whole, 484, 500, 0, 0, 0, 0, 2.541f),
            P("04_rewards/aura_legendary", Kit3Mode.Whole, 459, 500, 0, 0, 0, 0, 2.541f),
            P("04_rewards/aura_mythic", Kit3Mode.Whole, 474, 500, 0, 0, 0, 0, 2.446f),
            P("04_rewards/burst_blue", Kit3Mode.Whole, 500, 454, 0, 0, 0, 0, 2.041f),
            P("04_rewards/burst_purple", Kit3Mode.Whole, 500, 473, 0, 0, 0, 0, 2.129f),
            P("04_rewards/burst_gold", Kit3Mode.Whole, 500, 425, 0, 0, 0, 0, 1.931f),
            P("04_rewards/stars", Kit3Mode.Whole, 500, 432, 0, 0, 0, 0, 2.716f),
            P("04_rewards/confetti", Kit3Mode.Whole, 500, 360, 0, 0, 0, 0, 2.358f),
            P("04_rewards/upgrade_effect", Kit3Mode.Whole, 500, 407, 0, 0, 0, 0, 2.117f),
            P("04_rewards/levelup_effect", Kit3Mode.Whole, 500, 411, 0, 0, 0, 0, 2.073f),
            P("04_rewards/claim_effect", Kit3Mode.Whole, 500, 420, 0, 0, 0, 0, 2.358f),
            P("04_rewards/unlock_effect", Kit3Mode.Whole, 500, 466, 0, 0, 0, 0, 2.431f),
            P("04_rewards/portal_effect", Kit3Mode.Whole, 500, 427, 0, 0, 0, 0, 2.073f),
            P("04_rewards/time_effect", Kit3Mode.Whole, 500, 410, 0, 0, 0, 0, 2.164f),
            P("05_panels/modal_standard", Kit3Mode.Fixed, 1012, 594, 309, 100, 291, 115, 2.251f),
            P("05_panels/modal_premium", Kit3Mode.FitWidth, 1012, 625, 0, 149, 0, 203, 2.073f),
            P("05_panels/modal_warning", Kit3Mode.FitWidth, 1012, 671, 0, 158, 0, 213, 2.995f),
            P("05_panels/modal_reward", Kit3Mode.FitWidth, 1012, 787, 0, 290, 0, 304, 2.928f),
            P("05_panels/speech_dark", Kit3Mode.Fixed, 1012, 881, 299, 211, 79, 87, 4.103f),
            P("05_panels/speech_light", Kit3Mode.Fixed, 1012, 534, 377, 188, 103, 112, 3.664f),
            P("05_panels/speech_worm", Kit3Mode.Fixed, 1012, 388, 398, 152, 57, 170, 2.462f),
            P("05_panels/panel_hologram", Kit3Mode.Fixed, 1012, 434, 165, 139, 161, 100, 3.03f),
            P("05_panels/banner_portal", Kit3Mode.Fixed, 1012, 421, 362, 174, 409, 171, 2.626f),
            P("05_panels/divider_star", Kit3Mode.Whole, 1012, 181, 0, 0, 0, 0, 2.387f),
            P("05_panels/character_card", Kit3Mode.Fixed, 1012, 691, 450, 317, 114, 299, 2.283f),
            P("05_panels/shop_card", Kit3Mode.FitHeight, 952, 1012, 441, 0, 440, 0, 3.325f),
            P("05_panels/quest_card", Kit3Mode.Fixed, 1012, 962, 350, 271, 343, 450, 3.242f),
            P("05_panels/event_card", Kit3Mode.FitHeight, 1012, 846, 353, 0, 459, 0, 2.875f),
            P("05_panels/comparison_panel", Kit3Mode.FitHeight, 1012, 659, 459, 0, 458, 0, 2.206f),
            P("05_panels/scroll_panel", Kit3Mode.Fixed, 1012, 490, 56, 78, 125, 64, 1.989f),
            P("05_panels/frame_blue", Kit3Mode.Fixed, 1012, 560, 210, 148, 214, 123, 3.564f),
            P("05_panels/frame_gold", Kit3Mode.FitWidth, 1012, 596, 0, 184, 0, 182, 3.352f),
            P("05_panels/frame_portal", Kit3Mode.FitWidth, 1012, 626, 0, 185, 0, 218, 3.425f),
            P("05_panels/frame_plain", Kit3Mode.Fixed, 1012, 546, 158, 145, 160, 122, 3.751f),
            P("05_panels/frame_octagonal", Kit3Mode.Fixed, 1012, 733, 169, 191, 190, 152, 4.633f),
            P("05_panels/slot_purple", Kit3Mode.Fixed, 1002, 1012, 155, 200, 146, 169, 7.647f),
            P("05_panels/frame_circle", Kit3Mode.Whole, 994, 1012, 0, 0, 0, 0, 6.848f),
            P("05_panels/frame_hexagon", Kit3Mode.Fixed, 1012, 886, 277, 397, 273, 408, 6.154f),
            P("06_controls/button_rect_blue_normal", Kit3Mode.FitHeight, 500, 154, 44, 35, 47, 39, 1.75f, isolate: true),
            P("06_controls/button_rect_blue_pressed", Kit3Mode.FitHeight, 500, 185, 47, 41, 46, 42, 2.213f, isolate: true),
            P("06_controls/button_rect_blue_selected", Kit3Mode.FitHeight, 500, 206, 217, 65, 82, 47, 2.225f, isolate: true),
            P("06_controls/button_rect_blue_disabled", Kit3Mode.FitHeight, 500, 186, 46, 39, 46, 42, 2.152f, isolate: true),
            P("06_controls/button_round_blue_normal", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_blue_pressed", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_blue_selected", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_blue_disabled", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_rect_green_normal", Kit3Mode.FitHeight, 500, 156, 37, 36, 42, 35, 1.75f, isolate: true),
            P("06_controls/button_rect_green_pressed", Kit3Mode.FitHeight, 500, 185, 49, 37, 48, 40, 2.213f, isolate: true),
            P("06_controls/button_rect_green_selected", Kit3Mode.FitHeight, 500, 197, 95, 55, 82, 45, 2.225f, isolate: true),
            P("06_controls/button_rect_green_disabled", Kit3Mode.FitHeight, 500, 187, 43, 40, 45, 38, 2.164f, isolate: true),
            P("06_controls/button_round_green_normal", Kit3Mode.Whole, 500, 487, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_green_pressed", Kit3Mode.Whole, 500, 487, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_green_selected", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_green_disabled", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_rect_gold_normal", Kit3Mode.FitHeight, 500, 156, 38, 34, 41, 34, 1.75f, isolate: true),
            P("06_controls/button_rect_gold_pressed", Kit3Mode.FitHeight, 500, 188, 48, 40, 43, 42, 2.213f, isolate: true),
            P("06_controls/button_rect_gold_selected", Kit3Mode.FitHeight, 500, 203, 70, 60, 62, 42, 2.225f, isolate: true),
            P("06_controls/button_rect_gold_disabled", Kit3Mode.FitHeight, 500, 187, 44, 39, 45, 38, 2.164f, isolate: true),
            P("06_controls/button_round_gold_normal", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_gold_pressed", Kit3Mode.Whole, 500, 500, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_gold_selected", Kit3Mode.Whole, 500, 500, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_gold_disabled", Kit3Mode.Whole, 500, 500, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_rect_purple_normal", Kit3Mode.FitHeight, 500, 154, 38, 34, 39, 35, 1.75f, isolate: true),
            P("06_controls/button_rect_purple_pressed", Kit3Mode.FitHeight, 500, 185, 45, 40, 42, 40, 2.213f, isolate: true),
            P("06_controls/button_rect_purple_selected", Kit3Mode.FitHeight, 500, 197, 82, 57, 52, 47, 2.225f, isolate: true),
            P("06_controls/button_rect_purple_disabled", Kit3Mode.FitHeight, 500, 187, 46, 38, 45, 39, 2.164f, isolate: true),
            P("06_controls/button_round_purple_normal", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_purple_pressed", Kit3Mode.Whole, 493, 500, 0, 0, 0, 0, 5.321f, isolate: true),
            P("06_controls/button_round_purple_selected", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.251f, isolate: true),
            P("06_controls/button_round_purple_disabled", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_rect_red_normal", Kit3Mode.FitHeight, 500, 155, 40, 33, 41, 36, 1.743f, isolate: true),
            P("06_controls/button_rect_red_pressed", Kit3Mode.FitHeight, 500, 188, 44, 40, 49, 44, 2.213f, isolate: true),
            P("06_controls/button_rect_red_selected", Kit3Mode.FitHeight, 500, 201, 50, 52, 73, 44, 2.238f, isolate: true),
            P("06_controls/button_rect_red_disabled", Kit3Mode.FitHeight, 500, 184, 46, 39, 46, 36, 2.164f, isolate: true),
            P("06_controls/button_round_red_normal", Kit3Mode.Whole, 500, 480, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_round_red_pressed", Kit3Mode.Whole, 500, 480, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_red_selected", Kit3Mode.Whole, 500, 486, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_red_disabled", Kit3Mode.Whole, 500, 480, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_rect_gray_normal", Kit3Mode.FitHeight, 500, 147, 53, 36, 40, 33, 1.743f, isolate: true),
            P("06_controls/button_rect_gray_pressed", Kit3Mode.FitHeight, 500, 177, 42, 35, 39, 42, 2.251f, isolate: true),
            P("06_controls/button_rect_gray_selected", Kit3Mode.FitHeight, 500, 190, 51, 49, 52, 41, 2.238f, isolate: true),
            P("06_controls/button_rect_gray_disabled", Kit3Mode.FitHeight, 500, 176, 45, 38, 45, 38, 2.164f, isolate: true),
            P("06_controls/button_round_gray_normal", Kit3Mode.Whole, 469, 434, 0, 0, 0, 0, 5.0f, isolate: true),
            P("06_controls/button_round_gray_pressed", Kit3Mode.Whole, 462, 427, 0, 0, 0, 0, 4.995f, isolate: true),
            P("06_controls/button_round_gray_selected", Kit3Mode.Whole, 462, 434, 0, 0, 0, 0, 4.995f, isolate: true),
            P("06_controls/button_round_gray_disabled", Kit3Mode.Whole, 468, 427, 0, 0, 0, 0, 5.058f, isolate: true),
            P("06_controls/button_rect_locked_normal", Kit3Mode.Whole, 500, 153, 0, 0, 0, 0, 1.743f, isolate: true),
            P("06_controls/button_rect_locked_pressed", Kit3Mode.Whole, 500, 183, 0, 0, 0, 0, 2.225f, isolate: true),
            P("06_controls/button_rect_locked_selected", Kit3Mode.Whole, 500, 195, 0, 0, 0, 0, 2.225f, isolate: true),
            P("06_controls/button_rect_locked_disabled", Kit3Mode.Whole, 500, 185, 0, 0, 0, 0, 2.176f, isolate: true),
            P("06_controls/button_round_locked_normal", Kit3Mode.Whole, 500, 480, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_locked_pressed", Kit3Mode.Whole, 500, 480, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_locked_selected", Kit3Mode.Whole, 500, 480, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_round_locked_disabled", Kit3Mode.Whole, 500, 480, 0, 0, 0, 0, 5.395f, isolate: true),
            P("06_controls/button_play_normal", Kit3Mode.Whole, 500, 500, 0, 0, 0, 0, 5.878f),
            P("06_controls/button_play_pressed", Kit3Mode.Whole, 485, 500, 0, 0, 0, 0, 5.882f),
            P("06_controls/button_play_selected", Kit3Mode.Whole, 456, 470, 0, 0, 0, 0, 5.33f, isolate: true),
            P("06_controls/button_speed_normal", Kit3Mode.Whole, 500, 500, 0, 0, 0, 0, 5.878f),
            P("06_controls/button_speed_pressed", Kit3Mode.Whole, 478, 500, 0, 0, 0, 0, 5.889f),
            P("06_controls/button_speed_selected", Kit3Mode.Whole, 454, 467, 0, 0, 0, 0, 5.118f, isolate: true),
            P("06_controls/button_pause_normal", Kit3Mode.Whole, 436, 433, 0, 0, 0, 0, 5.068f, isolate: true),
            P("06_controls/button_pause_pressed", Kit3Mode.Whole, 417, 433, 0, 0, 0, 0, 5.077f, isolate: true),
            P("06_controls/button_pause_selected", Kit3Mode.Whole, 453, 500, 0, 0, 0, 0, 4.99f, isolate: true),
            P("06_controls/button_stop_normal", Kit3Mode.Whole, 500, 486, 0, 0, 0, 0, 5.708f),
            P("06_controls/button_stop_pressed", Kit3Mode.Whole, 485, 500, 0, 0, 0, 0, 5.974f),
            P("06_controls/button_stop_selected", Kit3Mode.Whole, 463, 453, 0, 0, 0, 0, 5.322f, isolate: true),
            P("06_controls/button_settings", Kit3Mode.Whole, 500, 493, 0, 0, 0, 0, 5.708f),
            P("06_controls/button_shop", Kit3Mode.Whole, 353, 336, 0, 0, 0, 0, 3.824f, isolate: true),
            P("06_controls/button_inventory", Kit3Mode.Whole, 493, 500, 0, 0, 0, 0, 5.63f),
            P("06_controls/button_trophy", Kit3Mode.Whole, 345, 340, 0, 0, 0, 0, 3.787f, isolate: true),
            P("06_controls/button_star", Kit3Mode.Whole, 486, 500, 0, 0, 0, 0, 5.633f),
            P("06_controls/button_refresh", Kit3Mode.Whole, 345, 328, 0, 0, 0, 0, 3.681f, isolate: true),
            P("06_controls/toggle_off", Kit3Mode.Whole, 500, 235, 0, 0, 0, 0, 3.824f),
            P("06_controls/toggle_on", Kit3Mode.Whole, 500, 243, 0, 0, 0, 0, 3.716f),
            P("06_controls/toggle_confirm", Kit3Mode.Whole, 442, 214, 0, 0, 0, 0, 3.395f, isolate: true),
            P("06_controls/toggle_locked", Kit3Mode.Whole, 400, 188, 0, 0, 0, 0, 2.984f, isolate: true),
            P("06_controls/checkbox_off", Kit3Mode.Whole, 500, 461, 0, 0, 0, 0, 7.722f),
            P("06_controls/checkbox_on", Kit3Mode.Whole, 500, 462, 0, 0, 0, 0, 7.574f),
            P("06_controls/checkbox_selected", Kit3Mode.Whole, 500, 492, 0, 0, 0, 0, 6.352f, isolate: true),
            P("06_controls/checkbox_disabled", Kit3Mode.Whole, 500, 461, 0, 0, 0, 0, 7.722f),
            P("06_controls/checkbox_locked", Kit3Mode.Whole, 500, 452, 0, 0, 0, 0, 7.574f),
            P("06_controls/radio_off", Kit3Mode.Whole, 500, 490, 0, 0, 0, 0, 7.877f),
            P("06_controls/radio_on", Kit3Mode.Whole, 500, 490, 0, 0, 0, 0, 7.574f),
            P("06_controls/radio_selected", Kit3Mode.Whole, 500, 442, 0, 0, 0, 0, 6.564f, isolate: true),
            P("06_controls/radio_disabled", Kit3Mode.Whole, 500, 462, 0, 0, 0, 0, 7.574f),
            P("06_controls/radio_locked", Kit3Mode.Whole, 500, 463, 0, 0, 0, 0, 7.431f),
            P("06_controls/nav_back", Kit3Mode.Whole, 470, 500, 0, 0, 0, 0, 7.889f),
            P("06_controls/nav_forward", Kit3Mode.Whole, 480, 500, 0, 0, 0, 0, 7.885f),
            P("06_controls/close_round", Kit3Mode.Whole, 500, 478, 0, 0, 0, 0, 5.792f),
            P("06_controls/close_square", Kit3Mode.Whole, 377, 374, 0, 0, 0, 0, 4.675f, isolate: true),
            P("06_controls/close_tech", Kit3Mode.Whole, 500, 486, 0, 0, 0, 0, 5.626f),
            P("06_controls/close_portal", Kit3Mode.Whole, 500, 392, 0, 0, 0, 0, 3.716f),
            P("06_controls/purchase_green", Kit3Mode.Whole, 500, 176, 0, 0, 0, 0, 1.979f),
            P("06_controls/purchase_gold", Kit3Mode.Whole, 399, 177, 0, 0, 0, 0, 1.979f, isolate: true),
            P("06_controls/purchase_diamond", Kit3Mode.Whole, 500, 242, 0, 0, 0, 0, 2.661f),
            P("06_controls/purchase_premium", Kit3Mode.Whole, 500, 284, 0, 0, 0, 0, 2.525f),
            P("06_controls/purchase_portal", Kit3Mode.Whole, 500, 156, 0, 0, 0, 0, 1.27f),
            P("06_controls/divider_time", Kit3Mode.Whole, 500, 26, 0, 0, 0, 0, 0.297f, isolate: true),
            P("06_controls/slider_blue", Kit3Mode.Whole, 500, 72, 0, 0, 0, 0, 1.169f, isolate: true),
            P("06_controls/slider_purple", Kit3Mode.Whole, 500, 69, 0, 0, 0, 0, 1.169f, isolate: true),
            P("06_controls/slider_time", Kit3Mode.Whole, 500, 83, 0, 0, 0, 0, 1.169f),
            P("06_controls/dropdown_closed", Kit3Mode.FitHeight, 500, 102, 32, 31, 86, 28, 1.492f),
            P("06_controls/quantity_normal", Kit3Mode.FitHeight, 500, 112, 128, 58, 126, 47, 1.588f),
            P("06_controls/quantity_alt", Kit3Mode.FitHeight, 500, 114, 128, 56, 128, 50, 1.582f),
            P("06_controls/quantity_locked", Kit3Mode.Whole, 500, 116, 0, 0, 0, 0, 1.582f),
        };

        private static Dictionary<string, Kit3Piece> _byId;

        /// <summary>The piece of <paramref name="id"/> ("05_panels/frame_plain"), else null.</summary>
        public static Kit3Piece Piece(string id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, Kit3Piece>();
                foreach (var p in Pieces) _byId[p.Id] = p;
            }
            return id != null && _byId.TryGetValue(id, out var piece) ? piece : null;
        }

        /// <summary>
        /// Kit v2 ids drawn by a kit v3 piece while <see cref="KitTheme.V3"/> is on (the shared surfaces, buttons, markers and UI
        /// icons). Ids missing here (bars, skill tiles, rarity tiles, pips, the season bar, battle pieces) keep their v2 art.
        /// </summary>
        public static readonly Dictionary<string, string> V2Map = new Dictionary<string, string>
        {
            { "topbar", Panels + "frame_plain" },
            { "grid_panel", Panels + "frame_plain" },
            { "grid_header", Panels + "panel_hologram" },
            { "feature_band", Panels + "frame_blue" },
            { "hud_pill", Panels + "frame_blue" },
            { "currency_pill", Panels + "frame_blue" },
            { "timer_chip", Panels + "frame_blue" },
            { "quick_band", Panels + "frame_blue" },
            { "dialog", Panels + "modal_standard" },
            { "nav_tile", Panels + "frame_octagonal" },
            { "nav_tile_active", Panels + "slot_purple" },
            { "edge_tab_left", Panels + "frame_plain" },
            { "edge_tab_right", Panels + "frame_plain" },
            { "avatar_frame", Panels + "slot_purple" },
            { "level_hex", Panels + "frame_hexagon" },
            { "tab_active", Controls + "button_rect_blue_selected" },
            { "tab_inactive", Controls + "button_rect_gray_normal" },
            { "button_small_yellow", Controls + "button_rect_gold_normal" },
            { "button_small_blue", Controls + "button_rect_blue_normal" },
            { "start_button", Controls + "button_rect_gold_normal" },
            { "round_button", Controls + "button_round_blue_normal" },
            { "plus_button", Shop + "badge_plus" },
            { "badge_red", Banners + "status_notification" },
            { "pip_lock", Banners + "status_locked" },
            { "icon_settings", Icons + "settings" },
        };

        /// <summary>The v3 id drawing kit v2 piece <paramref name="v2Id"/> under the current theme, else null.</summary>
        public static string For(string v2Id) => KitTheme.V3 && v2Id != null && V2Map.TryGetValue(v2Id, out var v3) ? v3 : null;

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<Sprite, Kit3Piece> BySprite = new Dictionary<Sprite, Kit3Piece>();

        /// <summary>The kit v3 sprite of <paramref name="id"/> ("05_panels/frame_plain"), or null while it is not imported.</summary>
        public static Sprite Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (Cache.TryGetValue(id, out var s) && (s != null || !Application.isPlaying)) return s;
            s = Resources.Load<Sprite>(Folder + id);
            ArtUsage.Record(Folder + id, s);
            Cache[id] = s;
            var piece = Piece(id);
            if (s != null && piece != null) BySprite[s] = piece;
            return s;
        }

        /// <summary>The piece a loaded kit v3 sprite belongs to, else null (a v2 sprite, an icon from elsewhere).</summary>
        public static Kit3Piece PieceOf(Sprite s) => s != null && BySprite.TryGetValue(s, out var p) ? p : null;

        /// <summary>True for a loaded kit v3 sprite.</summary>
        public static bool IsV3(Sprite s) => PieceOf(s) != null;

        public static void ClearCache() { Cache.Clear(); BySprite.Clear(); }

        /// <summary>
        /// Skin <paramref name="img"/> with a kit v3 sprite: segmented frames (<see cref="KitSegmentedFrame.Table"/>) get the
        /// segment grid, other sliced pieces <see cref="Kit3Fit"/> (the multiplier that keeps their ends at the piece's scale),
        /// whole pieces are drawn simple with their aspect kept. False when
        /// <paramref name="s"/> is not a kit v3 sprite (nothing changed).
        /// </summary>
        public static bool Apply(Image img, Sprite s)
        {
            var piece = PieceOf(s);
            if (img == null || piece == null) return false;
            img.sprite = s;
            img.color = Color.white;
            img.fillCenter = true;
            // a frame with ornaments draws the segment grid (corners and ornaments keep their aspect, only connectors stretch);
            // the Image stays sliced below, so layouts read the same preferred sizes as before, only the mesh is the grid
            var seg = img.GetComponent<KitSegmentedFrame>();
            if (KitSegmentedFrame.Of(piece.Id) != null)
            {
                if (seg == null) seg = img.gameObject.AddComponent<KitSegmentedFrame>();
                seg.enabled = true;
                img.SetVerticesDirty();
            }
            else if (seg != null) seg.enabled = false;
            if (piece.Mode == Kit3Mode.Whole)
            {
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.pixelsPerUnitMultiplier = 1;
                var old = img.GetComponent<Kit3Fit>();
                if (old != null) old.enabled = false;
                return true;
            }
            img.type = Image.Type.Sliced;
            img.preserveAspect = false;
            var fit = img.GetComponent<Kit3Fit>() ?? img.gameObject.AddComponent<Kit3Fit>();
            fit.enabled = true;
            fit.Image = img;
            fit.Apply();
            return true;
        }

        /// <summary>
        /// The pixelsPerUnitMultiplier of a sliced v3 sprite of <paramref name="spriteSize"/> drawn in a rect of
        /// <paramref name="rect"/> (local units): FitHeight = sprite height / rect height, FitWidth = sprite width / rect width,
        /// Fixed = the piece's scale; never so small that the borders overflow the rect in either axis (both axes keep one scale,
        /// so corners never squash).
        /// </summary>
        public static float Multiplier(Kit3Piece p, Vector2 spriteSize, Vector2 rect)
        {
            if (p == null || rect.x <= 0.5f || rect.y <= 0.5f) return 1;
            var b = p.BorderFor(spriteSize.x, spriteSize.y);
            float bx = b.x + b.z, by = b.y + b.w;
            float m;
            switch (p.Mode)
            {
                case Kit3Mode.FitHeight: m = spriteSize.y / rect.y; break;
                case Kit3Mode.FitWidth: m = spriteSize.x / rect.x; break;
                default: m = p.ScaleFor(spriteSize.x); break;
            }
            if (bx > 0) m = Mathf.Max(m, bx / rect.x);
            if (by > 0) m = Mathf.Max(m, by / rect.y);
            return Mathf.Max(0.01f, m);
        }
    }

    /// <summary>
    /// Keeps a sliced kit v3 image at its piece's scale (<see cref="Kit3Art.Multiplier"/>) whenever its rect or its active
    /// sprite (a button's pressed / disabled state swap) changes.
    /// </summary>
    [ExecuteAlways]
    public sealed class Kit3Fit : UIBehaviour
    {
        public Image Image;
        private Sprite _last;
        private Vector2 _lastSize;

        protected override void OnEnable() { base.OnEnable(); Apply(); }
        protected override void OnRectTransformDimensionsChange() => Apply();

        private void LateUpdate()
        {
            if (Image != null && (Image.overrideSprite != _last || ((RectTransform)transform).rect.size != _lastSize)) Apply();
        }

        public void Apply()
        {
            if (Image == null) Image = GetComponent<Image>();
            if (Image == null) return;
            var s = Image.overrideSprite;
            _last = s;
            var size = ((RectTransform)transform).rect.size;
            _lastSize = size;
            var p = Kit3Art.PieceOf(s);
            if (p == null || p.Mode == Kit3Mode.Whole) return;
            float m = Kit3Art.Multiplier(p, s.rect.size, size);
            if (!Mathf.Approximately(Image.pixelsPerUnitMultiplier, m)) Image.pixelsPerUnitMultiplier = m;
        }
    }
}
