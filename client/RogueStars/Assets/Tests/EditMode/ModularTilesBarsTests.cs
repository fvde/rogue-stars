using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.UiKit;
using RogueStars.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>The tile / bar package (docs/design/ui-modular-controls.md "Tiles and bars"): materials, import, bar geometry, tiles.</summary>
    public sealed class ModularTilesBarsTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        [Test]
        public void Materials_FollowThePackagesThemesJson_AndAreShared()
        {
            var themes = JObject.Parse(File.ReadAllText(Path.Combine(ModularControlsSetup.TilesDataDir, "themes.json")));
            var t = RSControls.Theme;
            for (int i = 0; i < ModularControlsSetup.TileThemes.Length; i++)
            {
                var skin = t.Tile((RSTile)i);
                Assert.That(skin, Is.Not.Null, ModularControlsSetup.TileThemes[i]);
                Assert.That(AssetDatabase.Contains(skin.normalMaterial), Is.True);
                ColorUtility.TryParseHtmlString((string)themes[ModularControlsSetup.TileThemes[i]]["face"], out var face);
                Assert.That(ColorUtility.ToHtmlStringRGB(skin.normalMaterial.GetColor("_Face")), Is.EqualTo(ColorUtility.ToHtmlStringRGB(face)));
            }
            for (int i = 0; i < ModularControlsSetup.FillThemes.Length; i++)
            {
                ColorUtility.TryParseHtmlString((string)themes[ModularControlsSetup.FillThemes[i]]["face"], out var face);
                Assert.That(ColorUtility.ToHtmlStringRGB(t.FillMaterial((RSFill)i).GetColor("_Face")), Is.EqualTo(ColorUtility.ToHtmlStringRGB(face)), ModularControlsSetup.FillThemes[i]);
            }
            Assert.That(t.trackMaterial.GetTexture("_MaskB").name, Is.EqualTo("track_mask_b"));
        }

        [Test]
        public void Masks_AreSlicedAsInstructed()
        {
            Vector4 Border(string geo) => AssetDatabase.LoadAssetAtPath<Sprite>(ModularControlsSetup.TilesMaskPath(geo, 'a')).border;
            Assert.That(Border("standard_frame"), Is.EqualTo(new Vector4(96, 0, 96, 0)));
            Assert.That(Border("season_frame"), Is.EqualTo(new Vector4(96, 0, 96, 0)));
            Assert.That(Border("track"), Is.EqualTo(new Vector4(96, 0, 96, 0)));
            Assert.That(Border("fill"), Is.EqualTo(new Vector4(30, 0, 30, 0)));
            Assert.That(Border("universal_tile"), Is.EqualTo(Vector4.zero));
            var ti = (TextureImporter)AssetImporter.GetAtPath(ModularControlsSetup.TilesMaskPath("fill", 'b'));
            Assert.That(ti.sRGBTexture, Is.False);
            Assert.That(ti.textureType, Is.EqualTo(TextureImporterType.Default));
        }

        private RSBar MakeBar(RSFill fill, float value, float w = 1000, float h = 44)
        {
            _root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var holder = Ui.Rect(_root.transform, "Holder");
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = new Vector2(w, h);
            var bar = RSControls.Bar(holder, fill, value, "label");
            Canvas.ForceUpdateCanvases();
            return bar;
        }

        [Test]
        public void Bar_FillsItsValue_InsideTheTrackAperture()
        {
            var bar = MakeBar(RSFill.Shield, 0.4f);
            Assert.That(bar.value.fill.material, Is.SameAs(RSControls.Theme.FillMaterial(RSFill.Shield)));
            float s = 44f / RSBar.FrameVisible; // source px → rect px
            var area = bar.area.rect;
            Assert.That(area.width, Is.EqualTo(1000 + 0 - 2 * RSBar.AreaInsetX * s).Within(0.5f));
            Assert.That(area.height, Is.EqualTo(RSBarFill.Visible * s).Within(0.5f));
            var v = ((RectTransform)bar.value.transform).rect;
            Assert.That(v.width, Is.EqualTo(area.width * 0.4f).Within(0.5f));
            var f = bar.value.fill.rectTransform.rect;
            Assert.That(f.width, Is.EqualTo(v.width + 2 * RSBarFill.PadX * s).Within(0.5f), "visible fill = the value rect");
            Assert.That(f.height, Is.EqualTo(RSBar.SourceHeight * s).Within(0.5f));
            bar.Set(0);
            Canvas.ForceUpdateCanvases();
            Assert.That(bar.value.fill.rectTransform.localScale, Is.EqualTo(Vector3.zero), "hidden at zero");
            bar.Set(0.005f);
            Canvas.ForceUpdateCanvases();
            Assert.That(bar.value.fill.rectTransform.rect.width, Is.EqualTo((2 * RSBarFill.Cap) * s).Within(0.5f), "caps clamp");
            bar.SetSecondary(0.8f);
            Assert.That(bar.secondary.gameObject.activeSelf, Is.True);
            Assert.That(bar.secondary.transform.GetSiblingIndex(), Is.LessThan(bar.value.transform.GetSiblingIndex()), "shield behind health");
            Assert.That(bar.track.transform.GetSiblingIndex(), Is.LessThan(bar.area.GetSiblingIndex()));
            Assert.That(bar.frame.transform.GetSiblingIndex(), Is.GreaterThan(bar.area.GetSiblingIndex()), "track → fill → frame");
        }

        [Test]
        public void Tile_IsAFixedSquare_WithTheThemeMaterial()
        {
            _root = new GameObject("Root", typeof(RectTransform));
            var img = _root.AddComponent<Image>();
            Assert.That(RSControls.ApplyTile(img, RSTile.Legendary), Is.True);
            Assert.That(img.material, Is.SameAs(RSControls.Theme.Tile(RSTile.Legendary).normalMaterial));
            Assert.That(img.type, Is.EqualTo(Image.Type.Simple));
            Assert.That(img.preserveAspect, Is.True);
            Assert.That(RSControls.TileOf("tile_mythic"), Is.EqualTo(RSTile.Mythic));
            Assert.That(RSControls.TileOf("tile_selected"), Is.Null);
        }
    }
}
