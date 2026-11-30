using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Content
{
    /// <summary>
    /// Laboratory tree (owner, 2026-11-30): stat nodes give only ATK, DEF and HP (plus the element damage nodes); the "fancy"
    /// stats (crit, counter, dodge, combo, damage reduction, shield power, rage gain, status chance, boss damage, loot luck, alien
    /// and mount power) are gone. 60 ATK / DEF / HP nodes, 20 per stat in two chains of ten tiers each, add up to +200% of each
    /// stat when maxed (+1% per level at tiers 1–3, +2% at tiers 4–7, +3% at tiers 8–10). Skill nodes put skills into the run
    /// draft pool and upgrade them; they hang off the stat chains of their branch. A node unlocks once one (any) or every (all)
    /// prerequisite has level 1. Research cost and time depend on the node's tier and its next level (<see cref="LabTuningDef"/>);
    /// a node's tier is its depth (1 + the deepest prerequisite's tier, ContentValidation checks it).
    /// </summary>
    public sealed partial class ContentDb
    {
        public readonly Dictionary<string, LabResearchDef> LabResearch = new Dictionary<string, LabResearchDef>();
        public readonly LabTuningDef LabTuning = new LabTuningDef();

        public LabResearchDef LabNode(string id) => id != null && LabResearch.TryGetValue(id, out var d) ? d : null;

        /// <summary>Stat tiers (depth) of the ATK / DEF / HP chains.</summary>
        public const int LabStatTiers = 10;

        /// <summary>Percent of ATK / DEF / HP per level of a stat node at a tier (1-based): 1 / 2 / 3 (maxed tree: +200% each).</summary>
        public static int LabStatPctPerLevel(int tier) => tier <= 3 ? 1 : tier <= 7 ? 2 : 3;

        /// <summary>Node names of the ATK / DEF / HP chains: index 2·(tier − 1) is chain A, +1 chain B.</summary>
        private static readonly string[] LabAtkNames =
        {
            "Servo Muscles", "Claw Honing", "Hyper Servos", "Mandible Drills", "Fang Alloy", "Strike Calculus", "Kinetic Coils", "Barb Lattice",
            "Myofiber Weave", "Impact Matrix", "Rending Edge", "Overdrive Sinew", "Ion Talons", "Torque Engine", "Plasma Fangs", "Shock Pistons",
            "Nova Muscle", "Rift Blades", "Titan Servos", "Apex Predator",
        };
        private static readonly string[] LabDefNames =
        {
            "Chitin Plating", "Scale Mesh", "Neutron Shell", "Carapace Weave", "Ablative Skin", "Kinetic Buffers", "Crystal Scutes", "Bastion Layers",
            "Graphene Hide", "Deflector Ridges", "Phase Armor", "Diamond Shell", "Hardlight Plates", "Fortress Frame", "Null Plating", "Aegis Lattice",
            "Star Iron Hide", "Void Bulwark", "Event Horizon", "Unbreakable",
        };
        private static readonly string[] LabHpNames =
        {
            "Dense Tissue", "Blood Reserves", "Regenerative Mesh", "Vital Sacs", "Marrow Forge", "Second Heart", "Stem Weave", "Living Armor",
            "Cell Bloom", "Hydra Tissue", "Endless Pulse", "Titan Marrow", "Phoenix Cells", "Deep Vitality", "Lifewell", "Ironblood",
            "Undying Core", "Star Heart", "Eternal Coil", "Immortal Worm",
        };

        /// <summary>Id of a stat-chain node: lab_atk_1 … lab_atk_20 (tier t holds 2t − 1 (chain A) and 2t (chain B)).</summary>
        public static string LabStatId(string key, int tier, int chain) => "lab_" + key + "_" + (2 * (tier - 1) + chain + 1);

        private void RunBuildLabSkills()
        {
            const string Off = "offense", Def = "defense", Vit = "vitality", Ele = "elements", Cmd = "command";
            LabPrereq[] Any(params string[] ids) { var l = new LabPrereq[ids.Length]; for (int i = 0; i < ids.Length; i++) l[i] = new LabPrereq(ids[i], 1); return l; }

            // ---- the ATK / DEF / HP chains: two chains of ten tiers per stat, each node needs the one above it at level 1 ----
            foreach (var (key, stat, branch, names) in new[] { ("atk", StatId.Atk, Off, LabAtkNames), ("def", StatId.Def, Def, LabDefNames), ("hp", StatId.Hp, Vit, LabHpNames) })
                for (int tier = 1; tier <= LabStatTiers; tier++)
                    for (int chain = 0; chain < 2; chain++)
                        LabStat(LabStatId(key, tier, chain), names[2 * (tier - 1) + chain], branch, tier, stat, LabStatPctPerLevel(tier),
                            tier == 1 ? null : Any(LabStatId(key, tier - 1, chain)), false);
            string Atk(int tier, int chain = 0) => LabStatId("atk", tier, chain);
            string Dfn(int tier, int chain = 0) => LabStatId("def", tier, chain);
            string Hp(int tier, int chain = 0) => LabStatId("hp", tier, chain);

            // The signature packages are gone (biome design, 2026-11-28): signatures unlock by campaign level (CampaignDef.SignatureUnlocks).
            // Each synergy's lab skill nodes (Chain Strikes, Frost Nova, Overload, Knockout, Bulwark, Pack Tactics) hang off the
            // neighbouring stat nodes and need that synergy's level unlock (RequiresFeature; Combo is a start synergy: none).
            LabResearchDef Gate(string id, string feature) { var d = LabResearch[id]; d.RequiresFeature = feature; return d; }

            // ---- offense: skills beside the ATK chains ----
            RunLab("res_eagle_eye", "Eagle Eye", true, SkillFamily.None, Rarity.Rare, Off, 1, null, false, (b, lv) =>
                b.Desc("+crit chance and crit damage.").Stat(StatId.CritChance, 8 + 2 * lv).Stat(StatId.CritDamage, 10 + 5 * lv));
            RunLab("res_chain_strikes", "Chain Strikes", true, SkillFamily.Combo, Rarity.Rare, Off, 3, Any("res_eagle_eye", Atk(2)), false, (b, lv) =>
                b.Desc("+combo chance.").Stat(StatId.ComboChance, 5 + 5 * lv));
            RunLab("res_bloodletting", "Bloodletting", false, SkillFamily.Bleed, Rarity.Rare, Off, 5, Any("res_chain_strikes", Atk(4)), false, (b, lv) =>
                b.Desc("Rage attacks cut deep and bleed.").On(TriggerKind.OnRageAttack, EffectKind.Damage, 40 + 10 * lv, TargetKind.Enemy)
                 .Status(TriggerKind.OnRageAttack, 100, StatusId.Bleed, 2));
            // Mythic unlock (owner, 2026-11-26): a capstone of the offense branch. Shatter's battle-long stacks (owner: reset every
            // battle, max 15) count the worm's hits and its aliens' hits on a frozen enemy; offered only with a Freeze source.
            LabMythic("res_shatter", "Shatter", SkillFamily.Ice, Off, 6, new[] { new LabPrereq(Atk(5), 1), new LabPrereq("res_frost_nova", 1) }, b =>
                b.Needs("freeze").Desc("Every blow on the ice makes you stronger.")
                 .Add(Tg(TriggerKind.OnHit, EffectKind.BuffStat, target: TargetKind.Self, @if: "has:Freeze", param: "stack:15", stat: new StatMod(StatId.Atk, 0, 10)))
                 .Add(Tg(TriggerKind.OnSidekickHit, EffectKind.BuffStat, target: TargetKind.Self, @if: "has:Freeze", param: "stack:15", stat: new StatMod(StatId.Atk, 0, 10)))
                 .Text("Each hit by you or an alien on a frozen enemy: +{b0}% ATK this battle (max 15 stacks)."));

            // ---- defense: skills beside the DEF chains ----
            RunLab("res_second_wind", "Second Wind", true, SkillFamily.None, Rarity.Rare, Def, 1, null, false, (b, lv) =>
                b.Desc("Below 30% HP: heal (overheal becomes a shield).").On(TriggerKind.OnLowHp, EffectKind.Heal, 20 + 5 * lv, TargetKind.Self, 100, 0, "overheal_shield"));
            // CC pass (owner): Retaliation → Knockout (ids kept): only the stun, 10% → 15% → 20% in-run at research I, research V
            // 14% → 21% → 28%; one of the two Commons allowed to crowd-control (ContentValidationTests)
            RunLab("res_retaliation", "Knockout", false, SkillFamily.Counter, Rarity.Rare, Def, 3, Any("res_second_wind", Dfn(2)), false, (b, lv) =>
                b.Desc("Counterattacks may stun.")
                 .Add(Tg(TriggerKind.OnCounter, EffectKind.ApplyStatus, status: StatusId.Stun, chance: 9 + lv, step: (9 + lv) / 2.0))
                 .Text("Counterattacks: {c0}% chance to stun."));
            RunLab("res_bulwark", "Bulwark Protocol", false, SkillFamily.Counter, Rarity.Epic, Def, 5, Any("res_retaliation", Dfn(4)), false, (b, lv) =>
                b.Desc("Battle start: a shield; counters may refresh it.").On(TriggerKind.OnBattleStart, EffectKind.Shield, 6 + 4 * lv, TargetKind.Self)
                 .On(TriggerKind.OnCounter, EffectKind.Shield, 2 * lv, TargetKind.Self, 50)); // parry removed: was on parry

            // ---- elements: element skills and the element damage nodes (the only non-ATK/DEF/HP stat nodes) ----
            RunLab("res_burning_soul", "Burning Soul", false, SkillFamily.Fire, Rarity.Epic, Ele, 1, null, false, (b, lv) =>
                b.Desc("Battle start: heat all enemies.").Status(TriggerKind.OnBattleStart, 100, StatusId.Heat, 1 + lv, TargetKind.AllEnemies));
            // CC pass (owner): a critical rage attack casts Frost Nova; research and in-run levels raise its damage, never the freeze
            RunLab("res_frost_nova", "Frost Nova", false, SkillFamily.Ice, Rarity.Epic, Ele, 1, null, false, (b, lv) =>
                b.Desc("A critical rage attack casts Frost Nova.")
                 .Add(Tg(TriggerKind.OnRageAttack, EffectKind.ApplyStatus, target: TargetKind.AllEnemies, @if: "rage_crit", status: StatusId.Freeze, grow: GrowKind.Fixed))
                 .Add(Tg(TriggerKind.OnRageAttack, EffectKind.Damage, 50 + 10 * lv, TargetKind.AllEnemies, "rage_crit"))
                 .Text("If your rage attack crits, cast Frost Nova: Freeze all enemies and deal {v1}% ATK to each."));
            RunLab("res_overload", "Overload", false, SkillFamily.Lightning, Rarity.Epic, Ele, 2, Any("res_burning_soul", "res_frost_nova"), false, (b, lv) =>
                b.Desc("Crits shock all enemies.").Status(TriggerKind.OnCrit, 40 + 10 * lv, StatusId.Shock, 1, TargetKind.AllEnemies));
            LabElementStat("lab_thermal_mastery", "Thermal Mastery", 2, new[] { StatId.FireDamage, StatId.IceDamage }, Any("res_burning_soul", "res_frost_nova"));
            LabElementStat("lab_volatile_mastery", "Volatile Mastery", 2, new[] { StatId.LightningDamage, StatId.PoisonDamage, StatId.BleedDamage }, Any("res_burning_soul", "res_frost_nova"));
            RunLab("res_toxic_cloud", "Fallout Cloud", false, SkillFamily.Poison, Rarity.Rare, Ele, 3, Any("res_overload", "lab_thermal_mastery", "lab_volatile_mastery"), false, (b, lv) =>
                b.Desc("Dodging releases radiation.").Status(TriggerKind.OnDodge, 100, StatusId.Poison, lv, TargetKind.AllEnemies).Stat(StatId.Dodge, 3 * lv));
            LabElementStat("lab_elemental_mastery", "Elemental Mastery", 4, new[] { StatId.FireDamage, StatId.IceDamage, StatId.LightningDamage, StatId.PoisonDamage, StatId.BleedDamage },
                Any("res_toxic_cloud"));
            RunLab("res_elemental_storm", "Elemental Storm", false, SkillFamily.None, Rarity.Legendary, Ele, 5,
                new[] { new LabPrereq("lab_elemental_mastery", 1), new LabPrereq(Atk(4, 1), 1) }, true, (b, lv) =>
                b.Desc("Each round: may heat, shock and irradiate all enemies.")
                 .Status(TriggerKind.OnRoundStart, 30 + 10 * lv, StatusId.Heat, 1, TargetKind.AllEnemies)
                 .Status(TriggerKind.OnRoundStart, 30 + 10 * lv, StatusId.Shock, 1, TargetKind.AllEnemies)
                 .Status(TriggerKind.OnRoundStart, 30 + 10 * lv, StatusId.Poison, 1 + lv / 2, TargetKind.AllEnemies));
            // Mythic unlock (owner, 2026-11-26): a capstone beside Elemental Storm. Plague counts the stacks of each status the player
            // side inflicts while the run owns it (ActiveRun.PlagueStacks, run-scoped); every 20 of one status give every enemy of
            // the run's later battles one opening stack of it (RunSystem.PlagueOpening).
            LabMythic("res_plague", "Plague", SkillFamily.None, Ele, 5,
                new[] { new LabPrereq("lab_elemental_mastery", 1), new LabPrereq(Hp(4, 1), 1) }, b =>
                b.Desc("Every affliction spreads to the next fight.")
                 .Add(Tg(TriggerKind.Passive, EffectKind.Rule, 20, TargetKind.Self, param: "plague"))
                 .Text("Every {v0} stacks of a status you inflict: later enemies of this run begin with 1 more stack of it."));

            // ---- command: the squad skills ----
            RunLab("res_pack_tactics", "Pack Tactics", false, SkillFamily.AlienSynergy, Rarity.Epic, Cmd, 1, null, false, (b, lv) =>
                b.Desc("Sidekicks +power; each sidekick action gives the worm rage.").Stat(StatId.AlienPower, 15 * lv)
                 .On(TriggerKind.OnSidekickAct, EffectKind.GainRage, 5 + 5 * lv, TargetKind.Worm));
            // Treasure Sense and Drone Bay were removed in the skill tuning pass; Lucky Dice needs Pack Tactics or the first HP node.
            RunLab("res_lucky_dice", "Lucky Dice", false, SkillFamily.None, Rarity.Legendary, Cmd, 2, Any("res_pack_tactics", Hp(1, 1)), false, (b, lv) =>
                b.Desc("Rolls may grant an extra die next roll.").Board(TriggerKind.OnRoll, EffectKind.ExtraDice, 1, null, 10 + 10 * lv));

            Gate("res_frost_nova", Features.SignatureIce);
            Gate("res_overload", Features.SignatureLightning);
            Gate("res_retaliation", Features.SignatureCounter);
            Gate("res_bulwark", Features.SignatureCounter);
            Gate("res_pack_tactics", Features.SignatureAlien);
        }

        /// <summary>Research levels per laboratory node.</summary>
        public const int LabLevels = 5;

        private LabResearchDef NewLabNode(string id, string name, LabNodeKind kind, string branch, int tier, LabPrereq[] requires, bool requireAll, bool isDefault)
        {
            var def = new LabResearchDef { Id = id, Name = name, Kind = kind, Branch = branch, Tier = tier, RequireAll = requireAll, DefaultResearched = isDefault };
            if (requires != null) def.Requires.AddRange(requires);
            LabResearch[def.Id] = def;
            return def;
        }

        /// <summary>Skill node: level 1 unlocks the skill into the draft pool, each level swaps in an upgraded version.</summary>
        private void RunLab(string researchId, string name, bool isDefault, SkillFamily family, Rarity rarity, string branch, int tier,
            LabPrereq[] requires, bool requireAll, Action<RunSkillBuilder, int> fill)
        {
            var def = NewLabNode(researchId, name, LabNodeKind.Skill, branch, tier, requires, requireAll, isDefault);
            string baseId = "lab_" + researchId.Substring(4);
            string[] numerals = { "", " II", " III", " IV", " V" };
            for (int lv = 1; lv <= LabLevels; lv++)
            {
                string sid = lv == 1 ? baseId : baseId + "_" + lv;
                // the tier is fixed per skill (owner decision): research levels raise its numbers, never its tier
                var b = RunSkill(sid, name + numerals[lv - 1], family, rarity, SkillSource.Laboratory);
                fill(b, lv);
                def.Levels.Add(new LabLevelDef { SkillId = sid });
            }
            def.Description = Skills[baseId].Description;
        }

        /// <summary>
        /// Mythic node (owner, 2026-11-26): one research level puts a Mythic (Laboratory source) into the run's Mythic choice pool
        /// (RunDraft.IsMythicEligible via CombatLoadout.DraftPoolSkillIds); Mythics never level, so the node has one level, like a
        /// package. Capstone placement: two prerequisites (all), each at level 1.
        /// </summary>
        private void LabMythic(string researchId, string name, SkillFamily family, string branch, int tier, LabPrereq[] requires, Action<RunSkillBuilder> fill)
        {
            var def = NewLabNode(researchId, name, LabNodeKind.Skill, branch, tier, requires, true, false);
            string sid = "lab_" + researchId.Substring(4);
            var b = RunSkill(sid, name, family, Rarity.Mythic, SkillSource.Laboratory);
            fill(b);
            def.Levels.Add(new LabLevelDef { SkillId = sid });
            def.Description = "Mythic: " + Skills[sid].Description;
        }

        /// <summary>Stat node (ATK / DEF / HP): level n gives n × <paramref name="pctPerLevel"/> percent of the stat.</summary>
        private void LabStat(string id, string name, string branch, int tier, StatId stat, int pctPerLevel, LabPrereq[] requires, bool requireAll)
        {
            var def = NewLabNode(id, name, LabNodeKind.Stat, branch, tier, requires, requireAll, false);
            for (int lv = 1; lv <= LabLevels; lv++)
                def.Levels.Add(new LabLevelDef { Stats = { new StatMod(stat, 0, pctPerLevel * lv) } });
            def.Description = "+" + pctPerLevel + "% " + SkillText.StatName(stat) + " per level (max +" + pctPerLevel * LabLevels + "%).";
        }

        /// <summary>Element stat node: +2% per level to several element damage stats.</summary>
        private void LabElementStat(string id, string name, int tier, StatId[] stats, LabPrereq[] requires)
        {
            var def = NewLabNode(id, name, LabNodeKind.Stat, "elements", tier, requires, false, false);
            for (int lv = 1; lv <= LabLevels; lv++)
            {
                var level = new LabLevelDef();
                foreach (var st in stats) level.Stats.Add(new StatMod(st, 2 * lv)); // points (a % of a zero base would be nothing)
                def.Levels.Add(level);
            }
            def.Description = "+2% " + string.Join("/", Array.ConvertAll(stats, x => x.ToString())) + " per level (max +10%).";
        }
    }
}
