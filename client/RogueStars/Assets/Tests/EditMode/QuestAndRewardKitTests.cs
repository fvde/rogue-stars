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
    public sealed class QuestAndRewardKitTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private static List<Transform> Named(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToList();


        [Test]
        public void Quests_EveryQuestHasAKitIcon()
        {
            foreach (var q in C.Quests.Values)
                Assert.That(Kit3Art.Get(QuestsScreen.QuestIcon(q)), Is.Not.Null, q.Id + " → " + QuestsScreen.QuestIcon(q));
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

    }
}
