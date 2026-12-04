// BALANCE TESTS — REPORT, NEVER ADJUST (owner 2026-12-04). A failure here is a finding for the owner. Never change content
// (targets, days, amounts, prices, curves, weights, unlock levels), this test's bands / thresholds / expectations, or the sim
// player's behaviour to make it pass. Report the test, actual vs expected and the cause, then wait for the owner's explicit
// decision. See docs/agent-workflow.md "Balance tests".
using RogueStars.Rules.Systems;
using RogueStars.Sim;

namespace RogueStars.Sim.Tests;

/// <summary>
/// Run mini-games in the simulator (GDD §3.6): the bot plays GAME tiles with a configurable skill (median player = Silver),
/// so the number of mini-games per run and their effect on the run economy (coins, skill rolls) stay measurable.
/// </summary>
public class MinigameSimTests
{
    private static SimPlayer Play(MinigameTier skill, int days = 7)
    {
        var p = new SimPlayer(TimeProfile.Active, SpendProfile.F2P, 4) { KeepRunLog = true, MinigameSkill = skill };
        for (int d = 0; d < days; d++) p.PlayDay(d);
        return p;
    }

    [ReportFact]
    public void Runs_PlayOneToTwoMinigames_AtTheBotsSkill()
    {
        var p = Play(MinigameTier.Silver);
        // the Alien Arcade is level-unlocked run content (GDD §16): count the runs on levels that have it
        int from = p.C.MinigameTuning.MinMainLevel;
        var runs = p.RunLog.Where(r => r.Mode != RunMode.Burrow && (r.Mode != RunMode.Normal || r.Level >= from)).ToList();
        Assert.True(runs.Count >= 10, "runs played: " + runs.Count);
        double perRun = runs.Average(r => r.Minigames);
        Assert.True(perRun >= 0.8 && perRun <= 2.0, "mini-games per run " + perRun);
        Console.WriteLine("mini-games per run " + perRun);
        Assert.All(p.RunLog, r => Assert.InRange(r.Minigames, 0, 2));
        Assert.All(p.RunLog.Where(r => r.Mode == RunMode.Normal && r.Level > 0 && r.Level < from), r => Assert.Equal(0, r.Minigames));
        // the median player is Silver: most games end Silver, the rest one tier off
        int total = p.MinigameTiers.Sum();
        Assert.Equal(runs.Sum(r => r.Minigames) + p.RunLog.Where(r => r.Mode == RunMode.Burrow).Sum(r => r.Minigames), total);
        Assert.True(p.MinigameTiers[(int)MinigameTier.Silver] > total / 2, string.Join(",", p.MinigameTiers));
        Assert.True(p.MinigameCoins > 0, $"coins {p.MinigameCoins}");
    }

    [ReportFact]
    public void BetterPlayers_EarnMoreRunCoins()
    {
        var gold = Play(MinigameTier.Gold);
        var miss = Play(MinigameTier.Miss);
        double CoinsPerGame(SimPlayer p) => (double)p.MinigameCoins / Math.Max(1, p.MinigameTiers.Sum());
        Assert.True(CoinsPerGame(gold) > 4 * CoinsPerGame(miss), $"gold {CoinsPerGame(gold):0} vs miss {CoinsPerGame(miss):0} coins per game");
        // the economy impact stays bounded: a gold player's mini-game coins are a fraction of the run's peak coins
        double peak = gold.RunLog.Average(r => (double)r.PeakCoins);
        double perRun = (double)gold.MinigameCoins / gold.RunLog.Count;
        Assert.True(perRun < peak, $"mini-game coins per run {perRun:0} vs peak run coins {peak:0}");
    }
}
