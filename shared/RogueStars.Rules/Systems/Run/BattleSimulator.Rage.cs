using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    internal sealed partial class Fighter
    {
        /// <summary>Bulwark Retort: the turn number it was used on; every hit is countered until the fighter's next turn.</summary>
        public int RetortTurn;
    }

    /// <summary>
    /// Rage attacks (owner review "Rage Attacks" rev 2, ContentDb.RageAttacks): the hits of the fighter's rage attack. Damage is
    /// "X% ATK" through the rage style (Slam 200%), so mult = X / that %; every hit is a rage hit, the Arcs are Arc hits. The caller
    /// (RageAttack) fires OnRageAttack once on the first target with the returned damage.
    /// </summary>
    internal sealed partial class BattleSim
    {
        private const int RetortShieldPct = 15, FlurryHits = 5, StormJumps = 2, StormShock = 2, BloomRadiation = 5, NovaHeat = 3;
        private const double FlurryPct = 50, StormArcPct = 50, HivePct = 150, EchoPct = 50, HarvestPerStack = 20, HarvestHealPct = 2, EchoRefund = 25;

        /// <summary>The fighter's rage attack on <paramref name="target"/>; returns the first hit's damage.</summary>
        private double RageMoves(Fighter f, Fighter target, int counterDepth, double mult)
        {
            string id = f.Spec != null ? f.Spec.RageAttackId : null;
            var cast = Log(BattleAction.RageCast, f, target, 0);
            if (cast != null) cast.SkillId = string.IsNullOrEmpty(id) ? ContentDb.RageSlamId : id;
            double style = Math.Max(1, StylePct(f.Spec != null ? f.Spec.Style : AttackStyle.Slam, AttackKind.Rage));
            double Pct(double pct) => mult * pct / style;
            switch (id)
            {
                case "supernova_burst":
                {
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(200));
                    foreach (var o in Enemies(f)) { if (Over || !f.Alive) break; if (o != target) Attack(f, o, AttackKind.Rage, 1, Pct(200)); }
                    foreach (var o in Enemies(f)) { if (Over) break; ApplyStatus(f, o, StatusId.Heat, NovaHeat, 0, id); }
                    return first;
                }
                case "glacier_lance":
                {
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(200));
                    foreach (var o in Enemies(f))
                    {
                        if (Over) break;
                        if (o.Role == CombatRole.Boss) { AddRage(o, -20, true); var be = Log(BattleAction.GainRage, f, o, -20); if (be != null) be.SkillId = id; continue; }
                        ApplyStatus(f, o, StatusId.Freeze, 1, 0, id);
                    }
                    return first;
                }
                case "storm_chain":
                {
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(200));
                    if (target.Alive) ApplyStatus(f, target, StatusId.Shock, StormShock, 0, id);
                    int jumps = 0;
                    foreach (var o in Enemies(f))
                    {
                        if (Over || !f.Alive || jumps >= StormJumps) break;
                        if (o == target) continue;
                        jumps++;
                        Attack(f, o, AttackKind.Arc, 1, mult * StormArcPct / Math.Max(1, StylePct(f.Spec.Style, AttackKind.Arc)));
                        if (o.Alive) ApplyStatus(f, o, StatusId.Shock, StormShock, 0, id);
                    }
                    return first;
                }
                case "fallout_bloom":
                {
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(200));
                    if (target.Alive) ApplyStatus(f, target, StatusId.Poison, BloomRadiation, 0, id);
                    foreach (var o in Enemies(f))
                    {
                        if (Over) break;
                        var st = o.Status(StatusId.Poison);
                        if (st != null && T.Statuses.TryGetValue(StatusId.Poison, out var sd) && sd.DotAtkPct > 0 && TickOk(o, StatusId.Poison)) TickOne(o, st, sd, 1, id);
                    }
                    return first;
                }
                case "crimson_harvest":
                {
                    var bleed = target.Status(StatusId.Bleed);
                    int stacks = bleed != null ? bleed.Stacks : 0;
                    if (bleed != null)
                    {
                        target.Statuses.Remove(bleed);
                        var re = Log(BattleAction.StatusRemoved, f, target, stacks);
                        if (re != null) { re.Status = StatusId.Bleed; re.Stacks = 0; re.SkillId = id; }
                    }
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(200) * (1 + stacks * HarvestPerStack / 100.0));
                    if (stacks > 0 && f.Alive && !Over) Heal(f, f, f.MaxHp * HarvestHealPct / 100.0 * stacks, BattleAction.Heal, id, false);
                    return first;
                }
                case "cyclone_flurry":
                {
                    // every hit can chain one combo strike; the combo chance decays with each strike that fires (as a chain does)
                    double first = 0;
                    double p = CombatMath.Clamp(ShutDown(f) ? 0 : f.S(StatId.ComboChance), 0, 95) / 100.0;
                    for (int i = 0; i < FlurryHits && !Over && f.Alive; i++)
                    {
                        var list = Enemies(f);
                        if (list.Count == 0) break;
                        var tg = i == 0 && target.Alive ? target : list[R.Range(0, list.Count)];
                        double d = Attack(f, tg, AttackKind.Rage, i == 0 ? counterDepth : 1, Pct(FlurryPct));
                        if (i == 0) first = d;
                        if (Over || !f.Alive || p <= 0 || !R.Chance(p)) continue;
                        var ct = tg.Alive ? tg : DefaultTarget(f);
                        if (ct == null) continue;
                        f.ComboStrikes++;
                        f.ComboThisTurn = true;
                        double cd = Attack(f, ct, AttackKind.Combo, 0);
                        Fire(f, TriggerKind.OnCombo, ct, StatusId.None, cd);
                        p *= T.ChainDecay;
                    }
                    return first;
                }
                case "bulwark_retort":
                {
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(200));
                    if (f.Alive && !Over)
                    {
                        double amt = f.MaxHp * RetortShieldPct / 100.0 * (1 + f.S(StatId.ShieldPower) / 100.0);
                        f.Shield += amt;
                        var se = Log(BattleAction.Shield, f, f, amt);
                        if (se != null) se.SkillId = id;
                        f.RetortTurn = f.Turns;
                    }
                    return first;
                }
                case "hive_call":
                {
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(HivePct));
                    // every sidekick acts at once; its charge resets as if it had acted on its own
                    foreach (var k in new List<Fighter>(F))
                    {
                        if (Over || !f.Alive) break;
                        if (k.Side != f.Side || !k.Alive || !k.Sidekick) continue;
                        k.Charge = 0;
                        SidekickAct(k, true);
                    }
                    return first;
                }
                case "echo_rewind":
                {
                    double first = Attack(f, target, AttackKind.Rage, counterDepth, Pct(200));
                    if (!Over && f.Alive && f.EchoDepth < MaxEchoDepth)
                    {
                        var tg = target.Alive ? target : DefaultTarget(f);
                        if (tg != null)
                        {
                            var e = Log(BattleAction.Echo, f, tg, 0);
                            if (e != null) e.SkillId = id;
                            f.ExtraDepth++; f.EchoDepth++;
                            try
                            {
                                double ed = Attack(f, tg, AttackKind.Rage, 1, Pct(200) * EchoPct / 100.0 * Math.Max(0, 1 + f.S(StatId.EchoDamage) / 100.0));
                                if (!Over && f.Alive) Fire(f, TriggerKind.OnEcho, tg, StatusId.None, ed);
                            }
                            finally { f.ExtraDepth--; f.EchoDepth--; }
                        }
                    }
                    if (f.Alive && !Over)
                    {
                        AddRage(f, EchoRefund);
                        var ge = Log(BattleAction.GainRage, f, f, EchoRefund);
                        if (ge != null) ge.SkillId = id;
                    }
                    return first;
                }
                default: // Rage Slam: today's single rage hit (200% for the worm's neutral style)
                    return Attack(f, target, AttackKind.Rage, counterDepth, mult);
            }
        }

        /// <summary>The living, targetable enemies of <paramref name="f"/> (front first).</summary>
        private List<Fighter> Enemies(Fighter f)
        {
            var list = new List<Fighter>();
            foreach (var o in F) if (o.Side != f.Side && o.Alive && o.Targetable) list.Add(o);
            return list;
        }
    }
}
