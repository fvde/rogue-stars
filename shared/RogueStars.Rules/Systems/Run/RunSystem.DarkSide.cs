using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    public sealed partial class ActiveRun
    {
        /// <summary>The Dark Side: this run's three modifiers (RunSystem.DarkSideModifierIds, drawn per player and level).</summary>
        public List<string> DarkMods = new List<string>();
    }

    /// <summary>
    /// The Dark Side's modifiers (docs/design/looping-path-and-dark-side.md §4.4): three per level, the same three every time a
    /// player plays that level, another player gets another three (seeded by the player id and the level id). Never two of one
    /// family, never an impossible pair (Content.DarkSideModifiers). They stay fixed (they do not grow with the level).
    /// </summary>
    public static partial class RunSystem
    {
        public const int DarkSideModifiersPerLevel = 3;

        /// <summary>The three modifiers of Dark Side level <paramref name="levelId"/> for this player (ids, in draw order).</summary>
        public static List<string> DarkSideModifierIds(GameState s, ContentDb c, string levelId)
        {
            var pool = DarkSideModifiers.All.FindAll(m => m.Built);
            var rng = new Rng(StableHash((s?.PlayerId ?? "") + "|" + levelId));
            for (int k = pool.Count - 1; k > 0; k--) { int j = rng.Range(0, k + 1); (pool[k], pool[j]) = (pool[j], pool[k]); }
            var picked = new List<string>();
            foreach (var m in pool)
            {
                if (picked.Count >= DarkSideModifiersPerLevel) break;
                if (picked.TrueForAll(p => DarkSideModifiers.Compatible(p, m.Id))) picked.Add(m.Id);
            }
            return picked;
        }

        private static ulong StableHash(string text)
        {
            ulong h = 1469598103934665603UL;
            foreach (char ch in text) { h ^= ch; h *= 1099511628211UL; }
            return h;
        }

        /// <summary>Whether the run carries the Dark Side modifier <paramref name="id"/>.</summary>
        public static bool Dark(ActiveRun run, string id) => run != null && run.DarkMods.Count > 0 && run.DarkMods.Contains(id);

        /// <summary>The run's level modifiers with the Dark Side's on top (Thick Skins, Danger Rising, No Healing).</summary>
        public static LevelModifiers Mods(ContentDb c, ActiveRun run)
        {
            var m = Level(c, run)?.Modifiers ?? new LevelModifiers();
            if (run == null || run.DarkMods.Count == 0) return m;
            return new LevelModifiers
            {
                EnemyAtkPct = m.EnemyAtkPct, EnemyHpPct = m.EnemyHpPct, AwakeningPct = m.AwakeningPct, Text = m.Text,
                EnemyDefPct = m.EnemyDefPct + (Dark(run, "thick_skins") ? 100 : 0),
                DangerPct = Dark(run, "danger_rising") ? (100 + m.DangerPct) * 2 - 100 : m.DangerPct,
                HealPct = Dark(run, "no_healing") ? -100 : m.HealPct,
            };
        }

        /// <summary>At the start of a Dark Side run (before its board): its three modifiers.</summary>
        private static void StartDarkSide(GameState s, ContentDb c, ActiveRun run)
        {
            run.DarkMods.Clear();
            if (run.Mode == RunMode.DarkSide) run.DarkMods.AddRange(DarkSideModifierIds(s, c, run.LevelId));
        }

        /// <summary>After the run's own setup: the modifiers that set the run up (the boss, run coins, rerolls).</summary>
        private static void DarkSideRunSetup(ActiveRun run)
        {
            if (run.DarkMods.Count == 0) return;
            if (Dark(run, "enraged_boss")) run.BossAtkPct += 50;
            if (Dark(run, "poverty")) run.CoinGainPct -= 50;
            if (Dark(run, "no_rerolls")) run.DraftRerolls = 0;
        }

        /// <summary>The board's Dark Side changes: No Shops (shops become plain tiles), Hazard Bloom (30 % more hazard tiles).</summary>
        private static void DarkSideBoard(ContentDb c, ActiveRun run, LevelDef level)
        {
            if (run.DarkMods.Count == 0) return;
            bool IsCat(RunTile t, TileCategory cat) => t.TileId != null && c.BoardTiles.TryGetValue(t.TileId, out var d) && d.Category == cat;
            var usedOnce = new HashSet<string>();
            if (Dark(run, "no_shops"))
                foreach (var t in run.Tiles)
                    if (IsCat(t, TileCategory.Shop))
                    {
                        t.TileId = RunBoard.PickPoolTile(c, level.TilePoolId, run.BoardRng, usedOnce, null, run);
                        for (int guard = 0; guard < 20 && IsCat(t, TileCategory.Shop); guard++) t.TileId = RunBoard.PickPoolTile(c, level.TilePoolId, run.BoardRng, usedOnce, null, run);
                        t.Fixed = false;
                    }
            if (Dark(run, "hazard_bloom"))
            {
                var hazards = new List<string>();
                var plain = new List<RunTile>();
                foreach (var t in run.Tiles)
                {
                    if (IsCat(t, TileCategory.Hazard)) hazards.Add(t.TileId);
                    else if (!t.Fixed && t.Id != 0 && (IsCat(t, TileCategory.Empty) || IsCat(t, TileCategory.Loot) || IsCat(t, TileCategory.Pickup))) plain.Add(t);
                }
                if (hazards.Count == 0)
                    foreach (var kv in c.BoardTiles) if (kv.Value.Category == TileCategory.Hazard) { hazards.Add(kv.Key); break; }
                int more = (int)Math.Ceiling(Math.Max(1, hazards.Count) * 0.3);
                for (int i = 0; i < more && plain.Count > 0 && hazards.Count > 0; i++)
                {
                    int k = run.BoardRng.Range(0, plain.Count);
                    plain[k].TileId = hazards[run.BoardRng.Range(0, hazards.Count)];
                    plain.RemoveAt(k);
                }
            }
        }

        /// <summary>More enemies in a fight: Swarm (+1 in a normal fight), Elite Ranks (an elite in a normal fight), Twin Lieutenants (minibosses in pairs).</summary>
        private static void DarkSideEnemies(ContentDb c, ActiveRun run, string kind, List<CombatantSpec> list, Func<string, double, CombatantSpec> build)
        {
            if (run.DarkMods.Count == 0 || list.Count == 0) return;
            var level = Level(c, run);
            var t = c.RunTuning;
            if (kind == "enemy")
            {
                if (Dark(run, "swarm") && level.EnemyPool.Count > 0) list.Add(build(level.EnemyPool[run.Rng.Range(0, level.EnemyPool.Count)], 0));
                if (Dark(run, "elite_ranks") && level.ElitePool.Count > 0) list.Add(build(level.ElitePool[run.Rng.Range(0, level.ElitePool.Count)], t.EliteBonusPct));
            }
            if ((kind == "miniboss" || kind == "ambush") && Dark(run, "twin_lieutenants"))
                list.Add(build(NextMiniboss(level, run), t.MinibossBonusPct + t.MinibossStepPct * run.MinibossesDefeated));
        }

        /// <summary>A battle's Dark Side: stats on the fighters, sidekicks removed, the simulator's own rules (BattleSetup.Dark).</summary>
        private static void DarkSideBattle(ContentDb c, ActiveRun run, BattleSetup setup, string kind)
        {
            if (run.DarkMods.Count == 0) return;
            void Player(StatId stat, double flat) { foreach (var p in setup.Player) p.Stats.Add(new StatMod(stat, flat)); }
            void Enemies(StatId stat, double flat) { foreach (var e in setup.Enemy) e.Stats.Add(new StatMod(stat, flat)); }
            if (Dark(run, "no_crit")) Player(StatId.CritChance, -10000);
            if (Dark(run, "no_combo")) Player(StatId.ComboChance, -10000);
            if (Dark(run, "no_counter")) { Player(StatId.CounterChance, -10000); Player(StatId.ParryChance, -10000); }
            if (Dark(run, "fireproof")) Player(StatId.FireDamage, -75);
            if (Dark(run, "grounded")) Player(StatId.LightningDamage, -75);
            if (Dark(run, "antidote")) Player(StatId.PoisonDamage, -75);
            if (Dark(run, "clotting")) Player(StatId.BleedDamage, -75);
            if (Dark(run, "thaw")) Player(StatId.IceDamage, -75);
            if (Dark(run, "elemental_chaos")) { var st = StrongestElement(c, run); if (st.HasValue) Player(st.Value, -50); }
            if (Dark(run, "no_healing")) Player(StatId.HealReceived, -100);
            if (Dark(run, "shieldbreaker")) Player(StatId.ShieldPower, -75);
            if (Dark(run, "vampires")) Enemies(StatId.LifeSteal, 25);
            if (Dark(run, "brittle")) Enemies(StatId.CritDamage, 30);
            if (Dark(run, "boss_regen")) foreach (var e in setup.Enemy) if (e.Role == CombatRole.Boss) e.Stats.Add(new StatMod(StatId.Regen, 5));
            if (Dark(run, "silenced_aliens")) setup.Player.RemoveAll(p => p.Role == CombatRole.Alien);
            if (Dark(run, "grounded_mount")) setup.Player.RemoveAll(p => p.Role == CombatRole.Mount);
            var worm = setup.Player.Find(p => p.Role == CombatRole.Worm);
            if (worm != null)
            {
                if (Dark(run, "no_hero_skill"))
                {
                    worm.HeroId = null;
                    worm.SkillIds.RemoveAll(id => c.Skill(id)?.Source == SkillSource.Hero);
                }
                if (Dark(run, "rage_drain")) { worm.StartRage = 0; worm.Stats.Add(new StatMod(StatId.RageGain, -75)); }
            }
            if (Dark(run, "doom_clock")) setup.RoundCap = setup.RoundCap > 0 ? Math.Min(setup.RoundCap, 12) : 12;
            var rules = new DarkBattleRules
            {
                EnemiesFirst = Dark(run, "first_strike"),
                WormBleedPct = Dark(run, "bloodletting") ? 10 : 0,
                EnemySecondWindPct = Dark(run, "second_wind") ? 30 : 0,
                EnemyDeathBlastPct = Dark(run, "explosive_deaths") ? 15 : 0,
                EnemyAtkPerRoundPct = Dark(run, "overgrowth") ? 5 : 0,
                EnemiesImmuneToSkip = Dark(run, "status_immunity"),
                EnemyThornsPct = Dark(run, "thorns") ? 20 : 0,
                WormStatusTurnsMult = Dark(run, "long_statuses") ? 2 : 1,
            };
            setup.Dark = rules;
        }

        /// <summary>The element stat of the run's strongest synergy (most skills of it), for Elemental Chaos; null without one.</summary>
        private static StatId? StrongestElement(ContentDb c, ActiveRun run)
        {
            var counts = new Dictionary<SkillFamily, int>();
            foreach (var id in run.Skills)
            {
                var s = c.Skill(id);
                if (s == null) continue;
                counts[s.Family] = (counts.TryGetValue(s.Family, out int n) ? n : 0) + 1;
            }
            StatId? best = null; int top = 0;
            foreach (var (fam, stat) in new[] { (SkillFamily.Fire, StatId.FireDamage), (SkillFamily.Ice, StatId.IceDamage), (SkillFamily.Lightning, StatId.LightningDamage),
                         (SkillFamily.Poison, StatId.PoisonDamage), (SkillFamily.Bleed, StatId.BleedDamage) })
                if (counts.TryGetValue(fam, out int n) && n > top) { top = n; best = stat; }
            return best;
        }

        /// <summary>Withering (each roll) and Bleeding Path (each tile passed): the worm loses a share of its max HP, never below 1.</summary>
        private static void DarkSideDrain(ActiveRun run, double pct)
        {
            if (run.WormMaxHp <= 0) return;
            run.WormHp = Math.Max(1, run.WormHp - run.WormMaxHp * pct / 100.0);
        }

        /// <summary>Cursed Loot: a chest also adds a curse, −10 % of ATK, DEF or HP for the rest of the run.</summary>
        private static void DarkSideCurse(ContentDb c, ActiveRun run)
        {
            var stats = new[] { StatId.Atk, StatId.Def, StatId.Hp };
            run.RunStats.Add(new StatMod(stats[run.Rng.Range(0, stats.Length)], 0, -10));
            RefreshMaxHp(c, run);
        }

        /// <summary>Reversed Draft: a draft offers two skills, not three.</summary>
        private static void DarkSideDraft(ActiveRun run)
        {
            if (Dark(run, "narrow_draft") && run.DraftOffer.Count > 2) run.DraftOffer.RemoveRange(2, run.DraftOffer.Count - 2);
        }
    }
}
