using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>Invasions v2 on screen: the Observatory's tier buttons start an attempt (RunMode.Invasion) on the run screen.</summary>
    public sealed class InvasionAttemptUiTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        [Test]
        public void TierButton_StartsAnAttempt_OnTheRunScreen()
        {
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            S.Counters[Requirements.MainLevelCounter] = 50;
            long now = _f.Service.NowMs;
            S.LiveOps.ServerInvasions.Add(new ServerInvasion { OccurrenceId = "server_rust_swarm@1", InvasionId = "rust_swarm", StartMs = now - 1000, EndMs = now + 3_600_000 });
            S.Wallet.Add(Currencies.InvasionAttempts, 3);
            _f.App.Router.Push(new ObservatoryScreen());
            var buttons = _f.App.Router.Current.Root.GetComponentsInChildren<Button>(true);
            var normal = buttons.First(b => b.name == "Tier:0");
            Assert.That(normal.interactable, Is.True);
            Assert.That(buttons.First(b => b.name == "Tier:3").interactable, Is.False, "Nightmare opens at level 140");
            normal.onClick.Invoke();
            Assert.That(S.Run.Active, Is.Not.Null);
            Assert.That(S.Run.Active.Mode, Is.EqualTo(RunMode.Invasion));
            Assert.That(_f.App.Router.Current, Is.InstanceOf<RunScreen>());
        }
    }
}
