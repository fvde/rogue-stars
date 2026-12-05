// BALANCE TESTS — REPORT, NEVER ADJUST (owner 2026-12-04). A failure here is a finding for the owner. Never change content,
// this test's bands / thresholds / expectations, or the sim player's behaviour to make it pass. See docs/agent-workflow.md.
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using RogueStars.Sim;
using Xunit.Abstractions;

namespace RogueStars.Sim.Tests;

/// <summary>
/// LoopDepth (docs/design/looping-path-and-dark-side.md §2.4): the 60-day Active F2P and Whale accounts play The Loop with the
/// bot's push policy (push while the worm won the last boss with ≥ SimPlayer.LoopPushHpPct % HP left). The guard: no sim
/// player ever continues a Loop more than 10 times (more would mean a game-breaking, infinitely scaling build).
/// </summary>
public class LoopDepthTests(ITestOutputHelper output)
{
    private const int MaxContinues = 10;

    private static IEnumerable<(string name, SimResult r)> Accounts() =>
        new[] { ("Active F2P", ProgressionGuardTests.F2p.Value), ("Active Whale", ProgressionGuardTests.Whale.Value) };

    [Fact]
    public void NoSimPlayer_ContinuesALoopMoreThan10Times()
    {
        int loops = 0;
        foreach (var (name, r) in Accounts())
        {
            var runs = r.RunLog.Where(x => x.Mode == RunMode.Loop).ToList();
            loops += runs.Count;
            if (runs.Count == 0) { output.WriteLine($"{name}: no Loop played"); continue; }
            int deepest = runs.Max(x => x.LoopPushes);
            output.WriteLine($"{name}: {runs.Count} Loops from day {runs.Min(x => x.Day)}, won (went home) {runs.Count(x => x.Won)}, lost {runs.Count(x => !x.Won)}, "
                + $"bosses avg {runs.Average(x => x.LoopBosses):0.0} max {runs.Max(x => x.LoopBosses)}, continues max {deepest}");
            var byDepth = runs.GroupBy(x => x.LoopBosses).OrderBy(g => g.Key).Select(g => g.Key + " bosses ×" + g.Count());
            output.WriteLine("  depth: " + string.Join(", ", byDepth));
            // context: the same account's normal runs over the same days (the Loop starts at its highest level beaten)
            var normal = r.RunLog.Where(x => x.Mode == RunMode.Normal && x.Day >= runs.Min(y => y.Day)).ToList();
            if (normal.Count > 0) output.WriteLine($"  normal runs from that day: {normal.Count}, won {normal.Count(x => x.Won) * 100.0 / normal.Count:0}%, boss reached {normal.Count(x => x.BossReached) * 100.0 / normal.Count:0}%");
            var stretch1 = runs.Count(x => x.LoopBosses > 0) * 100.0 / runs.Count;
            output.WriteLine($"  Loops past boss 1: {stretch1:0}%");
            Assert.True(deepest <= MaxContinues, $"{name}: a Loop continued {deepest} times (limit {MaxContinues})");
        }
        Assert.True(loops > 0, "the sim players play the Loop (keys from the last daily / weekly chests after level 46)");
    }

    [ReportFact]
    public void Report_RewardsPerKey()
    {
        foreach (var (name, r) in Accounts())
        {
            var runs = r.RunLog.Where(x => x.Mode == RunMode.Loop).ToList();
            if (runs.Count == 0) continue;
            var paid = runs.SelectMany(x => x.Granted).Where(g => g.Kind == RewardKinds.Currency).GroupBy(g => g.Id)
                .Select(g => g.Key + " " + (g.Sum(x => x.Amount) / (double)runs.Count).ToString("0")).ToList();
            output.WriteLine($"{name}: per key: " + string.Join(", ", paid));
            output.WriteLine($"  minutes per Loop {runs.Average(x => x.Minutes):0.0}");
        }
    }
}
