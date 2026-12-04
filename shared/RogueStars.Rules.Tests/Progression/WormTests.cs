using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using static RogueStars.Rules.Tests.Progression.ProgressionKit;

namespace RogueStars.Rules.Tests.Progression;

public class WormTests
{
    [Fact]
    public void LevelCurve_500Levels_50Tiers_AboutThreeYears()
    {
        // owner 2026-12-04: 500 levels and 50 tiers (one every 10 levels) for ~3 years of an Active player's Biomass (half of it)
        var w = C.WormConfig;
        Assert.Equal(500, w.MaxLevel);
        long levels = 0;
        for (int l = 2; l < w.MaxLevel; l++) { Assert.True(w.LevelCosts[l] >= w.LevelCosts[l - 1]); levels += w.LevelCosts[l]; }
        levels += w.LevelCosts[1];
        Assert.InRange(levels, 7_500_000, 9_000_000);
        Assert.Equal(ContentDb.TierCount, w.TalentTiers.Count);
        long talents = 0;
        for (int t = 0; t < w.TalentTiers.Count; t++)
        {
            var tier = w.TalentTiers[t];
            Assert.Equal(10 * (t + 1) - 7, tier.RequiredWormLevel);
            Assert.All(tier.Buttons, b => Assert.Equal(ContentDb.TierRanks, b.MaxRank));
            foreach (var b in tier.Buttons) for (int r = 0; r < b.MaxRank; r++) talents += b.RankCost(r);
            talents += tier.RankUpCost;
            if (t > 0) Assert.True(tier.Buttons[1].PerRank.Flat > w.TalentTiers[t - 1].Buttons[1].PerRank.Flat, "ranks give more from tier to tier");
        }
        Assert.InRange(talents, 6_000_000, 9_500_000);
    }

    [Fact]
    public void LevelUp_SpendsBiomass_AndGrowsBaseStats()
    {
        var e = Engine(); var s = Player(e);
        var before = WormSystem.WormBaseStats(s, C);
        long cost = C.WormConfig.LevelCosts[1] + C.WormConfig.LevelCosts[2] + C.WormConfig.LevelCosts[3];
        SetBalance(s, Currencies.Biomass, cost);
        Ok(e, ref s, new WormLevelUp { Levels = 3 });
        Assert.Equal(4, s.Worm.Level);
        Assert.Equal(0, s.Wallet.Get(Currencies.Biomass));
        var after = WormSystem.WormBaseStats(s, C);
        // three level-ups: 30, 30.06, 30.12 HP and 5, 5.01, 5.02 ATK
        Assert.Equal(before.Value(StatId.Hp) + 3 * 30 + 3 * 0.06, after.Value(StatId.Hp), 6);
        Assert.Equal(before.Value(StatId.Atk) + 3 * 5 + 3 * 0.01, after.Value(StatId.Atk), 6);
        Fail(e, ref s, new WormLevelUp { Levels = 1 }); // broke
        Assert.Equal(4, s.Worm.Level);
    }

    [Fact]
    public void EachLevel_GivesALittleMore_NoMilestonePercent()
    {
        double Atk(int lv) { var s = new GameState(); s.Worm.Level = lv; s.Worm.TalentRoad = WormSystem.TalentRoad; return WormSystem.WormBaseStats(s, C).Value(StatId.Atk); }
        Assert.Equal(5, Atk(2) - Atk(1), 6);
        Assert.Equal(5 + 0.01 * 99, Atk(101) - Atk(100), 6);
        Assert.Equal(5 + 0.01 * 498, Atk(500) - Atk(499), 6);
        Assert.Equal(90 + 5 * 499 + 0.01 * 499 * 498 / 2, Atk(500), 6); // no +3% every 25 levels any more
    }

    [Fact]
    public void TalentRoad_CapsRanks_TierUpGrantsPerk()
    {
        var e = Engine(); var s = Player(e);
        SetBalance(s, Currencies.Biomass, 10_000_000);
        var tier = WormSystem.CurrentTier(s, C)!;
        s.Worm.Level = tier.RequiredWormLevel;
        Assert.Contains("maxed", Fail(e, ref s, new WormTalentTierUp()));
        foreach (var b in tier.Buttons)
        {
            Ok(e, ref s, new WormTalentUpgrade { Button = b.Key, Ranks = b.MaxRank });
            Assert.Contains("cap", Fail(e, ref s, new WormTalentUpgrade { Button = b.Key }));
        }
        var before = WormSystem.WormBaseStats(s, C);
        Ok(e, ref s, new WormTalentTierUp());
        Assert.Equal(1, s.Worm.TalentTiersDone);
        // a completed tier keeps its stats and adds +5% ATK, DEF and HP
        var after = WormSystem.WormBaseStats(s, C);
        foreach (var st in new[] { StatId.Hp, StatId.Atk, StatId.Def })
        {
            Assert.Equal(before.Flat[st], after.Flat[st], 6);
            Assert.Equal(before.Value(st) * 1.05, after.Value(st), 6);
        }
        Assert.Equal("+5% ATK, DEF, HP · +3% run coins", tier.RewardText());
        Assert.Equal(3, e.BuildLoadout(s, TestHelpers.T0).RunCoinGainPct, 6);
    }

    [Fact]
    public void TalentTier_RequiresWormLevel()
    {
        var e = Engine(); var s = Player(e);
        SetBalance(s, Currencies.Biomass, 10_000_000);
        s.Worm.TalentRoad = WormSystem.TalentRoad;
        s.Worm.TalentTiersDone = 5;
        var tier = WormSystem.CurrentTier(s, C)!;
        Assert.True(tier.RequiredWormLevel > s.Worm.Level);
        Assert.Contains("level", Fail(e, ref s, new WormTalentUpgrade { Button = "hp" }));
    }

    [Fact]
    public void TierBonuses_AddUpToTheOwnersTotals()
    {
        // owner 2026-12-04: 150% across the 50 tiers, +3% each
        var e = Engine(); var s = Player(e);
        s.Worm.TalentRoad = WormSystem.TalentRoad;
        s.Worm.TalentTiersDone = 50;
        s.Worm.Level = 500;
        var stats = WormSystem.WormBaseStats(s, C);
        Assert.Equal(30, WormSystem.PerkTotal(s, C, TalentPerkKinds.RunCoinsPercent), 6);
        Assert.Equal(30, stats.Flat[StatId.XpGain], 6);
        Assert.Equal(24, stats.Flat[StatId.AlienPower], 6);
        Assert.Equal(18, stats.Flat[StatId.CritDamage] - 50, 6); // the worm's base 50
        Assert.Equal(9, stats.Flat[StatId.CritChance] - 5, 6);   // base 5
        Assert.Equal(9, stats.Flat[StatId.CounterChance], 6);
        Assert.Equal(9, stats.Flat[StatId.ComboChance], 6);
        Assert.Equal(9, stats.Flat[StatId.Dodge], 6);
        Assert.Equal(6, stats.Flat[StatId.LifeSteal], 6);
        Assert.Equal(6, stats.Flat[StatId.RageGain], 6);
        Assert.Equal(250, stats.Percent[StatId.Atk], 6);
        Assert.Equal(0, WormSystem.PerkTotal(s, C, TalentPerkKinds.DraftRerolls));
        Assert.Equal(0, WormSystem.PerkTotal(s, C, TalentPerkKinds.StaminaCap));
    }

    [Fact]
    public void AnOldTalentRoad_IsResetIntoTheNewOne()
    {
        // owner 2026-12-04: "reset all current talent ranks into this system"; the level stays
        var e = Engine(); var s = Player(e);
        s.Worm.TalentRoad = 0;
        s.Worm.Level = 40;
        s.Worm.TalentTiersDone = 7;
        s.Worm.TalentRanks["atk"] = 3;
        SetBalance(s, Currencies.Biomass, 10_000_000);
        Ok(e, ref s, new WormTalentUpgrade { Button = "hp" });
        Assert.Equal(WormSystem.TalentRoad, s.Worm.TalentRoad);
        Assert.Equal(0, s.Worm.TalentTiersDone);
        Assert.Equal(0, WormSystem.Rank(s, "atk"));
        Assert.Equal(1, WormSystem.Rank(s, "hp"));
        Assert.Equal(40, s.Worm.Level);
    }
}
