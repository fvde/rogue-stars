using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The loading screen over the app (docs/design/loading.md): early, nearly loaded with another tip, and halfway through the
    /// fade into the home; a 1080×1920 and a 1080×2400 frame. Explicit (<c>-testFilter LoadingShowcaseTests</c>); writes to
    /// $ROGUESTARS_SHOTS_DIR. Needs a graphics device: run WITHOUT -nographics.
    /// </summary>
    [Explicit("renders the loading screen screenshots; run with -testFilter LoadingShowcaseTests")]
    public sealed class LoadingShowcaseTests
    {
        private const long T0 = 1_772_452_800_000L;
        private int W = 1080, H = 2400;
        private ClientApp _app;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;
        private LoadingScreen _ls;

        [UnityTest, Timeout(300000)]
        public IEnumerator Showcase()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "loading_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var svc = new LocalGameService(_dir, "local_loading", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "loading"));
            Directory.CreateDirectory(_shots);

            foreach (var size in new[] { (1080, 2400), (1080, 1920) })
            {
                W = size.Item1; H = size.Item2;
                SetupCapture();
                _ls = LoadingScreen.ShowOverlay(); // the bootstrap skips it in batchmode: shown here by hand
                _ls.ManualTick = true;
                var lc = _ls.GetComponentInParent<Canvas>();
                lc.renderMode = RenderMode.ScreenSpaceCamera; lc.worldCamera = _cam; lc.planeDistance = 0.5f; lc.sortingOrder = LoadingScreen.SortingOrder;
                bool connected = false;
                _ls.ReadyWhen = () => connected;
                _ls.ShowTip(0);
                for (int i = 0; i < 8; i++) _ls.Tick(0.05f);
                _ls.ShowTip(0);
                string tag = W + "x" + H;
                yield return Shot("loading_early_" + tag);

                _app.Start(svc); // the home builds under the overlay
                for (int i = 0; i < 60; i++) _ls.Tick(0.1f); // 6 s of waiting: the bar creeps toward 90%
                _ls.ShowTip(1);
                yield return Shot("loading_late_" + tag);

                connected = true;
                while (!_ls.IsDismissing) _ls.Tick(0.05f);
                _ls.Tick(LoadingScreen.FadeSeconds / 2);
                yield return Shot("loading_fade_" + tag);
                while (!_ls.IsDone) _ls.Tick(0.05f);
                yield return null;
                Assert.That(LoadingScreen.Current, Is.Null);
                yield return Shot("loading_after_" + tag);
                TearDownCapture();
            }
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

        private void TearDownCapture()
        {
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            if (_tex != null) UnityEngine.Object.Destroy(_tex);
            _cam = null; _rt = null; _tex = null;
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

        [TearDown]
        public void TearDown()
        {
            if (LoadingScreen.Current != null) UnityEngine.Object.Destroy(LoadingScreen.Current.GetComponentInParent<Canvas>().gameObject);
            TearDownCapture();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
