using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using Xunit.Abstractions;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// The shaped boards' exact geometry (owner 2026-12-03: "calculate exact sizes"): no big platform reaches another tile (its
/// path neighbours, in line with it, keep their two half sides; everything else RunBoard.BigClearance), and every side path
/// holds at least RunTrack.MinArm tiles.
/// </summary>
public class BoardGeometryTests(ITestOutputHelper output)
{
    private static IEnumerable<(int level, long seed, RunBoard.Board board)> Boards() => Boards(new ContentDb());

    private static IEnumerable<(int level, long seed, RunBoard.Board board)> Boards(ContentDb c)
    {
        for (int n = 2; n <= 80; n++)
        {
            var l = c.MainLevel(n);
            if (l == null) break;
            var shape = RunBoard.LevelShape(c, l);
            if (shape == BoardShape.Endless) continue;
            for (long seed = 1; seed <= 8; seed++)
                yield return (n, seed, RunBoard.GenerateShaped(c, l, new Rng((ulong)(seed * 7919 + n)), new ActiveRun(), shape));
        }
    }

    [Fact]
    public void BigPlatforms_NeverReachAnotherTile()
    {
        double inLine = RunBoard.TileSide * (RunBoard.BigTileScale + 1) / 2 + RunBoard.Padding;
        int bad = 0, bigs = 0;
        foreach (var (level, seed, b) in Boards())
            foreach (var big in b.Tiles.Where(RunBoard.IsBigTile))
            {
                bigs++;
                foreach (var o in b.Tiles)
                {
                    if (o == big) continue;
                    bool linked = big.Next.Contains(o.Id) || o.Next.Contains(big.Id);
                    double need = linked && !RunBoard.IsBigTile(o) ? inLine : RunBoard.BigClearance(RunBoard.IsBigTile(o));
                    double d = Math.Sqrt((o.PosX - big.PosX) * (o.PosX - big.PosX) + (o.PosY - big.PosY) * (o.PosY - big.PosY));
                    if (d < need - 1e-6)
                    {
                        if (bad++ < 10) output.WriteLine($"level {level} seed {seed}: {big.TileId ?? "slot"} #{big.Id} and #{o.Id} {(linked ? "linked" : "apart")} {d:0.00} < {need:0.00}");
                    }
                }
            }
        output.WriteLine($"{bigs} platforms, {bad} too close");
        Assert.True(bigs > 100, "boards have platforms");
        Assert.Equal(0, bad);
    }

    /// <summary>The exact room never costs a platform: loops keep their three slots, fixed paths their lairs.</summary>
    [Fact]
    public void EveryBoard_KeepsItsPlatforms()
    {
        var c = new ContentDb();
        int missing = 0;
        foreach (var (level, seed, b) in Boards(c))
        {
            var l = c.MainLevel(level)!;
            bool loop = RunBoard.LevelShape(c, l) == BoardShape.Loop;
            int want = loop ? (l.ClockMinibosses ? RunBoard.MinibossSlots : 0) : l.FixedTiles.Exists(f => f.TileId == "miniboss") ? c.RunTuning.MinibossesPerRun : 0;
            int got = loop ? b.Tiles.Count(t => t.MinibossSlot) : b.Tiles.Count(t => t.TileId == "miniboss");
            if (got < want && missing++ < 10) output.WriteLine($"level {level} seed {seed} ({(loop ? "loop" : "fixed")}): {got} of {want}");
        }
        Assert.Equal(0, missing);
    }

    /// <summary>Every loop keeps room in its middle for the boss's platform (never shrunk to a tile).</summary>
    [Fact]
    public void Loops_KeepRoomForTheBossPlatform()
    {
        var c = new ContentDb();
        int tight = 0;
        foreach (var (level, seed, b) in Boards(c))
        {
            if (RunBoard.LevelShape(c, c.MainLevel(level)!) != BoardShape.Loop) continue;
            double room = RunBoard.LoopPlatformRoom(b.Tiles);
            if (room < RunBoard.MinLoopPlatformRoom - 1e-6 && tight++ < 10) output.WriteLine($"level {level} seed {seed}: room {room:0.00}");
        }
        Assert.Equal(0, tight);
    }

    [Fact]
    public void SidePaths_HoldAtLeastMinArmTiles()
    {
        int arms = 0, shortArms = 0;
        foreach (var (level, seed, b) in Boards())
        {
            var main = new HashSet<int>(b.MainPath);
            foreach (var fork in b.Tiles.Where(t => t.Next.Count > 1))
                foreach (int first in fork.Next.Where(k => !main.Contains(k)))
                {
                    int len = 0, at = first;
                    while (!main.Contains(at) && len < 200) { len++; at = b.Tiles[at].Next[0]; }
                    arms++;
                    // a shortcut (owner 2026-12-05): its lane holds RunTrack.MinShortcut or more, the path it skips MinArm or more
                    int skipped = b.MainPath.IndexOf(at) - b.MainPath.IndexOf(fork.Id) - 1;
                    bool shortcut = len < skipped;
                    bool ok = shortcut ? len >= RunTrack.MinShortcut && skipped >= RunTrack.MinArm : len >= RunTrack.MinArm;
                    if (!ok && shortArms++ < 10) output.WriteLine($"level {level} seed {seed}: arm of {len} (skips {skipped})");
                }
        }
        output.WriteLine($"{arms} side paths, {shortArms} short");
        Assert.True(arms > 50, "boards have splits");
        Assert.Equal(0, shortArms);
    }
}
