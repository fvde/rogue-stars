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
    /// Owner review 2026-11-29, Worm / Laboratory / Aliens (the after shots for the before/after sheet): the worm screen and a
    /// part's detail (centred part icons), the Laboratory tree and a node's detail, the Aliens screen and an alien's sub-menu.
    /// The same mid-game player as <see cref="UiInventoryShowcaseTests"/>, plus a staffed Laboratory with one research running.
    /// Explicit (<c>-testFilter ScreenReviewDShowcaseTests</c>, needs graphics: run WITHOUT -nographics); writes to
    /// <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/review_d.
    /// </summary>
    [Explicit("renders the review D screenshots; run with -testFilter ScreenReviewDShowcaseTests")]
    public sealed class ScreenReviewDShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private GameState S => _svc.State;
        private ContentDb C => _svc.Content;

        [UnityTest, Timeout(900000)]
        public IEnumerator ReviewD()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "review_d_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_inventory", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "review_d"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);

            // the inventory's mid-game player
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
            grants.Add(Reward.Cur(Currencies.Data, 400));
            grants.Add(new Reward(RewardKinds.Blueprint, ContentDb.LaboratoryId, 1));
            _svc.DevGrant(grants);
            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
                foreach (var uid in PartsSystem.SortedPartUids(S))
                    if (!PartsSystem.IsEquipped(S, uid) && _svc.ExecuteNow(new PartEquip { Uid = uid, Slot = slot }).Ok) break;
            _svc.ExecuteNow(new WormLevelUp { Levels = 10 });
            // a staffed Laboratory, one research running
            var lab = new CityBuilding { Uid = ContentDb.LaboratoryId + "#1", BlueprintId = ContentDb.LaboratoryId, Placed = true, Level = 1, X = 11, Y = 8 };
            S.City.Buildings.Add(lab);
            var worker = S.Aliens.Owned.Values.Where(a => a.WorkBuildingId == null && !S.Aliens.Squad.Contains(a.TypeId)).OrderBy(a => a.TypeId).FirstOrDefault();
            if (worker != null) worker.WorkBuildingId = lab.Uid;
            CityLayout.Invalidate(S);
            _svc.Refresh(_ => { });
            _svc.ExecuteNow(new LabResearch { ResearchId = "lab_atk_1" });
            _svc.Refresh(_ => { });

            // worm: the slots and the grid, then a part's detail
            yield return OpenScreen("worm");
            yield return Shot("d_worm");
            if (ClickFirst(_app.Router.Current.Root, "Part:")) { yield return Wait(0.8f); yield return Shot("d_worm_detail"); }

            // laboratory: the tree, then a node's detail
            yield return OpenScreen("laboratory");
            yield return Shot("d_lab");
            if (_app.Router.Current is LaboratoryScreen ls)
            {
                ls.NodeModal("lab_atk_1");
                yield return Wait(0.7f);
                yield return Shot("d_lab_node");
            }

            // aliens: the stage and the collection, then an alien's sub-menu
            yield return OpenScreen("aliens");
            yield return Wait(0.6f);
            yield return Shot("d_aliens");
            if (_app.Router.Current is AliensScreen al)
            {
                var first = S.Aliens.Owned.Values.OrderByDescending(a => (int)(C.AlienType(a.TypeId)?.Rarity ?? Rarity.Common)).ThenBy(a => a.TypeId).First();
                al.ShowAlien(first.TypeId);
                yield return Wait(0.9f);
                yield return Shot("d_aliens_detail");
            }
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

        private static bool ClickFirst(Transform root, string prefix)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.name.StartsWith(prefix) && b.interactable) { b.onClick.Invoke(); return true; }
            return false;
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
