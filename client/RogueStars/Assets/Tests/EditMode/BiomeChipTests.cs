using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The icon-led biome chips (BiomeView): every biome resource and weather synergy has an icon (art, or the drawn disc
    /// for Combo / General), the chip parts sit side by side inside the pill and centred on it, rows do not overlap, and the
    /// skill card's weather badge stays clear of the card's text.
    /// </summary>
    public sealed class BiomeChipTests
    {
        private AppFixture _f;
        private ContentDb C => _f.Service.Content;
        private RectTransform _root;

        [SetUp]
        public void SetUp()
        {
            _f = new AppFixture();
            _root = Ui.Rect(_f.Canvas, "BiomeChipRoot");
            Ui.Stretch(_root);
        }

        [TearDown] public void TearDown() => _f.Dispose();

        private static Rect World(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private void Layout()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_root);
            foreach (var rt in _root.GetComponentsInChildren<RectTransform>(true)) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Canvas.ForceUpdateCanvases();
        }

        private static RectTransform Part(Transform chip, string name) => chip.Cast<Transform>().FirstOrDefault(t => t.name == name) as RectTransform;

        [Test]
        public void EveryBiomeResource_HasACurrencyIcon()
        {
            var resources = C.Campaign.Biomes.Select(b => b.Resource).Distinct().ToList();
            Assert.That(resources, Is.Not.Empty);
            foreach (var r in resources)
            {
                var spec = new BiomeChipSpec { Kind = BiomeChipKind.Reward, Lead = "2×", Resource = r };
                Assert.That(BiomeView.IconOf(spec), Is.Not.Null, r + " has no icon");
                var chip = BiomeView.Chip(_root, spec, 46);
                Assert.That(chip.GetComponentsInChildren<Image>(true).Any(i => i.name == "IconArt" && i.sprite != null), Is.True, r);
            }
        }

        [Test]
        public void EveryWeatherSynergy_HasAnIcon_ArtOrDrawnDisc()
        {
            var families = C.Campaign.Biomes.SelectMany(b => new[] { b.Boost, b.Weak }).Distinct().ToList();
            var drawn = new List<SkillFamily>();
            foreach (var f in families)
            {
                var path = BiomeView.SynergyIconPath(f);
                if (path != null) Assert.That(BiomeView.SynergyIcon(f), Is.Not.Null, f + ": " + path + " is missing");
                else drawn.Add(f);
                var chip = BiomeView.Chip(_root, new BiomeChipSpec { Kind = BiomeChipKind.Boost, Lead = "+25%", Family = f, Tail = "Dmg" }, 46);
                var icon = Part(chip, "Icon");
                Assert.That(icon, Is.Not.Null, f.ToString());
                Assert.That(icon.Find(path != null ? "IconArt" : "IconDisc"), Is.Not.Null, f.ToString());
            }
            // the synergies without art (the report lists them): Combo and General
            CollectionAssert.AreEquivalent(new[] { SkillFamily.Combo, SkillFamily.None }, drawn);
            Assert.That(BiomeView.DrawnGlyph(SkillFamily.None), Is.EqualTo("★"));
            Assert.That(BiomeView.DrawnGlyph(SkillFamily.Combo), Is.EqualTo("C"));
        }

        [Test]
        public void LevelChips_ReadAsIconLedShortTexts()
        {
            var level = Enumerable.Range(1, 200).Select(i => C.MainLevel(i)).FirstOrDefault(l => l.Biome == "space_station");
            Assert.That(level, Is.Not.Null);
            var chips = BiomeView.Chips(C, level, false);
            Assert.That(chips.Select(x => x.Kind), Is.EqualTo(new[] { BiomeChipKind.Reward, BiomeChipKind.Boost, BiomeChipKind.Weak }));
            Assert.That(chips.Select(x => x.Lead), Is.EqualTo(new[] { "2×", "+25%", "−25%" }));
            Assert.That(chips.Select(x => x.Words(C)), Is.EqualTo(new[] { "2× Data", "+25% Shock Dmg", "−25% Alien Dmg" }));
            Assert.That(chips[1].Color, Is.EqualTo(BiomeView.BoostColor));
            Assert.That(chips[2].Color, Is.EqualTo(BiomeView.WeakColor));
            var w = C.Weather(level);
            Assert.That(BiomeView.Badge(w, SkillFamily.Lightning).Words(), Is.EqualTo("+25% Shock"));
            Assert.That(BiomeView.Badge(w, SkillFamily.AlienSynergy).Words(), Is.EqualTo("−25% Alien"));
            Assert.That(BiomeView.Badge(w, SkillFamily.Fire), Is.Null);
        }

        [Test]
        public void ChipParts_SideBySide_InsideThePill_Centred()
        {
            var specs = new[]
            {
                new BiomeChipSpec { Kind = BiomeChipKind.Reward, Lead = "2×", Resource = Currencies.GearCores },
                new BiomeChipSpec { Kind = BiomeChipKind.Boost, Lead = "+25%", Family = SkillFamily.Fire, Tail = "Dmg" },
                new BiomeChipSpec { Kind = BiomeChipKind.Weak, Lead = "−50%", Family = SkillFamily.Combo, Tail = "Dmg" },
                new BiomeChipSpec { Kind = BiomeChipKind.New, Lead = "NEW BIOME" },
            };
            var row = BiomeView.Row(_root, specs, 46);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0, 1);
            row.sizeDelta = new Vector2(1000, 46);
            Layout();
            Rect? prevChip = null;
            foreach (RectTransform chip in row)
            {
                var cr = World(chip);
                Assert.That(cr.width, Is.GreaterThan(cr.height), chip.name + " is sized to its content");
                if (prevChip.HasValue) Assert.That(cr.xMin, Is.GreaterThanOrEqualTo(prevChip.Value.xMax - 0.5f), chip.name + " overlaps the chip before it");
                prevChip = cr;
                Rect? prev = null;
                foreach (var name in new[] { "Lead", "Icon", "Tail" })
                {
                    var p = Part(chip, name);
                    if (p == null) continue;
                    var r = World(p);
                    Assert.That(r.width, Is.GreaterThan(1), chip.name + "/" + name + " has a width");
                    Assert.That(r.xMin, Is.GreaterThanOrEqualTo(cr.xMin + cr.height * 0.2f), chip.name + "/" + name + " inside the left padding");
                    Assert.That(r.xMax, Is.LessThanOrEqualTo(cr.xMax - cr.height * 0.2f), chip.name + "/" + name + " inside the right padding");
                    Assert.That(r.center.y, Is.EqualTo(cr.center.y).Within(cr.height * 0.03f), chip.name + "/" + name + " centred vertically");
                    if (name == "Icon") Assert.That(r.height, Is.LessThan(cr.height), "the icon fits inside the pill");
                    if (prev.HasValue) Assert.That(r.xMin, Is.GreaterThanOrEqualTo(prev.Value.xMax), chip.name + "/" + name + " overlaps the part before it");
                    prev = r;
                }
            }
        }

        [Test]
        public void CardBadge_SitsOnTheTile_ClearOfTheText()
        {
            var card = SliceCards.Card(_root, 1, 600, new SkillCardSpec
            {
                Id = "sig_radiation", Tier = "Signature", TierColor = Color.green, Family = SkillFamily.Poison, Title = "Irradiate",
                Body = "On hit: apply Radiation to the enemy.\nAwakens at 3 / 6 Radiation skills.",
                Weather = BiomeView.Badge(new BattleWeather { Boost = SkillFamily.Poison, BoostPct = 25, Weak = SkillFamily.Combo, WeakPct = 25 }, SkillFamily.Poison),
            }, () => { }, () => { });
            Layout();
            var badge = card.GetComponentsInChildren<RectTransform>(true).Single(t => t.name == "WeatherBadge");
            Assert.That(badge.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text), Is.EqualTo(new[] { "+25%" }));
            Assert.That(badge.Find("Icon/IconArt"), Is.Not.Null);
            var b = World(badge);
            var text = World(card.GetComponentsInChildren<RectTransform>(true).Single(t => t.name == "SkillText"));
            var tile = World(card.GetComponentsInChildren<RectTransform>(true).Single(t => t.name == "Frame"));
            var cardR = World(card);
            Assert.That(b.Overlaps(text), Is.False, "the badge overlaps the card's text");
            Assert.That(b.xMin, Is.GreaterThanOrEqualTo(tile.xMin) );
            Assert.That(b.xMax, Is.LessThanOrEqualTo(tile.xMax));
            Assert.That(b.center.x, Is.EqualTo(tile.center.x).Within(1f), "centred under the tile");
            Assert.That(b.yMin, Is.GreaterThanOrEqualTo(cardR.yMin), "inside the card");
        }

        [Test]
        public void ResultPill_ShowsIconAmountAndTag()
        {
            var pill = Ui.Rect(_root, "Pill");
            pill.sizeDelta = new Vector2(200, 64);
            var sum = new RunSummary();
            sum.Rewards.Add(new RunRewardLine { Reward = Reward.Cur(Currencies.Ore, 340), Biome = true });
            Assert.That(BiomeView.ResultPill(pill, 1, C, sum), Is.True);
            Layout();
            var texts = pill.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToList();
            CollectionAssert.AreEquivalent(new[] { "340", "2×" }, texts);
            Assert.That(pill.Find("BiomeReward/Icon").GetComponent<Image>().sprite, Is.Not.Null);
            Assert.That(BiomeView.ResultPill(pill, 1, C, new RunSummary()), Is.False);
        }
    }
}
