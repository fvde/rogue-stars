using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Building-to-grid alignment (owner 2026-11-29: "Building alignment with the grid is disastrous still"): the full City with
    /// every blueprint placed at the default zoom, the same with the footprint outlines (<see cref="CityWorld.ShowFootprints"/>),
    /// and close-ups with outlines of a 1×1, 1×2, 2×2, 2×3, 3×3, a tall one and a rotated (mirrored) one, so the foundation
    /// plates' corners can be checked against the tile corners. Explicit (<c>-testFilter AlignShowcaseTests</c>); writes to
    /// $ROGUESTARS_SHOTS_DIR. Needs a graphics device: run WITHOUT -nographics.
    /// </summary>
    [Explicit("renders the alignment screenshots; run with -testFilter AlignShowcaseTests")]
    public sealed class AlignShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private ManualClock _clock;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private GameState S => _svc.State;
        private ContentDb C => _svc.Content;

        [UnityTest, Timeout(900000)]
        public IEnumerator Showcase()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "align_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_align", "Wiggles", _clock, 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "align"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);

            Populate();
            RotateOne();
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.2f);
            for (int k = 0; k < 6; k++)
            {
                yield return Wait(0.3f);
                while (_app.Router.Current is UnlockScreen) _app.Router.Pop();
            }
            _app.Open("city");
            var city = (CityScreen)_app.Router.Current;
            city.World.Sim.Roll = () => 1;
            city.Focus(9.5f, 9.5f, CityWorld.OverviewWidth);
            yield return Wait(3f);
            yield return Shot("align_overview");
            city.World.ShowFootprints = true;
            yield return Wait(0.2f);
            yield return Shot("align_overview_outlines");

            var list = new StringBuilder();
            var picks = new[] { "bp_biomass_farm", "bp_ore_mine", "bp_gene_lab", "bp_token_relay", "bp_barracks_dome", "bp_command_spire", "bp_launch_pod" };
            foreach (var bp in picks)
            {
                var b = S.City.Buildings.FirstOrDefault(x => x.Placed && x.BlueprintId == bp);
                if (b == null) { Debug.Log("[Align] not placed: " + bp); continue; }
                yield return Close(city, b, "align_close_" + bp, list);
            }
            var straight = S.City.Buildings.Where(x => x.Placed && !x.Rotated).OrderBy(x => x.BlueprintId, StringComparer.Ordinal)
                .FirstOrDefault(x => C.Blueprint(x.BlueprintId).Width == 1 && C.Blueprint(x.BlueprintId).Height == 2);
            if (straight != null) yield return Close(city, straight, "align_close_" + straight.BlueprintId, list);
            var rot = S.City.Buildings.Where(x => x.Placed && x.Rotated).OrderBy(x => x.BlueprintId, StringComparer.Ordinal)
                .FirstOrDefault(x => C.Blueprint(x.BlueprintId).Width != C.Blueprint(x.BlueprintId).Height);
            if (rot != null) yield return Close(city, rot, "align_close_rotated_" + rot.BlueprintId, list);
            else Debug.Log("[Align] no rotated non-square building");
            File.WriteAllText(Path.Combine(_shots, "closeups.txt"), list.ToString());
        }

        private IEnumerator Close(CityScreen city, CityBuilding b, string name, StringBuilder list)
        {
            CityLayout.Footprint(C.Blueprint(b.BlueprintId), b.Rotated, out int w, out int h);
            city.Focus(b.X + (w - 1) / 2f, b.Y + (h - 1) / 2f, CityWorld.MinWidth + 0.5f * (w + h));
            // the building alone (its neighbours hidden), so its plate and its footprint outline are not covered
            var others = S.City.Buildings.Where(x => x.Placed && x.Uid != b.Uid).Select(x => city.World.BodyOf(x.Uid)).Where(x => x != null).ToList();
            foreach (var o in others) o.enabled = false;
            yield return Wait(0.35f);
            yield return Shot(name);
            foreach (var o in others) o.enabled = true;
            // the footprint centre in shot pixels (top-left origin), for the crops
            var raw = city.Root.GetComponentsInChildren<RawImage>(true).First(r => r.name == "CityView");
            var corners = new Vector3[4];
            raw.rectTransform.GetWorldCorners(corners);
            Vector2 v0 = RectTransformUtility.WorldToScreenPoint(_cam, corners[0]), v1 = RectTransformUtility.WorldToScreenPoint(_cam, corners[2]);
            var body = city.World.BodyOf(b.Uid);
            var vp = city.World.Cam.WorldToViewportPoint(body.transform.parent.position);
            float sx = v0.x + vp.x * (v1.x - v0.x), sy = v0.y + vp.y * (v1.y - v0.y);
            list.AppendLine(name + " " + w + "x" + h + (b.Rotated ? "r" : "") + " " + Mathf.RoundToInt(sx) + " " + Mathf.RoundToInt(H - sy));
        }

        /// <summary>Turns one placed non-square building (a mirrored plate in the shots), trying spots around where it stands.</summary>
        private void RotateOne()
        {
            if (S.City.Buildings.Any(x => x.Placed && x.Rotated && C.Blueprint(x.BlueprintId).Width != C.Blueprint(x.BlueprintId).Height)) return;
            foreach (var b in S.City.Buildings.Where(x => x.Placed && !x.Rotated && C.Blueprint(x.BlueprintId).Width != C.Blueprint(x.BlueprintId).Height)
                         .OrderBy(x => x.BlueprintId, StringComparer.Ordinal).ToList())
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        if (_svc.ExecuteNow(new CityMove { Uid = b.Uid, X = b.X + dx, Y = b.Y + dy, Rotated = true }).Ok)
                        {
                            Debug.Log("[Align] rotated " + b.BlueprintId);
                            return;
                        }
        }

        private void Populate()
        {
            S.Counters[Requirements.MainLevelCounter] = 30;
            for (int i = 1; i <= 30; i++) S.Run.Levels[C.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            _svc.Refresh(_ => { });
            _svc.DevSetFlag(Features.DevUnlockAllFlag, true);
            var rewards = new List<Reward> { Reward.Cur(Currencies.Biomass, 90_000_000), Reward.Cur(Currencies.Ore, 90_000_000), Reward.Cur(Currencies.Diamonds, 90_000) };
            foreach (var b in C.Blueprints.Keys) rewards.Add(new Reward(RewardKinds.Blueprint, b, 1));
            foreach (var a in C.AlienTypes.Keys.OrderBy(k => k).Take(21)) rewards.Add(new Reward(RewardKinds.Alien, a, 1));
            _svc.DevGrant(rewards);
            for (int i = 0; i < 20; i++)
            {
                var p = C.CityPatches.Where(x => CitySystem.DigBlockReason(S, C, x.Id) == null)
                    .OrderBy(x => Mathf.Abs(Centre(x).x - 9.5f) + Mathf.Abs(Centre(x).y - 9.5f)).FirstOrDefault();
                if (p == null) break;
                _svc.ExecuteNow(new CityDig { PatchId = p.Id });
                _clock.Advance(10 * 24 * 3_600_000L);
                _svc.ExecuteNow(new CityCollect());
            }
            var spine = CityPlanner.SpineCells(C);
            _svc.ExecuteNow(new CityStreets { Adds = CityPlanner.PaveableSpine(S, C, spine) });
            foreach (var bp in C.Blueprints.Values.Where(d => d.Id != ContentDb.LaunchPodId).OrderByDescending(d => d.Width * d.Height).ThenBy(d => d.Id, StringComparer.Ordinal).Select(d => d.Id))
            {
                var spot = CityPlanner.Find(S, C, bp, null, 2, spine) ?? CityPlanner.Find(S, C, bp, null, 3, null);
                if (spot == null) { Debug.Log("[Align] no room for " + bp); continue; }
                if (spot.Streets.Count > 0) _svc.ExecuteNow(new CityStreets { Adds = spot.Streets });
                var r = _svc.ExecuteNow(new CityPlace { BlueprintId = bp, X = spot.X, Y = spot.Y, Rotated = spot.Rotated });
                if (!r.Ok) Debug.Log("[Align] " + bp + ": " + r.Error);
            }
            _clock.Advance(14 * 3_600_000L);
            _svc.Refresh(_ => { });
            Staff();
            foreach (var o in S.Onboarding.Unlocked.Keys.ToList()) S.Onboarding.Celebrated.Add(o);
            foreach (var f in C.FeatureDefs.Keys) S.Onboarding.Celebrated.Add(f);
        }

        /// <summary>An alien in every placed building (idle buildings are drawn dimmed; the art should read as exported).</summary>
        private void Staff()
        {
            var free = S.Aliens.Owned.Keys.Where(k => string.IsNullOrEmpty(S.Aliens.Owned[k].WorkBuildingId)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            int ai = 0;
            foreach (var b in S.City.Buildings.Where(b => b.Placed && b.BlueprintId != ContentDb.LaunchPodId && CitySystem.Workers(S, b.Uid).Count == 0).ToList())
            {
                if (ai >= free.Count) break;
                _svc.ExecuteNow(new AlienAssign { AlienTypeId = free[ai++], BuildingUid = b.Uid });
            }
            _clock.Advance(3_600_000L);
            _svc.Refresh(_ => { });
        }

        private static Vector2 Centre(CityPatchDef p)
        {
            float sx = 0, sy = 0;
            foreach (var c in p.Cells) { sx += c % 20; sy += c / 20; }
            return new Vector2(sx / p.Cells.Count, sy / p.Cells.Count);
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("AlignShotCamera");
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
            _cam.cullingMask = ~(1 << CityWorld.Layer | 1 << WorldBoard.Layer);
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
