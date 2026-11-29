using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    public sealed partial class ModularControlsShowcaseTests
    {
        /// <summary>
        /// Settings before / after in one run with the batch counts: <c>settings_legacy</c> (the trial switch off = main's
        /// controls) and <c>settings_after</c>, then the control sheet <c>modular_sheet</c>: every theme × shape × state (normal,
        /// pressed, selected, disabled), locked, symbol buttons, toggle / checkbox / radio, sliders, quantity, pagination, divider,
        /// RectMask2D with softness, Mask, CanvasGroup fade, 9-slice at min / max size and the dropdown closed and open.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Sheet()
        {
            yield return Boot();
            Assert.That(RSControls.Available, Is.True, "Resources/RSControlTheme (run ModularControlsSetup.Build)");
            foreach (bool modular in new[] { false, true })
            {
                SettingsScreen.Modular = modular;
                Ui.Clear(_app.ModalLayer);
                _app.Router.Reset(new HubScreen());
                _app.Open("settings");
                yield return Wait(0.6f);
                yield return Shot(modular ? "settings_after" : "settings_legacy");
                LogStats(modular ? "settings modular" : "settings legacy");
            }
            SettingsScreen.Modular = true;

            Ui.Clear(_app.ModalLayer);
            var bg = Ui.Panel(_app.ModalLayer, new Color32(0x26, 0x2E, 0x45, 0xFF), "Sheet");
            Ui.Stretch(bg.rectTransform);
            var col = Ui.Column(bg.transform, 10, 16, null, "Col");
            Ui.Stretch(col);
            col.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            KitLabel.Label(col, "Modular controls V2 — normal · pressed · selected · disabled", 30, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Title");
            var down = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            string[] names = { "Blue", "Green", "Gold", "Purple", "Red", "Gray" };
            for (int c = 0; c < 6; c++)
            {
                var row = Row(col, 80);
                for (int s = 0; s < 4; s++) State(RSControls.Button(row, names[c], null, (RSColor)c, 140, 80, s != 3, null, 30), s, down);
                for (int s = 0; s < 4; s++) State(RSControls.Button(row, null, null, (RSColor)c, 80, 80, s != 3, "play", 30, null, RSShape.Round), s, down);
            }
            var r2 = Row(col, 80);
            RSControls.Button(r2, "Locked", null, RSColor.Blue, 180, 80, true, "lock", 30).Locked = true;
            RSControls.Button(r2, null, null, RSColor.Gold, 80, 80, true, "star", 30, null, RSShape.Round).Locked = true;
            foreach (var (sym, col2) in new[] { ("home", RSColor.Blue), ("shop", RSColor.Green), ("settings", RSColor.Blue), ("trophy", RSColor.Gold), ("upgrade", RSColor.Purple) })
                RSControls.Button(r2, null, null, col2, 80, 80, true, sym, 30);
            RSControls.Button(r2, null, null, RSColor.Red, 80, 80, true, "close", 30, null, RSShape.Round);
            RSControls.Button(r2, "120", null, RSColor.Purple, 150, 80, true, "diamond", 30);

            var r3 = Row(col, 100);
            RSControls.Toggle(r3, "On", true, null);
            RSControls.Toggle(r3, "Off", false, null);
            RSControls.Toggle(r3, "Lock", false, null).Locked = true;
            var r4 = Row(col, 100);
            RSControls.Checkbox(r4, "On", true, null);
            RSControls.Checkbox(r4, "Off", false, null);
            var sel = RSControls.Checkbox(r4, "Sel", true, null); sel.Selected = true;
            var dis = RSControls.Checkbox(r4, "Dis", false, null); dis.Toggle.interactable = false;
            RSControls.Checkbox(r4, "Lock", false, null).Locked = true;
            var r5 = Row(col, 100);
            var group = r5.gameObject.AddComponent<ToggleGroup>();
            RSControls.Radio(r5, "A", true, group, null);
            RSControls.Radio(r5, "B", false, group, null);
            var pr = RSControls.Radio(r5, "Pressed", false, group, null); pr.OnPointerDown(down);
            RSControls.Radio(r5, "Lock", false, null, null).Locked = true;
            var r6 = Row(col, 74);
            RSControls.Slider(r6, 0.5f, null);
            RSControls.Slider(r6, 0.25f, null, RSColor.Purple);
            RSControls.Slider(r6, 0f, null);
            var r7 = Row(col, 100);
            RSControls.Quantity(r7, 5, 1, 10, null);
            RSControls.Quantity(r7, 1, 1, 10, null).SetLocked(true);
            var r8 = Row(col, 64);
            RSControls.Pagination(r8, 5, 2, null);
            RSControls.Divider(r8, 400);

            // masking / fading / 9-slice extremes
            var r9 = Row(col, 160);
            var soft = Ui.Rect(r9, "RectMask2D");
            Ui.Size(soft, 200, 160, 0, 0);
            var rm = soft.gameObject.AddComponent<RectMask2D>();
            rm.softness = new Vector2Int(30, 30);
            var inSoft = RSControls.Button(soft, "Soft", null, RSColor.Green, 260, 100);
            UnityEngine.Object.Destroy(inSoft.GetComponent<LayoutElement>());
            ((RectTransform)inSoft.transform).anchoredPosition = new Vector2(60, 0);
            var mk = Ui.Panel(r9, Color.white, "Mask");
            Ui.Size(mk, 200, 160, 0, 0);
            mk.sprite = UiShapes.Circle;
            mk.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var inMask = RSControls.Button(mk.transform, "Mask", null, RSColor.Red, 220, 120);
            UnityEngine.Object.Destroy(inMask.GetComponent<LayoutElement>());
            var fadeHost = Ui.Rect(r9, "Fade");
            Ui.Size(fadeHost, 160, 100, 0, 0);
            fadeHost.gameObject.AddComponent<CanvasGroup>().alpha = 0.5f;
            var fb = RSControls.Button(fadeHost, "50%", null, RSColor.Gold, 160, 100);
            UnityEngine.Object.Destroy(fb.GetComponent<LayoutElement>());
            RSControls.Button(r9, "", null, RSColor.Blue, 60, 36, true, null, 30, "Min60x36");
            RSControls.Button(r9, "Big", null, RSColor.Purple, 300, 150, true, null, 56, "Big300x150");

            RolloutAShowcaseTests.TilesAndBars(col);
            var r10 = Row(col, 100);
            var opts = new[] { "Casual", "Active", "Hardcore" };
            RSControls.Dropdown(r10, opts, 0, null, 420, "DropdownClosed");
            var open = RSControls.Dropdown(r10, opts, 1, null, 420, "DropdownOpen");
            yield return Wait(0.3f);
            open.Dropdown.Show();
            yield return Wait(0.6f);
            yield return Shot("modular_sheet");
            LogStats("sheet");
            LogMemory();
        }

        private static RectTransform Row(Transform parent, float h)
        {
            var row = Ui.Row(parent, h, 10);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            hl.childAlignment = TextAnchor.MiddleLeft;
            return row;
        }

        private static void State(RSButtonState b, int state, PointerEventData down)
        {
            if (state == 1) b.OnPointerDown(down);
            if (state == 2) b.Selected = true;
        }

        private void LogStats(string what)
        {
#if UNITY_EDITOR
            _cam.Render(); // one isolated render of the UI camera
            Debug.Log("[modular-stats] " + what + ": setpass " + UnityEditor.UnityStats.setPassCalls
                      + ", draw calls " + UnityEditor.UnityStats.drawCalls + ", tris " + UnityEditor.UnityStats.triangles);
#endif
        }

        private static void LogMemory()
        {
            var t = RSControlTheme.Instance;
            var tex = new HashSet<Texture>();
            foreach (var s in t.rect.Concat(t.round))
            {
                tex.Add(s.normal.texture); tex.Add(s.pressed.texture);
                tex.Add(s.normalMaterial.GetTexture("_MaskB")); tex.Add(s.pressedMaterial.GetTexture("_MaskB"));
            }
            long masks = tex.Sum(x => Profiler.GetRuntimeMemorySizeLong(x));
            var sprites = new HashSet<Texture>(t.symbols.Select(s => s.texture)) { t.selectionRect.texture, t.selectionRound.texture, t.track.texture, t.fill.texture, t.field.texture, t.divider.texture };
            long spr = sprites.Sum(x => Profiler.GetRuntimeMemorySizeLong(x));
            long tmp = 0;
            foreach (var f in new[] { KitLabel.Font(true), KitLabel.Font(false) })
                if (f != null) foreach (var a in f.atlasTextures) if (a != null) tmp += Profiler.GetRuntimeMemorySizeLong(a);
            Debug.Log("[modular-mem] masks " + tex.Count + " textures " + masks / 1024 + " KB; ordinary sprites " + sprites.Count + " textures " + spr / 1024
                      + " KB; TMP atlases " + tmp / 1024 + " KB (editor sizes: a readable texture counts its CPU copy)");
        }
    }
}
