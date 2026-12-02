using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The kit's layout rules (owner UI feedback, 2026-11-28; docs/design/ui-kit-v2.md "Layout rules"): an icon and its label are
    /// one group (a small fixed gap, never overlapping) centred in its cell with equal padding above and below, every bar icon
    /// sits in the one slot (68 % of the bar's height, centred on the left end cap), the one red "!" badge stays inside its
    /// owner, the nav always holds all five tabs (locked ones locked), the top bar's name / power never runs under the currency
    /// pills, text has one thin outline and no drop shadow, the display font is Paytone One.
    /// </summary>
    public sealed class KitLayoutRulesTests
    {
        private GameObject _host;
        private RectTransform Host => (RectTransform)_host.transform;

        [SetUp]
        public void SetUp()
        {
            KitArt.ClearCache();
            _host = new GameObject("Host", typeof(RectTransform));
            Host.sizeDelta = new Vector2(1080, 2400);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_host);
            KitArt.ClearCache();
        }

        private static Rect World(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static bool Inside(Rect inner, Rect outer, float eps = 0.01f) =>
            inner.xMin >= outer.xMin - eps && inner.xMax <= outer.xMax + eps && inner.yMin >= outer.yMin - eps && inner.yMax <= outer.yMax + eps;

        /// <summary>
        /// Every "Icon" with a sibling "Label" under <paramref name="root"/>: the boxes never overlap, the label is under the icon
        /// with the kit gap, and the group is centred in its cell (the parent; a rail entry with a timer chip excepted): the space
        /// above the icon equals the space under the label, the label is centred horizontally.
        /// </summary>
        private static int AssertIconsClearLabels(Transform root, string what)
        {
            int n = 0;
            foreach (var icon in root.GetComponentsInChildren<RectTransform>(true).Where(t => t.name == "Icon"))
            {
                var label = icon.parent.Find("Label") as RectTransform;
                if (label == null) continue;
                var ir = World(icon); var lr = World(label);
                Assert.That(ir.Overlaps(lr), Is.False, what + " " + icon.parent.name + ": icon " + ir + " overlaps label " + lr);
                Assert.That(ir.yMin - lr.yMax, Is.EqualTo(KitV2.IconLabelGap).Within(0.01f), what + " " + icon.parent.name + ": the label sits the kit gap under the icon");
                Assert.That(KitV2.IconLabelGap, Is.InRange(6f, 8f), "a small gap (6 to 8 px at 1080)");
                if (icon.parent.Find("Timer") == null)
                {
                    var cell = World((RectTransform)icon.parent);
                    float top = cell.yMax - ir.yMax, bottom = lr.yMin - cell.yMin;
                    Assert.That(top, Is.EqualTo(bottom).Within(0.05f), what + " " + icon.parent.name + ": padding above the icon " + top + " = under the label " + bottom);
                    Assert.That(lr.center.x, Is.EqualTo(cell.center.x).Within(0.05f), what + " " + icon.parent.name + ": the label is centred (left = right)");
                }
                var t = label.GetComponent<TMP_Text>();
                Assert.That(t.fontSize * KitV2.LabelLine, Is.LessThanOrEqualTo(lr.height / Mathf.Max(1, t.text.Split('\n').Length) + 1), what + ": the label box holds its glyphs");
                n++;
            }
            return n;
        }

        /// <summary>A square, fully opaque icon (its opaque cut is itself, so its box is the whole slot).</summary>
        private static Sprite Square() => Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

        [Test]
        public void IconOverLabel_TheBoxesNeverOverlap_InEveryKitBuilder()
        {
            var s = Square();
            var design = KitV2.Place(Host, "Design", 0, 0, 1080, 2400);
            KitV2.QuickBand(design, 1600, new List<KitV2.QuickEntry>
            {
                new KitV2.QuickEntry { Name = "A", Label = "Portal Map", Icon = s }, new KitV2.QuickEntry { Name = "B", Label = "Chapter", Icon = s },
                new KitV2.QuickEntry { Name = "C", Label = "Patrol", Icon = s }, new KitV2.QuickEntry { Name = "D", Label = "Dark Side", Icon = s },
            });
            KitV2.SideRail(design, "Rail", 20, 400, new List<KitV2.RailEntry>
            {
                new KitV2.RailEntry { Name = "Offer", Label = "Offer", Icon = s, Timer = () => "16h 00m" },
                new KitV2.RailEntry { Name = "Rain", Label = "Diamond Rain", Icon = s, Timer = () => "2d", Badge = true },
                new KitV2.RailEntry { Name = "Fund", Label = "Growth Fund", Icon = s, Badge = true },
                new KitV2.RailEntry { Name = "Mail", Label = "Mail", Icon = s },
            }, null);
            KitV2.EdgeTab(design, true, 1900, s, "Guild", "Guild", null);
            KitV2.EdgeTab(design, false, 1900, s, "Modes", "Modes", null);
            KitV2.Nav(Host, new List<KitTab> { new KitTab { Id = "shop", Icon = s, Label = "Shop" }, new KitTab { Id = "home", Icon = s, Label = "Planet", Active = true, Badge = true } }, out _);
            int n = AssertIconsClearLabels(Host, "home");
            Assert.That(n, Is.EqualTo(4 + 4 + 2 + 1), "quick band, rail, edge tabs, the active nav tab");
        }

        [Test]
        public void IconLabel_ShrinksTheIcon_NotTheGap_TheGroupCentredWithEqualPadding()
        {
            var cell = KitV2.Place(Host, "Cell", 0, 0, 220, 144);
            var (icon, label) = KitV2.IconLabel(cell, Square(), "Laboratory", 0, 0, 220, 144, 200, 32, 20, 8);
            Assert.That(icon.rectTransform.sizeDelta.x, Is.LessThan(200), "the icon gives way");
            var ir = World(icon.rectTransform); var lr = World(label.rectTransform); var cr = World(cell);
            Assert.That(ir.yMin - lr.yMax, Is.EqualTo(KitV2.IconLabelGap).Within(0.01f));
            Assert.That(cr.yMax - ir.yMax, Is.EqualTo(lr.yMin - cr.yMin).Within(0.01f), "top padding = bottom padding");
            Assert.That(cr.yMax - ir.yMax, Is.GreaterThanOrEqualTo(8 - 0.01f), "at least the minimum padding");
            Assert.That(ir.center.x, Is.EqualTo(cr.center.x).Within(0.01f), "the icon is centred (left = right)");
            Assert.That(lr.center.x, Is.EqualTo(cr.center.x).Within(0.01f));

            // a roomy cell: the icon keeps its maximum and the group sits in the middle (no label pinned to the bottom)
            var big = KitV2.Place(Host, "Big", 0, 200, 238, 171);
            var (i2, l2) = KitV2.IconLabel(big, Square(), "Chapter", 4, 0, 230, 171, 100, 31, 20, 10);
            var br = World(big); var i2r = World(i2.rectTransform); var l2r = World(l2.rectTransform);
            Assert.That(br.yMax - i2r.yMax, Is.EqualTo(l2r.yMin - br.yMin).Within(0.01f));
            Assert.That(l2r.yMin - br.yMin, Is.GreaterThan(10), "not pinned to the bottom");

            // a row: a wide and a tall icon put their labels on the same line, the wide one stands on the slot's floor
            var wide = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 2), new Vector2(0.5f, 0.5f));
            var a = KitV2.Place(Host, "A", 0, 400, 238, 171);
            var b = KitV2.Place(Host, "B", 238, 400, 238, 171);
            var (wi, wl) = KitV2.IconLabel(a, wide, "Portal Map", 4, 0, 230, 171, 100, 31, 20, 10);
            var (ti, tl) = KitV2.IconLabel(b, Square(), "Patrol", 4, 0, 230, 171, 100, 31, 20, 10);
            Assert.That(World(wl.rectTransform).yMax, Is.EqualTo(World(tl.rectTransform).yMax).Within(0.01f), "the labels line up");
            Assert.That(World(wi.rectTransform).yMin - World(wl.rectTransform).yMax, Is.EqualTo(KitV2.IconLabelGap).Within(0.01f), "the wide icon sits the gap above its label");
            Assert.That(World(wi.rectTransform).height, Is.LessThan(World(ti.rectTransform).height), "its box hugs the art");
        }

        private static void AssertInSlot(Image icon, RectTransform bar, float h, string what)
        {
            Assert.That(icon.transform.parent, Is.SameAs(bar), what + " sits inside its bar");
            var rt = icon.rectTransform;
            Assert.That(rt.anchorMin, Is.EqualTo(new Vector2(0, 0.5f)), what);
            Assert.That(rt.anchorMax, Is.EqualTo(new Vector2(0, 0.5f)), what);
            Assert.That(rt.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), what);
            Assert.That(rt.anchoredPosition.x, Is.EqualTo(h / 2).Within(0.01f), what + ": centred on the left end cap");
            Assert.That(rt.anchoredPosition.y, Is.EqualTo(0).Within(0.01f), what + ": vertically centred");
            Assert.That(rt.sizeDelta.x, Is.EqualTo(rt.sizeDelta.y), what + ": square");
            float slot = rt.sizeDelta.x / (KitArt.IsBarIcon(icon.sprite) ? 1 : KitV2.BarIconFill);
            Assert.That(slot, Is.EqualTo(h * KitV2.BarIconFraction).Within(0.01f), what + ": the one slot size");
            Assert.That(icon.preserveAspect, Is.True, what);
        }

        [Test]
        public void BarIcons_OneSlot_CentredInTheLeftEndCap()
        {
            var hud = BattleHud.Build(Host, true, null, null, null);
            foreach (var (bar, icon) in new[] { ("RunLevel", "ExpIcon"), ("HpBar", "HeartIcon"), ("AtkPill", "SwordIcon"), ("DefPill", "ShieldIcon"), ("CoinsChip", "CoinIcon") })
            {
                var b = hud.Root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == bar);
                AssertInSlot(b.Find(icon).GetComponent<Image>(), b, BattleHud.RowH, "battle " + icon);
            }
            var slice = SliceHud.Build(Host, 720, null, null, true);
            float sh = BattleHud.RowH; // the battle's strip, scaled as a whole (its parts in board px)
            foreach (var (bar, icon) in new[] { ("RunLevel", "ExpIcon"), ("HpBar", "HeartIcon"), ("AtkPill", "SwordIcon"), ("DefPill", "ShieldIcon"), ("CoinsChip", "CoinIcon") })
            {
                var b = (RectTransform)slice.Root.Find(bar);
                AssertInSlot(b.Find(icon).GetComponent<Image>(), b, sh, "run " + icon);
            }
            // the currency pill (owner playtest 2026-12-02): a bigger icon than the bar slot, centred on the left end cap, square
            var pill = KitV2.CurrencyPill(Host, 0, 0, KitV2.GridPillWidth, KitV2.CurrencyIcon(Currencies.Diamonds), "1610", null, "Pill");
            var pi = pill.Find("Icon").GetComponent<RectTransform>();
            Assert.That(pi.anchoredPosition.x, Is.EqualTo(KitV2.GridPillHeight / 2).Within(4f), "currency pill: on the left end cap");
            Assert.That(pi.sizeDelta.x, Is.EqualTo(pi.sizeDelta.y).And.GreaterThan(KitV2.GridPillHeight), "currency pill: a big square icon");
            Assert.That(pill.Find("Plus"), Is.Null, "no +: the whole pill is the button");
        }

        [Test]
        public void NormalisedBarIcons_DrawWhole_OthersTrimmed()
        {
            var hp = KitArt.Get("icon_hp");
            Assert.That(hp, Is.Not.Null);
            Assert.That(KitArt.IsBarIcon(hp), Is.True, "the normalised set is drawn on its full canvas");
            var bar = KitV2.Place(Host, "Bar", 0, 0, 400, 80);
            Assert.That(KitV2.BarIcon(bar, hp).sprite, Is.SameAs(hp), "never trimmed: trimming throws the centring away");
            var sword = HudArt.Icon("sword");
            Assert.That(KitArt.IsBarIcon(sword), Is.False);
            Assert.That(KitV2.BarIcon(bar, sword, "Sword").rectTransform.sizeDelta.x, Is.EqualTo(80 * KitV2.BarIconFraction * KitV2.BarIconFill).Within(0.01f));
        }

        [Test]
        public void Badges_StayInsideTheirOwner()
        {
            foreach (var size in new[] { new Vector2(60, 60), new Vector2(176, 176), new Vector2(213, 85) })
                {
                    var owner = KitV2.Place(Host, "Owner", 100, 100, size.x, size.y);
                    var b = KitV2.Badge(owner);
                    Assert.That(Inside(World(b), World(owner)), Is.True, "in " + size + ": " + World(b) + " outside " + World(owner));
                    Assert.That(b.sizeDelta, Is.EqualTo(new Vector2(KitV2.BadgeSize, KitV2.BadgeSize)));
                    Object.DestroyImmediate(owner.gameObject);
                }
            // the builders: nav tiles and rail entries, every badge inside its tile / the rail
            var s = HudArt.Icon("skull");
            var design = KitV2.Place(Host, "Design", 0, 0, 1080, 2400);
            var rail = KitV2.SideRail(design, "Rail", 879, 400, new List<KitV2.RailEntry>
            {
                new KitV2.RailEntry { Name = "Quests", Label = "Quests", Icon = s, Badge = true },
                new KitV2.RailEntry { Name = "Mail", Label = "Mail", Icon = s, Badge = true },
                new KitV2.RailEntry { Name = "Invasion", Label = "Invasion", Icon = s, Badge = true, Timer = () => "2h" },
            }, null);
            KitV2.Nav(Host, new List<KitTab>
            {
                new KitTab { Id = "shop", Icon = s, Label = "Shop", Badge = true }, new KitTab { Id = "worm", Icon = s, Label = "Worm", Badge = true, Active = true },
                new KitTab { Id = "home", Icon = s, Label = "Planet" }, new KitTab { Id = "city", Icon = s, Label = "City", Badge = true },
            }, out _);
            var badges = Host.GetComponentsInChildren<RectTransform>(true).Where(t => t.name == "Badge").ToList();
            Assert.That(badges.Count, Is.EqualTo(3 + (KitV2.NavStyle == KitV2.NavLayout.Touching ? 2 : 3)), "the touching nav's active tab carries no marker (you are there)");
            foreach (var b in badges)
            {
                Assert.That(Inside(World(b), World((RectTransform)b.parent)), Is.True, b.parent.name + "'s badge stays inside it");
                if (b.IsChildOf(rail)) Assert.That(Inside(World(b), World(rail)), Is.True, "rail badges stay on the rail");
                Assert.That(b.GetComponentsInChildren<Image>(true).Any(i => i.color == Color.white && i.sprite == UiShapes.Circle && i.name == "White"), Is.False, "no white / black ring around the badge");
            }
        }

        [Test]
        public void Badges_NeverCoverTheOwnersCaption()
        {
            var feed = (RectTransform)KitV2.SmallButton(Host, "button_small_yellow", 874, 29, 179, 85, KitV2.Yellow, "Feed", null, "Feed").transform;
            var b = KitV2.Badge(feed);
            Assert.That(World((RectTransform)feed.Find("Label")).xMax, Is.LessThanOrEqualTo(World(b).xMin + 0.01f), "the board caption ends left of the badge");
            var button = Ui.Button(Host, "Passes", null, Theme.Accent, 200, 80);
            ((RectTransform)button.transform).sizeDelta = new Vector2(200, 80); // as its layout sizes it
            var dot = Kit.NotifyDot(button.transform);
            var caption = button.GetComponentsInChildren<TMP_Text>(true).First(t => !t.transform.IsChildOf(dot));
            Assert.That(caption.rectTransform.offsetMax.x, Is.LessThanOrEqualTo(-(dot.sizeDelta.x + KitV2.BadgeInset)), "the button caption ends left of the dot");
            Assert.That(Inside(World(dot), World((RectTransform)button.transform)), Is.True, "the dot stays inside the button");
        }

        [Test]
        public void OneMarker_EveryBadgeIsTheRedExclamation()
        {
            var s = HudArt.Icon("skull");
            var design = KitV2.Place(Host, "Design", 0, 0, 1080, 2400);
            KitV2.SideRail(design, "Rail", 879, 400, new List<KitV2.RailEntry>
            {
                new KitV2.RailEntry { Name = "Quests", Label = "Quests", Icon = s, Badge = true },
                new KitV2.RailEntry { Name = "Mail", Label = "Mail", Icon = s, Badge = true },
            }, null);
            KitV2.Nav(Host, new List<KitTab>
            {
                new KitTab { Id = "shop", Icon = s, Label = "Shop", Badge = true }, new KitTab { Id = "worm", Icon = s, Label = "Worm", Badge = true },
                new KitTab { Id = "planet", Icon = s, Label = "Planet", Active = true },
            }, out _);
            var owner = KitV2.Place(Host, "Owner", 0, 0, 200, 200);
            Kit.NotifyDot(owner);
            var summon = KitV2.Place(Host, "Summon", 300, 0, 200, 200);
            SummonKit.Badge(summon, 13);
            var badges = Host.GetComponentsInChildren<RectTransform>(true).Where(t => t.name == "Badge" || t.name == "NotifyDot").ToList();
            Assert.That(badges.Count, Is.EqualTo(2 + 2 + 1 + 1));
            foreach (var b in badges)
            {
                Assert.That(b.Find("Text").GetComponent<TMP_Text>().text, Is.EqualTo("!"), b.parent.name + ": the red \"!\", never a word or a count");
                Assert.That(b.sizeDelta, Is.EqualTo(new Vector2(KitV2.BadgeSize, KitV2.BadgeSize)), b.parent.name + ": one size");
                Assert.That(b.Find("Red").GetComponent<Image>().color, Is.EqualTo(KitV2.BadgeRedFill), b.parent.name + ": the flat red dot");
            }
        }

        [Test]
        public void Nav_AlwaysFiveTabs_LockedOnesDimmedWithTheLock()
        {
            var s = HudArt.Icon("skull");
            KitV2.Nav(Host, new List<KitTab>
            {
                new KitTab { Id = "shop", Icon = s, Label = "Shop" }, new KitTab { Id = "worm", Icon = s, Label = "Worm", Badge = true },
                new KitTab { Id = "planet", Icon = s, Label = "Planet", Active = true }, new KitTab { Id = "city", Icon = s, Label = "City", Locked = true, Badge = true },
                new KitTab { Id = "arena", Icon = s, Label = "Arena", Locked = true },
            }, out _, KitV2.NavLayout.Spaced);
            var tiles = Host.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("Tab:")).ToList();
            Assert.That(tiles.Select(t => t.name), Is.EqualTo(new[] { "Tab:shop", "Tab:worm", "Tab:planet", "Tab:city", "Tab:arena" }));
            for (int i = 1; i < tiles.Count; i++)
                Assert.That(World(tiles[i]).center.x - World(tiles[i - 1]).center.x, Is.EqualTo(KitV2.NavPitch).Within(0.01f), "the board's fixed slots");
            foreach (var id in new[] { "Tab:city", "Tab:arena" })
            {
                var t = tiles.First(x => x.name == id);
                Assert.That(t.Find("Lock"), Is.Not.Null, id + ": the lock");
                Assert.That(t.Find("Icon").GetComponent<Image>().color, Is.EqualTo(KitV2.LockedTint), id + ": dimmed");
                Assert.That(t.Find("Badge"), Is.Null, id + ": a locked tab has nothing to do");
                Assert.That(Inside(World((RectTransform)t.Find("Lock")), World((RectTransform)t.Find("Icon"))), Is.True, id + ": the lock sits on the icon");
            }
            Assert.That(tiles.First(x => x.name == "Tab:worm").Find("Lock"), Is.Null);
            Assert.That(tiles.First(x => x.name == "Tab:worm").Find("Badge"), Is.Not.Null);
        }

        private static List<KitTab> FiveTabs(Sprite s, int active) => new List<KitTab>
        {
            new KitTab { Id = "shop", Icon = s, Label = "Shop", Badge = true, Active = active == 0 },
            new KitTab { Id = "worm", Icon = s, Label = "Worm", Badge = true, Active = active == 1 },
            new KitTab { Id = "planet", Icon = s, Label = "Planet", Active = active == 2 },
            new KitTab { Id = "city", Icon = s, Label = "City", Badge = active != 3, Locked = active != 3, Active = active == 3 },
            new KitTab { Id = "arena", Icon = s, Label = "Arena", Locked = active != 4, Active = active == 4 },
        };

        [Test]
        public void Nav_Touching_TilesFillTheWidthEdgeToEdge_EveryActiveTabCentred()
        {
            Assert.That(KitV2.NavStyle, Is.EqualTo(KitV2.NavLayout.Touching), "the owner's touching nav is the default");
            var s = HudArt.Icon("skull");
            for (int active = -1; active < 5; active++)
            {
                var bar = KitV2.Nav(Host, FiveTabs(s, active), out _);
                var nav = World((RectTransform)bar.Find("Nav"));
                var tiles = bar.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("Tab:")).ToList();
                string what = "active " + active;
                Assert.That(tiles.Count, Is.EqualTo(5), what);
                Assert.That(World(tiles[0]).xMin, Is.EqualTo(nav.xMin).Within(0.01f), what + ": the first tile starts at the left edge");
                Assert.That(World(tiles[4]).xMax, Is.EqualTo(nav.xMin + KitV2.DesignWidth).Within(0.01f), what + ": the last ends at the right edge");
                for (int i = 1; i < tiles.Count; i++)
                    Assert.That(World(tiles[i]).xMin, Is.EqualTo(World(tiles[i - 1]).xMax).Within(0.01f), what + ": " + tiles[i - 1].name + " and " + tiles[i].name + " share their edge");
                for (int i = 0; i < tiles.Count; i++)
                {
                    var tile = tiles[i];
                    var r = World(tile);
                    bool isActive = i == active;
                    Assert.That(r.width, Is.EqualTo(isActive ? KitV2.NavActiveWidth : KitV2.NavTileWidth(5, active >= 0)).Within(0.01f), what + " " + tile.name);
                    var icon = tile.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Icon");
                    Assert.That(World(icon).center.x, Is.EqualTo(r.center.x).Within(0.05f), what + " " + tile.name + ": the icon is centred on its tile");
                    if (isActive)
                    {
                        var label = tile.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Label");
                        Assert.That(World(label).center.x, Is.EqualTo(r.center.x).Within(0.05f), what + ": the label is centred on its tile");
                        Assert.That(World(icon).yMax, Is.GreaterThan(r.yMax), what + ": the active icon rises over its tile");
                        Assert.That(World(icon).yMin, Is.GreaterThanOrEqualTo(World(label).yMax), what + ": the icon stays above its label");
                        Assert.That(r.yMax, Is.GreaterThan(World(tiles[active == 0 ? 1 : 0]).yMax), what + ": the active tile is raised");
                        Assert.That(tile.Find("Badge"), Is.Null, what + ": no marker on the tab you are on");
                    }
                    else
                    {
                        Assert.That(Inside(World(icon), r), Is.True, what + " " + tile.name + ": the icon stays on its tile");
                        var badge = tile.Find("Badge") as RectTransform;
                        if (badge != null) Assert.That(Inside(World(badge), r), Is.True, what + " " + tile.name + ": the badge stays inside");
                    }
                }
                Object.DestroyImmediate(bar.gameObject);
            }
        }

        [Test]
        public void Nav_EveryLayout_IconsCentredOnTheirTiles()
        {
            var s = HudArt.Icon("skull");
            foreach (var layout in new[] { KitV2.NavLayout.Spaced, KitV2.NavLayout.Touching })
                for (int active = 0; active < 5; active++)
                {
                    var bar = KitV2.Nav(Host, FiveTabs(s, active), out _, layout);
                    foreach (var tile in bar.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("Tab:")))
                    {
                        var icon = tile.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Icon");
                        Assert.That(World(icon).center.x, Is.EqualTo(World(tile).center.x).Within(0.05f), layout + " active " + active + " " + tile.name);
                        var lockRt = tile.Find("Lock") as RectTransform;
                        if (lockRt != null) Assert.That(World(lockRt).center.x, Is.EqualTo(World(tile).center.x).Within(0.05f), layout + " " + tile.name + ": the lock too");
                    }
                    Object.DestroyImmediate(bar.gameObject);
                }
        }

        [Test]
        public void UnlockBanner_EveryOption_FitsAndNothingOverlaps()
        {
            var s = HudArt.Icon("skull");
            foreach (KitV2.UnlockBanner style in System.Enum.GetValues(typeof(KitV2.UnlockBanner)))
                foreach (long toGo in new long[] { 0, 1, 5 })
                {
                    var info = new KitV2.UnlockBannerInfo { LevelsToGo = toGo, Level = 30, Cleared = 30 - toGo, Progress = 1 - toGo / 10f, Name = "Arena", Icon = s };
                    var banner = KitV2.UnlockBannerView(Host, style, info);
                    string what = style + " (" + toGo + " to go)";
                    var b = World(banner);
                    Assert.That(b.width, Is.EqualTo(KitV2.BannerWidth).Within(0.01f), what);
                    Assert.That(b.height, Is.EqualTo(KitV2.BannerHeight).Within(0.01f), what);
                    var pieces = banner.Cast<Transform>().Select(t => (RectTransform)t).Where(t => t.name != "Bg").ToList();
                    Assert.That(pieces.Count, Is.GreaterThanOrEqualTo(style == KitV2.UnlockBanner.Pill ? 1 : 2), what); // the pill: just its line (owner 2026-12-02)
                    foreach (var p in banner.GetComponentsInChildren<RectTransform>(true).Where(t => t != banner))
                        Assert.That(Inside(World(p), b), Is.True, what + ": " + p.name + " stays inside the banner");
                    for (int i = 0; i < pieces.Count; i++)
                        for (int j = i + 1; j < pieces.Count; j++)
                            Assert.That(World(pieces[i]).Overlaps(World(pieces[j])), Is.False, what + ": " + pieces[i].name + " overlaps " + pieces[j].name);
                    var line = banner.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "TeaserText");
                    Assert.That(line.text, Is.EqualTo(KitV2.BannerLine(style, toGo, 30)), what);
                    Assert.That(line.font, Is.SameAs(Ui.DisplayFont), what + ": Paytone One");
                    Assert.That(banner.GetComponentsInChildren<RectTransform>(true).Any(t => t.name == "Badge" || t.name == "NotifyDot"), Is.False, what + ": no marker (one-marker rule)");
                    var texts = banner.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToList();
                    Assert.That(texts.Any(t => t.Contains(".")), Is.False, what + ": round numbers");
                    if (style == KitV2.UnlockBanner.Tile) Assert.That(texts, Does.Contain("Arena"), what + ": C names the feature");
                    else Assert.That(texts.Any(t => t.Contains("Arena")), Is.False, what + ": A and B keep the surprise");
                    if (style == KitV2.UnlockBanner.Tile) // the pill is just its line now (owner 2026-12-02), the band has no icon
                        Assert.That(banner.GetComponentsInChildren<RectTransform>(true).Any(t => t.name == "Lock"), Is.True, what + ": the locked feature's icon carries the lock");
                    Object.DestroyImmediate(banner.gameObject);
                }
        }

        [Test]
        public void TopBar_NameAndPower_NeverRunUnderThePills_LongNamesEndInAnEllipsis()
        {
            using (var f = new AppFixture())
            {
                f.Service.State.DisplayName = "Wigglesworth the Magnificent of the Toxic Swamp";
                f.Service.DevGrant(new[] { RogueStars.Rules.Core.Reward.Cur(Currencies.Ore, 500) }); // a third pill
                f.App.Router.Reset(new HubScreen());
                f.App.Bar.Rebuild();
                var all = f.Canvas.GetComponentsInChildren<RectTransform>(true);
                var name = all.First(t => t.name == "Name").GetComponent<TMP_Text>();
                var power = all.First(t => t.name == "Power" && t.parent.name == "ProfileChip");
                var pills = all.Where(t => t.name.StartsWith("ChipBg:")).ToList();
                Assert.That(pills.Count, Is.GreaterThanOrEqualTo(2));
                float firstPill = pills.Min(p => World(p).xMin);
                foreach (var rt in new[] { name.rectTransform, power, all.First(t => t.name == "PowerIcon") })
                    Assert.That(World(rt).xMax, Is.LessThanOrEqualTo(firstPill + 0.01f), rt.name + " ends left of the first pill");
                // TMP ellipsis overflow (rollout A): the full name stays in text, the drawn line is cut and ends in "…"
                name.ForceMeshUpdate();
                Assert.That(name.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
                Assert.That(name.isTextTruncated, Is.True, "the long name is cut");
                var drawn = name.textInfo.characterInfo.Take(name.textInfo.characterCount).Where(c => c.isVisible).Select(c => c.character).ToArray();
                Assert.That(drawn, Does.Contain('…'), "the drawn line ends in an ellipsis");
                Assert.That(drawn.Length, Is.LessThan(f.Service.State.DisplayName.Length));
                Assert.That(power.GetComponent<TMP_Text>().text, Does.Not.Contain("·").And.Not.Contain("ONLINE").And.Not.Contain("OFFLINE"), "the worm's power only");
                var icon = all.First(t => t.name == "PowerIcon");
                Assert.That(icon.GetComponentsInChildren<Image>(true).Any(i => i.sprite == HudArt.Icon("sword")), Is.False, "the power icon, never the attack sword");
                Assert.That(icon.GetComponentsInChildren<Image>(true).Any(i => i.sprite == KitV2.PowerGlyph()) || KitArt.Get("power_icon") != null, Is.True);
            }
        }

        [Test]
        public void Text_OneThinOutline_NoDropShadow_PaytoneOne()
        {
            Assert.That(Ui.DisplayFont.name, Is.EqualTo(KitLabel.DisplayFont), "the display font (Paytone One SDF)");
            Assert.That(Ui.BodyFont.name, Is.EqualTo(KitLabel.BodyFont));
            var texts = new[]
            {
                KitV2.Text(Host, "START", 0, 0, 500, 100, 101.3f),
                Kit.Title(Host, "Season 3", 42),
                SliceKit.Chunky(Host, "4410 / 4500", 44),
                SummonKit.Chunky(Host, "Packs", 32, Color.white, TextAnchor.MiddleCenter),
                Kit.Legible(Ui.Label(Host, "NEXT")),
            };
            foreach (var t in texts)
            {
                // TMP (rollout A): the Outlined preset = one thin navy SDF outline, no underlay (drop shadow), no mesh effects
                Assert.That(t.GetComponents<Shadow>(), Is.Empty, t.text + ": no mesh effect");
                Assert.That(KitLabel.IsOutlined(t), Is.True, t.text + ": the Outlined preset");
                var m = t.fontSharedMaterial;
                Assert.That(m.IsKeywordEnabled("UNDERLAY_ON"), Is.False, t.text + ": no drop shadow");
                Assert.That(m.GetFloat(TMPro.ShaderUtilities.ID_OutlineWidth), Is.LessThanOrEqualTo(0.25f), t.text + ": thin");
            }
            Assert.That(KitLabel.StyleOf(KitV2.Text(Host, "plain", 0, 0, 100, 40, 30, outline: false)), Is.EqualTo(KitLabelStyle.Plain));
        }

        [Test]
        public void Stamina_IsTheApprovedBlueBolt_OneKitId()
        {
            var icon = KitV2.CurrencyIcon(Currencies.Stamina);
            Assert.That(icon, Is.Not.Null);
            Assert.That(icon, Is.SameAs(KitArt.Get(KitArt.StaminaIcon)).And.Not.SameAs(ScreenArt.Icon("stamina")), "one id: the imported icon_stamina, not the code bolt");
            Assert.That(KitV2.StaminaIcon(), Is.SameAs(icon));
            Assert.That(SummonArt.CurrencyIcon(Currencies.Stamina), Is.SameAs(icon), "every stamina icon in kit chrome is the same bolt");
            Assert.That(ResourceBar.KitCurrencyIcon(Currencies.Stamina), Is.SameAs(icon));
            // lists / rewards / shop: the approved currency bolt (stamina_bolt_core), never the generic token
            Assert.That(SummonArt.IconOfCurrency(Currencies.Stamina), Is.EqualTo("stamina"));
            // rewards show the same bolt as the bar (owner playtest 2026-12-02: one currency icon everywhere)
            Assert.That(SummonArt.RewardIcon(new RogueStars.Rules.Core.Reward(RogueStars.Rules.Core.RewardKinds.Currency, Currencies.Stamina, 5)), Is.SameAs(icon));
        }
    }
}
