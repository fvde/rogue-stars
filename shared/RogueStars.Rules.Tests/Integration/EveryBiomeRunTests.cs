using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using RogueStars.Rules.Tests.Run;
using Xunit.Abstractions;

namespace RogueStars.Rules.Tests.Integration;

/// <summary>
/// Gameplay on every map (owner 2026-12-03: "gameplay should be 100% working on all maps, regardless of whether the specific
/// art package has already landed"): for each biome its first loop and first fixed main level (and an Overcharged run) play
/// from the start to the end — board, tiles, events, shops, minibosses, the boss fight — and the boss is beaten by a strong worm.
/// </summary>
public class EveryBiomeRunTests(ITestOutputHelper output)
{
    private static GameEngine StrongEngine(ContentDb c)
    {
        var e = new GameEngine(c) { Cloner = TestHelpers.Clone };
        var w = RunTestKit.Strong();
        e.RegisterLoadoutContributor((s, cc, now, l) =>
        {
            l.WormStats = new StatBlock();
            l.WormStats.Add(new StatMod(StatId.Hp, w.Hp));
            l.WormStats.Add(new StatMod(StatId.Atk, w.Atk));
            l.WormStats.Add(new StatMod(StatId.Def, w.Def));
            l.WormStats.Add(new StatMod(StatId.Speed, w.Speed));
        });
        return e;
    }

    public static IEnumerable<object[]> Cases()
    {
        var c = new ContentDb();
        var seen = new HashSet<(string, BoardShape)>();
        int want = c.Campaign.Biomes.Count * 2;
        for (int n = 1; n <= 5000 && seen.Count < want; n++)
        {
            var l = c.MainLevel(n);
            if (l == null) break;
            var shape = RunBoard.LevelShape(c, l);
            if (seen.Add((l.Biome, shape))) yield return new object[] { n, l.Biome, shape.ToString(), RunMode.Normal };
        }
        yield return new object[] { 8, c.MainLevel(8)!.Biome, RunBoard.LevelShape(c, c.MainLevel(8)!).ToString(), RunMode.Overcharged };
    }

    /// <summary>Every biome of the campaign has a loop and a fixed main level within reach of the test (else it is missed).</summary>
    [Fact]
    public void EveryBiome_IsCovered()
    {
        var c = new ContentDb();
        var biomes = Cases().Select(x => (string)x[1]).ToHashSet();
        foreach (var b in c.Campaign.Biomes.Where(b => b.Ready)) Assert.Contains(b.Id, biomes); // the playable biomes
    }

    /// <summary>The portals without a biome of their own (the Burrow, the Dark Side): a run starts and ends.</summary>
    [Theory]
    [InlineData("the_burrow")]
    [InlineData("dark_side")]
    public void OtherPortals_RunToTheEnd(string portal)
    {
        var c = new ContentDb();
        var e = StrongEngine(c);
        var s = TestHelpers.NewPlayer(e, 7);
        for (int k = 1; k <= 60; k++) s.Run.Levels[c.MainLevelId(k)] = new LevelProgress { Cleared = true, Clears = 1 };
        s.Counters[Requirements.MainLevelCounter] = 60; // the Burrow and the Dark Side unlocked
        s.Wallet.Add(Currencies.Stamina, 500);
        s.Wallet.Add(Currencies.BurrowKeys, 5);
        bool burrow = portal == "the_burrow";
        var level = burrow ? c.RunLevel("the_burrow_1") : c.DarkSideLevel(1);
        var start = e.Execute(ref s, new RunStart { LevelId = level.Id, Mode = burrow ? RunMode.Burrow : RunMode.DarkSide }, TestHelpers.T0);
        Assert.True(start.Ok, portal + ": " + start.Error);
        int steps = RunTestKit.AutoToEnd(e, ref s, 3000);
        output.WriteLine($"{portal} {level.Id}: {steps} steps, won {s.Run.LastSummary.Won}");
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ARunPlaysToItsBoss(int level, string biome, string shape, RunMode mode)
    {
        var c = new ContentDb();
        var e = StrongEngine(c);
        var s = TestHelpers.NewPlayer(e, 7);
        for (int k = 1; k <= level; k++)
            s.Run.Levels[c.MainLevelId(k)] = new LevelProgress { Cleared = k < level || mode == RunMode.Overcharged, OverchargedCleared = k < level, Clears = 1 };
        s.Wallet.Add(Currencies.Stamina, 500);
        var start = e.Execute(ref s, new RunStart { LevelId = c.MainLevelId(level), Mode = mode }, TestHelpers.T0);
        Assert.True(start.Ok, $"main {level} ({biome}, {shape}, {mode}): start refused: {start.Error}");
        var run = s.Run.Active!;
        Assert.True(run.Tiles.Count > 10, "a board was laid");
        int steps = RunTestKit.AutoToEnd(e, ref s, 3000);
        var sum = s.Run.LastSummary;
        output.WriteLine($"main {level} {biome} {shape} {mode}: {steps} steps, won {sum.Won}, minibosses {sum.Minibosses}");
        Assert.True(sum.Won, $"main {level} ({biome}, {shape}, {mode}): the strong worm lost or the boss never came");
    }
}
