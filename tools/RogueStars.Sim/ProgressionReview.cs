using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Sim;

/// <summary>
/// Worm progression review (--progression-review): bots play the real rules for --days; at the end of every day the worm's
/// Power score is split by source with an exact Shapley attribution over the power formula (WormSystem.ComputePower), next to
/// what each source has absorbed so far (currency invested, derived from the state) and the marginal power per currency of
/// the next step of the leveled sources. Writes progression_daily.csv (one row per profile × seed × day),
/// progression_threat.csv (the campaign threat curve per main level) and, for "spend only when stuck" profiles
/// (SpendProfile.Stuck), progression_stuck.csv (every lost frontier level and its spend pass) into --out.
/// </summary>
public static class ProgressionReview
{
    /// <summary>Power sources (Shapley players). City adds no weighted stat (XP gain / alien power only), so it has no group.</summary>
    public static readonly string[] Groups =
    {
        "base", "worm_levels", "talents", "lab", "parts", "part_levels", "runes", "part_skills", "heroes", "mounts", "aliens",
    };
    private const int GMount = 9, GAliens = 10;

    private static readonly StatId[] Weighted =
    {
        StatId.Hp, StatId.Atk, StatId.Def, StatId.Speed, StatId.CritChance, StatId.CritDamage, StatId.Dodge, StatId.ComboChance,
        StatId.CounterChance, StatId.DamageReduction, StatId.LifeSteal,
    };

    /// <summary>One source's contribution: flat / percent per weighted stat, meta skills, mount damage %, alien share %.</summary>
    private sealed class Part
    {
        public double[] Flat = new double[Weighted.Length], Pct = new double[Weighted.Length];
        public HashSet<string> Skills = new();
        public double MountPct; // mount: base % + mount damage × weight (applied only with the mount group)
        public double AlienPct;  // squad: Σ alien share %

        public void Add(StatBlock b)
        {
            for (int i = 0; i < Weighted.Length; i++)
            {
                Flat[i] += b.Flat.TryGetValue(Weighted[i], out var f) ? f : 0;
                Pct[i] += b.Percent.TryGetValue(Weighted[i], out var p) ? p : 0;
            }
        }
        public void Add(StatMod m) { var b = new StatBlock(); b.Add(m); Add(b); }
    }

    public static void Run(string profiles, int days, int seeds, string outDir)
    {
        var prof = new List<(TimeProfile t, SpendProfile s)>();
        foreach (var p in profiles.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = p.Split(':');
            prof.Add((TimeProfile.ByName(parts[0]), SpendProfile.ByName(parts[1])));
        }
        var jobs = prof.SelectMany(p => Enumerable.Range(1, seeds).Select(seed => (p.t, p.s, seed: (long)seed))).ToList();
        var rows = new ConcurrentDictionary<(string, long), List<string>>();
        var stuck = new ConcurrentDictionary<(string, long), List<string>>();
        string header = null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, j =>
        {
            var p = new SimPlayer(j.t, j.s, j.seed);
            var list = new List<string>();
            for (int d = 0; d < days; d++)
            {
                p.PlayDay(d);
                var (h, line) = Row(p, d + 1);
                header ??= h;
                list.Add(j.t.Name + " " + j.s.Name + "," + j.seed + "," + line);
            }
            rows[(j.t.Name + " " + j.s.Name, j.seed)] = list;
            if (j.s.HoardsUntilStuck) stuck[(j.t.Name + " " + j.s.Name, j.seed)] = StuckRows(p, j.t.Name + " " + j.s.Name, j.seed);
            Console.WriteLine($"done {j.t.Name} {j.s.Name} seed {j.seed}: {sw.Elapsed.TotalSeconds:0}s, main level {p.S.Counter(Requirements.MainLevelCounter)}, power {p.Power}");
        });
        Directory.CreateDirectory(outDir);
        var sb = new StringBuilder("profile,seed," + header + "\n");
        foreach (var kv in rows.OrderBy(k => k.Key.Item1).ThenBy(k => k.Key.Item2)) foreach (var l in kv.Value) sb.Append(l).Append('\n');
        File.WriteAllText(Path.Combine(outDir, "progression_daily.csv"), sb.ToString());
        if (!stuck.IsEmpty)
        {
            var st = new StringBuilder("profile,seed,day,level,power_before,power_after," + string.Join(",", SimPlayer.StuckSources.Select(x => "gain_" + x))
                + "," + string.Join(",", SimPlayer.StuckSources.Select(x => "spent_" + x)) + ",retry_won,retry_day\n");
            foreach (var kv in stuck.OrderBy(k => k.Key.Item1).ThenBy(k => k.Key.Item2)) foreach (var l in kv.Value) st.Append(l).Append('\n');
            File.WriteAllText(Path.Combine(outDir, "progression_stuck.csv"), st.ToString());
        }
        File.WriteAllText(Path.Combine(outDir, "progression_threat.csv"), Threat(SimContent.Create(), 600));
        RulesTables(SimContent.Create(), outDir);
        Console.WriteLine($"wrote {outDir}/progression_daily.csv and progression_threat.csv in {sw.Elapsed.TotalSeconds:0}s");
    }

    /// <summary>One CSV row per stuck event: Power before / after, Power gain and currency spent per source, the retry's result.</summary>
    private static List<string> StuckRows(SimPlayer p, string profile, long seed)
    {
        var list = new List<string>();
        foreach (var e in p.StuckLog)
        {
            var gains = SimPlayer.StuckSources.Select(src => e.Spends.Where(x => x.source == src).Sum(x => x.powerGain).ToString(CultureInfo.InvariantCulture));
            var spent = SimPlayer.StuckSources.Select(src => "\"" + string.Join(";", e.Spends.Where(x => x.source == src).SelectMany(x => x.spent)
                .Select(kv => kv.Key + ":" + kv.Value)) + "\"");
            list.Add(string.Join(",", profile, seed, e.Day, e.Level, e.PowerBefore, e.PowerAfter, string.Join(",", gains), string.Join(",", spent),
                e.RetryWon == null ? "" : e.RetryWon.Value ? "1" : "0", e.RetryWon == null ? "" : e.RetryDay.ToString()));
        }
        return list;
    }

    /// <summary>Threat position, enemy multiplier (with the early-level ease on HP / ATK) and reward scale per main level.</summary>
    public static string Threat(ContentDb c, int maxLevel)
    {
        var sb = new StringBuilder("level,threat,mult,early_hp_pct,early_atk_pct,mult_eased,reward_scale,stamina\n");
        for (int n = 1; n <= maxLevel; n++)
        {
            double t = c.Campaign.ThreatAt(n), m = c.ThreatMultiplierAt(t);
            double hp = c.Campaign.EarlyHpPct(n), atk = c.Campaign.EarlyAtkPct(n);
            // HP and ATK both scale a fight's strength, so the eased multiplier is the geometric mean of the two eased factors
            double eased = m * Math.Sqrt((1 + hp / 100) * (1 + atk / 100));
            int ch = c.Campaign.ChapterOf(n);
            sb.Append(string.Join(",", n, F(t), F(m), F(hp), F(atk), F(eased), F(c.MainRewardScale(ch)),
                Math.Min(c.Campaign.StaminaMax, c.Campaign.StaminaBase + ch))).Append('\n');
        }
        return sb.ToString();
    }


    /// <summary>Raw power of a stat block on its own (weights only; percent parts on the given reference stats).</summary>
    private static double RawPower(ContentDb c, StatBlock b, StatBlock reference = null)
    {
        double p = 0;
        foreach (var kv in c.WormConfig.PowerWeights)
        {
            double f = b.Flat.TryGetValue(kv.Key, out var x) ? x : 0, pc = b.Percent.TryGetValue(kv.Key, out var y) ? y : 0;
            double refFlat = reference != null && reference.Flat.TryGetValue(kv.Key, out var z) ? z : 0;
            p += (f + refFlat * pc / 100.0) * kv.Value;
        }
        return p;
    }

    /// <summary>Per-step rule tables (progression_rules_*.csv): cost and raw power of every step of every source.</summary>
    public static void RulesTables(ContentDb c, string outDir)
    {
        var w = c.WormConfig;
        void Write(string name, StringBuilder sb) => File.WriteAllText(Path.Combine(outDir, "progression_rules_" + name + ".csv"), sb.ToString());

        var sb = new StringBuilder("level,biomass_to_next,biomass_cum,raw_power_levels,milestone_pct\n");
        long cum = 0;
        for (int l = 1; l <= w.MaxLevel; l++)
        {
            double raw = RawPower(c, ProgressionUtil.Scaled(w.StatsPerLevel, l - 1));
            sb.Append(string.Join(",", l, l < w.MaxLevel ? w.LevelCosts[l] : 0, cum, F(raw), (w.MilestoneEvery > 0 ? l / w.MilestoneEvery : 0) * 3)).Append('\n');
            if (l < w.MaxLevel) cum += w.LevelCosts[l];
        }
        Write("worm_levels", sb);

        sb = new StringBuilder("tier,req_worm_level,max_rank,rank_cost_first,rank_cost_last,tier_biomass_total,raw_power_tier,hp_per_rank,atk_per_rank,def_per_rank,completion_pct,perk\n");
        foreach (var t in w.TalentTiers)
        {
            long tot = t.RankUpCost; double raw = 0;
            foreach (var b in t.Buttons) { for (int r = 0; r < b.MaxRank; r++) tot += b.RankCost(r); raw += RawPower(c, ProgressionUtil.Scaled(new[] { b.PerRank }, b.MaxRank)); }
            var b0 = t.Buttons[0];
            sb.Append(string.Join(",", t.Index + 1, t.RequiredWormLevel, b0.MaxRank, b0.RankCost(0), b0.RankCost(b0.MaxRank - 1), tot, F(raw),
                F(t.Buttons[0].PerRank.Flat), F(t.Buttons[1].PerRank.Flat), F(t.Buttons[2].PerRank.Flat),
                F(t.CompletionStats.Count > 0 ? t.CompletionStats[0].Percent : 0), "\"" + t.Perk?.Description + "\"")).Append('\n');
        }
        Write("talents", sb);

        sb = new StringBuilder("rarity,name,level_cap,rune_slots,skills,metal,raw_power_lv1_avg,raw_power_cap_avg,ore_to_cap,gear_to_cap,climb_copies,climb_others,climb_metal,climb_ore\n");
        var pc = c.PartsConfig;
        for (int r = 0; r < pc.Rarities.Count; r++)
        {
            var rd = pc.Rarities[r];
            var defs = pc.Defs.Values.Where(d => r >= (int)PartRarity.Mythic ? d.IsMythic : (int)d.Rarity == r).ToList();
            var refWorm = new StatBlock().AddAll(w.BaseStats);
            double lv1 = defs.Average(d => RawPower(c, PartsSystem.DefStats(c, d, 1), refWorm));
            double cap = defs.Average(d => RawPower(c, PartsSystem.DefStats(c, d, rd.LevelCap), refWorm));
            long ore = 0, gear = 0; for (int l = 1; l < rd.LevelCap; l++) { ore += pc.LevelOreCosts[l]; gear += pc.LevelGearCoreCosts[l]; }
            sb.Append(string.Join(",", r, rd.Name, rd.LevelCap, rd.RuneSlots, rd.SkillCount, rd.Metal, F(lv1), F(cap), ore, gear,
                rd.Climb?.Copies ?? 0, rd.Climb?.Others ?? 0, rd.Climb?.Metal ?? 0, rd.Climb?.Ore ?? 0)).Append('\n');
        }
        Write("parts", sb);

        sb = new StringBuilder("rune,stat,percent,base_value,common,rare,epic,legendary,mythic\n");
        foreach (var ru in pc.Runes.Values)
            sb.Append(string.Join(",", ru.Id, ru.Stat, ru.IsPercent, F(ru.BaseValue), string.Join(",", pc.RuneRarityMultipliers.Select(m => F(ru.BaseValue * m))))).Append('\n');
        Write("runes", sb);

        // research cost by tier × level (owner 2026-11-30: depth + level, not the research count), with the tree's node counts
        sb = new StringBuilder("tier,level,hours,data,nodes,stat_nodes\n");
        int maxTier = c.LabResearch.Values.Max(d => d.Tier);
        for (int t = 1; t <= maxTier; t++)
            for (int lv = 1; lv <= ContentDb.LabLevels; lv++)
                sb.Append(string.Join(",", t, lv, F(c.LabTuning.Hours(t, lv)), c.LabTuning.DataCost(t, lv), c.LabResearch.Values.Count(d => d.Tier == t && d.Levels.Count >= lv),
                    c.LabResearch.Values.Count(d => d.Tier == t && d.Kind == LabNodeKind.Stat))).Append('\n');
        Write("lab_research", sb);
        sb = new StringBuilder("node,name,kind,branch,tier,levels,default,stat,per_level,stat_max,power_weighted,data_total,hours_total,requires\n");
        foreach (var d in c.LabResearch.Values.OrderBy(d => d.Branch).ThenBy(d => d.Tier).ThenBy(d => d.Id, StringComparer.Ordinal))
        {
            string st = d.Kind == LabNodeKind.Stat ? string.Join(" ", d.Levels[^1].Stats.Select(m => m.Stat.ToString()).Distinct()) : "";
            var first = d.Kind == LabNodeKind.Stat ? d.Levels[0].Stats[0] : null;
            string per = first == null ? "" : first.Percent != 0 ? "+" + F(first.Percent) + "%" : "+" + F(first.Flat);
            var last = d.Kind == LabNodeKind.Stat ? d.Levels[^1].Stats[0] : null;
            string max = last == null ? "" : last.Percent != 0 ? "+" + F(last.Percent) + "%" : "+" + F(last.Flat);
            bool weighted = d.Kind == LabNodeKind.Stat && d.Levels[^1].Stats.Any(m => w.PowerWeights.ContainsKey(m.Stat));
            long data = 0; double hours = 0;
            for (int lv = d.DefaultResearched ? 2 : 1; lv <= d.Levels.Count; lv++) { data += c.LabTuning.DataCost(d.Tier, lv); hours += c.LabTuning.Hours(d.Tier, lv); }
            string req = string.Join(d.RequireAll ? " + " : " / ", d.Requires.Select(r => r.ResearchId));
            sb.Append(string.Join(",", d.Id, "\"" + d.Name + "\"", d.Kind, d.Branch, d.Tier, d.Levels.Count, d.DefaultResearched, st, per, max, weighted, data, F(hours), "\"" + req + "\"")).Append('\n');
        }
        Write("lab_nodes", sb);

        sb = new StringBuilder("stars,shards_to_star,shards_cum,hero_star_stat_pct,hero_level_cap,hero_trait_skills,mount_between_steps,mount_damage_pct_from_stars,mount_level_cap,mount_skills\n");
        string anyHero = c.HeroConfig.Defs.Keys.OrderBy(x => x, StringComparer.Ordinal).First();
        string anyMount = c.MountConfig.Defs.Keys.OrderBy(x => x, StringComparer.Ordinal).First();
        for (int st = 1; st <= 10; st++)
            sb.Append(string.Join(",", st, c.ShardStars.StepCosts[st], c.ShardStars.TotalTo(st), F(c.HeroConfig.StarStatPercent[st]), c.HeroConfig.MaxLevel(st),
                c.HeroConfig.Defs.Values.Average(h => ProgressionUtil.ResolveSkillSteps(h.Traits, x => x.Star <= st).Count),
                c.MountConfig.BetweenSteps(st), c.MountConfig.BetweenSteps(st) * c.MountConfig.DamagePctPerStep, c.MountConfig.MaxLevel(st),
                c.MountConfig.Defs.Values.Average(m => ProgressionUtil.ResolveSkillSteps(m.Weapons, x => x.Star <= st).Count))).Append('\n');
        Write("stars", sb);

        sb = new StringBuilder("level,hero_xp_to_next,hero_xp_cum,mount_fuel_to_next,mount_fuel_cum\n");
        long hx = 0, fu = 0;
        for (int l = 1; l <= 120; l++)
        {
            long a = l < c.HeroConfig.LevelXpCosts.Count ? c.HeroConfig.LevelXpCosts[l] : 0, b = l < c.MountConfig.LevelFuelCosts.Count ? c.MountConfig.LevelFuelCosts[l] : 0;
            sb.Append(string.Join(",", l, a, hx, b, fu)).Append('\n'); hx += a; fu += b;
        }
        Write("hero_mount_levels", sb);

        sb = new StringBuilder("species,name,rarity,share_pct_1star,share_pct_10star\n");
        foreach (var a in c.AlienTypes.Values.OrderBy(x => x.Rarity).ThenBy(x => x.Id, StringComparer.Ordinal))
            sb.Append(string.Join(",", a.Id, "\"" + a.Name + "\"", a.Rarity, F(w.PowerAlienBasePct + w.PowerAlienPerRarityPct * (int)a.Rarity),
                F(w.PowerAlienBasePct + w.PowerAlienPerRarityPct * (int)a.Rarity + w.PowerAlienPerStarPct * 9))).Append('\n');
        Write("aliens", sb);
    }

    private static string F(double v) => double.IsNaN(v) || double.IsInfinity(v) ? "" : Math.Round(v, 4).ToString(CultureInfo.InvariantCulture);

    // ---- one day -----------------------------------------------------------------------------------

    private static (string header, string line) Row(SimPlayer p, int day)
    {
        var s = p.S; var c = p.C; var w = c.WormConfig;
        var cols = new List<(string, double)>();
        void A(string n, double v) => cols.Add((n, v));

        var engine = p.E.BuildLoadout(s, p.Now);
        var parts = Extract(s, c);
        double[] shap = Shapley(parts, w, out double total);
        A("day", day);
        A("main_level", s.Counter(Requirements.MainLevelCounter));
        A("power", engine.Power);
        A("power_check", Math.Round(total));
        for (int g = 0; g < Groups.Length; g++) A("pw_" + Groups[g], shap[g]);

        // state summary
        A("worm_level", s.Worm.Level);
        A("talent_tier", s.Worm.TalentTiersDone);
        var eq = s.Parts.Equipped.Values.Select(u => s.Parts.Items[u]).ToList();
        A("part_rarity_avg", eq.Count == 0 ? 0 : eq.Average(x => x.Rarity));
        A("part_level_avg", eq.Count == 0 ? 0 : eq.Average(x => x.Level));
        A("parts_mythic_eq", eq.Count(x => x.Rarity >= (int)PartRarity.Mythic));
        A("runes_socketed", eq.Sum(x => x.Runes.Count(r => !string.IsNullOrEmpty(r) && s.Parts.Runes.ContainsKey(r))));
        A("part_skills", parts[7].Skills.Count);
        A("lab_done", Metrics.LabDone(s));
        var hero = HeroSystem.Get(s, s.Heroes.Equipped);
        A("heroes_owned", s.Heroes.Owned.Count);
        A("hero_stars", hero?.Stars ?? 0);
        A("hero_level", hero?.Level ?? 0);
        A("hero_stars_total", s.Heroes.Owned.Values.Sum(h => h.Stars));
        var mount = MountSystem.Get(s, s.Mounts.Active);
        A("mounts_owned", s.Mounts.Owned.Count);
        A("mount_stars", mount?.Stars ?? 0);
        A("mount_level", mount?.Level ?? 0);
        var squad = AlienSystem.ActiveSquad(s, c);
        A("squad_size", squad.Count);
        A("squad_stars_avg", squad.Count == 0 ? 0 : squad.Average(id => s.Aliens.Owned[id].Stars));
        A("buildings", s.City.Buildings.Count(CitySystem.IsBuilt));
        A("meta_skills", engine.MetaSkillIds.Count);

        // invested so far (derived from the state; Shapley power ÷ this = average value)
        long wormLv = 0; for (int l = 1; l < s.Worm.Level; l++) wormLv += w.LevelCosts[l];
        long talents = 0;
        for (int t = 0; t < w.TalentTiers.Count && t <= s.Worm.TalentTiersDone; t++)
        {
            var tier = w.TalentTiers[t]; bool done = t < s.Worm.TalentTiersDone;
            foreach (var b in tier.Buttons)
            {
                int ranks = done ? b.MaxRank : WormSystem.Rank(s, b.Key);
                for (int r = 0; r < ranks; r++) talents += b.RankCost(r);
            }
            if (done) talents += tier.RankUpCost;
        }
        A("inv_biomass_worm_levels", wormLv);
        A("inv_biomass_talents", talents);
        A("inv_ore_part_levels", eq.Sum(x => x.SpentOre));
        A("inv_gear_part_levels", eq.Sum(x => x.SpentGearCores));
        long climbOre = 0, climbMetal = 0;
        foreach (var x in eq)
            for (int r = (int)PartRarity.Mythic + 1; r <= x.Rarity; r++) { var st = c.PartsConfig.Rarities[r].Climb; climbOre += st.Ore; climbMetal += st.Metal; }
        A("inv_ore_climbs", climbOre);
        A("inv_metal_climbs", climbMetal);
        long forgeDia = 0, forgeGear = 0;
        foreach (var x in eq) for (int i = 0; i < x.ForgedSlots && i < c.PartsConfig.Forge.Count; i++) { forgeDia += c.PartsConfig.Forge[i].Diamonds; forgeGear += c.PartsConfig.Forge[i].GearCores; }
        A("inv_diamonds_forge", forgeDia);
        A("inv_gear_forge", forgeGear);
        A("inv_cores_awaken", eq.Count(x => x.Awaken > 0) * c.PartsConfig.AwakenCost);
        A("inv_data_lab", LaboratorySystem.DataSpent(s, c));
        long hxp = 0; foreach (var h in s.Heroes.Owned.Values) for (int l = 1; l < h.Level; l++) hxp += c.HeroConfig.LevelXpCosts[l];
        A("inv_heroxp_heroes", hxp);
        A("inv_shards_heroes", s.Heroes.Owned.Values.Sum(h => c.ShardStars.TotalTo(h.Stars)));
        long fuel = 0; foreach (var m in s.Mounts.Owned.Values) for (int l = 1; l < m.Level; l++) fuel += c.MountConfig.LevelFuelCosts[l];
        A("inv_fuel_mounts", fuel);
        A("inv_shards_mounts", s.Mounts.Owned.Values.Sum(m => c.ShardStars.TotalTo(m.Stars)));
        A("inv_shards_aliens", s.Aliens.Owned.Values.Sum(a => c.ShardStars.TotalTo(a.Stars)));
        A("inv_shards_squad", squad.Sum(id => c.ShardStars.TotalTo(s.Aliens.Owned[id].Stars)));
        long cityBio = 0, cityOre = 0;
        foreach (var b in s.City.Buildings.Where(CitySystem.IsBuilt))
        {
            var def = c.Blueprint(b.BlueprintId); if (def == null) continue;
            var costs = new List<Cost>(CitySystem.BuildCost(c, def));
            for (int l = 1; l < b.Level; l++) costs.AddRange(CitySystem.UpgradeCost(c, def, l));
            foreach (var co in costs) { if (co.Currency == Currencies.Biomass) cityBio += co.Amount; else if (co.Currency == Currencies.Ore) cityOre += co.Amount; }
        }
        for (int n = 1; n <= s.City.DugPatches.Count; n++)
            foreach (var co in CitySystem.DigCost(c, n)) { if (co.Currency == Currencies.Biomass) cityBio += co.Amount; else if (co.Currency == Currencies.Ore) cityOre += co.Amount; }
        A("inv_biomass_city", cityBio);
        A("inv_ore_city", cityOre);

        // marginal: power of the next step per currency (full loadout, one group changed)
        double Delta(int g, Action<Part> change)
        {
            var copy = parts.Select(Clone).ToArray();
            change(copy[g]);
            return PowerOf(copy, (1 << Groups.Length) - 1, w) - total;
        }
        double nextLv = double.NaN;
        if (s.Worm.Level < w.MaxLevel)
        {
            int lv = s.Worm.Level;
            double dp = Delta(1, x =>
            {
                foreach (var m in w.StatsPerLevel) x.Add(m);
                if (w.MilestoneEvery > 0 && (lv + 1) % w.MilestoneEvery == 0) foreach (var m in w.MilestoneStats) x.Add(m);
            });
            nextLv = dp / w.LevelCosts[lv] * 1000;
        }
        A("mg_worm_level_per_1k_biomass", nextLv);
        double bestTal = double.NaN;
        var cur = WormSystem.CurrentTier(s, c);
        if (cur != null && s.Worm.Level >= cur.RequiredWormLevel)
            foreach (var b in cur.Buttons)
            {
                int r = WormSystem.Rank(s, b.Key); if (r >= b.MaxRank) continue;
                double v = Delta(2, x => x.Add(b.PerRank)) / b.RankCost(r) * 1000;
                if (double.IsNaN(bestTal) || v > bestTal) bestTal = v;
            }
        A("mg_talent_per_1k_biomass", bestTal);
        double bestPart = double.NaN, sumPart = 0; int nPart = 0;
        foreach (var x in eq)
        {
            if (x.Level >= PartsSystem.LevelCap(c, x) || x.Level >= c.PartsConfig.MaxLevel) continue;
            var def = PartsSystem.Def(c, x);
            long ore = c.PartsConfig.LevelOreCosts[x.Level];
            double v = Delta(5, y => y.Add(ProgressionUtil.Scaled(x.Awaken > 0 ? def.AwakenedStatsPerLevel : def.StatsPerLevel, 1))) / ore * 1000;
            sumPart += v; nPart++;
            if (double.IsNaN(bestPart) || v > bestPart) bestPart = v;
        }
        A("mg_part_level_best_per_1k_ore", bestPart);
        A("mg_part_level_avg_per_1k_ore", nPart == 0 ? double.NaN : sumPart / nPart);
        double heroLv = double.NaN;
        if (hero != null && hero.Level < c.HeroConfig.MaxLevel(hero.Stars))
        {
            var def = c.HeroConfig.Defs[s.Heroes.Equipped];
            heroLv = Delta(8, x => x.Add(ProgressionUtil.Scaled(def.StatsPerLevel, 1))) / c.HeroConfig.LevelXpCosts[hero.Level] * 1000;
        }
        A("mg_hero_level_per_1k_heroxp", heroLv);
        double mountLv = double.NaN;
        if (mount != null && mount.Level < c.MountConfig.MaxLevel(mount.Stars))
            mountLv = Delta(GMount, x => x.MountPct += c.MountConfig.DamagePctPerLevel * w.PowerPerMountStat) / c.MountConfig.LevelFuelCosts[mount.Level] * 1000;
        A("mg_mount_level_per_1k_fuel", mountLv);
        var open = c.LabResearch.Values.Where(d => LaboratorySystem.Entry(s, d.Id).Level < d.Levels.Count && (LaboratorySystem.Entry(s, d.Id).Level > 0 || LaboratorySystem.PrerequisitesMet(s, c, d))).ToList();
        A("next_lab_data_cost", open.Count == 0 ? double.NaN : open.Min(d => LaboratorySystem.NextDataCost(s, c, d)));

        // gross flows of every tracked currency (SimPlayer) and real money
        for (int i = 0; i < SimPlayer.Tracked.Length; i++)
        {
            A("earned_" + SimPlayer.Tracked[i], p.Earned[i]);
            A("spent_" + SimPlayer.Tracked[i], p.SpentRes[i]);
        }
        A("spent_usd", p.SpentCents / 100.0);
        A("runs", p.RunsPlayed);
        A("runs_won", p.RunsWon);
        A("minutes", p.MinutesPlayed);
        return (string.Join(",", cols.Select(x => x.Item1)), string.Join(",", cols.Select(x => F(x.Item2))));
    }

    private static Part Clone(Part x)
    {
        var y = new Part { MountPct = x.MountPct, AlienPct = x.AlienPct };
        Array.Copy(x.Flat, y.Flat, x.Flat.Length); Array.Copy(x.Pct, y.Pct, x.Pct.Length);
        y.Skills.UnionWith(x.Skills);
        return y;
    }

    /// <summary>Each source's share of the loadout, mirroring the loadout contributors (verified against BuildLoadout's Power).</summary>
    private static Part[] Extract(GameState s, ContentDb c)
    {
        var w = c.WormConfig;
        var g = Groups.Select(_ => new Part()).ToArray();
        g[0].Add(new StatBlock().AddAll(w.BaseStats));
        int lv = s.Worm.Level;
        g[1].Add(ProgressionUtil.Scaled(w.StatsPerLevel, lv - 1));
        g[1].Add(ProgressionUtil.Scaled(w.MilestoneStats, w.MilestoneEvery > 0 ? lv / w.MilestoneEvery : 0));
        var tiers = w.TalentTiers;
        for (int i = 0; i < tiers.Count && i <= s.Worm.TalentTiersDone; i++)
        {
            var tier = tiers[i]; bool done = i < s.Worm.TalentTiersDone;
            foreach (var btn in tier.Buttons)
            {
                int ranks = done ? btn.MaxRank : WormSystem.Rank(s, btn.Key);
                if (ranks > 0) g[2].Add(new StatMod(btn.PerRank.Stat, btn.PerRank.Flat * ranks, btn.PerRank.Percent * ranks));
            }
            if (!done) continue;
            foreach (var m in tier.CompletionStats) g[2].Add(m);
            if (tier.Perk != null && tier.Perk.Kind == TalentPerkKinds.Stat) g[2].Add(tier.Perk.Stat);
        }
        foreach (var m in LaboratorySystem.StatBonuses(s, c)) g[3].Add(m);
        foreach (var slot in PartsSystem.AllSlots)
        {
            if (!s.Parts.Equipped.TryGetValue(slot, out var uid)) continue;
            var p = PartsSystem.Get(s, uid);
            if (p == null || !c.PartsConfig.Defs.ContainsKey(p.DefId)) continue;
            var def = PartsSystem.Def(c, p);
            bool aw = p.Awaken > 0;
            g[4].Add(ProgressionUtil.Scaled(aw ? def.AwakenedBaseStats : def.BaseStats, 1 + PartsSystem.ForgeBonusPercent(c, p) / 100.0));
            g[5].Add(ProgressionUtil.Scaled(aw ? def.AwakenedStatsPerLevel : def.StatsPerLevel, Math.Max(0, p.Level - 1)));
            foreach (var ru in p.Runes)
                if (!string.IsNullOrEmpty(ru) && s.Parts.Runes.TryGetValue(ru, out var rune)) g[6].Add(PartsSystem.RuneStat(c, rune));
            foreach (var sk in PartsSystem.PartSkills(c, p)) g[7].Skills.Add(sk);
        }
        g[8].Add(HeroSystem.CollectionStats(s, c));
        var h = HeroSystem.Get(s, s.Heroes.Equipped);
        if (h != null)
        {
            g[8].Add(HeroSystem.HeroStats(c, s.Heroes.Equipped, h));
            foreach (var sk in HeroSystem.TraitSkills(c, s.Heroes.Equipped, h.Stars)) g[8].Skills.Add(sk);
        }
        g[GMount].Add(MountSystem.CollectionStats(s, c));
        var m0 = MountSystem.Get(s, s.Mounts.Active);
        if (m0 != null)
        {
            g[GMount].MountPct = w.PowerMountBasePct + MountSystem.MountStats(c, s.Mounts.Active, m0).Value(StatId.MountPower) * w.PowerPerMountStat;
            foreach (var sk in MountSystem.WeaponSkills(c, s.Mounts.Active, m0.Stars)) g[GMount].Skills.Add(sk);
        }
        foreach (var id in AlienSystem.ActiveSquad(s, c))
        {
            var a = s.Aliens.Owned[id]; var def = c.AlienType(id);
            int rarity = def != null ? (int)def.Rarity : 0;
            g[GAliens].AlienPct += w.PowerAlienBasePct + w.PowerAlienPerRarityPct * rarity + w.PowerAlienPerStarPct * (Math.Max(1, a.Stars) - 1);
        }
        return g;
    }

    /// <summary>WormSystem.ComputePower over the groups in <paramref name="mask"/> (skills de-duplicated across groups).</summary>
    private static double PowerOf(Part[] g, int mask, WormConfig w)
    {
        double stats = 0;
        for (int i = 0; i < Weighted.Length; i++)
        {
            double f = 0, pc = 0;
            for (int j = 0; j < g.Length; j++) if ((mask & (1 << j)) != 0) { f += g[j].Flat[i]; pc += g[j].Pct[i]; }
            if (f != 0) stats += f * (1 + pc / 100.0) * w.PowerWeights[Weighted[i]];
        }
        int skills = 0;
        for (int j = 0; j < g.Length; j++) if ((mask & (1 << j)) != 0) skills += g[j].Skills.Count;
        double p = stats + skills * w.PowerPerSkill;
        if ((mask & (1 << GMount)) != 0 && g[GMount].MountPct > 0) p += stats * g[GMount].MountPct / 100.0;
        if ((mask & (1 << GAliens)) != 0) p += stats * g[GAliens].AlienPct / 100.0;
        return p;
    }

    private static readonly double[] Fact = Enumerable.Range(0, 13).Select(n => Enumerable.Range(1, n).Aggregate(1.0, (a, b) => a * b)).ToArray();

    /// <summary>Exact Shapley value of every group (2^11 coalitions): order-free credit for percent bonuses and the mount / squad shares.</summary>
    private static double[] Shapley(Part[] g, WormConfig w, out double total)
    {
        int n = g.Length, all = 1 << n;
        var v = new double[all];
        for (int m = 0; m < all; m++) v[m] = PowerOf(g, m, w);
        total = v[all - 1];
        var phi = new double[n];
        for (int m = 0; m < all; m++)
        {
            int size = System.Numerics.BitOperations.PopCount((uint)m);
            for (int i = 0; i < n; i++)
            {
                if ((m & (1 << i)) != 0) continue;
                double weight = Fact[size] * Fact[n - size - 1] / Fact[n];
                phi[i] += weight * (v[m | (1 << i)] - v[m]);
            }
        }
        return phi;
    }
}
