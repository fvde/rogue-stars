using System;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Content
{
    /// <summary>
    /// The one star system of every pulled item (docs/design/pull-system.md), 1★ to 10★. Heroes and mounts are shard based: winning one
    /// in a pull (a "batch") pays <see cref="BatchShards"/> of its shards, the first batch unlocks it. Aliens and blueprints have no
    /// shards (owner 2026-12-02): a pull wins a whole copy, the first copy unlocks the item and every star costs duplicate copies
    /// (<see cref="AlienSteps"/> / <see cref="BlueprintSteps"/>, in copies). Parts keep their own merge ladder (docs/design/parts.md).
    /// </summary>
    [Serializable]
    public sealed class ShardStarConfig
    {
        public int MaxStars = 10;
        /// <summary>Shards one won item pays (pulls never pay smaller amounts).</summary>
        public long BatchShards = 50;
        /// <summary>StepCosts[s] = shards to reach star s (index 1 = unlock at 1★, index 0 unused): 1 000 shards from nothing to 10★.</summary>
        public long[] StepCosts = { 0, 50, 50, 50, 100, 100, 100, 100, 150, 150, 150 };

        /// <summary>
        /// Copies from nothing to 10★ for aliens / blueprints by rarity (Common..Mythic). Mythic is the base table's 20 (1 to unlock, then
        /// 1/1/2/2/2/2/3/3/3); the others are tuned so every rarity takes about as long, from the per-item pull rates (owner 2026-12-02).
        /// The unlock is one copy; steps 2..10 scale the base table's shape, rounded to whole copies.
        /// </summary>
        public int[] AlienCopies = { 165, 110, 45, 30, 20 };
        public int[] BlueprintCopies = { 730, 290, 200, 30, 20 };

        private readonly System.Collections.Generic.Dictionary<int, long[]> _ladders = new System.Collections.Generic.Dictionary<int, long[]>();

        public long[] AlienSteps(Rarity r) => Ladder(AlienCopies[Math.Max(0, Math.Min(AlienCopies.Length - 1, (int)r))]);
        public long[] BlueprintSteps(Rarity r) => Ladder(BlueprintCopies[Math.Max(0, Math.Min(BlueprintCopies.Length - 1, (int)r))]);

        /// <summary>A step table in copies with <paramref name="copies"/> to max: 1 to unlock, then the base table's shape, cumulative rounding.</summary>
        public long[] Ladder(int copies)
        {
            lock (_ladders)
            {
                if (_ladders.TryGetValue(copies, out var cached)) return cached;
                long baseRest = TotalTo(StepCosts, MaxStars) - StepCosts[1];
                long target = copies - 1;
                var steps = new long[StepCosts.Length];
                steps[1] = UnlockCopies;
                long prevCum = 0, cumBase = 0;
                for (int i = 2; i < StepCosts.Length; i++)
                {
                    cumBase += StepCosts[i];
                    long cum = (long)Math.Round((double)cumBase * target / baseRest, MidpointRounding.AwayFromZero);
                    steps[i] = Math.Max(1, cum - prevCum);
                    prevCum += steps[i];
                }
                steps[StepCosts.Length - 1] += target - prevCum; // exact total
                _ladders[copies] = steps;
                return steps;
            }
        }

        /// <summary>Copies that unlock an alien / blueprint (its first copy).</summary>
        public const long UnlockCopies = 1;

        /// <summary>Shards that unlock a hero / mount (1★).</summary>
        public long UnlockShards => StepCosts[1];

        /// <summary>Shards to go from <paramref name="stars"/> to the next star (0 = unlock), or -1 at max.</summary>
        public long NextCost(int stars) => NextCost(StepCosts, stars);
        public long NextCost(long[] steps, int stars) => stars < 0 ? steps[1] : stars >= MaxStars || stars + 1 >= steps.Length ? -1 : steps[stars + 1];

        /// <summary>Shards from nothing to <paramref name="stars"/> (0 → 0).</summary>
        public long TotalTo(int stars) => TotalTo(StepCosts, stars);
        public static long TotalTo(long[] steps, int stars)
        {
            long t = 0;
            for (int i = 1; i <= stars && i < steps.Length; i++) t += steps[i];
            return t;
        }

        /// <summary>Shards still needed from <paramref name="stars"/> (0 = not owned) to max stars.</summary>
        public long Remaining(int stars) => Remaining(StepCosts, stars);
        public long Remaining(long[] steps, int stars) => TotalTo(steps, MaxStars) - TotalTo(steps, Math.Max(0, stars));
    }

    public sealed partial class ContentDb
    {
        /// <summary>The shared star table of heroes, mounts, aliens and blueprints (Progression + City).</summary>
        public readonly ShardStarConfig ShardStars = new ShardStarConfig();
    }
}
