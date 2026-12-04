using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Playtest 0.1.224 meta-screen fixes: summon costs/amounts/outfits, signals banner, shop, mail, quests, arena, settings.</summary>
    public sealed class MetaPolishTests
    {
        private AppFixture _f;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private GameState S => _f.Service.State;
        private static List<string> Names(Transform root) => root.GetComponentsInChildren<RectTransform>(true).Select(t => t.name).ToList();

        [Test]
        public void Summon_CostsAndCompactAmounts()
        {
            Assert.That(SummonEventScreen.TicketCost(1, Currencies.HeroTickets), Is.EqualTo("1 Crest"));
            Assert.That(SummonEventScreen.TicketCost(10, Currencies.HeroTickets), Is.EqualTo("10 Crests"));
            Assert.That(SummonEventScreen.TicketCost(1, Currencies.MountTickets), Is.EqualTo("1 Saddle"));
            Assert.That(SummonEventScreen.TicketCost(10, Currencies.MountTickets), Is.EqualTo("10 Saddles"));
            Assert.That(ShopScreen.TokenCost(1, Currencies.AlienTokens), Is.EqualTo("1 Signal"));
            Assert.That(ShopScreen.TokenCost(3, Currencies.AlienTokens), Is.EqualTo("3 Signals"));
            Assert.That(ShopScreen.TokenCost(1, Currencies.PartTokens), Is.EqualTo("1 Crate"));
            Assert.That(ShopScreen.TokenCost(10, Currencies.BlueprintTokens), Is.EqualTo("10 Schematics"));
            Assert.That(SummonView.Compact(950), Is.EqualTo("950"));
            Assert.That(SummonView.Compact(2000), Is.EqualTo("2K"));
            Assert.That(SummonView.Compact(1500), Is.EqualTo("1.5K"));
            Assert.That(SummonView.Compact(9000), Is.EqualTo("9K"));
            Assert.That(SummonView.Compact(18400), Is.EqualTo("18K"));
        }

        [Test]
        public void Summon_EveryHero_ShowsItsOwnSkin()
        {
            var c = ContentDb.Default;
            var seen = new HashSet<Sprite>();
            foreach (var h in c.HeroConfig.Defs.Keys)
            {
                var skin = ArtCatalog.HeroSkin(h);
                Assert.That(skin, Is.Not.Null, h + ": Art/Hero/Skins/" + h);
                Assert.That(skin.rect.width, Is.EqualTo(512).And.EqualTo(skin.rect.height), h + ": the base worm's canvas (untrimmed)");
                Assert.That(skin.pivot.y / skin.rect.height, Is.LessThan(0.34f), h + ": stands on its feet (its own ground contact; the old base worm it was painted on is gone)");
                var root = SummonKit.FeaturedArt(new GameObject("t", typeof(RectTransform)).transform, SummonEventType.Hero, h);
                Assert.That(root.GetComponentInChildren<UnityEngine.UI.Image>().sprite, Is.SameAs(skin), h);
                Assert.That(Names(root), Does.Not.Contain("HeroHat").And.Not.Contain("HeroCape"), h + ": no code-drawn outfit over the skin");
                seen.Add(skin);
                Object.DestroyImmediate(root.parent.gameObject);
            }
            Assert.That(seen.Count, Is.EqualTo(c.HeroConfig.Defs.Count), "heroes look different from each other");
            Assert.That(ArtCatalog.Hero("no_such_hero"), Is.SameAs(ArtCatalog.Hero()), "no skin: the base worm");
            Assert.That(ArtCatalog.Hero(null), Is.SameAs(ArtCatalog.Hero()));
        }

        [Test]
        public void Mail_CountLine_Grammar()
        {
            Assert.That(MailScreen.CountLine(1, 1), Is.EqualTo("1 message, 1 unread"));
            Assert.That(MailScreen.CountLine(1, 0), Is.EqualTo("1 message"));
            Assert.That(MailScreen.CountLine(3, 2), Is.EqualTo("3 messages, 2 unread"));
        }

        [Test]
        public void Settings_ModeLine_AndPrefilledName()
        {
            Assert.That(SettingsScreen.ModeLine(false, "connected"), Is.EqualTo("Offline"));
            Assert.That(SettingsScreen.ModeLine(true, "connected"), Is.EqualTo("Online — connected"));
            Assert.That(SettingsScreen.CurrentName("Wiggles", "Worm"), Is.EqualTo("Wiggles"));
            Assert.That(SettingsScreen.CurrentName(null, "Worm"), Is.EqualTo("Worm"));
        }

        [Test]
        public void Shop_SectionTitles_AreWords()
        {
            Assert.That(ShopScreen.SectionTitle(ProductKind.StarterPack), Is.EqualTo("Starter Packs"));
            Assert.That(ShopScreen.SectionTitle(ProductKind.FlashOffer), Is.EqualTo("Flash Offers"));
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.App.Open("shop");
            var texts = _f.App.Router.Current.Root.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToList();
            Assert.That(texts, Has.None.EqualTo("Starter pack").And.None.EqualTo("Flash offer").And.None.Contains("Offer not active"));
        }

        [Test]
        public void Arena_BotNames_AreDistinct_AndNeverNumbered()
        {
            foreach (long week in new long[] { 0, 3, 2900 })
            {
                var names = Enumerable.Range(0, 20).Select(i => LocalGameService.BotName(week, i)).ToList();
                Assert.That(names.Distinct().Count(), Is.EqualTo(20));
                Assert.That(names.Any(n => n.Any(char.IsDigit)), Is.False);
            }
        }

        [Test]
        public void Quests_PointChestsAreIcons_AndDisabledClaimSaysWhy()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.App.Open("quests");
            var root = _f.App.Router.Current.Root;
            var names = Names(root);
            Assert.That(names.Count(n => n.StartsWith("Chest:")), Is.GreaterThan(0));
            Assert.That(root.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text.EndsWith(" chest")), Is.False, "no \"20 chest\" text tiles");
            var claim = root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name.StartsWith("Claim:") && !b.interactable);
            if (claim != null) Assert.That(claim.transform.parent.GetComponentsInChildren<TMP_Text>(true).Any(t => t.name == "DisabledReason"), Is.False, "no \"x to go\": the bar says it");
        }

        [Test]
        public void DailyQuests_ShowPointsOnly_TheChestsPay_AndAchievementsNameTheNextMilestone()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.App.Open("quests");
            Assert.That(_f.App.Router.Current.Title, Is.EqualTo("Daily Quests"));
            var daily = _f.App.Router.Current.Root.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name.StartsWith("Reward:d_")).ToList();
            Assert.That(daily, Is.Not.Empty);
            foreach (var t in daily) Assert.That(t.text, Does.StartWith("+").And.EndWith(" pts"), t.name);
            // the weekly tab too, then the achievements: reward and the next milestone
            var screen = (RogueStars.Client.Screens.QuestsScreen)_f.App.Router.Current;
            var chest = _f.Service.Content.PointChests.First(c => c.RandomTokens > 0);
            Assert.That(screen.ChestText(chest), Does.Contain("3 pull currencies").And.Contain("random Crate, Signal or Schematic"));
            var tabs = _f.App.Router.Current.Root.GetComponentsInChildren<Button>(true).ToList();
            var ach = tabs.First(b => b.GetComponentInChildren<TMP_Text>()?.text == "Achieve");
            ach.onClick.Invoke();
            var texts = _f.App.Router.Current.Root.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name.StartsWith("Reward:a_")).Select(t => t.text).ToList();
            Assert.That(texts, Is.Not.Empty);
            Assert.That(texts.All(t => t.Contains("next at")), Is.True, string.Join(" | ", texts));
        }

        [Test]
        public void QuestBar_ChestsSitProportionallyToTheirThresholds_FillFollowsPoints_AndStatesFollowReach()
        {
            Assert.That(RogueStars.Client.Screens.QuestsScreen.ChestRatio(20, 100), Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(RogueStars.Client.Screens.QuestsScreen.ChestRatio(100, 100), Is.EqualTo(1f));
            Assert.That(RogueStars.Client.Screens.QuestsScreen.ChestRatio(300, 500), Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(RogueStars.Client.Screens.QuestsScreen.FillRatio(55, 100), Is.EqualTo(0.55f).Within(1e-5f));
            Assert.That(RogueStars.Client.Screens.QuestsScreen.FillRatio(250, 100), Is.EqualTo(1f), "clamped");
            Assert.That(RogueStars.Client.Screens.QuestsScreen.FillRatio(5, 0), Is.EqualTo(0f));
            var S = RogueStars.Client.Screens.QuestsScreen.StateOf(50, 40, false);
            Assert.That(S, Is.EqualTo(RogueStars.Client.Screens.QuestsScreen.ChestState.Ready));
            Assert.That(RogueStars.Client.Screens.QuestsScreen.StateOf(50, 60, false), Is.EqualTo(RogueStars.Client.Screens.QuestsScreen.ChestState.Locked));
            Assert.That(RogueStars.Client.Screens.QuestsScreen.StateOf(50, 40, true), Is.EqualTo(RogueStars.Client.Screens.QuestsScreen.ChestState.Claimed));
        }

        [Test]
        public void QuestBar_DailyAndWeeklyScreensPlaceFiveChestsAlongTheBar()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.Service.State.Quests.DailyPoints = 55;
            _f.App.Open("quests");
            var root = _f.App.Router.Current.Root;
            var chests = root.GetComponentsInChildren<RectTransform>(true).Where(r => r.name.StartsWith("Chest:")).ToList();
            Assert.That(chests.Count, Is.EqualTo(5));
            foreach (var c in chests) Assert.That(c.anchorMin.x, Is.EqualTo(long.Parse(c.name.Substring(6)) / 100f).Within(1e-4f), c.name);
            Assert.That(root.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Points" && t.text.StartsWith("55")).text, Does.Contain("100"));
            root.GetComponentsInChildren<Button>(true).First(b => b.GetComponentInChildren<TMP_Text>()?.text == "Weekly").onClick.Invoke();
            chests = _f.App.Router.Current.Root.GetComponentsInChildren<RectTransform>(true).Where(r => r.name.StartsWith("Chest:")).ToList();
            Assert.That(chests.Count, Is.EqualTo(5));
            Assert.That(chests.Select(c => c.anchorMin.x).Max(), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void DailyTopChest_OpensWithThreeTicketsFlippingOut()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.Service.State.Quests.DailyPoints = 100;
            _f.App.Open("quests");
            var screen = (RogueStars.Client.Screens.QuestsScreen)_f.App.Router.Current;
            var chest = _f.Service.Content.PointChests.First(c => c.RandomTokens > 0);
            screen.OpenChest(PointTrack.Daily, chest);
            Assert.That(_f.Service.State.Quests.LastChestTokens.Count, Is.EqualTo(3));
            Assert.That(_f.Service.State.Quests.ChestsClaimed, Does.Contain("Daily:100"));
            var all = _f.Service.State.Quests.LastChestTokens;
            Assert.That(all.All(t => t == Currencies.PartTokens || t == Currencies.AlienTokens || t == Currencies.BlueprintTokens), Is.True);
            var items = PullReveal.FromRewards(all.Select(t => Reward.Cur(t, 1)), _f.Service.Content);
            Assert.That(items.Count, Is.EqualTo(3), "three tickets flip out");
        }
    }
}
