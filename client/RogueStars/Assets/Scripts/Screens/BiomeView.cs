using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>What a biome chip says: the level's reward, a weather boost / weakening, or the first visit.</summary>
    public enum BiomeChipKind { New, Reward, Boost, Weak }

    /// <summary>
    /// One biome chip (pure; the builder draws it): a short lead ("2×", "+25%", "−50%", "NEW BIOME"), the icon of the
    /// reward's resource or of the weather's synergy, and an optional tail ("Dmg"). Read as "2× [Ore]", "+25% [Chill] Dmg".
    /// </summary>
    public sealed class BiomeChipSpec
    {
        public BiomeChipKind Kind;
        public string Lead, Tail;
        /// <summary>The reward's currency id (Reward chips).</summary>
        public string Resource;
        /// <summary>The weather's synergy (Boost / Weak chips; None = General).</summary>
        public SkillFamily Family;
        /// <summary>The chip's GameObject name ("BiomeReward", "WeatherBoost", "WeatherWeak", "NewBiome").</summary>
        public string Name;

        /// <summary>Weather chips always (art or drawn disc); a reward chip when it names its resource (the result's bare "2×" tag does not).</summary>
        public bool HasIcon => Kind == BiomeChipKind.Boost || Kind == BiomeChipKind.Weak || (Kind == BiomeChipKind.Reward && Resource != null);
        public bool IsBoost => Kind == BiomeChipKind.Boost;
        public Color Color => BiomeView.KindColor(Kind);

        /// <summary>The chip in words ("2× Ore", "+25% Shock Dmg", "−25% Alien"): logs, tests, screen readers.</summary>
        public string Words(ContentDb c = null) => Kind == BiomeChipKind.New || (Kind == BiomeChipKind.Reward && Resource == null) ? Lead
            : Lead + " " + (Kind == BiomeChipKind.Reward ? Fmt.CurrencyName(Resource, c) : SkillText.WeatherName(Family)) + (string.IsNullOrEmpty(Tail) ? "" : " " + Tail);

        public BiomeChipSpec Compact() => new BiomeChipSpec { Kind = Kind, Lead = Lead, Resource = Resource, Family = Family, Name = Name };
    }

    /// <summary>
    /// Biome identity on screen (docs/design/biomes): icon-led chips from one builder (<see cref="Chip"/>): the biome reward
    /// "2× [Ore]" (gold), the synergy weather "+25% [Heat] Dmg" (green) / "−50% [Chill] Dmg" (red), "NEW BIOME" on a biome's
    /// first visit, the "+25% [Shock]" badge on skill cards whose synergy the level's weather touches, the level-start weather
    /// banner and the result screen's doubled resource. Icons: the client's currency icons (KitV2.CurrencyIcon) and the
    /// status / signature art of the synergies (<see cref="SynergyIconPath"/>); Combo and General have no art and get a
    /// code-drawn disc in the synergy colour (the skill tile's fallback glyph).
    /// </summary>
    public static class BiomeView
    {
        public static readonly Color BoostColor = Theme.Good, WeakColor = Theme.Bad, RewardColor = Theme.Gold, NewColor = Theme.AccentLight;
        /// <summary>The chips' fill (dark, slightly see-through) under the kind-coloured rim and text.</summary>
        public static readonly Color ChipFill = new Color(0.08f, 0.05f, 0.12f, 0.92f);
        /// <summary>Shares of the chip height: text size, icon size, side padding, gap between the parts, rim.</summary>
        public const float FontShare = 0.56f, IconShare = 0.84f, PadShare = 0.3f, GapShare = 0.1f, RimShare = 0.07f;
        public const string DamageTail = "Dmg";

        public static Color KindColor(BiomeChipKind k) =>
            k == BiomeChipKind.Boost ? BoostColor : k == BiomeChipKind.Weak ? WeakColor : k == BiomeChipKind.Reward ? RewardColor : NewColor;

        // ---- specs (pure) -------------------------------------------------------------------------------------------

        /// <summary>"2× [resource]" for a main level with a biome reward, else null.</summary>
        public static BiomeChipSpec Reward(ContentDb c, LevelDef level) => level?.BiomeResource == null ? null : new BiomeChipSpec
        {
            Kind = BiomeChipKind.Reward, Lead = Fmt.Num(c.Campaign.BiomeRewardMult) + "×", Resource = level.BiomeResource, Name = "BiomeReward",
        };

        /// <summary>"+25% [synergy] Dmg".</summary>
        public static BiomeChipSpec Boost(BattleWeather w) => w == null ? null : new BiomeChipSpec
        {
            Kind = BiomeChipKind.Boost, Lead = "+" + Fmt.Num(w.BoostPct) + "%", Family = w.Boost, Tail = DamageTail, Name = "WeatherBoost",
        };

        /// <summary>"−50% [synergy] Dmg".</summary>
        public static BiomeChipSpec Weak(BattleWeather w) => w == null ? null : new BiomeChipSpec
        {
            Kind = BiomeChipKind.Weak, Lead = "−" + Fmt.Num(w.WeakPct) + "%", Family = w.Weak, Tail = DamageTail, Name = "WeatherWeak",
        };

        public static BiomeChipSpec New() => new BiomeChipSpec { Kind = BiomeChipKind.New, Lead = "NEW BIOME", Name = "NewBiome" };

        /// <summary>The weather of the run's level (main campaign Normal / Overcharged only, like RunSystem's battles), else null.</summary>
        public static BattleWeather RunWeather(ContentDb c, ActiveRun run)
        {
            if (run == null || (run.Mode != RunMode.Normal && run.Mode != RunMode.Overcharged)) return null;
            return c.Weather(c.RunLevel(run.LevelId));
        }

        /// <summary>The weather badge of a skill of <paramref name="family"/> under <paramref name="w"/>: "+25% [icon]", "−50% [icon]" or null.</summary>
        public static BiomeChipSpec Badge(BattleWeather w, SkillFamily family)
        {
            if (w == null) return null;
            var f = family == SkillFamily.Crit ? SkillFamily.None : family;
            if (f == w.Boost) return Boost(w).Compact();
            if (f == w.Weak) return Weak(w).Compact();
            return null;
        }

        /// <summary>
        /// The chips of a main level: [NEW BIOME] [2× Ore] [+25% Heat Dmg] [−50% Chill Dmg] (weather only where the level has it;
        /// pure: the portal map, the level card, the level modal and tests share it).
        /// </summary>
        public static List<BiomeChipSpec> Chips(ContentDb c, LevelDef level, bool withNew = true)
        {
            var list = new List<BiomeChipSpec>();
            if (level == null || string.IsNullOrEmpty(level.Biome)) return list;
            if (withNew && level.BiomeDebut) list.Add(New());
            var reward = Reward(c, level);
            if (reward != null) list.Add(reward);
            var w = c.Weather(level);
            if (w != null) { list.Add(Boost(w)); list.Add(Weak(w)); }
            return list;
        }

        /// <summary>The run's biome-doubled reward summed over its lines (currency id and total), or null.</summary>
        public static KeyValuePair<string, long>? ResultReward(RunSummary sum)
        {
            if (sum?.Rewards == null) return null;
            string id = null;
            long total = 0;
            foreach (var r in sum.Rewards)
                if (r.Biome && r.Reward != null) { id = r.Reward.Id; total += r.Reward.Amount; }
            return id == null ? (KeyValuePair<string, long>?)null : new KeyValuePair<string, long>(id, total);
        }

        // ---- icons ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The art of a synergy's weather icon (Resources path): the status it applies (Chill, Shock, Radiation, Bleed, Delay
        /// for Time) or its signature's art (Fire's flame, Alien, Counter); null = no art (Combo, General: drawn disc).
        /// </summary>
        public static string SynergyIconPath(SkillFamily f)
        {
            switch (f)
            {
                case SkillFamily.Fire: return ArtCatalog.SkillFolder + "/sig_fire"; // the flame (Status/heat, a thin thermometer, is unreadable at chip size)
                case SkillFamily.Ice: return ArtCatalog.StatusFolder + "/chill";
                case SkillFamily.Lightning: return ArtCatalog.StatusFolder + "/shock";
                case SkillFamily.Poison: return ArtCatalog.StatusFolder + "/radiation";
                case SkillFamily.Bleed: return ArtCatalog.StatusFolder + "/bleed";
                case SkillFamily.Time: return ArtCatalog.StatusFolder + "/delay";
                case SkillFamily.AlienSynergy: return ArtCatalog.SkillFolder + "/sig_alien";
                case SkillFamily.Counter: return ArtCatalog.SkillFolder + "/sig_counter";
                default: return null;
            }
        }

        /// <summary>The synergy's icon sprite, or null (drawn fallback, <see cref="DrawnGlyph"/>).</summary>
        public static Sprite SynergyIcon(SkillFamily f) => ArtCatalog.Load(SynergyIconPath(f));

        /// <summary>The glyph of a synergy without art on its drawn disc: ★ for General (the skill tile's), else its initial.</summary>
        public static string DrawnGlyph(SkillFamily f) => f == SkillFamily.None || f == SkillFamily.Crit ? "★" : SkillText.FamilyName(f).Substring(0, 1);

        /// <summary>The icon of a chip: the resource's currency icon or the synergy's art; null = drawn (or none: NEW BIOME).</summary>
        public static Sprite IconOf(BiomeChipSpec spec) =>
            spec == null || !spec.HasIcon ? null : spec.Kind == BiomeChipKind.Reward ? KitV2.CurrencyIcon(spec.Resource) : SynergyIcon(spec.Family);

        // ---- the builder ----------------------------------------------------------------------------------------------

        /// <summary>
        /// The one biome chip: a dark pill of <paramref name="height"/> with a kind-coloured rim, the lead in the kind colour,
        /// the icon (art, or a drawn disc), the tail. Parts "Lead", "Icon" (+ "IconArt" / "IconDisc"), "Tail". Sized by its
        /// preferred width (a HorizontalLayoutGroup parent with childControlWidth, or <see cref="Float"/>); <paramref name="dim"/>
        /// = a locked level (faint text and rim, the icon half transparent).
        /// </summary>
        public static RectTransform Chip(Transform parent, BiomeChipSpec spec, float height, bool dim = false, string name = null)
        {
            var color = dim ? Theme.TextFaint : spec.Color;
            var rt = Ui.Rect(parent, name ?? spec.Name ?? "BiomeChip");
            var img = rt.gameObject.AddComponent<Image>();
            UiShapes.Round(img, height / 2);
            img.color = ChipFill;
            img.raycastTarget = false;
            UiShapes.Outline(rt, color, height / 2, Mathf.Max(2, height * RimShare), "Rim");
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            int pad = Mathf.RoundToInt(height * PadShare);
            h.padding = new RectOffset(pad, pad, 0, 0);
            h.spacing = Mathf.Round(height * GapShare);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = height;
            le.flexibleWidth = 0;
            int font = Mathf.RoundToInt(height * FontShare);
            Part(rt, spec.Lead, font, color, height, "Lead");
            if (spec.HasIcon) Icon(rt, spec, height * IconShare, dim);
            if (!string.IsNullOrEmpty(spec.Tail)) Part(rt, spec.Tail, font, dim ? Theme.TextFaint : Color.white, height, "Tail");
            return rt;
        }

        private static void Part(RectTransform chip, string text, int font, Color color, float height, string name)
        {
            var t = SliceKit.Chunky(chip, text, font, color, TextAnchor.MiddleCenter, name);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleWidth = 0;
        }

        private static void Icon(RectTransform chip, BiomeChipSpec spec, float size, bool dim)
        {
            var box = Ui.Rect(chip, "Icon");
            var le = box.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
            le.flexibleWidth = 0;
            var art = IconOf(spec);
            if (art != null)
            {
                var img = Ui.Panel(box, dim ? new Color(1, 1, 1, 0.45f) : Color.white, "IconArt");
                img.sprite = art;
                img.preserveAspect = true;
                img.raycastTarget = false;
                Ui.Stretch(img.rectTransform);
                return;
            }
            // no art (Combo, General): a disc in the synergy colour with an ink rim and the skill tile's glyph
            var tint = Theme.FamilyColor(spec.Family);
            var disc = Ui.Panel(box, dim ? new Color(tint.r, tint.g, tint.b, 0.45f) : tint, "IconDisc");
            disc.sprite = UiShapes.Circle;
            disc.raycastTarget = false;
            Ui.Stretch(disc.rectTransform);
            UiShapes.Outline(disc.rectTransform, SliceKit.Ink, size / 2, Mathf.Max(2, size * 0.08f));
            var g = SliceKit.Chunky(disc.transform, DrawnGlyph(spec.Family), Mathf.RoundToInt(size * 0.62f), Color.white, TextAnchor.MiddleCenter, "Glyph");
            Ui.Stretch(g.rectTransform, 0, 0, 0, size * 0.04f);
        }

        /// <summary>Takes a chip out of its parent's layout and sizes it to its content (free placement by anchors).</summary>
        public static RectTransform Float(RectTransform chip)
        {
            chip.GetComponent<LayoutElement>().ignoreLayout = true;
            chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            return chip;
        }

        /// <summary>A row of chips (left, centred or right aligned by <paramref name="align"/>) named <paramref name="name"/>.</summary>
        public static RectTransform Row(Transform parent, IEnumerable<BiomeChipSpec> specs, float height, TextAnchor align = TextAnchor.MiddleLeft, bool dim = false, string name = "BiomeChips")
        {
            var row = Ui.ChipRow(parent, height, Mathf.Round(height * 0.2f));
            row.name = name;
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.childAlignment = align;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            h.childControlWidth = true; h.childControlHeight = true;
            foreach (var spec in specs) Chip(row, spec, height, dim);
            return row;
        }

        /// <summary>A row of the level's chips (named "BiomeChips"); null when the level has none.</summary>
        public static RectTransform ChipRow(Transform parent, ContentDb c, LevelDef level, float height = 46, bool withNew = true)
        {
            var chips = Chips(c, level, withNew);
            return chips.Count == 0 ? null : Row(parent, chips, height);
        }

        /// <summary>
        /// The weather badge on a skill card ("+25% [icon]", named "WeatherBadge"): centred on the bottom edge of the card's icon
        /// tile <paramref name="tile"/>, clear of the card's text. <paramref name="s"/> = the card's scale.
        /// </summary>
        public static RectTransform CardBadge(RectTransform tile, float s, BiomeChipSpec badge)
        {
            if (tile == null || badge == null) return null;
            var chip = Float(Chip(tile, badge, BadgeH * s, false, "WeatherBadge"));
            chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0);
            chip.pivot = new Vector2(0.5f, 0.5f);
            chip.sizeDelta = new Vector2(0, BadgeH * s);
            chip.anchoredPosition = new Vector2(0, 6 * s);
            return chip;
        }

        /// <summary>Card badge height (reference px at card scale 1).</summary>
        public const float BadgeH = 50;

        /// <summary>
        /// The level-start weather banner (shown with the signature pick, from the level weather starts): the biome's name with
        /// "NEW BIOME" on its first visit, and the chips (boost, weakening, reward). Named "WeatherBanner"; null without weather.
        /// </summary>
        public static RectTransform Banner(RectTransform root, float s, ContentDb c, LevelDef level, float y)
        {
            var w = c.Weather(level);
            if (w == null) return null;
            var band = Ui.RoundPanel(root, new Color(0.08f, 0.05f, 0.14f, 0.9f), 26 * s, "WeatherBanner");
            band.raycastTarget = false;
            var rt = band.rectTransform;
            SliceKit.Place(rt, s, 540, y, 940, 132);
            UiShapes.Outline(rt, SliceKit.Ink, 26 * s, 4);
            string head = level.Name.ToUpperInvariant() + (level.BiomeDebut ? " · NEW BIOME" : "");
            var title = SliceKit.Chunky(rt, head, (int)(40 * s), level.BiomeDebut ? NewColor : Color.white, TextAnchor.MiddleCenter, "WeatherTitle");
            title.rectTransform.anchorMin = new Vector2(0, 1); title.rectTransform.anchorMax = new Vector2(1, 1); title.rectTransform.pivot = new Vector2(0.5f, 1);
            title.rectTransform.sizeDelta = new Vector2(0, 58 * s); title.rectTransform.anchoredPosition = new Vector2(0, -6 * s);
            var specs = new List<BiomeChipSpec> { Boost(w), Weak(w) };
            var reward = Reward(c, level);
            if (reward != null) specs.Add(reward);
            var row = Row(rt, specs, 52 * s, TextAnchor.MiddleCenter, false, "WeatherChips");
            row.GetComponent<HorizontalLayoutGroup>().spacing = 14 * s;
            row.GetComponent<LayoutElement>().ignoreLayout = true;
            row.anchorMin = new Vector2(0, 0); row.anchorMax = new Vector2(1, 0); row.pivot = new Vector2(0.5f, 0);
            row.sizeDelta = new Vector2(0, 52 * s); row.anchoredPosition = new Vector2(0, 12 * s);
            return rt;
        }

        /// <summary>
        /// The result screen's biome reward in a pill <paramref name="pill"/>: the resource's icon and the amount, with a small
        /// gold "2×" tag on the pill's top-right corner (named "BiomeTag"). False when the run had no biome reward.
        /// </summary>
        public static bool ResultPill(RectTransform pill, float s, ContentDb c, RunSummary sum)
        {
            var rr = ResultReward(sum);
            if (rr == null || pill == null) return false;
            // [icon] amount, centred as a group (placed by hand: the pill is not a layout)
            var content = Ui.Rect(pill, "BiomeReward");
            Ui.Stretch(content, 0, 0, 0, 2 * s);
            float iconW = 48 * s, gap = 8 * s;
            var t = SliceKit.Chunky(content, Fmt.Num(rr.Value.Value), (int)(30 * s), Color.white, TextAnchor.MiddleCenter, "Amount");
            float textW = Mathf.Ceil(t.preferredWidth) + 4 * s, total = iconW + gap + textW;
            var icon = Ui.Panel(content, Color.white, "Icon");
            icon.sprite = KitV2.CurrencyIcon(rr.Value.Key);
            icon.preserveAspect = true; icon.raycastTarget = false;
            var irt = icon.rectTransform;
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(iconW, iconW);
            irt.anchoredPosition = new Vector2(-total / 2 + iconW / 2, 0);
            var trt = t.rectTransform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(textW, 44 * s);
            trt.anchoredPosition = new Vector2(total / 2 - textW / 2, 0);
            var tag = Float(Chip(pill, new BiomeChipSpec { Kind = BiomeChipKind.Reward, Lead = Fmt.Num(c.Campaign.BiomeRewardMult) + "×", Name = "BiomeTag" }, 36 * s));
            tag.anchorMin = tag.anchorMax = new Vector2(1, 1);
            tag.pivot = new Vector2(0.5f, 0.5f);
            tag.sizeDelta = new Vector2(0, 36 * s);
            tag.anchoredPosition = new Vector2(-14 * s, -2 * s);
            return true;
        }
    }
}
