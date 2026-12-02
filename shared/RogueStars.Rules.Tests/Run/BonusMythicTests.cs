using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using static RogueStars.Rules.Tests.Run.SidekickTests;

namespace RogueStars.Rules.Tests.Run;

/// <summary>The six bonus Mythics (owner 2026-12-02), each mechanic in a battle, and how often they act per star.</summary>
public class BonusMythicTests
{
    private static readonly ContentDb C = ContentDb.Default;

    private static int Worm(BattleResult r) => r.Fighters.First(f => f.Role == CombatRole.Worm).Index;
    private static int Of(BattleResult r, string species) => r.Fighters.First(f => f.Id == species || f.Name == C.AlienType(species)!.Name).Index;

    [Fact]
    public void Voxorr_TheWormRageAttacksForFree()
    {
        var with = Fight(new[] { Alien("alien_voxorr", 1, 100) }, rounds: 10, enemyHp: 400);
        var without = Fight(new[] { Alien("alien_blorp") }, rounds: 10, enemyHp: 400);
        int Rage(BattleResult r) => r.Log.Count(e => e.Action == BattleAction.Rage && e.Actor == Worm(r));
        Assert.True(Rage(with) > Rage(without), Rage(with) + " vs " + Rage(without));
    }

    [Fact]
    public void Mercurix_StacksAtkOnTheWorm_UpToTen()
    {
        var r = Fight(new[] { Alien("alien_mercurix", 1, 100) }, rounds: 30, enemyHp: 4000);
        var buffs = r.Log.Where(e => e.Action == BattleAction.Buff && e.Target == Worm(r)).ToList();
        Assert.NotEmpty(buffs);
        Assert.True(buffs.Count >= 10, "it acts every round at speed 100");
        Assert.True(buffs.Max(b => b.Stacks) <= ContentDb.MercurixMaxStacks);
    }

    [Fact]
    public void Oculith_CharmsTheFrontEnemy_WhichHitsItselfOrAnAlly()
    {
        var r = Fight(new[] { Alien("alien_oculith", 1, 100) }, rounds: 20, enemyHp: 4000);
        Assert.Contains(r.Log, e => e.Action == BattleAction.StatusApplied && e.Status == StatusId.Charm);
        var enemies = r.Fighters.Where(f => f.Side == BattleSide.Enemy).Select(f => f.Index).ToHashSet();
        Assert.Contains(r.Log, e => (e.Action == BattleAction.Basic || e.Action == BattleAction.Rage) && enemies.Contains(e.Actor) && enemies.Contains(e.Target));
    }

    [Fact]
    public void Paradox_CopiesTheLastAlienAction()
    {
        var r = Fight(new[] { Alien("alien_blorp", 1, 50), Alien("alien_paradox", 1, 50) }, rounds: 10, enemyHp: 4000);
        int blorp = Of(r, "alien_blorp"), paradox = Of(r, "alien_paradox");
        var acts = r.Log.Where(e => e.Action == BattleAction.SidekickAct).ToList();
        // after Paradox's own turn, Blorp acts again as an extra action
        for (int i = 0; i + 1 < acts.Count; i++)
            if (acts[i].Actor == paradox && acts[i].Stacks == 0) { Assert.Equal(blorp, acts[i + 1].Actor); Assert.Equal(1, acts[i + 1].Stacks); return; }
        Assert.Fail("Paradox never acted");
    }

    [Fact]
    public void Ambercrypt_TurnsTheNextHitIntoAShield()
    {
        var r = Fight(new[] { Alien("alien_ambercrypt", 1, 100) }, rounds: 6, enemyHp: 4000);
        var guarded = r.Log.First(e => e.Action == BattleAction.Guarded && e.Target == Worm(r));
        int i = r.Log.IndexOf(guarded);
        var shield = r.Log.Take(i).Last(e => e.Action == BattleAction.Shield && e.Target == Worm(r));
        Assert.InRange(shield.Amount, guarded.Amount * 0.5 - 1, guarded.Amount * 0.5 + 1); // 50% at 1★ (the log keeps whole numbers)
        var hit = r.Log.Skip(i + 1).First(e => e.Target == Worm(r) && (e.Action == BattleAction.Basic || e.Action == BattleAction.Rage || e.Action == BattleAction.Skill));
        Assert.True(hit.Amount < 0.001, "the whole hit was stopped: " + hit.Amount);
    }

    [Fact]
    public void Mobius_HealsTheWorm()
    {
        var r = Fight(new[] { Alien("alien_mobius", 10, 100) }, rounds: 10, enemyHp: 4000);
        Assert.Contains(r.Log, e => e.Action == BattleAction.Heal && e.Target == Worm(r) && e.Actor == Of(r, "alien_mobius"));
    }

    [Fact]
    public void ActingFrequency_FollowsTheStars()
    {
        double Every(string id, int stars) => AlienSystem.ActsEvery(C, new OwnedAlien { TypeId = id, Stars = stars });
        Assert.Equal(6, Every("alien_oculith", 1), 3);
        Assert.Equal(4, Every("alien_oculith", 10), 3);
        Assert.Equal(4, Every("alien_ambercrypt", 1), 3);
        Assert.Equal(4, Every("alien_ambercrypt", 10), 3);
        Assert.Equal(9, Every("alien_voxorr", 1), 3);
        Assert.Equal(6, Every("alien_voxorr", 10), 3);
    }

    [Fact]
    public void AlienBanners_AlwaysFeatureTwoMythics_EveryMythicOnce()
    {
        var rot = C.GachaConfig.Rotations.First(r => r.Type == GachaType.Alien);
        Assert.All(rot.Themes, t => Assert.Equal(2, t.FeaturedIn(Rarity.Mythic).Count));
        var featured = rot.Themes.SelectMany(t => t.FeaturedIn(Rarity.Mythic)).Select(f => f.Id).OrderBy(x => x).ToList();
        var mythics = C.AlienTypes.Values.Where(a => a.Rarity == Rarity.Mythic).Select(a => a.Id).OrderBy(x => x).ToList();
        Assert.Equal(mythics, featured);
    }
}
