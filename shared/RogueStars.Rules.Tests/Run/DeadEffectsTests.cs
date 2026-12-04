using System.Text.Json;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Tests.Run;

/// <summary>
/// Dead-effects pass (owner: "things that don't work or do nothing must be fixed or removed; the drone stuff must go"):
/// every skill of every source changes a seeded battle or run, Loot Luck does something, no drones are left.
/// </summary>
public class DeadEffectsTests
{
    private static readonly ContentDb C = ContentDb.Default;

    // ---- every skill of every source changes an outcome ------------------------------------------------------------

    private static readonly HashSet<TriggerKind> BoardTriggers = new()
    {
        TriggerKind.OnRunStart, TriggerKind.OnRoll, TriggerKind.OnTileLand, TriggerKind.OnTilePass, TriggerKind.OnLevelUp, TriggerKind.OnBossAwaken,
    };

    private static readonly HashSet<EffectKind> BattleEffects = new()
    {
        EffectKind.Damage, EffectKind.TrueDamage, EffectKind.ApplyStatus, EffectKind.Heal, EffectKind.Shield, EffectKind.GainRage,
        EffectKind.BuffStat, EffectKind.Summon, EffectKind.RemoveStatus, EffectKind.ConsumeStatus, EffectKind.Strike, EffectKind.AllyAction,
        EffectKind.Block, EffectKind.BlockStatus, EffectKind.Rule, EffectKind.ForceSupernova, EffectKind.MultiplyStatus, EffectKind.TransferStatus,
        EffectKind.TickStatus, EffectKind.Execute, EffectKind.Reflect, EffectKind.CheatDeath, EffectKind.FreeRageAttack, EffectKind.Charge,
        EffectKind.LoseHp, EffectKind.StackAll, EffectKind.Sacrifice, EffectKind.Echo, EffectKind.Rewind, EffectKind.Loop, EffectKind.Guard,
        // hero and mount kits
        EffectKind.CarrySignatures, EffectKind.AdvanceTimer, EffectKind.MountFire, EffectKind.FireAbility, EffectKind.RiderAttack, EffectKind.Whistle,
        EffectKind.SpreadStatus, EffectKind.ChargeAllies,
        // parts v2
        EffectKind.ExtraTurn, EffectKind.SureCrit, EffectKind.ForceMiss, EffectKind.Empower, EffectKind.TurnFlag, EffectKind.ForceCombo,
        EffectKind.Repeat, EffectKind.MultiplyShield,
    };

    /// <summary>Run-only stats: read by the board (run XP, loot luck), never by a battle.</summary>
    private static readonly HashSet<StatId> BoardStats = new() { StatId.XpGain, StatId.LootLuck };

    private static bool ActsInBattle(SkillDef s) =>
        s.Stats.Any(m => !BoardStats.Contains(m.Stat))
        || s.Triggers.Any(t => !BoardTriggers.Contains(t.When) && BattleEffects.Contains(t.Effect) && !(t.When == TriggerKind.OnBattleWon && t.Effect == EffectKind.Heal));

    private static bool IsEnemySkill(ContentDb c, string id) => c.Enemies.Values.Any(e => e.SkillIds.Contains(id));

    /// <summary>
    /// SkillTuningTests' battle signature, but the HP left of untargetable fighters (aliens, mount) does not count: they are never hit,
    /// so a bigger HP pool on them changes nothing but a number nobody reads.
    /// </summary>
    internal static string Sig(BattleResult r) =>
        r.Winner + "|" + r.Rounds + "|" + r.PlayerDamageDealt + "|" + r.PlayerDamageTaken + "|" + Math.Round(r.WormHpLeft) + "|" + r.RunCoins
        + "|" + string.Join(",", r.Fighters.Select(f => f.DamageDealt + ":" + (f.Targetable ? f.EndHp + "+" + f.EndShield : "0") + ":" + f.EndRage));

    /// <summary>
    /// The SkillTuningTests arena (worm + mount + two aliens vs a shielded slug, a dodging wraith and a boss), with the skill where its
    /// source puts it: mount weapons on the mount, alien skills on an alien, enemy skills on the slug, everything else on the worm.
    /// </summary>
    internal static BattleResult FightPublic(ContentDb c, string? skillId, int seed, bool brawl, IEnumerable<string>? context = null, double hpPct = 0) => Fight(c, skillId, seed, brawl, context, hpPct); // kit debugging

    private static BattleResult Fight(ContentDb c, string? skillId, int seed, bool brawl, IEnumerable<string>? context = null, double enemyHpPct = 0, int enemyOwner = 0)
    {
        var lo = new CombatLoadout { DisplayName = "Worm", MountId = "test_mount" };
        lo.WormStats.AddAll(new[]
        {
            new StatMod(StatId.Hp, brawl ? 1100 : 2600), new StatMod(StatId.Atk, 100), new StatMod(StatId.Def, 20), new StatMod(StatId.Speed, 100),
            new StatMod(StatId.CritChance, 10), new StatMod(StatId.CritDamage, 50), new StatMod(StatId.ComboChance, 15),
            new StatMod(StatId.CounterChance, 15), new StatMod(StatId.ParryChance, 20), new StatMod(StatId.Dodge, 10),
        });
        lo.MountStats.Add(new StatMod(StatId.Atk, 25)).Add(new StatMod(StatId.Hp, 80));
        for (int i = 0; i < 2; i++)
        {
            var a = new CombatAlien { AlienTypeId = "alien_" + i, Name = "Alien " + i };
            a.Stats.Add(new StatMod(StatId.Hp, 300)).Add(new StatMod(StatId.Atk, 30)).Add(new StatMod(StatId.Def, 8)).Add(new StatMod(StatId.Speed, 45));
            a.SkillIds.Add(i == 0 ? "ask_voidmaw_1" : "ask_blorp_1"); // sidekicks: a striker and a bleeder (sidekick pass)
            lo.Aliens.Add(a);
        }
        var def = skillId != null ? c.Skill(skillId) : null;
        bool enemy = skillId != null && IsEnemySkill(c, skillId);
        if (def != null && !enemy)
        {
            if (def.Source == SkillSource.Alien) lo.Aliens[0].SkillIds.Add(skillId!);
            else lo.MetaSkillIds.Add(skillId!); // mount weapons land on the mount (BuildPlayerSide)
        }
        if (context != null) lo.MetaSkillIds.AddRange(context);
        var setup = new BattleSetup();
        setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, SkillTuningTests.KitIds));
        setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "magma_slug", 1.5, 0, enemyHpPct));
        setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "ash_wraith", 1.5, 0, enemyHpPct));
        setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "boss_frost_leviathan", brawl ? 1.2 : 1.0, 0, enemyHpPct));
        if (enemy) setup.Enemy[enemyOwner].SkillIds.Add(skillId!);
        return BattleSimulator.Simulate(setup, c, new Rng((ulong)(1000 + seed)));
    }

    /// <summary>
    /// A hero or mount kit skill is judged in its kit as the player has it when the skill unlocks (hero and mount kits): with the
    /// kit's other skills of that star / awakening step (Starlight carries on the Starfall its ability fires) and a signature to
    /// carry (Ignite). The skill it replaces is left out, so the baseline is the kit without this element.
    /// </summary>
    internal static List<string> KitContext(ContentDb c, string skillId)
    {
        var ctx = new List<string>();
        List<SkillStep>? steps = null;
        foreach (var d in c.HeroConfig.Defs.Values) if (d.Traits.Any(w => w.SkillId == skillId)) steps = d.Traits;
        foreach (var d in c.MountConfig.Defs.Values) if (d.Weapons.Any(w => w.SkillId == skillId)) steps = d.Weapons;
        if (steps == null) return ctx;
        var step = steps.First(w => w.SkillId == skillId);
        foreach (var w in steps)
        {
            if (w.Star > step.Star || (w.Star == step.Star && w.Awaken > step.Awaken) || w.SkillId == skillId) continue;
            if (w.Replaces != null) ctx.Remove(w.Replaces);
            ctx.Add(w.SkillId);
        }
        ctx.Remove(step.Replaces ?? "");
        ctx.Add("sig_fire");
        ctx.AddRange(KitSituation(c, ctx.Append(skillId)));
        return ctx;
    }

    /// <summary>The situation kit elements answer (as SkillTuningTests.Context does for run skills): a fight the worm can lose for
    /// saves, heals for Guiding Star, an element bonus for Conduit, big stacks for Deep Wells, many combo strikes, a mount to fire.</summary>
    internal static List<string> KitSituation(ContentDb c, IEnumerable<string> ids)
    {
        var ctx = new List<string>();
        var all = ids.Select(id => c.Skill(id)).Where(s => s != null).Select(s => s!).ToList();
        bool Has(Func<SkillTrigger, bool> f) => all.Any(s => s.Triggers.Any(f));
        bool fatal = Has(t => t.When == TriggerKind.OnFatal);
        if (fatal) ctx.Add("kit_doomed");                                                                            // saves need a fight it loses
        if (!fatal && Has(t => t.Effect == EffectKind.Rule && (t.Param ?? "").StartsWith("heals_count"))) ctx.Add("kit_leech"); // heals to count
        if (Has(t => t.Effect == EffectKind.Rule && t.Param == "element_pool")) ctx.Add("kit_element");               // an element bonus to pool
        if (Has(t => t.Effect == EffectKind.Rule && (t.Param ?? "").StartsWith("deep_wells"))) { ctx.Add("kit_heavy_Bleed"); ctx.Add("kit_heavy_Shock"); }
        if (Has(t => (t.If ?? "").Contains("extra_hits"))) { ctx.Add("kit_combo"); ctx.Add("sig_combo"); }            // many extra hits in a turn
        if (Has(t => (t.If ?? "").Contains("self_hp_below")) && !fatal) ctx.Add("kit_frail");                         // low-HP clauses
        if (Has(t => t.Effect is EffectKind.MountFire or EffectKind.Whistle || t.When == TriggerKind.OnMountFire)) ctx.Add("mount_magma_barge_active_1");
        if (Has(t => t.Effect == EffectKind.Rule && (t.Param ?? "").StartsWith("ability_stillness"))) ctx.Add("kit_bigshield"); // Stillness: a safe fight with enough enemy attacks for Mirror Palm
        if (Has(t => t.When == TriggerKind.OnAbility && t.Effect == EffectKind.Heal)) ctx.Add("kit_wounded"); // Inner Calm: a worm hurt in an earlier battle
        if (Has(t => t.Effect == EffectKind.SpreadStatus)) { ctx.Add("kit_flood"); if (!ctx.Contains("kit_combo")) ctx.Add("kit_combo"); } // a big stack to copy
        return ctx;
    }

    /// <summary>
    /// Parts v2: a part skill is judged in its item as the player has it when the skill unlocks: a Mythic's earlier skills of the same
    /// set (base or awakened) and its synergy's signature, plus the situation its gates need (low HP, shields, dodges, crits, combos,
    /// heavy stacks, an Echo or rage source).
    /// </summary>
    internal static List<string> PartContext(ContentDb c, SkillDef s)
    {
        var ctx = new List<string>();
        void Add(string id) { if (id != s.Id && c.Skill(id) != null && !ctx.Contains(id)) ctx.Add(id); }
        foreach (var d in c.PartsConfig.Defs.Values)
            foreach (var ids in new[] { d.SkillIds, d.AwakenedSkillIds })
            {
                int at = ids.IndexOf(s.Id);
                for (int i = 0; i < at; i++) Add(ids[i]);
            }
        if (s.Family != SkillFamily.None && s.Family != SkillFamily.Crit)
        {
            var sig = c.Skills.Values.Where(x => x.Signature && x.Family == s.Family).OrderBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
            if (sig != null) Add(sig.Id);
        }
        string all = string.Join(" ", s.Triggers.Select(t => t.When + " " + t.Effect + " " + t.If + " " + t.Param + " " + t.Status + " " + t.Stat?.Stat));
        bool Has(string x) => all.Contains(x, StringComparison.Ordinal);
        if (Has("self_hp_below") || Has("Rewind") || Has("OnUndo") || Has("low_hp") || Has("missing_hp") || Has("rage_cost_low") || Has("hit_cap") || Has("amount_pct")) Add("kit_frail");
        if (Has("Shield") || Has("self_shielded") || Has("counter_aoe") || Has("MultiplyShield")) Add("kit_shield");
        if (Has("OnDodge") || Has("dodge_") || Has("nth_miss") || Has("ForceMiss")) Add("kit_dodge");
        if (Has("OnCrit") || Has("crit") || Has("Crit")) Add("kit_keen");
        if (Has("OnCombo") || Has("combo_min") || Has("ForceCombo") || Has("combo_full") || Has("combo_kill") || Has("combo_target") || Has("combo_falloff")) { Add("kit_combo"); Add("sig_combo"); }
        if (Has("dodge_as_combo")) Add("sig_combo");
        if (Has("dodge_cap_vs")) Add("kit_evasive");
        if (Has("crit_overflow")) Add("kit_overcrit");
        if (Has("RemoveStatus")) Add("kit_cursed");
        if (Has("crit_in")) Add("kit_enemy_crit");
        if (Has("rage_in")) Add("kit_enemy_rage");
        if (Has("overheal_cap")) Add("kit_keen"); // more lifesteal bursts to overheal (the arena's fights changed when hits stopped giving rage)
        if (Has("overheal") || Has("HealReceived")) Add("kit_leech");
        if (Has("HealReceived")) Add("kit_frail");
        if (Has("OnShieldBreak")) Add("kit_brutes");
        if (Has("arc_crit")) Add("mythic_swarm_call");
        if (Has("execute_at")) Add("kit_flood");
        if (Has("rage_area_vs")) Add("kit_ice");
        if (Has("OnCounter") || Has("counter") || Has("Counter")) Add("sig_counter");
        if (Has("OnEcho") || Has("echo") || Has("Echo")) Add("sig_time");
        if (Has("OnRageAttack") || Has("rage_") || Has("in_rage") || Has("FreeRageAttack")) Add("kit_rage");
        if (Has("OnBlock") || Has("guard")) Add("kit_guards");
        if (Has("Poison")) { Add("kit_heavy_Poison"); Add("sig_radiation"); }
        if (Has("Bleed")) { Add("kit_heavy_Bleed"); Add("sig_bleed"); }
        if (Has("Shock") || Has("OnArcJump") || Has("arc_")) { Add("kit_heavy_Shock"); Add("sig_lightning"); }
        if (Has("Chill") || Has("Freeze")) Add("sig_ice");
        if (Has("Heat") || Has("Supernova")) { Add("kit_fire"); Add("sig_fire"); }
        return ctx;
    }

    private static readonly string[] AllSignatures =
        { "sig_fire", "sig_radiation", "sig_bleed", "sig_ice", "sig_lightning", "sig_combo", "sig_counter", "sig_alien", "sig_time" };

    /// <summary>
    /// Hero and mount kits ("not tied to one synergy"): every kit step changes a seeded battle with at least two different
    /// signatures. A hero step is the kit at that star against the kit one step before (1★: no hero); a mount step changes the
    /// passive or the active alone (the other at the same step), against its previous step (1★: without it).
    /// </summary>
    [Fact]
    public void EveryKitStep_ChangesASeededBattle_WithAtLeastTwoSignatures()
    {
        var c = SkillTuningTests.KitContent();
        var cases = new List<(string name, List<string> with, List<string> without)>();
        foreach (var h in c.HeroConfig.Defs.Values.OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            int prev = 0;
            foreach (int star in c.HeroConfig.KitStars)
            {
                cases.Add((h.Id + " " + star + "★", HeroSystem.TraitSkills(c, h.Id, star), prev == 0 ? new List<string>() : HeroSystem.TraitSkills(c, h.Id, prev)));
                prev = star;
            }
        }
        foreach (var m in c.MountConfig.Defs.Values.OrderBy(d => d.Id, StringComparer.Ordinal))
            for (int k = 1; k <= 5; k++)
                foreach (var (slot, other) in new[] { ("passive", "active"), ("active", "passive") })
                {
                    var with = new List<string> { m.Id + "_" + slot + "_" + k, m.Id + "_" + other + "_" + k };
                    var without = new List<string> { m.Id + "_" + other + "_" + k };
                    if (k > 1) without.Add(m.Id + "_" + slot + "_" + (k - 1));
                    cases.Add((m.Id + " " + slot + " step " + k, with, without));
                }
        var failures = new List<string>();
        foreach (var (name, with, without) in cases)
        {
            var situation = KitSituation(c, with.Concat(without));
            var changed = new List<string>();
            foreach (var sig in AllSignatures)
            {
                bool diff = false;
                // the two arenas of the audit and a long fight (enemies with +300% HP: Stillness, stacks to copy, capstones)
                foreach (var (brawl, hpPct) in new[] { (false, 0.0), (true, 0.0), (false, 300.0) })
                    for (int seed = 0; seed < 4 && !diff; seed++)
                        diff = Sig(Fight(c, null, seed, brawl, with.Append(sig).Concat(situation), hpPct))
                            != Sig(Fight(c, null, seed, brawl, without.Append(sig).Concat(situation), hpPct));
                if (diff) changed.Add(sig);
            }
            if (changed.Count < 2) failures.Add(name + ": changes a battle with " + (changed.Count == 0 ? "no signature" : "only " + changed[0]));
        }
        Assert.True(cases.Count == 9 * 5 + 9 * 10, cases.Count + " kit steps");
        Assert.True(failures.Count == 0, failures.Count + " kit steps:\n" + string.Join("\n", failures));
    }

    /// <summary>A whole auto-played run (strong worm, the skill as a meta skill) as a signature without the skill's own id.</summary>
    private static string RunSignature(string? skillId, long seed, ContentDb? content = null, IEnumerable<StatMod>? extra = null)
    {
        var worm = RunTestKit.Strong();
        if (skillId != null) worm.Meta.Add(skillId);
        if (extra != null) worm.Extra.AddRange(extra);
        var e = RunTestKit.Engine(worm, content);
        var s = RunTestKit.StartRun(e, seed: seed);
        long coins = 0; // the run coins left at the end count too (a rich auto run may buy the same with a few coins more)
        for (int i = 0; i < 800 && s.Run.Active != null; i++)
        {
            coins = s.Run.Active.Coins;
            Assert.True(RunTestKit.Exec(e, ref s, new RunAutoStep { Farming = true, FarmShops = true }).Ok);
        }
        Assert.Null(s.Run.Active);
        string json = JsonSerializer.Serialize(new object[] { s.Run.LastSummary!, s.Wallet, s.Counters, coins }, TestHelpers.Json);
        return skillId == null ? json : json.Replace("\"" + skillId + "\"", "\"\"");
    }

    /// <summary>
    /// Owner: "things that don't work or do nothing must be fixed or removed". Every skill in the content — run picks, laboratory,
    /// hero traits, mount weapons, alien skills, building boons, part skills and enemy skills — changes a seeded battle (battle
    /// skills) or a seeded run (board skills: coins, dice, awakening, XP, loot, skipped events, start skills).
    /// </summary>
    [Fact]
    public void EverySkill_OfEverySource_ChangesASeededBattleOrRun()
    {
        var c = SkillTuningTests.KitContent();
        var skills = C.Skills.Values.OrderBy(s => s.Id, StringComparer.Ordinal).ToList();
        foreach (SkillSource src in Enum.GetValues(typeof(SkillSource)))
            if (src != SkillSource.Building) // City redesign: building boons are loadout numbers, not skills
                Assert.True(skills.Any(s => s.Source == src), "no skill of source " + src);

        var baseline = new Dictionary<(int, bool), string>();
        string Base(int seed, bool brawl) =>
            baseline.TryGetValue((seed, brawl), out var b) ? b : baseline[(seed, brawl)] = Sig(Fight(c, null, seed, brawl));
        var runBaseline = new Dictionary<long, string>();
        string RunBase(long seed) => runBaseline.TryGetValue(seed, out var b) ? b : runBaseline[seed] = RunSignature(null, seed);

        var failures = new List<string>();
        int battle = 0, board = 0;
        foreach (var s in skills)
        {
            bool changed = false;
            if (ActsInBattle(s) && !SkillTuningTests.IsBoardSkill(s)) // Plague: a run-scoped carry, its own run tests
            {
                battle++;
                var ctx = s.Source is SkillSource.Mount or SkillSource.Hero ? KitContext(c, s.Id) : s.Source == SkillSource.Part ? PartContext(c, s) : SkillTuningTests.Context(c, s);
                foreach (bool brawl in new[] { false, true })
                    for (int seed = 0; seed < 8 && !changed; seed++)
                        changed = Sig(Fight(c, s.Id, seed, brawl, ctx))
                            != (ctx == null || ctx.Count == 0 ? Base(seed, brawl) : Sig(Fight(c, null, seed, brawl, ctx)));
                // boss kits act over a boss fight's length (Ignition's Heat reaches its burst, Sugar Rush stacks): on the boss, in the
                // long fight (enemies +300% HP) that the kit audit uses too
                if (!changed && IsEnemySkill(c, s.Id))
                    for (int seed = 0; seed < 4 && !changed; seed++)
                        changed = Sig(Fight(c, s.Id, seed, false, ctx, 300, 2)) != Sig(Fight(c, null, seed, false, ctx, 300));
            }
            else if (SkillTuningTests.IsBoardSkill(s)) changed = true; // situational board skills: their own run tests in SkillTuningTests
            else
            {
                board++;
                for (long seed = 1; seed <= 6 && !changed; seed++) changed = RunSignature(s.Id, seed) != RunBase(seed);
                // crit-kill payouts (Plunder) need crits: the strong test worm one-shots without any, so the build decides
                if (!changed && s.Triggers.Any(t => t.If != null && t.If.Contains("crit")))
                {
                    var crits = new[] { StatMod.Bonus(StatId.CritChance, 50) };
                    for (long seed = 1; seed <= 4 && !changed; seed++) changed = RunSignature(s.Id, seed, null, crits) != RunSignature(null, seed, null, crits);
                }
            }
            if (!changed) failures.Add(s.Id + " (" + s.Source + "): " + (ActsInBattle(s) ? "no battle changed" : "no run changed"));
        }
        // (board > 0: since the City redesign the building boons are loadout numbers, not skills; the run-start ones are few)
        Assert.True(battle > 300 && board > 0, battle + " battle / " + board + " board skills");
        Assert.True(failures.Count == 0, failures.Count + " dead skills:\n" + string.Join("\n", failures));
    }

    /// <summary>The checks catch dead skills: a % of a zero-base stat changes neither a battle nor a run; the same number as points does.</summary>
    [Fact]
    public void TheAudit_CatchesDeadSkills()
    {
        var c = SkillTuningTests.KitContent();
        for (int seed = 0; seed < 8; seed++)
            Assert.Equal(Sig(Fight(c, null, seed, false)), Sig(Fight(c, "dead_probe", seed, false)));
        var rc = new ContentDb();
        rc.Skills.Remove("gen_scholar"); // a drafted Scholar gives the XP stat a base, so the probe would not be dead
        rc.AddSkill(new SkillDef { Id = "dead_xp", Name = "Dead XP", Source = SkillSource.Building, Draftable = false, Stats = { new StatMod(StatId.XpGain, 0, 50) } });
        rc.AddSkill(new SkillDef { Id = "live_xp", Name = "Live XP", Source = SkillSource.Building, Draftable = false, Stats = { new StatMod(StatId.XpGain, 50) } });
        string baseline = RunSignature(null, 3, rc);
        Assert.Equal(baseline, RunSignature("dead_xp", 3, rc));
        Assert.NotEqual(baseline, RunSignature("live_xp", 3, rc));
    }

    // ---- loot luck ------------------------------------------------------------------------------------------------

    private static (int completionRolls, int items) LootRun(double luck, long seed)
    {
        var worm = RunTestKit.Strong();
        if (luck > 0) worm.Extra.Add(new StatMod(StatId.LootLuck, luck));
        var e = RunTestKit.Engine(worm);
        var s = RunTestKit.StartRun(e, seed: seed);
        RunTestKit.AutoToEnd(e, ref s);
        var sum = s.Run.LastSummary!;
        Assert.True(sum.Won);
        return (sum.Rewards.Count(r => r.Source == RunRewardLine.CompletionRoll), sum.Rewards.Count(r => r.Source is RunRewardLine.CompletionRoll or RunRewardLine.RunLoot));
    }

    /// <summary>
    /// Loot Luck (Salvage Yard, the Salvage Yard / Blueprint Relay collection) used to be read by nothing.
    /// It is the % chance of a bonus item on every run loot roll: 100 points double every roll, 10 points add items on some runs.
    /// </summary>
    [Fact]
    public void LootLuck_RollsBonusItems()
    {
        for (long seed = 1; seed <= 3; seed++)
        {
            var none = LootRun(0, seed);
            var sure = LootRun(100, seed);
            Assert.True(none.completionRolls > 0);
            Assert.Equal(2 * none.completionRolls, sure.completionRolls);
            Assert.True(sure.items > none.items);
        }
        int more = 0;
        for (long seed = 1; seed <= 12; seed++) if (LootRun(30, seed).items > LootRun(0, seed).items) more++;
        Assert.InRange(more, 1, 11); // a chance, not a sure thing
    }

    // ---- drones came back as sidekicks (sidekick pass); enemy summons are the bosses' guards ------------------------

    /// <summary>
    /// Every Summon is either an enemy skill calling an enemy (the Storm Hive's spark drones) or a player skill launching a
    /// battle-scoped sidekick (ContentDb.Sidekicks: Hive Carrier's Launch Bay, Swarm Beacon). Only those (and the Hive Carrier's
    /// Wingman, whose strikes its drones fly) mention drones.
    /// </summary>
    [Fact]
    public void Summons_AreEnemyGuards_OrSidekickDrones()
    {
        var enemySkills = new HashSet<string>(C.Enemies.Values.SelectMany(e => e.SkillIds));
        foreach (var s in C.Skills.Values)
        {
            bool sidekickSummon = false;
            foreach (var t in s.Triggers.Where(t => t.Effect == EffectKind.Summon))
            {
                if (enemySkills.Contains(s.Id)) Assert.True(t.Param != null && C.Enemies.ContainsKey(t.Param), s.Id + " summons an unknown enemy " + t.Param);
                else
                {
                    Assert.True(C.Sidekick(t.Param) != null, s.Id + " summons an unknown sidekick " + t.Param);
                    Assert.True(t.Value > 0, s.Id + ": a sidekick summon needs power");
                    sidekickSummon = true;
                }
            }
            if (enemySkills.Contains(s.Id) || sidekickSummon || C.Sidekicks.Values.Any(k => k.AbilitySkillId == s.Id)) continue;
            if (s.Id.StartsWith("mount_hive_carrier_", StringComparison.Ordinal)) continue; // Wingman: the Hive Carrier's drones strike
            if (s.Id.StartsWith("myth_hatchery_tail_", StringComparison.Ordinal)) continue; // parts v2: Hatchery Tail's Drones (its skills 1 / 5 summon them)
            foreach (var text in new[] { s.Name, s.Description, SkillText.Full(s) })
                Assert.DoesNotContain("drone", text ?? "", StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains(C.Skills.Values, s => enemySkills.Contains(s.Id) && s.Triggers.Any(t => t.Effect == EffectKind.Summon)); // the boss summons still work
        var bay = C.Skill("mount_hive_carrier_active_1")!;
        Assert.Equal("Launch Bay", bay.Name);
        Assert.Contains(bay.Triggers, t => t.Effect == EffectKind.Summon && ContentDb.SummonId(t.Param) == "sk_drone");
    }

    [Fact]
    public void ASummonOnThePlayerSide_DoesNothing()
    {
        var c = new ContentDb();
        c.AddSkill(new SkillDef { Id = "p_summon", Name = "Summon", Source = SkillSource.Building, Draftable = false,
            Triggers = { new SkillTrigger { When = TriggerKind.OnBattleStart, Effect = EffectKind.Summon, Param = "spark_drone" } } });
        var lo = new CombatLoadout { DisplayName = "Worm" };
        lo.WormStats.Add(new StatMod(StatId.Hp, 3000)).Add(new StatMod(StatId.Atk, 60)).Add(new StatMod(StatId.Speed, 100));
        var setup = new BattleSetup();
        setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, new[] { "p_summon" }));
        setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "magma_slug", 1));
        var r = BattleSimulator.Simulate(setup, c, new Rng(1UL));
        Assert.DoesNotContain(r.Log, x => x.Action == BattleAction.Summon);
        // an enemy boss still calls its guard
        var b = new BattleSetup();
        b.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, null));
        var boss = BattleSimulator.BuildEnemy(c, "magma_slug", 1);
        boss.SkillIds.Add("p_summon");
        b.Enemy.Add(boss);
        Assert.Contains(BattleSimulator.Simulate(b, c, new Rng(1UL)).Log, x => x.Action == BattleAction.Summon);
    }

    // ---- zero-base percent fixes outside skills ------------------------------------------------------------------

    [Fact]
    public void AlienCombatTraits_ChangeABattle_ForASpeciesThatRollsThem()
    {
        foreach (var tr in C.AlienTraits.Values.Where(t => t.CombatStats.Count > 0))
        {
            bool changed = false;
            foreach (var sp in C.AlienTypes.Values) // one shared pool: any species may have it
            {
                string Battle(bool with)
                {
                    var lo = new CombatLoadout { DisplayName = "Worm" };
                    lo.WormStats.Add(new StatMod(StatId.Hp, 2600)).Add(new StatMod(StatId.Atk, 100)).Add(new StatMod(StatId.Def, 20)).Add(new StatMod(StatId.Speed, 100));
                    var a = new CombatAlien { AlienTypeId = sp.Id, Name = sp.Name };
                    a.Stats.Add(new StatMod(StatId.Hp, 300)).Add(new StatMod(StatId.Atk, 30)).Add(new StatMod(StatId.Def, 8)).Add(new StatMod(StatId.Speed, 45));
                    if (with) a.Stats.AddAll(tr.CombatStats);
                    a.SkillIds.Add(sp.ArchetypeSkills[^1].SkillId);
                    lo.Aliens.Add(a);
                    var setup = new BattleSetup();
                    setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, C, null));
                    setup.Enemy.Add(BattleSimulator.BuildEnemy(C, "magma_slug", 1.5));
                    setup.Enemy.Add(BattleSimulator.BuildEnemy(C, "ash_wraith", 1.5));
                    setup.Enemy.Add(BattleSimulator.BuildEnemy(C, "boss_frost_leviathan", 1.0));
                    return Sig(BattleSimulator.Simulate(setup, C, new Rng(7UL)));
                }
                if (Battle(true) != Battle(false)) { changed = true; break; }
            }
            Assert.True(changed, tr.Id + " changes no battle");
        }
    }

    [Fact]
    public void PointStats_AreAddedAsPoints_ByRunesAndTiles()
    {
        foreach (var r in C.PartsConfig.Runes.Values)
            Assert.True(!r.IsPercent || !StatMod.IsPointStat(r.Stat), r.Id);
        // (the City collection bonus is gone: owning a blueprint gives no stat bonus)
    }

    [Fact]
    public void StatTiles_GiveOrTakeAtkDefHp_7To13Pct_FixedPerTile()
    {
        // owner 2026-12-04: tiles give ATK / DEF / HP only, ±7–13 % each, rolled per tile
        foreach (var d in C.BoardTiles.Values)
            if (d.Category == TileCategory.StatBuff || d.Category == TileCategory.StatDebuff)
                Assert.Contains(d.Stat, new[] { StatId.Atk, StatId.Def, StatId.Hp });
        var w = RunTestKit.Engine(new RunTestKit.WormSetup());
        var st = RunTestKit.StartRun(w);
        var run = st.Run.Active!;
        RunTestKit.LineBoard(run, Enumerable.Repeat("debuff_atk", 40).ToArray());
        var seen = new HashSet<double>();
        foreach (var t in run.Tiles)
        {
            double p = RunSystem.StatTilePct(C, run, t, C.BoardTiles["debuff_atk"]);
            Assert.InRange(p, -13, -7);
            Assert.Equal(Math.Round(p), p);
            Assert.Equal(p, RunSystem.StatTilePct(C, run, t, C.BoardTiles["debuff_atk"]));
            seen.Add(p);
        }
        Assert.True(seen.Count >= 4, "the rolls vary between tiles");
        int before = run.RunStats.Count;
        run.Phase = RunPhase.AwaitRoll;
        Assert.True(RunTestKit.Exec(w, ref st, new RunRoll()).Ok);
        var after = st.Run.Active!;
        var added = after.RunStats[before];
        Assert.Equal(StatId.Atk, added.Stat);
        Assert.Equal(RunSystem.StatTilePct(C, after, after.Tiles[after.Position], C.BoardTiles["debuff_atk"]), added.Percent);
    }

    [Fact]
    public void TheMountsAlienPower_ReachesTheSquad()
    {
        var c = new ContentDb();
        string Sig(double ap)
        {
            var lo = new CombatLoadout { DisplayName = "Worm", MountId = "m" };
            lo.WormStats.Add(new StatMod(StatId.Hp, 3000)).Add(new StatMod(StatId.Atk, 60)).Add(new StatMod(StatId.Speed, 100));
            lo.MountStats.Add(new StatMod(StatId.Atk, 20)).Add(new StatMod(StatId.Hp, 50));
            if (ap > 0) lo.MountStats.Add(new StatMod(StatId.AlienPower, ap));
            var a = new CombatAlien { AlienTypeId = "a", Name = "A" };
            a.Stats.Add(new StatMod(StatId.Hp, 300)).Add(new StatMod(StatId.Atk, 30)).Add(new StatMod(StatId.Speed, 90));
            a.SkillIds.Add("ask_voidmaw_1");
            lo.Aliens.Add(a);
            var setup = new BattleSetup();
            setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, null));
            setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "magma_slug", 2));
            var r = BattleSimulator.Simulate(setup, c, new Rng(3UL));
            return r.Fighters.First(f => f.Role == CombatRole.Alien).DamageDealt.ToString();
        }
        Assert.True(long.Parse(Sig(20)) > long.Parse(Sig(0)));
    }

    // ---- old saves ----------------------------------------------------------------------------------------------------

    /// <summary>Removed state (the Salvage Yard's old run-loot %): a saved run that still carries it loads and finishes.</summary>
    [Fact]
    public void ASavedRun_WithTheRemovedLootPercent_StillLoads()
    {
        var e = RunTestKit.Engine(RunTestKit.Strong());
        var s = RunTestKit.StartRun(e);
        string json = JsonSerializer.Serialize(s, TestHelpers.Json);
        Assert.Contains("\"SkipNegativeEvents\":", json);
        json = json.Replace("\"SkipNegativeEvents\":", "\"ExtraLootPct\":25,\"SkipNegativeEvents\":");
        var loaded = JsonSerializer.Deserialize<GameState>(json, TestHelpers.Json)!;
        RunTestKit.AutoToEnd(e, ref loaded);
        Assert.True(loaded.Run.LastSummary!.Won);
    }
}
