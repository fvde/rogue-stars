using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Tests.Run;

/// <summary>Rage attacks (owner review "Rage Attacks" rev 2): helmets carry them, each does what its card says.</summary>
public class RageAttackTests
{
    private static readonly ContentDb C = ContentDb.Default;

    private static CombatantSpec Unit(string id, CombatRole role, double hp, double atk, double speed = 100)
    {
        var s = new CombatantSpec { Id = id, Name = id, Role = role, Targetable = true };
        s.Stats.Add(new StatMod(StatId.Hp, hp)).Add(new StatMod(StatId.Atk, atk)).Add(new StatMod(StatId.Def, 0)).Add(new StatMod(StatId.Speed, speed));
        return s;
    }

    /// <summary>A worm at full rage with <paramref name="rage"/> vs two enemies and a boss (slow, so the worm acts first).</summary>
    private static BattleResult Cast(string rage, int rounds = 1, Action<CombatantSpec>? worm = null)
    {
        var w = Unit("worm", CombatRole.Worm, 100_000, 100, 200);
        w.RageAttackId = rage; w.StartRage = 100;
        worm?.Invoke(w);
        var setup = new BattleSetup { RoundCap = rounds };
        setup.Player.Add(w);
        setup.Enemy.Add(Unit("a", CombatRole.Enemy, 1_000_000, 1, 1));
        setup.Enemy.Add(Unit("b", CombatRole.Enemy, 1_000_000, 1, 1));
        setup.Enemy.Add(Unit("boss", CombatRole.Boss, 1_000_000, 1, 1));
        return BattleSimulator.Simulate(setup, C, new Rng(7));
    }

    private static int Worm(BattleResult r) => r.Fighters.First(f => f.Role == CombatRole.Worm).Index;

    [Fact]
    public void Content_NineRolledAttacks_PlusRageSlam_RoundTexts()
    {
        Assert.Equal(ContentDb.RageSlamId, C.RageAttacks[0].Id);
        Assert.Equal(10, C.RageAttacks.Count);
        Assert.Equal(C.RageAttacks.Count, C.RageAttacks.Select(r => r.Id).Distinct().Count());
        Assert.All(C.RageAttacks, r => Assert.False(string.IsNullOrWhiteSpace(r.Text)));
        Assert.Equal(200, C.Combat.Styles[AttackStyle.Slam].Rage);
        Assert.Equal(0, C.Combat.RagePerHitTaken);
        Assert.Equal(Rarity.Legendary, C.Skill("gen_pain_fuel")!.Rarity);
    }

    [Fact]
    public void Helmets_FromLegendary_CarryOne_PickedFromTheItem()
    {
        var s = new GameState();
        var epic = PartsSystem.AddPart(s, C, "e_head_guard", (int)PartRarity.Epic);
        var body = PartsSystem.AddPart(s, C, "l_body_guard", (int)PartRarity.Legendary);
        Assert.Null(PartsSystem.RageAttackOf(C, epic));
        Assert.Null(PartsSystem.RageAttackOf(C, body));
        var seen = new HashSet<string>();
        for (int i = 0; i < 200; i++)
        {
            var h = PartsSystem.AddPart(s, C, "l_head_guard", (int)PartRarity.Legendary);
            var r = PartsSystem.RageAttackOf(C, h)!;
            Assert.NotEqual(ContentDb.RageSlamId, r.Id);
            Assert.Same(r, PartsSystem.RageAttackOf(C, h)); // the same every time
            seen.Add(r.Id);
        }
        Assert.Equal(9, seen.Count);
        var mythicHead = C.PartsConfig.Defs.Values.First(d => d.IsMythic && d.Kind == PartKind.Head);
        Assert.NotNull(PartsSystem.RageAttackOf(C, PartsSystem.AddPart(s, C, mythicHead.Id, (int)PartRarity.Mythic)));
    }

    [Fact]
    public void EquippedHelmet_SetsTheLoadoutsRageAttack()
    {
        var e = TestHelpers.Engine();
        var s = TestHelpers.NewPlayer(e);
        Assert.Null(e.BuildLoadout(s, TestHelpers.T0).RageAttackId);
        var h = PartsSystem.AddPart(s, e.Content, "l_head_guard", (int)PartRarity.Legendary);
        Assert.True(e.Execute(ref s, new PartEquip { Uid = h.Uid, Slot = PartSlot.Head }, TestHelpers.T0).Ok);
        Assert.Equal(PartsSystem.RageAttackOf(e.Content, h)!.Id, e.BuildLoadout(s, TestHelpers.T0).RageAttackId);
    }

    [Fact]
    public void EveryAttack_DoesWhatItsCardSays()
    {
        foreach (var def in C.RageAttacks)
        {
            var r = Cast(def.Id == ContentDb.RageSlamId ? null! : def.Id, 1, w => { if (def.Id == "crimson_harvest") { w.OpeningStatuses = new() { ["Bleed"] = 5 }; w.StartHp = 50_000; } });
            int wi = Worm(r);
            var cast = r.Log.FirstOrDefault(e => e.Actor == wi && e.Action == BattleAction.RageCast);
            Assert.True(cast != null, def.Id + ": a RageCast marker");
            Assert.Equal(def.Id, cast!.SkillId);
            var after = r.Log.SkipWhile(e => e != cast).ToList();
            int RageHits() => after.Count(e => e.Actor == wi && e.Action == BattleAction.Rage);
            switch (def.Id)
            {
                case ContentDb.RageSlamId: Assert.Equal(1, RageHits()); break;
                case "supernova_burst":
                    Assert.Equal(3, RageHits());
                    Assert.Equal(3, after.Count(e => e.Action == BattleAction.StatusApplied && e.Status == StatusId.Heat));
                    break;
                case "glacier_lance":
                    Assert.Equal(3, after.Count(e => e.Action == BattleAction.StatusApplied && e.Status == StatusId.Freeze)); // bosses too
                    break;
                case "storm_chain":
                    Assert.Equal(1, RageHits());
                    Assert.Equal(2, after.Count(e => e.Actor == wi && e.Action == BattleAction.Skill));
                    Assert.Equal(3, after.Count(e => e.Action == BattleAction.StatusApplied && e.Status == StatusId.Shock));
                    break;
                case "fallout_bloom":
                    Assert.Contains(after, e => e.Action == BattleAction.StatusApplied && e.Status == StatusId.Poison);
                    Assert.Contains(after, e => e.Action == BattleAction.StatusTick && e.Status == StatusId.Poison);
                    break;
                case "crimson_harvest":
                    Assert.Contains(after, e => e.Action == BattleAction.StatusRemoved && e.Status == StatusId.Bleed);
                    Assert.Contains(after, e => e.Action == BattleAction.Heal && e.Target == wi);
                    break;
                case "cyclone_flurry": Assert.Equal(5, RageHits()); break;
                case "bulwark_retort": Assert.Contains(after, e => e.Action == BattleAction.Shield && e.Target == wi); break;
                case "hive_call": Assert.Equal(1, RageHits()); break;
                case "echo_rewind":
                    Assert.Contains(after, e => e.Action == BattleAction.Buff && e.Actor == wi && e.Amount == 1); // another turn granted
                    break;
                default: throw new InvalidOperationException("untested rage attack " + def.Id);
            }
        }
    }

    [Fact]
    public void RageSlam_Is200PercentAtk_AndHitsNoLongerGiveRage()
    {
        var r = Cast(null!);
        int wi = Worm(r);
        var hit = r.Log.First(e => e.Actor == wi && e.Action == BattleAction.Rage);
        Assert.Equal(200, hit.Amount); // 100 ATK, 0 DEF
        Assert.DoesNotContain(r.Log, e => e.Target == wi && e.Action == BattleAction.Basic && e.TargetRage > 25 + 1e-6 && e.Round == 1);
    }
    /// <summary>Echo Rewind's extra turn has a 5-turn cooldown (owner 2026-12-02).</summary>
    [Fact]
    public void EchoRewind_ExtraTurn_HasAFiveTurnCooldown()
    {
        var r = Cast("echo_rewind", 4, w => w.Stats.Add(new StatMod(StatId.RageGain, 300))); // full rage every turn
        int wi = Worm(r);
        Assert.True(r.Log.Count(e => e.Actor == wi && e.Action == BattleAction.RageCast) >= 4);
        Assert.Equal(1, r.Log.Count(e => e.Actor == wi && e.Action == BattleAction.Buff && e.Amount == 1));
    }
}
