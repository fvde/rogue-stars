using System;
using System.Collections.Generic;
using System.Linq;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Sim
{
    public sealed partial class SimPlayer
    {
        // ---- runs ---------------------------------------------------------------------------------------------

        private static string Key(string levelId, RunMode mode) => mode + ":" + levelId;

        /// <summary>Global main level n (1-based) of the endless campaign.</summary>
        private LevelDef MainLevel(int n) => C.MainLevel(n);

        private int MainMax => (int)S.Counter(Requirements.MainLevelCounter);

        /// <summary>First main level not yet Overcharged-cleared (cached scan start; Overcharged clears go in order).</summary>
        private int _ocFrontier = 1;

        /// <summary>Frontier attempts: after a loss, retry once power grew a little, or the next day (two tries per day at most).</summary>
        private bool ShouldTry(string key)
        {
            if (!_failPower.TryGetValue(key, out var fp)) return true;
            if (_power >= fp * 1.01) return true;
            if (_failDay.GetValueOrDefault(key) < DayIndex) return true;
            return _failCount.GetValueOrDefault(key) < 2;
        }

        private readonly Dictionary<string, int> _failDay = new();

        private int _staminaDay = -1;
        private long _staminaToday, _darkStaminaToday;

        private double WinEstimate(string key) => _winEma.TryGetValue(key, out var p) ? p : 0.85;

        private double FarmValue(LevelDef l, RunMode mode)
        {
            var portal = C.Portal(l.PortalId);
            double mult = l.RewardMultiplier * (mode == RunMode.Overcharged ? portal.OverchargedRewardMultiplier : 1);
            double v = 0;
            foreach (var r in l.CompletionRewards) if (r.Kind == RewardKinds.Currency && r.Id != Currencies.Diamonds) v += r.Amount;
            v *= 1 + 0.35 * l.CompletionLootRolls; // loot rolls scale with the portal's loot table
            return v * mult * WinEstimate(Key(l.Id, mode)) / RunSystem.EntryCost(C, l.Id, mode).Amount;
        }

        /// <summary>
        /// Next run: Dark Side Data farming while the laboratory waits for Data (capped share of the day's stamina), then the
        /// frontier (normal, then Dark Side, then Overcharged) when promising, else the best farm level.
        /// </summary>
        private (string level, RunMode mode) ChooseRun(HashSet<string> failedThisSession)
        {
            // Data for the laboratory first: farm the best cleared Dark Side level while research waits for Data, with at most
            // DarkFarmShare of the day's run stamina (a player splits stamina between frontier pushes and lab Data).
            if (LabDataShort && Unlocked(Features.DarkSide) && _darkStaminaToday + 10 <= Time.DarkFarmShare * (_staminaToday + 10))
            {
                // Best cleared Dark Side level (the endless sequence is cleared in order; look back a few levels from the best).
                string bestDark = null;
                int darkMax = (int)S.Counter(RunSystem.DarkSideMaxCounter);
                for (int i = Math.Max(1, darkMax - 12); i <= darkMax; i++)
                {
                    string id = C.DarkSideLevel(i).Id;
                    if (!RunSystem.Progress(S, C, id).Cleared) break;
                    if (WinEstimate(Key(id, RunMode.DarkSide)) >= 0.7 && !failedThisSession.Contains(Key(id, RunMode.DarkSide))) bestDark = id;
                }
                if (bestDark != null) return (bestDark, RunMode.DarkSide);
            }
            int max = MainMax;
            {
                var next = MainLevel(max + 1); // the campaign never ends
                string k = Key(next.Id, RunMode.Normal);
                if (!failedThisSession.Contains(k) && ShouldTry(k) && RunSystem.IsLevelUnlocked(S, C, next.Id, RunMode.Normal)) return (next.Id, RunMode.Normal);
            }
            if (Unlocked(Features.DarkSide))
            {
                string id = C.DarkSideLevel((int)S.Counter(RunSystem.DarkSideMaxCounter) + 1).Id; // Dark Side frontier (endless)
                string k = Key(id, RunMode.DarkSide);
                if (!failedThisSession.Contains(k) && ShouldTry(k) && RunSystem.IsLevelUnlocked(S, C, id, RunMode.DarkSide)) return (id, RunMode.DarkSide);
            }
            bool oc = Unlocked(Features.Overcharged);
            if (oc)
                for (int n = Math.Max(1, _ocFrontier); n <= max; n++)
                {
                    var l = MainLevel(n);
                    if (!RunSystem.Progress(S, C, l.Id).Cleared) break;
                    if (RunSystem.Progress(S, C, l.Id).OverchargedCleared) { _ocFrontier = n + 1; continue; }
                    string k = Key(l.Id, RunMode.Overcharged);
                    if (!failedThisSession.Contains(k) && ShouldTry(k) && RunSystem.IsLevelUnlocked(S, C, l.Id, RunMode.Overcharged)) return (l.Id, RunMode.Overcharged);
                    break;
                }
            // Farm: the best expected value per stamina among cleared levels (recent win-rate weighted).
            (string, RunMode) best = (MainLevel(1).Id, RunMode.Normal);
            double bestV = -1;
            for (int i = Math.Max(0, max - 12); i < max; i++)
            {
                var l = MainLevel(i + 1);
                double v = FarmValue(l, RunMode.Normal);
                if (WinEstimate(Key(l.Id, RunMode.Normal)) >= 0.7 && v > bestV) { bestV = v; best = (l.Id, RunMode.Normal); }
                if (oc && RunSystem.Progress(S, C, l.Id).OverchargedCleared)
                {
                    double vo = FarmValue(l, RunMode.Overcharged);
                    if (WinEstimate(Key(l.Id, RunMode.Overcharged)) >= 0.7 && vo > bestV) { bestV = vo; best = (l.Id, RunMode.Overcharged); }
                }
            }
            return best;
        }

        private bool EnsureStamina(long cost)
        {
            if (Bal(Currencies.Stamina) >= cost) return true;
            if (_minutesLeft < 8) return false;
            var info = EconomySystem.GetStaminaRefillInfo(S, C, Now);
            if (info.FreeRefillsLeft > 0 && Ok(new BuyStamina { Method = StaminaRefillMethod.DailyFree })) return Bal(Currencies.Stamina) >= cost;
            if (WillWatchAd(C.EconomyConfig.StaminaRefill.AdPlacementId) && Ok(new BuyStamina { Method = StaminaRefillMethod.Ad, AdToken = AdToken }))
            {
                UseTime(AdCost);
                return Bal(Currencies.Stamina) >= cost;
            }
            int boughtToday = C.EconomyConfig.StaminaRefill.DiamondPrices.Count - info.DiamondRefillsLeft;
            if (boughtToday < Spend.DiamondRefillsPerDay && info.NextDiamondPrice > 0 && Spendable(info.NextDiamondPrice)
                && Ok(new BuyStamina { Method = StaminaRefillMethod.Diamonds }))
                return Bal(Currencies.Stamina) >= cost;
            return false;
        }

        /// <summary>
        /// A Quick Patrol with stamina left over after the session's runs, while the day's stamina quest still asks for more
        /// (once Patrol unlocks it asks for 60, owner 2026-12-04: about one Quick Patrol on top of an active day's runs), or while a
        /// Week 1 quest asks for Quick Patrols.
        /// </summary>
        private void QuickPatrolForQuest()
        {
            if (_staminaDay != DayIndex) { _staminaDay = DayIndex; _staminaToday = 0; _darkStaminaToday = 0; }
            var info = PatrolSystem.Info(S, C, Now);
            if (!info.Unlocked || info.QuickLeft <= 0 || _staminaToday >= C.Quests["d_stamina_patrol"].Target || Bal(Currencies.Stamina) < info.QuickStamina) return;
            if (Ok(new QuickPatrol())) _staminaToday += info.QuickStamina;
        }

        private void Runs()
        {
            if (_staminaDay != DayIndex) { _staminaDay = DayIndex; _staminaToday = 0; _darkStaminaToday = 0; }
            var failed = new HashSet<string>();
            int guard = 0;
            while (_minutesLeft >= 2.5 && guard++ < 60)
            {
                var (levelId, mode) = ChooseRun(failed);
                long cost = RunSystem.EntryCost(C, levelId, mode).Amount;
                if (!EnsureStamina(cost))
                {
                    // Not enough for the frontier/Dark Side: fall back to the cheapest farm level if possible.
                    if (mode == RunMode.Normal) break;
                    failed.Add(Key(levelId, mode));
                    continue;
                }
                var sum = PlayRun(levelId, mode, out double minutes);
                if (sum == null) { failed.Add(Key(levelId, mode)); continue; }
                _staminaToday += cost;
                if (mode == RunMode.DarkSide) _darkStaminaToday += cost;
                UseTime(minutes);
                MinutesInRuns += minutes;
                RunsPlayed++;
                string k = Key(levelId, mode);
                _winEma[k] = WinEstimate(k) * 0.7 + (sum.Won ? 0.3 : 0);
                bool frontier = mode == RunMode.Normal && levelId == MainLevel(MainMax + (sum.Won ? 0 : 1)).Id;
                if (Spend.HoardsUntilStuck && _pendingRetry != null && levelId == _pendingRetry.LevelId && mode == RunMode.Normal)
                {
                    _pendingRetry.RetryWon = sum.Won; _pendingRetry.RetryDay = DayIndex + 1; _pendingRetry = null;
                }
                if (sum.Won)
                {
                    RunsWon++;
                    _failPower.Remove(k); _failCount.Remove(k);
                    if (WillWatchAd(RunSystem.DoubleRewardsAdPlacement) && Ok(new RunDoubleRewards { AdToken = AdToken })) UseTime(AdCost);
                }
                else
                {
                    failed.Add(k);
                    if (_failPower.TryGetValue(k, out var fp) && _power < fp * 1.01 && _failDay.GetValueOrDefault(k) == DayIndex) _failCount[k] = _failCount.GetValueOrDefault(k) + 1;
                    else { _failPower[k] = _power; _failCount[k] = 1; _failDay[k] = DayIndex; }
                    // "spend only when stuck": a lost frontier level triggers the one spend pass, then a retry
                    if (Spend.HoardsUntilStuck && frontier && StuckSpend(levelId, MainMax + 1)) { failed.Remove(k); _failPower.Remove(k); _failCount.Remove(k); }
                }
                if (RunsPlayed % 3 == 0) { UpgradeAll(); RefreshPower(); }
            }
        }

        /// <summary>
        /// The bot's way at a split (owner 2026-12-05: "simulated play should pick randomly or intelligently. Skipping content is
        /// a valid choice, which leads to being weaker and with less loot ... Longer route is the safe strategy"): a shortcut
        /// (a way at least five tiles shorter to where the ways meet again) a third of the time, the longer way otherwise; ways
        /// of about one length at random.
        /// </summary>
        private int PickBranch(ActiveRun a)
        {
            var routes = new List<List<int>>();
            foreach (int first in a.BranchOptions)
            {
                var route = new List<int>();
                int at = first;
                for (int k = 0; k < 120 && at >= 0 && at < a.Tiles.Count; k++)
                {
                    route.Add(at);
                    var next = a.Tiles[at].Next;
                    if (next.Count == 0) break;
                    at = next[0];
                }
                routes.Add(route);
            }
            // the length of each way to the first tile the other ways reach too
            int Length(int i)
            {
                for (int k = 0; k < routes[i].Count; k++)
                    for (int j = 0; j < routes.Count; j++)
                        if (j != i && routes[j].Contains(routes[i][k])) return k;
                return routes[i].Count;
            }
            var lens = new List<int>();
            for (int i = 0; i < routes.Count; i++) lens.Add(Length(i));
            int shortest = 0, longest = 0;
            for (int i = 1; i < lens.Count; i++) { if (lens[i] < lens[shortest]) shortest = i; if (lens[i] > lens[longest]) longest = i; }
            if (lens[longest] - lens[shortest] >= 5) return _bot.NextDouble() < 1 / 3.0 ? shortest : longest;
            return _bot.Range(0, a.BranchOptions.Count);
        }

        /// <summary>Plays a run with RunAutoStep (auto mode), with the bot's revive, invasion and Loop choices. Returns null if it could not start.</summary>
        private RunSummary PlayRun(string levelId, RunMode mode, out double minutes)
        {
            minutes = 0;
            var r = Exec(new RunStart { LevelId = levelId, Mode = mode });
            if (!r.Ok) return null;
            int rolls = 0, drafts = 0, battles = 0, levelUps = 0, minigames = 0, battleRounds = 0, novas = 0;
            long dealt = 0, taken = 0;
            string signature = S.Run.Active?.SignatureId;
            bool bossReached = false;
            int dice = S.Run.Active?.Dice ?? 1, lootSeen = 0;
            long coinsSeen = 0, coinsNow = 0, coinsEarned = 0, coinsSpent = 0; // starting coins (boons) count as earned
            int outcomeSeq = S.Run.Active?.OutcomeSeq ?? 0;
            var tally = new RunTimeTally();
            int skillsGained = 0, draftPicks = 0, mythicPicks = 0, shopSkills = 0, shopPerks = 0, shopHeals = 0, skillLevels = 0, minibosses = 0;
            bool mythicOpen = false;
            var mythicOffered = new List<string>(); var mythicTaken = new List<string>();
            long wormDmg = 0, kickDmg = 0, mountDmg = 0;
            // hero and mount kits: what the run fought with (id and star / kit step)
            string heroTag = S.Run.Active?.Loadout?.HeroId, mountTag = S.Run.Active?.Loadout?.MountId;
            if (heroTag != null && HeroSystem.Get(S, heroTag) is HeroEntry he) heroTag += " " + he.Stars + "★";
            if (mountTag != null && MountSystem.Get(S, mountTag) is MountEntry me) mountTag += " " + (me.Stars + "★");
            var alienDmg = new Dictionary<string, long>();
            void Tally(CommandResult res)
            {
                // sidekick damage share (aliens pass): the step's last battle, by fighter role / alien species
                if (res.Payload is BattleResult br && res.Events.Any(e => e.Type == "run_battle"))
                    foreach (var f in br.Fighters)
                    {
                        if (f.Side != BattleSide.Player) continue;
                        if (f.Role == CombatRole.Worm) wormDmg += f.DamageDealt;
                        else if (f.Role == CombatRole.Mount) mountDmg += f.DamageDealt;
                        else if (f.Role == CombatRole.Alien) { kickDmg += f.DamageDealt; alienDmg[f.Id] = (alienDmg.TryGetValue(f.Id, out var v0) ? v0 : 0) + f.DamageDealt; }
                        else if (f.Role == CombatRole.Summon) { kickDmg += f.DamageDealt; alienDmg["(drones)"] = (alienDmg.TryGetValue("(drones)", out var v1) ? v1 : 0) + f.DamageDealt; }
                    }
                foreach (var ev in res.Events)
                    switch (ev.Type)
                    {
                        case "run_roll": rolls++; tally.Rolls++; tally.Steps += int.Parse(ev.Args[0]); break;
                        case "run_draft": drafts++; tally.Drafts++; mythicOpen = false; break;
                        case "run_mythic_draft":
                            tally.MythicDrafts++; mythicOpen = true;
                            if (ev.Args.Count > 0) mythicOffered.AddRange(ev.Args[0].Split(',', StringSplitOptions.RemoveEmptyEntries));
                            break;
                        case "run_draft_pick":
                            if (mythicOpen) { mythicPicks++; if (ev.Args.Count > 0) mythicTaken.Add(ev.Args[0]); } else draftPicks++;
                            mythicOpen = false;
                            break;
                        case "run_event": tally.Events++; break;
                        case "run_shop": tally.ShopVisits++; break;
                        case "run_shop_buy":
                            tally.ShopBuys++;
                            if (ev.Args.Count > 1 && ev.Args[1] == "Skill") shopSkills++;
                            else if (ev.Args.Count > 1 && ev.Args[1] == "Stat") shopPerks++;
                            else shopHeals++;
                            break;
                        case "run_skill_gained": skillsGained++; break;
                        case "run_skill_level": skillLevels++; break;
                        case "run_battle":
                            battles++; tally.Battles++;
                            if (ev.Args.Count > 3) tally.BattleLogEntries += int.Parse(ev.Args[3]);
                            battleRounds += int.Parse(ev.Args[2]);
                            if (ev.Args.Count > 6) { dealt += long.Parse(ev.Args[4]); taken += long.Parse(ev.Args[5]); novas += int.Parse(ev.Args[6]); }
                            if ((ev.Args[0] == "miniboss" || ev.Args[0] == "ambush") && ev.Args[1] == "Player") minibosses++;
                            break;
                        case "run_level_up": levelUps++; break;
                        case "run_boss_fight": bossReached = true; break;
                        case "run_minigame_start": minigames++; break;
                        case "run_revived": tally.Revives++; break;
                    }
                var act = S.Run.Active;
                if (act != null)
                {
                    lootSeen = act.PendingLoot.Count; coinsSeen = Math.Max(coinsSeen, act.Coins);
                    if (act.Coins > coinsNow) coinsEarned += act.Coins - coinsNow; else coinsSpent += coinsNow - act.Coins;
                    coinsNow = act.Coins;
                    if (act.OutcomeSeq != outcomeSeq)
                    {
                        outcomeSeq = act.OutcomeSeq;
                        tally.Outcomes++;
                        if (act.LastOutcome != null && act.LastOutcome.Chance) tally.ChanceOutcomes++;
                    }
                }
            }
            Tally(r);
            for (int i = 0; i < 3000 && S.Run.Active != null; i++)
            {
                var a = S.Run.Active;
                CommandResult step;
                if (a.Phase == RunPhase.ChooseBranch) tally.Branches++;
                if (a.Phase == RunPhase.InvasionChoice)
                {
                    tally.ModeChoices++;
                    step = Exec(new RunInvasionFlee()); // the bot keeps its score
                }
                else if (a.Phase == RunPhase.LoopChoice)
                {
                    tally.ModeChoices++;
                    // the Loop's push policy (design §2.4): push while the worm won the last boss with LoopPushHpPct HP left
                    bool healthy = a.WormMaxHp > 0 && a.WormHp / a.WormMaxHp * 100 >= LoopPushHpPct;
                    step = Exec(healthy && RunSystem.LoopCanPush(C, a) ? new RunLoopPush() : new RunLoopReturn());
                }
                else if (a.Phase == RunPhase.Defeated && !a.ReviveUsed && a.PendingLoot.Count > 0 && WillWatchAd(RunSystem.ReviveAdPlacement))
                {
                    step = Exec(new RunRevive { Method = ReviveMethod.Ad, AdToken = AdToken });
                    if (step.Ok) UseTime(AdCost);
                }
                else if (a.Phase == RunPhase.Defeated && !a.ReviveUsed && Spend.MonthlyBudgetCents > 0 && Spendable(C.RunTuning.ReviveDiamondCost))
                    step = Exec(new RunRevive { Method = ReviveMethod.Diamonds });
                else if (a.Phase == RunPhase.ChooseBranch && a.BranchOptions.Count > 1) step = Exec(new RunChooseBranch { Index = PickBranch(a) });
                else if (a.Phase == RunPhase.Minigame) step = PlayMinigame();
                else if (a.Phase == RunPhase.Quest) step = PlayQuest();
                else if (a.Phase == RunPhase.Shop && QuestCoinsToKeep(a) > 0 && ShopBuyWouldSpendReserve(a)) step = Exec(new RunShopLeave());
                else step = Exec(new RunAutoStep { Farming = true, FarmShops = true });
                if (!step.Ok) step = Exec(new RunAutoStep { Farming = true, FarmShops = true });
                if (!step.Ok) { Exec(new RunAbandon()); break; }
                Tally(step);
            }
            // Session time: the run model in auto mode (the player decides at pauses) at the player's battle speed (×2 free,
            // ×3 with the monthly pass), see RunClock.
            int speed = ShopSystem.HasBattleSpeed3(S, C, Now) ? 3 : 2;
            minutes = RunClock.Minutes(tally, RunPlayStyle.Auto, speed);
            minutes += minigames * MinigameSec / 60.0; // GAME tiles are played by the player
            var level = C.RunLevel(levelId);
            if (KeepRunLog && S.Run.LastSummary != null)
                RunLog.Add(new RunRecord
                {
                    Day = DayIndex + 1, Level = level?.Number ?? 0, Mode = mode, Dice = dice, Rolls = rolls, Drafts = drafts, LevelUps = levelUps,
                    Battles = battles, Minigames = minigames, Won = S.Run.LastSummary.Won, BossReached = bossReached, TileLoot = lootSeen, PeakCoins = coinsSeen,
                    LootOffers = S.Run.LastSummary.AccountLootOffers, XpTotal = S.Run.LastSummary.XpTotal, LoopBosses = S.Run.LastSummary.LoopBosses,
                    Minutes = minutes, Granted = new List<Reward>(S.Run.LastSummary.Granted), Tally = tally,
                    CoinsEarned = coinsEarned, CoinsSpent = coinsSpent, SkillsGained = skillsGained, SkillLevels = skillLevels, DraftPicks = draftPicks,
                    MythicPicks = mythicPicks, MythicOffered = mythicOffered, MythicTaken = mythicTaken, ShopSkills = shopSkills, ShopPerks = shopPerks, ShopHeals = shopHeals, Minibosses = minibosses,
                    Signature = signature, DamageDealt = dealt, DamageTaken = taken, BattleRounds = battleRounds, Supernovas = novas,
                    WormDamage = wormDmg, SidekickDamage = kickDmg, AlienDamage = alienDmg, MountDamage = mountDmg, Hero = heroTag, Mount = mountTag,
                });
            return S.Run.LastSummary;
        }

        /// <summary>The Loop's push policy: push deeper while the worm has at least this much HP left after the boss (design §2.4).</summary>
        public double LoopPushHpPct = 50;

        /// <summary>The Loop: one run per Loop Key while there is time (keys come from the last daily and weekly chests).</summary>
        private void Loop()
        {
            if (!Unlocked(Features.Loop)) return;
            while (Bal(Currencies.LoopKeys) >= 1 && _minutesLeft >= 10)
            {
                var sum = PlayRun(RunSystem.LoopLevelId(S, C), RunMode.Loop, out double minutes);
                if (sum == null) break;
                UseTime(minutes);
                MinutesInRuns += minutes;
            }
        }

        // ---- arena (snapshot ladder) & invasions ----------------------------------------------------------------

        private long _arenaFightsAtDayStart = -1;
        private int _arenaDay = -1;

        /// <summary>
        /// Arena opponents are a snapshot ladder: the player's own current loadout, scaled by a league factor (higher
        /// leagues field stronger players) and noise. The fight itself is BattleSimulator.PlayerVsSnapshot like on the server.
        /// </summary>
        private void Arena(int fightsWanted)
        {
            if (!Unlocked(Features.Arena)) return;
            ArenaWeekEnd();
            if (_arenaDay != DayIndex) { _arenaDay = DayIndex; _arenaFightsAtDayStart = S.Counter("arena_fights"); }
            while (S.Counter("arena_fights") - _arenaFightsAtDayStart < fightsWanted && Bal(Currencies.ArenaTickets) >= C.Arena.TicketsPerFight
                   && _minutesLeft >= Timing.ArenaFight)
            {
                if (!Ok(new ArenaStartFight { OpponentId = "ladder" })) return;
                var me = E.BuildLoadout(S, Now);
                var opp = E.BuildLoadout(S, Now);
                double f = 0.86 + 0.055 * S.Arena.League + (_bot.NextDouble() - 0.5) * 0.3;
                double pct = (f - 1) * 100;
                foreach (var st in new[] { StatId.Hp, StatId.Atk, StatId.Def })
                {
                    opp.WormStats.Add(new StatMod(st, 0, pct));
                    opp.MountStats.Add(new StatMod(st, 0, pct));
                    foreach (var a in opp.Aliens) a.Stats.Add(new StatMod(st, 0, pct));
                }
                var result = BattleSimulator.PlayerVsSnapshot(C, me, opp, Rng.FromSeed(Seed * 31 + S.Counter("arena_fights")));
                long oppPoints = S.Arena.Points + (long)((_bot.NextDouble() - 0.5) * 120);
                Exec(new ArenaFightResult { Won = result.PlayerWon(), OpponentPoints = Math.Max(0, oppPoints) });
                UseTime(Timing.ArenaFight);
            }
        }

        /// <summary>Weekly league close (server job): rank from points against a 150-player group N(StartPoints, 120).</summary>
        private void ArenaWeekEnd()
        {
            var a = S.Arena;
            long week = GameClock.WeekIndex(C, Now);
            if (a.Week < 0 || a.Week == week || a.WeekWins + a.WeekLosses == 0) return;
            double z = (a.Points - C.Arena.StartPoints) / 120.0;
            double above = 1 - Phi(z);
            int rank = Math.Clamp(1 + (int)Math.Floor(149 * above), 1, 150);
            Exec(new ArenaWeekEnd { Rank = rank, GroupSize = 150 });
        }

        private static double Phi(double z) => 0.5 * (1 + Erf(z / Math.Sqrt(2)));

        private static double Erf(double x)
        {
            double t = 1 / (1 + 0.3275911 * Math.Abs(x));
            double y = 1 - (((((1.061405429 * t - 1.453152027) * t) + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-x * x);
            return x >= 0 ? y : -y;
        }

        private readonly Dictionary<string, (string invasionId, long endMs, long score, int attempts)> _invasions = new();

        /// <summary>
        /// Invasion attempts during active invasions: InvasionStartAttempt, then the server's battle
        /// (BattleSimulator.PlayerVsBoss against the invader scaled to the player's frontier threat, HP pool) and
        /// InvasionRecordDamage. Outcomes are applied after the occurrence ends (see ResolveInvasionOutcomes).
        /// </summary>
        private void Invasions()
        {
            if (!Unlocked(Features.Invasions)) return;
            foreach (var ev in LiveOpsSystem.ActiveEvents(S, C, Now).Where(x => x.Kind == LiveOpsKind.Invasion))
            {
                if (ev.EndMs > InvasionsEndingBefore) continue;
                while (Bal(Currencies.InvasionAttempts) >= 1 && _minutesLeft >= Timing.InvasionAttempt)
                {
                    if (!Ok(new InvasionStartAttempt { OccurrenceId = ev.OccurrenceId })) break;
                    var def = C.Invasion(ev.RefId);
                    int frontier = Math.Max(0, MainMax - 1);
                    double scale = C.ThreatMultiplier(MainLevel(frontier + 1).Threat) * 2.5;
                    var boss = BattleSimulator.BuildEnemy(C, def.BossId, scale);
                    boss.StartHp = 1e15;
                    var res = BattleSimulator.PlayerVsBoss(C, E.BuildLoadout(S, Now), boss, Rng.FromSeed(Seed * 131 + S.Counter("invasion_battles")));
                    var sc = Exec(new InvasionRecordDamage { OccurrenceId = ev.OccurrenceId, Damage = res.PlayerDamageDealt });
                    long score = sc.Ok && sc.Payload is long l ? l : 0;
                    _invasions.TryGetValue(ev.OccurrenceId, out var prev);
                    _invasions[ev.OccurrenceId] = (ev.RefId, ev.EndMs, prev.score + score, prev.attempts + 1);
                    UseTime(Timing.InvasionAttempt);
                }
            }
        }

        /// <summary>
        /// Group outcome (server): 19 other group members with attempts 0..6 and per-attempt scores log-normally spread
        /// around the player's own; repelled when the group used at least 40 attempts.
        /// </summary>
        private void ResolveInvasionOutcomes()
        {
            foreach (var kv in _invasions.Where(x => x.Value.endMs <= Now).OrderBy(x => x.Key, StringComparer.Ordinal).ToList())
            {
                var (inv, _, score, attempts) = kv.Value;
                double perAttempt = attempts > 0 ? (double)score / attempts : 0;
                int totalAttempts = attempts, rank = 1;
                for (int i = 0; i < 19; i++)
                {
                    int at = _bot.Range(0, 7);
                    double f = Math.Exp((_bot.NextDouble() + _bot.NextDouble() + _bot.NextDouble() - 1.5) * 0.9);
                    totalAttempts += at;
                    if (at * perAttempt * f > score) rank++;
                }
                Exec(new LiveOpsApplyOutcome { InvasionId = inv, OccurrenceId = kv.Key, Repelled = totalAttempts >= 40, ContributionRank = attempts > 0 ? rank : 0 });
                _invasions.Remove(kv.Key);
            }
        }
    }
}
