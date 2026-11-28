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
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Owner playtest 2026-11-28 pictures: the boss hovering over its tile ahead, gliding closer after an awakening gain and
    /// back after a drain, the worm reaching it; a miniboss hovering over its lair; the tutorial's roll pointer once only;
    /// the Parts intro panel that used to turn (before: the old spin pose, after: static). Explicit; run WITHOUT -nographics
    /// (ROGUESTARS_SHOTS_DIR = output folder).
    /// </summary>
    [Explicit("renders the boss-on-board screenshots; run with -testFilter BossBoardShowcaseTests")]
    public sealed class BossBoardShowcaseTests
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
            _dir = Path.Combine(Application.temporaryCachePath, "bossboard_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_bossboard", "Wiggles", new ManualClock(T0), 11);
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "bossboard"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);
            var c = _svc.Content;
            RunScreen.BoardSpeed = 1;

            // 1. the tutorial run: the roll pointer before the first roll, none after it
            var l1 = c.MainLevel(1);
            Assert.That(_svc.ExecuteNow(new RunStart { PortalId = l1.PortalId, LevelId = l1.Id, Mode = RunMode.Normal }).Ok, Is.True);
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new RunScreen());
            yield return Wait(1.2f);
            var screen = (RunScreen)_app.Router.Current;
            yield return Shot("t1_tutorial_roll_pointer");
            _app.Session.Run(new RunRoll());
            yield return WaitBoard(screen);
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Wait(0.3f);
            Assert.That(screen.CoachMark, Is.Not.EqualTo(CoachMarks.Roll), "the roll pointer shows once");
            yield return Shot("t2_tutorial_second_roll_no_pointer");
            _svc.ExecuteNow(new RunAbandon());

            // the rest on a level-5 board (minibosses, two lairs), every feature open
            _svc.State.Counters[Requirements.MainLevelCounter] = 12;
            for (int i = 1; i <= 12; i++) _svc.State.Run.Levels[c.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1 };
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            _svc.Refresh(_ => { });
            foreach (var f in c.FeatureOrder) { _svc.State.Onboarding.Unlocked[f.Id] = T0; _svc.State.Onboarding.Celebrated.Add(f.Id); }

            // 2. the Parts intro panel that used to turn: the old spin pose (before) and the static panel (after)
            var intro = UnlockScreen.Replay(Features.Parts);
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(intro);
            yield return Wait(0.3f);
            intro.ShowPage(intro.PageCount - 1);
            yield return Wait(0.2f);
            var anim = _app.Root.GetComponentInChildren<IntroAnimator>();
            if (anim != null) { anim.enabled = false; anim.Apply(IntroAnim.Spin, 0.62f); }
            yield return Shot("i1_parts_intro_before_spin");
            if (anim != null) { anim.Art.localRotation = Quaternion.identity; anim.enabled = true; }
            yield return Wait(0.9f);
            yield return Shot("i2_parts_intro_after_static");

            var level = c.MainLevel(5);
            var start = _svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal, SignatureId = null });
            Assert.That(start.Ok, Is.True, start.Error);
            var run = _svc.State.Run.Active;
            if (run.Phase == RunPhase.Signature) { _svc.ExecuteNow(new RunPickSignature { SignatureId = run.StartSignatures[0] }); run = _svc.State.Run.Active; }
            run.RunStats.Add(new StatMod(StatId.Hp, 0, 400));
            run.RunStats.Add(new StatMod(StatId.Atk, 0, 300));

            // 3. a miniboss hovering over its lair a few tiles ahead
            var path = MainPath(run);
            int lair = path.FindIndex(id => run.Tiles[id].TileId == "miniboss");
            Assert.That(lair, Is.GreaterThan(4), "a lair on the path");
            MoveTo(run, path, lair - 3);
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new RunScreen());
            yield return Wait(1.4f);
            yield return Shot("m1_miniboss_hovering_over_lair");

            // 4. the boss hovering over its tile ahead
            run = _svc.State.Run.Active;
            path = MainPath(run);
            int boss = path.IndexOf(run.BossTile);
            Assert.That(boss, Is.GreaterThan(8), "the boss is ahead on the path");
            foreach (var id in path.Take(boss)) if (run.Tiles[id].TileId == "miniboss") { run.Tiles[id].TileId = "empty"; }
            MoveTo(run, path, boss - 7);
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new RunScreen());
            yield return Wait(1.4f);
            screen = (RunScreen)_app.Router.Current;
            yield return Shot("b1_boss_hovering_ahead");

            // 5. an awakening gain: the boss glides closer (mid-glide and after)
            run.Awakening += 5 * RunSystem.AwakeningPerRoll(c, run) / RunSystem.StepsPerRoll(run); // ~5 steps closer
            RunSystem.SyncBoss(c, run);
            screen.Rebuild();
            yield return Wait(0.35f);
            yield return Shot("b2_boss_glides_closer_mid");
            yield return Wait(1.6f);
            yield return Shot("b3_boss_closer_after");

            // 6. a drain: the boss falls back
            run.Awakening = Math.Max(0, run.Awakening - 5 * RunSystem.AwakeningPerRoll(c, run) / RunSystem.StepsPerRoll(run));
            RunSystem.SyncBoss(c, run);
            screen.Rebuild();
            yield return Wait(0.35f);
            yield return Shot("b4_boss_falls_back_mid");
            yield return Wait(1.6f);
            yield return Shot("b5_boss_back_after");

            // 7. reaching it: a roll that passes the boss's tile stops on it, the fight is next
            run.ExtraDiceNext = 3;
            Ui.Clear(_app.ModalLayer);
            _app.Session.Run(new RunRoll());
            yield return WaitBoard(screen);
            yield return Wait(0.4f);
            Assert.That(_svc.State.Run.Active.Phase, Is.EqualTo(RunPhase.Encounter), "reaching the boss starts its fight");
            Assert.That(_svc.State.Run.Active.Position, Is.EqualTo(_svc.State.Run.Active.BossTile));
            yield return Shot("b6_worm_reached_the_boss");
        }

        private IEnumerator WaitBoard(RunScreen screen)
        {
            for (int f = 0; f < 900; f++)
            {
                if (_app.Router.Current is BattlePlaybackScreen b) { b.PlayAll(); b.Continue(); }
                if (_app.Router.Current == screen && !screen.Animating && _app.Session.InFlight == 0) break;
                yield return null;
            }
        }

        private static List<int> MainPath(ActiveRun run)
        {
            var list = new List<int>();
            int id = run.Position;
            for (int guard = 0; guard < 600 && id >= 0; guard++)
            {
                list.Add(id);
                var t = run.Tiles[id];
                if (t.Next.Count == 0) break;
                id = t.Next[0];
            }
            return list;
        }

        private static void MoveTo(ActiveRun run, List<int> path, int index)
        {
            for (int i = 1; i <= index; i++) run.Trail.Add(path[i]);
            run.Position = path[index];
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

        [TearDown]
        public void TearDown()
        {
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
