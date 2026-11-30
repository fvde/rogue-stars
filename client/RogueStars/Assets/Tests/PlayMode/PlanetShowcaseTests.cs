using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>The home planet (2026-11-30): planet stages, skies, a landing ship, a comet, invasion portals with fighters. Explicit; writes to $ROGUESTARS_SHOTS_DIR.</summary>
    [Explicit("renders the bolt / ore import screenshots; run with -testFilter PlanetShowcaseTests")]
    public sealed class PlanetShowcaseTests
    {
        private const int W = 1080, H = 2340;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        [UnityTest, Timeout(900000)]
        public IEnumerator Showcase()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "planet_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_planet", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "planet"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            var c = _svc.Content;
            var s = _svc.State;
            _svc.DevGrantStarterKit();
            s.Counters[Requirements.MainLevelCounter] = 40;
            s.Flags.Add(Features.DevUnlockAllFlag);
            foreach (var f in c.FeatureDefs.Keys) s.Onboarding.Celebrated.Add(f);
            // a City of 30 building levels: planet stage 6
            string[] bps = { "bp_biomass_farm", "bp_gear_works", "bp_fuel_refinery", "bp_gene_lab", "bp_diamond_mine", "bp_command_spire" };
            for (int i = 0; i < bps.Length; i++) s.City.Buildings.Add(new CityBuilding { Uid = bps[i] + "#9" + i, BlueprintId = bps[i], X = 40 + i * 4, Y = 40, Placed = true, Level = 5 });
            Assert.That(HubScreen.PlanetStage(s), Is.EqualTo(6));
            _svc.Refresh(_ => { });

            foreach (var sky in new[] { ArtCatalog.SkyDay, ArtCatalog.SkyNight, ArtCatalog.SkyInvasion })
            {
                HubScreen.SkyOverride = sky;
                _app.Router.Reset(new HubScreen());
                yield return Wait(0.8f);
                Ui.Clear(_app.ModalLayer);
                var life = _app.Router.Current.Root.GetComponentInChildren<HubSpaceLife>(true);
                Assert.That(life, Is.Not.Null);
                life.SpawnLander();
                life.SpawnComet();
                if (sky == ArtCatalog.SkyInvasion) { yield return Wait(0.2f); Assert.That(life.Portals, Is.GreaterThan(0)); life.SpawnInvader(); life.SpawnInvader(); }
                yield return Wait(1.6f);
                yield return Shot("planet_" + sky + "_flying");
                yield return Wait(5.5f);
                yield return Shot("planet_" + sky + "_landed");
            }
            HubScreen.SkyOverride = null;
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("BoltCamera");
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
