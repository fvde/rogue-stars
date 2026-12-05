using System.Text;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using Xunit.Abstractions;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// Shaped boards (owner, 2026-11-30): main levels are a quarter each strict / natural × fixed / loop. A fixed path runs a set
/// length to the boss's arena; a loop closes on its campsite. Tiles keep their space (no overlaps, lanes apart), strict tiles
/// sit on grid neighbours, natural tiles one unit apart along curves; splits rejoin. Runs on both shapes finish.
/// </summary>
public class ShapedBoardTests(ITestOutputHelper output)
{
    private static readonly ContentDb C = new();

    private static IEnumerable<LevelDef> MainLevels(int count) => Enumerable.Range(1, count).Select(n => C.MainLevel(n)!);

    [Fact]
    public void MainLevelsAreAQuarterEachShape()
    {
        var counts = new Dictionary<(int, BoardShape), int>();
        foreach (var l in MainLevels(200))
        {
            var key = (RunBoard.LevelLook(C.RunTuning, l), RunBoard.LevelShape(C, l));
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        foreach (var kv in counts) output.WriteLine($"{kv.Key}: {kv.Value}");
        Assert.Equal(4, counts.Count);
        Assert.All(counts.Values, v => Assert.InRange(v, 30, 70));
        // the Dark Side plays its main level's shape (design §4.1: the mirror of its campaign level's path)
        for (int n = 2; n <= 20; n++) Assert.Equal(RunBoard.LevelShape(C, C.MainLevel(n)), RunBoard.LevelShape(C, C.DarkSideLevel(n)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LoopingPath_TwoBossPathsOnAWavyRing_BackOntoTheStart(int look)
    {
        // owner 2026-12-05 (The Loop): the planet keeps a normal level's size; a wavy ring round it holds two full boss paths,
        // the second starting on the first's arena (the far side) and ending on the start tile
        var level = MainLevels(200).First(l => RunBoard.LevelLook(C.RunTuning, l) == look && l.Dice == 2 && l.FixedTiles.Any(f => f.TileId == "miniboss"));
        double lap = C.RunTuning.LoopingLapClimb;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var b = RunBoard.GenerateLooping(C, level, new Rng(seed), null);
            var tiles = b.Tiles;
            string what = $"{level.Id} look {look} seed {seed}";
            Assert.Equal(tiles.Count, RunBoard.Reachable(tiles, 0).Count);
            Assert.Equal("boss_gate", tiles[b.EndTile].TileId);
            var arena = tiles[b.EndTile];
            Assert.InRange(arena.PosX + arena.PosY, lap / 2 - 6, lap / 2 + 6); // the far side
            Assert.Contains(tiles, t => t.Next.Contains(0)); // back round onto the start
            // the whole lap's climb, every tile inside it
            Assert.All(tiles, t => Assert.InRange(t.PosX + t.PosY, -2, lap + 2));
            // each stretch is a normal boss path: its tiles between the start, the far arena and the start again
            int first = b.MainPath.Count(id => tiles[id].PosX + tiles[id].PosY < lap / 2), second = b.MainPath.Count - first;
            output.WriteLine($"{what}: tiles {tiles.Count}, main path {first} + {second}, forks {tiles.Count(t => t.Next.Count > 1)}, lateral {tiles.Min(t => t.PosX - t.PosY):0}..{tiles.Max(t => t.PosX - t.PosY):0}, lairs {tiles.Count(t => t.TileId == "miniboss")}, shops {tiles.Count(t => t.TileId == "shop")}");
            // the seam (the lap closing onto the start, measured round the ring): the start's platform has its room, nothing crowds
            Assert.True(RunBoard.SeamClear(b, lap, look == 0, out string why), $"{what}: the seam is crowded ({why})");
            // never toward the poles (the line within LoopingMaxLateral, the split lanes within LoopingMaxSplitLateral)
            Assert.All(tiles, t => Assert.InRange(t.PosX - t.PosY, -C.RunTuning.LoopingMaxSplitLateral, C.RunTuning.LoopingMaxSplitLateral));
            Assert.InRange(first, 140, 200);
            Assert.InRange(second, 140, 200);
        }
    }

    [Fact]
    public void TestLoopRun_PutsTheLevelOnTheLoopsBoard_WithTwoDice()
    {
        // owner 2026-12-05: Settings → Developer → Test Loop run: the current level on The Loop's board, no key
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = TestHelpers.NewPlayer(e, 7);
        var r = RunTestKit.Exec(e, ref s, new RunStart { LevelId = RunSystem.LoopLevelId(s, e.Content), Mode = RunMode.Loop, TestLoop = true });
        Assert.True(r.Ok, r.Error);
        var run = s.Run.Active!;
        Assert.True(run.TestLoop);
        Assert.Equal(BoardShape.Fixed, run.Shape); // stretch 1: a fixed path, half the ring
        Assert.Equal(2, run.Dice);
        Assert.Equal("boss_gate", run.Tiles[run.BossTile].TileId);
        Assert.Equal(2, run.LoopRing!.Count);
        Assert.True(run.LoopRing.Sum(h => h.Tiles.Count) > 250, "two boss paths round the planet");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoopingStretch_IsAlwaysAMeander_NeverAStraightLine(bool strict)
    {
        // owner 2026-12-05: one smooth curve, then the pathways; a plan that cannot fit is drawn again (looser on later rounds),
        // never a straight line (a client run once got one)
        foreach (int count in new[] { 160, 175, 190 })
            for (ulong seed = 1; seed <= 5; seed++)
            {
                var p = RunTrack.Meander(strict, 0, 0, 90, 0, count, C.RunTuning.LoopingMaxLateral, new Rng(seed * 977 + (ulong)count));
                Assert.InRange(p.Count, count - 6, count + 6);
                Assert.True(p.Max(q => q.X - q.Y) - p.Min(q => q.X - q.Y) > 10, $"count {count} seed {seed}: it winds");
            }
    }

    [Fact]
    public void ShapedLengthsFollowTheAverageRoll()
    {
        // owner 2026-12-05: fixed paths longer (were 75 / 145), loops larger (were 30 / 60): both 25–30 rolls a run
        Assert.Equal(90, RunBoard.ShapedLength(C.RunTuning, BoardShape.Fixed, 1));
        Assert.Equal(175, RunBoard.ShapedLength(C.RunTuning, BoardShape.Fixed, 2));
        Assert.Equal(40, RunBoard.ShapedLength(C.RunTuning, BoardShape.Circular, 1));
        Assert.Equal(80, RunBoard.ShapedLength(C.RunTuning, BoardShape.Circular, 2));
    }

    public static IEnumerable<object[]> Kinds() =>
        from look in new[] { 0, 1 }
        from shape in new[] { BoardShape.Fixed, BoardShape.Circular }
        from dice in new[] { 1, 2 }
        select new object[] { look, shape, dice };

    /// <summary>A main level of the wanted look, shape and dice (with forks).</summary>
    private static LevelDef LevelOf(int look, BoardShape shape, int dice) =>
        MainLevels(200).First(l => RunBoard.LevelLook(C.RunTuning, l) == look && RunBoard.LevelShape(C, l) == shape && l.Dice == dice && l.BranchChance > 0);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void BoardsKeepTheirShapeAndSpace(int look, BoardShape shape, int dice)
    {
        var level = LevelOf(look, shape, dice);
        int len = RunBoard.ShapedLength(C.RunTuning, shape, dice);
        var forkCounts = new List<int>();
        var spreads = new List<double>();
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var b = RunBoard.GenerateShaped(C, level, new Rng(seed), null, shape);
            string what = $"{level.Id} seed {seed}";
            var tiles = b.Tiles;
            // the default path: fixed = len steps to the arena; loop = len tiles back to the campsite
            var mainPath = b.MainPath;
            for (int i = 0; i + 1 < mainPath.Count; i++) Assert.Contains(mainPath[i + 1], tiles[mainPath[i]].Next);
            int cur = mainPath[^1];
            if (shape == BoardShape.Fixed)
            {
                // the walked length: the longest way to the arena (the splits' long arms) is about the planned length
                var memo = new Dictionary<int, int>();
                int Longest(int id) => memo.TryGetValue(id, out int v) ? v : memo[id] = tiles[id].Next.Count == 0 ? 0 : 1 + tiles[id].Next.Max(Longest);
                Assert.True(Longest(0) >= len * 0.8 && Longest(0) <= len * 1.12, $"{what}: longest {Longest(0)}, default {mainPath.Count - 1}, forks {tiles.Count(t => t.Next.Count > 1)}, tiles {tiles.Count}");
                Assert.Equal(b.EndTile, cur);
                Assert.Equal("boss_gate", tiles[cur].TileId);
                Assert.Equal("start", tiles[0].TileId);
                // every way leads to the arena; the arena is the only end
                foreach (var t in tiles) Assert.True(t.Next.Count > 0 || t.Id == b.EndTile, $"{what}: dead end at {t.Id}");
                Assert.Contains(b.EndTile, RunBoard.Reachable(tiles, 0));
            }
            else
            {
                // the big miniboss slots take the room of three tiles (owner 2026-12-03): up to two plain tiles each go
                Assert.InRange(mainPath.Count, len - 2 * RunBoard.MinibossSlots, len + 2 * RunBoard.MinibossSlots); // planned longer by the room they take
                Assert.Contains(0, tiles[cur].Next);
                Assert.Equal("campfire", tiles[0].TileId);
                foreach (var t in tiles) Assert.Contains(0, RunBoard.Reachable(tiles, t.Id));
            }
            Assert.Equal(tiles.Count, RunBoard.Reachable(tiles, 0).Count);
            Assert.All(tiles, t => Assert.NotNull(t.TileId));
            Assert.All(tiles, t => Assert.Equal(look, t.Look));
            if (shape == BoardShape.Fixed) Assert.DoesNotContain(tiles, t => C.BoardTiles.TryGetValue(t.TileId, out var d) && d.Category == TileCategory.BossTile);
            // a fixed path's minibosses stand on it: the run's lairs, on tiles every way passes; a loop has no lairs or boss tiles
            // on its lap: its boss and minibosses wait in the middle and come at their marks on the meter (owner, 2026-12-01)
            if (shape == BoardShape.Circular)
            {
                Assert.DoesNotContain(tiles, t => t.TileId == "miniboss");
                Assert.DoesNotContain(tiles, t => C.BoardTiles.TryGetValue(t.TileId, out var d) && d.Category == TileCategory.BossTile);
            }
            else if (level.FixedTiles.Any(f => f.TileId == "miniboss"))
            {
                var lairs = tiles.Where(t => t.TileId == "miniboss").ToList();
                Assert.Equal(C.RunTuning.MinibossesPerRun, lairs.Count);
                Assert.All(lairs, l => Assert.Contains(l.Id, mainPath));
                // spread evenly along the path (owner 2026-12-05: one stood 3 tiles before the boss): the k-th near k/(M+1)
                var at = lairs.Select(l => mainPath.IndexOf(l.Id)).OrderBy(i => i).ToList();
                int end = mainPath.Count - 1;
                spreads.Add(RunBoard.Spread(b));
                Assert.True(at[^1] <= end * 0.85, $"{what}: the last lair at {at[^1]} of {end} (too near the arena)");
                // owner 2026-12-05: a shop before the first miniboss, between two minibosses and between the last one and the boss
                var marks = new List<int> { 0 };
                marks.AddRange(at);
                marks.Add(end);
                for (int k = 0; k + 1 < marks.Count; k++)
                    Assert.True(Enumerable.Range(marks[k] + 1, Math.Max(0, marks[k + 1] - marks[k] - 1)).Any(i => tiles[mainPath[i]].TileId == "shop"),
                        $"{what}: no shop between {marks[k]} and {marks[k + 1]}");
            }
            int forks = tiles.Count(t => t.Next.Count > 1);
            forkCounts.Add(forks);

            // neighbours: strict on grid neighbours (a hop: two cells on), natural about one unit apart
            foreach (var t in tiles)
                foreach (var n in t.Next)
                {
                    var o = tiles[n];
                    double dx = o.PosX - t.PosX, dy = o.PosY - t.PosY, d = Math.Sqrt(dx * dx + dy * dy);
                    if (look == 0)
                    {
                        Assert.Equal(Math.Round(o.PosX), o.PosX);
                        Assert.Equal(Math.Round(o.PosY), o.PosY);
                        Assert.True((dx == 0 || dy == 0) && Math.Abs(d - (o.Jump ? 2 : 1)) < 1e-9, $"{what}: {t.Id}→{n} not grid neighbours ({dx},{dy})");
                    }
                    else Assert.True(o.Jump ? d >= 1.7 && d <= 2.7 : d >= 0.9 && d <= 1.35, $"{what}: {t.Id}→{n} {d:0.00} apart");
                }
            // space: tiles that crowd each other are at most two steps apart
            var near = new Dictionary<int, HashSet<int>>();
            foreach (var t in tiles)
            {
                near.TryAdd(t.Id, new HashSet<int>());
                foreach (var n in t.Next) { near[t.Id].Add(n); near.TryAdd(n, new HashSet<int>()); near[n].Add(t.Id); }
            }
            for (int i = 0; i < tiles.Count; i++)
                for (int j = i + 1; j < tiles.Count; j++)
                {
                    double dx = Math.Abs(tiles[i].PosX - tiles[j].PosX), dy = Math.Abs(tiles[i].PosY - tiles[j].PosY);
                    bool crowd = look == 0 ? dx < 1.5 && dy < 1.5 : dx * dx + dy * dy < 1.3 * 1.3;
                    if (!crowd) continue;
                    bool close = near[i].Contains(j) || near[i].Any(k => near[k].Contains(j));
                    Assert.True(close, $"{what}: tiles {i} and {j} crowd each other ({tiles[i].PosX:0.0},{tiles[i].PosY:0.0} / {tiles[j].PosX:0.0},{tiles[j].PosY:0.0})");
                }
            Dump(level, seed, shape, b);
        }
        output.WriteLine($"{level.Id} look {look} {shape} dice {dice}: forks {string.Join(",", forkCounts)}");
        if (spreads.Count > 0)
        {
            output.WriteLine($"lair spread: worst {spreads.Max():0.00}, mean {spreads.Average():0.00}");
            Assert.True(spreads.Average() <= 0.16, "lairs spread evenly (on average within 16 % of their marks; curvy paths have less room for the platform)");
        }
        // side paths hold at least RunTrack.MinArm tiles (owner 2026-12-03): fewer fit, above all on the strict grid's staircases
        double minSplits = shape == BoardShape.Circular ? (look == 0 ? 0.35 : 1) : (look == 0 ? 0.5 : 1.5);
        Assert.True(forkCounts.Average() >= minSplits, "too few splits");
    }

    /// <summary>ROGUESTARS_BOARD_DUMP=dir: one json per board (tile places, links, ids) for a look at the shapes.</summary>
    private static void Dump(LevelDef level, ulong seed, BoardShape shape, RunBoard.Board b)
    {
        var dir = Environment.GetEnvironmentVariable("ROGUESTARS_BOARD_DUMP");
        if (string.IsNullOrEmpty(dir) || seed > 4) return;
        Directory.CreateDirectory(dir);
        var sb = new StringBuilder("[");
        foreach (var t in b.Tiles)
            sb.Append($"{(t.Id > 0 ? "," : "")}{{\"x\":{t.PosX:0.###},\"y\":{t.PosY:0.###},\"dir\":{t.Dir:0.#},\"id\":\"{t.TileId}\",\"jump\":{(t.Jump ? 1 : 0)},\"next\":[{string.Join(",", t.Next)}]}}");
        sb.Append(']');
        File.WriteAllText(Path.Combine(dir, $"{level.Id}_{shape}_{seed}.json"), sb.ToString());
    }

    [Theory]
    [InlineData(BoardShape.Fixed)]
    [InlineData(BoardShape.Circular)]
    public void RunsOnShapedBoardsFinish(BoardShape shape)
    {
        var c = new ContentDb();
        var e = RunTestKit.Engine(RunTestKit.Strong(), c);
        var level = c.MainLevel(1)!;
        level.Shape = shape; // after the classic boards (they keep the old mechanic tests on endless boards)
        for (long seed = 1; seed <= 6; seed++)
        {
            var s = RunTestKit.StartRun(e, level.Id, seed);
            var run = s.Run.Active!;
            Assert.Equal(shape, run.Shape);
            if (shape == BoardShape.Fixed) Assert.Equal(run.BoardEnd, run.BossTile);
            int laps = 0, rolls = 0;
            double maxMeter = 0;
            for (int i = 0; i < 1500 && s.Run.Active != null; i++)
            {
                var a = s.Run.Active;
                laps = a.Laps; rolls = a.Rolls; maxMeter = Math.Max(maxMeter, a.Awakening);
                if (shape == BoardShape.Circular) Assert.Equal(0, a.Tiles.Count(t => t.Cleared && t.Id != 0 && a.Trail.LastIndexOf(t.Id) < a.LapStart));
                var r = RunTestKit.Exec(e, ref s, new RunAutoStep { Farming = true, FarmShops = true });
                Assert.True(r.Ok, r.Error);
            }
            Assert.Null(s.Run.Active);
            output.WriteLine($"{shape} seed {seed}: rolls {rolls}, laps {laps}, max meter {maxMeter:0}");
            if (shape == BoardShape.Fixed) Assert.Equal(0, maxMeter);
            if (shape == BoardShape.Circular) Assert.True(laps >= 1, "the worm never came round");
        }
    }

    /// <summary>
    /// Owner 2026-12-03: a loop has three miniboss slots on its trunk (never a fork arm); when the clock calls a miniboss it
    /// appears on the next slot ahead of the worm.
    /// </summary>
    [Fact]
    public void LoopsHaveThreeMinibossSlots_TheClockFillsTheNextOneAhead()
    {
        var c = new ContentDb();
        var e = RunTestKit.Engine(RunTestKit.Strong(), c);
        var level = c.MainLevel(1)!;
        level.Shape = BoardShape.Circular;
        level.ClockMinibosses = true;
        for (long seed = 1; seed <= 6; seed++)
        {
            var s = RunTestKit.StartRun(e, level.Id, seed);
            var run = s.Run.Active!;
            var slots = run.Tiles.Where(t => t.MinibossSlot).ToList();
            Assert.Equal(RunBoard.MinibossSlots, slots.Count);
            Assert.All(slots, t => Assert.Equal(0, t.Y)); // on the trunk: every way passes it
            Assert.All(slots, t => Assert.True(run.Tiles.All(o => o.Next.Count < 2 || !o.Next.Contains(t.Id) || o.Next.All(k => k == t.Id)), "never a fork's arm"));
            int got = RunSystem.SpawnOnSlot(run);
            Assert.True(got >= 0);
            Assert.True(run.Tiles[got].MinibossSlot);
            Assert.Equal("miniboss", run.Tiles[got].TileId);
            // the nearest slot ahead along the way
            int pos = run.Position, firstAhead = -1;
            for (int k = 0; k < run.Tiles.Count && firstAhead < 0; k++)
            {
                pos = run.Tiles[pos].Next.First(n => run.Tiles[n].Y == 0);
                if (run.Tiles[pos].MinibossSlot) firstAhead = pos;
            }
            Assert.Equal(firstAhead, got);
            int second = RunSystem.SpawnOnSlot(run);
            Assert.NotEqual(got, second); // a slot holding a miniboss is taken
        }
    }

    /// <summary>Loops before minibosses unlock (MinibossesFromLevel) get no slots: no empty platforms (owner 2026-12-03).</summary>
    [Fact]
    public void LoopsWithoutClockMinibosses_HaveNoSlots()
    {
        var c = new ContentDb();
        var e = RunTestKit.Engine(RunTestKit.Strong(), c);
        var level = c.MainLevel(1)!;
        level.Shape = BoardShape.Circular;
        level.ClockMinibosses = false;
        for (long seed = 1; seed <= 6; seed++)
        {
            var run = RunTestKit.StartRun(e, level.Id, seed).Run.Active!;
            Assert.DoesNotContain(run.Tiles, t => t.MinibossSlot);
        }
    }

    [Fact]
    public void FixedPathsDraftNoAwakeningSkills()
    {
        var run = new ActiveRun { Shape = BoardShape.Fixed };
        var calm = C.Skill("gen_calm_mind")!;
        Assert.True(RunDraft.SlowsAwakening(calm));
        Assert.Contains(C.RunEvents.Keys, id => RunSystem.TouchesAwakening(C, id));
    }
}
