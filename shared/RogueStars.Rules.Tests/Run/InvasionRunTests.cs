using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Tests.Run;

/// <summary>Invasions v2 (docs/design/invasions.md): three battles with picks between, flee or fight on, tiers, no reward on a loss.</summary>
public class InvasionRunTests
{
    private const long T0 = TestHelpers.T0;

    private static GameState Ready(GameEngine e, int mainLevel = 50)
    {
        var s = TestHelpers.NewPlayer(e);
        s.Flags.Add(Features.DevUnlockAllFlag);
        s.Counters[Requirements.MainLevelCounter] = mainLevel;
        s.LiveOps.ServerInvasions.Add(new ServerInvasion { OccurrenceId = "rust_swarm@1", InvasionId = "rust_swarm", StartMs = T0 - 1000, EndMs = T0 + 3_600_000 });
        s.Wallet.Add(Currencies.InvasionAttempts, 3);
        return s;
    }

    private static void PickAll(GameEngine e, ref GameState s, List<int> rarities)
    {
        while (s.Run.Active is { Phase: RunPhase.Draft or RunPhase.Signature } run)
        {
            if (run.Phase == RunPhase.Signature) { Assert.True(RunTestKit.Exec(e, ref s, new RunPickSignature()).Ok); continue; }
            rarities.Add(run.RarityDraft);
            Assert.Equal(3, run.DraftOffer.Count);
            Assert.True(RunTestKit.Exec(e, ref s, new RunDraftPick { SkillId = run.DraftOffer[0] }).Ok);
        }
    }

    /// <summary>Plays events with their default option until the next decision that is not an event.</summary>
    private static void Events(GameEngine e, ref GameState s)
    {
        for (int i = 0; i < 6 && s.Run.Active is { Phase: RunPhase.Event }; i++)
            Assert.True(RunTestKit.Exec(e, ref s, new RunAutoStep { Farming = true }).Ok);
    }

    [Fact]
    public void FullClear_PicksThreeTwoOne_ScalesToTheLevel_ScoresAndPays()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        var start = RunTestKit.Exec(e, ref s, new RunStart { LevelId = RunSystem.InvasionLevelId(s, e.Content), Mode = RunMode.Invasion, InvasionTier = 0 });
        Assert.True(start.Ok, start.Error);
        Assert.Equal(1, s.Counter("runs_started_invasion")); // one Invasion Attempt spent (the daily top-up settles first)
        Assert.Equal("main_50", s.Run.Active!.LevelId);
        var picks = new List<int>();
        PickAll(e, ref s, picks);
        Assert.Equal(RunPhase.InvasionChoice, s.Run.Active!.Phase); // battle 1 won: flee or fight on
        Assert.Equal(10, s.Run.Active!.InvasionScore);
        Assert.True(RunTestKit.Exec(e, ref s, new RunInvasionFightOn()).Ok);
        for (int k = 0; k < 4 && s.Run.Active is { Phase: RunPhase.Event or RunPhase.Draft }; k++) { Events(e, ref s); PickAll(e, ref s, picks); }
        Assert.Equal(RunPhase.InvasionChoice, s.Run.Active!.Phase); // the miniboss won
        Assert.Equal(40, s.Run.Active!.InvasionScore);
        Assert.True(RunTestKit.Exec(e, ref s, new RunInvasionFightOn()).Ok);
        for (int k = 0; k < 4 && s.Run.Active is { Phase: RunPhase.Event or RunPhase.Draft }; k++) { Events(e, ref s); PickAll(e, ref s, picks); }
        Assert.Null(s.Run.Active); // the boss beaten: the attempt is over
        Assert.Equal(new[] { 0, 0, 0, 3, 3, 4 }, picks.ToArray()); // 3 Common, 2 Legendary, 1 Mythic
        Assert.Equal(100, s.Counter(RunSystem.InvasionScoreCounter));
        Assert.True(s.Run.LastSummary!.Won);
        Assert.Equal(0, RunSystem.Progress(s, e.Content, "main_50").Clears); // no campaign progress
    }

    [Fact]
    public void Flee_KeepsLootAndScore_ALoss_EndsWithNothing_NoRevive()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        Assert.True(RunTestKit.Exec(e, ref s, new RunStart { LevelId = RunSystem.InvasionLevelId(s, e.Content), Mode = RunMode.Invasion, InvasionTier = 0 }).Ok);
        PickAll(e, ref s, new List<int>());
        Assert.True(RunTestKit.Exec(e, ref s, new RunInvasionFlee()).Ok); // flee
        Assert.Null(s.Run.Active);
        Assert.Equal(10, s.Counter(RunSystem.InvasionScoreCounter));

        var weak = RunTestKit.Engine(RunTestKit.Weak());
        var w = Ready(weak);
        Assert.True(RunTestKit.Exec(weak, ref w, new RunStart { LevelId = RunSystem.InvasionLevelId(w, weak.Content), Mode = RunMode.Invasion, InvasionTier = 0 }).Ok);
        PickAll(weak, ref w, new List<int>());
        Assert.Equal(RunPhase.Defeated, w.Run.Active!.Phase);
        Assert.Equal(RunDecision.GiveUp, RunSystem.Decision(weak.Content, w.Run.Active));
        w.Wallet.Add(Currencies.Diamonds, 10_000);
        Assert.False(RunTestKit.Exec(weak, ref w, new RunRevive { Method = ReviveMethod.Diamonds }).Ok);
        Assert.True(RunTestKit.Exec(weak, ref w, new RunAbandon()).Ok);
        Assert.Equal(0, w.Counter(RunSystem.InvasionScoreCounter));
    }

    [Fact]
    public void Tiers_UnlockByLevel_AndMultiplyScore()
    {
        var c = ContentDb.Default;
        Assert.Equal(new[] { "Invasion", "Fierce Invasion", "Brutal Invasion", "Nightmare Invasion" }, c.InvasionRuns.Tiers.Select(t => t.Name));
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e, 60);
        Assert.False(RunTestKit.Exec(e, ref s, new RunStart { LevelId = RunSystem.InvasionLevelId(s, e.Content), Mode = RunMode.Invasion, InvasionTier = 1 }).Ok);
        s.Counters[Requirements.MainLevelCounter] = 100;
        Assert.True(RunTestKit.Exec(e, ref s, new RunStart { LevelId = RunSystem.InvasionLevelId(s, e.Content), Mode = RunMode.Invasion, InvasionTier = 2 }).Ok);
        PickAll(e, ref s, new List<int>());
        Assert.Equal(10 * c.InvasionRuns.Tiers[2].RewardMult, s.Run.Active!.InvasionScore);
    }

    [Fact]
    public void NoInvasionRunning_NoStart_NoDice()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = Ready(e);
        s.LiveOps.ServerInvasions.Clear();
        Assert.False(RunTestKit.Exec(e, ref s, new RunStart { LevelId = RunSystem.InvasionLevelId(s, e.Content), Mode = RunMode.Invasion }, T0 + 4 * 24 * 3_600_000L).Ok);
    }
}
