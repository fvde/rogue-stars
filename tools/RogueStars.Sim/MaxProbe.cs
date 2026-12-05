using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Sim;

/// <summary>
/// The balance anchor of the worm level rework (owner 2026-12-04): "a player with max parts and level should struggle at portal
/// level 300". Builds that player — six parts at MythicSS, level cap, awakened, five Mythic runes each; worm level 500 with all
/// 50 talent tiers; nothing else (no hero, mount, aliens, laboratory or City: the room for more ways to gain strength) — and
/// plays full auto runs (no revives) at the given main levels. Prints the win rate per level.
/// </summary>
public static class MaxProbe
{
    public static GameState Player(ContentDb c, GameEngine e)
    {
        var s = e.NewPlayer("max_probe", SimPlayer.T0, 7);
        s.Flags.Add(Features.DevUnlockAllFlag);
        s.Counters[Requirements.MainLevelCounter] = 999;
        for (int i = 1; i <= 999 && i <= c.Campaign.MaterializedLevels; i++) s.Run.Levels[c.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1 };
        s.Worm.TalentRoad = WormSystem.TalentRoad;
        s.Worm.Level = c.WormConfig.MaxLevel;
        s.Worm.TalentTiersDone = c.WormConfig.TalentTiers.Count;
        s.Parts.Items.Clear(); s.Parts.Equipped.Clear();
        var weights = c.WormConfig.PowerWeights;
        int n = 0;
        foreach (var slot in PartsSystem.AllSlots)
        {
            PartItem best = null; double bestPower = -1;
            foreach (var def in c.PartsConfig.Defs.Values)
            {
                if (!PartsSystem.Fits(def, slot)) continue;
                var it = new PartItem { Uid = "p" + (n++).ToString("D6"), DefId = def.Id, Rarity = (int)PartRarity.MythicSS, Awaken = 1 };
                it.Level = PartsSystem.LevelCap(c, it);
                var blk = PartsSystem.PartStats(s, c, it);
                double p = 0; foreach (var w in weights) p += blk.Value(w.Key) * w.Value;
                if (p > bestPower) { bestPower = p; best = it; }
            }
            if (best == null) continue;
            s.Parts.Items[best.Uid] = best;
            s.Parts.Equipped[slot] = best.Uid;
            string[] runes = { "rune_fury", "rune_vigor", "rune_fury", "rune_bulwark", "rune_ruin" };
            for (int r = 0; r < c.PartsConfig.MaxRuneSlots; r++)
            {
                var rune = new RuneItem { Uid = "r" + (n++).ToString("D6"), DefId = runes[r % runes.Length], Rarity = (int)c.PartsConfig.RuneMaxRarity, SocketedIn = best.Uid };
                s.Parts.Runes[rune.Uid] = rune;
                best.Runes.Add(rune.Uid);
            }
            best.ForgedSlots = c.PartsConfig.MaxRuneSlots;
        }
        return s;
    }

    public static string Run(ContentDb c, int[] levels, int runs)
    {
        var e = new GameEngine(c);
        var sb = new System.Text.StringBuilder();
        var s0 = Player(c, e);
        var lo = e.BuildLoadout(s0, SimPlayer.T0);
        sb.AppendLine($"max player: power {lo.Power:N0}, HP {lo.WormStats.Value(StatId.Hp):N0}, ATK {lo.WormStats.Value(StatId.Atk):N0}, DEF {lo.WormStats.Value(StatId.Def):N0}");
        foreach (int lv in levels)
        {
            int won = 0, boss = 0;
            for (int k = 0; k < runs; k++)
            {
                var s = Player(c, e);
                s.Run.RunsStarted = k * 7919 + lv;
                long now = SimPlayer.T0 + k * 1000;
                var r = e.Execute(ref s, new RunStart { LevelId = c.MainLevelId(lv), Mode = RunMode.Normal }, now);
                if (!r.Ok) { sb.AppendLine($"level {lv}: cannot start ({r.Error})"); break; }
                for (int i = 0; i < 3000 && s.Run.Active != null; i++)
                {
                    var a = s.Run.Active;
                    var step = a.Phase == RunPhase.LoopChoice ? e.Execute(ref s, new RunLoopReturn(), now) : a.Phase == RunPhase.InvasionChoice ? e.Execute(ref s, new RunInvasionFlee(), now) : e.Execute(ref s, new RunAutoStep { Farming = true }, now);
                    if (!step.Ok) { e.Execute(ref s, new RunAbandon(), now); break; }
                    if (step.Events.Exists(ev => ev.Type == "run_boss_fight")) boss++;
                }
                if (s.Run.LastSummary != null && s.Run.LastSummary.Won) won++;
            }
            sb.AppendLine($"level {lv}: won {won}/{runs} ({100 * won / Math.Max(1, runs)}%), boss reached {boss}");
        }
        return sb.ToString();
    }
}
