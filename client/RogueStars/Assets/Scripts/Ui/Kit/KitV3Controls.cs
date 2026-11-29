using System;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Kit v3 controls of the shared layer (docs/design/ui-kit-v3.md): the rarity tile frames, the toggle and the checkbox
    /// (settings). Each draws its kit v3 art while <see cref="KitTheme.V3"/> is on and a code-drawn look otherwise.
    /// </summary>
    public static partial class KitV2
    {
        // ---- rarity tiles ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The kit v3 frame of a reward / list tile rarity (0 Common … 4+ Mythic) from THE rarity table (<see cref="KitRarity"/>):
        /// grey, green, blue, purple, and Mythic the winged gold frame tinted red (<see cref="RarityTintV3"/>; v3 has no red frame).
        /// </summary>
        public static string RarityFrameV3(int rarity) => KitRarity.Of(rarity).TileFrame;

        /// <summary>The tile frame's tint (Mythic red, the rest untinted).</summary>
        public static Color RarityTintV3(int rarity) => KitRarity.Of(rarity).Tint;

        /// <summary>
        /// Skin a reward / list row tile of <paramref name="rarity"/>: kit v3's product frame of that colour, else the v2 rarity
        /// tile (<see cref="TileId"/>), else its code-drawn gradient (<paramref name="radius"/>, navy <paramref name="border"/>).
        /// </summary>
        public static void SkinRarityTile(Image img, int rarity, float radius, float border)
        {
            if (RSControls.ApplyTile(img, RSControls.TileOf(rarity))) return; // rollout A: the universal tile
            if (KitTheme.V3 && Kit3Art.Apply(img, Kit3Art.Get(RarityFrameV3(rarity)))) { img.color = RarityTintV3(rarity); return; }
            var c = TileColors(rarity);
            if (!Skin(img, TileId(rarity))) Fallback(img, c.top, radius, border, Ink, c.bottom);
        }

        // ---- toggle / checkbox ----------------------------------------------------------------------------------------

        /// <summary>Height of a settings control row and the toggle's size (board px).</summary>
        public const float ControlRowHeight = 100, ToggleWidth = 150, ToggleHeight = 74, CheckSize = 72;

        /// <summary>
        /// A settings row with a switch: the modular <see cref="RSControls.Toggle"/> (rollout A; the outlined label on the left, the
        /// switch on the right, the whole row is the native Toggle). Named <paramref name="name"/>.
        /// </summary>
        public static RSToggleState Toggle(Transform parent, string label, bool on, Action<bool> onChange, string name = null) =>
            RSControls.Toggle(parent, label, on, onChange, name ?? "Toggle:" + label);

        /// <summary>A settings row with the modular checkbox (<see cref="RSControls.Checkbox"/>), otherwise like <see cref="Toggle"/>.</summary>
        public static RSToggleState Checkbox(Transform parent, string label, bool on, Action<bool> onChange, string name = null) =>
            RSControls.Checkbox(parent, label, on, onChange, name ?? "Checkbox:" + label);
    }
}
