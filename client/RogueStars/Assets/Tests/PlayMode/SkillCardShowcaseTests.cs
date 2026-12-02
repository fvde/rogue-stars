using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The run's skill card in every tier (owner playtest 2026-12-02: the icon sat high, the title rode over the frame's top
    /// border). Writes cards.png to $ROGUESTARS_SHOTS_DIR; run with -testFilter SkillCardShowcaseTests (needs graphics).
    /// </summary>
    [Explicit("renders the skill cards; run with -testFilter SkillCardShowcaseTests")]
    public sealed class SkillCardShowcaseTests
    {
        private const int W = 540, H = 1200;
        private ClientApp _app;
        private string _dir;
        private Camera _cam;
        private RenderTexture _rt;

        [UnityTest, Timeout(300000)]
        public IEnumerator Cards()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "cards_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var svc = new LocalGameService(_dir, "local_cards", "Wiggles", new ManualClock(1_772_452_800_000L), 11) { AdsDisabled = true };
            _app.Start(svc);
            string shots = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR") ?? Path.Combine(_dir, "shots");
            Directory.CreateDirectory(shots);
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            _cam = new GameObject("CardCamera").AddComponent<Camera>();
            _cam.targetTexture = _rt; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = Color.black; _cam.orthographic = true;
            var canvas = _app.Root.GetComponentInParent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _cam; canvas.planeDistance = 1;
            _cam.nearClipPlane = 0.1f; _cam.farClipPlane = 10;
            var fitter = _app.Root.GetComponent<SafeAreaFitter>(); if (fitter != null) fitter.enabled = false;
            Ui.Stretch(_app.Root);
            yield return null;

            var root = SliceCards.Overlay(_app.ModalLayer, "Cards", out _, 0.9f);
            Canvas.ForceUpdateCanvases();
            var frame = RunScenes.Frame(root, out float s);
            var skills = svc.Content.Skills.Values.Where(k => ArtCatalog.SkillIcon(k.Id) != null).Take(5).ToList();
            string[] tiers = { "Common", "Rare", "Epic", "Legendary", "Mythic" };
            for (int i = 0; i < tiers.Length && i < skills.Count; i++)
            {
                var k = skills[i];
                var spec = new SkillCardSpec { Id = k.Id, Tier = tiers[i], TierColor = Color.white, Family = k.Family, IconArt = ArtCatalog.SkillIcon(k.Id), Title = k.Name, Body = "+15% HP." };
                SliceCards.Card(frame, s, 330 + i * 330, spec, () => { }, () => { });
            }
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            _cam.Render();
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var prev = RenderTexture.active; RenderTexture.active = _rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(shots, "cards.png"), tex.EncodeToPNG());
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
