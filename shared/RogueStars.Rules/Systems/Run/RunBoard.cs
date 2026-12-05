using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    /// <summary>
    /// Board generation (GDD §3.1): a long path that never repeats. The board is generated ahead of the worm in segments
    /// (<see cref="AppendSegment"/>): each segment is a trunk of about LevelDef.BoardLength steps with forks whose two arms
    /// (each RunTuning.BranchMinArm..BranchMaxArm tiles) rejoin further ahead, the level's fixed specials (campfire, shops,
    /// miniboss lair) on trunk tiles only (every path passes them: no fork bypasses a miniboss or a shop), the boss's dedicated
    /// tiles and a weighted pool fill with the segment's own mix (RunTuning.SegmentThemes). Edges only point forward, so no
    /// tile or fork is ever visited twice. Every segment also gets a layout style (RunTuning.BoardLayouts: long straights,
    /// zig-zags, wide turns, hairpins, fork-rich) that puts each tile on a cell of an iso grid (<see cref="RunTile.PosX"/> /
    /// <see cref="RunTile.PosY"/> whole numbers, <see cref="RunTile.Dir"/> a right angle, <see cref="RunTile.Height"/> 0/1) and
    /// leaves set-piece slots inside loops (<see cref="Board.SetPieces"/>; display only, no randomness of its own).
    /// RunSystem extends the board whenever the worm gets close to its end and opens the boss arena ahead of the worm when
    /// the awakening meter is full. Deterministic for a given Rng.
    /// </summary>
    public static class RunBoard
    {
        public sealed class Board
        {
            public List<RunTile> Tiles = new List<RunTile>();
            /// <summary>The default path (trunk and every fork's first arm).</summary>
            public List<int> MainPath = new List<int>();
            /// <summary>The open end of the path (the last trunk tile; the next segment starts after it).</summary>
            public int EndTile;
            public int Segments;
            /// <summary>A fixed path's arena found its exact room (MakeRoom); else the board is laid again.</summary>
            public bool ArenaClear = true;
            /// <summary>A fixed path's start found its room (MakeRoom moves it back); else the board is laid again.</summary>
            public bool StartClear = true;
            /// <summary>Set-piece slots the layout left free inside loops and hairpins (grid cells no tile ever takes).</summary>
            public List<RunSetPiece> SetPieces = new List<RunSetPiece>();
        }

        /// <summary>One piece of a segment in path order: a trunk tile, or a fork (two arms that rejoin at the next trunk tile).</summary>
        private sealed class Piece
        {
            public RunTile Tile;            // trunk tile (for a fork: the join)
            public List<RunTile> ArmA, ArmB; // fork arms (null for plain trunk tiles)
        }

        /// <summary>The start tile plus <see cref="RunTuning.InitialSegments"/> segments.</summary>
        public static Board Generate(ContentDb content, LevelDef level, Rng rng, ActiveRun run = null)
        {
            var b = new Board();
            var start = Add(b.Tiles, "start", 0, 0);
            start.Segment = 0; // laid out (cell 0,0, heading +Y): the board's grid layout starts here
            b.MainPath.Add(start.Id);
            b.EndTile = start.Id;
            int n = Math.Max(1, content.RunTuning.InitialSegments);
            for (int i = 0; i < n; i++) AppendSegment(content, level, b, rng, run);
            return b;
        }

        /// <summary>Wraps a run's tiles to extend them (the run keeps its tiles and the open end).</summary>
        public static Board Wrap(List<RunTile> tiles, int endTile, int segments, List<RunSetPiece> setPieces = null) =>
            new Board { Tiles = tiles, EndTile = endTile, Segments = segments, SetPieces = setPieces ?? new List<RunSetPiece>() };

        /// <summary>The layout style of a segment index (deterministic from the board's own picks; null without styles).</summary>
        private static BoardLayoutDef PickLayout(RunTuning t, Rng rng, LevelDef level = null)
        {
            if (t.BoardLayouts.Count == 0) return null;
            // one look per level (owner, 2026-11-30: never strict and natural in one level): the level's look, its styles only
            int look = LevelLook(t, level);
            var w = new double[t.BoardLayouts.Count];
            bool any = false;
            for (int i = 0; i < w.Length; i++) { w[i] = t.BoardLayouts[i].Look == look ? t.BoardLayouts[i].Weight : 0; any |= w[i] > 0; }
            if (!any) for (int i = 0; i < w.Length; i++) w[i] = t.BoardLayouts[i].Weight;
            int idx = rng.PickWeighted(w);
            return idx < 0 ? null : t.BoardLayouts[idx];
        }

        /// <summary>
        /// The board look of a level (RunTile.Look): 1 = natural trail for about <see cref="RunTuning.NaturalLevelShare"/> of the
        /// levels (a stable hash of the level id), else 0 = board game; always 0 in a <see cref="RunTuning.StrictBiomes"/> biome. Every tile of the level uses that look.
        /// </summary>
        public static int LevelLook(RunTuning t, LevelDef level) =>
            level != null && level.MirrorOf != null ? LevelLook(t, new LevelDef { Id = level.MirrorOf, Biome = level.Biome }) // the Dark Side: its main level's look
            : level == null || string.IsNullOrEmpty(level.Id) || (level.Biome != null && t.StrictBiomes.Contains(level.Biome)) ? 0
            : (LevelHash(level.Id) & 0xFFFF) / 65536.0 < t.NaturalLevelShare ? 1 : 0;

        /// <summary>
        /// The board shape of a level: main levels with a boss are a loop for about <see cref="RunTuning.LoopLevelShare"/> of them
        /// (an independent part of the same hash as the look: strict / natural × fixed / loop, a quarter each), else a fixed
        /// path; every other level (other portals) is endless.
        /// </summary>
        public static BoardShape LevelShape(ContentDb c, LevelDef level)
        {
            if (level != null && level.Shape.HasValue) return level.Shape.Value;
            if (level == null || string.IsNullOrEmpty(level.Id) || level.BossId == null) return BoardShape.Endless;
            var portal = c.Portal(level.PortalId);
            if (portal == null || portal.Kind != PortalKind.Main) return BoardShape.Endless;
            return ((LevelHash(level.Id) >> 16) & 0xFFFF) / 65536.0 < c.RunTuning.LoopLevelShare ? BoardShape.Loop : BoardShape.Fixed;
        }

        private static uint LevelHash(string id)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char ch in id) h = (h ^ ch) * 16777619;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return h;
            }
        }

        /// <summary>Tiles of a shaped board: fixed = steps from the start to the boss, loop = tiles round the circuit.</summary>
        public static int ShapedLength(RunTuning t, BoardShape shape, int dice)
        {
            dice = Math.Max(1, dice);
            if (shape == BoardShape.Loop) return t.LoopTilesPerDie * dice;
            return (int)Math.Round(t.FixedRolls * 3.5 * dice / 5.0) * 5;
        }

        /// <summary>
        /// A fixed or loop board (owner, 2026-11-30), laid out by <see cref="RunTrack"/> in the level's look. Fixed: the start, the
        /// path, the boss's arena at the end (EndTile; no boss tiles, no awakening). Loop: the campsite on the start tile, the
        /// circuit back to it; the boss's tiles feed its meter. Fixed specials (shops, lairs, campfires) at fractions of every
        /// stretch of LevelDef.BoardLength tiles (loop: once round), on tiles every path passes; the rest from the pool with a
        /// mix per stretch (RunTuning.SegmentThemes; RunTile.Segment = the stretch).
        /// </summary>
        /// <summary>Miniboss slots on a loop.</summary>
        public const int MinibossSlots = 3;

        /// <summary>The largest distance (share of the default path) of a lair from its even mark k/(M+1); 0 without lairs.</summary>
        public static double Spread(Board b)
        {
            var at = new List<int>();
            for (int i = 0; i < b.MainPath.Count; i++) if (b.Tiles[b.MainPath[i]].TileId == "miniboss") at.Add(i);
            int end = Math.Max(1, b.MainPath.Count - 1);
            double worst = 0;
            for (int k = 0; k < at.Count; k++) worst = Math.Max(worst, Math.Abs(at[k] / (double)end - (k + 1) / (double)(at.Count + 1)));
            return worst;
        }

        /// <summary>
        /// The board mirrored left ↔ right (the Dark Side, design §4.1): a tile's screen side is X − Y, so X and Y swap (grid cells
        /// stay grid cells, the climb X + Y is the same); headings mirror too.
        /// </summary>
        public static void Mirror(Board b)
        {
            foreach (var t in b.Tiles)
            {
                (t.PosX, t.PosY) = (t.PosY, t.PosX);
                t.Dir = 90 - t.Dir;
            }
        }

        /// <summary>A path to a boss's arena (Fixed, and each stretch of a Looping path): no awakening clock, the boss waits at the arena.</summary>
        public static bool IsPath(BoardShape s) => s == BoardShape.Fixed || s == BoardShape.Looping;

        /// <summary>
        /// A Looping path (The Loop, docs/design/looping-path-and-dark-side.md; owner 2026-12-05: the planet stays exactly the
        /// size of a normal level, the path winds round it): one closed wavy ring of RunTuning.LoopingLapClimb climb units (the
        /// circumference a two-dice Fixed path's planet has), in two Fixed stretches of a normal length each. Stretch 1 runs from
        /// the start to the far side, where its boss's arena stands; stretch 2 starts on that arena and comes round to the start,
        /// whose tile is stretch 2's arena (the boss sits on the start tile). Each stretch is dressed like any Fixed path (splits,
        /// lairs, shops, the arena's room). EndTile = stretch 1's arena.
        /// </summary>
        public static Board GenerateLooping(ContentDb content, LevelDef level, Rng rng, ActiveRun run, int stretches = 2)
        {
            // the seam (where the lap closes onto the start) is clear, else the ring is laid again (a few tries)
            bool questPlaced = run?.Quest?.Placed ?? false; int questTile = run?.Quest?.Tile ?? -1;
            Board b = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (run?.Quest != null) { run.Quest.Placed = questPlaced; run.Quest.Tile = questTile; }
                b = GenerateLoopingOnce(content, level, rng, run, stretches);
                if (SeamClear(b, content.RunTuning.LoopingLapClimb, LevelLook(content.RunTuning, level) == 0)) break;
            }
            return b;
        }

        /// <summary>
        /// Whether a Looping ring is clear across its seam (measured round the lap: climb wraps every <paramref name="lap"/>):
        /// the start's platform keeps its room (its links in line, of the two half sides; everything else
        /// <see cref="BigClearance"/>), and no two tiles from either side of the seam crowd each other (as on any board: closer
        /// than 1.5 cells on the grid / 1.3 units on a natural path, unless joined or one tile apart).
        /// </summary>
        /// <summary>
        /// The lateral cells (X − Y) a ring is off when it comes round: a strict ring of an odd lap cannot close on the grid
        /// (X + Y and X − Y of a cell are both even or both odd), so it closes one cell across; the planet spreads that over the
        /// lap (lateral − shift × climb / lap, WorldBoard), invisible.
        /// </summary>
        public static int SeamShift(double lap, bool strict) => strict && ((long)Math.Round(lap)) % 2 != 0 ? 1 : 0;

        public static bool SeamClear(Board b, double lap, bool strict) => SeamClear(b, lap, strict, out _);

        public static bool SeamClear(Board b, double lap, bool strict, out string why)
        {
            why = null;
            int shift = SeamShift(lap, strict);
            var tiles = b.Tiles;
            void Off(RunTile a, RunTile o, out double dx, out double dy)
            {
                double du = (o.PosX + o.PosY) - (a.PosX + a.PosY), dv = (o.PosX - o.PosY) - (a.PosX - a.PosY);
                double turns = Math.Round(du / lap);
                du -= turns * lap; dv -= turns * shift; // across the seam: the ring closes `shift` cells across
                dx = (du + dv) / 2; dy = (du - dv) / 2;
            }
            bool Near(RunTile a, RunTile o)
            {
                if (a.Next.Contains(o.Id) || o.Next.Contains(a.Id)) return true;
                foreach (int k in a.Next) if (tiles[k].Next.Contains(o.Id)) return true;
                foreach (int k in o.Next) if (tiles[k].Next.Contains(a.Id)) return true;
                return false;
            }
            double inLine = TileSide * (BigTileScale + 1) / 2 + Padding;
            bool AtSeam(RunTile x) { double u = x.PosX + x.PosY; return u < 8 || u > lap - 8; }
            var seam = tiles.FindAll(AtSeam);
            foreach (var a in seam)
                foreach (var o in seam)
                {
                    if (o.Id <= a.Id) continue;
                    Off(a, o, out double dx, out double dy);
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (a.Id == 0 || IsBigTile(a) || IsBigTile(o))
                    {
                        bool linked = a.Next.Contains(o.Id) || o.Next.Contains(a.Id);
                        bool bothBig = IsBigTile(a) && IsBigTile(o);
                        if (d < (linked && !bothBig ? inLine : BigClearance(bothBig)) - 1e-6) { why = $"#{a.Id} {a.TileId} / #{o.Id} {o.TileId} {d:0.00}"; return false; }
                        continue;
                    }
                    bool crowd = strict ? Math.Abs(dx) < 1.5 && Math.Abs(dy) < 1.5 : d < 1.3;
                    if (crowd && !Near(a, o)) { why = $"#{a.Id} / #{o.Id} crowd {d:0.00}"; return false; }
                }
            return true;
        }

        private static Board GenerateLoopingOnce(ContentDb content, LevelDef level, Rng rng, ActiveRun run, int stretches)
        {
            var t = content.RunTuning;
            bool strict = LevelLook(t, level) == 0;
            double lap = t.LoopingLapClimb;
            int shift = SeamShift(lap, strict);
            var all = new Board();
            int prevEnd = -1, segBase = 0;
            for (int k = 0; k < Math.Max(1, stretches); k++)
            {
                // each stretch a smooth meander between its ends on the equator (grid cells on a strict ring: an even climb
                // inside the lap; the lap's end one lateral cell off when the lap is odd, SeamShift)
                double From(int i) => i == 0 ? 0 : i >= stretches ? lap : strict ? 2 * Math.Round(i * lap / stretches / 2) : i * lap / stretches;
                double from = From(k), to = From(k + 1), vTo = k + 1 >= stretches ? shift : 0;
                var b = GenerateShapedOnce(content, level, rng, k == 0 ? run : null, BoardShape.Fixed, 0,
                    (steps, forks) => RunTrack.Along(RunTrack.Meander(strict, from, 0, to, vTo, steps + 1, t.LoopingMaxLateral, rng), strict,
                        (int)Math.Round(forks * 0.35), rng, t.LoopingMaxSplitLateral)); // the ring takes nearly every split asked for: about as many as a normal board keeps
                bool last = k == stretches - 1;
                // stretch 2+ starts ON the previous arena (its own start tile goes), the last one ends ON the start (tile 0)
                var map = new Dictionary<int, int>();
                int nextId = all.Tiles.Count;
                foreach (var x in b.Tiles)
                {
                    if (k > 0 && x.Id == 0) { map[x.Id] = prevEnd; continue; }
                    if (last && x.Id == b.EndTile) { map[x.Id] = 0; continue; }
                    map[x.Id] = nextId++;
                }
                int segs = 0;
                var added = new List<RunTile>();
                foreach (var x in b.Tiles)
                {
                    int id = map[x.Id];
                    if (id < all.Tiles.Count) // merged into an existing tile (the previous arena / the start): it takes the links
                    {
                        foreach (int nx in x.Next) { int m = map[nx]; if (!all.Tiles[id].Next.Contains(m)) all.Tiles[id].Next.Add(m); }
                        continue;
                    }
                    x.Id = id;
                    for (int i = 0; i < x.Next.Count; i++) x.Next[i] = map[x.Next[i]];
                    if (x.Segment >= 0) { segs = Math.Max(segs, x.Segment + 1); x.Segment += segBase; }
                    added.Add(x);
                }
                added.Sort((p, q) => p.Id.CompareTo(q.Id));
                all.Tiles.AddRange(added);
                foreach (int id in b.MainPath) { int m = map[id]; if (!all.MainPath.Contains(m)) all.MainPath.Add(m); }
                if (k == 0) all.EndTile = map[b.EndTile];
                prevEnd = map[b.EndTile];
                segBase += Math.Max(1, segs);
            }
            all.Segments = segBase;
            return all;
        }


        public static Board GenerateShaped(ContentDb content, LevelDef level, Rng rng, ActiveRun run, BoardShape shape)
        {
            // every platform gets its exact room (HasRoom): a track without enough clear straights is laid again (a few tries,
            // the one with the most platforms wins)
            bool loop = shape == BoardShape.Loop;
            int want = loop ? (level.ClockMinibosses ? MinibossSlots : 0)
                : level.FixedTiles.Exists(f => f.TileId == "miniboss") ? content.RunTuning.MinibossesPerRun : 0;
            int Got(Board x) { int k = 0; foreach (var t in x.Tiles) if (loop ? t.MinibossSlot : t.TileId == "miniboss") k++; return k; }
            bool questPlaced = run?.Quest?.Placed ?? false; int questTile = run?.Quest?.Tile ?? -1;
            Board best = null; bool bestQuest = false; int bestTile = -1;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (run?.Quest != null) { run.Quest.Placed = questPlaced; run.Quest.Tile = questTile; }
                var b = GenerateShapedOnce(content, level, rng, run, shape, attempt / 2); // later tries: fewer splits, more trunk
                // a loop's middle holds the boss's platform (owner 2026-12-03: a narrow loop shrank it to one tile)
                bool Roomy(Board x) => !loop || LoopPlatformRoom(x.Tiles) >= MinLoopPlatformRoom;
                int Score(Board x) => Got(x) * 4 + (Roomy(x) ? 2 : 0) + (x.ArenaClear ? 1 : 0) + (x.StartClear ? 1 : 0);
                // equal scores: the lairs nearer their even marks win (owner 2026-12-05: spread reasonably equal)
                if (best == null || Score(b) > Score(best) || Score(b) == Score(best) && !loop && Spread(b) < Spread(best)) { best = b; bestQuest = run?.Quest?.Placed ?? false; bestTile = run?.Quest?.Tile ?? -1; }
                // a fixed path whose lairs stray from their marks gets one more try with as many splits (attempt 1 keeps them)
                if (Got(best) >= want && best.ArenaClear && best.StartClear && Roomy(best) && (loop || attempt >= 1 || Spread(best) <= 0.12)) break;
            }
            if (run?.Quest != null) { run.Quest.Placed = bestQuest; run.Quest.Tile = bestTile; }
            return best;
        }

        private static Board GenerateShapedOnce(ContentDb content, LevelDef level, Rng rng, ActiveRun run, BoardShape shape, int fewerForks,
            Func<int, int, RunTrack.Track> preset = null)
        {
            var t = content.RunTuning;
            int look = LevelLook(t, level);
            bool loop = shape == BoardShape.Loop;
            // a loop's miniboss slots only where the clock brings minibosses (levels below MinibossesFromLevel have none: owner
            // 2026-12-03 saw empty platforms there)
            bool slots = loop && level.ClockMinibosses;
            // the big platforms take the room of plain tiles (MakeRoom): the track is planned that much longer, so a run walks as far
            // (the start's too: a ring's campsite takes its two neighbours, a Looping stretch's start the one after it; a fixed
            // path's start moves back instead)
            int steps = ShapedLength(t, shape, level.Dice) + (loop ? (slots ? 2 * MinibossSlots : 0) + 2 : 1 + (level.FixedTiles.Exists(f => f.TileId == "miniboss") ? 2 * t.MinibossesPerRun : 0) + (preset != null ? 1 : 0));
            int forks = level.BranchChance > 0 ? Math.Max(1, (int)Math.Round(steps / (double)Math.Max(4, t.TrackForkEvery))) : 0;
            forks = Math.Max(0, forks - fewerForks);
            // a preset track (The Loop's ring: its points given, steps and forks as planned here) skips the length correction
            var track = preset != null ? preset(steps, forks) : RunTrack.Build(look == 0, loop, steps, forks, rng);
            if (!loop && preset == null)
            {
                // the length is what the worm walks: a split's long arm adds steps (players and bots mostly take it, it holds
                // more), so the default path gives the splits' extra length back (built again, shorter)
                // a rebuild has its own splits: a few tries, the closest walked length wins
                int Walked(RunTrack.Track tr) => tr.Main.Count - 1 + RunTrack.Excess(tr);
                // within 3 steps of the length, the build with more splits wins (a split-free track always walks exactly the
                // length, so it used to win: longer paths lost their splits, owner 2026-12-05 lengthened them)
                bool Close(RunTrack.Track tr) => Math.Abs(Walked(tr) - steps) <= 3;
                bool Better(RunTrack.Track a, RunTrack.Track b) => Close(a) != Close(b) ? Close(a)
                    : Close(a) ? a.Detours.Count > b.Detours.Count : Math.Abs(Walked(a) - steps) < Math.Abs(Walked(b) - steps);
                RunTrack.TrimTo(track, steps);
                var best = track;
                int target = steps;
                for (int i = 0; i < 10 && !(Close(best) && (forks == 0 || best.Detours.Count > 0)); i++)
                {
                    target = Math.Max(20, target - (Walked(track) - steps)); // corrected by the latest build's overshoot
                    var again = RunTrack.Build(look == 0, false, target, forks, rng);
                    RunTrack.TrimTo(again, steps); // a long way's extra steps: the path ends that much sooner
                    if (Better(again, best)) best = again;
                    track = again;
                }
                track = best;
            }

            var b = new Board();
            int n = track.Main.Count;
            int stretches = loop ? 1 : Math.Max(1, (int)Math.Round(n / (double)Math.Max(16, level.BoardLength)));
            var main = new List<RunTile>();
            for (int i = 0; i < n; i++)
            {
                var tile = Add(b.Tiles, null, i, 0);
                tile.Segment = Math.Min(stretches - 1, i * stretches / n);
                main.Add(tile);
                b.MainPath.Add(tile.Id);
            }
            for (int i = 0; i + 1 < n; i++) main[i].Next.Add(main[i + 1].Id);
            if (loop) main[n - 1].Next.Add(main[0].Id);
            var inArm = new HashSet<int>();
            var armTiles = new List<RunTile>();
            foreach (var d in track.Detours)
            {
                // the path beside a pocket or a long way holds no specials (either arm may be walked); the stretch a shortcut
                // skips does (it is the way the path goes: skipping its lair or shop is the shortcut's price)
                if (!RunTrack.IsShortcut(d)) for (int i = d.From + 1; i < d.To; i++) inArm.Add(main[i].Id);
                RunTile prev = main[d.From];
                var arm = new List<RunTile>();
                foreach (var _ in d.Pts)
                {
                    var tile = Add(b.Tiles, null, d.From + arm.Count + 1, 1);
                    tile.Segment = main[d.From].Segment;
                    if (prev == main[d.From])
                    {
                        // either arm may be the default (Next[0]): the bend is not always the long way round. A shortcut never is:
                        // the path stays the default (auto rolls and bots walk it), taking the shortcut is a choice
                        if (!RunTrack.IsShortcut(d) && rng.Chance(0.5)) prev.Next.Insert(0, tile.Id); else prev.Next.Add(tile.Id);
                    }
                    else prev.Next.Add(tile.Id);
                    arm.Add(tile);
                    prev = tile;
                }
                prev.Next.Add(main[d.To].Id);
                for (int k = 0; k < arm.Count; k++) Lay(arm[k], d.Pts[k], k == 0 ? track.Main[d.From] : d.Pts[k - 1],
                    k + 1 < arm.Count ? d.Pts[k + 1] : track.Main[d.To], track.Strict);
                armTiles.AddRange(arm);
            }
            for (int i = 0; i < n; i++)
            {
                var prevP = i > 0 ? track.Main[i - 1] : loop ? track.Main[n - 1] : track.Main[i];
                var nextP = i + 1 < n ? track.Main[i + 1] : loop ? track.Main[0] : track.Main[i];
                Lay(main[i], track.Main[i], prevP, nextP, track.Strict);
                main[i].Jump = track.Jump.Count > i && track.Jump[i];
            }
            foreach (var x in b.Tiles) x.Look = look;

            // the start: a campsite on a loop (every lap passes it), the plain start on a fixed path; the boss's arena at the end
            var start = main[0];
            start.TileId = loop ? "campfire" : "start";
            start.Fixed = true;
            if (!loop)
            {
                var end = main[n - 1];
                end.TileId = "boss_gate";
                end.Fixed = true;
            }
            b.EndTile = main[n - 1].Id;

            // the links are final from here to MakeRoom: who leads into each tile, once (HasRoom)
            var preds = Preds(b);
            // the default path's stretches: fixed specials and the pool mix per stretch
            var onTrunk = new HashSet<int>();
            foreach (var x in main) if (!inArm.Contains(x.Id)) onTrunk.Add(x.Id);
            onTrunk.Remove(start.Id);
            Reserve(main, 0, loop, onTrunk); // the start is a big platform: its neighbours go to MakeRoom
            onTrunk.Remove(main[n - 1].Id); // fixed: the arena; loop: the tile before the campsite stays a plain tile
            if (slots)
            {
                // three miniboss slots spread round the loop's trunk (owner 2026-12-03): big tiles the awakening clock's minibosses
                // appear on (RunSystem.SpawnOnSlot)
                for (int k = 1; k <= MinibossSlots; k++)
                {
                    int want = (int)Math.Round(k / (double)(MinibossSlots + 1) * n);
                    for (int dd = 0; dd < n; dd++)
                    {
                        int idx = dd % 2 == 0 ? want + dd / 2 : want - (dd + 1) / 2;
                        if (idx <= 0 || idx >= n - 1 || !onTrunk.Contains(main[idx].Id) || main[idx].MinibossSlot) continue;
                        // the platform's whole footprint free (HasRoom: its neighbours can go, nothing else within reach)
                        if (!HasRoom(b, main, idx, true, preds)) continue;
                        main[idx].MinibossSlot = true;
                        Reserve(main, idx, true, onTrunk);
                        break;
                    }
                }
            }
            int lairs = 0;
            int segments = 0;
            foreach (var x in b.Tiles) segments = Math.Max(segments, x.Segment + 1);
            b.Segments = segments;
            // a fixed path's miniboss lairs (owner 2026-12-05: one 3 tiles before the boss): RunTuning.MinibossesPerRun of them
            // evenly along the whole trunk, like the shops, each on the nearest tile with room for its platform;
            // before the shops (a shop's neighbours cannot make room: shops on the same marks pushed the lairs to the end)
            if (!loop && level.FixedTiles.Exists(f => f.TileId == "miniboss"))
                for (int i = 1; i <= t.MinibossesPerRun; i++)
                {
                    int want = (int)Math.Round(i / (double)(t.MinibossesPerRun + 1) * (n - 1));
                    // the nearest tile with room within 12 % of the mark, else anywhere from 10 % to 80 % of the way: never by the arena
                    foreach (var (lo, hi) in new[] { (want - (int)(0.12 * (n - 1)), want + (int)(0.12 * (n - 1))), ((int)(0.1 * (n - 1)), (int)(0.8 * (n - 1))) })
                    {
                        bool placed = false;
                        for (int dd = 0; dd < n && !placed; dd++)
                        {
                            int idx = (dd % 2 == 0 ? want + dd / 2 : want - (dd + 1) / 2);
                            if (idx <= 0 || idx >= n - 1 || idx < lo || idx > hi) continue;
                            var x = main[idx];
                            if (!onTrunk.Contains(x.Id) || x.TileId != null || !HasRoom(b, main, idx, false, preds)) continue;
                            x.TileId = "miniboss";
                            x.Fixed = true;
                            lairs++;
                            Reserve(main, idx, false, onTrunk);
                            placed = true;
                        }
                        if (placed) break;
                    }
                }
            // a fixed path's shops (owner 2026-12-05): one before the first miniboss, one between two minibosses, one between the
            // last miniboss and the boss (each near the middle of its stretch); more shops (RunTuning.ShopsPerRun) evenly after that
            if (!loop && level.FixedTiles.Exists(f => f.TileId == "shop"))
            {
                bool Shop(int want, int lo, int hi)
                {
                    for (int dd = 0; dd < n; dd++)
                    {
                        int idx = (dd % 2 == 0 ? want + dd / 2 : want - (dd + 1) / 2);
                        if (idx <= Math.Max(0, lo) || idx >= Math.Min(n - 1, hi)) continue;
                        var x = main[idx];
                        if (!onTrunk.Contains(x.Id) || x.TileId != null) continue;
                        x.TileId = "shop";
                        x.Fixed = true;
                        return true;
                    }
                    return false;
                }
                var marks = new List<int> { 0 };
                for (int i = 0; i < n; i++) if (main[i].TileId == "miniboss") marks.Add(i);
                marks.Add(n - 1);
                int placed = 0;
                if (marks.Count > 2)
                    for (int k = 0; k + 1 < marks.Count; k++)
                        if (Shop((marks[k] + marks[k + 1]) / 2, marks[k], marks[k + 1])) placed++;
                for (int i = 1; i <= t.ShopsPerRun && placed < t.ShopsPerRun; i++)
                    if (Shop((int)Math.Round(i / (double)(t.ShopsPerRun + 1) * (n - 1)), 0, n - 1)) placed++;
            }
            for (int seg = 0; seg < segments; seg++)
            {
                var path = new List<RunTile>();
                foreach (var x in main) if (x.Segment == seg && x != start && (loop || x != main[n - 1])) path.Add(x);
                var all = new List<RunTile>(path);
                foreach (var x in armTiles) if (x.Segment == seg) all.Add(x);
                int last = path.Count - 1;
                if (last < 0) continue;
                foreach (var ft in level.FixedTiles)
                {
                    if (loop && ft.TileId == "campfire") continue; // the campsite is the start
                    if (!loop && ft.TileId == "shop") continue; // placed along the whole path above
                    if (ft.TileId == "miniboss") continue; // a loop's minibosses wait in its middle; a fixed path's are placed above
                    int want = Math.Max(0, Math.Min(last, (int)Math.Round(ft.At * last)));
                    RunTile slot = null;
                    bool lair = ft.TileId == "miniboss";
                    for (int dd = 0; dd <= last && slot == null; dd++)
                        foreach (int idx in new[] { want + dd, want - dd })
                            if (idx >= 0 && idx <= last && onTrunk.Contains(path[idx].Id) && path[idx].TileId == null
                                && (!lair || HasRoom(b, main, main.IndexOf(path[idx]), loop, preds))) { slot = path[idx]; break; }
                    if (slot == null) continue;
                    slot.TileId = ft.TileId;
                    slot.Fixed = true;
                    if (lair) { lairs++; Reserve(main, main.IndexOf(slot), loop, onTrunk); }
                }
                // no boss tiles on a shaped board (owner, 2026-12-01): a loop's boss waits in the middle and comes when its time is up
                var theme = seg == 0 || t.SegmentThemes.Count == 0 ? null : t.SegmentThemes[rng.Range(0, t.SegmentThemes.Count)];
                var usedOnce = new HashSet<string>();
                foreach (var x in all)
                    if (x.TileId != null && content.BoardTiles.TryGetValue(x.TileId, out var def) && def.Once) usedOnce.Add(x.TileId);
                foreach (var x in all)
                    if (x.TileId == null) x.TileId = PickPoolTile(content, level.TilePoolId, rng, usedOnce, theme, run);
                // a scheduled Run Quest encounter (a loop has one stretch: it counts as the quest's segment)
                RunSystem.PlaceQuestTile(content, run, loop ? Math.Max(seg, content.QuestTuning.Segment) : seg, path, onTrunk);
            }
            MakeRoom(b, main, run, loop, !loop && preset == null);
            return b;
        }

        /// <summary>A tile drawn as a big platform (a miniboss lair or slot, the boss's arena): it takes the room of three.</summary>
        /// <summary>
        /// A wide platform: a miniboss lair or slot, the boss's arena, and the start (owner 2026-12-05: the start tile large on every
        /// path, room for the boss that comes to sit on it on a Looping path).
        /// </summary>
        public static bool IsBigTile(RunTile t) => t.Id == 0 || t.MinibossSlot || t.TileId == "miniboss" || t.TileId == "boss_gate";

        /// <summary>
        /// The footprints, in path grid units (one step = 1; owner 2026-12-03: "calculate exact sizes"): a tile is
        /// <see cref="TileSide"/> wide, a big platform <see cref="BigTileScale"/> times that. Turned any way, a square reaches at
        /// most half its side × √2 from its centre, so two pieces never touch when their centres are further apart than the sum
        /// of those reaches plus <see cref="Padding"/>. The client draws exactly these sizes (WorldBoard.GridTileScale / BigTileScale).
        /// </summary>
        public const double TileSide = 0.88, BigTileScale = 2.1, Padding = 0.05;
        public static double Reach(bool big) => TileSide * (big ? BigTileScale : 1) / 2 * Math.Sqrt(2);
        /// <summary>
        /// The room in a loop's middle for the boss's platform: the largest circle round the loop's centre that keeps
        /// <see cref="Padding"/> from every tile's reach. The platform is the square inside it (side = room × √2).
        /// </summary>
        public static double LoopPlatformRoom(List<RunTile> tiles)
        {
            if (tiles.Count == 0) return 0;
            Centre(tiles, out double cx, out double cy);
            double room = double.MaxValue;
            foreach (var t in tiles)
                room = Math.Min(room, Math.Sqrt((t.PosX - cx) * (t.PosX - cx) + (t.PosY - cy) * (t.PosY - cy)) - Reach(IsBigTile(t)) - Padding);
            return room;
        }

        /// <summary>The least room a loop keeps for its boss's platform (a platform about 2.3 steps wide, more than a big tile).</summary>
        public const double MinLoopPlatformRoom = 1.6;

        /// <summary>Centre distance a big platform needs from a plain tile (≈ 1.98) and from another platform (≈ 2.66).</summary>
        public static double BigClearance(bool otherBig) => Reach(true) + Reach(otherBig) + Padding;

        /// <summary>
        /// Moves a big platform at a path's end (the arena, or the start) out along the line from <paramref name="from"/> through
        /// it, up to three cells (a natural path in quarter steps), until its footprint is clear of every other tile:
        /// <paramref name="linked"/>, the tile it is joined to, in line keeps their two half sides. A move makes the link a hop:
        /// two cells on the grid, 1.7..2.7 units on a natural path. False when no spot is clear.
        /// </summary>
        private static bool MoveOut(Board b, HashSet<int> remove, RunTile tile, RunTile from, RunTile linked, out bool moved)
        {
            moved = false;
            double dx = tile.PosX - from.PosX, dy = tile.PosY - from.PosY, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6) return false;
            dx /= len; dy /= len;
            double inLine = TileSide * (BigTileScale + 1) / 2 + Padding;
            bool Fits(double x, double y)
            {
                foreach (var o in b.Tiles)
                {
                    if (o == tile || remove.Contains(o.Id)) continue;
                    double d = Math.Sqrt((o.PosX - x) * (o.PosX - x) + (o.PosY - y) * (o.PosY - y));
                    if (d < (o == linked ? inLine : BigClearance(IsBigTile(o))) - 1e-6) return false;
                }
                return true;
            }
            for (double k = 0; k <= 3; k += tile.Look == 0 ? 1 : 0.25)
            {
                double nx = tile.PosX + dx * k, ny = tile.PosY + dy * k;
                if (tile.Look == 0) { nx = Math.Round(nx); ny = Math.Round(ny); }
                if (k > 0)
                {
                    double hop = Math.Sqrt((nx - linked.PosX) * (nx - linked.PosX) + (ny - linked.PosY) * (ny - linked.PosY));
                    if (tile.Look == 0 ? Math.Abs(hop - 2) > 1e-9 : hop < 1.7 || hop > 2.7) continue;
                }
                if (!Fits(nx, ny)) continue;
                if (k > 0) { tile.PosX = nx; tile.PosY = ny; moved = true; }
                return true;
            }
            return false;
        }

        private static Dictionary<int, List<RunTile>> Preds(Board b)
        {
            var preds = new Dictionary<int, List<RunTile>>();
            foreach (var x in b.Tiles) foreach (int k in x.Next) { if (!preds.TryGetValue(k, out var l)) preds[k] = l = new List<RunTile>(); l.Add(x); }
            return preds;
        }

        /// <summary>
        /// A plain trunk tile MakeRoom may take out beside a platform: one way in and one way out (no fork, no rejoin, also not
        /// right before one), not fixed / big / a hop, on a straight stretch (the path then runs on in a line through the room).
        /// </summary>
        private static bool Removable(Board b, Dictionary<int, List<RunTile>> preds, RunTile nb, bool loop = false)
        {
            if (nb.Id == b.EndTile && !loop || nb.Fixed || IsBigTile(nb) || nb.Next.Count != 1 || nb.Jump || b.Tiles[nb.Next[0]].Jump) return false;
            if (!preds.TryGetValue(nb.Id, out var ps) || ps.Count != 1 || ps[0].Next.Count != 1) return false;
            var after = b.Tiles[nb.Next[0]];
            if (!preds.TryGetValue(after.Id, out var pa) || pa.Count != 1) return false;
            double ax = nb.PosX - ps[0].PosX, ay = nb.PosY - ps[0].PosY, bx = after.PosX - nb.PosX, by = after.PosY - nb.PosY;
            double cos = (ax * bx + ay * by) / Math.Max(1e-9, Math.Sqrt(ax * ax + ay * ay) * Math.Sqrt(bx * bx + by * by));
            return cos >= 0.97;
        }

        /// <summary>A platform's path neighbours go to MakeRoom: no special tile (shop, quest, lair) may take them meanwhile.</summary>
        private static void Reserve(List<RunTile> main, int i, bool loop, HashSet<int> onTrunk)
        {
            int n = main.Count;
            foreach (int d in new[] { -1, 1 })
            {
                int k = loop ? ((i + d) % n + n) % n : i + d;
                if (k >= 0 && k < n) onTrunk.Remove(main[k].Id);
            }
        }

        /// <summary>
        /// Whether main[i] can become a big platform without touching anything: both path neighbours can go (MakeRoom), the
        /// tiles after them are plain (no chain of removals), and every other tile — the other arm of a split, another stretch
        /// of the loop or the path — keeps <see cref="BigClearance"/> from it (another platform its larger one).
        /// </summary>
        private static bool HasRoom(Board b, List<RunTile> main, int i, bool loop, Dictionary<int, List<RunTile>> preds)
        {
            int n = main.Count;
            int At(int k) => loop ? ((k % n) + n) % n : k;
            for (int d = -3; d <= 3; d++)
            {
                int k = At(i + d);
                if (k < 0 || k >= n) return false; // a platform needs a stretch on both sides
                if (d != 0 && IsBigTile(main[k])) return false;
            }
            if (main[i].Jump || main[At(i + 1)].Jump) return false;
            if (!Removable(b, preds, main[At(i - 1)], loop) || !Removable(b, preds, main[At(i + 1)], loop)) return false;
            var me = main[i];
            var gone = new HashSet<int> { me.Id, main[At(i - 1)].Id, main[At(i + 1)].Id };
            foreach (var o in b.Tiles)
            {
                if (gone.Contains(o.Id)) continue;
                double dx = o.PosX - me.PosX, dy = o.PosY - me.PosY;
                if (Math.Sqrt(dx * dx + dy * dy) < BigClearance(IsBigTile(o)) - 1e-6) return false;
            }
            return true;
        }

        /// <summary>
        /// Room for the big platforms (owner 2026-12-03: "larger, but did not actually get more space"): a big tile takes the place of
        /// three, its plain neighbours on the trunk go and the path runs straight on to the next tile, two cells off. Never a fixed
        /// tile, a fork or a rejoin. The board's ids are compacted afterwards (Next, the main path, the end, the quest's tile).
        /// </summary>
        private static void MakeRoom(Board b, List<RunTile> main, ActiveRun run, bool loop, bool startMoves = false)
        {
            int n = main.Count;
            var remove = new HashSet<int>();
            var preds = Preds(b);
            for (int i = 0; i < n; i++)
            {
                if (!IsBigTile(main[i])) continue;
                if (i == 0 && startMoves) continue; // a fixed path's start moves back instead (below)
                foreach (int d in new[] { -1, 1 })
                {
                    int j = i + d;
                    if (loop) j = (j + n) % n;
                    if (j <= 0 || j >= n) continue; // never the start; a fixed path's end is the arena itself
                    var nb = main[j];
                    if (remove.Contains(nb.Id) || !Removable(b, preds, nb, loop)) continue;
                    if (remove.Contains(nb.Next[0]) || remove.Contains(preds[nb.Id][0].Id)) continue;
                    remove.Add(nb.Id);
                }
            }
            // never two removed in a row (each removed tile hands its link on to a kept one)
            foreach (int id in new List<int>(remove)) if (remove.Contains(id) && remove.Contains(b.Tiles[id].Next[0])) remove.Remove(id);
            // a fixed path's arena is its end: nothing lies beyond it, so it moves out along the path's last heading (up to three
            // cells, a hop; a natural path in quarter steps) until its footprint is clear of every other tile (the one before it,
            // in line, of their two half sides). Its start likewise moves back along the first heading (owner 2026-12-05: the start
            // a big platform on every path), unless the path's own first stretch is straight enough (a ring's calm start: its
            // neighbour went above).
            if (!loop && preds.TryGetValue(b.EndTile, out var endPreds) && endPreds.Count == 1)
            {
                var end = b.Tiles[b.EndTile]; var p0 = endPreds[0];
                var before = remove.Contains(p0.Id) && preds.TryGetValue(p0.Id, out var pp) && pp.Count == 1 ? pp[0] : p0;
                b.ArenaClear = MoveOut(b, remove, end, p0, before, out bool moved);
                if (moved) end.Jump = true; // a move makes the way in a hop
            }
            if (startMoves && n > 1 && main[0].Next.Count == 1)
            {
                var first = b.Tiles[main[0].Next[0]];
                b.StartClear = MoveOut(b, remove, main[0], first, first, out bool moved);
                if (moved) first.Jump = true; // the way out a hop
            }
            if (!startMoves)
            {
                // a ring's start (the campsite; a Looping stretch's start): its neighbours made room above, or not
                var st = main[0];
                foreach (var o in b.Tiles)
                {
                    if (o == st || remove.Contains(o.Id)) continue;
                    bool linked = st.Next.Contains(o.Id) || o.Next.Contains(st.Id)
                        || remove.Contains(st.Next.Count == 1 ? st.Next[0] : -1) && b.Tiles[st.Next[0]].Next.Contains(o.Id)
                        || preds.TryGetValue(st.Id, out var sp) && sp.Count == 1 && remove.Contains(sp[0].Id) && o.Next.Contains(sp[0].Id);
                    double d = Math.Sqrt((o.PosX - st.PosX) * (o.PosX - st.PosX) + (o.PosY - st.PosY) * (o.PosY - st.PosY));
                    if (d < (linked && !IsBigTile(o) ? TileSide * (BigTileScale + 1) / 2 + Padding : BigClearance(IsBigTile(o))) - 1e-6) { b.StartClear = false; break; }
                }
            }
            if (remove.Count == 0) return;
            // a loop's end is only the tile before its campsite: when that one made room, the one before it is
            if (loop && remove.Contains(b.EndTile)) b.EndTile = preds[b.EndTile][0].Id;
            foreach (int id in remove)
            {
                var nb = b.Tiles[id];
                foreach (var p in preds[id]) for (int k = 0; k < p.Next.Count; k++) if (p.Next[k] == id) p.Next[k] = nb.Next[0];
                b.Tiles[nb.Next[0]].Jump = true; // reached two cells on: a hop over the room the platform takes
            }
            var map = new Dictionary<int, int>();
            var kept = new List<RunTile>();
            foreach (var x in b.Tiles) if (!remove.Contains(x.Id)) { map[x.Id] = kept.Count; kept.Add(x); }
            foreach (var x in kept)
            {
                x.Id = map[x.Id];
                for (int k = 0; k < x.Next.Count; k++) x.Next[k] = map[x.Next[k]];
            }
            b.Tiles = kept;
            b.MainPath = b.MainPath.FindAll(id => map.ContainsKey(id)).ConvertAll(id => map[id]);
            b.EndTile = map[b.EndTile];
            if (run?.Quest != null && run.Quest.Placed && map.TryGetValue(run.Quest.Tile, out int q)) run.Quest.Tile = q;
            main.RemoveAll(x => !map.ContainsKey(x.Id) || kept[map[x.Id]] != x);
        }

        /// <summary>Puts a shaped-board tile on its track point, turned along the track (strict: a grid heading; natural: the tangent).</summary>
        private static void Lay(RunTile tile, RunTrack.P p, RunTrack.P prev, RunTrack.P next, bool strict)
        {
            tile.PosX = p.X;
            tile.PosY = p.Y;
            tile.Height = 0;
            var into = p - prev;
            if (into.Len < 1e-6) into = next - p;
            if (strict)
            {
                int d = into.X > 0.5 ? 1 : into.X < -0.5 ? 3 : into.Y < -0.5 ? 2 : 0;
                tile.Dir = DirDeg[d];
            }
            else
            {
                var tan = next - prev;
                if (tan.Len < 1e-6) tan = into;
                tile.Dir = Math.Atan2(tan.X, tan.Y) * 180 / Math.PI; // compass: 0 = +Y, 90 = +X
            }
        }

        /// <summary>The middle of a loop board (the average of its tiles' places): where the boss rises when it awakes.</summary>
        public static void Centre(List<RunTile> tiles, out double x, out double y)
        {
            x = y = 0;
            int n = 0;
            // the loop itself (lane 0): side paths bow outward and would pull the middle toward them
            foreach (var t in tiles) { if (t.Segment < 0 || t.Y != 0) continue; x += t.PosX; y += t.PosY; n++; }
            if (n > 0) { x /= n; y /= n; }
        }

        /// <summary>Appends one segment after the open end (new tiles only; nothing behind the worm changes).</summary>
        public static void AppendSegment(ContentDb content, LevelDef level, Board b, Rng rng, ActiveRun run = null)
        {
            var t = content.RunTuning;
            int segment = b.Segments++;
            var theme = segment == 0 || t.SegmentThemes.Count == 0 ? null : t.SegmentThemes[rng.Range(0, t.SegmentThemes.Count)];
            var layout = PickLayout(t, rng, level);
            var startTile = b.Tiles[b.EndTile];
            var cur = startTile;
            int col = cur.X;
            int target = Math.Max(8, level.BoardLength);
            int minArm = Math.Max(1, t.BranchMinArm), maxArm = Math.Max(minArm, t.BranchMaxArm);
            // Trunk tiles the fixed specials need (+2: the open end stays free, one spare).
            int fixedCount = level.FixedTiles.Count;
            double branchChance = level.BranchChance * (layout != null ? layout.BranchMult : 1);
            int count = 0, trunkCount = 0;
            var path = new List<RunTile>();   // default path of the segment (trunk + first arms), in order
            var trunk = new List<RunTile>();  // tiles every path of the segment passes
            var all = new List<RunTile>();
            var pieces = new List<Piece>();
            bool lastWasJoin = false;
            while (count < target)
            {
                int left = target - count;
                // A fork needs room for its first arm + the join, and the trunk must still fit every fixed special.
                bool canBranch = count > 0 && !lastWasJoin && left >= maxArm + 3 && trunkCount + (left - (maxArm + 1)) + 1 >= fixedCount + 2;
                if (canBranch && rng.Chance(branchChance))
                {
                    int lenA = rng.Range(minArm, maxArm + 1), lenB = rng.Range(minArm, maxArm + 1);
                    // grid layout: both arms run around one rectangle, so their lengths need the same parity
                    if (((lenA - lenB) & 1) != 0) lenA += lenA > lenB ? -1 : 1; // toward the other arm: stays in range, no bias
                    var armA = Chain(b.Tiles, cur, lenA, col + 1, 0, segment, all);
                    var armB = Chain(b.Tiles, cur, lenB, col + 1, 1, segment, all);
                    col += Math.Max(lenA, lenB) + 1;
                    var join = Add(b.Tiles, null, col, 0);
                    join.Segment = segment;
                    all.Add(join);
                    armA[armA.Count - 1].Next.Add(join.Id);
                    armB[armB.Count - 1].Next.Add(join.Id);
                    path.AddRange(armA);
                    path.Add(join);
                    trunk.Add(join);
                    pieces.Add(new Piece { Tile = join, ArmA = armA, ArmB = armB });
                    count += lenA + 1;
                    trunkCount++;
                    lastWasJoin = true;
                    cur = join;
                }
                else
                {
                    col++;
                    var nt = Add(b.Tiles, null, col, 0);
                    nt.Segment = segment;
                    all.Add(nt);
                    cur.Next.Add(nt.Id);
                    path.Add(nt);
                    trunk.Add(nt);
                    pieces.Add(new Piece { Tile = nt });
                    count++;
                    trunkCount++;
                    lastWasJoin = false;
                    cur = nt;
                }
            }
            b.EndTile = cur.Id;
            foreach (var s in path) b.MainPath.Add(s.Id);

            // Fixed specials at fractions of the segment's default path, on trunk tiles only: every path passes them, so no
            // fork can bypass a miniboss lair, a shop or the campfire. The open end stays free (the next segment may fork there).
            var onTrunk = new HashSet<int>();
            foreach (var x in trunk) onTrunk.Add(x.Id);
            onTrunk.Remove(cur.Id);
            int last = path.Count - 1;
            int lairs = 0;
            foreach (var x in b.Tiles) if (x.TileId == "miniboss") lairs++;
            foreach (var ft in level.FixedTiles)
            {
                // a run has RunTuning.MinibossesPerRun minibosses, all on the path: lairs only in the first segments
                if (ft.TileId == "miniboss" && lairs >= t.MinibossesPerRun) continue;
                int want = Math.Max(0, Math.Min(last, (int)Math.Round(ft.At * last)));
                RunTile slot = null;
                for (int d = 0; d <= last && slot == null; d++)
                    foreach (int idx in new[] { want + d, want - d })
                        if (idx >= 0 && idx <= last && onTrunk.Contains(path[idx].Id) && path[idx].TileId == null) { slot = path[idx]; break; }
                if (slot == null) continue;
                slot.TileId = ft.TileId;
                slot.Fixed = true;
                if (ft.TileId == "miniboss") lairs++;
            }

            // Dedicated boss tiles.
            BossDef boss = level.BossId != null && content.RunBosses.TryGetValue(level.BossId, out var bd) ? bd : null;
            if (boss != null && boss.BossTileIds.Count > 0)
            {
                var free = new List<RunTile>();
                foreach (var x in all) if (x.TileId == null) free.Add(x);
                for (int i = 0; i < boss.BossTileCount && free.Count > 0; i++)
                {
                    int k = rng.Range(0, free.Count);
                    var x = free[k];
                    free.RemoveAt(k);
                    x.TileId = boss.BossTileIds[i % boss.BossTileIds.Count];
                    x.Fixed = true;
                }
            }

            // Pool fill with the segment's mix ("once" tiles at most once per segment).
            var usedOnce = new HashSet<string>();
            foreach (var x in all)
                if (x.TileId != null && content.BoardTiles.TryGetValue(x.TileId, out var d) && d.Once) usedOnce.Add(x.TileId);
            foreach (var x in all)
                if (x.TileId == null) x.TileId = PickPoolTile(content, level.TilePoolId, rng, usedOnce, theme, run);
            // a scheduled Run Quest encounter replaces one pool tile on the trunk (forced stop; the board's random picks stay the same)
            RunSystem.PlaceQuestTile(content, run, segment, path, onTrunk);

            GridLayout(t, b, startTile, pieces, layout, segment);
        }

        // ---- iso grid layout ------------------------------------------------------------------------------------------

        /// <summary>Grid headings: index 0 +Y, 1 +X, 2 −Y, 3 −X (RunTile.Dir 0 / 90 / 180 / −90 degrees).</summary>
        private static readonly int[] DX = { 0, 1, 0, -1 };
        private static readonly int[] DY = { 1, 0, -1, 0 };
        private static readonly double[] DirDeg = { 0, 90, 180, -90 };

        /// <summary>Screen-horizontal coordinate of a grid cell (iso: +X runs up-right, +Y up-left).</summary>
        public static int Lateral(int x, int y) => x - y;

        /// <summary>The cell a tile sits on (grid layout: PosX / PosY are whole numbers).</summary>
        public static int CellX(RunTile t) => (int)Math.Round(t.PosX);
        public static int CellY(RunTile t) => (int)Math.Round(t.PosY);

        /// <summary>Grid heading index of a tile's Dir (0 +Y, 1 +X, 2 −Y, 3 −X).</summary>
        public static int Heading(RunTile t) =>
            Math.Abs(t.Dir - 90) < 1 ? 1 : Math.Abs(Math.Abs(t.Dir) - 180) < 1 ? 2 : Math.Abs(t.Dir + 90) < 1 ? 3 : 0;

        /// <summary>Deterministic 0..1 value for a layout decision (no Rng draw: the layout never changes the board's content).</summary>
        private static double Hash01(int segment, int salt)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)segment) * 16777619;
                h = (h ^ (uint)salt) * 16777619;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }

        /// <summary>
        /// Lays one segment out on the iso grid (display only, no randomness of its own). Every move is one cell along a grid
        /// axis: straight runs and right-angle turns, hairpins (a U-turn that wraps a set-piece slot), raised sections (Height
        /// 0/1, changing between runs = a step), and forks as rectangles: both arms run around the box from the fork tile to the
        /// join on the opposite corner, the box's inside is a set-piece slot. Invariant: the open end (head) is the only tile in
        /// its closed up-quadrant {x ≥ head.x, y ≥ head.y}; every shape only places cells inside that quadrant and leaves the
        /// new head's quadrant empty, so no two tiles ever share a cell and set-piece slots stay free for good.
        /// </summary>
        private static void GridLayout(RunTuning t, Board b, RunTile start, List<Piece> pieces, BoardLayoutDef style, int segment)
        {
            int x = CellX(start), y = CellY(start), h = start.Height;
            int band = Math.Max(4, t.GridBand);
            var kind = style != null ? style.Kind : BoardLayoutKind.Straight;
            double jumpChance = style != null ? style.JumpChance : 0;
            int look = style != null ? style.Look : 0;
            int lastDir = Heading(start) == 1 ? 1 : 0;
            int forcedDir = -1;
            var plan = new Queue<int>();
            int salt = 0;
            for (int p = 0; p < pieces.Count; p++)
            {
                var piece = pieces[p];
                if (piece.ArmA != null)
                {
                    plan.Clear();
                    forcedDir = ForkLayout(b, piece, ref x, ref y, h, band, segment, ref salt, look == 1 ? BoardLayoutKind.Natural : kind);
                    lastDir = forcedDir == 0 ? 1 : 0;
                    foreach (var a in piece.ArmA) a.Look = look;
                    foreach (var a in piece.ArmB) a.Look = look;
                    piece.Tile.Look = look;
                    continue;
                }
                if (plan.Count == 0)
                {
                    int room = 0;
                    for (int q = p; q < pieces.Count && pieces[q].ArmA == null; q++) room++;
                    bool forkSoon = true; // a fork may follow this stretch (the next segment can fork right after its first tile)
                    h = PlanMacro(b, plan, kind, x, y, h, band, room, forkSoon, ref lastDir, ref forcedDir, segment, ref salt);
                }
                int d = plan.Dequeue();
                bool jumpable = (d & JumpFlag) != 0;
                d &= 3;
                // a gap (owner, 2026-11-30): the tile stands two cells on, the worm hops over the empty cell between. Only on
                // straight runs near the middle of the band (the plan's lateral bookkeeping assumes single steps)
                // the jump takes the run's next planned step as well (the gap cell), so the run still ends where it was planned
                bool jump = jumpable && jumpChance > 0 && plan.Count > 0 && (plan.Peek() & 3) == d && Hash01(segment, 5000 + p) < jumpChance
                    && p > 0 && pieces[p - 1].ArmA == null;
                if (jump) { plan.Dequeue(); x += DX[d]; y += DY[d]; }
                x += DX[d]; y += DY[d];
                Place(piece.Tile, x, y, d, h);
                piece.Tile.Jump = jump;
                piece.Tile.Look = look;
            }
        }

        /// <summary>Plan entries of straight runs carry this flag: a jump may replace the step.</summary>
        private const int JumpFlag = 8;

        /// <summary>Plans the next trunk shape (a straight run, or a hairpin around a set-piece slot); returns its height.</summary>
        private static int PlanMacro(Board b, Queue<int> plan, BoardLayoutKind kind, int x, int y, int h, int band, int room, bool forkSoon,
            ref int lastDir, ref int forcedDir, int segment, ref int salt)
        {
            int v = Lateral(x, y);
            double hairpinChance = kind == BoardLayoutKind.Hook ? 0.8 : kind == BoardLayoutKind.Straight ? 0.4 : kind == BoardLayoutKind.Diamonds ? 0.35
                : kind == BoardLayoutKind.Grid ? 0.5 : kind == BoardLayoutKind.Natural ? 0.35 : 0.55;
            // hairpin: out a, across hb, back a (back ≤ out keeps the quadrant invariant), then hc on (keeps the next run off
            // the U). Two sizes: the wide one (3, 3, 3, 2) and a tight one (2, 2, 2, 2) that fits the short trunk stretches
            // between forks. Right after a fork it may start only along the fork's exit heading.
            if (Hash01(segment, salt++) < hairpinChance)
            {
                bool wide = room >= 11 && Hash01(segment, salt++) < 0.55;
                int ha = wide ? 3 : 2, hb = wide ? 3 : 2, hc = 2;
                int hlen = ha + hb + ha + hc;
                if (room >= hlen)
                {
                    // X-major (+X a, +Y b, −X a, +Y c): lateral from v up to v+a, down to v+a−b−a−c; Y-major mirrored
                    int xmMax = v + ha, xmMin = v + ha - hb - ha - hc;
                    int ymMin = v - ha, ymMax = v - ha + hb + ha + hc;
                    bool xm = xmMax <= band && xmMin >= -band && (forcedDir < 0 || forcedDir == 1);
                    bool ym = ymMax <= band && ymMin >= -band && (forcedDir < 0 || forcedDir == 0);
                    // before a fork the hairpin must leave room to get back to the middle of the band
                    int after = room - hlen;
                    if (forkSoon && Math.Abs(xmMin) - 1 > after) xm = false;
                    if (forkSoon && Math.Abs(ymMax) - 1 > after) ym = false;
                    if (xm && ym)
                    {
                        if (v > 0) ym = false;
                        else if (v < 0) xm = false;
                        else if (Hash01(segment, salt++) < 0.5) xm = false;
                        else ym = false;
                    }
                    if (xm || ym)
                    {
                        int f = xm ? 1 : 0, sd = xm ? 0 : 1, back = xm ? 3 : 2;
                        for (int i = 0; i < ha; i++) plan.Enqueue(f);
                        for (int i = 0; i < hb; i++) plan.Enqueue(sd);
                        for (int i = 0; i < ha; i++) plan.Enqueue(back);
                        for (int i = 0; i < hc; i++) plan.Enqueue(sd);
                        // the slot inside the U, between the outgoing and the return run
                        b.SetPieces.Add(xm
                            ? new RunSetPiece { X = x + 1, Y = y + 1, W = ha - 1, H = hb - 1, Height = h, Segment = segment, Shape = "hairpin" }
                            : new RunSetPiece { X = x + 1, Y = y + 1, W = hb - 1, H = ha - 1, Height = h, Segment = segment, Shape = "hairpin" });
                        lastDir = sd;
                        forcedDir = -1;
                        return h;
                    }
                }
            }

            // straight run: turn (alternate axis) unless the style keeps going or the band forbids it
            int dir;
            if (forcedDir >= 0) dir = forcedDir;
            else
            {
                dir = lastDir == 1 ? 0 : 1;
                bool keep = Hash01(segment, salt++) < (kind == BoardLayoutKind.Straight ? 0.3 : kind == BoardLayoutKind.Grid ? 0.45 : kind == BoardLayoutKind.Natural ? 0 : 0.12);
                if (keep) dir = lastDir;
            }
            forcedDir = -1;
            bool steer = forkSoon && Math.Abs(v) > 1 && room <= Math.Abs(v) + 3;
            if (steer) dir = v > 0 ? 0 : 1; // a fork's box needs the whole band: start it mid-band
            if (dir == 1 && v >= band - 1) dir = 0;
            else if (dir == 0 && v <= -band + 1) dir = 1;
            int lo, hi;
            switch (kind)
            {
                case BoardLayoutKind.Straight: lo = 3; hi = 6; break;
                case BoardLayoutKind.ZigZag: lo = 2; hi = 3; break;
                case BoardLayoutKind.WideCurve: lo = 3; hi = 5; break;
                case BoardLayoutKind.Grid: lo = 4; hi = 7; break;
                // the trail turns after every run of 2–4: the client smooths those corners into waves and bends (WorldBoard)
                case BoardLayoutKind.Natural: lo = 3; hi = 5; break;
                default: lo = 2; hi = 4; break;
            }
            int len = lo + (int)(Hash01(segment, salt++) * (hi - lo + 1));
            int roomBand = dir == 1 ? band - v : v + band;
            if (steer) roomBand = Math.Min(roomBand, Math.Abs(v)); // stop in the middle
            len = Math.Max(1, Math.Min(len, Math.Min(room, roomBand)));
            // before a fork, never run so far out that the trunk left cannot bring the path back to the middle
            int step = dir == 1 ? 1 : -1;
            while (forkSoon && len > 1 && Math.Abs(v + step * len) - 1 > room - len) len--;
            if (forkSoon && Math.Abs(v + step) - 1 > room - 1 && Math.Abs(v - step) <= band) { dir = 1 - dir; step = -step; }
            for (int i = 0; i < len; i++) plan.Enqueue(dir | (i > 0 || kind == BoardLayoutKind.Natural ? JumpFlag : 0));
            lastDir = dir;
            // a raised section (or the step back down) starts with this run (the board game stays flat)
            double stepChance = kind == BoardLayoutKind.Grid || kind == BoardLayoutKind.Natural ? 0 : 0.3;
            if (Hash01(segment, salt++) < stepChance) h = h == 0 ? 1 : 0;
            return h;
        }

        /// <summary>
        /// A fork as a rectangle k × m from the fork tile (corner 0,0) to the join (corner k,m): one arm runs +X then +Y, the
        /// other +Y then +X; the longer arm (arm lengths differ by an even number, AppendSegment) detours w cells further out
        /// on its far side. Every cell is in the fork tile's up-quadrant; the join is the new head. Returns the exit heading
        /// (away from a detour, so the path never runs alongside an arm).
        /// </summary>
        private static int ForkLayout(Board b, Piece piece, ref int x, ref int y, int h, int band, int segment, ref int salt,
            BoardLayoutKind kind = BoardLayoutKind.Straight)
        {
            int nA = piece.ArmA.Count, nB = piece.ArmB.Count;
            int sum = Math.Min(nA, nB) + 1; // k + m − 1 = the shorter arm
            int w = Math.Abs(nA - nB) / 2;
            int v = Lateral(x, y);
            // pick the box (k × m) and which arm runs +X first: inside the band (arms reach v − m − wy .. v + k + wx), join
            // nearest the middle; the longer arm detours on its far side
            int bestK = 2, bestScore = int.MaxValue;
            bool bestAX = true;
            for (int k0 = 2; k0 <= sum - 2; k0++)
                for (int ax = 0; ax < 2; ax++)
                {
                    bool aX = ax == 0;
                    int m0 = sum - k0;
                    int wx0 = (aX ? nA : nB) > Math.Min(nA, nB) ? w : 0, wy0 = (aX ? nB : nA) > Math.Min(nA, nB) ? w : 0;
                    int over = Math.Max(0, v + k0 + wx0 - band) + Math.Max(0, -band - (v - m0 - wy0));
                    // the board game wants square boxes; the natural trail thin ones (two parallel lanes)
                    int shape = kind == BoardLayoutKind.Natural ? (Math.Min(k0, m0) - 2) * 6 : kind == BoardLayoutKind.Grid ? Math.Abs(k0 - m0) * 4 : Math.Abs(k0 - m0);
                    int score = over * 1000 + Math.Abs(v + k0 - m0) * 10 + shape + (int)(Hash01(segment, salt + k0 * 2 + ax) * 3);
                    if (score < bestScore) { bestScore = score; bestK = k0; bestAX = aX; }
                }
            salt += 64;
            int k = bestK, m = sum - k;
            bool aXFirst = bestAX;
            var xArm = aXFirst ? piece.ArmA : piece.ArmB;
            var yArm = aXFirst ? piece.ArmB : piece.ArmA;
            int wx = (xArm.Count - (k + m - 1)) / 2, wy = (yArm.Count - (k + m - 1)) / 2;

            // X-first arm: (1..k+wx, 0), (k+wx, 1..m−1), then back (k+wx−1 .. k, m−1)
            var cells = new List<int[]>();
            for (int i = 1; i <= k + wx; i++) cells.Add(new[] { i, 0 });
            for (int j = 1; j <= m - 1; j++) cells.Add(new[] { k + wx, j });
            for (int i = k + wx - 1; i >= k; i--) cells.Add(new[] { i, m - 1 });
            PlaceArm(xArm, cells, x, y, h);
            // Y-first arm: (0, 1..m+wy), (1..k−1, m+wy), then down (k−1, m+wy−1 .. m)
            cells.Clear();
            for (int j = 1; j <= m + wy; j++) cells.Add(new[] { 0, j });
            for (int i = 1; i <= k - 1; i++) cells.Add(new[] { i, m + wy });
            for (int j = m + wy - 1; j >= m; j--) cells.Add(new[] { k - 1, j });
            PlaceArm(yArm, cells, x, y, h);

            b.SetPieces.Add(new RunSetPiece { X = x + 1, Y = y + 1, W = k - 1, H = m - 1, Height = h, Segment = segment, Shape = "loop" });
            x += k; y += m;
            Place(piece.Tile, x, y, aXFirst ? 0 : 1, h); // the join, entered from the default arm's side
            int lat = Lateral(x, y);
            int exit = wx > 0 ? 0 : wy > 0 ? 1 : lat > 0 ? 0 : 1;
            if (wx == 0 && wy == 0)
            {
                if (exit == 1 && lat >= band - 1) exit = 0;
                if (exit == 0 && lat <= -band + 1) exit = 1;
            }
            return exit;
        }

        private static void PlaceArm(List<RunTile> arm, List<int[]> cells, int x0, int y0, int h)
        {
            int px = x0, py = y0;
            for (int i = 0; i < arm.Count; i++)
            {
                int cx = x0 + cells[i][0], cy = y0 + cells[i][1];
                int d = cx > px ? 1 : cx < px ? 3 : cy > py ? 0 : 2;
                Place(arm[i], cx, cy, d, h);
                px = cx; py = cy;
            }
        }

        private static void Place(RunTile tile, int x, int y, int dir, int height)
        {
            tile.PosX = x;
            tile.PosY = y;
            tile.Dir = DirDeg[dir];
            tile.Height = height;
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>
        /// Layout of the boss arena (RunSystem.OpenEncounter): the free grid cell next to the worm, straight ahead if it can.
        /// Without <paramref name="tiles"/> it goes straight ahead.
        /// </summary>
        public static void PlaceAhead(RunTile from, RunTile tile, List<RunTile> tiles = null)
        {
            tile.Segment = from.Segment;
            int fx = CellX(from), fy = CellY(from);
            int fwd = Heading(from);
            int[] order = { fwd, 0, 1, 3, 2 };
            foreach (int d in order)
            {
                int cx = fx + DX[d], cy = fy + DY[d];
                bool free = true;
                if (tiles != null)
                    foreach (var o in tiles)
                        if (o != tile && o != from && o.Segment >= 0 && CellX(o) == cx && CellY(o) == cy) { free = false; break; }
                if (!free) continue;
                Place(tile, cx, cy, d, from.Height);
                return;
            }
            Place(tile, fx + DX[fwd], fy + DY[fwd], fwd, from.Height);
        }

        // ---- pool picks and graph queries -----------------------------------------------------------------------------

        /// <summary>Weighted pick from a tile pool (optionally re-weighted by a segment theme); "once" tiles at most once (usedOnce).</summary>
        public static string PickPoolTile(ContentDb content, string poolId, Rng rng, HashSet<string> usedOnce, SegmentTheme theme = null, ActiveRun run = null)
        {
            if (poolId == null || !content.TilePools.TryGetValue(poolId, out var pool) || pool.Count == 0) return "empty";
            var weights = new double[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                var def = content.BoardTiles.TryGetValue(pool[i].Id, out var d) ? d : null;
                bool once = def != null && def.Once;
                weights[i] = once && usedOnce != null && usedOnce.Contains(pool[i].Id) ? 0 : pool[i].Weight * (theme != null && def != null ? theme.Weight(def) : 1);
                if (!RunTileLimits.Allowed(content, run, pool[i].Id)) weights[i] = 0; // per-run limits (TileDef.MaxPerRun)
            }
            int idx = rng.PickWeighted(weights);
            if (idx < 0) return "empty";
            string id = pool[idx].Id;
            RunTileLimits.Placed(content, run, id);
            if (usedOnce != null && content.BoardTiles.TryGetValue(id, out var def2) && def2.Once) usedOnce.Add(id);
            return id;
        }

        /// <summary>Tiles reachable from a tile (invariants / client previews).</summary>
        public static HashSet<int> Reachable(List<RunTile> tiles, int from)
        {
            var seen = new HashSet<int> { from };
            var stack = new Stack<int>();
            stack.Push(from);
            while (stack.Count > 0)
            {
                int id = stack.Pop();
                foreach (var n in tiles[id].Next)
                    if (seen.Add(n)) stack.Push(n);
            }
            return seen;
        }

        /// <summary>Tiles reachable within `steps` steps ahead of `from` (branch preview, campfire light, boss actions).</summary>
        public static List<int> Ahead(List<RunTile> tiles, int from, int steps)
        {
            var result = new List<int>();
            var frontier = new List<int> { from };
            var seen = new HashSet<int> { from };
            for (int s = 0; s < steps; s++)
            {
                var next = new List<int>();
                foreach (var id in frontier)
                    foreach (var n in tiles[id].Next)
                        if (seen.Add(n)) { next.Add(n); result.Add(n); }
                frontier = next;
            }
            return result;
        }

        /// <summary>Fewest steps from <paramref name="from"/> to the open end (int.MaxValue if unreachable).</summary>
        public static int StepsToEnd(List<RunTile> tiles, int from, int end)
        {
            if (from == end) return 0;
            var dist = new Dictionary<int, int> { { from, 0 } };
            var q = new Queue<int>();
            q.Enqueue(from);
            while (q.Count > 0)
            {
                int id = q.Dequeue();
                foreach (var n in tiles[id].Next)
                {
                    if (dist.ContainsKey(n)) continue;
                    dist[n] = dist[id] + 1;
                    if (n == end) return dist[n];
                    q.Enqueue(n);
                }
            }
            return int.MaxValue;
        }

        public static RunTile Add(List<RunTile> tiles, string tileId, int x, int y)
        {
            var t = new RunTile { Id = tiles.Count, TileId = tileId, X = x, Y = y, Fixed = tileId != null };
            tiles.Add(t);
            return t;
        }

        private static List<RunTile> Chain(List<RunTile> tiles, RunTile from, int length, int x, int y, int segment, List<RunTile> all)
        {
            var arm = new List<RunTile>();
            RunTile cur = from;
            for (int i = 0; i < length; i++)
            {
                var t = Add(tiles, null, x + i, y);
                t.Segment = segment;
                all.Add(t);
                cur.Next.Add(t.Id);
                arm.Add(t);
                cur = t;
            }
            return arm;
        }
    }
}
