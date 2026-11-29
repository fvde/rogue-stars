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
    /// Owner playtest 0.1.325: every run starts with the signature pick (3 cards, from the first run on), the shop shows 3
    /// skills plus the support offers, a fork whose ways land on one tile is no choice, and the run HUD's heart no longer
    /// overlaps the level / EXP pill at phone widths.
    /// </summary>
    public sealed class Playtest325Tests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() { _f = new AppFixture(); RunScreen.InstantOutcomes = true; RunFx.Instant = true; RunScreen.BoardSpeed = 1; }

        [TearDown]
        public void TearDown()
        {
            RunScreen.InstantOutcomes = false; RunFx.Instant = false; RunScreen.BoardSpeed = 1;
            _f.Dispose();
        }

        private static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        [Test]
        public void SignaturePick_IsTheSecondUnlock_ThenEveryRunStartsWithIt_OfThreeCards()
        {
            // owner, 2026-11-27: the first levels' runs have no signature; the pick unlocks in the level-2 slot (first board: level 3)
            var first = C.MainLevel(1);
            Assert.That(Features.IsUnlocked(S, C, Features.RunSignatures), Is.False, "a brand-new player");
            bool ok = false;
            SignaturePick.StartRun(_f.App, new RunStart { PortalId = first.PortalId, LevelId = first.Id, Mode = RunMode.Normal }, r => ok = r.Ok);
            Assert.That(ok, Is.True);
            Assert.That(S.Run.Active.Phase, Is.Not.EqualTo(RunPhase.Signature), "no pick before the unlock");
            Assert.That(RunSystem.Signatures(S.Run.Active), Is.Empty);
            Assert.That(_f.Service.ExecuteNow(new RunAbandon()).Ok, Is.True);
            int from = C.Campaign.SignatureChoiceFromLevel;
            S.Counters[Requirements.MainLevelCounter] = from - 1;
            for (int n = 1; n < from; n++) S.Run.Levels[C.MainLevelId(n)] = new LevelProgress { Cleared = true, Clears = 1 };
            S.Wallet.Add(Currencies.Stamina, 100);
            var level = C.MainLevel(from);
            var offer = RunSystem.SignatureOffer(_f.Service.Engine, S, _f.Service.NowMs);
            Assert.That(offer.Count, Is.EqualTo(3));
            bool started = false;
            SignaturePick.StartRun(_f.App, new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }, r => started = r.Ok);
            // run UI glitches #24: the run starts at once and the pick opens on its board, before the first roll
            Assert.That(started, Is.True);
            Assert.That(S.Run.Active.Phase, Is.EqualTo(RunPhase.Signature));
            Assert.That(_f.App.ModalLayer.GetComponentsInChildren<Button>(true).Any(b => b.name.StartsWith("Button:Signature:")), Is.False, "no pick sheet over the hub");
            _f.App.Router.Push(new RunScreen());
            var screen = (RunScreen)_f.App.Router.Current;
            Assert.That(screen.World, Is.Not.Null, "the board is behind the pick");
            var sheet = Find(_f.App.ModalLayer, "Modal:Choose a signature");
            Assert.That(sheet, Is.Not.Null);
            Assert.That(sheet.GetComponent<Image>().color.a, Is.LessThan(0.7f), "the board shows through");
            var cards = sheet.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Button:Signature:")).ToList();
            Assert.That(cards.Select(b => b.name.Substring("Button:Signature:".Length)), Is.EquivalentTo(offer));
            Assert.That(Find(sheet, "SkillsBook"), Is.Null, "no skills yet: no book");
            cards[2].onClick.Invoke();
            Assert.That(S.Run.Active.Phase, Is.EqualTo(RunPhase.AwaitRoll));
            Assert.That(RunSystem.Signatures(S.Run.Active), Is.EqualTo(new[] { offer[2] }));
            Assert.That(Find(_f.App.ModalLayer, "Modal:Choose a signature"), Is.Null);
        }

        [Test]
        public void MinibossMarker_ItsPedestalIsCentredOnTheTile()
        {
            var art = IsoArt.Marker("miniboss");
            Assert.That(art, Is.Not.Null);
            // the import pivot is the slab's front footprint; the slab's middle goes on the tile centre (~17.5% up the image)
            float pivot01 = art.pivot.y / art.rect.height;
            Assert.That(pivot01 + IsoArt.PedestalDrop("miniboss", art), Is.EqualTo(0.175f).Within(0.02f));
            Assert.That(IsoArt.PedestalDrop("enemy", IsoArt.Marker("enemy")), Is.EqualTo(0f), "no pedestal, no shift");
        }

        [Test]
        public void Hud_HeartClearsTheLevelPill_AtPhoneWidths()
        {
            foreach (float width in new[] { 1080f, 720f })
            {
                var go = new GameObject("HudHost", typeof(RectTransform));
                try
                {
                    var host = (RectTransform)go.transform;
                    host.sizeDelta = new Vector2(width, width * 2340f / 1080f);
                    var hud = SliceHud.Build(host, width, () => { }, null, true);
                    var pill = (RectTransform)hud.Root.Find("RunLevel");
                    var bar = (RectTransform)hud.Root.Find("HpBar");
                    float pillRight = pill.anchoredPosition.x + pill.sizeDelta.x / 2;
                    float barLeft = bar.anchoredPosition.x - bar.sizeDelta.x / 2;
                    Assert.That(barLeft, Is.GreaterThan(pillRight), width + " px: the HP bar starts right of the level pill");
                    var heart = (RectTransform)bar.Find("HeartIcon");
                    Assert.That(heart, Is.Not.Null, "the heart sits inside the HP bar (its left end cap), never over the level pill");
                    var lv = hud.Level;
                    Assert.That(lv.textWrappingMode, Is.EqualTo(TextWrappingModes.Normal), "the level text stays inside its pill");
                    Assert.That(lv.enableAutoSizing, Is.True);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }
    }
}
