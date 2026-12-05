using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using Xunit.Abstractions;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// GDD §3.3: the boss's awakening meter is the run's clock — a run lasts ~23 rolls (21.5–27 on average for every level
/// band, one and two dice; owner 2026-11-27: "runs are too long, shorten required boss rage by 20%", was ~30 rolls / 27–33.5)
/// before skills shift it, with still ~8–12 drafts (the run XP curve is 2 + 1 per level so the shorter run keeps its build);
/// account loot comes from at most a few risky opportunities per run; every event / chest / campfire choice and shop visit
/// has a structured outcome.
/// </summary>
public class RunLengthTests(ITestOutputHelper output)
{
    private const int Seeds = 40;

    /// <summary>Main levels 1, 3, 8 (two dice), 25, 100, 500 and Dark Side 10: early, mid and late.</summary>
    public static IEnumerable<object[]> Levels() => new[]
    {
        new object[] { 1, RunMode.Normal }, new object[] { 3, RunMode.Normal }, new object[] { 8, RunMode.Normal },
        new object[] { 25, RunMode.Normal }, new object[] { 100, RunMode.Normal }, new object[] { 500, RunMode.Normal },
        new object[] { 10, RunMode.DarkSide },
    };

    private static string LevelId(ContentDb c, int n, RunMode mode) => mode == RunMode.DarkSide ? c.DarkSideLevel(n).Id : c.MainLevel(n).Id;

    /// <summary>Plays one run with an unbeatable worm (no deaths: pure board pacing). Risk-taker: always takes option 0 of events.</summary>
    private static RunSummary Play(GameEngine e, string levelId, RunMode mode, long seed, bool riskTaker, out int bossRoll) =>
        Play(e, levelId, mode, seed, riskTaker, out bossRoll, out _);

    private static RunSummary Play(GameEngine e, string levelId, RunMode mode, long seed, bool riskTaker, out int bossRoll, out int drafts)
    {
        drafts = 0;
        var s = TestHelpers.NewPlayer(e, seed);
        s.Flags.Add(Features.DevUnlockAllFlag);
        var start = new RunStart { LevelId = levelId, Mode = mode };
        Assert.True(RunTestKit.Exec(e, ref s, start).Ok || ForceStart(e, ref s, levelId, mode));
        bossRoll = -1;
        for (int i = 0; i < 3000 && s.Run.Active != null; i++)
        {
            var a = s.Run.Active;
            if (a.BossFought && bossRoll < 0) bossRoll = a.Rolls;
            GameCommand cmd = new RunAutoStep { Farming = true };
            if (riskTaker && a.Phase == RunPhase.Event)
            {
                var ev = e.Content.RunEvents[a.EventId];
                if (a.Coins >= ev.Options[0].CoinCost && RunSystem.OptionAvailable(e.Content, a, ev.Options[0]))
                    cmd = new RunChooseEventOption { Index = 0 };
            }
            var res = RunTestKit.Exec(e, ref s, cmd);
            Assert.True(res.Ok);
            drafts += res.Events.Count(ev => ev.Type == "run_draft");
        }
        Assert.Null(s.Run.Active);
        if (bossRoll < 0) bossRoll = s.Run.LastSummary.Rolls;
        return s.Run.LastSummary;
    }

    private static bool ForceStart(GameEngine e, ref GameState s, string levelId, RunMode mode)
    {
        // Levels far ahead: record the previous level as cleared (progression is not under test).
        var c = e.Content;
        var level = c.RunLevel(levelId);
        if (mode == RunMode.DarkSide) s.Run.Levels[c.DarkSideLevel(level.Number - 1).Id] = new LevelProgress { Cleared = true };
        else
        {
            s.Run.Levels[c.MainLevelId(level.Number - 1)] = new LevelProgress { Cleared = true };
            s.Counters[Requirements.MainLevelCounter] = level.Number - 1;
        }
        s.Wallet.Add(Currencies.Stamina, 100);
        return RunTestKit.Exec(e, ref s, new RunStart { LevelId = levelId, Mode = mode }).Ok;
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void RunLength_25To30Rolls_OnShapedBoards_With2To6Drafts(int n, RunMode mode)
    {
        var e = RunTestKit.Engine(new RunTestKit.WormSetup { Hp = 1e12, Atk = 1e10, Def = 1e9, Speed = 1000 });
        string id = LevelId(e.Content, n, mode);
        var rolls = new List<int>();
        var drafts = new List<int>();
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var sum = Play(e, id, mode, seed, false, out int bossRoll, out int picked);
            Assert.True(sum.Won);
            rolls.Add(bossRoll);
            drafts.Add(picked);
            
        }
        double avg = rolls.Average(), avgDrafts = drafts.Average();
        output.WriteLine($"{id} ({e.Content.RunLevel(id).Dice} dice): rolls avg {avg:0.0} min {rolls.Min()} max {rolls.Max()}, drafts avg {avgDrafts:0.0}");
        // owner 2026-12-05: fixed paths and loops both 25–30 rolls (fixed: FixedRolls 25; loops: the boss's bar LoopBossMeter 120);
        // endless boards keep the base pace 100 / 4.5 = 22.2 rolls (GAME tiles stop the worm, relief tiles push the meter back)
        var shape = RunBoard.LevelShape(e.Content, e.Content.RunLevel(id));
        output.WriteLine($"  shape {shape}");
        if (shape == BoardShape.Endless) Assert.InRange(avg, 21.5, 27);
        else Assert.InRange(avg, 25, 30);
        int limit = shape == BoardShape.Fixed ? Math.Max(e.Content.RunLevel(id).MaxRolls, e.Content.RunTuning.FixedMaxRolls) : e.Content.RunLevel(id).MaxRolls; // as RunSystem sets run.MaxRolls
        Assert.True(rolls.Max() <= limit, $"{rolls.Max()} rolls > the limit {limit}");
        // 8 → 7 (owner playtest 2026-12-02): mini-games no longer pay skill rolls (coins only), measured 7.6
        Assert.InRange(avgDrafts, 2, 6); // run XP redesign (owner 2026-12-03): ~3–4 level-ups a run (was ~10)
    }

    [Fact]
    public void SlowerAwakening_MakesRunsLonger_UpToTheRollLimit()
    {
        var c = new ContentDb();
        c.AddSkill(RunTestKit.Skill("b_slow", new SkillTrigger { When = TriggerKind.OnRunStart, Effect = EffectKind.SlowAwakening, Value = 20 }));
        var worm = RunTestKit.Strong();
        worm.Meta.Add("b_slow");
        var slow = RunTestKit.Engine(worm, c);
        var normal = RunTestKit.Engine(RunTestKit.Strong(), c);
        double a = 0, b = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            Play(normal, "main_1", RunMode.Normal, seed, false, out int r1);
            Play(slow, "main_1", RunMode.Normal, seed, false, out int r2);
            a += r1; b += r2;
        }
        output.WriteLine($"rolls: normal {a / 20:0.0}, 20% slower awakening {b / 20:0.0}");
        Assert.True(b / 20 >= a / 20 + 4, "a 20% slower meter adds ~5 rolls"); // measured 23.3 → 28.6
    }

    [Fact]
    public void Boss_ComesWhenTheMeterIsFull_AfterTheMove()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = s.Run.Active!;
        RunTestKit.LineBoard(run, Enumerable.Repeat("empty", 20).ToArray());
        double per = RunSystem.AwakeningPerRoll(e.Content, run);
        Assert.Equal(e.Content.RunBosses[run.BossId].AwakenPerRoll, per, 6);
        Assert.Equal((int)Math.Ceiling(100 / per), RunSystem.BossRollEstimate(e.Content, run)); // HUD "Roll 0/23"
        run.Awakening = 100 - per / 2;
        run.MinibossesSpawned = e.Content.RunTuning.MinibossAtMeter.Count; // the clock's minibosses already came
        Assert.Equal(1, RunSystem.BossRollEstimate(e.Content, run));
        var r = RunTestKit.Exec(e, ref s, new RunRoll());
        Assert.True(r.Ok);
        Assert.Equal(RunPhase.Encounter, s.Run.Active!.Phase);                           // the arena opened after the move
        r = RunTestKit.Exec(e, ref s, new RunAutoStep());                                // auto walks in
        Assert.Contains(r.Events, ev => ev.Type == "run_boss_fight");
        Assert.Null(s.Run.Active);                                                       // strong worm beat it
        Assert.True(s.Run.LastSummary.Won);
        Assert.Equal(1, s.Run.LastSummary.Rolls);
    }

    [Fact]
    public void Boss_ComesAtTheRollLimit_EvenWithAStalledMeter()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = s.Run.Active!;
        RunTestKit.LineBoard(run, Enumerable.Repeat("empty", 20).ToArray());
        run.AwakeningReductionPct = 90;
        run.Rolls = run.MaxRolls - 1;
        Assert.Equal(run.MaxRolls, RunSystem.BossRollEstimate(e.Content, run));
        var r = RunTestKit.Exec(e, ref s, new RunRoll());
        Assert.Contains(r.Events, ev => ev.Type == "run_encounter" && ev.Args[0] == "boss");
        r = RunTestKit.Exec(e, ref s, new RunEncounter());
        Assert.Contains(r.Events, ev => ev.Type == "run_boss_fight");
    }

    [Fact]
    public void AccountLootOpportunities_AreRare_AtMostThreePerRun()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var c = e.Content;
        int max = 0, runs = 0, offers = 0, drops = 0;
        foreach (var n in new[] { 1, 8, 25, 100 })
            for (int seed = 1; seed <= 50; seed++) // 50 (was 25): the mean is ~0.8, 25 seeds per level swung ±0.1 around the bound
            {
                var sum = Play(e, c.MainLevel(n).Id, RunMode.Normal, seed, true, out _);
                runs++; offers += sum.AccountLootOffers; drops += sum.AccountLootDrops;
                max = Math.Max(max, sum.AccountLootOffers);
            }
        output.WriteLine($"account-loot opportunities per run: avg {(double)offers / runs:0.00}, max {max}; items found by a risk-taker: avg {(double)drops / runs:0.00}");
        Assert.True(max <= c.RunTuning.MaxAccountLootOffersPerRun);
        // 0.6 (was 0.75): the biomes pass's 13 new shared events carry no chest, so a bigger pool dilutes the loot events
        // (≈0.67 per run; biome chests make up part of it). Raising Treasure Pod weight is the lever if ~0.8 should hold.
        Assert.InRange((double)offers / runs, 0.6, 3);
        Assert.InRange((double)drops / runs, 0.5, 6);
        // Ordinary tiles never pay account loot: no pool tile is a Loot tile.
        foreach (var pool in c.TilePools.Values)
            foreach (var w in pool)
                Assert.NotEqual(TileCategory.Loot, c.BoardTiles[w.Id].Category);
        // Every account-loot event spells out its risk: a fight, a heavy loss or a lasting effect.
        foreach (var ev in c.RunEvents.Values.Where(x => x.GrantsAccountLoot()))
            foreach (var o in ev.Options.Where(o => o.Outcomes.Any(oc => oc.Effects.Any(fx => fx.Kind is RunEffectKind.Loot or RunEffectKind.PendingReward))))
            {
                // "1 reward chest", "a Schematic (reward chest …)", biome chests "Ore chest (paid on clear, +Danger)"
                Assert.Contains("chest", o.RiskText);
                // biomes pass: a coin price (Data Broker, Black Market) and "nearby enemies grow stronger" count as the price too
                bool risky = o.CoinCost > 0 || o.Outcomes.Any(oc => oc.Effects.Any(fx => fx.Kind is RunEffectKind.Battle or RunEffectKind.AwakenRatePct or RunEffectKind.Meter
                    or RunEffectKind.DamagePct or RunEffectKind.BossStatPct || fx.Kind == RunEffectKind.StatPercent && fx.Value < 0
                    || fx.Kind == RunEffectKind.StrengthenEnemies && fx.Value > 0));
                Assert.True(risky, ev.Id + ": " + o.Text + " has no risk");
            }
    }

    [Fact]
    public void LootCap_ChestsAheadBecomeSupplyCaches()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = s.Run.Active!;
        RunTestKit.LineBoard(run, Enumerable.Repeat("treasure", 20).ToArray());
        // the third opportunity: the chest opens, every chest ahead turns into a supply cache (no chest that does nothing)
        run.AccountLootOffers = e.Content.RunTuning.MaxAccountLootOffersPerRun - 1;
        var r = RunTestKit.Exec(e, ref s, new RunRoll());
        Assert.True(r.Ok);
        run = s.Run.Active!;
        Assert.Equal(RunPhase.Event, run.Phase);
        Assert.Equal("treasure_pod", run.EventId);
        Assert.DoesNotContain(run.Tiles.Where(t => t.Id > run.Position), t => t.TileId == "treasure");
        Assert.Contains(run.Tiles.Where(t => t.Id > run.Position), t => t.TileId == "loot");
    }

    [Fact]
    public void EventChoice_HasAStructuredOutcome_WithChance()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        int lucky = 0, unlucky = 0;
        for (int seed = 1; seed <= 30; seed++)
        {
            var s = RunTestKit.StartRun(e, seed: seed);
            var run = s.Run.Active!;
            RunTestKit.LineBoard(run, Enumerable.Repeat("empty", 30).ToArray());
            run.Phase = RunPhase.Event; run.EventId = "abandoned_cache"; run.EventTile = 1;
            int seq = run.OutcomeSeq;
            Assert.True(RunTestKit.Exec(e, ref s, new RunChooseEventOption { Index = 0 }).Ok);
            var o = s.Run.Active!.LastOutcome;
            Assert.Equal(seq + 1, s.Run.Active.OutcomeSeq);
            Assert.Equal("event", o.Source);
            Assert.Equal("Abandoned Cache", o.Title);
            Assert.Equal("Search it", o.Choice);
            Assert.True(o.Chance);
            Assert.Equal(60, o.SuccessChancePct, 6);
            if (o.Success)
            {
                lucky++;
                var loot = o.Lines.Where(l => l.Kind == OutcomeKind.AccountLoot).ToList();
                Assert.All(loot, l => Assert.NotNull(l.Reward));
                Assert.Equal(loot.Count, loot.Select(l => l.Id).Distinct().Count()); // one line per resource
                Assert.NotEmpty(loot);                                               // the chest: a loot roll, resources or tokens
                Assert.Contains(o.Lines, l => l.Kind == OutcomeKind.Danger && l.Amount == 1);
                Assert.DoesNotContain(o.Lines, l => !l.Good && l.Kind != OutcomeKind.Danger); // biomes pass: one gain, no price on the lucky outcome
            }
            else
            {
                unlucky++;
                Assert.Contains(o.Lines, l => l.Kind == OutcomeKind.Hp && l.Amount < 0 && !l.Good);
                Assert.DoesNotContain(o.Lines, l => l.Kind == OutcomeKind.Stat); // one price: the HP loss only
            }
        }
        Assert.True(lucky > 0 && unlucky > 0);
    }

    [Fact]
    public void GuardedCache_And_Campfire_ReportWhatWasGranted_Shop_HasNoSummary()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        var run = s.Run.Active!;
        RunTestKit.LineBoard(run, Enumerable.Repeat("empty", 30).ToArray());

        run.Phase = RunPhase.Event; run.EventId = "treasure_pod"; run.EventTile = 1;
        Assert.True(RunTestKit.Exec(e, ref s, new RunChooseEventOption { Index = 0 }).Ok);
        var o = s.Run.Active!.LastOutcome;
        Assert.False(o.Chance);
        Assert.Contains(o.Lines, l => l.Kind == OutcomeKind.Battle && l.Id == "won");
        var podLoot = o.Lines.Where(l => l.Kind == OutcomeKind.AccountLoot).ToList(); // 2 chests, merged per resource
        Assert.NotEmpty(podLoot); // each chest: a loot roll, two resource rolls or pull tokens (owner 2026-12-04)
        Assert.Equal(podLoot.Count, podLoot.Select(l => l.Id + l.Reward!.Kind).Distinct().Count());

        run = s.Run.Active!;
        run.WormHp = run.WormMaxHp / 2;
        run.Phase = RunPhase.Event; run.EventId = "campfire"; run.EventTile = 2;
        Assert.True(RunTestKit.Exec(e, ref s, new RunChooseEventOption { Index = 0 }).Ok);
        o = s.Run.Active!.LastOutcome;
        Assert.Equal("campfire", o.Source);
        Assert.Contains(o.Lines, l => l.Kind == OutcomeKind.Hp && l.Amount > 0 && l.Good);

        // shop: no result summary after leaving (playtest: the purchases were seen in the shop)
        run = s.Run.Active!;
        run.Coins = 1000;
        var ctx = RunTestKit.Ctx(e, s);
        run.Tiles[3].TileId = "shop";
        run.Position = 2; run.Trail.Add(2);
        run.StepsLeft = 0;
        var buy = (Func<bool>)(() =>
        {
            for (int i = 0; i < 50 && s.Run.Active!.Phase != RunPhase.Shop; i++)
                Assert.True(RunTestKit.Exec(e, ref s, new RunAutoStep { Farming = true }).Ok);
            return s.Run.Active!.Phase == RunPhase.Shop;
        });
        Assert.True(buy());
        int seq = s.Run.Active!.OutcomeSeq;
        int skill = s.Run.Active.Shop.FindIndex(x => x.Kind == ShopOfferKind.Skill);
        s.Run.Active.Coins = 1000;
        Assert.True(RunTestKit.Exec(e, ref s, new RunShopBuy { Index = skill }).Ok);
        Assert.Equal(seq, s.Run.Active!.OutcomeSeq);                                        // not before leaving
        Assert.True(RunTestKit.Exec(e, ref s, new RunShopLeave()).Ok);
        Assert.Equal(seq, s.Run.Active!.OutcomeSeq);                                        // nor after leaving
        Assert.Equal("campfire", s.Run.Active.LastOutcome.Source);
    }
}
