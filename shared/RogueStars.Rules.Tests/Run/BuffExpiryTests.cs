using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// Buffs on show (owner 2026-12-03: buffs always visible on the worm): every buff that ends says so in the log (BuffExpired),
/// stat buffs with their stat and amount, primed one-shots (Empower, SureCrit) with their kind, so the battle screen shows
/// each exactly while it lasts.
/// </summary>
public class BuffExpiryTests
{
    private static BattleResult Fight(params SkillTrigger[] triggers)
    {
        var c = new ContentDb();
        var sk = new SkillDef { Id = "probe_buff", Name = "Probe", Source = SkillSource.Run, Draftable = false };
        sk.Triggers.AddRange(triggers);
        c.AddSkill(sk);
        var lo = new CombatLoadout { DisplayName = "Worm" };
        lo.WormStats.Add(new StatMod(StatId.Hp, 90000)).Add(new StatMod(StatId.Atk, 10)).Add(new StatMod(StatId.Speed, 100));
        lo.MetaSkillIds.Add("probe_buff");
        var setup = new BattleSetup { RoundCap = 6 };
        setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c));
        var foe = BattleSimulator.BuildEnemy(c, "magma_slug", 200);
        foe.SkillIds.Clear();
        foe.Stats.Add(new StatMod(StatId.Hp, 900000));
        setup.Enemy.Add(foe);
        return BattleSimulator.Simulate(setup, c, new Rng(5UL));
    }

    [Fact]
    public void ATimedStatBuff_EndsInTheLog_WithItsStatAndAmount()
    {
        var r = Fight(new SkillTrigger { When = TriggerKind.OnBattleStart, Effect = EffectKind.BuffStat, Target = TargetKind.Self, Stat = new StatMod(StatId.Atk, 0, 20), Duration = 2 });
        var given = Assert.Single(r.Log, e => e.Action == BattleAction.Buff && e.SkillId == "probe_buff");
        var ended = Assert.Single(r.Log, e => e.Action == BattleAction.BuffExpired && e.SkillId == "probe_buff");
        Assert.Equal(given.Target, ended.Target);
        Assert.Equal(StatId.Atk, ended.BuffStat);
        Assert.True(ended.BuffPercent);
        Assert.Equal(20, ended.BuffValue);
        Assert.True(ended.Round > given.Round);
    }

    [Fact]
    public void PrimedBuffs_SayWhenTheyAreUsed()
    {
        var r = Fight(
            new SkillTrigger { When = TriggerKind.OnTurnStart, Effect = EffectKind.Empower, Target = TargetKind.Self, Value = 100 },
            new SkillTrigger { When = TriggerKind.OnBattleStart, Effect = EffectKind.SureCrit, Target = TargetKind.Self, Stacks = 2 });
        int used = r.Log.Count(e => e.Action == BattleAction.BuffExpired && e.Stacks == (int)PrimedBuff.NextHit);
        int primed = r.Log.Count(e => e.Action == BattleAction.Buff && e.SkillId == "probe_buff" && e.Amount == 100);
        Assert.True(used >= primed - 1 && used >= 3, $"primed {primed}, used {used}");
        Assert.Equal(2, r.Log.Count(e => e.Action == BattleAction.BuffExpired && e.Stacks == (int)PrimedBuff.SureCrit));
    }
}
