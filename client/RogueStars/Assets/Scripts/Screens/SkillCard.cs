using System;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// THE skill card of the game (owner 2026-12-03: "a single shared UI component for skills"): an icon tile, a title, a text and
    /// the increase ("Lv 2 → 3: Attack +2% → +3%"). The same face in the run's draft and training, the run shop and the Laboratory
    /// (its stat upgrades and the skills it unlocks): <see cref="SliceCards.Card"/> places it on a run screen, <see cref="Build"/>
    /// drops it into any layout. Specs: <see cref="ForSkill"/>, <see cref="ForLabNode"/>.
    /// </summary>
    public static class SkillCard
    {
        /// <summary>The card in a layout: <paramref name="width"/> × <paramref name="height"/> UI units (designed at 1000 × 280).</summary>
        public static RectTransform Build(Transform parent, SkillCardSpec spec, float width, float height = 280, Action onClick = null, Action onInfo = null, string name = null)
        {
            float s = width / 1000f;
            var btn = Ui.Button(parent, "", onClick, new Color(1, 1, 1, 0.001f), width, height * s, onClick != null, 20);
            btn.name = name ?? "SkillCard:" + spec.Id;
            var brt = (RectTransform)btn.transform;
            Ui.Size(brt, width, height * s, 0, 0);
            brt.sizeDelta = new Vector2(width, height * s);
            var le = brt.GetComponent<LayoutElement>();
            if (le != null) le.minWidth = 0; // never widens its container (a dialog's body grows to its widest child's minimum)
            return SliceCards.Face(brt, s, height, spec, onClick, onInfo, null);
        }

        /// <summary>The increase line of a skill from one level to the next ("Lv 2 → 3: …"), or null.</summary>
        public static string SkillUpgrade(ContentDb c, SkillDef sk, int from, int to)
        {
            if (sk == null || from <= 0 || to <= from) return null;
            string up = SkillText.UpgradeFullMarked(c, sk, from, to);
            return string.IsNullOrEmpty(up) ? null : "Lv " + from + " → " + to + ": " + up;
        }

        /// <summary>A skill at <paramref name="level"/> (its text there), the increase from the owned level when it levels up.</summary>
        public static SkillCardSpec ForSkill(ContentDb c, string skillId, int level, int owned = 0, string tier = null)
        {
            var sk = c.Skill(skillId);
            int lv = Math.Max(1, level);
            return new SkillCardSpec
            {
                Id = skillId, Tier = tier ?? RunTuning.RunTier(sk?.Rarity ?? Rarity.Common).ToString(), TierColor = RunPresentation.SkillColor(sk), Family = sk?.Family ?? SkillFamily.None,
                IconArt = ArtCatalog.SkillIcon(skillId), Title = sk != null ? SkillText.Title(sk, lv) : skillId,
                Body = sk != null ? SkillText.FullMarked(c, sk, lv) : "", Upgrade = SkillUpgrade(c, sk, owned, lv),
                Tip = SkillTip.Of(skillId, lv), TipContent = c,
            };
        }

        /// <summary>An owned skill offered again (draft, shop, training): its text at the new level and the increase from the owned one.</summary>
        public static void LevelUp(SkillCardSpec spec, ContentDb c, SkillDef sk, int owned)
        {
            if (sk == null || owned <= 0) return;
            spec.Body = SkillText.FullMarked(c, sk, owned + 1);
            spec.Upgrade = SkillUpgrade(c, sk, owned, owned + 1);
        }

        /// <summary>The card tier of a lab stat node by its depth: Common, Legendary from tier 3, Mythic from tier 5.</summary>
        public static string LabTier(LabResearchDef def) => def.Tier >= 5 ? "Mythic" : def.Tier >= 3 ? "Legendary" : "Common";

        /// <summary>
        /// A Laboratory research as a skill card: a stat upgrade (its icon, name and level, what it gives now, the next level's
        /// increase per stat) or the skill it unlocks (that skill's card at the node's level).
        /// </summary>
        public static SkillCardSpec ForLabNode(ContentDb c, GameState s, LabResearchDef def)
        {
            var e = LaboratorySystem.Entry(s, def.Id);
            int max = def.Levels.Count, now = Math.Min(e.Level, max), next = Math.Min(max, now + 1);
            if (def.Kind == LabNodeKind.Skill && max > 0)
            {
                var id = def.Levels[Math.Max(1, now) - 1].SkillId;
                var nextId = def.Levels[next - 1].SkillId;
                var spec = ForSkill(c, nextId ?? id, next, nextId == id ? now : 0, LabTier(def));
                spec.Title = def.Name + " · Lv " + now + "/" + max;
                if (now >= max) spec.Upgrade = "Maxed";
                return spec;
            }
            var tierName = LabTier(def);
            var tierColor = Theme.SkillTierColor(tierName == "Mythic" ? Rarity.Mythic : tierName == "Legendary" ? Rarity.Legendary : Rarity.Common);
            // what it gives now; the next level's increase is the line under it (the per-level description would only repeat it)
            string body = now > 0 ? "Now: " + LaboratoryScreen.StatsText(def.Levels[now - 1].Stats) : "";
            string up = null;
            if (now < max)
            {
                var a = now > 0 ? def.Levels[now - 1].Stats : null;
                var b = def.Levels[next - 1].Stats;
                var parts = new System.Collections.Generic.List<string>();
                foreach (var m in b)
                {
                    StatMod was = null;
                    if (a != null) foreach (var x in a) if (x.Stat == m.Stat) was = x;
                    parts.Add(LaboratoryScreen.FullStatName(m.Stat) + " " + (was != null ? LaboratoryScreen.StatValue(was) : "0") + " → " + LaboratoryScreen.StatValue(m));
                }
                up = "Lv " + now + " → " + next + ": " + string.Join(", ", parts);
            }
            else up = "Maxed";
            return new SkillCardSpec
            {
                Id = def.Id, Tier = tierName, TierColor = tierColor, IconArt = Kit3Art.Get(LaboratoryScreen.NodeIcon(def)),
                Title = def.Name + " · Lv " + now + "/" + max, Body = body, Upgrade = up,
            };
        }
    }
}
