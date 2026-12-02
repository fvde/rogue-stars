using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Editor;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Home batch B (owner review 2026-11-29 + mockup 3): the quick band Portal Map · Gather · Dark Side (Chapter merged into the
    /// portal map, Patrol renamed Gather), the chapter rewards on the portal map, the level title on banner_planet, the season tier
    /// as a rank badge, the mascot's tip in speech_worm, the calm rails, the centred home, the owner's power and shortcut icons.
    /// </summary>
    public sealed class HomeBatchBTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() { KitArt.ClearCache(); _f = new AppFixture(); }
        [TearDown] public void TearDown() => _f.Dispose();

        private HubScreen Hub()
        {
            _f.App.Router.Reset(new HubScreen());
            var hub = (HubScreen)_f.App.Router.Current;
            hub.Rebuild();
            return hub;
        }

        private static T Named<T>(Transform root, string name) where T : Component =>
            root.GetComponentsInChildren<T>(true).FirstOrDefault(c => c.name == name);

        private void MidGame()
        {
            S.Counters[Requirements.MainLevelCounter] = 54;
            S.Run.MainArchive = new ProgressArchive { Full = 54 };
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
        }

        [Test]
        public void QuickBand_PortalMap_Gather_DarkSide_TheOwnersIcons_NoChapter()
        {
            MidGame();
            var root = Hub().Root;
            var slots = root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Feature:")).Select(b => b.name).ToArray();
            Assert.That(slots, Is.EqualTo(new[] { "Feature:map", "Feature:gather", "Feature:patrol" }));
            var labels = root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Feature:"))
                .Select(b => b.GetComponentsInChildren<TMP_Text>(true).First(t => t.text != "!").text).ToArray(); // "!" = the red badge
            Assert.That(labels, Is.EqualTo(new[] { "Portal Map", "Gather", "Patrol" }));
            Assert.That(root.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text == "Dark Side" || t.text == "Chapter"), Is.False, "no Dark Side shortcut for now (owner 2026-11-30), no Chapter");
            // Gather collects the City's stores right on the home (owner playtest 2026-12-02): no trip into the City
            root.GetComponentsInChildren<Button>(true).First(b => b.name == "Feature:gather").onClick.Invoke();
            Assert.That(_f.App.Router.Current, Is.InstanceOf<HubScreen>());
        }

        [Test]
        public void PortalMap_HoldsTheChapterRewards_CrateProgressAndTapSelectsTheChestLevel()
        {
            Assert.That(PortalsScreen.Chapter(C, 0), Is.EqualTo((1, 1, 10, 0)));
            Assert.That(PortalsScreen.Chapter(C, 54), Is.EqualTo((6, 51, 60, 4)));
            Assert.That(PortalsScreen.Chapter(C, 60), Is.EqualTo((7, 61, 70, 0)), "a cleared chapter moves on");
            MidGame();
            _f.App.Open("portals");
            var screen = (PortalsScreen)_f.App.Router.Current;
            var panel = Named<RectTransform>(screen.Root, "ChapterRewards");
            Assert.That(panel, Is.Not.Null);
            Assert.That(Named<TMP_Text>(panel, "ChapterTitle").text, Is.EqualTo("Chapter 6 rewards"));
            Assert.That(Named<TMP_Text>(panel, "ChapterChest").text, Does.StartWith("Chapter chest at level 60"));
            Assert.That(Named<Image>(panel, "Crate").sprite, Is.SameAs(Kit3Art.Get(PortalsScreen.ChestCrate(false, false))).And.Not.Null);
            Assert.That(panel.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text == "4 / 10 levels"), Is.True);
            panel.GetComponent<Button>().onClick.Invoke();
            Assert.That(((PortalsScreen)_f.App.Router.Current).SelectedLevel.Id, Is.EqualTo(C.MainLevel(60).Id), "the chest's level in the level card");
            // the milestone markers on the path carry their crate
            var marker = screen.Root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Marker");
            Assert.That(marker.GetComponentsInChildren<Image>(true).Any(i => i.name == "Crate" && i.sprite != null), Is.True);
            // the bonus chest a tier above the chapter chest (KitRarity looks)
            Assert.That(PortalsScreen.ChestCrate(true, true), Is.EqualTo(KitReveal.CrateId(3, true)));
            Assert.That(PortalsScreen.ChestCrate(false, false), Is.EqualTo(KitReveal.CrateId(2, false)));
        }

        [Test]
        public void Title_OnBannerPlanet_Centred_LongestUnderIt()
        {
            MidGame();
            var next = RunSystem.NextMainLevel(S, C);
            S.Run.LongestRolls.Add(new LevelRolls { LevelId = next.Id, Rolls = 21 });
            var root = Hub().Root;
            var banner = Named<Image>(root, "TitleBanner");
            Assert.That(banner.sprite, Is.SameAs(Kit3Art.Get(KitRun.Planet)).And.Not.Null);
            Assert.That(Named<TMP_Text>(banner.transform, "LevelTitle").text, Is.EqualTo(PortalsScreen.LevelTitle(next)));
            var rt = banner.rectTransform;
            Assert.That(rt.anchoredPosition.x + rt.sizeDelta.x / 2, Is.EqualTo(540).Within(0.5f));
            var longest = Named<TMP_Text>(root, "Longest").rectTransform;
            Assert.That(-longest.anchoredPosition.y, Is.GreaterThanOrEqualTo(-rt.anchoredPosition.y + rt.sizeDelta.y - 30), "under the banner");
        }

        [Test]
        public void SeasonBar_RankBadgeTier_GroupCentred()
        {
            Assert.That(HubScreen.SeasonRank(0, 30), Is.EqualTo("rank_bronze"));
            Assert.That(HubScreen.SeasonRank(12, 30), Is.EqualTo("rank_gold"));
            Assert.That(HubScreen.SeasonRank(30, 30), Is.EqualTo("rank_cosmic"));
            Assert.That(HubScreen.SeasonRank(5, 0), Is.EqualTo("rank_bronze"));
            MidGame();
            var root = Hub().Root;
            var tier = Named<Image>(root, "Tier");
            Assert.That(Kit3Art.PieceOf(tier.sprite)?.Id ?? tier.sprite.name, Does.Contain("rank_"));
            Assert.That(Named<TMP_Text>(tier.transform, "TierText").text, Is.EqualTo(ShopSystem.SeasonLevel(S, C).ToString()));
            // the bar and the badge over its left end are centred together on 540
            var bar = Named<RectTransform>(root, "SeasonBar");
            float left = bar.anchoredPosition.x + tier.rectTransform.anchoredPosition.x, right = bar.anchoredPosition.x + bar.sizeDelta.x;
            Assert.That((left + right) / 2, Is.EqualTo(540).Within(1.5f));
        }

        [Test]
        public void Guide_GoalIsTheMascotSpeechBubble_GoStillOpensTheScreen()
        {
            MidGame(); // the starter parts are still unequipped: "Equip your starter parts on the worm"
            var goal = Tutorial.Next(S, C, _f.Clock.NowMs);
            Assume.That(goal != null && goal.ScreenId != null && goal.ScreenId != "portals", "a guide goal with a screen");
            var root = Hub().Root;
            var card = Named<RectTransform>(root, "Goal");
            Assert.That(Named<Image>(card, "Art").sprite, Is.SameAs(Kit3Art.Get(Kit3Art.Panels + "speech_worm")));
            Assert.That(Named<TMP_Text>(card, "GoalText").color, Is.EqualTo(HubScreen.GoalInk), "dark text on the light bubble");
            Named<Button>(card, "GoalGo").onClick.Invoke();
            Assert.That(_f.App.Router.Current, Is.Not.InstanceOf<HubScreen>(), "Go opens the goal's screen");
        }

        [Test]
        public void Rails_EachButtonOnItsOwnCalmTile()
        {
            MidGame();
            var root = Hub().Root;
            foreach (var name in new[] { "LeftColumn", "RightColumn" })
            {
                var rail = Named<RectTransform>(root, name);
                // no shared panel behind the buttons (owner 2026-12-02): each button on its own calm tile
                Assert.That(rail.GetComponentsInChildren<Image>(true).Any(i => i.name == "RailBg"), Is.False, name);
                var tiles = rail.GetComponentsInChildren<Image>(true).Where(i => i.name == "Tile").ToList();
                Assert.That(tiles, Is.Not.Empty, name);
                foreach (var bg in tiles) Assert.That(bg.color, Is.EqualTo(KitV2.RailCalm));
            }
            // the rails mirror each other around 540
            var l = Named<RectTransform>(root, "LeftColumn");
            var r = Named<RectTransform>(root, "RightColumn");
            Assert.That(l.anchoredPosition.x + r.anchoredPosition.x + KitV2.RailWidth * r.localScale.x, Is.EqualTo(1080).Within(1f));
        }

        [Test]
        public void PowerIcon_IsTheOwnersArt_InTheTopBarAndAsBarIcon()
        {
            var power = KitArt.Get("power_icon");
            var bar = KitArt.Get("icon_power");
            Assert.That(power, Is.Not.Null);
            Assert.That(bar, Is.Not.Null);
            Assert.That(bar.rect.width, Is.EqualTo(IconsImportRules.Canvas), "the bar-icon canvas");
            Assert.That(KitV2.PowerGlyph(), Is.SameAs(bar));
            Hub();
            _f.App.Bar.Rebuild();
            var icon = _f.Canvas.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "PowerIcon");
            Assert.That(icon, Is.Not.Null);
            Assert.That(icon.sprite, Is.SameAs(power).Or.SameAs(bar), "next to the player name: the owner's art");
        }

        [Test]
        public void BarIconRule_CentresAndSizesOnThe128Canvas()
        {
            var src = new Texture2D(300, 200, TextureFormat.RGBA32, false);
            var px = new Color32[300 * 200];
            for (int y = 40; y < 120; y++)
                for (int x = 20; x < 100; x++) px[y * 300 + x] = new Color32(255, 200, 0, 255); // an off-centre square
            src.SetPixels32(px);
            src.Apply();
            var bytes = IconsImportRules.NormalizeBarIcon(src.EncodeToPNG());
            Object.DestroyImmediate(src);
            var tex = new Texture2D(2, 2);
            tex.LoadImage(bytes);
            Assert.That(tex.width, Is.EqualTo(128));
            var outPx = tex.GetPixels32();
            int x0 = 128, x1 = -1, y0 = 128, y1 = -1;
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                    if (outPx[y * 128 + x].a > 128) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
            Object.DestroyImmediate(tex);
            Assert.That((x0 + x1) / 2f, Is.EqualTo(63.5f).Within(1.5f));
            Assert.That((y0 + y1) / 2f, Is.EqualTo(63.5f).Within(1.5f));
            Assert.That(x1 - x0 + 1, Is.EqualTo(86).Within(3), "a compact shape at the optical target (80 % of 84 % of 128)");
        }
    }
}
