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
                case RewardKinds.Hero: case RewardKinds.HeroShards: Hero(list, id, c, kind == RewardKinds.HeroShards); break;
                case RewardKinds.Mount: Mount(list, id, c); break;
                case RewardKinds.Currency: Currency(list, id, c, s); break;
            }
            return list;
        }

        /// <summary>A hero (or its shards): its tagline, then its first kit steps (ability, trait) each in a panel.</summary>
        private static void Hero(List<InfoSection> list, string id, ContentDb c, bool shards)
        {
            if (!c.HeroConfig.Defs.TryGetValue(id, out var def)) return;
            if (shards) list.Add(new InfoSection("Hero shards", "Stars up " + def.Name + " (50 shards unlock a hero you do not own yet)."));
            if (!string.IsNullOrEmpty(def.Tagline)) list.Add(new InfoSection("Hero", def.Tagline));
            Kit(list, def.Kit);
        }

        private static void Mount(List<InfoSection> list, string id, ContentDb c)
        {
            if (!c.MountConfig.Defs.TryGetValue(id, out var def)) return;
            if (!string.IsNullOrEmpty(def.Tagline)) list.Add(new InfoSection("Mount", def.Tagline));
            Kit(list, def.Kit);
        }

        /// <summary>The kit's first steps (star 1, no awakening): one panel each, "Ability · Name".</summary>
        private static void Kit(List<InfoSection> list, List<KitText> kit)
        {
            int n = 0;
            foreach (var k in kit)
            {
                if (k.Star > 1 || k.Awaken > 0 || n >= 3) continue;
                list.Add(new InfoSection((string.IsNullOrEmpty(k.Slot) ? "" : k.Slot + " · ") + k.Name, k.Text));
                n++;
            }
        }

        /// <summary>A currency: what it is for (the content's use line), and the shards' item.</summary>
        private static void Currency(List<InfoSection> list, string id, ContentDb c, GameState s)
        {
            string use = c.CurrencyUse(id)?.Use;
            if (string.IsNullOrEmpty(use))
            {
                if (id.StartsWith("shards_")) use = "Shards of " + Fmt.CurrencyName(id, c).Replace(" Shards", "") + ": collect them to unlock it and raise its stars.";
                else use = Fmt.CurrencyName(id, c) + ".";
            }
            list.Add(new InfoSection("What it's for", use));
            if (s != null) list.Add(new InfoSection("You have", Fmt.Num(s.Wallet.Get(id))));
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
            // Legendary and Mythic helmets carry a rage attack (which one: the part's own, shown on its sheet)
            if (def.Kind == PartKind.Head && (def.IsMythic || def.Rarity >= PartRarity.Legendary))
                list.Add(new InfoSection("Rage attack", "Carries one of " + (c.RageAttacks.Count - 1) + " rage attacks; each helmet has its own (see the part)."));
        }

        private static string Cap(string t) => string.IsNullOrEmpty(t) ? t : char.ToUpperInvariant(t[0]) + t.Substring(1) + ".";
    }
}

namespace RogueStars.Client.Screens
{
    using System.Collections.Generic;
    using RogueStars.Client.App;
    using RogueStars.Client.UiKit;
    using RogueStars.Rules.Content;
    using RogueStars.Rules.Core;
    using UnityEngine;
    using UnityEngine.UI;

    /// <summary>
    /// The item tooltip anywhere (Shop banners' featured items, reward boxes, the reveal): <see cref="ItemInfo"/>'s panels in
    /// <see cref="KitV2.InfoTooltip"/> above <paramref name="anchor"/> (below when there is no room), inside the screen; a tap
    /// anywhere closes it.
    /// </summary>
    public static class ItemTip
    {
        public const string LayerName = "ItemTip";

        public static RectTransform Show(Transform layer, RectTransform anchor, string kind, string id, string name, Rarity tier, ContentDb c, GameState s, string fallback = null)
        {
            Hide(layer);
            var sections = new List<(string, string)>();
            foreach (var sec in ItemInfo.Of(kind, id, c, s)) sections.Add((sec.Heading, sec.Body));
            if (sections.Count == 0 && !string.IsNullOrEmpty(fallback)) sections.Add(("What it is", fallback));
            var hit = Ui.Panel(layer, new Color(0, 0, 0, 0.001f), LayerName);
            Ui.Stretch(hit.rectTransform);
            var close = hit.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.onClick.AddListener(() => Hide(layer));
            var box = KitV2.InfoTooltip(hit.rectTransform, name, Theme.RarityColor(tier), sections, null, 680);
            LayoutRebuilder.ForceRebuildLayoutImmediate(box);
            var area = hit.rectTransform.rect;
            Vector2 at = hit.rectTransform.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            float half = area.width / 2 - 350, h = box.rect.height, top = area.height / 2 - 40, bottom = -area.height / 2 + 40;
            float above = at.y + anchor.rect.height / 2 + 16;
            float y = above + h <= top ? above : Mathf.Max(bottom, at.y - anchor.rect.height / 2 - 16 - h); // the pivot is the box's bottom
            box.anchoredPosition = new Vector2(Mathf.Clamp(at.x, -half, half), y);
            return box;
        }

        public static void Hide(Transform layer)
        {
            var old = layer != null ? layer.Find(LayerName) : null;
            if (old != null) Ui.DestroyGo(old.gameObject);
        }

        /// <summary>Makes <paramref name="target"/> open the item's tooltip on a tap (a transparent hit area if it has no graphic).</summary>
        public static void Tappable(RectTransform target, System.Func<Transform> layer, string kind, string id, string name, Rarity tier, System.Func<ContentDb> c, System.Func<GameState> s)
        {
            var img = target.GetComponent<Graphic>();
            if (img == null) { var i = target.gameObject.AddComponent<Image>(); i.color = new Color(1, 1, 1, 0); img = i; }
            img.raycastTarget = true;
            var b = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => Show(layer(), target, kind, id, name, tier, c(), s()));
        }
    }
}
