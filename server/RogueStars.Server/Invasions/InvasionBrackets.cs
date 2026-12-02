using System.Text.Json.Serialization;
using RogueStars.Rules.Core;
using RogueStars.Server.Commands;
using RogueStars.Server.Infrastructure;
using RogueStars.Server.Storage;

namespace RogueStars.Server.Invasions;

/// <summary>A guild in an invasion bracket: its score (the sum of its members' attempt scores) and who scored.</summary>
public sealed class BracketGuild
{
    public string GuildId { get; set; } = "";
    public string Name { get; set; } = "";
    public long Power { get; set; }
    public long Score { get; set; }
    public Dictionary<string, long> Scorers { get; set; } = new();
    /// <summary>The rank chest was mailed to its scorers (resolution is resumable).</summary>
    public bool Paid { get; set; }
}

/// <summary>Invasions v2 (docs/design/invasions.md): 6 guilds of similar total power competing in one invasion.</summary>
public sealed class InvasionBracket : IMemberGroup
{
    public string Id { get; set; } = "";
    public string InvasionId { get; set; } = "";
    public int Band { get; set; }
    public List<BracketGuild> Guilds { get; set; } = new();

    [JsonIgnore] public int MemberCount => Guilds.Count;
    public bool HasMember(string guildId) => Guilds.Any(g => g.GuildId == guildId);
    public BracketGuild? Guild(string guildId) => Guilds.FirstOrDefault(g => g.GuildId == guildId);
    public List<BracketGuild> Ranked() => Guilds.OrderByDescending(g => g.Score).ThenBy(g => g.GuildId, StringComparer.Ordinal).ToList();
}

/// <summary>Which bracket a guild plays an invasion in.</summary>
public sealed class InvasionGuildEntry
{
    public string BracketId { get; set; } = "";
}

/// <summary>A player's score in one invasion (all attempts).</summary>
public sealed class InvasionPlayerScore
{
    public long Score { get; set; }
    public int Attempts { get; set; }
}

public sealed partial class InvasionService
{
    /// <summary>Power band of a guild: bands of ×BracketPowerBand total power, so a bracket's guilds are of similar strength.</summary>
    public static int BandOf(long power, double band) => power <= 1000 ? 0 : (int)Math.Floor(Math.Log(power / 1000.0, Math.Max(1.05, band)));

    /// <summary>
    /// An attempt ended alive (rules event "invasion_score"): the player's score, their guild's contribution (guild XP) and the
    /// guild's bracket score. The guild joins a bracket of similar power at its first score in the invasion.
    /// </summary>
    public async Task RecordScoreAsync(string playerId, string occurrenceId, long score, CancellationToken ct)
    {
        if (score <= 0 || string.IsNullOrEmpty(occurrenceId)) return;
        await MaterialiseScheduledAsync(ct);
        var doc = await docs.GetAsync<Invasion>(Collections.Invasions, KeyFor(occurrenceId), ct);
        if (doc == null) // an extra (server-pushed) instance keeps its own id: find it by its occurrence
            foreach (var d in await docs.ListAsync<Invasion>(Collections.Invasions, null, 500, ct))
                if (OccurrenceOf(d.Value) == occurrenceId) { doc = d; break; }
        if (doc == null) { log.LogWarning("Invasion score for unknown occurrence {Occurrence} by {PlayerId}", occurrenceId, playerId); return; }
        var inv = doc.Value;
        await docs.MutateAsync<InvasionPlayerScore>(Collections.InvasionPlayers, ParticipantId(inv.Id, playerId), p =>
        {
            p ??= new InvasionPlayerScore();
            p.Score += score;
            p.Attempts++;
            return p;
        }, ct);
        await guilds.AddInvasionContributionAsync(playerId, score, ct); // guild progress (XP)
        var guildId = await guilds.GuildIdOfAsync(playerId, ct);
        if (guildId == null) return; // no guild: the attempt's own loot only
        var bracketId = await BracketOfAsync(inv, guildId, ct);
        await docs.MutateAsync<InvasionBracket>(Collections.InvasionBrackets, bracketId, b =>
        {
            var g = b?.Guild(guildId);
            if (b == null || g == null) return null;
            g.Score += score;
            g.Scorers[playerId] = (g.Scorers.TryGetValue(playerId, out var v) ? v : 0) + score;
            return b;
        }, ct);
    }

    private async Task<string> BracketOfAsync(Invasion inv, string guildId, CancellationToken ct)
    {
        string entryId = inv.Id + "_" + guildId;
        var entry = await docs.GetAsync<InvasionGuildEntry>(Collections.InvasionGuilds, entryId, ct);
        if (entry != null) return entry.Value.BracketId;
        var guild = await guilds.GetAsync(guildId, ct);
        long power = 0;
        foreach (var m in guild.Members)
        {
            try { power += (await players.LoadoutAsync(m.PlayerId, ct)).Power; }
            catch (ApiException) { } // a member without a session counts 0
        }
        var tune = engine.Content.InvasionRuns;
        int band = BandOf(power, tune.BracketPowerBand);
        string prefix = inv.Id + "_b" + band;
        string id = await GroupAssigner.AssignAsync<InvasionBracket>(docs, Collections.InvasionBracketCursors, prefix, Collections.InvasionBrackets,
            prefix, Math.Max(2, tune.BracketSize), bid => new InvasionBracket { Id = bid, InvasionId = inv.Id, Band = band },
            b => b.Guilds.Add(new BracketGuild { GuildId = guildId, Name = guild.Name, Power = power }), guildId, ct);
        await docs.TryPutAsync(Collections.InvasionGuilds, entryId, new InvasionGuildEntry { BracketId = id }, 0, ct);
        return id;
    }

    /// <summary>The player's score and their guild's bracket standings in an invasion (GET /v1/invasions/{id}/bracket).</summary>
    public async Task<object> BracketStatusAsync(string playerId, string invasionId, CancellationToken ct)
    {
        var inv = await GetAsync(invasionId, ct);
        var mine = await docs.GetAsync<InvasionPlayerScore>(Collections.InvasionPlayers, ParticipantId(inv.Id, playerId), ct);
        var guildId = await guilds.GuildIdOfAsync(playerId, ct);
        InvasionBracket? bracket = null;
        if (guildId != null)
        {
            var entry = await docs.GetAsync<InvasionGuildEntry>(Collections.InvasionGuilds, inv.Id + "_" + guildId, ct);
            if (entry != null) bracket = (await docs.GetAsync<InvasionBracket>(Collections.InvasionBrackets, entry.Value.BracketId, ct))?.Value;
        }
        return new
        {
            ok = true,
            invasion = inv,
            score = mine?.Value.Score ?? 0,
            attempts = mine?.Value.Attempts ?? 0,
            guildId,
            bracket = bracket?.Ranked().Select((g, i) => new { rank = i + 1, g.GuildId, g.Name, g.Score, mine = g.GuildId == guildId }),
        };
    }

    /// <summary>Pays an ended invasion's brackets: each guild's rank chest to every member who scored. Resumable (Paid flags).</summary>
    private async Task<(int brackets, int mailed)> PayBracketsAsync(Invasion inv, CancellationToken ct)
    {
        var tune = engine.Content.InvasionRuns;
        int brackets = 0, mailed = 0;
        foreach (var doc in await docs.ListAsync<InvasionBracket>(Collections.InvasionBrackets, inv.Id + "_b", 1000, ct))
        {
            brackets++;
            var ranked = doc.Value.Ranked();
            for (int i = 0; i < ranked.Count; i++)
            {
                var g = ranked[i];
                if (g.Paid || g.Score <= 0) continue;
                var rewards = tune.GuildRankRewards[Math.Min(i, tune.GuildRankRewards.Count - 1)];
                foreach (var scorer in g.Scorers.Keys)
                {
                    await hooks.SendMailAsync(scorer, new MailArgs
                    {
                        Title = "Invasion: guild rank " + (i + 1),
                        Body = $"{g.Name} placed {i + 1} of {ranked.Count} against {inv.Name}.",
                        Source = "invasion_guild",
                        Rewards = rewards.Select(r => new Reward(r.Kind, r.Id, r.Amount, r.Rarity)).ToList(),
                    }, $"inv-guild-{inv.Id}-{scorer}", ct);
                    mailed++;
                }
                string gid = g.GuildId;
                await docs.MutateAsync<InvasionBracket>(Collections.InvasionBrackets, doc.Value.Id, b =>
                {
                    var bg = b?.Guild(gid);
                    if (b == null || bg == null || bg.Paid) return null;
                    bg.Paid = true;
                    return b;
                }, ct);
            }
        }
        return (brackets, mailed);
    }
}
