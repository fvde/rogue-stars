using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Core;
using UnityEditor;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// UI kit v2 batch 1 (2026-11-28): every approved kit piece is picked into <c>Resources/Art/Ui/Kit/&lt;id&gt;</c>, loads as a
    /// sprite by id, carries the doc's 9-slice border (fixed pieces none), and the kit helpers pick the coloured sprites up.
    /// </summary>
    public sealed class KitArtImportTests
    {
        // these check the kit v2 files themselves: KitArt.Get by v2 id without the kit v3 map (Kit3ArtTests covers v3)
        private bool _v3;
        [SetUp] public void SetUp() { _v3 = KitTheme.V3; KitTheme.V3 = false; KitArt.ClearCache(); }
        [TearDown] public void TearDown() { KitTheme.V3 = _v3; KitArt.ClearCache(); }

        private static string PicksPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../tools/art/slice-picks.json"));

        [Test]
        public void PicksFile_RoutesEveryKitId_ToTheKitFolder()
        {
            var plan = ArtImportRules.PlanSlice("/assets", ArtImportRules.ReadPicks(File.ReadAllText(PicksPath)));
            plan.AddRange(IconsImportRules.Plan("/incoming")); // the owner's four icons: power_icon, icon_power and the quick-band shortcuts
            Assert.That(plan.Select(i => i.Dest), Is.Unique);
            foreach (var id in KitImportRules.All)
            {
                var item = plan.Find(i => i.Dest == "Art/Ui/Kit/" + id + ".png");
                Assert.That(item, Is.Not.Null, id);
                Assert.That(item.Trim, Is.EqualTo(KitImportRules.IsTrimmed(id)), id + ": pieces and the normalised bar icons stay full-frame, reused game icons are trimmed");
            }
            Assert.That(plan.Any(i => i.Dest == "Art/Ui/Kit/copy_diamond.png"), Is.False, "tiles show the copies as xN");
            // 44 pieces (+ feature_band, hud_pill), 6 icons (the cog, power_icon, icon_growth_fund, the three quick-band shortcuts), 15 normalised bar icons
            // (icon_stamina: the approved blue bolt; icon_power), 5 kit bits (4 slot glyphs, pip_lock), map_node_next
            Assert.That(KitImportRules.All.Count(), Is.EqualTo(44 + 6 + 17 + 5 + 1)); // +icon_atk, icon_def (2026-11-30 icon set)
            var stamina = plan.Find(i => i.Dest == "Art/Ui/Kit/" + KitArt.StaminaIcon + ".png");
            Assert.That(stamina.Source, Does.EndWith("bar-icons2/icon_stamina/N_s9200.png"), "the 2026-11-30 currency set: the blue bolt");
        }

        [Test]
        public void HeroArtBatch_RoutesSkinsLoadingAndKitIcons()
        {
            var plan = ArtImportRules.PlanSlice("/assets", ArtImportRules.ReadPicks(File.ReadAllText(PicksPath)));
            ArtImportItem At(string dest) => plan.Find(i => i.Dest == dest);
            foreach (var h in RogueStars.Rules.Content.ContentDb.Default.HeroConfig.Defs.Keys)
            {
                var skin = At("Art/Hero/Skins/" + h + ".png");
                Assert.That(skin, Is.Not.Null, h);
                Assert.That(skin.Trim, Is.False, h + ": the base worm's 512 canvas (pivot and bounds line up)");
            }
            Assert.That(At("Art/Hero/hero_worm.png"), Is.Null, "the old un-animated worm is gone (owner 2026-12-04): the base worm is the rig's still, worm_still.png");
            foreach (var id in new[] { "loading_bg", "keyart_battle_landscape", "keyart_battle_portrait" })
                Assert.That(At("Art/Ui/Loading/" + id + ".png").Trim, Is.False, id + ": full frame");
            Assert.That(At("Art/Ui/Kit/power_icon.png"), Is.Null, "THE power icon comes from the owner's four icons (IconsImportRules), not a pick");
            var power = IconsImportRules.Plan("/incoming").FindAll(i => i.Source == "/incoming/icon_power.png");
            Assert.That(power.ConvertAll(i => i.Dest + (i.BarIcon ? " bar" : i.Trim ? " trim" : "")), Is.EquivalentTo(new[] { "Art/Ui/Kit/power_icon.png trim", "Art/Ui/Kit/icon_power.png bar" }));
            Assert.That(KitArt.Get("power_icon"), Is.Not.Null);
            Assert.That(KitArt.Get("icon_growth_fund"), Is.Not.Null);
            Assert.That(KitArt.Get("map_node_next"), Is.Not.Null);
            Assert.That(RogueStars.Client.App.LoadingArt.Get(RogueStars.Client.App.LoadingArt.BackgroundId), Is.Not.Null, "loading_bg");
        }

        [Test]
        public void BoltOreBatch_RoutesUnderTheGameIds()
        {
            var plan = ArtImportRules.PlanSlice("/assets", ArtImportRules.ReadPicks(File.ReadAllText(PicksPath)));
            ArtImportItem At(string dest) => plan.Find(i => i.Dest == dest);
            Assert.That(At("Art/Summon/Icons/stamina.png").Source, Does.EndWith("currencies2/stamina/chatgpt.png"), "the 2026-11-30 currency set");
            Assert.That(At("Art/Summon/Icons/ore.png").Source, Does.EndWith("currencies2/ore/chatgpt.png"));
            Assert.That(At("Art/Summon/Icons/stamina.png").Trim && At("Art/Summon/Icons/ore.png").Trim, Is.True, "trimmed like the currencies");
            Assert.That(At("Art/Slice/Mounts/mount_rift_racer.png").Source, Does.EndWith("mounts-redo/mount_rift_racer/S_s10612.png"));
            Assert.That(At("Art/Skills/combo_opening.png").Source, Does.EndWith("skills-v4/combo_opening/chatgpt.png"), "Opening Flurry: the v4 icon");
            Assert.That(ArtImportRules.BaseCategory("skills-v3-redo5"), Is.EqualTo("skills-v3-redo"));
            Assert.That(At("Art/Ui/Kit/slot_glyph_arm.png").Source, Does.EndWith("ui-kit-icons3/slot_glyph_arm/chatgpt.png"), "the arm glyph from the 2026-11-30 icon set");
            Assert.That(plan.Any(i => i.Dest.EndsWith("/stamina_bolt_core.png") || i.Dest.EndsWith("/ore_lump.png") || i.Dest.EndsWith("/combo_opening_ribbon.png")), Is.False);
            foreach (var id in new[] { "stamina", "ore" }) Assert.That(UiKitArt(id), Is.Not.Null, id + " currency art loads");
        }

        private static Sprite UiKitArt(string summonIcon) => ArtCatalog.Load(RogueStars.Client.World.SummonArt.IconFolder + "/" + summonIcon);

        [Test]
        public void SlotGlyphs_AreTheKitArt_ArmStaysDrawn_LockIsPipLock()
        {
            foreach (var k in new[] { RogueStars.Rules.Content.PartKind.Head, RogueStars.Rules.Content.PartKind.Body, RogueStars.Rules.Content.PartKind.Legs, RogueStars.Rules.Content.PartKind.Tail })
                Assert.That(KitArt.Get(RogueStars.Client.World.PartArt.SlotGlyphId(k)), Is.Not.Null, k + " glyph art");
            Assert.That(KitArt.Get(RogueStars.Client.World.PartArt.SlotGlyphId(RogueStars.Rules.Content.PartKind.Arm)), Is.Not.Null, "the arm glyph is imported now (2026-11-30)");
            foreach (RogueStars.Rules.Content.PartKind k in System.Enum.GetValues(typeof(RogueStars.Rules.Content.PartKind)))
                Assert.That(RogueStars.Client.World.PartArt.SlotGlyph(k), Is.Not.Null, k + ": whitened art, else drawn");
            // the whitening: navy body → white, the white detail lines → navy, alpha kept
            var body = KitArt.WhitePixel(new Color32(0x14, 0x2C, 0x4C, 200));
            Assert.That(body.r == 255 && body.g == 255 && body.b == 255 && body.a == 200, Is.True, body.ToString());
            var line = KitArt.WhitePixel(new Color32(255, 255, 255, 255));
            Assert.That(line.r < 60 && line.b < 80, Is.True, line.ToString());
            Assert.That(KitV2.LockSprite(), Is.SameAs(KitArt.Get(KitV2.LockId)).And.Not.Null, "THE lock glyph: pip_lock");
            var go = new GameObject("KitHost", typeof(RectTransform));
            try
            {
                var strip = KitV2.PipStrip(go.transform, 0, 0, new System.Collections.Generic.List<Color?>(), 1);
                Assert.That(strip.Find("Lock").GetComponent<UnityEngine.UI.Image>().sprite, Is.SameAs(KitV2.LockSprite()), "locked pips show the padlock");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void BarIcons_ImportWhole_OnTheirSharedCanvas()
        {
            var plan = ArtImportRules.PlanSlice("/assets", ArtImportRules.ReadPicks(File.ReadAllText(PicksPath)));
            plan.AddRange(IconsImportRules.Plan("/incoming")); // icon_power: the owner's power icon under the bar-icon rule
            foreach (var id in KitImportRules.BarIcons)
            {
                var item = plan.Find(i => i.Dest == "Art/Ui/Kit/" + id + ".png");
                Assert.That(item, Is.Not.Null, id);
                Assert.That(item.Trim, Is.False, id + ": never trimmed (the centring by visual mass is in the canvas)");
                if (id == "icon_power") Assert.That(item.BarIcon && item.Source == "/incoming/icon_power.png", Is.True, id);
                else Assert.That(item.Source, Does.EndWith("bar-icons/" + id + "/N_s9100.png").Or.EndWith("bar-icons2/" + id + "/N_s9200.png"), id + ": the normalised set (bar-icons2 = the 2026-11-30 currencies)");
                var s = KitArt.Get(id);
                Assert.That(s, Is.Not.Null, id);
                Assert.That(s.rect.width, Is.EqualTo(128).And.EqualTo(s.rect.height), id + ": the shared 128 px canvas");
                Assert.That(KitArt.IsBarIcon(s), Is.True, id + " is in the client's normalised set");
            }
        }

        [Test]
        public void EveryKitId_LoadsAsSprite_NineSlicesHaveBorders()
        {
            foreach (var id in KitImportRules.All)
            {
                var s = KitArt.Get(id);
                Assert.That(s, Is.Not.Null, id + " loads from Resources/" + KitArt.Folder);
                var b = s.border;
                if (KitImportRules.NineSlice.TryGetValue(id, out var spec))
                {
                    Assert.That(b.x > 0 && b.y > 0 && b.z > 0 && b.w > 0, Is.True, id + " has a 9-slice border, got " + b);
                    Assert.That(b.x, Is.EqualTo(Mathf.Round(spec.border * s.rect.width / spec.w)), id + " border scaled to the file's width");
                    // a pill's border may take its full height (timer_chip: 40 px, border 20)
                    Assert.That(b.x + b.z, Is.LessThanOrEqualTo(s.rect.width), id);
                    Assert.That(b.y + b.w, Is.LessThanOrEqualTo(s.rect.height), id);
                }
                else Assert.That(b, Is.EqualTo(Vector4.zero), id + " is a fixed piece");
            }
        }

        [Test]
        public void KitTextures_ImportAsUiSprites()
        {
            foreach (var id in KitImportRules.All)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Resources/Art/Ui/Kit/" + id + ".png");
                Assert.That(ti, Is.Not.Null, id);
                Assert.That(ti.textureType, Is.EqualTo(TextureImporterType.Sprite), id);
                bool icon = KitImportRules.IsIcon(id); // small icons are mip-mapped (no aliasing specks at phone size)
                Assert.That(ti.mipmapEnabled, Is.EqualTo(icon), id);
                Assert.That(ti.filterMode, Is.EqualTo(icon ? FilterMode.Trilinear : FilterMode.Bilinear), id);
                Assert.That(ti.textureCompression, Is.EqualTo(TextureImporterCompression.CompressedHQ), id);
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                Assert.That(settings.spriteMeshType, Is.EqualTo(SpriteMeshType.FullRect), id);
            }
        }

        [Test]
        public void SmallIcons_AreMipMapped_FramesAndBackdropsAreNot()
        {
            foreach (var folder in new[] { "Skills", "Status", "Hub/Icons", "Run/Icons" })
            {
                var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Resources/Art/" + folder });
                Assert.That(guids, Is.Not.Empty, folder);
                var path = AssetDatabase.GUIDToAssetPath(guids[0]);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(ti.mipmapEnabled, Is.True, path);
                Assert.That(ti.filterMode, Is.EqualTo(FilterMode.Trilinear), path);
            }
            var frame = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Resources/Art/Ui/Kit/topbar.png");
            Assert.That(frame.mipmapEnabled, Is.False);
        }

        [Test]
        public void KitHelpers_UseTheV2Sprites()
        {
            Assert.That(KitV2.PipGemId(PartTileView.GemColor(1)), Is.EqualTo("pip_gem_blue"));
            Assert.That(KitV2.PipGemId(PartTileView.GemColor(2)), Is.EqualTo("pip_gem_purple"));
            Assert.That(KitV2.PipGemId(PartTileView.GemColor(3)), Is.EqualTo("pip_gem_gold"));
            Assert.That(KitV2.PipGemId(Color.green), Is.Null, "other colours stay code-drawn and tinted");
            Assert.That(KitV2.CurrencyIcon(Currencies.Stamina), Is.SameAs(KitV2.StaminaIcon()).And.Not.Null);
            Assert.That(KitV2.CurrencyIcon(Currencies.Diamonds), Is.SameAs(KitArt.Get("icon_diamond")));
            Assert.That(KitV2.CurrencyIcon(Currencies.Ore), Is.SameAs(KitArt.Get("icon_ore")));

            var go = new GameObject("KitHost", typeof(RectTransform));
            try
            {
                var dot = Kit.NotifyDot(go.transform);
                var img = dot.GetComponent<UnityEngine.UI.Image>();
                // the flat red dot with a thin dark rim (owner, 2026-12-01: the shaded badge art read as noise at this size)
                Assert.That(img.color, Is.EqualTo(KitV2.Ink), "the rim");
                Assert.That(dot.Find("Red").GetComponent<UnityEngine.UI.Image>().color, Is.EqualTo(KitV2.BadgeRedFill));
                var chip = ResourcePill.Build(go.transform, null, Currencies.Diamonds).Find("ChipBg:" + Currencies.Diamonds);
                Assert.That(chip.GetComponent<UnityEngine.UI.Image>().sprite, Is.SameAs(KitArt.Get("currency_pill")));
                Assert.That(chip.GetComponent<UnityEngine.UI.Image>().type, Is.EqualTo(UnityEngine.UI.Image.Type.Sliced));
                var strip = KitV2.PipStrip(go.transform, 0, 0, new System.Collections.Generic.List<Color?> { PartTileView.GemColor(3) }, 2);
                var gem = strip.Find("Gem").GetComponent<UnityEngine.UI.Image>();
                Assert.That(gem.sprite, Is.SameAs(KitArt.Get("pip_gem_gold")));
                Assert.That(gem.color, Is.EqualTo(Color.white));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
