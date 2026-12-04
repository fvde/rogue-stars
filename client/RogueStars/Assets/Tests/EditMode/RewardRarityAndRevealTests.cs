using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Owner review 2026-12-02 (c): reward tiles stay centred in any layout, resource rarities, the Monthly Pass card, the event pass page.</summary>
    public sealed class RewardRarityAndRevealTests
    {
        private AppFixture _f;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private ContentDb C => _f.Service.Content;


        [Test]
        public void EveryResource_HasARarity_AwakenCoresMythic_PullCurrenciesLegendary()
        {
            Assert.That(C.CurrencyRarity(ProgressionCurrencies.PartAwakenCores), Is.EqualTo(Rarity.Mythic));
            foreach (var pull in new[] { Currencies.AlienTokens, Currencies.BlueprintTokens, Currencies.PartTokens, Currencies.HeroTickets, Currencies.MountTickets })
                Assert.That(C.CurrencyRarity(pull), Is.EqualTo(Rarity.Legendary), pull);
            foreach (var id in typeof(Currencies).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetValue(null)))
                Assert.That(ContentDb.CurrencyRarities.ContainsKey(id), Is.True, id + " has a rarity");
            Assert.That(PullReveal.TierOf(Reward.Cur(ProgressionCurrencies.PartAwakenCores, 1), C), Is.EqualTo(Rarity.Mythic), "its tile's frame");
        }


        [Test]
        public void ThePullRevealOverlay_IsNeverPressedLikeAButton()
        {
            var modal = PullReveal.Show(_f.App.ModalLayer, new System.Collections.Generic.List<RevealItem>(), new RevealOptions { Name = "PressProbe", Skip = true });
            var root = _f.App.ModalLayer.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Modal:PressProbe");
            Assert.That(UiPress.Target(root.gameObject), Is.Null, "holding on the overlay does not shrink it (owner 2026-12-02)");
            Assert.That(UiPress.Target(Ui.Button(_f.App.Root, "Go", () => { }).gameObject), Is.Not.Null, "a real button still presses");
        }

    }
}
