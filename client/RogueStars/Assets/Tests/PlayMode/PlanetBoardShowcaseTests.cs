using System;
using System.Linq;
using System.Collections;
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
        private static readonly int Scale = int.TryParse(Environment.GetEnvironmentVariable("ROGUESTARS_SHOT_SCALE"), out int sc) ? sc : 1;
        private static readonly int W = 540 * Scale, H = 1200 * Scale;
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
            Debug.Log("[Planet] pinch in: distance " + screen.World.GlobeCloser);
            for (int i = 0; i < 28; i++) { screen.MoveView(mid, mid, 1 / 1.04f); yield return Frame(); }
            Debug.Log("[Planet] pinch out: distance " + screen.World.GlobeCloser);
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

        /// <summary>
        /// The lava testbed's 3D surface (owner 2026-12-03): the first lava main level on the globe, its baked landscape in place of
        /// the sphere; stills at camera pitches 25° / 45° / 65° over the path and one looking along it to the side.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PlanetLavaSurface() => BiomeSurface("lava", "lava");

        /// <summary>The toxic swamp's first main level, the same stills (docs/biome-3d-pipeline.md, step 7).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PlanetSwampSurface() => BiomeSurface("toxic_swamp", "swamp");

        /// <summary>The shipwreck's first main level, the same stills.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PlanetShipwreckSurface() => BiomeSurface("shipwreck", "shipwreck");

        [UnityTest, Timeout(600000)]
        public IEnumerator PlanetGasGiantSurface() => BiomeSurface("gas_giant", "gas_giant");

        /// <summary>
        /// Every area identity of every 3D biome (owner 2026-12-04: "define an identity at generation time"): the same level with each
        /// identity forced, one still from the default camera and one turned to the side.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator PlanetIdentities()
        {
            string only = Environment.GetEnvironmentVariable("ROGUESTARS_BIOME"); // one biome's identities only (optional)
            foreach (var spec in RogueStars.Client.World.Terrain.PlanetSurfaceSpec.All)
                foreach (var id in spec.Identities)
                {
                    if (!string.IsNullOrEmpty(only) && spec.Biome != only) continue;
                    RogueStars.Client.World.Terrain.PlanetSurfaceGen.ForceIdentity = id.Name;
                    yield return BiomeSurface(spec.Biome, "id_" + spec.Biome + "_" + id.Name.Replace(' ', '_'), true);
                }
            RogueStars.Client.World.Terrain.PlanetSurfaceGen.ForceIdentity = null;
        }

        /// <summary>
        /// The Loop's prototype (owner 2026-12-05, docs/design/looping-path-and-dark-side.md): Fixed stretches chained round the
        /// whole planet. Stills: the board as it opens, then the camera pulled back and the planet turned to see the chain go round.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PlanetLoopingPath()
        {
            yield return BiomeSurface(Environment.GetEnvironmentVariable("ROGUESTARS_BIOME") ?? "lava", "looping", false, true, null, RunMode.Loop);
            var screen = (RunScreen)_app.Router.Current;
            var run = _svc.State.Run.Active;
            Debug.Log("[Looping] look " + run.Tiles[0].Look + " tiles " + run.Tiles.Count + " radius " + screen.World.GlobeRadius.ToString("0.0") + " arenas " + run.Tiles.Count(t => t.TileId == "boss_gate"));
            float t0 = Time.realtimeSinceStartup;
            while (screen.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - t0 < 20) yield return null;
            yield return Wait(0.5f);
            yield return Shot("looping_open");
            var scenery = screen.World.Scenery;
            if (scenery != null)
            {
                // streamed props (owner 2026-12-05): only the stretch round the worm has its sprites
                Debug.Log("[Looping] props " + scenery.RealizedCount + " of " + scenery.PieceCount + " made, critters " + scenery.CritterCount);
                Assert.Less(scenery.RealizedCount, scenery.PieceCount, "the ring's far props wait until the worm comes near");
            }
            foreach (float k in new[] { 4f, 12f, 30f })
            {
                WorldBoard.ToolPullBack = k; // the camera pulled back along its look
                yield return Wait(0.6f);
                yield return Shot("looping_zoom_x" + k.ToString("0"));
            }
            foreach (float yaw in new[] { 90f, 180f })
            {
                screen.World.GlobeYaw = yaw;
                yield return Wait(0.6f);
                yield return Shot("looping_zoom_x30_yaw" + yaw.ToString("0"));
            }
            WorldBoard.ToolPullBack = 1;
            screen.World.GlobeYaw = 0;
            WorldBoard.GroundSync = false;
        }

        /// <summary>
        /// A round of The Loop (owner 2026-12-05: "the point was to play a proper round"), as Settings → Developer → Test Loop run
        /// starts it: the ring, boss 1 at the far side, the choice, a push (stretch 2), boss 2 on the start tile, home. Stills of
        /// each step (ROGUESTARS_SHOTS_DIR); the round must reach the second choice or end with a summary.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator LoopRound()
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
            var c = _svc.Content;
            RunScreen.Planet = true;
            // an account like a real one: the dev tools' jump (an active player's days simulated), then its highest level beaten
            int day = int.TryParse(Environment.GetEnvironmentVariable("ROGUESTARS_LOOP_DAY"), out int d) ? d : 20;
            bool jumped = false;
            _svc.DevTools.Jump(day, "active", r => { jumped = r.Ok; if (!r.Ok) Debug.LogError("[Loop] jump: " + r.Error); });
            Assert.That(jumped, Is.True);
            _svc.State.Run.Active = null;
            yield return Wait(0.3f);
            Debug.Log("[Loop] day " + day + " account: main level " + _svc.State.Counter(Requirements.MainLevelCounter));
            var level = c.RunLevel(RunSystem.LoopLevelId(_svc.State, c));
            // a test Loop is free: rounds that fall before boss 1 (about 3 in 5 at the frontier, LoopDepthTests) are played again
            for (int attempt = 1; attempt <= 6; attempt++)
            {
                var start = _svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Loop, TestLoop = true });
                Assert.That(start.Ok, Is.True, start.Error);
                var r0 = _svc.State.Run.Active;
                if (r0.Phase == RunPhase.Signature && r0.StartSignatures.Count > 0) _svc.ExecuteNow(new RunPickSignature { SignatureId = r0.StartSignatures[0] });
                if (attempt == 6) break;
                var probe = _svc.Engine.Cloner(_svc.State); // a look ahead: the same rules, a copy of the state
                bool reaches = false;
                for (int i = 0; i < 2500 && probe.Run.Active != null; i++)
                {
                    if (probe.Run.Active.Phase == RunPhase.LoopChoice) { reaches = true; break; }
                    if (!_svc.Engine.Execute(ref probe, new RunAutoStep { Farming = true, FarmShops = true }, _svc.NowMs).Ok) break;
                }
                Debug.Log("[Loop] attempt " + attempt + (reaches ? " reaches boss 1" : " falls before boss 1"));
                if (reaches) break;
                _svc.ExecuteNow(new RunAbandon());
            }
            WorldBoard.GroundSync = true;
            _app.Router.Push(new RunScreen());
            float t0 = Time.realtimeSinceStartup;
            while (_app.Router.Current.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - t0 < 20) yield return null;
            yield return Wait(0.8f);
            yield return Shot("loop_1_start");
            for (int boss = 1; boss <= 2; boss++)
            {
                // farm the stretch (the run screen follows the state) up to its boss's choice
                for (int i = 0; i < 2500 && _svc.State.Run.Active != null && _svc.State.Run.Active.Phase != RunPhase.LoopChoice; i++)
                    if (!_svc.ExecuteNow(new RunAutoStep { Farming = true, FarmShops = true }).Ok) break;
                var a = _svc.State.Run.Active;
                Debug.Log("[Loop] boss " + boss + ": " + (a == null ? "run over, won " + _svc.State.Run.LastSummary?.Won : "phase " + a.Phase + " position " + a.Position + " boss tile " + a.BossTile + " pending " + a.PendingLoot.Count + " hp " + a.WormHp.ToString("0") + "/" + a.WormMaxHp.ToString("0")));
                if (a == null) break;
                _app.Router.Replace(new RunScreen());
                yield return Wait(1.5f);
                yield return Shot("loop_" + (boss + 1) + "_boss" + boss + "_choice");
                if (boss == 1)
                {
                    Assert.That(_svc.ExecuteNow(new RunLoopPush()).Ok, Is.True);
                    _app.Router.Replace(new RunScreen());
                    yield return Wait(1.5f);
                    yield return Shot("loop_3_stretch2");
                }
                else Assert.That(_svc.ExecuteNow(new RunLoopReturn()).Ok, Is.True);
            }
            yield return Wait(1.0f);
            var sum = _svc.State.Run.LastSummary;
            Debug.Log("[Loop] summary: won " + sum?.Won + " bosses " + sum?.LoopBosses + " lines " + sum?.Rewards.Count);
            yield return Shot("loop_5_home");
            Assert.That(sum, Is.Not.Null);
            WorldBoard.GroundSync = false;
        }

        /// <summary>
        /// The Loop's seam (owner 2026-12-05: "after stretch 2 it weirdly jumped"): the start, then the worm two tiles before
        /// stretch 2's arena (round on the ring's start) rolls onto it, the hop and the camera go one step on (stills every 0.15 s);
        /// the boss is skipped, the run pushes on and rolls into stretch 3 (a lap on) on the same screen, the camera following;
        /// stretch 3's boss gets its own dawn.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator LoopSeam()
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
            var c = _svc.Content;
            RunScreen.Planet = true;
            bool jumped = false;
            _svc.DevTools.Jump(30, "active", r => jumped = r.Ok);
            Assert.That(jumped, Is.True);
            _svc.State.Run.Active = null;
            var level = c.RunLevel(RunSystem.LoopLevelId(_svc.State, c));
            Assert.That(_svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Loop, TestLoop = true }).Ok, Is.True);
            var run = _svc.State.Run.Active;
            if (run.Phase == RunPhase.Signature && run.StartSignatures.Count > 0) _svc.ExecuteNow(new RunPickSignature { SignatureId = run.StartSignatures[0] });
            run = _svc.State.Run.Active;
            // the very start: the closed ring shows, its end coming in behind the start tile (owner 2026-12-05)
            WorldBoard.GroundSync = true;
            _app.Router.Push(new RunScreen());
            float s0 = Time.realtimeSinceStartup;
            while (_app.Router.Current.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - s0 < 20) yield return null;
            yield return Wait(1.0f);
            yield return Shot("seam_start");
            _app.Router.Pop();
            yield return Wait(0.3f);
            // stretch 1 skipped: its boss beaten, pushed on to stretch 2
            run.Position = run.BoardEnd; run.Phase = RunPhase.LoopChoice; run.LoopBossesBeaten = 1;
            Assert.That(_svc.ExecuteNow(new RunLoopPush()).Ok, Is.True);
            run = _svc.State.Run.Active;
            // two tiles before the start (stretch 2's arena): any roll ends on it
            int before = run.Tiles.First(t => t.Next.Contains(run.BoardEnd)).Id; // stretch 2's arena: round on the ring's start
            int before2 = run.Tiles.First(t => t.Next.Contains(before)).Id;
            run.Position = before2; run.Trail.Clear(); run.Trail.Add(before2); run.Phase = RunPhase.AwaitRoll;
            WorldBoard.GroundSync = true;
            _app.Router.Push(new RunScreen());
            float t0 = Time.realtimeSinceStartup;
            while (_app.Router.Current.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - t0 < 20) yield return null;
            yield return Wait(1.0f);
            yield return Shot("seam_0_before");
            Assert.That(_svc.ExecuteNow(new RunRoll()).Ok, Is.True);
            Debug.Log("[Seam] rolled onto " + _svc.State.Run.Active.Position + " phase " + _svc.State.Run.Active.Phase);
            for (int i = 1; i <= 10; i++) { yield return Wait(0.15f); yield return Shot("seam_1_hop_" + i.ToString("00")); }
            yield return Wait(1.0f);
            Debug.Log("[Seam] boss 2 intro running " + (_app.Router.Current as RunScreen)?.World?.BossIntroRunning + " weight " + (_app.Router.Current as RunScreen)?.World?.IntroWeight);
            // boss 2 skipped: the choice, push on to stretch 3 (the same run screen: the camera carries on)
            run = _svc.State.Run.Active;
            run.Phase = RunPhase.LoopChoice; run.EncounterKind = null; run.LoopBossesBeaten = 2;
            while (!(_app.Router.Current is RunScreen) && _app.Router.Depth > 1) { _app.Router.Pop(); yield return null; }
            Debug.Log("[Seam] before push: screen " + _app.Router.Current?.GetType().Name + " depth " + _app.Router.Depth + " intro " + (_app.Router.Current as RunScreen)?.World?.IntroWeight);
            Assert.That(_svc.ExecuteNow(new RunLoopPush()).Ok, Is.True);
            for (int i = 0; i < 8; i++)
            {
                yield return Wait(0.25f);
                var rs = _app.Router.Current as RunScreen;
                Debug.Log("[Seam] after push " + i + ": screen " + _app.Router.Current?.GetType().Name + " intro " + rs?.World?.IntroWeight + " running " + rs?.World?.BossIntroRunning + " token " + rs?.World?.Token?.localPosition);
            }
            yield return Shot("seam_2_stretch3");
            for (int k = 1; k <= 3; k++)
            {
                var a = _svc.State.Run.Active;
                if (a == null || a.Phase != RunPhase.AwaitRoll) { Debug.Log("[Seam] stretch 3 phase " + a?.Phase); break; }
                _svc.ExecuteNow(new RunRoll());
                Debug.Log("[Seam] stretch 3 roll " + k + " position " + _svc.State.Run.Active?.Position);
                yield return Wait(0.6f);
                yield return Shot("seam_3_roll" + k + "_a");
                yield return Wait(1.6f);
                yield return Shot("seam_3_roll" + k + "_b");
            }
            // stretch 3's boss (at the far arena): its own dawn plays
            run = _svc.State.Run.Active;
            Debug.Log("[Seam] stretch 3 phase " + run?.Phase);
            if (run != null)
            {
                run.Phase = RunPhase.AwaitRoll; run.EncounterKind = null; // whatever the last roll landed on: skipped
                run.PendingDrafts = 0; run.PendingMythicDrafts = 0; run.PendingRarityDrafts.Clear(); run.DraftOffer.Clear();
                int b1 = run.Tiles.First(t => t.Next.Contains(run.BoardEnd)).Id; // one tile before the arena: any roll ends on it
                run.Position = b1; run.Trail.Clear(); run.Trail.Add(b1);
                while (!(_app.Router.Current is RunScreen) && _app.Router.Depth > 1) { _app.Router.Pop(); yield return null; }
                yield return Wait(0.5f);
                _svc.ExecuteNow(new RunRoll());
                for (int i = 0; i < 6; i++)
                {
                    yield return Wait(0.5f);
                    var wi = (_app.Router.Current as RunScreen)?.World;
                    Debug.Log("[Seam] boss 3 t" + i + " screen " + _app.Router.Current?.GetType().Name + " phase " + _svc.State.Run.Active?.Phase + " intro " + wi?.BossIntroRunning + " " + wi?.IntroWeight);
                }
                var w3 = (_app.Router.Current as RunScreen)?.World;
                Debug.Log("[Seam] boss 3 position " + _svc.State.Run.Active?.Position + " end " + _svc.State.Run.Active?.BoardEnd + " phase " + _svc.State.Run.Active?.Phase + " screen " + _app.Router.Current?.GetType().Name + " intro running " + w3?.BossIntroRunning + " weight " + w3?.IntroWeight);
                yield return Shot("seam_4_boss3_intro");
            }
            WorldBoard.GroundSync = false;
        }

        /// <summary>
        /// The Dark Side (design §4): the home screen with the switch off, flipping (mid-animation) and on (purple START, the planet
        /// on its dark side, the dark sky), the level screen on the Dark Side with the level's three modifiers, and a Dark Side run.
        /// </summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator DarkSideTour()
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
            bool jumped = false;
            _svc.DevTools.Jump(15, "active", r => jumped = r.Ok);
            Assert.That(jumped, Is.True);
            _svc.State.Run.Active = null;
            _svc.State.Wallet.Add(Currencies.Stamina, 200);
            yield return Wait(0.5f);
            Debug.Log("[Dark] account main level " + _svc.State.Counter(Requirements.MainLevelCounter) + " dark side unlocked " + _app.Session.IsUnlocked(Features.DarkSide));
            DarkSideSwitch.On = false;
            _app.Router.Reset(new HubScreen());
            yield return Wait(1.0f);
            yield return Shot("dark_1_hub_off");
            var hub = (HubScreen)_app.Router.Current;
            hub.FlipDarkSide();
            yield return Wait(0.35f);
            yield return Shot("dark_2_hub_flipping");
            yield return Wait(1.0f);
            yield return Shot("dark_3_hub_on");
            _app.Open("portals");
            yield return Wait(1.0f);
            yield return Shot("dark_4_levels");
            var level = DarkSideSwitch.NextLevel(_svc.State, _svc.Content);
            var start = _svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.DarkSide });
            Assert.That(start.Ok, Is.True, start.Error);
            var run = _svc.State.Run.Active;
            Debug.Log("[Dark] " + level.Id + " mirrors " + level.MirrorOf + " threat " + run.Threat + " shape " + run.Shape + " mods " + string.Join(",", run.DarkMods));
            if (run.Phase == RunPhase.Signature && run.StartSignatures.Count > 0) _svc.ExecuteNow(new RunPickSignature { SignatureId = run.StartSignatures[0] });
            RunScreen.Planet = true;
            WorldBoard.GroundSync = true;
            _app.Router.Push(new RunScreen());
            float t0 = Time.realtimeSinceStartup;
            while (_app.Router.Current.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - t0 < 20) yield return null;
            yield return Wait(1.0f);
            yield return Shot("dark_5_run");
            WorldBoard.GroundSync = false;
            DarkSideSwitch.On = false;
        }

        /// <summary>The wait for a run's planet ground (owner 2026-12-04): the portal turning, the worm falling into it; three stills.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator PortalWait()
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
            yield return Wait(0.5f);
            var wait = RogueStars.Client.Screens.PortalLoading.Show(_app.Router.Current.Root, null);
            foreach (var t in new[] { 0.15f, 0.45f, 0.9f }) { yield return Wait(t); yield return Shot("portal_wait_" + t.ToString("0.00")); }
            wait.Dismiss();
            yield return Wait(0.6f);
            Assert.That(wait == null, "it fades out and is gone");

            // a real run start (owner 2026-12-05): the loading covers it at least a second, the signature pick comes after it
            _svc.DevGrantStarterKit();
            var level = _svc.Content.MainLevel(3);
            _svc.State.Counters[Requirements.MainLevelCounter] = 3;
            for (int i = 1; i <= 3; i++) _svc.State.Run.Levels[_svc.Content.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new System.Collections.Generic.List<bool> { true, true, false } };
            _svc.Refresh(_ => { });
            bool started = false;
            RogueStars.Client.Screens.SignaturePick.StartRun(_app, new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal },
                r => { Assert.That(r.Ok, Is.True, r.Error); started = true; _app.Router.Push(new RunScreen()); });
            Assert.That(started, Is.True);
            bool sigPhase = _svc.State.Run.Active.Phase == RunPhase.Signature;
            float t0 = Time.realtimeSinceStartup;
            var runScreen = _app.Router.Current;
            yield return Wait(0.4f);
            Assert.That(runScreen.Root.Find("PortalLoading"), Is.Not.Null, "the loading shows at the run's start");
            Assert.That(_app.ModalLayer.GetComponentsInChildren<Transform>(true).Any(x => x.name.StartsWith("Modal:")), Is.False, "no decision over the loading");
            yield return Shot("run_start_loading");
            while (runScreen.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - t0 < 10) yield return null;
            Debug.Log("[PortalWait] loading gone after " + (Time.realtimeSinceStartup - t0).ToString("0.00") + " s; on top: " + _app.Router.Current.GetType().Name);
            Assert.That(Time.realtimeSinceStartup - t0, Is.GreaterThanOrEqualTo(1f), "shown at least a second");
            yield return Wait(0.3f);
            if (sigPhase) Assert.That(_app.ModalLayer.GetComponentsInChildren<Transform>(true).Any(x => x.name.StartsWith("Modal:")), Is.True, "the signature pick after the loading");
            yield return Shot("run_start_after_loading");
            Debug.Log("[PortalWait] signature phase at start: " + sigPhase);
        }

        /// <summary>
        /// Probe (owner 2026-12-04: "smooth 60 fps looking at the map, a noticeable drop when rolling and moving"): the board's frame
        /// work at rest and while a roll plays (dice, hops, the camera following), per frame: the curved-world pass, the scenery,
        /// board rebuilds. Logs "[Perf] …".
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PlanetMovePerf()
        {
            yield return BiomeSurface("lava", "perf", true, keep: true);
            var screen = (RunScreen)_app.Router.Current;
            WorldBoard.GroundSync = false;
            IEnumerator Measure(string label, float seconds)
            {
                RogueStars.Client.World.BoardTimings.Reset();
                long gc0 = System.GC.CollectionCount(0); long mem0 = System.GC.GetTotalMemory(false);
                int frames = 0; float worst = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); long last = 0;
                while (sw.Elapsed.TotalSeconds < seconds)
                {
                    yield return null; frames++;
                    long now = sw.ElapsedTicks; worst = Mathf.Max(worst, (float)((now - last) * 1000.0 / System.Diagnostics.Stopwatch.Frequency)); last = now;
                }
                var bt = typeof(RogueStars.Client.World.BoardTimings);
                Debug.Log("[Perf] " + label + ": " + frames + " frames, " + (sw.Elapsed.TotalMilliseconds / frames).ToString("0.0") + " ms/frame (worst " + worst.ToString("0") + ")"
                    + " | curve " + (RogueStars.Client.World.BoardTimings.Ms(RogueStars.Client.World.BoardTimings.Curve) / frames).ToString("0.00")
                    + " ms | scenery " + (RogueStars.Client.World.BoardTimings.Ms(RogueStars.Client.World.BoardTimings.Scenery) / frames).ToString("0.00")
                    + " ms | builds " + RogueStars.Client.World.BoardTimings.Builds + " × " + (RogueStars.Client.World.BoardTimings.Builds > 0 ? (RogueStars.Client.World.BoardTimings.Ms(RogueStars.Client.World.BoardTimings.Build) / RogueStars.Client.World.BoardTimings.Builds).ToString("0") : "0")
                    + " ms | GC0 " + (System.GC.CollectionCount(0) - gc0) + " | alloc " + ((System.GC.GetTotalMemory(false) - mem0) / 1024) + " KB");
            }
            yield return Measure("idle", 3f);
            var run = _svc.State.Run.Active;
            for (int k = 0; k < 3 && run != null && run.Phase == RunPhase.AwaitRoll; k++)
            {
                ((RunScreen)_app.Router.Current).RollNow(run); // as the dice button does: dice, hops, the camera following
                yield return Measure("roll " + (k + 1), 3f);
                while (!(_app.Router.Current is RunScreen)) { if (_app.Router.Current is BattlePlaybackScreen b) { b.PlayAll(); b.Continue(); } else _app.Router.Pop(); yield return null; }
                run = _svc.State.Run.Active;
            }
            yield return Measure("idle again", 3f);
            while (_app.Router.Current is RunScreen) { _app.Router.Pop(); yield return null; }
        }

        /// <summary>Until the run screen's portal loading (a new ground being made) is gone.</summary>
        private IEnumerator UntilLoaded()
        {
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            while (_app.Router.Current.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - t0 < 20) yield return null;
        }

        private IEnumerator BiomeSurface(string biome, string prefix, bool quick = false, bool keep = false, BoardShape? shape = null, RunMode mode = RunMode.Normal)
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
            var c = _svc.Content;
            RunScreen.Planet = true;
            LevelDef level = null;
            for (int n = 2; n <= 400 && level == null; n++) { var l = c.MainLevel(n); if (l == null) break; if (l.Biome == biome) level = l; }
            Assert.That(level, Is.Not.Null, "a " + biome + " main level");
            if (shape.HasValue) level.Shape = shape; // this service's content only
            for (int k = 1; k <= level.Number; k++)
                _svc.State.Run.Levels[c.MainLevelId(k)] = new LevelProgress { Cleared = k < level.Number, Clears = 1 };
            _svc.State.Wallet.Add(Currencies.Stamina, 500);
            if (mode == RunMode.Loop) level = c.RunLevel(RunSystem.LoopLevelId(_svc.State, c)); // The Loop: the highest level beaten (its biome at random)
            Assert.That(_svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = mode, TestLoop = mode == RunMode.Loop }).Ok, Is.True);
            var run = _svc.State.Run.Active;
            if (run.Phase == RunPhase.Signature && run.StartSignatures.Count > 0) _app.Session.Run(new RunPickSignature { SignatureId = run.StartSignatures[0] });
            WorldBoard.GroundSync = true;
            _app.Router.Push(new RunScreen());
            float l0 = Time.realtimeSinceStartup;
            while (_app.Router.Current.Root.Find("PortalLoading") != null && Time.realtimeSinceStartup - l0 < 20) yield return null; // the run-start portal
            yield return Wait(1.2f);
            var screen = (RunScreen)_app.Router.Current;
            var globe = screen.World.Root.transform.Find("Globe");
            Assert.That(globe, Is.Not.Null);
            int chunks = 0;
            foreach (Transform t in screen.World.Root.transform) if (t.name == "GroundChunk" && t.gameObject.activeSelf) chunks++;
            Debug.Log("[Planet] lava level " + level.Number + " radius " + screen.World.GlobeRadius.ToString("0.0") + " ground chunks " + chunks);
            Assert.That(chunks, Is.GreaterThan(0), "the lava ground is laid");
            yield return Shot(prefix + "_default");
            // the biome's weather (PlanetWeather): its layers' particles round the camera's spot
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.name.StartsWith("Weather:")) Debug.Log("[Weather] " + prefix + " " + ps.name + " particles " + ps.particleCount + " velocity " + new Vector3(ps.velocityOverLifetime.x.constant, ps.velocityOverLifetime.y.constant, ps.velocityOverLifetime.z.constant).ToString("0.0"));
            if (keep) yield break; // the caller goes on with the open board
            if (quick)
            {
                // where each landmark lands on screen (viewport x / y; y > 1 = above the top)
                var gr = screen.World.GroundResult;
                if (gr != null && screen.World.Scenery != null)
                    foreach (var l in gr.Landmarks)
                    {
                        screen.World.Scenery.Point(l.S, l.T, gr.GroundAt(l.S, l.T), out var top, out _, out _);
                        screen.World.Scenery.Point(l.S, l.T, 0, out var foot, out _, out _);
                        var vt = screen.World.Cam.WorldToViewportPoint(screen.World.Root.transform.TransformPoint(top));
                        var vf = screen.World.Cam.WorldToViewportPoint(screen.World.Root.transform.TransformPoint(foot));
                        Debug.Log("[Landmark] " + prefix + " " + l.Kind + " at s " + l.S.ToString("0") + " t " + l.T.ToString("0") + " d " + gr.PathDistance(l.S, l.T).ToString("0.0") + " h " + gr.GroundAt(l.S, l.T).ToString("0.0") + " top " + vt.ToString("0.00") + " foot " + vf.ToString("0.00"));
                    }
                screen.World.GlobeYaw = 70;
                yield return Wait(0.3f);
                yield return Shot(prefix + "_side");
                screen.World.GlobeYaw = 0;
                WorldBoard.GroundSync = false;
                while (_app.Router.Current is RunScreen) { _app.Router.Pop(); yield return null; }
                yield break;
            }
            var sol = GlobeCamera.Current();
            Debug.Log("[Planet] camera: R/d " + sol.RadiusPerDistance.ToString("0.00") + " pitch " + sol.Pitch.ToString("0.0") + " spot at " + (sol.SpotOnScreen * 100).ToString("0") + "%");
            foreach (var (edge, fill, fov) in new[] { (30f, 0.8f, 40f), (35f, 0.7f, 40f), (35f, 0.8f, 30f), (35f, 0.8f, 55f) })
            {
                GlobeCamera.EdgeAngle = edge; GlobeCamera.Fill = fill; GlobeCamera.VerticalFov = fov;
                screen.Rebuild();
                yield return UntilLoaded();
                yield return Wait(0.5f);
                yield return Shot(prefix + "_e" + edge + "_f" + (fill * 100) + "_v" + fov);
            }
            GlobeCamera.EdgeAngle = 20; GlobeCamera.Fill = 0.8f; GlobeCamera.VerticalFov = 40;
            screen.Rebuild();
            yield return UntilLoaded();
            yield return Wait(0.5f);
            screen.World.GlobeYaw = 70;
            yield return Wait(0.3f);
            yield return Shot(prefix + "_side");
            screen.World.GlobeYaw = 0; screen.World.GlobeCloser = 0.5f;
            yield return Wait(0.3f);
            yield return Shot(prefix + "_close");
            // the sun low in the morning, then at noon: real shadows long, then short
            WorldBoard.SunTime = WorldBoard.DayLength * 0.1f;
            yield return Wait(0.3f);
            yield return Shot(prefix + "_close_morning");
            WorldBoard.SunTime = WorldBoard.DayLength * 0.5f;
            yield return Wait(0.3f);
            yield return Shot(prefix + "_close_noon");
            WorldBoard.SunTime = WorldBoard.DayLength + 30;
            yield return Wait(0.3f);
            yield return Shot(prefix + "_close_night");
            WorldBoard.SunTime = null;
            screen.World.GlobeCloser = 1;
            screen.World.StartBossIntro();
            yield return Wait(WorldBoard.IntroLength * 0.6f);
            yield return Shot(prefix + "_dawn_rising");
            yield return Wait(WorldBoard.IntroLength * 0.45f);
            yield return Shot(prefix + "_dawn");
            screen.World.GlobeCloser = 1;
            WorldBoard.GroundSync = false;
            while (_app.Router.Current is RunScreen) { _app.Router.Pop(); yield return null; }
        }

        /// <summary>
        /// Every kind of board on the planet (owner, 2026-12-01: 0.1.706 was flat on the phone): fixed and loop main levels,
        /// one level per biome, the owner's level 4, Overcharged, the Dark Side (endless). Each one: a still after
        /// it opens, two rolls, a still; fails on any exception and when the globe's ground camera or sphere is missing.
        /// </summary>
        [UnityTest, Timeout(1200000)]
        public IEnumerator PlanetLevels()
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
            var c = _svc.Content;
            RunScreen.Planet = true;

            var cases = new System.Collections.Generic.List<(string name, string levelId, RunMode mode)>();
            cases.Add(("main1_tutorial", c.MainLevelId(1), RunMode.Normal));
            cases.Add(("main4", c.MainLevelId(4), RunMode.Normal));
            bool loop = false, fixd = false; string biome = null; int biomes = 0;
            for (int n = 2; n <= 400 && (biomes < 8 || !loop || !fixd); n++)
            {
                var l = c.MainLevel(n);
                if (l == null) break;
                var shape = RunBoard.LevelShape(c, l);
                if (shape == BoardShape.Circular && !loop) { loop = true; cases.Add(("main" + n + "_loop", l.Id, RunMode.Normal)); continue; }
                if (shape == BoardShape.Fixed && !fixd && n > 4) { fixd = true; cases.Add(("main" + n + "_fixed", l.Id, RunMode.Normal)); continue; }
                if (l.Biome != biome && biomes < 8) { biome = l.Biome; biomes++; cases.Add(("main" + n + "_" + l.Biome, l.Id, RunMode.Normal)); }
            }
            cases.Add(("overcharged2", c.MainLevelId(2), RunMode.Overcharged));
            cases.Add(("darkside1", c.DarkSideLevel(1)?.Id, RunMode.DarkSide));

            var failures = new System.Collections.Generic.List<string>();
            foreach (var (name, levelId, mode) in cases)
            {
                var level = c.RunLevel(levelId);
                if (level == null) { failures.Add(name + ": no level"); continue; }
                // everything before it cleared, entry paid
                if (level.Number > 1)
                    for (int k = 1; k <= level.Number; k++)
                        _svc.State.Run.Levels[c.MainLevelId(k)] = new LevelProgress { Cleared = k < level.Number || mode == RunMode.Overcharged, OverchargedCleared = k < level.Number, Clears = 1 };
                _svc.State.Wallet.Add(Currencies.Stamina, 500);
                _svc.State.Run.Active = null;
                var start = _svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = mode });
                if (!start.Ok) { failures.Add(name + ": start refused " + start.Error); continue; }
                var run = _svc.State.Run.Active;
                if (run.Phase == RunPhase.Signature && run.StartSignatures.Count > 0) _app.Session.Run(new RunPickSignature { SignatureId = run.StartSignatures[0] });
                _app.Router.Push(new RunScreen());
                yield return Wait(1.2f);
                var screen = (RunScreen)_app.Router.Current;
                var root = screen.World.Root.transform;
                bool globe = root.Find("Globe") != null, ground = root.Find("GlobeGroundCamera") != null, slabs = root.Find("GlobeTiles") != null;
                Debug.Log("[Planet] " + name + " level " + level.Id + " shape " + run.Shape + " biome " + level.Biome + " globe " + globe + " ground " + ground + " slabs " + slabs);
                if (!globe || !ground || !slabs) failures.Add(name + ": globe " + globe + " ground " + ground + " slabs " + slabs);
                yield return Shot("lvl_" + name + "_a");
                for (int roll = 0; roll < 2; roll++)
                {
                    run = _svc.State.Run.Active;
                    if (run == null || run.Phase != RunPhase.AwaitRoll) break;
                    _app.Session.Run(new RunRoll());
                    float end = Time.realtimeSinceStartup + 3f;
                    while (Time.realtimeSinceStartup < end)
                    {
                        yield return null;
                        if (_app.Router.Current is BattlePlaybackScreen b) { b.PlayAll(); b.Continue(); }
                        Ui.Clear(_app.ModalLayer);
                    }
                    while (!(_app.Router.Current is RunScreen)) { if (_app.Router.Current is BattlePlaybackScreen b) { b.PlayAll(); b.Continue(); } else _app.Router.Pop(); yield return null; }
                }
                yield return Wait(0.6f);
                int overl = SlabOverlaps((RunScreen)_app.Router.Current, out float close);
                Debug.Log("[Planet] " + name + ": " + overl + " overlapping slabs, closest " + close.ToString("0.00"));
                if (overl > 0) failures.Add(name + ": " + overl + " overlapping slabs");
                yield return Shot("lvl_" + name + "_b");
                while (_app.Router.Current is RunScreen) { _app.Router.Pop(); yield return null; }
                yield return Wait(0.2f);
            }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        /// <summary>
        /// Whole runs on the planet (owner, 2026-12-02: the boss never came at the end, the run got stuck): a fixed path and
        /// a loop played to their end like a player (rolls, the default choice at decisions); an encounter (boss / miniboss)
        /// must start by itself. Fails when a run does not end within the step budget or an encounter waits.
        /// </summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator PlanetFullRuns()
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
            _svc.DevGrantStarterKit();
            // a strong worm: every run reaches its boss and its dawn on every map (the flow is under test, not the balance)
            _svc.Engine.RegisterLoadoutContributor((st, cc, now, l) =>
            {
                l.WormStats.Add(new RogueStars.Rules.Core.StatMod(RogueStars.Rules.Core.StatId.Hp, 1_000_000));
                l.WormStats.Add(new RogueStars.Rules.Core.StatMod(RogueStars.Rules.Core.StatId.Atk, 100_000));
                l.WormStats.Add(new RogueStars.Rules.Core.StatMod(RogueStars.Rules.Core.StatId.Def, 10_000));
            });
            var c = _svc.Content;
            RunScreen.Planet = true;
            // every playable biome, a loop and a fixed path each (owner 2026-12-03: "gameplay should be 100% working on all maps,
            // regardless of whether the specific art package has already landed"); PLANET_QUICK: the first loop and level 4 only
            var levels = new System.Collections.Generic.List<int>();
            var seen = new System.Collections.Generic.HashSet<(string, BoardShape)>();
            int ready = c.Campaign.Biomes.Count(b => b.Ready);
            for (int n = 2; n <= 200 && seen.Count < ready * 2; n++)
            {
                var l = c.MainLevel(n);
                if (seen.Add((l.Biome, RunBoard.LevelShape(c, l)))) levels.Add(n);
            }
            if (Environment.GetEnvironmentVariable("PLANET_QUICK") != null)
                levels = new System.Collections.Generic.List<int> { 4, levels.First(n => RunBoard.LevelShape(c, c.MainLevel(n)) == BoardShape.Circular) };
            Debug.Log("[Planet] full runs on main " + string.Join(", ", levels));
            var failures = new System.Collections.Generic.List<string>();
            foreach (int n in levels)
            {
                var level = c.MainLevel(n);
                for (int k = 1; k <= n; k++) _svc.State.Run.Levels[c.MainLevelId(k)] = new LevelProgress { Cleared = k < n, Clears = k < n ? 1 : 0 };
                _svc.State.Wallet.Add(Currencies.Stamina, 500);
                _svc.State.Run.Active = null;
                Assert.That(_svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal }).Ok, Is.True);
                _app.Router.Push(new RunScreen());
                yield return Wait(1f);
                string runId = _svc.State.Run.Active.RunId;
                int steps = 0, waits = 0, rolls = 0;
                string end = null;
                float deadline = Time.realtimeSinceStartup + 900f;
                RunFx.Instant = Environment.GetEnvironmentVariable("PLANET_SLOW") == null; // the flow, not the motion (the encounters still start through the screen)
                while (steps < 400 && Time.realtimeSinceStartup < deadline)
                {
                    var run = _svc.State.Run.Active;
                    if (run == null || run.RunId != runId) { end = _svc.State.Run.LastSummary != null ? (_svc.State.Run.LastSummary.Won ? "won" : "lost") : "ended"; break; }
                    // battles and sheets: play them out like a tap through
                    if (_app.Router.Current is BattlePlaybackScreen b) { b.PlayAll(); b.Continue(); yield return null; continue; }
                    if (!(_app.Router.Current is RunScreen)) { yield return Wait(0.3f); if (!(_app.Router.Current is RunScreen) && !(_app.Router.Current is BattlePlaybackScreen)) _app.Router.Pop(); continue; }
                    var screen = (RunScreen)_app.Router.Current;
                    if (screen.Animating || _app.Session.InFlight > 0) { yield return null; continue; }
                    if (run.Phase == RunPhase.Encounter)
                    {
                        if (run.EncounterKind == "boss") { yield return Wait(WorldBoard.IntroLength * 0.8f); yield return Shot("boss_" + n + "_" + level.Biome); }
                        // the screen starts a boss / miniboss itself; give it a moment
                        float until = Time.realtimeSinceStartup + 4f + WorldBoard.IntroLength; // a boss waits for its dawn
                        while (Time.realtimeSinceStartup < until && _svc.State.Run.Active == run && run.Phase == RunPhase.Encounter && !(_app.Router.Current is BattlePlaybackScreen)) yield return null;
                        if (_svc.State.Run.Active == run && run.Phase == RunPhase.Encounter && !(_app.Router.Current is BattlePlaybackScreen))
                        {
                            waits++;
                            Debug.Log("[Planet] level " + n + ": " + run.EncounterKind + " encounter did not start by itself (roll " + run.Rolls + ")");
                            yield return Shot("stuck_" + n + "_" + waits);
                            _app.Session.Run(new RunEncounter());
                        }
                        continue;
                    }
                    Ui.Clear(_app.ModalLayer);
                    steps++;
                    if (run.Phase == RunPhase.AwaitRoll && rolls % 5 == 0)
                    {
                        yield return Wait(0.3f);
                        int bad = SlabOverlaps(screen, out float gap);
                        Debug.Log("[Planet] level " + n + " roll " + rolls + " pos " + run.Position + ": " + bad + " overlapping slabs, closest " + gap.ToString("0.00") + ", radius " + screen.World.GlobeRadius.ToString("0.0"));
                        if (bad > 0) failures.Add("level " + n + " roll " + rolls + ": " + bad + " overlapping slabs");
                        yield return Shot("run_" + n + "_roll" + rolls.ToString("00"));
                    }
                    if (run.Phase == RunPhase.AwaitRoll) { rolls++; _app.Session.Run(new RunRoll()); }
                    else _app.Session.Run(new RunAutoStep { Farming = true });
                    yield return null;
                }
                var last = _svc.State.Run.Active;
                Debug.Log("[Planet] level " + n + " (" + RunBoard.LevelShape(c, level) + "): " + (end ?? "NOT ENDED phase " + last?.Phase + " rolls " + last?.Rolls + " pos " + last?.Position + " boss tile " + last?.BossTile) + " after " + steps + " steps, " + rolls + " rolls, " + waits + " waiting encounters");
                yield return Shot("end_" + n);
                if (end == null) failures.Add("level " + n + " did not end");
                else if (end != "won") failures.Add("level " + n + " (" + level.Biome + "): the strong worm " + end);
                if (waits > 0) failures.Add("level " + n + ": " + waits + " encounters waited");
                while (_app.Router.Current is RunScreen || _app.Router.Current is BattlePlaybackScreen) { _app.Router.Pop(); yield return null; }
                Ui.Clear(_app.ModalLayer);
                yield return Wait(0.3f);
            }
            RunFx.Instant = false;
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        /// <summary>Pairs of visible tile slabs closer than 60% of a grid step (the path laid over itself), with the closest gap.</summary>
        private static int SlabOverlaps(RunScreen screen, out float closest)
        {
            closest = float.MaxValue;
            var root = screen.World.Root.transform.Find("GlobeTiles");
            if (root == null) return 0;
            var pts = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < root.childCount; i++) if (root.GetChild(i).gameObject.activeSelf) pts.Add(root.GetChild(i).localPosition);
            int bad = 0;
            for (int i = 0; i < pts.Count; i++)
                for (int j = i + 1; j < pts.Count; j++)
                {
                    float d = Vector3.Distance(pts[i], pts[j]);
                    closest = Mathf.Min(closest, d);
                    if (d < WorldBoard.GlobeCell * 0.6f) bad++;
                }
            return bad;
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
