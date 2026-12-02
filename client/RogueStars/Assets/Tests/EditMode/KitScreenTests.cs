using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Hero and mount kits on screen: the hero / mount cards show the kit per star (and the next change), the battle
    /// shows mount shots, hero abilities and the kit HUD ("Starfall 2/4", "Scan Pulse in 2").</summary>
    public sealed class KitScreenTests
    {
        private AppFixture _f;
        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        /// <summary>The card's "Details" opens the kit lines in a modal (HM1); returns the modal.</summary>
        private Transform OpenDetails(Transform card)
        {
            card.GetComponentsInChildren<Button>(true).First(b => b.name == "Details").onClick.Invoke();
            return _f.App.ModalLayer.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("Modal:Kit:"));
        }

        /// <summary>A kit line's shared skill block (title and text), or null.</summary>
        private static string Text(Transform root, string name)
        {
            var block = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            return block == null ? null : System.Text.RegularExpressions.Regex.Replace(string.Join(" ", block.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text)), "<[^>]+>", "");
        }

        [Test]
        public void HeroesScreen_ShowsTheKitAtItsStars_AndTheNextChange()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            S.Heroes.Owned["hero_star_knight"] = new HeroEntry { Stars = 5 };
            S.Heroes.Equipped = "hero_star_knight";
            _f.Service.Refresh(_ => { });
            var screen = new HeroesScreen();
            _f.App.Router.Push(screen);
            var heroCard = screen.Root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Hero:hero_star_knight");
            Assert.That(heroCard.Find("Top/Portrait/Art").GetComponent<Image>().sprite, Is.Not.Null, "portrait on the card (HM1)");
            var card = OpenDetails(heroCard);
            Assert.That(Text(card, "Kit:Trait:1★"), Does.Contain("Starguard"));
            Assert.That(Text(card, "Kit:Clause:5★"), Does.Contain("Starlight"));
            Assert.That(Text(card, "Kit:Clause:7★"), Is.Null);
            Assert.That(Text(card, "KitNext:Clause"), Does.Contain("Next 7★").And.Contain("Guiding Star"));
            // a hero not owned shows its 1★ kit and the 3★ number to come
            var chefCard = screen.Root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Hero:hero_chef");
            Assert.That(chefCard.GetComponentsInChildren<Button>(true).Any(b => b.name == "GetInSummon:hero_chef"), Is.True, "not owned: Get in Summon");
            var chef = OpenDetails(chefCard);
            Assert.That(Text(chef, "Kit:Ability:1★"), Does.Contain("Feast"));
            Assert.That(Text(chef, "KitNext:Number"), Does.Contain("every 4th → 3rd round"));
        }

        [Test]
        public void MountsScreen_ShowsPassiveAndActive_ReloadAndTheNextStep()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            S.Mounts.Owned["mount_star_lancer"] = new MountEntry { Stars = 8, Level = 11 }; // 8★ = the former 5★ A3
            _f.Service.Refresh(_ => { });
            var screen = new MountsScreen();
            _f.App.Router.Push(screen);
            var mountCard = screen.Root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Mount:mount_star_lancer");
            Assert.That(mountCard.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text.Contains("Reload 3") && t.text.Contains("+30% dmg")), Is.True); // 2★ 4★ 6★ 7★ + 10 levels
            var card = OpenDetails(mountCard);
            Assert.That(Text(card, "Kit:Passive:8★"), Does.Contain("+30%")); // Lance Sight 8★ (kit tuning)
            Assert.That(Text(card, "Kit:Active:8★"), Does.Contain("Every 3 rounds: 140% ATK"));
            Assert.That(Text(card, "KitNext:Active"), Does.Contain("Next 10★"));
        }

        [Test]
        public void Playback_ShowsMountShots_HeroAbilities_AndTheKitHud()
        {
            var c = C;
            var lo = new CombatLoadout { DisplayName = "Worm", MountId = "mount_scout_saucer" };
            lo.WormStats.Add(new StatMod(StatId.Hp, 6000)).Add(new StatMod(StatId.Atk, 100)).Add(new StatMod(StatId.Speed, 100));
            lo.MetaSkillIds.AddRange(HeroSystem.TraitSkills(c, "hero_star_knight", 1));
            lo.MetaSkillIds.AddRange(MountSystem.WeaponSkills(c, "mount_scout_saucer", 1));
            var setup = new BattleSetup { RoundCap = 6 };
            setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, new[] { "sig_fire" }));
            for (int i = 0; i < 3; i++) setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "cinder_hound", 2, 0, 2000));
            var battle = BattleSimulator.Simulate(setup, c, new Rng(3UL));
            Assert.That(battle.Log.Exists(e => e.Action == BattleAction.Ability), Is.True);
            var screen = new BattlePlaybackScreen(battle);
            _f.App.Router.Push(screen);
            screen.PlayAll();
            Assert.That(screen.Volleys, Is.EqualTo(battle.Log.Count(e => e.Action == BattleAction.Volley)));
            Assert.That(screen.Abilities, Is.GreaterThan(0));
            Assert.That(screen.KitHud, Has.Some.EqualTo("Starfall 2/4"));
            Assert.That(screen.KitHud, Has.Some.EqualTo("Starfall!"));
            Assert.That(screen.KitHud, Has.Some.StartsWith("Scan Pulse in "));
            Assert.That(screen.AbilityFloats, Has.Some.EqualTo("SCAN PULSE"));
        }
    }
}
