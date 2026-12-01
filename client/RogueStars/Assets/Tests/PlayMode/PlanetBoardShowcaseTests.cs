using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Experiment (exp/planet-board): the run board wrapped onto a planet. A flat still for comparison, then frames while the
    /// worm walks a few rolls and while the view is panned (the planet turns with the camera). Writes frame_NNN.png to
    /// $ROGUESTARS_SHOTS_DIR; run with -testFilter PlanetBoardShowcaseTests (needs graphics).
    /// </summary>
    [Explicit("renders the planet board frames; run with -testFilter PlanetBoardShowcaseTests")]
    public sealed class PlanetBoardShowcaseTests
    {
        private const int W = 540, H = 1200;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;
        private int _frame;

        [UnityTest, Timeout(600000)]
        public IEnumerator PlanetBoard()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "planet_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_planet", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            _shots = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR") ?? Path.Combine(_dir, "shots");
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            var level = _svc.Content.MainLevel(1);
            Assert.That(_svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }).Ok, Is.True);

            // the flat board for comparison
            RunScreen.Planet = false;
            _app.Router.Push(new RunScreen());
            yield return Wait(1.2f);
            yield return Shot("flat");
            _app.Router.Pop();
            yield return Wait(0.2f);

            RunScreen.Planet = true;
            _app.Router.Push(new RunScreen());
            var screen = (RunScreen)_app.Router.Current;
            yield return Wait(1.2f);
            yield return Shot("planet");
            for (int i = 0; i < 6; i++) yield return Frame();

            // gestures (owner, 2026-12-01): a drag moves the camera around the planet at its fixed angle (the point under the
            // finger follows it), a pinch moves it closer / further
            var hs = screen.HolderSize;
            var mid = hs / 2;
            foreach (var step in new[] { new Vector2(-25, 0), new Vector2(25, 0), new Vector2(25, 0), new Vector2(-25, 0), new Vector2(0, 25), new Vector2(0, -25), new Vector2(0, -25), new Vector2(0, 25) })
            {
                for (int i = 0; i < 12; i++) { screen.MoveView(mid, mid + step, 1); yield return Frame(); }
                Debug.Log("[Planet] drag " + step + " cam " + screen.CameraCentre);
            }
            for (int i = 0; i < 14; i++) { screen.MoveView(mid, mid, 1.04f); yield return Frame(); }
            Debug.Log("[Planet] pinch in: distance " + screen.World.GlobeDistance);
            for (int i = 0; i < 28; i++) { screen.MoveView(mid, mid, 1 / 1.04f); yield return Frame(); }
            Debug.Log("[Planet] pinch out: distance " + screen.World.GlobeDistance);
            for (int i = 0; i < 14; i++) { screen.MoveView(mid, mid, 1.04f); yield return Frame(); }

            // the worm walks: the planet turns under it
            for (int roll = 0; roll < 4; roll++)
            {
                var run = _svc.State.Run.Active;
                if (run == null || run.Phase != RunPhase.AwaitRoll) break;
                _app.Session.Run(new RunRoll());
                float end = Time.realtimeSinceStartup + 3.2f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return Frame();
                    if (_app.Router.Current is BattlePlaybackScreen b) { b.PlayAll(); b.Continue(); }
                    Ui.Clear(_app.ModalLayer);
                }
                while (!(_app.Router.Current is RunScreen)) { if (_app.Router.Current is BattlePlaybackScreen b) { b.PlayAll(); b.Continue(); } else _app.Router.Pop(); yield return null; }
                screen = (RunScreen)_app.Router.Current;
            }

            // a pan sideways and back: the camera moves, the planet turns
            var holder = new Vector2(540, 1200);

            Debug.Log("[Planet] frames " + _frame);
        }

        private IEnumerator Frame()
        {
            yield return Shot("frame_" + (_frame++).ToString("000"));
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("PlanetCamera");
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
            RunScreen.Planet = true;
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
