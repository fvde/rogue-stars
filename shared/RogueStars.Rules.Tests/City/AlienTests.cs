using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using static RogueStars.Rules.Tests.City.Kit;

namespace RogueStars.Rules.Tests.City;

public class AlienTests
{
    private const long T0 = TestHelpers.T0;

    /// <summary>Aliens pass: 20 species (7 C · 5 R · 4 E · 2 L · 2 M), one ability step per star, species-fitted trait pools.</summary>
    [Fact]
    public void Content_TwentySixSpecies_OneAbilityStepPerStar()
    {
        var c = TestHelpers.Engine().Content;
        Assert.Equal(26, c.AlienTypes.Count); // + the six bonus Mythics (owner 2026-12-02)
        Assert.Equal(new[] { 7, 5, 4, 2, 8 }, Enumerable.Range(0, 5).Select(r => c.AlienTypes.Values.Count(a => (int)a.Rarity == r)));
        Assert.Equal(Rarity.Common, c.AlienType("alien_emberkit")!.Rarity);
        foreach (var id in new[] { "alien_shiverpup", "alien_arcwhisk", "alien_chronoslug", "alien_swarmheart" }) Assert.NotNull(c.AlienType(id));
        foreach (var a in c.AlienTypes.Values)
        {
            Assert.Equal(Enumerable.Range(1, 10), a.ArchetypeSkills.Select(x => x.Stars));
            foreach (var step in a.ArchetypeSkills)
            {
                var s = c.Skill(step.SkillId)!;
                Assert.Equal(SkillSource.Alien, s.Source);
                Assert.Equal(a.AbilityName, s.Name); // no trailing tier number in the name
            }
            Assert.Equal(a.Family, a.Synergies[0]);
        }
    }

    [Fact]
    public void Granter_NewTypeRollsAlien_DupesAreCopies_OnePerType()
    {
        var e = TestHelpers.Engine();
        var s = TestHelpers.NewPlayer(e);
        GrantAlien(e, s, "alien_emberkit");
        var a = AlienSystem.Owned(s, "alien_emberkit");
        Assert.Equal(1, a.Stars);
        Assert.InRange(a.Traits.Count, 1, 3);
        foreach (var t in a.Traits) Assert.Contains(t, AlienSystem.TraitPool(e.Content)); // one shared pool, no species traits (owner 2026-12-02)
        Assert.True(a.Traits.Count(t => e.Content.AlienTrait(t)!.Kind == AlienTraitKind.Tempo) <= 1, "Swift or Eager, not both");
        foreach (var g in new[] { a.Genes.Hp, a.Genes.Atk, a.Genes.Def, a.Genes.Speed, a.Genes.Work }) Assert.InRange(g, -15, 15);
        var genes = TestHelpers.Clone(a.Genes);

        GrantAlien(e, s, "alien_emberkit", 2);
        GrantAlien(e, s, "alien_emberkit");
        Assert.Single(s.Aliens.Owned);
        Assert.Equal(genes.Atk, AlienSystem.Owned(s, "alien_emberkit").Genes.Atk); // existing alien untouched
        Assert.Equal(3, s.Wallet.Get(Currencies.AlienCopies("alien_emberkit"))); // whole copies, no shards
        Assert.Equal(1, s.Counter("aliens_obtained"));
        Assert.Equal(3, s.Counter("alien_duplicates"));
        Assert.Throws<RuleException>(() => GrantAlien(e, s, "alien_nope"));
    }

    [Fact]
    public void Granter_IsDeterministicForSameSeed()
    {
        var e = TestHelpers.Engine();
        var s1 = TestHelpers.NewPlayer(e, 7);
        var s2 = TestHelpers.NewPlayer(e, 7);
        foreach (var id in new[] { "alien_zib", "alien_voidmaw", "alien_nebulisk" }) { GrantAlien(e, s1, id); GrantAlien(e, s2, id); }
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(s1.Aliens, TestHelpers.Json), System.Text.Json.JsonSerializer.Serialize(s2.Aliens, TestHelpers.Json));
    }

    /// <summary>Aliens pass: alien levels are gone (no command, no cost, no cap); Grain is spent only on breeding.</summary>
    [Fact]
    public void AlienLevels_AreRemoved()
    {
        var e = TestHelpers.Engine();
        Assert.Null(e.CommandType("AlienLevelUp"));
        Assert.DoesNotContain(e.CommandNames, n => n.Contains("Level") && n.StartsWith("Alien", StringComparison.Ordinal));
        Assert.Contains("breeding", e.Content.CurrencyUse(Currencies.Grain)!.Use, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("level", e.Content.CurrencyUse(Currencies.Grain)!.Use, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Owner 2026-12-02: Mythic keeps 20 copies to 10★; lower rarities need more so each takes about as long. Owner
    /// 2026-12-05: the ladder rises across every star (ShardStarConfig.CopyShape), never a step cheaper than the one before.</summary>
    [Fact]
    public void CopyLadder_PerRarity_Mythic20_OneToUnlock()
    {
        var c = TestHelpers.Engine().Content.ShardStars;
        var mythic = new long[] { 0, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3 }; // 20 copies: the rising shape in whole copies
        Assert.Equal(mythic, c.AlienSteps(Rarity.Mythic));
        Assert.Equal(mythic, c.BlueprintSteps(Rarity.Mythic));
        var alien = new[] { 165, 110, 45, 30, 20 };
        var bp = new[] { 730, 290, 200, 30, 20 };
        for (int r = 0; r < 5; r++)
        {
            foreach (var (steps, copies) in new[] { (c.AlienSteps((Rarity)r), alien[r]), (c.BlueprintSteps((Rarity)r), bp[r]) })
            {
                Assert.Equal(copies, ShardStarConfig.TotalTo(steps, 10));
                Assert.Equal(ShardStarConfig.UnlockCopies, steps[1]);
                for (int i = 1; i <= 10; i++) Assert.True(steps[i] > 0, $"rarity {r} step {i} = {steps[i]}");
                // owner 2026-12-05: a later star never costs less than the one before; a long ladder rises at every star
                for (int i = 2; i <= 10; i++) Assert.True(steps[i] >= steps[i - 1], $"rarity {r}: step {i} ({steps[i]}) < step {i - 1} ({steps[i - 1]})");
                if (copies >= 100) for (int i = 3; i <= 10; i++) Assert.True(steps[i] > steps[i - 1], $"rarity {r}: step {i} does not rise");
            }
        }
    }

    [Fact]
    public void Stars_OneToTen_EveryStarIsItsOwnAbilityStep()
    {
        var e = TestHelpers.Engine();
        var s = TestHelpers.NewPlayer(e);
        long total = ShardStarConfig.TotalTo(AlienSystem.Steps(e.Content, "alien_frostmite"), 10) - ShardStarConfig.UnlockCopies; // its rarity ladder after the unlock
        GrantAlien(e, s, "alien_frostmite", 1 + total);
        for (int star = 1; star <= 10; star++)
        {
            if (star > 1) Ok(e, ref s, new AlienStarUp { AlienTypeId = "alien_frostmite" }, T0);
            var a = AlienSystem.Owned(s, "alien_frostmite");
            Assert.Equal(star, a.Stars);
            Assert.Equal(new[] { "ask_frostmite_" + star }, AlienSystem.SkillIds(e.Content, a));
            Assert.Equal(star is 1 or 3 or 5 or 7 or 10, AlienSystem.IsTierStar(e.Content, star));
        }
        Assert.Equal(0, s.Wallet.Get(Currencies.AlienCopies("alien_frostmite")));
        Assert.Equal("max stars", Fail(e, ref s, new AlienStarUp { AlienTypeId = "alien_frostmite" }, T0));
        Assert.Equal("ask_frostmite_9", e.Content.Skill("ask_frostmite_10").UpgradesFrom);
        Assert.Equal(9, s.Counter("alien_star_ups"));
    }

    /// <summary>Aliens pass: no HP / ATK / DEF; genes are inactive; Speed is the species' (Swift +15%); work grows with stars only.</summary>
    [Fact]
    public void CombatStats_OnlySpeed_GenesInactive_WorkGrowsWithStars()
    {
        var e = TestHelpers.Engine();
        var s = TestHelpers.NewPlayer(e);
        GrantAlien(e, s, "alien_blorp");
        var a = Neutral(s, "alien_blorp");
        a.Traits.Clear();
        var st = AlienSystem.CombatStats(e.Content, a);
        Assert.Equal(0, st.Value(StatId.Hp));
        Assert.Equal(0, st.Value(StatId.Atk));
        Assert.Equal(0, st.Value(StatId.Def));
        Assert.Equal(34, st.Value(StatId.Speed), 6);
        double work = AlienSystem.WorkPower(e.Content, a);
        a.Genes.Atk = 40; a.Genes.Speed = 40; a.Genes.Work = 40; a.Level = 50; // genes and old levels change nothing
        Assert.Equal(34, AlienSystem.CombatStats(e.Content, a).Value(StatId.Speed), 6);
        Assert.Equal(work, AlienSystem.WorkPower(e.Content, a), 6);
        a.Traits.Add(ContentDb.TraitSwift);
        Assert.Equal(34 * 1.15, AlienSystem.CombatStats(e.Content, a).Value(StatId.Speed), 6);
        Assert.Equal(100 / (34 * 1.15), AlienSystem.ActsEvery(e.Content, a), 6);
        a.Stars = 3;
        Assert.Equal(10 * (1 + 2 * e.Content.AlienTuning.StarWorkPct / 100.0), AlienSystem.WorkPower(e.Content, a), 6);
    }

    [Fact]
    public void Squad_IsTheLaunchPod_AndFillsLoadout()
    {
        var e = TestHelpers.Engine();
        var s = Rich(e);
        GrantAlien(e, s, "alien_zib");
        GrantAlien(e, s, "alien_blorp");
        Ok(e, ref s, new AlienSetSquad(), T0); // empty squad always allowed
        long t = BuildAt(e, ref s, ContentDb.LaunchPodId, 11, 9, T0, out var pod);
        Assert.Equal("alien not owned", Fail(e, ref s, new AlienSetSquad { AlienTypeIds = { "alien_solarch" } }, t));
        Assert.Equal("not enough squad slots", Fail(e, ref s, new AlienSetSquad { AlienTypeIds = { "alien_zib", "alien_blorp" } }, t));
        Ok(e, ref s, new AlienSetSquad { AlienTypeIds = { "alien_zib" } }, t);

        var l = e.BuildLoadout(s, t);
        var ca = Assert.Single(l.Aliens);
        Assert.Equal("alien_zib", ca.AlienTypeId);
        Assert.Equal(new[] { "ask_zib_1" }, ca.SkillIds);
        Assert.Equal(0, ca.Stats.Value(StatId.Hp)); // aliens pass: sidekicks have no stats but Speed
        Assert.Equal(37, ca.Stats.Value(StatId.Speed) / (ca.Traits.Contains(ContentDb.TraitSwift) ? 1.15 : 1), 6);

        CitySystem.Owned(s, ContentDb.LaunchPodId).Stars = 5; // second seat
        Assert.Equal("duplicate alien in squad", Fail(e, ref s, new AlienSetSquad { AlienTypeIds = { "alien_zib", "alien_zib" } }, t));
        Ok(e, ref s, new AlienSetSquad { AlienTypeIds = { "alien_blorp", "alien_zib" } }, t);
        Assert.Equal(new[] { "alien_blorp", "alien_zib" }, e.BuildLoadout(s, t).Aliens.Select(x => x.AlienTypeId));
        Assert.All(new[] { "alien_blorp", "alien_zib" }, id => Assert.Equal(pod, AlienSystem.Owned(s, id).WorkBuildingId));

        // Losing the seat (stars lowered) shrinks the active squad without touching the saved order.
        CitySystem.Owned(s, ContentDb.LaunchPodId).Stars = 1;
        Assert.Equal(new[] { "alien_blorp" }, e.BuildLoadout(s, t).Aliens.Select(x => x.AlienTypeId));
    }

    [Fact]
    public void Assign_RulesForBuildingsAndSlots()
    {
        var e = TestHelpers.Engine();
        var s = Rich(e);
        UnlockAll(e, s);
        GrantAlien(e, s, "alien_zib");
        GrantAlien(e, s, "alien_blorp");
        GrantAlien(e, s, "alien_mossling");
        Assert.Equal("building not built", Fail(e, ref s, new AlienAssign { AlienTypeId = "alien_zib", BuildingUid = "bp_ore_mine#1" }, T0));
        long t = BuildActive(e, ref s, "bp_ore_mine", T0, out var mine);          // common: 1 slot
        t = BuildActive(e, ref s, "bp_fuel_refinery", t, out var refinery);     // rare: 2 slots
        t = BuildActive(e, ref s, "bp_gene_lab", t, out var gene);              // others: 1 slot
        Assert.Equal("alien not owned", Fail(e, ref s, new AlienAssign { AlienTypeId = "alien_solarch", BuildingUid = mine }, t));
        Ok(e, ref s, new AlienAssign { AlienTypeId = "alien_zib", BuildingUid = mine }, t);
        Assert.Equal("already working there", Fail(e, ref s, new AlienAssign { AlienTypeId = "alien_zib", BuildingUid = mine }, t));
        Assert.Equal("no free worker slot", Fail(e, ref s, new AlienAssign { AlienTypeId = "alien_blorp", BuildingUid = mine }, t));
        Ok(e, ref s, new AlienAssign { AlienTypeId = "alien_blorp", BuildingUid = gene }, t);
        Assert.Equal("no free worker slot", Fail(e, ref s, new AlienAssign { AlienTypeId = "alien_mossling", BuildingUid = gene }, t));
        // Moving to another building frees the old slot (an alien works in one building at a time).
        Ok(e, ref s, new AlienAssign { AlienTypeId = "alien_zib", BuildingUid = refinery }, t);
        Ok(e, ref s, new AlienAssign { AlienTypeId = "alien_blorp", BuildingUid = mine }, t);
        Ok(e, ref s, new AlienAssign { AlienTypeId = "alien_mossling", BuildingUid = refinery }, t);
        Assert.Equal(new[] { "alien_mossling", "alien_zib" }, CitySystem.Workers(s, refinery).Select(a => a.TypeId));
        Ok(e, ref s, new AlienAssign { AlienTypeId = "alien_zib", BuildingUid = null }, t);
        Assert.Null(AlienSystem.Owned(s, "alien_zib").WorkBuildingId);
        Assert.Single(CitySystem.Workers(s, refinery));
    }
}
