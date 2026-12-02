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
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The nav switch probe (owner playtest 2026-12-02: "some kind of flash when swapping between main menu items"): taps every
    /// bottom-nav tab of a day-30 player and captures the first frames after each tap. Explicit, needs graphics.
    /// </summary>
    [Explicit("captures the frames after nav taps; run with -testFilter NavSwitchProbeTests")]
    public sealed class NavSwitchProbeTests
    {
        private const int W = 540, H = 1200;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;
        private GameState S => _svc.State;
        private ContentDb C => _svc.Content;

        [UnityTest, Timeout(900000)]
        public IEnumerator Switch()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "navprobe_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_nav", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            _shots = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR") ?? Path.Combine(_dir, "shots");
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);
            _svc.DevJump(30, "Active", 7);
            _svc.Refresh(_ => { });
            foreach (var id in S.Onboarding.Unlocked.Keys.ToList()) S.Onboarding.Celebrated.Add(id);
            _app.Router.Reset(new HubScreen());
            yield return Wait(1.0f);
            Ui.Clear(_app.ModalLayer);
            foreach (var tab in new[] { "shop", "worm", "planet", "city", "aliens", "planet", "shop", "city" })
            {
                var rt = _app.Root.root.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => r.name == "Tab:" + tab);
                if (rt == null) { Debug.Log("[NavProbe] no tab " + tab); continue; }
                UnityEngine.EventSystems.ExecuteEvents.Execute(rt.gameObject, new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current), UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                var b2 = rt.GetComponentInParent<Button>(); if (b2 != null && b2.transform == rt) { }
                for (int f = 0; f < 6; f++) yield return Shot("nav_" + tab + "_" + (_step) + "_f" + f);
                _step++;
                yield return Wait(0.8f);
                Ui.Clear(_app.ModalLayer);
            }
        }

        private int _step;

        private IEnumerator OpenScreen(string id)
        {
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.2f);
            _app.Open(id);
            yield return Wait(0.9f);
            Ui.Clear(_app.ModalLayer); // no unlock moment or tip over the screen
            yield return Wait(0.1f);
        }

        private IEnumerator Tab(string label)
        {
            ClickText(_app.Root, label);
            yield return Wait(0.7f);
        }

        private static bool ClickText(Transform root, string text)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.GetComponentInChildren<TMP_Text>()?.text == text) { b.onClick.Invoke(); return true; }
            return false;
        }

        private static bool ClickFirst(Transform root, string prefix)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.name.StartsWith(prefix) && b.interactable) { b.onClick.Invoke(); return true; }
            return false;
        }

        private static void Scroll(Transform root, float pos)
        {
            var sr = root.GetComponentsInChildren<ScrollRect>(false).OrderByDescending(s => s.content != null ? s.content.rect.height : 0).FirstOrDefault();
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = pos; }
        }

        /// <summary>Scrolls <paramref name="sr"/> so <paramref name="target"/>'s top sits near the view's top.</summary>
        private static void ScrollTo(ScrollRect sr, RectTransform target)
        {
            var content = sr.content;
            float contentH = content.rect.height, viewH = sr.viewport != null ? sr.viewport.rect.height : ((RectTransform)sr.transform).rect.height;
            if (contentH <= viewH) return;
            var local = content.InverseTransformPoint(target.TransformPoint(new Vector3(0, target.rect.yMax, 0)));
            float fromTop = -local.y - 40;
            sr.verticalNormalizedPosition = Mathf.Clamp01(1 - fromTop / (contentH - viewH));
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
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }

    }
}
