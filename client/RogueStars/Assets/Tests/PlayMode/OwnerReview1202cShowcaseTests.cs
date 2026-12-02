using System;
using System.Collections;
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
    /// Owner review 2026-12-02 (c): Passes (monthly), the hero event's packs / pass / tasks, an alien sheet (traits). Explicit (<c>-testFilter OwnerReview1202cShowcaseTests</c>).
    /// </summary>
    [Explicit("renders the owner review (b) screenshots; run with -testFilter OwnerReview1202cShowcaseTests")]
    public sealed class OwnerReview1202cShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir;
        private string _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        [UnityTest, Timeout(900000)]
        public IEnumerator Review()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "review1202c_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_review_c", "Wiggles", clock, 11) { AdsDisabled = true };
            _app.Start(_svc);
            _app.Session.ProductSet = StoreCatalog.SetInitial;
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "review1202c"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            _svc.DevJump(30, "Active", 7);
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            _svc.DevGrant(new[] { Reward.Cur(Currencies.ArenaMedals, 900), Reward.Cur(Currencies.HeroTickets, 10) });
            _svc.Refresh(_ => { });

            _app.Router.Reset(new PassesScreen());
            yield return Wait(0.6f);
            yield return Shot("c01_passes");

            var ev = new SummonEventScreen(SummonEventType.Hero);
            _app.Router.Reset(ev);
            yield return Wait(0.4f);
            foreach (var page in new[] { SummonEventScreen.PacksPage, SummonEventScreen.PassPage, SummonEventScreen.TasksPage })
            {
                ev.Select(page);
                yield return Wait(0.4f);
                yield return Shot("c02_event_" + page);
            }
            var aliens = new AliensScreen();
            _app.Router.Reset(aliens);
            yield return Wait(0.6f);
            foreach (var id in _svc.State.Aliens.Owned.Keys) { aliens.ShowAlien(id); break; }
            yield return Wait(0.5f);
            yield return Shot("c03_alien_sheet");
            Ui.Clear(_app.ModalLayer);

            _app.Router.Reset(ShopScreen.Of(ShopRail.Offers));
            yield return Wait(0.6f);
            yield return Shot("c04_offers");

            _app.Open("quests");
            yield return Wait(0.5f);
            foreach (var b in _app.Root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "SideTab:3") { b.onClick.Invoke(); break; }
            yield return Wait(0.5f);
            yield return Shot("c05_login");

            // the nav's tab switch, frame by frame (owner 2026-12-02: "a jarring flash … then they snap")
            _app.OpenTab(null);
            yield return Wait(1.0f);
            yield return Shot("c06_nav_before");
            UnityEngine.UI.Button tab = null;
            foreach (var b in _app.Root.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if (b.name == "Tab:shop") { tab = b; break; }
            Assert.That(tab, Is.Not.Null, "the Shop tab");
            tab.onClick.Invoke();
            for (int f = 0; f < 14; f++) { yield return null; Canvas.ForceUpdateCanvases(); Frame("c07_nav_f" + f.ToString("00")); }
        }

        private void Frame(string name)
        {
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_shots, name + ".png"), _tex.EncodeToPNG());
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("SummonCamera");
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
            _app.Feedback.Tick(60); // toasts of the setup commands are gone
            yield return Wait(0.3f);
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
            SummonEventScreen.SkipAnimation = false;
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
