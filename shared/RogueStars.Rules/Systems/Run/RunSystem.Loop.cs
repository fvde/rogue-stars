using System;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    /// <summary>
    /// The Loop (docs/design/looping-path-and-dark-side.md §2): a key-gated, push-your-luck dive round the whole planet. One
    /// Loop Key starts it on the highest main level the player has beaten, on the Looping ring (RunBoard.GenerateLooping: two
    /// boss paths a lap, the second boss on the start tile). After each boss the player pushes deeper (the next stretch: enemies
    /// ×RunTuning.LoopEnemyGrowth more, compounding; the worm keeps HP, skills, level and coins) or returns home with everything
    /// collected. Each stretch s pays ×(1 + LoopRewardStep · s) on the original values; nothing is banked at a boss — a loss
    /// loses it all. After LoopMaxPushes pushes the Loop dissolves: only the way home is left. A Loop never counts as a level
    /// clear (no main-level progress).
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
        /// Push deeper: the next stretch starts where the worm stands (the arena it just won). Its boss waits at the ring's other
        /// arena; enemies ×LoopEnemyGrowth once more; the path ahead is fresh again (fights, pickups, lairs and shops; plain
        /// tiles re-drawn from the level's pool) and the stretch's rolls start over. HP, skills, level and coins carry on.
        /// </summary>
        private static void LoopPush(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            Require(run.Mode == RunMode.Loop && run.Phase == RunPhase.LoopChoice, "not at a Loop boss");
            Require(run.LoopPushes < c.RunTuning.LoopMaxPushes, "the Loop dissolves: only the way home is left");
            run.LoopPushes++;
            run.ThreatScale = LoopEnemyMult(c, run.LoopPushes);
            run.BossFought = false;
            run.BossTile = run.BossTile == run.BoardEnd ? 0 : run.BoardEnd; // the ring's two arenas in turn: the far side, the start
            run.Rolls = 0;
            run.Awakening = 0;
            run.EncounterKind = null;
            run.StepsLeft = 0;
            run.ChosenNext = -1;
            run.BranchOptions.Clear();
            run.LoopStretchLoot = run.PendingLoot.Count;
            FreshLoopStretch(c, run);
            run.Trail.Clear();
            run.Trail.Add(run.Position);
            ctx.State.Count("loop_pushes");
            ProgressionUtil.CountMax(ctx.State, "loop_pushes_max", run.LoopPushes);
            ctx.Emit("loop_push", LoopStretch(run).ToString());
            run.Phase = RunPhase.AwaitRoll;
            Continue(ctx, run);
        }

        /// <summary>Every resolved tile but the worm's is fresh again: fixed ones (lairs, shops, arenas) reopen, the rest re-drawn.</summary>
        private static void FreshLoopStretch(ContentDb c, ActiveRun run)
        {
            var level = Level(c, run);
            var usedOnce = new System.Collections.Generic.HashSet<string>();
            foreach (var t in run.Tiles)
                if (!t.Cleared && t.TileId != null && c.BoardTiles.TryGetValue(t.TileId, out var d) && d.Once) usedOnce.Add(t.TileId);
            foreach (var t in run.Tiles)
            {
                if (t.Id == run.Position || !t.Cleared && t.TimesResolved == 0) continue;
                if (!t.Fixed && t.Id != 0) t.TileId = RunBoard.PickPoolTile(c, level.TilePoolId, run.BoardRng, usedOnce, null, run);
                t.Cleared = false;
                t.TimesResolved = 0;
                t.BonusPct = 0;
            }
        }
    }
}
