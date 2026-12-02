using System.Collections.Generic;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Content
{
    public sealed partial class ContentDb
    {
        /// <summary>
        /// Every resource's rarity (owner 2026-12-02: mostly visual, the frame of its reward tile): Awaken Cores Mythic, every pull
        /// currency Legendary; the rest by how hard it is to come by. Copies take their alien's / blueprint's rarity.
        /// </summary>
        public static readonly Dictionary<string, Rarity> CurrencyRarities = new Dictionary<string, Rarity>
        {
            // Mythic: the endgame resource
            { ProgressionCurrencies.PartAwakenCores, Rarity.Mythic },
            // Legendary: what pulls (Signals, Schematics, Crates, Crests, Saddles)
            { Currencies.AlienTokens, Rarity.Legendary }, { Currencies.BlueprintTokens, Rarity.Legendary }, { Currencies.PartTokens, Rarity.Legendary },
            { Currencies.HeroTickets, Rarity.Legendary }, { Currencies.MountTickets, Rarity.Legendary },
            // Epic: premium and earned-by-competing
            { Currencies.Diamonds, Rarity.Epic }, { Currencies.GearCores, Rarity.Epic }, { Currencies.ArenaMedals, Rarity.Epic },
            { Currencies.HeroSigils, Rarity.Epic }, { Currencies.MountBolts, Rarity.Epic },
            // Rare: progression and access
            { Currencies.Metal, Rarity.Rare }, { Currencies.HeroXp, Rarity.Rare }, { Currencies.Data, Rarity.Rare },
            { Currencies.ArenaTickets, Rarity.Rare }, { Currencies.BurrowKeys, Rarity.Rare }, { Currencies.InvasionAttempts, Rarity.Rare },
            { Currencies.GuildMarks, Rarity.Rare },
            // Common: the base resources
            { Currencies.Biomass, Rarity.Common }, { Currencies.Grain, Rarity.Common }, { Currencies.Ore, Rarity.Common },
            { Currencies.Fuel, Rarity.Common }, { Currencies.Stamina, Rarity.Common },
        };

        /// <summary>The rarity of resource <paramref name="currency"/> (<see cref="CurrencyRarities"/>; copies: their alien / blueprint's; shards Epic).</summary>
        public Rarity CurrencyRarity(string currency)
        {
            if (currency == null) return Rarity.Common;
            if (CurrencyRarities.TryGetValue(currency, out var r)) return r;
            if (currency.StartsWith("copies_alien_")) return AlienType(currency.Substring(13))?.Rarity ?? Rarity.Common;
            if (currency.StartsWith("copies_bp_")) return Blueprint(currency.Substring(10))?.Rarity ?? Rarity.Common;
            if (currency.StartsWith("shards_hero_") || currency.StartsWith("shards_mount_")) return Rarity.Epic;
            return Rarity.Common;
        }
    }
}
