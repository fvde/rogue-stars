using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Owner review 2026-11-29 (Worm, Laboratory, Aliens): part icons centred by their visible art at one visual size; the
    /// Laboratory's calm wall, kit v3 node cards with full names and state words (no initials) and ribbon lane headers; the
    /// Aliens screen without squad buttons (the squad is managed only at the Launch Pod), the alien details as a sub-menu and
    /// the squad on lit rarity pedestals.
    /// </summary>
    public sealed class ScreenReviewDTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        // ---- worm: part icons ----

        [Test]
        public void PartIcons_EveryIconIsMeasured_AndTheTableMatchesTheArtFolder()
        {
            var files = Directory.GetFiles(Path.Combine(Application.dataPath, "Art/Resources", PartArt.Folder), "*.png").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToList();
            Assert.That(PartIconMetrics.ById.Keys.OrderBy(x => x), Is.EqualTo(files), "rerun tools/art/part_centres.py after re-importing part art");
            foreach (var def in C.PartsConfig.Defs.Values) Assert.That(PartArt.Metric(def.Id).HasValue, Is.True, def.Id);
        }

        [Test]
        public void IconFrame_MovesTheVisibleMassOntoTheCentre_AndEvensOutTheSize()
        {
            // no metric: the plain centred fit
            var plain = PartArt.IconFrame(1.5f, null);
            Assert.That(plain.center.x, Is.EqualTo(0.5f).Within(1e-4)); Assert.That(plain.width, Is.EqualTo(1f).Within(1e-4));
            // mass left and low in a wide icon: the icon moves right and up
            var f = PartArt.IconFrame(1.5f, new PartIconMetric(0.4f, 0.45f, PartArt.TargetCover));
            Assert.That(f.center.x, Is.GreaterThan(0.5f)); Assert.That(f.center.y, Is.GreaterThan(0.5f));
            Assert.That(f.width, Is.EqualTo(1f).Within(1e-4), "at the target cover the size stays");
            // the drawn mass centre lands near the box centre: box x of the mass = frame x + width * centre, drawn wide
            float massX = f.xMin + f.width * 0.4f;
            Assert.That(Mathf.Abs(massX - 0.5f), Is.LessThan(Mathf.Abs(0.4f - 0.5f)), "closer to the centre than before");
            // a blocky icon shrinks, a slim one grows, both within the bounds
            Assert.That(PartArt.IconFrame(1, new PartIconMetric(0.5f, 0.5f, 0.68f)).width, Is.LessThan(1f).And.GreaterThanOrEqualTo(PartArt.MinScale - 1e-4f));
            Assert.That(PartArt.IconFrame(1, new PartIconMetric(0.5f, 0.5f, 0.3f)).width, Is.GreaterThan(1f).And.LessThanOrEqualTo(PartArt.MaxScale + 1e-4f));
            // the shift is bounded
            var far = PartArt.IconFrame(1, new PartIconMetric(0.0f, 1.0f, PartArt.TargetCover));
            Assert.That(Mathf.Abs(far.center.x - 0.5f), Is.LessThanOrEqualTo(PartArt.MaxShift + 1e-4f));
        }

        [Test]
        public void PartTile_PlacesTheIconByItsFrame()
        {
            var def = C.PartsConfig.Defs.Values.First(d => PartArt.Metric(d.Id).HasValue && PartArt.Icon(d) != null);
            var holder = Ui.Rect(_f.App.ModalLayer, "Holder");
            var tile = PartTileView.Build(holder, new PartTileView.Data { Def = def, Kind = def.Kind, Rarity = 2, Level = 1 }, PartTileView.GridTile, null, "Tile");
            var icon = (RectTransform)tile.Find("Icon");
            float ix = PartTileView.GridTile * 0.177f, isz = PartTileView.GridTile * 0.646f;
            var r = PartArt.IconRect(PartArt.Icon(def), def.Id, ix, ix, isz, PartTileView.IconFill);
            Assert.That(icon.sizeDelta.x, Is.EqualTo(r.width).Within(0.5f));
            Assert.That(icon.sizeDelta.y, Is.EqualTo(r.height).Within(0.5f), "the rect is the drawn art: a wide icon is not pinned to the box's top by the pivot");
            var sprite = PartArt.Icon(def);
            Assert.That(icon.sizeDelta.x / icon.sizeDelta.y, Is.EqualTo(sprite.rect.width / sprite.rect.height).Within(0.01f));
            // the drawn art's centre is the box centre moved by the frame's shift (never more than MaxShift)
            float cy = -icon.anchoredPosition.y + icon.sizeDelta.y / 2;
            Assert.That(Mathf.Abs(cy - (ix + isz / 2)), Is.LessThanOrEqualTo(PartArt.MaxShift * isz + 0.5f));
        }

        // ---- laboratory ----

        private void LabReady()
        {
            _f.Service.DevGrant(new[] { new Reward(RewardKinds.Blueprint, ContentDb.LaboratoryId, 1), new Reward(RewardKinds.Alien, "alien_zib", 1) });
            var b = new CityBuilding { Uid = ContentDb.LaboratoryId + "#1", BlueprintId = ContentDb.LaboratoryId, Placed = true, Level = 1, X = 11, Y = 8 };
            S.City.Buildings.Add(b);
            AlienSystem.Owned(S, "alien_zib").WorkBuildingId = b.Uid;
            CityLayout.Invalidate(S);
            _f.Service.Refresh(_ => { });
        }

        [Test]
        public void Laboratory_NodesAreKitCards_WithFullNames_StateWords_AndNoInitials()
        {
            LabReady();
            _f.App.Open("laboratory");
            var screen = (LaboratoryScreen)_f.App.Router.Current;
            // owner playtest 2026-12-03: every research is a tile (its icon, its level bottom-right) with its full name under it
            foreach (var d in C.LabResearch.Values)
            {
                var node = screen.Root.GetComponentsInChildren<Button>(true).First(b => b.name == "LabNode:" + d.Id).transform;
                var texts = node.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name != "Check").GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First().text);
                Assert.That(texts["Name"], Is.EqualTo(d.Name), d.Id + ": the full name");
                Assert.That(texts["Amount"], Is.EqualTo(LaboratorySystem.Entry(S, d.Id).Level + "/" + d.Levels.Count), d.Id + ": the level on the tile");
                Assert.That(node.Find("Tile") ?? node.Find("TileHolder"), Is.Not.Null, d.Id + ": a tile");
            }
            // the research detail is THE skill card: icon, title with the level, its text and the increase (owner 2026-12-03)
            screen.NodeModal("lab_atk_1");
            var card = _f.App.ModalLayer.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "LabCard:lab_atk_1");
            Assert.That(card, Is.Not.Null, "the shared skill card");
            var words = System.Text.RegularExpressions.Regex.Replace(card.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "SkillText").text, "<[^>]+>", "");
            Assert.That(words, Does.Contain("Lv 0 » 1: Attack 0 » +1%"), words);
            RogueStars.Client.UiKit.Ui.Clear(_f.App.ModalLayer);
            Assert.That(LaboratoryScreen.StateLine(LabNodeState.Available, 0, 5, 0), Is.EqualTo("Available · Level 0/5"));
            Assert.That(LaboratoryScreen.StateLine(LabNodeState.Locked, 0, 5, 0), Is.EqualTo("Locked · Level 0/5"));
            Assert.That(LaboratoryScreen.NodeIcon(C.LabNode("lab_hp_1")), Is.EqualTo(Kit3Art.Icons + "health"));
            Assert.That(LaboratoryScreen.NodeIcon(C.LabNode("lab_atk_1")), Is.EqualTo(Kit3Art.Icons + "attack"));
            // the calm wall: a scrim over the backdrop; lane headers on ribbons
            Assert.That(screen.Root.GetComponentsInChildren<Image>(true).Any(i => i.name == "Scrim"), Is.True);
            Assert.That(screen.Root.GetComponentsInChildren<RectTransform>(true).Count(r => r.name == "LaneHeader"), Is.EqualTo(LabTreeLayout.Branches(C).Count));
            Assert.That(LaboratoryScreen.LaneRibbon("offense"), Is.EqualTo("red"));
        }

        // ---- aliens ----

        private void Aliens()
        {
            _f.Service.DevGrant(new[] { new Reward(RewardKinds.Alien, "alien_blorp", 1), new Reward(RewardKinds.Alien, "alien_zib", 1) });
            var pod = new CityBuilding { Uid = ContentDb.LaunchPodId + "#1", BlueprintId = ContentDb.LaunchPodId, Placed = true, Level = 1, X = 3, Y = 3 };
            S.City.Buildings.Add(pod);
            AlienSystem.Owned(S, "alien_blorp").WorkBuildingId = pod.Uid;
            S.Aliens.Squad.Clear();
            S.Aliens.Squad.Add("alien_blorp");
            S.Flags.Add(Features.DevUnlockAllFlag); // the squad commands need the Aliens feature
            CityLayout.Invalidate(S);
            _f.Service.Refresh(_ => { });
        }

        [Test]
        public void Aliens_NoSquadButtons_TheDetailIsASubMenu_AndTheSquadStandsOnLitPedestals()
        {
            Aliens();
            var screen = new AliensScreen();
            _f.App.Router.Push(screen);
            var root = screen.Root;
            Assert.That(root.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "AlienDetail"), Is.False, "no inline detail");
            Assert.That(root.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text.StartsWith(AliensScreen.SquadWhere)), Is.True, "says where the squad is set");

            // the squad alien on its rarity pedestal with its aura lit
            var seat = root.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Seat:0");
            var rarity = (int)C.AlienType("alien_blorp").Rarity;
            Assert.That(seat.Find("Pedestal").GetComponent<Image>().sprite, Is.SameAs(World.ScreenArt.Glow()), "a lit pool on the ground");
            var aura = seat.Find("Aura");
            Assert.That(aura != null && aura.gameObject.activeSelf, Is.True, "lit");

            // a card tap opens the sub-menu (owner, 2026-12-01): Star up and the squad; no Breed, no Work
            root.GetComponentsInChildren<Button>(true).First(b => b.name == "Alien:alien_zib").onClick.Invoke();
            Assert.That(screen.OpenAlien, Is.EqualTo("alien_zib"));
            var sheet = _f.App.ModalLayer.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Modal:Alien");
            var buttons = sheet.GetComponentsInChildren<Button>(true).Select(b => b.name).ToList();
            Assert.That(buttons, Does.Contain("StarUp").And.Contain("JoinSquad"));
            Assert.That(buttons, Does.Not.Contain("Breed").And.Not.Contain("Assign"));
            Assert.That(sheet.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "DetailStage"), Is.True, "on its pedestal");

            // squad selection lives here now: a squad member leaves, another joins in its seat
            screen.ShowAlien("alien_blorp");
            _f.App.ModalLayer.GetComponentsInChildren<Button>(true).First(b => b.name == "LeaveSquad").onClick.Invoke();
            Assert.That(S.Aliens.Squad, Does.Not.Contain("alien_blorp"));
            screen.ShowAlien("alien_zib");
            _f.App.ModalLayer.GetComponentsInChildren<Button>(true).First(b => b.name == "JoinSquad").onClick.Invoke();
            Assert.That(S.Aliens.Squad, Does.Contain("alien_zib"));
        }
    }
}
