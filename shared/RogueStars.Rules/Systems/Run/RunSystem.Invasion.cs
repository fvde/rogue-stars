using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    public sealed partial class ActiveRun
    {
        /// <summary>Invasions v2: the invader (InvasionDef id), its calendar occurrence, the tier (ContentDb.InvasionRuns.Tiers).</summary>
        public string InvasionId, InvasionOccurrence;
        public int InvasionTier;
        /// <summary>Where the attempt is: battle × 10 + stage (0 event, 1 picks, 2 battle, 3 flee or fight on).</summary>
        public int InvasionStep;
        /// <summary>Score of the battles won so far (× the tier); counted for the player and the guild when the attempt ends alive.</summary>
        public long InvasionScore;
        public int InvasionBattlesWon;
    }

    /// <summary>
    /// Invasions v2 (docs/design/invasions.md): an attempt is a run in RunMode.Invasion on a fixed path of steps instead of the dice
    /// board: picks, a battle, loot, Flee (RunBurrowCashOut) or Fight on (RunBurrowDescend), a choice event, … up to the boss. Enemies
    /// scale like the highest main level beaten (the run's level) × the tier's strength. A loss ends it with nothing; no revive.
    /// </summary>
    public static partial class RunSystem
    {
        public const string InvasionScoreCounter = "invasion_score_total";

        /// <summary>The main level an invasion attempt scales to: the highest beaten (at least level 1).</summary>
        public static string InvasionLevelId(GameState s, ContentDb c) => c.MainLevelId(Math.Max(1, (int)s.Counter(Requirements.MainLevelCounter)));

        public static bool InvasionTierUnlocked(GameState s, ContentDb c, int tier)
        {
            var t = c.InvasionTier(tier);
            return t != null && s.Counter(Requirements.MainLevelCounter) >= t.UnlockLevel;
        }

        /// <summary>The running invasion occurrence of <paramref name="invasionId"/> (calendar or server-pushed), or null.</summary>
        public static ActiveLiveEvent ActiveInvasion(GameState s, ContentDb c, long now, string invasionId)
        {
            foreach (var ev in LiveOpsSystem.ActiveEvents(s, c, now))
                if (ev.Kind == LiveOpsKind.Invasion && (invasionId == null || ev.RefId == invasionId)) return ev;
            return null;
        }

        private static void InvasionContinue(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            var tune = c.InvasionRuns;
            for (int guard = 0; guard < 64; guard++)
            {
                if (ctx.State.Run.Active != run || run.Phase != RunPhase.AwaitRoll) return;
                if (run.PendingMythicDrafts > 0) { OpenMythicDraft(ctx, run); continue; }
                if (run.PendingRarityDrafts.Count > 0) { OpenRarityDraft(ctx, run); continue; }
                if (run.PendingDrafts > 0) { OpenDraft(ctx, run); continue; }
                int battle = run.InvasionStep / 10, stage = run.InvasionStep % 10;
                if (battle > 2) { Finish(ctx, run, true); return; }
                switch (stage)
                {
                    case 0: // the choice event between battles (borrowed from the run's event pool)
                        run.InvasionStep++;
                        if (battle == 0) continue;
                        var evId = PickRandomEvent(c, run);
                        if (evId == null) continue;
                        OpenEvent(ctx, run, evId, run.Tiles[run.Position]);
                        continue; // an event opens Phase.Event (the loop returns); one without options resolves at once
                    case 1:
                        run.InvasionStep++;
                        for (int i = 0; i < tune.CommonPicks[battle]; i++) run.PendingRarityDrafts.Add((int)Rarity.Common);
                        for (int i = 0; i < tune.LegendaryPicks[battle]; i++) run.PendingRarityDrafts.Add((int)Rarity.Legendary);
                        for (int i = 0; i < tune.MythicPicks[battle]; i++) run.PendingRarityDrafts.Add((int)Rarity.Mythic);
                        continue;
                    case 2:
                        run.InvasionStep++;
                        if (!InvasionBattle(ctx, run, battle)) return; // lost: Defeated (give up only)
                        if (battle == 2) { Finish(ctx, run, true); return; }
                        continue;
                    default: // 3: flee or fight on
                        run.InvasionStep = (battle + 1) * 10;
                        run.Phase = RunPhase.BurrowChoice;
                        ctx.Emit("invasion_choice", (battle + 1).ToString(), run.InvasionScore.ToString());
                        return;
                }
            }
        }

        /// <summary>Battle 0 (regular enemies), 1 (the level's miniboss), 2 (the invader's boss): true when won (loot and score added).</summary>
        private static bool InvasionBattle(CommandContext ctx, ActiveRun run, int battle)
        {
            var c = ctx.Content;
            var tune = c.InvasionRuns;
            var tier = c.InvasionTier(run.InvasionTier) ?? tune.Tiers[0];
            var level = Level(c, run);
            var mods = level.Modifiers;
            double scale = c.ThreatMultiplier(run.Threat);
            double pct = (tier.Strength - 1) * 100; // the tier's strength on ATK and HP
            var enemies = new List<CombatantSpec>();
            string kind;
            switch (battle)
            {
                case 0:
                    kind = "enemy";
                    for (int i = 0; i < tune.Battle1Enemies; i++)
                        enemies.Add(BattleSimulator.BuildEnemy(c, level.EnemyPool[run.Rng.Range(0, level.EnemyPool.Count)], scale,
                            pct + mods.EnemyAtkPct, pct + mods.EnemyHpPct, mods.EnemyDefPct));
                    break;
                case 1:
                {
                    kind = "elite"; // a miniboss battle that queues no Mythic pick of its own (the invasion's picks are fixed)
                    double b = pct + c.RunTuning.MinibossBonusPct;
                    enemies.Add(BattleSimulator.BuildEnemy(c, NextMiniboss(level, run), scale, b + mods.EnemyAtkPct, b + mods.EnemyHpPct, mods.EnemyDefPct));
                    break;
                }
                default:
                {
                    kind = "boss";
                    var inv = c.Invasion(run.InvasionId);
                    string bossId = inv != null && c.Enemies.ContainsKey(inv.BossId ?? "") ? inv.BossId : Boss(c, run)?.EnemyId;
                    double b = pct + c.RunTuning.BossBuildPct;
                    enemies.Add(BattleSimulator.BuildEnemy(c, bossId, scale, b + mods.EnemyAtkPct, b + mods.EnemyHpPct, mods.EnemyDefPct));
                    break;
                }
            }
            ctx.Emit("invasion_battle", (battle + 1).ToString(), kind);
            if (!Fight(ctx, run, enemies, kind, 0, 0, null)) return false; // no XP, no run coins: the picks are fixed, there is no shop
            run.InvasionBattlesWon++;
            run.InvasionScore += (long)tune.BattleScore[battle] * tier.RewardMult;
            int before = run.PendingLoot.Count;
            for (int i = 0; i < tune.BattleLootRolls[battle]; i++) RollLoot(c, run, false);
            for (int i = before; i < run.PendingLoot.Count; i++)
            {
                var r = run.PendingLoot[i];
                if (r.Kind == RewardKinds.Currency) run.PendingLoot[i] = new Reward(r.Kind, r.Id, r.Amount * tier.RewardMult, r.Rarity);
            }
            ctx.Emit("invasion_battle_won", (battle + 1).ToString(), run.InvasionScore.ToString());
            return true;
        }

        /// <summary>An attempt that ends alive (fled or the boss beaten): its score counts for the player and the guild (the server listens).</summary>
        private static void InvasionScored(CommandContext ctx, ActiveRun run)
        {
            if (run.InvasionScore <= 0) return;
            ctx.State.Count(InvasionScoreCounter, run.InvasionScore);
            ctx.Emit("invasion_score", run.InvasionId ?? "", run.InvasionOccurrence ?? "", run.InvasionScore.ToString(), run.InvasionTier.ToString(), run.InvasionBattlesWon.ToString());
        }
    }
}
