using RogueStars.Rules.Content;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Kit v3 showpieces of the run's decisions (asset plan 2026-11-29 top 10 #4 and #7; docs/design/ui-kit-v3.md "KitRun"):
    /// skill cards framed and ribboned by tier, one title banner per moment (LEVEL UP on <c>banner_worm</c>, MYTHIC! on
    /// <c>banner_premium</c>, signatures and events on <c>banner_chapter</c>, story quests on <c>banner_transmission</c>, a gamble's
    /// SUCCESS! / NO LUCK on <c>banner_victory</c> / <c>banner_defeat</c>), event option tiles framed by risk and the NPC speech
    /// bubbles (<c>speech_light</c> for vendors, <c>speech_dark</c> for story characters). Every text stays a runtime label in the
    /// art's face; nothing is baked. While a piece is not imported the callers keep their old look.
    /// </summary>
    public static class KitRun
    {
        // ---- skill cards ------------------------------------------------------------------------------------------

        /// <summary>
        /// The card frame of a run tier ("Common", "Legendary", "Mythic", "Signature", "Coins") from THE rarity table
        /// (<see cref="KitRarity"/>): Common the steel <c>frame_plain</c>, Legendary the purple <c>frame_portal</c>, Mythic
        /// the same portal frame tinted red (<see cref="CardTint"/>), Signature the gold <c>frame_gold</c>, Coins the navy
        /// <c>frame_blue</c>. The ornate frames are segmented (<see cref="KitSegmentedFrame"/>), so a 4:1 card keeps their
        /// corners and ornaments undistorted (pure).
        /// </summary>
        public static string CardFrame(string tier) => KitRarity.Of(tier).CardFrame;

        /// <summary>The frame's tint: Mythic red (the kit has no red frame), the rest untinted (pure).</summary>
        public static Color CardTint(string tier) => KitRarity.Of(tier).Tint;

        /// <summary>The tier pill's ribbon colour (<c>01 ribbon_&lt;colour&gt;</c>): Common cyan, Legendary purple, Mythic red, Signature gold, Coins amber (pure).</summary>
        public static string CardRibbon(string tier) => KitRarity.Of(tier).Ribbon;

        // ---- title banners ----------------------------------------------------------------------------------------

        /// <summary>The title banner of each run moment (01 banners).</summary>
        public const string LevelUp = Kit3Art.Banners + "banner_worm", Mythic = Kit3Art.Banners + "banner_premium",
            Signature = Kit3Art.Banners + "banner_chapter", Event = Kit3Art.Banners + "banner_chapter", Story = Kit3Art.Banners + "banner_transmission",
            Success = Kit3Art.Banners + "banner_victory", NoLuck = Kit3Art.Banners + "banner_defeat",
            Planet = Kit3Art.Banners + "banner_planet", Boss = Kit3Art.Banners + "banner_boss", LiveEvent = Kit3Art.Banners + "banner_event";

        /// <summary>
        /// The text face of a banner as anchors in the piece (x0, y0, x1, y1; y from the bottom), measured on the source art: the
        /// worm, the planets, the dish and the wings sit outside it (pure).
        /// </summary>
        public static Rect Face(string bannerId)
        {
            switch (bannerId)
            {
                case LevelUp: return Rect.MinMaxRect(0.33f, 0.25f, 0.9f, 0.62f); // the band on the 2026-12-01 redraw
                case Mythic: return Rect.MinMaxRect(0.2f, 0.22f, 0.8f, 0.55f); // the band between the wings, under the star (2026-11-30 redraw)
                case Event: return Rect.MinMaxRect(0.13f, 0.26f, 0.87f, 0.57f); // the band on the 2026-12-01 redraw
                case Story: return Rect.MinMaxRect(0.31f, 0.22f, 0.92f, 0.57f); // the band on the 2026-12-01 redraw
                case Success: return Rect.MinMaxRect(0.2f, 0.2f, 0.8f, 0.54f); // the band on the 2026-12-01 redraw
                case NoLuck: return Rect.MinMaxRect(0.14f, 0.16f, 0.86f, 0.47f); // the band on the 2026-12-01 redraw
                case Planet: return Rect.MinMaxRect(0.1f, 0.19f, 0.9f, 0.5f); // the band on the 2026-12-01 redraw
                case Boss: return Rect.MinMaxRect(0.17f, 0.19f, 0.83f, 0.52f); // the band under the helmet and horns, inside its rims (2026-11-30 redraw)
                case LiveEvent: return Rect.MinMaxRect(0.11f, 0.19f, 0.89f, 0.5f); // the band on the 2026-12-01 redraw
                default: return Rect.MinMaxRect(0.1f, 0.15f, 0.9f, 0.85f);
            }
        }

        /// <summary>The banner's height for a width (the art's aspect; 0.3 while it is not imported).</summary>
        public static float Height(string bannerId, float width)
        {
            var s = Kit3Art.Get(bannerId);
            return width * (s != null ? s.rect.height / s.rect.width : 0.3f);
        }

        /// <summary>
        /// Skins <paramref name="img"/> (a title ribbon) with the banner <paramref name="bannerId"/> and moves <paramref name="title"/>
        /// into its face (shrinking it to fit, never below <paramref name="minSize"/>). False while the art is missing (nothing changed).
        /// </summary>
        public static bool Banner(Image img, string bannerId, TMP_Text title, float minSize)
        {
            if (img == null || !Kit3Art.Apply(img, Kit3Art.Get(bannerId))) return false;
            if (title == null) return true;
            var f = Face(bannerId);
            var rt = title.rectTransform;
            rt.anchorMin = new Vector2(f.xMin, f.yMin); rt.anchorMax = new Vector2(f.xMax, f.yMax);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            KitLabel.Fit(title, minSize);
            return true;
        }

        // ---- event options ----------------------------------------------------------------------------------------

        /// <summary>An event option's risk: a sure thing, a gamble (several outcomes) or a fight.</summary>
        public enum Risk { Safe, Gamble, Fight }

        /// <summary>A gamble has several outcomes; a single outcome that starts a battle is a fight; the rest is safe (pure).</summary>
        public static Risk RiskOf(EventOption o)
        {
            if (o == null || o.Outcomes.Count == 0) return Risk.Safe;
            if (o.Outcomes.Count > 1) return Risk.Gamble;
            return o.Outcomes[0].Effects.Exists(fx => fx.Kind == RunEffectKind.Battle) ? Risk.Fight : Risk.Safe;
        }

        /// <summary>The option tile's frame: safe gray, gamble gold, fight the gray frame tinted red (<see cref="RiskTint"/>; the kit has no red frame) (pure).</summary>
        public static string RiskFrame(Risk r) => Kit3Art.Shop + (r == Risk.Gamble ? "product_frame_gold" : "product_frame_gray");

        /// <summary>The tint of the risk frame: fights red, the rest untinted; a disabled option grey (pure).</summary>
        public static Color RiskTint(Risk r, bool enabled) =>
            !enabled ? new Color(0.62f, 0.62f, 0.68f, 1f) : r == Risk.Fight ? new Color(1f, 0.5f, 0.5f, 1f) : Color.white;

        // ---- speech bubbles ---------------------------------------------------------------------------------------

        /// <summary>The bubble piece: light for vendors and NPCs at a counter, dark for story characters.</summary>
        public static string SpeechId(bool dark) => Kit3Art.Panels + (dark ? "speech_dark" : "speech_light");

        /// <summary>
        /// The share of a bubble's height its tail takes at the bottom (the text stays above it): measured on the source art.
        /// </summary>
        public static float TailShare(bool dark) => dark ? 0.2f : 0.24f;

        /// <summary>
        /// A speech bubble's art stretched over <paramref name="parent"/> (named "Art"; the tail at the bottom left, mirrored to the
        /// right by <paramref name="flipX"/>, to the top by <paramref name="flipY"/>). The mirror sits on the art alone, so text in
        /// the parent stays readable. Null while the art is missing.
        /// </summary>
        public static Image Speech(RectTransform parent, bool dark, bool flipX, bool flipY)
        {
            var s = Kit3Art.Get(SpeechId(dark));
            if (s == null) return null;
            var img = Ui.Panel(parent, Color.white, "Art");
            img.raycastTarget = false;
            Ui.Stretch(img.rectTransform);
            Kit3Art.Apply(img, s);
            img.rectTransform.localScale = new Vector3(flipX ? -1 : 1, flipY ? -1 : 1, 1);
            return img;
        }
    }
}
