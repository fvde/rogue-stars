using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Owner UI feedback 2026-11-28: the bottom nav before (the board's spaced tiles, the old icon placement) and after (the
    /// touching tiles, icons centred by their solid art) with each tab active (Shop, Worm, Planet, City, Arena; mid-game, all
    /// unlocked), the touching bar with locked tabs (early player), and the three next-feature banner options (A pill, B band,
    /// C tile) on the early player's home with its real levels to go, 1 and 5, at 1080×2400 and 720×1600, plus a crop of
    /// each banner ("…_crop"). Explicit (<c>-testFilter NavBannerShowcaseTests</c>); writes to $ROGUESTARS_SHOTS_DIR or
    /// client/RogueStars/Screenshots/navbanner. Needs a graphics device: batchmode WITHOUT -nographics.
    /// </summary>
    [Explicit("renders nav / banner screenshots; run with -testFilter NavBannerShowcaseTests")]
    public sealed class NavBannerShowcaseTests
    {
        private const long T0 = 1_772_452_800_000L;
        private static readonly (int w, int h)[] Sizes = { (1080, 2400), (720, 1600) };
        private ClientApp _app;
        private LocalGameService _svc;
        private ManualClock _clock;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;
        private int _w, _h;

        private GameState S => _svc.State;

        [UnityTest, Timeout(900000)]
        public IEnumerator NavAndBanner()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "navbanner_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_navbanner", "Wiggles", _clock, 11);
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "navbanner"));
            Directory.CreateDirectory(_shots);
            HubScreen.SkyOverride = ArtCatalog.SkyDay;
            yield return Wait(0.3f);

            // ---- the early player (level 1 cleared, level 2 next, Parts unlocked, City / Arena locked) ----
            var level1 = _svc.Content.MainLevel(1);
            for (int attempt = 0; attempt < 3 && S.Counter(Requirements.MainLevelCounter) < 1; attempt++)
            {
                _svc.ExecuteNow(new RunStart { PortalId = level1.PortalId, LevelId = level1.Id, Mode = RunMode.Normal });
                for (int i = 0; i < 500 && S.Run.Active != null; i++) _svc.ExecuteNow(new RunAutoStep { Farming = true, FarmShops = true });
            }
            foreach (var id in OnboardingSystem.PendingCelebrations(S, _svc.Content).ToArray()) _svc.ExecuteNow(new FeatureCelebrate { FeatureId = id });
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Ore, 600) });
            _svc.Refresh(_ => { });
            var next = Features.Next(S, _svc.Content, _clock.NowMs);
            Debug.Log("[navbanner] next unlock " + (next != null ? next.Name + " at level " + next.Level + ", " + next.LevelsToGo + " to go" : "none"));

            // the touching bar with locked tabs (Planet active)
            foreach (var size in Sizes)
            {
                SetupCapture(size.w, size.h);
                OpenHub(true);
                yield return Wait(0.4f);
                yield return Shot("nav_touching_bar_early");
            }

            // the three banner options with the real levels to go, 1 and 5
            foreach (KitV2.UnlockBanner style in Enum.GetValues(typeof(KitV2.UnlockBanner)))
            {
                string letter = style == KitV2.UnlockBanner.Pill ? "A" : style == KitV2.UnlockBanner.Band ? "B" : "C";
                HubScreen.TeaserStyleOverride = style;
                foreach (long? left in new long?[] { null, 1, 5 })
                {
                    HubScreen.TeaserLevelsOverride = left;
                    foreach (var size in Sizes)
                    {
                        SetupCapture(size.w, size.h);
                        var hub = OpenHub(true);
                        yield return Wait(0.4f);
                        string name = "banner_" + letter + "_" + style.ToString().ToLowerInvariant() + "_" + (left.HasValue ? left + "left" : "early");
                        yield return Shot(name, hub.Root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "Teaser"));
                    }
                }
            }
            HubScreen.TeaserStyleOverride = null;
            HubScreen.TeaserLevelsOverride = null;

            // ---- mid-game, everything unlocked: each tab active, before (spaced, old icon placement) and after (touching) ----
            S.Counters[Requirements.MainLevelCounter] = 54;
            S.Run.MainArchive = new ProgressArchive { Full = 54 };
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            foreach (var id in OnboardingSystem.PendingCelebrations(S, _svc.Content).ToArray()) _svc.ExecuteNow(new FeatureCelebrate { FeatureId = id });
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Ore, 15_200), Reward.Cur(Currencies.Diamonds, 640) });
            _svc.Refresh(_ => { });
            foreach (var tab in new[] { "shop", "worm", "planet", "city", "aliens" })
                foreach (bool after in new[] { false, true })
                {
                    KitV2.NavStyleOverride = after ? KitV2.NavLayout.Touching : KitV2.NavLayout.Spaced;
                    KitV2.NavCentreSolidArt = after;
                    foreach (var size in after ? Sizes : new[] { Sizes[0] })
                    {
                        SetupCapture(size.w, size.h);
                        if (tab == "planet") OpenHub(false);
                        else
                        {
                            Ui.Clear(_app.ModalLayer);
                            _app.Router.Reset(new HubScreen());
                            _app.OpenTab(tab);
                        }
                        yield return Wait(0.5f);
                        Ui.Clear(_app.ModalLayer); // a first-visit explainer would cover the nav
                        yield return Shot("nav_" + tab + (after ? "_after" : "_before"));
                    }
                }
            KitV2.NavStyleOverride = null;
            KitV2.NavCentreSolidArt = true;
        }

        private HubScreen OpenHub(bool expandGuide)
        {
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            _app.Bar.Rebuild();
            var hub = (HubScreen)_app.Router.Current;
            if (expandGuide) { hub.GuideExpanded = true; hub.Rebuild(); }
            return hub;
        }

        private void SetupCapture(int w, int h)
        {
            if (_rt != null) _rt.Release();
            _w = w; _h = h;
            _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            if (_cam == null)
            {
                var go = new GameObject("NavBannerCamera");
                _cam = go.AddComponent<Camera>();
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = Color.black;
                _cam.orthographic = true;
                _cam.nearClipPlane = 0.1f;
                _cam.farClipPlane = 10;
            }
            _cam.targetTexture = _rt;
            var canvas = _app.Root.GetComponentInParent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            canvas.planeDistance = 1;
            var fitter = _app.Root.GetComponent<SafeAreaFitter>();
            if (fitter != null) fitter.enabled = false;
            Ui.Stretch(_app.Root);
            _tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        }

        /// <summary>The screen; with <paramref name="crop"/> also that rect (24 px around it) as "…_crop".</summary>
        private IEnumerator Shot(string name, RectTransform crop = null)
        {
            yield return null;
            yield return null;
            yield return Wait(0.25f);
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, _w, _h), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
            string suffix = "_" + _w + "x" + _h;
            File.WriteAllBytes(Path.Combine(_shots, name + suffix + ".png"), _tex.EncodeToPNG());
            if (crop == null) yield break;
            var c = new Vector3[4];
            crop.GetWorldCorners(c);
            Vector2 a = _cam.WorldToScreenPoint(c[0]), b = _cam.WorldToScreenPoint(c[2]);
            int pad = 24;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x, b.x)) - pad, 0, _w - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y, b.y)) - pad, 0, _h - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x, b.x)) + pad, x0 + 1, _w), y1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y, b.y)) + pad, y0 + 1, _h);
            var part = new Texture2D(x1 - x0, y1 - y0, TextureFormat.RGB24, false);
            part.SetPixels(_tex.GetPixels(x0, y0, x1 - x0, y1 - y0));
            part.Apply();
            File.WriteAllBytes(Path.Combine(_shots, name + suffix + "_crop.png"), part.EncodeToPNG());
            UnityEngine.Object.Destroy(part);
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            KitV2.NavStyleOverride = null;
            KitV2.NavCentreSolidArt = true;
            HubScreen.TeaserStyleOverride = null;
            HubScreen.TeaserLevelsOverride = null;
            HubScreen.SkyOverride = null;
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
