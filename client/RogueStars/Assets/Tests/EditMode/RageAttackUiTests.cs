using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>Rage attacks on screen (owner review "Rage Attacks" rev 2): the battle names the worm's rage attack; a helmet's sheet shows its slot.</summary>
    public sealed class RageAttackUiTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() { _f = new AppFixture(); BattlePlaybackScreen.Instant = true; }
        [TearDown] public void TearDown() { BattlePlaybackScreen.Instant = false; _f.Dispose(); }

        private static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        [Test]
        public void Battle_NamesTheWormsRageAttack()
        {
            var b = new BattleResult { Winner = BattleSide.Player, Rounds = 1 };
            b.Fighters.Add(new BattleFighterInfo { Index = 0, Name = "Worm", Role = CombatRole.Worm, Side = BattleSide.Player, Targetable = true, MaxHp = 1000, StartHp = 1000, EndHp = 1000, Alive = true });
            b.Fighters.Add(new BattleFighterInfo { Index = 1, Id = "ember_imp", Name = "Imp", Role = CombatRole.Enemy, Side = BattleSide.Enemy, Targetable = true, MaxHp = 300, StartHp = 300, EndHp = 0 });
            b.Log.Add(new BattleLogEntry { Round = 1, Actor = 0, Target = 1, Action = BattleAction.RageCast, SkillId = "glacier_lance" });
            b.Log.Add(new BattleLogEntry { Round = 1, Actor = 0, Target = 1, Action = BattleAction.Rage, Amount = 300, TargetHp = 0 });
            var screen = new BattlePlaybackScreen(b);
            _f.App.Router.Push(screen);
            screen.PlayAll();
            Assert.That(screen.LastRageCast, Is.EqualTo("Glacier Lance"));
        }

        [Test]
        public void HelmetSheet_ShowsItsRageAttack_OtherPartsNone()
        {
            PartItem Grant(string defId, PartRarity r)
            {
                var before = new System.Collections.Generic.HashSet<string>(S.Parts.Items.Keys);
                _f.Service.DevGrant(new[] { new Reward(RewardKinds.Part, defId, 1, (int)r) });
                return S.Parts.Items.Values.First(p => !before.Contains(p.Uid));
            }
            var helm = Grant("l_head_guard", PartRarity.Legendary);
            var epic = Grant("e_head_guard", PartRarity.Epic);
            _f.App.Router.Push(new PartsScreen());
            var worm = (PartsScreen)_f.App.Router.Current;
            worm.Detail(helm.Uid);
            var sec = Find(_f.App.ModalLayer, "RageAttack");
            Assert.That(sec, Is.Not.Null, "a Legendary helmet's rage slot");
            Assert.That(Find(sec, "RageName").GetComponent<TMP_Text>().text, Is.EqualTo(PartsSystem.RageAttackOf(C, helm).Name));
            worm.Detail(epic.Uid);
            Assert.That(Find(_f.App.ModalLayer, "RageAttack"), Is.Null, "an Epic helmet has none");
        }
    }
}
