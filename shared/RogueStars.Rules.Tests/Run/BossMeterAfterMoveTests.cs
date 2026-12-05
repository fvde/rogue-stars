using RogueStars.Rules.Content;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// The boss's meter fills after each move's encounter (owner 2026-12-03: "the boss bar should fill AFTER each encounter and if
/// full, no further rolls are possible"): the roll that fills it still plays its landing first, then the boss comes.
/// </summary>
public class BossMeterAfterMoveTests
{
    [Fact]
    public void TheRollThatFillsTheMeter_PlaysItsLandingFirst_ThenTheBossComes()
    {
        var c = new ContentDb();
        var e = RunTestKit.Engine(RunTestKit.Strong(), c);
        var level = c.MainLevel(1)!;
        level.Shape = BoardShape.Circular;
        level.ClockMinibosses = false;
        var s = RunTestKit.StartRun(e, level.Id, 3);
        var run = s.Run.Active!;
        if (run.Phase == RunPhase.Signature) { RunTestKit.Exec(e, ref s, new RunPickSignature()); run = s.Run.Active!; }
        foreach (var t in run.Tiles) if (t.Id != 0) { t.TileId = "event"; t.Fixed = false; }
        double per = RunSystem.AwakeningPerRoll(c, run);
        Assert.True(per > 0);
        double full = RunSystem.MeterFull(c, run); // a loop's bar is larger (RunTuning.LoopBossMeter)
        run.Awakening = full - per / 2; // this roll fills it
        var r = RunTestKit.Exec(e, ref s, new RunRoll());
        Assert.True(r.Ok, r.Error);
        run = s.Run.Active!;
        if (run.Phase == RunPhase.ChooseBranch) // the move passes a split: either way lands on an event
        {
            Assert.True(RunTestKit.Exec(e, ref s, new RunChooseBranch { Index = 0 }).Ok);
            run = s.Run.Active!;
        }
        Assert.Equal(RunPhase.Event, run.Phase);          // the landing's event comes first
        Assert.True(run.Awakening < full, "the meter is not full while the landing plays");
        r = RunTestKit.Exec(e, ref s, new RunChooseEventOption { Index = 0 });
        Assert.True(r.Ok, r.Error);
        run = s.Run.Active!;
        // what the event led to (a draft, another pick) still belongs to this move: the meter waits for it
        for (int i = 0; i < 10 && run.Phase != RunPhase.AwaitRoll && run.Phase != RunPhase.Encounter; i++)
        {
            Assert.True(run.Awakening < full, "not full before the move's decisions are done");
            Assert.True(RunTestKit.Exec(e, ref s, new RunAutoStep { Farming = true }).Ok);
            run = s.Run.Active!;
        }
        Assert.True(run.Awakening >= full - 1e-9, $"full after the encounter: {run.Awakening:0.0} phase {run.Phase} event {run.EventId}");
        Assert.Equal(RunPhase.Encounter, run.Phase);      // no further roll: the boss comes
        Assert.Equal("boss", run.EncounterKind);
    }
}
