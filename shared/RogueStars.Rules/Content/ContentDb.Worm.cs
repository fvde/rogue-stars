using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Content
{
    /// <summary>Kinds of talent-road tier perks.</summary>
    public static class TalentPerkKinds
    {
        public const string StaminaCap = "stamina_cap";          // Value = extra max stamina
        public const string DraftRerolls = "draft_rerolls";      // Value = extra draft rerolls per run
        public const string RunCoinsPercent = "run_coins_percent";// Value = % more run coins
        public const string Stat = "stat";                       // Stat = permanent worm stat
    }

    [Serializable]
    public sealed class TalentPerk
    {
        public string Kind;
        public double Value;
        public StatMod Stat;
        public string Description;
    }

    /// <summary>One upgrade button inside a talent tier (HP, ATK or DEF).</summary>
    [Serializable]
    public sealed class TalentButton
    {
        /// <summary>"hp", "atk" or "def".</summary>
        public string Key;
        public StatMod PerRank;
        public int MaxRank;
        /// <summary>Biomass cost of rank r (0-based) = CostBase * (1 + r * CostGrowth).</summary>
        public long CostBase;
        public double CostGrowth = 0.15;

        public long RankCost(int rank) => (long)Math.Round(CostBase * (1 + rank * CostGrowth));
    }

    [Serializable]
    public sealed class TalentTier
    {
        public int Index;
        public int RequiredWormLevel;
        public List<TalentButton> Buttons = new List<TalentButton>();
        /// <summary>Biomass cost of completing this tier (rank-up) once every button is capped.</summary>
        public long RankUpCost;
        public TalentPerk Perk;
        /// <summary>Stats every completed tier grants on top of its perk (owner 2026-11-30: +5% ATK, DEF and HP of the worm's base stats).</summary>
        public List<StatMod> CompletionStats = new List<StatMod>();

        /// <summary>What completing the tier gives, in words: "+5% ATK, DEF, HP" plus the perk, if any.</summary>
        public string RewardText()
        {
            var text = CompletionText(CompletionStats);
            if (Perk == null) return text;
            return text.Length > 0 ? text + " · " + Perk.Description : Perk.Description;
        }

        /// <summary>"+5% ATK, DEF, HP" when every stat has the same percent, else each stat on its own.</summary>
        public static string CompletionText(List<StatMod> stats)
        {
            if (stats.Count == 0) return "";
            bool same = true;
            foreach (var m in stats) same &= m.Flat == 0 && m.Percent == stats[0].Percent;
            var names = new List<string>();
            foreach (var m in stats) names.Add(same ? Short(m.Stat) : "+" + (m.Percent != 0 ? m.Percent + "% " : m.Flat + " ") + Short(m.Stat));
            return same ? "+" + stats[0].Percent + "% " + string.Join(", ", names) : string.Join(", ", names);
        }

        private static string Short(StatId s) => s == StatId.Atk ? "ATK" : s == StatId.Def ? "DEF" : s == StatId.Hp ? "HP" : s.ToString();
    }

    [Serializable]
    public sealed class WormConfig
    {
        public int MaxLevel;
        /// <summary>LevelCosts[L] = Biomass to go from level L to L+1 (index 0 unused).</summary>
        public List<long> LevelCosts = new List<long>();
        public List<StatMod> BaseStats = new List<StatMod>();
        public List<StatMod> StatsPerLevel = new List<StatMod>();
        /// <summary>How much more each level gives than the one before (flat; the n-th level-up gives StatsPerLevel + n × this).</summary>
        public List<StatMod> StatsPerLevelGrowth = new List<StatMod>();
        /// <summary>Every MilestoneEvery levels the worm gains MilestoneStats (percent bonuses).</summary>
        public int MilestoneEvery = 25;
        public List<StatMod> MilestoneStats = new List<StatMod>();
        public List<TalentTier> TalentTiers = new List<TalentTier>();
        /// <summary>Power score weights per stat (value * weight).</summary>
        public Dictionary<StatId, double> PowerWeights = new Dictionary<StatId, double>();
        public double PowerPerSkill = 120;
        /// <summary>A mount's power: PowerMountBasePct % of the worm's stat power + PowerPerMountStat × its own mount damage %.</summary>
        public double PowerPerMountStat = 0.2;
        public double PowerMountBasePct = 8;
        /// <summary>
        /// Aliens pass: sidekicks have no stats and work in % of the worm's ATK / max HP, so each squad alien adds a share of the worm's
        /// stat power: PowerAlienBasePct + PowerAlienPerRarityPct × rarity + PowerAlienPerStarPct × (stars − 1) percent.
        /// </summary>
        public double PowerAlienBasePct = 1, PowerAlienPerRarityPct = 0.25, PowerAlienPerStarPct = 0.25;
    }

    public sealed partial class ContentDb
    {
        /// <summary>Worm level curve, base stats, talent road and power weights (Progression).</summary>
        public readonly WormConfig WormConfig = new WormConfig();

        /// <summary>
        /// Percent HP, ATK and DEF each completed talent tier gives. It multiplies the whole worm stat block: the worm's own stats,
        /// its parts, its hero and the collections.
        /// </summary>
        public const double TalentTierPct = 5;
        public const int TierCount = 50, TierRanks = 10;
        /// <summary>Each completed tier's +3% bonus (owner 2026-12-04, totals: run coins 30%, run XP 30%, alien damage 24%, crit damage
        /// 18%, crit / counter / combo / dodge 9% each, life steal 6%, rage gain 6%): the common ones every five tiers, the rare between.</summary>
        public const double TierBonusPct = 3;
        public static readonly string[] TierBonuses =
        {
            "coins", "alien", "xp", "critdmg", "combo", "xp", "counter", "coins", "crit", "dodge",
            "coins", "alien", "xp", "critdmg", "lifesteal", "xp", "rage", "coins", "alien", "critdmg",
            "coins", "alien", "xp", "combo", "counter", "xp", "crit", "coins", "dodge", "alien",
            "coins", "critdmg", "xp", "alien", "critdmg", "xp", "lifesteal", "coins", "rage", "alien",
            "coins", "combo", "xp", "counter", "crit", "xp", "dodge", "coins", "critdmg", "alien",
        };

        private static TalentPerk TierBonus(string kind)
        {
            switch (kind)
            {
                case "coins": return new TalentPerk { Kind = TalentPerkKinds.RunCoinsPercent, Value = TierBonusPct, Description = "+3% run coins" };
                case "xp": return Stat(StatId.XpGain, "run XP");
                case "alien": return Stat(StatId.AlienPower, "alien damage");
                case "critdmg": return Stat(StatId.CritDamage, "crit damage");
                case "crit": return Stat(StatId.CritChance, "crit rate");
                case "counter": return Stat(StatId.CounterChance, "counter rate");
                case "combo": return Stat(StatId.ComboChance, "combo rate");
                case "dodge": return Stat(StatId.Dodge, "dodge rate");
                case "lifesteal": return Stat(StatId.LifeSteal, "life steal");
                default: return Stat(StatId.RageGain, "rage gain");
            }
            TalentPerk Stat(StatId st, string name) => new TalentPerk { Kind = TalentPerkKinds.Stat, Stat = new StatMod(st, TierBonusPct), Value = TierBonusPct, Description = "+3% " + name };
        }

        /// <summary>
        /// Biomass for worm level <paramref name="l"/> → l + 1: LevelCostScale · l^0.474, with an early discount that fades out
        /// (owner 2026-12-04): the first levels cost what they did before the rework (81 at level 1, ~960 at 5), the discount is
        /// about half gone by level 13 and practically gone by 30.
        /// </summary>
        /// <summary>The level curve's scale (the approved proposal, 2026-12-04): about 8.13M Biomass for all 500 levels, as much for the talents.</summary>
        public const double LevelCostScale = 1266.5;

        /// <summary>
        /// Prices the worm's levels and talent tiers for a level curve scale (content build: <see cref="LevelCostScale"/>; the
        /// simulator's wormcost_&lt;scale&gt; variant tries others). A tier costs what its ten worm levels cost, with its own fading
        /// discount so the first tiers cost about what they did before the rework (tier 1 ~3.7k, tier 5 ~60k, full price by ~15);
        /// a rank is 1/48.5 of the tier (ten ranks of three buttons, +10% a rank, the rank-up five ranks' worth).
        /// </summary>
        public void PriceWorm(double scale)
        {
            var w = WormConfig;
            for (int l = 1; l < w.MaxLevel; l++) w.LevelCosts[l] = LevelStepCost(l, scale);
            foreach (var tier in w.TalentTiers)
            {
                int n = tier.Index + 1;
                double band = 0;
                for (int l = 10 * n - 7; l < 10 * n + 3; l++) band += LevelStepCost(l, scale);
                long rank = Math.Max(1, (long)Math.Round(band * EarlyFade(n, 4.7, 1, 3) / 48.5));
                tier.RankUpCost = rank * 5;
                foreach (var b in tier.Buttons) b.CostBase = rank;
            }
        }

        public static long LevelStepCost(int l) => LevelStepCost(l, LevelCostScale);

        public static long LevelStepCost(int l, double scale) => (long)Math.Round(scale * Math.Pow(l, 0.474) * EarlyFade(l, 13.6, 1.026, 3));

        /// <summary>
        /// The early discount's price factor at step x: ≈ (x / knee)^q well below the knee, 1 well above, a smooth blend in
        /// between (sharpness s).
        /// </summary>
        static double EarlyFade(double x, double knee, double q, double s) => Math.Pow(1 + Math.Pow(knee / x, q * s), -1 / s);

        partial void BuildWorm()
        {
            var w = WormConfig;
            // Worm level rework (owner 2026-12-04, docs/balance/worm-levels-review.html): 500 levels and 50 talent tiers that last about
            // three years for an Active player (LevelCostScale; half the price in levels, half in talent ranks);
            // the worm's levels and talents give ~70% of the game's flat HP / ATK / DEF over time (parts the rest).
            w.MaxLevel = 500;
            w.LevelCosts.Add(0);
            for (int l = 1; l < w.MaxLevel; l++) w.LevelCosts.Add(0);

            // Base stats tuned against the Run threat curve (integration): a fresh worm with the starter kit wins
            // levels 1–2 most of the time, ~40% of level 3, and hits a soft wall at 4–6 that a few worm levels
            // and part upgrades from those runs overcome (see docs/design/economy-model.md, "Early run balance").
            w.BaseStats.Add(new StatMod(StatId.Hp, 900));
            w.BaseStats.Add(new StatMod(StatId.Atk, 90));
            w.BaseStats.Add(new StatMod(StatId.Def, 20));
            w.BaseStats.Add(new StatMod(StatId.Speed, 100));
            w.BaseStats.Add(new StatMod(StatId.CritChance, 5));
            w.BaseStats.Add(new StatMod(StatId.CritDamage, 50));
            // each level gives a little more than the last: +5 ATK at level 2, +6 at 100, +7.5 at 250, +10 at 500 (HP 6×, DEF ½×)
            w.StatsPerLevel.Add(new StatMod(StatId.Hp, 30));
            w.StatsPerLevel.Add(new StatMod(StatId.Atk, 5));
            w.StatsPerLevel.Add(new StatMod(StatId.Def, 2.5));
            w.StatsPerLevelGrowth.Add(new StatMod(StatId.Hp, 0.06));
            w.StatsPerLevelGrowth.Add(new StatMod(StatId.Atk, 0.01));
            w.StatsPerLevelGrowth.Add(new StatMod(StatId.Def, 0.005));
            w.MilestoneEvery = 0; // the +3% every 25 levels went into the tiers

            // Talent road: 50 tiers, tier n opens at worm level 10n − 7 (3, 13 … 493). Each has 10 ranks each of ATK, DEF and HP whose
            // flat stats grow from tier to tier (1.7 ATK a rank in tier 1 … 13.3 in tier 50; HP 6×, DEF ½×); completing a tier gives
            // +5% HP, ATK and DEF (+250% in all) and one +3% bonus (TierBonuses). A tier costs what its ten worm levels cost.
            for (int t = 0; t < TierCount; t++)
            {
                int n = t + 1;
                double atk = Math.Round(1.5 + 0.235 * n, 1);
                var tier = new TalentTier { Index = t, RequiredWormLevel = 10 * n - 7 };
                tier.Buttons.Add(new TalentButton { Key = "hp", PerRank = new StatMod(StatId.Hp, Math.Round(atk * 6)), MaxRank = TierRanks, CostGrowth = 0.1 });
                tier.Buttons.Add(new TalentButton { Key = "atk", PerRank = new StatMod(StatId.Atk, atk), MaxRank = TierRanks, CostGrowth = 0.1 });
                tier.Buttons.Add(new TalentButton { Key = "def", PerRank = new StatMod(StatId.Def, Math.Round(atk / 2, 1)), MaxRank = TierRanks, CostGrowth = 0.1 });
                tier.CompletionStats.Add(new StatMod(StatId.Atk, 0, TalentTierPct));
                tier.CompletionStats.Add(new StatMod(StatId.Def, 0, TalentTierPct));
                tier.CompletionStats.Add(new StatMod(StatId.Hp, 0, TalentTierPct));
                tier.Perk = TierBonus(TierBonuses[t]);
                w.TalentTiers.Add(tier);
            }

            PriceWorm(LevelCostScale);

            var pw = w.PowerWeights;
            pw[StatId.Hp] = 0.2; pw[StatId.Atk] = 2; pw[StatId.Def] = 1.5; pw[StatId.Speed] = 0.5;
            pw[StatId.CritChance] = 20; pw[StatId.CritDamage] = 3; pw[StatId.Dodge] = 20; pw[StatId.ComboChance] = 15;
            pw[StatId.CounterChance] = 15; pw[StatId.DamageReduction] = 25; pw[StatId.LifeSteal] = 15;
        }
    }
}
