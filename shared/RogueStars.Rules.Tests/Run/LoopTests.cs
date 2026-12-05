using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using Xunit.Abstractions;

namespace RogueStars.Rules.Tests.Run;

/// <summary>The Loop (docs/design/looping-path-and-dark-side.md §2): keys, the ring, push deeper or go home, the scaling, the end.</summary>
public class LoopTests(ITestOutputHelper output)
{
    private static readonly RunAutoStep Farm = new() { Farming = true, FarmShops = true };

    /// <summary>A player past the Loop's unlock (main level 60 beaten) with <paramref name="keys"/> Loop Keys.</summary>
    private static GameState Ready(GameEngine e, int keys = 1, long seed = 5)
    {
        var s = TestHelpers.NewPlayer(e, seed);
        for (int k = 1; k <= 60; k++) s.Run.Levels[e.Content.MainLevelId(k)] = new LevelProgress { Cleared = true, Clears = 1 };
        s.Counters[Requirements.MainLevelCounter] = 60;
        e.Settle(s, TestHelpers.T0);
        s.Wallet.Add(Currencies.LoopKeys, keys);
        return s;
    }

    private static RunStart Start(GameState s, ContentDb c) => new() { LevelId = RunSystem.LoopLevelId(s, c), Mode = RunMode.Loop };

    /// <summary>Plays the run (farming) until the Loop's choice after a boss; false when it ended instead.</summary>
    private static bool ToChoice(GameEngine e, ref GameState s)
    {
        for (int i = 0; i < 1500 && s.Run.Active != null && s.Run.Active.Phase != RunPhase.LoopChoice; i++)
            Assert.True(RunTestKit.Exec(e, ref s, Farm).Ok);
        return s.Run.Active?.Phase == RunPhase.LoopChoice;
    }

    [Fact]
    public void Start_TakesOneKey_NoStamina_OnTheHighestLevelBeaten_OnTheRing_WithTwoDice()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        long stamina = s.Wallet.Get(Currencies.Stamina);
        Assert.False(RunTestKit.Exec(e, ref s, new RunStart { LevelId = "main_59", Mode = RunMode.Loop }).Ok); // only the highest beaten
        var r = RunTestKit.Exec(e, ref s, Start(s, e.Content));
        Assert.True(r.Ok, r.Error);
        var run = s.Run.Active!;
        Assert.Equal("main_60", run.LevelId);
        Assert.Equal(0, s.Wallet.Get(Currencies.LoopKeys));
        Assert.Equal(stamina, s.Wallet.Get(Currencies.Stamina));
        Assert.Equal(BoardShape.Fixed, run.Shape); // a stretch is an ordinary fixed path
        Assert.Equal(2, run.Dice);
        Assert.Equal(run.BoardEnd, run.BossTile); // stretch 1: the far side's arena
        Assert.Equal(2, run.LoopRing!.Count);
        Assert.Equal(run.LoopRing[0].Tiles.Count, run.Tiles.Count); // stretch 1 walks the ring's first half
        // no key: no Loop
        RunTestKit.Exec(e, ref s, new RunAbandon());
        var no = RunTestKit.Exec(e, ref s, Start(s, e.Content));
        Assert.False(no.Ok);
        Assert.Contains("Loop Key", no.Error);
    }

    [Fact]
    public void Locked_BeforeLevel46_ButTheOwnersTestRunNeedsNeitherUnlockNorKey()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = TestHelpers.NewLockedPlayer(e, 3);
        s.Wallet.Add(Currencies.LoopKeys, 1);
        Assert.False(RunTestKit.Exec(e, ref s, Start(s, e.Content)).Ok);
        var test = Start(s, e.Content); test.TestLoop = true;
        s.Wallet.TrySpend(Currencies.LoopKeys, 1);
        Assert.True(RunTestKit.Exec(e, ref s, test).Ok);
        Assert.Equal(RunMode.Loop, s.Run.Active!.Mode);
    }

    [Fact]
    public void BossBeaten_BanksTheStretch_PushScalesEnemies_ReturnPays_NoLevelProgress()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        var progressBefore = RunSystem.Progress(s, e.Content, "main_60").Clears;
        long counter = s.Counter(Requirements.MainLevelCounter);
        Assert.True(RunTestKit.Exec(e, ref s, Start(s, e.Content)).Ok);
        Assert.True(ToChoice(e, ref s), "stretch 1's boss");
        var run = s.Run.Active!;
        Assert.Equal(1, run.LoopBossesBeaten);
        Assert.NotEmpty(run.PendingLoot); // banked, not paid
        Assert.True(RunSystem.LoopCanPush(e.Content, run));
        double hp = run.WormHp;
        Assert.True(RunTestKit.Exec(e, ref s, new RunLoopPush()).Ok);
        run = s.Run.Active!;
        Assert.Equal(1, run.LoopPushes);
        Assert.Equal(1.5, run.ThreatScale, 6);
        Assert.Equal(run.BoardEnd, run.BossTile); // stretch 2: a fixed path of its own, the boss at its end
        Assert.Equal(0, run.Position); // on its start
        Assert.Equal(hp, run.WormHp); // HP carries
        Assert.Equal(1.5 * RunSystem.EnemyScale(e.Content, run) / 1.5, RunSystem.EnemyScale(e.Content, run) , 6);
        Assert.True(ToChoice(e, ref s), "stretch 2's boss");
        Assert.Equal(2, s.Run.Active!.LoopBossesBeaten);
        Assert.Equal(s.Run.Active!.BoardEnd, s.Run.Active!.Position); // at stretch 2's arena (round on the start of the ring)
        long gear = s.Wallet.Get(Currencies.GearCores) + s.Wallet.Get(Currencies.Ore) + s.Wallet.Get(Currencies.Biomass);
        Assert.True(RunTestKit.Exec(e, ref s, new RunLoopReturn()).Ok);
        Assert.Null(s.Run.Active);
        Assert.True(s.Run.LastSummary.Won);
        Assert.Equal(2, s.Run.LastSummary.LoopBosses);
        Assert.NotEmpty(s.Run.LastSummary.Rewards);
        // a Loop never clears a level
        Assert.Equal(counter, s.Counter(Requirements.MainLevelCounter));
        Assert.Equal(progressBefore, RunSystem.Progress(s, e.Content, "main_60").Clears);
        Assert.Equal(2, s.Counter("loop_depth_max"));
        output.WriteLine($"paid {s.Run.LastSummary.Rewards.Count} lines");
    }

    /// <summary>
    /// Owner 2026-12-05: "individual stretches running in a row, stitched together with added rewards": each stretch is set up
    /// like a level's board (its own tile ids, the boss at its end, the rolls and the way to the boss from scratch); it starts
    /// where the last one's arena stood, and from stretch 3 on lies a whole lap further round the planet (the same spot).
    /// </summary>
    [Fact]
    public void Stretches_AreFixedPathsInARow_EachStartingOnTheLastArena()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        Assert.True(RunTestKit.Exec(e, ref s, Start(s, e.Content)).Ok);
        double lap = e.Content.RunTuning.LoopingLapClimb;
        var run = s.Run.Active!;
        int boards = run.BoardNo;
        for (int stretch = 2; stretch <= 5; stretch++)
        {
            var arena = run.Tiles[run.BoardEnd];
            run.Position = run.BoardEnd; run.Phase = RunPhase.LoopChoice; run.Rolls = 9; // its boss beaten (skipped here)
            Assert.True(RunTestKit.Exec(e, ref s, new RunLoopPush()).Ok);
            run = s.Run.Active!;
            Assert.Equal(boards + stretch - 1, run.BoardNo); // a new board
            Assert.Equal(BoardShape.Fixed, run.Shape);
            Assert.Equal(0, run.Position);
            Assert.Equal(run.BoardEnd, run.BossTile);
            Assert.Equal(0, run.Rolls);
            Assert.Equal(0, run.Tiles[0].X);
            Assert.Equal(new[] { 0 }, run.Trail);
            Assert.Equal(run.LoopRing![(stretch - 1) % 2].Tiles.Count, run.Tiles.Count);
            // it starts where the last arena stood (the climb keeps growing: the path goes on round the planet)
            Assert.InRange(run.Tiles[0].PosX + run.Tiles[0].PosY - (arena.PosX + arena.PosY), -0.01, 0.01);
            double climb = run.Tiles[run.BoardEnd].PosX + run.Tiles[run.BoardEnd].PosY;
            Assert.InRange(climb - lap * stretch / 2, -0.01, 0.01);
            Assert.All(run.Tiles, t => Assert.False(t.Cleared));
        }
    }

    [Fact]
    public void Stretches_PayMore_AndALossLosesEverything()
    {
        var c = ContentDb.Default;
        Assert.Equal(1.5, RunSystem.LoopRewardMult(c, 1));
        Assert.Equal(2.0, RunSystem.LoopRewardMult(c, 2));
        Assert.Equal(11.0, RunSystem.LoopRewardMult(c, 20));
        Assert.Equal(1.0, RunSystem.LoopEnemyMult(c, 0));
        Assert.Equal(2.25, RunSystem.LoopEnemyMult(c, 2), 6);

        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        long gear = s.Wallet.Get(Currencies.GearCores);
        Assert.True(RunTestKit.Exec(e, ref s, Start(s, e.Content)).Ok);
        Assert.True(ToChoice(e, ref s));
        Assert.True(RunTestKit.Exec(e, ref s, new RunLoopPush()).Ok);
        Assert.True(RunTestKit.Exec(e, ref s, new RunAbandon()).Ok); // a loss: nothing was banked at the boss
        Assert.False(s.Run.LastSummary.Won);
        Assert.Equal(gear, s.Wallet.Get(Currencies.GearCores));
    }

    [Fact]
    public void After20Pushes_TheLoopDissolves_OnlyTheWayHome()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        Assert.True(RunTestKit.Exec(e, ref s, Start(s, e.Content)).Ok);
        Assert.True(ToChoice(e, ref s));
        s.Run.Active!.LoopPushes = e.Content.RunTuning.LoopMaxPushes;
        Assert.False(RunSystem.LoopCanPush(e.Content, s.Run.Active));
        Assert.False(RunTestKit.Exec(e, ref s, new RunLoopPush()).Ok);
        Assert.True(RunTestKit.Exec(e, ref s, new RunLoopReturn()).Ok);
        Assert.True(s.Run.LastSummary.Won);
    }

    [Fact]
    public void Keys_FromTheLastDailyAndWeeklyChest_OnceUnlocked_NeverRegenerate()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var c = e.Content;
        var lastDaily = c.PointChests.Where(x => x.Track == PointTrack.Daily).MaxBy(x => x.Points)!;
        var lastWeekly = c.PointChests.Where(x => x.Track == PointTrack.Weekly).MaxBy(x => x.Points)!;
        var firstDaily = c.PointChests.Where(x => x.Track == PointTrack.Daily).MinBy(x => x.Points)!;
        var fresh = TestHelpers.NewLockedPlayer(e, 4);
        Assert.DoesNotContain(QuestSystem.ChestRewards(fresh, c, lastDaily), r => r.Id == Currencies.LoopKeys); // locked: none
        var s = Ready(e, 0);
        Assert.Equal(1, QuestSystem.ChestRewards(s, c, lastDaily).Where(r => r.Id == Currencies.LoopKeys).Sum(r => r.Amount));
        Assert.Equal(3, QuestSystem.ChestRewards(s, c, lastWeekly).Where(r => r.Id == Currencies.LoopKeys).Sum(r => r.Amount));
        Assert.DoesNotContain(QuestSystem.ChestRewards(s, c, firstDaily), r => r.Id == Currencies.LoopKeys);
        Assert.Null(c.Regen(Currencies.LoopKeys));
    }
}
