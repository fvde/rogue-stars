using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RogueStars.WormRig.Editor
{
    /// <summary>
    /// Builds a <see cref="WormHeroSkin"/> per hero from <c>Assets/WormRig/Heroes/&lt;id&gt;/hero_rig.json</c> (cut by
    /// <c>tools/art/worm_hero_parts.py</c>): every part becomes a skinned sprite on its rig bones (same mesh, bone and
    /// weight pipeline as the base parts, <see cref="WormRigBuilder.RigSprite"/>), the asset lists them with their place
    /// on the rig. <c>CaptureCli</c> renders clips of skinned worms for review (batchmode without -nographics):
    /// <c>WORMRIG_HEROES</c> = hero ids (comma separated), <c>WORMRIG_CLIPS</c> = clip names, <c>WORMRIG_SHOTS_DIR</c>.
    /// </summary>
    public static class WormHeroSkins
    {
        public const string HeroDir = WormRigBuilder.Dir + "/Heroes";

        [Serializable]
        class HeroRig
        {
            public string hero;
            public bool face;
            public WormRigBuilder.RigPart[] parts;
        }

        public static string AssetPath(string heroId) => $"{HeroDir}/{heroId}/WormHeroSkin.asset";

        [MenuItem("Tools/Worm Rig/Build Hero Skins")]
        public static void BuildAll()
        {
            if (!Directory.Exists(HeroDir)) return;
            foreach (string dir in Directory.GetDirectories(HeroDir))
                if (File.Exists(Path.Combine(dir, "hero_rig.json")))
                    Build(Path.GetFileName(dir));
            AssetDatabase.SaveAssets();
        }

        public static WormHeroSkin Build(string heroId)
        {
            WormRigBuilder.Rig rig = WormRigBuilder.LoadRig();
            var hero = JsonUtility.FromJson<HeroRig>(File.ReadAllText($"{HeroDir}/{heroId}/hero_rig.json"));
            var skin = ScriptableObject.CreateInstance<WormHeroSkin>();
            skin.heroId = heroId;
            skin.face = hero.face;
            skin.parts = hero.parts.Select(p =>
            {
                var part = new WormRigBuilder.RigPart
                {
                    name = p.name, file = $"Heroes/{heroId}/{p.file}", x0 = p.x0, y0 = p.y0, w = p.w, h = p.h,
                    order = p.order, bones = p.bones,
                };
                WormRigBuilder.RigSprite(rig, part);
                return new WormHeroSkin.Part
                {
                    name = p.name,
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{WormRigBuilder.Dir}/{part.file}"),
                    // same placement as the base parts (WormRigBuilder.BuildHierarchy): the crop's centre, ground-relative
                    localPosition = new Vector3((p.x0 + p.w / 2f - rig.groundX) / rig.ppu, (rig.groundY - (p.y0 + p.h / 2f)) / rig.ppu, 0),
                    sortingOrder = p.order,
                    bones = p.bones,
                };
            }).ToArray();
            string path = AssetPath(heroId);
            var existing = AssetDatabase.LoadAssetAtPath<WormHeroSkin>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(skin, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(skin);
                skin = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(skin, path);
            }
            Debug.Log($"[WormRig] hero skin {heroId}: {skin.parts.Length} parts");
            return skin;
        }

        public static void BuildCli() => Cli(() => { BuildAll(); });

        public static void CaptureCli() => Cli(() =>
        {
            BuildAll();
            string dir = Environment.GetEnvironmentVariable("WORMRIG_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("Screenshots/wormheroes");
            string[] heroes = (Environment.GetEnvironmentVariable("WORMRIG_HEROES") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            string clips = Environment.GetEnvironmentVariable("WORMRIG_CLIPS");
            string[] only = string.IsNullOrEmpty(clips) ? null : clips.Split(',');
            foreach (string id in heroes)
            {
                WormHeroSkin skin = id == "base" ? null : AssetDatabase.LoadAssetAtPath<WormHeroSkin>(AssetPath(id));
                if (id != "base" && skin == null) throw new FileNotFoundException("no hero skin " + id);
                WormRigCapture.Capture(Path.Combine(dir, id), w => skin?.Apply(w), only);
            }
        });

        static void Cli(Action run)
        {
            try
            {
                run();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
