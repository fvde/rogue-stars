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
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The pull chamber (owner's sketch 05, 2026-12-01) at 1080×2400: a real 10× alien pull, its best item set to
    /// $ROGUESTARS_PULL_BEST (0 Common … 4 Mythic, default 4), every 1/12 s of the reveal as frame_NNN.png (Time.captureFramerate
    /// keeps the clock steady), then the end state and an item's tooltip. Explicit (<c>-testFilter PullChamberShowcaseTests</c>,
    /// needs graphics); writes to $ROGUESTARS_SHOTS_DIR.
    /// </summary>
    [Explicit("renders the pull chamber; run with -testFilter PullChamberShowcaseTests")]
    public sealed class PullChamberShowcaseTests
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
        public IEnumerator Chamber()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "chamber_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_chamber", "Wiggles", new ManualClock(T0), 7) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "chamber"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Diamonds, 20_000), Reward.Cur(Currencies.AlienTokens, 40) });
            _svc.Refresh(_ => { });
            var shop = new ShopScreen(GachaType.Alien);
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(shop);
            yield return Wait(0.4f);
            Ui.Clear(_app.ModalLayer);

            int count = int.TryParse(Environment.GetEnvironmentVariable("ROGUESTARS_PULL_COUNT"), out int pc) ? pc : 10;
            var r = _svc.ExecuteNow(new GachaPull { PullType = GachaType.Alien, Count = count, Payment = GachaPayment.Tokens });
            Assert.That(r.Ok, Is.True, r.Error);
            var result = (GachaPullResult)r.Payload;
            // the showcase picks how far the portal escalates: the best item gets that rarity, none above it
            var best = (Rarity)(int.TryParse(Environment.GetEnvironmentVariable("ROGUESTARS_PULL_BEST"), out int b) ? b : 4);
            foreach (var it in result.Items) if (it.Tier > best) it.Tier = best;
            result.Items[result.Items.Count / 2].Tier = best;

            Time.captureFramerate = 24; // two frames per shot: every shot is 1/12 s of reveal time
            var modal = shop.Reveal(result, GachaType.Alien, null);
            var player = modal.Root.GetComponent<PullRevealPlayer>();
            int n = 0;
            while (!player.Finished && n < 400) { yield return Shot("frame_" + n.ToString("000")); n++; }
            for (int i = 0; i < 18; i++) { yield return Shot("frame_" + n.ToString("000")); n++; }
            Time.captureFramerate = 0;
            Assert.That(player.Finished, Is.True);
            yield return Shot("chamber_end");
            player.ShowTip(result.Items.Count / 2);
            yield return Shot("chamber_tooltip");
        }

        // ---- capture (as StoryShowcaseTests) --------------------------------------------------------------------------------

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("ChamberShotCamera");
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
            Time.captureFramerate = 0;
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
