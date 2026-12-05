using System.Linq;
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
            var run = StartRun(3, BoardShape.Circular);
            Assert.That(run.Shape, Is.EqualTo(BoardShape.Circular));
            var world = Open().World;
            Assert.That(world.Tiles.Count, Is.EqualTo(run.Tiles.Count), "every tile of the loop is drawn");
            Assert.That(world.Boss, Is.Not.Null);
            RunBoard.Centre(run.Tiles, out double cx, out double cy);
            // on the planet it is sized to the ring's free middle so it never covers the loop's tiles (owner 2026-12-02)
            float expected = RunScreen.Planet ? WorldBoard.GlobeLoopBossScale(run, (float)cx, (float)cy) : WorldBoard.LoopBossScale;
            Assert.That(world.Boss.localScale.x, Is.EqualTo(expected).Within(1e-4f));
            if (RunScreen.Planet) Assert.That(expected, Is.LessThan(WorldBoard.LoopBossScale), "smaller than the flat board's loop boss");
            Assert.That(Vector2.Distance(world.BossFocus, WorldBoard.Cell((float)cx, (float)cy)), Is.LessThan(1e-3f), "its body in the middle");
            Assert.That(world.BossTileDrawn, Is.EqualTo(-1));
        }

        [Test]
        public void AFixedPath_HasTheBossAtItsEnd_AndTheBarShowsTheWay()
        {
            var run = StartRun(9, BoardShape.Fixed);
            Assert.That(run.BossTile, Is.EqualTo(run.BoardEnd));
            var world = Open().World;
            Assert.That(world.BossTileDrawn, Is.EqualTo(run.BossTile));
            var clock = RunPresentation.BossClock(C, run);
            Assert.That(clock.Fill, Is.EqualTo(0f).Within(1e-4f), "the worm is at the start");
            Assert.That(RunPresentation.ApproachText(run), Does.Match(@"^\d+ Tiles?$"));
            Assert.That(clock.DistanceText, Does.EndWith("tiles to the boss"));
            // the minibosses' lairs on the path, marked on the bar where they stand
            var lairs = run.Tiles.FindAll(t => t.TileId == "miniboss");
            Assert.That(lairs.Count, Is.EqualTo(C.RunTuning.MinibossesPerRun));
            Assert.That(clock.Markers.Count, Is.EqualTo(lairs.Count));
            foreach (var m in clock.Markers) Assert.That(m.At, Is.InRange(0.05f, 0.98f));
        }

        [Test]
        public void TheLoop_TheRailShowsTheStretchsOwnTwoLairs()
        {
            // owner 2026-12-05: "why are there three minibosses on that path?" — the rail showed the whole ring's lairs
            for (int n = 1; n <= 60; n++) S.Run.Levels[C.MainLevelId(n)] = new LevelProgress { Cleared = true, Clears = 1 };
            S.Counters[Requirements.MainLevelCounter] = 60;
            var level = C.RunLevel(RunSystem.LoopLevelId(S, C));
            Assert.That(_f.Service.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Loop, TestLoop = true }).Ok, Is.True);
            var run = S.Run.Active;
            if (run.Phase == RunPhase.Signature) { _f.Service.ExecuteNow(new RunPickSignature { SignatureId = run.StartSignatures[0] }); run = S.Run.Active; }
            Assert.That(run.LoopRing.Sum(h => h.Tiles.Count(t => t.TileId == "miniboss")), Is.EqualTo(2 * C.RunTuning.MinibossesPerRun), "two stretches, two lairs each");
            void Check(string stretch)
            {
                var clock = RunPresentation.BossClock(C, run);
                Assert.That(clock.Markers.Count, Is.EqualTo(C.RunTuning.MinibossesPerRun), stretch + ": the stretch's own lairs");
                Assert.That(clock.Fill, Is.EqualTo(0f).Within(1e-4f), stretch + ": the worm at the stretch's start");
                foreach (var m in clock.Markers) Assert.That(m.At, Is.InRange(0.05f, 0.98f), stretch);
                Assert.That(clock.Markers.All(m => !m.Passed), Is.True, stretch);
            }
            Check("stretch 1");
            // stretch 2: a fixed path of its own, from the far arena round onto the ring's start
            run.Position = run.BoardEnd; run.Phase = RunPhase.LoopChoice; run.LoopBossesBeaten = 1;
            Assert.That(_f.Service.ExecuteNow(new RunLoopPush()).Ok, Is.True);
            run = S.Run.Active;
            Assert.That(run.BossTile, Is.EqualTo(run.BoardEnd));
            Check("stretch 2");
        }

        /// <summary>
        /// The Loop's next stretch is a new board for the run screen (ActiveRun.BoardNo), nothing Loop-specific: the worm stays,
        /// the camera stays, the new board's boss gets its own dawn (owner 2026-12-05: "boss animation did not play after the
        /// first boss"), the other half of the ring is drawn as scenery.
        /// </summary>
        [Test]
        public void TheLoop_TheNextStretchIsANewBoard_TheBossDawnPlaysAgain()
        {
            for (int n = 1; n <= 60; n++) S.Run.Levels[C.MainLevelId(n)] = new LevelProgress { Cleared = true, Clears = 1 };
            S.Counters[Requirements.MainLevelCounter] = 60;
            var level = C.RunLevel(RunSystem.LoopLevelId(S, C));
            Assert.That(_f.Service.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Loop, TestLoop = true }).Ok, Is.True);
            var run = S.Run.Active;
            if (run.Phase == RunPhase.Signature) { _f.Service.ExecuteNow(new RunPickSignature { SignatureId = run.StartSignatures[0] }); run = S.Run.Active; }
            var screen = Open();
            var world = screen.World;
            world.StartBossIntro(); // stretch 1's boss had its dawn
            Assert.That(world.BossIntroRunning, Is.True);
            int board = run.BoardNo;
            run.Position = run.BoardEnd; run.Phase = RunPhase.LoopChoice; run.LoopBossesBeaten = 1;
            Assert.That(_f.Service.ExecuteNow(new RunLoopPush()).Ok, Is.True);
            screen.Rebuild();
            screen.Frame(0.1f);
            Assert.That(S.Run.Active.BoardNo, Is.EqualTo(board + 1));
            Assert.That(screen.World.BossIntroRunning, Is.False, "the next boss's dawn plays again");
            Assert.That(screen.World.BossTileDrawn, Is.EqualTo(S.Run.Active.BoardEnd), "its boss at its own arena");
        }

        /// <summary>Owner 2026-12-05: the Loop's push / return choice shows what was collected as the standard reward tiles.</summary>
        [Test]
        public void TheLoop_TheChoiceShowsTheLootAsRewardTiles()
        {
            for (int n = 1; n <= 60; n++) S.Run.Levels[C.MainLevelId(n)] = new LevelProgress { Cleared = true, Clears = 1 };
            S.Counters[Requirements.MainLevelCounter] = 60;
            var level = C.RunLevel(RunSystem.LoopLevelId(S, C));
            Assert.That(_f.Service.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Loop, TestLoop = true }).Ok, Is.True);
            var run = S.Run.Active;
            if (run.Phase == RunPhase.Signature) { _f.Service.ExecuteNow(new RunPickSignature { SignatureId = run.StartSignatures[0] }); run = S.Run.Active; }
            run.PendingLoot.Add(Reward.Cur(Currencies.Ore, 400));
            run.PendingLoot.Add(Reward.Cur(Currencies.Ore, 600)); // the same: one tile
            run.PendingLoot.Add(Reward.Cur(Currencies.Diamonds, 50));
            run.Position = run.BoardEnd; run.Phase = RunPhase.LoopChoice; run.LoopBossesBeaten = 1;
            var screen = Open();
            screen.Rebuild();
            var loot = _f.App.ModalLayer.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "LoopLoot");
            Assert.That(loot, Is.Not.Null, "the loot under the choice");
            var tiles = loot.GetComponentsInChildren<RectTransform>(true).Where(r => r.name.StartsWith("Reward:")).Select(r => r.name).ToList();
            Assert.That(tiles, Is.EquivalentTo(new[] { "Reward:" + RewardKinds.Currency + ":" + Currencies.Ore, "Reward:" + RewardKinds.Currency + ":" + Currencies.Diamonds }));
        }

        [Test]
        public void HomeShips_FlyClearOfTheWorm()
        {
            var go = new GameObject("Life");
            try
            {
                var life = go.AddComponent<HubSpaceLife>();
                life.Worm = new Rect(480, 300, 120, 200);
                Assert.That(life.Clear(new Vector2(0, 400), new Vector2(300, 400), new Vector2(700, 400), new Vector2(1080, 400), 100), Is.False, "straight across the worm");
                Assert.That(life.Clear(new Vector2(0, 900), new Vector2(300, 900), new Vector2(700, 900), new Vector2(1080, 900), 100), Is.True, "well below it");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NaturalTiles_StandWhereTheRulesPutThem()
        {
            var run = StartRun(3, BoardShape.Circular);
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
