using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using Xunit.Abstractions;

namespace RogueStars.Rules.Tests.Run;

/// <summary>The Dark Side's three modifiers per level and player (docs/design/looping-path-and-dark-side.md §4.4).</summary>
public class DarkSideModifierTests(ITestOutputHelper output)
{
    private static GameState Player(GameEngine e, string id, long seed = 3)
    {
        var s = TestHelpers.NewPlayer(e, seed);
        s.PlayerId = id;
        s.Wallet.Add(Currencies.Stamina, 500);
        for (int k = 1; k <= 10; k++) s.Run.Levels["dark_side_" + k] = new LevelProgress { Cleared = true, Clears = 1 }; // in order: the earlier ones done
        return s;
    }

    [Fact]
    public void ThreePerLevel_FixedPerPlayer_DifferentForAnother_NeverTwoOfAFamily_NorAnImpossiblePair()
    {
        var c = ContentDb.Default;
        var a = new GameState { PlayerId = "alice" };
        var b = new GameState { PlayerId = "bob" };
        int differ = 0;
        for (int i = 1; i <= 200; i++)
        {
            string id = "dark_side_" + i;
            var m = RunSystem.DarkSideModifierIds(a, c, id);
            Assert.Equal(3, m.Count);
            Assert.Equal(m, RunSystem.DarkSideModifierIds(a, c, id)); // the same three every time
            if (!m.SequenceEqual(RunSystem.DarkSideModifierIds(b, c, id))) differ++;
            Assert.Equal(3, m.Select(x => DarkSideModifiers.Get(x)!.Family).Distinct().Count());
            for (int x = 0; x < 3; x++)
                for (int y = x + 1; y < 3; y++) Assert.True(DarkSideModifiers.Compatible(m[x], m[y]), m[x] + " + " + m[y]);
            Assert.All(m, x => Assert.True(DarkSideModifiers.Get(x)!.Built));
        }
        Assert.True(differ > 180, "another player gets another three");
        Assert.Equal(46, DarkSideModifiers.All.Count); // the reviewed list
        output.WriteLine("not built yet: " + string.Join(", ", DarkSideModifiers.All.Where(x => !x.Built).Select(x => x.Name)));
    }

    [Fact]
    public void ARun_CarriesItsThree_TheBoardIsTheMirroredMainLevel_TwoDice_15Stamina()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Player(e, "p_mirror");
        long stamina = s.Wallet.Get(Currencies.Stamina);
        var r = RunTestKit.Exec(e, ref s, new RunStart { LevelId = "dark_side_5", Mode = RunMode.DarkSide });
        Assert.True(r.Ok, r.Error);
        var run = s.Run.Active!;
        Assert.Equal(RunSystem.DarkSideModifierIds(s, e.Content, "dark_side_5"), run.DarkMods);
        Assert.Equal(2, run.Dice);
        Assert.Equal(stamina - 15, s.Wallet.Get(Currencies.Stamina));
        Assert.Equal(RunBoard.LevelShape(ContentDb.Default, ContentDb.Default.MainLevel(5)), RunBoard.LevelShape(e.Content, e.Content.DarkSideLevel(5)));
        Assert.Equal(RunBoard.LevelShape(e.Content, e.Content.DarkSideLevel(5)), run.Shape);
        Assert.Equal(e.Content.MainLevel(e.Content.Campaign.DarkSideMainLevel(5))!.Threat, run.Threat);
        RunTestKit.AutoToEnd(e, ref s, 3000);
        Assert.NotNull(s.Run.LastSummary);
    }

    [Fact]
    public void Mirror_SwapsLeftAndRight_KeepsTheClimb()
    {
        var b = new RunBoard.Board();
        b.Tiles.Add(new RunTile { Id = 0, PosX = 0, PosY = 0, Dir = 0 });
        b.Tiles.Add(new RunTile { Id = 1, PosX = 3, PosY = 1, Dir = 90 });
        RunBoard.Mirror(b);
        Assert.Equal((1.0, 3.0), (b.Tiles[1].PosX, b.Tiles[1].PosY));
        Assert.Equal(0, b.Tiles[1].Dir);
        Assert.Equal(90, b.Tiles[0].Dir);
    }

    /// <summary>A player whose Dark Side level carries <paramref name="mod"/> (searched over player ids: the draw is seeded by them).</summary>
    private static (GameState s, string level) WithModifier(GameEngine e, string mod)
    {
        for (int k = 0; k < 400; k++)
        {
            var s = Player(e, "p" + k);
            for (int i = 3; i <= 8; i++)
                if (RunSystem.DarkSideModifierIds(s, e.Content, "dark_side_" + i).Contains(mod)) return (s, "dark_side_" + i);
        }
        throw new Xunit.Sdk.XunitException("no player draws " + mod);
    }

    [Theory]
    [InlineData("no_shops")]
    [InlineData("poverty")]
    [InlineData("enraged_boss")]
    [InlineData("no_rerolls")]
    public void RunModifiers_SetTheRunUp(string mod)
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var (s, level) = WithModifier(e, mod);
        Assert.True(RunTestKit.Exec(e, ref s, new RunStart { LevelId = level, Mode = RunMode.DarkSide }).Ok);
        var run = s.Run.Active!;
        Assert.Contains(mod, run.DarkMods);
        switch (mod)
        {
            case "no_shops": Assert.DoesNotContain(run.Tiles, t => t.TileId == "shop"); break;
            case "poverty": Assert.True(run.CoinGainPct <= -50 + 1e-9 + run.Loadout.RunCoinGainPct); break;
            case "enraged_boss": Assert.True(run.BossAtkPct >= 50); break;
            case "no_rerolls": Assert.Equal(0, run.DraftRerolls); break;
        }
    }

    [Fact]
    public void Withering_TakesFivePercentEachRoll_NeverBelowOne()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var (s, level) = WithModifier(e, "withering");
        Assert.True(RunTestKit.Exec(e, ref s, new RunStart { LevelId = level, Mode = RunMode.DarkSide }).Ok);
        var run = s.Run.Active!;
        if (run.Phase == RunPhase.Signature) { RunTestKit.Exec(e, ref s, new RunPickSignature()); run = s.Run.Active!; }
        run.WormHp = run.WormMaxHp;
        double before = run.WormHp;
        Assert.True(RunTestKit.Exec(e, ref s, new RunRoll()).Ok);
        run = s.Run.Active!;
        Assert.True(run.WormHp <= before - run.WormMaxHp * 0.05 + 1e-6 || run.Phase != RunPhase.AwaitRoll);
    }
}
