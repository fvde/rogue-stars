using System;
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

        /// <summary>The kit v3 frame of a reward / list tile rarity (0 Common … 4+ Mythic): grey, green, blue, purple, gold (v3 has no red).</summary>
        public static string RarityFrameV3(int rarity)
        {
            string c = rarity <= 0 ? "gray" : rarity == 1 ? "green" : rarity == 2 ? "blue" : rarity == 3 ? "purple" : "gold";
            return Kit3Art.Shop + "product_frame_" + c;
        }

        /// <summary>
        /// Skin a reward / list row tile of <paramref name="rarity"/>: kit v3's product frame of that colour, else the v2 rarity
        /// tile (<see cref="TileId"/>), else its code-drawn gradient (<paramref name="radius"/>, navy <paramref name="border"/>).
        /// </summary>
        public static void SkinRarityTile(Image img, int rarity, float radius, float border)
        {
            if (KitTheme.V3 && Kit3Art.Apply(img, Kit3Art.Get(RarityFrameV3(rarity)))) return;
            var c = TileColors(rarity);
            if (!Skin(img, TileId(rarity))) Fallback(img, c.top, radius, border, Ink, c.bottom);
        }

        // ---- toggle / checkbox ----------------------------------------------------------------------------------------

        /// <summary>Height of a settings control row and the toggle's size (board px).</summary>
        public const float ControlRowHeight = 100, ToggleWidth = 150, ToggleHeight = 74, CheckSize = 72;

        /// <summary>
        /// A settings row with a switch: the outlined label on the left, the toggle on the right (kit v3 <c>toggle_on</c> /
        /// <c>toggle_off</c>; v2: a code-drawn pill with a knob). Tapping the row flips it and calls <paramref name="onChange"/>.
        /// Named <paramref name="name"/> (the switch is "Switch"); returns its <see cref="KitToggle"/>.
        /// </summary>
        public static KitToggle Toggle(Transform parent, string label, bool on, Action<bool> onChange, string name = null) =>
            ControlRow(parent, label, on, onChange, name ?? "Toggle:" + label, false);

        /// <summary>A settings row with a checkbox (kit v3 <c>checkbox_on</c> / <c>checkbox_off</c>), otherwise like <see cref="Toggle"/>.</summary>
        public static KitToggle Checkbox(Transform parent, string label, bool on, Action<bool> onChange, string name = null) =>
            ControlRow(parent, label, on, onChange, name ?? "Checkbox:" + label, true);

        private static KitToggle ControlRow(Transform parent, string label, bool on, Action<bool> onChange, string name, bool check)
        {
            var row = Ui.Rect(parent, name);
            Ui.Size(row, -1, ControlRowHeight, 1, 0);
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var t = Kit.Title(row, label ?? "", 40, Color.white, TextAnchor.MiddleLeft, "Label");
            float w = check ? CheckSize : ToggleWidth, h = check ? CheckSize : ToggleHeight;
            Ui.Stretch(t.rectTransform, 8, 0, w + 24, 0);
            KitFit.On(t, 24);
            var sw = Ui.Rect(row, "Switch");
            sw.anchorMin = sw.anchorMax = sw.pivot = new Vector2(1, 0.5f);
            sw.sizeDelta = new Vector2(w, h);
            sw.anchoredPosition = new Vector2(-8, 0);
            var img = sw.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            var knob = Ui.Rect(sw, "Knob");
            var ki = knob.gameObject.AddComponent<Image>();
            ki.raycastTarget = false;
            var toggle = row.gameObject.AddComponent<KitToggle>();
            toggle.Init(img, ki, check);
            toggle.Set(on);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            b.onClick.AddListener(() =>
            {
                toggle.Set(!toggle.On);
                onChange?.Invoke(toggle.On);
            });
            return toggle;
        }
    }

    /// <summary>The state and look of a kit toggle / checkbox (<see cref="KitV2.Toggle"/>, <see cref="KitV2.Checkbox"/>).</summary>
    public sealed class KitToggle : MonoBehaviour
    {
        public bool On { get; private set; }
        public bool IsCheckbox { get; private set; }
        private Image _face, _knob;

        public void Init(Image face, Image knob, bool checkbox) { _face = face; _knob = knob; IsCheckbox = checkbox; }

        /// <summary>Show <paramref name="on"/> (kit v3 art, else the code-drawn pill / box).</summary>
        public void Set(bool on)
        {
            On = on;
            string id = Kit3Art.Controls + (IsCheckbox ? "checkbox_" : "toggle_") + (on ? "on" : "off");
            var art = KitTheme.V3 ? Kit3Art.Get(id) : null;
            if (art != null)
            {
                Kit3Art.Apply(_face, art);
                _knob.enabled = false;
                return;
            }
            var rt = (RectTransform)_face.transform;
            float h = rt.sizeDelta.y;
            UiShapes.Round(_face, IsCheckbox ? 14 : h / 2);
            _face.color = on ? KitV2.Green.bottom : KitV2.BarFill;
            _knob.enabled = true;
            var k = _knob.rectTransform;
            if (IsCheckbox)
            {
                Ui.Stretch(k, h * 0.22f, h * 0.22f, h * 0.22f, h * 0.22f);
                _knob.sprite = UiShapes.Circle; _knob.color = on ? Color.white : Color.clear;
            }
            else
            {
                k.anchorMin = k.anchorMax = k.pivot = new Vector2(on ? 1 : 0, 0.5f);
                k.sizeDelta = new Vector2(h - 10, h - 10);
                k.anchoredPosition = new Vector2(on ? -5 : 5, 0);
                _knob.sprite = UiShapes.Circle; _knob.color = Color.white;
            }
        }
    }
}
