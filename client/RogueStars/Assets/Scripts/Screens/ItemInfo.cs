using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using UnityEngine;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Client.Screens
{
    /// <summary>One panel of an item's tooltip: a heading ("In battle") and what it does there.</summary>

    /// <summary>
    /// What an alien, blueprint or part actually does, as tooltip panels (owner playtest 2026-12-02: no rarity line, no
    /// "+1 copy", the real benefits; an alien's combat and worker skills each get their own panel). Pure.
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
                case RewardKinds.Blueprint: Blueprint(list, id, c, s); break;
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

        /// <summary>A currency: what it is for (the content's use line), and the shards' / copies' item.</summary>
        private static void Currency(List<InfoSection> list, string id, ContentDb c, GameState s)
        {
            string use = c.CurrencyUse(id)?.Use;
            if (string.IsNullOrEmpty(use))
            {
                if (id.StartsWith("shards_")) use = "Shards of " + Fmt.CurrencyName(id, c).Replace(" Shards", "") + ": collect them to unlock it and raise its stars.";
                else if (id.StartsWith("copies_")) use = "Duplicate copies of " + Fmt.CurrencyName(id, c).Replace(" Copies", "") + ": they raise its stars.";
                else use = Fmt.CurrencyName(id, c) + ".";
            }
            list.Add(new InfoSection("What it's for", use));
            if (s != null) list.Add(new InfoSection("You have", Fmt.Num(s.Wallet.Get(id))));
        }

        /// <summary>An alien: its ability on the shared skill block (the numbers its next star changes in colour), its stars on the shared
        /// progression sheet when owned, its work on the shared stats sheet.</summary>
        private static void Alien(List<InfoSection> list, string id, ContentDb c, GameState s)
        {
            var def = c.AlienType(id);
            if (def == null) return;
            OwnedAlien a = null;
            if (s != null) s.Aliens.Owned.TryGetValue(id, out a);
            var shown = a ?? new OwnedAlien { TypeId = id, Stars = 1 };
            var ab = AliensScreen.Ability(c, shown);
            var nx = AliensScreen.NextStar(c, shown);
            string acts = Cap(AliensScreen.ActsText(AlienSystem.ActsEvery(c, shown)));
            list.Add(InfoSection.Of(p => SkillBlock.Build(p, "In battle · " + ab.Title, ab.Text + " " + acts, nx?.Text != null ? nx.Value.Text + " " + acts : null, true, Fmt.Whole(shown.Stars) + "★", "TipAbility")));
            if (a != null && s != null)
            {
                long copies = s.Wallet.Get(Currencies.AlienCopies(id)), need = AlienSystem.StarCost(c, a);
                bool max = a.Stars >= AlienSystem.MaxStars;
                list.Add(InfoSection.Of(p => ProgressionSheet.Build(p, "Stars", ProgressionSheet.Stars(a.Stars, AlienSystem.MaxStars), max ? 1 : need > 0 ? Mathf.Clamp01((float)copies / need) : 0,
                    ProgressionSheet.CopiesLabel(copies, need, max), null, "TipStars", "CopyText")));
            }
            var rows = new List<StatsRow> { StatsSheet.Row(KitMeta.Icon("energy"), "Work power", "+" + Fmt.Whole(AlienSystem.WorkPower(c, shown)) + "%", "production in the building it works in") };
            if (a != null)
                foreach (var tr in a.Traits)
                {
                    var td = c.AlienTrait(tr);
                    if (td != null && td.Kind == AlienTraitKind.Work) rows.Add(StatsSheet.Row(KitMeta.Icon("upgrade"), "Trait", AliensScreen.TraitText(td)));
                }
            list.Add(InfoSection.Of(p => StatsSheet.Build(p, "At work", rows, name: "TipWork")));
        }

        /// <summary>A blueprint: what it does (text), its building on the shared stats sheet, its boons on the shared skill block, its stars when owned.</summary>
        private static void Blueprint(List<InfoSection> list, string id, ContentDb c, GameState s)
        {
            var def = c.Blueprint(id);
            if (def == null) return;
            if (!string.IsNullOrEmpty(def.Description)) list.Add(new InfoSection("What it does", def.Description));
            if (def.Placement != null && !string.IsNullOrEmpty(def.Placement.Text)) list.Add(new InfoSection("Placement", def.Placement.Text));
            var rows = new List<StatsRow>
            {
                StatsSheet.Row(KitMeta.Icon("inventory"), "Footprint", def.Width + " × " + def.Height),
                StatsSheet.Row(KitMeta.Icon("alien"), "Workers", def.WorkerSlots.ToString()),
            };
            list.Add(InfoSection.Of(p => StatsSheet.Build(p, "Building", rows, name: "TipBuilding")));
            foreach (var boon in def.Boons)
            {
                if (boon.Kind == BoonKind.SquadSlots) continue;
                var kind = boon.Kind;
                // its value at level 1 and level 2: the numbers upgrades raise in colour
                var at1 = new CityBuilding { BlueprintId = id, Level = 1 };
                var at2 = new CityBuilding { BlueprintId = id, Level = 2 };
                var st = s ?? new GameState();
                string now = CityScreen.BoonLine(kind, CitySystem.BoonValue(st, c, at1, kind)), next = CityScreen.BoonLine(kind, CitySystem.BoonValue(st, c, at2, kind));
                list.Add(InfoSection.Of(p => SkillBlock.Build(p, "Boon", now, next, true, "Lv 1", "TipBoon:" + kind)));
            }
            var owned = s != null ? CitySystem.Owned(s, id) : null;
            if (owned != null)
            {
                long copies = s.Wallet.Get(Currencies.BlueprintCopies(id)), need = CitySystem.StarCost(c, owned);
                bool max = owned.Stars >= CitySystem.MaxStars;
                list.Add(InfoSection.Of(p => ProgressionSheet.Build(p, "Blueprint stars", ProgressionSheet.Stars(owned.Stars, CitySystem.MaxStars), max ? 1 : need > 0 ? Mathf.Clamp01((float)copies / need) : 0,
                    ProgressionSheet.CopiesLabel(copies, need, max), null, "TipStars", "CopyText")));
            }
        }

        /// <summary>A part: its base stats on the shared stats sheet, its skills on the shared skill block (the step each unlocks at), its rage attack note.</summary>
        private static void Part(List<InfoSection> list, string id, ContentDb c)
        {
            if (!c.PartsConfig.Defs.TryGetValue(id, out var def)) return;
            var rows = new List<StatsRow>();
            foreach (var m in def.BaseStats)
                rows.Add(StatsSheet.Row(KitMeta.StatIcon(m.Stat), LaboratoryScreen.FullStatName(m.Stat), "+" + (m.Percent != 0 ? Fmt.Pct(m.Percent) : WormScreen.StatText(m.Stat, m.Flat))));
            if (rows.Count > 0) list.Add(InfoSection.Of(p => StatsSheet.Build(p, "Stats at level 1", rows, name: "TipStats")));
            for (int i = 0; i < def.SkillIds.Count; i++)
            {
                var sk = c.Skill(def.SkillIds[i]);
                if (sk == null) continue;
                string tag = def.IsMythic && i >= 3 ? (i == 3 ? "at S" : "at SS") : null;
                list.Add(InfoSection.Of(p => SkillBlock.Build(p, sk.Name, SkillText.Full(sk), null, tag == null, tag, "TipSkill:" + sk.Id)));
            }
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
            var sections = ItemInfo.Of(kind, id, c, s);
            if (sections.Count == 0 && !string.IsNullOrEmpty(fallback)) sections.Add(new InfoSection("What it is", fallback));
            var hit = Ui.Panel(layer, new Color(0, 0, 0, 0.001f), LayerName);
            Ui.Stretch(hit.rectTransform);
            var close = hit.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            UiPress.Exclude(close);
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

        /// <summary>The run's coins: what they are (a tap on any run-coin chip or tile; owner playtest 2026-12-03).</summary>
        public const string RunCoinsText = "Coins are earned during the run and spent in its shops and at events. They are gone when the run ends.";

        /// <summary>Makes <paramref name="target"/> open a plain tooltip (a title and its text) on a tap.</summary>
        public static void TappableText(RectTransform target, string title, string text)
        {
            var img = target.GetComponent<Graphic>();
            if (img == null) { var i = target.gameObject.AddComponent<Image>(); i.color = new Color(1, 1, 1, 0); img = i; }
            img.raycastTarget = true;
            var b = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() =>
            {
                var app = AppBootstrap.Current;
                Show(app != null ? app.ModalLayer : target.root, target, "text", title, title, Rarity.Common, app?.Session?.Content, app?.Session?.State, text);
            });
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
