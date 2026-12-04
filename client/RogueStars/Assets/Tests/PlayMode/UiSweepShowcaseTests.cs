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
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The UI sweep (owner playtest 2026-12-02: alignment, spacing and clipping across the UI): a day-30 Active player at the
    /// phone's 20:9 (1080×2400), every main screen and its modals. Explicit (<c>-testFilter UiSweepShowcaseTests</c>, needs
    /// graphics); writes to <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/ui_sweep.
    /// </summary>
    [Explicit("renders the UI sweep screenshots; run with -testFilter UiSweepShowcaseTests")]
    public sealed class UiSweepShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private GameState S => _svc.State;
        private ContentDb C => _svc.Content;

        [UnityTest, Timeout(1800000)]
        public IEnumerator Sweep()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "sweep_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_sweep", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "ui_sweep"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);
            _svc.DevJump(30, "Active", 7);
            _svc.Refresh(_ => { });
            foreach (var id in S.Onboarding.Unlocked.Keys.ToList()) S.Onboarding.Celebrated.Add(id);
            yield return Wait(0.5f);

            _app.Router.Reset(new HubScreen());
            yield return Wait(1.0f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("01_home");

            yield return OpenScreen("city");
            yield return Wait(0.6f);
            yield return Shot("02_city");
            var city = _app.Router.Current as CityScreen;
            if (ClickFirst(_app.Root, "Dock:Build")) { yield return Wait(0.8f); yield return Shot("03_city_build"); ClickText(_app.Root, "Done"); yield return Wait(0.5f); }
            if (ClickFirst(_app.Root, "Dock:Workers")) { yield return Wait(0.8f); yield return Shot("04_city_workers"); ClickText(_app.Root, "Done"); yield return Wait(0.5f); }
            if (ClickFirst(_app.Root, "Dock:Output")) { yield return Wait(0.6f); yield return Shot("05_city_output"); Ui.Clear(_app.ModalLayer); yield return Wait(0.3f); }
            if (ClickFirst(_app.Root, "Menu:aliens")) { yield return Wait(0.8f); yield return Shot("06_city_launch_pod"); }
            var farm = S.City.Buildings.FirstOrDefault(b => b.Placed && C.Blueprint(b.BlueprintId)?.ProduceCurrency != null);
            if (city != null && farm != null) { city.Select(farm.Uid); yield return Wait(0.6f); yield return Shot("07_city_card"); city.WorkerPicker(farm.Uid); yield return Wait(0.5f); yield return Shot("08_worker_picker"); Ui.Clear(_app.ModalLayer); }
            var pullB = S.City.Buildings.FirstOrDefault(b => b.Placed && C.Blueprint(b.BlueprintId)?.Pull != null);
            if (city != null && pullB != null) { city.Select(null); city.Select(pullB.Uid); yield return Wait(0.6f); yield return Shot("09_city_pull_card"); }
            if (city != null && pullB != null) { CitySystem.Building(S, pullB.Uid).Chances = 2; city.PopChances(pullB.Uid, true); yield return Wait(0.3f); yield return Shot("10_city_pop_float"); }
            Ui.Clear(_app.ModalLayer);

            yield return OpenScreen("shop");
            yield return Shot("11_shop_portal");
            var featured = _app.Root.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == "FeaturedSprite");
            if (featured != null) { featured.onClick.Invoke(); yield return Wait(0.4f); yield return Shot("11b_shop_banner_tip"); Ui.Clear(_app.ModalLayer); }
            var sheetRewards = new List<Reward> { Reward.Cur(Currencies.Diamonds, 100), Reward.Cur(Currencies.PartTokens, 3), new Reward(RewardKinds.Part, C.PartsConfig.Defs.Keys.OrderBy(k => k).First(), 1, 2), new Reward(RewardKinds.Alien, C.AlienTypes.Keys.OrderBy(k => k).First(), 1) };
            var sheet = RewardSheet.Show(_app, "Daily chest", sheetRewards);
            yield return Wait(0.5f);
            yield return Shot("11c_reward_sheet");
            var tileBtn = sheet.Root.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name.StartsWith("Reward:part"));
            if (tileBtn != null) { tileBtn.onClick.Invoke(); yield return Wait(0.3f); yield return Shot("11d_reward_sheet_tip"); }
            Ui.Clear(_app.ModalLayer);
            foreach (var sec in new[] { "Offers", "Diamonds", "Items" }) { ClickText(_app.Root, sec); yield return Wait(0.7f); yield return Shot("12_shop_" + sec.ToLowerInvariant()); }
            // hero summon event: the screen, the featured hero's tooltip, the exchange, a 10× pull
            S.Wallet.Add(Currencies.HeroTickets, 20);
            S.Wallet.Add(Currencies.HeroSigils, 6000);
            _app.Router.Push(new SummonEventScreen(SummonEventType.Hero));
            yield return Wait(1.0f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("12d_summon_hero");
            var summonTrack = _app.Root.GetComponentsInChildren<ScrollRect>(false).FirstOrDefault(sr => sr.name == "Track");
            if (summonTrack != null) { summonTrack.horizontalNormalizedPosition = 1; yield return Wait(0.3f); yield return Shot("12e_summon_track_end"); }
            var feat = _app.Root.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.transform.parent != null && b.transform.parent.name == "FeaturedStage");
            if (feat != null) { feat.onClick.Invoke(); yield return Wait(0.3f); yield return Shot("12f_summon_hero_tip"); Ui.Clear(_app.ModalLayer); }
            _app.Router.Push(new SummonEventScreen(SummonEventType.Hero, SummonEventScreen.ExchangePage));
            yield return Wait(0.8f);
            yield return Shot("12g_summon_exchange");
            _app.Router.Pop();
            yield return Wait(0.5f);
            if (_app.Router.Current is SummonEventScreen ses) { ses.Pull(10, SummonEventSystem.CurrentEvent(S, C, SummonEventType.Hero, _svc.NowMs)?.Id); yield return Wait(6f); yield return Shot("12h_summon_pull"); Ui.Clear(_app.ModalLayer); }
            yield return OpenScreen("passes");
            yield return Shot("13_passes");
            yield return OpenScreen("quests");
            yield return Shot("14_quests_daily");
            foreach (var tab in new[] { "Weekly", "Achieve", "Login", "Week 1" }) { yield return Tab(tab); yield return Shot("15_quests_" + tab.ToLowerInvariant()); }
            yield return OpenScreen("aliens");
            yield return Shot("16_aliens");
            if (ClickFirst(_app.Root, "Alien:")) { yield return Wait(0.6f); yield return Shot("17_alien_detail"); Ui.Clear(_app.ModalLayer); }
            yield return OpenScreen("worm");
            yield return Shot("18_worm");
            yield return OpenScreen("parts");
            yield return Shot("19_parts");
            yield return OpenScreen("forge");
            yield return Shot("20_forge");
            yield return OpenScreen("laboratory");
            yield return Shot("21_laboratory");
            yield return OpenScreen("portals");
            yield return Shot("22_portals");
            yield return OpenScreen("arena");
            yield return Shot("23_arena");

            // the pull reveal's tooltips: an alien, a blueprint, a part
            var alien = C.AlienTypes.Keys.OrderBy(k => k).First();
            var bp = C.Blueprints.Keys.OrderBy(k => k).First(k => C.Blueprint(k).Placement != null);
            var part = C.PartsConfig.Defs.Keys.OrderBy(k => k).First(k => C.PartsConfig.Defs[k].SkillIds.Count > 0);
            var items = PullReveal.FromRewards(new List<Reward> { new Reward(RewardKinds.Alien, alien, 1), new Reward(RewardKinds.Blueprint, bp, 1), new Reward(RewardKinds.Part, part, 1, 2) }, C);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.5f);
            var modal = PullReveal.Show(_app.ModalLayer, items, new RevealOptions { Title = "Tooltips", Chamber = true, Skip = true });
            yield return Wait(1.5f);
            var player = modal.Root.GetComponent<PullRevealPlayer>();
            for (int i = 0; i < items.Count; i++) { player.ShowTip(i); yield return Wait(0.3f); yield return Shot("24_tip_" + items[i].Kind); }
            Ui.Clear(_app.ModalLayer);
        }

        private IEnumerator OpenScreen(string id)
        {
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.2f);
            _app.Open(id);
            yield return Wait(0.9f);
            Ui.Clear(_app.ModalLayer); // no unlock moment or tip over the screen
            yield return Wait(0.1f);
        }

        private IEnumerator Tab(string label)
        {
            ClickText(_app.Root, label);
            yield return Wait(0.7f);
        }

        private static bool ClickText(Transform root, string text)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.GetComponentInChildren<TMP_Text>()?.text == text) { b.onClick.Invoke(); return true; }
            return false;
        }

        private static bool ClickFirst(Transform root, string prefix)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.name.StartsWith(prefix) && b.interactable) { b.onClick.Invoke(); return true; }
            return false;
        }

        private static void Scroll(Transform root, float pos)
        {
            var sr = root.GetComponentsInChildren<ScrollRect>(false).OrderByDescending(s => s.content != null ? s.content.rect.height : 0).FirstOrDefault();
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = pos; }
        }

        /// <summary>Scrolls <paramref name="sr"/> so <paramref name="target"/>'s top sits near the view's top.</summary>
        private static void ScrollTo(ScrollRect sr, RectTransform target)
        {
            var content = sr.content;
            float contentH = content.rect.height, viewH = sr.viewport != null ? sr.viewport.rect.height : ((RectTransform)sr.transform).rect.height;
            if (contentH <= viewH) return;
            var local = content.InverseTransformPoint(target.TransformPoint(new Vector3(0, target.rect.yMax, 0)));
            float fromTop = -local.y - 40;
            sr.verticalNormalizedPosition = Mathf.Clamp01(1 - fromTop / (contentH - viewH));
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

        [TearDown]
        public void TearDown()
        {
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
