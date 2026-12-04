// BALANCE TESTS — REPORT, NEVER ADJUST (owner 2026-12-04). The economy numbers pinned here (reward amounts, prices, curves,
// quest targets / days, stamina costs, odds) change only on the owner's explicit decision. A failure is a finding to report
// (actual vs expected, cause, options), never a reason to edit content or the expectation. See docs/agent-workflow.md "Balance tests".
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using static RogueStars.Rules.Tests.Meta.MetaTestKit;

namespace RogueStars.Rules.Tests.Meta;

public class QuestTests
{
    [Fact]
    public void DailyQuest_ProgressFromCounters_Claim_ResetsAtMidnightUtc()
    {
        var e = Engine(); var s = Player(e);
        long t = TestHelpers.T0;
        var q = e.Content.Quest("d_runs")!;
        s.Count("runs_completed", 2);
        Assert.Equal(2, QuestSystem.Progress(s, q));
        Fail(e, ref s, new QuestClaim { QuestId = "d_runs" }, t);
        s.Count("runs_completed");
        Ok(e, ref s, new QuestClaim { QuestId = "d_runs" }, t);
        Assert.Equal(25, s.Quests.DailyPoints);
        Fail(e, ref s, new QuestClaim { QuestId = "d_runs" }, t + H);

        // 23:59:59 same day: still claimed. 00:00 UTC: progress and claim reset.
        Fail(e, ref s, new QuestClaim { QuestId = "d_runs" }, Day0 + D - 1);
        e.Settle(s, Day0 + D);
        Assert.Equal(0, QuestSystem.Progress(s, q));
        Assert.Equal(0, s.Quests.DailyPoints);
        s.Count("runs_completed", 3);
        Ok(e, ref s, new QuestClaim { QuestId = "d_runs" }, Day0 + D + H);
    }

    [Fact]
    public void WeeklyQuest_ResetsMondayUtc_NotSunday()
    {
        var e = Engine(); var s = Player(e);
        var q = e.Content.Quest("w_runs")!;
        s.Count("runs_completed", 15);
        e.Settle(s, Monday - 1); // Sunday 23:59:59.999
        Assert.Equal(15, QuestSystem.Progress(s, q));
        e.Settle(s, Monday);
        Assert.Equal(0, QuestSystem.Progress(s, q));
        s.Count("runs_completed", 20);
        Ok(e, ref s, new QuestClaim { QuestId = "w_runs" }, Monday + H);
                Assert.Equal(150, s.Quests.WeeklyPoints);
        Assert.Equal(100 + 35 * 20, ShopSystem.SeasonXp(s, e.Content)); // quest season XP + counter XP (runs ×20)
    }

    [Fact]
    public void PointChests_NeedPoints_ClaimOncePerPeriod()
    {
        var e = Engine(); var s = Player(e); long t = TestHelpers.T0;
        s.Count("runs_completed", 3); s.Count("run_battles_won", 10);
        Fail(e, ref s, new QuestClaimChest { Track = PointTrack.Daily, Points = 40 }, t);
        Ok(e, ref s, new QuestClaimAll(), t);
        Assert.True(s.Quests.DailyPoints >= 40);
        Assert.Contains("Daily:40", s.Quests.ChestsClaimed); // claim all takes the reached chests too (owner 2026-12-02)
        Fail(e, ref s, new QuestClaimChest { Track = PointTrack.Daily, Points = 40 }, t);
        Fail(e, ref s, new QuestClaimChest { Track = PointTrack.Daily, Points = 33 }, t);
        e.Settle(s, Day0 + D);
        Assert.Empty(s.Quests.ChestsClaimed);
    }

    [Fact]
    public void FeatureGatedQuests_HiddenUntilUnlocked()
    {
        var e = Engine(); var s = Player(e); long t = TestHelpers.T0;
        s.Count("arena_fights", 5);
        Assert.DoesNotContain(QuestSystem.Visible(s, e.Content, QuestKind.Daily, t), q => q.Id == "d_arena");
        Fail(e, ref s, new QuestClaim { QuestId = "d_arena" }, t);
        UnlockAll(s);
        Assert.Contains(QuestSystem.Visible(s, e.Content, QuestKind.Daily, t), q => q.Id == "d_arena");
    }

    [Fact]
    public void Achievements_UseAbsoluteCounters_NeverReset()
    {
        var e = Engine(); var s = Player(e);
        s.Count("run_bosses_killed", 10);
        Ok(e, ref s, new QuestClaim { QuestId = "a_bosses" }, TestHelpers.T0);
        e.Settle(s, Monday + 7 * D);
        Fail(e, ref s, new QuestClaim { QuestId = "a_bosses" }, Monday + 7 * D);
        Assert.Equal(0, QuestSystem.Progress(s, e.Content.Quest("a_bosses")!)); // the next milestone (20) starts from the claimed one
        s.Count("run_bosses_killed", 10);
        Ok(e, ref s, new QuestClaim { QuestId = "a_bosses" }, Monday + 7 * D);
    }

    [Fact]
    public void Login_SevenDayCycle_NoStreakLoss()
    {
        var e = Engine(); var s = Player(e);
        var cycle = e.Content.Retention.LoginCycle;
        Assert.Equal(7, cycle.Count);
        var r = Ok(e, ref s, new LoginClaim(), TestHelpers.T0);
        Assert.Equal(1, (int)r.Payload!);
        Fail(e, ref s, new LoginClaim(), TestHelpers.T0 + H);
        // Skip three days: next claim continues with day 2, no reset.
        r = Ok(e, ref s, new LoginClaim(), Day0 + 4 * D);
        Assert.Equal(2, (int)r.Payload!);
        for (int d = 3; d <= 7; d++) Assert.Equal(d, (int)Ok(e, ref s, new LoginClaim(), Day0 + (2 + d) * D).Payload!);
        Assert.Equal(1, (int)Ok(e, ref s, new LoginClaim(), Day0 + 20 * D).Payload!); // wraps
        Assert.Equal(8, s.Counter("login_days"));
    }

    [Fact]
    public void Week1_RandomItems_AreRolledOncePerPlayer_AndTheClaimGivesThatItem()
    {
        var e = Engine(); var s = Player(e);
        var c = e.Content;
        e.Settle(s, Day0);
        var tiles = c.PointChests.Where(x => x.Track == PointTrack.NewPlayer && x.Rewards.Any(RewardWildcard.IsWildcard)).ToList();
        Assert.Equal(4, tiles.Count);
        foreach (var t in tiles)
        {
            var shown = QuestSystem.ChestRewards(s, c, t).First(r => r.Kind != RewardKinds.Currency);
            Assert.NotEqual(RewardWildcard.Any, shown.Id); // a specific item, with its own tooltip
            var w = t.Rewards.First(RewardWildcard.IsWildcard);
            Assert.Equal(w.Kind, shown.Kind);
            if (w.Kind == RewardKinds.Part) Assert.Equal(RewardWildcard.PartRarityForTier(w.Rarity), (int)c.PartsConfig.Defs[shown.Id].Rarity);
            if (w.Kind == RewardKinds.Alien) Assert.Equal(w.Rarity, (int)c.AlienTypes[shown.Id].Rarity);
            if (w.Kind == RewardKinds.Blueprint) Assert.Equal(w.Rarity, (int)c.Blueprints[shown.Id].Rarity);
        }
        // stable: stored once, the same after more settles
        var before = s.Quests.NewPlayerPicks.ToDictionary(kv => kv.Key, kv => kv.Value.Id);
        Assert.Equal(4, before.Count);
        e.Settle(s, Day0 + D);
        Assert.Equal(before, s.Quests.NewPlayerPicks.ToDictionary(kv => kv.Key, kv => kv.Value.Id));
        // the claim grants the shown part (the first Legendary part tile, Parts unlocked)
        s.Counters[Requirements.MainLevelCounter] = 2;
        Ok(e, ref s, new LobbyPopupShown { PopupId = "tick" }, Day0 + D);
        Ok(e, ref s, new FeatureCelebrate { FeatureId = Features.Parts }, Day0 + D);
        var partTile = tiles.First(t => t.Rewards[0].Kind == RewardKinds.Part && t.Rewards[0].Rarity == (int)Rarity.Legendary);
        string partId = QuestSystem.ChestRewards(s, c, partTile)[0].Id;
        s.Quests.NewPlayerPoints = partTile.Points;
        int had = s.Parts.Items.Values.Count(p => p.DefId == partId);
        Ok(e, ref s, new QuestClaimChest { Track = PointTrack.NewPlayer, Points = partTile.Points }, Day0 + D);
        Assert.Equal(had + 1, s.Parts.Items.Values.Count(p => p.DefId == partId));
    }

    [Fact]
    public void Week1_QuestsPayPoints_TheSnakeTilesOpen_FeatureBoundTilesWait_AndTheWindowCloses()
    {
        var e = Engine(); var s = Player(e);
        var c = e.Content;
        // every day has its set (owner 2026-12-04: "some days there isn't even anything")
        for (int d = 1; d <= 7; d++) Assert.True(c.Quests.Values.Count(q => q.Kind == QuestKind.NewPlayer && q.Day == d) >= 8, "day " + d);
        Assert.DoesNotContain(QuestSystem.Visible(s, c, QuestKind.NewPlayer, Day0 + D), q => q.Day > 2);
        s.Counters[Requirements.MainLevelCounter] = 8;
        s.Count("run_battles_won", 50);
        foreach (var id in new[] { "np_clear_3", "np_clear_8", "np_battles_50" }) Ok(e, ref s, new QuestClaim { QuestId = id }, Day0);
        Assert.Equal(30, s.Quests.NewPlayerPoints);
        var first = c.PointChests.First(x => x.Track == PointTrack.NewPlayer);
        Assert.Equal(30, first.Points);
        Ok(e, ref s, new QuestClaimChest { Track = PointTrack.NewPlayer, Points = 30 }, Day0);
        Assert.Equal("already claimed", Fail(e, ref s, new QuestClaimChest { Track = PointTrack.NewPlayer, Points = 30 }, Day0));
        Assert.Equal("not enough points", Fail(e, ref s, new QuestClaimChest { Track = PointTrack.NewPlayer, Points = 60 }, Day0));
        // the Legendary blueprint waits for the City (level 15)
        var bp = c.PointChests.Single(x => x.Track == PointTrack.NewPlayer && x.Rewards.Any(r => r.Kind == RewardKinds.Blueprint));
        Assert.Equal(Features.BiomassFarm, bp.Feature);
        s.Quests.NewPlayerPoints = bp.Points;
        Assert.Equal("feature locked", Fail(e, ref s, new QuestClaimChest { Track = PointTrack.NewPlayer, Points = bp.Points }, Day0 + D));
        Assert.False(QuestSystem.ChestClaimable(s, c, bp, Day0 + D));
        // the snake's points never reset with the days; the event closes after its grace days
        e.Settle(s, Day0 + 3 * D);
        Assert.Equal(bp.Points, s.Quests.NewPlayerPoints);
        Assert.Equal("event over", Fail(e, ref s, new QuestClaimChest { Track = PointTrack.NewPlayer, Points = 60 }, Day0 + 10 * D));
    }

    [Fact]
    public void ReturningPlayer_GetsGiftMail_WithCooldown()
    {
        var e = Engine(); var s = Player(e);
        Ok(e, ref s, new LoginClaim(), TestHelpers.T0);
        int before = s.Mail.Inbox.Count;
        var r = Ok(e, ref s, new LoginClaim(), TestHelpers.T0 + 8 * D);
        Assert.Contains(r.Events, ev => ev.Type == "returning_player");
        Assert.Equal(before + 1, s.Mail.Inbox.Count);
        Assert.Equal("returning_gift", s.Mail.Inbox.Last().TemplateId);
        // Away again shortly after: cooldown prevents another gift.
        Ok(e, ref s, new LoginClaim(), TestHelpers.T0 + 16 * D);
        Assert.Equal(1, s.Mail.Inbox.Count(m => m.TemplateId == "returning_gift"));
    }

    [Fact]
    public void ReturningGift_ComesWithTheFirstCommand_NotWithASettle()
    {
        var e = Engine(); var s = Player(e);
        Ok(e, ref s, new LoginClaim(), TestHelpers.T0);
        e.Settle(s, TestHelpers.T0 + 8 * D); // the app opened (session / state): settling alone greets nobody
        Assert.DoesNotContain(s.Mail.Inbox, m => m.TemplateId == "returning_gift");
        var r = Ok(e, ref s, new LoginClaim(), TestHelpers.T0 + 8 * D + 60_000);
        Assert.Contains(r.Events, ev => ev.Type == "returning_player");
        Assert.Single(s.Mail.Inbox, m => m.TemplateId == "returning_gift");
    }
}
