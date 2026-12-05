using System;
using RogueStars.Client.App;
using RogueStars.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Kit v3 shop pieces (docs/design/ui-kit-v3.md, pack 02): the Diamond pack ladder (<c>diamond_single</c> → <c>diamond_rift</c> in
    /// <c>product_frame_gray</c> → <c>gold</c>), the price buttons (green = real money, blue = Diamonds, gold = other currencies /
    /// free, gray = soon / pending), corner badges and sticker bursts, ribbon tags and the purchase confirmation on
    /// <c>purchase_dialog</c> at its native aspect. Every text is a runtime <see cref="KitLabel"/>; nothing is baked in the art.
    /// </summary>
    public static class KitShop
    {
        /// <summary>The Diamond pack art by rung (cheapest first): the art grows with the pack.</summary>
        public static readonly string[] Ladder = { "diamond_single", "diamond_small_pile", "diamond_large_pile", "diamond_capsule", "diamond_cargo", "diamond_rift" };

        /// <summary>The product frame by rung: gray, green, blue, purple, gold, gold (escalates with the pack).</summary>
        public static readonly string[] LadderFrames = { "gray", "green", "blue", "purple", "gold", "gold" };

        public static string LadderArt(int rung) => Kit3Art.Shop + Ladder[Mathf.Clamp(rung, 0, Ladder.Length - 1)];
        public static string LadderFrame(int rung) => Kit3Art.Shop + "product_frame_" + LadderFrames[Mathf.Clamp(rung, 0, LadderFrames.Length - 1)];

        /// <summary>Price button colours (<c>02 price_button_&lt;colour&gt;</c>).</summary>
        public const string Money = "green", Diamonds = "blue", Coins = "gold", Off = "gray", Summon = "purple";

        /// <summary>A whole kit v3 piece (aspect kept, no raycasts) stretched over its rect; transparent while the art is missing.</summary>
        public static Image Piece(Transform parent, string id, string name)
        {
            var img = Ui.Panel(parent, new Color(1, 1, 1, 0), name);
            img.raycastTarget = false;
            Kit3Art.Apply(img, Kit3Art.Get(id));
            return img;
        }

        /// <summary>Place <paramref name="rt"/> by anchors (fractions of the parent) with no offsets, outside any layout.</summary>
        public static RectTransform Anchor(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            var le = rt.GetComponent<LayoutElement>();
            if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>A square piece of <paramref name="size"/> centred on the parent point <paramref name="anchor"/> + <paramref name="offset"/>, outside the layout.</summary>
        public static Image Corner(Transform parent, string id, float size, Vector2 anchor, Vector2 offset, string name)
        {
            var img = Piece(parent, id, name);
            var rt = img.rectTransform;
            var le = rt.GetComponent<LayoutElement>();
            if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = offset;
            return img;
        }

        /// <summary>A sticker burst (<c>02 burst_*</c>) with a short outlined text ("x2") on it.</summary>
        public static Image Sticker(Transform parent, string burst, string text, float size, Vector2 anchor, Vector2 offset, string name)
        {
            var img = Corner(parent, Kit3Art.Shop + burst, size, anchor, offset, name);
            var t = KitLabel.Label(img.transform, text, size * 0.36f, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Text", false);
            Ui.Stretch(t.rectTransform, size * 0.12f, size * 0.12f, size * 0.12f, size * 0.14f);
            return img;
        }

        /// <summary>
        /// Where a tag's text sits on the <c>01 ribbon_*</c> remasters (fractions of the drawn sprite, y up): the tail curls under
        /// the band's left end, the band rises to the right (≈ 0.29–0.77 high at x 0.3, 0.41–0.95 at x 0.85) and ends in a notch at
        /// x ≈ 0.92; the box is centred on the band's middle (x ≈ 0.53, y ≈ 0.6) and as high as the band there (the outlined text may
        /// touch the band's rim at its ends, never the tail).
        /// </summary>
        public static readonly Vector2 TagTextMin = new Vector2(0.2f, 0.36f), TagTextMax = new Vector2(0.86f, 0.84f);

        /// <summary>
        /// The ribbons' front band, measured on all eight remasters (owner, 2026-12-01: "banner text needs to be rotated to fit"):
        /// it rises 6.4° to the right, its middle at (0.568, 0.605) of the sprite (y up), the text box 0.64 × 0.30 of it.
        /// </summary>
        public const float RibbonAngle = 6.4f;
        public static readonly Vector2 RibbonCentre = new Vector2(0.568f, 0.605f), RibbonTextSize = new Vector2(0.64f, 0.30f);

        /// <summary>Puts a text on a ribbon's band in a face of <paramref name="faceW"/> × <paramref name="faceH"/>: centred and turned with it.</summary>
        public static void PlaceOnRibbon(RectTransform t, float faceW, float faceH)
        {
            t.anchorMin = t.anchorMax = RibbonCentre;
            t.pivot = new Vector2(0.5f, 0.5f);
            t.sizeDelta = new Vector2(faceW * RibbonTextSize.x, faceH * RibbonTextSize.y);
            t.anchoredPosition = Vector2.zero;
            t.localRotation = Quaternion.Euler(0, 0, RibbonAngle);
        }

        /// <summary>
        /// A tag on a ribbon (<c>01 ribbon_&lt;colour&gt;</c>: cyan, gold, green, purple, blue, pink, amber, red), the outlined text
        /// centred on the ribbon's front band (<see cref="TagTextMin"/>). The ribbon keeps its aspect inside the rect, so the text
        /// sits in "Face" (the drawn ribbon's box: an aspect fitter with the sprite's aspect), not in the rect. In a layout it takes
        /// <paramref name="w"/> × <paramref name="h"/>. Children: "Face/Text".
        /// </summary>
        public static RectTransform Tag(Transform parent, string colour, string text, float w, float h, string name = null)
        {
            var img = Piece(parent, Kit3Art.Banners + "ribbon_" + colour, name ?? "Tag:" + text);
            Ui.Size(img.rectTransform, w, h, 0, 0);
            img.rectTransform.sizeDelta = new Vector2(w, h); // outside a layout (ignoreLayout) the rect is w × h too
            var face = Ui.Rect(img.transform, "Face");
            face.anchorMin = Vector2.zero; face.anchorMax = Vector2.one; face.offsetMin = face.offsetMax = Vector2.zero;
            float aspect = img.sprite != null ? img.sprite.rect.width / img.sprite.rect.height : 0;
            if (aspect > 0)
            {
                var fit = face.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = aspect;
            }
            float faceH = aspect > 0 ? Mathf.Min(h, w / aspect) : h, faceW = aspect > 0 ? faceH * aspect : w;
            var t = KitLabel.Label(face, text, faceH * 0.36f, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Text", false);
            PlaceOnRibbon(t.rectTransform, faceW, faceH);
            KitLabel.Fit(t, faceH * 0.22f);
            return img.rectTransform;
        }

        /// <summary>Height of every claim button in the Shop's pages.</summary>
        public const float ClaimHeight = 96;

        /// <summary>
        /// THE claim button of the Shop's pages (owner 2026-12-05: "Claim button not consistent across shop screens"): green "Claim"
        /// while something waits, grey "Claimed" once taken (or <paramref name="idle"/>), one height and font everywhere. Width −1 =
        /// flexible in a layout.
        /// </summary>
        public static Button Claim(Transform parent, bool can, Action onClick, float width = -1, string name = null, string label = "Claim", string idle = "Claimed")
        {
            var b = Kit.Button(parent, can ? label : idle, onClick, can ? KitButtonColor.Positive : KitButtonColor.Secondary, width, ClaimHeight, can, Theme.FontLarge);
            if (name != null) b.name = name;
            return b;
        }

        /// <summary>
        /// A price button (<c>02 price_button_&lt;colour&gt;</c>): an optional icon (the Diamond) and the outlined price. Width -1 =
        /// flexible in a layout. Not interactable = dimmed, no taps.
        /// </summary>
        public static Button PriceButton(Transform parent, string colour, string text, Sprite icon, Action onClick, float width, float height, bool interactable = true, string name = null)
        {
            if (RSControls.Available)
            {
                // the modular control (owner, 2026-12-01: the 9-sliced price_button art stretched its painted highlights into
                // white streaks round the button); the price in "Text" as before
                var color = colour == Money ? RSColor.Green : colour == Coins ? RSColor.Gold : colour == Off ? RSColor.Gray
                    : colour == Summon ? RSColor.Purple : RSColor.Blue;
                var st = RSControls.Button(parent, text, onClick, color, width, height, interactable, null, height * 0.42f, name ?? "Price:" + text, RSShape.Rect, icon);
                st.label.name = "Text";
                return st.Button;
            }
            var rt = Ui.Rect(parent, name ?? "Price:" + text);
            Ui.Size(rt, width < 0 ? -1 : width, height, width < 0 ? 1 : 0, 0);
            var img = rt.gameObject.AddComponent<Image>();
            if (!Kit3Art.Apply(img, Kit3Art.Get(Kit3Art.Shop + "price_button_" + colour))) img.color = colour == Money ? Theme.Good : colour == Off ? Theme.Button : Theme.Accent;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.interactable = interactable;
            var cb = b.colors; cb.disabledColor = new Color(0.62f, 0.62f, 0.7f, 0.85f); b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var row = Ui.Rect(rt, "Content");
            Ui.Stretch(row, height * 0.32f, height * 0.12f, height * 0.32f, height * 0.18f);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter; h.spacing = height * 0.08f;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            if (icon != null)
            {
                var ic = Ui.Panel(row, Color.white, "Icon");
                ic.sprite = icon; ic.preserveAspect = true; ic.raycastTarget = false;
                Ui.Size(ic.rectTransform, height * 0.5f, height * 0.5f, 0, 0);
            }
            var t = KitLabel.Label(row, text, height * 0.44f, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Text", false);
            t.GetComponent<LayoutElement>().flexibleWidth = 0;
            KitLabel.Fit(t, height * 0.26f);
            return b;
        }

        /// <summary>
        /// The purchase confirmation (<c>02 purchase_dialog</c> at its native aspect: the title band on top, the Diamond, the
        /// message bar, cancel on the gray and confirm on the green face). Named "Modal:Purchase"; a tap on the dim cancels.
        /// </summary>
        public static UiModal PurchaseDialog(Transform layer, string title, string message, string confirm, Sprite confirmIcon, Action onConfirm, float width = 940)
        {
            var dim = Ui.Panel(layer, Theme.Dim, "Modal:Purchase");
            Ui.Stretch(dim.rectTransform);
            var modal = new UiModal(dim.gameObject);
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            UiPress.Exclude(dimButton);
            dimButton.onClick.AddListener(modal.Close);
            var sprite = Kit3Art.Get(Kit3Art.Shop + "purchase_dialog");
            var box = Ui.Panel(dim.transform, Color.white, "Box");
            box.raycastTarget = true; // taps on the box never reach the dim
            float aspect = sprite != null ? sprite.rect.height / sprite.rect.width : 291f / 500f;
            if (sprite != null) { box.sprite = sprite; box.type = Image.Type.Simple; box.preserveAspect = true; }
            else box.color = new Color32(0x2A, 0x34, 0x5A, 255);
            var brt = box.rectTransform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(width, width * aspect);
            modal.Body = brt;
            float k = width / 500f; // board px per source px
            // regions measured on the 500 × 291 source (y from the top)
            RectTransform Region(string name, float x0, float y0, float x1, float y1)
            {
                var r = Ui.Rect(brt, name);
                r.anchorMin = new Vector2(x0 / 500f, 1 - y1 / 291f); r.anchorMax = new Vector2(x1 / 500f, 1 - y0 / 291f);
                r.offsetMin = r.offsetMax = Vector2.zero;
                return r;
            }
            var titleBand = Region("TitleBand", 132, 10, 368, 48);
            var tt = KitLabel.Label(titleBand, title, 20 * k, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Title", false);
            Ui.Stretch(tt.rectTransform, 6 * k, 2 * k, 6 * k, 4 * k);
            KitLabel.Fit(tt, 24);
            var bar = Region("MessageBar", 44, 156, 456, 196);
            var mt = KitLabel.Label(bar, message, 34, Color.white, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Message", false);
            Ui.Stretch(mt.rectTransform, 10 * k, 2 * k, 10 * k, 2 * k);
            KitLabel.Fit(mt, 20);
            Hit(Region("Cancel", 54, 212, 242, 266), "Cancel", null, modal.Close, k);
            Hit(Region("Confirm", 260, 212, 448, 266), confirm, confirmIcon, () => { modal.Close(); onConfirm?.Invoke(); }, k);
            Ui.ShowModal(modal.Root, box.rectTransform);
            return modal;
        }

        /// <summary>A tappable region over a button face baked in the dialog art, with its runtime label.</summary>
        private static void Hit(RectTransform r, string text, Sprite icon, Action onClick, float k)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.color = new Color(1, 1, 1, 0);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
            var row = Ui.Rect(r, "Content");
            Ui.Stretch(row, 10 * k, 4 * k, 10 * k, 8 * k);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter; h.spacing = 4 * k;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            if (icon != null)
            {
                var ic = Ui.Panel(row, Color.white, "Icon");
                ic.sprite = icon; ic.preserveAspect = true; ic.raycastTarget = false;
                Ui.Size(ic.rectTransform, 26 * k, 26 * k, 0, 0);
            }
            var t = KitLabel.Label(row, text, 22 * k, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Text", false);
            t.GetComponent<LayoutElement>().flexibleWidth = 0;
            KitLabel.Fit(t, 12 * k);
        }
    }
}
