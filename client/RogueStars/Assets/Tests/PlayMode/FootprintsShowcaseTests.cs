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
    /// Building footprints from the art (2026-11-29): the full City with every blueprint placed, a selected building, a ghost being
    /// placed (and rotated), and one shot per building at the default zoom centred on it, with its sprite's screen box written to
    /// <c>boxes.txt</c> (for the export-vs-in-game crops). Explicit (<c>-testFilter FootprintsShowcaseTests</c>); writes to
    /// $ROGUESTARS_SHOTS_DIR. Needs a graphics device: run WITHOUT -nographics.
    /// </summary>
    [Explicit("renders the footprint screenshots; run with -testFilter FootprintsShowcaseTests")]
    public sealed class FootprintsShowcaseTests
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
            _dir = Path.Combine(Application.temporaryCachePath, "footprints_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _clock = new ManualClock(T0);
            _svc = new LocalGameService(_dir, "local_footprints", "Wiggles", _clock, 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "footprints"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);

            Populate();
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
            yield return Shot("fp_overview");
            city.Focus(9.5f, 9.5f, CityWorld.MaxWidth * 0.75f);
            yield return Wait(0.6f);
            yield return Shot("fp_zoomed_out");

            // selected: a near-square plate (Barracks Dome) and a lopsided one (Ore Mine)
            foreach (var bp in new[] { "bp_barracks_dome", "bp_ore_mine" })
            {
                var b = CitySystem.Copies(S, bp).FirstOrDefault(x => x.Placed);
                if (b == null) continue;
                CityLayout.Footprint(C.Blueprint(bp), b.Rotated, out int w, out int h);
                city.Focus(b.X + (w - 1) / 2f, b.Y + (h - 1) / 2f, CityWorld.EditWidth);
                city.Select(b.Uid);
                yield return Wait(0.6f);
                yield return Shot("fp_selected_" + bp);
                city.Select(b.Uid);
            }

            // every building at the default zoom, centred, with its sprite's box in the shot
            var raw = city.Root.GetComponentsInChildren<RawImage>(true).First(r => r.name == "CityView");
            var corners = new Vector3[4];
            raw.rectTransform.GetWorldCorners(corners);
            Vector2 v0 = RectTransformUtility.WorldToScreenPoint(_cam, corners[0]), v1 = RectTransformUtility.WorldToScreenPoint(_cam, corners[2]);
            var boxes = new StringBuilder();
            var shot = new HashSet<string>();
            foreach (var b in S.City.Buildings.Where(x => x.Placed).OrderBy(x => x.BlueprintId, StringComparer.Ordinal).ToList())
                if (shot.Add(b.BlueprintId)) yield return ShootBuilding(city, b, boxes, v0, v1);
            // the blueprints the land had no room for: store the largest placed ones, place the rest, shoot those
            var missing = C.Blueprints.Keys.Where(id => !shot.Contains(id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
            if (missing.Count > 0)
            {
                foreach (var b in S.City.Buildings.Where(b => b.Placed && b.BlueprintId != ContentDb.LaunchPodId).ToList())
                    _svc.ExecuteNow(new CityStore { Uid = b.Uid });
                var spineCells = CityPlanner.SpineCells(C);
                var side = S.City.Streets.Where(cell => !spineCells.Contains(cell)).ToList();
                if (side.Count > 0) Debug.Log("[Footprints] lift side streets: " + _svc.ExecuteNow(new CityStreets { Removes = side }).Ok);
                foreach (var bp in missing.OrderByDescending(id => C.Blueprint(id).Width * C.Blueprint(id).Height))
                {
                    var spot = CityPlanner.Find(S, C, bp, null, 3, null);
                    if (spot == null) { Debug.Log("[Footprints] still no room for " + bp); continue; }
                    if (spot.Streets.Count > 0) _svc.ExecuteNow(new CityStreets { Adds = spot.Streets });
                    _svc.ExecuteNow(new CityPlace { BlueprintId = bp, X = spot.X, Y = spot.Y, Rotated = spot.Rotated });
                }
                _clock.Advance(14 * 3_600_000L);
                _svc.Refresh(_ => { });
                Staff();
                city.Rebuild();
                yield return Wait(0.5f);
                city.Focus(9.5f, 9.5f, CityWorld.OverviewWidth);
                yield return Wait(1f);
                yield return Shot("fp_overview_second_set");
                foreach (var b in S.City.Buildings.Where(x => x.Placed && missing.Contains(x.BlueprintId)).OrderBy(x => x.BlueprintId, StringComparer.Ordinal).ToList())
                    if (shot.Add(b.BlueprintId)) yield return ShootBuilding(city, b, boxes, v0, v1);
                // the spine's 3-wide bands hold few 3 × 3 spots: one at a time for the rest
                foreach (var bp in missing.Where(id => !shot.Contains(id)).ToList())
                {
                    foreach (var b in S.City.Buildings.Where(b => b.Placed && b.BlueprintId != ContentDb.LaunchPodId).ToList())
                        _svc.ExecuteNow(new CityStore { Uid = b.Uid });
                    var spot = CityPlanner.Find(S, C, bp, null, 3, null);
                    if (spot == null) { Debug.Log("[Footprints] alone, still no room for " + bp); continue; }
                    if (spot.Streets.Count > 0) _svc.ExecuteNow(new CityStreets { Adds = spot.Streets });
                    var r = _svc.ExecuteNow(new CityPlace { BlueprintId = bp, X = spot.X, Y = spot.Y, Rotated = spot.Rotated });
                    if (!r.Ok) { Debug.Log("[Footprints] " + bp + ": " + r.Error); continue; }
                    _clock.Advance(14 * 3_600_000L);
                    _svc.Refresh(_ => { });
                    Staff();
                    city.Rebuild();
                    yield return Wait(0.3f);
                    var placed = S.City.Buildings.First(x => x.Placed && x.BlueprintId == bp);
                    if (shot.Add(bp)) yield return ShootBuilding(city, placed, boxes, v0, v1);
                }
            }
            File.WriteAllText(Path.Combine(_shots, "boxes.txt"), boxes.ToString());

            // placing: a ghost (a stored Fuel Refinery copy, or a new one), then rotated (the art mirrors)
            city.EnterEdit();
            var storedRefinery = S.City.Buildings.FirstOrDefault(b => b.BlueprintId == "bp_fuel_refinery" && !b.Placed);
            city.StartPlace("bp_fuel_refinery", storedRefinery?.Uid);
            if (city.Ghost != null) city.Focus(city.Ghost.X, city.Ghost.Y, CityWorld.EditWidth);
            city.Rebuild();
            yield return Wait(0.8f);
            yield return Shot("fp_ghost");
            city.RotateGhost();
            city.Rebuild();
            yield return Wait(0.5f);
            yield return Shot("fp_ghost_rotated");
            city.CancelGhost();
            city.ExitEdit();
        }

        /// <summary>One building centred at the default zoom; its sprite's box (shot pixels, top-left origin) goes to boxes.</summary>
        private IEnumerator ShootBuilding(CityScreen city, CityBuilding b, StringBuilder boxes, Vector2 v0, Vector2 v1)
        {
            var def = C.Blueprint(b.BlueprintId);
            CityLayout.Footprint(def, b.Rotated, out int w, out int h);
            city.Focus(b.X + (w - 1) / 2f, b.Y + (h - 1) / 2f, CityWorld.OverviewWidth);
            yield return Wait(0.35f);
            string name = "fp_b_" + b.BlueprintId;
            yield return Shot(name);
            var body = city.World.BodyOf(b.Uid);
            if (body == null) yield break;
            var bb = body.bounds;
            Vector3 p0 = city.World.Cam.WorldToViewportPoint(bb.min), p1 = city.World.Cam.WorldToViewportPoint(bb.max);
            float x0 = v0.x + p0.x * (v1.x - v0.x), x1 = v0.x + p1.x * (v1.x - v0.x);
            float y0 = v0.y + p0.y * (v1.y - v0.y), y1 = v0.y + p1.y * (v1.y - v0.y);
            boxes.AppendLine(string.Join(" ", name, b.BlueprintId, w + "x" + h, b.Rotated ? "rot" : "-", body.flipX ? "flip" : "-",
                Mathf.RoundToInt(x0), Mathf.RoundToInt(H - y1), Mathf.RoundToInt(x1), Mathf.RoundToInt(H - y0)));
        }

        /// <summary>A late City (as ArtImportBatch4ShowcaseTests): 20 digs, the street spine, every blueprint placed once, largest first.</summary>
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
                if (spot == null) { Debug.Log("[Footprints] no room for " + bp); continue; }
                if (spot.Streets.Count > 0) _svc.ExecuteNow(new CityStreets { Adds = spot.Streets });
                var r = _svc.ExecuteNow(new CityPlace { BlueprintId = bp, X = spot.X, Y = spot.Y, Rotated = spot.Rotated });
                if (!r.Ok) Debug.Log("[Footprints] " + bp + ": " + r.Error);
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
            var go = new GameObject("FootprintsShotCamera");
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
