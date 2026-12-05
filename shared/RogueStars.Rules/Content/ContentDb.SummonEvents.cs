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
        /// <summary>General resources grow with the player's progress (×<see cref="ContentDb.PatrolScale"/> of the highest main level, rounded to 5).</summary>
        public bool Scales;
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
        /// <summary>Exchange token currency: part of the pull pool (Rare 10, Epic 20, Legendary 100; owner 2026-12-02).</summary>
        public string TokenCurrency;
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
            SummonExchangeItemDef X(string id, string name, long price, Reward r, int limit, bool scales = false) =>
                new SummonExchangeItemDef { Id = id, Name = name, Price = price, Reward = r, EventLimit = limit, Scales = scales };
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
            // the pull progress track: pull currencies, Diamonds and the type's own resource every 10 to 50, then every 25 to 300
            void Progress(SummonEventTypeDef d, Reward resource, Reward copy)
            {
                Reward More(Reward r, long k) => new Reward(r.Kind, r.Id, r.Amount * k, r.Rarity);
                d.Milestones.Add(M(10, Cur(Currencies.PartTokens, 2)));
                d.Milestones.Add(M(20, resource));
                d.Milestones.Add(M(30, Cur(Currencies.AlienTokens, 2)));
                d.Milestones.Add(M(40, Cur(Currencies.Diamonds, 50)));
                d.Milestones.Add(M(50, Cur(d.TicketCurrency, 1)));
                d.Milestones.Add(M(75, Cur(Currencies.BlueprintTokens, 2)));
                d.Milestones.Add(M(100, More(resource, 3)));
                d.Milestones.Add(M(125, Cur(Currencies.PartTokens, 3)));
                d.Milestones.Add(M(150, Cur(Currencies.Diamonds, 100)));
                d.Milestones.Add(M(175, Cur(Currencies.AlienTokens, 3)));
                d.Milestones.Add(M(200, Cur(d.TicketCurrency, 2)));
                d.Milestones.Add(M(225, More(resource, 5)));
                d.Milestones.Add(M(250, Cur(Currencies.BlueprintTokens, 3)));
                d.Milestones.Add(M(275, Cur(Currencies.Diamonds, 150)));
                d.Milestones.Add(M(300, copy));
            }
            void Exchange(SummonEventTypeDef d, string key, Reward shards, Reward resource)
            {
                d.Exchange.Add(X(key + "_mythic_alien", "Random Mythic alien", 5000, new Reward(RewardKinds.Alien, "*", 1, (int)Rarity.Mythic), 1));
                d.Exchange.Add(X(key + "_mythic_blueprint", "Random Mythic blueprint", 5000, new Reward(RewardKinds.Blueprint, "*", 1, (int)Rarity.Mythic), 1));
                d.Exchange.Add(X(key + "_mythic_part", "Random Mythic part", 5000, new Reward(RewardKinds.Part, "*", 1, (int)Rarity.Mythic), 1));
                d.Exchange.Add(X(key + "_shards", "Featured shards", 100, shards, 3));
                d.Exchange.Add(X(key + "_ticket", d.TicketCurrency == Currencies.HeroTickets ? "Crest" : "Saddle", 150, Cur(d.TicketCurrency, 1), 3)); // the pull currency by its name
                d.Exchange.Add(X(key + "_part_tokens", "Crates", 80, Cur(Currencies.PartTokens, 2), 5));
                d.Exchange.Add(X(key + "_alien_tokens", "Signals", 80, Cur(Currencies.AlienTokens, 2), 5));
                d.Exchange.Add(X(key + "_bp_tokens", "Schematics", 80, Cur(Currencies.BlueprintTokens, 2), 5));
                d.Exchange.Add(X(key + "_diamonds", "Diamonds", 100, Cur(Currencies.Diamonds, 50), 5));
                d.Exchange.Add(X(key + "_resource", Fmt(resource.Id), 40, resource, 10, true));
                d.Exchange.Add(X(key + "_ore", "Ore", 50, Cur(Currencies.Ore, 5000), 5, true));
                d.Exchange.Add(X(key + "_biomass", "Biomass", 50, Cur(Currencies.Biomass, 5000), 5, true));
            }
            string Fmt(string currency) => currency == Currencies.HeroXp ? "Hero XP" : currency == Currencies.Fuel ? "Fuel" : currency;
            void Ad(string id, string name, Reward r) => AdPlacements[id] = new AdPlacementDef { Id = id, Name = name, DailyCap = 1, Rewards = { r } };

            // ---- hero events: 6 days, every hero in turn (8 heroes → each one every 48 days) ---------------------------
            var hero = new SummonEventTypeDef
            {
                Type = SummonEventType.Hero, Name = "Hero Summon", Feature = Features.Heroes,
                TicketCurrency = Currencies.HeroTickets, TokenCurrency = Currencies.HeroSigils,
                EpochMs = LiveOps.EpochMs, DurationMs = 6 * D, FirstEventMinMs = 6 * D, // owner 2026-12-05: "make hero event 6 days long" (the first one too)
                PassProductId = "summon_pass_hero", AdPlacementId = "summon_ad_hero",
            };
            hero.Rotation.AddRange(new[]
            {
                "hero_star_knight", "hero_chef", "hero_void_pirate", "hero_glacier_monk",
                "hero_sparkplug", "hero_alchemist", "hero_beast_tamer", "hero_noodle_ninja",
                "hero_hourglass_hermit", // hero & mount kits (appended)
            });
            // Pull system: 1.2% the featured hero's batch of 50 shards (Luck 100), 98.8% filler (no Legendary / Rare hero drops).
            hero.Gacha = SummonGacha("Hero Summon", hero.TicketCurrency, hero.TokenCurrency, new GachaEntry(RewardKinds.Hero, F, 1, 0, 1),
                new GachaEntry(RewardKinds.Currency, Currencies.HeroXp, 300, 0, 25.75), // the filler keeps the pull currencies' old absolute odds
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
            // Pull progress (owner 2026-12-02): small and regular, pull currencies and general resources; 300 = another copy of the hero.
            // Per event (a new event starts at 0).
            Progress(hero, Cur(Currencies.HeroXp, 1000), new Reward(RewardKinds.Hero, F, 1));
            // Exchange (owner 2026-12-02): a random Mythic alien, blueprint and part at 5000 each, pull currencies, general resources
            // that grow with the player (an F2P player earns ~800 tokens in ~40 pulls; payers more)
            Exchange(hero, "hero", new Reward(RewardKinds.HeroShards, F, 5), Cur(Currencies.HeroXp, 2000));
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
                TicketCurrency = Currencies.MountTickets, TokenCurrency = Currencies.MountBolts,
                EpochMs = LiveOps.EpochMs, DurationMs = 3 * D, FirstEventMinMs = 2 * D,
                PassProductId = "summon_pass_mount", AdPlacementId = "summon_ad_mount",
            };
            mount.Rotation.AddRange(new[]
            {
                "mount_scout_saucer", "mount_magma_barge", "mount_frost_frigate", "mount_toxic_hauler", "mount_star_lancer", "mount_hive_carrier",
                "mount_rift_racer", "mount_aegis_walker", "mount_chrono_skiff", // hero & mount kits (appended)
            });
            // Pull system: 1.2% the featured mount's batch of 50 shards (Luck 100), 98.8% filler (no Legendary / Rare mount drops).
            mount.Gacha = SummonGacha("Mount Summon", mount.TicketCurrency, mount.TokenCurrency, new GachaEntry(RewardKinds.Mount, F, 1, 0, 1),
                new GachaEntry(RewardKinds.Currency, Currencies.Fuel, 300, 0, 18.75), // the filler keeps the pull currencies' old absolute odds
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
            Progress(mount, Cur(Currencies.Fuel, 1000), new Reward(RewardKinds.Mount, F, 1));
            Exchange(mount, "mount", Cur(MountShardsOf(F), 5), Cur(Currencies.Fuel, 1500));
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
        private static GachaTypeDef SummonGacha(string name, string ticket, string token, GachaEntry featured, params GachaEntry[] filler)
        {
            var g = new GachaTypeDef
            {
                Name = name, TokenCurrency = ticket, TokenCost1 = 1, TokenCost10 = 10,
                MythicPity = 100, LegendaryPity = 0, TenPullGuarantee = false,
            };
            // owner 2026-12-02: the exchange currency is part of the pool (Rare 10, Epic 20, Legendary 100): ~19.5 a pull on average,
            // ~800 for an F2P player's ~40 pulls an event; the filler keeps its own odds inside Common
            const double mythicPct = 1.2, legendaryPct = 13, epicPct = 15, rarePct = 35;
            var common = new GachaTierDef { Tier = Rarity.Common, Weight = Math.Round(100 - mythicPct - legendaryPct - epicPct - rarePct, 6) };
            double fillerSum = 0;
            foreach (var e in filler) { common.Pool.Add(e); fillerSum += e.Weight; }
            // filler weights are percent of all pulls: they must add up to the Common tier
            if (Math.Abs(fillerSum - common.Weight) > 1e-6) throw new InvalidOperationException(name + ": filler " + fillerSum + " != Common " + common.Weight);
            g.Tiers.Add(common);
            foreach (var (tier, pct, amount) in new[] { (Rarity.Rare, rarePct, 10L), (Rarity.Epic, epicPct, 20L), (Rarity.Legendary, legendaryPct, 100L) })
            {
                var t = new GachaTierDef { Tier = tier, Weight = pct };
                t.Pool.Add(new GachaEntry(RewardKinds.Currency, token, amount, 0, 1));
                g.Tiers.Add(t);
            }
            var mythic = new GachaTierDef { Tier = Rarity.Mythic, Weight = mythicPct };
            mythic.Pool.Add(featured);
            g.Tiers.Add(mythic);
            return g;
        }
    }
}
