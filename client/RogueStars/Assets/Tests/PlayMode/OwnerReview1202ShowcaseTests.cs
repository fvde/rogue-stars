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
    /// Owner review 2026-12-02: the summon event's rail pages (hero and mount), the Aliens screen in one pane, an alien's sheet
    /// (current / next star, copies), the icon squad picker and the Launch Pod's card. Explicit
    /// (<c>-testFilter OwnerReview1202ShowcaseTests</c>); needs a graphics device (no -nographics).
    /// </summary>
    [Explicit("renders the owner review screenshots; run with -testFilter OwnerReview1202ShowcaseTests")]
    public sealed class OwnerReview1202ShowcaseTests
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

        [UnityTest, Timeout(600000)]
        public IEnumerator Review()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "review1202_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_review", "Wiggles", clock, 11) { AdsDisabled = true };
            _app.Start(_svc);
            _app.Session.ProductSet = StoreCatalog.SetInitial;
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "review1202"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);

            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            _svc.DevGrant(new[]
            {
                Reward.Cur(Currencies.HeroTickets, 24), Reward.Cur(Currencies.MountTickets, 14), Reward.Cur(Currencies.Diamonds, 2000),
                Reward.Cur(Currencies.HeroSigils, 640), Reward.Cur(Currencies.MountBolts, 380),
                new Reward(RewardKinds.Alien, "alien_blorp", 3), new Reward(RewardKinds.Alien, "alien_swarmheart", 1), new Reward(RewardKinds.Alien, "alien_nebulisk", 2),
                new Reward(RewardKinds.Alien, "alien_frostmite", 1), new Reward(RewardKinds.Alien, "alien_emberkit", 1), new Reward(RewardKinds.Alien, "alien_glimmerfly", 1),
                new Reward(RewardKinds.Blueprint, ContentDb.LaunchPodId, 2),
            });
            _svc.Refresh(_ => { });

            _app.Router.Reset(new HubScreen());
            yield return Wait(0.4f);
            yield return Shot("r01_home");
            foreach (var type in new[] { SummonEventType.Mount, SummonEventType.Hero })
            {
                var ev = new SummonEventScreen(type);
                _app.Router.Push(ev);
                yield return Wait(0.5f);
                string t = type.ToString().ToLowerInvariant();
                yield return Shot("r02_" + t + "_summon");
                foreach (var page in new[] { SummonEventScreen.ExchangePage, SummonEventScreen.PacksPage, SummonEventScreen.PassPage, SummonEventScreen.TasksPage })
                {
                    ev.Select(page);
                    yield return Wait(0.4f);
                    yield return Shot("r03_" + t + "_" + page);
                }
                _app.Router.Reset(new HubScreen());
                yield return Wait(0.2f);
            }

            var aliens = new AliensScreen();
            _app.Router.Reset(aliens);
            yield return Wait(0.5f);
            yield return Shot("r04_aliens");
            aliens.ShowAlien("alien_swarmheart");
            yield return Wait(0.5f);
            yield return Shot("r05_alien_sheet");
            aliens.ShowAlien("alien_blorp");
            yield return Wait(0.5f);
            yield return Shot("r05_alien_sheet_blorp");
            Ui.Clear(_app.ModalLayer);
            SquadPicker.Show(_app.ModalLayer, _svc.State, _svc.Content, _ => { }); // the picker as the seats open it
            yield return Wait(0.4f);
            yield return Shot("r06_squad_picker");
            Ui.Clear(_app.ModalLayer);

            // a day-30 player's City: the Launch Pod's card (stars, copies, squad seats, the upgrade rows)
            _svc.DevJump(30, "Active", 7);
            _svc.Refresh(_ => { });
            var city = new CityScreen();
            _app.Router.Reset(city);
            yield return Wait(0.6f);
            var pod = RogueStars.Rules.Systems.CitySystem.LaunchPod(_svc.State);
            if (pod != null)
            {
                city.Select(pod.Uid);
                yield return Wait(0.6f);
                yield return Shot("r07_launch_pod");
            }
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
