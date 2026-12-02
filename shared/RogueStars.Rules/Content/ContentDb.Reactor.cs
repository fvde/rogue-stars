using System;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Content
{
    /// <summary>
    /// The Fusion Reactor (docs/design/pull-system.md, "Fusion Reactor"; the class keeps its old ShardReactor name): a Mythic building
    /// that fuses spare copies into copies of a HIGHER rarity of the SAME type, of an item the player picks (alien copies → a
    /// higher-rarity alien's copy; blueprint copies → a higher-rarity blueprint's copy). One job per working alien (worker slots: 1,
    /// +1 at 5★, +1 at 10★ = up to 3 parallel jobs). A job makes Units × <see cref="OutputPerUnit"/> target copies; per target copy it
    /// eats <see cref="RatioByGap"/>[rarity gap] source copies, and per unit fuel (Grain for aliens, Ore for blueprints) and time by the
    /// target's rarity. Job speed is fixed; timers take speed-ups like any city timer.
    /// </summary>
    [Serializable]
    public sealed class ShardReactorDef
    {
        public string BlueprintId;
        /// <summary>Target copies one unit makes.</summary>
        public long OutputPerUnit = 1;
        /// <summary>Units one job may hold (1..MaxUnits).</summary>
        public int MaxUnits = 10;
        /// <summary>Source copies per target copy by rarity gap (index = target rarity − source rarity, 1..4): ×4 per tier.</summary>
        public long[] RatioByGap = { 0, 4, 16, 64, 256 };
        /// <summary>Grain per unit of an alien job, by target rarity (index: Common unused … Mythic).</summary>
        public long[] AlienFuelPerUnit = { 0, 250, 750, 2000, 5000 };
        /// <summary>Ore per unit of a blueprint job, by target rarity.</summary>
        public long[] BlueprintFuelPerUnit = { 0, 1500, 4000, 10000, 25000 };
        /// <summary>Minutes per unit by target rarity (before the level speed-up).</summary>
        public long[] MinutesPerUnit = { 0, 100, 225, 450, 900 };
    }

    public sealed partial class ContentDb
    {
        public const string ShardReactorId = "bp_shard_reactor";
        public readonly ShardReactorDef ShardReactor = new ShardReactorDef { BlueprintId = ShardReactorId };

        /// <summary>The Fusion Reactor building (called from BuildCity; City owns it). Job speed is fixed: levels and stars do not change it.</summary>
        private void BuildShardReactor()
        {
            var r = CityDef(ShardReactorId, "Fusion Reactor", Rarity.Mythic, BuildingCategory.Utility, BuildingCostType.Both,
                "Fuses spare copies into a copy of a rarer alien or blueprint you pick. One job per working alien.", null);
            r.WorkerSlots = 1;
            r.Milestones.Add(new StarMilestone { Stars = 5, Kind = BoonKind.WorkerSlots, Value = 1, Description = "+1 worker slot (2 jobs)" });
            r.Milestones.Add(new StarMilestone { Stars = 10, Kind = BoonKind.WorkerSlots, Value = 1, Description = "+1 worker slot (3 jobs)" });
        }
    }
}
