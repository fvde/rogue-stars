using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Rules.Core;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>The pull chamber (owner's sketch 05, 2026-12-01): the escalation's timing, its end state and the item tooltips.</summary>
    public class PullChamberTests
    {
        private GameObject _layer;

        [SetUp] public void SetUp() { _layer = new GameObject("Layer", typeof(RectTransform)); }
        [TearDown] public void TearDown() { Object.DestroyImmediate(_layer); }

        [Test]
        public void EveryRarityStep_LastsLongerThanTheOneBefore_AndTheWholeClimbGrowsWithTheBest()
        {
            for (int i = 1; i < 5; i++) Assert.That(PullRevealPlayer.StepDuration(i), Is.GreaterThan(PullRevealPlayer.StepDuration(i - 1)));
            Assert.That(PullRevealPlayer.EscalationDuration(Rarity.Common), Is.EqualTo(PullRevealPlayer.StepDuration(0)).Within(1e-4f));
            Assert.That(PullRevealPlayer.EscalationDuration(Rarity.Mythic), Is.GreaterThan(PullRevealPlayer.EscalationDuration(Rarity.Legendary)));
        }

        [Test]
        public void ChamberReveal_EndsOnThePortalOfTheBestRarity_AndATapOnAnItemShowsItsTooltip()
        {
            var items = new List<RevealItem>
            {
                new RevealItem { Kind = "alien", Id = "a", Name = "Blorp", Tier = Rarity.Common },
                new RevealItem { Kind = "alien", Id = "b", Name = "Thornqueen", Tier = Rarity.Legendary, Info = "Cashes Bleed in as healing." },
            };
            var modal = PullReveal.Show(_layer.transform, items, new RevealOptions { Title = "2× Aliens", Chamber = true });
            var player = modal.Root.GetComponent<PullRevealPlayer>();
            Assert.That(player.Finished, Is.True, "outside play mode the reveal opens in its end state");
            Assert.That(player.PortalTier, Is.EqualTo((int)Rarity.Legendary));
            Assert.That(modal.Root.transform.Find("Chamber"), Is.Not.Null);
            player.ShowTip(1);
            var tip = modal.Root.transform.Find("Tip:1");
            Assert.That(tip, Is.Not.Null);
            var texts = tip.GetComponentsInChildren<TMPro.TMP_Text>(true);
            // what it does, in panels; no rarity line, no shard remark (owner playtest 2026-12-02)
            Assert.That(System.Array.Exists(texts, t => t.text.Contains("Cashes Bleed")), Is.True);
            Assert.That(System.Array.Exists(texts, t => t.text.Contains("Legendary alien") || t.text.Contains("shards")), Is.False);
            Assert.That(tip.GetComponentsInChildren<RectTransform>(true).Any(r => r.name.StartsWith("Section:")), Is.True);
            player.HideTip();
            Assert.That(modal.Root.transform.Find("Tip:1"), Is.Null);
        }
    }
}
