using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using Xunit;
using static RogueStars.Rules.Tests.TestHelpers;

namespace RogueStars.Rules.Tests.Progression;

/// <summary>Portal Patrol (owner, 2026-11-30): idle rewards per minute up to 12 h, Quick Patrol 3×/day for 15 stamina.</summary>
public class PatrolTests
{
    private const long Hour = 3_600_000L;

    private static (GameEngine e, GameState s) Player(long level)
    {
        var e = Engine();
        var s = NewPlayer(e);
        s.Counters[Requirements.MainLevelCounter] = level;
        Assert.True(e.Execute(ref s, new LobbyPopupShown { PopupId = "start" }, T0).Ok); // first command: the patrol clock starts
        return (e, s);
    }

    private static long Amount(System.Collections.Generic.List<Reward> rewards, string currency) =>
        rewards.Find(r => r.Id == currency)?.Amount ?? 0;

    [Fact]
    public void Claim_PaysPerMinute_UpToTwelveHours_AndRestartsTheClock()
    {
        var (e, s) = Player(20);
        double ratePerHour = e.Content.PatrolRates(20).Find(kv => kv.Key == Currencies.Biomass).Value;
        long before = s.Wallet.Get(Currencies.Biomass);
        var r = e.Execute(ref s, new ClaimPatrol(), T0 + 2 * Hour);
        Assert.True(r.Ok, r.Error);
        Assert.Equal((long)System.Math.Floor(ratePerHour * 2), s.Wallet.Get(Currencies.Biomass) - before);
        // the clock restarted: 30 hours later it pays 12 hours, not 30
        before = s.Wallet.Get(Currencies.Biomass);
        Assert.True(e.Execute(ref s, new ClaimPatrol(), T0 + 32 * Hour).Ok);
        Assert.Equal((long)System.Math.Floor(ratePerHour * 12), s.Wallet.Get(Currencies.Biomass) - before);
        Assert.False(e.Execute(ref s, new ClaimPatrol(), T0 + 32 * Hour).Ok, "nothing accrued right after a claim");
    }

    [Fact]
    public void QuickPatrol_ThreeTimesADay_For15Stamina_ThreeHoursEach()
    {
        var (e, s) = Player(20);
        s.Wallet.Add(Currencies.Stamina, 100);
        long t = T0 + 60_000;
        double ratePerHour = e.Content.PatrolRates(20).Find(kv => kv.Key == Currencies.Ore).Value;
        for (int i = 0; i < 3; i++)
        {
            long stamina = s.Wallet.Get(Currencies.Stamina), ore = s.Wallet.Get(Currencies.Ore);
            var r = e.Execute(ref s, new QuickPatrol(), t);
            Assert.True(r.Ok, r.Error);
            Assert.Equal(15, stamina - s.Wallet.Get(Currencies.Stamina));
            Assert.Equal((long)System.Math.Floor(ratePerHour * 3), s.Wallet.Get(Currencies.Ore) - ore);
        }
        Assert.False(e.Execute(ref s, new QuickPatrol(), t).Ok, "a fourth quick patrol the same day is refused");
        Assert.True(e.Execute(ref s, new QuickPatrol(), t + 24 * Hour).Ok, "the next day has three again");
    }

    [Fact]
    public void EveryMainLevel_RaisesTheIncomePerHour()
    {
        var c = new ContentDb();
        for (int level = 1; level < 600; level++)
        {
            var now = c.PatrolRates(level); var next = c.PatrolRates(level + 1);
            for (int i = 0; i < now.Count; i++) Assert.True(next[i].Value > now[i].Value, $"{now[i].Key} at level {level}");
        }
    }

    [Fact]
    public void Locked_BeforeItsLevel()
    {
        var e = Engine();
        var s = NewLockedPlayer(e);
        Assert.False(PatrolSystem.Unlocked(s, e.Content));
        Assert.False(e.Execute(ref s, new ClaimPatrol(), T0 + 5 * Hour).Ok);
    }
}
