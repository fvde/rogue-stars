using System.Net.Http.Json;
using RogueStars.Server.Invasions;
using RogueStars.Server.Storage;

namespace RogueStars.Server.Tests;

public class InvasionTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private async Task CreateInvasion(string id, long hpPerMember)
    {
        long now = _app.Time.GetUtcNow().ToUnixTimeMilliseconds();
        var resp = await _app.JobClient().PostAsJsonAsync("/internal/invasions",
            new { id, name = "Rust Swarm", typeId = "rust_swarm", startsMs = now - 1000, endsMs = now + 3_600_000, hpPerMember });
        Assert.Equal(200, (int)resp.StatusCode);
    }

    private InvasionService Invasions => _app.Service<InvasionService>();

    private async Task<string> GuildOf(PlayerClient leader, string name, params PlayerClient[] members)
    {
        var (_, guild) = await leader.PostAsync("/v1/guilds", new { name });
        string id = guild.GetProperty("guild").GetProperty("id").GetString()!;
        foreach (var m in members) Assert.Equal(200, (await m.PostAsync($"/v1/guilds/{id}/join")).Status);
        return id;
    }

    /// <summary>Invasions v2: an attempt's score counts for the player, the guild's progress and the guild's bracket of 6.</summary>
    [Fact]
    public async Task Scores_GoToTheGuildBracket_AndTheEndPaysRankChests()
    {
        await CreateInvasion("inv2", 1500);
        string occ = (await Invasions.GetAsync("inv2", default)).OccurrenceId;
        var a = await _app.PlayerAsync("a"); var b = await _app.PlayerAsync("b"); var c = await _app.PlayerAsync("c");
        var solo = await _app.PlayerAsync("solo");
        string g1 = await GuildOf(a, "Defenders", b);
        string g2 = await GuildOf(c, "Raiders");
        await Invasions.RecordScoreAsync(a.PlayerId, occ, 100, default);
        await Invasions.RecordScoreAsync(b.PlayerId, occ, 40, default);
        await Invasions.RecordScoreAsync(c.PlayerId, occ, 200, default);
        await Invasions.RecordScoreAsync(solo.PlayerId, occ, 100, default); // no guild: its own score only

        var (s, status) = await a.GetAsync("/v1/invasions/inv2/bracket");
        Assert.Equal(200, s);
        Assert.Equal(100, status.GetProperty("score").GetInt64());
        var standings = status.GetProperty("bracket").EnumerateArray().ToList();
        Assert.Equal(2, standings.Count); // similar power: the same bracket
        Assert.Equal(g2, standings[0].GetProperty("guildId").GetString());
        Assert.Equal(140, standings[1].GetProperty("score").GetInt64());
        Assert.True(standings[1].GetProperty("mine").GetBoolean());
        var contributions = (await a.GetAsync($"/v1/guilds/{g1}/contributions")).Body.GetProperty("contributions");
        Assert.Equal(140, contributions.GetProperty("total").GetInt64());

        _app.Time.Advance(TimeSpan.FromHours(2));
        var report = (await PlayerClient.Read(await _app.JobClient().PostAsync("/internal/jobs/invasion-resolve", null))).GetProperty("result")[0];
        Assert.True(report.GetProperty("resolved").GetBoolean());
        Assert.Single(await c.MailsAsync("Invasion: guild rank 1"));
        Assert.Single(await a.MailsAsync("Invasion: guild rank 2"));
        Assert.Single(await b.MailsAsync("Invasion: guild rank 2"));
        Assert.Empty(await solo.MailsAsync("Invasion: guild rank 1"));
        // resumable: a second run pays nothing twice
        await _app.JobClient().PostAsync("/internal/jobs/invasion-resolve", null);
        Assert.Single(await a.MailsAsync("Invasion: guild rank 2"));
    }

    [Fact]
    public void Brackets_AreBandsOfSimilarPower()
    {
        Assert.Equal(0, InvasionService.BandOf(500, 1.5));
        Assert.Equal(InvasionService.BandOf(8_000, 1.5), InvasionService.BandOf(9_500, 1.5));
        Assert.NotEqual(InvasionService.BandOf(10_000, 1.5), InvasionService.BandOf(40_000, 1.5));
    }

    /// <summary>Moves the clock into the next weekly Gloop Tide occurrence of the rules calendar (Saturday 01:00 UTC).</summary>
    private (string occurrence, string key) EnterWeeklyGloop()
    {
        var content = RogueStars.Rules.Content.ContentDb.Default;
        var ev = content.LiveOpsSchedule.Single(x => x.Id == "weekly_gloop_tide");
        Assert.True(ev.Schedule.TryNext(_app.Time.GetUtcNow().ToUnixTimeMilliseconds(), out long start, out _));
        _app.Time.Now = DateTimeOffset.FromUnixTimeMilliseconds(start + 3_600_000);
        string occ = RogueStars.Rules.Systems.LiveOpsSystem.OccurrenceId(ev.Id, start);
        return (occ, InvasionService.KeyFor(occ));
    }

    [Fact]
    public async Task CalendarOccurrences_AreMaterialisedOnce_KeyedByOccurrence()
    {
        var (occ, key) = EnterWeeklyGloop();
        Assert.Equal("weekly-gloop-tide-" + occ.Split('@')[1], key);
        var p = await _app.PlayerAsync("cal1");
        for (int i = 0; i < 2; i++)
        {
            var (s, body) = await p.GetAsync("/v1/invasions");
            Assert.Equal(200, s);
            var list = body.GetProperty("invasions").EnumerateArray().ToList();
            var inv = Assert.Single(list);
            Assert.Equal(key, inv.GetProperty("id").GetString());
            Assert.Equal(occ, inv.GetProperty("occurrenceId").GetString());
            Assert.Equal("gloop_tide", inv.GetProperty("typeId").GetString());
            Assert.Equal("Kraken Tide", inv.GetProperty("name").GetString()); // the Kraken Sovereign invades (2026-12-02)
            Assert.True(inv.GetProperty("scheduled").GetBoolean());
        }
        var job = (await PlayerClient.Read(await _app.JobClient().PostAsync("/internal/jobs/invasion-start", null))).GetProperty("result");
        Assert.Empty(job.GetProperty("created").EnumerateArray());
        Assert.Equal(key, job.GetProperty("active")[0].GetString());

        // invasions v2: a score is found by the rules occurrence id
        await Invasions.RecordScoreAsync(p.PlayerId, occ, 60, default);
        Assert.Equal(60, (await p.GetAsync($"/v1/invasions/{key}/bracket")).Body.GetProperty("score").GetInt64());
    }

    [Fact]
    public async Task InvasionStartJob_CreatesTheInstance_AndExtraInvasionsFollowTheCalendarRules()
    {
        var (_, key) = EnterWeeklyGloop();
        var job = (await PlayerClient.Read(await _app.JobClient().PostAsync("/internal/jobs/invasion-start", null))).GetProperty("result");
        Assert.Equal(key, job.GetProperty("created")[0].GetString());

        long now = _app.Time.GetUtcNow().ToUnixTimeMilliseconds();
        async Task<(int, System.Text.Json.JsonElement)> Create(string type) => await PlayerClient.ReadWithStatus(
            await _app.JobClient().PostAsJsonAsync("/internal/invasions", new { typeId = type, startsMs = now, endsMs = now + 3_600_000 }));
        var (s1, e1) = await Create("gloop_tide");
        Assert.Equal(409, s1);
        Assert.Equal("invasion_type_already_running", e1.GetProperty("error").GetString());
        var (s2, ok) = await Create("void_choir");
        Assert.Equal(200, s2);
        Assert.Equal("server_void_choir@" + now, ok.GetProperty("invasion").GetProperty("occurrenceId").GetString());
        Assert.Equal("server-void-choir-" + now, ok.GetProperty("invasion").GetProperty("id").GetString());
        var (s3, e3) = await Create("prism_horde");
        Assert.Equal(409, s3);
        Assert.Equal("too_many_invasions", e3.GetProperty("error").GetString());

        var p = await _app.PlayerAsync("cal2");
        var (_, body) = await p.GetAsync("/v1/invasions");
        Assert.Equal(2, body.GetProperty("invasions").GetArrayLength());
    }
}
