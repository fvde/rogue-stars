using System.Linq;
using NUnit.Framework;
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
    /// Kit v3 showpieces batch 3 (KitRun): run cards framed and ribboned by tier, a title banner per moment, event options
    /// framed by risk, NPC speech bubbles, a gamble's SUCCESS! / NO LUCK banner.
    /// </summary>
    public sealed class KitRunTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() { _f = new AppFixture(); RunScreen.InstantOutcomes = true; RunFx.Instant = true; }
        [TearDown] public void TearDown() { RunScreen.InstantOutcomes = false; RunFx.Instant = false; _f.Dispose(); }

        private static Transform FindNamed(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static string SpriteOf(Transform t) => t != null ? t.GetComponent<Image>()?.sprite?.name : null;

        private static string Leaf(string id) => id.Substring(id.LastIndexOf('/') + 1);

        private ActiveRun StartRun()
        {
            var level = C.MainLevel(1);
            Assert.That(_f.Service.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }).Ok, Is.True);
            var run = S.Run.Active;
            run.Tiles.Clear();
            for (int i = 0; i <= 20; i++)
            {
                var t = new RunTile { Id = i, TileId = i == 0 ? "start" : i == 1 ? "event" : "empty", X = i };
                if (i < 20) t.Next.Add(i + 1);
                run.Tiles.Add(t);
            }
            run.BossTile = -1; run.BoardEnd = 20; run.Position = 1;
            run.Coins = 500; run.Shards = 5;
            return run;
        }

        private RunScreen Show()
        {
            _f.App.Router.Push(new RunScreen());
            return (RunScreen)_f.App.Router.Current;
        }

        private RunScreen EventOnScreen(string eventId)
        {
            var run = StartRun();
            run.Phase = RunPhase.Event; run.EventId = eventId; run.EventTile = 1;
            return Show();
        }

        [Test]
        public void Mapping_IsByTier_AndEveryPieceIsImported()
        {
            Assert.That(KitRun.CardFrame("Common"), Is.EqualTo(Kit3Art.Panels + "frame_plain"));
            Assert.That(KitRun.CardFrame("Legendary"), Is.EqualTo(Kit3Art.Panels + "frame_portal"), "Legendary stays purple");
            Assert.That(KitRun.CardFrame("Mythic"), Is.EqualTo(Kit3Art.Panels + "frame_portal"), "Legendary's frame, tinted red");
            Assert.That(KitRun.CardFrame("Signature"), Is.EqualTo(Kit3Art.Panels + "frame_gold"));
            Assert.That(KitRun.CardTint("Mythic"), Is.Not.EqualTo(Color.white), "Mythic is the frame tinted red");
            Assert.That(new[] { "Common", "Legendary", "Mythic", "Signature", "Coins" }.Select(KitRun.CardRibbon), Is.EqualTo(new[] { "cyan", "purple", "red", "gold", "amber" }));
            var ids = new[] { KitRun.LevelUp, KitRun.Mythic, KitRun.Signature, KitRun.Event, KitRun.Story, KitRun.Success, KitRun.NoLuck, KitRun.SpeechId(true), KitRun.SpeechId(false),
                KitRun.RiskFrame(KitRun.Risk.Safe), KitRun.RiskFrame(KitRun.Risk.Gamble), KitRun.CardFrame("Common"), KitRun.CardFrame("Legendary"), KitRun.CardFrame("Mythic"), KitRun.CardFrame("Signature") };
            foreach (var id in ids) Assert.That(Kit3Art.Get(id), Is.Not.Null, id);
            foreach (var id in new[] { KitRun.LevelUp, KitRun.Mythic, KitRun.Event, KitRun.Story, KitRun.Success, KitRun.NoLuck })
            {
                var f = KitRun.Face(id);
                Assert.That(f.xMin >= 0 && f.xMax <= 1 && f.yMin >= 0 && f.yMax <= 1 && f.width > 0.4f && f.height > 0.3f, Is.True, id + " face " + f);
            }
        }

        [Test]
        public void Risk_IsSafeGambleOrFight()
        {
            Assert.That(KitRun.RiskOf(C.RunEvents["strange_spores"].Options.First(o => o.Text.StartsWith("Eat them"))), Is.EqualTo(KitRun.Risk.Gamble));
            Assert.That(KitRun.RiskOf(C.RunEvents["campfire"].Options.First(o => o.Text.StartsWith("Rest"))), Is.EqualTo(KitRun.Risk.Safe));
            var fight = C.RunEvents.Values.SelectMany(e => e.Options).FirstOrDefault(o => o.Outcomes.Count == 1 && o.Outcomes[0].Effects.Exists(fx => fx.Kind == RunEffectKind.Battle));
            Assert.That(fight, Is.Not.Null, "some event option starts a fight");
            Assert.That(KitRun.RiskOf(fight), Is.EqualTo(KitRun.Risk.Fight));
            Assert.That(KitRun.RiskTint(KitRun.Risk.Fight, true).g, Is.LessThan(0.9f), "fights are red");
        }

        [Test]
        public void MythicChoice_OnBannerPremium_CardsInTheRedMythicFrame_WithTheRedRibbon()
        {
            var run = StartRun();
            run.Phase = RunPhase.Draft; run.MythicDraft = true;
            run.DraftOffer.AddRange(new[] { "mythic_last_light", "mythic_catalyst", "mythic_overkill" });
            Show();
            var layer = _f.App.ModalLayer;
            var title = FindNamed(layer, "MythicTitle");
            Assert.That(title.GetComponent<TMP_Text>().text, Is.EqualTo("MYTHIC!"));
            Assert.That(SpriteOf(title.parent), Is.EqualTo("banner_premium"), "the title sits in the banner");
            var card = FindNamed(layer, "Draft:mythic_catalyst");
            Assert.That(SpriteOf(card.Find("Panel")), Is.EqualTo("frame_portal"));
            Assert.That(card.Find("Panel").GetComponent<Image>().color, Is.EqualTo(KitRarity.MythicTint), "tinted red");
            Assert.That(card.Find("Panel").GetComponent<KitSegmentedFrame>().enabled, Is.True, "segmented: the orb keeps its aspect on the wide card");
            Assert.That(SpriteOf(card.Find("TierTag")), Is.EqualTo("ribbon_red"));
            Assert.That(card.Find("TierTag").GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Mythic"));
            Assert.That(card.Find("SkillText").GetComponent<TMP_Text>().color, Is.EqualTo(SliceCards.BodyLight), "light ink on the dark face");
        }

        [Test]
        public void LevelUp_OnBannerWorm_CommonCardsInFramePlain_RerollStays()
        {
            var run = StartRun();
            var commons = C.Skills.Values.Where(sk => !sk.Signature && RunTuning.RunTier(sk.Rarity) == Rarity.Common).Take(3).Select(sk => sk.Id).ToList();
            run.Phase = RunPhase.Draft; run.MythicDraft = false; run.DraftRerolls = 1;
            run.DraftOffer.AddRange(commons);
            Show();
            var layer = _f.App.ModalLayer;
            Assert.That(SpriteOf(FindNamed(layer, "Ribbon")), Is.EqualTo("banner_worm"));
            Assert.That(SpriteOf(FindNamed(layer, "Draft:" + commons[0]).Find("Panel")), Is.EqualTo("frame_plain"));
            Assert.That(SpriteOf(FindNamed(layer, "Draft:" + commons[0]).Find("TierTag")), Is.EqualTo("ribbon_cyan"));
            Assert.That(layer.GetComponentsInChildren<Button>(true).Any(b => b.name == "Button:Reroll" && b.interactable), Is.True);
        }

        [Test]
        public void Event_TitleOnBannerChapter_OptionsFramedByRisk()
        {
            EventOnScreen("strange_spores");
            var layer = _f.App.ModalLayer;
            var banner = FindNamed(layer, "TitleBanner");
            Assert.That(SpriteOf(banner), Is.EqualTo("banner_chapter"));
            Assert.That(banner.Find("Title"), Is.Not.Null);
            var ev = C.RunEvents["strange_spores"];
            foreach (var b in layer.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Button:")))
            {
                var o = ev.Options.FirstOrDefault(x => b.name.StartsWith("Button:" + x.Text));
                if (o == null) continue;
                Assert.That(SpriteOf(b.transform.Find("Fill")), Is.EqualTo(Leaf(KitRun.RiskFrame(KitRun.RiskOf(o)))), o.Text);
            }
        }

        [Test]
        public void Vendor_SpeaksInSpeechLight_OnBannerChapter()
        {
            EventOnScreen("smuggler");
            var layer = _f.App.ModalLayer;
            var bubble = FindNamed(layer, "Bubble");
            Assert.That(SpriteOf(bubble.Find("Art")), Is.EqualTo("speech_light"));
            Assert.That(bubble.Find("BubbleText").GetComponent<TMP_Text>().text, Is.Not.Empty);
            Assert.That(bubble.Find("Art").localScale.x, Is.EqualTo(-1), "the tail points right, toward the vendor");
            Assert.That(SpriteOf(FindNamed(layer, "Ribbon")), Is.EqualTo("banner_chapter"));
        }

        [Test]
        public void Gamble_LandsOnTheSuccessOrNoLuckBanner()
        {
            var screen = EventOnScreen("strange_spores");
            int index = C.RunEvents["strange_spores"].Options.FindIndex(o => o.Text.StartsWith("Eat them"));
            Assert.That(_f.Service.ExecuteNow(new RunChooseEventOption { Index = index }).Ok, Is.True);
            while (_f.App.Router.Current is BattlePlaybackScreen bp) { bp.PlayAll(); _f.App.Router.Pop(); }
            screen.Rebuild();
            Assert.That(screen.OutcomeOpen, Is.True);
            var layer = _f.App.ModalLayer;
            var banner = FindNamed(layer, "ResultBanner");
            Assert.That(banner, Is.Not.Null);
            string text = banner.Find("ChanceResult").GetComponent<TMP_Text>().text;
            Assert.That(text, Is.EqualTo("SUCCESS!").Or.EqualTo("NO LUCK"));
            Assert.That(SpriteOf(banner), Is.EqualTo(text == "SUCCESS!" ? "banner_victory" : "banner_defeat"));
            Assert.That(FindNamed(layer, "ResultBurst") != null, Is.EqualTo(text == "SUCCESS!"), "the gold burst only behind a success");
            Assert.That(SpriteOf(FindNamed(layer, "Ribbon")), Is.EqualTo("banner_chapter"), "the event's title on its banner");
        }
    }
}
