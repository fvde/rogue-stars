using System.Linq;
using UnityEngine.UI;
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// The owner's battle backgrounds (2026-12-02): lava and gas giant, side (regular / miniboss) and boss layouts, with the worm,
    /// three aliens and three enemies (or a boss with two allies) on the placement anchors of BattleLayouts. Explicit
    /// (<c>-testFilter BattleLayoutShowcaseTests</c>); needs a graphics device (no -nographics).
    /// </summary>
    [Explicit("renders the battle layout screenshots; run with -testFilter BattleLayoutShowcaseTests")]
    public sealed class BattleLayoutShowcaseTests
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
            _dir = Path.Combine(Application.temporaryCachePath, "battle_layouts_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_battle_layouts", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "battle-layouts"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);

            _svc.DevGrantStarterKit();
            var c = _svc.Content;
            const int Reach = 220; // every biome's first level is inside it
            _svc.State.Counters[Requirements.MainLevelCounter] = Reach;
            for (int i = 1; i <= Reach; i++) _svc.State.Run.Levels[c.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            _svc.Refresh(_ => { });

            var only = Environment.GetEnvironmentVariable("ROGUESTARS_BIOMES");
            var biomes = !string.IsNullOrEmpty(only) ? only.Split(',') : c.Campaign.Biomes.ConvertAll(b => b.Id).ToArray();
            foreach (var biome in biomes)
            {
                int n = -1;
                for (int i = 1; i <= Reach && n < 0; i++) if (c.MainLevel(i).Biome == biome) n = i;
                if (n < 0) continue; // not in the rotation yet (CampaignBiomeDef.Ready): its arena waits for it
                var level = c.MainLevel(n);
                var start = _svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal });
                Assert.That(start.Ok, Is.True, start.Error);
                var roster = c.BiomeRoster(c.CampaignBiomeById(biome));
                var e = roster.Enemies;
                foreach (bool boss in new[] { false, true })
                {
                    var enemies = boss ? new[] { roster.Bosses[0], e[0], e[1 % e.Count] } : new[] { e[0], e[1 % e.Count], roster.Elites.Count > 0 ? roster.Elites[0] : e[2 % e.Count] };
                    var playback = new BattlePlaybackScreen(Fight(c, enemies));
                    _app.Router.Push(playback);
                    yield return Wait(0.3f);
                    Assert.That(playback.LayoutId, Is.EqualTo("battle_" + biome + (boss ? "_boss" : "_side")));
                    yield return Shot(playback.LayoutId + "_a");
                    // mid-fight: the shared effect tiles on the worm and the enemies, then one tile's tooltip (owner 2026-12-04)
                    yield return Wait(6f);
                    yield return Shot(playback.LayoutId + "_mid");
                    var tile = playback.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name.StartsWith("Effect:status:")) ??
                               playback.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name.StartsWith("Effect:"));
                    if (tile != null) { tile.onClick.Invoke(); yield return Wait(0.3f); yield return Shot(playback.LayoutId + "_tip"); RogueStars.Client.Screens.EffectTooltip.Close(); }
                    // an alien's tooltip on a tap (owner 2026-12-05: aliens, mount and hero skin are tappable in battle)
                    var unit = playback.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(x => x.name.StartsWith("Tip:"));
                    Assert.That(unit, Is.Not.Null, "a tappable unit");
                    unit.onClick.Invoke(); yield return Wait(0.3f); yield return Shot(playback.LayoutId + "_unit_tip"); RogueStars.Client.Screens.ItemTip.Hide(_app.ModalLayer);
                    playback.PlayAll();
                    playback.Continue();
                    yield return Wait(0.3f);
                }
                _svc.ExecuteNow(new RunAbandon());
                _app.Router.Reset(new HubScreen());
                yield return Wait(0.2f);
            }
            // an Arena duel (owner 2026-12-03): the opponent's worm and aliens mirror the player's on the Star Arena
            {
                _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
                _svc.State.Wallet.Add(Currencies.ArenaTickets, 5);
                RogueStars.Client.Services.ArenaFightOutcome duel = null;
                _svc.ArenaOpponents(r => _svc.ArenaFight(r.Value[0].PlayerId, f => duel = f.Value));
                var playback = new BattlePlaybackScreen(duel.Log, ArenaScreen.ArenaSkills(duel.Log));
                _app.Router.Push(playback);
                yield return Wait(0.3f);
                yield return Shot("battle_star_arena_pvp_a");
                yield return Wait(2.0f);
                yield return Shot("battle_star_arena_pvp_b");
                playback.PlayAll();
                playback.Continue();
                yield return Wait(0.3f);
            }
            // a fight outside the regular levels: the Deep Space
            foreach (bool boss in new[] { false, true })
            {
                var r0 = c.BiomeRoster(c.Campaign.Biomes[0]);
                var enemies = boss ? new[] { r0.Bosses[0], r0.Enemies[0], r0.Enemies[1 % r0.Enemies.Count] } : new[] { r0.Enemies[0], r0.Enemies[1 % r0.Enemies.Count], r0.Enemies[2 % r0.Enemies.Count] };
                var playback = new BattlePlaybackScreen(Fight(c, enemies));
                _app.Router.Push(playback);
                yield return Wait(0.3f);
                Assert.That(playback.LayoutId, Is.EqualTo("battle_deep_space" + (boss ? "_boss" : "_side")));
                yield return Shot(playback.LayoutId + "_a");
                playback.PlayAll();
                playback.Continue();
                yield return Wait(0.3f);
            }
        }

        private static BattleResult Fight(ContentDb c, params string[] enemies)
        {
            var setup = new BattleSetup { RoundCap = 12 };
            var lo = new CombatLoadout { MountId = "skiff" };
            lo.WormStats.Add(new StatMod(StatId.Hp, 50000)).Add(new StatMod(StatId.Atk, 90)).Add(new StatMod(StatId.Speed, 100));
            foreach (var (type, name) in new[] { ("alien_blorp", "Blorp"), ("alien_emberkit", "Emberkit"), ("alien_glimmerfly", "Glimmerfly") })
            {
                var alien = new CombatAlien { AlienTypeId = type, Name = name };
                alien.Stats.Add(new StatMod(StatId.Hp, 4000)).Add(new StatMod(StatId.Atk, 40));
                lo.Aliens.Add(alien);
            }
            setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, new List<string>()));
            foreach (var e in enemies) setup.Enemy.Add(BattleSimulator.BuildEnemy(c, e, 4));
            return BattleSimulator.Simulate(setup, c, new Rng(5));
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
            BattlePlaybackScreen.Instant = false;
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            if (_rt != null) _rt.Release();
            try { if (_dir != null) Directory.Delete(_dir, true); } catch (IOException) { }
        }
    }
}
