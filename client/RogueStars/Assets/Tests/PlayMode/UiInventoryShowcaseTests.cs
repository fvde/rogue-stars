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
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The kit v2 migration inventory (docs/design/ui-kit-v2-migration.md) at 1080 x 2400: every navigable screen
    /// (<see cref="ScreenCatalog"/>, its sub tabs and its scrolled end), the screens outside the catalog (summon pass /
    /// exchange, reactor, unlock replay) and the app's shared popups and feedback (profile, resources, currency explainer,
    /// stamina, help topics, tip, banner, error, pull reveal). Explicit (<c>-testFilter UiInventoryShowcaseTests</c>, needs
    /// graphics: run WITHOUT -nographics); <c>$ROGUESTARS_SHOTS_ONLY</c> picks groups (screens, extra, popups); writes to
    /// <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/inventory.
    /// </summary>
    [Explicit("renders the kit v2 migration inventory screenshots; run with -testFilter UiInventoryShowcaseTests")]
    public sealed class UiInventoryShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots, _only;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private GameState S => _svc.State;
        private ContentDb C => _svc.Content;
        private bool Want(string g) => string.IsNullOrEmpty(_only) || _only.Split(',').Contains(g);

        [UnityTest, Timeout(1800000)]
        public IEnumerator Inventory()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _only = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_ONLY");
            _dir = Path.Combine(Application.temporaryCachePath, "inventory_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_inventory", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "inventory"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);

            // a mid-game player: every feature, a populated inventory, aliens, a met story character
            _svc.DevGrantStarterKit();
            S.Counters[Requirements.MainLevelCounter] = 30;
            for (int i = 1; i <= 30; i++) S.Run.Levels[C.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            S.Flags.Add(Features.DevUnlockAllFlag);
            _svc.Refresh(_ => { });
            foreach (var id in S.Onboarding.Unlocked.Keys.ToList()) S.Onboarding.Celebrated.Add(id);
            var defs = new List<string>(C.PartsConfig.Defs.Keys);
            defs.Sort(string.CompareOrdinal);
            var grants = new List<Reward>();
            for (int i = 0; i < defs.Count; i++) grants.Add(new Reward(RewardKinds.Part, defs[i], 1 + i % 2, i % 5));
            var aliens = new List<string>(C.AlienTypes.Keys);
            aliens.Sort(string.CompareOrdinal);
            for (int i = 0; i < aliens.Count && i < 8; i++) grants.Add(new Reward(RewardKinds.Alien, aliens[i], 1 + i % 3));
            grants.Add(Reward.Cur(Currencies.Diamonds, 2400));
            grants.Add(Reward.Cur(Currencies.Ore, 5000));
            _svc.DevGrant(grants);
            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
                foreach (var uid in PartsSystem.SortedPartUids(S))
                    if (!PartsSystem.IsEquipped(S, uid) && _svc.ExecuteNow(new PartEquip { Uid = uid, Slot = slot }).Ok) break;
            _svc.ExecuteNow(new WormLevelUp { Levels = 10 });
            S.RunQuests.Encounters = Math.Max(1, S.RunQuests.Encounters);
            _svc.Refresh(_ => { });

            if (Want("screens"))
            {
                foreach (var e in ScreenCatalog.All)
                {
                    if (e.Id == "signals" || e.Placeholder) continue;
                    yield return OpenScreen(e.Id);
                    yield return Shot("inv_" + e.Id);
                    yield return ScrollEnd();
                    yield return Shot("inv_" + e.Id + "_end");
                    // the screen's own sub tabs (not the bottom nav)
                    var labels = SubTabs();
                    for (int i = 1; i < labels.Count && i < 6; i++)
                    {
                        yield return OpenScreen(e.Id);
                        if (!ClickNamed(_app.Router.Current.Root, "Tab:" + labels[i])) continue;
                        yield return Wait(0.6f);
                        yield return Shot("inv_" + e.Id + "_tab_" + Slug(labels[i]));
                    }
                }
            }

            if (Want("extra"))
            {
                foreach (var (screen, shot) in new (Func<UiScreen>, string)[]
                {
                    (() => new SummonPassScreen(), "inv_x_summon_pass"),
                    (() => new SummonExchangeScreen(), "inv_x_summon_exchange"),
                    (() => new ReactorScreen(), "inv_x_reactor"),
                    (() => UnlockScreen.Replay(Features.Laboratory), "inv_x_unlock_replay"),
                })
                {
                    Ui.Clear(_app.ModalLayer);
                    _app.Router.Reset(new HubScreen());
                    yield return Wait(0.2f);
                    _app.Router.Push(screen());
                    yield return Wait(0.9f);
                    yield return Shot(shot);
                }
            }

            if (Want("popups"))
            {
                yield return Popup("inv_p_profile", () => _app.Bar.ShowProfile());
                yield return Popup("inv_p_resources", () => _app.Bar.ShowDetails());
                yield return Popup("inv_p_currency", () => _app.Bar.ShowCurrency(Currencies.Diamonds));
                yield return Popup("inv_p_stamina", () => StaminaModal.Show(_app.Router.Current, _app));
                yield return OpenScreen("worm");
                _app.Router.Current.ShowIntro();
                yield return Wait(0.6f);
                yield return Shot("inv_p_help_topics");
                yield return Popup("inv_p_tip", () => _app.Feedback.Tip("Arena unlocks at level 35"));
                yield return Popup("inv_p_banner", () => _app.Feedback.Banner("LEVEL UP!", Theme.Good, "Worm level 12"));
                yield return Popup("inv_p_error", () => _app.Feedback.Error("Not enough Ore"));
                yield return Popup("inv_p_reveal", () => PullReveal.Show(_app.ModalLayer, PullReveal.FromRewards(new[]
                {
                    Reward.Cur(Currencies.Diamonds, 100), Reward.Cur(Currencies.Ore, 500), new Reward(RewardKinds.Part, defs[0], 1, 2),
                }, C), new RevealOptions { Title = "Rewards", Skip = true }), 1.4f);
            }
        }

        private IEnumerator Popup(string shot, Action open, float wait = 0.7f)
        {
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.4f);
            open();
            yield return Wait(wait);
            yield return Shot(shot);
            Ui.Clear(_app.ModalLayer);
        }

        private IEnumerator OpenScreen(string id)
        {
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.2f);
            _app.Open(id);
            yield return Wait(0.9f);
            Ui.Clear(_app.ModalLayer); // no unlock moment or tip over the screen
            yield return Wait(0.1f);
        }

        /// <summary>Labels of the current screen's sub tabs (buttons named "Tab:…" outside the bottom nav), in order.</summary>
        private List<string> SubTabs()
        {
            var list = new List<string>();
            var root = _app.Router.Current?.Root;
            if (root == null) return list;
            foreach (var b in root.GetComponentsInChildren<RectTransform>(false))
            {
                if (!b.name.StartsWith("Tab:") || b.GetComponentInParent<KitDesignFit>() != null && InNav(b)) continue;
                var label = b.name.Substring(4);
                if (!list.Contains(label)) list.Add(label);
            }
            return list;
        }

        private static bool InNav(Transform t)
        {
            for (var p = t; p != null; p = p.parent) if (p.name == "MainTabs") return true;
            return false;
        }

        private static string Slug(string s) => new string(s.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        private static bool ClickNamed(Transform root, string name)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.name == name && b.interactable && !InNav(b.transform)) { b.onClick.Invoke(); return true; }
            return false;
        }

        private IEnumerator ScrollEnd()
        {
            var root = _app.Router.Current?.Root;
            if (root != null)
                foreach (var sr in root.GetComponentsInChildren<ScrollRect>(false))
                    if (sr.vertical) sr.verticalNormalizedPosition = 0;
            yield return Wait(0.4f);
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
    }
}
