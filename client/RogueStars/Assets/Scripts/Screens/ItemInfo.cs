using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Client.Screens
{
    /// <summary>One panel of an item's tooltip: a heading ("In battle") and what it does there.</summary>
    public sealed class InfoSection
    {
        public string Heading, Body;
        public InfoSection(string heading, string body) { Heading = heading; Body = body; }
    }

    /// <summary>
    /// What an alien, blueprint or part actually does, as tooltip panels (owner playtest 2026-12-02: no rarity line, no
    /// "+50 shards", the real benefits; an alien's combat and worker skills each get their own panel). Pure.
    /// </summary>
    public static class ItemInfo
    {
        public static List<InfoSection> Of(string kind, string id, ContentDb c, GameState s)
        {
            var list = new List<InfoSection>();
            if (c == null || id == null) return list;
            switch (kind)
            {
                case RewardKinds.Alien: Alien(list, id, c, s); break;
                case RewardKinds.Blueprint: Blueprint(list, id, c); break;
                case RewardKinds.Part: Part(list, id, c); break;
            }
            return list;
        }

        private static void Alien(List<InfoSection> list, string id, ContentDb c, GameState s)
        {
            var def = c.AlienType(id);
            if (def == null) return;
            OwnedAlien a = null;
            if (s != null) s.Aliens.Owned.TryGetValue(id, out a);
            var shown = a ?? new OwnedAlien { TypeId = id, Stars = 1 };
            var skill = c.Skill(AlienSystem.ArchetypeSkillId(c, shown));
            if (skill != null)
            {
                string name = BattlePlaybackScreen.AbilityName(skill.Id, def.Name, c);
                list.Add(new InfoSection("In battle · " + name, SkillText.Full(skill) + "\n<size=80%><color=#B9B4D8>" + Cap(AliensScreen.ActsText(AlienSystem.ActsEvery(c, shown))) + "</color></size>"));
            }
            var work = new List<string> { "+" + Fmt.Whole(AlienSystem.WorkPower(c, shown)) + "% production in the building it works in" };
            if (a != null)
                foreach (var t in a.Traits)
                {
                    var tr = c.AlienTrait(t);
                    if (tr != null && tr.Kind == AlienTraitKind.Work) work.Add(AliensScreen.TraitText(tr));
                }
            list.Add(new InfoSection("At work", string.Join("\n", work)));
        }

        private static void Blueprint(List<InfoSection> list, string id, ContentDb c)
        {
            var def = c.Blueprint(id);
            if (def == null) return;
            if (!string.IsNullOrEmpty(def.Description)) list.Add(new InfoSection("What it does", def.Description));
            if (def.Placement != null && !string.IsNullOrEmpty(def.Placement.Text)) list.Add(new InfoSection("Placement", def.Placement.Text));
            list.Add(new InfoSection("Building", def.Width + "×" + def.Height + " · " + def.WorkerSlots + (def.WorkerSlots == 1 ? " worker" : " workers")));
        }

        private static void Part(List<InfoSection> list, string id, ContentDb c)
        {
            if (!c.PartsConfig.Defs.TryGetValue(id, out var def)) return;
            var stats = new List<string>();
            foreach (var m in def.BaseStats)
                stats.Add(LaboratoryScreen.FullStatName(m.Stat) + " +" + (m.Percent != 0 ? Fmt.Pct(m.Percent) : WormScreen.StatText(m.Stat, m.Flat)));
            if (stats.Count > 0) list.Add(new InfoSection("Stats", string.Join("\n", stats)));
            var skills = new List<string>();
            foreach (var sid in def.SkillIds)
            {
                var sk = c.Skill(sid);
                if (sk != null) skills.Add("• " + SkillText.Full(sk));
            }
            if (skills.Count > 0) list.Add(new InfoSection(skills.Count == 1 ? "Skill" : "Skills", string.Join("\n", skills)));
        }

        private static string Cap(string t) => string.IsNullOrEmpty(t) ? t : char.ToUpperInvariant(t[0]) + t.Substring(1) + ".";
    }
}
