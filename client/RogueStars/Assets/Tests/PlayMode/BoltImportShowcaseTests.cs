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
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The bolt / ore / kit-bits import of 2026-11-28 at 1080 × 2340: the home top bar and START cost (the blue stamina bolt),
    /// the portals header, a reward list with stamina and ore (the shop behind it), the worm screen (white slot glyphs on the
    /// part tiles' slot badges, empty slots, locked pips) and the mounts screen plus a battle with the Rift Racer. Explicit
    /// (<c>-testFilter BoltImportShowcaseTests</c>); writes to $ROGUESTARS_SHOTS_DIR. Needs a graphics device: run WITHOUT -nographics.
    /// </summary>
    [Explicit("renders the bolt / ore import screenshots; run with -testFilter BoltImportShowcaseTests")]
    public sealed class BoltImportShowcaseTests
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
            _dir = Path.Combine(Application.temporaryCachePath, "bolt_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_bolt", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "bolt"));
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
            foreach (var m in new[] { "mount_rift_racer", "mount_aegis_walker", "mount_frost_frigate" }) s.Mounts.Owned[m] = new MountEntry { Stars = 3, Level = 10 };
            s.Mounts.Active = "mount_rift_racer";
            _svc.DevGrant(new[] { Reward.Cur(Currencies.Ore, 48_000), Reward.Cur(Currencies.Diamonds, 640) });
            // the worm: head, body, legs worn (slot badges), tail and arms left empty (empty-slot glyphs)
            foreach (var slot in new List<PartSlot>(s.Parts.Equipped.Keys)) _svc.ExecuteNow(new PartUnequip { Slot = slot });
            string Give(string def, PartRarity r, int lv)
            {
                var before = new HashSet<string>(s.Parts.Items.Keys);
                _svc.DevGrant(new[] { new Reward(RewardKinds.Part, def, 1, (int)r) });
                foreach (var k in s.Parts.Items.Keys)
                    if (!before.Contains(k)) { s.Parts.Items[k].Level = lv; return k; }
                return null;
            }
            _svc.ExecuteNow(new PartEquip { Uid = Give("l_head_keen", PartRarity.Legendary, 12), Slot = PartSlot.Head });
            _svc.ExecuteNow(new PartEquip { Uid = Give("e_legs_swift", PartRarity.Epic, 8), Slot = PartSlot.Legs });
            _svc.ExecuteNow(new PartEquip { Uid = Give("r_body_guard", PartRarity.Rare, 4), Slot = PartSlot.Body });
            Give("e_tail_fury", PartRarity.Epic, 5); Give("c_tail_strike", PartRarity.Common, 3); Give("r_arm_strike", PartRarity.Rare, 2);
            Give("c_head_swift", PartRarity.Common, 1); Give("c_legs_guard", PartRarity.Common, 1);
            _svc.Refresh(_ => { });

            // 1. home: top bar (stamina pill) and START with its stamina cost
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.8f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bolt_01_home_topbar_start");

            // 2. portals header (stamina)
            _app.Router.Reset(new HubScreen());
            _app.Open("portals");
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bolt_02_portals");

            // 3. a reward list with stamina and ore (reward slots + list rows) over the shop
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new ShopScreen());
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            RewardList();
            yield return Wait(0.2f);
            yield return Shot("bolt_03_rewards_shop");

            // 4. the worm parts screen: slot badges, empty slots, locked pips
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            _app.Open("worm");
            yield return Wait(0.6f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bolt_04_worm_parts");

            // 5. mounts: the screen and a battle on the Rift Racer
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(new MountsScreen());
            yield return Wait(0.5f);
            Ui.Clear(_app.ModalLayer);
            yield return Shot("bolt_05_mounts");
            var lo = new CombatLoadout { DisplayName = "Wiggles", MountId = "mount_rift_racer" };
            lo.WormStats.Add(new StatMod(StatId.Hp, 4000)).Add(new StatMod(StatId.Atk, 160)).Add(new StatMod(StatId.Speed, 100));
            var setup = new BattleSetup { RoundCap = 12 };
            setup.Player.AddRange(BattleSimulator.BuildPlayerSide(lo, c, new[] { "combo_opening", "sig_combo", "gen_power" }));
            setup.Enemy.Add(BattleSimulator.BuildEnemy(c, "magma_slug", 3, 0, 300));
            var battle = BattleSimulator.Simulate(setup, c, new Rng(5UL));
            var play = new BattlePlaybackScreen(battle);
            _app.Router.Reset(new HubScreen());
            _app.Router.Push(play);
            yield return Wait(0.3f);
            play.PlaySteps(Math.Min(2, battle.Log.Count - 1));
            yield return Wait(0.6f);
            yield return Shot("bolt_06_battle_rift_racer");
        }

        /// <summary>A panel of reward slots and list rows (stamina, ore, diamonds) the way the passes / summon lists draw them.</summary>
        private void RewardList()
        {
            var panel = Ui.Panel(_app.ModalLayer, new Color(0.07f, 0.06f, 0.14f, 1f), "BoltRewards");
            var rt = panel.rectTransform;
            rt.anchorMin = new Vector2(0.06f, 0.36f); rt.anchorMax = new Vector2(0.94f, 0.66f); rt.offsetMin = rt.offsetMax = Vector2.zero;
            var row = Ui.Rect(panel.transform, "Slots");
            row.anchorMin = new Vector2(0, 0.5f); row.anchorMax = new Vector2(1, 1); row.offsetMin = new Vector2(24, 0); row.offsetMax = new Vector2(-24, -24);
            var h = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            h.spacing = 24; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = h.childControlHeight = false;
            var rewards = new[] { Reward.Cur(Currencies.Stamina, 20), Reward.Cur(Currencies.Ore, 5000), Reward.Cur(Currencies.Diamonds, 50) };
            foreach (var r in rewards) Kit.RewardSlot(row, SummonArt.RewardIcon(r), "×" + Fmt.Num(r.Amount), 200, "open", null, "Slot:" + r.Id);
            var list = Ui.Rect(panel.transform, "Rows");
            list.anchorMin = new Vector2(0, 0); list.anchorMax = new Vector2(1, 0.5f); list.offsetMin = new Vector2(40, 24); list.offsetMax = new Vector2(-40, 0);
            var v = list.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            v.spacing = 10; v.childControlWidth = true; v.childControlHeight = false; v.childForceExpandHeight = false;
            foreach (var cur in new[] { Currencies.Stamina, Currencies.Ore })
            {
                var line = Ui.Rect(list, "Row:" + cur);
                line.sizeDelta = new Vector2(0, 90);
                var icon = Ui.Panel(line, Color.white, "Icon");
                icon.sprite = SummonArt.Icon(SummonArt.IconOfCurrency(cur)); icon.preserveAspect = true;
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, 0.5f); icon.rectTransform.sizeDelta = new Vector2(80, 80); icon.rectTransform.anchoredPosition = new Vector2(50, 0);
                var t = Kit.Title(line, Fmt.CurrencyName(cur) + "  +" + (cur == Currencies.Stamina ? "20" : "5,000"), 44, Color.white, TextAnchor.MiddleLeft, "Text");
                t.rectTransform.anchorMin = new Vector2(0, 0); t.rectTransform.anchorMax = new Vector2(1, 1); t.rectTransform.offsetMin = new Vector2(110, 0); t.rectTransform.offsetMax = Vector2.zero;
            }
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("BoltCamera");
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
