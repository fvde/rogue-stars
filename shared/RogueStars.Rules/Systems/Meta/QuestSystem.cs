using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    /// <summary>
    /// Quests & retention (GDD §15): daily/weekly quests and achievements driven by state.Counters, daily and
    /// weekly point tracks with chests, 7-day login cycle without streak loss, new-player 7-day event,
    /// returning-player gift (mail). Resets: daily 00:00 UTC, weekly Monday 00:00 UTC (content ResetConfig).
    /// </summary>
    public static class QuestSystem
    {
        public static void Register(GameEngine e)
        {
            e.RegisterNewPlayer(Settle);
            e.RegisterSettler(Settle);
            e.Register<QuestClaim>(HandleClaim);
            e.Register<QuestClaimAll>(HandleClaimAll);
            e.Register<QuestClaimChest>(HandleChest);
            e.Register<LoginClaim>(HandleLogin);
        }

        // ---- queries ---------------------------------------------------------------------------

        /// <summary>Current progress of a quest (period-relative for daily/weekly, absolute otherwise).</summary>
        public static long Progress(GameState s, QuestDef q)
        {
            long cur = s.Counter(q.CounterKey);
            if (q.Every > 0) return Math.Max(0, cur - Claimed(s, q) * q.Every); // distance covered since the last claimed milestone
            Dictionary<string, long> baseline = q.Kind == QuestKind.Daily ? s.Quests.DailyBaseline
                : q.Kind == QuestKind.Weekly ? s.Quests.WeeklyBaseline : null;
            if (baseline != null && baseline.TryGetValue(q.CounterKey, out var b)) cur -= b;
            return Math.Max(0, cur);
        }

        /// <summary>1-based day of the new-player event for this account (day 1 = creation day).</summary>
        public static int NewPlayerDay(GameState s, ContentDb content, long nowMs) =>
            (int)(MetaTime.DayIndex(content, nowMs) - MetaTime.DayIndex(content, s.CreatedMs)) + 1;

        public static bool NewPlayerEventOpen(GameState s, ContentDb content, long nowMs) =>
            NewPlayerDay(s, content, nowMs) <= content.Retention.NewPlayerEventDays + content.Retention.NewPlayerGraceDays;

        /// <summary>Quest visible/claimable now (feature gate, new-player day window).</summary>
        public static bool IsAvailable(GameState s, ContentDb content, QuestDef q, long nowMs)
        {
            if (q.Feature != null && !Features.IsUnlocked(s, content, q.Feature)) return false;
            if (q.HiddenOnce != null && Features.IsUnlocked(s, content, q.HiddenOnce)) return false;
            if (q.NeedsAds && content.Shop.AdsDisabled) return false;
            // a quest the player can run out of (owner 2026-12-04: "upgrading 5 buildings … eventually impossible"): only while enough is left
            if (q.CounterKey == "city_building_upgrades" && CitySystem.UpgradesLeft(s, content) < q.Target) return false;
            if (q.Kind == QuestKind.NewPlayer)
                return NewPlayerEventOpen(s, content, nowMs) && NewPlayerDay(s, content, nowMs) >= q.Day;
            return true;
        }

        public static bool IsComplete(GameState s, QuestDef q) => Progress(s, q) >= q.Target;

        /// <summary>Repeating achievements: milestones already claimed.</summary>
        public static long Claimed(GameState s, QuestDef q) => s.Quests.AchievementClaims.TryGetValue(q.Id, out var n) ? n : 0;

        /// <summary>Repeating achievements: milestones reached and not claimed yet.</summary>
        public static long Pending(GameState s, QuestDef q) => q.Every > 0 ? Math.Max(0, s.Counter(q.CounterKey) / q.Every - Claimed(s, q)) : 0;

        /// <summary>Repeating achievements: the counter value of the next unclaimed milestone (shown by the UI).</summary>
        public static long NextMilestone(GameState s, QuestDef q) => (Claimed(s, q) + 1) * q.Every;

        public static bool CanClaim(GameState s, ContentDb content, QuestDef q, long nowMs) =>
            IsAvailable(s, content, q, nowMs) && (q.Every > 0 || !s.Quests.Claimed.Contains(q.Id)) && IsComplete(s, q);

        /// <summary>Visible quests of a kind (content order is dictionary insertion; sorted by id for stability).</summary>
        public static List<QuestDef> Visible(GameState s, ContentDb content, QuestKind kind, long nowMs)
        {
            var list = new List<QuestDef>();
            foreach (var q in content.Quests.Values) if (q.Kind == kind && IsAvailable(s, content, q, nowMs)) list.Add(q);
            // Week 1: the days in order (its login first), then by id
            list.Sort((a, b) => a.Day != b.Day ? a.Day.CompareTo(b.Day) : string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        public static bool CanClaimLogin(GameState s, ContentDb content, long nowMs) => s.Quests.LastLoginDay < MetaTime.DayIndex(content, nowMs);

        // ---- settler -----------------------------------------------------------------------------

        /// <summary>Daily/weekly resets (baseline snapshot, claims, points) and the returning-player gift.</summary>
        public static void Settle(CommandContext ctx)
        {
            var s = ctx.State;
            var q = s.Quests;
            var content = ctx.Content;
            if (NewPlayerEventOpen(s, content, ctx.NowMs)) RollWeek1Picks(s, content);
            long day = MetaTime.DayIndex(content, ctx.NowMs);
            long week = MetaTime.WeekIndex(content, ctx.NowMs);
            if (q.DailyIndex != day)
            {
                q.DailyIndex = day;
                ResetPeriod(s, content, QuestKind.Daily, q.DailyBaseline);
                s.Count(ActiveDaysCounter); // being in the game today is the "Log in" quest (owner 2026-12-02: it stayed 0/1 until the calendar claim)
                q.DailyPoints = 0;
                q.ChestsClaimed.RemoveWhere(k => k.StartsWith(PointTrack.Daily + ":", StringComparison.Ordinal));
            }
            if (q.WeeklyIndex != week)
            {
                q.WeeklyIndex = week;
                ResetPeriod(s, content, QuestKind.Weekly, q.WeeklyBaseline);
                q.WeeklyPoints = 0;
                q.ChestsClaimed.RemoveWhere(k => k.StartsWith(PointTrack.Weekly + ":", StringComparison.Ordinal));
            }

            // The returning-player gift greets a player who acts again (a command) after a long break, never a mere settle.
            var ret = content.Retention;
            if (ctx.Acting && s.Version > 0 && ctx.NowMs - s.LastCommandMs >= ret.ReturningAfterMs
                && (q.LastReturningGiftMs == 0 || ctx.NowMs - q.LastReturningGiftMs >= ret.ReturningCooldownMs)
                && content.MailTemplate(ret.ReturningMailTemplate) != null)
            {
                q.LastReturningGiftMs = ctx.NowMs;
                string id = MailSystem.PushTemplate(s, content, ctx.NowMs, ret.ReturningMailTemplate);
                ctx.Emit("mail", id);
                ctx.Emit("returning_player");
            }
        }

        private static void ResetPeriod(GameState s, ContentDb content, QuestKind kind, Dictionary<string, long> baseline)
        {
            baseline.Clear();
            foreach (var def in content.Quests.Values)
            {
                if (def.Kind != kind) continue;
                baseline[def.CounterKey] = s.Counter(def.CounterKey);
                s.Quests.Claimed.Remove(def.Id);
            }
        }

        // ---- handlers ----------------------------------------------------------------------------

        private static void Claim(CommandContext ctx, QuestDef def)
        {
            var s = ctx.State;
            long times = 1;
            if (def.Every > 0) { times = Pending(s, def); s.Quests.AchievementClaims[def.Id] = Claimed(s, def) + times; }
            else s.Quests.Claimed.Add(def.Id);
            if (def.Kind == QuestKind.Daily) { s.Quests.DailyPoints += def.Points; s.Count("daily_quests_claimed"); }
            else if (def.Kind == QuestKind.Weekly) { s.Quests.WeeklyPoints += def.Points; s.Count("weekly_quests_claimed"); }
            else if (def.Kind == QuestKind.Achievement) s.Count("achievements_claimed", times);
            else if (def.Kind == QuestKind.NewPlayer) s.Quests.NewPlayerPoints += def.Points;
            ShopSystem.AddSeasonXp(s, def.SeasonXp);
            foreach (var r in def.Rewards) ctx.Grant(new Reward(r.Kind, r.Id, r.Amount * times, r.Rarity));
            ctx.Emit("quest_claimed", def.Id);
        }

        private static CommandResult HandleClaim(QuestClaim cmd, CommandContext ctx)
        {
            var def = ctx.Content.Quest(cmd.QuestId);
            GameEngine.Require(def != null, "unknown quest");
            GameEngine.Require(IsAvailable(ctx.State, ctx.Content, def, ctx.NowMs), "quest not available");
            GameEngine.Require(def.Every > 0 || !ctx.State.Quests.Claimed.Contains(def.Id), "already claimed");
            GameEngine.Require(IsComplete(ctx.State, def), "quest not complete");
            Claim(ctx, def);
            return CommandResult.Success();
        }

        /// <summary>The counter of days the player was in the game (one per day, at the day's reset): the daily "Log in" quest.</summary>
        public const string ActiveDaysCounter = "days_active";

        /// <summary>Claims every completed quest, then every point chest those points reach (owner 2026-12-02: "claim all" skipped the chests).</summary>
        private static CommandResult HandleClaimAll(QuestClaimAll cmd, CommandContext ctx)
        {
            var s = ctx.State;
            var ready = new List<QuestDef>();
            foreach (var def in ctx.Content.Quests.Values) if (CanClaim(s, ctx.Content, def, ctx.NowMs)) ready.Add(def);
            ready.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var def in ready) Claim(ctx, def);
            int chests = 0;
            foreach (var c in ctx.Content.PointChests)
            {
                if (!ChestClaimable(s, ctx.Content, c, ctx.NowMs)) continue;
                s.Quests.ChestsClaimed.Add(ChestKey(c));
                ctx.GrantAll(ChestRewards(s, ctx.Content, c));
                GrantChestTokens(ctx, c);
                chests++;
            }
            GameEngine.Require(ready.Count + chests > 0, "nothing to claim");
            return CommandResult.Success(ready.Count + chests);
        }

        private static CommandResult HandleChest(QuestClaimChest cmd, CommandContext ctx)
        {
            var s = ctx.State;
            PointChestDef chest = null;
            foreach (var c in ctx.Content.PointChests) if (c.Track == cmd.Track && c.Points == cmd.Points) chest = c;
            GameEngine.Require(chest != null, "unknown chest");
            GameEngine.Require(TrackPoints(s, cmd.Track) >= chest.Points, "not enough points");
            GameEngine.Require(!s.Quests.ChestsClaimed.Contains(ChestKey(chest)), "already claimed");
            GameEngine.Require(chest.Feature == null || Features.IsUnlocked(s, ctx.Content, chest.Feature), "feature locked");
            GameEngine.Require(chest.Track != PointTrack.NewPlayer || NewPlayerEventOpen(s, ctx.Content, ctx.NowMs), "event over");
            s.Quests.ChestsClaimed.Add(ChestKey(chest));
            ctx.GrantAll(ChestRewards(s, ctx.Content, chest));
            GrantChestTokens(ctx, chest);
            return CommandResult.Success();
        }

        /// <summary>What a point chest pays this player: its fixed rewards plus its scaled resources at the player's main level (nice numbers).</summary>
        public static List<Reward> ChestRewards(GameState s, ContentDb c, PointChestDef chest)
        {
            var list = new List<Reward>();
            for (int i = 0; i < chest.Rewards.Count; i++)
                list.Add(chest.Track == PointTrack.NewPlayer && RewardWildcard.IsWildcard(chest.Rewards[i]) ? Week1Pick(s, c, chest, i) : chest.Rewards[i]);
            long level = Math.Max(1, s.Counter(Requirements.MainLevelCounter));
            foreach (var sc in chest.Scaled)
            {
                long amount = ContentDb.PrettyAmount(c.RewardValue(level, sc.Currency, sc.Size));
                if (amount > 0) list.Add(Reward.Cur(sc.Currency, amount));
            }
            // Loop Keys (design §2.1): the last daily chest 1, the last weekly one 3, once the Loop is unlocked (never regenerate)
            if (Features.IsUnlocked(s, c, Features.Loop) && IsLastChest(c, chest))
            {
                int keys = chest.Track == PointTrack.Daily ? c.RunTuning.LoopKeysDaily : chest.Track == PointTrack.Weekly ? c.RunTuning.LoopKeysWeekly : 0;
                if (keys > 0) list.Add(Reward.Cur(Currencies.LoopKeys, keys));
            }
            return list;
        }

        /// <summary>Whether <paramref name="chest"/> is its track's last (most points) point chest.</summary>
        public static bool IsLastChest(ContentDb c, PointChestDef chest)
        {
            foreach (var o in c.PointChests) if (o.Track == chest.Track && o.Points > chest.Points) return false;
            return true;
        }

        /// <summary>
        /// A Week 1 tile's random item for this player: rolled once (the first settle, <see cref="RollWeek1Picks"/>) from the player's own
        /// random stream and kept; the same pick if it is not stored yet. Pools: the reward's kind at its rarity (all Legendary parts,
        /// aliens or blueprints; all Mythic parts).
        /// </summary>
        public static Reward Week1Pick(GameState s, ContentDb c, PointChestDef chest, int index)
        {
            string key = ChestKey(chest) + ":" + index;
            return s.Quests.NewPlayerPicks.TryGetValue(key, out var r) ? r : Week1Roll(c, chest.Rewards[index], s.Rng, key);
        }

        /// <summary>One Week 1 roll from the player's own stream (a fork: the stream itself is not consumed), so the same player seed rolls the same items.</summary>
        private static Reward Week1Roll(ContentDb c, Reward wildcard, Rng playerRng, string key) =>
            SummonEventSystem.EventPick(c, wildcard, "week1:" + key + ":" + (long)(playerRng.Fork("week1:" + key).NextDouble() * long.MaxValue));

        /// <summary>Rolls this player's Week 1 items once (owner 2026-12-04: specific items on the snake, not "random").</summary>
        public static void RollWeek1Picks(GameState s, ContentDb c)
        {
            foreach (var chest in c.PointChests)
            {
                if (chest.Track != PointTrack.NewPlayer) continue;
                for (int i = 0; i < chest.Rewards.Count; i++)
                {
                    if (!RewardWildcard.IsWildcard(chest.Rewards[i])) continue;
                    string key = ChestKey(chest) + ":" + i;
                    if (!s.Quests.NewPlayerPicks.ContainsKey(key)) s.Quests.NewPlayerPicks[key] = Week1Pick(s, c, chest, i);
                }
            }
        }

        /// <summary>A track's points now (the Week 1 snake: the new-player points).</summary>
        public static long TrackPoints(GameState s, PointTrack track) =>
            track == PointTrack.Daily ? s.Quests.DailyPoints : track == PointTrack.Weekly ? s.Quests.WeeklyPoints : s.Quests.NewPlayerPoints;

        public static string ChestKey(PointChestDef c) => c.Track + ":" + c.Points;

        /// <summary>
        /// A point chest that can be opened now: its points reached, not opened, its feature unlocked (Week 1: the Mythic blueprint
        /// waits for the City), the Week 1 snake only while its event (with the grace days) is open.
        /// </summary>
        public static bool ChestClaimable(GameState s, ContentDb c, PointChestDef chest, long nowMs) =>
            TrackPoints(s, chest.Track) >= chest.Points && !s.Quests.ChestsClaimed.Contains(ChestKey(chest))
            && (chest.Feature == null || Features.IsUnlocked(s, c, chest.Feature))
            && (chest.Track != PointTrack.NewPlayer || NewPlayerEventOpen(s, c, nowMs));

        /// <summary>The pull token currencies of the Signals the player has unlocked (Part first; before any, just Part).</summary>
        public static List<string> UnlockedTokenTypes(GameState s, ContentDb c)
        {
            var list = new List<string>();
            if (Features.IsUnlocked(s, c, Features.PartPulls)) list.Add(Currencies.PartTokens);
            if (Features.IsUnlocked(s, c, Features.AlienPulls)) list.Add(Currencies.AlienTokens);
            if (Features.IsUnlocked(s, c, Features.Blueprints)) list.Add(Currencies.BlueprintTokens);
            if (list.Count == 0) list.Add(Currencies.PartTokens);
            return list;
        }

        private static void GrantChestTokens(CommandContext ctx, PointChestDef chest)
        {
            var s = ctx.State;
            s.Quests.LastChestTokens.Clear();
            var types = UnlockedTokenTypes(s, ctx.Content);
            if (chest.RandomTokens > 0)
            {
                // A fork of the player stream by chest and period: deterministic, and the stream itself is not consumed.
                var rng = ctx.Rng.Fork("quest_chest:" + chest.Track + ":" + chest.Points + ":" +
                    (chest.Track == PointTrack.Daily ? s.Quests.DailyIndex : s.Quests.WeeklyIndex));
                for (int i = 0; i < chest.RandomTokens; i++)
                {
                    string cur = rng.Pick(types);
                    s.Quests.LastChestTokens.Add(cur);
                    ctx.Grant(Reward.Cur(cur, 1));
                }
            }
            if (chest.TokensEachType > 0)
                foreach (var cur in types) ctx.Grant(Reward.Cur(cur, chest.TokensEachType));
        }

        private static CommandResult HandleLogin(LoginClaim cmd, CommandContext ctx)
        {
            var s = ctx.State;
            var cycle = ctx.Content.Retention.LoginCycle;
            GameEngine.Require(cycle.Count > 0, "no login rewards");
            GameEngine.Require(CanClaimLogin(s, ctx.Content, ctx.NowMs), "already claimed today");
            int idx = s.Quests.LoginCycleIndex % cycle.Count;
            s.Quests.LastLoginDay = MetaTime.DayIndex(ctx.Content, ctx.NowMs);
            s.Quests.LoginCycleIndex = (idx + 1) % cycle.Count;
            s.Count("login_days");
            ctx.GrantAll(cycle[idx]);
            return CommandResult.Success(idx + 1);
        }
    }
}
