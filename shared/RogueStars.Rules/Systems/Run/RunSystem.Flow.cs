using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    // Movement, tiles, battles, events, shops, awakening, completion.
    public static partial class RunSystem
    {
        /// <summary>
        /// The level before this one: main levels follow one linear sequence (level n − 1, each its own portal), other
        /// portals their own levels (endless portals included); null for the first.
        /// </summary>
        private static string PrevLevelId(ContentDb c, PortalDef portal, LevelDef level)
        {
            if (portal.Kind == PortalKind.Main) return level.Number <= 1 ? null : c.MainLevelId(level.Number - 1);
            if (level.Index <= 1) return null;
            return c.PortalLevel(portal, level.Index - 1)?.Id;
        }

        private static LevelDef Level(ContentDb c, ActiveRun run) => c.RunLevel(run.LevelId);

        private static BossDef Boss(ContentDb c, ActiveRun run) =>
            run.BossId != null && c.RunBosses.TryGetValue(run.BossId, out var b) ? b : null;

        private static TileDef TileDefOf(ContentDb c, RunTile t) =>
            c.BoardTiles.TryGetValue(t.TileId, out var d) ? d : c.BoardTiles["empty"];

        // ---- movement -------------------------------------------------------------------------

        /// <summary>Advance the run until it needs a player decision (roll, branch, event, draft, shop, defeat...).</summary>
        private static void Continue(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            if (run.Mode == RunMode.Invasion) { InvasionContinue(ctx, run); return; }
            for (int guard = 0; guard < c.RunTuning.MaxStepsGuard; guard++)
            {
                if (ctx.State.Run.Active != run || run.Phase != RunPhase.AwaitRoll) return;
                SyncBoss(c, run);
                if (run.PendingMythicDrafts > 0) { OpenMythicDraft(ctx, run); continue; }
                if (run.PendingRarityDrafts.Count > 0) { OpenRarityDraft(ctx, run); continue; }
                if (run.PendingDrafts > 0) { OpenDraft(ctx, run); continue; }
                if (run.StepsLeft > 0)
                {
                    var tile = run.Tiles[run.Position];
                    if (tile.Next.Count == 0) EnsureBoardAhead(c, run, run.StepsLeft);
                    if (tile.Next.Count == 0) { run.StepsLeft = 0; continue; }
                    int next;
                    if (tile.Next.Count > 1)
                    {
                        // both ways end the move on the same tile (the roll walks past the join): no choice, the worm takes
                        // the default arm (playtest 0.1.325)
                        if (run.ChosenNext < 0 && SameLanding(c, run, tile)) run.ChosenNext = tile.Next[0];
                        if (run.ChosenNext < 0)
                        {
                            run.Phase = RunPhase.ChooseBranch;
                            run.BranchOptions.Clear();
                            run.BranchOptions.AddRange(tile.Next);
                            return;
                        }
                        next = run.ChosenNext;
                        run.ChosenNext = -1;
                    }
                    else next = tile.Next[0];
                    run.Position = next;
                    run.Trail.Add(next);
                    run.StepsLeft--;
                    if (run.Shape == BoardShape.Loop && next == 0) NewLap(c, run);
                    if (next == run.BossTile && BossWaits(c, run))
                    {
                        // reaching the boss (the move ends on or passes its tile) starts the fight; the tile's own content is ignored
                        run.StepsLeft = 0;
                        OpenEncounter(ctx, run, "boss");
                        return;
                    }
                    var nt = run.Tiles[next];
                    var def = TileDefOf(c, nt);
                    if (run.StepsLeft > 0)
                    {
                        var passed = Snap.Of(run);
                        PassTile(ctx, run, nt, def);
                        TileOutcome(ctx, run, nt, def, passed, "pass", !def.TriggersOnPass);
                        if (!def.ForceStop) continue;
                        run.StepsLeft = 0;
                    }
                    var landed = Snap.Of(run);
                    int seq = run.OutcomeSeq;
                    LandTile(ctx, run, nt, def);
                    // Every landing shows what it did: a decision tile reports through its decision (or its LastOutcome when it
                    // resolved at once, e.g. a boon kept a bad event away); anything else gets a tile outcome.
                    bool reported = OpensDecision(def) && (run.Phase != RunPhase.AwaitRoll || run.OutcomeSeq != seq);
                    if (!reported) TileOutcome(ctx, run, nt, def, landed, IsFightTile(def) ? "battle" : "tile", false);
                    continue;
                }
                // the move is over (its landing resolved): the boss's pace for this roll fills the bar now
                if (run.AwakenAfterMove)
                {
                    run.AwakenAfterMove = false;
                    var pace = Boss(c, run);
                    if (pace != null) AddAwakening(ctx, run, pace.AwakenPerRoll);
                }
                // Minibosses come with the clock too (RunTuning.MinibossAtMeter): a lieutenant of the boss attacks after the move.
                if (run.PendingAmbushes > 0 && !run.BossFought) { OpenEncounter(ctx, run, "ambush"); return; }
                // The boss comes to the worm after the move once it is fully awake, at the roll limit, or when an awakening
                // effect put its place at (or behind) the worm: it never stays behind or lets the worm slip past it.
                if (!run.BossFought && (run.Rolls >= run.MaxRolls || BossAwake(c, run) || BossDue(c, run))) { OpenEncounter(ctx, run, "boss"); return; }
                return;
            }
        }

        /// <summary>
        /// Where a move of <paramref name="steps"/> steps that enters <paramref name="first"/> ends: the tile it lands on, or a
        /// forced stop it meets on the way (shop, miniboss, arcade). -1 when that is not known yet: another fork comes first, or
        /// the board ends.
        /// </summary>
        public static int LandingVia(ContentDb c, ActiveRun run, int first, int steps)
        {
            int pos = first;
            for (int left = steps - 1; left > 0; left--)
            {
                var t = run.Tiles[pos];
                if (TileDefOf(c, t).ForceStop) return pos;
                if (t.Next.Count != 1) return -1;
                pos = t.Next[0];
            }
            return pos;
        }

        /// <summary>
        /// A fork whose ways all end the current move on the same tile (the split is shorter than the roll and both arms are
        /// equally long): the worm just moves, no choice to make. Pickups passed on the arms differ, but the landing — what the
        /// move is about — is the same, so the default arm is taken.
        /// </summary>
        public static bool SameLanding(ContentDb c, ActiveRun run, RunTile fork)
        {
            if (fork.Next.Count < 2 || run.StepsLeft <= 0) return false; // pure: a way into the unbuilt board is "not known" (a choice)
            int land = LandingVia(c, run, fork.Next[0], run.StepsLeft);
            if (land < 0) return false;
            for (int i = 1; i < fork.Next.Count; i++)
                if (LandingVia(c, run, fork.Next[i], run.StepsLeft) != land) return false;
            return true;
        }

        /// <summary>
        /// The board grows ahead of the worm: segments are appended until the open end is more than
        /// <paramref name="steps"/> + RunTuning.BoardLookAhead steps away (nothing behind the worm ever changes).
        /// </summary>
        private static void EnsureBoardAhead(ContentDb c, ActiveRun run, int steps)
        {
            if (run.Shape != BoardShape.Endless) return; // fixed and loop boards are whole from the start
            var level = Level(c, run);
            int need = steps + c.RunTuning.BoardLookAhead;
            for (int guard = 0; guard < 20 && RunBoard.StepsToEnd(run.Tiles, run.Position, run.BoardEnd) < need; guard++)
            {
                var b = RunBoard.Wrap(run.Tiles, run.BoardEnd, run.BoardSegments, run.SetPieces);
                RunBoard.AppendSegment(c, level, b, run.BoardRng, run);
                run.BoardEnd = b.EndTile;
                run.BoardSegments = b.Segments;
                if (!AccountLootOfferLeft(c, run)) RetireTreasures(c, run);
            }
        }

        /// <summary>
        /// A loop board's new lap (the worm steps onto the campsite): every tile used up on the last lap gets a fresh pool tile
        /// (owner, 2026-11-30), from the board's own stream; the campsite stays.
        /// </summary>
        private static void NewLap(ContentDb c, ActiveRun run)
        {
            run.Laps++;
            run.LapStart = run.Trail.Count - 1;
            var level = Level(c, run);
            var usedOnce = new HashSet<string>();
            foreach (var t in run.Tiles)
                if (!t.Cleared && t.TileId != null && c.BoardTiles.TryGetValue(t.TileId, out var d) && d.Once) usedOnce.Add(t.TileId);
            foreach (var t in run.Tiles)
            {
                if (t.Id == 0) { t.Cleared = false; t.TimesResolved = 0; continue; }
                if (!t.Cleared) continue;
                t.TileId = RunBoard.PickPoolTile(c, level.TilePoolId, run.BoardRng, usedOnce, null, run);
                t.Cleared = false;
                t.Fixed = false;
                t.BonusPct = 0;
                t.TimesResolved = 0;
            }
            if (!AccountLootOfferLeft(c, run)) RetireTreasures(c, run);
        }

        /// <summary>A fight comes after the move (phase Encounter; the next clear step resolves it with its own battle).</summary>
        private static void OpenEncounter(CommandContext ctx, ActiveRun run, string kind)
        {
            run.Phase = RunPhase.Encounter;
            run.EncounterKind = kind;
            if (kind == "boss") run.BossTile = run.Position; // the worm reached the boss, or the boss comes to the worm's tile
            ctx.Emit("run_encounter", kind);
        }

        /// <summary>Resolves the open encounter: the miniboss attacks, or the worm walks into the arena and fights the boss.</summary>
        private static void Encounter(CommandContext ctx, ActiveRun run)
        {
            Require(run.Phase == RunPhase.Encounter, "no encounter");
            string kind = run.EncounterKind;
            run.Phase = RunPhase.AwaitRoll;
            run.EncounterKind = null;
            if (kind == "ambush")
            {
                run.PendingAmbushes = Math.Max(0, run.PendingAmbushes - 1);
                var before = Snap.Of(run);
                StartAmbush(ctx, run);
                if (ctx.State.Run.Active == run)
                {
                    var here = run.Tiles[run.Position];
                    TileOutcome(ctx, run, here, null, before, "battle", false);
                    run.TileOutcomes[run.TileOutcomes.Count - 1].Title = "Miniboss ambush";
                }
            }
            else StartBoss(ctx, run);
            Continue(ctx, run);
        }

        /// <summary>Once the run's account-loot opportunities are used up, chests ahead become supply caches (no chest that does nothing).</summary>
        private static void RetireTreasures(ContentDb c, ActiveRun run)
        {
            foreach (var t in run.Tiles)
                if (!t.Cleared && t.TileId == "treasure" && !run.Trail.Contains(t.Id)) t.TileId = "loot";
        }

        private static void PassTile(CommandContext ctx, ActiveRun run, RunTile tile, TileDef def)
        {
            RunTriggers(ctx, run, TriggerKind.OnTilePass, def);
            if (!def.TriggersOnPass) return;
            ResolvePickup(ctx, run, tile, def);
        }

        private static void ResolvePickup(CommandContext ctx, ActiveRun run, RunTile tile, TileDef def)
        {
            if (def.Category == TileCategory.Pickup)
            {
                AddCoins(run, def.Coins);
                // supply caches pay coins only: run XP comes from combats (2026-12-03)
            }
            Consume(ctx.Content, run, tile, def);
        }

        /// <summary>
        /// A stat tile's signed % (owner 2026-12-04: ±7–13 % ATK / DEF / HP): fixed per tile of the run (a hash of the level, the run's start and
        /// the tile, so the board can show it before the worm lands), negative on a debuff tile; 0 for any other tile.
        /// </summary>
        public static double StatTilePct(ContentDb c, ActiveRun run, RunTile tile, TileDef def)
        {
            if (def == null || tile == null || def.Category != TileCategory.StatBuff && def.Category != TileCategory.StatDebuff) return 0;
            ulong h = 1469598103934665603UL;
            foreach (char ch in (run?.LevelId ?? "") + ":" + run?.StartedMs + ":" + tile.Id) { h ^= ch; h *= 1099511628211UL; }
            int lo = c.RunTuning.StatTileMinPct, hi = c.RunTuning.StatTileMaxPct;
            int pct = lo + (int)(h % (ulong)(hi - lo + 1));
            return def.Category == TileCategory.StatDebuff ? -pct : pct;
        }

        private static bool IsNegative(TileDef def) => def.Valence == TileValence.Negative;

        private static bool IsFightTile(TileDef def) => def.Category == TileCategory.Enemy || def.Category == TileCategory.Elite || def.Category == TileCategory.Miniboss;

        private static bool TrySkipNegative(CommandContext ctx, ActiveRun run)
        {
            if (run.SkipNegativeEvents <= 0) return false;
            run.SkipNegativeEvents--;
            ctx.Emit("run_negative_skipped", run.SkipNegativeEvents.ToString());
            return true;
        }

        private static void LandTile(CommandContext ctx, ActiveRun run, RunTile tile, TileDef def)
        {
            var c = ctx.Content;
            tile.TimesResolved++;
            ctx.Emit("run_land", tile.Id.ToString(), tile.TileId);
            run.PendingStartRage = 0;
            RunTriggers(ctx, run, TriggerKind.OnTileLand, def);
            if (IsNegative(def) && TrySkipNegative(ctx, run)) { Consume(c, run, tile, def); return; }
            switch (def.Category)
            {
                case TileCategory.Enemy:
                case TileCategory.Elite:
                case TileCategory.Miniboss:
                {
                    string kind = def.Category == TileCategory.Enemy ? "enemy" : (def.Category == TileCategory.Elite ? "elite" : "miniboss");
                    var enemies = EnemiesFor(c, run, kind, null, Math.Max(1, def.EnemyLevel), tile.BonusPct);
                    RewardsFor(c, enemies, Math.Max(1, def.EnemyLevel), out int xp, out long coins);
                    if (Fight(ctx, run, enemies, kind, xp, coins, null)) AfterWin(ctx, run, kind, null);
                    break;
                }
                case TileCategory.StatBuff:
                case TileCategory.StatDebuff:
                    run.RunStats.Add(StatMod.Bonus(def.Stat, StatTilePct(c, run, tile, def)));
                    RefreshMaxHp(c, run);
                    Consume(c, run, tile, def);
                    break;
                case TileCategory.Loot:
                    AddLoot(ctx, run, Math.Max(1, (int)def.Value));
                    Consume(c, run, tile, def);
                    break;
                case TileCategory.Treasure:
                case TileCategory.Campfire:
                case TileCategory.Event:
                {
                    string eventId = def.EventId ?? PickRandomEvent(c, run);
                    if (def.EventId == null && eventId != null) run.EventsSeen.Add(eventId); // drawn events never repeat in a run
                    OpenEvent(ctx, run, eventId, tile);
                }
                    break;
                case TileCategory.Shop:
                    OpenShop(ctx, run);
                    break;
                case TileCategory.Minigame:
                    OpenMinigame(ctx, run, tile);
                    break;
                case TileCategory.Quest:
                    OpenQuest(ctx, run, tile);
                    break;
                case TileCategory.Hazard:
                    if (def.Value > 0) DamageWorm(run, def.Value);
                    if (def.Coins > 0) run.Coins = Math.Max(0, run.Coins - def.Coins);
                    if (def.PushBack > 0) run.StepPenaltyNext += def.PushBack; // the path never goes back: the next roll is shorter
                    Consume(c, run, tile, def);
                    break;
                case TileCategory.Pickup:
                    ResolvePickup(ctx, run, tile, def);
                    break;
                case TileCategory.BossTile:
                    AddAwakening(ctx, run, def.MeterDelta);
                    run.BossStatPct += def.BossStatPct;
                    if (def.Coins > 0) GainCoins(run, def.Coins); else run.Coins += def.Coins; // cost (a tribute) or a gain
                    Consume(c, run, tile, def);
                    break;
            }
        }

        /// <summary>
        /// A resolved tile stays what it was and is marked cleared (the path never comes back to it; the client draws it
        /// cleared, so a beaten fight never turns into a new-looking tile under the worm).
        /// </summary>
        private static void Consume(ContentDb c, ActiveRun run, RunTile tile, TileDef def)
        {
            tile.Cleared = true;
            tile.BonusPct = 0;
        }

        // ---- awakening ------------------------------------------------------------------------

        // ---- the boss on the board --------------------------------------------------------------------------------
        // GDD §3.3 (owner playtest 2026-11-28): the boss hovers over a tile ahead of the worm. Its place is the awakening meter
        // read as a distance: the path column the worm is expected to reach when the meter is full,
        //     column = steps per roll × min(MaxRolls, Rolls + (MeterFull − Awakening) / awakening per roll).
        // The per-roll growth keeps that number (one roll more, one roll's worth of meter less), so the boss stands still while
        // the worm walks towards it; every effect that adds or drains awakening or changes its pace moves it forward / back.

        /// <summary>
        /// The meter as the forecasts count it: during a move the roll's pace is already counted (it lands after the move,
        /// <see cref="ActiveRun.AwakenAfterMove"/>), so the boss's place and the rolls left do not jump while the worm walks.
        /// </summary>
        private static double MeterCounted(ContentDb c, ActiveRun run) => run.Awakening + (run.AwakenAfterMove ? AwakeningPerRoll(c, run) : 0);

        /// <summary>Expected steps per roll: 3.5 per die (the level's dice plus permanent extra dice).</summary>
        public static double StepsPerRoll(ActiveRun run) => 3.5 * Math.Max(1, run.Dice + run.ExtraDicePermanent);

        /// <summary>
        /// The path column (RunTile.X) the boss belongs at now (pure): the worm's expected column when the meter is full at the
        /// current pace, at most the roll limit's. −1 without a boss.
        /// </summary>
        public static double BossColumnFor(ContentDb c, ActiveRun run)
        {
            if (Boss(c, run) == null) return -1;
            double per = AwakeningPerRoll(c, run);
            double left = Math.Max(0, MeterFull(c, run) - MeterCounted(c, run));
            double due = per <= 0 ? run.MaxRolls : Math.Min(run.MaxRolls, run.Rolls + left / per);
            return due * StepsPerRoll(run);
        }

        /// <summary>The boss still waits on the board (a boss level, not fought yet).</summary>
        private static bool BossWaits(ContentDb c, ActiveRun run) => !run.BossFought && Boss(c, run) != null;

        /// <summary>An awakening effect put the boss's place at or behind the worm: it comes to the worm after the move.</summary>
        private static bool BossDue(ContentDb c, ActiveRun run) =>
            BossWaits(c, run) && run.BossColumn >= 0 && run.BossColumn <= run.Tiles[run.Position].X;

        /// <summary>
        /// Places the boss (state update, deterministic): when its column (<see cref="BossColumnFor"/>) moved by a whole step
        /// since the last placement, the boss moves to the first tile at or past that column on the worm's way ahead that every
        /// path passes (never a fork arm the worm might not take, never a miniboss lair), at least one step ahead of the worm.
        /// </summary>
        public static void SyncBoss(ContentDb c, ActiveRun run)
        {
            if (!BossWaits(c, run) || run.Phase == RunPhase.Encounter || run.Shape != BoardShape.Endless) return;
            double raw = BossColumnFor(c, run);
            bool ahead = run.BossTile >= 0 && run.BossTile < run.Tiles.Count && !run.Trail.Contains(run.BossTile); // never behind the worm
            if (ahead && run.BossColumn >= 0 && Math.Abs(raw - run.BossColumn) < 1) return;
            int col = (int)Math.Round(raw);
            run.BossColumn = col;
            run.BossTile = BossTileAt(c, run, col);
        }

        /// <summary>The tile the boss stands on for a path column (see <see cref="SyncBoss"/>); grows the board up to it.</summary>
        public static int BossTileAt(ContentDb c, ActiveRun run, int col)
        {
            var level = Level(c, run);
            for (int guard = 0; guard < 20 && level != null && run.BoardEnd >= 0 && run.BoardEnd < run.Tiles.Count && run.Tiles[run.BoardEnd].X <= col + 1; guard++)
            {
                int end = run.BoardEnd;
                var b = RunBoard.Wrap(run.Tiles, run.BoardEnd, run.BoardSegments, run.SetPieces);
                RunBoard.AppendSegment(c, level, b, run.BoardRng, run);
                run.BoardEnd = b.EndTile;
                run.BoardSegments = b.Segments;
                if (!AccountLootOfferLeft(c, run)) RetireTreasures(c, run);
                if (b.EndTile == end) break;
            }
            var joins = new HashSet<int>();
            var into = new HashSet<int>();
            foreach (var t in run.Tiles)
                foreach (var n in t.Next)
                    if (!into.Add(n)) joins.Add(n);
            var cur = run.Tiles[run.Position];
            int depth = 0, best = -1;
            for (int guard = 0; guard < run.Tiles.Count && cur.Next.Count > 0; guard++)
            {
                if (cur.Next.Count > 1) depth++;
                cur = run.Tiles[cur.Next[0]];
                if (joins.Contains(cur.Id)) depth = Math.Max(0, depth - 1);
                if (depth > 0 || cur.TileId == "miniboss" && !cur.Cleared) continue;
                best = cur.Id;
                if (cur.X >= col) break;
            }
            return best >= 0 ? best : run.Position;
        }

        /// <summary>The boss's meter is full: it comes as soon as the current move has resolved.</summary>
        private static bool BossAwake(ContentDb c, ActiveRun run) => Boss(c, run) != null && run.Awakening >= MeterFull(c, run) - 1e-9;

        /// <summary>
        /// The awakening the boss needs (owner 2026-12-05: a larger bar on loops, not smaller gains): 100, a loop
        /// RunTuning.LoopBossMeter. The boss's action marks and the miniboss marks are shares of it (their 0–100 numbers × full / 100).
        /// </summary>
        public static double MeterFull(ContentDb c, ActiveRun run) => run != null && run.Shape == BoardShape.Loop ? c.RunTuning.LoopBossMeter : 100;

        /// <summary>A mark on the 0–100 scale (boss actions, miniboss marks) on this run's bar.</summary>
        private static double Mark(ContentDb c, ActiveRun run, double at) => at * MeterFull(c, run) / 100;

        /// <summary>Meter points the next roll adds (the boss's base pace, skills, buildings and level modifiers applied).</summary>
        public static double AwakeningPerRoll(ContentDb c, ActiveRun run)
        {
            var boss = Boss(c, run);
            return boss == null || run.Shape == BoardShape.Fixed ? 0 : AwakeningScaled(c, run, boss.AwakenPerRoll);
        }

        /// <summary>
        /// The awakening points an event effect of <paramref name="amount"/> adds now: gains are scaled like the boss's pace
        /// (<see cref="AddAwakening"/>), drains are not. The option button shows this number, so button and result agree.
        /// </summary>
        public static double EventAwakening(ContentDb c, ActiveRun run, double amount) =>
            amount > 0 && run != null && Boss(c, run) != null ? AwakeningScaled(c, run, amount) : amount;

        private static double AwakeningScaled(ContentDb c, ActiveRun run, double amount)
        {
            var mods = Level(c, run).Modifiers;
            return amount * Math.Max(0.1, 1 - Math.Min(90, run.AwakeningReductionPct) / 100.0) * (1 + mods.AwakeningPct / 100.0);
        }

        /// <summary>
        /// The roll after which the boss is expected (HUD "Roll n/N"): the meter's remaining points at the current pace, at most
        /// the level's roll limit. Boss tiles, events and skills move it while the run goes on.
        /// </summary>
        public static int BossRollEstimate(ContentDb c, ActiveRun run)
        {
            if (run.BossFought || Boss(c, run) == null) return Math.Max(run.Rolls, Math.Min(run.MaxRolls, run.Rolls));
            if (run.Shape == BoardShape.Fixed)
            {
                // a fixed path: the rolls the steps left to the boss's arena take at the average roll
                int steps = StepsToBoss(run);
                return Math.Min(run.MaxRolls, run.Rolls + (steps <= 0 ? 0 : (int)Math.Ceiling(steps / StepsPerRoll(run) - 1e-9)));
            }
            double per = AwakeningPerRoll(c, run);
            double left = Math.Max(0, MeterFull(c, run) - MeterCounted(c, run));
            int more = per <= 0 ? run.MaxRolls : (int)Math.Ceiling(left / per - 1e-9);
            return Math.Min(run.MaxRolls, run.Rolls + more);
        }

        /// <summary>Adds (or drains, if negative) boss awakening and fires threshold actions.</summary>
        public static void AddAwakening(CommandContext ctx, ActiveRun run, double amount)
        {
            var c = ctx.Content;
            var boss = Boss(c, run);
            if (boss == null || amount == 0 || run.Shape == BoardShape.Fixed) return; // a fixed path has no awakening clock
            if (amount > 0) amount = AwakeningScaled(c, run, amount);
            run.Awakening = CombatMath.Clamp(run.Awakening + amount, 0, MeterFull(c, run));
            while (run.ActionsTriggered < boss.Actions.Count && run.Awakening >= Mark(c, run, boss.Actions[run.ActionsTriggered].AtMeter))
            {
                var a = boss.Actions[run.ActionsTriggered];
                run.ActionsTriggered++;
                ApplyBossAction(c, run, a);
                ctx.Emit("boss_awaken", a.AtMeter.ToString(), a.Kind.ToString());
                ctx.State.Count("run_boss_awakenings");
                RunTriggers(ctx, run, TriggerKind.OnBossAwaken, null);
            }
            var at = run.Shape == BoardShape.Loop ? c.RunTuning.LoopMinibossAtMeter : c.RunTuning.MinibossAtMeter;
            var levelDef = c.RunLevel(run.LevelId);
            bool clock = levelDef == null || levelDef.ClockMinibosses; // the first main levels have none yet (GDD §16)
            while (clock && run.Mode != RunMode.Burrow && run.MinibossesSpawned < at.Count && run.Awakening >= Mark(c, run, at[run.MinibossesSpawned]) - 1e-9)
            {
                run.MinibossesSpawned++;
                // a loop: the miniboss appears on the next slot ahead (the worm meets it there); else (or no free slot) it attacks after the move
                int slot = run.Shape == BoardShape.Loop ? SpawnOnSlot(run) : -1;
                if (slot < 0) run.PendingAmbushes++;
                ctx.Emit("run_miniboss_coming", run.MinibossesSpawned.ToString(), slot.ToString());
            }
        }

        /// <summary>
        /// A loop's miniboss appears on the next miniboss slot ahead of the worm (owner 2026-12-03), replacing what was there; the
        /// slot is on the trunk, so the worm cannot pass it by. Returns the tile, or −1 when no slot is free.
        /// </summary>
        public static int SpawnOnSlot(ActiveRun run)
        {
            int pos = run.Position, n = run.Tiles.Count;
            for (int step = 0; step < n; step++)
            {
                var t = run.Tiles[pos];
                if (t.Next.Count == 0) return -1;
                int next = t.Next[0];
                foreach (int k in t.Next) if (run.Tiles[k].Y == 0) { next = k; break; } // keep to the trunk
                pos = next;
                var cand = run.Tiles[pos];
                if (pos == run.Position) break;
                if (!cand.MinibossSlot || cand.TileId == "miniboss" && !cand.Cleared) continue;
                cand.TileId = "miniboss";
                cand.Cleared = false;
                cand.TimesResolved = 0;
                cand.Fixed = true;
                return pos;
            }
            return -1;
        }

        /// <summary>A miniboss of the awakening clock attacks (after the move). Win: a mythic choice.</summary>
        private static void StartAmbush(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            var enemies = EnemiesFor(c, run, "ambush", null, 3, 0);
            RewardsFor(c, enemies, 3, out int xp, out long coins);
            xp = 0; // the reward is the mythic choice (keeps level-up drafts at ~8–10 per run)
            coins += c.RunTuning.MinibossCoins;
            ctx.Emit("run_ambush", enemies.Count > 0 ? enemies[0].Id : "");
            if (Fight(ctx, run, enemies, "ambush", xp, coins, null)) AfterWin(ctx, run, "ambush", null);
        }

        /// <summary>True for the two miniboss fights: the lair tile ("miniboss") and the awakening clock's lieutenant ("ambush").</summary>
        public static bool IsMinibossFight(string kind) => kind == "miniboss" || kind == "ambush";

        private static void ApplyBossAction(ContentDb c, ActiveRun run, BossAwakenAction a)
        {
            switch (a.Kind)
            {
                case BossActionKind.BuffEnemyTiles:
                    foreach (var t in run.Tiles)
                    {
                        var d = TileDefOf(c, t);
                        if (d.Category == TileCategory.Enemy || d.Category == TileCategory.Elite || d.Category == TileCategory.Miniboss) t.BonusPct += a.Value;
                    }
                    break;
                case BossActionKind.TransformTiles:
                case BossActionKind.Summon:
                {
                    var cands = new List<RunTile>();
                    foreach (var id in RunBoard.Ahead(run.Tiles, run.Position, c.RunTuning.BossActionReach))
                    {
                        var t = run.Tiles[id];
                        if (t.Fixed || t.Cleared || t.Id == run.BossTile) continue;
                        var cat = TileDefOf(c, t).Category;
                        if (cat == TileCategory.Start || cat == TileCategory.BossGate || cat == TileCategory.Shop || cat == TileCategory.BossTile) continue;
                        cands.Add(t);
                    }
                    for (int i = 0; i < a.Count && cands.Count > 0; i++)
                    {
                        int k = run.Rng.Range(0, cands.Count);
                        var t = cands[k];
                        cands.RemoveAt(k);
                        t.TileId = a.Param ?? "elite";
                        if (a.Kind == BossActionKind.Summon) t.BonusPct += a.Value;
                    }
                    break;
                }
                case BossActionKind.BuffBoss:
                    run.BossStatPct += a.Value;
                    break;
            }
        }

        // ---- battles --------------------------------------------------------------------------

        private static List<StatMod> WormExtraStats(ContentDb c, ActiveRun run)
        {
            var list = new List<StatMod>(run.RunStats);
            var level = Level(c, run);
            if (level != null && level.Modifiers.HealPct != 0) list.Add(new StatMod(StatId.HealPower, level.Modifiers.HealPct));
            return list;
        }

        /// <summary>Enemy stat bonus % from carried loot (Danger level).</summary>
        public static double DangerPct(ContentDb c, ActiveRun run) =>
            run.Danger * c.RunTuning.DangerPctPerLoot * (1 + Level(c, run).Modifiers.DangerPct / 100.0);

        /// <summary>
        /// The run's miniboss order for a level (pure): its <see cref="LevelDef.ElitePool"/> (else its MinibossId) shuffled by a
        /// fork of the run's stream, so every run has its own order and the run's lairs meet different minibosses.
        /// </summary>
        public static List<string> MinibossOrder(LevelDef level, Rng runRng)
        {
            var pool = new List<string>(level.ElitePool);
            if (pool.Count == 0 && level.MinibossId != null) pool.Add(level.MinibossId);
            var rng = runRng.Fork("minibosses:" + level.Id);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int k = rng.Range(0, i + 1);
                (pool[i], pool[k]) = (pool[k], pool[i]);
            }
            return pool;
        }

        /// <summary>The miniboss the run's next miniboss fight meets: entry <c>MinibossesDefeated</c> of its order (wrapping).</summary>
        public static string NextMiniboss(LevelDef level, ActiveRun run)
        {
            var order = run.MinibossOrder;
            if (order == null || order.Count == 0) return level.MinibossId;
            return order[run.MinibossesDefeated % order.Count];
        }

        /// <summary>The run's enemy multiplier: the threat curve at its threat × its extra scale (the Burrow's depth).</summary>
        /// <summary>
        /// Board fights' HP/ATK % from the run's progress (owner 2026-12-04): RunStartEnemyPct at the first roll, doubled
        /// (+RunEnemyGrowthPct %) at the last, in a straight line over the run's rolls (pure).
        /// </summary>
        public static double RunGrowthPct(ContentDb c, ActiveRun run)
        {
            var t = c.RunTuning;
            double f = run.MaxRolls > 0 ? Math.Min(1.0, (double)run.Rolls / run.MaxRolls) : 0;
            return (100 + t.RunStartEnemyPct) * (1 + t.RunEnemyGrowthPct / 100 * f) - 100;
        }

        public static double EnemyScale(ContentDb c, ActiveRun run) => c.ThreatMultiplier(run.Threat) * (run.ThreatScale > 0 ? run.ThreatScale : 1);

        /// <summary>
        /// A Burrow floor's currency reward multiplier (owner 2026-12-02: "reward more"): 1 + BurrowRewardPerFloor per floor deeper.
        /// 1 for the classic floors.
        /// </summary>
        public static double BurrowRewardScale(ContentDb c, ActiveRun run)
        {
            if (run == null || run.BurrowBase <= 0) return 1;
            // +30% a floor deeper (a level-wide reward scale on top doubled the whole economy's pace in the simulator: main level 67 by
            // day 30 instead of 32–55)
            return 1 + c.RunTuning.BurrowRewardPerFloor * Math.Max(0, run.Floor - 1);
        }

        /// <summary>Enemy specs for a fight: kind = enemy | elite | miniboss | boss | an enemy id.</summary>
        private static List<CombatantSpec> EnemiesFor(ContentDb c, ActiveRun run, string kind, string enemyId, int tileLevel, double bonusPct)
        {
            var t = c.RunTuning;
            var level = Level(c, run);
            var mods = level.Modifiers;
            double scale = EnemyScale(c, run);
            double common = DangerPct(c, run) + bonusPct + RunGrowthPct(c, run);
            var list = new List<CombatantSpec>();
            if (enemyId != null)
            {
                list.Add(BattleSimulator.BuildEnemy(c, enemyId, scale, common + mods.EnemyAtkPct, common + mods.EnemyHpPct, mods.EnemyDefPct));
                return list;
            }
            switch (kind)
            {
                case "elite":
                {
                    string id = level.ElitePool[run.Rng.Range(0, level.ElitePool.Count)];
                    double b = common + t.EliteBonusPct;
                    list.Add(BattleSimulator.BuildEnemy(c, id, scale, b + mods.EnemyAtkPct, b + mods.EnemyHpPct, mods.EnemyDefPct));
                    string add = level.EnemyPool[run.Rng.Range(0, level.EnemyPool.Count)];
                    list.Add(BattleSimulator.BuildEnemy(c, add, scale, common + mods.EnemyAtkPct, common + mods.EnemyHpPct, mods.EnemyDefPct));
                    break;
                }
                case "miniboss":
                case "ambush":
                {
                    double b = common + t.MinibossBonusPct + t.MinibossStepPct * run.MinibossesDefeated;
                    list.Add(BattleSimulator.BuildEnemy(c, NextMiniboss(level, run), scale, b + mods.EnemyAtkPct, b + mods.EnemyHpPct, mods.EnemyDefPct));
                    break;
                }
                default:
                {
                    int lv = Math.Max(1, Math.Min(tileLevel, t.EnemyLevelCount.Count - 1));
                    double b = common + t.EnemyLevelBonusPct[lv];
                    for (int i = 0; i < t.EnemyLevelCount[lv]; i++)
                    {
                        string id = level.EnemyPool[run.Rng.Range(0, level.EnemyPool.Count)];
                        list.Add(BattleSimulator.BuildEnemy(c, id, scale, b + mods.EnemyAtkPct, b + mods.EnemyHpPct, mods.EnemyDefPct));
                    }
                    break;
                }
            }
            return list;
        }

        private static void RewardsFor(ContentDb c, List<CombatantSpec> enemies, int tileLevel, out int xp, out long coins)
        {
            coins = c.RunTuning.CoinsPerEnemyLevel * tileLevel;
            foreach (var e in enemies)
                if (c.Enemies.TryGetValue(e.Id, out var d)) coins += d.Coins;
            xp = EncounterXp(c, enemies.Count);
        }

        /// <summary>
        /// The XP a won combat of <paramref name="enemies"/> enemies pays before skills: RunTuning.XpPerEncounter, +25% for two,
        /// +50% for three or more (per encounter, not per enemy; owner 2026-12-03). Minibosses and the boss pay none (OnBattleWin).
        /// </summary>
        public static int EncounterXp(ContentDb c, int enemies)
        {
            var t = c.RunTuning;
            var pct = t.XpEnemyCountPct;
            double more = pct == null || pct.Length == 0 ? 0 : pct[Math.Max(0, Math.Min(pct.Length - 1, enemies - 1))];
            return (int)Math.Round(t.XpPerEncounter * (1 + more / 100.0));
        }

        /// <summary>Plague (lab Mythic): its threshold (stacks per opening stack) if the run owns it, else 0.</summary>
        public static int PlagueEvery(ContentDb c, ActiveRun run)
        {
            foreach (var id in run.Skills)
            {
                var s = c.Skill(id);
                if (s == null) continue;
                foreach (var t in s.Triggers)
                    if (t.Effect == EffectKind.Rule && t.Param == "plague" && t.Value >= 1) return (int)t.Value;
            }
            return 0;
        }

        /// <summary>Plague's opening stacks for the run's next battle: per status, one stack for every PlagueEvery inflicted this run.</summary>
        public static Dictionary<string, int> PlagueOpening(ContentDb c, ActiveRun run)
        {
            var res = new Dictionary<string, int>();
            int every = PlagueEvery(c, run);
            if (every <= 0) return res;
            foreach (var kv in run.PlagueStacks)
                if (kv.Value >= every) res[kv.Key] = kv.Value / every;
            return res;
        }

        /// <summary>Runs a battle with the run's worm. On loss the run enters Defeated (revive or give up).</summary>
        private static bool Fight(CommandContext ctx, ActiveRun run, List<CombatantSpec> enemies, string kind, int xp, long coins, List<RunEffect> followUp)
        {
            var c = ctx.Content;
            var setup = new BattleSetup { RoundCap = kind == "boss" ? c.Combat.BossRoundCap : c.Combat.RoundCap, AddsFirst = kind == "boss" || kind == "miniboss" || kind == "ambush" };
            // synergy weather: main campaign levels only (Normal and Overcharged; not Dark Side, Burrow, invasions or the Arena)
            if (run.Mode == RunMode.Normal || run.Mode == RunMode.Overcharged) setup.Weather = c.Weather(Level(c, run));
            setup.Player.AddRange(BattleSimulator.BuildPlayerSide(run.Loadout, c, run.Skills, WormExtraStats(c, run), run.SkillLevels));
            setup.Player[setup.Player.Count - 1].StartHp = run.WormHp;
            setup.Player[setup.Player.Count - 1].StartRage = run.PendingStartRage;
            run.PendingStartRage = 0;
            var opening = PlagueOpening(c, run);
            if (opening.Count > 0) setup.Player[setup.Player.Count - 1].OpeningStatuses = opening;
            setup.Enemy.AddRange(enemies);
            // Local-first: the server may take the client's claimed result instead of re-simulating (CommandContext.ResolveBattle).
            var full = ctx.ResolveBattle(setup, run.Rng.Fork("battle:" + run.BattleCount), kind);
            var result = full.Summary(); // the state keeps no log (it only drives the client's playback)
            run.BattleCount++;
            run.LastBattle = result;
            run.LastBattleLog = full.Log.Count > 0 ? full : null;
            if (result.StacksInflicted != null)
                foreach (var kv in result.StacksInflicted)
                    run.PlagueStacks[kv.Key] = (run.PlagueStacks.TryGetValue(kv.Key, out var had) ? had : 0) + kv.Value;
            if (result.RunCoins > 0) GainCoins(run, result.RunCoins); // Plunder (Void Pirate): crit kills pay run coins
            run.WormHp = result.WormHpLeft;
            run.WormMaxHp = result.WormMaxHp;
            if (kind == "boss") run.BossRounds = result.Rounds;
            int felled = 0; // enemies knocked out (summons excluded): summon event tasks
            foreach (var f in result.Fighters) if (f.Side == BattleSide.Enemy && f.SummonedBy < 0 && !f.Alive) felled++;
            if (felled > 0) ctx.State.Count("run_enemies_defeated", felled);
            int novas = result.Novas;
            ctx.Emit("run_battle", kind, result.Winner.ToString(), result.Rounds.ToString(), result.Log.Count.ToString(),
                result.PlayerDamageDealt.ToString(), result.PlayerDamageTaken.ToString(), novas.ToString());
            if (result.PlayerWon())
            {
                OnBattleWin(ctx, run, kind, xp, coins);
                return true;
            }
            run.Phase = RunPhase.Defeated;
            run.DefeatKind = kind;
            run.DefeatXp = xp;
            run.DefeatCoins = coins;
            run.DefeatEnemies.Clear();
            int ei = 0;
            foreach (var f in result.Fighters)
            {
                if (f.Side != BattleSide.Enemy || f.SummonedBy >= 0) continue;
                var spec = enemies[ei++];
                if (!f.Alive) continue;
                spec.StartHp = f.EndHp;
                spec.StartShield = 0;
                run.DefeatEnemies.Add(spec);
            }
            run.DefeatFollowUp.Clear();
            if (followUp != null) run.DefeatFollowUp.AddRange(followUp);
            ctx.Emit("run_defeated", kind);
            return false;
        }

        private static void OnBattleWin(CommandContext ctx, ActiveRun run, string kind, int xp, long coins)
        {
            var c = ctx.Content;
            run.BattlesWon++;
            ctx.State.Count("run_battles_won");
            if (kind == "elite" || IsMinibossFight(kind)) ctx.State.Count("run_elites_killed");
            if (IsMinibossFight(kind))
            {
                run.MinibossesDefeated++;
                run.PendingMythicDrafts++;
                ctx.State.Count("run_minibosses_killed");
            }
            GainCoins(run, coins);
            HealWorm(c, run, c.RunTuning.HealAfterBattlePct);
            RunTriggers(ctx, run, TriggerKind.OnBattleWon, null);
            if (IsMinibossFight(kind) || kind == "boss") return; // their reward is the Mythic choice / the run itself: no XP
            double xpGain = BattleSimulator.FinalStats(WormSpec(c, run), c).Value(StatId.XpGain);
            AddXp(ctx, run, (int)Math.Round(xp * (1 + xpGain / 100.0)));
        }

        /// <summary>Post-win continuation: consume the battle tile, finish the boss, or resume event effects.</summary>
        private static void AfterWin(CommandContext ctx, ActiveRun run, string kind, List<RunEffect> followUp, Snap before = null)
        {
            if (kind == "boss") { BossDefeated(ctx, run); return; }
            if (kind == "quest") { QuestBattleWonAfterRevive(ctx, run, before); return; } // a revive retried a lost quest battle
            if (kind == "enemy" || kind == "elite" || kind == "miniboss")
            {
                var tile = run.Tiles[run.Position];
                Consume(ctx.Content, run, tile, TileDefOf(ctx.Content, tile));
            }
            if (followUp != null && followUp.Count > 0) ApplyEffects(ctx, run, followUp, run.Position);
        }

        private static void StartBoss(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            run.BossFought = true;
            var boss = Boss(c, run);
            if (boss == null) { BossDefeated(ctx, run); return; }
            var level = Level(c, run);
            var mods = level.Modifiers;
            double scale = EnemyScale(c, run);
            double common = DangerPct(c, run);
            // a Burrow floor is 6 rolls, not a whole run: its boss does not expect the full build (BossBuildPct)
            double bossPct = common + run.BossStatPct + (run.BurrowBase > 0 ? 0 : c.RunTuning.BossBuildPct);
            var enemies = new List<CombatantSpec>
            {
                BattleSimulator.BuildEnemy(c, boss.EnemyId, scale, bossPct + run.BossAtkPct + mods.EnemyAtkPct, bossPct + run.BossHpPct + mods.EnemyHpPct, mods.EnemyDefPct),
            };
            foreach (var esc in boss.Escorts)
                enemies.Add(BattleSimulator.BuildEnemy(c, esc, scale, common + mods.EnemyAtkPct, common + mods.EnemyHpPct, mods.EnemyDefPct));
            RewardsFor(c, enemies, 3, out int xp, out long coins);
            ctx.Emit("run_boss_fight", boss.Id);
            if (Fight(ctx, run, enemies, "boss", xp, coins, null)) AfterWin(ctx, run, "boss", null);
        }

        private static void BossDefeated(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            ctx.State.Count("run_bosses_killed");
            run.PendingDrafts = 0; // the run ends; no more drafts
            run.PendingMythicDrafts = 0;
            run.PendingRarityDrafts.Clear();
            run.PendingAmbushes = 0;
            if (run.Mode == RunMode.Burrow)
            {
                var level = Level(c, run);
                int from = run.PendingLoot.Count;
                foreach (var r in level.CompletionRewards) run.PendingLoot.Add(new Reward(r.Kind, r.Id, r.Amount, r.Rarity));
                for (int i = 0; i < level.CompletionLootRolls; i++) RollLoot(c, run, false);
                // this floor's currencies grow with the dive's base level and the depth (Diamonds and the pull currencies stay)
                double rs = BurrowRewardScale(c, run);
                for (int i = from; i < run.PendingLoot.Count; i++)
                {
                    var r = run.PendingLoot[i];
                    if (r.Kind == RewardKinds.Currency && BurrowScales(r.Id)) r.Amount = NiceAmount(r.Amount * rs);
                }
                RollRareDrops(level, run);
                ctx.State.Count("burrow_floors_cleared");
                var p = GetProgress(c, ctx.State, run.LevelId);
                p.Cleared = true;
                var portal = c.Portal(run.PortalId);
                var first = GetProgress(c, ctx.State, portal.LevelIds[0]);
                first.BestFloor = Math.Max(first.BestFloor, run.Floor);
                int idx = portal.LevelIds.IndexOf(run.LevelId);
                if (idx + 1 < portal.LevelIds.Count) { run.Phase = RunPhase.BurrowChoice; return; }
            }
            Finish(ctx, run, true);
        }

        // ---- xp, loot, heal -------------------------------------------------------------------

        /// <summary>
        /// Adds run XP (combats only, OnBattleWin). One combat gives at most ONE level-up (playtest: a big battle gave four
        /// level-ups / drafts at once). The overflow carries (at most RunTuning.XpBankLevels further levels' worth, the rest is
        /// lost) into the next combat: levels only ever come right after a fight (owner 2026-12-03: no level-up on a roll).
        /// </summary>
        private static void AddXp(CommandContext ctx, ActiveRun run, int amount)
        {
            if (amount <= 0) return;
            run.Xp += amount;
            run.XpTotal += amount;
            LevelUpFromBank(ctx, run);
        }

        /// <summary>At most one level-up from the XP the run holds; the carry is capped at RunTuning.XpBankLevels levels.</summary>
        private static void LevelUpFromBank(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            int need = XpNeeded(c, run.Level);
            if (run.Xp < need) return;
            int cap = -1;
            for (int i = 1; i <= Math.Max(0, c.RunTuning.XpBankLevels); i++) cap += XpNeeded(c, run.Level + i);
            run.Xp = Math.Max(0, Math.Min(run.Xp - need, cap));
            run.Level++;
            run.PendingDrafts++;
            ctx.Emit("run_level_up", run.Level.ToString());
            RunTriggers(ctx, run, TriggerKind.OnLevelUp, null);
        }

        /// <summary>Run XP needed to go from <paramref name="level"/> to the next level (HUD "XP n/needed").</summary>
        public static int XpNeeded(ContentDb c, int level)
        {
            var t = c.RunTuning;
            level = Math.Max(1, level);
            if (t.XpLevels.Count == 0) return Math.Max(1, t.XpPerEncounter);
            if (level <= t.XpLevels.Count) return t.XpLevels[level - 1];
            return t.XpLevels[t.XpLevels.Count - 1] + t.XpStepAfter * (level - t.XpLevels.Count);
        }

        /// <summary>
        /// Daily Biomass surge (RunTuning.DailyBiomassBonusRuns / Mult): the first N won Normal/Overcharged runs of the
        /// reset-day pay their Biomass ×Mult. Returns the Biomass multiplier for this (won) run.
        /// </summary>
        private static double BiomassSurge(CommandContext ctx, ActiveRun run, RunSummary summary)
        {
            var t = ctx.Content.RunTuning; var rs = ctx.State.Run;
            if (run.Mode != RunMode.Normal && run.Mode != RunMode.Overcharged) return 1;
            if (!BiomassSurgeActive(ctx.State, ctx.Content, ctx.NowMs)) return 1; // no use for Biomass yet: no surge, no counter
            long day = GameClock.DayIndex(ctx.Content, ctx.NowMs);
            if (rs.BiomassBonusDay != day) { rs.BiomassBonusDay = day; rs.BiomassBonusRuns = 0; }
            if (rs.BiomassBonusRuns >= t.DailyBiomassBonusRuns) return 1;
            rs.BiomassBonusRuns++;
            summary.BiomassBonus = true;
            return t.DailyBiomassBonusMult;
        }

        /// <summary>
        /// The daily Biomass surge exists only once Biomass has a use (RewardGate.CurrencyHasUse: City or Worm Level unlocked);
        /// before that no surge run is consumed and no surge counter or text is shown anywhere.
        /// </summary>
        public static bool BiomassSurgeActive(GameState s, ContentDb c, long nowMs) =>
            c.RunTuning.DailyBiomassBonusRuns > 0 && RewardGate.CurrencyHasUse(s, c, Currencies.Biomass, nowMs);

        /// <summary>Daily Biomass surge runs left today (0 while the surge is not active, <see cref="BiomassSurgeActive"/>).</summary>
        public static int BiomassBonusRunsLeft(GameState s, ContentDb c, long nowMs)
        {
            if (!BiomassSurgeActive(s, c, nowMs)) return 0;
            return s.Run.BiomassBonusDay == GameClock.DayIndex(c, nowMs) ? Math.Max(0, c.RunTuning.DailyBiomassBonusRuns - s.Run.BiomassBonusRuns) : c.RunTuning.DailyBiomassBonusRuns;
        }

        /// <summary>Rolls the level's rare drops once (when the level / Burrow floor is beaten) into PendingRare.</summary>
        private static void RollRareDrops(LevelDef level, ActiveRun run)
        {
            foreach (var d in level.RareDrops)
                if (d.Reward != null && run.Rng.NextDouble() * 100 < d.ChancePct)
                    run.PendingRare.Add(new Reward(d.Reward.Kind, d.Reward.Id, d.Reward.Amount, d.Reward.Rarity));
        }

        /// <summary>
        /// One loot roll (tile loot, event loot, completion rolls). Loot Luck (the worm's <see cref="StatId.LootLuck"/>
        /// points: Salvage Yard, the Salvage Yard / Blueprint Relay collection) is the % chance of a
        /// bonus roll from the same table (every full 100 points = a sure bonus roll); bonus items never raise Danger.
        /// </summary>
        private static void RollLoot(ContentDb c, ActiveRun run, bool raisesDanger)
        {
            var level = Level(c, run);
            var table = c.RunLootTable(level.LootTableId);
            if (table == null || table.Entries.Count == 0) return;
            if (!RollLootEntry(c, run, table)) return;
            if (raisesDanger) run.Danger++;
            double luck = LootLuck(c, run);
            if (luck <= 0) return; // no RNG draw without luck: unlucky runs keep their streams
            int bonus = (int)(luck / 100);
            if (run.Rng.NextDouble() * 100 < luck - bonus * 100) bonus++;
            for (int i = 0; i < bonus; i++) RollLootEntry(c, run, table);
        }

        private static bool RollLootEntry(ContentDb c, ActiveRun run, LootTableDef table)
        {
            var r = LootRoll(c, run.Rng, table);
            if (r == null) return false;
            run.PendingLoot.Add(r);
            return true;
        }

        /// <summary>
        /// One loot table roll (pure on <paramref name="rng"/>): an entry by weight, its amount, and a random rune rolled now, like all
        /// other loot (owner 2026-12-05: the run showed "random rune"). Null for an empty table.
        /// </summary>
        public static Reward LootRoll(ContentDb c, Rng rng, LootTableDef table)
        {
            var weights = new double[table.Entries.Count];
            for (int i = 0; i < weights.Length; i++) weights[i] = table.Entries[i].Weight;
            int idx = rng.PickWeighted(weights);
            if (idx < 0) return null;
            var e = table.Entries[idx];
            long amount = e.Max > e.Min ? e.Min + rng.Range(0, (int)(e.Max - e.Min + 1)) : e.Min;
            string id = e.Kind == RewardKinds.Rune && e.Id == RewardWildcard.Any && c.PartsConfig.Runes.Count > 0 ? RewardWildcard.PickAny(rng, c.PartsConfig.Runes) : e.Id;
            return new Reward(e.Kind, id, amount, e.Rarity);
        }

        /// <summary>The worm's Loot Luck points in this run (% chance of a bonus item per loot roll).</summary>
        public static double LootLuck(ContentDb c, ActiveRun run) => BattleSimulator.FinalStats(WormSpec(c, run), c).Value(StatId.LootLuck);

        /// <summary>
        /// Adds reward chests (events, Treasure Pods) to the pending loot; each raises Danger. A chest is ONE of a loot roll, two
        /// resource rolls or pull tokens (RunTuning.ChestLootWeight …, owner 2026-12-04), see <see cref="ChestRewards"/>.
        /// </summary>
        private static void AddLoot(CommandContext ctx, ActiveRun run, int count)
        {
            var c = ctx.Content;
            long level = Math.Max(1, ctx.State.Counter(Requirements.MainLevelCounter));
            for (int i = 0; i < count; i++)
            {
                run.Danger++;
                foreach (var r in ChestRewards(c, ctx.State, level, run.Rng)) run.PendingLoot.Add(r);
            }
        }

        /// <summary>The pull types a chest's loot roll and tokens can be: those the player has unlocked (Part before any).</summary>
        public static List<GachaType> ChestPullTypes(GameState s, ContentDb c)
        {
            var list = new List<GachaType>();
            if (Features.IsUnlocked(s, c, Features.PartPulls)) list.Add(GachaType.Part);
            if (Features.IsUnlocked(s, c, Features.AlienPulls)) list.Add(GachaType.Alien);
            if (Features.IsUnlocked(s, c, Features.Blueprints)) list.Add(GachaType.Blueprint);
            if (list.Count == 0) list.Add(GachaType.Part);
            return list;
        }

        /// <summary>
        /// One reward chest at main level <paramref name="level"/> (pure on <paramref name="rng"/>): a loot roll (a standard-banner pull,
        /// Mythic odds × (1 + level / ChestMythicDoubleLevel), up to ×2; the other tiers share the rest in their own proportions), two
        /// Medium resource rolls of two different resources (± ChestBandPct, rounded), or 1 pull token (1–2 from level 100, 1–3 from 250).
        /// </summary>
        public static List<Reward> ChestRewards(ContentDb c, GameState s, long level, Rng rng) => ChestRewards(c, s, level, rng, out _);

        public enum ChestPayout { Loot, Resources, Tokens }

        public static List<Reward> ChestRewards(ContentDb c, GameState s, long level, Rng rng, out ChestPayout payout)
        {
            var t = c.RunTuning;
            var list = new List<Reward>();
            var types = ChestPullTypes(s, c);
            int kind = rng.PickWeighted(new[] { t.ChestLootWeight, t.ChestResourceWeight, t.ChestTokenWeight });
            payout = kind == 0 ? ChestPayout.Loot : kind == 2 ? ChestPayout.Tokens : ChestPayout.Resources;
            if (kind == 0 && c.GachaConfig.Types.TryGetValue(types[rng.Range(0, types.Count)], out var def) && def.Tiers.Count > 0)
            {
                var item = ChestPull(def, level, t.ChestMythicDoubleLevel, rng);
                if (item != null) { list.Add(item); return list; }
            }
            payout = kind == 2 ? ChestPayout.Tokens : ChestPayout.Resources;
            if (kind == 2)
            {
                long n = 1 + (level >= t.ChestThreeTokensFrom ? rng.Range(0, 3) : level >= t.ChestTwoTokensFrom ? rng.Range(0, 2) : 0);
                var type = types[rng.Range(0, types.Count)];
                list.Add(Reward.Cur(c.GachaConfig.Types[type].TokenCurrency, n));
                return list;
            }
            var pool = t.RewardChestCurrencies.FindAll(cur => c.RewardValues.PerHour.ContainsKey(cur));
            for (int i = 0; i < t.ChestResourceRolls && pool.Count > 0; i++)
            {
                int pick = rng.Range(0, pool.Count);
                string cur = pool[pick];
                pool.RemoveAt(pick); // two different resources
                double band = c.RewardValues.ChestBandPct / 100.0;
                long amount = NiceAmount(c.RewardValue(level, cur, RewardSize.Medium) * (1 - band + 2 * band * rng.NextDouble()));
                if (amount > 0) list.Add(Reward.Cur(cur, amount));
            }
            return list;
        }

        /// <summary>The chest's loot roll: one standard-banner item of <paramref name="def"/>, the Mythic weight raised with the level.</summary>
        public static Reward ChestPull(GachaTypeDef def, long level, long doubleAt, Rng rng)
        {
            double total = 0, mythic = 0;
            foreach (var tier in def.Tiers) { total += Math.Max(0, tier.Weight); if (tier.Tier == Rarity.Mythic) mythic += Math.Max(0, tier.Weight); }
            if (total <= 0) return null;
            double pM = mythic / total, pM2 = Math.Min(0.95, pM * (1 + Math.Min(1.0, (double)level / Math.Max(1, doubleAt))));
            double rest = pM < 1 ? (1 - pM2) / (1 - pM) : 0;
            var weights = new double[def.Tiers.Count];
            for (int i = 0; i < weights.Length; i++)
            {
                double p = Math.Max(0, def.Tiers[i].Weight) / total;
                weights[i] = def.Tiers[i].Tier == Rarity.Mythic ? pM2 * (p / Math.Max(1e-12, pM)) : p * rest;
            }
            int ti = rng.PickWeighted(weights);
            if (ti < 0) return null;
            var pool = def.Tiers[ti].Pool;
            if (pool.Count == 0) return null;
            var pw = new double[pool.Count];
            for (int i = 0; i < pw.Length; i++) pw[i] = pool[i].Weight;
            int pi = rng.PickWeighted(pw);
            if (pi < 0) return null;
            var e = pool[pi];
            return new Reward(e.Kind, e.Id, e.Amount, e.Rarity);
        }

        /// <summary>Currencies a Burrow floor scales (bulk resources; not Diamonds, pull currencies or Awaken Cores).</summary>
        public static bool BurrowScales(string currency) =>
            currency == Currencies.Biomass || currency == Currencies.Ore || currency == Currencies.Grain || currency == Currencies.Fuel
            || currency == Currencies.GearCores || currency == Currencies.HeroXp || currency == Currencies.Data || currency == Currencies.Metal;

        /// <summary>Round numbers for shown amounts: whole below 10, steps of 5 below 100, 10 below 1 000, 50 below 10 000, then 500.</summary>
        public static long NiceAmount(double x)
        {
            if (x < 0.5) return 0;
            double step = x < 10 ? 1 : x < 100 ? 5 : x < 1000 ? 10 : x < 10000 ? 50 : 500;
            return (long)(Math.Round(x / step) * step);
        }

        private static void RefreshMaxHp(ContentDb c, ActiveRun run)
        {
            double max = Math.Max(1, BattleSimulator.FinalStats(WormSpec(c, run), c).Value(StatId.Hp));
            if (run.WormHp < 0) run.WormHp = max;
            else if (max > run.WormMaxHp && run.WormMaxHp > 0) run.WormHp += max - run.WormMaxHp;
            run.WormMaxHp = max;
            run.WormHp = Math.Min(run.WormHp, max);
        }

        private static void HealWorm(ContentDb c, ActiveRun run, double pct)
        {
            double mult = 1 + Level(c, run).Modifiers.HealPct / 100.0;
            run.WormHp = Math.Min(run.WormMaxHp, run.WormHp + Math.Max(0, run.WormMaxHp * pct / 100.0 * mult));
        }

        /// <summary>Board damage never kills: it leaves at least 1 HP.</summary>
        private static void DamageWorm(ActiveRun run, double pct)
        {
            run.WormHp = Math.Max(1, run.WormHp - run.WormMaxHp * pct / 100.0);
        }

        // ---- skills on the board --------------------------------------------------------------

        /// <summary>
        /// Adds a skill to the run (replacing its UpgradesFrom) and applies its OnRunStart effects; an owned skill levels up
        /// instead (up to RunTuning.MaxSkillLevel, its own numbers grow: <see cref="SkillLeveling"/>; its OnRunStart effects add the
        /// difference). Source: see RunGain.
        /// </summary>
        private static bool GrantSkill(CommandContext ctx, ActiveRun run, string skillId, int depth, string source)
        {
            var c = ctx.Content;
            var s = c.Skill(skillId);
            if (s == null || depth > 3) return false;
            if (s.Signature) return false; // signatures come only from the run-start pick and level only by awakening
            if (run.Skills.Contains(skillId))
            {
                int lv = RunDraft.Level(run, skillId);
                if (lv >= c.RunTuning.MaxSkillLevelOf(s.Rarity)) return false;
                run.SkillLevels[skillId] = lv + 1;
                run.Gains.Add(new RunGain(source, skillId, lv + 1));
                ApplyRunStartLevelDelta(ctx, run, s, lv, lv + 1);
                ctx.Emit("run_skill_level", skillId, (lv + 1).ToString());
                RefreshMaxHp(c, run);
                return true;
            }
            if (s.UpgradesFrom != null && run.Skills.Remove(s.UpgradesFrom))
            {
                run.ReplacedSkills.Add(s.UpgradesFrom);
                run.SkillLevels.Remove(s.UpgradesFrom);
            }
            run.Skills.Add(skillId);
            run.Gains.Add(new RunGain(source, skillId, 1));
            ctx.Emit("run_skill_gained", skillId);
            foreach (var t in s.Triggers)
                if (t.When == TriggerKind.OnRunStart) ApplyRunTrigger(ctx, run, t, null, depth + 1);
            UpdateSignature(ctx, run);
            RefreshMaxHp(c, run);
            return true;
        }

        /// <summary>Fires run-level triggers of all active worm skills (see docs/design/skill-conventions.md).</summary>
        private static void RunTriggers(CommandContext ctx, ActiveRun run, TriggerKind when, TileDef tile)
        {
            var c = ctx.Content;
            foreach (var id in ActiveSkillIds(run))
            {
                var s = RunSkill(c, run, id);
                if (s == null) continue;
                foreach (var t in s.Triggers)
                {
                    if (t.When != when) continue;
                    if (t.Param != null && t.Param.StartsWith("tile:", StringComparison.Ordinal)
                        && (tile == null || tile.Category.ToString() != t.Param.Substring(5))) continue;
                    if (t.Chance < 100 && !run.Rng.Chance(t.Chance / 100.0)) continue;
                    ApplyRunTrigger(ctx, run, t, tile, 0);
                }
            }
        }

        private static void ApplyRunTrigger(CommandContext ctx, ActiveRun run, SkillTrigger t, TileDef tile, int depth)
        {
            var c = ctx.Content;
            string p = t.Param;
            if (p == "skip_negative_events") { run.SkipNegativeEvents += (int)t.Value; return; }
            if (t.When == TriggerKind.OnRunStart && p != null)
            {
                if (p.StartsWith("random_skill:", StringComparison.Ordinal))
                {
                    Enum.TryParse(p.Substring(13), out Rarity min);
                    GrantRandomSkill(ctx, run, min, depth, "boon");
                    return;
                }
                string sid = p.StartsWith("skill:", StringComparison.Ordinal) ? p.Substring(6) : p;
                if (c.Skill(sid) != null) { GrantSkill(ctx, run, sid, depth, "boon"); return; }
            }
            switch (t.Effect)
            {
                case EffectKind.ExtraDice:
                    if (t.When == TriggerKind.OnRunStart) run.ExtraDicePermanent += (int)t.Value;
                    else run.ExtraDiceNext += (int)t.Value;
                    break;
                case EffectKind.RunStatGrowth:
                    if (t.Stat != null) { run.RunStats.Add(new StatMod(t.Stat.Stat, t.Stat.Flat, t.Stat.Percent)); RefreshMaxHp(c, run); }
                    break;
                case EffectKind.GainRunCoins:
                    AddCoins(run, (long)t.Value);
                    break;
                case EffectKind.HealOnTile:
                    HealWorm(c, run, t.Value);
                    break;
                case EffectKind.Heal:
                    if (t.When == TriggerKind.OnTileLand || t.When == TriggerKind.OnTilePass || t.When == TriggerKind.OnLevelUp || t.When == TriggerKind.OnRoll)
                        HealWorm(c, run, t.Value);
                    break;
                case EffectKind.SlowAwakening:
                    if (t.When == TriggerKind.OnRunStart) run.AwakeningReductionPct += t.Value;
                    else run.Awakening = Math.Max(0, run.Awakening - t.Value);
                    break;
                case EffectKind.SkipNegativeEvent:
                    run.SkipNegativeEvents += (int)t.Value;
                    break;
                case EffectKind.StartRage: // Ambush Instinct: the battle this tile starts begins with rage
                    run.PendingStartRage = Math.Max(run.PendingStartRage, t.Value);
                    break;
            }
        }

        /// <summary>A skill as the run uses it: run skills at their level (SkillLeveling), meta skills as defined.</summary>
        public static SkillDef RunSkill(ContentDb c, ActiveRun run, string skillId)
        {
            var def = c.Skill(skillId);
            int lv = run != null && run.SkillLevels.TryGetValue(skillId, out var l) ? l : 1;
            return lv > 1 && run.Skills.Contains(skillId) ? SkillLeveling.At(c, def, lv) : def;
        }

        /// <summary>
        /// A level-up of a skill with OnRunStart effects (one-time run effects: awakening slow, loot %, coins, run stats) adds the
        /// difference between the two levels, so a leveled boon is worth exactly its leveled numbers.
        /// </summary>
        private static void ApplyRunStartLevelDelta(CommandContext ctx, ActiveRun run, SkillDef def, int from, int to)
        {
            var c = ctx.Content;
            var a = SkillLeveling.At(c, def, from);
            var b = SkillLeveling.At(c, def, to);
            for (int i = 0; i < def.Triggers.Count; i++)
            {
                var ta = a.Triggers[i]; var tb = b.Triggers[i];
                if (ta.When != TriggerKind.OnRunStart || ta.Param != null) continue;
                switch (ta.Effect)
                {
                    case EffectKind.SlowAwakening: run.AwakeningReductionPct += tb.Value - ta.Value; break;
                    case EffectKind.GainRunCoins: AddCoins(run, (long)Math.Round(tb.Value - ta.Value)); break;
                    case EffectKind.RunStatGrowth:
                        if (ta.Stat != null) run.RunStats.Add(new StatMod(ta.Stat.Stat, tb.Stat.Flat - ta.Stat.Flat, tb.Stat.Percent - ta.Stat.Percent));
                        break;
                }
            }
        }

        private static void GrantRandomSkill(CommandContext ctx, ActiveRun run, Rarity min, int depth, string source)
        {
            var pool = RunDraft.Eligible(ctx.Content, run);
            // a new skill when one is left (owned skills would only level up)
            var fresh = pool.FindAll(s => !run.Skills.Contains(s.Id));
            if (fresh.Count > 0) pool = fresh;
            var cands = pool.FindAll(s => s.Rarity >= min);
            if (cands.Count == 0) cands = pool;
            if (cands.Count == 0) { GainCoins(run, ctx.Content.RunTuning.DraftEmptyCoins); return; }
            GrantSkill(ctx, run, cands[run.Rng.Range(0, cands.Count)].Id, depth, source);
        }

        /// <summary>Skills and perks gained this run (every new skill, skill level and stat perk; HUD "Skills n").</summary>
        public static int BuildSize(ActiveRun run) => run == null ? 0 : run.Gains.Count;

        /// <summary>Mythic choice after a beaten miniboss (RunTuning.MythicChoices Mythic skills; coins if none is left).</summary>
        private static void OpenMythicDraft(CommandContext ctx, ActiveRun run)
        {
            var offer = RunDraft.GenerateMythic(ctx.Content, run, run.Rng);
            MaybeOfferSignature(ctx, run, offer);
            if (offer.Count == 0)
            {
                run.PendingMythicDrafts--;
                GainCoins(run, ctx.Content.RunTuning.MythicEmptyCoins);
                return;
            }
            run.DraftOffer.Clear();
            run.DraftOffer.AddRange(offer);
            run.MythicDraft = true;
            run.Phase = RunPhase.Draft;
            ctx.Emit("run_mythic_draft", string.Join(",", offer));
        }

        /// <summary>An event's skill choice: pick 1 of 3 skills of its rarity (coins if none is left).</summary>
        private static void OpenRarityDraft(CommandContext ctx, ActiveRun run)
        {
            var rarity = (Rarity)run.PendingRarityDrafts[0];
            var offer = RunDraft.GenerateOfRarity(ctx.Content, run, run.Rng, rarity);
            if (offer.Count == 0)
            {
                run.PendingRarityDrafts.RemoveAt(0);
                GainCoins(run, ctx.Content.RunTuning.DraftEmptyCoins);
                return;
            }
            run.DraftOffer.Clear();
            run.DraftOffer.AddRange(offer);
            run.MythicDraft = false;
            run.RarityDraft = (int)rarity;
            run.Phase = RunPhase.Draft;
            ctx.Emit("run_rarity_draft", rarity.ToString(), string.Join(",", offer));
        }

        private static void OpenDraft(CommandContext ctx, ActiveRun run)
        {
            var offer = RunDraft.Generate(ctx.Content, run, run.Rng);
            if (offer.Count == 0)
            {
                run.PendingDrafts--;
                GainCoins(run, ctx.Content.RunTuning.DraftEmptyCoins);
                return;
            }
            run.DraftOffer.Clear();
            run.DraftOffer.AddRange(offer);
            run.MythicDraft = false;
            run.Phase = RunPhase.Draft;
            ctx.Emit("run_draft", string.Join(",", offer));
        }

        // ---- events ---------------------------------------------------------------------------

        /// <summary>The run may still offer an account-loot opportunity (RunTuning.MaxAccountLootOffersPerRun).</summary>
        public static bool AccountLootOfferLeft(ContentDb c, ActiveRun run) => run.AccountLootOffers < c.RunTuning.MaxAccountLootOffersPerRun;

        /// <summary>An event with an option that moves the boss's awakening meter or its pace (left out of fixed-path levels).</summary>
        public static bool TouchesAwakening(ContentDb c, string eventId)
        {
            if (eventId == null || !c.RunEvents.TryGetValue(eventId, out var ev)) return false;
            foreach (var o in ev.Options)
                foreach (var oc in o.Outcomes)
                    foreach (var e in oc.Effects)
                        if (e.Kind == RunEffectKind.Meter || e.Kind == RunEffectKind.AwakenRatePct) return true;
            return false;
        }

        private static bool IsAccountLootEvent(ContentDb c, string eventId) =>
            eventId != null && c.RunEvents.TryGetValue(eventId, out var ev) && ev.GrantsAccountLoot();

        /// <summary>The rare Resonance event: pick 1 of 2 unowned signatures, or take coins (skill redesign, several signatures).</summary>
        public const string ResonanceEvent = "resonance";

        /// <summary>
        /// The event a Strange Signal tile draws. Main campaign levels: <see cref="RunTuning.BiomeEventPct"/> % one of the level
        /// biome's events (<see cref="PickBiomeEvent"/>), else (or once they are used up) a shared event by weight. No drawn
        /// event repeats within a run (ActiveRun.EventsSeen). Other modes draw shared events only.
        /// </summary>
        public static string PickRandomEvent(ContentDb c, ActiveRun run)
        {
            var level = Level(c, run);
            if (level.Biome != null && c.BiomeEvents.ContainsKey(level.Biome) && run.Rng.NextDouble() * 100 < c.RunTuning.BiomeEventPct)
            {
                string biome = PickBiomeEvent(c, run, level.Biome);
                if (biome != null) return biome;
            }
            bool lootLeft = AccountLootOfferLeft(c, run);
            var w = new double[c.RandomRunEvents.Count];
            bool sigLeft = level.SignatureChoice && FindableSignatures(c, run).Count > 0; // no Resonance before the signature unlock
            for (int i = 0; i < w.Length; i++)
            {
                string id = c.RandomRunEvents[i].Id;
                w[i] = !lootLeft && IsAccountLootEvent(c, id) ? 0
                    : run.Shape == BoardShape.Fixed && TouchesAwakening(c, id) ? 0
                    : !sigLeft && id == ResonanceEvent ? 0
                    : run.EventsSeen.Contains(id) ? 0 : c.RandomRunEvents[i].Weight;
            }
            int idx = run.Rng.PickWeighted(w);
            return idx < 0 ? null : c.RandomRunEvents[idx].Id;
        }

        /// <summary>
        /// One of the biome's events not seen this run: its four events weigh 1 each, its Rite <see cref="RunTuning.RiteWeight"/>
        /// and only while <see cref="RiteOpen"/>; account-loot events only while the run has an opportunity left. Null = none left.
        /// </summary>
        public static string PickBiomeEvent(ContentDb c, ActiveRun run, string biome)
        {
            var ids = BiomeEventCandidates(c, run, biome, out var weights);
            int idx = ids.Count == 0 ? -1 : run.Rng.PickWeighted(weights.ToArray());
            return idx < 0 ? null : ids[idx];
        }

        /// <summary>The biome events a tile could draw now and their weights (pure; see <see cref="PickBiomeEvent"/>).</summary>
        public static List<string> BiomeEventCandidates(ContentDb c, ActiveRun run, string biome, out List<double> weights)
        {
            var ids = new List<string>();
            var ws = new List<double>();
            weights = ws;
            if (biome == null || !c.BiomeEvents.TryGetValue(biome, out var list)) return ids;
            bool lootLeft = AccountLootOfferLeft(c, run);
            void Add(string id, double w)
            {
                if (id == null || run.EventsSeen.Contains(id) || !lootLeft && IsAccountLootEvent(c, id)) return;
                if (run.Shape == BoardShape.Fixed && TouchesAwakening(c, id)) return; // no awakening clock on a fixed path
                ids.Add(id);
                ws.Add(w);
            }
            foreach (var id in list) Add(id, 1);
            if (c.BiomeRites.TryGetValue(biome, out var rite) && RiteOpen(c, run)) Add(rite, c.RunTuning.RiteWeight);
            return ids;
        }

        /// <summary>
        /// A Rite is only drawn in the first half of the run, so its effect still has a boss to matter for: fewer than half of
        /// the rolls the HUD expects until the boss ("Roll n/N", <see cref="BossRollEstimate"/>) are used.
        /// </summary>
        public static bool RiteOpen(ContentDb c, ActiveRun run) => !run.BossFought && run.Rolls * 2 < BossRollEstimate(c, run);

        /// <summary>
        /// The owned run skills a Rite Offering may take: skills of <paramref name="family"/> (None = no synergy), never a
        /// signature, in the order gained. Empty = the option is hidden.
        /// </summary>
        public static List<string> OfferChoices(ContentDb c, ActiveRun run, SkillFamily family)
        {
            var list = new List<string>();
            if (run == null) return list;
            var sigs = Signatures(run);
            foreach (var id in run.Skills)
            {
                var s = c.Skill(id);
                if (s == null || s.Signature || sigs.Contains(id) || s.Family != family) continue;
                list.Add(id);
            }
            return list;
        }

        /// <summary>Whether an option can be shown / chosen now: an Offering needs an owned skill to give up.</summary>
        public static bool OptionAvailable(ContentDb c, ActiveRun run, EventOption o)
        {
            if (o == null || (o.Offering && OfferChoices(c, run, o.OfferFamily).Count == 0)) return false;
            // an event that offers only some of its options (the Treasure Pod: one price + Leave)
            if (run.EventOffer.Count > 0 && run.EventId != null && c.RunEvents.TryGetValue(run.EventId, out var ev))
            {
                int i = ev.Options.IndexOf(o);
                if (i >= 0 && !run.EventOffer.Contains(i)) return false;
            }
            return true;
        }

        /// <summary>Events that offer one of their options (rolled) and their default (Leave): owner 2026-12-03, the Treasure Pod.</summary>
        public static readonly HashSet<string> SingleOfferEvents = new HashSet<string> { "treasure_pod" };

        /// <summary>A biome chest's chapter-scaled range (min, max) of its currency on the run's level (RunTuning.BiomeChestRange).</summary>
        public static long[] BiomeChestRange(ContentDb c, LevelDef level, string currency)
        {
            if (!c.RunTuning.BiomeChestRange.TryGetValue(currency ?? "", out var r)) return new long[] { 0, 0 };
            long s = level != null && level.Number > 0 && c.Portal(level.PortalId)?.Kind == PortalKind.Main
                ? Math.Max(1, (long)Math.Round(c.MainRewardScale(c.Campaign.ChapterOf(level.Number)))) : 1;
            return new[] { NiceAmount(r[0] * s), NiceAmount(r[1] * s) };
        }

        /// <summary>Rolls one biome chest of the currency (run stream), rounded like loot.</summary>
        private static long RollBiomeChest(ContentDb c, ActiveRun run, string currency)
        {
            var r = BiomeChestRange(c, Level(c, run), currency);
            if (r[1] <= 0) return 0;
            long roll = r[1] > r[0] ? r[0] + run.Rng.Range(0, (int)(r[1] - r[0] + 1)) : r[0];
            return Math.Max(1, NiceAmount(roll));
        }

        public const string BiomeChestParam = "biome_chest";

        private static void OpenEvent(CommandContext ctx, ActiveRun run, string eventId, RunTile tile)
        {
            var c = ctx.Content;
            if (eventId == null || !c.RunEvents.TryGetValue(eventId, out var ev)) { Consume(c, run, tile, TileDefOf(c, tile)); return; }
            if (ev.Negative && TrySkipNegative(ctx, run))
            {
                // shown, not silently skipped: the result screen says the boon kept it away
                Consume(c, run, tile, TileDefOf(c, tile));
                var shielded = new RunOutcome { Source = OutcomeSource(c, ev.Id, TileDefOf(c, tile)), EventId = ev.Id, Title = ev.Name, Choice = "Avoided", Text = "Your boon shields you from misfortune.",
                    Show = OutcomeShow.Popups, Toast = "Boon: " + ev.Name + " avoided" };
                PublishOutcome(ctx, run, shielded);
                return;
            }
            if (ev.GrantsAccountLoot())
            {
                // Account loot is rare: a few risky opportunities per run. Chests ahead become supply caches once they are
                // used up (RetireTreasures); an account-loot event drawn after that shows that it is empty.
                if (!AccountLootOfferLeft(c, run))
                {
                    ctx.Emit("run_cache_empty", eventId);
                    Consume(c, run, tile, TileDefOf(c, tile));
                    var empty = new RunOutcome { Source = OutcomeSource(c, ev.Id, TileDefOf(c, tile)), EventId = ev.Id, Title = ev.Name, Choice = "Empty",
                        Text = "Already looted — this run's " + c.RunTuning.MaxAccountLootOffersPerRun + " account-loot chances are used up.",
                        Show = OutcomeShow.Popups, Toast = "Already looted" };
                    PublishOutcome(ctx, run, empty);
                    return;
                }
                run.AccountLootOffers++;
                if (!AccountLootOfferLeft(c, run)) RetireTreasures(c, run);
            }
            if (eventId == ResonanceEvent)
            {
                // Resonance: two unowned signatures (or coins); without any to find it is an empty site
                run.SignatureChoice.Clear();
                run.SignatureChoice.AddRange(DrawSignatures(c, run, 2));
                if (run.SignatureChoice.Count == 0) { Consume(c, run, tile, TileDefOf(c, tile)); return; }
            }
            run.Phase = RunPhase.Event;
            run.EventId = eventId;
            run.EventTile = tile.Id;
            run.EventOffer.Clear();
            if (SingleOfferEvents.Contains(eventId) && c.RunEvents.TryGetValue(eventId, out var single))
            {
                // a single option (rolled) and Leave, never all at once (owner 2026-12-03)
                var priced = new List<int>();
                for (int i = 0; i < single.Options.Count; i++) if (i != single.DefaultOption) priced.Add(i);
                if (priced.Count > 0) run.EventOffer.Add(priced[run.Rng.Fork("offer:" + eventId + ":" + tile.Id).Range(0, priced.Count)]); // a fork: the run's stream is not consumed
                run.EventOffer.Add(single.DefaultOption);
            }
            ctx.Emit("run_event", eventId);
        }

        private static bool CanAffordOption(ActiveRun run, EventOption o) => run.Coins >= o.CoinCost;

        /// <summary>
        /// Why an option would do nothing now, else null: "HP already full" for a pure heal (campfire Rest, the medic's tonic)
        /// at full HP. The client shows it on the button instead of resolving to nothing (event outcome rules).
        /// </summary>
        public static string OptionUselessReason(ActiveRun run, EventOption o)
        {
            if (run == null || o == null || o.Outcomes.Count != 1) return null;
            bool heal = false;
            foreach (var fx in o.Outcomes[0].Effects)
            {
                if (fx.Kind == RunEffectKind.HealPct) heal = true;
                else if (fx.Kind != RunEffectKind.StrengthenEnemies) return null;
            }
            return heal && run.WormMaxHp > 0 && run.WormHp >= run.WormMaxHp - 0.5 ? "HP already full" : null;
        }

        private static void ChooseEventOption(CommandContext ctx, ActiveRun run, int index, string trainSkill = null)
        {
            var c = ctx.Content;
            Require(run.Phase == RunPhase.Event && run.EventId != null, "no event open");
            var ev = c.RunEvents[run.EventId];
            Require(index >= 0 && index < ev.Options.Count, "invalid option");
            var opt = ev.Options[index];
            Require(CanAffordOption(run, opt), "cannot afford this option");
            Require(OptionAvailable(c, run, opt), "option not offered");
            foreach (var oc in opt.Outcomes)
                foreach (var fx in oc.Effects)
                    if (fx.Kind == RunEffectKind.GainSignature)
                        Require(int.TryParse(fx.Param, out var si) && si >= 0 && si < run.SignatureChoice.Count, "no such signature offered");
            string offered = null;
            if (opt.Offering)
            {
                // Rite Offering: the player gives up one owned skill of the synergy (the auto pick: the earliest gained)
                var offer = OfferChoices(c, run, opt.OfferFamily);
                Require(offer.Count > 0, "no skill to offer");
                offered = string.IsNullOrEmpty(trainSkill) ? offer[0] : trainSkill;
                Require(offer.Contains(offered), "skill cannot be offered");
                trainSkill = null;
            }
            else if (!string.IsNullOrEmpty(trainSkill))
            {
                Require(ImprovesSkill(opt), "this option improves no skill");
                Require(TrainChoices(c, run).Contains(trainSkill), "skill cannot be improved");
            }
            var before = Snap.WithTiles(run);
            run.Coins -= opt.CoinCost;
            if (offered != null)
            {
                ForgetSkill(ctx, run, offered);
                RefreshMaxHp(c, run);
            }
            var weights = new double[opt.Outcomes.Count];
            double total = 0;
            for (int i = 0; i < weights.Length; i++) { weights[i] = opt.Outcomes[i].Weight; total += weights[i]; }
            int oi = run.Rng.PickWeighted(weights);
            var outcome = oi >= 0 ? opt.Outcomes[oi] : null;

            var tile = run.EventTile >= 0 ? run.Tiles[run.EventTile] : null;
            var tileDef = tile != null ? TileDefOf(c, tile) : null;
            var result = new RunOutcome
            {
                Source = OutcomeSource(c, ev.Id, tileDef),
                EventId = ev.Id, Title = ev.Name, Choice = opt.Text, Chance = opt.Outcomes.Count > 1,
                SuccessChancePct = total > 0 && weights.Length > 0 ? 100.0 * weights[0] / total : 100, Success = oi <= 0,
            };
            int eventTileId = run.EventTile;
            run.Phase = RunPhase.AwaitRoll;
            run.EventId = null;
            run.EventTile = -1;
            run.LastEventText = outcome != null ? outcome.Text : null;
            ctx.State.Count("run_events_resolved");
            ctx.Emit("run_event_outcome", ev.Id, index.ToString(), oi.ToString());
            if (tile != null) Consume(c, run, tile, TileDefOf(c, tile));
            bool shielded = false;
            if (outcome != null)
            {
                if (IsNegativeOutcome(outcome) && TrySkipNegative(ctx, run)) { run.LastEventText = "Your boon shields you from misfortune."; shielded = true; }
                else
                {
                    ApplyEffects(ctx, run, outcome.Effects, eventTileId, trainSkill);
                }
            }
            result.Text = run.LastEventText;
            before.Diff(ctx.Content, run, result.Lines);
            PresentEvent(run, result, outcome, shielded);
            if (result.Show == OutcomeShow.Revive)
            {
                // a lost fight: not the win text; the revive retries it and publishes the result then (with the follow-ups)
                run.DefeatOutcome = new RunOutcome
                {
                    Source = result.Source, EventId = result.EventId, Title = result.Title, Choice = result.Choice, Text = result.Text,
                    Chance = result.Chance, SuccessChancePct = result.SuccessChancePct, Success = result.Success,
                };
                result.Text = LostFightText(outcome);
            }
            PublishOutcome(ctx, run, result);
            Continue(ctx, run);
        }

        /// <summary>The text of a lost event fight (the revive screen shows it; never the win text).</summary>
        public static string LostFightText(EventOutcome oc)
        {
            int i = oc != null ? oc.Effects.FindIndex(fx => fx.Kind == RunEffectKind.Battle) : -1;
            bool reward = i >= 0 && i < oc.Effects.Count - 1;
            return reward ? "Beaten! Win the retry to claim the reward." : "Beaten! Win the retry to go on.";
        }

        /// <summary>"treasure" / "campfire" for tile-bound events (by the tile, else by the tile kind that hosts the event), else "event".</summary>
        private static string OutcomeSource(ContentDb c, string eventId, TileDef tile)
        {
            TileCategory? cat = tile != null && (tile.Category == TileCategory.Treasure || tile.Category == TileCategory.Campfire) ? tile.Category : (TileCategory?)null;
            if (cat == null)
                foreach (var d in c.BoardTiles.Values)
                    if (d.EventId == eventId) { cat = d.Category; break; }
            return cat == TileCategory.Treasure ? "treasure" : cat == TileCategory.Campfire ? "campfire" : "event";
        }

        /// <summary>An outcome whose effects are all harmful (skippable by "skip negative events" boons).</summary>
        public static bool IsNegativeOutcome(EventOutcome o)
        {
            if (o.Effects.Count == 0) return false;
            foreach (var e in o.Effects)
            {
                bool bad;
                switch (e.Kind)
                {
                    case RunEffectKind.DamagePct: case RunEffectKind.Battle: case RunEffectKind.LoseRandomSkill: bad = true; break;
                    case RunEffectKind.StrengthenEnemies: bad = e.Value > 0; break; // negative: the enemies ahead are weakened (Rites)
                    case RunEffectKind.StatPercent: bad = e.Value < 0; break;
                    case RunEffectKind.Coins: bad = e.Value < 0; break;
                    case RunEffectKind.Meter: case RunEffectKind.AwakenRatePct: bad = e.Value > 0; break;
                    case RunEffectKind.BossStatPct: case RunEffectKind.Danger: bad = e.Value > 0; break;
                    default: bad = false; break;
                }
                if (!bad) return false;
            }
            return true;
        }

        private static void ApplyEffects(CommandContext ctx, ActiveRun run, List<RunEffect> effects, int originTile, string trainSkill = null)
        {
            var c = ctx.Content;
            for (int i = 0; i < effects.Count; i++)
            {
                var e = effects[i];
                switch (e.Kind)
                {
                    case RunEffectKind.Coins: AddCoins(run, (long)e.Value); break;
                    case RunEffectKind.HealPct: HealWorm(c, run, e.Value); break;
                    case RunEffectKind.DamagePct: DamageWorm(run, e.Value); break;
                    case RunEffectKind.StatPercent: run.RunStats.Add(StatMod.Bonus(e.Stat, e.Value)); RefreshMaxHp(c, run); break;
                    case RunEffectKind.GainSkill: run.PendingRarityDrafts.Add((int)e.MinRarity); break; // a pick of 3 of that rarity (owner, 2026-12-01)
                    case RunEffectKind.GainSpecificSkill: GrantSkill(ctx, run, e.Param, 0, "event"); break;
                    case RunEffectKind.GainSignature:
                    {
                        int.TryParse(e.Param, out var si);
                        if (si >= 0 && si < run.SignatureChoice.Count && !run.Skills.Contains(run.SignatureChoice[si])
                            && Signatures(run).Count < c.RunTuning.MaxSignatures) AddSignature(ctx, run, run.SignatureChoice[si], "event");
                        run.SignatureChoice.Clear();
                        break;
                    }
                    case RunEffectKind.UpgradeSkill:
                        if (e.Param == RandomSkillParam) TrainRandomSkill(ctx, run);
                        else { TrainSkill(ctx, run, trainSkill); trainSkill = null; }
                        break;
                    case RunEffectKind.LoseRandomSkill:
                    {
                        var sigs = Signatures(run);
                        var losable = run.Skills.FindAll(id => !sigs.Contains(id) && (c.Skill(id) == null || !c.Skill(id).Signature)); // signatures are never lost
                        if (losable.Count > 0)
                        {
                            string lost = losable[run.Rng.Range(0, losable.Count)];
                            run.SkillLevels.Remove(lost);
                            run.Skills.Remove(lost);
                            UpdateSignature(ctx, run);
                        }
                        RefreshMaxHp(c, run);
                    }
                        break;
                    case RunEffectKind.Loot: AddLoot(ctx, run, Math.Max(1, (int)e.Value)); break;
                    case RunEffectKind.PendingReward:
                        if (e.Reward == null) break;
                        if (e.Param == BiomeChestParam)
                        {
                            // a biome chest: one level-scaled roll of its resource
                            long amount = RollBiomeChest(c, run, e.Reward.Id);
                            if (amount > 0) { run.BiomeChestLoot.Add(run.PendingLoot.Count); run.PendingLoot.Add(Reward.Cur(e.Reward.Id, amount)); run.Danger++; }
                        }
                        else { run.PendingLoot.Add(new Reward(e.Reward.Kind, e.Reward.Id, e.Reward.Amount, e.Reward.Rarity)); run.Danger++; }
                        break;
                    case RunEffectKind.BossStatPct:
                        if (e.Param == BossAtkParam) run.BossAtkPct += e.Value;
                        else if (e.Param == BossHpParam) run.BossHpPct += e.Value;
                        else run.BossStatPct += e.Value;
                        break;
                    case RunEffectKind.Meter: AddAwakening(ctx, run, e.Value); break;
                    case RunEffectKind.Danger: run.Danger = Math.Max(0, run.Danger + (int)e.Value); break;
                    case RunEffectKind.AwakenRatePct: run.AwakeningReductionPct -= e.Value; break;
                    case RunEffectKind.StrengthenEnemies:
                    {
                        int origin = originTile >= 0 ? originTile : run.Position;
                        foreach (var id in RunBoard.Ahead(run.Tiles, origin, c.RunTuning.CampfireRadius))
                        {
                            var cat = TileDefOf(c, run.Tiles[id]).Category;
                            if (cat == TileCategory.Enemy || cat == TileCategory.Elite || cat == TileCategory.Miniboss) run.Tiles[id].BonusPct += e.Value;
                        }
                        break;
                    }
                    case RunEffectKind.Battle:
                    {
                        string p = e.Param ?? "enemy";
                        bool isId = c.Enemies.ContainsKey(p);
                        var enemies = EnemiesFor(c, run, isId ? "id" : p, isId ? p : null, 2, e.Value);
                        RewardsFor(c, enemies, 2, out int xp, out long coins);
                        var rest = effects.GetRange(i + 1, effects.Count - i - 1);
                        if (!Fight(ctx, run, enemies, "event", xp, coins, rest)) return;
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// True if one of the option's outcomes improves a skill of the player's choice (campfire Train, shrine): the player picks
        /// which. A random improvement (<see cref="RandomSkillParam"/>: Wishing Well, Fairy Ring) has no picker.
        /// </summary>
        public static bool ImprovesSkill(EventOption o)
        {
            if (o == null) return false;
            foreach (var oc in o.Outcomes)
                foreach (var fx in oc.Effects)
                    if (fx.Kind == RunEffectKind.UpgradeSkill && fx.Param != RandomSkillParam) return true;
            return false;
        }

        /// <summary>UpgradeSkill param: improve a random trainable skill (no picker).</summary>
        public const string RandomSkillParam = "random";
        /// <summary>BossStatPct params: only the boss's ATK / HP (Rites, "boss +10% ATK" prices).</summary>
        public const string BossAtkParam = "atk", BossHpParam = "hp";

        /// <summary>Improves a random owned skill that can improve (run stream; coins like an empty Train when none can).</summary>
        private static void TrainRandomSkill(CommandContext ctx, ActiveRun run)
        {
            var c = ctx.Content;
            var all = new List<string>();
            foreach (var id in run.Skills) if (TrainTarget(c, run, id) != null) all.Add(id);
            if (all.Count == 0) { GainCoins(run, c.RunTuning.DraftEmptyCoins); return; }
            string owned = all[run.Rng.Range(0, all.Count)];
            GrantSkill(ctx, run, TrainTarget(c, run, owned), 0, "event");
        }

        /// <summary>
        /// The owned skills a campfire Train (or a shrine) offers (at most RunTuning.TrainChoices, the lowest levels first, the
        /// earliest gained on ties): a skill below its max level
        /// levels up; a chain's lower tier turns into its upgrade (<see cref="TrainTarget"/>). Signatures (they level by
        /// awakening only) and maxed skills are not listed.
        /// </summary>
        public static List<string> TrainChoices(ContentDb c, ActiveRun run)
        {
            var all = new List<string>();
            foreach (var id in run.Skills)
                if (TrainTarget(c, run, id) != null) all.Add(id);
            // at most RunTuning.TrainChoices (run UI glitches #16: 3 cards): the lowest levels first, the earliest gained on ties
            var list = new List<string>();
            int n = Math.Max(1, c.RunTuning.TrainChoices);
            while (list.Count < n && all.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < all.Count; i++) if (RunDraft.Level(run, all[i]) < RunDraft.Level(run, all[best])) best = i;
                list.Add(all[best]);
                all.RemoveAt(best);
            }
            return list;
        }

        /// <summary>What training an owned skill gives: the skill itself one level up, or its chain upgrade; null = cannot be improved.</summary>
        public static string TrainTarget(ContentDb c, ActiveRun run, string ownedId)
        {
            var s = c.Skill(ownedId);
            if (s == null || s.Signature || !run.Skills.Contains(ownedId)) return null;
            if (RunDraft.CanLevelUp(c, run, s)) return ownedId;
            foreach (var id in RunDraft.SortedSkillIds(c))
            {
                var u = c.Skills[id];
                if (u.UpgradesFrom == ownedId && RunDraft.IsEligible(c, run, u)) return id;
            }
            return null;
        }

        /// <summary>The default Train pick (auto mode, bots, a command without a skill): the lowest-level choice, the earliest gained on ties.</summary>
        public static string TrainAutoPick(ContentDb c, ActiveRun run)
        {
            string best = null;
            int bestLv = int.MaxValue;
            foreach (var id in TrainChoices(c, run))
            {
                int lv = RunDraft.Level(run, id);
                if (lv < bestLv) { best = id; bestLv = lv; }
            }
            return best;
        }

        /// <summary>Campfire Train / shrine: improves the chosen owned skill (default: <see cref="TrainAutoPick"/>); nothing to improve = coins.</summary>
        private static void TrainSkill(CommandContext ctx, ActiveRun run, string chosen)
        {
            var c = ctx.Content;
            string owned = !string.IsNullOrEmpty(chosen) ? chosen : TrainAutoPick(c, run);
            string target = owned != null ? TrainTarget(c, run, owned) : null;
            if (target == null) { GainCoins(run, c.RunTuning.DraftEmptyCoins); return; }
            GrantSkill(ctx, run, target, 0, "event");
        }

        // ---- shops ----------------------------------------------------------------------------

        private static ShopTableDef ShopTable(ContentDb c, ActiveRun run)
        {
            var level = Level(c, run);
            return level.ShopTableId != null && c.RunShopTables.TryGetValue(level.ShopTableId, out var t) ? t : c.RunShopTables["shop_standard"];
        }

        private static void OpenShop(CommandContext ctx, ActiveRun run)
        {
            run.ShopRerolls = 0; // rerolls count per visit: each new shop's reroll starts at the base price
            FillShop(ctx.Content, run);
            run.ShopsVisited++;
            run.Phase = RunPhase.Shop;
            ctx.Emit("run_shop");
        }

        /// <summary>
        /// Fills the shop: <see cref="ShopTableDef.SkillOffers"/> skills, then the support offers on top (the heal while hurt, the
        /// stat perks). A reroll (<paramref name="reroll"/>) draws new skills and new stat perks (playtest 0.1.359: the perk stayed
        /// the same; a perk is redrawn, another stat than before when one is left; owner 2026-12-04: bought perks too, so they can
        /// be bought again). The heal stays as it is (it is one fixed offer, a reroll could only draw it again; a bought heal stays sold).
        /// </summary>
        private static void FillShop(ContentDb c, ActiveRun run, bool reroll = false)
        {
            var table = ShopTable(c, run);
            var kept = reroll ? run.Shop.FindAll(o => o.Kind == ShopOfferKind.Heal) : null;
            var oldPerks = reroll ? run.Shop.FindAll(o => o.Kind == ShopOfferKind.Stat) : null;
            run.Shop.Clear();
            var pool = RunDraft.Eligible(c, run);
            long cheapest = CheapestSkillPrice(table);
            for (int i = 0; i < table.SkillOffers && pool.Count > 0; i++)
            {
                // The run's first shop (before any reroll) leads with a skill at the cheapest price: the start coins buy it.
                bool cheapSlot = i == 0 && run.ShopsVisited == 0 && run.ShopRerolls == 0;
                var w = new double[pool.Count];
                for (int k = 0; k < pool.Count; k++)
                {
                    w[k] = RunDraft.OfferWeight(c, run, pool[k], table.RarityWeights.TryGetValue(pool[k].Rarity, out var x) ? x : 1);
                    if (cheapSlot && (table.SkillPrices.TryGetValue(pool[k].Rarity, out var pr) ? pr : 50) > cheapest) w[k] = 0;
                }
                if (cheapSlot && Array.TrueForAll(w, v => v <= 0)) // no cheap skill left in the pool: any skill
                    for (int k = 0; k < pool.Count; k++) w[k] = RunDraft.OfferWeight(c, run, pool[k], table.RarityWeights.TryGetValue(pool[k].Rarity, out var x) ? x : 1);
                int idx = run.Rng.PickWeighted(w);
                if (idx < 0) break;
                var s = pool[idx];
                pool.RemoveAt(idx);
                run.Shop.Add(new ShopOffer { Kind = ShopOfferKind.Skill, SkillId = s.Id, Price = table.SkillPrices.TryGetValue(s.Rarity, out var p) ? p : 50 });
            }
            ApplySale(table, run);
            if (kept != null)
            {
                // a reroll: the heal as it was, every stat perk drawn again (a bought one is for sale again)
                foreach (var o in kept) run.Shop.Add(o);
                AddStatPerks(table, run, oldPerks.Count, oldPerks);
                return;
            }
            // support offers on top of the skills (playtest 0.1.325): the heal while the worm is hurt, and always the stat perks
            if (run.WormHp < run.WormMaxHp * table.HealOfferBelowPct / 100.0)
                run.Shop.Add(new ShopOffer { Kind = ShopOfferKind.Heal, Value = table.HealPct, Price = table.HealPrice });
            AddStatPerks(table, run, table.StatPerkOffers, null);
        }

        /// <summary>
        /// Draws <paramref name="count"/> stat perks from the table, never one the shop already shows; a reroll leaves out the
        /// perks it replaces (<paramref name="replaced"/>) while other stats are left, so the reroll visibly changes the perk.
        /// </summary>
        private static void AddStatPerks(ShopTableDef table, ActiveRun run, int count, List<ShopOffer> replaced)
        {
            bool Same(StatMod a, StatMod b) => a.Stat == b.Stat && a.Flat == b.Flat && a.Percent == b.Percent;
            var stats = new List<StatMod>(table.StatOffers);
            stats.RemoveAll(m => run.Shop.Exists(o => o.Kind == ShopOfferKind.Stat && o.Stat != null && Same(o.Stat, m)));
            if (replaced != null && stats.Count > count)
            {
                var fresh = stats.FindAll(m => !replaced.Exists(o => o.Stat != null && Same(o.Stat, m)));
                if (fresh.Count >= count) stats = fresh;
            }
            for (int i = 0; i < count && stats.Count > 0; i++)
            {
                int k = run.Rng.Range(0, stats.Count);
                var m = stats[k];
                stats.RemoveAt(k);
                run.Shop.Add(new ShopOffer { Kind = ShopOfferKind.Stat, Stat = new StatMod(m.Stat, m.Flat, m.Percent), Value = m.Percent != 0 ? m.Percent : m.Flat, Price = table.StatPrice });
            }
        }

        /// <summary>
        /// SALE: with <see cref="ShopTableDef.SaleChancePct"/> one of the fill's skill offers costs <see cref="ShopTableDef.SalePct"/>
        /// less (ListPrice keeps the old price). Drawn from a forked stream, so the run's own random stream is untouched.
        /// </summary>
        private static void ApplySale(ShopTableDef table, ActiveRun run)
        {
            if (table.SaleChancePct <= 0 || run.Shop.Count == 0) return;
            var rng = run.Rng.Fork("shop_sale:" + run.ShopsVisited + ":" + run.ShopRerolls);
            if (rng.NextDouble() * 100 >= table.SaleChancePct) return;
            var o = run.Shop[rng.Range(0, run.Shop.Count)];
            o.ListPrice = o.Price;
            o.Price = Math.Max(1, (long)Math.Round(o.Price * (1 - table.SalePct / 100)));
        }

        // ---- completion -----------------------------------------------------------------------

        /// <summary>Mutable progress record of a level (an archived level is re-opened from its archive flags).</summary>
        private static LevelProgress GetProgress(ContentDb c, GameState s, string levelId)
        {
            if (!s.Run.Levels.TryGetValue(levelId, out var p)) { p = Archived(s, c, levelId) ?? new LevelProgress(); s.Run.Levels[levelId] = p; }
            while (p.Feats.Count < 3) p.Feats.Add(false);
            return p;
        }

        /// <summary>Ends the run. Won: pays pending loot + completion rewards (modifiers applied). Lost: everything pending is lost.</summary>
        private static void Finish(CommandContext ctx, ActiveRun run, bool won)
        {
            var c = ctx.Content; var s = ctx.State;
            var level = Level(c, run);
            var portal = c.Portal(run.PortalId);
            var summary = new RunSummary { RunId = run.RunId, LevelId = run.LevelId, Mode = run.Mode, Won = won, Rolls = run.Rolls, Level = run.Level, Floors = run.Floor, LastBattle = run.LastBattle, LastBattleLog = run.LastBattleLog,
                AccountLootOffers = run.AccountLootOffers, AccountLootDrops = run.PendingLoot.Count, XpTotal = run.XpTotal,
                Gains = new List<RunGain>(run.Gains), Minibosses = run.MinibossesDefeated, ShopBuys = run.ShopBuys };
            if (won)
            {
                double modeMult = level.RewardMultiplier * (run.Mode == RunMode.Overcharged ? portal.OverchargedRewardMultiplier : 1);
                double biomassMult = BiomassSurge(ctx, run, summary);
                var rewards = new List<Reward>();
                var sources = new List<string>();
                var biomeLines = new List<bool>();
                // Biome reward: the level's biome resource ×BiomeRewardMult (completion, completion rolls, run loot incl. reward
                // chests); the Biomass surge multiplies after it. Never: Diamonds, Crates, Signals, Schematics, milestones, parts, feats.
                bool IsBiome(Reward r) => r.Kind == RewardKinds.Currency && level.BiomeResource != null && r.Id == level.BiomeResource;
                double Mult(Reward r, bool chest) => modeMult * (r.Id == Currencies.Biomass ? biomassMult : 1) * (IsBiome(r) && !chest ? c.Campaign.BiomeRewardMult : 1);
                void Add(Reward r, string source, bool chest = false) { rewards.Add(Scaled(r, Mult(r, chest))); sources.Add(source); biomeLines.Add(IsBiome(r)); }
                // event biome chests already roll the doubled amount (RunTuning.BiomeChestRange): never doubled twice
                for (int i = 0; i < run.PendingLoot.Count; i++) Add(run.PendingLoot[i], RunRewardLine.RunLoot, run.BiomeChestLoot.Contains(i));
                if (run.Mode != RunMode.Burrow && run.Mode != RunMode.Invasion)
                {
                    RollRareDrops(level, run);
                    foreach (var r in level.CompletionRewards) Add(r, RunRewardLine.Completion);
                    var before = run.PendingLoot.Count;
                    for (int i = 0; i < level.CompletionLootRolls; i++) RollLoot(c, run, false);
                    for (int i = before; i < run.PendingLoot.Count; i++) Add(run.PendingLoot[i], RunRewardLine.CompletionRoll);
                    // a biome resource without a completion line: one guaranteed roll of it (then ×2 like the rest)
                    if (level.BiomeRollMax > 0)
                    {
                        long amount = level.BiomeRollMin + (level.BiomeRollMax > level.BiomeRollMin ? run.Rng.Range(0, (int)(level.BiomeRollMax - level.BiomeRollMin + 1)) : 0);
                        Add(Reward.Cur(level.BiomeResource, amount), RunRewardLine.CompletionRoll);
                    }
                }

                if (run.Mode == RunMode.Invasion) InvasionScored(ctx, run); // fled or the boss beaten: no level progress
                if (run.Mode != RunMode.Burrow && run.Mode != RunMode.Invasion)
                {
                    var p = GetProgress(c, s, run.LevelId);
                    bool firstClear = run.Mode == RunMode.Overcharged ? !p.OverchargedCleared : !p.Cleared;
                    if (run.Mode == RunMode.Overcharged) p.OverchargedCleared = true; else p.Cleared = true;
                    p.Clears++;
                    if (firstClear) s.Count("levels_cleared");
                    // Global main level number (1, 2, 3, …): Meta's feature gates read main_level_max.
                    if (run.Mode == RunMode.Normal) ProgressionUtil.CountMax(s, Requirements.MainLevelCounter, MainLevelNumber(c, run.LevelId));
                    if (run.Mode == RunMode.DarkSide) ProgressionUtil.CountMax(s, DarkSideMaxCounter, level.Number);
                    // Endless campaign milestones (chest every 10 levels, bonus chest every 50): first Normal clear only.
                    if (firstClear && run.Mode == RunMode.Normal && level.FirstClearRewards.Count > 0)
                    {
                        foreach (var r in level.FirstClearRewards) { rewards.Add(new Reward(r.Kind, r.Id, r.Amount, r.Rarity)); sources.Add(RunRewardLine.Milestone); biomeLines.Add(false); }
                        s.Count("milestone_chests");
                        ctx.Emit("run_milestone", run.LevelId, level.Number.ToString());
                    }
                    // parts v2: the boss's first clear gives one random Rare or Epic part
                    if (firstClear && run.Mode == RunMode.Normal && level.FirstClearPart)
                    {
                        bool epic = run.Rng.NextDouble() * 100 < c.Campaign.FirstClearEpicPartPct;
                        rewards.Add(new Reward(RewardKinds.Part, RewardWildcard.Any, 1, (int)(epic ? Rarity.Epic : Rarity.Rare)));
                        sources.Add(RunRewardLine.Milestone);
                        biomeLines.Add(false);
                    }
                    bool[] feats =
                    {
                        true,
                        run.WormMaxHp > 0 && run.WormHp / run.WormMaxHp * 100.0 >= level.FeatHpPct,
                        run.BossRounds > 0 && run.BossRounds <= level.FeatBossRounds,
                    };
                    for (int i = 0; i < 3; i++)
                    {
                        if (!feats[i] || p.Feats[i]) continue;
                        p.Feats[i] = true;
                        summary.NewFeats.Add(i);
                        s.Count("run_feats_earned");
                        rewards.Add(Reward.Cur(Currencies.Diamonds, c.RunTuning.FeatDiamonds));
                        sources.Add(RunRewardLine.Feat);
                        biomeLines.Add(false);
                    }
                }
                for (int i = 0; i < rewards.Count; i++) GrantRunReward(ctx, rewards[i], summary, sources[i], biomeLines[i]);
                foreach (var r in run.PendingRare)
                {
                    var got = GrantRolled(ctx, r);
                    if (got == null) { summary.Stashed.Add(new Reward(r.Kind, r.Id, r.Amount, r.Rarity)); continue; } // no use yet: kept for later (RewardGate), shown locked
                    // a random item (wildcard) is shown as what it rolled and is never doubled (owner 2026-12-02)
                    bool doublable = RunRewardLine.IsDoublable(RunRewardLine.RareDrop) && !RewardWildcard.IsWildcard(r);
                    foreach (var g in got)
                    {
                        summary.Granted.Add(new Reward(g.Kind, g.Id, g.Amount, g.Rarity));
                        summary.Rewards.Add(new RunRewardLine { Reward = new Reward(g.Kind, g.Id, g.Amount, g.Rarity), Source = RunRewardLine.RareDrop, Doublable = doublable });
                        if (doublable) summary.Doublable.Add(new Reward(g.Kind, g.Id, g.Amount, g.Rarity));
                    }
                    ctx.Emit("run_rare_drop", r.Kind, r.Id, r.Amount.ToString());
                }
                CompactProgress(s, c);
                s.Count("runs_completed");
                s.Count("runs_completed_" + run.Mode.ToString().ToLowerInvariant());
                ctx.Emit("run_completed", run.RunId, run.LevelId);
                OnboardingSystem.CheckUnlocks(ctx); // features unlocked by this clear show up in this command's events
            }
            else
            {
                s.Count("runs_failed");
                ctx.Emit("run_failed", run.RunId, run.PendingLoot.Count.ToString());
            }
            summary.LongestRolls = RecordRolls(s, run.LevelId, run.Rolls);
            run.Phase = won ? RunPhase.Completed : RunPhase.Failed;
            s.Run.LastSummary = summary;
            s.Run.Active = null;
        }

        /// <summary>Levels whose longest run is kept (the most recently finished ones).</summary>
        public const int LongestRollsKept = 20;

        /// <summary>The most rolls any finished run on this level lasted (0 = none kept).</summary>
        public static int LongestRolls(GameState s, string levelId)
        {
            var e = s.Run.LongestRolls.Find(x => x.LevelId == levelId);
            return e != null ? e.Rolls : 0;
        }

        private static int RecordRolls(GameState s, string levelId, int rolls)
        {
            var list = s.Run.LongestRolls;
            int i = list.FindIndex(x => x.LevelId == levelId);
            var e = i >= 0 ? list[i] : new LevelRolls { LevelId = levelId };
            if (i >= 0) list.RemoveAt(i);
            e.Rolls = Math.Max(e.Rolls, rolls);
            list.Add(e);
            while (list.Count > LongestRollsKept) list.RemoveAt(0);
            return e.Rolls;
        }

        private static Reward Scaled(Reward r, double mult)
        {
            long amount = r.Kind == RewardKinds.Currency ? Math.Max(1, (long)Math.Round(r.Amount * mult)) : r.Amount;
            return new Reward(r.Kind, r.Id, amount, r.Rarity);
        }

        /// <summary>
        /// Applies run_reward modifiers to currencies and grants through the owners' granters (item drops with
        /// Id "*" are resolved to a random def of their rarity by the granter, see RewardWildcard).
        /// </summary>
        private static void GrantRunReward(CommandContext ctx, Reward r, RunSummary summary, string source, bool biome = false)
        {
            // a random item (wildcard) is shown as what it rolled and is never doubled (owner 2026-12-02)
            bool doublable = RunRewardLine.IsDoublable(source) && !RewardWildcard.IsWildcard(r) && r.Kind != RewardKinds.Rune; // a rolled rune stays an item
            var reward = new Reward(r.Kind, r.Id, r.Amount, r.Rarity);
            if (reward.Kind == RewardKinds.Currency)
            {
                double m = ModifierMath.Multiplier(ctx.State.Modifiers, "run_reward:" + reward.Id, ctx.NowMs);
                reward.Amount = Math.Max(0, (long)Math.Round(reward.Amount * m));
            }
            if (reward.Amount <= 0) return;
            var got = GrantRolled(ctx, reward);
            if (got == null) { summary.Stashed.Add(new Reward(reward.Kind, reward.Id, reward.Amount, reward.Rarity)); return; } // no use yet: kept for later (RewardGate), shown locked, not doubled
            // separate copies: Granted totals grow when the rewards are doubled, Doublable / Rewards keep the single amounts
            foreach (var g in got)
            {
                summary.Granted.Add(new Reward(g.Kind, g.Id, g.Amount, g.Rarity));
                summary.Rewards.Add(new RunRewardLine { Reward = new Reward(g.Kind, g.Id, g.Amount, g.Rarity), Source = source, Doublable = doublable, Biome = biome });
                if (doublable) summary.Doublable.Add(new Reward(g.Kind, g.Id, g.Amount, g.Rarity));
            }
        }

        /// <summary>
        /// Grants <paramref name="reward"/>; returns what was granted (a wildcard: the items it rolled, from the granter's
        /// "reward_rolled" events), null when it went to the stash (no use yet).
        /// </summary>
        private static List<Reward> GrantRolled(CommandContext ctx, Reward reward)
        {
            int from = ctx.Events.Count;
            if (!ctx.Grant(reward)) return null;
            if (!RewardWildcard.IsWildcard(reward)) return new List<Reward> { reward };
            var rolled = new List<Reward>();
            for (int i = from; i < ctx.Events.Count; i++)
            {
                var e = ctx.Events[i];
                if (e.Type != "reward_rolled" || e.Args.Count < 4) continue;
                long.TryParse(e.Args[2], out long amount);
                int.TryParse(e.Args[3], out int rarity);
                rolled.Add(new Reward(e.Args[0], e.Args[1], amount, rarity));
            }
            return rolled.Count > 0 ? rolled : new List<Reward> { reward };
        }
    }
}
