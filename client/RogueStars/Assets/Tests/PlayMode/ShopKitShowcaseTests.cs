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
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Kit v3 showpieces batch 2 (the shop): a late player's Shop tabs (Offers top and scrolled, Diamonds, Items), the Passes
    /// page and, where the build has it, the purchase dialog of a Diamond-priced offer, at 1080×2340 (1080_&lt;name&gt;.png).
    /// Explicit; run WITHOUT -nographics (ROGUESTARS_SHOTS_DIR = output folder).
    /// </summary>
    [Explicit("renders the shop kit screenshots; run with -testFilter ShopKitShowcaseTests")]
    public sealed class ShopKitShowcaseTests
    {
        private const long T0 = 1_772_452_800_000L;
        private const int W = 1080, H = 2340;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private GameState S => _svc.State;
        private ContentDb C => _svc.Content;

        [UnityTest, Timeout(600000)]
        public IEnumerator Showcase()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "shopkit_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_shopkit", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "shopkit"));
            Directory.CreateDirectory(_shots);
            Setup();
            S.Flags.Add(Features.DevUnlockAllFlag);
            Level(30);
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Diamonds, 5000) });
            _svc.Refresh(_ => { });

            // the pull sections (owner review 2026-11-29): the featured banners, the standard pool and the banner's "?" dialog
            foreach (var t in new[] { GachaType.Alien, GachaType.Blueprint, GachaType.Part })
            {
                _app.Router.Reset(new HubScreen());
                var pulls = new ShopScreen(t);
                _app.Router.Push(pulls);
                yield return Wait(0.7f);
                yield return Shot("shop_pulls_" + t.ToString().ToLowerInvariant());
                if (t != GachaType.Alien) continue;
                pulls.Root.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "PullInfo").onClick.Invoke();
                yield return Wait(0.6f);
                yield return Shot("shop_pulls_info");
                Ui.Clear(_app.ModalLayer);
                var standard = pulls.Root.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == "Mode:Standard");
                if (standard == null) continue; // the standard pool's toggle is gone (one banner per section)
                standard.onClick.Invoke();
                yield return Wait(0.6f);
                yield return Shot("shop_pulls_standard");
            }

            yield return Tab(ShopScreen.OffersTab, "shop_offers");
            yield return Scroll(0.55f, "shop_offers_2");
            yield return Tab(1, "shop_diamonds");
            yield return Tab(3, "shop_items");
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new PassesScreen());
            yield return Wait(0.6f);
            yield return Shot("passes");

            // the purchase dialog (batch 2 builds only: looked up by name so the same file runs on main)
            _app.Router.Reset(new HubScreen());
            var shop = new ShopScreen(ShopScreen.OffersTab);
            _app.Router.Push(shop);
            yield return Wait(0.6f);
            var confirm = typeof(ShopScreen).GetMethod("ConfirmOffer");
            if (confirm != null)
            {
                confirm.Invoke(shop, new object[] { C.Product("starter_worm") });
                yield return Wait(0.6f);
                yield return Shot("purchase_dialog");
            }
        }

        private IEnumerator Tab(int tab, string name)
        {
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new ShopScreen(tab));
            yield return Wait(0.7f);
            yield return Shot(name);
        }

        private IEnumerator Scroll(float to, string name)
        {
            var sr = _app.Router.Current.Root.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true).FirstOrDefault(s => s.vertical);
            if (sr == null) yield break;
            sr.verticalNormalizedPosition = 1 - to;
            yield return Wait(0.3f);
            yield return Shot(name);
        }

        private void Level(int n)
        {
            S.Counters[Requirements.MainLevelCounter] = n;
            for (int i = 1; i <= n; i++) S.Run.Levels[C.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            _svc.Refresh(_ => { });
            foreach (var id in S.Onboarding.Unlocked.Keys.ToList()) S.Onboarding.Celebrated.Add(id);
            _svc.Refresh(_ => { });
        }

        private void Setup()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("ShowcaseCamera");
            _cam = go.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.orthographic = true;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 10;
            _cam.targetTexture = _rt;
            var canvas = _app.Root.GetComponentInParent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            canvas.planeDistance = 1;
            var fitter = _app.Root.GetComponent<SafeAreaFitter>();
            if (fitter != null) fitter.enabled = false;
            Ui.Stretch(_app.Root);
            _tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        }

        private IEnumerator Shot(string name)
        {
            _app.Feedback.Tick(0.016f);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_shots, "1080_" + name + ".png"), _tex.EncodeToPNG());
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
