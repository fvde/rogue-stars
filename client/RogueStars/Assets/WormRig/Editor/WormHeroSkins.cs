using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D;

namespace RogueStars.WormRig.Editor
{
    /// <summary>
    /// Builds a <see cref="WormHeroSkin"/> per hero from <c>Assets/WormRig/Heroes/costumes.json</c> and the costume layers
    /// next to it (<c>Heroes/&lt;id&gt;/*.png</c>, imported by <c>tools/art/worm_hero_costumes.py</c>): each layer keeps its
    /// delivered pixels and gets its fit on the rig as data — centre (rig master px), scale (the sprite's pixels per unit),
    /// rotation, sorting order and how it rides the rig (rigid on a bone, skinned on the body bones with the base parts'
    /// mesh and weight pipeline, a spring-hung cape, a floating prop). Assets go to
    /// <c>Resources/WormRig/Heroes/&lt;id&gt;.asset</c> (the game loads them with <see cref="WormHeroSkin.Load"/>).
    /// <c>CaptureCli</c> renders clips of costumed worms for review (batchmode without -nographics):
    /// <c>WORMRIG_HEROES</c> = hero ids or "base" (comma separated, default all), <c>WORMRIG_CLIPS</c>, <c>WORMRIG_SHOTS_DIR</c>.
    /// </summary>
    public static class WormHeroSkins
    {
        public const string HeroDir = WormRigBuilder.Dir + "/Heroes";
        public const string AssetDir = WormRigBuilder.Dir + "/Resources/" + WormHeroSkin.ResourceDir;

        [Serializable]
        public class CostumeLayer
        {
            public string name, file, kind, bone;
            public string[] bones;
            public float x, y, scale = 1, rot;
            public int order;
            public float stiffness = 260, damping = 0.35f, maxAngle = 10;
            public float bob, period = 2;
        }

        [Serializable]
        public class Costume
        {
            public string hero;
            public CostumeLayer[] layers;
        }

        [Serializable]
        class CostumeFile
        {
            public Costume[] heroes;
        }

        public static string AssetPath(string heroId) => $"{AssetDir}/{heroId}.asset";

        public static Costume[] LoadCostumes() =>
            JsonUtility.FromJson<CostumeFile>(File.ReadAllText(Path.Combine(HeroDir, "costumes.json"))).heroes;

        [MenuItem("Tools/Worm Rig/Build Hero Skins")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(AssetDir);
            AssetDatabase.Refresh();
            foreach (Costume c in LoadCostumes()) Build(c);
            AssetDatabase.SaveAssets();
        }

        public static WormHeroSkin Build(Costume costume)
        {
            WormRigBuilder.Rig rig = WormRigBuilder.LoadRig();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WormRigBuilder.PrefabPath);
            GameObject worm = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var all = new Dictionary<string, Transform>();
                foreach (Transform t in worm.GetComponentsInChildren<Transform>(true))
                    if (!all.ContainsKey(t.name)) all[t.name] = t;
                Transform baseT = all["Base"], parts = all["Parts"];
                Vector3 World(float mx, float my) =>
                    baseT.TransformPoint(new Vector3((mx - rig.groundX) / rig.ppu, (rig.groundY - my) / rig.ppu, 0));

                var skin = ScriptableObject.CreateInstance<WormHeroSkin>();
                skin.heroId = costume.hero;
                skin.layers = costume.layers.Select(l =>
                {
                    string path = $"{HeroDir}/{costume.hero}/{l.file}";
                    var kind = (WormHeroSkin.Kind)Enum.Parse(typeof(WormHeroSkin.Kind), l.kind, true);
                    Sprite sprite = kind == WormHeroSkin.Kind.Skinned ? SkinnedSprite(rig, path, l) : PlainSprite(rig, path, l);
                    var layer = new WormHeroSkin.Layer
                    {
                        name = l.name, sprite = sprite, kind = kind, bone = l.bone, bones = l.bones, sortingOrder = l.order,
                    };
                    Vector3 centre = World(l.x, l.y);
                    Quaternion rot = Quaternion.Euler(0, 0, l.rot);
                    if (kind == WormHeroSkin.Kind.Skinned)
                    {
                        layer.localPosition = parts.InverseTransformPoint(centre);
                        layer.localRotation = l.rot;
                        return layer;
                    }
                    Transform parent = all[l.bone];
                    Vector3 holderPos = centre;
                    Quaternion holderRot = rot;
                    if (kind == WormHeroSkin.Kind.Spring)
                    {
                        // the hinge: the piece's top centre, its x axis hanging straight down through the piece's centre
                        float half = sprite.rect.height * l.scale / 2 / rig.ppu;
                        holderPos = centre + rot * Vector3.up * half;
                        holderRot = Quaternion.Euler(0, 0, -90);
                        layer.springLength = half;
                        layer.stiffness = l.stiffness;
                        layer.damping = l.damping;
                        layer.maxAngle = l.maxAngle;
                    }
                    if (kind == WormHeroSkin.Kind.Float)
                    {
                        layer.bob = l.bob / rig.ppu;
                        layer.period = l.period;
                    }
                    layer.localPosition = parent.InverseTransformPoint(holderPos);
                    Quaternion localHolder = Quaternion.Inverse(parent.rotation) * holderRot;
                    layer.localRotation = localHolder.eulerAngles.z;
                    layer.spriteOffset = Quaternion.Inverse(holderRot) * (centre - holderPos);
                    layer.spriteRotation = (Quaternion.Inverse(holderRot) * rot).eulerAngles.z;
                    return layer;
                }).ToArray();

                string assetPath = AssetPath(costume.hero);
                var existing = AssetDatabase.LoadAssetAtPath<WormHeroSkin>(assetPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(skin, existing);
                    EditorUtility.SetDirty(existing);
                    UnityEngine.Object.DestroyImmediate(skin);
                    skin = existing;
                }
                else
                {
                    AssetDatabase.CreateAsset(skin, assetPath);
                }
                Debug.Log($"[WormRig] hero costume {costume.hero}: {skin.layers.Length} layers");
                return skin;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(worm);
            }
        }

        /// <summary>The delivered pixels at <paramref name="l"/>.scale master px each: pixels per unit = rig ppu / scale.</summary>
        static TextureImporter Import(WormRigBuilder.Rig rig, string path, CostumeLayer l)
        {
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            WormRigBuilder.ConfigureTexture(ti, rig.ppu / l.scale);
            ti.SaveAndReimport();
            return ti;
        }

        static Sprite PlainSprite(WormRigBuilder.Rig rig, string path, CostumeLayer l)
        {
            Import(rig, path, l);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>A skinned sprite on the body bones: the rig's bones mapped into the piece's own pixels (inverse of its
        /// placement), grid mesh and geodesic weights as for the base parts (<see cref="WormMesh"/>).</summary>
        static Sprite SkinnedSprite(WormRigBuilder.Rig rig, string path, CostumeLayer l)
        {
            TextureImporter ti = Import(rig, path, l);
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            int w = tex.width, h = tex.height;
            float rad = -l.rot * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            // master px (y down) → sprite px (origin bottom-left, y up)
            Vector2 Px(float mx, float my)
            {
                float dx = mx - l.x, dy = l.y - my;
                return new Vector2((dx * cos - dy * sin) / l.scale + w / 2f, (dx * sin + dy * cos) / l.scale + h / 2f);
            }
            float Angle(WormRigBuilder.RigBone b) => Mathf.Atan2(-(b.ty - b.hy), b.tx - b.hx) * Mathf.Rad2Deg - l.rot;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dp = factory.GetSpriteEditorDataProviderFromObject(ti);
            dp.InitSpriteEditorDataProvider();
            SpriteRect[] rects = dp.GetSpriteRects();
            SpriteRect rect = rects[0];
            rect.alignment = SpriteAlignment.Center;
            rect.pivot = new Vector2(0.5f, 0.5f);
            dp.SetSpriteRects(rects);
            GUID guid = rect.spriteID;

            var byName = rig.bones.ToDictionary(b => b.name);
            var spriteBones = new List<SpriteBone>();
            var segments = new List<(Vector2 a, Vector2 b)>();
            foreach (string name in l.bones)
            {
                WormRigBuilder.RigBone b = byName[name];
                Vector2 head = Px(b.hx, b.hy), tail = Px(b.tx, b.ty);
                int parentId = Array.IndexOf(l.bones, b.parent);
                Vector3 position = head;
                Quaternion rotation = Quaternion.Euler(0, 0, Angle(b));
                if (parentId >= 0)
                {
                    WormRigBuilder.RigBone pb = byName[b.parent];
                    Quaternion parentRot = Quaternion.Euler(0, 0, Angle(pb));
                    position = Quaternion.Inverse(parentRot) * (Vector3)(head - Px(pb.hx, pb.hy));
                    rotation = Quaternion.Inverse(parentRot) * rotation;
                }
                spriteBones.Add(new SpriteBone
                {
                    name = name, guid = GUID.Generate().ToString(), parentId = parentId, position = position,
                    rotation = rotation, length = (tail - head).magnitude, color = Color.white,
                });
                segments.Add((head, tail));
            }
            dp.GetDataProvider<ISpriteBoneDataProvider>().SetBones(guid, spriteBones);

            var mesh = WormMesh.Build(tex, 8, segments);
            UnityEngine.Object.DestroyImmediate(tex);
            ISpriteMeshDataProvider meshProvider = dp.GetDataProvider<ISpriteMeshDataProvider>();
            meshProvider.SetVertices(guid, mesh.vertices);
            meshProvider.SetIndices(guid, mesh.indices);
            meshProvider.SetEdges(guid, mesh.edges);
            dp.Apply();
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        public static void BuildCli() => Cli(BuildAll);

        public static void CaptureCli() => Cli(() =>
        {
            BuildAll();
            string dir = Environment.GetEnvironmentVariable("WORMRIG_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("Screenshots/wormheroes");
            string ids = Environment.GetEnvironmentVariable("WORMRIG_HEROES");
            string[] heroes = string.IsNullOrEmpty(ids)
                ? new[] { "base" }.Concat(LoadCostumes().Select(c => c.hero)).ToArray()
                : ids.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            string clips = Environment.GetEnvironmentVariable("WORMRIG_CLIPS");
            string[] only = string.IsNullOrEmpty(clips) ? null : clips.Split(',');
            foreach (string id in heroes)
            {
                WormHeroSkin skin = id == "base" ? null : AssetDatabase.LoadAssetAtPath<WormHeroSkin>(AssetPath(id));
                if (id != "base" && skin == null) throw new FileNotFoundException("no hero costume " + id);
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
