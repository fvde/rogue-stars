using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Owner review 2026-12-02 (c): Passes (monthly), the hero event's packs / pass / tasks, an alien sheet (traits). Explicit (<c>-testFilter BossStartProbeTests</c>).
    /// </summary>
    [Explicit("measures the boss fight start; run with -testFilter BossStartProbeTests")]
    public sealed class BossStartProbeTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir;
        private string _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        [UnityTest, Timeout(900000)]
        public IEnumerator Probe()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "bossprobe_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            var clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_boss_probe", "Wiggles", clock, 11) { AdsDisabled = true };
            _app.Start(_svc);
            _shots = Path.Combine(_dir, "shots"); Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            _svc.DevJump(10, "Active", 3);
            _svc.Refresh(_ => { });
            var level = _svc.Content.MainLevel(2);
            CommandResult started = null;
            _app.Session.Run(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }, r => started = r);
            Debug.Log("[BossProbe] start " + started?.Ok + " " + started?.Error);
            for (int i = 0; i < 600; i++)
            {
                var run = _svc.State.Run.Active;
                if (run == null) break;
                if (run.Phase == RunPhase.Encounter && run.EncounterKind == "boss") break;
                _app.Session.Run(new RunAutoStep { Farming = true, FarmShops = true });
            }
            var a = _svc.State.Run.Active;
            Debug.Log("[BossProbe] at " + a?.Phase + " " + a?.EncounterKind);
            if (a == null || a.EncounterKind != "boss") yield break;
            _app.Router.Push(new RunScreen());
            float t0 = Time.realtimeSinceStartup; int frames = 0; float startedAt = -1;
            while (!(_app.Router.Current is BattlePlaybackScreen) && frames < 3000)
            {
                yield return null; frames++;
                if (startedAt < 0 && _svc.State.Run.Active?.Phase != RunPhase.Encounter) startedAt = Time.realtimeSinceStartup;
            }
            float now2 = Time.realtimeSinceStartup;
            Debug.Log("[BossProbe] fight started " + ((startedAt - t0) * 1000).ToString("F0") + " ms after the push; playback " + ((now2 - startedAt) * 1000).ToString("F0") + " ms after that (" + frames + " frames)");
            Assert.That(now2 - startedAt, Is.LessThan(0.5f), "the playback opens right after the fight starts");
            float last = Time.realtimeSinceStartup, worst = 0;
            for (int f = 0; f < 30; f++) { yield return null; float now = Time.realtimeSinceStartup; worst = Mathf.Max(worst, now - last); last = now; }
            Debug.Log("[BossProbe] playback first 30 frames worst " + (worst * 1000).ToString("F0") + " ms");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ByRolling()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "bossprobe2_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_boss_probe2", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            _shots = Path.Combine(_dir, "shots"); Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);
            _svc.DevJump(10, "Active", 3);
            _svc.Refresh(_ => { });
            var level = _svc.Content.MainLevel(2);
            _app.Session.Run(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal });
            _app.Router.Push(new RunScreen());
            var screen = (RunScreen)_app.Router.Current;
            bool sawBoss = false;
            for (int step = 0; step < 400; step++)
            {
                for (int w = 0; w < 900 && screen.Animating; w++) yield return null;
                yield return null;
                if (_app.Router.Current != screen)
                {
                    var lb = _svc.State.Run.Active?.LastBattle ?? _svc.State.Run.LastSummary?.LastBattle;
                    bool bossFight = lb != null && lb.Fighters.Exists(f => f.Role == CombatRole.Boss);
                    Debug.Log("[BossProbe2] step " + step + ": " + _app.Router.Current.GetType().Name + (bossFight ? " (BOSS, started by itself)" : ""));
                    if (bossFight) { sawBoss = true; break; }
                    _app.Router.Pop(); yield return Wait(0.2f); continue; // a regular fight's playback, a minigame
                }
                var run = _svc.State.Run.Active;
                if (run == null) { Debug.Log("[BossProbe2] run over at step " + step); break; }
                if (step % 10 == 0) Debug.Log("[BossProbe2] step " + step + " phase " + run.Phase + " " + run.EncounterKind + " pos " + run.Position + "/" + run.BossTile);
                if (run.Phase == RunPhase.Encounter && run.EncounterKind == "boss")
                {
                    sawBoss = true;
                    float t0 = Time.realtimeSinceStartup;
                    while (!(_app.Router.Current is BattlePlaybackScreen) && Time.realtimeSinceStartup - t0 < 5) yield return null;
                    Debug.Log("[BossProbe2] boss reached at step " + step + "; playback " + (_app.Router.Current is BattlePlaybackScreen ? "after " + ((Time.realtimeSinceStartup - t0) * 1000).ToString("F0") + " ms" : "NEVER (5 s): phase " + _svc.State.Run.Active?.Phase + " anim " + screen.Animating + " inflight " + _app.Session.InFlight));
                    Assert.That(_app.Router.Current is BattlePlaybackScreen, "the boss fight starts by itself");
                    break;
                }
                if (run.Phase == RunPhase.AwaitRoll) _app.Session.Run(new RunRoll());
                else _app.Session.Run(new RunAutoStep { Farming = true, FarmShops = true });
                Ui.Clear(_app.ModalLayer);
            }
            Assert.That(sawBoss, "reached the boss");
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("SummonCamera");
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
            _app.Feedback.Tick(60); // toasts of the setup commands are gone
            yield return Wait(0.3f);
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
            SummonEventScreen.SkipAnimation = false;
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
