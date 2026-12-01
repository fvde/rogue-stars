using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Content
{
    /// <summary>The two summon event types: heroes (6-day events) and mounts (3-day events).</summary>
    public enum SummonEventType { Hero, Mount }

    /// <summary>
    /// One task line of a summon event: a counter counted from the event start (the player's join) with rising targets;
    /// every reached target pays <see cref="Reward"/> once per event.
    /// </summary>
    [Serializable]
    public sealed class SummonTaskLineDef
    {
        public string Id;
        /// <summary>Display text with {0} = target ("Defeat {0} enemies").</summary>
        public string Text;
        /// <summary>state.Counter key (docs/design/counters.md).</summary>
        public string CounterKey;
        public List<long> Targets = new List<long>();
        public Reward Reward;

        public string Describe(long target) => string.Format(Text, target);
    }

    /// <summary>Pull-count milestone of one event (pulls made in this event).</summary>
    [Serializable]
    public sealed class SummonMilestoneDef
    {
        public int Pulls;
        /// <summary>Reward ids may be <see cref="SummonEventsConfig.Featured"/> (the event's featured hero / mount).</summary>
        public List<Reward> Rewards = new List<Reward>();
    }

    /// <summary>Exchange shop item: bought with the type's token currency, limited per event.</summary>
    [Serializable]
    public sealed class SummonExchangeItemDef
    {
        public string Id;
        public string Name;
        public long Price;
        public Reward Reward;
        public int EventLimit;
    }

    /// <summary>Event pass day: the free and the premium reward unlock on that day of the event (1-based, reset days).</summary>
    [Serializable]
    public sealed class SummonPassDayDef
    {
        public int Day;
        public List<Reward> Free = new List<Reward>();
        public List<Reward> Premium = new List<Reward>();
    }

    [Serializable]
    public sealed class SummonEventTypeDef
    {
        public SummonEventType Type;
        /// <summary>"Hero Summon" / "Mount Summon".</summary>
        public string Name;
        /// <summary>Feature gate (Heroes / Mounts): the events unlock with it.</summary>
        public string Feature;
        public string TicketCurrency;
        /// <summary>Exchange token currency, <see cref="TokensPerPull"/> per pull.</summary>
        public string TokenCurrency;
        public long TokensPerPull = 10;
        /// <summary>
        /// Tiers, pool and pity (the Signals' roll, docs/design/pull-system.md): a Common filler tier (resources, Signal tokens, a
        /// very rare Awaken Core) and the Mythic tier = the featured hero / mount batch of 50 shards, a flat 1.2%. The visible Luck
        /// meter is the Mythic pity: <see cref="GachaTypeDef.MythicPity"/> = Luck max (100), so Luck counts pulls since the last
        /// featured batch and the pull that fills it is the featured batch. No Legendary / Rare drops, no Legendary pity, no 10-pull
        /// rule. Pool ids <see cref="SummonEventsConfig.Featured"/> = the event's featured id.
        /// </summary>
        public GachaTypeDef Gacha = new GachaTypeDef();
        /// <summary>Global rotation: occurrence k = [Epoch + k·Duration, +Duration), featured = Rotation[k mod n].</summary>
        public long EpochMs;
        public long DurationMs;
        public List<string> Rotation = new List<string>();
        /// <summary>
        /// The player's first event starts when the feature unlocks and runs to the end of the global occurrence that
        /// contains unlock + this (so it lasts at least this long).
        /// </summary>
        public long FirstEventMinMs;
        public List<SummonTaskLineDef> Tasks = new List<SummonTaskLineDef>();
        public List<SummonMilestoneDef> Milestones = new List<SummonMilestoneDef>();
        public List<SummonExchangeItemDef> Exchange = new List<SummonExchangeItemDef>();
        public List<SummonPassDayDef> Pass = new List<SummonPassDayDef>();
        /// <summary>Premium pass product (ProductKind.SummonPass) and the event packs (ProductKind.SummonPack), in display order.</summary>
        public string PassProductId;
        public List<string> PackProductIds = new List<string>();
        /// <summary>Rewarded-ad pack: one ticket a day (instant with No Ads / while ads are disabled).</summary>
        public string AdPlacementId;
        /// <summary>One-time migration gift for saves that had the feature before summon events existed.</summary>
        public List<Reward> MigrationGift = new List<Reward>();
    }

    [Serializable]
    public sealed class SummonEventsConfig
    {
        /// <summary>Placeholder reward id = the event's featured hero / mount.</summary>
        public const string Featured = "@featured";
        public Dictionary<SummonEventType, SummonEventTypeDef> Types = new Dictionary<SummonEventType, SummonEventTypeDef>();
    }

    public sealed partial class ContentDb
    {
        /// <summary>Hero and mount summon events (Meta): rotation, pulls, Luck, tasks, milestones, exchange, pass, packs.</summary>
        public readonly SummonEventsConfig SummonEvents = new SummonEventsConfig();

        /// <summary>
        /// Each featured hero's and mount's event name (owner, 2026-12-01: every hero gets its own event): "Chef's Cosmic
        /// Kitchen". Unknown ids fall back to "&lt;name&gt; Event" (<see cref="SummonEventName"/>).
        /// </summary>
        public readonly Dictionary<string, string> SummonEventNames = new Dictionary<string, string>
        {
            ["hero_star_knight"] = "Oath of the Star Knight", ["hero_chef"] = "Chef's Cosmic Kitchen",
            ["hero_void_pirate"] = "Void Pirate Raid", ["hero_noodle_ninja"] = "Night of the Shadow Noodle",
            ["hero_alchemist"] = "Prism Alchemy Fair", ["hero_sparkplug"] = "Sparkplug Overdrive",
            ["hero_beast_tamer"] = "Beast Tamer's Roundup", ["hero_glacier_monk"] = "Nebula Monk's Retreat",
            ["hero_hourglass_hermit"] = "Hourglass Hermit's Hour",
            ["mount_scout_saucer"] = "Scout Saucer Launch", ["mount_magma_barge"] = "Magma Barge Run",
            ["mount_toxic_hauler"] = "Siphon Hauler Haul", ["mount_star_lancer"] = "Star Lancer Charge",
            ["mount_frost_frigate"] = "Frost Frigate Voyage", ["mount_rift_racer"] = "Rift Racer Grand Prix",
            ["mount_aegis_walker"] = "Aegis Walker March", ["mount_hive_carrier"] = "Hive Carrier Swarm",
            ["mount_chrono_skiff"] = "Chrono Skiff Drift",
        };

        /// <summary>The event name of a featured hero / mount (its own, or "&lt;name&gt; Event").</summary>
        public string SummonEventName(string featuredId, string featuredName) =>
            featuredId != null && SummonEventNames.TryGetValue(featuredId, out var n) ? n : (featuredName ?? featuredId) + " Event";

        public SummonEventTypeDef SummonType(SummonEventType t) => SummonEvents.Types.TryGetValue(t, out var d) ? d : null;

        partial void BuildSummonEvents()
        {
            const long D = MetaTime.Day;
            const string F = SummonEventsConfig.Featured;
            Reward Cur(string c, long n) => Reward.Cur(c, n);
            SummonTaskLineDef Task(string id, string text, string counter, Reward reward, params long[] targets)
            {
                var t = new SummonTaskLineDef { Id = id, Text = text, CounterKey = counter, Reward = reward };
                t.Targets.AddRange(targets);
                return t;
            }
            SummonExchangeItemDef X(string id, string name, long price, Reward r, int limit) =>
                new SummonExchangeItemDef { Id = id, Name = name, Price = price, Reward = r, EventLimit = limit };
            SummonMilestoneDef M(int pulls, params Reward[] r) { var m = new SummonMilestoneDef { Pulls = pulls }; m.Rewards.AddRange(r); return m; }
            void Pass(SummonEventTypeDef d, long[] free, long[] premium, List<Reward> premiumExtraLastDay)
            {
                for (int i = 0; i < free.Length; i++)
                {
                    var day = new SummonPassDayDef { Day = i + 1 };
                    day.Free.Add(Cur(d.TicketCurrency, free[i]));
                    day.Premium.Add(Cur(d.TicketCurrency, premium[i]));
                    if (i == free.Length - 1) day.Premium.AddRange(premiumExtraLastDay);
                    d.Pass.Add(day);
                }
            }
            ProductDef Product(string id, string name, ProductKind kind, SummonEventType type, int cents, int dailyLimit, params Reward[] contents)
            {
                var p = new ProductDef { Id = id, Name = name, Kind = kind, PriceUsdCents = cents, StoreProductId = "rs." + id, SummonEvent = type, DailyLimit = dailyLimit };
                p.Contents.AddRange(contents);
                Products[id] = p;
                return p;
            }
            void Ad(string id, string name, Reward r) => AdPlacements[id] = new AdPlacementDef { Id = id, Name = name, DailyCap = 1, Rewards = { r } };

            // ---- hero events: 6 days, every hero in turn (8 heroes → each one every 48 days) ---------------------------
            var hero = new SummonEventTypeDef
            {
                Type = SummonEventType.Hero, Name = "Hero Summon", Feature = Features.Heroes,
                TicketCurrency = Currencies.HeroTickets, TokenCurrency = Currencies.HeroSigils, TokensPerPull = 10,
                EpochMs = LiveOps.EpochMs, DurationMs = 6 * D, FirstEventMinMs = 4 * D,
                PassProductId = "summon_pass_hero", AdPlacementId = "summon_ad_hero",
            };
            hero.Rotation.AddRange(new[]
            {
                "hero_star_knight", "hero_chef", "hero_void_pirate", "hero_glacier_monk",
                "hero_sparkplug", "hero_alchemist", "hero_beast_tamer", "hero_noodle_ninja",
                "hero_hourglass_hermit", // hero & mount kits (appended)
            });
            // Pull system: 1.2% the featured hero's batch of 50 shards (Luck 100), 98.8% filler (no Legendary / Rare hero drops).
            hero.Gacha = SummonGacha("Hero Summon", hero.TicketCurrency, new GachaEntry(RewardKinds.Hero, F, 1, 0, 1),
                new GachaEntry(RewardKinds.Currency, Currencies.HeroXp, 300, 0, 88.75),
                new GachaEntry(RewardKinds.Currency, Currencies.HeroXp, 1000, 0, 5),
                new GachaEntry(RewardKinds.Currency, Currencies.AlienTokens, 1, 0, 2),
                new GachaEntry(RewardKinds.Currency, Currencies.PartTokens, 1, 0, 2),
                new GachaEntry(RewardKinds.Currency, Currencies.BlueprintTokens, 1, 0, 1),
                new GachaEntry(RewardKinds.Currency, ProgressionCurrencies.PartAwakenCores, 1, 0, 0.05));
            // Tasks (one ticket per reached target): an active F2P player reaches ~4 of 5 targets per line in 6 days
            // (simulator --counter-rates: ~120 enemies, ~3.5 won levels, ~5 mini-game medals, ~6 Alien / ~10 Part / ~3
            // Blueprint pulls a day), a casual player ~1–2, a binge player all.
            var ht = Cur(hero.TicketCurrency, 1);
            hero.Tasks.Add(Task("enemies", "Defeat {0} enemies", "run_enemies_defeated", ht, 50, 150, 250, 500, 1000));
            hero.Tasks.Add(Task("levels", "Win {0} levels", "runs_completed", ht, 2, 5, 10, 20, 35));
            hero.Tasks.Add(Task("minigames", "Win {0} mini-games", "run_minigames_won", ht, 2, 5, 10, 20, 35));
            hero.Tasks.Add(Task("alien_pulls", "Do {0} Alien pulls", "pulls_alien", ht, 5, 10, 20, 35, 60));
            hero.Tasks.Add(Task("part_pulls", "Do {0} Part pulls", "pulls_part", ht, 10, 20, 35, 60, 100));
            hero.Tasks.Add(Task("blueprint_pulls", "Do {0} Blueprint pulls", "pulls_blueprint", ht, 3, 6, 10, 15, 25));
            // Shards outside pulls are tiny next to the 50-shard batch (owner, 2026-11-25): milestones ×5 / ×10, exchange ×5, pass ×5.
            hero.Milestones.Add(M(10, Cur(Currencies.HeroXp, 2000)));
            hero.Milestones.Add(M(25, new Reward(RewardKinds.HeroShards, F, 5)));
            hero.Milestones.Add(M(50, Cur(hero.TicketCurrency, 3)));
            hero.Milestones.Add(M(100, new Reward(RewardKinds.HeroShards, F, 10)));
            hero.Milestones.Add(M(150, new Reward(RewardKinds.Hero, F, 1)));
            hero.Exchange.Add(X("hero_shards", "Featured shards", 60, new Reward(RewardKinds.HeroShards, F, 5), 3));
            hero.Exchange.Add(X("hero_ticket", "Crest", 150, Cur(hero.TicketCurrency, 1), 3));
            hero.Exchange.Add(X("hero_xp", "Hero XP", 40, Cur(Currencies.HeroXp, 2000), 10));
            hero.Exchange.Add(X("hero_alien_tokens", "Signals", 80, Cur(Currencies.AlienTokens, 2), 3));
            hero.Exchange.Add(X("hero_diamonds", "Diamonds", 100, Cur(Currencies.Diamonds, 50), 5));
            Pass(hero, new long[] { 1, 1, 1, 2, 2, 3 }, new long[] { 5, 5, 5, 6, 6, 8 }, new List<Reward> { new Reward(RewardKinds.HeroShards, F, 5) });
            Product(hero.PassProductId, "Crest Pass", ProductKind.SummonPass, SummonEventType.Hero, 999, 0);
            hero.PackProductIds.Add(Product("summon_pack_hero_s", "Crest Pack", ProductKind.SummonPack, SummonEventType.Hero, 299, 3, Cur(hero.TicketCurrency, 5), Cur(Currencies.Diamonds, 300)).Id);
            hero.PackProductIds.Add(Product("summon_pack_hero_m", "Crest Chest", ProductKind.SummonPack, SummonEventType.Hero, 799, 3, Cur(hero.TicketCurrency, 14), Cur(Currencies.Diamonds, 800)).Id);
            hero.PackProductIds.Add(Product("summon_pack_hero_l", "Crest Vault", ProductKind.SummonPack, SummonEventType.Hero, 1999, 2, Cur(hero.TicketCurrency, 38), Cur(Currencies.Diamonds, 2000)).Id);
            Ad(hero.AdPlacementId, "Free Crest", Cur(hero.TicketCurrency, 1));
            hero.MigrationGift.Add(Cur(hero.TicketCurrency, 10));
            SummonEvents.Types[hero.Type] = hero;

            // ---- mount events: 3 days, every mount in turn (6 mounts → each one every 18 days) ------------------------
            var mount = new SummonEventTypeDef
            {
                Type = SummonEventType.Mount, Name = "Mount Summon", Feature = Features.Mounts,
                TicketCurrency = Currencies.MountTickets, TokenCurrency = Currencies.MountBolts, TokensPerPull = 10,
                EpochMs = LiveOps.EpochMs, DurationMs = 3 * D, FirstEventMinMs = 2 * D,
                PassProductId = "summon_pass_mount", AdPlacementId = "summon_ad_mount",
            };
            mount.Rotation.AddRange(new[]
            {
                "mount_scout_saucer", "mount_magma_barge", "mount_frost_frigate", "mount_toxic_hauler", "mount_star_lancer", "mount_hive_carrier",
                "mount_rift_racer", "mount_aegis_walker", "mount_chrono_skiff", // hero & mount kits (appended)
            });
            // Pull system: 1.2% the featured mount's batch of 50 shards (Luck 100), 98.8% filler (no Legendary / Rare mount drops).
            mount.Gacha = SummonGacha("Mount Summon", mount.TicketCurrency, new GachaEntry(RewardKinds.Mount, F, 1, 0, 1),
                new GachaEntry(RewardKinds.Currency, Currencies.Fuel, 300, 0, 81.75),
                new GachaEntry(RewardKinds.Currency, Currencies.Fuel, 1500, 0, 12), // 5% + the former Mount Cores ×5 (7%, 1 core = 300 Fuel)
                new GachaEntry(RewardKinds.Currency, Currencies.BlueprintTokens, 1, 0, 2),
                new GachaEntry(RewardKinds.Currency, Currencies.PartTokens, 1, 0, 2),
                new GachaEntry(RewardKinds.Currency, Currencies.AlienTokens, 1, 0, 1),
                new GachaEntry(RewardKinds.Currency, ProgressionCurrencies.PartAwakenCores, 1, 0, 0.05));
            // 3-day targets: an active F2P player reaches ~3 of 5 per line (mount events come twice as often).
            var mt = Cur(mount.TicketCurrency, 1);
            mount.Tasks.Add(Task("enemies", "Defeat {0} enemies", "run_enemies_defeated", mt, 50, 150, 300, 500, 800));
            mount.Tasks.Add(Task("levels", "Win {0} levels", "runs_completed", mt, 2, 4, 8, 15, 25));
            mount.Tasks.Add(Task("minigames", "Win {0} mini-games", "run_minigames_won", mt, 2, 5, 10, 20, 35));
            mount.Tasks.Add(Task("alien_pulls", "Do {0} Alien pulls", "pulls_alien", mt, 3, 8, 15, 25, 40));
            mount.Tasks.Add(Task("part_pulls", "Do {0} Part pulls", "pulls_part", mt, 5, 15, 25, 45, 70));
            mount.Tasks.Add(Task("blueprint_pulls", "Do {0} Blueprint pulls", "pulls_blueprint", mt, 2, 4, 8, 12, 20));
            mount.Milestones.Add(M(10, Cur(Currencies.Fuel, 2000)));
            mount.Milestones.Add(M(25, Cur(MountShardsOf(F), 5)));
            mount.Milestones.Add(M(50, Cur(mount.TicketCurrency, 3)));
            mount.Milestones.Add(M(80, Cur(Currencies.Fuel, 9000))); // was Mount Cores ×30 (1 core = 300 Fuel)
            mount.Milestones.Add(M(120, new Reward(RewardKinds.Mount, F, 1)));
            mount.Exchange.Add(X("mount_shards", "Featured shards", 80, Cur(MountShardsOf(F), 5), 2));
            mount.Exchange.Add(X("mount_ticket", "Saddle", 150, Cur(mount.TicketCurrency, 1), 3));
            // The former Mount Cores ×10 for 100 (2) is gone; its 200 tokens a week went to 5 more Fuel purchases (limit 10 → 15).
            mount.Exchange.Add(X("mount_fuel", "Fuel", 40, Cur(Currencies.Fuel, 1500), 15));
            mount.Exchange.Add(X("mount_bp_tokens", "Schematics", 80, Cur(Currencies.BlueprintTokens, 2), 3));
            Pass(mount, new long[] { 1, 1, 2 }, new long[] { 4, 5, 7 }, new List<Reward> { Cur(MountShardsOf(F), 5) });
            Product(mount.PassProductId, "Saddle Pass", ProductKind.SummonPass, SummonEventType.Mount, 499, 0);
            mount.PackProductIds.Add(Product("summon_pack_mount_s", "Saddle Pack", ProductKind.SummonPack, SummonEventType.Mount, 199, 3, Cur(mount.TicketCurrency, 4), Cur(Currencies.Diamonds, 200)).Id);
            mount.PackProductIds.Add(Product("summon_pack_mount_m", "Saddle Chest", ProductKind.SummonPack, SummonEventType.Mount, 599, 3, Cur(mount.TicketCurrency, 12), Cur(Currencies.Diamonds, 600)).Id);
            mount.PackProductIds.Add(Product("summon_pack_mount_l", "Saddle Vault", ProductKind.SummonPack, SummonEventType.Mount, 1499, 2, Cur(mount.TicketCurrency, 32), Cur(Currencies.Diamonds, 1500)).Id);
            Ad(mount.AdPlacementId, "Free Saddle", Cur(mount.TicketCurrency, 1));
            mount.MigrationGift.Add(Cur(mount.TicketCurrency, 10));
            SummonEvents.Types[mount.Type] = mount;
        }

        /// <summary>Mount shard currency of a mount id, or of the featured placeholder (resolved by the summon system).</summary>
        public static string MountShardsOf(string mountId) => Currencies.MountShards(mountId);

        /// <summary>
        /// A summon event's pull table: the Common filler tier (entry weights = percent of all pulls) and the Mythic tier (the featured
        /// batch) at a flat Mythic rate of 100 − filler; the Mythic pity (Luck) at 100; no Legendary pity, no 10-pull rule.
        /// </summary>
        private static GachaTypeDef SummonGacha(string name, string ticket, GachaEntry featured, params GachaEntry[] filler)
        {
            var g = new GachaTypeDef
            {
                Name = name, TokenCurrency = ticket, TokenCost1 = 1, TokenCost10 = 10,
                MythicPity = 100, LegendaryPity = 0, TenPullGuarantee = false,
            };
            var common = new GachaTierDef { Tier = Rarity.Common };
            foreach (var e in filler) { common.Pool.Add(e); common.Weight += e.Weight; }
            common.Weight = Math.Round(common.Weight, 6);
            g.Tiers.Add(common);
            var mythic = new GachaTierDef { Tier = Rarity.Mythic, Weight = Math.Round(100 - common.Weight, 6) };
            mythic.Pool.Add(featured);
            g.Tiers.Add(mythic);
            return g;
        }
    }
}
