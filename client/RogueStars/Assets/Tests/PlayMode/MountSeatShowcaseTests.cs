using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Client.World.Anim;
using RogueStars.WormRig;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// The worm seated IN its mount (MountSeat, owner 2026-12-03): every mount with a seated worm beside the plain worm (the
    /// space it takes), then three mounts through every rig clip, recorded as frames (mounts_idle.png, clips/&lt;clip&gt;/f_NNN.png).
    /// Needs graphics (no -nographics).
    /// </summary>
    [Explicit("renders the mount seats; run with -testFilter MountSeatShowcaseTests")]
    public sealed class MountSeatShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private static readonly string[] Mounts =
        {
            "mount_scout_saucer", "mount_rift_racer", "mount_aegis_walker", "mount_frost_frigate", "mount_star_lancer",
            "mount_chrono_skiff", "mount_hive_carrier", "mount_magma_barge", "mount_toxic_hauler",
        };
        private ClientApp _app;
        private string _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        [UnityTest, Timeout(1800000)]
        public IEnumerator Seats()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            var dir = Path.Combine(Application.temporaryCachePath, "mounts_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            _app.Start(new LocalGameService(dir, "local_mounts", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true });
            _shots = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR") ?? Path.Combine(dir, "shots");
            Directory.CreateDirectory(_shots);
            SetupCapture();
            AnimSettings.Override = false;
            yield return Wait(0.5f);

            // 1. every mount seated (and the plain worm first: the space it takes), 3 columns
            var board = Board();
            var all = new List<string> { null };
            all.AddRange(Mounts);
            for (int i = 0; i < all.Count; i++)
            {
                float x = -360 + (i % 3) * 360, y = 820 - (i / 3) * 520;
                Seat(board, all[i], new Vector2(x, y), 300, all[i] ?? "plain worm");
            }
            yield return Wait(1.0f);
            yield return Shot("mounts_idle");
            UnityEngine.Object.Destroy(board.gameObject);
            yield return null;

            // 2. three mounts through every clip, side by side and big
            board = Board();
            var rigs = new List<UiWormRig>();
            string[] three = { "mount_scout_saucer", "mount_rift_racer", "mount_aegis_walker" };
            for (int i = 0; i < three.Length; i++) rigs.Add(Seat(board, three[i], new Vector2(-340 + i * 340, 0), 330, three[i]));
            yield return Wait(0.8f);
            foreach (WormClip clip in Enum.GetValues(typeof(WormClip)))
            {
                foreach (var r in rigs) r?.Actor?.Play(clip);
                float len = Mathf.Max(0.8f, WormClipInfo.Length(clip)) + 0.3f;
                yield return Record(Frames(clip.ToString()), new RectInt(0, H / 2 - 420, W, 900), len);
            }
        }

        private RectTransform Board()
        {
            var bg = Ui.Panel(_app.Root, new Color32(0x2A, 0x24, 0x48, 255), "MountBoard");
            Ui.Stretch(bg.rectTransform);
            bg.transform.SetAsLastSibling();
            return bg.rectTransform;
        }

        private static UiWormRig Seat(RectTransform board, string mountId, Vector2 at, float size, string label)
        {
            var img = Ui.Panel(board, Color.white, "Worm:" + (mountId ?? "plain"));
            img.sprite = ArtCatalog.Hero(null);
            img.preserveAspect = true;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = at;
            var rig = UiWormRig.Attach(img);
            if (mountId != null) MountSeat.Seat(rig, mountId);
            else rig?.Actor?.ShowShadow(true);
            var t = Ui.Label(board, label.Replace("mount_", ""), 26, Color.white, TextAnchor.MiddleCenter);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(340, 40);
            t.rectTransform.anchoredPosition = at + new Vector2(0, -size * 0.62f);
            return rig;
        }

        private string Frames(string name)
        {
            string d = Path.Combine(_shots, "clips", name);
            Directory.CreateDirectory(d);
            foreach (var f in Directory.GetFiles(d, "*.png")) File.Delete(f);
            return d;
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("MountShotCamera");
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

        private void RenderAll()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var cam in Camera.allCameras)
                if (cam != _cam && cam.targetTexture != null && cam.cullingMask == 1 << UiWormRig.Layer) cam.Render();
            _cam.Render();
        }

        private IEnumerator Record(string d, RectInt crop, float seconds)
        {
            var frames = new List<byte[]>();
            var tex = new Texture2D(crop.width, crop.height, TextureFormat.RGB24, false);
            float start = Time.realtimeSinceStartup, next = start;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
                if (Time.realtimeSinceStartup < next) continue;
                next += 1 / 15f; // 15 frames a second
                RenderAll();
                var prev = RenderTexture.active;
                RenderTexture.active = _rt;
                tex.ReadPixels(new Rect(crop.x, crop.y, crop.width, crop.height), 0, 0);
                RenderTexture.active = prev;
                frames.Add(tex.GetRawTextureData<byte>().ToArray());
            }
            for (int i = 0; i < frames.Count; i++)
            {
                tex.LoadRawTextureData(frames[i]);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(d, $"f_{i:000}.png"), tex.EncodeToPNG());
            }
            UnityEngine.Object.Destroy(tex);
        }

        private IEnumerator Shot(string name)
        {
            yield return null;
            yield return null;
            RenderAll();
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
            AnimSettings.Override = null;
            if (_rt != null) _rt.Release();
        }
    }
}
