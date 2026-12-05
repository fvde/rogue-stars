using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    /// <summary>
    /// Board generation (GDD §3.1; docs/design/looping-path-and-dark-side.md §1): three shapes, each laid whole when the run
    /// starts. Fixed: a path from the start to the boss's arena (<see cref="GenerateShaped"/>). Circular: a lap round the boss's
    /// platform; the boss comes when its bar is full. Looping: The Loop's ring round the whole planet (<see cref="GenerateLooping"/>).
    /// Tiles sit on the iso grid (<see cref="RunTile.PosX"/> / <see cref="RunTile.PosY"/>), the level's fixed specials on the
    /// trunk, platforms get their exact room (<see cref="MakeRoom"/>), the pool fills the rest. Deterministic for a given Rng.
    /// </summary>
    public static class RunBoard
    {
        public sealed class Board
        {
            public List<RunTile> Tiles = new List<RunTile>();
            /// <summary>The default path (trunk and every fork's first arm).</summary>
            public List<int> MainPath = new List<int>();
            /// <summary>The path's end: a Fixed path's arena; a Circular lap's last tile before the campsite.</summary>
            public int EndTile;
            public int Segments;
            /// <summary>A fixed path's arena found its exact room (MakeRoom); else the board is laid again.</summary>
            public bool ArenaClear = true;
            /// <summary>A fixed path's start found its room (MakeRoom moves it back); else the board is laid again.</summary>
            public bool StartClear = true;
            /// <summary>Set-piece slots the layout left free inside loops and hairpins (grid cells no tile ever takes).</summary>
            public List<RunSetPiece> SetPieces = new List<RunSetPiece>();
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
            if (level == null || string.IsNullOrEmpty(level.Id) || level.BossId == null) return BoardShape.Fixed;
            var portal = c.Portal(level.PortalId);
            if (portal == null || portal.Kind != PortalKind.Main) return BoardShape.Fixed;
            return ((LevelHash(level.Id) >> 16) & 0xFFFF) / 65536.0 < c.RunTuning.LoopLevelShare ? BoardShape.Circular : BoardShape.Fixed;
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
            if (shape == BoardShape.Circular) return t.LoopTilesPerDie * dice;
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
        public static bool IsPath(BoardShape s) => s == BoardShape.Fixed;

        /// <summary>
        /// A Looping path (The Loop, docs/design/looping-path-and-dark-side.md; owner 2026-12-05: the planet stays exactly the
        /// size of a normal level, the path winds round it): one closed wavy ring of RunTuning.LoopingLapClimb climb units (the
        /// circumference a two-dice Fixed path's planet has), in two Fixed halves of a normal length each, merged into one board
        /// (the ring's geometry; its seam is checked on it). Half 1 runs from the start to the far side's arena, half 2 from
        /// there round onto the start. Each half is dressed like any Fixed path (splits, lairs, shops, the arena's room). The
        /// game walks the halves one at a time (<see cref="GenerateLoopRing"/>, RunSystem.Loop.cs). EndTile = half 1's arena.
        /// </summary>
        public static Board GenerateLooping(ContentDb content, LevelDef level, Rng rng, ActiveRun run, int stretches = 2)
        {
            GenerateLoopRing(content, level, rng, run, stretches, out var ring);
            return ring;
        }

        /// <summary>
        /// The Loop's ring as its halves (RunSystem.Loop.cs walks them one after another): each an ordinary fixed path's board
        /// with its own tile ids, from its start (where the previous half's arena stands) to its arena (where the next half
        /// starts). <paramref name="ring"/>: the whole ring merged (<see cref="GenerateLooping"/>; its seam is checked on it).
        /// </summary>
        public static List<Board> GenerateLoopRing(ContentDb content, LevelDef level, Rng rng, ActiveRun run, int stretches, out Board ring)
        {
            // the seam (where the lap closes onto the start) is clear, else the ring is laid again (a few tries)
            bool questPlaced = run?.Quest?.Placed ?? false; int questTile = run?.Quest?.Tile ?? -1;
            Board b = null;
            List<Board> halves = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (run?.Quest != null) { run.Quest.Placed = questPlaced; run.Quest.Tile = questTile; }
                halves = new List<Board>();
                b = GenerateLoopingOnce(content, level, rng, run, stretches, halves);
                if (SeamClear(b, content.RunTuning.LoopingLapClimb, LevelLook(content.RunTuning, level) == 0)) break;
            }
            ring = b;
            return halves;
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

        private static Board GenerateLoopingOnce(ContentDb content, LevelDef level, Rng rng, ActiveRun run, int stretches, List<Board> halves)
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
                // the half as laid (a fixed path of its own), before it is merged into the ring
                var half = new Board { EndTile = b.EndTile, Segments = b.Segments, SetPieces = new List<RunSetPiece>(b.SetPieces) };
                foreach (var x in b.Tiles) half.Tiles.Add(x.Copy());
                halves.Add(half);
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
            bool loop = shape == BoardShape.Circular;
            int want = loop ? (level.ClockMinibosses ? MinibossSlots : 0)
                : level.FixedTiles.Exists(f => f.TileId == "miniboss") ? content.RunTuning.MinibossesPerRun : 0;
            int Got(Board x) { int k = 0; foreach (var t in x.Tiles) if (loop ? t.MinibossSlot : t.TileId == "miniboss") k++; return k; }
            bool questPlaced = run?.Quest?.Placed ?? false; int questTile = run?.Quest?.Tile ?? -1;
            // a discarded attempt's limited tiles (mini-games) were never placed: each attempt counts from the same start
            var placedBefore = run != null ? new Dictionary<string, int>(run.TilesPlaced) : null;
            Dictionary<string, int> bestPlaced = null;
            Board best = null; bool bestQuest = false; int bestTile = -1;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (run?.Quest != null) { run.Quest.Placed = questPlaced; run.Quest.Tile = questTile; }
                if (run != null) { run.TilesPlaced.Clear(); foreach (var kv in placedBefore) run.TilesPlaced[kv.Key] = kv.Value; }
                var b = GenerateShapedOnce(content, level, rng, run, shape, attempt / 2); // later tries: fewer splits, more trunk
                // a loop's middle holds the boss's platform (owner 2026-12-03: a narrow loop shrank it to one tile)
                bool Roomy(Board x) => !loop || LoopPlatformRoom(x.Tiles) >= MinLoopPlatformRoom;
                int Score(Board x) => Got(x) * 4 + (Roomy(x) ? 2 : 0) + (x.ArenaClear ? 1 : 0) + (x.StartClear ? 1 : 0);
                // equal scores: the lairs nearer their even marks win (owner 2026-12-05: spread reasonably equal)
                if (best == null || Score(b) > Score(best) || Score(b) == Score(best) && !loop && Spread(b) < Spread(best))
                {
                    best = b; bestQuest = run?.Quest?.Placed ?? false; bestTile = run?.Quest?.Tile ?? -1;
                    bestPlaced = run != null ? new Dictionary<string, int>(run.TilesPlaced) : null;
                }
                // a fixed path whose lairs stray from their marks gets one more try with as many splits (attempt 1 keeps them)
                if (Got(best) >= want && best.ArenaClear && best.StartClear && Roomy(best) && (loop || attempt >= 1 || Spread(best) <= 0.12)) break;
            }
            if (run?.Quest != null) { run.Quest.Placed = bestQuest; run.Quest.Tile = bestTile; }
            if (run != null && bestPlaced != null) { run.TilesPlaced.Clear(); foreach (var kv in bestPlaced) run.TilesPlaced[kv.Key] = kv.Value; }
            return best;
        }

        private static Board GenerateShapedOnce(ContentDb content, LevelDef level, Rng rng, ActiveRun run, BoardShape shape, int fewerForks,
            Func<int, int, RunTrack.Track> preset = null)
        {
            var t = content.RunTuning;
            int look = LevelLook(t, level);
            bool loop = shape == BoardShape.Circular;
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
                // a limited tile (a mini-game) that gives way is no longer placed
                if (run != null && nb.TileId != null && run.TilesPlaced.TryGetValue(nb.TileId, out int placed) && placed > 0) run.TilesPlaced[nb.TileId] = placed - 1;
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

        // ---- iso grid layout ------------------------------------------------------------------------------------------

        /// <summary>Grid headings: index 0 +Y, 1 +X, 2 −Y, 3 −X (RunTile.Dir 0 / 90 / 180 / −90 degrees).</summary>
        private static readonly int[] DX = { 0, 1, 0, -1 };
        private static readonly int[] DY = { 1, 0, -1, 0 };
        private static readonly double[] DirDeg = { 0, 90, 180, -90 };

        /// <summary>The cell a tile sits on (grid layout: PosX / PosY are whole numbers).</summary>
        public static int CellX(RunTile t) => (int)Math.Round(t.PosX);
        public static int CellY(RunTile t) => (int)Math.Round(t.PosY);

        /// <summary>Grid heading index of a tile's Dir (0 +Y, 1 +X, 2 −Y, 3 −X).</summary>
        public static int Heading(RunTile t) =>
            Math.Abs(t.Dir - 90) < 1 ? 1 : Math.Abs(Math.Abs(t.Dir) - 180) < 1 ? 2 : Math.Abs(t.Dir + 90) < 1 ? 3 : 0;

        /// <summary>Plan entries of straight runs carry this flag: a jump may replace the step.</summary>
        private const int JumpFlag = 8;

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

        public static RunTile Add(List<RunTile> tiles, string tileId, int x, int y)
        {
            var t = new RunTile { Id = tiles.Count, TileId = tileId, X = x, Y = y, Fixed = tileId != null };
            tiles.Add(t);
            return t;
        }

    }
}
