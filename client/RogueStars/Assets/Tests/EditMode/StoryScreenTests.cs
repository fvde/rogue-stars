using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The crash story (owner, 2026-12-01): six scenes told with moving pieces only (no bubbles, no text in the scene), a faint
    /// ring that empties per scene, a tap jumps to the next scene, Skip leaves, the end swaps the ring for a replay button.
    /// </summary>
    public sealed class StoryScreenTests
    {
        private AppFixture _f;

        [SetUp] public void SetUp() { _f = new AppFixture(); PlayerPrefs.DeleteKey(StoryScreen.SeenKey); }
        [TearDown] public void TearDown() { PlayerPrefs.DeleteKey(StoryScreen.SeenKey); _f.Dispose(); }

        private StoryScreen Open()
        {
            _f.App.Router.Push(new StoryScreen());
            var s = (StoryScreen)_f.App.Router.Current;
            Canvas.ForceUpdateCanvases();
            s.Frame(0.016f); // sizes the stage, builds the controls, starts scene 1
            return s;
        }

        private static T Named<T>(Transform root, string name) where T : Component =>
            root.GetComponentsInChildren<T>(true).FirstOrDefault(c => c.name == name);

        [Test]
        public void EveryArtPieceIsImported()
        {
            foreach (var art in new[] { "pod_relaxed", "pod_warning", "pod_spin", "pod_reentry", "pod_crash", "worm_no_arms", "ground", "portal",
                         "asteroid", "bird", "juice", "nut_bolt", "canopy", "smoke", "explosion", "meteor" })
                Assert.That(ArtCatalog.Load(StoryScreen.ArtPath + art), Is.Not.Null, art);
        }

        [Test]
        public void ScenesPlayInOrder_TheRingEmpties_TapSkipsAhead_TheEndOffersReplay()
        {
            var s = Open();
            Assert.That(s.Scene, Is.EqualTo(0));
            var ring = Named<Image>(s.Root, "Ring");
            Assert.That(ring.fillAmount, Is.EqualTo(1).Within(0.02f));
            s.Step(StoryScreen.Durations[0] / 2);
            Assert.That(ring.fillAmount, Is.EqualTo(0.5f).Within(0.05f), "the ring empties as the scene plays");
            Assert.That(s.Root.GetComponentsInChildren<TMPro.TMP_Text>(true).All(t => t.transform.IsChildOf(Named<RectTransform>(s.Root, "Controls"))), Is.True,
                "no text in the scene: no bubbles, no captions");
            s.Step(StoryScreen.Durations[0]);
            Assert.That(s.Scene, Is.EqualTo(1), "the next scene when the time is up");
            s.Tap();
            Assert.That(s.Scene, Is.EqualTo(2), "a tap goes on at once");
            for (int i = 0; i < 20 && !s.Ended; i++) s.Step(1f);
            Assert.That(s.Ended, Is.True);
            Assert.That(Named<RectTransform>(s.Root, "Timer").gameObject.activeSelf, Is.False, "the ring gives way to replay");
            Assert.That(Named<Button>(s.Root, "Replay").gameObject.activeSelf, Is.True);
            s.Replay();
            Assert.That(s.Scene, Is.EqualTo(0));
            Assert.That(s.Ended, Is.False);
        }

        [Test]
        public void SettingsAlwaysOffersTheStory()
        {
            _f.App.Router.Push(new SettingsScreen());
            var b = Named<Button>(_f.App.Router.Current.Root, "WatchStory");
            Assert.That(b, Is.Not.Null, "Settings has the story button (outside the hidden animation card)");
            Assert.That(b.gameObject.activeInHierarchy, Is.True);
            b.onClick.Invoke();
            Assert.That(_f.App.Router.Current, Is.InstanceOf<StoryScreen>());
        }

        [Test]
        public void Settings_OffersEveryUnlockedStory_AndNoLockedOne()
        {
            var st = _f.Service.State;
            st.Onboarding.Unlocked[Features.Parts] = 1;
            st.Onboarding.Unlocked[Features.Aliens] = 1;
            st.Onboarding.Unlocked.Remove(Features.WormLevel);
            st.Flags.Remove(Features.DevUnlockAllFlag);
            _f.App.Router.Push(new SettingsScreen());
            var root = _f.App.Router.Current.Root;
            Assert.That(Named<Button>(root, "WatchStory:" + StoryKind.Parts), Is.Not.Null);
            Assert.That(Named<Button>(root, "WatchStory:" + StoryKind.Aliens), Is.Not.Null);
            Assert.That(Named<Button>(root, "WatchStory:" + StoryKind.Biomass), Is.Null, "Worm Levels are still locked");
            Named<Button>(root, "WatchStory:" + StoryKind.Aliens).onClick.Invoke();
            Assert.That(((StoryScreen)_f.App.Router.Current).Kind, Is.EqualTo(StoryKind.Aliens));
        }

        [Test]
        public void PartsDiscovery_EndsOnTheTitleAndGetParts_WhichClaimsTheUnlockAndOpensThePartPulls()
        {
            foreach (var art in new[] { "worm_spat", "worm_bonk", "worm_amazed", "closeup", "worm_arm_l", "worm_arm_r", "dust", "impact", "dizzy_stars",
                         "speed_streaks", "bounce_arcs", "sparkles", "air_puff", "wobble_arcs" })
                Assert.That(ArtCatalog.Load(StoryScreen.PartsArtPath + art), Is.Not.Null, art);
            var st = _f.Service.State;
            st.Onboarding.Unlocked[RogueStars.Rules.Systems.Features.Parts] = _f.Service.NowMs;
            _f.App.Router.Push(new StoryScreen(StoryKind.Parts, new System.Collections.Generic.List<string> { RogueStars.Rules.Systems.Features.Parts }));
            var s = (StoryScreen)_f.App.Router.Current;
            Canvas.ForceUpdateCanvases();
            s.Frame(0.016f);
            Assert.That(s.Scenes, Is.EqualTo(3));
            Named<Button>(s.Root, "Skip").onClick.Invoke();
            Assert.That(s.Ended, Is.True, "Skip jumps to the closing panel (the button is the way on)");
            Assert.That(s.Scene, Is.EqualTo(2));
            s.Step(1.5f);
            Assert.That(Named<TMPro.TMP_Text>(s.Root, "PartsTitle").text, Is.EqualTo(StoryScreen.PartsTitle));
            Assert.That(s.ActionButton, Is.Not.Null);
            Assert.That(s.ActionButton.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo(StoryScreen.PartsAction));
            s.ActionButton.onClick.Invoke();
            Assert.That(_f.Service.State.Onboarding.Celebrated, Does.Contain(RogueStars.Rules.Systems.Features.Parts), "the unlock is claimed");
            var shop = _f.App.Router.Current as ShopScreen;
            Assert.That(shop, Is.Not.Null, "straight to the Shop");
            Assert.That(shop.AutoFreePull, Is.True, "which starts the free 10× part pull");
        }

        [Test]
        public void BiomassStory_EndsOnFeedWorm_WhichClaimsWormLevelsAndOpensTheWorm()
        {
            foreach (var art in new[] { "kitchen", "divine_sky", "fridge_closed", "fridge_open", "worm_sleepy", "worm_god" })
                Assert.That(ArtCatalog.Load(StoryScreen.BiomassArtPath + art), Is.Not.Null, art);
            _f.Service.State.Onboarding.Unlocked[RogueStars.Rules.Systems.Features.WormLevel] = _f.Service.NowMs;
            _f.App.Router.Push(new StoryScreen(StoryKind.Biomass, new System.Collections.Generic.List<string> { RogueStars.Rules.Systems.Features.WormLevel }));
            var s = (StoryScreen)_f.App.Router.Current;
            Canvas.ForceUpdateCanvases();
            s.Frame(0.016f);
            Assert.That(s.Scenes, Is.EqualTo(3));
            for (int i = 0; i < 30 && !s.Ended; i++) s.Step(0.5f);
            s.Step(1.5f);
            Assert.That(Named<TMPro.TMP_Text>(s.Root, "PartsTitle").text, Is.EqualTo(StoryScreen.BiomassTitle));
            Assert.That(s.ActionButton.GetComponentInChildren<TMPro.TMP_Text>().text, Is.EqualTo(StoryScreen.BiomassAction));
            s.ActionButton.onClick.Invoke();
            Assert.That(_f.Service.State.Onboarding.Celebrated, Does.Contain(RogueStars.Rules.Systems.Features.WormLevel));
            Assert.That(_f.App.Router.Current, Is.InstanceOf<WormScreen>(), "Feed Worm opens the worm");
            Assert.That(((WormScreen)_f.App.Router.Current).CurrentTab, Is.EqualTo(WormScreen.WormTab.Levels), "on its Levels tab");
        }

        [Test]
        public void SkipLeaves_AndTheStoryCountsAsSeen()
        {
            var s = Open();
            Assert.That(StoryScreen.Seen, Is.False);
            Named<Button>(s.Root, "Skip").onClick.Invoke();
            Assert.That(_f.App.Router.Current, Is.Not.SameAs(s));
            Assert.That(StoryScreen.Seen, Is.True);
        }
    }
}
