using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.UiKit;
using UnityEditor;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// UI kit v3 (docs/design/ui-kit-v3.md): every table piece is imported under <c>Resources/Art/Ui/Kit3/&lt;pack&gt;/&lt;name&gt;</c>,
    /// carries its measured 9-slice border (scaled to the file), stretches cleanly at its real UI sizes (one scale on both axes,
    /// borders inside the rect), the v2 → v3 map resolves, the switch flips the shared layer, and the importer's isolation is pure.
    /// </summary>
    public sealed class Kit3ArtTests
    {
        /// <summary>A cleaned / remastered file for this piece exists in the remaster folder (the importer prefers it).</summary>
        private static bool HasRemaster(string id)
        {
            int slash = id.IndexOf('/');
            string pack = id.Substring(0, slash), name = id.Substring(slash + 1);
            var dir = Kit3ImportRules.PackDir(System.IO.Directory.Exists(Kit3ImportRules.DefaultRoot) ? System.IO.Directory.GetDirectories(Kit3ImportRules.DefaultRoot) : new string[0], pack);
            return Kit3ImportRules.RemasterOr(dir != null ? System.IO.Path.GetFileName(dir) : null, name, true) != null;
        }

        /// <summary>Pieces replaced by an approved high-res remaster (owner, 2026-11-29: frame_circle first).</summary>
        private static readonly System.Collections.Generic.HashSet<string> Remastered = new System.Collections.Generic.HashSet<string> { "05_panels/frame_circle" };

        private bool _v3;
        [SetUp] public void SetUp() { _v3 = KitTheme.V3; KitTheme.V3 = true; KitArt.ClearCache(); }
        [TearDown] public void TearDown() { KitTheme.V3 = _v3; KitArt.ClearCache(); }

        [Test]
        public void EveryPiece_LoadsWithItsBorder_AndImportSettings()
        {
            Assert.That(Kit3Art.Pieces.Select(p => p.Id), Is.Unique);
            Assert.That(Kit3Art.Pieces.Length, Is.EqualTo(301), "6 packs, minus the 9 skipped composites / broken crops");
            foreach (var p in Kit3Art.Pieces)
            {
                var s = Kit3Art.Get(p.Id);
                Assert.That(s, Is.Not.Null, p.Id);
                var ti = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Resources/" + Kit3Art.Folder + p.Id + ".png");
                ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                // an approved remaster (Kit3ImportRules.RemasterOr) may differ in size: same shape, borders and scale follow the file
                if (Remastered.Contains(p.Id) || HasRemaster(p.Id))
                    Assert.That(w / (float)h, Is.EqualTo(p.RefSize.x / p.RefSize.y).Within(25).Percent, p.Id + ": a remaster / cleanup keeps the shape (a removed glow fringe may change it a little)");
                else Assert.That(new Vector2(w, h), Is.EqualTo(p.RefSize), p.Id + ": the file the border was measured on");
                var expect = p.Mode == Kit3Mode.Whole ? Vector4.zero : p.BorderFor(w, h);
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                Assert.That(settings.spriteBorder, Is.EqualTo(expect), p.Id);
                Assert.That(settings.spriteMeshType, Is.EqualTo(SpriteMeshType.FullRect), p.Id);
                bool small = Kit3ImportRules.IsSmall(p.Id);
                Assert.That(ti.mipmapEnabled, Is.EqualTo(small), p.Id + ": small pieces are mip-mapped");
                if (p.Mode != Kit3Mode.Whole)
                {
                    var b = s.border;
                    Assert.That(b.x + b.z, Is.LessThan(s.rect.width), p.Id);
                    Assert.That(b.y + b.w, Is.LessThan(s.rect.height), p.Id);
                }
            }
        }

        [Test]
        public void Borders_ScaleWithTheFile_ForHighResReplacements()
        {
            var p = Kit3Art.Piece(Kit3Art.Panels + "frame_plain");
            var b2 = p.BorderFor(p.RefSize.x * 2, p.RefSize.y * 2);
            Assert.That(b2, Is.EqualTo(p.Border * 2));
            Assert.That(p.ScaleFor(p.RefSize.x * 2), Is.EqualTo(p.Scale * 2).Within(1e-4f));
            Assert.That(Kit3Art.Multiplier(p, p.RefSize * 2, new Vector2(1000, 600)), Is.EqualTo(2 * Kit3Art.Multiplier(p, p.RefSize, new Vector2(1000, 600))).Within(1e-3f),
                "a 2x file draws at the same board size");
            Assert.That(Kit3ImportRules.Border(p.Id, (int)p.RefSize.x * 2, (int)p.RefSize.y * 2), Is.EqualTo(p.Border * 2));
        }

        /// <summary>The stretchable pieces the shared layer uses, at the sizes it draws them (board px).</summary>
        private static readonly (string id, float w, float h)[] UseSizes =
        {
            ("05_panels/frame_plain", 1000, 600), ("05_panels/frame_plain", 1240, 307), ("05_panels/frame_plain", 262, 181),
            ("05_panels/modal_standard", 940, 520), ("05_panels/panel_hologram", 1000, 96), ("05_panels/panel_hologram", 181, 900),
            ("05_panels/panel_hologram", 952, 171), ("05_panels/frame_blue", 1000, 164), ("05_panels/frame_blue", 210, 69),
            ("05_panels/frame_blue", 112, 32), ("05_panels/frame_blue", 140, 44), ("05_panels/frame_octagonal", 236, 260),
            ("05_panels/frame_octagonal", 210, 217), ("05_panels/slot_purple", 240, 249), ("05_panels/slot_purple", 155, 155),
            ("02_shop/product_frame_gray", 160, 160), ("02_shop/product_frame_gold", 124, 124),
            ("06_controls/button_rect_gold_normal", 420, 100), ("06_controls/button_rect_gold_normal", 533, 208),
            ("06_controls/button_rect_blue_normal", 200, 90), ("06_controls/button_rect_blue_selected", 330, 104),
            ("06_controls/button_rect_gray_normal", 330, 84), ("06_controls/button_rect_red_pressed", 300, 100),
        };

        [Test]
        public void SlicedPieces_StretchCleanly_AtTheirUiSizes()
        {
            foreach (var (id, w, h) in UseSizes)
            {
                var p = Kit3Art.Piece(id);
                var s = Kit3Art.Get(id);
                Assert.That(p.Mode, Is.Not.EqualTo(Kit3Mode.Whole), id);
                float m = Kit3Art.Multiplier(p, s.rect.size, new Vector2(w, h));
                var b = s.border / m;
                // one multiplier for both axes (corners keep their shape) and the ends fit the rect, so Unity never squashes them
                Assert.That(b.x + b.z, Is.LessThanOrEqualTo(w + 0.01f), id + " " + w + "x" + h);
                Assert.That(b.y + b.w, Is.LessThanOrEqualTo(h + 0.01f), id + " " + w + "x" + h);
                if (p.Mode == Kit3Mode.FitHeight) Assert.That(s.rect.height / m, Is.LessThanOrEqualTo(h + 0.01f), id);
            }
        }

        [Test]
        public void V2Map_ResolvesToImportedPieces_AndTheSwitchFlipsIt()
        {
            foreach (var kv in Kit3Art.V2Map)
            {
                Assert.That(Kit3Art.Piece(kv.Value), Is.Not.Null, kv.Key + " → " + kv.Value);
                Assert.That(KitArt.Get(kv.Key), Is.SameAs(Kit3Art.Get(kv.Value)), kv.Key);
            }
            Assert.That(KitArt.Get("badge_red"), Is.SameAs(Kit3Art.Get(Kit3Art.Banners + "status_notification")), "the one red marker");
            KitTheme.V3 = false;
            KitArt.ClearCache();
            Assert.That(Kit3Art.IsV3(KitArt.Get("grid_panel")), Is.False, "v2 again");
            Assert.That(KitV2.V3Icon("back"), Is.Null);
        }

        [Test]
        public void SharedComponents_DrawModularControls_AndV3Frames()
        {
            // rollout A: buttons / toggles are the modular controls; frames and panels stay kit v3 (docs/design/ui-modular-controls.md)
            var host = new GameObject("Host", typeof(RectTransform));
            try
            {
                var t = host.transform;
                var theme = RSControls.Theme;
                // the help button is the owner's "?" disc (2026-11-30 icon set), drawn whole as an icon button
                var help = KitV2.HelpButton(t, null);
                Assert.That(help.name, Is.EqualTo("HelpButton"));
                Assert.That(help.GetComponentsInChildren<Image>(true).Any(i => i.sprite == KitArt.Get("icon_help")), Is.True, "the owner's help disc");
                foreach (var (b, color, name) in new[] { (KitV2.BackButton(t, null), RSColor.Blue, "BackButton"), (KitV2.CloseButton(t, null), RSColor.Red, "CloseButton") })
                {
                    Assert.That(b.name, Is.EqualTo(name));
                    Assert.That(b.GetComponent<RSButtonState>().view.skin, Is.SameAs(theme.Skin(color, RSShape.Round)), name);
                }
                foreach (KitButtonStyle st in System.Enum.GetValues(typeof(KitButtonStyle)))
                {
                    var b = KitV2.Button(t, st.ToString(), null, st);
                    Assert.That(b.name, Is.EqualTo("Button:" + st));
                    Assert.That(b.GetComponent<RSButtonState>().view.skin, Is.SameAs(theme.Skin(RSControls.ColorOf(st), RSShape.Rect)), st.ToString());
                    Assert.That(((Image)b.targetGraphic).material, Is.SameAs(theme.Skin(RSControls.ColorOf(st), RSShape.Rect).normalMaterial), "shared material");
                }
                Assert.That(Kit3Art.IsV3(KitV2.Panel(t).parent.GetComponent<Image>().sprite), Is.True, "panel");
                Assert.That(Kit3Art.IsV3(KitV2.SectionHeader(t, "S").GetComponent<Image>().sprite), Is.True, "section header");
                Assert.That(KitV2.Badge((RectTransform)t).Find("Red").GetComponent<Image>().color, Is.EqualTo(KitV2.BadgeRedFill), "badge: the flat red dot (owner, 2026-12-01)");
                var tog = KitV2.Toggle(t, "Music", false, null);
                Assert.That(tog.name, Is.EqualTo("Toggle:Music"));
                Assert.That(tog.Toggle.isOn, Is.False);
                tog.Toggle.isOn = true;
                Assert.That(tog.Toggle.isOn, Is.True);
                var cb = KitV2.Checkbox(t, "Skip", true, null);
                Assert.That(cb.Toggle.isOn, Is.True);
                Assert.That(cb.box.skin, Is.SameAs(theme.Skin(RSColor.Blue, RSShape.Rect)), "on = the blue box");
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void Isolate_DropsNeighbourBits_KeepsTheArtAndItsCloseParts()
        {
            const int w = 40, h = 30;
            var px = new Color32[w * h];
            void Fill(int x0, int y0, int x1, int y1) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[y * w + x] = new Color32(255, 255, 255, 255); }
            Fill(5, 5, 34, 14);   // the piece: an L (its box is 5..34 x 5..24)
            Fill(5, 15, 14, 24);
            Fill(0, 10, 1, 20);   // a neighbour's edge left of it (outside its box)
            Fill(20, 20, 21, 20); // a crumb in its box but 6 px off the art
            Fill(16, 22, 16, 22); // a speck 2 px off the art: part of the outline, kept
            var mask = Kit3ImportRules.IsolateMask(px, w, h);
            Assert.That(mask, Is.Not.Null);
            Assert.That(mask[15 * w + 0], Is.True, "neighbour edge dropped");
            Assert.That(mask[20 * w + 20], Is.True, "crumb dropped");
            Assert.That(mask[22 * w + 16], Is.False, "close speck kept");
            Assert.That(mask[10 * w + 15], Is.False, "the piece kept");
        }
    }
}
