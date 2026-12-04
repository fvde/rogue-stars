// BALANCE TESTS — REPORT, NEVER ADJUST (owner 2026-12-04). A failure here is a finding for the owner. Never change content
// (targets, days, amounts, prices, curves, weights, unlock levels), this test's bands / thresholds / expectations, or the sim
// player's behaviour to make it pass. Report the test, actual vs expected and the cause, then wait for the owner's explicit
// decision. See docs/agent-workflow.md "Balance tests".
using RogueStars.Rules.Content;
using RogueStars.Rules.Systems;
using RogueStars.Sim;

namespace RogueStars.Sim.Tests;

/// <summary>
/// Daily Quests from level 1 (owner, 2026-11-26), played by the simulator bot through the real rules: the new-player event's quests are
/// reachable by the time their day is over for Active and Hardcore, and by the end of the claim window for Casual F2P (about one run a
/// day); an Active F2P account fills the daily track (100 points) every day from day 1 and the weekly track (500) in its first week.
/// </summary>
public class QuestSimTests
{
    /// <summary>
    /// Week 1 (owner 2026-12-04): an Active F2P player (an hour a day) finishes every day's set of new-player quests on that day or
    /// the next (seeds 2 and 5); Hardcore too (its Quick Patrol quests aside). A Casual player (15 minutes a day) gets the first day's set within the event and grace days.
    /// </summary>
    [ReportTheory]
    [InlineData("Active", 2)]
    [InlineData("Active", 5)]
    [InlineData("Hardcore", 2)]
    public void Week1Quests_AnActivePlayer_FinishesEachDaysSet_OnItsDay(string profile, int seed)
    {
        var p = new SimPlayer(TimeProfile.ByName(profile), SpendProfile.F2P, seed);
        var reached = new Dictionary<string, int>();
        var np = p.C.Quests.Values.Where(q => q.Kind == QuestKind.NewPlayer).ToList();
        for (int d = 0; d < 7; d++)
        {
            p.PlayDay(d);
            foreach (var q in np)
                if (!reached.ContainsKey(q.Id) && p.S.Counter(q.CounterKey) >= q.Target && (q.NeedsAds == false || !p.C.Shop.AdsDisabled)) reached[q.Id] = d + 1;
        }
        // band (owner 2026-12-04, "leave the quests as they were originally, adjust test bands"): a quest may come one day after it
        // opens (Buy 6 shop items / 45 talent ranks run a day late on some seeds); the sim's Hardcore player only uses Quick Patrol with
        // stamina left after its runs, so the Quick Patrol quests are not checked for it
        var late = np.Where(q => !(profile == "Hardcore" && q.CounterKey == "patrol_quick"))
            .Where(q => !reached.ContainsKey(q.Id) || reached[q.Id] > q.Day + 1)
            .Select(q => $"{q.Id} (day {q.Day}: {(reached.TryGetValue(q.Id, out var r) ? "day " + r : p.S.Counter(q.CounterKey) + "/" + q.Target)})").ToList();
        Assert.True(late.Count == 0, profile + " " + seed + ": " + string.Join("; ", late));
        // and the whole snake opens by the end of the week
        int skipped = profile == "Hardcore" ? np.Count(q => q.CounterKey == "patrol_quick" && p.S.Counter(q.CounterKey) < q.Target) : 0;
        Assert.True(p.S.Quests.NewPlayerPoints >= (np.Count - skipped) * ContentDb.NewPlayerQuestPoints, p.S.Quests.NewPlayerPoints + " Week 1 points");
    }

    [ReportFact]
    public void Week1Quests_ACasualPlayer_GetsTheFirstDaysSet()
    {
        var p = new SimPlayer(TimeProfile.Casual, SpendProfile.F2P, 2);
        for (int d = 0; d < 10; d++) p.PlayDay(d);
        var missing = p.C.Quests.Values.Where(q => q.Kind == QuestKind.NewPlayer && q.Day == 1 && p.S.Counter(q.CounterKey) < q.Target).Select(q => q.Id).ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }

    [Fact]
    public void ActiveF2P_FillsTheDailyTrackFromDay1_AndTheWeeklyTrackInTheFirstWeek()
    {
        var p = new SimPlayer(TimeProfile.Active, SpendProfile.F2P, 2);
        long weekly = 0;
        var short_ = new List<string>();
        for (int d = 0; d < 7; d++)
        {
            p.PlayDay(d);
            if (p.S.Quests.DailyPoints < 100) short_.Add($"day {d + 1}: {p.S.Quests.DailyPoints} daily points");
            weekly = Math.Max(weekly, p.S.Quests.WeeklyPoints);
        }
        // at most one short day: "Complete 3 runs" counts cleared runs, and a day at a wall can fall one clear short (seed 2's
        // day 5 at main level 20 after the signature pick became the level-2 unlock, owner 2026-11-27: 95 points, d_runs missing)
        Assert.True(short_.Count <= 1, string.Join("; ", short_));
        Assert.True(weekly >= 500, $"{weekly} weekly points");
    }
}
