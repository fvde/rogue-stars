using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Modular controls V2 trial (docs/design/ui-modular-controls.md) at 1080 x 2400: <c>settings_&lt;tag&gt;</c> (the Settings
    /// screen, offline so the Developer card shows; tag from <c>ROGUESTARS_SHOT_TAG</c>, default "after"). Explicit
    /// (<c>-testFilter ModularControlsShowcaseTests</c>, needs graphics: run WITHOUT -nographics); writes to
    /// <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/modular.
    /// </summary>
    [Explicit("renders the modular controls showcase; run with -testFilter ModularControlsShowcaseTests")]
    public sealed partial class ModularControlsShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private IEnumerator Boot()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "modular_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var svc = new LocalGameService(_dir, "local_modular", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "modular"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Settings()
        {
            yield return Boot();
            string tag = Environment.GetEnvironmentVariable("ROGUESTARS_SHOT_TAG");
            Ui.Clear(_app.ModalLayer);
            _app.Open("settings");
            yield return Wait(0.6f);
            yield return Shot("settings_" + (string.IsNullOrEmpty(tag) ? "after" : tag));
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
