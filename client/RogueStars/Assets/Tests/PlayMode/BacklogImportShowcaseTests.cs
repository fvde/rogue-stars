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
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The backlog art import of 2026-11-28 at 1080 × 2340: the home rails and quick band (offer, mail, invasion / events, map,
    /// Dark Side), the heroes and mounts cards on the worm stage, each of the four mounts in battle with skill tiles of the
    /// v3 icons, the aliens stage, the laboratory wall, the shop (menu backdrop, crate / schematic pulls), the worm screen's
    /// currencies and feature band. Explicit (<c>-testFilter BacklogImportShowcaseTests</c>); writes to $ROGUESTARS_SHOTS_DIR.
    /// Needs a graphics device: run WITHOUT -nographics.
    /// </summary>
    [Explicit("renders the backlog art-import screenshots; run with -testFilter BacklogImportShowcaseTests")]
    public sealed class BacklogImportShowcaseTests
    {
        private const int W = 1080, H = 2340;
        private const long T0 = 1_772_452_800_000L;
        private static readonly string[] Mounts = { "mount_aegis_walker", "mount_frost_frigate", "mount_magma_barge", "mount_scout_saucer" };
        /// <summary>Skills shown as battle tiles (v3 icons; the second battle shows another set).</summary>
        private static readonly string[][] Skills =
        {
            new[] { "sig_combo", "gen_power", "crit_keen", "combo_momentum", "mythic_borrowed_time", "ice_shard" },
            new[] { "sig_lightning", "light_thunderclap", "poison_critical", "bleed_hemorrhage", "gen_vampire", "mythic_overkill" },
            new[] { "sig_time", "time_paradox", "fire_ember", "counter_riposte", "alien_rally", "gen_wealth" },
            new[] { "sig_combo", "combo_flurry", "crit_brutal", "gen_swift", "mythic_loop", "ice_cold_snap" },
        };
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
            _dir = Path.Combine(Application.temporaryCachePath, "backlog_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_backlog", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "backlog"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.3f);

            var c = _svc.Content;
            var s = _svc.State;
            _svc.DevGrantStarterKit();
            s.Counters[Requirements.MainLevelCounter] = 12;
            for (int i = 1; i <= 12; i++) s.Run.Levels[c.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            s.Flags.Add(Features.DevUnlockAllFlag);
            foreach (var f in c.FeatureDefs.Keys) s.Onboarding.Celebrated.Add(f);
            s.Heroes.Owned["hero_star_knight"] = new HeroEntry { Stars = 5, Level = 30 };
            s.Heroes.Owned["hero_chef"] = new HeroEntry { Stars = 3, Level = 12 };
            s.Heroes.Equipped = "hero_star_knight";
            foreach (var m in Mounts) s.Mounts.Owned[m] = new MountEntry { Stars = 3, Level = 10 };
            s.Mounts.Active = "mount_aegis_walker";
            foreach (var cur in new[] { Currencies.GearCores, Currencies.HeroXp, Currencies.BurrowKeys, Currencies.ArenaMedals, Currencies.GuildMarks, Currencies.PartTokens, Currencies.BlueprintTokens })
                s.Wallet.Add(cur, 1234);
            foreach (var id in c.AlienTypes.Keys.Take(3)) { s.Aliens.Owned[id] = new OwnedAlien { TypeId = id, Stars = 1 }; s.Aliens.Squad.Add(id); }
            _svc.Refresh(_ => { });

            // 1. home: rails and quick band
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.8f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bl_01_home");

            // 2. heroes / mounts cards on the worm stage
            _app.Router.Push(new HeroesScreen());
            yield return Wait(0.4f);
            yield return Shot("bl_02_heroes");
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new MountsScreen());
            yield return Wait(0.4f);
            yield return Shot("bl_03_mounts");

            // 3. the worm screen (feature band mount icon, currencies)
            _app.Router.Reset(new HubScreen());
            _app.Open("worm");
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bl_04_worm");

            // 4. aliens stage, laboratory wall, shop (menu backdrop, pulls)
            _app.Router.Reset(new HubScreen());
            _app.Open("aliens");
            yield return Wait(1.0f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bl_05_aliens");
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new LaboratoryScreen());
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bl_06_lab");
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new MailScreen());
            yield return Wait(0.5f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bl_07_menu_backdrop_mail");
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new ShopScreen());
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bl_08_shop");

            // 5. a battle per mount, with skill tiles
            for (int k = 0; k < Mounts.Length; k++)
            {
                var lo = new CombatLoadout { DisplayName = "Wiggles", MountId = Mounts[k], HeroId = "hero_star_knight" };
                lo.WormStats.Add(new StatMod(StatId.Hp, 4000)).Add(new StatMod(StatId.Atk, 160)).Add(new StatMod(StatId.Speed, 100));
                var setup = new BattleSetup { RoundCap = 12 };
                setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, Skills[k]));
                setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "magma_slug", 3, 0, 300));
                setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "ash_wraith", 3, 0, 300));
                var battle = BattleSimulator.Simulate(setup, c, new Rng(5UL));
                var play = new BattlePlaybackScreen(battle);
                _app.Router.Reset(new HubScreen());
                _app.Router.Push(play);
                yield return Wait(0.3f);
                play.PlaySteps(Math.Min(3, battle.Log.Count - 1));
                yield return Wait(0.6f);
                yield return Shot("bl_1" + k + "_battle_" + Mounts[k]);
            }
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("BacklogCamera");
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
