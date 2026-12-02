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
        /// <summary>
        /// Owner 2026-12-02: a child has 1 trait for sure, a 2nd with TraitCountChances[1], a 3rd with TraitCountChances[2] (capped by the
        /// Breeding Pen's <see cref="BoonKind.BreedingTraitCap"/>: 1, 2 at 5★, 3 at 10★). Rejecting a child gives nothing back.
        /// </summary>
        public double[] TraitCountChances = { 1.0, 0.7, 0.3 };
        /// <summary>Each trait comes from the parents' traits with this chance, else a random one from the shared pool (no per-species traits).</summary>
        public double ParentTraitChance = 0.8;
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
