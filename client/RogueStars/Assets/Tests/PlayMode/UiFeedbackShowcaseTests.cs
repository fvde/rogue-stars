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
using RogueStars.Client.World;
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
    /// Daily Quests (owner, 2026-11-26) at 1080×2400: the level 1 unlock moment (Parts only, no quests moment), the screen at level 1 and 12
    /// with points only and the chest bar, the weekly and achievements tabs and the daily top chest opening (three tickets flip out).
    /// Explicit (<c>-testFilter QuestsShowcaseTests</c>, needs graphics); writes to $ROGUESTARS_SHOTS_DIR or client/RogueStars/Screenshots/quests.
    /// </summary>
    /// <summary>
    /// UI feedback 2026-12-01 at 1080×2400: the home, the shop (its banner), the passes page before and after the daily gift
    /// claim, the login calendar, a secondary screen's resource bar and stamina added (icons float up). Explicit
    /// (<c>-testFilter UiFeedbackShowcaseTests</c>, needs graphics); writes to $ROGUESTARS_SHOTS_DIR.
    /// </summary>
    [Explicit("renders the UI feedback screenshots; run with -testFilter UiFeedbackShowcaseTests")]
    public sealed class UiFeedbackShowcaseTests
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

        [UnityTest, Timeout(600000)]
        public IEnumerator Screens()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "uifb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_uifb", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "ui-feedback"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            Reach(20);
            CelebrateAll();
            S.Wallet.Add(Currencies.Diamonds, 2300);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.8f);
            yield return Shot("fb_01_home");
            foreach (var id in new[] { "shop", "passes", "quests", "worm", "city" })
            {
                if (ScreenCatalog.Find(id) == null) continue;
                _app.Open(id);
                yield return Wait(0.8f);
                yield return Shot("fb_02_" + id);
                if (id == "passes")
                {
                    var claim = _app.Router.Current.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name.StartsWith("Claim:"));
                    if (claim != null)
                    {
                        claim.onClick.Invoke();
                        for (int i = 0; i < 4; i++) { yield return Wait(0.15f); yield return Shot("fb_03_gift_claim_" + i); }
                    }
                }
                _app.Router.Reset(new HubScreen());
                yield return Wait(0.3f);
            }
            // stamina added: the icons float up off the chip
            S.Wallet.Add(Currencies.Stamina, 0);
            _app.Feedback.OnEvents(new List<GameEvent> { new GameEvent { Type = "stamina_refilled" } });
            for (int i = 0; i < 4; i++)
            {
                yield return Wait(0.2f);
                yield return Shot("fb_04_stamina_" + i);
            }
        }

        private void Reach(int level)
        {
            S.Counters[Requirements.MainLevelCounter] = level;
            _svc.Refresh(_ => { });
        }

        private void CelebrateAll()
        {
            foreach (var id in S.Onboarding.Unlocked.Keys.ToList()) S.Onboarding.Celebrated.Add(id);
        }

        // ---- capture (as CityShowcaseTests) ---------------------------------------------------------------------------------

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("CrashShotCamera");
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
            _cam.cullingMask = ~(1 << CityWorld.Layer | 1 << WorldBoard.Layer);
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
