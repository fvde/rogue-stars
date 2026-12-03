using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Owner 2026-12-02 (e): every biome's battle arenas and the Deep Space, the new skill icons, the planet tab goes home, no Modes button.</summary>
    public sealed class OwnerReview1202eTests
    {
        private AppFixture _f;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        [Test]
        public void EveryBiome_AndDeepSpace_HaveBothArenas_WithSpotsInThePlayArea()
        {
            var biomes = _f.Service.Content.Campaign.Biomes.Select(b => b.Id).Concat(new[] { BattleLayouts.DeepSpace }).ToList();
            Assert.That(biomes.Count, Is.EqualTo(18));
            foreach (var b in biomes)
                foreach (bool boss in new[] { false, true })
                {
                    string id = BattleLayouts.BackgroundId(b, boss);
                    Assert.That(ArtCatalog.SliceBattle(id), Is.Not.Null, id + " art");
                    var l = BattleLayouts.For(id);
                    Assert.That(l, Is.Not.Null, id + " layout");
                    Assert.That(l.Boss, Is.EqualTo(boss), id);
                    foreach (var spot in new[] { "player", "alien_1", "alien_2", "alien_3", "sidekick_1", "sidekick_2" })
                        Assert.That(l.Spots.ContainsKey(spot), Is.True, id + " " + spot);
                    foreach (var kv in l.Spots)
                    {
                        Assert.That(kv.Value.x, Is.InRange(0f, 1080f), id + " " + kv.Key);
                        // the fighters stand between the top HUD (420) and the dimmed skill area (1600)
                        Assert.That(kv.Value.y, Is.InRange(420f, 1600f), id + " " + kv.Key);
                    }
                }
            Assert.That(BattleLayouts.BackgroundId(null, false), Is.EqualTo("battle_deep_space_side"), "fights outside the regular levels");
        }

        [Test]
        public void TheLaboratorySkills_AndTheIceSignature_HaveIcons()
        {
            foreach (var id in new[] { "sig_ice", "gen_pain_fuel", "lab_eagle_eye", "lab_chain_strikes", "lab_bloodletting", "lab_shatter", "lab_plague" })
                Assert.That(ArtCatalog.SkillIcon(id), Is.Not.Null, id);
        }

        [Test]
        public void ThePlanetTab_ClosesWhateverIsOpen_AndGoesHome()
        {
            _f.App.Router.Reset(new HubScreen());
            _f.App.Open("quests");
            Ui.Modal(_f.App.ModalLayer, "Popup", b => { });
            Assert.That(_f.App.Router.Depth, Is.GreaterThan(1));
            _f.App.GoHome();
            Assert.That(_f.App.Router.Depth, Is.EqualTo(1));
            Assert.That(_f.App.Router.Current, Is.InstanceOf<HubScreen>());
            Assert.That(_f.App.ModalLayer.childCount, Is.EqualTo(0));
        }

        [Test]
        public void AnArenaFight_PlaysAsADuel_OnTheStarArena()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.Service.State.Wallet.Add(RogueStars.Rules.Core.Currencies.ArenaTickets, 5);
            RogueStars.Client.Services.ArenaFightOutcome outcome = null;
            _f.Service.ArenaOpponents(r => _f.Service.ArenaFight(r.Value[0].PlayerId, f => outcome = f.Value));
            Assert.That(outcome, Is.Not.Null);
            Assert.That(outcome.Log, Is.Not.Null, "the fight itself comes back");
            Assert.That(outcome.Log.PlayerWon(), Is.EqualTo(outcome.Won));
            var playback = new BattlePlaybackScreen(outcome.Log);
            _f.App.Router.Push(playback);
            Assert.That(playback.Pvp, Is.True);
            Assert.That(playback.LayoutId, Is.EqualTo(BattleLayouts.StarArena));
            // the opponent is a full worm: its hero, its own skills (gear / hero / mount) travel with the battle
            var foe = outcome.Log.Fighters.Find(f => f.Side == RogueStars.Rules.Systems.BattleSide.Enemy && f.Role == RogueStars.Rules.Systems.CombatRole.Worm);
            Assert.That(foe.Skills, Is.Not.Null);
            var ctx = ArenaScreen.ArenaSkills(outcome.Log);
            var mine = outcome.Log.Fighters.Find(f => f.Side == RogueStars.Rules.Systems.BattleSide.Player && f.Role == RogueStars.Rules.Systems.CombatRole.Worm);
            Assert.That(ctx.Skills, Is.SupersetOf(mine.Skills), "the duel lists the worm's own skills");
            var l = BattleLayouts.For(BattleLayouts.StarArena);
            Assert.That(l.Spots["enemy_player"].x, Is.GreaterThan(l.Spots["player"].x), "the worms face each other");
        }

        [Test]
        public void TheHub_HasNoModesButton()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            _f.Service.Refresh(_ => { });
            _f.App.Router.Reset(new HubScreen());
            Assert.That(_f.App.Router.Current.Root.GetComponentsInChildren<RectTransform>(true).Any(t => t.name == "ModesButton"), Is.False);
        }
    }
}
