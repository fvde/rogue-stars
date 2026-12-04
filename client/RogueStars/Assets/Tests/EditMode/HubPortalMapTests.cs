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
    public sealed class HubPortalMapTests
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



    }
}
