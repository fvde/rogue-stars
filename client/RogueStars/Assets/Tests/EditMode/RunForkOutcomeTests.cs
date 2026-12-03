using System.Collections.Generic;
using NUnit.Framework;
using RogueStars.Client.Screens;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using RogueStars.UI;
using RogueStars.Client.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Run screen: the zoomed board with A / B landing tiles to tap at a fork (no text list), the "Roll n/N" clock, and the
    /// result screen of event / chest / campfire / shop outcomes (chance roll, gained/lost lines, auto waits for Continue).
    /// </summary>
    public sealed class RunForkOutcomeTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() { _f = new AppFixture(); RunScreen.InstantOutcomes = true; }
        [TearDown] public void TearDown() { RunScreen.InstantOutcomes = false; _f.Dispose(); }

        private static Transform FindNamed(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static string Texts(Transform root)
        {
            var parts = new List<string>();
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) if (t.gameObject.activeInHierarchy) parts.Add(t.text);
            return string.Join(" | ", parts);
        }

        private ActiveRun StartRun()
        {
            var level = C.MainLevel(1);
            Assert.That(_f.Service.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }).Ok, Is.True);
            return S.Run.Active;
        }

        /// <summary>start → 1 → 2 (fork) → A: 3 → 4 → 5 → 6 → 9 / B: 7 → 8 (shop) → 9 → 10 gate.</summary>
        private static void ForkBoard(ActiveRun run)
        {
            run.Tiles.Clear();
            string[] ids = { "start", "empty", "empty", "empty", "empty", "empty", "empty", "empty", "shop", "empty", "boss_gate" };
            for (int i = 0; i < ids.Length; i++) run.Tiles.Add(new RunTile { Id = i, TileId = ids[i], X = i, Y = i >= 7 && i <= 8 ? 1 : 0 });
            void Link(int a, int b) => run.Tiles[a].Next.Add(b);
            Link(0, 1); Link(1, 2); Link(2, 3); Link(2, 7); Link(3, 4); Link(4, 5); Link(5, 6); Link(6, 9); Link(7, 8); Link(8, 9); Link(9, 10);
            run.Tiles[7].X = 3; run.Tiles[8].X = 4;
            run.BossTile = -1; // the path ends at 10 (drawn as an arena tile; the arena itself is not open)
            run.BoardEnd = 10;
            run.Trail.Clear(); run.Trail.AddRange(new[] { 0, 1, 2 });
            run.Position = 2;
            run.Phase = RunPhase.ChooseBranch;
            run.BranchOptions.Clear(); run.BranchOptions.AddRange(new[] { 3, 7 });
            run.StepsLeft = 4;
        }

        [Test]
        public void BranchLanding_FollowsTheStepsLeft_AndStopsAtShops()
        {
            var run = StartRun();
            ForkBoard(run);
            Assert.That(RunScreen.BranchLanding(run, 0, C), Is.EqualTo(6), "A: 4 steps = 3, 4, 5, 6");
            Assert.That(RunScreen.BranchLanding(run, 1, C), Is.EqualTo(8), "B: the shop forces a stop");
            Assert.That(RunScreen.BranchPath(run, 0, C), Is.EqualTo(new List<int> { 3, 4, 5, 6 }));
            run.StepsLeft = 1;
            Assert.That(RunScreen.BranchLanding(run, 0, C), Is.EqualTo(3));
        }

        [Test]
        public void Fork_IsPickedOnTheBoard_AtTheHighlightedLandingTiles()
        {
            var run = StartRun();
            ForkBoard(run);
            _f.App.Router.Push(new RunScreen());
            var screen = (RunScreen)_f.App.Router.Current;
            Assert.That(_f.App.ModalLayer.childCount, Is.EqualTo(0), "no text list modal at a fork");
            var a = (RectTransform)FindNamed(screen.Root, "BranchPick:A");
            var b = (RectTransform)FindNamed(screen.Root, "BranchPick:B");
            Assert.That(a, Is.Not.Null);
            Assert.That(b, Is.Not.Null);
            Assert.That(Vector2.Distance(a.anchoredPosition, screen.OverlayPoint(WorldBoard.TopOf(run.Tiles[6]) + new Vector2(0, 0.2f))), Is.LessThan(0.5f), "A sits on its landing tile");
            Assert.That(Vector2.Distance(b.anchoredPosition, screen.OverlayPoint(WorldBoard.TopOf(run.Tiles[8]) + new Vector2(0, 0.2f))), Is.LessThan(0.5f), "B sits on the shop it stops at");
            Assert.That(a.sizeDelta.x, Is.GreaterThanOrEqualTo(150f), "a thumb-sized target");
            // run UI glitches #10: a bobbing arrow over each landing tile (no boxes), "Go left" / "Go right" in the controls
            Assert.That(FindNamed(a, "BranchArrow"), Is.Not.Null);
            Assert.That(FindNamed(b, "BranchArrow"), Is.Not.Null);
            Assert.That(FindNamed(a, "LandingBadge"), Is.Null, "no A · LAND box");
            RunScreen.ForkSides(run, C, out int left, out int right);
            Assert.That(new[] { left, right }, Is.EquivalentTo(new[] { 0, 1 }));
            // from the worm's point of view (owner 2026-12-03): "left" turns left of its heading into the fork, whatever the camera
            var fork = run.Tiles[run.Position];
            var before = run.Tiles[run.Trail[run.Trail.Count - 2]];
            Vector2 heading = new Vector2((float)(fork.PosX - before.PosX), (float)(fork.PosY - before.PosY));
            float Turn(int option) { var t = run.Tiles[run.BranchOptions[option]]; var d = new Vector2((float)(t.PosX - fork.PosX), (float)(t.PosY - fork.PosY)); return heading.x * d.y - heading.y * d.x; }
            Assert.That(Turn(left), Is.GreaterThanOrEqualTo(Turn(right)), "the left way turns left of the worm's heading");
            var goLeft = FindNamed(screen.Root, "BranchGo:" + (left == 0 ? "A" : "B"));
            var goRight = FindNamed(screen.Root, "BranchGo:" + (right == 0 ? "A" : "B"));
            Assert.That(Texts(goLeft), Does.Contain("Go left"));
            Assert.That(Texts(goRight), Does.Contain("Go right"));
            Assert.That(goLeft.GetComponent<RSButtonState>().view.skin, Is.SameAs(RSControls.Theme.Skin(RSControls.ColorOf(RunScreen.BranchColor(left)), RSShape.Rect)), "the theme of its arrow colour");
            Assert.That(FindNamed(a, "BranchArrow").GetComponent<Image>().sprite, Is.SameAs(RunScreen.ForkArrow(RunScreen.BranchColor(0))));
            Assert.That(FindNamed(screen.Root, "BranchOption:B"), Is.Not.Null, "the option tile is tappable too");
            Assert.That(FindNamed(screen.World.Root.transform, "BranchPath"), Is.Not.Null, "the walked path is highlighted");
            Assert.That(Texts(FindNamed(screen.Root, "RollButton")), Does.Contain("Pick a path"));

            b.GetComponent<Button>().onClick.Invoke();
            Assert.That(S.Run.Active.Phase, Is.EqualTo(RunPhase.Shop), "path B taken, stopped at the shop");
            Assert.That(S.Run.Active.Position, Is.EqualTo(8));
        }

        [Test]
        public void Board_IsZoomedIn_AndShowsTheRollClock()
        {
            // a tile's top face is at least 15% of the screen width (big, thumb-sized tap targets)
            Assert.That(Iso.TileW / WorldBoard.ViewWidth, Is.GreaterThanOrEqualTo(0.15f));
            var run = StartRun();
            _f.App.Router.Push(new RunScreen());
            var screen = (RunScreen)_f.App.Router.Current;
            int est = RunSystem.BossRollEstimate(C, run);
            Assert.That(est, Is.InRange(18, 35)); // level 1, the tutorial run, is shorter (~20 rolls; GDD §16)
            Assert.That(screen.Subtitle, Does.StartWith("Roll 0/" + est));                 // no laps: the path never repeats
            Assert.That(Texts(FindNamed(screen.Root, "RollCounter")), Does.Contain("0/" + est));
            Assert.That(Texts(FindNamed(screen.Root, "BossClock")), Does.Contain("BOSS"));
        }

        private RunScreen EventOnScreen(string eventId)
        {
            var run = StartRun();
            var tiles = new List<string>();
            for (int i = 0; i < 20; i++) tiles.Add("empty");
            run.Tiles.Clear();
            for (int i = 0; i <= tiles.Count; i++) { var t = new RunTile { Id = i, TileId = i == 0 ? "start" : "empty", X = i }; if (i < tiles.Count) t.Next.Add(i + 1); run.Tiles.Add(t); }
            run.BossTile = -1;
            run.Phase = RunPhase.Event; run.EventId = eventId; run.EventTile = 1;
            _f.App.Router.Push(new RunScreen());
            return (RunScreen)_f.App.Router.Current;
        }

        [Test]
        public void ChanceEvent_ShowsTheChanceRoll_AndAResultScreen()
        {
            var screen = EventOnScreen("abandoned_cache");
            Button search = null;
            foreach (var b in _f.App.ModalLayer.GetComponentsInChildren<Button>(true)) if (b.name.StartsWith("Button:Search it")) search = b;
            Assert.That(search, Is.Not.Null, "event option");
            Assert.That(Texts(_f.App.ModalLayer), Does.Contain("reward chest"), "the risk is spelled out");
            search.onClick.Invoke();
            if (!screen.OutcomeOpen) screen.Rebuild();
            Assert.That(screen.OutcomeOpen, Is.True, "result screen after the choice");
            var o = S.Run.Active.LastOutcome;
            var sheet = FindNamed(_f.App.ModalLayer, "Modal:Outcome");
            Assert.That(sheet, Is.Not.Null);
            string texts = Texts(sheet);
            Assert.That(FindNamed(sheet, "ChanceMeter"), Is.Not.Null, "chance indicator");
            Assert.That(texts, Does.Contain("60% chance"));
            Assert.That(texts, Does.Contain(o.Success ? "SUCCESS!" : "NO LUCK"));
            Assert.That(texts, Does.Contain("EVENT RESULT"));
            // rewards as tiles (owner 2026-12-02), the other effects as lines; no fight / XP / Danger lines
            foreach (var l in o.Lines)
                if (l.Kind != OutcomeKind.AccountLoot && l.Kind != OutcomeKind.Coins && l.Kind != OutcomeKind.Battle && l.Kind != OutcomeKind.Xp
                    && l.Kind != OutcomeKind.LevelUp && l.Kind != OutcomeKind.Danger)
                    Assert.That(texts, Does.Contain(RunScreen.OutcomeLineText(l, C)), l.Kind.ToString());
            if (o.Success) Assert.That(FindNamed(sheet, "RewardTiles"), Is.Not.Null, "the loot as reward tiles");
            else Assert.That(texts, Does.Contain(" HP"));
            Assert.That(texts, Does.Not.Contain("paid when you beat the boss"));
            Assert.That(FindNamed(sheet, "Icon"), Is.Not.Null, "icons per line");

            FindNamed(sheet, "OutcomeContinue").GetComponent<Button>().onClick.Invoke();
            Assert.That(screen.OutcomeOpen, Is.False);
            screen.Rebuild();
            Assert.That(screen.OutcomeOpen, Is.False, "shown once");
        }

        [Test]
        public void Campfire_And_GuardedChest_ResultsListWhatWasGranted()
        {
            var screen = EventOnScreen("treasure_pod");
            S.Run.Active.WormHp = 1e9; // the guardian fight is not under test
            Assert.That(_f.Service.ExecuteNow(new RunChooseEventOption { Index = 0 }).Ok, Is.True);
            while (_f.App.Router.Current is BattlePlaybackScreen bp) { bp.PlayAll(); _f.App.Router.Pop(); }
            screen.Rebuild();
            Assert.That(screen.OutcomeOpen, Is.True);
            string texts = Texts(FindNamed(_f.App.ModalLayer, "Modal:Outcome"));
            Assert.That(texts, Does.Contain("CHEST RESULT"));
            Assert.That(texts, Does.Contain("Fight"));
            Assert.That(FindNamed(_f.App.ModalLayer, "ChanceMeter"), Is.Null, "no chance roll without chance");
        }

        [Test]
        public void AutoMode_WaitsForContinue_OnTheResultScreen_ThenRollsOn()
        {
            var screen = EventOnScreen("abandoned_cache");
            screen.StartAuto();
            Assert.That(screen.AutoPaused, Is.True, "an event is a player decision");
            S.Run.Active.WormHp = S.Run.Active.WormMaxHp / 2;
            Assert.That(_f.Service.ExecuteNow(new RunChooseEventOption { Index = 0 }).Ok, Is.True); // a gamble: its sheet
            screen.Rebuild();
            Assert.That(screen.OutcomeOpen, Is.True);
            Assert.That(Texts(FindNamed(_f.App.ModalLayer, "Modal:Outcome")), Does.Contain("EVENT RESULT"));
            long rolls = S.Counter("run_rolls");
            for (int i = 0; i < 30; i++) screen.Frame(1f);
            Assert.That(screen.OutcomeOpen, Is.True, "the result waits for the player's tap (auto only rolls)");
            Assert.That(screen.AutoPaused, Is.True);
            Assert.That(S.Counter("run_rolls"), Is.EqualTo(rolls), "auto waits while the result is shown");
            FindNamed(_f.App.ModalLayer, "OutcomeContinue").GetComponent<Button>().onClick.Invoke();
            Assert.That(screen.OutcomeOpen, Is.False);
            Assert.That(screen.Auto, Is.True, "auto is still on");
            screen.Frame(1f);
            Assert.That(S.Counter("run_rolls"), Is.EqualTo(rolls + 1), "and rolls on");
        }

        [Test]
        public void OutcomeLines_ReadAsGainsAndLosses()
        {
            Assert.That(RunScreen.OutcomeLineText(new OutcomeLine(OutcomeKind.Coins, null, -25, false), C), Is.EqualTo("−25 coins"));
            Assert.That(RunScreen.OutcomeLineText(new OutcomeLine(OutcomeKind.Stat, "Atk", 8, true), C), Is.EqualTo("+8% ATK for the run"));
            Assert.That(RunScreen.OutcomeLineText(new OutcomeLine(OutcomeKind.AwakenRate, null, 15, false), C), Is.EqualTo("Boss awakens 15% faster for the rest of the run"));
            Assert.That(RunScreen.OutcomeLineText(new OutcomeLine(OutcomeKind.Battle, "won", 1, true), C), Is.EqualTo("Fight won"));
            var loot = new OutcomeLine(OutcomeKind.AccountLoot, Currencies.Biomass, 120, true) { Reward = Reward.Cur(Currencies.Biomass, 120) };
            Assert.That(RunScreen.OutcomeLineText(loot, C), Does.Not.Contain("paid when you beat the boss"));
        }
    }
}
