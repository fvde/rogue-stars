using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Every kit v2 scaffold component on a few sheets at 1080 x 2400 (docs/design/ui-kit-v2-migration.md "Scaffold"):
    /// kit_scaffold_1_screen (the secondary top bar, section header, panel, list rows, status chips, tabs, progress bars, cards,
    /// reward slots, buttons and the pair), kit_scaffold_2_dialog (the dialog with a confirm pair), kit_scaffold_3_overlays (toast,
    /// tip bubble, tooltip, error bubble), kit_scaffold_4_legacy (the old helpers that now draw the v2 pieces: Kit.Ribbon,
    /// Ui.TabBar, Kit.TabChips, Kit.Button, Kit.RewardSlot, Kit.LevelBadge, Kit.ProgressPill, Kit.Card, Ui.Modal under the old
    /// header with the round back button). Explicit (<c>-testFilter KitV2ScaffoldShowcaseTests</c>, needs graphics: run WITHOUT
    /// -nographics); writes to <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/kit-scaffold.
    /// </summary>
    [Explicit("renders the kit v2 scaffold sheets; run with -testFilter KitV2ScaffoldShowcaseTests")]
    public sealed class KitV2ScaffoldShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        /// <summary>A secondary screen on the kit chrome with every in-body scaffold piece.</summary>
        private sealed class ScaffoldScreen : UiScreen
        {
            public override string Title => "Laboratory";
            public override bool KitHeader => true;
            public override string Subtitle => "Research 12 / 40";
            public override string[] IntroFeatures => new[] { Features.Parts };

            protected override void Build(RectTransform body)
            {
                var ore = KitV2.CurrencyIcon(Currencies.Ore);
                var dia = KitV2.CurrencyIcon(Currencies.Diamonds);
                KitV2.Tabs(body, new[] { "Offense", "Defense", "Elements" }, 0, null, new[] { false, true, false });
                var panel = KitV2.Panel(body, "Daily Quests");
                KitV2.ListRow(panel, ore, "Win 3 battles", "2 / 3 done · resets in 7h 14m", out var r1, 2);
                KitV2.Button(r1, "Claim", null, KitButtonStyle.Primary, 200, 90);
                KitV2.ListRow(panel, dia, "Open 5 chests", "Locked until level 12", out var r2, 0);
                KitV2.StatusChip(r2, "Lv 12", new Color32(0xFF, 0xD0, 0x48, 255));
                KitV2.ProgressBar(panel, 0.6f, "60 / 100", "hp_rage_yellow", 52, KitV2.CurrencyIcon(Currencies.Stamina));
                KitV2.ProgressBar(panel, 0.3f, "HP 300 / 1000", "hp_red", 44);
                KitV2.SectionHeader(body, "Rewards", "3 / 5");
                var slots = Ui.Row(body, 170, 16, null, 0, "Slots");
                slots.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                string[] states = { "claimed", "ready", "open", "open", "locked" };
                for (int i = 0; i < 5; i++) KitV2.RewardSlot(slots, i % 2 == 0 ? ore : dia, (100 * (i + 1)).ToString(), 160, i, states[i], "Slot" + i);
                KitV2.SectionHeader(body, "Heroes");
                var grid = Ui.Row(body, 270, 16, null, 0, "Cards");
                grid.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                KitV2.Card(grid, ore, "Ore Mine", null, 236, 260, true);
                KitV2.Card(grid, dia, "Vault", null, 236, 260, false, false, true);
                KitV2.Card(grid, ore, "Arena", null, 236, 260, false, true);
                var buttons = Ui.Row(body, 110, 16, null, 0, "ButtonRow");
                KitV2.Button(buttons, "Upgrade", null, KitButtonStyle.Primary, -1, 100, true, 40, ore);
                KitV2.Button(buttons, "Details", null, KitButtonStyle.Secondary);
                KitV2.Button(buttons, "Maxed", null, KitButtonStyle.Primary, -1, 100, false);
                KitV2.ButtonPair(body, "Confirm", null, "Cancel", null);
            }
        }

        /// <summary>A plain old-header screen built with the old helpers (they now draw the v2 pieces).</summary>
        private sealed class LegacyScreen : UiScreen
        {
            public override string Title => "Old helpers";
            protected override void Build(RectTransform body)
            {
                Kit.Ribbon(body, "Kit.Ribbon");
                Ui.TabBar(body, new[] { "Opponents", "Leaderboard", "Shop" }, 1, null);
                Kit.TabChips(body, new[] { "Daily", "Weekly", "Achievements" }, 0, null, 84, new[] { false, true, false });
                var card = Kit.Card(body);
                Ui.Label(card, "Kit.Card (grid_panel)", Theme.FontNormal);
                var row = Ui.Row(card, 100, 16);
                Kit.Button(row, "Kit.Button", null);
                Kit.Button(row, "Secondary", null, KitButtonColor.Secondary);
                var chips = Ui.Row(card, 60, 12);
                chips.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                Kit.LevelBadge(chips, "Lv 12");
                Kit.LevelBadge(chips, "3 / 10", Theme.Gold);
                Kit.ProgressPill(card, 0.45f, Theme.Gold, "45%");
                var slots = Ui.Row(body, 150, 12);
                slots.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                Kit.RewardSlot(slots, KitV2.CurrencyIcon(Currencies.Diamonds), "50", 140);
                Kit.RewardSlot(slots, KitV2.CurrencyIcon(Currencies.Ore), "500", 140, "ready");
                Kit.RewardSlot(slots, KitV2.CurrencyIcon(Currencies.Ore), "500", 140, "claimed");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Scaffold()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "scaffold_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_scaffold", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "kit-scaffold"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);
            _svc.DevGrantStarterKit();
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Diamonds, 2400), Reward.Cur(Currencies.Ore, 5000) });
            _svc.Refresh(_ => { });
            foreach (var id in OnboardingSystem.PendingCelebrations(_svc.State, _svc.Content).ToArray()) _svc.ExecuteNow(new FeatureCelebrate { FeatureId = id });

            _app.Router.Reset(new HubScreen());
            yield return Wait(0.3f);
            Ui.Clear(_app.ModalLayer);
            _app.Router.Push(new ScaffoldScreen());
            yield return Wait(0.8f);
            yield return Shot("kit_scaffold_1_screen");

            KitV2.Confirm(_app.ModalLayer, "Sell this part?", "You get 120 Ore back. The part is gone for good.", "Sell", null);
            yield return Wait(0.5f);
            yield return Shot("kit_scaffold_2_dialog");
            Ui.Clear(_app.ModalLayer);

            var layer = _app.ModalLayer;
            KitV2.Toast(layer, new Vector2(540, -360), "+120 Ore", KitV2.CurrencyIcon(Currencies.Ore));
            var tip = KitV2.Tooltip(layer, "Thermal Shock", "Burning foes take 30% more damage from Frost hits. Stacks with Overheat.", 760, false, new Color32(0xFF, 0xD2, 0x7A, 255));
            tip.anchoredPosition = new Vector2(0, 0);
            _app.Feedback.Tip("Arena unlocks at level 35");
            yield return Wait(0.5f);
            yield return Shot("kit_scaffold_3_overlays");
            Ui.Clear(layer);

            _app.Router.Push(new LegacyScreen());
            yield return Wait(0.6f);
            yield return Shot("kit_scaffold_4_legacy");
            Ui.Modal(_app.ModalLayer, "Ui.Modal", b => Ui.Label(b, "Every old popup is the kit dialog now.", Theme.FontNormal, Theme.Text, TextAnchor.MiddleCenter),
                new ModalButton("Close", null), new ModalButton("OK", null, Theme.Accent));
            yield return Wait(0.5f);
            yield return Shot("kit_scaffold_5_legacy_modal");
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("ShowcaseCamera");
            _cam = go.AddComponent<Camera>();
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.orthographic = true;
            _cam.cullingMask = ~(1 << World.WorldBoard.Layer);
            var canvas = _app.Root.GetComponentInParent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            canvas.planeDistance = 1;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 10;
            var fitter = _app.Root.GetComponent<SafeAreaFitter>();
            if (fitter != null) fitter.enabled = false;
            Ui.Stretch(_app.Root);
            _tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        }

        private IEnumerator Shot(string name)
        {
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_shots, name + ".png"), _tex.EncodeToPNG());
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }
    }
}
