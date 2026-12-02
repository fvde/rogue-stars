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
    public sealed class OwnerReview1202cTests
    {
        private AppFixture _f;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private ContentDb C => _f.Service.Content;

        [Test]
        public void ARewardTile_StretchedByALayout_KeepsIconFrameAndAmountTogetherInItsMiddle()
        {
            // what a row forcing its children's height did on the event pages: the slot's rect becomes 104 × 160
            var tile = RewardTiles.Tile(_f.App.ModalLayer, Reward.Cur(Currencies.HeroTickets, 5), C, 104);
            tile.sizeDelta = new Vector2(104, 160);
            Canvas.ForceUpdateCanvases();
            Vector3 Centre(RectTransform rt) => rt.TransformPoint(rt.rect.center);
            foreach (var part in new[] { "Tile", "Icon" })
            {
                var rt = (RectTransform)tile.Find(part);
                Assert.That(Vector3.Distance(Centre(rt), Centre(tile)), Is.LessThan(0.5f), part + " centred");
                Assert.That(rt.rect.height, Is.EqualTo(part == "Tile" ? 104 : 104 * 0.64f).Within(0.5f), part + " keeps its size");
            }
            var amount = (RectTransform)tile.Find("Amount");
            var frame = (RectTransform)tile.Find("Tile");
            float lo = frame.TransformPoint(frame.rect.min).y, hi = frame.TransformPoint(frame.rect.max).y, y = Centre(amount).y;
            Assert.That(y, Is.InRange(lo, hi), "the amount sits on the frame, not below it");
        }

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
        public void MonthlyPass_TheTicketSitsBesideTheTitle_ThePerksSpanTheCard()
        {
            _f.Service.State.Onboarding.Unlocked[Features.Parts] = _f.Service.NowMs;
            _f.App.Open("passes");
            var card = _f.App.Router.Current.Root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "PassCard:" + C.Shop.MonthlyPassProductId);
            var top = card.Find("Middle");
            Assert.That(top.Find("Left/Head/CardTitle"), Is.Not.Null, "the title in the top row");
            Assert.That(top.Find("Ticket"), Is.Not.Null, "the ticket in the top row, beside the title");
            Assert.That(card.Find("Perks"), Is.Not.Null, "the perks directly on the card: its whole width");
        }

        [Test]
        public void ThePullRevealOverlay_IsNeverPressedLikeAButton()
        {
            var modal = PullReveal.Show(_f.App.ModalLayer, new System.Collections.Generic.List<RevealItem>(), new RevealOptions { Name = "PressProbe", Skip = true });
            var root = _f.App.ModalLayer.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Modal:PressProbe");
            Assert.That(UiPress.Target(root.gameObject), Is.Null, "holding on the overlay does not shrink it (owner 2026-12-02)");
            Assert.That(UiPress.Target(Ui.Button(_f.App.Root, "Go", () => { }).gameObject), Is.Not.Null, "a real button still presses");
        }

        [Test]
        public void EventPass_DayBadgesAreSquare_NoRowLabels()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.Service.Refresh(_ => { });
            _f.App.Router.Push(new SummonEventScreen(SummonEventType.Hero, SummonEventScreen.PassPage));
            Canvas.ForceUpdateCanvases();
            var root = _f.App.Router.Current.Root;
            var hexes = root.GetComponentsInChildren<RectTransform>(true).Where(t => t.name == "Hex" && t.parent.name == "DayBadge").ToList();
            Assert.That(hexes, Is.Not.Empty);
            foreach (var h in hexes) Assert.That(h.rect.width / h.rect.height, Is.EqualTo(1 / 0.875f).Within(0.01f), "the hex keeps its shape");
            Assert.That(root.GetComponentsInChildren<TMPro.TMP_Text>(true).Count(t => t.text == "Free"), Is.EqualTo(1), "one column head, no label per row");
        }
    }
}
