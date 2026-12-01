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
    /// The crash story (owner, 2026-12-01) at 1080×2400: each scene at its start, middle and end (frame-exact: the showcase
    /// steps the story), then the ended state with the replay button. With ROGUESTARS_STORY_FRAMES=1 also every 1/12 s of
    /// the whole story for a GIF. Explicit (<c>-testFilter StoryShowcaseTests</c>, needs graphics); writes to $ROGUESTARS_SHOTS_DIR.
    /// </summary>
    [Explicit("renders the story screenshots; run with -testFilter StoryShowcaseTests")]
    public sealed class StoryShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        [UnityTest, Timeout(900000)]
        public IEnumerator Story()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "story_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_story", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "story"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            string which = Environment.GetEnvironmentVariable("ROGUESTARS_STORY");
            bool parts = which == "parts" || which == "biomass";
            _app.Router.Push(which == "parts" ? new StoryScreen(StoryKind.Parts) : which == "biomass" ? new StoryScreen(StoryKind.Biomass) : which == "aliens" ? new StoryScreen(StoryKind.Aliens) : which == "city" ? new StoryScreen(StoryKind.City) : new StoryScreen());
            var s = (StoryScreen)_app.Router.Current;
            s.Paused = true;
            yield return null;
            yield return null;
            Assert.That(s.Scene, Is.EqualTo(0));
            bool frames = Environment.GetEnvironmentVariable("ROGUESTARS_STORY_FRAMES") == "1";
            if (int.TryParse(Environment.GetEnvironmentVariable("ROGUESTARS_STORY_FROM"), out int from)) { s.JumpTo(from); yield return null; }
            if (frames)
            {
                int n = 0;
                while (!s.Ended && n < 400) { yield return Shot("frame_" + n.ToString("000")); s.Step(1f / 12); n++; }
                for (int i = 0; i < (parts ? 30 : 12); i++) { yield return Shot("frame_" + n.ToString("000")); s.Step(1f / 12); n++; }
                yield break;
            }
            for (int scene = 0; scene < s.Scenes; scene++)
            {
                float d = s.SceneDurations[scene];
                float done = 0;
                foreach (float at in new[] { 0.35f, d * 0.55f, d - 0.15f })
                {
                    s.Step(at - done); done = at;
                    yield return Shot("story_" + (scene + 1) + "_" + ((int)(at * 10)).ToString("00"));
                }
                s.Step(d - done + 0.01f);
            }
            for (int i = 0; i < 10 && !s.Ended; i++) s.Step(0.5f);
            s.Step(0.3f);
            yield return Shot("story_end_a");
            s.Step(1.2f);
            yield return Shot("story_end_replay");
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
