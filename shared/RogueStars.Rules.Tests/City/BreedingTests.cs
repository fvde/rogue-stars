using System.Text.Json;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using static RogueStars.Rules.Tests.City.Kit;

namespace RogueStars.Rules.Tests.City;

public class BreedingTests
{
    private const long T0 = TestHelpers.T0;

    private static (GameEngine e, GameState s, long t) WithPen(long seed = 42)
    {
        var e = TestHelpers.Engine();
        var s = Rich(e, seed);
        GrantAlien(e, s, "alien_blorp");
        GrantAlien(e, s, "alien_mossling");
        GrantAlien(e, s, "alien_emberkit");
        long t = BuildActive(e, ref s, "bp_breeding_pen", T0, out var pen);
        Staff(e, ref s, pen, "alien_zib", t);
        return (e, s, t);
    }

    [Fact]
    public void Start_RequiresPenSlotsGrainAndTwoDifferentAliens()
    {
        var e = TestHelpers.Engine();
        var s = Rich(e);
        GrantAlien(e, s, "alien_blorp");
        GrantAlien(e, s, "alien_mossling");
        Assert.Equal("no Breeding Pen", Fail(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, T0));
        long t = BuildActive(e, ref s, "bp_breeding_pen", T0, out var pen);
        Assert.Equal("no Breeding Pen", Fail(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, t)); // unstaffed
        Staff(e, ref s, pen, "alien_zib", t);
        Assert.Equal("parents must be two different aliens", Fail(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_blorp" }, t));
        Assert.Equal("parent not owned", Fail(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_solarch" }, t));
        long grain = s.Wallet.Get(Currencies.Grain);
        var r = Ok(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, t);
        Assert.Equal(grain - 100, s.Wallet.Get(Currencies.Grain));
        var job = BreedingSystem.Job(s, (string)r.Payload!);
        Assert.Equal((long)Math.Ceiling(2 * Hour / 1.1), TimerSystem.Get(s, job.TimerId).DurationMs); // the Pen: +10% speed
        Assert.Equal("all breeding slots busy", Fail(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, t));
        Assert.Equal(1, s.Counter("breeds_started"));
    }

    [Fact]
    public void DurationAndCost_ByRarity_SpeedFromBuildingsAndModifiers()
    {
        var (e, s, t) = WithPen();
        Assert.Equal(250, BreedingSystem.GrainCost(e.Content, "alien_blorp", "alien_frostmite"));
        Assert.Equal(100, BreedingSystem.GrainCost(e.Content, "alien_blorp", "alien_emberkit")); // aliens pass: Emberkit is a Common
        Assert.Equal(new long[] { 100, 250, 600, 1500, 4000 }, e.Content.BreedingTuning.GrainCost);
        Assert.Equal((long)Math.Ceiling(4 * Hour / 1.1), BreedingSystem.DurationMs(s, e.Content, "alien_blorp", "alien_frostmite", t));
        Kit.B(s, "bp_breeding_pen").Level = 6; // +10% × 1.55
        Assert.Equal((long)Math.Ceiling(4 * Hour / 1.155), BreedingSystem.DurationMs(s, e.Content, "alien_blorp", "alien_frostmite", t));
        s.Modifiers.Add(new Modifier { Target = "breeding_speed", Multiplier = 2 });
        Assert.Equal((long)Math.Ceiling(4 * Hour / 2.31), BreedingSystem.DurationMs(s, e.Content, "alien_blorp", "alien_frostmite", t));
        Assert.Equal(1, BreedingSystem.Slots(s, e.Content));
        CitySystem.Owned(s, "bp_breeding_pen").Stars = 5; // second slot
        Assert.Equal(2, BreedingSystem.Slots(s, e.Content));
        CitySystem.Owned(s, "bp_breeding_pen").Stars = 10;
        Assert.Equal(3, BreedingSystem.Slots(s, e.Content));
    }

    [Fact]
    public void Collect_OnlyWhenDone_ThenChildPending_ParentsKept()
    {
        var (e, s, t) = WithPen();
        var r = Ok(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, t);
        string job = (string)r.Payload!;
        Assert.Equal("breeding not finished", Fail(e, ref s, new BreedCollect { JobId = job }, t + Hour));
        string timer = BreedingSystem.Job(s, job).TimerId;
        Ok(e, ref s, new TimerSpeedUp { TimerId = timer, Method = SpeedUpMethod.Diamonds }, t + Hour);
        var c = Ok(e, ref s, new BreedCollect { JobId = job }, t + Hour);
        var child = BreedingSystem.Pending(s, (string)c.Payload!);
        Assert.Contains(child.TypeId, new[] { "alien_blorp", "alien_mossling" });
        Assert.Empty(s.Breeding.Jobs);
        Assert.Empty(s.Timers.Active);
        Assert.Equal(4, s.Aliens.Owned.Count); // three parents + the Pen's worker
        Assert.Equal("unknown breeding job", Fail(e, ref s, new BreedCollect { JobId = job }, t + Hour));
    }

    private static PendingChild BreedOnce(GameEngine e, ref GameState s, long t)
    {
        var r = Ok(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, t);
        var c = Ok(e, ref s, new BreedCollect { JobId = (string)r.Payload! }, t + 2 * Hour);
        return BreedingSystem.Pending(s, (string)c.Payload!);
    }

    [Fact]
    public void Breeding_IsDeterministic()
    {
        var (e1, s1, t1) = WithPen(99);
        var (e2, s2, t2) = WithPen(99);
        var c1 = BreedOnce(e1, ref s1, t1);
        var c2 = BreedOnce(e2, ref s2, t2);
        Assert.Equal(JsonSerializer.Serialize(c1, TestHelpers.Json), JsonSerializer.Serialize(c2, TestHelpers.Json));
    }

    [Fact]
    public void Replace_SwapsGenesAndTraits_KeepsProgress_OnePerType()
    {
        var (e, s, t) = WithPen();
        var before = AlienSystem.Owned(s, "alien_blorp");
        before.Stars = 2;
        AlienSystem.Owned(s, "alien_mossling").Stars = 2;
        var child = BreedOnce(e, ref s, t);
        Ok(e, ref s, new BreedResolve { ChildId = child.Id, Keep = BreedKeep.Replace }, t + 2 * Hour);
        var a = AlienSystem.Owned(s, child.TypeId);
        Assert.Equal(child.Genes.Hp, a.Genes.Hp);
        Assert.Equal(child.Traits, a.Traits);
        Assert.Equal(2, a.Stars);
        Assert.Equal(1, a.Generation);
        Assert.Equal(4, s.Aliens.Owned.Count); // three parents + the Pen's worker
        Assert.Empty(s.Breeding.Pending);
        Assert.Equal("unknown child", Fail(e, ref s, new BreedResolve { ChildId = child.Id, Keep = BreedKeep.Replace }, t + 2 * Hour));
    }

    [Fact]
    public void Discard_GivesNothingBack()
    {
        var (e, s, t) = WithPen();
        var child = BreedOnce(e, ref s, t);
        long grain = s.Wallet.Get(Currencies.Grain);
        var genes = TestHelpers.Clone(AlienSystem.Owned(s, child.TypeId).Genes);
        Ok(e, ref s, new BreedResolve { ChildId = child.Id, Keep = BreedKeep.Discard }, t + 2 * Hour);
        Assert.Equal(0, s.Wallet.Get(Currencies.AlienCopies(child.TypeId))); // no copies from breeding (breeding skills, backlog F9)
        Assert.Equal(grain, s.Wallet.Get(Currencies.Grain)); // rejecting gives nothing back (owner 2026-12-02)
        Assert.Equal(genes.Atk, AlienSystem.Owned(s, child.TypeId).Genes.Atk);
        Assert.Equal(1, s.Counter("breeds_discarded"));
    }

    [Fact]
    public void PendingChildrenAreLimited()
    {
        var (e, s, t) = WithPen();
        for (int i = 0; i < 3; i++) { BreedOnce(e, ref s, t); t += 2 * Hour; }
        var r = Ok(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, t);
        Assert.Equal("too many children waiting for a decision", Fail(e, ref s, new BreedCollect { JobId = (string)r.Payload! }, t + 2 * Hour));
    }

    private static OwnedAlien Parent(string type, double gene, params string[] traits)
    {
        var a = new OwnedAlien { TypeId = type, Genes = new AlienGenes { Hp = gene, Atk = gene, Def = gene, Speed = gene, Work = gene } };
        a.Traits.AddRange(traits);
        return a;
    }

    [Fact]
    public void Inheritance_GenesStayWithinBounds_TraitsFromParentsOrThePool_FitTheChildsPool()
    {
        var c = TestHelpers.Engine().Content;
        var a = Parent("alien_blorp", -10, "trait_twin", "trait_lingering");
        var b = Parent("alien_zib", 20, "trait_swift", "trait_wide");
        var rng = new Rng(5);
        const int N = 4000;
        var counts = new int[4];
        int fromParents = 0, all = 0, converted = 0;
        for (int i = 0; i < N; i++)
        {
            double q = i % 2 == 0 ? 0 : 10;
            var child = BreedingSystem.RollChild(rng, c, a, b, q, 3);
            Assert.Contains(child.TypeId, new[] { "alien_blorp", "alien_zib" }); // either parent, 50/50
            foreach (var g in new[] { child.Genes.Hp, child.Genes.Atk, child.Genes.Def, child.Genes.Speed, child.Genes.Work })
                Assert.InRange(g, -10 - 8 + q - 0.01, 20 + 8 + q + 0.01);
            Assert.InRange(child.Traits.Count, 1, 3);
            Assert.Equal(child.Traits.Count, child.Traits.Distinct().Count());
            // traits from the other species convert into the child's pool (its own + the generic ones); one tempo trait at most
            var pool = AlienSystem.TraitPool(c, c.AlienType(child.TypeId)!);
            Assert.All(child.Traits, t => Assert.True(pool.Contains(t) || c.AlienTrait(t)!.Kind == AlienTraitKind.Work, child.TypeId + " got " + t));
            Assert.True(child.Traits.Count(t => c.AlienTrait(t)!.Kind == AlienTraitKind.Tempo) <= 1);
            counts[child.Traits.Count]++;
            foreach (var t in child.Traits) { all++; if (a.Traits.Contains(t) || b.Traits.Contains(t)) fromParents++; }
            if (child.TypeId == "alien_blorp" && child.Traits.Contains("trait_twin") && !child.Traits.Contains("trait_wide")) converted++;
        }
        // owner 2026-12-02: 1 trait for sure, a 2nd 70%, a 3rd 30% (tempo / duplicate conversions may drop one)
        Assert.InRange(counts[3], (int)(N * 0.22), (int)(N * 0.32));
        Assert.InRange(counts[1], (int)(N * 0.25), (int)(N * 0.40));
        // ~80% of the traits come from the parents (conversions move a few)
        Assert.InRange(fromParents / (double)all, 0.65, 0.85);
        Assert.True(converted > 0);
    }

    [Fact]
    public void ThePensStars_CapTheTraits_OneAtFirst()
    {
        var c = TestHelpers.Engine().Content;
        var a = Parent("alien_blorp", 0, "trait_twin", "trait_lingering", "trait_eager");
        var b = Parent("alien_mossling", 0, "trait_swift", "trait_twin", "trait_green_thumb");
        var rng = new Rng(9);
        for (int i = 0; i < 300; i++) Assert.Single(BreedingSystem.RollChild(rng, c, a, b, 0, 1).Traits);
        for (int i = 0; i < 300; i++) Assert.InRange(BreedingSystem.RollChild(rng, c, a, b, 0, 2).Traits.Count, 1, 2);
        var (e, s, _) = WithPen();
        Assert.Equal(1, BreedingSystem.TraitCap(s, e.Content));
    }

    [Fact]
    public void Inheritance_ClampsToGeneBounds_AndQualityRaisesMean()
    {
        var c = TestHelpers.Engine().Content;
        var hi = Parent("alien_blorp", 58);
        var hi2 = Parent("alien_zib", 60);
        var rng = new Rng(11);
        for (int i = 0; i < 500; i++)
            Assert.InRange(BreedingSystem.RollChild(rng, c, hi, hi2, 20).Genes.Atk, -30, 60);

        var p1 = Parent("alien_blorp", 0);
        var p2 = Parent("alien_zib", 0);
        double sum0 = 0, sum5 = 0;
        var r0 = new Rng(3); var r5 = new Rng(3);
        for (int i = 0; i < 1000; i++)
        {
            sum0 += BreedingSystem.RollChild(r0, c, p1, p2, 0).Genes.Work;
            sum5 += BreedingSystem.RollChild(r5, c, p1, p2, 5).Genes.Work;
        }
        Assert.InRange(sum0 / 1000, -1, 1);
        Assert.InRange(sum5 / 1000, 4, 6);
    }

    [Fact]
    public void GeneLab_AddsQualityToNewJobs()
    {
        var (e, s, t) = WithPen();
        Assert.Equal(0, BreedingSystem.QualityBonus(s, e.Content));
        t = BuildActive(e, ref s, "bp_gene_lab", t, out var gene);
        Staff(e, ref s, gene, "alien_pebblehorn", t);
        double q = 5 * (1 + CityLayout.PlacementPct(s, e.Content, gene) / 100);
        Assert.Equal(q, BreedingSystem.QualityBonus(s, e.Content), 6);
        var r = Ok(e, ref s, new BreedStart { ParentA = "alien_blorp", ParentB = "alien_mossling" }, t);
        Assert.Equal(q, BreedingSystem.Job(s, (string)r.Payload!).QualityBonus, 6);
        // The Gene Lab no longer speeds breeding (the Pen has it).
        Assert.Equal((long)Math.Ceiling(2 * Hour / 1.1), TimerSystem.Get(s, BreedingSystem.Job(s, (string)r.Payload!).TimerId).DurationMs);
    }
}
