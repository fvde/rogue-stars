using System.Collections.Generic;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The art of a skill's tile: its own icon (Art/Skills/&lt;id&gt;), else the art of what carries it (owner 2026-12-02: the battle strip
    /// showed blank tiles for gear skills such as Cinder Crown's): the part's icon, the alien, the mount, the hero. Null when none
    /// (Laboratory skills and the Ice signature wait for their icons: tools/art missing_skill_icons).
    /// </summary>
    public static class SkillArt
    {
        private static ContentDb _indexed;
        private static readonly Dictionary<string, Reward> Carrier = new Dictionary<string, Reward>();

        public static Sprite Of(ContentDb c, string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            var own = ArtCatalog.SkillIcon(skillId);
            if (own != null || c == null) return own;
            Index(c);
            if (!Carrier.TryGetValue(skillId, out var r)) return null;
            if (r.Kind == RewardKinds.Part) return PartArt.Icon(r.Id);
            if (r.Kind == RewardKinds.Alien) return ArtCatalog.Alien(r.Id);
            if (r.Kind == RewardKinds.Hero) return ArtCatalog.Hero(r.Id);
            return SummonArt.RewardIcon(r);
        }

        /// <summary>Skill id → what carries it (part / alien / mount / hero), built once per content.</summary>
        private static void Index(ContentDb c)
        {
            if (_indexed == c) return;
            _indexed = c;
            Carrier.Clear();
            foreach (var p in c.PartsConfig.Defs.Values)
            {
                foreach (var id in p.SkillIds) Carrier[id] = new Reward(RewardKinds.Part, p.Id, 1);
                foreach (var id in p.AwakenedSkillIds) Carrier[id] = new Reward(RewardKinds.Part, p.Id, 1);
            }
            foreach (var a in c.AlienTypes.Values)
                foreach (var step in a.ArchetypeSkills) Carrier[step.SkillId] = new Reward(RewardKinds.Alien, a.Id, 1);
            foreach (var m in c.MountConfig.Defs.Keys)
                foreach (var s in c.Skills.Keys) if (s.StartsWith(m + "_")) Carrier[s] = new Reward(RewardKinds.Mount, m, 1);
            foreach (var h in c.HeroConfig.Defs.Keys)
                foreach (var s in c.Skills.Keys) if (s.StartsWith(h + "_")) Carrier[s] = new Reward(RewardKinds.Hero, h, 1);
        }
    }
}
