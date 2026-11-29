using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The kit v3 foundation in one run at 1080 x 2400 (docs/design/ui-kit-v3.md): kit3_1_scaffold (every scaffold piece on a
    /// secondary screen: top bar, tabs, panel, list rows, chips, bars, reward slots, cards, all button styles and states, the
    /// pair, toggle and checkbox), kit3_2_home_early, kit3_3_home_midgame, kit3_4_dialog (the confirm dialog) and
    /// kit3_5_settings. Explicit (<c>-testFilter KitV3ShowcaseTests</c>, needs graphics: run WITHOUT -nographics); writes to
    /// <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/kit3.
    /// </summary>
    [Explicit("renders the kit v3 showcase; run with -testFilter KitV3ShowcaseTests")]
    public sealed class KitV3ShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private ManualClock _clock;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private GameState S => _svc.State;

        /// <summary>A secondary screen on the kit chrome with every in-body scaffold piece.</summary>
        private sealed class ScaffoldScreen : UiScreen
        {
            public override string Title => "Laboratory";
            public override bool KitHeader => true;
            public override string Subtitle => "Research 12 / 40";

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
                KitV2.SectionHeader(body, "Rewards", "3 / 5");
                var slots = Ui.Row(body, 170, 16, null, 0, "Slots");
                slots.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                string[] states = { "claimed", "ready", "open", "open", "locked" };
                for (int i = 0; i < 5; i++) KitV2.RewardSlot(slots, i % 2 == 0 ? ore : dia, (100 * (i + 1)).ToString(), 160, i, states[i], "Slot" + i);
                var grid = Ui.Row(body, 270, 16, null, 0, "Cards");
                grid.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                KitV2.Card(grid, ore, "Ore Mine", null, 236, 260, true);
                KitV2.Card(grid, dia, "Vault", null, 236, 260, false, false, true);
                KitV2.Card(grid, ore, "Arena", null, 236, 260, false, true);
                var b1 = Ui.Row(body, 100, 16, null, 0, "ButtonRow1");
                KitV2.Button(b1, "Upgrade", null, KitButtonStyle.Primary, -1, 100, true, 40, ore);
                KitV2.Button(b1, "Details", null, KitButtonStyle.Secondary);
                KitV2.Button(b1, "Maxed", null, KitButtonStyle.Primary, -1, 100, false);
                var b2 = Ui.Row(body, 100, 16, null, 0, "ButtonRow2");
                KitV2.Button(b2, "Sell", null, KitButtonStyle.Danger);
                KitV2.Button(b2, "Later", null, KitButtonStyle.Neutral);
                KitV2.Button(b2, "Claim", null, KitButtonStyle.Positive);
                KitV2.Button(b2, "VIP", null, KitButtonStyle.Premium);
                KitV2.ButtonPair(body, "Confirm", null, "Cancel", null);
                var controls = KitV2.Panel(body, null, 20, 4, "Controls");
                KitV2.Toggle(controls, "Music", true, null);
                KitV2.Toggle(controls, "Vibration", false, null);
                KitV2.Checkbox(controls, "Skip intros", true, null);
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator KitV3()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "kit3_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_kit3", "Wiggles", _clock, 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "kit3"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);
            HubScreen.SkyOverride = ArtCatalog.SkyDay;

            // ---- an early player: level 1 cleared, level 2 next ----
            var level1 = _svc.Content.MainLevel(1);
            for (int attempt = 0; attempt < 3 && S.Counter(Requirements.MainLevelCounter) < 1; attempt++)
            {
                _svc.ExecuteNow(new RunStart { PortalId = level1.PortalId, LevelId = level1.Id, Mode = RunMode.Normal });
                for (int i = 0; i < 500 && S.Run.Active != null; i++) _svc.ExecuteNow(new RunAutoStep { Farming = true, FarmShops = true });
            }
            foreach (var id in OnboardingSystem.PendingCelebrations(S, _svc.Content).ToArray()) _svc.ExecuteNow(new FeatureCelebrate { FeatureId = id });
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Ore, 600) });
            _svc.Refresh(_ => { });
            OpenHub();
            yield return Wait(0.5f);
            yield return Shot("kit3_2_home_early");

            // ---- mid-game: level 55 next, every feature, season pass, a live event and an invasion ----
            S.Counters[Requirements.MainLevelCounter] = 54;
            S.Run.MainArchive = new ProgressArchive { Full = 54 };
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            foreach (var id in OnboardingSystem.PendingCelebrations(S, _svc.Content).ToArray()) _svc.ExecuteNow(new FeatureCelebrate { FeatureId = id });
            foreach (var ev in _svc.Content.LiveOpsSchedule)
            {
                if (ev.Kind == LiveOpsKind.Invasion) continue;
                if (ev.Schedule.TryNext(_clock.NowMs, out long start, out long end)) { _clock.NowMs = start + (end - start) / 3; break; }
            }
            foreach (var inv in _svc.Content.Invasions.Values)
            {
                S.LiveOps.ServerInvasions.Add(new ServerInvasion { OccurrenceId = "inv_showcase", InvasionId = inv.Id, StartMs = _clock.NowMs - 3_600_000, EndMs = _clock.NowMs + 2 * 3_600_000 + 300_000 });
                break;
            }
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Ore, 15_200), Reward.Cur(Currencies.Diamonds, 640) });
            S.Shop.SeasonQuestXp += 12 * Math.Max(1, _svc.Content.SeasonPass.XpPerLevel) + _svc.Content.SeasonPass.XpPerLevel / 2;
            _svc.Refresh(_ => { });
            OpenHub();
            yield return Wait(0.5f);
            yield return Shot("kit3_3_home_midgame");

            // ---- the scaffold sheet, the dialog, settings ----
            Ui.Clear(_app.ModalLayer);
            _app.Router.Push(new ScaffoldScreen());
            yield return Wait(0.8f);
            yield return Shot("kit3_1_scaffold");

            KitV2.Confirm(_app.ModalLayer, "Sell this part?", "You get 120 Ore back. The part is gone for good.", "Sell", null);
            yield return Wait(0.5f);
            yield return Shot("kit3_4_dialog");
            Ui.Clear(_app.ModalLayer);

            _app.Router.Push(new SettingsScreen());
            yield return Wait(0.6f);
            yield return Shot("kit3_5_settings");
            HubScreen.SkyOverride = null;
        }

        private void OpenHub()
        {
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            _app.Bar.Rebuild();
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
            _cam.cullingMask = ~(1 << WorldBoard.Layer);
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
