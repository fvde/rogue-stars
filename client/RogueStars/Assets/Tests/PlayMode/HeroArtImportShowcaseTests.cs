using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The hero art import of 2026-11-28 at 1080 × 2400: the Heroes screen (every hero card in its skin), the home with an
    /// equipped hero (top bar power icon, Growth Fund rail icon), the worm screen (power plate), the portal map's NEXT node,
    /// the run board and a battle with the hero's skin, and the loading screen (loading_bg, bar in the bottom band). Explicit
    /// (<c>-testFilter HeroArtImportShowcaseTests</c>); writes to $ROGUESTARS_SHOTS_DIR. Needs a graphics device: run WITHOUT
    /// -nographics.
    /// </summary>
    [Explicit("renders the hero art-import screenshots; run with -testFilter HeroArtImportShowcaseTests")]
    public sealed class HeroArtImportShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private const string Hero = "hero_chef";
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        [UnityTest, Timeout(900000)]
        public IEnumerator Showcase()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "heroart_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_heroart", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "heroart"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);

            var c = _svc.Content;
            var s = _svc.State;
            _svc.DevGrantStarterKit();
            s.Counters[Requirements.MainLevelCounter] = 12;
            for (int i = 1; i <= 12; i++) s.Run.Levels[c.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            s.Flags.Add(Features.DevUnlockAllFlag);
            foreach (var f in c.FeatureDefs.Keys) s.Onboarding.Celebrated.Add(f);
            int n = 0;
            foreach (var h in c.HeroConfig.Defs.Keys) s.Heroes.Owned[h] = new HeroEntry { Stars = 1 + n % 5, Level = 5 + 3 * n++ };
            s.Heroes.Equipped = Hero;
            _svc.Refresh(_ => { });

            // 1. home: the equipped hero on the planet, the power icon in the top bar, the Growth Fund rail icon
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.8f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("ha_01_home");

            // 2. the Heroes screen: every card in its skin
            _app.Router.Push(new HeroesScreen());
            yield return Wait(0.5f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("ha_02_heroes");

            // 3. the worm screen: the equipped hero's portrait, the power plate's icon
            _app.Router.Reset(new HubScreen());
            _app.Open("worm");
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("ha_03_worm");

            // 4. the portal map: the NEXT node's ring art
            _app.Router.Reset(new HubScreen());
            _app.Open("portals");
            yield return Wait(0.8f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("ha_04_portals");

            // 5. the run board and a battle with the hero's skin
            _app.Router.Reset(new HubScreen());
            var level = c.MainLevel(3);
            var start = _svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal });
            Assert.That(start.Ok, Is.True, start.Error);
            _app.Router.Push(new RunScreen());
            yield return Wait(1.0f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("ha_05_board");
            var lo = new CombatLoadout { DisplayName = "Wiggles", MountId = s.Mounts.Active, HeroId = Hero };
            lo.WormStats.Add(new StatMod(StatId.Hp, 4000)).Add(new StatMod(StatId.Atk, 160)).Add(new StatMod(StatId.Speed, 100));
            var setup = new BattleSetup { RoundCap = 12 };
            setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, new[] { "gen_power", "crit_keen", "ice_shard" }));
            setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "magma_slug", 3, 0, 300));
            setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "ash_wraith", 3, 0, 300));
            var battle = BattleSimulator.Simulate(setup, c, new Rng(5UL));
            var play = new BattlePlaybackScreen(battle);
            _app.Router.Push(play);
            yield return Wait(0.3f);
            play.PlaySteps(Math.Min(3, battle.Log.Count - 1));
            yield return Wait(0.6f);
            yield return Shot("ha_06_battle");
            _app.Router.Pop();
            BattlePlaybackScreen.Instant = true;
            _svc.ExecuteNow(new RunAbandon());
            BattlePlaybackScreen.Instant = false;

            // 6. the loading screen (the bootstrap skips it in batchmode: shown here by hand)
            _app.Router.Reset(new HubScreen());
            var ls = LoadingScreen.ShowOverlay();
            ls.ManualTick = true;
            var lc = ls.GetComponentInParent<Canvas>();
            lc.renderMode = RenderMode.ScreenSpaceCamera; lc.worldCamera = _cam; lc.planeDistance = 0.5f; lc.sortingOrder = LoadingScreen.SortingOrder;
            ls.ReadyWhen = () => false;
            for (int i = 0; i < 40; i++) ls.Tick(0.1f);
            ls.ShowTip(0);
            yield return Shot("ha_07_loading");
            UnityEngine.Object.Destroy(lc.gameObject);
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("HeroArtCamera");
            _cam = go.AddComponent<Camera>();
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.orthographic = true;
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
            _app.Feedback.Tick(60);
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
            if (LoadingScreen.Current != null) UnityEngine.Object.Destroy(LoadingScreen.Current.GetComponentInParent<Canvas>().gameObject);
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
