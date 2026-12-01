using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// Package-size audit: the Android format Unity picks for every texture under Assets/Art/Resources and its estimated
    /// size in the build. -executeMethod RogueStars.Client.Editor.TextureSizeProbe.Run (writes Library/texture-size-probe.tsv).
    /// </summary>
    public static class TextureSizeProbe
    {
        public static void Run()
        {
            var rows = new List<string> { "path\tw\th\tformat\tbytes" };
            var byFormat = new Dictionary<string, (int n, long bytes)>();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Resources" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                int max = ti.GetPlatformTextureSettings("Android").overridden ? ti.GetPlatformTextureSettings("Android").maxTextureSize : ti.maxTextureSize;
                float k = Mathf.Min(1, max / (float)Mathf.Max(w, h));
                int tw = Mathf.Max(1, Mathf.RoundToInt(w * k)), th = Mathf.Max(1, Mathf.RoundToInt(h * k));
                var fmt = ti.GetAutomaticFormat("Android");
                var ps = ti.GetPlatformTextureSettings("Android");
                if (ps.overridden) fmt = ps.format;
                long bytes = Estimate(fmt, tw, th);
                rows.Add(path + "\t" + tw + "\t" + th + "\t" + fmt + "\t" + bytes);
                byFormat.TryGetValue(fmt.ToString(), out var v);
                byFormat[fmt.ToString()] = (v.n + 1, v.bytes + bytes);
            }
            File.WriteAllLines("Library/texture-size-probe.tsv", rows);
            foreach (var kv in byFormat.OrderByDescending(x => x.Value.bytes))
                Debug.Log("[SizeProbe] " + kv.Key + ": " + kv.Value.n + " textures, " + (kv.Value.bytes / 1048576.0).ToString("0.0") + " MB");
        }

        /// <summary>The imported textures as the active target sees them (format, size, mips) for a few paths.</summary>
        public static void Inspect()
        {
            Debug.Log("[SizeProbe] target " + EditorUserBuildSettings.activeBuildTarget);
            foreach (var p in new[] { "Assets/Art/Resources/Art/Skills/time_paradox.png", "Assets/Art/Resources/Art/Parts/l_arm_fury.png",
                         "Assets/Art/Resources/Art/Story/Crash/pod_crash.png", "Assets/Art/Resources/Art/Summon/Icons/diamond.png" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (t == null) { Debug.Log("[SizeProbe] missing " + p); continue; }
                Debug.Log("[SizeProbe] " + p + " " + t.format + " " + t.width + "x" + t.height + " mips " + t.mipmapCount + " bytes " + UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t));
            }
        }

        /// <summary>Which import settings let a mip-mapped NPOT icon compress to ASTC on Android (a throwaway copy).</summary>
        public static void MipExperiment()
        {
            const string dir = "Assets/_SizeProbe";
            System.IO.Directory.CreateDirectory(dir);
            var cases = new (string name, bool mips, TextureImporterMipFilter filter, bool sprite, int max)[]
            {
                ("mips_kaiser_sprite", true, TextureImporterMipFilter.KaiserFilter, true, 256),
                ("mips_box_sprite", true, TextureImporterMipFilter.BoxFilter, true, 256),
                ("nomips_sprite", false, TextureImporterMipFilter.BoxFilter, true, 256),
                ("mips_kaiser_default", true, TextureImporterMipFilter.KaiserFilter, false, 256),
            };
            foreach (var c in cases)
            {
                var path = dir + "/" + c.name + ".png";
                System.IO.File.Copy("Assets/Art/Resources/Art/Skills/time_paradox.png", path, true);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = c.sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
                ti.mipmapEnabled = c.mips; ti.mipmapFilter = c.filter; ti.maxTextureSize = c.max;
                var a = ti.GetPlatformTextureSettings("Android");
                a.overridden = true; a.maxTextureSize = c.max; a.format = TextureImporterFormat.ASTC_4x4;
                ti.SetPlatformTextureSettings(a);
                ti.SaveAndReimport();
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Debug.Log("[SizeProbe] " + c.name + ": " + t.format + " " + t.width + "x" + t.height + " mips " + t.mipmapCount + " npot " + ti.npotScale);
            }
            AssetDatabase.DeleteAsset(dir);
        }

        private static long Estimate(TextureImporterFormat f, int w, int h)
        {
            string s = f.ToString();
            double bpp = s.Contains("ASTC_4x4") ? 8 : s.Contains("ASTC_5x5") ? 5.12 : s.Contains("ASTC_6x6") ? 3.56 : s.Contains("ASTC_8x8") ? 2
                : s.Contains("ETC2_RGBA8") ? 8 : s.Contains("ETC2") || s.Contains("ETC") ? 4 : s.Contains("RGBA32") || s.Contains("ARGB32") ? 32
                : s.Contains("RGB24") ? 24 : s.Contains("RGBA16") || s.Contains("RGB16") ? 16 : 32;
            return (long)(w * (long)h * bpp / 8);
        }
    }
}
