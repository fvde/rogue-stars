using System.Collections.Generic;
using NUnit.Framework;
using RogueStars.Client.World.Anim;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Sprite-based combatant animation (owner 2026-12-03): pose frames swap into the creature's Image as it acts.</summary>
    public sealed class CombatantPosesTests
    {
        private static Sprite Frame(string name)
        {
            var t = new Texture2D(8, 8);
            var s = Sprite.Create(t, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0));
            s.name = name;
            return s;
        }

        [Test]
        public void Frames_FollowTheClips_AndTheBeatenStayDown()
        {
            var go = new GameObject("Creature", typeof(RectTransform));
            try
            {
                var img = go.AddComponent<Image>();
                img.sprite = Frame("ember_imp");
                var poses = new Dictionary<string, Sprite>();
                foreach (var p in CombatantPoses.PoseNames) poses[p] = Frame("ember_imp__" + p);
                var c = CombatantPoses.AttachWith(img, poses);
                Assert.That(c, Is.Not.Null);

                c.On(CreatureClip.Attack, 1);
                Assert.That(img.sprite.name, Is.EqualTo("ember_imp__windup"), "the anticipation first");
                c.Step(CombatantPoses.WindupSeconds + 0.01f);
                Assert.That(img.sprite.name, Is.EqualTo("ember_imp__attack"), "then the strike");
                c.Step(CombatantPoses.AttackSeconds + 0.01f);
                Assert.That(img.sprite.name, Is.EqualTo("ember_imp"), "back to the sprite");

                c.On(CreatureClip.Hit, 2);
                Assert.That(img.sprite.name, Is.EqualTo("ember_imp__hit"));
                c.Step(CombatantPoses.HitSeconds / 2 + 0.01f); // ×2 speed: half the time
                Assert.That(img.sprite.name, Is.Not.EqualTo("ember_imp__hit"));

                c.On(CreatureClip.Death, 1);
                Assert.That(img.sprite.name, Is.EqualTo("ember_imp__ko"));
                c.On(CreatureClip.Hit, 1);
                c.Step(5);
                Assert.That(img.sprite.name, Is.EqualTo("ember_imp__ko"), "the beaten stay down");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ACreatureWithoutFrames_KeepsItsSprite()
        {
            var go = new GameObject("Creature", typeof(RectTransform));
            try
            {
                var img = go.AddComponent<Image>();
                img.sprite = Frame("no_such_creature_xyz");
                Assert.That(CombatantPoses.Attach(img), Is.Null);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
