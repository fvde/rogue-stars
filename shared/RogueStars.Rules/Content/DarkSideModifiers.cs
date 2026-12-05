using System;
using System.Collections.Generic;

namespace RogueStars.Rules.Content
{
    /// <summary>One Dark Side modifier (docs/design/looping-path-and-dark-side.md §4.4, the owner-reviewed list).</summary>
    [Serializable]
    public sealed class DarkModifierDef
    {
        /// <summary>The design list's number (1–52; the dropped ones are gaps).</summary>
        public int No;
        public string Id;
        public string Name;
        public string Effect;
        /// <summary>Never two of one family in a level's three.</summary>
        public string Family;
        /// <summary>False: not playable yet, never drawn.</summary>
        public bool Built = true;
    }

    /// <summary>The Dark Side's modifier list and the pairs that would make a level impossible by design.</summary>
    public static class DarkSideModifiers
    {
        public static readonly List<DarkModifierDef> All = new List<DarkModifierDef>
        {
            M(1, "no_crit", "No Critical Hits", "The worm's side cannot crit", "tricks"),
            M(2, "no_combo", "No Combos", "Combo never triggers", "tricks"),
            M(3, "no_counter", "No Counters", "Counter never triggers", "tricks"),
            M(4, "fireproof", "Fireproof", "−75% Fire damage dealt", "synergy"),
            M(5, "grounded", "Grounded", "−75% Lightning damage dealt", "synergy"),
            M(6, "antidote", "Antidote", "−75% Poison / Radiation damage dealt", "synergy"),
            M(7, "clotting", "Clotting", "−75% Bleed damage dealt", "synergy"),
            M(8, "thaw", "Thaw", "−75% Ice damage dealt", "synergy"),
            M(9, "bloodletting", "Bloodletting", "The worm loses 10% of its max HP every turn", "drain"),
            M(10, "withering", "Withering", "The worm loses 5% max HP every roll on the board", "drain"),
            M(11, "no_healing", "No Healing", "All healing on the worm's side −100%", "heal"),
            M(13, "glass_worm", "Glass Worm", "Worm ATK +40%, worm HP −50%", "worm_body"),
            M(14, "thick_skins", "Thick Skins", "Enemy DEF +100%", "enemy_body"),
            M(15, "swarm", "Swarm", "One more enemy in every normal fight", "numbers"),
            M(16, "elite_ranks", "Elite Ranks", "Every normal fight has an elite", "numbers"),
            M(17, "twin_lieutenants", "Twin Lieutenants", "Minibosses come in pairs", "numbers"),
            M(19, "enraged_boss", "Enraged Boss", "Boss ATK +50%", "boss"),
            M(20, "boss_regen", "Boss Regeneration", "The boss heals 5% of its HP every turn", "boss"),
            M(21, "first_strike", "First Strike", "Enemies always act first in the first round", "tempo"),
            M(24, "silenced_aliens", "Silenced Aliens", "The aliens do not act in battle", "squad"),
            M(25, "grounded_mount", "Grounded Mount", "The mount gives no stats and does not act", "squad"),
            M(26, "no_hero_skill", "No Hero Skill", "The hero's ability is off", "squad"),
            M(27, "rage_drain", "Rage Drain", "The worm starts every fight with 0 rage and gains rage 75% slower", "rage"),
            M(28, "shieldbreaker", "Shieldbreaker", "Shields on the worm's side −75%", "shield"),
            M(29, "thorns", "Thorns", "Enemies reflect 20% of the damage they take", "enemy_sustain"),
            M(30, "vampires", "Vampires", "Enemies heal 25% of the damage they deal", "enemy_sustain"),
            M(31, "explosive_deaths", "Explosive Deaths", "A dying enemy deals 15% of its max HP to the worm", "enemy_sustain"),
            M(32, "second_wind", "Second Wind", "Enemies revive once at 30% HP", "enemy_sustain"),
            M(33, "bleeding_path", "Bleeding Path", "Every tile the worm passes over costs 2% HP", "drain"),
            M(34, "hazard_bloom", "Hazard Bloom", "30% more hazard tiles on the path", "board"),
            M(35, "no_shops", "No Shops", "The path has no shops", "shop"),
            M(36, "pricey", "Pricey", "Shop prices +100%", "shop"),
            M(37, "poverty", "Poverty", "Run coins −50%", "coins"),
            M(38, "fog", "Fog", "The next tiles' contents stay hidden until the worm is next to them", "vision"),
            M(41, "narrow_draft", "Reversed Draft", "Skill drafts offer 2 options instead of 3", "draft"),
            M(42, "no_rerolls", "No Rerolls", "Drafts and shops cannot be rerolled", "draft"),
            M(43, "cursed_loot", "Cursed Loot", "Every chest also adds a curse (a −10% stat)", "loot"),
            M(44, "danger_rising", "Danger Rising", "Danger grows twice as fast", "danger"),
            M(45, "elemental_chaos", "Elemental Chaos", "Enemies resist the worm's strongest synergy by 50%", "synergy"),
            M(46, "status_immunity", "Status Immunity", "Enemies cannot be stunned or frozen", "status"),
            M(47, "long_statuses", "Long Statuses", "Debuffs on the worm last twice as long", "status"),
            M(48, "brittle", "Brittle", "The worm takes +30% damage from crits", "worm_body"),
            M(49, "overgrowth", "Overgrowth", "Enemies gain +5% ATK every round", "enemy_body"),
            M(50, "doom_clock", "Doom Clock", "A fight not won in 12 rounds is lost", "clock"),
            M(51, "mirror_match", "Mirror Match", "Enemies copy the worm's signature effect", "mirror", built: false),
            M(52, "lights_out", "Lights Out", "The board is dark: only the 3 tiles ahead are visible", "vision"),
        };

        /// <summary>Pairs that make a level impossible by design (owner review: e.g. No Healing with Bloodletting).</summary>
        public static readonly List<(string a, string b)> Incompatible = new List<(string, string)>
        {
            ("no_healing", "bloodletting"), ("no_healing", "withering"), ("no_healing", "bleeding_path"),
            ("glass_worm", "bloodletting"), ("glass_worm", "explosive_deaths"),
            ("doom_clock", "second_wind"), ("doom_clock", "thick_skins"),
            ("no_shops", "poverty"), ("pricey", "poverty"),
        };

        public static DarkModifierDef Get(string id) => All.Find(m => m.Id == id);

        public static bool Compatible(string a, string b)
        {
            var ma = Get(a); var mb = Get(b);
            if (ma == null || mb == null || ma.Family == mb.Family) return false;
            foreach (var (x, y) in Incompatible) if (x == a && y == b || x == b && y == a) return false;
            return true;
        }

        private static DarkModifierDef M(int no, string id, string name, string effect, string family, bool built = true) =>
            new DarkModifierDef { No = no, Id = id, Name = name, Effect = effect, Family = family, Built = built };
    }
}
