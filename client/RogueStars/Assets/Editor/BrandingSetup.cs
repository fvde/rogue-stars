using System.IO;
using RogueStars.Client.App;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// The app's branding in the player settings (docs/design/loading.md): no Unity splash (navy background for any engine-start
    /// frame), the Android adaptive launcher icon and the default icon from the stable files under <see cref="Folder"/>, and code-drawn
    /// placeholder icons while the art session's files are not in (written only when a file is missing: an approved icon is
    /// never overwritten). Idempotent; part of <see cref="ProjectSetup.Apply"/>
    /// (batch: -executeMethod RogueStars.Client.Editor.BrandingSetup.Apply).
    /// </summary>
    public static class BrandingSetup
    {
        public const string Folder = "Assets/Art/AppIcon/";
        /// <summary>Adaptive icon foreground: 432×432, transparent, the motif inside the central 288 px safe zone. Also the Android 12+ splash icon.</summary>
        public const string ForegroundPath = Folder + "app_icon_fg.png";
        /// <summary>Adaptive icon background: 432×432, opaque, full bleed.</summary>
        public const string BackgroundPath = Folder + "app_icon_bg.png";
        /// <summary>The whole icon, 512×512 square, opaque, full bleed: the default (fallback) icon and the Play Store listing icon.</summary>
        public const string FullPath = Folder + "app_icon_full.png";
        public const int AdaptiveSize = 432, FullSize = 512;

        [MenuItem("Rogue Stars/Apply Branding (splash + icons)")]
        public static void Apply()
        {
            // no "Made with Unity" (Unity 6 allows it on every plan); the engine-start frame is our navy
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = LoadingScreen.Navy;

            EnsurePlaceholders();
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(ForegroundPath);
            var full = AssetDatabase.LoadAssetAtPath<Texture2D>(FullPath);
            var android = NamedBuildTarget.Android;
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                // Unity 6 has adaptive + round only (legacy is gone); round stays empty: minSdk 26 launchers use the adaptive
                // icon and mask it themselves
                if (kind != AndroidPlatformIconKind.Adaptive) continue;
                foreach (var icon in icons) icon.SetTextures(bg, fg);
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
            // the default icon (every platform's fallback, the editor's player icon) = the whole icon
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log("[BrandingSetup] splash off (navy), Android icons from " + Folder);
        }

        // ---- placeholder icons ------------------------------------------------------------------------------------------

        /// <summary>Write the code-drawn placeholder icons that are missing (never touches an existing file).</summary>
        public static void EnsurePlaceholders()
        {
            Directory.CreateDirectory(Folder);
            bool wrote = false;
            wrote |= WriteIfMissing(BackgroundPath, () => DrawBackground(AdaptiveSize));
            wrote |= WriteIfMissing(ForegroundPath, () => DrawForeground(AdaptiveSize, AdaptiveSize));
            wrote |= WriteIfMissing(FullPath, () => Over(DrawBackground(FullSize), DrawForeground(FullSize, FullSize * 1.5f)));
            if (wrote) AssetDatabase.Refresh();
        }

        private static bool WriteIfMissing(string path, System.Func<Color[]> draw)
        {
            if (File.Exists(path)) return false;
            var px = draw();
            int n = Mathf.RoundToInt(Mathf.Sqrt(px.Length));
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return true;
        }

        /// <summary>Navy with a soft lighter centre (opaque).</summary>
        public static Color[] DrawBackground(int n)
        {
            var px = new Color[n * n];
            Color edge = LoadingScreen.Navy, centre = new Color32(0x3A, 0x33, 0x66, 0xFF);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float t = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 0.7f);
                    px[y * n + x] = Color.Lerp(centre, edge, t * t);
                }
            return px;
        }

        /// <summary>
        /// The motif on transparent: a pink disc with a navy rim and a white five-point star, sized for an adaptive layer of
        /// <paramref name="layer"/> px (disc 240/432 of the layer: inside the 288 px safe zone), drawn on an
        /// <paramref name="n"/>-px canvas centred (4×4 supersampled edges).
        /// </summary>
        public static Color[] DrawForeground(int n, float layer)
        {
            var px = new Color[n * n];
            float k = layer / AdaptiveSize, c = n / 2f;
            float rim = 120 * k, disc = 110 * k, starOuter = 76 * k, starInner = starOuter * 0.42f, starRim = 6 * k;
            Color pink = new Color32(0xF2, 0x6B, 0xA8, 0xFF), pinkLight = new Color32(0xFF, 0x9C, 0xC8, 0xFF), ink = LoadingScreen.Navy;
            var star = StarPolygon(c, c + 4 * k, starOuter, starInner);
            const int ss = 4;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Color acc = Color.clear;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float fx = x + (sx + 0.5f) / ss, fy = y + (sy + 0.5f) / ss;
                            float d = Mathf.Sqrt((fx - c) * (fx - c) + (fy - c) * (fy - c));
                            Color s = Color.clear;
                            if (d <= rim) s = ink;
                            if (d <= disc) s = Color.Lerp(pink, pinkLight, Mathf.Clamp01((fy - c) / disc * 0.5f + 0.5f)); // lighter at the top
                            if (d <= disc)
                            {
                                if (Inside(star, fx, fy)) s = Color.white;
                                else if (EdgeDistance(star, fx, fy) <= starRim) s = ink;
                            }
                            acc += s;
                        }
                    acc /= ss * ss;
                    // un-premultiply: colour of the covered part, alpha = coverage
                    px[y * n + x] = acc.a > 0.0001f ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a) : Color.clear;
                }
            return px;
        }

        private static Color[] Over(Color[] under, Color[] over)
        {
            var px = new Color[under.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var o = over[i];
                px[i] = new Color(Mathf.Lerp(under[i].r, o.r, o.a), Mathf.Lerp(under[i].g, o.g, o.a), Mathf.Lerp(under[i].b, o.b, o.a), 1);
            }
            return px;
        }

        /// <summary>A five-point star (point up; texture rows run bottom-up).</summary>
        private static Vector2[] StarPolygon(float cx, float cy, float outer, float inner)
        {
            var p = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2 + i * Mathf.PI / 5;
                float r = i % 2 == 0 ? outer : inner;
                p[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            return p;
        }

        private static bool Inside(Vector2[] poly, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > y) != (poly[j].y > y) && x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        private static float EdgeDistance(Vector2[] poly, float x, float y)
        {
            float best = float.MaxValue;
            var p = new Vector2(x, y);
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }

    /// <summary>
    /// App icon files import as plain uncompressed textures (no sprite, no mips): the launcher icons are scaled from them.
    /// Hooked from <see cref="ArtImportSettings"/> (everything else under Assets/Art/ is a UI sprite).
    /// </summary>
    public static class AppIconImport
    {
        public static bool Handles(string assetPath) => assetPath.StartsWith(BrandingSetup.Folder);

        public static void Configure(TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 1024;
            ti.isReadable = false;
        }
    }

    /// <summary>
    /// The Android 12+ system splash: Unity already sets its background to the splash colour (navy) but shows no icon. This
    /// patch puts the adaptive foreground (<see cref="BrandingSetup.ForegroundPath"/>, same safe-zone geometry as the splash
    /// icon) in as <c>@drawable/rs_splash_icon</c> and makes the window background navy instead of black, so the splash, the
    /// engine start and the loading screen run on one colour.
    /// </summary>
    public sealed class AndroidSplashPatch : IPostGenerateGradleAndroidProject
    {
        public const string IconName = "rs_splash_icon";
        public int callbackOrder => 110;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string res = Path.Combine(unityLibraryPath, "src", "main", "res");
            if (File.Exists(BrandingSetup.ForegroundPath))
            {
                string dir = Path.Combine(res, "drawable-xxxhdpi");
                Directory.CreateDirectory(dir);
                File.Copy(BrandingSetup.ForegroundPath, Path.Combine(dir, IconName + ".png"), true);
            }
            bool icon = File.Exists(BrandingSetup.ForegroundPath);
            foreach (var rel in new[] { Path.Combine("values", "styles.xml"), Path.Combine("values-v31", "styles.xml") })
            {
                string path = Path.Combine(res, rel);
                if (File.Exists(path)) File.WriteAllText(path, PatchStyles(File.ReadAllText(path), icon));
            }
            Debug.Log("[AndroidSplashPatch] splash " + (icon ? "icon " + BrandingSetup.ForegroundPath : "without icon") + ", navy window background");
        }

        /// <summary>Unity's generated styles: the splash icon (when there is one) and a navy instead of black window background.</summary>
        public static string PatchStyles(string xml, bool icon)
        {
            if (icon) xml = xml.Replace("\"android:windowSplashScreenAnimatedIcon\">@color/windowSplashScreenAnimatedIconColor<", "\"android:windowSplashScreenAnimatedIcon\">@drawable/" + IconName + "<");
            return xml.Replace("\"android:windowBackground\">@android:color/black<", "\"android:windowBackground\">@color/staticSplashScreenBackgroundColor<");
        }
    }
}
