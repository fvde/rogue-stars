using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Content
{
    public enum QuestKind { Daily, Weekly, Achievement, NewPlayer }

    /// <summary>
    /// Counter-driven quest: progress = state.Counter(CounterKey) since the period start (daily/weekly)
    /// or absolute (achievements, new-player event).
    /// </summary>
    [Serializable]
    public sealed class QuestDef
    {
        public string Id;
        public string Name;
        public QuestKind Kind;
        public string CounterKey;
        public long Target;
        public List<Reward> Rewards = new List<Reward>();
        /// <summary>Points for the daily/weekly point track.</summary>
        public long Points;
        public long SeasonXp;
        /// <summary>New-player event: available from this day (1-based) of the event.</summary>
        public int Day;
        /// <summary>Hidden until this feature is unlocked (optional).</summary>
        public string Feature;
        /// <summary>Needs rewarded ads: hidden while ads are disabled (<see cref="ShopConfig.AdsDisabled"/>).</summary>
        public bool NeedsAds;
        /// <summary>Hidden once this feature unlocks (a later quest of the same kind takes its place).</summary>
        public string HiddenOnce;
        /// <summary>
        /// Achievements only: a repeating milestone every <see cref="Every"/> of the counter (claimed milestones are counted in
        /// <c>QuestState.AchievementClaims</c>); <see cref="Target"/> is the same number (the next milestone's distance).
        /// 0 = a one-time quest.
        /// </summary>
        public long Every;
    }

    /// <summary>Daily and weekly quest points; NewPlayer: the Week 1 questline's points, filling its reward snake (never reset).</summary>
    public enum PointTrack { Daily, Weekly, NewPlayer }

    [Serializable]
    public sealed class PointChestDef
    {
        public PointTrack Track;
        public long Points;
        public List<Reward> Rewards = new List<Reward>();
        /// <summary>Pull tokens, each of a random type the player has unlocked (Part, Alien, Blueprint), drawn with the deterministic player stream.</summary>
        public int RandomTokens;
        /// <summary>This many tokens of EACH pull type the player has unlocked.</summary>
        public int TokensEachType;
        /// <summary>
        /// Resources scaled to the player (owner 2026-12-04): each this size of its currency at the player's main level
        /// (ContentDb.RewardValue), in nice numbers (PrettyAmount) — daily chests Medium, weekly chests Large.
        /// </summary>
        public List<ScaledReward> Scaled = new List<ScaledReward>();
        /// <summary>Claimable only once this feature is unlocked (Week 1: a Mythic blueprint waits for the City, owner 2026-12-04).</summary>
        public string Feature;
    }

    [Serializable]
    public sealed class ScaledReward
    {
        public string Currency;
        public RewardSize Size;
        public ScaledReward() { }
        public ScaledReward(string currency, RewardSize size) { Currency = currency; Size = size; }
    }

    [Serializable]
    public sealed class RetentionConfig
    {
        /// <summary>7-day login cycle: a missed day pauses the cycle, it never resets (no streak loss).</summary>
        public List<List<Reward>> LoginCycle = new List<List<Reward>>();
        /// <summary>New-player event length in days (its quests unlock one day's set per day).</summary>
        public int NewPlayerEventDays = 7;
        /// <summary>Extra days to claim leftovers after the event.</summary>
        public int NewPlayerGraceDays = 3;
        /// <summary>Absence that triggers the returning-player gift mail.</summary>
        public long ReturningAfterMs = 7 * MetaTime.Day;
        public long ReturningCooldownMs = 30 * MetaTime.Day;
        public string ReturningMailTemplate = "returning_gift";
    }

    public sealed partial class ContentDb
    {
        public readonly Dictionary<string, QuestDef> Quests = new Dictionary<string, QuestDef>();
        public readonly List<PointChestDef> PointChests = new List<PointChestDef>();
        public readonly RetentionConfig Retention = new RetentionConfig();

        /// <summary>Week 1: points per new-player quest and the points between two tiles of its reward snake.</summary>
        public const long NewPlayerQuestPoints = 10, NewPlayerTileEvery = 30;

        public QuestDef Quest(string id) => id != null && Quests.TryGetValue(id, out var q) ? q : null;

        partial void BuildQuests()
        {
            Reward Dia(long n) => Reward.Cur(Currencies.Diamonds, n);
            void Q(string id, string name, QuestKind kind, string counter, long target, long points, long xp, string feature, params Reward[] rewards)
            {
                var q = new QuestDef { Id = id, Name = name, Kind = kind, CounterKey = counter, Target = target, Points = points, SeasonXp = xp, Feature = feature };
                q.Rewards.AddRange(rewards);
                Quests[id] = q;
            }

            // Quest availability rule (owner, 2026-11-26): Daily Quests are there from level 1 (no unlock moment), so every quest is gated by the
            // feature that makes it possible (the Feature field keeps it hidden until then) and the early track must be completable alone.
            // Daily and weekly quests pay no reward of their own, only points: the bar's chests are the reward (owner, 2026-11-26).
            // Daily (reset 00:00 UTC). Early set (no feature, from level 1): login, runs, battles, skills, stamina = exactly 100 points, so
            // every daily chest is reachable without ads, the shop or the arena; the later quests are extra points.
            Q("d_login", "Log in", QuestKind.Daily, Systems.QuestSystem.ActiveDaysCounter, 1, 10, 10, null);
            Q("d_runs", "Complete 3 runs", QuestKind.Daily, "runs_completed", 3, 25, 20, null);
            Q("d_battles", "Win 10 battles", QuestKind.Daily, "run_battles_won", 10, 20, 10, null);
            // Replaces "Do 1 Part pull" (a pull costs tokens or Diamonds, a new player may have none): picking skills costs nothing, and a
            // single run of a Casual player has 7 or more picks.
            Q("d_skills", "Pick 5 run skills", QuestKind.Daily, "run_skills_drafted", 5, 20, 10, null);
            Q("d_stamina", "Spend 30 stamina", QuestKind.Daily, "stamina_spent", 30, 25, 10, null);
            // once Portal Patrol unlocks (its Quick Patrol spends stamina too) the stamina quest asks for 60 (owner 2026-12-04)
            Quests["d_stamina"].HiddenOnce = Features.Patrol;
            Q("d_stamina_patrol", "Spend 60 stamina", QuestKind.Daily, "stamina_spent", 60, 25, 10, Features.Patrol);
            // Extras from the feature that makes them possible. The ad quest also hides while ads are off (QuestDef.NeedsAds).
            Q("d_shop", "Buy 1 shop item", QuestKind.Daily, "shop_items_bought", 1, 10, 5, null);
            Q("d_ad", "Watch 1 ad", QuestKind.Daily, "ads_watched", 1, 10, 5, null);
            Quests["d_ad"].NeedsAds = true;
            Q("d_arena", "Fight 2 arena battles", QuestKind.Daily, "arena_fights", 2, 20, 10, Features.Arena);

            // Weekly (reset Monday 00:00 UTC). Early set (runs, bosses, daily quests) = exactly 500 points: the weekly track is complete
            // before the City; the City, Breeding and Invasion quests are extra points.
            Q("w_runs", "Complete 20 runs", QuestKind.Weekly, "runs_completed", 20, 150, 100, null);
            Q("w_bosses", "Defeat 10 bosses", QuestKind.Weekly, "run_bosses_killed", 10, 150, 80, null);
            Q("w_daily", "Finish 14 daily quests", QuestKind.Weekly, "daily_quests_claimed", 14, 200, 100, null);
            // any 10 pulls: Part, Alien or Blueprint (owner 2026-12-04; Blueprint pulls alone were out of reach for some F2P weeks); still
            // offered from the City like the other extra quests, so the early set stays exactly 500
            Q("w_pulls", "Do 10 Part, Alien or Blueprint pulls", QuestKind.Weekly, "pulls_total", 10, 50, 50, Features.Blueprints);
            Q("w_buildings", "Upgrade 5 buildings", QuestKind.Weekly, "city_building_upgrades", 5, 50, 50, Features.BiomassFarm);
            Q("w_breed", "Breed 2 aliens", QuestKind.Weekly, "breeds_collected", 2, 50, 50, Features.Breeding);
            Q("w_invasion", "Fight 3 invasion battles", QuestKind.Weekly, "invasion_battles", 3, 100, 80, Features.Invasions);

            // Achievements: repeating milestones, linear (owner, 2026-11-26): the same reward every N of a counter, for ever. Counters are
            // absolute; claimed milestones are counted per achievement (QuestState.AchievementClaims).
            void A(string id, string name, string counter, long every, string feature, Reward reward)
            {
                Q(id, name, QuestKind.Achievement, counter, every, 0, 0, feature, reward);
                Quests[id].Every = every;
            }
            Reward Tok(string currency) => Reward.Cur(currency, 10);
            A("a_enemies", "Defeat 100 enemies", "run_enemies_defeated", 100, null, Dia(10));
            A("a_bosses", "Defeat 10 bosses", "run_bosses_killed", 10, null, Dia(20));
            A("a_minigames", "Play 10 mini-games", "run_minigames_played", 10, Features.RunMinigames, Dia(20));
            A("a_worm", "Gain 10 worm levels", "worm_level_max", 10, Features.WormLevel, Dia(50));
            A("a_pulls_part", "Do 100 Part pulls", "pulls_part", 100, Features.PartPulls, Tok(Currencies.PartTokens));
            A("a_pulls_alien", "Do 100 Alien pulls", "pulls_alien", 100, Features.AlienPulls, Tok(Currencies.AlienTokens));
            A("a_pulls_blueprint", "Do 100 Blueprint pulls", "pulls_blueprint", 100, Features.Blueprints, Tok(Currencies.BlueprintTokens));
            A("a_arena", "Win 50 arena fights", "arena_wins", 50, Features.Arena, Dia(50));
            A("a_invasion_top", "Be top contributor of an invasion", "invasion_top_contributor", 1, Features.Invasions, Dia(100));

            // Week 1 (owner 2026-12-04: "crucial time", "your reward too stingy", "some days there isn't even anything"): a questline of
            // about ten quests a day, each worth NewPlayerQuestPoints on the Week 1 snake (PointTrack.NewPlayer chests below). Every
            // quest is gated by the feature it needs and offered on the day an Active F2P player (an hour a day) has it: its targets
            // sit just under what the simulated Active F2P bot reaches by the end of that day (seeds 2 and 5, QuestSimTests), so an
            // active player finishes each day's set in about an hour. Login quests make sure every day has something.
            void NP(int day, string id, string name, string counter, long target, string feature = null, bool ads = false)
            {
                Q(id, name, QuestKind.NewPlayer, counter, target, NewPlayerQuestPoints, 0, feature);
                Quests[id].Day = day;
                Quests[id].NeedsAds = ads;
            }
            string ML = Requirements.MainLevelCounter, WL = Requirements.WormLevelCounter, Days = Systems.QuestSystem.ActiveDaysCounter;
            for (int d = 1; d <= 7; d++) NP(d, "np_login_" + d, d == 1 ? "Log in" : "Log in on " + d + " days", Days, d);
            // day 1: the first levels, Parts, worm levels, Aliens, minibosses
            NP(1, "np_clear_3", "Clear level 3", ML, 3);
            NP(1, "np_clear_8", "Clear level 8", ML, 8);
            NP(1, "np_battles_50", "Win 50 battles", "run_battles_won", 50);
            NP(1, "np_pulls_part_10", "Do 10 Part pulls", "pulls_part", 10, Features.PartPulls);
            NP(1, "np_equip_6", "Equip 6 parts", "part_equips", 6, Features.Parts);
            NP(1, "np_part_levels_20", "Upgrade parts 20 times", "part_levels", 20, Features.Parts);
            NP(1, "np_worm_5", "Reach worm level 5", WL, 5, Features.WormLevel);
            NP(1, "np_pulls_alien_10", "Do 10 Alien pulls", "pulls_alien", 10, Features.AlienPulls);
            NP(1, "np_minibosses_5", "Defeat 5 minibosses", "run_minibosses_killed", 5, Features.RunMiniboss);
            // day 2: Portal Patrol, worm and talents
            NP(2, "np_clear_10", "Clear level 10", ML, 10);
            NP(2, "np_clear_13", "Clear level 13", ML, 13);
            NP(2, "np_battles_180", "Win 180 battles", "run_battles_won", 180);
            NP(2, "np_talents_25", "Reach 25 talent ranks", "worm_talent_ranks", 25, Features.WormLevel);
            NP(2, "np_worm_9", "Reach worm level 9", WL, 9, Features.WormLevel);
            NP(2, "np_quick_2", "Use Quick Patrol 2 times", "patrol_quick", 2, Features.Patrol);
            NP(2, "np_stamina_150", "Spend 150 stamina", "stamina_spent", 150);
            NP(2, "np_ads_10", "Watch 10 ads", "ads_watched", 10, null, true);
            // day 3: the City and its Blueprints
            NP(3, "np_clear_15", "Clear level 15", ML, 15);
            NP(3, "np_build_3", "Build 3 buildings", "city_buildings_built", 3, Features.BiomassFarm);
            NP(3, "np_pulls_bp_10", "Do 10 Blueprint pulls", "pulls_blueprint", 10, Features.Blueprints);
            NP(3, "np_runs_22", "Complete 22 runs", "runs_completed", 22);
            NP(3, "np_pulls_part_40", "Do 40 Part pulls", "pulls_part", 40, Features.PartPulls);
            NP(3, "np_feed_60", "Feed 60 parts", "parts_fed", 60, Features.Parts);
            NP(3, "np_skills_160", "Pick 160 run skills", "run_skills_drafted", 160);
            NP(3, "np_minibosses_45", "Defeat 45 minibosses", "run_minibosses_killed", 45, Features.RunMiniboss);
            NP(3, "np_stamina_220", "Spend 220 stamina", "stamina_spent", 220);
            NP(3, "np_daily_20", "Finish 20 daily quests", "daily_quests_claimed", 20);
            // day 4
            NP(4, "np_runs_28", "Complete 28 runs", "runs_completed", 28);
            NP(4, "np_skills_220", "Pick 220 run skills", "run_skills_drafted", 220);
            NP(4, "np_battles_340", "Win 340 battles", "run_battles_won", 340);
            NP(4, "np_pulls_alien_35", "Do 35 Alien pulls", "pulls_alien", 35, Features.AlienPulls);
            NP(4, "np_quick_5", "Use Quick Patrol 5 times", "patrol_quick", 5, Features.Patrol);
            NP(4, "np_build_6", "Build 6 buildings", "city_buildings_built", 6, Features.BiomassFarm);
            NP(4, "np_shop_6", "Buy 6 shop items", "shop_items_bought", 6);
            NP(4, "np_daily_27", "Finish 27 daily quests", "daily_quests_claimed", 27);
            // day 5: Heroes (an Active F2P player reaches level 18 on day 3 to 5)
            NP(5, "np_bosses_32", "Defeat 32 bosses", "run_bosses_killed", 32);
            NP(5, "np_battles_420", "Win 420 battles", "run_battles_won", 420);
            NP(5, "np_pulls_bp_30", "Do 30 Blueprint pulls", "pulls_blueprint", 30, Features.Blueprints);
            NP(5, "np_pulls_part_75", "Do 75 Part pulls", "pulls_part", 75, Features.PartPulls);
            NP(5, "np_stamina_380", "Spend 380 stamina", "stamina_spent", 380);
            NP(5, "np_minibosses_85", "Defeat 85 minibosses", "run_minibosses_killed", 85, Features.RunMiniboss);
            NP(5, "np_clear_18", "Clear level 18", ML, 18);
            NP(5, "np_hero_10", "Do 10 Hero summons", "summon_pulls_total", 10, Features.Heroes);
            NP(5, "np_skills_280", "Pick 280 run skills", "run_skills_drafted", 280);
            NP(5, "np_daily_34", "Finish 34 daily quests", "daily_quests_claimed", 34);
            // day 6
            NP(6, "np_clear_19", "Clear level 19", ML, 19);
            NP(6, "np_runs_40", "Complete 40 runs", "runs_completed", 40);
            NP(6, "np_battles_520", "Win 520 battles", "run_battles_won", 520);
            NP(6, "np_pulls_alien_50", "Do 50 Alien pulls", "pulls_alien", 50, Features.AlienPulls);
            NP(6, "np_build_10", "Build 10 buildings", "city_buildings_built", 10, Features.BiomassFarm);
            NP(6, "np_hero_25", "Do 25 Hero summons", "summon_pulls_total", 25, Features.Heroes);
            NP(6, "np_feed_105", "Feed 105 parts", "parts_fed", 105, Features.Parts);
            NP(6, "np_quick_8", "Use Quick Patrol 8 times", "patrol_quick", 8, Features.Patrol);
            NP(6, "np_daily_41", "Finish 41 daily quests", "daily_quests_claimed", 41);
            // day 7
            NP(7, "np_runs_45", "Complete 45 runs", "runs_completed", 45);
            NP(7, "np_bosses_45", "Defeat 45 bosses", "run_bosses_killed", 45);
            NP(7, "np_battles_600", "Win 600 battles", "run_battles_won", 600);
            NP(7, "np_pulls_part_105", "Do 105 Part pulls", "pulls_part", 105, Features.PartPulls);
            NP(7, "np_pulls_bp_55", "Do 55 Blueprint pulls", "pulls_blueprint", 55, Features.Blueprints);
            NP(7, "np_build_14", "Build 14 buildings", "city_buildings_built", 14, Features.BiomassFarm);
            NP(7, "np_clear_20", "Clear level 20", ML, 20);
            NP(7, "np_hero_36", "Do 36 Hero summons", "summon_pulls_total", 36, Features.Heroes);
            NP(7, "np_stamina_540", "Spend 540 stamina", "stamina_spent", 540);
            NP(7, "np_daily_48", "Finish 48 daily quests", "daily_quests_claimed", 48);

            void Chest(PointTrack track, long points, params Reward[] rewards)
            {
                var c = new PointChestDef { Track = track, Points = points };
                c.Rewards.AddRange(rewards);
                PointChests.Add(c);
            }
            // Point chests (owner, 2026-11-26). Daily: Stamina, Biomass, Ore, Gear Cores and 100 Diamonds spread over the five; the last
            // chest holds 3 pull tokens, each of a random unlocked type. The first chests pay what a level 1 player can use; Gear Cores
            // wait for the third (the reward gate holds them until a part can use them).
            // Daily chests' resources are Medium rewards at the player's level, weekly ones Large (owner 2026-12-04: the fixed amounts
            // were huge at level 1 and nothing at level 500); Stamina and Diamonds stay fixed.
            ScaledReward M(string cur) => new ScaledReward(cur, RewardSize.Medium);
            ScaledReward Lg(string cur) => new ScaledReward(cur, RewardSize.Large);
            Chest(PointTrack.Daily, 20, Reward.Cur(Currencies.Stamina, 10), Dia(10));
            PointChests[PointChests.Count - 1].Scaled.Add(M(Currencies.Ore));
            Chest(PointTrack.Daily, 40, Dia(20));
            PointChests[PointChests.Count - 1].Scaled.Add(M(Currencies.Biomass));
            Chest(PointTrack.Daily, 60, Reward.Cur(Currencies.Stamina, 10), Dia(20));
            PointChests[PointChests.Count - 1].Scaled.Add(M(Currencies.GearCores));
            Chest(PointTrack.Daily, 80, Dia(20));
            PointChests[PointChests.Count - 1].Scaled.AddRange(new[] { M(Currencies.Ore), M(Currencies.Biomass) });
            Chest(PointTrack.Daily, 100, Dia(30));
            PointChests[PointChests.Count - 1].RandomTokens = 3;
            // Weekly: 500 Diamonds spread, Large Ore, Biomass and Gear Cores, 5 tokens of each unlocked pull type, one Part awakening
            // core in the top chest.
            Chest(PointTrack.Weekly, 100, Dia(50));
            PointChests[PointChests.Count - 1].Scaled.Add(Lg(Currencies.Ore));
            Chest(PointTrack.Weekly, 200, Dia(100));
            PointChests[PointChests.Count - 1].Scaled.Add(Lg(Currencies.Biomass));
            Chest(PointTrack.Weekly, 300, Dia(100));
            PointChests[PointChests.Count - 1].Scaled.AddRange(new[] { Lg(Currencies.GearCores), Lg(Currencies.Ore) });
            Chest(PointTrack.Weekly, 400, Dia(100));
            PointChests[PointChests.Count - 1].Scaled.Add(Lg(Currencies.Biomass));
            PointChests[PointChests.Count - 1].TokensEachType = 5;
            Chest(PointTrack.Weekly, 500, Reward.Cur(ProgressionCurrencies.PartAwakenCores, 1), Dia(150));

            List<Reward> L(params Reward[] r) => new List<Reward>(r);
            var lc = Retention.LoginCycle;
            lc.Add(L(Dia(20)));
            lc.Add(L(Reward.Cur(Currencies.Stamina, 20)));
            lc.Add(L(Reward.Cur(Currencies.PartTokens, 2)));
            lc.Add(L(Dia(30)));
            lc.Add(L(Reward.Cur(Currencies.BlueprintTokens, 2)));
            lc.Add(L(Reward.Cur(Currencies.GearCores, 50)));
            lc.Add(L(Dia(80), Reward.Cur(Currencies.AlienTokens, 2)));

            // The Week 1 snake (owner 2026-12-04): a reward tile every NewPlayerTileEvery points, laid out like the hero event's pull
            // snake. About three tiles a day for an active player; a random Legendary part closes day 1, a Legendary alien comes with
            // the Aliens, a Legendary blueprint only with the City (level 15), a random Mythic part at the very end (owner 2026-12-04:
            // one Mythic, not four). Feature-bound tiles wait until their feature unlocks.
            int tile = 0;
            void T(string feature, params Reward[] r)
            {
                var c = new PointChestDef { Track = PointTrack.NewPlayer, Points = ++tile * NewPlayerTileEvery, Feature = feature };
                c.Rewards.AddRange(r);
                PointChests.Add(c);
            }
            T(null, Dia(100));
            T(Features.PartPulls, Reward.Cur(Currencies.PartTokens, 10));
            T(Features.Parts, new Reward(RewardKinds.Part, RewardWildcard.Any, 1, (int)Rarity.Legendary));
            T(null, Reward.Cur(Currencies.Stamina, 60));
            T(Features.AlienPulls, Reward.Cur(Currencies.AlienTokens, 10));
            T(null, Dia(200));
            T(Features.WormLevel, Reward.Cur(Currencies.Biomass, 5000));
            T(Features.Blueprints, Reward.Cur(Currencies.BlueprintTokens, 10));
            T(Features.Aliens, new Reward(RewardKinds.Alien, RewardWildcard.Any, 1, (int)Rarity.Legendary));
            T(null, Dia(300));
            T(Features.PartPulls, Reward.Cur(Currencies.PartTokens, 15));
            T(Features.Parts, Reward.Cur(Currencies.GearCores, 100));
            T(Features.AlienPulls, Reward.Cur(Currencies.AlienTokens, 10));
            T(Features.Heroes, Reward.Cur(Currencies.HeroTickets, 1));
            T(Features.BiomassFarm, new Reward(RewardKinds.Blueprint, RewardWildcard.Any, 1, (int)Rarity.Legendary));
            T(null, Dia(400));
            T(Features.Blueprints, Reward.Cur(Currencies.BlueprintTokens, 10));
            T(null, Reward.Cur(Currencies.Stamina, 100));
            T(Features.PartPulls, Reward.Cur(Currencies.PartTokens, 20));
            T(Features.Parts, Reward.Cur(ProgressionCurrencies.PartAwakenCores, 1));
            T(Features.AlienPulls, Reward.Cur(Currencies.AlienTokens, 15));
            T(Features.Heroes, Reward.Cur(Currencies.HeroTickets, 5));
            // the very end: a random Mythic part (owner 2026-12-04), on top of the Diamonds and tokens
            T(Features.Parts, new Reward(RewardKinds.Part, RewardWildcard.Any, 1, (int)Rarity.Mythic), Dia(1000), Reward.Cur(Currencies.PartTokens, 20));
            // the last tile: every Week 1 quest done
            long all = 0;
            foreach (var q in Quests.Values) if (q.Kind == QuestKind.NewPlayer) all += q.Points;
            PointChests[PointChests.Count - 1].Points = all;
        }
    }
}
