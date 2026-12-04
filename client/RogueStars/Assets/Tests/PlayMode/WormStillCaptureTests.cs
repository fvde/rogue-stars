using System.Collections;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.World.Anim;
using RogueStars.WormRig;
using UnityEngine;
using UnityEngine.TestTools;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Tool (owner 2026-12-04: "delete the old un-animated worm"): renders the rigged worm's rest pose to Art/Hero/worm_still.png,
    /// the base worm's still wherever a plain picture is needed (reward and summon icons, the intro, reduced animation). Laid out
    /// like the art the rig is fitted to (<see cref="UiWormRig.ArtFoot"/>, <see cref="UiWormRig.ArtHeight"/> on a 512 canvas),
    /// facing left. Run without -nographics: -testFilter WormStillCaptureTests.
    /// </summary>
    [Explicit("writes Art/Hero/worm_still.png from the rig")]
    public sealed class WormStillCaptureTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator CaptureRestPose()
        {
            // the base worm, then every hero in its rig costume (owner 2026-12-04: the old painted skins are gone)
            yield return Capture(null, "Art/Resources/Art/Hero/worm_still.png");
            foreach (var h in RogueStars.Rules.Content.ContentDb.Default.HeroConfig.Defs.Keys)
                yield return Capture(h, "Art/Resources/Art/Hero/Skins/" + h + ".png");
        }

        private IEnumerator Capture(string heroId, string rel)
        {
            Debug.Log("[WormStill] start " + (heroId ?? "base"));
            var prefab = Resources.Load<GameObject>("WormRig/Worm");
            Assert.That(prefab, Is.Not.Null, "the rig prefab");
            const int Layer = UiWormRig.Layer;
            var stage = new GameObject("Stage") { layer = Layer };
            stage.transform.position = new Vector3(-30000, -30000, 0);
            var worm = Object.Instantiate(prefab, stage.transform, false);
            if (heroId != null)
            {
                var costume = WormHeroSkin.Load(heroId);
                Assert.That(costume, Is.Not.Null, heroId + ": a rig costume");
                costume.Apply(worm);
            }
            foreach (var t in worm.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var b in worm.GetComponentsInChildren<Behaviour>(true)) if (!(b is Renderer)) b.enabled = false; // the rest pose: nothing animates
            foreach (var t in worm.GetComponentsInChildren<Transform>(true)) if (t.name == "Shadow") t.gameObject.SetActive(false); // the screens draw their own
            var camGo = new GameObject("Cam") { layer = Layer };
            camGo.transform.SetParent(stage.transform, false);
            var v = UiWormRig.View;
            camGo.transform.localPosition = new Vector3(v.center.x, v.center.y, -20);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = v.height / 2; cam.aspect = v.width / v.height;
            cam.cullingMask = 1 << Layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 60; cam.enabled = false;
            int W = 1800, H = Mathf.RoundToInt(W * v.height / v.width);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            yield return null; // the rig's bones settle; cam.Render draws synchronously (no WaitForEndOfFrame: batchmode without a scene camera never ends a frame)
            cam.Render();
            RenderTexture.active = rt;
            var shot = new Texture2D(W, H, TextureFormat.RGBA32, false);
            shot.ReadPixels(new Rect(0, 0, W, H), 0, 0); shot.Apply();
            RenderTexture.active = null;
            // the drawn worm's box (alpha), mirrored to face left like the art the rig stands in for
            var px = shot.GetPixels32();
            int x0 = W, x1 = -1, y0 = H, y1 = -1;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (px[y * W + x].a > 20) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
            Assert.That(x1, Is.GreaterThan(x0), "the rig drew something");
            const int S = 512;
            float foot = UiWormRig.ArtFoot * S, height = UiWormRig.ArtHeight * S, k = height / (y1 - y0 + 1);
            var outTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var clear = new Color32[S * S]; outTex.SetPixels32(clear);
            int cw = Mathf.RoundToInt((x1 - x0 + 1) * k), ch = Mathf.RoundToInt(height);
            int ox = (S - cw) / 2, oy = Mathf.RoundToInt(foot);
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    float sx = x1 - (x + 0.5f) / k, sy = y0 + (y + 0.5f) / k; // mirrored: the art faces left
                    var c = shot.GetPixelBilinear(sx / W, sy / H);
                    if (ox + x >= 0 && ox + x < S && oy + y < S) outTex.SetPixel(ox + x, oy + y, c);
                }
            outTex.Apply();
            // written outside Assets while the tests run (a write into Assets mid-play re-imports); the caller copies them in
            string outDir = System.Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR") ?? Path.Combine(Application.temporaryCachePath, "worm_still");
            string path = Path.Combine(outDir, rel.Replace("Art/Resources/Art/", ""));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            Debug.Log("[WormStill] wrote " + path + " (" + cw + "×" + ch + " on " + S + ")");
            rt.Release();
            Object.Destroy(stage);
        }
    }
}
