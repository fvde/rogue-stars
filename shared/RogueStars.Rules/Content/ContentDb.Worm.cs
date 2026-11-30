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

        /// <summary>Percent ATK, DEF and HP each completed talent tier gives (of the worm's base stats).</summary>
        public const double TalentTierPct = 5;

        partial void BuildWorm()
        {
            var w = WormConfig;
            w.MaxLevel = 500;
            w.LevelCosts.Add(0);
            for (int l = 1; l < w.MaxLevel; l++)
                w.LevelCosts.Add((long)Math.Round(80 * Math.Pow(l, 1.5) * Math.Pow(1.01, l)));

            // Base stats tuned against the Run threat curve (integration): a fresh worm with the starter kit wins
            // levels 1–2 most of the time, ~40% of level 3, and hits a soft wall at 4–6 that a few worm levels
            // and part upgrades from those runs overcome (see docs/design/economy-model.md, "Early run balance").
            w.BaseStats.Add(new StatMod(StatId.Hp, 900));
            w.BaseStats.Add(new StatMod(StatId.Atk, 90));
            w.BaseStats.Add(new StatMod(StatId.Def, 20));
            w.BaseStats.Add(new StatMod(StatId.Speed, 100));
            w.BaseStats.Add(new StatMod(StatId.CritChance, 5));
            w.BaseStats.Add(new StatMod(StatId.CritDamage, 50));
            w.StatsPerLevel.Add(new StatMod(StatId.Hp, 25));
            w.StatsPerLevel.Add(new StatMod(StatId.Atk, 5));
            w.StatsPerLevel.Add(new StatMod(StatId.Def, 2.5));
            w.MilestoneEvery = 25;
            w.MilestoneStats.Add(new StatMod(StatId.Hp, 0, 3));
            w.MilestoneStats.Add(new StatMod(StatId.Atk, 0, 3));
            w.MilestoneStats.Add(new StatMod(StatId.Def, 0, 3));

            // Talent road: 60 tiers, ~one tier per worm level band. Every completed tier gives +5% ATK, DEF and HP (owner 2026-11-30:
            // "make completion of a tier noticeably strong"); the extra perks keep their places in the cycle of five: Stamina, run
            // coins, and every 10th tier a draft reroll. The Speed and crit-chance perks are gone and the +2% ATK perk is folded into
            // the +5% (same stat).
            for (int t = 0; t < 60; t++)
            {
                double scale = 1 + t * 0.35;
                int maxRank = Math.Min(15, 5 + t / 5);
                long cost = (long)Math.Round(150 * Math.Pow(1 + t, 1.7));
                var tier = new TalentTier { Index = t, RequiredWormLevel = 3 + t * 8, RankUpCost = cost * 5 };
                tier.Buttons.Add(new TalentButton { Key = "hp", PerRank = new StatMod(StatId.Hp, Math.Round(15 * scale)), MaxRank = maxRank, CostBase = cost });
                tier.Buttons.Add(new TalentButton { Key = "atk", PerRank = new StatMod(StatId.Atk, Math.Round(3 * scale, 1)), MaxRank = maxRank, CostBase = cost });
                tier.Buttons.Add(new TalentButton { Key = "def", PerRank = new StatMod(StatId.Def, Math.Round(1.5 * scale, 1)), MaxRank = maxRank, CostBase = cost });
                tier.CompletionStats.Add(new StatMod(StatId.Atk, 0, TalentTierPct));
                tier.CompletionStats.Add(new StatMod(StatId.Def, 0, TalentTierPct));
                tier.CompletionStats.Add(new StatMod(StatId.Hp, 0, TalentTierPct));
                switch (t % 5)
                {
                    case 0: tier.Perk = new TalentPerk { Kind = TalentPerkKinds.StaminaCap, Value = 5, Description = "+5 max Stamina" }; break;
                    case 1: tier.Perk = new TalentPerk { Kind = TalentPerkKinds.RunCoinsPercent, Value = 4, Description = "+4% run coins" }; break;
                    case 4:
                        if (t % 10 == 4) tier.Perk = new TalentPerk { Kind = TalentPerkKinds.DraftRerolls, Value = 1, Description = "+1 draft reroll per run" };
                        break;
                }
                w.TalentTiers.Add(tier);
            }

            var pw = w.PowerWeights;
            pw[StatId.Hp] = 0.2; pw[StatId.Atk] = 2; pw[StatId.Def] = 1.5; pw[StatId.Speed] = 0.5;
            pw[StatId.CritChance] = 20; pw[StatId.CritDamage] = 3; pw[StatId.Dodge] = 20; pw[StatId.ComboChance] = 15;
            pw[StatId.CounterChance] = 15; pw[StatId.DamageReduction] = 25; pw[StatId.LifeSteal] = 15;
        }
    }
}
