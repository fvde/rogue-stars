using System;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Content
{
    [Serializable]
    public sealed class BreedingTuningDef
    {
        /// <summary>Grain cost by the higher parent rarity.</summary>
        public long[] GrainCost = { 100, 250, 600, 1500, 4000 };
        /// <summary>Breeding duration in hours by the higher parent rarity.</summary>
        public double[] DurationHours = { 2, 4, 8, 12, 24 };
        /// <summary>Child gene = lerp(parentA, parentB, u) ± GeneVariance + quality bonus, clamped to AlienTuning gene bounds.</summary>
        public double GeneVariance = 8;
        /// <summary>Chance each parent trait is inherited (+ InheritPerQuality per quality point, percent points).</summary>
        public double TraitInheritChance = 0.5;
        public double InheritPerQuality = 0.01;
        /// <summary>Chance of a mutation (new random trait) (+ MutationPerQuality per quality point).</summary>
        public double MutationChance = 0.08;
        public double MutationPerQuality = 0.005;
        /// <summary>
        /// Discarding a child: percent chance of a whole copy of its type by rarity (the old 1–3 shards of a 50-shard copy, as a chance:
        /// copies are whole since 2026-12-02) and this percent of the Grain cost back.
        /// </summary>
        public double[] DiscardCopyChancePct = { 2, 2, 4, 4, 6 };
        public double DiscardGrainRefundPct = 30;
        /// <summary>Max born children waiting for a keep/discard choice.</summary>
        public int MaxPending = 3;
    }

    public sealed partial class ContentDb
    {
        public readonly BreedingTuningDef BreedingTuning = new BreedingTuningDef();

        partial void BuildBreeding()
        {
            // Tuning values are the defaults in BreedingTuningDef; the Breeding Pen / Gene Lab buildings
            // (ContentDb.City.cs) provide slots, speed and quality.
        }
    }
}
