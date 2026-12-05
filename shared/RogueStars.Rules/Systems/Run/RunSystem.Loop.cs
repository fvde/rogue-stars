using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    /// <summary>
    /// The Loop (docs/design/looping-path-and-dark-side.md §2): a key-gated, push-your-luck dive round the whole planet. One
    /// Loop Key starts it on the highest main level the player has beaten. The Loop is fixed paths walked one after another
    /// (owner 2026-12-05: "individual stretches running in a row, stitched together with added rewards"): each stretch is an
    /// ordinary fixed path set up like any level's board (SetupBoard) — the rest of the game never knows it is in a Loop. The
    /// stretches are the halves of a ring laid once round the planet (ActiveRun.LoopRing), so they meet: each starts where the
    /// last one's arena stood. After each boss the player pushes deeper (the next stretch: enemies ×RunTuning.LoopEnemyGrowth
    /// more, compounding; the worm keeps HP, skills, level and coins) or returns home with everything collected. Each stretch s
    /// pays ×(1 + LoopRewardStep · s) on the original values; nothing is banked at a boss — a loss loses it all. After
    /// LoopMaxPushes pushes the Loop dissolves: only the way home is left. A Loop never counts as a level clear.
    /// </summary>
    public static partial class RunSystem
    {
        /// <summary>The level a Loop starts on: the highest main level beaten (its enemy scaling is stretch 1's; level 1 before any).</summary>
        public static string LoopLevelId(GameState s, ContentDb c) => c.MainLevelId(Math.Max(1, (int)s.Counter(Requirements.MainLevelCounter)));

        /// <summary>The reward multiplier of stretch <paramref name="stretch"/> (1-based): 1 + LoopRewardStep · stretch (×1.5, ×2, ×2.5, …).</summary>
        public static double LoopRewardMult(ContentDb c, int stretch) => 1 + c.RunTuning.LoopRewardStep * Math.Max(1, stretch);

        /// <summary>The enemy multiplier after <paramref name="pushes"/> pushes: LoopEnemyGrowth ^ pushes (1, 1.5, 2.25, 3.4, …).</summary>
        public static double LoopEnemyMult(ContentDb c, int pushes) => CombatMath.PowInt(c.RunTuning.LoopEnemyGrowth, Math.Max(0, pushes));

        /// <summary>The run's biome: the Loop's own (chosen at random when it starts), else its level's.</summary>
        public static string RunBiome(ContentDb c, ActiveRun run) => run?.RunBiome ?? Level(c, run)?.Biome;

        /// <summary>A Loop's biome, one of the playable biomes at random (design §2.2).</summary>
        private static void PickLoopBiome(ContentDb c, ActiveRun run)
        {
            var ready = c.Campaign.Biomes.FindAll(b => b.Ready);
            if (ready.Count > 0) run.RunBiome = ready[run.Rng.Fork("loop_biome").Range(0, ready.Count)].Id;
        }

        /// <summary>The stretch the worm walks (1-based).</summary>
        public static int LoopStretch(ActiveRun run) => run.LoopPushes + 1;

        /// <summary>The half of the ring (ActiveRun.LoopRing) the stretch being walked lies on.</summary>
        public static int LoopHalfWalked(ActiveRun run) => run.LoopRing == null || run.LoopRing.Count == 0 ? 0 : (LoopStretch(run) - 1) % run.LoopRing.Count;

        /// <summary>Whether another push is offered after this boss (no: the Loop dissolves after LoopMaxPushes).</summary>
        public static bool LoopCanPush(ContentDb c, ActiveRun run) =>
            run != null && run.Mode == RunMode.Loop && run.Phase == RunPhase.LoopChoice && run.LoopPushes < c.RunTuning.LoopMaxPushes;

        /// <summary>
        /// A Loop boss is beaten: this stretch's rewards are banked into the pending loot (still lost on a loss) — the loot found on
        /// the stretch and the level's completion rewards and rolls, ×the stretch's multiplier (currencies but Diamonds); the
        /// level's rare drops and an Awaken Core (RunTuning.LoopAwakenCorePct) at chances ×the multiplier. Then the choice.
        /// </summary>
        private static void LoopBossBeaten(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            var level = Level(c, run);
            int stretch = LoopStretch(run);
            double mult = LoopRewardMult(c, stretch);
            for (int i = 0; i < level.CompletionRewards.Count; i++)
            {
                var r = level.CompletionRewards[i];
                run.PendingLoot.Add(new Reward(r.Kind, r.Id, r.Amount, r.Rarity));
            }
            for (int i = 0; i < level.CompletionLootRolls; i++) RollLoot(c, run, false);
            for (int i = Math.Max(0, run.LoopStretchLoot); i < run.PendingLoot.Count; i++)
            {
                var r = run.PendingLoot[i];
                if (r.Kind == RewardKinds.Currency && r.Id != Currencies.Diamonds) r.Amount = NiceAmount(r.Amount * mult);
            }
            foreach (var d in level.RareDrops)
                if (d.Reward != null && run.Rng.NextDouble() * 100 < d.ChancePct * mult)
                    run.PendingRare.Add(new Reward(d.Reward.Kind, d.Reward.Id, d.Reward.Amount, d.Reward.Rarity));
            if (run.Rng.NextDouble() * 100 < c.RunTuning.LoopAwakenCorePct * mult)
                run.PendingRare.Add(Reward.Cur(ProgressionCurrencies.PartAwakenCores, 1));
            run.LoopBossesBeaten++;
            run.LoopStretchLoot = run.PendingLoot.Count;
            ctx.State.Count("loop_bosses_beaten");
            ProgressionUtil.CountMax(ctx.State, "loop_depth_max", run.LoopBossesBeaten);
            run.Phase = RunPhase.LoopChoice;
            ctx.Emit("loop_boss_beaten", stretch.ToString(), run.LoopPushes.ToString());
        }

        /// <summary>
        /// Push deeper: the next stretch, set up like any board (SetupBoard); it starts where the worm stands (the arena it just
        /// won). Enemies ×LoopEnemyGrowth once more; HP, skills, level and coins carry on.
        /// </summary>
        private static void LoopPush(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            Require(run.Mode == RunMode.Loop && run.Phase == RunPhase.LoopChoice, "not at a Loop boss");
            Require(run.LoopPushes < c.RunTuning.LoopMaxPushes, "the Loop dissolves: only the way home is left");
            run.LoopPushes++;
            var level = Level(c, run);
            SetupBoard(c, run, level, LoopStretchBoard(c, run, level, LoopStretch(run)), BoardShape.Fixed);
            run.ThreatScale = LoopEnemyMult(c, run.LoopPushes);
            run.LoopStretchLoot = run.PendingLoot.Count;
            ctx.State.Count("loop_pushes");
            ProgressionUtil.CountMax(ctx.State, "loop_pushes_max", run.LoopPushes);
            ctx.Emit("loop_push", LoopStretch(run).ToString());
            Continue(ctx, run);
        }

        /// <summary>The Loop starts: its ring laid round the planet (RunBoard.GenerateLoopRing), stretch 1 its first half.</summary>
        private static RunBoard.Board LoopFirstStretch(ContentDb c, ActiveRun run, LevelDef level)
        {
            var halves = RunBoard.GenerateLoopRing(c, level, run.BoardRng, run, c.RunTuning.LoopingStretches, out _);
            run.LoopRing = new List<LoopHalf>();
            foreach (var h in halves) run.LoopRing.Add(new LoopHalf { Tiles = h.Tiles, EndTile = h.EndTile, Segments = h.Segments, SetPieces = h.SetPieces });
            return LoopStretchBoard(c, run, level, 1);
        }

        /// <summary>
        /// Stretch <paramref name="stretch"/>'s board: a copy of its half of the ring, a whole lap on for every time round (the
        /// planet's spot is the same: the path goes on round it); its plain tiles are drawn again from the level's pool after
        /// the first time round (fixed ones — lairs, shops, the arena — stand where they stood).
        /// </summary>
        private static RunBoard.Board LoopStretchBoard(ContentDb c, ActiveRun run, LevelDef level, int stretch)
        {
            int n = run.LoopRing.Count, half = (stretch - 1) % n, laps = (stretch - 1) / n; // (LoopHalfWalked)
            var h = run.LoopRing[half];
            double lap = c.RunTuning.LoopingLapClimb;
            int shift = RunBoard.SeamShift(lap, h.Tiles.Count > 0 && h.Tiles[0].Look == 0);
            double dx = laps * (lap + shift) / 2, dy = laps * (lap - shift) / 2;
            var board = new RunBoard.Board { EndTile = h.EndTile, Segments = h.Segments };
            var usedOnce = new HashSet<string>();
            foreach (var x in h.Tiles)
            {
                var t = x.Copy();
                t.PosX += dx; t.PosY += dy;
                if (laps > 0 && !t.Fixed && t.Id != 0 && t.Id != h.EndTile)
                    t.TileId = RunBoard.PickPoolTile(c, level.TilePoolId, run.BoardRng, usedOnce, null, run);
                board.Tiles.Add(t);
            }
            foreach (var p in h.SetPieces)
                board.SetPieces.Add(new RunSetPiece { X = p.X + (int)Math.Round(dx), Y = p.Y + (int)Math.Round(dy), W = p.W, H = p.H, Height = p.Height, Segment = p.Segment, Shape = p.Shape });
            return board;
        }
    }
}
