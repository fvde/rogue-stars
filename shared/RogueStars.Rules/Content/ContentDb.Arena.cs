using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Content
{
    [Serializable]
    public sealed class RankRewardDef
    {
        /// <summary>Applies to ranks up to and including MaxRank (first match wins).</summary>
        public int MaxRank;
        public List<Reward> Rewards = new List<Reward>();
    }

    [Serializable]
    public sealed class ArenaLeagueDef
    {
        public string Id;
        public string Name;
        /// <summary>Top % of the group promoted at week end (ignored in the top league).</summary>
        public double PromotePercent;
        /// <summary>Bottom % of the group demoted at week end (ignored in the bottom league).</summary>
        public double DemotePercent;
        public List<RankRewardDef> RankRewards = new List<RankRewardDef>();
    }

    [Serializable]
    public sealed class ArenaConfig
    {
        /// <summary>Weekly leaderboard group size.</summary>
        public int GroupSize = 150;
        /// <summary>No one is promoted out of a league that holds fewer real players (worms, bots excluded) this week (owner 2026-12-03).</summary>
        public int PromoteMinWorms = 50;
        public long StartPoints = 1000;
        /// <summary>Elo-style K factor.</summary>
        public double K = 40;
        /// <summary>Minimum points for a win (so every win counts).</summary>
        public long MinWinGain = 5;
        public long MinPoints = 0;
        public long StartTickets = 5;
        public long TicketsPerFight = 1;
        /// <summary>Arena Medals per fight (PvP currency for the arena shop).</summary>
        public long MedalsPerWin = 4, MedalsPerLoss = 2;
        public List<ArenaLeagueDef> Leagues = new List<ArenaLeagueDef>();
    }

    public sealed partial class ContentDb
    {
        public readonly ArenaConfig Arena = new ArenaConfig();

        partial void BuildArena()
        {
            RegenRules.Add(new RegenRule { Currency = Currencies.ArenaTickets, BaseCap = 5, AmountPerTick = 1, TickMs = 2 * MetaTime.Hour });

            string[] names = { "Pebble", "Copper", "Silver", "Gold", "Comet", "Nova", "Galaxy" };
            for (int i = 0; i < names.Length; i++)
            {
                long scale = i + 1;
                double medalScale = 1 + 0.25 * i;
                var l = new ArenaLeagueDef { Id = names[i].ToLowerInvariant(), Name = names[i] + " League", PromotePercent = 20, DemotePercent = i == 0 ? 0 : 20 };
                // weekly rank rewards (owner 2026-12-02): ranks 1, 2-3, 4-10, 11-20, 21-50, 51-100, 101-150; Diamonds, Arena Medals,
                // Biomass and Ore, growing with the league
                double resScale = 1 + 0.5 * i;
                RankRewardDef R(int maxRank, long dia, long medals, long biomass, long ore) => new RankRewardDef
                {
                    MaxRank = maxRank,
                    Rewards =
                    {
                        Reward.Cur(Currencies.Diamonds, dia * scale),
                        Reward.Cur(Currencies.ArenaMedals, (long)(Math.Round(medals * medalScale / 5) * 5)),
                        Reward.Cur(Currencies.Biomass, (long)(Math.Round(biomass * resScale / 500) * 500)),
                        Reward.Cur(Currencies.Ore, (long)(Math.Round(ore * resScale / 100) * 100)),
                    },
                };
                l.RankRewards.Add(R(1, 200, 150, 20000, 8000));
                l.RankRewards.Add(R(3, 150, 120, 15000, 6000));
                l.RankRewards.Add(R(10, 100, 100, 10000, 4000));
                l.RankRewards.Add(R(20, 70, 80, 7000, 3000));
                l.RankRewards.Add(R(50, 50, 60, 5000, 2000));
                l.RankRewards.Add(R(100, 30, 40, 3000, 1200));
                l.RankRewards.Add(R(150, 20, 20, 2000, 800));
                foreach (var rr in l.RankRewards) rr.Rewards.RemoveAll(x => x.Amount <= 0);
                Arena.Leagues.Add(l);
            }
        }
    }
}
