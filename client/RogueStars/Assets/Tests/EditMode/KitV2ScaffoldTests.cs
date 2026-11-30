using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>A secondary screen on the kit v2 chrome (<see cref="UiScreen.KitHeader"/>): the scaffold tests' screen.</summary>
    internal sealed class KitHeaderTestScreen : UiScreen
    {
        public override string Title => "Laboratory";
        public override bool KitHeader => true;
        public override string[] IntroFeatures => new[] { Features.Parts };
        protected override void Build(RectTransform body) => KitV2.SectionHeader(body, "Section");
    }

    /// <summary>
    /// The kit v2 scaffold (docs/design/ui-kit-v2-migration.md "Scaffold"): the secondary screen top bar (round back, title,
    /// round "?", currency pills in the bar's second row), the dialog every popup uses (Ui.Modal included), the tabs (Ui.TabBar
    /// and Kit.TabChips included), the buttons and their pair, the reward slot (Kit.RewardSlot included), the toast and the
    /// status chip, and that the old helpers now draw the v2 pieces.
    /// </summary>
    public sealed class KitV2ScaffoldTests
    {
        private AppFixture _f;
        private GameObject _host;
        private RectTransform Host => (RectTransform)_host.transform;

        [SetUp]
        public void SetUp()
        {
            KitArt.ClearCache();
            _host = new GameObject("Host", typeof(RectTransform));
            Host.sizeDelta = new Vector2(1080, 2400);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_host);
            _f?.Dispose();
            _f = null;
            KitArt.ClearCache();
        }

        private static Transform Find(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static Sprite SpriteOf(Transform t) => t.GetComponent<Image>().sprite;

        [Test]
        public void KitHeaderScreen_HasTheKitTopBar_BackTitleHelpAndPills()
        {
            _f = new AppFixture();
            _f.Service.DevSetFlag(Features.DevUnlockAllFlag, true);
            foreach (var id in OnboardingSystem.PendingCelebrations(_f.Service.State, _f.Service.Content).ToArray())
                _f.Service.ExecuteNow(new FeatureCelebrate { FeatureId = id }); // no unlock moment on the way back
            var screen = new KitHeaderTestScreen();
            _f.App.Router.Push(screen);
            _f.App.Bar.Build();
            Assert.That(screen.CoversResourceBar, Is.True, "the kit bar replaces the app bar");
            var back = Find(screen.Root, "BackButton");
            Assert.That(back, Is.Not.Null);
            Assert.That(back.GetComponent<RSButtonState>().view.skin, Is.SameAs(RSControls.Theme.Skin(RSColor.Blue, RSShape.Round)), "rollout A: the modular round back button");
            Assert.That(back.GetComponent<RSButtonState>().symbol.sprite, Is.SameAs(KitArt.Get("icon_back")), "the owner's back arrow (2026-11-30 icon set)");
            Assert.That(Find(screen.Root, "Title").GetComponent<TMP_Text>().text, Is.EqualTo("Laboratory"));
            Assert.That(screen.HelpButton, Is.Not.Null);
            Assert.That(screen.HelpButton.name, Is.EqualTo("HelpButton"));
            Assert.That(screen.HelpButton.gameObject.activeSelf, Is.True, "Parts is unlocked: its intro can be replayed");
            Assert.That(Find(screen.Root, "ChipBg:" + Currencies.Stamina), Is.Not.Null, "the currency pills live in the screen's bar");
            Assert.That(Find(screen.Root, "ProfileChip"), Is.Null, "no profile on a secondary screen");
            Assert.That(SpriteOf(Find(screen.Root, "Bar")), Is.EqualTo(KitArt.Get("topbar")));
            back.GetComponent<Button>().onClick.Invoke();
            Assert.That(_f.App.Router.Current, Is.Not.SameAs(screen), "back pops the screen");
        }

        [Test]
        public void OldHeader_BackButton_IsTheRoundKitButton()
        {
            var b = Kit.BackButton(Host, "<", () => { });
            Assert.That(b.name, Is.EqualTo("BackButton"));
            Assert.That(b.GetComponent<RSButtonState>().view.skin, Is.SameAs(RSControls.Theme.Skin(RSColor.Blue, RSShape.Round)), "the modular round button");
        }

        [Test]
        public void Dialog_HasTheKitFrame_AndAnyButtonCloses()
        {
            int confirmed = 0;
            var m = KitV2.Dialog(Host, "Sell part?", b => Ui.Label(b, "Gone for good."), new[]
            {
                new ModalButton("Cancel", null), new ModalButton("Sell", () => confirmed++, Theme.Accent),
            });
            var root = m.Root.transform;
            Assert.That(root.name, Is.EqualTo("Modal:Sell part?"));
            Assert.That(SpriteOf(root.Find("Box")), Is.EqualTo(KitTheme.V3 ? KitArt.Get("dialog") : KitArt.Get("grid_panel")), "kit v3: modal_standard");
            Assert.That(SpriteOf(root.Find("Box/Header")), Is.EqualTo(KitArt.Get("grid_header")));
            Assert.That(root.Find("Box/Header/Title").GetComponent<TMP_Text>().text, Is.EqualTo("Sell part?"));
            var row = root.Find("Box/Buttons");
            Assert.That(row.GetChild(0).name, Is.EqualTo("Button:Cancel"), "cancel left");
            Assert.That(row.GetChild(0).GetComponent<RSButtonState>().view.skin, Is.SameAs(RSControls.Theme.Skin(RSColor.Blue, RSShape.Rect)), "cancel: blue");
            Assert.That(row.GetChild(1).GetComponent<RSButtonState>().view.skin, Is.SameAs(RSControls.Theme.Skin(RSColor.Gold, RSShape.Rect)), "the accent is the gold primary");
            row.GetChild(1).GetComponent<Button>().onClick.Invoke();
            Assert.That(confirmed, Is.EqualTo(1));
            Assert.That(m.IsOpen, Is.False);
        }

        [Test]
        public void UiModal_IsTheKitDialog()
        {
            var m = Ui.Modal(Host, "Resources", b => { }, new ModalButton("Close", null));
            Assert.That(m.Root.transform.Find("Box/Header/Title"), Is.Not.Null);
            Assert.That(m.Root.transform.Find("Box/Buttons/Button:Close"), Is.Not.Null);
            var keep = Ui.Modal(Host, "Keep", b => { }, new ModalButton("Stay", null, null, true));
            keep.Root.transform.Find("Box/Buttons/Button:Stay").GetComponent<Button>().onClick.Invoke();
            Assert.That(keep.IsOpen, Is.True, "KeepOpen");
        }

        [Test]
        public void Tabs_SwapTheTabArt_AndKeepTheirNames()
        {
            int picked = -1;
            var bar = KitV2.Tabs(Host, new[] { "Parts", "Levels" }, 0, i => picked = i, new[] { false, true });
            RSButtonState Tab(Button b) => b.GetComponent<RSButtonState>();
            var blue = RSControls.Theme.Skin(RSColor.Blue, RSShape.Rect);
            var gray = RSControls.Theme.Skin(RSColor.Gray, RSShape.Rect);
            Assert.That(Tab(bar.Buttons[0]).view.skin, Is.SameAs(blue), "selected: blue");
            Assert.That(Tab(bar.Buttons[0]).Selected, Is.True, "+ the selection overlay");
            Assert.That(Tab(bar.Buttons[1]).view.skin, Is.SameAs(gray), "idle: gray");
            Assert.That(bar.Buttons[1].transform.Find("Badge"), Is.Not.Null, "the one red badge");
            bar.Buttons[1].onClick.Invoke();
            Assert.That(picked, Is.EqualTo(1));
            Assert.That(Tab(bar.Buttons[1]).view.skin, Is.SameAs(blue));
            Assert.That(Tab(bar.Buttons[0]).view.skin, Is.SameAs(gray));
            Assert.That(Tab(bar.Buttons[0]).Selected, Is.False);
            var old = Ui.TabBar(Host, new[] { "Opponents", "Leaderboard" }, 1, null);
            Assert.That(old.Buttons[1].name, Is.EqualTo("Button:Leaderboard"), "Ui.TabBar keeps the button names");
            Assert.That(Tab(old.Buttons[1]).view.skin, Is.SameAs(blue));
            var chips = Kit.TabChips(Host, new[] { "Daily", "Weekly" }, 0, null, 84, new[] { true, false });
            Assert.That(chips.Buttons[0].name, Is.EqualTo("Tab:Daily"));
            Assert.That(chips.Buttons[0].transform.Find("NotifyDot") ?? chips.Buttons[0].transform.Find("Badge"), Is.Not.Null);
        }

        [Test]
        public void Buttons_PrimarySecondaryDisabled_AndThePair()
        {
            var on = KitV2.Button(Host, "Claim", null);
            var off = KitV2.Button(Host, "Claim2", null, KitButtonStyle.Secondary, 300, 100, false);
            Assert.That(on.name, Is.EqualTo("Button:Claim"));
            Assert.That(on.GetComponent<RSButtonState>().view.skin, Is.SameAs(RSControls.Theme.Skin(RSColor.Gold, RSShape.Rect)), "primary: gold");
            Assert.That(on.targetGraphic.color, Is.EqualTo(Color.white));
            Assert.That(((Image)off.targetGraphic).material, Is.SameAs(RSControls.Theme.Skin(RSColor.Gray, RSShape.Rect).normalMaterial), "disabled: the gray skin");
            Assert.That(off.GetComponentInChildren<TMP_Text>().fontSharedMaterial, Is.SameAs(KitLabel.Preset(true, KitLabelStyle.Dim)), "disabled caption: the Dim preset");
            var pair = KitV2.ButtonPair(Host, "Buy", null, "Cancel", null);
            Assert.That(pair.GetChild(0).name, Is.EqualTo("Button:Cancel"));
            Assert.That(pair.GetChild(1).name, Is.EqualTo("Button:Buy"));
            var kit = Kit.Button(Host, "Go", null);
            Assert.That(kit.GetComponent<RSButtonState>().view.skin, Is.SameAs(RSControls.Theme.Skin(RSColor.Gold, RSShape.Rect)), "Kit.Button Primary is the gold primary");
        }

        [Test]
        public void RewardSlot_States_AndTheOldHelperDelegates()
        {
            var claimed = KitV2.RewardSlot(Host, null, "x5", 160, 2, "claimed");
            Assert.That(claimed.Find("Tile").GetComponent<Image>().material, Is.SameAs(RSControls.Theme.Tile(RSTile.Epic).normalMaterial), "rollout A: the universal tile, epic");
            Assert.That(claimed.Find("Check"), Is.Not.Null);
            Assert.That(KitV2.RewardSlot(Host, null, null, 160, 0, "locked").Find("Lock"), Is.Not.Null);
            Assert.That(KitV2.RewardSlot(Host, null, null, 160, 0, "ready").Find("Glow"), Is.Not.Null);
            var old = Kit.RewardSlot(Host, null, "100", 140);
            Assert.That(old.Find("Tile").GetComponent<Image>().material, Is.SameAs(RSControls.Theme.Tile(RSTile.Common).normalMaterial));
            Assert.That(old.Find("Amount").GetComponent<TMP_Text>().text, Is.EqualTo("100"));
        }

        [Test]
        public void Toast_StatusChip_SectionHeader_AreKitPieces()
        {
            RunFx.Instant = true;
            try
            {
                var toast = RunFx.Toast(Host, new Vector2(540, -400), "Bought!");
                Assert.That(SpriteOf(toast), Is.EqualTo(KitArt.Get("hud_pill")));
                Assert.That(toast.Find("Text").GetComponent<TMP_Text>().text, Is.EqualTo("Bought!"));
            }
            finally { RunFx.Instant = false; }
            Assert.That(SpriteOf(KitV2.StatusChip(Host, "Lv 12")), Is.EqualTo(KitArt.Get("timer_chip")));
            Assert.That(SpriteOf(Kit.LevelBadge(Host, "Lv 3")), Is.EqualTo(KitArt.Get("timer_chip")), "Kit.LevelBadge is the status chip");
            var ribbon = Kit.Ribbon(Host, "Featured");
            Assert.That(ribbon.name, Is.EqualTo("Ribbon:Featured"), "the old ribbon's name");
            Assert.That(SpriteOf(ribbon), Is.EqualTo(KitArt.Get("grid_header")));
        }
    }
}
