using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.U2D.Animation;

namespace RogueStars.WormRig.Editor
{
    /// <summary>
    /// Renders every worm clip frame by frame (30 fps) into <c>$WORMRIG_SHOTS_DIR/frames/&lt;clip&gt;/NNNN.png</c> for review
    /// GIFs. Needs graphics: batchmode WITHOUT -nographics.
    /// <c>-executeMethod RogueStars.WormRig.Editor.WormRigCapture.CaptureCli</c> (builds first).
    /// </summary>
    public static class WormRigCapture
    {
        /// <summary>Render resolution: 150 px per unit, or $WORMRIG_PPU (large review stills).</summary>
        static float PixelsPerUnit => float.TryParse(Environment.GetEnvironmentVariable("WORMRIG_PPU"), out float ppu) && ppu > 0 ? ppu : 150f;
        static readonly Rect View = new Rect(-2.3f, -0.45f, 5.6f, 6.4f);

        public static void CaptureCli()
        {
            try
            {
                WormRigBuilder.Build();
                string dir = Environment.GetEnvironmentVariable("WORMRIG_SHOTS_DIR");
                if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("Screenshots/wormrig");
                Capture(Path.Combine(dir, "frames"));
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <param name="setup">Changes the worm instance before capturing (a hero skin).</param>
        /// <param name="only">Clip names to capture (null: all).</param>
        public static void Capture(string outDir, Action<GameObject> setup = null, string[] only = null)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var worm = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(WormRigBuilder.PrefabPath));
            setup?.Invoke(worm);

            var ground = new GameObject("Ground").AddComponent<SpriteRenderer>();
            var white = new Texture2D(4, 4);
            var whitePx = new Color[16];
            for (int i = 0; i < whitePx.Length; i++) whitePx[i] = Color.white;
            white.SetPixels(whitePx);
            white.Apply();
            ground.sprite = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0.5f, 1f), 4);
            ground.color = new Color32(0x2b, 0x35, 0x52, 0xff);
            ground.transform.localScale = new Vector3(20, 2, 1);
            ground.sortingOrder = -20;

            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = View.height / 2;
            cam.transform.position = new Vector3(View.center.x, View.center.y, -10);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = WormRigBuilder.BackgroundColor;
            int w = Mathf.RoundToInt(View.width * PixelsPerUnit), h = Mathf.RoundToInt(View.height * PixelsPerUnit);
            cam.aspect = (float)w / h;
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 8 };
            cam.targetTexture = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);

            Action deform = DeformAction();
            var blink = worm.GetComponent<WormBlink>();
            var costume = worm.GetComponent<WormCostume>();
            const float dt = 1 / WormClips.Fps;
            var controller = worm.GetComponent<Animator>().runtimeAnimatorController;
            foreach (AnimationClip clip in controller.animationClips)
            {
                if (only != null && Array.IndexOf(only, clip.name) < 0) continue;
                string clipDir = Path.Combine(outDir, clip.name);
                if (Directory.Exists(clipDir)) Directory.Delete(clipDir, true);
                Directory.CreateDirectory(clipDir);
                int frames = Mathf.RoundToInt(clip.length * WormClips.Fps);
                // idle runs three loops so the random blinks show; the springs pre-roll one loop of a looping clip
                bool idle = clip.name == "idle";
                int loops = idle ? 3 : 1;
                int count = clip.isLooping ? frames * loops : frames + 1;
                WormSpring.ResetAll(worm);
                if (clip.isLooping)
                    for (int f = 0; f < frames; f++)
                    {
                        clip.SampleAnimation(worm, f * dt);
                        WormSpring.StepAll(worm, dt);
                    }
                if (blink.enabled) blink.ResetState(7, 0.9f);
                if (costume != null) costume.ResetTime();
                for (int f = 0; f < count; f++)
                {
                    clip.SampleAnimation(worm, (f % (frames + (clip.isLooping ? 0 : 1))) * dt);
                    WormSpring.StepAll(worm, dt);
                    if (costume != null) costume.Step(dt);
                    if (idle && f < count - 8 && blink.enabled) blink.Step(dt);
                    deform();
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(clipDir, $"{f:0000}.png"), tex.EncodeToPNG());
                }
                Debug.Log($"[WormRig] captured {clip.name}: {count} frames");
            }
        }

        /// <summary>SpriteSkin deforms in the deformation manager's LateUpdate, which never runs while a batchmode method
        /// is executing — call its update directly after each sample.</summary>
        static Action DeformAction()
        {
            Type type = typeof(SpriteSkin).Assembly.GetType("UnityEngine.U2D.Animation.DeformationManager");
            object instance = type.GetProperty("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                ?.GetValue(null);
            MethodInfo update = type.GetMethod("Update", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (instance == null || update == null) throw new MissingMemberException("DeformationManager.instance.Update");
            return () => update.Invoke(instance, null);
        }
    }
}
