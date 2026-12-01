using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// GDD §16 unlock moments: every feature's art has a drawn fallback; its unlock moment is the banner with one sentence over
    /// the explanation panel with one button (no "?" replays: owner, 2026-12-01).
    /// </summary>
    public sealed class FeatureIntroTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private void Unlock(params string[] ids) { foreach (var id in ids) S.Onboarding.Unlocked[id] = _f.Service.NowMs; }

        private static Button Btn(Component root, string name) =>
            root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        private static TMP_Text Named(Component root, string name) =>
            root.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == name);

        [Test]
        public void EveryIntroArtKey_HasADrawnFallback()
        {
            foreach (var f in C.FeatureOrder)
            {
                Assert.That(IntroArt.HasFallback(f.Art), Is.True, f.Id + " art " + f.Art);
            }
            Assert.That(IntroArt.Hand(), Is.Not.Null);
        }

        /// <summary>The unlock moment is one banner with one sentence (owner, 2026-12-01): "Check it out" opens the feature, run content says "Got it".</summary>
        [Test]
        public void EveryFeature_UnlockMoment_IsOneBanner_WithOneButton()
        {
            foreach (var f in C.FeatureOrder)
            {
                Unlock(f.Id);
                var screen = new UnlockScreen(new List<string> { f.Id });
                _f.App.Router.Push(screen);
                Assert.That(Named(screen.Root, "UnlockLine").text, Is.EqualTo(f.BannerLine), f.Id);
                Assert.That(Named(screen.Root, "UnlockText").text, Is.EqualTo(f.Description), f.Id + ": the explanation panel under the banner");
                Assert.That(f.BannerLine, Does.StartWith("Unlocked "), f.Id);
                Assert.That(f.BannerLine, Does.Not.Contain("."), f.Id + ": one short sentence");
                Assert.That(screen.CanOpen, Is.EqualTo(!f.RunContent), f.Id + ": every feature outside the runs has a screen to open");
                Assert.That(screen.Action, Is.Not.Null, f.Id);
                Assert.That(screen.Action.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(screen.CanOpen ? "Check it out" : "Got it"), f.Id);
                _f.App.Router.Pop();
            }
            Assert.That(C.Feature(Features.RunTwoDice).BannerLine, Is.EqualTo("Unlocked a second dice"));
            Assert.That(C.Feature(Features.Heroes).BannerLine, Is.EqualTo("Unlocked Heroes"));
        }
    }
}
