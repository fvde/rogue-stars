using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Modular controls V2 trial (docs/design/ui-modular-controls.md): generated assets, import settings, state driving, Settings.</summary>
    public sealed class ModularControlsTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        [Test]
        public void TwentyFourSharedMaterials_AndTwelveSkins_FollowThemesJson()
        {
            var themes = JObject.Parse(File.ReadAllText(Path.Combine(ModularControlsSetup.DataDir, "themes.json")));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ModularControlsSetup.ShaderPath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.isSupported, Is.True, "RogueStars/UI/ButtonMask compiles on this platform");
            int mats = 0;
            foreach (var theme in ModularControlsSetup.Themes)
            foreach (var shape in ModularControlsSetup.Shapes)
            {
                var skin = AssetDatabase.LoadAssetAtPath<RSButtonSkin>(ModularControlsSetup.SkinPath(theme, shape));
                Assert.That(skin, Is.Not.Null, theme + " " + shape);
                foreach (var state in ModularControlsSetup.States)
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(ModularControlsSetup.MaterialPath(theme, shape, state));
                    Assert.That(m.shader, Is.EqualTo(shader));
                    Assert.That(m.GetTexture("_MaskB").name, Is.EqualTo("base_" + shape + "_" + state + "_mask_b"));
                    ColorUtility.TryParseHtmlString((string)themes[theme][shape + "_" + state]["face"], out var face);
                    Assert.That((Vector4)m.GetColor("_Face"), Is.EqualTo((Vector4)face).Using(new Vector4EqualityComparer(1e-4f)), theme + shape + state);
                    Assert.That(state == "normal" ? skin.normalMaterial : skin.pressedMaterial, Is.EqualTo(m));
                    Assert.That((state == "normal" ? skin.normal : skin.pressed).name, Is.EqualTo("base_" + shape + "_" + state + "_mask_a"));
                    mats++;
                }
            }
            Assert.That(mats, Is.EqualTo(24));
            Assert.That(AssetDatabase.FindAssets("t:Material", new[] { ModularControlsSetup.MaterialsDir }).Length, Is.EqualTo(24 + 14), "no other materials (+ the 14 tile / bar ones: 6 tiles, 2 frames, track, 5 fills)");
        }

        [Test]
        public void Masks_AndSprites_UseThePackagesImportSettings()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ModularControlsSetup.MasksDir, ModularControlsSetup.SpritesDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                bool mask = path.StartsWith(ModularControlsSetup.MasksDir), maskB = path.EndsWith("_mask_b.png");
                Assert.That(ti.sRGBTexture, Is.EqualTo(!mask), path);
                Assert.That(ti.alphaIsTransparency, Is.EqualTo(!mask), path);
                Assert.That(ti.mipmapEnabled, Is.False, path);
                Assert.That(ti.textureType, Is.EqualTo(maskB ? TextureImporterType.Default : TextureImporterType.Sprite), path);
                Assert.That(ti.GetPlatformTextureSettings("Android").format, Is.EqualTo(TextureImporterFormat.RGBA32), path);
                Assert.That(ti.wrapMode, Is.EqualTo(TextureWrapMode.Clamp), path);
                Assert.That(ti.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), path);
                Assert.That(ti.spriteBorder, Is.EqualTo(ModularImportSettings.Border(Path.GetFileNameWithoutExtension(path))), path);
            }
            Assert.That(ModularImportSettings.Border("base_rect_normal_mask_a"), Is.EqualTo(new Vector4(39, 39, 39, 39)));
        }

        [Test]
        public void Button_PressedSelectedDisabled_SwapSharedSkins_NeverInstancesMaterials()
        {
            _root = new GameObject("Root", typeof(RectTransform));
            var b = RSControls.Button(_root.transform, "Go", null, RSColor.Green);
            var img = b.view.Image;
            var skin = RSControls.Theme.Skin(RSColor.Green, RSShape.Rect);
            var gray = RSControls.Theme.Skin(RSColor.Gray, RSShape.Rect);
            Assert.That(b.Button.transition, Is.EqualTo(Selectable.Transition.None));
            Assert.That(img.sprite, Is.EqualTo(skin.normal));
            Assert.That(img.material, Is.SameAs(skin.normalMaterial));
            var down = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            b.OnPointerDown(down);
            Assert.That(img.sprite, Is.EqualTo(skin.pressed));
            Assert.That(img.material, Is.SameAs(skin.pressedMaterial), "shared asset, not an instance");
            Assert.That(AssetDatabase.Contains(img.material), Is.True);
            b.OnPointerExit(down);
            Assert.That(img.material, Is.SameAs(skin.normalMaterial), "dragged off: released");
            b.OnPointerEnter(down);
            Assert.That(img.material, Is.SameAs(skin.pressedMaterial));
            b.gameObject.SetActive(false);
            Assert.That(img.material, Is.SameAs(skin.normalMaterial), "OnDisable releases");
            b.gameObject.SetActive(true);
            b.Selected = true;
            Assert.That(b.view.selectionOverlay.enabled, Is.True);
            b.Button.interactable = false;
            b.Refresh();
            Assert.That(img.material, Is.SameAs(gray.normalMaterial), "disabled = the gray skin");
            Assert.That(b.view.selectionOverlay.enabled, Is.False);
            Assert.That(b.label.fontSharedMaterial, Is.EqualTo(KitLabel.Preset(true, KitLabelStyle.Dim)));
            b.Locked = false;
            Assert.That(b.Button.interactable, Is.True);
            b.Locked = true;
            Assert.That(b.symbol.sprite.name, Is.EqualTo("symbol_lock"));
            Assert.That(img.color, Is.EqualTo(Color.white));
        }

        [Test]
        public void Toggle_OwnsItsState_AndMovesTheKnob()
        {
            _root = new GameObject("Root", typeof(RectTransform));
            bool? got = null;
            var t = RSControls.Toggle(_root.transform, "Music", false, v => got = v);
            Assert.That(t.mark.enabled, Is.False);
            t.Toggle.isOn = true;
            Assert.That(got, Is.True);
            Assert.That(t.mark.enabled, Is.True);
            Assert.That(t.box.Image.material, Is.SameAs(RSControls.Theme.Skin(RSColor.Blue, RSShape.Round).normalMaterial));
            Assert.That(((RectTransform)t.box.transform).anchorMin.x, Is.EqualTo(1));
        }

        [Test]
        public void Quantity_ClampsAndDisablesTheStepAtALimit()
        {
            _root = new GameObject("Root", typeof(RectTransform));
            int last = 0;
            var q = RSControls.Quantity(_root.transform, 2, 1, 3, v => last = v);
            q.plus.Button.onClick.Invoke();
            Assert.That(q.Value, Is.EqualTo(3));
            Assert.That(last, Is.EqualTo(3));
            Assert.That(q.plus.Button.interactable, Is.False);
            q.SetLocked(true);
            Assert.That(q.minus.Button.interactable, Is.False);
        }

        [Test]
        public void Settings_UsesTheModularControls_WithItsNamesAndCallbacks()
        {
            using (var f = new AppFixture())
            {
                f.App.Open("settings");
                var root = f.App.Router.Current.Root;
                Assert.That(root.GetComponentsInChildren<RSToggleState>(true).Any(t => t.name == "Toggle:Online"), Is.False, "no online switch (owner 2026-12-02)");
                foreach (var n in new[] { "Button:Save", "DevReset", "DevJump", "DevUnlockAll" })
                    Assert.That(root.GetComponentsInChildren<RSButtonState>(true).Any(b => b.name == n), Is.True, n);
                Assert.That(root.GetComponentsInChildren<TMP_InputField>(true).Length, Is.EqualTo(1), "the display name only (no server field)");
                Assert.That(root.GetComponentsInChildren<TMP_Text>(true).Any(t => t.name == "Section" && t.text == "Developer"), Is.True);
            }
        }
    }

    internal sealed class Vector4EqualityComparer : System.Collections.Generic.IEqualityComparer<Vector4>
    {
        private readonly float _eps;
        public Vector4EqualityComparer(float eps) { _eps = eps; }
        public bool Equals(Vector4 a, Vector4 b) => (a - b).sqrMagnitude < _eps * _eps;
        public int GetHashCode(Vector4 v) => 0;
    }
}
