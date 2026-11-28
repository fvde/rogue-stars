using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// The boss on the board (owner playtest 2026-11-28, GDD §3.3): the boss hovers over a tile ahead of the worm whose place is
/// the awakening meter read as a distance (RunSystem.BossColumnFor); the per-roll growth keeps it in place, awakening
/// effects move it forward and back; reaching its tile (ending on it or passing it) starts the fight and the tile's own
/// content is ignored; it never stands on a fork arm, behind the worm or on a miniboss lair.
/// </summary>
public class BossOnBoardTests
{
    private static ActiveRun Line(GameEngine e, ref GameState s, int length, string tile = "empty")
    {
        var run = s.Run.Active!;
        RunTestKit.LineBoard(run, Enumerable.Repeat(tile, length).ToArray());
        return run;
    }

    /// <summary>The meter value that puts the boss's column at <paramref name="col"/> before the first roll.</summary>
    private static double MeterFor(ContentDb c, ActiveRun run, double col) =>
        100 - col / RunSystem.StepsPerRoll(run) * RunSystem.AwakeningPerRoll(c, run);

    [Fact]
    public void AtRunStart_TheBossHoversAhead_WhereTheWormIsExpectedWhenTheMeterIsFull()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = s.Run.Active!;
        var c = e.Content;
        double per = RunSystem.AwakeningPerRoll(c, run);
        double expected = RunSystem.StepsPerRoll(run) * Math.Min(run.MaxRolls, 100 / per);
        Assert.Equal((int)Math.Round(expected), run.BossColumn);
        Assert.True(run.BossTile > 0);
        Assert.DoesNotContain(run.BossTile, run.Trail);
        Assert.True(run.Tiles[run.BossTile].X >= run.BossColumn);
        Assert.InRange(run.BossColumn, 60, 100); // ~22 rolls of one die
    }

    [Fact]
    public void PerRollGrowth_KeepsTheBossInPlace_TheWormWalksTowardsIt()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        Line(e, ref s, 200);
        Assert.True(RunTestKit.Exec(e, ref s, new RunRoll()).Ok);
        var run = s.Run.Active!;
        int tile = run.BossTile, before = run.Position;
        Assert.True(tile > run.Position);
        for (int i = 0; i < 6; i++)
        {
            Assert.True(RunTestKit.Exec(e, ref s, new RunRoll()).Ok);
            run = s.Run.Active!;
            Assert.Equal(tile, run.BossTile);
        }
        Assert.True(run.Position > before);
        Assert.True(run.Awakening > 25); // the meter still fills (its 25 / 50 / 75 actions fire as before)
    }

    [Fact]
    public void AwakeningEffects_MoveTheBoss_ForwardAndBack()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = Line(e, ref s, 200);
        var c = e.Content;
        run.Awakening = 30;
        RunSystem.SyncBoss(c, run);
        int start = run.Tiles[run.BossTile].X;
        double steps = RunSystem.StepsPerRoll(run) / RunSystem.AwakeningPerRoll(c, run);

        RunSystem.AddAwakening(RunTestKit.Ctx(e, s), run, 10); // "the boss stirs": +10 awake
        RunSystem.SyncBoss(c, run);
        int closer = run.Tiles[run.BossTile].X;
        Assert.InRange(start - closer, Math.Floor(10 * steps) - 1, Math.Ceiling(10 * steps) + 1);

        RunSystem.AddAwakening(RunTestKit.Ctx(e, s), run, -20); // Rites "boss awakening −20"
        RunSystem.SyncBoss(c, run);
        int back = run.Tiles[run.BossTile].X;
        Assert.True(back > start, "drained below the start: further away than at the start");

        run.AwakeningReductionPct += 25; // "the boss awakens 25% slower"
        RunSystem.SyncBoss(c, run);
        Assert.True(run.Tiles[run.BossTile].X > back);
    }

    [Fact]
    public void ReachingTheBoss_StartsTheFight_AndItsTileContentIsIgnored()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = Line(e, ref s, 40);
        var c = e.Content;
        run.Tiles[4].TileId = "enemy";
        run.Awakening = MeterFor(c, run, 4);
        RunSystem.SyncBoss(c, run);
        Assert.Equal(4, run.BossTile);
        run.ExtraDiceNext = 4; // five dice: the move passes tile 4 for sure
        int battles = run.BattleCount;
        var r = RunTestKit.Exec(e, ref s, new RunRoll());
        Assert.True(r.Ok, r.Error);
        run = s.Run.Active!;
        Assert.Equal(4, run.Position);                           // the move stops on the boss's tile
        Assert.Equal(RunPhase.Encounter, run.Phase);
        Assert.Equal("boss", run.EncounterKind);
        Assert.Equal(battles, run.BattleCount);                  // the tile's enemy never fought
        Assert.DoesNotContain(r.Events, ev => ev.Type == "run_land" && ev.Args[0] == "4");
        var f = RunTestKit.Exec(e, ref s, new RunEncounter());
        Assert.True(f.Ok, f.Error);
        Assert.Contains(f.Events, ev => ev.Type == "run_boss_fight");
        Assert.True(s.Run.LastSummary.Won);
    }

    [Fact]
    public void AnAwakeningJumpPastTheWorm_BringsTheBossToTheWorm_AfterTheMove()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = Line(e, ref s, 200);
        var c = e.Content;
        Assert.True(RunTestKit.Exec(e, ref s, new RunRoll()).Ok);
        run = s.Run.Active!;
        Assert.Equal(RunPhase.AwaitRoll, run.Phase);
        // a big awakening gain (scaled below a full meter) whose place lies behind the worm: the boss comes to it
        run.Awakening = 60;
        run.Rolls = 0;
        run.BossColumn = -1;
        run.BossTile = -1;
        int pos = run.Position;
        run.Awakening = MeterFor(c, run, run.Tiles[pos].X - 1);
        RunSystem.SyncBoss(c, run);
        Assert.True(run.BossTile > pos, "placed at least one step ahead");
        run.StepPenaltyNext = 50; // a one-step move: the worm lands right before / on the boss
        Assert.True(RunTestKit.Exec(e, ref s, new RunRoll()).Ok);
        run = s.Run.Active!;
        Assert.Equal(RunPhase.Encounter, run.Phase);
        Assert.Equal(run.Position, run.BossTile);
    }

    [Fact]
    public void TheBoss_NeverStandsOnAForkArm_OrAMinibossLair()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = Line(e, ref s, 40);
        var c = e.Content;
        RunTestKit.SideArm(run, 5, 12, 6); // tiles 6..11 and the side arm are the fork's two ways, 12 the join
        run.Awakening = MeterFor(c, run, 8);
        RunSystem.SyncBoss(c, run);
        Assert.Equal(12, run.BossTile);

        run.Tiles[14].TileId = "miniboss";
        run.BossColumn = -1;
        run.Awakening = MeterFor(c, run, 14);
        RunSystem.SyncBoss(c, run);
        Assert.Equal(15, run.BossTile);
    }

    [Fact]
    public void TheBoardGrows_UpToTheBoss_FromItsOwnStream()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = s.Run.Active!;
        Assert.True(run.Tiles[run.BoardEnd].X > run.BossColumn);
        // the board's stream is its own: growing the board never moves the run's dice / battle stream
        ulong probe = run.Rng.Fork("probe").NextULong();
        RunSystem.BossTileAt(e.Content, run, run.BossColumn + 200);
        Assert.Equal(probe, run.Rng.Fork("probe").NextULong());
    }
}
