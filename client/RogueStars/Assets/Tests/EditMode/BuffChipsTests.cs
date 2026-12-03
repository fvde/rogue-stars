using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RogueStars.Client.UiKit;

namespace RogueStars.Client.Tests
{
    /// <summary>Buffs always visible on the worm (owner 2026-12-03): one icon per source skill under its statuses, from its Buff entry until its BuffExpired.</summary>
    public sealed class BuffChipsTests
    {
        private AppFixture _f;

        [SetUp] public void SetUp() { _f = new AppFixture(); BattlePlaybackScreen.Instant = true; }
        [TearDown] public void TearDown() { BattlePlaybackScreen.Instant = false; _f.Dispose(); }

        private static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        [Test]
        public void TheWormShowsItsBuffs_WithTheSourceIcon_UntilTheyEnd()
        {
            var b = new BattleResult { Winner = BattleSide.Player, Rounds = 2 };
            b.Fighters.Add(new BattleFighterInfo { Index = 0, Name = "Worm", Role = CombatRole.Worm, Side = BattleSide.Player, Targetable = true, MaxHp = 1000, StartHp = 1000, EndHp = 1000, Alive = true });
            b.Fighters.Add(new BattleFighterInfo { Index = 1, Id = "ember_imp", Name = "Imp", Role = CombatRole.Enemy, Side = BattleSide.Enemy, Targetable = true, MaxHp = 300, StartHp = 300, EndHp = 0 });
            BattleLogEntry Buff(string skill, StatId stat, double v, bool pct) => new BattleLogEntry { Round = 1, Actor = 0, Target = 0, Action = BattleAction.Buff, Amount = (long)v, SkillId = skill, BuffStat = stat, BuffValue = v, BuffPercent = pct, TargetHp = 1000 };
            b.Log.Add(Buff("ask_mercurix_1", StatId.Atk, 5, true));
            b.Log.Add(Buff("ask_mercurix_1", StatId.Atk, 5, true));
            b.Log.Add(Buff("ask_whirrbit_1", StatId.ComboChance, 5, false));
            b.Log.Add(new BattleLogEntry { Round = 1, Actor = 0, Target = 0, Action = BattleAction.Buff, Amount = 50, SkillId = "e_arm_strike_sk1", TargetHp = 1000 });
            b.Log.Add(new BattleLogEntry { Round = 1, Actor = 0, Target = 0, Action = BattleAction.Buff, SkillId = "l_head_keen_sk1", TargetHp = 1000 });
            b.Log.Add(new BattleLogEntry { Round = 2, Actor = 0, Target = 0, Action = BattleAction.BuffExpired, SkillId = "ask_whirrbit_1", BuffStat = StatId.ComboChance, BuffValue = 5, TargetHp = 1000 });
            b.Log.Add(new BattleLogEntry { Round = 2, Actor = 0, Target = 0, Action = BattleAction.BuffExpired, Stacks = (int)PrimedBuff.SureCrit, TargetHp = 1000 });
            // a kit counter of the worm (a hero's charge): shown as a buff with its value while above 0
            b.Log.Add(new BattleLogEntry { Round = 2, Actor = 0, Target = 0, Action = BattleAction.KitCounter, SkillId = "hero_noodle_ninja_ability", Amount = 2, Stacks = 3, TargetHp = 1000 });
            b.Log.Add(new BattleLogEntry { Round = 2, Actor = 0, Target = 1, Action = BattleAction.Basic, Amount = 300, TargetHp = 0 });
            var screen = new BattlePlaybackScreen(b);
            _f.App.Router.Push(screen);
            screen.PlayAll();

            var row = Find(_f.App.Root, "Buffs");
            Assert.That(row, Is.Not.Null, "the worm's buff row");
            string Text(string chip) => Find(Find(row, chip), "Stacks").GetComponent<TMP_Text>().text;
            // owner 2026-12-03: the number of stacks, not the amount
            Assert.That(Text("Buff:ask_mercurix_1:" + (int)StatId.Atk), Is.EqualTo("2"), "two stacks of the same source");
            Assert.That(Find(Find(row, "Buff:ask_mercurix_1:" + (int)StatId.Atk), "Glyph").GetComponent<Image>().sprite, Is.Not.Null, "the source's icon (the alien)");
            Assert.That(Find(row, "Buff:ask_whirrbit_1:" + (int)StatId.ComboChance), Is.Null, "an ended buff is gone");
            Assert.That(Text("Buff:e_arm_strike_sk1:p" + (int)PrimedBuff.NextHit), Is.EqualTo("1"), "a primed next hit");
            Assert.That(Text("Buff:l_head_keen_sk1:p" + (int)PrimedBuff.SureCrit), Is.EqualTo("2"), "three sure crits, one used");
            Assert.That(Text("Buff:counter:hero_noodle_ninja_ability"), Is.EqualTo("2"), "the kit counter as a buff");

            // a tap shows the skill that gave it
            Find(row, "Buff:ask_mercurix_1:" + (int)StatId.Atk).GetComponent<Button>().onClick.Invoke();
            Assert.That(SkillTooltip.IsOpen, Is.True);
            SkillTooltip.Close();
        }

        [Test]
        public void PauseOnTheSpeedButton_HoldsTheBattle()
        {
            BattlePlaybackScreen.Instant = false;
            var b = new BattleResult { Winner = BattleSide.Player, Rounds = 1 };
            b.Fighters.Add(new BattleFighterInfo { Index = 0, Name = "Worm", Role = CombatRole.Worm, Side = BattleSide.Player, Targetable = true, MaxHp = 1000, StartHp = 1000, EndHp = 1000, Alive = true });
            b.Fighters.Add(new BattleFighterInfo { Index = 1, Id = "ember_imp", Name = "Imp", Role = CombatRole.Enemy, Side = BattleSide.Enemy, Targetable = true, MaxHp = 300, StartHp = 300, EndHp = 0 });
            for (int i = 0; i < 3; i++) b.Log.Add(new BattleLogEntry { Round = 1, Actor = 0, Target = 1, Action = BattleAction.Basic, Amount = 100, TargetHp = 200 - i * 100 });
            var screen = new BattlePlaybackScreen(b);
            _f.App.Router.Push(screen);
            PlaySpeed.Paused = true;
            for (int i = 0; i < 10; i++) screen.Frame(5f);
            Assert.That(screen.Finished, Is.False, "paused: nothing plays");
            PlaySpeed.Paused = false;
            for (int i = 0; i < 10 && !screen.Finished; i++) screen.Frame(5f);
            Assert.That(screen.Finished, Is.True, "plays on after the pause");
        }

        [Test]
        public void SpeedButton_RotatesThroughPause()
        {
            PlaySpeed.Current = 2f;
            PlaySpeed.Cycle(false);
            Assert.That(PlaySpeed.Paused, Is.True, "after the fastest allowed speed: pause");
            Assert.That(PlaySpeed.Cycle(false), Is.EqualTo(0.5f), "then x0.5 again");
            Assert.That(PlaySpeed.Paused, Is.False);
            PlaySpeed.Current = 1f;
        }
    }
}
