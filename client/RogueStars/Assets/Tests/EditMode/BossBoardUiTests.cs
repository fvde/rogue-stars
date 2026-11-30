using System.Collections.Generic;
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
    /// Owner playtest 2026-11-28: the boss and the minibosses hover over their tiles on the board (their own creature art, a
    /// shadow and a ring on the tile, no skull marker); the boss's tile shows no content of its own; an awakening change
    /// glides the boss along the path to its new tile; the HUD says how far the approaching boss is.
    /// </summary>
    public sealed class BossBoardUiTests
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

        private static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private ActiveRun StartRun(int mainLevel)
        {
            for (int n = 1; n < mainLevel; n++) S.Run.Levels[C.MainLevelId(n)] = new LevelProgress { Cleared = true, Clears = 1 };
            S.Counters[Requirements.MainLevelCounter] = mainLevel - 1;
            var level = C.MainLevel(mainLevel);
            level.Shape = BoardShape.Endless; // the boss gliding along a growing board (fixed and loop boards: ShapedBoardUiTests)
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
        public void TheBoss_HoversOverItsTile_ItsContentHidden()
        {
            var run = StartRun(1);
            Assert.That(run.BossTile, Is.GreaterThan(0), "placed from the run's start");
            var world = Open().World;
            Assert.That(world.Boss, Is.Not.Null, "the boss is on the board");
            Assert.That(world.BossTileDrawn, Is.EqualTo(run.BossTile));
            Assert.That((Vector2)world.Boss.localPosition, Is.EqualTo(WorldBoard.TopOf(run.Tiles[run.BossTile])));
            var lift = Find(world.Boss, "Lift");
            Assert.That(lift.localPosition.y, Is.EqualTo(WorldBoard.HoverLift).Within(1e-4f), "it floats above its tile");
            Assert.That(Find(world.Boss, "BossRing"), Is.Not.Null, "a ring marks its tile");
            Assert.That(Find(world.Boss, "Shadow"), Is.Not.Null, "its shadow lies on the tile");
            if (world.Tiles.TryGetValue(run.BossTile, out var view)) Assert.That(view.Marker, Is.Null, "no tile content under the boss");
        }

        [Test]
        public void Minibosses_HoverOverTheirLairs_WithTheirOwnArt()
        {
            var run = StartRun(5);
            var lairs = WorldBoard.Lairs(run, C);
            Assert.That(lairs.Count, Is.EqualTo(C.RunTuning.MinibossesPerRun), "two lairs on the path");
            var order = run.MinibossOrder;
            int k = 0;
            foreach (var kv in lairs) Assert.That(kv.Value, Is.EqualTo(order[k++ % order.Count]), "the k-th lair meets the k-th miniboss");
            // walk the worm next to the first lair: its miniboss hovers there
            int first = -1;
            foreach (var kv in lairs) { first = kv.Key; break; }
            run.Position = first - 1 >= 0 ? first - 1 : 0;
            var world = Open().World;
            if (world.Tiles.ContainsKey(first))
            {
                Assert.That(world.MinibossesDrawn.ContainsKey(first), Is.True, "the miniboss hovers over its lair");
                Assert.That(Find(world.Tiles[first].Go.transform, "Marker:miniboss"), Is.Null, "no skull marker");
            }
        }

        [Test]
        public void BossPath_GlidesAlongThePath_BothWays()
        {
            var run = StartRun(1);
            int a = run.Tiles[run.Position].Next[0], b = run.Tiles[a].Next[0], c = run.Tiles[b].Next[0];
            Assert.That(RunScreen.BossPath(run, a, c), Is.EqualTo(new List<int> { a, b, c }), "away from the worm: forward");
            Assert.That(RunScreen.BossPath(run, c, a), Is.EqualTo(new List<int> { c, b, a }), "closer: back along the path");
        }

        [Test]
        public void AnAwakeningChange_GlidesTheBossToItsNewTile_AndTheRailSaysHowFar()
        {
            var run = StartRun(1);
            var screen = Open();
            int before = run.BossTile;
            Assert.That(screen.World.BossTileDrawn, Is.EqualTo(before));
            string near = RunPresentation.ApproachText(run);
            Assert.That(near, Is.EqualTo("Boss in " + RunSystem.StepsToBoss(run)));
            Assert.That(Find(screen.Root, "BossApproach"), Is.Not.Null, "the rail shows how far the boss is");

            // an awakening effect: the boss comes closer; the next build draws it at the old tile, then glides it
            run.Awakening = 40;
            RunSystem.SyncBoss(C, run);
            Assert.That(run.BossTile, Is.Not.EqualTo(before));
            Assert.That(run.Tiles[run.BossTile].X, Is.LessThan(run.Tiles[before].X));
            screen.Rebuild();
            screen.Frame(5f); // RunFx.Instant: the glide finishes at once
            Assert.That(screen.World.BossTileDrawn, Is.EqualTo(run.BossTile));
            Assert.That((Vector2)screen.World.Boss.localPosition, Is.EqualTo(WorldBoard.TopOf(run.Tiles[run.BossTile])));
        }
    }
}
