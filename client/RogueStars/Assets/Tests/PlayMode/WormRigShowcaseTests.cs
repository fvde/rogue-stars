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
using RogueStars.Client.World.Anim;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The rigged worm in the game at 1080 × 2400: the hub, the Worm screen, a battle as frame sequences at ×1 and ×3
    /// (whip / headbutt, a hit taken, a dodge hop, a crit tail slam, the rage cast, victory) and the run board's hops.
    /// Frames are recorded in real time (times.txt: seconds per frame) into $ROGUESTARS_SHOTS_DIR (or
    /// Screenshots/worm-rig): battle_x1/, battle_x3/, board/ + rig_hub.png, rig_worm.png. Needs graphics (no -nographics).
    /// </summary>
    [Explicit("renders the worm rig showcase; run with -testFilter WormRigShowcaseTests")]
    public sealed class WormRigShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private static BattleResult Fight()
        {
            var b = new BattleResult { Winner = BattleSide.Player, Rounds = 4 };
            b.Fighters.Add(new BattleFighterInfo { Index = 0, Name = "Worm", Role = CombatRole.Worm, Side = BattleSide.Player, Targetable = true, MaxHp = 1000, StartHp = 1000, EndHp = 700, Alive = true, StartRage = 0 });
            b.Fighters.Add(new BattleFighterInfo { Index = 1, Id = "ember_imp", Name = "Imp", Role = CombatRole.Enemy, Side = BattleSide.Enemy, Targetable = true, MaxHp = 1400, StartHp = 1400, EndHp = 0 });
            void Add(int round, int actor, int target, BattleAction a, long amount, long hp, bool crit = false, bool dodge = false) =>
                b.Log.Add(new BattleLogEntry { Round = round, Actor = actor, Target = target, Action = a, Amount = amount, TargetHp = hp, Crit = crit, Dodge = dodge });
            Add(1, 0, 1, BattleAction.Basic, 180, 1220);
            Add(1, 1, 0, BattleAction.Basic, 90, 910);
            Add(2, 0, 1, BattleAction.Basic, 190, 1030);
            Add(2, 1, 0, BattleAction.Basic, 0, 910, dodge: true);
            Add(3, 0, 1, BattleAction.Basic, 420, 610, crit: true);
            Add(3, 1, 0, BattleAction.Basic, 110, 800);
            Add(4, 0, 1, BattleAction.Rage, 610, 0);
            Add(4, 0, 1, BattleAction.Death, 0, 0);
            return b;
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator Showcase()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "wormrig_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_rig", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "worm-rig"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            AnimSettings.Override = false;
            yield return Wait(0.4f);
            _svc.DevGrantStarterKit();
            var c = _svc.Content;
            _svc.State.Flags.Add(Features.DevUnlockAllFlag);
            foreach (var f in c.FeatureDefs.Keys) _svc.State.Onboarding.Celebrated.Add(f);
            _svc.Refresh(_ => { });

            // the hub and the worm screen (idle)
            HubScreen.SkyOverride = "day";
            _app.Router.RebuildCurrent();
            yield return Wait(1.2f);
            yield return Shot("rig_hub");
            HubScreen.SkyOverride = null;
            _app.Open("worm");
            yield return Wait(1.0f);
            yield return Shot("rig_worm");
            while (_app.Router.Depth > 1) _app.Router.Pop();

            // the battle at ×1 and ×3 (TimeScale: the ×3 pass is not needed for the look). Real time (the screens and the rig
            // both run on the unscaled clock); frames are buffered as raw crops and written afterwards, with their times
            foreach (var (name, scale) in new[] { ("battle_x1", 1f), ("battle_x3", 3f) })
            {
                BattlePlaybackScreen.TimeScale = scale;
                var screen = new BattlePlaybackScreen(Fight());
                _app.Router.Push(screen);
                yield return Record(Frames(name), new RectInt(0, H - 1330, W, 1100), () => screen.Finished, 2.0f, 14f);
                screen.Continue();
                while (_app.Router.Depth > 1) _app.Router.Pop();
                yield return null;
            }
            BattlePlaybackScreen.TimeScale = 1;

            // the run board: a straight path, two rolls (one hop per step)
            var level = c.MainLevel(1);
            Assert.That(_svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }).Ok, Is.True);
            var run = _svc.State.Run.Active;
            run.Tiles.Clear();
            var ids = new List<string> { "start" };
            for (int i = 0; i < 14; i++) ids.Add("loot");
            for (int i = 0; i < ids.Count; i++) { var t = new RunTile { Id = i, TileId = ids[i], X = i }; if (i + 1 < ids.Count) t.Next.Add(i + 1); run.Tiles.Add(t); }
            run.BoardEnd = ids.Count - 1; run.BossTile = -1; run.Position = 0; run.Trail.Clear(); run.Trail.Add(0);
            _app.Router.Push(new RunScreen());
            var board = (RunScreen)_app.Router.Current;
            yield return Wait(0.5f);
            _app.Session.Run(new RunRoll());
            float t0 = Time.realtimeSinceStartup;
            yield return Record(Frames("board"), new RectInt(0, H - 1900, W, 1400), () => Time.realtimeSinceStartup - t0 > 1.0f && !board.Animating, 0.6f, 8f);
        }

        private string Frames(string name)
        {
            string dir = Path.Combine(_shots, name);
            Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);
            return dir;
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("RigShotCamera");
            _cam = go.AddComponent<Camera>();
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.orthographic = true;
            _cam.cullingMask = ~(1 << WorldBoard.Layer | 1 << CityWorld.Layer | 1 << UiWormRig.Layer);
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

        /// <summary>Renders the rig cameras, the board and the UI by hand (WaitForEndOfFrame never fires in batchmode).</summary>
        private void Render()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var cam in Camera.allCameras)
                if (cam != _cam && cam.targetTexture != null && cam.cullingMask == 1 << UiWormRig.Layer) cam.Render();
            if (_app.Router.Current is RunScreen rs && rs.World != null && rs.World.Cam.enabled) rs.World.Cam.Render();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
        }

        /// <summary>
        /// Records frames (a crop, bottom-left origin) until <paramref name="done"/> plus <paramref name="tail"/> seconds (at most
        /// <paramref name="max"/>): raw pixels in memory while recording, PNGs and times.txt (seconds per frame) afterwards.
        /// </summary>
        private IEnumerator Record(string dir, RectInt crop, Func<bool> done, float tail, float max)
        {
            var frames = new List<byte[]>();
            var times = new List<float>();
            var tex = new Texture2D(crop.width, crop.height, TextureFormat.RGB24, false);
            float start = Time.realtimeSinceStartup, last = start, doneAt = -1;
            while (true)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                if (doneAt < 0 && done()) doneAt = now;
                if (doneAt >= 0 && now - doneAt > tail || now - start > max) break;
                Canvas.ForceUpdateCanvases();
                foreach (var cam in Camera.allCameras)
                    if (cam != _cam && cam.targetTexture != null && cam.cullingMask == 1 << UiWormRig.Layer) cam.Render();
                if (_app.Router.Current is RunScreen rs && rs.World != null && rs.World.Cam.enabled) rs.World.Cam.Render();
                _cam.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = _rt;
                tex.ReadPixels(new Rect(crop.x, crop.y, crop.width, crop.height), 0, 0);
                RenderTexture.active = prev;
                frames.Add(tex.GetRawTextureData<byte>().ToArray());
                float t = Time.realtimeSinceStartup;
                times.Add(t - last);
                last = t;
            }
            for (int i = 0; i < frames.Count; i++)
            {
                tex.LoadRawTextureData(frames[i]);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, $"f_{i:000}.png"), tex.EncodeToPNG());
            }
            File.WriteAllLines(Path.Combine(dir, "times.txt"), times.ConvertAll(x => x.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)));
            UnityEngine.Object.Destroy(tex);
        }

        private IEnumerator Shot(string name)
        {
            yield return null;
            yield return null;
            Render();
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
            HubScreen.SkyOverride = null;
            AnimSettings.Override = null;
            BattlePlaybackScreen.TimeScale = 1;
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
