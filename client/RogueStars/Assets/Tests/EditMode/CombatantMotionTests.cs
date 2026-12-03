using NUnit.Framework;
using RogueStars.Client.World.Anim;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Combatant sprite animation (owner 2026-12-03): breathing with the feet planted, a recoil on a hit, still when beaten.</summary>
    public sealed class CombatantMotionTests
    {
        [Test]
        public void Breathes_FeetPlanted_RecoilsAwayFromTheBlow_AndTheBeatenStayStill()
        {
            var go = new GameObject("Creature", typeof(RectTransform));
            try
            {
                var img = go.AddComponent<Image>();
                var rt = img.rectTransform;
                rt.sizeDelta = new Vector2(200, 300);
                rt.pivot = new Vector2(0.5f, 0.5f);
                var m = CombatantMotion.Attach(img, 1); // faces right: blows come from the right

                float bottom0 = rt.anchoredPosition.y - rt.pivot.y * rt.rect.height * rt.localScale.y;
                m.Step(CombatantMotion.BreathPeriod * 0.5f); // the top of a breath (whatever the phase, it moves)
                bool moved = Mathf.Abs(rt.localScale.y - 1) > 1e-4f;
                for (int i = 0; i < 40 && !moved; i++) { m.Step(0.05f); moved = Mathf.Abs(rt.localScale.y - 1) > 1e-4f; }
                Assert.That(moved, Is.True, "it breathes");
                float bottom = rt.anchoredPosition.y - rt.pivot.y * rt.rect.height * rt.localScale.y;
                Assert.That(bottom, Is.EqualTo(bottom0).Within(0.01f), "the feet stay planted");

                m.On(CreatureClip.Hit, 1);
                m.Step(CombatantMotion.HitSeconds * 0.15f);
                Assert.That(m.Recoiling, Is.True);
                Assert.That(rt.anchoredPosition.x, Is.LessThan(-5), "knocked back, away from the blow on its right");
                m.Step(CombatantMotion.HitSeconds);
                Assert.That(m.Recoiling, Is.False, "springs back");

                m.On(CreatureClip.Death, 1);
                var s = rt.localScale;
                m.Step(1);
                Assert.That(rt.localScale, Is.EqualTo(s), "the beaten stay still");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
