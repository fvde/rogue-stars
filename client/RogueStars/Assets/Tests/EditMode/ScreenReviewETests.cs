using System.Collections.Generic;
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
    /// <summary>
    /// Kit v3 showpieces batch E (asset plan 2026-11-29): the quests reward ladder (crates on the points track, a quest-type icon per
    /// row, the claimable row the same card with the one "!" on its Claim button, the login calendar's diamond chest), the shared reveal on kit pieces,
    /// the before → after comparison panels, the arena league badge and top-three medals, the fund ladder art.
    /// </summary>
    public sealed class ScreenReviewETests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private static List<Transform> Named(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToList();

        [Test]
        public void KitMeta_Ladders_Medals_Ranks_AndRows()
        {
            Assert.That(KitMeta.LadderTier(0, 5), Is.EqualTo("common"));
            Assert.That(KitMeta.LadderTier(2, 5), Is.EqualTo("rare"));
            Assert.That(KitMeta.LadderTier(4, 5), Is.EqualTo("legendary"));
            Assert.That(KitMeta.CrateOfTier("epic", true), Is.EqualTo(Kit3Art.Rewards + "crate_epic_open"));
            Assert.That(KitMeta.MedalForClaims(0), Does.EndWith("medal_bronze"));
            Assert.That(KitMeta.MedalForClaims(99), Does.EndWith("medal_diamond"));
            Assert.That(KitMeta.RankMedal(1), Does.EndWith("medal_gold"));
            Assert.That(KitMeta.RankMedal(3), Does.EndWith("medal_bronze"));
            Assert.That(KitMeta.RankMedal(4), Is.Null, "no baked-number rows: from 4th on the plain rank");
            Assert.That(KitMeta.LeagueRank(0), Does.EndWith("rank_bronze"));
            Assert.That(KitMeta.LeagueRank(C.Arena.Leagues.Count - 1), Does.EndWith("rank_cosmic"));
            var r = StatsSheet.Row(null, "ATK", 100, 112, v => v.ToString("0"));
            Assert.That(r.Value, Is.EqualTo("100")); Assert.That(r.Next, Is.EqualTo("112"));
            Assert.That(r.Gain, Is.EqualTo("+12")); Assert.That(r.Grows, Is.True);
            Assert.That(StatsSheet.Row(null, "x", 5, 5, v => v.ToString()).Gain, Is.Empty);
        }

        [Test]
        public void Quests_EveryQuestHasAKitIcon()
        {
            foreach (var q in C.Quests.Values)
                Assert.That(Kit3Art.Get(QuestsScreen.QuestIcon(q)), Is.Not.Null, q.Id + " → " + QuestsScreen.QuestIcon(q));
        }

        [Test]
        public void Quests_CratesOnTheTrack_ClaimableRowGold_OneRedMarkOnlyOnClaimables()
        {
            S.Flags.Add(Features.DevUnlockAllFlag);
            S.Quests.DailyPoints = 55;
            _f.Service.ExecuteNow(new QuestClaimChest { Track = PointTrack.Daily, Points = 20 });
            S.Count("runs_completed", 3);
            _f.App.Open("quests");
            var root = _f.App.Router.Current.Root;
            var chests = root.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("Chest:")).ToList();
            Assert.That(chests.Count, Is.EqualTo(5));
            Assert.That(chests[0].Find("Icon").GetComponent<Image>().sprite.name, Does.StartWith("crate_common_open"), "taken: the open crate");
            Assert.That(chests[0].Find("Claimed"), Is.Not.Null);
            Assert.That(chests[1].Find("Todo"), Is.Not.Null, "40 reached, not taken: the one red mark");
            Assert.That(chests[1].Find("Icon").GetComponent<Image>().sprite.name, Does.StartWith("crate_uncommon_closed"));
            Assert.That(chests[2].Find("Todo"), Is.Null);
            Assert.That(chests[4].Find("Icon").GetComponent<Image>().sprite.name, Does.StartWith("crate_legendary"));

            var runs = Named(root, "Quest:d_runs").Single();
            // owner 2026-12-04: the claimable row is the same card as the others (no gold frame, no size change): the "!" sits on its Claim button
            Assert.That(runs.GetComponent<Image>().sprite?.name ?? "", Is.EqualTo(Named(root, "Quest:d_battles").Single().GetComponent<Image>().sprite?.name ?? ""), "the claimable row");
            Assert.That(runs.GetComponent<LayoutElement>().preferredHeight, Is.EqualTo(QuestRow.CardHeight));
            Assert.That(runs.GetComponentsInChildren<Button>(true).Single(b => b.name == "Claim:d_runs").transform.Find("Todo"), Is.Not.Null);
            Assert.That(runs.GetComponentsInChildren<Transform>(true).Any(t => t.name == "QuestIcon"), Is.True);
            foreach (var b in root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Claim:") && !b.interactable))
                Assert.That(b.transform.Find("Todo"), Is.Null, b.name + ": no mark on what cannot be claimed");
            Assert.That(Named(root, "Quest:d_battles").Single().GetComponent<Image>().sprite?.name ?? "", Does.Not.StartWith("frame_gold"));
            Assert.That(Named(root, "TitleBanner").Count, Is.EqualTo(1), "the tab's title on banner_chapter");
        }

        [Test]
        public void Quests_ClaimingARow_LightsTheClaimEffect_AndKeepsTheRewardRules()
        {
            S.Flags.Add(Features.DevUnlockAllFlag);
            S.Count("runs_completed", 3);
            _f.App.Open("quests");
            var screen = (QuestsScreen)_f.App.Router.Current;
            long before = S.Quests.DailyPoints;
            screen.ClaimQuest(C.Quest("d_runs"));
            Assert.That(S.Quests.DailyPoints, Is.EqualTo(before + C.Quest("d_runs").Points));
            Assert.That(S.Quests.Claimed, Does.Contain("d_runs"));
            Assert.That(_f.App.ModalLayer.GetComponentsInChildren<PullRevealPlayer>(true), Is.Empty, "points only: no reveal (Q4)");
        }

        [Test]
        public void Quests_LoginCalendar_DaySevenIsTheDiamondChestOnItsPedestal()
        {
            S.Flags.Add(Features.DevUnlockAllFlag);
            _f.App.Open("quests");
            _f.App.Root.GetComponentsInChildren<Button>(true).First(b => b.GetComponentInChildren<TMPro.TMP_Text>()?.text == "Login").onClick.Invoke();
            var root = _f.App.Router.Current.Root;
            var day7 = Named(root, "Day7").Single();
            Assert.That(day7.GetComponentsInChildren<Image>(true).Any(i => i.name == "DiamondChest" && i.sprite != null), Is.True);
            Assert.That(day7.GetComponentsInChildren<Image>(true).Any(i => i.name == "Pedestal" && i.sprite != null && i.sprite.name.StartsWith("pedestal_legendary")), Is.True);
            Assert.That(Named(root, "Day1").Single().Find("Todo"), Is.Not.Null, "today can be claimed: its one red mark");
        }

        [Test]
        public void Reveal_StagesACrate_AndDealsCardsInProductFrames()
        {
            var rewards = new[] { Reward.Cur(Currencies.Diamonds, 100), new Reward(RewardKinds.Part, C.PartsConfig.Defs.Keys.OrderBy(x => x).First(), 1, 3) };
            PullReveal.AnimateInEditMode = true;
            try
            {
                var modal = PullReveal.Show(_f.App.ModalLayer, PullReveal.FromRewards(rewards, C), new RevealOptions { Title = "Rewards" });
                var player = modal.Root.GetComponent<PullRevealPlayer>();
                Assert.That(modal.Root.transform.Find("Stage/Portal/Crate"), Is.Not.Null, "the best rarity's crate on its pedestal");
                for (int i = 0; i < 400 && !player.Finished; i++) player.Advance(0.05f);
                Assert.That(player.Finished, Is.True);
                var part = player.Cards.Single(c => c.name.StartsWith("Card:part"));
                Assert.That(part.Find("Front").Cast<Transform>().Any(t => t.name.StartsWith("Reward:" + RewardKinds.Part)), Is.True, "the shared reward tile");
                Assert.That(modal.Root.transform.Find("Celebrate"), Is.Not.Null, "a Legendary: burst, stars and confetti");
                Assert.That(modal.Root.transform.Find("TitleBanner"), Is.Not.Null);
            }
            finally { PullReveal.AnimateInEditMode = false; }
        }

        [Test]
        public void CityUpgradeRows_ShowTheNextLevel_AndLeaveTheBuildingAsItWas()
        {
            var def = C.Blueprints.Values.First(d => d.ProduceCurrency != null);
            var b = new CityBuilding { Uid = def.Id + "#1", BlueprintId = def.Id, Placed = true, Level = 2, X = 11, Y = 8 };
            S.City.Buildings.Add(b);
            var rows = CityScreen.UpgradeRows(S, C, b, def, 1, _f.Service.NowMs);
            Assert.That(b.Level, Is.EqualTo(2));
            var storage = rows.Single(r => r.Label == "Storage");
            Assert.That(storage.Grows, Is.True);
            Assert.That(storage.Gain, Does.StartWith("+"));
        }

        [Test]
        public void Arena_LeagueOnItsBadge_TopThreeOnMedals()
        {
            S.Flags.Add(Features.DevUnlockAllFlag);
            _f.App.Open("arena");
            var root = _f.App.Router.Current.Root;
            Assert.That(Named(root, "LeagueInfo"), Has.Count.EqualTo(1), "the league's numbers on the shared stats sheet");
            Assert.That(Named(root, "LeagueBanner"), Has.Count.EqualTo(1));
            _f.App.Root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "SideTab:1").GetComponent<Button>().onClick.Invoke(); // the Ranking side tab
            root = _f.App.Router.Current.Root;
            var first = Named(root, "Rank:1").SingleOrDefault();
            if (first == null) Assert.Inconclusive("no leaderboard offline");
            Assert.That(first.Find("Medal").GetComponent<Image>().sprite.name, Does.StartWith("medal_gold"));
            var fourth = Named(root, "Rank:4").FirstOrDefault();
            if (fourth != null) Assert.That(fourth.Find("Medal"), Is.Null);
        }
    }
}
