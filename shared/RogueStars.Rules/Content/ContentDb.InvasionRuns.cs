using System;
using System.Collections.Generic;

namespace RogueStars.Rules.Content
{
    /// <summary>An invasion tier (docs/design/invasions.md): enemy strength and reward / score multiplier, unlocked by the main level beaten.</summary>
    [Serializable]
    public sealed class InvasionTierDef
    {
        public string Name;
        /// <summary>Enemy ATK and HP × this (on the scaling of the highest main level beaten).</summary>
        public double Strength = 1;
        /// <summary>Loot amounts and score × this.</summary>
        public int RewardMult = 1;
        /// <summary>Highest main level beaten needed; 0 = from the feature unlock.</summary>
        public int UnlockLevel;
    }

    /// <summary>Invasions v2 (owner 2026-12-02): an attempt is three battles with picks between, flee or fight on.</summary>
    [Serializable]
    public sealed class InvasionRunTuning
    {
        public List<InvasionTierDef> Tiers = new List<InvasionTierDef>
        {
            new InvasionTierDef { Name = "Invasion", Strength = 1.0, RewardMult = 1, UnlockLevel = 0 },
            new InvasionTierDef { Name = "Fierce Invasion", Strength = 1.3, RewardMult = 2, UnlockLevel = 70 },
            new InvasionTierDef { Name = "Brutal Invasion", Strength = 1.7, RewardMult = 4, UnlockLevel = 100 },
            new InvasionTierDef { Name = "Nightmare Invasion", Strength = 2.2, RewardMult = 8, UnlockLevel = 140 },
        };
        /// <summary>Score per battle won (enemies, miniboss, boss) before the tier multiplier: 100 for a full clear.</summary>
        public int[] BattleScore = { 10, 30, 60 };
        /// <summary>Loot rolls of the level's loot table per battle won (amounts × the tier's reward multiplier).</summary>
        public int[] BattleLootRolls = { 1, 2, 3 };
        /// <summary>Picks before battles 1, 2 and 3: 3 Common, 2 Legendary, 1 Mythic (each a pick of 3 of that rarity).</summary>
        public int[] CommonPicks = { 3, 0, 0 }, LegendaryPicks = { 0, 2, 0 }, MythicPicks = { 0, 0, 1 };
        /// <summary>Regular enemies in battle 1.</summary>
        public int Battle1Enemies = 3;
        /// <summary>Guild brackets (server): this many guilds of similar total power compete per invasion.</summary>
        public int BracketSize = 6;
        /// <summary>A bracket's guilds are within this power ratio of each other (bands of ×1.5 total power).</summary>
        public double BracketPowerBand = 1.5;
        /// <summary>Guild chest by rank in the bracket (1st … 6th), mailed to every member who scored.</summary>
        public List<List<Core.Reward>> GuildRankRewards = new List<List<Core.Reward>>
        {
            new List<Core.Reward> { Core.Reward.Cur(Core.Currencies.Diamonds, 300), Core.Reward.Cur(Core.Currencies.PartTokens, 5) },
            new List<Core.Reward> { Core.Reward.Cur(Core.Currencies.Diamonds, 200), Core.Reward.Cur(Core.Currencies.PartTokens, 4) },
            new List<Core.Reward> { Core.Reward.Cur(Core.Currencies.Diamonds, 150), Core.Reward.Cur(Core.Currencies.PartTokens, 3) },
            new List<Core.Reward> { Core.Reward.Cur(Core.Currencies.Diamonds, 100), Core.Reward.Cur(Core.Currencies.PartTokens, 2) },
            new List<Core.Reward> { Core.Reward.Cur(Core.Currencies.Diamonds, 60), Core.Reward.Cur(Core.Currencies.PartTokens, 1) },
            new List<Core.Reward> { Core.Reward.Cur(Core.Currencies.Diamonds, 30), Core.Reward.Cur(Core.Currencies.PartTokens, 1) },
        };
    }

    public sealed partial class ContentDb
    {
        public readonly InvasionRunTuning InvasionRuns = new InvasionRunTuning();

        public InvasionTierDef InvasionTier(int tier) => tier >= 0 && tier < InvasionRuns.Tiers.Count ? InvasionRuns.Tiers[tier] : null;
    }
}
