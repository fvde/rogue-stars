using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Client.World.Anim;
using RogueStars.Rules.Content;
using RogueStars.Rules.Systems;
using RogueStars.WormRig;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The rigged worm in the game: which clip a battle entry plays (rage casts, crits tail-slam, the rest alternates, no
    /// repeats), the speed scaling and impact sync, the battle / board / hub wiring, and the fallbacks (hero skin, reduced
    /// animation). The clip table matches the clips in Worm.controller.
    /// </summary>
    public sealed class WormRigTests
    {
        private AppFixture _f;

        [SetUp]
        public void SetUp()
        {
            _f = new AppFixture();
            AnimSettings.Enabled = true;
            AnimSettings.Override = false;
            BattlePlaybackScreen.Instant = false;
        }

        [TearDown]
        public void TearDown()
        {
            AnimSettings.Enabled = false;
            AnimSettings.Override = null;
            _f.Dispose();
        }

        [Test]
        public void ClipTable_MatchesTheController()
        {
            Assert.That(UiWormRig.Available, Is.True, "Resources WormRig/Worm");
            var prefab = Resources.Load<GameObject>("WormRig/Worm");
            var clips = prefab.GetComponent<Animator>().runtimeAnimatorController.animationClips;
            foreach (WormClip c in System.Enum.GetValues(typeof(WormClip)))
            {
                var clip = clips.FirstOrDefault(x => x.name == WormClipInfo.Name(c));
                Assert.That(clip, Is.Not.Null, c.ToString());
                Assert.That(clip.length, Is.EqualTo(WormClipInfo.Length(c)).Within(0.04f), c + " length");
                Assert.That(clip.isLooping, Is.EqualTo(WormClipInfo.Loops(c)), c + " loops");
                Assert.That(WormClipInfo.Beat(c), Is.LessThan(WormClipInfo.Length(c)));
            }
        }

        [Test]
        public void AttackClips_RageCasts_CritsSlam_OthersAlternateWithoutRepeats()
        {
            var m = new WormBattleClips();
            Assert.That(m.Next(BattleAction.Rage, false), Is.EqualTo(WormClip.Cast), "owner: the rage attack casts");
            Assert.That(m.Next(BattleAction.Rage, true), Is.EqualTo(WormClip.Cast), "even a critical rage attack");
            var seq = Enumerable.Range(0, 6).Select(_ => m.Next(BattleAction.Basic, false)).ToList();
            Assert.That(seq, Is.EqualTo(new[] { WormClip.Whip, WormClip.Headbutt, WormClip.Whip, WormClip.Headbutt, WormClip.Whip, WormClip.Headbutt }));
            Assert.That(m.Next(BattleAction.Basic, true), Is.EqualTo(WormClip.TailSlam), "a crit is the biggest blow");
            // combo strikes keep alternating; never the same clip twice in a row
            WormClip? last = m.Last;
            for (int i = 0; i < 8; i++)
            {
                var c = m.Next(i % 3 == 0 ? BattleAction.Counter : BattleAction.Combo, false);
                Assert.That(c, Is.Not.EqualTo(last), "no repeat at " + i);
                last = c;
            }
            // Peek does not advance the rotation
            var peek = m.Peek(BattleAction.Basic, false);
            Assert.That(m.Peek(BattleAction.Basic, false), Is.EqualTo(peek));
        }

        [Test]
        public void TargetClips_HitHopBigJump()
        {
            Assert.That(WormBattleClips.Target(BattleAction.Basic, false), Is.EqualTo(WormClip.Hit));
            Assert.That(WormBattleClips.Target(BattleAction.StatusTick, false), Is.EqualTo(WormClip.Hit));
            Assert.That(WormBattleClips.Target(BattleAction.Basic, true), Is.EqualTo(WormClip.Hop), "a dodge hops aside");
            Assert.That(WormBattleClips.Target(BattleAction.CheatDeath, false), Is.EqualTo(WormClip.BigJump), "Last Word: the big jump");
            Assert.That(WormBattleClips.Target(BattleAction.Heal, false), Is.Null);
        }

        [Test]
        public void Speed_ScalesWithTheBattle_ImpactLandsOnTheBlow()
        {
            Assert.That(WormBattleClips.AnimSpeed(1), Is.EqualTo(WormBattleClips.SpeedFactor).Within(1e-5));
            Assert.That(WormBattleClips.AnimSpeed(3), Is.EqualTo(3 * WormBattleClips.AnimSpeed(1)).Within(1e-5));
            foreach (var c in new[] { WormClip.Whip, WormClip.Headbutt, WormClip.TailSlam, WormClip.Cast })
                foreach (float speed in new[] { 1f, 2f, 3f })
                {
                    float anim = WormBattleClips.AnimSpeed(speed);
                    float lead = 0.15f / speed;
                    float start = WormBattleClips.StartTime(c, lead, anim);
                    // started at `start`, the clip reaches its beat after (beat - start) / anim real seconds = the lead
                    if (start > 0) Assert.That((WormClipInfo.Beat(c) - start) / anim, Is.EqualTo(lead).Within(1e-4), c + " x" + speed);
                    Assert.That(WormBattleClips.StartTime(c, 10, anim), Is.EqualTo(0), "a long lead plays the whole wind-up");
                }
            Assert.That(WormBattleClips.Delay(WormClip.Hit, 0.2f, 1f), Is.EqualTo(0.2f - WormClipInfo.Beat(WormClip.Hit)).Within(1e-5));
        }

        private static BattleResult Fight()
        {
            var b = new BattleResult { Winner = BattleSide.Player, Rounds = 3 };
            b.Fighters.Add(new BattleFighterInfo { Index = 0, Name = "Worm", Role = CombatRole.Worm, Side = BattleSide.Player, Targetable = true, MaxHp = 1000, StartHp = 1000, EndHp = 800, Alive = true });
            b.Fighters.Add(new BattleFighterInfo { Index = 1, Id = "ember_imp", Name = "Imp", Role = CombatRole.Enemy, Side = BattleSide.Enemy, Targetable = true, MaxHp = 900, StartHp = 900, EndHp = 0 });
            b.Log.Add(new BattleLogEntry { Round = 1, Actor = 0, Target = 1, Action = BattleAction.Basic, Amount = 100, TargetHp = 800 });
            b.Log.Add(new BattleLogEntry { Round = 1, Actor = 1, Target = 0, Action = BattleAction.Basic, Amount = 100, TargetHp = 900 });
            b.Log.Add(new BattleLogEntry { Round = 2, Actor = 0, Target = 1, Action = BattleAction.Basic, Amount = 100, TargetHp = 700 });
            b.Log.Add(new BattleLogEntry { Round = 2, Actor = 1, Target = 0, Action = BattleAction.Basic, Dodge = true, TargetHp = 900 });
            b.Log.Add(new BattleLogEntry { Round = 2, Actor = 0, Target = 1, Action = BattleAction.Basic, Crit = true, Amount = 300, TargetHp = 400 });
            b.Log.Add(new BattleLogEntry { Round = 3, Actor = 1, Target = 0, Action = BattleAction.Basic, Amount = 100, TargetHp = 800 });
            b.Log.Add(new BattleLogEntry { Round = 3, Actor = 0, Target = 1, Action = BattleAction.Rage, Amount = 400, TargetHp = 0 });
            b.Log.Add(new BattleLogEntry { Round = 3, Actor = 0, Target = 1, Action = BattleAction.Death, TargetHp = 0 });
            return b;
        }

        [Test]
        public void Battle_TheWormIsTheRig_ClipsFollowTheLog_SpeedFollowsTheBattle()
        {
            var screen = new BattlePlaybackScreen(Fight());
            _f.App.Router.Push(screen);
            var rig = screen.RigOf(0);
            Assert.That(rig, Is.Not.Null, "the base worm is rigged");
            Assert.That(screen.AnimOf(0), Is.Null, "no code spine on top");
            Assert.That(rig.Raw.enabled, Is.True);
            Assert.That(rig.Raw.GetComponentInParent<UnityEngine.UI.Image>().enabled, Is.False, "the sprite does not draw");
            Assert.That(rig.transform.localScale.x, Is.EqualTo(-1f), "the right-facing rig is mirrored like the left-facing art");
            var a = rig.Actor;
            for (int i = 0; i < 40 && !screen.Finished; i++)
            {
                screen.Frame(0.3f);
                Assert.That(a.Speed, Is.EqualTo(WormBattleClips.AnimSpeed(screen.Speed)).Within(1e-4));
            }
            Assert.That(screen.Finished, Is.True);
            Assert.That(a.Count(WormClip.Whip), Is.EqualTo(1));
            Assert.That(a.Count(WormClip.Headbutt), Is.EqualTo(1));
            Assert.That(a.Count(WormClip.TailSlam), Is.EqualTo(1), "the crit");
            Assert.That(a.Count(WormClip.Cast), Is.EqualTo(1), "the rage attack");
            Assert.That(a.Count(WormClip.Hit), Is.EqualTo(2));
            Assert.That(a.Count(WormClip.Hop), Is.EqualTo(1), "the dodge");
            Assert.That(a.Current, Is.EqualTo(WormClip.Victory));
        }

        [Test]
        public void Battle_SkippedFight_PlaysNoClips()
        {
            var screen = new BattlePlaybackScreen(Fight());
            _f.App.Router.Push(screen);
            screen.PlayAll();
            Assert.That(screen.RigOf(0).Actor.Count(WormClip.Whip) + screen.RigOf(0).Actor.Count(WormClip.Cast), Is.EqualTo(0));
        }

        [Test]
        public void Fallbacks_ReducedAnimationDrawsTheSprite()
        {
            Assert.That(UiWormRig.ShowsRig(null), Is.True, "the base worm");
            AnimSettings.Override = true;
            var screen = new BattlePlaybackScreen(Fight());
            _f.App.Router.Push(screen);
            var rig = screen.RigOf(0);
            Assert.That(rig.Raw.enabled, Is.False, "reduced animation: the plain sprite");
            Assert.That(rig.Raw.GetComponentInParent<UnityEngine.UI.Image>().enabled, Is.True);
            Assert.That(rig.Rig.activeInHierarchy, Is.False, "and the rig does not run");
        }

        static readonly string[] CostumedHeroes =
        {
            "hero_alchemist", "hero_beast_tamer", "hero_chef", "hero_glacier_monk", "hero_hourglass_hermit",
            "hero_noodle_ninja", "hero_sparkplug", "hero_star_knight", "hero_void_pirate",
        };

        [Test]
        public void HeroCostumes_EveryHeroSkinIsOnTheRig()
        {
            foreach (string id in CostumedHeroes)
            {
                var costume = WormHeroSkin.Load(id);
                Assert.That(costume, Is.Not.Null, id);
                Assert.That(costume.layers.Where(l => l.kind != WormHeroSkin.Kind.Reorder && !(l.kind == WormHeroSkin.Kind.Replace && (l.name.StartsWith("arm") || l.name == "head"))).All(l => l.sprite != null), Is.True, id + ": every layer has its sprite");
                Assert.That(costume.hideAntennae, Is.True, id + ": the complete head (with headwear) hides the antennae");
                Assert.That(costume.layers.Any(l => l.kind == WormHeroSkin.Kind.Skinned && l.name == "coat") && costume.layers.Any(l => l.name == "sleeve_L") && costume.layers.Any(l => l.name == "sleeve_R"), Is.True,
                    id + ": the garment bends with the body");
                Assert.That(UiWormRig.ShowsRig(id), Is.True, id);
            }
        }

        [Test]
        public void HeroCostume_RidesTheRig_TakesTheHitFlash_FaceStaysOn()
        {
            var worm = Object.Instantiate(Resources.Load<GameObject>("WormRig/Worm"));
            try
            {
                var costume = WormHeroSkin.Load("hero_chef");
                costume.Apply(worm);
                var bones = worm.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Assert.That(bones["costume_head"].parent.name, Is.EqualTo("head"), "the head (with its hat) on the head bone");
                Assert.That(bones.ContainsKey("costume_prop_ladle"), Is.False, "no held props (owner 2026-11-30: the ladle and the potion are gone)");
                Assert.That(bones["costume_coat"].GetComponents<Component>().Any(c => c.GetType().Name == "SpriteSkin"), Is.True, "the garment is skinned");
                Assert.That(bones["eye_L"].gameObject.activeSelf && bones["mouth"].gameObject.activeSelf, Is.True,
                    "the base face keeps animating");
                Assert.That(worm.GetComponent<WormBlink>().enabled, Is.True);
                Assert.That(bones["part_antenna_L"].gameObject.activeSelf || bones["part_antenna_R"].gameObject.activeSelf, Is.False, "the hat hides the antennae");
                Assert.That(bones["part_arm_L"].GetComponent<SpriteRenderer>().enabled || bones["part_arm_R"].GetComponent<SpriteRenderer>().enabled, Is.False, "the sleeve tubes stand in for the arms");
                Assert.That(bones["costume_sleeve_L"].GetComponents<Component>().Any(c => c.GetType().Name == "SpriteSkin"), Is.True, "the whole sleeve bends with the arm");
                Assert.That(bones["part_hand_L"].GetComponent<SpriteRenderer>().sortingOrder,
                    Is.GreaterThan(bones["costume_sleeve_L"].GetComponentInChildren<SpriteRenderer>().sortingOrder), "the hand covers the cuff");
                Assert.That(bones["costume_sleeve_L"].GetComponentInChildren<SpriteRenderer>().sortingOrder,
                    Is.GreaterThan(bones["costume_coat"].GetComponent<SpriteRenderer>().sortingOrder), "the sleeve over the coat");
                Assert.That(bones["part_hand_L"].GetComponent<SpriteRenderer>().enabled, Is.True, "the hands stay");
                int head = bones["part_head"].GetComponent<SpriteRenderer>().sortingOrder;
                Assert.That(bones["part_head"].GetComponent<SpriteRenderer>().enabled, Is.False, "the hero's complete head replaces the base head");
                Assert.That(bones["costume_head"].GetComponentInChildren<SpriteRenderer>().sortingOrder, Is.EqualTo(head), "at the base head's draw order");
                Assert.That(bones["eye_L"].GetComponent<SpriteRenderer>().sortingOrder, Is.GreaterThan(head), "the animated face on top");
                Assert.That(bones["costume_coat"].GetComponent<SpriteRenderer>().sortingOrder, Is.LessThan(head), "the head in front of the coat");
                Assert.That(bones["part_body"].GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("hide_body"), "the body under the garment is hidden");

                var body = bones["part_body"].GetComponent<SpriteRenderer>();
                body.color = new Color(1, 0.3f, 0.3f);
                var wc = worm.GetComponent<WormCostume>();
                wc.Step(0.02f);
                Assert.That(wc.targets.Length, Is.EqualTo(costume.layers.Count(l => l.kind != WormHeroSkin.Kind.Replace && l.kind != WormHeroSkin.Kind.Reorder)));
                Assert.That(wc.targets.All(t => t.color == body.color), Is.True, "every costume layer flashes red with the body");
            }
            finally
            {
                Object.DestroyImmediate(worm);
            }
        }

        [Test]
        public void HeroCostume_InBattle_TheRigWearsIt()
        {
            _f.Service.State.Heroes.Equipped = "hero_star_knight";
            var screen = new BattlePlaybackScreen(Fight());
            _f.App.Router.Push(screen);
            var rig = screen.RigOf(0);
            Assert.That(rig, Is.Not.Null, "a costumed hero is the rig");
            Assert.That(rig.Rig.GetComponent<WormCostume>(), Is.Not.Null);
            Assert.That(rig.Rig.GetComponentsInChildren<Transform>(true).All(t => t.gameObject.layer == UiWormRig.Layer), Is.True,
                "the costume is drawn by the rig's camera");
        }

        [Test]
        public void Board_TokenIsTheRig_HopsPerStep()
        {
            var level = _f.Service.Content.MainLevel(1);
            Assert.That(_f.Service.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }).Ok, Is.True);
            _f.App.Router.Push(new RunScreen());
            var world = ((RunScreen)_f.App.Router.Current).World;
            Assert.That(world.TokenRig, Is.Not.Null);
            Assert.That(world.TokenRig.gameObject.layer, Is.EqualTo(RogueStars.Client.World.WorldBoard.Layer), "the board camera draws it");
            world.HopToken(0.3f);
            Assert.That(world.TokenRig.Count(WormClip.Hop), Is.EqualTo(1));
            world.LiftToken(0.4f);
            Assert.That(world.TokenBody.localPosition.y, Is.EqualTo(0), "the clip lifts the rig, not the board");
            world.FaceToken(0, 1);
            Assert.That(world.TokenRig.transform.localScale.x, Is.GreaterThan(0), "looking right: the rig as authored");
            world.FaceToken(1, 0);
            Assert.That(world.TokenRig.transform.localScale.x, Is.LessThan(0));
        }
    }
}
