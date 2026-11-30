using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Shaped boards on screen (owner, 2026-11-30): a loop is drawn whole with its boss oversized in the middle; a fixed path
    /// has the boss over its last tile and the boss bar shows the way along the path (no awakening); natural tiles stand where
    /// the rules put them, turned along the curve.
    /// </summary>
    public sealed class ShapedBoardUiTests
    {
        private AppFixture _f;
        private ContentDb C => _f.Service.Content;
        private GameState S => _f.Service.State;

        [SetUp] public void SetUp() { _f = new AppFixture(); RunScreen.InstantOutcomes = true; RunFx.Instant = true; }

        [TearDown]
        public void TearDown()
        {
            RunScreen.InstantOutcomes = false; RunFx.Instant = false;
            _f.Dispose();
        }

        private ActiveRun StartRun(int mainLevel, BoardShape shape)
        {
            for (int n = 1; n < mainLevel; n++) S.Run.Levels[C.MainLevelId(n)] = new LevelProgress { Cleared = true, Clears = 1 };
            S.Counters[Requirements.MainLevelCounter] = mainLevel - 1;
            var level = C.MainLevel(mainLevel);
            level.Shape = shape;
            Assert.That(_f.Service.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }).Ok, Is.True);
            var run = S.Run.Active;
            if (run.Phase == RunPhase.Signature) { Assert.That(_f.Service.ExecuteNow(new RunPickSignature { SignatureId = run.StartSignatures[0] }).Ok, Is.True); run = S.Run.Active; }
            return run;
        }

        private RunScreen Open()
        {
            _f.App.Router.Push(new RunScreen());
            var screen = (RunScreen)_f.App.Router.Current;
            screen.Frame(0.1f);
            return screen;
        }

        [Test]
        public void ALoop_IsDrawnWhole_ItsBossOversizedInTheMiddle()
        {
            var run = StartRun(3, BoardShape.Loop);
            Assert.That(run.Shape, Is.EqualTo(BoardShape.Loop));
            var world = Open().World;
            Assert.That(world.Tiles.Count, Is.EqualTo(run.Tiles.Count), "every tile of the loop is drawn");
            Assert.That(world.Boss, Is.Not.Null);
            Assert.That(world.Boss.localScale.x, Is.EqualTo(WorldBoard.LoopBossScale).Within(1e-4f));
            RunBoard.Centre(run.Tiles, out double cx, out double cy);
            Assert.That(Vector2.Distance(world.BossFocus, WorldBoard.Cell((float)cx, (float)cy)), Is.LessThan(1e-3f), "its body in the middle");
            Assert.That(world.BossTileDrawn, Is.EqualTo(-1));
        }

        [Test]
        public void AFixedPath_HasTheBossAtItsEnd_AndTheBarShowsTheWay()
        {
            var run = StartRun(4, BoardShape.Fixed);
            Assert.That(run.BossTile, Is.EqualTo(run.BoardEnd));
            var world = Open().World;
            Assert.That(world.BossTileDrawn, Is.EqualTo(run.BossTile));
            Assert.That(RunPresentation.BossClock(C, run).Fill, Is.EqualTo(0f).Within(1e-4f), "the worm is at the start");
            Assert.That(RunPresentation.ApproachText(run), Does.StartWith("Boss in "));
        }

        [Test]
        public void NaturalTiles_StandWhereTheRulesPutThem()
        {
            var run = StartRun(3, BoardShape.Loop);
            Open();
            foreach (var t in run.Tiles)
            {
                if (t.Look != 1) continue;
                Assert.That(TrailLayout.TryPos(t, out var g), Is.True);
                Assert.That(g.x, Is.EqualTo((float)t.PosX).Within(1e-4f));
                Assert.That(g.y, Is.EqualTo((float)t.PosY).Within(1e-4f));
            }
        }
    }
}
