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
    /// Owner review 2026-12-02 (c): Passes (monthly), the hero event's packs / pass / tasks, an alien sheet (traits). Explicit (<c>-testFilter BonusMythicShowcaseTests</c>).
    /// </summary>
    [Explicit("renders the owner review (b) screenshots; run with -testFilter BonusMythicShowcaseTests")]
    public sealed class BonusMythicShowcaseTests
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
            _dir = Path.Combine(Application.temporaryCachePath, "bonusmythics_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_bonus", "Wiggles", clock, 11) { AdsDisabled = true };
            _app.Start(_svc);
            _app.Session.ProductSet = StoreCatalog.SetInitial;
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "bonusmythics"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            _svc.DevJump(30, "Active", 7);
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            _svc.DevGrant(new[] { Reward.Cur(Currencies.ArenaMedals, 900), Reward.Cur(Currencies.HeroTickets, 10) });
            _svc.Refresh(_ => { });

            foreach (var id in new[] { "alien_voxorr", "alien_mercurix", "alien_oculith", "alien_paradox", "alien_ambercrypt", "alien_mobius" })
                _svc.DevGrant(new[] { new Reward(RewardKinds.Alien, id, 1) });
            _svc.Refresh(_ => { });
            _app.Router.Reset(ShopScreen.Of(ShopRail.Offers));
            yield return Wait(0.8f);
            foreach (var sr in _app.Root.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true)) if (sr.vertical) { sr.verticalNormalizedPosition = 0.15f; break; }
            yield return Wait(0.3f);
            yield return Shot("m00_offers");
            _app.Router.Reset(ShopScreen.Of(ShopRail.Portal));
            yield return Wait(0.8f);
            yield return Shot("m01_portal");
            var aliens = new AliensScreen();
            _app.Router.Reset(aliens);
            yield return Wait(0.6f);
            yield return Shot("m02_aliens");
            foreach (var id in new[] { "alien_oculith", "alien_mobius" })
            {
                aliens.ShowAlien(id);
                yield return Wait(0.5f);
                yield return Shot("m03_" + id);
                Ui.Clear(_app.ModalLayer);
                yield return Wait(0.2f);
            }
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
