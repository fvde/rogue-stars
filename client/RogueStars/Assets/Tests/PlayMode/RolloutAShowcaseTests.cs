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
using RogueStars.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Modular rollout A (docs/design/ui-modular-controls.md "Rollout A"): one combined sheet <c>sheet.png</c> of home, worm,
    /// battle HUD, run board HUD, shop, a dialog, settings and the control sheet (each 1080 x 2400, the sheet at a third), the
    /// full-size shots next to it, and "[rollout-stats]" (UnityStats SetPass / draw calls after one UI camera render) for home
    /// and battle. Explicit (<c>-testFilter RolloutAShowcaseTests</c>, needs graphics: run WITHOUT -nographics); writes to
    /// <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/rolloutA.
    /// </summary>
    [Explicit("renders the modular rollout sheet; run with -testFilter RolloutAShowcaseTests")]
    public sealed class RolloutAShowcaseTests
    {
        private const int W = 1080, H = 2400, Div = 3;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;
        private readonly List<(string name, Color32[] px)> _panels = new List<(string, Color32[])>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Sheet()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "rolloutA_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_rolloutA", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "rolloutA"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.6f);
            var c = _svc.Content;
            RunScreen.BoardSpeed = 1;
            var S = _svc.State;

            _svc.DevGrantStarterKit();
            var defs = new List<string>(c.PartsConfig.Defs.Keys);
            defs.Sort(string.CompareOrdinal);
            var grants = new List<Reward>();
            for (int i = 0; i < defs.Count; i++) grants.Add(new Reward(RewardKinds.Part, defs[i], 1 + i % 2, i % 5));
            _svc.DevGrant(grants);
            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
                foreach (var uid in PartsSystem.SortedPartUids(S))
                    if (!PartsSystem.IsEquipped(S, uid) && _svc.ExecuteNow(new PartEquip { Uid = uid, Slot = slot }).Ok) break;
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            _svc.Refresh(_ => { });
            S = _svc.State;
            S.Counters[Requirements.MainLevelCounter] = 12;
            for (int i = 1; i <= 12; i++) S.Run.Levels[c.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            foreach (var f in c.FeatureOrder) { S.Onboarding.Unlocked[f.Id] = T0; S.Onboarding.Celebrated.Add(f.Id); }

            // home
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            yield return Wait(1.0f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("home");
            LogStats("home");

            // worm
            _app.Open("worm");
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("worm");

            // battle HUD
            var run = FreshRun(c, 12);
            var skills = FiringSkills(c, 7);
            var battle = SkillBattle(c, skills, new[] { "ember_imp", "magma_slug" });
            var ctx = BattleHudContext.FromRun(run, c);
            ctx.Skills = skills;
            ctx.Levels = new Dictionary<string, int>();
            for (int i = 0; i < skills.Count; i++) ctx.Levels[skills[i]] = 1 + i % 3;
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            var playback = new BattlePlaybackScreen(battle, ctx);
            _app.Router.Push(playback);
            yield return Wait(2.0f);
            yield return Shot("battle");
            LogStats("battle");
            playback.PlayAll();
            playback.Continue();
            yield return Wait(0.2f);

            // run board HUD
            FreshRun(c, 12);
            SkillTooltip.Close();
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            var rs = new RunScreen();
            _app.Router.Push(rs);
            rs.SkipCoach();
            yield return Wait(1.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("board");
            LogStats("board");
            if (S.Run.Active != null) _svc.ExecuteNow(new RunAbandon());

            // shop
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            _app.Open("shop");
            yield return Wait(0.8f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("shop");

            // a dialog over home
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.4f);
            Ui.Clear(_app.ModalLayer);
            KitV2.Confirm(_app.ModalLayer, "Reset progress?", "This deletes your local save. Diamonds bought stay on your account.", "Reset", () => { });
            yield return Wait(0.6f);
            yield return Shot("dialog");

            // settings
            Ui.Clear(_app.ModalLayer);
            _app.Open("settings");
            yield return Wait(0.6f);
            yield return Shot("settings");

            // control sheet
            Ui.Clear(_app.ModalLayer);
            BuildControlSheet(_app.ModalLayer);
            yield return Wait(0.6f);
            yield return Shot("controls");
            LogStats("controls");
            Ui.Clear(_app.ModalLayer);

            WriteSheet();
        }

        // ---- control sheet -------------------------------------------------------------------------------------------

        private static void BuildControlSheet(Transform layer)
        {
            var bg = Ui.Panel(layer, new Color32(0x26, 0x2E, 0x45, 0xFF), "Sheet");
            Ui.Stretch(bg.rectTransform);
            var col = Ui.Column(bg.transform, 10, 20, null, "Col");
            Ui.Stretch(col);
            col.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            KitLabel.Label(col, "Shared builders (rollout A)", 40, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Title");
            // Ui.Button by colour, Kit.Button tones, disabled, KitV2 styles
            var r1 = Row(col, 96);
            Ui.Button(r1, "Ui.Button", null, null, 250, 90);
            Ui.Button(r1, "Accent", null, Theme.Accent, 200, 90);
            Ui.Button(r1, "Bad", null, Theme.Bad, 160, 90);
            Ui.Button(r1, "Good", null, Theme.Good, 180, 90);
            Ui.Button(r1, "Off", null, null, 150, 90, false);
            var r2 = Row(col, 96);
            foreach (KitButtonStyle st in System.Enum.GetValues(typeof(KitButtonStyle)))
                KitV2.Button(r2, st.ToString().Substring(0, 4), null, st, 160, 90, true, 32);
            var pair = KitV2.ButtonPair(col, "Confirm", null, "Cancel", null);
            Ui.Size(pair, -1, KitV2.ButtonHeight, 1, 0);
            var tabs = Ui.TabBar(col, new[] { "Parts", "Levels", "Stats" }, 0, _ => { });
            Ui.Size((RectTransform)tabs.Buttons[0].transform.parent, -1, 84, 1, 0);
            // round buttons + toggles
            var r3 = Row(col, 100);
            KitV2.BackButton(r3, null, 96);
            KitV2.HelpButton(r3, null, 96);
            KitV2.CloseButton(r3, null, 96);
            KitV2.RoundButton(r3, null, "7", null, 96);
            KitV2.Toggle(r3, "Music", true, null);
            KitV2.Checkbox(r3, "Hints", false, null);
            // bars: Ui.Bar by colour, KitV2.ProgressBar with the icon slot
            Ui.Bar(col, 0.62f, Theme.Good, "62 / 100", 40);
            Ui.Bar(col, 0.25f, Theme.Bad, "HP", 40);
            KitV2.ProgressBar(col, 0.4f, "4 / 10", "hp_rage_yellow", 52, KitV2.CurrencyIcon(RogueStars.Rules.Core.Currencies.Stamina));
            // tiles: reward slots by rarity and state
            var r4 = Row(col, 150);
            for (int r = 0; r < 5; r++) KitV2.RewardSlot(r4, null, "x" + (r + 1), 140, r, r == 3 ? "claimed" : r == 4 ? "locked" : "open");
            var r5 = Row(col, 110);
            Ui.Chip(r5, "Chip", Theme.Panel, Theme.Text);
            Ui.Label(r5, "Ui.Label body ★ ✓ →", Theme.FontNormal);
            Ui.Display(r5, "Display 42", Theme.FontLarge);
            ExtraRows(col);
        }

        private static RectTransform Row(Transform parent, float h)
        {
            var row = Ui.Row(parent, h, 16);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            hl.childAlignment = TextAnchor.MiddleLeft;
            return row;
        }

        /// <summary>The rollout's new pieces (modular bars, tiles); filled in with the bars / tiles step.</summary>
        private static void ExtraRows(RectTransform col) => TilesAndBars(col);

        /// <summary>The tile / bar package: the five fills (+ shield behind health, 0 %, a tiny value), the season bar, the six tiles and a tile button.</summary>
        internal static void TilesAndBars(RectTransform col)
        {
            foreach (var (fill, v, label) in new[] { (RSFill.Health, 0.72f, "720 / 1000"), (RSFill.Shield, 0.4f, "Shield"), (RSFill.Rage, 1f, "Rage"), (RSFill.Xp, 0.02f, "2 %"), (RSFill.Season, 0f, "0 / 100") })
            {
                var holder = Ui.Rect(col, "Bar" + fill);
                Ui.Size(holder, -1, 44, 1, 0);
                RSControls.Bar(holder, fill, v, label);
            }
            var hs = Ui.Rect(col, "BarHealthShield");
            Ui.Size(hs, -1, 44, 1, 0);
            var both = RSControls.Bar(hs, RSFill.Health, 0.5f, "HP + shield");
            both?.SetSecondary(0.8f);
            var season = Ui.Rect(col, "SeasonBar");
            Ui.Size(season, -1, 56, 1, 0);
            RSControls.Bar(season, RSFill.Season, 0.35f, "35 / 100", true);
            var tiles = Row(col, 150);
            foreach (RSTile t in System.Enum.GetValues(typeof(RSTile)))
            {
                var r = Ui.Rect(tiles, "Tile" + t);
                Ui.Size(r, 140, 140, 0, 0);
                RSControls.ApplyTile(r.gameObject.AddComponent<Image>(), t);
            }
            var tb = RSControls.Tile(tiles, RSTile.Epic, RSControls.Theme.Symbol("star"), 140, null, "TileButton");
            if (tb != null) tb.Selected = true;
        }

        // ---- run helpers ---------------------------------------------------------------------------------------------

        private ActiveRun FreshRun(ContentDb c, int levelNumber)
        {
            if (_svc.State.Run.Active != null) _svc.ExecuteNow(new RunAbandon());
            var level = c.MainLevel(levelNumber);
            _svc.State.Wallet.Add(Currencies.Stamina, 200);
            var r = _svc.ExecuteNow(new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Normal });
            Assert.That(r.Ok, Is.True, r.Error);
            var run = _svc.State.Run.Active;
            run.RunStats.Add(new StatMod(StatId.Hp, 0, 400));
            run.RunStats.Add(new StatMod(StatId.Atk, 0, 300));
            run.Coins = 291;
            return run;
        }

        private static List<string> FiringSkills(ContentDb c, int count)
        {
            var list = new List<string>();
            var families = new HashSet<SkillFamily>();
            foreach (var s in c.Skills.Values.OrderBy(x => x.Id, StringComparer.Ordinal))
            {
                if (list.Count >= count) break;
                if (s.Source != SkillSource.Run || !s.Draftable || s.RequiresFamilyCount > 0 || s.Requires.Count > 0) continue;
                if (s.Triggers == null || s.Triggers.Count == 0) continue;
                if (list.Contains(s.Id) || families.Contains(s.Family) && list.Count < 4) continue;
                families.Add(s.Family);
                list.Add(s.Id);
            }
            return list;
        }

        private static BattleResult SkillBattle(ContentDb c, List<string> skills, string[] enemies)
        {
            var setup = new BattleSetup { RoundCap = 12 };
            var lo = new CombatLoadout { MountId = "skiff" };
            lo.WormStats.Add(new StatMod(StatId.Hp, 4000)).Add(new StatMod(StatId.Atk, 90)).Add(new StatMod(StatId.Speed, 100)).Add(new StatMod(StatId.CritChance, 25));
            int k = 0;
            foreach (var id in c.AlienTypes.Keys.OrderBy(x => x, StringComparer.Ordinal)) { if (k++ >= 2) break; lo.Aliens.Add(new CombatAlien { AlienTypeId = id, Name = id }); }
            setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, skills));
            foreach (var e in enemies) setup.Enemy.Add(BattleSimulator.BuildEnemy(c, e, 4));
            return BattleSimulator.Simulate(setup, c, new Rng(5));
        }

        // ---- capture -------------------------------------------------------------------------------------------------

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("ShowcaseCamera");
            _cam = go.AddComponent<Camera>();
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.orthographic = true;
            _cam.cullingMask = ~(1 << World.WorldBoard.Layer);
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
            if (_app.Router.Current is RunScreen run && run.World != null && run.World.Cam.enabled) run.World.Cam.Render();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_shots, name + ".png"), _tex.EncodeToPNG());
            _panels.Add((name, Shrink(_tex.GetPixels32())));
        }

        private static Color32[] Shrink(Color32[] src)
        {
            int w = W / Div, h = H / Div, n = Div * Div;
            var dst = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int dy = 0; dy < Div; dy++)
                        for (int dx = 0; dx < Div; dx++)
                        {
                            var p = src[(y * Div + dy) * W + x * Div + dx];
                            r += p.r; g += p.g; b += p.b;
                        }
                    dst[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
                }
            return dst;
        }

        private void WriteSheet()
        {
            int w = W / Div, h = H / Div, gap = 8, cols = 4, rows = (_panels.Count + cols - 1) / cols;
            int sw = cols * w + (cols + 1) * gap, sh = rows * h + (rows + 1) * gap;
            var sheet = new Texture2D(sw, sh, TextureFormat.RGB24, false);
            var fill = new Color32[sw * sh];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(24, 24, 32, 255);
            sheet.SetPixels32(fill);
            for (int i = 0; i < _panels.Count; i++)
            {
                int cx = i % cols, cy = i / cols;
                int x = gap + cx * (w + gap), y = sh - (gap + cy * (h + gap)) - h;
                sheet.SetPixels32(x, y, w, h, _panels[i].px);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(_shots, "sheet.png"), sheet.EncodeToPNG());
            Debug.Log("[rollout-sheet] " + string.Join(", ", _panels.Select(p => p.name)) + " -> " + Path.Combine(_shots, "sheet.png"));
            UnityEngine.Object.Destroy(sheet);
        }

        private void LogStats(string what)
        {
#if UNITY_EDITOR
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            Debug.Log("[rollout-stats] " + what + ": setpass " + UnityEditor.UnityStats.setPassCalls
                      + ", draw calls " + UnityEditor.UnityStats.drawCalls);
#endif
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
