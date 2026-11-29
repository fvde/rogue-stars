using UnityEngine;

namespace RogueStars.Client.UiKit
{
    /// <summary>The kit v3 look of one rarity / run tier: every frame, ribbon and reveal piece it is drawn with.</summary>
    public sealed class KitTierLook
    {
        /// <summary>The tier's name ("Legendary") and its colour family ("purple").</summary>
        public string Name, Colour;
        /// <summary>The wide card frame (run skill cards; segmented, so its ornaments keep their aspect).</summary>
        public string CardFrame;
        /// <summary>The tile frame (reward / list tiles, product cards).</summary>
        public string TileFrame;
        /// <summary>The frames' tint (white = the art's own colour; Mythic turns a frame red: the kit has no red frame).</summary>
        public Color Tint;
        /// <summary>The tier pill's ribbon colour (<c>01 ribbon_&lt;colour&gt;</c>).</summary>
        public string Ribbon;
        /// <summary>The 04 reward set staged for it (<c>pedestal_ / aura_ / crate_&lt;tier&gt;</c>), and its opening flash.</summary>
        public string Reveal, Burst;
    }

    /// <summary>
    /// THE rarity → kit v3 look table (owner 2026-11-29: "Legendary shall stay consistently purple"), used by the run cards
    /// (<see cref="KitRun"/>), the reveal (<see cref="KitReveal"/>) and the rarity tiles (<see cref="KitV2.RarityFrameV3"/>):
    /// Common grey steel, Rare green, Epic blue, Legendary purple, Mythic the hottest (red: the kit has no red frame, so the
    /// ornate pieces tinted red: the portal frame, the winged gold tile, the red ribbon; its 04 reward set is the kit's pink-red "mythic" one) and
    /// Signature gold (distinct from both). Kit art missing for a true red: docs/design/ui-kit-v3.md "Rarity looks".
    /// </summary>
    public static class KitRarity
    {
        /// <summary>The red a frame is tinted for Mythic.</summary>
        public static readonly Color MythicTint = new Color(1f, 0.42f, 0.42f, 1f);

        public static readonly KitTierLook Common = new KitTierLook
        {
            Name = "Common", Colour = "gray", CardFrame = Kit3Art.Panels + "frame_plain", TileFrame = Kit3Art.Shop + "product_frame_gray",
            Tint = Color.white, Ribbon = "cyan", Reveal = "common", Burst = Kit3Art.Rewards + "burst_blue",
        };

        public static readonly KitTierLook Rare = new KitTierLook
        {
            Name = "Rare", Colour = "green", CardFrame = Kit3Art.Shop + "product_frame_green", TileFrame = Kit3Art.Shop + "product_frame_green",
            Tint = Color.white, Ribbon = "green", Reveal = "uncommon", Burst = Kit3Art.Rewards + "burst_blue",
        };

        public static readonly KitTierLook Epic = new KitTierLook
        {
            Name = "Epic", Colour = "blue", CardFrame = Kit3Art.Panels + "frame_blue", TileFrame = Kit3Art.Shop + "product_frame_blue",
            Tint = Color.white, Ribbon = "blue", Reveal = "rare", Burst = Kit3Art.Rewards + "burst_blue",
        };

        public static readonly KitTierLook Legendary = new KitTierLook
        {
            Name = "Legendary", Colour = "purple", CardFrame = Kit3Art.Panels + "frame_portal", TileFrame = Kit3Art.Shop + "product_frame_purple",
            Tint = Color.white, Ribbon = "purple", Reveal = "epic", Burst = Kit3Art.Rewards + "burst_purple",
        };

        public static readonly KitTierLook Mythic = new KitTierLook
        {
            Name = "Mythic", Colour = "red", CardFrame = Kit3Art.Panels + "frame_portal", TileFrame = Kit3Art.Shop + "product_frame_gold",
            Tint = MythicTint, Ribbon = "red", Reveal = "mythic", Burst = Kit3Art.Rewards + "burst_gold",
        };

        public static readonly KitTierLook Signature = new KitTierLook
        {
            Name = "Signature", Colour = "gold", CardFrame = Kit3Art.Panels + "frame_gold", TileFrame = Kit3Art.Shop + "product_frame_gold",
            Tint = Color.white, Ribbon = "gold", Reveal = "legendary", Burst = Kit3Art.Rewards + "burst_gold",
        };

        /// <summary>A run's coin card (not a rarity): the navy frame, an amber ribbon.</summary>
        public static readonly KitTierLook Coins = new KitTierLook
        {
            Name = "Coins", Colour = "amber", CardFrame = Kit3Art.Panels + "frame_blue", TileFrame = Kit3Art.Shop + "product_frame_blue",
            Tint = Color.white, Ribbon = "amber", Reveal = "common", Burst = Kit3Art.Rewards + "burst_blue",
        };

        /// <summary>The game rarities 0..4 (Common, Rare, Epic, Legendary, Mythic) in order.</summary>
        public static readonly KitTierLook[] ByRarity = { Common, Rare, Epic, Legendary, Mythic };

        /// <summary>Every look (the rarities, Signature, Coins).</summary>
        public static readonly KitTierLook[] All = { Common, Rare, Epic, Legendary, Mythic, Signature, Coins };

        /// <summary>The look of game rarity <paramref name="rarity"/> (clamped: below 0 Common, 4+ Mythic) (pure).</summary>
        public static KitTierLook Of(int rarity) => ByRarity[Mathf.Clamp(rarity, 0, ByRarity.Length - 1)];

        /// <summary>The look of a tier name ("Legendary", "Signature", "Coins"; anything else Common) (pure).</summary>
        public static KitTierLook Of(string tier)
        {
            foreach (var l in All) if (l.Name == tier) return l;
            return Common;
        }
    }
}
