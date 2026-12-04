// BALANCE TESTS — REPORT, NEVER ADJUST (owner 2026-12-04). The economy numbers pinned here (reward amounts, prices, curves,
// quest targets / days, stamina costs, odds) change only on the owner's explicit decision. A failure is a finding to report
// (actual vs expected, cause, options), never a reason to edit content or the expectation. See docs/agent-workflow.md "Balance tests".
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using Xunit.Abstractions;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// Reward chests (owner 2026-12-04: "60 ore from a chest is pointless … a chest should be a big win"): a chest pays ONE of a loot
/// roll (a standard-banner pull, its Mythic odds doubling by level 500), two Medium resource rolls (ContentDb.RewardValue, a
/// random band) or 1–3 pull tokens (2 from level 100, 3 from level 250).
/// </summary>
public class RewardChestTests(ITestOutputHelper output)
{
    private static readonly ContentDb C = ContentDb.Default;

    private static GameState Player(long level)
    {
        var e = RunTestKit.Engine();
        var s = RunTestKit.StartRun(e);
        s.Counters[Requirements.MainLevelCounter] = level;
        return s;
    }

    [Fact]
    public void AChest_IsALootRoll_OrTwoResourceRolls_OrPullTokens_InThirds()
    {
        var s = Player(50);
        var rng = new Rng(7);
        int loot = 0, res = 0, tok = 0;
        for (int i = 0; i < 3000; i++)
        {
            var r = RunSystem.ChestRewards(C, s, 50, rng, out var kind);
            Assert.NotEmpty(r);
            if (kind == RunSystem.ChestPayout.Loot) { loot++; Assert.Single(r); }
            else if (kind == RunSystem.ChestPayout.Resources) { res++; Assert.True(r.Count <= 2); Assert.All(r, x => Assert.Contains(x.Id, C.RunTuning.RewardChestCurrencies)); }
            else { tok++; Assert.Single(r); Assert.Equal(1, r[0].Amount); }
        }
        output.WriteLine($"loot {loot} resources {res} tokens {tok}");
        foreach (var n in new[] { loot, res, tok }) Assert.InRange(n, 850, 1150);
    }

    [Theory]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(249, 2)]
    [InlineData(250, 3)]
    public void PullTokens_UpTo2From100_UpTo3From250(long level, long most)
    {
        var s = Player(level);
        var rng = new Rng(3);
        long max = 0;
        for (int i = 0; i < 2000; i++)
            foreach (var r in RunSystem.ChestRewards(C, s, level, rng, out var kind))
                if (kind == RunSystem.ChestPayout.Tokens) max = Math.Max(max, r.Amount);
        Assert.Equal(most, max);
    }

    [Fact]
    public void TheLootRoll_IsAStandardBannerPull_ItsMythicOddsDoubleByLevel500()
    {
        var def = C.GachaConfig.Types[GachaType.Part];
        double Share(long level)
        {
            var rng = new Rng(11); int m = 0; const int N = 40000;
            for (int i = 0; i < N; i++) if (C.PartsConfig.Defs.TryGetValue(RunSystem.ChestPull(def, level, 500, rng)!.Id, out var p) && p.Rarity >= PartRarity.Mythic) m++;
            return (double)m / N;
        }
        double total = def.Tiers.Sum(t => t.Weight), banner = def.Tiers.Where(t => t.Tier == Rarity.Mythic).Sum(t => t.Weight) / total;
        double at1 = Share(1), at500 = Share(500), at1000 = Share(1000);
        output.WriteLine($"banner Mythic {banner:P2}: level 1 {at1:P2}, 500 {at500:P2}, 1000 {at1000:P2}");
        Assert.InRange(at1, banner * 0.85, banner * 1.15);
        Assert.InRange(at500 / at1, 1.7, 2.3);
        Assert.InRange(at1000 / at500, 0.85, 1.15); // capped at double
    }

    [Fact]
    public void ResourceRolls_AreMediumRewards_InTheirBand_RoundNumbers()
    {
        output.WriteLine("level | Medium Biomass | completion Biomass");
        foreach (long level in new long[] { 1, 10, 50, 100, 250, 500 })
        {
            var s = Player(level);
            var rng = new Rng(5);
            double medium = C.RewardValue(level, Currencies.Biomass, RewardSize.Medium);
            output.WriteLine($"{level} | {medium:0} | {C.MainLevel((int)level)!.CompletionRewards.Where(r => r.Id == Currencies.Biomass).Sum(r => r.Amount)}");
            for (int i = 0; i < 600; i++)
                foreach (var r in RunSystem.ChestRewards(C, s, level, rng, out var kind))
                {
                    if (kind != RunSystem.ChestPayout.Resources) continue;
                    double v = C.RewardValue(level, r.Id, RewardSize.Medium), band = C.RewardValues.ChestBandPct / 100;
                    Assert.Contains(r.Id, C.RunTuning.RewardChestCurrencies);
                    Assert.True(r.Amount < 10 || r.Amount % 5 == 0, r.Id + " " + r.Amount);
                    Assert.InRange(r.Amount, Math.Floor(v * (1 - band)) - 500, Math.Ceiling(v * (1 + band)) + 500); // rounding steps up to 500
                }
        }
        Assert.Equal(0, RunSystem.NiceAmount(0.3));
        Assert.Equal(45, RunSystem.NiceAmount(46));
        Assert.Equal(1250, RunSystem.NiceAmount(1262));
    }

    [Fact]
    public void AnEventChest_PaysIntoThePendingLoot()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = s.Run.Active!;
        RunTestKit.LineBoard(run, Enumerable.Repeat("treasure", 12).Concat(Enumerable.Repeat("empty", 30)).ToArray()); // any roll lands on a pod
        Assert.True(RunTestKit.Exec(e, ref s, new RunRoll()).Ok);
        Assert.Equal(RunPhase.Event, s.Run.Active!.Phase);
        // the pod offers one rolled price and Leave (owner 2026-12-03): take the price
        Assert.Equal(2, s.Run.Active!.EventOffer.Count);
        int before = s.Run.Active!.PendingLoot.Count;
        Assert.True(RunTestKit.Exec(e, ref s, new RunChooseEventOption { Index = s.Run.Active!.EventOffer[0] }).Ok);
        Assert.True(s.Run.Active!.PendingLoot.Count >= before + 2, "two chests, each at least one reward");
    }
}
