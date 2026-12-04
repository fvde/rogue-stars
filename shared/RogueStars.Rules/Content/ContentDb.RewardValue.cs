using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Content
{
    /// <summary>How big a resource amount is meant to feel (owner 2026-12-04): a shop buy is small, a chest or a level's end medium, a week large, a premium price high.</summary>
    public enum RewardSize { Small, Medium, Large, Cost }

    /// <summary>
    /// The general reward value (owner 2026-12-04: "a general function what a big / small / medium reward per resource at a given
    /// level is"): a size is a number of hours of the resource's base income at the player's main level — its per-hour rate × the
    /// Patrol's reward scale (<see cref="ContentDb.PatrolScale"/>, rising with every main level beaten). Each use rounds its own way
    /// (chests: a random band, quests and shops: nice numbers), so the scaling does not show.
    /// </summary>
    [Serializable]
    public sealed class RewardValueTuning
    {
        /// <summary>Hours of income per size. Medium = a level's end (Biomass/Ore completion 2–6.5 hours of Patrol over a chapter, ~4 on average).</summary>
        public double SmallHours = 2, MediumHours = 4, LargeHours = 16, CostHours = 24;
        /// <summary>
        /// Base income per hour at reward scale 1: Biomass, Ore, Data and Gear Cores as the Patrol (PatrolTuning), Grain as the shop's
        /// cost resources, Fuel and Hero XP at their chapter-loot share of Biomass (10–20 and 15–30 against 45–90).
        /// </summary>
        public Dictionary<string, double> PerHour = new Dictionary<string, double>
        {
            { Currencies.Biomass, 60 }, { Currencies.Ore, 20 }, { Currencies.Grain, 30 }, { Currencies.Data, 2 },
            { Currencies.GearCores, 1.0 / 3 }, { Currencies.Fuel, 15 }, { Currencies.HeroXp, 20 },
        };
        /// <summary>A chest's resource amounts: the value ± this share, at random.</summary>
        public double ChestBandPct = 25;
    }

    public sealed partial class ContentDb
    {
        public readonly RewardValueTuning RewardValues = new RewardValueTuning();

        public double RewardHours(RewardSize size)
        {
            var t = RewardValues;
            return size == RewardSize.Small ? t.SmallHours : size == RewardSize.Medium ? t.MediumHours : size == RewardSize.Large ? t.LargeHours : t.CostHours;
        }

        /// <summary>The raw value of <paramref name="size"/> of <paramref name="currency"/> at main level <paramref name="level"/> (0 for a currency without a rate).</summary>
        public double RewardValue(long level, string currency, RewardSize size) =>
            RewardValues.PerHour.TryGetValue(currency, out var perHour) ? RewardHours(size) * perHour * PatrolScale(Math.Max(1, level)) : 0;

        /// <summary>Nice numbers for quests and shops: 1, 1.5, 2, 2.5, 3, 4, 5, 6, 7.5, 8 × a power of ten (never 0 for a positive value).</summary>
        public static long PrettyAmount(double x)
        {
            if (x <= 0) return 0;
            if (x < 10) return Math.Max(1, (long)Math.Round(x));
            double p = Math.Pow(10, Math.Floor(Math.Log10(x)));
            double m = x / p, best = 1;
            foreach (var s in new[] { 1, 1.5, 2, 2.5, 3, 4, 5, 6, 7.5, 8, 10 }) if (Math.Abs(s - m) < Math.Abs(best - m)) best = s;
            return (long)Math.Round(best * p);
        }
    }
}
