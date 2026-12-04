using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Core
{
    public sealed partial class GameState
    {
        /// <summary>Portal Patrol (idle rewards). Owned by Progression/PatrolSystem.</summary>
        public RogueStars.Rules.Systems.PatrolState Patrol = new RogueStars.Rules.Systems.PatrolState();
    }

    /// <summary>Claim the Portal Patrol's accrued rewards (up to <see cref="Content.PatrolTuning.MaxHours"/> worth).</summary>
    [Serializable]
    public sealed class ClaimPatrol : GameCommand { }

    /// <summary>Quick Patrol: pay stamina for <see cref="Content.PatrolTuning.QuickHours"/> hours of rewards at once (a few per day).</summary>
    [Serializable]
    public sealed class QuickPatrol : GameCommand { }
}

namespace RogueStars.Rules.Content
{
    /// <summary>
    /// Portal Patrol tuning (owner, 2026-11-30). The worm's patrol earns per minute while the player is away, up to
    /// <see cref="MaxHours"/>; Quick Patrol trades stamina for <see cref="QuickHours"/> of rewards, <see cref="QuickPerDay"/>× a day.
    /// Every rate is "per hour at reward scale 1": the scale grows with every main level beaten (<see cref="ContentDb.PatrolScale"/>),
    /// so every cleared portal raises the income per hour.
    /// </summary>
    [Serializable]
    public sealed class PatrolTuning
    {
        public double MaxHours = 12;
        public double QuickHours = 3;
        public int QuickPerDay = 3;
        public long QuickStamina = 15;
        public double BiomassPerHour = 60;
        public double OrePerHour = 20;
        public double DataPerHour = 2;
        /// <summary>Gear Cores: one per 3 hours at scale 1.</summary>
        public double GearCoresPerHour = 1.0 / 3;
        /// <summary>
        /// Diamonds grow by level, not by reward scale: per hour = base + perLevel × main level. Owner 2026-12-02: ~100 a day at
        /// level 1 and ~400 at level 500 (a day = 24 h of patrol + the Quick Patrols' 9 h = 33 h of rewards).
        /// </summary>
        public double DiamondsPerHourBase = 3, DiamondsPerHourPerLevel = 0.018;
    }

    public sealed partial class ContentDb
    {
        public readonly PatrolTuning Patrol = new PatrolTuning();

        /// <summary>
        /// The patrol's reward scale after beating main level <paramref name="level"/>: the chapter reward scale, interpolated
        /// across the chapter's levels so it rises with every single level (never flat inside a chapter).
        /// </summary>
        public double PatrolScale(long level)
        {
            if (level < 1) return 0;
            int n = (int)Math.Min(level, int.MaxValue - 1);
            int chapter = Campaign.ChapterOf(n), step = Campaign.ChapterStep(n);
            double a = MainRewardScale(chapter), b = MainRewardScale(chapter + 1);
            return a + (b - a) * (step - 1) / Math.Max(1, Campaign.ChapterLevels);
        }

        /// <summary>Per-hour rates (currency → amount) after beating main level <paramref name="level"/>.</summary>
        public List<KeyValuePair<string, double>> PatrolRates(long level)
        {
            var t = Patrol; double s = PatrolScale(level);
            return new List<KeyValuePair<string, double>>
            {
                new KeyValuePair<string, double>(Currencies.Biomass, t.BiomassPerHour * s),
                new KeyValuePair<string, double>(Currencies.Ore, t.OrePerHour * s),
                new KeyValuePair<string, double>(Currencies.Data, t.DataPerHour * s),
                new KeyValuePair<string, double>(Currencies.GearCores, t.GearCoresPerHour * s),
                new KeyValuePair<string, double>(Currencies.Diamonds, t.DiamondsPerHourBase + t.DiamondsPerHourPerLevel * level),
            };
        }
    }
}

namespace RogueStars.Rules.Systems
{
    [Serializable]
    public sealed class PatrolState
    {
        /// <summary>When the current patrol began earning (0 = not started: set at the first command after the unlock).</summary>
        public long StartMs;
        /// <summary>Day index the Quick Patrol counter belongs to.</summary>
        public long DayIndex = long.MinValue;
        public int QuickToday;
    }

    [Serializable]
    public sealed class PatrolRate
    {
        public string Currency;
        public double PerHour, PerHourNext;
    }

    [Serializable]
    public sealed class PatrolResult
    {
        public List<Reward> Rewards = new List<Reward>();
        public long ElapsedMs;
    }

    /// <summary>Everything the Portal Patrol panel shows (call after a settle).</summary>
    [Serializable]
    public sealed class PatrolInfo
    {
        public bool Unlocked;
        public long Level;
        public long ElapsedMs, CapMs;
        /// <summary>What a claim now gives (only currencies the player has a use for).</summary>
        public List<Reward> Pending = new List<Reward>();
        /// <summary>Per-hour rates now and after the next main level (only currencies the player has a use for).</summary>
        public List<PatrolRate> Rates = new List<PatrolRate>();
        public int QuickLeft;
        public long QuickStamina;
        public List<Reward> QuickRewards = new List<Reward>();
    }

    /// <summary>
    /// Portal Patrol (owner, 2026-11-30): idle rewards for clearing portals. Earns per minute from the moment it unlocks (first
    /// command after the unlock), up to <see cref="PatrolTuning.MaxHours"/>; a claim restarts the clock. Quick Patrol pays stamina
    /// for <see cref="PatrolTuning.QuickHours"/> hours at once without touching the clock. Rates come from the highest main level
    /// beaten at the moment of the claim (<see cref="ContentDb.PatrolRates"/>), so every cleared portal raises them.
    /// </summary>
    public static class PatrolSystem
    {
        private const long Hour = 3_600_000L;

        public static void Register(GameEngine e)
        {
            e.RegisterSettler(Settle);
            e.Register<ClaimPatrol>(HandleClaim);
            e.Register<QuickPatrol>(HandleQuick);
        }

        private static long Level(GameState s) => s.Counter(Requirements.MainLevelCounter);

        public static bool Unlocked(GameState s, ContentDb c) => Features.IsUnlocked(s, c, Features.Patrol);

        private static void Settle(CommandContext ctx)
        {
            var p = ctx.State.Patrol;
            long day = GameClock.DayIndex(ctx.Content, ctx.NowMs);
            if (p.DayIndex != day) { p.DayIndex = day; p.QuickToday = 0; }
            // The clock starts at the first command after the unlock (only while acting: client and server run that command at
            // the same time, a passive settle could run at any moment).
            if (p.StartMs == 0 && ctx.Acting && Unlocked(ctx.State, ctx.Content)) p.StartMs = ctx.NowMs;
        }

        /// <summary>Rewards for <paramref name="ms"/> of patrolling at the current level (currencies without a use left out).</summary>
        public static List<Reward> RewardsFor(GameState s, ContentDb c, long ms, long nowMs)
        {
            var list = new List<Reward>();
            double hours = Math.Max(0, ms) / (double)Hour;
            foreach (var kv in c.PatrolRates(Level(s)))
            {
                long amount = (long)Math.Floor(kv.Value * hours + 1e-9);
                var r = Reward.Cur(kv.Key, amount);
                if (amount > 0 && RewardGate.HasUse(s, c, r, nowMs)) list.Add(r);
            }
            return list;
        }

        private static long Elapsed(GameState s, ContentDb c, long nowMs) =>
            s.Patrol.StartMs <= 0 ? 0 : Math.Min(Math.Max(0, nowMs - s.Patrol.StartMs), (long)(c.Patrol.MaxHours * Hour));

        private static CommandResult HandleClaim(ClaimPatrol cmd, CommandContext ctx)
        {
            var s = ctx.State; var c = ctx.Content;
            GameEngine.Require(Unlocked(s, c), "feature locked");
            long elapsed = Elapsed(s, c, ctx.NowMs);
            var rewards = RewardsFor(s, c, elapsed, ctx.NowMs);
            GameEngine.Require(rewards.Count > 0, "nothing to collect yet");
            ctx.GrantAll(rewards);
            s.Patrol.StartMs = ctx.NowMs;
            s.Count("patrol_claims");
            ctx.Emit("patrol_claimed", elapsed.ToString());
            return CommandResult.Success(new PatrolResult { Rewards = rewards, ElapsedMs = elapsed });
        }

        private static CommandResult HandleQuick(QuickPatrol cmd, CommandContext ctx)
        {
            var s = ctx.State; var c = ctx.Content; var t = c.Patrol;
            GameEngine.Require(Unlocked(s, c), "feature locked");
            GameEngine.Require(s.Patrol.QuickToday < t.QuickPerDay, "no quick patrols left today");
            GameEngine.Require(s.Wallet.TrySpend(Currencies.Stamina, t.QuickStamina), "not enough stamina");
            long ms = (long)(t.QuickHours * Hour);
            var rewards = RewardsFor(s, c, ms, ctx.NowMs);
            ctx.GrantAll(rewards);
            s.Patrol.QuickToday++;
            s.Count("patrol_quick");
            s.Count("stamina_spent", t.QuickStamina); // a Quick Patrol spends stamina too: the stamina quests count it (owner 2026-12-04)
            ctx.Emit("patrol_quick", s.Patrol.QuickToday.ToString());
            return CommandResult.Success(new PatrolResult { Rewards = rewards, ElapsedMs = ms });
        }

        public static PatrolInfo Info(GameState s, ContentDb c, long nowMs)
        {
            var t = c.Patrol; long level = Level(s);
            var info = new PatrolInfo
            {
                Unlocked = Unlocked(s, c), Level = level, CapMs = (long)(t.MaxHours * Hour), QuickStamina = t.QuickStamina,
                ElapsedMs = Elapsed(s, c, nowMs),
                QuickLeft = Math.Max(0, t.QuickPerDay - (s.Patrol.DayIndex == GameClock.DayIndex(c, nowMs) ? s.Patrol.QuickToday : 0)),
            };
            info.Pending = RewardsFor(s, c, info.ElapsedMs, nowMs);
            info.QuickRewards = RewardsFor(s, c, (long)(t.QuickHours * Hour), nowMs);
            var now = c.PatrolRates(level); var next = c.PatrolRates(level + 1);
            for (int i = 0; i < now.Count; i++)
            {
                if (!RewardGate.HasUse(s, c, Reward.Cur(now[i].Key, 1), nowMs)) continue;
                info.Rates.Add(new PatrolRate { Currency = now[i].Key, PerHour = now[i].Value, PerHourNext = next[i].Value });
            }
            return info;
        }
    }
}
